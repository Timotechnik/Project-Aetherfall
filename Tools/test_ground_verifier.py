import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch
from PIL import Image
import verify_ground_materials as verifier


class GroundVerifierTests(unittest.TestCase):
    def test_invalid_images_are_reported_together(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / "soil_albedo.png").write_bytes(b"not a PNG")
            Image.new("RGB", (8, 8)).save(root / "soil_maps.png")
            Image.new("RGBA", (4, 4)).save(root / "sand_albedo.png")
            with patch.object(verifier, "MATERIALS", ("soil", "sand")):
                with self.assertRaises(SystemExit) as failure:
                    verifier.verify(root, 8)
            report = str(failure.exception)
            for message in ("cannot decode texture", "expected RGBA", "expected 8x8", "sand_maps.png"):
                self.assertIn(message, report)

    def test_unreadable_metadata_is_reported(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            for suffix in ("albedo", "maps"):
                path = root / ("soil_" + suffix + ".png")
                Image.new("RGBA", (8, 8)).save(path)
                path.with_suffix(".png.meta").write_bytes(b"\xff")
            with patch.object(verifier, "MATERIALS", ("soil",)):
                with self.assertRaises(SystemExit) as failure:
                    verifier.verify(root, 8)
            self.assertIn("cannot read import settings", str(failure.exception))

    def test_invalid_size(self):
        with self.assertRaises(ValueError):
            verifier.verify(Path("."), 1)


if __name__ == "__main__":
    unittest.main()
