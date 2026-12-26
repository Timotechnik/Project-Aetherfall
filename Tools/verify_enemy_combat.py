#!/usr/bin/env python3
import pathlib
import re
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parents[1]
AI = ROOT / "Assets/Scripts/AI"
ENEMY = AI / "EnemyAI.cs"
PROFILES = AI / "EnemyCombatProfiles.cs"
BOSS = AI / "BossMonolithCore.cs"
FORBIDDEN = (
    "Assets/Scripts/Campaign/CampaignObjectiveRuntime.cs",
)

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


enemy = read(ENEMY)
profiles = read(PROFILES)
boss = read(BOSS)

for source, name in ((enemy, "EnemyAI.cs"), (profiles, "EnemyCombatProfiles.cs"), (boss, "BossMonolithCore.cs")):
    check(source.count("{") == source.count("}"), f"{name}: unbalanced braces")

has(enemy, r"enum CombatState\s*\{[^}]*Patrol[^}]*Investigate[^}]*Approach[^}]*SeekCover[^}]*Telegraph[^}]*Exposed[^}]*Retreat", "EnemyAI.cs: expected combat state machine")
has(enemy, r"EnemyCombatProfiles\.For\(transform\.position\)", "EnemyAI.cs: region profile not selected")
has(enemy, r"FindCover\(", "EnemyAI.cs: cover search missing")
has(enemy, r"HasLineOfSight(From)?\(", "EnemyAI.cs: line-of-sight checks missing")
has(enemy, r"CampaignTerrain\.IsInside", "EnemyAI.cs: terrain bounds not enforced")
has(enemy, r"SphereCast", "EnemyAI.cs: obstacle avoidance missing")
has(enemy, r"Time\.time < telegraphUntil", "EnemyAI.cs: telegraph window not enforced")
has(enemy, r"state == CombatState\.Exposed \? 1\.6f", "EnemyAI.cs: exposed weak-point multiplier missing")
has(enemy, r"CombatState\.Retreat", "EnemyAI.cs: retreat state missing")
has(enemy, r"WeaponSystem\.LastShotTime", "EnemyAI.cs: gunshot perception missing")
has(enemy, r"for \(int i = 0; i < 8; i\+\+\)", "EnemyAI.cs: bounded patrol sampling missing")
has(enemy, r"GetComponentInParent<PlayerController>\(\) == player", "EnemyAI.cs: ranged hit must verify player is first hit")

has(profiles, r"new EnemyCombatProfile\(\"Hafen\"", "EnemyCombatProfiles.cs: Hafen profile missing")
has(profiles, r"new EnemyCombatProfile\(\"Monolith\"", "EnemyCombatProfiles.cs: Monolith profile missing")
check(len(re.findall(r"new EnemyCombatProfile\(", profiles)) == 5, "EnemyCombatProfiles.cs: expected five regional profiles")

has(boss, r"currentPhase == 1[\s\S]*currentPhase = 2[\s\S]*currentPhase == 2[\s\S]*currentPhase = 3", "BossMonolithCore.cs: three-phase progression changed")
has(boss, r"if \(!completionReported\)[\s\S]{0,250}completionReported = true;[\s\S]{0,250}ReportBossDefeated\(\)", "BossMonolithCore.cs: completion report is not guarded exactly once")
check(boss.count("ReportBossDefeated()") == 1, "BossMonolithCore.cs: expected exactly one completion report call")
has(boss, r"telegraphUntil", "BossMonolithCore.cs: boss telegraph missing")
has(boss, r"HasLineOfSight\(player\.transform\.position\)", "BossMonolithCore.cs: boss line-of-sight gate missing")
has(boss, r"encounterVariant", "BossMonolithCore.cs: encounter variation missing")
# Merge regression: retain the actual warning/cleanup path, not just a status string.
for token in ("lockedDirection", "Vector3 direction = lockedDirection", "warningTimer", "ClearEncounterObjects()", "ResetEncounter()", "sightProbe.ClearSight", "BossDestructionVisual.Spawn", "projectile.owner=this", "owner.Fighting", "public string Status"):
    check(token in boss, "BossMonolithCore.cs: missing encounter behavior " + token)
check("archon.Fighting" in (ROOT/"Assets/Scripts/UI/GameHUD.cs").read_text(), "boss warning is not connected to HUD")
has(boss, r"projectile\.damage = 14f \+ currentPhase \* 5f", "BossMonolithCore.cs: phase-scaled projectile damage missing")

try:
    changed = subprocess.run(
        ["git", "-C", str(ROOT), "diff", "--name-only", "--", *FORBIDDEN],
        check=False,
        capture_output=True,
        text=True,
    )
    check(not changed.stdout.strip(), "forbidden campaign objective runtime was modified")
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
