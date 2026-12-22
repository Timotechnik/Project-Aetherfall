"""Anatomical field pass: adds structural detail to the evaluated face/body.

Displacements are sub-millimetre to ~1.2 mm and are written coherently into
Basis and every shape key, so rig, expressions and animation are preserved.
"""

import os
import sys

sys.path.append(os.path.dirname(os.path.abspath(__file__)))

import bpy

from _common import parse_args
from anatomy_lib import apply_anatomy, symmetric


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


def hand_ops(rig):
    """Knuckle and joint definition driven by the actual finger bones."""
    ops = []
    if rig is None:
        return ops
    for bone in rig.data.bones:
        name = bone.name
        if not name.startswith(("Finger", "Thumb")):
            continue
        if not (name.endswith(".Left") or name.endswith(".Right")):
            continue
        head = rig.matrix_world @ bone.head_local
        ops.append(dict(center=tuple(head), radii=(0.009, 0.009, 0.009),
                        amount=0.0007, direction="normal", label="knuckle"))
    return ops


def main():
    args = parse_args()
    body = bpy.data.objects.get("Lyra")
    if not body or not body.data.shape_keys:
        raise RuntimeError("Lyra body with shape keys not found")
    rig = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    report = []
    total = apply_anatomy(body, anatomy_ops() + hand_ops(rig), report=report)
    for label, count in report:
        print("ANATOMY %s verts=%d" % (label, count))
    print("ANATOMY_DONE displaced_vertices=%d keys=%d" % (total, len(body.data.shape_keys.key_blocks)))
    output = args.output
    if output:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(output), compress=True)


if __name__ == "__main__":
    main()
