#!/usr/bin/env python3
"""Check stable per-role visual profiles for the complete speaker roster."""
import json
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
ERRORS = []
VOICE_DATA = ROOT / "audio-qa/voice-inventory.json"
DESIGN = ROOT / "Assets/Scripts/Campaign/StoryActorDesign.cs"
ACTOR = ROOT / "Assets/Scripts/Campaign/StoryActor.cs"
REGRESSION = ROOT / "Assets/Editor/StoryActorDesignRegressionChecks.cs"
PERFORMANCE = ROOT / "Assets/Scripts/Campaign/StoryActorPerformance.cs"
WORLD_GENERATOR = ROOT / "Assets/Scripts/World/WorldGenerator.cs"
WORLD_VISUALS = ROOT / "Assets/Scripts/World/WorldVisuals.cs"


def require(condition, message):
    if not condition:
        ERRORS.append(message)


if VOICE_DATA.exists():
    voice_inventory = json.loads(VOICE_DATA.read_text(encoding="utf-8"))
    speakers = voice_inventory.get("bySpeaker", {})
else:
    speakers = {}
    ERRORS.append("missing audio-qa/voice-inventory.json")

design = DESIGN.read_text(encoding="utf-8") if DESIGN.exists() else ""
actor = ACTOR.read_text(encoding="utf-8") if ACTOR.exists() else ""
regression = REGRESSION.read_text(encoding="utf-8") if REGRESSION.exists() else ""
performance = PERFORMANCE.read_text(encoding="utf-8") if PERFORMANCE.exists() else ""
world_generator = WORLD_GENERATOR.read_text(encoding="utf-8") if WORLD_GENERATOR.exists() else ""
world_visuals = WORLD_VISUALS.read_text(encoding="utf-8") if WORLD_VISUALS.exists() else ""
if not design:
    ERRORS.append("missing StoryActorDesign.cs")
if not regression:
    ERRORS.append("missing StoryActorDesignRegressionChecks.cs")

main_roles = ("Kaelen", "Lyra", "Nera", "Selin", "Yara", "Meret", "Bo", "Imani", "Mara", "Tarek", "Vex")
named_profiles = set(re.findall(r'case\s+"([^"]+)"\s*:', design))
for role in main_roles:
    require(role in named_profiles, f"missing named character profile: {role}")
for role in speakers:
    require(role in design or "Fallback(name" in design, f"no profile or stable fallback for speaker: {role}")

require(len(speakers) == 51, f"expected 51 speakers, found {len(speakers)}")
require("StoryActorDesign.For(name)" in actor, "StoryActor does not use role profiles")
require("noseWidth*.45f" in actor and "new Vector3(.025f,.025f,.008f)" in actor,
        "story actor cheeks and nose exceed the refined facial proportions")
require('PrimitiveType.Capsule,"Seitenscheitel"' in actor and "sidePart.localRotation" in actor,
        "story actor side part must be a compact swept lock")
require("Linker Mundwinkel" in actor and "Rechter Mundwinkel" in actor and
        "Linker Mundwinkel" in performance and "Rechter Mundwinkel" in performance and
        "ApplyFacialPose" in performance,
        "story actors must create and animate separate mouth corners")
require("ClassifyEmotion" in performance and "SetEmotion" in performance and
        "Linke Augenbraue" in performance and "Rechte Augenbraue" in performance,
        "story actors must animate brows from dialogue expression")
require("float dt=Time.unscaledDeltaTime" in performance and "Time.deltaTime<=0f" not in performance,
        "story actor expressions must continue during paused gameplay")
require("RequireEmotion" in regression and '"Angry"' in regression,
        "emotion classifier regression coverage missing")
require("Stature" in design and "Build" in design and "HairStyle" in design,
        "profile must vary silhouette, body shape and hair")
require("WorldVisuals.SharedPrimitive" in world_generator and "WorldVisuals.SetColor" in world_generator and
        "MaterialPropertyBlock" in world_visuals, "role colors do not use shared primitive materials")
require("story roles" in regression, "regression does not verify the full speaker roster")

if ERRORS:
    for error in ERRORS:
        print(f"FAIL: {error}")
    sys.exit(1)

print("Story actor profiles passed: 51 roles, named protagonists, stable fallback and silhouette parameters.")