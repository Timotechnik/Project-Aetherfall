# Lyra — Status 20.12.2026 (Issues #26–#30)

Branch: `review/lyra-photorealism-20261220` (von `review/weapon-photorealism-20261219` @ 8eed63d).
Main unverändert. Keine automatischen Merges.

## Umgesetzt (technisch verifiziert)

- **P0 Profil & Inventar.** `art/character-photorealism/lyra/lyra-profile.json`
  (versionierter Seed-fester Profilstand aus `StoryActorDesign.For("Lyra")`:
  teal/petrol Kleidung, warme Haut, dunkelbraunes Haar, grüne Iris,
  Stature .98, Build .92, HairStyle 1, Equipment 2) und
  `asset-inventory.json` (Referenzbild: MISSING; keine externen Assets;
  gesamte Geometrie prozeduraler Originalarbeit; bestehende Voice nur).
- **P1 Blockout-Generator.** `Tools/build_lyra_blender.py` — deterministischer
  Blender-Generator: metrischer Basis-Körper (verbundene Mesh-Teile),
  humanoides Skelett (Root→Hips→Spine→Chest→Neck→Head + Arme/Beine),
  Auto-Skinning. Exportiert editierbaren `.blend`-Master
  (`art/character-photorealism/lyra/Lyra_blockout.blend`) und Unity-FBX
  (`Assets/Resources/Characters/Lyra/Lyra.fbx`). Ausdrücklich ein
  Blockout-Autoren-Ausgangspunkt, **nicht** fotorealistisch.
- **P5 Integrationspfad.** `StoryActor.Create` lädt für Lyra bevorzugt
  `Resources/Characters/Lyra/LyraPrefab`; fehlt das Prefab, wird eine
  diagnostische Warnung protokolliert (kein stiller Erfolg) und auf den
  primitiven Blockout zurückgefallen. Andere Rollen unverändert.
  `LyraStoryActorAdapter` stellt die bestehende
  `StoryActorPerformance`-Schnittstelle (Initialize/Perform/SetEmotion/
  ResetPose) für das skinned Prefab bereit. `LyraPrefabBuilder` baut das
  Prefab aus der FBX (Editor-Tool, fail-closed).
- **Technische Blockout-Regression.** `LyraRegressionChecks` (Editor):
  FBX-Import, Prefab, Animator, Skinning/Bone-Bindings, Profil-Seed —
  alle PASS (`Logs/lyra-regression2.log`, Exit 0).
- **Testmatrix.** `docs/character-photorealism/lyra/test-matrix.md` listet
  alle **118 definierten Zusatzfälle** mit Status NOT_RUN.

## Offen (NICHT erfüllt, ehrlich dokumentiert)

- **Fotorealistische Qualität (P1/P2):** Das aktuelle Modell ist ein
  primitives Blockout. Echte Anatomie/Topologie, Retopologie, 4K-PBR-Haut/
  Augen/Haar/Kleidung, Haar-Groom, SSS — alles ausstehend. Kein
  Fotorealismus Anspruch.
- **Animation/Mimik/Lipsync (P3/P4):** Keine authored Clips, kein Foot IK,
  keine Blendshapes/Viseme-Mapping. Adapter ist ein Stub.
- **118 Zusatztests:** Alle NOT_RUN außer den few technischen Blockout-
  Checks oben. Keine visuelle, Kontakt-, Audio- oder Performance-Prüfung
  durchgeführt.
- **4K-Vergleichsbilder/Videos (P6):** Nicht erstellt (kein finales Modell).
- **Android-Build/Gerät (P7):** Nicht durchführbar — kein Android-Gerät,
  keine GPU in dieser Umgebung. BLOCKED.
- **Referenzbild/Owner-Abnahme/Rechte (G0/G6):** Referenzbild fehlt;
  visuelle Owner-Freigabe nicht ersetzbar durch technische Tests.
- **AutoAssembler (Teile 13–22):** Nicht implementiert.

## Einordnung

Dies ist der erste funktionierende Integrationsblock (Profil → Generator →
FBX → Prefab → StoryActor-Anbindung → technische Regression). Er ersetzt
keine der geforderten fotorealistischen, animierten und geprüften
Umsetzung. Der verbleibende Umfang (hochwertige Modellierung, 4K-PBR,
Rig/Animation/Mimik, 118 Prüfungen, 4K-Vergleiche/Videos, Android) ist
ein Mehr-Personen-/Mehr-Wochen-Projekt und in dieser Session nicht
abgeschlossen. Keine falschen Fertigmeldungen.
