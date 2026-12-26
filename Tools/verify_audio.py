#!/usr/bin/env python3
import argparse
import array
import hashlib
import importlib.util
import json
import math
import pathlib
import re
import subprocess
import sys
import wave

ROOT = pathlib.Path(__file__).resolve().parents[1]
MUSIC = ROOT / "Assets" / "Resources" / "Music"
INVENTORY = ROOT / "audio-qa" / "voice-inventory.json"
EXPECTED_REGIONS = ("hafen", "brueche", "industrie", "oberstadt", "monolith")
EXPECTED_MOODS = ("exploration", "tension", "combat")
EXPECTED_VOICE_LINES = 402
EXPECTED_SPEAKERS = 51
ALLOWED_PREFIXES = (
    "Assets/Scripts/Audio/",
    "Assets/Resources/Music",
    "Tools/",
    "audio-qa/",
    "Docs/",
    "docs/",
    "README.md",
)
ALLOWED_FILES = {
    "Assets/Scripts/Core/GameExpansionBootstrap.cs",
    "Assets/Scripts/Core/GameManager.cs",
    "Assets/Scripts/Campaign/StoryActor.cs",
    "Assets/Scripts/Campaign/CampaignSaveValidator.cs",
    "Assets/Scripts/Campaign/StoryActorDesign.cs",
    "Assets/Scripts/Campaign/StoryActorDesign.cs.meta",
    "Assets/Scripts/Campaign/StoryActorPerformance.cs",
    "Assets/Scripts/UI/ConversationCast.cs",
    "Assets/Scripts/UI/MainMenuAndPauseUI.cs",
    "Assets/Editor/InventoryRegressionChecks.cs",
    "Assets/Editor/SaveRegressionChecks.cs",
    "Assets/Editor/DialogueVisemeRegressionChecks.cs",
    "Assets/Editor/DialogueVisemeRegressionChecks.cs.meta",
    "Assets/Editor/StoryActorDesignRegressionChecks.cs",
    "Assets/Editor/StoryActorDesignRegressionChecks.cs.meta",
    "Assets/Editor/ProjectBuilder.cs",
    "Assets/Editor/TouchInputRegressionChecks.cs",
    "Assets/Editor/TouchInputRegressionChecks.cs.meta",
    "Assets/Scripts/Campaign/WorldLifeServices.cs",
    "Assets/Scripts/Player/GameInput.cs",
    "Assets/Scripts/UI/CampaignConversation.cs",
    "Assets/Scripts/UI/InvestigationBoard.cs",
    "Assets/Scripts/UI/WorkbenchAndInventoryUI.cs",
    "Assets/Scripts/UI/WorldMapView.cs",
    "Assets/Scripts/UI/GamepadMenuNavigation.cs",
    "Assets/Scripts/UI/GamepadMenuNavigationRegressionChecks.cs",
    "Assets/Scripts/UI/GamepadMenuNavigationRegressionChecks.cs.meta",
    "Assets/Scripts/UI/CampaignJournal.cs",
    "Assets/Scripts/UI/SettlementDirectory.cs",
    "Assets/Scripts/Vehicles/BuggyController.cs",
    "Assets/Editor/BuggyRegressionChecks.cs",
    "Assets/Editor/BuggyRegressionChecks.cs.meta",
    "Assets/Scripts/Campaign/MissionFieldwork.cs",
    "Assets/Scripts/Campaign/SettlementWorld.cs",
    "Assets/Scripts/World/RelayTowerSystem.cs",
}
FORBIDDEN = {
    "Assets/Scripts/AI/EnemyAI.cs",
    "Assets/Scripts/AI/BossMonolithCore.cs",
    "Assets/Scripts/Campaign/CampaignObjectiveRuntime.cs",
    "Assets/Scripts/Campaign/CampaignDirector.cs",
    "Assets/Scripts/Campaign/CampaignDialogues.cs",
    "Assets/Scripts/World/WorldGenerator.cs",
}


