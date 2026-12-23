# Gameplay video regression repair

## Evidence
The committed capture `Lyra_gameplay_terrain_20s.mp4` (c71f08d, blob
8477d5b94ebdfdc7519e415bc2d27f1ec939edb7, 3840x2160/30fps/20s) was visually
inspected at 0, 2, 4, 6, 8, 10, 12, 14, 16 and 18 seconds. It shows
severe torn/ballooned clothing and skin, an incorrect first-person weapon
and glove overlay, a sparse bare route, and abnormal foot motion. The prior
third-person studio video and a static image at 1946abe retain the intact
character mesh: this is a runtime/capture regression, not evidence that
the master FBX must be replaced.

## Changes
- Dedicated live Unity third-person camera; disable the original camera
  hierarchy during capture only. Keep the world streaming player focus at
  the character and warm up meadow patches before recording. Choose dry
  vegetated terrain instead of scoring an industrial road apron highest.
- No per-frame renderer enable/disable, nested Camera.Render or repeated
  ForceLOD. Four authored bone weights, current skin matrices, discrete
  shared-renderer LOD transitions with hysteresis; preserve all material
  slots and do not globally override shared texture mip requests.
- World-space stance/IK using authored bone rotations; fix foot
  orientation multiplication, toe accumulation and idle swing freeze.
  Separate external pose-only locomotion from manual root advancement;
  don't overwrite bind rotations with absolute world Euler angles.
- Bound shader motion in metres; account for the FBX renderer's scale and
  orientation. Keep hair and outfit visible at distance.
- Added CPU-baked vertex/triangle integrity checks in actual gameplay and
  a translated/yawed mesh check in the editor validation. Test output is
  independent of screenshots. This does not certify rasterization.
- Encode to a temporary file, check decode and frame count, only then
  replace the repaired output. The original bad video remains evidence.

## Reproduction / acceptance
Use Unity 6000.3.31f1 with a graphics device (not -nographics), and FFmpeg.
Execute `Aetherfall.Editor.LyraLocomotionValidation.Run` and
`Aetherfall.Editor.LyraTerrainGameplayVideoCapture.Run`.
Default output: `Lyra_gameplay_terrain_20s_repaired.mp4`. Optional
`LYRA_VIDEO_WIDTH=1280 LYRA_VIDEO_HEIGHT=720 LYRA_VIDEO_FRAMES=60` for a
short technical smoke capture; the full gate requires all 600 frames.
Inspect the actual rendered video at idle, walk, run, stop and turns for
intact body and outfit, foot-ground contact, framing, and real terrain
coverage. If the skin geometry checks pass but the image is corrupted,
investigate the render backend; CPU BakeMesh is not a GPU visual test.

**Status:** source changes and static checks only in the review
environment. Unity player/editor, final image inspection and device
performance have not been executed here. The exact visual root cause has
not been experimentally isolated; this corrects concrete defects and
makes the next capture fail on gross measurable deformation. The review
branch has diverged from the separate complete-world review branch;
terrain quality is not certified by this repair.

## Complete-world integration branch
The complete world review commit 219362848 and repaired Lyra commit
d042a1f are combined in a separate two-parent integration commit.
The complete world contributes all 97 non-conflicting tree changes;
six shared text paths were merged (project builder, player controller,
performance and inventory tools, ignore rules and provenance CSV).
No source branch or main is overwritten. GroundProductionImporter.Prepare
now runs before the gameplay capture enters play mode. This includes the
existing generated ground material source maps, meadow streaming, trees,
regional environment and other world changes in the same project tree.

The asset-rights CSV is a union of existing evidence with actual source
hashes corrected where locally available; it still has 101 already
unrecorded asset paths. It is NOT a complete legal or byte-level asset audit.
Run Tools/update_asset_rights_inventory.py --write against the complete
checkout and review provenance; do not treat the failed source workflow as
a PASS. Unity compilation, rendering and performance remain unverified.
