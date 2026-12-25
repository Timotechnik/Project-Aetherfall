# Story-Abschluss – Arbeitscheckpoint

- Code-Basis: `5b4a6f3e68e355ed2fd601789f8bc247c25a6a32` (aktueller Main `ee8ee15205e5b4da1d65d747aeb9c3a22ff28cfa` ergänzt ausschließlich den verbindlichen Bauplan).
- Arbeitsbranch: `review/junie-story-abschluss-20261225`.
- Bauplan: `docs/JUNIE-STORY-ABSCHLUSS-20261225.md`.
- Statuswerte: `OFFEN`, `IN_ARBEIT`, `GEPRÜFT`.
- Storytexte und Dialoge sind zu bewahren; Baseline-Hashes sind in `docs/JUNIE-STORY-TEXT-HASHES.md` gesichert.
- Nächster konkreter Schritt: S06.1 H25–H30 samt H28-Kühlstäben, H29-Boss/Nebenregister, H30-Netz/Exit und Epilogzustand gegen Monolith-Daten und Runtime abschließen.
- Laufzeitgrenze: kein Unity-Editor `6000.3.31f1` installiert; echte Unity-EditMode-/PlayMode-Tests sind nicht ausführbar und bleiben offen.
- Audio-Grenze: `Assets/Resources/Voice/` fehlt; `verify_audio.py` meldet `VOICE_BLOCKED`, `DialogueVoice` fällt auf Untertitel zurück, der Editor-Export-Guard verlangt jedoch ein Sprachpaket. Keine neue Sprachaufnahme gemäß Bauplan.
- Baseline-Test S00.4: `python3 Tools/verify_campaign.py` → Exit 0 (86 Missionen, 264 Ziele, 70 Orte, 91 Gespräche, 10 Entscheidungen, 15 Ermittlungen); `python3 Tools/verify_mission_routes.py` → Exit 0 (23 Verteidigungsziele, 51 Wellen, 130 Angreifer, 20 Begleitziele).

## S00 – Vollständigen Bestand erfassen

| Unterpunkt | Status | Nachweis / nächste Aktion |
|---|---|---|
| S00.1 Kampagnen-, Dialog-, Ermittlungs-, Fieldwork-, Archiv-, Welt-, Bewohner-, Reise- und Inventarquellen vollständig lesen | GEPRÜFT | Alle 30 genannten Storytextdateien gelesen; unverändert |
| S00.2 Kataloge, Runtime, Saves, UI, Interaktion, Boss und tatsächliche Aufrufer lesen | GEPRÜFT | Aufruferkette `GameBootstrap` → `CampaignDirector` → Runtime/UI/Save; Details in Matrix |
| S00.3 Deterministische Matrix für Kapitel, Missionen, Ziele, Entscheidungen, Speicherzustände und Tests; Sollzahlen prüfen | GEPRÜFT | `docs/JUNIE-STORY-MATRIX.csv`: 264 Ziele; `generate_story_matrix.py --check` Exit 0; 30/30 Storytext-Hashes identisch |
| S00.4 Baseline-Prüfungen ausführen und dokumentieren | GEPRÜFT | Beide Verifier Exit 0; obige Kennzahlen festgehalten |

## S01 – Kapitel und Missionszustände

| Unterpunkt | Status | Nachweis / nächste Aktion |
|---|---|---|
| S01.1 Kapitel/Missionen, IDs, Orte, Voraussetzungen, Zyklen und Erreichbarkeit | GEPRÜFT | `verify_campaign.py`: 86 Missionen erreichbar, Hauptkette strikt linear; Matrix enthält alle Kanten |
| S01.2 Initialize/Availability/Selection/Progress/Finish/Character-Sync integrieren | GEPRÜFT | `CampaignDirector` verbindet verfügbare Mission, genau ein Ziel, monotone Schritte und einmalige Belohnungen |
| S01.3 Kapitelübergänge H06→H07, H12→H13, H18→H19, H24→H25, H30→Epilog | GEPRÜFT | Kapitelgrenzen folgen der Datenkette; H30 speichert Kampagnenabschluss und zeigt Epilog |
| S01.4 Kanten, ungültige Auswahl, Wiederholung und optionale Nachspielmissionen testen | GEPRÜFT | Statische Verifier bestanden; `SaveRegressionChecks` deckt ungültige/duplizierte Fortschritte und Abschluss ohne Nebenmissionen ab; Unity-Ausführung folgt S08.3 |

