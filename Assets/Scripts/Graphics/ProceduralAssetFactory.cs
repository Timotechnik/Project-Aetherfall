using System.Collections.Generic;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Graphics
{
    public static class ProceduralAssetFactory
    {
        private static Mesh roundedCubeMesh;
        private static Mesh buggyChassisMesh;
        private static Mesh buggyTireMesh;
        private static Mesh enemyTorsoMesh;
        private static Mesh enemyHelmetMesh;
        private static Mesh enemyLimbMesh;
        private static Mesh enemyChestMesh;
        private static Mesh apronMesh;

        internal static Mesh RoundedCubeMesh
        {
            get
            {
                if (!roundedCubeMesh) roundedCubeMesh = BuildRoundedCubeMesh();
                return roundedCubeMesh;
            }
        }

        internal static Mesh BuggyChassisMesh
        {
            get
            {
                if (!buggyChassisMesh) buggyChassisMesh = BuildBuggyChassisMesh();
                return buggyChassisMesh;
            }
        }

        internal static Mesh BuggyTireMesh
        {
            get
            {
                if (!buggyTireMesh) buggyTireMesh = BuildBuggyTireMesh();
                return buggyTireMesh;
            }
        }

        internal static Mesh EnemyTorsoMesh
        {
            get
            {
                if (!enemyTorsoMesh) enemyTorsoMesh = BuildEnemyTorsoMesh();
                return enemyTorsoMesh;
            }
        }

        internal static Mesh EnemyHelmetMesh
        {
            get
            {
                if (!enemyHelmetMesh) enemyHelmetMesh = BuildEnemyHelmetMesh();
                return enemyHelmetMesh;
            }
        }

        internal static Mesh EnemyLimbMesh
        {
            get
            {
                if (!enemyLimbMesh) enemyLimbMesh = BuildEnemyLimbMesh();
                return enemyLimbMesh;
            }
        }

        internal static Mesh EnemyChestMesh
        {
            get
            {
                if(!enemyChestMesh)enemyChestMesh=BuildEnemyChestMesh();
                return enemyChestMesh;
            }
        }

        internal static Mesh ApronMesh
        {
            get
            {
                if (!apronMesh) apronMesh = BuildRoundedBoxMesh("Beveled site apron", new Vector3(35f, .8f, 37f), .48f);
                return apronMesh;
            }
        }

        internal static bool CanUseRoundedCube(Vector3 scale)
        {
            float smallest = Mathf.Min(scale.x, Mathf.Min(scale.y, scale.z));
            float largest = Mathf.Max(scale.x, Mathf.Max(scale.y, scale.z));
            return smallest > 0.001f && largest < 30f && largest / smallest < 7f;
        }

        private static Mesh BuildRoundedCubeMesh()
        {
            const int segments = 5;
            return BuildRoundedBoxMesh("Shared chamfered hard-surface panel", Vector3.one, .065f);
        }

        private static Mesh BuildRoundedBoxMesh(string name, Vector3 size, float edgeBevel)
        {
            const int segments = 5;
            Vector3 bevel = new Vector3(Mathf.Min(edgeBevel / size.x, .45f),
                Mathf.Min(edgeBevel / size.y, .45f), Mathf.Min(edgeBevel / size.z, .45f));
            var vertices = new List<Vector3>(6 * (segments + 1) * (segments + 1));
            var normals = new List<Vector3>(vertices.Capacity);
            var uv = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>(6 * segments * segments * 6);
            Vector3[] faceNormals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            Vector3[] faceU = { Vector3.back, Vector3.forward, Vector3.right, Vector3.right, Vector3.right, Vector3.left };
            Vector3[] faceV = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };

            for (int face = 0; face < faceNormals.Length; face++)
            {
                int first = vertices.Count;
                Vector3 normal = faceNormals[face];
                Vector3 uAxis = faceU[face];
                Vector3 vAxis = faceV[face];
                for (int y = 0; y <= segments; y++)
                for (int x = 0; x <= segments; x++)
                {
                    Vector3 sharp = normal * .5f + uAxis * (x / (float)segments - .5f) + vAxis * (y / (float)segments - .5f);
                    Vector3 inner = new Vector3(
                        Mathf.Clamp(sharp.x, -.5f + bevel.x, .5f - bevel.x),
                        Mathf.Clamp(sharp.y, -.5f + bevel.y, .5f - bevel.y),
                        Mathf.Clamp(sharp.z, -.5f + bevel.z, .5f - bevel.z));
                    Vector3 radial = new Vector3((sharp.x - inner.x) / bevel.x,
                        (sharp.y - inner.y) / bevel.y, (sharp.z - inner.z) / bevel.z).normalized;
                    vertices.Add(inner + Vector3.Scale(radial, bevel));
                    normals.Add(Vector3.Scale(radial, size).normalized);
                    uv.Add(new Vector2(x / (float)segments, y / (float)segments));
                }

                for (int y = 0; y < segments; y++)
                for (int x = 0; x < segments; x++)
                {
                    int a = first + y * (segments + 1) + x;
                    int b = a + 1;
                    int c = a + segments + 1;
                    int d = c + 1;
                    if (Vector3.Dot(Vector3.Cross(uAxis, vAxis), normal) > 0f)
                    {
                        triangles.Add(a); triangles.Add(b); triangles.Add(d);
                        triangles.Add(a); triangles.Add(d); triangles.Add(c);
                    }
                    else
                    {
                        triangles.Add(a); triangles.Add(d); triangles.Add(b);
                        triangles.Add(a); triangles.Add(c); triangles.Add(d);
                    }
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildBuggyChassisMesh()
        {
            Vector4[] sections =
            {
                new Vector4(-.50f, .34f, -.36f, .12f),
                new Vector4(-.34f, .46f, -.49f, .29f),
                new Vector4(-.08f, .50f, -.50f, .43f),
                new Vector4(.16f, .47f, -.48f, .38f),
                new Vector4(.39f, .38f, -.34f, .15f),
                new Vector4(.50f, .28f, -.27f, .08f)
            };
            var vertices = new List<Vector3>(sections.Length * 8 + 2);
            var uv = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>((sections.Length - 1) * 8 * 6 + 48);
            for (int section = 0; section < sections.Length; section++)
            {
                Vector4 profile = sections[section];
                float chamfer = Mathf.Min(profile.y * .17f, (profile.w - profile.z) * .14f);
                Vector2[] outline =
                {
                    new Vector2(-profile.y, profile.z + chamfer), new Vector2(-profile.y + chamfer, profile.z),
                    new Vector2(profile.y - chamfer, profile.z), new Vector2(profile.y, profile.z + chamfer),
                    new Vector2(profile.y, profile.w - chamfer), new Vector2(profile.y - chamfer, profile.w),
                    new Vector2(-profile.y + chamfer, profile.w), new Vector2(-profile.y, profile.w - chamfer)
                };
                for (int point = 0; point < outline.Length; point++)
                {
                    vertices.Add(new Vector3(outline[point].x, outline[point].y, profile.x));
                    uv.Add(new Vector2(point / (float)outline.Length, profile.x + .5f));
                }
            }

            for (int section = 0; section < sections.Length - 1; section++)
            for (int point = 0; point < 8; point++)
            {
                int a = section * 8 + point;
                int b = section * 8 + (point + 1) % 8;
                int c = (section + 1) * 8 + point;
                int d = (section + 1) * 8 + (point + 1) % 8;
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(b); triangles.Add(d); triangles.Add(c);
            }

            for (int end = 0; end < 2; end++)
            {
                int section = end == 0 ? 0 : sections.Length - 1;
                int center = vertices.Count;
                vertices.Add(new Vector3(0f, (sections[section].z + sections[section].w) * .5f, sections[section].x));
                uv.Add(new Vector2(.5f, .5f));
                for (int point = 0; point < 8; point++)
                {
                    int a = section * 8 + point;
                    int b = section * 8 + (point + 1) % 8;
                    triangles.Add(center);
                    triangles.Add(end == 0 ? b : a);
                    triangles.Add(end == 0 ? a : b);
                }
            }

            var mesh = new Mesh { name = "Faceted all-terrain vehicle chassis" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildBuggyTireMesh()
        {
            const int radialSegments = 64;
            Vector2[] profile =
            {
                new Vector2(-.50f, .35f), new Vector2(-.48f, .42f), new Vector2(-.43f, .47f),
                new Vector2(-.36f, .49f), new Vector2(-.29f, .50f), new Vector2(-.20f, .50f),
                new Vector2(-.16f, .47f), new Vector2(.16f, .47f), new Vector2(.20f, .50f),
                new Vector2(.29f, .50f), new Vector2(.36f, .49f), new Vector2(.43f, .47f),
                new Vector2(.48f, .42f), new Vector2(.50f, .35f)
            };
            var vertices = new List<Vector3>(profile.Length * radialSegments + radialSegments * 2);
            var uv = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>((profile.Length - 1) * radialSegments * 6 + radialSegments * 6);
            for (int row = 0; row < profile.Length; row++)
            for (int segment = 0; segment < radialSegments; segment++)
            {
                float angle = segment * Mathf.PI * 2f / radialSegments;
                float tread = Mathf.Abs(profile[row].x) < .17f ? (segment % 4 < 2 ? .016f : -.006f) : 0f;
                float radius = profile[row].y + tread;
                vertices.Add(new Vector3(Mathf.Cos(angle) * radius, profile[row].x, Mathf.Sin(angle) * radius));
                uv.Add(new Vector2(segment / (float)radialSegments, row / (float)(profile.Length - 1)));
            }

            for (int row = 0; row < profile.Length - 1; row++)
            for (int segment = 0; segment < radialSegments; segment++)
            {
                int next = (segment + 1) % radialSegments;
                int a = row * radialSegments + segment;
                int b = row * radialSegments + next;
                int c = (row + 1) * radialSegments + segment;
                int d = (row + 1) * radialSegments + next;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }

            for (int end = 0; end < 2; end++)
            {
                int row = end == 0 ? 0 : profile.Length - 1;
                int center = vertices.Count;
                vertices.Add(new Vector3(0f, profile[row].x, 0f));
                uv.Add(new Vector2(.5f, .5f));
                for (int segment = 0; segment < radialSegments; segment++)
                {
                    int a = row * radialSegments + segment;
                    int b = row * radialSegments + (segment + 1) % radialSegments;
                    triangles.Add(center);
                    triangles.Add(end == 0 ? a : b);
                    triangles.Add(end == 0 ? b : a);
                }
            }

            var mesh = new Mesh { name = "Segmented all-terrain tire with tread blocks" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildEnemyTorsoMesh()
        {
            return BuildEllipticalArmorMesh("Articulated armored torso", new[]
            {
                new Vector3(-.50f, .32f, .34f), new Vector3(-.37f, .42f, .40f),
                new Vector3(-.16f, .46f, .43f), new Vector3(.04f, .50f, .46f),
                new Vector3(.24f, .45f, .42f), new Vector3(.39f, .35f, .35f),
                new Vector3(.50f, .24f, .28f)
            }, 16);
        }

        private static Mesh BuildEnemyHelmetMesh()
        {
            return BuildEllipticalArmorMesh("Faceted synthetic helmet", new[]
            {
                new Vector3(-.50f, .34f, .33f), new Vector3(-.36f, .46f, .40f),
                new Vector3(-.08f, .50f, .45f), new Vector3(.18f, .48f, .42f),
                new Vector3(.36f, .39f, .36f), new Vector3(.47f, .25f, .27f),
                new Vector3(.50f, .09f, .11f)
            }, 16);
        }

        private static Mesh BuildEnemyLimbMesh()
        {
            return BuildEllipticalArmorMesh("Segmented armored limb", new[]
            {
                new Vector3(-.50f, .25f, .26f), new Vector3(-.40f, .39f, .34f),
                new Vector3(-.22f, .43f, .38f), new Vector3(-.08f, .34f, .31f),
                new Vector3(.10f, .36f, .33f), new Vector3(.27f, .29f, .27f),
                new Vector3(.43f, .22f, .22f), new Vector3(.50f, .15f, .16f)
            }, 12);
        }

        private static Mesh BuildEnemyChestMesh()
        {
            Mesh body=BuildRoundedBoxMesh("Guardian chest base",Vector3.one,.16f);
            Mesh plate=BuildRoundedBoxMesh("Guardian layered chest plate",Vector3.one,.18f);
            Mesh crest=BuildRoundedBoxMesh("Guardian chest crest",Vector3.one,.14f);
            var parts=new[]
            {
                new CombineInstance{mesh=body,transform=Matrix4x4.identity},
                new CombineInstance{mesh=plate,transform=Matrix4x4.TRS(new Vector3(0f,.02f,.53f),Quaternion.identity,new Vector3(.68f,.63f,.30f))},
                new CombineInstance{mesh=crest,transform=Matrix4x4.TRS(new Vector3(0f,.03f,.64f),Quaternion.identity,new Vector3(.29f,.42f,.18f))}
            };
            var mesh=new Mesh{name="Layered synthetic-guardian chest armor"};
            mesh.CombineMeshes(parts,true,true);
            Object.Destroy(body);
            Object.Destroy(plate);
            Object.Destroy(crest);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildEllipticalArmorMesh(string name, Vector3[] profile, int radialSegments)
        {
            var vertices = new List<Vector3>(profile.Length * radialSegments + radialSegments * 2);
            var uv = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>((profile.Length - 1) * radialSegments * 6 + radialSegments * 6);
            for (int row = 0; row < profile.Length; row++)
            for (int segment = 0; segment < radialSegments; segment++)
            {
                float angle = segment * Mathf.PI * 2f / radialSegments;
                vertices.Add(new Vector3(Mathf.Cos(angle) * profile[row].y, profile[row].x,
                    Mathf.Sin(angle) * profile[row].z));
                uv.Add(new Vector2(segment / (float)radialSegments, row / (float)(profile.Length - 1)));
            }

            for (int row = 0; row < profile.Length - 1; row++)
            for (int segment = 0; segment < radialSegments; segment++)
            {
                int next = (segment + 1) % radialSegments;
                int a = row * radialSegments + segment;
                int b = row * radialSegments + next;
                int c = (row + 1) * radialSegments + segment;
                int d = (row + 1) * radialSegments + next;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }

            for (int end = 0; end < 2; end++)
            {
                int row = end == 0 ? 0 : profile.Length - 1;
                int center = vertices.Count;
                vertices.Add(new Vector3(0f, profile[row].x, 0f));
                uv.Add(new Vector2(.5f, .5f));
                for (int segment = 0; segment < radialSegments; segment++)
                {
                    int a = row * radialSegments + segment;
                    int b = row * radialSegments + (segment + 1) % radialSegments;
                    triangles.Add(center);
                    triangles.Add(end == 0 ? a : b);
                    triangles.Add(end == 0 ? b : a);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetMeshes()
        {
            if (roundedCubeMesh) Object.Destroy(roundedCubeMesh);
            if (buggyChassisMesh) Object.Destroy(buggyChassisMesh);
            if (buggyTireMesh) Object.Destroy(buggyTireMesh);
            if (enemyTorsoMesh) Object.Destroy(enemyTorsoMesh);
            if (enemyHelmetMesh) Object.Destroy(enemyHelmetMesh);
            if (enemyLimbMesh) Object.Destroy(enemyLimbMesh);
            if (enemyChestMesh) Object.Destroy(enemyChestMesh);
            if (apronMesh) Object.Destroy(apronMesh);
            roundedCubeMesh = buggyChassisMesh = buggyTireMesh = null;
            enemyTorsoMesh = enemyHelmetMesh = enemyLimbMesh = enemyChestMesh = null;
            apronMesh = null;
        }

        public static Texture2D CreateTechGridTexture(Color baseCol, Color lineCol, int size = 256)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool border = (x % 32 == 0) || (y % 32 == 0);
                    float noise = Mathf.PerlinNoise(x * 0.08f, y * 0.08f) * 0.12f;
                    Color c = border ? lineCol : new Color(baseCol.r + noise, baseCol.g + noise, baseCol.b +
noise, 1f);
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            return tex;
        }

        public static GameObject BuildViewmodelWeapon(Transform cameraParent)
        {
            var existing=cameraParent.Find("PlayerViewmodelRig");
            if(existing)return existing.gameObject;
            GameObject root = new GameObject("PlayerViewmodelRig");
            root.transform.SetParent(cameraParent, false);

            // All dimensions are in camera-local metres, not scaled receiver coordinates.
            Transform Part(Transform parent,PrimitiveType type,string name,Vector3 position,Vector3 scale,Color color,Vector3 rotation,
                WorldVisuals.Surface surface = WorldVisuals.Surface.Metal)
            {
                var obj=GameObject.CreatePrimitive(type);
                obj.name=name;
                var collider=obj.GetComponent<Collider>();
                if(collider)
                {
                    collider.enabled=false;
                    if(Application.isPlaying)Object.Destroy(collider);
                    else Object.DestroyImmediate(collider);
                }
                obj.transform.SetParent(parent,false);
                obj.transform.localPosition=position;
                obj.transform.localScale=scale;
                obj.transform.localRotation=Quaternion.Euler(rotation);
                if(type==PrimitiveType.Cube && CanUseRoundedCube(scale))
                    obj.GetComponent<MeshFilter>().sharedMesh=RoundedCubeMesh;
                var renderer=obj.GetComponent<Renderer>();
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                renderer.sharedMaterial=WorldVisuals.SharedPrimitive(renderer.sharedMaterial);
                WorldVisuals.ApplySurface(renderer,surface);
                WorldVisuals.SetColor(renderer,color);
                return obj.transform;
            }
            Color steel=new Color(.18f,.20f,.24f), dark=new Color(.08f,.10f,.12f), accent=new Color(.72f,.42f,.12f);
            var rifle=new GameObject("ModularRifleMesh").transform;
            rifle.SetParent(root.transform,false);
            rifle.localPosition=new Vector3(.22f,-.19f,.72f);
            rifle.localScale=Vector3.one*.72f;
            Part(rifle,PrimitiveType.Cube,"Receiver",Vector3.zero,new Vector3(.09f,.12f,.40f),steel,Vector3.zero);
            Part(rifle,PrimitiveType.Cylinder,"Barrel",new Vector3(0,.018f,.30f),new Vector3(.035f,.14f,.035f),dark,new Vector3(90,0,0));
            Part(rifle,PrimitiveType.Cylinder,"Muzzle",new Vector3(0,.018f,.43f),new Vector3(.055f,.035f,.055f),steel,new Vector3(90,0,0));
            Part(rifle,PrimitiveType.Cube,"Handguard",new Vector3(0,0,.17f),new Vector3(.105f,.10f,.19f),dark,Vector3.zero);
            Part(rifle,PrimitiveType.Cube,"Magazine",new Vector3(0,-.105f,-.025f),new Vector3(.065f,.13f,.095f),dark,new Vector3(-12,0,0));
            Part(rifle,PrimitiveType.Cube,"Grip",new Vector3(0,.03f,-.20f),new Vector3(.055f,.13f,.065f),steel,new Vector3(-18,0,0));
            Part(rifle,PrimitiveType.Cube,"Sight rail",new Vector3(0,.071f,-.02f),new Vector3(.055f,.025f,.24f),dark,Vector3.zero);
            for(int i=0;i<5;i++)
                Part(rifle,PrimitiveType.Cube,"Rail notch",new Vector3(0,.087f,-.11f+i*.045f),new Vector3(.065f,.012f,.018f),steel,Vector3.zero);
            for(int side=-1;side<=1;side+=2)
                Part(rifle,PrimitiveType.Cube,"Energy strip",new Vector3(side*.048f,.025f,.045f),new Vector3(.009f,.018f,.13f),accent,Vector3.zero);
            // Distinct visual shells share the existing weapon animation anchors.
            for(int index=0;index<5;index++)
            {
                var shell=new GameObject("WeaponStyle"+index).transform;
                shell.SetParent(rifle,false);
                Color finish=Color.Lerp(steel,accent,index*.09f);
                for(int side=-1;side<=1;side+=2)
                {
                    Part(shell,PrimitiveType.Cube,"Receiver panel",new Vector3(side*.049f,.0f,-.08f),new Vector3(.012f,.075f,.15f),finish,Vector3.zero);
                    for(int slot=0;slot<3;slot++)
                        Part(shell,PrimitiveType.Cube,"Cooling inset",new Vector3(side*.056f,.025f,.08f+slot*.045f),new Vector3(.009f,.025f,.022f),dark,Vector3.zero);
                }
                if(index==0)
                {
                    Part(shell,PrimitiveType.Capsule,"Pulse capacitor",new Vector3(0,.105f,.14f),new Vector3(.055f,.095f,.055f),new Color(.045f,.22f,.30f),new Vector3(90,0,0));
                    Part(shell,PrimitiveType.Cylinder,"Pulse charge lens",new Vector3(0,.157f,.14f),new Vector3(.042f,.012f,.042f),new Color(.08f,.72f,.84f),Vector3.zero);
                }
                else if(index==1)
                {
                    Part(shell,PrimitiveType.Cube,"Optic mount",new Vector3(0,.09f,-.035f),new Vector3(.09f,.035f,.15f),dark,Vector3.zero);
                    Part(shell,PrimitiveType.Cylinder,"Rifle optic tube",new Vector3(0,.18f,-.035f),new Vector3(.038f,.12f,.038f),dark,new Vector3(90,0,0));
                    Part(shell,PrimitiveType.Cylinder,"Optic rear lens",new Vector3(0,.18f,-.098f),new Vector3(.035f,.012f,.035f),new Color(.08f,.48f,.65f),new Vector3(90,0,0));
                    Part(shell,PrimitiveType.Cylinder,"Optic front lens",new Vector3(0,.18f,.028f),new Vector3(.035f,.012f,.035f),new Color(.08f,.48f,.65f),new Vector3(90,0,0));
                }
                else if(index==2)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        Part(shell,PrimitiveType.Cylinder,"Twin scatter barrel",new Vector3(side*.045f,.025f,.23f),new Vector3(.043f,.30f,.043f),finish,new Vector3(90,0,0));
                        Part(shell,PrimitiveType.Cylinder,"Scatter muzzle collar",new Vector3(side*.045f,.025f,.385f),new Vector3(.052f,.026f,.052f),accent,new Vector3(90,0,0));
                    }
                    Part(shell,PrimitiveType.Cube,"Scatter pump",new Vector3(0,-.055f,.14f),new Vector3(.13f,.065f,.19f),dark,Vector3.zero);
                }
                else if(index==3)
                {
                    for(int side=-1;side<=1;side+=2)
                        Part(shell,PrimitiveType.Capsule,"Charged bolt guide",new Vector3(side*.08f,.04f,.12f),new Vector3(.018f,.19f,.018f),new Color(.10f,.24f,.31f),new Vector3(90,0,0));
                    Part(shell,PrimitiveType.Cylinder,"Charged bolt",new Vector3(0,.115f,.19f),new Vector3(.014f,.28f,.014f),new Color(.28f,.78f,.94f),new Vector3(90,0,0));
                }
                else
                {
                    Part(shell,PrimitiveType.Cylinder,"Launcher tube",new Vector3(0,.025f,.22f),new Vector3(.115f,.36f,.115f),finish,new Vector3(90,0,0));
                    Part(shell,PrimitiveType.Cylinder,"Launcher muzzle ring",new Vector3(0,.025f,.405f),new Vector3(.14f,.045f,.14f),accent,new Vector3(90,0,0));
                    Part(shell,PrimitiveType.Cube,"Launcher sight",new Vector3(0,.12f,.015f),new Vector3(.06f,.06f,.10f),dark,Vector3.zero);
                }
                shell.gameObject.SetActive(index==0);
            }
            var glove=new GameObject("KineticGloveEmitter").transform;
            glove.SetParent(root.transform,false);
            glove.localPosition=new Vector3(-.34f,-.28f,.48f);
            Part(glove,PrimitiveType.Capsule,"Gauntlet",Vector3.zero,new Vector3(.13f,.13f,.14f),dark,new Vector3(90,0,0));
            Part(glove,PrimitiveType.Cube,"Backplate",new Vector3(0,.055f,.015f),new Vector3(.12f,.035f,.14f),steel,Vector3.zero);
            Part(glove,PrimitiveType.Cylinder,"Emitter ring",new Vector3(0,.083f,.025f),new Vector3(.085f,.014f,.085f),steel,Vector3.zero);
            Part(glove,PrimitiveType.Sphere,"Emitter core",new Vector3(0,.10f,.025f),new Vector3(.062f,.035f,.062f),new Color(.1f,.8f,1f),Vector3.zero);
            for(int i=0;i<4;i++)
                Part(glove,PrimitiveType.Capsule,"Finger armor",new Vector3(-.045f+i*.03f,0,.115f),new Vector3(.025f,.045f,.025f),steel,new Vector3(90,0,0));

            for(int side=-1;side<=1;side+=2)
            {
                Part(glove,PrimitiveType.Cube,"Wrist armor",new Vector3(side*.062f,.015f,-.055f),new Vector3(.035f,.075f,.12f),steel,Vector3.zero);
                Part(glove,PrimitiveType.Cube,"Energy conduit",new Vector3(side*.046f,.075f,-.035f),new Vector3(.018f,.015f,.075f),new Color(.12f,.65f,.85f),Vector3.zero);
            }

            var firingArm=new GameObject("RightArmViewmodel").transform;
            firingArm.SetParent(rifle,false);
            Color gloveColor=new Color(.30f,.32f,.35f);
            Transform forearm=Part(firingArm,PrimitiveType.Capsule,"Armored firing forearm",new Vector3(.05f,.10f,-.09f),
                new Vector3(.025f,.08f,.025f),gloveColor,Vector3.zero,WorldVisuals.Surface.Fabric);
            forearm.localRotation=Quaternion.FromToRotation(Vector3.up,new Vector3(.06f,-.02f,.08f).normalized);
            Part(firingArm,PrimitiveType.Cylinder,"Wrist seal",new Vector3(.025f,.09f,-.14f),
                new Vector3(.045f,.016f,.045f),steel,new Vector3(90f,0f,18f));
            Part(firingArm,PrimitiveType.Capsule,"Gloved palm",new Vector3(0f,.14f,-.20f),
                new Vector3(.045f,.035f,.035f),gloveColor,new Vector3(8f,0f,-8f),WorldVisuals.Surface.Fabric);
            Part(firingArm,PrimitiveType.Cube,"Palm impact plate",new Vector3(0f,.17f,-.195f),
                new Vector3(.03f,.008f,.024f),steel,new Vector3(8f,0f,-8f));
            for(int finger=0;finger<4;finger++)
            {
                float x=-.022f+finger*.015f;
                float bend=-8f+finger*5f;
                Part(firingArm,PrimitiveType.Capsule,"Grip finger proximal",new Vector3(x,.12f,-.25f),
                    new Vector3(.009f,.016f,.009f),gloveColor,new Vector3(0f,0f,bend),WorldVisuals.Surface.Fabric);
                Part(firingArm,PrimitiveType.Capsule,"Grip finger curled tip",new Vector3(x+.003f,.09f,-.28f),
                    new Vector3(.008f,.013f,.008f),gloveColor,new Vector3(0f,0f,bend-10f),WorldVisuals.Surface.Fabric);
                Part(firingArm,PrimitiveType.Cube,"Finger armor",new Vector3(x,.13f,-.225f),
                    new Vector3(.009f,.006f,.007f),steel,new Vector3(0f,0f,bend));
            }
            Part(firingArm,PrimitiveType.Capsule,"Opposing grip thumb",new Vector3(.035f,.12f,-.22f),
                new Vector3(.011f,.024f,.011f),gloveColor,new Vector3(8f,0f,38f),WorldVisuals.Surface.Fabric);
            Part(firingArm,PrimitiveType.Capsule,"Curled grip thumb tip",new Vector3(.025f,.09f,-.25f),
                new Vector3(.009f,.016f,.009f),gloveColor,new Vector3(8f,0f,24f),WorldVisuals.Surface.Fabric);
            Part(firingArm,PrimitiveType.Cube,"Thumb armor",new Vector3(.03f,.15f,-.20f),
                new Vector3(.012f,.007f,.009f),steel,new Vector3(8f,0f,38f));
            WeaponVisualFactory.Enhance(root.transform);
            return root;
        }
    }
}
