#!/usr/bin/env python3
"""Render review images from existing editable weapon masters, one at a time.

This script never saves over a master. It is intended for sequential local
quality checks; use --only for an individual weapon.
"""
from __future__ import annotations

import argparse
from pathlib import Path
import sys

import bpy

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools"))
from build_weapon_blender import WEAPONS, render_reviews  # noqa: E402


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--resolution", type=int, default=960)
    parser.add_argument("--samples", type=int, default=8)
    parser.add_argument("--only", type=int, choices=range(5))
    parser.add_argument("--render-all", action="store_true")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    for index, slug, title in WEAPONS:
        if args.only is not None and index != args.only:
            continue
        master = ROOT / "art" / "weapon-photorealism" / "blender" / f"Weapon{index}_{slug}.blend"
        bpy.ops.wm.open_mainfile(filepath=str(master))
        root = bpy.data.objects.get("DetailedWeapon")
        if root is None:
            raise RuntimeError(f"Missing DetailedWeapon root in {master}")
        render_reviews(root, index, slug, title, args.resolution, args.samples, args.render_all)
        print(f"REVIEWED {index} {title}", flush=True)


if __name__ == "__main__":
    main()
