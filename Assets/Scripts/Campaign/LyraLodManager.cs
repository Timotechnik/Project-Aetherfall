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
        private LyraHairPhysics hair;
        private LyraClothController cloth;
        private LyraEyeMaterial eyes;
        private LyraHandIK hands;
        private LyraFootstepSystem footsteps;
        private Camera mainCamera;
        private int currentLevel = -1;
        private bool inDialog;
        private readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
        private readonly Dictionary<Renderer, UnityEngine.Rendering.ShadowCastingMode> originalShadows =
            new Dictionary<Renderer, UnityEngine.Rendering.ShadowCastingMode>();
        private readonly Dictionary<Material, Material> farMaterials = new Dictionary<Material, Material>();
        private int appliedLevel = -2;

        internal void SetInDialog(bool value) => inDialog = value;

        public void SetInDialogForValidation(bool value) => inDialog = value;

        private void Awake()
        {
            lodGroup = GetComponent<LODGroup>();
            hair = GetComponent<LyraHairPhysics>();
            cloth = GetComponent<LyraClothController>();
            eyes = GetComponent<LyraEyeMaterial>();
            hands = GetComponent<LyraHandIK>();
            footsteps = GetComponent<LyraFootstepSystem>();
            mainCamera = Camera.main;
            RebuildLods();
        }

        public void RebuildLods()
        {
            if (!lodGroup) lodGroup = GetComponent<LODGroup>();
            ConfigureLods();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (originalMaterials.ContainsKey(r)) continue;
                originalMaterials[r] = r.sharedMaterials;
                originalShadows[r] = r.shadowCastingMode;
            }
            appliedLevel = -2;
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
            var l3 = new List<Renderer>();
            l3.AddRange(body); l3.AddRange(garment); l3.AddRange(hairR);
            var lods = new[]
            {
                new LOD(0.30f, l0.ToArray()),
                new LOD(0.10f, l1.ToArray()),
                new LOD(0.035f, l2.ToArray()),
                new LOD(0.012f, l3.ToArray())
            };
            lodGroup.SetLODs(lods);
            lodGroup.RecalculateBounds();
            // These levels deliberately share the same skinned meshes. Cross-fading
            // identical renderers can dither or submit them twice; use one discrete level.
            lodGroup.fadeMode = LODFadeMode.None;
            lodGroup.animateCrossFading = false;
        }

        private void LateUpdate()
        {
            if (!lodGroup) return;
            if (!mainCamera || !mainCamera.isActiveAndEnabled) mainCamera = Camera.main;
            if (mainCamera) ApplyDistance(Vector3.Distance(transform.position, mainCamera.transform.position));
        }

        // Explicit camera-distance path is also used by the gameplay capture.
        public void ApplyDistance(float dist)
        {
            if (!lodGroup) return;
            int level = EvaluateAtDistance(dist);
            if (currentLevel >= 0)
            {
                float upper = currentLevel == 0 ? nearDistance : currentLevel == 1 ? midDistance : farDistance;
                float lower = currentLevel == 1 ? nearDistance : currentLevel == 2 ? midDistance : farDistance;
                // Hold the old level until the distance crosses its actual boundary.
                if (level > currentLevel && currentLevel < 3 &&
                    dist < upper + hysteresis) level = currentLevel;
                else if (level < currentLevel && currentLevel > 0 &&
                         dist > lower - hysteresis) level = currentLevel;
            }
            if (inDialog && dialogFloor) level = Mathf.Min(level, 1);
            if (level == appliedLevel) return;
            ApplyQuality(level);
            lodGroup.ForceLOD(level);
            CurrentLevel = currentLevel = appliedLevel = level;
            if (hair) hair.enabled = level <= 1;
            if (cloth) cloth.enabled = level <= 1;
            if (eyes) eyes.enabled = level <= 1;
            if (hands) hands.enabled = level <= 1;
            if (footsteps) footsteps.enabled = level <= 2;
        }

        private void ApplyQuality(int level)
        {
            foreach (var entry in originalMaterials)
            {
                var r = entry.Key;
                if (!r) continue;
                if (r is SkinnedMeshRenderer skin)
                {
                    // The MPFB master is authored/imported with four weights.
                    // Dropping influences on the same mesh is NOT a reduced rig.
                    // Keep the correct deformation at normal gameplay distance as
                    // well as in studio. Visible-camera culling still applies.
                    skin.quality = SkinQuality.Bone4;
                    skin.updateWhenOffscreen = level <= 1;
                    skin.forceMatrixRecalculationPerRender = true;
                }
                string n = r.gameObject.name;
                bool important = n == "Lyra" || n.Contains("casualsuit") || n.Contains("long01");
                bool eyeSurface = n.Contains("low-poly") || n.Contains("cornea") ||
                                  n.Contains("meniscus") || n.Contains("eyelid") || n.Contains("eyelash");
                r.shadowCastingMode = !eyeSurface && (level <= 1 || important)
                    ? originalShadows[r] : UnityEngine.Rendering.ShadowCastingMode.Off;
                var originals = entry.Value;
                if (level < 2)
                {
                    r.sharedMaterials = originals;
                    continue;
                }
                var reduced = new Material[originals.Length];
                for (int i = 0; i < originals.Length; i++)
                {
                    var original = originals[i];
                    if (!original) continue;
                    if (!farMaterials.TryGetValue(original, out var far) || !far)
                    {
                        far = BuildFarMaterial(original, n);
                        farMaterials[original] = far;
                    }
                    reduced[i] = far;
                }
                r.sharedMaterials = reduced;
            }
            // Let Unity's camera-driven texture streaming choose mip levels.
            // requestedMipmapLevel is global to a shared texture; changing it
            // here degraded other copies of Lyra even when near the camera.
        }

        private static Material BuildFarMaterial(Material original, string rendererName)
        {
            bool cutout = rendererName.Contains("long01") || rendererName.Contains("eyebrow") ||
                          rendererName.Contains("eyelashes");
            Shader shader = Shader.Find(cutout ? "Legacy Shaders/Transparent/Cutout/Diffuse" : "Legacy Shaders/Diffuse");
            if (!shader) return original;
            var far = new Material(original) { shader = shader };
            if (cutout && far.HasProperty("_Cutoff")) far.SetFloat("_Cutoff", 0.3f);
            return far;
        }

        private void OnDestroy()
        {
            foreach (var entry in farMaterials)
                if (entry.Value && entry.Value != entry.Key)
                {
                    if (Application.isPlaying) Destroy(entry.Value);
                    else DestroyImmediate(entry.Value);
                }
            farMaterials.Clear();
        }
    }
}
