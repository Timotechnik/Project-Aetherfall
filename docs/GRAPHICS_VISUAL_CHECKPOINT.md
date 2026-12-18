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
| `buggy-closeup.png` | `075411989fe86dd4b5cdcaa0c19da65bdcd506505d94219906112edfedfcb8a4` |
| `facade-closeup.png` | `139c8f8cbe7e90f1dff6e3520616d71781848eb278484b368d26352915aea49e` |
| `facade-emission.png` | `1ba92dc7338866d5e2266060b072ab3bb62008f9dab0cf3e4712f88c5f30ff2e` |
| `first-person-viewmodel.png` | `10383a4a3aac74a7b57c823b540208622dde6cc8b11d07fe00aa45a2a8bf7582` |
| `ground-weather-dry.png` | `10383a4a3aac74a7b57c823b540208622dde6cc8b11d07fe00aa45a2a8bf7582` |
| `ground-weather-wet.png` | `5433aeb03d3b18abbb1b43f7b8cda7fcc67fc957093a20cd85ee67cd48bb7405` |
| `guardian-chest-closeup.png` | `770833abf3a970d57b7f276c6da22ab88c1614a720e483e22a621c1ba2c0bcfb` |
| `meadow-closeup.png` | `300a680cf9d615fa08f20b3d6cc6cf17a3ca6e58a3480ef03dfe4fabc9a15587` |
| `meadow-mid-lod.png` | `8f8d905c34f5546e931d55da07b8f1771978aa773b74e3902d04601b97e0f52e` |
| `meadow-low-lod.png` | `e28881fb53c84789b02d49e1faeff6e51d107550542fe2604a2f0ec3b3452201` |
| `night-sky-live-weather.png` | `c91b10b36f9027a8146a3a5273c762d9f57cbb85655989447c19fcc4df3ffdd8` |
| `night-sky.png` | `cae0db4721a124a85da600247a5cd0a6341ed2014c85b1d1a7dd95b52c18f10d` |
| `night-world.png` | `aa25f5248ff3cf54cfb5ea104ec2e7c41d08b2825040feefb7cccda18675ba18` |
| `road-weather-dry.png` | `01b9489e9a2a1844ce9f0e007cae8af0625efe9b747ddb726128d49bc6f0d8dd` |
| `road-weather-wet.png` | `8a4db70f64cd03fe309b668117258b67c88fdcacefe47a5612e52af900e099b4` |
| `rock-weather-dry.png` | `f740366ac62031cccb6a0a650e9353f80537953723c206a267e2a8039b5a7afe` |
| `rock-weather-wet.png` | `8f7d6ea470449fe0c273c7ecaf31b6913c4164b68ee81da58d5da3cb1e7dfcac` |
| `sector-landscape.png` | `2f03806f60b53a32a2275c802562d2e91d6def61e1b3b0d8125363c7edac01ee` |
| `terrain-relief.png` | `515ecd9a25bb54b8d98a51a9c7378a820552d4482fb884506fcaf384c7171ce1` |
| `synthetic-guardian-closeup.png` | `1a95c318fe5131c85158f9568e07d73756e45ac7a0863f92d29b9fb064df13fb` |
| `synthetic-guardian.png` | `635f90fe953e206caec6ffa5ef89959ebd95fed2f46c0be2c35850d2b4868818` |
| `tree-closeup.png` | `8c57a3c2e307c2b20aaa9a9224ed30e146022870a1df5b3da3ac1dfdbd5de85f` |
| `tree-low-lod-closeup.png` | `efeb8905f784bf76f3fd61b7fbffdbaab187a8124fbf50bdef0c6e480b32bce5` |
| `tree-root-closeup.png` | `35175cc9b8c42e0c4331a78239a8b3829011964f548abf6938a56f5021e5a877` |
| `water-calm-wind.png` | `759239d5303119b978bbca974537b0779a3a8dfd27aa44d43460b78c854218b8` |
| `water-storm-wind.png` | `05f681bf9060169b4fbf7741205a6f9911e9bee3b09603754641f3a73ac90798` |

The images show actual generated terrain, buildings, vehicle, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `terrain-relief.png` captures the authored highland at 60.3 m with viewmodel hidden; its subtle, macro-warped stratum shading uses the existing rock weight and does not alter routes. `meadow-closeup.png`, `meadow-mid-lod.png` and `meadow-low-lod.png` render the same atlas patch at 15,678/9,717/5,304 vertices (38.0% and 45.4% reductions between consecutive tiers); the field remains stylized. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 3,128-vertex far mesh against the 6,445-vertex near mesh; both remain stylized. The PBR vegetation, bark-normal, subdued terrain strata, increased plant-candidate count and settlement-range wiring above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode compiled and captured all 26 views after the 6 m terrain and tapered grass-blade updates; the meadow close-up was visually inspected and its mesh remains stylized. The terrain-relief and sector-landscape images are also visual evidence, not photorealism acceptance. Capture guards asserted meadow tiers 15,678/9,717/5,304 and tree tiers 6,445/3,128, and the highest sampled terrain relief remains 60.3 m. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture. Headless FMOD could not initialize an audio output device, so this run proves no sound playback. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed after both geometry changes. Static terrain topology reports 38,400 legacy and 240,000 quality triangles with exact tile coverage; the checks do not measure FPS. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- HUD pixels remain unverified: batch `ScreenCapture` did not create `gameplay-hud.png`, and the non-batch Xvfb attempt timed out during LicenseClient/GTK initialization before Editor/Play Mode. Physical PS5 controller and Android-device tests, Vulkan/GLES on-device shader checks, collision/route playthrough, and measured Android FPS also remain open; no 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.