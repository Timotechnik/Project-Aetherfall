#!/usr/bin/env python3
"""Generate and verify a CycloneDX inventory for declared and observed tools."""

import argparse
import hashlib
import json
from pathlib import Path
import re
import uuid


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "docs/SOFTWARE_BOM.cdx.json"
SNAPSHOT = "2026-12-18T00:00:00.000Z"
JDK_CACERTS_SHA256 = "dd739c984153ccdf85cd761486d197b06c257142bb3be199358c93a189379f4d"
JDK_BLOCKED_CERTS_SHA256 = "2596bb6dda83c66d96c5a252d7b2ae1f24cc1ae3f1890223b4f3591a8d52bf10"
JDK_EMSIGN_ROOT_G1_SHA256 = "40f6af0346a99aa1cd1d555a4e9cce62c7f9634603ee406615833dc8c8d00367"


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def component(name, version, kind, scope, source, evidence_hash, status, license_name=None, license_url=None):
    safe = re.sub(r"[^A-Za-z0-9._:@+-]", "-", f"{name}:{version}")
    result = {
        "type": kind,
        "bom-ref": f"urn:aetherfall:component:{safe}",
        "name": name,
        "version": version,
        "scope": scope,
        "properties": [
            {"name": "aetherfall:evidence-source", "value": source},
            {"name": "aetherfall:evidence-sha256", "value": evidence_hash},
            {"name": "aetherfall:verification-status", "value": status},
        ],
    }
    if license_name:
        entry = {"name": license_name}
        if license_url:
            entry["url"] = license_url
        result["licenses"] = [{"license": entry}]
    return result


def build_bom():
    lock_path = ROOT / "Packages/packages-lock.json"
    manifest_path = ROOT / "Packages/manifest.json"
    project_version_path = ROOT / "ProjectSettings/ProjectVersion.txt"
    build_workflow = ROOT / ".github/workflows/build.yml"
    static_workflow = ROOT / ".github/workflows/static-checks.yml"
    voice_workflow = ROOT / ".github/workflows/voice-audit.yml"
    lock_hash = sha256(lock_path)
    manifest_hash = sha256(manifest_path)
    project_version_hash = sha256(project_version_path)
    build_hash = sha256(build_workflow)
    static_hash = sha256(static_workflow)
    voice_hash = sha256(voice_workflow)

    project_version = re.search(
        r"^m_EditorVersion:\s*(\S+)", project_version_path.read_text(encoding="utf-8"), re.MULTILINE
    ).group(1)
    packages = json.loads(lock_path.read_text(encoding="utf-8"))["dependencies"]
    components = []
    for name, metadata in sorted(packages.items()):
        version = metadata["version"]
        source = metadata.get("source", "unknown")
        direct = metadata.get("depth", 0) == 0
        license_name = "Unity Companion License" if name == "com.unity.inputsystem" else None
        license_url = "https://unity3d.com/legal/licenses/unity_companion_license" if license_name else None
        status = ("Official Unity package license identified; Engine/notice obligations require owner review"
                  if license_name else "Unity built-in package; Engine license/notice obligations require owner review")
        components.append(component(
            name, version, "library" if source == "registry" else "framework",
            "required" if direct or source == "builtin" else "optional",
            f"Packages/packages-lock.json (source={source}, depth={metadata.get('depth')})",
            lock_hash, status, license_name, license_url,
        ))

    components.extend([
        component("Unity Editor and Runtime", project_version, "framework", "required",
                  "ProjectSettings/ProjectVersion.txt", project_version_hash,
                  "Editor line exceeds Unity 6000.3.27f2 fixes; Unity license remains applicable"),
        component("Android SDK Platform", "API 37", "framework", "required",
                  "Existing APK manifest and local Unity Android SDK", "e42fc34f328125cdb8f5e121fa6525aeeb794df944e9b8eaddab959451fdb3ab",
                  "Local SDK includes API 37; GameCI image identity not measured"),
        component("Android Build Tools", "36.0.0", "application", "required",
                  "Local Unity Android SDK; aapt/apksigner/zipalign inspection", project_version_hash,
                  "Observed locally; CI image build-tools version is not verified"),
        component("Android NDK", "27.2.12479018", "application", "required",
                  "Local Unity Android NDK source.properties", project_version_hash,
                  "Observed locally; CI image NDK version is not verified"),
        component("Eclipse Adoptium OpenJDK", "17.0.21.1+2", "application", "required",
                  "Local Unity AndroidPlayer OpenJDK release metadata", JDK_CACERTS_SHA256,
                  "Truststore matches Adoptium note: G2/G3/AAA absent; G1 intentionally retained and not implicated. No test-host validation; CI JDK unknown"),
        component("OpenJDK blocked.certs", "local bundle", "file", "required",
                  "Local Unity AndroidPlayer OpenJDK lib/security/blocked.certs", JDK_BLOCKED_CERTS_SHA256,
                  f"Present; G1 SHA-256 {JDK_EMSIGN_ROOT_G1_SHA256} is retained by Adoptium and not alone evidence of exposure"),
        component("GitHub-hosted runner", "ubuntu-24.04 (mutable label)", "operating-system", "required",
                  ".github/workflows/*.yml", sha256(static_workflow),
                  "OS family pinned; image digest and system package revisions are not pinned"),
        component("GitHub Action actions/checkout", "de0fac2e4500dabe0009e67214ff5f5447ce83dd", "application", "required",
                  ".github/workflows/*.yml", sha256(voice_workflow),
                  "Full commit pinned; build-only, not bundled"),
        component("GitHub Action game-ci/unity-builder", "1d4ee0697f193f54668e98961d79907911f4b4f2", "application", "required",
                  ".github/workflows/build.yml", build_hash,
                  "Full commit pinned; Docker image digest and bundled JDK are unverified, Android build gated"),
        component("Python 3", "Ubuntu runner managed (un-pinned)", "application", "required",
                  ".github/workflows/*.yml (python3)", sha256(static_workflow),
                  "Standard-library scripts only; runner patch version is not pinned"),
        component("eSpeak NG / eSpeak", "Ubuntu APT (un-pinned)", "application", "optional",
                  ".github/workflows/build.yml and voice-audit.yml", build_hash,
                  "Build-only; exact package/voice data versions and audio rights are unverified"),
        component("FFmpeg", "Ubuntu APT (un-pinned)", "application", "optional",
                  ".github/workflows/build.yml and voice-audit.yml", build_hash,
                  "Build-only; exact package/build options and generated audio rights are unverified"),
    ])

    project_ref = "urn:aetherfall:project:Project-Aetherfall:1.0.0"
    seed = lock_hash + project_version_hash + build_hash + static_hash + voice_hash + manifest_hash
    serial = uuid.uuid5(uuid.NAMESPACE_URL, "urn:aetherfall:sbom:" + seed)
    return {
        "bomFormat": "CycloneDX",
        "specVersion": "1.6",
        "serialNumber": f"urn:uuid:{serial}",
        "version": 1,
        "metadata": {
            "timestamp": SNAPSHOT,
            "tools": [{"vendor": "Project Aetherfall", "name": "update_software_bom.py", "version": "1"}],
            "component": {
                "type": "application", "bom-ref": project_ref,
                "name": "Project Aetherfall", "version": "1.0.0",
            },
            "properties": [
                {"name": "aetherfall:inventory-scope", "value": "Source declarations and locally observed Android toolchain; not a rebuilt APK SBOM"},
                {"name": "aetherfall:package-manifest-sha256", "value": manifest_hash},
                {"name": "aetherfall:security-review", "value": "CVE-2026-111497, CVE-2026-111943, CVE-2026-114820; see docs/SECURITY-LEGAL-ACCEPTANCE.md"},
                {"name": "aetherfall:build-status", "value": "Android build blocked pending Android JDK truststore verification; no build run"},
            ],
        },
        "components": components,
        "dependencies": [{"ref": project_ref, "dependsOn": [entry["bom-ref"] for entry in components]}],
    }


