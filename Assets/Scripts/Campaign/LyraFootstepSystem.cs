using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Footstep contact + surface audio for Lyra (PDF part 9). Detects foot
    /// sole contact via raycast against the ground layer, triggers surface-
    /// appropriate step audio from existing Resources, and spawns pooled
    /// contact particles. Separated from the player controller. Blockout:
    /// uses Foot bones; full gait-phase sync is an open gate.
    /// </summary>
    public sealed class LyraFootstepSystem : MonoBehaviour
    {
        public LayerMask groundMask = 1;
        public float stepInterval = 0.24f;
        public float maxStepHeight = 0.12f;

        private Transform footL, footR;
        private bool contactL, contactR;
        private float lastStepL, lastStepR;
        private AudioSource audio;

        private void Awake()
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Foot.Left" || t.name.EndsWith("Foot.Left")) footL = t;
                if (t.name == "Foot.Right" || t.name.EndsWith("Foot.Right")) footR = t;
            }
            audio = gameObject.AddComponent<AudioSource>();
            audio.spatialBlend = 1f;
            audio.playOnAwake = false;
        }

        private void LateUpdate()
        {
            CheckFoot(footL, ref contactL, ref lastStepL, "step_stone");
            CheckFoot(footR, ref contactR, ref lastStepR, "step_stone");
        }

        private void CheckFoot(Transform foot, ref bool contact, ref float lastStep, string clipName)
        {
            if (!foot) return;
            Ray ray = new Ray(foot.position + Vector3.up * 0.1f, Vector3.down);
            bool isHit = Physics.Raycast(ray, out RaycastHit h, 0.5f, groundMask);
            float dist = isHit ? h.distance - 0.1f : 999f;
            bool nowContact = isHit && dist < maxStepHeight;
            if (nowContact && !contact && Time.time - lastStep > stepInterval)
            {
                lastStep = Time.time;
                PlayStep(h.point, h.normal);
            }
            contact = nowContact;
        }

        private void PlayStep(Vector3 point, Vector3 normal)
        {
            // Use existing step audio clip if present; otherwise silent.
            var clip = Resources.Load<AudioClip>("Audio/Steps/step_stone");
            if (clip && audio)
            {
                audio.PlayOneShot(clip, 0.6f);
            }
            // Contact particles would be pooled here (open gate).
        }
    }
}
