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
| `buggy-closeup.png` | `55bb538accae5e309b237cb5f9329d20ea416f00e9d40ed43673be848aa0cb91` |
| `facade-closeup.png` | `0316798db89b142bcc04ca09190b2b17617ccfb3f8cf4eb0af70199a5a0a333d` |
| `facade-emission.png` | `af64242e6432ac55b5db454843ed0869dc72f4cc5684ff9f8231de9ff80dcabc` |
| `first-person-viewmodel.png` | `0caeacebcef77dc0fd3e35cf23e28261af03c6d83b91136991ecad9bd533ca49` |
| `ground-weather-dry.png` | `0caeacebcef77dc0fd3e35cf23e28261af03c6d83b91136991ecad9bd533ca49` |
| `ground-weather-wet.png` | `9dc629860be2ac5f76640e0b3ac6175b473c2726fc3257aa9e8a8f12d1534a36` |
| `guardian-chest-closeup.png` | `f8307b8bf37bafe4ab209c584b6c84228b5dfa1648ee7a3e00f5924c532ba2ff` |
| `meadow-closeup.png` | `5c31227dc7c30a7834ac9cb49c18b591bfe176ac26bb5d68f8103b97da1eec14` |
| `meadow-mid-lod.png` | `44209299ce4b5220f33cd104117b88a69e0d9c1351f04f9edba904770ed0bfc9` |
| `meadow-low-lod.png` | `9d9d26d35b8cfd821a3dbf96ccf6f89197423df9b05e01c03bb5f0e70ec7b7da` |
| `night-sky-live-weather.png` | `0074097225447aa5df233cbb1a93c1793aa404969b8678464ce54c60afa7481d` |
| `night-sky.png` | `e741686f9ba4a19cd8621aa36dc8ccdf9a04efa5926426748849340c5c1951a8` |
| `night-world.png` | `445cc63f2e3dc075dbc035c691016a011418884cddddb05e251c5d0214c534c8` |
| `road-weather-dry.png` | `c9a7752178f890d324eb1c1763d7f24884711fc57893152c5b6b87016e1ffe62` |
| `road-weather-wet.png` | `39626bf0481f42d20d80fc31fb1366a87aa24abbad51d6b7dcf133b0f5ea64e4` |
| `rock-weather-dry.png` | `5073e923e2b8e3d06cfa2713486395dfb9954856e48fdcf2a06f4a7da0ad2f7f` |
| `rock-weather-wet.png` | `bc97b4377205f413213f94520743db240d66b7dabc09730ae037eea24d245519` |
| `sector-landscape.png` | `e9b543fb806c8b5f37c0489d6b44632b56d92f3d2ec70972ad517e59b6bc9793` |
| `terrain-relief.png` | `d1bcd29d37a5edd7398b4ad17c6280d95db69f36f31d19b7cf80ddb57745c078` |
| `synthetic-guardian-closeup.png` | `0f8e9a7e1fd9ea0f5b08af7a3e4e6283ebb36a9348c0169c60ea1c6ceee2c6c6` |
| `synthetic-guardian.png` | `156e1d3b7ecaf5f5df5e55f6d56a535cd9e2a2788d746f8e2e0830525b9829e8` |
| `tree-closeup.png` | `db0d23ca0e35d81740fb400b1b5db35f328642a3c700f0c40f2ef16fc0a7fbe5` |
| `tree-low-lod-closeup.png` | `8ccc8710a10788e5658d9c4216fea58e3e12a7c9e80452cc52dea84e061f18cd` |
| `tree-root-closeup.png` | `43764432af1dedbbff1dd8a8926ef5776e545e29813a7327c3bdaed5b93ae7ff` |
| `water-calm-wind.png` | `f57681a332715ab4c35d40894bf3af9c076be4b2b55dac31c58ad3aa0e91335a` |
| `water-storm-wind.png` | `40548448fb856da1b401775899d6572bbcbad4f5f6f10842ed991630a47835b4` |

The images show actual generated terrain, buildings, vehicle, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `terrain-relief.png` captures the authored highland at 60.3 m with viewmodel hidden; its subtle, macro-warped stratum shading uses the existing rock weight and does not alter routes. `meadow-closeup.png`, `meadow-mid-lod.png` and `meadow-low-lod.png` render the same atlas patch at 15,678/9,717/5,304 vertices (38.0% and 45.4% reductions between consecutive tiers); the field remains stylized. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 3,128-vertex far mesh against the 6,445-vertex near mesh; both remain stylized. The PBR vegetation, bark-normal, subdued terrain strata, increased plant-candidate count and settlement-range wiring above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after vegetation PBR, bark-normal, three-tier meadow detail, facade emission, tree instancing/LOD, renderer-range, highland-relief and terrain-strata changes; capture guards asserted meadow tiers 15,678/9,717/5,304 and tree tiers 6,445/3,128, and all 26 images were rehashed. The highest sampled terrain capture was 60.3 m. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.