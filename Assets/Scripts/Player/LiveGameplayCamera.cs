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
        private readonly RaycastHit[] hits = new RaycastHit[32];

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
            if (Probe(pivot, direction, Distance, out var hit))
                distance = Mathf.Max(.2f, hit.distance - .12f);
            Vector3 desired = pivot + direction * distance;
            Vector3 next = Vector3.Lerp(transform.position, desired, blend);
            Vector3 offset = next - pivot;
            if (offset.sqrMagnitude > .001f && Probe(pivot, offset.normalized, offset.magnitude, out var obstruction))
                next = pivot + offset.normalized * Mathf.Max(.05f, obstruction.distance - .12f);
            transform.position = next;
            transform.LookAt(pivot);
        }

        private bool Probe(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearest)
        {
            nearest = default;
            float best = float.PositiveInfinity;
            int count = Physics.SphereCastNonAlloc(origin, .18f, direction, hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || hit.collider.transform.IsChildOf(Target.transform) || hit.distance >= best) continue;
                best = hit.distance;
                nearest = hit;
            }
            return nearest.collider != null;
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
