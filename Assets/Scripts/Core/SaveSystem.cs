using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Aetherfall.Player;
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
    public sealed class DefenseProgress
    {
        public string id;
        public int cleared;
        public float seconds;
    }

    [System.Serializable]
    public class SaveData
    {
        public int saveFormatVersion = 1;
        public int saveVersion;
        public List<Vector3> mapTrail=new List<Vector3>();
        public int mapEntrance=-1;
        public List<Vector3> mapKnownExits=new List<Vector3>();
        public List<Vector3> exploredMapCells=new List<Vector3>();
        public int supplyTokens;
        public List<WorldLifeEventProgress> worldLifeEvents=new List<WorldLifeEventProgress>();
        public List<string> worldLifeCorePurchases=new List<string>();
        public List<DefenseProgress> defenses = new List<DefenseProgress>();
        public List<string> inspectedFreight = new List<string>();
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
        public int characterExperience;
        public int characterLevel = 1;
        public List<ItemStack> inventory = new List<ItemStack>();
        public List<AmmoState> weaponAmmoById = new List<AmmoState>();
        public List<EquipmentEntry> equipment = new List<EquipmentEntry>();
        public List<string> unlockedItemIds = new List<string>();
        public List<string> claimedRewardIds = new List<string>();
        public bool campaignCompleted;
        public List<int> collectedLogIds = new List<int>();
        public List<int> openedVaultIds = new List<int>();
        public List<int> activeRelayIds = new List<int>();
    }

    public static class SaveSystem
    {
#if UNITY_EDITOR
        private static string regressionSavePath;
#endif
        private static string SavePath
        {
            get
            {
#if UNITY_EDITOR
                if (!string.IsNullOrEmpty(regressionSavePath)) return regressionSavePath;
                string e2ePath = Environment.GetEnvironmentVariable("AETHERFALL_E2E_SAVE_PATH");
                if (!string.IsNullOrWhiteSpace(e2ePath))
                {
                    string fullPath = Path.GetFullPath(e2ePath);
                    string allowedRoot = Path.GetFullPath(Path.Combine(
                        Path.GetDirectoryName(Application.dataPath), "Library", "AetherfallE2E")) + Path.DirectorySeparatorChar;
                    if (!fullPath.StartsWith(allowedRoot, StringComparison.Ordinal))
                        throw new InvalidOperationException("E2E-Spielstände müssen unter Library/AetherfallE2E liegen.");
                    return fullPath;
                }
#endif
                return Path.Combine(Application.persistentDataPath, "aetherfall_save.json");
            }
        }

#if UNITY_EDITOR
        internal static bool IsRegressionSavePathActive
        {
            get { lock (SaveGate) return !string.IsNullOrEmpty(regressionSavePath); }
        }

        public static void SetTestSavePathForRegressionChecks(string path)
        {
            string resolved = string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path);
            lock (SaveGate) regressionSavePath = resolved;
        }

        public static void SetEditorE2ESavePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("E2E-Spielstandspfad fehlt.", nameof(path));
            string fullPath = Path.GetFullPath(path);
            string allowedRoot = Path.GetFullPath(Path.Combine(
                Path.GetDirectoryName(Application.dataPath), "Library", "AetherfallE2E")) + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(allowedRoot, StringComparison.Ordinal))
                throw new ArgumentException("E2E-Spielstände müssen unter Library/AetherfallE2E liegen.", nameof(path));
            Environment.SetEnvironmentVariable("AETHERFALL_E2E_SAVE_PATH", fullPath);
        }
#endif
        private const int PlaintextStorageFormat = 2;
        private const int EncryptedStorageFormat = 3;
        private const long MaxFileBytes = 16 * 1024 * 1024;
        private static readonly object SaveGate = new object();
#if UNITY_EDITOR
        private static Func<string, string, string> testPayloadEncryptor;
        private static Func<string, string, string> testPayloadDecryptor;

        public static void SetTestEncryptionForRegressionChecks(
            Func<string, string, string> encrypt, Func<string, string, string> decrypt)
        {
            if ((encrypt == null) != (decrypt == null))
                throw new ArgumentException("Encryptor und Decryptor müssen gemeinsam gesetzt oder entfernt werden.");
            lock (SaveGate)
            {
                testPayloadEncryptor = encrypt;
                testPayloadDecryptor = decrypt;
            }
        }
