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
- Broke up shoreline foam with the water shader's existing broad/detail noise and wave crest signal, avoiding a nearly continuous foam band without adding texture samplers.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured twenty-one 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `1903e4742201953071070f37776f56b54e2061bf0d999a9f7d32e940f6639252` |
| `facade-closeup.png` | `89e29294daeaf866b91e419b54ed895307447cd3162808b61b52b87078b6021d` |
| `first-person-viewmodel.png` | `36b8f3a71f640369f5fe6cb23972b2442a925bfeb5b7a28d65eac39aecb6fc54` |
| `ground-weather-dry.png` | `36b8f3a71f640369f5fe6cb23972b2442a925bfeb5b7a28d65eac39aecb6fc54` |
| `ground-weather-wet.png` | `9ef84c200f28ae3e6e43ab9c3535e56263629c08eec29e16c2778f294a8bc9fe` |
| `guardian-chest-closeup.png` | `cd494efcdbea834c2139b99ce9aebd40669199ee2bb69ed3fdd915da6dfa9090` |
| `meadow-closeup.png` | `44836ac2729dfea57ddb0cd869558bb9d96531cbbbc77f58c54dc5eca59053b7` |
| `night-sky-live-weather.png` | `51c4c0e99949078361d4722dfeca7cf0aea3c8d20deedf92881e01ba06fbe309` |
| `night-sky.png` | `30ea046aac7ce649e38555760016cfcb1b618dd01abb69b3a8b19931dfec21f8` |
| `night-world.png` | `f3d27a66ea38696a86bdf17446d8d3aed6ea0c8089c7ccdcb4fcf150593c05e8` |
| `road-weather-dry.png` | `6ef345ff610994ce7c6f26a02d68fd6ffb05389456a654777fce48a31d916ba2` |
| `road-weather-wet.png` | `edc00a39f72e275943e2c5206779f03ab68a4efbf01276b1aec6aa970a24763d` |
| `rock-weather-dry.png` | `8b011a8519b710a52bf0739781edaa9ac515706847ab4fb7ac9029702829077d` |
| `rock-weather-wet.png` | `9fc30bb39341b0d77b17de1ac19d99340eb552cb05424001aeb77508b041601c` |
| `sector-landscape.png` | `708d3f7da5f80996c336cb9c264bf574286647bc190591fc30975a9f96161ba4` |
| `synthetic-guardian-closeup.png` | `2a6e35e8c512bccc820c9d92fa5c1ab992634049c7abb31d4bf560d30280e241` |
| `synthetic-guardian.png` | `b15c5e28965ab690de40562e062d5c67fa07961d02fe16c329021fd304e77ac1` |
| `tree-closeup.png` | `12e865fb9c2295a7111f18f6b9255c53163bad077bec4da9c6cf70bd0c44e404` |
| `tree-root-closeup.png` | `c961c4f43f8cc9ef1324d26bf53b0f40aea3124bc76032f82879591150438860` |
| `water-calm-wind.png` | `abb0f7206194fda5a4fb38783b2775c7e39b14eb3e30381ca609716ab7b995c8` |
| `water-storm-wind.png` | `cf81dd0e4c86423f8e377e85a0bc5e9e5b4243dd214a49d273f1dc825c3c63e4` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. The PBR vegetation shader and mesh changes above were included in this capture; tree closeups remain visibly stylized, and the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after the vegetation PBR change; the vegetation shader imported without compiler errors and all 21 rendered images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.