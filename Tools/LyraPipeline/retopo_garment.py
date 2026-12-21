"""Stage: retopo_garment.py - retopologise Lyra's garment instead of
subdividing it.

The old approach applied Subdivision to the clothing, which shrank the cloth
into the body and produced poke-through. This stage builds a clean quad
topology:

1. duplicate the garment and apply its smoothed Subdivision surface,
2. Quadriflow remesh to a uniform quad field (boundaries preserved),
3. Shrinkwrap back onto the original garment surface so the silhouette and
   collar/hem/sleeve openings are kept,
4. transfer the original UVs and the body's bone weights,
5. rebind to the armature and replace the original garment.

Clearance is re-verified afterwards by fix_garment_clearance.py.

Run: blender -b Artifacts/Lyra/base_highres.blend --python-exit-code 1 \
       --python Tools/LyraPipeline/retopo_garment.py -- --output Artifacts/Lyra/base_refined.blend
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from _common import parse_args

GARMENT = "Lyra.female_casualsuit01"
BODY = "Lyra"
TARGET_FACES = 28000


def _dist_to_segment(p, a, b):
    ab = b - a
    denom = ab.length_squared
    t = 0.0 if denom < 1e-12 else max(0.0, min(1.0, (p - a).dot(ab) / denom))
    return (p - (a + ab * t)).length


def _activate(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def main():
    args = parse_args()
    out = args.output if args.output.endswith(".blend") else "Artifacts/Lyra/base_refined.blend"
    garment = bpy.data.objects.get(GARMENT)
    body = bpy.data.objects.get(BODY)
    rig = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if not garment or not body or not rig:
        raise RuntimeError("garment/body/rig missing")

    rig_bone_names = {b.name for b in rig.data.bones}
    orig_name = garment.name
    mats = list(garment.data.materials)

    # 1. Duplicate and evaluate the smoothed design surface.
    work = garment.copy()
    work.data = garment.data.copy()
    work.name = orig_name + ".retopo"
    bpy.context.scene.collection.objects.link(work)
    for m in list(work.modifiers):
        if m.type == "ARMATURE":
            work.modifiers.remove(m)
    _activate(work)
    for m in list(work.modifiers):
        if m.type == "SUBSURF":
            m.show_viewport = True
            m.levels = max(1, m.levels)
            bpy.ops.object.modifier_apply(modifier=m.name)
    pre_faces = len(work.data.polygons)

    # 2. Uniform quad topology.
    bpy.ops.object.quadriflow_remesh(
        target_faces=TARGET_FACES,
        use_mesh_symmetry=True,
        use_preserve_sharp=True,
        use_preserve_boundary=True,
        smooth_normals=False,
    )
    print(f"RETOPO quadriflow: {pre_faces} -> {len(work.data.polygons)} faces")

    # 3. Project back onto the original garment silhouette.
    sw = work.modifiers.new("Shrinkwrap", "SHRINKWRAP")
    sw.target = garment
    sw.wrap_method = "NEAREST_SURFACEPOINT"
    sw.wrap_mode = "ON_SURFACE"
    sw.offset = 0.0
    _activate(work)
    bpy.ops.object.modifier_apply(modifier=sw.name)

    # 4a. Transfer UVs from the original garment.
    dt_uv = work.modifiers.new("TransferUV", "DATA_TRANSFER")
    dt_uv.object = garment
    dt_uv.use_loop_data = True
    dt_uv.data_types_loops = {"UV"}
    dt_uv.loop_mapping = "POLYINTERP_NEAREST"
    dt_uv.layers_uv_select_src = "ALL"
    dt_uv.layers_uv_select_dst = "NAME"
    _activate(work)
    bpy.ops.object.datalayout_transfer(modifier=dt_uv.name)
    bpy.ops.object.modifier_apply(modifier=dt_uv.name)

    # 4b. Transfer bone weights from the body. The armature must be in its
    # rest pose: a relaxed/hanging pose puts the hands next to the hips and
    # the nearest-surface transfer then binds hip vertices to hand bones.
    pose_saved = {pb.name: pb.matrix_basis.copy() for pb in rig.pose.bones}
    for pb in rig.pose.bones:
        pb.matrix_basis.identity()
    arm_saved = {}
    for mod in body.modifiers:
        if mod.type in {"ARMATURE", "MASK"}:
            arm_saved[mod.name] = mod.show_viewport
            mod.show_viewport = False
    bpy.context.view_layer.update()

    for bn in rig_bone_names:
        if not work.vertex_groups.get(bn):
            work.vertex_groups.new(name=bn)
    dt_w = work.modifiers.new("TransferWeights", "DATA_TRANSFER")
    dt_w.object = body
    dt_w.use_vert_data = True
    dt_w.data_types_verts = {"VGROUP_WEIGHTS"}
    dt_w.vert_mapping = "POLYINTERP_NEAREST"
    dt_w.mix_mode = "REPLACE"
    dt_w.layers_vgroup_select_src = "ALL"
    dt_w.layers_vgroup_select_dst = "NAME"
    _activate(work)
    bpy.ops.object.datalayout_transfer(modifier=dt_w.name)
    bpy.ops.object.modifier_apply(modifier=dt_w.name)
    for name, state in arm_saved.items():
        mod = body.modifiers.get(name)
        if mod:
            mod.show_viewport = state
    for pb in rig.pose.bones:
        if pb.name in pose_saved:
            pb.matrix_basis = pose_saved[pb.name]
    bpy.context.view_layer.update()

    # 4c. Sanitise cross-limb weight bleed: a vertex may only be driven by
    # an arm bone if it actually sits near that bone in rest space.
    arm_prefixes = ("Shoulder", "UpperArm", "LowerArm", "Hand", "Finger", "Thumb")
    bones = {b.name: b for b in rig.data.bones}
    wm = work.matrix_world
    rm = rig.matrix_world
    pruned = 0
    for v in work.data.vertices:
        p = wm @ v.co
        for g in list(v.groups):
            vg = work.vertex_groups[g.group]
            if not vg.name.startswith(arm_prefixes):
                continue
            b = bones.get(vg.name)
            if b is None:
                continue
            d = _dist_to_segment(p, rm @ b.head_local, rm @ b.tail_local)
            if d > 0.25:
                vg.remove([v.index])
                pruned += 1
    print(f"RETOPO weight sanitation: pruned {pruned} cross-limb influences")

    for vg in list(work.vertex_groups):
        if vg.name not in rig_bone_names:
            work.vertex_groups.remove(vg)
    bone_ids = {vg.index for vg in work.vertex_groups}
    fallback = work.vertex_groups.get("Hips") or work.vertex_groups[0]
    from mathutils.kdtree import KDTree
    weight_map = {}
    for v in work.data.vertices:
        gs = {g.group: g.weight for g in v.groups if g.group in bone_ids and g.weight > 1e-5}
        if gs:
            t = sum(gs.values()) or 1.0
            weight_map[v.index] = {gi: w / t for gi, w in sorted(gs.items(), key=lambda kv: -kv[1])[:4]}
    valid_kd = KDTree(len(weight_map))
    for vi, _ in weight_map.items():
        valid_kd.insert(work.data.vertices[vi].co, vi)
    valid_kd.balance()
    fixed = 0
    for v in work.data.vertices:
        gs = [(g.group, g.weight) for g in v.groups if g.group in bone_ids and g.weight > 1e-5]
        if not gs:
            # Copy the weights of the nearest already-valid vertex instead of
            # rigidly binding to the hips.
            co, vi, _ = valid_kd.find(v.co)
            src = weight_map.get(vi, {fallback.index: 1.0})
            for gi, w in src.items():
                work.vertex_groups[gi].add([v.index], w, "REPLACE")
            fixed += 1
            continue
        gs.sort(key=lambda kv: -kv[1])
        keep = gs[:4]
        keep_ids = {gi for gi, _ in keep}
        for gi, _ in gs:
            if gi not in keep_ids:
                work.vertex_groups[gi].remove([v.index])
        total = sum(w for _, w in keep) or 1.0
        for gi, w in keep:
            work.vertex_groups[gi].add([v.index], w / total, "REPLACE")

    # 5. Rebind and replace.
    arm = work.modifiers.new("Armature", "ARMATURE")
    arm.object = rig
    work.parent = rig
    work.matrix_parent_inverse = rig.matrix_world.inverted()
    for m in mats:
        if m and m.name not in [x.name for x in work.data.materials if x]:
            work.data.materials.append(m)

    bpy.data.objects.remove(garment, do_unlink=True)
    work.name = orig_name
    print("RETOPO garment replaced:", orig_name, len(work.data.vertices), "verts",
          len(work.data.polygons), "faces, weight fallback", fixed)

    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out), compress=True)
    print("RETOPO_GARMENT_DONE ->", os.path.abspath(out))


if __name__ == "__main__":
    main()
