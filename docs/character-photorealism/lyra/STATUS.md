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

## Feinheiten-Pass 20.12.2026 (Haare, Lider, Wimpern, Garment-Retopo, Schatten)

Ausgangspunkt Commit `c93f4af`, Branch `review/lyra-photorealism-20261220`.
Umgesetzt mit neuen Pipeline-Stufen (`refine_hair.py`, `refine_face.py`,
`retopo_garment.py`) auf dem hochauflösenden Master:

- **Geometrische Haare**: Die Haar-Karten der langen Strähnen sind durch echte
  Strang-Röhrengeometrie ersetzt (497 Strähnen, 203 952 Blender-Vertices,
  349 441 nach Unity-Import). Die Stränge folgen dem Verlauf der ursprünglichen
  Karten (Dijkstra über die Karteninseln, laterale Streuung über die
  Kartenbreite), mit Taper, Welligkeit und per-Vertex-UVs. Die Skalp-Kappe
  bleibt als Basis erhalten, damit die Kopfhaut zwischen den Strähnen bedeckt
  ist. Knochengewichtung (Head/Neck/spine_03) wurde vom nächsten
  Original-Kartenvertex übernommen; Haarbone und Hair-Physics unverändert.
- **Augenlider**: Die Augenöffnung wird per Front-Raycast aus dem Kopfmesh
  extrahiert. Darauf liegen ein gerundeter Lidrand-Tubus (Ober- und Unterlid)
  und eine projizierte Oberlidfalte (`Lyra.eyelids01`, 2 844 Vertices,
  Hautmaterial). Das Objekt besitzt `Blink_Left`/`Blink_Right`-Shape-Keys, die
  aus den Blink-Deltas des nächsten Körpervertices erzeugt sind.
- **Wimpern**: Alpha-Karten durch geometrische, gekrümmte und verjüngte
  Wimpern-Röhren ersetzt (`Lyra.eyelashes01`, 5 040 Vertices), ebenfalls mit
  Blink-Shape-Keys.
- **Runtime**: `LyraCharacterRuntime` sammelt alle SkinnedMeshRenderer mit
  Blink-Shapes und treibt sie gemeinsam; der Körper bleibt primäre
  Expressions-Skin. `ResetPose` öffnet auch die Lider/Wimpern.
- **Kleidungs-Retopologie**: Quadriflow auf der geglätteten Kleidung
  (8 472 -> 6 755 Quads), danach Shrinkwrap auf die ursprüngliche Silhouette,
  UV- und Gewichts-Transfer vom Original bzw. Körper, Neu-Bindung ans Rig.
  Kollisionsprüfung: 0 Durchstiche, minimale Distanz 5,5 mm zum Körper (vorher
  1 Vertex negativ).
- **Schatten**: Key-Light mit weichen Echtzeit-Schatten statt deaktiviert;
  Bias 0,02 / Normal-Bias 0,15 / Shadow-Near 0,1, für die 4K-Aufnahmen VeryHigh
  Shadow-Resolution. Die Qualitätseinstellungen werden nach den Captures wieder
  zurückgesetzt und nicht ins Gameplay übernommen. Keine schwarzen
  Schattenränder an Lippen/Nasenlöchern in den erneuten 4K-Captures.

## Verifikation nach dem Feinheiten-Pass

- `LyraFullVerificationSuite`: **35 PASS, 0 FAIL** (`FULL_SUITE_PASS`), inkl.
  neuer Prüfungen `HAIR_STRANDS`, `EYELIDS_MODELED`, `LASHES_GEOMETRIC`,
  `GARMENT_RETOPO`, `SHADOWS_KEY`; Lifecycle in `MainWorld.unity`,
  Viseme/Emotion und 4K-Captures erneut ausgeführt.
- `LyraRegressionChecks`: `BLOCKOUT_REGRESSION_PASS`.
- `LyraAutoAssembler`: `RESULT: PASS (all 22 modules present)`.
- Export: 56 Bones, Shape-Keys unverändert, Helper-frei.

Weiterhin offen (keine Abnahme): echte Groom-Guides/Clumping, gescannte
Hautdetails, High-Poly-Retopo des Körpers, Android-Gerätetest,
Referenzbild-/Owner-Abnahme und Rechteklärung.

## Qualitätsüberarbeitung 21.12.2026 (Haar, Gesicht, Kleidung, Licht)

