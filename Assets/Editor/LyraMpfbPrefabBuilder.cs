using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    /// <summary>
    /// Builds Assets/Resources/Characters/Lyra/LyraMpfbPrefab.prefab from the
    /// MPFB2-exported FBX (with contract bone names). Attaches the Animator,
    /// LODGroup and all Lyra runtime components so the existing solvers work
    /// unchanged. The blockout LyraPrefab remains as fallback.
    /// </summary>
    public static class LyraMpfbPrefabBuilder
    {
        [MenuItem("Aetherfall/Lyra/Build MPFB prefab")]
        public static void Build()
        {
            const string fbxPath = "Assets/Resources/Characters/Lyra/LyraMpfb.fbx";
            const string prefabPath = "Assets/Resources/Characters/Lyra/LyraMpfbPrefab.prefab";
            if (!File.Exists(fbxPath))
            {
                Debug.LogError("[LyraMpfbPrefabBuilder] Missing FBX: " + fbxPath);
                EditorApplication.Exit(1);
                return;
            }
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (!model)
            {
                Debug.LogError("[LyraMpfbPrefabBuilder] FBX did not import: " + fbxPath);
                EditorApplication.Exit(1);
                return;
            }
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.name = "LyraMpfb";
            if (!instance.GetComponentInChildren<Animator>())
                instance.AddComponent<Animator>();
            if (!instance.GetComponent<LODGroup>())
                instance.AddComponent<LODGroup>();

            System.Type[] runtimeTypes = {
                typeof(Aetherfall.Campaign.LyraCharacterRuntime),
                typeof(Aetherfall.Campaign.LyraLodManager),
                typeof(Aetherfall.Campaign.LyraHairPhysics),
                typeof(Aetherfall.Campaign.LyraFootstepSystem),
                typeof(Aetherfall.Campaign.LyraLocomotionController),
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

            Directory.CreateDirectory(Path.GetDirectoryName(prefabPath));
            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            Object.DestroyImmediate(instance);
            AssetDatabase.SaveAssets();
            Debug.Log("[LyraMpfbPrefabBuilder] Wrote " + prefabPath);
            EditorApplication.Exit(0);
        }
    }
}
