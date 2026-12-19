#!/usr/bin/env sh
set -eu

ROOT=$(CDPATH= cd -- "$(dirname -- "$0")/.." && pwd)
VENV="${ROOT}/.venv-ground"

python3 -m venv "$VENV"
"$VENV/bin/python" -m pip install --upgrade pip
"$VENV/bin/python" -m pip install -r "$ROOT/Tools/requirements-ground.txt"
printf 'Ground tools installed. Activate with: . %s/bin/activate\n' "$VENV"
