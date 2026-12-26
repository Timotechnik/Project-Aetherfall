#!/usr/bin/env python3
"""Generate original, deterministic PBR textures for the Aetherfall weapons.

No image, scan, model, or other third-party source asset is read by this script.
The output is mathematical noise, procedural grain, drawn scratches, and a
subtle procedural AO review channel only.
Pillow and NumPy are build-time tools; the generated assets are imported by Unity.
"""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import tempfile

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[1]
DEFAULT_OUTPUT = ROOT / "Assets/Resources/Weapons/Textures"
DEFAULT_SIZE = 4096
GENERATOR_VERSION = "aetherfall-weapon-pbr-5"


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def guid(relative: str) -> str:
    return hashlib.md5(relative.encode("utf-8")).hexdigest()


def noise(size: int, seed: int, cells: int = 128, rows: int | None = None, columns: int | None = None) -> np.ndarray:
    """Periodic, smooth value noise generated without external imagery.

    Interpolation wraps at both edges, so the resulting PBR channels do not
    introduce a hard tile seam at UV borders.  Row chunking keeps 4K generation
    memory bounded even for the finest microstructure octave.
    """
    rng = np.random.default_rng(seed)
    rows = rows or max(2, round(size / cells))
    columns = columns or max(2, round(size / cells))
    small = rng.random((rows, columns), dtype=np.float32)
    x = np.arange(size, dtype=np.float32) * (columns / size)
    y = np.arange(size, dtype=np.float32) * (rows / size)
    x0 = np.floor(x).astype(np.int32) % columns
    y0 = np.floor(y).astype(np.int32) % rows
    x1 = (x0 + 1) % columns
    y1 = (y0 + 1) % rows
    tx = x - np.floor(x)
    ty = y - np.floor(y)
    tx = tx * tx * (3.0 - 2.0 * tx)
    ty = ty * ty * (3.0 - 2.0 * ty)
    result = np.empty((size, size), dtype=np.float32)
    for start in range(0, size, 256):
        stop = min(size, start + 256)
        yy0 = y0[start:stop, None]
        yy1 = y1[start:stop, None]
        xx0 = x0[None, :]
        xx1 = x1[None, :]
        top = small[yy0, xx0] * (1.0 - tx[None, :]) + small[yy0, xx1] * tx[None, :]
        bottom = small[yy1, xx0] * (1.0 - tx[None, :]) + small[yy1, xx1] * tx[None, :]
        result[start:stop] = top * (1.0 - ty[start:stop, None]) + bottom * ty[start:stop, None]
    return result


