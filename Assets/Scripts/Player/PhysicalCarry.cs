using UnityEngine;
using Aetherfall.Campaign;

namespace Aetherfall.Player
{
    [DisallowMultipleComponent]
    public sealed class PhysicalCarry : MonoBehaviour
    {
        public Rigidbody Held { get; private set; }
        public float Phase { get; private set; }
        public bool Lowering { get; private set; }
        public float Load => Held ? Mathf.Clamp01(Held.mass / HumanMotionRules.MaxPhysicalCarryMass) : 0f;
        public float SpeedScale => Held ? HumanMotionRules.PhysicalCarrySpeed(Held.mass) : 1f;
        private Vector3 startLocal;
        private Vector3 lowerWorldTarget;
        private float lowerElapsed;
        private Quaternion carryLocalRotation;
        private CollisionDetectionMode originalCollisionMode;
        private bool originalGravity;
        private RigidbodyConstraints originalConstraints;
        private PlayerController player;

        public bool TryLift(Rigidbody body)
        {
            if (!player) player = GetComponent<PlayerController>();
            if (Held || !body || body.isKinematic || !HumanMotionRules.CanPhysicalCarry(body.mass) ||
                !player || player.IsMotionLocked || player.IsAirborne || player.IsSwimming || player.IsInVehicle ||
                body.transform.IsChildOf(transform) || Vector3.Distance(body.worldCenterOfMass, transform.position) > 1.6f) return false;
            var glove = GetComponentInChildren<KineticGlove>(true);
            if (glove && glove.IsHoldingObject) return false;
            Held = body;
            Phase = 0f;
            Lowering = false;
            startLocal = transform.InverseTransformPoint(body.worldCenterOfMass);
            carryLocalRotation = Quaternion.Inverse(transform.rotation) * body.rotation;
            originalCollisionMode = body.collisionDetectionMode;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            originalGravity = body.useGravity;
            originalConstraints = body.constraints;
            return true;
        }

        public void BeginLower()
        {
            if (!Held || Lowering) return;
            if (Phase < .35f) { Release(); return; }
            Vector3 ahead = transform.position + transform.forward * .65f;
            if (!Physics.Raycast(ahead + Vector3.up * .8f, Vector3.down, out RaycastHit ground, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                ground.rigidbody == Held || ground.normal.y < .65f || ground.transform.IsChildOf(transform)) return;
            var shape = Held.GetComponentInChildren<Collider>();
            float clearance = shape ? Held.worldCenterOfMass.y - shape.bounds.min.y : .15f;
            startLocal = transform.InverseTransformPoint(ground.point + Vector3.up * (Mathf.Max(.03f, clearance) + .025f));
            lowerWorldTarget = transform.TransformPoint(startLocal);
            lowerElapsed = 0f;
            Lowering = true;
        }

        private void FixedUpdate()
        {
            if (!Held) return;
            if (!player || player.currentHealth <= 0f || player.IsMotionLocked || player.IsAirborne || player.IsSwimming || player.IsInVehicle)
            { Release(); return; }
            float dt = Time.fixedDeltaTime;
            if (Lowering)
            {
                lowerElapsed += dt;
                if (lowerElapsed > HumanMotionRules.LiftDuration(Held.mass) + 1.5f ||
                    Vector3.Distance(transform.position, lowerWorldTarget) > 1.8f)
                {
                    Lowering = false;
                    Phase = 1f;
                    return;
                }
            }
            Phase = Mathf.Clamp01(Phase + (Lowering ? -1f : 1f) * dt / HumanMotionRules.LiftDuration(Held.mass));
            if (Lowering && Phase <= .35f && Vector3.Distance(Held.worldCenterOfMass, lowerWorldTarget) < .12f) { Release(); return; }
            if (Lowering) Phase = Mathf.Max(.35f, Phase);
            if (Phase < .35f) return;
            Held.useGravity = false;
            Vector3 target = transform.TransformPoint(Vector3.Lerp(startLocal, new Vector3(0f, .95f, .65f), HumanMotionRules.LiftHeight(Phase)));
            if (Lowering) target = Vector3.Lerp(lowerWorldTarget, transform.TransformPoint(new Vector3(0f, .95f, .65f)), HumanMotionRules.LiftHeight(Phase));
            Vector3 error = target - Held.worldCenterOfMass;
            if (error.magnitude > 1.8f) { Release(); return; }
            Vector3 velocity = Vector3.ClampMagnitude(error * 8f, 3f);
            if (velocity.sqrMagnitude > .0001f && Held.SweepTest(velocity.normalized, out RaycastHit hit, velocity.magnitude * dt + .03f, QueryTriggerInteraction.Ignore))
                velocity = Vector3.ProjectOnPlane(velocity, hit.normal);
            Vector3 nextVelocity = Vector3.MoveTowards(Held.velocity, velocity, 12f * dt);
            float step = nextVelocity.magnitude * dt;
            if (step > .0001f && Held.SweepTest(nextVelocity.normalized, out RaycastHit obstruction, step + .025f, QueryTriggerInteraction.Ignore))
                nextVelocity = Vector3.ClampMagnitude(nextVelocity, Mathf.Max(0f, obstruction.distance - .025f) / dt);
            Held.velocity = nextVelocity;
            Quaternion delta = transform.rotation * carryLocalRotation * Quaternion.Inverse(Held.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            if (axis.sqrMagnitude > .001f && !float.IsNaN(axis.x))
            {
                Vector3 desiredAngular = Vector3.ClampMagnitude(axis.normalized * angle * Mathf.Deg2Rad * 5f, 2f);
                Held.angularVelocity = Vector3.MoveTowards(Held.angularVelocity, desiredAngular, 8f * dt);
            }
        }

        public void Release()
        {
            if (Held)
            {
                Held.useGravity = originalGravity;
                Held.constraints = originalConstraints;
                Held.collisionDetectionMode = originalCollisionMode;
                Held.velocity = Vector3.ClampMagnitude(Held.velocity, 2f);
            }
            Held = null;
            Phase = 0f;
            Lowering = false;
        }
        private void OnDisable() => Release();
    }
}
