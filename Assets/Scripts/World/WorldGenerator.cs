using Aetherfall.AI;
using Aetherfall.Core;
using Aetherfall.Graphics;
using Aetherfall.Player;
using Aetherfall.Vehicles;
using UnityEngine;

namespace Aetherfall.World
{
    public class WorldGenerator : MonoBehaviour
    {
        private static readonly Vector3[] MissionPositions =
        {
            new Vector3(0, 1.6f, 25), new Vector3(30, 1.6f, 35),
            new Vector3(145, 1.6f, 0), new Vector3(0, 1.6f, 150),
            new Vector3(130, 1.6f, 130), new Vector3(162, 1.6f, 162)
        };

        internal static Material PrimitiveMaterial { get; set; }

        public static Vector3 BossPosition => new Vector3(178, 5f, 177);

        public static Vector3 GetMissionPosition(int act, bool bossActive) =>
            bossActive ? BossPosition : MissionPositions[Mathf.Clamp(act - 1, 0, MissionPositions.Length - 1)];

        public void GenerateCompleteWorld()
        {
            CreateLighting();
            CreateTerrainZones();
            CreatePlayer();
            CreateBuggy();
            CreatePhysicsProps();
            CreateEnemies();
            CreateLoreAndVaults();
            CreateMissionBeacons();
        }

        private static void CreateLighting()
        {
            Light sun = new GameObject("SunLight").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.65f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
        }

        private static void CreateTerrainZones()
        {
            var zones = new[]
            {
                ("Versunkener Hafen", new Color(0.28f, 0.34f, 0.38f)),
                ("Kristall-Brüche", new Color(0.35f, 0.22f, 0.45f)),
                ("Industrie-Park Nord", new Color(0.32f, 0.30f, 0.26f)),
                ("Basis-Monolith", new Color(0.14f, 0.14f, 0.18f))
            };

            for (int i = 0; i < zones.Length; i++)
            {
                Vector3 center = new Vector3((i % 2) * 140, 0, (i / 2) * 140);
                Primitive(PrimitiveType.Cube, zones[i].Item1, center, new Vector3(140f, 1f, 140f), zones[i].Item2);
                for (int j = 0; j < 5; j++)
                {
                    Vector3 pos = center + new Vector3(-42 + j * 18, 2.5f, -42 + (j % 2) * 9);
                    Primitive(PrimitiveType.Cube, "Sektorstruktur", pos, new Vector3(7, 4, 5), zones[i].Item2 * 1.4f);
                }
            }

            var monolith = Primitive(PrimitiveType.Cube, "Basis-Monolith", new Vector3(190f, 32f, 191f),
                new Vector3(11f, 64f, 11f), new Color(0.08f, 0.08f, 0.12f));
            var material = monolith.GetComponent<Renderer>().material;
            material.mainTexture = ProceduralAssetFactory.CreateTechGridTexture(Color.white, new Color(0.6f, 0.4f, 0.85f));

            for (int i = 0; i < 15; i++)
            {
                var rock = Primitive(PrimitiveType.Cube, "Kristall", new Vector3(95f + i % 5 * 18f, 4f + i % 3 * 3f, -40f + i * 6f),
                    new Vector3(2f, 4f, 2f), new Color(0.6f, 0.2f, 0.9f));
                rock.transform.rotation = Random.rotation;
            }
        }

        private static void CreatePlayer()
        {
            var player = new GameObject("Player_Kaelen");
            Vector3 savedPosition = GameManager.Instance.CurrentSave.playerPosition;
            if (!(savedPosition.x > -69 && savedPosition.x < 209 && savedPosition.z > -69 &&
                savedPosition.z < 209 && savedPosition.y >= 0.5f && savedPosition.y < 90f))
                savedPosition = new Vector3(0, 2.2f, -15f);
            player.transform.position = savedPosition;
            var controller = player.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.4f;
            player.AddComponent<PlayerController>();
            player.AddComponent<KineticGlove>();
            player.AddComponent<WeaponSystem>();
        }

