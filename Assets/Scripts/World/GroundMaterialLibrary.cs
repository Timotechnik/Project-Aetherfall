using System;
using UnityEngine;

namespace Aetherfall.World
{
    // One resident pair for all terrain tiles and paved road meshes.
    public static class GroundMaterialLibrary
    {
        public const int LayerCount = 9;
        public const int TextureSize = 1024;
        public static readonly string[] Names = {
            "Earth","Sand","Grass","Rock","Mud","Gravel","Moss","Asphalt","ForestFloor"
        };
        private static Texture2DArray colors, relief;

        public static void Bind(Material material)
        {
            if (!material) throw new ArgumentNullException(nameof(material));
            if (!colors) colors=Resources.Load<Texture2DArray>("GeneratedGround/ColorRough");
            if (!relief) relief=Resources.Load<Texture2DArray>("GeneratedGround/NormalHeightAO");
            if (!colors || !relief || colors.depth!=LayerCount || relief.depth!=LayerCount ||
                colors.width!=TextureSize || colors.height!=TextureSize ||
                relief.width!=TextureSize || relief.height!=TextureSize || colors.mipmapCount<2 || relief.mipmapCount<2)
                throw new InvalidOperationException("Ground PBR pack missing or incomplete. Run Aetherfall/Prepare production ground before play/build.");
            if(!material.HasProperty("_GroundColorRough")||!material.HasProperty("_GroundNormalHeightAO"))
                throw new InvalidOperationException("Nine-layer ground material has incompatible shader properties.");
            material.SetTexture("_GroundColorRough",colors);
            material.SetTexture("_GroundNormalHeightAO",relief);
            material.SetFloat("_GroundNearScale",WorldRenderRange.LegacyMode?.65f:1f);
        }
    }
}
