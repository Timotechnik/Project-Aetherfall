using System;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    public static class GroundPbrAcceptance
    {
        [MenuItem("Aetherfall/Validation/Ground PBR")]
        public static void Validate()
        {
            const string shaderPath = "Assets/Resources/GroundSurface.shader";
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Ground PBR shader missing, unsupported or contains compiler errors.");
            string[] materials = { "soil", "sand", "grass", "forest", "mud", "gravel", "rock" };
            using (var scope = new MaterialScope(shader))
            {
                foreach (string name in materials)
                foreach (string suffix in new[] { "albedo", "maps" })
                {
                    string path = "Assets/Resources/GroundPBR/" + name + "_" + suffix + ".png";
                    var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (!texture || importer == null || texture.width != 4096 ||
                        texture.height != 4096 || texture.mipmapCount != 13 ||
                        importer.sRGBTexture != (suffix == "albedo") ||
                        importer.alphaSource != TextureImporterAlphaSource.FromInput ||
                        importer.alphaIsTransparency || !importer.mipmapEnabled ||
                        importer.wrapModeU != TextureWrapMode.Repeat ||
                        importer.wrapModeV != TextureWrapMode.Repeat ||
                        importer.filterMode != FilterMode.Trilinear || importer.anisoLevel != 8 ||
                        importer.textureCompression != TextureImporterCompression.Uncompressed)
                        throw new InvalidOperationException("Ground PBR import validation failed: " + path);

                }
                int previousMipLimit=QualitySettings.globalTextureMipmapLimit;
                try
                {
                    QualitySettings.globalTextureMipmapLimit=0;
                    Aetherfall.Campaign.GroundTextureArrays.BindResources(scope.Value);
                    foreach(string property in new[]{"_GroundAlbedoArray","_GroundMapsArray"})
                        Aetherfall.Campaign.GroundTextureArrays.Validate(scope.Value.GetTexture(property) as Texture2DArray,property=="_GroundAlbedoArray");
                }
                finally
                {
                    if(!Application.isPlaying)
                    {
                        Aetherfall.Campaign.GroundTextureArrays.ReleaseCached();
                        QualitySettings.globalTextureMipmapLimit=previousMipLimit;
                    }
                }
            }
            Debug.Log("GROUND_PBR_IMPORT_GATE_PASS: 14 textures; target=" +
                EditorUserBuildSettings.activeBuildTarget + "; graphics=" + SystemInfo.graphicsDeviceType +
                ". Visual and device acceptance remain separate.");
        }

        private sealed class MaterialScope : IDisposable
        {
            public Material Value { get; }
            public MaterialScope(Shader shader) { Value = new Material(shader); }
            public void Dispose() { UnityEngine.Object.DestroyImmediate(Value); }
        }
    }
}
