#!/usr/bin/env python3
"""Finalize baked weapon atlases for Blender/Unity and generate import metadata.

The Blender bake tool writes albedo, AO, tangent normal, roughness and metallic
PNGs.  This tool adds a linear-light AO-multiplied albedo for both engines and
Unity Standard's packed map (R=metallic, A=1-roughness/smoothness; G retains
roughness as an interchange channel).  It also writes lossless 4K import
settings and a SHA-256 manifest.  No source image is resized.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import shutil

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SLUGS = ("impulse-pistol", "storm-rifle", "scatter-shotgun", "bolt-launcher", "rocket-launcher")
CHANNELS = ("albedo", "ao", "normal", "roughness", "metallic")


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def srgb_to_linear(value):
    return np.where(value <= 0.04045, value / 12.92, ((value + 0.055) / 1.055) ** 2.4)


def linear_to_srgb(value):
    value = np.clip(value, 0.0, 1.0)
    return np.where(value <= 0.0031308, value * 12.92, 1.055 * (value ** (1.0 / 2.4)) - 0.055)


def read_rgb(path):
    with Image.open(path) as image:
        if image.size != (4096, 4096):
            raise ValueError(f"Expected 4096x4096 source map: {path} has {image.size}")
        return np.asarray(image.convert("RGB"), dtype=np.float32) / 255.0


def write_rgb(path, values):
    values = np.clip(np.rint(values * 255.0), 0, 255).astype(np.uint8)
    mode = "RGBA" if values.shape[2] == 4 else "RGB"
    Image.fromarray(values, mode).save(path, format="PNG", optimize=False)


def guid(relative):
    return hashlib.md5(relative.encode("utf-8")).hexdigest()


def meta_text(relative, channel):
    srgb = 1 if channel in {"albedo", "albedo_ao"} else 0
    texture_type = 1 if channel == "normal" else 0
    normal = """
  normalmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightmapScale: 0.01
    normalMapFilter: 0
""" if channel == "normal" else ""
    return f"""fileFormatVersion: 2
guid: {guid(relative)}
TextureImporter:
  serializedVersion: 12
  mipmaps:
    enableMipMap: 1
    sRGBTexture: {srgb}
  isReadable: 0
  alphaSource: 1
  alphaIsTransparency: 0
  textureType: {texture_type}
  textureShape: 1
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 8
    wrapU: 0
    wrapV: 0
    wrapW: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 4096
    textureFormat: -1
    textureCompression: 0
    overridden: 0
{normal}"""


def folder_meta(relative):
    return f"""fileFormatVersion: 2
guid: {guid(relative)}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", type=Path, default=Path("/tmp/weapon-v4-bakes-4k-final"))
    parser.add_argument("--output", type=Path, default=ROOT / "Assets/Resources/Weapons/Atlases")
    args = parser.parse_args()
    source = args.source.resolve()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    records = []
    for index, slug in enumerate(SLUGS):
        source_dir = source / f"Weapon{index}_{slug}"
        target_dir = output / f"Weapon{index}_{slug}"
        target_dir.mkdir(parents=True, exist_ok=True)
        maps = {}
        for channel in CHANNELS:
            source_path = source_dir / f"{channel}.png"
            if not source_path.is_file():
                raise FileNotFoundError(source_path)
            target_path = target_dir / f"{channel}.png"
            shutil.copy2(source_path, target_path)
            maps[channel] = target_path

        albedo = read_rgb(maps["albedo"])
        ao = read_rgb(maps["ao"])[:, :, :1]
        roughness = read_rgb(maps["roughness"])[:, :, :1]
        metallic = read_rgb(maps["metallic"])[:, :, :1]
        albedo_ao = linear_to_srgb(srgb_to_linear(albedo) * ao)
        write_rgb(target_dir / "albedo_ao.png", albedo_ao)
        maps["albedo_ao"] = target_dir / "albedo_ao.png"

        packed = np.concatenate((metallic, roughness, np.zeros_like(roughness), 1.0 - roughness), axis=2)
        write_rgb(target_dir / "metallicgloss.png", packed)
        maps["metallicgloss"] = target_dir / "metallicgloss.png"

        map_records = {}
        for channel, path in maps.items():
            relative = path.relative_to(ROOT).as_posix() if path.is_relative_to(ROOT) else str(path)
            map_records[channel] = {
                "path": relative,
                "width": 4096,
                "height": 4096,
                "sha256": sha(path),
                "colorspace": "sRGB" if channel in {"albedo", "albedo_ao"} else "Non-Color",
            }
            meta = Path(str(path) + ".meta")
            meta.write_text(meta_text(relative, channel), encoding="utf-8")
        records.append({"index": index, "slug": slug, "maps": map_records})
        print(f"FINALIZED Weapon{index}_{slug}: {len(maps)} lossless 4K maps", flush=True)

    (output.parent / "Atlases.meta").write_text(folder_meta("Assets/Resources/Weapons/Atlases"), encoding="utf-8")
    for index, slug in enumerate(SLUGS):
        relative = f"Assets/Resources/Weapons/Atlases/Weapon{index}_{slug}"
        (output / f"Weapon{index}_{slug}.meta").write_text(folder_meta(relative), encoding="utf-8")
    manifest = {
        "schema": 1,
        "generator": "aetherfall-weapon-baked-atlas-v1",
        "size": 4096,
        "packing": "Unity Standard consumes R=metallic and A=1-roughness/smoothness; G=roughness is retained as an interchange channel, B=0; albedo_ao multiplies AO in linear light",
        "provenance": "Original project geometry and deterministic procedural materials; Cycles CPU HIGH/LOW bakes; no external images or scans",
        "weapons": records,
    }
    (output / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    bake_manifest = source / "manifest.json"
    if bake_manifest.is_file():
        shutil.copy2(bake_manifest, output / "bake-manifest.json")
    print(f"Atlas manifest written: {output / 'manifest.json'}", flush=True)


if __name__ == "__main__":
    main()
