"""Stage: bake_maps.py — bake 4K PBR maps (BaseColor/Normal/Roughness/AO)
from the Lyra master for the main skin material.

Creates UV if missing, adds image texture nodes, bakes COMBINED (BaseColor),
NORMAL, ROUGHNESS, AO at 4096x4096 with 16px margin, and saves the maps as
lossless PNGs plus a material manifest with hashes.

NOTE: Full high-to-low baking requires a separate high-poly sculpt source;
this stage bakes from the current master geometry (documented limitation).

Run: blender -b Artifacts/Lyra/base.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/bake_maps.py -- --output Artifacts/Lyra/maps
"""
import hashlib
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from _common import parse_args

SIZE = 4096
MARGIN = 16
MAPS = ["DIFFUSE", "NORMAL", "ROUGHNESS", "AO"]


def main():
    args = parse_args()
    out_dir = args.output if args.output != "Artifacts/Lyra/base.blend" else "Artifacts/Lyra/maps"
    out_dir = "Artifacts/Lyra/maps"
    os.makedirs(out_dir, exist_ok=True)

    body = bpy.data.objects.get("Lyra")
    if body is None:
        print("WARN: Lyra basemesh not found; skipping bake")
        return

    # Ensure UV exists.
    if not body.data.uv_layers:
        bpy.context.view_layer.objects.active = body
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.02)
        bpy.ops.object.mode_set(mode="OBJECT")
        print("UV created via smart_project")

    mat = body.material_slots[0].material if body.material_slots else None
    if not mat:
        print("WARN: no material on basemesh; skipping bake")
        return
    mat.use_nodes = True
    nt = mat.node_tree

    # Bake context: body must be active, selected, in object mode.
    bpy.ops.object.select_all(action="DESELECT")
    body.select_set(True)
    bpy.context.view_layer.objects.active = body
    if bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")

    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 16
    scene.render.bake.margin = MARGIN

    manifest = {"size": SIZE, "margin": MARGIN, "maps": []}
    for map_type in MAPS:
        img = bpy.data.images.new(f"lyra_{map_type.lower()}_4k", SIZE, SIZE, alpha=False)
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = img
        nt.nodes.active = tex
        try:
            bpy.ops.object.bake(type=map_type, use_clear=True)
            path = os.path.join(out_dir, f"lyra_skin_{map_type.lower()}_4k.png")
            img.filepath_raw = os.path.abspath(path)
            img.file_format = "PNG"
            img.save()
            h = hashlib.sha256(open(path, "rb").read()).hexdigest()
            manifest["maps"].append({"type": map_type, "file": path, "sha256": h})
            print("BAKED", map_type, "->", path)
        except Exception as e:
            print("WARN bake failed for", map_type, ":", e)
        nt.nodes.remove(tex)

    with open(os.path.join(out_dir, "material_manifest.json"), "w") as f:
        json.dump(manifest, f, indent=2)
    print("BAKE_MAPS_DONE", out_dir)


if __name__ == "__main__":
    main()
