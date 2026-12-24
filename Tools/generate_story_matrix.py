#!/usr/bin/env python3
"""Generate and validate the source-backed campaign objective matrix."""

import argparse
import csv
import hashlib
import io
from pathlib import Path
import re
import sys


ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "Assets" / "Resources"
OUTPUT = ROOT / "docs" / "JUNIE-STORY-MATRIX.csv"
HASH_BASELINE = ROOT / "docs" / "JUNIE-STORY-TEXT-HASHES.md"

OBJECTIVE_NAMES = {
    "T": "Talk",
    "S": "Scan",
    "R": "Repair",
    "K": "Kinetic",
    "D": "Defense",
    "E": "Escort",
    "B": "Boss",
    "X": "Landmark",
}

RUNTIME_CALLS = {
    "T": "CampaignObjectiveRuntime.Update → CampaignDirector.BeginConversation → CampaignConversation → FinishObjective",
    "S": "CampaignObjectiveRuntime.Update → Scan/InvestigationObjective.Update → CollectEvidence/OpenInvestigation → FinishObjective",
    "R": "CampaignObjectiveRuntime.Update → RepairPuzzle or MissionFieldwork.Tick → FinishObjective",
    "K": "CampaignObjectiveRuntime.UpdateCargo → FreightHandling.Delivered → FinishObjective",
    "D": "CampaignObjectiveRuntime.UpdateDefense/SpawnWave → FinishObjective",
    "E": "CampaignObjectiveRuntime.UpdateEscort → FinishObjective",
    "B": "BossMonolithCore.TakeDamage → CampaignDirector.ReportBossDefeated → FinishObjective",
    "X": "CampaignObjectiveRuntime.Update → ChapterLandmark.Tick (Use/Carry/Board/Arrive/Cross) → FinishObjective",
}

SAVE_FIELDS = {
    "D": "defenses[id,cleared,seconds]",
    "B": "Boss phase is encounter-local; missionProgress is written on defeat",
    "X": "Landmark substeps are encounter-local; missionProgress is written after the route",
}

HEADERS = [
    "chapter",
    "mission_id",
    "mission_kind",
    "mission_title",
    "prerequisites",
    "objective_index",
    "objective_token",
    "runtime_kind",
    "site_id",
    "site",
    "instruction",
    "authored_result",
    "primary_speaker",
    "dialogue_scene",
    "choice_branches",
    "investigation",
    "fieldwork",
    "mission_outcome_and_reward",
    "save_fields",
    "runtime_call_chain",
    "test_evidence",
    "source",
]


def fail(message):
    raise ValueError(message)


def read_campaign():
    sites = {}
    missions = []
    previous_main = None
    chapter = None
    current = None

    for path in sorted((RESOURCES / "Campaign").glob("*.txt")):
        for line_number, raw in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
            if not raw.strip():
                continue
            fields = raw.strip().split("|")
            kind = fields[0]
            if kind == "H":
                if len(fields) != 3:
                    fail(f"{path.name}:{line_number}: invalid chapter header")
                chapter = int(fields[1])
            elif kind == "L":
                if chapter is None or len(fields) != 5:
                    fail(f"{path.name}:{line_number}: invalid site record")
                sites[(chapter, fields[1])] = fields[2]
            elif kind in ("M", "N"):
                if len(fields) != 7:
                    fail(f"{path.name}:{line_number}: invalid mission record")
                prerequisites = fields[4].split(",") if fields[4] else []
                if kind == "M" and not prerequisites and previous_main:
                    prerequisites = [previous_main]
                current = {
                    "id": fields[1],
                    "chapter": chapter,
                    "kind": kind,
                    "title": fields[2],
                    "prerequisites": prerequisites,
                    "outcome": fields[6],
                    "source": f"{path.relative_to(ROOT)}:{line_number}",
                    "objectives": [],
                }
                missions.append(current)
                if kind == "M":
                    previous_main = fields[1]
            else:
                if current is None or len(fields) != 4 or kind not in OBJECTIVE_NAMES:
                    fail(f"{path.name}:{line_number}: invalid objective record")
                current["objectives"].append({
                    "token": kind,
                    "site_id": fields[1],
                    "instruction": fields[2],
                    "result": fields[3],
                    "source": f"{path.relative_to(ROOT)}:{line_number}",
                })

    if len(missions) != 86 or sum(len(mission["objectives"]) for mission in missions) != 264:
        fail("campaign baseline must contain 86 missions and 264 objectives")
    if len(sites) != 70:
        fail("campaign baseline must contain 70 sites")
    for mission in missions:
        if not mission["objectives"]:
            fail(f"{mission['id']} has no objectives")
        for objective in mission["objectives"]:
            if (mission["chapter"], objective["site_id"]) not in sites:
                fail(f"{mission['id']}: unknown site {objective['site_id']}")
            objective["site"] = sites[(mission["chapter"], objective["site_id"])]
        for prerequisite in mission["prerequisites"]:
            if prerequisite not in {entry["id"] for entry in missions}:
                fail(f"{mission['id']}: unknown prerequisite {prerequisite}")
    return missions


