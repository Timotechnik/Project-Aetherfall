"""Stage: build_details.py — ensure all detail assets (eyes, eyebrows,
eyelashes, tongue, teeth, hair, clothing) are attached to the basemesh.

Idempotent: skips assets already present. Opens base.blend, adds any missing
assets from the preset, saves.

Run: blender -b Artifacts/Lyra/base.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/build_details.py -- --preset Tools/LyraPipeline/presets/lyra.json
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
    AssetService = S["AssetService"]

    human = bpy.data.objects.get("Lyra")
    if human is None:
        raise RuntimeError("Lyra basemesh not found — run create_base.py first")

    app = preset["appearance"]
    existing = {o.name for o in bpy.data.objects}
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
        if any(atype.lower() in n.lower() or fname.split('.')[0] in n for n in existing):
            print("SKIP (already present):", atype)
            continue
        path = AssetService.find_asset_absolute_path(fname, asset_subdir=subdir)
        if path is None:
            print("WARN not found:", fname)
            continue
        HumanService.add_mhclo_asset(path, human, asset_type=atype,
                                     material_type=preset["material_type"])
        print("ADDED:", atype)

    bpy.ops.wm.save_mainfile()
    print("BUILD_DETAILS_DONE")


if __name__ == "__main__":
    main()
