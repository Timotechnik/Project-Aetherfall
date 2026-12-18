using System;
using Aetherfall.AI;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    public static class EnemyCollisionRegressionChecks
    {
        [MenuItem("Aetherfall/6. Gegner-Kollisionen prüfen")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Gegnerprüfung nur außerhalb des Play-Modus.");
            Vector3 center = new Vector3(1100f, 65f, 850f);
            Physics.SyncTransforms();
            if (Physics.CheckBox(center, new Vector3(12f, 5f, 12f), Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("Testbereich nicht frei. MainWorld ohne Play-Modus öffnen.");
            var root = new GameObject("Temporary enemy regression");
            root.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                Vector3[] regionCenters =
                {
                    new Vector3(-371.6f, 1.1f, -116.7f),
                    new Vector3(480.4f, 1.1f, -197.5f),
                    new Vector3(-387.6f, 1.1f, 432.9f),
                    new Vector3(348.2f, 1.1f, 507.5f),
                    new Vector3(597.7f, 1.1f, 130.4f)
                };
                string[] expectedRegions = { "Hafen", "Kristallbrueche", "Industrie", "Oberstadt", "Monolith" };
                for (int i = 0; i < regionCenters.Length; i++)
                    Require(EnemyCombatProfiles.For(regionCenters[i]).Region == expectedRegions[i],
                        "Regionsprofil „" + expectedRegions[i] + "“ am Kartenmittelpunkt");

                Box(root.transform, center - Vector3.up * .5f, new Vector3(20f, 1f, 20f));
                var enemy = new GameObject("Fixture enemy");
                enemy.hideFlags = HideFlags.HideAndDontSave;
                enemy.transform.SetParent(root.transform);
                enemy.transform.position = center + Vector3.up * 1.025f;
                CapsuleCollider body = enemy.AddComponent<CapsuleCollider>();
                body.radius = .5f; body.height = 2f;
                var probe = new EnemyCollisionProbe(enemy.transform);
                Vector3 from = enemy.transform.position + Vector3.up * .45f;
                Vector3 to = from + Vector3.right * 5f;
                Physics.SyncTransforms();
                Require(probe.ClearSight(from, to, null), "Eigener Collider blockiert Sicht nicht");
                Require(probe.TryStep(enemy.transform.position + Vector3.right * 1.5f,
                    .5f, 2f, out _), "Freier Laufweg");

                var target = new GameObject("Fixture target player");
                target.hideFlags = HideFlags.HideAndDontSave;
                target.transform.SetParent(root.transform);
                target.transform.position = to;
                CapsuleCollider targetBody = target.AddComponent<CapsuleCollider>();
                targetBody.radius = .5f; targetBody.height = 2f;
                Physics.SyncTransforms();
                Require(probe.ClearSight(from, to, target.transform), "Zielspieler blockiert die eigene Sichtlinie nicht");
                UnityEngine.Object.DestroyImmediate(target);

                // Wall directly in front of the ray origin, before the old .55m
                // offset. It also intersects the full capsule movement.
                var wall = Box(root.transform, center + new Vector3(.515f, 1f, 0f),
                    new Vector3(.025f, 2f, 3f));
                Physics.SyncTransforms();
                Require(!probe.ClearSight(from, to, null), "Dünne nahe Wand blockiert Treffer");
                Require(!probe.TryStep(enemy.transform.position + Vector3.right * 1.5f,
                    .5f, 2f, out _), "Dünne Wand blockiert Bewegung trotz freiem Zielpunkt");

                wall.GetComponent<Collider>().isTrigger = true;
                Physics.SyncTransforms();
                Require(probe.ClearSight(from, to, null), "Trigger blockiert Sicht nicht");
                Require(probe.TryStep(enemy.transform.position + Vector3.right * 1.5f,
                    .5f, 2f, out _), "Trigger blockiert Laufweg nicht");
                UnityEngine.Object.DestroyImmediate(wall);

                var inside = Box(root.transform, from, new Vector3(.1f, .2f, .2f));
                Physics.SyncTransforms();
                Require(!probe.ClearSight(from, to, null), "Kamera innerhalb einer Wand blockiert Sicht");
                UnityEngine.Object.DestroyImmediate(inside);

                var ceiling = Box(root.transform, center + new Vector3(1.5f, 1.8f, 0f),
                    new Vector3(1f, .25f, 2f));
                Physics.SyncTransforms();
                Require(!probe.TryStep(enemy.transform.position + Vector3.right * 1.5f,
                    .5f, 2f, out _), "Kopfbereich kollidiert mit niedrigem Hindernis");
                UnityEngine.Object.DestroyImmediate(ceiling);

                Require(!probe.TryStep(enemy.transform.position + Vector3.right * 12f,
                    .5f, 2f, out _), "Kein tragfähiger Boden vor Gegner");
                Debug.Log("Aetherfall ENEMY COLLISION REGRESSION PASS");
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
            if (!condition) throw new InvalidOperationException("Enemy collision regression: " + name);
            Debug.Log("PASS: " + name);
        }
    }
}
