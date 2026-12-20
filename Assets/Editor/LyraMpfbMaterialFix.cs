using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    /// <summary>
    /// Fixes MPFB prefab materials in Unity. The FBX export does not carry
    /// MPFB's node-based materials into Unity, so materials render white.
    /// This tool rebuilds PBR materials per material slot name: skin uses
    /// the baked 4K maps, other slots use Lyra identity colors. Updates the
    /// LyraMpfbPrefab in place.
    /// </summary>
    public static class LyraMpfbMaterialFix
    {
        [MenuItem("Aetherfall/Lyra/Fix MPFB materials")]
        public static void Fix()
        {
            const string prefabPath = "Assets/Resources/Characters/Lyra/LyraMpfbPrefab.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (!prefab)
            {
                Debug.LogError("[LyraMpfbMaterialFix] Prefab not found: " + prefabPath);
                EditorApplication.Exit(1);
                return;
            }

            // Load baked 4K skin maps if present.
            Texture2D Albedo(string p) => File.Exists(p) ? AssetDatabase.LoadAssetAtPath<Texture2D>(p) : null;
            string mapsDir = "Assets/Resources/Characters/Lyra/Maps/";
            Directory.CreateDirectory(mapsDir);
            // Copy baked maps into Unity resources so they can be loaded.
            string[] mapFiles = { "diffuse", "normal", "roughness", "ao" };
            foreach (var m in mapFiles)
            {
                string src = $"Artifacts/Lyra/maps/lyra_skin_{m}_4k.png";
                string dst = mapsDir + $"lyra_skin_{m}_4k.png";
                if (File.Exists(src) && !File.Exists(dst))
                    File.Copy(src, dst);
            }
            AssetDatabase.Refresh();

            Texture2D skinAlbedo = Albedo(mapsDir + "lyra_skin_diffuse_4k.png");
            Texture2D skinNormal = Albedo(mapsDir + "lyra_skin_normal_4k.png");
            Texture2D skinRough = Albedo(mapsDir + "lyra_skin_roughness_4k.png");
            if (skinNormal)
            {
                var importer = AssetImporter.GetAtPath(mapsDir + "lyra_skin_normal_4k.png") as TextureImporter;
                if (importer)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
            }

            // Project uses Gamma color space (m_ActiveColorSpace: 0), so
            // design sRGB colors are set directly without conversion.
            Material Std(string name, Color color, float rough = 0.6f, float metal = 0f)
            {
                var s = Shader.Find("Standard");
                if (!s) { Debug.LogError("Standard shader not found!"); return null; }
                string path = $"Assets/Resources/Characters/Lyra/Materials/{name}.mat";
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(s) { name = name };
                    AssetDatabase.CreateAsset(m, path);
                }
                m.shader = s;
                m.SetColor("_Color", color);
                m.SetFloat("_Glossiness", 1f - rough);
                m.SetFloat("_Metallic", metal);
                EditorUtility.SetDirty(m);
                return m;
            }

            Material Skin()
            {
                var m = Std("Lyra_Skin_MPFB", new Color(0.69f, 0.46f, 0.32f), 0.55f);
                if (skinAlbedo) m.SetTexture("_MainTex", skinAlbedo);
                if (skinNormal) m.SetTexture("_BumpMap", skinNormal);
                if (skinRough) m.SetTexture("_MetallicGlossMap", skinRough);
                return m;
            }

            // Map material slot names to replacement materials.
            System.Collections.Generic.Dictionary<string, Material> replacements =
                new System.Collections.Generic.Dictionary<string, Material>
                {
                    { "Lyra.body", Skin() },
                    { "Lyra.long01", Std("Lyra_Hair_MPFB", new Color(0.18f, 0.08f, 0.04f), 0.4f) },
                    { "Lyra.female_casualsuit01", Std("Lyra_Clothing_MPFB", new Color(0.15f, 0.48f, 0.57f), 0.8f) },
                    { "Lyra.low-poly", Std("Lyra_Eyes_MPFB", new Color(0.34f, 0.55f, 0.41f), 0.2f) },
                    { "Lyra.teeth_base", Std("Lyra_Teeth_MPFB", new Color(0.90f, 0.88f, 0.80f), 0.25f) },
                    { "Lyra.tongue01", Std("Lyra_Tongue_MPFB", new Color(0.65f, 0.25f, 0.28f), 0.4f) },
                    { "Lyra.eyebrow001", Std("Lyra_Brows_MPFB", new Color(0.18f, 0.08f, 0.04f), 0.5f) },
                    { "Lyra.eyelashes01", Std("Lyra_Lashes_MPFB", new Color(0.10f, 0.05f, 0.03f), 0.5f) },
                };

            int fixedCount = 0;
            foreach (var sm in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mats = sm.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    string key = mats[i] ? mats[i].name : "";
                    Material replacement = null;
                    // Exact match on the original MPFB material name.
                    if (replacements.TryGetValue(key, out replacement))
                    {
                        mats[i] = replacement;
                        fixedCount++;
                        Debug.Log($"[LyraMpfbMaterialFix] {sm.name}[{i}]: {key} -> {replacement.name}");
                    }
                    else
                    {
                        Debug.LogWarning($"[LyraMpfbMaterialFix] No mapping for material '{key}' on {sm.name}[{i}]");
                    }
                }
                sm.sharedMaterials = mats;
            }

            PrefabUtility.SavePrefabAsset(prefab);
            Debug.Log($"[LyraMpfbMaterialFix] Fixed {fixedCount} material slots in {prefabPath}");
            EditorApplication.Exit(0);
        }
    }
}
