# Weapon Photorealism V4 — Status and open gates

Branch: `review/weapon-photorealism-20261219`

## Delivered and verified

- **Geometry/UV rebuild (all five weapons).** Mesh counts 87/104/76/108/55,
  no UV overlaps; vertex/polygon counts unchanged versus the previous stand.
- **4K PBR atlas pipeline.** 35 lossless 4K maps per the full set of five
  weapons (albedo, normal, roughness, metallic, AO, albedo_ao, metallicgloss)
  in `Assets/Resources/Weapons/Atlases/`, with Unity import flags, normal
  maps, channel packing, hashes and linear AO multiplication verified by
  `Tools/verify_weapon_atlases.py`.
- **Baked Blender masters.** Five `.blend` masters with atlas materials in
  `art/weapon-photorealism/blender/baked/`.
- **Unity visual regression.** `Logs/weapon-v4-unity-visual-regression-final.log`:
  import, compilation, atlases, repeated `Enhance`, hatch anchors, reload
  motion and fire/shell effects.
- **Unity gameplay regression (PlayMode).** `Logs/weapon-v4-unity-gameplay-final.log`
  and `Logs/weapon-v4-unity-gameplay-handfix.log`: real `Fire()`/`Reload()`
  sequences for all five weapons, ammo consumption, reload transfer, captures
  and hand measurements. Evidence JSON under `build/weapon-gameplay-v4-final/`
  and `build/weapon-gameplay-v4-handfix/`.
- **Hand/grip alignment.** `WeaponVisualRuntime` re-anchors the articulated
  hand to each detailed model's "Ergonomic rounded grip" renderer;
  `handDistance=0.1100` for all five weapons (previously 0.26–0.31 with
  floating fingers). Verified visually in the gameplay captures.
- **Matched-camera 4K comparisons.** 15 native 3840×2160 Blender Cycles
  renders (`sources/blender/`), 15 matching Unity captures
  (`sources/unity/`) at identical camera targets/distances, and 15
  side-by-side 7680×2160 comparison images in
  `docs/weapon-photorealism/v4/comparisons-4k/`, cross-verified by
  `Tools/compose_weapon_comparisons.py`.
- **Comparison lighting parity.** Unity comparison lights raised (key 3.2,
  fill 1.6, rim 2.1, top 0.9; ambient 0.11/0.13/0.16) so Unity sources match
  the brightness of the Blender AgX studio renders.

## Open gates (not approved)

- **Android build / target-device / FPS.** Not executable in this environment:
  no connected Android device and no GPU. `BuildFromCI` was deliberately not
  run (it deletes the APK and validates the voice pack). Platform-specific
  texture compression and on-device frame rate remain unverified.
- **100% photorealism / owner approval / rights clearance.** Not claimed.
  These comparisons are technical artifacts, not owner approval.
- **Remaining engine-specific differences.** Background and exact tone
  mapping (Blender AgX vs Unity) still differ between the comparison panels;
  this is cosmetic and documented, not a quality gate.
- The gameplay log contains an unrelated Unity QuickSearch
  `ArgumentOutOfRangeException` in `SearchDatabase`; there is no weapon stack
  in it.

## Reproduction

- Blender camera-match renders:
  `blender --background --python Tools/render_weapon_camera_matches.py -- --resolution 3840 --samples 32 --views hero,side,front`
- Unity matched captures (with Xvfb `:119`, graphics enabled):
  `Unity -batchmode -projectPath . -executeMethod Aetherfall.Editor.WeaponComparisonCapture.Run -force-glcore`
- Compose and verify comparisons:
  `python3 Tools/compose_weapon_comparisons.py`
- Unity gameplay regression:
  `Unity -batchmode -projectPath . -executeMethod Aetherfall.Editor.WeaponGameplayRegressionChecks.Run -force-glcore`
