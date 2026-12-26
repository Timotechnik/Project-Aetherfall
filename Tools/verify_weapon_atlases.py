#!/usr/bin/env python3
"""Verify dimensions, import flags, channels and hashes of baked weapon atlases."""
from __future__ import annotations

import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SLUGS = ("impulse-pistol", "storm-rifle", "scatter-shotgun", "bolt-launcher", "rocket-launcher")
CHANNELS = ("albedo", "albedo_ao", "ao", "normal", "roughness", "metallic", "metallicgloss")


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def srgb_to_linear(value):
    return np.where(value <= 0.04045, value / 12.92, ((value + 0.055) / 1.055) ** 2.4)


def linear_to_srgb(value):
    value = np.clip(value, 0.0, 1.0)
    return np.where(value <= 0.0031308, value * 12.92, 1.055 * (value ** (1.0 / 2.4)) - 0.055)


def main():
    root = ROOT / "Assets/Resources/Weapons/Atlases"
    manifest = json.loads((root / "manifest.json").read_text(encoding="utf-8"))
    assert len(manifest["weapons"]) == 5
    for index, slug in enumerate(SLUGS):
        directory = root / f"Weapon{index}_{slug}"
        record = manifest["weapons"][index]
        assert record["index"] == index and record["slug"] == slug
        arrays = {}
        for channel in CHANNELS:
            path = directory / f"{channel}.png"
            assert path.is_file(), path
            with Image.open(path) as image:
                assert image.size == (4096, 4096), (path, image.size)
                arrays[channel] = np.asarray(image, dtype=np.float32) / 255.0
            meta = Path(str(path) + ".meta").read_text(encoding="utf-8")
            assert "maxTextureSize: 4096" in meta and "enableMipMap: 1" in meta
            if channel == "normal":
                assert "textureType: 1" in meta and "sRGBTexture: 0" in meta
            elif channel in {"albedo", "albedo_ao"}:
                assert "sRGBTexture: 1" in meta
            else:
                assert "sRGBTexture: 0" in meta
            assert record["maps"][channel]["sha256"] == sha(path), path
        normal = arrays["normal"][:, :, :3] * 2.0 - 1.0
        lengths = np.sqrt((normal * normal).sum(axis=2))
        valid = lengths[lengths > 0.05]
        assert valid.size and np.percentile(valid, 99) < 1.20 and np.percentile(valid, 1) > 0.80
        for channel in ("ao", "roughness", "metallic"):
            assert arrays[channel].min() >= 0.0 and arrays[channel].max() <= 1.0
        packed = arrays["metallicgloss"]
        assert np.allclose(packed[:, :, 0], arrays["metallic"][:, :, 0], atol=1.0 / 255.0)
        assert np.allclose(packed[:, :, 1], arrays["roughness"][:, :, 0], atol=1.0 / 255.0)
        assert np.allclose(packed[:, :, 3], 1.0 - arrays["roughness"][:, :, 0], atol=1.0 / 255.0)
        expected_albedo_ao = linear_to_srgb(srgb_to_linear(arrays["albedo"]) * arrays["ao"][:, :, :1])
        assert np.allclose(arrays["albedo_ao"], expected_albedo_ao, atol=2.0 / 255.0), "AO was not multiplied in linear light"
        assert arrays["albedo_ao"].std() > 0.01 and arrays["ao"].std() > 0.01
        print(f"Weapon{index}_{slug}: 7 maps, 4K/import/channels/normal/hash/AO-packing checks passed")
    print("ALL WEAPON ATLAS CHECKS PASSED")


if __name__ == "__main__":
    main()
