using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Aetherfall.Campaign;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.Editor
{
    /// <summary>
    /// 4K Unity capture of the actual integrated LyraMpfbPrefab with balanced
    /// neutral 3-point studio lighting (key/fill/rim) matching the Cycles preview
    /// setup. Uses the prefab's real material assets — no temporary overrides.
    /// </summary>
    public static class LyraMpfbComparisonCapture
    {
        [MenuItem("Aetherfall/Lyra/Matched MPFB comparison capture")]
        public static void Run()
        {
            bool ok = RunInternal();
            if (!ok) EditorApplication.Exit(1);
        }

        public static bool RunInternal()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Run from edit mode.");
            GameObject root = null;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                string outDir = Path.Combine(projectRoot,
                    "docs/character-photorealism/lyra/comparisons-4k-mpfb/sources/unity");
                Directory.CreateDirectory(outDir);

                root = new GameObject("Lyra comparison root");
                var camObj = new GameObject("Comparison camera");
                camObj.transform.SetParent(root.transform, false);
                var cam = camObj.AddComponent<Camera>();
                cam.fieldOfView = 35f;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 100f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.14f, 0.15f, 0.17f);

                // Instantiate the ACTUAL integrated prefab (real materials, rig, blendshapes).
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LyraMpfbPrefabBuilder.PrefabPath);
                if (!prefab) throw new FileNotFoundException("Missing prefab: " + LyraMpfbPrefabBuilder.PrefabPath);

                var instance = UnityEngine.Object.Instantiate(prefab);
                instance.transform.SetParent(root.transform, false);
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;

                // Disable runtime animation/physics scripts during static pose capture.
                foreach (var comp in instance.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (comp is LyraCharacterRuntime || comp is LyraLocomotionController ||
                        comp is LyraHairPhysics || comp is LyraClothController ||
                        comp is LyraEyeMaterial || comp is LyraFootstepSystem)
                        comp.enabled = false;
                }

                // Compute world bounds across all SkinnedMeshRenderers.
                Bounds combined = new Bounds();
                bool first = true;
                foreach (var sm in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    sm.updateWhenOffscreen = true;
                    Bounds b = sm.bounds;
                    if (first) { combined = b; first = false; }
                    else combined.Encapsulate(b);
                }
                Vector3 center = combined.center;
                float height = combined.size.y;
                float headY = combined.max.y - height * 0.10f;
                Debug.Log($"[LyraMpfbComparisonCapture] World bounds center={center} size={combined.size}");

                // Balanced neutral 3-point studio lighting (matching Cycles reference).
                AddLight(root.transform, "KeyLight", new Vector3(28f, 35f, 0f), 1.35f, new Color(1.0f, 0.97f, 0.93f));
                AddLight(root.transform, "FillLight", new Vector3(18f, -55f, 0f), 0.55f, new Color(0.88f, 0.93f, 1.0f));
                AddLight(root.transform, "RimLight", new Vector3(25f, 165f, 0f), 0.65f, new Color(0.95f, 0.97f, 1.0f));

                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.32f, 0.33f, 0.35f);

                MethodInfo capture = typeof(ProjectBuilder).GetMethod("CaptureView",
                    BindingFlags.Static | BindingFlags.NonPublic);
                if (capture == null) throw new MissingMethodException("ProjectBuilder.CaptureView unavailable");

                float fovRad = cam.fieldOfView * Mathf.Deg2Rad;
                // Tighter face framing using actual Head bone position when available.
                Vector3 faceTarget = new Vector3(center.x, headY, center.z);
                float faceDist = 0.58f;
                foreach (var t in instance.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Head")
                    {
                        faceTarget = t.position + new Vector3(0f, 0.04f, 0f);
                        break;
                    }
                }
                float fullDist = (height * 0.54f) / Mathf.Tan(fovRad * 0.5f);

                var views = new (string name, Vector3 target, Vector3 dir, float dist)[]
                {
                    ("hero", center, new Vector3(0.55f, 0.18f, 0.82f).normalized, fullDist * 0.95f),
                    ("side", center, new Vector3(0.98f, 0.05f, 0.15f).normalized, fullDist * 1.02f),
                    ("front", center, new Vector3(0.0f, 0.04f, 1.0f).normalized, fullDist * 1.02f),
                    ("full", center, new Vector3(0.08f, 0.05f, 1.0f).normalized, fullDist * 1.08f),
                    ("face", faceTarget, new Vector3(0.18f, 0.04f, 0.98f).normalized, faceDist),
                };

                var rows = new List<string> { "slug,view,target_x,target_y,target_z,distance,position_x,position_y,position_z,fov" };
                foreach (var v in views)
                {
                    Vector3 pos = v.target + v.dir * v.dist;
                    camObj.transform.position = pos;
                    camObj.transform.LookAt(v.target);

                    string path = Path.Combine(outDir, $"Lyra_{v.name}.png");
                    capture.Invoke(null, new object[] { cam, pos, v.target, path, null, false, 3840, 2160 });
                    rows.Add(string.Format(CultureInfo.InvariantCulture,
                        "lyra,{0},{1:R},{2:R},{3:R},{4:R},{5:R},{6:R},{7:R},{8:R}",
                        v.name, v.target.x, v.target.y, v.target.z, v.dist, pos.x, pos.y, pos.z, cam.fieldOfView));
                    Debug.Log($"LYRA_UNITY_CAPTURED {v.name} -> {path}");
                }
                File.WriteAllLines(Path.Combine(outDir, "unity-camera.csv"), rows);
                Debug.Log("LYRA_UNITY_CAPTURE_DONE " + outDir);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return false;
            }
            finally
            {
                if (root) UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AddLight(Transform parent, string name, Vector3 euler, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = intensity;
            l.color = color;
            l.shadows = name == "KeyLight" ? LightShadows.Soft : LightShadows.None;
        }
    }
}
