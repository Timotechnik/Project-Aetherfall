#!/usr/bin/env python3
"""Bake weapon-specific PBR/AO atlases without modifying the editable masters.

The script creates temporary HIGH and LOW copies in memory.  Both evaluate the
same bevel/weighted-normal geometry and receive the same fresh area atlas; HIGH
adds one Catmull-Clark level for genuine high-to-low normal detail.  LOW and
temporary HIGH meshes are joined only in the bake scene so a single
selected-to-active tangent-normal bake covers the complete weapon and matches
the final FBX layout without per-component BVH overhead.

Run sequentially, for example:
  blender -b --python Tools/bake_weapon_atlases.py -- --only 0 --resolution 512 \
    --output-root /tmp/weapon-bake-test
The default output is Assets/Resources/Weapons/Atlases and the default image
size is 4096.  No .blend file is saved by this tool.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import sys

import bpy
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools"))
from build_weapon_blender import atlas_uvs, unwrap  # noqa: E402

SLUGS = ("impulse-pistol", "storm-rifle", "scatter-shotgun", "bolt-launcher", "rocket-launcher")
CHANNELS = ("albedo", "ao", "normal", "roughness", "metallic")


def select_only(objects):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.hide_set(False)
        obj.select_set(True)
    if objects:
        bpy.context.view_layer.objects.active = objects[0]


def descendants(root):
    result = []
    for obj in bpy.context.scene.objects:
        ancestor = obj.parent
        while ancestor:
            if ancestor == root:
                result.append(obj)
                break
            ancestor = ancestor.parent
    return result


def duplicate_mesh(obj, name):
    duplicate = obj.copy()
    duplicate.data = obj.data.copy()
    duplicate.name = name
    duplicate.parent = None
    duplicate.matrix_world = obj.matrix_world.copy()
    bpy.context.collection.objects.link(duplicate)
    return duplicate


def apply_modifiers(obj, remove=()):
    select_only([obj])
    if bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for modifier in list(obj.modifiers):
        if modifier.type in remove:
            obj.modifiers.remove(modifier)
        else:
            bpy.ops.object.modifier_apply(modifier=modifier.name)


def prepare_bake_meshes(root, slug, subdivision):
    originals = [obj for obj in descendants(root) if obj.type == "MESH"]
    if not originals:
        raise RuntimeError(f"No mesh objects below {root.name}")
    low_objects, high_objects = [], []
    bake_root = bpy.data.objects.new("BakeLowRoot", None)
    bpy.context.collection.objects.link(bake_root)
    for obj in originals:
        low = duplicate_mesh(obj, "LOW_" + obj.name)
        # Match export_fbx exactly: evaluate modifiers, freshly unwrap, then
        # area-pack the complete LOW set before joining it for baking.
        apply_modifiers(low)
        unwrap(low)
        world = low.matrix_world.copy()
        low.parent = bake_root
        low.matrix_world = world
        low_objects.append(low)

        high = duplicate_mesh(obj, "HIGH_" + obj.name)
        apply_modifiers(high)
        if subdivision > 0 and len(high.data.polygons):
            modifier = high.modifiers.new("Genuine high-detail subdivision", "SUBSURF")
            modifier.subdivision_type = "CATMULL_CLARK"
            modifier.levels = subdivision
            modifier.render_levels = subdivision
            select_only([high])
            bpy.ops.object.modifier_apply(modifier=modifier.name)
        high_objects.append(high)

    # The originals must not contribute duplicate surfaces or studio-floor AO.
    for obj in originals:
        obj.hide_render = True
        obj.hide_set(True)
    floor = bpy.data.objects.get("Studio floor (not exported)")
    if floor:
        floor.hide_render = True
        floor.hide_set(True)

    atlas_uvs(bake_root)
    uv_names = {obj.data.uv_layers.active.name for obj in low_objects if obj.data.uv_layers.active}
    if len(uv_names) != 1 or any(not obj.data.uv_layers.active for obj in low_objects):
        raise RuntimeError(f"LOW atlas UV layers are missing or inconsistent: {sorted(uv_names)}")
    select_only(low_objects)
    bpy.context.view_layer.objects.active = low_objects[0]
    bpy.ops.object.join()
    low_target = bpy.context.object
    low_target.name = "LOW_" + slug
    low_target.hide_render = False
    low_target.hide_set(False)
    for high in high_objects:
        high.hide_render = True
        high.hide_set(True)
    stats = {
        "source_mesh_objects": len(originals),
        "low_vertices": len(low_target.data.vertices),
        "low_polygons": len(low_target.data.polygons),
        "high_vertices": sum(len(obj.data.vertices) for obj in high_objects),
        "high_polygons": sum(len(obj.data.polygons) for obj in high_objects),
        "subdivision_levels": subdivision,
    }
    if stats["high_vertices"] <= stats["low_vertices"]:
        raise RuntimeError(f"HIGH/LOW vertex difference is not genuine for {slug}: {stats}")

    # A single HIGH mesh avoids rebuilding a separate BVH/shader scene for every
    # small component during selected-to-active baking.  Join only the temporary
    # bake copy; the editable masters and the LOW export topology stay untouched.
    for high in high_objects:
        high.hide_render = False
    select_only(high_objects)
    bpy.context.view_layer.objects.active = high_objects[0]
    bpy.ops.object.join()
    high_target = bpy.context.object
    high_target.name = "HIGH_" + slug
    high_target.hide_render = True
    high_target.hide_set(True)
    high_objects = [high_target]
    return low_target, high_objects, stats


def socket_color(socket):
    if socket.type == "RGBA":
        return tuple(socket.default_value)
    value = float(socket.default_value)
    return (value, value, value, 1.0)


def bake_material(source, channel, image):
    """Copy a source material and install an active, unlinked bake target."""
    if source is None:
        source = bpy.data.materials.new("Missing bake source")
        source.use_nodes = True
    material = source.copy()
    material.name = f"Bake {channel} | {source.name}"
    material.use_nodes = True
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    output = next((node for node in nodes if node.type == "OUTPUT_MATERIAL"), None)
    if output is None:
        output = nodes.new("ShaderNodeOutputMaterial")
    principled = next((node for node in nodes if node.type == "BSDF_PRINCIPLED"), None)
    if channel in {"albedo", "roughness", "metallic"} and principled:
        socket_name = {"albedo": "Base Color", "roughness": "Roughness", "metallic": "Metallic"}[channel]
        socket = principled.inputs.get(socket_name)
        if socket is not None:
            emission = nodes.new("ShaderNodeEmission")
            emission.name = "Bake channel tap"
            if socket.is_linked:
                links.new(socket.links[0].from_socket, emission.inputs["Color"])
            else:
                emission.inputs["Color"].default_value = socket_color(socket)
            links.new(emission.outputs[0], output.inputs["Surface"])
    target = nodes.new("ShaderNodeTexImage")
    target.name = "BAKE_TARGET"
    target.label = "Active bake target - intentionally unlinked"
    target.image = image
    target.location = (-900, 700)
    for node in nodes:
        node.select = False
    target.select = True
    nodes.active = target
    return material


def assign_bake_materials(target, source_materials, channel, image):
    for index, source in enumerate(source_materials):
        target.data.materials[index] = bake_material(source, channel, image)


def make_image(name, resolution, channel):
    image = bpy.data.images.new(name, width=resolution, height=resolution, alpha=False, float_buffer=True)
    image.colorspace_settings.name = "sRGB" if channel == "albedo" else "Non-Color"
    fill = {
        "albedo": (0.05, 0.05, 0.05, 1.0),
        "ao": (1.0, 1.0, 1.0, 1.0),
        "normal": (0.5, 0.5, 1.0, 1.0),
        "roughness": (0.5, 0.5, 0.5, 1.0),
        "metallic": (0.0, 0.0, 0.0, 1.0),
    }[channel]
    pixels = np.empty((resolution, resolution, 4), dtype=np.float32)
    pixels[:] = fill
    image.pixels.foreach_set(pixels.ravel())
    image.update()
    return image


def save_image(image, path):
    path.parent.mkdir(parents=True, exist_ok=True)
    image.filepath_raw = str(path)
    image.file_format = "PNG"
    image.save()
    if not path.is_file() or path.stat().st_size == 0:
        raise RuntimeError(f"Bake did not write {path}")
    return hashlib.sha256(path.read_bytes()).hexdigest()


def bake_channel(scene, target, source_materials, high_objects, channel, image, args, path):
    assign_bake_materials(target, source_materials, channel, image)
    scene.render.bake.margin = args.margin
    scene.render.bake.use_clear = True
    scene.cycles.use_denoising = False
    scene.cycles.samples = args.ao_samples if channel == "ao" else 1
    if channel == "normal":
        for high in high_objects:
            high.hide_render = False
            high.hide_set(False)
        select_only(high_objects + [target])
        bpy.context.view_layer.objects.active = target
        scene.render.bake.use_selected_to_active = True
        scene.render.bake.cage_extrusion = args.cage
        scene.render.bake.max_ray_distance = args.ray_distance
        scene.render.bake.normal_space = "TANGENT"
        bpy.ops.object.bake(type="NORMAL")
    else:
        for high in high_objects:
            high.hide_render = True
            high.hide_set(True)
        select_only([target])
        bpy.context.view_layer.objects.active = target
        scene.render.bake.use_selected_to_active = False
        bpy.ops.object.bake(type="AO" if channel == "ao" else "EMIT")
    digest = save_image(image, path)
    bpy.data.images.remove(image)
    print(f"BAKED {channel} {path} sha256={digest}", flush=True)
    return digest


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", type=int, choices=range(5))
    parser.add_argument("--resolution", type=int, default=4096)
    parser.add_argument("--ao-samples", type=int, default=32)
    parser.add_argument("--margin", type=int, default=4)
    parser.add_argument("--cage", type=float, default=0.02)
    parser.add_argument("--ray-distance", type=float, default=0.05)
    parser.add_argument("--subdivision", type=int, default=1)
    parser.add_argument("--channels", default=",".join(CHANNELS))
    parser.add_argument("--output-root", type=Path, default=ROOT / "Assets/Resources/Weapons/Atlases")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    if args.resolution < 16 or args.resolution > 8192:
        raise ValueError("Resolution must be between 16 and 8192")
    if args.subdivision < 1:
        raise ValueError("HIGH/LOW baking requires at least one subdivision level")
    channels = tuple(channel.strip() for channel in args.channels.split(",") if channel.strip())
    if not channels or any(channel not in CHANNELS for channel in channels):
        raise ValueError(f"Unknown channels: {channels}")
    output_root = args.output_root.resolve()
    output_root.mkdir(parents=True, exist_ok=True)
    manifest = []
    for index, slug in enumerate(SLUGS):
        if args.only is not None and index != args.only:
            continue
        bpy.ops.wm.open_mainfile(filepath=str(ROOT / "art/weapon-photorealism/blender" / f"Weapon{index}_{slug}.blend"))
        root = bpy.data.objects.get("DetailedWeapon")
        if root is None:
            raise RuntimeError(f"Missing DetailedWeapon root for {slug}")
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.render.bake.target = "IMAGE_TEXTURES"
        low_target, high_objects, stats = prepare_bake_meshes(root, slug, args.subdivision)
        source_materials = list(low_target.data.materials)
        if not source_materials:
            raise RuntimeError(f"No materials on joined LOW target for {slug}")
        weapon_dir = output_root / f"Weapon{index}_{slug}"
        record = {
            "index": index,
            "slug": slug,
            "resolution": [args.resolution, args.resolution],
            "ao_samples": args.ao_samples if "ao" in channels else None,
            "bake_margin_px": args.margin,
            "normal": {
                "space": "TANGENT",
                "cage_extrusion_m": args.cage,
                "max_ray_distance_m": args.ray_distance,
                "high_to_low": True,
            },
            "meshes": stats,
            "maps": {},
        }
        for channel in channels:
            image = make_image(f"{slug}_{channel}_{args.resolution}", args.resolution, channel)
            path = weapon_dir / f"{channel}.png"
            record["maps"][channel] = {
                "path": str(path.relative_to(ROOT)) if path.is_relative_to(ROOT) else str(path),
                "sha256": bake_channel(scene, low_target, source_materials, high_objects, channel, image, args, path),
                "colorspace": "sRGB" if channel == "albedo" else "Non-Color",
            }
        manifest.append(record)
        print(f"BAKE_WEAPON_DONE {index} {slug}", flush=True)
    manifest_path = output_root / "manifest.json"
    if args.only is not None and manifest_path.exists():
        existing = json.loads(manifest_path.read_text(encoding="utf-8"))
        by_index = {entry["index"]: entry for entry in existing}
        by_index.update({entry["index"]: entry for entry in manifest})
        manifest = [by_index[index] for index in sorted(by_index)]
    manifest_path.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(f"BAKE_MANIFEST {manifest_path}", flush=True)


if __name__ == "__main__":
    main()
