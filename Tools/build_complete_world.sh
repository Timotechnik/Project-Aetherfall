#!/usr/bin/env bash
# One pinned source checkout, a real MainWorld render, optionally a signed test APK.
set -euo pipefail
cd "$(dirname "$0")/.."
ROOT="$PWD"
case "${1:---preview-only}" in
  --preview-only) ANDROID=0 ;;
  --android) ANDROID=1 ;;
  *) echo "Usage: bash Tools/build_complete_world.sh [--preview-only|--android]" >&2; exit 2 ;;
esac
[[ $# -le 1 ]] || exit 2
if [[ -n "$(git status --porcelain --untracked-files=no)" ]]; then
  echo "Use a clean committed source checkout so the evidence pins the actual code." >&2; exit 2
fi
VERSION="$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)"
UNITY="${UNITY_EDITOR:-$HOME/Unity/Hub/Editor/$VERSION/Editor/Unity}"
if [[ ! -x "$UNITY" ]]; then
  echo "Unity $VERSION is unavailable: $UNITY (set UNITY_EDITOR)." >&2; exit 2
fi
command -v xvfb-run >/dev/null || { echo "xvfb-run is required for real rendering." >&2; exit 2; }
command -v timeout >/dev/null || { echo "timeout is required." >&2; exit 2; }
if (( ANDROID )); then
  # Use the existing vetted signing gate. Never print or create substitute keys.
  [[ -n "${AETHERFALL_TEST_KEYSTORE_B64:-}" && -n "${AETHERFALL_TEST_KEYSTORE_PASSWORD:-}" ]] || {
    echo "The existing test signing credentials must be configured for --android." >&2; exit 2; }
fi
export AETHERFALL_CAPTURE_COMMIT="$(git rev-parse HEAD)"
OUT="$ROOT/build/world-preview/$AETHERFALL_CAPTURE_COMMIT"
export AETHERFALL_CAPTURE_DIRECTORY="$OUT"
mkdir -p "$OUT"
rm -f "$OUT/complete-world-preview.json" "$OUT/SHA256SUMS"
python3 Tools/verify_ground_assets.py
python3 Tools/generate_voices.py
python3 Tools/generate_voices.py --verify
# No -quit or -nographics: the editor gate enters play mode and exits only
# after the real world audit and GPU/software-rendered 4K screenshots finish.
timeout "${AETHERFALL_PREVIEW_TIMEOUT:-90m}" xvfb-run -a -s "-screen 0 1920x1080x24" \
    "$UNITY" -batchmode -projectPath "$ROOT" -force-glcore \
    -executeMethod Aetherfall.Editor.ProjectBuilder.CaptureCompleteWorld -logFile - \
    2>&1 | tee "$OUT/unity-preview.log"
python3 Tools/verify_complete_world_preview.py "$OUT" --commit "$AETHERFALL_CAPTURE_COMMIT"
(cd "$OUT" && sha256sum -c SHA256SUMS)
if (( ANDROID )); then
  timeout "${AETHERFALL_BUILD_TIMEOUT:-90m}" xvfb-run -a -s "-screen 0 1920x1080x24" \
      "$UNITY" -batchmode -quit -projectPath "$ROOT" -buildTarget Android \
      -executeMethod Aetherfall.Editor.ProjectBuilder.BuildFromCI -logFile - \
      2>&1 | tee "$OUT/unity-android.log"
  python3 Tools/sign_test_apk.py build/Android/ProjectAetherfall.apk
  cp build/Android/ProjectAetherfall.apk "$OUT/"
  (cd "$OUT" && sha256sum ProjectAetherfall.apk >> SHA256SUMS && sha256sum -c SHA256SUMS)
fi
echo "Verified source-pinned test output: $OUT"
echo "Visual owner review and actual device FPS/playthrough remain separate."
