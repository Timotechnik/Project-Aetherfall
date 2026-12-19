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
NumPy tools installed:

```sh
blender -b --python Tools/build_weapon_blender.py -- --no-render
blender -b --python Tools/build_weapon_blender.py -- --resolution 3840 --samples 32
blender -b --python Tools/render_weapon_studies.py -- --resolution 960 --samples 16
python3 Tools/generate_weapon_textures.py
python3 Tools/compose_weapon_review.py
```

The local review used Blender 4.3.2 and Unity 6000.3.31f1. Unity previews can be
captured with `Aetherfall.Editor.ProjectBuilder.CaptureDetailedWeaponPreviews`
under Xvfb on a headless Linux host. `Aetherfall.Editor.WeaponVisualRegressionChecks.Run`
checks the production visual hierarchy, maps, anchors, and effects.

## Materials and provenance

`Tools/generate_weapon_textures.py` creates deterministic mathematical noise,
procedural wood grain, drawn wear, and a subtle local AO review channel. No
external image, scan, model, or texture is read. Albedo is sRGB; normal,
roughness, metallic, and AO are linear data maps. The AO channel is a procedural
review map, not a claim of a baked mesh-AO pass. Unity uses the packed
metallic/roughness map; Blender uses the separate review maps.

The silhouette and material studies in `docs/weapon-photorealism/studies/` are
created in memory from the project-owned Blender masters. They use no external
reference imagery. The original Vibe preview is preserved unchanged in
`docs/weapon-photorealism/baseline/`.

## Review gates

Technical hashes, dimensions, and non-blank checks are not visual acceptance.
The reviewed images, concrete corrections, and remaining owner/device gates are
recorded in `docs/weapon-photorealism/QUALITY_REPORT.md`. Android LOD/compression
and physical-device FPS remain separate gates; master assets are not optimized
away during the visual review.
