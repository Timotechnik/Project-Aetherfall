# Lyra MPFB2 Pipeline (Issue #31)

Reproducible, step-by-step pipeline to build an anatomical MPFB2/hm08-based
Lyra character master, export a Unity FBX, validate, and render comparisons.
Replaces the primitive blockout generator. Existing Lyra identity, rig
contracts, solvers and gameplay are preserved (see
`contracts/lyra-contract.json`).

## Dependencies (pinned)

See `dependencies.lock.json` for exact versions, URLs, SHA256 and licenses:
- **Blender 4.3.2** (official Linux archive)
- **MPFB2 v2.0.18** (GPL-3.0 code, CC0 assets) as a Blender extension
- **makehuman_system_assets** (CC0) asset pack

MPFB2 is an authoring tool only; the plugin is NOT embedded in the game
runtime. The CC0 asset pack is not committed to git — reproduce via the
lock file.

## Bootstrap (one-time)

```bash
bash Tools/LyraPipeline/bootstrap.sh
```

Installs MPFB2 as a Blender extension, downloads + verifies the CC0 system
assets, and runs a smoke test (create human, save, reopen).

## Build (all stages)

```bash
bash Tools/LyraPipeline/build.sh                 # preview renders
bash Tools/LyraPipeline/build.sh --resolution 3840 --samples 128  # 4K renders
bash Tools/LyraPipeline/build.sh --skip-render   # geometry/export only
```

Stages (each reads explicit inputs, writes artifacts, exits non-zero on
failure):
1. `create_base.py` — MPFB basemesh + Lyra identity morphs + skin/eyes/
   eyebrows/eyelashes/tongue/teeth/hair/clothing assets + game_engine rig
   → `Artifacts/Lyra/base.blend`
2. `validate_master.py` — mesh/armature/material/asset checks → JSON report
3. `export_fbx.py` — runtime FBX (-Z forward, Y up, no leaf bones)
4. `render_compare.py` — Cycles CPU comparison renders + manifest

Additional stages (run individually on `base.blend`):
- `shape_character.py` — re-apply parametric shaping (idempotent)
- `build_details.py` — add any missing detail assets (idempotent)
- `build_materials.py` — Principled BSDF subsurface approximation
- `bind_rig.py` — validate armature binding and contract bones
- `bake_maps.py` — bake 4K PBR maps + material manifest
- `enhance_materials.py` — derive micro-detail runtime maps (skin pores and
  roughness, hair strand normal/alpha, green iris, woven clothing normal)
- `subdivide_master.py` — lossless high-res body subdivision (shape keys and
  weights preserved)
- `refine_hair.py` — replace hair cards with geometric strand tubes traced
  over the original hairstyle (scalp cap kept as base)
- `refine_face.py` — modeled eyelid rims/crease and geometric eyelashes with
  Blink shape keys copied from the body
- `retopo_garment.py` — Quadriflow retopology of the garment, shrinkwrapped to
  the original silhouette with UVs and weights transferred
- `detail_garment.py` — geometric cloth folds and stitched seam welts on the
  retopologised garment
- `verify_delivery.py` — final artifact verification + hashes

## Presets and contracts

- `presets/lyra.json` — Lyra identity morphs, asset choices, export settings
- `contracts/lyra-contract.json` — existing Lyra contracts (bones,
  blendshapes, visemes, solvers, prefab references) to preserve

## Outputs

- `Artifacts/Lyra/base.blend` — editable anatomical master
- `Artifacts/Lyra/Lyra.fbx` — Unity runtime FBX
- `Artifacts/Lyra/base_validate.json` — validation report
- `Artifacts/Lyra/renders_preview/`, `renders_4k/` — comparison renders
- `Artifacts/Lyra/maps/` — baked 4K PBR maps + manifest (when run)
- `Artifacts/Lyra/delivery_report.json` — delivery verification

## Gates

G0 sources/toolchain, G1 anatomy, G2 materials, G3 rig/expressions,
G4 Blender visual, G5 Unity import/gameplay, G6 comparison/owner visual
approval, G7 Android device. Each gate PASS/FAIL/BLOCKED with evidence.
Automatic tests do not replace visual owner approval.
