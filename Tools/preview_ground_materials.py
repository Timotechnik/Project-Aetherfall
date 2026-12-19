"""Render a software-lit legacy/detail versus 4K PBR material comparison sheet."""
from __future__ import annotations

import argparse
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from generate_ground_materials import DEFAULT_OUTPUT, MATERIALS, ROOT


def font(size: int) -> ImageFont.ImageFont:
    for candidate in (
        Path("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"),
        Path("/usr/share/fonts/truetype/liberation2/LiberationSans-Regular.ttf"),
    ):
        if candidate.is_file():
            return ImageFont.truetype(str(candidate), size)
    return ImageFont.load_default()


def display_lit(albedo: np.ndarray, maps: np.ndarray) -> np.ndarray:
    encoded_xy = maps[..., :2].astype(np.float32) / 127.5 - 1.0
    squared = np.sum(encoded_xy * encoded_xy, axis=-1)
    encoded_xy *= np.minimum(1.0, 0.98 / np.sqrt(np.maximum(squared, 1e-6)))[..., None]
    normals = np.dstack(
        (encoded_xy, np.sqrt(np.maximum(0.0, 1.0 - np.sum(encoded_xy**2, axis=-1))))
    )
    light = np.array((-0.34, -0.46, 0.82), dtype=np.float32)
    diffuse = np.maximum(0.0, np.sum(normals * light, axis=-1))
    occlusion = maps[..., 3].astype(np.float32) / 255.0
    roughness = maps[..., 2].astype(np.float32) / 255.0
    illumination = (0.32 + 0.68 * diffuse) * (0.78 + 0.22 * occlusion)
    source = albedo[..., :3].astype(np.float32) / 255.0
    specular = (1.0 - roughness) ** 3 * diffuse * 0.10
    return np.uint8(np.clip((source * illumination[..., None] + specular[..., None]) * 255, 0, 255))


def legacy_preview(path: Path, width: int) -> np.ndarray:
    detail = Image.open(path).convert("RGBA").resize((width, width), Image.Resampling.BILINEAR)
    heights = np.asarray(detail, dtype=np.float32) / 255.0
    height = heights[..., 0]
    dx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * 1.4
    dy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * 1.4
    normal = np.stack((-dx, -dy, np.ones_like(height)), axis=-1)
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    light = np.array((-0.34, -0.46, 0.82), dtype=np.float32)
    shade = 0.34 + 0.66 * np.maximum(0.0, np.sum(normal * light, axis=-1))
    variation = 0.88 + 0.24 * heights[..., 0]
    colour = np.array((0.34, 0.235, 0.155), dtype=np.float32)
    return np.uint8(np.clip((colour[None, None, :] * variation[..., None] * shade[..., None]) * 255, 0, 255))


def render(asset_dir: Path, output: Path, width: int) -> None:
    canvas = Image.new("RGB", (width * 2 + 96, width + 164), (25, 29, 32))
    draw = ImageDraw.Draw(canvas)
    heading = font(18)
    caption = font(16)
    draw.text((24, 18), "BEFORE | Existing 512 px soil detail", fill=(220, 220, 220), font=heading)
    draw.text((width + 72, 18), "AFTER | Seven 4K PBR materials", fill=(220, 220, 220), font=heading)
    legacy = Image.fromarray(legacy_preview(ROOT / "Assets/Resources/GroundDetail.png", width))
    canvas.paste(legacy, (24, 58))

    sample_width = width // 3
    label_height = 30
    sample_area = sample_width - label_height
    for index, name in enumerate(MATERIALS):
        x_slot = index % 3
        y_slot = index // 3
        x = width + 72 + x_slot * sample_width
        y = 58 + y_slot * sample_width
        albedo = Image.open(asset_dir / f"{name}_albedo.png").convert("RGBA")
        maps = Image.open(asset_dir / f"{name}_maps.png").convert("RGBA")
        albedo = np.asarray(albedo.resize((sample_width, sample_width), Image.Resampling.LANCZOS))
        maps = np.asarray(maps.resize((sample_width, sample_width), Image.Resampling.LANCZOS))
        lit = Image.fromarray(display_lit(albedo, maps)).resize((sample_width, sample_area), Image.Resampling.LANCZOS)
        canvas.paste(lit, (x, y))
        draw.text((x + 5, y + sample_area + 4), name.upper(), fill=(228, 223, 210), font=caption)
        draw.rectangle((x, y, x + sample_width - 1, y + sample_width - 1), outline=(76, 80, 82))

    output.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(output, optimize=True)
    print(f"Software-lit material comparison saved to {output}")
    print("This is a texture preview, not a Unity scene render.")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--asset-dir", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--output", type=Path, default=ROOT / "Artifacts/GroundSurface-Comparison.png")
    parser.add_argument("--width", type=int, default=1024)
    args = parser.parse_args()
    render(args.asset_dir, args.output, args.width)


if __name__ == "__main__":
    main()
