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
            + integration.GROUND_COLOR_ANCHOR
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
            self.assertLess(
                atlas.index("colors[index] = Color.Lerp(colors[index],new Color(.30f"),
                atlas.index("colors[index].a=Mathf.Clamp01"),
            )
            self.assertIn(integration.MARKER, shader)
            self.assertIn("MakeGroundTextureCoords", shader)
            self.assertIn("Fallback Off", shader)
            self.assertIn("material.HasProperty(property)", atlas)
            self.assertIn("texture.width!=4096", atlas)
            self.assertIn("texture.mipmapCount<2", atlas)
            self.assertIn("SAMPLE_GROUND(_SoilAlbedo, coords)", shader)
            self.assertIn("TextureImporterCompression.Uncompressed", hook)
            self.assertTrue((project / integration.IMPORTER_META).is_file())
            integration.install(project, check_only=False)

    def test_repairs_previous_moisture_order_without_reinstalling_shader(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            project = self.project_fixture(Path(temporary))
            integration.install(project, check_only=False)
            atlas_path = project / integration.WORLD_ATLAS
            atlas = atlas_path.read_text(encoding="utf-8")
            atlas = atlas.replace(integration.NEW_WETNESS, integration.OLD_INSTALLED_COMMENT, 1)
            atlas = atlas.replace(
                integration.SHORE_ANCHOR,
                integration.OLD_INSTALLED_SHORE_WETNESS,
                1,
            )
            atlas_path.write_text(atlas, encoding="utf-8")
            integration.install(project, check_only=False)
            atlas = atlas_path.read_text(encoding="utf-8")
            self.assertNotIn(integration.OLD_INSTALLED_SHORE_WETNESS, atlas)
            self.assertIn(integration.NEW_WETNESS, atlas)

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

    def test_rejects_missing_middle_material_binding(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            project = self.project_fixture(Path(temporary))
            integration.install(project, check_only=False)
            atlas = project / integration.WORLD_ATLAS
            source = atlas.read_text(encoding="utf-8")
            atlas.write_text(source.replace('            SetGroundTexture(material, "_GrassMaps", "grass_maps");\n', ""), encoding="utf-8")
            with self.assertRaisesRegex(RuntimeError, "bindings are incomplete"):
                integration.install(project, check_only=True)

    def test_rejects_shader_payload_drift(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            project = self.project_fixture(Path(temporary))
            integration.install(project, check_only=False)
            shader = project / integration.SHADER
            shader.write_text(shader.read_text(encoding="utf-8") + "\n// drift\n", encoding="utf-8")
            with self.assertRaisesRegex(RuntimeError, "differs from the integration payload"):
                integration.install(project, check_only=True)

    def test_rejects_import_hook_drift(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            project = self.project_fixture(Path(temporary))
            integration.install(project, check_only=False)
            hook = project / integration.IMPORTER
            hook.write_text(hook.read_text(encoding="utf-8").replace("anisoLevel = 8", "anisoLevel = 1"), encoding="utf-8")
            with self.assertRaisesRegex(RuntimeError, "import hook differs"):
                integration.install(project, check_only=True)

    def test_check_rejects_old_moisture_order_without_writing(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            project = self.project_fixture(Path(temporary))
            integration.install(project, check_only=False)
            atlas = project / integration.WORLD_ATLAS
            source = atlas.read_text(encoding="utf-8").replace(integration.NEW_WETNESS, integration.OLD_INSTALLED_COMMENT, 1)
            source = source.replace(integration.SHORE_ANCHOR, integration.OLD_INSTALLED_SHORE_WETNESS, 1)
            atlas.write_text(source, encoding="utf-8")
            before = atlas.read_bytes()
            with self.assertRaisesRegex(RuntimeError, "moisture-order correction"):
                integration.install(project, check_only=True)
            self.assertEqual(atlas.read_bytes(), before)

    def test_detects_partial_installation(self) -> None:
        with tempfile.TemporaryDirectory() as temporary:
            project = self.project_fixture(Path(temporary))
            integration.install(project, check_only=False)
            (project / integration.IMPORTER).unlink()
            with self.assertRaisesRegex(RuntimeError, "texture import hook is missing"):
                integration.install(project, check_only=False)

    def array_fixture(self, directory: Path) -> Path:
        project = self.project_fixture(directory)
        integration.install(project, check_only=False)
        atlas = project / integration.WORLD_ATLAS
        atlas.write_text("GroundTextureArrays.BindResources(material);\n" +
                         "\n".join(f"SetUVs({i}, data);" for i in (1, 2, 3)), encoding="utf-8")
        shader = project / integration.SHADER
        shader.write_text("uv4_MaterialWeights\n" + "\n".join(
            f"SAMPLE_GROUND({prop},{i},pbrCoords)"
            for prop in ("_GroundAlbedoArray", "_GroundMapsArray")
            for i in range(7)), encoding="utf-8")
        provider = project / "Assets/Scripts/Campaign/GroundTextureArrays.cs"
        provider.write_text('material.SetTexture("_GroundAlbedoArray",albedo);\n'
                            'material.SetTexture("_GroundMapsArray",maps);', encoding="utf-8")
        return project

    def test_array_integration_accepts_complete_bindings(self):
        with tempfile.TemporaryDirectory() as temporary:
            project = self.array_fixture(Path(temporary))
            integration.install(project, check_only=True)

    def test_array_integration_rejects_missing_layer(self):
        with tempfile.TemporaryDirectory() as temporary:
            project = self.array_fixture(Path(temporary))
            shader = project / integration.SHADER
            shader.write_text(shader.read_text().replace("SAMPLE_GROUND(_GroundMapsArray,3,pbrCoords)", ""))
            with self.assertRaisesRegex(RuntimeError, "Missing ground array sample"):
                integration.install(project, check_only=True)

    def test_array_integration_rejects_disconnected_provider(self):
        with tempfile.TemporaryDirectory() as temporary:
            project = self.array_fixture(Path(temporary))
            atlas = project / integration.WORLD_ATLAS
            atlas.write_text(atlas.read_text().replace("GroundTextureArrays.BindResources(material);", ""))
            with self.assertRaisesRegex(RuntimeError, "missing or disconnected"):
                integration.install(project, check_only=True)


if __name__ == "__main__":
    unittest.main()
