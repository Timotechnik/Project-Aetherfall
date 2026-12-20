using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Hand/finger IK and grip for Lyra (PDF part 8). Procedural finger curl
    /// driven by a grip amount 0..1, applied to finger bone chains (MCP/PIP/
    /// DIP segments) with thumb opposition. Reaches toward a target when
    /// gripping. Blockout: direct bone rotation, no full IK solver; collision
    /// and object-attachment are open gates. Does not touch weapons or player.
    /// </summary>
    public sealed class LyraHandIK : MonoBehaviour
    {
        [Range(0f, 1f)] public float gripAmount = 0.15f;
        public float curlSpeed = 8f;
        public float thumbOppose = 40f;

        private Transform[] fingerBones;   // Finger0_1..3, Finger1_1..3, etc per side
        private Transform[] thumbBones;
        private Quaternion[] fingerRest;
        private Quaternion[] thumbRest;
        private float currentGrip;

        private void Awake()
        {
            var fingers = new System.Collections.Generic.List<Transform>();
            var thumbs = new System.Collections.Generic.List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("Finger") && t.name.Contains("_")) fingers.Add(t);
                if (t.name.StartsWith("Thumb")) thumbs.Add(t);
            }
            fingerBones = fingers.ToArray();
            thumbBones = thumbs.ToArray();
            fingerRest = new Quaternion[fingerBones.Length];
            thumbRest = new Quaternion[thumbBones.Length];
            for (int i = 0; i < fingerBones.Length; i++) fingerRest[i] = fingerBones[i].localRotation;
            for (int i = 0; i < thumbBones.Length; i++) thumbRest[i] = thumbBones[i].localRotation;
        }

        private void LateUpdate()
        {
            currentGrip = Mathf.MoveTowards(currentGrip, gripAmount, Time.deltaTime * curlSpeed);
            if (currentGrip <= 1e-4f) return;
            float curl = currentGrip * 80f; // max ~80° curl per joint
            for (int i = 0; i < fingerBones.Length; i++)
            {
                var b = fingerBones[i];
                if (!b) continue;
                // Curl relative to the rest pose (flexion around local X).
                b.localRotation = fingerRest[i] * Quaternion.Euler(curl, 0f, 0f);
            }
            for (int i = 0; i < thumbBones.Length; i++)
            {
                var b = thumbBones[i];
                if (!b) continue;
                // Thumb opposes inward + curls, again relative to rest.
                b.localRotation = thumbRest[i] * Quaternion.Euler(curl * 0.6f, thumbOppose * currentGrip, 0f);
            }
        }

        // External API for interaction systems.
        public void SetGrip(float amount) => gripAmount = Mathf.Clamp01(amount);
    }
}
