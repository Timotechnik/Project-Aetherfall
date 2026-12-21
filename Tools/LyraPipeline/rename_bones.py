"""Stage: rename_bones.py — rename MPFB rig bones to the existing Lyra
contract bone names so the existing runtime components (LyraCharacterRuntime,
LyraHandIK, etc.) work unchanged with the MPFB character.

Opens base.blend, renames bones per the mapping table, adds missing contract
bones (Eye.L/R, Jaw) as children of Head, and saves as base_renamed.blend.
The original base.blend is left untouched.

Run: blender -b Artifacts/Lyra/base.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/rename_bones.py -- --output Artifacts/Lyra/base_renamed.blend
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
from _common import parse_args

# MPFB bone name -> Lyra contract bone name.
BONE_MAP = {
    "pelvis": "Hips",
    "spine_01": "Spine",
    "spine_02": "Chest",
    "spine_03": "Chest",
    "neck_01": "Neck",
    "head": "Head",
    "upperarm_l": "UpperArm.Left", "upperarm_r": "UpperArm.Right",
    "lowerarm_l": "LowerArm.Left", "lowerarm_r": "LowerArm.Right",
    "hand_l": "Hand.Left", "hand_r": "Hand.Right",
    "thigh_l": "Thigh.Left", "thigh_r": "Thigh.Right",
    "calf_l": "Calf.Left", "calf_r": "Calf.Right",
    "foot_l": "Foot.Left", "foot_r": "Foot.Right",
    "ball_l": "Toe0.Left", "ball_r": "Toe0.Right",
}
# Fingers: MPFB (index/middle/ring/pinky)_0N_l/r -> Finger{0-3}_0N Left/Right.
FINGER_MAP = {"index": 0, "middle": 1, "ring": 2, "pinky": 3}
for mpfb_name, idx in FINGER_MAP.items():
    for seg in (1, 2, 3):
        for side, sfx in (("l", "Left"), ("r", "Right")):
            BONE_MAP[f"{mpfb_name}_0{seg}_{side}"] = f"Finger{idx}_{seg}.{sfx}"
# Thumbs: thumb_0N_l/r -> Thumb_N.Left/Right (contract has Thumb_1/Thumb_2).
for seg in (1, 2, 3):
    for side, sfx in (("l", "Left"), ("r", "Right")):
        BONE_MAP[f"thumb_0{seg}_{side}"] = f"Thumb_{min(seg,2)}.{sfx}"


def main():
    args = parse_args()
    out = args.output if args.output.endswith(".blend") else "Artifacts/Lyra/base_renamed.blend"

    rigs = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    if not rigs:
        raise RuntimeError("No armature found")
    rig = rigs[0]

    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    eb = rig.data.edit_bones
    renamed = 0
    for old, new in BONE_MAP.items():
        if old in eb and new not in eb:
            eb[old].name = new
            renamed += 1
    bpy.ops.object.mode_set(mode="OBJECT")
    print("RENAMED bones:", renamed)

    # Add missing contract bones as children of Head (Eye.L/R, Jaw).
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    head = eb.get("Head")
    if head:
        for name, offset in (("Eye.Left", Vector((0.03, -0.09, 0.05))),
                             ("Eye.Right", Vector((-0.03, -0.09, 0.05))),
                             ("Jaw", Vector((0.0, -0.05, -0.08)))):
            if name not in eb:
                b = eb.new(name)
                b.head = head.head + offset
                b.tail = head.head + offset * 2
                b.parent = head
                print("ADDED bone:", name)
    bpy.ops.object.mode_set(mode="OBJECT")

    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out, compress=True))
    print("RENAME_BONES_DONE", os.path.abspath(out))


if __name__ == "__main__":
    main()
