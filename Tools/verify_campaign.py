#!/usr/bin/env python3
"""Check campaign content and save identifiers without running Unity or starting an export."""

from collections import Counter
from pathlib import Path
import math
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "Assets" / "Resources"


def read_rows(folder):
    for path in sorted((RESOURCES / folder).glob("*.txt")):
        for index, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
            if line.strip():
                yield path.name, index, line.strip().split("|")


def require(ok, message):
    if not ok:
        raise ValueError(message)


def campaign_content():
    counts = Counter()
    sites = {}
    quests = {}
    objectives = []
    previous_main = None
    chapter = None
    current = None
    minutes = 0
    chapters = set()
    positions = set()
    titles = set()
    for name, line, fields in read_rows("Campaign"):
        kind = fields[0]
        if kind == "H":
            require(len(fields)==3 and all(fields), f"{name}:{line}: Kapitelkopf")
            chapter = int(fields[1])
            require(chapter in range(1,6) and chapter not in chapters, f"{name}:{line}: Kapitel-ID")
            chapters.add(chapter)
            current = None
        elif kind == "L":
            require(chapter is not None and len(fields)==5 and all(fields), f"{name}:{line}: Ortsprofil")
            key = chapter, fields[1]
            require(key not in sites, f"{name}:{line}: doppelter Ort")
            x, z = float(fields[3]), float(fields[4])
            require(math.isfinite(x) and math.isfinite(z) and -1150 < x < 1250 and -850 < z < 950,
                    f"{name}:{line}: Missionsort außerhalb der Welt")
            require(bool(fields[2].strip()), f"{name}:{line}: leerer Ortsname")
            require((x,z) not in positions, f"{name}:{line}: identische Ortskoordinaten")
            positions.add((x,z))
            sites[key] = (fields[2], x, z)
        elif kind in ("M", "N"):
            require(len(fields)==7 and all(fields[i].strip() for i in (1,2,3,5,6)), f"{name}:{line}: Missionsprofil")
            identity = fields[1]
            require(re.fullmatch(r"[HN][0-9]{2}",identity) and identity.startswith("H" if kind=="M" else "N"), f"{name}:{line}: Missions-ID")
            require(int(fields[3])>0, f"{name}:{line}: Missionsdauer")
            require(fields[2] not in titles, f"{name}:{line}: doppelter Missionstitel")
            titles.add(fields[2])
            require(identity not in quests, f"{name}:{line}: doppelte Mission {identity}")
            counts[chapter, kind] += 1
            minutes += int(fields[3])
            dependencies = fields[4].split(",") if fields[4] else [previous_main] if kind == "M" and previous_main else []
            current = {"id": identity, "chapter": chapter, "kind": kind, "dependencies": dependencies, "objectives": []}
            quests[identity] = current
            if kind == "M":
                require(dependencies == ([previous_main] if previous_main else []), f"{identity} ist außerhalb der Hauptkette")
                previous_main = identity
        else:
            require(current is not None and kind in set("TSRKDEBX"), f"{name}:{line}: unbekanntes Missionsziel")
            require(len(fields)==4 and all(fields), f"{name}:{line}: unvollständiges Missionsziel")
            key = chapter, fields[1]
            require(key in sites, f"{name}:{line}: unbekannter Zielort")
            current["objectives"].append((kind, key))
            objectives.append((current["id"], kind))
    require(chapters==set(range(1,6)), "Kapitel fehlen")
    require(set(quests)=={f'H{i:02}' for i in range(1,31)} | {f'N{i:02}' for i in range(1,57)}, "Missionskennungen unvollständig")
    require(len(objectives)==264, "Teilzielbestand verändert")
    require(len(sites) == 70 and len(quests) == 86, "Falsche Anzahl an Orten oder Missionen")
    require(all(counts[item, "M"] == 6 and counts[item, "N"] == (12 if item == 1 else 11)
                for item in range(1, 6)), "Falsche Kapitelverteilung")
    require(minutes == 2100, "Das redaktionelle Zeitbudget beträgt nicht 2.100 Minuten")
    require(all(len(quest["objectives"]) >= (4 if quest["kind"] == "M" else 2) for quest in quests.values()),
            "Mission ohne ausreichende Teilziele")
    require({identity for identity, kind in objectives if kind == "X"} == {"H06", "H12", "H18", "H24", "H30"},
            "Kapitelhöhepunkte fehlen")
    require([identity for identity, kind in objectives if kind == "B"] == ["H29"], "Boss fehlt oder hat falschen Standort")
    done = set()
    while len(done) < len(quests):
        layer = {q["id"] for q in quests.values() if q["id"] not in done and set(q["dependencies"]) <= done}
        require(layer, f"Nicht erreichbare Missionen: {sorted(quests.keys() - done)}")
        done.update(layer)
    return quests, sites, len(objectives)


