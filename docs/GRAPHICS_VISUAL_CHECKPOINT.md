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

The software-rendered Unity Play Mode captured twelve 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `first-person-viewmodel.png` | `60b63535d0b5b871edc4a57c19f43fdfd01b8dbc489356a3e005373a4244715e` |
| `ground-weather-dry.png` | `02b4bdb8514096d0ac1eb6a395bef7956fe457980ee1ac7b2193eddc8a1f92b2` |
| `ground-weather-wet.png` | `6febef8681bf52d2bb06983f0dedae6cb6ffdb84e5f09dfca40803ea77d86179` |
| `water-calm-wind.png` | `ee71dabe12f0b4f5c2d5efd7393a52c7f5fbca73d3a80397c9a7b348ba257df1` |
| `water-storm-wind.png` | `61b0fb86ccc09a584f092ba0bab058f8aad56ddce03643792dc52d49810850ed` |
| `buggy-closeup.png` | `dc42aa7b998e11df9de30a16e5e28f9051c272459b5c081f00af279cb8677f6d` |
| `sector-landscape.png` | `62a6879355df53a690b8769c8a8d683a8bcee1aed5fc6550f927104a9e2fdc98` |
| `synthetic-guardian.png` | `44942be0be99c3e2b7117f597236ec6c3a43f2d0031f378a949751e460aac102` |
| `synthetic-guardian-closeup.png` | `2d10295f168583dc8fe5a8a1e47f3522f481329e965df7112e859282e883c424` |
| `night-world.png` | `69dee362eb6b1c6bdc1f915d4738d9e910cc439323b94b59d2bb178e34541169` |
| `night-sky-live-weather.png` | `4c28996d31a5bfb937ae4ebb3e88961495fd27498aa209d6dcf9732cc8b4a33a` |
| `night-sky.png` | `020ea516762b36e1278c965d2745f4c7fde3cbf25a8d191af06dae8cefe495af` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, live-weather night scene, clear night sky, and synthetic guardian under Linux software OpenGL; they are not mockups. Controlled dry/wet terrain captures changed `95,100` pixels; calm/storm water captures changed `560,831` pixels, with mean absolute RGB difference `12.81`. The ground and wind globals were restored after their comparisons. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Water waves and underwater terrain remain visibly stylized; the rest of the world also has large flat areas and simple models. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward; live storm-night visibility still lacks device acceptance. Unity's `ScreenCapture` does not provide the HUD image in batch mode. The normal Editor cannot create its window under this server's Xvfb backend (`Selected window backend: (null)`), so HUD pixels and its physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- The prior Unity `6000.3.31f1` Android build service completed successfully before the current viewmodel changes. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity software Play Mode completed after the viewmodel, terrain-weather, and sky changes; live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon direction alignments `-1.000/0.000/1.000`, lunar illumination values, and moon-camera alignment `1.0000`. No C# or shader compiler errors were present; Unity Editor QuickSearch emitted an unrelated `ArgumentOutOfRangeException` during startup.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.