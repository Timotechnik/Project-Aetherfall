# Identical-camera Blender/Unity comparisons

This folder contains five direct comparison images, one for each weapon. The
previous `comparisons/` images used different Blender and Unity cameras; these
new images use the same relative perspective by construction.

## Camera

- Perspective camera, vertical FOV 50 degrees.
- Unity position: `[1.190919, 0.635157, 1.190919]`, target `[0, 0, 0]`.
- Blender position: `[-1.190919, -1.190919, 0.635157]`, target `[0, 0, 0]`
  using the project's `bp(x,y,z) = (-x,-z,y)` conversion.
- Blender: vertical sensor fit, 24 mm sensor height, approximately 25.734083 mm lens.
- Source images: 960x540; Blender Cycles 4 samples; Unity production viewmodel.
- Lighting, color management and material shaders remain engine-specific. The
  comparison is about camera alignment, not a claim of identical rendering or
  photorealistic owner acceptance.

## Files

- `Weapon0_...` through `Weapon4_..._blender_unity_same_camera.jpg`: the five
  requested side-by-side comparison images.
- `sources/blender/` and `sources/unity/`: the ten source images used to compose
  them, retained for hash-backed verification.
- `manifest.json`: camera parameters and SHA-256 hashes for every source and
  comparison image.

The matched captures were a small, sequential follow-up only because the
previous images did not have identical camera perspectives. No full 4K render
series was started for this folder.
