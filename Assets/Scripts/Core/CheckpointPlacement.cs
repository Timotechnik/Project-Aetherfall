using Aetherfall.Campaign;
using UnityEngine;

namespace Aetherfall.Core
{
    // Match WorldGenerator.CreatePlayer's standing character capsule. The saved
    // transform is its center, including when the player was crouching.
    public static class CheckpointPlacement
    {
        public const float StandingHeight = 1.8f;
        public const float Radius = .4f;
        public static Vector3 StartPosition => new Vector3(0f, 2.2f, -15f);
        private const float Clearance = .18f;
        private const float MaxSlope = .75f;

        private static bool IsFinite(Vector3 value)
        {
            return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
                !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
                !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        }

        public static bool TrySupportedPosition(Vector3 requested, out Vector3 position)
        {
            position = requested;
            if (!IsFinite(requested) || !CampaignTerrain.IsInside(requested)) return false;
            // Do not raycast from the sky: keep the original storey of an indoor
            // checkpoint rather than choosing an unrelated rooftop.
            if (!Physics.Raycast(requested + Vector3.up * .25f, Vector3.down,
                out var hit, 2.65f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (hit.rigidbody || hit.normal.y < MaxSlope ||
                hit.collider.GetComponentInParent<TransientCheckpointSurface>()) return false;
            position = new Vector3(requested.x, hit.point.y + StandingHeight * .5f + Clearance, requested.z);
            if (!IsFinite(position) || !CampaignTerrain.IsInside(position)) return false;

            // Require enough headroom to respawn standing, even if the player
            // entered the area while crouching. Ignore the player's own layer.
            Vector3 offset = Vector3.up * (StandingHeight * .5f - Radius);
            return !Physics.CheckCapsule(position - offset, position + offset, Radius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        public static bool CanRecord(Vector3 position)
        {
            return TrySupportedPosition(position, out var supported) &&
                Mathf.Abs(supported.y - position.y) <= .55f;
        }

        public static bool TryResolveNear(Vector3 requested, out Vector3 position)
        {
            if (TrySupportedPosition(requested, out position)) return true;
            if (!IsFinite(requested) || !CampaignTerrain.IsInside(requested)) return false;
            // Deterministic bounded search; keep the checkpoint near its floor.
            for (float radius = 1.5f; radius <= 24f; radius *= 2f)
                for (int i = 0; i < 12; i++)
                {
                    float angle = i * Mathf.PI / 6f;
                    Vector3 candidate = requested + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    if (TrySupportedPosition(candidate, out position)) return true;
                }
            return false;
        }

        public static bool TryResolve(Vector3 requested, out Vector3 position)
        {
            if (TryResolveNear(requested, out position)) return true;
            return TryResolveNear(StartPosition, out position);
        }
    }
}
