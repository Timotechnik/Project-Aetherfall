# Weapon V3 — photorealism detail and integration status

**Status: V3-Zwischenstand, keine fotorealistische 100-%- oder Besitzerabnahme.**

## Implemented V3 work

- Rebuilt all five editable Blender masters and evaluated FBX exports with exterior bores at muzzles/barrels/optics, additional named fasteners, machining grooves, cooling slots, barrel flutes, pump/heat bands and ring fasteners. Mesh-object counts are `87/110/76/108/55` for slots `0..4`.
- Added a weapon-wide UV atlas with unique padded object cells. The UV checker now preserves the master atlas instead of generating a new layout, checks coordinates outside 0–1 and rejects overlapping object bounds. All five current atlases report zero overlapping bounds.
- Generated deterministic V5 4K PBR masters: periodic multi-scale noise, micro-pores, layered scratches/impact marks, material-specific normal strengths, high-quality sRGB albedo and lossless PNG roughness/metallic/AO data maps. Metallic remains nearly uniform on manufactured metal to avoid camouflage-like patches.
- Aligned Unity material tints and normal scales with the Blender materials, made missing PBR maps fail fast, enabled consistent metallic keywords and corrected initial visual weapon selection. Particle occlusion now respects depth testing.
- Improved Blender Principled coat/reflection controls, Cycles bounces/denoising and larger studio lights. Improved the isolated Unity preview with calibrated lights, a review background and soft shadows; global game lighting and ProjectSettings were not changed.

## Technical checks completed

- `generate_weapon_textures.py --verify`: 20 deterministic files, 4096×4096 PBR maps and 256×256 particles.
- Blender V3 build: all five masters/FBX exports completed sequentially.
- UV atlas validation: five masters, no missing UVs, no out-of-range coordinates, zero overlapping object bounds.
- Unity `WeaponVisualRegressionChecks.Run`: exit 0; renderer counts `87/110/76/108/55`, 4K maps, anchors, reload motion and effects.
- Unity `AmmoRegressionChecks.Run`: exit 0; 6,340 ammunition combinations.
- Unity `InventoryRegressionChecks.RunRelevantRegressions`: exit 0, including save, collision, dialogue, story and inventory regressions.
- Fifteen small matched-camera preview pairs (three perspectives per weapon) were rendered sequentially and visually inspected. Camera fitting uses evaluated bounds, identical relative targets/distances/FOV and calibrated preview lighting.

## Visual and integration gates still open

- The models remain procedural hard-surface studies. The requested cinematic/filmic photorealism at 100% is **not achieved or certified** by these technical checks or by successful renders.
- Shared procedural material families are not yet replaced by fully baked, weapon-specific high-to-low PBR/AO atlases. Real mesh-AO, tangent/seam review and per-weapon texel-density validation remain open.
- Blender AgX and Unity gamma/Standard shading are not a shared color-management transform. HDR emission/bloom, reflection probes/HDRI and target-GPU rendering have not been validated.
- The small preview pairs are not the requested final 4K multi-view acceptance set. Final 4K comparisons and Unity import parity must be visually reviewed after the V3 render pass.
- Actual `WeaponSystem.Fire()`/`Reload()` integrated gameplay captures, first-person hand alignment, physical controller testing, full gameplay acceptance, Android LOD/compression/RAM/FPS and target-device visual review are not performed here and remain explicitly open.
- Project-owner visual approval and authorship/redistribution-rights approval remain required. Existing ProjectSettings modifications and untracked ProjectSettings files were left untouched.

Historical V2 renders, studies and comparisons remain useful as prior-version evidence; they are not to be presented as final V3 photorealism acceptance.
