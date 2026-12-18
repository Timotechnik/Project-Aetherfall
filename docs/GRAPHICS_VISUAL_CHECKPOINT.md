# Graphics implementation and visual checkpoint

**Status: incomplete; not a final graphics acceptance.** The current renderer remains a stylized procedural game, and broad classes of scenery and characters are still visibly low-poly. No claim is made that the requested photo-realistic quality or device acceptance has been achieved.

## Implemented in this pass

- Replaced eligible small hard-surface cubes with a shared, beveled mesh; oversized floors and highly elongated elements keep their original silhouettes and physics colliders.
- Added a profile-shaped buggy chassis, reusable treaded tire mesh, segmented synthetic-guardian torso/helmet/limbs with a layered chest plate, and five non-colliding buttress roots plus denser curved foliage in the shared regional tree mesh. Existing collision geometry, vehicle handling, story objects, and mission routes are unchanged.
- Added a camera-local armored firing forearm and segmented glove around the weapon grip; the live capture guard now rejects a missing or incomplete hand hierarchy. The hand remains stylized and is not accepted as a realistic human-model replacement.
- Corrected the solar path to pass below the horizon at night, added a saved-time-driven lunar phase and matching orbital direction with a weather-sensitive moon disc, and added live noon/midnight/full-quarter-new assertions to the capture path.
- Connected regional storm strength to ground wetness and water waves; the quality profile samples shorelines at 3.75 m, matches terrain-triangle heights, and carries signed shore distance into the water shader for broken-up storm foam within a 10 m shore band. Calm water remains foam-free and legacy grid resolution is unchanged.
- Converted weathered rock from Lambert to Standard PBR; regional wetness now darkens exposed faces and changes rock smoothness and moss response.
- Added a reusable rough asphalt surface and a separate per-vertex route mask; existing road renderers change color/smoothness with zone moisture without new colliders or render objects.
- Added five-zone grass palettes, blade heights and coverage in the existing combined meadow patch mesh; the renderer keeps one mesh per patch and does not add collision objects.
- Doubled deterministic non-grass plant candidates per meadow patch and reject shrub, fern or flower placements whose per-species radii overlap; grass placement, terrain and mission geometry are unchanged.
- Curved each procedural leaf across its own surface normal and widened regional crowns/leaves, avoiding the previous world-up-only bulge and narrow canopy; the existing shared tree mesh, leaf count and triangle count are retained.
- Changed vegetation to Unity Standard PBR, using the existing UV2 stem mask for distinct bark/leaf roughness and the shared regional wetness value for rain-darkened, glossier surfaces; geometry and wind motion are unchanged.
- Connected the shared periodic bark normal map to woody tree surfaces and generate mesh tangents for the Standard shader; leaves retain a flat normal. The material reuses the existing 256px bark texture and adds no source asset.
- Enabled GPU-instancing variants and shared-material instancing for cached tree meshes; the live capture asserts the renderer flag, but no draw-call or device-FPS reduction is claimed.
- Broke up shoreline foam with the water shader's existing broad/detail noise and wave crest signal, avoiding a nearly continuous foam band without adding texture samplers.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured twenty-two 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `86d52dfd6ef9db668042dcec5723771e655485b777b76b20f98f7a246a43dbe2` |
| `facade-closeup.png` | `183a5e7d73cd341ab58a1d0ebef1b897c3df0b453d723b36f30b0af366b88270` |
| `facade-emission.png` | `2c9b0d96cf76972bfb622e84b08c139aa5849e7442eea3efaa5607af529ab1be` |
| `first-person-viewmodel.png` | `ec5e016cb8863ec4f875f97ef1d6dd81de45b4dc6364a2ba4431a1451a180afb` |
| `ground-weather-dry.png` | `ec5e016cb8863ec4f875f97ef1d6dd81de45b4dc6364a2ba4431a1451a180afb` |
| `ground-weather-wet.png` | `172cbc7700ba757da28f3dfba98c5bf8cf9a6ee4a40b13aa7c9b5860b7c2da49` |
| `guardian-chest-closeup.png` | `46adc4226b429c659c6fc9a7330597d9397538a275829ca949c933f2a3756da2` |
| `meadow-closeup.png` | `2c8f7d58492d0c5f4687f3ffb75dbdd02be5829a6a4bcea265797d032982aaa0` |
| `night-sky-live-weather.png` | `f1f56ab85961f61297d47a03c8db03ec25fdca277f899bff6fc2b02be88c2ec6` |
| `night-sky.png` | `7a26263a07194549271e973026bf599e7057bfe723903a4aa219cd04d113c825` |
| `night-world.png` | `ace559b29ca0f3c6343887fc16308b7964742abc597fecb36e985294619e7234` |
| `road-weather-dry.png` | `f3204b497df55408e60c896bab614767f0abdefa6ea20227df5575383b0d2a2e` |
| `road-weather-wet.png` | `b5dc11c805ca2c3549ba498a8b8ce72892cd333cef59688cbe614829f74e07f3` |
| `rock-weather-dry.png` | `22056de4e3b389209a2aa24f8c72656bb01adc6a8736a4eafc9b4aab7ce6632d` |
| `rock-weather-wet.png` | `029053e2e2020d53dbe360bd6db70ada1467f46f4097171db4c87d2804e1f61d` |
| `sector-landscape.png` | `1141c1661782ef08f8bc600587b4319138a63fb5e64aa018d02a005e49fc497b` |
| `synthetic-guardian-closeup.png` | `e581ed08e355f52f040d9a90d657580ab0f8cdab268884f3ecd1112f62abc36e` |
| `synthetic-guardian.png` | `9f391008537f1815467211d87f1988cdcbcbd0dae7f2d568749f00a03f1236e3` |
| `tree-closeup.png` | `3ae62cbf615d0df643e9c1a839e25ca7c87b924500264cff3fd2ffdc4f86e444` |
| `tree-root-closeup.png` | `9e2db32a8f5948f27719bf3612c0a32a84463d50ed60534d1b13f510a7747fa7` |
| `water-calm-wind.png` | `f8b31bdc869619c10d081a73c3dd461c451e11374c18e65f84b699d9117aa6b5` |
| `water-storm-wind.png` | `1ee497919a7b6d385d3e7ed20001ee54512797c06de4ed824f5f5c48ccf1c18a` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `facade-emission.png` captures the same production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. The PBR vegetation, bark-normal and increased plant-candidate count above were included; tree and meadow closeups remain visibly stylized, and the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after the vegetation PBR, bark-normal, plant-density, facade-emission and tree-instancing changes; shaders compiled, the production tree's instancing flag was asserted, and all 22 rendered images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.