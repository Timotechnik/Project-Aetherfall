#!/usr/bin/env python3
"""Align and locally test-sign an ARM64 Aetherfall APK."""

import argparse
import base64
import binascii
from datetime import datetime, timezone
import hashlib
import json
import os
from pathlib import Path
import re
import runpy
import shutil
import subprocess
import tempfile
from zipfile import ZipFile


ROOT = Path(__file__).resolve().parents[1]
DEFAULT_APK = ROOT / "build/Android/ProjectAetherfall.apk"
UNITY_VERSION = re.search(r"^m_EditorVersion:\s*(\S+)",
                          (ROOT / "ProjectSettings/ProjectVersion.txt").read_text(), re.MULTILINE).group(1)
UNITY_SDK = Path.home() / "Unity/Hub/Editor" / UNITY_VERSION / "Editor/Data/PlaybackEngines/AndroidPlayer/SDK"
ANDROID_MIN_API = 25
ANDROID_17_API = 37
ANDROID_GAME_CATEGORY = 0
EXPECTED_PACKAGE_NAME = "com.aetherfallstudios.projectaetherfall"
EXPECTED_VERSION_CODE = 3
EXPECTED_VERSION_NAME = "1.0.1"
KEYSTORE_ENV = "AETHERFALL_TEST_KEYSTORE_B64"
PASSWORD_ENV = "AETHERFALL_TEST_KEYSTORE_PASSWORD"
KEY_ALIAS = "androiddebugkey"
EXPECTED_CERT_SHA256 = "8e0f502169b3a940142f7ff565c5b1868931df32f3d17e563728c005680a0ecb"
SENSITIVE_PERMISSIONS = {
    "INTERNET", "ACCESS_BACKGROUND_LOCATION", "ACCESS_COARSE_LOCATION", "ACCESS_FINE_LOCATION",
    "ACCESS_LOCAL_NETWORK", "BODY_SENSORS", "CAMERA", "READ_CALENDAR", "READ_CONTACTS",
    "READ_EXTERNAL_STORAGE", "READ_MEDIA_AUDIO", "READ_MEDIA_IMAGES", "READ_MEDIA_VIDEO",
    "READ_PHONE_STATE", "READ_SMS", "RECORD_AUDIO", "SEND_SMS", "WRITE_CALENDAR",
    "WRITE_CONTACTS", "WRITE_EXTERNAL_STORAGE",
}


def command(args, env=None):
    result = subprocess.run(args, text=True, capture_output=True, env=env)
    if result.returncode:
        detail = (result.stdout + result.stderr).strip()
        raise RuntimeError(f"{Path(args[0]).name} failed: {detail}")
    return result.stdout + result.stderr


def android_tools():
    sdk_candidates = [Path(value) for name in ("ANDROID_HOME", "ANDROID_SDK_ROOT")
                      if (value := os.environ.get(name))]
    sdk_candidates.extend((UNITY_SDK, Path("/usr/local/lib/android/sdk")))
    sdk = next((path for path in sdk_candidates if (path / "build-tools").is_dir()), None)
    if sdk is None:
        raise RuntimeError("Android SDK build-tools not found in configured SDK locations")
    tools_root = sdk / "build-tools"

    def version(path):
        return tuple(int(part) for part in re.findall(r"\d+", path.name))

    candidates = sorted(
        (path for path in tools_root.iterdir()
         if path.is_dir() and re.fullmatch(r"\d+(?:\.\d+)+", path.name)
         and all((path / name).is_file() for name in ("apksigner", "zipalign", "aapt"))),
        key=version,
    )
    if not candidates:
        raise RuntimeError(f"apksigner and zipalign not found below {tools_root}")
    return candidates[-1] / "apksigner", candidates[-1] / "zipalign", candidates[-1] / "aapt"


def validate_package(apk):
    with ZipFile(apk) as archive:
        names = archive.namelist()
        if "AndroidManifest.xml" not in names:
            raise RuntimeError("APK is missing AndroidManifest.xml")
        if "lib/arm64-v8a/libil2cpp.so" not in names or "lib/arm64-v8a/libunity.so" not in names:
            raise RuntimeError("APK is missing required ARM64 Unity libraries")
        architectures = {name.split("/")[1] for name in names if name.startswith("lib/") and name.endswith(".so")}
        if architectures != {"arm64-v8a"}:
            raise RuntimeError(f"Unexpected APK native architectures: {sorted(architectures)}")
        if archive.testzip() is not None:
            raise RuntimeError("APK contains a corrupt ZIP member")