def expected_objective(quests, key, kind):
    quest, number = key
    steps = quests.get(quest, {}).get("objectives", [])
    require(0 < number <= len(steps) and steps[number - 1][0] == kind, f"{quest}/{number}: unerwarteter Zieltyp")
    return steps[number - 1][1]


def dialogue_content(quests):
    conversations = set()
    choices = {}
    reactions = set()
    endings = set()
    normal_lines = set()
    key = None
    previous_file = None
    for name, line, fields in read_rows("Dialogue"):
        if name != previous_file:
            key = None
            previous_file = name
        kind = fields[0]
        widths = {"D":4,"L":3,"C":6,"R":5,"Z":4}
        require(kind in widths and len(fields)==widths[kind] and all(f.strip() for f in fields), f"{name}:{line}: Dialogformat")
        require(kind in ("D","Z") or key is not None, f"{name}:{line}: Dialogkopf fehlt")
        if kind == "D":
            key = fields[1], int(fields[2])
            expected_objective(quests, key, "T")
            require(key not in conversations, f"{name}:{line}: doppeltes Gespräch")
            conversations.add(key)
        elif kind == "L":
            normal_lines.add(key)
        elif kind == "C":
            flag, value = fields[1:3]
            require(value not in choices.get(flag, {}), f"{name}:{line}: doppelte Antwort")
            choices.setdefault(flag, {})[value] = key
        elif kind in ("R", "Z"):
            pair = tuple(fields[1:3])
            if kind == "R":
                reactions.add(pair)
            else:
                require(pair not in endings, f"{name}:{line}: doppelter Entscheidungs-Epilog")
                endings.add(pair)
    require(normal_lines == conversations, "Gespräch ohne unbedingten Einstieg")
    expected = {(q["id"], i) for q in quests.values() for i, (kind, _) in enumerate(q["objectives"], 1) if kind == "T"}
    require(conversations == expected, f"Fehlende Gespräche: {sorted(expected - conversations)}")
    require(len(choices) == 10 and all(len(options) == 2 and len(set(options.values())) == 1 for options in choices.values()),
            "Ungültige Entscheidungspaare")
    selected = {(flag, value) for flag, options in choices.items() for value in options}
    require(selected == reactions == endings, "Mindestens eine Antwort hat keine spätere Reaktion oder keinen Epilog")
    return choices, len(conversations)


def investigation_content(quests):
    files = {}
    for name, line, fields in read_rows("Investigations"):
        if fields[0] == "I":
            key = fields[1], int(fields[2])
            expected_objective(quests, key, "S")
            require(key not in files, f"{name}:{line}: doppelte Ermittlungsakte")
            files[key] = (set(), [])
        elif fields[0] in ("D", "F", "P"):
            marker = (float(fields[1]), float(fields[2]))
            require(all(math.isfinite(axis) for axis in marker), f"{name}:{line}: ungültiger Fundort")
            files[key][0].add(marker)
        else:
            require(fields[0] == "A" and fields[1] in ("0", "1"), f"{name}:{line}: ungültiger Befund")
            files[key][1].append(int(fields[1]))
    require(len(files) == 15 and all(len(clues) == 3 and len(options) == 3 and sum(options) == 1
                                     for clues, options in files.values()), "Unvollständige Ermittlungsakte")
    return len(files)


