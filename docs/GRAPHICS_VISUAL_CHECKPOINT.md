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
| `buggy-closeup.png` | `97a42c9788f96ddbb2ef8d4fef9d93d97e14515157c1d016006e288efa869bc5` |
| `facade-closeup.png` | `4472e749192c1dce4652b6193c6000d94c367f069f4b494f46178e341862ca4e` |
| `facade-emission.png` | `ab036d561522b597db03abbd180d2e51d897ef05ba5579277812693c60cfdb1a` |
| `first-person-viewmodel.png` | `8e772e182249d7a3b6170faac951e7aef39c7da9603007f9e2ac39404350ec59` |
| `ground-weather-dry.png` | `8e772e182249d7a3b6170faac951e7aef39c7da9603007f9e2ac39404350ec59` |
| `ground-weather-wet.png` | `397b777020db7ff2e7413c14c1433c563850fcef455814cb63b50d7af4d28dc6` |
| `guardian-chest-closeup.png` | `ec10c3a5aa241865cbe6916f81ef31fed372e535b4a6bf17fbafa96d58aa55bf` |
| `meadow-closeup.png` | `76c7f4b328944dde76544db2d26507c5368aad72c823a6924b3559934bad6d8c` |
| `meadow-mid-lod.png` | `9b929a5f2438bba8716aad200f4cde7ebb933a1c0189d57bd520daad556d0ab3` |
| `meadow-low-lod.png` | `8377e545504d92da770c17a5d6776049da9fd07a6dfb58e128d7fd4f3b01951f` |
| `night-sky-live-weather.png` | `a59993bc576d158ca3a0211c98134a46eb3f68992e16d32497fe7856c68dc8d7` |
| `night-sky.png` | `96491500aeff0ec4dda371da900638ffe895fb7b985025920a49be7e4e277e70` |
| `night-world.png` | `3d3cbc22a1b41f556fc92f792177b0f149a7db91d2aab7a86c2080550f208879` |
| `road-weather-dry.png` | `2539711b469f2ffe7987549ba3fd4165f1be64d59624bd653e5dcec6541db830` |
| `road-weather-wet.png` | `0b597bb3ce7d81b23bdb46d08a5563bd5c0d3ef6082a3e2ba06d2cb612266e94` |
| `rock-weather-dry.png` | `8f131e90119b9a1d8e50b493a7113324be1e8a4f0cb9b29ed3b2d0136955db0e` |
| `rock-weather-wet.png` | `58cb1df3a1673e798d448148dac56f26dcd6fcfae750326dc36de5d3d549b293` |
| `sector-landscape.png` | `a35e2d8d309470b27d68dd165f9438fd50422462919dbf9debcaa80513e2c97e` |
| `terrain-relief.png` | `12837e4ec9feaa979eef1a66e80897127327bb15766dd50ee96fb7ed2f2fb958` |
| `synthetic-guardian-closeup.png` | `304d69693a8acc0789dd2da3017714b92e7dd813100310e5efe403b132783310` |
| `synthetic-guardian.png` | `baa136baa81bf11b35c38a745e4a418fc3b5019664a9a3f0bfe5c067224239bf` |
| `tree-closeup.png` | `3c3aa4177a4ade91b9cefa5e828bdc5bcdb749c75bf8d02ad08def8c99eb771b` |
| `tree-low-lod-closeup.png` | `980e6169ff9b54ab0990c79553e06716ad1ceafd7d5c825197a33ce3f6285731` |
| `tree-root-closeup.png` | `6fb47c53d3745f7512590d80ac65a09387ccf7e1d446bcec4d9357000a0967a2` |
| `water-calm-wind.png` | `7fb457f8501536601e49fb4790e4f35339f44275ea9b3bf6c7b4f5d2d796600d` |
| `water-storm-wind.png` | `1a1effb24d7075aa232cef0b26f8d8d35b453c869ddaaa3da22d31bd9ec70eb0` |

The images show actual generated terrain, buildings, vehicle, weather-controlled water, regional grass patch, regional tree roots/crown and LOD comparison, live-weather night scene, clear night sky, synthetic guardian, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. `terrain-relief.png` captures the authored highland at 60.3 m with viewmodel hidden; its subtle, macro-warped stratum shading uses the existing rock weight and does not alter routes. `meadow-closeup.png`, `meadow-mid-lod.png` and `meadow-low-lod.png` render the same atlas patch at 15,678/9,717/5,304 vertices (38.0% and 45.4% reductions between consecutive tiers); the field remains stylized. `facade-emission.png` captures the production facade with its generated window-emission mask enabled; `facade-closeup.png` captures the unlit comparison. `tree-low-lod-closeup.png` forces the 3,128-vertex far mesh against the 6,445-vertex near mesh; both remain stylized. The PBR vegetation, bark-normal, subdued terrain strata, increased plant-candidate count and settlement-range wiring above were included; the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode compiled and captured all 26 views after the terrain, tapered grass, and glazed-facade changes; the new guard verified five shared-material glass panes with disabled decorative colliders. Meadow and facade captures were visually inspected and remain stylized. Terrain relief remains 60.3 m; the checker asserts meadow tiers 15,678/9,717/5,304 and tree tiers 6,445/3,128. No C# or shader compiler errors were logged; the existing TagManager parser warning and unrelated QuickSearch `ArgumentOutOfRangeException` remain. Headless FMOD has no audio output device. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed after the geometry and settlement changes. Static terrain topology reports 38,400 legacy and 240,000 quality triangles with exact tile coverage; it is not an FPS benchmark. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- HUD pixels remain unverified: batch `ScreenCapture` did not create `gameplay-hud.png`, and the non-batch Xvfb attempt timed out during LicenseClient/GTK initialization before Editor/Play Mode. Physical PS5 controller and Android-device tests, Vulkan/GLES on-device shader checks, collision/route playthrough, and measured Android FPS also remain open; no 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.

## Continuation checkpoint — 2026-12-18

- This section completed: denser quality terrain, profiled grass blades, and five PBR-glazed settlement windows with capture-checked collider invariants. No APK was built, per the graphics-first instruction.
- Next: continue auditing and replacing the most prominent remaining runtime world placeholders through existing generators, preserve story/collision behavior, then re-run the visual capture and static route/performance checks. Keep Android build, on-device rendering, FPS, and photorealism acceptance open until the graphics are implemented and those target checks are possible.