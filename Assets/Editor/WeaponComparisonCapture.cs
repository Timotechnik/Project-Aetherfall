using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Aetherfall.Graphics;
using Aetherfall.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.Editor
{
    /// <summary>Native-resolution Unity sources for matched Blender/Unity weapon comparisons.</summary>
    public static class WeaponComparisonCapture
    {
        private sealed class CameraMatch
        {
            public Vector3 Target;
            public float Distance;
        }

        private static readonly Dictionary<string, Vector3> ViewDirections = new Dictionary<string, Vector3>
        {
            { "hero", new Vector3(1.5f, .8f, 1.5f).normalized },
            { "side", new Vector3(1.8f, .25f, .10f).normalized },
            { "front", new Vector3(.45f, .35f, 1.8f).normalized }
        };

        private static string ProjectRoot => Directory.GetParent(Application.dataPath).FullName;

        private static string ProjectPath(string value)
        {
            return Path.IsPathRooted(value) ? Path.GetFullPath(value) : Path.GetFullPath(Path.Combine(ProjectRoot, value));
        }

        private static int IntEnvironment(string name, int fallback)
        {
            string value = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrEmpty(value) ? fallback : int.Parse(value, CultureInfo.InvariantCulture);
        }

        private static Light Directional(Transform parent, string name, Vector3 euler, Color color, float intensity)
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

        private static void ModelBounds(Transform model, out Vector3 center, out float radius)
        {
            var points = new List<Vector3>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<Renderer>();
                if (!renderer || !renderer.enabled || !filter.gameObject.activeInHierarchy || !filter.sharedMesh) continue;
                Bounds bounds = filter.sharedMesh.bounds;
                Matrix4x4 matrix = filter.transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var local = new Vector3(
                        (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                    points.Add(matrix.MultiplyPoint(local));
                }
            }
            if (points.Count == 0) throw new InvalidOperationException("No visible mesh bounds for " + model.name);
            Vector3 min = points[0], max = points[0];
            foreach (Vector3 point in points)
            {
                min = Vector3.Min(min, point);
                max = Vector3.Max(max, point);
            }
            center = (min + max) * .5f;
            radius = 0f;
            foreach (Vector3 point in points) radius = Mathf.Max(radius, (point - center).magnitude);
        }

        private static Dictionary<string, CameraMatch> ReadCameraMatches(string path, bool allowFallback)
        {
            var result = new Dictionary<string, CameraMatch>();
            if (!File.Exists(path))
            {
                if (!allowFallback) throw new FileNotFoundException("Blender camera CSV is required for matched captures", path);
                Debug.LogWarning("Camera CSV is missing; explicit fallback distances will be used: " + path);
                return result;
            }
            foreach (string line in File.ReadAllLines(path))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("index", StringComparison.Ordinal)) continue;
                string[] parts = line.Split(',');
                if (parts.Length < 7) continue;
                if (!float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ||
                    !float.TryParse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) ||
                    !float.TryParse(parts[5], NumberStyles.Float, CultureInfo.InvariantCulture, out float z) ||
                    !float.TryParse(parts[6], NumberStyles.Float, CultureInfo.InvariantCulture, out float distance))
                    throw new InvalidDataException("Invalid camera CSV row: " + line);
                result[parts[0] + "|" + parts[2]] = new CameraMatch
                {
                    Target = new Vector3(x, y, z),
                    Distance = distance
                };
            }
            return result;
        }

        [MenuItem("Aetherfall/15. Weapon matched comparison capture")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Run this capture from edit mode.");
            int exitCode = 0;
            GameObject root = null;
            Material skyMaterial = null;
            Material previousSky = RenderSettings.skybox;
            Color previousAmbient = RenderSettings.ambientLight;
            AmbientMode previousAmbientMode = RenderSettings.ambientMode;
            try
            {
                // Isolated scene: no world geometry, old lights or other cameras
                // can leak into the matched weapon sources.
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                string output = ProjectPath(Environment.GetEnvironmentVariable("AETHERFALL_WEAPON_COMPARE_DIR") ??
                    "docs/weapon-photorealism/v4/comparisons-4k/sources/unity");
                string cameraCsv = ProjectPath(Environment.GetEnvironmentVariable("AETHERFALL_WEAPON_COMPARE_CAMERA_CSV") ??
                    "docs/weapon-photorealism/v4/comparisons-4k/camera.csv");
                string viewText = Environment.GetEnvironmentVariable("AETHERFALL_WEAPON_COMPARE_VIEWS") ?? "hero,side,front";
                string[] views = viewText.Split(',');
                int only = IntEnvironment("AETHERFALL_WEAPON_COMPARE_ONLY", -1);
                int width = IntEnvironment("AETHERFALL_WEAPON_COMPARE_WIDTH", 3840);
                int height = IntEnvironment("AETHERFALL_WEAPON_COMPARE_HEIGHT", 2160);
                if (only < -1 || only > 4) throw new ArgumentOutOfRangeException(nameof(only));
                if (width < 16 || height < 16) throw new ArgumentOutOfRangeException(nameof(width));
                foreach (string view in views)
                    if (!ViewDirections.ContainsKey(view)) throw new ArgumentException("Unknown view: " + view);
                Directory.CreateDirectory(output);
                bool allowFallback = Environment.GetEnvironmentVariable("AETHERFALL_WEAPON_COMPARE_ALLOW_FALLBACK") == "1";
                var matches = ReadCameraMatches(cameraCsv, allowFallback);
                if (!allowFallback)
                {
                    for (int selected = 0; selected < 5; selected++)
                    {
                        if (only >= 0 && selected != only) continue;
                        foreach (string view in views)
                            if (!matches.ContainsKey(selected + "|" + view))
                                throw new InvalidDataException($"Missing Blender camera match for weapon {selected}, view {view}");
                    }
                }
                MethodInfo capture = typeof(ProjectBuilder).GetMethod("CaptureView", BindingFlags.Static | BindingFlags.NonPublic);
                if (capture == null) throw new MissingMethodException("ProjectBuilder.CaptureView is unavailable");

                root = new GameObject("Temporary weapon comparison");
                var cameraObject = new GameObject("Comparison camera");
                cameraObject.transform.SetParent(root.transform, false);
                var camera = cameraObject.AddComponent<Camera>();
                camera.fieldOfView = 50f;
                camera.nearClipPlane = .01f;
                camera.farClipPlane = 100f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.18f, .20f, .23f);

                var weapons = root.AddComponent<WeaponSystem>();
                weapons.currentWeapon = WeaponSystem.WeaponType.Impulspistole;
                var viewmodel = ProceduralAssetFactory.BuildViewmodelWeapon(cameraObject.transform);
                var rifle = viewmodel.transform.Find("ModularRifleMesh");
                if (!rifle) throw new InvalidOperationException("Production rifle anchor is missing");
                var runtime = rifle.gameObject.AddComponent<WeaponVisualRuntime>();
                runtime.Initialize(weapons);
                runtime.enabled = false;
                var arm = rifle.Find("RightArmViewmodel");
                if (arm) arm.gameObject.SetActive(false);
                var effects = rifle.Find("DetailedWeaponEffects");
                if (effects) effects.gameObject.SetActive(false);
                // Hide the complete original viewmodel, including the separate
                // KineticGloveEmitter.  Clones are made from its inactive models.
                viewmodel.gameObject.SetActive(false);
                var styles = new Transform[5];
                for (int i = 0; i < 5; i++)
                {
                    styles[i] = rifle.Find("WeaponStyle" + i);
                    if (!styles[i] || !styles[i].Find("DetailedWeapon"))
                        throw new InvalidOperationException("Detailed weapon style is missing: " + i);
                }

                Directional(root.transform, "Comparison key", new Vector3(35f, -28f, 0f), new Color(1f, .92f, .82f), 3.2f);
                Directional(root.transform, "Comparison fill", new Vector3(18f, 135f, 0f), new Color(.58f, .70f, 1f), 1.6f);
                Directional(root.transform, "Comparison rim", new Vector3(55f, 35f, 0f), new Color(.68f, .80f, 1f), 2.1f);
                Directional(root.transform, "Comparison top", new Vector3(90f, 0f, 0f), new Color(.85f, .92f, 1f), .9f);
                RenderSettings.ambientLight = new Color(.11f, .13f, .16f);
                RenderSettings.ambientMode = AmbientMode.Flat;
                var skyShader = Shader.Find("Skybox/Procedural");
                if (skyShader)
                {
                    skyMaterial = new Material(skyShader) { name = "Temporary weapon comparison sky" };
                    skyMaterial.SetColor("_SkyTint", new Color(.18f, .20f, .23f));
                    skyMaterial.SetColor("_GroundColor", new Color(.012f, .015f, .020f));
                    skyMaterial.SetFloat("_Exposure", 0f);
                    RenderSettings.skybox = skyMaterial;
                }

                var rows = new List<string> { "index,slug,view,target_x,target_y,target_z,distance,position_x,position_y,position_z,radius" };
                string[] slugs = { "impulse-pistol", "storm-rifle", "scatter-shotgun", "bolt-launcher", "rocket-launcher" };
                for (int selected = 0; selected < 5; selected++)
                {
                    if (only >= 0 && selected != only) continue;
                    foreach (string view in views)
                    {
                        runtime.ResetPreview();
                        for (int i = 0; i < 5; i++) styles[i].gameObject.SetActive(false);
                        Transform model = styles[selected].Find("DetailedWeapon");
                        // The production rifle has a 0.72 viewmodel scale.  Clone
                        // into a neutral root so the comparison uses native metres
                        // and the same relative camera as the Blender master.
                        var comparisonModel = UnityEngine.Object.Instantiate(model, root.transform);
                        comparisonModel.name = "Comparison detailed weapon";
                        comparisonModel.gameObject.SetActive(true);
                        comparisonModel.localPosition = Vector3.zero;
                        comparisonModel.localRotation = Quaternion.identity;
                        comparisonModel.localScale = Vector3.one;
                        try
                        {
                            ModelBounds(comparisonModel, out Vector3 boundsCenter, out float radius);
                            Vector3 center = boundsCenter;
                            float distance;
                            if (matches.TryGetValue(selected + "|" + view, out CameraMatch match))
                            {
                                // Align the native clone's bounds center to the
                                // exact Blender target, then use its distance.
                                comparisonModel.localPosition = match.Target - boundsCenter;
                                center = match.Target;
                                distance = match.Distance;
                            }
                            else
                            {
                                if (!allowFallback) throw new InvalidDataException("Missing camera match");
                                distance = Mathf.Max(.20f, radius / Mathf.Tan(25f * Mathf.Deg2Rad) * 1.10f);
                                Debug.LogWarning($"Explicit fallback camera for weapon {selected}, view {view}");
                            }
                            Vector3 position = center + ViewDirections[view] * distance;
                            string path = Path.Combine(output, $"Weapon{selected}_{slugs[selected]}_{view}.png");
                            capture.Invoke(null, new object[] { camera, position, center, path, null, false, width, height });
                            rows.Add(string.Format(CultureInfo.InvariantCulture,
                                "{0},{1},{2},{3:R},{4:R},{5:R},{6:R},{7:R},{8:R},{9:R},{10:R}",
                                selected, slugs[selected], view, center.x, center.y, center.z, distance,
                                position.x, position.y, position.z, radius));
                            Debug.Log($"MATCH_CAPTURED {selected} {view} {width}x{height} radius={radius:F5} distance={distance:F5}");
                        }
                        finally
                        {
                            UnityEngine.Object.DestroyImmediate(comparisonModel.gameObject);
                        }
                    }
                }
                File.WriteAllLines(Path.Combine(output, "unity-camera.csv"), rows);
                Debug.Log("WEAPON_COMPARISON_CAPTURE_DONE " + output);
            }
            catch (Exception exception)
            {
                exitCode = 1;
                Debug.LogException(exception);
            }
            finally
            {
                if (root) UnityEngine.Object.DestroyImmediate(root);
                RenderSettings.skybox = previousSky;
                RenderSettings.ambientLight = previousAmbient;
                RenderSettings.ambientMode = previousAmbientMode;
                if (skyMaterial) UnityEngine.Object.DestroyImmediate(skyMaterial);
            }
            if (exitCode != 0) EditorApplication.Exit(exitCode);
        }
    }
}
