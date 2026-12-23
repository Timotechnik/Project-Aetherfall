#!/usr/bin/env python3
"""Static source checks for regional enemy combat and the Archon encounter."""
from collections import Counter
import pathlib
import re
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
AI = ROOT / "Assets/Scripts/AI"
OBJECTIVE_RUNTIME = "Assets/Scripts/Campaign/CampaignObjectiveRuntime.cs"
ALLOWED_REPAIR_PUZZLE_CHANGES = Counter((
    "+        private int repairCode;",
    "-                    int serial = int.Parse(mission.Id.Substring(1)) + index + mission.Chapter;",
    "-                    correctFrequency = 2 + serial % 4;",
    "-                    correctPower = 1 + serial % 3;",
    "+                    repairCode = int.Parse(mission.Id.Substring(1)) + index + mission.Chapter;",
    "+                    correctFrequency = RepairPuzzle.ChannelSetting(repairCode);",
    "+                    correctPower = RepairPuzzle.PowerSetting(repairCode);",
    '-                        Prompt = $"Aktion · Einspeisung ({powerSetting + 1}/4). Relaismarke: {correctPower + 1}";',
    '+                        Prompt = $"Aktion · Einspeisung ({powerSetting + 1}/4). {RepairPuzzle.PowerHint(repairCode)}";',
    '-                        Prompt = $"Aktion · Kanal wechseln ({currentFrequency + 1}/6). Wartungsmarke: {correctFrequency + 1}";',
    '+                        Prompt = $"Aktion · Kanal wechseln ({currentFrequency + 1}/6). {RepairPuzzle.ChannelHint(repairCode)}";',
))

errors = []


def check(condition, message):
    if not condition:
        errors.append(message)


def read(path):
    if not path.exists():
        errors.append(f"missing file: {path.relative_to(ROOT)}")
        return ""
    return path.read_text(encoding="utf-8")


def has(source, pattern, label):
    check(re.search(pattern, source, re.MULTILINE | re.DOTALL) is not None, label)


enemy = read(AI / "EnemyAI.cs")
profiles = read(AI / "EnemyCombatProfiles.cs")
boss = read(AI / "BossMonolithCore.cs")
collision = read(AI / "EnemyCollisionProbe.cs")

for source, name in ((enemy, "EnemyAI.cs"), (profiles, "EnemyCombatProfiles.cs"),
                     (boss, "BossMonolithCore.cs"), (collision, "EnemyCollisionProbe.cs")):
    check(source.count("{") == source.count("}"), f"{name}: unbalanced braces")

has(enemy, r"enum CombatState\s*\{[^}]*Patrol[^}]*Investigate[^}]*Approach[^}]*SeekCover[^}]*Telegraph[^}]*Exposed[^}]*Retreat", "EnemyAI.cs: expected combat state machine")
has(enemy, r"EnemyCombatProfiles\.For\(transform\.position\)", "EnemyAI.cs: region profile not selected")
has(enemy, r"FindCover\(", "EnemyAI.cs: cover search missing")
has(enemy, r"HasLineOfSight(From)?\(", "EnemyAI.cs: line-of-sight checks missing")
has(enemy, r"CampaignTerrain\.IsInside", "EnemyAI.cs: terrain bounds not enforced")
has(enemy, r"collisionProbe\.TryStep", "EnemyAI.cs: collision-safe movement missing")
has(enemy, r"Time\.time\s*<\s*telegraphUntil", "EnemyAI.cs: telegraph window not enforced")
has(enemy, r"state\s*==\s*CombatState\.Exposed\s*\?\s*1\.6f", "EnemyAI.cs: exposed weak-point multiplier missing")
has(enemy, r"CombatState\.Retreat", "EnemyAI.cs: retreat state missing")
has(enemy, r"WeaponSystem\.LastShotTime", "EnemyAI.cs: gunshot perception missing")
has(enemy, r"for\s*\(int i\s*=\s*0;\s*i\s*<\s*8;\s*i\+\+\)", "EnemyAI.cs: bounded patrol sampling missing")
has(enemy, r"collisionProbe\.ClearSight\([^;]*player\.transform", "EnemyAI.cs: sight check must allow the target player collider")
has(collision, r"!Target\(hits\[i\]\.collider, allowedTarget\)", "EnemyCollisionProbe.cs: LOS target filtering missing")
has(collision, r"!CampaignTerrain\.IsInside\(next\)", "EnemyCollisionProbe.cs: movement boundary check missing")

