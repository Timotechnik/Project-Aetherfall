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

The software-rendered Unity Play Mode captured twenty-five 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `bb9ee59d50fb4479239e3cae1c62b88c016265539000cbb79bfd10cad5e8024f` |
| `facade-closeup.png` | `80a14fcf17b8b4b8593ea37cceb7c869f6abc23ef5c4fb156d815e18d12b5ae1` |
| `facade-emission.png` | `c6ec1b6c2374cdf73c8da01fb2f8033961912697a59136a9856fb7a171024b3f` |
| `first-person-viewmodel.png` | `e980943a0892bb2bc9f40d749da261e04da1f0834842692235c1dc1b45ff9583` |
| `ground-weather-dry.png` | `e980943a0892bb2bc9f40d749da261e04da1f0834842692235c1dc1b45ff9583` |
| `ground-weather-wet.png` | `f572d7ffa5687071756cd11103314732100342364118096f8b8ac9af7c23a193` |
| `guardian-chest-closeup.png` | `a372c227a45a4ac61fa69ab9916b96e2eda4d8e3fb78539a41357daa62af6097` |
| `meadow-closeup.png` | `b60492a94986e39200502bf5e08ec2a99dae01d43d8062194127e61663cdc4fe` |
| `meadow-mid-lod.png` | `5436a98164ee47c4fbd5c683d7bb80515ee601c5453ac5768238ffbb40216d17` |
| `meadow-low-lod.png` | `b2267a5fedd318b60a2271109b36b162c380869779bf2c713add8d47e3d97881` |
| `night-sky-live-weather.png` | `e3e6acba18d585361040ad53fd116472f6720770e25ae80581a394110ab79384` |
| `night-sky.png` | `21554739347d27d534e760c3564e2cb04d430b365fd626a4f4f3e6af254b0f29` |
| `night-world.png` | `cd8e55c30ac5952c1077ec26cc65ab56c4eb00b67e62bbd275eea0697a38bf1c` |
| `road-weather-dry.png` | `520df1dbaa95fc44a2d9e93db8b948377ca3b9708f42a459c4e87ade557995f1` |
| `road-weather-wet.png` | `26f5f63f49a2436029ca3f55e7e9603fec50a211b9aea236a50597e16413995c` |
| `rock-weather-dry.png` | `d502924647baf775feb88c6e873d9669390107f729e4a74a64052807dce28f83` |
| `rock-weather-wet.png` | `f50b1ae16be44dc416688e03c85aaef75a284409714a55997434a0a4b2310c12` |
| `sector-landscape.png` | `379569c254f115efeea63fc9881f8e48f0b9b063661673fb6ae0102caef5fcaa` |
| `synthetic-guardian-closeup.png` | `413f3677895c17b70a1943281c7ccdd49a57dfd1c36c70e1e9d89c3f416537af` |
| `synthetic-guardian.png` | `fb00a3462eb64c02ec066dcfb60d375fc3a74ed5fe40b3ab4544cfc91507f2b6` |
| `tree-closeup.png` | `1bb0fe1567a5c5e3494df734741bb529c919f0859957cd4c05cef42a35d9f6df` |
| `tree-low-lod-closeup.png` | `24ea5655395712ee6fb051b534268c89bc0d2de64a8683ae00ca5d184cad2a99` |
| `tree-root-closeup.png` | `be36de5040a506aa8faf7350140b7c3fa1e0f8113a01c1bb9e0b7782bf69cd88` |
| `water-calm-wind.png` | `f40f0ad88b6a525c42fa179b5e57ac80d1adef98a26e7ec5a6757084f0890003` |
| `water-storm-wind.png` | `f7460818faa3c9c91cb8dfbc07e037b460222996f7bb12ee23bbd2282b8059f1` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `meadow-closeup.png`, `meadow-mid-lod.png` and `meadow-low-lod.png` render the same atlas patch at 15,678/9,717/5,304 vertices (38.0% and 45.4% reductions between consecutive tiers); the field remains stylized. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 3,128-vertex far mesh against the 6,445-vertex near mesh; both remain stylized. The PBR vegetation, bark-normal, increased plant-candidate count and settlement-range wiring above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after vegetation PBR, bark-normal, three-tier meadow detail, facade emission, tree instancing/LOD and renderer-range wiring; capture guards asserted meadow tiers 15,678/9,717/5,304 and tree tiers 6,445/3,128, and all 25 images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.