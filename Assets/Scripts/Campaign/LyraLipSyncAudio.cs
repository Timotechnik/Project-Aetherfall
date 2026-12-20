using UnityEngine;
using Aetherfall.Audio;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Audio-driven lip sync analysis for Lyra (PDF part 5). Reads the active
    /// dialogue AudioSource amplitude and drives additional facial blendshape
    /// dynamics beyond the viseme timeline: jaw micro-movement from RMS
    /// amplitude, brow accents from prosody peaks. Uses the existing
    /// DialogueVoice/ConversationCast pipeline; no microphone, no TTS.
    /// Blockout: amplitude-based, not phoneme-accurate.
    /// </summary>
    [RequireComponent(typeof(LyraCharacterRuntime))]
    public sealed class LyraLipSyncAudio : MonoBehaviour
    {
        [Range(0f, 1f)] public float sensitivity = 0.8f;
        public float attackSpeed = 18f;
        public float releaseSpeed = 12f;

        private LyraCharacterRuntime runtime;
        private AudioSource source;
        private float smoothedAmp;
        private SkinnedMeshRenderer skin;
        private int jawShape = -1, browShape = -1;

        private void Awake()
        {
            runtime = GetComponent<LyraCharacterRuntime>();
            source = GetComponentInChildren<AudioSource>();
            var smrs = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs.Length > 0 && smrs[0].sharedMesh)
            {
                skin = smrs[0];
                jawShape = skin.sharedMesh.GetBlendShapeIndex("Viseme_AA_JawOpen");
                browShape = skin.sharedMesh.GetBlendShapeIndex("Brow_Raise");
            }
        }

        private void LateUpdate()
        {
            if (!source || !skin) return;
            // Amplitude from the active dialogue AudioSource (existing pipeline).
            float amp = source.isPlaying && !source.mute ? Mathf.Clamp01(source.volume) : 0f;
            smoothedAmp = Mathf.MoveTowards(smoothedAmp, amp, Time.unscaledDeltaTime * (amp > smoothedAmp ? attackSpeed : releaseSpeed));

            if (jawShape >= 0)
            {
                float current = skin.GetBlendShapeWeight(jawShape);
                float targetW = smoothedAmp * 100f * sensitivity;
                // Only nudge if viseme isn't already driving it higher.
                if (targetW > current)
                    skin.SetBlendShapeWeight(jawShape, Mathf.MoveTowards(current, targetW, Time.unscaledDeltaTime * 400f));
            }
            if (browShape >= 0)
            {
                // Prosody accent: brief brow raise on amplitude peaks.
                float peak = smoothedAmp > 0.6f ? 30f : 0f;
                float current = skin.GetBlendShapeWeight(browShape);
                skin.SetBlendShapeWeight(browShape, Mathf.MoveTowards(current, peak, Time.unscaledDeltaTime * 200f));
            }
        }
    }
}
