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
| `buggy-closeup.png` | `be09ad9377e29f8b1fd8f6ed679da6688994aebc4afd42b6bf2f14ac0aed29fb` |
| `facade-closeup.png` | `307e5fa9ae1dc91e7a4714eab886e75334629a3ad779ded38a7490fcd37c0304` |
| `facade-emission.png` | `d4f7fd69f9618fb2aaca638551a25fe6ac5ceb338aabafc5f4bd093f8a4c0f2b` |
| `first-person-viewmodel.png` | `046866273adf7c373a08adb1ef2aa409ce6959fb0eda071855ee127bbc30dc8a` |
| `ground-weather-dry.png` | `046866273adf7c373a08adb1ef2aa409ce6959fb0eda071855ee127bbc30dc8a` |
| `ground-weather-wet.png` | `18ac8ac301fd8117e65a6e925f76c8b9ce86cb05528705de1f8874447446eb4e` |
| `guardian-chest-closeup.png` | `98ac52a3ac4b0d95020e0e1e0d226c037947aec5ef4fe2a911a3b728e1a95629` |
| `meadow-closeup.png` | `5b9d3703263a24b22aeb191d35dc9d5564f8377fc67a0e684456b8d9d71c8071` |
| `meadow-mid-lod.png` | `b9299d27563f914b30f2cf861d3310e8aa09a89a86d532bfe5982085aeb2a32d` |
| `meadow-low-lod.png` | `ad2825d31843d27e03672c64c6a30163e9ae6147c66b00b9f323abcf573cab02` |
| `night-sky-live-weather.png` | `c534af3cf1a166e62f2034ab0fa8c4fb8a0fa77c4b27f55ba27c693dbe69d775` |
| `night-sky.png` | `f8f4ec272802877340cdbe9b6703f2a24a68701f5ef297550803605ba9bb77d9` |
| `night-world.png` | `6aa597d5903ae7fa659dbfbcd9df2e8e5780534c2ceca8957ae938c07ecbd91a` |
| `road-weather-dry.png` | `427c00b7052a63fd7a31574b7115f1e3fc21e851d01d85ff2189cd4de84c5474` |
| `road-weather-wet.png` | `adbaed190e648cc4ee4bc5a9746b17bcf39dfe397c12152251eb59c8e7f26657` |
| `rock-weather-dry.png` | `f29ba4c609f73849d424e2e64ff07dd2f3ed7ff4f470944da8633f65565fb491` |
| `rock-weather-wet.png` | `ac02334121db3839aa82b5f06ecf5b23fa51f8eab266c3ffdcb80f7ad469dc48` |
| `sector-landscape.png` | `9b1288bc1127df8830902b70feea9b9ef71bd2c689bfad1e5fa4e9a0d7e852d3` |
| `terrain-relief.png` | `13cb39d37039fff40004969b2e81b11761d1e9c50bd09522152c6ebf45f413d9` |
| `synthetic-guardian-closeup.png` | `0eae596cf13a8bce4a25a4c804c38eb8c7786835564c55deaf4b4f586c461472` |
| `synthetic-guardian.png` | `4bbd8fb98a00faf635c8fccb808dd1b70b78afc0315d4380f8f89fb0475e12ea` |
| `tree-closeup.png` | `85958184f8f2ea397bca00701093b33163dd8db978ec20bd87cd54d58827a289` |
| `tree-low-lod-closeup.png` | `7458daf24aca8d639a6f7f1438dbb583fa2cbebfff11beee8780ba650fa5c0d7` |
| `tree-root-closeup.png` | `ab58a0913d62da8d113522288c03816e4c67f67c6d01c7b9455c68fc3c56e5b5` |
| `water-calm-wind.png` | `93f7d820934cb6f1b62176c10fdca68d47dcb0479d474ae6bd2f91941202df31` |
| `water-storm-wind.png` | `30c2e95c3f5153a9af8a48117ad9418a29bd30b9f5a4c86362ce1e0bdf526dc6` |

The images show actual generated terrain, buildings, vehicle, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `terrain-relief.png` captures the authored highland at 60.3 m with viewmodel hidden; its subtle, macro-warped stratum shading uses the existing rock weight and does not alter routes. `meadow-closeup.png`, `meadow-mid-lod.png` and `meadow-low-lod.png` render the same atlas patch at 15,678/9,717/5,304 vertices (38.0% and 45.4% reductions between consecutive tiers); the field remains stylized. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 3,128-vertex far mesh against the 6,445-vertex near mesh; both remain stylized. The PBR vegetation, bark-normal, subdued terrain strata, increased plant-candidate count and settlement-range wiring above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after vegetation PBR, bark-normal, three-tier meadow detail, facade emission, tree instancing/LOD, renderer-range, highland-relief and terrain-strata changes; capture guards asserted meadow tiers 15,678/9,717/5,304 and tree tiers 6,445/3,128, and all 26 images were rehashed. The highest sampled terrain capture was 60.3 m. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- HUD pixels remain unverified: batch `ScreenCapture` did not create `gameplay-hud.png`, and the non-batch Xvfb attempt timed out during LicenseClient/GTK initialization before Editor/Play Mode. Physical PS5 controller and Android-device tests, Vulkan/GLES on-device shader checks, collision/route playthrough, and measured Android FPS also remain open; no 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.