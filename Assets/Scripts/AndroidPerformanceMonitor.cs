using System;
using UnityEngine;
using UnityEngine.Profiling;

namespace Aetherfall
{
    public sealed class AndroidPerformanceMonitor : MonoBehaviour
    {
        private readonly float[] samples = new float[8192];
        private int count;
        private float elapsed;
        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            elapsed += dt;
            if (count < samples.Length) samples[count++] = dt * 1000f;
            if (elapsed < 20f && count < samples.Length) return;
            Array.Sort(samples, 0, count);
            float p95 = samples[Mathf.Clamp(Mathf.CeilToInt(count * 0.95f) - 1, 0, count - 1)];
            Debug.LogFormat("AETHERFALL_PERF frames={0}; seconds={1:F2}; fps={2:F2}; p95ms={3:F2}; worstMs={4:F2}; allocatedMB={5:F1}; reservedMB={6:F1}; scene={7}",
                count, elapsed, count / elapsed, p95, samples[count - 1],
                Profiler.GetTotalAllocatedMemoryLong() / 1048576.0,
                Profiler.GetTotalReservedMemoryLong() / 1048576.0,
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            count = 0;
            elapsed = 0f;
        }
        private void OnApplicationPause(bool paused)
        {
            count = 0;
            elapsed = 0f;
        }
    }
}
