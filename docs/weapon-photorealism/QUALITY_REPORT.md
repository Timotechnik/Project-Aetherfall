# Weapon V2 — Quality Report

> **V3-Hinweis:** Der aktuelle V3-Zwischenstand und seine offenen Gates sind in `V3_STATUS.md` dokumentiert. Die folgenden V2-Bilder und Bewertungen sind historische Nachweise, keine finale fotorealistische 100-%-Abnahme.
>
> **V3-Ergänzung:** Die finalen 15 Kamera-Match-Vergleiche mit 30 Original-PNGs liegen separat unter `v3/comparisons-4k/`. Sie sind technische 4K-Nachweise, keine visuelle 100-%- oder Besitzerabnahme.

Stand: finale technische Bild- und Integrationsprüfung nach dem Metallic-Korrektur-Build. Diese Datei dokumentiert konkrete Korrekturen, die durchgeführte Sichtprüfung und provisorische Bewertungen. Sie ist **keine visuelle Besitzerfreigabe**, keine Referenzqualitätsbehauptung und kein Android-/Spielabnahmetest.

## Umfang und erhaltene Assets

Die fünf vorhandenen Slots `WeaponStyle0`–`WeaponStyle4` verwenden die editierbaren Blender-Master und FBX-Exporte unter `art/weapon-photorealism/blender/` und `Assets/Resources/Weapons/Models/`. Die ursprünglichen Modelle, Studien und die unveränderte BildBaseline unter `docs/weapon-photorealism/baseline/` bleiben erhalten. Gameplay-, Munition-, Schadens- und Controllerlogik wurden nicht geändert.

## Konkrete Korrekturen

- FBX-Achsen und Root-Normalisierung für Unity korrigiert; asymmetrische Teile und waffenspezifische Detailgruppen geprüft.
- Optiken-Glas nur auf den vorgesehenen Linsen; Optikhülsen bleiben Metall.
- Niedrig profilierte Visierformen, waffenspezifische Panel-/Ventils-/Halterdetails und bound-basierte Review-Frames ergänzt.
- Holz-, Akzent- und Großflächenfarben beruhigt; normale und rauheitsbedingte Übertreibungen reduziert.
- Die zuvor sichtbaren tarnfleckartigen Receiver-Flecken wurden durch isolierte Karten-Renderings auf die grobe Metallic-Textur zurückgeführt. `Tools/generate_weapon_textures.py` (Generator v4) hält Metallic jetzt nahezu konstant; lokale Abnutzung bleibt in Albedo und Roughness. Blender verwendet AO weiterhin nicht als Base-Color-Multiplikator.
- UV-Checker verwendet tatsächlich die UV-Koordinaten; alle fünf finalen Master haben UV-Layer und keine UV-Koordinaten außerhalb des 0–1-Bereichs.

## Technische Nachweise

Die folgenden Nachweise wurden aus den finalen Dateien beziehungsweise Logs gewonnen. Technische Hashes, Bilddimensionen und nicht-leere Bilder sind keine visuelle Abnahme.

- Blender 4.3.2: fünf Master und FBX-Exporte erfolgreich neu gebaut; Renderer-/Mesh-Objektzahlen `75/88/64/91/37`.
- `Tools/generate_weapon_textures.py --verify`: 20 deterministische Originaldateien, 4096×4096 für PBR-Maps und 256×256 für Partikel.
- UV-Prüfung aller fünf Master: keine fehlenden UV-Layer und keine Koordinaten außerhalb des 0–1-Bereichs; Checker-Bilder und `uv/mesh-stats.json` neu erzeugt.
- Studien: 25 Bilder (drei Silhouetten und zwei Materialvarianten je Waffe).
- Materiallabor: 60 Bilder (zehn Materialien, zwei Lichthärtescales, drei Farbtemperaturen), plus Manifest und Kanalübersichten.
- Finale Blender-Reviews: **55 Bilder mit exakt 3840×2160** (sieben Ansichten und vier Lichtmodi je Waffe), fünf Settings-JSONs und 55 unterschiedliche SHA-256-Hashes; alle Bilder sind nicht leer.
- Unity 6000.3.31f1, `Aetherfall.Editor.WeaponVisualRegressionChecks.Run`: Exitcode 0; Rendererzahlen `75/88/64/91/37`, originale 4K-PBR-Maps, Animations-Anker, Reload-Bewegung sowie Fire-/Hülsen-Effekte bestätigt (`Logs/weapon-v2-unity-regression-v10.log`).
- Unity `Aetherfall.Editor.ProjectBuilder.CaptureDetailedWeaponPreviews`: Exitcode 0; **15 Captures mit exakt 3840×2160** in `build/visual-verification-v10/weapon-previews/`. Idle-, Reload- und Fire-Bilder besitzen je Waffe unterschiedliche SHA-256-Hashes (`Logs/weapon-v2-unity-capture-v10.log`).
- `Tools/compose_weapon_review.py --unity build/visual-verification-v10/weapon-previews`: **70 Bildnachweise** (55 Blender + 15 Unity) und **fünf Blender-/Unity-Vergleiche** in `review-manifest.json`; Dimensionen, Hashes und Nicht-Leer-Prüfungen wurden nach dem Schreiben verifiziert.