def read_dialogues():
    scenes = {}
    active = None
    for path in sorted((RESOURCES / "Dialogue").glob("*.txt")):
        for line_number, raw in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
            if not raw.strip():
                continue
            fields = raw.strip().split("|")
            if fields[0] == "D":
                active = (fields[1], int(fields[2]) - 1)
                if active in scenes:
                    fail(f"duplicate dialogue scene: {active}")
                scenes[active] = {
                    "speaker": fields[3],
                    "choices": [],
                    "source": f"{path.relative_to(ROOT)}:{line_number}",
                }
            elif fields[0] == "C":
                if active is None:
                    fail(f"{path.name}:{line_number}: choice without dialogue")
                scenes[active]["choices"].append(f"{fields[1]}={fields[2]}: {fields[3]}")
    return scenes


def read_investigations():
    cases = {}
    for path in sorted((RESOURCES / "Investigations").glob("*.txt")):
        active = None
        for line_number, raw in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
            if not raw.strip():
                continue
            fields = raw.strip().split("|")
            if fields[0] == "I":
                active = (fields[1], int(fields[2]) - 1)
                if active in cases:
                    fail(f"duplicate investigation case: {active}")
                cases[active] = {
                    "title": fields[3],
                    "question": fields[4],
                    "clues": [],
                    "conclusions": [],
                    "source": f"{path.relative_to(ROOT)}:{line_number}",
                }
            elif fields[0] in ("D", "F", "P"):
                if active is None:
                    fail(f"{path.name}:{line_number}: clue without investigation")
                cases[active]["clues"].append(f"{fields[3]}: {fields[4]}")
            elif fields[0] == "A":
                if active is None:
                    fail(f"{path.name}:{line_number}: conclusion without investigation")
                label = "correct" if fields[1] == "1" else "incorrect"
                cases[active]["conclusions"].append(f"{label}: {fields[2]}")
    return cases


def read_fieldwork():
    profiles = {}
    for line_number, raw in enumerate((RESOURCES / "MissionFieldwork.txt").read_text(encoding="utf-8").splitlines(), 1):
        if not raw.strip():
            continue
        fields = raw.strip().split("|")
        if len(fields) != 9 or fields[0] != "F":
            fail(f"MissionFieldwork.txt:{line_number}: invalid profile")
        key = (fields[1], int(fields[2]) - 1)
        if key in profiles:
            fail(f"duplicate fieldwork profile: {key}")
        profiles[key] = {
            "mode": fields[3],
            "rotation": fields[4],
            "labels": fields[5:8],
            "hint": fields[8],
            "source": f"Assets/Resources/MissionFieldwork.txt:{line_number}",
        }
    if len({mission_id for mission_id, _ in profiles}) != 86:
        fail("fieldwork profiles must cover all 86 missions")
    return profiles


