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
        public int saveFormatVersion = 1;
        public List<Vector3> mapTrail=new List<Vector3>();
        public int mapEntrance=-1;
        public List<Vector3> mapKnownExits=new List<Vector3>();
        public List<Vector3> exploredMapCells=new List<Vector3>();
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
        public int[] weaponAmmo;
        public int[] weaponReserve;
        public int selectedWeapon;
        public int upgradeCores;
        public int plasmaUpgrades;
        public int suitUpgrades;
        public int gloveUpgrades;
        public bool campaignCompleted;
        public List<int> collectedLogIds = new List<int>();
        public List<int> openedVaultIds = new List<int>();
        public List<int> activeRelayIds = new List<int>();
    }

    public static class SaveSystem
    {
        private static string SavePath => Path.Combine(Application.persistentDataPath, "aetherfall_save.json");
        public static bool HasSave => Read(SavePath)!=null || Read(SavePath + ".tmp")!=null || Read(SavePath + ".bak")!=null;

        public static void Save(SaveData data)
        {
            if(data==null)return;
            data.saveFormatVersion=1;
            string path = SavePath;
            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Application.persistentDataPath);
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(path))
                {
                    try { File.Replace(temp, path, Read(path)!=null ? path + ".bak" : null); }
                    catch (System.PlatformNotSupportedException)
                    {
                        if(Read(path)!=null)File.Copy(path, path + ".bak", true);
                        File.Delete(path);
                        File.Move(temp, path);
                    }
                }
                else File.Move(temp, path);
            }
            catch (System.Exception exception) when (exception is IOException || exception is System.UnauthorizedAccessException)
            {
                Debug.LogWarning("Spielstand konnte nicht gespeichert werden: " + exception.Message);
            }
        }

        public static SaveData Load() => Read(SavePath) ?? Read(SavePath + ".tmp") ?? Read(SavePath + ".bak") ?? new SaveData();

        private static SaveData Read(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string json=File.ReadAllText(path);
                if(string.IsNullOrWhiteSpace(json)||!json.TrimStart().StartsWith("{")||!json.TrimEnd().EndsWith("}"))return null;
                // Older saves have no version marker but always contain these fields.
                if(!json.Contains("\"playerPosition\"")||!json.Contains("\"playerHealth\"")||!json.Contains("\"missionProgress\""))return null;
                var data = JsonUtility.FromJson<SaveData>(json);
                if (data == null || data.saveFormatVersion>1) return null;
                data.mapKnownExits ??= new List<Vector3>();
                data.mapKnownExits.RemoveAll(v=>float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsNaN(v.z)||Mathf.Abs(v.x)>2000f||Mathf.Abs(v.z)>2000f||Mathf.Abs(v.y)>500f);
                data.mapKnownExits=new List<Vector3>(new HashSet<Vector3>(data.mapKnownExits));
                if(data.mapKnownExits.Count>128)data.mapKnownExits.RemoveRange(0,data.mapKnownExits.Count-128);
                data.exploredMapCells ??= new List<Vector3>();
                data.exploredMapCells.RemoveAll(v=>float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsNaN(v.z)||Mathf.Abs(v.x)>2000f||Mathf.Abs(v.z)>2000f||Mathf.Abs(v.y)>500f);
                if(data.exploredMapCells.Count>16384)data.exploredMapCells.RemoveRange(0,data.exploredMapCells.Count-16384);
                data.mapTrail ??= new List<Vector3>();
                if(data.mapTrail.Count>4096){data.mapTrail.RemoveRange(0,data.mapTrail.Count-4096);data.mapEntrance=-1;}
                if(data.mapTrail.Exists(v=>float.IsNaN(v.x)||float.IsNaN(v.y)||float.IsNaN(v.z)||Mathf.Abs(v.x)>2000f||Mathf.Abs(v.z)>2000f||Mathf.Abs(v.y)>500f)){data.mapTrail.Clear();data.mapEntrance=-1;}
                if(data.mapEntrance<0||data.mapEntrance>=data.mapTrail.Count)data.mapEntrance=-1;
                data.missionProgress ??= new List<MissionProgress>();
                data.worldLifeEvents ??= new List<WorldLifeEventProgress>();
                data.worldLifeEvents.RemoveAll(e=>e==null||string.IsNullOrEmpty(e.id));
                var lifeRecords=new Dictionary<string,WorldLifeEventProgress>();
                foreach(var e in data.worldLifeEvents)
                    if(!lifeRecords.TryGetValue(e.id,out var old)||old.stage<e.stage)lifeRecords[e.id]=e;
                data.worldLifeEvents=new List<WorldLifeEventProgress>(lifeRecords.Values);
                foreach(var e in data.worldLifeEvents)e.stage=Mathf.Clamp(e.stage,0,2);
                data.worldLifeCorePurchases ??= new List<string>();
                data.worldLifeCorePurchases.RemoveAll(string.IsNullOrWhiteSpace);
                data.supplyTokens=Mathf.Clamp(data.supplyTokens,0,20);
                data.fieldworkProgress ??= new List<FieldworkProgress>();
                data.fieldworkProgress.RemoveAll(entry=>entry==null||string.IsNullOrEmpty(entry.id));
                var fieldRecords=new Dictionary<string,FieldworkProgress>();
                foreach(var entry in data.fieldworkProgress)
                    if(!fieldRecords.TryGetValue(entry.id,out var old)||old.stage<entry.stage)fieldRecords[entry.id]=entry;
                data.fieldworkProgress=new List<FieldworkProgress>(fieldRecords.Values);
                foreach(var entry in data.fieldworkProgress)entry.stage=Mathf.Clamp(entry.stage,0,4);
                data.settlementVisits ??= new List<string>();
                data.settlementVisits.RemoveAll(string.IsNullOrWhiteSpace);
                data.settlementVisits=new List<string>(new HashSet<string>(data.settlementVisits));
                data.fieldArchiveIds ??= new List<string>();
                data.environmentStoryIds ??= new List<string>();
                data.environmentStoryIds.RemoveAll(string.IsNullOrWhiteSpace);
                data.fieldArchiveIds.RemoveAll(string.IsNullOrWhiteSpace);
                data.fieldArchiveIds=new List<string>(new HashSet<string>(data.fieldArchiveIds));
                data.environmentStoryIds=new List<string>(new HashSet<string>(data.environmentStoryIds));
                data.worldLifeCorePurchases=new List<string>(new HashSet<string>(data.worldLifeCorePurchases));
                data.storyDecisions ??= new List<StoryDecision>();
                data.investigationProgress ??= new List<InvestigationProgress>();
                data.investigationProgress.RemoveAll(entry => entry == null || string.IsNullOrEmpty(entry.id));
                data.storyDecisions.RemoveAll(decision => decision == null || string.IsNullOrEmpty(decision.id) ||
                    string.IsNullOrEmpty(decision.value));
                if (data.missionProgress.Count == 0)
                {
                    data.campaignCompleted = false;
                }
                data.deathsCount=Mathf.Max(0,data.deathsCount);
                if(float.IsNaN(data.playTimeSeconds)||float.IsInfinity(data.playTimeSeconds)||data.playTimeSeconds<0)data.playTimeSeconds=0;
                data.upgradeCores=Mathf.Max(0,data.upgradeCores);
                data.plasmaUpgrades=Mathf.Clamp(data.plasmaUpgrades,0,1000);
                data.suitUpgrades=Mathf.Clamp(data.suitUpgrades,0,1000);
                data.gloveUpgrades=Mathf.Clamp(data.gloveUpgrades,0,1000);
                data.weaponUpgradeLevel = Mathf.Clamp(data.weaponUpgradeLevel,1,1000);
                if(float.IsNaN(data.playerHealth)||float.IsInfinity(data.playerHealth)||data.playerHealth<=0)
                    data.playerHealth=100f+25f*data.suitUpgrades;
                data.playerHealth=Mathf.Min(data.playerHealth,100f+25f*data.suitUpgrades);
                Vector3 p=data.playerPosition;
                if(float.IsNaN(p.x)||float.IsNaN(p.y)||float.IsNaN(p.z)||
                   p.x< -1150f||p.x>1250f||p.z< -850f||p.z>950f||p.y<.5f||p.y>90f)
                    data.playerPosition=new Vector3(0,2.2f,-15f);
                data.missionProgress.RemoveAll(e=>e==null||string.IsNullOrWhiteSpace(e.id));
                data.collectedLogIds ??= new List<int>();
                data.openedVaultIds ??= new List<int>();
                data.activeRelayIds ??= new List<int>();
                data.collectedLogIds.RemoveAll(id=>id<0||id>=StoryData.LoreEntries.Length);
                data.collectedLogIds=new List<int>(new HashSet<int>(data.collectedLogIds));
                data.openedVaultIds.RemoveAll(id=>id<0||id>=3);
                data.openedVaultIds=new List<int>(new HashSet<int>(data.openedVaultIds));
                data.activeRelayIds.RemoveAll(id=>id<0||id>=6);
                data.activeRelayIds=new List<int>(new HashSet<int>(data.activeRelayIds));
                data.loreCollected=data.collectedLogIds.Count;
                data.vaultsOpened=data.openedVaultIds.Count;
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