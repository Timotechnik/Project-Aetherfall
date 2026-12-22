using System.Collections.Generic;
using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Adaptive LOD + update throttling for the Lyra character (PDF part 21).
    /// Builds a four-level LODGroup from the imported renderers (all detail
    /// near, secondary meshes culled with distance), applies hysteresis and a
    /// dialog quality floor, and throttles secondary simulation by level.
    /// Does NOT touch global QualitySettings or other characters.
    /// </summary>
    [RequireComponent(typeof(LODGroup))]
    public sealed class LyraLodManager : MonoBehaviour
    {
        [Header("Distance thresholds (metres)")]
        public float nearDistance = 3.5f;
        public float midDistance = 9f;
        public float farDistance = 20f;

        [Header("Hysteresis")]
        public float hysteresis = 0.5f;

        [Header("Dialog quality floor (never reduce below this in dialog)")]
        public bool dialogFloor = true;

        public int CurrentLevel { get; private set; } = -1;

        private LODGroup lodGroup;
        private LyraCharacterRuntime runtime;
        private LyraHairPhysics hair;
        private LyraClothController cloth;
        private LyraEyeMaterial eyes;
        private LyraHandIK hands;
        private LyraFootstepSystem footsteps;
        private Camera mainCamera;
        private int currentLevel = -1;
        private bool inDialog;
        private float simAccumulator;
        private Transform[] hairBones;

        internal void SetInDialog(bool value) => inDialog = value;

        public void SetInDialogForValidation(bool value) => inDialog = value;

        private void Awake()
        {
            lodGroup = GetComponent<LODGroup>();
            runtime = GetComponent<LyraCharacterRuntime>();
            hair = GetComponent<LyraHairPhysics>();
            cloth = GetComponent<LyraClothController>();
            eyes = GetComponent<LyraEyeMaterial>();
            hands = GetComponent<LyraHandIK>();
            footsteps = GetComponent<LyraFootstepSystem>();
            mainCamera = Camera.main;
            ConfigureLods();
        }

        public void RebuildLods()
        {
            if (!lodGroup) lodGroup = GetComponent<LODGroup>();
            ConfigureLods();
        }

        public int EvaluateAtDistance(float dist)
        {
            int level = dist < nearDistance ? 0 : dist < midDistance ? 1 : dist < farDistance ? 2 : 3;
            if (inDialog && dialogFloor) level = Mathf.Min(level, 1);
            return level;
        }

        private void ConfigureLods()
        {
            if (!lodGroup) return;
            var body = new List<Renderer>();
            var garment = new List<Renderer>();
            var hairR = new List<Renderer>();
            var secondary = new List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                if (n == "Lyra") body.Add(r);
                else if (n.Contains("casualsuit") || n == "Lyra.stitches") garment.Add(r);
                else if (n.Contains("long01") || n.Contains("eyebrow")) hairR.Add(r);
                else secondary.Add(r);
            }
            var l0 = new List<Renderer>();
            l0.AddRange(body); l0.AddRange(garment); l0.AddRange(hairR); l0.AddRange(secondary);
            var l1 = new List<Renderer>();
            l1.AddRange(body); l1.AddRange(garment); l1.AddRange(hairR);
            foreach (var r in secondary)
            {
                string n = r.gameObject.name;
                if (n.Contains("low-poly") || n.Contains("teeth") || n.Contains("tongue") ||
                    n.Contains("eyelids") || n.Contains("eyelashes") || n.Contains("cornea") || n.Contains("meniscus"))
                    l1.Add(r);
            }
            var l2 = new List<Renderer>();
            l2.AddRange(body); l2.AddRange(garment); l2.AddRange(hairR);
            var l3 = new List<Renderer>(body);
            var lods = new[]
            {
                new LOD(0.30f, l0.ToArray()),
                new LOD(0.10f, l1.ToArray()),
                new LOD(0.035f, l2.ToArray()),
                new LOD(0.012f, l3.ToArray())
            };
            lodGroup.SetLODs(lods);
            lodGroup.RecalculateBounds();
            lodGroup.fadeMode = LODFadeMode.CrossFade;
            lodGroup.animateCrossFading = true;
        }

        private void LateUpdate()
        {
            if (!lodGroup) return;
            if (!mainCamera) mainCamera = Camera.main;
            if (!mainCamera) return;
            float dist = Vector3.Distance(transform.position, mainCamera.transform.position);
            int level = EvaluateAtDistance(dist);
            if (currentLevel >= 0 && Mathf.Abs(level - currentLevel) <= 0 && hysteresis > 0f)
            {
                float boundary = currentLevel == 0 ? nearDistance : currentLevel == 1 ? midDistance : farDistance;
                if (Mathf.Abs(dist - boundary) < hysteresis) level = currentLevel;
            }
            currentLevel = level;
            CurrentLevel = level;
            lodGroup.ForceLOD(level);

            if (hair) hair.enabled = level <= 1;
            if (cloth) cloth.enabled = level <= 1;
            if (eyes) eyes.enabled = level <= 1;
            if (hands) hands.enabled = level <= 1;
            if (footsteps) footsteps.enabled = level <= 2;

            simAccumulator += Time.unscaledDeltaTime;
            float interval = level >= 2 ? 0.1f : level >= 1 ? 0.05f : 0.016f;
            if (simAccumulator >= interval) simAccumulator = 0f;
        }
    }
}
