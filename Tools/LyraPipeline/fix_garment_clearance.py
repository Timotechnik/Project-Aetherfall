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


def _push_against_tree(cloth, tree, target_fn, iterations=3):
    inv_mat = cloth.matrix_world.inverted()
    max_moved = 0
    for _ in range(iterations):
        moved = 0
        for v in cloth.data.vertices:
            w = cloth.matrix_world @ v.co
            loc, norm, _, _ = tree.find_nearest(w, 0.05)
            if loc is None or norm is None or norm.length < 1e-6:
                continue
            n = norm.normalized()
            sd = (w - loc).dot(n)
            target = target_fn(w)
            if sd < target:
                delta = target - sd
                # Clamp single-step jump to avoid exploding near open borders.
                delta = min(delta, 0.025)
                v.co = inv_mat @ (w + n * delta)
                moved += 1
        cloth.data.update()
        max_moved = max(max_moved, moved)
        if moved == 0:
            break
    return max_moved


def _push_target(w):
    is_collar = (1.74 <= w.z <= 1.90) and (abs(w.x) < 0.16)
    return 0.0085 if is_collar else 0.0055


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

    # Pass 3: re-verify full body clearance once more (never regress pass 1).
    saved = _set_delete_masks(body, enabled=False)
    deps = bpy.context.evaluated_depsgraph_get()
    full_tree = BVHTree.FromObject(body.evaluated_get(deps), deps)
    _push_against_tree(cloth, full_tree, lambda w: 0.0040, iterations=2)
    _restore_masks(body, saved)

    after_full, min_after_full = _count_intersections(body, cloth, hide_delete_masks=True)
    after_mask, min_after_mask = _count_intersections(body, cloth, hide_delete_masks=False)
    print(
        f"CLEARANCE AFTER (moved_full<={moved_full}, moved_mask<={moved_mask}): "
        f"full_intersect={after_full} min={min_after_full:.5f}m | "
        f"masked_intersect={after_mask} min={min_after_mask:.5f}m"
    )

    if after_full > 0 or after_mask > 0:
        raise RuntimeError(
            f"Garment still has intersecting vertices after clearance fix: "
            f"full={after_full} masked={after_mask}"
        )

    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out))
    print("FIX_GARMENT_CLEARANCE_DONE ->", os.path.abspath(out))


if __name__ == "__main__":
    main()
