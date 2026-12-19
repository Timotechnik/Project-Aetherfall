#!/usr/bin/env python3
"""Static integration checks for Aetherfall's offline dynamic soundtrack."""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
ERRORS = []


def read(relative):
    path = ROOT / relative
    if not path.exists():
        ERRORS.append(f"missing {relative}")
        return ""
    return path.read_text(encoding="utf-8")


music = read("Assets/Scripts/Audio/MusicDirector.cs")
bootstrap = read("Assets/Scripts/Core/GameExpansionBootstrap.cs")
menu = read("Assets/Scripts/UI/MainMenuAndPauseUI.cs")
game = read("Assets/Scripts/Core/GameManager.cs")
release = read("Tools/verify_release_guardrails.py")
manifest = ROOT / "Assets/Resources/Music/manifest.json"

if manifest.exists():
    import json
    tracks = json.loads(manifest.read_text(encoding="utf-8"))
    if isinstance(tracks, dict):
        tracks = tracks.get("tracks", [])
    if len(tracks) != 15:
        ERRORS.append(f"expected 15 soundtrack tracks, found {len(tracks)}")
else:
    ERRORS.append("missing Assets/Resources/Music/manifest.json")

for source, pattern, message in (
    (music, r"class\s+MusicDirector", "runtime MusicDirector is missing"),
    (bootstrap, r"MusicDirector", "MusicDirector is not bootstrapped"),
    (music, r"Resources\.Load(All)?<AudioClip>", "music resources are not loaded offline"),
    (music, r"AudioSource", "audio source playback is missing"),
    (music, r"crossfade|crossFade|Crossfade", "crossfade behavior is missing"),
    (music, r"DialogueVoice|dialogue|duck", "dialogue music ducking is missing"),
    (music, r"DynamicWeatherAndZones|weather", "weather-aware music context is missing"),
    (music, r"BossMonolithCore|combat", "combat/boss music context is missing"),
    (menu, r"musicVolume", "separate music volume control is missing"),
    (menu, r"PlayerPrefs", "music volume is not persisted locally"),
    (menu, r"MusicDirector\.Instance\.SetVolume", "music volume is not applied"),
    (game, r'"musicVolume"', "music volume is not cleared when deleting local settings"),
    (release, r'"musicVolume"', "music preference is not part of the release guardrails"),
):
    if re.search(pattern, source, re.IGNORECASE) is None:
        ERRORS.append(message)

if ERRORS:
    for error in ERRORS:
        print(f"FAIL: {error}")
    sys.exit(1)

print("Offline soundtrack integration passed: 15 tracks, bootstrap, adaptive mix and local music volume.")