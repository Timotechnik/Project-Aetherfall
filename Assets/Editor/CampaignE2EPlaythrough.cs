using System;
using System.IO;
using Aetherfall.Campaign;
using Aetherfall.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aetherfall.Editor
{
    [InitializeOnLoad]
    public static class CampaignE2EPlaythrough
    {
        private const string PendingReportKey = "Aetherfall.CampaignE2E.PendingReport";
        private static string pendingReportPath;
        private static float attachStartedAt;

        static CampaignE2EPlaythrough()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        [MenuItem("Aetherfall/Run full campaign E2E playthrough")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Der E2E-Lauf muss aus dem Edit-Modus gestartet werden.");

            const string scenePath = "Assets/Scenes/MainWorld.unity";
            if (!File.Exists(scenePath)) throw new FileNotFoundException("Startszene fehlt.", scenePath);
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            string runDirectory = Path.GetFullPath(Path.Combine("Library", "AetherfallE2E", Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(runDirectory);
            string savePath = Path.Combine(runDirectory, "aetherfall_save.json");
            string reportPath = Path.Combine(runDirectory, "report.json");
            SaveSystem.SetEditorE2ESavePath(savePath);
            EditorPrefs.SetString(PendingReportKey, reportPath);
            Debug.Log("AETHERFALL E2E queued · " + reportPath);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            pendingReportPath = EditorPrefs.GetString(PendingReportKey, "");
            if (string.IsNullOrEmpty(pendingReportPath)) return;
            EditorPrefs.DeleteKey(PendingReportKey);
            attachStartedAt = Time.realtimeSinceStartup;
            EditorApplication.update += AttachWhenReady;
        }

        private static void AttachWhenReady()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorApplication.update -= AttachWhenReady;
                return;
            }
            if (GameManager.Instance)
            {
                EditorApplication.update -= AttachWhenReady;
                try
                {
                    CampaignE2EPlayerAgent.Begin(pendingReportPath);
                }
                catch (Exception exception)
                {
                    WriteStartupFailure(exception);
                }
                return;
            }
            if (Time.realtimeSinceStartup - attachStartedAt > 60f)
                WriteStartupFailure(new TimeoutException("GameManager erschien innerhalb von 60 Sekunden nicht."));
        }

        private static void WriteStartupFailure(Exception exception)
        {
            EditorApplication.update -= AttachWhenReady;
            Debug.LogException(exception);
            string directory = Path.GetDirectoryName(pendingReportPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(pendingReportPath,
                "{\n  \"passed\": false,\n  \"status\": \"STARTUP_FAIL\",\n  \"failure\": \"" +
                exception.Message.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"\n}");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else EditorApplication.isPlaying = false;
        }
    }
}