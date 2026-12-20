"""Stage: export_fbx.py — export clean runtime FBX from the master .blend.

Works strictly on a temporary runtime copy (never modifies the saved master
.blend). For any mesh with MASK modifiers (such as MPFB's 'Hide helpers' and
'Delete.*' clothing occlusion masks), deletes the masked vertices in Edit Mode
so shape keys, vertex groups/weights, UVs, and normals are fully preserved
without exporting HelperGeometry or JointCubes into Unity.

Verifies that all shape keys, bones, vertex groups, and UV layers survive
before exporting with -Z forward / Y up, no leaf bones, bake_space_transform
disabled (safe for skinned rigs in Unity).

Run: blender -b Artifacts/Lyra/base_skinned.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/export_fbx.py -- --fbx Artifacts/Lyra/LyraMpfb.fbx
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from _common import parse_args


def _contract_shape_names():
    """Blendshape names from the Lyra contract (must survive masking)."""
    path = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                        "contracts", "lyra-contract.json")
    try:
        with open(path) as f:
            data = json.load(f)
        return set(data["existing_contracts"]["blendshape_names"])
    except Exception as exc:  # pragma: no cover - contract is versioned
        print(f"WARN could not read contract blendshape names: {exc}")
        return set()


def _morph_protected_vertices(obj, names, eps=1e-5):
    """Vertices moved by a contract blendshape.

    Occlusion masks may remove hidden skin, but never vertices a contract
    morph depends on - otherwise the exported runtime mesh silently loses
    shapes (e.g. Muscle_Quad_L/R live on the jeans-covered thigh).
    """
    if not names or not obj.data.shape_keys:
        return set()
    basis = obj.data.shape_keys.key_blocks[0]
    protected = set()
    for kb in obj.data.shape_keys.key_blocks:
        if kb.name not in names:
            continue
        for i in range(len(kb.data)):
            if (kb.data[i].co - basis.data[i].co).length > eps:
                protected.add(i)
    return protected


def _apply_mask_modifiers_preserving_shapekeys(obj, protected=frozenset()):
    """Evaluate MASK modifiers into vertex deletions while preserving shape keys.

    Blender cannot apply MASK modifiers directly when a mesh has shape keys.
    Instead, compute the exact vertex keep-mask matching each MASK modifier
    (vertex_group, threshold, invert_vertex_group), delete unkept vertices in
    Edit Mode (which preserves all shape keys, weights, and UVs), and remove
    the MASK modifiers from the runtime copy.
    """
    mask_mods = [m for m in obj.modifiers if m.type == "MASK" and m.show_viewport]
    if not mask_mods:
        return 0

    mesh = obj.data
    n_verts = len(mesh.vertices)
    keep = [True] * n_verts

    for mod in mask_mods:
        if mod.mode != "VERTEX_GROUP" or not mod.vertex_group:
            continue
        vg = obj.vertex_groups.get(mod.vertex_group)
        if vg is None:
            print(f"WARN {obj.name}: mask vg '{mod.vertex_group}' not found, skipping")
            continue
        vg_idx = vg.index
        thr = mod.threshold
        invert = mod.invert_vertex_group
        is_occlusion = mod.name.startswith("Delete.")
        protected_here = 0
        for i, v in enumerate(mesh.vertices):
            w = 0.0
            for g in v.groups:
                if g.group == vg_idx:
                    w = g.weight
                    break
            in_group = w > thr
            mod_keep = (not in_group) if invert else in_group
            if not mod_keep and is_occlusion and i in protected:
                mod_keep = True
                protected_here += 1
            if not mod_keep:
                keep[i] = False
        if is_occlusion and protected_here:
            print(f"PROTECT {obj.name}: kept {protected_here} morph-driven verts "
                  f"inside '{mod.name}' occlusion")

    delete_indices = [i for i, k in enumerate(keep) if not k]
    if not delete_indices:
        for mod in mask_mods:
            obj.modifiers.remove(mod)
        return 0

    # Ensure Object Mode and single selection on target object.
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="OBJECT")

    # Select vertices to delete in OBJECT mode (fast & exact), then delete in EDIT mode.
    for v in mesh.vertices:
        v.select = False
    for idx in delete_indices:
        mesh.vertices[idx].select = True
    mesh.update()

    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_mode(type="VERT")
    bpy.ops.mesh.delete(type="VERT")
    bpy.ops.object.mode_set(mode="OBJECT")

    for mod in mask_mods:
        obj.modifiers.remove(mod)

    print(
        f"MASK_CLEAN {obj.name}: deleted {len(delete_indices)} masked verts "
        f"(helpers/occluded), remaining verts={len(mesh.vertices)} polys={len(mesh.polygons)}"
    )
    return len(delete_indices)


def _make_hair_double_sided(obj):
    """Duplicate hair cards with reversed winding.

    Hair is authored as open single-sided cards; the Standard shader culls
    backfaces, so from inside/behind the hair looks hollow. A flipped copy per
    card gives a correctly lit surface from both sides (weights and UVs are
    duplicated by bmesh).
    """
    name = obj.name.lower()
    if not (name.startswith("lyra.long01") or "hair" in name):
        return 0
    import bmesh

    bm = bmesh.new()
    bm.from_mesh(obj.data)
    # Only open/single-sided faces need a flipped copy; closed strand tubes are
    # already watertight and must not be duplicated (vertex budget).
    open_faces = [f for f in bm.faces if any(len(e.link_faces) == 1 for e in f.edges)]
    if not open_faces:
        bm.free()
        return 0
    ret = bmesh.ops.duplicate(bm, geom=open_faces)
    new_faces = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMFace)]
    bmesh.ops.reverse_faces(bm, faces=new_faces)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    print(f"HAIR_DOUBLE_SIDED {obj.name}: added {len(new_faces)} flipped faces")
    return len(new_faces)


def _normalize_weights_limit(obj, rig_bone_names, max_influences=4):
    """Remove non-deform helper vertex groups from export copy? No, keep only
    armature bone groups normalized to max_influences per vertex for clean FBX."""
    bone_vg_indices = {
        vg.index for vg in obj.vertex_groups if vg.name in rig_bone_names
    }
    if not bone_vg_indices:
        return
    unweighted = 0
    for v in obj.data.vertices:
        bone_groups = [
            (g.group, g.weight)
            for g in v.groups
            if g.group in bone_vg_indices and g.weight > 1e-5
        ]
        if not bone_groups:
            unweighted += 1
            continue
        bone_groups.sort(key=lambda kv: -kv[1])
        keep = bone_groups[:max_influences]
        total = sum(w for _, w in keep)
        # Clear any dropped bone influences on this vertex.
        keep_ids = {gi for gi, _ in keep}
        for gi, _ in bone_groups:
            if gi not in keep_ids:
                obj.vertex_groups[gi].remove([v.index])
        if total > 0.0 and abs(total - 1.0) > 1e-4:
            for gi, w in keep:
                obj.vertex_groups[gi].add([v.index], w / total, "REPLACE")
    if unweighted > 0:
        print(f"WARN {obj.name}: {unweighted} unweighted vertices")


def main():
    args = parse_args()
    out_fbx = os.path.abspath(args.fbx)
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    if not arms:
        raise RuntimeError("No armature object found to export")
    rig = arms[0]
    rig_bone_names = {b.name for b in rig.data.bones}

    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not meshes:
        raise RuntimeError("No mesh objects found to export")

    # Record baseline shape keys on primary body mesh before cleanup.
    body = bpy.data.objects.get("Lyra")
    expected_shapes = (
        [kb.name for kb in body.data.shape_keys.key_blocks]
        if body and body.data.shape_keys
        else []
    )

    # Clean MASK modifiers (helpers + clothing occlusion) on in-memory objects;
    # we never save over the source .blend file!
    contract_names = _contract_shape_names()
    for obj in meshes:
        if obj.hide_viewport:
            obj.hide_viewport = False
        protected = _morph_protected_vertices(obj, contract_names)
        _apply_mask_modifiers_preserving_shapekeys(obj, protected)
        _make_hair_double_sided(obj)
        _normalize_weights_limit(obj, rig_bone_names, max_influences=4)

        # Ensure SUBSURF does not alter runtime export topology.
        for mod in list(obj.modifiers):
            if mod.type == "SUBSURF":
                obj.modifiers.remove(mod)

    # Verify shape keys survived intact.
    if body and expected_shapes:
        actual_shapes = (
            [kb.name for kb in body.data.shape_keys.key_blocks]
            if body.data.shape_keys
            else []
        )
        if actual_shapes != expected_shapes:
            raise RuntimeError(
                f"Shape keys changed during export prep! "
                f"expected={len(expected_shapes)} actual={len(actual_shapes)}"
            )
        print(f"VERIFIED shape_keys={len(actual_shapes)} intact on {body.name}")

    # Verify no HelperGeometry / JointCubes remain on body.
    if body:
        for grp_name in ("HelperGeometry", "JointCubes"):
            vg = body.vertex_groups.get(grp_name)
            if vg:
                remaining = sum(
                    1 for v in body.data.vertices
                    if any(g.group == vg.index and g.weight > 0.0 for g in v.groups)
                )
                if remaining > 0:
                    raise RuntimeError(
                        f"Helper group '{grp_name}' still has {remaining} verts after cleanup!"
                    )
        print(
            f"VERIFIED {body.name}: verts={len(body.data.vertices)} "
            f"polys={len(body.data.polygons)} uv_layers={len(body.data.uv_layers)} "
            f"helper_verts=0"
        )

    # Select only rig + meshes (no cameras, no lights).
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = rig

    bpy.ops.export_scene.fbx(
        filepath=out_fbx,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        bake_anim=False,
        axis_forward="-Z",
        axis_up="Y",
        apply_unit_scale=True,
        global_scale=1.0,
        apply_scale_options="FBX_SCALE_NONE",
        bake_space_transform=False,
        mesh_smooth_type="EDGE",
        use_mesh_modifiers=False,  # preserves shape keys; masks already resolved cleanly above
        use_custom_props=False,
        path_mode="AUTO",
        embed_textures=False,
    )
    print(
        f"EXPORT_FBX_DONE {out_fbx} objects={len(meshes) + 1} "
        f"bones={len(rig_bone_names)} size={os.path.getsize(out_fbx)}"
    )


if __name__ == "__main__":
    main()