def settlement_content(quests, anchors, choices):
    chapter_by_name = {(key[0], row[0]): row[1:] for key, row in anchors.items()}
    site_counts = Counter()
    visits = set()
    lines = set()
    current = None
    for name, line, fields in read_rows("Settlements"):
        kind = fields[0]
        if kind == "S":
            require(len(fields) == 8, f"{name}:{line}: unvollständiges Siedlungsprofil")
            chapter = int(fields[1])
            key = (chapter, fields[2])
            require(key in chapter_by_name and fields[6] in quests, f"{name}:{line}: ungültige Ortsfreischaltung")
            base_x, base_z = chapter_by_name[key]
            x = base_x + float(fields[4])
            z = base_z + float(fields[5])
            require(-522 < x < 602 and -250 < z < 600, f"{name}:{line}: Siedlung überschreitet die Weltgrenze")
            current = None
        elif kind == "V":
            require(len(fields) == 7 and fields[5] and fields[6] in quests, f"{name}:{line}: ungültige Begegnung")
            current = fields[1]
            require(current not in visits, f"{name}:{line}: wiederverwendete Begegnungs-ID")
            require(-14 < float(fields[2]) < 14 and -15 < float(fields[3]) < 10, f"{name}:{line}: Person außerhalb des Hofs")
            visits.add(current)
            site_counts[chapter] += 1
        elif kind == "L":
            require(current is not None and len(fields) == 3, f"{name}:{line}: Dialog ohne Begegnung")
            lines.add(current)
        elif kind == "R":
            require(current is not None and len(fields) == 5 and fields[2] in choices.get(fields[1], {}),
                    f"{name}:{line}: unbekannte Entscheidungsreaktion")
        else:
            raise ValueError(f"{name}:{line}: unbekannter Siedlungseintrag")
    require(site_counts == Counter({i: 3 for i in range(1, 6)}) and visits == lines, "Siedlungsprofile sind unvollständig")
    geometry = (ROOT / "Assets/Scripts/Campaign/SettlementArchitecture.cs").read_text(encoding="utf-8")
    used_ids = set(re.findall(r'"([HN][0-9]{2})"', geometry))
    require(used_ids and used_ids <= quests.keys(), "Gebäudezustand verwendet unbekannte Mission")
    return len(site_counts), len(visits)


def world_atlas(sites):
    profiles, edges = {}, set()
    for line in (RESOURCES / "WorldAtlas.txt").read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        row = line.split("|")
        if row[0] == "P":
            key = int(row[1]), row[2]
            require(len(row) == 6 and key in sites and key not in profiles and row[3] == sites[key][0] and row[5],
                    f"Ungültiges Ortsprofil {row}")
            profiles[key] = row[4]
        else:
            require(row[0] == "R" and len(row) == 5, "Ungültige Route")
            a, b = (int(row[1]), row[2]), (int(row[3]), row[4])
            edge = tuple(sorted((a, b)))
            require(a in profiles and b in profiles and a != b and edge not in edges, f"Ungültiger Weg {row}")
            edges.add(edge)
    require(profiles.keys() == sites.keys(), "Atlas enthält nicht alle Orte")
    visited = {next(iter(profiles))}
    while True:
        updated = visited | {b for a, b in edges if a in visited} | {a for a, b in edges if b in visited}
        if updated == visited:
            break
        visited = updated
    require(visited == profiles.keys(), "Nicht erreichbare Atlasorte")
    return len(profiles), len(edges)


