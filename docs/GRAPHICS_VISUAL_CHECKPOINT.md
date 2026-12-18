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
- Increased the quality terrain mesh from 7.5 m to 6 m vertex spacing (320×240 to 400×300 cells) while keeping the same 2.4×1.8 km footprint and 12 world-space tiles. The legacy 15 m profile, terrain-height function, cleared mission/drive corridors, and collision-mesh source remain unchanged; quality-mode terrain triangles increase from 153,600 to 240,000.
- Added a meadow-only three-segment grass blade with tapered base and tip, a gently curved centerline, deterministic 0.018–0.028 m half-width variation, and per-blade color variation. Tree, fern, flower, and shrub foliage keeps the existing shared `Leaf` geometry; plant distribution and colliders are unchanged.
- Widened the existing terrain scarp transition to at most 0.34 normalized bank units and added a small highland scree toe; the `MeshCollider` follows the same smoother terrain mesh, and mission/route clearance remains in `Relief`. The sampled 60 m analytic cross-section model's peak gradient fell from 5.45 to 1.20 m/m; this is a profile model, not an in-game physics measurement.
- Added broad dune-tone variation to the existing sand blend using its already sampled macro-detail channel; no new sampler or geometry was added. The software capture shows the variation but the wide sector remains sparsely populated.
- Replaced the five blind settlement rear-facade plates with dark glossy PBR glass, sill/header frames and crossed mullions. A shared, instanced Standard material is destroyed with the other visual caches; all window-box colliders are disabled and the original solid wall/collider remains. The facade capture asserts exactly five panes and their material/collider state.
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
| `buggy-closeup.png` | `dba2d348a82ec15b5c2b039371be1a3c7ba5bf9a90bb8668ce1434458ed96388` |
| `facade-closeup.png` | `8505d6acc2705b15313149114185050fc6f1edb69204475defd9c622d69a99a7` |
| `facade-emission.png` | `f47a508d4f4e77821ad70aae7ba790a83499ebd686d9022337a92dce41f30f19` |
| `first-person-viewmodel.png` | `8e90ed1118c4bccfd9d7e82f48d6bb481499c645a07727b14aaff6c6838c2753` |
| `ground-weather-dry.png` | `8e90ed1118c4bccfd9d7e82f48d6bb481499c645a07727b14aaff6c6838c2753` |
| `ground-weather-wet.png` | `31a341e61361f9fa9b5215bb8e014f74ffaf31a41c66c7a269468823d70b3704` |
| `guardian-chest-closeup.png` | `363c8aebec51d93967b184efd455736b7ddf867e9bc0b89640dfb55700fc5480` |
| `meadow-closeup.png` | `6455b8d93c9158ef89925e30b30137f3f864c29a975559cd6621c39028c8aa15` |
| `meadow-mid-lod.png` | `6b5a19c77b9c5673a63a92820f5901262f70f3720922c7f1fa1a3da09730caa5` |
| `meadow-low-lod.png` | `62f203e85959355b3f626a23a719648c22a4ecf5df3f0f182d91509ec22b1526` |
| `night-sky-live-weather.png` | `3f52f472507249f7ed49afbd9d9bb6b47d5b6e0376d3382024a668671e669946` |
| `night-sky.png` | `f2721f878fe0852a8e233c20288f68f18becbd66d76fb1396e975caacf400722` |
| `night-world.png` | `8d94c5993d134d4f6b916f0002157021b19ed813afcf85436c773716914a3e61` |
| `road-weather-dry.png` | `35c50143e860c140b72e2171c403e3284f2a7ede65a71ebd09980be3a41c2e1e` |
| `road-weather-wet.png` | `110060b33269c57cd86c08dcdcc38b618728c525b33cb395220f8108989d7694` |
| `rock-weather-dry.png` | `b18749d8ad3b5b1105c16fd9f5038101f521d77b7c79e033fed6e7436d3df1a9` |
| `rock-weather-wet.png` | `ce1790f08abc6d468d459f44468e80b867a85dff4ce96ef916eea9c6c9cb6254` |
| `sector-landscape.png` | `9abe1597b7bb81b29a06122eb71302101ec438c06306e292e00704d0014683b6` |
| `terrain-relief.png` | `ddf6a429de1515412a66b89b5a3c7ee605970e1f2c7214247e40f9fbacd2e904` |
| `synthetic-guardian-closeup.png` | `1efcced5eaf02ef9c8060411ff58697ccaa9c325587b57261e354beaec9dba11` |
| `synthetic-guardian.png` | `813e2d8d118e924fff386f9119a69edfe8d713534c182704feae4fe67a1366db` |
| `tree-closeup.png` | `3b1ad7461de874b319b319d372a4de98207fb136d337fd819d497e2070290778` |
| `tree-low-lod-closeup.png` | `57d6a521eecd7b5152645dccd6365b201cd861e7c82f1d8c647a75ed0e29fcc4` |
| `tree-root-closeup.png` | `df1b044a7e1917233043538a458078d117e0c4a72f151b736215a3a4747abe11` |
| `water-calm-wind.png` | `2294c3fe4a43287f8cac4eb03dd7cc881348992d3e66faa5634994c8f54dffc1` |
| `water-storm-wind.png` | `90e554dd5bc69082309aa10a9860f2d0053b4bd51caaeaeb87694c136824fae2` |

