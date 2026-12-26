# Waffenvisuals — technischer Stand V3

**Status:** V3-Detail-/Integrations-Zwischenstand vorhanden; die historischen V2-Nachweise sind in `docs/weapon-photorealism/V3_STATUS.md` eingeordnet. **Fotorealistische 100-%-Abnahme, visuelle Besitzerfreigabe, Android-Zielgerät und vollständige Spielabnahme bleiben offen**.

## Umfang

- Die fünf vorhandenen Waffenslots (`Impulspistole`, `Sturmgewehr`, `Schrotflinte`, `Bolzenwerfer`, `Raketenwerfer`) verwenden eigenständige, fiktive Blender-Außenmodelle unter den bestehenden `WeaponStyle0–4`-Ankern.
- Editierbare Master liegen in `art/weapon-photorealism/blender/`; die Unity-Laufzeit-Exporte liegen in `Assets/Resources/Weapons/Models/`. Bevel und Weighted Normals bleiben in den Blender-Mastern nichtdestruktiv editierbar.
- Receiver, Lauf/Mündungsbremse, Magazine, Visieren, Griffen, Schraub-/Rail-Details und waffenspezifische Bauteile sind als digitale Außenformen angelegt. Die alten prozeduralen Modelle bleiben als inaktive Fallback-Geometrie erhalten; Hand- und Greiflogik werden nicht ersetzt.
- `WeaponSystem.cs`, Munition, Schadenswerte, Feuerraten und Spielmechaniken wurden nicht verändert. Die Runtime steuert ausschließlich Sichtanimationen und Effekte.
- Nachlade- und Rückstoßanimationen, Mündungsfeuer, Rauch und Hülsen werden visualisiert. Energiepistole und Raketelauncher erzeugen bewusst keine Patronenhülsen.

## Original-Assets und Rechte

`Tools/generate_weapon_textures.py` erzeugt deterministisch mathematisches Rauschen, Holzmaserung, programmatisch gezeichnete Gebrauchsspuren und einen subtilen proceduralen AO-Prüfkanal. Es liest keine fremden Bilder, Scans, Modelle oder Texturen. `Tools/build_weapon_blender.py` erzeugt die fünf (originalen, nicht funktionsfähigen) Blender-Modelle und FBX-Exporte; `Tools/render_weapon_studies.py` erzeugt die Studien in-memory aus denselben projekt-eigenen Masters.

Die Maps liegen unter `Assets/Resources/Weapons/Textures/`:

- 4096×4096 Albedo, Normalmap, Roughness, Metallic und AO für Metall, Holz und Polymer;
- gepackte Unity-Standard-Mastermaps (`R=metallic`, `G=roughness` zur Prüfung, `A=1-roughness`);
- zwei 256×256-Partikel-Sprites;
- `manifest.json` mit Dimensions- und SHA-256-Nachweisen sowie leerer Liste externer Quellassets.

Die AO-Map ist ein proceduraler Review-Kanal, keine Behauptung eines gebackenen Mesh-AO-Durchlaufs. Albedo ist sRGB; Datenmaps sind linear. Metallic ist auf den Manufacturflächen nahezu konstant; lokale Abnutzung bleibt in Albedo und Roughness, damit keine tarnfleckartigen Receiver-Flecken entstehen. Die Partikel-Shader sind projekt-eigener Unity-Quellcode. `Assets/Resources/Weapons/PROVENANCE.txt` und die Rechteinventur dokumentieren die Herkunft. Die Besitzer-Bestätigung von Urheberschaft und Weitergaberechten bleibt offen; diese Dokumentation ist keine Rechtsfreigabe.

## Nachgewiesene Prüfungen

