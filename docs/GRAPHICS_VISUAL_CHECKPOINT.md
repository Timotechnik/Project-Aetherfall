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

The software-rendered Unity Play Mode captured twenty-one 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `e5afb3be86a617df976f98ec271ff602f9e51800e67a08919dbb17e7cb61e122` |
| `facade-closeup.png` | `806967bc529159ce47b9773b5d92c7c3f95f7c0de981e75867033d6cc8cec2fe` |
| `first-person-viewmodel.png` | `7f79d212f2401d4979a597f7791bcdfde651605dbdb6ba993558ab94276d0561` |
| `ground-weather-dry.png` | `7f79d212f2401d4979a597f7791bcdfde651605dbdb6ba993558ab94276d0561` |
| `ground-weather-wet.png` | `03dbabc0f5674f191eb1750ca7c72421350723450c1dddbda3a8b67c3b7a9cdf` |
| `guardian-chest-closeup.png` | `8f9bf3c348ae54d40e5f302bf460f175832b34379032d0e05fa00c00ba050cbf` |
| `meadow-closeup.png` | `275fd6608dc1c24bc31d97fd9bdcc4dc5005d15c52289e7df34c8ecb44d60ec9` |
| `night-sky-live-weather.png` | `96ef5e0af97b18dfa41c314a60b1340c2d40926d3b6900de904ce0567d840039` |
| `night-sky.png` | `9c92211b7f8a284b98e6e56f0cb15e82d14dbfe0da9b1a6e9306316607d9d9ba` |
| `night-world.png` | `22805166c31c5e5b65fc66c27b9e39cd4ccaa03c94ef3095558b0925a72319bb` |
| `road-weather-dry.png` | `c9c5220c5b9a60ad20754664664ce3414446bff6de63b30eb84641af4fe65a82` |
| `road-weather-wet.png` | `4b042f157bf87fd8c829a87e3bd5a654468d7ff0bdc2081ddc369f59c004c49d` |
| `rock-weather-dry.png` | `9c4d4ef3edf9f9d03e5c49467a11f48cdfb6d59a5456b9144c08d2734d24e68b` |
| `rock-weather-wet.png` | `ae00e5690b6c9b2006ba4a0efca144bb22a5d738e053e5eac15dfc6bd1a57570` |
| `sector-landscape.png` | `62ce47341cb0103b8673ec57b3c83e78029cb22617f5f4cafd50847b21a95061` |
| `synthetic-guardian-closeup.png` | `5a82f2b612a379015f052f7515a74a92a35482a595d30d01bd74b129965efb32` |
| `synthetic-guardian.png` | `608bd5a8db7649161587e8e817371b37e0b9b8a873db8b7825d180af9ad128ae` |
| `tree-closeup.png` | `0bd675b7b369da0517b96f31695a33b8f5317cf00e00f45f3f23a5fe4a309bbe` |
| `tree-root-closeup.png` | `c0ac4a0b90b7641e029e6ec4a6c3f3314a54471400ddaa51fa218e7efdc88734` |
| `water-calm-wind.png` | `4064a477f5ae5cc8ea39f6cb69fc70e156223f99527a12ac85d6765cb363ff47` |
| `water-storm-wind.png` | `4a51ab67b834f088940303eb68263cba7583100630d95c5b8fdc9f4b9913b01f` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. The PBR vegetation, bark-normal and plant-spacing changes above were included in this capture; tree and meadow closeups remain visibly stylized, and the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after the vegetation PBR, bark-normal and plant-spacing changes; the vegetation shader imported without compiler errors and all 21 rendered images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.