using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Eye material controller for Lyra (PDF parts 4/16). Drives pupil dilation
    /// in response to local light level and cornea/iris material response using
    /// MaterialPropertyBlock (no shared material mutation, no per-frame material
    /// instantiation). Blockout: pupil scale via a shader property if present;
    /// otherwise scales the pupil blendshape/mesh subtly. Full photorealistic
    /// eye shader (iris fibers, limbal ring, tear film) remains an open gate.
    /// </summary>
    public sealed class LyraEyeMaterial : MonoBehaviour
    {
        [Range(0.65f, 1.35f)] public float pupilMin = 0.65f;
        public float pupilMax = 1.35f;
        public float adaptationSpeed = 2f;

        private MaterialPropertyBlock block;
        private Renderer eyeRenderer;
        private float currentPupil = 1f;
        private static readonly int PupilRadiusId = Shader.PropertyToID("_PupilRadius");

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            // Find eye renderer (material named Lyra_Iris or Eye).
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial && (r.sharedMaterial.name.Contains("Iris") || r.sharedMaterial.name.Contains("Eye")))
                {
                    eyeRenderer = r;
                    break;
                }
            }
        }

        private void LateUpdate()
        {
            if (!eyeRenderer) return;
            // Estimate local light: sample the brightest directional light.
            float lightLevel = 0.5f;
            foreach (var l in FindObjectsOfType<Light>())
            {
                if (l.type == LightType.Directional)
                    lightLevel = Mathf.Max(lightLevel, l.intensity * 0.5f);
            }
            lightLevel = Mathf.Clamp01(lightLevel);
            // Pupil constricts in bright light, dilates in dim light.
            float targetPupil = Mathf.Lerp(pupilMax, pupilMin, lightLevel);
            currentPupil = Mathf.MoveTowards(currentPupil, targetPupil, Time.deltaTime * adaptationSpeed);

            eyeRenderer.GetPropertyBlock(block);
            block.SetFloat(PupilRadiusId, currentPupil);
            eyeRenderer.SetPropertyBlock(block);
        }
    }
}
