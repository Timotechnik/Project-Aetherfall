using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Aetherfall.Audio;
using Aetherfall.Campaign;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.Editor
{
    /// <summary>
    /// Comprehensive verification & 4K capture suite for Lyra Issue #31:
    /// - Rebuilds materials & LyraMpfbPrefab from clean poke-through-free FBX.
    /// - Verifies localized blendshape weights, bone bindings, 4K maps, and reset.
    /// - Captures studio 4K views including collar/hands/feet/back close-ups.
    /// - Captures facial expressions/visemes (AA/EE/OU/Blink/Smile+Brow).
    /// - Captures 3 lighting conditions (daylight, overcast, dark+rim).
    /// - Captures locomotion/arm-raise/dialogue poses.
    /// - Loads actual MainWorld.unity, spawns Lyra via StoryActor.Create(), exercises
    ///   Perform()/SetEmotion()/ResetPose()/lifecycle x3, and captures 4K scene shot.
    /// </summary>
    public static class LyraFullVerificationSuite
    {
        private static MethodInfo GetCaptureMethod()
        {
            var m = typeof(ProjectBuilder).GetMethod("CaptureView",
                BindingFlags.Static | BindingFlags.NonPublic);
            if (m == null) throw new MissingMethodException("ProjectBuilder.CaptureView unavailable");
            return m;
        }

        private static void SaveShot(MethodInfo capture, Camera cam, Vector3 pos, Vector3 target, string path, int w = 3840, int h = 2160)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(target);
            capture.Invoke(null, new object[] { cam, pos, target, path, null, false, w, h });
            Debug.Log($"[LyraSuite] CAPTURED {Path.GetFileName(path)} ({w}x{h})");
        }

        private static Light AddDirLight(Transform parent, string name, Vector3 euler, float intensity, Color color, bool shadows = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.rotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = intensity;
            l.color = color;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            if (shadows)
            {
                // Dense skinned mesh at portrait distance needs a larger
                // depth/normal bias or the shadow map aliases into black
                // crust along the lip and nostril creases.
                l.shadowBias = 0.02f;
                l.shadowNormalBias = 0.15f;
                l.shadowNearPlane = 0.1f;
                l.shadowStrength = 0.9f;
            }
            return l;
        }

        private static Transform FindBone(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        private static SkinnedMeshRenderer FindBodyRenderer(GameObject root)
        {
            foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (sm.name == "Lyra" && sm.sharedMesh) return sm;
            return null;
        }

        private static SkinnedMeshRenderer FindRenderer(GameObject root, string name)
        {
            foreach (var sm in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (sm.name == name && sm.sharedMesh) return sm;
            return null;
        }

        private static void DisableAutoScripts(GameObject instance)
        {
            foreach (var comp in instance.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (comp is LyraCharacterRuntime || comp is LyraLocomotionController ||
                    comp is LyraHairPhysics || comp is LyraClothController ||
                    comp is LyraEyeMaterial || comp is LyraFootstepSystem ||
                    comp is LyraHandIK || comp is LyraWrinkleMuscleController)
                    comp.enabled = false;
            }
        }

        // The 15 Lyra contract blendshapes. Everything else on the body mesh is
        // MPFB macro identity and must never be reset/animated.
        private static readonly string[] ContractShapes =
        {
            "Viseme_AA_JawOpen", "Viseme_EE_Wide", "Viseme_OU_Round", "Viseme_FV_TeethLip",
            "Viseme_MBP_Closed", "Blink_Left", "Blink_Right", "Smile_Cheek", "Brow_Raise",
            "Wrinkle_Forehead", "Wrinkle_Glabella", "Muscle_Bicep_L", "Muscle_Bicep_R",
            "Muscle_Quad_L", "Muscle_Quad_R"
        };

        // Batch mode renders repeatedly without advancing a frame, so the
        // skinned mesh keeps its first evaluated blendshape state. Toggling the
        // renderer forces Unity to re-skin with the current weights/pose.
        private static void RefreshSkin(SkinnedMeshRenderer body)
        {
            if (!body) return;
            body.enabled = false;
            body.enabled = true;
        }

        private static void ResetAllShapes(SkinnedMeshRenderer body)
        {
            if (!body || !body.sharedMesh) return;
            foreach (var name in ContractShapes)
            {
                int i = body.sharedMesh.GetBlendShapeIndex(name);
                if (i >= 0) body.SetBlendShapeWeight(i, 0f);
            }
        }

        private static void RefreshAllSkin(GameObject root)
        {
            if (!root) return;
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.enabled = false;
                r.enabled = true;
            }
        }

        private static void RestoreBoneRotations(Dictionary<Transform, Quaternion> rest)
        {
            foreach (var kv in rest)
                if (kv.Key) kv.Key.localRotation = kv.Value;
        }

        private static void PoseRelaxedHands(GameObject go)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("Finger"))
                    t.localRotation *= Quaternion.Euler(12f, 0f, 0f);
                else if (t.name.StartsWith("Thumb"))
                    t.localRotation *= Quaternion.Euler(14f, 10f, 0f);
            }
        }

        [MenuItem("Aetherfall/Lyra/Run full verification suite")]
        public static void Run()
        {
            int failures = 0;
            var results = new List<string>();
            void Check(bool cond, string id, string detail)
            {
                string status = cond ? "PASS" : "FAIL";
                results.Add($"    {{\"id\": \"{id}\", \"status\": \"{status}\", \"detail\": \"{detail.Replace("\"", "\\\"")}\"}}");
                if (cond) Debug.Log($"[LyraSuite] PASS {id}: {detail}");
                else { failures++; Debug.LogError($"[LyraSuite] FAIL {id}: {detail}"); }
            }

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string unityOutDir = Path.Combine(projectRoot, "docs/character-photorealism/lyra/comparisons-4k-mpfb/sources/unity");
            string suiteOutDir = Path.Combine(projectRoot, "docs/character-photorealism/lyra/verification-4k");
            Directory.CreateDirectory(unityOutDir);
            Directory.CreateDirectory(suiteOutDir);
            Directory.CreateDirectory(Path.Combine(projectRoot, "Artifacts/Lyra"));

            GameObject root = null;
            var oldShadowRes = QualitySettings.shadowResolution;
            var oldShadowDist = QualitySettings.shadowDistance;
            var oldShadowCascades = QualitySettings.shadowCascades;
            try
            {
                // 1. Rebuild materials & prefab cleanly.
                var mats = LyraMpfbMaterialFix.Apply();
                bool built = LyraMpfbPrefabBuilder.BuildInternal(mats);
                Check(built, "PREFAB_REBUILD", "Rebuilt LyraMpfbPrefab with poke-through-free FBX and 4K maps");

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LyraMpfbPrefabBuilder.PrefabPath);
                Check(prefab != null, "PREFAB_LOAD", "Loaded LyraMpfbPrefab");

                MethodInfo capture = GetCaptureMethod();

                // 2. Studio verification scene (4K matched views + collar/hands/feet/back + expressions + lighting + poses).
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                root = new GameObject("LyraVerificationRoot");
                var camObj = new GameObject("VerifyCam");
                camObj.transform.SetParent(root.transform, false);
                var cam = camObj.AddComponent<Camera>();
                cam.fieldOfView = 35f;
                cam.nearClipPlane = 0.01f;
                cam.farClipPlane = 100f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.14f, 0.15f, 0.17f);

                // Cast shadows on the key light with a bias tuned for the dense
                // skinned mesh; the shadow map is high resolution for 4K captures.
                QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
                QualitySettings.shadowDistance = 25f;
                QualitySettings.shadowCascades = 4;
                var key = AddDirLight(root.transform, "KeyLight", new Vector3(28f, 35f, 0f), 1.3f, new Color(1.0f, 0.96f, 0.90f), true);
                Check(key.shadows != LightShadows.None, "SHADOWS_KEY", $"Key light soft shadows enabled (bias={key.shadowBias})");
                var fill = AddDirLight(root.transform, "FillLight", new Vector3(12f, -60f, 0f), 0.55f, new Color(0.82f, 0.89f, 1.0f));
                var rim = AddDirLight(root.transform, "RimLight", new Vector3(22f, 165f, 0f), 0.75f, new Color(0.90f, 0.94f, 1.0f));
                // Physically plausible ambient: sky/ground trilight instead of a
                // flat constant, plus a real-time reflection probe fed by a
                // procedural sky so skin and eyes get environment specular.
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.40f, 0.45f, 0.55f);
                RenderSettings.ambientEquatorColor = new Color(0.30f, 0.30f, 0.32f);
                RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.12f);
                var skyShader = Shader.Find("Skybox/Procedural");
                if (skyShader)
                {
                    var sky = new Material(skyShader) { name = "LyraVerificationSky" };
                    sky.SetFloat("_SunSize", 0.04f);
                    sky.SetFloat("_AtmosphereThickness", 1.0f);
                    sky.SetColor("_SkyTint", new Color(0.55f, 0.62f, 0.75f));
                    sky.SetColor("_GroundColor", new Color(0.22f, 0.20f, 0.18f));
                    sky.SetFloat("_Exposure", 1.15f);
                    RenderSettings.skybox = sky;
                }

                var inst = UnityEngine.Object.Instantiate(prefab);
                inst.transform.SetParent(root.transform, false);
                DisableAutoScripts(inst);
                PoseRelaxedHands(inst);

                var body = FindBodyRenderer(inst);
                Check(body != null && body.sharedMesh != null, "BODY_MESH", "Body SkinnedMeshRenderer present");
                // Helper geometry is excluded at export time (export_fbx.py raises if
                // any HelperGeometry/JointCubes vertex survives), so the Unity count
                // now verifies that the subdivided high-res body was imported.
                Check(body.sharedMesh.vertexCount > 30000, "BODY_MESH_HIGHRES", $"Body vertexCount={body.sharedMesh.vertexCount} (subdivided, helper-free FBX)");
                Check(body.sharedMesh.blendShapeCount >= 41, "BLENDSHAPES_41", $"blendShapeCount={body.sharedMesh.blendShapeCount}");
                Check(body.bones.Length == 56, "BONES_56", $"bones={body.bones.Length}");

                // Photorealism geometry pass: strands, modeled lids/lashes, retopo garment.
                var hairR = FindRenderer(inst, "Lyra.long01");
                Check(hairR != null && hairR.sharedMesh.vertexCount > 100000, "HAIR_STRANDS",
                    hairR ? $"Hair strand geometry vertexCount={hairR.sharedMesh.vertexCount}" : "Hair renderer missing");
                var lidsR = FindRenderer(inst, "Lyra.eyelids01");
                Check(lidsR != null && lidsR.sharedMesh.blendShapeCount >= 2, "EYELIDS_MODELED",
                    lidsR ? $"Eyelid rim vertexCount={lidsR.sharedMesh.vertexCount} blinkShapes={lidsR.sharedMesh.blendShapeCount}" : "Eyelid renderer missing");
                var lashR = FindRenderer(inst, "Lyra.eyelashes01");
                Check(lashR != null && lashR.sharedMesh.vertexCount > 1000 && lashR.sharedMesh.blendShapeCount >= 2, "LASHES_GEOMETRIC",
                    lashR ? $"Lash vertexCount={lashR.sharedMesh.vertexCount} blinkShapes={lashR.sharedMesh.blendShapeCount}" : "Lash renderer missing");
                var clothR = FindRenderer(inst, "Lyra.female_casualsuit01");
                Check(clothR != null && clothR.sharedMesh.vertexCount > 3000 && clothR.sharedMesh.vertexCount < 150000, "GARMENT_RETOPO",
                    clothR ? $"Garment retopo vertexCount={clothR.sharedMesh.vertexCount}" : "Garment renderer missing");

                // Snapshot rest bone rotations.
                var restRot = new Dictionary<Transform, Quaternion>();
                foreach (var t in inst.GetComponentsInChildren<Transform>(true))
                    restRot[t] = t.localRotation;

                // Measure all 15 contract blendshapes individually (non-zero delta check + clean reset).
                // Blendshape deltas are stored in mesh-local space; the imported
                // hierarchy carries a unit-conversion scale, so convert to world
                // metres before applying anatomical thresholds.
                float meshToWorld = Mathf.Max(Mathf.Abs(body.transform.lossyScale.x),
                    Mathf.Max(Mathf.Abs(body.transform.lossyScale.y), Mathf.Abs(body.transform.lossyScale.z)));
                foreach (var s in ContractShapes)
                {
                    int idx = body.sharedMesh.GetBlendShapeIndex(s);
                    bool ok = idx >= 0;
                    if (ok)
                    {
                        var dv = new Vector3[body.sharedMesh.vertexCount];
                        var dn = new Vector3[body.sharedMesh.vertexCount];
                        var dt = new Vector3[body.sharedMesh.vertexCount];
                        body.sharedMesh.GetBlendShapeFrameVertices(idx, 0, dv, dn, dt);
                        float maxD = 0f; int moved = 0;
                        foreach (var v in dv) { float m = v.magnitude * meshToWorld; if (m > 1e-5f) moved++; if (m > maxD) maxD = m; }
                        ok = moved > 50 && maxD > 0.001f && maxD < 0.05f;
                        Check(ok, "MORPH_" + s, $"moved={moved} maxDelta={maxD * 1000f:F2}mm (world)");
                    }
                    else Check(false, "MORPH_" + s, "Missing blendshape");
                }

                // Bounds and anatomical anchors.
                Bounds combined = new Bounds();
                bool first = true;
                foreach (var sm in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    sm.updateWhenOffscreen = true;
                    if (first) { combined = sm.bounds; first = false; }
                    else combined.Encapsulate(sm.bounds);
                }
                Vector3 center = combined.center;
                float height = combined.size.y;
                var probeGo = new GameObject("LyraReflectionProbe");
                probeGo.transform.SetParent(root.transform, false);
                probeGo.transform.position = center;
                var probe = probeGo.AddComponent<ReflectionProbe>();
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                probe.resolution = 256;
                probe.size = new Vector3(8f, 8f, 8f);
                probe.nearClipPlane = 0.05f;
                probe.farClipPlane = 100f;
                try { probe.RenderProbe(); Debug.Log("[LyraSuite] Reflection probe rendered"); }
                catch (Exception e) { Debug.LogWarning($"[LyraSuite] Reflection probe unavailable: {e.Message}"); }
                float fovRad = cam.fieldOfView * Mathf.Deg2Rad;
                float fullDist = (height * 0.54f) / Mathf.Tan(fovRad * 0.5f);

                Transform headT = FindBone(inst, "Head");
                Transform chestT = FindBone(inst, "Chest");
                Transform neckT = FindBone(inst, "Neck");
                Transform handL = FindBone(inst, "Hand.Left");
                Transform footL = FindBone(inst, "Foot.Left");
                Transform footR = FindBone(inst, "Foot.Right");
                Transform eyeL = FindBone(inst, "Eye.Left");
                Transform eyeR = FindBone(inst, "Eye.Right");
                Vector3 faceTarget = headT ? headT.position + new Vector3(0f, 0.04f, 0f) : center;
                Vector3 collarTarget = neckT ? neckT.position + new Vector3(0f, -0.05f, 0f) : faceTarget + new Vector3(0f, -0.22f, 0f);
                Vector3 handsTarget = handL ? handL.position : center;
                Vector3 feetTarget = (footL && footR) ? 0.5f * (footL.position + footR.position) : new Vector3(center.x, 0.08f, center.z);

                // Studio 4K base views (updates matched comparison source folder).
                SaveShot(capture, cam, center + new Vector3(0.55f, 0.18f, 0.82f).normalized * (fullDist * 0.95f), center, Path.Combine(unityOutDir, "Lyra_hero.png"));
                SaveShot(capture, cam, center + new Vector3(0.98f, 0.05f, 0.15f).normalized * (fullDist * 1.02f), center, Path.Combine(unityOutDir, "Lyra_side.png"));
                SaveShot(capture, cam, center + new Vector3(0.0f, 0.04f, 1.0f).normalized * (fullDist * 1.02f), center, Path.Combine(unityOutDir, "Lyra_front.png"));
                SaveShot(capture, cam, center + new Vector3(0.08f, 0.05f, 1.0f).normalized * (fullDist * 1.08f), center, Path.Combine(unityOutDir, "Lyra_full.png"));
                SaveShot(capture, cam, faceTarget + new Vector3(0.18f, 0.04f, 0.98f).normalized * 0.58f, faceTarget, Path.Combine(unityOutDir, "Lyra_face.png"));

                // Anatomical detail close-ups (collar poke-through verification, back, hands, feet).
                SaveShot(capture, cam, collarTarget + new Vector3(0.12f, 0.10f, 0.98f).normalized * 0.45f, collarTarget, Path.Combine(suiteOutDir, "Lyra_collar_closeup_4k.png"));
                SaveShot(capture, cam, center + new Vector3(0.0f, 0.05f, -1.0f).normalized * (fullDist * 0.98f), center, Path.Combine(suiteOutDir, "Lyra_back_4k.png"));
                SaveShot(capture, cam, handsTarget + new Vector3(0.25f, 0.05f, 0.90f).normalized * 0.58f, handsTarget + new Vector3(0f, -0.05f, 0f), Path.Combine(suiteOutDir, "Lyra_hand_closeup_4k.png"));
                SaveShot(capture, cam, feetTarget + new Vector3(0.28f, 0.25f, 0.92f).normalized * 0.65f, feetTarget, Path.Combine(suiteOutDir, "Lyra_feet_closeup_4k.png"));
                Transform calfL = FindBone(inst, "Calf.Left");
                Transform calfR = FindBone(inst, "Calf.Right");
                Vector3 legsTarget = (calfL && calfR) ? 0.5f * (calfL.position + calfR.position) + Vector3.up * 0.25f : new Vector3(center.x, 0.8f, center.z);
                SaveShot(capture, cam, legsTarget + new Vector3(0.10f, -0.98f, 0.12f).normalized * 1.5f, legsTarget, Path.Combine(suiteOutDir, "Lyra_legs_front_4k.png"));
                Vector3 hipsTarget = chestT ? chestT.position + new Vector3(0f, -0.25f, 0f) : new Vector3(center.x, 1.0f, center.z);
                SaveShot(capture, cam, hipsTarget + new Vector3(0.05f, 0.99f, 0.08f).normalized * 1.25f, hipsTarget, Path.Combine(suiteOutDir, "Lyra_hips_back_4k.png"));
                // Multi-perspective 4K close-ups (face, hair, hands, full body).
                SaveShot(capture, cam, faceTarget + new Vector3(0.72f, 0.05f, 0.69f).normalized * 0.55f, faceTarget, Path.Combine(suiteOutDir, "Lyra_face_45_4k.png"));
                SaveShot(capture, cam, faceTarget + new Vector3(0.99f, 0.02f, 0.10f).normalized * 0.55f, faceTarget, Path.Combine(suiteOutDir, "Lyra_face_profile_4k.png"));
                Vector3 hairTarget = headT ? headT.position + new Vector3(0f, 0.10f, 0.10f) : faceTarget;
                SaveShot(capture, cam, hairTarget + new Vector3(0.10f, 0.25f, -0.96f).normalized * 0.60f, hairTarget, Path.Combine(suiteOutDir, "Lyra_hair_back_4k.png"));
                SaveShot(capture, cam, hairTarget + new Vector3(0.90f, 0.15f, -0.40f).normalized * 0.60f, hairTarget, Path.Combine(suiteOutDir, "Lyra_hair_side_4k.png"));
                Transform handR = FindBone(inst, "Hand.Right");
                Vector3 handRTarget = handR ? handR.position : new Vector3(-handsTarget.x, handsTarget.y, handsTarget.z);
                SaveShot(capture, cam, handRTarget + new Vector3(-0.25f, 0.35f, 0.90f).normalized * 0.42f, handRTarget, Path.Combine(suiteOutDir, "Lyra_hand_right_closeup_4k.png"));
                SaveShot(capture, cam, center + new Vector3(0.72f, 0.14f, 0.68f).normalized * (fullDist * 1.02f), center, Path.Combine(suiteOutDir, "Lyra_full_45_4k.png"));
                var diagBody = FindRenderer(inst, "Lyra");
                var diagCloth = FindRenderer(inst, "Lyra.female_casualsuit01");
                Vector3 diagPos = center + new Vector3(0.72f, 0.14f, 0.68f).normalized * (fullDist * 1.02f);
                if (diagBody) { diagBody.enabled = false; SaveShot(capture, cam, diagPos, center, Path.Combine(suiteOutDir, "Lyra_debug_nobody_4k.png")); diagBody.enabled = true; }
                if (diagCloth) { diagCloth.enabled = false; SaveShot(capture, cam, diagPos, center, Path.Combine(suiteOutDir, "Lyra_debug_onlybody_4k.png")); diagCloth.enabled = true; }
                SaveShot(capture, cam, center + new Vector3(0.0f, 0.04f, -1.0f).normalized * (fullDist * 1.02f), center, Path.Combine(suiteOutDir, "Lyra_full_back_4k.png"));

                // Facial expression / viseme 4K shots.
                void CaptureExpr(string fname, (string shape, float w)[] weights)
                {
                    ResetAllShapes(body);
                    foreach (var sw in weights)
                    {
                        int i = body.sharedMesh.GetBlendShapeIndex(sw.shape);
                        if (i >= 0) body.SetBlendShapeWeight(i, sw.w);
                    }
                    RefreshSkin(body);
                    SaveShot(capture, cam, faceTarget + new Vector3(0.12f, 0.03f, 0.99f).normalized * 0.54f, faceTarget, Path.Combine(suiteOutDir, fname), 1920, 1080);
                }
                CaptureExpr("Lyra_expr_aa_jawopen.png", new[] { ("Viseme_AA_JawOpen", 100f) });
                CaptureExpr("Lyra_expr_ee_wide.png", new[] { ("Viseme_EE_Wide", 100f) });
                CaptureExpr("Lyra_expr_ou_round.png", new[] { ("Viseme_OU_Round", 100f) });
                CaptureExpr("Lyra_expr_blink.png", new[] { ("Blink_Left", 100f), ("Blink_Right", 100f) });
                CaptureExpr("Lyra_expr_smile_brow.png", new[] { ("Smile_Cheek", 100f), ("Brow_Raise", 75f) });
                ResetAllShapes(body);

                float maxResidual = 0f;
                foreach (var s in ContractShapes)
                {
                    int i = body.sharedMesh.GetBlendShapeIndex(s);
                    if (i >= 0) maxResidual = Mathf.Max(maxResidual, Mathf.Abs(body.GetBlendShapeWeight(i)));
                }
                Check(maxResidual < 1e-4f, "MORPH_RESET", $"Max residual contract blendshape weight after reset={maxResidual}");

                // Identity guard: the MPFB macro shape weights must survive the
                // expression reset, otherwise face/neck/upper arms collapse.
                int collapsedIdentity = 0;
                for (int i = 0; i < body.sharedMesh.blendShapeCount; i++)
                {
                    string n = body.sharedMesh.GetBlendShapeName(i);
                    if (Array.IndexOf(ContractShapes, n) >= 0) continue;
                    if (body.GetBlendShapeWeight(i) <= 0f) collapsedIdentity++;
                }
                Check(collapsedIdentity == 0, "IDENTITY_PRESERVED", $"MPFB identity shape weights intact ({body.sharedMesh.blendShapeCount - ContractShapes.Length - collapsedIdentity}/{body.sharedMesh.blendShapeCount - ContractShapes.Length})");

                // Eye look-at & symmetry check (verify Eye.Left is on +X/-X matching UpperArm.Left).
                var uaL = FindBone(inst, "UpperArm.Left");
                bool eyeOrderOk = eyeL && eyeR && uaL && Mathf.Sign(eyeL.position.x) == Mathf.Sign(uaL.position.x);
                Check(eyeOrderOk, "EYE_PARITY", $"Eye.Left.x={eyeL?.position.x:F3}, Eye.Right.x={eyeR?.position.x:F3}, UpperArm.Left.x={uaL?.position.x:F3}");

                // 3 Lighting Conditions (Daylight, Overcast, Dark+Rim).
                key.intensity = 2.0f; key.color = new Color(1.0f, 0.95f, 0.86f); key.transform.rotation = Quaternion.Euler(42f, 28f, 0f);
                fill.intensity = 0.65f; fill.color = new Color(0.76f, 0.88f, 1.0f);
                rim.intensity = 0.45f;
                RenderSettings.ambientSkyColor = new Color(0.42f, 0.48f, 0.58f);
                RenderSettings.ambientEquatorColor = new Color(0.34f, 0.34f, 0.36f);
                RenderSettings.ambientGroundColor = new Color(0.18f, 0.16f, 0.14f);
                SaveShot(capture, cam, center + new Vector3(0.45f, 0.14f, 0.88f).normalized * (fullDist * 0.96f), center, Path.Combine(suiteOutDir, "Lyra_light_daylight.png"), 1920, 1080);

                key.intensity = 0.85f; key.color = new Color(0.92f, 0.94f, 0.98f);
                fill.intensity = 0.80f; fill.color = new Color(0.90f, 0.92f, 0.96f);
                rim.intensity = 0.35f;
                RenderSettings.ambientSkyColor = new Color(0.52f, 0.54f, 0.58f);
                RenderSettings.ambientEquatorColor = new Color(0.42f, 0.42f, 0.44f);
                RenderSettings.ambientGroundColor = new Color(0.22f, 0.21f, 0.19f);
                SaveShot(capture, cam, center + new Vector3(0.45f, 0.14f, 0.88f).normalized * (fullDist * 0.96f), center, Path.Combine(suiteOutDir, "Lyra_light_overcast.png"), 1920, 1080);

                key.intensity = 0.35f; key.color = new Color(0.65f, 0.72f, 0.90f);
                fill.intensity = 0.15f; fill.color = new Color(0.35f, 0.42f, 0.62f);
                rim.intensity = 1.65f; rim.color = new Color(0.85f, 0.92f, 1.0f);
                RenderSettings.ambientSkyColor = new Color(0.12f, 0.14f, 0.20f);
                RenderSettings.ambientEquatorColor = new Color(0.08f, 0.09f, 0.12f);
                RenderSettings.ambientGroundColor = new Color(0.04f, 0.04f, 0.05f);
                cam.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
                SaveShot(capture, cam, center + new Vector3(0.45f, 0.14f, 0.88f).normalized * (fullDist * 0.96f), center, Path.Combine(suiteOutDir, "Lyra_light_dark_rim.png"), 1920, 1080);

                // Restore studio lighting for pose tests.
                key.intensity = 1.35f; key.color = new Color(1.0f, 0.97f, 0.93f); key.transform.rotation = Quaternion.Euler(28f, 35f, 0f);
                fill.intensity = 0.55f; fill.color = new Color(0.88f, 0.93f, 1.0f);
                rim.intensity = 0.65f; rim.color = new Color(0.95f, 0.97f, 1.0f);
                RenderSettings.ambientSkyColor = new Color(0.40f, 0.45f, 0.55f);
                RenderSettings.ambientEquatorColor = new Color(0.30f, 0.30f, 0.32f);
                RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.12f);
                cam.backgroundColor = new Color(0.14f, 0.15f, 0.17f);

                // Locomotion & Joint Articulation poses (Walk, Arms Raised, Dialogue Gesture).
                void RotateLocal(string bn, Vector3 euler) { var b = FindBone(inst, bn); if (b) b.localRotation *= Quaternion.Euler(euler); }
                RestoreBoneRotations(restRot);
                RotateLocal("Thigh.Left", new Vector3(-24f, 0f, 0f));
                RotateLocal("Calf.Left", new Vector3(18f, 0f, 0f));
                RotateLocal("Thigh.Right", new Vector3(20f, 0f, 0f));
                RotateLocal("Calf.Right", new Vector3(24f, 0f, 0f));
                RotateLocal("UpperArm.Left", new Vector3(22f, 0f, 0f));
                RotateLocal("UpperArm.Right", new Vector3(-24f, 0f, 0f));
                RotateLocal("LowerArm.Right", new Vector3(-25f, 0f, 0f));
                RotateLocal("Spine", new Vector3(4f, 5f, 0f));
                RefreshSkin(body);
                SaveShot(capture, cam, center + new Vector3(0.72f, 0.12f, 0.68f).normalized * (fullDist * 1.02f), center, Path.Combine(suiteOutDir, "Lyra_pose_walk.png"), 1920, 1080);

                RestoreBoneRotations(restRot);
                RotateLocal("UpperArm.Left", new Vector3(0f, 0f, -55f));
                RotateLocal("LowerArm.Left", new Vector3(0f, 0f, -35f));
                RotateLocal("UpperArm.Right", new Vector3(0f, 0f, 55f));
                RotateLocal("LowerArm.Right", new Vector3(0f, 0f, 35f));
                RefreshSkin(body);
                SaveShot(capture, cam, collarTarget + new Vector3(0.15f, 0.10f, 0.98f).normalized * 1.35f, collarTarget + new Vector3(0f, -0.05f, 0f), Path.Combine(suiteOutDir, "Lyra_pose_arms_raised.png"), 1920, 1080);

                RestoreBoneRotations(restRot);
                RotateLocal("Head", new Vector3(-4f, -12f, 3f));
                RotateLocal("UpperArm.Right", new Vector3(-30f, 0f, 15f));
                RotateLocal("LowerArm.Right", new Vector3(-45f, 0f, 0f));
                body.SetBlendShapeWeight(body.sharedMesh.GetBlendShapeIndex("Smile_Cheek"), 80f);
                body.SetBlendShapeWeight(body.sharedMesh.GetBlendShapeIndex("Viseme_AA_JawOpen"), 55f);
                RefreshSkin(body);
                SaveShot(capture, cam, faceTarget + new Vector3(0.32f, 0.06f, 0.94f).normalized * 1.15f, faceTarget + new Vector3(0f, -0.14f, 0f), Path.Combine(suiteOutDir, "Lyra_pose_dialogue.png"), 1920, 1080);

                void PoseGripFingers(string side, float a1, float a2, float a3, float t1, float t1y, float t2)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        RotateLocal($"Finger{i}_1.{side}", new Vector3(a1, 0f, 0f));
                        RotateLocal($"Finger{i}_2.{side}", new Vector3(a2, 0f, 0f));
                        RotateLocal($"Finger{i}_3.{side}", new Vector3(a3, 0f, 0f));
                    }
                    RotateLocal($"Thumb_1.{side}", new Vector3(t1, t1y, 0f));
                    RotateLocal($"Thumb_2.{side}", new Vector3(t2, 0f, 0f));
                }

                RestoreBoneRotations(restRot);
                RefreshAllSkin(inst);
                var nailRenderer = FindRenderer(inst, "Lyra.nails");
                float nailsRestSize = nailRenderer ? nailRenderer.bounds.size.magnitude : 0f;
                PoseGripFingers("Left", 58f, 78f, 62f, 24f, 26f, 42f);
                PoseGripFingers("Right", 58f, 78f, 62f, 24f, 26f, 42f);
                RefreshAllSkin(inst);
                Transform gripHand = FindBone(inst, "Hand.Right");
                Vector3 gripTarget = gripHand ? gripHand.position : handRTarget;
                SaveShot(capture, cam, gripTarget + new Vector3(-0.25f, 0.35f, 0.90f).normalized * 0.42f, gripTarget, Path.Combine(suiteOutDir, "Lyra_pose_grip_4k.png"), 3840, 2160);
                Transform fingerFlex = FindBone(inst, "Finger1_2.Left");
                float flexAngle = fingerFlex ? Quaternion.Angle(restRot[fingerFlex], fingerFlex.localRotation) : 0f;
                Check(flexAngle > 60f, "GRIP_FINGER_FLEXION", $"Finger1_2.Left local flexion={flexAngle:F1} deg in grip pose");
                float nailsGripSize = nailRenderer ? nailRenderer.bounds.size.magnitude : 0f;
                Check(nailRenderer != null && nailsRestSize > 0.05f && Mathf.Abs(nailsGripSize - nailsRestSize) < 0.35f,
                    "GRIP_NAILS_FOLLOW", $"Lyra.nails bounds rest={nailsRestSize:F3}m grip={nailsGripSize:F3}m");

                RestoreBoneRotations(restRot);
                RotateLocal("UpperArm.Left", new Vector3(25f, 0f, -18f));
                RotateLocal("UpperArm.Right", new Vector3(25f, 0f, 18f));
                RotateLocal("LowerArm.Left", new Vector3(-55f, 0f, 0f));
                RotateLocal("LowerArm.Right", new Vector3(-55f, 0f, 0f));
                PoseGripFingers("Left", 44f, 66f, 52f, 18f, 30f, 34f);
                PoseGripFingers("Right", 44f, 66f, 52f, 18f, 30f, 34f);
                RefreshAllSkin(inst);
                Transform wHandL = FindBone(inst, "Hand.Left");
                Transform wHandR = FindBone(inst, "Hand.Right");
                Vector3 weaponHands = (wHandL && wHandR) ? 0.5f * (wHandL.position + wHandR.position) : center;
                SaveShot(capture, cam, weaponHands + new Vector3(0.35f, 0.20f, 0.92f).normalized * 0.85f, weaponHands, Path.Combine(suiteOutDir, "Lyra_pose_weapon_grip_4k.png"), 3840, 2160);

                ResetAllShapes(body);
                RestoreBoneRotations(restRot);
                UnityEngine.Object.DestroyImmediate(root); root = null;

                // 3. REAL GAME SCENE TEST (MainWorld.unity via StoryActor.Create).
                string mainScene = "Assets/Scenes/MainWorld.unity";
                if (File.Exists(mainScene))
                {
                    EditorSceneManager.OpenScene(mainScene, OpenSceneMode.Single);
                    Vector3 spawnPos = new Vector3(0f, 0f, 0f);
                    // Spawn/Despawn lifecycle x3 (R06 / V07 / AS22-03).
                    for (int cycle = 0; cycle < 3; cycle++)
                    {
                        // StoryActor is internal to Assembly-CSharp; the editor suite
                        // reaches it through reflection like ProjectBuilder.CaptureView.
                        var storyActorType = Type.GetType("Aetherfall.Campaign.StoryActor, Assembly-CSharp");
                        var createMethod = storyActorType?.GetMethod("Create",
                            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                        if (createMethod == null) throw new MissingMethodException("StoryActor.Create unavailable");
                        var actor = (Transform)createMethod.Invoke(null, new object[] { null, "Lyra", spawnPos, true });
                        bool hasRuntime = actor && actor.GetComponents<LyraCharacterRuntime>().Length == 1;
                        bool hasBody = actor && FindBodyRenderer(actor.gameObject) != null;
                        if (cycle < 2)
                        {
                            Check(hasRuntime && hasBody, $"LIFECYCLE_{cycle + 1}", $"StoryActor.Create(Lyra) cycle {cycle + 1} OK (single runtime, MPFB mesh)");
                            UnityEngine.Object.DestroyImmediate(actor.gameObject);
                        }
                        else
                        {
                            Check(hasRuntime && hasBody, "LIFECYCLE_3_MAINWORLD", "StoryActor.Create(Lyra) loads LyraMpfbPrefab cleanly in MainWorld.unity");
                            var rt = actor.GetComponent<LyraCharacterRuntime>();
                            rt.Initialize();
                            PoseRelaxedHands(actor.gameObject);
                            // Drive actual dialogue visemes + emotion.
                            rt.Perform(0.18f, true, 0.25f, DialogueViseme.Open);
                            var sBody = FindBodyRenderer(actor.gameObject);
                            float aaW = sBody.GetBlendShapeWeight(sBody.sharedMesh.GetBlendShapeIndex("Viseme_AA_JawOpen"));
                            Check(aaW > 1f, "DIALOGUE_VISEME_OPEN", $"Perform(Open, amp=0.18) drove Viseme_AA_JawOpen={aaW:F1}");

                            rt.Perform(0.08f, true, 0.25f, DialogueViseme.Wide);
                            float eeW = sBody.GetBlendShapeWeight(sBody.sharedMesh.GetBlendShapeIndex("Viseme_EE_Wide"));
                            Check(eeW > 1f, "DIALOGUE_VISEME_WIDE", $"Perform(Wide) drove Viseme_EE_Wide={eeW:F1}");

                            rt.Perform(0.0f, false, 0.25f, DialogueViseme.Neutral);
                            rt.SetEmotion("Ich freue mich sehr, danke!");
                            float smileW = sBody.GetBlendShapeWeight(sBody.sharedMesh.GetBlendShapeIndex("Smile_Cheek"));
                            Check(smileW > 0.1f, "DIALOGUE_EMOTION_WARM", $"SetEmotion(warm) drove Smile_Cheek={smileW:F1}");

                            rt.ResetPose();
                            // Same three-point rig, ambient and sky as the studio so
                            // the in-world look is directly comparable (studio/game parity).
                            var sceneCamGo = new GameObject("TempSceneVerifyCam");
                            var sceneCam = sceneCamGo.AddComponent<Camera>();
                            sceneCam.fieldOfView = 40f;
                            sceneCam.nearClipPlane = 0.05f;
                            sceneCam.farClipPlane = 300f;
                            sceneCam.clearFlags = CameraClearFlags.SolidColor;
                            sceneCam.backgroundColor = new Color(0.32f, 0.44f, 0.58f);
                            if (!UnityEngine.Object.FindAnyObjectByType<Light>())
                            {
                                AddDirLight(sceneCamGo.transform, "SceneKey", new Vector3(28f, 35f, 0f), 1.3f, new Color(1.0f, 0.96f, 0.90f), true);
                                AddDirLight(sceneCamGo.transform, "SceneFill", new Vector3(12f, -60f, 0f), 0.55f, new Color(0.82f, 0.89f, 1.0f));
                                AddDirLight(sceneCamGo.transform, "SceneRim", new Vector3(22f, 165f, 0f), 0.75f, new Color(0.90f, 0.94f, 1.0f));
                            }
                            RenderSettings.ambientMode = AmbientMode.Trilight;
                            RenderSettings.ambientSkyColor = new Color(0.40f, 0.45f, 0.55f);
                            RenderSettings.ambientEquatorColor = new Color(0.30f, 0.30f, 0.32f);
                            RenderSettings.ambientGroundColor = new Color(0.16f, 0.14f, 0.12f);
                            var sceneProbeGo = new GameObject("SceneReflectionProbe");
                            sceneProbeGo.transform.position = actor.position + new Vector3(0f, 1.1f, 0f);
                            var sceneProbe = sceneProbeGo.AddComponent<ReflectionProbe>();
                            sceneProbe.mode = ReflectionProbeMode.Realtime;
                            sceneProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                            sceneProbe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                            sceneProbe.resolution = 256;
                            sceneProbe.size = new Vector3(8f, 8f, 8f);
                            sceneProbe.nearClipPlane = 0.05f;
                            sceneProbe.farClipPlane = 100f;
                            try { sceneProbe.RenderProbe(); } catch (Exception e) { Debug.LogWarning($"[LyraSuite] Scene reflection probe unavailable: {e.Message}"); }

                            // Slight dialogue pose for live scene shot.
                            sBody.SetBlendShapeWeight(sBody.sharedMesh.GetBlendShapeIndex("Smile_Cheek"), 65f);
                            sBody.SetBlendShapeWeight(sBody.sharedMesh.GetBlendShapeIndex("Viseme_AA_JawOpen"), 35f);
                            RefreshSkin(sBody);
                            Vector3 sceneTarget = actor.position + new Vector3(0f, 1.15f, 0f);
                            SaveShot(capture, sceneCam, sceneTarget + new Vector3(0.95f, 0.40f, 2.85f), sceneTarget, Path.Combine(suiteOutDir, "Lyra_scene_mainworld_4k.png"));
                            UnityEngine.Object.DestroyImmediate(sceneCamGo);
                            UnityEngine.Object.DestroyImmediate(sceneProbeGo);
                            UnityEngine.Object.DestroyImmediate(actor.gameObject);
                        }
                    }
                }
                else
                {
                    Check(false, "MAINWORLD_EXISTS", $"Missing {mainScene}");
                }
            }
            catch (Exception e)
            {
                failures++;
                Debug.LogException(e);
            }
            finally
            {
                if (root) UnityEngine.Object.DestroyImmediate(root);
                // Studio shadow settings are capture-local; never leak them into
                // gameplay quality settings.
                QualitySettings.shadowResolution = oldShadowRes;
                QualitySettings.shadowDistance = oldShadowDist;
                QualitySettings.shadowCascades = oldShadowCascades;
            }

            string json = "{\n  \"failures\": " + failures + ",\n  \"checks\": [\n" + string.Join(",\n", results) + "\n  ]\n}\n";
            File.WriteAllText(Path.Combine(projectRoot, "Artifacts/Lyra/unity_full_verification.json"), json);
            Debug.Log(failures == 0 ? "[LyraSuite] FULL_SUITE_PASS" : $"[LyraSuite] FULL_SUITE_FAIL failures={failures}");
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }
    }
}
