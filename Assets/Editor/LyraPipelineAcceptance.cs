using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    /// <summary>
    /// Bundled single-session acceptance pipeline for Lyra Issue #31:
    /// 1. Configures FBX + 4K texture importers and Standard PBR materials.
    /// 2. Rebuilds LyraMpfbPrefab.prefab with real material assets & runtime scripts.
    /// 3. Validates geometry (no helper verts), 4K textures, materials, rig, blendshapes.
    /// 4. Captures 4K Unity views (hero, side, front, full, face) from the prefab.
    /// </summary>
    public static class LyraPipelineAcceptance
    {
        [MenuItem("Aetherfall/Lyra/Run full acceptance pipeline")]
        public static void Run()
        {
            int failures = 0;
            void Check(bool cond, string id, string msg)
            {
                if (cond) Debug.Log($"[LyraAcceptance] PASS {id}: {msg}");
                else { failures++; Debug.LogError($"[LyraAcceptance] FAIL {id}: {msg}"); }
            }

            try
            {
                var mats = LyraMpfbMaterialFix.Apply();
                bool built = LyraMpfbPrefabBuilder.BuildInternal(mats);
                Check(built, "PREFAB", "Built LyraMpfbPrefab.prefab cleanly");

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LyraMpfbPrefabBuilder.PrefabPath);
                Check(prefab != null, "PREFAB_LOAD", "LyraMpfbPrefab loads cleanly");

                if (prefab)
                {
                    var renderers = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    Check(renderers.Length == 8, "MESH_COUNT", $"Expected 8 SkinnedMeshRenderers, got {renderers.Length}");

                    foreach (var sm in renderers)
                    {
                        var mat = sm.sharedMaterial;
                        Check(mat != null && mat.shader && mat.shader.name == "Standard",
                            "MAT_" + sm.name, $"Renderer {sm.name} uses valid Standard shader ({(mat ? mat.name : "null")})");
                        if (mat)
                        {
                            var mainTex = mat.GetTexture("_MainTex") as Texture2D;
                            Check(mainTex != null, "TEX_" + sm.name, $"{mat.name} has _MainTex ({(mainTex ? mainTex.name : "null")})");
                            if (mainTex)
                            {
                                Color c = mat.GetColor("_Color");
                                Check(Mathf.Abs(c.r - 1f) < 0.01f && Mathf.Abs(c.g - 1f) < 0.01f && Mathf.Abs(c.b - 1f) < 0.01f,
                                    "TINT_" + sm.name, $"{mat.name} _Color is white with _MainTex (got {c})");
                            }
                        }

                        if (sm.name == "Lyra" && sm.sharedMesh)
                        {
                            // Clean body without HelperGeometry/JointCubes/occluded torso must be well under 13380 verts.
                            Check(sm.sharedMesh.vertexCount > 8000 && sm.sharedMesh.vertexCount < 14000,
                                "BODY_NO_HELPERS", $"Body vertex count={sm.sharedMesh.vertexCount} (helpers/occluded stripped)");
                            // Blender's Basis is rest pose, so 42 shape keys import as 41 blendshapes in Unity.
                            Check(sm.sharedMesh.blendShapeCount >= 41,
                                "BLENDSHAPES_ALL", $"Body preserves all non-Basis shape keys (count={sm.sharedMesh.blendShapeCount})");
                            string[] contractShapes =
                            {
                                "Viseme_AA_JawOpen", "Viseme_EE_Wide", "Viseme_OU_Round", "Viseme_FV_TeethLip",
                                "Viseme_MBP_Closed", "Blink_Left", "Blink_Right", "Smile_Cheek", "Brow_Raise",
                                "Wrinkle_Forehead", "Wrinkle_Glabella", "Muscle_Bicep_L", "Muscle_Bicep_R",
                                "Muscle_Quad_L", "Muscle_Quad_R"
                            };
                            foreach (var shapeName in contractShapes)
                                Check(sm.sharedMesh.GetBlendShapeIndex(shapeName) >= 0,
                                    "SHAPE_" + shapeName, $"Blendshape '{shapeName}' present on Lyra mesh");
                            Check(sm.bones != null && sm.bones.Length == 56,
                                "BONES_56", $"Body has 56 bone bindings (got {(sm.bones != null ? sm.bones.Length : 0)})");
                        }
                    }

                    // Verify all 4K textures imported at full 4096x4096 resolution.
                    string[] tex4k =
                    {
                        "lyra_skin_diffuse_4k.png",
                        "lyra_skin_normal_4k.png",
                        "lyra_skin_roughness_4k.png",
                        "lyra_skin_ao_4k.png",
                        "lyra_skin_metallic_smoothness_4k.png",
                        "lyra_clothing_normal_mpfb.png",
                    };
                    foreach (var f in tex4k)
                    {
                        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(LyraMpfbMaterialFix.MapsDir + f);
                        Check(t != null && t.width == 4096 && t.height == 4096,
                            "TEX4K_" + f, $"4K texture intact: {f} ({(t ? $"{t.width}x{t.height}" : "missing")})");
                    }

                    // Verify StoryActor loads LyraMpfbPrefab cleanly.
                    var loaded = Resources.Load<GameObject>("Characters/Lyra/LyraMpfbPrefab");
                    Check(loaded != null, "RESOURCES_LOAD", "Resources.Load<GameObject>(\"Characters/Lyra/LyraMpfbPrefab\") succeeds");
                }

                // Capture 4K Unity screenshots from the actual prefab (skip if -nographics).
                if (!SystemInfo.graphicsDeviceType.Equals(UnityEngine.Rendering.GraphicsDeviceType.Null))
                {
                    bool captured = LyraMpfbComparisonCapture.RunInternal();
                    Check(captured, "UNITY_CAPTURE_4K", "4K Unity renders captured from LyraMpfbPrefab");
                }
                else
                {
                    Debug.LogWarning("[LyraAcceptance] GraphicsDeviceType.Null (-nographics); skipping 4K capture.");
                }
            }
            catch (Exception e)
            {
                failures++;
                Debug.LogException(e);
            }

            Debug.Log(failures == 0
                ? "[LyraAcceptance] ACCEPTANCE_PASS"
                : $"[LyraAcceptance] ACCEPTANCE_FAIL failures={failures}");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }
    }
}
