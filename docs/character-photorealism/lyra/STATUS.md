# Lyra — Status 20.12.2026 (Issues #26–#30)

Branch: `review/lyra-photorealism-20261220`. Main unverändert.

## Umgesetzt und verifiziert (commit `0561932`)

### Generator v2 (`Tools/build_lyra_blender.py`, PDF 11/12/15/17/18)
- Anatomische Hände: Palm + 4 Finger (3 Segmente) + opposable Daumen + Nägel
- Anatomische Füße: Ferse/Gewölbe/Ballen + 5 Zehen
- Kopf mit Augäpfeln + Iris + Pupillen, Nase, Ohren
- Mundöffnung mit Mundhöhle: obere/untere Zahnreihe, Zahnfleisch, Zunge
- Vollständiges Rig: Root/Hips/Spine/Chest/Neck/Head, **Jaw**, **Eye.L/R**,
  Arm→Hand→**Finger0-3 (3 Segmente) + Thumb (2 Segmente)**, Bein→Foot→**Toe0-4**
- **9 Facial Blendshapes**: Viseme_AA_JawOpen, Viseme_EE_Wide, Viseme_OU_Round,
  Viseme_FV_TeethLip, Viseme_MBP_Closed, Blink_Left, Blink_Right, Smile_Cheek,
  Brow_Raise
- Export: editierbarer `.blend`-Master + Unity FBX → Prefab

### Echte Runtime (`LyraCharacterRuntime.cs`, ersetzt den Stub-Adapter)
- Blendshape-Viseme-Mapping aus bestehender `DialogueViseme`-Timeline
  (Neutral/Closed/Open/Wide/Round) — namensvalidiert, nie hart indiziert
- Audio-Amplitude treibt Kieferöffnung (AA)
- Unregelmäßiges Blinzeln über Lid-Blendshapes
- Eye-/Head-LookAt auf Gesprächsziel
- Atmung über Brust-Bone (unscaled, läuft bei timeScale=0 weiter)
- Emotionen → Smile/Brow-Blendshapes

### AutoAssembler (`LyraAutoAssembler.cs`, PDF 22)
- Typisierter 22-Kategorien-Abhängigkeitsmanifest-Validator (kein Reflection)
- **Fail-closed**: fehlende Pflichtmodule blockieren den Build, Prefab bleibt unverändert
- Aktueller Stand: **6/22 Module PASS** (11 Face, 12 Body/Rig, 15 Hands/Feet,
  16 Eyes, 18 Oral, 22 Builder), 16 Module MISSING
- Report: `docs/character-photorealism/lyra/autoassembler-report.md`

### Technische Regression (`LyraRegressionChecks.cs`)
- **24/24 Checks PASS** (`Logs/lyra-regression3.log`): FBX-Import, Prefab,
  Animator, Skinning, 9 Blendshapes, alle 5 Viseme-Namen, Rig-Bones
  (Jaw/Eyes/Finger/Thumb/Toe/Foot), Profil-Seed

## Offen (16 AutoAssembler-Module + Gates)

Runtime-Systeme noch nicht implementiert: Haarphysik (2), Stoffphysik (3),
Eye-Shader/Kamera (4), LipSync-Audioanalyse (5), Atmung/Momentum fully (6),
Hautfalten/Muskeln (7), Hand-/Finger-IK (8), Fußgeräusche/Stolpern (9),
Beleuchtung/Kontaktschatten (10), Haar-Groom (13), 4K-Haut-Shader (14),
Muskel-Deformation (17), Loco/Übergänge (19), Kleidung/Schuhe (20), LOD (21).

Weitere offene Gates: 4K-PBR-Texturen (aktuell nur Flachfarben), fotorealistische
Anatomie/Topologie (aktuell Blockout), 118 Zusatztests (NOT_RUN außer
Blockout-Checks), 4K-Vergleichsbilder/Videos, Android-Build/Gerät (BLOCKED:
kein Gerät/GPU), Referenzbild/Owner-Abnahme.

## Einordnung

Substanzieller Integrationsfortschritt: anatomisches Blockout-Modell mit
vollem Rig + Viseme-Blendshapes, echte Blendshape-gesteuerte Runtime,
fail-closed AutoAssembler. **Kein Fotorealismus-, Animations- oder
Abnahmeanspruch.** Der verbleibende Umfang ist ein Mehr-Wochen-Projekt.
