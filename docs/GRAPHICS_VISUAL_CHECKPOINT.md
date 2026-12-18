# Graphics implementation and visual checkpoint

**Status: incomplete; not a final graphics acceptance.** The current renderer remains a stylized procedural game, and broad classes of scenery and characters are still visibly low-poly. No claim is made that the requested photo-realistic quality or device acceptance has been achieved.

## Implemented in this pass

- Replaced eligible small hard-surface cubes with a shared, beveled mesh; oversized floors and highly elongated elements keep their original silhouettes and physics colliders.
- Added a profile-shaped buggy chassis, reusable treaded tire mesh, segmented synthetic-guardian torso/helmet/limbs with a layered chest plate, and five non-colliding buttress roots plus denser curved foliage in the shared regional tree mesh. Existing collision geometry, vehicle handling, story objects, and mission routes are unchanged.
- Added a camera-local armored firing forearm and segmented glove around the weapon grip; the live capture guard now rejects a missing or incomplete hand hierarchy. The hand remains stylized and is not accepted as a realistic human-model replacement.
- Corrected the solar path to pass below the horizon at night, added a saved-time-driven lunar phase and matching orbital direction with a weather-sensitive moon disc, and added live noon/midnight/full-quarter-new assertions to the capture path.
- Connected regional storm strength to ground wetness and water waves, noise-shaped shoreline foam, reflection response, and depth opacity; the quality profile now samples coastlines at 3.75 m while matching terrain-triangle heights, with the Legacy grid unchanged.
- Converted weathered rock from Lambert to Standard PBR; regional wetness now darkens exposed faces and changes rock smoothness and moss response.
- Added a reusable rough asphalt surface and a separate per-vertex route mask; existing road renderers change color/smoothness with zone moisture without new colliders or render objects.
- Added five-zone grass palettes, blade heights and coverage in the existing combined meadow patch mesh; the renderer keeps one mesh per patch and does not add collision objects.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured twenty-one 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `e471946f1ff3f83890b931a7f762840b15539a55ce1700e2ffd936b7e5fe3a99` |
| `facade-closeup.png` | `b957ba96da8a75f6998ee78d1d69f0b4e1ff896779321163776a477abdbccdee` |
| `first-person-viewmodel.png` | `3fbb55bdf93469406ec0f53b661b544f00af5077ecfb8a0b168c594a60d76184` |
| `ground-weather-dry.png` | `3fbb55bdf93469406ec0f53b661b544f00af5077ecfb8a0b168c594a60d76184` |
| `ground-weather-wet.png` | `60113f4e780252ddc85a34645e7226da38ed1f4e6172e567d6d5aa473fd3eddf` |
| `guardian-chest-closeup.png` | `e846015e8584e33a8ee2b1f1676c4964a141574bac7903d3828e485996754117` |
| `meadow-closeup.png` | `95b6b8a18c9f590b096873c702c1670eced6e1b758ee60503af5954ada87e881` |
| `night-sky-live-weather.png` | `63f11288f17f6e108c746acd8a0d54645337dc89cf4d468ce9d8f3d026f02097` |
| `night-sky.png` | `2b088aa310e470f574e96d38f526d6c52005e253cfaceaf11ad0febdb79a7758` |
| `night-world.png` | `228273abf634ce1f7074c33281122745756393f8cb2cd7fa079162e0d5d678bd` |
| `road-weather-dry.png` | `27094981c7f649d36d2782ec555267277f965033b4cf8a76fcb86829c3c139b9` |
| `road-weather-wet.png` | `3b7354f44546efc5a490d3fc9b152223efed40e33b240f0080619211a325d0ac` |
| `rock-weather-dry.png` | `df3c1314d500cb567ebfdb08a2fd33e90d8d87b6b7c7360752dda1d00dcd799d` |
| `rock-weather-wet.png` | `8d45472b3dc6b521fa14d3f729eb678a4f79a6452a59b6b0ec649d0b4e9068a5` |
| `sector-landscape.png` | `97c565ba20e48d63e9dd8cf161ff64d3e43a537edcbb66bfa0ea64b4e74d1728` |
| `synthetic-guardian-closeup.png` | `2a6c218d0f24aa8e2ac137ed9ac9c2eae5300c9a0545878bd7df41fd24a190de` |
| `synthetic-guardian.png` | `852167fe414341196aa25fa6453aae2ebd4d9efefd1bf0655cffeab64d0c6a7c` |
| `tree-closeup.png` | `d0bbe1c63f7f1b8a5891e98aa97e580489c2c552270392b9bec3356dbc649b44` |
| `tree-root-closeup.png` | `37092fc2ebdc82ee36cfb928912cf4c29fabee8089218eae701d953df2d81b95` |
| `water-calm-wind.png` | `a718cbd264074745ab22486e0775a5eb6be2329385a13cd2b1224be8b47684bc` |
| `water-storm-wind.png` | `81f2f8cf1b0293bf01b4b5662e099af1f07acc1a6823b2a9dd289c76e732397d` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. Asphalt includes dashed center/edge markings. The water mesh contains 65,735 vertices and the live capture verifies half-grid samples; its quality-profile coast spacing is 3.75 m, but it remains stylized rather than a fluid simulation. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree, facade and road meshes remain stylized and incomplete, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. HUD pixels and physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity 6.3 software Play Mode completed on the final water mesh; the runtime capture validated its 65,735 vertices and 3.75 m quality-profile shoreline samples, and all 21 image files were rehashed. Live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, night ambient error `0.002`, and required shader imports. Unity still reports an existing `ProjectSettings/TagManager.asset` parser diagnostic at line 41; it does not stop this capture and remains unresolved. No APK was built.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The Unity 6.3 editor continues to report a `TagManager.asset` parse warning; the sorting-layer formatting attempt was reverted because it did not remove the diagnostic.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.