#endif

        // The checksum covers the exact serialized payload; Android format 3 additionally
        // authenticates and encrypts that payload with a non-exportable Keystore key.
        [System.Serializable]
        private sealed class SaveEnvelope
        {
            public int storageFormat;
            public long revision;
            public string payload;
            public string checksum;
        }

        private sealed class Record
        {
            public string path;
            public long revision;
            public int storageFormat;
            public SaveData data;
        }

        public static bool HasSave => TryLoad(out _);
        public static bool HasAnySaveFile => HasAnySaveAt(SavePath);
        public static bool TryLoad(out SaveData data) => TryLoadAt(SavePath, out data);
        public static SaveData Load() => TryLoad(out var data) ? data : new SaveData();
        public static bool Save(SaveData data, bool allowReplacingUnreadable = false) =>
            SaveAt(SavePath, data, allowReplacingUnreadable);

        private static bool UsesAuthenticatedEncryption
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return true;
#elif UNITY_EDITOR
                return testPayloadEncryptor != null;
#else
                return false;
#endif
            }
        }

        private static string AssociatedData(long revision) =>
            "com.aetherfallstudios.projectaetherfall|save|format=3|revision=" +
            revision.ToString(System.Globalization.CultureInfo.InvariantCulture);

        private static string ProtectPayload(string payload, long revision)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var crypto = new AndroidJavaClass("com.aetherfall.security.AetherfallSaveCrypto"))
                return crypto.CallStatic<string>("encrypt", payload, AssociatedData(revision));
#elif UNITY_EDITOR
            return testPayloadEncryptor != null
                ? testPayloadEncryptor(payload, AssociatedData(revision))
                : payload;
#else
            return payload;
#endif
        }

        private static string UnprotectPayload(string payload, long revision)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using (var crypto = new AndroidJavaClass("com.aetherfall.security.AetherfallSaveCrypto"))
                return crypto.CallStatic<string>("decrypt", payload, AssociatedData(revision));
#elif UNITY_EDITOR
            if (testPayloadDecryptor != null)
                return testPayloadDecryptor(payload, AssociatedData(revision));
