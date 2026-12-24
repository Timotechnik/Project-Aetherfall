# Junie – Ätherfall: vollständiger Story-Abschluss
Basis main 5b4a6f3e68e355ed2fd601789f8bc247c25a6a32. Bestehende Story, Dialoge, Figuren, Welt, Missions-IDs und Entscheidungen unverändert erhalten. Lyra ist erste Dialogfigur in H01. Keine neue Handlung erfinden. Ziel ist die vollständige spielbare Umsetzung der vorhandenen Geschichte vom ersten Gespräch bis zum Epilog einschließlich aller Nebenmissionen. Keine Grafiküberarbeitung, keine neuen Weltassets, keine Gegner-KI-Neuentwicklung. Nur storybezogene Integration vorhandener Systeme.

## Verbindlicher Arbeitsablauf
Arbeite in eigenem Branch review/junie-story-abschluss-20261225 auf aktuellem Main, fremde Branches und laufende Arbeiten nicht verändern. Prüfe vor Unity-Nutzung, dass kein anderer Agent Unity nutzt; insgesamt maximal drei aktive Agenten. Bei belegtem Unity-Slot zuerst alle übrigen Story-Codearbeiten und statischen Tests erledigen. Keine Renderaufträge. Die ausdrückliche Beauftragung umfasst die gesamte Story; Dauer ergibt sich aus Aufgabe, keine künstliche Zeitgrenze.
Lege sofort docs/JUNIE-STORY-CHECKPOINT.md mit Basiscommit, S00–S09, Unterpunkten, Status OFFEN/IN_ARBEIT/GEPRÜFT, nächster konkreter Datei und Test an. Nach jedem Unterpunkt aktualisieren, nach jedem Block committen. Fortschrittsberichte alle 10–30 Minuten ohne Arbeitsunterbrechung.
**Nach Kontextkomprimierung NICHT abbrechen.** Lies diesen Bauplan und CHECKPOINT erneut, prüfe git status/log, setze exakt beim ersten offenen Unterpunkt fort. **Zwischen Aufgaben NICHT abbrechen, nicht auf Bestätigung warten, nicht nur berichten.** Bei einem technischen Blocker andere offene Unterpunkte bearbeiten. Abschluss erst nach S09. Keine erfundenen Testresultate.

## S00 – Vollständigen Bestand erfassen
1. Lies Assets/Resources/Campaign/01-Hafen.txt bis 05-Monolith.txt, alle fünf Dialogue- und Investigations-Dateien, MissionFieldwork.txt, FieldworkFindings.txt, FieldArchives.txt, EnvironmentStories.txt, WorldAtlas.txt, Settlements/, WorldResidents.txt, CivilianJourneys.txt, WorldLifeServices.txt, RegionalCorridors.txt und InventoryProgression.txt.
2. Lies CampaignCatalog.cs, CampaignDialogues.cs, CampaignDirector.cs, CampaignObjectiveRuntime.cs, CampaignSaveValidator.cs, InvestigationCatalog.cs, InvestigationObjective.cs, MissionFieldwork.cs, StoryActor.cs, StoryActorPerformance.cs, StoryActorDesign.cs, CheckCampaignContent.cs, StoryData.cs sowie deren tatsächliche Aufrufer, SaveData/GameManager, UI, Player-Interaktion und Boss-Implementierung.
3. Erzeuge deterministische Story-Matrix aus echten Daten: Kapitel, Mission, Voraussetzung, Zielindex, Zieltyp, Ort, Sprecher, Dialog, Entscheidung, Untersuchung, Belohnung, Save-Felder, Runtime-Methode, Test. Erwarteter Bestand 30 Haupt- und 56 Nebenmissionen, 70 Orte; tatsächlichen Bestand gegen Basis prüfen, nicht stillschweigend ändern. Hashes aller bestehenden Storytexte sichern. Fehlende Verbindungen als konkrete Codeaufgaben markieren.
4. Tools/verify_campaign.py und Tools/verify_mission_routes.py ausführen, Baseline dokumentieren. Nicht bei Bestandsaufnahme stehenbleiben.
**Weiter zu S01, auch nach Komprimierung.**

