"""Prepare production ground assets and verify them before Unity import."""
import argparse
import subprocess
import sys
from pathlib import Path
import hashlib
import json
import bake_ground_offline as ground

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=Path(__file__).resolve().parents[1] / "Assets/Resources")
    args = parser.parse_args()
    subprocess.run([sys.executable, str(Path(__file__).with_name("test_ground_offline.py"))], check=True)
    ground.validate()
    ground.bake(args.output, 4096)
    ground.verify_outputs(args.output, 4096)
    files = {}
    for name in ground.PACKS:
        path = args.output / (name + ".png")
        with path.open("rb") as stream:
            digest = hashlib.file_digest(stream, "sha256").hexdigest()
        files[path.name] = {"sha256": digest, "bytes": path.stat().st_size}
    report = {"resolution": 4096, "offline_texture_checks": "PASS", "unity_acceptance": "NOT_RUN", "files": files}
    print(json.dumps(report, indent=2))

if __name__ == "__main__":
    main()
