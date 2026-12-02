using Aetherfall.AI;
using Aetherfall.Core;
using Aetherfall.Vehicle;
using Aetherfall.Weapons;
using Aetherfall.World;
using UnityEngine;
using UnityEngine.AI;

namespace Aetherfall.Demo
{
    public class DemoScene : MonoBehaviour
    {
        internal const int CrateLayer = 8;

        [SerializeField] private Material primitiveMaterial;

        private void Awake() => Populate(primitiveMaterial);

        public static void Populate(Material material = null)
        {
            new GameObject("GameManager").AddComponent<GameManager>();
            new GameObject("Eingabe").AddComponent<DemoInput>();
            Light sun = new GameObject("Sonne").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(53, -32, 0);
            sun.shadows = LightShadows.Soft;

            GameObject floor = Cube("Sektor 09", new Vector3(0, -0.5f, 16), new Vector3(64, 1, 68));
            GameObject wallA = Cube("Deckung A", new Vector3(-3, 1, 14), new Vector3(6, 2, 1));
            GameObject wallB = Cube("Deckung B", new Vector3(6, 1, 22), new Vector3(5, 2, 1));
            for (int i = 0; i < 6; i++)
            {
                GameObject crate = Cube("Physikkiste " + (i + 1), new Vector3(i * 2 - 5, 0.6f, 8), Vector3.one);
                crate.layer = CrateLayer;
                crate.AddComponent<Rigidbody>();
            }

            var relay = Cube("Relais", new Vector3(9, 1.5f, 6), new Vector3(1, 3, 1)).AddComponent<RelayTower>();
            relay.statusBeacon = Point("Relaisleuchte", relay.transform, new Vector3(0, 1.1f, 0)).gameObject.AddComponent<Light>();
            relay.statusBeacon.type = LightType.Point;
            relay.statusBeacon.color = new Color(1f, 0.28f, 0.1f);
            relay.statusBeacon.range = 5;

            Transform bench = Cube("Werkbank", new Vector3(-8, 0.6f, 4), new Vector3(2, 1.2f, 1)).transform;
            Transform vault = Cube("Tresor", new Vector3(12, 0.8f, 16), new Vector3(2, 1.6f, 2)).transform;
            var world = new GameObject("Welt und Quest").AddComponent<QuestAndWorldManager>();
            world.demoVault = vault;
            world.demoRelay = relay;

            var buggy = CreateBuggy(new Vector3(4, 0.85f, 1));
            var gate = Cube("Tor für Magnetwinde", new Vector3(5, 1, 13), new Vector3(2.6f, 2, 0.4f)).AddComponent<Rigidbody>();
            gate.mass = 65f;

            GameObject player = new GameObject("Kaelen") { tag = "Player" };
            player.layer = 2; // Ignore Raycast
            player.transform.position = new Vector3(0, 0.05f, 0);
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.center = new Vector3(0, 0.9f, 0);
            controller.radius = 0.35f;
            var health = player.AddComponent<HealthComponent>();
            health.isPlayer = true;
            var camera = Point("Spielerkamera", player.transform, new Vector3(0, 1.62f, 0)).gameObject.AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();

            var weapons = player.AddComponent<WeaponSystem>();
            weapons.fpsCamera = camera;
            weapons.hitMask = Physics.DefaultRaycastLayers;
            var movement = player.AddComponent<PlayerController>();
            movement.playerCamera = camera;
            movement.buggy = buggy;
            movement.relay = relay;
            movement.world = world;
            movement.weapons = weapons;
            movement.workbench = bench;

            var area = new GameObject("Cutscene-Auslöser");
            area.transform.position = new Vector3(0, 1, 6);
            var trigger = area.AddComponent<BoxCollider>();
            trigger.size = new Vector3(4, 2, 2);
            trigger.isTrigger = true;
            var triggerBody = area.AddComponent<Rigidbody>();
            triggerBody.isKinematic = true;
            triggerBody.useGravity = false;
            area.AddComponent<InEngineCutsceneTrigger>().durationSeconds = 3f;

            var guard = CreateEnemy("Synthetischer Wächter", new Vector3(-10, 0, 25), EnemyArchetype.SyntheticGuard);
            var mutant = CreateEnemy("Resonanz-Mutant", new Vector3(11, 0, 28), EnemyArchetype.ResonanceMutant);
            var navigation = new GameObject("Navigation").AddComponent<DemoNavigation>();
            navigation.floor = floor.GetComponent<BoxCollider>();
            navigation.cover = new[] { wallA.GetComponent<BoxCollider>(), wallB.GetComponent<BoxCollider>() };
            navigation.agents = new[] { guard, mutant };

            var hud = new GameObject("Spielanzeige").AddComponent<DemoHud>();
            hud.health = health;
            hud.weapons = weapons;
            hud.world = world;

            if (material)
            {
                foreach (MeshRenderer renderer in Object.FindObjectsOfType<MeshRenderer>())
                    renderer.sharedMaterial = material;
            }
        }

