"""Stage: skin_assets.py — bind all asset meshes (hair, clothes, eyes,
teeth, tongue, eyebrows, eyelashes) to the Lyra armature so they export as
skinned meshes in the FBX (not static MeshFilters in Unity).

For each mesh child of the basemesh that lacks an Armature modifier, add
one pointing at the rig and parent to the rig with automatic weights (or
copy vertex groups from the basemesh via data transfer). Saves as
base_skinned.blend.

Run: blender -b Artifacts/Lyra/base_face.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/skin_assets.py -- --output Artifacts/Lyra/base_skinned.blend
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from _common import parse_args


def main():
    args = parse_args()
    out = args.output if args.output.endswith(".blend") else "Artifacts/Lyra/base_skinned.blend"

    rig = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
    if not rig:
        raise RuntimeError("No armature found")
    body = bpy.data.objects.get("Lyra")
    if not body:
        raise RuntimeError("Lyra basemesh not found")

    bound = 0
    for obj in bpy.data.objects:
        if obj.type != 'MESH' or obj == body:
            continue
        has_arm = any(m.type == 'ARMATURE' for m in obj.modifiers)
        if has_arm:
            continue
        # Add armature modifier and parent to rig (keep transform).
        mod = obj.modifiers.new("Armature", "ARMATURE")
        mod.object = rig
        world = obj.matrix_world.copy()
        obj.parent = rig
        obj.matrix_world = world
        # Copy vertex groups from basemesh by name where possible so the
        # asset follows the same bones. Simple approach: automatic weights.
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        rig.select_set(True)
        bpy.context.view_layer.objects.active = rig
        try:
            bpy.ops.object.parent_set(type="ARMATURE_AUTO")
        except Exception as e:
            print("WARN auto-weight failed for", obj.name, e)
        bound += 1
        print("BOUND asset:", obj.name)

    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out))
    print("SKIN_ASSETS_DONE bound:", bound, "->", os.path.abspath(out))


if __name__ == "__main__":
    main()
