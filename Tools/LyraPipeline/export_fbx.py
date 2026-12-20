"""Stage: export_fbx.py — export a runtime FBX from the master .blend.

Creates a character copy, bakes modifiers and removes helpers (per MPFB
script sample 10), then exports FBX with -Z forward / Y up, no leaf bones.
The master .blend is left untouched.

Run: blender -b Artifacts/Lyra/base.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/export_fbx.py -- --fbx Artifacts/Lyra/Lyra.fbx
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from _common import enable_mpfb, get_services, parse_args


def main():
    args = parse_args()
    enable_mpfb()
    S = get_services()
    ExportService = S["ExportService"]
    ObjectService = S["ObjectService"]

    # Find the Lyra root (the basemesh human object).
    root = bpy.data.objects.get("Lyra")
    if root is None:
        # Fallback: first mesh with many vertices.
        meshes = [o for o in bpy.data.objects if o.type == 'MESH']
        root = max(meshes, key=lambda o: len(o.data.vertices)) if meshes else None
    if root is None:
        raise RuntimeError("Lyra root not found in scene")

    # Create export copy and bake modifiers/remove helpers.
    export_root = ExportService.create_character_copy(root, name_suffix="_export")
    basemesh = ObjectService.find_object_of_type_amongst_nearest_relatives(export_root, "Basemesh")
    target = basemesh if basemesh else export_root
    ExportService.bake_modifiers_remove_helpers(
        target, bake_masks=True, bake_subdiv=True, remove_helpers=True, also_proxy=True)

    # Select export hierarchy only.
    bpy.ops.object.select_all(action="DESELECT")
    export_root.select_set(True)
    for child in ObjectService.get_list_of_children(export_root):
        child.select_set(True)
    bpy.context.view_layer.objects.active = export_root

    os.makedirs(os.path.dirname(args.fbx), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.abspath(args.fbx),
        use_selection=True,
        add_leaf_bones=False,
        bake_anim=False,
        axis_forward="-Z",
        axis_up="Y")
    print("EXPORT_FBX_DONE", os.path.abspath(args.fbx))


if __name__ == "__main__":
    main()
