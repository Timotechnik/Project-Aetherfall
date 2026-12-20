"""Stage: export_fbx.py — export runtime FBX from the master .blend.

Selects all mesh and armature objects (the complete Lyra hierarchy) and
exports FBX with -Z forward / Y up, no leaf bones. The master .blend is
left untouched. Simpler and more reliable than the copy/bake service path
for a multi-mesh character.

Run: blender -b Artifacts/Lyra/base.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/export_fbx.py -- --fbx Artifacts/Lyra/Lyra.fbx
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from _common import parse_args


def main():
    args = parse_args()
    # Select all meshes and armatures (complete character hierarchy).
    bpy.ops.object.select_all(action="DESELECT")
    count = 0
    for obj in bpy.data.objects:
        if obj.type in ('MESH', 'ARMATURE'):
            obj.select_set(True)
            count += 1
    if count == 0:
        raise RuntimeError("No mesh/armature objects to export")
    # Set an active object for the exporter.
    arms = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    bpy.context.view_layer.objects.active = arms[0] if arms else bpy.data.objects[0]

    os.makedirs(os.path.dirname(args.fbx), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.abspath(args.fbx),
        use_selection=True,
        add_leaf_bones=False,
        bake_anim=False,
        axis_forward="-Z",
        axis_up="Y",
        mesh_smooth_type="FACE",
        use_mesh_modifiers=False)  # keep shape keys; applying modifiers removes them
    print("EXPORT_FBX_DONE", os.path.abspath(args.fbx), "objects:", count)


if __name__ == "__main__":
    main()
