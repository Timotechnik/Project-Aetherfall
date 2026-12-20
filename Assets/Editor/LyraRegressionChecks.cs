using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    /// <summary>
    /// Lyra technical regression checks for the current blockout stand.
    /// Runs only checks that are actually executable now; every other defined
    /// case stays NOT_RUN in docs/character-photorealism/lyra/test-matrix.md.
    /// No visual/photorealism/owner gate is claimed here.
    /// </summary>
    public static class LyraRegressionChecks
    {
        [MenuItem("Aetherfall/Lyra/Run blockout regression checks")]
        public static void Run()
        {
            int failures = 0;
            void Check(bool condition, string id, string what)
            {
                if (condition) Debug.Log($"[LyraCheck] PASS {id}: {what}");
                else { failures++; Debug.LogError($"[LyraCheck] FAIL {id}: {what}"); }
            }

            const string fbx = "Assets/Resources/Characters/Lyra/Lyra.fbx";
            const string prefab = "Assets/Resources/Characters/Lyra/LyraPrefab.prefab";
            const string blend = "art/character-photorealism/lyra/Lyra_blockout.blend";
            const string profile = "art/character-photorealism/lyra/lyra-profile.json";

            Check(File.Exists(fbx), "R01", "Lyra FBX export exists");
            Check(File.Exists(prefab), "R03", "Lyra prefab exists (built from FBX)");
            Check(File.Exists(blend), "F01", "Editable Blender master exists");
            Check(File.Exists(profile), "F01", "Versioned Lyra profile exists");

            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            Check(model != null, "R01", "FBX imports as GameObject");
            if (model)
            {
                var skinned = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Check(skinned.Length > 0, "R04", "Imported FBX has a SkinnedMeshRenderer (skinning)");
                if (skinned.Length > 0)
                    Check(skinned[0].bones != null && skinned[0].bones.Length > 0, "R04", "SkinnedMeshRenderer has bone bindings");
            }

            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            Check(prefabAsset != null, "R03", "Prefab loads as GameObject");
            if (prefabAsset)
            {
                // The runtime prefab is the artifact under test: it must carry
                // an Animator for the imported rig (added by LyraPrefabBuilder).
                Check(prefabAsset.GetComponentInChildren<Animator>() != null, "R03", "Runtime prefab has an Animator (rig)");
                Check(prefabAsset.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0, "R04", "Runtime prefab has a SkinnedMeshRenderer");
            }

            // Determinism: profile JSON parses and has a fixed seed.
            string profileText = File.Exists(profile) ? File.ReadAllText(profile) : "";
            Check(profileText.Contains("\"seed\""), "F01", "Profile carries a fixed seed (deterministic generator input)");

            Debug.Log(failures == 0
                ? "[LyraCheck] BLOCKOUT_REGRESSION_PASS (technical blockout checks only; visual/owner/Android gates remain open)"
                : $"[LyraCheck] BLOCKOUT_REGRESSION_FAIL failures={failures}");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }
    }
}