def android_sdk_versions(apk, aapt):
    badging = command([str(aapt), "dump", "badging", str(apk)])
    manifest = command([str(aapt), "dump", "xmltree", str(apk), "AndroidManifest.xml"])
    minimum = re.search(r"^sdkVersion:'(\d+)'$", badging, re.MULTILINE)
    target = re.search(r"^targetSdkVersion:'(\d+)'$", badging, re.MULTILINE)
    compile_sdk = re.search(r"^package:.*\bcompileSdkVersion='(\d+)'", badging, re.MULTILINE)
    package = re.search(
        r"^package: name='([^']+)' versionCode='([^']+)' versionName='([^']*)'",
        badging, re.MULTILINE,
    )
    if not minimum or not target or not compile_sdk or not package:
        raise RuntimeError("Could not read minimum, target, and compile SDK versions from APK")
    if package.group(1) != EXPECTED_PACKAGE_NAME:
        raise RuntimeError("APK package identity differs from the installed Aetherfall test app")
    if int(package.group(2)) != EXPECTED_VERSION_CODE:
        raise RuntimeError(f"APK versionCode is {package.group(2)}, expected update version {EXPECTED_VERSION_CODE}")
    if package.group(3) != EXPECTED_VERSION_NAME:
        raise RuntimeError(f"APK versionName is {package.group(3)}, expected {EXPECTED_VERSION_NAME}")
    levels = int(minimum.group(1)), int(target.group(1)), int(compile_sdk.group(1))
    if levels[0] != ANDROID_MIN_API:
        raise RuntimeError(f"APK minimum SDK is {levels[0]}, expected supported API {ANDROID_MIN_API}")
    if levels[1] != ANDROID_17_API:
        raise RuntimeError(f"APK target SDK is {levels[1]}, expected Android 17 API {ANDROID_17_API}")
    if levels[2] < ANDROID_17_API:
        raise RuntimeError(f"APK compile SDK is {levels[2]}, below target API {ANDROID_17_API}")
    category = re.search(
        r"^\s+A: android:appCategory\(0x[0-9a-f]+\)=\(type 0x10\)0x([0-9a-f]+)$",
        manifest, re.MULTILINE | re.IGNORECASE,
    )
    if not category or int(category.group(1), 16) != ANDROID_GAME_CATEGORY:
        raise RuntimeError("APK manifest must declare android:appCategory=game")
    for attribute in ("allowBackup", "usesCleartextTraffic"):
        values = re.findall(
            rf"^\s+A: android:{attribute}\(0x[0-9a-f]+\)=\(type 0x12\)(0x[0-9a-f]+)$",
            manifest, re.MULTILINE | re.IGNORECASE,
        )
        if values != ["0x0"]:
            raise RuntimeError(f"APK manifest must explicitly set android:{attribute}=false")
    debuggable = re.findall(
        r"^\s+A: android:debuggable\(0x[0-9a-f]+\)=\(type 0x12\)(0x[0-9a-f]+)$",
        manifest, re.MULTILINE | re.IGNORECASE,
    )
    if any(value.lower() != "0x0" for value in debuggable):
        raise RuntimeError("APK manifest must not be debuggable")
    permissions = command([str(aapt), "dump", "permissions", str(apk)])
    requested = set(re.findall(
        r"uses-permission(?:-sdk-\d+)?: name='android\.permission\.([A-Z0-9_]+)'", permissions
    ))
    sensitive = sorted(requested & SENSITIVE_PERMISSIONS)
    if sensitive:
        raise RuntimeError(f"APK requests unapproved sensitive Android permissions: {', '.join(sensitive)}")
    return *levels, sorted(requested)


def signature_valid(apk, apksigner, min_sdk):
    result = subprocess.run(
        [str(apksigner), "verify", "--verbose", str(apk)], text=True, capture_output=True
    )
    if result.returncode:
        return False
    verification = result.stdout + result.stderr
    required_schemes = ("v1", "v2") if min_sdk < 24 else ("v2",)
    for scheme in required_schemes:
        if not re.search(rf"Verified using {scheme} scheme .*: true", verification):
            raise RuntimeError(f"APK signature verification did not confirm {scheme}")
    return True


def verify_test_certificate(apk, apksigner):
    verification = command([str(apksigner), "verify", "--print-certs", str(apk)])
    certificate = re.search(r"Signer #1 certificate SHA-256 digest: ([0-9a-f:]+)", verification, re.IGNORECASE)
    if not certificate or certificate.group(1).replace(":", "").lower() != EXPECTED_CERT_SHA256:
        raise RuntimeError("APK test certificate differs from the currently installed test build")
    return EXPECTED_CERT_SHA256


