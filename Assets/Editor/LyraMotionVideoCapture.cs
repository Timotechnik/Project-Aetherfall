using System;
using System.Diagnostics;
using System.IO;
using Aetherfall.Campaign;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace Aetherfall.Editor
{
    public static class LyraMotionVideoCapture
    {
        [MenuItem("Aetherfall/Lyra/Capture fullbody motion video")]
        public static void Run()
        {
            const int width = 3840;
            const int height = 2160;
            const int fps = 30;
            const int frames = 300; // 10 seconds
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outMp4 = Path.Combine(projectRoot, "Lyra_fullbody_motion.mp4");
            string frameDir = Path.Combine(projectRoot, "Artifacts", "Lyra", "motion_frames");
            if (Directory.Exists(frameDir)) Directory.Delete(frameDir, true);
            Directory.CreateDirectory(frameDir);

            string prefabPath = "Assets/Resources/Characters/Lyra/LyraMpfbPrefab.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) throw new Exception("Missing prefab: " + prefabPath);

            var root = new GameObject("LyraMotionVideo");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(root.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            // Disable runtime scripts that would fight scripted motion.
            foreach (var comp in inst.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (comp is LyraCharacterRuntime || comp is LyraLocomotionController ||
                    comp is LyraHairPhysics || comp is LyraClothController ||
                    comp is LyraEyeMaterial || comp is LyraFootstepSystem ||
                    comp is LyraHandIK || comp is LyraWrinkleMuscleController ||
                    comp is LyraLipSyncAudio || comp is LyraContactShadow ||
                    comp is LyraLodManager)
                    comp.enabled = false;
            }

            SkinnedMeshRenderer body = FindBody(inst);
            if (body == null) throw new Exception("Lyra body SkinnedMeshRenderer not found");
            Bounds b = body.bounds;
            Vector3 center = b.center;
            float heightM = b.size.y;
            Vector3 fullTarget = new Vector3(center.x, heightM * 0.52f, center.z);

            var camGo = new GameObject("MotionCam");
            camGo.transform.SetParent(root.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.52f, 0.58f, 0.64f);
            cam.allowHDR = true;
            cam.allowMSAA = false;

            // Natural daylight: warm key + cool fill + soft ambient.
            var keyGo = new GameObject("Key"); keyGo.transform.SetParent(root.transform, false);
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional; key.intensity = 1.35f;
            key.color = new Color(1.0f, 0.96f, 0.90f);
            key.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            key.shadows = LightShadows.Soft;
            key.shadowStrength = 0.85f; key.shadowBias = 0.02f; key.shadowNormalBias = 0.2f;

            var fillGo = new GameObject("Fill"); fillGo.transform.SetParent(root.transform, false);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional; fill.intensity = 0.55f;
            fill.color = new Color(0.78f, 0.86f, 1.0f);
            fill.transform.rotation = Quaternion.Euler(20f, 145f, 0f);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.48f, 0.52f);

            // Floor for grounding.
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor"; floor.transform.SetParent(root.transform, false);
            floor.transform.position = new Vector3(center.x, b.min.y, center.z);
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            var floorMat = new Material(Shader.Find("Standard"));
            floorMat.color = new Color(0.34f, 0.35f, 0.36f);
            floorMat.SetFloat("_Glossiness", 0.2f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;

            // Bone cache.
            Transform hips = FindBone(inst, "Hips");
            Transform spine = FindBone(inst, "Spine");
            Transform chest = FindBone(inst, "Chest");
            Transform neck = FindBone(inst, "Neck");
            Transform head = FindBone(inst, "Head");
            Transform upperArmL = FindBone(inst, "UpperArm.Left");
            Transform upperArmR = FindBone(inst, "UpperArm.Right");
            Transform lowerArmL = FindBone(inst, "LowerArm.Left");
            Transform lowerArmR = FindBone(inst, "LowerArm.Right");
            Transform handL = FindBone(inst, "Hand.Left");
            Transform handR = FindBone(inst, "Hand.Right");
            Transform thighL = FindBone(inst, "Thigh.Left");
            Transform thighR = FindBone(inst, "Thigh.Right");
            Transform calfL = FindBone(inst, "Calf.Left");
            Transform calfR = FindBone(inst, "Calf.Right");
            Transform footL = FindBone(inst, "Foot.Left");
            Transform footR = FindBone(inst, "Foot.Right");

            Quaternion rHips = hips ? hips.localRotation : Quaternion.identity;
            Quaternion rSpine = spine ? spine.localRotation : Quaternion.identity;
            Quaternion rChest = chest ? chest.localRotation : Quaternion.identity;
            Quaternion rNeck = neck ? neck.localRotation : Quaternion.identity;
            Quaternion rHead = head ? head.localRotation : Quaternion.identity;
            Quaternion rUal = upperArmL ? upperArmL.localRotation : Quaternion.identity;
            Quaternion rUar = upperArmR ? upperArmR.localRotation : Quaternion.identity;
            Quaternion rLal = lowerArmL ? lowerArmL.localRotation : Quaternion.identity;
            Quaternion rLar = lowerArmR ? lowerArmR.localRotation : Quaternion.identity;
            Quaternion rHl = handL ? handL.localRotation : Quaternion.identity;
            Quaternion rHr = handR ? handR.localRotation : Quaternion.identity;
            Quaternion rTl = thighL ? thighL.localRotation : Quaternion.identity;
            Quaternion rTr = thighR ? thighR.localRotation : Quaternion.identity;
            Quaternion rCl = calfL ? calfL.localRotation : Quaternion.identity;
            Quaternion rCr = calfR ? calfR.localRotation : Quaternion.identity;
            Quaternion rFl = footL ? footL.localRotation : Quaternion.identity;
            Quaternion rFr = footR ? footR.localRotation : Quaternion.identity;

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 2;
            rt.Create();
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var prevActive = RenderTexture.active;
            var prevTarget = cam.targetTexture;

            // Frame camera distance to keep full body in frame with margin.
            float dist = (heightM * 0.58f) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            dist = Mathf.Max(dist, 2.4f);

            for (int frame = 0; frame < frames; frame++)
            {
                float t = frame / (float)fps;
                float phase = t * Mathf.PI * 2f; // 1 Hz walk cycle
                float walk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.5f) / 0.5f))
                           * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 8.0f) / 0.8f)));
                float turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 3.0f) / 2.5f))
                           - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 6.0f) / 2.0f));
                float armWave = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 6.5f) / 0.6f))
                              * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 9.2f) / 0.5f)));

                // Root motion: gentle forward walk then hold.
                float walkDist = 0f;
                if (t > 0.5f && t < 8.0f) walkDist = (Mathf.Clamp(t, 0.5f, 8.0f) - 0.5f) * 0.35f * walk;
                inst.transform.localPosition = new Vector3(0f, 0f, walkDist);
                inst.transform.localRotation = Quaternion.Euler(0f, 35f * turn, 0f);

                // Walk cycle.
                float s = Mathf.Sin(phase * 1.2f);
                float c = Mathf.Cos(phase * 1.2f);
                if (thighL) thighL.localRotation = rTl * Quaternion.Euler(22f * s * walk, 0f, 0f);
                if (thighR) thighR.localRotation = rTr * Quaternion.Euler(-22f * s * walk, 0f, 0f);
                if (calfL) calfL.localRotation = rCl * Quaternion.Euler(Mathf.Max(0f, -28f * s) * walk, 0f, 0f);
                if (calfR) calfR.localRotation = rCr * Quaternion.Euler(Mathf.Max(0f, 28f * s) * walk, 0f, 0f);
                if (footL) footL.localRotation = rFl * Quaternion.Euler(6f * c * walk, 0f, 0f);
                if (footR) footR.localRotation = rFr * Quaternion.Euler(-6f * c * walk, 0f, 0f);

                // Natural arm swing while walking, then a gentle greeting wave.
                float swingL = (-18f * s * walk) + (-25f * armWave) + (-12f * Mathf.Sin(t * 4f) * armWave);
                float swingR = (18f * s * walk) + (-55f * armWave) + (-25f * Mathf.Sin(t * 5f) * armWave);
                if (upperArmL) upperArmL.localRotation = rUal * Quaternion.Euler(swingL, 0f, -8f * walk - 8f * armWave);
                if (upperArmR) upperArmR.localRotation = rUar * Quaternion.Euler(swingR, 0f, 8f * walk + 18f * armWave);
                if (lowerArmL) lowerArmL.localRotation = rLal * Quaternion.Euler(-18f * walk - 15f * armWave, 0f, 0f);
                if (lowerArmR) lowerArmR.localRotation = rLar * Quaternion.Euler(-18f * walk - 35f * armWave, 0f, 0f);
                if (handL) handL.localRotation = rHl * Quaternion.Euler(0f, 0f, 5f * Mathf.Sin(t * 2f));
                if (handR) handR.localRotation = rHr * Quaternion.Euler(0f, 0f, -5f * Mathf.Sin(t * 2f));

                // Torso/head secondary motion.
                if (hips) hips.localRotation = rHips * Quaternion.Euler(0f, 4f * Mathf.Sin(phase * 1.2f) * walk, 0f);
                if (spine) spine.localRotation = rSpine * Quaternion.Euler(1.5f * Mathf.Sin(phase * 2.4f) * walk, -3f * Mathf.Sin(phase * 1.2f) * walk, 0f);
                if (chest) chest.localRotation = rChest * Quaternion.Euler(0f, -2f * Mathf.Sin(phase * 1.2f) * walk, 0f);
                if (neck) neck.localRotation = rNeck * Quaternion.Euler(0f, 6f * turn - 2f * Mathf.Sin(phase * 1.2f) * walk, 0f);
                if (head) head.localRotation = rHead * Quaternion.Euler(2f * Mathf.Sin(t * 1.8f), 10f * turn, 0f);

                // Camera: full body always in frame, slight orbit.
                Vector3 rootPos = inst.transform.position;
                Vector3 target = rootPos + new Vector3(0f, heightM * 0.52f, 0f);
                float camAngle = 20f + 20f * Mathf.Sin(t * 0.35f);
                Quaternion camRot = Quaternion.Euler(0f, camAngle, 0f);
                Vector3 camPos = target + camRot * new Vector3(0f, 0.08f, dist);
                cam.transform.position = camPos;
                cam.transform.LookAt(target);

                RefreshAll(inst);
                RenderFrame(cam, rt, tex, prevActive, Path.Combine(frameDir, $"frame_{frame:D04}.png"));
            }

            RenderTexture.active = prevActive;
            cam.targetTexture = prevTarget;
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(root);

            EncodeMp4(frameDir, outMp4, fps);
            string ffprobe = RunProcess("ffprobe", $"-v error -show_entries format=duration,size,bit_rate -show_streams -of compact=p=0:nk=1 \"{outMp4}\"");
            Debug.Log($"[LyraVideo] WROTE {outMp4}");
            Debug.Log($"[LyraVideo] FFPROBE {ffprobe}");
            if (!File.Exists(outMp4) || new FileInfo(outMp4).Length < 100000)
                throw new Exception("Video file missing or too small: " + outMp4);
        }

        private static SkinnedMeshRenderer FindBody(GameObject root)
        {
            SkinnedMeshRenderer best = null;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name == "Lyra") return r;
                if (best == null) best = r;
            }
            return best;
        }

        private static Transform FindBone(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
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

        private static void EncodeMp4(string frameDir, string outMp4, int fps)
        {
            if (File.Exists(outMp4)) File.Delete(outMp4);
            string args = $"-y -framerate {fps} -i \"{Path.Combine(frameDir, "frame_%04d.png")}\" -c:v libx264 -preset medium -crf 18 -pix_fmt yuv420p -movflags +faststart \"{outMp4}\"";
            string output = RunProcess("ffmpeg", args, throwOnError: true);
            Debug.Log("[LyraVideo] ffmpeg done");
            if (!string.IsNullOrEmpty(output)) Debug.Log(output);
        }

        private static string RunProcess(string file, string args, bool throwOnError = false)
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
                string stdout = p.StandardOutput.ReadToEnd();
                string stderr = p.StandardError.ReadToEnd();
                p.WaitForExit();
                string merged = (stdout + "\n" + stderr).Trim();
                if (throwOnError && p.ExitCode != 0)
                    throw new Exception(file + " failed (" + p.ExitCode + "): " + merged);
                return merged;
            }
        }
    }
}
