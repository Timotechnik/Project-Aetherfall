using Aetherfall.Core;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal static class MissionDeployment
    {
        // Reserve the entire group before creating the first actor. Query near
        // street level so a roof above a street cannot become a spawn point.
        internal static bool Plan(Vector3 center, Vector3 player, int seed, int count, Vector3[] slots)
        {
            if (count < 1 || count > slots.Length) return false;
            Physics.SyncTransforms();
            for (int i = 0; i < count; i++)
            {
                bool found = false;
                for (int attempt = 0; attempt < 64; attempt++)
                {
                    float angle = seed * .78f + i * (2f * Mathf.PI / count) + (attempt % 16) * Mathf.PI / 8f;
                    float radius = 10f + 4f * (attempt / 16);
                    Vector3 origin = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                    origin.y = 2.4f;
                    if (!Physics.Raycast(origin, Vector3.down, out var hit, 2.4f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore) || hit.rigidbody || hit.normal.y < .85f ||
                        hit.point.y > 1.15f || hit.collider.GetComponentInParent<TransientCheckpointSurface>()) continue;
                    Vector3 point = hit.point + Vector3.up * 1.12f;
                    if (!CampaignTerrain.IsInside(point) || (point - player).sqrMagnitude < 36f) continue;
                    bool occupied = false;
                    for (int j = 0; j < i; j++)
                        if ((slots[j] - point).sqrMagnitude < 9f) { occupied = true; break; }
                    if (occupied || Physics.CheckCapsule(point - Vector3.up * .5f, point + Vector3.up * .5f,
                        .51f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 toward = center - point;
                    toward.y = 0f;
                    if (Physics.SphereCast(point,.45f,toward.normalized,out _,toward.magnitude - 2f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                    slots[i] = point;
                    found = true;
                    break;
                }
                if (!found) return false;
            }
            return true;
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Aetherfall/9. Aufstellung von Gegnergruppen prüfen")]
        public static void CheckDeployment()
        {
            if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                throw new System.InvalidOperationException("Bitte den Play-Modus beenden.");
            Vector3 center = new Vector3(1100f,1.25f,850f);
            Physics.SyncTransforms();
            if (Physics.CheckBox(center, new Vector3(26,4,26)))
                throw new System.InvalidOperationException("Testbereich bereits belegt.");
            var fixture = new GameObject("Temporary deployment test");
            fixture.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                fixture.transform.position = center - Vector3.up * 1.25f;
                var floor = fixture.AddComponent<BoxCollider>();
                floor.size = new Vector3(50,1,50);
                var slots = new Vector3[3];
                if (!Plan(center, center, 1, 3, slots))
                    throw new System.InvalidOperationException("Freie Gruppe abgelehnt.");
                Vector3 player = slots[0];
                if (!Plan(center, player, 1, 3, slots))
                    throw new System.InvalidOperationException("Keine Ausweichposition gefunden.");
                for (int i = 0; i < slots.Length; i++)
                {
                    if (Vector3.Distance(slots[i], player) < 6f)
                        throw new System.InvalidOperationException("Spielerabstand unterschritten.");
                    for (int j = 0; j < i; j++)
                        if (Vector3.Distance(slots[i], slots[j]) < 3f)
                            throw new System.InvalidOperationException("Aufstellung überlappt.");
                }
                floor.enabled = false;
                if (Plan(center, center, 2, 2, slots))
                    throw new System.InvalidOperationException("Aufstellung ohne Boden.");
                floor.enabled = true;
                floor.size = new Vector3(50,4,50);
                if (Plan(center, center, 2, 2, slots))
                    throw new System.InvalidOperationException("Dach als Straße erkannt.");
                Debug.Log("Aetherfall DEPLOYMENT PASS");
            }
            finally
            {
                Object.DestroyImmediate(fixture);
                Physics.SyncTransforms();
            }
        }
#endif
    }
}
