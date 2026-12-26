#!/usr/bin/env python3
"""Compose reproducible weapon review sheets and technical image evidence.

Visual ratings are intentionally kept in the human-reviewed Markdown report;
this script records measurements, never invents a quality score.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageStat

ROOT = Path(__file__).resolve().parents[1]
DOCS = ROOT / "docs" / "weapon-photorealism"
SLUGS = ("impulse-pistol", "storm-rifle", "scatter-shotgun", "bolt-launcher", "rocket-launcher")


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def evidence(path):
    with Image.open(path) as image:
        rgb = image.convert("RGB")
        stat = ImageStat.Stat(rgb.resize((128, 72)))
        return {
            "path": str(path.relative_to(ROOT)),
            "width": image.width,
            "height": image.height,
            "sha256": sha(path),
            "mean_rgb": [round(v, 3) for v in stat.mean],
            "std_rgb": [round(v, 3) for v in stat.stddev],
            "nonblank": max(stat.stddev) > 2.0,
        }


def label(image, text):
    image = image.convert("RGB")
    result = Image.new("RGB", (image.width, image.height + 34), (18, 20, 25))
    result.paste(image, (0, 34))
    ImageDraw.Draw(result).text((12, 10), text, fill=(235, 238, 244))
    return result


def comparison(blender, unity, output, title):
    with Image.open(blender) as b, Image.open(unity) as u:
        size = (960, 540)
        b = b.convert("RGB").resize(size, Image.Resampling.LANCZOS)
        u = u.convert("RGB").resize(size, Image.Resampling.LANCZOS)
    sheet = Image.new("RGB", (1920, 574), (18, 20, 25))
    sheet.paste(label(b, "Blender Cycles | " + title), (0, 0))
    sheet.paste(label(u, "Unity 6000.3.31f1 | production viewmodel"), (960, 0))
    output.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(output, quality=92, subsampling=0)


def material_channel_sheets(output):
    texture_dir = ROOT / "Assets" / "Resources" / "Weapons" / "Textures"
    destination = output / "material-lab"
    destination.mkdir(parents=True, exist_ok=True)
    for material in ("metal", "wood", "polymer"):
        maps = (
            ("Albedo / sRGB", f"{material}_albedo.jpg"),
            ("Normal / linear", f"{material}_normal.png"),
            ("Roughness / linear (lossless)", f"{material}_roughness.png"),
            ("Metallic / linear (lossless)", f"{material}_metallic.png"),
            ("AO review / linear (lossless)", f"{material}_ao.png"),
            ("Unity metallic-gloss", f"{material}_metallicgloss.png"),
        )
        sheet = Image.new("RGB", (1536, 2 * 310), (18, 20, 25))
        draw = ImageDraw.Draw(sheet)
        for index, (label_text, filename) in enumerate(maps):
            path = texture_dir / filename
            if not path.exists():
                continue
            with Image.open(path) as source:
                thumb = source.convert("RGB").resize((256, 256), Image.Resampling.LANCZOS)
            x = (index % 6) * 256
            sheet.paste(thumb, (x, 34))
            draw.text((x + 8, 10), label_text, fill=(235, 238, 244))
        sheet.save(destination / f"{material}_channels.jpg", quality=92)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--blender", type=Path, default=DOCS / "renders")
    parser.add_argument("--unity", type=Path, default=ROOT / "build" / "visual-verification-v10" / "weapon-previews")
    parser.add_argument("--output", type=Path, default=DOCS)
    args = parser.parse_args()
    args.blender = args.blender.resolve()
    args.unity = args.unity.resolve()
    args.output = args.output.resolve()
    records = []
    for path in sorted(list(args.blender.glob("*.png")) + list(args.unity.glob("*.png"))):
        if path.exists():
            records.append(evidence(path))
    comparisons = []
    for index, slug in enumerate(SLUGS):
        blender = args.blender / f"Weapon{index}_{slug}_hero.png"
        unity = args.unity / f"weapon-viewmodel-{index}.png"
        if blender.exists() and unity.exists():
            output = args.output / "comparisons" / f"Weapon{index}_{slug}_blender_unity.jpg"
            comparison(blender, unity, output, slug)
            comparisons.append(str(output.relative_to(ROOT)))
    material_channel_sheets(args.output)
    manifest = {
        "schema": 1,
        "note": "Technical evidence only; visual acceptance requires the reviewed images and owner approval.",
        "images": records,
        "comparisons": comparisons,
    }
    (args.output / "review-manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(f"Recorded {len(records)} images and {len(comparisons)} comparisons")


if __name__ == "__main__":
    main()
