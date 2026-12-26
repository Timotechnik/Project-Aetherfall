"""Reusable anatomical field sculpting for MPFB-derived characters.

The MPFB base cage does not match the evaluated character: identity shape
keys scale and reshape it substantially. Landmarks therefore have to be
taken from the evaluated mesh (shape keys active, masks/armature disabled),
while edits are written into every shape key so the visible displacement is
exactly the requested delta regardless of key values.
"""

import math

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


def _weight(point, op, ring_basis):
    if op.get("kind") == "ring":
        center, axis, u, v = ring_basis
        rel = point - center
        axial = op.get("axial", 0.0018)
        a = rel.dot(axis) / axial
        if abs(a) >= 1.0:
            return 0.0
        ru, rv = op["radii"][0], op["radii"][1]
        rho = math.hypot(rel.dot(u) / ru, rel.dot(v) / rv)
        tube = op.get("tube", 0.0014)
        d = (rho - 1.0) * min(ru, rv) / tube
        if abs(d) >= 1.0:
            return 0.0
        return (1.0 - a * a) ** 2 * (1.0 - d * d) ** 2
    center = Vector(op["center"])
    radii = op["radii"]
    frame = op.get("frame")
    if frame is not None:
        u, v, w = frame
        rel = point - center
        q = Vector(
            (
                rel.dot(u) / radii[0],
                rel.dot(v) / radii[1],
                rel.dot(w) / radii[2],
            )
        )
    else:
        q = Vector(
            (
                (point.x - center.x) / radii[0],
                (point.y - center.y) / radii[1],
                (point.z - center.z) / radii[2],
            )
        )
    d2 = q.length_squared
    if d2 >= 1.0:
        return 0.0
    return (1.0 - d2) ** 2


def _ring_basis(op):
    axis = Vector(op["axis"])
    if axis.length < 1e-9:
        return None
    axis.normalize()
    u = Vector(op["u"])
    u = u - axis * u.dot(axis)
    if u.length < 1e-9:
        return None
    u.normalize()
    v = axis.cross(u).normalized()
    return Vector(op["center"]), axis, u, v


def apply_anatomy(obj, ops, report=None):
    """Apply ellipsoidal and ring-falloff displacements to Basis and all keys.

    Each op: {center, radii, amount, direction='normal'|(x,y,z)} for an
    ellipsoid, or {kind='ring', center, axis, u, radii=(ru,rv), tube, axial,
    amount, direction} for a raised/indented fold. Weight is C1-continuous
    at the boundary. The same delta is added to every key so relative key
    deltas (expressions) are preserved exactly.
    """
    if not obj.data.shape_keys:
        return 0
    coords = evaluated_coords(obj)
    keys = obj.data.shape_keys.key_blocks
    touched_total = 0
    for op in ops:
        center = Vector(op["center"])
        amount = float(op["amount"])
        spec = op.get("direction", "normal")
        ring_basis = _ring_basis(op) if op.get("kind") == "ring" else None
        candidates = []
        for index, point in enumerate(coords):
            weight = _weight(point, op, ring_basis)
            if weight > 0.0:
                candidates.append((index, weight))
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
