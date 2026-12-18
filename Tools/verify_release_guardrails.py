#!/usr/bin/env python3
"""Check privacy, Android manifest, workflow, and local-save release guardrails."""

import re
from pathlib import Path
import runpy
import xml.etree.ElementTree as ET


ROOT = Path(__file__).resolve().parents[1]
ANDROID = "{http://schemas.android.com/apk/res/android}"
TOOLS = "{http://schemas.android.com/tools}"
ACTION_PINS = {
    "actions/checkout": "de0fac2e4500dabe0009e67214ff5f5447ce83dd",
    "game-ci/unity-builder": "1d4ee0697f193f54668e98961d79907911f4b4f2",
}
PREFERENCE_KEYS = {
    "mouseSensitivity", "volume", "speechVolume", "environmentVolume", "musicVolume", "dialogueAuto",
    "aetherfall.compactHud", "aetherfall.largeSubtitles",
}


def check_manifest():
    path = ROOT / "Assets/Plugins/Android/AndroidManifest.xml"
    root = ET.parse(path).getroot()
    internet = [element for element in root.findall("uses-permission")
                if element.get(ANDROID + "name") == "android.permission.INTERNET"]
    assert len(internet) == 1 and internet[0].get(TOOLS + "node") == "remove"
    application = root.find("application")
    assert application is not None and application.get(ANDROID + "allowBackup") == "false"
    assert application.get(ANDROID + "usesCleartextTraffic") == "false"
    assert not application.findall("activity")


def check_workflows():
    workflow_paths = sorted((ROOT / ".github/workflows").glob("*.yml"))
    assert {path.name for path in workflow_paths} == {
        "build.yml", "static-checks.yml", "voice-audit.yml",
    }
    used_actions = set()
    for path in workflow_paths:
        text = path.read_text(encoding="utf-8")
        assert set(re.findall(r"^\s*runs-on:\s*([^\s]+)", text, re.MULTILINE)) == {"ubuntu-24.04"}
        assert re.search(r"^permissions:[ \t]*\n[ \t]+contents:[ \t]*read[ \t]*$", text, re.MULTILINE)
        if path.name == "static-checks.yml":
            assert re.search(r"^on:[ \t]*\n[ \t]+push:", text, re.MULTILINE)
            assert re.search(r"^\s+workflow_dispatch:", text, re.MULTILINE)
            assert re.search(r"^\s+contents:\s*read\s*$", text, re.MULTILINE)
            assert "game-ci/unity-builder" not in text
            assert "Tools/verify_save_crypto.py" in text
        else:
            assert re.search(r"^on:[ \t]*\n[ \t]+workflow_dispatch:[ \t]*$", text, re.MULTILINE)
            assert not re.search(r"^\s+(?:push|pull_request|release):", text, re.MULTILINE)
        assert "actions/upload-artifact" not in text
        for action, reference in re.findall(r"^\s+uses:\s*([^\s#]+)@([^\s#]+)", text, re.MULTILINE):
            assert action in ACTION_PINS, f"Unapproved action: {action} in {path.name}"
            assert reference == ACTION_PINS[action], f"Action is not pinned to its reviewed commit: {action}"
            used_actions.add(action)
    assert used_actions == set(ACTION_PINS)
    build = (ROOT / ".github/workflows/build.yml").read_text(encoding="utf-8")
    project_version = (ROOT / "ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8")
    unity_version = re.search(r"^m_EditorVersion:\s*(\S+)", project_version, re.MULTILINE)
    assert unity_version and f"unityVersion: {unity_version.group(1)}" in build
    assert "Tools/verify_save_crypto.py" in build


