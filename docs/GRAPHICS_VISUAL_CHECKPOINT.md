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

The software-rendered Unity Play Mode captured twenty 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `d8ec3046a072c1abd9d96482f250af2f41aa94858efaf76c9b869e83d8f483b7` |
| `facade-closeup.png` | `b2ac6c883342e945f7370764a9343524ea3f91851a3f3a61f712512aa9005545` |
| `first-person-viewmodel.png` | `b40b3fe2575e27a3ec63f27871356de59509a1f1cfcbae5f1c12b2fa5ea7e1be` |
| `ground-weather-dry.png` | `b40b3fe2575e27a3ec63f27871356de59509a1f1cfcbae5f1c12b2fa5ea7e1be` |
| `ground-weather-wet.png` | `7740e9788062653d66dc994a02c03801facc3ae46702c23d6c82e4cf4c4491bb` |
| `meadow-closeup.png` | `f326b4f6fe8fd0644ec9e9b3843e26b2b8135ec069a15a5bac5cefeba5603d04` |
| `night-sky-live-weather.png` | `8223593113550edc6705912ed7c595ffac953e24e3d3126de3cbc165dc80cbc5` |
| `night-sky.png` | `9d1a63c53d9b3e108805751a1d1a0328d2ffb67a161f6fdf854f8e7920833f21` |
| `night-world.png` | `fb1f23dcb302133339cc819dc7d29f3a5e56dc1818d2b282751c2dcfa9eb2092` |
| `rock-weather-dry.png` | `2f55170d6ff7a14e3a80fe6761d60824bd1f5a30e99bfac16373fc38f7854fe2` |
| `rock-weather-wet.png` | `754d126c6b7d6c386e6ff0bc69ed5727e7892d60236517054e3f3d65fa93a39d` |
| `road-weather-dry.png` | `93562a8ef57212ff1e4f0d14dcb841932da01c83b3e72fbc2da39dc95b34a07b` |
| `road-weather-wet.png` | `d7dddd06c83bb4863d056d42abd563c7ae5bff21fe31270cd2698e0610e85823` |
| `sector-landscape.png` | `12bd41b2c57ef79fa7aa129ee44663873a8c87836eb684d913de1feed9aa87e5` |
| `synthetic-guardian-closeup.png` | `ef33a5cc20939fab9983c7304978f98536565b36383a6bd154168192230cf90b` |
| `synthetic-guardian.png` | `4e84541d4d7eb02b3368764981fdb323e98656f60d055301df0ce797466445a4` |
| `tree-closeup.png` | `46e54f4111b11bf7b688c97ece84f8623ea8be5640c98eee132bde877972a2ae` |
| `tree-root-closeup.png` | `1a3ba235bce70aae1255a89b4413b785ddae9271f92501b6171665551c1ccf36` |
| `water-calm-wind.png` | `d0a0e229453a2decf3feaaee763812d9595d8cf956c5d0bf3582ec1248241a97` |
| `water-storm-wind.png` | `93854a849daf6a5eaafdeb93a3d7e42c03f1233ee4ac167b04955cd2b5db5972` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. Asphalt includes dashed center/edge markings. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree and facade meshes remain stylized and incomplete; roads and water remain low-poly, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. The normal Editor cannot create its window under this server's Xvfb backend (`Selected window backend: (null)`), so HUD pixels and its physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity software Play Mode completed after the viewmodel, terrain, water, meadow, tree, road, facade, and sky changes; live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, night ambient error `0.002`, and the required shader imports. No C# or shader compiler errors were present; Unity Editor QuickSearch emitted an unrelated `ArgumentOutOfRangeException` during startup.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.