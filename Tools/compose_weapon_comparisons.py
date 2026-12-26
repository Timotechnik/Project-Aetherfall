#!/usr/bin/env python3
"""Compose and verify native-resolution Blender/Unity weapon comparisons."""
from __future__ import annotations

import argparse
import csv
import hashlib
import json
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SLUGS = ("impulse-pistol", "storm-rifle", "scatter-shotgun", "bolt-launcher", "rocket-launcher")
VIEWS = {
    "hero": (1.5, .8, 1.5),
    "side": (1.8, .25, .10),
    "front": (.45, .35, 1.8),
}


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def read_camera(path):
    with path.open(newline="", encoding="utf-8") as handle:
        return {(int(row["index"]), row["slug"], row["view"]): row for row in csv.DictReader(handle)}


def close(actual, expected, tolerance=0.002):
    return abs(float(actual) - float(expected)) <= tolerance


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--root", type=Path, default=ROOT / "docs/weapon-photorealism/v4/comparisons-4k")
    parser.add_argument("--only", type=int, choices=range(5))
    parser.add_argument("--views", default="hero,side,front")
    args = parser.parse_args()
    root = args.root.resolve()
    view_names = args.views.split(",")
    if any(view not in VIEWS for view in view_names):
        raise ValueError(f"Unknown views: {view_names}")
    blender_camera = read_camera(root / "camera.csv")
    unity_camera = read_camera(root / "sources/unity/unity-camera.csv")
    records = []
    for index, slug in enumerate(SLUGS):
        if args.only is not None and index != args.only:
            continue
        for view in view_names:
            key = (index, slug, view)
            if key not in blender_camera or key not in unity_camera:
                raise FileNotFoundError(f"Missing camera match for {key}")
            blender_path = root / "sources/blender" / f"Weapon{index}_{slug}_{view}.png"
            unity_path = root / "sources/unity" / f"Weapon{index}_{slug}_{view}.png"
            with Image.open(blender_path) as blender, Image.open(unity_path) as unity:
                if blender.size != unity.size:
                    raise ValueError(f"Source dimensions differ for {key}: {blender.size} vs {unity.size}")
                width, height = blender.size
                comparison = Image.new("RGB", (width * 2, height))
                comparison.paste(blender.convert("RGB"), (0, 0))
                comparison.paste(unity.convert("RGB"), (width, 0))
                comparison_path = root / f"Weapon{index}_{slug}_{view}_blender_unity.png"
                comparison.save(comparison_path, format="PNG", optimize=False)
            bc, uc = blender_camera[key], unity_camera[key]
            for field in ("target_x", "target_y", "target_z", "distance"):
                if not close(bc[field], uc[field]):
                    raise ValueError(f"Camera {field} mismatch for {key}: {bc[field]} vs {uc[field]}")
            direction = VIEWS[view]
            length = sum(value * value for value in direction) ** 0.5
            target_fields = ("target_x", "target_y", "target_z")
            position_fields = ("position_x", "position_y", "position_z")
            expected_position = [float(uc[target_fields[axis]]) + float(uc["distance"]) * direction[axis] / length
                                 for axis in range(3)]
            for axis, field in enumerate(position_fields):
                if not close(uc[field], expected_position[axis]):
                    raise ValueError(f"Camera position mismatch for {key} {field}: {uc[field]} vs {expected_position[axis]}")
            if all(field in bc for field in position_fields):
                for field in position_fields:
                    if not close(bc[field], uc[field]):
                        raise ValueError(f"Blender/Unity camera position mismatch for {key} {field}: {bc[field]} vs {uc[field]}")
            records.append({
                "index": index, "slug": slug, "view": view,
                "blender_source": blender_path.relative_to(ROOT).as_posix(),
                "unity_source": unity_path.relative_to(ROOT).as_posix(),
                "comparison": comparison_path.relative_to(ROOT).as_posix(),
                "source_size": [width, height], "comparison_size": [width * 2, height],
                "blender_sha256": sha(blender_path), "unity_sha256": sha(unity_path),
                "comparison_sha256": sha(comparison_path),
                "camera_target": [float(uc[field]) for field in target_fields],
                "camera_distance": float(uc["distance"]),
                "blender_camera_position": [float(bc[field]) for field in position_fields] if all(field in bc for field in position_fields) else None,
                "unity_camera_position": [float(uc[field]) for field in position_fields],
            })
            print(f"COMPARISON_OK {index} {view} {width}x{height} -> {width * 2}x{height}", flush=True)
    manifest = {
        "schema": 1,
        "absolute_root": str(root),
        "note": "Native-resolution Blender/Unity matched-camera comparisons; engine-specific lighting and shaders remain. This is not owner or photorealism acceptance.",
        "comparison": "Left: Blender Cycles baked master. Right: Unity production imported model and baked PBR atlas.",
        "views": view_names,
        "entries": records,
    }
    (root / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    (root / "README.md").write_text(
        "# V4 matched-camera weapon comparisons\n\n"
        "Each PNG contains two native-resolution panels: Blender Cycles on the left and Unity on the right. "
        "No source panel is resized or cropped. `camera.csv` and `sources/unity/unity-camera.csv` "
        "are checked for matching targets, distances and view directions; `manifest.json` contains SHA-256 hashes.\n\n"
        "These are technical comparison artifacts, not owner approval or a claim of 100% photorealism. "
        "Lighting, color management and shader capabilities remain engine-specific.\n", encoding="utf-8")
    print(f"COMPARISONS_DONE {len(records)} -> {root}", flush=True)


if __name__ == "__main__":
    main()
