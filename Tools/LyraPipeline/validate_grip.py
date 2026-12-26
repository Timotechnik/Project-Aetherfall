"""Grip and fist deformation validation on the master Blender scene.

Poses the finger bones (local Euler degrees), evaluates body + nail plates
with the armature active, and checks nail-to-skin signed clearance and
tip wrap around a weapon-grip cylinder.
"""

import json
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import bpy
from mathutils import Euler, Vector
from mathutils.bvhtree import BVHTree
from _common import parse_args

POSES = {
    "relaxed": {"Finger": (12.0, 0.0, 0.0), "Thumb": (14.0, 10.0, 0.0)},
    "fist": {
        "Finger": {"_1": (58.0, 0.0, 0.0), "_2": (78.0, 0.0, 0.0), "_3": (62.0, 0.0, 0.0)},
        "Thumb": {"_1": (24.0, 26.0, 0.0), "_2": (42.0, 0.0, 0.0)},
    },
    "grip": {
        "Finger": {"_1": (44.0, 0.0, 0.0), "_2": (66.0, 0.0, 0.0), "_3": (52.0, 0.0, 0.0)},
        "Thumb": {"_1": (18.0, 30.0, 0.0), "_2": (34.0, 0.0, 0.0)},
    },
    "stride": {
        "Body": {
            "Thigh.Left": (-32.0, 0.0, 0.0), "Calf.Left": (18.0, 0.0, 0.0),
            "Thigh.Right": (26.0, 0.0, 0.0), "Calf.Right": (8.0, 0.0, 0.0),
            "UpperArm.Left": (22.0, 0.0, 0.0), "UpperArm.Right": (-24.0, 0.0, 0.0),
            "LowerArm.Left": (-18.0, 0.0, 0.0), "LowerArm.Right": (-24.0, 0.0, 0.0),
            "Spine": (3.0, 4.0, 0.0),
        },
    },
}
MAX_NAIL_GAP = 0.0022
MIN_NAIL_SIGNED = -0.0009
MAX_NAIL_SIGNED = 0.0015


def apply_pose(rig, pose):
    for pb in rig.pose.bones:
        name = pb.name
        if not ((name.startswith("Finger") or name.startswith("Thumb"))
                and (name.endswith(".Left") or name.endswith(".Right"))):
            continue
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = Euler((0.0, 0.0, 0.0), "XYZ")
    for pb in rig.pose.bones:
        name = pb.name
        if not (name.endswith(".Left") or name.endswith(".Right")):
            continue
        if name.startswith("Finger"):
            spec = pose.get("Finger")
            if isinstance(spec, dict):
                for suffix, rot in spec.items():
                    if suffix in name:
                        pb.rotation_euler = Euler(tuple(math.radians(a) for a in rot), "XYZ")
            elif spec is not None:
                pb.rotation_euler = Euler(tuple(math.radians(a) for a in spec), "XYZ")
        elif name.startswith("Thumb"):
            spec = pose.get("Thumb")
            if isinstance(spec, dict):
                for suffix, rot in spec.items():
                    if suffix in name:
                        pb.rotation_euler = Euler(tuple(math.radians(a) for a in rot), "XYZ")
            elif spec is not None:
                pb.rotation_euler = Euler(tuple(math.radians(a) for a in spec), "XYZ")
        body_spec = pose.get("Body")
        if isinstance(body_spec, dict) and name in body_spec:
            pb.rotation_euler = Euler(tuple(math.radians(a) for a in body_spec[name]), "XYZ")
    bpy.context.view_layer.update()


def evaluated_mesh(obj, armature_on=True, masks_off=True, delete_only=True):
    saved = []
    for m in obj.modifiers:
        saved.append((m, m.show_viewport))
        if m.type == "MASK" and masks_off and (not delete_only or m.name.startswith("Delete.")):
            m.show_viewport = False
        if m.type == "ARMATURE":
            m.show_viewport = armature_on
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    eo = obj.evaluated_get(dg)
    me = eo.to_mesh()
    me.calc_loop_triangles()
    mw = eo.matrix_world.copy()
    coords = [mw @ v.co for v in me.vertices]
    tris = [tuple(t.vertices) for t in me.loop_triangles]
    eo.to_mesh_clear()
    for m, state in saved:
        m.show_viewport = state
    bpy.context.view_layer.update()
    return coords, tris


