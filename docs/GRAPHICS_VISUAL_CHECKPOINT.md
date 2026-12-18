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
- Added three distance tiers for meadow patches: quality-mode inner/middle/outer rings use 19×19/15×15/12×12 sampling and eight/six/four plant candidates; legacy remains 10×10, with unchanged collision geometry.
- Registered each settlement architecture root for renderer-only distance culling at 900 m in quality mode and 620 m in legacy mode; mission colliders and interaction actors remain active.
- Registered 20 static sector structures, the central monolith, 15 crystal props, six lore terminals and three upgrade vaults with the render-range system; their colliders remain active, while dynamic crates, enemies and the player-controlled buggy are not grouped.
- Added highland-only ridgeline variation to the existing terrain relief, multiplied by its land profile and route clearance; the final software capture found a 60.3 m ridge without changing mission/driveway flattening.
- Increased the quality terrain mesh from 7.5 m to 6 m vertex spacing (320×240 to 400×300 cells) while keeping the same 2.4×1.8 km footprint and 12 world-space tiles. The legacy 15 m profile, terrain-height function, cleared mission/drive corridors, and collision-mesh source remain unchanged; quality-mode terrain triangles increase from 153,600 to 240,000.
- Added altitude-banded rock shading to the existing terrain PBR using its normalized rock weight and macro detail sample; it reuses existing texture channels and leaves slopes without rock weight unchanged.
- Reused the existing fine/macro detail samples for asphalt aggregate, removing one redundant `_DetailTex` fetch per terrain pixel without claiming a measured FPS gain.
- Curved each procedural leaf across its own surface normal, widened regional crowns and leaf blades, and added leaf groups to fill canopy gaps.
- Changed vegetation to Unity Standard PBR, using the existing UV2 stem mask for distinct bark/leaf roughness and the shared regional wetness value for rain-darkened, glossier surfaces; geometry and wind motion are unchanged.
- Connected the shared periodic bark normal map to woody tree surfaces and generate mesh tangents for the Standard shader; leaves retain a flat normal. The material reuses the existing 256px bark texture and adds no source asset.
- Enabled GPU-instancing variants and shared-material instancing for cached tree meshes; the live capture asserts the renderer flag, but no draw-call or device-FPS reduction is claimed.
- Added two tree `LODGroup` stages, keeping the trunk collider on the shared root; the captured region-0 variant has 6,445 near vertices and 3,128 far vertices (51.5% fewer), with no measured device-FPS claim.
- Broke up shoreline foam with the water shader's existing broad/detail noise and wave crest signal, avoiding a nearly continuous foam band without adding texture samplers.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured twenty-six 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `9bd23c6c56e5862b36fb2a23466060fd4877dc8e405aa60d895605858ae4f09b` |
| `facade-closeup.png` | `af0c0ba124bb481331f45a2910974f4a5e9c9f386c915beb64dfc84b65fb9866` |
| `facade-emission.png` | `b6a10153bfdab6fd0d5fd515ecde0291a580efb6b0689ba465ca76108575f8e5` |
| `first-person-viewmodel.png` | `f0f58b24ba2805b1804d59c6f4531ccb9ba3bf3133125953e15a3674a852726e` |
| `ground-weather-dry.png` | `f0f58b24ba2805b1804d59c6f4531ccb9ba3bf3133125953e15a3674a852726e` |
| `ground-weather-wet.png` | `cb07795018e40a7b72e2ad5c56e61844b1d3ed881f697b5a82838ed54819ac73` |
| `guardian-chest-closeup.png` | `9f9f6e16c50f5d17e374698206f2af96993b5c020132cc073b98d5e56eace297` |
| `meadow-closeup.png` | `e897c9f84ddb8a16fe328d598eec93571af4ef86ea0cc5a60114546111a69208` |
| `meadow-mid-lod.png` | `0633f0a3e273a78dab615a97d5743f77b2d7acf3efa10ebe88f561d89b093eef` |
| `meadow-low-lod.png` | `273be1356010a957756add6fe482c00a44fa71d234ba226b5488f114ae7a472d` |
| `night-sky-live-weather.png` | `05690ef6e519c5d59905b95688e041623e5c7b47c9b40ca6f4301d943762b3bc` |
| `night-sky.png` | `0840c52d7b3d7e8b53e28067670460a9ceb63700df3b3062b6ed55aac84b79e6` |
| `night-world.png` | `2abce99e3180d8eae3c2ae7f8ff9958e728df2c3609c8d2e0a91d4ebe08a5f65` |
| `road-weather-dry.png` | `72f452729feb168fb8b1b43a883b8cec7540a843406881c899883c2e89e25f80` |
| `road-weather-wet.png` | `52038264a5934dc9712c576fca759d3565413c37d5543b7e28342a37b5b3a1ef` |
| `rock-weather-dry.png` | `1a03d66798c2aa2c714ae9e186d980d8ab983cc62482b34f9a04472d0e7678fa` |
| `rock-weather-wet.png` | `cb5123cda8ee93e5941075126bcbd1e95ca1cc6faeb51a964b16cb0ffd1dd60c` |
| `sector-landscape.png` | `1c9a0c502e01b997abf3f3bea0b223fa4ccf1b336951b3a8ccdf3183aa886893` |
| `terrain-relief.png` | `3c5a987f75bacf1e7ca3e198e9f6652c3b6493017f0e8fa0c93412e698bf5694` |
| `synthetic-guardian-closeup.png` | `d58d58362b684e5f6edbdba507f6ff537aa95147e09d57bc3f9a21d89dfd5bd7` |
| `synthetic-guardian.png` | `43baaf596f4f252862019e204072a5d6e363be72c6fd6320bd4d89731b48d487` |
| `tree-closeup.png` | `0c0c43dd8ea74d2d648c9e10aeeadbfcd249e8cc61c81f7c16785535366aa397` |
| `tree-low-lod-closeup.png` | `4d94fb81e1c9e737de020efde77b81b2d40a906c72e8628c9cf0fe167b73fac4` |
| `tree-root-closeup.png` | `1cf399bd670ffae5b3eb88e8d15e02159edbf618710d5c55d3fc0bdc9947e7e1` |
| `water-calm-wind.png` | `b57b843e7305d07b4a2fe1b0affefe020535a52f5d59b7718a1a7eb268c73c8b` |
| `water-storm-wind.png` | `93ace8daa8d8c7e49a3e0a3ae54a8c39e71fdef0aa9bfba6d30d88624039eeeb` |

