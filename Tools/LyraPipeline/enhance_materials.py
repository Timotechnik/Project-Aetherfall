"""Stage: enhance_materials.py - add real micro-surface detail to Lyra maps.

The baked skin normal map from MPFB is essentially flat (std ~0.002), so the
skin has no pores at all, and the hair/eye textures are used untouched. This
stage derives higher-quality runtime textures from the versioned source maps:

- skin tangent-space normal + multi-octave pores / fine wrinkles
- skin roughness modulated by the same pore field, repacked for Unity
  Standard (_MetallicGlossMap, A = smoothness)
- hair alpha broken up into individual strand gaps following the painted
  strands, so the cards no longer read as solid slabs
- iris recolored to the Lyra design green while keeping the fiber structure
- clothing normal with a fine woven-fabric micro pattern

All outputs are new files; the original MPFB/baked sources stay untouched.
Deterministic (fixed seed), no render resolution is changed.

Run: python3 Tools/LyraPipeline/enhance_materials.py
"""
import os

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
MAPS = os.path.join(ROOT, "Assets/Resources/Characters/Lyra/Maps")
BAKED = os.path.join(ROOT, "Artifacts/Lyra/maps")
SEED = 20261220
rng = np.random.default_rng(SEED)


def _load(path, mode="RGB"):
    return np.asarray(Image.open(path).convert(mode), dtype=np.float32) / 255.0


def _save_rgb(arr, path):
    arr = np.clip(arr, 0.0, 1.0)
    Image.fromarray((arr * 255.0 + 0.5).astype(np.uint8), "RGB").save(path)
    print("WROTE", os.path.relpath(path, ROOT))


def _save_rgba(arr, path):
    arr = np.clip(arr, 0.0, 1.0)
    Image.fromarray((arr * 255.0 + 0.5).astype(np.uint8), "RGBA").save(path)
    print("WROTE", os.path.relpath(path, ROOT))


def _box_blur_1d(a, r, axis):
    a = np.moveaxis(a, axis, -1)
    padded = np.pad(a, ((0, 0), (r, r)), mode="edge")
    c = np.cumsum(padded, axis=-1, dtype=np.float64)
    c = np.concatenate([np.zeros((c.shape[0], 1)), c], axis=-1)
    out = (c[..., 2 * r + 1:] - c[..., :-(2 * r + 1)]) / (2 * r + 1)
    return np.moveaxis(out.astype(np.float32), -1, axis)


def _blur(a, radius):
    """Separable box blur x4 ~ Gaussian (no scipy dependency)."""
    r = max(1, int(round(radius)))
    for _ in range(2):
        a = _box_blur_1d(a, r, 1)
        a = _box_blur_1d(a, r, 0)
    return a