- `PYTHONDONTWRITEBYTECODE=1 python3 Tools/generate_weapon_textures.py --verify`: 20 Dateien deterministisch bei 4096×4096 (Partikel 256×256) verifiziert.
- Blender 4.3.2: fünf finale V3-Master und FBX-Exporte mit Rendererzahlen `87/104/76/108/55`; die finale UV-Prüfung aller fünf Master fand keine fehlenden UV-Layer, Koordinaten außerhalb 0–1 oder überlappenden Objekt-Bounds (`Logs/weapon-v3-uv-final-all.log`).
- Unity `6000.3.31f1`, `Aetherfall.Editor.WeaponVisualRegressionChecks.Run`: Exitcode 0 nach dem finalen Rifle-Export. Fünf Blender-Modelle mit Rendererzahlen `87/104/76/108/55`, normalisiertem Root, UVs, korrekten 4K-Importtypen, kollissionsfreien Visuals, Animations-Ankern, initialer Slot-Auswahl sowie Fire-/Hülsenpartikeln geprüft (`Logs/weapon-v3-unity-regression-final-clean.log`).
- Unity `AmmoRegressionChecks.Run`: Exitcode 0; 6.340 Munitionskombinationen (`Logs/weapon-v3-ammo-regression-final.log`).
- Unity `InventoryRegressionChecks.RunRelevantRegressions`: Exitcode 0, einschließlich Save-, Collision-, Dialogue-, Story- und Inventory-Regressionen (`Logs/weapon-v3-inventory-regression-final.log`).
- Finale V3-Kamera-Matches: 15 Blender- und 15 Unity-Original-PNGs mit exakt 3840×2160 sowie 15 Side-by-side-Vergleiche mit nativen 4K-Panels unter `docs/weapon-photorealism/v3/comparisons-4k/`; Kamera-, Pfad- und Hash-Nachweise sind dort enthalten (`Logs/weapon-v3-camera-match-4k-blender.log`, `Logs/weapon-v3-camera-match-4k-unity.log`, finale Rifle-Korrekturläufe).
- Historische V2-Blender-Reviews (unverändert erhalten): 55 Bilder mit exakt 3840×2160, fünf Settings-JSONs und 55 unterschiedliche Hashes unter `docs/weapon-photorealism/renders/`.
- Historische V2-Captures (unverändert erhalten): `Aetherfall.Editor.ProjectBuilder.CaptureDetailedWeaponPreviews`, 15 echte Captures mit 3840×2160 in `build/visual-verification-v10/weapon-previews/`.
- Historische V2-Komposition (unverändert erhalten): `Tools/compose_weapon_review.py --unity build/visual-verification-v10/weapon-previews`; 70 Bildnachweise und fünf Vergleiche in `docs/weapon-photorealism/review-manifest.json`.
- Die ursprüngliche Vibe-BildBaseline ist unverändert unter `docs/weapon-photorealism/baseline/` gesichert.

Die Captures verwenden denselben produktiven Viewmodel-Builder, Materials und Effekt-Runtime in einer isolierten Preview-Layer. Sie sind keine Android-Geräte- oder vollständige Spielwelten-Abnahme.

## Sichtprüfung und Korrekturen

Die historischen finalen Blender-Bilder, Lichtmodi, Unity-Captures und Side-by-side-Vergleiche wurden tatsächlich angezeigt und geprüft. Korrigiert wurden FBX-Achsen-/Skalierungsfehler, gespiegelte asymmetrische Teile, falsch zugewiesenes Optiken-Glas, zu starke Normal-/Rauheitswerte, helle Holz-/Akzentfarben, abgeschnittenes Framing, schwebende Visier-/Optik-/Bolt-Bauteile, zu dominante Lichtstreifen und die tarnfleckartigen Metallic-Flecken.

Der finale V3-Sturmgewehr-Build entfernt zusätzlich doppelte bzw. zu weit außen liegende Laufrippen und schwebende Kühlschlitze; Master und FBX haben jetzt 104 Mesh-Objects. Die 15 finalen V3-4K-Paare wurden technisch validiert und als Kontaktbogen sowie Einzel-Stichproben gesichtet. Es wurden keine leeren Bilder, magenta Shader-Flächen oder leeren Vergleichspanels festgestellt. Engine-spezifische Beleuchtungs-, Color-Management- und Material-Unterschiede bleiben bestehen; die Modelle sind weiterhin prozedurale, stilisierte Hard-Surface-Assets.

Zusätzlich liegen fünf kleinauflösende historische Vergleiche mit identischer relativer Kamera in `docs/weapon-photorealism/comparisons-identical-camera/`; das separate finale V3-Verzeichnis ist `docs/weapon-photorealism/v3/comparisons-4k/`.

## Offene Abnahme

- Das in den Bauplänen gesetzte Ziel von mindestens 4/5 in jeder Kategorie ist mit den aktuellen Bildern noch nicht erreicht; eine photorealistische Referenzqualität wird nicht beansprucht.
- Die finale visuelle Besitzerfreigabe einschließlich der Unity-/Blender-Unterschiede bleibt offen.
- Vollständige Gameplay-Captures, Android-Build, Zielgerät, physischer Controller, auf-Gerät-Rendering und gemessene FPS sind nicht durchgeführt.
- Die Besitzer-Rechts- und Weitergabeprüfung bleibt vor einer öffentlichen Freigabe erforderlich.
