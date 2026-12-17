using System;
using Aetherfall.Core;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    public static class CheckpointRegressionChecks
    {
        [MenuItem("Aetherfall/5. Kontrollpunkt-Kollisionen prüfen")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Kontrollpunktprüfung nur außerhalb des Play-Modus.");
            // Isolated fixture high above the terrain in MainWorld. Never move or
            // destroy an existing scene object; clean up only the test-owned root.
            Vector3 center = new Vector3(1100f, 65f, 850f);
            Physics.SyncTransforms();
            if (Physics.CheckBox(center, new Vector3(16f, 5f, 16f),
                Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("Testbereich nicht frei. MainWorld ohne Play-Modus öffnen.");
            var root = new GameObject("Temporary checkpoint regression");
            root.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var floor = Box(root.transform, center - Vector3.up * .5f, new Vector3(28f, 1f, 28f));
                Vector3 requested = center + Vector3.up * .91f;
                Physics.SyncTransforms();
                Require(CheckpointPlacement.CanRecord(requested), "Fester Boden");
                Require(CheckpointPlacement.TryResolveNear(requested, out var valid) &&
                    Mathf.Abs(valid.x - requested.x) < .001f && Mathf.Abs(valid.z - requested.z) < .001f,
                    "Gleicher Kontrollpunkt bei freier Geometrie");

                var deck = floor.AddComponent<TransientCheckpointSurface>();
                Require(!CheckpointPlacement.CanRecord(requested), "Bewegliche Plattform");
                UnityEngine.Object.DestroyImmediate(deck);

                var body = floor.AddComponent<Rigidbody>();
                body.isKinematic = true;
                Physics.SyncTransforms();
                Require(!CheckpointPlacement.CanRecord(requested), "Rigidbody als Untergrund");
                UnityEngine.Object.DestroyImmediate(body);

                var roof = Box(root.transform, center + Vector3.up * 1.65f,
                    new Vector3(.9f, .4f, .9f));
                Physics.SyncTransforms();
                Require(!CheckpointPlacement.CanRecord(requested), "Zu geringe Stehhöhe");
                Require(CheckpointPlacement.TryResolveNear(requested, out var recovered) &&
                    Vector3.Distance(requested, recovered) >= 1f &&
                    Mathf.Abs(requested.y - recovered.y) <= .55f,
                    "Freie Ausweichposition auf demselben Stockwerk");
                UnityEngine.Object.DestroyImmediate(roof);

                Physics.SyncTransforms();
                Require(!CheckpointPlacement.CanRecord(requested + Vector3.up * 8f),
                    "Kein Kontrollpunkt in der Luft");
                Require(!CheckpointPlacement.TryResolveNear(new Vector3(99999f, 2f, 0), out _),
                    "Außerhalb der Welt");
                Debug.Log("Aetherfall CHECKPOINT REGRESSION PASS");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                Physics.SyncTransforms();
            }
        }

        private static GameObject Box(Transform root, Vector3 position, Vector3 size)
        {
            var obj = new GameObject("Fixture collider");
            obj.hideFlags = HideFlags.HideAndDontSave;
            obj.transform.SetParent(root);
            obj.transform.position = position;
            obj.AddComponent<BoxCollider>().size = size;
            return obj;
        }

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("Checkpoint regression: " + name);
            Debug.Log("PASS: " + name);
        }
    }
}
