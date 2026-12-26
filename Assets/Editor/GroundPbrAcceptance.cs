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
            Debug.Log("GROUND_PBR_RENDERER: "+Aetherfall.Campaign.GroundTextureArrays.DescribeGraphicsCapabilities());
            GroundProductionImporter.Prepare();
            var production=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/GroundSurface.shader");
            if(!production||!production.isSupported||ShaderUtil.ShaderHasError(production))
                throw new InvalidOperationException("Nine-layer production ground shader missing or invalid.");
            using(var productionScope=new MaterialScope(production))
                Aetherfall.World.GroundMaterialLibrary.Bind(productionScope.Value);
            // The older seven-layer 4K source pack has different channels and layer order.
            // Validate it in isolation; never bind it to the nine-layer runtime shader.
            const string shaderPath = "Assets/Editor/GroundPbrReference.shader";
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (!shader)
                throw new InvalidOperationException("Ground PBR shader is missing: "+shaderPath);
            bool shaderSupported=shader.isSupported;
            bool shaderHasErrors=ShaderUtil.ShaderHasError(shader);
            var shaderMessages=ShaderUtil.GetShaderMessages(shader);
            if(shaderHasErrors)
                foreach(var message in shaderMessages)
                    Debug.LogError("GROUND_PBR_SHADER_ERROR: "+message.file+":"+message.line+" ["+
                        message.platform+" / "+message.severity+"] "+message.message);
            Debug.Log("GROUND_PBR_SHADER_STATUS: supported="+shaderSupported+", hasErrors="+
                shaderHasErrors+", compilerMessages="+shaderMessages.Length);
            if(!shaderSupported||shaderHasErrors)
                throw new InvalidOperationException("Ground PBR shader unsupported or contains compiler errors; supported="+
                    shaderSupported+", hasErrors="+shaderHasErrors+", compilerMessages="+shaderMessages.Length);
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
                    VerifyCopiedMipmaps(scope.Value,materials);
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

        private static void VerifyCopiedMipmaps(Material material,string[] names)
        {
            if(!SystemInfo.supportsAsyncGPUReadback)
                throw new NotSupportedException("Ground array content acceptance requires GPU readback.");
            foreach(bool albedo in new[]{true,false})
            {
                var array=(Texture2DArray)material.GetTexture(albedo?"_GroundAlbedoArray":"_GroundMapsArray");
                for(int layer=0;layer<names.Length;layer++)
                {
                    var source=AssetDatabase.LoadAssetAtPath<Texture2D>(
                        "Assets/Resources/GroundPBR/"+names[layer]+(albedo?"_albedo.png":"_maps.png"));
                    if(!source)throw new InvalidOperationException("Missing source for GPU comparison.");
                    try
                    {
                        for(int mip=0;mip<array.mipmapCount;mip++)
                        {
                            int size=Mathf.Max(1,array.width>>mip);
                            // Compare complete mip levels in bounded strips to limit transient memory.
                            for(int y=0;y<size;y+=128)
                            {
                                int rows=Mathf.Min(128,size-y);
                                var expected=UnityEngine.Rendering.AsyncGPUReadback.Request(source,mip,0,size,y,rows,0,1);
                                expected.WaitForCompletion();
                                if(expected.hasError)throw new InvalidOperationException("Source GPU readback failed.");
                                byte[] bytes=expected.GetData<byte>().ToArray();
                                var actual=UnityEngine.Rendering.AsyncGPUReadback.Request(array,mip,0,size,y,rows,layer,1);
                                actual.WaitForCompletion();
                                if(actual.hasError)throw new InvalidOperationException("Array GPU readback failed.");
                                var data=actual.GetData<byte>();
                                if(data.Length!=bytes.Length)throw new InvalidOperationException("Ground GPU mip size mismatch.");
                                for(int i=0;i<bytes.Length;i++)
                                    if(data[i]!=bytes[i])throw new InvalidOperationException(
                                        $"Ground GPU content mismatch: {names[layer]}, albedo={albedo}, mip={mip}, row={y}, byte={i}");
                            }
                        }
                    }
                    finally { Resources.UnloadAsset(source); }
                }
            }
            Debug.Log("GROUND_ARRAY_CONTENT_PASS: 182 complete GPU mip comparisons.");
        }

        private sealed class MaterialScope : IDisposable
        {
            public Material Value { get; }
            public MaterialScope(Shader shader) { Value = new Material(shader); }
            public void Dispose() { UnityEngine.Object.DestroyImmediate(Value); }
        }
    }
}