Ausgangspunkt Commit `1ee31ef`. Ziel war nicht mehr Polygon- oder
Texturauflösung, sondern sichtbare Qualitätsmängel: Haaransatz und Dichte,
Gesichtsdetails, Kleidungsfalten, Beleuchtung.

- **Haare**: 1 291 Strähnen (lang + Skalp-Unterlage), 272 721 Vertices in
  Blender, 475 210 nach Unity-Import. Die Skalp-Kappe bleibt als Basis
  erhalten (kein kahler Oberkopf), ist leicht nach innen gesetzt und über
  Vertex-Farb-Alpha mattiert. Der Haaransatz wird durch kurze, am
  Kopfoberflächen-BVH entlanggeführte Härchen gebildet statt durch eine harte
  Kartenkante. Neuer anisotroper Hair-Shader `Assets/Resources/LyraHair.shader`
  (Kajiya-Kay, zwei verschobene Specular-Loben, Backscatter); die
  Strangrichtung steckt in Vertex-Farb-RGB und wird im Shader in Weltraum
  transformiert.
- **Augenbrauen**: Kartenmaterial durch geometrische Brauenhärchen ersetzt
  (`Lyra.eyebrow001`, 7 560 Vertices), Richtung entlang der Brauenachse mit
  tapernder Länge; Shape-Keys `Blink_Left`, `Blink_Right`, `Brow_Raise`.
  `LyraCharacterRuntime` spiegelt `Brow_Raise` auf die Sekundärmeshes.
- **Augen**: Iris im 4K-Albedo sauber neu aufgebaut (radialer Verlauf,
  feine Streifen, Limbusring, Pupille) statt der verrauschten Quellstruktur;
  Sklera entfärbt/aufgehellt.
- **Haut**: pigmentiertes 4K-Albedo (niederfrequente Flecken, vaskuläre
  Variation, sparsame Sommersprossen, vertiefte Lippenröte) und feuchtere
  Lippen im Roughness-Pack. Skin-Shader überarbeitet: Fresnel-Specular statt
  voller Lichtfarbe, terminator-begrenzte Subsurface-Transmission,
  energieerhaltender Wrapped-Diffuse – keine weißen Ausblühungen mehr.
- **Kleidung**: Quadriflow-Retopo plus geometrische Falten (mehroktaviges
  Rauschfeld, konzentriert an Taille, Ellbogen, Achsel, Knien, Saum) und
  eingenähte Nahtwülste entlang der Randschleifen (Kragen, Ärmel, Saum).
  708 Nahtfaces; Kollisionsprüfung danach 0 Durchstiche, min. 5,5 mm Abstand.
- **Licht/MainWorld**: Die MainWorld-Aufnahme nutzt dieselbe Drei-Punkt-Rig,
  Trilight-Ambient und Reflection Probe wie das Studio (vorher ein einzelner
  Sonnenlicht-Ersatz). Key-Licht 1,3 statt 1,6. Keine schwarzen
  Schattenartefakte, keine Überbelichtung an Händen/Gesicht in den neuen 4K-
  Aufnahmen.
- **Hände**: `LyraHandIK` multipliziert die Krümmung jetzt mit der
  Ruherotation (vorher wurde die X-Rotation der Fingerglieder auf 0
  überschrieben) und startet mit einer entspannten Grundkrümmung (0,15); die
  4K-Aufnahmen nutzen dieselbe entspannte Fingerstellung statt der gespreizten
  Kralle.

## Verifikation der Qualitätsüberarbeitung

- `LyraFullVerificationSuite`: **35 PASS, 0 FAIL** (`FULL_SUITE_PASS`) auf dem
  finalen Stand; 4K-Vergleichsbilder neu erzeugt.
- `LyraRegressionChecks`: `BLOCKOUT_REGRESSION_PASS`.
- `LyraAutoAssembler`: `RESULT: PASS (all 22 modules present)`.
- Identität/Rig: 56 Bones, 41 Blendshapes, Subsurface- und Shape-Key-Contract
  unverändert.

Ehrliche Grenzen: Die Haare bleiben eine Strang-Röhren-Annäherung ohne echte
Groom-Guides/Clumping; die Gesichtsanatomie stammt aus der MPFB-Identität; die
Händanatomie ist durch das Basismesh begrenzt; die MainWorld-Aufnahme zeigt die
echte Szene mit angeglichener Beleuchtung, aber die Spielweltgeometrie wird zur
Laufzeit generiert. Android-Gerätetest, Owner-/Referenzabnahme und
Rechteklärung bleiben offen.

