#!/usr/bin/env python3
"""Align and locally test-sign an ARM64 Aetherfall APK."""

import argparse
import hashlib
import os
from pathlib import Path
import re
import secrets
import shutil
import subprocess
import tempfile
from zipfile import ZipFile


ROOT = Path(__file__).resolve().parents[1]
DEFAULT_APK = ROOT / "build/Android/ProjectAetherfall.apk"
UNITY_SDK = Path.home() / "Unity/Hub/Editor/2022.3.40f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK"
PASSWORD_ENV = "AETHERFALL_TEST_KEYSTORE_PASSWORD"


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
    keytool = shutil.which("keytool")
    if not keytool:
        raise RuntimeError("keytool is not available on PATH")
    return candidates[-1] / "apksigner", candidates[-1] / "zipalign", candidates[-1] / "aapt", keytool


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


def minimum_sdk(apk, aapt):
    badging = command([str(aapt), "dump", "badging", str(apk)])
    match = re.search(r"^sdkVersion:'(\d+)'$", badging, re.MULTILINE)
    if not match:
        raise RuntimeError("Could not read the APK minimum SDK version")
    return int(match.group(1))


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


def validate_signed_apk(apk, apksigner, zipalign, aapt):
    validate_package(apk)
    command([str(zipalign), "-c", "4", str(apk)])
    if not signature_valid(apk, apksigner, minimum_sdk(apk, aapt)):
        raise RuntimeError("APK signature verification failed")


def test_sign(apk, apksigner, zipalign, aapt, keytool):
    if not apk.is_file() or apk.stat().st_size == 0:
        raise RuntimeError(f"APK is missing or empty: {apk}")
    validate_package(apk)
    min_sdk = minimum_sdk(apk, aapt)
    if signature_valid(apk, apksigner, min_sdk):
        command([str(zipalign), "-c", "4", str(apk)])
        print(f"Already signed and verified: {apk}")
        return

    apk.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="aetherfall-test-sign-") as temp_name:
        temp = Path(temp_name)
        temp.chmod(0o700)
        keystore = temp / "test-signing.p12"
        aligned = temp / "aligned.apk"
        signed = temp / "signed.apk"
        password = secrets.token_urlsafe(32)
        env = os.environ.copy()
        env[PASSWORD_ENV] = password
        command([
            keytool, "-genkeypair", "-noprompt", "-keystore", str(keystore),
            "-storetype", "PKCS12", "-storepass:env", PASSWORD_ENV,
            "-keypass:env", PASSWORD_ENV, "-alias", "aetherfall-test",
            "-keyalg", "RSA", "-keysize", "2048", "-validity", "3650",
            "-dname", "CN=Aetherfall Local Test",
        ], env)
        keystore.chmod(0o600)
        command([str(zipalign), "-f", "4", str(apk), str(aligned)])
        command([
            str(apksigner), "sign", "--ks", str(keystore), "--ks-key-alias", "aetherfall-test",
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

    digest = hashlib.sha256(apk.read_bytes()).hexdigest()
    print(f"Test APK signed and verified: {apk} ({apk.stat().st_size} bytes, SHA-256 {digest})")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("apk", nargs="?", type=Path, default=DEFAULT_APK)
    args = parser.parse_args()
    apksigner, zipalign, aapt, keytool = android_tools()
    test_sign(args.apk.resolve(), apksigner, zipalign, aapt, keytool)


if __name__ == "__main__":
    main()