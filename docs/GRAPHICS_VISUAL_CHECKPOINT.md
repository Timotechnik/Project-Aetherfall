# Graphics implementation and visual checkpoint

**Status: incomplete; not a final graphics acceptance.** The current renderer remains a stylized procedural game, and broad classes of scenery and characters are still visibly low-poly. No claim is made that the requested photo-realistic quality or device acceptance has been achieved.

## Implemented in this pass

- Replaced eligible small hard-surface cubes with a shared, beveled mesh; oversized floors and highly elongated elements keep their original silhouettes and physics colliders.
- Added a profile-shaped buggy chassis, reusable treaded tire mesh, segmented synthetic-guardian torso/helmet/limbs, and surface classes for rubber and fabric. Existing collision geometry, vehicle handling, story objects, and mission routes are unchanged.
- Changed the mission-site apron to a beveled mesh with a sandy material, moved ground shading to Unity Standard/PBR with roughness and occlusion response, and replaced the striped sand relief with a deterministic, seamless four-channel PNG generator using only Python's standard library.
- Reduced the HUD's logical reference surface from `960x540` to `1120x630`. Any enabled Unity `Gamepad` now takes precedence over touch input; connection and removal were exercised through Input System virtual-device hot-plug in Play Mode.
- Added `Aetherfall.Editor.ProjectBuilder.CaptureGameplayViews` for live-scene mesh checks and RenderTexture captures; it fails if the generated vehicle/guardian meshes are missing or an image is blank.

## Actual rendered evidence

The software-rendered Unity Play Mode captured four 1280x720 views in the ignored local directory `build/visual-verification/`:

| View | SHA-256 |
| --- | --- |
| `buggy-closeup.png` | `75004a806248bc1fa4bb3cd4fc54db99b3284d8ad3475b61874f7718ae7c5474` |
| `sector-landscape.png` | `a5410826b4fad3acb038dfeb86846be5e9f25acecc2327bd17dea8426c5b3999` |
| `synthetic-guardian.png` | `47538df119267285a6290fb24b889a28cf5e55b70af78c8147d7d90fe4936d6d` |
| `synthetic-guardian-closeup.png` | `1a1db86d4246722a96c0f4afd99979525304b6ba6988f7427bd1cb62abefe476` |

The images show actual generated terrain, buildings, the vehicle, weapon view model, sky, and synthetic guardian under Linux software OpenGL; they are not mockups. They also show that the world still has large flat areas, visibly simple structures, and stylized models. Unity's `ScreenCapture` does not provide the HUD image in batch mode. The normal Editor cannot create its window under this server's Xvfb backend (`Selected window backend: (null)`), so HUD pixels and its physical size were not visually inspected; only the layout setting was verified.

## Build and verification

- Unity `6000.3.31f1` Android build service: `Result=success`, `ExecMainStatus=0`; `ProjectBuilder.BuildFromCI` checked the required shader assets and completed an ARM64 APK build.
- Current test APK: `build/Android/ProjectAetherfall.apk`, 35,623,783 bytes, SHA-256 `10d8a5a52a264fb057b5e92055118a1358e874a9cc454d0f8b2e13a882c9d80b`. Manifest: ARM64, minimum API 25, target/compile API 37, category `game`, only `INTERNET` permission. APK alignment and v2 signature verify; signer is the local Android Debug key, not a Play release key.
- `Tools/verify_performance.py`, `Tools/verify_campaign.py`, `Tools/verify_mission_routes.py`, and `Tools/verify_combat_budget.py` passed. The texture generator produced a repeatable 512x512 RGBA PNG, SHA-256 `02f4eeebc1727b0278345fc3a261b0bb3335611c04d9c6c5dae106b31ae7f547`.

## Open acceptance

- Detailed, distinct human/player/animal models, architectural meshes, vegetation, water, and region-specific assets remain incomplete; this work did not replace every primitive placeholder.
- No HUD screenshot, physical PS5 controller or Android-device test, Vulkan/GLES on-device shader check, collision/route playthrough, or measured Android frame rate was available. No 30 FPS or photorealism claim is made.
- The current APK is only a local test build. Its debug certificate is not appropriate for a Play release, and installation or Play Protect behavior on a phone has not been tested.