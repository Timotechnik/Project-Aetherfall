using System;
using System.IO;
using Aetherfall.Core;
using Aetherfall.Audio;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aetherfall.Editor
{
    public static class ProjectBuilder
    {
        private const string ScenePath = "Assets/Scenes/MainWorld.unity";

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
    }
}
