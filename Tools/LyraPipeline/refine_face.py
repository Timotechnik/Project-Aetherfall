"""Stage: refine_face.py - modeled eyelid rims and geometric eyelashes.

The MPFB body already carries lid skin, but the eye opening is only the
implicit intersection of a closed lid surface with the eyeball, and the
eyelashes are alpha cards. This stage:

- extracts the real eye aperture contour by front-ray casting against the
  evaluated head,
- builds a rounded lid-margin tube (upper + lower) plus an upper lid crease
  following the body surface,
- grows tapered, curved eyelash tubes from the upper/lower margin,
- copies bone weights from the nearest body vertex and creates Blink_Left /
  Blink_Right shape keys from that vertex's blink deltas so lids and lashes
  keep blinking with the body,
- replaces Lyra.eyelashes01 and adds Lyra.eyelids01.

Run: blender -b Artifacts/Lyra/base_refined.blend --python-exit-code 1 \
       --python Tools/LyraPipeline/refine_face.py -- --output Artifacts/Lyra/base_refined.blend
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from _common import parse_args

BODY = "Lyra"
EYES = "Lyra.low-poly"
LASHES = "Lyra.eyelashes01"
EYELIDS_NAME = "Lyra.eyelids01"
RIM_RADIUS = 0.00075
CREASE_RADIUS = 0.00045
CREASE_OFFSET = 0.0028
RING = 6
CONTOUR_STEPS = 160
LASHES_PER_EYE = 110
LOWER_LASHES_PER_EYE = 30


def _eye_centers():
    eye = bpy.data.objects[EYES]
    mw = eye.matrix_world
    acc = {True: Vector(), False: Vector()}
    cnt = {True: 0, False: 0}
    for v in eye.data.vertices:
        w = mw @ v.co
        left = w.x > 0
        acc[left] += w
        cnt[left] += 1
    return {("L" if k else "R"): acc[k] / max(1, cnt[k]) for k in acc}


def _eval_body_with_masks(body, depsgraph, masks_off):
    saved = []
    if masks_off:
        for m in body.modifiers:
            if m.type == "MASK":
                saved.append((m, m.show_viewport))
                m.show_viewport = False
    depsgraph.update()
    eo = body.evaluated_get(depsgraph)
    me = eo.to_mesh()
    mw = eo.matrix_world.copy()
    coords = [mw @ v.co for v in me.vertices]
    eo.to_mesh_clear()
    for m, state in saved:
        m.show_viewport = state
    depsgraph.update()
    return coords


def _aperture_contour(bvh, center, rng_unused=None):
    """Binary-search the lid margin radius for each angle around the eye axis.

    A ray is cast from far in front of the eye towards +Y. Inside the aperture
    it reaches the back of the socket (y well behind the eye centre); on the
    lids it hits the lid surface in front of the centre.
    """
    gaze = Vector((0, 1, 0))
    front = Vector((0, -0.35, 0))
    points = []
    for i in range(CONTOUR_STEPS):
        ang = math.tau * i / CONTOUR_STEPS
        u = Vector((math.cos(ang), 0.0, math.sin(ang)))

        def is_open(r):
            o = Vector((center.x, center.y, center.z)) + u * r + front
            hit = bvh.ray_cast(o, gaze, 0.7)
            if hit[0] is None:
                return True
            return hit[0].y > center.y + 0.01

        if not is_open(0.0):
            points.append(None)
            continue
        lo, hi = 0.0, 0.03
        if is_open(hi):
            points.append(None)
            continue
        for _ in range(24):
            mid = 0.5 * (lo + hi)
            if is_open(mid):
                lo = mid
            else:
                hi = mid
        r = 0.5 * (lo + hi)
        o = Vector((center.x, center.y, center.z)) + u * r + front
        hit = bvh.ray_cast(o, gaze, 0.7)
        if hit[0] is None:
            points.append(None)
            continue
        points.append(hit[0].copy())
    # Fill gaps by angular interpolation.
    valid = [(i, p) for i, p in enumerate(points) if p is not None]
    if len(valid) < CONTOUR_STEPS // 3:
        raise RuntimeError("eye aperture contour extraction failed")
    out = []
    for i in range(CONTOUR_STEPS):
        if points[i] is not None:
            out.append(points[i])
            continue
        # nearest valid neighbours by angle
        prev = next(p for j, p in reversed(valid) if j <= i) if any(j <= i for j, _ in valid) else valid[-1][1]
        nxt = next(p for j, p in valid if j >= i) if any(j >= i for j, _ in valid) else valid[0][1]
        out.append((prev + nxt) * 0.5)
    # smooth
    for _ in range(3):
        out = [(out[i - 1] + out[i] * 2 + out[(i + 1) % len(out)]) * 0.25 for i in range(len(out))]
    return out


def _frame(tangent):
    t = tangent.normalized()
    ref = Vector((0, 1, 0)) if abs(t.y) < 0.9 else Vector((0, 0, 1))
    n = t.cross(ref).normalized()
    b = t.cross(n).normalized()
    return n, b


def _tube(points, radii, ring, closed, base_index):
    verts = []
    faces = []
    count = len(points)
    for i, p in enumerate(points):
        if closed:
            tangent = points[(i + 1) % count] - points[i - 1]
        else:
            if i == 0:
                tangent = points[1] - points[0]
            elif i == count - 1:
                tangent = points[-1] - points[-2]
            else:
                tangent = points[i + 1] - points[i - 1]
        if tangent.length < 1e-9:
            tangent = Vector((0, 0, 1))
        n, b = _frame(tangent)
        r = radii[i]
        for k in range(ring):
            a = math.tau * k / ring
            verts.append(p + (n * math.cos(a) + b * math.sin(a)) * r)
    segs = count if closed else count - 1
    for i in range(segs):
        j = (i + 1) % count
        for k in range(ring):
            k2 = (k + 1) % ring
            faces.append((base_index + i * ring + k,
                          base_index + i * ring + k2,
                          base_index + j * ring + k2,
                          base_index + j * ring + k))
    return verts, faces


def _ribbon(points, radii, normal, base_index):
    """Flat hair card strip: two verts per point, normal facing outward."""
    verts, faces = [], []
    nrm = normal.normalized()
    for i, p in enumerate(points):
        if i == 0:
            tangent = points[1] - points[0]
        elif i == len(points) - 1:
            tangent = points[-1] - points[-2]
        else:
            tangent = points[i + 1] - points[i - 1]
        if tangent.length < 1e-9:
            tangent = Vector((0, 0, 1))
        side = tangent.cross(nrm)
        if side.length < 1e-9:
            side = Vector((1, 0, 0))
        side.normalize()
        r = radii[i]
        verts.append(p - side * r)
        verts.append(p + side * r)
    for i in range(len(points) - 1):
        a = base_index + i * 2
        faces.append((a, a + 1, a + 3, a + 2))
    return verts, faces


def _nearest(kd, p):
    _, idx, _ = kd.find(p)
    return idx


def main():
    args = parse_args()
    out = args.output if args.output.endswith(".blend") else "Artifacts/Lyra/base_refined.blend"
    depsgraph = bpy.context.evaluated_depsgraph_get()
    body = bpy.data.objects.get(BODY)
    rig = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    eyes = bpy.data.objects.get(EYES)
    old_lashes = bpy.data.objects.get(LASHES)
    existing_lids = bpy.data.objects.get(EYELIDS_NAME)
    if existing_lids:
        bpy.data.objects.remove(existing_lids, do_unlink=True)
    if not body or not rig or not eyes:
        raise RuntimeError("body/rig/eyes missing")

    # --- corneal bulge: anatomical curvature over iris and pupil ---------
    forward = Vector((0, -1, 0))
    keys = eyes.data.shape_keys.key_blocks if eyes.data.shape_keys else []
    for sign in (1, -1):
        group = [v for v in eyes.data.vertices if (v.co.x > 0) == (sign > 0)]
        if len(group) < 8:
            continue
        center = sum((v.co for v in group), Vector()) / len(group)
        for v in group:
            d = v.co - center
            if d.length < 1e-6:
                continue
            cosang = d.normalized().dot(forward)
            if cosang <= 0.2:
                continue
            w = ((cosang - 0.2) / 0.8) ** 2
            delta = d.normalized() * (0.0012 * w)
            if keys:
                for kb in keys:
                    kb.data[v.index].co += delta
            else:
                v.co += delta
    print("CORNEA bulge applied")

    # --- transparent corneal shell over the iris/pupil -------------------
    cap = {}
    for sign in (1, -1):
        group = [v for v in eyes.data.vertices if (v.co.x > 0) == (sign > 0)]
        if len(group) < 8:
            continue
        center = sum((v.co for v in group), Vector()) / len(group)
        bone = "Eye.Left" if sign > 0 else "Eye.Right"
        for v in group:
            d = v.co - center
            if d.length < 1e-6:
                continue
            if d.normalized().dot(forward) > 0.55:
                cap[v.index] = (center, bone)
    if cap:
        order = sorted(cap)
        remap = {vi: k for k, vi in enumerate(order)}
        cverts = []
        cweights = []
        for vi in order:
            v = eyes.data.vertices[vi]
            center, bone = cap[vi]
            cverts.append(v.co + (v.co - center).normalized() * 0.0003)
            cweights.append(bone)
        cfaces = []
        for poly in eyes.data.polygons:
            if all(vi in cap for vi in poly.vertices):
                cfaces.append(tuple(remap[vi] for vi in poly.vertices))
        if cfaces:
            cme = bpy.data.meshes.new("Lyra.cornea")
            cme.from_pydata(cverts, [], cfaces)
            cme.update()
            cob = bpy.data.objects.new("Lyra.cornea", cme)
            bpy.context.scene.collection.objects.link(cob)
            cmat = bpy.data.materials.get("Lyra.cornea") or bpy.data.materials.new("Lyra.cornea")
            cme.materials.append(cmat)
            for bone_name in ("Eye.Left", "Eye.Right"):
                vg = cob.vertex_groups.new(name=bone_name)
                ids = [i for i, b in enumerate(cweights) if b == bone_name]
                if ids:
                    vg.add(ids, 1.0, "REPLACE")
            mod = cob.modifiers.new("Armature", "ARMATURE")
            mod.object = rig
            cob.parent = rig
            print("CORNEA_SHELL verts", len(cverts), "faces", len(cfaces))



    # Full evaluated head for ray casting (helpers/masks as they render).
    full_coords = _eval_body_with_masks(body, depsgraph, masks_off=False)
    bm = bmesh.new()
    for co in full_coords:
        bm.verts.new(co)
    bm.verts.ensure_lookup_table()
    # Rebuild faces from the evaluated body mesh for a real BVH.
    bm.free()
    eo = body.evaluated_get(depsgraph)
    emesh = eo.to_mesh()
    bm = bmesh.new()
    bm.from_mesh(emesh)
    bm.transform(eo.matrix_world)
    bvh = BVHTree.FromBMesh(bm)
    bm.free()
    eo.to_mesh_clear()



    # Evaluated space with masks off preserves raw vertex order for mapping.
    mapped = _eval_body_with_masks(body, depsgraph, masks_off=True)
    if len(mapped) != len(body.data.vertices):
        raise RuntimeError(f"mapping mismatch {len(mapped)} vs {len(body.data.vertices)}")
    kd = KDTree(len(mapped))
    for i, co in enumerate(mapped):
        kd.insert(co, i)
    kd.balance()



    centers = _eye_centers()

    skin_mat = body.data.materials[0]
    lash_mats = list(old_lashes.data.materials) if old_lashes else []

    # Collect all geometry in one combined list first, then split by object.
    rng = random.Random(20261220)
    lid_verts, lid_faces = [], []
    lash_verts, lash_faces = [], []
    brow_verts, brow_faces = [], []
    lid_src, lash_src, brow_src = [], [], []
    men_verts, men_faces, men_src = [], [], []
    brow_old = bpy.data.objects.get("Lyra.eyebrow001")
    brow_mats = list(brow_old.data.materials) if brow_old else []
    head_center = Vector((0.0, -0.05, 1.989))

    def add_geom(dst_v, dst_f, dst_src, v, f, src):
        base = len(dst_v)
        dst_v.extend(v)
        dst_f.extend((a + base, b + base, c + base, d + base) for a, b, c, d in f)
        dst_src.extend(src)

    contour_all = {}
    for label, center in centers.items():
        contour = _aperture_contour(bvh, center)
        contour_all[label] = contour
        # Lift the rim very slightly off the lid surface.
        rim_pts = []
        for p in contour:
            hit = bvh.find_nearest(p)
            n = hit[1] if hit[1] is not None else Vector((0, -1, 0))
            rim_pts.append(p + n * 0.0002)
        src = [_nearest(kd, p) for p in rim_pts]

        v, f = _tube(rim_pts, [RIM_RADIUS] * len(rim_pts), RING, True, 0)
        add_geom(lid_verts, lid_faces, lid_src, v, f, src * RING)

        # Tear meniscus: thin wet line just inside the lid margin.
        men_pts = [p - (p - center).normalized() * 0.0008 for p in rim_pts]
        mv, mf = _tube(men_pts, [0.00035] * len(men_pts), 4, True, 0)
        add_geom(men_verts, men_faces, men_src, mv, mf, src * 4)

        # Upper lid crease: project a contour lifted upwards onto the skin.
        crease = []
        for p in contour:
            if p.z <= center.z + 0.0005:
                continue
            q = Vector((p.x, p.y, p.z + CREASE_OFFSET))
            hit = bvh.find_nearest(q)
            if hit[0] is not None:
                crease.append(hit[0] + hit[1] * 0.0002)
        if len(crease) > 8:
            src = [_nearest(kd, p) for p in crease]
            v, f = _tube(crease, [CREASE_RADIUS] * len(crease), RING, False, 0)
            add_geom(lid_verts, lid_faces, lid_src, v, f, src * RING)

        # Eyelashes from the lid margin.
        upper = [(i, p) for i, p in enumerate(contour) if p.z > center.z]
        lower = [(i, p) for i, p in enumerate(contour) if p.z <= center.z]
        for group, count, lmin, lmax, up in (
            (upper, LASHES_PER_EYE, 0.007, 0.012, 1.0),
            (lower, LOWER_LASHES_PER_EYE, 0.0035, 0.006, -0.6),
        ):
            if len(group) < 4:
                continue
            for k in range(count):
                i = int(round((k / count) * (len(group) - 1)))
                _, root = group[i]
                outward = (root - center)
                outward.y = 0
                if outward.length < 1e-6:
                    continue
                outward.normalize()
                fwd = Vector((0, -1, 0))
                d = (outward * 0.75 + fwd * 0.9 + Vector((0, 0, up)) * 0.75).normalized()
                length = rng.uniform(lmin, lmax)
                pts = [root.copy()]
                cur = root.copy()
                for s in range(5):
                    t = (s + 1) / 5
                    # curl: rotate direction towards up/outward over length
                    curl = Vector((0, 0, up)) * 0.5 * t + outward * 0.25 * t
                    dd = (d + curl).normalized()
                    cur = cur + dd * (length / 5)
                    pts.append(cur.copy())
                radii = [0.00022 * (1 - i / len(pts)) ** 0.6 + 0.00002 for i in range(len(pts))]
                src = [_nearest(kd, p) for p in pts]
                v, f = _tube(pts, radii, 3, False, 0)
                add_geom(lash_verts, lash_faces, lash_src, v, f, src * 3)

    # --- geometric eyebrows ---------------------------------------------
    if brow_old:
        import numpy as np
        bbm = bmesh.new()
        bbm.from_mesh(brow_old.data)
        bbm.transform(brow_old.matrix_world)
        bbm.faces.ensure_lookup_table()
        axes = {}
        navgs = {}
        for left in (True, False):
            co = np.array([v.co[:] for v in bbm.verts if (v.co.x > 0) == left])
            if len(co) < 4:
                axes[left] = Vector((1, 0, 0))
                continue
            c = co.mean(axis=0)
            w, vec = np.linalg.eigh(np.cov((co - c).T))
            ax = Vector(vec[:, int(np.argmax(w))]).normalized()
            if ax.z < 0:
                ax = -ax
            if left and ax.x < 0:
                ax = -ax
            if (not left) and ax.x > 0:
                ax = -ax
            axes[left] = ax
            nmean = Vector((0, 0, 0))
            for f in bbm.faces:
                if any((v.co.x > 0) == left for v in f.verts):
                    nmean += f.normal
            navgs[left] = nmean.normalized() if nmean.length > 1e-6 else Vector((0, -1, 0))
        areas = [f.calc_area() for f in bbm.faces]
        for _ in range(2000):
            f = rng.choices(bbm.faces, weights=areas)[0]
            vs = [v.co for v in f.verts]
            tri = [(vs[0], vs[i], vs[i + 1]) for i in range(1, len(vs) - 1)]
            a, b, c = tri[rng.randrange(len(tri))]
            u, w = rng.random(), rng.random()
            if u + w > 1.0:
                u, w = 1.0 - u, 1.0 - w
            p = a + (b - a) * u + (c - a) * w
            n = f.normal.copy()
            if n.dot(p - head_center) < 0:
                n = -n
            axis = axes[p.x > 0]
            n = navgs[p.x > 0]
            up_t = (Vector((0, 0, 1)) - axis * axis.z).normalized()
            if up_t.z < 0:
                up_t = -up_t
            p = p + up_t * rng.uniform(-0.0035, 0.0035)
            along = (p - head_center).dot(axis)
            t_span = min(1.0, max(0.0, (along - 0.012) / 0.048))
            dens = 0.30 + 0.70 * math.exp(-((t_span - 0.42) / 0.34) ** 2)
            if rng.random() > dens:
                continue
            d = (axis * 0.92 + up_t * (0.30 - 0.55 * t_span) + n * 0.03).normalized()
            length = rng.uniform(0.002, 0.0042) * (0.8 + 0.4 * math.sin(math.pi * t_span))
            pts = [p.copy()]
            cur = p.copy()
            for si in range(5):
                t = (si + 1) / 5
                dd = (d + up_t * 0.10 * t).normalized()
                cur = cur + dd * (length / 5)
                pts.append(cur.copy())
            radii = [0.000085 * (1 - i / len(pts)) ** 0.6 + 0.000008 for i in range(len(pts))]
            src = [_nearest(kd, q) for q in pts]
            v, ff = _ribbon(pts, radii, navgs[p.x > 0], 0)
            add_geom(brow_verts, brow_faces, brow_src, v, ff, src * 2)
        bbm.free()
        print("BROWS verts", len(brow_verts), "faces", len(brow_faces))

    # --- shape key deltas from nearest body vertex -----------------------
    basis = body.data.shape_keys.key_blocks.get("Basis") if body.data.shape_keys else None
    blink = {}
    for name in ("Blink_Left", "Blink_Right"):
        kb = body.data.shape_keys.key_blocks.get(name) if body.data.shape_keys else None
        blink[name] = kb

    def make_object(name, verts, faces, srcs, mats, shape_sources=None):
        me = bpy.data.meshes.new(name)
        me.from_pydata(verts, [], faces)
        me.update()
        for poly in me.polygons:
            poly.use_smooth = True
        for m in mats:
            me.materials.append(m)
        obj = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(obj)
        # weights
        groups = {}
        for vi, bi in enumerate(srcs):
            for g in body.data.vertices[bi].groups:
                vg = groups.get(g.group)
                if vg is None:
                    vg = obj.vertex_groups.new(name=body.vertex_groups[g.group].name)
                    groups[g.group] = vg
                vg.add([vi], g.weight, "REPLACE")
        # shape keys
        basis_key = obj.shape_key_add(name="Basis", from_mix=False)
        sources = shape_sources if shape_sources is not None else blink
        for kname, kb in sources.items():
            if kb is None:
                continue
            key = obj.shape_key_add(name=kname, from_mix=False)
            for vi, bi in enumerate(srcs):
                delta = kb.data[bi].co - basis.data[bi].co
                key.data[vi].co = basis_key.data[vi].co + delta
        mod = obj.modifiers.new("Armature", "ARMATURE")
        mod.object = rig
        obj.parent = rig
        obj.matrix_parent_inverse = rig.matrix_world.inverted()
        return obj

    lids = make_object(EYELIDS_NAME, lid_verts, lid_faces, lid_src, [skin_mat] if skin_mat else [])
    print("EYELIDS verts", len(lid_verts), "faces", len(lid_faces))
    if men_faces:
        men_mat = bpy.data.materials.get("Lyra.meniscus") or bpy.data.materials.new("Lyra.meniscus")
        make_object("Lyra.meniscus", men_verts, men_faces, men_src, [men_mat])
        print("MENISCUS verts", len(men_verts), "faces", len(men_faces))

    # --- fingernail plates conformed to the fingertips --------------------
    nail_verts, nail_faces, nail_src = [], [], []
    tips = []
    for bone in rig.data.bones:
        if not bone.name.startswith("Finger") or not bone.name.endswith(("_3.Left", "_3.Right")):
            continue
        head = rig.matrix_world @ bone.head_local
        tail = rig.matrix_world @ bone.tail_local
        parent = bone.parent
        if parent is None:
            continue
        prev = rig.matrix_world @ parent.head_local
        tips.append((head, tail, prev))
    for head, tail, prev in tips:
        axis = (tail - head)
        if axis.length < 1e-6:
            continue
        axis.normalize()
        incoming = (head - prev)
        if incoming.length < 1e-6:
            continue
        incoming.normalize()
        bend = axis - incoming
        bend = bend - axis * bend.dot(axis)
        if bend.length < 1e-6:
            continue
        palm = bend.normalized()
        dorsal = -palm
        center = tail - axis * 0.006 + dorsal * 0.002
        u = axis
        v = u.cross(dorsal)
        if v.length < 1e-6:
            continue
        v.normalize()
        nrm = u.cross(v).normalized()
        if nrm.dot(dorsal) < 0:
            nrm = -nrm
        rings = [(0.0, 1.0), (0.5, 0.9), (1.0, 0.0)]
        start_i = len(nail_verts)
        for ri, (rr, _s) in enumerate(rings):
            count = 1 if rr == 0 else 8
            for k in range(count):
                a = math.tau * k / count
                q = center + u * (0.0035 * rr * math.cos(a)) + v * (0.0055 * rr * math.sin(a))
                hit = bvh.find_nearest(q, 0.03)
                if hit[0] is None:
                    q = q
                else:
                    q = hit[0] + hit[1] * 0.0005
                nail_verts.append(q)
                nail_src.append(_nearest(kd, q))
        for k in range(8):
            a = start_i + 1 + k
            b = start_i + 1 + (k + 1) % 8
            nail_faces.append((start_i, a, b))
        for k in range(8):
            a = start_i + 1 + k
            b = start_i + 1 + (k + 1) % 8
            nail_faces.append((a, start_i + 9 + k, start_i + 9 + (k + 1) % 8, b))
    if nail_faces:
        nail_mat = bpy.data.materials.get("Lyra.nails") or bpy.data.materials.new("Lyra.nails")
        make_object("Lyra.nails", nail_verts, nail_faces, nail_src, [nail_mat])
        print("NAILS verts", len(nail_verts), "faces", len(nail_faces))
    if old_lashes:
        lash_obj = make_object(LASHES, lash_verts, lash_faces, lash_src, lash_mats)
        bpy.data.objects.remove(old_lashes, do_unlink=True)
        lash_obj.name = LASHES
    else:
        make_object(LASHES, lash_verts, lash_faces, lash_src, lash_mats)
    print("LASHES verts", len(lash_verts), "faces", len(lash_faces))
    if brow_old and brow_verts:
        brow_shapes = {"Blink_Left": blink.get("Blink_Left"), "Blink_Right": blink.get("Blink_Right")}
        if body.data.shape_keys:
            brow_shapes["Brow_Raise"] = body.data.shape_keys.key_blocks.get("Brow_Raise")
        brow_obj = make_object("Lyra.eyebrow001", brow_verts, brow_faces, brow_src,
                               brow_mats, shape_sources=brow_shapes)
        bpy.data.objects.remove(brow_old, do_unlink=True)
        brow_obj.name = "Lyra.eyebrow001"

    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out), compress=True)
    print("REFINE_FACE_DONE ->", os.path.abspath(out))


if __name__ == "__main__":
    main()
