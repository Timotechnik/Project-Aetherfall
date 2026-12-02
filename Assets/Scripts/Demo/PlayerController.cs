using Aetherfall.AI;
using Aetherfall.Core;
using Aetherfall.Vehicle;
using Aetherfall.Weapons;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Demo
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public Camera playerCamera;
        public BuggyController buggy;
        public RelayTower relay;
        public QuestAndWorldManager world;
        public WeaponSystem weapons;
        public Transform workbench;

        private CharacterController controller;
        private float pitch;
        private float fallSpeed;

        private void Awake() => controller = GetComponent<CharacterController>();

        private void Update()
        {
            var game = GameManager.Instance;
            var input = DemoInput.Current;
            if (!game || !input || !CanMove(game.CurrentState)) return;

            transform.Rotate(0f, input.Look.x, 0f);
            pitch = Mathf.Clamp(pitch - input.Look.y, -85f, 85f);
            playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);

            fallSpeed = controller.isGrounded && fallSpeed < 0f
                ? -2f : fallSpeed + Physics.gravity.y * Time.deltaTime;
            Vector3 movement = transform.right * input.Move.x + transform.forward * input.Move.y;
            controller.Move((movement * (input.Boost ? 7f : 4.5f) + Vector3.up * fallSpeed) * Time.deltaTime);

            if (transform.position.y < -12f)
            {
                var health = GetComponent<HealthComponent>();
                health.TakeDamage(health.currentHealth);
                return;
            }

            if (input.Glove) PullCrate();
            if (!input.Interact || (buggy && buggy.ExitFrame == Time.frameCount)) return;
            if (buggy && IsNear(buggy.transform, 3f)) buggy.EnterVehicle(gameObject);
            else if (relay && IsNear(relay.transform, 3f)) relay.ActivateRelay();
            else if (workbench && IsNear(workbench, 3f))
            {
                if (world.HasOpenedDemoVault)
                {
                    for (int i = 0; i < weapons.arsenal.Count; i++)
                    {
                        weapons.arsenal[i].isUnlocked = true;
                        weapons.ApplyUpgrade(i, "ExtendedMag");
                        weapons.ApplyUpgrade(i, "SmartSight");
                        weapons.ApplyUpgrade(i, "Thermal");
                    }
                    world.Status = "Werkbank: Arsenal und drei Upgrades freigeschaltet.";
                }
                else world.Status = "Werkbank: Zuerst Relais aktivieren und Tresor öffnen.";
            }
            else world.TryOpenDemoVault(transform.position);
        }

        private void PullCrate()
        {
            Transform view = playerCamera.transform;
            if (Physics.Raycast(view.position, view.forward, out RaycastHit hit, 12f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.rigidbody && hit.rigidbody.gameObject.layer == DemoScene.CrateLayer)
            {
                Vector3 target = view.position + view.forward * 1.7f;
                hit.rigidbody.AddForce((target - hit.point).normalized * 5f, ForceMode.VelocityChange);
            }
        }

        private bool IsNear(Transform target, float range) =>
            (target.position - transform.position).sqrMagnitude <= range * range;

        public static bool CanMove(GameState state) =>
            state == GameState.ExploringHub || state == GameState.InStoryMission || state == GameState.InEngineCutscene;
    }
}
