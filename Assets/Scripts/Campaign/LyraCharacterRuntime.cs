using System.Collections.Generic;
using UnityEngine;
using Aetherfall.Audio;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Real runtime controller for the imported skinned Lyra character.
    /// Drives facial blendshapes from the existing DialogueViseme timeline,
    /// audio amplitude, blinking, eye/head look-at and breathing — using the
    /// bones/blendshapes authored by Tools/build_lyra_blender.py.
    /// Replaces the previous stub adapter; no primitive scaling fakes.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class LyraCharacterRuntime : MonoBehaviour
    {
        private SkinnedMeshRenderer skin;
        private Animator animator;
        private float[] identityWeights; // Import-time shape weights (MPFB macro identity) that must never be reset.
        private int[] visemeShape = new int[5]; // Closed, Open, Wide, Round, Neutral->AA
        private int blinkL = -1, blinkR = -1, smile = -1, brow = -1, jaw = -1;
        // Lid/lash meshes are separate skinned renderers with their own Blink
        // shape keys; they must blink together with the body.
        private readonly List<SkinnedMeshRenderer> blinkSkins = new List<SkinnedMeshRenderer>();
        private readonly List<int> blinkSkinL = new List<int>();
        private readonly List<int> blinkSkinR = new List<int>();
        private readonly List<int> blinkSkinBrow = new List<int>();
        private Transform eyeL, eyeR, head, chest;
        private Transform lookTarget;
        private float blinkTimer, nextBlink = 2f;
        private float breathPhase;
        private Quaternion headRest, chestRest, eyeRestL, eyeRestR;
        private LyraLocomotionAnimator locomotion;
        private bool initialized;

        // DialogueViseme { Neutral=0, Closed=1, Open=2, Wide=3, Round=4 }
        // -> blendshape name mapping (validated by name, never hard index).
        private static readonly string[] VisemeShapeNames =
        {
            null,                 // Neutral: no shape (rest pose)
            "Viseme_MBP_Closed",  // Closed: lips closed (M/B/P)
            "Viseme_AA_JawOpen",  // Open: jaw drops (AA)
            "Viseme_EE_Wide",     // Wide: lips wide (EE/I)
            "Viseme_OU_Round"     // Round: lips rounded (OU)
        };

        private void Awake() => Initialize();

        internal void Initialize()
        {
            if (initialized) return;
            skin = null;
            var renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in renderers)
            {
                if (r.sharedMesh && r.sharedMesh.blendShapeCount > 0)
                {
                    // Prefer the anatomical body as the primary expression skin.
                    if (skin == null || r.name == "Lyra") skin = r;
                    if (r.name == "Lyra") break;
                }
            }
            if (!skin && renderers.Length > 0) skin = renderers[0];
            blinkSkins.Clear(); blinkSkinL.Clear(); blinkSkinR.Clear(); blinkSkinBrow.Clear();
            foreach (var r in renderers)
            {
                if (!r.sharedMesh) continue;
                int l = r.sharedMesh.GetBlendShapeIndex("Blink_Left");
                int rr = r.sharedMesh.GetBlendShapeIndex("Blink_Right");
                if (l >= 0 || rr >= 0)
                {
                    blinkSkins.Add(r); blinkSkinL.Add(l); blinkSkinR.Add(rr);
                    blinkSkinBrow.Add(r.sharedMesh.GetBlendShapeIndex("Brow_Raise"));
                }
            }
            animator = GetComponent<Animator>();
            if (skin && skin.sharedMesh && skin.sharedMesh.blendShapeCount > 0)
            {
                // The FBX also carries the MPFB macro identity as shape keys with
                // import-time weights. They define the character's proportions and
                // must be preserved; only expression shapes may be animated/reset.
                identityWeights = new float[skin.sharedMesh.blendShapeCount];
                for (int i = 0; i < identityWeights.Length; i++)
                    identityWeights[i] = skin.GetBlendShapeWeight(i);
                for (int i = 0; i < VisemeShapeNames.Length; i++)
                    visemeShape[i] = VisemeShapeNames[i] == null ? -1 : skin.sharedMesh.GetBlendShapeIndex(VisemeShapeNames[i]);
                blinkL = skin.sharedMesh.GetBlendShapeIndex("Blink_Left");
                blinkR = skin.sharedMesh.GetBlendShapeIndex("Blink_Right");
                smile = skin.sharedMesh.GetBlendShapeIndex("Smile_Cheek");
                brow = skin.sharedMesh.GetBlendShapeIndex("Brow_Raise");
                jaw = skin.sharedMesh.GetBlendShapeIndex("Viseme_AA_JawOpen");
            }
            eyeL = FindBone("Eye.Left");
            eyeR = FindBone("Eye.Right");
            head = FindBone("Head");
            chest = FindBone("Chest");
            if (head) headRest = head.localRotation;
            if (chest) chestRest = chest.localRotation;
            if (eyeL) eyeRestL = eyeL.localRotation;
            if (eyeR) eyeRestR = eyeR.localRotation;
            locomotion = GetComponent<LyraLocomotionAnimator>();
            breathPhase = transform.position.x * 0.7f + transform.position.z * 0.3f;
            nextBlink = 1.5f + Random.value * 3f;
            initialized = true;
            if (!skin) Debug.LogWarning("[LyraRuntime] No SkinnedMeshRenderer found.", this);
        }

        private Transform FindBone(string name)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == name || t.name.EndsWith("." + name) || t.name.EndsWith(name)) return t;
            return null;
        }

        internal void Perform(float amplitude, bool speaking, float dt, DialogueViseme viseme = DialogueViseme.Neutral)
        {
            if (!initialized) Initialize();
            if (!skin || skin.sharedMesh.blendShapeCount == 0) return;
            int vi = (int)viseme;
            if (vi < 0 || vi > 4) vi = 4;
            // Target weights: active viseme shape + audio-driven jaw opening.
            float audioOpen = Mathf.Clamp01(amplitude * 8f);
            for (int i = 0; i < 5; i++)
            {
                int idx = visemeShape[i];
                if (idx < 0) continue;
                float target = (i == vi && speaking) ? 1f : 0f;
                if (i == 2) target = Mathf.Max(target, speaking ? audioOpen : 0f); // AA (index 2) also driven by amplitude
                float w = Mathf.MoveTowards(GetWeight(idx), target * 100f, dt * 600f);
                skin.SetBlendShapeWeight(idx, w);
            }
        }

        private float GetWeight(int idx) => skin.GetBlendShapeWeight(idx);

        internal void SetEmotion(string text)
        {
            if (!initialized) Initialize();
            var e = StoryActorPerformance.ClassifyEmotion(text ?? string.Empty);
            if (!skin || skin.sharedMesh.blendShapeCount == 0) return;
            if (smile >= 0)
            {
                float target = (e == StoryActorEmotion.Warm) ? 60f : 0f;
                skin.SetBlendShapeWeight(smile, Mathf.MoveTowards(GetWeight(smile), target, Time.unscaledDeltaTime * 200f));
            }
            if (brow >= 0 && (e == StoryActorEmotion.Curious || e == StoryActorEmotion.Concerned))
                skin.SetBlendShapeWeight(brow, Mathf.MoveTowards(GetWeight(brow), 40f, Time.unscaledDeltaTime * 200f));
            else if (brow >= 0)
                skin.SetBlendShapeWeight(brow, Mathf.MoveTowards(GetWeight(brow), 0f, Time.unscaledDeltaTime * 200f));
        }

        internal void SetLookTarget(Transform target)
        {
            lookTarget = target;
            if (locomotion) locomotion.SetLookTarget(target);
        }

        internal void ResetPose()
        {
            if (!initialized) Initialize();
            if (skin && skin.sharedMesh.blendShapeCount > 0)
            {
                // Restore the identity weights instead of zeroing every shape:
                // zeroing the MPFB macro shapes collapsed the face, neck and
                // upper arms into the head/clothing.
                for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                    skin.SetBlendShapeWeight(i, identityWeights != null && i < identityWeights.Length ? identityWeights[i] : 0f);
            }
            for (int i = 0; i < blinkSkins.Count; i++)
            {
                if (blinkSkinL[i] >= 0) blinkSkins[i].SetBlendShapeWeight(blinkSkinL[i], 0f);
                if (blinkSkinR[i] >= 0) blinkSkins[i].SetBlendShapeWeight(blinkSkinR[i], 0f);
            }
            if (head) head.localRotation = headRest;
        }

        private void LateUpdate()
        {
            if (!initialized) return;
            float dt = Time.unscaledDeltaTime;
            // Blinking with irregular intervals (PDF 4): lid blendshapes.
            blinkTimer += dt;
            if (blinkTimer >= nextBlink)
            {
                blinkTimer = 0f;
                nextBlink = 1.5f + Random.value * 3.5f;
                float blink = 1f;
                for (int i = 0; i < blinkSkins.Count; i++)
                {
                    if (blinkSkinL[i] >= 0) blinkSkins[i].SetBlendShapeWeight(blinkSkinL[i], 100f * blink);
                    if (blinkSkinR[i] >= 0) blinkSkins[i].SetBlendShapeWeight(blinkSkinR[i], 100f * blink);
                }
                // Close over ~80ms then reopen handled by moving weight back next frames.
                InvokeRepeating(nameof(ReopenEyes), 0.08f, 0f);
            }
            // Mirror brow expression onto secondary facial meshes (brows).
            if (skin && brow >= 0)
            {
                float browWeight = skin.GetBlendShapeWeight(brow);
                for (int i = 0; i < blinkSkins.Count; i++)
                    if (blinkSkinBrow[i] >= 0) blinkSkins[i].SetBlendShapeWeight(blinkSkinBrow[i], browWeight);
            }
            // Breathing: subtle chest rotation (PDF 6), unscaled so dialogue continues at timeScale=0.
            if (chest && (!locomotion || !locomotion.enabled))
            {
                breathPhase += dt * 1.4f;
                float breath = Mathf.Sin(breathPhase) * 1.5f;
                chest.localRotation = chestRest * Quaternion.Euler(breath, 0f, 0f);
            }
            // Eye/head look-at toward conversation target (PDF 4).
            if (lookTarget)
            {
                Vector3 dir = lookTarget.position - (head ? head.position : transform.position);
                if (dir.sqrMagnitude > 0.01f && dir.sqrMagnitude < 144f)
                {
                    Vector3 fwd = locomotion ? locomotion.FacingForward : transform.forward;
                    Vector3 local = Quaternion.Inverse(Quaternion.LookRotation(fwd, Vector3.up)) * dir.normalized;
                    float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -35f, 35f);
                    float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg, -20f, 20f);
                    if (head && (!locomotion || !locomotion.enabled))
                        head.localRotation = Quaternion.Slerp(head.localRotation, headRest * Quaternion.Euler(pitch, yaw, 0f), dt * 4f);
                    if (eyeL) eyeL.localRotation = Quaternion.Slerp(eyeL.localRotation, eyeRestL * Quaternion.Euler(pitch * 0.4f, yaw * 0.4f, 0f), dt * 6f);
                    if (eyeR) eyeR.localRotation = Quaternion.Slerp(eyeR.localRotation, eyeRestR * Quaternion.Euler(pitch * 0.4f, yaw * 0.4f, 0f), dt * 6f);
                }
            }
        }

        private void ReopenEyes()
        {
            for (int i = 0; i < blinkSkins.Count; i++)
            {
                if (blinkSkinL[i] >= 0) blinkSkins[i].SetBlendShapeWeight(blinkSkinL[i], 0f);
                if (blinkSkinR[i] >= 0) blinkSkins[i].SetBlendShapeWeight(blinkSkinR[i], 0f);
            }
            CancelInvoke(nameof(ReopenEyes));
        }
    }
}
