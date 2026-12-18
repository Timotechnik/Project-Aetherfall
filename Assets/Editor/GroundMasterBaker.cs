using UnityEngine;
using UnityEditor;
using System.IO;

public static class GroundMasterBaker
{
    const int Size = 4096;
    static uint Hash(int x, int y, int seed)
    {
        unchecked {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }
    static float Noise(float u, float v, int period, int seed)
    {
        float x=u*period, y=v*period;
        int ix=Mathf.FloorToInt(x), iy=Mathf.FloorToInt(y);
        float a=x-ix,b=y-iy;
        a=a*a*(3-2*a); b=b*b*(3-2*b);
        int x0=ix%period,y0=iy%period,x1=(ix+1)%period,y1=(iy+1)%period;
        const float k=1f/16777215f;
        return Mathf.Lerp(Mathf.Lerp((Hash(x0,y0,seed)&0xffffff)*k,(Hash(x1,y0,seed)&0xffffff)*k,a),
            Mathf.Lerp((Hash(x0,y1,seed)&0xffffff)*k,(Hash(x1,y1,seed)&0xffffff)*k,a),b);
    }
    static byte Byte(float x) { return (byte)Mathf.RoundToInt(Mathf.Clamp01(x)*255); }
    [MenuItem("Aetherfall/Bake 4K Ground Master")]
    public static void Bake()
    {
        var pixels=new Color32[Size*Size];
        System.Threading.Tasks.Parallel.For(0,Size,y=>{
            for(int x=0;x<Size;x++){
                float u=(float)x/Size,v=(float)y/Size;
                float soil=.48f*Noise(u,v,24,11)+.32f*Noise(u,v,128,12)+.20f*Noise(u,v,1024,13);
                float sand=.25f*Noise(u,v,16,21)+.35f*Noise(u,v,256,22)+.40f*Noise(u,v,2048,23);
                float grass=.45f*Noise(u,v,32,31)+.35f*Noise(u,v,192,32)+.20f*Noise(u,v,1024,33);
                float rock=.55f*Noise(u,v,12,41)+.30f*Noise(u,v,96,42)+.15f*Noise(u,v,768,43);
                pixels[y*Size+x]=new Color32(Byte(soil),Byte(sand),Byte(grass),Byte(rock));
            }
        });
        var tex=new Texture2D(Size,Size,TextureFormat.RGBA32,false,true);
        try {
            tex.SetPixels32(pixels); tex.Apply();
            const string path="Assets/Resources/GroundDetail.png";
            File.WriteAllBytes(path,tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture=false;
            importer.maxTextureSize=Size;
            importer.mipmapEnabled=true;
            importer.wrapMode=TextureWrapMode.Repeat;
            importer.anisoLevel=8;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        } finally { Object.DestroyImmediate(tex); }
    }
}
