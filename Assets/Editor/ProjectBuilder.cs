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
            if (!File.Exists(ScenePath)) GenerateScene();

            BuildTarget target = EditorUserBuildSettings.activeBuildTarget;
            string playerName;
            switch (target)
            {
                case BuildTarget.StandaloneLinux64:
                    playerName = "ProjectAetherfall.x86_64";
                    break;
                case BuildTarget.StandaloneWindows64:
                    playerName = "ProjectAetherfall.exe";
                    break;
                case BuildTarget.Android:
                    EditorUserBuildSettings.buildAppBundle = false;
                    PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
                    playerName = "ProjectAetherfall.apk";
                    break;
                default:
                    throw new InvalidOperationException($"Nicht unterstütztes Build-Ziel: {target}");
            }

            string output = Path.Combine("build", target.ToString());
            Directory.CreateDirectory(output);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = Path.Combine(output, playerName),
                target = target,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build für {target} fehlgeschlagen: {report.summary.result}");
        }
    }
}
