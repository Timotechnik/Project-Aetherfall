#!/usr/bin/env python3
"""Render sequential Blender sources for matched Blender/Unity comparisons.

The script opens the separate baked masters read-only, computes one common
bounds target and distance per weapon, and writes native-resolution PNGs plus a
camera CSV for the Unity capture harness.  It never saves over a .blend file.
"""
from __future__ import annotations

import argparse
import csv
import math
from pathlib import Path
import sys

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools"))
from build_weapon_blender import (  # noqa: E402
    WEAPONS, bp, point_at, configure_review_background, model_objects,
)

VIEWS = {
    "hero": (1.5, .8, 1.5),
    "side": (1.8, .25, .10),
    "front": (.45, .35, 1.8),
}


def unbp(point):
    """Inverse of the project's Unity-to-Blender coordinate conversion."""
    return Vector((-point.x, point.z, -point.y))


def bounds(root):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    points = []
    for obj in model_objects(root):
        if obj.type != "MESH":
            continue
        evaluated = obj.evaluated_get(depsgraph)
        points.extend(evaluated.matrix_world @ Vector(corner) for corner in evaluated.bound_box)
    if not points:
        raise RuntimeError("No mesh bounds")
    mins = Vector((min(p.x for p in points), min(p.y for p in points), min(p.z for p in points)))
    maxs = Vector((max(p.x for p in points), max(p.y for p in points), max(p.z for p in points)))
    center = (mins + maxs) * .5
    radius = max((p - center).length for p in points)
    return center, radius


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--resolution", type=int, default=3840)
    parser.add_argument("--samples", type=int, default=32)
    parser.add_argument("--only", type=int, choices=range(5))
    parser.add_argument("--views", default="hero,side,front")
    parser.add_argument("--output", type=Path,
                        default=ROOT / "docs/weapon-photorealism/v4/comparisons-4k/sources/blender")
    parser.add_argument("--camera-csv", type=Path,
                        default=ROOT / "docs/weapon-photorealism/v4/comparisons-4k/camera.csv")
    parser.add_argument("--master-root", type=Path,
                        default=ROOT / "art/weapon-photorealism/blender/baked")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    if args.resolution < 16 or args.samples < 1:
        raise ValueError("Resolution and samples must be positive")
    view_names = args.views.split(",")
    if any(view not in VIEWS for view in view_names):
        raise ValueError(f"Unknown views: {view_names}")
    args.output.mkdir(parents=True, exist_ok=True)
    args.camera_csv.parent.mkdir(parents=True, exist_ok=True)
    rows = []
    for index, slug, title in WEAPONS:
        if args.only is not None and index != args.only:
            continue
        master = args.master_root / f"Weapon{index}_{slug}.blend"
        if not master.is_file():
            raise FileNotFoundError(master)
        bpy.ops.wm.open_mainfile(filepath=str(master))
        scene = bpy.context.scene
        root = bpy.data.objects.get("DetailedWeapon")
        if root is None:
            raise RuntimeError(f"Missing DetailedWeapon root in {master}")
        center, radius = bounds(root)
        target = unbp(center)
        floor = bpy.data.objects.get("Studio floor (not exported)")
        if floor:
            floor.hide_render = True
        configure_review_background(scene)
        scene.render.engine = "CYCLES"
        scene.cycles.device = "CPU"
        scene.cycles.samples = args.samples
        scene.cycles.use_denoising = True
        scene.render.resolution_x = args.resolution
        scene.render.resolution_y = round(args.resolution * 9 / 16)
        scene.render.resolution_percentage = 100
        scene.render.image_settings.file_format = "PNG"
        scene.render.image_settings.color_mode = "RGBA"
        scene.view_settings.view_transform = "AgX"
        camera = scene.camera
        if camera is None:
            raise RuntimeError(f"Missing review camera in {master}")
        camera.data.type = "PERSP"
        camera.data.sensor_fit = "VERTICAL"
        camera.data.sensor_height = 24
        camera.data.lens = 12 / math.tan(math.radians(50) / 2)
        camera.data.clip_start = .01
        camera.data.clip_end = 100
        for view in view_names:
            direction = Vector(VIEWS[view]).normalized()
            distance = max(.20, radius / math.tan(math.radians(25)) * 1.10)
            position = target + direction * distance
            rows.append([index, slug, view, target.x, target.y, target.z, distance,
                         position.x, position.y, position.z, radius])
            camera.location = bp(position)
            point_at(camera, bp(target))
            scene.render.filepath = str(args.output / f"Weapon{index}_{slug}_{view}.png")
            print(f"MATCH_CAMERA {index} {view} radius={radius:.5f} distance={distance:.5f}", flush=True)
            bpy.ops.render.render(write_still=True)
    with args.camera_csv.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.writer(handle)
        writer.writerow(["index", "slug", "view", "target_x", "target_y", "target_z", "distance",
                         "position_x", "position_y", "position_z", "radius"])
        writer.writerows(rows)
    print("MATCH_CAMERA_CHAIN_DONE", flush=True)


if __name__ == "__main__":
    main()
