using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// NPC locomotion controller for Lyra (PDF part 19): smooth velocity-based
    /// walk/run blend on theAnimator, turn-in-place, acceleration lean, and
    /// root-motion-safe movement. Drives the existing Animator float
    /// parameters (Speed, Direction) if present; otherwise procedural bone
    /// swing. Does NOT replace PlayerController or story logic.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class LyraLocomotionController : MonoBehaviour
    {
        public float walkSpeed = 1.4f;
        public float runSpeed = 3.5f;
        public float turnSpeed = 120f;
        public float accelLeanMax = 6f;

        private Animator animator;
        private Vector3 lastPos;
        private float speedSmooth;
        private float speedVelocity;
        private int speedHash, dirHash;
        private LyraLocomotionAnimator animatorDriver;
        private float lastYaw;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            lastPos = transform.position;
            speedHash = Animator.StringToHash("Speed");
            dirHash = Animator.StringToHash("Direction");
            animatorDriver = GetComponent<LyraLocomotionAnimator>();
            lastYaw = transform.eulerAngles.y;
        }

        private void LateUpdate()
        {
            Vector3 pos = transform.position;
            Vector3 delta = pos - lastPos;
            lastPos = pos;
            delta.y = 0f;
            float instSpeed = delta.magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
            speedSmooth = Mathf.SmoothDamp(speedSmooth, instSpeed, ref speedVelocity, 0.15f);
            float normSpeed = Mathf.Clamp01(speedSmooth / runSpeed);
            float yawRate = Mathf.DeltaAngle(lastYaw, transform.eulerAngles.y) / Mathf.Max(Time.deltaTime, 1e-4f);
            lastYaw = transform.eulerAngles.y;
            if (animatorDriver) animatorDriver.SetMotion(speedSmooth, yawRate);

            if (animator && animator.runtimeAnimatorController)
            {
                animator.SetFloat(speedHash, normSpeed);
                // Direction relative to facing (simplified: forward = 0).
                animator.SetFloat(dirHash, 0f);
            }

            // Acceleration lean on Hips/Spine (subtle, PDF 19).
            float accel = (instSpeed - speedSmooth) * 10f;
            float lean = Mathf.Clamp(accel * 0.1f, -accelLeanMax, accelLeanMax);
            var hips = FindBone("Hips");
            if (hips && !animatorDriver)
                hips.localRotation = Quaternion.Euler(lean, hips.localEulerAngles.y, hips.localEulerAngles.z);
        }

        private Transform FindBone(string name)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        // External intent API for story/NPC systems (no player input).
        public void MoveIntent(Vector3 worldDirection, float speed)
        {
            if (speed < 0.01f) return;
            Vector3 dir = worldDirection.normalized;
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(animatorDriver && Vector3.Dot(animatorDriver.FacingForward, transform.forward) < 0f ? -dir : dir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
            }
            transform.position += dir * speed * Time.deltaTime;
        }
    }
}
