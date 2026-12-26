#!/usr/bin/env python3
"""Render the V2 material laboratory using only project-owned materials."""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import sys

import bpy

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools"))
from build_weapon_blender import make_materials, bp, point_at  # noqa: E402

OUT = ROOT / "docs" / "weapon-photorealism" / "material-lab"


def light(name, kind="AREA"):
    data = bpy.data.lights.new(name, kind)
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    return obj


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--resolution", type=int, default=384)
    parser.add_argument("--samples", type=int, default=8)
    parser.add_argument("--only", type=int, choices=range(10))
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    OUT.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = args.samples
    scene.cycles.use_denoising = True
    scene.render.resolution_x = args.resolution
    scene.render.resolution_y = args.resolution
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX"
    scene.world.use_nodes = True
    background = scene.world.node_tree.nodes.get("Background")
    background.inputs["Color"].default_value = (0.08, 0.09, 0.11, 1)
    background.inputs["Strength"].default_value = 0.35
    floor_mat = bpy.data.materials.new("Material lab neutral floor")
    floor_mat.diffuse_color = (0.12, 0.13, 0.15, 1)
    floor_mat.use_nodes = True
    floor_mat.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (0.12, 0.13, 0.15, 1)
    floor_mat.node_tree.nodes.get("Principled BSDF").inputs["Roughness"].default_value = 0.8
    bpy.ops.mesh.primitive_plane_add(size=200, location=bp((0, -0.52, 0)))
    floor = bpy.context.object
    floor.data.materials.append(floor_mat)
    camera_data = bpy.data.cameras.new("Material lab camera")
    camera = bpy.data.objects.new("Material lab camera", camera_data)
    bpy.context.collection.objects.link(camera)
    camera_data.type = "ORTHO"
    camera_data.ortho_scale = 1.35
    camera.location = bp((1.2, 0.65, 1.4))
    point_at(camera, (0, 0, 0))
    scene.camera = camera
    key = light("Material lab key")
    fill = light("Material lab fill")
    key.location = bp((1.2, 1.5, 1.0))
    fill.location = bp((-1.2, 0.7, -0.8))
    point_at(key, (0, 0, 0))
    point_at(fill, (0, 0, 0))
    fill.data.energy = 90
    fill.data.size = 3.0
    materials = make_materials()
    names = list(materials)
    records = []
    for index, name in enumerate(names):
        if args.only is not None and index != args.only:
            continue
        bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, radius=0.43, location=bp((0, 0, 0)))
        sphere = bpy.context.object
        sphere.name = "Neutral material test sphere"
        for polygon in sphere.data.polygons:
            polygon.use_smooth = True
        sphere.data.materials.append(materials[name])
        for hardness in ("soft", "hard"):
            key.data.shape = "DISK"
            key.data.size = 3.5 if hardness == "soft" else 0.35
            key.data.energy = 260 if hardness == "soft" else 360
            for temperature, color in (("neutral", (1.0, 0.95, 0.88)), ("warm", (1.0, 0.72, 0.45)), ("cool", (0.45, 0.65, 1.0))):
                key.data.color = color
                fill.data.color = color
                path = OUT / f"{index:02d}_{name}_{hardness}_{temperature}.png"
                scene.render.filepath = str(path)
                bpy.ops.render.render(write_still=True)
                records.append({"material": name, "hardness": hardness, "temperature": temperature, "path": str(path.relative_to(ROOT))})
        bpy.data.objects.remove(sphere, do_unlink=True)
        print("MATERIAL", name, flush=True)
    (OUT / "manifest.json").write_text(json.dumps({
        "source": "Original project-generated Blender materials and PBR maps; no external references.",
        "color_management": "AgX; albedo sRGB, data maps linear",
        "records": records,
    }, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
