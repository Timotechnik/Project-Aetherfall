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

        private PlayerController player;
        private Camera cam;
        private Rigidbody heldObject;
        private bool originalGravity;
        private bool originalRotationLock;

        private void Start()
        {
            player = GetComponent<PlayerController>();
            cam = player.playerCamera;
        }

        private void Update()
        {
            var input = GameInput.Current;
            if (!cam || !input || Time.timeScale == 0f || player.IsInVehicle || player.currentHealth <= 0f) return;

            if (input.Glove)
            {
                if (heldObject) ReleaseObject(false);
                else TryGrabObject();
            }
            if (heldObject && input.FirePressed)
            {
                ConsumedFireFrame = Time.frameCount;
                ReleaseObject(true);
            }
        }

        private void FixedUpdate()
        {
            if (!heldObject || !cam) return;
            Vector3 target = cam.transform.position + cam.transform.forward * holdDistance;
            heldObject.velocity = Vector3.ClampMagnitude((target - heldObject.position) * pullSpeed, 26f);
        }

        private void TryGrabObject()
        {
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, grabRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return;
            Rigidbody candidate = hit.rigidbody;
            if (!candidate || candidate.isKinematic || candidate.mass > 150f) return;

            heldObject = candidate;
            originalGravity = candidate.useGravity;
            originalRotationLock = candidate.freezeRotation;
            candidate.useGravity = false;
            candidate.freezeRotation = true;
            ProceduralAudioManager.Instance?.PlayKineticPulse(false);
        }

        public void ReleaseObject(bool launch)
        {
            if (!heldObject) return;
            heldObject.useGravity = originalGravity;
            heldObject.freezeRotation = originalRotationLock;
            if (launch && cam)
            {
                float multiplier = Mathf.Pow(1.35f, GameManager.Instance.CurrentSave.gloveUpgrades);
                heldObject.velocity = cam.transform.forward * launchForce * multiplier;
                ProceduralAudioManager.Instance?.PlayKineticPulse(true);
            }
            heldObject = null;
        }
    }
}
