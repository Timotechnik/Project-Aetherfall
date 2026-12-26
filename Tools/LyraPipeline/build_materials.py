"""Stage: build_materials.py — configure Principled BSDF skin material with
subsurface scattering on the Lyra basemesh (PDF/Masterplan P2 contract).

Opens base.blend, ensures the skin material uses Principled BSDF with a
physically plausible subsurface weight, and saves. The MPFB GAMEENGINE
material is kept as the base; SSS is added as an approximation (documented:
not equivalent to Cycles SSS).

Run: blender -b Artifacts/Lyra/base.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/build_materials.py
"""
import bpy


def main():
    # Find skin material (name contains 'skin' or the basemesh material).
    body = bpy.data.objects.get("Lyra")
    if body is None:
        print("WARN: Lyra basemesh not found")
        return
    for slot in body.material_slots:
        mat = slot.material
        if not mat or not mat.use_nodes:
            continue
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if not bsdf:
            continue
        # Subsurface approximation (documented, not physically measured SSS).
        if "Subsurface Weight" in bsdf.inputs:
            bsdf.inputs["Subsurface Weight"].default_value = 0.15
        if "Subsurface Radius" in bsdf.inputs:
            bsdf.inputs["Subsurface Radius"].default_value = (0.36, 0.21, 0.13)
        if "Metallic" in bsdf.inputs:
            bsdf.inputs["Metallic"].default_value = 0.0  # skin is non-metallic
        print("SSS configured on material:", mat.name)

    bpy.ops.wm.save_mainfile()
    print("BUILD_MATERIALS_DONE")


if __name__ == "__main__":
    main()