has(profiles, r'new EnemyCombatProfile\("Hafen"', "EnemyCombatProfiles.cs: Hafen profile missing")
has(profiles, r'new EnemyCombatProfile\("Monolith"', "EnemyCombatProfiles.cs: Monolith profile missing")
has(profiles, r"WorldAtlas\.Current", "EnemyCombatProfiles.cs: campaign atlas integration missing")
has(profiles, r"place\.Site\.Chapter", "EnemyCombatProfiles.cs: region must follow the nearest site's chapter")
has(profiles, r"RegionCenters", "EnemyCombatProfiles.cs: atlas-less fallback missing")
profile_values = re.findall(
    r'new EnemyCombatProfile\("([^"]+)",\s*(\d+),\s*([\d.]+)f,\s*([\d.]+)f,\s*([\d.]+)f,\s*([\d.]+)f,\s*([\d.]+)f,\s*([\d.]+)f,\s*([\d.]+)f,\s*(true|false),',
    profiles,
)
check(len(profile_values) == 5, "EnemyCombatProfiles.cs: expected five complete regional profiles")
if len(profile_values) == 5:
    names = [entry[0] for entry in profile_values]
    difficulties = [int(entry[1]) for entry in profile_values]
    detection = [float(entry[2]) for entry in profile_values]
    telegraphs = [float(entry[5]) for entry in profile_values]
    check(names == ["Hafen", "Kristallbrueche", "Industrie", "Oberstadt", "Monolith"],
          "EnemyCombatProfiles.cs: region order or names changed")
    check(difficulties == [1, 2, 3, 4, 5], "EnemyCombatProfiles.cs: difficulty progression changed")
    check(detection == sorted(detection), "EnemyCombatProfiles.cs: detection ranges must not decrease")
    check(all(value > 0.0 for entry in profile_values for value in map(float, entry[2:9])),
          "EnemyCombatProfiles.cs: profile ranges and timing values must be positive")
    check(all(0.0 < float(entry[7]) < .5 for entry in profile_values),
          "EnemyCombatProfiles.cs: retreat health fractions must remain bounded")
    check(telegraphs == sorted(telegraphs, reverse=True),
          "EnemyCombatProfiles.cs: higher difficulty must not lengthen attack telegraphs")

has(boss, r"currentPhase == 1[\s\S]*currentPhase = 2[\s\S]*currentPhase == 2[\s\S]*currentPhase = 3", "BossMonolithCore.cs: three-phase progression changed")
has(boss, r"if\s*\(!completionReported\)[\s\S]{0,250}completionReported\s*=\s*true;[\s\S]{0,250}ReportBossDefeated\(\)", "BossMonolithCore.cs: completion report is not guarded exactly once")
check(boss.count("ReportBossDefeated()") == 1, "BossMonolithCore.cs: expected exactly one completion report call")
has(boss, r"telegraphUntil", "BossMonolithCore.cs: boss telegraph missing")
has(boss, r"HasLineOfSight\(player\.transform\.position\)", "BossMonolithCore.cs: boss line-of-sight gate missing")
has(boss, r"sightProbe\.ClearSight\([^;]*player\.transform", "BossMonolithCore.cs: target-aware line-of-sight check missing")
has(boss, r"encounterVariant", "BossMonolithCore.cs: encounter variation missing")
has(boss, r"projectile\.damage\s*=\s*14f\s*\+\s*currentPhase\s*\*\s*5f", "BossMonolithCore.cs: phase-scaled projectile damage missing")
has(boss, r"player\.TakeDamage\(damage\)", "BossMonolithCore.cs: projectile phase damage not applied")

try:
    diff = subprocess.run(
        ["git", "-C", str(ROOT), "diff", "--unified=0", "--", OBJECTIVE_RUNTIME],
        check=False,
        capture_output=True,
        text=True,
    )
    changed_lines = [line for line in diff.stdout.splitlines()
                     if line.startswith(("+", "-")) and not line.startswith(("+++", "---"))]
    check(not changed_lines or Counter(changed_lines) == ALLOWED_REPAIR_PUZZLE_CHANGES,
          "campaign objective runtime changes must stay within the repair-puzzle hint update")
except OSError:
    pass

if errors:
    for error in errors:
        print(f"FAIL: {error}")
    sys.exit(1)

print("Enemy combat static verification passed.")
print("Regional profiles: 5")
print("Enemy states: Patrol, Investigate, Approach, SeekCover, Telegraph, Exposed, Retreat")
print("Boss phases: 3, completion guarded once")