def validate_bom(bom):
    assert bom["bomFormat"] == "CycloneDX" and bom["specVersion"] == "1.6"
    assert bom["serialNumber"].startswith("urn:uuid:")
    project_ref = bom["metadata"]["component"]["bom-ref"]
    refs = [component_entry["bom-ref"] for component_entry in bom["components"]]
    assert len(refs) == len(set(refs))
    known_refs = set(refs) | {project_ref}
    assert len(bom["dependencies"]) == 1 and bom["dependencies"][0]["ref"] == project_ref
    assert set(bom["dependencies"][0]["dependsOn"]) == set(refs)
    assert set(bom["dependencies"][0]["dependsOn"]).issubset(known_refs)
    assert all(component_entry["type"] in {
        "application", "framework", "library", "file", "operating-system",
    } and component_entry["scope"] in {"required", "optional", "excluded"}
        for component_entry in bom["components"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true", help="Rewrite the CycloneDX JSON from current lock/config bytes")
    args = parser.parse_args()
    bom = build_bom()
    validate_bom(bom)
    expected = json.dumps(bom, indent=2, sort_keys=True) + "\n"
    if args.write:
        OUTPUT.write_text(expected, encoding="utf-8")
        print(f"CycloneDX SBOM written: {OUTPUT.relative_to(ROOT)}")
        return
    if not OUTPUT.is_file() or OUTPUT.read_text(encoding="utf-8") != expected:
        raise SystemExit("SBOM is stale; run Tools/update_software_bom.py --write")
    print(f"CycloneDX SBOM current: {len(build_bom()['components'])} components")


if __name__ == "__main__":
    main()