# Graphics implementation and visual checkpoint

**Status: incomplete; not a final graphics acceptance.** The current renderer remains a stylized procedural game, and broad classes of scenery and characters are still visibly low-poly. No claim is made that the requested photo-realistic quality or device acceptance has been achieved.

## Implemented in this pass

- Replaced eligible small hard-surface cubes with a shared, beveled mesh; oversized floors and highly elongated elements keep their original silhouettes and physics colliders.
- Added a profile-shaped buggy chassis, reusable treaded tire mesh, segmented synthetic-guardian torso/helmet/limbs, and surface classes for rubber and fabric. Existing collision geometry, vehicle handling, story objects, and mission routes are unchanged.
- Added a camera-local armored firing forearm and segmented glove around the weapon grip; the live capture guard now rejects a missing or incomplete hand hierarchy. The hand remains stylized and is not accepted as a realistic human-model replacement.
- Corrected the solar path to pass below the horizon at night, added a saved-time-driven lunar phase and matching orbital direction with a weather-sensitive moon disc, and added live noon/midnight/full-quarter-new assertions to the capture path.
- Connected regional storm strength to ground wetness and water waves, foam, reflection response, and depth opacity; fixed water shoreline clipping to use the same signed shore-distance field used for wet-cell selection.
- Added five-zone grass palettes, blade heights and coverage in the existing combined meadow patch mesh; the renderer keeps one mesh per patch and does not add collision objects.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured thirteen 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `ee53d847179b4648a9b59aa6ce5ae2edd954efd46e0d9812b1bc239549266092` |
| `first-person-viewmodel.png` | `92b23da1b02c95d6d3b37700693c95850ed2c1879dcc7e8672ce184ad8795414` |
| `ground-weather-dry.png` | `fc589ce7ffd89e9e6fa2f866e9238bff3515b7a241121548151a6d8a5aa3e37b` |
| `ground-weather-wet.png` | `3638038bc42fd73ef512cec218fab96ea25c3c86c70245df8d31965ada96f153` |
| `meadow-closeup.png` | `bf53868fd451ace6972176177d6d6cd223c22cd7cc84a60a9214613e4a2d0897` |
| `night-sky-live-weather.png` | `012bd75ffed5cc440ef4ea0260b24b745335d2871cc7359885b9334a8af20320` |
| `night-sky.png` | `1f7e76b16d82256094d887d2fce65b9c2e8ffa172a0fe7656652c5b24ada73cd` |
| `night-world.png` | `e7e5ec940354c1834de29b78c3faf68598ee2f0b7a4425a29c10d27456f858c9` |
| `sector-landscape.png` | `12b0a76936eb4ec88aededb4f1c482698d6a93f694d3d13b055e113d25f647dc` |
| `synthetic-guardian-closeup.png` | `6ac054ade625fbe38d62ec0011c6d4788610c64f95c8df1d30094d59b312ae7e` |
| `synthetic-guardian.png` | `0d1cab43667fa465f3d6384f1f8c74ee4123f5fc9effea7b4074806793f3fb9c` |
| `water-calm-wind.png` | `15b6b700b6fb1402b68b0295c30d33483fd4f6cb81fa98664c26d59032a4dfc8` |
| `water-storm-wind.png` | `3b976927e63de87ab6ed474afea0c12b797a39e0dcd5132b383df7f6df6ca258` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, live-weather night scene, clear night sky, and synthetic guardian under Linux software OpenGL; they are not mockups. Controlled dry/wet terrain captures changed `96,492` pixels with mean absolute RGB difference `1.113`; calm/storm water captures changed `622,609` pixels with mean absolute RGB difference `8.468`. The ground and wind globals were restored after their comparisons. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. The grass closeup has a dense `14,166`-vertex patch but remains stylized and incomplete; water still has stylized shallow-bottom coloration and waves. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward; live storm-night visibility still lacks device acceptance. Unity's `ScreenCapture` does not provide the HUD image in batch mode. The normal Editor cannot create its window under this server's Xvfb backend (`Selected window backend: (null)`), so HUD pixels and its physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- The prior Unity `6000.3.31f1` Android build service completed successfully before the current viewmodel changes. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity software Play Mode completed after the viewmodel, terrain, water, meadow, and sky changes; live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, night ambient error `0.002`, and a water shader with no import errors. No C# or shader compiler errors were present; Unity Editor QuickSearch emitted an unrelated `ArgumentOutOfRangeException` during startup.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.