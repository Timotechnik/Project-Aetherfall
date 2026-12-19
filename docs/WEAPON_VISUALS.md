# Waffenvisuals — technischer Stand

**Status:** Implementierung und isolierte Unity-Bildprüfung abgeschlossen; **keine vollständige Fotorealismus-, Android- oder Gesamtspielabnahme**.

## Umfang

- Die fünf vorhandenen Waffenslots (`Impulspistole`, `Sturmgewehr`, `Schrotflinte`, `Bolzenwerfer`, `Raketenwerfer`) erhalten eigenständige prozedurale Hard-Surface-Modelle unter den bestehenden `WeaponStyle0–4`-Ankern.
- Modelle enthalten Receiver, Lauf/Mündungsbremse, Magazine, Visieren, Griffen, Schraub-/Rail-Details und waffenspezifische Bauteile. Die alten Primitive bleiben als inaktive Fallback-Geometrie erhalten; Hand- und Greiflogik werden nicht ersetzt.
- `WeaponSystem.cs`, Munition, Schadenswerte, Feuerraten und Spielmechaniken wurden nicht verändert. Die neue Runtime steuert ausschließlich Sichtanimationen und Effekte.
- Nachlade- und Rückstoßanimationen, Mündungsfeuer, Rauch und Hülsen werden visualisiert. Energiepistole und Raketelauncher erzeugen bewusst keine Patronenhülsen.

## Original-Assets und Rechte

`Tools/generate_weapon_textures.py` erzeugt deterministisch ausschließlich mathematisches Rauschen, Holzmaserung und programmatisch gezeichnete Gebrauchsspuren. Es liest keine fremden Bilder, Scans, Modelle oder Texturen. Die erzeugten Maps liegen unter `Assets/Resources/Weapons/Textures/`:

- 4096×4096 Albedo, Normalmap, Roughness und Metallic für Metall, Holz und Polymer;
- gepackte Unity-Standard-Mastermaps (`R=metallic`, `G=roughness` zur Prüfung, `A=1-roughness`);
- zwei 256×256-Partikel-Sprites;
- `manifest.json` mit Dimensions- und SHA-256-Nachweisen sowie leerer Liste externer Quellassets.

Die Partikel-Shader `WeaponParticleAlpha.shader` und `WeaponParticleAdditive.shader` sind separater projekt-eigener Unity-Quellcode. `Assets/Resources/Weapons/PROVENANCE.txt` und die Rechteinventur unterscheiden Generatorausgabe von autorisiertem Quellcode. Die Projektbesitzer-Bestätigung von Urheberschaft und Weitergaberechten bleibt wie bei anderen Projektinhalten offen; diese Dokumentation ist keine Rechtsfreigabe.

## Nachgewiesene Prüfungen

- `PYTHONDONTWRITEBYTECODE=1 python3 Tools/generate_weapon_textures.py --verify`: 17 Dateien deterministisch bei 4096×4096 (Partikel 256×256) verifiziert.
- Unity `6000.3.31f1`, `Aetherfall.Editor.WeaponVisualRegressionChecks.Run`: Exitcode 0. Fünf Modelle mit Rendererzahlen `48/59/48/55/26`, korrekte 4K-Importtypen, kollissionsfreie Visuals, reale Magazinbewegung sowie Fire-/Hülsenpartikel geprüft.
- `Aetherfall.Editor.ProjectBuilder.CaptureDetailedWeaponPreviews`: 15 echte Captures mit 3840×2160 unter `build/visual-verification/weapon-previews/`. Idle-, Reload- und Fire-Bilder besitzen je unterschiedliche SHA-256-Hashes; das lokale `manifest.json` enthält alle Hashes.
- Statische Prüfungen bestanden: Kampagne, Performance, Kampf-budget, Gegner, Missionsrouten, Release-Guardrails und Rechteinventur.

Die Captures verwenden denselben produktiven Viewmodel-Builder, Materials und Effekt-Runtime in einer isolierten Preview-Layer. Sie sind keine Android-Geräte- oder vollständige Spielwelten-Abnahme.

## Sichtprüfung und Korrekturen

Die Bilder wurden tatsächlich angezeigt und geprüft. Korrigiert wurden abgeschnittenes Framing, zu starke Normal-/Rauheitswerte, opake Partikelquadrate, fehlende Partikel-Shader, gelöschte Simulationspartikel, fehlende Hülsen durch ein gestopptes ParticleSystem und der durch Rohrgeometrie verdeckte Launcher-Flash. Die Blank-Bildprüfung verwendet jetzt 4096 verteilte Samples statt nur etwa 128.

## Offene Abnahme

- Die Modelle sind weiterhin prozedurale, stilisierte Hard-Surface-Assets; ein photorealistischer Qualitätsnachweis auf Referenzniveau wird nicht beansprucht.
- Ein separater waffenspezifischer Masterplan und zugelassene externe Referenz-/Quellassets waren nicht vorhanden. Es wurden keine fremden Assets erfunden oder verwendet.
- Vollständige Gameplay-Captures, Android-Build, Zielgerät, physischer Controller, auf-Gerät-Rendering und gemessene FPS sind nicht durchgeführt.
- Die Besitzer-Rechts- und Weitergabeprüfung bleibt vor einer öffentlichen Freigabe erforderlich.
