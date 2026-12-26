using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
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
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "build",
                "save-check-" + Guid.NewGuid().ToString("N")));
            if (Directory.Exists(root) || File.Exists(root))
                throw new IOException("Eindeutiger Save-Regressionspfad ist bereits belegt.");
            Directory.CreateDirectory(root);
            try
            {
                SaveSystem.SetTestEncryptionForRegressionChecks(EncryptRegressionPayload, DecryptRegressionPayload);
                try
                {
                    string isolatedPath=Path.Combine(root,"runtime-slot","aetherfall_save.json");
                    SaveSystem.SetTestSavePathForRegressionChecks(isolatedPath);
                    var isolated=new SaveData{trackedMissionId="H01",deathsCount=2};
                    isolated.missionProgress.Add(new MissionProgress{id="H01",completedSteps=0});
                    Require(SaveSystem.Save(isolated),"Editor-runtime-Save schreibt in den isolierten Testslot");
                    Require(SaveSystem.TryLoad(out var isolatedReload)&&isolatedReload.trackedMissionId=="H01"&&
                        isolatedReload.deathsCount==2&&isolatedReload.missionProgress.Count==1&&
                        isolatedReload.missionProgress[0].id=="H01"&&isolatedReload.missionProgress[0].completedSteps==0,
                        "Editor-runtime-Save lädt Missionszustand aus dem isolierten Testslot zurück");
                }
                finally
                {
                    SaveSystem.SetTestSavePathForRegressionChecks(null);
                }
                Require(CampaignSaveValidator.IsValid(new SaveData()), "Frischer Save passt zu den echten Spielkatalogen");
                var validProgress = new SaveData { trackedMissionId = "H01" };
                validProgress.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 0 });
                Require(CampaignSaveValidator.IsValid(validProgress), "Bekannte Missions-ID bleibt gültig");
                var invalidMission = new SaveData();
                invalidMission.missionProgress.Add(new MissionProgress { id = "H99", completedSteps = 1 });
                Require(!CampaignSaveValidator.IsValid(invalidMission), "Unbekannte Missions-ID bleibt unangetastet");
                var nullMissionId = new SaveData();
                nullMissionId.missionProgress.Add(new MissionProgress { id = null });
                Require(!CampaignSaveValidator.IsValid(nullMissionId), "Null-Missions-ID wird abgewiesen");
                var mergedDuplicateMissionProgress = new SaveData();
                mergedDuplicateMissionProgress.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 0 });
                mergedDuplicateMissionProgress.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 5 });
                mergedDuplicateMissionProgress.missionProgress.Add(new MissionProgress { id = "H02", completedSteps = 1 });
                Require(CampaignSaveValidator.IsValid(mergedDuplicateMissionProgress),
                    "Doppelte Missionsstände folgen der Runtime-Max-Zusammenführung");
                var incompleteDuplicateMissionProgress = new SaveData();
                incompleteDuplicateMissionProgress.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 0 });
                incompleteDuplicateMissionProgress.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 1 });
                incompleteDuplicateMissionProgress.missionProgress.Add(new MissionProgress { id = "H02", completedSteps = 1 });
                Require(!CampaignSaveValidator.IsValid(incompleteDuplicateMissionProgress),
                    "Zusammengeführter Fortschritt ohne Vorgängerabschluss bleibt ungültig");
                var nullInvestigationId = new SaveData();
                nullInvestigationId.investigationProgress.Add(new InvestigationProgress { id = null, mask = 1 });
                Require(!CampaignSaveValidator.IsValid(nullInvestigationId), "Null-Ermittlungs-ID wird abgewiesen");
                var nullFieldworkId = new SaveData();
                nullFieldworkId.fieldworkProgress.Add(new FieldworkProgress { id = null, stage = 1 });
                Require(!CampaignSaveValidator.IsValid(nullFieldworkId), "Null-Feldarbeits-ID wird abgewiesen");
                var nullDefenseId = new SaveData();
                nullDefenseId.defenses.Add(new DefenseProgress { id = null, cleared = 1 });
                Require(!CampaignSaveValidator.IsValid(nullDefenseId), "Null-Verteidigungs-ID wird abgewiesen");
                var nullFreightId = new SaveData();
                nullFreightId.inspectedFreight.Add(null);
                Require(!CampaignSaveValidator.IsValid(nullFreightId), "Null-Fracht-ID wird abgewiesen");
                var nullDecisionId = new SaveData();
                nullDecisionId.storyDecisions.Add(new StoryDecision { id = null, value = "Antwort" });
                Require(!CampaignSaveValidator.IsValid(nullDecisionId), "Null-Entscheidungs-ID wird abgewiesen");
                var unlockedSettlementVisit = new SaveData();
                CompleteHarborMissions(unlockedSettlementVisit);
                unlockedSettlementVisit.settlementVisits.Add("hafen-waechter");
                Require(CampaignSaveValidator.IsValid(unlockedSettlementVisit), "Freigeschalteter Siedlungsbesuch bleibt gültig");
                var lockedSettlementVisit = new SaveData();
                lockedSettlementVisit.settlementVisits.Add("hafen-waechter");
                Require(!CampaignSaveValidator.IsValid(lockedSettlementVisit), "Siedlungsbesuch setzt Standortfreigabe voraus");
                var nullSettlementVisit = new SaveData();
                nullSettlementVisit.settlementVisits.Add(null);
                Require(!CampaignSaveValidator.IsValid(nullSettlementVisit), "Null-Siedlungsbesuch wird abgewiesen");
                var lockedOptionalSettlementVisit = new SaveData();
                CompleteHarborMissions(lockedOptionalSettlementVisit);
                lockedOptionalSettlementVisit.missionProgress.Add(new MissionProgress { id = "H06", completedSteps = 5 });
                lockedOptionalSettlementVisit.settlementVisits.Add("hafen-nacht");
                Require(!CampaignSaveValidator.IsValid(lockedOptionalSettlementVisit), "Siedlungsbesuch setzt eigene Missionsfreigabe voraus");
                var unlockedOptionalSettlementVisit = new SaveData();
                CompleteHarborMissions(unlockedOptionalSettlementVisit);
                unlockedOptionalSettlementVisit.missionProgress.Add(new MissionProgress { id = "H06", completedSteps = 5 });
                unlockedOptionalSettlementVisit.missionProgress.Add(new MissionProgress { id = "N11", completedSteps = 2 });
                unlockedOptionalSettlementVisit.settlementVisits.Add("hafen-nacht");
                Require(CampaignSaveValidator.IsValid(unlockedOptionalSettlementVisit), "Freigeschalteter optionaler Siedlungsbesuch bleibt gültig");
                var unlockedCorePurchase = new SaveData();
                CompleteHarborMissions(unlockedCorePurchase);
                unlockedCorePurchase.worldLifeCorePurchases.Add("P1-3");
                Require(CampaignSaveValidator.IsValid(unlockedCorePurchase), "Bewohner-Kernkauf nach Freigabe bleibt gültig");
                var lockedCorePurchase = new SaveData();
                lockedCorePurchase.worldLifeCorePurchases.Add("P1-3");
                Require(!CampaignSaveValidator.IsValid(lockedCorePurchase), "Bewohner-Kernkauf setzt Missionsfreigabe voraus");
                var prematureCorePurchase = new SaveData();
                prematureCorePurchase.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 5 });
                prematureCorePurchase.worldLifeCorePurchases.Add("P1-3");
                Require(!CampaignSaveValidator.IsValid(prematureCorePurchase), "Kernkauf vor Abschluss der Resident-Mission wird abgewiesen");
                var nullCorePurchase = new SaveData();
                nullCorePurchase.worldLifeCorePurchases.Add(null);
                Require(!CampaignSaveValidator.IsValid(nullCorePurchase), "Null-Kernkauf-ID wird abgewiesen");
                var impossibleUnlock = new SaveData();
                impossibleUnlock.missionProgress.Add(new MissionProgress { id = "N01", completedSteps = 1 });
                Require(!CampaignSaveValidator.IsValid(impossibleUnlock), "Fortschritt ohne erfüllte Voraussetzung quarantänisiert");
                var falseCampaignCompletion = new SaveData { campaignCompleted = true };
                falseCampaignCompletion.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 1 });
                Require(!CampaignSaveValidator.IsValid(falseCampaignCompletion), "Kampagnenabschluss ohne erledigte Hauptmissionen wird quarantänisiert");
                var completedCampaign = new SaveData { campaignCompleted = true };
                CompleteEveryCampaignMission(completedCampaign);
                Require(CampaignSaveValidator.IsValid(completedCampaign), "Vollständiger Kampagnenabschluss bleibt gültig");
                var completedMainCampaign = new SaveData { campaignCompleted = true };
                CompleteEveryCampaignMission(completedMainCampaign, false);
                Require(CampaignSaveValidator.IsValid(completedMainCampaign),
                    "Hauptkampagne kann ohne optionale Aufträge abgeschlossen sein");
                var validFieldwork = new SaveData();
                validFieldwork.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 1 });
                validFieldwork.fieldworkProgress.Add(new FieldworkProgress { id = "H01/2", stage = 4 });
                Require(CampaignSaveValidator.IsValid(validFieldwork), "Bestätigte Missionsvertiefung bleibt gültig");
                var negativeFieldwork = new SaveData();
                negativeFieldwork.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 1 });
                negativeFieldwork.fieldworkProgress.Add(new FieldworkProgress { id = "H01/2", stage = -1 });
                Require(!CampaignSaveValidator.IsValid(negativeFieldwork), "Negative Missionsvertiefung wird abgewiesen");
                var excessiveFieldwork = new SaveData();
                excessiveFieldwork.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 1 });
                excessiveFieldwork.fieldworkProgress.Add(new FieldworkProgress { id = "H01/2", stage = 5 });
                Require(!CampaignSaveValidator.IsValid(excessiveFieldwork), "Unerreichbare Missionsvertiefung wird abgewiesen");
                var strandedFieldwork = new SaveData();
                strandedFieldwork.fieldworkProgress.Add(new FieldworkProgress { id = "H01/2", stage = 1 });
                Require(!CampaignSaveValidator.IsValid(strandedFieldwork), "Erreichtes Vorgängerziel ist für Missionsvertiefung erforderlich");
                var firstObjectiveFieldwork = new SaveData();
                firstObjectiveFieldwork.fieldworkProgress.Add(new FieldworkProgress { id = "N11/1", stage = 4 });
                Require(CampaignSaveValidator.IsValid(firstObjectiveFieldwork), "Erstes Missionsziel bleibt ohne Vorfortschritt gültig");
                var validInvestigation = new SaveData();
                validInvestigation.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 5 });
                validInvestigation.missionProgress.Add(new MissionProgress { id = "H02", completedSteps = 1 });
                validInvestigation.investigationProgress.Add(new InvestigationProgress { id = "H02/2", mask = 7 });
                Require(CampaignSaveValidator.IsValid(validInvestigation), "Erreichter Ermittlungsfall bleibt gültig");
                var strandedInvestigation = new SaveData();
                strandedInvestigation.investigationProgress.Add(new InvestigationProgress { id = "H02/2", mask = 1 });
                Require(!CampaignSaveValidator.IsValid(strandedInvestigation), "Erreichtes Vorgängerziel ist für Beweisfragmente erforderlich");
                var excessiveInvestigation = new SaveData();
                excessiveInvestigation.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 5 });
                excessiveInvestigation.missionProgress.Add(new MissionProgress { id = "H02", completedSteps = 1 });
                excessiveInvestigation.investigationProgress.Add(new InvestigationProgress { id = "H02/2", mask = 8 });
                Require(!CampaignSaveValidator.IsValid(excessiveInvestigation), "Unmögliche Beweismaske wird abgewiesen");
                var validFreightInspection = new SaveData();
                validFreightInspection.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 1 });
                validFreightInspection.inspectedFreight.Add("H01/1");
                Require(CampaignSaveValidator.IsValid(validFreightInspection), "Erreichte Frachtzwischenprüfung bleibt gültig");
                var strandedFreightInspection = new SaveData();
                strandedFreightInspection.inspectedFreight.Add("H01/1");
                Require(!CampaignSaveValidator.IsValid(strandedFreightInspection), "Frachtzwischenprüfung setzt erreichbares Ziel voraus");
                var validDefense = new SaveData();
                validDefense.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 2 });
                validDefense.defenses.Add(new DefenseProgress { id = "H01/2", cleared = 2, seconds = 8f });
                Require(CampaignSaveValidator.IsValid(validDefense), "Erreichte Verteidigungswellen bleiben gültig");
                var excessiveDefense = new SaveData();
                excessiveDefense.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 2 });
                excessiveDefense.defenses.Add(new DefenseProgress { id = "H01/2", cleared = 3 });
                Require(!CampaignSaveValidator.IsValid(excessiveDefense), "Zusätzliche Verteidigungswelle wird abgewiesen");
                var strandedDefense = new SaveData();
                strandedDefense.defenses.Add(new DefenseProgress { id = "H01/2", cleared = 1 });
                Require(!CampaignSaveValidator.IsValid(strandedDefense), "Erreichtes Vorgängerziel ist für Teilstand erforderlich");
                var optionalDefense = new SaveData();
                optionalDefense.defenses.Add(new DefenseProgress { id = "N11/0", cleared = 2 });
                Require(!CampaignSaveValidator.IsValid(optionalDefense), "Optionale Mission überschreitet nicht eine Verteidigungswelle");
                var invalidDefenseTime = new SaveData();
                invalidDefenseTime.missionProgress.Add(new MissionProgress { id = "H01", completedSteps = 2 });
                invalidDefenseTime.defenses.Add(new DefenseProgress { id = "H01/2", seconds = float.NaN });
                Require(!CampaignSaveValidator.IsValid(invalidDefenseTime), "Nicht-endliche Verteidigungszeit wird abgewiesen");
                var validWorldLife = new SaveData();
                CompleteHarborMissions(validWorldLife);
                validWorldLife.worldLifeEvents.Add(new WorldLifeEventProgress { id = "J1-1", stage = 1 });
                Require(CampaignSaveValidator.IsValid(validWorldLife), "Freigeschaltete zivile Hilfe bleibt gültig");
                var completedWorldLife = new SaveData();
                CompleteHarborMissions(completedWorldLife);
                completedWorldLife.worldLifeEvents.Add(new WorldLifeEventProgress { id = "J1-1", stage = 2 });
                Require(CampaignSaveValidator.IsValid(completedWorldLife), "Abgeschlossene zivile Hilfe bleibt gültig");
                var lockedWorldLife = new SaveData();
                lockedWorldLife.worldLifeEvents.Add(new WorldLifeEventProgress { id = "J1-1", stage = 1 });
                Require(!CampaignSaveValidator.IsValid(lockedWorldLife), "Zivile Hilfe setzt Missions-Unlock voraus");
                var unstartedWorldLife = new SaveData();
                CompleteHarborMissions(unstartedWorldLife);
                unstartedWorldLife.worldLifeEvents.Add(new WorldLifeEventProgress { id = "J1-1", stage = 0 });
                Require(!CampaignSaveValidator.IsValid(unstartedWorldLife), "Nicht begonnene zivile Hilfe wird nicht gespeichert");
                var invalidWorldLifeStage = new SaveData();
                CompleteHarborMissions(invalidWorldLifeStage);
                invalidWorldLifeStage.worldLifeEvents.Add(new WorldLifeEventProgress { id = "J1-1", stage = 3 });
                Require(!CampaignSaveValidator.IsValid(invalidWorldLifeStage), "Unmögliche zivile Ereignisstufe wird abgewiesen");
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

                string protectedPath = Path.Combine(root, "protected.json");
                Require(SaveSystem.SaveAt(protectedPath, first), "Verschlüsselter Spielstand wird gespeichert");
                string protectedContents = File.ReadAllText(protectedPath);
                Require(protectedContents.Contains("\"storageFormat\":3") &&
                    !protectedContents.Contains("playerHealth") &&
                    !protectedContents.Contains("upgradeCores"),
                    "Verschlüsseltes Envelope enthält keine lesbaren Save-Felder");
                SaveSystem.SetTestEncryptionForRegressionChecks(null, null);
                Require(!SaveSystem.TryLoadAt(protectedPath, out _) && SaveSystem.HasAnySaveAt(protectedPath) &&
                    !SaveSystem.SaveAt(protectedPath, new SaveData()),
                    "Fehlender Entschlüsselungsschlüssel bewahrt den verschlüsselten Slot");
                SaveSystem.SetTestEncryptionForRegressionChecks(EncryptRegressionPayload, DecryptRegressionPayload);
                Require(Load(protectedPath).upgradeCores == first.upgradeCores,
                    "Verschlüsselter Spielstand wird nach Schlüsselverfügbarkeit wiederhergestellt");

                string missingKeyWithLegacyBackupPath = Path.Combine(root, "missing-key-legacy-backup.json");
                SaveSystem.SetTestEncryptionForRegressionChecks(null, null);
                var legacyFallback = new SaveData { upgradeCores = 4 };
                Require(SaveSystem.SaveAt(missingKeyWithLegacyBackupPath, legacyFallback),
                    "Legacy-Sicherung für den Schlüsselverlusttest wird erzeugt");
                string legacyFallbackContents = File.ReadAllText(missingKeyWithLegacyBackupPath);
                SaveSystem.SetTestEncryptionForRegressionChecks(EncryptRegressionPayload, DecryptRegressionPayload);
                Require(SaveSystem.SaveAt(missingKeyWithLegacyBackupPath, new SaveData { upgradeCores = 9 }) &&
                    SaveSystem.SaveAt(missingKeyWithLegacyBackupPath, new SaveData { upgradeCores = 11 }),
                    "Neuere verschlüsselte Revisionen werden über der Legacy-Sicherung gespeichert");
                string unreadableNewestContents = File.ReadAllText(missingKeyWithLegacyBackupPath);
                File.WriteAllText(missingKeyWithLegacyBackupPath + ".bak", legacyFallbackContents);
                SaveSystem.SetTestEncryptionForRegressionChecks(null, null);
                Require(SaveSystem.TryLoadAt(missingKeyWithLegacyBackupPath, out var recoveredLegacy) &&
                    recoveredLegacy.upgradeCores == legacyFallback.upgradeCores,
                    "Ältere Legacy-Sicherung bleibt bei verlorenem Schlüssel ladbar");
                Require(!SaveSystem.SaveAt(missingKeyWithLegacyBackupPath, new SaveData { upgradeCores = 12 }) &&
                    File.ReadAllText(missingKeyWithLegacyBackupPath) == unreadableNewestContents &&
                    File.ReadAllText(missingKeyWithLegacyBackupPath + ".bak") == legacyFallbackContents,
                    "Unlesbare neuere AEAD-Revision wird trotz gültiger Legacy-Sicherung nicht still überschrieben");
                string checksumCorruptContents = CorruptEnvelopeChecksum(unreadableNewestContents);
                File.WriteAllText(missingKeyWithLegacyBackupPath, checksumCorruptContents);
                Require(SaveSystem.TryLoadAt(missingKeyWithLegacyBackupPath, out recoveredLegacy) &&
                    recoveredLegacy.upgradeCores == legacyFallback.upgradeCores &&
                    !SaveSystem.SaveAt(missingKeyWithLegacyBackupPath, new SaveData { upgradeCores = 13 }) &&
                    File.ReadAllText(missingKeyWithLegacyBackupPath) == checksumCorruptContents &&
                    File.ReadAllText(missingKeyWithLegacyBackupPath + ".bak") == legacyFallbackContents,
                    "Beschädigte neuere AEAD-Prüfsumme bleibt trotz Legacy-Recovery erhalten");

                string malformedNewestPath = Path.Combine(root, "malformed-newest-with-backup.json");
                File.WriteAllText(malformedNewestPath, "{\"broken\":");
                File.WriteAllText(malformedNewestPath + ".bak", legacyFallbackContents);
                Require(SaveSystem.TryLoadAt(malformedNewestPath, out recoveredLegacy) &&
                    recoveredLegacy.upgradeCores == legacyFallback.upgradeCores &&
                    !SaveSystem.SaveAt(malformedNewestPath, new SaveData { upgradeCores = 14 }) &&
                    File.ReadAllText(malformedNewestPath) == "{\"broken\":" &&
                    File.ReadAllText(malformedNewestPath + ".bak") == legacyFallbackContents,
                    "Nicht einordenbarer Hauptslot bleibt neben gültiger Recovery bis zur Bestätigung erhalten");
                Require(SaveSystem.SaveAt(malformedNewestPath, new SaveData { upgradeCores = 14 },
                    allowReplacingUnreadable: true) && Load(malformedNewestPath).upgradeCores == 14,
                    "Nicht einordenbarer Hauptslot wird nach ausdrücklicher Bestätigung ersetzt");

                SaveSystem.SetTestEncryptionForRegressionChecks(EncryptRegressionPayload, DecryptRegressionPayload);
                Require(SaveSystem.SaveAt(missingKeyWithLegacyBackupPath,
                    new SaveData { upgradeCores = 12 }, allowReplacingUnreadable: true),
                    "Ausdrücklich bestätigter Ersatz eines unlesbaren neueren AEAD-Slots");

                string formatTwoPath = Path.Combine(root, "format-two.json");
                SaveSystem.SetTestEncryptionForRegressionChecks(null, null);
                Require(SaveSystem.SaveAt(formatTwoPath, first), "Vorhandenes Format 2 wird erzeugt");
                string formatTwoContents = File.ReadAllText(formatTwoPath);
                Require(formatTwoContents.Contains("\"storageFormat\":2") &&
                    formatTwoContents.Contains("playerHealth"), "Format 2 bleibt als Legacy-Klartext erhalten");
                SaveSystem.SetTestEncryptionForRegressionChecks(EncryptRegressionPayload, DecryptRegressionPayload);
                Require(Load(formatTwoPath).upgradeCores == first.upgradeCores,
                    "Format-2-Spielstand bleibt nach Update lesbar");
                InventoryRules.Add(first, InventoryRules.UpgradeCoreId, 1);
                Require(SaveSystem.SaveAt(formatTwoPath, first), "Format-2-Spielstand wird migriert");
                string migratedContents = File.ReadAllText(formatTwoPath + ".bak");
                Require(migratedContents.Contains("\"storageFormat\":3") &&
                    !migratedContents.Contains("playerHealth"),
                    "Nächstes Speichern migriert Format 2 in verschlüsseltes Format 3");
                Require(!File.Exists(formatTwoPath), "Migrierter Klartext-Slot wird nach verifiziertem AEAD-Schreiben entfernt");
                Require(Load(formatTwoPath).upgradeCores == first.upgradeCores,
                    "Migrierter Spielstand bleibt der neueste gültige Stand");
                Require(InventoryRules.Remove(first, InventoryRules.UpgradeCoreId, 1),
                    "Legacy-Kernbestand für die nächste Save-Prüfung vorbereiten");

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

                Require(InventoryRules.Add(first, InventoryRules.UpgradeCoreId, 5),
                    "Neuen kanonischen Inventarstand vorbereiten");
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
                forgedRevision = forgedRevision.Substring(0, revisionIndex) + "1" + forgedRevision.Substring(revisionEnd);
                File.WriteAllText(path + ".bak", forgedRevision);
                Require(Load(path).upgradeCores == 3, "Gefälschte Revision ohne passende Prüfsumme abgewiesen");
                Require(!SaveSystem.SaveAt(path, first) && File.ReadAllText(path + ".bak") == forgedRevision &&
                    Load(path).upgradeCores == 3,
                    "Unlesbare gleich hohe Revision wird trotz gültiger Kopie nicht still überschrieben");
                Require(SaveSystem.SaveAt(path, first, allowReplacingUnreadable: true) && Load(path).upgradeCores == 8,
                    "Ausdrücklich bestätigte Ersetzung der nicht authentifizierbaren Revision");
                // Alter the checksum while retaining syntactically valid JSON.
                string changed = File.ReadAllText(path + ".bak");
                changed = CorruptEnvelopeChecksum(changed);
                File.WriteAllText(path + ".bak", changed);
                Require(Load(path).upgradeCores == 3, "Veränderte Prüfsumme abgewiesen");
                Require(!SaveSystem.SaveAt(path, first) && File.ReadAllText(path + ".bak") == changed,
                    "Beschädigter Slot bleibt bis zur ausdrücklichen Ersetzung erhalten");
                Require(SaveSystem.SaveAt(path, first, allowReplacingUnreadable: true) && Load(path).upgradeCores == 8,
                    "Beschädigte Prüfsumme nach ausdrücklicher Bestätigung ersetzt");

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
                Require(InventoryRules.Add(first, InventoryRules.UpgradeCoreId, 3),
                    "Fortgesetzten Kernbestand vorbereiten");
                Require(SaveSystem.SaveAt(legacy, first) && Load(legacy).upgradeCores == 11,
                    "Migration aus Legacy-Datei");
                Require(!File.Exists(legacy + ".tmp"), "Verifizierte Migration entfernt die gültige Klartext-Recovery-Kopie");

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
                SaveSystem.SetTestSavePathForRegressionChecks(null);
                SaveSystem.SetTestEncryptionForRegressionChecks(null, null);
                Directory.Delete(root, true);
            }
        }

        private static readonly byte[] TestEncryptionKey = DeriveTestKey("encryption");
        private static readonly byte[] TestAuthenticationKey = DeriveTestKey("authentication");

        private static byte[] DeriveTestKey(string purpose)
        {
            using (var sha = SHA256.Create())
                return sha.ComputeHash(Encoding.UTF8.GetBytes("editor-only-save-regression/" + purpose));
        }

        private static string CorruptEnvelopeChecksum(string serialized)
        {
            const string key = "\"checksum\":\"";
            int index = serialized.IndexOf(key, StringComparison.Ordinal) + key.Length;
            if (index < key.Length || index >= serialized.Length || serialized[index] == '"')
                throw new InvalidOperationException("Envelope-Prüfsumme fehlt.");
            return serialized.Substring(0, index) + (serialized[index] == 'A' ? "B" : "A") +
                serialized.Substring(index + 1);
        }

        private static string EncryptRegressionPayload(string plaintext, string associatedData)
        {
            byte[] iv;
            byte[] ciphertext;
            using (var aes = Aes.Create())
            {
                aes.Key = TestEncryptionKey;
                aes.GenerateIV();
                iv = aes.IV;
                using (var encryptor = aes.CreateEncryptor())
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(plaintext);
                    ciphertext = encryptor.TransformFinalBlock(bytes, 0, bytes.Length);
                }
            }

            byte[] tag = RegressionTag(associatedData, iv, ciphertext);
            byte[] frame = new byte[1 + iv.Length + ciphertext.Length + tag.Length];
            frame[0] = 1;
            Buffer.BlockCopy(iv, 0, frame, 1, iv.Length);
            Buffer.BlockCopy(ciphertext, 0, frame, 1 + iv.Length, ciphertext.Length);
            Buffer.BlockCopy(tag, 0, frame, 1 + iv.Length + ciphertext.Length, tag.Length);
            return Convert.ToBase64String(frame);
        }

        private static string DecryptRegressionPayload(string encoded, string associatedData)
        {
            byte[] frame = Convert.FromBase64String(encoded);
            const int ivLength = 16;
            const int tagLength = 32;
            if (frame.Length < 1 + ivLength + 16 + tagLength || frame[0] != 1)
                throw new CryptographicException("Invalid editor regression envelope.");
            int ciphertextLength = frame.Length - 1 - ivLength - tagLength;
            if (ciphertextLength % 16 != 0)
                throw new CryptographicException("Invalid editor regression ciphertext length.");

            byte[] iv = new byte[ivLength];
            byte[] ciphertext = new byte[ciphertextLength];
            byte[] suppliedTag = new byte[tagLength];
            Buffer.BlockCopy(frame, 1, iv, 0, iv.Length);
            Buffer.BlockCopy(frame, 1 + iv.Length, ciphertext, 0, ciphertext.Length);
            Buffer.BlockCopy(frame, 1 + iv.Length + ciphertext.Length, suppliedTag, 0, suppliedTag.Length);
            if (!TagsMatch(suppliedTag, RegressionTag(associatedData, iv, ciphertext)))
                throw new CryptographicException("Editor regression authentication failed.");

            using (var aes = Aes.Create())
            {
                aes.Key = TestEncryptionKey;
                aes.IV = iv;
                using (var decryptor = aes.CreateDecryptor())
                {
                    byte[] plaintext = decryptor.TransformFinalBlock(ciphertext, 0, ciphertext.Length);
                    return new UTF8Encoding(false, true).GetString(plaintext);
                }
            }
        }

        private static byte[] RegressionTag(string associatedData, byte[] iv, byte[] ciphertext)
        {
            byte[] aad = Encoding.UTF8.GetBytes(associatedData);
            byte[] authenticated = new byte[4 + aad.Length + iv.Length + ciphertext.Length];
            Buffer.BlockCopy(BitConverter.GetBytes(aad.Length), 0, authenticated, 0, 4);
            Buffer.BlockCopy(aad, 0, authenticated, 4, aad.Length);
            Buffer.BlockCopy(iv, 0, authenticated, 4 + aad.Length, iv.Length);
            Buffer.BlockCopy(ciphertext, 0, authenticated, 4 + aad.Length + iv.Length, ciphertext.Length);
            using (var hmac = new HMACSHA256(TestAuthenticationKey))
                return hmac.ComputeHash(authenticated);
        }

        private static bool TagsMatch(byte[] actual, byte[] expected)
        {
            if (actual.Length != expected.Length) return false;
            int difference = 0;
            for (int i = 0; i < actual.Length; i++) difference |= actual[i] ^ expected[i];
            return difference == 0;
        }

        private static void CompleteHarborMissions(SaveData save)
        {
            foreach (string missionId in new[] { "H01", "H02", "H03", "H04", "H05" })
                save.missionProgress.Add(new MissionProgress { id = missionId, completedSteps = 5 });
        }

        private static void CompleteEveryCampaignMission(SaveData save, bool includeSideMissions = true)
        {
            var objectiveKinds = new HashSet<string> { "T", "S", "R", "K", "D", "E", "B", "X" };
            var objectives = new Dictionary<string, int>();
            string currentMission = null;
            foreach (TextAsset asset in Resources.LoadAll<TextAsset>("Campaign"))
                foreach (string raw in asset.text.Split('\n'))
                {
                    if (string.IsNullOrWhiteSpace(raw)) continue;
                    string[] fields = raw.Trim().Split('|');
                    if (fields[0] == "M" || fields[0] == "N" && includeSideMissions)
                    {
                        currentMission = fields[1];
                        objectives.Add(currentMission, 0);
                    }
                    else if (fields[0] == "N")
                    {
                        currentMission = null;
                    }
                    else if (currentMission != null && objectiveKinds.Contains(fields[0]))
                    {
                        objectives[currentMission]++;
                    }
                }

            Require(objectives.Count == (includeSideMissions ? 86 : 30),
                "Kampagnenendstand nutzt die erwartete Missionsteilmenge");
            foreach (var mission in objectives)
                save.missionProgress.Add(new MissionProgress { id = mission.Key, completedSteps = mission.Value });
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
