# Ätherfall Grafikreparatur – Zwischenstand (ab 14685ff)

## Tatsächliche Ursachen (aus Analyse der 4K-Renderbilder + Code)
- Die 4K-Quality-Captures liefen ohne gameplay-konforme Beleuchtungsinitialisierung im Capture-Script (kein `WorldGenerator.CreateLighting`/kein Sonnenlicht+Ambient-Setup wie im Spiel). Ergebnis: große schwarze/unbeleuchtete Bereiche.
- `WorldVisuals.SurfaceNormal()` erzeugte RGBA-Normaldaten, aber Unity-Shader erwarten DXT5nm-konforme Normalmaps (`UnpackNormal`, X in Alpha, Y in Grün). Das konnte Normal-/Materialwirkung brechen.
- `VegetationGeometry`/`Vegetation.shader` hatten einen Vertex-Farbkanal-Konflikt: Shader liest Windgewicht aus `color.r` und Albedo-Tint aus `color.gba`, Geometrie schrieb Tint aber in RGB. Das erzeugte falsche Vegetationsfarben/Materialwirkung.
- Shader-/Material-Fallbacks waren für fehlende/inkompatible Standard-Shaderpfade nicht robust genug.

## In diesem Zwischenstand umgesetzt (code-seitig)
- Normalmap-Packing in `WorldVisuals.SurfaceNormal()` auf DXT5nm-kompatibles Layout korrigiert.
- Vegetations-Vertexfarben auf Shader-Vertrag korrigiert (`R`=Windgewicht, `GBA`=Tint) in `VegetationGeometry`/Shader-Pfad.
- `WorldVisuals` robuster gemacht (Fallbacks für fehlenden Standard-Shader; Materialzuweisung defensiver).
- Meadow-Detaildichte leicht erhöht (nah) bei bestehender LOD/Budget-Struktur.

## Prüfung
- Unity EditMode Batchmode grün (`Logs/editmode-fix.log`, Exit 0).
- Schnelle 1280x720 Diagnose-Renderings nach Fix mit gameplay-ähnlicher Beleuchtung zeigten nicht mehr den schwarzen Boden/fehlende Grundfarben wie in den beanstandeten 4K-Bildern (nur Diagnose, keine finale Abnahme).

## Offen für Abschluss (noch nicht als abgenommen)
- CC0-Quellen (Poly Haven/ambientCG) automatisiert herunterladen/importieren und PBR-Materialien real in Unity-Materialpipeline einbinden (vollständige Maps, Mipmaps/Qualitätsstufen, keine Runtime-Internetabhängigkeit).
- Wasser-Normalmaps/HDRI/zusätzliche 3D-Modelle lizenzsauber integrieren (nur CC0).
- Shader/Material-Zuordnung für Boden/Vegetation/Wasser/Ufer in echter Spielwelt final validieren.
- Skalierbarkeit über mehrere Sektoren/Sektorwechsel prüfen (Streaming/LOD/Instancing/RAM/VRAM).
- Nach erfolgreicher visueller Korrektur drei finale 4K-Renderbilder (Wiese, europäischer Mischwald, Wasser/Ufer) ohne Nachbearbeitung erstellen.
