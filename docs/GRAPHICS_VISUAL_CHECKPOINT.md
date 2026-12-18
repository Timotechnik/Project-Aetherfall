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
- Added deterministic footprint spacing for non-grass meadow plants; shrub, fern and flower candidates are rejected when their per-species radii overlap, without changing grass placement, terrain or mission geometry.
- Curved each procedural leaf across its own surface normal and widened regional crowns/leaves, avoiding the previous world-up-only bulge and narrow canopy; the existing shared tree mesh, leaf count and triangle count are retained.
- Changed vegetation to Unity Standard PBR, using the existing UV2 stem mask for distinct bark/leaf roughness and the shared regional wetness value for rain-darkened, glossier surfaces; geometry and wind motion are unchanged.
- Connected the shared periodic bark normal map to woody tree surfaces and generate mesh tangents for the Standard shader; leaves retain a flat normal. The material reuses the existing 256px bark texture and adds no source asset.
- Broke up shoreline foam with the water shader's existing broad/detail noise and wave crest signal, avoiding a nearly continuous foam band without adding texture samplers.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured twenty-two 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `85d95dca3cb3afdb510de87985e0eeb4837afd20ba69b45c3c70a09873d00d71` |
| `facade-closeup.png` | `c9caf7aa45b9b08a99c901c14354341d6665f0674979da1c75121438a36f131e` |
| `facade-emission.png` | `6c8bf2eeed0e994e0452bf96760a4f214c9ec65b3836fbb1e5a8e7845d34b758` |
| `first-person-viewmodel.png` | `eff3e750dbc32db1765c39c8763d65f5e88768afdbf01c0963927ca19d0bdf5c` |
| `ground-weather-dry.png` | `eff3e750dbc32db1765c39c8763d65f5e88768afdbf01c0963927ca19d0bdf5c` |
| `ground-weather-wet.png` | `19eec84a77e3fd9aec4002f16339f52e01ec6c9b9093fce79f8fd4776e92dc68` |
| `guardian-chest-closeup.png` | `2c1f03d54e7dc0788c2b86b6891ed30eb9e1fd0b7e638eaa28daa74b48a4c04d` |
| `meadow-closeup.png` | `e308d7f7ec2717d255b532ce099d7f470d31bc17bafa419b09ae326425b656aa` |
| `night-sky-live-weather.png` | `c3f9a0d070a5ccaf1fd052077a6ad5377bbd2322a3bf33b6b837ecb973833617` |
| `night-sky.png` | `c3c0ca426eb7118632744d8edfe69570f5a967e4fe9a76dde270f76d9299f138` |
| `night-world.png` | `701b1a4466a3414ddf3b2afb359181e813778c00eb09f3f25e729bf70a155305` |
| `road-weather-dry.png` | `3071d45b03791e293819003357825aabda22def12e620256b86845d5db64f5ab` |
| `road-weather-wet.png` | `c5239b512c257ba386dd885b076c3c83cd45c57558481ac73294024c65d4895e` |
| `rock-weather-dry.png` | `3f5ac57292a99a6a55025f548e589c92b1a03d9cc6a5e89da53e4b01beb34d8b` |
| `rock-weather-wet.png` | `7193731a0e4d92472c3d9ac1974f26521ab6710964760c10e5cb7f3ea6da1803` |
| `sector-landscape.png` | `5a22e6eb4300102006eb3dea330ce810ab44299ca03446d24ec58d5011fcf0a4` |
| `synthetic-guardian-closeup.png` | `45d44ed4e8973ef53f084fb83d86d3b89f478e535be76523a590a09db6a414ff` |
| `synthetic-guardian.png` | `5b8cc9ff2f6c434c286fa5f15c2b1bf415ba8827ad56f18559f729790d5a033a` |
| `tree-closeup.png` | `222212951e7a9d787fdf5a3f09ed71334980b50f4b5f47e282f61c81eaff34f7` |
| `tree-root-closeup.png` | `375cb0687c8fa9f6bcd264486b227d5b4d3be4f16e5a53fa1f0669defb14b1ed` |
| `water-calm-wind.png` | `07602f4d904d144bb381140257e9799ec75cb6f83a2a5d92d2a86178c73250eb` |
| `water-storm-wind.png` | `ef16697d48e5e3236f566f1f63d598c6afff1dfe6f3653b6dff8a66c86e78cf5` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `facade-emission.png` captures the same production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. The PBR vegetation, bark-normal and plant-spacing changes above were included; tree and meadow closeups remain visibly stylized, and the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after the vegetation PBR, bark-normal, plant-spacing and facade-emission changes; shaders compiled and all 22 rendered images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.