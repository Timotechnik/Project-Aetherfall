"""Verify that shader domain warping breaks repeated PBR texture samples."""
from __future__ import annotations

import unittest
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import uniform_filter

from generate_ground_materials import DEFAULT_OUTPUT, MATERIALS, ROOT


GRID_SIZE = 96


def hash22(points: np.ndarray) -> np.ndarray:
    x = np.sin(points[..., 0] * 127.1 + points[..., 1] * 311.7) * 43758.5453
    y = np.sin(points[..., 0] * 269.5 + points[..., 1] * 183.3) * 24634.6345
    return np.mod(np.stack((x, y), axis=-1), 1.0)


def stochastic_coordinates(world_uv: np.ndarray) -> tuple[list[np.ndarray], np.ndarray]:
    grid_uv = world_uv * 2.0
    cell = np.floor(grid_uv)
    local = grid_uv - cell
    local = local * local * (3.0 - 2.0 * local)
    vertices = (
        cell,
        cell + (1.0, 0.0),
        cell + (0.0, 1.0),
        cell + (1.0, 1.0),
    )
    coordinates = [
        np.mod(world_uv - vertex * 0.5 + hash22(vertex), 1.0)
        for vertex in vertices
    ]
    x, y = local[..., 0], local[..., 1]
    weights = np.stack(((1 - x) * (1 - y), x * (1 - y), (1 - x) * y, x * y), axis=-1)
    return coordinates, weights


def sample_stochastic(texture: np.ndarray, world_uv: np.ndarray) -> np.ndarray:
    coordinates, weights = stochastic_coordinates(world_uv)
    result = np.zeros((*world_uv.shape[:-1], texture.shape[-1]), dtype=np.float32)
    for index, coordinate in enumerate(coordinates):
        result += sample_repeat(texture, coordinate) * weights[..., index:index + 1]
    return result


def sample_repeat(texture: np.ndarray, uv: np.ndarray) -> np.ndarray:
    height, width = texture.shape[:2]
    pixel = np.mod(uv, 1.0) * (width, height) - 0.5
    lower = np.floor(pixel).astype(np.int64)
    fraction = pixel - lower
    x0 = np.mod(lower[..., 0], width)
    y0 = np.mod(lower[..., 1], height)
    x1 = np.mod(x0 + 1, width)
    y1 = np.mod(y0 + 1, height)
    texture = texture.astype(np.float32) / 255.0
    a = texture[y0, x0] * (1.0 - fraction[..., 0:1]) + texture[y0, x1] * fraction[..., 0:1]
    b = texture[y1, x0] * (1.0 - fraction[..., 0:1]) + texture[y1, x1] * fraction[..., 0:1]
    return a * (1.0 - fraction[..., 1:2]) + b * fraction[..., 1:2]


def high_frequency(image: np.ndarray) -> np.ndarray:
    size = (9, 9, 1) if image.ndim == 3 else 9
    return image - uniform_filter(image, size=size, mode="wrap")


def correlation(left: np.ndarray, right: np.ndarray) -> float:
    a = left.reshape(-1).astype(np.float64)
    b = right.reshape(-1).astype(np.float64)
    if np.std(a) < 1e-5 or np.std(b) < 1e-5:
        raise AssertionError("Sampled texture channel is too flat to assess repetition.")
    return float(np.corrcoef(a, b)[0, 1])


def sample_coordinates() -> tuple[np.ndarray, tuple[np.ndarray, ...]]:
    axis = (np.arange(GRID_SIZE, dtype=np.float64) + 0.5) / GRID_SIZE
    u, v = np.meshgrid(axis * 1.7 + 0.13, axis * 1.4 + 0.27)
    return (
        np.stack((u, v), axis=-1),
        (
            np.stack((u + 1.0, v), axis=-1),
            np.stack((u, v + 1.0), axis=-1),
        ),
    )


class GroundAntiTilingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls) -> None:
        cls.shader = (ROOT / "Assets/Resources/GroundSurface.shader").read_text(encoding="utf-8")
        cls.base_uv, cls.repeated_uvs = sample_coordinates()

    def test_shader_shares_smooth_stochastic_offsets_across_all_materials(self) -> None:
        payload = (ROOT / "Tools/ground_integration/GroundSurface.shader").read_text(encoding="utf-8")
        self.assertEqual(payload, self.shader)
        self.assertIn(
            "GroundTextureCoords MakeGroundTextureCoords(float2 worldUV, float2 gradientX, float2 gradientY)",
            self.shader,
        )
        self.assertIn("GroundHash22(cell00)", self.shader)
        self.assertIn("coords.weights", self.shader)
        self.assertIn("tex2Dgrad(tex, coords.uv00, coords.gradientX, coords.gradientY)", self.shader)
        self.assertIn("float2 gridUV = worldUV * 2.0", self.shader)
        sample_lines = [
            line for line in self.shader.splitlines()
            if "SAMPLE_GROUND(_" in line and any(name in line.lower() for name in MATERIALS)
        ]
        self.assertEqual(len(sample_lines), len(MATERIALS) * 2)
        self.assertTrue(all(", coords);" in line for line in sample_lines))

    def test_repeated_world_tiles_decorrelate_in_albedo_height_and_pbr_maps(self) -> None:
        for material in MATERIALS:
            with self.subTest(material=material):
                albedo = np.asarray(
                    Image.open(DEFAULT_OUTPUT / f"{material}_albedo.png").convert("RGBA")
                )
                maps = np.asarray(
                    Image.open(DEFAULT_OUTPUT / f"{material}_maps.png").convert("RGBA")
                )
                raw_a = sample_repeat(albedo, self.base_uv)
                warped_a = sample_stochastic(albedo, self.base_uv)
                warped_maps_a = sample_stochastic(maps, self.base_uv)
                max_detail_correlation = -1.0
                max_broad_correlation = -1.0
                for repeated_uv in self.repeated_uvs:
                    raw_b = sample_repeat(albedo, repeated_uv)
                    self.assertGreater(correlation(raw_a[..., :3], raw_b[..., :3]), 0.999)
                    self.assertGreater(
                        correlation(high_frequency(raw_a[..., :3]), high_frequency(raw_b[..., :3])),
                        0.999,
                    )
                    self.assertTrue(
                        np.allclose(
                            sample_repeat(maps, self.base_uv),
                            sample_repeat(maps, repeated_uv),
                            atol=1e-6,
                        )
                    )

                    warped_b = sample_stochastic(albedo, repeated_uv)
                    warped_maps_b = sample_stochastic(maps, repeated_uv)
                    checks = (
                        ("albedo", warped_a[..., :3], warped_b[..., :3]),
                        ("height", warped_a[..., 3], warped_b[..., 3]),
                        ("normal X", warped_maps_a[..., 0], warped_maps_b[..., 0]),
                        ("normal Y", warped_maps_a[..., 1], warped_maps_b[..., 1]),
                        ("roughness", warped_maps_a[..., 2], warped_maps_b[..., 2]),
                        ("ambient occlusion", warped_maps_a[..., 3], warped_maps_b[..., 3]),
                    )
                    for channel, left, right in checks:
                        broad_correlation = correlation(left, right)
                        detail_correlation = correlation(high_frequency(left), high_frequency(right))
                        max_broad_correlation = max(max_broad_correlation, broad_correlation)
                        max_detail_correlation = max(max_detail_correlation, detail_correlation)
                        self.assertLess(
                            broad_correlation, 0.90,
                            f"{material} {channel} remains too correlated across tile offsets",
                        )
                        self.assertLess(
                            detail_correlation, 0.35,
                            f"{material} {channel} detail still visibly repeats",
                        )
                print(
                    f"{material}: max tile-offset correlation={max_broad_correlation:.3f}, "
                    f"max high-frequency correlation={max_detail_correlation:.3f}"
                )

    def test_material_coordinate_blend_is_continuous_across_tile_boundaries(self) -> None:
        texture = np.asarray(Image.open(DEFAULT_OUTPUT / "soil_albedo.png").convert("RGBA"))
        epsilon = 0.0001
        axis = (np.arange(256, dtype=np.float64) + 0.5) / 256.0
        left = np.stack((np.full_like(axis, 1.0 - epsilon), axis), axis=-1)
        right = np.stack((np.full_like(axis, 1.0 + epsilon), axis), axis=-1)
        difference = np.abs(sample_stochastic(texture, left) - sample_stochastic(texture, right))
        self.assertLess(float(difference.max()), 0.08)


if __name__ == "__main__":
    unittest.main(verbosity=2)
