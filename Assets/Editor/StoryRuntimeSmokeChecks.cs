using System;
using System.Reflection;
using Aetherfall.Campaign;
using Aetherfall.Core;
using Aetherfall.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aetherfall.Editor
{
    [InitializeOnLoad]
    public static class StoryRuntimeSmokeChecks
    {
        private const string RequestKey = "Aetherfall.StoryRuntimeSmoke.Requested";
        private const string DeadlineKey = "Aetherfall.StoryRuntimeSmoke.Deadline";
        private static int firstPlayFrame = -1;

        static StoryRuntimeSmokeChecks()
        {
            EditorApplication.update -= CheckStartup;
            EditorApplication.update += CheckStartup;
        }

        [MenuItem("Aetherfall/16. Story runtime startup smoke")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Story startup smoke requires Edit Mode.");

            SessionState.SetBool(RequestKey, true);
            SessionState.SetFloat(DeadlineKey, (float)(EditorApplication.timeSinceStartup + 180d));
            firstPlayFrame = -1;
            EditorSceneManager.OpenScene("Assets/Scenes/MainWorld.unity", OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        private static void CheckStartup()
        {
            if (!SessionState.GetBool(RequestKey, false)) return;
            if (!EditorApplication.isPlaying)
            {
                if (EditorApplication.timeSinceStartup > SessionState.GetFloat(DeadlineKey, 0f))
                    Fail(new TimeoutException("MainWorld did not enter Play Mode."));
                return;
            }

            if (firstPlayFrame < 0) firstPlayFrame = Time.frameCount;
            if (Time.frameCount < firstPlayFrame + 3) return;

            try
            {
                if (SceneManager.GetActiveScene().path != "Assets/Scenes/MainWorld.unity")
                    throw new InvalidOperationException("The configured MainWorld scene is not active.");
                if (!GameManager.Instance || !PlayerController.Instance || !GameInput.Current ||
                    !CampaignDirector.Instance)
                    throw new InvalidOperationException("Game bootstrap did not create its manager, player, input and campaign director.");

                var director = CampaignDirector.Instance;
                object mission = GetProperty<object>(director, "TrackedMission");
                object objective = GetProperty<object>(director, "Objective");
                var step = GetProperty<int>(director, "TrackedStep");
                var sceneObjective = GetProperty<Component>(director, "SceneObjective");
                if (mission == null || objective == null || sceneObjective == null)
                    throw new InvalidOperationException("Tracked mission, objective and runtime scene are inconsistent.");
                object objectives = GetProperty<object>(mission, "Objectives");
                int objectiveCount = GetProperty<int>(objectives, "Count");
                var indexer = objectives.GetType().GetProperty("Item",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (indexer == null || step < 0 || step >= objectiveCount ||
                    !ReferenceEquals(indexer.GetValue(objectives, new object[] { step }), objective))
                    throw new InvalidOperationException("Tracked objective does not match the saved mission step.");
                if (GameManager.Instance.CurrentSave == null)
                    throw new InvalidOperationException("The runtime has no current save state.");

                string missionId = GetProperty<string>(mission, "Id");
                object kind = GetProperty<object>(objective, "Kind");
                Debug.Log($"Aetherfall STORY RUNTIME PASS: {missionId} objective {step + 1}/{objectiveCount} " +
                    $"({kind}); manager, player, input, target runtime and save are initialized.");
                Finish(0);
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private static T GetProperty<T>(object target, string name)
        {
            var property = target.GetType().GetProperty(name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property == null) throw new MissingMemberException(target.GetType().FullName, name);
            return (T)property.GetValue(target);
        }

        private static void Fail(Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }

        private static void Finish(int exitCode)
        {
            SessionState.SetBool(RequestKey, false);
            EditorApplication.isPlaying = false;
            EditorApplication.delayCall += () => EditorApplication.Exit(exitCode);
        }
    }
}