def field_archives(sites, quests):
    records, positions, counts = set(), [], Counter()
    between_counts = Counter()
    route_pairs = []
    for line in (RESOURCES / 'WorldAtlas.txt').read_text(encoding='utf-8').splitlines():
        r = line.split('|')
        if r[0] == 'R':
            route_pairs.append((sites[int(r[1]),r[2]], sites[int(r[3]),r[4]]))
    def distance_to_segment(x,z,a,b):
        dx,dz = b[1]-a[1], b[2]-a[2]
        t = max(0,min(1,((x-a[1])*dx+(z-a[2])*dz)/(dx*dx+dz*dz)))
        return math.hypot(x-a[1]-t*dx,z-a[2]-t*dz)
    for line in (RESOURCES / "FieldArchives.txt").read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        row = line.split("|")
        require(len(row) == 8 and row[0] == "D" and all(row), "Ungültiges Feldarchiv")
        chapter, x, z = int(row[2]), float(row[3]), float(row[4])
        require(row[1] not in records and 1 <= chapter <= 5, "Doppelte Archiv-ID")
        require(-1150 < x < 1250 and -850 < z < 950, "Feldarchiv außerhalb der Welt")
        require(all(math.hypot(x-a, z-b) >= 30 for a,b in positions), "Feldarchive überlappen")
        require(min(distance_to_segment(x,z,a,b) for a,b in route_pairs) >= 25, "Archiv liegt auf einer Straße")
        if row[7].startswith("Zwischen "):
            require(any(row[7] in ("Zwischen "+a[0]+" und "+b[0], "Zwischen "+b[0]+" und "+a[0]) for a,b in route_pairs),
                    "Unbekannte Zwischenroute")
            require(min(math.hypot(x-v[1],z-v[2]) for v in sites.values()) >= 100, "Zwischenarchiv zu nah am Missionsort")
            between_counts[chapter] += 1
        else:
            require(any(k[0] == chapter and v[0] == row[7] for k,v in sites.items()), "Unbekannter Archivhinweis")
        records.add(row[1])
        positions.append((x,z))
        counts[chapter] += 1
    require(counts == Counter({i: 6 for i in range(1,6)}), "Feldarchive nicht vollständig")
    require(between_counts == Counter({i: 2 for i in range(1,6)}), "Zwischenarchive nicht vollständig")
    outskirts = {k for k in sites if int(k[1]) >= 9}
    require(len(outskirts) == 25, "Außenorte fehlen")
    used = {k for q in quests.values() if q["kind"] == "N" for _,k in q["objectives"] if k in outskirts}
    require(used == outskirts, "Außenort ohne Nebenmissionsziel")
    require(not any(k in outskirts for q in quests.values() if q["kind"] == "M" for _,k in q["objectives"]),
            "Hauptmission wurde unerwartet verlegt")
    return len(records)


def environment_stories(sites, quests):
    profiles, positions = set(), []
    styles = {"wreck","water","radio","market","signal","rescue","gate","supply","crystal","lab","rail","labor","archive","garden","civic","core"}
    for line in (RESOURCES / "EnvironmentStories.txt").read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        r = line.split("|")
        require(len(r) == 11 and r[0] == "E" and all(r), "Ungültige Umweltgeschichte")
        k = int(r[1]), r[2]
        x,z = float(r[4]),float(r[5])
        require(k in sites and k not in profiles and sites[k][0] == r[3] and r[6] in styles, "Ungültiger Umweltort")
        require(r[7] in quests and quests[r[7]]["chapter"] == k[0], "Fremde Ortsmission")
        require(-1150 < x < 1250 and -850 < z < 950, "Umweltgeschichte außerhalb der Welt")
        require(math.hypot(x-sites[k][1],z-sites[k][2]) <= 105, "Umweltgeschichte zu weit vom Ort")
        require(all(math.hypot(x-a,z-b) >= 18 for a,b in positions), "Umweltgeschichten überlappen")
        require(r[9] != r[10], "Fehlender Zustandswechsel")
        positions.append((x,z))
        profiles.add(k)
    require(profiles == sites.keys(), "Nicht jeder Ort hat eine Umweltgeschichte")
    return len(profiles)