#endif
            throw new CryptographicException("Für diesen verschlüsselten Spielstand ist kein Schlüssel verfügbar.");
        }

        public static bool HasAnySaveAt(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            lock (SaveGate)
            {
                try
                {
                    string fullPath = Path.GetFullPath(path);
                    return File.Exists(fullPath) || Directory.Exists(fullPath) ||
                        File.Exists(fullPath + ".bak") || Directory.Exists(fullPath + ".bak") ||
                        File.Exists(fullPath + ".tmp") || Directory.Exists(fullPath + ".tmp");
                }
                catch (Exception exception) when (!(exception is OutOfMemoryException))
                {
                    LogStorageFailure("geprüft", exception);
                    return true;
                }
            }
        }

        // Explicit path also allows an isolated Editor regression without modifying
        // the player's real save folder.
        public static bool TryLoadAt(string path, out SaveData data)
        {
            data = null;
            if (string.IsNullOrWhiteSpace(path)) return false;
            lock (SaveGate)
            {
                try
                {
                    var record = Latest(Path.GetFullPath(path));
                    data = record?.data;
                    return record != null;
                }
                catch (Exception exception) when (!(exception is OutOfMemoryException))
                {
                    LogStorageFailure("geladen", exception);
                    return false;
                }
            }
        }

        public static bool SaveAt(string path, SaveData data, bool allowReplacingUnreadable = false)
        {
            if (data == null || string.IsNullOrWhiteSpace(path)) return false;
            lock (SaveGate)
            {
                try
                {
                    InventoryRules.Normalize(data);
                    string fullPath = Path.GetFullPath(path);
                    string directory = Path.GetDirectoryName(fullPath);
                    if (string.IsNullOrEmpty(directory)) return false;
                    Directory.CreateDirectory(directory);
                    var latest = Latest(fullPath);
                    var newest = LatestObserved(fullPath);
                    if (newest != null && newest.data == null &&
                        (latest == null || newest.revision > latest.revision) && !allowReplacingUnreadable)
                        throw new IOException("Neuester unlesbarer Spielstand bleibt bis zur ausdrücklichen Bestätigung erhalten.");
                    if (latest == null && HasAnySaveAt(fullPath) && !allowReplacingUnreadable)
                        throw new IOException("Ungültiger Spielstand bleibt bis zur ausdrücklichen Bestätigung erhalten.");
                    // Never truncate the currently newest valid copy. Older .tmp saves
                    // remain readable but are not reused as a write target.
                    string target = latest?.path == fullPath ? fullPath + ".bak" : fullPath;
                    var targetRecord = Read(target);
                    bool legacyTempRecovery = latest != null && latest.path == fullPath + ".tmp" &&
                        latest.storageFormat == 0;
                    if (!allowReplacingUnreadable && targetRecord != null && targetRecord.data == null &&
                        (latest == null || (targetRecord.revision >= latest.revision && !legacyTempRecovery) ||
                         (target == fullPath && targetRecord.revision == 0 && !legacyTempRecovery)))
                        throw new IOException("Unlesbarer neuer oder nicht einordenbarer Spielstand bleibt bis zur ausdrücklichen Bestätigung erhalten.");
                    long revision = checked(Math.Max(latest?.revision ?? 0L, newest?.revision ?? 0L) + 1L);
                    string payload = JsonUtility.ToJson(data);
                    SaveData validated = ParsePayload(payload);
                    if (validated == null) throw new ArgumentException("Ungültige Spielstanddaten.");
                    payload = JsonUtility.ToJson(validated);
                    bool encrypted = UsesAuthenticatedEncryption;
                    if (encrypted)
                    {
                        payload = ProtectPayload(payload, revision);
                        if (string.IsNullOrEmpty(payload))
                            throw new CryptographicException("Verschlüsselter Spielstand ist leer.");
                    }
                    var envelope = new SaveEnvelope
                    {
                        storageFormat = encrypted ? EncryptedStorageFormat : PlaintextStorageFormat,
                        revision = revision,
                        payload = payload,
                        checksum = Checksum(revision, payload)
                    };
                    byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(envelope));
                    if (bytes.LongLength > MaxFileBytes)
                        throw new IOException("Spielstand überschreitet das Speicherlimit.");
                    // A crash mid-write can damage the older slot only; the most recent
                    // valid slot is kept intact. No File.Replace dependency on Android.
                    using (var stream = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        stream.Write(bytes, 0, bytes.Length);
                        stream.Flush(true);
                    }
                    var verified = Read(target);
                    if (verified == null || verified.revision != revision)
                        throw new IOException("Spielstand konnte nicht verifiziert werden.");
                    if (encrypted && !RemovePlaintextSaveCopies(fullPath, target))
                        throw new IOException("Eine gültige Klartext-Recovery-Kopie konnte nicht entfernt werden.");
                    return true;
                }
                catch (Exception exception) when (!(exception is OutOfMemoryException))
                {
                    LogStorageFailure("gespeichert", exception);
                    return false;
                }
            }
        }

        public static bool DeleteLocalSave()
        {
            lock (SaveGate)
            {
                if (!DeleteAt(SavePath)) return false;
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using (var crypto = new AndroidJavaClass("com.aetherfall.security.AetherfallSaveCrypto"))
                    {
                        if (!crypto.CallStatic<bool>("deleteKey"))
                            Debug.LogWarning("Android-Keystore-Spielstandschlüssel blieb erhalten.");
                    }
                }
                catch (Exception exception) when (!(exception is OutOfMemoryException))
                {
                    Debug.LogWarning("Android-Keystore-Spielstandschlüssel konnte nicht entfernt werden (" +
                        exception.GetType().Name + ").");
                }
#endif
                return true;
            }
        }

        public static bool DeleteAt(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            lock (SaveGate)
            {
                try
                {
                    string fullPath = Path.GetFullPath(path);
                    // Remove recoverable copies first so a failure leaves the primary save intact.
                    File.Delete(fullPath + ".bak");
                    File.Delete(fullPath + ".tmp");
                    File.Delete(fullPath);
                    return !File.Exists(fullPath) && !Directory.Exists(fullPath) &&
                        !File.Exists(fullPath + ".bak") && !Directory.Exists(fullPath + ".bak") &&
                        !File.Exists(fullPath + ".tmp") && !Directory.Exists(fullPath + ".tmp");
                }
                catch (Exception exception) when (!(exception is OutOfMemoryException))
                {
                    LogStorageFailure("gelöscht", exception);
                    return false;
                }
            }
        }

        private static void LogStorageFailure(string action, Exception exception)
        {
            Debug.LogWarning("Spielstand konnte nicht " + action + " werden (" + exception.GetType().Name + ").");
        }

        private static Record Latest(string path)
        {
            return Latest(path, includeUnreadable: false);
        }

        private static Record LatestObserved(string path)
        {
            return Latest(path, includeUnreadable: true);
        }

        private static Record Latest(string path, bool includeUnreadable)
        {
            Record best = null;
            // Keep the historical primary/tmp/backup precedence for revision-zero files.
            foreach (string candidate in new[] { path, path + ".tmp", path + ".bak" })
            {
                var record = Read(candidate);
                if (!includeUnreadable && record?.data == null) continue;
                if (record != null && (best == null || record.revision > best.revision))
                    best = record;
            }
            return best;
        }

        private static bool RemovePlaintextSaveCopies(string path, string protectedPath)
        {
            foreach (string candidate in new[] { path, path + ".tmp", path + ".bak" })
            {
                if (candidate == protectedPath) continue;
                Record record = Read(candidate);
                if (record == null || record.storageFormat == EncryptedStorageFormat) continue;
                File.Delete(candidate);
                if (File.Exists(candidate) || Directory.Exists(candidate)) return false;
            }
            return true;
        }

        private static string Checksum(long revision, string payload)
        {
            using var sha = SHA256.Create();
            return System.Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(
                revision.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" + payload)));
        }

        private static Record Read(string path)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (stream.Length <= 0 || stream.Length > MaxFileBytes)
                    return UnreadableRecord(path, 0, 0);
                byte[] bytes = new byte[checked((int)stream.Length)];
                int offset = 0;
                while (offset < bytes.Length)
                {
                    int count = stream.Read(bytes, offset, bytes.Length - offset);
                    if (count == 0) return UnreadableRecord(path, 0, 0);
                    offset += count;
                }
                string json = new UTF8Encoding(false, true).GetString(bytes);
                if (json.Length > 0 && json[0] == '\uFEFF') json = json.Substring(1);
                if (!LooksLikeObject(json)) return UnreadableRecord(path, 0, 0);
                long revision = 0;
                int storageFormat = 0;
                string payload = json;
                if (json.Contains("\"storageFormat\""))
                {
                    var envelope = JsonUtility.FromJson<SaveEnvelope>(json);
                    if (envelope == null) return UnreadableRecord(path, 0, 0);
                    if ((envelope.storageFormat != PlaintextStorageFormat &&
                         envelope.storageFormat != EncryptedStorageFormat) || envelope.revision <= 0 ||
                        string.IsNullOrEmpty(envelope.payload)) return UnreadableRecord(path, 0, 0);
                    revision = envelope.revision;
                    storageFormat = envelope.storageFormat;
                    payload = envelope.payload;
                    if (envelope.checksum != Checksum(envelope.revision, envelope.payload))
                        return UnreadableRecord(path, revision, storageFormat);
                    if (envelope.storageFormat == EncryptedStorageFormat)
                    {
                        try
                        {
                            payload = UnprotectPayload(payload, revision);
                        }
                        catch (Exception exception) when (!(exception is OutOfMemoryException))
                        {
                            LogStorageFailure("entschlüsselt", exception);
                            return new Record { path = path, revision = revision,
                                storageFormat = storageFormat, data = null };
                        }
                    }
                }
                var data = ParsePayload(payload);
                if (data == null) return UnreadableRecord(path, revision, storageFormat);
                return new Record
                {
                    path = path,
                    revision = revision,
                    storageFormat = storageFormat,
                    data = data
                };
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
            catch (Exception exception) when (!(exception is OutOfMemoryException))
            {
                LogStorageFailure("geladen", exception);
                return UnreadableRecord(path, 0, 0);
            }
        }

        private static Record UnreadableRecord(string path, long revision, int storageFormat)
        {
            return new Record { path = path, revision = revision,
                storageFormat = storageFormat, data = null };
        }

        private static bool LooksLikeObject(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return false;
            string trimmed = json.Trim();
            return trimmed.StartsWith("{") && trimmed.EndsWith("}");
        }

        private static SaveData ParsePayload(string json)
        {
            if (!LooksLikeObject(json) || Encoding.UTF8.GetByteCount(json) > MaxFileBytes) return null;
            // Legacy saves lack the outer envelope. Do not treat arbitrary JSON as a campaign.
            if (!json.Contains("\"playerPosition\"") || !json.Contains("\"playerHealth\"") ||
                !json.Contains("\"missionProgress\"")) return null;
            var data = JsonUtility.FromJson<SaveData>(json);
            if (data == null || data.saveFormatVersion != 1 || data.selectedWeapon < 0 || data.selectedWeapon >= 5 ||
                !Within(data.mapTrail, 100000) || !Within(data.mapKnownExits, 128) ||
                !Within(data.exploredMapCells, 16384) || !Within(data.missionProgress, 256) ||
                !Within(data.worldLifeEvents, 256) || !Within(data.worldLifeCorePurchases, 128) ||
                !Within(data.defenses, 256) || !Within(data.inspectedFreight, 1024) ||
                !Within(data.fieldworkProgress, 256) || !Within(data.settlementVisits, 256) ||
                !Within(data.fieldArchiveIds, 512) || !Within(data.environmentStoryIds, 512) ||
                !Within(data.storyDecisions, 512) || !Within(data.investigationProgress, 512) ||
                !Within(data.collectedLogIds, 512) || !Within(data.openedVaultIds, 32) ||
                !Within(data.activeRelayIds, 64) ||
                !Within(data.inventory, 256) || !Within(data.weaponAmmoById, 32) ||
                !Within(data.equipment, 16) || !Within(data.unlockedItemIds, 256) ||
                !Within(data.claimedRewardIds, 4096) ||
                data.weaponAmmo != null && data.weaponAmmo.Length != 0 && data.weaponAmmo.Length != 5 ||
                data.weaponReserve != null && data.weaponReserve.Length != 0 && data.weaponReserve.Length != 5 ||
                data.supplyTokens < 0 || data.supplyTokens > 20 || data.deathsCount < 0 || data.deathsCount > 1000000000 ||
                !Finite(data.playTimeSeconds) || data.playTimeSeconds < 0f || data.playTimeSeconds > 1000000000f ||
                data.upgradeCores < 0 || data.upgradeCores > 9999 || data.plasmaUpgrades < 0 || data.plasmaUpgrades > 38 ||
                data.suitUpgrades < 0 || data.suitUpgrades > 38 || data.gloveUpgrades < 0 || data.gloveUpgrades > 38 ||
                data.weaponUpgradeLevel < 0 || data.weaponUpgradeLevel > 4 ||
                !Finite(data.playerHealth) || data.playerHealth <= 0f ||
                data.playerHealth > 100f + 25f * data.suitUpgrades) return null;
            if (data.weaponUpgradeLevel == 0) data.weaponUpgradeLevel = 1;

            data.mapKnownExits ??= new List<Vector3>();
            if (data.mapKnownExits.Exists(v=>!ValidMapPoint(v))) return null;
            data.mapKnownExits=new List<Vector3>(new HashSet<Vector3>(data.mapKnownExits));
            data.exploredMapCells ??= new List<Vector3>();
            if(data.exploredMapCells.Exists(v=>!ValidMapPoint(v))) return null;
            data.mapTrail ??= new List<Vector3>();
            if(data.mapTrail.Count>4096){data.mapTrail.RemoveRange(0,data.mapTrail.Count-4096);data.mapEntrance=-1;}
            if(data.mapTrail.Exists(v=>!ValidMapPoint(v))) return null;
            if(data.mapEntrance < -1 || data.mapEntrance >= data.mapTrail.Count) return null;
            data.missionProgress ??= new List<MissionProgress>();
            if (data.missionProgress.Exists(e => e == null || !ValidId(e.id) || e.completedSteps < 0 || e.completedSteps > 1000))
                return null;
            var missionRecords = new Dictionary<string, MissionProgress>();
            foreach (var entry in data.missionProgress)
                if (!missionRecords.TryGetValue(entry.id, out var old) || old.completedSteps < entry.completedSteps)
                    missionRecords[entry.id] = entry;
            data.missionProgress = new List<MissionProgress>(missionRecords.Values);
            data.worldLifeEvents ??= new List<WorldLifeEventProgress>();
            if (data.worldLifeEvents.Exists(e=>e==null||!ValidId(e.id)||e.stage<0||e.stage>2)) return null;
            var lifeRecords=new Dictionary<string,WorldLifeEventProgress>();
            foreach(var e in data.worldLifeEvents)
                if(!lifeRecords.TryGetValue(e.id,out var old)||old.stage<e.stage)lifeRecords[e.id]=e;
            data.worldLifeEvents=new List<WorldLifeEventProgress>(lifeRecords.Values);
            data.worldLifeCorePurchases ??= new List<string>();
            if (!ValidIds(data.worldLifeCorePurchases, 128)) return null;
            data.worldLifeCorePurchases=new List<string>(new HashSet<string>(data.worldLifeCorePurchases));
            data.defenses ??= new List<DefenseProgress>();
            if (data.defenses.Exists(d => d == null || !ValidId(d.id) || d.cleared < 0 || d.cleared > 3 ||
                !Finite(d.seconds) || d.seconds < 0f || d.seconds > 8f)) return null;
            var defenseRecords=new Dictionary<string,DefenseProgress>();
            foreach(var entry in data.defenses)
            {
                if(!defenseRecords.TryGetValue(entry.id,out var old)||old.cleared<entry.cleared)
                    defenseRecords[entry.id]=entry;
                else if(old.cleared==entry.cleared&&entry.seconds>0f&&(old.seconds<=0f||entry.seconds<old.seconds))
                    old.seconds=entry.seconds;
            }
            data.defenses=new List<DefenseProgress>(defenseRecords.Values);
            data.inspectedFreight ??= new List<string>();
            if (!ValidIds(data.inspectedFreight, 1024)) return null;
            data.inspectedFreight = new List<string>(new HashSet<string>(data.inspectedFreight));
            data.fieldworkProgress ??= new List<FieldworkProgress>();
            if (data.fieldworkProgress.Exists(entry=>entry==null||!ValidId(entry.id)||entry.stage<0||entry.stage>4))
                return null;
            var fieldRecords=new Dictionary<string,FieldworkProgress>();
            foreach(var entry in data.fieldworkProgress)
                if(!fieldRecords.TryGetValue(entry.id,out var old)||old.stage<entry.stage)fieldRecords[entry.id]=entry;
            data.fieldworkProgress=new List<FieldworkProgress>(fieldRecords.Values);
            data.settlementVisits ??= new List<string>();
            if (!ValidIds(data.settlementVisits, 256)) return null;
            data.settlementVisits=new List<string>(new HashSet<string>(data.settlementVisits));
            data.fieldArchiveIds ??= new List<string>();
            data.environmentStoryIds ??= new List<string>();
            if (!ValidIds(data.environmentStoryIds, 512) || !ValidIds(data.fieldArchiveIds, 512)) return null;
            data.fieldArchiveIds=new List<string>(new HashSet<string>(data.fieldArchiveIds));
            data.environmentStoryIds=new List<string>(new HashSet<string>(data.environmentStoryIds));
            data.worldLifeCorePurchases=new List<string>(new HashSet<string>(data.worldLifeCorePurchases));
            data.storyDecisions ??= new List<StoryDecision>();
            data.investigationProgress ??= new List<InvestigationProgress>();
            if (data.investigationProgress.Exists(entry => entry == null || !ValidId(entry.id) || entry.mask < 0 || entry.mask > 7))
                return null;
            var investigationRecords=new Dictionary<string,InvestigationProgress>();
            foreach(var entry in data.investigationProgress)
            {
                if(!investigationRecords.TryGetValue(entry.id,out var old))investigationRecords[entry.id]=entry;
                else old.mask|=entry.mask;
            }
            data.investigationProgress=new List<InvestigationProgress>(investigationRecords.Values);
            if (data.storyDecisions.Exists(decision => decision == null || !ValidText(decision.id, 128) ||
                !ValidText(decision.value, 1024))) return null;
            var decisionRecords=new Dictionary<string,StoryDecision>();
            foreach(var decision in data.storyDecisions)
            {
                if(decisionRecords.TryGetValue(decision.id,out var old))
                {
                    if(old.value!=decision.value)return null;
                }
                else decisionRecords[decision.id]=decision;
            }
            data.storyDecisions=new List<StoryDecision>(decisionRecords.Values);
            data.trackedMissionId ??= "";
            data.trackedSettlementId ??= "";
            if (!ValidId(data.trackedMissionId, allowEmpty: true) || !ValidId(data.trackedSettlementId, allowEmpty: true))
                return null;
            Vector3 p=data.playerPosition;
            if(!Finite(p.x)||!Finite(p.y)||!Finite(p.z)||
               p.x< -1150f||p.x>1250f||p.z< -850f||p.z>950f||p.y<.5f||p.y>90f)
                return null;
            data.collectedLogIds ??= new List<int>();
            data.openedVaultIds ??= new List<int>();
            data.activeRelayIds ??= new List<int>();
            if (data.collectedLogIds.Exists(id=>id<0||id>=StoryData.LoreEntries.Length) ||
                data.openedVaultIds.Exists(id=>id<0||id>=3) || data.activeRelayIds.Exists(id=>id<0||id>=6))
                return null;
            data.collectedLogIds=new List<int>(new HashSet<int>(data.collectedLogIds));
            data.openedVaultIds=new List<int>(new HashSet<int>(data.openedVaultIds));
            data.activeRelayIds=new List<int>(new HashSet<int>(data.activeRelayIds));
            data.loreCollected=data.collectedLogIds.Count;
            data.vaultsOpened=data.openedVaultIds.Count;
            if (data.weaponAmmo != null)
                for (int i = 0; i < data.weaponAmmo.Length; i++)
                    data.weaponAmmo[i] = AmmoSupply.ClampLoaded(i, data.weaponAmmo[i]);
            if (data.weaponReserve != null)
                for (int i = 0; i < data.weaponReserve.Length; i++)
                    data.weaponReserve[i] = AmmoSupply.ClampReserve(i, data.weaponReserve[i]);
            InventoryRules.Normalize(data);
            if (!Finite(data.playerHealth) || data.playerHealth > 100f + 25f * data.suitUpgrades) return null;
            return data;
        }

        private static bool Within<T>(List<T> values, int maximum) => values == null || values.Count <= maximum;

        private static bool ValidIds(List<string> values, int maximum) =>
            values.Count <= maximum && values.TrueForAll(value => ValidId(value));

        private static bool ValidId(string value, bool allowEmpty = false) =>
            (allowEmpty && string.IsNullOrEmpty(value)) || ValidText(value, 256);

        private static bool ValidText(string value, int maximum)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > maximum) return false;
            foreach (char character in value)
                if (char.IsControl(character)) return false;
            return true;
        }

        private static bool ValidMapPoint(Vector3 value) =>
            Finite(value.x) && Finite(value.y) && Finite(value.z) &&
            Mathf.Abs(value.x) <= 2000f && Mathf.Abs(value.z) <= 2000f && Mathf.Abs(value.y) <= 500f;

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