        private static BuggyController CreateBuggy(Vector3 position)
        {
            var body = Cube("All-Terrain-Buggy", position, new Vector3(1.7f, 0.55f, 2.8f));
            var root = new GameObject("Buggy");
            root.transform.position = position;
            body.transform.SetParent(root.transform, true);
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 650f;
            var buggy = root.AddComponent<BuggyController>();
            buggy.frontLeftWheel = Wheel(root.transform, -1.02f, 1.03f, "Vorne links");
            buggy.frontRightWheel = Wheel(root.transform, 1.02f, 1.03f, "Vorne rechts");
            buggy.rearLeftWheel = Wheel(root.transform, -1.02f, -1.03f, "Hinten links");
            buggy.rearRightWheel = Wheel(root.transform, 1.02f, -1.03f, "Hinten rechts");
            buggy.driverSeat = Point("Fahrersitz", root.transform, new Vector3(0, 0.55f, 0.2f));
            buggy.exitPoint = Point("Ausstieg", root.transform, new Vector3(-1.8f, -0.4f, 0));
            Transform camera = Point("Buggykamera", buggy.driverSeat, new Vector3(0, 1.55f, -4.6f));
            camera.localRotation = Quaternion.Euler(13, 0, 0);
            buggy.vehicleCamera = camera.gameObject.AddComponent<Camera>();
            camera.gameObject.AddComponent<AudioListener>();
            camera.gameObject.SetActive(false);
            return buggy;
        }

        private static WheelCollider Wheel(Transform root, float x, float z, string name)
        {
            Vector3 position = new Vector3(x, -0.25f, z);
            var wheel = Point(name, root, position).gameObject.AddComponent<WheelCollider>();
            wheel.radius = 0.42f;
            var visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            visual.name = "Rad " + name;
            visual.transform.SetParent(root, false);
            visual.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, 0, 90));
            visual.transform.localScale = new Vector3(0.84f, 0.15f, 0.84f);
            visual.GetComponent<Collider>().enabled = false;
            return wheel;
        }

        private static NavMeshAgent CreateEnemy(string name, Vector3 position, EnemyArchetype archetype)
        {
            var root = new GameObject(name);
            root.transform.position = position;
            var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.up;
            var agent = root.AddComponent<NavMeshAgent>();
            agent.enabled = false;
            var enemy = root.AddComponent<EnemyAI>();
            enemy.archetype = archetype;
            enemy.patrolWaypoints = new Transform[2];
            var patrol = new GameObject(name + " – Patrouille").transform;
            patrol.position = position;
            enemy.patrolWaypoints[0] = Point("Start", patrol, Vector3.zero);
            enemy.patrolWaypoints[1] = Point("Wende", patrol, new Vector3(3, 0, 3));
            return agent;
        }

        private static Transform Point(string name, Transform parent, Vector3 position)
        {
            Transform point = new GameObject(name).transform;
            point.SetParent(parent, false);
            point.localPosition = position;
            return point;
        }

        private static GameObject Cube(string name, Vector3 position, Vector3 size)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.position = position;
            cube.transform.localScale = size;
            return cube;
        }
    }
}