def regional_corridors(sites):
    routes, ids, positions, counts = set(), set(), [], Counter()
    for line in (RESOURCES / "WorldAtlas.txt").read_text(encoding="utf-8").splitlines():
        r = line.split("|")
        if r[0] == "R":
            a, b = (int(r[1]), r[2]), (int(r[3]), r[4])
            if a[0] == b[0]:
                routes.add((a[0], frozenset((sites[a][0], sites[b][0]))))
    styles = {"embankment","pipe","boats","supply","crystal","cable","lab","rail","slag","wind","garden","core","rescue"}
    for line in (RESOURCES / "RegionalCorridors.txt").read_text(encoding="utf-8").splitlines():
        r = line.split("|")
        require(len(r) == 9 and r[0] == "C" and all(r), "Ungültiger Landschaftskorridor")
        c,x,z = int(r[2]),float(r[5]),float(r[6])
        require(r[1] not in ids and (c,frozenset(r[3:5])) in routes and r[7] in styles, "Ungültige Korridorroute")
        require(-1150 < x < 1250 and -850 < z < 950, "Korridor außerhalb der Welt")
        require(all(math.hypot(x-v[1],z-v[2]) >= 90 for v in sites.values()), "Korridor zu nah am Missionsort")
        require(all(math.hypot(x-a,z-b) >= 60 for a,b in positions), "Korridore überlappen")
        ids.add(r[1])
        positions.append((x,z))
        counts[c] += 1
    require(counts == Counter({i:5 for i in range(1,6)}), "Landschaftskorridore unvollständig")
    return len(ids)


def mission_fieldwork(quests):
    seen = set()
    freight = {(mission, index) for mission, quest in quests.items()
               for index, (kind, _) in enumerate(quest["objectives"]) if kind == "K"}
    inspections = set()
    for line in (RESOURCES / "MissionFieldwork.txt").read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        r = line.split("|")
        require(len(r) == 9 and all(r) and r[0] == "F", "Ungültige Missionsvertiefung")
        mission, step, mode = r[1], int(r[2]), r[3]
        require(mission in quests and mission not in seen and 0 <= int(r[4]) <= 2, "Doppelte oder ungültige Missionsvertiefung")
        expected_objective(quests, (mission, step), "S" if mode == "I" else mode)
        require(mode in ("S","R","K","D","E","I") and len(set(r[5:8])) == 3, "Ungültige Feldaufgabe")
        if mode == "K":
            inspections.add((mission, step - 1))
        seen.add(mission)
    require(len(freight) == 28 and len(inspections) == 11 and inspections <= freight,
            "Bergungsziele oder Zwischenprüfungen fehlen")
    print(f"{len(freight)} Bergungsziele, {len(inspections)} zugeordnete Zwischenprüfungen")
    require(seen == set(quests), "Nicht alle Missionen haben vertiefte Feldaufgaben")
    scans = {(r[1],r[2]) for r in (line.split("|") for line in
        (RESOURCES/"MissionFieldwork.txt").read_text(encoding="utf-8").splitlines()) if r[3]=="S"}
    findings = set()
    for line in (RESOURCES/"FieldworkFindings.txt").read_text(encoding="utf-8").splitlines():
        r=line.split("|")
        require(len(r)==10 and all(r) and r[0]=="Q" and (r[1],r[2]) in scans and
                (r[1],r[2]) not in findings and len(set(r[7:10]))==3, "Ungültiger Feldbefund")
        findings.add((r[1],r[2]))
    require(findings==scans, "Scan-Befunde unvollständig")
    return len(seen)


def world_residents(quests):
    ids, counts = set(), Counter()
    for line in (RESOURCES/"WorldResidents.txt").read_text(encoding="utf-8").splitlines():
        r=line.split("|")
        require(len(r)==9 and r[0]=="P" and all(r) and r[1] not in ids, "Ungültiger Bewohner")
        c=int(r[2])
        require(r[5] in quests and quests[r[5]]["chapter"]==c and 0<=int(r[8])<24, "Bewohnerfreigabe ungültig")
        ids.add(r[1])
        counts[c]+=1
    require(counts==Counter({i:6 for i in range(1,6)}), "Bewohnerzahl ungültig")
    return len(ids)


