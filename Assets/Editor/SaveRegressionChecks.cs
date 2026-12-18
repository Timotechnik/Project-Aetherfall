using System;
using System.IO;
using System.Threading;
using Aetherfall.Campaign;
using Aetherfall.Core;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    // Runs against the real JsonUtility and filesystem implementation, not a mock.
    public static class SaveRegressionChecks
    {
        [MenuItem("Aetherfall/4. Spielstand-Wiederherstellung prüfen")]
        public static void Run()
        {
            string root = Path.Combine(Path.GetTempPath(), "aetherfall-save-check-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                Require(CampaignSaveValidator.IsValid(new SaveData()), "Frischer Save passt zu den echten Spielkatalogen");
                var validProgress = new SaveData { trackedMissionId = "H01" };
                validProgress.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 0 });
                Require(CampaignSaveValidator.IsValid(validProgress), "Bekannte Missions-ID bleibt gültig");
                var invalidMission = new SaveData();
                invalidMission.missionProgress.Add(new MissionProgress { id = "H99", completedSteps = 1 });
                Require(!CampaignSaveValidator.IsValid(invalidMission), "Unbekannte Missions-ID bleibt unangetastet");
                var impossibleUnlock = new SaveData();
                impossibleUnlock.missionProgress.Add(new MissionProgress { id = "N01", completedSteps = 1 });
                Require(!CampaignSaveValidator.IsValid(impossibleUnlock), "Fortschritt ohne erfüllte Voraussetzung quarantänisiert");
                var invalidDecision = new SaveData();
                invalidDecision.storyDecisions.Add(new StoryDecision { id = "unbekannt", value = "unbekannt" });
                Require(!CampaignSaveValidator.IsValid(invalidDecision), "Unbekannte Story-Entscheidung quarantänisiert");

                string path = Path.Combine(root, "save.json");
                Require(!SaveSystem.TryLoadAt(path, out _), "Leerer Ordner");
                Require(!SaveSystem.HasAnySaveAt(path), "Leerer Speicherpfad ohne Recovery-Dateien");
                string directorySlotPath = Path.Combine(root, "directory-slot.json");
                Directory.CreateDirectory(directorySlotPath + ".bak");
                Require(SaveSystem.HasAnySaveAt(directorySlotPath) &&
                    !SaveSystem.SaveAt(directorySlotPath, new SaveData()) &&
                    Directory.Exists(directorySlotPath + ".bak") && !File.Exists(directorySlotPath),
                    "Verzeichnis an Slotpfad gilt als beschädigte, geschützte Recovery-Datei");
                Directory.Delete(directorySlotPath + ".bak");
                string invalidWeaponPath = Path.Combine(root, "invalid-weapon.json");
                File.WriteAllText(invalidWeaponPath, JsonUtility.ToJson(new SaveData
                {
                    selectedWeapon = 5,
                    weaponAmmo = new[] { 1, 1, 1, 1, 1 },
                    weaponReserve = new[] { 0, 0, 0, 0, 0 }
                }));
                Require(!SaveSystem.TryLoadAt(invalidWeaponPath, out _), "Ungültiger Waffenindex abgewiesen");
                string invalidAmmoPath = Path.Combine(root, "invalid-ammo.json");
                File.WriteAllText(invalidAmmoPath, JsonUtility.ToJson(new SaveData
                {
                    selectedWeapon = 0,
                    weaponAmmo = new[] { 1, 1, 1, 1 },
                    weaponReserve = new[] { 0, 0, 0, 0, 0 }
                }));
                Require(!SaveSystem.TryLoadAt(invalidAmmoPath, out _), "Falsche Munitionsarray-Länge abgewiesen");
                string invalidDefensePath = Path.Combine(root, "invalid-defense.json");
                File.WriteAllText(invalidDefensePath, JsonUtility.ToJson(new SaveData
                {
                    defenses = { new DefenseProgress { id = "H01/0", cleared = 1, seconds = 9f } }
                }));
                Require(!SaveSystem.TryLoadAt(invalidDefensePath, out _), "Ungültige Verteidigungsdaten abgewiesen");
                Require(SaveSystem.HasAnySaveAt(invalidDefensePath), "Abgewiesener Save wird für die Bestätigung erhalten");
                string unreadablePath = Path.Combine(root, "unreadable.json");
                const string unreadableBytes = "{\"broken\":";
                File.WriteAllText(unreadablePath, unreadableBytes);
                Require(!SaveSystem.SaveAt(unreadablePath, new SaveData()) &&
                    File.ReadAllText(unreadablePath) == unreadableBytes,
                    "Ungültiger Spielstand bleibt ohne Zustimmung unverändert");
                Require(SaveSystem.SaveAt(unreadablePath, new SaveData(), allowReplacingUnreadable: true),
                    "Bestätigtes Ersetzen eines ungültigen Spielstands");

                var first = new SaveData { upgradeCores = 3, playerHealth = 75f };
                first.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 2 });
                first.storyDecisions.Add(new StoryDecision { id = "choice", value = "yes" });
                first.investigationProgress.Add(new InvestigationProgress { id = "evidence", mask = 3 });
                first.fieldworkProgress.Add(new FieldworkProgress { id = "stage", stage = 2 });
                first.fieldArchiveIds.Add("archive");
                first.defenses.Add(new DefenseProgress { id = "H02/1", cleared = 1, seconds = 4.5f });
                first.inspectedFreight.Add("N03/1");
                first.weaponAmmo = new[] { 10, 4, 3, 2, 1 };
                first.weaponReserve = new[] { 0, 20, 15, 5, 0 };
                first.selectedWeapon = 3;
                Require(SaveSystem.SaveAt(path, first), "Erster Speicherstand");
                var loaded = Load(path);
                Require(loaded.defenses.Count == 1 && loaded.defenses[0].id == "H02/1" &&
                    loaded.defenses[0].cleared == 1 && loaded.defenses[0].seconds == 4.5f,
                    "Gültige Wellen- und Übertragungsdaten wiederhergestellt");
                Require(loaded.missionProgress[0].completedSteps == 2 &&
                    loaded.storyDecisions[0].value == "yes" && loaded.investigationProgress[0].mask == 3 &&
                    loaded.fieldworkProgress[0].stage == 2 && loaded.fieldArchiveIds[0] == "archive" &&
                    loaded.weaponAmmo[2] == 3 && loaded.weaponReserve[4] == 0 &&
                    loaded.inspectedFreight.Count == 1 && loaded.inspectedFreight[0] == "N03/1" && loaded.selectedWeapon == 3 && loaded.playerHealth == 75f, "Vollständiger Rundlauf");

                first.upgradeCores = 8;
                Require(SaveSystem.SaveAt(path, first) && Load(path).upgradeCores == 8,
                    "Neuester Stand trotz älterer Hauptdatei");
                File.WriteAllText(path + ".bak", "{\"storageFormat\":2,");
                Require(Load(path).upgradeCores == 3, "Abgebrochener Schreibvorgang");
                Require(SaveSystem.SaveAt(path, first) && Load(path).upgradeCores == 8,
                    "Erneut speichern nach beschädigtem Slot");
                string forgedRevision = File.ReadAllText(path + ".bak");
                const string revisionKey = "\"revision\":";
                int revisionIndex = forgedRevision.IndexOf(revisionKey, StringComparison.Ordinal) + revisionKey.Length;
                Require(revisionIndex >= revisionKey.Length && revisionIndex < forgedRevision.Length,
                    "Revisionsfeld vorhanden");
                int revisionEnd = revisionIndex;
                while (revisionEnd < forgedRevision.Length && char.IsDigit(forgedRevision[revisionEnd])) revisionEnd++;
                forgedRevision = forgedRevision.Substring(0, revisionIndex) + "999999" + forgedRevision.Substring(revisionEnd);
                File.WriteAllText(path + ".bak", forgedRevision);
                Require(Load(path).upgradeCores == 3, "Gefälschte Revision ohne passende Prüfsumme abgewiesen");
                Require(SaveSystem.SaveAt(path, first) && Load(path).upgradeCores == 8,
                    "Speichern nach ungültiger Revision stellt neueste Kopie wieder her");
                // Alter the checksum while retaining syntactically valid JSON.
                string changed = File.ReadAllText(path + ".bak");
                const string key = "\"checksum\":\"";
                int index = changed.IndexOf(key, StringComparison.Ordinal) + key.Length;
                Require(index >= key.Length && index < changed.Length, "Prüfsumme vorhanden");
                changed = changed.Substring(0, index) + (changed[index] == 'A' ? "B" : "A") +
                    changed.Substring(index + 1);
                File.WriteAllText(path + ".bak", changed);
                Require(Load(path).upgradeCores == 3, "Veränderte Prüfsumme abgewiesen");

                File.Delete(path + ".bak");
                Directory.CreateDirectory(path + ".bak");
                Require(!SaveSystem.SaveAt(path, first), "Schreibfehler gemeldet");
                Require(Load(path).upgradeCores == 3, "Letzter gültiger Slot nach Schreibfehler erhalten");
                Directory.Delete(path + ".bak");
                var emptyCampaign = new SaveData();
                Require(SaveSystem.SaveAt(path, emptyCampaign), "Neue Kampagne wird gespeichert");
                Require(Load(path).missionProgress.Count == 0, "Neue Kampagne gewinnt gegen älteren Fortschritt");

                string legacy = Path.Combine(root, "legacy.json");
                File.WriteAllText(legacy, "{\"irrelevant\":true}");
                File.WriteAllText(legacy + ".tmp", JsonUtility.ToJson(first));
                Require(Load(legacy).upgradeCores == 8, "Legacy-Recovery aus .tmp");
                first.upgradeCores = 11;
                Require(SaveSystem.SaveAt(legacy, first) && Load(legacy).upgradeCores == 11,
                    "Migration aus Legacy-Datei");
                Require(File.Exists(legacy + ".tmp"), "Recovery-Kopie bleibt bei Migration erhalten");

                string concurrentPath = Path.Combine(root, "concurrent.json");
                int concurrentFailures = 0;
                var workers = new Thread[4];
                for (int worker = 0; worker < workers.Length; worker++)
                {
                    int workerId = worker;
                    workers[worker] = new Thread(() =>
                    {
                        for (int write = 0; write < 4; write++)
                            if (!SaveSystem.SaveAt(concurrentPath, new SaveData { upgradeCores = workerId + write }))
                                Interlocked.Increment(ref concurrentFailures);
                    });
                    workers[worker].Start();
                }
                foreach (Thread worker in workers) worker.Join();
                Require(concurrentFailures == 0 && SaveSystem.TryLoadAt(concurrentPath, out var concurrentSave) &&
                    concurrentSave.upgradeCores >= 0 && concurrentSave.upgradeCores <= 6,
                    "Gleichzeitige Schreiber erzeugen einen intakten gültigen Slot");

                string oversized = Path.Combine(root, "oversized.json");
                using (var stream = new FileStream(oversized, FileMode.Create, FileAccess.Write))
                    stream.SetLength(16L * 1024 * 1024 + 1);
                Require(!SaveSystem.TryLoadAt(oversized, out _), "Übergrößen-Save vor dem Lesen abgewiesen");

                string deletePath = Path.Combine(root, "delete.json");
                Require(SaveSystem.SaveAt(deletePath, first), "Datenlöschung vorbereiten");
                Require(SaveSystem.SaveAt(deletePath, first), "Backup-Slot für Datenlöschung vorbereiten");
                File.WriteAllText(deletePath + ".tmp", JsonUtility.ToJson(first));
                Require(SaveSystem.DeleteAt(deletePath), "Haupt-, Backup- und Legacy-Slot löschen");
                Require(!File.Exists(deletePath) && !File.Exists(deletePath + ".bak") &&
                    !File.Exists(deletePath + ".tmp") && !SaveSystem.TryLoadAt(deletePath, out _),
                    "Gelöschte Daten können nicht aus einem Slot wiederhergestellt werden");

                string blockedDeletePath = Path.Combine(root, "blocked-delete.json");
                Require(SaveSystem.SaveAt(blockedDeletePath, first), "Fehlerfall für Slotlöschung vorbereiten");
                Directory.CreateDirectory(blockedDeletePath + ".bak");
                Require(!SaveSystem.DeleteAt(blockedDeletePath) && File.Exists(blockedDeletePath),
                    "Fehler beim Löschen von Sicherung schützt den Hauptstand");
                Directory.Delete(blockedDeletePath + ".bak");

                string bothCorruptPath = Path.Combine(root, "both-corrupt.json");
                File.WriteAllText(bothCorruptPath, "{\"broken\":");
                File.WriteAllText(bothCorruptPath + ".bak", "{\"storageFormat\":2,");
                Require(!SaveSystem.TryLoadAt(bothCorruptPath, out _) && SaveSystem.HasAnySaveAt(bothCorruptPath),
                    "Zwei defekte Slots bleiben zur manuellen Wiederherstellung erhalten");
                Require(!SaveSystem.SaveAt(bothCorruptPath, new SaveData()) &&
                    File.ReadAllText(bothCorruptPath) == "{\"broken\":" &&
                    File.ReadAllText(bothCorruptPath + ".bak") == "{\"storageFormat\":2,",
                    "Beide defekten Slots werden nicht still überschrieben");
                Require(SaveSystem.SaveAt(bothCorruptPath, new SaveData(), allowReplacingUnreadable: true),
                    "Beide defekten Slots nach ausdrücklicher Bestätigung ersetzen");

                Debug.Log("Aetherfall SAVE REGRESSION PASS");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        private static SaveData Load(string path)
        {
            Require(SaveSystem.TryLoadAt(path, out var data), "Gültigen Spielstand laden");
            return data;
        }

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("Save regression: " + name);
            Debug.Log("PASS: " + name);
        }
    }
}
