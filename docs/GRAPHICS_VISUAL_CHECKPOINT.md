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
- Curved each procedural leaf across its own surface normal and widened regional crowns/leaves, avoiding the previous world-up-only bulge and narrow canopy; the existing shared tree mesh, leaf count and triangle count are retained.
- Broke up shoreline foam with the water shader's existing broad/detail noise and wave crest signal, avoiding a nearly continuous foam band without adding texture samplers.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured twenty-one 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `85ac9fc7a8fd785aa5dc76757e31ff1f1452b0cec6073c09d5bbd94a8ca23c61` |
| `facade-closeup.png` | `fbe3309ea240a39977cfb50f3ec51d90ccf4dd92028660d28075a3ea0becec95` |
| `first-person-viewmodel.png` | `df08f6fc5cfcc843cdc0114a882a696d6a23d0609199805c60e331a9a333f2d0` |
| `ground-weather-dry.png` | `df08f6fc5cfcc843cdc0114a882a696d6a23d0609199805c60e331a9a333f2d0` |
| `ground-weather-wet.png` | `6e9436623d730239f56c3a14b31ecc0b64bb2e1457c23f5f8c2fb69e5003a622` |
| `guardian-chest-closeup.png` | `315dcaeb6ad6261ade5d1cdb3b7c595032339456cf6d621d2421e8e93018f47e` |
| `meadow-closeup.png` | `026902acc489a291d83697d600c999c53ea739658df260000f21f50e9cfafb9e` |
| `night-sky-live-weather.png` | `636c5ab7b11d93dfc8772041905d0e3c75674f789d85ad866e0a71b35c9c7dd2` |
| `night-sky.png` | `30a21d70f69375c31df84dc48a711567dabc26b176ae32f466ec6d544972193c` |
| `night-world.png` | `20c1580250ee616ba473959626f5ee71dad2044daa15e1ba865f97927e43363b` |
| `road-weather-dry.png` | `c45d300ae05f1ecc53f913d94ec6fc5fbfb19fc606a022fb1d94be0aecb01cda` |
| `road-weather-wet.png` | `e049ae8d31cf0997fa7419e9f4dd37777c0a4cf4b088db5cc3d538018761424c` |
| `rock-weather-dry.png` | `295ae2b5013d4860bbaba33142322360c6d622ab182aefc6d40d35fb846c6f69` |
| `rock-weather-wet.png` | `3e3a0fa5a3674db45008cda83d8754637a36d86676931a4d8a1045dfb29bd67e` |
| `sector-landscape.png` | `61f49d634d0c543453f93018a6a2d058eb8b79c56597b14d9bc5e2d2d7566ab9` |
| `synthetic-guardian-closeup.png` | `d823ac8f009600c140c7ee49632840ccbebaa87d5e27bdcb1d52ec2940d4997b` |
| `synthetic-guardian.png` | `0ea087c946c717cb83f5bc283f467bd077dc20d7665ec66c0b090a5458f7fe85` |
| `tree-closeup.png` | `cad9284eb3f6f6a2f397beec4822e05b9be038ab38d16b5af9466933eeeb30e0` |
| `tree-root-closeup.png` | `3f7e372abb157de394f652f1e81ee31abfaac318f6bafc080c98c01cb32c2cfd` |
| `water-calm-wind.png` | `2fc79c23f931847865407b31a4e400f7dff3328f4a5174ee65b9f7b410ec4545` |
| `water-storm-wind.png` | `ea96f3024f42f1ee39a146421bd6bdecf1179b02260067c20ba855c2e720638e` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. The water/foliage shader and mesh changes above were included in this capture; the tree closeup remains visibly stylized, and the water is not a fluid simulation. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed after the final shoreline-foam and widened-canopy changes; required shaders imported without shader errors and all 21 rendered images were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, and night ambient error `0.002`. Unity still reports the `ProjectSettings/TagManager.asset` parser failure at line 41 and an unrelated QuickSearch startup `ArgumentOutOfRangeException`; neither stopped capture, and both remain unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.