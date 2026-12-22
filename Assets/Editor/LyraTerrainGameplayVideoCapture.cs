using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Aetherfall.Campaign;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Aetherfall.Editor
{
    /// <summary>
    /// 20 s 4K/30 fps third-person gameplay video on the integrated MainWorld
    /// terrain. Runs in play mode so the procedural terrain, roads and
    /// vegetation are the real runtime world; drives the foot-IK locomotion
    /// through walk, run, stop and direction changes.
    /// </summary>
    [InitializeOnLoad]
    public static class LyraTerrainGameplayVideoCapture
    {
        private const string Key = "Aetherfall.LyraTerrainVideo";
        private static int lastFrame = -1;
        private static int framesDone;
        private static int startFrame;
        private static GameObject actor;
        private static LyraLocomotionAnimator anim;
        private static Camera cam;
        private static RenderTexture rt;
        private static Texture2D tex;
        private static string frameDir;
        private static string outMp4;
        private static int width, height, totalFrames;
        private static Vector3 camPos;
        private static Vector3 prevPos;
        private static bool initialized;
        private static bool finished;
        private const int Fps = 30;

        static LyraTerrainGameplayVideoCapture()
        {
            EditorApplication.playModeStateChanged += OnState;
        }

        [MenuItem("Aetherfall/Lyra/Capture terrain gameplay video")]
        public static void Run()
        {
            SessionState.SetBool(Key, true);
            SessionState.SetInt(Key + ".w", EnvInt("LYRA_VIDEO_WIDTH", 3840));
            SessionState.SetInt(Key + ".h", EnvInt("LYRA_VIDEO_HEIGHT", 2160));
            SessionState.SetInt(Key + ".n", EnvInt("LYRA_VIDEO_FRAMES", 600));
            SessionState.SetString(Key + ".out", Environment.GetEnvironmentVariable("LYRA_VIDEO_OUT") ?? "Lyra_gameplay_terrain_20s.mp4");
            const string mainScene = "Assets/Scenes/MainWorld.unity";
            if (!File.Exists(mainScene)) throw new Exception("Missing " + mainScene);
            EditorSceneManager.OpenScene(mainScene, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        private static void OnState(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            {
                lastFrame = -1;
                framesDone = 0;
                startFrame = Time.frameCount;
                initialized = false;
                finished = false;
                actor = null;
                anim = null;
                cam = null;
                EditorApplication.update += Tick;
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update -= Tick;
            }
        }

        private static void Tick()
        {
            try
            {
                if (finished || !EditorApplication.isPlaying) return;
                if (Time.frameCount == lastFrame) return;
                lastFrame = Time.frameCount;
                if (!initialized)
                {
                    if (Time.frameCount - startFrame < 20) return;
                    if (!TryInit()) return;
                }
                CaptureOne();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private static bool TryInit()
        {
            cam = Camera.main;
            if (!cam) return false;
            width = SessionState.GetInt(Key + ".w", 3840);
            height = SessionState.GetInt(Key + ".h", 2160);
            totalFrames = SessionState.GetInt(Key + ".n", 600);
            string outName = SessionState.GetString(Key + ".out", "Lyra_gameplay_terrain_20s.mp4");
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            outMp4 = Path.Combine(projectRoot, outName);
            frameDir = Path.Combine(projectRoot, "Artifacts", "Lyra", "terrain_frames");
            if (Directory.Exists(frameDir)) Directory.Delete(frameDir, true);
            Directory.CreateDirectory(frameDir);

            Vector3 spawn = FindOpenGround();
            var storyActorType = Type.GetType("Aetherfall.Campaign.StoryActor, Assembly-CSharp");
            var createMethod = storyActorType?.GetMethod("Create",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (createMethod == null) throw new MissingMethodException("StoryActor.Create unavailable");
            var tr = (Transform)createMethod.Invoke(null, new object[] { null, "Lyra", spawn, true });
            if (!tr) return false;
            actor = tr.gameObject;
            actor.transform.rotation = Quaternion.Euler(0f, 20f, 0f);
            var controller = actor.GetComponentInChildren<LyraLocomotionController>(true);
            if (controller) controller.enabled = false;
            anim = actor.GetComponentInChildren<LyraLocomotionAnimator>(true) ?? actor.AddComponent<LyraLocomotionAnimator>();
            anim.manualStep = true;
            anim.CacheRig();

            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.enabled = false;

            Shader.SetGlobalFloat("_LyraHairSwayScale", 1f);
            Shader.SetGlobalFloat("_LyraClothSwayScale", 1f);
            Shader.SetGlobalVector("_LyraWindDir", new Vector4(0.7f, 0f, 0.3f, 0f));
            Shader.SetGlobalFloat("_LyraWindStrength", 0.5f);

            rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 2 };
            rt.Create();
            tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            camPos = Vector3.zero;
            prevPos = actor.transform.position;
            initialized = true;
            Debug.Log($"[LyraTerrain] initialized spawn={spawn} frames={totalFrames} {width}x{height}");
            return true;
        }

        private static void CaptureOne()
        {
            float t = framesDone / (float)Fps;
            Timeline(t, out float speed, out float turn);
            Vector3 ahead = actor.transform.forward;
            Vector3 probe = actor.transform.position + Vector3.up * 1.0f;
            if (speed > 0.2f && (Physics.Raycast(probe, ahead, 3.5f, ~0, QueryTriggerInteraction.Ignore) ||
                WaterAhead(actor.transform.position, ahead, 4f)))
                turn = 55f;
            anim.SetMotion(speed, turn);
            anim.Step(1f / Fps);

            Vector3 p = actor.transform.position;
            float ground = GroundAt(p.x, p.z, p.y);
            actor.transform.position = new Vector3(p.x, ground, p.z);
            Vector3 pos = actor.transform.position;
            Vector3 vel = (pos - prevPos) * Fps;
            prevPos = pos;
            Shader.SetGlobalVector("_LyraHairInertia", new Vector4(-vel.x * 0.02f, 0f, -vel.z * 0.02f, 0f));
            Shader.SetGlobalVector("_LyraClothInertia", new Vector4(-vel.x * 0.01f, 0f, -vel.z * 0.01f, 0f));

            Vector3 fwd = actor.transform.forward;
            Vector3 target = pos + Vector3.up * 1.15f + fwd * 0.5f;
            Vector3 desired = pos - fwd * 4.0f + Vector3.up * 1.85f;
            Vector3 camDir = desired - target;
            if (Physics.SphereCast(target, 0.25f, camDir.normalized, out RaycastHit camHit, camDir.magnitude, ~0, QueryTriggerInteraction.Ignore))
                desired = target + camDir.normalized * Mathf.Max(0.8f, camHit.distance - 0.2f);
            float camGround = GroundAt(desired.x, desired.z, desired.y);
            desired.y = Mathf.Max(desired.y, camGround + 0.45f);
            camPos = framesDone == 0 ? desired : Vector3.Lerp(camPos, desired, 0.12f);
            cam.transform.position = camPos;
            cam.transform.LookAt(target);

            RefreshAll(actor);
            RenderFrame(Path.Combine(frameDir, $"frame_{framesDone:D4}.png"));
            framesDone++;
            if (framesDone >= totalFrames) Finish();
        }

        private static void Finish()
        {
            finished = true;
            EditorApplication.update -= Tick;
            Encode(outMp4, frameDir, Fps);
            string probe = Run("ffprobe", $"-v error -show_entries stream=codec_name,width,height,r_frame_rate,nb_frames,duration -of compact=p=0 \"{outMp4}\"");
            Debug.Log("[LyraTerrain] WROTE " + outMp4);
            Debug.Log("[LyraTerrain] FFPROBE " + probe);
            SessionState.SetBool(Key, false);
            EditorApplication.Exit(0);
        }

        private static void Fail(Exception e)
        {
            finished = true;
            EditorApplication.update -= Tick;
            SessionState.SetBool(Key, false);
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }

        private static void Timeline(float t, out float speed, out float turn)
        {
            if (t < 2f) { speed = 0f; turn = 0f; }
            else if (t < 6f) { speed = 1.35f; turn = 0f; }
            else if (t < 7.2f) { speed = 0.6f; turn = 80f; }
            else if (t < 10.5f) { speed = 1.35f; turn = 0f; }
            else if (t < 12.5f) { speed = 3.4f; turn = 0f; }
            else if (t < 13.5f) { speed = 0.3f; turn = -70f; }
            else if (t < 14.5f) { speed = 0f; turn = 0f; }
            else if (t < 17.5f) { speed = 3.4f; turn = 20f; }
            else if (t < 19f) { speed = 1.2f; turn = -30f; }
            else { speed = 0f; turn = 0f; }
        }

        private static Vector3 FindOpenGround()
        {
            float bestScore = -999f;
            Vector3 best = Vector3.zero;
            for (float x = Aetherfall.Campaign.WorldAtlas.MinX + 80f; x <= Aetherfall.Campaign.WorldAtlas.MaxX - 80f; x += 60f)
            for (float z = Aetherfall.Campaign.WorldAtlas.MinZ + 80f; z <= Aetherfall.Campaign.WorldAtlas.MaxZ - 80f; z += 60f)
            {
                if (!Aetherfall.Campaign.WorldAtlas.SampleSurface(x, z, out Aetherfall.World.WorldSurfaceSample s)) continue;
                if (s.ShoreDistance < 20f || s.Normal.y < 0.95f) continue;
                if (!TryGround(x, z, out RaycastHit hit) || IsWater(hit)) continue;
                Vector3 p = hit.point;
                if (Physics.CheckCapsule(p + Vector3.up * 0.6f, p + Vector3.up * 1.8f, 0.45f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.forward, 8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                float score = s.RoadMask * 2.5f + (1f - Mathf.Abs(s.VegetationDensity - 0.15f)) + Mathf.Min(s.ShoreDistance, 120f) / 120f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            if (bestScore < -900f)
            {
                Debug.LogWarning("[LyraTerrain] no open ground found; using origin");
                return Vector3.zero;
            }
            Debug.Log($"[LyraTerrain] spawn={best} score={bestScore:F2}");
            return best;
        }

        private static bool WaterAhead(Vector3 p, Vector3 fwd, float dist)
        {
            for (float d = 1f; d <= dist; d += 1f)
            {
                Vector3 q = p + fwd * d;
                if (TryGround(q.x, q.z, out RaycastHit hit) && IsWater(hit)) return true;
            }
            return false;
        }

        private static bool TryGround(float x, float z, out RaycastHit hit)
        {
            return Physics.Raycast(new Ray(new Vector3(x, 500f, z), Vector3.down), out hit, 1200f, ~0, QueryTriggerInteraction.Ignore);
        }

        private static bool IsWater(RaycastHit hit)
        {
            if (!hit.collider) return false;
            string n = hit.collider.gameObject.name;
            return n.IndexOf("water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   n.IndexOf("wasser", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static float GroundAt(float x, float z, float fallback)
        {
            if (TryGround(x, z, out RaycastHit hit) && !IsWater(hit)) return hit.point.y;
            return fallback;
        }

        private static void RefreshAll(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.enabled = false;
                r.enabled = true;
            }
        }

        private static void RenderFrame(string path)
        {
            cam.targetTexture = rt;
            RenderTexture.active = rt;
            cam.Render();
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            tex.Apply(false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
        }

        private static void Encode(string outMp4, string frameDir, int fps)
        {
            if (File.Exists(outMp4)) File.Delete(outMp4);
            Run("ffmpeg", $"-y -framerate {fps} -i \"{Path.Combine(frameDir, "frame_%04d.png")}\" " +
                $"-c:v libx264 -preset medium -crf 18 -pix_fmt yuv420p -movflags +faststart \"{outMp4}\"", true);
        }

        private static int EnvInt(string name, int fallback)
        {
            string v = Environment.GetEnvironmentVariable(name);
            return int.TryParse(v, out int n) && n > 0 ? n : fallback;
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
