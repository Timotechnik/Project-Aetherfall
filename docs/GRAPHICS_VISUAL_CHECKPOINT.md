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
- Added four cached, deterministic eight-sided rock meshes with region/cell/sample-based variant selection and regional scale/spread; each renderer uses the same non-convex mesh for collision. Placement follows the terrain mesh and expands mission, settlement, and route clearance by the scaled rock radius.
- Extended the live capture guard to require all four rock meshes and matching colliders, then render one 1280x720 view per variant with the player viewmodel temporarily hidden and restored afterward.
- Added seeded, five-biome undergrowth batches using the existing shrub, fern and flower geometry. Safe candidates follow the terrain mesh and reject shoreline, steep-slope, mission, settlement and route-clearance areas; cells with unsafe centers still receive individually validated undergrowth, while rocks and trees retain their previous center-based placement rules.
- Increased undergrowth sampling to 64 candidates per cell with region-specific density and scale; runtime meshes are collider-free and destroyed with the relief cache. The live guard verifies every biome, rejects meshes at 65,000 vertices or above, and captures one representative per biome plus a wide landscape view.

## Actual rendered evidence

The software-rendered Unity Play Mode captured thirty-six 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `48d4ea8c012a6f64b2843c6070cb12f4f2b1f645073173cc3b86b6cf0b6cb46f` |
| `facade-closeup.png` | `b2841dbe23497d0c2527e503d3b1241b20c47fdaf5980ddf7cb384e6a74468cc` |
| `facade-emission.png` | `3c3cf898fb8716c58e2a5b13bb6feead1224cc6a8d1b9c2efa11bda645482e10` |
| `first-person-viewmodel.png` | `a07253af9009b7830b272405e5a016339218357757a251fdd16fe4aa5c99a883` |
| `ground-weather-dry.png` | `a07253af9009b7830b272405e5a016339218357757a251fdd16fe4aa5c99a883` |
| `ground-weather-wet.png` | `dfa9cccd534b9ab0804e538e29f309509345fc479f403cefe7c6386011362baf` |
| `guardian-chest-closeup.png` | `f22d4dd3482bf981bd87918519e73af0b575828faf9fc28e0c70b90b58009413` |
| `meadow-closeup.png` | `df2997243083d8b5e8c93a444c72600686c918008511b2e7b532d280586ac484` |
| `meadow-mid-lod.png` | `366597a3631623263f53bea10e1f793e3e14953572e411ecfa545e3672827262` |
| `meadow-low-lod.png` | `bf84f8e483c4766d29280a9a83f314428a6ef2d87d219d29d9f4cab26029b04e` |
| `night-sky-live-weather.png` | `969e3de79b5648b4f5eded834377365f3076c2b575773ae60f841f4846e02591` |
| `night-sky.png` | `e0390d0e03c254ec01eddca8787b4f902a093fc200c0f500111e37b2fcb6a6f9` |
| `night-world.png` | `16d1dcf503c76ecd1d096774c2e8489e1983f8ba1a64df11409f2031501d52cd` |
| `road-weather-dry.png` | `73fdc827448f927499ee4ced77c918c244ed59ebdc198db8d9c0b57dbbe52c7f` |
| `road-weather-wet.png` | `1b7327ef7020690b14f275c1d6edaf4c978942617554736feb0bc520c76b120f` |
| `rock-outcrop-variant-0.png` | `34737c5182caf9b614ca0f7d103c596f152c929142690a9c301629f10199a25d` |
| `rock-outcrop-variant-1.png` | `a3c1afe84d92ab89f37783c8b226c71491b4b0dbd3357bf03fbb1e0e7f6a27ad` |
| `rock-outcrop-variant-2.png` | `171c0815eb2511b72210ce6e5111809dfdd8b12924801ca37976160f39e04643` |
| `rock-outcrop-variant-3.png` | `becc4405f3353caa6f99c032a9d93c92fbe582d8bf221e798651902a724db5bf` |
| `rock-weather-dry.png` | `caa7b65857d1a1fe1cfc3e22097ee662b6db97e9ad821dea60b4539c4a43726a` |
| `rock-weather-wet.png` | `ace24ac83280b1ac949c369b358c4a807d53c0eb6ba7c2e7abe338412e76e5a7` |
| `sector-landscape.png` | `608b94a1b09fa72124f8b1dfcdf1e0436adc96f328ced6a67ac2fae5ab42385c` |
| `terrain-relief.png` | `9b1ed1eece72d485cf5619837a04b47cba4db880b19c2b01f13311ebc254f432` |
| `synthetic-guardian-closeup.png` | `f312f168bb42f2bf24c108ac2984cdf3b7b4d999c1f6fe0e84f6a802514215da` |
| `synthetic-guardian.png` | `3b05541879fac11af7c0d572de2a5618cb5efc4dc516b9a71b6df77b1cd61916` |
| `tree-closeup.png` | `fb0c13b6f18555343cc38d045197e034a26e88c8030c5fd04e2547de675b1be0` |
| `tree-low-lod-closeup.png` | `1cedc21ff99f45d5c8046f316c7e5290e9fb424aa8e22e9335b0075d147f9e5c` |
| `tree-root-closeup.png` | `bdaa1aba63b2ec9a0a86de9da151574faba19e99fbaf38ba7af5829e771784d2` |
| `undergrowth-region-0.png` | `bf50e1a41c516a20b4f13523ae31c597b4cce4344f0ecad589839022129b00cd` |
| `undergrowth-region-1.png` | `6e62a9f8452809b552445d5f1c2bdf896adf55adb9c650aa2f098dbbd24becb6` |
| `undergrowth-region-2.png` | `dc03ba01720ba7fb68dad150e1fc01ed712437d4522ee5237ff1ade054f72bb7` |
| `undergrowth-region-3.png` | `b235fe232d6592bc51726b98de1bf9a5dd59ea1dd2f4286a402f98a2768997f1` |
| `undergrowth-region-4.png` | `2b3c85c902b34f6a39d48d3bb17c6355f5c56f1f04b930034d66ebc8bac010ec` |
| `water-calm-wind.png` | `79f563147f5294c8ba2d868e8ef27fd7ee563d88ddf3edc0b19fb2966081d0a1` |
| `water-storm-wind.png` | `aee9115ce214e83f0843a9eef0c58e51158e3b2813b37803306035dd5b4bfa7d` |
| `wildland-undergrowth.png` | `1e8664fb61f1dac00350cc15e72e76ce8aac0226c1f4bf3bfe961b27764dc0bf` |

