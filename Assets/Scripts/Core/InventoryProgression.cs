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
        internal readonly Dictionary<string, InventoryItemDefinition> Items =
            new Dictionary<string, InventoryItemDefinition>(StringComparer.Ordinal);
        internal readonly Dictionary<string, WeaponAmmoDefinition> AmmoByWeapon =
            new Dictionary<string, WeaponAmmoDefinition>(StringComparer.Ordinal);
        internal readonly Dictionary<int, WeaponAmmoDefinition> AmmoByIndex = new Dictionary<int, WeaponAmmoDefinition>();
        internal readonly Dictionary<string, UpgradeDefinition> Upgrades =
            new Dictionary<string, UpgradeDefinition>(StringComparer.Ordinal);
        internal readonly Dictionary<string, string> DefaultEquipment =
            new Dictionary<string, string>(StringComparer.Ordinal);
    }

    internal static class InventoryCatalog
    {
        private static InventoryCatalogData cached;
        internal static InventoryCatalogData Data => cached ??= Load();

        private static InventoryCatalogData Load()
        {
            TextAsset asset = Resources.Load<TextAsset>("InventoryProgression");
            if (!asset) throw new FormatException("Inventar-/Fortschrittskatalog fehlt.");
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
                catch (Exception exception) when (exception is FormatException ||
                    exception is IndexOutOfRangeException || exception is ArgumentException)
                {
                    throw new FormatException("InventoryProgression Zeile " + (i + 1) + ": " + exception.Message, exception);
                }
            }

            if (catalog.Items.Count != 14 || catalog.AmmoByIndex.Count != 5 ||
                catalog.Upgrades.Count != 3 || catalog.DefaultEquipment.Count != 3)
                throw new FormatException("Inventar-/Fortschrittskatalog ist unvollständig.");
            foreach (WeaponAmmoDefinition ammo in catalog.AmmoByIndex.Values)
            {
                if (!catalog.Items.TryGetValue(ammo.WeaponId, out var weapon) || weapon.Category != "weapon" ||
                    weapon.WeaponIndex != ammo.WeaponIndex || !catalog.Items.TryGetValue(ammo.AmmoId, out var item) ||
                    item.Category != "ammo")
                    throw new FormatException("Munition verweist auf einen unbekannten Gegenstand.");
            }
            foreach (var pair in catalog.DefaultEquipment)
                if (!catalog.Items.TryGetValue(pair.Value, out var item) || item.Slot != pair.Key ||
                    (item.Category != "weapon" && item.Category != "equipment"))
                    throw new FormatException("Ungültige Standardausrüstung: " + pair.Key);
            return catalog;
        }

        private static void ParseItem(InventoryCatalogData catalog, string[] fields)
        {
            if (fields.Length != 8 || string.IsNullOrWhiteSpace(fields[1]) ||
                string.IsNullOrWhiteSpace(fields[2])) throw new FormatException("Ungültiger Gegenstand.");
            string category = fields[3];
            if (category != "weapon" && category != "ammo" && category != "equipment" && category != "resource")
                throw new FormatException("Unbekannte Gegenstandskategorie: " + category);
            int cap = int.Parse(fields[5], CultureInfo.InvariantCulture);
            int initial = int.Parse(fields[6], CultureInfo.InvariantCulture);
            int weaponIndex = int.Parse(fields[7], CultureInfo.InvariantCulture);
            if (cap <= 0 || initial < 0 || initial > cap) throw new FormatException("Ungültige Mengenregel.");
            if (category == "weapon" && (weaponIndex < 0 || weaponIndex > 4 || fields[4] != "weapon" ||
                catalog.Items.Values.Any(item => item.Category == "weapon" && item.WeaponIndex == weaponIndex)))
                throw new FormatException("Waffe ohne eindeutigen Slot/Index.");
            if (category == "equipment" && fields[4] != "suit" && fields[4] != "glove")
                throw new FormatException("Ausrüstung ohne gültigen Slot.");
            if (category != "weapon" && category != "equipment" && weaponIndex != -1)
                throw new FormatException("Nur Waffen oder Ausrüstung besitzen einen Slot/Index.");
            if (catalog.Items.ContainsKey(fields[1])) throw new FormatException("Doppelte Gegenstands-ID: " + fields[1]);
            catalog.Items.Add(fields[1], new InventoryItemDefinition
            {
                Id = fields[1], Name = fields[2], Category = category, Slot = fields[4],
                StackCap = cap, InitialQuantity = initial, WeaponIndex = weaponIndex
            });
        }

        private static void ParseAmmo(InventoryCatalogData catalog, string[] fields)
        {
            if (fields.Length != 8) throw new FormatException("Ungültiger Munitionseintrag.");
            int index = int.Parse(fields[1], CultureInfo.InvariantCulture);
            int clip = int.Parse(fields[4], CultureInfo.InvariantCulture);
            int reserve = int.Parse(fields[5], CultureInfo.InvariantCulture);
            int initialClip = int.Parse(fields[6], CultureInfo.InvariantCulture);
            int initialReserve = int.Parse(fields[7], CultureInfo.InvariantCulture);
            if (index < 0 || index > 4 || clip <= 0 || reserve < 0 ||
                (index == 0 ? reserve != 0 : reserve == 0) || initialClip < 0 || initialClip > clip ||
                initialReserve < 0 || initialReserve > reserve)
                throw new FormatException("Ungültige Munitionsgrenzen.");
            if (catalog.AmmoByIndex.ContainsKey(index) || catalog.AmmoByWeapon.ContainsKey(fields[2]))
                throw new FormatException("Doppelter Munitions-/Waffeneintrag.");
            var definition = new WeaponAmmoDefinition
            {
                WeaponIndex = index, WeaponId = fields[2], AmmoId = fields[3], ClipSize = clip,
                ReserveCap = reserve, InitialClip = initialClip, InitialReserve = initialReserve
            };
            catalog.AmmoByIndex.Add(index, definition);
            catalog.AmmoByWeapon.Add(definition.WeaponId, definition);
        }

        private static void ParseUpgrade(InventoryCatalogData catalog, string[] fields)
        {
            if (fields.Length != 6) throw new FormatException("Ungültiger Upgrade-Eintrag.");
            int max = int.Parse(fields[3], CultureInfo.InvariantCulture);
            int baseCost = int.Parse(fields[4], CultureInfo.InvariantCulture);
            int step = int.Parse(fields[5], CultureInfo.InvariantCulture);
            if (max <= 0 || baseCost <= 0 || step < 0) throw new FormatException("Ungültige Upgrade-Kosten/Stufen.");
            if (catalog.Upgrades.ContainsKey(fields[1])) throw new FormatException("Doppelte Upgrade-ID: " + fields[1]);
            catalog.Upgrades.Add(fields[1], new UpgradeDefinition
            {
                Id = fields[1], Name = fields[2], MaxLevel = max, BaseCost = baseCost, CostStep = step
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

    public static class InventoryRules
    {
        public const int CurrentVersion = 2;
        public const string UpgradeCoreId = "resource.upgrade-core";
        public const string SupplyTokenId = "resource.supply-token";
        public const string WeaponSlot = "weapon";
        public const string SuitSlot = "suit";
        public const string GloveSlot = "glove";
        public const string PlasmaUpgradeId = "upgrade.plasma";
        public const string SuitUpgradeId = "upgrade.suit";
        public const string GloveUpgradeId = "upgrade.glove";
        private static InventoryCatalogData Catalog => InventoryCatalog.Data;

        public static void Normalize(SaveData data)
        {
            if (data == null) return;
            InventoryCatalogData catalog = Catalog;
            bool migrating = data.saveVersion < CurrentVersion;
            data.inventory ??= new List<ItemStack>();
            var merged = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (ItemStack stack in data.inventory)
            {
                if (stack == null || string.IsNullOrWhiteSpace(stack.id) ||
                    !catalog.Items.TryGetValue(stack.id, out var definition)) continue;
                merged.TryGetValue(stack.id, out int current);
                merged[stack.id] = (int)Math.Min(definition.StackCap, (long)current + Math.Max(0, stack.quantity));
            }
            if (migrating && !merged.ContainsKey(UpgradeCoreId) && data.upgradeCores > 0)
                merged[UpgradeCoreId] = Math.Min(catalog.Items[UpgradeCoreId].StackCap, data.upgradeCores);
            if (migrating && !merged.ContainsKey(SupplyTokenId) && data.supplyTokens > 0)
                merged[SupplyTokenId] = Math.Min(catalog.Items[SupplyTokenId].StackCap, data.supplyTokens);
            data.inventory = ToStacks(merged);
            data.upgradeCores = Quantity(data, UpgradeCoreId);
            data.supplyTokens = Quantity(data, SupplyTokenId);

            data.unlockedItemIds ??= new List<string>();
            var unlocked = new HashSet<string>(data.unlockedItemIds.Where(id =>
                !string.IsNullOrWhiteSpace(id) && catalog.Items.ContainsKey(id)), StringComparer.Ordinal);
            foreach (InventoryItemDefinition item in catalog.Items.Values)
                if (item.InitialQuantity > 0) unlocked.Add(item.Id);
            foreach (var stack in merged)
                if (stack.Value > 0 && catalog.Items.TryGetValue(stack.Key, out var item) &&
                    (item.Category == "weapon" || item.Category == "equipment")) unlocked.Add(item.Id);
            data.unlockedItemIds = unlocked.OrderBy(id => id, StringComparer.Ordinal).ToList();

            data.equipment ??= new List<EquipmentEntry>();
            var equipped = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (EquipmentEntry entry in data.equipment)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.slot) || string.IsNullOrWhiteSpace(entry.itemId) ||
                    !catalog.Items.TryGetValue(entry.itemId, out var item) || item.Slot != entry.slot ||
                    !unlocked.Contains(entry.itemId) || equipped.ContainsKey(entry.slot)) continue;
                equipped.Add(entry.slot, entry.itemId);
            }
            if (!equipped.ContainsKey(WeaponSlot))
            {
                string selected = WeaponId(Math.Max(0, Math.Min(WeaponCount - 1, data.selectedWeapon)));
                if (unlocked.Contains(selected)) equipped.Add(WeaponSlot, selected);
            }
            foreach (var pair in catalog.DefaultEquipment)
                if (!equipped.ContainsKey(pair.Key)) equipped.Add(pair.Key, pair.Value);
            data.equipment = equipped.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new EquipmentEntry { slot = pair.Key, itemId = pair.Value }).ToList();

            data.weaponAmmoById ??= new List<AmmoState>();
            var ammoStates = new List<AmmoState>(catalog.AmmoByIndex.Count);
            int[] legacyClip = data.weaponAmmo;
            int[] legacyReserve = data.weaponReserve;
            foreach (WeaponAmmoDefinition definition in catalog.AmmoByIndex.Values.OrderBy(entry => entry.WeaponIndex))
            {
                AmmoState state = data.weaponAmmoById.FirstOrDefault(entry =>
                    entry != null && entry.weaponId == definition.WeaponId);
                if (state == null)
                {
                    int clip = legacyClip != null && legacyClip.Length == catalog.AmmoByIndex.Count
                        ? legacyClip[definition.WeaponIndex] : definition.InitialClip;
                    int reserve = legacyReserve != null && legacyReserve.Length == catalog.AmmoByIndex.Count
                        ? legacyReserve[definition.WeaponIndex] : definition.InitialReserve;
                    state = new AmmoState { weaponId = definition.WeaponId, clip = clip, reserve = reserve };
                }
                state.clip = Math.Max(0, Math.Min(definition.ClipSize, state.clip));
                state.reserve = Math.Max(0, Math.Min(definition.ReserveCap, state.reserve));
                ammoStates.Add(state);
            }
            data.weaponAmmoById = ammoStates;
            MirrorAmmo(data);

            data.claimedRewardIds ??= new List<string>();
            data.claimedRewardIds = data.claimedRewardIds
                .Where(id => IsValidId(id, 256)).Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal).Take(4096).ToList();
            data.weaponUpgradeLevel = Math.Max(1, Math.Min(4, data.weaponUpgradeLevel));
            data.plasmaUpgrades = ClampUpgrade(PlasmaUpgradeId, data.plasmaUpgrades);
            data.suitUpgrades = ClampUpgrade(SuitUpgradeId, data.suitUpgrades);
            data.gloveUpgrades = ClampUpgrade(GloveUpgradeId, data.gloveUpgrades);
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

        private static int ClampUpgrade(string id, int value) => Math.Max(0, Math.Min(UpgradeMaxLevel(id), value));

        private static List<ItemStack> ToStacks(Dictionary<string, int> values) => values
            .Where(pair => pair.Value > 0).OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new ItemStack { id = pair.Key, quantity = pair.Value }).ToList();

        private static List<int> NormalizeIds(List<int> values) =>
            (values ?? new List<int>()).Where(id => id >= 0).Distinct().OrderBy(id => id).ToList();

        private static List<string> NormalizeTextIds(List<string> values) =>
            (values ?? new List<string>()).Where(id => IsValidId(id, 256))
                .Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList();

        private static bool IsValidId(string value, int maximum) => !string.IsNullOrWhiteSpace(value) &&
            value.Length <= maximum && !value.Any(char.IsControl);

        public static int Quantity(SaveData data, string id)
        {
            ItemStack stack = data?.inventory?.FirstOrDefault(entry => entry != null && entry.id == id);
            return stack?.quantity ?? 0;
        }

        public static bool Add(SaveData data, string id, int amount)
        {
            if (data == null || amount <= 0) return false;
            Normalize(data);
            if (!Catalog.Items.TryGetValue(id ?? "", out var definition) ||
                definition.Category == "ammo") return false;
            data.inventory ??= new List<ItemStack>();
            ItemStack stack = data.inventory.FirstOrDefault(entry => entry != null && entry.id == id);
            int current = Math.Max(0, stack?.quantity ?? 0);
            int next = (int)Math.Min(definition.StackCap, (long)current + amount);
            if (next == current) return false;
            if (stack == null)
            {
                stack = new ItemStack { id = id };
                data.inventory.Add(stack);
            }
            stack.quantity = next;
            if(definition.Category=="weapon"||definition.Category=="equipment")UnlockItem(data,id);
            if (id == UpgradeCoreId) data.upgradeCores = next;
            if (id == SupplyTokenId) data.supplyTokens = next;
            return true;
        }

        public static bool Remove(SaveData data, string id, int amount)
        {
            if (data == null || amount <= 0) return false;
            Normalize(data);
            if (data.inventory == null || !Catalog.Items.TryGetValue(id ?? "", out var definition) ||
                definition.Category == "ammo") return false;
            ItemStack stack = data.inventory.FirstOrDefault(entry => entry != null && entry.id == id);
            if (stack == null || stack.quantity < amount) return false;
            stack.quantity -= amount;
            if (stack.quantity <= 0) data.inventory.Remove(stack);
            if (id == UpgradeCoreId) data.upgradeCores = Quantity(data, id);
            if (id == SupplyTokenId) data.supplyTokens = Quantity(data, id);
            return true;
        }

        public static bool HasClaimed(SaveData data, string claimId) =>
            data?.claimedRewardIds != null && data.claimedRewardIds.Contains(claimId);

        public static void MarkClaimed(SaveData data, string claimId)
        {
            if (data == null || !IsValidId(claimId, 256)) return;
            data.claimedRewardIds ??= new List<string>();
            if (!data.claimedRewardIds.Contains(claimId)) data.claimedRewardIds.Add(claimId);
        }

        public static bool TryClaimOnce(SaveData data, string claimId)
        {
            if (data == null || !IsValidId(claimId, 256) || HasClaimed(data, claimId)) return false;
            MarkClaimed(data, claimId);
            return true;
        }

        public static bool GrantOnce(SaveData data, string claimId, string itemId, int amount)
        {
            if (HasClaimed(data, claimId) || !Add(data, itemId, amount)) return false;
            MarkClaimed(data, claimId);
            return true;
        }

        public static bool IsUnlocked(SaveData data, string itemId) =>
            data?.unlockedItemIds != null && data.unlockedItemIds.Contains(itemId);

        public static bool UnlockItem(SaveData data,string itemId)
        {
            if(data==null||!Catalog.Items.TryGetValue(itemId??"",out var item)||
                (item.Category!="weapon"&&item.Category!="equipment"))return false;
            data.unlockedItemIds??=new List<string>();
            if(data.unlockedItemIds.Contains(itemId))return false;
            data.unlockedItemIds.Add(itemId);
            return true;
        }

        public static string Equipped(SaveData data, string slot) =>
            data?.equipment?.FirstOrDefault(entry => entry != null && entry.slot == slot)?.itemId ?? "";

        public static bool Equip(SaveData data, string slot, string itemId)
        {
            if (data == null || !Catalog.Items.TryGetValue(itemId ?? "", out var item) || item.Slot != slot ||
                !IsUnlocked(data, itemId)) return false;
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

        public static string ItemName(string id) =>
            Catalog.Items.TryGetValue(id ?? "", out var item) ? item.Name : "Unbekannter Gegenstand";
        public static int StackCapacity(string id) =>
            Catalog.Items.TryGetValue(id ?? "", out var item) ? item.StackCap : 0;

        public static int WeaponCount => Catalog.AmmoByIndex.Count;
        public static string WeaponId(int index) =>
            Catalog.AmmoByIndex.TryGetValue(index, out var definition) ? definition.WeaponId : "";
        public static int WeaponIndex(string weaponId) =>
            Catalog.AmmoByWeapon.TryGetValue(weaponId ?? "", out var definition) ? definition.WeaponIndex : -1;

        public static string WeaponName(int index) =>
            Catalog.AmmoByIndex.TryGetValue(index, out var definition) &&
            Catalog.Items.TryGetValue(definition.WeaponId, out var item) ? item.Name : "Unbekannte Waffe";

        public static AmmoState AmmoFor(SaveData data, string weaponId)
        {
            if (data == null || !Catalog.AmmoByWeapon.TryGetValue(weaponId ?? "", out var definition)) return null;
            data.weaponAmmoById ??= new List<AmmoState>();
            AmmoState state = data.weaponAmmoById.FirstOrDefault(entry => entry != null && entry.weaponId == weaponId);
            if (state == null)
            {
                int clip = data.weaponAmmo != null && data.weaponAmmo.Length == WeaponCount
                    ? data.weaponAmmo[definition.WeaponIndex] : definition.InitialClip;
                int reserve = data.weaponReserve != null && data.weaponReserve.Length == WeaponCount
                    ? data.weaponReserve[definition.WeaponIndex] : definition.InitialReserve;
                state = new AmmoState { weaponId = weaponId, clip = clip, reserve = reserve };
                data.weaponAmmoById.Add(state);
            }
            state.clip = Math.Max(0, Math.Min(definition.ClipSize, state.clip));
            state.reserve = Math.Max(0, Math.Min(definition.ReserveCap, state.reserve));
            return state;
        }

        public static void LoadAmmo(SaveData data, int[] clips, int[] reserves)
        {
            if (data == null || clips == null || reserves == null) return;
            Normalize(data);
            for (int index = 0; index < WeaponCount && index < clips.Length && index < reserves.Length; index++)
            {
                AmmoState state = AmmoFor(data, WeaponId(index));
                clips[index] = state.clip;
                reserves[index] = state.reserve;
            }
        }

        public static void StoreAmmo(SaveData data, int[] clips, int[] reserves)
        {
            if (data == null || clips == null || reserves == null) return;
            Normalize(data);
            for (int index = 0; index < WeaponCount && index < clips.Length && index < reserves.Length; index++)
            {
                WeaponAmmoDefinition definition = Catalog.AmmoByIndex[index];
                AmmoState state = AmmoFor(data, definition.WeaponId);
                state.clip = Math.Max(0, Math.Min(definition.ClipSize, clips[index]));
                state.reserve = Math.Max(0, Math.Min(definition.ReserveCap, reserves[index]));
                SetQuantity(data, definition.AmmoId, state.reserve);
            }
            MirrorAmmo(data);
        }

        private static void MirrorAmmo(SaveData data)
        {
            data.weaponAmmo = new int[WeaponCount];
            data.weaponReserve = new int[WeaponCount];
            foreach (WeaponAmmoDefinition definition in Catalog.AmmoByIndex.Values)
            {
                AmmoState state = AmmoFor(data, definition.WeaponId);
                data.weaponAmmo[definition.WeaponIndex] = state.clip;
                data.weaponReserve[definition.WeaponIndex] = state.reserve;
                SetQuantity(data, definition.AmmoId, state.reserve);
            }
        }

        private static void SetQuantity(SaveData data, string id, int quantity)
        {
            ItemStack stack = data.inventory.FirstOrDefault(entry => entry != null && entry.id == id);
            if (quantity <= 0)
            {
                if (stack != null) data.inventory.Remove(stack);
                return;
            }
            if (stack == null)
            {
                stack = new ItemStack { id = id };
                data.inventory.Add(stack);
            }
            stack.quantity = Math.Min(Catalog.Items[id].StackCap, quantity);
        }

        public static int UpgradeLevel(SaveData data, string id)
        {
            switch (id)
            {
                case PlasmaUpgradeId: return data?.plasmaUpgrades ?? 0;
                case SuitUpgradeId: return data?.suitUpgrades ?? 0;
                case GloveUpgradeId: return data?.gloveUpgrades ?? 0;
                default: return 0;
            }
        }

        public static int UpgradeMaxLevel(string id) =>
            Catalog.Upgrades.TryGetValue(id ?? "", out var definition) ? definition.MaxLevel : 0;

        public static string UpgradeName(string id) =>
            Catalog.Upgrades.TryGetValue(id ?? "", out var definition) ? definition.Name : "Unbekanntes Upgrade";

        public static int UpgradeCost(SaveData data, string id)
        {
            if (!Catalog.Upgrades.TryGetValue(id ?? "", out var definition)) return 0;
            int level = UpgradeLevel(data, id);
            return definition.BaseCost + definition.CostStep * (level / 2);
        }

        public static bool TryUpgrade(SaveData data, string id)
        {
            if (data == null || !Catalog.Upgrades.TryGetValue(id ?? "", out var definition)) return false;
            int level = UpgradeLevel(data, id);
            if (level >= definition.MaxLevel || !Remove(data, UpgradeCoreId, UpgradeCost(data, id))) return false;
            switch (id)
            {
                case PlasmaUpgradeId: data.plasmaUpgrades = level + 1; break;
                case SuitUpgradeId: data.suitUpgrades = level + 1; break;
                case GloveUpgradeId: data.gloveUpgrades = level + 1; break;
                default: return false;
            }
            return true;
        }

        public static int LevelForExperience(int experience)
        {
            int level = 1 + (int)Math.Floor(Math.Sqrt(Math.Max(0, experience) / 100.0));
            return Math.Max(1, Math.Min(10, level));
        }

        public static int MissionExperience(bool isMain, int chapter) =>
            isMain ? 100 + Math.Max(1, chapter) * 20 : 40 + Math.Max(1, chapter) * 10;
    }
}