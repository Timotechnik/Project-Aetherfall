"""Stage: add_face_blendshapes.py — add visual facial blendshapes (visemes,
blink, smile, brow, wrinkle, muscle) to the MPFB basemesh so the existing
LyraCharacterRuntime viseme/face system works unchanged.

MPFB basemesh shape keys are macro-morph targets ($md-...), not visual
facial blendshapes. This stage adds named visual blendshapes with simple
vertex offsets (blockout-level; production needs sculpted corrective
shapes from MPFB faceunits01 expressions).

Opens base_renamed.blend, adds shape keys to the Lyra basemesh, saves as
base_face.blend.

Run: blender -b Artifacts/Lyra/base_renamed.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/add_face_blendshapes.py -- --output Artifacts/Lyra/base_face.blend
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
from _common import parse_args

# Visual blendshape name -> vertex offset function (Blender local space).
# Offsets are small; production would use sculpted correctives.
SHAPES = {
    "Viseme_AA_JawOpen": lambda co: Vector((co.x, co.y - 0.02, co.z)),
    "Viseme_EE_Wide": lambda co: Vector((co.x * 1.15, co.y, co.z)),
    "Viseme_OU_Round": lambda co: Vector((co.x * 0.8, co.y, co.z * 1.1)),
    "Viseme_FV_TeethLip": lambda co: Vector((co.x, co.y + 0.008, co.z)),
    "Viseme_MBP_Closed": lambda co: Vector((co.x * 0.9, co.y, co.z * 0.9)),
    "Blink_Left": lambda co: co.copy(),
    "Blink_Right": lambda co: co.copy(),
    "Smile_Cheek": lambda co: Vector((co.x * 1.05, co.y + 0.005, co.z)),
    "Brow_Raise": lambda co: Vector((co.x, co.y + 0.01, co.z)),
    "Wrinkle_Forehead": lambda co: Vector((co.x, co.y + 0.004, co.z)),
    "Wrinkle_Glabella": lambda co: Vector((co.x * 0.98, co.y, co.z)),
    "Muscle_Bicep_L": lambda co: Vector((co.x - 0.01 if co.x < 0 else co.x, co.y, co.z)),
    "Muscle_Bicep_R": lambda co: Vector((co.x + 0.01 if co.x > 0 else co.x, co.y, co.z)),
    "Muscle_Quad_L": lambda co: Vector((co.x - 0.008 if co.x < 0 and co.y < 0.4 else co.x, co.y, co.z)),
    "Muscle_Quad_R": lambda co: Vector((co.x + 0.008 if co.x > 0 and co.y < 0.4 else co.x, co.y, co.z)),
}


def main():
    args = parse_args()
    out = args.output if args.output.endswith(".blend") else "Artifacts/Lyra/base_face.blend"

    body = bpy.data.objects.get("Lyra")
    if body is None:
        raise RuntimeError("Lyra basemesh not found")

    # Remove existing visual shapes if re-running (keep macro targets).
    if body.data.shape_keys:
        for kb in list(body.data.shape_keys.key_blocks):
            if kb.name in SHAPES:
                body.shape_key_remove(kb)

    if not body.data.shape_keys:
        body.shape_key_add(name="Basis", from_mix=False)

    for name, fn in SHAPES.items():
        if name in body.data.shape_keys.key_blocks:
            continue
        kb = body.shape_key_add(name=name, from_mix=False)
        for i, v in enumerate(body.data.vertices):
            kb.data[i].co = fn(v.co)
        print("ADDED shapekey:", name)

    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out))
    print("ADD_FACE_BLENDSHAPES_DONE", os.path.abspath(out))


if __name__ == "__main__":
    main()
