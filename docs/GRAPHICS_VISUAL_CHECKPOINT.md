# Graphics implementation and visual checkpoint

**Status: incomplete; not a final graphics acceptance.** The current renderer remains a stylized procedural game, and broad classes of scenery and characters are still visibly low-poly. No claim is made that the requested photo-realistic quality or device acceptance has been achieved.

## Implemented in this pass

- Replaced eligible small hard-surface cubes with a shared, beveled mesh; oversized floors and highly elongated elements keep their original silhouettes and physics colliders.
- Added a profile-shaped buggy chassis, reusable treaded tire mesh, segmented synthetic-guardian torso/helmet/limbs with a layered chest plate, and five non-colliding buttress roots plus denser curved foliage in the shared regional tree mesh. Existing collision geometry, vehicle handling, story objects, and mission routes are unchanged.
- Added a camera-local armored firing forearm and segmented glove around the weapon grip; the live capture guard now rejects a missing or incomplete hand hierarchy. The hand remains stylized and is not accepted as a realistic human-model replacement.
- Corrected the solar path to pass below the horizon at night, added a saved-time-driven lunar phase and matching orbital direction with a weather-sensitive moon disc, and added live noon/midnight/full-quarter-new assertions to the capture path.
- Connected regional storm strength to ground wetness and water waves, noise-shaped shoreline foam, reflection response, and depth opacity; fixed water shoreline clipping to use the same signed shore-distance field used for wet-cell selection.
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
| `buggy-closeup.png` | `3d442af832459ed9ca421eefd8036428824752660c24b6f56c46dec8b1be2369` |
| `facade-closeup.png` | `d493044c10a4df93188501ef6191ed9e061793fc9a7e8643e08a1ff9882a7547` |
| `first-person-viewmodel.png` | `55b0814351a0ca3c12b4b2c1876a1d8a10f0b63501ddc3f77e57def69b3610f3` |
| `ground-weather-dry.png` | `55b0814351a0ca3c12b4b2c1876a1d8a10f0b63501ddc3f77e57def69b3610f3` |
| `ground-weather-wet.png` | `88059404792ebe5fea5011c8f667770499c63e15d3575b3263b89f6e34005e95` |
| `guardian-chest-closeup.png` | `2ce08aa1fb7c3406b61ec32e629396be2ff8777a46ad4f97a93fbb52744ad661` |
| `meadow-closeup.png` | `ddc0d43602d0ef68ab3e8230b4fd2cfda26fb71e81b6c517714d5040184d47cc` |
| `night-sky-live-weather.png` | `0e52db8a7da203a9cbbb36e9eb977ffa04bd07de90bc08fa0ff5070d5bb8e980` |
| `night-sky.png` | `fbf85480945d2fc33802e004ca8fe77f914a4930b1615104caa77afe62bc73b6` |
| `night-world.png` | `6b3aacab7837cc16dbcadc1bf93fefeb7396a6e98d02fea747b04e60396c8ae1` |
| `road-weather-dry.png` | `effbebfa6632d81590785b2663d463e9c91dfc7e06ced8235b3e1272e32d5f68` |
| `road-weather-wet.png` | `4207bf4ba9a5f049b99e91d30831a97c131deab0d2030cfe9757bdc6ea145e41` |
| `rock-weather-dry.png` | `8cb767b4f7fd61ad93c12c565dec33ebc27bf287dc023120ade03e2903d62395` |
| `rock-weather-wet.png` | `590f51b41f82c56b21eedf52cc06561267a2eacc99996df032021b82d99b03c3` |
| `sector-landscape.png` | `117d174d301a1ccb2651f8f4feaae5f72725d63d7afb4f6d6b05a57276bfcb5a` |
| `synthetic-guardian-closeup.png` | `4a9ac60c54512a8d7db1d0bddaaa63e4f51e581f41ceb73fc58c43e5bd7ec9a9` |
| `synthetic-guardian.png` | `4ea90f0193b7ae2cbaf0cdbf34f930824e1e6327352f73675b6cbbc3e95f02df` |
| `tree-closeup.png` | `c65833c23f7b81261704db8cbbe4e54bffb7d56587a1bcd4a929132d7db0dd9a` |
| `tree-root-closeup.png` | `4e657f6fd1d2afdf2d7d1739e328c13c3559913e2ae6d748c193bd6e5256f92b` |
| `water-calm-wind.png` | `98c9c16c923af4a021465dcc508e3b9af7ce276b697ab409e5f9f078d1622e60` |
| `water-storm-wind.png` | `fdfe59f5f6a0d2fb75b53d9b2a855e270f01c3f5b8c60659cc1932f16158555a` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian with a layered chest panel, facade panes, and dry/wet rock/road surfaces under Linux software OpenGL; they are not mockups. Asphalt includes dashed center/edge markings. Controlled terrain/water/rock/asphalt comparisons restore their live weather/material values after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. Grass, tree and facade meshes remain stylized and incomplete; roads and water remain low-poly, and no device performance is measured. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward. Unity's `ScreenCapture` does not provide the HUD image in batch mode. The normal Editor cannot create its window under this server's Xvfb backend (`Selected window backend: (null)`), so HUD pixels and its physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity software Play Mode completed after the viewmodel, terrain, water, meadow, tree, road, facade, guardian and sky changes; live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, night ambient error `0.002`, and the required shader imports. No C# or shader compiler errors were present; Unity Editor QuickSearch emitted an unrelated `ArgumentOutOfRangeException` during startup.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.