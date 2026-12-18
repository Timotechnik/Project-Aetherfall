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

The software-rendered Unity Play Mode captured ten 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `first-person-viewmodel.png` | `ca818350cf44598800a820d83634575b4d0c5c8190c07a773b3af5834e9538b0` |
| `ground-weather-dry.png` | `ae2e7c580e4a03b88b6ee22994d77a1935829ecea3791ab2f7ae0f3579a8f161` |
| `ground-weather-wet.png` | `e37e6fbcd4e66ded6758f0bfc14d58baa3d2a3843db7395a2fb36f35bbc02dcc` |
| `buggy-closeup.png` | `6c481cc195a63a49f8aef4e9957d86c6c4230061a110a0c50f65d6ed3972339e` |
| `sector-landscape.png` | `bc80dd745429fb6947f48756f71c3ffb30173790907e8299f231d2412393e155` |
| `synthetic-guardian.png` | `dfab2f3324ac697cef0f8a169d6ddbd21d7433608486c87c18661ae42f447046` |
| `synthetic-guardian-closeup.png` | `fbb67069fc7c1499f91ce29c46849b90ff9a8027f2ff3211ab44d1e0fdf16ad4` |
| `night-world.png` | `bff9d8713391d0375f2f5b7f50944b5adf9990d130b2d98644acdb1e42db87ef` |
| `night-sky-live-weather.png` | `370fd23ef3857893a1dbe662319266db8ac2ec3ee4e09bc2456e6c1a1a64d8d9` |
| `night-sky.png` | `29535e495c064313805cac9b4762a7a4d752bea507d7867b9fcfe2665df4f71f` |

The images show actual generated terrain, buildings, the vehicle, weapon viewmodel, live-weather night scene, clear night sky, and synthetic guardian under Linux software OpenGL; they are not mockups. The controlled dry/wet captures changed 96,169 pixels, with mean absolute RGB difference `1.215` over the full frame and `10.046` in the visible terrain band; the ground global value was restored after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.879` obscures the moon while the separate clear-sky capture shows it. The images also show that the world still has large flat areas, visibly simple structures, and stylized models. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward; live storm-night visibility still lacks device acceptance. Unity's `ScreenCapture` does not provide the HUD image in batch mode. The normal Editor cannot create its window under this server's Xvfb backend (`Selected window backend: (null)`), so HUD pixels and its physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- The prior Unity `6000.3.31f1` Android build service completed successfully before the current viewmodel changes. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity software Play Mode completed after the viewmodel, terrain-weather, and sky changes; live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon direction alignments `-1.000/0.000/1.000`, lunar illumination values, and moon-camera alignment `1.0000`. No C# or shader compiler errors were present; Unity Editor QuickSearch emitted an unrelated `ArgumentOutOfRangeException` during startup.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.