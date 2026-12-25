# Issue #36 – Abschlussbericht Bauplan S00–S09

- **Stand:** 25.12.2026
- **Branch:** `review/junie-story-abschluss-20261225`
- **Code-Basis:** `5b4a6f3e68e355ed2fd601789f8bc247c25a6a32`
- **Ergebnis:** Daten- und Editorprüfung weitgehend abgeschlossen; keine 100-%-Abnahme, weil der Story-PlayMode vor der Missionsruntime an der Ground-PBR-Validierung stoppt und das Sprachpaket fehlt.

## Bestandsbilanz

| Bereich | Ergebnis |
|---|---:|
| Hauptmissionen | 30 |
| Nebenmissionen | 56 |
| Storyorte | 70 |
| Missionsziele | 264 über 8 Zieltypen |
| gebundene Talk-Szenen | 91 |
| Entscheidungen | 10 mit je zwei Werten |
| Ermittlungsakten | 15 |
| Storytextdateien mit Baseline-SHA-256 | 30/30 unverändert |
| Verteidigungsrouten | 23 Ziele, 51 Wellen, 130 Angreifer |
| Begleitrouten | 20 Ziele |

Die Quellenmatrix `docs/JUNIE-STORY-MATRIX.csv` enthält Voraussetzungen, Zielindex/-typ, Ort, Zieltext, Sprecher/Dialogbindung, Wahlzweige, Ermittlungs-/Fieldworkdaten, Abschluss-/Belohnungsfelder, Save-Felder, Runtime-Aufrufpfad, Testbezug und Quellzeilen. `Tools/generate_story_matrix.py --check` prüft die Matrix gegen die Daten und alle 30 Hashes. Kein Kampagnen-, Dialog-, Ermittlungs- oder Welttext wurde verändert.

## Änderungen

- `docs/JUNIE-STORY-TEXT-HASHES.md`, `docs/JUNIE-STORY-MATRIX.csv`, `docs/JUNIE-STORY-CHECKPOINT.md` und dieser Bericht halten Baseline, Nachweise, Status und Grenzen fest.
- `Tools/generate_story_matrix.py` erzeugt die deterministische Zielmatrix und weist verwaiste Talk-/Ermittlungs-/Fieldworkbindungen oder veränderte Storytexte zurück.
- `Assets/Scripts/Campaign/GroundTextureArrays.cs` qualifiziert den bestehenden `CopyTexture`-Aufruf explizit als `UnityEngine.Graphics.CopyTexture`; das behebt den Unity-Namensauflösungsfehler ohne Grafikverhaltensänderung.
- `Assets/Scripts/Campaign/CheckCampaignContent.cs` stellt den bestehenden Inhaltscheck für `-executeMethod` öffentlich bereit.
- `Assets/Editor/StoryRuntimeSmokeChecks.cs` prüft den realen `MainWorld`-Startpfad ohne Continue, Zielabschluss oder Save-Schreibzugriff; im aktuellen Renderer scheitert der Lauf vor dieser Prüfung an der unten beschriebenen Ground-PBR-Validierung.
- Die Änderungen sind auf dem eigenen Review-Branch; Main und andere Worktrees wurden nicht verändert.

## S00–S09 Status

| Bereich | Status | Nachweis / Rest |
|---|---|---|
| S00 Bestand | GEPRÜFT | Alle 30 Storytexte, 264 Zielzeilen, Aufrufgraph, Ausgangshashes und Baseline-Verifier erfasst. |
| S01 Kapitel-/Missionszustand | GEPRÜFT | 86 Missionen, Hauptkette, Voraussetzungen, Verfügbarkeit und Übergänge statisch geprüft; Editor-Save-Regressionen bestanden. |
| S02 Dialoge/Figuren | GEPRÜFT | D/L/C/R/Z, 91 Talk-Ziele, 10 Wahlpaare, H01-Reihenfolge, Overlay/Input und vorhandene Viseme-/Actor-Prüfungen. Kein neues Sprach-/Grafikasset. |
| S03 Zieltypen | TEILWEISE | Alle 8 Zieltypen samt Runtime-Abschlussbedingungen geprüft; S03.4 echte gültig/falsch/retry/death/reload-E2E je Typ bleibt wegen PlayMode-Blocker offen. |
| S04 Ermittlungen/Welt | GEPRÜFT | 15 Akten, 30 Feldbefunde, 56 Side-Missionen, Archive/Umwelt-/Siedlungs-/Bewohner-/Reise-/Servicebindungen und Epilogzuordnung geprüft. |
| S05 Save/Wiederaufnahme | TEILWEISE | Validator, Legacypfade, AES-GCM/Keystore und Regressionen geprüft; echte Kampagnen-Reloads vor/nach Wahl, Boss und Epilog (S05.2) offen. |
| S06 Finale/Epilog | TEILWEISE | H25–H30-Daten, H28 vier Zustände, H29 Boss/Nebenregister, H30 Netz/Exit und persistenter Epilogpfad abgeglichen; Finale-/Tod-/Reload-Playthroughs offen. |
| S07 Bedienung | TEILWEISE | HUD/Journal/Karte, Touch/Gamepad, Dialog/Fall-Overlay und Checkpoint-Regressions geprüft; PlayMode-Pause-/Zielwechsel-/Save-Reload-E2E offen. |
| S08 Prüfung | TEILWEISE | Pflichtverifier und Editor-Regressions bestanden; vollständiger 86-Missionen-Playthrough und Story-PlayMode offen. SHA-256 30/30 gleich. |
| S09 Abschluss | TEILWEISE | Bericht liegt vor; Branch-Push/Remote-Verifikation und Issue-Kommentar werden nach dem Bericht-Commit erledigt. S09.2 100-%-Abnahme ist mit den vorhandenen Blockern nicht erreicht. |

