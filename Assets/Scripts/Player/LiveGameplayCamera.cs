using UnityEngine;

namespace Aetherfall.Player
{
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(100)]
    public sealed class LiveGameplayCamera : MonoBehaviour
    {
        public PlayerController Target;
        public float Distance = 4.5f;
        public float Height = 1.8f;
        public float FollowRate = 12f;
        private Camera source;
        private Camera output;
        private bool sourceWasEnabled;
        private bool bodyWasVisible;
        private bool initialized;

        public bool Bind(PlayerController player)
        {
            if (initialized || !player || !player.playerCamera || !player.AttachLyraBody()) return false;
            Target = player;
            source = player.playerCamera;
            output = GetComponent<Camera>();
            if (source == output) return false;
            sourceWasEnabled = source.enabled;
            bodyWasVisible = player.ThirdPersonBodyVisible;
            output.CopyFrom(source);
            output.enabled = true;
            source.enabled = false;
            player.SetThirdPersonBodyVisible(true);
            initialized = true;
            Follow(1f);
            return true;
        }

        private void LateUpdate()
        {
            if (initialized && Target) Follow(1f - Mathf.Exp(-FollowRate * Time.unscaledDeltaTime));
        }

        private void Follow(float blend)
        {
            Vector3 pivot = Target.transform.position + Vector3.up * Height;
            Vector3 direction = -Target.transform.forward;
            float distance = Distance;
            if (Physics.SphereCast(pivot, .18f, direction, out var hit, Distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(.2f, hit.distance - .12f);
            Vector3 desired = pivot + direction * distance;
            Vector3 next = Vector3.Lerp(transform.position, desired, blend);
            Vector3 offset = next - pivot;
            if (offset.sqrMagnitude > .001f && Physics.SphereCast(pivot, .18f, offset.normalized, out var obstruction, offset.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                next = pivot + offset.normalized * Mathf.Max(.05f, obstruction.distance - .12f);
            transform.position = next;
            transform.LookAt(pivot);
        }

        private void OnDisable()
        {
            if (!initialized) return;
            if (source) source.enabled = sourceWasEnabled;
            if (Target) Target.SetThirdPersonBodyVisible(bodyWasVisible);
            if (output) output.enabled = false;
            initialized = false;
        }
    }
}
