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
- Added distance-tiered meadow patches: quality-mode inner rings retain 19×19 sampling and eight plant candidates, outer rings use 12×12 and four; legacy remains 10×10, with unchanged collision geometry.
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

The software-rendered Unity Play Mode captured twenty-three 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `73d52f13851b7cf14637962c6258918fc362f0787c87c65fcbdc642250b3380b` |
| `facade-closeup.png` | `a8359ba676389193379943d58cadcd915a9293c39d6b4636af683914e9d9a0ac` |
| `facade-emission.png` | `5c5b5d8bfaa23cd2a37c478c029ae95bac1c4d1ab9a943a0802d06de687a7be1` |
| `first-person-viewmodel.png` | `cf062ec6d72adb008be8ff918c1a739eeb9a27563b43a16c90ff7bc869f22946` |
| `ground-weather-dry.png` | `cf062ec6d72adb008be8ff918c1a739eeb9a27563b43a16c90ff7bc869f22946` |
| `ground-weather-wet.png` | `d6431812c7d5ee783fc64924eabe7214e5008aa8d2fa5125b75ffd480f235bb9` |
| `guardian-chest-closeup.png` | `09c79a441e3033dac204bae9cadf4fafdde5a7522605450381fd0ab19bdc967a` |
| `meadow-closeup.png` | `75c80f234e661eb897228c8f7f2e94ef080341f545b19b0499c0c30a284aeee6` |
| `night-sky-live-weather.png` | `ef569bb47746c963eaf16a4b958c1a986ac278541609fed394ad933df5fa9b6d` |
| `night-sky.png` | `431df4cf07ae5a44bc7d6946bdb446a9e34ce52c1675dca3677d9200535db99d` |
| `night-world.png` | `40365a83070aa6ed6e4a004b9b047e9d0f1d12f59aef8ed76a79fa8d5347db89` |
| `road-weather-dry.png` | `8d2427367e6f8d671ddff43f16045984f41420ca9e3373679da11b786060d2e3` |
| `road-weather-wet.png` | `27ae2267e78068743c776c4cabef773d6b4d81fde02f917ef62987a1e8918ecc` |
| `rock-weather-dry.png` | `dc1599d37b451e5d984698ed5c14a41ececbfc6e23348f34b8357caac2cd163b` |
| `rock-weather-wet.png` | `a7af1e7d2f2dbcd74bbf2992e8f83312a0c48aa667b46f813fc61516ba8e476f` |
| `sector-landscape.png` | `6cdd216fbb8cb0e467b4680ce1b55eeddd5f22b644b7bae0b43e546cf50bc127` |
| `synthetic-guardian-closeup.png` | `24e5c65d3206768a6a5b24cb7e403411053be8a5f8cbc13abbabfd413baf1634` |
| `synthetic-guardian.png` | `4588292f90371382548ee4eb824872b063358b8e37b2bee19f39cb3995a5c465` |
| `tree-closeup.png` | `35f82a1eb5d4c53b3eb8ce83a5ab6e02395fec8ddd1d097ef9ead1edd7b7d51d` |
| `tree-low-lod-closeup.png` | `5a37f779daf2cfbd095fd79f070bbaf2aa296c11b8df29c7385c430961b2c077` |
| `tree-root-closeup.png` | `0797f02fdc5409a7a56d6acc67dfb526a5c8524282837279ab602d77fe2ee301` |
| `water-calm-wind.png` | `6a4ab599ddcdbaefdabc41c93385991ca0f8cbc366b8a3753cf64203ca70438c` |
| `water-storm-wind.png` | `448152ca2519ddf0c08b6b5daebe77ee7500120810b5a6d5878c257b1f906ccb` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 3,128-vertex far mesh against the 6,445-vertex near mesh; both remain stylized. The PBR vegetation, bark-normal, increased plant-candidate count and settlement-range wiring above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after vegetation PBR, bark-normal, plant-density, facade-emission, instancing, tree LOD and settlement-range wiring; the capture asserted two LODs and 6,445/3,128 vertices, and all 23 images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.