def read_fieldwork_findings():
    findings = {}
    path = RESOURCES / "FieldworkFindings.txt"
    for line_number, raw in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        if not raw.strip():
            continue
        fields = raw.strip().split("|")
        if len(fields) != 10 or fields[0] != "Q":
            fail(f"FieldworkFindings.txt:{line_number}: invalid finding")
        key = (fields[1], int(fields[2]) - 1)
        if key in findings:
            fail(f"duplicate fieldwork finding: {key}")
        findings[key] = {
            "question": fields[6],
            "correct": fields[7],
            "incorrect": fields[8:10],
            "clues": fields[3:6],
            "source": f"{path.relative_to(ROOT)}:{line_number}",
        }
    return findings


def runtime_test_evidence(token):
    tests = "verify_campaign.py (data/bindings); verify_mission_routes.py (routes); SaveRegressionChecks.cs (save validator)"
    if token == "R":
        tests += "; CampaignPuzzleRegressionChecks.cs (repair puzzle math)"
    return tests + "; no automated per-objective Unity E2E test"


def reward_text(mission):
    if mission["kind"] == "M":
        return f"{mission['outcome']} | main completion: one-time upgrade core and reserve ammo, XP/level; heal at chapter transition"
    return f"{mission['outcome']} | side completion: XP/level and eligible epilogue contribution"


def save_text(mission, objective, investigation, profile, scene):
    fields = ["missionProgress[id,completedSteps]", "trackedMissionId", "characterExperience", "characterLevel"]
    token = objective["token"]
    extras = []
    if token in SAVE_FIELDS:
        extras.append(SAVE_FIELDS[token])
    if token == "K" and profile and profile["mode"] == "K":
        extras.append("inspectedFreight[id] if the fieldwork checkpoint is reachable")
    if profile:
        extras.append("fieldworkProgress[id,stage]")
    if investigation:
        extras.append("investigationProgress[id,mask]")
    if scene and scene["choices"]:
        extras.append("storyDecisions[id,value] when chosen")
    if mission["kind"] == "M":
        extras.append("claimedRewardIds/inventory/weapon reserve on mission completion")
    for field in extras:
        if field not in fields:
            fields.append(field)
    return "; ".join(fields)


def runtime_call_chain(objective, investigation, profile):
    token = objective["token"]
    mode = profile["mode"] if profile else None
    if token == "S":
        if mode == "S":
            return "CampaignObjectiveRuntime.Update → MissionFieldwork.Tick/OpenFieldReview → FinishObjective"
        if mode == "I" and investigation:
            return "CampaignObjectiveRuntime.Update → MissionFieldwork.Tick → InvestigationObjective.Update → CollectEvidence/OpenInvestigation → FinishObjective"
        if investigation:
            return "CampaignObjectiveRuntime.Update → InvestigationObjective.Update → CollectEvidence/OpenInvestigation → FinishObjective"
        return "CampaignObjectiveRuntime.Update scanCount → FinishObjective"
    if token == "R" and mode == "R":
        return "CampaignObjectiveRuntime.Update → MissionFieldwork.Tick/OpenFieldReview → FinishObjective"
    if token == "K" and mode == "K":
        return "CampaignObjectiveRuntime.Update → MissionFieldwork.Tick → UpdateCargo/FreightHandling.Delivered → FinishObjective"
    if token == "D" and mode == "D":
        return "CampaignObjectiveRuntime.Update → MissionFieldwork.Tick → UpdateDefense/SpawnWave → FinishObjective"
    if token == "E" and mode == "E":
        return "CampaignObjectiveRuntime.Update → MissionFieldwork.Tick → UpdateEscort → FinishObjective"
    return RUNTIME_CALLS[token]


