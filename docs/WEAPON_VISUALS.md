# Waffenvisuals — technischer Stand V2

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
- Blender 4.3.2: fünf finale Master und FBX-Exporte mit Rendererzahlen `75/88/64/91/37`; UV-Prüfung ohne fehlende UV-Layer oder Koordinaten außerhalb 0–1.
- Finale Blender-Reviews: 55 Bilder mit exakt 3840×2160 (sieben Ansichten und vier Lichtmodi je Waffe), fünf Settings-JSONs und 55 unterschiedliche Hashes unter `docs/weapon-photorealism/renders/`.
- Unity `6000.3.31f1`, `Aetherfall.Editor.WeaponVisualRegressionChecks.Run`: Exitcode 0. Fünf Blender-Modelle mit Rendererzahlen `75/88/64/91/37`, normalisiertem Root, UVs, korrekten 4K-Importtypen, kollissionsfreien Visuals, Animations-Ankern sowie Fire-/Hülsenpartikeln geprüft (`Logs/weapon-v2-unity-regression-v10.log`).
- `Aetherfall.Editor.ProjectBuilder.CaptureDetailedWeaponPreviews`: Exitcode 0; 15 echte Captures mit 3840×2160 in `build/visual-verification-v10/weapon-previews/`. Idle-, Reload- und Fire-Bilder besitzen je Waffe unterschiedliche SHA-256-Hashes (`Logs/weapon-v2-unity-capture-v10.log`).
- `Tools/compose_weapon_review.py --unity build/visual-verification-v10/weapon-previews`: 70 Bildnachweise (55 Blender + 15 Unity) und fünf Vergleiche in `docs/weapon-photorealism/review-manifest.json`; Dimensionen, Hashes und Nicht-Leer-Prüfungen verifiziert.
- Die ursprüngliche Vibe-BildBaseline ist unverändert unter `docs/weapon-photorealism/baseline/` gesichert.

Die Captures verwenden denselben produktiven Viewmodel-Builder, Materials und Effekt-Runtime in einer isolierten Preview-Layer. Sie sind keine Android-Geräte- oder vollständige Spielwelten-Abnahme.

## Sichtprüfung und Korrekturen

Die finalen Blender-Bilder, Lichtmodi, Unity-Captures und Side-by-side-Vergleiche wurden tatsächlich angezeigt und geprüft. Korrigiert wurden FBX-Achsen-/Skalierungsfehler, gespiegelte asymmetrische Teile, falsch zugewiesenes Optiken-Glas, zu starke Normal-/Rauheitswerte, helle Holz-/Akzentfarben, abgeschnittenes Framing, schwebende Visier-/Optik-/Bolt-Bauteile, zu dominante Lichtstreifen und die tarnfleckartigen Metallic-Flecken. Die Review-Kameras verwenden waffenspezifische Orthographic-Frames; die Unity-Captures verwenden den produktiven Bounding-Box-Frame.

Die fünf Silhouetten sind unterscheidbar und die früheren Receiver-Flecken sind nicht mehr sichtbar. Es wurden keine magenta Shader-Flächen, leeren Bilder oder abgeschnittenen Gesamtansichten festgestellt. Unity bleibt in der isolierten Preview dunkler und teilweise weiter geframet als Blender; diese Unterschiede sind in `docs/weapon-photorealism/QUALITY_REPORT.md` dokumentiert. Zusätzlich liegen fünf kleinauflösende Vergleiche mit identischer relativer Kamera in `docs/weapon-photorealism/comparisons-identical-camera/`; sie wurden ohne neue vollständige 4K-Renderserie erzeugt. Die Modelle bleiben prozedurale, stilisierte Hard-Surface-Assets.

## Offene Abnahme

- Das in den Bauplänen gesetzte Ziel von mindestens 4/5 in jeder Kategorie ist mit den aktuellen Bildern noch nicht erreicht; eine photorealistische Referenzqualität wird nicht beansprucht.
- Die finale visuelle Besitzerfreigabe einschließlich der Unity-/Blender-Unterschiede bleibt offen.
- Vollständige Gameplay-Captures, Android-Build, Zielgerät, physischer Controller, auf-Gerät-Rendering und gemessene FPS sind nicht durchgeführt.
- Die Besitzer-Rechts- und Weitergabeprüfung bleibt vor einer öffentlichen Freigabe erforderlich.
