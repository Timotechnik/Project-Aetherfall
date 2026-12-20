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
    packed = np.zeros((h, w, 4), dtype=np.float32)
    packed[..., 3] = 1.0 - rough_new
    _save_rgba(packed, os.path.join(MAPS, "lyra_skin_metallic_smoothness_pores_4k.png"))
    _save_rgb(np.repeat(rough_new[..., None], 3, axis=2), os.path.join(MAPS, "lyra_skin_roughness_pores_4k.png"))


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
    _save_rgba(np.dstack([out, rgba[..., 3]]), os.path.join(MAPS, "lyra_eyes_diffuse_green.png"))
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
    hair()
    eyes()
    clothing()
    print("ENHANCE_MATERIALS_DONE")
