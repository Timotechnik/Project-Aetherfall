using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace Aetherfall.Editor
{
    /// <summary>
    /// Captures a 10 s 4K/30 fps third-person gameplay-perspective video of the
    /// integrated Lyra prefab while the procedural locomotion animator plays
    /// idle, walk, turn and run.
    /// </summary>
    public static class LyraThirdPersonVideoCapture
    {
        [MenuItem("Aetherfall/Lyra/Capture third-person motion video")]
        public static void Run()
        {
            int width = EnvInt("LYRA_VIDEO_WIDTH", 3840);
            int height = EnvInt("LYRA_VIDEO_HEIGHT", 2160);
            const int fps = 30;
            int frames = EnvInt("LYRA_VIDEO_FRAMES", 300);
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outName = Environment.GetEnvironmentVariable("LYRA_VIDEO_OUT") ?? "Lyra_fullbody_motion_thirdperson.mp4";
            string outMp4 = Path.Combine(projectRoot, outName);
            string frameDir = Path.Combine(projectRoot, "Artifacts", "Lyra", "motion_frames_thirdperson");
            if (Directory.Exists(frameDir)) Directory.Delete(frameDir, true);
            Directory.CreateDirectory(frameDir);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Resources/Characters/Lyra/LyraMpfbPrefab.prefab");
            if (prefab == null) throw new Exception("Missing LyraMpfbPrefab");

            var root = new GameObject("LyraThirdPersonVideo");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(root.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            var controller = inst.GetComponent<Aetherfall.Campaign.LyraLocomotionController>();
            if (controller) controller.enabled = false;
            var anim = inst.GetComponent<Aetherfall.Campaign.LyraLocomotionAnimator>();
            if (anim == null) anim = inst.AddComponent<Aetherfall.Campaign.LyraLocomotionAnimator>();

            var body = FindBody(inst);
            if (body == null) throw new Exception("Lyra body renderer not found");
            Bounds b = body.bounds;
            float heightM = b.size.y;

            var camGo = new GameObject("ThirdPersonCam") { tag = "MainCamera" };
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.62f, 0.70f);
            cam.allowHDR = true;
            cam.allowMSAA = false;

            var keyGo = new GameObject("Key"); keyGo.transform.SetParent(root.transform, false);
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional; key.intensity = 1.4f;
            key.color = new Color(1.0f, 0.96f, 0.90f);
            key.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
            key.shadows = LightShadows.Soft; key.shadowStrength = 0.85f;
            key.shadowBias = 0.02f; key.shadowNormalBias = 0.2f;

            var fillGo = new GameObject("Fill"); fillGo.transform.SetParent(root.transform, false);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.5f;
            fill.color = new Color(0.78f, 0.86f, 1.0f);
            fill.transform.rotation = Quaternion.Euler(18f, 150f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.46f, 0.49f, 0.54f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor";
            floor.transform.SetParent(root.transform, false);
            floor.transform.position = new Vector3(0f, b.min.y, 0f);
            floor.transform.localScale = new Vector3(4f, 1f, 4f);
            var floorMat = new Material(Shader.Find("Standard"));
            floorMat.color = new Color(0.36f, 0.37f, 0.38f);
            floorMat.SetFloat("_Glossiness", 0.15f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            rt.Create();
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var prevActive = RenderTexture.active;

            float swayScale = EnvFloat("LYRA_SWAY_SCALE", 1f);
            Shader.SetGlobalFloat("_LyraHairSwayScale", swayScale);
            Shader.SetGlobalFloat("_LyraClothSwayScale", swayScale);
            Shader.SetGlobalVector("_LyraWindDir", new Vector4(0.7f, 0f, 0.3f, 0f));
            Shader.SetGlobalFloat("_LyraWindStrength", 0.5f);
            Vector3 camPos = Vector3.zero;
            Vector3 prevCharPos = inst.transform.position;
            float dist = Mathf.Max(2.6f, (heightM * 0.56f) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            dist = Mathf.Min(dist, 3.3f);

            for (int frame = 0; frame < frames; frame++)
            {
                float t = frame / (float)fps;
                float speed, turn;
                if (t < 2f) { speed = 0f; turn = 0f; }
                else if (t < 5f) { speed = 1.35f; turn = 0f; }
                else if (t < 7f) { speed = 0.7f; turn = 95f; }
                else if (t < 9f) { speed = 3.4f; turn = 0f; }
                else { speed = 0f; turn = 0f; }
                anim.SetMotion(speed, turn);

                // The animator advances in LateUpdate; in batch mode we step it manually.
                anim.Step(1f / fps);

                Vector3 charPos = inst.transform.position;
                Vector3 charVel = (charPos - prevCharPos) / (1f / fps);
                prevCharPos = charPos;
                Shader.SetGlobalVector("_LyraHairInertia", new Vector4(-charVel.x * 0.02f, 0f, -charVel.z * 0.02f, 0f));
                Shader.SetGlobalVector("_LyraClothInertia", new Vector4(-charVel.x * 0.01f, 0f, -charVel.z * 0.01f, 0f));
                Vector3 fwd = inst.transform.forward;
                Vector3 lat = inst.transform.right;
                Vector3 target = charPos + Vector3.up * (heightM * 0.62f) + fwd * 0.45f;
                Vector3 desired = charPos - fwd * 3.6f + Vector3.up * (heightM * 0.82f) + lat * 0.22f;
                desired.y = Mathf.Max(desired.y, b.min.y + 0.35f);
                camPos = frame == 0 ? desired : Vector3.Lerp(camPos, desired, 0.12f);
                cam.transform.position = camPos;
                cam.transform.LookAt(target);

                RefreshAll(inst);
                RenderFrame(cam, rt, tex, prevActive, Path.Combine(frameDir, $"frame_{frame:D4}.png"));
            }

            RenderTexture.active = prevActive;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(root);

            Encode(outMp4, frameDir, fps);
            string probe = Run("ffprobe", $"-v error -show_entries stream=codec_name,width,height,r_frame_rate,nb_frames,duration -of compact=p=0 \"{outMp4}\"");
            Debug.Log("[LyraVideo3P] WROTE " + outMp4);
            Debug.Log("[LyraVideo3P] FFPROBE " + probe);
            if (!File.Exists(outMp4) || new FileInfo(outMp4).Length < 1000)
                throw new Exception("Video missing or too small");
        }

        private static float EnvFloat(string name, float fallback)
        {
            string v = Environment.GetEnvironmentVariable(name);
            return float.TryParse(v, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float f) ? f : fallback;
        }

        private static int EnvInt(string name, int fallback)
        {
            string v = Environment.GetEnvironmentVariable(name);
            return int.TryParse(v, out int n) && n > 0 ? n : fallback;
        }

        private static SkinnedMeshRenderer FindBody(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name == "Lyra") return r;
            return null;
        }

        private static void RefreshAll(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.enabled = false;
                r.enabled = true;
            }
        }

        private static void RenderFrame(Camera cam, RenderTexture rt, Texture2D tex, RenderTexture prevActive, string path)
        {
            cam.targetTexture = rt;
            RenderTexture.active = rt;
            cam.Render();
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            tex.Apply(false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = prevActive;
        }

        private static void Encode(string outMp4, string frameDir, int fps)
        {
            if (File.Exists(outMp4)) File.Delete(outMp4);
            Run("ffmpeg", $"-y -framerate {fps} -i \"{Path.Combine(frameDir, "frame_%04d.png")}\" " +
                $"-c:v libx264 -preset medium -crf 18 -pix_fmt yuv420p -movflags +faststart \"{outMp4}\"", true);
        }

        private static string Run(string file, string args, bool fail = false)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd();
                string e = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (fail && p.ExitCode != 0) throw new Exception(file + " failed: " + e);
                return (o + "\n" + e).Trim();
            }
        }
    }
}