The images show actual generated terrain, buildings, vehicle, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `terrain-relief.png` captures the authored highland at 60.3 m with viewmodel hidden; its subtle, macro-warped stratum shading uses the existing rock weight and does not alter routes. `meadow-closeup.png`, `meadow-mid-lod.png` and `meadow-low-lod.png` render the same atlas patch at 15,678/9,717/5,304 vertices (38.0% and 45.4% reductions between consecutive tiers); the field remains stylized. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 3,128-vertex far mesh against the 6,445-vertex near mesh; both remain stylized. The PBR vegetation, bark-normal, subdued terrain strata, increased plant-candidate count and settlement-range wiring above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after the quality terrain mesh increased to 400×300 cells at 6 m spacing; legacy remains 160×120 at 15 m. All 26 views were refreshed and SHA-256 values above were rechecked. The terrain-relief and sector-landscape images were visually inspected; terrain still reads as stylized procedural art, not photorealistic output. Capture guards asserted meadow tiers 15,678/9,717/5,304 and tree tiers 6,445/3,128, and the highest sampled terrain relief remains 60.3 m. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture. Headless FMOD could not initialize an audio output device, so this run proves no sound playback. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed after the terrain-resolution change. The static terrain model reports 38,400 legacy and 240,000 quality triangles with exact tile coverage; it is not an FPS benchmark. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- HUD pixels remain unverified: batch `ScreenCapture` did not create `gameplay-hud.png`, and the non-batch Xvfb attempt timed out during LicenseClient/GTK initialization before Editor/Play Mode. Physical PS5 controller and Android-device tests, Vulkan/GLES on-device shader checks, collision/route playthrough, and measured Android FPS also remain open; no 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.