def load_voice_generator():
    spec = importlib.util.spec_from_file_location("aetherfall_voice_generator", ROOT / "Tools" / "generate_voices.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def decode_wav(path):
    with wave.open(str(path), "rb") as audio:
        channels = audio.getnchannels()
        width = audio.getsampwidth()
        rate = audio.getframerate()
        frames = audio.readframes(audio.getnframes())
    samples = array.array("h")
    samples.frombytes(frames)
    if sys.byteorder != "little":
        samples.byteswap()
    peak = max((abs(value) for value in samples), default=0) / 32768.0
    rms = math.sqrt(sum(value * value for value in samples) / len(samples)) / 32768.0 if samples else 0.0
    silence = sum(1 for value in samples if abs(value) < 32) / len(samples) if samples else 1.0
    return channels, width, rate, len(samples) / rate, peak, rms, silence


def check_changed_files(errors):
    status = subprocess.run(["git", "-C", str(ROOT), "diff", "--cached", "--name-only"],
                            capture_output=True, text=True, check=False)
    if status.returncode != 0:
        errors.append("cannot inspect committed change scope: " + status.stderr.strip())
        return
    changed_paths = status.stdout.splitlines()
    if not changed_paths:
        parents = subprocess.run(["git", "-C", str(ROOT), "rev-list", "--parents", "-n", "1", "HEAD"],
                                 capture_output=True, text=True, check=False).stdout.split()
        if len(parents) > 2:
            print("merge commit: changed-file scope check skipped")
            return
        status = subprocess.run(["git", "-C", str(ROOT), "diff", "--name-only", "HEAD^", "HEAD"],
                                capture_output=True, text=True, check=False)
        if status.returncode != 0:
            errors.append("cannot inspect committed change scope: " + status.stderr.strip())
            return
        changed_paths = status.stdout.splitlines()
    for path in changed_paths:
        if path in FORBIDDEN:
            errors.append(f"forbidden file changed: {path}")
            continue
        if path in ALLOWED_FILES or any(path.startswith(prefix) for prefix in ALLOWED_PREFIXES):
            continue
        errors.append(f"unexpected changed file: {path}")


def check_music(errors):
    manifest_path = MUSIC / "manifest.json"
    if not manifest_path.is_file():
        errors.append("missing music manifest")
        return None
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    if manifest.get("license") != "CC0-1.0":
        errors.append("music license must be CC0-1.0")
    if "no third-party" not in manifest.get("provenance", ""):
        errors.append("music provenance must exclude third-party samples")
    tracks = manifest.get("tracks", [])
    expected = {f"{region}-{mood}.wav" for region in EXPECTED_REGIONS for mood in EXPECTED_MOODS}
    actual = {track.get("file") for track in tracks}
    if actual != expected:
        errors.append(f"music track set mismatch: missing={sorted(expected - actual)} extra={sorted(actual - expected)}")
    results = []
    for track in tracks:
        path = MUSIC / str(track.get("file"))
        if not path.is_file():
            errors.append(f"missing music asset: {path.name}")
            continue
        if not (MUSIC / (path.name + ".meta")).is_file():
            errors.append(f"missing music meta: {path.name}.meta")
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        if digest != track.get("sha256"):
            errors.append(f"music sha mismatch: {path.name}")
        try:
            channels, width, rate, duration, peak, rms, silence = decode_wav(path)
        except Exception as exception:
            errors.append(f"cannot decode {path.name}: {exception}")
            continue
        if channels != 1 or width != 2 or rate != 16000:
            errors.append(f"invalid format: {path.name}")
        if not 7.9 <= duration <= 8.1:
            errors.append(f"invalid duration: {path.name}")
        if peak < 0.2 or rms < 0.02 or silence > 0.55:
            errors.append(f"invalid level/silence: {path.name}")
        envelope = track.get("envelope", [])
        if len(envelope) < 12 or max(envelope or [0]) <= 0:
            errors.append(f"invalid envelope: {path.name}")
        results.append({
            "file": path.name,
            "duration": round(duration, 3),
            "peak": round(peak, 4),
            "rms": round(rms, 4),
            "silenceFraction": round(silence, 4),
        })
    if not (MUSIC / "LICENSE.txt").is_file():
        errors.append("missing music license")
    return {"tracks": len(results), "details": results, "license": manifest.get("license")}


def check_voice_inventory(errors):
    if not INVENTORY.is_file():
        errors.append("missing voice inventory")
        return None
    inventory = json.loads(INVENTORY.read_text(encoding="utf-8"))
    generator = load_voice_generator()
    entries = generator.collect()
    speakers = len({speaker for speaker, _ in entries})
    if inventory.get("lines") != len(entries) or inventory.get("speakers") != speakers:
        errors.append("voice inventory does not match dialogue data")
    if len(entries) != EXPECTED_VOICE_LINES or speakers != EXPECTED_SPEAKERS:
        errors.append(f"unexpected voice inventory: {len(entries)} lines, {speakers} speakers")
    voice_dir = ROOT / "Assets" / "Resources" / "Voice"
    clips = sorted(voice_dir.glob("*.ogg")) if voice_dir.is_dir() else []
    toolchain = inventory.get("toolchain", {})
    local_engine = any(toolchain.get(name) for name in ("espeakNg", "espeak", "piper"))
    result = {
        "lines": len(entries),
        "speakers": speakers,
        "clips": len(clips),
        "toolchain": toolchain,
        "status": "VOICE_COVERAGE_OK" if len(clips) == len(entries) else "VOICE_BLOCKED",
    }
    if len(clips) == len(entries) and clips:
        if not toolchain.get("ffmpeg"):
            errors.append("voice clips exist but ffmpeg is unavailable for full decode QA")
        else:
            verify = subprocess.run(
                [sys.executable, str(ROOT / "Tools" / "generate_voices.py"), "--verify",
                 "--report", str(ROOT / "audio-qa" / "verify-report.json")],
                cwd=ROOT, capture_output=True, text=True, check=False)
            if verify.returncode != 0:
                errors.append("voice verification failed: " + (verify.stdout + verify.stderr).strip()[-500:])
    elif local_engine:
        result["status"] = "VOICE_RENDER_AVAILABLE_NOT_RUN"
    return result


def check_code(errors):
    director = (ROOT / "Assets/Scripts/Audio/MusicDirector.cs").read_text(encoding="utf-8")
    menu = (ROOT / "Assets/Scripts/UI/MainMenuAndPauseUI.cs").read_text(encoding="utf-8")
    bootstrap = (ROOT / "Assets/Scripts/Core/GameExpansionBootstrap.cs").read_text(encoding="utf-8")
    checks = [
        (r"new AudioSource\[2\]", "MusicDirector must use exactly two persistent crossfade sources"),
        (r"CrossfadeSeconds", "MusicDirector must define a crossfade"),
        (r"Duck|duck", "MusicDirector must duck during dialogue"),
        (r"CampaignConversation\.IsOpen", "MusicDirector must react to open dialogue"),
        (r"WorldHour", "MusicDirector must use current day/night state"),
        (r"WeatherLabel", "MusicDirector must use current weather state"),
        (r"BossActive", "MusicDirector must react to boss encounters"),
        (r"musicVolume", "separate music volume preference missing"),
        (r"MusicDirector\.Instance\.SetVolume", "music volume is not wired into settings"),
        (r"AddComponent<MusicDirector>", "MusicDirector is not bootstrapped"),
    ]
    combined = director + "\n" + menu + "\n" + bootstrap
    for pattern, message in checks:
        if not re.search(pattern, combined):
            errors.append(message)
    if director.count("AddComponent<AudioSource>") != 1:
        errors.append("MusicDirector must add its two AudioSources in one controlled loop")
    if "AudioSource" in director and director.count("layers[") < 4:
        errors.append("MusicDirector crossfade layers are not used")


def main():
    parser = argparse.ArgumentParser(description="Statically verify Aetherfall offline audio assets and integration.")
    parser.add_argument("--report", type=pathlib.Path, help="Write JSON QA report")
    parser.add_argument("--require-voices", action="store_true", help="Fail when the voice pack is absent")
    args = parser.parse_args()
    errors = []
    check_changed_files(errors)
    music = check_music(errors)
    voices = check_voice_inventory(errors)
    check_code(errors)
    if args.require_voices and (not voices or voices["status"] != "VOICE_COVERAGE_OK"):
        errors.append("voice pack required but unavailable")
    report = {
        "status": "AUDIO_QA_OK" if not errors else "AUDIO_QA_FAILED",
        "music": music,
        "voices": voices,
        "errors": errors,
    }
    if args.report:
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    if music:
        print(f"music: {music['tracks']} tracks decoded, license {music['license']}")
    if voices:
        print(f"voices: {voices['lines']} lines, {voices['speakers']} speakers, {voices['status']}")
    if errors:
        for error in errors:
            print("FAIL:", error)
        sys.exit(1)
    print("Audio static verification passed.")
    if voices and voices["status"] == "VOICE_BLOCKED":
        print("VOICE_BLOCKED: no local TTS/decoder toolchain; generator and inventory are reproducible, assets are not claimed as final.")


if __name__ == "__main__":
    main()
