"""Smoke test used by bootstrap.sh: enable MPFB2, create a human, save+reopen."""
import os
import sys

import addon_utils
import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from _common import enable_mpfb, get_services

enable_mpfb()
S = get_services()
human = S["HumanService"].create_human()
human.name = "SmokeTest"
bpy.ops.wm.save_as_mainfile(filepath="/tmp/lyra_smoke.blend", compress=True)
bpy.ops.wm.open_mainfile(filepath="/tmp/lyra_smoke.blend")
assert bpy.data.objects.get("SmokeTest") is not None
print("SMOKE_OK")
