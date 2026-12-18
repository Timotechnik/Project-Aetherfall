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
- Added two tree `LODGroup` stages, keeping the trunk collider on the shared root; the captured region-0 variant has 4,450 near vertices and 2,174 far vertices (51.1% fewer), with no measured device-FPS claim.
- Broke up shoreline foam with the water shader's existing broad/detail noise and wave crest signal, avoiding a nearly continuous foam band without adding texture samplers.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured twenty-three 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `242bb26a9133e1d02e19457640f7514686f676525a85cb887a5932d1087bb621` |
| `facade-closeup.png` | `1a1d18fab9b52ba9f728973789de956119a84b762fb386df2300d2ba731a54a1` |
| `facade-emission.png` | `5001a8ba5e389ebadc7bfff2f461ec46b93c304a03039033602f882bd3c68bbf` |
| `first-person-viewmodel.png` | `e8a5d0233b78127b8dabb0536c9c5a3359d5321cae6036797afb78b873b6dc55` |
| `ground-weather-dry.png` | `e8a5d0233b78127b8dabb0536c9c5a3359d5321cae6036797afb78b873b6dc55` |
| `ground-weather-wet.png` | `05300a86c17d55eacd1ab9c13c1a02eff44bb24ae9669c9a6c0f3df8d5d34072` |
| `guardian-chest-closeup.png` | `97cafb3a33ba15a1bec21086cd1cac086442b9ec2b5cccce817f1c082bfb74b2` |
| `meadow-closeup.png` | `f18172e4a1b8f1966f5708ea7b1f86113c3c3f1e0a8f69bde0e608e4cb9faa44` |
| `night-sky-live-weather.png` | `a634f13077b210dcbe386e3c4fa76f23867401316e70cc2fb0b2aa9fd4dffcf2` |
| `night-sky.png` | `139418715d7bcd4641c8b603fb824e20c17659ab14f58d3820bc88c45e981848` |
| `night-world.png` | `09275a6c34f00de3973fcb1493b0872b7cca6af9dbaa4a1cd0d0cebc7be87c50` |
| `road-weather-dry.png` | `7ce1c970839c3a3535a22a16eb4dd9f8d20cd47d036829e172bdef2b7a688931` |
| `road-weather-wet.png` | `6eabc04497fca5288fbb54f4c3440aa14ec09a5ab3abadbb7bbd83cd5b7e987f` |
| `rock-weather-dry.png` | `984fbdceee6ac096f31bfb0260689f1fd11d91390d18aba363d6a9f622f84630` |
| `rock-weather-wet.png` | `696902e09005116f1e2fc6684c632a97774e82b13de7d7645bb968fbafd47f12` |
| `sector-landscape.png` | `9c06094d329e479dba7b928ec8d8022c51977e6975b87e97852421a3eb2798ad` |
| `synthetic-guardian-closeup.png` | `69e8e1bd1c4b379b7ae59643b52ed969ce51cc314bc25a44ea322dc37a82a880` |
| `synthetic-guardian.png` | `7505d7bd2f00e671618cf98a5d83d7fd7a069f1078cf226672102d0f216a4231` |
| `tree-closeup.png` | `8b26ff370d8fd5cbc781870badf97feb3b8000fcc8e5632364f76228f9f214cc` |
| `tree-low-lod-closeup.png` | `ccf4405870643b9dd51264ff7d76b82a90b3d158a2c15520b79c31097c872e03` |
| `tree-root-closeup.png` | `e313078c92ba8cc698d31f93fa39be72375a9426551457b81f9e7466ac69a809` |
| `water-calm-wind.png` | `a295f11a5624f03e9e09048f36953a27ee7722066c996993de8504cb5e4be1e9` |
| `water-storm-wind.png` | `42cefa846559ecc8fc16c31f91f8f16a7eb2391b1d3274c8c1c68b0d997c90bd` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 2,174-vertex far mesh against the 4,450-vertex near mesh; both are visibly stylized. The PBR vegetation, bark-normal and increased plant-candidate count above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after vegetation PBR, bark-normal, plant-density, facade-emission, instancing and LOD changes; the capture asserted two LODs and 4,450/2,174 vertices, and all 23 images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.