#!/usr/bin/env python3
"""Compose side-by-side Blender/Unity comparisons for Lyra (P6).

Pairs each native 3840x2160 Blender render with the matching Unity capture
and writes 7680x2160 side-by-side images plus a verification report.

Run: python3 Tools/compose_lyra_comparisons.py
"""
from __future__ import annotations

import csv
import hashlib
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT / "docs" / "character-photorealism" / "lyra" / "comparisons-4k-mpfb"
VIEWS = ["hero", "side", "front", "full"]


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def main():
    report = ["# Lyra 4K Blender/Unity comparisons (P6)", ""]
    count = 0
    for view in VIEWS:
        b = BASE / "sources" / "blender" / f"Lyra_{view}.png"
        u = BASE / "sources" / "unity" / f"Lyra_{view}.png"
        if not b.exists() or not u.exists():
            report.append(f"MISSING {view}: blender={b.exists()} unity={u.exists()}")
            continue
        with Image.open(b) as bi, Image.open(u) as ui:
            if bi.size != ui.size:
                report.append(f"SIZE MISMATCH {view}: {bi.size} vs {ui.size}")
                continue
            w, h = bi.size
            comp = Image.new("RGB", (w * 2, h))
            comp.paste(bi.convert("RGB"), (0, 0))
            comp.paste(ui.convert("RGB"), (w, 0))
            out = BASE / f"Lyra_{view}_blender_unity.png"
            comp.save(out, format="PNG", optimize=False)
            report.append(f"PASS {view}: {w}x{h} -> {w*2}x{h}  sha={sha(out)[:16]}…")
            count += 1
    report.append("")
    report.append(f"TOTAL: {count}/{len(VIEWS)} comparisons composed.")
    report.append("Note: technical matched-camera artifacts, not owner "
                  "photorealism approval (G6 open).")
    (BASE / "report.md").write_text("\n".join(report), encoding="utf-8")
    print("\n".join(report))


if __name__ == "__main__":
    main()
