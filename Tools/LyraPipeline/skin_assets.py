"""Stage: skin_assets.py — cleanly bind all asset meshes (clothing, hair,
eyes, teeth, tongue, eyebrows, eyelashes) to the Lyra armature with zero
unweighted vertices and anatomically correct bone ownership.

Fixes the previous naive ARMATURE_AUTO bugs:
- Hair (long01) had 450 unweighted vertices and weights on Eye.Right/Thigh.Left.
- Teeth (teeth_base) had 630 unweighted vertices and weights on Eyes/Neck.
- Eyebrows/eyelashes were weighted to Eye.Left/Eye.Right instead of Head.

Binding rules:
- Clothing (female_casualsuit01): DATA_TRANSFER vertex group weights from the
  Lyra body mesh (excluding helper/Delete groups), normalized to 4 influences.
- Eyes (low-poly): left eye (x < 0) -> 100% Eye.Left, right eye -> 100% Eye.Right.
- Eyebrows (eyebrow001) & Eyelashes (eyelashes01): 100% Head.
- Tongue (tongue01): 100% Jaw.
- Teeth (teeth_base): lower arch -> 100% Jaw, upper arch -> 100% Head.
- Hair (long01): smooth blend by world Z between Head (scalp), Neck, and
  spine_03/Chest (ends draping over shoulders/back).

Run: blender -b Artifacts/Lyra/base_face.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/skin_assets.py -- --output Artifacts/Lyra/base_skinned.blend
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from _common import parse_args


def _clear_and_ensure_rig(obj, rig):
    world = obj.matrix_world.copy()
    obj.parent = rig
    obj.matrix_world = world
    for mod in list(obj.modifiers):
        if mod.type == "ARMATURE":
            obj.modifiers.remove(mod)
    arm = obj.modifiers.new("Armature", "ARMATURE")
    arm.object = rig
    obj.vertex_groups.clear()


def _bind_rigid(obj, rig, bone_name):
    _clear_and_ensure_rig(obj, rig)
    vg = obj.vertex_groups.new(name=bone_name)
    vg.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    print(f"BOUND rigid {obj.name} -> {bone_name} ({len(obj.data.vertices)} verts)")


def _bind_eyes(obj, rig):
    _clear_and_ensure_rig(obj, rig)
    vg_l = obj.vertex_groups.new(name="Eye.Left")
    vg_r = obj.vertex_groups.new(name="Eye.Right")
    l_idx, r_idx = [], []
    for v in obj.data.vertices:
        wx = (obj.matrix_world @ v.co).x
        # Blender MPFB2: +X = character Left, -X = character Right.
        (l_idx if wx > 0.0 else r_idx).append(v.index)
    if l_idx:
        vg_l.add(l_idx, 1.0, "REPLACE")
    if r_idx:
        vg_r.add(r_idx, 1.0, "REPLACE")
    print(f"BOUND eyes {obj.name}: Eye.Left={len(l_idx)} Eye.Right={len(r_idx)}")


def _bind_teeth(obj, rig):
    _clear_and_ensure_rig(obj, rig)
    vg_upper = obj.vertex_groups.new(name="Head")
    vg_lower = obj.vertex_groups.new(name="Jaw")
    zs = [(obj.matrix_world @ v.co).z for v in obj.data.vertices]
    mid_z = 0.5 * (min(zs) + max(zs))
    upper, lower = [], []
    for v, z in zip(obj.data.vertices, zs):
        (upper if z >= mid_z else lower).append(v.index)
    if upper:
        vg_upper.add(upper, 1.0, "REPLACE")
    if lower:
        vg_lower.add(lower, 1.0, "REPLACE")
    print(f"BOUND teeth {obj.name}: Head={len(upper)} Jaw={len(lower)} mid_z={mid_z:.4f}")


def _bind_hair(obj, rig):
    _clear_and_ensure_rig(obj, rig)
    head_bone = rig.data.bones.get("Head")
    neck_bone = rig.data.bones.get("Neck")
    chest_bone = rig.data.bones.get("spine_03") or rig.data.bones.get("Chest")
    head_z = head_bone.head_local.z if head_bone else 1.98
    neck_z = neck_bone.head_local.z if neck_bone else 1.87
    chest_z = chest_bone.head_local.z if chest_bone else 1.65

    vg_head = obj.vertex_groups.new(name="Head")
    vg_neck = obj.vertex_groups.new(name="Neck")
    vg_chest = obj.vertex_groups.new(name=chest_bone.name)

    for v in obj.data.vertices:
        z = (obj.matrix_world @ v.co).z
        if z >= head_z:
            vg_head.add([v.index], 1.0, "REPLACE")
        elif z >= neck_z:
            t = (z - neck_z) / max(1e-4, head_z - neck_z)
            vg_head.add([v.index], t, "REPLACE")
            vg_neck.add([v.index], 1.0 - t, "REPLACE")
        elif z >= chest_z:
            t = (z - chest_z) / max(1e-4, neck_z - chest_z)
            vg_neck.add([v.index], t, "REPLACE")
            vg_chest.add([v.index], 1.0 - t, "REPLACE")
        else:
            t = max(0.0, min(1.0, (z - (chest_z - 0.35)) / 0.35))
            vg_chest.add([v.index], 1.0 - (1.0 - t) * 0.25, "REPLACE")
            vg_neck.add([v.index], (1.0 - t) * 0.25, "REPLACE")
    print(f"BOUND hair {obj.name}: {len(obj.data.vertices)} verts (Head/Neck/{chest_bone.name})")


def _bind_clothing_transfer(obj, body, rig, rig_bone_names):
    _clear_and_ensure_rig(obj, rig)
    # Create matching bone vertex groups on clothing.
    for bn in rig_bone_names:
        obj.vertex_groups.new(name=bn)

    # Transfer weights from body via nearest-face-interpolated Data Transfer.
    dt = obj.modifiers.new("TransferWeights", "DATA_TRANSFER")
    dt.object = body
    dt.use_vert_data = True
    dt.data_types_verts = {"VGROUP_WEIGHTS"}
    dt.vert_mapping = "POLYINTERP_NEAREST"
    dt.mix_mode = "REPLACE"
    dt.layers_vgroup_select_src = "ALL"
    dt.layers_vgroup_select_dst = "NAME"

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.datalayout_transfer(modifier=dt.name)
    bpy.ops.object.modifier_apply(modifier=dt.name)

    # Keep only valid rig bone vertex groups and normalize to max 4 influences.
    for vg in list(obj.vertex_groups):
        if vg.name not in rig_bone_names:
            obj.vertex_groups.remove(vg)

    bone_ids = {vg.index for vg in obj.vertex_groups}
    fallback_vg = obj.vertex_groups.get("Hips") or obj.vertex_groups[0]
    fixed = 0
    for v in obj.data.vertices:
        gs = [(g.group, g.weight) for g in v.groups if g.group in bone_ids and g.weight > 1e-5]
        if not gs:
            fallback_vg.add([v.index], 1.0, "REPLACE")
            fixed += 1
            continue
        gs.sort(key=lambda kv: -kv[1])
        keep = gs[:4]
        keep_ids = {gi for gi, _ in keep}
        for gi, _ in gs:
            if gi not in keep_ids:
                obj.vertex_groups[gi].remove([v.index])
        total = sum(w for _, w in keep)
        if total > 0:
            for gi, w in keep:
                obj.vertex_groups[gi].add([v.index], w / total, "REPLACE")
    print(f"BOUND clothing {obj.name} via DATA_TRANSFER ({len(obj.data.vertices)} verts, fallback={fixed})")


def main():
    args = parse_args()
    out = args.output if args.output.endswith(".blend") else "Artifacts/Lyra/base_skinned.blend"

    rig = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if not rig:
        raise RuntimeError("No armature found")
    body = bpy.data.objects.get("Lyra")
    if not body:
        raise RuntimeError("Lyra basemesh not found")

    rig_bone_names = {b.name for b in rig.data.bones}
    bound = 0
    for obj in bpy.data.objects:
        if obj.type != "MESH" or obj == body:
            continue
        lname = obj.name.lower()
        if "eyebrow" in lname or "eyelash" in lname:
            _bind_rigid(obj, rig, "Head")
        elif "low-poly" in lname or "eye" in lname:
            _bind_eyes(obj, rig)
        elif "tongue" in lname:
            _bind_rigid(obj, rig, "Jaw")
        elif "teeth" in lname:
            _bind_teeth(obj, rig)
        elif "long01" in lname or "hair" in lname:
            _bind_hair(obj, rig)
        else:
            _bind_clothing_transfer(obj, body, rig, rig_bone_names)
        bound += 1

    # Verify zero unweighted vertices across all meshes.
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        bone_ids = {vg.index for vg in obj.vertex_groups if vg.name in rig_bone_names}
        unweighted = sum(
            1 for v in obj.data.vertices
            if not any(g.group in bone_ids and g.weight > 1e-5 for g in v.groups)
        )
        if unweighted > 0:
            raise RuntimeError(f"Asset {obj.name} still has {unweighted} unweighted vertices!")

    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out), compress=True)
    print("SKIN_ASSETS_DONE bound:", bound, "->", os.path.abspath(out))


if __name__ == "__main__":
    main()
