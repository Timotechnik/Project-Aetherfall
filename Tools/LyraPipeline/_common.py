"""Shared helpers for the Lyra MPFB2 pipeline. Enables the MPFB2 extension,
configures the system asset root, and exposes the MPFB services."""
import importlib
import os
import sys

import addon_utils
import bpy

MPFB_EXT = "bl_ext.user_default.mpfb"
ASSET_ROOT = os.environ.get("LYRA_ASSET_ROOT", "/tmp/mpfb/system_assets")


def enable_mpfb():
    addon_utils.enable(MPFB_EXT, default_set=True, persistent=True)
    # Configure the system asset root and refresh LocationService.
    prefs = bpy.context.preferences.addons[MPFB_EXT].preferences
    prefs.mpfb_second_root = ASSET_ROOT
    LS = service("locationservice", "LocationService")
    LS._check_set_second_root()
    return LS.get_second_root()


def service(module_suffix, class_name, category="services"):
    for amod in list(sys.modules):
        if amod.endswith(f"mpfb.{category}.{module_suffix}"):
            return getattr(importlib.import_module(amod), class_name)
    mod = importlib.import_module(f"bl_ext.user_default.mpfb.{category}.{module_suffix}")
    return getattr(mod, class_name)


def get_services():
    return {
        "HumanService": service("humanservice", "HumanService"),
        "TargetService": service("targetservice", "TargetService"),
        "AssetService": service("assetservice", "AssetService"),
        "ExportService": service("exportservice", "ExportService"),
        "ObjectService": service("objectservice", "ObjectService"),
        "HumanObjectProperties": service("objectproperties", "HumanObjectProperties", category="entities"),
    }


def parse_args():
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument("--preset", default="Tools/LyraPipeline/presets/lyra.json")
    parser.add_argument("--output", default="Artifacts/Lyra/base.blend")
    parser.add_argument("--fbx", default="Artifacts/Lyra/Lyra.fbx")
    parser.add_argument("--resolution", type=int, default=960)
    parser.add_argument("--samples", type=int, default=32)
    parser.add_argument("--levels", type=int, default=1)
    parser.add_argument("--limit-surface", type=int, default=1)
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return parser.parse_args(argv)
