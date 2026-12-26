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

while [[ $# -gt 0 ]]; do
  case "$1" in
    --skip-render) SKIP_RENDER=1; shift ;;
    --resolution) RESOLUTION="$2"; shift 2 ;;
    --samples) SAMPLES="$2"; shift 2 ;;
    *) echo "Unknown argument: $1" >&2; exit 2 ;;
  esac
done

mkdir -p "$ARTIFACTS"

echo "== Stage 1: create_base (MPFB basemesh + assets + rig) =="
"$BLENDER" -b --python-exit-code 1 --python "$HERE/create_base.py" -- \
  --preset "$PRESET" --output "$ARTIFACTS/base.blend"

echo "== Stage 2: rename_bones (contract bone mapping) =="
"$BLENDER" -b "$ARTIFACTS/base.blend" --python-exit-code 1 --python "$HERE/rename_bones.py" -- \
  --output "$ARTIFACTS/base_renamed.blend"

echo "== Stage 3: add_face_blendshapes (contract facial blendshapes) =="
"$BLENDER" -b "$ARTIFACTS/base_renamed.blend" --python-exit-code 1 --python "$HERE/add_face_blendshapes.py" -- \
  --output "$ARTIFACTS/base_face.blend"

echo "== Stage 4: skin_assets (clean anatomical skinning) =="
"$BLENDER" -b "$ARTIFACTS/base_face.blend" --python-exit-code 1 --python "$HERE/skin_assets.py" -- \
  --output "$ARTIFACTS/base_skinned.blend"

echo "== Stage 4b: fix_garment_clearance (zero collar/sleeve/hem poke-through) =="
"$BLENDER" -b "$ARTIFACTS/base_skinned.blend" --python-exit-code 1 --python "$HERE/fix_garment_clearance.py" -- \
  --output "$ARTIFACTS/base_skinned.blend"

echo "== Stage 4c: subdivide_master (high-res body, shape keys preserved) =="
"$BLENDER" -b "$ARTIFACTS/base_skinned.blend" --python-exit-code 1 --python "$HERE/subdivide_master.py" -- \
  --output "$ARTIFACTS/base_highres.blend" --levels 1

echo "== Stage 4d: refine_hair (geometric strands) =="
"$BLENDER" -b "$ARTIFACTS/base_highres.blend" --python-exit-code 1 --python "$HERE/refine_hair.py" -- \
  --output "$ARTIFACTS/base_refined.blend"

echo "== Stage 4e: refine_anatomy (structural face/body fields) =="
"$BLENDER" -b "$ARTIFACTS/base_refined.blend" --python-exit-code 1 --python "$HERE/refine_anatomy.py" -- \
  --output "$ARTIFACTS/base_refined_face.blend"

echo "== Stage 4e2: refine_face (eyelid rims + geometric lashes + nails) =="
"$BLENDER" -b "$ARTIFACTS/base_refined_face.blend" --python-exit-code 1 --python "$HERE/refine_face.py" -- \
  --output "$ARTIFACTS/base_refined_face.blend"

echo "== Stage 4f: retopo_garment (quad retopology) =="
"$BLENDER" -b "$ARTIFACTS/base_refined_face.blend" --python-exit-code 1 --python "$HERE/retopo_garment.py" -- \
  --output "$ARTIFACTS/base_refined_retopo.blend"

echo "== Stage 4f2: detail_garment (geometric folds + seams) =="
"$BLENDER" -b "$ARTIFACTS/base_refined_retopo.blend" --python-exit-code 1 --python "$HERE/detail_garment.py" -- \
  --output "$ARTIFACTS/base_refined_retopo.blend"

echo "== Stage 4g: fix_garment_clearance (retopo garment) =="
"$BLENDER" -b "$ARTIFACTS/base_refined_retopo.blend" --python-exit-code 1 --python "$HERE/fix_garment_clearance.py" -- \
  --output "$ARTIFACTS/base_refined_retopo.blend"

echo "== Stage 5: validate_master =="
"$BLENDER" -b "$ARTIFACTS/base_refined_retopo.blend" --python-exit-code 1 --python "$HERE/validate_master.py"

echo "== Stage 6: bake_maps (4K PBR skin maps) =="
"$BLENDER" -b "$ARTIFACTS/base_skinned.blend" --python-exit-code 1 --python "$HERE/bake_maps.py" -- \
  --output "$ARTIFACTS/maps"

echo "== Stage 6b: enhance_materials (pores, strand detail, eye green, weave) =="
python3 "$HERE/enhance_materials.py"

echo "== Stage 7: export_fbx (clean runtime FBX without helpers) =="
"$BLENDER" -b "$ARTIFACTS/base_refined_retopo.blend" --python-exit-code 1 --python "$HERE/export_fbx.py" -- \
  --fbx "$ARTIFACTS/LyraMpfb.fbx"

if [ "$SKIP_RENDER" -eq 0 ]; then
  echo "== Stage 8: render_compare (preview) =="
  "$BLENDER" -b "$ARTIFACTS/base_refined_retopo.blend" --python-exit-code 1 --python "$HERE/render_compare.py" -- \
    --resolution 960 --samples 16 --output "$ARTIFACTS/renders_preview"
  echo "== Stage 8b: render_compare (4K) =="
  "$BLENDER" -b "$ARTIFACTS/base_refined_retopo.blend" --python-exit-code 1 --python "$HERE/render_compare.py" -- \
    --resolution "$RESOLUTION" --samples "$SAMPLES" --output "$ARTIFACTS/renders_4k"
fi

echo "BUILD_DONE artifacts in $ARTIFACTS"
