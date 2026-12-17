using System;
using System.IO;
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
                string path = Path.Combine(root, "save.json");
                Require(!SaveSystem.TryLoadAt(path, out _), "Leerer Ordner");
                var first = new SaveData { upgradeCores = 3, playerHealth = 75f };
                first.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 2 });
                first.storyDecisions.Add(new StoryDecision { id = "choice", value = "yes" });
                first.investigationProgress.Add(new InvestigationProgress { id = "evidence", mask = 3 });
                first.fieldworkProgress.Add(new FieldworkProgress { id = "stage", stage = 2 });
                first.fieldArchiveIds.Add("archive");
                first.defenses.Add(new DefenseProgress { id = "H02/1", cleared = 1, seconds = 4.5f });
                first.defenses.Add(new DefenseProgress { id = "bad", cleared = 5, seconds = 12f });
                first.inspectedFreight.Add("N03/1");
                first.weaponAmmo = new[] { 10, 4, 3, 2, 1 };
                first.weaponReserve = new[] { 999, 20, 15, 5, 0 };
                first.selectedWeapon = 3;
                Require(SaveSystem.SaveAt(path, first), "Erster Speicherstand");
                var loaded = Load(path);
                Require(loaded.defenses.Count == 1 && loaded.defenses[0].id == "H02/1" &&
                    loaded.defenses[0].cleared == 1 && loaded.defenses[0].seconds == 4.5f,
                    "Wellen und Übertragung wiederhergestellt, ungültige Daten verworfen");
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
                Require(SaveSystem.SaveAt(path, new SaveData()) && Load(path).missionProgress.Count == 0,
                    "Neue Kampagne gewinnt gegen älteren Fortschritt");

                string legacy = Path.Combine(root, "legacy.json");
                File.WriteAllText(legacy, "{\"irrelevant\":true}");
                File.WriteAllText(legacy + ".tmp", JsonUtility.ToJson(first));
                Require(Load(legacy).upgradeCores == 8, "Legacy-Recovery aus .tmp");
                first.upgradeCores = 11;
                Require(SaveSystem.SaveAt(legacy, first) && Load(legacy).upgradeCores == 11,
                    "Migration aus Legacy-Datei");
                Require(File.Exists(legacy + ".tmp"), "Recovery-Kopie bleibt bei Migration erhalten");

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
