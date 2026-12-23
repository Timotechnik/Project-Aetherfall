#!/usr/bin/env python3
"""Inventory schema and save-compatibility checks for Aetherfall."""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
ERRORS = []


def require(condition, message):
    if not condition:
        ERRORS.append(message)


def source(path):
    file = ROOT / path
    if not file.exists():
        ERRORS.append(f"missing {path}")
        return ""
    return file.read_text(encoding="utf-8")


catalog = source("Assets/Resources/InventoryProgression.txt")
rules = source("Assets/Scripts/Core/InventoryProgression.cs")
save = source("Assets/Scripts/Core/SaveSystem.cs")
campaign = source("Assets/Scripts/Campaign/CampaignDirector.cs")
save_validator = source("Assets/Scripts/Campaign/CampaignSaveValidator.cs")
weapon = source("Assets/Scripts/Player/WeaponSystem.cs")
game = source("Assets/Scripts/Core/GameManager.cs")
workbench = source("Assets/Scripts/UI/WorkbenchAndInventoryUI.cs")
settlements = source("Assets/Scripts/UI/SettlementDirectory.cs")
journal = source("Assets/Scripts/UI/CampaignJournal.cs")
world_map = source("Assets/Scripts/UI/WorldMapView.cs")
main_menu = source("Assets/Scripts/UI/MainMenuAndPauseUI.cs")
hud = source("Assets/Scripts/UI/GameHUD.cs")
world_life = source("Assets/Scripts/Campaign/WorldLifeServices.cs")
relay = source("Assets/Scripts/World/RelayTowerSystem.cs")
regressions = source("Assets/Editor/InventoryRegressionChecks.cs")
save_regressions = source("Assets/Editor/SaveRegressionChecks.cs")

items = {}
ammo = {}
upgrades = {}
equipment = {}
for line in catalog.splitlines():
    line = line.strip()
    if not line or line.startswith("#"):
        continue
    fields = line.split("|")
    if fields[0] == "I" and len(fields) == 8:
        require(fields[1] not in items, f"duplicate item ID: {fields[1]}")
        items[fields[1]] = fields
        require(0 <= int(fields[6]) <= int(fields[5]), f"invalid item stack bounds: {fields[1]}")
    elif fields[0] == "A" and len(fields) == 8:
        require(fields[1] not in ammo, f"duplicate weapon index: {fields[1]}")
        ammo[fields[1]] = fields
    elif fields[0] == "U" and len(fields) == 6:
        require(fields[1] not in upgrades, f"duplicate upgrade ID: {fields[1]}")
        upgrades[fields[1]] = fields
    elif fields[0] == "E" and len(fields) == 3:
        require(fields[1] not in equipment, f"duplicate default equipment slot: {fields[1]}")
        equipment[fields[1]] = fields[2]
    else:
        require(False, f"malformed catalog row: {line}")

require(len(items) == 14, "catalog must define 14 unique item IDs")
require(len(ammo) == 5 and set(ammo) == {str(index) for index in range(5)}, "five weapon/ammo mappings are required")
require(len(upgrades) == 3, "three upgrade paths are required")
require(equipment == {"weapon": "weapon.impulse", "suit": "gear.suit", "glove": "gear.glove"},
        "default equipment mapping changed")
for index, fields in ammo.items():
    require(fields[2] in items and items[fields[2]][3] == "weapon", f"unknown mapped weapon: {fields[2]}")
    require(fields[3] in items and items[fields[3]][3] == "ammo", f"unknown mapped ammo: {fields[3]}")
    require(int(fields[4]) > 0 and 0 <= int(fields[6]) <= int(fields[4]), f"invalid clip limits: {index}")
    require(0 <= int(fields[7]) <= int(fields[5]), f"invalid reserve limits: {index}")
require(int(ammo["0"][5]) == 0, "pistol reserve must remain infinite/zero-stock")
for fields in upgrades.values():
    require(int(fields[3]) == 6 and int(fields[4]) > 0 and int(fields[5]) >= 0,
            f"invalid upgrade progression: {fields[1]}")

require("InventoryRules" in rules, "inventory rules are not implemented")
require("weaponAmmoById" in save, "stable-ID ammunition storage is missing")
require("int[] weaponAmmo" in save, "legacy format-3 ammunition array was removed")
require(re.search(r"InventoryRules\.Normalize\(data\)", save) is not None,
        "save loading and migration do not normalize inventory state")
