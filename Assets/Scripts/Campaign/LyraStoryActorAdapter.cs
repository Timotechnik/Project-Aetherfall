using UnityEngine;
using Aetherfall.Audio;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Adapter that exposes the existing StoryActorPerformance call surface
    /// (Initialize/Perform/SetEmotion/ResetPose) for an imported, skinned Lyra
    /// prefab.  Drives the Animator and blendshapes once they exist; until
    /// then it logs diagnostics instead of silently faking a performance.
    /// Other speaker roles keep using the primitive StoryActorPerformance.
    /// </summary>
    internal sealed class LyraStoryActorAdapter : MonoBehaviour
    {
        private Animator animator;
        private SkinnedMeshRenderer[] skinned;
        private bool initialized;
        private string emotionText = string.Empty;
        private StoryActorEmotion emotion = StoryActorEmotion.Neutral;

        internal void Initialize()
        {
            animator = GetComponentInChildren<Animator>();
            skinned = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            initialized = true;
            if (animator == null)
                Debug.LogWarning("[LyraAdapter] No Animator on imported Lyra prefab; facial/gait performance is not available yet.", this);
            if (skinned == null || skinned.Length == 0)
                Debug.LogWarning("[LyraAdapter] No SkinnedMeshRenderer on imported Lyra prefab.", this);
        }

        internal void Perform(float amplitude, bool speaking, float dt, DialogueViseme viseme = DialogueViseme.Neutral)
        {
            if (!initialized) Initialize();
            // Placeholder: blendshape viseme mapping is an open P4 gate.
            // We deliberately do NOT scale primitives; the skinned mesh must
            // be driven by authored blendshapes/animation clips.
        }

        internal void SetEmotion(string text)
        {
            text = text ?? string.Empty;
            if (emotionText == text) return;
            emotionText = text;
            emotion = StoryActorPerformance.ClassifyEmotion(text);
            // Emotion-to-blendshape mapping is an open P4 gate.
        }

        internal void ResetPose()
        {
            emotionText = string.Empty;
            emotion = StoryActorEmotion.Neutral;
            if (animator) animator.Play("Idle", 0, 0f);
        }
    }
}
