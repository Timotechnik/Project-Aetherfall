using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    /// <summary>
    /// Fixes MPFB prefab materials in Unity with CORRECT MPFB textures.
    /// The 4K baked skin texture is corrupted (black), so we use the original
    /// MPFB system asset textures instead.
    /// </summary>
    public static class LyraMpfbMaterialFix
    {
        [MenuItem("Aetherfall/Lyra/Fix MPFB materials")]
        public static void Fix()
        {
            string mapsDir = "Assets/Resources/Characters/Lyra/Maps/";
            string matsDir = "Assets/Resources/Characters/Lyra/Materials/";
            Directory.CreateDirectory(mapsDir);
            Directory.CreateDirectory(matsDir);

            string mpfbAssetsRoot = "/tmp/mpfb/system_assets";

            // Copy ALL MPFB textures
            var textureCopies = new System.Collections.Generic.List<(string src, string dst)>();
            textureCopies.Add(("skins/young_caucasian_female/young_lightskinned_female_diffuse.png", "lyra_skin_diffuse_mpfb.png"));
            textureCopies.Add(("hair/long01/long01_diffuse.png", "lyra_hair_diffuse_mpfb.png"));
            textureCopies.Add(("clothes/female_casualsuit01/female_casualsuit01_diffuse.png", "lyra_clothing_diffuse_mpfb.png"));
            textureCopies.Add(("clothes/female_casualsuit01/female_casualsuit01_normal.png", "lyra_clothing_normal_mpfb.png"));
            textureCopies.Add(("eyes/materials/brown_eye.png", "lyra_eyes_diffuse_mpfb.png"));
            textureCopies.Add(("teeth/teeth_base/teeth.png", "lyra_teeth_diffuse_mpfb.png"));
            textureCopies.Add(("tongue/tongue01/tongue01_diffuse.png", "lyra_tongue_diffuse_mpfb.png"));
            textureCopies.Add(("eyebrows/eyebrow001/eyebrow001.png", "lyra_brows_diffuse_mpfb.png"));
            textureCopies.Add(("eyelashes/eyelashes01/eyelashes01.png", "lyra_lashes_diffuse_mpfb.png"));

            foreach (var (src, dst) in textureCopies)
            {
                string srcPath = Path.Combine(mpfbAssetsRoot, src);
                string dstPath = mapsDir + dst;
                if (File.Exists(srcPath) && (!File.Exists(dstPath) || IsNewer(srcPath, dstPath)))
                {
                    File.Copy(srcPath, dstPath, true);
                    Debug.Log($"Copied: {dst}");
                }
            }
            AssetDatabase.Refresh();

            Texture2D LoadTex(string filename, bool isNormal = false)
            {
                string path = mapsDir + filename;
                if (!File.Exists(path)) return null;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex && isNormal)
                {
                    var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (importer && importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        importer.SaveAndReimport();
                    }
                }
                return tex;
            }

            // Load MPFB textures
            var skinTex = LoadTex("lyra_skin_diffuse_mpfb.png");
            var hairTex = LoadTex("lyra_hair_diffuse_mpfb.png");
            var clothingTex = LoadTex("lyra_clothing_diffuse_mpfb.png");
            var clothingNormal = LoadTex("lyra_clothing_normal_mpfb.png", true);
            var eyesTex = LoadTex("lyra_eyes_diffuse_mpfb.png");
            var teethTex = LoadTex("lyra_teeth_diffuse_mpfb.png");
            var tongueTex = LoadTex("lyra_tongue_diffuse_mpfb.png");
            var browsTex = LoadTex("lyra_brows_diffuse_mpfb.png");
            var lashesTex = LoadTex("lyra_lashes_diffuse_mpfb.png");

            var shader = Shader.Find("Standard");

            Material CreateMat(string name, Texture2D tex, Color fallback, float gloss, Texture2D normal = null)
            {
                string path = matsDir + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(m, path);
                }
                m.shader = shader;
                if (tex) m.SetTexture("_MainTex", tex);
                else m.SetColor("_Color", fallback);
                if (normal) m.SetTexture("_BumpMap", normal);
                else m.SetTexture("_BumpMap", null);
                m.SetTexture("_MetallicGlossMap", null);  // Clear corrupted roughness map
                m.SetFloat("_Glossiness", gloss);
                m.SetFloat("_Metallic", 0f);
                EditorUtility.SetDirty(m);
                return m;
            }

            CreateMat("Lyra_Skin_MPFB", skinTex, new Color(0.8f, 0.6f, 0.5f), 0.3f);
            CreateMat("Lyra_Hair_MPFB", hairTex, new Color(0.3f, 0.2f, 0.1f), 0.4f);
            CreateMat("Lyra_Clothing_MPFB", clothingTex, new Color(0.2f, 0.4f, 0.6f), 0.7f, clothingNormal);
            CreateMat("Lyra_Eyes_MPFB", eyesTex, new Color(0.3f, 0.5f, 0.3f), 0.2f);
            CreateMat("Lyra_Teeth_MPFB", teethTex, new Color(0.9f, 0.9f, 0.8f), 0.25f);
            CreateMat("Lyra_Tongue_MPFB", tongueTex, new Color(0.7f, 0.3f, 0.3f), 0.4f);
            CreateMat("Lyra_Brows_MPFB", browsTex, new Color(0.2f, 0.1f, 0.05f), 0.5f);
            CreateMat("Lyra_Lashes_MPFB", lashesTex, new Color(0.1f, 0.05f, 0.03f), 0.5f);

            Debug.Log("[LyraMpfbMaterialFix] All materials fixed with MPFB textures");
            EditorApplication.Exit(0);
        }

        static bool IsNewer(string src, string dst)
        {
            return File.GetLastWriteTimeUtc(src) > File.GetLastWriteTimeUtc(dst);
        }
    }
}
