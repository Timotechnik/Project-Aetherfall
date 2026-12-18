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
- Broke up shoreline foam with the water shader's existing broad/detail noise and wave crest signal, avoiding a nearly continuous foam band without adding texture samplers.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured twenty-two 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `8baf141c58af6695221d1d6a63ce33da35ea8c67c4a40b9b5c533553bdce33ea` |
| `facade-closeup.png` | `e789612d0a4de37a0b89b8a25efa9a9d783772a51305a8a2c05e0951fd25b521` |
| `facade-emission.png` | `8265e441b874fe991ee059388faca9072b1ed2e3abd73d8f378ba6078424945b` |
| `first-person-viewmodel.png` | `618131f2826041af327c9f682c3fd1f188716a489d0bd9fb255bcc0b21a75882` |
| `ground-weather-dry.png` | `618131f2826041af327c9f682c3fd1f188716a489d0bd9fb255bcc0b21a75882` |
| `ground-weather-wet.png` | `7c1a71ecf51ed5f33bf964cdabef43c96ae18ca45e69f958bd3d536e7ec23db6` |
| `guardian-chest-closeup.png` | `09c12efca4463283818420b97f7b1eaa2c6437c7cf18f3ee06a9c8b9d7fcdf09` |
| `meadow-closeup.png` | `5a77c7dd6c160daae145f537b17aa3bc51b523149ad086d77ff504369cae8768` |
| `night-sky-live-weather.png` | `bf6552c01f4d67384799373664fafc305ef2eae3f1698483c16b9d563fe4981a` |
| `night-sky.png` | `79d120289ffa59e630c073cae489f093a2f7d4b29bbe211dcdaac8388645f4ed` |
| `night-world.png` | `86d975ea35e0523a72238aef2371b075615754ac1cbfccbab75fbbb58d31e55a` |
| `road-weather-dry.png` | `436826c746b311aafa2b3426d264027a8f0830bbfb86d75277e3d5ce8c68beda` |
| `road-weather-wet.png` | `88e908994642a7c06ee1449cdc19c5891ddd24bf8a788e127de2fa14158e957b` |
| `rock-weather-dry.png` | `d74011f9f19c6de4653d1ad28f7cfbcd8852d392566f44ded8bf1335a68660ab` |
| `rock-weather-wet.png` | `8069f5942f4e90b695c33a57751df5e608932f3464d5817aa4a3c5761c2c709a` |
| `sector-landscape.png` | `8df63abae629b62ce29fa94e6a8d3f78a47067232bae2597cc815762dab16885` |
| `synthetic-guardian-closeup.png` | `4f73e8b953aa6cc77f6cb4b7e43ff4d5e5996f068fd0fb5b4432af66965de6ff` |
| `synthetic-guardian.png` | `d5146bc704fb471a28e38eb74b04eb607817b7b274c92010e61e59b48f3bfa80` |
| `tree-closeup.png` | `6bdfaf22409265a3ed169d0973a2823065fe279af0cc60d492df7278d38afa9d` |
| `tree-root-closeup.png` | `9e23ee9ddb17a98d9cb20f1ccbf94650f44993e0a65099b422d5a243ba7c24c0` |
| `water-calm-wind.png` | `bf6b571bc75df778b862c319010c4322b48d1a1cc6554eaacd869fda07e333c4` |
| `water-storm-wind.png` | `5c9e6192d7f2d4d5a9cb520d4eb45382ae7e412126c85886f9f54f7c728b5758` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `facade-emission.png` captures the same production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. The PBR vegetation, bark-normal and increased plant-candidate count above were included; tree and meadow closeups remain visibly stylized, and the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after the vegetation PBR, bark-normal, plant-density and facade-emission changes; shaders compiled and all 22 rendered images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.