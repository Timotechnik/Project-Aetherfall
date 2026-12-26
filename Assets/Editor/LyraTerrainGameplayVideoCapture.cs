using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Aetherfall.Campaign;
using Aetherfall.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Aetherfall.Editor
{
    /// <summary>
    /// 120 s 4K/30 fps third-person gameplay video on the integrated MainWorld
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
        private static int replayStartFrame = -1;
        private static Rigidbody carryFixture;
        private static bool fixtureWasHeld;
        private static int releasedStableFrames;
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
        private const int Fps = 30;
        private static readonly System.Collections.Generic.Dictionary<string,int> motionFrames =
            new System.Collections.Generic.Dictionary<string,int>();
        private static void Observe(string state, bool active)
        {
            if (!active) return;
            motionFrames.TryGetValue(state, out int count);
            motionFrames[state] = count + 1;
        }
        private static void ObserveMotion()
        {
            Observe("airborne", player.IsAirborne);
            Observe("crouched", player.IsCrouched);
            Observe("rolling", player.IsRolling);
            Observe("climbing", player.IsClimbing);
            Observe("mantling", player.IsMantling);
            Observe("swimming", player.IsSwimming);
            Observe("diving", player.IsDiving);
            Observe("physical_carry", player.CarryingPhysically);
            if (carryFixture && player.PhysicalCarry)
            {
                bool holdingFixture = player.PhysicalCarry.Held == carryFixture;
                fixtureWasHeld |= holdingFixture;
                Observe("fixture_held", holdingFixture);
                Observe("fixture_carried_moving", holdingFixture && player.Controller.velocity.magnitude > .2f);
                if (fixtureWasHeld && !holdingFixture && !player.CarryingPhysically &&
                    carryFixture.useGravity && carryFixture.velocity.sqrMagnitude < .04f &&
                    carryFixture.angularVelocity.sqrMagnitude < .04f)
                    releasedStableFrames++;
                else releasedStableFrames = 0;
                Observe("fixture_released_stable", releasedStableFrames >= 15);
            }
            Observe("impact_recovery", player.LandingStrength > .65f && player.LandingPhase < 1f);
            Vector3 velocity = player.Controller.velocity;
            velocity.y = 0f;
            Observe("moving", velocity.magnitude > .2f);
            Observe("running", velocity.magnitude > 6.5f);
        }
        private static void WriteMotionEvidence()
        {
            var lines = new System.Collections.Generic.List<string>();
            foreach (string state in new[] {"moving","running","airborne","crouched","rolling","climbing","mantling","swimming","diving","physical_carry","impact_recovery","fixture_held","fixture_carried_moving","fixture_released_stable"})
            {
                motionFrames.TryGetValue(state, out int count);
                lines.Add(state + "," + count + "," + (count > 0 ? "OBSERVED" : "NOT_OBSERVED"));
            }
            File.WriteAllLines(outMp4 + ".motion.csv", lines);
            var missing = new System.Collections.Generic.List<string>();
            string mode = SessionState.GetString(Key + ".mode", "landscape");
            string[] requiredStates;
            switch (mode)
            {
                case "water": requiredStates = new[] {"swimming","diving"}; break;
                case "climb": requiredStates = new[] {"climbing","mantling"}; break;
                case "fall": requiredStates = new[] {"airborne","impact_recovery"}; break;
                case "carry": requiredStates = new[] {"fixture_held","fixture_carried_moving","fixture_released_stable"}; break;
                default: requiredStates = new[] {"moving","running","airborne","crouched","rolling"}; break;
            }
            foreach (string required in requiredStates)
                if (!motionFrames.TryGetValue(required, out int observed) || observed < 2)
                    missing.Add(required);
            File.WriteAllText(outMp4 + ".acceptance.txt",
                "Capture mode: " + mode + "\nScenario motion coverage: " + (missing.Count == 0 ? "OBSERVED" : "INCOMPLETE: " + string.Join(", ", missing)) +
                "\nFull motion acceptance: NOT_VERIFIED\nVisual acceptance: NOT_VERIFIED\nDevice acceptance: NOT_VERIFIED\n");
            if (missing.Count > 0) Debug.LogWarning("Incomplete basic motion coverage: " + string.Join(", ", missing));
        }


        static LyraTerrainGameplayVideoCapture()
        {
            EditorApplication.playModeStateChanged += OnState;
        }

        [MenuItem("Aetherfall/Lyra/Capture terrain gameplay video")]
        public static void Run()
        {
            // The same mesh/material preflight as the actual player build.
            // Abort before Play if verified runtime maps, imported shaders, or
            // production geometry are broken. No extra camera capture here.
            ProjectBuilder.VerifyWorldCodeAndAssets();
            SessionState.SetBool(Key, true);
            SessionState.SetString(Key + ".mode", Environment.GetEnvironmentVariable("LYRA_VIDEO_MODE") ?? "landscape");
            SessionState.SetInt(Key + ".w", EnvInt("LYRA_VIDEO_WIDTH", 3840));
            SessionState.SetInt(Key + ".h", EnvInt("LYRA_VIDEO_HEIGHT", 2160));
            SessionState.SetInt(Key + ".n", EnvInt("LYRA_VIDEO_FRAMES", 3600));
            SessionState.SetString(Key + ".out", Environment.GetEnvironmentVariable("LYRA_VIDEO_OUT") ?? ("Aetherfall_Gameplay_20261223_" + SessionState.GetString(Key + ".mode", "landscape") + ".mp4"));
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
                replayStartFrame = -1;
                carryFixture = null;
                fixtureWasHeld = false;
                releasedStableFrames = 0;
                motionFrames.Clear();
                startFrame = Time.frameCount;
                initialized = false;
                finished = false;
                actor = null;
                anim = null;
                cam = null;
                capturePending = false;
                meshIntegrity = null;
                Camera.onPostRender += OnCameraRendered;
                EditorApplication.update += Tick;
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update -= Tick;
                Camera.onPostRender -= OnCameraRendered;
                if (GameInput.Current) GameInput.Current.EditorReplayInput = null;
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
            totalFrames = SessionState.GetInt(Key + ".n", 3600);
            string outName = SessionState.GetString(Key + ".out", "Aetherfall_Gameplay_20261223.mp4");
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            outMp4 = Path.Combine(projectRoot, outName);
            frameDir = Path.Combine(projectRoot, "Artifacts", "Lyra", "terrain_frames");
            if (Directory.Exists(frameDir)) Directory.Delete(frameDir, true);
            Directory.CreateDirectory(frameDir);

            string mode = SessionState.GetString(Key + ".mode", "landscape");
            Vector3 spawn;
            Quaternion spawnRotation = Quaternion.identity;
            if (mode == "water") spawn = FindWaterApproach();
            else if (mode == "climb") spawn = FindClimbApproach(out spawnRotation);
            else if (mode == "fall") spawn = FindFallApproach(out spawnRotation);
            else if (mode == "landscape" || mode == "carry") spawn = FindOpenGround();
            else throw new Exception("Unsupported capture mode: " + mode);
            // The first-person camera owns the rifle and glove. Never reuse
            // that transform for an external character camera.
            cam = new GameObject("Lyra third-person gameplay camera").AddComponent<Camera>();
            if (!player.enabled || !player.Controller || !player.Controller.enabled)
                throw new Exception("Live player controller is disabled.");
            player.SetGameplayCaptureSpawn(spawn);
            if (mode != "landscape") player.transform.rotation = spawnRotation;
            if (mode == "carry") CreateCarryFixture(spawn);
            if (!player.AttachLyraBody()) throw new Exception("Missing live Lyra body.");
            anim = player.BodyAnimator;
            actor = anim.gameObject;
            anim.manualStep = false;
            var follow = cam.gameObject.AddComponent<LiveGameplayCamera>();
            if (!follow.Bind(player)) throw new Exception("Live camera binding failed.");
            if (!GameInput.Current) throw new Exception("Missing live input.");
            GameInput.Current.EditorReplayInput = ReplayInput;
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
            initialized = true;
            Debug.Log($"[LyraTerrain] initialized spawn={spawn} frames={totalFrames} {width}x{height}");
            return true;
        }

        private static void PrepareFrame()
        {
            if (Time.timeScale <= 0f) throw new Exception("Gameplay simulation paused during capture.");
            if (!player.enabled || !player.Controller.enabled || anim.manualStep)
                throw new Exception("Live gameplay simulation interrupted.");
            lod.ApplyDistance(Vector3.Distance(actor.transform.position, cam.transform.position));
            pendingFrame = Time.frameCount;
            capturePending = true;
        }

        private static void OnCameraRendered(Camera rendered)
        {
            if (!capturePending || finished || rendered != cam || !initialized) return;
            try
            {
                capturePending = false;
                ObserveMotion();
                if (framesDone % Fps == 0 || framesDone == totalFrames - 1)
                    meshIntegrity.Check(framesDone);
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
            WriteMotionEvidence();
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
            Camera.onPostRender -= OnCameraRendered;
            meshIntegrity?.Dispose();
            meshIntegrity = null;
            Time.captureFramerate = 0;
            SessionState.SetBool(Key, false);
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }

        private static TouchFrameInput ReplayInput()
        {
            if (!initialized || Time.frameCount < readyFrame || finished) return default;
            if (replayStartFrame < 0) replayStartFrame = Time.frameCount;
            int simulationFrame = Time.frameCount - replayStartFrame;
            Timeline((simulationFrame % (30 * Fps)) / (float)Fps, out float speed, out float turn);
            var frame = new TouchFrameInput();
            if (SessionState.GetString(Key + ".mode", "landscape") == "carry")
            {
                if (simulationFrame < Fps) frame.Look = new Vector2(0f,-1f);
                frame.Actions.Glove = simulationFrame == 2 * Fps || simulationFrame == 10 * Fps;
                if (simulationFrame >= 5 * Fps && simulationFrame < 8 * Fps && player.CarryingPhysically)
                    frame.Move = Vector2.up * .25f;
                return frame;
            }
            if (SessionState.GetString(Key + ".mode", "landscape") == "fall")
            {
                if (simulationFrame < 2 * Fps && !player.IsAirborne && !player.IsMotionLocked)
                    frame.Move = Vector2.up * .8f;
                return frame;
            }
            if (SessionState.GetString(Key + ".mode", "landscape") == "climb")
            {
                frame.Move = Vector2.up * .8f;
                frame.Actions.Handbrake = true;
                frame.Actions.Jump = simulationFrame == 0;
                return frame;
            }
            if (SessionState.GetString(Key + ".mode", "landscape") == "water")
            {
                int waterStep = simulationFrame % (30 * Fps);
                frame.Move = Vector2.up * .6f;
                frame.Actions.Crouch = waterStep == 10 * Fps;
                frame.Actions.Jump = waterStep == 20 * Fps;
                return frame;
            }
            frame.Move = new Vector2(0f, Mathf.Clamp01(speed / 6.5f));
            frame.Look = new Vector2(turn / Fps, 0f);
            frame.Actions.Boost = speed > 3f;
            int step = simulationFrame % (30 * Fps);
            if (step == 20 * Fps) frame.Actions.Jump = true;
            if (step >= 19 * Fps && step < 23 * Fps) frame.Move = Vector2.up * .65f;
            if (step == 24 * Fps || step == 26 * Fps) frame.Actions.Crouch = true;
            if (step >= 24 * Fps && step < 26 * Fps) frame.Move = Vector2.up * .35f;
            if (step >= 27 * Fps && step < 29 * Fps)
            {
                frame.Move = Vector2.up;
                frame.Actions.Boost = true;
                frame.Actions.Crouch = step == 28 * Fps;
            }
            return frame;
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

        private static void CreateCarryFixture(Vector3 spawn)
        {
            var fixture = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fixture.name = "Editor carry test fixture (8 kg)";
            fixture.transform.localScale = new Vector3(.35f,.35f,.35f);
            fixture.transform.position = spawn + Vector3.forward * 1.1f + Vector3.up * .19f;
            var body = fixture.AddComponent<Rigidbody>();
            carryFixture = body;
            body.mass = 8f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        private static Vector3 FindFallApproach(out Quaternion rotation)
        {
            for (float x = WorldAtlas.MinX + 20f; x < WorldAtlas.MaxX - 20f; x += 8f)
            for (float z = WorldAtlas.MinZ + 20f; z < WorldAtlas.MaxZ - 20f; z += 8f)
            {
                if (!TryGround(x,z,out var start) || IsWater(start) || start.normal.y < .85f) continue;
                Vector3 p = start.point;
                if (Physics.CheckCapsule(p + Vector3.up * .55f,p + Vector3.up * 1.65f,.4f,~0,QueryTriggerInteraction.Ignore)) continue;
                for (int angle = 0; angle < 360; angle += 45)
                {
                    Quaternion facing = Quaternion.Euler(0f,angle,0f);
                    Vector3 f = facing * Vector3.forward;
                    Vector3 end = p + f * 5f;
                    if (!TryGround(end.x,end.z,out var landing) || IsWater(landing) || landing.normal.y < .75f) continue;
                    float drop = p.y - landing.point.y;
                    if (drop < 3f || drop > 8f) continue;
                    if (Physics.Raycast(p + Vector3.up * 1.1f,f,5f,~0,QueryTriggerInteraction.Ignore)) continue;
                    rotation = facing;
                    return p;
                }
            }
            throw new Exception("No suitable natural fall approach found in MainWorld.");
        }

        private static Vector3 FindClimbApproach(out Quaternion rotation)
        {
            for (float x = WorldAtlas.MinX + 20f; x < WorldAtlas.MaxX - 20f; x += 8f)
            for (float z = WorldAtlas.MinZ + 20f; z < WorldAtlas.MaxZ - 20f; z += 8f)
            {
                if (!TryGround(x,z,out var ground) || IsWater(ground) || ground.normal.y < .8f) continue;
                Vector3 p = ground.point;
                if (Physics.CheckCapsule(p + Vector3.up * .55f, p + Vector3.up * 1.65f, .4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                for (int angle = 0; angle < 360; angle += 45)
                {
                    Quaternion facing = Quaternion.Euler(0f,angle,0f);
                    Vector3 forward = facing * Vector3.forward;
                    if (!Physics.Raycast(p + Vector3.up * 1.1f, forward, 2.5f, out var wall, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(wall.normal.y) > .25f || (wall.rigidbody && !wall.rigidbody.isKinematic)) continue;
                    rotation = facing;
                    return p;
                }
            }
            throw new Exception("No suitable climb approach found in MainWorld.");
        }

        private static Vector3 FindWaterApproach()
        {
            for (float x = WorldAtlas.MinX + 20f; x < WorldAtlas.MaxX - 20f; x += 10f)
            for (float z = WorldAtlas.MinZ + 20f; z < WorldAtlas.MaxZ - 20f; z += 10f)
            {
                if (!WorldAtlas.SampleSurface(x, z, out var surface) || surface.Normal.y < .85f) continue;
                if (!TryGround(x,z,out var hit) || IsWater(hit)) continue;
                if (!WaterAhead(hit.point, Vector3.forward, 8f)) continue;
                if (Physics.CheckCapsule(hit.point + Vector3.up * .6f, hit.point + Vector3.up * 1.8f, .4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                return hit.point;
            }
            throw new Exception("No verified water approach found in MainWorld.");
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
        }

        private readonly Transform root;
        private readonly System.Collections.Generic.List<Sample> samples =
            new System.Collections.Generic.List<Sample>();

        internal LyraMeshIntegrity(GameObject actor)
        {
            root = actor.transform;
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
            Matrix4x4 toActor = root.worldToLocalMatrix * sample.Renderer.transform.localToWorldMatrix;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = toActor.MultiplyPoint3x4(vertices[i]);
            return vertices;
        }

        private static void CheckBounds(Sample sample, Vector3[] vertices, int frame)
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
                for (int i = 0; i < triangles.Length; i += 3)
                for (int edge = 0; edge < 3; edge++)
                {
                    int a = triangles[i + edge], b = triangles[i + (edge + 1) % 3];
                    float rest = Vector3.Distance(sample.Rest[a], sample.Rest[b]);
                    // Stretch limit allows genuine pose deformation and small
                    // corrective blendshapes, but not ballooned/long torn faces.
                    float actual = Vector3.Distance(current[a], current[b]);
                    if (actual > rest * 4f + 0.035f) broken++;
                    tested++;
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
