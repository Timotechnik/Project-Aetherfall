# Graphics implementation and visual checkpoint

**Status: incomplete; not a final graphics acceptance.** The current renderer remains a stylized procedural game, and broad classes of scenery and characters are still visibly low-poly. No claim is made that the requested photo-realistic quality or device acceptance has been achieved.

## Implemented in this pass

- Replaced eligible small hard-surface cubes with a shared, beveled mesh; oversized floors and highly elongated elements keep their original silhouettes and physics colliders.
- Added a profile-shaped buggy chassis, reusable treaded tire mesh, segmented synthetic-guardian torso/helmet/limbs, and surface classes for rubber and fabric. Existing collision geometry, vehicle handling, story objects, and mission routes are unchanged.
- Added a camera-local armored firing forearm and segmented glove around the weapon grip; the live capture guard now rejects a missing or incomplete hand hierarchy.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank.

## Actual rendered evidence

The software-rendered Unity Play Mode captured five 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `first-person-viewmodel.png` | `01bd5ffb7a58cd731f686923294dc0ae36707055b72e1f1abd776cc894b6bbd3` |
| `buggy-closeup.png` | `dfb8488c3f331b0c737106858749606f5cd38d64f5b58e15c169b664d1bf0e7b` |
| `sector-landscape.png` | `dff3c00df33ab9e66a3f88b04eda5538717e40c0f196d747b98961ba979f337c` |
| `synthetic-guardian.png` | `c95fc4be097586092d210617fc0ee00ecafd3d06aa68ebb1dd1cb37f19059b8d` |
| `synthetic-guardian-closeup.png` | `daa88f5504f90fb4e354f049edd18e92f8f50161920bd6289a882b9644aa6e5f` |

The images show actual generated terrain, buildings, the vehicle, weapon view model, sky, and synthetic guardian under Linux software OpenGL; they are not mockups. They also show that the world still has large flat areas, visibly simple structures, and stylized models. Unity's `ScreenCapture` does not provide the HUD image in batch mode. The normal Editor cannot create its window under this server's Xvfb backend (`Selected window backend: (null)`), so HUD pixels and its physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- The prior Unity `6000.3.31f1` Android build service completed successfully before the current viewmodel changes. Per the current work instruction, no APK was rebuilt after these graphics edits.
- Previous test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Its manifest was ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission; APK alignment and v2 signature verified with the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.