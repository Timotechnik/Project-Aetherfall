"""Stage 1: create_base.py — MPFB2 basemesh + Lyra identity morphs + assets + rig.

Creates an anatomical human via MPFB2 HumanService, applies Lyra identity
morphs from the preset, adds eyes/hair/teeth/tongue/clothing assets, adds the
game_engine rig, and saves the editable master .blend.

Run: blender -b --python-exit-code 1 --python Tools/LyraPipeline/create_base.py -- \
       --preset Tools/LyraPipeline/presets/lyra.json --output Artifacts/Lyra/base.blend
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from _common import enable_mpfb, get_services, parse_args


def main():
    args = parse_args()
    preset = json.load(open(args.preset))
    enable_mpfb()
    S = get_services()
    HumanService = S["HumanService"]
    TargetService = S["TargetService"]
    AssetService = S["AssetService"]
    Props = S["HumanObjectProperties"]

    # Reset scene.
    bpy.ops.wm.read_factory_settings(use_empty=True)

    # 1. Create the anatomical basemesh.
    human = HumanService.create_human()
    human.name = "Lyra"
    ident = preset["identity"]
    valid_keys = set(Props.get_keys())
    for key, val in ident.items():
        if key in valid_keys:
            Props.set_value(key, float(val), entity_reference=human)
        elif key != "note":
            print("WARN skipping unknown morph key:", key)
    TargetService.reapply_macro_details(human)
    print("BASEMESH verts:", sum(len(o.data.vertices) for o in human.children if o.type == 'MESH')
          if human.children else "n/a (human is mesh)")

    # 2. Skin.
    app = preset["appearance"]
    skin_path = AssetService.find_asset_absolute_path(f"{app['skin']}.mhmat", asset_subdir="skins")
    if skin_path:
        HumanService.set_character_skin(skin_path, human, skin_type=preset["material_type"])
        print("SKIN set:", skin_path)
    else:
        print("WARN skin not found:", app["skin"])

    # 3. Assets: eyes, eyebrows, eyelashes, tongue, teeth, hair, clothing.
    assets = [
        ("eyes", f"{app['eyes']}.mhclo", "Eyes"),
        ("eyebrows", f"{app['eyebrows']}.mhclo", "Eyebrows"),
        ("eyelashes", f"{app['eyelashes']}.mhclo", "Eyelashes"),
        ("tongue", f"{app['tongue']}.mhclo", "Tongue"),
        ("teeth", f"{app['teeth']}.mhclo", "Teeth"),
        ("hair", f"{app['hair_style']}.mhclo", "Hair"),
        ("clothes", f"{app['clothing']}.mhclo", "Clothes"),
    ]
    for subdir, fname, atype in assets:
        path = AssetService.find_asset_absolute_path(fname, asset_subdir=subdir)
        if path is None:
            print(f"WARN {atype} not found: {fname}")
            continue
        HumanService.add_mhclo_asset(path, human, asset_type=atype,
                                     material_type=preset["material_type"])
        print("ASSET added:", atype, fname)

    # 4. Rig.
    HumanService.add_builtin_rig(human, preset["rig"])
    print("RIG added:", preset["rig"])

    # Save master.
    os.makedirs(os.path.dirname(args.output), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.output), compress=True)
    print("CREATE_BASE_DONE", os.path.abspath(args.output))


if __name__ == "__main__":
    main()