## Durchgeführte Sichtprüfung

Die finalen Hero-, Side-, Front-, Rear-, Silhouetten- und Detailbilder aller fünf Waffen sowie die vier Lichtmodi wurden als Kontaktbögen und Einzelbilder angezeigt und geprüft. Die fünf Silhouetten sind unterscheidbar; die früheren tarnfleckartigen Receiver-Flecken sind nicht mehr sichtbar. Es wurden keine magenta Shader-Flächen, leeren Bilder oder abgeschnittenen Gesamtansichten festgestellt. Die Detailansichten sind bewusst Close-ups.

Die Unity-Idle-/Reload-/Fire-Captures und die fünf Side-by-side-Vergleiche wurden ebenfalls angezeigt. Reload-Posen sowie Mündungsfeuer, Rauch und Hülsen sind sichtbar; die Bildhashes unterscheiden sich wie erwartet. Unity ist in der isolierten Produktionspreview dunkler und teilweise weiter geframet als Blender. Geometrie- und Materialidentitäten bleiben erkennbar, die Beleuchtungs-/Framing-Unterschiede sind daher weiterhin dokumentiert und nicht als perfekte Übereinstimmung bewertet.

## Provisorische Sichtbewertung (0–5)

Skala gemäß den Bauplänen: 0 fehlt, 1 Platzhalter, 2 deutlich stilisiert, 3 brauchbar aber sichtbar künstlich, 4 überzeugend realistisch, 5 Referenzqualität. Die Werte sind eine interne Sichtprüfung der erzeugten Bilder, keine Besitzerfreigabe. Die Modelle bleiben prozedurale Hard-Surface-Studien; das Ziel von mindestens 4 in jeder Kategorie ist noch nicht erreicht.

| Slot | Silhouette/Form | Oberflächenqualität | Materialglaubwürdigkeit | Beleuchtung | Detailkonsistenz | Digitale Effekte | Unity-Übereinstimmung |
|---|---:|---:|---:|---:|---:|---:|---:|
| Impulspistole | 3 | 3 | 3 | 3 | 3 | 3 | 3 |
| Sturmgewehr | 3 | 3 | 3 | 3 | 3 | 3 | 3 |
| Schrotflinte | 3 | 3 | 3 | 3 | 3 | 3 | 3 |
| Bolzenwerfer | 3 | 3 | 3 | 3 | 3 | 3 | 3 |
| Raketenwerfer | 3 | 3 | 3 | 3 | 3 | 3 | 3 |

Begründung: Die Formen und Materialidentitäten sind lesbar und die kritischen Flecken wurden behoben. Die Assets sind dennoch erkennbar prozedural/stilisiert; gleichmäßige Primitive, vereinfachte Mechanik- und Detailformen sowie die unterschiedliche Unity-Beleuchtung und -Framing verhindern eine Referenzqualitätsbewertung. Die endgültige visuelle Matrix und Freigabe bleiben beim Projektbesitzer.

## Bildnachweise

- `renders/`: finale Blender-Ansichten, Lichtmodi und Settings-JSONs.
- `studies/`: Silhouetten- und Materialstudien inklusive Auswahlmanifest.
- `uv/`: UV-Checker und messbare Mesh-/UV-Statistiken.
- `material-lab/`: Material- und Lichtmatrix sowie Kanalübersichten.
- `comparisons/`: finale Blender-/Unity-Vergleiche.
- `comparisons-identical-camera/`: fünf zusätzliche historische Vergleiche mit identischer relativer Kamera (FOV 50°, 960×540 Quellbilder), inklusive aller zehn Quellbilder und Hash-Manifest.
- `v3/comparisons-4k/`: finale V3-Nachweise mit 15 Side-by-side-Vergleichen (jeweils zwei native 3840×2160-Panels), 30 Original-PNGs, `camera.csv` und Hash-Manifest; technische Prüfung, keine visuelle 100-%-Abnahme.
- `review-manifest.json`: historische V2-Bild-Hashes, Dimensionen und Vergleichspfade für 70 Bilder.
- `build/visual-verification-v10/weapon-previews/`: finale Unity-Idle-/Reload-/Fire-Captures.

## Offene Abnahmegates

- Projektbesitzer muss die finalen Bilder, die Unity-Unterschiede und die provisorische Matrix visuell bestätigen; keine automatische Freigabe.
- Photorealistische Referenzqualität ist nicht nachgewiesen; die Assets sind stilisierte prozedurale Modelle und das Ziel von 4/5 ist offen.
- Android-LOD, Texturkompression, Speicher und FPS müssen auf einem echten Zielgerät gemessen werden.
- Vollständige Gameplay-Captures, physischer Controller und vollständige Spielabnahme sind nicht Bestandteil dieser isolierten Prüfung.
- Urheberschaft, Herkunft und Weitergaberechte müssen vor einer öffentlichen Freigabe vom Besitzer bestätigt werden. Die Rechteinventur dokumentiert Hashes und Herkunftshinweise, ist aber keine Rechtsfreigabe.
