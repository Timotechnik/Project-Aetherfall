using Aetherfall.Player;
using Aetherfall.Vehicles;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class FreightHandling
    {
        private float stableSince = -1f;
        private float retryAt;
        private readonly Collider[] obstacles = new Collider[16];
        private readonly RaycastHit[] floors = new RaycastHit[12];

        internal void Reset() { stableSince = -1f; retryAt = 0f; }

        internal bool Delivered(Rigidbody body, Vector3 pad, float radius, bool held)
        {
            Vector3 offset = body.position - pad;
            if (held || BuggyController.IsAttached(body) || offset.x * offset.x + offset.z * offset.z > radius * radius ||
                body.velocity.sqrMagnitude > .09f || body.angularVelocity.sqrMagnitude > .25f ||
                !Supported(body, pad))
            {
                stableSince = -1f;
                return false;
            }
            if (stableSince < 0f) stableSince = Time.time;
            return Time.time - stableSince >= .4f;
        }

        private bool Supported(Rigidbody body, Vector3 pad)
        {
            var box = body.GetComponent<BoxCollider>();
            if (!box || !Physics.Raycast(body.position, Vector3.down, out var hit, 1.2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            return !hit.rigidbody && hit.normal.y >= .8f &&
                Mathf.Abs(hit.point.y - pad.y) < .35f &&
                Mathf.Abs(box.bounds.min.y - hit.point.y) < .09f;
        }

        internal bool Recover(Rigidbody body, Vector3 home, PlayerController player,
            GameInput input, float limit, out string prompt)
        {
            prompt = null;
            Vector3 delta = body.position - home;
            bool lost = body.position.y < 0f || body.position.y > 20f ||
                delta.sqrMagnitude > limit * limit;
            if (!lost)
            {
                if (!player || player.IsInVehicle || (delta.x * delta.x + delta.z * delta.z < .64f && Mathf.Abs(delta.y) < 2f) ||
                    (player.transform.position - home).sqrMagnitude > 3.5f * 3.5f) return false;
                prompt = "Aktion · Fracht zum Ausgangspunkt zurückholen";
                if (!input.Interact) return false;
                input.ConsumeInteraction();
            }
            BuggyController.Detach(body);
            stableSince = -1f;
            prompt = "Rückholpunkt blockiert · Platz für die Fracht schaffen.";
            if (Time.time < retryAt) return true;
            retryAt = Time.time + .5f;
            Physics.SyncTransforms();
            for (int i = 0; i <= 16; i++)
            {
                float angle = i * Mathf.PI / 4f;
                float distance = i == 0 ? 0f : i <= 8 ? 1.6f : 2.8f;
                Vector3 point = home + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
                if (!FreeSpot(body, player, ref point)) continue;
                body.rotation = Quaternion.identity;
                body.position = point;
                body.velocity = body.angularVelocity = Vector3.zero;
                body.WakeUp();
                prompt = "Fracht zurückgeholt.";
                return true;
            }
            return true;
        }

        private bool FreeSpot(Rigidbody body, PlayerController player, ref Vector3 point)
        {
            int count = Physics.RaycastNonAlloc(point + Vector3.up, Vector3.down, floors, 4f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count >= floors.Length) return false;
            RaycastHit ground = default;
            for (int i = 0; i < count; i++)
                if (floors[i].rigidbody != body && (!ground.collider || floors[i].distance < ground.distance))
                    ground = floors[i];
            if (!ground.collider || ground.rigidbody || ground.normal.y < .9f ||
                Mathf.Abs(ground.point.y - .6f) > .35f) return false;
            point.y = ground.point.y + .6f;
            if (player && (player.transform.position - point).sqrMagnitude < 1.5f) return false;
            count = Physics.OverlapBoxNonAlloc(point, new Vector3(.57f,.4f,.5f), obstacles,
                Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count >= obstacles.Length) return false;
            for (int i = 0; i < count; i++)
                if (obstacles[i].attachedRigidbody != body) return false;
            return true;
        }
    }
}
