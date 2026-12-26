"""Extract all material colors from the Lyra MPFB blend file.

Run: blender -b Artifacts/Lyra/base_skinned.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/extract_materials.py
"""
import bpy
import json


def main():
    materials = {}
    for mat in bpy.data.materials:
        if not mat.use_nodes:
            continue
        bsdf = mat.node_tree.nodes.get("Principled BSDF")
        if not bsdf:
            continue
        
        color = None
        if "Base Color" in bsdf.inputs:
            base_color = bsdf.inputs["Base Color"].default_value
            color = [round(base_color[0], 3), round(base_color[1], 3), round(base_color[2], 3), round(base_color[3], 3)]
        
        rough = None
        if "Roughness" in bsdf.inputs:
            rough = round(bsdf.inputs["Roughness"].default_value, 3)
        
        metal = None
        if "Metallic" in bsdf.inputs:
            metal = round(bsdf.inputs["Metallic"].default_value, 3)
        
        materials[mat.name] = {
            "base_color": color,
            "roughness": rough,
            "metallic": metal,
        }
        print(f"Material: {mat.name}")
        print(f"  Base Color: {color}")
        print(f"  Roughness: {rough}")
        print(f"  Metallic: {metal}")
    
    # Also check which materials are actually assigned to objects
    print("\n=== ASSIGNED MATERIALS ===")
    for obj in bpy.data.objects:
        if obj.type == 'MESH':
            for slot in obj.material_slots:
                if slot.material:
                    print(f"  {obj.name}: {slot.material.name}")
    
    with open("Artifacts/Lyra/materials_extracted.json", "w") as f:
        json.dump(materials, f, indent=2)
    print("\nEXTRACT_MATERIALS_DONE")


if __name__ == "__main__":
    main()
