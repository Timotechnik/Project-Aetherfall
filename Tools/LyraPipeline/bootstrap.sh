#!/usr/bin/env bash
# Lyra MPFB2 pipeline bootstrap: installs MPFB2 extension + system assets
# (CC0) if missing, verifies hashes, and runs a smoke test.
set -euo pipefail

BLENDER="${BLENDER:-/home/developer/.local/opt/blender-4.3.2-linux-x64/blender}"
MPFB_VERSION="2.0.18"
MPFB_SHA="2909fdf3de140d7ba13b024f3316e8c9862b312d80b39469dfeaba25af30d1c8"
ASSETS_SHA="b542127a8e25547c7c29c19f2d1d2adb9a664c80396ecd694095dbc8028a0107"
EXT_DIR="$HOME/.config/blender/4.3/extensions/user_default/mpfb"
ASSET_DIR="${LYRA_ASSET_ROOT:-/tmp/mpfb/system_assets}"

echo "== LyraPipeline bootstrap =="

if [ ! -d "$EXT_DIR" ]; then
  echo "Installing MPFB2 $MPFB_VERSION ..."
  mkdir -p /tmp/mpfb
  curl -sL "https://github.com/makehumancommunity/mpfb2/archive/refs/tags/v${MPFB_VERSION}.tar.gz" -o /tmp/mpfb/mpfb2.tar.gz
  echo "$MPFB_SHA  /tmp/mpfb/mpfb2.tar.gz" | sha256sum -c -
  tar xzf /tmp/mpfb/mpfb2.tar.gz -C /tmp/mpfb
  mkdir -p "$HOME/.config/blender/4.3/extensions/user_default/mpfb"
  cp -r /tmp/mpfb/mpfb2-${MPFB_VERSION}/src/mpfb/* "$EXT_DIR/"
fi

if [ ! -d "$ASSET_DIR" ]; then
  echo "Installing makehuman_system_assets (CC0) ..."
  mkdir -p /tmp/mpfb
  curl -sL "https://files.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip" -o /tmp/mpfb/system_assets.zip
  echo "$ASSETS_SHA  /tmp/mpfb/system_assets.zip" | sha256sum -c -
  unzip -q /tmp/mpfb/system_assets.zip -d /tmp/mpfb/system_assets
fi

echo "Running MPFB smoke test ..."
"$BLENDER" -b --python-exit-code 1 --python "$(dirname "$0")/_smoke.py"
echo "Bootstrap OK."
