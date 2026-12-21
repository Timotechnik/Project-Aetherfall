"""Stage: fix_garment_clearance.py — eliminate collar/sleeve/hem poke-through
between Lyra's body mesh and Lyra.female_casualsuit01.

Measures every clothing vertex against the COMPLETE anatomical body surface
(with 'Hide helpers' active and 'Delete.*' temporarily disabled) using a
BVHTree, and also checks the masked body mesh (which exposes neckline, sleeve,
and ankle boundaries). Any clothing vertex closer than target clearance
(5.5mm body, 8.5mm collar/neckline rim) is pushed outward along the body
surface normal. The body mesh itself is NEVER modified.

Verifies zero remaining intersections (< 0.0mm) across the entire garment
against both full and masked body meshes.

Run: blender -b Artifacts/Lyra/base_skinned.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/fix_garment_clearance.py -- --output Artifacts/Lyra/base_skinned.blend
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from _common import parse_args


def _set_delete_masks(body, enabled):
    saved = {}
    for mod in body.modifiers:
        if mod.type == "MASK":
            saved[mod.name] = (mod.show_viewport, mod.show_render)
            if mod.name.startswith("Delete."):
                mod.show_viewport = enabled
                mod.show_render = enabled
            else:
                mod.show_viewport = True
                mod.show_render = True
    bpy.context.view_layer.update()
    return saved


def _restore_masks(body, saved):
    for name, (sv, sr) in saved.items():
        mod = body.modifiers.get(name)
        if mod:
            mod.show_viewport = sv
            mod.show_render = sr
    bpy.context.view_layer.update()


def _count_intersections(body, cloth, hide_delete_masks):
    saved = _set_delete_masks(body, enabled=not hide_delete_masks)
    deps = bpy.context.evaluated_depsgraph_get()
    b_ev = body.evaluated_get(deps)
    tree = BVHTree.FromObject(b_ev, deps)
    intersecting = 0
    min_sd = 1e9
    for v in cloth.data.vertices:
        w = cloth.matrix_world @ v.co
        loc, norm, _, _ = tree.find_nearest(w, 0.05)
        if loc is None or norm is None:
            continue
        sd = (w - loc).dot(norm)
        if sd < min_sd:
            min_sd = sd
        if sd < 0.0:
            intersecting += 1
    _restore_masks(body, saved)
    return intersecting, min_sd


def _push_against_tree(cloth, tree, target_fn, iterations=6, smooth_rings=2, step_cap=0.012):
    inv_mat = cloth.matrix_world.inverted()
    me = cloth.data
    adj = {}
    for e in me.edges:
        a, b = e.vertices[0], e.vertices[1]
        adj.setdefault(a, []).append(b)
        adj.setdefault(b, []).append(a)
    max_moved = 0
    for _ in range(iterations):
        deltas = {}
        for v in me.vertices:
            w = cloth.matrix_world @ v.co
            loc, norm, _, _ = tree.find_nearest(w, 0.05)
            if loc is None or norm is None or norm.length < 1e-6:
                continue
            n = norm.normalized()
            sd = (w - loc).dot(n)
            target = target_fn(w)
            if sd < target:
                deltas[v.index] = (min(target - sd, step_cap), n)
        if not deltas:
            break
        # Diffuse the displacement over the neighbourhood so isolated
        # vertices cannot be pulled out into fins/spikes.
        for _ in range(smooth_rings):
            newd = {}
            for vi, (d, n) in deltas.items():
                acc, cnt = d, 1
                for nb in adj.get(vi, ()):
                    if nb in deltas:
                        acc += deltas[nb][0]
                        cnt += 1
                newd[vi] = (acc / cnt, n)
            deltas = newd
        for vi, (d, n) in deltas.items():
            v = me.vertices[vi]
            v.co = inv_mat @ ((cloth.matrix_world @ v.co) + n * d)
        me.update()
        max_moved = max(max_moved, len(deltas))
    return max_moved


def _repair_body_pokes(body, cloth, target=0.0025, iterations=2):
    """Bidirectional repair: a garment vertex can be far from the body while
    the body still bulges through the middle of a large garment face. Sample
    body vertices, detect those that lie OUTSIDE the garment, and push the
    nearby garment vertices outward along the body normal."""
    saved = _set_delete_masks(body, enabled=False)
    deps = bpy.context.evaluated_depsgraph_get()
    b_ev = body.evaluated_get(deps)
    bmesh_ev = b_ev.to_mesh()
    bmw = b_ev.matrix_world
    cw = cloth.matrix_world
    cverts = [cw @ v.co for v in cloth.data.vertices]
    cpolys = [tuple(p.vertices) for p in cloth.data.polygons]
    gtree = BVHTree.FromPolygons(cverts, cpolys, all_triangles=False)
    gkd = KDTree(len(cverts))
    for i, co in enumerate(cverts):
        gkd.insert(co, i)
    gkd.balance()

    total = 0
    for _ in range(iterations):
        pushes, dirs = {}, {}
        for v in bmesh_ev.vertices:
            p = bmw @ v.co
            bn = (bmw.to_3x3() @ v.normal).normalized()
            loc, gnor, idx, dist = gtree.find_nearest(p, 0.045)
            if loc is None:
                continue
            out = (p - loc).dot(bn)
            if out <= 0.0005 or out > 0.02:
                continue
            needed = out + target
            for co, vi, d in gkd.find_range(loc, 0.03):
                w = max(0.0, 1.0 - d / 0.03)
                val = needed * (0.4 + 0.6 * w)
                if val > pushes.get(vi, 0.0):
                    pushes[vi] = val
                    dirs[vi] = bn.copy()
        if not pushes:
            break
        inv3 = cw.to_3x3().inverted()
        for vi, push in pushes.items():
            d = (inv3 @ dirs[vi]).normalized()
            cloth.data.vertices[vi].co += d * min(push, 0.02)
        cloth.data.update()
        total += len(pushes)

    b_ev.to_mesh_clear()
    _restore_masks(body, saved)
    return total


def _push_target(w):
    is_collar = (1.74 <= w.z <= 1.90) and (abs(w.x) < 0.16)
    return 0.0120 if is_collar else 0.0110


def main():
    args = parse_args()
    out = args.output if args.output.endswith(".blend") else "Artifacts/Lyra/base_skinned.blend"

    body = bpy.data.objects.get("Lyra")
    cloth = bpy.data.objects.get("Lyra.female_casualsuit01")
    if not body or not cloth:
        raise RuntimeError("Missing Lyra or Lyra.female_casualsuit01")

    before_full, min_before_full = _count_intersections(body, cloth, hide_delete_masks=True)
    before_mask, min_before_mask = _count_intersections(body, cloth, hide_delete_masks=False)
    print(f"CLEARANCE BEFORE: full_intersect={before_full} min={min_before_full:.5f}m | masked_intersect={before_mask} min={min_before_mask:.5f}m")

    # Pass 1: push outside full underlying body surface.
    saved = _set_delete_masks(body, enabled=False)
    deps = bpy.context.evaluated_depsgraph_get()
    full_tree = BVHTree.FromObject(body.evaluated_get(deps), deps)
    moved_full = _push_against_tree(cloth, full_tree, _push_target, iterations=4)
    _restore_masks(body, saved)

    # Pass 2: resolve any edge-boundary vertices against the masked body surface.
    saved = _set_delete_masks(body, enabled=True)
    deps = bpy.context.evaluated_depsgraph_get()
    mask_tree = BVHTree.FromObject(body.evaluated_get(deps), deps)
    moved_mask = _push_against_tree(cloth, mask_tree, _push_target, iterations=4)
    _restore_masks(body, saved)

    # Pass 2b: close body bulges that protrude through garment faces.
    pokes = _repair_body_pokes(body, cloth)

    # Pass 3: re-verify full body clearance once more (never regress pass 1).
    saved = _set_delete_masks(body, enabled=False)
    deps = bpy.context.evaluated_depsgraph_get()
    full_tree = BVHTree.FromObject(body.evaluated_get(deps), deps)
    _push_against_tree(cloth, full_tree, lambda w: 0.0040, iterations=2)
    _restore_masks(body, saved)

    after_full, min_after_full = _count_intersections(body, cloth, hide_delete_masks=True)
    after_mask, min_after_mask = _count_intersections(body, cloth, hide_delete_masks=False)
    print(
        f"CLEARANCE AFTER (moved_full<={moved_full}, moved_mask<={moved_mask}, body_pokes_fixed={pokes}): "
        f"full_intersect={after_full} min={min_after_full:.5f}m | "
        f"masked_intersect={after_mask} min={min_after_mask:.5f}m"
    )

    if after_full > 0 or after_mask > 0:
        raise RuntimeError(
            f"Garment still has intersecting vertices after clearance fix: "
            f"full={after_full} masked={after_mask}"
        )

    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out, compress=True))
    print("FIX_GARMENT_CLEARANCE_DONE ->", os.path.abspath(out))


if __name__ == "__main__":
    main()
