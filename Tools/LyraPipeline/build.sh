#!/usr/bin/env bash
# Lyra MPFB2 pipeline build: runs all stages in sequence with explicit args.
# Usage: ./build.sh [--skip-render] [--resolution 3840] [--samples 128]
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
BLENDER="${BLENDER:-/home/developer/.local/opt/blender-4.3.2-linux-x64/blender}"
PRESET="$HERE/presets/lyra.json"
ARTIFACTS="$ROOT/Artifacts/Lyra"
RESOLUTION="3840"
SAMPLES="128"
SKIP_RENDER=0

for arg in "$@"; do
  case "$arg" in
    --skip-render) SKIP_RENDER=1 ;;
    --resolution) RESOLUTION="$2" ;;
    --samples) SAMPLES="$2" ;;
  esac
done
# Fix flag value parsing for --resolution/--samples.
while [[ $# -gt 0 ]]; do
  case "$1" in
    --resolution) RESOLUTION="$2"; shift 2 ;;
    --samples) SAMPLES="$2"; shift 2 ;;
    *) shift ;;
  esac
done

mkdir -p "$ARTIFACTS"

echo "== Stage 1: create_base (MPFB basemesh + assets + rig) =="
"$BLENDER" -b --python-exit-code 1 --python "$HERE/create_base.py" -- \
  --preset "$PRESET" --output "$ARTIFACTS/base.blend"

echo "== Stage 2: validate_master =="
"$BLENDER" -b "$ARTIFACTS/base.blend" --python-exit-code 1 --python "$HERE/validate_master.py"

echo "== Stage 3: export_fbx =="
"$BLENDER" -b "$ARTIFACTS/base.blend" --python-exit-code 1 --python "$HERE/export_fbx.py" -- \
  --fbx "$ARTIFACTS/Lyra.fbx"

if [ "$SKIP_RENDER" -eq 0 ]; then
  echo "== Stage 4: render_compare (preview) =="
  "$BLENDER" -b "$ARTIFACTS/base.blend" --python-exit-code 1 --python "$HERE/render_compare.py" -- \
    --resolution 960 --samples 16 --output "$ARTIFACTS/renders_preview"
  echo "== Stage 4b: render_compare (4K) =="
  "$BLENDER" -b "$ARTIFACTS/base.blend" --python-exit-code 1 --python "$HERE/render_compare.py" -- \
    --resolution "$RESOLUTION" --samples "$SAMPLES" --output "$ARTIFACTS/renders_4k"
fi

echo "BUILD_DONE artifacts in $ARTIFACTS"
