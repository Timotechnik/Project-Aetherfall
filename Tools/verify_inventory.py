#!/usr/bin/env python3
"""Static and regression checks for inventory, upgrades, ammo, equipment and save migration."""

from collections import Counter
from pathlib import Path
import json
import math
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
RESOURCES = ROOT / "Assets" / "Resources"
SCRIPTS = ROOT / "Assets" / "Scripts"


def require(ok, message):
    if not ok:
        raise ValueError(message)


def rows(folder):
    for path in sorted((RESOURCES / folder).glob("*.txt")):
        for number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
            if line.strip():
                yield path.name, number, line.strip().split("|")


def catalog():
    items, ammo, upgrades, defaults = {}, {}, {}, {}
    for number, line in enumerate((RESOURCES / "InventoryProgression.txt").read_text(encoding="utf-8").splitlines(), 1):
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        fields = line.strip().split("|")
        kind = fields[0]
        if kind == "I":
            require(len(fields) == 8, f"Zeile {number}: Gegenstand unvollständig")
            ident, name, category, slot = fields[1], fields[2], fields[3], fields[4]
            cap, initial, weapon_index = int(fields[5]), int(fields[6]), int(fields[7])
            require(ident and name and ident not in items, f"Zeile {number}: ungültige/doppelte Gegenstands-ID")
            require(category in {"weapon", "ammo", "equipment", "resource"}, f"Zeile {number}: Kategorie")
            require(0 < cap and 0 <= initial <= cap, f"Zeile {number}: Mengenregel")
            require(category == "weapon" and slot == "weapon" and 0 <= weapon_index <= 4 or
                    category == "equipment" and slot in {"suit", "glove"} and weapon_index == -1 or
                    category in {"ammo", "resource"} and not slot and weapon_index == -1,
                    f"Zeile {number}: Slot/Index")
            items[ident] = {"id": ident, "name": name, "category": category, "slot": slot,
                            "cap": cap, "initial": initial, "weaponIndex": weapon_index}
        elif kind == "A":
            require(len(fields) == 8, f"Zeile {number}: Munition unvollständig")
            index, weapon, ammo_id = int(fields[1]), fields[2], fields[3]
            clip, reserve, initial_clip, initial_reserve = map(int, fields[4:8])
            require(0 <= index <= 4 and index not in ammo and weapon not in {a["weaponId"] for a in ammo.values()},
                    f"Zeile {number}: doppelter Waffen-/Munitionsindex")
            require(weapon in items and ammo_id in items, f"Zeile {number}: unbekannte Waffe/Munition")
            require(0 < clip and 0 < reserve and 0 <= initial_clip <= clip and 0 <= initial_reserve <= reserve,
                    f"Zeile {number}: Munitionsgrenzen")
            ammo[index] = {"weaponIndex": index, "weaponId": weapon, "ammoId": ammo_id,
                           "clipSize": clip, "reserveCap": reserve,
                           "initialClip": initial_clip, "initialReserve": initial_reserve}
        elif kind == "U":
            require(len(fields) == 6, f"Zeile {number}: Upgrade unvollständig")
            ident, name = fields[1], fields[2]
            maximum, base, step = map(int, fields[3:6])
            require(ident and name and ident not in upgrades, f"Zeile {number}: doppelte Upgrade-ID")
            require(maximum > 0 and base > 0 and step >= 0, f"Zeile {number}: Upgrade-Kosten")
            upgrades[ident] = {"id": ident, "name": name, "max": maximum, "base": base, "step": step}
        elif kind == "E":
            require(len(fields) == 3 and fields[1] not in defaults, f"Zeile {number}: Standardausrüstung")
            item = items.get(fields[2])
            require(item and item["slot"] == fields[1], f"Zeile {number}: ungültiger Ausrüstungsslot")
            defaults[fields[1]] = fields[2]
        else:
            raise ValueError(f"Zeile {number}: unbekannter Katalogtyp {kind}")
    require(len(items) == 14, "Gegenstandskatalog unvollständig")
    require(Counter(item["category"] for item in items.values()) ==
            Counter({"weapon": 5, "ammo": 5, "equipment": 2, "resource": 2}), "Kategorieverteilung")
    require(set(ammo) == set(range(5)) and len(upgrades) == 3, "Munition/Upgrades unvollständig")
    require(set(defaults) == {"weapon", "suit", "glove"}, "Standardausrüstung unvollständig")
    require(all(item["initial"] == 1 for item in items.values()
                if item["category"] in {"weapon", "equipment"}), "Startausrüstung nicht freigeschaltet")
    return items, ammo, upgrades, defaults