## S02 – Dialoge und Figuren

| Unterpunkt | Status | Nachweis / nächste Aktion |
|---|---|---|
| S02.1 D/L/C/R/Z-Parser und Talk-Zielbindungen gegen Daten prüfen | GEPRÜFT | Alle 91 Talk-Ziele gebunden; Parser validiert Szenen, Antworten, Reaktionen und Epilogwerte |
| S02.2 Gesprächsstart, StoryActor, UI, H01-Reihenfolge, Eingabe- und Abschlusszustand | GEPRÜFT | H01 startet mit Lyra; Overlay pausiert Welt, Sperrtasten/Abbruch/Callback sind verbunden |
| S02.3 Vorhandene Modelle, Animationen, Voice/Viseme und fehlendes Audioverhalten | GEPRÜFT | Viseme-/Actor-Prüfer bestehen; fehlende Clips blockieren Untertitel nicht; Sprachpaket/Export bleibt durch `VOICE_BLOCKED` eingeschränkt |
| S02.4 Alle Entscheidungen, Varianten, Reaktionen und Epilogtexte | GEPRÜFT | Alle 10 Entscheidungen haben je zwei Werte und passende `R`-/`Z`-Texte; beide Werte bleiben save-gebunden |

## S03 – Alle Missionszieltypen spielbar

| Unterpunkt | Status | Nachweis / nächste Aktion |
|---|---|---|
| S03.1 ObjectiveKind/Parser und Runtime-Abschlussbedingung für jedes Datenziel | GEPRÜFT | Alle 8 Typen, 264 Ziele in Matrix und `CampaignObjectiveRuntime` zugeordnet |
| S03.2 Talk/Scan/Schaltung/Kinetik/Begleitung/Kampf/Boss/Überladung exakt aus Daten | GEPRÜFT | Realer Abschluss, Boss-Signal und H30-Ausgangspfad geprüft; keine Regeln ergänzt |
| S03.3 Spawn, Ort, Reichweite, UI, Cleanup, Abbruch, Tod, Missionswechsel, Laden | GEPRÜFT | Trigger/Retire/held-object cleanup und Wiederaufbau aus missionProgress geprüft; Routenmodell bestanden |
| S03.4 Gültig/falsch/wiederholt/abgebrochen/neu gestartet/Save-Load je Typ | IN_ARBEIT | Statische Tests bestanden; tatsächliche Unity-E2E-Szenarien mangels Editor nicht ausführbar |

## S04 – Ermittlungen, Nebenmissionen und Weltgeschichte

| Unterpunkt | Status | Nachweis / nächste Aktion |
|---|---|---|
| S04.1 Ermittlung, EvidenceMask, Beweise, Fallzuordnung und Fieldwork integrieren | GEPRÜFT | 15 Akten und 30 Feldbefunde; EvidenceMask idempotent, falsche Schlüsse bleiben offen, fehlende Bindungen lehnt der Loader ab |
| S04.2 N01–N56: Voraussetzungen, Orte, Ziele, Dialoge, Belohnungen, Epilog | GEPRÜFT | Alle 56 Side-Missionen mit Voraussetzungen/Zielketten; 56 eindeutige, nur nach Abschluss ausgegebene Epilogtexte |
| S04.3 Archive, Umweltstory, Siedlungen, Dienste, Bewohner und Reisen anbinden | GEPRÜFT | `GameBootstrap` initialisiert Archive, Umweltstories, Korridore, Bewohner, Reisen, Dienste und Siedlungen; HUD/Journal/Karte konsumieren Zustände |
| S04.4 Ermittlungen, Nebenmissionen, Sperren, Beweise und Epilogbeiträge testen | GEPRÜFT | `verify_campaign.py` bestätigt 15 Fälle, 56 Side-Missionen, vollständige Freischaltung und Bindungen |

## S05 – Speicherung und Wiederaufnahme

