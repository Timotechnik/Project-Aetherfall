"""Stage: render_compare.py — render Lyra master comparison views (Cycles CPU).

Renders full-body front/side/back/45°, face close-up, hands, and a wireframe
view at configurable resolution. Writes PNGs + a camera/light manifest JSON.
Start with 960x540 preview, then 4K.

Run: blender -b Artifacts/Lyra/base.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/render_compare.py -- --resolution 960 --samples 32 \
       --output Artifacts/Lyra/renders
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
from _common import parse_args

VIEWS = {
    "full_front": (0.0, 0.1, 2.4),
    "full_side": (2.4, 0.1, 0.0),
    "full_back": (0.0, 0.1, -2.4),
    "full_45": (1.7, 0.3, 1.7),
    "face": (0.3, 1.55, 0.9),
    "hands": (0.6, 0.9, 0.9),
}


def bp(p):
    return Vector((-p[0], -p[2], p[1]))


def point_at(obj, target):
    d = target - obj.location
    obj.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def area_light(name, loc, target, energy, color, size):
    ld = bpy.data.lights.new(name, "AREA")
    ld.energy = energy
    ld.color = color
    ld.size = size
    lo = bpy.data.objects.new(name, ld)
    bpy.context.collection.objects.link(lo)
    lo.location = bp(loc)
    point_at(lo, bp(target))


def scene_bounds():
    """World-space bounds of all mesh objects."""
    deps = bpy.context.evaluated_depsgraph_get()
    pts = []
    for obj in bpy.data.objects:
        if obj.type != 'MESH':
            continue
        ev = obj.evaluated_get(deps)
        pts.extend(ev.matrix_world @ Vector(c) for c in ev.bound_box)
    if not pts:
        return Vector((0, 1, 0)), 1.0
    mins = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    maxs = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center = (mins + maxs) * 0.5
    radius = max((p - center).length for p in pts)
    return center, radius


def main():
    args = parse_args()
    res = args.resolution
    samples = args.samples
    out_dir = args.output
    os.makedirs(out_dir, exist_ok=True)

    center, radius = scene_bounds()
    print("SCENE BOUNDS center:", tuple(center), "radius:", radius)

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.render.resolution_x = res
    scene.render.resolution_y = res * 9 // 16
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX"
    if scene.world is None:
        scene.world = bpy.data.worlds.new("LyraWorld")
    scene.world.use_nodes = True
    bg = scene.world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.05, 0.06, 0.08, 1)
    bg.inputs["Strength"].default_value = 0.3

    area_light("Key", (1.4, 1.8, 1.2), (0, 0, 1.0), 400, (1.0, 0.92, 0.82), 3.0)
    area_light("Fill", (-1.4, 0.8, -0.8), (0, 0, 1.0), 200, (0.58, 0.70, 1.0), 3.0)
    area_light("Rim", (0.4, 1.2, -1.5), (0, 0, 1.2), 300, (0.68, 0.80, 1.0), 2.5)

    cam_data = bpy.data.cameras.new("RenderCam")
    cam = bpy.data.objects.new("RenderCam", cam_data)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam
    cam_data.lens = 50
    cam_data.clip_start = 0.01
    cam_data.clip_end = 100

    manifest = {"views": [], "resolution": [res, res * 9 // 16], "samples": samples,
                "center": list(center), "radius": radius}
    # Camera distance based on radius so the full body fits in frame.
    dist = radius / math.tan(math.radians(25)) * 1.35
    # View directions in Blender space (Z up). bp() converts Unity-style input.
    view_dirs = {
        "full_front": Vector((0, -1, 0.1)),   # Blender -Y is Unity +Z (front)
        "full_side": Vector((1, 0, 0.1)),
        "full_back": Vector((0, 1, 0.1)),
        "full_45": Vector((0.7, -0.7, 0.15)),
        "face": Vector((0.3, -1, 0.05)),
        "hands": Vector((0.5, -1, -0.3)),
    }
    for name, vdir in view_dirs.items():
        vdir = vdir.normalized()
        if name == "face":
            tgt = center + Vector((0, 0, radius * 0.55))  # upper body/head area
            d = dist * 0.45
        elif name == "hands":
            tgt = center + Vector((0, 0, -radius * 0.1))
            d = dist * 0.5
        else:
            tgt = center
            d = dist
        cam.location = tgt + vdir * d
        point_at(cam, tgt)
        scene.render.filepath = os.path.join(out_dir, f"lyra_{name}.png")
        bpy.ops.render.render(write_still=True)
        manifest["views"].append({"name": name, "camera_location": list(cam.location),
                                  "target": list(tgt), "file": scene.render.filepath})
        print("RENDERED", name)

    with open(os.path.join(out_dir, "render_manifest.json"), "w") as f:
        json.dump(manifest, f, indent=2)
    print("RENDER_COMPARE_DONE", out_dir)


if __name__ == "__main__":
    main()
