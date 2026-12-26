"""Verify the resolution, channels, colour space, and periodic seams of ground maps."""
from __future__ import annotations

import argparse
from pathlib import Path
import re

import numpy as np
from PIL import Image

from generate_ground_materials import MATERIALS, DEFAULT_OUTPUT


def verify(directory: Path, size: int) -> None:
    if size < 2:
        raise ValueError('Texture size must be at least two pixels.')
    errors: list[str] = []
    for material in MATERIALS:
        if (directory / (".ground-publish-" + material)).exists():
            errors.append(f"{material}: interrupted material publication; regenerate before use")
        albedo_path = directory / f"{material}_albedo.png"
        maps_path = directory / f"{material}_maps.png"
        decoded = {}
        for path in (albedo_path, maps_path):
            if not path.is_file():
                errors.append(f"missing: {path}")
                continue
            try:
                with Image.open(path) as image:
                    image.load()
                    if image.size != (size, size):
                        errors.append(f"{path.name}: expected {size}x{size}, got {image.size}")
                    elif image.mode != "RGBA":
                        errors.append(f"{path.name}: expected RGBA, got {image.mode}")
                    else:
                        decoded[path] = np.asarray(image, dtype=np.float32) / 255.0
            except (OSError, ValueError) as exc:
                errors.append(f"{path.name}: cannot decode texture: {exc}")
            meta = path.with_suffix(path.suffix + ".meta")
            if not meta.is_file():
                errors.append(f"missing Unity import settings: {meta.name}")
            else:
                try:
                    settings = meta.read_text(encoding="utf-8")
                except (OSError, UnicodeError) as exc:
                    errors.append(f"{meta.name}: cannot read import settings: {exc}")
                    continue
                if "maxTextureSize: 4096" not in settings:
                    errors.append(f"{meta.name}: import size is not 4096")
                expected_colour_space = "  sRGBTexture: " + ("1" if path == albedo_path else "0")
                if expected_colour_space not in settings:
                    errors.append(f"{meta.name}: incorrect colour-space setting")
                importer_version = re.search(r"(?m)^  serializedVersion: (\d+)$", settings)
                if not importer_version:
                    errors.append(f"{meta.name}: missing TextureImporter serialization version")
                elif int(importer_version.group(1)) < 13 and "alphaSource: 1" not in settings:
                    errors.append(f"{meta.name}: legacy importer must use alphaSource: 1")
                elif int(importer_version.group(1)) >= 13 and "  alphaUsage: 1" not in settings:
                    errors.append(f"{meta.name}: current importer must preserve alpha usage")
                for setting in ("enableMipMap: 1", "alphaIsTransparency: 0", "filterMode: 2", "aniso: 8", "wrapU: 0", "wrapV: 0"):
                    if setting not in settings:
                        errors.append(f"{meta.name}: missing import setting {setting}")
                if "    textureCompression: 0" not in settings:
                    errors.append(f"{meta.name}: import is not lossless/uncompressed")

        if albedo_path not in decoded or maps_path not in decoded:
            continue
        albedo = decoded[albedo_path]
        packed = decoded[maps_path]
        if np.ptp(albedo[..., 0]) < 0.06:
            errors.append(f"{material}: albedo lacks visible colour variation")
        height = albedo[..., 3]
        if height.min() < 0.05 or height.max() > 0.95 or height.std() < 0.015:
            errors.append(f"{material}: height channel has invalid range or insufficient relief")
        normal_xy = packed[..., :2] * 2.0 - 1.0
        if np.mean(np.sum(normal_xy * normal_xy, axis=-1) <= 1.0) < 0.98:
            errors.append(f"{material}: packed tangent normals cannot be reconstructed")
        if packed[..., 2].std() < 0.015 or packed[..., 3].std() < 0.008:
            errors.append(f"{material}: roughness or occlusion channel is flat")
        for label, pixels in (("albedo", albedo), ("maps", packed)):
            # Check every channel independently, including height and AO in alpha.
            for channel in range(4):
                plane = pixels[..., channel]
                for axis, direction in ((1, "horizontal"), (0, "vertical")):
                    seam = np.abs(np.take(plane, 0, axis=axis) -
                                  np.take(plane, -1, axis=axis)).mean()
                    interior = np.abs(np.diff(plane, axis=axis)).mean()
                    if seam > max(interior * 1.8, 0.055):
                        errors.append(
                            f"{material} {label} channel {channel}: {direction} tile "
                            f"seam {seam:.4f} exceeds interior variation {interior:.4f}"
                        )
        print(
            f"{material}: {size}x{size}, height σ={height.std():.3f}, "
            f"roughness σ={packed[..., 2].std():.3f}, AO σ={packed[..., 3].std():.3f}"
        )
    if errors:
        raise SystemExit("\n".join(f"FAIL: {error}" for error in errors))
    print(f"PASS: {len(MATERIALS)} periodic 4K PBR material sets verified.")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--asset-dir", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--size", type=int, default=4096)
    args = parser.parse_args()
    verify(args.asset_dir, args.size)


if __name__ == "__main__":
    main()