require("!Within(data.inventory, 256)" in save and "!Within(data.weaponAmmoById, 32)" in save,
        "inventory save collections are not bounded")
require("InventoryRules.GrantOnce" in campaign and "InventoryRules.TryClaimOnce" in campaign,
        "mission core/ammo rewards are not idempotent")
require("InventoryRules.MissionExperience" in campaign and "SyncCharacterProgress" in campaign,
        "campaign XP/level synchronization is missing")
require("InvestigationRules" in save_validator and "FieldworkRules" in save_validator and
        "DefenseRules" in save_validator and "FreightRules" in save_validator and
        "SettlementVisitRules" in save_validator and
        "WorldLifeEventUnlocks" in save_validator and "WorldLifeCoreUnlocks" in save_validator and
        "recordedSteps" in save_validator and "entry.stage < 1" in save_validator and
        "rule.Step > 0" in save_validator and "completedSteps < rule.Step" in save_validator,
        "saved campaign/world progress must obey runtime unlock and reachability rules")
require("InventoryRules.StoreAmmo" in game and "InventoryRules.GrantOnce" in game,
        "runtime save capture/vault rewards do not use inventory rules")
require("InventoryRules.LoadAmmo" in weapon and "InventoryRules.IsUnlocked" in weapon and
        "InventoryRules.Equip" in weapon, "weapon selection/ammunition does not use stable IDs")
require("InventoryRules.Add" in world_life and "InventoryRules.Remove" in world_life,
        "civilian services do not use bounded inventory quantities")
require("InventoryRules.Add" in relay, "relay rewards do not use bounded inventory quantities")
require("InventoryRules.TryUpgrade" in workbench and "CurrentWeaponIndex" in workbench,
        "workbench does not bind upgrades and weapon selection")
require("GamepadMenuNavigation" in workbench and "menuNavigation.Read(pad)" in workbench and
        "menuInput.Up" in workbench and "menuInput.Left" in workbench,
        "workbench does not support analog-stick upgrade and weapon navigation")
require("GamepadMenuNavigation" in settlements and "navigation.Read(pad)" in settlements and
        "menuInput.Up" in settlements,
        "settlement list does not support analog-stick navigation")
require("GamepadMenuNavigation" in journal and "navigation.Read(pad)" in journal and
        "menuInput.Left" in journal and "menuInput.Down" in journal,
        "campaign journal does not support analog-stick chapter and mission navigation")
require("controllerNavigation.Read(pad)" in world_map and "menuInput.Left" in world_map and
        "menuInput.Up" in world_map and "controllerNavigation.StickNavigating" in world_map and
        "pan+=pad.leftStick.ReadValue()" in world_map,
        "world map does not separate analog menu navigation from map panning")
require("MovePrivacyScroll" in main_menu and "privacyScroll.y=MovePrivacyScroll" in main_menu and
        "Rechter Stick: Text scrollen" in main_menu,
        "privacy and licensing text is not navigable with a gamepad")
require("GamepadMenuNavigation" in world_life and "traderNavigation.Read(pad)" in world_life and
        "menuInput.Up" in world_life and "menuInput.Down" in world_life,
        "civilian trader does not support analog-stick menu navigation")
require("characterLevel" in hud and "InventoryRules.Quantity" in hud,
        "HUD does not show saved progression/resources")
for required in ("Schema-1-Migration", "Belohnung kann nicht doppelt beansprucht werden",
                "Upgrade-Kosten über sechs Stufen", "Inventar-Schema-Rundlauf"):
    require(required in regressions, f"missing C# regression case: {required}")
require("CompleteEveryCampaignMission(completedCampaign)" in save_regressions and
        "Vollständiger Kampagnenabschluss bleibt gültig" in save_regressions and
        "CompleteEveryCampaignMission(completedMainCampaign, false)" in save_regressions and
        "Hauptkampagne kann ohne optionale Aufträge abgeschlossen sein" in save_regressions,
        "save regression does not validate the full campaign completion state")

require(not re.search(r"Save\.upgradeCores\s*\+\+|Save\.supplyTokens\s*[+\-]=", campaign + world_life),
        "direct legacy reward counters remain outside InventoryRules")

if ERRORS:
    for error in ERRORS:
        print(f"FAIL: {error}")
    sys.exit(1)

print("Inventory catalog: 14 items, five stable ammo mappings, three six-level upgrades.")
print("Inventory/save/UI/reward integration and migration regression coverage passed.")