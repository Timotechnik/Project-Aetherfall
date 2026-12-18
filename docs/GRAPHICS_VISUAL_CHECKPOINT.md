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
- Curved each procedural leaf across its own surface normal and widened regional crowns/leaves, avoiding the previous world-up-only bulge and narrow canopy; the existing shared tree mesh, leaf count and triangle count are retained.
- Broke up shoreline foam with the water shader's existing broad/detail noise and wave crest signal, avoiding a nearly continuous foam band without adding texture samplers.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured twenty-one 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `e162ff6d8f625be9e2b532acfb32754588260ec17d585223cb50ab2f38284c95` |
| `facade-closeup.png` | `6f15a28bfdb1c9fa2386f1812e26c504252dad52c9f52ecb7e52be2ad2365397` |
| `first-person-viewmodel.png` | `76fbdc7e5ce9f0eaeef3cd6e36339d73e22ff514272b2370873b56d43f1e834f` |
| `ground-weather-dry.png` | `76fbdc7e5ce9f0eaeef3cd6e36339d73e22ff514272b2370873b56d43f1e834f` |
| `ground-weather-wet.png` | `c98982eab1dd5ca0a6e39165f93e446d53213679e782cb94f9fff703ecc67036` |
| `guardian-chest-closeup.png` | `db5da5352e7dd7a81b7c79340b5371306040da95067db457a38ec89df725991a` |
| `meadow-closeup.png` | `3644f43912d356543cd681b0e7246e394108dcc1c74730f26844eeed59dbe9d4` |
| `night-sky-live-weather.png` | `a0a615def5c1b53af21fecc115635ab37b7c7dea4ff6f8f578b6205db631a7b1` |
| `night-sky.png` | `b4095e996899e7afa48bd872cec85957f56b580185f4500471f1495d2686670d` |
| `night-world.png` | `5f75d74f80d038daad6720c3371eef45dca3efba540b7114c118385366b4d22d` |
| `road-weather-dry.png` | `9c158311d211cf87d858ad70821e7a1703b4020e0e4a14898da55a26bb5bd5a5` |
| `road-weather-wet.png` | `a11fc4fede5596bfd493ad282b29d3f8e7f3f873fc917bb45686c56dc7b3f7fb` |
| `rock-weather-dry.png` | `0287d7b860ddbe74082dc78e66c3490d62e99ad20052a02dac083185c5544d8b` |
| `rock-weather-wet.png` | `e06eb46ad4f5c0f1ccd7021fb0d801fce859b44c27318df89dab668677ffef12` |
| `sector-landscape.png` | `77589fe6dc4f8ae8115c5f0a5500e9ad5fdf4ebb16b80ae1585eeaa69eb2534b` |
| `synthetic-guardian-closeup.png` | `3d2972aa398bee58254b7c4909fbf9c0deac51b6e046cae06da1bfdb5f077952` |
| `synthetic-guardian.png` | `b98ff1d2b8e3e46a63819323cb5e81353f1aff412829e5f9ee5dee09d18855da` |
| `tree-closeup.png` | `e96e7bf5dc01bf38e6ab87d0187ba5d61997eb5307088da0feb7415fdafe319c` |
| `tree-root-closeup.png` | `950a2af521a3639c6c7d01de284296ea329f152cb2b09d707d76d68f7bbf2026` |
| `water-calm-wind.png` | `7438305cc00716ce2a9baeba576a9dee0bd60900621a607241ec800314df0ff3` |
| `water-storm-wind.png` | `d34cae639a5013566c85462b983474ca83907cd3903c5e25b2bfe8fd3b77d7d9` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. The water/foliage shader and mesh changes above were included in this capture; the tree closeup remains visibly stylized, and the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after the shoreline-foam and widened-canopy changes; required shaders imported without shader errors and all 21 rendered images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.