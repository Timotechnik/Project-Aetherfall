"""Reusable anatomical field sculpting for MPFB-derived characters.

The MPFB base cage does not match the evaluated character: identity shape
keys scale and reshape it substantially. Landmarks therefore have to be
taken from the evaluated mesh (shape keys active, masks/armature disabled),
while edits are written into every shape key so the visible displacement is
exactly the requested delta regardless of key values.
"""

import bpy
from mathutils import Matrix, Vector

DISABLE_MODIFIERS = {"MASK", "ARMATURE"}


def evaluated_coords(obj):
    """World-space vertex positions with shape keys but without masks/armature."""
    saved = []
    for modifier in obj.modifiers:
        saved.append((modifier, modifier.show_viewport))
        if modifier.type in DISABLE_MODIFIERS:
            modifier.show_viewport = False
    try:
        depsgraph = bpy.context.evaluated_depsgraph_get()
        evaluated = obj.evaluated_get(depsgraph)
        mesh = evaluated.to_mesh()
        coords = [obj.matrix_world @ v.co for v in mesh.vertices]
        evaluated.to_mesh_clear()
    finally:
        for modifier, state in saved:
            modifier.show_viewport = state
    if len(coords) != len(obj.data.vertices):
        raise RuntimeError(
            "evaluated mesh has %d verts, base has %d"
            % (len(coords), len(obj.data.vertices))
        )
    return coords


def _direction(vertex, spec):
    if spec == "normal":
        return vertex.normal.copy()
    return Vector(spec)


def apply_anatomy(obj, ops, report=None):
    """Apply ellipsoidal falloff displacements to Basis and all shape keys.

    Each op: {center, radii, amount, direction='normal'|(x,y,z)}.
    Weight is (1 - d^2)^2 inside the ellipsoid, which is C1-continuous at
    the boundary. The same delta is added to every key so relative key
    deltas (expressions) are preserved exactly.
    """
    if not obj.data.shape_keys:
        return 0
    coords = evaluated_coords(obj)
    keys = obj.data.shape_keys.key_blocks
    touched_total = 0
    for op in ops:
        center = Vector(op["center"])
        radii = Vector(op["radii"])
        amount = float(op["amount"])
        spec = op.get("direction", "normal")
        candidates = []
        for index, point in enumerate(coords):
            q = Vector(
                (
                    (point.x - center.x) / radii.x,
                    (point.y - center.y) / radii.y,
                    (point.z - center.z) / radii.z,
                )
            )
            d2 = q.length_squared
            if d2 < 1.0:
                candidates.append((index, (1.0 - d2) ** 2))
        for index, weight in candidates:
            vertex = obj.data.vertices[index]
            direction = _direction(vertex, spec)
            if direction.length < 1e-9:
                continue
            delta = direction.normalized() * (amount * weight)
            for key in keys:
                key.data[index].co += delta
        touched_total += len(candidates)
        if report is not None:
            report.append((op.get("label", "op"), len(candidates)))
    return touched_total


def symmetric(center, radii, amount, direction="normal", label=""):
    """Build an op plus its mirror across x=0 (direction x flipped)."""
    x, y, z = center
    ops = [dict(center=center, radii=radii, amount=amount, direction=direction, label=label)]
    if abs(x) > 1e-5:
        if direction == "normal":
            mirrored_direction = "normal"
        else:
            mirrored_direction = (-direction[0], direction[1], direction[2])
        ops.append(
            dict(
                center=(-x, y, z),
                radii=radii,
                amount=amount,
                direction=mirrored_direction,
                label=label,
            )
        )
    return ops