def write_build_manifest(apk, apksigner, zipalign, aapt, min_sdk, target_sdk, compile_sdk, permissions):
    badging = command([str(aapt), "dump", "badging", str(apk)])
    package = re.search(
        r"^package: name='([^']+)' versionCode='([^']+)' versionName='([^']*)'",
        badging, re.MULTILINE,
    )
    if not package:
        raise RuntimeError("APK package identity could not be recorded")
    voice_directory = ROOT / "Assets/Resources/Voice"
    voice_engine = voice_directory / "engine.txt"
    voice_manifest = voice_directory / "manifest.txt"
    if not voice_engine.is_file() or not voice_manifest.is_file():
        raise RuntimeError("Generated voice pack metadata is missing; provenance cannot be completed")
    voice_engine_name = voice_engine.read_text(encoding="utf-8").strip()
    voice_catalog = runpy.run_path(str(ROOT / "Tools/generate_voices.py"), run_name="aetherfall_voice_provenance")
    voice_entries = voice_catalog["collect"]()
    voice_keys = {voice_catalog["key"](speaker, text) for speaker, text in voice_entries}
    manifest_keys = set(voice_manifest.read_text(encoding="utf-8").splitlines())
    actual_voice_paths = sorted(voice_directory.glob("*.ogg"))
    if manifest_keys != voice_keys or {path.stem for path in actual_voice_paths} != voice_keys:
        raise RuntimeError("Generated voice file set does not match the catalog; provenance refused")
    voice_audio = []
    for path in actual_voice_paths:
        if path.stat().st_size < 500 or path.read_bytes()[:4] != b"OggS":
            raise RuntimeError("Generated voice file failed Ogg integrity validation")
        voice_audio.append({
            "path": path.relative_to(ROOT).as_posix(),
            "size_bytes": path.stat().st_size,
            "sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
        })
    with ZipFile(apk) as archive:
        architectures = sorted({
            name.split("/")[1] for name in archive.namelist()
            if name.startswith("lib/") and name.endswith(".so")
        })
        if archive.testzip() is not None:
            raise RuntimeError("APK ZIP integrity changed before manifest creation")
    verification = command([str(apksigner), "verify", "--verbose", "--print-certs", str(apk)])
    schemes = [scheme for scheme in ("v1", "v2", "v3", "v4")
               if re.search(rf"Verified using {scheme} scheme .*: true", verification)]
    project_version = ROOT / "ProjectSettings/ProjectVersion.txt"
    package_lock = ROOT / "Packages/packages-lock.json"
    source_manifest = ROOT / "Assets/Plugins/Android/AndroidManifest.xml"
    rights_inventory = ROOT / "docs/ASSET_RIGHTS_INVENTORY.csv"
    software_bom = ROOT / "docs/SOFTWARE_BOM.cdx.json"
    build_script = Path(__file__).resolve()
    head_commit = command(["git", "rev-parse", "HEAD"]).strip()
    commit = os.environ.get("GITHUB_SHA") or head_commit
    if commit != head_commit or command(["git", "status", "--porcelain", "--untracked-files=no"]).strip():
        raise RuntimeError("Refusing build manifest for a mismatched commit or dirty tracked source tree")
    manifest = {
        "format": 1,
        "build_scope": "private Android ARM64 test APK; not release-approved",
        "created_utc": datetime.now(timezone.utc).isoformat(),
        "source_commit": commit,
        "unity_editor": re.search(r"^m_EditorVersion:\s*(\S+)",
                                   project_version.read_text(encoding="utf-8"), re.MULTILINE).group(1),
        "project_version_sha256": hashlib.sha256(project_version.read_bytes()).hexdigest(),
        "package_lock_sha256": hashlib.sha256(package_lock.read_bytes()).hexdigest(),
        "android_source_manifest_sha256": hashlib.sha256(source_manifest.read_bytes()).hexdigest(),
        "rights_inventory_sha256": hashlib.sha256(rights_inventory.read_bytes()).hexdigest(),
        "software_bom_sha256": hashlib.sha256(software_bom.read_bytes()).hexdigest(),
        "signing_tool_sha256": hashlib.sha256(build_script.read_bytes()).hexdigest(),
        "android_build_tools_version": zipalign.parent.name,
        "package_name": package.group(1),
        "version_code": int(package.group(2)),
        "version_name": package.group(3),
        "min_sdk": min_sdk,
        "target_sdk": target_sdk,
        "compile_sdk": compile_sdk,
        "permissions": permissions,
        "native_architectures": architectures,
        "signature_schemes": schemes,
        "signer_certificate_sha256": verify_test_certificate(apk, apksigner),
        "apk_size_bytes": apk.stat().st_size,
        "apk_sha256": hashlib.sha256(apk.read_bytes()).hexdigest(),
        "generated_voice_pack": {
            "engine": voice_engine_name,
            "engine_metadata_sha256": hashlib.sha256(voice_engine.read_bytes()).hexdigest(),
            "manifest_sha256": hashlib.sha256(voice_manifest.read_bytes()).hexdigest(),
            "line_count": len(voice_keys),
            "speaker_count": len({speaker for speaker, _ in voice_entries}),
            "audio_file_hashes": voice_audio,
        },
    }
    output = apk.with_name(apk.name + ".manifest.json")
    temporary = output.with_name(output.name + ".tmp")
    try:
        temporary.write_text(json.dumps(manifest, indent=2, sort_keys=True) + "\n", encoding="utf-8")
        temporary.chmod(0o600)
        os.replace(temporary, output)
    finally:
        temporary.unlink(missing_ok=True)
    print(f"Build provenance manifest written: {output.name}")