def _value_noise(h, w, cell):
    small = rng.random((max(2, h // cell + 2), max(2, w // cell + 2))).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    return np.asarray(img, dtype=np.float32) / 255.0


def _fbm(h, w, start_cell, octaves):
    total = np.zeros((h, w), dtype=np.float32)
    amp, norm, cell = 1.0, 0.0, start_cell
    for _ in range(octaves):
        total += _value_noise(h, w, cell) * amp
        norm += amp
        amp *= 0.55
        cell = max(2, cell // 2)
    return total / norm


def _pore_height(h, w):
    """Small round pits + fine wrinkle network, zero mean."""
    field = np.zeros((h, w), dtype=np.float32)
    for scale, density in ((2, 0.010), (1, 0.020)):
        dots = (rng.random((h // scale, w // scale)) < density).astype(np.float32)
        img = Image.fromarray((dots * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR)
        pit = _blur(np.asarray(img, dtype=np.float32) / 255.0, scale * 1.4)
        field -= pit * 3.0
    field += (_fbm(h, w, 64, 5) - 0.5) * 0.5
    field += (_fbm(h, w, 8, 3) - 0.5) * 0.25
    field -= field.mean()
    field /= max(1e-6, field.std())
    return field


def _apply_normal_detail(normal, height, strength):
    n = normal * 2.0 - 1.0
    gy, gx = np.gradient(height)
    n[..., 0] -= gx * strength
    n[..., 1] -= gy * strength
    n[..., 2] = 1.0
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def skin():
    src_normal = os.path.join(BAKED, "lyra_skin_normal_4k.png")
    src_rough = os.path.join(BAKED, "lyra_skin_roughness_4k.png")
    normal = _load(src_normal)
    rough = _load(src_rough)[..., 0]
    h, w = rough.shape
    height = _pore_height(h, w)

    out_normal = _apply_normal_detail(normal, height, 0.080)
    _save_rgb(out_normal, os.path.join(MAPS, "lyra_skin_normal_pores_4k.png"))
    print("SKIN normal detail std:", out_normal[..., :2].std(axis=(0, 1)))

    # Pores are slightly rougher, the raised micro-relief a bit glossier.
    rough_new = np.clip(rough + height * 0.05 + 0.04, 0.08, 0.92)
    # Lips (and other red soft tissue) read wetter than the surrounding skin.
    diff_path = os.path.join(MAPS, "lyra_skin_diffuse_4k.png")
    if os.path.exists(diff_path):
        diff = _load(diff_path)
        lip = ((diff[..., 0] > diff[..., 1] * 1.16)
               & (diff[..., 0] > diff[..., 2] * 1.10)
               & (diff.mean(axis=2) > 0.06)
               & (diff.mean(axis=2) < 0.72))
        rough_new[lip] = np.minimum(rough_new[lip], 0.34)
    packed = np.zeros((h, w, 4), dtype=np.float32)
    packed[..., 3] = 1.0 - rough_new
    _save_rgba(packed, os.path.join(MAPS, "lyra_skin_metallic_smoothness_pores_4k.png"))
    _save_rgb(np.repeat(rough_new[..., None], 3, axis=2), os.path.join(MAPS, "lyra_skin_roughness_pores_4k.png"))


def skin_pigment():
    """Add believable pigment variation to the 4K skin albedo: low-frequency
    warm/cool mottling, fine vascular variation and sparse freckles. Identity
    is untouched - only colour variation is layered on the existing map."""
    src = os.path.join(MAPS, "lyra_skin_diffuse_4k.png")
    if not os.path.exists(src):
        src = os.path.join(MAPS, "lyra_skin_diffuse_mpfb.png")
    rgb = _load(src)
    h, w = rgb.shape[:2]
    mott = _fbm(h, w, 210, 4) - 0.5
    warm = _fbm(h, w, 80, 3) - 0.5
    vascular = _fbm(h, w, 18, 3) - 0.5
    lum = rgb.mean(axis=2)
    out = rgb.copy()
    out[..., 0] *= 1.0 + mott * 0.06 + warm * 0.035 + vascular * 0.010
    out[..., 1] *= 1.0 + mott * 0.035 - warm * 0.010
    out[..., 2] *= 1.0 - mott * 0.035 - warm * 0.020
    # Freckles / pigment spots, strongest on mid-tone skin.
    freck = ((_value_noise(h, w, 2) > 0.935).astype(np.float32))
    freck = _blur(freck, 1.0)
    mask = np.clip((lum - 0.12) * 2.5, 0.0, 1.0) * np.clip((0.88 - lum) * 3.0, 0.0, 1.0)
    out[..., 0] += freck * mask * 0.035
    out[..., 1] += freck * mask * 0.012
    out[..., 2] += freck * mask * 0.006
    # Slightly deepen the natural red of lips / soft tissue.
    lip = ((rgb[..., 0] > rgb[..., 1] * 1.16)
           & (rgb[..., 0] > rgb[..., 2] * 1.10)
           & (lum > 0.06) & (lum < 0.72))
    out[..., 0] = np.where(lip, out[..., 0] * 1.04, out[..., 0])
    out[..., 1] = np.where(lip, out[..., 1] * 0.97, out[..., 1])
    out[..., 2] = np.where(lip, out[..., 2] * 0.98, out[..., 2])
    _save_rgb(out, os.path.join(MAPS, "lyra_skin_diffuse_pigmented_4k.png"))


def eye_fibers():
    """Re-derive the green iris with radial fibre structure, a limbal ring and
    a dark pupil so the eye is not a flat green disc."""
    path = os.path.join(MAPS, "lyra_eyes_diffuse_green.png")
    rgba = _load(path, "RGBA")
    rgb = rgba[..., :3]
    h, w = rgb.shape[:2]
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    iris = (sat > 0.30) & (mx > 0.08) & (g > r) & (g > b)
    if iris.sum() < 50:
        return
    ys, xs = np.nonzero(iris)
    cy, cx = ys.mean(), xs.mean()
    dy = (ys - cy)[:, None]
    dx = (xs - cx)[:, None]
    rad = np.sqrt(dx * dx + dy * dy)[:, 0]
    ang = np.arctan2(dy, dx)[:, 0]
    rmax = np.percentile(rad, 98)
    fib = np.sin(ang * 70.0 + rad * 0.08) * 0.5 + 0.5
    fib2 = np.sin(ang * 23.0 + 1.7) * 0.5 + 0.5
    shade = (0.85 + 0.22 * fib + 0.08 * fib2)
    out = rgb.copy()
    for ch in range(3):
        out[ys, xs, ch] = out[ys, xs, ch] * shade
    ring = rad > rmax * 0.82
    out[ys[ring], xs[ring]] *= 0.80
    pupil = rad < rmax * 0.28
    out[ys[pupil], xs[pupil]] *= 0.22
    _save_rgba(np.dstack([np.clip(out, 0, 1), rgba[..., 3]]), path)
    print("EYE fibers:", len(ys), "rmax", float(rmax))


def hair():
    path = os.path.join(MAPS, "lyra_hair_diffuse_mpfb.png")
    rgba = _load(path, "RGBA")
    rgb, alpha = rgba[..., :3], rgba[..., 3]
    lum = rgb.mean(axis=2)
    h, w = lum.shape

    # Strand-aligned band-pass height -> tangent normal so the specular
    # highlight breaks into individual hairs instead of one smooth slab.
    height = _blur(lum, 1.2) - _blur(lum, 6.0)
    height = height / max(1e-6, height.std())
    n = np.zeros((h, w, 3), dtype=np.float32)
    gy, gx = np.gradient(height)
    n[..., 0] = -gx * 0.55
    n[..., 1] = -gy * 0.55
    n[..., 2] = 1.0
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    _save_rgb(n * 0.5 + 0.5, os.path.join(MAPS, "lyra_hair_normal_strands.png"))

    # Alpha: follow the painted strands and crack the card silhouettes with
    # fine per-column breakup so edges read as separate hairs.
    detail = lum - _blur(lum, 5.0)
    strands = np.clip(0.5 + detail * 9.0, 0.0, 1.0)
    fine = _value_noise(h, w, 2)
    strands = np.clip(strands * (0.45 + 0.55 * fine), 0.0, 1.0)
    edge = np.clip(alpha * (1.0 - alpha) * 4.0, 0.0, 1.0)
    alpha_new = alpha * (0.62 + 0.38 * strands) - edge * 0.28 * (1.0 - fine)
    alpha_new = np.clip(alpha_new, 0.0, 1.0)
    out = np.dstack([rgb, alpha_new])
    _save_rgba(out, os.path.join(MAPS, "lyra_hair_diffuse_strands.png"))
    print("HAIR alpha mean/max:", float(alpha_new.mean()), float(alpha_new.max()))


def eyes():
    path = os.path.join(MAPS, "lyra_eyes_diffuse_mpfb.png")
    rgba = _load(path, "RGBA")
    rgb = rgba[..., :3]
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    iris = (sat > 0.35) & (mx > 0.10) & (r > g) & (g > b)
    # Rotate the warm iris hue toward the design green while keeping value
    # and fiber contrast.
    v = mx
    green = np.zeros_like(rgb)
    green[..., 0] = v * 0.30
    green[..., 1] = v * 0.75
    green[..., 2] = v * 0.38
    out = rgb.copy()
    m = iris[..., None]
    out = np.where(m, green, out)
    # Clean the sclera: gently desaturate the red veins.
    sclera = (~iris) & (mx > 0.5)
    sclera_col = np.repeat(mx[..., None], 3, axis=2) * np.array([0.97, 0.98, 0.99], dtype=np.float32)
    sl = sclera[..., None]
    out = np.where(sl, out * 0.55 + sclera_col * 0.45, out)

    # Rebuild the iris cleanly: the source atlas has strong angular banding,
    # so keep its geometry (centre/radius) but paint a smooth radial iris with
    # subtle striations, a limbal ring and a dark pupil.
    ys, xs = np.nonzero(iris)
    if len(ys) > 50:
        cy, cx = ys.mean(), xs.mean()
        dy = ys - cy
        dx = xs - cx
        rad = np.sqrt(dx * dx + dy * dy)
        ang = np.arctan2(dy, dx)
        rmax = np.percentile(rad, 98)
        t = np.clip(rad / max(rmax, 1e-3), 0.0, 1.0)[:, None]
        c_inner = np.array([0.30, 0.47, 0.32], dtype=np.float32)
        c_mid = np.array([0.17, 0.40, 0.24], dtype=np.float32)
        c_outer = np.array([0.05, 0.13, 0.08], dtype=np.float32)
        col = np.where(t < 0.45, c_inner + (c_mid - c_inner) * (t / 0.45),
                       c_mid + (c_outer - c_mid) * ((t - 0.45) / 0.55))
        stri = (np.sin(ang * 57.0 + rad * 0.09) * 0.5 + 0.5) * 0.06
        col *= (0.94 + stri)[:, None]
        col[t[:, 0] < 0.26] *= 0.08
        out[ys, xs] = col
        print("EYE iris rebuilt:", len(ys), "rmax", float(rmax))
    _save_rgba(np.dstack([np.clip(out, 0, 1), rgba[..., 3]]), os.path.join(MAPS, "lyra_eyes_diffuse_green.png"))
    print("EYES iris pixels:", int(iris.sum()))


def clothing():
    src = os.path.join(MAPS, "lyra_clothing_normal_mpfb.png")
    normal = _load(src)
    h, w = normal.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    weave = (np.sin(xx * np.pi / 2.0) * np.sin(yy * np.pi / 2.0)).astype(np.float32)
    weave += (_fbm(h, w, 6, 3) - 0.5) * 1.5
    out = _apply_normal_detail(normal, weave * 0.05, 0.02)
    _save_rgb(out, os.path.join(MAPS, "lyra_clothing_normal_weave.png"))


if __name__ == "__main__":
    skin()
    skin_pigment()
    hair()
    eyes()
    clothing()
    print("ENHANCE_MATERIALS_DONE")
