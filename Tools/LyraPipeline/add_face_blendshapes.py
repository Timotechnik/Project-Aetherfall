"""Stage: add_face_blendshapes.py — add smooth, localized anatomical facial
and muscle blendshapes to the MPFB basemesh using exact measured landmarks.

Fixes the previous whole-body displacement offsets and no-op blinks:
- Every morph uses smooth Gaussian falloff strictly scoped to its anatomical
  region (mouth/jaw, upper/lower eyelids, cheeks, brows, forehead, glabella,
  biceps, quads). The rest of the body remains 100.0% stationary.
- Blender MPFB2 coordinates: +X = character Left, -X = character Right,
  -Y = Forward (face front), +Z = Up.

Opens base_renamed.blend, adds/replaces the 15 Lyra contract shape keys on
the Lyra basemesh (preserving all MPFB macro targets), saves base_face.blend.

Run: blender -b Artifacts/Lyra/base_renamed.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/add_face_blendshapes.py -- --output Artifacts/Lyra/base_face.blend
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector
from _common import parse_args


def _gauss(d, r):
    if d >= r * 2.5:
        return 0.0
    t = d / r
    return math.exp(-t * t * 1.8)


def _gauss_aniso(dx, dy, dz, rx, ry, rz):
    q = (dx / rx) ** 2 + (dy / ry) ** 2 + (dz / rz) ** 2
    if q >= 6.5:
        return 0.0
    return math.exp(-q * 1.4)


def _build_shape_fns(rig, eyes, teeth):
    # Derive landmarks directly from character geometry so it stays accurate
    # across presets and rebuilds.
    ex_min = min(v.co.x for v in eyes.data.vertices)
    ex_max = max(v.co.x for v in eyes.data.vertices)
    ey_min = min(v.co.y for v in eyes.data.vertices)
    ez_mid = 0.5 * (min(v.co.z for v in eyes.data.vertices) + max(v.co.z for v in eyes.data.vertices))
    eye_l = Vector((ex_max * 0.72, ey_min, ez_mid))   # character Left (+X)
    eye_r = Vector((ex_min * 0.72, ey_min, ez_mid))   # character Right (-X)

    ty_min = min(v.co.y for v in teeth.data.vertices)
    tz_min = min(v.co.z for v in teeth.data.vertices)
    tz_max = max(v.co.z for v in teeth.data.vertices)
    mouth_c = Vector((0.0, ty_min, 0.5 * (tz_min + tz_max)))
    chin_c = Vector((0.0, ty_min + 0.015, tz_min - 0.032))

    # Limb centers from armature bones.
    ua_l = rig.data.bones["UpperArm.Left"]
    ua_r = rig.data.bones["UpperArm.Right"]
    th_l = rig.data.bones["Thigh.Left"]
    th_r = rig.data.bones["Thigh.Right"]
    bicep_l = ua_l.head_local.lerp(ua_l.tail_local, 0.45)
    bicep_r = ua_r.head_local.lerp(ua_r.tail_local, 0.45)
    quad_l = th_l.head_local.lerp(th_l.tail_local, 0.45)
    quad_r = th_r.head_local.lerp(th_r.tail_local, 0.45)

    def front_mask(co):
        return 1.0 if co.y < -0.09 else 0.0

    def viseme_aa(co):
        # Drop jaw/lower lip cleanly around mouth & chin.
        w_lip = _gauss_aniso(co.x, co.y - mouth_c.y, co.z - (mouth_c.z - 0.016), 0.045, 0.045, 0.032)
        w_chin = _gauss_aniso(co.x, co.y - chin_c.y, co.z - chin_c.z, 0.055, 0.055, 0.048)
        w = max(w_lip, w_chin) * front_mask(co)
        return Vector((co.x, co.y + 0.004 * w, co.z - 0.022 * w))

    def viseme_ee(co):
        # Pull mouth corners outward & slightly widen lips.
        if co.y > -0.10 or abs(co.z - mouth_c.z) > 0.055:
            return co.copy()
        w = _gauss_aniso(co.x, co.y - mouth_c.y, co.z - mouth_c.z, 0.055, 0.040, 0.026)
        sx = 1.0 if co.x >= 0 else -1.0
        corner = min(1.0, abs(co.x) / 0.025)
        return Vector((co.x + sx * 0.010 * w * corner, co.y + 0.002 * w, co.z + 0.003 * w * corner))

    def viseme_ou(co):
        # Purse & round lips forward.
        w = _gauss_aniso(co.x, co.y - mouth_c.y, co.z - mouth_c.z, 0.044, 0.040, 0.030) * front_mask(co)
        return Vector((co.x * (1.0 - 0.24 * w), co.y - 0.012 * w, co.z + (mouth_c.z - co.z) * 0.10 * w))

    def viseme_fv(co):
        # Tuck lower lip gently up & inward toward upper teeth.
        w = _gauss_aniso(co.x, co.y - mouth_c.y, co.z - (mouth_c.z - 0.010), 0.038, 0.035, 0.018) * front_mask(co)
        return Vector((co.x, co.y + 0.006 * w, co.z + 0.009 * w))

    def viseme_mbp(co):
        # Seal lips softly together.
        w_u = _gauss_aniso(co.x, co.y - mouth_c.y, co.z - (mouth_c.z + 0.009), 0.038, 0.035, 0.014)
        w_l = _gauss_aniso(co.x, co.y - mouth_c.y, co.z - (mouth_c.z - 0.010), 0.038, 0.035, 0.014)
        m = front_mask(co)
        return Vector((co.x, co.y + 0.002 * max(w_u, w_l) * m, co.z + (-0.007 * w_u + 0.007 * w_l) * m))

    def make_blink(eye_c):
        def _fn(co):
            if co.y > eye_c.y + 0.035:
                return co.copy()
            dx = co.x - eye_c.x
            dy = co.y - eye_c.y
            dz = co.z - eye_c.z
            if dz >= -0.002:
                # Upper eyelid drops down over eyeball.
                w = _gauss_aniso(dx, dy, dz - 0.012, 0.024, 0.026, 0.016)
                return Vector((co.x, co.y - 0.002 * w, co.z - 0.014 * w))
            else:
                # Lower eyelid lifts slightly.
                w = _gauss_aniso(dx, dy, dz + 0.010, 0.022, 0.024, 0.012)
                return Vector((co.x, co.y, co.z + 0.005 * w))
        return _fn

    def smile_cheek(co):
        if co.y > -0.10:
            return co.copy()
        w_cl = _gauss_aniso(co.x - 0.038, co.y - (mouth_c.y + 0.012), co.z - (mouth_c.z + 0.018), 0.034, 0.038, 0.032)
        w_cr = _gauss_aniso(co.x + 0.038, co.y - (mouth_c.y + 0.012), co.z - (mouth_c.z + 0.018), 0.034, 0.038, 0.032)
        w = max(w_cl, w_cr)
        sx = 1.0 if co.x >= 0 else -1.0
        return Vector((co.x + sx * 0.006 * w, co.y - 0.003 * w, co.z + 0.009 * w))

    def brow_raise(co):
        if co.y > -0.11:
            return co.copy()
        wl = _gauss_aniso(co.x - eye_l.x, co.y - (eye_l.y - 0.004), co.z - (eye_l.z + 0.032), 0.036, 0.035, 0.022)
        wr = _gauss_aniso(co.x - eye_r.x, co.y - (eye_r.y - 0.004), co.z - (eye_r.z + 0.032), 0.036, 0.035, 0.022)
        w = max(wl, wr)
        return Vector((co.x, co.y, co.z + 0.012 * w))

    def wrinkle_forehead(co):
        if co.y > -0.12:
            return co.copy()
        w = _gauss_aniso(co.x, co.y - (eye_l.y + 0.005), co.z - (eye_l.z + 0.064), 0.058, 0.040, 0.024)
        ripple = math.sin((co.z - (eye_l.z + 0.050)) * 380.0) * 0.0018
        return Vector((co.x, co.y + ripple * w, co.z + 0.002 * w))

    def wrinkle_glabella(co):
        if co.y > -0.12:
            return co.copy()
        w = _gauss_aniso(co.x, co.y - (eye_l.y - 0.005), co.z - (eye_l.z + 0.028), 0.024, 0.028, 0.018)
        return Vector((co.x * (1.0 - 0.14 * w), co.y + 0.002 * w, co.z - 0.004 * w))

    def make_bicep(center, outward_sign):
        def _fn(co):
            w = _gauss( (co - center).length, 0.075 )
            return Vector((co.x + outward_sign * 0.004 * w, co.y - 0.006 * w, co.z + 0.008 * w))
        return _fn

    def make_quad(center):
        def _fn(co):
            if co.y > center.y + 0.02:
                return co.copy()
            w = _gauss_aniso(co.x - center.x, co.y - (center.y - 0.06), co.z - center.z, 0.065, 0.075, 0.115)
            return Vector((co.x, co.y - 0.010 * w, co.z))
        return _fn

    return {
        "Viseme_AA_JawOpen": viseme_aa,
        "Viseme_EE_Wide": viseme_ee,
        "Viseme_OU_Round": viseme_ou,
        "Viseme_FV_TeethLip": viseme_fv,
        "Viseme_MBP_Closed": viseme_mbp,
        "Blink_Left": make_blink(eye_l),
        "Blink_Right": make_blink(eye_r),
        "Smile_Cheek": smile_cheek,
        "Brow_Raise": brow_raise,
        "Wrinkle_Forehead": wrinkle_forehead,
        "Wrinkle_Glabella": wrinkle_glabella,
        "Muscle_Bicep_L": make_bicep(bicep_l, 1.0),
        "Muscle_Bicep_R": make_bicep(bicep_r, -1.0),
        "Muscle_Quad_L": make_quad(quad_l),
        "Muscle_Quad_R": make_quad(quad_r),
    }


def main():
    args = parse_args()
    out = args.output if args.output.endswith(".blend") else "Artifacts/Lyra/base_face.blend"

    body = bpy.data.objects.get("Lyra")
    rig = next((o for o in bpy.data.objects if o.type == "ARMATURE"), None)
    eyes = bpy.data.objects.get("Lyra.low-poly")
    teeth = bpy.data.objects.get("Lyra.teeth_base")
    if not all((body, rig, eyes, teeth)):
        raise RuntimeError("Missing required objects (Lyra, armature, eyes, teeth)")

    shapes = _build_shape_fns(rig, eyes, teeth)

    # Replace contract shape keys cleanly while preserving MPFB macro targets.
    if body.data.shape_keys:
        for kb in list(body.data.shape_keys.key_blocks):
            if kb.name in shapes:
                body.shape_key_remove(kb)
    if not body.data.shape_keys:
        body.shape_key_add(name="Basis", from_mix=False)

    # Compute morphed resting coordinates (Basis + active MPFB macro shape keys)
    # directly so indices match all 19,158 basemesh vertices regardless of MASK modifiers.
    basis = body.data.shape_keys.key_blocks["Basis"]
    n_verts = len(basis.data)
    eval_cos = [basis.data[i].co.copy() for i in range(n_verts)]
    for kb in body.data.shape_keys.key_blocks:
        if kb == basis or abs(kb.value) < 1e-6:
            continue
        w = kb.value
        for i in range(n_verts):
            eval_cos[i] += (kb.data[i].co - basis.data[i].co) * w
    for name, fn in shapes.items():
        kb = body.shape_key_add(name=name, from_mix=False)
        moved = 0
        max_delta = 0.0
        for i in range(len(basis.data)):
            eval_co = eval_cos[i]
            delta = fn(eval_co) - eval_co
            d = delta.length
            if d > 1e-5:
                moved += 1
                if d > max_delta:
                    max_delta = d
            kb.data[i].co = basis.data[i].co + delta
        if moved == 0:
            raise RuntimeError(f"Blendshape {name} moved 0 vertices!")
        print(f"ADDED localized shapekey: {name} moved={moved} max_delta={max_delta*1000:.2f}mm")

    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(out), compress=True)
    print("ADD_FACE_BLENDSHAPES_DONE", os.path.abspath(out))


if __name__ == "__main__":
    main()
