"""Contract tests for the evidence verifier. Fixtures are not Unity evidence."""
import copy
from pathlib import Path
import struct
import tempfile
import unittest
import zlib

from verify_complete_world_preview import FAMILIES, validate_coverage, verify_png


def coverage_fixture():
    sectors = [
        dict(x=x, z=z, terrainSamples=64, waterSamples=0, eligibleCells=0, emptyCells=0,
             treeSpeciesCounts=[0]*7, treeAgeCounts=[0]*3, **dict.fromkeys(FAMILIES, 0))
        for z in range(8) for x in range(10)
    ]
    sectors[0].update(waterSamples=1, eligibleCells=1, trees=7, rocks=1, grassClumps=3,
                      grassBlades=15, ferns=1, shrubs=1, flowers=1,
                      treeSpeciesCounts=[1]*7, treeAgeCounts=[2,3,2])
    return dict(worldScene="MainWorld", gridCells=540, eligibleCells=1, generatedCells=1,
                terrainSamples=5120, waterSamples=1, regionalGrassFound=[True]*5,
                treeFound=True, rockFound=True, sectors=sectors,
                treeSpeciesNames=["Oak", "Beech", "Birch", "Spruce", "Pine", "Willow", "Alder"],
                treeSpeciesCounts=[1]*7, treeAgeCounts=[2,3,2],
                **{k: sectors[0][k] for k in FAMILIES})


def chunk(tag, payload):
    return struct.pack(">I", len(payload)) + tag + payload + struct.pack(">I", zlib.crc32(tag+payload)&0xffffffff)


class CompleteWorldEvidenceTests(unittest.TestCase):
    def test_complete_grid(self):
        validate_coverage(coverage_fixture())

    def test_partial_grid_and_generation_rejected(self):
        data = coverage_fixture()
        data["sectors"].pop()
        with self.assertRaises(ValueError):
            validate_coverage(data)
        data = coverage_fixture()
        data["generatedCells"] = 0
        with self.assertRaises(ValueError):
            validate_coverage(data)

    def test_mismatched_family_counts_rejected(self):
        for key in FAMILIES:
            with self.subTest(key=key):
                data = copy.deepcopy(coverage_fixture())
                data[key] += 1
                with self.assertRaises(ValueError):
                    validate_coverage(data)

    def test_wrong_region_rejected(self):
        data = coverage_fixture()
        data["regionalGrassFound"][2] = False
        with self.assertRaises(ValueError):
            validate_coverage(data)

    def test_tree_profile_coverage(self):
        for field in ("treeSpeciesCounts", "treeAgeCounts"):
            data = coverage_fixture()
            # Preserve total counts but drop one required profile.
            data[field][1] += data[field][0]
            data[field][0] = 0
            data["sectors"][0][field] = data[field][:]
            with self.assertRaises(ValueError):
                validate_coverage(data)
        data = coverage_fixture()
        data["sectors"][0]["treeAgeCounts"] = [3,2,2]
        with self.assertRaises(ValueError):
            validate_coverage(data)

    def test_actual_png_structure_checks(self):
        def png(w, h):
            header = struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)
            raw = (b"\x00" + bytes([80, 120, 55])*w)*h
            return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b"")
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp)/"fixture.png"
            valid = png(3840, 2160)
            path.write_bytes(valid)
            verify_png(path)
            path.write_bytes(valid[:-1])
            with self.assertRaises(ValueError):
                verify_png(path)
            path.write_bytes(png(1920, 1080))
            with self.assertRaises(ValueError):
                verify_png(path)


if __name__ == "__main__":
    unittest.main()
