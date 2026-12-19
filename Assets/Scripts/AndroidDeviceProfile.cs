using UnityEngine;

namespace Aetherfall
{
    // Android-only diagnostics. Does not reduce visual quality or affect PC builds.
    internal static class AndroidDeviceProfile
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Application.targetFrameRate = 30;
            Application.lowMemory -= OnLowMemory;
            Application.lowMemory += OnLowMemory;
            var monitor = new GameObject("AndroidPerformanceMonitor");
            UnityEngine.Object.DontDestroyOnLoad(monitor);
            monitor.AddComponent<AndroidPerformanceMonitor>();
#endif
        }

        private static void OnLowMemory()
        {
            // Do not unload active assets or change gameplay during a memory warning.
            Debug.LogWarning("AETHERFALL_DEVICE low-memory warning; device profiling required.");
        }
    }
}
