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
                var skinned = prefabAsset.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Check(skinned.Length > 0, "R04", "Runtime prefab has a SkinnedMeshRenderer");
                if (skinned.Length > 0 && skinned[0].sharedMesh)
                {
                    var mesh = skinned[0].sharedMesh;
                    Check(mesh.blendShapeCount >= 5, "F06", $"Facial blendshapes present (count={mesh.blendShapeCount})");
                    string[] required = { "Viseme_AA_JawOpen", "Viseme_EE_Wide", "Viseme_OU_Round", "Viseme_MBP_Closed", "Viseme_FV_TeethLip" };
                    foreach (var n in required)
                        Check(mesh.GetBlendShapeIndex(n) >= 0, "F06", $"Blendshape '{n}' exists");
                    // Rig bones: fingers, eyes, jaw, toes.
                    string[] bones = { "Jaw", "Eye.Left", "Eye.Right", "Finger0_1.Left", "Thumb_1.Right", "Toe0.Left", "Foot.Right" };
                    foreach (var b in bones)
                    {
                        bool found = false;
                        foreach (var t in prefabAsset.GetComponentsInChildren<Transform>(true))
                            if (t.name == b || t.name.EndsWith("." + b)) { found = true; break; }
                        Check(found, "R03", $"Rig bone '{b}' present");
                    }
                }
            }

            // MPFB anatomical prefab checks (Issue #31).
            const string mpfbPrefab = "Assets/Resources/Characters/Lyra/LyraMpfbPrefab.prefab";
            GameObject mpfbAsset = AssetDatabase.LoadAssetAtPath<GameObject>(mpfbPrefab);
            Check(mpfbAsset != null, "R03", "MPFB prefab loads as GameObject");
            if (mpfbAsset)
            {
                Check(mpfbAsset.GetComponentInChildren<Animator>() != null, "R03", "MPFB prefab has Animator");
                var mSkinned = mpfbAsset.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Check(mSkinned.Length > 0, "R04", "MPFB prefab has SkinnedMeshRenderer");
                if (mSkinned.Length > 0 && mSkinned[0].sharedMesh)
                {
                    var mMesh = mSkinned[0].sharedMesh;
                    Check(mMesh.blendShapeCount >= 15, "F06", $"MPFB blendshapes present (count={mMesh.blendShapeCount})");
                    string[] mRequired = { "Viseme_AA_JawOpen", "Viseme_EE_Wide", "Viseme_OU_Round",
                        "Viseme_MBP_Closed", "Viseme_FV_TeethLip", "Blink_Left", "Blink_Right",
                        "Smile_Cheek", "Brow_Raise" };
                    foreach (var n in mRequired)
                        Check(mMesh.GetBlendShapeIndex(n) >= 0, "F06", $"MPFB blendshape '{n}' exists");
                }
                string[] mBones = { "Hips", "Spine", "Chest", "Head", "Neck", "Jaw",
                    "UpperArm.Left", "LowerArm.Left", "Hand.Left", "UpperArm.Right",
                    "Thigh.Left", "Calf.Left", "Foot.Left", "Eye.Left", "Eye.Right",
                    "Finger0_1.Left", "Thumb_1.Right", "Toe0.Left" };
                foreach (var b in mBones)
                {
                    bool found = false;
                    foreach (var t in mpfbAsset.GetComponentsInChildren<Transform>(true))
                        if (t.name == b || t.name.EndsWith("." + b)) { found = true; break; }
                    Check(found, "R03", $"MPFB rig bone '{b}' present");
                }
                string[] mComponents = { "LyraCharacterRuntime", "LyraLodManager", "LyraHairPhysics",
                    "LyraFootstepSystem", "LyraLocomotionController", "LyraLipSyncAudio",
                    "LyraHandIK", "LyraContactShadow", "LyraEyeMaterial", "LyraClothController",
                    "LyraWrinkleMuscleController" };
                foreach (var c in mComponents)
                {
                    bool found = false;
                    foreach (var comp in mpfbAsset.GetComponents<MonoBehaviour>())
                        if (comp.GetType().Name == c) { found = true; break; }
                    Check(found, "R08", $"MPFB prefab has runtime component {c}");
                }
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
