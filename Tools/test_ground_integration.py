"""Integration tests for the fail-safe Unity terrain patch installer."""
from __future__ import annotations

import tempfile
import unittest
from pathlib import Path

import apply_ground_integration as integration


class GroundIntegrationTests(unittest.TestCase):
    def project_fixture(self, directory: Path) -> Path:
        project = directory / "UnityProject"
        atlas = project / integration.WORLD_ATLAS
        atlas.parent.mkdir(parents=True)
        atlas.write_text(
            integration.OLD_MATERIAL
            + integration.TEXTURE_HELPER_ANCHOR
            + integration.OLD_HEIGHT_UV
            + "\n"
            + integration.OLD_WETNESS
            + integration.SHORE_ANCHOR
            + "\n",
            encoding="utf-8",
        )
        shader = project / integration.SHADER
        shader.parent.mkdir(parents=True)
        shader.write_text(
            'Shader "Aetherfall/GroundSurface" { CGPROGRAM #pragma surface surf Lambert ENDCG }',
            encoding="utf-8",
        )
        return project

    def test_check_does_not_modify_files(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            project = self.project_fixture(Path(temporary))
            atlas = project / integration.WORLD_ATLAS
            before = atlas.read_bytes()
            integration.install(project, check_only=True)
            self.assertEqual(atlas.read_bytes(), before)
            self.assertFalse((project / integration.IMPORTER).exists())

    def test_installs_seven_maps_moisture_and_import_settings(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            project = self.project_fixture(Path(temporary))
            integration.install(project, check_only=False)
            atlas = (project / integration.WORLD_ATLAS).read_text(encoding="utf-8")
            shader = (project / integration.SHADER).read_text(encoding="utf-8")
            hook = (project / integration.IMPORTER).read_text(encoding="utf-8")
            self.assertIn('Resources.Load<Shader>("GroundSurface")', atlas)
            self.assertIn('"_ForestMaps", "forest_maps"', atlas)
            self.assertIn('"_MudMaps", "mud_maps"', atlas)
            self.assertIn('"_GravelMaps", "gravel_maps"', atlas)
            self.assertIn('"_RockMaps", "rock_maps"', atlas)
            self.assertIn("colors[index].a=Mathf.Clamp01", atlas)
            self.assertIn("vertex.x / 18f", atlas)
            self.assertIn(integration.MARKER, shader)
            self.assertIn("TextureImporterCompression.Uncompressed", hook)
            self.assertTrue((project / integration.IMPORTER_META).is_file())
            integration.install(project, check_only=False)

    def test_refuses_unrecognized_source_without_partial_writes(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            project = self.project_fixture(Path(temporary))
            atlas = project / integration.WORLD_ATLAS
            atlas.write_text("unrecognized terrain source", encoding="utf-8")
            before = atlas.read_bytes()
            with self.assertRaises(RuntimeError):
                integration.install(project, check_only=False)
            self.assertEqual(atlas.read_bytes(), before)
            self.assertFalse((project / integration.IMPORTER).exists())

    def test_detects_partial_installation(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            project = self.project_fixture(Path(temporary))
            integration.install(project, check_only=False)
            (project / integration.IMPORTER).unlink()
            with self.assertRaisesRegex(RuntimeError, "texture import hook is missing"):
                integration.install(project, check_only=False)


if __name__ == "__main__":
    unittest.main()
