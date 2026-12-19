#!/usr/bin/env python3
"""Apply finalized weapon atlas maps to separate evaluated Blender masters."""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import sys

import bpy

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "Tools"))
from build_weapon_blender import model_objects  # noqa: E402

SLUGS = ("impulse-pistol", "storm-rifle", "scatter-shotgun", "bolt-launcher", "rocket-launcher")


def descendants(root):
    return [obj for obj in model_objects(root) if obj.type == "MESH"]


def image_node(nodes, links, path, socket, label, non_color=False):
    image = bpy.data.images.load(str(path), check_existing=True)
    image.colorspace_settings.name = "Non-Color" if non_color else "sRGB"
    node = nodes.new("ShaderNodeTexImage")
    node.image = image
    node.label = label
    links.new(node.outputs["Color"], socket)
    return node


def atlas_material(index, slug, atlas_root):
    directory = atlas_root / f"Weapon{index}_{slug}"
    material = bpy.data.materials.new(f"Weapon {index} | baked PBR atlas")
    material.use_nodes = True
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    nodes.clear()
    output = nodes.new("ShaderNodeOutputMaterial")
    bsdf = nodes.new("ShaderNodeBsdfPrincipled")
    links.new(bsdf.outputs["BSDF"], output.inputs["Surface"])
    image_node(nodes, links, directory / "albedo_ao.png", bsdf.inputs["Base Color"], "Baked albedo with linear AO")
    image_node(nodes, links, directory / "roughness.png", bsdf.inputs["Roughness"], "Baked roughness", True)
    image_node(nodes, links, directory / "metallic.png", bsdf.inputs["Metallic"], "Baked metallic", True)
    normal = nodes.new("ShaderNodeTexImage")
    normal.image = bpy.data.images.load(str(directory / "normal.png"), check_existing=True)
    normal.image.colorspace_settings.name = "Non-Color"
    normal_map = nodes.new("ShaderNodeNormalMap")
    normal_map.inputs["Strength"].default_value = 1.0
    links.new(normal.outputs["Color"], normal_map.inputs["Color"])
    links.new(normal_map.outputs["Normal"], bsdf.inputs["Normal"])
    return material


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--only", type=int, choices=range(5))
    parser.add_argument("--atlas-root", type=Path, default=ROOT / "Assets/Resources/Weapons/Atlases")
    parser.add_argument("--output-root", type=Path, default=ROOT / "art/weapon-photorealism/blender/baked")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    atlas_root = args.atlas_root.resolve()
    output_root = args.output_root.resolve()
    output_root.mkdir(parents=True, exist_ok=True)
    records = []
    atlas_manifest = atlas_root / "manifest.json"
    atlas_manifest_hash = hashlib.sha256(atlas_manifest.read_bytes()).hexdigest() if atlas_manifest.is_file() else ""
    for index, slug in enumerate(SLUGS):
        if args.only is not None and index != args.only:
            continue
        source = ROOT / "art/weapon-photorealism/blender/evaluated" / f"Weapon{index}_{slug}.blend"
        bpy.ops.wm.open_mainfile(filepath=str(source))
        root = bpy.data.objects.get("DetailedWeapon")
        if root is None:
            raise RuntimeError(f"Missing DetailedWeapon in {source}")
        atlas = atlas_material(index, slug, atlas_root)
        for obj in descendants(root):
            original = list(obj.data.materials)
            if not original:
                obj.data.materials.append(atlas)
                continue
            for slot, material in enumerate(original):
                name = material.name.lower() if material else ""
                special = "glass" in name or "cyan" in name or "energy" in name
                obj.data.materials[slot] = material if special else atlas
        target = output_root / f"Weapon{index}_{slug}.blend"
        for image in bpy.data.images:
            if image.source == "FILE" and str(atlas_root) in image.filepath:
                image.filepath = bpy.path.relpath(image.filepath, start=str(target.parent))
        bpy.ops.wm.save_as_mainfile(filepath=str(target))
        records.append({"index": index, "slug": slug, "source": str(source.relative_to(ROOT)),
                        "baked_master": str(target.relative_to(ROOT)) if target.is_relative_to(ROOT) else str(target),
                        "atlas_sha256": atlas_manifest_hash})
        print(f"APPLIED_ATLAS Weapon{index}_{slug} -> {target}", flush=True)
    (output_root / "manifest.json").write_text(json.dumps(records, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