| Unterpunkt | Status | Nachweis / nächste Aktion |
|---|---|---|
| S05.1 SaveValidator, SaveData, GameManager und bestehende Verschlüsselung prüfen | GEPRÜFT | Alle Storyfelder, Versions-/Legacypfade, AES-GCM/Keystore und Recovery-Verträge nachvollzogen |
| S05.2 Speichern/Laden vor/nach Zielen, Wahl, Kapitel, Side-Mission, Boss, Epilog | IN_ARBEIT | Sofortsaves/Autosave und Rebuild vorhanden; echte Unity-Reload-Szenarien fehlen |
| S05.3 Ungültige IDs/Werte/Indizes/Voraussetzungen und alte gültige Saves | GEPRÜFT | Validator/Parser bounds, Normalisierung und passende Regressionfälle vorhanden |
| S05.4 Save-Crypto und Storyzustand-Regressionen | IN_ARBEIT | `verify_save_crypto.py` + API-37-Compile bestehen; Unity-`SaveRegressionChecks` nicht ausführbar |

## S06 – Finale und Epilog

| Unterpunkt | Status | Nachweis / nächste Aktion |
|---|---|---|
| S06.1 H25–H30 gemäß `05-Monolith.txt` integrieren | OFFEN | Rettungsstollen bis Atemgarten/Rückweg |
| S06.2 H28 vier Zustände, H29 Bossphasen/Nebenregister, H30 Freigaben/Ausgang | OFFEN | Keine direkten MissionComplete-Abkürzungen |
| S06.3 Epilog-Entscheidungen, SideEpilogueTexts und persistenter H30-Abschluss | OFFEN | Originalvarianten ohne Widerspruch |
| S06.4 Finale/Epilog mit/ohne Nebenmissionen, Wahlpfaden, Sperren und Reload | OFFEN | Tod und wiederholte Ereignisse mitprüfen |

## S07 – Story-Bedienung

| Unterpunkt | Status | Nachweis / nächste Aktion |
|---|---|---|
| S07.1 Journal, HUD, Navigation und Weltkarte an verfolgtes Ziel anbinden | OFFEN | Ziel, Ort, Sperre und Abschluss anzeigen |
| S07.2 Dialog, Interaktion, Untersuchung, Touch/Desktop und Steuerungsrückkehr | OFFEN | Vorhandene UI weiterverwenden |
| S07.3 Zielwechsel, gesperrte Mission, Eingabe, Pause, Rückkehr und Save/Load | OFFEN | Regressionen ergänzen, keine Grafikänderung |

## S08 – Vollständige Prüfung

| Unterpunkt | Status | Nachweis / nächste Aktion |
|---|---|---|
| S08.1 Vorgeschriebene Verifier und betroffene Prüfungen ausführen/beheben | OFFEN | Exitcodes und echte Resultate dokumentieren |
| S08.2 Deterministische Durchläufe für 86 Missionen, Ziele, Wahlen, Übergänge, Epilog | OFFEN | Daten- und Runtime-Tests getrennt ausweisen |
| S08.3 Unity Compile/EditMode/PlayMode/Runtime sofern Slot frei und möglich | OFFEN | Fremde Prozesse nicht stoppen; bei Blockade klar melden |
| S08.4 Storytext-Hashes, keine Platzhalter/TODOs, Evidenz pro Mission | OFFEN | Gegen S00-Baseline vergleichen |

## S09 – Abschluss und Sicherung

| Unterpunkt | Status | Nachweis / nächste Aktion |
|---|---|---|
| S09.1 Abschlussbericht mit Soll/Ist, Dateien, Commits, Tests, Matrix und Grenzen | OFFEN | `docs/JUNIE-STORY-ABSCHLUSS.md` |
| S09.2 100 % Integration und tatsächliche Prüfung | OFFEN | Fehlende Runtime-Prüfung bleibt offen |
| S09.3 Kleine Commits, Push des eigenen Branches, Remote-Verifikation, eigene Daten bereinigen | OFFEN | Fremde Arbeit schützen; nichts vor Sicherung löschen |
| S09.4 Issue #36 mit Bericht und verifiziertem Commit kommentieren | OFFEN | Main nicht überschreiben |