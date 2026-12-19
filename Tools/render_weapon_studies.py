#!/usr/bin/env python3
"""Render original proportion and material studies from the Blender masters.

The studies are review artifacts, not replacement gameplay assets. They are
created in memory and the editable master .blend files are never overwritten.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import sys

import bpy

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools"))
from build_weapon_blender import WEAPONS, bp, point_at  # noqa: E402

OUT = ROOT / "docs" / "weapon-photorealism" / "studies"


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


def emission_material(name, color):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    emission = nodes.new("ShaderNodeEmission")
    emission.inputs["Color"].default_value = (*color, 1)
    emission.inputs["Strength"].default_value = 1
    mat.node_tree.links.new(emission.outputs[0], out.inputs["Surface"])
    return mat


def set_world(color, strength):
    world = bpy.context.scene.world
    world.use_nodes = True
    background = world.node_tree.nodes.get("Background")
    background.inputs["Color"].default_value = (*color, 1)
    background.inputs["Strength"].default_value = strength


def render(path, camera, position, target, ortho=None):
    scene = bpy.context.scene
    camera.location = bp(position)
    point_at(camera, target)
    if ortho:
        camera.data.type = "ORTHO"
        camera.data.ortho_scale = ortho
    else:
        camera.data.type = "PERSP"
        camera.data.lens = 72
    scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def material_variant(obj, mats, original):
    converted = []
    for mat in mats:
        if not mat:
            converted.append(mat)
            continue
        copy = mat.copy()
        copy.name = mat.name + " | study B"
        if copy.use_nodes:
            bsdf = next((n for n in copy.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if bsdf:
                for link in list(bsdf.inputs["Base Color"].links):
                    copy.node_tree.links.remove(link)
                key = mat.name.lower()
                if "wood" in key:
                    color = (0.060, 0.018, 0.004, 1)
                elif "cyan" in key:
                    color = (0.001, 0.030, 0.050, 1)
                elif "warning" in key or "accent" in key:
                    color = (0.120, 0.035, 0.005, 1)
                elif "metal" in key:
                    color = (0.008, 0.012, 0.018, 1)
                else:
                    color = (0.003, 0.005, 0.008, 1)
                bsdf.inputs["Base Color"].default_value = color
        converted.append(copy)
    obj.data.materials.clear()
    for mat in converted:
        obj.data.materials.append(mat)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--resolution", type=int, default=640)
    parser.add_argument("--samples", type=int, default=8)
    parser.add_argument("--only", type=int, choices=range(5))
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    OUT.mkdir(parents=True, exist_ok=True)
    records = []
    for index, slug, title in WEAPONS:
        if args.only is not None and index != args.only:
            continue
        bpy.ops.wm.open_mainfile(filepath=str(ROOT / "art" / "weapon-photorealism" / "blender" / f"Weapon{index}_{slug}.blend"))
        scene = bpy.context.scene
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = args.samples
        scene.cycles.use_denoising = True
        scene.render.resolution_x = args.resolution
        scene.render.resolution_y = round(args.resolution * 9 / 16)
        scene.render.resolution_percentage = 100
        scene.render.image_settings.file_format = "PNG"
        scene.view_settings.view_transform = "AgX"
        root = bpy.data.objects.get("DetailedWeapon")
        camera = scene.camera
        meshes = [o for o in descendants(root) if o.type == "MESH"]
        floor = bpy.data.objects.get("Studio floor (not exported)")
        original = {o: list(o.data.materials) for o in meshes}
        silhouette = emission_material("Study silhouette black", (0.002, 0.002, 0.002))
        for obj in meshes:
            obj.data.materials.clear()
            obj.data.materials.append(silhouette)
        if floor:
            floor.hide_render = True
        set_world((0.82, 0.82, 0.82), 1.0)
        # Three original proportion studies: balanced, compact, and elongated.
        for label, length, height in (("A_balanced", 1.0, 1.0), ("B_compact", 0.86, 1.08), ("C_elongated", 1.14, 0.94)):
            root.scale = (1.0, length, height)
            path = OUT / f"Weapon{index}_{slug}_silhouette_{label}.png"
            render(path, camera, (1.8, 0.10, 0.05), (0, 0, 0.05), ortho=1.25)
        root.scale = (1.0, 1.0, 1.0)
        if floor:
            floor.hide_render = False
        set_world((0.055, 0.065, 0.085), 0.25)
        for obj in meshes:
            obj.data.materials.clear()
            for mat in original[obj]:
                obj.data.materials.append(mat)
        render(OUT / f"Weapon{index}_{slug}_material_A.png", camera, (1.25, 0.65, 1.65), (0, 0, 0.10))
        for obj in meshes:
            material_variant(obj, original[obj], original[obj])
        render(OUT / f"Weapon{index}_{slug}_material_B.png", camera, (1.25, 0.65, 1.65), (0, 0, 0.10))
        records.append({
            "index": index, "title": title,
            "studies": ["A_balanced", "B_compact", "C_elongated"],
            "material_variants": ["A_selected_original_PBR", "B_dark_graphite_warm_accent"],
            "selection": "A_balanced; preserves the slot-specific silhouette while retaining readable large/medium/small forms.",
            "source": "Original project-generated Blender geometry and PBR maps; no external reference images.",
            "rights": "Project-generated review artifact; owner confirmation required before redistribution.",
        })
        print("STUDIES", index, title, flush=True)
    (OUT / "manifest.json").write_text(json.dumps(records, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
