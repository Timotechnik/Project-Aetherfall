"""Stage: subdivide_master.py - raise the body mesh resolution without losing
shape keys, skin weights, UVs or masks.

Blender refuses to apply a Subdivision Surface modifier to a mesh that has
shape keys. This stage works around that losslessly:

1. Capture the subdivided basis and every shape key delta by evaluating a
   temporary copy (shape key i at 1.0, all others 0). Catmull-Clark is a linear
   operator, so subdiv(basis + delta) == subdiv(basis) + subdiv(delta): the
   rebuilt keys are exact.
2. On the real body remove the shape keys, apply Subdivision (vertex groups and
   UVs interpolate), then rebuild all shape keys with their original names,
   order and values.
3. Armature and MASK modifiers stay untouched and keep working on the denser
   mesh.

Run: blender -b Artifacts/Lyra/base_skinned.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/subdivide_master.py -- --output Artifacts/Lyra/base_highres.blend --levels 1
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
from _common import parse_args


def _eval_coords(obj, deps):
    ev = obj.evaluated_get(deps)
    me = ev.to_mesh()
    n = len(me.vertices)
    arr = np.empty(n * 3, dtype=np.float32)
    me.vertices.foreach_get("co", arr)
    ev.to_mesh_clear()
    return arr.reshape(-1, 3)


def main():
    args = parse_args()
    levels = int(getattr(args, "levels", 1) or 1)
    limit = bool(int(getattr(args, "limit_surface", 1)))
    out = getattr(args, "output", None) or "Artifacts/Lyra/base_highres.blend"

    body = bpy.data.objects.get("Lyra")
    if body is None or body.type != "MESH":
        raise RuntimeError("Lyra body mesh not found")
    if not body.data.shape_keys:
        raise RuntimeError("Lyra body has no shape keys")

    key_blocks = list(body.data.shape_keys.key_blocks)
    key_state = [(kb.name, float(kb.value)) for kb in key_blocks]
    basis_name = key_state[0][0]
    print(f"SUBDIV source verts={len(body.data.vertices)} polys={len(body.data.polygons)} "
          f"shape_keys={len(key_state)} levels={levels}")

    # --- 1. Capture subdivided basis + deltas from a temporary copy. ---
    src = body.copy()
    src.data = body.data.copy()
    bpy.context.scene.collection.objects.link(src)
    src.name = "Lyra__subdiv_capture"
    for mod in list(src.modifiers):
        src.modifiers.remove(mod)
    sub = src.modifiers.new("SubdivCapture", "SUBSURF")
    sub.levels = levels
    sub.render_levels = levels
    sub.use_limit_surface = limit

    deps = bpy.context.evaluated_depsgraph_get()
    sks = src.data.shape_keys.key_blocks
    for kb in sks:
        kb.value = 0.0
    bpy.context.view_layer.update()
    deps = bpy.context.evaluated_depsgraph_get()
    basis = _eval_coords(src, deps)
    n_sub = len(basis)
    print(f"SUBDIV captured basis verts={n_sub}")

    deltas = []
    for kb in sks[1:]:
        kb.value = 1.0
        bpy.context.view_layer.update()
        deps = bpy.context.evaluated_depsgraph_get()
        co = _eval_coords(src, deps)
        deltas.append((kb.name, co - basis))
        kb.value = 0.0
        print(f"SUBDIV captured key {kb.name}")
    bpy.data.objects.remove(src, do_unlink=True)

    # --- 2. Subdivide the real body, then rebuild the shape keys. ---
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    sub = body.modifiers.new("SubdivHighres", "SUBSURF")
    sub.levels = levels
    sub.render_levels = levels
    sub.use_limit_surface = limit
    idx = body.modifiers.find("SubdivHighres")
    while idx > 0:
        bpy.ops.object.modifier_move_up(modifier="SubdivHighres")
        idx -= 1

    body.shape_key_clear()
    bpy.ops.object.modifier_apply(modifier="SubdivHighres")
    if len(body.data.vertices) != n_sub:
        raise RuntimeError(f"Subdivision mismatch: applied={len(body.data.vertices)} captured={n_sub}")

    body.shape_key_add(name=basis_name, from_mix=False)
    for name, delta in deltas:
        kb = body.shape_key_add(name=name, from_mix=False)
        co = (basis + delta).ravel()
        kb.data.foreach_set("co", co)
    body.data.shape_keys.update_tag()

    # Restore the authored weights (MPFB identity) exactly.
    for name, value in key_state:
        body.data.shape_keys.key_blocks[name].value = value

    names = [kb.name for kb in body.data.shape_keys.key_blocks]
    if names != [n for n, _ in key_state]:
        raise RuntimeError(f"Shape key order changed: {names[:5]} != {[n for n, _ in key_state][:5]}")
    print(f"SUBDIV done verts={len(body.data.vertices)} polys={len(body.data.polygons)} "
          f"shape_keys={len(names)}")

    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out), compress=True)
    print("SUBDIV_MASTER_DONE", os.path.abspath(out))


if __name__ == "__main__":
    main()
