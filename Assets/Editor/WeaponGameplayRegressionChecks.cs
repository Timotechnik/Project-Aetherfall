using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Aetherfall.Core;
using Aetherfall.Graphics;
using Aetherfall.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aetherfall.Editor
{
    /// <summary>Isolated PlayMode proof for real weapon fire/reload and viewmodel captures.</summary>
    [InitializeOnLoad]
    public static class WeaponGameplayRegressionChecks
    {
        [Serializable]
        private sealed class WeaponEvidence
        {
            public int weapon;
            public string firePng, fireSha256, reloadPng, reloadSha256;
            public int ammoAfterFire, reloadClipBefore, reloadReserveBefore, ammoAfterReload, reserveAfterReload;
            public float reloadDuration, handDistance;
            public int activeStyle, armRenderers;
            public Vector3 gripCenter, palmCenter;
        }

        [Serializable]
        private sealed class EvidenceList
        {
            public string status = "running", error = "", unityVersion, graphicsDevice;
            public List<WeaponEvidence> entries = new List<WeaponEvidence>();
        }

        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private const string RunningKey = "Aetherfall.WeaponGameplay.Running";
        private static bool bootstrapQueued, bootstrapCompleted;
        private static readonly EvidenceList evidence = new EvidenceList();

        static WeaponGameplayRegressionChecks()
        {
            EditorApplication.playModeStateChanged += PlayModeChanged;
            // A domain reload reconstructs this class.  Restart only the isolated
            // fixture sequence; never reuse stale edit-mode object references.
            if (SessionState.GetBool(RunningKey, false) && EditorApplication.isPlayingOrWillChangePlaymode)
                QueueBootstrap();
        }
        private static GameObject fixture;
        private static PlayerController player;
        private static WeaponSystem weapons;
        private static WeaponVisualRuntime runtime;
        private static Camera camera;
        private static Transform rifle;
        private static string outputDirectory;
        private static string evidencePath;
        private static int weaponIndex, phase, readyFrames;
        private static bool initialized;
        private static float phaseStarted, runStarted, reloadClipBefore, reloadReserveBefore;
        private static WeaponEvidence current;

        [MenuItem("Aetherfall/14. Weapon real gameplay regression (PlayMode)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Run this check from edit mode.");
            outputDirectory = Path.GetFullPath(Environment.GetEnvironmentVariable("AETHERFALL_WEAPON_GAMEPLAY_DIR") ?? "build/weapon-gameplay");
            Directory.CreateDirectory(outputDirectory);
            evidencePath = Path.Combine(outputDirectory, "weapon-gameplay-evidence.json");
            evidence.entries.Clear();
            evidence.status = "running";
            evidence.error = "";
            evidence.unityVersion = Application.unityVersion;
            evidence.graphicsDevice = SystemInfo.graphicsDeviceType + " / " + SystemInfo.graphicsDeviceName;
            bootstrapQueued = bootstrapCompleted = false;
            SessionState.SetBool(RunningKey, true);

            // The fixture is created only after EnteredPlayMode.  This makes the
            // sequence independent of domain reload and avoids stale references.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            EditorApplication.EnterPlaymode();
        }

        private static void QueueBootstrap()
        {
            if (bootstrapQueued || bootstrapCompleted || !SessionState.GetBool(RunningKey, false) ||
                !EditorApplication.isPlayingOrWillChangePlaymode) return;
            bootstrapQueued = true;
            EditorApplication.delayCall += BootstrapPlayMode;
        }

        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(RunningKey, false))
                QueueBootstrap();
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update -= Tick;
                EditorApplication.delayCall -= BootstrapPlayMode;
                bootstrapQueued = false;
                // Domain reload can also emit this transition.  Clear the run
                // only after Unity has actually returned to edit mode.
                EditorApplication.delayCall += ClearStoppedRun;
            }
        }

        private static void ClearStoppedRun()
        {
            if (EditorApplication.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool(RunningKey, false);
            bootstrapQueued = bootstrapCompleted = false;
            EditorApplication.delayCall -= BootstrapPlayMode;
        }

        private static void BootstrapPlayMode()
        {
            bootstrapQueued = false;
            if (bootstrapCompleted || !SessionState.GetBool(RunningKey, false)) return;
            if (!EditorApplication.isPlaying)
            {
                QueueBootstrap();
                return;
            }
            bootstrapCompleted = true;
            try
            {
                if (string.IsNullOrEmpty(outputDirectory))
                {
                    outputDirectory = Path.GetFullPath(Environment.GetEnvironmentVariable("AETHERFALL_WEAPON_GAMEPLAY_DIR") ?? "build/weapon-gameplay");
                    Directory.CreateDirectory(outputDirectory);
                    evidencePath = Path.Combine(outputDirectory, "weapon-gameplay-evidence.json");
                }
                CreatePlayModeFixture();
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private static void CreatePlayModeFixture()
        {
            // Remove only objects owned by an earlier invocation of this test.
            foreach (var old in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))
                if (old.name == "Weapon gameplay fixture" || old.name == "Weapon gameplay GameManager" ||
                    old.name == "Weapon gameplay floor")
                    UnityEngine.Object.DestroyImmediate(old);

            var manager = new GameObject("Weapon gameplay GameManager");
            var managerComponent = manager.AddComponent<GameManager>();
            var save = new SaveData();
            InventoryRules.Normalize(save);
            for (int i = 0; i < 5; i++) InventoryRules.UnlockItem(save, InventoryRules.WeaponId(i));
            typeof(GameManager).GetProperty("CurrentSave", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                ?.GetSetMethod(true)?.Invoke(managerComponent, new object[] { save });

            fixture = new GameObject("Weapon gameplay fixture");
            fixture.transform.position = new Vector3(0f, .2f, 0f);
            fixture.AddComponent<GameInput>();
            fixture.AddComponent<CharacterController>();
            player = fixture.AddComponent<PlayerController>();
            fixture.AddComponent<KineticGlove>();
            weapons = fixture.AddComponent<WeaponSystem>();
            player.currentHealth = 100f;
            player.IsInVehicle = false;

            // A world-static collision floor keeps the character alive even
            // before the player controller is frozen after viewmodel creation.
            var controller = fixture.GetComponent<CharacterController>();
            Vector3 feet = fixture.transform.TransformPoint(
                controller.center - Vector3.up * (controller.height * .5f));
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Weapon gameplay floor";
            floor.transform.SetParent(null, false);
            floor.transform.position = new Vector3(feet.x, feet.y - .05f, feet.z);
            floor.transform.localScale = new Vector3(20f, .1f, 20f);

            var lightObject = new GameObject("Weapon gameplay key");
            lightObject.transform.SetParent(fixture.transform, false);
            lightObject.transform.localRotation = Quaternion.Euler(35f, -28f, 0f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;

            // A controlled raycast target; it has no gameplay AI or save logic.
            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.name = "Weapon gameplay raycast target";
            target.transform.SetParent(fixture.transform, false);
            target.transform.localPosition = new Vector3(0f, .65f, 10f);
            target.transform.localScale = Vector3.one;

            evidence.entries.Clear();
            evidence.status = "running";
            evidence.error = "";
            evidence.unityVersion = Application.unityVersion;
            evidence.graphicsDevice = SystemInfo.graphicsDeviceType + " / " + SystemInfo.graphicsDeviceName;
            runStarted = Time.realtimeSinceStartup;
            weaponIndex = phase = readyFrames = 0;
            initialized = false;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (Time.realtimeSinceStartup - runStarted > 120f)
                    throw new TimeoutException("Weapon gameplay regression timed out.");
                if (!TryInitialize())
                {
                    if (++readyFrames > 600) throw new InvalidOperationException("PlayMode weapon fixture did not initialize.");
                    return;
                }
                switch (phase)
                {
                    case 0: FireCurrentWeapon(); break;
                    case 1:
                        if (Time.time - phaseStarted < .12f) return;
                        BeginReload(); break;
                    case 2:
                        if (Time.time - phaseStarted < current.reloadDuration * .45f) return;
                        CaptureReload(); break;
                    case 3:
                        if (IsReloading()) return;
                        FinishReload(); break;
                }
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private static bool TryInitialize()
        {
            if (initialized) return true;
            if (!player || !weapons || !GameManager.Instance) return false;
            camera = player.playerCamera;
            if (!camera) return false;
            rifle = camera.transform.Find("PlayerViewmodelRig/ModularRifleMesh");
            if (!rifle) return false;
            runtime = rifle.GetComponent<WeaponVisualRuntime>();
            if (!runtime) return false;

            // Use an in-memory save for assertions.  HasStarted stays false, so
            // this fixture never starts or writes a campaign.
            var save = new SaveData();
            InventoryRules.Normalize(save);
            for (int i = 0; i < 5; i++) InventoryRules.UnlockItem(save, InventoryRules.WeaponId(i));
            typeof(GameManager).GetProperty("CurrentSave", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                ?.GetSetMethod(true)?.Invoke(GameManager.Instance, new object[] { save });
            player.currentHealth = 100f;
            player.IsInVehicle = false;
            // Freeze only the player controller after Start has built the real
            // camera/viewmodel.  WeaponSystem remains active for Fire()/Reload().
            player.enabled = false;
            if (player.Controller != null) player.Controller.enabled = false;
            initialized = true;
            Debug.Log("Weapon gameplay fixture initialized with real WeaponSystem and WeaponVisualRuntime.");
            return true;
        }

        private static void FireCurrentWeapon()
        {
            weapons.EquipWeapon(weaponIndex);
            Require(weapons.currentWeapon == (WeaponSystem.WeaponType)weaponIndex, $"EquipWeapon failed for {weaponIndex}");
            weapons.currentAmmo[weaponIndex] = weapons.maxClipSize[weaponIndex];
            weapons.reserveAmmo[weaponIndex] = Mathf.Max(weapons.reserveAmmo[weaponIndex], weapons.maxClipSize[weaponIndex] * 2);
            SetPrivate(weapons, "nextFireTime", 0f);
            int before = weapons.currentAmmo[weaponIndex];
            float previousShot = WeaponSystem.LastShotTime;
            weapons.Fire();
            Require(weapons.currentAmmo[weaponIndex] == before - 1, $"Fire did not consume one round for {weaponIndex}");
            Require(WeaponSystem.LastShotTime > previousShot, $"Fire did not update LastShotTime for {weaponIndex}");
            Require((WeaponSystem.LastShotPosition - camera.transform.position).magnitude < .001f, $"Fire shot origin mismatch for {weaponIndex}");
            runtime.UpdateVisuals();
            Require(rifle.Find("WeaponStyle" + weaponIndex).gameObject.activeSelf, $"Wrong visual style for {weaponIndex}");

            current = new WeaponEvidence { weapon = weaponIndex, ammoAfterFire = weapons.currentAmmo[weaponIndex] };
            current.firePng = Path.Combine(outputDirectory, $"Weapon{weaponIndex}_fire.png");
            Capture(camera, current.firePng);
            current.fireSha256 = Sha256(current.firePng);
            current.activeStyle = weaponIndex;
            phase = 1;
            phaseStarted = Time.time;
        }

        private static void BeginReload()
        {
            reloadClipBefore = weapons.maxClipSize[weaponIndex] - 2;
            reloadReserveBefore = Mathf.Max(weapons.reserveAmmo[weaponIndex], weapons.maxClipSize[weaponIndex]);
            weapons.currentAmmo[weaponIndex] = (int)reloadClipBefore;
            weapons.reserveAmmo[weaponIndex] = (int)reloadReserveBefore;
            weapons.Reload();
            Require(IsReloading(), $"Reload did not start for {weaponIndex}");
            Require(weapons.currentAmmo[weaponIndex] == (int)reloadClipBefore, $"Reload transferred ammo immediately for {weaponIndex}");
            current.reloadDuration = ReloadDuration();
            current.reloadClipBefore = (int)reloadClipBefore;
            current.reloadReserveBefore = (int)reloadReserveBefore;
            phase = 2;
            phaseStarted = Time.time;
        }

        private static void CaptureReload()
        {
            Require(IsReloading(), $"Reload ended before the mid-reload capture for {weaponIndex}");
            runtime.UpdateVisuals();
            current.reloadPng = Path.Combine(outputDirectory, $"Weapon{weaponIndex}_reload.png");
            Capture(camera, current.reloadPng);
            current.reloadSha256 = Sha256(current.reloadPng);
            Require(current.fireSha256 != current.reloadSha256, $"Reload image is identical to fire image for {weaponIndex}");
            phase = 3;
            phaseStarted = Time.time;
        }

        private static void FinishReload()
        {
            int needed = weapons.maxClipSize[weaponIndex] - (int)reloadClipBefore;
            Require(weapons.currentAmmo[weaponIndex] == weapons.maxClipSize[weaponIndex], $"Reload did not fill clip for {weaponIndex}");
            // The pistol has an effectively infinite reserve; all other weapons
            // transfer exactly the rounds needed to fill the clip.
            int expectedReserve = weaponIndex == 0 ? (int)reloadReserveBefore : (int)reloadReserveBefore - needed;
            Require(weapons.reserveAmmo[weaponIndex] == expectedReserve, $"Reload reserve transfer mismatch for {weaponIndex}");
            current.ammoAfterReload = weapons.currentAmmo[weaponIndex];
            current.reserveAfterReload = weapons.reserveAmmo[weaponIndex];
            RecordHandAlignment();
            evidence.entries.Add(current);
            Debug.Log($"WEAPON GAMEPLAY PASS slot={weaponIndex} fire/reload/ammo/capture; handDistance={current.handDistance:F4}");
            if (weaponIndex == 4)
            {
                Finish();
                return;
            }
            weaponIndex++;
            phase = 0;
        }

        private static void RecordHandAlignment()
        {
            runtime.ResetPreview();
            runtime.UpdateVisuals();
            var arm = rifle.Find("RightArmViewmodel");
            Require(arm != null, $"RightArmViewmodel missing for {weaponIndex}");
            int armRenderers = 0;
            foreach (var renderer in arm.GetComponentsInChildren<Renderer>(true))
                if (renderer.enabled && renderer.gameObject.activeInHierarchy) armRenderers++;
            Require(armRenderers >= 12, $"Articulated arm is not visible for {weaponIndex}");
            var grip = FindRenderer(rifle, "ergonomic rounded grip");
            var palm = FindRenderer(rifle, "gloved palm");
            Require(grip && palm, $"Grip or palm renderer missing for {weaponIndex}");
            current.armRenderers = armRenderers;
            current.gripCenter = rifle.InverseTransformPoint(grip.bounds.center);
            current.palmCenter = rifle.InverseTransformPoint(palm.bounds.center);
            current.handDistance = (current.gripCenter - current.palmCenter).magnitude;
        }

        private static Renderer FindRenderer(Transform root, string fragment)
        {
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer.gameObject.activeInHierarchy && renderer.name.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                    return renderer;
            return null;
        }

        private static void Capture(Camera source, string path)
        {
            const int width = 1280, height = 720;
            var previousTarget = source.targetTexture;
            var previousActive = RenderTexture.active;
            var capture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                source.targetTexture = capture;
                source.Render();
                RenderTexture.active = capture;
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                image.Apply(false, false);
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                source.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                capture.Release();
                UnityEngine.Object.DestroyImmediate(capture);
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        private static bool IsReloading() => (int)typeof(WeaponSystem).GetProperty("ReloadWeapon", PrivateInstance).GetValue(weapons) >= 0;
        private static float ReloadDuration() => (float)typeof(WeaponSystem).GetProperty("ReloadDuration", PrivateInstance).GetValue(weapons);
        private static void SetPrivate(object target, string name, object value) => target.GetType().GetField(name, PrivateInstance).SetValue(target, value);
        private static string Sha256(string path)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Finish()
        {
            SessionState.SetBool(RunningKey, false);
            EditorApplication.update -= Tick;
            evidence.status = "passed";
            File.WriteAllText(evidencePath, JsonUtility.ToJson(evidence, true));
            Debug.Log("WEAPON GAMEPLAY REGRESSION PASS: all five real Fire()/Reload() sequences and viewmodel captures. " + evidencePath);
            EditorApplication.Exit(0);
        }

        private static void Fail(Exception exception)
        {
            SessionState.SetBool(RunningKey, false);
            EditorApplication.update -= Tick;
            evidence.status = "failed";
            evidence.error = exception.ToString();
            if (string.IsNullOrEmpty(evidencePath))
            {
                outputDirectory = Path.GetFullPath(Environment.GetEnvironmentVariable("AETHERFALL_WEAPON_GAMEPLAY_DIR") ?? "build/weapon-gameplay");
                evidencePath = Path.Combine(outputDirectory, "weapon-gameplay-evidence.json");
            }
            try { File.WriteAllText(evidencePath, JsonUtility.ToJson(evidence, true)); } catch { }
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }
}
