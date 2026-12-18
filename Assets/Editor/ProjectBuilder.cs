using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Aetherfall.Core;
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

        static ProjectBuilder()
        {
            EditorApplication.playModeStateChanged += PlayModeChanged;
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
            VerifyAndroidJdkSecurity();
            DialogueVoice.ValidatePackagedVoices();
            foreach (string shaderName in new[] { "GroundSurface", "SurfaceWater", "WeatheredRock", "Vegetation", "RegionalSky" })
            {
                var shader = Resources.Load<Shader>(shaderName);
                if (!shader)
                    throw new InvalidOperationException($"Pflichtshader fehlt: {shaderName}");
                if (ShaderUtil.ShaderHasError(shader))
                    throw new InvalidOperationException($"Shader-Importfehler: {shaderName}");
            }
            if (!File.Exists(ScenePath)) GenerateScene();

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

        [MenuItem("Aetherfall/2. Capture rendered gameplay views")]
        public static void CaptureGameplayViews()
        {
            if (!File.Exists(ScenePath)) throw new FileNotFoundException("Die Startszene fehlt.", ScenePath);
            SessionState.SetBool(CaptureSessionKey, true);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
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

            foreach(string shaderName in new[]{"GroundSurface","SurfaceWater","WeatheredRock","Vegetation","RegionalSky"})
            {
                Shader shader=Resources.Load<Shader>(shaderName);
                if(shader&& !ShaderUtil.ShaderHasError(shader))continue;
                SessionState.SetBool(CaptureSessionKey,false);
                Debug.LogError($"Gameplay-capture blocked by shader import error: {shaderName}.");
                EditorApplication.Exit(9);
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
            CaptureProceduralTreePreview(camera,output);
            CaptureFacadeCloseup(camera,output);
            CaptureWeatherMaterialComparison(camera,firstPersonPosition,firstPersonTarget,output);
            CaptureWaterMaterialComparison(camera,output);
            CaptureRockWeatherComparison(camera,output);
            CaptureRoadWeatherComparison(camera,output);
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
            if(captured)Debug.Log("Night sky captured after live clock, moon phase and lighting updates.");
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
                Vector3 roadDirection=road.transform.forward;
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
            const BindingFlags staticPrivate=BindingFlags.Static|BindingFlags.NonPublic;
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
                if(filter.sharedMesh.vertexCount<100||filter.sharedMesh.vertexCount>=65000||filter.GetComponent<Collider>())
                    throw new InvalidOperationException($"Regional undergrowth mesh is empty or unexpectedly collidable: {filter.name}.");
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

        private static void CaptureWeaponStyleViews(Camera camera,string output,Vector3 position,Vector3 target)
        {
            Transform rifle=camera?camera.transform.Find("PlayerViewmodelRig/ModularRifleMesh"):null;
            if(!rifle)throw new InvalidOperationException("The production camera rifle viewmodel is unavailable.");
            var styles=new Transform[5];
            var activeStates=new bool[5];
            for(int i=0;i<styles.Length;i++)
            {
                styles[i]=rifle.Find("WeaponStyle"+i);
                if(!styles[i]||styles[i].GetComponentsInChildren<Renderer>(true).Length<9)
                    throw new InvalidOperationException($"Weapon viewmodel style {i} is missing its detailed shell.");
                activeStates[i]=styles[i].gameObject.activeSelf;
            }
            try
            {
                for(int selected=0;selected<styles.Length;selected++)
                {
                    for(int i=0;i<styles.Length;i++)styles[i].gameObject.SetActive(i==selected);
                    string path=Path.Combine(output,$"weapon-viewmodel-{selected}.png");
                    CaptureView(camera,position,target,path);
                    Debug.Log($"Captured live camera viewmodel weapon style {selected} with {styles[selected].GetComponentsInChildren<Renderer>(true).Length} shell renderers.");
                }
            }
            finally
            {
                for(int i=0;i<styles.Length;i++)styles[i].gameObject.SetActive(activeStates[i]);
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

        private static void CaptureView(Camera camera, Vector3 position, Vector3 target, string path, Vector3? viewUp = null, bool includeCulledWorld = false)
        {
            var previousPosition = camera.transform.position;
            var previousRotation = camera.transform.rotation;
            var previousTarget = camera.targetTexture;
            var capture = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
            try
            {
                camera.transform.position = position;
                Vector3 lookDirection=(target-position).normalized;
                camera.transform.rotation = Quaternion.LookRotation(lookDirection,viewUp??Vector3.up);
                if(path.EndsWith("night-sky.png",StringComparison.Ordinal))
                    Debug.Log($"Night sky camera alignment dot={Vector3.Dot(camera.transform.forward,lookDirection):F4}, requested={lookDirection}, forward={camera.transform.forward}.");
                camera.targetTexture = capture;
                if(includeCulledWorld)RenderWorldIncludingCulledGroups(camera);
                else camera.Render();
                RenderTexture previousActive = RenderTexture.active;
                RenderTexture.active = capture;
                image.ReadPixels(new Rect(0f, 0f, capture.width, capture.height), 0, 0);
                image.Apply(false, false);
                RenderTexture.active = previousActive;
                Color32[] pixels = image.GetPixels32();
                Color32 first = pixels[0];
                int different = 0;
                for (int i = pixels.Length / 128; i < pixels.Length; i += pixels.Length / 128)
                    if (pixels[i].r != first.r || pixels[i].g != first.g || pixels[i].b != first.b) different++;
                if (different < 24) throw new InvalidOperationException("Rendered scene is blank or nearly uniform: " + path);
                File.WriteAllBytes(path, image.EncodeToPNG());
                Debug.Log($"Captured {path} ({capture.width}x{capture.height}, {different} varied samples).");
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.transform.position = previousPosition;
                camera.transform.rotation = previousRotation;
                RenderTexture.active = null;
                capture.Release();
                UnityEngine.Object.DestroyImmediate(capture);
                UnityEngine.Object.DestroyImmediate(image);
            }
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
