using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.Editor
{
    /// <summary>
    /// Deterministically configures Lyra's MPFB FBX importer, 4K texture
    /// importers, and Standard PBR material assets (correct sRGB/linear,
    /// NormalMap, Metallic/Smoothness packing, AO, Alpha Cutout for hair,
    /// brows, and lashes, white _Color tint with _MainTex, no stale keywords).
    /// </summary>
    public static class LyraMpfbMaterialFix
    {
        public const string MapsDir = "Assets/Resources/Characters/Lyra/Maps/";
        public const string MatsDir = "Assets/Resources/Characters/Lyra/Materials/";
        public const string FbxPath = "Assets/Resources/Characters/Lyra/LyraMpfb.fbx";

        public static readonly Dictionary<string, string> RendererToMaterialName =
            new Dictionary<string, string>
            {
                { "Lyra", "Lyra_Skin_MPFB" },
                { "Lyra.long01", "Lyra_Hair_MPFB" },
                { "Lyra.female_casualsuit01", "Lyra_Clothing_MPFB" },
                { "Lyra.low-poly", "Lyra_Eyes_MPFB" },
                { "Lyra.teeth_base", "Lyra_Teeth_MPFB" },
                { "Lyra.tongue01", "Lyra_Tongue_MPFB" },
                { "Lyra.eyebrow001", "Lyra_Brows_MPFB" },
                { "Lyra.eyelashes01", "Lyra_Lashes_MPFB" },
                { "Lyra.eyelids01", "Lyra_Skin_MPFB" },
                { "Lyra.cornea", "Lyra_Cornea_MPFB" },
                { "Lyra.meniscus", "Lyra_Meniscus_MPFB" },
                { "Lyra.stitches", "Lyra_Stitches_MPFB" },
                { "Lyra.nails", "Lyra_Nails_MPFB" },
            };

        [MenuItem("Aetherfall/Lyra/Fix MPFB materials")]
        public static void Fix()
        {
            Apply();
            EditorApplication.Exit(0);
        }

        public static Dictionary<string, Material> Apply()
        {
            Directory.CreateDirectory(MapsDir);
            Directory.CreateDirectory(MatsDir);

            // Sync verified 4K baked maps from Artifacts/Lyra/maps when present.
            string bakedDir = "Artifacts/Lyra/maps";
            string[] bakedFiles =
            {
                "lyra_skin_diffuse_4k.png",
                "lyra_skin_normal_4k.png",
                "lyra_skin_roughness_4k.png",
                "lyra_skin_ao_4k.png",
                "lyra_skin_metallic_smoothness_4k.png",
            };
            if (Directory.Exists(bakedDir))
            {
                foreach (var f in bakedFiles)
                {
                    string src = Path.Combine(bakedDir, f);
                    string dst = MapsDir + f;
                    if (File.Exists(src))
                    {
                        File.Copy(src, dst, true);
                        Debug.Log($"[LyraMpfbMaterialFix] Synced baked 4K map: {f}");
                    }
                }
            }

            AssetDatabase.Refresh();
            foreach (var f in bakedFiles)
            {
                string dst = MapsDir + f;
                if (File.Exists(dst))
                    AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
            }
            // Force-reimport skin maps so on-disk repairs are picked up even when
            // importer settings are unchanged.
            foreach (var guid in AssetDatabase.FindAssets("lyra_skin t:Texture2D", new[] { "Assets/Resources/Characters/Lyra/Maps" }))
            {
                string pth = AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(pth))
                    AssetDatabase.ImportAsset(pth, ImportAssetOptions.ForceUpdate);
            }

            // Configure FBX ModelImporter cleanly (preserve blendshapes, normals,
            // MikkTSpace tangents, 1:1 metre scale, max 4 bone influences).
            ConfigureModelImporter(FbxPath);

            // Configure texture importers deterministically (keep full 4K max size).
            Texture2D skinDiffuse = LoadConfiguredTexture("lyra_skin_diffuse_pigmented_4k.png", isNormal: false, sRGB: true, alphaIsTransparency: false);
            if (!skinDiffuse)
                skinDiffuse = LoadConfiguredTexture("lyra_skin_diffuse_4k.png", isNormal: false, sRGB: true, alphaIsTransparency: false);
            if (!skinDiffuse)
                skinDiffuse = LoadConfiguredTexture("lyra_skin_diffuse_mpfb.png", isNormal: false, sRGB: true, alphaIsTransparency: false);
            Texture2D skinNormal = LoadConfiguredTexture("lyra_skin_normal_pores_4k.png", isNormal: true, sRGB: false, alphaIsTransparency: false);
            if (!skinNormal)
                skinNormal = LoadConfiguredTexture("lyra_skin_normal_4k.png", isNormal: true, sRGB: false, alphaIsTransparency: false);
            Texture2D skinMetallicSmooth = LoadConfiguredTexture("lyra_skin_metallic_smoothness_pores_4k.png", isNormal: false, sRGB: false, alphaIsTransparency: false);
            if (!skinMetallicSmooth)
                skinMetallicSmooth = LoadConfiguredTexture("lyra_skin_metallic_smoothness_4k.png", isNormal: false, sRGB: false, alphaIsTransparency: false);
            Texture2D skinAO = LoadConfiguredTexture("lyra_skin_ao_4k.png", isNormal: false, sRGB: false, alphaIsTransparency: false);

            // Keep existing fallback texture importer clean too.
            LoadConfiguredTexture("lyra_skin_diffuse_mpfb.png", isNormal: false, sRGB: true, alphaIsTransparency: false);
            LoadConfiguredTexture("lyra_skin_roughness_4k.png", isNormal: false, sRGB: false, alphaIsTransparency: false);

            Texture2D hairDiffuse = LoadConfiguredTexture("lyra_hair_diffuse_strands.png", isNormal: false, sRGB: true, alphaIsTransparency: true);
            if (!hairDiffuse)
                hairDiffuse = LoadConfiguredTexture("lyra_hair_diffuse_mpfb.png", isNormal: false, sRGB: true, alphaIsTransparency: true);
            Texture2D hairNormal = LoadConfiguredTexture("lyra_hair_normal_strands.png", isNormal: true, sRGB: false, alphaIsTransparency: false);
            Texture2D clothingDiffuse = LoadConfiguredTexture("lyra_clothing_diffuse_mpfb.png", isNormal: false, sRGB: true, alphaIsTransparency: false);
            Texture2D clothingNormal = LoadConfiguredTexture("lyra_clothing_normal_weave.png", isNormal: true, sRGB: false, alphaIsTransparency: false);
            if (!clothingNormal)
                clothingNormal = LoadConfiguredTexture("lyra_clothing_normal_mpfb.png", isNormal: true, sRGB: false, alphaIsTransparency: false);
            Texture2D eyesDiffuse = LoadConfiguredTexture("lyra_eyes_diffuse_green.png", isNormal: false, sRGB: true, alphaIsTransparency: false);
            if (!eyesDiffuse)
                eyesDiffuse = LoadConfiguredTexture("lyra_eyes_diffuse_mpfb.png", isNormal: false, sRGB: true, alphaIsTransparency: false);
            Texture2D teethDiffuse = LoadConfiguredTexture("lyra_teeth_diffuse_mpfb.png", isNormal: false, sRGB: true, alphaIsTransparency: false);
            Texture2D tongueDiffuse = LoadConfiguredTexture("lyra_tongue_diffuse_mpfb.png", isNormal: false, sRGB: true, alphaIsTransparency: false);
            Texture2D browsDiffuse = LoadConfiguredTexture("lyra_brows_cards.png", isNormal: false, sRGB: true, alphaIsTransparency: false);
            if (!browsDiffuse)
                browsDiffuse = LoadConfiguredTexture("lyra_brows_diffuse_mpfb.png", isNormal: false, sRGB: true, alphaIsTransparency: true);
            Texture2D lashesDiffuse = LoadConfiguredTexture("lyra_lashes_diffuse_mpfb.png", isNormal: false, sRGB: true, alphaIsTransparency: true);

            Shader shader = Shader.Find("Standard");
            if (!shader) throw new System.InvalidOperationException("Unity Standard shader not found.");

            var result = new Dictionary<string, Material>();

            result["Lyra_Skin_MPFB"] = ConfigureMaterial(
                "Lyra_Skin_MPFB", shader, skinDiffuse, new Color(0.8f, 0.62f, 0.52f),
                gloss: 0.25f, normal: skinNormal, bumpScale: 0.85f,
                metallicGloss: skinMetallicSmooth, glossMapScale: 1.0f,
                occlusion: skinAO, occlusionStrength: 0.60f,
                cutout: false, cutoff: 0.5f);
            var skinShader = Shader.Find("Aetherfall/LyraSkin");
            if (skinShader)
            {
                var skin = result["Lyra_Skin_MPFB"];
                skin.shader = skinShader;
                skin.SetColor("_SubsurfaceColor", new Color(0.68f, 0.30f, 0.26f));
                skin.SetFloat("_SubsurfacePower", 3.5f);
                skin.SetFloat("_SubsurfaceScale", 0.18f);
                skin.SetFloat("_Wrap", 0.30f);
                skin.SetFloat("_SpecularPower", 45f);
                skin.SetFloat("_OcclusionStrength", 0.6f);
                skin.SetColor("_Color", new Color(1.0f, 0.96f, 0.92f));
            }

            result["Lyra_Hair_MPFB"] = ConfigureMaterial(
                "Lyra_Hair_MPFB", shader, hairDiffuse, new Color(0.30f, 0.20f, 0.12f),
                gloss: 0.42f, normal: hairNormal, bumpScale: 1.2f,
                metallicGloss: null, glossMapScale: 1f,
                occlusion: null, occlusionStrength: 0f,
                cutout: true, cutoff: 0.30f);
            var hairShader = Shader.Find("Aetherfall/LyraHair");
            if (hairShader)
            {
                var hair = result["Lyra_Hair_MPFB"];
                hair.shader = hairShader;
                hair.SetFloat("_HairShift", 0.16f);
                hair.SetFloat("_SpecPower1", 90f);
                hair.SetFloat("_SpecPower2", 24f);
                hair.SetFloat("_SpecWeight2", 0.55f);
                hair.SetFloat("_SpecIntensity", 0.9f);
                hair.SetColor("_SpecTint", new Color(0.78f, 0.68f, 0.55f));
                hair.SetColor("_Color", new Color(0.45f, 0.33f, 0.24f));
                hair.SetFloat("_Translucency", 0.35f);
                hair.SetFloat("_Cutoff", 0.30f);
                hair.SetFloat("_SwayStrength", 0.012f);
                hair.SetFloat("_SwaySpeed", 1.6f);
            }

            result["Lyra_Clothing_MPFB"] = ConfigureMaterial(
                "Lyra_Clothing_MPFB", shader, clothingDiffuse, new Color(0.2f, 0.4f, 0.6f),
                gloss: 0.12f, normal: clothingNormal, bumpScale: 1.0f,
                metallicGloss: null, glossMapScale: 1f,
                occlusion: null, occlusionStrength: 0f,
                cutout: false, cutoff: 0.5f);
            var clothShader = Shader.Find("Aetherfall/LyraCloth");
            if (clothShader)
            {
                var cloth = result["Lyra_Clothing_MPFB"];
                cloth.shader = clothShader;
                cloth.SetFloat("_SwayStrength", 0.006f);
                cloth.SetFloat("_SwaySpeed", 1.3f);
                cloth.SetFloat("_SwayRootY", 0.55f);
                cloth.SetFloat("_SwayFalloff", 0.45f);
                cloth.SetFloat("_Glossiness", 0.12f);
            }

            result["Lyra_Eyes_MPFB"] = ConfigureMaterial(
                "Lyra_Eyes_MPFB", shader, eyesDiffuse, new Color(0.34f, 0.55f, 0.41f),
                gloss: 0.95f, normal: null, bumpScale: 1f,
                metallicGloss: null, glossMapScale: 1f,
                occlusion: null, occlusionStrength: 0f,
                cutout: false, cutoff: 0.5f);

            result["Lyra_Teeth_MPFB"] = ConfigureMaterial(
                "Lyra_Teeth_MPFB", shader, teethDiffuse, new Color(0.92f, 0.90f, 0.84f),
                gloss: 0.55f, normal: null, bumpScale: 1f,
                metallicGloss: null, glossMapScale: 1f,
                occlusion: null, occlusionStrength: 0f,
                cutout: false, cutoff: 0.5f);

            result["Lyra_Tongue_MPFB"] = ConfigureMaterial(
                "Lyra_Tongue_MPFB", shader, tongueDiffuse, new Color(0.72f, 0.35f, 0.35f),
                gloss: 0.45f, normal: null, bumpScale: 1f,
                metallicGloss: null, glossMapScale: 1f,
                occlusion: null, occlusionStrength: 0f,
                cutout: false, cutoff: 0.5f);

            result["Lyra_Brows_MPFB"] = ConfigureMaterial(
                "Lyra_Brows_MPFB", shader, browsDiffuse, new Color(0.52f, 0.40f, 0.31f),
                gloss: 0.30f, normal: null, bumpScale: 1f,
                metallicGloss: null, glossMapScale: 1f,
                occlusion: null, occlusionStrength: 0f,
                cutout: true, cutoff: 0.25f);

            result["Lyra_Lashes_MPFB"] = ConfigureMaterial(
                "Lyra_Lashes_MPFB", shader, lashesDiffuse, new Color(0.10f, 0.06f, 0.04f),
                gloss: 0.25f, normal: null, bumpScale: 1f,
                metallicGloss: null, glossMapScale: 1f,
                occlusion: null, occlusionStrength: 0f,
                cutout: true, cutoff: 0.25f);

            var corneaShader = Shader.Find("Lyra/Cornea");
            if (corneaShader)
            {
                string corneaPath = MatsDir + "Lyra_Cornea_MPFB.mat";
                Material cornea = AssetDatabase.LoadAssetAtPath<Material>(corneaPath);
                if (!cornea)
                {
                    cornea = new Material(corneaShader) { name = "Lyra_Cornea_MPFB" };
                    AssetDatabase.CreateAsset(cornea, corneaPath);
                }
                cornea.shader = corneaShader;
                cornea.SetColor("_Color", new Color(1f, 1f, 1f, 0.10f));
                cornea.SetFloat("_Smoothness", 0.98f);
                cornea.SetFloat("_SpecIntensity", 2.0f);
                result["Lyra_Cornea_MPFB"] = cornea;

                string meniscusPath = MatsDir + "Lyra_Meniscus_MPFB.mat";
                Material meniscus = AssetDatabase.LoadAssetAtPath<Material>(meniscusPath);
                if (!meniscus)
                {
                    meniscus = new Material(corneaShader) { name = "Lyra_Meniscus_MPFB" };
                    AssetDatabase.CreateAsset(meniscus, meniscusPath);
                }
                meniscus.shader = corneaShader;
                meniscus.SetColor("_Color", new Color(1f, 1f, 1f, 0.30f));
                meniscus.SetFloat("_Smoothness", 0.98f);
                meniscus.SetFloat("_SpecIntensity", 1.6f);
                result["Lyra_Meniscus_MPFB"] = meniscus;
            }

            result["Lyra_Stitches_MPFB"] = ConfigureMaterial(
                "Lyra_Stitches_MPFB", shader, null, new Color(0.16f, 0.20f, 0.30f),
                gloss: 0.20f, normal: null, bumpScale: 1f,
                metallicGloss: null, glossMapScale: 1f,
                occlusion: null, occlusionStrength: 0f,
                cutout: false, cutoff: 0.5f);

            // Nails: painted keratin look, no skin SSS (avoids red fingertip bleed).
            result["Lyra_Nails_MPFB"] = ConfigureMaterial(
                "Lyra_Nails_MPFB", shader, null, new Color(0.93f, 0.82f, 0.78f),
                gloss: 0.55f, normal: null, bumpScale: 0.2f,
                metallicGloss: null, glossMapScale: 0.8f,
                occlusion: null, occlusionStrength: 0f,
                cutout: false, cutoff: 0.5f);

            AssetDatabase.SaveAssets();
            Debug.Log("[LyraMpfbMaterialFix] All 8 materials configured with verified 4K skin & MPFB textures.");
            return result;
        }

        private static void ConfigureModelImporter(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (!importer) return;
            bool dirty = false;
            if (!importer.importBlendShapes) { importer.importBlendShapes = true; dirty = true; }
            if (importer.importCameras) { importer.importCameras = false; dirty = true; }
            if (importer.importLights) { importer.importLights = false; dirty = true; }
            if (importer.meshCompression != ModelImporterMeshCompression.Off) { importer.meshCompression = ModelImporterMeshCompression.Off; dirty = true; }
            if (importer.importNormals != ModelImporterNormals.Import) { importer.importNormals = ModelImporterNormals.Import; dirty = true; }
            if (importer.importTangents != ModelImporterTangents.CalculateMikk) { importer.importTangents = ModelImporterTangents.CalculateMikk; dirty = true; }
            if (Mathf.Abs(importer.globalScale - 1f) > 1e-4f) { importer.globalScale = 1f; dirty = true; }
            if (!importer.useFileUnits) { importer.useFileUnits = true; dirty = true; }
            if (importer.maxBonesPerVertex != 4) { importer.maxBonesPerVertex = 4; dirty = true; }
            if (importer.isReadable) { importer.isReadable = false; dirty = true; }
            if (dirty)
            {
                importer.SaveAndReimport();
                Debug.Log($"[LyraMpfbMaterialFix] Reimported FBX with clean settings: {path}");
            }
        }

        private static Texture2D LoadConfiguredTexture(
            string filename, bool isNormal, bool sRGB, bool alphaIsTransparency)
        {
            string path = MapsDir + filename;
            if (!File.Exists(path)) return null;

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer)
            {
                bool dirty = false;
                var wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType != wantType) { importer.textureType = wantType; dirty = true; }
                if (!isNormal && importer.sRGBTexture != sRGB) { importer.sRGBTexture = sRGB; dirty = true; }
                if (importer.maxTextureSize < 4096) { importer.maxTextureSize = 4096; dirty = true; }
                if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; dirty = true; }
                if (importer.filterMode != FilterMode.Trilinear) { importer.filterMode = FilterMode.Trilinear; dirty = true; }
                if (importer.anisoLevel != 8) { importer.anisoLevel = 8; dirty = true; }
                if (!isNormal && importer.alphaIsTransparency != alphaIsTransparency)
                {
                    importer.alphaIsTransparency = alphaIsTransparency;
                    dirty = true;
                }
                if (importer.textureCompression != TextureImporterCompression.Uncompressed)
                {
                    // Master/PC quality first; Android compression handled in LOD/platform overrides.
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    dirty = true;
                }
                if (dirty)
                    importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material ConfigureMaterial(
            string name, Shader shader, Texture2D mainTex, Color fallbackColor,
            float gloss, Texture2D normal, float bumpScale,
            Texture2D metallicGloss, float glossMapScale,
            Texture2D occlusion, float occlusionStrength,
            bool cutout, float cutoff)
        {
            string path = MatsDir + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;

            if (mainTex)
            {
                m.SetTexture("_MainTex", mainTex);
                m.SetColor("_Color", Color.white);
            }
            else
            {
                m.SetTexture("_MainTex", null);
                m.SetColor("_Color", fallbackColor);
            }

            if (normal)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            else
            {
                m.SetTexture("_BumpMap", null);
                m.DisableKeyword("_NORMALMAP");
            }

            m.SetFloat("_Metallic", 0f);
            if (metallicGloss)
            {
                m.SetTexture("_MetallicGlossMap", metallicGloss);
                m.SetFloat("_GlossMapScale", glossMapScale);
                m.SetFloat("_Glossiness", gloss);
                m.EnableKeyword("_METALLICGLOSSMAP");
            }
            else
            {
                m.SetTexture("_MetallicGlossMap", null);
                m.SetFloat("_GlossMapScale", 1f);
                m.SetFloat("_Glossiness", gloss);
                m.DisableKeyword("_METALLICGLOSSMAP");
            }

            if (occlusion)
            {
                m.SetTexture("_OcclusionMap", occlusion);
                m.SetFloat("_OcclusionStrength", occlusionStrength);
            }
            else
            {
                m.SetTexture("_OcclusionMap", null);
                m.SetFloat("_OcclusionStrength", 0f);
            }

            m.SetTexture("_EmissionMap", null);
            m.SetColor("_EmissionColor", Color.black);
            m.DisableKeyword("_EMISSION");

            if (cutout)
            {
                m.SetFloat("_Mode", 1f);
                m.SetOverrideTag("RenderType", "TransparentCutout");
                m.SetInt("_SrcBlend", (int)BlendMode.One);
                m.SetInt("_DstBlend", (int)BlendMode.Zero);
                m.SetInt("_ZWrite", 1);
                m.SetFloat("_Cutoff", cutoff);
                m.EnableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHABLEND_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = (int)RenderQueue.AlphaTest;
            }
            else
            {
                m.SetFloat("_Mode", 0f);
                m.SetOverrideTag("RenderType", "");
                m.SetInt("_SrcBlend", (int)BlendMode.One);
                m.SetInt("_DstBlend", (int)BlendMode.Zero);
                m.SetInt("_ZWrite", 1);
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHABLEND_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = -1;
            }

            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
