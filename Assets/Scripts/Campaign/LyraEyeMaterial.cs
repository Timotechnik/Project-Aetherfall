using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Eye material controller for Lyra (PDF parts 4/16). Drives pupil dilation
    /// from the cached light level and fixes layering artifacts: eyeball,
    /// cornea and tear meniscus stop casting/receiving shadows and render in
    /// explicit transparent order so they cannot z-fight or darken.
    /// </summary>
    public sealed class LyraEyeMaterial : MonoBehaviour
    {
        [Range(0.65f, 1.35f)] public float pupilMin = 0.65f;
        public float pupilMax = 1.35f;
        public float adaptationSpeed = 2f;

        private MaterialPropertyBlock block;
        private Renderer eyeRenderer;
        private Light[] lights;
        private float currentPupil = 1f;
        private static readonly int PupilRadiusId = Shader.PropertyToID("_PupilRadius");

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                bool isEye = n.Contains("low-poly") || n.Contains("Eye") || n.Contains("cornea") ||
                             n.Contains("meniscus") || n.Contains("eyelid") || n.Contains("eyelash");
                if (!isEye) continue;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                foreach (var mat in r.sharedMaterials)
                {
                    if (!mat) continue;
                    if (n.Contains("cornea")) mat.renderQueue = 3100;
                    else if (n.Contains("meniscus")) mat.renderQueue = 3050;
                }
                if (!eyeRenderer && r.sharedMaterial &&
                    (r.sharedMaterial.name.Contains("Iris") || r.sharedMaterial.name.Contains("Eyes")))
                    eyeRenderer = r;
            }
        }

        private void LateUpdate()
        {
            if (!eyeRenderer) return;
            float lightLevel = 0.5f;
            if (lights != null)
                foreach (var l in lights)
                    if (l && l.type == LightType.Directional)
                        lightLevel = Mathf.Max(lightLevel, l.intensity * 0.5f);
            lightLevel = Mathf.Clamp01(lightLevel);
            float targetPupil = Mathf.Lerp(pupilMax, pupilMin, lightLevel);
            currentPupil = Mathf.MoveTowards(currentPupil, targetPupil, Time.deltaTime * adaptationSpeed);
            eyeRenderer.GetPropertyBlock(block);
            block.SetFloat(PupilRadiusId, currentPupil);
            eyeRenderer.SetPropertyBlock(block);
        }
    }
}
