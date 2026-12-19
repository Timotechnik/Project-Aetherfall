using System;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    internal sealed class GroundPbrTexturePostprocessor : AssetPostprocessor
    {
        private const string GroundTextureDirectory = "Assets/Resources/GroundPBR/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(GroundTextureDirectory, StringComparison.Ordinal)) return;

            var importer = (TextureImporter)assetImporter;
            bool albedo = assetPath.EndsWith("_albedo.png", StringComparison.OrdinalIgnoreCase);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = albedo;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 8;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = false;
        }
    }
}
