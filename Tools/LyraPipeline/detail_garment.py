"""Stage: detail_garment.py - geometric cloth folds and stitched seams.

Works on the retopologised garment:

- Displaces vertices along their normals with a multi-octave fold field whose
  amplitude is concentrated where cloth actually bunches (waist, elbows,
  underarm, knees, hem).
- Extracts the garment boundary loops (collar, sleeve hems, bottom hem) and
  builds rounded seam welts along them, weighted and UV-mapped from the nearest
  garment vertex.

Clearance is re-verified afterwards by fix_garment_clearance.py.

Run: blender -b Artifacts/Lyra/base_refined_retopo.blend --python-exit-code 1 \
       --python Tools/LyraPipeline/detail_garment.py -- --output Artifacts/Lyra/base_refined_retopo.blend
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import bmesh
from mathutils import Vector, noise
from mathutils.kdtree import KDTree
from _common import parse_args

GARMENT = "Lyra.female_casualsuit01"
SEAM_RADIUS = 0.0009
SEAM_RING = 4


def _fold_amplitude(p):
    amp = 0.45
    # Waist bunching.
    amp += 1.15 * math.exp(-((p.z - 1.02) / 0.11) ** 2)
    # Elbow / lower sleeve wrinkles on the arms.
    arm = max(0.0, (abs(p.x) - 0.22) / 0.18)
    amp += 1.3 * arm * math.exp(-((p.z - 1.42) / 0.10) ** 2)
    # Underarm tension.
    amp += 0.9 * arm * math.exp(-((p.z - 1.33) / 0.08) ** 2)
    # Knees.
    amp += 0.9 * math.exp(-((p.z - 0.52) / 0.10) ** 2) * max(0.0, 1.0 - abs(p.y) / 0.22)
    # Hem.
    amp += 0.7 * math.exp(-((p.z - 0.12) / 0.07) ** 2)
    return amp


def _fold_field(p):
    return (noise.noise(p * 16.0) * 0.0060
            + noise.noise(p * 38.0) * 0.0026
            + noise.noise(p * 85.0) * 0.0011)


def _apply_folds(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * (_fold_field(v.co) * _fold_amplitude(v.co))
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def _boundary_loops(bm):
    """Ordered boundary loops built only from actual boundary edges, so a loop
    can never jump between disconnected openings."""
    bedges = [e for e in bm.edges if len(e.link_faces) == 1]
    adj = {}
    for e in bedges:
        a, b = e.verts[0].index, e.verts[1].index
        adj.setdefault(a, []).append(b)
        adj.setdefault(b, []).append(a)
    seen = set()
    loops = []
    for start in adj:
        if start in seen:
            continue
        loop = [start]
        seen.add(start)
        prev, cur = None, start
        while True:
            nxt = [n for n in adj[cur] if n != prev]
            if not nxt:
                break
            n = nxt[0]
            if n == loop[0]:
                loop.append(n)
                break
            if n in seen:
                break
            loop.append(n)
            seen.add(n)
            prev, cur = cur, n
        if len(loop) > 4:
            loops.append(loop)
    return loops


def _smooth_loop(obj, loop, iterations=3):
    closed = loop[0] == loop[-1]
    idxs = loop[:-1] if closed else loop
    n = len(idxs)
    if n < 5:
        return
    for _ in range(iterations):
        new = []
        for i in range(n):
            if not closed and (i == 0 or i == n - 1):
                new.append(obj.data.vertices[idxs[i]].co.copy())
                continue
            a = obj.data.vertices[idxs[(i - 1) % n]].co
            b = obj.data.vertices[idxs[(i + 1) % n]].co
            new.append(obj.data.vertices[idxs[i]].co * 0.5 + (a + b) * 0.25)
        for i, co in zip(idxs, new):
            obj.data.vertices[i].co = co
    obj.data.update()


def _vertex_uv(obj, vi):
    for poly in obj.data.polygons:
        for li in poly.loop_indices:
            if obj.data.loops[li].vertex_index == vi:
                return obj.data.uv_layers.active.data[li].uv.copy()
    return Vector((0.5, 0.5))


def _add_seams(obj, rig):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    loops = _boundary_loops(bm)
    bm.free()
    if not loops:
        return 0
    clean = []
    for loop in loops:
        pts = [obj.data.vertices[i].co for i in loop]
        if max((pts[i] - pts[i + 1]).length for i in range(len(pts) - 1)) > 0.035:
            continue
        _smooth_loop(obj, loop)
        clean.append(loop)
    loops = clean

    kd = KDTree(len(obj.data.vertices))
    for i, v in enumerate(obj.data.vertices):
        kd.insert(v.co, i)
    kd.balance()

    verts, faces, srcs, uvs = [], [], [], []
    for loop in loops:
        pts = [obj.data.vertices[i].co.copy() for i in loop]
        if len(pts) < 5:
            continue
        closed = loop[0] == loop[-1]
        if closed:
            pts = pts[:-1]
        n = len(pts)
        start = len(verts)
        for i, p in enumerate(pts):
            if closed:
                tang = pts[(i + 1) % n] - pts[i - 1]
            else:
                if i == 0:
                    tang = pts[1] - pts[0]
                elif i == n - 1:
                    tang = pts[-1] - pts[-2]
                else:
                    tang = pts[i + 1] - pts[i - 1]
            if tang.length < 1e-9:
                tang = Vector((0, 0, 1))
            tang.normalize()
            ref = Vector((0, 0, 1)) if abs(tang.z) < 0.9 else Vector((0, 1, 0))
            nn = tang.cross(ref).normalized()
            bb = tang.cross(nn).normalized()
            vi = loop[i]
            uv = _vertex_uv(obj, vi)
            for k in range(SEAM_RING):
                a = math.tau * k / SEAM_RING
                verts.append(p + (nn * math.cos(a) + bb * math.sin(a)) * SEAM_RADIUS)
                srcs.append(vi)
                uvs.append(uv)
        segs = n if closed else n - 1
        for i in range(segs):
            j = (i + 1) % n
            for k in range(SEAM_RING):
                k2 = (k + 1) % SEAM_RING
                faces.append((start + i * SEAM_RING + k,
                              start + i * SEAM_RING + k2,
                              start + j * SEAM_RING + k2,
                              start + j * SEAM_RING + k))

    if not verts:
        return 0, loops
    me = bpy.data.meshes.new("Lyra.seams")
    me.from_pydata(verts, [], faces)
    me.update()
    for poly in me.polygons:
        poly.use_smooth = True
    for mat in obj.data.materials:
        me.materials.append(mat)
    uvlay = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            uvlay.data[li].uv = uvs[me.loops[li].vertex_index]
    seam_obj = bpy.data.objects.new("Lyra.seams", me)
    bpy.context.scene.collection.objects.link(seam_obj)
    groups = {}
    for vi, src in enumerate(srcs):
        for g in obj.data.vertices[src].groups:
            vg = groups.get(g.group)
            if vg is None:
                vg = seam_obj.vertex_groups.new(name=obj.vertex_groups[g.group].name)
                groups[g.group] = vg
            vg.add([vi], g.weight, "REPLACE")
    arm = seam_obj.modifiers.new("Armature", "ARMATURE")
    arm.object = rig
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    seam_obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.join()
    return len(faces), loops


STITCH_PERIOD = 0.011
STITCH_LENGTH = 0.005
STITCH_RADIUS = 0.00035


def _sample_polyline(pts, closed, distance):
    n = len(pts)
    segs = n if closed else n - 1
    total = sum((pts[(i + 1) % n] - pts[i]).length for i in range(segs))
    if total <= 0:
        return None, None
    d = distance % total
    acc = 0.0
    for i in range(segs):
        a, b = pts[i], pts[(i + 1) % n]
        seg = (b - a).length
        if acc + seg >= d:
            t = (d - acc) / seg if seg > 1e-9 else 0.0
            return a.lerp(b, t), (b - a).normalized()
        acc += seg
    return pts[0], (pts[1] - pts[0]).normalized()


def _add_stitches(obj, rig, loops):
    kd = KDTree(len(obj.data.vertices))
    for i, v in enumerate(obj.data.vertices):
        kd.insert(v.co, i)
    kd.balance()
    verts, faces, srcs, uvs = [], [], [], []
    for loop in loops:
        pts = [obj.data.vertices[i].co.copy() for i in loop]
        if len(pts) < 5:
            continue
        closed = loop[0] == loop[-1]
        if closed:
            pts = pts[:-1]
        n = len(pts)
        segs = n if closed else n - 1
        total = sum((pts[(i + 1) % n] - pts[i]).length for i in range(segs))
        dist = 0.0
        while dist + STITCH_LENGTH < total:
            start = _sample_polyline(pts, closed, dist + STITCH_LENGTH * 0.5)
            dist += STITCH_PERIOD
            if start[0] is None:
                break
            mid, tang = start
            _, vi, _ = kd.find(mid)
            base = obj.data.vertices[vi]
            nrm = base.normal.copy()
            p = mid + nrm * 0.0006
            half = tang * (STITCH_LENGTH * 0.5)
            sp = [p - half, p, p + half]
            uv = _vertex_uv(obj, vi)
            start_i = len(verts)
            for k, q in enumerate(sp):
                for ring in range(3):
                    a = math.tau * ring / 3
                    ref = Vector((0, 0, 1)) if abs(tang.z) < 0.9 else Vector((0, 1, 0))
                    nn = tang.cross(ref).normalized()
                    bb = tang.cross(nn).normalized()
                    verts.append(q + (nn * math.cos(a) + bb * math.sin(a)) * STITCH_RADIUS)
                    srcs.append(vi)
                    uvs.append(uv)
            for k in range(2):
                for ring in range(3):
                    r2 = (ring + 1) % 3
                    faces.append((start_i + k * 3 + ring, start_i + k * 3 + r2,
                                  start_i + (k + 1) * 3 + r2, start_i + (k + 1) * 3 + ring))
    if not verts:
        return 0
    me = bpy.data.meshes.new("Lyra.stitches")
    me.from_pydata(verts, [], faces)
    me.update()
    for poly in me.polygons:
        poly.use_smooth = True
    mat = bpy.data.materials.get("Lyra.stitches") or bpy.data.materials.new("Lyra.stitches")
    me.materials.append(mat)
    uvlay = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            uvlay.data[li].uv = uvs[me.loops[li].vertex_index]
    stitch_obj = bpy.data.objects.new("Lyra.stitches", me)
    bpy.context.scene.collection.objects.link(stitch_obj)
    groups = {}
    for vi, src in enumerate(srcs):
        for g in obj.data.vertices[src].groups:
            vg = groups.get(g.group)
            if vg is None:
                vg = stitch_obj.vertex_groups.new(name=obj.vertex_groups[g.group].name)
                groups[g.group] = vg
            vg.add([vi], g.weight, "REPLACE")
    arm = stitch_obj.modifiers.new("Armature", "ARMATURE")
    arm.object = rig
    stitch_obj.parent = rig
    stitch_obj.matrix_parent_inverse = rig.matrix_world.inverted()
    return len(faces)


def main():
    args = parse_args()
    out = args.output if args.output.endswith(".blend") else "Artifacts/Lyra/base_refined_retopo.blend"
    garment = bpy.data.objects.get(GARMENT)
    rig = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if not garment or not rig:
        raise RuntimeError("garment/rig missing")

    _apply_folds(garment)
    for stale in [o for o in bpy.data.objects if o.name.startswith("Lyra.seams")]:
        bpy.data.objects.remove(stale, do_unlink=True)
    seam_faces, seam_loops = _add_seams(garment, rig)
    stitch_faces = _add_stitches(garment, rig, seam_loops)
    print(f"GARMENT_DETAIL folds applied, seam faces={seam_faces}, stitch faces={stitch_faces}, verts={len(garment.data.vertices)}")

    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out), compress=True)
    print("DETAIL_GARMENT_DONE ->", os.path.abspath(out))


if __name__ == "__main__":
    main()