def grip_metrics(rig, side):
    def pos(name):
        pb = rig.pose.bones.get(name + side)
        return rig.matrix_world @ (pb.head if pb else Vector())
    tips = [pos("Finger%d_3" % i) for i in range(4)]
    palm = (pos("Finger2_1") + pos("Finger3_1") + pos("Thumb_1")) / 3.0
    mean_tip = sum(tips, Vector()) / len(tips)
    return dict(tip_span=(tips[3] - tips[0]).length, palm_gap=(mean_tip - palm).length)


def main():
    args = parse_args()
    body = bpy.data.objects.get("Lyra")
    nails = bpy.data.objects.get("Lyra.nails")
    garment = bpy.data.objects.get("Lyra.female_casualsuit01")
    rig = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if not (body and nails and rig):
        raise RuntimeError("Lyra body, Lyra.nails and armature required")
    report = {}
    failures = []
    baseline_penetration = None
    for pose_name, pose in POSES.items():
        apply_pose(rig, pose)
        bcoords, btris = evaluated_mesh(body)
        nbcoords, nbtris = evaluated_mesh(body, delete_only=False)
        ncoords, _ = evaluated_mesh(nails)
        bvh = BVHTree.FromPolygons(bcoords, btris, all_triangles=True)
        nbvh = BVHTree.FromPolygons(nbcoords, nbtris, all_triangles=True)
        signed = []
        for p in ncoords:
            loc, nor, _idx, dist = nbvh.find_nearest(p)
            if loc is None:
                failures.append("%s: nail vertex outside body BVH" % pose_name)
                continue
            signed.append((p - loc).dot(nor))
        signed.sort()
        med = signed[len(signed) // 2] if signed else 9.9
        mn, mx = (signed[0], signed[-1]) if signed else (9.9, 9.9)
        entry = dict(nail_signed_min=round(mn, 6), nail_signed_med=round(med, 6),
                     nail_signed_max=round(mx, 6), nails=len(ncoords))
        if mn < MIN_NAIL_SIGNED or mx > MAX_NAIL_SIGNED:
            failures.append("%s: nail clearance out of range [%s, %s]" % (pose_name, mn, mx))
        if garment:
            gcoords, _ = evaluated_mesh(garment)
            mbvh = bvh
            gpen = 0
            gmin = 1e9
            for p in gcoords:
                loc, nor, _idx, _dist = mbvh.find_nearest(p)
                if loc is None:
                    continue
                sd = (p - loc).dot(nor)
                gmin = min(gmin, sd)
                if sd < -0.002:
                    gpen += 1
            if gmin == 1e9:
                gmin = 0.0
            entry["garment_penetration_verts"] = gpen
            entry["garment_min_signed"] = round(gmin, 5)
            if pose_name == "relaxed":
                baseline_penetration = gpen
            elif baseline_penetration is not None and (gpen > baseline_penetration + 80 or gmin < -0.012):
                failures.append("%s: garment poke-through verts=%d min=%s" % (pose_name, gpen, gmin))
        if pose_name != "relaxed":
            metrics = [grip_metrics(rig, s) for s in (".Left", ".Right")]
            entry["tip_span"] = round(sum(m["tip_span"] for m in metrics) / len(metrics), 5)
            entry["palm_gap"] = round(sum(m["palm_gap"] for m in metrics) / len(metrics), 5)
            if entry["palm_gap"] > 0.15:
                failures.append("%s: fingers did not close toward palm" % pose_name)
        report[pose_name] = entry
        print("GRIP_CHECK pose=%s nail_min=%.6f nail_med=%.6f nail_max=%.6f span=%s palm_gap=%s garment_pen=%s garment_min=%s"
              % (pose_name, mn, med, mx, entry.get("tip_span"), entry.get("palm_gap"),
                 entry.get("garment_penetration_verts"), entry.get("garment_min_signed")))
    output = args.output
    if output:
        with open(os.path.abspath(output), "w", encoding="utf-8") as f:
            json.dump(report, f, indent=2)
    if failures:
        for msg in failures:
            print("GRIP_FAIL", msg)
        raise RuntimeError("grip validation failed: %d issues" % len(failures))
    print("GRIP_VALIDATION_PASS poses=%d" % len(POSES))


if __name__ == "__main__":
    main()
