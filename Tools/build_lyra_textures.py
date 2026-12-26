#!/usr/bin/env python3
"""Procedural 4K PBR skin texture generator for Lyra (PDF part 14).

Generates tileable 4096x4096 PBR maps with regional pigmentation, fine pore
micro-relief (height field -> normal), and roughness variation. Deterministic
(seed-fixed). Outputs lossless PNGs to Assets/Resources/Characters/Lyra/Textures/.

These are procedural authoring textures (original work), not scanned assets.
SSS/thickness masks and face-specific UV zones remain open gates.

Run: python3 Tools/build_lyra_textures.py
"""
from __future__ import annotations

import json
import math
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
PROFILE = ROOT / "art" / "character-photorealism" / "lyra" / "lyra-profile.json"
OUT = ROOT / "Assets" / "Resources" / "Characters" / "Lyra" / "Textures"
SIZE = 4096
SEED = 20261220

rng = np.random.default_rng(SEED)


def value_noise(size, freq, seed_rng):
    """Smooth tileable value noise via low-res random grid + bilinear upsample."""
    grid = seed_rng.random((freq, freq)).astype(np.float32)
    # Tileable: wrap edges
    grid = np.pad(grid, ((0, 1), (0, 1)), mode="wrap")
    img = Image.fromarray((grid * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)
    return np.asarray(img, dtype=np.float32) / 255.0


def fbm(size, base_freq, octaves, seed_rng):
    total = np.zeros((size, size), dtype=np.float32)
    amp = 1.0
    freq = base_freq
    for _ in range(octaves):
        total += amp * value_noise(size, freq, seed_rng)
        amp *= 0.5
        freq *= 2
    total -= total.min()
    total /= max(total.max(), 1e-6)
    return total


def main():
    profile = json.loads(PROFILE.read_text(encoding="utf-8"))
    skin = profile["appearance"]["skin_rgb"]
    OUT.mkdir(parents=True, exist_ok=True)

    # --- Albedo: base skin tone + regional pigment mottling + subtle redness ---
    macro = fbm(SIZE, 8, 4, rng)          # large pigment zones
    meso = fbm(SIZE, 64, 3, rng)          # medium variation
    base = np.array(skin, dtype=np.float32)
    albedo = np.zeros((SIZE, SIZE, 3), dtype=np.float32)
    for c in range(3):
        channel = base[c] * (0.85 + 0.30 * macro) + 0.05 * (meso - 0.5)
        albedo[..., c] = np.clip(channel, 0.0, 1.0)
    # Subtle redness variation (nose/cheek hint via low-freq red channel boost)
    redness = fbm(SIZE, 16, 2, rng)
    albedo[..., 0] = np.clip(albedo[..., 0] + 0.06 * (redness - 0.5), 0, 1)

    # --- Height field: fine pores + micro wrinkles ---
    pores = fbm(SIZE, 512, 2, rng)        # fine pore grid-ish
    wrinkles = fbm(SIZE, 128, 3, rng)
    height = 0.6 * pores + 0.4 * wrinkles

    # --- Normal map from height (tangent space) ---
    gy, gx = np.gradient(height)
    strength = 2.0
    nx = -gx * strength
    ny = -gy * strength
    nz = np.ones_like(height)
    length = np.sqrt(nx * nx + ny * ny + nz * nz)
    normal = np.stack([nx / length, ny / length, nz / length], axis=-1)
    normal = normal * 0.5 + 0.5  # encode to 0..1

    # --- Roughness: base + variation, slightly lower (smoother) in T-zone hint ---
    rough_base = 0.55
    rough_var = fbm(SIZE, 32, 3, rng)
    roughness = np.clip(rough_base + 0.15 * (rough_var - 0.5), 0.3, 0.8)

    def save(arr, name, is_color):
        a = (np.clip(arr, 0, 1) * 255).astype(np.uint8)
        img = Image.fromarray(a, mode="RGB" if arr.ndim == 3 else "L")
        img.save(OUT / name, optimize=False)
        print("WROTE", name, img.size)

    save(albedo, "lyra_skin_albedo_4k.png", True)
    save(normal, "lyra_skin_normal_4k.png", False)
    save(roughness, "lyra_skin_roughness_4k.png", False)
    # Constant metallic = 0 (skin)
    metallic = np.zeros((SIZE, SIZE), dtype=np.float32)
    save(metallic, "lyra_skin_metallic_4k.png", False)
    print("LYRA_TEXTURES_DONE", OUT)


if __name__ == "__main__":
    main()
