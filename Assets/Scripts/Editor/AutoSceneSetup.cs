using Aetherfall.Demo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aetherfall.EditorTools
{
    public static class AutoSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Aetherfall/1. Komplette Test-Welt generieren")]
        public static void GeneratePlayableWorld()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) && !EditorUtility.DisplayDialog(
                "Test-Welt generieren", "Assets/Scenes/Main.unity mit der Test-Welt ersetzen?", "Ersetzen", "Abbrechen"))
                return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            DemoScene.Populate();
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("Die Test-Welt konnte nicht gespeichert werden.");
                return;
            }
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int index = scenes.FindIndex(entry => entry.path == ScenePath);
            var main = new EditorBuildSettingsScene(ScenePath, true);
            if (index >= 0) scenes[index] = main;
            else scenes.Insert(0, main);
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