def check_local_data_controls():
    save = (ROOT / "Assets/Scripts/Core/SaveSystem.cs").read_text(encoding="utf-8")
    manager = (ROOT / "Assets/Scripts/Core/GameManager.cs").read_text(encoding="utf-8")
    menu = (ROOT / "Assets/Scripts/UI/MainMenuAndPauseUI.cs").read_text(encoding="utf-8")
    tests = (ROOT / "Assets/Editor/SaveRegressionChecks.cs").read_text(encoding="utf-8")
    signer = (ROOT / "Tools/sign_test_apk.py").read_text(encoding="utf-8")
    assert "File.Delete(fullPath + \".bak\")" in save
    assert "File.Delete(fullPath + \".tmp\")" in save
    assert "File.Delete(fullPath);" in save
    assert "exception.Message" not in save
    assert "PlayerPrefs.DeleteAll" not in manager
    keys_block = re.search(r"foreach \(string key in new\[\]\s*\{(.*?)\n\s*\}\)", manager, re.DOTALL)
    assert keys_block
    assert set(re.findall(r'"([^"\n]+)"', keys_block.group(1))) == PREFERENCE_KEYS
    assert "Datenschutz & Rechte" in menu
    assert "Endgültig löschen" in menu
    assert "Lokal gespeichert" in menu
    assert "Unity Input System 1.7.0" in menu
    assert "eSpeak NG" in menu
    assert "offizielle Altersfreigabe" in menu
    assert "GUI.BeginScrollView" in menu and "GUI.EndScrollView" in menu
    assert "ReadSetting(" in menu
    assert "Ungültiger Waffenindex abgewiesen" in tests
    assert "Falsche Munitionsarray-Länge abgewiesen" in tests
    assert "Hauptstand" in tests
    assert '"INTERNET"' in signer
    assert "EXPECTED_CERT_SHA256" in signer
    assert "Unsigned APK refused: stable test keystore secrets are not configured" in signer
    assert "secrets.token_urlsafe" not in signer
    build_workflow = (ROOT / ".github/workflows/build.yml").read_text(encoding="utf-8")
    assert "AETHERFALL_TEST_KEYSTORE_B64" in build_workflow
    assert "AETHERFALL_TEST_KEYSTORE_PASSWORD" in build_workflow
    assert "AETHERFALL_ANDROID_JDK_SECURITY_VERIFIED" not in build_workflow
    assert "EXPECTED_VERSION_CODE = 3" in signer
    assert 'EXPECTED_VERSION_NAME = "1.0.1"' in signer
    used_preferences = set()
    for path in (ROOT / "Assets/Scripts").rglob("*.cs"):
        text = path.read_text(encoding="utf-8")
        used_preferences.update(re.findall(r'PlayerPrefs\.(?:Get|Set)(?:Int|Float|String)\s*\(\s*"([^"\n]+)"', text))
        if path.name == "InterfaceSurface.cs":
            for constant in ("CompactHudKey", "LargeSubtitlesKey"):
                value = re.search(rf'const string {constant}\s*=\s*"([^"\n]+)"', text)
                assert value
                used_preferences.add(value.group(1))
    assert used_preferences == PREFERENCE_KEYS


def check_save_encryption():
    save = (ROOT / "Assets/Scripts/Core/SaveSystem.cs").read_text(encoding="utf-8")
    aead = (ROOT / "Assets/Plugins/AetherfallSaveCrypto/AetherfallSaveAead.java").read_text(encoding="utf-8")
    keystore = (ROOT / "Assets/Plugins/AetherfallSaveCrypto/AetherfallSaveCrypto.java").read_text(encoding="utf-8")
    regression = (ROOT / "Assets/Editor/SaveRegressionChecks.cs").read_text(encoding="utf-8")
    host_test = (ROOT / "Tools/tests/AetherfallSaveAeadTest.java").read_text(encoding="utf-8")
    builder = (ROOT / "Assets/Editor/ProjectBuilder.cs").read_text(encoding="utf-8")
    assert "EncryptedStorageFormat = 3" in save
    assert "AndroidJavaClass(\"com.aetherfall.security.AetherfallSaveCrypto\")" in save
    assert "RemovePlaintextSaveCopies" in save
    assert "AndroidKeyStore" in keystore
    assert "KeyGenParameterSpec.Builder" in keystore
    assert "setRandomizedEncryptionRequired(true)" in keystore
    assert "setUserAuthenticationRequired(false)" in keystore
    assert "Cipher.getInstance(\"AES/GCM/NoPadding\")" in aead
    assert "new GCMParameterSpec(TAG_BITS, iv)" in aead
    assert "cipher.updateAAD(associatedData)" in aead
    assert "new SecretKeySpec" not in keystore
    assert "Format-2-Spielstand wird migriert" in regression
    assert "Fehlender Entschlüsselungsschlüssel bewahrt den verschlüsselten Slot" in regression
    assert "ciphertext tampering is rejected" in host_test
    assert "revision/AAD tampering is rejected" in host_test
    assert "VerifyAndroidJdkSecurity();" in builder
    assert "AndroidExternalToolsSettings.jdkRootPath" in builder
    assert "AndroidJdkBlockedCertificatesSha256" in builder
    assert "AndroidJdkCacertsSha256" in builder
    assert "PlayerSettings.Android.forceInternetPermission = false" in builder
    assert "AETHERFALL_ANDROID_JDK_SECURITY_VERIFIED" not in builder


