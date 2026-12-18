# Graphics implementation and visual checkpoint

**Status: incomplete; not a final graphics acceptance.** The current renderer remains a stylized procedural game, and broad classes of scenery and characters are still visibly low-poly. No claim is made that the requested photo-realistic quality or device acceptance has been achieved.

## Implemented in this pass

- Replaced eligible small hard-surface cubes with a shared, beveled mesh; oversized floors and highly elongated elements keep their original silhouettes and physics colliders.
- Added a profile-shaped buggy chassis, reusable treaded tire mesh, segmented synthetic-guardian torso/helmet/limbs, and five non-colliding buttress roots plus denser curved foliage in the shared regional tree mesh. Existing collision geometry, vehicle handling, story objects, and mission routes are unchanged.
- Added a camera-local armored firing forearm and segmented glove around the weapon grip; the live capture guard now rejects a missing or incomplete hand hierarchy. The hand remains stylized and is not accepted as a realistic human-model replacement.
- Corrected the solar path to pass below the horizon at night, added a saved-time-driven lunar phase and matching orbital direction with a weather-sensitive moon disc, and added live noon/midnight/full-quarter-new assertions to the capture path.
- Connected regional storm strength to ground wetness and water waves, noise-shaped shoreline foam, reflection response, and depth opacity; fixed water shoreline clipping to use the same signed shore-distance field used for wet-cell selection.
- Converted weathered rock from Lambert to Standard PBR; regional wetness now darkens exposed faces and changes rock smoothness and moss response.
- Added a reusable rough asphalt surface and a separate per-vertex route mask; existing road renderers change color/smoothness with zone moisture without new colliders or render objects.
- Added five-zone grass palettes, blade heights and coverage in the existing combined meadow patch mesh; the renderer keeps one mesh per patch and does not add collision objects.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured nineteen 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `75a6477bcee49161587d2adeffb9401f7bab06909fe04df438afab218f50c35b` |
| `first-person-viewmodel.png` | `c6762fa619b1993e96604a1d6317612b6e0876885448f821ce30b2e3b4841896` |
| `ground-weather-dry.png` | `c6762fa619b1993e96604a1d6317612b6e0876885448f821ce30b2e3b4841896` |
| `ground-weather-wet.png` | `90a163926853b1bf51452453e0c055e17f2f337751f0aed2f7e942bd1f039e32` |
| `meadow-closeup.png` | `92c9af6847beb042a17b7d8c009d483f8ed80f9744a5a5f5c2806da37c67c7da` |
| `night-sky-live-weather.png` | `2239e4f62195492592191be85225336e8a2b2648f75b598298b4607718ce3051` |
| `night-sky.png` | `0fd9987551a86138805421ea23aa09371f41a44a9073b9720da58377c2bc9378` |
| `night-world.png` | `9f4ebff79f79126671917d7e99b9014e2dc5a9406b0908d7f2bf3b197bc6a961` |
| `rock-weather-dry.png` | `39aa5bad9e1e312fa1cad027162649bdead6023c83b9977e5d664ab55720cd40` |
| `rock-weather-wet.png` | `7f11ec9d9005e587daec376063183c510b513385e9c7b7c7e517357249003174` |
| `road-weather-dry.png` | `05a8b92e996dd6be372a7fe89603f7f0523b04abc93447f884c78624912e25d0` |
| `road-weather-wet.png` | `5b7c0bc7e83f5b11e13e2d06103b37fdcf2c058c1907afdd677296e927cdb222` |
| `sector-landscape.png` | `62e657d777406eb77d77e8e6e109e91adba7d517829ad56661df935497adcd5d` |
| `synthetic-guardian-closeup.png` | `61d285a07071dbf7d58e3d61e1c7af582e0b8ec1221604ee611d0ceca9c4f9dd` |
| `synthetic-guardian.png` | `78d9617312f188be251640de6d24eccddaa02a1a2683f0313678af3aafa341e9` |
| `tree-closeup.png` | `f279f551627e2be8690c340e3dc0ae873d76173b2a8bc145becfed9ca7157348` |
| `tree-root-closeup.png` | `5a05a744ec3ad9f4f704cef5c341363077639c8f9f0aba0cdab5506afbc44380` |
| `water-calm-wind.png` | `94c9f0cd83c3ec786456ad0fbb3c6685dad3aaf7b93c6554a82b26357e0cb403` |
| `water-storm-wind.png` | `ef7b3cc2aee3f7fd78a7ed2f7287f191babc535d8dba7e420ad372333bc0d2b4` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. Controlled dry/wet captures changed `96,278` terrain pixels (`1.009` mean absolute RGB), `376,957` rock pixels (`3.009`), and `194,548` road pixels (`2.074`); calm/storm water changed `622,605` pixels (`6.034`). Each comparison restores its live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. The grass and tree meshes are generated by the production builders but remain stylized and incomplete; roads and water remain low-poly, with no lane markings or measured device acceptance. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. The normal Editor cannot create its window under this server's Xvfb backend (`Selected window backend: (null)`), so HUD pixels and its physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity software Play Mode completed after the viewmodel, terrain, water, meadow, tree, and sky changes; live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, night ambient error `0.002`, and a water shader with no import errors. No C# or shader compiler errors were present; Unity Editor QuickSearch emitted an unrelated `ArgumentOutOfRangeException` during startup.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.