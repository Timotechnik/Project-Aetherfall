using Aetherfall.Audio;
using Aetherfall.Core;
using UnityEngine;

namespace Aetherfall.Player
{
    [DefaultExecutionOrder(-50)]
    public class KineticGlove : MonoBehaviour
    {
        public float grabRange = 18f;
        public float holdDistance = 3.2f;
        public float launchForce = 38f;
        public float pullSpeed = 16f;
        public int ConsumedFireFrame { get; private set; } = -1;
        internal Rigidbody HeldBody => heldObject;
        public bool IsHoldingObject => heldObject != null;
        private Vector3 localGrabPoint;
        public float HeldMass => heldObject ? heldObject.mass : 0f;
        public Vector3 GrabWorldPoint => heldObject ? heldObject.transform.TransformPoint(localGrabPoint) : transform.position;
        public float CarryLoad => Mathf.Clamp01(HeldMass / 150f);

        private PlayerController player;
        private Camera cam;
        private Rigidbody heldObject;
        private bool originalGravity;
        private RigidbodyConstraints originalConstraints;
        private CollisionDetectionMode originalCollisionMode;

        private void Start()
        {
            player = GetComponent<PlayerController>();
            cam = player.playerCamera;
        }

        private void Update()
        {
            var input = GameInput.Current;
            if (!cam || !input || !player || Time.timeScale == 0f || player.IsInVehicle || player.currentHealth <= 0f || Aetherfall.UI.CampaignConversation.ConsumesInput) return;

            if (input.Glove)
            {
                var carry = player.PhysicalCarry;
                if (carry && carry.Held) carry.BeginLower();
                else if (heldObject) ReleaseObject(false);
                else if (!player.IsMotionLocked)
                {
                    bool lifted = false;
                    if (carry && Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit nearby, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                    {
                        Rigidbody candidate = nearby.rigidbody;
                        if (candidate && !candidate.GetComponent<Aetherfall.AI.BossProjectile>())
                            lifted = carry.TryLift(candidate);
                    }
                    if (!lifted) TryGrabObject();
                }
            }
            if (heldObject && input.FirePressed && !player.IsMotionLocked)
            {
                ConsumedFireFrame = Time.frameCount;
                ReleaseObject(true);
            }
        }

        private void FixedUpdate()
        {
            if (!heldObject || !cam) return;
            if(player && player.IsMotionLocked){ReleaseObject(false);return;}
            if(!player||player.IsInVehicle||player.currentHealth<=0f||Vector3.Distance(cam.transform.position,heldObject.position)>grabRange*1.5f){ReleaseObject(false);return;}
            float distance=holdDistance;
            if(Physics.Raycast(cam.transform.position,cam.transform.forward,out var obstacle,holdDistance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)&&obstacle.rigidbody!=heldObject)
                distance=Mathf.Max(.3f,obstacle.distance-.6f);
            Vector3 target = cam.transform.position + cam.transform.forward * distance;
            // Sweep the actual rigidbody shape before moving toward the hold point.
            Vector3 desiredVelocity = Vector3.ClampMagnitude((target - heldObject.position) * pullSpeed, 26f);
            float step = desiredVelocity.magnitude * Time.fixedDeltaTime;
            if (step > .0001f && heldObject.SweepTest(desiredVelocity.normalized, out var obstruction,
                step + .05f, QueryTriggerInteraction.Ignore))
            {
                float safeSpeed = Mathf.Max(0f, obstruction.distance - .05f) / Mathf.Max(.0001f, Time.fixedDeltaTime);
                desiredVelocity = Vector3.ClampMagnitude(desiredVelocity, safeSpeed);
            }
            // Limit acceleration without teleporting the held body.
            Vector3 nextVelocity = Vector3.MoveTowards(heldObject.velocity, desiredVelocity, 65f * Time.fixedDeltaTime);
            if (step > .0001f && nextVelocity.sqrMagnitude > desiredVelocity.sqrMagnitude)
                nextVelocity = Vector3.ClampMagnitude(nextVelocity, desiredVelocity.magnitude);
            // Acceleration smoothing can change direction: validate the final displacement too.
            float finalStep = nextVelocity.magnitude * Time.fixedDeltaTime;
            if (finalStep > .0001f && heldObject.SweepTest(nextVelocity.normalized, out var finalHit,
                finalStep + .05f, QueryTriggerInteraction.Ignore))
            {
                nextVelocity = Vector3.ClampMagnitude(nextVelocity,
                    Mathf.Max(0f, finalHit.distance - .05f) / Mathf.Max(.0001f, Time.fixedDeltaTime));
            }
            heldObject.velocity = nextVelocity;
        }

        private void TryGrabObject()
        {
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, grabRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            Rigidbody candidate = hit.rigidbody;
            if (candidate && candidate.GetComponent<Aetherfall.AI.BossProjectile>()) return;
            if (!candidate || candidate.isKinematic || candidate.mass > 150f || candidate.transform.IsChildOf(player.transform)) return;

            Aetherfall.Vehicles.BuggyController.Detach(candidate);
            heldObject = candidate;
            localGrabPoint=candidate.transform.InverseTransformPoint(hit.point);
            originalGravity = candidate.useGravity;
            originalConstraints = candidate.constraints;
            originalCollisionMode = candidate.collisionDetectionMode;
            candidate.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            candidate.useGravity = false;
            candidate.freezeRotation = true;
            ProceduralAudioManager.Instance?.PlayKineticPulse(false);
        }

        private void OnDisable() => ReleaseObject(false);

        public void ReleaseObject(bool launch)
        {
            if (!heldObject) return;
            heldObject.useGravity = originalGravity;
            heldObject.constraints = originalConstraints;
            heldObject.collisionDetectionMode=originalCollisionMode;
            if (!launch) heldObject.velocity = Vector3.ClampMagnitude(heldObject.velocity, 2f);
            if (launch && cam)
            {
                float multiplier = Mathf.Pow(1.35f, Mathf.Clamp(GameManager.Instance.CurrentSave.gloveUpgrades,0,8));
                // Preserve upgrade scaling while bounding the kinetic energy of heavier freight.
                float massFactor = Mathf.Sqrt(10f / Mathf.Max(10f, heldObject.mass));
                float launchSpeed = launchForce * multiplier * massFactor;
                if (heldObject.SweepTest(cam.transform.forward, out var hit,
                    launchSpeed * Time.fixedDeltaTime + .05f, QueryTriggerInteraction.Ignore))
                    launchSpeed = Mathf.Min(launchSpeed, Mathf.Max(0f, hit.distance - .05f) / Mathf.Max(.0001f, Time.fixedDeltaTime));
                heldObject.velocity = cam.transform.forward * launchSpeed;
                ProceduralAudioManager.Instance?.PlayKineticPulse(true);
            }
            heldObject = null;
            localGrabPoint=Vector3.zero;
        }
    }
}
