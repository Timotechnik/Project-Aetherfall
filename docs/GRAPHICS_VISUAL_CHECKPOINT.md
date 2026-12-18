# Graphics implementation and visual checkpoint

**Status: incomplete; not a final graphics acceptance.** The current renderer remains a stylized procedural game, and broad classes of scenery and characters are still visibly low-poly. No claim is made that the requested photo-realistic quality or device acceptance has been achieved.

## Implemented in this pass

- Replaced eligible small hard-surface cubes with a shared, beveled mesh; oversized floors and highly elongated elements keep their original silhouettes and physics colliders.
- Added a profile-shaped buggy chassis, reusable treaded tire mesh, segmented synthetic-guardian torso/helmet/limbs with a layered chest plate, and five non-colliding buttress roots plus denser curved foliage in the shared regional tree mesh. Existing collision geometry, vehicle handling, story objects, and mission routes are unchanged.
- Added a camera-local armored firing forearm and segmented glove around the weapon grip; the live capture guard now rejects a missing or incomplete hand hierarchy. The hand remains stylized and is not accepted as a realistic human-model replacement.
- Corrected the solar path to pass below the horizon at night, added a saved-time-driven lunar phase and matching orbital direction with a weather-sensitive moon disc, and added live noon/midnight/full-quarter-new assertions to the capture path.
- Connected regional storm strength to ground wetness and water waves; the quality profile samples shorelines at 3.75 m, matches terrain-triangle heights, and carries signed shore distance into the water shader for weather-driven foam. Legacy grid resolution is unchanged.
- Converted weathered rock from Lambert to Standard PBR; regional wetness now darkens exposed faces and changes rock smoothness and moss response.
- Added a reusable rough asphalt surface and a separate per-vertex route mask; existing road renderers change color/smoothness with zone moisture without new colliders or render objects.
- Added five-zone grass palettes, blade heights and coverage in the existing combined meadow patch mesh; the renderer keeps one mesh per patch and does not add collision objects.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured twenty-one 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `1ed7bd3880c4b16747a081ac211ad2f801e0a8e4e610fb0d20f90ea2047b29ba` |
| `facade-closeup.png` | `99215e2582cb616ec465c6776867170437c833477836f9805203b6e6d99657fc` |
| `first-person-viewmodel.png` | `4544ae144a46aec7dcb286d7cd383c88727a6a7cb37dffcfca30f447c7bdfb67` |
| `ground-weather-dry.png` | `4544ae144a46aec7dcb286d7cd383c88727a6a7cb37dffcfca30f447c7bdfb67` |
| `ground-weather-wet.png` | `8236b805b10747ef5797623c55a362a147d715e8dfd22411df014c62007dda1f` |
| `guardian-chest-closeup.png` | `0c3b29ac385402e1bb237766e16539af096a6d15e8b628080c6db4b8854ced21` |
| `meadow-closeup.png` | `52a8d3a9d81d9331d85390f1ddc9a9c4179f314b212d6faf61aadd3b463fdda6` |
| `night-sky-live-weather.png` | `7c753ae15b7d72927bbd7c3d12deceb6773024a16e6468dd3849401d299f8640` |
| `night-sky.png` | `ef9a2c5e31045684e96851a64b8988c8219c90fa8e6b485a903c90c35c285f95` |
| `night-world.png` | `8b3d5cd632e531c294ca36883ea3daba65ac20f14cc20f5f16e85535c8d23815` |
| `road-weather-dry.png` | `e9b7f0ac6ff87e8a0d304820ecb30f81075a7aa27962f11aac5a087f6955347d` |
| `road-weather-wet.png` | `3f42c37e9dbb52512219801a1fc51398b89808494080ef229685e28651f8b0c2` |
| `rock-weather-dry.png` | `6a3a1bb4cca3f9161a7c078e20af0e6c69c125f05bf4c8a0647fa8555006f72b` |
| `rock-weather-wet.png` | `898d0b7b9afd4ab1307feae43287939ce95f5ce8d7ca778162c04b7549a26592` |
| `sector-landscape.png` | `1c95550c213f91d3be0afc871a260ff3078cab5687ee79c83d96119a41d91761` |
| `synthetic-guardian-closeup.png` | `876315a43195bbd21c570706858f9d763df67649681d32b6557c39cf8ebd005a` |
| `synthetic-guardian.png` | `2fde4a23063264fefc1a814cdc4753dafb668785bae8677c6101da0e9f5aa9f7` |
| `tree-closeup.png` | `8cc12d06fbdfcaaff37034f74000eafdbb82426b408ef09ad6b0f03a3baa9dca` |
| `tree-root-closeup.png` | `4e2e6dbd98685ccbd468d0f285aefd14b94096407b642f46e3951ef9e0b40f3a` |
| `water-calm-wind.png` | `423e1ec06b44c7f1aa624ea2c4b6e1d551441134e4cc04468c9424cd60093820` |
| `water-storm-wind.png` | `6129a4305138d2bd905c1901e731a46243c60c61eda4169dce72aea389dfe2d4` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m, but it remains stylized rather than a fluid simulation. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed on the final water mesh; the runtime capture validated its 65,735 vertices and 3.75 m quality-profile shoreline samples, and all 21 image files were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, night ambient error `0.002`, and required shader imports. Unity still reports an existing `ProjectSettings/TagManager.asset` parser diagnostic at line 41; it does not stop this capture and remains unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.