## Prüfprotokoll

### Python-Verifier

| Befehl | Ergebnis |
|---|---|
| `python3 Tools/verify_campaign.py` | PASS — 30 Haupt-, 56 Nebenmissionen; 70 Orte; 264 Ziele; 91 Gespräche; 10 Entscheidungen; 15 Fälle |
| `python3 Tools/verify_mission_routes.py` | PASS — 23 Verteidigungsziele/51 Wellen/130 Angreifer und 20 Begleitziele |
| `python3 Tools/generate_story_matrix.py --check` | PASS — 264 Zielzeilen; alle 30 Hashes unverändert |
| `python3 Tools/verify_save_crypto.py` | PASS — Roundtrip, IV-Eindeutigkeit, Tamper/AAD/Key/Framing; Android-Keystore-Brücke baut gegen API 37 |
| `python3 Tools/verify_dialogue_visemes.py` | PASS |
| `python3 Tools/verify_story_actor_designs.py` | PASS |
| `python3 Tools/verify_inventory.py` | PASS |
| `python3 Tools/verify_combat_budget.py` | PASS |
| `python3 Tools/verify_enemy_combat.py` | PASS |
| `python3 Tools/verify_music_integration.py` | PASS |
| `python3 Tools/verify_release_guardrails.py` | PASS |
| `python3 Tools/verify_audio.py` | Exit 0, aber `VOICE_BLOCKED`: Voice-Ressourcenpaket fehlt |
| `python3 Tools/verify_ground_materials.py` | BLOCKIERT — Python-Umgebung hat kein `scipy` |
| `python3 Tools/verify_performance.py` | FAIL außerhalb Storyscope — Test erwartet unverändert `WorldAtlas.cs` `48×24`, Datei deklariert `96×48`; keine Grafikassertion angepasst |

### Unity Editor

- Unity `6000.3.31f1` kompiliert den Projekt-/Editorcode nach der `UnityEngine.Graphics`-Qualifizierung.
- `Aetherfall.Campaign.CheckCampaignContent.Run` und `Aetherfall.Editor.InventoryRegressionChecks.RunRelevantRegressions` bestanden; Letzteres umfasst Save-, EnemyCollision-, Buggy-, RepairPuzzle-, Viseme-, Actor- und Inventarregressionen.
- `Aetherfall.Editor.TouchInputRegressionChecks.Run` — Exit 0: Moduswechsel, zwölf Aktionen, Mehrfingerrollen und vier Safe-Area-Layouts.
- `Aetherfall.Editor.CheckpointRegressionChecks.Run` — Exit 0: alle acht Fälle zu Boden, Plattform, Rigidbody, Kopffreiheit, Fallback und Weltgrenzen.
- `Aetherfall.Editor.StoryRuntimeSmokeChecks.Run` — BLOCKIERT vor Director/Missionsruntime: `GroundTextureArrays.Validate` wirft auf der Mesa-llvmpipe-Umgebung `Invalid ground array dimensions, mipmaps or color space.` Die Validierung verlangt 4096×4096, 13 Mips, 7 RGBA32-Layer und passende sRGB-Eigenschaft; der genaue abweichende Wert wird derzeit nicht geloggt.

## Offene Abnahmegrenzen

- **Story-PlayMode:** Ohne erfolgreichen Ground-PBR-Arraystart sind keine tatsächlichen Missionsinteraktionen, Finale-, Tod-, Save-/Reload- oder Epilog-Playthroughs möglich. Der PlayMode-Smoke und S03.4/S05.2/S06.4/S07.3/S08.2/S08.3 bleiben daher offen.
- **Voice:** `Assets/Resources/Voice/` ist leer/nicht vorhanden. Dialoge fallen im Lauf auf Untertitel zurück, aber der Editor-Export-Guard verlangt ein Voicepaket (`VOICE_BLOCKED`). Keine neuen Aufnahmen gemäß Bauplan.
- **Figurenmodelle:** `StoryActorPerformance.cs` kennzeichnet die vorhandenen Charaktermodelle ausdrücklich als Platzhalter. Keine neuen Modelle/Meshes wurden erstellt oder als final ausgegeben.
- **Zusatzprüfungen:** `verify_ground_materials.py` braucht `scipy`; `verify_performance.py` hat die oben genannte bestehende Soll-/Ist-Abweichung. Sie wurden nicht durch gelockerte Assertions „repariert“.

## Branch-Commits

| Block | Commit |
|---|---|
| S00 Checkpoint/Matrix | `9caba99` |
| S01 Missionszustände | `3a77013` |
| S02 Dialog/Figuren | `ac4fe85` |
| S03 Missionsziele | `e45eb7e` |
| S04 Ermittlungen/Welt | `1217040` |
| S05 Save/Wiederaufnahme | `5296a72` |
| Compile-Namensauflösung | `d0213b1` |
| Editor-Smoke/Checkpoint | `d8e45e3` |

Die nachfolgenden `docs/`-Änderungen werden als eigener S09-Bericht-Commit gesichert. `S09.3` (Push/Remote-Verifikation) und `S09.4` (Issue-Kommentar) sind beim Erstellen dieses Dokuments noch offen.