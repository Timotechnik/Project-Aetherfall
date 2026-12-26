using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Aetherfall.Core
{
    [System.Serializable]
    public sealed class MissionProgress
    {
        public string id;
        public int completedSteps;
    }

    [System.Serializable]
    public sealed class StoryDecision
    {
        public string id;
        public string value;
    }

    [System.Serializable]
    public sealed class InvestigationProgress
    {
        public string id;
        public int mask;
    }

    [System.Serializable]
    public sealed class FieldworkProgress
    {
        public string id;
        public int stage;
    }

    [System.Serializable]
    public sealed class WorldLifeEventProgress
    {
        public string id;
        public int stage;
    }

    [System.Serializable]
    public class SaveData
    {
        public int saveVersion;
        public int supplyTokens;
        public List<WorldLifeEventProgress> worldLifeEvents=new List<WorldLifeEventProgress>();
        public List<string> worldLifeCorePurchases=new List<string>();
        public List<FieldworkProgress> fieldworkProgress = new List<FieldworkProgress>();
        public List<MissionProgress> missionProgress = new List<MissionProgress>();
        public string trackedMissionId = "";
        public string trackedSettlementId = "";
        public List<string> settlementVisits = new List<string>();
        public List<string> fieldArchiveIds = new List<string>();
        public List<string> environmentStoryIds = new List<string>();
        public List<StoryDecision> storyDecisions = new List<StoryDecision>();
        public List<InvestigationProgress> investigationProgress = new List<InvestigationProgress>();
        public int deathsCount;
        public float playTimeSeconds;
        public int loreCollected;
        public int vaultsOpened;
        public int weaponUpgradeLevel = 1;
        public Vector3 playerPosition = new Vector3(0, 2.2f, -15f);
        public float playerHealth = 100f;
        public int upgradeCores;
        public int plasmaUpgrades;
        public int suitUpgrades;
        public int gloveUpgrades;
        public int characterExperience;
        public int characterLevel = 1;
        public bool campaignCompleted;
        public List<int> collectedLogIds = new List<int>();
        public List<int> openedVaultIds = new List<int>();
        public List<int> activeRelayIds = new List<int>();
        public List<ItemStack> inventory = new List<ItemStack>();
        public List<AmmoState> weaponAmmo = new List<AmmoState>();
        public List<EquipmentEntry> equipment = new List<EquipmentEntry>();
        public List<string> unlockedItemIds = new List<string>();
        public List<string> claimedRewardIds = new List<string>();
    }

    public static class SaveSystem
    {
        private static string SavePath => Path.Combine(Application.persistentDataPath, "aetherfall_save.json");
        public static bool HasSave => File.Exists(SavePath) || File.Exists(SavePath + ".bak");

        public static void Save(SaveData data)
        {
            string path = SavePath;
            string temp = path + ".tmp";
            try
            {
                InventoryRules.Normalize(data);
                Directory.CreateDirectory(Application.persistentDataPath);
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
            }
            catch (System.Exception exception) when (exception is IOException || exception is System.UnauthorizedAccessException)
            {
                Debug.LogWarning("Spielstand konnte nicht gespeichert werden: " + exception.Message);
            }
        }

        public static SaveData Load() => Read(SavePath) ?? Read(SavePath + ".bak") ?? new SaveData();

        private static SaveData Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                if (data == null) return null;
                data.missionProgress ??= new List<MissionProgress>();
                data.worldLifeEvents ??= new List<WorldLifeEventProgress>();
                var lifeIds=new HashSet<string>();
                data.worldLifeEvents.RemoveAll(e=>e==null||string.IsNullOrEmpty(e.id)||!lifeIds.Add(e.id));
                foreach(var e in data.worldLifeEvents)e.stage=Mathf.Clamp(e.stage,0,2);
                data.worldLifeCorePurchases ??= new List<string>();
                data.worldLifeCorePurchases.RemoveAll(string.IsNullOrWhiteSpace);
                data.supplyTokens=Mathf.Clamp(data.supplyTokens,0,20);
                data.fieldworkProgress ??= new List<FieldworkProgress>();
                var fieldIds=new HashSet<string>();
                data.fieldworkProgress.RemoveAll(entry=>entry==null||string.IsNullOrEmpty(entry.id)||!fieldIds.Add(entry.id));
                foreach(var entry in data.fieldworkProgress)entry.stage=Mathf.Clamp(entry.stage,0,4);
                data.settlementVisits ??= new List<string>();
                data.fieldArchiveIds ??= new List<string>();
                data.environmentStoryIds ??= new List<string>();
                data.environmentStoryIds.RemoveAll(string.IsNullOrWhiteSpace);
                data.fieldArchiveIds.RemoveAll(string.IsNullOrWhiteSpace);
                data.storyDecisions ??= new List<StoryDecision>();
                data.investigationProgress ??= new List<InvestigationProgress>();
                data.investigationProgress.RemoveAll(entry => entry == null || string.IsNullOrEmpty(entry.id));
                data.storyDecisions.RemoveAll(decision => decision == null || string.IsNullOrEmpty(decision.id) ||
                    string.IsNullOrEmpty(decision.value));
                if (data.missionProgress.Count == 0)
                {
                    data.campaignCompleted = false;
                }
                data.weaponUpgradeLevel = Mathf.Max(1, data.weaponUpgradeLevel);
                data.collectedLogIds ??= new List<int>();
                data.openedVaultIds ??= new List<int>();
                data.activeRelayIds ??= new List<int>();
                InventoryRules.Normalize(data);
                return data;
            }
            catch (System.Exception exception) when (exception is IOException || exception is System.UnauthorizedAccessException || exception is System.ArgumentException)
            {
                Debug.LogWarning("Spielstand konnte nicht geladen werden: " + exception.Message);
                return null;
            }
        }
    }
}
