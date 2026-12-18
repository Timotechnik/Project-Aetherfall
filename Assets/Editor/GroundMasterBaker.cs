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
    static void ExportMasters(Color32[] packed)
    {
        const string folder="GroundMasters";
        Directory.CreateDirectory(folder);
        string[] names={"Earth","Sand","Grass","Rock"};
        Color[] tint={new Color(.34f,.235f,.155f),new Color(.70f,.61f,.43f),new Color(.28f,.39f,.19f),new Color(.43f,.42f,.40f)};
        float[] rough={.91f,.86f,.92f,.82f};
        float[] relief={.035f,.008f,.018f,.055f};
        var output=new Color32[packed.Length];
        var tex=new Texture2D(Size,Size,TextureFormat.RGBA32,false,true);
        try {
            for(int c=0;c<4;c++){
                for(int mode=0;mode<3;mode++){
                    for(int y=0;y<Size;y++) for(int x=0;x<Size;x++){
                        int i=y*Size+x;
                        float h=Channel(packed[i],c);
                        if(mode==0){
                            Color col=tint[c]*(.45f+1.15f*h);
                            output[i]=new Color32(Byte(col.r),Byte(col.g),Byte(col.b),255);
                        } else if(mode==1){
                            float dx=(Channel(packed[y*Size+(x+1)%Size],c)-Channel(packed[y*Size+(x+Size-1)%Size],c))*relief[c]*Size/7f;
                            float dy=(Channel(packed[((y+1)%Size)*Size+x],c)-Channel(packed[((y+Size-1)%Size)*Size+x],c))*relief[c]*Size/7f;
                            Vector3 n=new Vector3(-dx,-dy,1).normalized;
                            output[i]=new Color32(Byte(n.x*.5f+.5f),Byte(n.y*.5f+.5f),Byte(n.z*.5f+.5f),255);
                        } else {
                            output[i]=new Color32(Byte(rough[c]+(.5f-h)*.12f),Byte(.75f+.25f*h),0,255);
                        }
                    }
                    tex.SetPixels32(output);tex.Apply();
                    string suffix=mode==0?"Albedo":mode==1?"Normal":"RoughAO";
                    File.WriteAllBytes(Path.Combine(folder,names[c]+"_4K_"+suffix+".png"),tex.EncodeToPNG());
                }
            }
        } finally { Object.DestroyImmediate(tex); }
    }
    static float Channel(Color32 p,int c)
    {
        return (c==0?p.r:c==1?p.g:c==2?p.b:p.a)/255f;
    }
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
            ExportMasters(pixels);
        } finally { Object.DestroyImmediate(tex); }
    }
}
