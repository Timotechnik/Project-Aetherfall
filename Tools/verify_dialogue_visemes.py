#!/usr/bin/env python3
"""Static source checks for audio-synchronized dialogue mouth shapes."""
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


timeline = read("Assets/Scripts/Audio/DialogueVisemeTimeline.cs")
voice = read("Assets/Scripts/Audio/DialogueVoice.cs")
cast = read("Assets/Scripts/UI/ConversationCast.cs")
performance = read("Assets/Scripts/Campaign/StoryActorPerformance.cs")
regressions = read("Assets/Editor/DialogueVisemeRegressionChecks.cs")

checks = (
    (timeline, r"enum\s+DialogueViseme\s*\{[^}]*Neutral[^}]*Closed[^}]*Open[^}]*Wide[^}]*Round", "five mouth shapes are missing"),
    (timeline, r"DialogueViseme\s+At\(string text,\s*float playbackTime,\s*float duration\)", "text-timed viseme selection is missing"),
    (timeline, r"playbackTime\s*/\s*duration", "viseme timing is not synchronized to clip playback"),
    (voice, r"DialogueViseme\s+CurrentViseme", "DialogueVoice does not expose a current viseme"),
    (voice, r"DialogueVisemeTimeline\.At\(currentText,\s*source\.time,\s*current\.length\)", "voice playback does not drive viseme timing"),
    (voice, r"currentText\s*=\s*text", "spoken text is not retained for viseme timing"),
    (cast, r"speaks\s*\?\s*voice\.CurrentViseme", "only the active speaker should animate visemes"),
    (performance, r"Perform\(float amplitude,\s*bool speaking,\s*float dt,\s*DialogueViseme", "actor performance does not consume visemes"),
    (performance, r"DialogueViseme\.Round", "rounded mouth shape is not rendered"),
    (performance, r"DialogueViseme\.Wide", "wide mouth shape is not rendered"),
    (performance, r"Time\.unscaledTime", "gesture timing does not work while paused"),
    (regressions, r"zero-duration clip", "invalid clip timing lacks a regression case"),
    (regressions, r"German diphthong", "German speech mapping lacks a regression case"),
)

for source, pattern, message in checks:
    if re.search(pattern, source, re.MULTILINE | re.DOTALL) is None:
        ERRORS.append(message)

if ERRORS:
    for error in ERRORS:
        print(f"FAIL: {error}")
    sys.exit(1)

print("Dialogue viseme wiring passed: audio time, text-derived shapes and unscaled conversation gestures.")