using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Aetherfall.Core;
using Aetherfall.Campaign;
using WildlifePopulation = Aetherfall.Campaign.WildlifePopulation;
using SettlementLife = Aetherfall.Campaign.SettlementLife;
using Aetherfall.Audio;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace Aetherfall.Editor
{
    [InitializeOnLoad]
    public static class ProjectBuilder
    {
        private const string ScenePath = "Assets/Scenes/MainWorld.unity";
        private const string CaptureSessionKey = "Aetherfall.VisualCapturePending";
        private const string CompleteWorldSessionKey = "Aetherfall.CompleteWorldPreviewPending";
        private const string MeadowSessionKey = "Aetherfall.MeadowAcceptancePending";
        private const string CaptureEvidenceKey = "Aetherfall.VisualCaptureEvidence";
        private const string CapturePreflightKey = "Aetherfall.VisualCapturePreflightPassed";
        private const string CaptureFailuresKey = "Aetherfall.VisualCaptureFailures";
        private static bool capturePreflightPassed;
        private const int AndroidMinimumApi = 25;
        private const int Android17TargetApi = 37;
        private const int AndroidTestVersionCode = 3;
        private const string AndroidTestVersionName = "1.0.1";
        private const string AndroidAppCategory = "game";
        private const string AndroidJdkBlockedCertificatesSha256 =
            "2596bb6dda83c66d96c5a252d7b2ae1f24cc1ae3f1890223b4f3591a8d52bf10";
        private const string AndroidJdkCacertsSha256 =
            "dd739c984153ccdf85cd761486d197b06c257142bb3be199358c93a189379f4d";
        private static string VisualCaptureDirectory => Path.GetFullPath(
            Environment.GetEnvironmentVariable("AETHERFALL_CAPTURE_DIRECTORY") ?? "build/visual-verification");
        private static int captureFrames;
        private static int lastCaptureFrame = -1;
        private static bool awaitingScreenCapture;
        private static int screenCaptureFrames;
        private static bool awaitingNightCapture;
        private static int nightCaptureFrames;
        private static float nightCaptureStartedAt;
        private static float originalCapturePlayTime;
        private static readonly List<WorldCaptureEvidence> CaptureEvidence=new List<WorldCaptureEvidence>();
        private static readonly List<string> CaptureFailures=new List<string>();

        [Serializable]
        private sealed class WorldCaptureEvidence
        {
            public string file,fileSha256,renderPipeline,graphicsDevice;
            public Vector3 cameraPosition,target;
            public Vector3 mainLightDirection;
            public Quaternion cameraRotation;
            public Color mainLightColor;
            public float fieldOfView,wetness;
            public float referenceMaterialBlend;
            public float mainLightIntensity;
            public Vector4 wind;
            public int width,height;
        }

        [Serializable]
        private sealed class WorldCaptureEvidenceList
        {
            public List<WorldCaptureEvidence> entries=new List<WorldCaptureEvidence>();
        }

        [Serializable]
        private sealed class WorldMeshEvidence
        {
            public string sector,family,generator,objectName,meshName,meshSha256,rendererType,colliderType,lodProfile;
            public string materialMaps,captureReferences,g0,g1,g2,g3,g4,g5,g6;
            public int vertices,triangles;
            public bool rendererVisible,primitiveGeometry;
        }

        [Serializable]
        private sealed class WorldAssetManifest
        {
            public int schemaVersion=1;
            public string commit,unityVersion,renderPipeline,graphicsDevice,seedPolicy,overallStatus,reviewNote;
            public string g0,g1,g2,g3,g4,g5,g6;
            public List<string> captureFailures=new List<string>();
            public List<string> captureFiles=new List<string>();
            public List<WorldCaptureEvidence> captures=new List<WorldCaptureEvidence>();
            public List<WorldMeshEvidence> assets=new List<WorldMeshEvidence>();
            public List<WorldSectorEvidence> sectors=new List<WorldSectorEvidence>();
        }

        private sealed class TerrainMaterialBlendSnapshot
        {
            internal Renderer Renderer;
            internal Material Material;
            internal float Value;
            internal MaterialPropertyBlock Properties;
        }

        [Serializable]
        private sealed class WorldSectorEvidence
        {
            public string key,g0,g1,g2,g3,g4,g5,g6;
            public Vector2 center;
            public int rendererMeshes,visibleRenderers,vertices,triangles;
            public bool allShadersValid=true,allMeshesValid=true;
            public List<string> families=new List<string>();
            public List<string> captures=new List<string>();
        }

        static ProjectBuilder()
        {
            capturePreflightPassed=SessionState.GetBool(CapturePreflightKey,false);
            RestoreCaptureEvidence();
            string failures=SessionState.GetString(CaptureFailuresKey,string.Empty);
            if(!string.IsNullOrEmpty(failures))CaptureFailures.AddRange(failures.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries));
            EditorApplication.playModeStateChanged += PlayModeChanged;
        }

        private static void RestoreCaptureEvidence()
        {
            string json=SessionState.GetString(CaptureEvidenceKey,string.Empty);
            if(string.IsNullOrEmpty(json))return;
            try
            {
                WorldCaptureEvidenceList stored=JsonUtility.FromJson<WorldCaptureEvidenceList>(json);
                if(stored?.entries!=null)CaptureEvidence.AddRange(stored.entries);
            }
            catch(Exception exception)
            {
                Debug.LogWarning("Visual capture metadata could not be restored: "+exception.Message);
                CaptureEvidence.Clear();
            }
        }

        private static void PersistCaptureEvidence()
        {
            SessionState.SetString(CaptureEvidenceKey,JsonUtility.ToJson(
                new WorldCaptureEvidenceList{entries=CaptureEvidence}));
        }

        private static void RecordCaptureFailure(string failure)
        {
            if(string.IsNullOrWhiteSpace(failure))return;
            CaptureFailures.Add(failure);
            SessionState.SetString(CaptureFailuresKey,string.Join("\n",CaptureFailures));
            Debug.LogError("Visual acceptance item remains open: "+failure);
        }

        private static void CaptureOptional(Action action,string stage)
        {
            try{action();}
            catch(Exception exception){RecordCaptureFailure(stage+": "+exception.Message);}
        }

        private static List<TerrainMaterialBlendSnapshot> SetReferenceMaterialBlend(float value,bool snapshot)
        {
            Shader.SetGlobalFloat("_AetherfallReferenceMaterialBlend",value);
            var snapshots=new List<TerrainMaterialBlendSnapshot>();
            var properties=new MaterialPropertyBlock();
            int matched=0;
            foreach(Renderer renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if(!renderer||!renderer.sharedMaterial||!renderer.sharedMaterial.shader||
                   renderer.sharedMaterial.shader.name!="Aetherfall/GroundSurface"||
                   !renderer.sharedMaterial.HasProperty("_AetherfallReferenceMaterialBlend"))continue;
                Material material=renderer.sharedMaterial;
                var previousBlock=new MaterialPropertyBlock();
                renderer.GetPropertyBlock(previousBlock);
                if(snapshot)
                    snapshots.Add(new TerrainMaterialBlendSnapshot{Renderer=renderer,Material=material,
                        Value=material.GetFloat("_AetherfallReferenceMaterialBlend"),Properties=previousBlock});
                float previous=material.GetFloat("_AetherfallReferenceMaterialBlend");
                material.SetFloat("_AetherfallReferenceMaterialBlend",value);
                properties.Clear();
                renderer.GetPropertyBlock(properties);
                properties.SetFloat("_AetherfallReferenceMaterialBlend",value);
                renderer.SetPropertyBlock(properties);
                renderer.GetPropertyBlock(properties);
                Debug.Log($"GroundSurface material gate {material.name}: {previous:F1}->{material.GetFloat("_AetherfallReferenceMaterialBlend"):F1}; " +
                    $"renderer block={properties.GetFloat("_AetherfallReferenceMaterialBlend"):F1}.");
                matched++;
            }
            if(matched==0)throw new InvalidOperationException("No production GroundSurface renderers accept the reference material blend.");
            return snapshots;
        }

        private static void RestoreReferenceMaterialBlend(List<TerrainMaterialBlendSnapshot> snapshots,float previousValue)
        {
            if(snapshots!=null)
                foreach(TerrainMaterialBlendSnapshot snapshot in snapshots)
                {
                    if(snapshot.Material)snapshot.Material.SetFloat("_AetherfallReferenceMaterialBlend",snapshot.Value);
                    if(snapshot.Renderer)snapshot.Renderer.SetPropertyBlock(snapshot.Properties);
                }
            Shader.SetGlobalFloat("_AetherfallReferenceMaterialBlend",previousValue);
        }

        [MenuItem("Aetherfall/1. Generate Complete Playable Scene")]
        public static void CreateAndSaveScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Aetherfall",
                "MainWorld.unity durch die generierte Startszene ersetzen?", "Ersetzen", "Abbrechen")) return;
            GenerateScene();
        }

        private static void GenerateScene()
        {
            GroundProductionImporter.Prepare();
            Directory.CreateDirectory("Assets/Scenes");
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bootstrap = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            var serialized = new SerializedObject(bootstrap);
            serialized.FindProperty("primitiveMaterial").objectReferenceValue =
                AssetDatabase.GetBuiltinExtraResource<Material>("Default-Material.mat");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("MainWorld.unity konnte nicht gespeichert werden.");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
        }

        public static void BuildFromCI()
        {
            GroundProductionImporter.Prepare();
            VerifyAndroidJdkSecurity();
            TouchInputRegressionChecks.Run();
            DialogueVoice.ValidatePackagedVoices();
            foreach (string shaderName in new[] { "GroundSurface", "GroundRoad", "GroundClutter", "SurfaceWater", "WeatheredRock", "Vegetation", "RegionalSky" })
            {
                var shader = Resources.Load<Shader>(shaderName);
                if (!shader)
                    throw new InvalidOperationException($"Pflichtshader fehlt: {shaderName}");
                if (ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException($"Shader-Importfehler: {shaderName}");
            }
            // The one combined build must never reuse another branch's generated scene.
            GenerateScene();

            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            if (target != BuildTarget.Android)
                throw new InvalidOperationException($"Nicht unterstütztes Build-Ziel: {target}");

            string output = Path.Combine("build", target.ToString());
            Directory.CreateDirectory(output);
            string apkPath = Path.Combine(output, "ProjectAetherfall.apk");
            if (File.Exists(apkPath)) File.Delete(apkPath);
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)AndroidMinimumApi;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)Android17TargetApi;
            PlayerSettings.Android.appCategory = AndroidAppCategory;
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.Android.bundleVersionCode = AndroidTestVersionCode;
            PlayerSettings.bundleVersion = AndroidTestVersionName;
            if ((int)PlayerSettings.Android.minSdkVersion != AndroidMinimumApi)
                throw new InvalidOperationException($"Android-Mindest-API muss {AndroidMinimumApi} sein.");
            if ((int)PlayerSettings.Android.targetSdkVersion != Android17TargetApi)
                throw new InvalidOperationException($"Android-Ziel-API muss {Android17TargetApi} sein.");
            if (PlayerSettings.Android.appCategory != AndroidAppCategory)
                throw new InvalidOperationException("Android-App-Kategorie muss Game sein.");
            if (PlayerSettings.Android.forceInternetPermission)
                throw new InvalidOperationException("Android-Build darf INTERNET nicht erzwingen.");
            if (PlayerSettings.Android.bundleVersionCode != AndroidTestVersionCode ||
                PlayerSettings.bundleVersion != AndroidTestVersionName)
                throw new InvalidOperationException("Android-Testbuild muss die Updateversion 1.0.1 (versionCode 3) verwenden.");
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = apkPath,
                target = target,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build für {target} fehlgeschlagen: {report.summary.result}");
            if (!File.Exists(apkPath) || new FileInfo(apkPath).Length == 0)
                throw new IOException("Build meldet Erfolg, aber APK fehlt oder ist leer.");
        }

        public static void VerifyAndroidJdkSecurity()
        {
            string jdkRoot = AndroidExternalToolsSettings.jdkRootPath;
            if (string.IsNullOrWhiteSpace(jdkRoot))
                throw new InvalidOperationException("Unity hat keinen Android-JDK-Pfad für den Build konfiguriert.");
            jdkRoot = Path.GetFullPath(jdkRoot);
            string releasePath = Path.Combine(jdkRoot, "release");
            string javaPath = Path.Combine(jdkRoot, "bin", "java");
            string securityPath = Path.Combine(jdkRoot, "lib", "security");
            string blockedCertificatesPath = Path.Combine(securityPath, "blocked.certs");
            string cacertsPath = Path.Combine(securityPath, "cacerts");
            if (!File.Exists(releasePath) || !File.Exists(javaPath) ||
                !File.Exists(blockedCertificatesPath) || !File.Exists(cacertsPath))
                throw new InvalidOperationException("Konfigurierter Android-JDK ist unvollständig; Build abgebrochen.");

            string release = File.ReadAllText(releasePath);
            if (!release.Contains("IMPLEMENTOR=\"Eclipse Adoptium\"") ||
                !release.Contains("JAVA_VERSION=\"17.0.21.1\""))
                throw new InvalidOperationException("Android-JDK-Version/Implementierung ist nicht für CVE-2026-114820 geprüft.");

            var startInfo = new System.Diagnostics.ProcessStartInfo(javaPath, "-version")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };
            string javaVersion;
            int javaExitCode;
            using (var process = new System.Diagnostics.Process { StartInfo = startInfo })
            {
                if (!process.Start()) throw new IOException("Android-JDK-Version konnte nicht geprüft werden.");
                javaVersion = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
                process.WaitForExit();
                javaExitCode = process.ExitCode;
            }
            if (javaExitCode != 0 || !javaVersion.Contains("17.0.21.1+2"))
                throw new InvalidOperationException("Android-JDK-Buildversion entspricht nicht Temurin 17.0.21.1+2.");
            if (FileSha256(blockedCertificatesPath) != AndroidJdkBlockedCertificatesSha256 ||
                FileSha256(cacertsPath) != AndroidJdkCacertsSha256)
                throw new InvalidOperationException("Android-JDK-Sperrliste/Truststore weicht vom geprüften Stand für CVE-2026-114820 ab.");

            Debug.Log("Android-JDK verifiziert: Temurin 17.0.21.1+2 und geprüfte CVE-2026-114820-Truststore-Dateien.");
        }

        private static string FileSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        [MenuItem("Aetherfall/4. Capture meadow acceptance views")]
        public static void CaptureMeadowAcceptance()
        {
            SessionState.SetBool(MeadowSessionKey,false);
            SessionState.SetBool(CompleteWorldSessionKey,false);
            SessionState.SetBool(CaptureSessionKey,false);
            string dir=Path.GetDirectoryName(MeadowAcceptanceDirectory);
            if(!string.IsNullOrEmpty(dir))Directory.CreateDirectory(dir);
            CaptureEvidence.Clear();CaptureFailures.Clear();
            SessionState.SetString(CaptureEvidenceKey,string.Empty);
            SessionState.SetString(CaptureFailuresKey,string.Empty);
            SessionState.SetBool(CapturePreflightKey,false);
            GenerateScene();
            WorldSurfaceRegressionChecks.Run();
            VerifyCaptureShaders();
            capturePreflightPassed=true;
            SessionState.SetBool(CapturePreflightKey,true);
            SessionState.SetBool(MeadowSessionKey,true);
            SessionState.SetBool(CaptureSessionKey,true);
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        private static string MeadowAcceptanceDirectory => Path.GetFullPath(
            Environment.GetEnvironmentVariable("AETHERFALL_MEADOW_OUTPUT") ??
            Path.Combine("Artifacts","MeadowAcceptance","final"));

        // A separate world-only gate deliberately avoids dependency on the unrelated
        // character/weapon close-up acceptance sequence. It still boots real MainWorld.
        [MenuItem("Aetherfall/3. Build and verify complete world preview")]
        public static void CaptureCompleteWorld()
        {
            SessionState.SetBool(CompleteWorldSessionKey,false);
            SessionState.SetBool(CaptureSessionKey,false);
            Directory.CreateDirectory(VisualCaptureDirectory);
            string successPath=Path.Combine(VisualCaptureDirectory,"complete-world-preview.json");
            if(File.Exists(successPath))File.Delete(successPath);
            CaptureEvidence.Clear();CaptureFailures.Clear();
            SessionState.SetString(CaptureEvidenceKey,string.Empty);
            SessionState.SetString(CaptureFailuresKey,string.Empty);
            SessionState.SetBool(CapturePreflightKey,false);
            GenerateScene();
            WorldSurfaceRegressionChecks.Run();
            VerifyCaptureShaders();
            capturePreflightPassed=true;
            SessionState.SetBool(CapturePreflightKey,true);
            SessionState.SetBool(CompleteWorldSessionKey,true);
            SessionState.SetBool(CaptureSessionKey,true);
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        [MenuItem("Aetherfall/2. Capture rendered gameplay views")]
        public static void CaptureGameplayViews()
        {
            SessionState.SetBool(CompleteWorldSessionKey,false);
            GroundProductionImporter.Prepare();
            if (!File.Exists(ScenePath)) throw new FileNotFoundException("Die Startszene fehlt.", ScenePath);
            CaptureEvidence.Clear();
            CaptureFailures.Clear();
            SessionState.SetBool(CapturePreflightKey,false);
            SessionState.SetString(CaptureEvidenceKey,string.Empty);
            WorldSurfaceRegressionChecks.Run();
            VerifyCaptureShaders();
            capturePreflightPassed=true;
            SessionState.SetBool(CapturePreflightKey,true);
            SessionState.SetBool(CaptureSessionKey, true);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        private static void VerifyCaptureShaders()
        {
            foreach(string name in new[]{"GroundSurface","GroundRoad","GroundClutter","SurfaceWater","WeatheredRock","Vegetation","RegionalSky"})
            {
                Shader shader=Resources.Load<Shader>(name);
                if(!shader||ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException("Visual capture shader failed validation: "+name);
            }
        }

        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(CaptureSessionKey, false))
            {
                captureFrames = 0;
                lastCaptureFrame = -1;
                awaitingScreenCapture = false;
                awaitingNightCapture = false;
                EditorApplication.update += CaptureGameplayFrame;
            }
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update -= CaptureGameplayFrame;
            }
        }

        private static void CaptureGameplayFrame()
        {
            try
            {
                CaptureGameplayFrameCore();
            }
            catch(Exception exception)
            {
                EditorApplication.update-=CaptureGameplayFrame;
                SessionState.SetBool(CaptureSessionKey,false);
                SessionState.SetBool(CompleteWorldSessionKey,false);
                SessionState.SetBool(MeadowSessionKey,false);
                Debug.LogException(exception);
                EditorApplication.Exit(11);
            }
        }

        private static void CaptureGameplayFrameCore()
        {
            if (!EditorApplication.isPlaying || Time.frameCount == lastCaptureFrame) return;
            lastCaptureFrame = Time.frameCount;
            if (awaitingNightCapture)
            {
                CaptureNightGameplayView();
                return;
            }
            if (awaitingScreenCapture)
            {
                if (++screenCaptureFrames < 6) return;
                string completedScreenPath = Path.Combine(VisualCaptureDirectory, "gameplay-hud.png");
                SessionState.SetBool(CaptureSessionKey, false);
                if (!File.Exists(completedScreenPath) || new FileInfo(completedScreenPath).Length < 1024)
                {
                    if (Application.isBatchMode)
                    {
                        Debug.LogWarning("ScreenCapture is unavailable in batch mode; the RenderTexture gameplay views were captured, but HUD pixels remain unverified.");
                        BeginNightGameplayCapture();
                        return;
                    }
                    Debug.LogError("Gameplay-HUD-Aufnahme fehlt oder ist leer: " + completedScreenPath);
                    EditorApplication.Exit(4);
                    return;
                }
                Debug.Log("Full gameplay frame with HUD saved to " + completedScreenPath);
                BeginNightGameplayCapture();
                return;
            }
            if (++captureFrames < 24) return;

            Camera camera = Camera.main;
            GameManager game = GameManager.Instance;
            if (!camera || !game)
            {
                if (captureFrames < 240) return;
                SessionState.SetBool(CaptureSessionKey, false);
                Debug.LogError("Gameplay-Capture fehlgeschlagen: Kamera oder Spielzustand fehlt.");
                EditorApplication.Exit(2);
                return;
            }

            foreach(string shaderName in new[]{"GroundSurface","GroundRoad","GroundClutter","SurfaceWater","WeatheredRock","Vegetation","RegionalSky"})
            {
                Shader shader=Resources.Load<Shader>(shaderName);
                if(shader&& !ShaderUtil.ShaderHasError(shader))continue;
                SessionState.SetBool(CaptureSessionKey,false);
                Debug.LogError($"Gameplay-capture blocked by shader import error: {shaderName}.");
                EditorApplication.Exit(9);
                return;
            }

            if(SessionState.GetBool(MeadowSessionKey,false))
            {
                CaptureMeadowAcceptanceCore(camera);
                return;
            }
            if(SessionState.GetBool(CompleteWorldSessionKey,false))
            {
                CaptureCompleteWorldCore(camera);
                return;
            }

            Vector3 noonSun=DynamicWeatherAndZones.SolarDirection(12f);
            Vector3 midnightSun=DynamicWeatherAndZones.SolarDirection(0f);
            float quarterElapsed=1440f*29.53f*.25f;
            float newMoonElapsed=1440f*29.53f*.5f;
            Vector3 fullMoonDirection=DynamicWeatherAndZones.LunarDirection(0f,12f);
            Vector3 quarterMoonDirection=DynamicWeatherAndZones.LunarDirection(quarterElapsed,12f);
            Vector3 newMoonDirection=DynamicWeatherAndZones.LunarDirection(newMoonElapsed,12f);
            float fullMoonAlignment=Vector3.Dot(noonSun,fullMoonDirection);
            float quarterMoonAlignment=Vector3.Dot(noonSun,quarterMoonDirection);
            float newMoonAlignment=Vector3.Dot(noonSun,newMoonDirection);
            float fullMoon=DynamicWeatherAndZones.LunarIllumination(0f);
            float quarterMoon=DynamicWeatherAndZones.LunarIllumination(quarterElapsed);
            float newMoon=DynamicWeatherAndZones.LunarIllumination(newMoonElapsed);
            if(noonSun.y<.9f||midnightSun.y>-.9f||fullMoon<.99f||Mathf.Abs(quarterMoon-.5f)>.01f||newMoon>.01f||
                fullMoonAlignment>-.99f||Mathf.Abs(quarterMoonAlignment)>.02f||newMoonAlignment<.99f)
            {
                SessionState.SetBool(CaptureSessionKey,false);
                Debug.LogError($"Celestial cycle validation failed: noon={noonSun}, midnight={midnightSun}, " +
                    $"phase alignment={fullMoonAlignment:F3}/{quarterMoonAlignment:F3}/{newMoonAlignment:F3}, " +
                    $"illumination={fullMoon:F3}/{quarterMoon:F3}/{newMoon:F3}.");
                EditorApplication.Exit(6);
                return;
            }
            Debug.Log($"Celestial cycle validated: solar elevations {noonSun.y:F3}/{midnightSun.y:F3}; " +
                $"full/quarter/new moon alignment {fullMoonAlignment:F3}/{quarterMoonAlignment:F3}/{newMoonAlignment:F3}.");

            game.ContinueCampaign();
            var menu = UnityEngine.Object.FindObjectOfType<Aetherfall.UI.MainMenuAndPauseUI>();
            if (menu) menu.OpenMenu(false);
            Physics.SyncTransforms();

            Gamepad verificationPad = InputSystem.AddDevice<Gamepad>();
            InputSystem.QueueStateEvent(verificationPad, new GamepadState());
            InputSystem.Update();
            bool controllerConnected = GameInput.Current && GameInput.Current.ControllerConnected;
            InputSystem.RemoveDevice(verificationPad);
            bool controllerDisconnected = GameInput.Current && !GameInput.Current.ControllerConnected;
            if (!controllerConnected || !controllerDisconnected)
            {
                SessionState.SetBool(CaptureSessionKey, false);
                Debug.LogError($"Controller hot-plug check failed: connected={controllerConnected}, disconnected={controllerDisconnected}.");
                EditorApplication.Exit(5);
                return;
            }
            Debug.Log("Virtual Gamepad hot-plug check passed; controller presence and removal were detected.");
            if (menu) menu.OpenMenu(false);

            GameObject buggy = GameObject.Find("AllTerrainBuggy");
            Transform chassis = buggy ? buggy.transform.Find("Karosserie") : null;
            Transform tire = buggy ? buggy.transform.Find("Rad") : null;
            if (!chassis || chassis.GetComponent<MeshFilter>().sharedMesh.vertexCount < 40 ||
                !tire || tire.GetComponent<MeshFilter>().sharedMesh.vertexCount < 500)
            {
                SessionState.SetBool(CaptureSessionKey, false);
                Debug.LogError("Gameplay-Capture abgebrochen: das geformte Buggy-Mesh fehlt.");
                EditorApplication.Exit(3);
                return;
            }
            GameObject guard = GameObject.Find("Synthetischer Wächter");
            Transform torso = guard ? guard.transform.Find("Torso") : null;
            Transform helmet = guard ? guard.transform.Find("Kopf") : null;
            Transform limb = guard ? guard.transform.Find("Arm") : null;
            Transform chestPlate = guard ? guard.transform.Find("Brustplatte") : null;
            Mesh torsoMesh = torso ? torso.GetComponent<MeshFilter>().sharedMesh : null;
            Mesh helmetMesh = helmet ? helmet.GetComponent<MeshFilter>().sharedMesh : null;
            Mesh limbMesh = limb ? limb.GetComponent<MeshFilter>().sharedMesh : null;
            Mesh chestMesh=chestPlate?chestPlate.GetComponent<MeshFilter>().sharedMesh:null;
            if (!torsoMesh || torsoMesh.name != "Articulated armored torso" ||
                !helmetMesh || helmetMesh.name != "Faceted synthetic helmet" ||
                !limbMesh || limbMesh.name != "Segmented armored limb"||
                !chestMesh || chestMesh.name!="Layered synthetic-guardian chest armor"||chestMesh.vertexCount<300)
            {
                SessionState.SetBool(CaptureSessionKey, false);
                string details = $"root={(guard ? guard.name : "missing")}, children={(guard ? guard.transform.childCount : 0)}, " +
                    $"torso={(torsoMesh ? torsoMesh.name + "(" + torsoMesh.vertexCount + ")" : "missing")}, " +
                    $"helmet={(helmetMesh ? helmetMesh.name + "(" + helmetMesh.vertexCount + ")" : "missing")}, " +
                    $"limb={(limbMesh ? limbMesh.name + "(" + limbMesh.vertexCount + ")" : "missing")}, " +
                    $"chest={(chestMesh ? chestMesh.name + "(" + chestMesh.vertexCount + ")" : "missing")}";
                Debug.LogError("Gameplay-Capture: humanoid mesh validation failed: " + details);
                EditorApplication.Exit(3);
                return;
            }
            Debug.Log("Generated buggy and synthetic-guardian meshes validated in the live scene.");

            Transform firingHand = camera.transform.Find("PlayerViewmodelRig/ModularRifleMesh/RightArmViewmodel");
            if (!firingHand || firingHand.GetComponentsInChildren<Renderer>(true).Length < 12)
            {
                SessionState.SetBool(CaptureSessionKey, false);
                Debug.LogError("Gameplay-Capture: the articulated rifle hand and forearm are missing or incomplete.");
                EditorApplication.Exit(3);
                return;
            }
            Debug.Log("Generated articulated rifle hand and armored forearm validated in the live camera viewmodel.");

            string output = VisualCaptureDirectory;
            Directory.CreateDirectory(output);
            Vector3 firstPersonPosition = camera.transform.position;
            Vector3 firstPersonTarget = firstPersonPosition + camera.transform.forward * 5f;
            CaptureView(camera, firstPersonPosition, firstPersonTarget, Path.Combine(output, "first-person-viewmodel.png"));
            CaptureWeaponStyleViews(camera,output,firstPersonPosition,firstPersonTarget);
            CaptureStoryActorHand(camera,output);
            CaptureStoryActorExpressionView();
            GameObject wreck=GameObject.Find("Wrackfeld Shuttle");
            int wreckVisuals=0;
            bool wreckCollisionless=true;
            if(wreck)
            {
                foreach(Transform child in wreck.GetComponentsInChildren<Transform>(true))
                {
                    if(!child.name.StartsWith("Wrack_"))continue;
                    wreckVisuals++;
                    Collider collider=child.GetComponent<Collider>();
                    if(collider&&collider.enabled)wreckCollisionless=false;
                }
            }
            Transform landingGear=wreck?wreck.transform.Find("Wrack_Fahrwerksstrebe_Links"):null;
            Renderer landingGearRenderer=landingGear?landingGear.GetComponent<Renderer>():null;
            float gearGroundGap=float.PositiveInfinity;
            bool gearGrounded=false;
            if(landingGearRenderer&&Physics.Raycast(landingGearRenderer.bounds.center+Vector3.up*2f,Vector3.down,
                out RaycastHit ground,4f,~0,QueryTriggerInteraction.Ignore))
            {
                gearGroundGap=landingGearRenderer.bounds.min.y-ground.point.y;
                gearGrounded=gearGroundGap>=-.15f&&gearGroundGap<=.35f;
            }
            Vector3 wreckTarget=wreck?wreck.transform.position+new Vector3(0f,2.4f,-19f):Vector3.zero;
            float wreckFacing=wreck?Vector3.Dot(camera.transform.forward,(wreckTarget-firstPersonPosition).normalized):-1f;
            if(!wreck||wreckVisuals<12||!wreckCollisionless||!gearGrounded||wreckFacing<.85f)
            {
                SessionState.SetBool(CaptureSessionKey,false);
                Debug.LogError($"Wreck-start capture validation failed: found={wreckVisuals}, collisionless={wreckCollisionless}, " +
                    $"gearGrounded={gearGrounded}, gearGap={gearGroundGap:F3}, facing={wreckFacing:F3}.");
                EditorApplication.Exit(10);
                return;
            }
            CaptureView(camera,firstPersonPosition,wreckTarget,Path.Combine(output,"wreck-start.png"));
            Debug.Log($"Wreck start validated and captured: {wreckVisuals} collision-free visual parts; " +
                $"gear-to-ground gap={gearGroundGap:F3} m; facing={wreckFacing:F3}.");
            GameObject meadow=GameObject.Find("Wiesenabschnitt");
            MeshFilter meadowMesh=meadow?meadow.GetComponent<MeshFilter>():null;
            Renderer meadowRenderer=meadow?meadow.GetComponent<Renderer>():null;
            if(meadowMesh&&meadowMesh.sharedMesh&&meadowRenderer)
            {
                Bounds meadowBounds=meadowRenderer.bounds;
                Vector3 meadowTarget=meadowBounds.center;
                CaptureView(camera,meadowTarget+new Vector3(2f,1.3f,-3f),meadowTarget,
                    Path.Combine(output,"meadow-closeup.png"));
                Debug.Log($"Regional meadow mesh captured: vertices={meadowMesh.sharedMesh.vertexCount}.");
            }
            else CaptureDenseMeadowPreview(camera,output);
            var liveWeather=UnityEngine.Object.FindObjectOfType<DynamicWeatherAndZones>();
            if(!liveWeather)throw new InvalidOperationException("The MainWorld weather service is missing.");
            liveWeather.VerifyPrecipitationEmitters();
            Debug.Log("Live weather emitter configuration: separate bounded rain and aerosol systems.");
            if(!WildLandscapeStreamer.Instance)throw new InvalidOperationException("Wildland streaming is missing from MainWorld.");
            WildLandscapeStreamer.Instance.VerifyRoundTrip();
            if(!SettlementLife.Instance)throw new InvalidOperationException("The MainWorld civilian population is missing.");
            SettlementLife.Instance.VerifyCourtyardRoutes();
            foreach(bool social in new[]{false,true})
            {
                using var civic=SettlementLife.Instance.PrepareCourtyardReference(social,out var civicTarget,out var civicCamera);
                CaptureViewWithoutViewmodel(camera,civicCamera,civicTarget,
                    Path.Combine(output,social?"settlement-social-reference-4k.png":"settlement-workplace-reference-4k.png"),
                    includeCulledWorld:true,width:3840,height:2160);
            }

            using var wildReferences=WildLandscapeStreamer.Instance.PrepareCaptureReferences();
            CaptureProceduralTreePreview(camera,output);
            CaptureFacadeCloseup(camera,output);
            CaptureOptional(()=>CaptureReferenceFensterhaus(camera,output),"Fensterhaus reference");
            CaptureWeatherMaterialComparison(camera,firstPersonPosition,firstPersonTarget,output);
            CaptureWaterMaterialComparison(camera,output);
            CaptureRockWeatherComparison(camera,output);
            CaptureRoadWeatherComparison(camera,output);
            CaptureOptional(()=>CaptureTerrainReferenceSector(camera,output),"240 m terrain reference");
            CaptureGroundMaterialViews(camera,output);
            CaptureOptional(()=>CaptureWildlifeReference(camera,output),"integrated deer habitat");
            guard.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            CaptureView(camera, new Vector3(8f, 4f, -21f), new Vector3(10f, 1.4f, -10f), Path.Combine(output, "buggy-closeup.png"));
            CaptureView(camera, new Vector3(-5f, 9f, -34f), new Vector3(0f, 3f, 0f), Path.Combine(output, "sector-landscape.png"));
            CaptureTerrainRelief(camera,output);
            CaptureWildRockOutcrops(camera,output);
            CaptureWildUndergrowth(camera,output);
            CaptureRegionalDetails(camera,output);
            CaptureView(camera, new Vector3(20f, 2.4f, 4f), new Vector3(25f, 1.5f, 20f), Path.Combine(output, "synthetic-guardian.png"));
            Vector3 guardTarget = guard.transform.position + Vector3.up * .05f;
            Vector3 guardCamera = guardTarget + Vector3.forward * 4.5f + Vector3.up * .75f;
            CaptureView(camera, guardCamera, guardTarget + Vector3.up * .75f, Path.Combine(output, "synthetic-guardian-closeup.png"));
            Transform viewmodelRig=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodelRig&&viewmodelRig.gameObject.activeSelf;
            try
            {
                if(viewmodelRig)viewmodelRig.gameObject.SetActive(false);
                Vector3 chestTarget=chestPlate.position+Vector3.forward*.03f;
                CaptureView(camera,chestTarget+Vector3.forward*2.1f+Vector3.up*.35f,chestTarget,
                    Path.Combine(output,"guardian-chest-closeup.png"));
            }
            finally
            {
                if(viewmodelRig)viewmodelRig.gameObject.SetActive(viewmodelWasActive);
            }
            string screenPath = Path.Combine(output, "gameplay-hud.png");
            if (File.Exists(screenPath)) File.Delete(screenPath);
            Screen.SetResolution(1280, 720, false);
            ScreenCapture.CaptureScreenshot(screenPath);
            awaitingScreenCapture = true;
            screenCaptureFrames = 0;
        }

        private static void BeginNightGameplayCapture()
        {
            GameManager game=GameManager.Instance;
            if(!game||game.CurrentSave==null)
            {
                SessionState.SetBool(CaptureSessionKey,false);
                Debug.LogError("Night-sky capture cannot temporarily set the campaign clock.");
                EditorApplication.Exit(7);
                return;
            }
            originalCapturePlayTime=game.CurrentSave.playTimeSeconds;
            game.CurrentSave.playTimeSeconds=Mathf.Floor(originalCapturePlayTime/1440f)*1440f+960f;
            nightCaptureFrames=0;
            nightCaptureStartedAt=Time.unscaledTime;
            awaitingNightCapture=true;
            Debug.Log("Capturing the real gameplay sky at midnight; saved campaign time will be restored afterward.");
        }

        private static void CaptureNightGameplayView()
        {
            if(++nightCaptureFrames<180||Time.unscaledTime-nightCaptureStartedAt<5f)return;
            bool captured=false;
            try
            {
                Camera camera=Camera.main;
                if(!camera)throw new InvalidOperationException("Night-sky capture lost the gameplay camera.");
                Vector3 position=camera.transform.position;
                GameManager game=GameManager.Instance;
                float elapsed=game&&game.CurrentSave!=null?game.CurrentSave.playTimeSeconds:0f;
                float hour=DynamicWeatherAndZones.WorldHour;
                float daylight=Mathf.Clamp01((Mathf.Sin((hour-6f)*Mathf.PI/12f)+.13f)*1.45f);
                float phase=DynamicWeatherAndZones.LunarIllumination(elapsed);
                Color actualAmbient=RenderSettings.ambientLight;
                Color targetAmbient=Color.Lerp(new Color(.035f,.045f,.075f),new Color(.11f,.14f,.22f),phase);
                float ambientError=Mathf.Max(Mathf.Abs(actualAmbient.r-targetAmbient.r),
                    Mathf.Max(Mathf.Abs(actualAmbient.g-targetAmbient.g),Mathf.Abs(actualAmbient.b-targetAmbient.b)));
                if(daylight>.01f||ambientError>.06f)
                    throw new InvalidOperationException($"Night lighting did not settle: hour={hour:F3}, daylight={daylight:F3}, ambient={actualAmbient}, target={targetAmbient}.");
                Debug.Log($"Night lighting settled: hour={hour:F3}, daylight={daylight:F3}, ambient error={ambientError:F3}.");
                Vector3 moonDirection=DynamicWeatherAndZones.LunarDirection(elapsed,hour);
                Vector3 moonViewUp=Vector3.ProjectOnPlane(Vector3.up,moonDirection).normalized;
                Material skybox=RenderSettings.skybox;
                string skyShader=skybox?skybox.shader.name:"missing";
                Vector4 renderedMoonDirection=skybox&&skybox.HasProperty("_MoonDirection")?skybox.GetVector("_MoonDirection"):Vector4.zero;
                float renderedMoonPhase=skybox&&skybox.HasProperty("_MoonPhase")?skybox.GetFloat("_MoonPhase"):-1f;
                float previousCloudCover=skybox&&skybox.HasProperty("_CloudCover")?skybox.GetFloat("_CloudCover"):-1f;
                Debug.Log($"Night sky runtime input: shader={skyShader}, direction={renderedMoonDirection}, " +
                    $"phase={renderedMoonPhase:F3}, cloud cover={previousCloudCover:F3}, ambient={RenderSettings.ambientLight}.");
                Vector3 worldTarget=position+camera.transform.forward*5f;
                string output=VisualCaptureDirectory;
                CaptureView(camera,position,worldTarget,Path.Combine(output,"night-world.png"));
                var skyCaptureObject=new GameObject("Temporary moon sky capture");
                try
                {
                    Camera skyCamera=skyCaptureObject.AddComponent<Camera>();
                    skyCamera.CopyFrom(camera);
                    skyCamera.clearFlags=CameraClearFlags.Skybox;
                    skyCamera.cullingMask=0;
                    CaptureView(skyCamera,position,position+moonDirection*5f,
                        Path.Combine(output,"night-sky-live-weather.png"),moonViewUp);
                    if(previousCloudCover>=0f)skybox.SetFloat("_CloudCover",0f);
                    CaptureView(skyCamera,position,position+moonDirection*5f,
                        Path.Combine(output,"night-sky.png"),moonViewUp);
                }
                finally
                {
                    if(previousCloudCover>=0f&&skybox)skybox.SetFloat("_CloudCover",previousCloudCover);
                    UnityEngine.Object.DestroyImmediate(skyCaptureObject);
                }
                captured=true;
            }
            catch(Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                GameManager game=GameManager.Instance;
                if(game&&game.CurrentSave!=null)game.CurrentSave.playTimeSeconds=originalCapturePlayTime;
                awaitingNightCapture=false;
                SessionState.SetBool(CaptureSessionKey,false);
            }
            if(captured)
            {
                Debug.Log("Night sky captured after live clock, moon phase and lighting updates.");
                WriteWorldAssetManifestSector(VisualCaptureDirectory);
            }
            EditorApplication.Exit(captured?0:8);
        }

        private static void CaptureWeatherMaterialComparison(Camera camera,Vector3 position,Vector3 target,string output)
        {
            const string property="_AetherfallWeatherWetness";
            float previous=Shader.GetGlobalFloat(property);
            try
            {
                Shader.SetGlobalFloat(property,0f);
                CaptureView(camera,position,target,Path.Combine(output,"ground-weather-dry.png"));
                Shader.SetGlobalFloat(property,1f);
                CaptureView(camera,position,target,Path.Combine(output,"ground-weather-wet.png"));
            }
            finally
            {
                Shader.SetGlobalFloat(property,previous);
            }
            Debug.Log("Dry/wet terrain material comparison captured; the live weather scalar was restored.");
        }

        private static void CaptureReferenceFensterhaus(Camera camera,string output)
        {
            var windows=new List<MeshRenderer>();
            foreach(MeshRenderer renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if(renderer&&renderer.gameObject.name=="Fensterhaus Rückfenster Glas")windows.Add(renderer);
            GameObject roof=GameObject.Find("Fensterhaus Geneigtes Dach");
            MeshFilter roofFilter=roof?roof.GetComponent<MeshFilter>():null;
            MeshCollider roofCollider=roof?roof.GetComponent<MeshCollider>():null;
            if(windows.Count!=5||!roofFilter||!roofFilter.sharedMesh||!roofCollider||roofCollider.sharedMesh!=roofFilter.sharedMesh||
               roofFilter.sharedMesh.vertexCount!=50||roofFilter.sharedMesh.triangles.Length!=72)
                throw new InvalidOperationException("The reference Fensthaus opening or pitched roof mesh/collider is incomplete.");
            Transform roomRoot=windows[0].transform.parent;
            Physics.SyncTransforms();
            foreach(MeshRenderer window in windows)
            {
                if(!window.transform.parent||window.transform.parent!=roomRoot)
                    throw new InvalidOperationException("The reference windows are not grouped in the same existing building.");
                Vector3 pane=window.bounds.center;
                for(int x=-1;x<=1;x++)
                for(int y=-1;y<=1;y++)
                {
                    Vector3 probe=pane+new Vector3(x*.42f,y*.55f,-.18f);
                    foreach(Collider hit in Physics.OverlapBox(probe,new Vector3(.025f,.025f,.025f),
                        Quaternion.identity,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        if(hit&&hit.enabled&&hit.transform.IsChildOf(roomRoot))
                            throw new InvalidOperationException($"Fensterhaus reference opening is blocked by {hit.name} at {probe}.");
                }
            }
            ValidateReferenceDoorStepsAndRoads();
            MeshRenderer windowView=windows[0];
            foreach(MeshRenderer candidate in windows)
                if(Mathf.Abs(candidate.bounds.center.x-roomRoot.position.x)<Mathf.Abs(windowView.bounds.center.x-roomRoot.position.x))windowView=candidate;
            Vector3 viewCenter=windowView.bounds.center;
            string closeup=Path.Combine(output,"fensterhaus-window-opening-2m-4k.png");
            CaptureViewWithoutViewmodel(camera,viewCenter+new Vector3(0f,1.2f,2f),viewCenter,closeup,
                includeCulledWorld:true,width:3840,height:2160);
            string facade=Path.Combine(output,"fensterhaus-pitched-facade-10m-4k.png");
            CaptureViewWithoutViewmodel(camera,viewCenter+new Vector3(0f,3.2f,10f),viewCenter+Vector3.up*.55f,facade,
                includeCulledWorld:true,width:3840,height:2160);
            Vector3 frontTarget=windowView.bounds.center+Vector3.right*3.8f+Vector3.back*10f+Vector3.up*.45f;
            Vector3 frontPosition=frontTarget+Vector3.up*3f+Vector3.back*12f;
            string front=Path.Combine(output,"fensterhaus-front-label-12m-4k.png");
            CaptureViewWithoutViewmodel(camera,frontPosition,frontTarget,front,
                includeCulledWorld:true,width:3840,height:2160);
            Debug.Log($"Fensterhaus opening/roof checked: 5 real apertures, 45 interior probes, 50 roof vertices/24 triangles, shared collider; " +
                $"SHA-256 window/rear/front={FileSha256(closeup)}/{FileSha256(facade)}/{FileSha256(front)}.");
        }

        private static void ValidateReferenceDoorStepsAndRoads()
        {
            Physics.SyncTransforms();
            BoxCollider door=null;
            foreach(BoxCollider candidate in UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(candidate&&candidate.gameObject.name=="Fensterhaus Sperrtür"){door=candidate;break;}
            if(!door)throw new InvalidOperationException("The reference building has no mission-gated door collider.");
            bool doorBlocks=door.enabled&&door.gameObject.activeInHierarchy;
            if(doorBlocks)
            {
                Bounds bounds=door.bounds;
                var ray=new Ray(new Vector3(bounds.center.x,bounds.center.y,bounds.min.z-1f),Vector3.forward);
                if(!door.Raycast(ray,out RaycastHit doorHit,2f)||doorHit.collider!=door)
                    throw new InvalidOperationException("The closed reference door collider does not occupy its visible door plane.");
            }

            var stairGroups=new Dictionary<Vector2Int,List<BoxCollider>>();
            foreach(BoxCollider candidate in UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
            {
                if(!candidate||!candidate.enabled||!candidate.gameObject.name.StartsWith("Relaisstufe",StringComparison.Ordinal))continue;
                Bounds bounds=candidate.bounds;
                int stepIndex=Mathf.RoundToInt(bounds.size.y/.8f)-1;
                if(stepIndex<0||stepIndex>3)continue;
                float startZ=bounds.center.z+5.8f-stepIndex*.98f;
                var key=new Vector2Int(Mathf.RoundToInt(bounds.center.x),Mathf.RoundToInt(startZ));
                if(!stairGroups.TryGetValue(key,out List<BoxCollider> group))
                    stairGroups.Add(key,group=new List<BoxCollider>());
                group.Add(candidate);
            }
            List<BoxCollider> steps=null;
            Vector2Int stairKey=default;
            foreach(var group in stairGroups)
                if(group.Value.Count>(steps?.Count??0)){steps=group.Value;stairKey=group.Key;}
            if(steps==null||steps.Count<3)
                throw new InvalidOperationException("The existing reference stair run is incomplete or has no physical steps.");
            steps.Sort((a,b)=>a.bounds.size.y.CompareTo(b.bounds.size.y));
            float previousTop=float.NegativeInfinity;
            foreach(BoxCollider step in steps)
            {
                Bounds bounds=step.bounds;
                if(bounds.max.y<=previousTop)throw new InvalidOperationException("Reference stair risers are not monotonically increasing.");
                previousTop=bounds.max.y;
                var ray=new Ray(new Vector3(bounds.center.x,bounds.max.y+.12f,bounds.center.z),Vector3.down);
                if(!step.Raycast(ray,out RaycastHit stepHit,.3f)||Mathf.Abs(stepHit.distance-.12f)>.04f)
                    throw new InvalidOperationException($"Reference stair collider misses its tread: {step.name}.");
            }

            MeshCollider road=null,junction=null;
            foreach(MeshCollider candidate in UnityEngine.Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None))
            {
                if(!candidate||!candidate.enabled||!candidate.sharedMesh)continue;
                if(!road&&candidate.gameObject.name.StartsWith("Trasse ",StringComparison.Ordinal))road=candidate;
                if(!junction&&candidate.gameObject.name.StartsWith("Triangulierte Straßenkreuzung ",StringComparison.Ordinal))junction=candidate;
            }
            if(!road||!junction)throw new InvalidOperationException("The road ribbon or triangulated junction collider is missing.");
            foreach(MeshCollider surface in new[]{road,junction})
            {
                Bounds bounds=surface.bounds;
                var ray=new Ray(new Vector3(bounds.center.x,bounds.max.y+2f,bounds.center.z),Vector3.down);
                if(!surface.Raycast(ray,out RaycastHit roadHit,4f)||roadHit.collider!=surface)
                    throw new InvalidOperationException($"Road/junction collider does not meet its rendered mesh: {surface.name}.");
            }
            Debug.Log($"Reference collision checks passed: door={(doorBlocks?"closed collider":"mission-open")}, " +
                $"stair run={stairKey}/{steps.Count} increasing physical risers, road/junction use exact MeshCollider meshes.");
        }

        private static void CaptureWildlifeReference(Camera camera,string output)
        {
            if(!WildlifePopulation.Instance)throw new InvalidOperationException("Integrated wildlife population is absent.");
            WildlifePopulation.Instance.VerifyHabitatRecords();
            GameObject deer=WildlifePopulation.Instance.PrepareReferenceForCapture();
            SkinnedMeshRenderer skin=deer?deer.GetComponent<SkinnedMeshRenderer>():null;
            Type motionType=typeof(GameBootstrap).Assembly.GetType("Aetherfall.Campaign.DeerReferenceMotion");
            Type stateType=typeof(GameBootstrap).Assembly.GetType("Aetherfall.Campaign.DeerMotionState");
            Component motion=deer&&motionType!=null?deer.GetComponent(motionType):null;
            MethodInfo setState=motionType?.GetMethod("SetReferenceState",BindingFlags.Instance|BindingFlags.Public);
            MethodInfo setPreviewPose=motionType?.GetMethod("SetPreviewPose",BindingFlags.Instance|BindingFlags.Public);
            MethodInfo updateWeather=motionType?.GetMethod("UpdateWeather",BindingFlags.Instance|BindingFlags.NonPublic);
            MethodInfo resume=motionType?.GetMethod("ResumeAutonomy",BindingFlags.Instance|BindingFlags.Public);
            if(!deer||!skin||!skin.sharedMesh||skin.bones.Length!=13||!motion||setState==null||
               setPreviewPose==null||updateWeather==null||resume==null||stateType==null)
                throw new InvalidOperationException("The integrated reference deer, skin rig or state controller is unavailable.");

            Light keyLight=null;
            foreach(Light light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if(light&&light.type==LightType.Directional){keyLight=light;break;}
            if(!keyLight)throw new InvalidOperationException("No directional world light is available for deer weather captures.");
            Quaternion previousRotation=keyLight.transform.rotation;
            float previousIntensity=keyLight.intensity;
            Color previousLightColor=keyLight.color,previousAmbient=RenderSettings.ambientLight;
            float previousAmbientIntensity=RenderSettings.ambientIntensity;
            UnityEngine.Rendering.AmbientMode previousAmbientMode=RenderSettings.ambientMode;
            Vector4 previousWind=Shader.GetGlobalVector("_AetherfallWind");
            float previousWetness=Shader.GetGlobalFloat("_AetherfallWeatherWetness");
            Vector3 target=deer.transform.position+Vector3.up*1.22f;
            using var habitatLandscape=WildLandscapeStreamer.Instance?.PrepareCaptureAt(target,120f);
            Vector3 position=deer.transform.position+new Vector3(2.8f,1.85f,-5f);
            try
            {
                Directory.CreateDirectory(output);
                Vector3[] herd=WildlifePopulation.Instance.CaptureHerdPositions(deer);
                if(herd.Length<2)throw new InvalidOperationException("No multi-animal production habitat available for capture.");
                Vector3 herdCenter=Vector3.zero;
                foreach(Vector3 member in herd)herdCenter+=member;
                herdCenter/=herd.Length;
                string herdPath=Path.Combine(output,"deer-habitat-herd-4k.png");
                CaptureViewWithoutViewmodel(camera,herdCenter+new Vector3(12f,4f,-18f),herdCenter+Vector3.up,
                    herdPath,includeCulledWorld:true,width:3840,height:2160);
                Debug.Log($"Integrated herd: {herd.Length} animals, center {herdCenter}; SHA-256={FileSha256(herdPath)}.");
                CaptureDeerPose(camera,output,"sun-stand",deer,motion,setState,updateWeather,stateType,"Stand",
                    keyLight,Quaternion.Euler(38f,-32f,0f),1.25f,new Color(1f,.96f,.86f),new Color(.44f,.48f,.50f),
                    new Vector4(.6f,.8f,1f,0f),0f,position,target);
                CaptureDeerPose(camera,output,"rain-stand",deer,motion,setState,updateWeather,stateType,"Stand",
                    keyLight,Quaternion.Euler(46f,-18f,0f),.82f,new Color(.72f,.81f,.94f),new Color(.22f,.27f,.34f),
                    new Vector4(.7f,.7f,3.8f,1f),1f,position,target);
                CaptureDeerPose(camera,output,"dusk-drink",deer,motion,setState,updateWeather,stateType,"Drink",
                    keyLight,Quaternion.Euler(18f,-45f,0f),.43f,new Color(1f,.48f,.26f),new Color(.13f,.095f,.075f),
                    new Vector4(.9f,.42f,1.8f,.3f),.25f,position,target);
                CaptureDeerPose(camera,output,"night-graze",deer,motion,setState,updateWeather,stateType,"Graze",
                    keyLight,Quaternion.Euler(8f,20f,0f),.09f,new Color(.34f,.45f,.72f),new Color(.035f,.045f,.085f),
                    new Vector4(.2f,.98f,2.4f,.55f),.55f,position,target);
                CaptureDeerPose(camera,output,"walk",deer,motion,setState,updateWeather,stateType,"Walk",
                    keyLight,Quaternion.Euler(38f,-32f,0f),1.25f,new Color(1f,.96f,.86f),new Color(.44f,.48f,.50f),
                    previousWind,previousWetness,position,target);
                CaptureDeerPose(camera,output,"flee",deer,motion,setState,updateWeather,stateType,"Flee",
                    keyLight,Quaternion.Euler(38f,-32f,0f),1.25f,new Color(1f,.96f,.86f),new Color(.44f,.48f,.50f),
                    new Vector4(previousWind.x,previousWind.y,Mathf.Max(3f,previousWind.z),previousWind.w),previousWetness,position,target);
                Shader.SetGlobalVector("_AetherfallWind",previousWind);
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",previousWetness);
                var walkState=Enum.Parse(stateType,"Walk");
                Vector3[] referencePose=null;
                float maximumGaitDisplacement=0f;
                var bakedPose=new Mesh{name="Temporary deer gait measurement"};
                try
                {
                    for(int frame=0;frame<8;frame++)
                    {
                        float poseTime=Time.time+frame*.23f;
                        setPreviewPose.Invoke(motion,new object[]{walkState,poseTime});
                        updateWeather.Invoke(motion,new object[]{previousWind});
                        skin.BakeMesh(bakedPose);
                        Vector3[] poseVertices=bakedPose.vertices;
                        if(referencePose==null)referencePose=poseVertices;
                        else if(poseVertices.Length==referencePose.Length)
                            for(int i=0;i<poseVertices.Length;i++)
                                maximumGaitDisplacement=Mathf.Max(maximumGaitDisplacement,
                                    Vector3.Distance(referencePose[i],poseVertices[i]));
                        string sequencePath=Path.Combine(output,$"deer-reference-walk-seq-{frame:00}.png");
                        CaptureViewWithoutViewmodel(camera,position,target,sequencePath,includeCulledWorld:true);
                        Debug.Log($"Integrated deer walk-cycle frame {frame}: max skin displacement={maximumGaitDisplacement:F4} m; SHA-256={FileSha256(sequencePath)}.");
                    }
                }
                finally{UnityEngine.Object.DestroyImmediate(bakedPose);}
                if(maximumGaitDisplacement<.015f)
                    throw new InvalidOperationException($"Deer walk sequence shows no skin deformation ({maximumGaitDisplacement:F4} m maximum displacement).");
                int changed=CountChangedPixels(Path.Combine(output,"deer-reference-sun-stand-4k.png"),
                    Path.Combine(output,"deer-reference-rain-stand-4k.png"));
                if(changed<256)throw new InvalidOperationException($"Deer sun/rain capture is visually unchanged ({changed} pixels).");
                Debug.Log($"Single integrated deer passed 13-bone skinning, five weather/pose captures and an eight-frame gait sequence; " +
                    $"walk skin displacement={maximumGaitDisplacement:F4} m, sun/rain change={changed} pixels.");
            }
            finally
            {
                Shader.SetGlobalVector("_AetherfallWind",previousWind);
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",previousWetness);
                RenderSettings.ambientMode=previousAmbientMode;
                RenderSettings.ambientLight=previousAmbient;
                RenderSettings.ambientIntensity=previousAmbientIntensity;
                keyLight.transform.rotation=previousRotation;
                keyLight.intensity=previousIntensity;
                keyLight.color=previousLightColor;
                resume.Invoke(motion,null);
                updateWeather.Invoke(motion,new object[]{previousWind});
            }
        }

        private static void CaptureDeerPose(Camera camera,string output,string label,GameObject deer,
            Component motion,MethodInfo setState,MethodInfo updateWeather,Type stateType,string pose,
            Light keyLight,Quaternion lightRotation,float lightIntensity,Color lightColor,Color ambient,
            Vector4 wind,float wetness,Vector3 position,Vector3 target)
        {
            Shader.SetGlobalVector("_AetherfallWind",wind);
            Shader.SetGlobalFloat("_AetherfallWeatherWetness",wetness);
            keyLight.transform.rotation=lightRotation;
            keyLight.intensity=lightIntensity;
            keyLight.color=lightColor;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=ambient;
            RenderSettings.ambientIntensity=1f;
            setState.Invoke(motion,new[]{Enum.Parse(stateType,pose)});
            updateWeather.Invoke(motion,new object[]{wind});
            string path=Path.Combine(output,$"deer-reference-{label}-4k.png");
            CaptureViewWithoutViewmodel(camera,position,target,path,includeCulledWorld:true,width:3840,height:2160);
            Debug.Log($"Reference deer pose {pose}, light preset {label}, position={position}, world state={deer.transform.position}; SHA-256={FileSha256(path)}.");
        }


        private static void WriteWorldAssetManifestSector(string output)
        {
            Directory.CreateDirectory(output);
            var manifest=new WorldAssetManifest
            {
                commit=Environment.GetEnvironmentVariable("AETHERFALL_CAPTURE_COMMIT")??"not-recorded",
                unityVersion=Application.unityVersion,
                renderPipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline?
                    UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.GetType().Name:"Built-in",
                graphicsDevice=SystemInfo.graphicsDeviceType+" / "+SystemInfo.graphicsDeviceName,
                seedPolicy="Deterministic world-coordinate hashes; fixed regional variants; deer habitat and individual seeds via WildlifeBehaviour.Seed.",
                reviewNote="G5 requires human approval for each reference sector. Original fauna species templates were not found, so the existing issue-text-guided deer anatomy is reused in habitat groups; other species remain unbuilt. G6 device/FPS/controller tests were not run and no APK was built.",
                overallStatus="REVIEW_PENDING",g0=capturePreflightPassed?"PASS":"FAIL",
                g1=capturePreflightPassed?"PASS":"FAIL",g2="NOT_RUN",g3="NOT_RUN",
                g4=File.Exists(Path.Combine(output,"deer-reference-walk-seq-07.png"))&&
                    File.Exists(Path.Combine(output,"deer-habitat-herd-4k.png"))?"PASS":"NOT_RUN",
                g5="REVIEW_PENDING",g6="NOT_RUN"
            };
            foreach(string file in Directory.GetFiles(output,"*.png"))manifest.captureFiles.Add(Path.GetFileName(file));
            manifest.captureFiles.Sort(StringComparer.Ordinal);
            manifest.captures.AddRange(CaptureEvidence);
            manifest.captureFailures.AddRange(CaptureFailures);
            manifest.reviewNote+=" Capture validation failures: "+
                (CaptureFailures.Count==0?"none":string.Join(" | ",CaptureFailures));
            manifest.g2=manifest.captureFiles.Count>0&&manifest.captures.Count>0?"PASS":"FAIL";
            manifest.g3=SceneManager.GetActiveScene().isLoaded&&Application.isPlaying?"PASS":"BLOCKED";
            manifest.g4=manifest.captureFiles.Contains("deer-reference-walk-seq-07.png")&&
                manifest.captureFiles.Contains("deer-habitat-herd-4k.png")?"PASS":"NOT_RUN";
            var meshHashes=new Dictionary<int,string>();
            foreach(MeshFilter filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(!filter||!filter.sharedMesh)continue;
                Renderer renderer=filter.GetComponent<Renderer>();
                if(renderer)AddWorldMeshEvidenceSector(manifest,renderer,filter.sharedMesh,meshHashes);
            }
            foreach(SkinnedMeshRenderer renderer in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(renderer&&renderer.sharedMesh)AddWorldMeshEvidenceSector(manifest,renderer,renderer.sharedMesh,meshHashes);
            BuildSectorEvidence(manifest);

            string path=Path.Combine(output,"world-asset-manifest.json");
            File.WriteAllText(path,JsonUtility.ToJson(manifest,true));
            Debug.Log($"World asset/capture manifest written: {path}, {manifest.assets.Count} renderer meshes, " +
                $"{manifest.captureFiles.Count} images, G5={manifest.g5}, G6={manifest.g6}, SHA-256={FileSha256(path)}.");
            SessionState.SetString(CaptureEvidenceKey,string.Empty);
            SessionState.SetString(CaptureFailuresKey,string.Empty);
            SessionState.SetBool(CapturePreflightKey,false);
            capturePreflightPassed=false;
        }

        private static void AddWorldMeshEvidenceSector(WorldAssetManifest manifest,Renderer renderer,Mesh mesh,
            Dictionary<int,string> meshHashes)
        {
            int[] indices=mesh.triangles;
            Vector3[] vertices=mesh.vertices;
            bool topology=vertices.Length>=3&&indices.Length>=3&&indices.Length%3==0;
            for(int i=0;i<indices.Length&&topology;i++)if(indices[i]<0||indices[i]>=vertices.Length)topology=false;
            int instanceId=mesh.GetInstanceID();
            if(!meshHashes.TryGetValue(instanceId,out string meshHash))meshHashes[instanceId]=meshHash=MeshSha256Sector(mesh);
            string family=ClassifyWorldAssetSector(renderer.gameObject.name,mesh.name);
            var materialNames=new List<string>();
            var textureNames=new List<string>();
            bool shadersValid=true;
            Material[] materials=renderer.sharedMaterials;
            if(materials==null||materials.Length==0)shadersValid=false;
            foreach(Material material in materials??Array.Empty<Material>())
            {
                if(!material){shadersValid=false;continue;}
                string shaderName=material.shader?material.shader.name:"missing-shader";
                materialNames.Add(material.name+" ["+shaderName+"]");
                if(!material.shader||ShaderUtil.ShaderHasError(material.shader))shadersValid=false;
                foreach(string property in new[]{"_MainTex","_DetailTex","_SecondaryTex","_RoadForestTex",
                    "_BarkTex","_BarkNormal","_LeafTex","_LeafNormal","_BumpMap","_EmissionMap"})
                    if(material.HasProperty(property))
                    {
                        Texture texture=material.GetTexture(property);
                        if(texture)textureNames.Add(property+":"+texture.name);
                    }
            }
            Collider collider=renderer.GetComponent<Collider>();
            if(!collider)collider=renderer.GetComponentInParent<Collider>();
            string colliderType=collider?collider.GetType().Name:"none";
            if(collider is MeshCollider meshCollider)colliderType+=meshCollider.sharedMesh==mesh?"(same-mesh)":"(separate-mesh)";
            LODGroup lod=renderer.GetComponentInParent<LODGroup>();
            string lodProfile="none";
            if(lod)
            {
                var heights=new List<string>();
                foreach(LOD level in lod.GetLODs())
                    heights.Add(level.screenRelativeTransitionHeight.ToString("0.###",CultureInfo.InvariantCulture));
                lodProfile=string.Join(",",heights);
            }
            var captures=new List<string>();
            foreach(string capture in manifest.captureFiles)
                if(CaptureMatchesFamilySector(family,capture))captures.Add(capture);
            bool primitive=mesh.name=="Cube"||mesh.name=="Sphere"||mesh.name=="Capsule"||mesh.name=="Cylinder";
            bool naturalFamily=family=="fauna"||family=="trees"||family=="undergrowth"||family=="rocks";
            manifest.assets.Add(new WorldMeshEvidence
            {
                sector=SectorKey(renderer.bounds.center),family=family,generator=GeneratorForFamilySector(family),
                objectName=renderer.gameObject.name,meshName=mesh.name,
                meshSha256=meshHash,rendererType=renderer.GetType().Name,colliderType=colliderType,lodProfile=lodProfile,
                materialMaps=string.Join(";",materialNames)+" | "+string.Join(";",textureNames),
                captureReferences=string.Join(";",captures),vertices=mesh.vertexCount,triangles=indices.Length/3,
                rendererVisible=renderer.enabled&&renderer.gameObject.activeInHierarchy&&!renderer.forceRenderingOff,
                primitiveGeometry=primitive,
                g0=shadersValid&&capturePreflightPassed?"PASS":"FAIL",
                g1=topology&&capturePreflightPassed&&!(naturalFamily&&primitive)?"PASS":"FAIL",
                g2=captures.Count>0?"PASS":"NOT_RUN",
                g3=renderer.gameObject.scene.IsValid()&&Application.isPlaying?"PASS":"BLOCKED",
                g4=family=="fauna"&&manifest.captureFiles.Contains("deer-reference-walk-seq-07.png")&&
                    manifest.captureFiles.Contains("deer-habitat-herd-4k.png")?"PASS":"NOT_RUN",
                g5="REVIEW_PENDING",g6="NOT_RUN"
            });
        }

        private static string SectorKey(Vector3 point)
        {
            if(point.x<Aetherfall.Campaign.WorldAtlas.MinX||point.x>Aetherfall.Campaign.WorldAtlas.MaxX||
               point.z<Aetherfall.Campaign.WorldAtlas.MinZ||point.z>Aetherfall.Campaign.WorldAtlas.MaxZ)return "outside";
            int x=Mathf.FloorToInt((point.x-Aetherfall.Campaign.WorldAtlas.MinX)/240f);
            int z=Mathf.FloorToInt((point.z-Aetherfall.Campaign.WorldAtlas.MinZ)/240f);
            return x+":"+z;
        }

        private static void BuildSectorEvidence(WorldAssetManifest manifest)
        {
            var sectors=new Dictionary<string,WorldSectorEvidence>();
            foreach(WorldMeshEvidence asset in manifest.assets)
            {
                if(!sectors.TryGetValue(asset.sector,out WorldSectorEvidence sector))
                {
                    int x=0,z=0;
                    if(asset.sector!="outside")
                    {
                        string[] indices=asset.sector.Split(':');
                        if(indices.Length==2){int.TryParse(indices[0],out x);int.TryParse(indices[1],out z);}
                    }
                    sector=new WorldSectorEvidence
                    {
                        key=asset.sector,
                        center=asset.sector=="outside"?Vector2.zero:new Vector2(
                            Aetherfall.Campaign.WorldAtlas.MinX+(x+.5f)*240f,
                            Aetherfall.Campaign.WorldAtlas.MinZ+(z+.5f)*240f)
                    };
                    sectors.Add(asset.sector,sector);
                }
                sector.rendererMeshes++;
                if(asset.g0!="PASS")sector.allShadersValid=false;
                if(asset.g1!="PASS")sector.allMeshesValid=false;
                if(asset.rendererVisible)sector.visibleRenderers++;
                sector.vertices+=asset.vertices;
                sector.triangles+=asset.triangles;
                if(!sector.families.Contains(asset.family))sector.families.Add(asset.family);
            }
            foreach(WorldCaptureEvidence capture in manifest.captures)
            {
                string key=SectorKey(capture.cameraPosition);
                if(sectors.TryGetValue(key,out WorldSectorEvidence sector)&&!sector.captures.Contains(capture.file))
                    sector.captures.Add(capture.file);
            }
            foreach(WorldSectorEvidence sector in sectors.Values)
            {
                sector.families.Sort(StringComparer.Ordinal);
                sector.captures.Sort(StringComparer.Ordinal);
                sector.g0=sector.rendererMeshes>0&&sector.allShadersValid?"PASS":"FAIL";
                sector.g1=sector.rendererMeshes>0&&sector.allMeshesValid?"PASS":"FAIL";
                sector.g2=sector.captures.Count>0?"PASS":"NOT_RUN";
                sector.g3=SceneManager.GetActiveScene().isLoaded&&sector.visibleRenderers>0?"PASS":"BLOCKED";
                sector.g4=sector.families.Contains("fauna")&&sector.captures.Exists(name=>name.Contains("deer-reference-walk-seq"))?"PASS":"NOT_RUN";
                sector.g5="REVIEW_PENDING";
                sector.g6="NOT_RUN";
            }
            manifest.sectors.AddRange(sectors.Values);
        }

        private static string ClassifyWorldAssetSector(string objectName,string meshName)
        {
            string name=(objectName+" "+meshName).ToLowerInvariant();
            if(name.Contains("wildlife reference deer")||name.Contains("skinned reference deer"))return "fauna";
            if(name.Contains("trasse")||name.Contains("zufahrt")||name.Contains("junction"))return "roads";
            if(name.Contains("water")||name.Contains("wasser"))return "water";
            if(name.Contains("fels"))return "rocks";
            if(name.Contains("unterwuchs"))return "undergrowth";
            if(name.Contains("baum")||name.Contains("tree")||name.Contains("vegetation"))return "trees";
            if(name.Contains("fensterhaus")||name.Contains("façade")||name.Contains("fassade")||name.Contains("dach"))return "architecture";
            if(name.Contains("terrain")||name.Contains("relief")||name.Contains("landscape"))return "terrain";
            return "other";
        }

        private static string GeneratorForFamilySector(string family)
        {
            switch(family)
            {
                case "terrain":return "WorldAtlas.CreateReliefAssets + WorldSurfaceSampler.ApplyConservativeErosion";
                case "roads":return "WorldAtlas.Build + RoadSplineMesh.Resample/BuildSurface/BuildJunction";
                case "water":return "WaterLandscape.Build + SurfaceWater.shader";
                case "rocks":return "WorldAtlas.LandscapeRock (48x24 stratified profile)";
                case "trees":return "VegetationGeometry.BuildTreeMesh + LeafForm";
                case "undergrowth":return "WorldAtlas.BuildWildUndergrowth + VegetationGeometry";
                case "fauna":return "WildlifeReference.SkinMeshData.AddTube + WildlifePopulation + DeerReferenceMotion";
                case "architecture":return "SettlementArchitecture + PitchedReferenceRoof";
                default:return "Existing integrated project generator; review required";
            }
        }

        private static bool CaptureMatchesFamilySector(string family,string capture)
        {
            string name=capture.ToLowerInvariant();
            switch(family)
            {
                case "terrain":return name.Contains("reference-sector")||name.Contains("sector-landscape")||name.Contains("ground-weather");
                case "roads":return name.Contains("road")||name.Contains("fensterhaus");
                case "water":return name.Contains("water");
                case "rocks":return name.Contains("rock")||name.Contains("slope");
                case "trees":return name.Contains("tree")||name.Contains("forest")||name.Contains("deer-reference");
                case "undergrowth":return name.Contains("undergrowth")||name.Contains("meadow");
                case "fauna":return name.Contains("deer-reference");
                case "architecture":return name.Contains("fensterhaus")||name.Contains("facade");
                default:return false;
            }
        }

        private static string MeshSha256Sector(Mesh mesh)
        {
            using(var stream=new MemoryStream())
            using(var writer=new BinaryWriter(stream))
            {
                Vector3[] vertices=mesh.vertices,normals=mesh.normals;
                Vector2[] uv=mesh.uv;
                Color32[] colors=mesh.colors32;
                int[] indices=mesh.triangles;
                writer.Write(vertices.Length);
                foreach(Vector3 vertex in vertices){writer.Write(vertex.x);writer.Write(vertex.y);writer.Write(vertex.z);}
                writer.Write(normals.Length);
                foreach(Vector3 normal in normals){writer.Write(normal.x);writer.Write(normal.y);writer.Write(normal.z);}
                writer.Write(uv.Length);
                foreach(Vector2 value in uv){writer.Write(value.x);writer.Write(value.y);}
                writer.Write(colors.Length);
                foreach(Color32 color in colors){writer.Write(color.r);writer.Write(color.g);writer.Write(color.b);writer.Write(color.a);}
                writer.Write(indices.Length);
                foreach(int index in indices)writer.Write(index);
                writer.Flush();
                using(var sha=SHA256.Create())
                    return BitConverter.ToString(sha.ComputeHash(stream.ToArray())).Replace("-","").ToLowerInvariant();
            }
        }

        private struct TerrainReferenceSector
        {
            internal Vector3 Center,RoadPoint,ForestPoint,ForestTarget,MeadowPoint,MaterialPoint,SlopePoint;
            internal int RoadSamples,ForestSamples,MeadowSamples,MaterialSamples,SlopeSamples,TreeSamples;
            internal float MaterialWeight;
            internal int Coverage=>Math.Min(Math.Min(RoadSamples,ForestSamples),
                Math.Min(Math.Min(MeadowSamples,MaterialSamples),Math.Min(SlopeSamples,TreeSamples)));
        }

        private struct ReferenceTreeCandidate
        {
            internal Vector3 Root,Target;
            internal float Score;
        }

        private static TerrainReferenceSector FindTerrainReferenceSector()
        {
            const float sectorSize=240f,sampleStep=12f;
            int sectorsX=Mathf.FloorToInt((Aetherfall.Campaign.WorldAtlas.MaxX-Aetherfall.Campaign.WorldAtlas.MinX)/sectorSize);
            int sectorsZ=Mathf.FloorToInt((Aetherfall.Campaign.WorldAtlas.MaxZ-Aetherfall.Campaign.WorldAtlas.MinZ)/sectorSize);
            int samplesPerSide=Mathf.RoundToInt(sectorSize/sampleStep);
            TerrainReferenceSector best=default;
            int bestCoverage=0;
            List<Bounds> roadObstacles=FindReferenceRoadObstacles();
            List<ReferenceTreeCandidate> treeCandidates=FindReferenceTreeCandidates();
            for(int sectorZ=0;sectorZ<sectorsZ;sectorZ++)
            for(int sectorX=0;sectorX<sectorsX;sectorX++)
            {
                float minX=Aetherfall.Campaign.WorldAtlas.MinX+sectorX*sectorSize;
                float minZ=Aetherfall.Campaign.WorldAtlas.MinZ+sectorZ*sectorSize;
                var candidate=new TerrainReferenceSector
                {
                    Center=new Vector3(minX+sectorSize*.5f,0f,minZ+sectorSize*.5f),
                    RoadPoint=Vector3.zero,ForestPoint=Vector3.zero,MeadowPoint=Vector3.zero,
                    MaterialPoint=Vector3.zero,SlopePoint=Vector3.zero,
                    ForestSamples=0,MeadowSamples=0,MaterialSamples=0,SlopeSamples=0,RoadSamples=0,
                    TreeSamples=0,MaterialWeight=0f
                };
                float bestRoad=0f,bestForest=0f,bestMeadow=0f,bestSlope=1f;
                for(int z=0;z<samplesPerSide;z++)
                for(int x=0;x<samplesPerSide;x++)
                {
                    float wx=minX+(x+.5f)*sampleStep,wz=minZ+(z+.5f)*sampleStep;
                    if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(wx,wz,out Aetherfall.World.WorldSurfaceSample sample)||
                       sample.ShoreDistance<4f)continue;
                    Vector3 point=new Vector3(wx,sample.Height,wz);
                    if(sample.RoadMask>.35f&&HasClearRoadView(point,roadObstacles))
                    {
                        candidate.RoadSamples++;
                        if(sample.RoadMask>bestRoad){bestRoad=sample.RoadMask;candidate.RoadPoint=point;}
                    }
                    if(sample.Materials.ForestFloor>.01f)
                    {
                        candidate.ForestSamples++;
                        if(sample.Materials.ForestFloor>bestForest){bestForest=sample.Materials.ForestFloor;candidate.ForestPoint=point;}
                    }
                    if(sample.VegetationDensity>.08f&&sample.RoadMask<.2f)
                    {
                        candidate.MeadowSamples++;
                        if(sample.VegetationDensity>bestMeadow){bestMeadow=sample.VegetationDensity;candidate.MeadowPoint=point;}
                    }
                    float secondaryMass=sample.Materials.Secondary.x+sample.Materials.Secondary.y+
                        sample.Materials.Secondary.z+sample.Materials.Secondary.w+sample.Materials.ForestFloor;
                    float materialBlend=WorldSurfaceSampler.ReferenceBlend(wx,wz);
                    if(materialBlend>.9f&&secondaryMass>=.08f&&sample.VegetationDensity<.10f&&sample.RoadMask<.15f&&
                       sample.Normal.y>.65f&&sample.ShoreDistance>8f)
                    {
                        candidate.MaterialSamples++;
                        if(secondaryMass>candidate.MaterialWeight)
                        {
                            candidate.MaterialWeight=secondaryMass;
                            candidate.MaterialPoint=point;
                        }
                    }
                    if(sample.Normal.y<.94f&&sample.Normal.y>.55f&&sample.RoadMask<.2f)
                    {
                        candidate.SlopeSamples++;
                        if(sample.Normal.y<bestSlope){bestSlope=sample.Normal.y;candidate.SlopePoint=point;}
                    }
                }
                foreach(ReferenceTreeCandidate tree in treeCandidates)
                    if(tree.Root.x>=minX&&tree.Root.x<minX+sectorSize&&
                       tree.Root.z>=minZ&&tree.Root.z<minZ+sectorSize)candidate.TreeSamples++;
                if(candidate.Coverage<=bestCoverage)continue;
                best=candidate;
                bestCoverage=candidate.Coverage;
            }
            if(bestCoverage==0)
                throw new InvalidOperationException("No 240 m terrain reference sector contains a clear road, forest floor, meadow growth, a safe slope and a real tree renderer.");
            best.RoadPoint=FindReferenceRoadPoint(best);
            best.ForestPoint=FindReferenceTreePoint(best,treeCandidates,out best.ForestTarget);
            Debug.Log($"240 m terrain reference sector selected at ({best.Center.x:F0},{best.Center.z:F0}); " +
                $"coverage={bestCoverage}, road/forest/meadow/material/slope/tree samples={best.RoadSamples}/{best.ForestSamples}/{best.MeadowSamples}/{best.MaterialSamples}/{best.SlopeSamples}/{best.TreeSamples}, " +
                $"road point=({best.RoadPoint.x:F1},{best.RoadPoint.z:F1}), forest point=({best.ForestPoint.x:F1},{best.ForestPoint.z:F1}).");
            return best;
        }

        private static Vector3 FindReferenceRoadPoint(TerrainReferenceSector sector)
        {
            var area=new Bounds(sector.Center,new Vector3(240f,512f,240f));
            MeshRenderer best=null;
            float closest=float.PositiveInfinity;
            foreach(MeshRenderer renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if(!renderer||!renderer.enabled||!renderer.gameObject.name.StartsWith("Trasse ")||
                   !renderer.sharedMaterial||!renderer.sharedMaterial.HasProperty("_Glossiness")||!area.Intersects(renderer.bounds))continue;
                float distance=(renderer.bounds.ClosestPoint(sector.RoadPoint)-sector.RoadPoint).sqrMagnitude;
                if(distance>=closest)continue;
                closest=distance;
                best=renderer;
            }
            if(!best)return sector.RoadPoint;
            Vector3 point=best.bounds.center;
            if(!HasClearRoadView(point,FindReferenceRoadObstacles()))point=best.bounds.ClosestPoint(sector.RoadPoint);
            if(Aetherfall.Campaign.WorldAtlas.Height(point.x,point.z,out float height))point.y=height+.08f;
            Vector3 side=Vector3.Cross(Vector3.up,FindRoadTangent(point)).normalized*.9f;
            if(Aetherfall.Campaign.WorldAtlas.SampleSurface(point.x+side.x,point.z+side.z,
                out Aetherfall.World.WorldSurfaceSample shoulder)&&shoulder.RoadMask>.35f)point+=side;
            Debug.Log($"Reference-sector asphalt renderer selected: {best.name}, mesh-center point=({point.x:F1},{point.z:F1}).");
            return point;
        }

        private static List<Bounds> FindReferenceRoadObstacles()
        {
            var obstacles=new List<Bounds>();
            foreach(Renderer renderer in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if(!renderer||!renderer.enabled)continue;
                Bounds bounds=renderer.bounds;
                if(bounds.size.y<1.2f||bounds.size.x>80f||bounds.size.z>80f)continue;
                string name=renderer.gameObject.name;
                if(name.IndexOf("Terrain",StringComparison.OrdinalIgnoreCase)>=0||
                   name.IndexOf("Wasser",StringComparison.OrdinalIgnoreCase)>=0||
                   name.IndexOf("Water",StringComparison.OrdinalIgnoreCase)>=0||
                   name.IndexOf("Unterwuchs",StringComparison.OrdinalIgnoreCase)>=0)continue;
                obstacles.Add(bounds);
            }
            return obstacles;
        }

        private static bool HasClearRoadView(Vector3 point,List<Bounds> obstacles)
        {
            foreach(Bounds bounds in obstacles)
            {
                float dx=point.x<bounds.min.x?bounds.min.x-point.x:point.x>bounds.max.x?point.x-bounds.max.x:0f;
                float dz=point.z<bounds.min.z?bounds.min.z-point.z:point.z>bounds.max.z?point.z-bounds.max.z:0f;
                if(dx*dx+dz*dz<9f&&bounds.max.y>point.y+.3f&&bounds.min.y<point.y+4.5f)return false;
            }
            return true;
        }

        private static List<ReferenceTreeCandidate> FindReferenceTreeCandidates()
        {
            var candidates=new List<ReferenceTreeCandidate>();
            foreach(LODGroup group in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
            {
                if(!group||!group.gameObject.activeInHierarchy||
                   !group.gameObject.name.StartsWith("Verzweigter Laubbaum",StringComparison.Ordinal))continue;
                Renderer[] renderers=group.GetComponentsInChildren<Renderer>(true);
                bool hasBounds=false,hasVisibleRenderer=false;
                Bounds bounds=default;
                foreach(Renderer renderer in renderers)
                {
                    if(!renderer)continue;
                    if(renderer.enabled&&renderer.gameObject.activeInHierarchy)hasVisibleRenderer=true;
                    if(!hasBounds){bounds=renderer.bounds;hasBounds=true;}
                    else bounds.Encapsulate(renderer.bounds);
                }
                if(!hasBounds||!hasVisibleRenderer||bounds.size.y<3f)continue;
                Vector3 root=group.transform.position;
                if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(root.x,root.z,out Aetherfall.World.WorldSurfaceSample surface)||
                   surface.Normal.y<.90f||surface.RoadMask>.2f||surface.ShoreDistance<4f)continue;
                float score=bounds.size.y+surface.Materials.ForestFloor*2f;
                candidates.Add(new ReferenceTreeCandidate
                {
                    Root=root,Target=new Vector3(root.x,root.y+1.8f,root.z),Score=score
                });
            }
            return candidates;
        }

        private static Vector3 FindReferenceTreePoint(TerrainReferenceSector sector,
            List<ReferenceTreeCandidate> candidates,out Vector3 lookTarget)
        {
            float minX=sector.Center.x-120f,minZ=sector.Center.z-120f;
            ReferenceTreeCandidate best=default;
            float bestScore=float.NegativeInfinity;
            foreach(ReferenceTreeCandidate candidate in candidates)
            {
                if(candidate.Root.x<minX||candidate.Root.x>=minX+240f||
                   candidate.Root.z<minZ||candidate.Root.z>=minZ+240f||candidate.Score<=bestScore)continue;
                best=candidate;
                bestScore=candidate.Score;
            }
            if(float.IsNegativeInfinity(bestScore))
                throw new InvalidOperationException("The selected reference sector lost its prevalidated tree renderer.");
            lookTarget=best.Target;
            Debug.Log($"Reference-sector tree selected at ({best.Root.x:F1},{best.Root.z:F1}), height-score={best.Score:F2}.");
            return best.Root;
        }

        private static GameObject BuildReferenceMeadowPatch(TerrainReferenceSector sector)
        {
            Type meadowType=typeof(GameBootstrap).Assembly.GetType("Aetherfall.World.MeadowRenderer");
            MethodInfo build=meadowType?.GetMethod("BuildTiered",BindingFlags.Instance|BindingFlags.NonPublic);
            Component driver=null;
            if(meadowType!=null)
                foreach(MonoBehaviour component in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                    if(component&&component.GetType()==meadowType){driver=component;break;}
            if(!driver||build==null)throw new InvalidOperationException("The production meadow mesh builder is unavailable for the selected reference sector.");
            var key=new Vector2Int(Mathf.FloorToInt(sector.MeadowPoint.x/12f),Mathf.FloorToInt(sector.MeadowPoint.z/12f));
            var patch=(GameObject)build.Invoke(driver,new object[]{key,0});
            MeshFilter filter=patch?patch.GetComponent<MeshFilter>():null;
            if(!patch||!filter||!filter.sharedMesh||filter.sharedMesh.vertexCount<24)
                throw new InvalidOperationException("The selected reference meadow produced no visible production grass mesh.");
            Debug.Log($"Reference-sector production meadow patch selected: {key}, vertices={filter.sharedMesh.vertexCount}.");
            return patch;
        }

        private static void CaptureTerrainReferenceSector(Camera camera,string output)
        {
            TerrainReferenceSector sector=FindTerrainReferenceSector();
            GameObject referenceMeadow=BuildReferenceMeadowPatch(sector);
            Directory.CreateDirectory(output);
            Vector3 center=sector.Center;
            if(Aetherfall.Campaign.WorldAtlas.SampleSurface(center.x,center.z,out Aetherfall.World.WorldSurfaceSample centerSample))
                center.y=centerSample.Height;
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            Light keyLight=null;
            foreach(Light light in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if(light&&light.type==LightType.Directional){keyLight=light;break;}
            Quaternion previousLightRotation=keyLight?keyLight.transform.rotation:Quaternion.identity;
            float previousLightIntensity=keyLight?keyLight.intensity:0f;
            Color previousLightColor=keyLight?keyLight.color:Color.white;
            float previousWetness=Shader.GetGlobalFloat("_AetherfallWeatherWetness");
            float previousMaterialBlend=Shader.GetGlobalFloat("_AetherfallReferenceMaterialBlend");
            Type visualsType=typeof(GameBootstrap).Assembly.GetType("Aetherfall.World.WorldVisuals");
            MethodInfo setAsphaltWetness=visualsType?.GetMethod("SetAsphaltWetness",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
            if(setAsphaltWetness==null)throw new InvalidOperationException("The production asphalt wetness setter is unavailable.");
            try
            {
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                if(keyLight)
                {
                    keyLight.transform.rotation=Quaternion.Euler(38f,-32f,0f);
                    keyLight.intensity=1.35f;
                    keyLight.color=new Color(1f,.91f,.79f);
                }
                CaptureView(camera,center+new Vector3(60f,320f,-100f),center,
                    Path.Combine(output,"reference-sector-240m-overview.png"),includeCulledWorld:true);
                float[] meadowDistances={.5f,2f,10f};
                float[] localDistances={.5f,2f,10f};
                var points=new[]{
                    new KeyValuePair<string,Vector3>("meadow",sector.MeadowPoint),
                    new KeyValuePair<string,Vector3>("material",sector.MaterialPoint),
                    new KeyValuePair<string,Vector3>("forest",sector.ForestPoint),
                    new KeyValuePair<string,Vector3>("road",sector.RoadPoint),
                    new KeyValuePair<string,Vector3>("slope",sector.SlopePoint)
                };
                foreach(bool wet in new[]{false,true})
                {
                    float wetness=wet?1f:0f;
                    Shader.SetGlobalFloat("_AetherfallWeatherWetness",wetness);
                    setAsphaltWetness.Invoke(null,new object[]{wetness});
                    foreach(var sample in points)
                    {
                        float[] distances=sample.Key=="meadow"?meadowDistances:localDistances;
                        foreach(float distance in distances)
                        {
                            string distanceName=distance.ToString("0.#",CultureInfo.InvariantCulture);
                            string state=wet?"wet":"dry";
                            Vector3 back=sample.Key=="forest"?Vector3.right:
                                sample.Key=="road"?-FindRoadTangent(sample.Value):Vector3.back;
                            Vector3 target=sample.Key=="forest"?sector.ForestTarget:sample.Value+Vector3.up*.04f;
                            Vector3 position=sample.Value+Vector3.up*1.6f+back*distance;
                            string path=Path.Combine(output,$"reference-{sample.Key}-{distanceName}m-{state}.png");
                            CaptureViewWithoutViewmodel(camera,position,target,path,includeCulledWorld:true);
                        }
                    }
                }
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",0f);
                setAsphaltWetness.Invoke(null,new object[]{0f});
                Vector3 referenceMaterialPoint=sector.MaterialPoint;
                Vector3 comparisonTarget=referenceMaterialPoint+Vector3.up*.04f;
                Vector3 comparisonPosition=referenceMaterialPoint+Vector3.up*1.6f+Vector3.back*2f;
                if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(referenceMaterialPoint.x,referenceMaterialPoint.z,
                    out Aetherfall.World.WorldSurfaceSample materialSample))
                    throw new InvalidOperationException("The selected material A/B point is outside the shared terrain sampler.");
                ValidateTerrainCaptureTarget(comparisonPosition,comparisonTarget);
                float advancedMass=materialSample.Materials.Secondary.x+materialSample.Materials.Secondary.y+
                    materialSample.Materials.Secondary.z+materialSample.Materials.Secondary.w+materialSample.Materials.ForestFloor;
                Debug.Log($"Same-camera material A/B point=({referenceMaterialPoint.x:F1},{referenceMaterialPoint.z:F1}), " +
                    $"legacy/advanced blend={WorldSurfaceSampler.ReferenceBlend(referenceMaterialPoint.x,referenceMaterialPoint.z):F2}, " +
                    $"advanced material mass={advancedMass:F3}, vegetation={materialSample.VegetationDensity:F3}.");
                string legacyMaterial=Path.Combine(output,"reference-material-2m-legacy-4k.png");
                string advancedMaterial=Path.Combine(output,"reference-material-2m-advanced-4k.png");
                bool meadowWasActive=referenceMeadow&&referenceMeadow.activeSelf;
                List<TerrainMaterialBlendSnapshot> materialBlendSnapshots=null;
                try
                {
                    if(referenceMeadow)referenceMeadow.SetActive(false);
                    materialBlendSnapshots=SetReferenceMaterialBlend(0f,true);
                    Debug.Log("Same-camera legacy material gate set on every production GroundSurface renderer.");
                    CaptureView(camera,comparisonPosition,comparisonTarget,legacyMaterial,
                        includeCulledWorld:true,width:3840,height:2160);
                    SetReferenceMaterialBlend(1f,false);
                    Debug.Log("Same-camera advanced material gate set on every production GroundSurface renderer.");
                    CaptureView(camera,comparisonPosition,comparisonTarget,advancedMaterial,
                        includeCulledWorld:true,width:3840,height:2160);
                    int materialChanged=CountChangedPixels(legacyMaterial,advancedMaterial);
                    if(materialChanged<256)
                        RecordCaptureFailure($"Same-camera reference material A/B is not visibly changed ({materialChanged} pixels).");
                    else
                        Debug.Log($"Same-camera legacy/advanced 4K terrain comparison: {materialChanged} changed pixels; " +
                            $"legacy/advanced SHA-256={FileSha256(legacyMaterial)}/{FileSha256(advancedMaterial)}.");
                }
                finally
                {
                    RestoreReferenceMaterialBlend(materialBlendSnapshots,previousMaterialBlend);
                    if(referenceMeadow)referenceMeadow.SetActive(meadowWasActive);
                }
                string overview=Path.Combine(output,"reference-sector-240m-overview-4k.png");
                CaptureView(camera,center+new Vector3(60f,320f,-100f),center,overview,
                    includeCulledWorld:true,width:3840,height:2160);
                Debug.Log($"4K reference master captured: {overview}; SHA-256={FileSha256(overview)}; sector center=({center.x:F1},{center.z:F1}).");
                foreach(var sample in points)
                {
                    float distance=sample.Key=="forest"?10f:2f;
                    Vector3 back=sample.Key=="forest"?Vector3.right:
                        sample.Key=="road"?-FindRoadTangent(sample.Value):Vector3.back;
                    Vector3 target=sample.Key=="forest"?sector.ForestTarget:sample.Value+Vector3.up*.04f;
                    Vector3 position=sample.Value+Vector3.up*1.6f+back*distance;
                    string path=Path.Combine(output,$"reference-{sample.Key}-{distance.ToString("0.#",CultureInfo.InvariantCulture)}m-dry-4k.png");
                    CaptureViewWithoutViewmodel(camera,position,target,path,includeCulledWorld:true,width:3840,height:2160);
                    Debug.Log($"4K player-eye master captured at {position}: {path}; SHA-256={FileSha256(path)}.");
                }
                foreach(var sample in points)
                {
                    float[] distances=sample.Key=="meadow"?meadowDistances:localDistances;
                    foreach(float distance in distances)
                    {
                        string distanceName=distance.ToString("0.#",CultureInfo.InvariantCulture);
                        string dry=Path.Combine(output,$"reference-{sample.Key}-{distanceName}m-dry.png");
                        string wet=Path.Combine(output,$"reference-{sample.Key}-{distanceName}m-wet.png");
                        int changed=CountChangedPixels(dry,wet);
                        if(sample.Key!="forest"&&changed<256)
                            RecordCaptureFailure($"Reference-sector wetness comparison unchanged: {sample.Key} at {distanceName} m ({changed} pixels).");
                        string weatherNote=sample.Key=="forest"&&changed<256?" (foliage is intentionally ground-moisture neutral)":string.Empty;
                        Debug.Log($"Reference-sector {sample.Key} at {distanceName} m: {changed} pixels change between dry/wet{weatherNote}; SHA-256 dry/wet={FileSha256(dry)}/{FileSha256(wet)}.");
                    }
                }
            }
            finally
            {
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",previousWetness);
                Shader.SetGlobalFloat("_AetherfallReferenceMaterialBlend",previousMaterialBlend);
                setAsphaltWetness.Invoke(null,new object[]{previousWetness});
                if(keyLight)
                {
                    keyLight.transform.rotation=previousLightRotation;
                    keyLight.intensity=previousLightIntensity;
                    keyLight.color=previousLightColor;
                }
                if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
                if(referenceMeadow)
                {
                    MeshFilter meadowFilter=referenceMeadow.GetComponent<MeshFilter>();
                    if(meadowFilter&&meadowFilter.sharedMesh)UnityEngine.Object.DestroyImmediate(meadowFilter.sharedMesh);
                    UnityEngine.Object.DestroyImmediate(referenceMeadow);
                }
            }
        }

        // A real MainWorld location for every material. No swatches or substitute plane renders.
        private static void CaptureGroundMaterialViews(Camera camera,string output)
        {
            for(int layer=0;layer<GroundMaterialLibrary.LayerCount;layer++)
            {
                int index=layer;
                CaptureOptional(()=>CaptureGroundMaterialView(camera,output,index),
                    "global ground "+GroundMaterialLibrary.Names[index]);
            }
        }
        private static void CaptureGroundMaterialView(Camera camera,string output,int layer)
        {
            var candidates=new List<(float score,float weight,Vector3 point)>();
            for(float z=Aetherfall.Campaign.WorldAtlas.MinZ+9f;z<Aetherfall.Campaign.WorldAtlas.MaxZ;z+=18f)
            for(float x=Aetherfall.Campaign.WorldAtlas.MinX+9f;x<Aetherfall.Campaign.WorldAtlas.MaxX;x+=18f)
            {
                if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(x,z,out var sample)||sample.ShoreDistance<1.5f||
                   sample.Normal.y<.65f||(layer!=7&&sample.RoadMask>.12f))continue;
                SurfaceMaterialWeights m=sample.Materials;
                float weight=layer<4?m.Ground[layer]:layer==8?m.ForestFloor:m.Secondary[layer-4];
                if(weight<.08f)continue;
                float score=weight-(layer==2?0f:sample.VegetationDensity*.08f);
                if(candidates.Count==16&&score<=candidates[15].score)continue;
                candidates.Add((score,weight,new Vector3(x,sample.Height+.05f,z)));
                candidates.Sort((a,b)=>b.score.CompareTo(a.score));
                if(candidates.Count>16)candidates.RemoveAt(16);
            }
            foreach(var candidate in candidates)
            {
                Vector3 point=candidate.point;
                foreach(Vector3 offset in new[]{Vector3.back,Vector3.right,Vector3.forward,Vector3.left})
                {
                    Vector3 position=point+offset*2.7f;
                    if(!Aetherfall.Campaign.WorldAtlas.Height(position.x,position.z,out float ground))continue;
                    position.y=ground+1.7f;
                    if(!Physics.Raycast(position,(point-position).normalized,out var hit,5f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    Renderer renderer=hit.collider.GetComponent<Renderer>();
                    if(!renderer||!renderer.sharedMaterial||!renderer.sharedMaterial.shader)continue;
                    string shader=renderer.sharedMaterial.shader.name;
                    if(shader!="Aetherfall/GroundSurface"&&shader!="Aetherfall/GroundRoad")continue;
                    string path=Path.Combine(output,"ground-"+GroundMaterialLibrary.Names[layer]+"-4k.png");
                    CaptureViewWithoutViewmodel(camera,position,point,path,includeCulledWorld:true,width:3840,height:2160);
                    Debug.Log($"GROUND_WORLD_CAPTURE {GroundMaterialLibrary.Names[layer]} weight={candidate.weight:F3} point={point} shader={shader} sha256={FileSha256(path)}");
                    return;
                }
            }
            throw new InvalidOperationException("No visible authored terrain sample for "+GroundMaterialLibrary.Names[layer]);
        }

        private static void ValidateTerrainCaptureTarget(Vector3 position,Vector3 target)
        {
            Vector3 direction=(target-position).normalized;
            if(!Physics.Raycast(position,direction,out RaycastHit hit,8f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("The reference material camera ray did not hit a world surface.");
            Renderer renderer=hit.collider.GetComponent<Renderer>();
            if(!renderer)renderer=hit.collider.GetComponentInParent<Renderer>();
            string shader=renderer&&renderer.sharedMaterial&&renderer.sharedMaterial.shader?
                renderer.sharedMaterial.shader.name:"missing";
            MeshCollider meshCollider=hit.collider as MeshCollider;
            if(!meshCollider||!meshCollider.sharedMesh||hit.triangleIndex<0)
                throw new InvalidOperationException("The reference A/B target is not a triangle-addressable terrain mesh collider.");
            Mesh source=meshCollider.sharedMesh;
            int[] indices=source.triangles;
            int offset=hit.triangleIndex*3;
            if(offset+2>=indices.Length)throw new InvalidOperationException("Terrain hit triangle index is outside the shared mesh.");
            var surfaceUVs=new List<Vector2>();
            var firstMaterialUVs=new List<Vector2>();
            var secondMaterialUVs=new List<Vector2>();
            source.GetUVs(1,surfaceUVs);
            source.GetUVs(2,firstMaterialUVs);
            source.GetUVs(3,secondMaterialUVs);
            Color[] vertexColors=source.colors;
            int i0=indices[offset],i1=indices[offset+1],i2=indices[offset+2];
            Vector3 bary=hit.barycentricCoordinate;
            Vector2 sampledSurface=surfaceUVs[i0]*bary.x+surfaceUVs[i1]*bary.y+surfaceUVs[i2]*bary.z;
            Vector2 first=firstMaterialUVs[i0]*bary.x+firstMaterialUVs[i1]*bary.y+firstMaterialUVs[i2]*bary.z;
            Vector2 second=secondMaterialUVs[i0]*bary.x+secondMaterialUVs[i1]*bary.y+secondMaterialUVs[i2]*bary.z;
            Color primary=vertexColors[i0]*bary.x+vertexColors[i1]*bary.y+vertexColors[i2]*bary.z;
            float sampledGate=primary.a;
            float sampledAdvancedMass=first.x+first.y+second.x+second.y+sampledSurface.y;
            Debug.Log($"Same-camera material target ray hit {hit.collider.name}/{shader} at {hit.point}; " +
                $"mesh={source.name}[{i0}/{i1}/{i2}], primary={primary}, secondary={first}/{second}, " +
                $"colorGate={sampledGate:F3}, forestFloor={sampledSurface.y:F3}, uvRoad={sampledSurface.x:F3}, advancedMass={sampledAdvancedMass:F3}, " +
                $"reference material gate={Shader.GetGlobalFloat("_AetherfallReferenceMaterialBlend"):F1}.");
            if(shader!="Aetherfall/GroundSurface")
                throw new InvalidOperationException("The material A/B camera is not hitting a production GroundSurface renderer.");
            if(sampledGate<.9f||sampledAdvancedMass<.08f)
                throw new InvalidOperationException("The material A/B hit lacks the reference sector gate or secondary vertex weights.");
        }

        private static int CountChangedPixels(string firstPath,string secondPath)
        {
            var first=new Texture2D(2,2,TextureFormat.RGBA32,false);
            var second=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try
            {
                if(!first.LoadImage(File.ReadAllBytes(firstPath))||!second.LoadImage(File.ReadAllBytes(secondPath))||
                   first.width!=second.width||first.height!=second.height)
                    throw new InvalidOperationException("Reference-sector PNGs could not be decoded at matching dimensions.");
                Color32[] a=first.GetPixels32(),b=second.GetPixels32();
                int changed=0;
                for(int i=0;i<a.Length;i++)
                    if(Math.Abs(a[i].r-b[i].r)>2||Math.Abs(a[i].g-b[i].g)>2||Math.Abs(a[i].b-b[i].b)>2)changed++;
                return changed;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        private static Vector3 FindRoadTangent(Vector3 point)
        {
            const float step=12f;
            if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(point.x-step,point.z,out Aetherfall.World.WorldSurfaceSample west)||
               !Aetherfall.Campaign.WorldAtlas.SampleSurface(point.x+step,point.z,out Aetherfall.World.WorldSurfaceSample east)||
               !Aetherfall.Campaign.WorldAtlas.SampleSurface(point.x,point.z-step,out Aetherfall.World.WorldSurfaceSample south)||
               !Aetherfall.Campaign.WorldAtlas.SampleSurface(point.x,point.z+step,out Aetherfall.World.WorldSurfaceSample north))
                return Vector3.forward;
            Vector2 across=new Vector2(east.RoadMask-west.RoadMask,north.RoadMask-south.RoadMask);
            if(across.sqrMagnitude<1e-5f)return Vector3.forward;
            Vector2 tangent=new Vector2(-across.y,across.x).normalized;
            return new Vector3(tangent.x,0f,tangent.y);
        }

        private static bool IsHalfGridCoordinate(float value,float origin)
        {
            float grid=(value-origin)/7.5f;
            return Mathf.Abs(grid-Mathf.Round(grid))>.001f&&Mathf.Abs(grid*2f-Mathf.Round(grid*2f))<.001f;
        }

        private static bool HasHalfGridWaterSample(Mesh mesh)
        {
            if(!mesh)return false;
            foreach(Vector3 vertex in mesh.vertices)
                if(IsHalfGridCoordinate(vertex.x,-1150f)||IsHalfGridCoordinate(vertex.z,-850f))return true;
            return false;
        }

        private static bool HasWaterShorelineBand(Mesh mesh)
        {
            if(!mesh)return false;
            bool shoreline=false,shallowBand=false;
            foreach(Vector2 sample in mesh.uv)
            {
                shoreline|=sample.y<=.001f;
                shallowBand|=sample.y>.05f&&sample.y<10f;
                if(shoreline&&shallowBand)return true;
            }
            return false;
        }

        private static void CaptureWaterMaterialComparison(Camera camera,string output)
        {
            GameObject water=GameObject.Find("Südliches Gewässernetz – verfeinerte Ufer");
            MeshFilter filter=water?water.GetComponent<MeshFilter>():null;
            MeshRenderer renderer=water?water.GetComponent<MeshRenderer>():null;
            if(!filter||!filter.sharedMesh||filter.sharedMesh.vertexCount<6||!HasHalfGridWaterSample(filter.sharedMesh)||
                !HasWaterShorelineBand(filter.sharedMesh)||!renderer||
                !renderer.sharedMaterial||renderer.sharedMaterial.shader.name!="Aetherfall/SurfaceWater")
                throw new InvalidOperationException("The refined water mesh, signed shoreline band, or water material is missing.");

            float x=-700f;
            float z=-725f+32f*Mathf.Sin(x*.009f)+10f*Mathf.Sin(x*.022f);
            float level=1.65f+1.2f*Mathf.InverseLerp(-900f,-410f,x)+1.65f*Mathf.InverseLerp(-190f,305f,x);
            Vector3 target=new Vector3(x,level,z);
            Vector3 position=target+new Vector3(12f,9f,-17f);
            Vector4 previous=Shader.GetGlobalVector("_AetherfallWind");
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            try
            {
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                Shader.SetGlobalVector("_AetherfallWind",new Vector4(.6f,.8f,.15f,0f));
                CaptureView(camera,position,target,Path.Combine(output,"water-calm-wind.png"));
                Shader.SetGlobalVector("_AetherfallWind",new Vector4(.6f,.8f,1f,1f));
                CaptureView(camera,position,target,Path.Combine(output,"water-storm-wind.png"));
            }
            finally
            {
                Shader.SetGlobalVector("_AetherfallWind",previous);
                if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
            }
            Debug.Log($"Refined water surface captured with calm and storm wind: {filter.sharedMesh.vertexCount} vertices; the live foliage/water wind vector was restored.");
        }

        private static void CaptureRockWeatherComparison(Camera camera,string output)
        {
            Vector3 reference=PlayerController.Instance?PlayerController.Instance.transform.position:camera.transform.position;
            MeshRenderer renderer=null;
            float closest=float.PositiveInfinity;
            foreach(MeshRenderer candidate in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
            {
                if(!candidate||!candidate.sharedMaterial||candidate.sharedMaterial.shader.name!="Aetherfall/WeatheredRock")continue;
                float distance=(candidate.bounds.center-reference).sqrMagnitude;
                if(distance>=closest)continue;
                closest=distance;
                renderer=candidate;
            }
            if(!renderer||!renderer.GetComponent<MeshFilter>()||!renderer.GetComponent<MeshFilter>().sharedMesh)
            {
                Debug.LogWarning("No live WeatheredRock material is available for a wetness comparison.");
                return;
            }
            bool rendererWasEnabled=renderer.enabled;
            float previousWetness=Shader.GetGlobalFloat("_AetherfallWeatherWetness");
            var hiddenRocks=new List<KeyValuePair<MeshRenderer,bool>>();
            foreach(MeshRenderer candidate in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
            {
                if(!candidate||candidate==renderer||!candidate.sharedMaterial||candidate.sharedMaterial.shader.name!="Aetherfall/WeatheredRock")continue;
                hiddenRocks.Add(new KeyValuePair<MeshRenderer,bool>(candidate,candidate.enabled));
                candidate.enabled=false;
            }
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            try
            {
                renderer.enabled=true;
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                Bounds bounds=renderer.bounds;
                Vector3 target=bounds.center;
                float distanceScale=Mathf.Max(3f,bounds.extents.magnitude*2.4f);
                Vector3 position=target+new Vector3(1.6f,1.1f,-2.4f).normalized*distanceScale;
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",0f);
                CaptureView(camera,position,target,Path.Combine(output,"rock-weather-dry.png"));
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",1f);
                CaptureView(camera,position,target,Path.Combine(output,"rock-weather-wet.png"));
                Debug.Log($"Live WeatheredRock captured at dry and wet values: vertices={renderer.GetComponent<MeshFilter>().sharedMesh.vertexCount}, " +
                    $"distance={Mathf.Sqrt(closest):F1}m; isolated rock framing and original renderer/global states restored afterward.");
            }
            finally
            {
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",previousWetness);
                if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
                renderer.enabled=rendererWasEnabled;
                foreach(KeyValuePair<MeshRenderer,bool> hidden in hiddenRocks)
                    if(hidden.Key)hidden.Key.enabled=hidden.Value;
            }
        }

        private static void CaptureRoadWeatherComparison(Camera camera,string output)
        {
            Vector3 reference=PlayerController.Instance?PlayerController.Instance.transform.position:camera.transform.position;
            MeshRenderer road=null;
            float closest=float.PositiveInfinity;
            foreach(MeshRenderer candidate in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
            {
                if(!candidate||!candidate.gameObject.name.StartsWith("Trasse ")||!candidate.sharedMaterial||
                    !candidate.sharedMaterial.HasProperty("_Glossiness"))continue;
                float distance=(candidate.bounds.center-reference).sqrMagnitude;
                if(distance>=closest)continue;
                closest=distance;
                road=candidate;
            }
            if(!road)
            {
                Debug.LogWarning("No live asphalt road renderer is available for a wetness comparison.");
                return;
            }
            Type worldVisualsType=typeof(GameBootstrap).Assembly.GetType("Aetherfall.World.WorldVisuals");
            MethodInfo setAsphaltWetness=worldVisualsType?.GetMethod("SetAsphaltWetness",BindingFlags.Static|BindingFlags.NonPublic);
            if(setAsphaltWetness==null)
            {
                Debug.LogWarning("The production asphalt weather response is unavailable for visual capture.");
                return;
            }
            float previousWetness=Shader.GetGlobalFloat("_AetherfallWeatherWetness");
            bool rendererWasEnabled=road.enabled;
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            try
            {
                road.enabled=true;
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                Vector3 target=road.bounds.center;
                Vector3 roadDirection=FindRoadTangent(target);
                Vector3 roadSide=Vector3.Cross(Vector3.up,roadDirection).normalized;
                Vector3 position=target-roadDirection*18f+Vector3.up*8f+roadSide*7f;
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",0f);
                setAsphaltWetness.Invoke(null,new object[]{0f});
                CaptureView(camera,position,target,Path.Combine(output,"road-weather-dry.png"));
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",1f);
                setAsphaltWetness.Invoke(null,new object[]{1f});
                CaptureView(camera,position,target,Path.Combine(output,"road-weather-wet.png"));
                Debug.Log($"Live road captured at dry/wet glossiness: distance={Mathf.Sqrt(closest):F1}m.");
            }
            finally
            {
                try
                {
                    Shader.SetGlobalFloat("_AetherfallWeatherWetness",previousWetness);
                    setAsphaltWetness.Invoke(null,new object[]{previousWetness});
                }
                finally
                {
                    if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
                    road.enabled=rendererWasEnabled;
                }
            }
        }

        private static void CaptureDenseMeadowPreview(Camera camera,string output)
        {
            const BindingFlags staticPrivate=BindingFlags.Static|BindingFlags.NonPublic;
            const BindingFlags instancePrivate=BindingFlags.Instance|BindingFlags.NonPublic;
            Type runtimeAssembly=typeof(GameBootstrap).Assembly.GetType("Aetherfall.Campaign.WorldAtlas");
            Type meadowType=typeof(GameBootstrap).Assembly.GetType("Aetherfall.World.MeadowRenderer");
            MethodInfo sample=runtimeAssembly?.GetMethod("MeadowSample",staticPrivate);
            MethodInfo build=meadowType?.GetMethod("Build",instancePrivate);
            MethodInfo buildTiered=meadowType?.GetMethod("BuildTiered",instancePrivate);
            if(runtimeAssembly==null||meadowType==null||sample==null||build==null||buildTiered==null)
            {
                Debug.LogWarning("The internal atlas meadow sampler is unavailable for visual capture.");
                return;
            }

            MonoBehaviour driver=null;
            foreach(MonoBehaviour component in UnityEngine.Object.FindObjectsOfType<MonoBehaviour>())
                if(component&&component.GetType()==meadowType){driver=component;break;}
            FieldInfo minXField=runtimeAssembly.GetField("MinX",staticPrivate);
            FieldInfo maxXField=runtimeAssembly.GetField("MaxX",staticPrivate);
            FieldInfo minZField=runtimeAssembly.GetField("MinZ",staticPrivate);
            FieldInfo maxZField=runtimeAssembly.GetField("MaxZ",staticPrivate);
            if(!driver||minXField==null||maxXField==null||minZField==null||maxZField==null)
            {
                Debug.LogWarning("The live meadow driver or atlas bounds are unavailable for visual capture.");
                return;
            }

            float minX=(float)minXField.GetRawConstantValue(),maxX=(float)maxXField.GetRawConstantValue();
            float minZ=(float)minZField.GetRawConstantValue(),maxZ=(float)maxZField.GetRawConstantValue();
            float bestDensity=0f;
            Vector2Int bestKey=default;
            for(float z=minZ+6f;z<maxZ-6f;z+=24f)
            for(float x=minX+6f;x<maxX-6f;x+=24f)
            {
                object[] arguments={x,z,0f,0f};
                if(!(bool)sample.Invoke(null,arguments))continue;
                float density=(float)arguments[3];
                if(density<=bestDensity)continue;
                bestDensity=density;
                bestKey=new Vector2Int(Mathf.FloorToInt(x/12f),Mathf.FloorToInt(z/12f));
            }
            if(bestDensity<.20f)
            {
                Debug.LogWarning("No sufficiently dense atlas meadow sample was found for a closeup.");
                return;
            }

            GameObject patch=(GameObject)build.Invoke(driver,new object[]{bestKey});
            if(!patch)
            {
                Debug.LogWarning($"The sampled meadow patch {bestKey} produced no vegetation mesh.");
                return;
            }
            GameObject middlePatch=null,farPatch=null;
            MeshFilter filter=patch.GetComponent<MeshFilter>();
            Renderer meadowRenderer=patch.GetComponent<Renderer>();
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            try
            {
                if(!filter||!filter.sharedMesh||!meadowRenderer)
                    throw new InvalidOperationException("Dense meadow preview did not produce a renderable mesh.");
                Bounds bounds=meadowRenderer.bounds;
                Vector3 target=bounds.center;
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                Vector3 position=target+new Vector3(2f,1.3f,-3f);
                CaptureView(camera,position,target,Path.Combine(output,"meadow-closeup.png"));
                meadowRenderer.enabled=false;
                middlePatch=(GameObject)buildTiered.Invoke(driver,new object[]{bestKey,1});
                MeshFilter middleFilter=middlePatch?middlePatch.GetComponent<MeshFilter>():null;
                Renderer middleRenderer=middlePatch?middlePatch.GetComponent<Renderer>():null;
                if(!middleFilter||!middleFilter.sharedMesh||!middleRenderer||middleFilter.sharedMesh.vertexCount>=filter.sharedMesh.vertexCount)
                    throw new InvalidOperationException("The middle-distance meadow preview is incomplete.");
                CaptureView(camera,position,target,Path.Combine(output,"meadow-mid-lod.png"));
                middleRenderer.enabled=false;
                farPatch=(GameObject)buildTiered.Invoke(driver,new object[]{bestKey,2});
                MeshFilter farFilter=farPatch?farPatch.GetComponent<MeshFilter>():null;
                Renderer farRenderer=farPatch?farPatch.GetComponent<Renderer>():null;
                if(!farFilter||!farFilter.sharedMesh||!farRenderer||farFilter.sharedMesh.vertexCount>=middleFilter.sharedMesh.vertexCount)
                    throw new InvalidOperationException("The outer meadow preview failed to reduce mesh detail.");
                CaptureView(camera,position,target,Path.Combine(output,"meadow-low-lod.png"));
                Debug.Log($"Dense regional meadow previews captured: patch={bestKey}, density={bestDensity:F3}, tierVertices={filter.sharedMesh.vertexCount}/{middleFilter.sharedMesh.vertexCount}/{farFilter.sharedMesh.vertexCount}.");
            }
            finally
            {
                if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
                foreach(GameObject preview in new[]{patch,middlePatch,farPatch})
                {
                    if(!preview)continue;
                    MeshFilter previewFilter=preview.GetComponent<MeshFilter>();
                    if(previewFilter&&previewFilter.sharedMesh)UnityEngine.Object.DestroyImmediate(previewFilter.sharedMesh);
                    UnityEngine.Object.DestroyImmediate(preview);
                }
            }
        }

        private static void CaptureProceduralTreePreview(Camera camera,string output)
        {
            GameObject source=GameObject.Find("Verzweigter Laubbaum");
            if(!source)
            {
                Debug.LogWarning("No live regional tree is available for a production-mesh preview.");
                return;
            }
            Type geometryType=typeof(GameBootstrap).Assembly.GetType("Aetherfall.World.VegetationGeometry");
            MethodInfo buildTree=geometryType?.GetMethod("Tree",BindingFlags.Static|BindingFlags.NonPublic);
            if(buildTree==null)
            {
                Debug.LogWarning("The production regional-tree mesh builder is unavailable for visual capture.");
                return;
            }
            float scale=Mathf.Max(.65f,source.transform.lossyScale.y);
            Vector3 rayOrigin=source.transform.position+Vector3.right*5f+Vector3.forward*3f+Vector3.up*80f;
            if(!Physics.Raycast(rayOrigin,Vector3.down,out RaycastHit ground,160f))
            {
                Debug.LogWarning("No terrain collider was found below the tree preview sample.");
                return;
            }

            int region=DynamicWeatherAndZones.GetZone(ground.point);
            var previewRoot=new GameObject("Temporary regional tree closeup");
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            try
            {
                buildTree.Invoke(null,new object[]{previewRoot.transform,ground,scale,3,region});
                if(previewRoot.transform.childCount==0)
                    throw new InvalidOperationException("The production tree builder produced no preview object.");
                GameObject tree=previewRoot.transform.GetChild(0).gameObject;
                MeshFilter[] filters=tree.GetComponentsInChildren<MeshFilter>(true);
                MeshRenderer[] treeRenderers=tree.GetComponentsInChildren<MeshRenderer>(true);
                LODGroup lodGroup=tree.GetComponent<LODGroup>();
                LOD[] lods=lodGroup?lodGroup.GetLODs():null;
                if(filters.Length!=2||!filters[0].sharedMesh||!filters[1].sharedMesh||
                   !lodGroup||lods==null||lods.Length!=2||lods[0].renderers.Length!=1||lods[1].renderers.Length!=1)
                    throw new InvalidOperationException("The production tree preview has an incomplete two-level LOD hierarchy.");
                if(filters[1].sharedMesh.vertexCount>=filters[0].sharedMesh.vertexCount)
                    throw new InvalidOperationException("The production tree far LOD did not reduce mesh detail.");
                if(treeRenderers.Length!=2||!treeRenderers[0].sharedMaterial||!treeRenderers[0].sharedMaterial.enableInstancing||
                   !treeRenderers[1].sharedMaterial||!treeRenderers[1].sharedMaterial.enableInstancing)
                    throw new InvalidOperationException("The production tree material is not configured for GPU instancing.");
                Vector3 rootTarget=ground.point+Vector3.up*(.30f*scale);
                Vector3 crownTarget=ground.point+Vector3.up*(2.45f*scale);
                Vector3 rootOffset=new Vector3(1.5f,1f,-2.2f)*scale;
                Vector3 crownOffset=new Vector3(4f,2.5f,-6f)*scale;
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                CaptureView(camera,crownTarget+crownOffset,crownTarget,Path.Combine(output,"tree-closeup.png"));
                CaptureView(camera,rootTarget+rootOffset,rootTarget,Path.Combine(output,"tree-root-closeup.png"));
                lodGroup.ForceLOD(1);
                CaptureView(camera,crownTarget+crownOffset,crownTarget,Path.Combine(output,"tree-low-lod-closeup.png"));
                lodGroup.ForceLOD(-1);
                Debug.Log($"Production regional tree captured at crown and roots: region={region}, lodVertices={filters[0].sharedMesh.vertexCount}/{filters[1].sharedMesh.vertexCount}, instancing={treeRenderers[0].sharedMaterial.enableInstancing}.");
            }
            finally
            {
                LODGroup lodGroup=previewRoot.GetComponentInChildren<LODGroup>();
                if(lodGroup)lodGroup.ForceLOD(-1);
                if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
                UnityEngine.Object.DestroyImmediate(previewRoot);
            }
        }

        private static void CaptureFacadeCloseup(Camera camera,string output)
        {
            GameObject facade=GameObject.Find("Fensterhaus Rückwand");
            Renderer renderer=facade?facade.GetComponent<Renderer>():null;
            if(!facade||!renderer||!renderer.sharedMaterial||renderer.sharedMaterial.name!="World Facade")
            {
                Debug.LogWarning("The production facade material is unavailable for a closeup.");
                return;
            }
            int glassCount=0;
            foreach(Renderer pane in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if(!pane.gameObject.name.Contains("Fensterhaus Rückfenster Glas"))continue;
                Collider collider=pane.GetComponent<Collider>();
                if(!WorldVisuals.IsWindowGlassMaterial(pane.sharedMaterial)||
                   (collider&&collider.enabled))
                    throw new InvalidOperationException("The production facade window material or collision guard is invalid.");
                glassCount++;
            }
            if(glassCount!=5)
                throw new InvalidOperationException($"The production rear facade has {glassCount} glass panes instead of five.");
            bool rendererWasEnabled=renderer.enabled;
            GameObject sign=GameObject.Find("Fensterhaus Beschriftung");
            Renderer signRenderer=sign?sign.GetComponent<Renderer>():null;
            bool signWasEnabled=signRenderer&&signRenderer.enabled;
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            float previousEmission=WorldVisuals.FacadeEmissionIntensity;
            try
            {
                renderer.enabled=true;
                if(signRenderer)signRenderer.enabled=false;
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                Vector3 target=renderer.bounds.center;
                Vector3 position=target+Vector3.forward*8f+Vector3.up*1.6f;
                WorldVisuals.SetFacadeEmission(0f);
                CaptureView(camera,position,target,Path.Combine(output,"facade-closeup.png"));
                WorldVisuals.SetFacadeEmission(1f);
                CaptureView(camera,position,target,Path.Combine(output,"facade-emission.png"));
                Debug.Log($"Production facade closeup captured: vertices={facade.GetComponent<MeshFilter>().sharedMesh.vertexCount}.");
            }
            finally
            {
                WorldVisuals.SetFacadeEmission(previousEmission);
                if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
                if(signRenderer)signRenderer.enabled=signWasEnabled;
                renderer.enabled=rendererWasEnabled;
            }
        }

        private static void CaptureTerrainRelief(Camera camera,string output)
        {
            const BindingFlags staticPrivate=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
            const BindingFlags instancePrivate=BindingFlags.Instance|BindingFlags.NonPublic;
            Type atlasType=typeof(GameBootstrap).Assembly.GetType("Aetherfall.Campaign.WorldAtlas");
            object atlas=atlasType?.GetProperty("Current",staticPrivate)?.GetValue(null);
            Type[] signature={typeof(float),typeof(float),typeof(Color).MakeByRefType(),typeof(int).MakeByRefType(),typeof(float).MakeByRefType(),typeof(float).MakeByRefType()};
            MethodInfo relief=atlasType?.GetMethod("Relief",instancePrivate,null,signature,null);
            FieldInfo minXField=atlasType?.GetField("MinX",staticPrivate),maxXField=atlasType?.GetField("MaxX",staticPrivate);
            FieldInfo minZField=atlasType?.GetField("MinZ",staticPrivate),maxZField=atlasType?.GetField("MaxZ",staticPrivate);
            if(atlas==null||relief==null||minXField==null||maxXField==null||minZField==null||maxZField==null)
                throw new InvalidOperationException("The authored campaign relief is unavailable for its terrain capture.");
            float minX=(float)minXField.GetRawConstantValue(),maxX=(float)maxXField.GetRawConstantValue();
            float minZ=(float)minZField.GetRawConstantValue(),maxZ=(float)maxZField.GetRawConstantValue();
            Vector3 peak=Vector3.zero;
            float highest=float.NegativeInfinity;
            for(float z=minZ+120f;z<=maxZ-120f;z+=30f)
            for(float x=minX+120f;x<=maxX-120f;x+=30f)
            {
                object[] arguments={x,z,Color.clear,0,0f,0f};
                float height=(float)relief.Invoke(atlas,arguments);
                if(height<=highest)continue;
                highest=height;
                peak=new Vector3(x,.5f+height,z);
            }
            if(highest<2f)throw new InvalidOperationException($"No inland relief feature found for landscape capture: {highest:F2} m.");
            Vector3 target=peak+Vector3.up*4f;
            Vector3 position=peak+new Vector3(75f,34f,-118f);
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            try
            {
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                CaptureView(camera,position,target,Path.Combine(output,"terrain-relief.png"),includeCulledWorld:true);
            }
            finally
            {
                if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
            }
            Debug.Log($"Authored terrain relief captured at {peak.x:F0}/{peak.y:F1}/{peak.z:F0}, elevation={highest:F1} m.");
        }

        private static void CaptureWildRockOutcrops(Camera camera,string output)
        {
            const string meshPrefix="Verwitterter Landschaftsfels ";
            var variants=new MeshFilter[4];
            foreach(var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if(!filter||!filter.sharedMesh||!filter.sharedMesh.name.StartsWith(meshPrefix,StringComparison.Ordinal))continue;
                string suffix=filter.sharedMesh.name.Substring(meshPrefix.Length);
                if(!int.TryParse(suffix,out int variant)||variant<0||variant>=variants.Length)
                    throw new InvalidOperationException($"Unexpected wildland rock mesh identity: {filter.sharedMesh.name}.");
                var collider=filter.GetComponent<MeshCollider>();
                if(!collider||collider.sharedMesh!=filter.sharedMesh||collider.convex)
                    throw new InvalidOperationException($"Wildland rock renderer/collider mesh mismatch: {filter.name}.");
                if(!variants[variant])variants[variant]=filter;
            }
            for(int variant=0;variant<variants.Length;variant++)
            {
                MeshFilter filter=variants[variant];
                if(!filter)throw new InvalidOperationException($"Wildland rock variant {variant} was not generated in the live world.");
                Renderer renderer=filter.GetComponent<Renderer>();
                if(!renderer)throw new InvalidOperationException($"Wildland rock variant {variant} has no renderer.");
            }
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            try
            {
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                for(int variant=0;variant<variants.Length;variant++)
                {
                    MeshFilter filter=variants[variant];
                    Bounds bounds=filter.GetComponent<Renderer>().bounds;
                    float distance=Mathf.Max(8f,bounds.extents.magnitude*4f);
                    Vector3 target=bounds.center;
                    Vector3 position=target+new Vector3(distance*.55f,distance*.45f,-distance);
                    string path=Path.Combine(output,$"rock-outcrop-variant-{variant}.png");
                    CaptureView(camera,position,target,path,includeCulledWorld:true);
                    Debug.Log($"Wildland rock variant {variant} captured with {filter.sharedMesh.triangles.Length/3} triangles and a matching MeshCollider.");
                }
            }
            finally
            {
                if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
            }
        }

        private static void CaptureWildUndergrowth(Camera camera,string output)
        {
            const string meshPrefix="Regionaler Unterwuchs Region ";
            var representatives=new MeshFilter[5];
            var counts=new int[representatives.Length];
            foreach(var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if(!filter||!filter.sharedMesh||!filter.sharedMesh.name.StartsWith(meshPrefix,StringComparison.Ordinal))continue;
                string suffix=filter.sharedMesh.name.Substring(meshPrefix.Length);
                if(!int.TryParse(suffix,out int region)||region<0||region>=representatives.Length)
                    throw new InvalidOperationException($"Unexpected regional undergrowth mesh identity: {filter.sharedMesh.name}.");
                int vertexCount=filter.sharedMesh.vertexCount;
                Collider collider=filter.GetComponent<Collider>();
                if(vertexCount<3||vertexCount>=65000||collider)
                    throw new InvalidOperationException($"Regional undergrowth mesh is empty or unexpectedly collidable: {filter.name}, vertices={vertexCount}, collider={(collider?collider.GetType().Name:"none")}.");
                counts[region]++;
                if(!representatives[region]||filter.sharedMesh.vertexCount>representatives[region].sharedMesh.vertexCount)
                    representatives[region]=filter;
            }
            for(int region=0;region<representatives.Length;region++)
            {
                MeshFilter filter=representatives[region];
                if(!filter)throw new InvalidOperationException($"Regional undergrowth was not generated in biome {region}.");
                Renderer renderer=filter.GetComponent<Renderer>();
                if(!renderer)throw new InvalidOperationException($"Regional undergrowth biome {region} has no renderer.");
                Debug.Log($"Regional undergrowth biome {region}: {counts[region]} batched meshes, {filter.sharedMesh.vertexCount} vertices in captured representative.");
            }
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            try
            {
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                for(int region=0;region<representatives.Length;region++)
                {
                    MeshFilter filter=representatives[region];
                    Bounds bounds=filter.GetComponent<Renderer>().bounds;
                    float distance=Mathf.Max(6f,bounds.extents.magnitude*.38f);
                    Vector3 target=bounds.center;
                    Vector3 position=target+new Vector3(distance*.45f,distance*.25f,-distance);
                    CaptureView(camera,position,target,Path.Combine(output,$"undergrowth-region-{region}.png"),includeCulledWorld:true);
                }
                MeshFilter densest=representatives[0];
                for(int region=1;region<representatives.Length;region++)
                    if(representatives[region].sharedMesh.vertexCount>densest.sharedMesh.vertexCount)densest=representatives[region];
                Bounds landscape=densest.GetComponent<Renderer>().bounds;
                float landscapeDistance=Mathf.Max(45f,landscape.extents.magnitude*.72f);
                Vector3 landscapeTarget=landscape.center;
                Vector3 landscapeCamera=landscapeTarget+new Vector3(landscapeDistance*.45f,landscapeDistance*.3f,-landscapeDistance);
                CaptureView(camera,landscapeCamera,landscapeTarget,Path.Combine(output,"wildland-undergrowth.png"),includeCulledWorld:true);
            }
            finally
            {
                if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
            }
        }

        [MenuItem("Aetherfall/13. Capture detailed weapon previews")]
        public static void CaptureDetailedWeaponPreviews()
        {
            const int previewLayer=31;
            var root=new GameObject("Temporary detailed weapon preview");
            Aetherfall.Graphics.WeaponVisualRuntime runtime=null;
            Transform previewArm=null,previewGlove=null;
            bool previewArmActive=false,previewGloveActive=false;
            try
            {
                var cameraObject=new GameObject("Weapon preview camera");
                cameraObject.transform.SetParent(root.transform,false);
                var camera=cameraObject.AddComponent<Camera>();
                camera.cullingMask=1<<previewLayer;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.35f,.38f,.42f);
                camera.nearClipPlane=.01f;
                camera.farClipPlane=12f;
                camera.fieldOfView=50f;
                var keyObject=new GameObject("Weapon preview key");
                keyObject.transform.SetParent(root.transform,false);
                keyObject.transform.localRotation=Quaternion.Euler(35f,-28f,0f);
                var key=keyObject.AddComponent<Light>();
                key.type=LightType.Directional;key.intensity=1.4f;key.color=new Color(1f,.95f,.88f);
                key.cullingMask=1<<previewLayer;key.shadows=LightShadows.Soft;
                var fillObject=new GameObject("Weapon preview fill");
                fillObject.transform.SetParent(root.transform,false);
                fillObject.transform.localRotation=Quaternion.Euler(15f,155f,0f);
                var fill=fillObject.AddComponent<Light>();
                fill.type=LightType.Directional;fill.intensity=.5f;fill.color=new Color(.55f,.68f,1f);
                fill.cullingMask=1<<previewLayer;fill.shadows=LightShadows.None;
                var pointObject=new GameObject("Weapon preview point");
                pointObject.transform.SetParent(root.transform,false);
                pointObject.transform.localPosition=new Vector3(1f,.8f,1f);
                var point=pointObject.AddComponent<Light>();
                point.type=LightType.Point;point.intensity=1.4f;point.range=8f;point.color=new Color(1f,.90f,.78f);
                point.cullingMask=1<<previewLayer;point.shadows=LightShadows.Soft;
                var modelObject=new GameObject("Weapon preview model");
                modelObject.transform.SetParent(root.transform,false);
                var weapons=root.AddComponent<WeaponSystem>();
                var viewmodel=Aetherfall.Graphics.ProceduralAssetFactory.BuildViewmodelWeapon(modelObject.transform);
                var rifle=viewmodel.transform.Find("ModularRifleMesh");
                if(!rifle)throw new InvalidOperationException("Detailed weapon preview could not find the production rifle.");
                runtime=rifle.gameObject.AddComponent<Aetherfall.Graphics.WeaponVisualRuntime>();
                runtime.Initialize(weapons);
                runtime.enabled=false;
                previewArm=rifle.Find("RightArmViewmodel");
                previewGlove=viewmodel.transform.Find("KineticGloveEmitter");
                previewArmActive=previewArm&&previewArm.gameObject.activeSelf;
                previewGloveActive=previewGlove&&previewGlove.gameObject.activeSelf;
                if(previewArm)previewArm.gameObject.SetActive(false);
                if(previewGlove)previewGlove.gameObject.SetActive(false);
                Vector3 previewPosition=Vector3.zero;
                Quaternion previewRotation=Quaternion.Euler(0f,-25f,0f);
                Vector3 previewScale=Vector3.one*.85f;
                void Pose(float reload=0f)
                {
                    rifle.localPosition=previewPosition+Vector3.down*reload*.19f;
                    rifle.localRotation=previewRotation*Quaternion.Euler(reload*32f,0f,reload*18f);
                    rifle.localScale=previewScale;
                }
                foreach(Transform child in root.GetComponentsInChildren<Transform>(true))child.gameObject.layer=previewLayer;
                string output=Path.Combine(VisualCaptureDirectory,"weapon-previews");
                Directory.CreateDirectory(output);
                Vector3 position=Vector3.zero,target=Vector3.zero;
                for(int selected=0;selected<5;selected++)
                {
                    runtime.ResetPreview();
                    Pose();
                    for(int i=0;i<5;i++)rifle.Find("WeaponStyle"+i).gameObject.SetActive(i==selected);
                    Bounds frameBounds=new Bounds();
                    bool hasFrameBounds=false;
                    foreach(var renderer in rifle.Find("WeaponStyle"+selected).GetComponentsInChildren<Renderer>(true))
                    {
                        if(!renderer.enabled||!renderer.gameObject.activeInHierarchy)continue;
                        if(!hasFrameBounds){frameBounds=renderer.bounds;hasFrameBounds=true;}
                        else frameBounds.Encapsulate(renderer.bounds);
                    }
                    foreach(Transform anchor in rifle.Find("WeaponStyle"+selected).GetComponentsInChildren<Transform>(true))
                        if(anchor.name.StartsWith("MuzzleAnchor",StringComparison.Ordinal))frameBounds.Encapsulate(anchor.position);
                    if(!hasFrameBounds)throw new InvalidOperationException($"Weapon preview {selected} has no active renderers.");
                    Vector3 center=frameBounds.center;
                    float radius=Mathf.Max(.25f,frameBounds.extents.magnitude);
                    float distance=radius/Mathf.Tan(camera.fieldOfView*.5f*Mathf.Deg2Rad)*.72f;
                    position=center+new Vector3(1f,.35f,1f).normalized*distance;
                    target=center;
                    camera.transform.position=position;
                    camera.transform.rotation=Quaternion.LookRotation(target-position,Vector3.up);
                    string idlePath=Path.Combine(output,$"weapon-viewmodel-{selected}.png");
                    string reloadPath=Path.Combine(output,$"weapon-reload-{selected}.png");
                    string firePath=Path.Combine(output,$"weapon-fire-{selected}.png");
                    CaptureView(camera,position,target,idlePath,width:3840,height:2160);
                    runtime.PreviewReload(selected,.7f);
                    Pose(.7f);
                    CaptureView(camera,position,target,reloadPath,width:3840,height:2160);
                    runtime.ResetPreview();
                    Pose();
                    for(int i=0;i<5;i++)rifle.Find("WeaponStyle"+i).gameObject.SetActive(i==selected);
                    runtime.PreviewShot(selected);
                    Pose();
                    CaptureView(camera,position,target,firePath,width:3840,height:2160);
                    runtime.ResetPreview();
                    if(FileSha256(idlePath)==FileSha256(reloadPath))throw new InvalidOperationException($"Reload preview {selected} is pixel-identical to idle.");
                    if(FileSha256(idlePath)==FileSha256(firePath))throw new InvalidOperationException($"Fire preview {selected} is pixel-identical to idle; effects were not rendered.");
                    Debug.Log($"Captured isolated production weapon {selected} idle/reload/fire previews at 3840x2160; all three image hashes differ.");
                }
            }
            finally
            {
                if(runtime)runtime.ResetPreview();
                if(previewArm)previewArm.gameObject.SetActive(previewArmActive);
                if(previewGlove)previewGlove.gameObject.SetActive(previewGloveActive);
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CaptureWeaponStyleViews(Camera camera,string output,Vector3 position,Vector3 target)
        {
            Transform rifle=camera?camera.transform.Find("PlayerViewmodelRig/ModularRifleMesh"):null;
            if(!rifle)throw new InvalidOperationException("The production camera rifle viewmodel is unavailable.");
            var runtime=rifle.GetComponent<Aetherfall.Graphics.WeaponVisualRuntime>();
            if(!runtime)throw new InvalidOperationException("The detailed weapon visual runtime is unavailable.");
            var styles=new Transform[5];
            var activeStates=new bool[5];
            for(int i=0;i<styles.Length;i++)
            {
                styles[i]=rifle.Find("WeaponStyle"+i);
                if(!styles[i]||!styles[i].Find("DetailedWeapon")||styles[i].GetComponentsInChildren<Renderer>(true).Length<20)
                    throw new InvalidOperationException($"Weapon viewmodel style {i} is missing its detailed model.");
                activeStates[i]=styles[i].gameObject.activeSelf;
            }
            bool runtimeEnabled=runtime.enabled;
            Vector3 riflePosition=rifle.localPosition;
            Quaternion rifleRotation=rifle.localRotation;
            try
            {
                runtime.enabled=false;
                for(int selected=0;selected<styles.Length;selected++)
                {
                    runtime.ResetPreview();
                    for(int i=0;i<styles.Length;i++)styles[i].gameObject.SetActive(i==selected);
                    string path=Path.Combine(output,$"weapon-viewmodel-{selected}.png");
                    CaptureView(camera,position,target,path,width:3840,height:2160);
                    runtime.PreviewReload(selected,.7f);
                    CaptureView(camera,position,target,Path.Combine(output,$"weapon-reload-{selected}.png"),width:3840,height:2160);
                    runtime.ResetPreview();
                    for(int i=0;i<styles.Length;i++)styles[i].gameObject.SetActive(i==selected);
                    runtime.PreviewShot(selected);
                    CaptureView(camera,position,target,Path.Combine(output,$"weapon-fire-{selected}.png"),width:3840,height:2160);
                    runtime.ResetPreview();
                    Debug.Log($"Captured live 4K weapon style {selected}, reload and fire views with {styles[selected].GetComponentsInChildren<Renderer>(true).Length} model renderers.");
                }
            }
            finally
            {
                runtime.ResetPreview();
                for(int i=0;i<styles.Length;i++)styles[i].gameObject.SetActive(activeStates[i]);
                rifle.localPosition=riflePosition;
                rifle.localRotation=rifleRotation;
                runtime.enabled=runtimeEnabled;
            }
        }

        private static Transform CreateStoryActorHandPreview(Transform parent,Vector3 position)
        {
            Type actorType=typeof(GameBootstrap).Assembly.GetType("Aetherfall.Campaign.StoryActor");
            MethodInfo create=actorType?.GetMethod("Create",BindingFlags.Static|BindingFlags.NonPublic);
            if(create==null)throw new InvalidOperationException("The production story-actor builder is unavailable for a hand closeup.");
            var actor=(Transform)create.Invoke(null,new object[]{parent,"Lyra",position,false});
            int fingers=0,thumbs=0,mouthCorners=0;
            bool faceProportions=true;
            foreach(Transform part in actor.GetComponentsInChildren<Transform>(true))
            {
                if(part.name.StartsWith("Finger_",StringComparison.Ordinal))fingers++;
                if(part.name=="Daumen")thumbs++;
                if(part.name=="Linker Mundwinkel"||part.name=="Rechter Mundwinkel")mouthCorners++;
                if(part.name=="Nase"&&part.localScale.x>.06f)faceProportions=false;
                if(part.name=="Wange"&&(part.localScale.x>.045f||part.localScale.y>.04f||part.localScale.z>.015f))faceProportions=false;
                if(part.name=="Seitenscheitel"&&(part.localScale.x>.05f||part.localScale.y>.10f||part.localScale.z>.045f))faceProportions=false;
            }
            bool collisionless=true;
            foreach(Collider collider in actor.GetComponentsInChildren<Collider>(true))
                if(collider&&collider.enabled)collisionless=false;
            if(fingers!=8||thumbs!=2||mouthCorners!=2||!faceProportions||!collisionless)
                throw new InvalidOperationException($"Story-actor geometry validation failed: fingers={fingers}, thumbs={thumbs}, mouthCorners={mouthCorners}, faceProportions={faceProportions}, collisionless={collisionless}.");
            return actor;
        }

        public static void CaptureStoryActorExpressionView()
        {
            var previewRoot=new GameObject("Temporary story actor expression preview");
            var cameraObject=new GameObject("Temporary story actor expression camera");
            var lightObject=new GameObject("Temporary story actor expression light");
            try
            {
                const int previewLayer=31;
                Transform actor=CreateStoryActorHandPreview(previewRoot.transform,Vector3.zero);
                foreach(Transform child in previewRoot.GetComponentsInChildren<Transform>(true))child.gameObject.layer=previewLayer;
                SetStoryActorExpression(actor,"Danke, du hast uns gerettet.");
                Camera camera=cameraObject.AddComponent<Camera>();
                camera.cullingMask=1<<previewLayer;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.025f,.035f,.05f);
                camera.nearClipPlane=.03f;
                camera.farClipPlane=8f;
                camera.fieldOfView=42f;
                Light key=lightObject.AddComponent<Light>();
                key.cullingMask=1<<previewLayer;
                key.type=LightType.Directional;
                key.intensity=1.4f;
                key.color=new Color(1f,.88f,.72f);
                key.transform.rotation=Quaternion.Euler(35f,-28f,0f);
                Vector3 target=actor.position+new Vector3(0f,1.24f,-.04f);
                Vector3 position=target+new Vector3(0f,.035f,-.8f);
                string path=Path.Combine(VisualCaptureDirectory,"story-actor-expression-warm-closeup.png");
                Directory.CreateDirectory(VisualCaptureDirectory);
                CaptureView(camera,position,target,path);
                Debug.Log("Story-actor warm-expression closeup captured with separate animated mouth corners.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(previewRoot);
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(lightObject);
            }
        }

        private static void SetStoryActorExpression(Transform actor,string text)
        {
            Type type=typeof(GameBootstrap).Assembly.GetType("Aetherfall.Campaign.StoryActorPerformance");
            Component performance=type!=null?actor.GetComponent(type):null;
            MethodInfo setEmotion=type?.GetMethod("SetEmotion",BindingFlags.Instance|BindingFlags.NonPublic);
            MethodInfo applyPose=type?.GetMethod("ApplyFacialPose",BindingFlags.Instance|BindingFlags.NonPublic);
            FieldInfo amount=type?.GetField("expressionAmount",BindingFlags.Instance|BindingFlags.NonPublic);
            if(!performance||setEmotion==null||applyPose==null||amount==null)
                throw new InvalidOperationException("The story actor expression preview is unavailable.");
            setEmotion.Invoke(performance,new object[]{text});
            amount.SetValue(performance,1f);
            applyPose.Invoke(performance,new object[]{Quaternion.identity});
        }

        public static void ValidateStoryActorHandGeometry()
        {
            var previewRoot=new GameObject("Temporary story actor hand preview");
            try
            {
                CreateStoryActorHandPreview(previewRoot.transform,Vector3.zero);
                Debug.Log("Story-actor geometry validated: eight fingers, two thumbs, two mouth corners, no enabled colliders.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(previewRoot);
            }
        }

        private static void CaptureStoryActorHand(Camera camera,string output)
        {
            var previewRoot=new GameObject("Temporary story actor hand preview");
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            try
            {
                Vector3 actorPosition=new Vector3(4096f,0f,4096f);
                var actor=CreateStoryActorHandPreview(previewRoot.transform,actorPosition);
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                Vector3 handTarget=actor.position+new Vector3(-.425f,.31f,-.04f);
                CaptureView(camera,handTarget+new Vector3(-.25f,.08f,-.68f),handTarget,
                    Path.Combine(output,"story-actor-hand-closeup.png"));
                Debug.Log("Production story-actor hands captured: eight fingers, two thumbs, no enabled colliders.");
            }
            finally
            {
                if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
                UnityEngine.Object.DestroyImmediate(previewRoot);
            }
        }

        private static void CaptureRegionalDetails(Camera camera,string output)
        {
            const string namePrefix="Regionaldetail_";
            const int regionCount=5;
            var placements=new HashSet<int>[regionCount];
            var placementBounds=new Bounds[regionCount,30];
            var hasPlacementBounds=new bool[regionCount,30];
            for(int region=0;region<placements.Length;region++)placements[region]=new HashSet<int>();
            foreach(var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if(!renderer||!renderer.gameObject.name.StartsWith(namePrefix,StringComparison.Ordinal))continue;
                string[] parts=renderer.gameObject.name.Split('_');
                if(parts.Length<4||!int.TryParse(parts[1],out int region)||region<0||region>=placements.Length||
                   !int.TryParse(parts[2],out int placement)||placement<0||placement>=30)
                    throw new InvalidOperationException($"Unexpected regional detail identity: {renderer.gameObject.name}.");
                Collider collider=renderer.GetComponent<Collider>();
                if(collider&&collider.enabled)
                    throw new InvalidOperationException($"Regional detail unexpectedly has an active collider: {renderer.gameObject.name}.");
                placements[region].Add(placement);
                if(hasPlacementBounds[region,placement])placementBounds[region,placement].Encapsulate(renderer.bounds);
                else
                {
                    placementBounds[region,placement]=renderer.bounds;
                    hasPlacementBounds[region,placement]=true;
                }
            }
            var captureBounds=new Bounds[regionCount];
            var capturePlacements=new int[regionCount];
            var captureSizes=new float[regionCount];
            for(int region=0;region<regionCount;region++)
            {
                capturePlacements[region]=-1;
                for(int placement=0;placement<30;placement++)
                {
                    if(!hasPlacementBounds[region,placement])continue;
                    float size=placementBounds[region,placement].extents.sqrMagnitude;
                    if(capturePlacements[region]>=0&&size<=captureSizes[region])continue;
                    capturePlacements[region]=placement;
                    captureBounds[region]=placementBounds[region,placement];
                    captureSizes[region]=size;
                }
            }
            int totalPlacements=0;
            for(int region=0;region<regionCount;region++)
            {
                if(placements[region].Count==0||capturePlacements[region]<0)
                    throw new InvalidOperationException($"No safe regional details were generated in biome {region}.");
                totalPlacements+=placements[region].Count;
                Debug.Log($"Regional details biome {region}: {placements[region].Count} safe placements; " +
                    $"capturing grouped placement {capturePlacements[region]}.");
            }
            if(totalPlacements>30)throw new InvalidOperationException($"Regional details exceeded the world cap: {totalPlacements}.");
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool viewmodelWasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            try
            {
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                for(int region=0;region<regionCount;region++)
                {
                    Bounds bounds=captureBounds[region];
                    float distance=Mathf.Max(6f,bounds.extents.magnitude*3.2f);
                    Vector3 target=bounds.center;
                    Vector3 position=target+new Vector3(distance*.45f,distance*.25f,-distance);
                    CaptureView(camera,position,target,Path.Combine(output,$"regional-detail-zone-{region}.png"),includeCulledWorld:true);
                }
            }
            finally
            {
                if(viewmodel)viewmodel.gameObject.SetActive(viewmodelWasActive);
            }
        }

        private static void CaptureViewWithoutViewmodel(Camera camera,Vector3 position,Vector3 target,string path,
            Vector3? viewUp=null,bool includeCulledWorld=false,int width=1280,int height=720,bool prepareLandscape=true)
        {
            Transform viewmodel=camera.transform.Find("PlayerViewmodelRig");
            bool wasActive=viewmodel&&viewmodel.gameObject.activeSelf;
            try
            {
                if(viewmodel)viewmodel.gameObject.SetActive(false);
                CaptureView(camera,position,target,path,viewUp,includeCulledWorld,width,height,prepareLandscape);
            }
            finally
            {
                if(viewmodel)viewmodel.gameObject.SetActive(wasActive);
            }
        }

        private static void CaptureView(Camera camera,Vector3 position,Vector3 target,string path,
            Vector3? viewUp=null,bool includeCulledWorld=false,int width=1280,int height=720,bool prepareLandscape=true)
        {
            if(width<16||height<16||width>SystemInfo.maxTextureSize||height>SystemInfo.maxTextureSize)
                throw new ArgumentOutOfRangeException(nameof(width),$"Capture dimensions {width}x{height} exceed the current graphics limit.");
            // A moved inspection camera is not the player. Load the real nearby landscape for
            // this capture, then release the extra cells. Isolated previews keep their own scope.
            using var cameraLandscape=prepareLandscape&&includeCulledWorld&&WildLandscapeStreamer.Instance
                ? WildLandscapeStreamer.Instance.PrepareCaptureAt(target,120f) : null;
            var previousPosition = camera.transform.position;
            var previousRotation = camera.transform.rotation;
            var previousTarget = camera.targetTexture;
            RenderTexture previousActive=RenderTexture.active;
            var capture = new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);
            var image = new Texture2D(width,height,TextureFormat.RGBA32,false);
            try
            {
                camera.transform.position = position;
                GroundMicroDetail.RefreshForCamera(position);
                Vector3 lookDirection=(target-position).normalized;
                camera.transform.rotation = Quaternion.LookRotation(lookDirection,viewUp??Vector3.up);
                Light light=null;
                foreach(Light candidate in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if(candidate&&candidate.type==LightType.Directional){light=candidate;break;}
                var pipeline=UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
                var evidence=new WorldCaptureEvidence
                {
                    file=Path.GetFileName(path),renderPipeline=pipeline?pipeline.GetType().Name:"Built-in",
                    graphicsDevice=SystemInfo.graphicsDeviceType+" / "+SystemInfo.graphicsDeviceName,
                    cameraPosition=position,target=target,cameraRotation=camera.transform.rotation,
                    fieldOfView=camera.fieldOfView,width=width,height=height,
                    wetness=Shader.GetGlobalFloat("_AetherfallWeatherWetness"),wind=Shader.GetGlobalVector("_AetherfallWind"),
                    referenceMaterialBlend=Shader.GetGlobalFloat("_AetherfallReferenceMaterialBlend"),
                    mainLightDirection=light?light.transform.forward:Vector3.zero,
                    mainLightColor=light?light.color:Color.black,mainLightIntensity=light?light.intensity:0f
                };
                CaptureEvidence.Add(evidence);
                PersistCaptureEvidence();
                if(path.EndsWith("night-sky.png",StringComparison.Ordinal))
                    Debug.Log($"Night sky camera alignment dot={Vector3.Dot(camera.transform.forward,lookDirection):F4}, requested={lookDirection}, forward={camera.transform.forward}.");
                camera.targetTexture = capture;
                if(includeCulledWorld&&prepareLandscape)RenderWorldIncludingCulledGroups(camera);
                else if(includeCulledWorld)RenderWorldAtInspectionCamera(camera);
                else camera.Render();
                RenderTexture.active = capture;
                image.ReadPixels(new Rect(0f,0f,capture.width,capture.height),0,0);
                image.Apply(false, false);
                RenderTexture.active = previousActive;
                Color32[] pixels = image.GetPixels32();
                Color32 first = pixels[0];
                int different = 0;
                int sampleStep=Mathf.Max(1,pixels.Length/4096);
                for (int i = 0; i < pixels.Length; i += sampleStep)
                    if (pixels[i].r != first.r || pixels[i].g != first.g || pixels[i].b != first.b) different++;
                if (different < 24) throw new InvalidOperationException("Rendered scene is blank or nearly uniform: " + path);
                File.WriteAllBytes(path, image.EncodeToPNG());
                evidence.fileSha256=FileSha256(path);
                PersistCaptureEvidence();
                Debug.Log($"Captured {path} ({capture.width}x{capture.height}, {different} varied samples).");
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.transform.position = previousPosition;
                GroundMicroDetail.RefreshForCamera(previousPosition);
                camera.transform.rotation = previousRotation;
                RenderTexture.active = previousActive;
                capture.Release();
                UnityEngine.Object.DestroyImmediate(capture);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        [Serializable] private sealed class MeadowCaptureRecord
        {
            public string role,file,fileSha256,renderPipeline,graphicsDevice;
            public Vector3 cameraPosition,target,mainLightDirection;
            public Quaternion cameraRotation;
            public float fieldOfView,wetness,windStrength,mainLightIntensity;
            public Vector4 wind;
            public Color mainLightColor;
            public int width,height;
        }
        [Serializable] private sealed class MeadowManifest
        {
            public string status,commit,unityVersion,scene,graphicsDevice,seed,timeOfDay,weather,notes;
            public int width,height;
            public float fieldOfView;
            public List<MeadowCaptureRecord> captures=new List<MeadowCaptureRecord>();
            public List<string> activeMaterials=new List<string>();
            public List<string> activeShaders=new List<string>();
            public List<string> terrainTextures=new List<string>();
        }
        [Serializable] private sealed class MeadowViewSpec
        {
            public string role;
            public Vector3 position,target;
            public float wetness;
            public string note;
        }

        private static bool TryMeadowCandidate(float x,float z,out WorldSurfaceSample sample)
        {
            sample=default;
            if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(x,z,out sample))return false;
            if(sample.VegetationDensity<.12f||sample.RoadMask>.10f||sample.ShoreDistance<5f||
               sample.Normal.y<.82f)return false;
            return true;
        }

        private static Vector3 GroundPoint(float x,float z)
        {
            if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(x,z,out var sample))
                throw new InvalidOperationException($"No terrain sample at {x},{z}.");
            return new Vector3(x,sample.Height,z);
        }

        private static Vector3 FindMeadowLocation(System.Func<float,float,WorldSurfaceSample,float> score,float step=18f)
        {
            float best=-1f;Vector3 bestPoint=default;
            for(float z=Aetherfall.Campaign.WorldAtlas.MinZ+24f;z<Aetherfall.Campaign.WorldAtlas.MaxZ-24f;z+=step)
            for(float x=Aetherfall.Campaign.WorldAtlas.MinX+24f;x<Aetherfall.Campaign.WorldAtlas.MaxX-24f;x+=step)
            {
                if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(x,z,out var sample))continue;
                if(sample.VegetationDensity<.08f||sample.RoadMask>.06f||sample.ShoreDistance<8f||sample.Normal.y<.84f)continue;
                float value=score(x,z,sample);
                if(value<=best)continue;
                best=value;bestPoint=new Vector3(x,sample.Height,z);
            }
            if(best<0f)throw new InvalidOperationException("No suitable meadow location found.");
            return bestPoint;
        }

        private static Vector3 FindSlopeLocation(out Vector3 uphill)
        {
            float best=-1f;Vector3 bestPoint=default;uphill=Vector3.up;
            for(float z=Aetherfall.Campaign.WorldAtlas.MinZ+30f;z<Aetherfall.Campaign.WorldAtlas.MaxZ-30f;z+=16f)
            for(float x=Aetherfall.Campaign.WorldAtlas.MinX+30f;x<Aetherfall.Campaign.WorldAtlas.MaxX-30f;x+=16f)
            {
                if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(x,z,out var sample))continue;
                if(sample.VegetationDensity<.20f||sample.RoadMask>.06f||sample.ShoreDistance<8f)continue;
                float slope=1f-sample.Normal.y;
                if(slope<.05f||slope>.22f)continue;
                float value=sample.VegetationDensity*slope;
                if(value<=best)continue;
                best=value;bestPoint=new Vector3(x,sample.Height,z);
                Vector3 horizontal=new Vector3(-sample.Normal.x,0f,-sample.Normal.z);
                uphill=horizontal.sqrMagnitude>1e-5f?horizontal.normalized:Vector3.forward;
            }
            if(best<0f)throw new InvalidOperationException("No suitable meadow slope found.");
            return bestPoint;
        }

        private static Vector3 FindPathEdgeLocation(out Vector3 roadTarget)
        {
            for(float z=Aetherfall.Campaign.WorldAtlas.MinZ+30f;z<Aetherfall.Campaign.WorldAtlas.MaxZ-30f;z+=14f)
            for(float x=Aetherfall.Campaign.WorldAtlas.MinX+30f;x<Aetherfall.Campaign.WorldAtlas.MaxX-30f;x+=14f)
            {
                if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(x,z,out var road))continue;
                if(road.RoadMask<.45f||road.ShoreDistance<6f)continue;
                for(int i=0;i<12;i++)
                {
                    float a=i*Mathf.PI*2f/12f;
                    float dx=Mathf.Cos(a),dz=Mathf.Sin(a);
                    float ex=x+dx*4.5f,ez=z+dz*4.5f;
                    if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(ex,ez,out var edge))continue;
                    if(edge.RoadMask>.05f||edge.VegetationDensity<.22f||edge.ShoreDistance<5f||edge.Normal.y<.82f)continue;
                    roadTarget=new Vector3(x,road.Height+.05f,z);
                    return new Vector3(ex,edge.Height,ez);
                }
            }
            throw new InvalidOperationException("No meadow road edge found.");
        }

        private static void SetMeadowLighting(float wetness)
        {
            Shader.SetGlobalFloat("_AetherfallWeatherWetness",wetness);
            Shader.SetGlobalVector("_AetherfallWind",new Vector4(.6f,.8f,.35f,0f));
        }

        private static void CaptureMeadowView(Camera camera,string role,Vector3 position,Vector3 target,float wetness,string output,
            MeadowManifest manifest,string note="")
        {
            SetMeadowLighting(wetness);
            using var landscape=WildLandscapeStreamer.Instance?WildLandscapeStreamer.Instance.PrepareWorldCamera(position):null;
            using var meadow=MeadowRenderer.PrepareWorldCamera(position);
            string path=Path.Combine(output,role+"-4k.png");
            CaptureViewWithoutViewmodel(camera,position,target,path,includeCulledWorld:true,width:3840,height:2160,prepareLandscape:false);
            WorldCaptureEvidence evidence=CaptureEvidence[CaptureEvidence.Count-1];
            manifest.captures.Add(new MeadowCaptureRecord
            {
                role=role,file=Path.GetFileName(path),fileSha256=evidence.fileSha256,
                renderPipeline=evidence.renderPipeline,graphicsDevice=evidence.graphicsDevice,
                cameraPosition=evidence.cameraPosition,target=evidence.target,cameraRotation=evidence.cameraRotation,
                fieldOfView=evidence.fieldOfView,width=evidence.width,height=evidence.height,
                wetness=evidence.wetness,wind=evidence.wind,windStrength=evidence.wind.z,
                mainLightDirection=evidence.mainLightDirection,mainLightColor=evidence.mainLightColor,
                mainLightIntensity=evidence.mainLightIntensity
            });
            Debug.Log($"MEADOW_VIEW_CAPTURED role={role} position={position} target={target} wetness={wetness} note={note}");
        }

        private static void CaptureMeadowAcceptanceCore(Camera camera)
        {
            if(SceneManager.GetActiveScene().name!="MainWorld"||!UnityEngine.Object.FindFirstObjectByType<MeadowRenderer>()||
               !Aetherfall.Campaign.WorldAtlas.SampleSurface(0f,0f,out _))
                throw new InvalidOperationException("MainWorld meadow acceptance requires the generated MainWorld.");
            string output=MeadowAcceptanceDirectory;
            Directory.CreateDirectory(output);
            var manifest=new MeadowManifest
            {
                status="MEADOW_CAPTURE_TECHNICAL_PASS_VISUAL_REVIEW_REQUIRED",
                commit=Environment.GetEnvironmentVariable("AETHERFALL_CAPTURE_COMMIT")??"not-recorded",
                unityVersion=Application.unityVersion,scene=SceneManager.GetActiveScene().path,
                graphicsDevice=SystemInfo.graphicsDeviceType+" / "+SystemInfo.graphicsDeviceName,
                seed="0x4D454144",timeOfDay="fixed noon daylight",
                weather="dry for main views; wet closeup for wetness continuity",
                notes="Real MainWorld RenderTexture captures. Visual quality and Android FPS remain subject to user review and device testing.",
                width=3840,height=2160,fieldOfView=60f
            };
            float previousFov=camera.fieldOfView;
            camera.fieldOfView=60f;
            // Audit active runtime materials, shaders and terrain texture bindings actually used in MainWorld.
            var seenMaterials=new HashSet<string>();var seenShaders=new HashSet<string>();var seenTextures=new HashSet<string>();
            foreach(var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if(!renderer)continue;
                foreach(var material in renderer.sharedMaterials)
                {
                    if(!material)continue;
                    seenMaterials.Add(material.name);
                    if(material.shader)seenShaders.Add(material.shader.name);
                    if(!renderer.gameObject.name.StartsWith("Begehbares Gelände",StringComparison.Ordinal))continue;
                    foreach(string property in material.GetTexturePropertyNames())
                    {
                        Texture texture=material.GetTexture(property);
                        if(texture)seenTextures.Add(property+":"+texture.name);
                    }
                }
            }
            manifest.activeMaterials.AddRange(seenMaterials);manifest.activeMaterials.Sort();
            manifest.activeShaders.AddRange(seenShaders);manifest.activeShaders.Sort();
            manifest.terrainTextures.AddRange(seenTextures);manifest.terrainTextures.Sort();

            Vector3 dense=FindMeadowLocation((x,z,s)=>s.VegetationDensity*(.65f+Mathf.PerlinNoise(x*.04f+31f,z*.04f+71f)));
            Vector3 dry=FindMeadowLocation((x,z,s)=>{
                int region=DynamicWeatherAndZones.GetZone(new Vector3(x,s.Height,z));
                return (region==2||s.Moisture<.28f)?s.VegetationDensity*1.5f:s.VegetationDensity*.1f;});
            Vector3 mown=FindMeadowLocation((x,z,s)=>{
                float mg=Mathf.PerlinNoise(x*.008f+17f,z*.008f+59f);
                int region=DynamicWeatherAndZones.GetZone(new Vector3(x,s.Height,z));
                return (region!=2&&mg>.52f)?s.VegetationDensity*(.5f+mg):s.VegetationDensity*.05f;});
            Vector3 unmown=FindMeadowLocation((x,z,s)=>{
                float mg=Mathf.PerlinNoise(x*.008f+17f,z*.008f+59f);
                int region=DynamicWeatherAndZones.GetZone(new Vector3(x,s.Height,z));
                return (region!=2&&mg<.48f)?s.VegetationDensity*(1.2f-mg):s.VegetationDensity*.05f;});
            Vector3 slopePoint=FindSlopeLocation(out Vector3 uphill);
            Vector3 pathEdge=FindPathEdgeLocation(out Vector3 roadTarget);
            Vector3 viewDir=new Vector3(.42f,0f,.91f).normalized;
            Vector3 nearPos=dense+Vector3.up*.30f;
            Vector3 eyePos=dense+Vector3.up*1.65f;
            Vector3 slopePos=slopePoint+Vector3.up*1.65f;

            var views=new List<MeadowViewSpec>();
            views.Add(new MeadowViewSpec{role="01-near-0.3m",position=nearPos,target=nearPos+viewDir*6f+Vector3.up*.10f,wetness=0f,note="Baseline pair: close meadow at 0.3 m camera height."});
            views.Add(new MeadowViewSpec{role="02-player-eye-1.65m",position=eyePos,target=eyePos+viewDir*9f-Vector3.up*.25f,wetness=0f,note="Baseline pair: player eye height 1.65 m."});
            views.Add(new MeadowViewSpec{role="03-slope-far-1.65m",position=slopePos,target=slopePos+uphill*8f-Vector3.up*.15f,wetness=0f,note="Baseline pair: meadow slope/far view at 1.65 m."});
            views.Add(new MeadowViewSpec{role="04-blade-soil-closeup",position=dense+viewDir*0.55f+Vector3.up*.38f,target=dense+Vector3.up*.10f,wetness=0f,note="Closeup of blade structure and soil between tufts."});
            views.Add(new MeadowViewSpec{role="05-dense-meadow",position=eyePos,target=eyePos+new Vector3(-.72f,0f,.69f)*12f-Vector3.up*.35f,wetness=0f,note="Dense meadow view across foreground and midfield."});
            views.Add(new MeadowViewSpec{role="06-dry-meadow",position=dry+Vector3.up*1.65f,target=dry+Vector3.up*1.30f+viewDir*11f,wetness=0f,note="Dry regional meadow with straw tones."});
            views.Add(new MeadowViewSpec{role="07-mown-meadow",position=mown+Vector3.up*1.65f,target=mown+Vector3.up*1.15f+viewDir*10f,wetness=0f,note="Short dense mown meadow."});
            views.Add(new MeadowViewSpec{role="08-path-edge",position=pathEdge+Vector3.up*1.25f,target=roadTarget+Vector3.up*.15f,wetness=0f,note="Meadow edge meeting the existing road mask."});
            views.Add(new MeadowViewSpec{role="09-slope",position=slopePos,target=slopePos+uphill*12f-Vector3.up*.45f,wetness=0f,note="Slope contact and vegetation transition."});
            views.Add(new MeadowViewSpec{role="10-lod-transition",position=eyePos,target=eyePos+viewDir*35f-Vector3.up*.8f,wetness=0f,note="Near to mid/far LOD transition across meadow."});
            views.Add(new MeadowViewSpec{role="11-player-horizon",position=eyePos,target=eyePos+viewDir*28f+Vector3.up*1.4f,wetness=0f,note="Player perspective with meadow horizon."});
            views.Add(new MeadowViewSpec{role="12-unmown-tall",position=unmown+Vector3.up*1.65f,target=unmown+Vector3.up*1.35f+viewDir*11f,wetness=0f,note="Tall heterogeneous unmown meadow."});
            views.Add(new MeadowViewSpec{role="13-wet-meadow",position=eyePos,target=eyePos+viewDir*10f-Vector3.up*.25f,wetness=1f,note="Wet meadow under dry-grass structure with active wetness."});
            views.Add(new MeadowViewSpec{role="14-closeup-dry-soil",position=dry+new Vector3(.48f,.34f,-.42f),target=dry+Vector3.up*.08f,wetness=0f,note="Dry soil and straw detail closeup."});
            foreach(var view in views)
                CaptureMeadowView(camera,view.role,view.position,view.target,view.wetness,output,manifest,view.note);
            camera.fieldOfView=previousFov;
            manifest.status="MEADOW_CAPTURE_TECHNICAL_PASS_VISUAL_REVIEW_REQUIRED";
            File.WriteAllText(Path.Combine(output,"manifest.json"),JsonUtility.ToJson(manifest,true));
            SessionState.SetBool(MeadowSessionKey,false);
            SessionState.SetBool(CaptureSessionKey,false);
            EditorApplication.update-=CaptureGameplayFrame;
            Debug.Log("MEADOW_ACCEPTANCE_CAPTURE_PASS: "+output);
            if(Application.isBatchMode)EditorApplication.Exit(0);
            else EditorApplication.ExitPlaymode();
        }

        [Serializable] private sealed class CompleteWorldPreviewEvidence
        {
            public string status,commit,unityVersion,scene,coverageSha256,review,device;
            public int terrainTiles,roads,waterMeshes,wildlifeHabitats;
            public bool settlementRoutesValidated;
            public List<WorldCaptureEvidence> captures=new List<WorldCaptureEvidence>();
        }

        private static void CaptureCompleteWorldCore(Camera camera)
        {
            if(SceneManager.GetActiveScene().name!="MainWorld"||!WildLandscapeStreamer.Instance||
                !UnityEngine.Object.FindFirstObjectByType<MeadowRenderer>()||
                !UnityEngine.Object.FindFirstObjectByType<WildlifePopulation>()||!SettlementLife.Instance)
                throw new InvalidOperationException("The generated MainWorld is missing an integrated world subsystem.");

            var evidence=new CompleteWorldPreviewEvidence
            {
                commit=Environment.GetEnvironmentVariable("AETHERFALL_CAPTURE_COMMIT")??"not-recorded",
                unityVersion=Application.unityVersion,scene=SceneManager.GetActiveScene().path,
                review="Technical mesh/capture checks only; visual approval and device performance NOT_RUN.",
                device=SystemInfo.graphicsDeviceType+" / "+SystemInfo.graphicsDeviceName
            };
            var terrain=GameObject.Find("Begehbares Gelände");
            if(!terrain)throw new InvalidOperationException("MainWorld terrain missing.");
            foreach(var filter in terrain.GetComponentsInChildren<MeshFilter>())
            {
                if(!filter.sharedMesh||filter.sharedMesh.vertexCount<=0||
                   !filter.GetComponent<MeshRenderer>()||!filter.GetComponent<MeshCollider>()||
                   filter.GetComponent<MeshCollider>().sharedMesh!=filter.sharedMesh)
                    throw new InvalidOperationException("Terrain visual/collision mismatch: "+filter.name);
                evidence.terrainTiles++;
            }
            MeshFilter road=null,water=null;
            foreach(var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                if(!filter.sharedMesh||filter.sharedMesh.vertexCount<=0)continue;
                if(filter.name.StartsWith("Trasse ",StringComparison.Ordinal))
                {
                    if(!filter.GetComponent<MeshCollider>()||filter.GetComponent<MeshCollider>().sharedMesh!=filter.sharedMesh)
                        throw new InvalidOperationException("Road visual/collision mismatch: "+filter.name);
                    evidence.roads++;if(!road||string.CompareOrdinal(filter.name,road.name)<0)road=filter;
                }
                else if(filter.name.StartsWith("Südliches Gewässernetz",StringComparison.Ordinal))
                {
                    evidence.waterMeshes++;if(!water||string.CompareOrdinal(filter.name,water.name)<0)water=filter;
                }
            }
            var settlements=UnityEngine.Object.FindFirstObjectByType<SettlementLife>();
            // The real settlement routes and life subsystem are already initialized by
            // GameBootstrap; validate the actual routes rather than staging a facade.
            settlements.VerifyCourtyardRoutes();
            evidence.settlementRoutesValidated=true;
            WildlifePopulation.Instance.VerifyHabitatRecords();
            evidence.wildlifeHabitats=WildlifePopulation.Instance.PlannedCount;
            if(evidence.terrainTiles<=0||!road||!water||!water.GetComponent<MeshRenderer>())
                throw new InvalidOperationException("Integrated terrain, roads or water are missing.");

            var coverage=WildLandscapeStreamer.Instance.AuditCompleteWorld();
            string output=VisualCaptureDirectory,coveragePath=Path.Combine(output,"complete-world-coverage.json");
            File.WriteAllText(coveragePath,JsonUtility.ToJson(coverage,true));
            evidence.coverageSha256=FileSha256(coveragePath);
            Debug.Log($"WORLD_COVERAGE_PASS sectors={coverage.sectors.Length}, cells={coverage.generatedCells}/{coverage.eligibleCells}, "+
                $"trees={coverage.trees}, rocks={coverage.rocks}, grass={coverage.grassBlades}, ferns={coverage.ferns}, shrubs={coverage.shrubs}, flowers={coverage.flowers}");

            for(int region=0;region<coverage.regionalGrassPoints.Length;region++)
                CaptureWorldLocation(camera,coverage.regionalGrassPoints[region]+Vector3.up*.45f,
                    Path.Combine(output,$"world-region-{region:00}-4k.png"));
            CaptureWorldLocation(camera,coverage.treePoint+Vector3.up*2.7f,Path.Combine(output,"world-forest-4k.png"));
            CaptureWorldLocation(camera,coverage.rockPoint+Vector3.up*.8f,Path.Combine(output,"world-rocks-4k.png"));

            // Pick actual vertices from the production road and water meshes, not
            // invented points on a staged plane.
            Vector3 roadTarget=road.transform.TransformPoint(road.sharedMesh.vertices[road.sharedMesh.vertexCount/2]);
            Vector3 waterTarget=default;
            float closestShore=float.PositiveInfinity;
            foreach(Vector3 local in water.sharedMesh.vertices)
            {
                Vector3 candidate=water.transform.TransformPoint(local);
                if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(candidate.x,candidate.z,out var sample))continue;
                float shore=Mathf.Abs(sample.ShoreDistance);
                if(shore>=closestShore)continue;
                closestShore=shore;waterTarget=candidate;
            }
            if(float.IsPositiveInfinity(closestShore))throw new InvalidOperationException("No real water shore sample.");
            CaptureWorldLocation(camera,roadTarget+Vector3.up*.1f,Path.Combine(output,"world-road-4k.png"));
            CaptureWorldLocation(camera,waterTarget,Path.Combine(output,"world-water-4k.png"),true);
            evidence.captures.AddRange(CaptureEvidence);
            if(evidence.captures.Count!=9||evidence.captures.Exists(c=>string.IsNullOrEmpty(c.fileSha256)))
                throw new InvalidOperationException("Complete world preview is missing verified image data.");
            evidence.status="WORLD_PREVIEW_TECHNICAL_PASS";
            File.WriteAllText(Path.Combine(output,"complete-world-preview.json"),JsonUtility.ToJson(evidence,true));
            SessionState.SetBool(CompleteWorldSessionKey,false);
            SessionState.SetBool(CaptureSessionKey,false);
            EditorApplication.update-=CaptureGameplayFrame;
            Debug.Log("COMPLETE_WORLD_PREVIEW_PASS: "+output);
            if(Application.isBatchMode)EditorApplication.Exit(0);
            else EditorApplication.ExitPlaymode();
        }

        private static void CaptureWorldLocation(Camera camera,Vector3 target,string path,bool water=false)
        {
            // Search grounded inspection positions in a deterministic order, first
            // checking terrain and then the actual resident colliders. No camera below ground.
            float[] distances=water?new[]{12f,24f,48f,96f,180f}:new[]{12f,18f,28f,42f};
            foreach(float distance in distances)
            for(int i=0;i<8;i++)
            {
                float angle=i*Mathf.PI/4f;
                Vector3 position=target+new Vector3(Mathf.Cos(angle)*distance,0f,Mathf.Sin(angle)*distance);
                if(!Aetherfall.Campaign.WorldAtlas.SampleSurface(position.x,position.z,out var surface)||
                    surface.ShoreDistance<2f||surface.Normal.y<.65f)continue;
                position.y=surface.Height+2.35f;
                using var landscape=WildLandscapeStreamer.Instance.PrepareWorldCamera(position);
                if(Physics.CheckSphere(position,.45f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                using var meadow=MeadowRenderer.PrepareWorldCamera(position);
                CaptureViewWithoutViewmodel(camera,position,target,path,includeCulledWorld:true,
                    width:3840,height:2160,prepareLandscape:false);
                return;
            }
            throw new InvalidOperationException("No dry and collider-clear camera position for "+path);
        }

        private static void RenderWorldAtInspectionCamera(Camera camera)
        {
            const BindingFlags staticPrivate=BindingFlags.Static|BindingFlags.NonPublic;
            const BindingFlags instancePrivate=BindingFlags.Instance|BindingFlags.NonPublic;
            Type rangeType=typeof(GameBootstrap).Assembly.GetType("Aetherfall.World.WorldRenderRange");
            object range=rangeType?.GetProperty("Instance",staticPrivate)?.GetValue(null);
            MethodInfo render=rangeType?.GetMethod("RenderInspection",instancePrivate);
            if(range==null||render==null)throw new InvalidOperationException("Inspection render range unavailable.");
            render.Invoke(range,new object[]{camera});
        }

        private static void RenderWorldIncludingCulledGroups(Camera camera)
        {
            const BindingFlags staticPrivate=BindingFlags.Static|BindingFlags.NonPublic;
            const BindingFlags instancePrivate=BindingFlags.Instance|BindingFlags.NonPublic;
            Type rangeType=typeof(GameBootstrap).Assembly.GetType("Aetherfall.World.WorldRenderRange");
            PropertyInfo instanceProperty=rangeType?.GetProperty("Instance",staticPrivate);
            MethodInfo render=rangeType?.GetMethod("RenderAtlas",instancePrivate);
            object range=instanceProperty?.GetValue(null);
            if(range==null||render==null)throw new InvalidOperationException("World-render capture scope is unavailable.");
            render.Invoke(range,new object[]{camera});
        }
    }
}