def validate_signed_apk(apk, apksigner, zipalign, aapt):
    validate_package(apk)
    min_sdk, _, _, _ = android_sdk_versions(apk, aapt)
    command([str(zipalign), "-c", "4", str(apk)])
    if not signature_valid(apk, apksigner, min_sdk):
        raise RuntimeError("APK signature verification failed")
    verify_test_certificate(apk, apksigner)


def test_sign(apk, apksigner, zipalign, aapt):
    if not apk.is_file() or apk.stat().st_size == 0:
        raise RuntimeError(f"APK is missing or empty: {apk}")
    validate_package(apk)
    min_sdk, target_sdk, compile_sdk, permissions = android_sdk_versions(apk, aapt)
    print(f"Android manifest verified: minSdk={min_sdk}, targetSdk={target_sdk}, compileSdk={compile_sdk}, "
          f"permissions={','.join(permissions) or 'none'}")
    if signature_valid(apk, apksigner, min_sdk):
        verify_test_certificate(apk, apksigner)
        command([str(zipalign), "-c", "4", str(apk)])
        write_build_manifest(apk, apksigner, zipalign, aapt, min_sdk, target_sdk, compile_sdk, permissions)
        print(f"Already signed and verified: {apk}")
        return

    encoded_keystore = os.environ.get(KEYSTORE_ENV, "").strip()
    password = os.environ.get(PASSWORD_ENV, "")
    if not encoded_keystore or not password:
        raise RuntimeError("Unsigned APK refused: stable test keystore secrets are not configured")
    try:
        keystore_bytes = base64.b64decode(encoded_keystore, validate=True)
    except (binascii.Error, ValueError):
        raise RuntimeError("Stable test keystore secret is not valid base64")
    if not 256 <= len(keystore_bytes) <= 1024 * 1024:
        raise RuntimeError("Stable test keystore size is outside the accepted bounds")

    apk.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="aetherfall-test-sign-") as temp_name:
        temp = Path(temp_name)
        temp.chmod(0o700)
        keystore = temp / "test-signing.p12"
        aligned = temp / "aligned.apk"
        signed = temp / "signed.apk"
        keystore.write_bytes(keystore_bytes)
        keystore.chmod(0o600)
        env = os.environ.copy()
        env[PASSWORD_ENV] = password
        command([str(zipalign), "-f", "4", str(apk), str(aligned)])
        command([
            str(apksigner), "sign", "--ks", str(keystore), "--ks-key-alias", KEY_ALIAS,
            "--ks-pass", f"env:{PASSWORD_ENV}", "--key-pass", f"env:{PASSWORD_ENV}",
            "--v1-signing-enabled", "true", "--v2-signing-enabled", "true",
            "--v3-signing-enabled", "true", "--out", str(signed), str(aligned),
        ], env)
        validate_signed_apk(signed, apksigner, zipalign, aapt)
        replacement = apk.with_name(apk.name + ".verified-tmp")
        try:
            shutil.copyfile(signed, replacement)
            replacement.chmod(0o600)
            os.replace(replacement, apk)
        finally:
            replacement.unlink(missing_ok=True)

    write_build_manifest(apk, apksigner, zipalign, aapt, min_sdk, target_sdk, compile_sdk, permissions)
    digest = hashlib.sha256(apk.read_bytes()).hexdigest()
    print(f"Test APK signed and verified: {apk} ({apk.stat().st_size} bytes, SHA-256 {digest})")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("apk", nargs="?", type=Path, default=DEFAULT_APK)
    args = parser.parse_args()
    apksigner, zipalign, aapt = android_tools()
    test_sign(args.apk.resolve(), apksigner, zipalign, aapt)


if __name__ == "__main__":
    main()