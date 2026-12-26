using System;
using System.IO;
using System.Security.Cryptography;
using Aetherfall.World;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// The PNG derivatives in GitHub are real baked assets, not editor-time noise placeholders.
public sealed class GroundProductionImporter : IPreprocessBuildWithReport
{
    [Serializable] private sealed class Entry { public string name, sha256; public long bytes; }
    [Serializable] private sealed class Manifest
    {
        public int schema, masterSize, runtimeSize;
        public float tileMeters;
        public string sourceSha256;
        public string[] materialNames;
        public Entry[] files, masters;
    }
    private const string InputFolder="GroundMaterials/Runtime";
    private const string OutputFolder="Assets/Resources/GeneratedGround";

    public int callbackOrder => -80;
    public void OnPreprocessBuild(BuildReport report) => Prepare();

    private static string Hash(byte[] bytes)
    {
        using(var hash=SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
    }

    [InitializeOnLoadMethod]
    private static void RegisterPlayGate()
    {
        EditorApplication.playModeStateChanged-=OnPlayChange;
        EditorApplication.playModeStateChanged+=OnPlayChange;
    }
    private static void OnPlayChange(PlayModeStateChange change)
    {
        if(change!=PlayModeStateChange.ExitingEditMode)return;
        try { Prepare(); }
        catch(Exception e) { EditorApplication.isPlaying=false; Debug.LogException(e); }
    }

    [MenuItem("Aetherfall/Prepare production ground")]
    public static void Prepare()
    {
        string json=File.ReadAllText(Path.Combine(InputFolder,"manifest.json"));
        var m=JsonUtility.FromJson<Manifest>(json);
        if(m==null||m.schema!=1||m.masterSize!=4096||m.runtimeSize!=GroundMaterialLibrary.TextureSize||
           Mathf.Abs(m.tileMeters-3.5f)>.001f||m.files==null||m.files.Length!=18||
           m.masters==null||m.masters.Length!=27||m.materialNames==null||m.materialNames.Length!=9||
           m.sourceSha256!=Hash(File.ReadAllBytes("Tools/bake_ground_materials.py")))
            throw new InvalidDataException("Invalid 4K ground master provenance/manifest.");
        var files=new System.Collections.Generic.Dictionary<string,byte[]>(StringComparer.Ordinal);
        for(int i=0;i<GroundMaterialLibrary.LayerCount;i++)
        {
            if(m.materialNames[i]!=GroundMaterialLibrary.Names[i])throw new InvalidDataException("Ground layer order mismatch.");
            foreach(string suffix in new[]{"ColorRough","NormalHeightAO"})
            {
                string name=m.materialNames[i]+"_"+suffix+".png";
                Entry entry=Array.Find(m.files,x=>x!=null&&x.name==name);
                if(entry==null)throw new InvalidDataException("Ground material map missing: "+name);
                byte[] data=File.ReadAllBytes(Path.Combine(InputFolder,name));
                if(data.LongLength!=entry.bytes||Hash(data)!=entry.sha256)
                    throw new InvalidDataException("Ground material checksum mismatch: "+name);
                files.Add(name,data);
            }
        }
        // Never allow stale generated assets from an earlier branch.
        string stamp=Hash(System.Text.Encoding.UTF8.GetBytes(json));
        Directory.CreateDirectory(OutputFolder);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach(string suffix in new[]{"ColorRough","NormalHeightAO"})
        {
            string path=OutputFolder+"/"+suffix+".asset";
            var old=AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
            if(old&&old.name==suffix+"_"+stamp&&old.depth==9&&old.width==1024&&old.height==1024&&old.mipmapCount>1)
                continue;
            bool linear=suffix=="NormalHeightAO";
            var array=new Texture2DArray(1024,1024,9,TextureFormat.RGBA32,true,linear) {
                name=suffix+"_"+stamp,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4
            };
            bool saved=false;
            try
            {
                for(int i=0;i<9;i++)
                {
                    var tex=new Texture2D(2,2,TextureFormat.RGBA32,false,linear);
                    try {
                        if(!ImageConversion.LoadImage(tex,files[m.materialNames[i]+"_"+suffix+".png"])||
                           tex.width!=1024||tex.height!=1024)
                            throw new InvalidDataException("Ground material PNG decode failed for "+m.materialNames[i]);
                        array.SetPixels32(tex.GetPixels32(),i,0);
                    } finally { UnityEngine.Object.DestroyImmediate(tex); }
                }
                array.Apply(true,true);
                if(old)AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(array,path);
                saved=true;
            }
            finally { if(!saved)UnityEngine.Object.DestroyImmediate(array); }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("GROUND_PBR_IMPORTED: 9 materials, 18 verified baked maps, mipmapped 1024 arrays; 27 4K master hashes.");
    }
}
