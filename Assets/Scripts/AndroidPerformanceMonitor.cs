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
        private int slowWindows;
        private int fastWindows;
        private float renderScale = 1f;
        private const float MinimumScale = 0.85f;
        private const float MaximumScale = 1f;
        private bool adaptiveSupported;
        private Camera activeCamera;
        private bool previousCameraSetting;
        private bool suspended;
        private bool eligible;
        private float originalWidth = 1f;
        private float originalHeight = 1f;
        private void ResetWindow()
        {
            count = 0;
            elapsed = 0f;
            slowWindows = fastWindows = 0;
        }
        private void ReleaseCamera()
        {
            if (activeCamera != null && eligible)
                activeCamera.allowDynamicResolution = previousCameraSetting;
            if (eligible)
                ScalableBufferManager.ResizeBuffers(originalWidth, originalHeight);
            activeCamera = null;
            eligible = false;
            renderScale = 1f;
            ResetWindow();
        }
        private void LateUpdate()
        {
            if (!adaptiveSupported || suspended) return;
            var camera = Camera.main;
            bool compatible = camera != null && camera.isActiveAndEnabled &&
                (camera.targetTexture == null || camera.targetTexture.useDynamicScale);
            if (camera == activeCamera && compatible == eligible) return;
            ReleaseCamera();
            activeCamera = camera;
            if (!compatible) return;
            originalWidth = ScalableBufferManager.widthScaleFactor;
            originalHeight = ScalableBufferManager.heightScaleFactor;
            previousCameraSetting = camera.allowDynamicResolution;
            camera.allowDynamicResolution = true;
            eligible = true;
            renderScale = Mathf.Clamp(Mathf.Min(originalWidth, originalHeight), MinimumScale, MaximumScale);
        }
        private void OnDisable() { ReleaseCamera(); }
        private void OnDestroy() { ReleaseCamera(); }
        private void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            adaptiveSupported = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Vulkan;
#endif
        }
        private void AdjustResolution(float fps, float p95)
        {
            if (!adaptiveSupported || !eligible || activeCamera == null || !activeCamera.allowDynamicResolution) return;
            if (activeCamera.targetTexture != null && !activeCamera.targetTexture.useDynamicScale) return;
            slowWindows = fps < 28f && p95 > 36f ? slowWindows + 1 : 0;
            fastWindows = fps >= 29.5f && p95 <= 35f ? fastWindows + 1 : 0;
            float next = renderScale;
            if (slowWindows >= 2) next = Mathf.Max(MinimumScale, renderScale - 0.05f);
            else if (fastWindows >= 3) next = Mathf.Min(MaximumScale, renderScale + 0.05f);
            if (Mathf.Approximately(next, renderScale))
            {
                slowWindows = Mathf.Min(slowWindows, 2);
                fastWindows = Mathf.Min(fastWindows, 3);
                return;
            }
            ScalableBufferManager.ResizeBuffers(next, next);
            renderScale = next;
            slowWindows = fastWindows = 0;
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            Debug.LogFormat("AETHERFALL_PERF requestedRenderScale={0:F2}; actualWidth={1:F2}; actualHeight={2:F2}", next, ScalableBufferManager.widthScaleFactor, ScalableBufferManager.heightScaleFactor);
#endif
        }
        private void Update()
        {
            if (suspended || Time.timeScale == 0f) { ResetWindow(); return; }
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            if (dt > 1f) { ResetWindow(); return; }
            elapsed += dt;
            if (count < samples.Length) samples[count++] = dt * 1000f;
            if (elapsed < 20f && count < samples.Length) return;
            Array.Sort(samples, 0, count);
            float p95 = samples[Mathf.Clamp(Mathf.CeilToInt(count * 0.95f) - 1, 0, count - 1)];
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            Debug.LogFormat("AETHERFALL_PERF frames={0}; seconds={1:F2}; fps={2:F2}; p95ms={3:F2}; worstMs={4:F2}; allocatedMB={5:F1}; reservedMB={6:F1}; scene={7}",
                count, elapsed, count / elapsed, p95, samples[count - 1],
                Profiler.GetTotalAllocatedMemoryLong() / 1048576.0,
                Profiler.GetTotalReservedMemoryLong() / 1048576.0,
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
#endif
            AdjustResolution(count / elapsed, p95);
            count = 0;
            elapsed = 0f;
        }
        private void OnApplicationPause(bool paused)
        {
            suspended = paused;
            if (paused) ReleaseCamera();
            else ResetWindow();
        }
    }
}
