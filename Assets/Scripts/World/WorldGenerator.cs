using Aetherfall.AI;
using Aetherfall.Campaign;
using Aetherfall.Core;
using Aetherfall.Graphics;
using Aetherfall.Player;
using Aetherfall.Vehicles;
using UnityEngine;

namespace Aetherfall.World
{
    public class WorldGenerator : MonoBehaviour
    {
        internal static Material PrimitiveMaterial { get; set; }
        public static Vector3 BossPosition => new Vector3(178, 5f, 177);

        public void GenerateCompleteWorld()
        {
            CreateLighting();
            CreateTerrainZones();
            CreatePlayer();
            CreateBuggy();
            CreatePhysicsProps();
            CreateEnemies();
            CreateLoreAndVaults();
        }

        private static void CreateLighting()
        {
            Light sun = new GameObject("SunLight").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.shadows = WorldRenderRange.LegacyMode ? LightShadows.None : LightShadows.Soft;
            sun.shadowStrength = .72f;
            sun.shadowBias = .045f;
            sun.shadowNormalBias = .35f;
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
                for (int j = 0; j < 5; j++)
                {
                    Vector3 pos = center + new Vector3(-42 + j * 18, 2.5f, -42 + (j % 2) * 9);
                    var structure = Primitive(PrimitiveType.Cube, "Sektorstruktur", pos, new Vector3(7, 4, 5), zones[i].Item2 * 1.4f);
                    WorldVisuals.ApplySurface(structure.GetComponent<Renderer>(),WorldVisuals.Surface.Concrete);
                    // Facade details stay within the existing building footprint.
                    Color trim = zones[i].Item2 * .65f;
                    Color panel = Color.Lerp(zones[i].Item2, Color.white, .28f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int bay = -1; bay <= 1; bay++)
                        {
                            StructureDetail(structure.transform, "Fassadenfeld", pos + new Vector3(bay * 2f, .65f, side * 2.51f),
                                new Vector3(1.45f, 1.05f, .08f), trim);
                            StructureDetail(structure.transform, "Fensterband", pos + new Vector3(bay * 2f, .65f, side * 2.56f),
                                new Vector3(1.18f, .74f, .04f), panel);
                        }
                        StructureDetail(structure.transform, "Dachabschluss", pos + new Vector3(0, 1.92f, side * 2.48f),
                            new Vector3(7f, .16f, .16f), trim);
                    }
                    WorldRenderRange.Instance?.Register(structure.transform,WorldRenderRange.SettlementRadius);
                }
            }

