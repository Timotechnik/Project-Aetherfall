using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Aetherfall.Core
{
    [System.Serializable]
    public class SaveData
    {
        public int currentAct = 1;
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
        public bool bossEncounterStarted;
        public bool campaignCompleted;
        public List<int> collectedLogIds = new List<int>();
        public List<int> openedVaultIds = new List<int>();
        public List<int> activeRelayIds = new List<int>();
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
                data.currentAct = Mathf.Clamp(data.currentAct, 1, StoryData.Missions.Count);
                data.weaponUpgradeLevel = Mathf.Max(1, data.weaponUpgradeLevel);
                data.collectedLogIds ??= new List<int>();
                data.openedVaultIds ??= new List<int>();
                data.activeRelayIds ??= new List<int>();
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
