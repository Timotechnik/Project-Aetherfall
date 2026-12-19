using System;
using System.Collections.Generic;
using System.IO;
using Aetherfall.Core;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    internal static class InventoryRegressionChecks
    {
        [MenuItem("Aetherfall/9. Save, enemy and inventory regressions")]
        public static void RunRelevantRegressions()
        {
            SaveRegressionChecks.Run();
            EnemyCollisionRegressionChecks.Run();
            BuggyRegressionChecks.Run();
            CampaignPuzzleRegressionChecks.Run();
            ProjectBuilder.ValidateStoryActorHandGeometry();
            DialogueVisemeRegressionChecks.Run();
            StoryActorDesignRegressionChecks.Run();
            Run();
        }

        [MenuItem("Aetherfall/8. Inventory progression regressions")]
        public static void Run()
        {
            var legacy = new SaveData
            {
                saveVersion = 1,
                upgradeCores = 3,
                supplyTokens = 2,
                selectedWeapon = 3,
                weaponAmmo = new[] { 12, 21, 5, 4, 2 },
                weaponReserve = new[] { 999, 44, 12, 7, 4 }
            };
            InventoryRules.Normalize(legacy);
            Require(legacy.saveVersion == InventoryRules.CurrentVersion, "Schema-1-Migration");
            Require(InventoryRules.Quantity(legacy, InventoryRules.UpgradeCoreId) == 3, "Legacy-Kerne migriert");
            Require(InventoryRules.Quantity(legacy, InventoryRules.SupplyTokenId) == 2, "Legacy-Marken migriert");
            Require(InventoryRules.Equipped(legacy, InventoryRules.WeaponSlot) == InventoryRules.WeaponId(3),
                "Alte Waffenauswahl bleibt erhalten");
            Require(InventoryRules.AmmoFor(legacy, "weapon.bolter").clip == 4 &&
                InventoryRules.AmmoFor(legacy, "weapon.bolter").reserve == 7, "Legacy-Munition wird nach ID migriert");
            Require(legacy.weaponAmmo.Length == 5 && legacy.weaponReserve.Length == 5 && legacy.weaponReserve[0] == 0,
                "Feste Legacy-Arrays bleiben erhalten und begrenzt");

            var capped = new SaveData
            {
                saveVersion = InventoryRules.CurrentVersion,
                inventory = new List<ItemStack>
                {
                    new ItemStack { id = InventoryRules.UpgradeCoreId, quantity = 8000 },
                    new ItemStack { id = InventoryRules.UpgradeCoreId, quantity = 8000 },
                    new ItemStack { id = InventoryRules.SupplyTokenId, quantity = 19 },
                    new ItemStack { id = InventoryRules.SupplyTokenId, quantity = 8 }
                },
                claimedRewardIds = new List<string> { "vault.0.core", "vault.0.core", "" }
            };
            InventoryRules.Normalize(capped);
            Require(InventoryRules.Quantity(capped, InventoryRules.UpgradeCoreId) == 9999, "Doppelte Stacks am Stapellimit");
            Require(InventoryRules.Quantity(capped, InventoryRules.SupplyTokenId) == 20, "Markenlimit");
            Require(InventoryRules.StackCapacity(InventoryRules.UpgradeCoreId) == 9999 &&
                InventoryRules.StackCapacity(InventoryRules.SupplyTokenId) == 20, "Anzeigen der Bestandsgrenzen");
            Require(capped.claimedRewardIds.Count == 1, "Belohnungs-IDs werden validiert und dedupliziert");
            Require(!InventoryRules.Add(capped, InventoryRules.UpgradeCoreId, 1) &&
                !InventoryRules.Add(capped, InventoryRules.SupplyTokenId, 1), "Überlauf wird abgewiesen");
            Require(!InventoryRules.Remove(capped, InventoryRules.SupplyTokenId, 21) &&
                InventoryRules.Quantity(capped, InventoryRules.SupplyTokenId) == 20, "Ungültige Abbuchung bleibt wirkungslos");

            var rewards = new SaveData();
            InventoryRules.Normalize(rewards);
            Require(InventoryRules.GrantOnce(rewards, "mission.H01.core", InventoryRules.UpgradeCoreId, 1),
                "Erste Belohnung wird gewährt");
            Require(!InventoryRules.GrantOnce(rewards, "mission.H01.core", InventoryRules.UpgradeCoreId, 1) &&
                InventoryRules.Quantity(rewards, InventoryRules.UpgradeCoreId) == 1, "Belohnung kann nicht doppelt beansprucht werden");
            Require(InventoryRules.TryClaimOnce(rewards, "mission.H01.ammo") &&
                !InventoryRules.TryClaimOnce(rewards, "mission.H01.ammo"), "Einmalige Munitionsbelohnung");

            var upgrades = new SaveData();
            InventoryRules.Normalize(upgrades);
            Require(InventoryRules.Add(upgrades, InventoryRules.UpgradeCoreId, 12), "Upgrade-Kerne hinzufügen");
            int spent = 0;
            while (InventoryRules.UpgradeLevel(upgrades, InventoryRules.PlasmaUpgradeId) <
                   InventoryRules.UpgradeMaxLevel(InventoryRules.PlasmaUpgradeId))
            {
                spent += InventoryRules.UpgradeCost(upgrades, InventoryRules.PlasmaUpgradeId);
                Require(InventoryRules.TryUpgrade(upgrades, InventoryRules.PlasmaUpgradeId), "Upgrade-Kauf");
            }
            Require(spent == 12 && InventoryRules.Quantity(upgrades, InventoryRules.UpgradeCoreId) == 0,
                "Upgrade-Kosten über sechs Stufen");
            Require(!InventoryRules.TryUpgrade(upgrades, InventoryRules.PlasmaUpgradeId), "Maximalstufe sperrt weitere Käufe");
            Require(!InventoryRules.Equip(upgrades, InventoryRules.SuitSlot, InventoryRules.WeaponId(1)) &&
                !InventoryRules.Equip(upgrades, InventoryRules.WeaponSlot, "unknown.weapon"), "Ungültige Slots/IDs werden abgewiesen");
            Require(InventoryRules.Equip(upgrades, InventoryRules.WeaponSlot, InventoryRules.WeaponId(4)) &&
                InventoryRules.Equipped(upgrades, InventoryRules.WeaponSlot) == InventoryRules.WeaponId(4),
                "Waffenwechsel wird gespeichert");

            int[] clips = new int[5];
            int[] reserves = new int[5];
            InventoryRules.LoadAmmo(legacy, clips, reserves);
            Require(clips[1] == 21 && reserves[1] == 44, "Munitionsrundlauf anhand stabiler Waffen-ID");
            clips[4] = int.MaxValue;
            reserves[4] = int.MaxValue;
            InventoryRules.StoreAmmo(legacy, clips, reserves);
            Require(InventoryRules.AmmoFor(legacy, "weapon.rocket").clip == 3 &&
                InventoryRules.AmmoFor(legacy, "weapon.rocket").reserve == 12, "Munitionskapazität begrenzt Werte");

            Require(InventoryRules.LevelForExperience(0) == 1 && InventoryRules.LevelForExperience(100) == 2 &&
                InventoryRules.LevelForExperience(8100) == 10 && InventoryRules.LevelForExperience(int.MaxValue) == 10,
                "Levelgrenzen und Überlauf");

            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "build",
                "inventory-regression-" + Guid.NewGuid().ToString("N") + ".json"));
            try
            {
                Require(SaveSystem.SaveAt(path, legacy), "Save-Pipeline speichern");
                Require(SaveSystem.TryLoadAt(path, out var loaded), "Save-Pipeline laden");
                Require(loaded.saveVersion == InventoryRules.CurrentVersion &&
                    InventoryRules.Equipped(loaded, InventoryRules.WeaponSlot) == InventoryRules.WeaponId(3) &&
                    InventoryRules.AmmoFor(loaded, "weapon.bolter").clip == 4, "Inventar-Schema-Rundlauf");
            }
            finally
            {
                DeleteIfPresent(path);
                DeleteIfPresent(path + ".tmp");
                DeleteIfPresent(path + ".bak");
            }

            Debug.Log("Inventory regression checks passed: migration, caps, one-time rewards, upgrades, equipment, ammo and save round-trip.");
        }

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("Inventory regression failed: " + name);
        }

        private static void DeleteIfPresent(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }
}