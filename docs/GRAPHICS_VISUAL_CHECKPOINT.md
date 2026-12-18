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
- Curved each procedural leaf across its own surface normal and widened regional crowns and leaf blades, filling canopy gaps without adding vertices or triangles.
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
| `buggy-closeup.png` | `aeefe7ef82709475767d3960b72d028246893fc1e66575c7d69e275037975f6c` |
| `facade-closeup.png` | `5f66af06a85e5b6a653f35fa827cf38d8ce5864557925d0516f5795737fce85e` |
| `facade-emission.png` | `15d100b91f26f7c1627922f1f0b0c65b446c115f5ccb469f83602817a644d1c3` |
| `first-person-viewmodel.png` | `8ecf3dd7ad7b262dcd3707c791cd81b12b97347d0bfbfbf22ae59a3565413ae8` |
| `ground-weather-dry.png` | `8ecf3dd7ad7b262dcd3707c791cd81b12b97347d0bfbfbf22ae59a3565413ae8` |
| `ground-weather-wet.png` | `dcd151858b0bf9c040c46a83baa21de113c448f9f1aedf0b15ced39737cbaebe` |
| `guardian-chest-closeup.png` | `6732dee2f9448dfbc33a4fd73d6773bad8f664e338c2ca5a1067e9305eb7e0d9` |
| `meadow-closeup.png` | `6b090c6a01f4083545c92c835bf658654554b16aa9c1b8f4b220e51e31e833b2` |
| `night-sky-live-weather.png` | `5bb167610397b91528b4fb53418905979bb7ce265692815fbfafb939c92fd58c` |
| `night-sky.png` | `ad2788c1d27cc8b9ff1f88a698df62f3cba4ca812f77f225db10ede65df6819a` |
| `night-world.png` | `85b72c88de354cdefee8f593c327993cbdf103f4b09a1f573f9b1cb79a0da62f` |
| `road-weather-dry.png` | `15ca08a5ae5831999f98bde680fb0345224d63a99a52aae2a06910b45e1dbecb` |
| `road-weather-wet.png` | `fdd9cb58dcc8ff7054c9d2cdbf076779a99a4719130255123462ff013aa4e8bc` |
| `rock-weather-dry.png` | `de08e1d8c4a4e5dfd0c8e8997af986462c59968dd09e49afecbfe6982bf2c9cd` |
| `rock-weather-wet.png` | `7e3581ed7de769fdc28519e26126962bf084f76ddc56f0413578b87356b2de41` |
| `sector-landscape.png` | `9c6424e3f98cf1726ac2180056a6f803166eaead57de38b33d74785a3655e38a` |
| `synthetic-guardian-closeup.png` | `25f12e527dbf49cce9df1360c06a91f87a86c2c28c1d74e08484ebd6d175f33a` |
| `synthetic-guardian.png` | `69d0adbbe3ec018c37c8e7d7dfacf72d381cfca931673aad670d3be76cd52b04` |
| `tree-closeup.png` | `5e753c743ebc61f6042ed083054cb8bb25ebb9a00d181d4ecccde4f67968c40d` |
| `tree-low-lod-closeup.png` | `0e177c70e773d8dd59be6d27ee5c38c0e360fa6e24893eb3bfa8a10857ccf3f2` |
| `tree-root-closeup.png` | `d5d72761dcb126678670a4460bb6a4ee8bc2a4acb81a1ebed22920fec3e52e98` |
| `water-calm-wind.png` | `3a717d3f6a9e7e78f0b224954b9f6ee814bff938299cef3276a4f5a78e1b7294` |
| `water-storm-wind.png` | `bd237aac79ded1096190af1bc053dae647309aba8cd7c056008ed8650095e3df` |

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