# Graphics implementation and visual checkpoint

**Status: incomplete; not a final graphics acceptance.** The current renderer remains a stylized procedural game, and broad classes of scenery and characters are still visibly low-poly. No claim is made that the requested photo-realistic quality or device acceptance has been achieved.

## Implemented in this pass

- Replaced eligible small hard-surface cubes with a shared, beveled mesh; oversized floors and highly elongated elements keep their original silhouettes and physics colliders.
- Added a profile-shaped buggy chassis, reusable treaded tire mesh, segmented synthetic-guardian torso/helmet/limbs, and surface classes for rubber and fabric. Existing collision geometry, vehicle handling, story objects, and mission routes are unchanged.
- Added a camera-local armored firing forearm and segmented glove around the weapon grip; the live capture guard now rejects a missing or incomplete hand hierarchy. The hand remains stylized and is not accepted as a realistic human-model replacement.
- Corrected the solar path to pass below the horizon at night, added a saved-time-driven lunar phase and matching orbital direction with a weather-sensitive moon disc, and added live noon/midnight/full-quarter-new assertions to the capture path.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank.

## Actual rendered evidence

The software-rendered Unity Play Mode captured eight 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `first-person-viewmodel.png` | `2e1fb52bc5eca3f3304816982249d7ff521b2cdc3b07c12dd96d6b5981ccc461` |
| `ground-weather-dry.png` | `ed8eb3bcc7f2027cbd7b7567e00290bf77d525df75855655ad86a12a499ae972` |
| `ground-weather-wet.png` | `06f4bca84fa03b1f5cc65dc8b6b9c2820346ac381b4bd0bf5c6e4514e55b5718` |
| `buggy-closeup.png` | `f4587de42c5bccf30c00ca66c0bfa9fc2f4c49a3f7bf97dafb09793c4605304b` |
| `sector-landscape.png` | `fe15c08a44cfd5d54cb85edb7bacbdbac3e2e533bc3efa844631e7dc10c0829c` |
| `synthetic-guardian.png` | `07bed1e59602ea76d4e9f3e9c044322140599b2122a8d1e219736870f830166f` |
| `synthetic-guardian-closeup.png` | `6f5ccd3ca9e0376a2c8c77a932bc24b7806fa5a7f67ef94680ad7eb8304ec099` |
| `night-sky.png` | `0dfc677c3e39ae61eba5d671f08563ec38d8740ab117a06bae83f9c319be8a36` |

The images show actual generated terrain, buildings, the vehicle, weapon viewmodel, night sky, and synthetic guardian under Linux software OpenGL; they are not mockups. The controlled dry/wet captures changed 95,182 pixels, with mean absolute RGB difference `1.326` over the full frame and `10.97` in the visible terrain band; the ground global value was restored after capture. They also show that the world still has large flat areas, visibly simple structures, and stylized models. The night-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward; live storm-night visibility is therefore not fully visually accepted. Unity's `ScreenCapture` does not provide the HUD image in batch mode. The normal Editor cannot create its window under this server's Xvfb backend (`Selected window backend: (null)`), so HUD pixels and its physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- The prior Unity `6000.3.31f1` Android build service completed successfully before the current viewmodel changes. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity software Play Mode completed after the viewmodel, terrain-weather, and sky changes; live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon direction alignments `-1.000/0.000/1.000`, lunar illumination values, and moon-camera alignment `1.0000`. No C# or shader compiler errors were present; Unity Editor QuickSearch emitted an unrelated `ArgumentOutOfRangeException` during startup.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.