        private static void CreateBuggy()
        {
            var root = new GameObject("AllTerrainBuggy");
            root.transform.position = new Vector3(10, 1.4f, -10);
            var body = Primitive(PrimitiveType.Cube, "Karosserie", root.transform.position,
                new Vector3(2.4f, 0.8f, 4.2f), new Color(0.85f, 0.45f, 0.1f));
            body.transform.SetParent(root.transform, true);
            for (int i = 0; i < 4; i++)
            {
                Vector3 position = root.transform.position + new Vector3(i % 2 == 0 ? -1.2f : 1.2f, -0.15f, i < 2 ? -1.4f : 1.4f);
                var wheel = Primitive(PrimitiveType.Cylinder, "Rad", position, new Vector3(1.05f, 0.18f, 1.05f), Color.black);
                wheel.transform.rotation = Quaternion.Euler(0, 0, 90);
                wheel.transform.SetParent(root.transform, true);
            }
            root.AddComponent<BuggyController>();
        }

        private static void CreatePhysicsProps()
        {
            var generator = new System.Random(9);
            for (int i = 0; i < 25; i++)
            {
                Vector3 position = i == 0 ? new Vector3(2, 1.3f, -9) :
                    new Vector3(generator.Next(-25, 160), 2f, generator.Next(-5, 160));
                var crate = Primitive(PrimitiveType.Cube, "KinetikKiste_" + i, position, Vector3.one * 1.2f,
                    new Color(0.75f, 0.65f, 0.25f));
                crate.AddComponent<Rigidbody>().mass = 25f;
            }
        }

        private static void CreateEnemies()
        {
            Vector3[] points =
            {
                new Vector3(25, 1.5f, 20), new Vector3(110, 1.5f, 10), new Vector3(135, 1.5f, -20),
                new Vector3(10, 1.5f, 115), new Vector3(-15, 1.5f, 145),
                new Vector3(140, 1.5f, 130), new Vector3(160, 1.5f, 155)
            };
            for (int i = 0; i < points.Length; i++) CreateEnemy(points[i], i % 2 != 0);
        }

        public static EnemyAI CreateEnemy(Vector3 position, bool mutant)
        {
            var enemy = Primitive(PrimitiveType.Capsule, mutant ? "Resonanz-Mutant" : "Synthetischer Wächter",
                position, Vector3.one, mutant ? new Color(0.5f, 0.9f, 0.2f) : Color.red);
            var ai = enemy.AddComponent<EnemyAI>();
            ai.archetype = mutant ? EnemyAI.EnemyArchetype.ResonanzMutant : EnemyAI.EnemyArchetype.SynthetischerWaechter;
            return ai;
        }

        private static void CreateLoreAndVaults()
        {
            Vector3[] lore =
            {
                new Vector3(-12, 1.5f, 8), new Vector3(95, 1.5f, 25), new Vector3(155, 1.5f, -15),
                new Vector3(20, 1.5f, 125), new Vector3(-25, 1.5f, 155), new Vector3(130, 1.5f, 160)
            };
            for (int i = 0; i < lore.Length; i++)
                Trigger(PrimitiveType.Cylinder, "LoreTerminal_" + (i + 1), lore[i], new Vector3(1, 1, 1), Color.yellow)
                    .AddComponent<LoreTerminal>().loreIndex = i;

            Vector3[] vaults = { new Vector3(35, 1.6f, -30), new Vector3(165, 1.6f, 35), new Vector3(-35, 1.6f, 165) };
            for (int i = 0; i < vaults.Length; i++)
                Trigger(PrimitiveType.Cube, "UpgradeVault_" + (i + 1), vaults[i], Vector3.one * 2.2f, new Color(0.1f, 0.6f, 1f))
                    .AddComponent<UpgradeVault>().vaultId = i;
        }

        private static void CreateMissionBeacons()
        {
            for (int i = 0; i < MissionPositions.Length; i++)
                Trigger(PrimitiveType.Cylinder, "MissionBeacon_Act_" + (i + 1), MissionPositions[i], new Vector3(2.5f, 1.1f, 2.5f), Color.magenta)
                    .AddComponent<MissionTrigger>().requiredAct = i + 1;
        }

        public static GameObject Primitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Color color)
        {
            var item = GameObject.CreatePrimitive(type);
            item.name = name;
            item.transform.position = position;
            item.transform.localScale = scale;
            var renderer = item.GetComponent<Renderer>();
            if (PrimitiveMaterial) renderer.sharedMaterial = PrimitiveMaterial;
            renderer.material.color = color;
            return item;
        }

        private static GameObject Trigger(PrimitiveType type, string name, Vector3 position, Vector3 scale, Color color)
        {
            var item = Primitive(type, name, position, scale, color);
            item.GetComponent<Collider>().isTrigger = true;
            var body = item.AddComponent<Rigidbody>();
            body.isKinematic = true;
            return item;
        }
    }
}