## S01 – Kapitel und Missionszustände
1. CampaignCatalog.Load und tatsächlichen Bootstrap prüfen. Alle fünf Kapitel und vorhandenen Missionen laden, eindeutige IDs, gültige Orte und Voraussetzungen, keine Zyklen, alle Missionen erreichbar. Keine neuen IDs für bestehende Missionen.
2. CampaignDirector.Initialize, IsAvailable, CurrentMain, Select, CompletedSteps, FinishObjective und SyncCharacterProgress verbinden. Start mit H01, genau ein aktives Ziel pro verfolgter Mission, Haupt-/Nebenmissionen getrennt verfolgen, Wechsel bewahrt Fortschritt. Keine Freischaltung ohne Voraussetzungen, keine doppelte Belohnung.
3. Kapitelübergänge H06→H07, H12→H13, H18→H19, H24→H25 und H30→Epilog anhand vorhandener Katalogdaten testen. Keine Teleport-Abkürzung oder automatisches Überspringen.
4. Tests für jede Missionskante, ungültige Auswahl, erneutes Abschließen, Nebenmissionen nach Hauptstory. Fehler im vorhandenen Code beheben.
**Nicht abbrechen; S02 unmittelbar beginnen.**

## S02 – Dialoge und Figuren
1. CampaignDialogues.Load liest D/L/C/R/Z. D bindet Mission und 1-basierten Zielindex an Talk; L unveränderte Zeile; C zwei eindeutige Antworten; R bedingte Reaktion; Z bedingter Epilog. Bestehenden Parser erweitern nur wenn tatsächliche Lücke. Alle Talk-Ziele gegen Dialogszene oder vorhandenen vorgesehenen Fallback prüfen. Kein generischer Ersatz für vorhandenen Dialog.
2. CampaignDirector.BeginConversation und OpenWorldConversation mit StoryActor/StoryActorPerformance und vorhandener UI verbinden. H01 Schritt 1 zeigt Lyra zuerst, danach Kaelen gemäß Original. Sprecherwechsel, Weiter, Auswahl, Schließen/erneutes Öffnen, Eingabesperre während Dialog und Wiederherstellung danach prüfen. Keine doppelte Zielerfüllung bei mehrfacher Eingabe.
3. Bestehende Figurenmodelle, Lyra-Rig und Animationen erhalten. Vorhandene DialogueVoice/DialogueVisemeTimeline nutzen; fehlende Audioressource darf Dialog nicht blockieren. Keine neue Sprachaufnahme oder Grafikpipeline.
4. Jede bestehende Entscheidung einschließlich wasser und nachtliste in beiden Varianten prüfen; Reaktionen und Epilog müssen exakt vorhandene Texte auswählen. Keine Entscheidungen automatisch treffen.
**Nach Komprimierung Checkpoint lesen und S03 fortsetzen.**

## S03 – Alle Missionszieltypen spielbar
1. ObjectiveKind und tatsächliche Parser-Zuordnung aus CampaignCatalog.cs übernehmen. Für jedes Ziel aus S00 die tatsächliche Runtime-Aktivierung und Abschlussbedingung in CampaignObjectiveRuntime nachweisen. T Gespräch, S Untersuchung/Scan, R Reparatur/Schaltung, K Kinetik, E Begleitung, D Gegnerziel, B Boss, X Überladung gemäß vorhandenem Katalog; weitere vorhandene Typen ebenfalls abdecken.
2. Talk nur nach Dialogabschluss; Scan/Untersuchung nur nach erforderlichem Fund; Schaltung erst nach korrekter Interaktion; Kinetik erst bei tatsächlich erreichtem Zielzustand; Begleitung erst bei sicherer Ankunft; Kampf erst nach tatsächlichem Abschluss; Boss erst nach bestehendem Boss-Signal; Überladung erst nach vorhandenen Freigaben und Fluchtbedingung. Exakte vorhandene Mechanik verwenden, keine neuen Spielregeln erfinden.
3. Für jedes Ziel Spawn/Ort/Interaktionsreichweite, Zielanzeige, Abschlussereignis, Cleanup und nächstes Ziel prüfen. Bei Abbruch, Tod, Missionswechsel oder Laden alte Trigger entfernen, Ziel wiederherstellen, keine doppelten NPCs oder Belohnungen. Vorhandene PlayerController- und Kinetik-Handschuh-Funktionen nutzen.
4. Tests pro Zieltyp: gültiger Abschluss, falsche Interaktion, wiederholtes Ereignis, Abbruch, Neustart, Save/Load. Zusätzlich jede konkrete Mission durch ihre echte Zielkette prüfen.
**Nicht nach einem Zieltyp oder Kapitel beenden. Weiter S04.**

