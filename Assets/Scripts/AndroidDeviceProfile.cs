using UnityEngine;
using UnityEngine.Profiling;
using System;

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
            Debug.LogFormat("AETHERFALL_DEVICE model={0}; os={1}; cpu={2}; cores={3}; ramMB={4}; gpu={5}; graphicsApi={6}; graphicsMemoryMB={7}; maxTexture={8}; screen={9}x{10}",
                SystemInfo.deviceModel, SystemInfo.operatingSystem,
                SystemInfo.processorType, SystemInfo.processorCount,
                SystemInfo.systemMemorySize, SystemInfo.graphicsDeviceName,
                SystemInfo.graphicsDeviceType, SystemInfo.graphicsMemorySize,
                SystemInfo.maxTextureSize, Screen.width, Screen.height);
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
