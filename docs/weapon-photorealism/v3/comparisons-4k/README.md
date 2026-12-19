# V3 — 4K Blender/Unity camera comparisons

Dieser separate Ordner enthält die finalen, bereits vorhandenen V3-Aufnahmen ohne
zusätzlichen Renderdurchlauf. Für jede der fünf Waffen liegen die drei Ansichten
`hero`, `side` und `front` als direktes Side-by-side-Vergleichsbild vor (**15
Vergleiche**). Die vollständigen Original-PNGs liegen unter `sources/blender/`
und `sources/unity/`.

## Technische Angaben

- Quellbilder: jeweils **3840×2160**, 15 Blender- und 15 Unity-PNGs.
- Vergleichsbilder: jeweils **7680×2160**; links Blender Cycles, rechts Unity
  6000.3.31f1, jeweils ein natives 3840×2160-Panel ohne Herunterskalieren oder
  Zuschnitt. Die Quelldateien bleiben ebenfalls in 3840×2160 erhalten.
- Kamera: perspektivisch, vertikales FOV 50°; gemeinsame evaluierte Bounds,
  Ziel und Distanz je Waffe sowie identische relative Blickrichtung.
- Blender: Cycles, 32 Samples, vertikale Sensoranpassung, 24 mm Sensorhöhe.
- `camera.csv` enthält alle 15 Kamera-Datensätze; `manifest.json` enthält
  Pfade, Dimensionen und SHA-256-Hashes für Quellen und Vergleiche.
- Mesh-Counts: `87/104/76/108/55`; die fünf UV-Atlanten wurden ohne fehlende
  UVs, Out-of-range-Koordinaten oder überlappende Objekt-Bounds geprüft.

## Abgrenzung

Die Aufnahmen sind technische Kamera-Matching-Nachweise, **keine visuelle
100-%-Fotorealismus- oder Besitzerabnahme**. Beleuchtung, Color Management und
Shader bleiben engine-spezifisch. Echte Mesh-AO/High-to-Low-Bakes,
waffenspezifische Texturatlase, HDRI/Color-Management, Ziel-GPU/Android/FPS,
vollständige Gameplay-Captures sowie Owner- und Rechtefreigabe bleiben offen.
Historical V2-Modelle, Renderstudien und Vergleiche bleiben unverändert erhalten.
