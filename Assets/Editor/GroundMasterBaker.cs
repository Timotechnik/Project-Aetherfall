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
        int x0=((ix%period)+period)%period,y0=((iy%period)+period)%period,x1=(x0+1)%period,y1=(y0+1)%period;
        const float k=1f/16777215f;
        return Mathf.Lerp(Mathf.Lerp((Hash(x0,y0,seed)&0xffffff)*k,(Hash(x1,y0,seed)&0xffffff)*k,a),
            Mathf.Lerp((Hash(x0,y1,seed)&0xffffff)*k,(Hash(x1,y1,seed)&0xffffff)*k,a),b);
    }
    static byte Byte(float x) { return (byte)Mathf.RoundToInt(Mathf.Clamp01(x)*255); }
    static float Height(float u,float v,int c)
    {
        switch(c){
            case 0:return .48f*Noise(u,v,24,11)+.32f*Noise(u,v,128,12)+.20f*Noise(u,v,1024,13);
            case 1:return .25f*Noise(u,v,16,21)+.35f*Noise(u,v,256,22)+.40f*Noise(u,v,2048,23);
            case 2:return .45f*Noise(u,v,32,31)+.35f*Noise(u,v,192,32)+.20f*Noise(u,v,1024,33);
            case 3:return .55f*Noise(u,v,12,41)+.30f*Noise(u,v,96,42)+.15f*Noise(u,v,768,43);
            case 4:return .75f*Noise(u,v,12,51)+.20f*Noise(u,v,96,52)+.05f*Noise(u,v,1024,53);
            case 5:return .80f*Noise(u,v,24,61)+.15f*Noise(u,v,128,62)+.05f*Noise(u,v,512,63);
            case 6:return .20f*Noise(u,v,24,71)+.65f*Noise(u,v,160,72)+.15f*Noise(u,v,1024,73);
            case 7:return .35f*Noise(u,v,32,81)+.45f*Noise(u,v,256,82)+.20f*Noise(u,v,1024,83);
            case 8:return .40f*Noise(u,v,24,91)+.40f*Noise(u,v,128,92)+.20f*Noise(u,v,768,93);
            case 9:return .15f*Noise(u,v,32,101)+.55f*Noise(u,v,512,102)+.30f*Noise(u,v,2048,103);
            default:throw new System.ArgumentOutOfRangeException(nameof(c));
        }
    }
    static void ExportHeightAndMesh(string folder,string name,int c,float amplitude)
    {
        var height=new Texture2D(Size,Size,TextureFormat.RFloat,false,true);
        try {
            var data=new float[Size*Size];
            System.Threading.Tasks.Parallel.For(0,Size,y=>{
                for(int x=0;x<Size;x++) { float h=Height((float)x/Size,(float)y/Size,c); data[y*Size+x]=h; }
            });
            height.SetPixelData(data,0);height.Apply();
            File.WriteAllBytes(Path.Combine(folder,name+"_4K_Height.exr"),height.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat | Texture2D.EXRFlags.CompressZIP));
        } finally {Object.DestroyImmediate(height);}
        foreach(int n in new[]{256,128,64,32}){
            using(var w=new StreamWriter(Path.Combine(folder,name+"_LOD_"+n+".obj"))){
                var culture=System.Globalization.CultureInfo.InvariantCulture;
                for(int y=0;y<=n;y++)for(int x=0;x<=n;x++){
                    float u=(float)x/n,v=(float)y/n;
                    float h=(Height(u,v,c)-.5f)*amplitude;
                    w.WriteLine(string.Format(culture,"v {0:R} {1:R} {2:R}",u*3.5f,h,v*3.5f));
                }
                for(int y=0;y<=n;y++)for(int x=0;x<=n;x++)
                    w.WriteLine(string.Format(culture,"vt {0:R} {1:R}",(float)x/n,(float)y/n));
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                    int a=y*(n+1)+x+1,b=a+1,d=a+n+1,e=d+1;
                    w.WriteLine($"f {a}/{a} {d}/{d} {b}/{b}");
                    w.WriteLine($"f {b}/{b} {d}/{d} {e}/{e}");
                }
            }
        }
    }
    static void ExportMasters()
    {
        const string folder="GroundMasters";
        Directory.CreateDirectory(folder);
        string[] names={"Earth","Sand","Grass","Rock","Snow","Mud","Gravel","Moss","ForestFloor","Asphalt"};
        Color[] tint={new Color(.34f,.235f,.155f),new Color(.70f,.61f,.43f),new Color(.28f,.39f,.19f),new Color(.43f,.42f,.40f),new Color(.86f,.91f,.96f),new Color(.20f,.13f,.08f),new Color(.48f,.45f,.40f),new Color(.19f,.32f,.08f),new Color(.24f,.15f,.08f),new Color(.09f,.095f,.10f)};
        float[] rough={.91f,.86f,.92f,.82f,.72f,.42f,.88f,.95f,.93f,.88f};
        float[] relief={.035f,.008f,.018f,.055f,.025f,.018f,.045f,.022f,.04f,.003f};
        var output=new Color32[Size*Size];
        var tex=new Texture2D(Size,Size,TextureFormat.RGBA32,false,true);
        try {
            for(int c=0;c<names.Length;c++){
                ExportHeightAndMesh(folder,names[c],c,relief[c]);
                for(int mode=0;mode<3;mode++){
                    for(int y=0;y<Size;y++) for(int x=0;x<Size;x++){
                        int i=y*Size+x;
                        float h=Height((float)x/Size,(float)y/Size,c);
                        if(mode==0){
                            Color col=(tint[c]*(.45f+1.15f*h)).gamma;
                            output[i]=new Color32(Byte(col.r),Byte(col.g),Byte(col.b),255);
                        } else if(mode==1){
                            float dx=(Height((float)((x+1)%Size)/Size,(float)y/Size,c)-Height((float)((x+Size-1)%Size)/Size,(float)y/Size,c))*relief[c]*Size/7f;
                            float dy=(Height((float)x/Size,(float)((y+1)%Size)/Size,c)-Height((float)x/Size,(float)((y+Size-1)%Size)/Size,c))*relief[c]*Size/7f;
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
    [MenuItem("Aetherfall/Legacy/Export old packed-height masters")]
    public static void BakePortableMasters() { ValidateProfiles(); ExportMasters(); Bake(); }
    public static void ValidateProfiles()
    {
        for(int c=0;c<10;c++) for(int i=0;i<128;i++) {
            float u=i/128f,v=((i*37)%128)/128f;
            float h=Height(u,v,c);
            if(float.IsNaN(h)||h<0||h>1||Mathf.Abs(h-Height(u+1,v,c))>0.001f||Mathf.Abs(h-Height(u,v-1,c))>0.001f)
                throw new System.InvalidOperationException("Invalid periodic ground profile "+c);
        }
    }
    [MenuItem("Aetherfall/Legacy/Bake old packed-height textures")]
    public static void Bake()
    {
        BakePacked("Assets/Resources/GroundDetail.png",0,1,2,3);
        BakePacked("Assets/Resources/GroundSecondary.png",4,5,6,7);
        BakePacked("Assets/Resources/GroundRoadForest.png",8,9,8,9);
    }
    static void BakePacked(string path,int a,int b,int c,int d)
    {
        var pixels=new Color32[Size*Size];
        System.Threading.Tasks.Parallel.For(0,Size,y=>{
            for(int x=0;x<Size;x++){
                float u=(float)x/Size,v=(float)y/Size;
                float soil=Height(u,v,a);
                float sand=Height(u,v,b);
                float grass=Height(u,v,c);
                float rock=Height(u,v,d);
                pixels[y*Size+x]=new Color32(Byte(soil),Byte(sand),Byte(grass),Byte(rock));
            }
        });
        var tex=new Texture2D(Size,Size,TextureFormat.RGBA32,false,true);
        try {
            tex.SetPixels32(pixels); tex.Apply();
            File.WriteAllBytes(path,tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture=false;
            importer.alphaSource=TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency=false;
            importer.npotScale=TextureImporterNPOTScale.None;
            importer.maxTextureSize=Size;
            importer.mipmapEnabled=true;
            importer.wrapMode=TextureWrapMode.Repeat;
            importer.anisoLevel=8;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            
        } finally { Object.DestroyImmediate(tex); }
    }
}