def matrix_text():
    missions = read_campaign()
    dialogues = read_dialogues()
    investigations = read_investigations()
    fieldwork = read_fieldwork()
    fieldwork_findings = read_fieldwork_findings()
    objective_keys = set()
    dialogue_keys = set(dialogues)
    rows = []

    for mission in missions:
        for index, objective in enumerate(mission["objectives"]):
            key = (mission["id"], index)
            objective_keys.add(key)
            scene = dialogues.get(key)
            investigation = investigations.get(key)
            profile = fieldwork.get(key)
            finding = fieldwork_findings.get(key)
            if objective["token"] == "T" and scene is None:
                fail(f"{mission['id']}/{index + 1}: talk objective has no authored dialogue")
            if scene and objective["token"] != "T":
                fail(f"{mission['id']}/{index + 1}: dialogue is not bound to a Talk objective")
            if investigation and objective["token"] != "S":
                fail(f"{mission['id']}/{index + 1}: investigation is not bound to a Scan objective")
            if profile and profile["mode"] == "I" and not investigation:
                fail(f"{mission['id']}/{index + 1}: investigation fieldwork has no case")

            choices = "; ".join(scene["choices"]) if scene and scene["choices"] else ""
            case = ""
            if investigation:
                case = (f"{investigation['title']}: {investigation['question']} | clues: "
                        + " / ".join(investigation["clues"]) + " | conclusions: "
                        + " / ".join(investigation["conclusions"]))
            elif finding:
                case = (f"{finding['question']} | clues: " + " / ".join(finding["clues"])
                        + " | correct: " + finding["correct"] + " | alternatives: "
                        + " / ".join(finding["incorrect"]))
            profile_text = ""
            if profile:
                profile_text = (f"{profile['mode']} · rotation {profile['rotation']} · "
                                + " / ".join(profile["labels"]) + f" · hint: {profile['hint']}")

            sources = [objective["source"]]
            for record in (scene, investigation, profile, finding):
                if record:
                    sources.append(record["source"])

            rows.append([
                mission["chapter"],
                mission["id"],
                mission["kind"],
                mission["title"],
                ",".join(mission["prerequisites"]),
                index + 1,
                objective["token"],
                OBJECTIVE_NAMES[objective["token"]],
                objective["site_id"],
                objective["site"],
                objective["instruction"],
                objective["result"],
                scene["speaker"] if scene else "",
                scene["source"] if scene else "",
                choices,
                case,
                profile_text,
                reward_text(mission),
                save_text(mission, objective, investigation, profile, scene),
                runtime_call_chain(objective, investigation, profile),
                runtime_test_evidence(objective["token"]),
                "; ".join(sources),
            ])

    if len(dialogue_keys - objective_keys) != 0:
        fail("dialogue scene refers to an objective not present in the campaign")
    talk_keys = {(mission["id"], index) for mission in missions
                 for index, objective in enumerate(mission["objectives"]) if objective["token"] == "T"}
    if dialogue_keys != talk_keys:
        fail(f"dialogue binding mismatch: talk={len(talk_keys)} scenes={len(dialogue_keys)}")
    if len(investigations) != 15:
        fail("investigation baseline must contain 15 cases")
    if len(fieldwork) != 86:
        fail("fieldwork baseline must contain 86 profiles")

    stream = io.StringIO(newline="")
    writer = csv.writer(stream, lineterminator="\n")
    writer.writerow(HEADERS)
    writer.writerows(rows)
    return stream.getvalue(), len(rows)


def verify_hash_baseline():
    pattern = re.compile(r"\| `([^`]+)` \| `([0-9a-f]{64})` \|")
    records = []
    for line in HASH_BASELINE.read_text(encoding="utf-8").splitlines():
        if not line.startswith("| `Assets/Resources/"):
            continue
        match = pattern.fullmatch(line)
        if not match:
            fail("malformed story hash row: " + line)
        records.append(match.groups())
    if len(records) != 30:
        fail(f"story text hash baseline lists {len(records)} files, expected 30")
    for relative, expected in records:
        actual = hashlib.sha256((ROOT / relative).read_bytes()).hexdigest()
        if actual != expected:
            fail(f"story text changed: {relative}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="fail if the checked-in matrix is stale")
    args = parser.parse_args()
    verify_hash_baseline()
    expected, count = matrix_text()
    if args.check:
        if not OUTPUT.exists() or OUTPUT.read_text(encoding="utf-8") != expected:
            print(f"Story matrix is stale or missing: {OUTPUT.relative_to(ROOT)}", file=sys.stderr)
            return 1
        print(f"STORY MATRIX PASS: {count} objective rows, 86 missions, 70 sites, 30 unchanged story texts")
        return 0
    OUTPUT.write_text(expected, encoding="utf-8", newline="")
    print(f"Generated {OUTPUT.relative_to(ROOT)}: {count} objectives from source data")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())