## S04 – Ermittlungen, Nebenmissionen und Weltgeschichte
1. InvestigationCatalog/InvestigationObjective, CampaignDirector.EvidenceMask/CollectEvidence/OpenInvestigation/OpenFieldReview mit vorhandenen Investigations- und Fieldwork-Daten verbinden. Jeder Beweis nur einmal, korrekte Fallzuordnung, erforderliche Beweise vor Abschluss, kein Fortschritt durch falschen Fund.
2. Alle Nebenmissionen N01–N56 gemäß Katalog prüfen: Voraussetzungen, Orte, Zieltypen, Dialoge, Abschluss, vorhandene Belohnungen und SideEpilogueTexts. Keine Nebenmission zur Pflicht machen, sofern nicht bereits Voraussetzung.
3. FieldArchiveWorld, EnvironmentStoryWorld, SettlementLife, WorldLifeServices und vorhandene Bewohner-/Reisedaten auf Story-Anbindung prüfen. Nur fehlende Story-Trigger und Zustandsverbindungen ergänzen, keine Weltgeometrie ändern.
4. Tests für alle Ermittlungen, Nebenmissionen, gesperrte/erreichbare Inhalte, Beweisduplikate und optionale Epilogbeiträge.
**Weiter S05 ohne Rückfrage.**

## S05 – Speicherung und Wiederaufnahme
1. CampaignSaveValidator, tatsächliches SaveData und GameManager prüfen. Vorhandene Speicherstruktur und Verschlüsselung erhalten. Missionen, Zielindex, Entscheidungen, Beweismasken, Belohnungen und Abschlussstatus konsistent speichern. Keine zweite Save-Datei als Parallelwahrheit.
2. Save/Load vor und nach jedem Zieltyp, vor/nach Dialogwahl, Kapitelwechsel, Nebenmissionswechsel, Boss und Epilog prüfen. Laufende transiente Szenen aus gespeichertem Fortschritt korrekt rekonstruieren; keine erneute Belohnung oder verlorene Wahl.
3. Ungültige IDs, Werte, Zielindizes, fehlende Voraussetzungen und ältere gültige Spielstände über vorhandenen Validator behandeln. Keine Sicherheitsprüfung abschwächen, keine Spielstände ungefragt löschen.
4. Tools/verify_save_crypto.py und vorhandene Save-Regressionen ausführen, neue Tests für Storyzustände ergänzen.
**Nach Komprimierung S06 fortsetzen.**

## S06 – Finale und Epilog
1. H25 Rettungsstollen und Delegation, H26 Entkopplung der Anker, H27 Vex und Fernkanal, H28 vier Kühlstäbe, H29 dreiphasiger Archon und Nebenregister, H30 fünf Netze/Überladung/Rückweg/Atemgarten exakt gemäß 05-Monolith.txt integrieren.
2. H28 darf erst nach allen vier vorhandenen Wartungszuständen weitergehen. H29 bestehende Bossphasen und ReportBossDefeated prüfen, Nebenregister erhalten. H30 X-Ziel muss vorhandene Isolations-, Überladungs- und Ausgangsbedingungen erfüllen. Keine Abkürzung über direktes Setzen von MissionComplete.
3. CampaignDirector.Epilogue und CampaignDialogues.Epilogue verbinden: vorhandene Z-Texte für gespeicherte Entscheidungen, SideEpilogueTexts für abgeschlossene Nebenmissionen, keine widersprüchlichen Varianten. H30-Abschluss bleibt nach Laden erhalten, vorhandene optionale Nachspielinhalte erreichbar.
4. Tests: Finale ohne Nebenmissionen, mit allen Nebenmissionen, beide Werte jeder Entscheidung, fehlende Freigaben, Tod/Neuladen, wiederholtes Boss-/Abschlussereignis.
**Nicht beim Finale stoppen; S07–S09 sind Pflicht.**