The images show actual generated terrain, buildings, vehicle, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `terrain-relief.png` captures the authored highland at 60.3 m with viewmodel hidden; its subtle, macro-warped stratum shading uses the existing rock weight and does not alter routes. `meadow-closeup.png`, `meadow-mid-lod.png` and `meadow-low-lod.png` render the same atlas patch at 15,678/9,717/5,304 vertices (38.0% and 45.4% reductions between consecutive tiers); the field remains stylized. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 3,128-vertex far mesh against the 6,445-vertex near mesh; both remain stylized. The PBR vegetation, bark-normal, subdued terrain strata, increased plant-candidate count and settlement-range wiring above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

The five `undergrowth-region-*.png` images show actual generated fern, shrub and flower meshes within each biome; `wildland-undergrowth.png` captures their broader distribution alongside existing trees and rocks. These are stylized environmental details, not a photorealistic vegetation replacement.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode compiled and captured all 36 views. The live guard found four outcrop variants, each with 48 triangles and a matching non-convex `MeshCollider`, plus 203 regional undergrowth meshes across all five biomes (69/61/32/25/16); each generated mesh stayed below 65,000 vertices and had no collider. All six new undergrowth images were visually inspected. The world remains stylized, with sparse open ground in some regions. The existing TagManager parser warning and unrelated QuickSearch `ArgumentOutOfRangeException` remain; headless FMOD has no audio output device. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- This run passed `Tools/verify_performance.py`, `Tools/verify_campaign.py`, and `Tools/verify_mission_routes.py`. Static terrain topology reports 38,400 legacy and 240,000 quality triangles with exact tile coverage; the analytic scarp model reports 5.45→1.20 m/m. These checks do not measure actual FPS or physics. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- Region-aware outcrops and deterministic five-biome environmental detail are implemented and visually checked with per-sample mission/settlement/route clearances. Some terrain remains intentionally sparse; the stylized landscape is not a photorealism acceptance.
- HUD pixels remain unverified: `GameHUD` draws through IMGUI `OnGUI`, which the camera `RenderTexture` captures do not include; batch `ScreenCapture` did not create `gameplay-hud.png`, and the non-batch Xvfb attempt timed out during LicenseClient/GTK initialization before Editor/Play Mode. Physical PS5 controller and Android-device tests, Vulkan/GLES on-device shader checks, collision/route playthrough, and measured Android FPS also remain open; no 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.

