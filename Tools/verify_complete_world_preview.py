#!/usr/bin/env python3
"""Verify a real Unity complete-world preview, not staged reference assets."""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import zlib

CAPTURES = {f"world-region-{i:02d}-4k.png" for i in range(5)} | {
    "world-forest-4k.png", "world-rocks-4k.png", "world-road-4k.png", "world-water-4k.png",
}
FAMILIES = ("trees", "rocks", "grassClumps", "grassBlades", "ferns", "shrubs", "flowers")


def require(ok, message):
    if not ok:
        raise ValueError(message)


def sha(path):
    with path.open("rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()


def validate_coverage(coverage):
    require(coverage["worldScene"] == "MainWorld", "Wrong runtime scene")
    require(coverage["gridCells"] == 540, "Expected 27 × 20 landscape cells")
    require(0 < coverage["eligibleCells"] <= coverage["gridCells"], "Invalid eligible cell count")
    require(coverage["generatedCells"] == coverage["eligibleCells"], "Incomplete generation")
    require(coverage["regionalGrassFound"] == [True] * 5, "Grass missing in one or more regions")
    require(coverage["treeFound"] and coverage["rockFound"], "Missing solid scenery")
    sectors = coverage["sectors"]
    require(len(sectors) == 80 and {(s["x"], s["z"]) for s in sectors} ==
            {(x, z) for z in range(8) for x in range(10)}, "Incomplete geographical sector grid")
    require(all(s["terrainSamples"] == 64 and 0 <= s["waterSamples"] <= 64
                and 0 <= s["emptyCells"] <= s["eligibleCells"] for s in sectors), "Invalid terrain evidence")
    for field in ("eligibleCells", "terrainSamples", "waterSamples", *FAMILIES):
        require(coverage[field] == sum(s[field] for s in sectors), f"Coverage totals differ: {field}")
    require(coverage["terrainSamples"] == 5120 and coverage["waterSamples"] > 0, "Terrain or water absent")
    require(all(coverage[k] > 0 for k in FAMILIES), "Natural asset family absent")
    require(coverage["grassBlades"] == 5 * coverage["grassClumps"], "Grass counts disagree")
    require(coverage.get("treeSpeciesNames") == ["Oak", "Beech", "Birch", "Spruce", "Pine", "Willow", "Alder"],
            "Unexpected European tree inventory")
    for field, count in (("treeSpeciesCounts", 7), ("treeAgeCounts", 3)):
        for row in [coverage, *sectors]:
            values = row.get(field, [])
            require(len(values) == count and all(type(v) is int and v >= 0 for v in values)
                    and sum(values) == row["trees"], f"Tree coverage totals disagree: {field}")
        require(all(v > 0 for v in coverage[field]), f"Required tree profile absent: {field}")
        require(coverage[field] == [sum(row[field][i] for row in sectors) for i in range(count)],
                f"Per-sector tree totals disagree: {field}")


def verify_png(path):
    # Parse real PNG chunks and check their CRC and decompressed scanline lengths.
    data = path.read_bytes()
    require(data[:8] == b"\x89PNG\r\n\x1a\n", f"Not a PNG: {path.name}")
    pos, header, ended, chunks = 8, None, False, []
    while pos < len(data):
        require(pos + 12 <= len(data), "Truncated PNG chunk")
        length, tag = struct.unpack_from(">I4s", data, pos)
        end = pos + 8 + length
        require(end + 4 <= len(data), "Truncated PNG payload")
        payload = data[pos+8:end]
        require(zlib.crc32(tag + payload) & 0xFFFFFFFF ==
                struct.unpack_from(">I", data, end)[0], "Invalid PNG CRC")
        if tag == b"IHDR":
            require(header is None and length == 13, "Invalid PNG header")
            header = struct.unpack(">IIBBBBB", payload)
        elif tag == b"IDAT":
            chunks.append(payload)
        elif tag == b"IEND":
            require(length == 0, "Invalid PNG end")
            ended = True
        pos = end + 4
        if ended:
            break
    require(ended and pos == len(data) and header and chunks, "Incomplete PNG")
    width, height, depth, kind, compression, filtering, interlace = header
    require((width, height, depth, compression, filtering, interlace) == (3840, 2160, 8, 0, 0, 0)
            and kind in (2, 6), "Expected actual 4K RGB/RGBA Unity capture")
    stride = width * (3 if kind == 2 else 4) + 1
    decoder = zlib.decompressobj()
    raw = decoder.decompress(b"".join(chunks), stride * height + 1)
    require(decoder.eof and not decoder.unused_data and len(raw) == stride * height and
            all(raw[i] <= 4 for i in range(0, len(raw), stride)), "Invalid PNG scanlines")


def verify(folder, commit):
    preview = folder / "complete-world-preview.json"
    coverage_file = folder / "complete-world-coverage.json"
    data = json.loads(preview.read_text())
    require(data["status"] == "WORLD_PREVIEW_TECHNICAL_PASS", "Unity world preview not passed")
    require(data["commit"] == commit, "Preview not built from requested commit")
    require(data["scene"] == "Assets/Scenes/MainWorld.unity", "Unexpected generated scene path")
    require(sha(coverage_file) == data["coverageSha256"], "Coverage hash mismatch")
    require(all(data[n] > 0 for n in ("terrainTiles", "roads", "waterMeshes", "wildlifeHabitats"))
            and data["settlementRoutesValidated"], "Missing integrated world subsystem")
    validate_coverage(json.loads(coverage_file.read_text()))
    captures = data["captures"]
    require(len(captures) == len(CAPTURES) and {c["file"] for c in captures} == CAPTURES,
            "Missing or duplicate world capture")
    checked = [preview, coverage_file]
    for capture in captures:
        require((capture["width"], capture["height"]) == (3840, 2160), "Capture metadata resolution")
        path = folder / capture["file"]
        require(sha(path) == capture["fileSha256"], f"Hash mismatch: {path.name}")
        verify_png(path)
        checked.append(path)
    return checked


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path)
    parser.add_argument("--commit", required=True)
    args = parser.parse_args()
    require(len(args.commit) == 40 and all(c in "0123456789abcdef" for c in args.commit), "Expected full commit SHA")
    checked = verify(args.folder, args.commit)
    sums = "".join(f"{sha(path)}  {path.name}\n" for path in sorted(checked))
    (args.folder / "SHA256SUMS").write_text(sums)
    print("COMPLETE_WORLD_EVIDENCE_PASS: 80 geographic sectors, all eligible cells, nine actual 4K captures")
    print("Visual approval and Android device testing are not implied.")


if __name__ == "__main__":
    main()
