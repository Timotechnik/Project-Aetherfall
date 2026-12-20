"""Stage: bake_maps.py — bake clean 4K PBR maps for Lyra's skin material.

Fixes the previous pure-black diffuse and dark AO bake bugs:
- Hides non-target objects (clothing, hair, eyes, teeth, tongue) during bake
  so they never cast black shadows onto the skin UV sheet.
- Keeps the 'Hide helpers' MASK modifier active (no HelperGeometry/JointCubes
  baked onto the skin!) while temporarily disabling clothing occlusion masks
  ('Delete.*') so the complete anatomical skin UV sheet is baked without holes.
- Bakes DIFFUSE with pass_filter={'COLOR'} (pure unlit sRGB albedo, never black).
- Bakes NORMAL (tangent-space, Non-Color), ROUGHNESS (Non-Color), AO (Non-Color).
- Packs Unity Built-in Standard Metallic/Smoothness map (R=G=B=0, A=1-Roughness).
- Writes material_manifest.json with SHA256, resolution, colorspace, channels,
  source, and license.

Run: blender -b Artifacts/Lyra/base_skinned.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/bake_maps.py -- --output Artifacts/Lyra/maps
"""
import hashlib
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import numpy as np
from _common import parse_args

SIZE = 4096
MARGIN = 16


def _sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def _image_stats(path):
    img = bpy.data.images.load(path, check_existing=False)
    arr = np.array(img.pixels[:], dtype=np.float32).reshape(-1, img.channels)
    rgb = arr[:, :3]
    stats = {
        "width": img.size[0],
        "height": img.size[1],
        "channels": img.channels,
        "min": round(float(rgb.min()), 4),
        "max": round(float(rgb.max()), 4),
        "mean": round(float(rgb.mean()), 4),
    }
    bpy.data.images.remove(img)
    return stats


def _bake_single(nt, name, map_type, colorspace, out_path, pass_filter=None, samples=16):
    scene = bpy.context.scene
    scene.cycles.samples = samples
    img = bpy.data.images.new(name, SIZE, SIZE, alpha=False)
    img.colorspace_settings.name = colorspace
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    nt.nodes.active = tex
    try:
        if map_type == "DIFFUSE":
            bpy.ops.object.bake(
                type="DIFFUSE",
                pass_filter=pass_filter or {"COLOR"},
                use_clear=True,
                margin=MARGIN,
            )
        elif map_type == "NORMAL":
            bpy.ops.object.bake(
                type="NORMAL",
                normal_space="TANGENT",
                use_clear=True,
                margin=MARGIN,
            )
        else:
            bpy.ops.object.bake(
                type=map_type,
                use_clear=True,
                margin=MARGIN,
            )
        img.filepath_raw = os.path.abspath(out_path)
        img.file_format = "PNG"
        img.save_render(filepath=os.path.abspath(out_path)) if False else img.save()
    finally:
        nt.nodes.remove(tex)
        bpy.data.images.remove(img)


def _pack_metallic_smoothness(roughness_path, out_path):
    """Pack Unity Built-in Standard _MetallicGlossMap (linear):
    R=0 (dielectric skin), G=0, B=0, A=1-Roughness (Smoothness)."""
    r_img = bpy.data.images.load(roughness_path, check_existing=False)
    w, h = r_img.size[0], r_img.size[1]
    ch = r_img.channels
    r_arr = np.array(r_img.pixels[:], dtype=np.float32).reshape(h, w, ch)
    rough = np.clip(r_arr[:, :, 0], 0.0, 1.0)
    smooth = 1.0 - rough
    bpy.data.images.remove(r_img)

    out_arr = np.zeros((h, w, 4), dtype=np.float32)
    out_arr[:, :, 3] = smooth

    out_img = bpy.data.images.new("lyra_skin_metallic_smoothness_4k", w, h, alpha=True)
    out_img.colorspace_settings.name = "Non-Color"
    out_img.pixels.foreach_set(out_arr.ravel())
    out_img.filepath_raw = os.path.abspath(out_path)
    out_img.file_format = "PNG"
    out_img.save()
    bpy.data.images.remove(out_img)


