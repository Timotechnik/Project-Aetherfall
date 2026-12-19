# Weapon photorealism V2 — asset pipeline

## Scope

These are original, fictional, non-functional exterior studies for the five
existing visual slots. They contain no real construction dimensions, internal
mechanisms, ammunition data, damage values, or other gameplay data. The
`WeaponSystem` and gameplay scripts are not part of this asset pipeline.

## Editable masters and runtime exports

- `art/weapon-photorealism/blender/Weapon0_impulse-pistol.blend`
- `art/weapon-photorealism/blender/Weapon1_storm-rifle.blend`
- `art/weapon-photorealism/blender/Weapon2_scatter-shotgun.blend`
- `art/weapon-photorealism/blender/Weapon3_bolt-launcher.blend`
- `art/weapon-photorealism/blender/Weapon4_rocket-launcher.blend`
- `Assets/Resources/Weapons/Models/Weapon0.fbx` … `Weapon4.fbx`

The Blender files retain named object groups, UVs, bevel modifiers, weighted
normals, materials, a review camera, and studio lights. FBX files are evaluated
exports for Unity. `WeaponVisualFactory` normalizes the FBX root to a metre-scale
identity transform and preserves the animation anchors; it does not replace the
hand, slot anchors, ammunition, or gameplay logic.

## Reproduce

From the repository root, with Blender 4.3 and the project's Python/Pillow/
NumPy tools installed. Run the render commands sequentially, not in parallel:

```sh
python3 Tools/generate_weapon_textures.py
python3 Tools/generate_weapon_textures.py --verify
blender -b --python Tools/build_weapon_blender.py -- --no-render
blender -b --python Tools/check_weapon_uv.py -- --resolution 960 --samples 8
blender -b --python Tools/render_weapon_studies.py -- --resolution 640 --samples 8
blender -b --python Tools/render_weapon_material_lab.py -- --resolution 384 --samples 8
blender -b --python Tools/render_weapon_reviews.py -- --resolution 3840 --samples 8 --render-all
python3 Tools/compose_weapon_review.py --unity build/visual-verification-v10/weapon-previews
```

`render_weapon_reviews.py` opens existing masters without saving over them.
Use `--only 0` … `--only 4` for an individual weapon. Overall orthographic views
are fitted to evaluated model bounds; detail views intentionally remain close
ups. The review floor is not exported and is hidden in the seamless review
background. UVs use physical-size density scaling in addition to smart-project
islands.

The local review used Blender 4.3.2 and Unity 6000.3.31f1. Unity previews can be
captured with `Aetherfall.Editor.ProjectBuilder.CaptureDetailedWeaponPreviews`
under Xvfb on a headless Linux host. Start at most one Unity instance. Run
`Aetherfall.Editor.WeaponVisualRegressionChecks.Run` separately for the
production visual hierarchy, maps, anchors, and effects.

## Materials and provenance

`Tools/generate_weapon_textures.py` creates deterministic mathematical noise,
procedural wood grain, drawn wear, and a subtle local AO review channel. No
external image, scan, model, or texture is read. Albedo is sRGB; normal,
roughness, metallic, and AO are linear data maps. The AO channel is a procedural
review map, not a claim of a baked mesh-AO pass. Unity uses the packed
metallic/roughness map; Blender uses the separate review maps. Metallic is
kept nearly uniform on manufactured surfaces; wear is carried by albedo and
roughness so broad noise cannot create camouflage-like patches. The final
review capture directory is `build/visual-verification-v10/weapon-previews`.

The silhouette and material studies in `docs/weapon-photorealism/studies/` are
created in memory from the project-owned Blender masters. They use no external
reference imagery. The original Vibe preview is preserved unchanged in
`docs/weapon-photorealism/baseline/`.

## Review gates

Technical hashes, dimensions, and non-blank checks are not visual acceptance.
The reviewed images, concrete corrections, provisional ratings, and remaining
owner/device gates are recorded in `docs/weapon-photorealism/QUALITY_REPORT.md`.
Android LOD/compression and physical-device FPS remain separate gates; master
assets are not optimized away during the visual review.

## V3 detail pass

The current V3 checkpoint uses generator `aetherfall-weapon-pbr-5`, lossless
PNG data maps, exterior bores, named fine details and a weapon-wide UV atlas.
The atlas is preserved through FBX export and checked for out-of-range
coordinates and overlapping object bounds. See
`docs/weapon-photorealism/V3_STATUS.md` for completed checks and the still-open
photorealism, HDR/target-device, gameplay and owner-approval gates. The final
15 camera-match comparisons and their 30 full 4K source PNGs are in
`docs/weapon-photorealism/v3/comparisons-4k/`; each comparison contains two
native 3840×2160 panels. Historical V2 images are not final V3 visual acceptance.