def scratches(size: int, seed: int, count: int = 150) -> np.ndarray:
    """Layered fine scratches, edge wear and short impact marks.

    The mask is deliberately sparse and directional.  It modulates albedo,
    roughness and height rather than acting as a camouflage-like color mask.
    """
    rng = np.random.default_rng(seed)
    image = Image.new("L", (size, size), 0)
    draw = ImageDraw.Draw(image)
    for index in range(count):
        x = int(rng.integers(0, size))
        y = int(rng.integers(0, size))
        length = int(rng.integers(max(2, size // 240), max(3, size // 10)))
        angle = float(rng.normal(0.0, 0.22)) if index % 5 else float(rng.uniform(-np.pi, np.pi))
        x2 = int(x + np.cos(angle) * length)
        y2 = int(y + np.sin(angle) * length)
        value = int(rng.integers(18, 105))
        width = 1 if index % 4 else 2
        draw.line((x, y, x2, y2), fill=value, width=width)
        if index % 17 == 0:
            # A tiny branching impact mark breaks up perfectly straight lines.
            bx = int(x2 + rng.integers(-size // 100, size // 100))
            by = int(y2 + rng.integers(-size // 100, size // 100))
            draw.line((x2, y2, bx, by), fill=max(12, value // 2), width=1)
    return np.asarray(image, dtype=np.float32) / 255.0


def normal_from_height(height: np.ndarray, strength: float = 0.65) -> np.ndarray:
    dx = np.gradient(height, axis=1)
    dy = np.gradient(height, axis=0)
    nx = -dx * strength
    ny = dy * strength
    nz = np.ones_like(height)
    length = np.sqrt(nx * nx + ny * ny + nz * nz)
    rgb = np.stack((nx / length, ny / length, nz / length), axis=-1)
    return np.rint(np.clip(rgb * 0.5 + 0.5, 0, 1) * 255).astype(np.uint8)


def gray_rgb(values: np.ndarray) -> np.ndarray:
    values = np.rint(np.clip(values, 0, 1) * 255).astype(np.uint8)
    return np.repeat(values[:, :, None], 3, axis=2)


def save_jpg(path: Path, rgb: np.ndarray) -> None:
    Image.fromarray(rgb, "RGB").save(path, "JPEG", quality=96, subsampling=0, optimize=True)


def save_png(path: Path, rgb: np.ndarray) -> None:
    Image.fromarray(rgb, "RGB").save(path, "PNG", compress_level=6)


def material_maps(name: str, size: int, seed: int) -> dict[str, np.ndarray]:
    """Build layered, deterministic 4K material masters.

    Broad coating variation, fine tool marks, micro-pores and directional
    scratches are separate channels.  This avoids the previous coarse-noise
    appearance while keeping metallic a material property rather than a dirt
    mask.  No external image, scan or texture is read.
    """
    broad = noise(size, seed + 10, cells=48)
    detail = noise(size, seed + 20, cells=12)
    micro = noise(size, seed + 25, cells=3)
    brushed = noise(size, seed + 30, rows=max(2, size // 256), columns=max(2, size // 2))
    wear = np.clip(scratches(size, seed + 40, count=420 if name == "metal" else 220) * 1.25, 0, 1)
    pores = np.clip((micro - 0.70) * 3.5, 0, 1)

    if name == "metal":
        base = 0.27 + (detail - 0.5) * 0.020 + (broad - 0.5) * 0.012 + (brushed - 0.5) * 0.016 + (micro - 0.5) * 0.006
        grime = np.clip((broad - 0.58) * 2.4, 0, 1) * (1.0 - wear)
        albedo = np.stack((base * 0.92, base * 0.96, base * 1.04), axis=-1)
        albedo *= (1.0 - grime * 0.14)[:, :, None]
        albedo += wear[:, :, None] * np.array([0.035, 0.038, 0.042], dtype=np.float32)
        albedo -= pores[:, :, None] * 0.012
        height = (detail - 0.5) * 0.075 + (brushed - 0.5) * 0.055 + (micro - 0.5) * 0.025 - pores * 0.018 - wear * 0.025
        roughness = 0.34 + (detail - 0.5) * 0.055 + (brushed - 0.5) * 0.065 + grime * 0.07 - wear * 0.07 + pores * 0.035
        metallic = 0.96 + (brushed - 0.5) * 0.004
        roughness = np.clip(roughness, 0.18, 0.78)
    elif name == "wood":
        y = np.linspace(0, 1, size, endpoint=False, dtype=np.float32)[:, None]
        x = np.linspace(0, 1, size, endpoint=False, dtype=np.float32)[None, :]
        warp = (broad - 0.5) * 5.0 + np.sin(x * 8.0 * np.pi) * 1.2
        grain = 0.5 + 0.5 * np.sin((y * 96.0 + warp) * np.pi)
        fine = 0.5 + 0.5 * np.sin((y * 720.0 + detail * 2.5) * np.pi)
        base = 0.16 + grain * 0.10 + (detail - 0.5) * 0.018 + (micro - 0.5) * 0.006
        albedo = np.stack((base * 1.00, base * 0.66, base * 0.40), axis=-1)
        albedo *= (0.86 + fine * 0.14)[:, :, None]
        albedo += wear[:, :, None] * np.array([0.025, 0.018, 0.010], dtype=np.float32)
        albedo -= pores[:, :, None] * 0.008
        height = grain * 0.09 + fine * 0.035 + (detail - 0.5) * 0.030 + (micro - 0.5) * 0.015 - wear * 0.020
        roughness = 0.46 + (detail - 0.5) * 0.040 + (1.0 - grain) * 0.050 - wear * 0.040 + pores * 0.020
        metallic = np.zeros_like(detail)
        roughness = np.clip(roughness, 0.25, 0.85)
    elif name == "polymer":
        base = 0.085 + (detail - 0.5) * 0.010 + (broad - 0.5) * 0.006 + (micro - 0.5) * 0.004
        albedo = np.stack((base * 0.80, base * 0.90, base * 1.04), axis=-1)
        albedo += wear[:, :, None] * np.array([0.012, 0.014, 0.016], dtype=np.float32)
        albedo -= pores[:, :, None] * 0.006
        height = (detail - 0.5) * 0.055 + (micro - 0.5) * 0.035 + (brushed - 0.5) * 0.018 - pores * 0.008 - wear * 0.018
        roughness = 0.56 + (detail - 0.5) * 0.045 - wear * 0.055 + pores * 0.025
        metallic = np.full_like(detail, 0.005) + (brushed - 0.5) * 0.001
        roughness = np.clip(roughness, 0.30, 0.90)
    else:
        raise ValueError(f"Unknown material: {name}")

    normal_strength = {"metal": 0.28, "wood": 0.38, "polymer": 0.22}[name]
    albedo = np.rint(np.clip(albedo, 0, 1) * 255).astype(np.uint8)
    metallic = np.clip(metallic, 0.0, 1.0)
    # This remains a review channel only; it is not represented as baked mesh
    # AO and is not multiplied into Blender base color.
    ao = np.clip(0.86 + (broad - 0.5) * 0.12 + (detail - 0.5) * 0.04 - wear * 0.10 - pores * 0.035, 0.55, 1.0)
    # Unity Standard metallic/roughness packing: R=metallic, G=roughness
    # (review), A=1-roughness (smoothness).
    packed = np.zeros((size, size, 4), dtype=np.uint8)
    packed[:, :, 0] = np.rint(metallic * 255).astype(np.uint8)
    packed[:, :, 1] = np.rint(roughness * 255).astype(np.uint8)
    packed[:, :, 2] = 0
    packed[:, :, 3] = np.rint((1.0 - roughness) * 255).astype(np.uint8)
    return {
        "albedo": albedo,
        "normal": normal_from_height(height, normal_strength),
        "roughness": gray_rgb(roughness),
        "metallic": gray_rgb(metallic),
        "ao": gray_rgb(ao),
        "metallicgloss": packed,
    }


def particle_sprite(size: int = 256, flash: bool = False) -> np.ndarray:
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    cx = cy = (size - 1) * 0.5
    dx = (x - cx) / cx
    dy = (y - cy) / cy
    radius = np.sqrt(dx * dx + dy * dy)
    if flash:
        angle = np.arctan2(dy, dx)
        rays = 0.58 + 0.42 * np.abs(np.cos(angle * 5.0))
        alpha = np.clip((rays - radius) * 2.8, 0, 1) * np.clip(1.25 - radius, 0, 1)
        rgb = np.stack((np.ones_like(alpha), 0.55 + 0.35 * alpha, 0.12 + 0.25 * alpha), axis=-1)
    else:
        alpha = np.clip(1.0 - radius, 0, 1) ** 1.7
        rgb = np.ones((size, size, 3), dtype=np.float32)
    rgba = np.dstack((rgb, alpha))
    return np.rint(np.clip(rgba, 0, 1) * 255).astype(np.uint8)


def meta_text(relative: str, *, normal: bool = False, srgb: bool = False, particle: bool = False) -> str:
    texture_type = 1 if normal else 0
    normal_block = ""
    if normal:
        normal_block = """  normalmap:\n    convertToNormalMap: 0\n    externalNormalMap: 0\n    heightmapScale: 0.01\n    normalMapFilter: 0\n"""
    alpha = "1" if particle else "0"
    transparency = "1" if particle else "0"
    return f"""fileFormatVersion: 2
guid: {guid(relative)}
TextureImporter:
  serializedVersion: 12
  mipmaps:
    enableMipMap: 1
    sRGBTexture: {1 if srgb else 0}
  isReadable: 0
  alphaSource: 1
  alphaIsTransparency: {transparency}
  textureType: {texture_type}
  textureShape: 1
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 8
    wrapU: 0
    wrapV: 0
    wrapW: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 4096
    textureFormat: -1
    textureCompression: 0
    overridden: 0
{normal_block}"""


def folder_meta(relative: str) -> str:
    return f"""fileFormatVersion: 2
guid: {guid(relative)}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def generate(output: Path, size: int) -> dict:
    output.mkdir(parents=True, exist_ok=True)
    files: dict[str, dict] = {}

    def record(path: Path, *, normal: bool = False, srgb: bool = False, particle: bool = False) -> None:
        # Use the Unity resource path even when verify() generates in /tmp.
        # This keeps GUIDs and manifest paths identical across output locations.
        relative = f"Assets/Resources/Weapons/Textures/{path.name}"
        meta = path.with_name(path.name + ".meta")
        meta.write_text(meta_text(relative, normal=normal, srgb=srgb, particle=particle), encoding="utf-8")
        files[path.name] = {
            "path": relative,
            "sha256": sha256(path),
            "bytes": path.stat().st_size,
            "width": size if path.suffix.lower() != ".png" or path.name.startswith(("metal", "wood", "polymer")) else 256,
            "height": size if path.suffix.lower() != ".png" or path.name.startswith(("metal", "wood", "polymer")) else 256,
        }

    for index, name in enumerate(("metal", "wood", "polymer")):
        maps = material_maps(name, size, 7300 + index * 101)
        save_jpg(output / f"{name}_albedo.jpg", maps["albedo"])
        record(output / f"{name}_albedo.jpg", srgb=True)
        save_png(output / f"{name}_normal.png", maps["normal"])
        record(output / f"{name}_normal.png", normal=True)
        save_png(output / f"{name}_roughness.png", maps["roughness"])
        record(output / f"{name}_roughness.png")
        save_png(output / f"{name}_metallic.png", maps["metallic"])
        record(output / f"{name}_metallic.png")
        save_png(output / f"{name}_ao.png", maps["ao"])
        record(output / f"{name}_ao.png")
        packed_path = output / f"{name}_metallicgloss.png"
        Image.fromarray(maps["metallicgloss"], "RGBA").save(packed_path, "PNG", compress_level=6)
        record(packed_path)

    for name, flash in (("particle_soft", False), ("particle_flash", True)):
        path = output / f"{name}.png"
        Image.fromarray(particle_sprite(flash=flash), "RGBA").save(path, "PNG", compress_level=6)
        record(path, srgb=True, particle=True)

    manifest = {
        "generator": GENERATOR_VERSION,
        "generator_source": "Tools/generate_weapon_textures.py",
        "size": size,
        "deterministic": True,
        "third_party_source_assets": [],
        "provenance": "Original periodic mathematical noise, procedural grain, layered drawn wear marks, and procedural AO review channel; no external images or scans. Data maps are lossless PNG.",
        "packing": "Unity Standard metallic/roughness: R=metallic, G=roughness (review), A=1-roughness (smoothness); roughness, metallic and AO are lossless PNG.",
        "files": files,
    }
    manifest_path = output / "manifest.json"
    manifest_path.write_text(json.dumps(manifest, indent=2, sort_keys=True) + "\n", encoding="utf-8")
    return manifest


def verify(output: Path, size: int) -> None:
    with tempfile.TemporaryDirectory(prefix="aetherfall-weapon-textures-") as temporary:
        expected_dir = Path(temporary)
        expected = generate(expected_dir, size)
        expected_files = {p.name: p for p in expected_dir.iterdir() if p.is_file() and p.suffix != ".meta"}
        actual_files = {p.name: p for p in output.iterdir() if p.is_file() and p.suffix != ".meta"}
        if set(expected_files) != set(actual_files):
            raise SystemExit(f"Texture file set differs: expected {sorted(expected_files)}, actual {sorted(actual_files)}")
        for name, expected_path in expected_files.items():
            actual_path = actual_files[name]
            if sha256(expected_path) != sha256(actual_path):
                raise SystemExit(f"Deterministic texture mismatch: {name}")
        for name, entry in expected["files"].items():
            actual_meta = actual_files[name].with_name(actual_files[name].name + ".meta")
            expected_meta = expected_files[name].with_name(expected_files[name].name + ".meta")
            if not actual_meta.is_file() or sha256(actual_meta) != sha256(expected_meta):
                raise SystemExit(f"Texture importer metadata mismatch: {name}.meta")
    print(f"Verified deterministic original weapon textures: {len(expected['files'])} files at {size}x{size} (particles 256x256).")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--size", type=int, default=DEFAULT_SIZE)
    parser.add_argument("--verify", action="store_true")
    args = parser.parse_args()
    if args.size < 256 or args.size > 4096 or args.size & (args.size - 1):
        raise SystemExit("Size must be a power of two between 256 and 4096")
    if args.verify:
        verify(args.output, args.size)
    else:
        manifest = generate(args.output, args.size)
        print(f"Generated {len(manifest['files'])} original weapon texture files in {args.output}")


if __name__ == "__main__":
    main()