## S07 – Story-Bedienung
1. Vorhandenes Missionsjournal, HUD, Navigationspfeil/Entfernung und Weltkarte mit CampaignDirector.TrackedMission/Objective/TrackedStep verbinden. Aktuelles Ziel, Ort, Voraussetzung und Abschluss korrekt anzeigen. Haupt-/Nebenmission auswählbar, gesperrte Mission nicht startbar.
2. Dialogauswahl, Interaktion, Untersuchung und Abschluss mit vorhandener Touch- und Desktopsteuerung prüfen. Kein Verlust der Steuerung nach Dialog/Abbruch/Laden. Keine neue UI parallel zur vorhandenen.
3. Tests für Zielwechsel, gesperrte Mission, Dialogeingabe, Pause, Rückkehr und Save/Load. Keine Grafikänderung.
**Weiter S08.**

## S08 – Vollständige Prüfung
1. Tools/verify_campaign.py, verify_mission_routes.py, verify_dialogue_visemes.py, verify_story_actor_designs.py, verify_inventory.py, verify_save_crypto.py und betroffene weitere vorhandene Prüfungen ausführen. Fehler tatsächlich beheben, Tests nicht abschwächen.
2. Erweitere bestehende CheckCampaignContent/Editor-Regressionen und vorhandene Testinfrastruktur um deterministische Story-Durchläufe. Alle 86 erwarteten Missionen anhand tatsächlichen Katalogs, alle Zieltypen und Entscheidungspfade, alle Kapitelübergänge und Epilog prüfen. Statische Datenprüfung getrennt von tatsächlichem Runtime-Test ausweisen.
3. Wenn Unity-Slot frei und Ressourcen zulassen, bestehende Unity-Version nutzen, Compile/EditMode/PlayMode und tatsächlichen Story-Runtime-Durchlauf über vorhandene Interaktionsmethoden prüfen. Keine Renderbilder/Videos. Test darf nicht nur Save-Felder auf fertig setzen. Keine fremden Unity-Prozesse stoppen. Falls Unity belegt oder technisch blockiert, alle anderen offenen Punkte erledigen, fehlende Prüfung ausdrücklich offen lassen.
4. Storytext-Hashes gegen S00 prüfen, vorhandene Inhalte unverändert. Keine Platzhalter, TODOs, künstlichen Erfolgsmeldungen oder nicht eingebundenen Methoden. Bericht pro Mission mit tatsächlicher Testevidenz.
**Weiter S09, auch nach Kontextkomprimierung.**

## S09 – Abschluss und Sicherung
1. Vollständigen Bericht docs/JUNIE-STORY-ABSCHLUSS.md mit Soll/Ist, Dateien, Commits, Testbefehlen, Exitcodes, Missionsmatrix, Entscheidungspfaden und offenen technischen Grenzen erstellen.
2. Alle beauftragten Funktionen müssen zu 100 % implementiert, vollständig integriert und tatsächlich geprüft sein. Fehlende Runtime-Prüfung bedeutet nicht fertig. Bei Blockade andere offene Aufgaben bearbeiten, nur tatsächliche technische Grenze darf unterbrechen.
3. Kleine Commits und vollständige GitHub-Übertragung auf eigenen Review-Branch; Remote-Commit und alle aufzubewahrenden Daten verifizieren. Danach ausschließlich eigene lokale Auftragsdaten inklusive Klon, temporärer Builds und Caches bereinigen und Bereinigung prüfen. Fremde Arbeit nicht berühren; ohne Sicherung nichts vernichten.
4. Issue mit Abschlussbericht und verifiziertem Commit kommentieren. Main nicht eigenmächtig überschreiben. Keine Fertigmeldung nach Komprimierung, Zwischencommit oder Teiltest. Erst nach vollständigem Abschluss beenden.
