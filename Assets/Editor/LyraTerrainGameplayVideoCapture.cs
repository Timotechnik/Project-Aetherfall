using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using Aetherfall.Campaign;
using Aetherfall.Player;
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
        private static PlayerController player;
        private static LyraLodManager lod;
        private static int readyFrame;
        private static bool capturePending;
        private static int pendingFrame;
        private static LyraMeshIntegrity meshIntegrity;
        private static RenderTexture rt;
        private static Texture2D tex;
        private static string frameDir;
        private static string outMp4;
        private static int width, height, totalFrames;
        private static Vector3 camPos;
        private static Vector3 prevPos;
        private static bool initialized;
        private static bool finished;
        private static readonly List<Vector3> waypoints = new List<Vector3>();
        private static readonly List<string> waypointKinds = new List<string>();
        private static int waypointIndex;
        private static float waypointHold;
        private static float wallStart;
        private static readonly List<float> frameSeconds = new List<float>();
        private static float lastFrameWall;
        private static int integrityChecks;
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
            SessionState.SetInt(Key + ".n", EnvInt("LYRA_VIDEO_FRAMES", 3600));
            SessionState.SetString(Key + ".out", Environment.GetEnvironmentVariable("LYRA_VIDEO_OUT") ?? "Aetherfall_Gameplay_20261223.mp4");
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
                capturePending = false;
                meshIntegrity = null;
                waypoints.Clear();
                waypointKinds.Clear();
                waypointIndex = 0;
                waypointHold = 0f;
                frameSeconds.Clear();
                integrityChecks = 0;
                wallStart = Time.realtimeSinceStartup;
                lastFrameWall = wallStart;
                Camera.onPostRender += OnCameraRendered;
                EditorApplication.update += Tick;
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update -= Tick;
                Camera.onPostRender -= OnCameraRendered;
                Time.captureFramerate = 0;
                meshIntegrity?.Dispose();
                meshIntegrity = null;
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
                if (framesDone >= totalFrames) { Finish(); return; }
                if (capturePending)
                {
                    if (Time.frameCount - pendingFrame > 120)
                        throw new Exception("Gameplay camera did not render the pending frame.");
                    return;
                }
                if (Time.frameCount < readyFrame) return;
                PrepareFrame();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private static bool TryInit()
        {
            var originalCamera = Camera.main;
            player = PlayerController.Instance;
            if (!originalCamera || !player) return false;
            width = SessionState.GetInt(Key + ".w", 3840);
            height = SessionState.GetInt(Key + ".h", 2160);
            totalFrames = SessionState.GetInt(Key + ".n", 600);
            string outName = SessionState.GetString(Key + ".out", "Aetherfall_Gameplay_20261223.mp4");
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            outMp4 = Path.Combine(projectRoot, outName);
            frameDir = Path.Combine(projectRoot, "Artifacts", "Lyra", "terrain_frames");
            if (Directory.Exists(frameDir)) Directory.Delete(frameDir, true);
            Directory.CreateDirectory(frameDir);

            Vector3 spawn = FindOpenGround();
            // The first-person camera owns the rifle and glove. Never reuse
            // that transform for an external character camera.
            cam = new GameObject("Lyra third-person gameplay camera").AddComponent<Camera>();
            cam.CopyFrom(originalCamera);
            originalCamera.gameObject.tag = "Untagged";
            originalCamera.gameObject.SetActive(false);
            cam.gameObject.tag = "MainCamera";
            cam.enabled = false;
            player.enabled = false;
            if (player.Controller) player.Controller.enabled = false;
            player.playerCamera = cam;
            player.transform.position = spawn;
            var storyActorType = Type.GetType("Aetherfall.Campaign.StoryActor, Assembly-CSharp");
            var createMethod = storyActorType?.GetMethod("Create",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            if (createMethod == null) throw new MissingMethodException("StoryActor.Create unavailable");
            var tr = (Transform)createMethod.Invoke(null, new object[] { null, "Lyra", spawn, true });
            if (!tr) throw new Exception("StoryActor did not create Lyra.");
            actor = tr.gameObject;
            actor.transform.rotation = Quaternion.Euler(0f, 20f, 0f);
            var controller = actor.GetComponentInChildren<LyraLocomotionController>(true);
            if (controller) controller.enabled = false;
            anim = actor.GetComponentInChildren<LyraLocomotionAnimator>(true) ?? actor.AddComponent<LyraLocomotionAnimator>();
            anim.manualStep = true;
            anim.CacheRig();
            lod = actor.GetComponentInChildren<LyraLodManager>(true);
            if (!lod) throw new Exception("Missing integrated Lyra LOD manager.");
            meshIntegrity = new LyraMeshIntegrity(actor);
            Physics.SyncTransforms();

            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.enabled = true;
            Time.captureFramerate = Fps;

            Shader.SetGlobalFloat("_LyraHairSwayScale", 1f);
            Shader.SetGlobalFloat("_LyraClothSwayScale", 1f);
            Shader.SetGlobalVector("_LyraWindDir", new Vector4(0.7f, 0f, 0.3f, 0f));
            Shader.SetGlobalFloat("_LyraWindStrength", 0.5f);

            rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            rt.Create();
            tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            cam.targetTexture = rt;
            Vector3 facing = anim.FacingForward;
            camPos = spawn - facing * 4.5f + Vector3.up * 1.95f;
            cam.transform.position = camPos;
            cam.transform.LookAt(spawn + Vector3.up * 1.12f);
            // MeadowRenderer and range culling are player-relative. Warm all
            // 7x7 patches (two per frame) at the actual capture location.
            readyFrame = Time.frameCount + 40;
            prevPos = actor.transform.position;
            BuildRoute(spawn);
            initialized = true;
            Debug.Log($"[LyraTerrain] initialized spawn={spawn} frames={totalFrames} {width}x{height}");
            return true;
        }

        private static void PrepareFrame()
        {
            float t = framesDone / (float)Fps;
            float speed, turn;
            if (waypoints.Count > 1)
            {
                Vector3 to = waypoints[waypointIndex] - actor.transform.position;
                to.y = 0f;
                float distance = to.magnitude;
                if (distance < 6f)
                {
                    waypointHold += 1f / Fps;
                    if (waypointHold > 1.2f)
                    {
                        Debug.Log($"[LyraTerrain] waypoint {waypointIndex} reached ({waypointKinds[waypointIndex]}) at t={t:F1}s");
                        waypointIndex = (waypointIndex + 1) % waypoints.Count;
                        waypointHold = 0f;
                    }
                    speed = 0f;
                    turn = waypointIndex % 3 == 0 ? 40f : 0f;
                }
                else
                {
                    float currentYaw = Mathf.Atan2(anim.FacingForward.x, anim.FacingForward.z) * Mathf.Rad2Deg;
                    float desiredYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    float delta = Mathf.DeltaAngle(currentYaw, desiredYaw);
                    turn = Mathf.Clamp(delta * 3f, -100f, 100f) * anim.FacingSign;
                    speed = waypointIndex % 4 == 1 ? 3.4f : 1.35f;
                    if (waypointIndex % 4 == 3 && distance < 18f) speed = 0.8f;
                }
            }
            else
            {
                Timeline(t, out speed, out turn);
            }
            Vector3 ahead = anim.FacingForward;
            Vector3 probe = actor.transform.position + Vector3.up * 1.0f;
            if (speed > 0.2f && (Physics.Raycast(probe, ahead, 3.5f, ~0, QueryTriggerInteraction.Ignore) ||
                WaterAhead(actor.transform.position, ahead, 4f)))
                turn = 55f;
            anim.SetMotion(speed, turn);
            anim.Step(1f / Fps);

            Vector3 pos = actor.transform.position;
            float ground = GroundAt(pos.x, pos.z, pos.y);
            float waterLevel = WaterLandscape.WaterLevel(pos.x, pos.z);
            bool inWater = ground < waterLevel - 0.05f;
            if (inWater) pos.y = Mathf.Max(ground, waterLevel - 0.55f);
            else pos.y = ground;
            actor.transform.position = pos;
            // Do not move the root after the feet have been planted.
            player.transform.position = pos;
            Vector3 vel = (pos - prevPos) * Fps;
            prevPos = pos;
            Shader.SetGlobalVector("_LyraHairInertia", new Vector4(-vel.x * 0.02f, 0f, -vel.z * 0.02f, 0f));
            Shader.SetGlobalVector("_LyraClothInertia", new Vector4(-vel.x * 0.01f, 0f, -vel.z * 0.01f, 0f));

            Vector3 fwd = anim.FacingForward;
            Vector3 target = pos + Vector3.up * 1.12f + fwd * 0.35f;
            Vector3 desired = pos - fwd * 4.5f + Vector3.up * 1.95f + Vector3.Cross(Vector3.up, fwd) * 0.30f;
            camPos = framesDone == 0 ? desired : Vector3.Lerp(camPos, desired, 0.12f);
            float camGround = GroundAt(camPos.x, camPos.z, camPos.y);
            camPos.y = Mathf.Max(camPos.y, camGround + 0.45f);
            float camWater = WaterLandscape.WaterLevel(camPos.x, camPos.z);
            if (camGround < camWater - 0.05f) camPos.y = Mathf.Max(camPos.y, camWater + 0.35f);
            Vector3 camDir = camPos - target;
            if (Physics.SphereCast(target, 0.25f, camDir.normalized, out RaycastHit camHit, camDir.magnitude, ~0, QueryTriggerInteraction.Ignore))
                camPos = target + camDir.normalized * Mathf.Max(0.05f, camHit.distance - 0.2f);
            cam.transform.position = camPos;
            cam.transform.LookAt(target);

            lod.ApplyDistance(Vector3.Distance(pos, camPos));
            // No renderer toggling, no manually re-entrant Camera.Render.
            // Unity evaluates the actual animation/skin in its normal frame.
            pendingFrame = Time.frameCount;
            capturePending = true;
        }

        private static void OnCameraRendered(Camera rendered)
        {
            if (!capturePending || finished || rendered != cam || !initialized) return;
            try
            {
                capturePending = false;
                if (framesDone % (Fps * 5) == 0 || framesDone == totalFrames - 1)
                {
                    var sw = Stopwatch.StartNew();
                    meshIntegrity.Check(framesDone);
                    Debug.Log($"[LyraTerrain] INTEGRITY_SECONDS {sw.Elapsed.TotalSeconds:F2}");
                    integrityChecks++;
                }
                float now = Time.realtimeSinceStartup;
                if (framesDone > 0) frameSeconds.Add(now - lastFrameWall);
                lastFrameWall = now;
                RenderFrame(Path.Combine(frameDir, $"frame_{framesDone:D4}.png"));
                framesDone++;
            }
            catch (Exception e) { Fail(e); }
        }

        private static void Finish()
        {
            finished = true;
            EditorApplication.update -= Tick;
            Camera.onPostRender -= OnCameraRendered;
            meshIntegrity?.Dispose();
            meshIntegrity = null;
            Time.captureFramerate = 0;
            // A failed/partial capture must not overwrite the existing video.
            Encode(outMp4, frameDir, Fps);
            string probe = Run("ffprobe", $"-v error -show_entries stream=codec_name,width,height,r_frame_rate,nb_frames,duration -of compact=p=0 \"{outMp4}\"");
            Debug.Log("[LyraTerrain] WROTE " + outMp4);
            Debug.Log("[LyraTerrain] FFPROBE " + probe);
            WriteReport(probe);
            SessionState.SetBool(Key, false);
            EditorApplication.Exit(0);
        }

        private static void WriteReport(string probe)
        {
            frameSeconds.Sort();
            float wall = Time.realtimeSinceStartup - wallStart;
            float sum = 0f;
            foreach (float v in frameSeconds) sum += v;
            float avg = frameSeconds.Count > 0 ? sum / frameSeconds.Count : 0f;
            float p95 = frameSeconds.Count > 0 ? frameSeconds[Mathf.Min(frameSeconds.Count - 1, Mathf.RoundToInt(frameSeconds.Count * 0.95f))] : 0f;
            string commit = Run("git", "rev-parse HEAD").Trim();
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine($"  \"commit\": \"{commit}\",");
            sb.AppendLine($"  \"unityVersion\": \"{Application.unityVersion}\",");
            sb.AppendLine($"  \"resolution\": \"{width}x{height}\",");
            sb.AppendLine($"  \"nominalFps\": {Fps},");
            sb.AppendLine($"  \"frames\": {framesDone},");
            sb.AppendLine($"  \"wallSeconds\": {wall:F2},");
            sb.AppendLine($"  \"renderFpsAchieved\": {(wall > 0f ? framesDone / wall : 0f):F3},");
            sb.AppendLine($"  \"frameSecondsAvg\": {avg:F3},");
            sb.AppendLine($"  \"frameSecondsP95\": {p95:F3},");
            sb.AppendLine($"  \"managedMemoryMB\": {GC.GetTotalMemory(false) / (1024f * 1024f):F1},");
            sb.AppendLine($"  \"graphicsDevice\": \"{SystemInfo.graphicsDeviceType} / {SystemInfo.graphicsDeviceName}\",");
            sb.AppendLine($"  \"systemMemoryMB\": {SystemInfo.systemMemorySize},");
            sb.AppendLine($"  \"meshIntegrityChecks\": {integrityChecks},");
            sb.AppendLine($"  \"ffprobe\": \"{probe.Replace("\"", "'")}\",");
            sb.AppendLine("  \"documentedGaps\": [\"HUD is IMGUI and is not captured into the headless RenderTexture\", \"roll, get-up and ragdoll are not implemented\", \"animal visibility depends on procedural spawn along the route\"]");
            sb.AppendLine("}");
            File.WriteAllText(outMp4 + ".report.json", sb.ToString());
        }

        private static void BuildRoute(Vector3 spawn)
        {
            var targets = new Dictionary<string, Vector3>();
            float bestWater = 1e9f, bestForest = 1e9f, bestRock = 1e9f, bestRoad = 1e9f;
            for (float x = spawn.x - 260f; x <= spawn.x + 260f; x += 20f)
            for (float z = spawn.z - 260f; z <= spawn.z + 260f; z += 20f)
            {
                if (!WorldAtlas.SampleSurface(x, z, out var smp)) continue;
                if (!TryGround(x, z, out RaycastHit hit) || IsWater(hit)) continue;
                Vector3 p = hit.point;
                float d = Vector3.Distance(p, spawn);
                float wl = WaterLandscape.WaterLevel(x, z);
                if (p.y < wl - 0.25f && p.y > wl - 2.5f && smp.Normal.y > 0.6f && d < bestWater) { bestWater = d; targets["water"] = p; }
                if (smp.Materials.ForestFloor > 0.15f && d < bestForest) { bestForest = d; targets["forest"] = p; }
                if ((smp.Normal.y < 0.86f || p.y > spawn.y + 12f) && d < bestRock) { bestRock = d; targets["rock"] = p; }
                if (smp.RoadMask > 0.45f && d < bestRoad) { bestRoad = d; targets["road"] = p; }
            }
            var order = new List<string>();
            Vector3 cursor = spawn;
            var remaining = new List<string>(targets.Keys);
            while (remaining.Count > 0)
            {
                string next = null;
                float best = 1e9f;
                foreach (string k in remaining)
                {
                    float d = Vector3.Distance(cursor, targets[k]);
                    if (d < best) { best = d; next = k; }
                }
                order.Add(next);
                remaining.Remove(next);
                cursor = targets[next];
            }
            foreach (string k in order)
            {
                waypoints.Add(targets[k]);
                waypointKinds.Add(k);
                Debug.Log($"[LyraTerrain] route waypoint {k}={targets[k]}");
            }
            if (waypoints.Count == 0)
            {
                waypoints.Add(spawn + Vector3.forward * 120f);
                waypointKinds.Add("meadow");
            }
        }

        private static void Fail(Exception e)
        {
            finished = true;
            EditorApplication.update -= Tick;
            Camera.onPostRender -= OnCameraRendered;
            meshIntegrity?.Dispose();
            meshIntegrity = null;
            Time.captureFramerate = 0;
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
            for (float x = Aetherfall.Campaign.WorldAtlas.MinX + 80f; x <= Aetherfall.Campaign.WorldAtlas.MaxX - 80f; x += 40f)
            for (float z = Aetherfall.Campaign.WorldAtlas.MinZ + 80f; z <= Aetherfall.Campaign.WorldAtlas.MaxZ - 80f; z += 40f)
            {
                if (!Aetherfall.Campaign.WorldAtlas.SampleSurface(x, z, out Aetherfall.World.WorldSurfaceSample s)) continue;
                if (s.ShoreDistance < 30f || s.Normal.y < 0.92f || s.VegetationDensity < 0.35f || s.RoadMask > 0.25f) continue;
                if (!TryGround(x, z, out RaycastHit hit) || IsWater(hit)) continue;
                Vector3 p = hit.point;
                if (Physics.CheckCapsule(p + Vector3.up * 0.6f, p + Vector3.up * 1.8f, 0.45f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.forward, 8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                float score = s.VegetationDensity * 3f - s.RoadMask * 2f + Mathf.Min(s.ShoreDistance, 120f) / 120f;
                // Require a continuous dry meadow across the intended route.
                for (int d = 4; d <= 20; d += 4)
                {
                    if (!WorldAtlas.SampleSurface(x, z + d, out var next) ||
                        next.ShoreDistance < 10f || next.Normal.y < 0.85f)
                    { score -= 4f; break; }
                    score += next.VegetationDensity * 0.25f;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            if (bestScore < -900f)
            {
                throw new Exception("[LyraTerrain] no suitable dry vegetated open ground; capture aborted.");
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

        private static void RenderFrame(string path)
        {
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
                tex.Apply(false);
                File.WriteAllBytes(path, tex.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; }
        }

        private static void Encode(string outMp4, string frameDir, int fps)
        {
            string pending = outMp4 + ".pending.mp4";
            if (File.Exists(pending)) File.Delete(pending);
            Run("ffmpeg", $"-y -framerate {fps} -i \"{Path.Combine(frameDir, "frame_%04d.png")}\" " +
                $"-c:v libx264 -preset medium -crf 18 -pix_fmt yuv420p -movflags +faststart \"{pending}\"", true);
            Run("ffmpeg", $"-v error -i \"{pending}\" -f null -", true);
            string count = Run("ffprobe", $"-v error -select_streams v:0 -show_entries stream=nb_frames -of csv=p=0 \"{pending}\"", true);
            if (!int.TryParse(count, out int encodedFrames) || encodedFrames != totalFrames)
                throw new Exception($"Encoded {count} frames, expected {totalFrames}.");
            if (File.Exists(outMp4)) File.Replace(pending, outMp4, null);
            else File.Move(pending, outMp4);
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
                var output = p.StandardOutput.ReadToEndAsync();
                var error = p.StandardError.ReadToEndAsync();
                p.WaitForExit();
                string o = output.GetAwaiter().GetResult();
                string e = error.GetAwaiter().GetResult();
                if (fail && p.ExitCode != 0) throw new Exception(file + " failed: " + e);
                return (o + "\n" + e).Trim();
            }
        }
    }
    /// <summary>
    /// Checks the CPU-baked deformation of the actual imported meshes at their
    /// gameplay coordinates. In addition to bones, reject collapsed bodies and
    /// torn triangle edges. This is a geometry gate, not a visual/render PASS.
    /// </summary>
    internal sealed class LyraMeshIntegrity : IDisposable
    {
        private sealed class Sample
        {
            public SkinnedMeshRenderer Renderer;
            public Mesh Scratch;
            public Vector3[] Rest;
            public int[] Triangles;
            public float[] RestEdge;
            public int Stride;
        }

        private readonly Transform root;
        private Vector3 restRoot;
        private readonly System.Collections.Generic.List<Sample> samples =
            new System.Collections.Generic.List<Sample>();

        internal LyraMeshIntegrity(GameObject actor)
        {
            root = actor.transform;
            restRoot = root.position;
            try
            {
                foreach (var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (renderer.name != "Lyra" && !renderer.name.Contains("casualsuit") &&
                        !renderer.name.Contains("long01")) continue;
                    if (!renderer.sharedMesh) throw new Exception("Missing mesh " + renderer.name);
                    var sample = new Sample { Renderer = renderer, Scratch = new Mesh() };
                    samples.Add(sample);
                    sample.Rest = Bake(sample);
                    sample.Triangles = sample.Scratch.triangles;
                    sample.RestEdge = new float[sample.Triangles.Length];
                    sample.Stride = Mathf.Max(1, sample.Triangles.Length / 3 / 20000);
                    for (int tri = 0; tri < sample.Triangles.Length / 3; tri += sample.Stride)
                    {
                        int i = tri * 3;
                        for (int edge = 0; edge < 3; edge++)
                        {
                            int a = sample.Triangles[i + edge];
                            int b = sample.Triangles[i + (edge + 1) % 3];
                            sample.RestEdge[i + edge] = Vector3.Distance(sample.Rest[a], sample.Rest[b]);
                        }
                    }
                    if (sample.Rest.Length == 0 || sample.Triangles.Length < 3)
                        throw new Exception("Empty baked mesh " + renderer.name);
                    CheckBounds(sample, sample.Rest, -1);
                }
                if (samples.Count != 3) throw new Exception("Expected body, hair and outfit for mesh-integrity checks.");
            }
            catch { Dispose(); throw; }
        }

        private Vector3[] Bake(Sample sample)
        {
            sample.Renderer.BakeMesh(sample.Scratch);
            Vector3[] vertices = sample.Scratch.vertices;
            // BakeMesh is in renderer-local space; the FBX rig is rotated and
            // scaled. Keep metres and world orientation, drop translation.
            Matrix4x4 rot = Matrix4x4.Rotate(sample.Renderer.transform.rotation);
            for (int i = 0; i < vertices.Length; i++) vertices[i] = rot.MultiplyPoint3x4(vertices[i]);
            return vertices;
        }

        private void CheckBounds(Sample sample, Vector3[] vertices, int frame)
        {
            Bounds bounds = new Bounds(vertices[0], Vector3.zero);
            foreach (var v in vertices)
            {
                if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) ||
                    float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z))
                    throw new Exception($"Invalid skin vertex {sample.Renderer.name} frame={frame}.");
                bounds.Encapsulate(v);
            }
            // Human-scale guard: independent of where the actor is in the 2.4 km world.
            bool body = sample.Renderer.name == "Lyra";
            if (bounds.size.magnitude > 3.5f || bounds.center.magnitude > 2.5f || (body && bounds.size.y < 1.15f))
                throw new Exception($"Invalid skin bounds {sample.Renderer.name} frame={frame}: {bounds}.");
        }

        internal void CheckTranslationInvariant()
        {
            foreach (var sample in samples)
            {
                Vector3[] now = Bake(sample);
                if (now.Length != sample.Rest.Length) throw new Exception("Skin topology changed.");
                float worst = 0f;
                for (int i = 0; i < now.Length; i++)
                    worst = Mathf.Max(worst, Vector3.Distance(now[i], sample.Rest[i]));
                if (float.IsNaN(worst) || worst > 0.005f)
                    throw new Exception($"Skin depends on world position: {sample.Renderer.name}, {worst:F5} m.");
            }
        }

        internal void Check(int frame)
        {
            foreach (var sample in samples)
            {
                var current = Bake(sample);
                if (current.Length != sample.Rest.Length)
                    throw new Exception("Topology changed for " + sample.Renderer.name);
                CheckBounds(sample, current, frame);
                int broken = 0, tested = 0;
                var triangles = sample.Triangles;
                int stride = sample.Stride;
                for (int tri = 0; tri < triangles.Length / 3; tri += stride)
                {
                    int i = tri * 3;
                    for (int edge = 0; edge < 3; edge++)
                    {
                        int a = triangles[i + edge], b = triangles[i + (edge + 1) % 3];
                        // Stretch limit allows genuine pose deformation and small
                        // corrective blendshapes, but not ballooned/long torn faces.
                        float limit = sample.RestEdge[i + edge] * 4f + 0.035f;
                        if ((current[a] - current[b]).sqrMagnitude > limit * limit) broken++;
                        tested++;
                    }
                }
                if (broken > Mathf.Max(4, tested * 0.002f))
                    throw new Exception($"Skin tear {sample.Renderer.name} frame={frame}: {broken}/{tested} stretched edges.");
            }
            Debug.Log($"[LyraTerrain] CPU_MESH_INTEGRITY_PASS frame={frame} (not visual acceptance)");
        }

        public void Dispose()
        {
            foreach (var sample in samples)
                if (sample.Scratch) UnityEngine.Object.DestroyImmediate(sample.Scratch);
            samples.Clear();
        }
    }

}
