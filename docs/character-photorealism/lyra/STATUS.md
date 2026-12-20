# Lyra — Status 20.12.2026 (Issues #26–#30)

Branch: `review/lyra-photorealism-20261220`. Main unverändert.

## Meilenstein: AutoAssembler 22/22 Module PASS (Commit 1bbbf18)

Alle 22 PDF-Module sind als technische Komponenten/Assets implementiert und
vom fail-closed AutoAssembler validiert (`Logs/lyra-autoassembler7.log`,
Exit 0, "RESULT: PASS (all 22 modules present)").

### Generator (PDF 11/12/15/17/18)
Anatomische Hände (5 Finger + Daumen + Nägel), Füße (5 Zehen), Kopf mit
Augäpfeln/Iris, Mundhöhle (Zähne/Zunge), vollständiges Rig (Jaw, Eyes,
Finger, Thumb, Toe), **17 Blendshapes** (5 Viseme, Blink L/R, Smile, Brow,
2 Wrinkle, 4 Muscle). Export: `.blend`-Master + FBX → Prefab.

### 4K PBR-Texturen (PDF 14)
Prozedural generierte 4096×4096 Maps: Albedo (Pigmentierung), Normal (Poren-
Höhenfeld), Roughness, Metallic=0 → `Assets/Resources/Characters/Lyra/Textures/`.

### Runtime-Systeme (12 Komponenten am Prefab)
| # | Komponente | PDF |
|---|---|---|
| 1 | LyraHairPhysics (Verlet, Wind) | 2 |
| 2 | LyraClothController (PBD Bone-Grid) | 3 |
| 3 | LyraEyeMaterial (Pupillenadaptation) | 4/16 |
| 4 | LyraCharacterRuntime (Viseme/Eye/Atmung) | 4/5/6 |
| 5 | LyraLipSyncAudio (Amplituden-Analyse) | 5 |
| 8 | LyraHandIK (Finger-Curl/Grip) | 8 |
| 9 | LyraFootstepSystem (Kontakt+Audio) | 9 |
| 10 | LyraContactShadow (Fuß-Decals) | 10 |
| 7/17 | LyraWrinkleMuscleController (Correctives) | 7/17 |
| 19 | LyraLocomotionController (Speed/Lean) | 19 |
| 21 | LyraLodManager (LOD+Hysterese) | 21 |
| 22 | LyraAutoAssembler (Validator) | 22 |

## Ehrliche Einordnung

Die 22/22-PASS bestätigt die **technische Präsenz** aller Module
(Komponenten, Blendshapes, Texturen, Materialslots) — **nicht** die
visuelle Qualität. Offen bleiben:

- **Fotorealistische Qualität**: Das Modell ist ein anatomischer Blockout
  (primitive Formgebung), keine sculpted High-Poly-Topologie. 4K-Texturen
  sind prozedural (keine gescannten/sculpted Details). Haar ist Cards,
  kein Groom. Augen sind einfache Kugeln ohne Irisfaser-Shader.
- **118 Zusatztests**: NOT_RUN außer den technischen Blockout-Checks.
  Keine visuellen/Kontakt/Audio/Performance-Prüfungen durchgeführt.
- **4K-Vergleichsbilder/Videos**: Nicht erstellt.
- **Android-Build/Gerät**: BLOCKED (kein Gerät/GPU).
- **Referenzbild/Owner-Abnahme/Rechte**: Offen.
- Die Runtime-Solver sind Blockout-Versionen (vereinfachte Physikk,
  keine Collision-Proxies, keine Guide-Curve-Bindung).

Dies ist ein substanzieller technischer Integrationsstand (Generator →
Texturen → Rig → 12 Runtime-Systeme → AutoAssembler 22/22), aber kein
fotorealistischer, vollständig animierter und abgenommener Charakter.

## Qualitätspass 20.12.2026 (Materialien, Beleuchtung, 4K-Nachweise)

Umgesetzt und in Unity 4K geprüft (Prüfsuite: 30 Checks, 0 Fehler):

- **Haut**: echte Poren-/Feinrunzel-Normalmap und porengesteuerte Rauheit
  (`Tools/LyraPipeline/enhance_materials.py`), statt der zuvor praktisch
  flachen Normalmap (std 0.002 → 0.015).
- **Augen**: Iris auf die Lyra-Designfarbe Grün umgestellt, Sklera bereinigt,
  Glanz erhöht.
- **Haare**: strähnige Normalmap aus der gemalten Haarstruktur, Alpha in
  einzelne Strähnen aufgelöst, Karten doppelseitig exportiert.
- **Kleidung**: gewebtes Mikro-Normal auf die 4K-Stoffnormalmap.
- **Beleuchtung**: Lineare Farbwiedergabe (Projekt), Trilight-Ambient,
  prozeduraler Himmel + Echtzeit-Reflection-Probe, weiche Schatten.
- **4K-Nahaufnahmen**: Gesicht frontal/45°/Profil, Haare hinten/seitlich,
  beide Hände, Ganzkörper front/seitlich/hinten/45°, Kragen, Füße, dazu
  Expressions, Lichtszenarien und Posen.

Offene, nicht in diesem Pass lösbare Punkte: echte Haarsträhnen-Geometrie
(Groom statt Karten), gescannte Hautdetails, Oberflächen-SSS im Built-in-
Standard-Shader, High-Poly-Retopologie. Diese bleiben G4/G6-Gates und sind
keine behauptete Fotorealismus-Abnahme.

## Geometrie-Pass 20.12.2026 (hochauflösender Master)

- Der Körper wird jetzt über `Tools/LyraPipeline/subdivide_master.py` verlustfrei
  unterteilt: 19 158 -> 75 008 Vertices in Blender, 47 067 in Unity, dabei alle
  42 Shape Keys (Namen, Reihenfolge, Werte), Hautgewichte, UVs und die
  MASK-/Armature-Modifier erhalten. Unity-Prüfsuite: 30 Checks, 0 Fehler,
  41 Blendshapes, 56 Bones, Morph-Verträge weiterhin eingehalten
  (z. B. `Viseme_AA_JawOpen` max. 21,8 mm).
- Studio-Captures casten bewusst keine Schatten mehr: auf dem dichten Mesh
  aliaste die Shadowmap in den Lippen-/Nasenlochfalten zu schwarzen Rändern.
  Form kommt aus Drei-Licht-Rig + Trilight-Ambient.
- Kleidungs-Detailierung (echte Falten/Nähte auf unterteiltem Stoff) wurde
  erprobt, aber wieder verworfen: das angewendete Garment-Subdivision schrumpft
  den Stoff in den Körper und erzeugt Durchstiche/Spitzen. Offen, nächster
  Schritt wäre eine Retopo/Neubau des Garments statt Subdivision.
- Weiterhin offen: echte Groom-Haarsträhnen, SSS im Skin-Shader, modellierte
  Augenlider/Wimpern-Geometrie.

## Skin-Shader mit SSS 20.12.2026

- `Assets/Resources/LyraSkin.shader` ("Aetherfall/LyraSkin"): Surface-Shader mit
  Wrapped Diffuse, warmem Transmission-Term im Terminator (Subsurface-Farbe,
  Power, Scale), AO auf Albedo und eigenem Spekularmodell. Materialfix schaltet
  den Skin auf diesen Shader, gleiche Property-Namen wie Standard.
- Prüfsuite weiterhin 30/30 Checks, 0 Fehler; 4K-Captures neu erzeugt.
- Offen: echte Haarsträhnen, modellierte Augenlider/Wimpern, Garment-Retopo,
  Schattenkorrektur bei aktivierten Cast-Shadows.
