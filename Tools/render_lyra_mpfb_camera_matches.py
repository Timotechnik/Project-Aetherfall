#!/usr/bin/env python3
"""Render 4K Blender sources of the Lyra blockout for matched comparison.

Opens the baked Lyra master, sets up a neutral studio (CPU Cycles), and
renders hero/side/front/full views at 3840x2160 with a camera CSV for the
Unity capture harness. Read-only: never saves over the .blend.

Run: blender --background --python Tools/render_lyra_camera_matches.py
"""
from __future__ import annotations

import argparse
import csv
import math
import sys
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[1]
MASTER = ROOT / "Artifacts" / "Lyra" / "base_face.blend"
OUT = ROOT / "docs" / "character-photorealism" / "lyra" / "comparisons-4k-mpfb" / "sources" / "blender"
CSV = ROOT / "docs" / "character-photorealism" / "lyra" / "comparisons-4k-mpfb" / "camera.csv"

VIEWS = {
    "hero": (1.5, 0.8, 1.5),
    "side": (1.8, 0.25, 0.10),
    "front": (0.45, 0.35, 1.8),
    "full": (0.2, 0.1, 2.2),
}


def bp(p):
    return Vector((-p[0], -p[2], p[1]))


def unbp(p):
    return Vector((-p.x, p.z, -p.y))


def point_at(obj, target):
    direction = target - obj.location
    obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def bounds(root):
    deps = bpy.context.evaluated_depsgraph_get()
    pts = []
    # Use all mesh objects in the scene (MPFB assets are siblings of the
    # basemesh, not children).
    for obj in bpy.data.objects:
        if obj.type != 'MESH':
            continue
        ev = obj.evaluated_get(deps)
        pts.extend(ev.matrix_world @ Vector(c) for c in ev.bound_box)
    if not pts:
        raise RuntimeError("No mesh bounds")
    mins = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    maxs = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center = (mins + maxs) * 0.5
    radius = max((p - center).length for p in pts)
    return center, radius


def area_light(name, loc, target, energy, color, size):
    ld = bpy.data.lights.new(name, "AREA")
    ld.energy = energy
    ld.color = color
    ld.size = size
    lo = bpy.data.objects.new(name, ld)
    bpy.context.collection.objects.link(lo)
    lo.location = bp(loc)
    point_at(lo, bp(target))
    return lo


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--resolution", type=int, default=3840)
    parser.add_argument("--samples", type=int, default=32)
    parser.add_argument("--views", default="hero,side,front,full")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

    OUT.mkdir(parents=True, exist_ok=True)
    CSV.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(MASTER))
    scene = bpy.context.scene
    root = bpy.data.objects.get("Lyra") or bpy.data.objects.get("LyraRig") or bpy.data.objects.get("LyraBody")
    if root is None:
        raise RuntimeError("Lyra root not found in master")
    center, radius = bounds(root)
    target = unbp(center)

    # Neutral studio lighting (CPU Cycles).
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = args.samples
    scene.cycles.use_denoising = True
    scene.render.resolution_x = args.resolution
    scene.render.resolution_y = args.resolution * 9 // 16
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX"
    if scene.world is None:
        scene.world = bpy.data.worlds.new("LyraStudioWorld")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.055, 0.065, 0.080, 1)
    bg.inputs["Strength"].default_value = 0.24
    area_light("Key", (1.4, 1.8, 1.2), (0, 0, 0.1), 340, (1.0, 0.92, 0.82), 5.0)
    area_light("Fill", (-1.4, 0.8, -0.8), (0, 0, 0.1), 180, (0.58, 0.70, 1.0), 5.0)
    area_light("Rim", (0.4, 1.2, -1.5), (0, 0, 0.15), 260, (0.68, 0.80, 1.0), 4.0)

    cam_data = bpy.data.cameras.new("MatchCam")
    cam = bpy.data.objects.new("MatchCam", cam_data)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam
    cam_data.lens = 12 / math.tan(math.radians(50) / 2)
    cam_data.clip_start = 0.01
    cam_data.clip_end = 100

    rows = []
    for view in args.views.split(","):
        if view not in VIEWS:
            continue
        direction = Vector(VIEWS[view]).normalized()
        distance = max(0.5, radius / math.tan(math.radians(25)) * 1.10)
        position = target + direction * distance
        rows.append(["lyra", view, target.x, target.y, target.z, distance,
                     position.x, position.y, position.z, radius])
        cam.location = bp(position)
        point_at(cam, bp(target))
        scene.render.filepath = str(OUT / f"Lyra_{view}.png")
        print(f"LYRA_MATCH {view} radius={radius:.4f} dist={distance:.4f}", flush=True)
        bpy.ops.render.render(write_still=True)

    with CSV.open("w", newline="", encoding="utf-8") as h:
        w = csv.writer(h)
        w.writerow(["slug", "view", "target_x", "target_y", "target_z", "distance",
                    "position_x", "position_y", "position_z", "radius"])
        w.writerows(rows)
    print("LYRA_MATCH_CHAIN_DONE", flush=True)


if __name__ == "__main__":
    main()
