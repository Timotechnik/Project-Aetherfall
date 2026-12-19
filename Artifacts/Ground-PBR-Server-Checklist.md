# Ground PBR handoff: Unity server checklist

This handoff continues PR #25 (`feature/ground-pbr-terrain`). It intentionally
does not include Unity scene rendering or claim that the shader has compiled in
the Unity Editor.

## Completed in the current branch

- Seven seamless 4096x4096 material sets: soil, sand, grass, forest floor, mud,
  gravel, and rock. Albedo carries height in alpha; packed linear RGBA carries
  tangent normal XY, roughness, and ambient occlusion.
- `GroundSurface.shader` and the matching installer payload bind all seven
  materials. Shared stochastic 2x-lattice offsets suppress visible high
  frequency tile repetition and blend smoothly across lattice/material
  boundaries.
- `WorldAtlas` creates the regional moisture mask after its final RGB blends;
  the idempotent installer also repairs the earlier misplaced-alpha variant.
- Unity import hook requests repeat wrapping, mipmaps, trilinear filtering,
  anisotropy 8, lossless import, correct colour space, and 4096 max size.
- Software anti-tiling comparison: `Artifacts/GroundAntiTiling-Comparison.png`.
- Anti-tiling sample test (96x96; all seven materials; albedo, height, normal
  XY, roughness, and AO; horizontal and vertical one-tile offsets): untreated
  high-frequency correlation is above 0.999; the highest measured after
  stochastic sampling is 0.026. Lattice-boundary continuity test passes.
- The moisture-order migration and normal installer fixture tests pass.
- 4K map, packed-channel, import metadata, and repeat-seam verification passes.
- Local Gitleaks 8.16.0 staged-change scan: no findings. A separate whole-tree
  scan reported eight findings only inside the ignored `.venv-ground` NumPy/
  Pillow installation and its upstream test fixtures; none were in project
  files. The virtual environment was left unchanged.

## Required checks on the Unity development server

1. Use the project's Unity version from `ProjectSettings/ProjectVersion.txt`.
   Open the project and wait for all textures and scripts to import.
2. Resolve any compiler/import errors. Confirm `Aetherfall/GroundSurface`
   compiles for the project's active render pipeline and target graphics APIs;
   this shader requires shader model 3.5.
3. In the actual world scene, capture low-camera-height views of soil, sand,
   grass, forest floor, mud, gravel, rock, and each blended transition. Include
   shoreline moisture and dry ground, plus two adjacent terrain chunks.
4. Inspect for visible stochastic cell boundaries, residual large-scale
   repeats, texture blur/mip transitions, normal-map seams or inverted relief,
   incorrect moisture/material selection, colour-space errors, and shadow/
   specular artifacts. Save before/after screenshots and note Unity version,
   graphics API, render-pipeline settings, camera height, and scene location.
5. If artifacts are found, adjust the shader/texture integration and repeat
   both the software tests and Unity captures. Do not mask shader/import errors
   with fallback materials.
6. On the Unity host, run the commands below from the repository root and
   attach their output plus the render findings to the PR:

   ```sh
   bash Tools/install-ground-tools.sh
   .venv-ground/bin/python Tools/verify_ground_materials.py
   (cd Tools && ../.venv-ground/bin/python test_ground_antitiling.py)
   python3 -m unittest discover -s Tools -p 'test_ground_integration.py'
   python3 -m unittest discover -s Tools -p 'test_ground_height_blend.py'
   python3 Tools/apply_ground_integration.py --check
   git diff --check
   ```

7. Re-run local secret scanning on the staged changes before committing any
   server-side fixes. The cloud scan was performed with:

   ```sh
   gitleaks protect --staged --redact --max-target-megabytes 100
   ```

   Never add scan reports containing secret values to Git.

## Not included in the cloud verification

- Unity Editor import, shader compilation, play-mode terrain rendering, and
  close-range visual acceptance require the Unity development server.
- Software screenshots are texture/sample previews, not Unity scene renders.
- The stochastic shader path samples four coordinates for each of 14 texture
  maps. Verify the desired visual quality in the actual target renderer; do
  not trade away the requested visual quality without approval.

## Additional acceptance gates after review

- Run the nine installer fixture tests and both height-blend regression tests; record actual exit codes.
- Confirm all 14 imported textures retain 4096x4096 dimensions and mipmaps on the active build target.
- Confirm the PBR shader is supported without a Diffuse fallback and inspect Unity compiler diagnostics.
- Exercise pure and mixed material masks, including dry and wet transitions, in the actual renderer. CPU reference results do not establish GPU correctness.
- Do not merge or mark the ground work complete until Unity and visual acceptance evidence exists.
