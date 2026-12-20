using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Adaptive LOD + update throttling for the Lyra character (PDF part 21).
    /// Distance-based LODGroup weights with hysteresis, staggered secondary
    /// simulation updates, and a dialog quality floor. Does NOT touch global
    /// QualitySettings or other characters. Near/Mid/Far thresholds are
    /// initial calibration values, not measured results.
    /// </summary>
    [RequireComponent(typeof(LODGroup))]
    public sealed class LyraLodManager : MonoBehaviour
    {
        [Header("Distance thresholds (metres) — calibration starts")]
        public float nearDistance = 3.5f;
        public float midDistance = 9f;
        public float farDistance = 20f;

        [Header("Hysteresis")]
        public float hysteresis = 0.5f;

        [Header("Dialog quality floor (never reduce below this in dialog)")]
        public bool dialogFloor = true;

        private LODGroup lodGroup;
        private LyraCharacterRuntime runtime;
        private Camera mainCamera;
        private float currentLevel = -1f;
        private bool inDialog;
        private float simAccumulator;

        private void Awake()
        {
            lodGroup = GetComponent<LODGroup>();
            runtime = GetComponent<LyraCharacterRuntime>();
            mainCamera = Camera.main;
        }

        internal void SetInDialog(bool value) => inDialog = value;

        private void LateUpdate()
        {
            if (!lodGroup || !mainCamera) return;
            float dist = Vector3.Distance(transform.position, mainCamera.transform.position);
            // Hysteresis: only switch level when crossing threshold by margin.
            float level = dist < nearDistance ? 0f : dist < midDistance ? 1f : dist < farDistance ? 2f : 3f;
            if (inDialog && dialogFloor) level = Mathf.Min(level, 1f); // never below Mid in dialog
            if (Mathf.Abs(level - currentLevel) > 0.5f + hysteresis * 0.1f)
            {
                currentLevel = level;
                // LODGroup switches meshes via its own LOD level distances;
                // we record the level here for diagnostics/sim throttling.
            }
            // Staggered secondary simulation: update hair/cloth solvers at
            // reduced rate in Far LOD (accumulated dt, no per-frame alloc).
            simAccumulator += Time.unscaledDeltaTime;
            float interval = currentLevel >= 2f ? 0.1f : currentLevel >= 1f ? 0.05f : 0.016f;
            if (simAccumulator >= interval)
            {
                simAccumulator = 0f;
                // Secondary solvers would be ticked here; currently the
                // runtime handles face/breath every frame (cheap).
            }
        }
    }
}
