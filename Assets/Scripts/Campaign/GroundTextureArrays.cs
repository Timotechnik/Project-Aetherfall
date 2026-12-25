using System;
using Aetherfall.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.Campaign
{
    public static class GroundTextureArrays
    {
        private static readonly string[] Names={"soil","sand","grass","forest","mud","gravel","rock"};
        public const int Resolution=4096, MipCount=13, LayerCount=7;

        private static Texture2DArray resourceAlbedo,resourceMaps;
#if UNITY_EDITOR
        private static Texture2DArray regressionAlbedo,regressionMaps;
#endif

        public static void BindResources(Material material)
        {
#if UNITY_EDITOR
            if(Application.isPlaying&&SaveSystem.IsRegressionSavePathActive)
            {
                try
                {
                    if(!regressionAlbedo)regressionAlbedo=CreateRegressionArray(true);
                    if(!regressionMaps)regressionMaps=CreateRegressionArray(false);
                    BindRegression(material,regressionAlbedo,regressionMaps);
                    return;
                }
                catch
                {
                    ReleaseCached();
                    throw;
                }
            }
#endif
            if(Application.isPlaying && QualitySettings.globalTextureMipmapLimit!=0)
                QualitySettings.globalTextureMipmapLimit=0;
            if(resourceAlbedo&&resourceMaps)
            {
                Bind(material,resourceAlbedo,resourceMaps);
                return;
            }
            ReleaseCached();
            try
            {
                resourceAlbedo=Create(true,LoadResource,Resources.UnloadAsset);
                resourceMaps=Create(false,LoadResource,Resources.UnloadAsset);
                Bind(material,resourceAlbedo,resourceMaps);
            }
            catch
            {
                ReleaseCached();
                throw;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ReleaseCached()
        {
            Release(resourceAlbedo);
            Release(resourceMaps);
            resourceAlbedo=null;
            resourceMaps=null;
#if UNITY_EDITOR
            Release(regressionAlbedo);
            Release(regressionMaps);
            regressionAlbedo=null;
            regressionMaps=null;
#endif
        }

        private static void Release(Texture2DArray array)
        {
            if(!array)return;
            if(Application.isPlaying)UnityEngine.Object.Destroy(array);
            else UnityEngine.Object.DestroyImmediate(array);
        }

#if UNITY_EDITOR
        private static Texture2DArray CreateRegressionArray(bool albedo)
        {
            var array=new Texture2DArray(1,1,LayerCount,TextureFormat.RGBA32,false,!albedo)
            {
                name=albedo?"Runtime regression ground albedo":"Runtime regression ground maps",
                wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear
            };
            Color[] pixel={albedo?new Color(.32f,.35f,.31f,1f):new Color(.5f,.5f,1f,1f)};
            for(int layer=0;layer<LayerCount;layer++)array.SetPixels(pixel,layer);
            array.Apply(false,true);
            return array;
        }

        private static void BindRegression(Material material,Texture2DArray albedo,Texture2DArray maps)
        {
            if(!material||!material.HasProperty("_GroundAlbedoArray")||!material.HasProperty("_GroundMapsArray"))
                throw new InvalidOperationException("Ground shader has no array bindings for runtime regression.");
            material.SetTexture("_GroundAlbedoArray",albedo);
            material.SetTexture("_GroundMapsArray",maps);
        }
#endif

        private static Texture2D LoadResource(string key)
        {
            return Resources.Load<Texture2D>("GroundPBR/"+key);
        }

        public static void Bind(Material material, Texture2DArray albedo, Texture2DArray maps)
        {
            if(!material)throw new ArgumentNullException(nameof(material));
            if(!material.HasProperty("_GroundAlbedoArray")||!material.HasProperty("_GroundMapsArray"))
                throw new InvalidOperationException("Ground shader has no array bindings.");
            Validate(albedo,true);
            Validate(maps,false);
            material.SetTexture("_GroundAlbedoArray",albedo);
            material.SetTexture("_GroundMapsArray",maps);
        }

        public static void Validate(Texture2DArray array,bool albedo)
        {
            if(!array||array.width!=Resolution||array.height!=Resolution||
                array.depth!=LayerCount||array.mipmapCount!=MipCount||
                array.format!=TextureFormat.RGBA32||
                UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(array.graphicsFormat)!=albedo)
                throw new InvalidOperationException("Invalid ground texture array: expected="+
                    Resolution+"x"+Resolution+"x"+LayerCount+", mips="+MipCount+", format="+
                    TextureFormat.RGBA32+", sRGB="+albedo+"; actual="+DescribeArray(array)+
                    "; renderer="+DescribeGraphicsCapabilities());
        }

        public static string DescribeArray(Texture2DArray array)
        {
            if(!array)return "<null>";
            return array.width+"x"+array.height+"x"+array.depth+", mips="+array.mipmapCount+
                ", format="+array.format+", graphicsFormat="+array.graphicsFormat+
                ", sRGB="+UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(array.graphicsFormat);
        }

        public static string DescribeGraphicsCapabilities()
        {
            return "deviceType="+SystemInfo.graphicsDeviceType+
                ", api="+SystemInfo.graphicsDeviceVersion+", shaderLevel="+SystemInfo.graphicsShaderLevel+
                ", maxTextureSize="+SystemInfo.maxTextureSize+", supports2DArrayTextures="+
                SystemInfo.supports2DArrayTextures+", copyTextureSupport="+SystemInfo.copyTextureSupport+
                ", asyncGPUReadback="+SystemInfo.supportsAsyncGPUReadback+", colorSpace="+QualitySettings.activeColorSpace;
        }

        // A future archive reader can supply the same exact texture data.
        public static Texture2DArray Create(bool albedo, Func<string,Texture2D> load, Action<Texture2D> release=null)
        {
            if(load==null)throw new ArgumentNullException(nameof(load));
            if(!SystemInfo.supports2DArrayTextures ||
                (SystemInfo.copyTextureSupport & (CopyTextureSupport.Basic|CopyTextureSupport.DifferentTypes)) != (CopyTextureSupport.Basic|CopyTextureSupport.DifferentTypes))
                throw new NotSupportedException("Lossless ground texture array copies are unavailable; renderer="+
                    DescribeGraphicsCapabilities());
            if(QualitySettings.globalTextureMipmapLimit!=0)
                throw new InvalidOperationException("Ground array creation requires full-resolution mipmaps.");
            if(SystemInfo.maxTextureSize<Resolution)
                throw new NotSupportedException("Full-resolution ground textures are unavailable; renderer="+
                    DescribeGraphicsCapabilities());
            var array=new Texture2DArray(Resolution,Resolution,LayerCount,TextureFormat.RGBA32,true,!albedo)
            {
                name=albedo?"Ground albedo and height":"Ground normal roughness AO",
                wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=8
            };
            try
            {
                // Release the CPU backing before GPU copies; Apply afterward would overwrite them.
                array.Apply(false,true);
                for(int layer=0;layer<Names.Length;layer++)
                {
                    string key=Names[layer]+(albedo?"_albedo":"_maps");
                    Texture2D source=load(key);
                    try
                    {
                        if(!source||source.width!=Resolution||source.height!=Resolution||
                            source.mipmapCount!=MipCount||source.graphicsFormat!=array.graphicsFormat)
                            throw new InvalidOperationException("Incompatible lossless ground texture: "+key);
                        for(int mip=0;mip<MipCount;mip++)
                            UnityEngine.Graphics.CopyTexture(source,0,mip,array,layer,mip);
                    }
                    finally
                    {
                        if(source)release?.Invoke(source);
                    }
                }
                Validate(array,albedo);
                return array;
            }
            catch
            {
                if(Application.isPlaying)UnityEngine.Object.Destroy(array);
                else UnityEngine.Object.DestroyImmediate(array);
                throw;
            }
        }
    }
}