def civilian_journeys(quests, sites):
    routes, ids, counts = set(), set(), Counter()
    for line in (RESOURCES/"WorldAtlas.txt").read_text(encoding="utf-8").splitlines():
        r=line.split("|")
        if r[0]=="R" and r[1]==r[3]:
            routes.add((int(r[1]),frozenset((sites[int(r[1]),r[2]][0],sites[int(r[3]),r[4]][0]))))
    for line in (RESOURCES/"CivilianJourneys.txt").read_text(encoding="utf-8").splitlines():
        r=line.split("|")
        require(len(r)==9 and r[0]=="J" and all(r) and r[1] not in ids, "Ungültige zivile Reise")
        c=int(r[2])
        require((c,frozenset(r[3:5])) in routes and r[5] in quests and quests[r[5]]["chapter"]==c,
                "Ungültige zivile Route/Freigabe")
        counts[c]+=1
        ids.add(r[1])
    require(counts==Counter({i:2 for i in range(1,6)}), "Zivile Reiseprofile unvollständig")
    return len(ids)


def world_life_services():
    residents={r[1]:int(r[2]) for r in (line.split("|") for line in
        (RESOURCES/"WorldResidents.txt").read_text(encoding="utf-8").splitlines())}
    journeys={r[1]:int(r[2]) for r in (line.split("|") for line in
        (RESOURCES/"CivilianJourneys.txt").read_text(encoding="utf-8").splitlines())}
    traders, events, ids = Counter(), Counter(), set()
    for line in (RESOURCES/"WorldLifeServices.txt").read_text(encoding="utf-8").splitlines():
        r=line.split("|")
        require(len(r)>=2 and all(r) and r[1] not in ids, "Ungültiger ziviler Dienst")
        ids.add(r[1])
        if r[0]=="T":
            require(len(r)==5 and r[1] in residents, "Versorgung ohne Bewohner")
            traders[residents[r[1]]]+=1
        else:
            require(r[0]=="E" and len(r)==6 and r[1] in journeys, "Hilfe ohne zivile Route")
            events[journeys[r[1]]]+=1
    require(traders==Counter({i:1 for i in range(1,6)}) and
            events==Counter({i:2 for i in range(1,6)}), "Zivile Dienste unvollständig")
    return sum(traders.values()),sum(events.values())


def side_epilogues(quests):
    director = (ROOT / "Assets/Scripts/Campaign/CampaignDirector.cs").read_text(encoding="utf-8")
    block = director.split("SideEpilogueTexts =", 1)[1].split("};", 1)[0]
    entries = re.findall(r'\{\s*"(N\d{2})"\s*,\s*"([^"]+)"\s*\}', block)
    ids = [identity for identity, _ in entries]
    require(len(ids) == len(set(ids)), "Doppelte Nebenmissions-Epiloge")
    require(all(identity in quests and quests[identity]["kind"] == "N" for identity in ids),
            "Epilog ohne gültige Nebenmission")
    require(set(ids) == {identity for identity, quest in quests.items() if quest["kind"] == "N"},
            "Nebenmissions-Epiloge unvollständig")
    require(len({line for _, line in entries}) == len(entries), "Identische Nebenmissions-Epiloge")
    return len(ids)


def manual_export_only():
    workflow = (ROOT / ".github/workflows/build.yml").read_text(encoding="utf-8")
    trigger_block = workflow.partition("\non:\n")[2].split("\n\n", 1)[0]
    triggers = re.findall(r"^  ([a-z_]+):\s*$", trigger_block, flags=re.MULTILINE)
    require(triggers == ["workflow_dispatch"], f"Unity-Export hat unerwartete Trigger: {triggers}")


def interaction_method(path, signature):
    source = (ROOT / path).read_text(encoding="utf-8")
    match = re.search(re.escape(signature) + r"\s*\{([\s\S]*?)\n        \}", source)
    require(match is not None, f"Interaktionshandler fehlt: {path} · {signature}")
    return match.group(1)