## Kleidungs-/Hosenreparatur (nach `e869138`)

- **Retopo-Dichte**: Quadriflow-Ziel von 8 000 auf 28 000 Faces erhöht
  (Ergebnis 24 440 Faces, Unity 70 625 Verts). Der GARMENT_RETOPO-Check wurde
  entsprechend auf < 150 000 Verts erweitert (Qualität vor Leistung).
- **Ursache der sichtbaren Hose-Lappen gefunden**: Beim Weight-Transfer wurde
  das maskierte Körpermesh als Quelle genutzt. Unter der Kleidung ist der
  Torso aber weggeschnitten, sodass Hüft- und Beingeometrie die Gewichte von
  Hand/Unterarm bekam und beim Hängen der Arme als dünner blauer Lappen
  herausgezogen wurde. Der Transfer läuft jetzt bei deaktivierten Armature- und
  Masken-Modifikatoren in Restpose; danach werden 232 Cross-Limb-Einflüsse
  bereinigt, 0 Fallbacks.
- **Säume**: Die Seam-Welts beziehen Gewicht und UV jetzt direkt vom jeweiligen
  Randvertex statt vom nächstgelegenen Garmentvertex; Randschleifen werden vor
  der Nahtbildung geglättet und nur aus echten Randkanten aufgebaut.
- **Clearance**: Geglättete Verschiebung (Diffusion über Nachbarringe, Schritt-
  limit) statt Einzelvertex-Spikes; Zielabstand 11 mm (Kragen 12 mm),
  Body-Poke-Reparatur bidirektional. Ergebnis: 0 Durchstiche, min. 10,7 mm.
- **Verifikation**: `FULL_SUITE_PASS` mit tatsächlichen 4K-Aufnahmen; die
  Debug-Aufnahmen mit/ohne Körper bzw. Kleidung bestätigen, dass Lappen und
  orange Durchstich-Flecken verschwunden sind.

Grenzen: Das MPFB-Basismesh bleibt anatomisch limitiert; die Hose ist mit
24k Faces deutlich besser, aber noch weit von Film-/Scan-Qualität entfernt.

## Brauen-/Artefakt-Nachpass

- Geometrische Brauen auf 900 Härchen je Seite verdichtet und feiner
  tapert; Brauenmaterial nutzt jetzt die Haarstrang-Textur ohne Cutout mit
  dunklerer Tönung statt der transparenten Brauenkarte.
- Veraltete `Lyra.seams`-Objekte werden vor der Nahtbildung entfernt.
- `.blend`-Artefakte werden komprimiert gespeichert (GitHub-Limit 100 MB).
- Verifiziert: `FULL_SUITE_PASS`. Ehrliche Grenze: Die Brauen wirken in 4K
  weiterhin strichartig; echtes Haar-Feeling benötigt Karten/Groom-Guides
  statt Röhrchen, die mit den vorhandenen Offline-Assets nicht erzeugbar sind.

## Issue #32 – Ersatzauftrag: Fortschritt

- **Punkt 1 erledigt**: `compress=True` saß in 10 Skripten fälschlich in
  `os.path.abspath(...)` und ist jetzt korrekt ein Argument von
  `bpy.ops.wm.save_as_mainfile`. Die Kette ab `base_refined.blend` wurde frisch
  ausgeführt (refine_face → retopo → detail → clearance → export) und
  `validate_master` besteht mit 0 Fehlern.
- **Stage 1 (Vollstart)**: `create_base` läuft durch, kann aber Haar,
  Kleidung, Zähne und Augen nicht erzeugen, weil die MPFB-Asset-Pakete unter
  `/tmp/mpfb/system_assets` auf dieser Maschine fehlen. Ein kompletter Neuaufbau
  ab Null ist daher aktuell nicht möglich; die vorhandenen Artefakte sind die
  Arbeitsgrundlage.
