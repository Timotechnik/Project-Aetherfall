import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch
import generate_ground_materials as generator
import verify_ground_materials as verifier


class GroundRecoveryTests(unittest.TestCase):
    def test_selected_material_preserves_original_seed(self):
        with tempfile.TemporaryDirectory() as tmp:
            with patch("sys.argv", ["generator", "--output-dir", tmp, "--material", "grass"]), patch.object(generator, "save_material") as save:
                generator.main()
            save.assert_called_once_with("grass", 4096, 92173 + generator.MATERIALS.index("grass") * 7919, Path(tmp))

    def test_recovery_selects_only_interrupted_material(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / ".ground-publish-mud").write_text('{"material":"mud","size":512,"seed":12345}')
            with patch("sys.argv", ["generator", "--output-dir", tmp, "--recover"]), patch.object(generator, "save_material") as save:
                generator.main()
            save.assert_called_once_with("mud", 512, 12345, root)

    def test_recovery_without_markers_does_not_generate(self):
        with tempfile.TemporaryDirectory() as tmp:
            with patch("sys.argv", ["generator", "--output-dir", tmp, "--recover"]), patch.object(generator, "save_material") as save:
                generator.main()
            save.assert_not_called()

    def test_invalid_recovery_record_never_overwrites_material(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            marker = root / ".ground-publish-mud"
            for record in ("", "{}", '{"material":"soil","size":512,"seed":123}', '{"material":"mud","size":300,"seed":123}', '{"material":"mud","size":512,"seed":-1}'):
                marker.write_text(record)
                with patch("sys.argv", ["generator", "--output-dir", tmp, "--recover"]), patch.object(generator, "save_material") as save:
                    with self.assertRaises(SystemExit):
                        generator.main()
                    save.assert_not_called()
                self.assertEqual(marker.read_text(), record)

    def test_verifier_rejects_interrupted_publication(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            (root / ".ground-publish-soil").touch()
            with patch.object(verifier, "MATERIALS", ("soil",)):
                with self.assertRaises(SystemExit) as failure:
                    verifier.verify(root, 256)
            self.assertIn("interrupted material publication", str(failure.exception))


if __name__ == "__main__":
    unittest.main()
