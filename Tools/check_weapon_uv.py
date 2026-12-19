#!/usr/bin/env python3
"""Render UV checker views and record measurable mesh/UV statistics."""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import sys

import bpy

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools"))
from build_weapon_blender import WEAPONS, bp, point_at, select_only, frame_review_camera  # noqa: E402

OUT = ROOT / "docs" / "weapon-photorealism" / "uv"


def checker_material():
    mat = bpy.data.materials.new("UV checker review")
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    nodes.clear()
    out = nodes.new("ShaderNodeOutputMaterial")
    emission = nodes.new("ShaderNodeEmission")
    checker = nodes.new("ShaderNodeTexChecker")
    checker.inputs["Color1"].default_value = (0.8, 0.8, 0.8, 1)
    checker.inputs["Color2"].default_value = (0.025, 0.025, 0.025, 1)
    checker.inputs["Scale"].default_value = 38
    texcoord = nodes.new("ShaderNodeTexCoord")
    texcoord.location = (-620, 0)
    mat.node_tree.links.new(texcoord.outputs["UV"], checker.inputs["Vector"])
    mat.node_tree.links.new(checker.outputs["Color"], emission.inputs["Color"])
    mat.node_tree.links.new(emission.outputs[0], out.inputs["Surface"])
    return mat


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


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--resolution", type=int, default=960)
    parser.add_argument("--samples", type=int, default=8)
    parser.add_argument("--only", type=int, choices=range(5))
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    OUT.mkdir(parents=True, exist_ok=True)
    all_stats = []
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
        root = bpy.data.objects.get("DetailedWeapon")
        meshes = [o for o in descendants(root) if o.type == "MESH"]
        # Match the evaluated FBX export pass without saving over the editable
        # master.  Preserve the master atlas instead of generating new UVs.
        for obj in meshes:
            select_only([obj])
            for modifier in list(obj.modifiers):
                bpy.ops.object.modifier_apply(modifier=modifier.name)
        stats = {"index": index, "slug": slug, "mesh_objects": len(meshes), "meshes": []}
        checker = checker_material()
        for obj in meshes:
            uv_layers = list(obj.data.uv_layers)
            entry = {
                "name": obj.name,
                "vertices": len(obj.data.vertices),
                "polygons": len(obj.data.polygons),
                "uv_layers": len(uv_layers),
                "uv_bounds": None,
            }
            if uv_layers:
                coords = [uv_layers[0].data[loop.index].uv for loop in obj.data.loops]
                if coords:
                    entry["uv_bounds"] = {
                        "min_u": round(min(v.x for v in coords), 6), "max_u": round(max(v.x for v in coords), 6),
                        "min_v": round(min(v.y for v in coords), 6), "max_v": round(max(v.y for v in coords), 6),
                    }
                    if any(v.x < -0.000001 or v.x > 1.000001 or v.y < -0.000001 or v.y > 1.000001 for v in coords):
                        entry["error"] = "UV coordinates outside 0-1"
            else:
                entry["error"] = "missing UV layer"
            stats["meshes"].append(entry)
            obj.data.materials.clear()
            obj.data.materials.append(checker)
        errors = [entry["name"] + ": " + entry["error"] for entry in stats["meshes"] if entry.get("error")]
        if errors:
            raise RuntimeError("UV validation failed: " + "; ".join(errors))
        bounds = [entry["uv_bounds"] for entry in stats["meshes"] if entry.get("uv_bounds")]
        overlaps = []
        for i, first in enumerate(bounds):
            for second in bounds[i + 1:]:
                overlap_u = min(first["max_u"], second["max_u"]) - max(first["min_u"], second["min_u"])
                overlap_v = min(first["max_v"], second["max_v"]) - max(first["min_v"], second["min_v"])
                if overlap_u > 0.000001 and overlap_v > 0.000001:
                    overlaps.append((first, second))
        stats["uv_bounds_overlap_pairs"] = len(overlaps)
        if overlaps:
            raise RuntimeError(f"UV atlas has {len(overlaps)} overlapping object bounds")
        floor = bpy.data.objects.get("Studio floor (not exported)")
        if floor:
            floor.hide_render = True
        scene.world.node_tree.nodes.get("Background").inputs["Color"].default_value = (0.08, 0.08, 0.08, 1)
        camera = scene.camera
        camera.data.type = "ORTHO"
        camera.data.ortho_scale = (1.10, 1.45, 1.45, 1.45, 1.35)[index]
        camera.location = bp((1.65, 0.20, 0.05))
        point_at(camera, (0, 0, 0.02))
        frame_review_camera(camera, root)
        scene.render.filepath = str(OUT / f"Weapon{index}_{slug}_checker.png")
        bpy.ops.render.render(write_still=True)
        stats["uv_padding"] = "Weapon-wide atlas with unique padded object cells; smart-project islands inside meshes; mipmaps enabled in Unity texture importer"
        stats["source"] = "Original project-generated geometry; no external UV or mesh asset"
        all_stats.append(stats)
        print("UV", index, title, flush=True)
    (OUT / "mesh-stats.json").write_text(json.dumps(all_stats, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
