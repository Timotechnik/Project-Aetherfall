using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    /// <summary>
    /// Builds Assets/Resources/Characters/Lyra/LyraPrefab from the imported
    /// Lyra FBX (Tools/build_lyra_blender.py output).  Editor-only; the
    /// runtime never generates geometry.  Fail-closed: reports errors.
    /// </summary>
    public static class LyraPrefabBuilder
    {
        [MenuItem("Aetherfall/Lyra/Build Lyra prefab from FBX")]
        public static void Build()
        {
            const string fbxPath = "Assets/Resources/Characters/Lyra/Lyra.fbx";
            const string prefabPath = "Assets/Resources/Characters/Lyra/LyraPrefab.prefab";
            if (!File.Exists(fbxPath))
            {
                Debug.LogError("[LyraPrefabBuilder] Missing FBX: " + fbxPath + " — run Tools/build_lyra_blender.py first.");
                EditorApplication.Exit(1);
                return;
            }
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (!model)
            {
                Debug.LogError("[LyraPrefabBuilder] FBX did not import as GameObject: " + fbxPath);
                EditorApplication.Exit(1);
                return;
            }
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            instance.name = "Lyra";
            // Ensure an Animator exists for the imported rig.
            if (!instance.GetComponentInChildren<Animator>())
                instance.AddComponent<Animator>();
            // Attach runtime components (LOD group + manager + character runtime).
            if (!instance.GetComponent<LODGroup>())
                instance.AddComponent<LODGroup>();
            if (!instance.GetComponent<Aetherfall.Campaign.LyraLodManager>())
                instance.AddComponent<Aetherfall.Campaign.LyraLodManager>();
            if (!instance.GetComponent<Aetherfall.Campaign.LyraCharacterRuntime>())
                instance.AddComponent<Aetherfall.Campaign.LyraCharacterRuntime>();
            if (!instance.GetComponent<Aetherfall.Campaign.LyraHairPhysics>())
                instance.AddComponent<Aetherfall.Campaign.LyraHairPhysics>();
            if (!instance.GetComponent<Aetherfall.Campaign.LyraFootstepSystem>())
                instance.AddComponent<Aetherfall.Campaign.LyraFootstepSystem>();
            if (!instance.GetComponent<Aetherfall.Campaign.LyraLocomotionController>())
                instance.AddComponent<Aetherfall.Campaign.LyraLocomotionController>();
            if (!instance.GetComponent<Aetherfall.Campaign.LyraLipSyncAudio>())
                instance.AddComponent<Aetherfall.Campaign.LyraLipSyncAudio>();
            if (!instance.GetComponent<Aetherfall.Campaign.LyraHandIK>())
                instance.AddComponent<Aetherfall.Campaign.LyraHandIK>();
            if (!instance.GetComponent<Aetherfall.Campaign.LyraContactShadow>())
                instance.AddComponent<Aetherfall.Campaign.LyraContactShadow>();
            if (!instance.GetComponent<Aetherfall.Campaign.LyraEyeMaterial>())
                instance.AddComponent<Aetherfall.Campaign.LyraEyeMaterial>();
            if (!instance.GetComponent<Aetherfall.Campaign.LyraClothController>())
                instance.AddComponent<Aetherfall.Campaign.LyraClothController>();
            if (!instance.GetComponent<Aetherfall.Campaign.LyraWrinkleMuscleController>())
                instance.AddComponent<Aetherfall.Campaign.LyraWrinkleMuscleController>();
            Directory.CreateDirectory(Path.GetDirectoryName(prefabPath));
            PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            Object.DestroyImmediate(instance);
            AssetDatabase.SaveAssets();
            Debug.Log("[LyraPrefabBuilder] Wrote " + prefabPath);
            EditorApplication.Exit(0);
        }
    }
}