def chapter_balance():
    expected = [(1, 720, 600, 1320, 4), (2, 840, 660, 1500, 6), (3, 960, 770, 1730, 7),
                (4, 1080, 880, 1960, 9), (5, 1200, 990, 2190, 10)]
    paths = sorted((RESOURCES / "Campaign").glob("*.txt"))
    require(len(paths) == 5, "Kapiteldateien unvollständig")
    cumulative = 0
    actual = []
    for chapter, path in enumerate(paths, 1):
        lines = path.read_text(encoding="utf-8").splitlines()
        mains = sum(1 for line in lines if line.startswith("M|"))
        sides = sum(1 for line in lines if line.startswith("N|"))
        main_xp = mains * (100 + chapter * 20)
        side_xp = sides * (40 + chapter * 10)
        cumulative += main_xp + side_xp
        level = max(1, min(10, 1 + int(math.floor(math.sqrt(cumulative / 100.0)))))
        actual.append((chapter, main_xp, side_xp, main_xp + side_xp, level))
    require(actual == expected, f"Kapitel-Balancing weicht ab: {actual}")
    require(cumulative == 8700, "Gesamt-XP weicht ab")
    return expected


def campaign_totals():
    mains = 0
    for _, _, fields in rows("Campaign"):
        if fields[0] == "M":
            mains += 1
    world = (SCRIPTS / "World/WorldGenerator.cs").read_text(encoding="utf-8")
    vaults = re.search(r"Vector3\[\] vaults = \{(.*?)\};", world, re.S)
    require(vaults is not None, "Tresorliste fehlt")
    vault_count = len(re.findall(r"new Vector3", vaults.group(1)))
    expansion = (SCRIPTS / "Core/GameExpansionBootstrap.cs").read_text(encoding="utf-8")
    points = re.search(r"Vector3\[\] points =\s*\{(.*?)\};", expansion, re.S)
    require(points is not None, "Relaisliste fehlt")
    relay_count = len(re.findall(r"new Vector3", points.group(1)))
    traders = sum(1 for line in (RESOURCES / "WorldLifeServices.txt").read_text(encoding="utf-8").splitlines()
                  if line.startswith("T|"))
    events = sum(1 for line in (RESOURCES / "WorldLifeServices.txt").read_text(encoding="utf-8").splitlines()
                 if line.startswith("E|"))
    available_cores = mains + vault_count + relay_count * 2 + traders
    available_tokens = events * 2
    require((mains, vault_count, relay_count, traders, events) == (30, 3, 6, 5, 10),
            "Belohnungsquellen weichen vom dokumentierten Bestand ab")
    return available_cores, available_tokens


