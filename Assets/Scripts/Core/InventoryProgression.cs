using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Aetherfall.Core
{
    [Serializable]
    public sealed class ItemStack
    {
        public string id;
        public int quantity;
    }

    [Serializable]
    public sealed class AmmoState
    {
        public string weaponId;
        public int clip;
        public int reserve;
    }

    [Serializable]
    public sealed class EquipmentEntry
    {
        public string slot;
        public string itemId;
    }

    internal sealed class InventoryItemDefinition
    {
        internal string Id, Name, Category, Slot;
        internal int StackCap, InitialQuantity, WeaponIndex;
    }

    internal sealed class WeaponAmmoDefinition
    {
        internal int WeaponIndex;
        internal string WeaponId, AmmoId;
        internal int ClipSize, ReserveCap, InitialClip, InitialReserve;
    }

    internal sealed class UpgradeDefinition
    {
        internal string Id, Name;
        internal int MaxLevel, BaseCost, CostStep;
    }

    internal sealed class InventoryCatalogData
    {
        internal readonly Dictionary<string, InventoryItemDefinition> Items = new Dictionary<string, InventoryItemDefinition>(StringComparer.Ordinal);
        internal readonly Dictionary<string, WeaponAmmoDefinition> AmmoByWeapon = new Dictionary<string, WeaponAmmoDefinition>(StringComparer.Ordinal);
        internal readonly Dictionary<int, WeaponAmmoDefinition> AmmoByIndex = new Dictionary<int, WeaponAmmoDefinition>();
        internal readonly Dictionary<string, UpgradeDefinition> Upgrades = new Dictionary<string, UpgradeDefinition>(StringComparer.Ordinal);
        internal readonly Dictionary<string, string> DefaultEquipment = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    internal static class InventoryCatalog
    {
        private const string ResourceName = "InventoryProgression";
        private static InventoryCatalogData cached;

        internal static InventoryCatalogData Data => cached ??= Load();

        private static InventoryCatalogData Load()
        {
            TextAsset asset = Resources.Load<TextAsset>(ResourceName);
            if (!asset) throw new FormatException("Inventar-/Fortschrittskatalog fehlt: " + ResourceName);
            var catalog = new InventoryCatalogData();
            string[] lines = asset.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                string[] fields = line.Split('|');
                try
                {
                    switch (fields[0])
                    {
                        case "I": ParseItem(catalog, fields); break;
                        case "A": ParseAmmo(catalog, fields); break;
                        case "U": ParseUpgrade(catalog, fields); break;
                        case "E": ParseEquipment(catalog, fields); break;
                        default: throw new FormatException("Unbekannter Katalogeintrag: " + fields[0]);
                    }
                }
                catch (Exception exception) when (exception is FormatException || exception is IndexOutOfRangeException || exception is ArgumentException)
                {
                    throw new FormatException("InventoryProgression Zeile " + (i + 1) + ": " + exception.Message, exception);
                }
            }
            if (catalog.Items.Count < 14 || catalog.AmmoByIndex.Count != 5 || catalog.Upgrades.Count != 3 ||
                catalog.DefaultEquipment.Count != 3)
                throw new FormatException("Inventar-/Fortschrittskatalog ist unvollständig.");
            return catalog;
        }

        private static void ParseItem(InventoryCatalogData catalog, string[] fields)
        {
            if (fields.Length != 8 || string.IsNullOrWhiteSpace(fields[1]) ||
                string.IsNullOrWhiteSpace(fields[2]) || string.IsNullOrWhiteSpace(fields[3]))
                throw new FormatException("Ungültiger Gegenstand.");
            string id = fields[1];
            string category = fields[3];
            if (category != "weapon" && category != "ammo" && category != "equipment" && category != "resource")
                throw new FormatException("Unbekannte Gegenstandskategorie: " + category);
            int cap = int.Parse(fields[5], CultureInfo.InvariantCulture);
            int initial = int.Parse(fields[6], CultureInfo.InvariantCulture);
            int weaponIndex = int.Parse(fields[7], CultureInfo.InvariantCulture);
            if (cap <= 0 || initial < 0 || initial > cap)
                throw new FormatException("Ungültige Mengenregel für " + id);
            if (category == "weapon" && (weaponIndex < 0 || weaponIndex > 4 || fields[4] != "weapon"))
                throw new FormatException("Waffe ohne gültigen Slot/Index: " + id);
            if (category == "equipment" && fields[4] != "suit" && fields[4] != "glove")
                throw new FormatException("Ausrüstung ohne gültigen Slot: " + id);
            if (category != "weapon" && category != "equipment" && weaponIndex != -1)
                throw new FormatException("Nur Waffen besitzen einen Waffenindex: " + id);
            if (catalog.Items.ContainsKey(id)) throw new FormatException("Doppelte Gegenstands-ID: " + id);
            catalog.Items.Add(id, new InventoryItemDefinition
            {
                Id = id,
                Name = fields[2],
                Category = category,
                Slot = fields[4],
                StackCap = cap,
                InitialQuantity = initial,
                WeaponIndex = weaponIndex
            });
        }

        private static void ParseAmmo(InventoryCatalogData catalog, string[] fields)
        {
            if (fields.Length != 8)
                throw new FormatException("Ungültiger Munitionseintrag.");
            int index = int.Parse(fields[1], CultureInfo.InvariantCulture);
            int clip = int.Parse(fields[4], CultureInfo.InvariantCulture);
            int reserve = int.Parse(fields[5], CultureInfo.InvariantCulture);
            int initialClip = int.Parse(fields[6], CultureInfo.InvariantCulture);
            int initialReserve = int.Parse(fields[7], CultureInfo.InvariantCulture);
            if (clip <= 0 || reserve <= 0 || initialClip < 0 || initialClip > clip ||
                initialReserve < 0 || initialReserve > reserve)
                throw new FormatException("Ungültige Munitionsgrenzen.");
            if (catalog.AmmoByIndex.ContainsKey(index) || catalog.AmmoByWeapon.ContainsKey(fields[2]))
                throw new FormatException("Doppelter Munitions-/Waffeneintrag.");
            var definition = new WeaponAmmoDefinition
            {
                WeaponIndex = index,
                WeaponId = fields[2],
                AmmoId = fields[3],
                ClipSize = clip,
                ReserveCap = reserve,
                InitialClip = initialClip,
                InitialReserve = initialReserve
            };
            catalog.AmmoByIndex.Add(index, definition);
            catalog.AmmoByWeapon.Add(definition.WeaponId, definition);
        }

        private static void ParseUpgrade(InventoryCatalogData catalog, string[] fields)
        {
            if (fields.Length != 6)
                throw new FormatException("Ungültiger Upgrade-Eintrag.");
            int max = int.Parse(fields[3], CultureInfo.InvariantCulture);
            int baseCost = int.Parse(fields[4], CultureInfo.InvariantCulture);
            int step = int.Parse(fields[5], CultureInfo.InvariantCulture);
            if (max <= 0 || baseCost <= 0 || step < 0)
                throw new FormatException("Ungültige Upgrade-Kosten/Stufen.");
            if (catalog.Upgrades.ContainsKey(fields[1])) throw new FormatException("Doppelte Upgrade-ID: " + fields[1]);
            catalog.Upgrades.Add(fields[1], new UpgradeDefinition
            {
                Id = fields[1],
                Name = fields[2],
                MaxLevel = max,
                BaseCost = baseCost,
                CostStep = step
            });
        }

        private static void ParseEquipment(InventoryCatalogData catalog, string[] fields)
        {
            if (fields.Length != 3 || string.IsNullOrWhiteSpace(fields[1]) || string.IsNullOrWhiteSpace(fields[2]))
                throw new FormatException("Ungültige Standardausrüstung.");
            if (catalog.DefaultEquipment.ContainsKey(fields[1]))
                throw new FormatException("Doppelter Ausrüstungsslot: " + fields[1]);
            catalog.DefaultEquipment.Add(fields[1], fields[2]);
        }
    }

    internal static class InventoryRules
    {
        internal const int CurrentVersion = 2;
        internal const string UpgradeCoreId = "resource.upgrade-core";
        internal const string SupplyTokenId = "resource.supply-token";
        internal const string WeaponSlot = "weapon";
        internal const string SuitSlot = "suit";
        internal const string GloveSlot = "glove";
        internal const string PlasmaUpgradeId = "upgrade.plasma";
        internal const string SuitUpgradeId = "upgrade.suit";
        internal const string GloveUpgradeId = "upgrade.glove";

        private static InventoryCatalogData Catalog => InventoryCatalog.Data;

        internal static void Normalize(SaveData data)
        {
            if (data == null) return;
            InventoryCatalogData catalog = Catalog;
            bool migrating = data.saveVersion < CurrentVersion;

            data.inventory ??= new List<ItemStack>();
            var merged = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (ItemStack stack in data.inventory)
            {
                if (stack == null || string.IsNullOrWhiteSpace(stack.id) || !catalog.Items.TryGetValue(stack.id, out var definition))
                    continue;
                merged.TryGetValue(stack.id, out int current);
                merged[stack.id] = (int)Math.Min(definition.StackCap, (long)current + Math.Max(0, stack.quantity));
            }
            if (migrating && !merged.ContainsKey(UpgradeCoreId) && data.upgradeCores > 0)
                merged[UpgradeCoreId] = Math.Min(catalog.Items[UpgradeCoreId].StackCap, data.upgradeCores);
            if (migrating && !merged.ContainsKey(SupplyTokenId) && data.supplyTokens > 0)
                merged[SupplyTokenId] = Math.Min(catalog.Items[SupplyTokenId].StackCap, data.supplyTokens);
            data.inventory = merged.Where(pair => pair.Value > 0)
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new ItemStack { id = pair.Key, quantity = pair.Value })
                .ToList();

            data.upgradeCores = Quantity(data, UpgradeCoreId);
            data.supplyTokens = Quantity(data, SupplyTokenId);

            data.unlockedItemIds ??= new List<string>();
            var unlocked = new HashSet<string>(data.unlockedItemIds.Where(id => !string.IsNullOrWhiteSpace(id) && catalog.Items.ContainsKey(id)), StringComparer.Ordinal);
            foreach (InventoryItemDefinition item in catalog.Items.Values)
                if (item.InitialQuantity > 0) unlocked.Add(item.Id);
            data.unlockedItemIds = unlocked.OrderBy(id => id, StringComparer.Ordinal).ToList();

            data.equipment ??= new List<EquipmentEntry>();
            var equipped = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (EquipmentEntry entry in data.equipment)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.slot) || string.IsNullOrWhiteSpace(entry.itemId))
                    continue;
                if (!catalog.Items.TryGetValue(entry.itemId, out var item) || item.Slot != entry.slot ||
                    !unlocked.Contains(entry.itemId) || equipped.ContainsKey(entry.slot))
                    continue;
                equipped.Add(entry.slot, entry.itemId);
            }
            foreach (var pair in catalog.DefaultEquipment)
                if (!equipped.ContainsKey(pair.Key)) equipped.Add(pair.Key, pair.Value);
            data.equipment = equipped.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new EquipmentEntry { slot = pair.Key, itemId = pair.Value })
                .ToList();

            data.weaponAmmo ??= new List<AmmoState>();
            var ammo = new List<AmmoState>();
            foreach (WeaponAmmoDefinition definition in catalog.AmmoByIndex.Values.OrderBy(entry => entry.WeaponIndex))
            {
                AmmoState state = data.weaponAmmo.FirstOrDefault(entry => entry != null && entry.weaponId == definition.WeaponId);
                state ??= new AmmoState
                {
                    weaponId = definition.WeaponId,
                    clip = definition.InitialClip,
                    reserve = definition.InitialReserve
                };
                state.clip = Math.Max(0, Math.Min(definition.ClipSize, state.clip));
                state.reserve = Math.Max(0, Math.Min(definition.ReserveCap, state.reserve));
                ammo.Add(state);
            }
            data.weaponAmmo = ammo;

            data.claimedRewardIds ??= new List<string>();
            data.claimedRewardIds = data.claimedRewardIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal)
                .ToList();

            data.weaponUpgradeLevel = Math.Max(1, data.weaponUpgradeLevel);
            data.plasmaUpgrades = Math.Min(UpgradeMaxLevel(PlasmaUpgradeId), Math.Max(0, data.plasmaUpgrades));
            data.suitUpgrades = Math.Min(UpgradeMaxLevel(SuitUpgradeId), Math.Max(0, data.suitUpgrades));
            data.gloveUpgrades = Math.Min(UpgradeMaxLevel(GloveUpgradeId), Math.Max(0, data.gloveUpgrades));
            data.characterExperience = Math.Max(0, data.characterExperience);
            data.characterLevel = LevelForExperience(data.characterExperience);

            data.collectedLogIds = NormalizeIds(data.collectedLogIds);
            data.openedVaultIds = NormalizeIds(data.openedVaultIds);
            data.activeRelayIds = NormalizeIds(data.activeRelayIds);
            data.settlementVisits = NormalizeTextIds(data.settlementVisits);
            data.fieldArchiveIds = NormalizeTextIds(data.fieldArchiveIds);
            data.environmentStoryIds = NormalizeTextIds(data.environmentStoryIds);
            data.worldLifeCorePurchases = NormalizeTextIds(data.worldLifeCorePurchases);
            data.saveVersion = CurrentVersion;
        }

        private static List<int> NormalizeIds(List<int> values) =>
            (values ?? new List<int>()).Where(id => id >= 0).Distinct().OrderBy(id => id).ToList();

        private static List<string> NormalizeTextIds(List<string> values) =>
            (values ?? new List<string>()).Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList();

        internal static int Quantity(SaveData data, string id)
        {
            if (data?.inventory == null) return 0;
            ItemStack stack = data.inventory.FirstOrDefault(entry => entry != null && entry.id == id);
            return stack?.quantity ?? 0;
        }

        internal static bool Add(SaveData data, string id, int amount)
        {
            if (data == null || amount <= 0 || !Catalog.Items.TryGetValue(id, out var definition)) return false;
            data.inventory ??= new List<ItemStack>();
            ItemStack stack = data.inventory.FirstOrDefault(entry => entry != null && entry.id == id);
            int current = stack?.quantity ?? 0;
            int next = (int)Math.Min(definition.StackCap, (long)current + amount);
            if (next == current) return false;
            if (stack == null)
            {
                stack = new ItemStack { id = id };
                data.inventory.Add(stack);
            }
            stack.quantity = next;
            return true;
        }

        internal static bool Remove(SaveData data, string id, int amount)
        {
            if (data?.inventory == null || amount <= 0) return false;
            ItemStack stack = data.inventory.FirstOrDefault(entry => entry != null && entry.id == id);
            if (stack == null || stack.quantity < amount) return false;
            stack.quantity -= amount;
            if (stack.quantity <= 0) data.inventory.Remove(stack);
            return true;
        }

        internal static bool HasClaimed(SaveData data, string claimId) =>
            data?.claimedRewardIds != null && data.claimedRewardIds.Contains(claimId);

        internal static void MarkClaimed(SaveData data, string claimId)
        {
            if (data == null || string.IsNullOrWhiteSpace(claimId)) return;
            data.claimedRewardIds ??= new List<string>();
            if (!data.claimedRewardIds.Contains(claimId)) data.claimedRewardIds.Add(claimId);
        }

        internal static bool GrantOnce(SaveData data, string claimId, string itemId, int amount)
        {
            if (HasClaimed(data, claimId)) return false;
            if (!Add(data, itemId, amount)) return false;
            MarkClaimed(data, claimId);
            return true;
        }

        internal static bool IsUnlocked(SaveData data, string itemId) =>
            data?.unlockedItemIds != null && data.unlockedItemIds.Contains(itemId);

        internal static string Equipped(SaveData data, string slot) =>
            data?.equipment?.FirstOrDefault(entry => entry != null && entry.slot == slot)?.itemId ?? "";

        internal static bool Equip(SaveData data, string slot, string itemId)
        {
            if (data == null || !Catalog.Items.TryGetValue(itemId, out var item) || item.Slot != slot || !IsUnlocked(data, itemId))
                return false;
            data.equipment ??= new List<EquipmentEntry>();
            EquipmentEntry entry = data.equipment.FirstOrDefault(current => current != null && current.slot == slot);
            if (entry == null)
            {
                entry = new EquipmentEntry { slot = slot };
                data.equipment.Add(entry);
            }
            entry.itemId = itemId;
            return true;
        }

        internal static int WeaponCount => Catalog.AmmoByIndex.Count;

        internal static string WeaponId(int index) =>
            Catalog.AmmoByIndex.TryGetValue(index, out var definition) ? definition.WeaponId : "";

        internal static int WeaponIndex(string weaponId) =>
            Catalog.AmmoByWeapon.TryGetValue(weaponId ?? "", out var definition) ? definition.WeaponIndex : -1;

        internal static string WeaponName(int index) =>
            Catalog.AmmoByIndex.TryGetValue(index, out var definition) &&
            Catalog.Items.TryGetValue(definition.WeaponId, out var item) ? item.Name : "Unbekannte Waffe";

        internal static AmmoState AmmoFor(SaveData data, string weaponId)
        {
            if (data == null || !Catalog.AmmoByWeapon.TryGetValue(weaponId, out var definition)) return null;
            data.weaponAmmo ??= new List<AmmoState>();
            AmmoState state = data.weaponAmmo.FirstOrDefault(entry => entry != null && entry.weaponId == weaponId);
            if (state == null)
            {
                state = new AmmoState
                {
                    weaponId = weaponId,
                    clip = definition.InitialClip,
                    reserve = definition.InitialReserve
                };
                data.weaponAmmo.Add(state);
            }
            state.clip = Math.Max(0, Math.Min(definition.ClipSize, state.clip));
            state.reserve = Math.Max(0, Math.Min(definition.ReserveCap, state.reserve));
            return state;
        }

        internal static void LoadAmmo(SaveData data, int[] clips, int[] reserves)
        {
            for (int index = 0; index < WeaponCount; index++)
            {
                WeaponAmmoDefinition definition = Catalog.AmmoByIndex[index];
                AmmoState state = AmmoFor(data, definition.WeaponId);
                clips[index] = state.clip;
                reserves[index] = state.reserve;
            }
        }

        internal static void StoreAmmo(SaveData data, int[] clips, int[] reserves)
        {
            for (int index = 0; index < WeaponCount && index < clips.Length && index < reserves.Length; index++)
            {
                WeaponAmmoDefinition definition = Catalog.AmmoByIndex[index];
                AmmoState state = AmmoFor(data, definition.WeaponId);
                state.clip = Math.Max(0, Math.Min(definition.ClipSize, clips[index]));
                state.reserve = Math.Max(0, Math.Min(definition.ReserveCap, reserves[index]));
            }
        }

        internal static int UpgradeLevel(SaveData data, string id)
        {
            switch (id)
            {
                case PlasmaUpgradeId: return data?.plasmaUpgrades ?? 0;
                case SuitUpgradeId: return data?.suitUpgrades ?? 0;
                case GloveUpgradeId: return data?.gloveUpgrades ?? 0;
                default: return 0;
            }
        }

        internal static int UpgradeMaxLevel(string id) =>
            Catalog.Upgrades.TryGetValue(id ?? "", out var definition) ? definition.MaxLevel : 0;

        internal static string UpgradeName(string id) =>
            Catalog.Upgrades.TryGetValue(id ?? "", out var definition) ? definition.Name : "Unbekanntes Upgrade";

        internal static int UpgradeCost(SaveData data, string id)
        {
            if (!Catalog.Upgrades.TryGetValue(id ?? "", out var definition)) return 0;
            int level = UpgradeLevel(data, id);
            return definition.BaseCost + definition.CostStep * (level / 2);
        }

        internal static bool TryUpgrade(SaveData data, string id)
        {
            if (!Catalog.Upgrades.TryGetValue(id ?? "", out var definition)) return false;
            int level = UpgradeLevel(data, id);
            if (level >= definition.MaxLevel) return false;
            int cost = definition.BaseCost + definition.CostStep * (level / 2);
            if (!Remove(data, UpgradeCoreId, cost)) return false;
            switch (id)
            {
                case PlasmaUpgradeId: data.plasmaUpgrades = level + 1; break;
                case SuitUpgradeId: data.suitUpgrades = level + 1; break;
                case GloveUpgradeId: data.gloveUpgrades = level + 1; break;
                default: return false;
            }
            return true;
        }

        internal static int LevelForExperience(int experience)
        {
            int level = 1 + (int)Math.Floor(Math.Sqrt(Math.Max(0, experience) / 100.0));
            return Math.Max(1, Math.Min(10, level));
        }

        internal static int MissionExperience(bool isMain, int chapter) =>
            isMain ? 100 + Math.Max(1, chapter) * 20 : 40 + Math.Max(1, chapter) * 10;
    }
}