            var monolith = Primitive(PrimitiveType.Cube, "Basis-Monolith", new Vector3(190f, 32f, 191f),
                new Vector3(11f, 64f, 11f), new Color(0.08f, 0.08f, 0.12f));
            // Landmark silhouette: decorative ribs and segmented bands, no new collision.
            Vector3 landmark = monolith.transform.position;
            Color rib = new Color(.19f,.21f,.27f);
            Color signal = new Color(.48f,.32f,.68f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int corner = -1; corner <= 1; corner += 2)
                    StructureDetail(monolith.transform, "Monolith Tragprofil",
                        landmark + new Vector3(side*5.45f,0,corner*5.45f),
                        new Vector3(.38f,63f,.38f), rib);
                for (int level = 0; level < 7; level++)
                {
                    float y = -24f + level*8f;
                    StructureDetail(monolith.transform, "Monolith Signalband",
                        landmark + new Vector3(0,y,side*5.53f),
                        new Vector3(8.5f,.28f,.12f), signal);
                    StructureDetail(monolith.transform, "Monolith Signalband",
                        landmark + new Vector3(side*5.53f,y,0),
                        new Vector3(.12f,.28f,8.5f), signal);
                }
            }
            var material = monolith.GetComponent<Renderer>().material;
            material.mainTexture = ProceduralAssetFactory.CreateTechGridTexture(Color.white, new Color(0.6f, 0.4f, 0.85f));
            WorldRenderRange.Instance?.Register(monolith.transform,WorldRenderRange.SettlementRadius);

            for (int i = 0; i < 15; i++)
            {
                var rock = Primitive(PrimitiveType.Cube, "Kristall", new Vector3(95f + i % 5 * 18f, 4f + i % 3 * 3f, -40f + i * 6f),
                    new Vector3(2f, 4f, 2f), new Color(0.6f, 0.2f, 0.9f));
                rock.transform.rotation = Quaternion.Euler(i*13f,i*37f,i*19f);
                // Replace only the visual mesh; retain the existing box collider.
                rock.GetComponent<MeshFilter>().sharedMesh = CrystalMesh();
                WorldVisuals.ApplySurface(rock.GetComponent<Renderer>(),WorldVisuals.Surface.Crystal);
                WorldRenderRange.Instance?.Register(rock.transform,WorldRenderRange.SettlementRadius);
            }
        }

        private static Mesh crystalMesh;
        internal static Mesh CrystalMesh()
        {
            if (crystalMesh) return crystalMesh;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            // Flat-shaded six-sided crystal with pointed upper and lower caps.
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f, b = (i+1) * Mathf.PI / 3f;
                Vector3 p = new Vector3(Mathf.Cos(a)*.5f,-.35f,Mathf.Sin(a)*.5f);
                Vector3 q = new Vector3(Mathf.Cos(b)*.5f,-.35f,Mathf.Sin(b)*.5f);
                Vector3 u = p + Vector3.up*.65f, v = q + Vector3.up*.65f;
                void Face(Vector3 x, Vector3 y, Vector3 z)
                {
                    int n = vertices.Count;
                    vertices.Add(x); vertices.Add(y); vertices.Add(z);
                    triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
                }
                Face(p,u,q); Face(q,u,v);
                Face(u,Vector3.up*.5f,v);
                Face(q,Vector3.down*.5f,p);
            }
            crystalMesh = new Mesh { name = "Shared faceted crystal" };
            crystalMesh.SetVertices(vertices);
            crystalMesh.SetTriangles(triangles,0);
            var uv = new System.Collections.Generic.List<Vector2>(vertices.Count);
            foreach(Vector3 vertex in vertices) uv.Add(new Vector2(vertex.x+.5f,vertex.y+.5f));
            crystalMesh.SetUVs(0,uv);
            crystalMesh.RecalculateNormals();
            crystalMesh.RecalculateBounds();
            return crystalMesh;
        }

        private static void StructureDetail(Transform parent, string name, Vector3 position, Vector3 scale, Color color)
        {
            var detail = Primitive(PrimitiveType.Cube, name, position, scale, color);
            if(!name.Contains("Fenster")&&!name.Contains("Anzeige")&&!name.Contains("Status")&&!name.Contains("Signal"))
                WorldVisuals.ApplySurface(detail.GetComponent<Renderer>(),WorldVisuals.Surface.Metal);
            detail.transform.SetParent(parent, true);
            detail.GetComponent<Collider>().enabled = false;
        }

        private static void CreatePlayer()
        {
            var player = new GameObject("Player_Kaelen");
            Vector3 savedPosition = GameManager.Instance.CurrentSave.playerPosition;
            bool startSpawn=!CampaignTerrain.IsInside(savedPosition);
            if (startSpawn)
                savedPosition = CheckpointPlacement.StartPosition;
            bool atWreckStart=startSpawn||(savedPosition-CheckpointPlacement.StartPosition).sqrMagnitude<4f;
            player.transform.SetPositionAndRotation(savedPosition,
                atWreckStart?Quaternion.LookRotation(Vector3.back,Vector3.up):Quaternion.identity);
            var controller = player.AddComponent<CharacterController>();
            controller.height = CheckpointPlacement.StandingHeight;
            controller.radius = CheckpointPlacement.Radius;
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
            body.GetComponent<MeshFilter>().sharedMesh = ProceduralAssetFactory.BuggyChassisMesh;
            for (int i = 0; i < 4; i++)
            {
                Vector3 position = root.transform.position + new Vector3(i % 2 == 0 ? -1.2f : 1.2f, -0.15f, i < 2 ? -1.4f : 1.4f);
                var wheel = Primitive(PrimitiveType.Cylinder, "Rad", position, new Vector3(1.05f, 0.18f, 1.05f), Color.black);
                wheel.GetComponent<MeshFilter>().sharedMesh = ProceduralAssetFactory.BuggyTireMesh;
                wheel.transform.rotation = Quaternion.Euler(0, 0, 90);
                wheel.transform.SetParent(root.transform, true);
                WorldVisuals.ApplySurface(wheel.GetComponent<Renderer>(),WorldVisuals.Surface.Rubber);
                float side=i%2==0?-1f:1f;
                var hub=Primitive(PrimitiveType.Cylinder,"Radnabe",position+Vector3.right*side*.20f,new Vector3(.56f,.06f,.56f),new Color(.38f,.42f,.45f));
                hub.transform.rotation=wheel.transform.rotation;
                hub.transform.SetParent(root.transform,true);
                hub.GetComponent<Collider>().enabled=false;
                WorldVisuals.ApplySurface(hub.GetComponent<Renderer>(),WorldVisuals.Surface.Metal);
                for(int bolt=0;bolt<6;bolt++)
                {
                    float angle=bolt*Mathf.PI/3f;
                    BuggyDetail(root.transform,"Radbolzen",position-root.transform.position+new Vector3(side*.27f,Mathf.Sin(angle)*.18f,Mathf.Cos(angle)*.18f),Vector3.one*.065f,new Color(.72f,.73f,.74f));
                }
            }
            // Visual fittings follow the existing chassis without altering its physics.
            BuggyDetail(root.transform, "Motorabdeckung", new Vector3(0, .51f, -1.32f), new Vector3(1.7f, .22f, 1.15f), new Color(.22f,.25f,.27f));
            BuggyDetail(root.transform, "Armaturenbrett", new Vector3(0, .65f, .65f), new Vector3(1.65f,.24f,.28f), new Color(.16f,.19f,.21f));
            for (int side = -1; side <= 1; side += 2)
            {
                BuggyDetail(root.transform, "Sitz", new Vector3(side*.48f,.49f,-.2f), new Vector3(.65f,.18f,.7f), new Color(.21f,.22f,.19f));
                BuggyDetail(root.transform, "Rückenlehne", new Vector3(side*.48f,.83f,-.53f), new Vector3(.65f,.7f,.17f), new Color(.21f,.22f,.19f));
                BuggyDetail(root.transform, "Überrollstütze", new Vector3(side*.96f,1.02f,-.65f), new Vector3(.12f,1.25f,.12f), new Color(.25f,.28f,.3f));
                BuggyDetail(root.transform, "Scheinwerfer", new Vector3(side*.78f,.15f,2.13f), new Vector3(.44f,.24f,.12f), new Color(.95f,.89f,.65f));
                BuggyDetail(root.transform, "Rücklicht", new Vector3(side*.78f,.15f,-2.13f), new Vector3(.32f,.18f,.12f), new Color(.75f,.08f,.06f));
            }
            BuggyDetail(root.transform, "Überrollquerträger", new Vector3(0,1.62f,-.65f), new Vector3(2.04f,.12f,.12f), new Color(.25f,.28f,.3f));
            for(int side=-1;side<=1;side+=2)
            {
                BuggyDetail(root.transform,"Seitenschweller",new Vector3(side*1.17f,-.15f,0),new Vector3(.16f,.24f,2.4f),new Color(.16f,.19f,.21f));
                BuggyDetail(root.transform,"Kotflügel vorne",new Vector3(side*1.2f,.47f,1.4f),new Vector3(.65f,.14f,1.3f),new Color(.68f,.34f,.09f));
                BuggyDetail(root.transform,"Kotflügel hinten",new Vector3(side*1.2f,.47f,-1.4f),new Vector3(.65f,.14f,1.3f),new Color(.68f,.34f,.09f));
                BuggyDetail(root.transform,"Auspuff",new Vector3(side*.65f,.1f,-2.18f),new Vector3(.16f,.16f,.35f),new Color(.22f,.24f,.26f));
            }
            BuggyDetail(root.transform,"Frontstoßfänger",new Vector3(0,-.12f,2.22f),new Vector3(2.35f,.22f,.22f),new Color(.18f,.21f,.23f));
            BuggyDetail(root.transform,"Heckstoßfänger",new Vector3(0,-.12f,-2.22f),new Vector3(2.35f,.22f,.22f),new Color(.18f,.21f,.23f));
            for(int slat=0;slat<7;slat++)
                BuggyDetail(root.transform,"Kühlergrill",new Vector3((slat-3)*.17f,.16f,2.12f),new Vector3(.075f,.28f,.09f),new Color(.14f,.16f,.18f));
            for(int side=-1;side<=1;side+=2)
            {
                BuggyDetail(root.transform,"Seitliche Schutzplatte",new Vector3(side*1.21f,.18f,0),new Vector3(.08f,.42f,1.35f),new Color(.38f,.40f,.42f));
                BuggyDetail(root.transform,"Sicherheitsgurt",new Vector3(side*.48f,.86f,-.43f),new Vector3(.09f,.56f,.035f),new Color(.12f,.13f,.14f));
                BuggyDetail(root.transform,"Leuchtengehäuse",new Vector3(side*.78f,.15f,2.08f),new Vector3(.51f,.31f,.10f),new Color(.12f,.14f,.16f));
                for(int vent=0;vent<5;vent++)
                    BuggyDetail(root.transform,"Motorlüftung",new Vector3(side*.48f,.635f,-1.7f+vent*.16f),new Vector3(.55f,.025f,.055f),new Color(.09f,.10f,.11f));
            }
            for(int side=-1;side<=1;side+=2)
            {
                BuggyDetail(root.transform,"Türrahmen",new Vector3(side*1.16f,.48f,0),new Vector3(.10f,.12f,1.55f),new Color(.23f,.25f,.28f));
                BuggyDetail(root.transform,"Seitengriff",new Vector3(side*1.23f,.35f,.35f),new Vector3(.09f,.07f,.26f),new Color(.12f,.14f,.16f));
                BuggyDetail(root.transform,"Kopfstütze",new Vector3(side*.48f,1.24f,-.53f),new Vector3(.32f,.22f,.17f),new Color(.21f,.22f,.19f));
                BuggyDetail(root.transform,"Unterfahrschutz",new Vector3(side*.65f,-.43f,0),new Vector3(.55f,.08f,2.4f),new Color(.26f,.28f,.30f));
                for(int axle=-1;axle<=1;axle+=2)
                    BuggyDetail(root.transform,"Kotflügelkante",new Vector3(side*1.48f,.44f,axle*1.4f),new Vector3(.09f,.16f,1.25f),new Color(.13f,.15f,.17f));
            }
            BuggyDetail(root.transform,"Windendrum",new Vector3(0,.05f,2.22f),new Vector3(.48f,.26f,.22f),new Color(.24f,.27f,.30f));
            BuggyDetail(root.transform,"Instrumentenanzeige",new Vector3(-.43f,.79f,.58f),new Vector3(.42f,.035f,.19f),new Color(.12f,.58f,.66f));
            BuggyDetail(root.transform,"Lenksäule",new Vector3(-.48f,.69f,.40f),new Vector3(.09f,.09f,.32f),new Color(.22f,.24f,.26f));
            var steering=Primitive(PrimitiveType.Cylinder,"Lenkrad",root.transform.TransformPoint(new Vector3(-.48f,.78f,.24f)),new Vector3(.38f,.045f,.38f),new Color(.12f,.13f,.14f));
            steering.transform.SetParent(root.transform,true);
            steering.transform.localRotation=Quaternion.Euler(65,0,0);
            steering.GetComponent<Collider>().enabled=false;
            WorldVisuals.ApplySurface(steering.GetComponent<Renderer>(),WorldVisuals.Surface.Rubber);
            WorldVisuals.ApplySurface(body.GetComponent<Renderer>(),WorldVisuals.Surface.Metal);
            root.AddComponent<BuggyController>();
        }

        private static void BuggyDetail(Transform root, string name, Vector3 offset, Vector3 scale, Color color)
        {
            var part = Primitive(PrimitiveType.Cube, name, root.TransformPoint(offset), scale, color);
            part.transform.SetParent(root, true);
            part.GetComponent<Collider>().enabled = false;
            WorldVisuals.Surface surface = name == "Sitz" || name == "Rückenlehne" || name == "Sicherheitsgurt" || name == "Kopfstütze"
                ? WorldVisuals.Surface.Fabric
                : name == "Scheinwerfer" || name == "Rücklicht" || name == "Instrumentenanzeige"
                    ? WorldVisuals.Surface.Crystal : WorldVisuals.Surface.Metal;
            WorldVisuals.ApplySurface(part.GetComponent<Renderer>(), surface);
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
                WorldVisuals.ApplySurface(crate.GetComponent<Renderer>(),WorldVisuals.Surface.Wood);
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
            // Keep the original capsule as the sole hit collider.
            enemy.AddComponent<TransientCheckpointSurface>();
            enemy.GetComponent<Renderer>().enabled = false;
            Color armor = mutant ? new Color(.32f,.42f,.24f) : new Color(.27f,.31f,.35f);
            Color accent = mutant ? new Color(.65f,.85f,.28f) : new Color(.85f,.19f,.12f);
            EnemyDetail(enemy.transform, PrimitiveType.Capsule, "Torso", new Vector3(0,.15f,0), new Vector3(.65f,.48f,.42f), armor);
            EnemyDetail(enemy.transform, PrimitiveType.Sphere, "Kopf", new Vector3(0,.69f,0), new Vector3(.39f,.39f,.38f), armor);
            EnemyDetail(enemy.transform, PrimitiveType.Cube, "Sensor", new Vector3(0,.7f,.17f), new Vector3(.27f,.09f,.07f), accent);
            EnemyDetail(enemy.transform, PrimitiveType.Cube, "Brustplatte", new Vector3(0,.24f,.2f), new Vector3(.42f,.3f,.09f), accent);
            for (int side = -1; side <= 1; side += 2)
            {
                EnemyDetail(enemy.transform, PrimitiveType.Capsule, "Arm", new Vector3(side*.36f,.04f,0), new Vector3(.2f,.34f,.22f), armor);
                EnemyDetail(enemy.transform, PrimitiveType.Sphere, "Schulter", new Vector3(side*.33f,.34f,0), new Vector3(.28f,.24f,.29f), accent);
                EnemyDetail(enemy.transform, PrimitiveType.Capsule, "Bein", new Vector3(side*.17f,-.53f,0), new Vector3(.24f,.39f,.26f), armor);
                EnemyDetail(enemy.transform, PrimitiveType.Cube, "Fuß", new Vector3(side*.17f,-.91f,.08f), new Vector3(.25f,.15f,.34f), armor);
            }
            EnemyDetail(enemy.transform,PrimitiveType.Capsule,"Hals",new Vector3(0,.48f,0),new Vector3(.21f,.14f,.22f),armor);
            EnemyDetail(enemy.transform,PrimitiveType.Cube,"Rückenmodul",new Vector3(0,.16f,-.23f),new Vector3(.39f,.48f,.19f),armor*.8f);
            EnemyDetail(enemy.transform,PrimitiveType.Cube,"Gürtel",new Vector3(0,-.19f,0),new Vector3(.52f,.11f,.39f),armor*.65f);
            for(int side=-1;side<=1;side+=2)
            {
                EnemyDetail(enemy.transform,PrimitiveType.Sphere,"Kniegelenk",new Vector3(side*.17f,-.57f,.10f),new Vector3(.23f,.22f,.19f),armor*.7f);
                EnemyDetail(enemy.transform,PrimitiveType.Cube,"Schienbeinpanzer",new Vector3(side*.17f,-.73f,.12f),new Vector3(.19f,.28f,.10f),armor);
                EnemyDetail(enemy.transform,PrimitiveType.Sphere,"Hand",new Vector3(side*.36f,-.32f,.03f),new Vector3(.17f,.19f,.18f),armor*.65f);
                EnemyDetail(enemy.transform,PrimitiveType.Cube,"Seitensensor",new Vector3(side*.19f,.69f,0),new Vector3(.065f,.12f,.15f),accent);
                EnemyDetail(enemy.transform,PrimitiveType.Cube,"Gürteltasche",new Vector3(side*.23f,-.22f,.16f),new Vector3(.15f,.18f,.12f),armor*.7f);
                if(mutant)
                {
                    var crystal=Primitive(PrimitiveType.Cube,"Resonanzwuchs",enemy.transform.TransformPoint(new Vector3(side*.24f,.39f,-.18f)),new Vector3(.14f,.32f,.14f),accent);
                    crystal.GetComponent<MeshFilter>().sharedMesh=CrystalMesh();
                    crystal.transform.rotation=Quaternion.Euler(-25,0,side*-28);
                    crystal.transform.SetParent(enemy.transform,true);
                    crystal.GetComponent<Collider>().enabled=false;
                }
            }
            // Distinct silhouettes without changing the gameplay capsule.
            foreach(Transform part in enemy.transform)
            {
                if(mutant)
                {
                    if(part.name=="Torso"){part.localScale=Vector3.Scale(part.localScale,new Vector3(1.16f,1f,1.15f));part.localRotation=Quaternion.Euler(12,0,0);}
                    if(part.name=="Arm"||part.name=="Hand"){part.localScale*=1.18f;part.localPosition+=Vector3.down*.045f;}
                    if(part.name=="Kopf"){part.localPosition+=new Vector3(0,-.045f,.055f);}
                }
                else if(part.name=="Schulter")part.localScale=Vector3.Scale(part.localScale,new Vector3(1.2f,.85f,1.15f));
            }
            if(mutant)
            {
                for(int i=0;i<3;i++)
                {
                    var spine=Primitive(PrimitiveType.Cube,"Rückenkristall",enemy.transform.TransformPoint(new Vector3(0,.12f+i*.19f,-.34f)),new Vector3(.13f,.24f,.16f),accent);
                    spine.GetComponent<MeshFilter>().sharedMesh=CrystalMesh();
                    spine.transform.SetParent(enemy.transform,true);spine.transform.localRotation=Quaternion.Euler(-35,0,0);
                    spine.GetComponent<Collider>().enabled=false;
                }
            }
            else
            {
                EnemyDetail(enemy.transform,PrimitiveType.Cube,"Helmvisier",new Vector3(0,.76f,.19f),new Vector3(.32f,.055f,.09f),armor*.55f);
                EnemyDetail(enemy.transform,PrimitiveType.Cube,"Unterarmwaffe",new Vector3(.36f,-.13f,.15f),new Vector3(.16f,.24f,.26f),armor*.6f);
                EnemyDetail(enemy.transform,PrimitiveType.Cube,"Energiezelle",new Vector3(0,.18f,-.36f),new Vector3(.18f,.28f,.08f),accent);
            }
            for(int side=-1;side<=1;side+=2)
            {
                if(mutant)
                {
                    EnemyDetail(enemy.transform,PrimitiveType.Sphere,"Resonanzknoten",new Vector3(side*.22f,.19f,.22f),new Vector3(.13f,.19f,.12f),accent*.8f);
                    EnemyDetail(enemy.transform,PrimitiveType.Capsule,"Unterarmwuchs",new Vector3(side*.40f,-.15f,.08f),new Vector3(.12f,.16f,.12f),accent*.75f);
                }
                else
                {
                    EnemyDetail(enemy.transform,PrimitiveType.Cube,"Unterarmplatte",new Vector3(side*.36f,-.14f,.12f),new Vector3(.17f,.20f,.075f),armor*.75f);
                    EnemyDetail(enemy.transform,PrimitiveType.Cube,"Schulterprofil",new Vector3(side*.34f,.39f,.08f),new Vector3(.25f,.07f,.20f),armor*.6f);
                    EnemyDetail(enemy.transform,PrimitiveType.Cube,"Fußpanzer",new Vector3(side*.17f,-.87f,.17f),new Vector3(.23f,.10f,.17f),armor*.65f);
                }
            }
            var ai = enemy.AddComponent<EnemyAI>();
            ai.archetype = mutant ? EnemyAI.EnemyArchetype.ResonanzMutant : EnemyAI.EnemyArchetype.SynthetischerWaechter;
            return ai;
        }

        private static void EnemyDetail(Transform root, PrimitiveType type, string name, Vector3 offset, Vector3 scale, Color color)
        {
            var part = Primitive(type, name, root.TransformPoint(offset), scale, color);
            part.transform.SetParent(root, true);
            part.GetComponent<Collider>().enabled = false;
            var mesh = part.GetComponent<MeshFilter>();
            if (name == "Torso") mesh.sharedMesh = ProceduralAssetFactory.EnemyTorsoMesh;
            else if (name == "Kopf") mesh.sharedMesh = ProceduralAssetFactory.EnemyHelmetMesh;
            else if (name == "Brustplatte") mesh.sharedMesh = ProceduralAssetFactory.EnemyChestMesh;
            else if (type == PrimitiveType.Capsule) mesh.sharedMesh = ProceduralAssetFactory.EnemyLimbMesh;
            WorldVisuals.ApplySurface(part.GetComponent<Renderer>(),
                name.Contains("Resonanz") || name.Contains("wuchs") ? WorldVisuals.Surface.Rock : WorldVisuals.Surface.Metal);
        }

        private static void CreateLoreAndVaults()
        {
            Vector3[] lore =
            {
                new Vector3(-12, 1.5f, 8), new Vector3(95, 1.5f, 25), new Vector3(155, 1.5f, -15),
                new Vector3(20, 1.5f, 125), new Vector3(-25, 1.5f, 155), new Vector3(130, 1.5f, 160)
            };
            for (int i = 0; i < lore.Length; i++)
            {
                var terminal = Trigger(PrimitiveType.Cylinder, "LoreTerminal_" + (i + 1), lore[i], Vector3.one, Color.yellow);
                terminal.AddComponent<LoreTerminal>().loreIndex = i;
                terminal.GetComponent<Renderer>().enabled = false;
                Vector3 p = lore[i];
                Color shell = new Color(.23f,.29f,.32f);
                StructureDetail(terminal.transform, "Sockel", p + Vector3.down*.68f, new Vector3(.82f,.24f,.72f), shell);
                StructureDetail(terminal.transform, "Terminalgehäuse", p, new Vector3(.68f,1.15f,.48f), shell);
                StructureDetail(terminal.transform, "Displayrahmen", p + new Vector3(0,.37f,.26f), new Vector3(.58f,.38f,.12f), new Color(.12f,.15f,.17f));
                StructureDetail(terminal.transform, "Anzeige", p + new Vector3(0,.37f,.33f), new Vector3(.46f,.27f,.025f), new Color(.24f,.72f,.66f));
                for (int key = 0; key < 3; key++)
                    StructureDetail(terminal.transform, "Bedientaste", p + new Vector3((key-1)*.15f,.08f,.27f), new Vector3(.09f,.07f,.06f), Color.gray);
                WorldRenderRange.Instance?.Register(terminal.transform,WorldRenderRange.SettlementRadius);
            }

            Vector3[] vaults = { new Vector3(35, 1.6f, -30), new Vector3(165, 1.6f, 35), new Vector3(-35, 1.6f, 165) };
            for (int i = 0; i < vaults.Length; i++)
            {
                var vault = Trigger(PrimitiveType.Cube, "UpgradeVault_" + (i + 1), vaults[i], Vector3.one * 2.2f, new Color(.24f,.32f,.39f));
                vault.AddComponent<UpgradeVault>().vaultId = i;
                Vector3 p = vaults[i];
                Color frame = new Color(.12f,.17f,.21f);
                StructureDetail(vault.transform, "Tresortür", p + new Vector3(0,0,1.12f), new Vector3(1.82f,1.85f,.12f), frame);
                for (int side = -1; side <= 1; side += 2)
                {
                    StructureDetail(vault.transform, "Verriegelung", p + new Vector3(side*.72f,0,1.21f), new Vector3(.18f,1.45f,.13f), Color.gray);
                    StructureDetail(vault.transform, "Schutzkante", p + new Vector3(0,side*1.03f,1.12f), new Vector3(2.1f,.12f,.16f), frame);
                }
                StructureDetail(vault.transform, "Statusfeld", p + new Vector3(0,.48f,1.22f), new Vector3(.42f,.18f,.06f), new Color(.1f,.6f,1f));
                WorldRenderRange.Instance?.Register(vault.transform,WorldRenderRange.SettlementRadius);
            }
        }

        public static GameObject Primitive(PrimitiveType type, string name, Vector3 position, Vector3 scale, Color color)
        {
            var item = GameObject.CreatePrimitive(type);
            item.name = name;
            item.transform.position = position;
            item.transform.localScale = scale;
            if (type == PrimitiveType.Cube && ProceduralAssetFactory.CanUseRoundedCube(scale))
                item.GetComponent<MeshFilter>().sharedMesh = ProceduralAssetFactory.RoundedCubeMesh;
            var renderer = item.GetComponent<Renderer>();
            Material shared = WorldVisuals.SharedPrimitive(PrimitiveMaterial ? PrimitiveMaterial : renderer.sharedMaterial);
            if (shared) renderer.sharedMaterial = shared;
            WorldVisuals.SetColor(renderer, color);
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