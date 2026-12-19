using System;
using System.Reflection;
using Aetherfall.Player;
using Aetherfall.Vehicles;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    public static class BuggyRegressionChecks
    {
        [MenuItem("Aetherfall/12. Buggy boundary return regression")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Buggy-Prüfung nur außerhalb des Play-Modus.");

            var root = new GameObject("Temporary buggy regression");
            root.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                var buggyObject = new GameObject("Fixture buggy");
                buggyObject.hideFlags = HideFlags.HideAndDontSave;
                buggyObject.transform.SetParent(root.transform);
                buggyObject.SetActive(false);
                var body = buggyObject.AddComponent<Rigidbody>();
                var buggy = buggyObject.AddComponent<BuggyController>();
                SetField(buggy, "body", body);

                var playerObject = new GameObject("Fixture driver");
                playerObject.hideFlags = HideFlags.HideAndDontSave;
                playerObject.transform.SetParent(root.transform);
                playerObject.SetActive(false);
                var controller = playerObject.AddComponent<CharacterController>();
                var player = playerObject.AddComponent<PlayerController>();
                typeof(PlayerController).GetProperty(nameof(PlayerController.Controller), BindingFlags.Instance | BindingFlags.Public)
                    .GetSetMethod(true).Invoke(player, new object[] { controller });
                Vector3 oldPosition = new Vector3(-800f, 35f, 620f);
                playerObject.transform.position = oldPosition;
                controller.enabled = false;
                player.IsInVehicle = true;
                SetField(buggy, "driver", player);

                Vector3 returnPosition = new Vector3(800f, 75f, -620f);
                typeof(BuggyController).GetMethod("ParkForBoundaryReturn", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(buggy, new object[] { returnPosition });

                Vector3 expectedSeat = buggyObject.transform.TransformPoint(new Vector3(0f, .75f, .25f));
                Require(Vector3.Distance(buggyObject.transform.position, returnPosition) < .01f,
                    "Buggy wird zum sicheren Spawn zurückgesetzt");
                Require(Vector3.Distance(playerObject.transform.position, expectedSeat) < .01f,
                    "Fahrer wird mit dem Buggy versetzt");
                Require(!player.IsInVehicle && controller.enabled,
                    "Fahrer verlässt den Buggy mit aktivem CharacterController");
                Debug.Log("Aetherfall BUGGY BOUNDARY RETURN PASS");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                Physics.SyncTransforms();
            }
        }

        private static void SetField(object target, string name, object value)
        {
            var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            if (field == null) throw new InvalidOperationException("Buggy-Prüfung: Feld fehlt: " + name);
            field.SetValue(target, value);
        }

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("Buggy regression: " + name);
        }
    }
}