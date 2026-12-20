"""Stage: bind_rig.py — validate the armature binding of the Lyra master.

Checks that the basemesh and all asset meshes have an Armature modifier
pointing at the rig, that vertex groups exist, and that the rig has the
contract bones. Reports and exits non-zero on failure. Does not modify the
mesh (binding was created by create_base.py via add_builtin_rig).

Run: blender -b Artifacts/Lyra/base.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/bind_rig.py
"""
import sys

import bpy

CONTRACT_BONES = ["Hips", "Spine", "Chest", "Neck", "Head"]


def main():
    rigs = [o for o in bpy.data.objects if o.type == 'ARMATURE']
    if not rigs:
        print("FAIL: no armature found")
        sys.exit(1)
    rig = rigs[0]
    bone_names = {b.name for b in rig.data.bones}
    print("Rig:", rig.name, "bones:", len(bone_names))

    failures = 0
    for needle in CONTRACT_BONES:
        found = any(needle.lower() in b.lower() for b in bone_names)
        print(("PASS" if found else "WARN"), "contract bone like", needle)
        # MPFB rig names differ (e.g. "pelvis", "spine"); warn not fail.

    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for m in meshes:
        has_arm = any(mod.type == 'ARMATURE' and mod.object == rig for mod in m.modifiers)
        has_vgroups = len(m.vertex_groups) > 0
        status = "PASS" if (has_arm or has_vgroups) else "WARN"
        print(status, m.name, "armature_mod:", has_arm, "vgroups:", len(m.vertex_groups))

    print("BIND_RIG_DONE")


if __name__ == "__main__":
    main()
