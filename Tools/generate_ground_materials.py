"""Generate seamless, deterministic 4K PBR ground materials for Aetherfall."""
from __future__ import annotations

import argparse
import gc
import uuid
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter


ROOT = Path(__file__).resolve().parents[1]
DEFAULT_OUTPUT = ROOT / "Assets/Resources/GroundPBR"
MATERIALS = ("soil", "sand", "grass", "forest", "mud", "gravel", "rock")
GUID_NAMESPACE = uuid.UUID("76b70660-50c0-4d1f-8ff0-0d8c736c2785")


def periodic_noise(rng: np.random.Generator, shape: tuple[int, int], radius: float) -> np.ndarray:
    field = gaussian_filter(rng.standard_normal(shape, dtype=np.float32), radius, mode="wrap")
    field -= field.mean()
    field /= max(float(field.std()), 1e-6)
    return field


def scatter_ellipses(
    field: np.ndarray,
    rng: np.random.Generator,
    count: int,
    radius_x: tuple[int, int],
    radius_y: tuple[int, int],
    height: tuple[float, float],
    *,
    elongated: bool = False,
) -> None:
    size = field.shape[0]
    for _ in range(count):
        cx, cy = rng.integers(0, size, size=2)
        rx = int(rng.integers(*radius_x))
        ry = int(rng.integers(*radius_y))
        angle = rng.uniform(-np.pi, np.pi) if elongated else rng.uniform(-0.15, 0.15)
        extent = int(np.ceil(max(rx, ry) * 1.45))
        offsets = np.arange(-extent, extent + 1, dtype=np.float32)
        yy, xx = np.meshgrid(offsets, offsets, indexing="ij")
        cosine, sine = np.cos(angle), np.sin(angle)
        along = xx * cosine + yy * sine
        across = -xx * sine + yy * cosine
        distance = np.sqrt((along / rx) ** 2 + (across / ry) ** 2)
        shape = np.clip((1.0 - distance) * 5.0, 0.0, 1.0)
        value = rng.uniform(*height)
        ys = (cy + offsets.astype(np.int32)) % size
        xs = (cx + offsets.astype(np.int32)) % size
        index = np.ix_(ys, xs)
        field[index] = np.maximum(field[index], shape * value)


def grass_blades(rng: np.random.Generator, size: int) -> np.ndarray:
    blades = np.zeros((size, size), dtype=np.float32)
    offsets = np.arange(-26, 27, dtype=np.float32)
    yy, xx = np.meshgrid(offsets, offsets, indexing="ij")
    for _ in range(size * 4):
        cx, cy = rng.integers(0, size, size=2)
        length = rng.uniform(5.0, 25.0)
        width = rng.uniform(0.65, 1.8)
        angle = rng.uniform(-0.95, 0.95)
        along = xx * np.sin(angle) + yy * np.cos(angle)
        across = xx * np.cos(angle) - yy * np.sin(angle)
        center = along / length
        shape = np.clip(1.0 - np.abs(center), 0.0, 1.0)
        shape *= np.clip(1.0 - np.abs(across) / (width * shape + 0.3), 0.0, 1.0)
        if not np.any(shape):
            continue
        ys = (cy + offsets.astype(np.int32)) % size
        xs = (cx + offsets.astype(np.int32)) % size
        index = np.ix_(ys, xs)
        blades[index] = np.maximum(blades[index], shape * rng.uniform(0.45, 1.0))
    return blades


