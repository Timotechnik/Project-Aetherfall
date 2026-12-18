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
| `buggy-closeup.png` | `244540eb4a8949cd5717917664c9e75d238e2f11f2452a2848d40f630fd274dc` |
| `facade-closeup.png` | `4b174e674049a80c2ca75891b47c38603ffdbda0b4091fbb30a12308fc8a735d` |
| `first-person-viewmodel.png` | `b9ea9d33654ca616c6cb9cdc4cf84e1a37743ff1b42e7fa867772a7f7d2e6e3e` |
| `ground-weather-dry.png` | `b9ea9d33654ca616c6cb9cdc4cf84e1a37743ff1b42e7fa867772a7f7d2e6e3e` |
| `ground-weather-wet.png` | `bb5874f1f6e0d822dc5afe7a946aeeab849d77abd27b2141b504380737e086e2` |
| `guardian-chest-closeup.png` | `8c83a61dec6506d5d4775c015f825dc0886a4728b3bf9a67a203df9adda1a5b9` |
| `meadow-closeup.png` | `6430487d41ad095f8b96c79358d51d1499d0f25e97270742d969941877971433` |
| `night-sky-live-weather.png` | `1e83ed8595f44578600e009e47810d4303b97b9fcf4ce4b28d52ef9d0728074d` |
| `night-sky.png` | `fba098088355eaa0aa6a62e86f9256503e7dcb23e30378c07274c5ab1e60c87b` |
| `night-world.png` | `5d40cb6189732860c4e3c30f87bd8d30c5503d05027f776690c9c1a678b2091f` |
| `road-weather-dry.png` | `c047d8cc734446b9e1ce53f7d3af914ae0505f7cc4e989698232674bf67273e2` |
| `road-weather-wet.png` | `23eb426d286af67312102ff6f229f1abdd573c1319534d5ca13d11edf9dc3b15` |
| `rock-weather-dry.png` | `f9c5789ccbbd26cd87ba91cb320f7d377ed19dba4ac80411ffcf595301a62547` |
| `rock-weather-wet.png` | `024ff40e7cccd0b1b68a7a8939a4d142b484b02dfa6b4694a6942a32b670f240` |
| `sector-landscape.png` | `d1793e37f275280f5b5752c8ce99681456c1e2c09ebc21d7974f15a132b64b71` |
| `synthetic-guardian-closeup.png` | `511762b5657fca3423b3f094430b8a8e2fe7e4cfc73134c5a389f1e96a150cb0` |
| `synthetic-guardian.png` | `07c15db22b5874a1df05e2db08e93ac581ad82a0060aad208ad2513518c38fda` |
| `tree-closeup.png` | `9906aa86f456631eaec8686f565ef4828d5956cf32678306029fe463ade97d7c` |
| `tree-root-closeup.png` | `3dc4a43b03cbd5afd4d6a21d31ab1695630a127964149d5c09989a096bec78ba` |
| `water-calm-wind.png` | `843af4e8bd26b4148bd9be56ad2d4289c5581ddb1967d203d776d73a522eed03` |
| `water-storm-wind.png` | `b6036aa2bec3d90b5008e6a931d02a82a221553db46bfd2c75c76d88fa6d386d` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. The PBR vegetation and bark-normal changes above were included in this capture; the tree closeups remain visibly stylized, and the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after the vegetation PBR and bark-normal changes; the vegetation shader imported without compiler errors and all 21 rendered images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.