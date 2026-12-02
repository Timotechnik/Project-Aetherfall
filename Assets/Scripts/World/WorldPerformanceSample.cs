#if UNITY_EDITOR
using System.Collections.Generic;
using System.Diagnostics;
using Aetherfall.Campaign;
using Aetherfall.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using Debug = UnityEngine.Debug;

namespace Aetherfall.World
{
    internal sealed class WorldPerformanceSample : MonoBehaviour
    {
        private const double SampleSeconds = 20;
        private readonly List<float> frames = new List<float>(2400);
        private double sampledSeconds;
        private long previousTick;
        private int baselineCollections;
        private long baselineMemory;

        [MenuItem("Aetherfall/3. Performance messen (20 Sekunden)")]
        private static void StartSample()
        {
            if (!EditorApplication.isPlaying || !WorldRenderRange.Instance)
            {
                Debug.LogWarning("Aetherfall: MainWorld im Play-Modus starten, dann Performance messen wählen.");
                return;
            }
            GameObject scene = WorldRenderRange.Instance.gameObject;
            if (scene.GetComponent<WorldPerformanceSample>()) return;
            scene.AddComponent<WorldPerformanceSample>();
        }

        private void Awake()
        {
            baselineCollections = System.GC.CollectionCount(0);
            baselineMemory = Profiler.GetTotalAllocatedMemoryLong();
            Debug.Log("Aetherfall: Performance-Messung zählt 20 Sekunden aktives Spiel. Dialoge und Pausen werden übersprungen.");
        }

        private void LateUpdate()
        {
            long tick = Stopwatch.GetTimestamp();
            if (!GameManager.Instance || !GameManager.Instance.HasStarted || Time.timeScale == 0f)
            {
                previousTick = 0;
                return;
            }
            if (previousTick != 0)
            {
                double elapsed = (tick - previousTick) / (double)Stopwatch.Frequency;
                frames.Add((float)(elapsed * 1000));
                sampledSeconds += elapsed;
            }
            previousTick = tick;
            if (sampledSeconds < SampleSeconds) return;

            frames.Sort();
            int p95Index = Mathf.Clamp(Mathf.CeilToInt(.95f * frames.Count) - 1, 0, frames.Count - 1);
            var distanceCulling = WorldRenderRange.Instance;
            long memory = Profiler.GetTotalAllocatedMemoryLong();
            Debug.Log($"Aetherfall Performance (Unity-Editor): {frames.Count} Frames, " +
                $"Ø {frames.Count / sampledSeconds:F1} FPS, p95 {frames[p95Index]:F1} ms, " +
                $"Maximum {frames[frames.Count - 1]:F1} ms, " +
                $"Unity-Speicher {memory / (1024d * 1024d):F1} MiB " +
                $"(Änderung {(memory - baselineMemory) / (1024d * 1024d):+0.0;-0.0;0.0} MiB), " +
                $"GC Gen 0 +{System.GC.CollectionCount(0) - baselineCollections}, " +
                $"sichtbare statische Gruppen {distanceCulling.VisibleGroups}/{distanceCulling.RegisteredGroups}, " +
                $"Geländeberechnungen in dieser Sitzung {WorldAtlas.ReliefBuildCount}.");
            Destroy(this);
        }
    }
}
#endif