def make_material(name: str, size: int, seed: int, output_dir: Path) -> np.ndarray:
    rng = np.random.default_rng(seed)
    shape = (size, size)
    broad = periodic_noise(rng, shape, max(10.0, size / 38.0))
    medium = periodic_noise(rng, shape, max(2.0, size / 190.0))
    fine = periodic_noise(rng, shape, max(0.7, size / 730.0))
    grain = periodic_noise(rng, shape, 0.85)
    warp = 0.58 * broad + 0.28 * medium

    height = 0.5 + 0.045 * broad + 0.033 * medium + 0.018 * fine + 0.007 * grain
    roughness = np.full(shape, 0.82, dtype=np.float32)
    occlusion = np.full(shape, 0.94, dtype=np.float32)
    base_factor = np.ones(shape, dtype=np.float32)
    palette = (0.3, 0.205, 0.125)
    dark_mask = None
    dark_gain = (1.0, 1.0, 1.0)
    additive = None
    additive_gain = (0.0, 0.0, 0.0)

    if name == "soil":
        granules = np.zeros(shape, dtype=np.float32)
        scatter_ellipses(granules, rng, size * 2, (2, 8), (2, 7), (0.25, 0.95))
        height += granules * 0.052
        base_factor *= 1.0 + 0.20 * broad + 0.12 * medium + 0.07 * grain
        dark_mask, dark_gain = granules > 0.48, (0.66, 0.61, 0.54)
        occlusion -= granules * 0.13
        roughness -= 0.05 * np.maximum(warp, 0.0)
    elif name == "sand":
        ripple = np.tanh(0.85 * broad + 0.4 * medium)
        ripple = gaussian_filter(ripple, max(1.0, size / 1600.0), mode="wrap")
        height += 0.028 * ripple + 0.007 * fine
        palette = (0.63, 0.52, 0.35)
        base_factor *= 1.0 + 0.18 * ripple + 0.12 * broad + 0.06 * grain
        roughness -= 0.08 * np.maximum(ripple, 0.0)
        occlusion -= 0.05 * np.maximum(-fine, 0.0)
    elif name == "grass":
        blades = grass_blades(rng, size)
        height += 0.025 * blades
        palette = (0.19, 0.285, 0.105)
        base_factor *= 1.0 + 0.19 * broad + 0.10 * medium + 0.06 * fine
        additive, additive_gain = blades, (0.105, 0.175, 0.055)
        roughness += 0.08 * blades
        occlusion -= 0.14 * blades
    elif name == "forest":
        leaves = np.zeros(shape, dtype=np.float32)
        scatter_ellipses(
            leaves, rng, max(500, size // 2), (9, 40), (4, 17), (0.25, 1.0), elongated=True
        )
        litter = np.zeros(shape, dtype=np.float32)
        scatter_ellipses(litter, rng, size // 4, (4, 15), (2, 8), (0.2, 0.7), elongated=True)
        height += 0.025 * leaves + 0.018 * litter
        palette = (0.22, 0.155, 0.085)
        base_factor *= 1.0 + 0.18 * broad + 0.11 * medium + 0.06 * fine
        additive, additive_gain = leaves, (0.19, 0.115, 0.048)
        dark_mask, dark_gain = litter > 0.18, (0.70, 0.69, 0.65)
        occlusion -= 0.18 * leaves + 0.09 * litter
        roughness -= 0.045 * leaves
    elif name == "mud":
        puddles = np.clip(0.46 + 0.50 * broad + 0.22 * medium, 0.0, 1.0)
        crack_field = periodic_noise(rng, shape, max(1.0, size / 210.0))
        cracks = np.exp(-np.square(crack_field / 0.18))
        height += 0.025 * puddles - 0.016 * cracks
        palette = (0.23, 0.165, 0.105)
        dry = np.clip(0.43 + 0.37 * medium + 0.13 * fine, 0.0, 1.0)
        base_factor *= (0.73 + 0.43 * dry) * (1.0 + 0.17 * broad + 0.11 * medium + 0.06 * grain)
        dark_mask, dark_gain = cracks > 0.48, (0.52, 0.49, 0.43)
        roughness = 0.74 - 0.42 * puddles
        occlusion -= 0.11 * cracks
    elif name == "gravel":
        stones = np.zeros(shape, dtype=np.float32)
        scatter_ellipses(stones, rng, size * 2, (4, 23), (3, 17), (0.25, 1.0), elongated=True)
        height += 0.065 * stones
        palette = (0.34, 0.33, 0.30)
        base_factor *= 1.0 + 0.14 * broad + 0.09 * medium + 0.05 * grain
        additive, additive_gain = stones, (0.14, 0.13, 0.12)
        occlusion -= 0.19 * stones
        roughness += 0.045 * stones
    elif name == "rock":
        bedding = np.tanh(0.8 * broad + 0.45 * medium)
        bedding = gaussian_filter(bedding, max(0.8, size / 2000.0), mode="wrap")
        joints = np.exp(-np.square((0.6 * broad + 0.4 * medium) / 0.12))
        height += 0.027 * bedding - 0.035 * joints
        palette = (0.36, 0.355, 0.33)
        base_factor *= 1.0 + 0.20 * broad + 0.12 * medium + 0.06 * fine
        dark_mask, dark_gain = joints > 0.52, (0.61, 0.59, 0.54)
        occlusion -= 0.19 * joints
        roughness -= 0.03 * np.maximum(bedding, 0.0)
    else:
        raise ValueError(f"Unknown ground material: {name}")

    roughness = np.clip(roughness + 0.035 * fine, 0.08, 0.98)
    occlusion = np.clip(occlusion - 0.035 * np.maximum(-fine, 0.0), 0.48, 1.0)
    del broad, medium, fine, grain, warp

    albedo = np.empty((*shape, 4), dtype=np.uint8)
    for channel, colour in enumerate(palette):
        values = base_factor * colour
        if dark_mask is not None:
            values = np.where(dark_mask, values * dark_gain[channel], values)
        if additive is not None:
            values = values + additive * additive_gain[channel]
        albedo[..., channel] = np.rint(np.clip(values, 0.015, 0.92) * 255.0).astype(np.uint8)
    albedo[..., 3] = np.rint(np.clip(height, 0.08, 0.92) * 255.0).astype(np.uint8)
    del base_factor, dark_mask, additive

    Image.fromarray(albedo, "RGBA").save(output_dir / f"{name}_albedo.png", compress_level=1)
    del albedo
    gc.collect()

    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * (0.5 * size * 0.19)
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * (0.5 * size * 0.19)
    normal_length = np.sqrt(dx * dx + dy * dy + 1.0)
    packed = np.empty((*shape, 4), dtype=np.uint8)
    packed[..., 0] = np.rint(np.clip((-dx / normal_length) * 0.5 + 0.5, 0, 1) * 255).astype(np.uint8)
    packed[..., 1] = np.rint(np.clip((-dy / normal_length) * 0.5 + 0.5, 0, 1) * 255).astype(np.uint8)
    packed[..., 2] = np.rint(roughness * 255).astype(np.uint8)
    packed[..., 3] = np.rint(occlusion * 255).astype(np.uint8)
    return packed


def write_meta(path: Path, output_root: Path, *, srgb: bool, destination: Path | None = None) -> None:
    relative = path.relative_to(output_root.parent.parent).as_posix()
    guid = uuid.uuid5(GUID_NAMESPACE, relative).hex
    (destination or path.with_suffix(path.suffix + ".meta")).write_text(
        "\n".join(
            (
                "fileFormatVersion: 2",
                f"guid: {guid}",
                "TextureImporter:",
                "  internalIDToNameTable: []",
                "  externalObjects: {}",
                "  serializedVersion: 12",
                "  mipmaps:",
                "    enableMipMap: 1",
                "  sRGBTexture: " + ("1" if srgb else "0"),
                "  alphaSource: 1",
                "  alphaIsTransparency: 0",
                "  textureType: 0",
                "  textureShape: 1",
                "  singleChannelComponent: 0",
                "  maxTextureSize: 4096",
                "  textureSettings:",
                "    serializedVersion: 2",
                "    filterMode: 2",
                "    aniso: 8",
                "    wrapU: 0",
                "    wrapV: 0",
                "    wrapW: 0",
                "  platformSettings:",
                "  - serializedVersion: 3",
                "    buildTarget: DefaultTexturePlatform",
                "    maxTextureSize: 4096",
                "    textureFormat: -1",
                "    textureCompression: 0",
                "    compressionQuality: 100",
                "    overridden: 0",
                "",
            )
        ),
        encoding="utf-8",
    )


def save_material(name: str, size: int, seed: int, output_dir: Path) -> None:
    output_dir.mkdir(parents=True, exist_ok=True)
    # Stage a complete material before publishing any of its files.
    from tempfile import TemporaryDirectory
    with TemporaryDirectory(prefix=".ground-stage-", dir=output_dir) as temporary:
        stage = Path(temporary)
        albedo_path = output_dir / f"{name}_albedo.png"
        maps_path = output_dir / f"{name}_maps.png"
        packed = make_material(name, size, seed, stage)
        Image.fromarray(packed, "RGBA").save(stage / maps_path.name, compress_level=1)
        del packed
        gc.collect()
        # Metadata GUIDs must be derived from the final path, not the staging directory.
        for final, srgb in ((albedo_path, True), (maps_path, False)):
            write_meta(final, output_dir, srgb=srgb, destination=stage / (final.name + ".meta"))
        for final in (albedo_path, maps_path):
            with Image.open(stage / final.name) as image:
                image.load()
                if image.size != (size, size) or image.mode != "RGBA":
                    raise RuntimeError(f"Invalid staged ground texture: {final.name}")
        # A persistent marker makes an interrupted multi-file publication detectable.
        marker = output_dir / (".ground-publish-" + name)
        with marker.open("w", encoding="utf-8") as pending:
            import json
            pending.write(json.dumps({"material": name, "size": size, "seed": seed}) + "\n")
            pending.flush()
            import os
            os.fsync(pending.fileno())
        for final in (albedo_path, maps_path):
            (stage / final.name).replace(final)
            (stage / (final.name + ".meta")).replace(final.with_suffix(".png.meta"))
        marker.unlink()
    print(f"{name}: {size}x{size} albedo + packed normal/roughness/AO")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--size", type=int, default=4096, help="square texture size (default: 4096)")
    parser.add_argument("--seed", type=int, default=92173, help="deterministic generation seed")
    parser.add_argument("--output-dir", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--material", choices=MATERIALS, action="append", help="regenerate selected material(s), preserving their original seeds")
    parser.add_argument("--recover", action="store_true", help="regenerate only materials with interrupted publication markers")
    args = parser.parse_args()
    if args.size < 256 or args.size & (args.size - 1):
        parser.error("--size must be a power of two of at least 256")
    if args.recover and args.material:
        parser.error("--recover and --material cannot be combined")
    selected = set(args.material or MATERIALS)
    if args.recover:
        selected = {name for name in MATERIALS
                    if (args.output_dir / (".ground-publish-" + name)).exists()}
    for index, name in enumerate(MATERIALS):
        if name in selected:
            size, seed = args.size, args.seed + index * 7919
            if args.recover:
                import json
                marker = args.output_dir / (".ground-publish-" + name)
                try:
                    record = json.loads(marker.read_text(encoding="utf-8"))
                    size, seed = record["size"], record["seed"]
                    if (record["material"] != name or type(size) is not int
                            or size < 256 or size & (size - 1)
                            or type(seed) is not int or seed < 0):
                        raise ValueError("invalid recovery parameters")
                except (OSError, ValueError, KeyError, TypeError) as exc:
                    parser.error(f"{marker}: {exc}; regenerate explicitly with --material and original parameters")
            save_material(name, size, seed, args.output_dir)
    print(f"Wrote {len(selected) * 2} texture maps to {args.output_dir}")


if __name__ == "__main__":
    main()