## Continuation checkpoint — 2026-12-18

- This section completed: denser quality terrain, profiled grass blades, five PBR-glazed settlement windows, a smoother terrain scarp and broader sand macro detail; captures and collision guards were checked. No APK was built, per the graphics-first instruction.
- This continuation completed: four deterministic region-aware rock meshes, terrain-following placement, footprint-expanded site/route clearances, matching mesh colliders, four inspected live views, and passing campaign/route/performance checks.
- This continuation completed: deterministic shrub/fern/flower distribution across five biomes, individually checked clearance in cells near protected centers, 203 live mesh clusters, six visually inspected captures and passing performance/campaign/route checks. No APK was built.
- Next: remaining acceptance requires target-device rendering, physical controller/gameplay and measured performance checks; these remain open without the target hardware. Keep photorealism acceptance open and make no APK or measured-performance claim.

## Continuation checkpoint — 2026-12-18 (live wreck and weather views)

- No separate graphics masterplan file was present in the repository; this checkpoint remains the available graphics status record, and its open acceptance items still apply.
- Fixed the start-site dispatch so `Wrackfeld` builds its shuttle wreck even though its registered objectives are not Landmark objectives. Lowered the hull, wings, engines, debris and ground scorch; the live Play Mode guard now checks the left landing-strut gap against ground and confirms the wreck is in front of the starting camera.
- Unity 6.3 software OpenGL Play Mode captured 42 current 1280x720 views under `build/visual-verification-session/` (ignored local evidence only; no APK built). The wreck view reported 20 collision-free visual parts, a 0.162 m gear-to-ground gap and camera-facing dot 0.999. The `wreck-start.png` SHA-256 is `8f8b4c1db47f636db2270beebd003b5076df0849dee471f51ecc2f674883f97d`.
- Isolated the chosen `WeatheredRock` renderer during wet/dry close-up captures, widened its framing and restored all renderer/global-weather states afterward. The visible dry/wet views differ: `rock-weather-dry.png` SHA-256 `680e83d65fb2345950b9b93cfbc1475c696252f0eb4cd735792497bebc986286`; `rock-weather-wet.png` SHA-256 `452de77f2fc44e601d1fdbd41631d32ef74e5ad37e85152500a2feecc2bb1de7`.
- Visually inspected the wreck, isolated wet/dry rock, night world, buggy, guardian, meadow and tree LOD views. These remain stylized procedural assets; the existing broad-asset, HUD, physical-controller, device-rendering and performance acceptance items remain open.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py` and `Tools/verify_mission_routes.py` pass. The successful software-rendered run required Xvfb/OpenGL (not `-nographics`); existing Unity `TagManager.asset` and QuickSearch diagnostics and headless FMOD output warnings remain.
- HUD pixels remain unverified: batch `ScreenCapture` is unavailable, while a non-batch Xvfb run timed out after GTK/window-backend initialization and before project or Play Mode startup; no `gameplay-hud.png` was produced.

## Continuation checkpoint — 2026-12-18 (civilian hand detail)

- Added four separated, collision-free finger meshes and an outward-angled thumb to each story-actor hand, shifted the hands slightly beyond the torso silhouette, and preserved the existing animated shoulder pivots and shoulder padding.
- Added a reusable production-actor geometry guard and `ValidateStoryActorHandGeometry` batch entry point. Unity 6.3 compiled the project and executed the real actor builder successfully: eight fingers, two thumbs, and no enabled colliders.
- Captured and visually inspected `build/visual-verification-session/story-actor-hand-closeup.png` at 1280×720 in software Play Mode; all four fingers and the angled thumb are separately visible. SHA-256: `923cc051854694aeb5fbf9163d4831c470c2318aad598956eb8908e38b1a7395`. No APK was built.
- The HUD remains unverified because `ScreenCapture` is unavailable in batch mode and the GUI startup path remains blocked. Human-model quality beyond this close-up, target-device rendering, physical controller/gameplay, and measured performance remain open; this is one verified detail, not completion of the graphics masterplan.

## Continuation checkpoint — 2026-12-18 (speaker silhouettes and visemes)

- Added stable appearance profiles for all 51 voice roles, with individually authored palette, body proportions, face, hair and equipment for the named cast plus deterministic bounded fallback profiles. The existing procedural meshes and shared primitive material remain in use; no textures or source art were added.
- Story actors now vary stature/build and support four hair silhouettes, helmets, beards and face marks while retaining the existing animated hands, shoulder pivots, collision-disabled visual parts and dialogue anchors.
- Added a clip-time text-viseme approximation for open/wide/round/closed mouth poses, blended with the existing audio envelope; it advances on unscaled time during pause. It is not phoneme-accurate lip sync.
- Static checks cover all 51 speaker names and actor performance wiring; a Unity Editor regression covers profile bounds, distinct protagonist palettes, visemes and invalid clip timing. These checks do not replace rendered close-ups or actual-player inspection.
- No APK/platform build was made. Approximately 62 primitive parts per actor are estimated from the builder; actual Android draw calls, memory, frame time, HUD/controller interaction and named-character visual acceptance remain open. No terrain material changes were made here.

## Continuation checkpoint — 2026-12-19 (story-actor expressions)

- Added text-cued neutral, curious, warm, concerned, angry and sad expressions for active dialogue speakers, including subtitle-only lines; brows and separate rounded mouth-corner segments animate without changing viseme timing or dialogue anchors. Reduced eye, nose and ear proportions, flattened the cheek pads, and tightened the side-part silhouette after reviewing rendered close-ups.
- The production actor builder now validates two mouth corners alongside eight fingers, two thumbs and disabled visual colliders. `Tools/verify_story_actor_designs.py`, `Tools/verify_dialogue_visemes.py` and `Tools/verify_performance.py` passed.
- Unity 6.3.31f1 compiled and captured a 1280×720 warm-expression close-up through `Aetherfall.Editor.ProjectBuilder.CaptureStoryActorExpressionView`, using Xvfb/software OpenGL. The visually inspected `build/visual-verification/story-actor-expression-warm-closeup.png` has SHA-256 `7e487e316ec7b200d95153189815a526ca9b6cd78632719eae6dab49b35b1766`; this is an isolated neutral-light editor view, not a gameplay/device acceptance.
- Five production viewmodel shells were isolated and captured through the live player camera with 10, 12, 13, 11 and 11 shell renderers respectively; the visible distinctions include the pulse capacitor, rifle optic, twin scatter barrels/muzzle collars, bolt guides and launcher tube. These images verify appearance only, not balance, runtime performance or device rendering:
  - `weapon-viewmodel-0.png` — SHA-256 `4eacf3370761945ba677e432f2a445b45e05d6a9921dda671c2c95e4941c69ec`
  - `weapon-viewmodel-1.png` — SHA-256 `0900070b99e67fba44155defd9aca6dd19b6fd31031b8284dc5a186378d5c807`
  - `weapon-viewmodel-2.png` — SHA-256 `a3c0657370bee46fa412d2844160f65d9cb1f597043ae8016f99ee8d9d909`
  - `weapon-viewmodel-3.png` — SHA-256 `578d40e40850501f1411ba59e33252ef0839ee25cbe3a2feaab2baa29ae1ba31`
  - `weapon-viewmodel-4.png` — SHA-256 `1e1ac3ed90b94da29314f1d4d448958f503bcef29630efe5e2afef1f27384669`
- No APK/platform build was made. Facial quality in dialogue at varied weather, lighting and distance, other emotion poses, Android performance, and the broader named-character/model acceptance remain open; no terrain-material work was included.

## GitHub Issues #17–24 — 2026-12-19 integration checkpoint

**Status: substantial technical work integrated, not fully accepted.** No APK or platform build was created.

- Commit `00b0cc9` is on `review/aetherfall-world-integration-20261219` and its matching `origin` branch; `main` was not changed.
- Terrain sampling now shares integral world coordinates, mesh/collider heights, central-difference normals and normalized nine-channel material weights. Buffered conservative erosion runs only inside the 240 m reference sector; road/developed/Ufer protection and the material transition gate remain in place. The same camera can capture legacy and advanced terrain materials without changing other sectors.
- Water uses two gravity-dispersed wave components (`ω = √(gk)`) for CPU surface height and shader displacement/normals, with constant lake basins and a dry/wading/swimming `.70/.55` hysteresis. Player buoyancy targets head clearance; sprint energy is not consumed while swimming.
- Grass blades have five cross-sections, 11 vertices and nine triangles; segmented leaves have 35 vertices and 44 triangles at 12 sections. Trunk sweeps use parallel-transported frames, smoothed seams and caps. The 48×24 stratified rock profile has 1,106 vertices/2,208 triangles; native undergrowth stumps replace the previous eight visible cylinders.
- Existing routes are resampled at ≤1 m into terrain-conforming asphalt/shoulder ribbons with matching `MeshCollider`s; connected approaches receive triangulated junction meshes. The existing `Fensterhaus` reference room has five real rear apertures, a thick pitched roof and a depth-tested plaque; 45 collision probes test the opening, stairs, doors and road/junction surfaces.
- One skinned reference deer is integrated into the existing atlas, with 13 weighted bones, articulated limbs, world-locked stance feet, and stand/graze/walk/flee/drink poses. Additional species remain gated; their original art templates were not present in the repository.

### Rendered evidence and automated checks

- Unity `6000.3.31f1`, Built-in Render Pipeline, software `OpenGLCore/llvmpipe`, rendered 100 images under `build/visual-verification-session/issue17-24-run-00b0cc9/`. The directory's `world-asset-manifest.json` records camera position/target, FOV, 4K dimensions, light, wetness, wind, material gate, mesh SHA-256, vertices/triangles, shader maps, LODs, collider bindings and per-sector G0–G6 status. Manifest size: 30,079,100 bytes; SHA-256: `413bc1f7da99544e1d8273c9ed507461c41d51207806138fb1da9d5a7ccd78c3`.
- Manifest summary: 26,294 renderer meshes; G0–G4 `PASS`; G5 `REVIEW_PENDING`; G6 `NOT_RUN`; no capture-validation failures. The same-camera legacy/advanced material comparison changed 2,850,909 pixels; the deer walk sequence measured up to 0.1434 m skin deformation and the sun/rain pair changed 6,166,316 pixels. These are capture/model metrics, not Android FPS.
- `WorldSurfaceRegressionChecks.Run`, `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, `Tools/verify_story_actor_designs.py` and `Tools/verify_dialogue_visemes.py` passed.
- Visual inspection still finds a stylized rather than photorealistic world; some open terrain and tree canopies remain sparse/low-poly, and the asphalt close-up remains comparatively smooth. The screenshots are evidence for review, not an automatic beauty verdict.

### Open acceptance

- G5 still requires a human to approve each reference sector, asset silhouette, exposure/material result, wetness transition, distance tier and motion capture. No human acceptance was inferred from image hashes.
- G6 Android-device/GPU/FPS, physical controller, install/update, HUD pixels and collision/playthrough tests were not run. No APK was built.
- The requested complete species/template set is unavailable locally; only one text-guided deer is integrated, and no additional fauna species were invented or rolled out before review.
- External asset/licence approvals and any source/masterplan material not present in this repository remain unverified. No overall graphics completion claim is made.