The images show actual generated terrain, buildings, vehicle, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `terrain-relief.png` captures the authored highland at 60.3 m with viewmodel hidden; its subtle, macro-warped stratum shading uses the existing rock weight and does not alter routes. `meadow-closeup.png`, `meadow-mid-lod.png` and `meadow-low-lod.png` render the same atlas patch at 15,678/9,717/5,304 vertices (38.0% and 45.4% reductions between consecutive tiers); the field remains stylized. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 3,128-vertex far mesh against the 6,445-vertex near mesh; both remain stylized. The PBR vegetation, bark-normal, subdued terrain strata, increased plant-candidate count and settlement-range wiring above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode compiled and captured all 26 views after the terrain, tapered grass, glazed-facade, scarp and sand-shader changes; the guard verified five shared-material glass panes with disabled decorative colliders. Terrain and sector captures were visually inspected: scarp transitions are broader and sand variation is clearer, but the sector is still sparse and the look is not photorealistic. Terrain relief remains 60.3 m; the checker asserts meadow tiers 15,678/9,717/5,304 and tree tiers 6,445/3,128. No C# or shader compiler errors were logged; the existing TagManager parser warning and unrelated QuickSearch `ArgumentOutOfRangeException` remain. Headless FMOD has no audio output device. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed after the terrain profile and shader changes. Static terrain topology reports 38,400 legacy and 240,000 quality triangles with exact tile coverage; the analytic scarp model reports 5.45→1.20 m/m. These checks do not measure actual FPS or physics. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- The sector landscape still has broad, lightly populated ground areas; regional rock/outcrop and environmental-detail distribution remains to be implemented and visually checked without intruding into mission or travel corridors.
- HUD pixels remain unverified: batch `ScreenCapture` did not create `gameplay-hud.png`, and the non-batch Xvfb attempt timed out during LicenseClient/GTK initialization before Editor/Play Mode. Physical PS5 controller and Android-device tests, Vulkan/GLES on-device shader checks, collision/route playthrough, and measured Android FPS also remain open; no 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.

## Continuation checkpoint — 2026-12-18

- This section completed: denser quality terrain, profiled grass blades, five PBR-glazed settlement windows, a smoother terrain scarp and broader sand macro detail; captures and collision guards were checked. No APK was built, per the graphics-first instruction.
- Next: implement deterministic, region-aware rock/outcrop details in the existing world-generation path, respecting route/site clearances and the terrain's collision model; then inspect new landscape views and rerun route/performance checks. Keep Android build, on-device rendering, FPS, and photorealism acceptance open until graphics implementation and target checks are complete.