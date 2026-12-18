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
| `buggy-closeup.png` | `16920ca0eca6298c67c77b2510160561f95a07b7c35b4911b79a8cddb064f6a3` |
| `facade-closeup.png` | `31cf19c4c18f6d8dd714ad596f0a51cd422c08c4803f5e7deec68ea707104537` |
| `facade-emission.png` | `e72c1cf7ea5ee69f9f3f86f1e383bfcfab55cb337f947e57b6655bba6dcaf8a0` |
| `first-person-viewmodel.png` | `23ed8ea55e8326eab1c9e83c188b1768f81e567be0237426d01573e4b909ad81` |
| `ground-weather-dry.png` | `23ed8ea55e8326eab1c9e83c188b1768f81e567be0237426d01573e4b909ad81` |
| `ground-weather-wet.png` | `d6b3831bc395fd4ce79a97f1c56fe7679a02b1c281229313264e9539d639e8ae` |
| `guardian-chest-closeup.png` | `c9d126708c1d2c1d5322835b6ccb714c3800c8db9c269ff5ebb990b38791b064` |
| `meadow-closeup.png` | `97752c56a514e84c20fd3eb4a3cc12d93a8f9755401ae77bfd692a8d28dcaf02` |
| `meadow-mid-lod.png` | `838b9beaaeb3e64e801ac18444e923b6a6b41f0f16833d338a76000dce61b61d` |
| `meadow-low-lod.png` | `614de91355271516e773582cc6238852a1ba35292d8dd45f78d3c83ae4afc0c8` |
| `night-sky-live-weather.png` | `7255950602d2ff9a49ddf401348c3a38175ec271ccbdbdade5ce2b8371a0c95c` |
| `night-sky.png` | `962913cb33f4db8d87883f1eb995769ee2753167bcc9416173dcd66d186f76c4` |
| `night-world.png` | `279109a8f6fbc14ce18a5bc52eff65865e77fda8f17142ddffc23caa76a17553` |
| `road-weather-dry.png` | `89219997d06c15f0a7f59e76d0fa667f7ff2e2f6e792fe0f710cce3b11ece244` |
| `road-weather-wet.png` | `813ed097ce3501a475c3b4b095e4dc2d2a9baa1cd179e073d08540b219c5880a` |
| `rock-weather-dry.png` | `cc4c9b4edc4c777c8e01a1a6a369d2fca50cd9f065cea3e828a34c9f52840fbd` |
| `rock-weather-wet.png` | `259862308ddf2773691e3337b50bd643589aeeea7979518416d0639700dc58a2` |
| `sector-landscape.png` | `20ac409000e513fbbd88e83f9dcfc57d18173535cefbe4e0168828b2322f062e` |
| `terrain-relief.png` | `29383e99e316ee7b2fcc5ba4846902f69669ea8215d08d953f6a0b66a3f49257` |
| `synthetic-guardian-closeup.png` | `db1e33518b3b01d7555b1e0e7ebc6e5a5ef197d6b4a5739970e0fad62dd74117` |
| `synthetic-guardian.png` | `929be4291f2b0bb4fb3436e38fcb0677797c38d6b5db3f83c40faf6a452eeeaf` |
| `tree-closeup.png` | `6b44844eee8e6da07fa35718df652e602b1ecd46a2d6e3a83c07508b69c39027` |
| `tree-low-lod-closeup.png` | `6556eb0e1b2a007b4c6df201eb9c911d09f07f6677484df3bd7706bcaf489525` |
| `tree-root-closeup.png` | `ed2604463cf4433b36625c73f4d8374919ead15f8d3eb2a46624981d7b033d35` |
| `water-calm-wind.png` | `4149cb0119fd13347ae8223a0f6abbd690b8c6a22ada2a783168b76b8e18f996` |
| `water-storm-wind.png` | `711f2db9b17c434bfefeb63654645bb5066355491e58f295523fbaade004c0d0` |

The images show actual generated terrain, buildings, vehicle, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `terrain-relief.png` captures the authored highland at 60.3 m with viewmodel hidden; the ridge modifier applies only where existing route/site clearance permits. `meadow-closeup.png`, `meadow-mid-lod.png` and `meadow-low-lod.png` render the same atlas patch at 15,678/9,717/5,304 vertices (38.0% and 45.4% reductions between consecutive tiers); the field remains stylized. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 3,128-vertex far mesh against the 6,445-vertex near mesh; both remain stylized. The PBR vegetation, bark-normal, increased plant-candidate count and settlement-range wiring above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after vegetation PBR, bark-normal, three-tier meadow detail, facade emission, tree instancing/LOD, renderer-range and highland-relief changes; capture guards asserted meadow tiers 15,678/9,717/5,304 and tree tiers 6,445/3,128, and all 26 images were rehashed. The highest sampled terrain capture was 60.3 m. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.