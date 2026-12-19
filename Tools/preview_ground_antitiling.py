"""Render a software preview of repeated versus shader-warped PBR tiles."""
from __future__ import annotations

from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from generate_ground_materials import DEFAULT_OUTPUT, ROOT
from test_ground_antitiling import sample_repeat, sample_stochastic


def render(output: Path, tile_size: int = 384) -> None:
    materials = ("soil", "sand", "grass")
    axis = (np.arange(tile_size * 2, dtype=np.float64) + 0.5) / tile_size
    u, v = np.meshgrid(axis, axis)
    world_uv = np.stack((u, v), axis=-1)
    margin, header, label = 24, 54, 28
    column_width = tile_size * 2
    row_height = tile_size * 2 + label
    canvas = Image.new("RGB", (column_width * 2 + margin * 3, header + row_height * len(materials) + margin), (25, 29, 32))
    draw = ImageDraw.Draw(canvas)
    font_path = Path("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf")
    font = ImageFont.truetype(str(font_path), 18) if font_path.is_file() else ImageFont.load_default()
    draw.text((margin, 16), "UNTREATED REPEATING TILES", fill=(232, 226, 214), font=font)
    draw.text((margin * 2 + column_width, 16), "STOCHASTIC CONTINUOUS UV BLEND", fill=(232, 226, 214), font=font)

    for row, material in enumerate(materials):
        texture = np.asarray(Image.open(DEFAULT_OUTPUT / f"{material}_albedo.png").convert("RGBA"))
        raw = sample_repeat(texture, world_uv)
        warped = sample_stochastic(texture, world_uv)
        raw_rgb = Image.fromarray(np.uint8(np.clip(raw[..., :3] * 255.0, 0, 255)))
        warped_rgb = Image.fromarray(np.uint8(np.clip(warped[..., :3] * 255.0, 0, 255)))
        top = header + row * row_height
        left = margin
        right = margin * 2 + column_width
        canvas.paste(raw_rgb, (left, top))
        canvas.paste(warped_rgb, (right, top))
        draw.rectangle((left, top, left + tile_size * 2, top + tile_size * 2), outline=(236, 210, 135), width=2)
        draw.line((left + tile_size, top, left + tile_size, top + tile_size * 2), fill=(236, 210, 135), width=2)
        draw.line((left, top + tile_size, left + tile_size * 2, top + tile_size), fill=(236, 210, 135), width=2)
        draw.text((left + 6, top + tile_size * 2 + 5), material.upper(), fill=(228, 223, 210), font=font)
        draw.text((right + 6, top + tile_size * 2 + 5), material.upper(), fill=(228, 223, 210), font=font)

    output.parent.mkdir(parents=True, exist_ok=True)
    canvas.save(output, optimize=True)
    print(f"Anti-tiling comparison saved to {output}")
    print("Software preview only; Unity shader rendering remains unverified.")


if __name__ == "__main__":
    render(ROOT / "Artifacts/GroundAntiTiling-Comparison.png")
