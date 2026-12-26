# Lyra character generator – modular architecture

The generator is a chain of independent Blender stages in `Tools/LyraPipeline`.
Each stage reads a `.blend`, writes a `.blend`, and is verified in Unity before
being accepted. Stages never depend on each other's in-memory state.

## Stage chain (`build.sh`)

| Stage | Script | Responsibility |
| --- | --- | --- |
| 1 | `create_base.py` | MPFB base mesh, rig, identity, materials |
| 2 | `enhance_materials.py` | 4K skin, hair, eye, clothing maps |
| 3 | `refine_hair.py` | Groom: strand tracing, clumping, hairline |
| 4 | `refine_anatomy.py` | Structural face/body/hand fields |
| 5 | `refine_face.py` | Lids, lashes, brows, corneal bulge, nail plates |
| 6 | `retopo_garment.py` | Quad retopology, weights, seams |
| 7 | `detail_garment.py` | Folds, seam loops, stitch-free detailing |
| 8 | `fix_garment_clearance.py` | Collision-free garment offset |
| 9 | `export_fbx.py` | Single FBX with meshes and armature |
| 10 | `validate_master.py` | Counts, manifoldness, rig contract |

## Anatomy module (`anatomy_lib.py`)

The MPFB base cage is much smaller than the evaluated character because
identity shape keys scale and reshape it. Landmarks must therefore come from
the **evaluated** mesh (`evaluated_coords`, masks/armature disabled), while
edits are written into **Basis and every shape key** with the same delta. This
keeps all relative keys (expressions) exactly intact:

- `apply_anatomy(obj, ops)` – ellipsoidal and ring `(1 - d²)²` falloff
  displacements, written identically into Basis and every shape key.
- `symmetric(center, radii, amount, direction)` – mirrored op pair.
- An ellipsoid op accepts an optional orthonormal `frame` so ridges (tendons,
  pads) follow bone axes instead of world axes.
- A `kind="ring"` op takes `axis`, `u`, `radii=(ru, rv)`, `tube` and `axial`
  to raise or indent nail folds and joint creases.
- Directions are either `"normal"` (per-vertex normal) or a fixed vector.

`hand_ops` snaps every landmark onto the evaluated hand surface (KD tree) and
derives dorsal/palmar orientation from the real finger bones; running anatomy
before `refine_face.py` makes the nail plates conform to the sculpted nail
fold. New anatomical regions are added as data in `refine_anatomy.py`; the
library itself stays domain-agnostic and reusable for other characters.

## Groom

`refine_hair.py` traces the scalp surface, then:

- `_trace_strands` follows the flow away from the scalp; front hairline
  strands are one step long (fine baby hairs instead of spikes).
- `_clump` pulls each strand toward the nearest guide (0 at root, up to 35 %
  at tip) so tips bundle naturally.
- `_build_strand_mesh` creates tapered tubes with UVs, vertex colors and
  weights copied from the scalp.

## Materials

`enhance_materials.py` generates the maps; `Assets/Editor/LyraMpfbMaterialFix.cs`
binds them to the imported materials (`Lyra_Skin_MPFB`, `Lyra_Eyes_MPFB`,
`Lyra_Hair_MPFB`, `Lyra_Brows_MPFB`, …). The brow material is referenced
directly by `LyraMpfbPrefab.prefab` (guid `e133c219cd8ed27c391711a9fd662c84`).
Skin uses a 4K pore normal plus a tiled micro-normal detail layer.

## Verification

`Assets/Editor/LyraFullVerificationSuite.cs` runs structural checks
(bones, blendshapes, counts, clearance, retopo limits, grip flexion and nail
deformation) and captures 4K views into
`docs/character-photorealism/lyra/verification-4k/`. `validate_master.py`
and `validate_grip.py` add mesh-level checks in Blender (nail-to-skin signed
clearance and garment penetration in relaxed/fist/grip poses). The validator
respects the render masks (`Hide helpers` active, only `Delete.*` disabled),
so hidden helper geometry is not mistaken for a visible poke-through. A change is
only accepted after `GRIP_VALIDATION_PASS` and `FULL_SUITE_PASS`.

The 4K matrix covers full body, face 45/profile, back, collar, hands, feet,
legs, hips, hair side/back, the three lighting conditions (daylight,
overcast, dark+rim), facial expressions/visemes (AA/EE/OU/Blink/Smile+Brow)
and motion poses (walk, arms raised, dialogue, grip, weapon grip), so
deformation and rigging are inspected in motion, not only in rest pose.

## Reproducibility

All saves use `bpy.ops.wm.save_as_mainfile(filepath=..., compress=True)`.
Stage 1–2 need the MPFB asset packs (`/tmp/mpfb/system_assets` on this
machine); stages 3–10 run on the committed artifacts.