def main():
    args = parse_args()
    out_dir = (
        args.output
        if args.output and not args.output.endswith(".blend")
        else "Artifacts/Lyra/maps"
    )
    os.makedirs(out_dir, exist_ok=True)

    body = bpy.data.objects.get("Lyra")
    if body is None:
        raise RuntimeError("Lyra basemesh not found")

    if not body.data.uv_layers:
        raise RuntimeError("Lyra basemesh has no UV layer")

    mat = body.material_slots[0].material if body.material_slots else None
    if not mat or not mat.use_nodes:
        raise RuntimeError("Lyra basemesh has no node-based material")
    nt = mat.node_tree

    # Ensure skin Principled BSDF has realistic matte-satin roughness (0.58)
    # and clean unlinked alpha during bake.
    bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf:
        if not bsdf.inputs["Roughness"].is_linked:
            bsdf.inputs["Roughness"].default_value = 0.58
        if not bsdf.inputs["Metallic"].is_linked:
            bsdf.inputs["Metallic"].default_value = 0.0

    # Temporarily hide all other objects from render/bake so clothing/hair/eyes
    # do not cast black shadows onto the skin UV sheet.
    saved_hide = {}
    for obj in bpy.data.objects:
        if obj != body:
            saved_hide[obj.name] = obj.hide_render
            obj.hide_render = True

    # Ensure 'Hide helpers' MASK modifier is active, and temporarily disable
    # 'Delete.*' clothing occlusion masks so the full skin sheet bakes cleanly.
    saved_masks = {}
    for mod in body.modifiers:
        if mod.type == "MASK":
            saved_masks[mod.name] = (mod.show_render, mod.show_viewport)
            if mod.name.startswith("Delete."):
                mod.show_render = False
                mod.show_viewport = False
            else:
                mod.show_render = True
                mod.show_viewport = True

    # Select body only in Object Mode.
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    if bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.use_denoising = False
    scene.render.bake.margin = MARGIN
    scene.render.bake.margin_type = "EXTEND"
    scene.render.bake.use_selected_to_active = False

    # Use Neutral/Standard view transform and raw linear saving for data maps.
    saved_vt = scene.view_settings.view_transform
    scene.view_settings.view_transform = "Raw"

    jobs = [
        ("DIFFUSE", "lyra_skin_diffuse_4k.png", "sRGB", {"COLOR"}, 4, "BaseColor (sRGB, unlit albedo)"),
        ("NORMAL", "lyra_skin_normal_4k.png", "Non-Color", None, 4, "Tangent-space Normal (MikkTSpace, linear)"),
        ("ROUGHNESS", "lyra_skin_roughness_4k.png", "Non-Color", None, 4, "Roughness (linear)"),
        ("AO", "lyra_skin_ao_4k.png", "Non-Color", None, 16, "Ambient Occlusion (linear, helpers excluded)"),
    ]

    manifest = {
        "schema": "aetherfall.lyra-material-manifest/v1",
        "size": SIZE,
        "margin": MARGIN,
        "source": "MPFB2 young_caucasian_female system skin (CC0-1.0)",
        "unity_shader": "Standard",
        "unity_sss_note": "Built-in Standard shader approximates skin without Cycles SSS; documented parity gap.",
        "maps": [],
    }

    try:
        for map_type, fname, cs, pf, spp, desc in jobs:
            path = os.path.join(out_dir, fname)
            _bake_single(nt, f"lyra_{map_type.lower()}_4k", map_type, cs, path, pass_filter=pf, samples=spp)
            stats = _image_stats(path)
            if stats["max"] <= 0.001:
                raise RuntimeError(f"Baked map {fname} is completely black! stats={stats}")
            manifest["maps"].append({
                "type": map_type,
                "file": fname,
                "colorspace": cs,
                "description": desc,
                "sha256": _sha256(path),
                **stats,
            })
            print(f"BAKED {map_type} -> {path} mean={stats['mean']} min={stats['min']} max={stats['max']}")

        ms_fname = "lyra_skin_metallic_smoothness_4k.png"
        ms_path = os.path.join(out_dir, ms_fname)
        _pack_metallic_smoothness(os.path.join(out_dir, "lyra_skin_roughness_4k.png"), ms_path)
        ms_stats = _image_stats(ms_path)
        manifest["maps"].append({
            "type": "METALLIC_SMOOTHNESS",
            "file": ms_fname,
            "colorspace": "Non-Color",
            "description": "Unity Standard _MetallicGlossMap (R=Metallic=0, A=Smoothness=1-Roughness)",
            "sha256": _sha256(ms_path),
            **ms_stats,
        })
        print(f"PACKED METALLIC_SMOOTHNESS -> {ms_path}")
    finally:
        scene.view_settings.view_transform = saved_vt
        for name, hr in saved_hide.items():
            if name in bpy.data.objects:
                bpy.data.objects[name].hide_render = hr
        for name, (sr, sv) in saved_masks.items():
            mod = body.modifiers.get(name)
            if mod:
                mod.show_render = sr
                mod.show_viewport = sv

    manifest_path = os.path.join(out_dir, "material_manifest.json")
    with open(manifest_path, "w") as f:
        json.dump(manifest, f, indent=2)
    print("BAKE_MAPS_DONE", os.path.abspath(out_dir))


if __name__ == "__main__":
    main()