- **Anatomie-Generator**: Bei der Landmarkenanalyse zeigte sich, dass die
  Körper-Basisgeometrie (max. z ≈ 1,67) nicht dem evaluierten Charakter
  (Augen z ≈ 2,04) entspricht – MPFB-Identitäts-Shape-Keys skalieren/verformen
  den Basis-Käfig erheblich. Ein anatomischer Generator muss deshalb auf dem
  evaluierten Mesh arbeiten und den kompletten Shape-Key-Stack konsistent
  neu aufbauen; das ist der nächste Konstruktionsschritt.
- **Anatomischer Generator (erste Stufe)**: `Tools/LyraPipeline/anatomy_lib.py`
  arbeitet auf dem evaluierten Mesh (Shape Keys aktiv, Masken/Armature
  deaktiviert) und schreibt die Verschiebung kohärent in Basis und alle 41
  Shape Keys, sodass Mimik und Animation exakt erhalten bleiben.
  `refine_anatomy.py` formt Stirnwulst, Orbita, Jochbein, Nasenrücken/-flügel,
  Philtrum, Lippen, Kinn, Kiefer und Schlüsselbein mit 0,6–1,2 mm.
  `FULL_SUITE_PASS`, `validate_master` 0 Fehler.
- **Groom-Haarlinie**: Vorderhaarsträhnen wachsen nur noch einen Schritt (feine
  Baby Hairs statt langer Stacheln über der Stirn). `FULL_SUITE_PASS`.
- **Groom-Clumping**: `_clump` zieht Strähnen zum nächstgelegenen Führungsstrang,
  gewichtet vom Ansatz (0) zur Spitze (0,35) – natürlich gebündelte Spitzen.
  `FULL_SUITE_PASS`.
- **Augen**: Anatomischer Hornhaut-Bulge über Iris/Pupille (1,2 mm, kosinus-
  abhängiger Falloff), auf Basis und Shape Keys geschrieben. `FULL_SUITE_PASS`.
- **Brauen als Karten**: `_ribbon` erzeugt flache Haarstreifen mit nach außen
  gerichteter Oberflächennormale statt dunkel schattierender Dreiecksröhrchen.
  `FULL_SUITE_PASS`.
- **Haut-Mikronormalen**: prozedurale, kachelbare Poren-Detailnormalmap
  (`lyra_skin_micronormal.png`) über `_DetailNormalMap` (Skalierung 0,6) am
  Hautmaterial. `FULL_SUITE_PASS`.
- **Hornhaut/Tränenfilm (erste Stufe)**: Eigener Shader `Lyra/Cornea`
  (Fresnel + Blinn-Phong-Specular, additive Transparenz) und eine transparente
  Hornhautschale `Lyra.cornea` über Iris/Pupille, gewichtet auf Eye.Left/Right,
  gemappt auf `Lyra_Cornea_MPFB`. `FULL_SUITE_PASS`, Export objects=11.
- **Lidrandmeniskus**: `Lyra.meniscus` als dünner Nassstreifen knapp innerhalb
  der Lidkante, mit Körpergewichten und Blink-Shape-Keys vom Lidrand
  (deformiert korrekt bei Lidschluss), eigenes Material `Lyra_Meniscus_MPFB`
  auf Basis des Cornea-Shaders. `FULL_SUITE_PASS`, Export objects=12.
- **Stichgeometrie**: `_add_stitches` legt gestrichelte Fadenstiche entlang der
  Nahtschleifen auf die Stoffoberfläche (Normalen-Offset, Körpergewichte,
  UVs). Eigenes Rendererobjekt `Lyra.stitches` mit Material
  `Lyra_Stitches_MPFB` (dunkler Faden), damit der Materialindex in Unity
  erhalten bleibt. 2232 Stich-Faces. `FULL_SUITE_PASS`, Export objects=13.
- **Haarvolumen**: Strähnenabstand zur Kopfhaut auf 3–5,5 mm erhöht (vorher
  1,5–3,5 mm) – mehr Volumen und Trennung statt flächiger Kappe.
  `FULL_SUITE_PASS`.
- **Hautrelief**: Normalmap-Stärke der Haut von 0,55 auf 0,85 erhöht –
  weniger wächsern, mehr Oberflächenstruktur. `FULL_SUITE_PASS`.
- **Hände (Zwischenstand)**: `hand_ops` setzt Knöchel-/Gelenkfelder an allen
  Finger- und Daumen-Bones (9 mm Radius, 0,7 mm); 7737 verschobene Verts.
  `FULL_SUITE_PASS`. Nagelplatten, Nagelfalz, Artefakt an der Fingerkuppe und
  Greif-/Waffenposen bleiben offen.
