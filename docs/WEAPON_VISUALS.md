# Waffenvisuals — technischer Stand V2

**Status:** Blender-/Unity-Implementierung und isolierte Bildprüfung vorhanden; **visuelle Besitzerfreigabe, Android-Zielgerät und vollständige Spielabnahme bleiben offen**.

## Umfang

- Die fünf vorhandenen Waffenslots (`Impulspistole`, `Sturmgewehr`, `Schrotflinte`, `Bolzenwerfer`, `Raketenwerfer`) verwenden eigenständige, fiktive Blender-Außenmodelle unter den bestehenden `WeaponStyle0–4`-Ankern.
- Editierbare Master liegen in `art/weapon-photorealism/blender/`; die Unity-Laufzeit-Exporte liegen in `Assets/Resources/Weapons/Models/`. Bevel und Weighted Normals bleiben in den Blender-Mastern nichtdestruktiv editierbar.
- Receiver, Lauf/Mündungsbremse, Magazine, Visieren, Griffen, Schraub-/Rail-Details und waffenspezifische Bauteile sind als digitale Außenformen angelegt. Die alten prozeduralen Modelle bleiben als inaktive Fallback-Geometrie erhalten; Hand- und Greiflogik werden nicht ersetzt.
- `WeaponSystem.cs`, Munition, Schadenswerte, Feuerraten und Spielmechaniken wurden nicht verändert. Die Runtime steuert ausschließlich Sichtanimationen und Effekte.
- Nachlade- und Rückstoßanimationen, Mündungsfeuer, Rauch und Hülsen werden visualisiert. Energiepistole und Raketelauncher erzeugen bewusst keine Patronenhülsen.

## Original-Assets und Rechte

`Tools/generate_weapon_textures.py` erzeugt deterministisch mathematisches Rauschen, Holzmaserung, programmatisch gezeichnete Gebrauchsspuren und einen subtilen proceduralen AO-Prüfkanal. Es liest keine fremden Bilder, Scans, Modelle oder Texturen. `Tools/build_weapon_blender.py` erzeugt die fünf(originalen, nicht funktionsfähigen) Blender-Modelle und FBX-Exporte; `Tools/render_weapon_studies.py` erzeugt die Studien in-memory aus denselben projekt-eigenen Masters.

Die Maps liegen unter `Assets/Resources/Weapons/Textures/`:

- 4096×4096 Albedo, Normalmap, Roughness, Metallic und AO für Metall, Holz und Polymer;
- gepackte Unity-Standard-Mastermaps (`R=metallic`, `G=roughness` zur Prüfung, `A=1-roughness`);
- zwei 256×256-Partikel-Sprites;
- `manifest.json` mit Dimensions- und SHA-256-Nachweisen sowie leerer Liste externer Quellassets.

Die AO-Map ist ein proceduraler Review-Kanal, keine Behauptung eines gebackenen Mesh-AO-Durchlaufs. Albedo ist sRGB; Datenmaps sind linear. Die Partikel-Shader sind projekt-eigener Unity-Quellcode. `Assets/Resources/Weapons/PROVENANCE.txt` und die Rechteinventur dokumentieren die Herkunft. Die Besitzer-Bestätigung von Urheberschaft und Weitergaberechten bleibt offen; diese Dokumentation ist keine Rechtsfreigabe.

## Nachgewiesene Prüfungen

- `PYTHONDONTWRITEBYTECODE=1 python3 Tools/generate_weapon_textures.py --verify`: 20 Dateien deterministisch bei 4096×4096 (Partikel 256×256) verifiziert.
- Unity `6000.3.31f1`, `Aetherfall.Editor.WeaponVisualRegressionChecks.Run`: Exitcode 0. Fünf Blender-Modelle mit Rendererzahlen `60/68/56/68/33`, normalisiertem Root, UVs, korrekten 4K-Importtypen, kollissionsfreien Visuals, Animations-Ankern sowie Fire-/Hülsenpartikeln geprüft.
- `Aetherfall.Editor.ProjectBuilder.CaptureDetailedWeaponPreviews`: 15 echte Captures mit 3840×2160 in `build/visual-verification-v4/weapon-previews/`. Idle-, Reload- und Fire-Bilder besitzen je unterschiedliche SHA-256-Hashes.
- Die ursprüngliche Vibe-BildBaseline ist unverändert unter `docs/weapon-photorealism/baseline/` gesichert.

Die Captures verwenden denselben produktiven Viewmodel-Builder, Materials und Effekt-Runtime in einer isolierten Preview-Layer. Sie sind keine Android-Geräte- oder vollständige Spielwelten-Abnahme.

## Sichtprüfung und Korrekturen

Die Bilder wurden tatsächlich angezeigt und geprüft. Korrigiert wurden FBX-Achsen-/Skalierungsfehler, gespiegelte asymmetrische Teile, falsch zugewiesenes Optiken-Glas, zu starke Normal-/Rauheitswerte, helle Holz-/Akzentfarben, abgeschnittenes Framing, schwebende Visier-/Optik-/Bolt-Bauteile sowie zu dominante Lichtstreifen. Die Review-Kameras verwenden waffenspezifische Orthographic-Frames; die Unity-Captures verwenden den produktiven Bounding-Box-Frame.

## Offene Abnahme

- Die Modelle sind prozedurale, stilisierte Hard-Surface-Assets; ein photorealistischer Qualitätsnachweis auf Referenzniveau wird nicht ohne die finale Bildmatrix und Besitzerfreigabe beansprucht.
- Die vollständigen 4K-Blender-Licht-/Perspektivserien, Studien-, UV- und Materiallabor-Nachweise werden in `docs/weapon-photorealism/` geführt; technische Hashes allein sind keine visuelle Abnahme.
- Vollständige Gameplay-Captures, Android-Build, Zielgerät, physischer Controller, auf-Gerät-Rendering und gemessene FPS sind nicht durchgeführt.
- Die Besitzer-Rechts- und Weitergabeprüfung bleibt vor einer öffentlichen Freigabe erforderlich.