def interaction_routing():
    tick = interaction_method("Assets/Scripts/Campaign/MissionFieldwork.cs",
                              "internal void Tick(PlayerController player,GameInput input)")
    require(re.search(r"if\(Flat\(p,station\)<3\.2f.*?&&input\.Interact\)\s*\{\s*input\.ConsumeInteraction\(\);[\s\S]*?director\.OpenFieldReview", tick),
            "Ermittlungsboard muss seine Öffnungsinteraktion konsumieren")
    require(re.search(r"if\(!input\.Interact\)return;\s*input\.ConsumeInteraction\(\);", tick),
            "Feldarbeits-Schritt muss seine Interaktion konsumieren")

    investigation = interaction_method("Assets/Scripts/Campaign/InvestigationObjective.cs",
                                       "internal string Update(PlayerController player, GameInput input, Action complete)")
    require(re.search(r"if\s*\(input\.Interact\)\s*\{\s*input\.ConsumeInteraction\(\);\s*director\.OpenInvestigation", investigation),
            "Ermittlungsboard muss seine Öffnungsinteraktion konsumieren")
    require(re.search(r"if\s*\(input\.Interact\)\s*\{\s*input\.ConsumeInteraction\(\);\s*mask\s*=\s*director\.CollectEvidence", investigation),
            "Spurensammlung muss ihre Interaktion konsumieren")

    settlement = interaction_method("Assets/Scripts/Campaign/SettlementWorld.cs", "private void Update()")
    require(re.search(r"if\s*\(!input\.Interact\)\s*return;\s*input\.ConsumeInteraction\(\);\s*SettlementVisit visit = match\.Visit;[\s\S]*?OpenWorldConversation", settlement),
            "Siedlungsgespräch muss seine Interaktion konsumieren")

    relay = interaction_method("Assets/Scripts/World/RelayTowerSystem.cs", "private void Update()")
    require(re.search(r"if\s*\(save\.activeRelayIds\.Contains\(relayId\)\)\s*return;\s*input\.ConsumeInteraction\(\);\s*save\.activeRelayIds\.Add\(relayId\)", relay),
            "Relaisaktivierung muss ihre Interaktion konsumieren")
    require("CampaignConversation.ConsumesInput" in relay,
            "Dialog- und Ermittlungsaktionen dürfen kein nahegelegenes Relais aktivieren")

    buggy = interaction_method("Assets/Scripts/Vehicles/BuggyController.cs", "private void Update()")
    require("CampaignConversation.ConsumesInput" in buggy,
            "Dialog- und Ermittlungsaktionen dürfen keinen Fahrzeugein- oder -ausstieg auslösen")


def main():
    quests, sites, objectives = campaign_content()
    choices, conversations = dialogue_content(quests)
    print(f'{side_epilogues(quests)} individuelle Nebenmissions-Epiloge')
    investigations = investigation_content(quests)
    settlements, visits = settlement_content(quests, sites, choices)
    places, routes = world_atlas(sites)
    archives = field_archives(sites, quests)
    environment = environment_stories(sites, quests)
    corridors = regional_corridors(sites)
    print(f'{corridors} regionale Landschaftskorridore')
    print(f'{environment} Umweltgeschichten mit Missionszustand')
    print(f'{archives} versteckte Feldarchive')
    print(f'{mission_fieldwork(quests)} missionsspezifische Feldaufgaben')
    interaction_routing()
    print(f'{world_residents(quests)} zivile Bewohnerprofile')
    print(f'{civilian_journeys(quests,sites)} zivile Reiseprofile')
    traders, events=world_life_services()
    print(f'{traders} Versorgungsstellen, {events} freiwillige Hilfeereignisse')
    manual_export_only()
    print(f'{places} Atlasorte, {routes} verbundene Routen')
    print(f"{len(quests)} Missionen, {objectives} Teilziele, {len(sites)} Missionsorte")
    print(f"{conversations} Gespräche, {len(choices)} Entscheidungen, {investigations} Ermittlungen")
    print(f"{settlements} Siedlungen, {visits} Ortsgespräche")
    print("Alle Missionsfreischaltungen erreichbar. Unity-Export nur bei manueller Auslösung.")
    print("Statische Inhaltsprüfung. Unity-Laufzeit und Spielzeit sind separat zu prüfen.")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, IndexError, OSError) as exc:
        print(f"Prüfung fehlgeschlagen: {exc}", file=sys.stderr)
        sys.exit(1)
