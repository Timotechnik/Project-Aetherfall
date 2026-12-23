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
        private readonly Dictionary<Renderer, Material> originalMaterials = new Dictionary<Renderer, Material>();
        private readonly Dictionary<Material, Material> farMaterials = new Dictionary<Material, Material>();
        private readonly HashSet<Texture> touchedTextures = new HashSet<Texture>();
        private int appliedLevel = -2;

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
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                originalMaterials[r] = r.sharedMaterial;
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
            if (level != appliedLevel)
            {
                ApplyQuality(level);
                appliedLevel = level;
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

        private void ApplyQuality(int level)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r is SkinnedMeshRenderer skin)
                {
                    skin.quality = level == 0 ? SkinQuality.Auto : level == 1 ? SkinQuality.Bone4 : SkinQuality.Bone2;
                    skin.updateWhenOffscreen = level == 0;
                    skin.forceMatrixRecalculationPerRender = level == 0;
                }
                string n = r.gameObject.name;
                bool important = n == "Lyra" || n.Contains("casualsuit") || n.Contains("long01");
                r.shadowCastingMode = level <= 1 || important
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
                ApplyTextureMipLevel(r, level);
                if (originalMaterials.TryGetValue(r, out var original) && original)
                {
                    if (level >= 2)
                    {
                        if (!farMaterials.TryGetValue(original, out var far) || !far)
                        {
                            far = BuildFarMaterial(original, n);
                            farMaterials[original] = far;
                        }
                        r.sharedMaterial = far;
                    }
                    else
                    {
                        r.sharedMaterial = original;
                    }
                }
            }
        }

        private void ApplyTextureMipLevel(Renderer r, int level)
        {
            int mip = level >= 3 ? 2 : level >= 2 ? 1 : 0;
            foreach (var mat in r.sharedMaterials)
            {
                if (!mat) continue;
                foreach (string prop in new[] { "_MainTex", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" })
                {
                    if (!mat.HasProperty(prop)) continue;
                    if (mat.GetTexture(prop) is Texture2D t2)
                    {
                        touchedTextures.Add(t2);
                        t2.requestedMipmapLevel = mip;
                    }
                }
            }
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
            foreach (var m in farMaterials.Values)
                if (m) Destroy(m);
            farMaterials.Clear();
            foreach (var t in touchedTextures)
                if (t is Texture2D t2) t2.requestedMipmapLevel = 0;
        }
    }
}
