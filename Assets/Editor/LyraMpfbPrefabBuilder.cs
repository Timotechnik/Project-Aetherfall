using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    /// <summary>
    /// Builds Assets/Resources/Characters/Lyra/LyraMpfbPrefab.prefab from the
    /// clean MPFB2-exported FBX (no helper geometry, 42 shape keys, 56 bones).
    /// Assigns the configured PBR material assets directly onto every
    /// SkinnedMeshRenderer and attaches Animator, LODGroup, and all Lyra
    /// runtime components.
    /// </summary>
    public static class LyraMpfbPrefabBuilder
    {
        public const string FbxPath = "Assets/Resources/Characters/Lyra/LyraMpfb.fbx";
        public const string PrefabPath = "Assets/Resources/Characters/Lyra/LyraMpfbPrefab.prefab";

        [MenuItem("Aetherfall/Lyra/Build MPFB prefab")]
        public static void Build()
        {
            bool ok = BuildInternal(null);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        public static bool BuildInternal(Dictionary<string, Material> materials)
        {
            if (!File.Exists(FbxPath))
            {
                Debug.LogError("[LyraMpfbPrefabBuilder] Missing FBX: " + FbxPath);
                return false;
            }
            if (materials == null)
                materials = LyraMpfbMaterialFix.Apply();

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (!model)
            {
                Debug.LogError("[LyraMpfbPrefabBuilder] FBX did not import: " + FbxPath);
                return false;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.name = "LyraMpfb";
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            // Assign configured PBR material assets directly on every SkinnedMeshRenderer.
            var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var sm in renderers)
            {
                if (LyraMpfbMaterialFix.RendererToMaterialName.TryGetValue(sm.name, out string matName)
                    && materials.TryGetValue(matName, out Material mat) && mat)
                {
                    sm.sharedMaterial = mat;
                    sm.updateWhenOffscreen = true;
                    Debug.Log($"[LyraMpfbPrefabBuilder] Assigned {mat.name} -> {sm.name}");
                }
                else
                {
                    Debug.LogWarning($"[LyraMpfbPrefabBuilder] No explicit material mapping for renderer '{sm.name}'");
                }
            }

            // Ensure Animator exists on root.
            if (!instance.GetComponentInChildren<Animator>())
                instance.AddComponent<Animator>();

            // Configure LODGroup with LOD0 containing all Lyra renderers.
            var lodGroup = instance.GetComponent<LODGroup>();
            if (!lodGroup) lodGroup = instance.AddComponent<LODGroup>();
            lodGroup.SetLODs(new[] { new LOD(0.01f, renderers) });
            lodGroup.RecalculateBounds();

            System.Type[] runtimeTypes =
            {
                typeof(Aetherfall.Campaign.LyraCharacterRuntime),
                typeof(Aetherfall.Campaign.LyraLodManager),
                typeof(Aetherfall.Campaign.LyraHairPhysics),
                typeof(Aetherfall.Campaign.LyraFootstepSystem),
                typeof(Aetherfall.Campaign.LyraLocomotionController),
                typeof(Aetherfall.Campaign.LyraLocomotionAnimator),
                typeof(Aetherfall.Campaign.LyraLipSyncAudio),
                typeof(Aetherfall.Campaign.LyraHandIK),
                typeof(Aetherfall.Campaign.LyraContactShadow),
                typeof(Aetherfall.Campaign.LyraEyeMaterial),
                typeof(Aetherfall.Campaign.LyraClothController),
                typeof(Aetherfall.Campaign.LyraWrinkleMuscleController),
            };
            foreach (var t in runtimeTypes)
                if (!instance.GetComponent(t))
                    instance.AddComponent(t);

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);
            AssetDatabase.SaveAssets();
            Debug.Log("[LyraMpfbPrefabBuilder] Wrote " + PrefabPath);
            return true;
        }
    }
}