class Model:
    def __init__(self, items, ammo, upgrades, defaults):
        self.items, self.ammo, self.upgrades, self.defaults = items, ammo, upgrades, defaults

    def new(self, version=2):
        return {"saveVersion": version, "upgradeCores": 0, "supplyTokens": 0,
                "plasmaUpgrades": 0, "suitUpgrades": 0, "gloveUpgrades": 0,
                "characterExperience": 0, "characterLevel": 1,
                "inventory": [], "weaponAmmo": [], "equipment": [],
                "unlockedItemIds": [], "claimedRewardIds": []}

    def qty(self, state, ident):
        return next((stack["quantity"] for stack in state["inventory"] if stack["id"] == ident), 0)

    def add(self, state, ident, amount):
        if amount <= 0 or ident not in self.items:
            return False
        cap = self.items[ident]["cap"]
        stack = next((entry for entry in state["inventory"] if entry["id"] == ident), None)
        current = stack["quantity"] if stack else 0
        updated = min(cap, current + amount)
        if updated == current:
            return False
        if stack is None:
            state["inventory"].append({"id": ident, "quantity": updated})
        else:
            stack["quantity"] = updated
        return True

    def remove(self, state, ident, amount):
        stack = next((entry for entry in state["inventory"] if entry["id"] == ident), None)
        if not stack or amount <= 0 or stack["quantity"] < amount:
            return False
        stack["quantity"] -= amount
        if stack["quantity"] == 0:
            state["inventory"].remove(stack)
        return True

    def grant_once(self, state, claim, ident, amount):
        if claim in state["claimedRewardIds"]:
            return False
        if not self.add(state, ident, amount):
            return False
        state["claimedRewardIds"].append(claim)
        return True

    def level(self, state, ident):
        return {"upgrade.plasma": state["plasmaUpgrades"], "upgrade.suit": state["suitUpgrades"],
                "upgrade.glove": state["gloveUpgrades"]}[ident]

    def cost(self, state, ident):
        definition = self.upgrades[ident]
        return definition["base"] + definition["step"] * (self.level(state, ident) // 2)

    def try_upgrade(self, state, ident):
        definition = self.upgrades[ident]
        level = self.level(state, ident)
        if level >= definition["max"] or not self.remove(state, "resource.upgrade-core", self.cost(state, ident)):
            return False
        field = {"upgrade.plasma": "plasmaUpgrades", "upgrade.suit": "suitUpgrades",
                 "upgrade.glove": "gloveUpgrades"}[ident]
        state[field] = level + 1
        return True

    def equip(self, state, slot, ident):
        item = self.items.get(ident)
        if not item or item["slot"] != slot or ident not in state["unlockedItemIds"]:
            return False
        entry = next((entry for entry in state["equipment"] if entry["slot"] == slot), None)
        if entry is None:
            state["equipment"].append({"slot": slot, "itemId": ident})
        else:
            entry["itemId"] = ident
        return True

    @staticmethod
    def level_for_experience(experience):
        return max(1, min(10, 1 + int(math.floor(math.sqrt(max(0, experience) / 100.0)))))

    def normalize(self, state):
        state.setdefault("saveVersion", 0)
        old = state["saveVersion"] < 2
        merged = Counter()
        for stack in state.get("inventory") or []:
            if stack and stack.get("id") in self.items and stack.get("quantity", 0) > 0:
                merged[stack["id"]] += stack["quantity"]
        if old and not merged["resource.upgrade-core"] and state.get("upgradeCores", 0) > 0:
            merged["resource.upgrade-core"] = state["upgradeCores"]
        if old and not merged["resource.supply-token"] and state.get("supplyTokens", 0) > 0:
            merged["resource.supply-token"] = state["supplyTokens"]
        state["inventory"] = [{"id": ident, "quantity": min(self.items[ident]["cap"], amount)}
                              for ident, amount in sorted(merged.items()) if amount > 0]
        state["upgradeCores"] = self.qty(state, "resource.upgrade-core")
        state["supplyTokens"] = self.qty(state, "resource.supply-token")
        unlocked = {ident for ident in state.get("unlockedItemIds") or [] if ident in self.items}
        unlocked |= {ident for ident, item in self.items.items() if item["initial"] > 0}
        state["unlockedItemIds"] = sorted(unlocked)
        equipped = {}
        for entry in state.get("equipment") or []:
            item = self.items.get(entry.get("itemId"))
            if item and item["slot"] == entry.get("slot") and entry["itemId"] in unlocked and entry["slot"] not in equipped:
                equipped[entry["slot"]] = entry["itemId"]
        for slot, ident in self.defaults.items():
            equipped.setdefault(slot, ident)
        state["equipment"] = [{"slot": slot, "itemId": equipped[slot]} for slot in sorted(equipped)]
        states = {entry["weaponId"]: entry for entry in state.get("weaponAmmo") or [] if entry and entry.get("weaponId")}
        normalized_ammo = []
        for index in range(5):
            definition = self.ammo[index]
            entry = states.get(definition["weaponId"], {"weaponId": definition["weaponId"],
                "clip": definition["initialClip"], "reserve": definition["initialReserve"]})
            entry["clip"] = max(0, min(definition["clipSize"], entry["clip"]))
            entry["reserve"] = max(0, min(definition["reserveCap"], entry["reserve"]))
            normalized_ammo.append(entry)
        state["weaponAmmo"] = normalized_ammo
        state["claimedRewardIds"] = sorted(set(state.get("claimedRewardIds") or []))
        limits = {"plasmaUpgrades": "upgrade.plasma", "suitUpgrades": "upgrade.suit",
                  "gloveUpgrades": "upgrade.glove"}
        for field, ident in limits.items():
            state[field] = min(self.upgrades[ident]["max"], max(0, state.get(field, 0)))
        state["characterExperience"] = max(0, state.get("characterExperience", 0))
        state["characterLevel"] = self.level_for_experience(state["characterExperience"])
        state["saveVersion"] = 2
        return state


def check_model(model):
    state = model.new()
    model.normalize(state)
    require(model.qty(state, "resource.supply-token") == 0, "Neuer Spielstand startet mit Marken")
    require(model.add(state, "resource.supply-token", 30) and model.qty(state, "resource.supply-token") == 20,
            "Markenkapazität wird nicht eingehalten")
    require(not model.add(state, "resource.supply-token", 1), "Volle Marken werden überschritten")
    require(model.remove(state, "resource.supply-token", 20) and model.qty(state, "resource.supply-token") == 0,
            "Markenabbuchung fehlerhaft")
    require(not model.remove(state, "resource.supply-token", 1), "Negative Marken möglich")

    model.add(state, "resource.upgrade-core", 50)
    for _ in range(6):
        require(model.try_upgrade(state, "upgrade.plasma"), "Plasma-Upgrade nicht möglich")
    require(model.level(state, "upgrade.plasma") == 6 and model.qty(state, "resource.upgrade-core") == 38,
            "Plasma-Kosten/Stufe fehlerhaft")
    require(not model.try_upgrade(state, "upgrade.plasma"), "Upgrade über Maximalstufe möglich")
    total_cost = sum(upgrade["base"] + upgrade["step"] * (level // 2)
                     for upgrade in model.upgrades.values() for level in range(upgrade["max"]))
    require(total_cost == 36, "Upgrade-Kostenkurve unerwartet")

    state["weaponAmmo"][0]["clip"] = 18
    state["weaponAmmo"][0]["reserve"] = 999
    require(state["weaponAmmo"][0]["clip"] == 18, "Munitionszustand nicht gespeichert")
    require(model.equip(state, "weapon", "weapon.rocket"), "Freigeschaltete Waffe nicht ausrüstbar")
    require(not model.equip(state, "weapon", "weapon.unknown"), "Unbekannte Waffe ausrüstbar")
    require(not model.equip(state, "suit", "weapon.rocket"), "Falscher Ausrüstungsslot möglich")

    reward = model.new()
    require(model.grant_once(reward, "mission.H01.core", "resource.upgrade-core", 1), "Belohnung fehlt")
    require(not model.grant_once(reward, "mission.H01.core", "resource.upgrade-core", 1),
            "Doppelte Belohnung möglich")
    require(model.qty(reward, "resource.upgrade-core") == 1, "Doppelte Belohnung verändert Menge")

    old = {"upgradeCores": 7, "supplyTokens": 9, "plasmaUpgrades": 2, "suitUpgrades": 1,
           "gloveUpgrades": 0, "missionProgress": [{"id": "H01", "completedSteps": 4}]}
    model.normalize(old)
    require(model.qty(old, "resource.upgrade-core") == 7 and model.qty(old, "resource.supply-token") == 9,
            "Alte Ressourcen nicht migriert")
    require(model.level(old, "upgrade.plasma") == 2, "Alte Upgradestufe verloren")
    require(len(old["weaponAmmo"]) == 5 and old["weaponAmmo"][0]["clip"] == 18,
            "Alte Spielstände erhalten keine Munitionsdefaults")
    require(old["equipment"][0]["slot"] == "glove" and old["equipment"][0]["itemId"] == "gear.glove",
            "Standardausrüstung fehlt")
    require("weapon.rocket" in old["unlockedItemIds"], "Startwaffen nicht freigeschaltet")

    duplicate = {"saveVersion": 2, "plasmaUpgrades": 99, "inventory": [
        {"id": "resource.upgrade-core", "quantity": 3},
        {"id": "resource.upgrade-core", "quantity": 4},
        {"id": "resource.invalid", "quantity": 99}],
        "weaponAmmo": [{"weaponId": "weapon.impulse", "clip": 99, "reserve": 5000}],
        "equipment": [{"slot": "weapon", "itemId": "weapon.unknown"}],
        "unlockedItemIds": ["weapon.impulse", "invalid"]}
    model.normalize(duplicate)
    require(model.level(duplicate, "upgrade.plasma") == 6, "Upgradestufe nicht auf Maximum begrenzt")
    require(model.qty(duplicate, "resource.upgrade-core") == 7, "Doppelte Stacks nicht zusammengeführt")
    require(all(stack["id"] != "resource.invalid" for stack in duplicate["inventory"]), "Ungültiger Stack bleibt")
    require(duplicate["weaponAmmo"][0]["clip"] == 18 and duplicate["weaponAmmo"][0]["reserve"] == 999,
            "Ungültige Munition nicht begrenzt")
    require(next(entry for entry in duplicate["equipment"] if entry["slot"] == "weapon")["itemId"] == "weapon.impulse",
            "Ungültige Ausrüstung nicht ersetzt")

    roundtrip = json.loads(json.dumps(duplicate))
    model.normalize(roundtrip)
    require(roundtrip == duplicate, "Save/Load-Roundtrip verändert normalisierten Zustand")

    require([model.level_for_experience(xp) for xp in (0, 99, 100, 400, 8100, 999999)] ==
            [1, 1, 2, 3, 10, 10], "Charakterstufe aus XP fehlerhaft")
    return old


def check_sources():
    save = (SCRIPTS / "Core/SaveSystem.cs").read_text(encoding="utf-8")
    progression = (SCRIPTS / "Core/InventoryProgression.cs").read_text(encoding="utf-8")
    manager = (SCRIPTS / "Core/GameManager.cs").read_text(encoding="utf-8")
    weapon = (SCRIPTS / "Player/WeaponSystem.cs").read_text(encoding="utf-8")
    workbench = (SCRIPTS / "UI/WorkbenchAndInventoryUI.cs").read_text(encoding="utf-8")
    campaign = (SCRIPTS / "Campaign/CampaignDirector.cs").read_text(encoding="utf-8")
    game_input = (SCRIPTS / "Player/GameInput.cs").read_text(encoding="utf-8")
    menu = (SCRIPTS / "UI/MainMenuAndPauseUI.cs").read_text(encoding="utf-8")
    hud = (SCRIPTS / "UI/GameHUD.cs").read_text(encoding="utf-8")

    require("InventoryRules.Normalize(data);" in save and save.count("InventoryRules.Normalize(data);") >= 2,
            "Save/Load normalisiert Inventar nicht")
    require("class InventoryRules" in progression and "GrantOnce" in progression and "claimedRewardIds" in progression,
            "Zentrale Inventar-/Belohnungsregeln fehlen")
    require("LoadAmmo" in weapon and "CaptureToSave" in weapon and "StoreAmmo" in weapon and
            "!InventoryRules.IsUnlocked(save, weaponId)" in weapon, "Munitions-/Ausrüstungsregeln fehlen")
    require("weapons.CaptureToSave(CurrentSave)" in manager, "SaveProgress erfasst Munition nicht")
    require("TryUpgrade" in workbench and "EquipWeapon" in workbench and "InventoryRules.Quantity" in workbench,
            "Werkbank nicht an Inventarregeln angebunden")
    require("SyncCharacterProgress" in campaign and "MissionExperience" in campaign and "GrantOnce" in campaign,
            "Charakterfortschritt/Belohnungen nicht angebunden")
    require("WorldLifeServices.ConsumesInput" in game_input and
            game_input.index("WorldLifeServices.ConsumesInput") < game_input.index("Input.GetMouseButton"),
            "Eingabepriorität für zivile Dienste fehlt")
    require("InventoryRules.Quantity(save,InventoryRules.SupplyTokenId)" in hud and
            "Stufe {save.characterLevel}" in hud, "HUD zeigt Ressourcen/Stufe nicht aus den Inventarregeln")
    for token in ("DrawNavigation", "TryReturnTarget", "CompactHudKey", "Reloading", "SaveFailed"):
        require(token in hud, "HUD integration missing: " + token)
    for token in ("worldMap.RecordPosition()", "worldMap.PrepareOpen()", "worldMap.ReleaseOverhead()", "worldMap.ReadController(pad)", "TryReturnTarget", "menuNavigation.Read(pad)"):
        require(token in workbench, "Datapad integration missing: " + token)
    require("CampaignConversation.ConsumesInput" in workbench and
            workbench.index("CampaignConversation.ConsumesInput") < workbench.index("input.Datapad"),
            "Datapad-Eingabe hat keine Prioritätsprüfung")
    require("CampaignConversation.ConsumesInput" in menu and "WorkbenchAndInventoryUI" in menu,
            "Pausenmenü priorisiert Overlays nicht")

    direct = re.compile(r"\.(?:upgradeCores|supplyTokens)\s*(?:\+\+|--|\+=|-=)")
    offenders = []
    for path in SCRIPTS.rglob("*.cs"):
        text = path.read_text(encoding="utf-8")
        if direct.search(text) and path.name not in {"InventoryProgression.cs", "SaveSystem.cs"}:
            offenders.append(path.relative_to(ROOT))
    require(not offenders, "Direkte Ressourcenmutation außerhalb der Inventarregeln: " + ", ".join(map(str, offenders)))


def main():
    items, ammo, upgrades, defaults = catalog()
    available_cores, available_tokens = campaign_totals()
    chapters = chapter_balance()
    model = Model(items, ammo, upgrades, defaults)
    old = check_model(model)
    check_sources()
    cost = sum(upgrade["base"] + upgrade["step"] * (level // 2)
               for upgrade in upgrades.values() for level in range(upgrade["max"]))
    print(f"{len(items)} Gegenstände, {len(ammo)} Waffen-/Munitionsprofile, {len(upgrades)} Upgrade-Pfade")
    print(f"Verfügbar: {available_cores} Kerne / {available_tokens} Marken; Maximalausbau: {cost} Kerne")
    print("Kapitel-XP: " + ", ".join(f"K{chapter}={xp} (Stufe {level})"
                                     for chapter, _, _, xp, level in chapters))
    print(f"Save-Migration: {len(old['inventory'])} Ressourcen, {len(old['weaponAmmo'])} Munitionsprofile, "
          f"{len(old['equipment'])} Ausrüstungsslots")
    print("Inventar-, Kauf-, Ausrüstungs-, Save/Load-, Doppelbelohnungs- und Eingabeprioritätsprüfungen bestanden.")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, KeyError, IndexError, OSError, TypeError) as exc:
        print(f"Inventarprüfung fehlgeschlagen: {exc}", file=sys.stderr)
        sys.exit(1)
