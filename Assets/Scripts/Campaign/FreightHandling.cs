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

        internal bool Delivered(Rigidbody body, Vector3 pad, float radius, bool held) =>
            DeliveredAt(body, pad, radius, held, Time.time);

        private bool DeliveredAt(Rigidbody body, Vector3 pad, float radius, bool held, float now)
        {
            Vector3 offset = body.position - pad;
            if (held || BuggyController.IsAttached(body) || offset.x * offset.x + offset.z * offset.z > radius * radius ||
                body.velocity.sqrMagnitude > .09f || body.angularVelocity.sqrMagnitude > .25f ||
                !Supported(body, pad))
            {
                stableSince = -1f;
                return false;
            }
            if (stableSince < 0f) stableSince = now;
            return now - stableSince >= .4f;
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

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Aetherfall/8. Fracht und Rückholung prüfen")]
        public static void CheckFreight()
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("Bitte den Play-Modus beenden.");
            Vector3 origin = new Vector3(3000, 0, 3000);
            Physics.SyncTransforms();
            if (Physics.CheckBox(origin, new Vector3(6,5,6)))
                throw new System.InvalidOperationException("Testbereich belegt.");
            var root = new GameObject("Temporary freight checks");
            root.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                GameObject Box(Vector3 local, Vector3 size)
                {
                    var item = new GameObject("Fixture");
                    item.hideFlags = HideFlags.HideAndDontSave;
                    item.transform.SetParent(root.transform);
                    item.transform.position = origin + local;
                    item.AddComponent<BoxCollider>().size = size;
                    return item;
                }
                void Require(bool ok, string step)
                {
                    if (!ok) throw new System.InvalidOperationException("Frachtprüfung: " + step);
                }
                Box(Vector3.zero, new Vector3(10,1,10));
                var cargo = Box(Vector3.up * .825f, new Vector3(1.05f,.65f,.65f)).AddComponent<Rigidbody>();
                var test = new FreightHandling();
                Vector3 pad = origin + Vector3.up * .63f;
                Physics.SyncTransforms();
                Require(!test.DeliveredAt(cargo,pad,1.7f,false,1f), "Sofortabgabe");
                Require(!test.DeliveredAt(cargo,pad,1.7f,false,1.35f), "Mindestdauer");
                Require(!test.DeliveredAt(cargo,pad,1.7f,true,1.5f), "Gehalten");
                Require(!test.DeliveredAt(cargo,pad,1.7f,false,2f), "Erneutes Ablegen");
                Require(test.DeliveredAt(cargo,pad,1.7f,false,2.5f), "Stabile Ablage");
                cargo.transform.position = origin + Vector3.up * 1.2f;
                Physics.SyncTransforms();
                Require(!test.DeliveredAt(cargo,pad,1.7f,false,3f), "In der Luft");
                Box(Vector3.up, Vector3.one);
                cargo.transform.position = origin - Vector3.up * 2f;
                Physics.SyncTransforms();
                Require(test.Recover(cargo,origin + Vector3.up * 2.25f,null,null,32f,out _),
                    "Verlorene Fracht");
                Vector3 offset = cargo.position - origin;
                Require(offset.y > 1f && offset.y < 1.2f &&
                    new Vector2(offset.x,offset.z).magnitude > 1.4f, "Blockierter Rückholpunkt");
                Debug.Log("Aetherfall FREIGHT PASS");
            }
            finally
            {
                Object.DestroyImmediate(root);
                Physics.SyncTransforms();
            }
        }
#endif
    }
}
