using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.Campaign
{
    public static class GroundTextureArrays
    {
        private static readonly string[] Names={"soil","sand","grass","forest","mud","gravel","rock"};
        public const int Resolution=4096, MipCount=13, LayerCount=7;

        // A future archive reader can supply the same exact texture data.
        public static Texture2DArray Create(bool albedo, Func<string,Texture2D> load, Action<Texture2D> release=null)
        {
            if(load==null)throw new ArgumentNullException(nameof(load));
            if(!SystemInfo.supports2DArrayTextures ||
                (SystemInfo.copyTextureSupport & CopyTextureSupport.DifferentTypes)==0)
                throw new NotSupportedException("Lossless ground texture array copies are unavailable.");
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
                            Graphics.CopyTexture(source,0,mip,array,layer,mip);
                    }
                    finally
                    {
                        if(source)release?.Invoke(source);
                    }
                }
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
