#!/usr/bin/env python3
"""Compile and exercise the production Android save AEAD implementation."""

import os
import re
import shutil
import subprocess
import tempfile
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Assets/Plugins/AetherfallSaveCrypto/AetherfallSaveAead.java"
TEST = ROOT / "Tools/tests/AetherfallSaveAeadTest.java"
ANDROID_BRIDGE = ROOT / "Assets/Plugins/AetherfallSaveCrypto/AetherfallSaveCrypto.java"


def android_api_jar():
    project_version = (ROOT / "ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8")
    unity_version = re.search(r"^m_EditorVersion:\s*(\S+)", project_version, re.MULTILINE).group(1)
    sdk_candidates = [Path(value) for name in ("ANDROID_HOME", "ANDROID_SDK_ROOT")
                      if (value := os.environ.get(name))]
    sdk_candidates.append(
        Path.home() / "Unity/Hub/Editor" / unity_version / "Editor/Data/PlaybackEngines/AndroidPlayer/SDK"
    )
    for sdk in sdk_candidates:
        for platform in ("android-37.0", "android-37"):
            android_jar = sdk / "platforms" / platform / "android.jar"
            if android_jar.is_file():
                return android_jar
    return None


def main():
    javac = shutil.which("javac")
    java = shutil.which("java")
    if not javac or not java:
        raise SystemExit("A JDK with javac and java is required to verify save encryption")
    if not SOURCE.is_file():
        raise SystemExit("Save encryption regression: production AES-GCM implementation is missing")
    if not TEST.is_file():
        raise SystemExit("Save encryption regression test is missing")

    with tempfile.TemporaryDirectory(prefix="aetherfall-save-aead-") as temp_name:
        output = Path(temp_name)
        subprocess.run(
            [javac, "--release", "8", "-Xlint:-options", "-d", str(output), str(SOURCE), str(TEST)],
            check=True,
        )
        subprocess.run(
            [java, "-cp", str(output), "com.aetherfall.security.AetherfallSaveAeadTest"],
            check=True,
        )
        android_jar = android_api_jar()
        if android_jar:
            android_output = output / "android-plugin-classes"
            android_output.mkdir()
            subprocess.run(
                [javac, "-source", "8", "-target", "8", "-Xlint:-options",
                 "-classpath", str(android_jar), "-d", str(android_output),
                 str(SOURCE), str(ANDROID_BRIDGE)],
                check=True,
            )
            print("Android Keystore bridge compiles against API 37")
        else:
            print("Android API 37 stubs unavailable; bridge compile will be covered by the Unity Android build")


if __name__ == "__main__":
    main()