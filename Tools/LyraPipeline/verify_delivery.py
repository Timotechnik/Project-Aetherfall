"""Stage: verify_delivery.py — final delivery verification for the Lyra
MPFB2 pipeline. Checks that all required artifacts exist and are non-empty,
and writes a delivery report with hashes.

Run: python3 Tools/LyraPipeline/verify_delivery.py
"""
import hashlib
import json
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ARTIFACTS = os.path.join(ROOT, "Artifacts", "Lyra")

REQUIRED = [
    "base.blend",
    "Lyra.fbx",
    "base_validate.json",
]
OPTIONAL = [
    "renders_preview",
    "renders_4k",
    "maps",
]


def sha(p):
    return hashlib.sha256(open(p, "rb").read()).hexdigest()


def main():
    report = {"artifacts": [], "failures": 0}
    for name in REQUIRED:
        p = os.path.join(ARTIFACTS, name)
        ok = os.path.exists(p) and os.path.getsize(p) > 0
        entry = {"name": name, "exists": ok,
                 "size": os.path.getsize(p) if ok else 0,
                 "sha256": sha(p) if ok else None}
        report["artifacts"].append(entry)
        print(("PASS" if ok else "FAIL"), name, entry["size"], "bytes")
        if not ok:
            report["failures"] += 1
    for name in OPTIONAL:
        p = os.path.join(ARTIFACTS, name)
        print("INFO", name, "present" if os.path.exists(p) else "missing (optional)")

    out = os.path.join(ARTIFACTS, "delivery_report.json")
    with open(out, "w") as f:
        json.dump(report, f, indent=2)
    print("VERIFY_DELIVERY_DONE failures:", report["failures"])
    sys.exit(1 if report["failures"] else 0)


if __name__ == "__main__":
    main()
