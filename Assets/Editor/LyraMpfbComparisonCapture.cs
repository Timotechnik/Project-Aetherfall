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
    /// Unity capture of Lyra with MPFB textures at matched camera angles.
    /// Uses the verified working approach: Instantiate without parent, then SetParent.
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

                // Read Blender camera matches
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
                cam.backgroundColor = new Color(.2f, .2f, .2f);

                // Load MPFB textures
                string mapsPath = "Assets/Resources/Characters/Lyra/Maps/";
                var skinTex = AssetDatabase.LoadAssetAtPath<Texture2D>(mapsPath + "lyra_skin_diffuse_mpfb.png");
                var hairTex = AssetDatabase.LoadAssetAtPath<Texture2D>(mapsPath + "lyra_hair_diffuse_mpfb.png");
                var clothingTex = AssetDatabase.LoadAssetAtPath<Texture2D>(mapsPath + "lyra_clothing_diffuse_mpfb.png");
                var eyesTex = AssetDatabase.LoadAssetAtPath<Texture2D>(mapsPath + "lyra_eyes_diffuse_mpfb.png");
                var teethTex = AssetDatabase.LoadAssetAtPath<Texture2D>(mapsPath + "lyra_teeth_diffuse_mpfb.png");
                var tongueTex = AssetDatabase.LoadAssetAtPath<Texture2D>(mapsPath + "lyra_tongue_diffuse_mpfb.png");
                var browsTex = AssetDatabase.LoadAssetAtPath<Texture2D>(mapsPath + "lyra_brows_diffuse_mpfb.png");
                var lashesTex = AssetDatabase.LoadAssetAtPath<Texture2D>(mapsPath + "lyra_lashes_diffuse_mpfb.png");

                // Create materials at runtime
                var shader = Shader.Find("Standard");
                Material MakeMat(Texture2D tex, Color fallback, float gloss)
                {
                    var m = new Material(shader);
                    if (tex) m.SetTexture("_MainTex", tex);
                    else m.SetColor("_Color", fallback);
                    m.SetFloat("_Glossiness", gloss);
                    m.SetFloat("_Metallic", 0f);
                    return m;
                }

                var materialMap = new Dictionary<string, Material>
                {
                    { "Lyra", MakeMat(skinTex, new Color(0.8f, 0.6f, 0.5f), 0.3f) },
                    { "Lyra.long01", MakeMat(hairTex, new Color(0.3f, 0.2f, 0.1f), 0.4f) },
                    { "Lyra.female_casualsuit01", MakeMat(clothingTex, new Color(0.2f, 0.4f, 0.6f), 0.7f) },
                    { "Lyra.low-poly", MakeMat(eyesTex, new Color(0.3f, 0.5f, 0.3f), 0.2f) },
                    { "Lyra.teeth_base", MakeMat(teethTex, new Color(0.9f, 0.9f, 0.8f), 0.25f) },
                    { "Lyra.tongue01", MakeMat(tongueTex, new Color(0.7f, 0.3f, 0.3f), 0.4f) },
                    { "Lyra.eyebrow001", MakeMat(browsTex, new Color(0.2f, 0.1f, 0.05f), 0.5f) },
                    { "Lyra.eyelashes01", MakeMat(lashesTex, new Color(0.1f, 0.05f, 0.03f), 0.5f) },
                };

                // Load FBX - EXACTLY like the working test
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Characters/Lyra/LyraMpfb.fbx");
                var instance = UnityEngine.Object.Instantiate(fbx);  // NO parent!
                instance.transform.SetParent(root.transform, false);  // Set parent AFTER
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;
                instance.transform.localScale = Vector3.one;

                // Assign materials
                foreach (var sm in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (materialMap.TryGetValue(sm.name, out var mappedMat) && mappedMat)
                        sm.sharedMaterial = mappedMat;
                    else
                    {
                        var fallbackMat = new Material(shader);
                        fallbackMat.SetColor("_Color", new Color(0.8f, 0.6f, 0.5f));
                        fallbackMat.SetFloat("_Glossiness", 0.3f);
                        sm.sharedMaterial = fallbackMat;
                    }
                }

                // Disable runtime components
                foreach (var comp in instance.GetComponentsInChildren<MonoBehaviour>(true))
                    if (comp is LyraCharacterRuntime || comp is LyraLocomotionController ||
                        comp is LyraHairPhysics || comp is LyraClothController)
                        comp.enabled = false;

                // BRIGHT lighting - verified working
                var lightObj = new GameObject("Bright light");
                lightObj.transform.SetParent(root.transform, false);
                lightObj.transform.rotation = Quaternion.Euler(45, 30, 0);
                var light = lightObj.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 10f;
                light.color = Color.white;

                RenderSettings.ambientLight = Color.white * 0.5f;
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
                    Vector3 dir = ViewDirs[view];
                    Vector3 pos = target + dir * dist;

                    // Position camera in scene
                    camObj.transform.position = pos;
                    camObj.transform.LookAt(target);

                    string path = Path.Combine(outDir, $"Lyra_{view}.png");
                    capture.Invoke(null, new object[] { cam, pos, target, path, null, false, 3840, 2160 });
                    rows.Add(string.Format(CultureInfo.InvariantCulture,
                        "lyra,{0},{1:R},{2:R},{3:R},{4:R},{5:R},{6:R},{7:R},{8:R},{9:R}",
                        view, target.x, target.y, target.z, dist, pos.x, pos.y, pos.z, 0f, 0f));
                    Debug.Log($"LYRA_UNITY_CAPTURED {view} -> {path}");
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
