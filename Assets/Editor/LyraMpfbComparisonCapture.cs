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
    /// Native-resolution Unity captures of the Lyra prefab at the same camera
    /// targets/distances as the Blender renders (camera.csv). Isolated scene,
    /// neutral lighting matching the Blender studio. Writes unity-camera.csv.
    /// </summary>
    public static class LyraMpfbComparisonCapture
    {
        private static readonly Dictionary<string, Vector3> ViewDirs = new Dictionary<string, Vector3>
        {
            { "hero", new Vector3(1.5f, .8f, 1.5f).normalized },
            { "side", new Vector3(1.8f, .25f, .10f).normalized },
            { "front", new Vector3(.45f, .35f, 1.8f).normalized },
            { "full", new Vector3(.2f, .1f, 2.2f).normalized }
        };

        private static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;
        private static string ProjectPath(string v) =>
            Path.IsPathRooted(v) ? Path.GetFullPath(v) : Path.GetFullPath(Path.Combine(ProjectRoot, v));

        private static Light DirLight(Transform parent, string name, Vector3 euler, Color color, float intensity)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localRotation = Quaternion.Euler(euler);
            var light = obj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.Soft;
            return light;
        }

        [MenuItem("Aetherfall/Lyra/Matched comparison capture")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Run from edit mode.");
            int exitCode = 0;
            GameObject root = null;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                string outDir = ProjectPath("docs/character-photorealism/lyra/comparisons-4k-mpfb/sources/unity");
                string csvPath = ProjectPath("docs/character-photorealism/lyra/comparisons-4k-mpfb/camera.csv");
                Directory.CreateDirectory(outDir);

                // Read Blender camera matches.
                var matches = new Dictionary<string, (Vector3 target, float dist)>();
                foreach (var line in File.ReadAllLines(csvPath))
                {
                    if (line.StartsWith("slug") || string.IsNullOrWhiteSpace(line)) continue;
                    var p = line.Split(',');
                    matches[p[1]] = (new Vector3(
                        float.Parse(p[2], CultureInfo.InvariantCulture),
                        float.Parse(p[3], CultureInfo.InvariantCulture),
                        float.Parse(p[4], CultureInfo.InvariantCulture)),
                        float.Parse(p[5], CultureInfo.InvariantCulture));
                }

                root = new GameObject("Lyra comparison root");
                var camObj = new GameObject("Comparison camera");
                camObj.transform.SetParent(root.transform, false);
                var cam = camObj.AddComponent<Camera>();
                cam.fieldOfView = 50f;
                cam.nearClipPlane = .01f;
                cam.farClipPlane = 100f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(.18f, .20f, .23f);

                // Instantiate the Lyra prefab at origin.
                var lyraPrefab = Resources.Load<GameObject>("Characters/Lyra/LyraMpfbPrefab");
                if (!lyraPrefab) throw new FileNotFoundException("LyraMpfbPrefab missing");
                var lyra = UnityEngine.Object.Instantiate(lyraPrefab, root.transform);
                lyra.transform.localPosition = Vector3.zero;
                lyra.transform.localRotation = Quaternion.identity;
                lyra.transform.localScale = Vector3.one;
                // Disable runtime components that move the character during capture.
                foreach (var comp in lyra.GetComponentsInChildren<MonoBehaviour>(true))
                    if (comp is LyraCharacterRuntime || comp is LyraLocomotionController ||
                        comp is LyraHairPhysics || comp is LyraClothController)
                        comp.enabled = false;

                DirLight(root.transform, "Key", new Vector3(35, -28, 0), new Color(1f, .92f, .82f), 3.2f);
                DirLight(root.transform, "Fill", new Vector3(18, 135, 0), new Color(.58f, .70f, 1f), 1.6f);
                DirLight(root.transform, "Rim", new Vector3(55, 35, 0), new Color(.68f, .80f, 1f), 2.1f);
                DirLight(root.transform, "Top", new Vector3(90, 0, 0), new Color(.85f, .92f, 1f), .9f);
                RenderSettings.ambientLight = new Color(.11f, .13f, .16f);
                RenderSettings.ambientMode = AmbientMode.Flat;

                MethodInfo capture = typeof(ProjectBuilder).GetMethod("CaptureView",
                    BindingFlags.Static | BindingFlags.NonPublic);
                if (capture == null) throw new MissingMethodException("ProjectBuilder.CaptureView unavailable");

                var rows = new List<string> { "slug,view,target_x,target_y,target_z,distance,position_x,position_y,position_z,radius" };
                foreach (var kv in matches)
                {
                    string view = kv.Key;
                    Vector3 target = kv.Value.target;
                    float dist = kv.Value.dist;
                    // Align lyra so its bounds center matches the Blender target.
                    // Use the ryhthm of the rig root at origin; target is in world.
                    Vector3 dir = ViewDirs[view];
                    Vector3 pos = target + dir * dist;
                    string path = Path.Combine(outDir, $"Lyra_{view}.png");
                    capture.Invoke(null, new object[] { cam, pos, target, path, null, false, 3840, 2160 });
                    rows.Add(string.Format(CultureInfo.InvariantCulture,
                        "lyra,{0},{1:R},{2:R},{3:R},{4:R},{5:R},{6:R},{7:R},{8:R}",
                        view, target.x, target.y, target.z, dist, pos.x, pos.y, pos.z, 0f));
                    Debug.Log($"LYRA_UNITY_CAPTURED {view} {pos} -> {target}");
                }
                File.WriteAllLines(Path.Combine(outDir, "unity-camera.csv"), rows);
                Debug.Log("LYRA_UNITY_CAPTURE_DONE " + outDir);
            }
            catch (Exception e)
            {
                exitCode = 1;
                Debug.LogException(e);
            }
            finally
            {
                if (root) UnityEngine.Object.DestroyImmediate(root);
            }
            if (exitCode != 0) EditorApplication.Exit(exitCode);
        }
    }
}
