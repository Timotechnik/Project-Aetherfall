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
- Registered each settlement architecture root for renderer-only distance culling at 900 m in quality mode and 620 m in legacy mode; mission colliders and interaction actors remain active.
- Registered 20 static sector structures, the central monolith, 15 crystal props, six lore terminals and three upgrade vaults with the render-range system; their colliders remain active, while dynamic crates, enemies and the player-controlled buggy are not grouped.
- Curved each procedural leaf across its own surface normal and widened regional crowns/leaves, avoiding the previous world-up-only bulge and narrow canopy; the existing shared tree mesh, leaf count and triangle count are retained.
- Changed vegetation to Unity Standard PBR, using the existing UV2 stem mask for distinct bark/leaf roughness and the shared regional wetness value for rain-darkened, glossier surfaces; geometry and wind motion are unchanged.
- Connected the shared periodic bark normal map to woody tree surfaces and generate mesh tangents for the Standard shader; leaves retain a flat normal. The material reuses the existing 256px bark texture and adds no source asset.
- Enabled GPU-instancing variants and shared-material instancing for cached tree meshes; the live capture asserts the renderer flag, but no draw-call or device-FPS reduction is claimed.
- Added two tree `LODGroup` stages, keeping the trunk collider on the shared root; the captured region-0 variant has 4,450 near vertices and 2,174 far vertices (51.1% fewer), with no measured device-FPS claim.
- Broke up shoreline foam with the water shader's existing broad/detail noise and wave crest signal, avoiding a nearly continuous foam band without adding texture samplers.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured twenty-three 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `59277202daab99756e3e31b8c5fc5d8fcc5f55731d42d9711d57a81e94de8ba9` |
| `facade-closeup.png` | `85496a170501be5e47f36f24a2a6f514626a680e75d851316c2e349dc8703d1c` |
| `facade-emission.png` | `7cfb29ad6aa5fd4937eadf18867aa3a7ecb68d9aa7749ac4bcb25e0dfb48e0e8` |
| `first-person-viewmodel.png` | `8878903b7da7f5bc79924c53b0c5ee6602af20fda223d03f60b87a30e470019c` |
| `ground-weather-dry.png` | `8878903b7da7f5bc79924c53b0c5ee6602af20fda223d03f60b87a30e470019c` |
| `ground-weather-wet.png` | `429444f87f3b77a0262aa42044b38ef844fd04fa488ccba55b7e2e2f380043b0` |
| `guardian-chest-closeup.png` | `cd23214b1367912bbdd9315e0fff65f75d8a2673768101958017bdf53837901e` |
| `meadow-closeup.png` | `dfc66aa260ca9072533945e3d1ec96fca943e838560e81f11cebf1a2a74efdc2` |
| `night-sky-live-weather.png` | `b214c96da93acba8a349fa4c576e7019ef31fc16c91f8928d565da2f4cb763a8` |
| `night-sky.png` | `db20b6e7dca5c439a1ea93b9f8c04b33325770dbf9b27ba6177edb4a714dfa2f` |
| `night-world.png` | `1a662502d659004898873a46a1b944270ab632979ac1a124b3c3b9fa685984cc` |
| `road-weather-dry.png` | `7724995e0992c76f8a195ca99c5139a17fb397dc2a86c21e7a5f0bd29200e1fd` |
| `road-weather-wet.png` | `4b540db516ca4e1e29e51d8b28945894c7263d5e80ff9010a3358c3d2ea97335` |
| `rock-weather-dry.png` | `1dd2ce4ea13e276989bd2215332e05d55be295e8a869c228886fc95161d9770c` |
| `rock-weather-wet.png` | `15af7c7be9b286c2a3d7329a8208c31fcc946c61e79f67b44c415913982083c6` |
| `sector-landscape.png` | `4d63c159783e59c72775b01a66812ebe7f2116c0c425cf81bbfba98a21bba8de` |
| `synthetic-guardian-closeup.png` | `47dd194f094fff8d1cf7510a3b9e6be5a9782746e464b7bd583f9d48ad3f9574` |
| `synthetic-guardian.png` | `ea89abbb599d530580d92fe2113aa1b24da2c3ffc82490ce7b843859cacbfb26` |
| `tree-closeup.png` | `3bf44ef9abfa51ea96ed5eb7c0fa69fc2015a8b6487bf588dbe083669d3c3b93` |
| `tree-low-lod-closeup.png` | `6af5b16a42f4198486d77710df66d70fd4fa59a7e023d263903d2cc125f16a1d` |
| `tree-root-closeup.png` | `ee1409ba5ee1496f5e1d42398f30d714f7072cb5a52910de5dcad32547d06d0d` |
| `water-calm-wind.png` | `4360e1ccc2f02ac4fc60c7f35d706a46da069a9a8f6baffbaf4528dc4550e58e` |
| `water-storm-wind.png` | `dbb8711e79f47b5a4fadf3937936e5bf4d760177cb57ad0bc494c3af7165b8ec` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 2,174-vertex far mesh against the 4,450-vertex near mesh; both are visibly stylized. The PBR vegetation, bark-normal, increased plant-candidate count and settlement-range wiring above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after vegetation PBR, bark-normal, plant-density, facade-emission, instancing, tree LOD and settlement-range wiring; the capture asserted two LODs and 4,450/2,174 vertices, and all 23 images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.