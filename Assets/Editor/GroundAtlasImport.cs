using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    public sealed class GroundAtlasImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            bool albedo = assetPath == "Assets/Resources/GroundBakedAlbedo.png";
            bool surface = assetPath == "Assets/Resources/GroundBakedSurface.png";
            if (!albedo && !surface) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = albedo;
            importer.alphaSource = surface ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 16384;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = false;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 4096;
            android.format = TextureImporterFormat.ASTC_4x4;
            importer.SetPlatformTextureSettings(android);
        }
    }
}
