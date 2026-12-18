# Graphics implementation and visual checkpoint

**Status: incomplete; not a final graphics acceptance.** The current renderer remains a stylized procedural game, and broad classes of scenery and characters are still visibly low-poly. No claim is made that the requested photo-realistic quality or device acceptance has been achieved.

## Implemented in this pass

- Replaced eligible small hard-surface cubes with a shared, beveled mesh; oversized floors and highly elongated elements keep their original silhouettes and physics colliders.
- Added a profile-shaped buggy chassis, reusable treaded tire mesh, segmented synthetic-guardian torso/helmet/limbs, and five non-colliding buttress roots plus denser curved foliage in the shared regional tree mesh. Existing collision geometry, vehicle handling, story objects, and mission routes are unchanged.
- Added a camera-local armored firing forearm and segmented glove around the weapon grip; the live capture guard now rejects a missing or incomplete hand hierarchy. The hand remains stylized and is not accepted as a realistic human-model replacement.
- Corrected the solar path to pass below the horizon at night, added a saved-time-driven lunar phase and matching orbital direction with a weather-sensitive moon disc, and added live noon/midnight/full-quarter-new assertions to the capture path.
- Connected regional storm strength to ground wetness and water waves, noise-shaped shoreline foam, reflection response, and depth opacity; fixed water shoreline clipping to use the same signed shore-distance field used for wet-cell selection.
- Converted weathered rock from Lambert to Standard PBR; regional wetness now darkens exposed faces and changes rock smoothness and moss response.
- Added five-zone grass palettes, blade heights and coverage in the existing combined meadow patch mesh; the renderer keeps one mesh per patch and does not add collision objects.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank. The editor-only dense meadow preview calls the same runtime builder and destroys its temporary mesh afterward.

## Actual rendered evidence

The software-rendered Unity Play Mode captured seventeen 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `9953117e8cc0e615a93b93a77d202c360e8c57824b339b32d10506a7ee38454b` |
| `first-person-viewmodel.png` | `118b49d8735ea5ca5a3409cac982ba1a3814ba988143434968dd3fa2bf853809` |
| `ground-weather-dry.png` | `31ba92a9d67cd1ae6c9d560a5b8d286f2d84f0d6ea1a5f487ee6e107c5fefaaa` |
| `ground-weather-wet.png` | `44b1f5b90407f93fd7f35f4ee95c99831d1521f671b80715ed2fc7d1aaaf2eac` |
| `meadow-closeup.png` | `9a27322dfcbda9da26bb540797bc11e4ceffbb54f01ad82f009b174c262ec858` |
| `night-sky-live-weather.png` | `7632322acb4708852d8767b053f30fd49b364bda71d5d42801cee09d1193f21f` |
| `night-sky.png` | `cfc2eb23776dcee483b5262141b0e6b2a20533a83dad3ac291fc5964d8da8c91` |
| `night-world.png` | `8d253f6549a07c85472ece1cb39fccc9f7c84fb7ba0d461d2b977be2374b82e1` |
| `rock-weather-dry.png` | `f44e42a4666f87dd874d1e2fa965d8988bd1967e693891363b876655a1491be4` |
| `rock-weather-wet.png` | `4932af6a7c554dd85e97823da5fcfbeda35eb1159e43b8f77f33ac4a4a0bc89d` |
| `sector-landscape.png` | `76aac6e0609e5cf12372e931a70b50ff2d1243fb0de6b12a22fa9cf6d0a3fefa` |
| `synthetic-guardian-closeup.png` | `21d2dacae488f43fc324c8e792c1e685f0bed4ffa940cdddb1b358fffb371578` |
| `synthetic-guardian.png` | `a428da336d0633fc0f23834fbfec5e525d072f81dc7f4ea67e352594920bcb1e` |
| `tree-closeup.png` | `038751fa875c6b727589a6314dcf30bf19b2108a42955fd0a9a90e7a76c68b3a` |
| `tree-root-closeup.png` | `44c8aff10130c2086604fd05f0652072c53ae3768f6e180aeee3e4fa33053042` |
| `water-calm-wind.png` | `a3b838fb0815ac6701228af8a146475768ecac57f1db764de61dad759f0157fe` |
| `water-storm-wind.png` | `9202fdda138b33c75d1c2c6bea18b1d9af05f7f140a15633cc4d65f426cb2460` |

The images show actual generated terrain, buildings, vehicle, weapon viewmodel, weather-controlled water, regional grass patch, regional tree roots/crown, live-weather night scene, clear night sky, synthetic guardian, and dry/wet weathered-rock material under Linux software OpenGL; they are not mockups. Controlled terrain/water/rock comparisons use isolated global shader overrides and restore them after capture. The night render settled at hour `00:05`, daylight `0`, ambient error `0.002`; its live cloud cover `0.878` obscures the moon while the separate clear-sky capture shows it. The grass and tree meshes are generated by the production builders but remain stylized and incomplete; water still uses procedural waves and retains a visible low-poly shoreline. The clear-sky test temporarily removes cloud occlusion for one capture and restores the original cloud value immediately afterward; live storm-night visibility still lacks device acceptance. Unity's `ScreenCapture` does not provide the HUD image in batch mode. The normal Editor cannot create its window under this server's Xvfb backend (`Selected window backend: (null)`), so HUD pixels and its physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- A prior Unity `6000.3.31f1` Android test build exists, but predates all graphics changes in this checkpoint. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Unity software Play Mode completed after the viewmodel, terrain, water, meadow, tree, and sky changes; live checks verified solar elevations `0.927/-0.927`, full/quarter/new moon alignments `-1.000/0.000/1.000`, night ambient error `0.002`, and a water shader with no import errors. No C# or shader compiler errors were present; Unity Editor QuickSearch emitted an unrelated `ArgumentOutOfRangeException` during startup.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder. The new first-person hand is still visibly stylized, not a realistic hand model.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.