"""Stage: refine_hair.py - replace card-based hair with geometric strand tubes.

Traces strand flow lines over the existing hair card surface (direction of
increasing distance from the scalp), then builds tapered, noise-modulated tube
geometry with ring topology, per-strand UVs and bone weights copied from the
nearest card vertex. The result keeps the hairstyle silhouette and the existing
Head/Neck/chest weighting contract, but is real strand geometry instead of
alpha cards.

Run: blender -b Artifacts/Lyra/base_highres.blend --python-exit-code 1 \
       --python Tools/LyraPipeline/refine_hair.py -- --output Artifacts/Lyra/base_refined.blend
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import bmesh
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from _common import parse_args

HAIR_OBJECT = "Lyra.long01"
BODY_OBJECT = "Lyra"
STRAND_COUNT = 5200
STEP_LEN = 0.008
MAX_STEPS = 400
RING_SEGMENTS = 3
ROOT_RADIUS = 0.0006
TIP_RADIUS = 0.00004
SCALP_REACH = 0.02


def _eval_mesh_world(obj, depsgraph):
    eo = obj.evaluated_get(depsgraph)
    me = eo.to_mesh()
    mw = eo.matrix_world.copy()
    coords = [mw @ v.co for v in me.vertices]
    eo.to_mesh_clear()
    return coords


def _build_scalp_kd(body_coords, head_center_z):
    pts = [c for c in body_coords if c.z > head_center_z - 0.12]
    kd = KDTree(len(pts))
    for i, c in enumerate(pts):
        kd.insert(c, i)
    kd.balance()
    return kd


def _hair_islands(bm):
    seen = set()
    islands = []
    for f in bm.faces:
        if f.index in seen:
            continue
        stack = [f]
        seen.add(f.index)
        comp = []
        while stack:
            cur = stack.pop()
            comp.append(cur)
            for e in cur.edges:
                for nf in e.link_faces:
                    if nf.index not in seen:
                        seen.add(nf.index)
                        stack.append(nf)
        islands.append(comp)
    return islands


def _trace_strands(bm, bvh, scalp_kd, rng, head_bvh, head_center):
    """Follow each card island from its scalp-side end to its tip along the
    mesh graph (Dijkstra distance), spreading strands laterally across the
    card width. Robust against thin-card ray-cast misses."""
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    islands = _hair_islands(bm)
    total_faces = sum(len(c) for c in islands) or 1
    all_strands = []

    def vertex_adjacency(comp):
        vids = set()
        for f in comp:
            vids.update(v.index for v in f.verts)
        adj = {i: set() for i in vids}
        for f in comp:
            for e in f.edges:
                a, b = e.verts[0].index, e.verts[1].index
                if a in adj and b in adj:
                    adj[a].add(b)
                    adj[b].add(a)
        return vids, adj

    cap_faces = set()
    if islands:
        cap = max(islands, key=len)
        cap_faces = {f.index for f in cap}
    for comp in islands:
        if comp and comp[0].index in cap_faces:
            # Scalp under-layer: fine short strands rooted across the cap area
            # (which lies on the scalp), flowing down the head surface. This
            # supplies natural hairline/crown density without the card helmet.
            cap_ids = sorted({v.index for f in comp for v in f.verts})
            for ci in cap_ids:
                for _rep in range(2):
                    p = bm.verts[ci].co.copy()
                    outward = p - head_center
                    outward.z *= 0.15
                    if outward.length < 1e-6:
                        outward = Vector((0, -1, 0))
                    outward.normalize()
                    direction = (Vector((0, 0, -1)) * 0.55 + outward * 0.45).normalized()
                    pts = [p.copy()]
                    front = p.y < head_center.y - 0.01
                    steps = 1 if front else rng.randint(7, 20)
                    for _ in range(steps):
                        q = p + direction * 0.006
                        loc, nor, _, dist = head_bvh.find_nearest(q, 0.03)
                        if loc is None:
                            break
                        if nor.dot(loc - head_center) < 0:
                            nor = -nor
                        loc = loc + nor * rng.uniform(0.0030, 0.0055)
                        step = loc - p
                        if step.length < 1e-5:
                            break
                        direction = (step.normalized() * 0.55 + Vector((0, 0, -1)) * 0.35 + outward * 0.10).normalized()
                        if direction.z > -0.15:
                            direction.z = -0.15
                            direction.normalize()
                        p = loc
                        pts.append(p.copy())
                    if len(pts) >= 4:
                        all_strands.append(pts)
            continue
        vids, adj = vertex_adjacency(comp)
        if not vids or not adj:
            continue
        zs = {i: bm.verts[i].co.z for i in vids}
        zmin, zmax = min(zs.values()), max(zs.values())
        span = max(1e-5, zmax - zmin)
        # Root end = scalp end. Long strips start at the top; the compact cap
        # island is rooted at the crown as well.
        roots = [i for i in vids if zs[i] >= zmax - max(0.03, span * 0.04)]
        if not roots:
            continue
        # Dijkstra distance from roots over the island graph.
        import heapq
        dist = {i: float("inf") for i in vids}
        heap = []
        for r in roots:
            dist[r] = 0.0
            heapq.heappush(heap, (0.0, r))
        while heap:
            d, u = heapq.heappop(heap)
            if d > dist[u]:
                continue
            for w in adj[u]:
                nd = d + (bm.verts[u].co - bm.verts[w].co).length
                if nd < dist[w]:
                    dist[w] = nd
                    heapq.heappush(heap, (nd, w))
        reachable = [i for i in vids if dist[i] < float("inf")]
        if len(reachable) < 4:
            continue
        maxd = max(dist[i] for i in reachable)
        if maxd < 0.02:
            continue
        width = max(0.01, min(0.05, span * 0.5))
        n = max(3, round(STRAND_COUNT * len(comp) / total_faces))
        tips = {i for i in reachable if dist[i] >= maxd - 1e-4}
        for k in range(n):
            cur = roots[(k * 13) % len(roots)]
            path = [cur]
            prev = None
            side = None
            for _step in range(MAX_STEPS):
                nbrs = [w for w in adj[cur] if dist[w] > dist[cur] + 1e-6]
                if not nbrs:
                    break
                if prev is not None and len(nbrs) > 1:
                    dirp = (bm.verts[cur].co - bm.verts[prev].co).normalized()
                    nbrs.sort(key=lambda w: -((bm.verts[w].co - bm.verts[cur].co).normalized().dot(dirp)))
                    nxt = nbrs[0] if rng.random() < 0.8 else rng.choice(nbrs)
                else:
                    nxt = max(nbrs, key=lambda w: dist[w]) if rng.random() < 0.8 else rng.choice(nbrs)
                prev, cur = cur, nxt
                path.append(cur)
                if cur in tips:
                    break
            if len(path) < 4:
                continue
            pts = [bm.verts[i].co.copy() for i in path]
            # lateral fan-out across the card width, smoothly tapered
            off = rng.uniform(-width * 0.5, width * 0.5)
            for k in range(1, len(pts) - 1):
                tang = (pts[k + 1] - pts[k - 1])
                if tang.length < 1e-9:
                    continue
                tang.normalize()
                nor = (bm.verts[path[k]].normal).copy()
                sidev = tang.cross(nor)
                if sidev.length < 1e-6:
                    sidev = tang.cross(Vector((0, 0, 1)))
                if sidev.length > 1e-6:
                    sidev.normalize()
                    tt = k / (len(pts) - 1)
                    pts[k] = pts[k] + sidev * off * min(1.0, tt * 3.0)
            all_strands.append(pts)
    return all_strands


def _clump(strands, guide_spacing=6, strength=0.35):
    """Pull strands toward nearby guide strands, ramping from root to tip."""
    guides = [s for i, s in enumerate(strands) if i % guide_spacing == 0 and len(s) >= 3]
    if not guides:
        return strands
    out = []
    for s in strands:
        if len(s) < 3:
            out.append(s)
            continue
        root = s[0]
        guide = min(guides, key=lambda g: (g[0] - root).length_squared)
        n, m = len(s), len(guide)
        clumped = []
        for k, p in enumerate(s):
            t = k / (n - 1)
            gi = min(m - 1, int(round(t * (m - 1))))
            clumped.append(p.lerp(guide[gi], strength * t))
        out.append(clumped)
    return out


def _smooth_and_resample(pts, spacing=0.007):
    if len(pts) < 3:
        return pts
    sm = [pts[0]]
    for i in range(1, len(pts) - 1):
        sm.append((pts[i - 1] + pts[i] * 2 + pts[i + 1]) * 0.25)
    sm.append(pts[-1])
    lengths = [0.0]
    for i in range(1, len(sm)):
        lengths.append(lengths[-1] + (sm[i] - sm[i - 1]).length)
    total = lengths[-1]
    if total <= spacing * 3:
        return sm
    out = []
    n = max(3, int(total / spacing))
    j = 0
    for k in range(n + 1):
        target = total * k / n
        while j < len(lengths) - 2 and lengths[j + 1] < target:
            j += 1
        seg = lengths[j + 1] - lengths[j]
        t = (target - lengths[j]) / seg if seg > 1e-9 else 0.0
        out.append(sm[j].lerp(sm[j + 1], t))
    return out


def _ortho_frame(tangent):
    t = tangent.normalized()
    ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
    n = t.cross(ref).normalized()
    b = t.cross(n).normalized()
    return n, b


def _build_strand_mesh(strands, src_mesh, src_kd, rng):
    verts = []
    faces = []
    vert_uvs = []
    vert_cols = []
    weights = []
    for si, raw in enumerate(strands):
        pts = _smooth_and_resample(raw)
        if len(pts) < 4:
            continue
        # gentle waviness so strands do not read as extruded cards
        phase = rng.uniform(0, math.tau)
        amp = rng.uniform(0.0005, 0.0018)
        for i in range(1, len(pts) - 1):
            t = i / (len(pts) - 1)
            n, b = _ortho_frame(pts[i + 1] - pts[i - 1])
            off = n * math.sin(phase + t * 9.0) * amp * t + b * math.cos(phase * 1.7 + t * 7.0) * amp * 0.6 * t
            pts[i] = pts[i] + off
        ring_start = len(verts)
        for i, p in enumerate(pts):
            t = i / (len(pts) - 1)
            if i == 0:
                tangent = pts[1] - pts[0]
            elif i == len(pts) - 1:
                tangent = pts[-1] - pts[-2]
            else:
                tangent = pts[i + 1] - pts[i - 1]
            if tangent.length < 1e-9:
                tangent = Vector((0, 0, -1))
            n, b = _ortho_frame(tangent)
            r = ROOT_RADIUS * (1 - t) ** 0.6 + TIP_RADIUS
            tdir = tangent.normalized()
            tcol = (tdir * 0.5 + Vector((0.5, 0.5, 0.5)))
            for k in range(RING_SEGMENTS):
                ang = math.tau * k / RING_SEGMENTS
                verts.append(p + (n * math.cos(ang) + b * math.sin(ang)) * r)
                vert_uvs.append((k / RING_SEGMENTS, t))
                vert_cols.append(tcol)
                _, idx, _ = src_kd.find(p)
                weights.append(src_mesh.vertices[idx].groups)
        for i in range(len(pts) - 1):
            for k in range(RING_SEGMENTS):
                a = ring_start + i * RING_SEGMENTS + k
                b0 = ring_start + i * RING_SEGMENTS + (k + 1) % RING_SEGMENTS
                c = ring_start + (i + 1) * RING_SEGMENTS + (k + 1) % RING_SEGMENTS
                d = ring_start + (i + 1) * RING_SEGMENTS + k
                faces.append((a, b0, c, d))
    return verts, faces, vert_uvs, vert_cols, weights


def main():
    args = parse_args()
    out = args.output if args.output.endswith(".blend") else "Artifacts/Lyra/base_refined.blend"
    depsgraph = bpy.context.evaluated_depsgraph_get()

    hair = bpy.data.objects.get(HAIR_OBJECT)
    body = bpy.data.objects.get(BODY_OBJECT)
    rig = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    if not hair or not body or not rig:
        raise RuntimeError("hair/body/rig missing")

    hair_mw = hair.matrix_world.copy()
    bm = bmesh.new()
    bm.from_mesh(hair.data)
    bm.transform(hair_mw)
    bvh = BVHTree.FromBMesh(bm)

    body_coords = _eval_mesh_world(body, depsgraph)
    head_bone = rig.data.bones.get("Head")
    head_z = head_bone.head_local.z if head_bone else max(c.z for c in body_coords) - 0.15
    head_center = head_bone.head_local.copy() if head_bone else Vector((0, 0, head_z))
    scalp_kd = _build_scalp_kd(body_coords, head_z)
    eo = body.evaluated_get(depsgraph)
    emesh = eo.to_mesh()
    ebm = bmesh.new()
    ebm.from_mesh(emesh)
    ebm.transform(eo.matrix_world)
    head_bvh = BVHTree.FromBMesh(ebm)
    ebm.free()
    eo.to_mesh_clear()

    src_kd = KDTree(len(hair.data.vertices))
    for i, v in enumerate(hair.data.vertices):
        src_kd.insert(hair_mw @ v.co, i)
    src_kd.balance()

    rng = random.Random(20261220)
    strands = _trace_strands(bm, bvh, scalp_kd, rng, head_bvh, head_center)
    print("TRACED strands:", len(strands), "avg pts:", sum(len(s) for s in strands) / max(1, len(strands)))
    strands = _clump(strands)
    print("CLUMPED strands:", len(strands))
    bm.free()
    if len(strands) < 50:
        raise RuntimeError(f"too few strands traced ({len(strands)})")

    verts, faces, vert_uvs, vert_cols, weights = _build_strand_mesh(strands, hair.data, src_kd, rng)
    print("STRAND MESH verts:", len(verts), "faces:", len(faces))

    me = bpy.data.meshes.new("Lyra.long01.strands")
    me.from_pydata(verts, [], faces)
    me.update()
    for poly in me.polygons:
        poly.use_smooth = True
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            uv.data[li].uv = vert_uvs[me.loops[li].vertex_index]
    ca = me.color_attributes.new(name="StrandTangent", type="FLOAT_COLOR", domain="POINT")
    for i, c in enumerate(vert_cols):
        ca.data[i].color = (c.x, c.y, c.z, 1.0)
    for mat in hair.data.materials:
        me.materials.append(mat)

    obj = bpy.data.objects.new(hair.name, me)
    bpy.context.scene.collection.objects.link(obj)
    obj.matrix_world = hair_mw

    # Copy bone weights from nearest card vertex.
    group_names = [g.name for g in hair.vertex_groups]
    vgs = [obj.vertex_groups.new(name=n) for n in group_names]
    for vi, groups in enumerate(weights):
        for g in groups:
            if g.group < len(vgs) and g.weight > 1e-5:
                vgs[g.group].add([vi], g.weight, "REPLACE")
    # normalize to 4 influences
    for v in me.vertices:
        gs = sorted(((g.group, g.weight) for g in v.groups), key=lambda kv: -kv[1])[:4]
        total = sum(w for _, w in gs) or 1.0
        for gi, w in gs:
            vgs[gi].add([v.index], w / total, "REPLACE")

    mod = obj.modifiers.new("Armature", "ARMATURE")
    mod.object = rig
    obj.parent = rig
    obj.matrix_parent_inverse = rig.matrix_world.inverted()


    # Keep the scalp cap island as an underlying base so the crown stays
    # covered between strands; the long strips are replaced by strand tubes.
    bm = bmesh.new()
    bm.from_mesh(hair.data)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    islands = _hair_islands(bm)
    cap_faces = {f.index for f in max(islands, key=len)} if islands else set()
    bm.free()
    cap = hair.copy()
    cap.data = hair.data.copy()
    cap.name = hair.name + ".cap"
    bpy.context.scene.collection.objects.link(cap)
    cbm = bmesh.new()
    cbm.from_mesh(cap.data)
    cbm.faces.ensure_lookup_table()
    doomed = [f for f in cbm.faces if f.index not in cap_faces]
    bmesh.ops.delete(cbm, geom=doomed, context="FACES")
    cbm.to_mesh(cap.data)
    cbm.free()
    ccol = cap.data.color_attributes.get("StrandTangent")
    if ccol is None:
        ccol = cap.data.color_attributes.new(name="StrandTangent", type="FLOAT_COLOR", domain="POINT")
    for d in ccol.data:
        d.color = (0.5, 0.0, 0.5, 0.35)
    inv = cap.matrix_world.inverted()
    c_local = inv @ head_center
    for v in cap.data.vertices:
        v.co = c_local + (v.co - c_local) * 0.985
    for m in list(cap.modifiers):
        if m.type == "SUBSURF":
            cap.modifiers.remove(m)
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    cap.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.join()
    print("HAIR total verts after cap join:", len(obj.data.vertices))

    # Replace the card hair.
    old_name = hair.name
    bpy.data.objects.remove(hair, do_unlink=True)
    obj.name = old_name
    print("REPLACED hair cards with strand geometry:", obj.name, len(me.vertices), "verts")


    os.makedirs(os.path.dirname(os.path.abspath(out)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out), compress=True)
    print("REFINE_HAIR_DONE ->", os.path.abspath(out))


if __name__ == "__main__":
    main()
