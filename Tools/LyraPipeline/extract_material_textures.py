"""Extract texture references from all Lyra materials.

Run: blender -b Artifacts/Lyra/base_skinned.blend --python-exit-code 1 --python \
       Tools/LyraPipeline/extract_material_textures.py
"""
import bpy
import json


def main():
    materials = {}
    for mat in bpy.data.materials:
        if not mat.use_nodes:
            continue
        
        textures = []
        for node in mat.node_tree.nodes:
            if node.type == 'TEX_IMAGE' and node.image:
                img = node.image
                textures.append({
                    "name": node.name,
                    "image": img.name,
                    "filepath": img.filepath,
                    "size": list(img.size),
                })
                print(f"  Texture node '{node.name}': {img.name} -> {img.filepath} (size: {list(img.size)})")
        
        if textures:
            materials[mat.name] = textures
            print(f"Material {mat.name}: {len(textures)} texture(s)")
        else:
            print(f"Material {mat.name}: NO textures")
    
    with open("Artifacts/Lyra/material_textures.json", "w") as f:
        json.dump(materials, f, indent=2)
    print("\nEXTRACT_TEXTURES_DONE")


if __name__ == "__main__":
    main()