- **Fingernägel**: `Lyra.nails` – Nagelplatten je distalem Phalanx auf die
  Fingerkuppe projiziert (Dorsalseite aus der Gelenkbeugung abgeleitet), mit
  Körpergewichten, Material `Lyra_Nails_MPFB`. `FULL_SUITE_PASS`, objects=14.
  Rötliche Kuppenartefakte und Greif-/Waffenposen bleiben offen.
- **Normalen-Audit (Fingerkuppen/ganzer Körper)**: globales
  `normals_make_consistent` beschädigte den Unity-FBX-Import (BODY_MESH
  fehlte) trotz identischer UV-/Shape-Key-/Weight-Digests → verworfen.
  Evaluierte Körpergeometrie (Masks aus): 73944 Faces, 0 gegenüber
  `recalc_face_normals` abweichende Flächen (alle Meshes geprüft).
- **Fingerkuppen-Rotartefakt (SSS)**: Ursache war der SSS-Term in
  `Assets/Resources/LyraSkin.shader` (Transmission auch auf voll
  rückbeleuchteten/beschatteten Flächen). Fix: Transmission auf schmales
  Terminator-Band begrenzt (`abs(NdotL)`, gedämpfter Backlight-Anteil).
  4K-Vergleich (identischer Hand-Closeup-Crop, gleicher Shader nur
  SSS-Skala umgeschaltet): SSS an 130997 rote Pixel, SSS aus 1648; nach
  Fix 649 im selben Crop (vorher 24230). `FULL_SUITE_PASS`.
- **Hand-Feindetails & Greifposen**: `anatomy_lib.py` unterstützt jetzt
  orientierte Ellipsoide und Ring-Falloffs; `refine_anatomy.py` läuft vor
  `refine_face.py`, damit Nagelplatten auf dem Nagelfalz sitzen. Neue Felder
  aus den echten Finger-/Daumen-Bones: Nagelfalz, Eponychium, Fingergelenk-
  Falten/Pads, MCP-Falz, Extensorsehnen, Thenar-Polster (8188 verschobene
  Verts, 42 Shape Keys). `validate_master` 0 Fehler; Export 14 Objekte/56
  Bones. `validate_grip.py` prüft Relaxed/Fist/Grip: Nagel-Signed-Clearance
  0,23–0,40 mm (Faust minimal -0,18 mm Kontakt), `GRIP_VALIDATION_PASS`.
  Unity-Suite ergänzt um 4K-Aufnahmen `Lyra_pose_grip_4k.png` und
  `Lyra_pose_weapon_grip_4k.png` plus Checks `GRIP_FINGER_FLEXION` (78,0°)
  und `GRIP_NAILS_FOLLOW` (Rest 1,299 m / Grip 1,285 m), `FULL_SUITE_PASS`.
- **Reproduzierbarer Neubau**: Die committeten Zwischen-`.blend` (`base_skinned`
  bis `base_refined_retopo`) waren gegenüber `build.sh` veraltet. Kette ab
  `base.blend` frisch durchgebaut, Digests von `base_renamed`/`base_face`
  stimmen exakt, neue Artefakte übernommen (`EXPORT_FBX_DONE
  objects=14 bones=56`); `validate_master` 0 Fehler, `GRIP_VALIDATION_PASS`,
  `FULL_SUITE_PASS`. `validate_grip.py` respektiert jetzt die Render-Masken
  (`Hide helpers` aktiv, nur `Delete.*` aus): Kleidungsdurchstiche 0 Verts in
  allen drei Posen, Nagel-Clearance 0,23–0,40 mm.
- **Reproduzierbarkeitsnachweis**: Zweiter unabhängiger Neubau ab `base.blend`
  ergibt identischen Master-Digest (`f9118abb...`, Verts/Faces/UVs/42 Shape
  Keys) und semantisch identisches FBX (`06ea1d45...`; MD5 weicht nur durch
  FBX-Export-Metadaten ab).
- **Vorher/Nachher-Handvergleich**: `comparisons-4k-mpfb/Lyra_hand_closeup_before_after.png` (links Baseline `verification-4k/before`, rechts aktuell). Rote Pixel gesamt 44022 → 7728, im Hand-Crop 24230 → 649; Crimson-Artefakte 0.
