"""Stage: shape_character.py — apply additional parametric shaping to the
MPFB basemesh (shoulders, hips, face, hands) on top of create_base.py.

Opens the base.blend, applies additional HumanObjectProperties macro/morph
values from the preset, and saves. Idempotent: safe to re-run.

Run: blender -b Artifacts/Lyra/base.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/shape_character.py -- --preset Tools/LyraPipeline/presets/lyra.json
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
    Props = S["HumanObjectProperties"]
    TargetService = S["TargetService"]

    human = bpy.data.objects.get("Lyra")
    if human is None:
        raise RuntimeError("Lyra basemesh not found — run create_base.py first")

    # Re-apply identity morphs (idempotent) and reapply macro details.
    ident = preset["identity"]
    valid = set(Props.get_keys())
    for key, val in ident.items():
        if key in valid:
            Props.set_value(key, float(val), entity_reference=human)
    TargetService.reapply_macro_details(human)

    bpy.ops.wm.save_mainfile()
    print("SHAPE_CHARACTER_DONE")


if __name__ == "__main__":
    main()
