"""Anatomical field pass: adds structural detail to the evaluated face/body.

Displacements are sub-millimetre to ~1.2 mm and are written coherently into
Basis and every shape key, so rig, expressions and animation are preserved.
"""

import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))

import bpy
from mathutils.kdtree import KDTree

from _common import parse_args
from anatomy_lib import apply_anatomy, evaluated_coords, symmetric


def anatomy_ops():
    ops = []
    # --- brow ridge and orbital region -----------------------------------
    ops += symmetric((0.036, -0.175, 2.055), (0.045, 0.022, 0.014), 0.0012, label="brow_ridge")
    ops += symmetric((0.062, -0.155, 2.050), (0.020, 0.020, 0.012), 0.0008, label="brow_tail")
    ops += symmetric((0.045, -0.165, 2.025), (0.028, 0.020, 0.014), -0.0007, label="orbit_hollow")
    # --- midface ----------------------------------------------------------
    ops += symmetric((0.062, -0.130, 1.995), (0.032, 0.030, 0.024), 0.0012, label="cheekbone")
    ops += symmetric((0.045, -0.140, 1.970), (0.025, 0.025, 0.020), -0.0006, label="cheek_hollow")
    ops += symmetric((0.000, -0.168, 2.020), (0.014, 0.020, 0.030), -0.0006, label="nose_bridge_narrow")
    ops += symmetric((0.000, -0.190, 1.985), (0.012, 0.018, 0.012), 0.0008, label="nose_tip")
    ops += symmetric((0.014, -0.172, 1.972), (0.009, 0.012, 0.009), 0.0007, label="nose_wing")
    # --- mouth and jaw ----------------------------------------------------
    ops += symmetric((0.000, -0.168, 1.968), (0.005, 0.012, 0.008), -0.0006, label="philtrum")
    ops += symmetric((0.000, -0.168, 1.958), (0.014, 0.012, 0.007), 0.0008, label="upper_lip")
    ops += symmetric((0.000, -0.168, 1.948), (0.012, 0.012, 0.007), 0.0007, label="lower_lip")
    ops += symmetric((0.000, -0.175, 1.932), (0.016, 0.015, 0.014), 0.0009, label="chin")
    ops += symmetric((0.058, -0.100, 1.940), (0.025, 0.030, 0.020), 0.0008, label="jaw")
    # --- torso landmarks (upper body only, hands untouched) ---------------
    ops += symmetric((0.075, -0.060, 1.800), (0.050, 0.030, 0.020), 0.0008, label="collarbone")
    return ops


def _finger_frame(bone, matrix_world):
    head = matrix_world @ bone.head_local
    tail = matrix_world @ bone.tail_local
    axis = tail - head
    if axis.length < 1e-6 or bone.parent is None:
        return None
    axis.normalize()
    incoming = head - (matrix_world @ bone.parent.head_local)
    incoming = incoming - axis * incoming.dot(axis)
    if incoming.length < 1e-6:
        return None
    dorsal = -incoming.normalized()
    v = axis.cross(dorsal)
    if v.length < 1e-6:
        return None
    v.normalize()
    return head, tail, axis, dorsal, v


def hand_ops(rig, find_surface):
    """Knuckles, nail folds, joint creases and extensor tendons from rig bones."""
    ops = []
    if rig is None:
        return ops
    mw = rig.matrix_world

    def on_surface(probe):
        loc, _idx, _dist = find_surface(probe)
        return loc

    for bone in rig.data.bones:
        name = bone.name
        if not name.startswith(("Finger", "Thumb")):
            continue
        if not (name.endswith(".Left") or name.endswith(".Right")):
            continue
        head = mw @ bone.head_local
        ops.append(dict(center=tuple(head), radii=(0.009, 0.009, 0.009),
                        amount=0.0007, direction="normal", label="knuckle"))
        frame = _finger_frame(bone, mw)
        if frame is None:
            continue
        head, tail, axis, dorsal, v = frame
        basis = (dorsal, v, axis)
        if name.endswith(("_3.Left", "_3.Right")):
            nail_in = tail - axis * 0.005
            fold_center = on_surface(nail_in + dorsal * 0.012)
            ops.append(dict(kind="ring", center=tuple(fold_center),
                            axis=tuple(dorsal), u=tuple(axis), radii=(0.0037, 0.0055),
                            tube=0.0024, axial=0.0024, amount=0.00045,
                            direction="normal", label="nail_fold"))
            epi_center = on_surface(nail_in - axis * 0.0040 + dorsal * 0.012)
            ops.append(dict(center=tuple(epi_center), frame=basis,
                            radii=(0.0018, 0.0032, 0.0026), amount=0.00030,
                            direction="normal", label="eponychium"))
        elif "_2." in name:
            crease_center = on_surface(head + dorsal * 0.012)
            ops.append(dict(kind="ring", center=tuple(crease_center),
                            axis=tuple(axis), u=tuple(dorsal), radii=(0.0055, 0.0055),
                            tube=0.0018, axial=0.0020, amount=-0.00035,
                            direction="normal", label="joint_crease"))
            pad_center = on_surface(head - axis * 0.0025 + dorsal * 0.012)
            ops.append(dict(center=tuple(pad_center), frame=basis,
                            radii=(0.0020, 0.0030, 0.0042), amount=0.00030,
                            direction="normal", label="joint_pad"))
        elif "_1." in name:
            fold_center = on_surface(head - axis * 0.0015 + dorsal * 0.012)
            ops.append(dict(kind="ring", center=tuple(fold_center),
                            axis=tuple(axis), u=tuple(dorsal), radii=(0.0065, 0.0075),
                            tube=0.0020, axial=0.0020, amount=-0.00035,
                            direction="normal", label="mcp_fold"))
            if name.startswith("Finger"):
                tendon_center = on_surface(head - axis * 0.018 + dorsal * 0.012)
                ops.append(dict(center=tuple(tendon_center), frame=basis,
                                radii=(0.0025, 0.0035, 0.018), amount=0.00040,
                                direction="normal", label="extensor_tendon"))
            else:
                pad_center = on_surface(head - axis * 0.012 - dorsal * 0.012 - v * 0.006)
                ops.append(dict(center=tuple(pad_center), frame=basis,
                                radii=(0.0040, 0.0080, 0.014), amount=0.00060,
                                direction="normal", label="thenar_pad"))
    return ops


def main():
    args = parse_args()
    body = bpy.data.objects.get("Lyra")
    if not body or not body.data.shape_keys:
        raise RuntimeError("Lyra body with shape keys not found")
    rig = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    coords = evaluated_coords(body)
    kd = KDTree(len(coords))
    for index, point in enumerate(coords):
        kd.insert(point, index)
    kd.balance()
    report = []
    total = apply_anatomy(body, anatomy_ops() + hand_ops(rig, kd.find), report=report)
    for label, count in report:
        print("ANATOMY %s verts=%d" % (label, count))
    print("ANATOMY_DONE displaced_vertices=%d keys=%d" % (total, len(body.data.shape_keys.key_blocks)))
    output = args.output
    if output:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(output), compress=True)


if __name__ == "__main__":
    main()