def check_runtime_network_surface():
    forbidden = re.compile(
        r"UnityWebRequest|HttpClient|WebRequest|WebSocket|System\.Net\.Sockets|"
        r"Application\.internetReachability|AnalyticsService|UnityServices|Advertisement|"
        r"BrotliStream|BrotliDecoder"
    )
    for path in (ROOT / "Assets/Scripts").rglob("*.cs"):
        text = path.read_text(encoding="utf-8")
        assert not forbidden.search(text), f"Network/telemetry API found: {path}"
        assert not re.search(r"SystemInfo\.(?:deviceModel|operatingSystem|processorType|graphicsDeviceName|deviceUniqueIdentifier)", text), \
            f"Hardware identifier logging/use found: {path}"


def check_asset_meta_guids():
    guids = {}
    for path in (ROOT / "Assets").rglob("*.meta"):
        match = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", path.read_text(encoding="utf-8"), re.MULTILINE)
        assert match, f"Unity asset metadata has no valid GUID: {path.relative_to(ROOT)}"
        guid = match.group(1)
        assert guid not in guids, f"Duplicate Unity asset GUID: {guid}"
        guids[guid] = path


def check_generated_asset_inventory_fallback():
    inventory = runpy.run_path(str(ROOT / "Tools/update_asset_rights_inventory.py"),
                               run_name="aetherfall_inventory_regression")
    identity = "a" * 64
    audio_path = f"Assets/Resources/Voice/{identity}.ogg"
    fields = {
        "content_type": "Generated German speech audio",
        "source_evidence": "Local generated speech provenance",
        "rights_attribution_status": "Unverified; release blocker",
    }
    current = [
        {"path": audio_path, "evidence_sha256": identity,
         "evidence_type": "speaker-plus-text identity-key SHA-256; audio absent", **fields},
        {"path": "Assets/Resources/Voice/engine.txt", "evidence_sha256": "not generated in source checkout",
         "evidence_type": "generated-file-not-in-checkout", "content_type": "Speech engine/version metadata",
         "source_evidence": "Local generated speech provenance", "rights_attribution_status": "Unverified; release blocker"},
    ]
    recorded = [
        {**current[0], "evidence_sha256": "b" * 64, "evidence_type": "audio-file-bytes-sha256"},
        {**current[1], "evidence_sha256": "c" * 64, "evidence_type": "file-bytes-sha256"},
    ]
    assert inventory["verify_inventory_rows"](current, recorded) == 2
    changed = [dict(recorded[0]), dict(recorded[1])]
    changed[0]["path"] = f"Assets/Resources/Voice/{'d' * 64}.ogg"
    try:
        inventory["verify_inventory_rows"](current, changed)
    except ValueError:
        pass
    else:
        raise AssertionError("Generated audio key mismatch must fail inventory validation")


def main():
    check_manifest()
    check_workflows()
    check_local_data_controls()
    check_save_encryption()
    check_runtime_network_surface()
    check_asset_meta_guids()
    check_generated_asset_inventory_fallback()
    print("Release guardrails verified: Android AES-GCM saves, local data controls, no runtime network API, no INTERNET permission, no upload workflows.")


if __name__ == "__main__":
    main()