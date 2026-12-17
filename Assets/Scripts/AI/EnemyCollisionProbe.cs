using Aetherfall.Campaign;
using Aetherfall.Core;
using UnityEngine;

namespace Aetherfall.AI
{
    // One reusable query buffer per enemy; no allocations during navigation.
    public sealed class EnemyCollisionProbe
    {
        private readonly RaycastHit[] hits = new RaycastHit[24];
        private readonly Collider[] overlaps = new Collider[24];
        private readonly Transform owner;
        private const float Skin = .045f;

        public EnemyCollisionProbe(Transform owner) { this.owner = owner; }

        private bool Own(Collider collider) => collider &&
            (collider.transform == owner || collider.transform.IsChildOf(owner));
        private static bool Target(Collider collider, Transform target) => collider && target &&
            (collider.transform == target || collider.transform.IsChildOf(target));

        public bool ClearSight(Vector3 origin, Vector3 target, Transform allowedTarget)
        {
            // Rays originating inside a collider do not report that collider in
            // Unity. Explicitly reject a wall that overlaps the enemy's eye.
            int near = Physics.OverlapSphereNonAlloc(origin, .035f, overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (near >= overlaps.Length) return false;
            for (int i = 0; i < near; i++)
                if (!Own(overlaps[i]) && !Target(overlaps[i], allowedTarget)) return false;

            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            if (distance <= .001f) return true;
            int count = Physics.RaycastNonAlloc(origin, delta / distance, hits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count >= hits.Length) return false; // saturated query: not safe to assume clear
            for (int i = 0; i < count; i++)
                if (!Own(hits[i].collider) && !Target(hits[i].collider, allowedTarget)) return false;
            return true;
        }

        public bool TryStep(Vector3 next, float radius, float height, out Vector3 grounded)
        {
            grounded = next;
            Vector3 current = owner.position;
            if (!CampaignTerrain.IsInside(next)) return false;
            float half = Mathf.Max(height * .5f, radius);
            // Probe just above foot level, allowing small steps but not another
            // actor's head, a physics crate or an upper storey.
            Vector3 origin = new Vector3(next.x, current.y - half + .52f, next.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 1.7f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count >= hits.Length) return false;
            RaycastHit ground = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
                if (!Own(hits[i].collider) && hits[i].distance < best)
                {
                    best = hits[i].distance;
                    ground = hits[i];
                }
            if (!ground.collider || ground.rigidbody || ground.normal.y < .766f ||
                ground.collider.GetComponentInParent<TransientCheckpointSurface>()) return false;
            // Keep the capsule's curved base clear of sloped terrain.
            float elevation = ground.point.y + half + .025f + radius * (1f / ground.normal.y - 1f);
            if (Mathf.Abs(elevation - current.y) > .65f) return false;
            grounded.y = elevation;
            if (!CampaignTerrain.IsInside(grounded)) return false;

            float shell = Mathf.Max(.05f, radius - Skin);
            Vector3 axis = Vector3.up * (half - radius);
            int occupied = Physics.OverlapCapsuleNonAlloc(grounded - axis, grounded + axis,
                shell, overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (occupied >= overlaps.Length) return false;
            for (int i = 0; i < occupied; i++)
                if (!Own(overlaps[i])) return false;

            // Sweep from the actual capsule center, without the previous forward
            // offset that could skip thin walls. Raise to the higher of the two
            // foot levels to allow the small permitted step onto a ledge.
            Vector3 a = current; a.y = Mathf.Max(current.y, grounded.y);
            Vector3 b = grounded; b.y = a.y;
            Vector3 travel = b - a;
            float length = travel.magnitude;
            if (length <= .001f) return true;
            count = Physics.CapsuleCastNonAlloc(a - axis, a + axis, shell, travel / length,
                hits, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count >= hits.Length) return false;
            for (int i = 0; i < count; i++)
                if (!Own(hits[i].collider)) return false;
            return true;
        }
    }
}
