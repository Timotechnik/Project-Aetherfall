using System.Collections.Generic;
using UnityEngine;

namespace Aetherfall.World
{
    internal sealed class VegetationGeometry
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> indices = new List<int>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<Vector2> surfaceMask = new List<Vector2>();
        private static readonly Dictionary<int, Mesh[]> models = new Dictionary<int, Mesh[]>();
        private static readonly Color[] RegionalBark =
        {
            new Color(.36f,.28f,.20f), new Color(.31f,.27f,.25f), new Color(.35f,.25f,.18f),
            new Color(.28f,.30f,.32f), new Color(.31f,.22f,.15f)
        };
        private static readonly Color[] RegionalFoliage =
        {
            new Color(.41f,.49f,.24f), new Color(.34f,.43f,.39f), new Color(.43f,.40f,.23f),
            new Color(.35f,.40f,.36f), new Color(.26f,.43f,.16f)
        };
        private static readonly float[] RegionalLean = { .30f, .07f, .12f, .035f, .09f };
        private static readonly float[] RegionalSpread = { 1.34f, .92f, 1.02f, .76f, 1.16f };
        private static readonly float[] RegionalStature = { 0f, .10f, -.04f, .18f, .04f };
        private static readonly int[] RegionalBranches = { 7, 6, 6, 5, 7 };
        private static Material material;
        internal static Material Material
        {
            get
            {
                if(material) return material;
                material = new Material(Resources.Load<Shader>("Vegetation")) { enableInstancing = true };
                material.SetTexture("_BarkTex", WorldVisuals.SurfaceTexture(WorldVisuals.Surface.Bark));
                material.SetTexture("_BarkNormal", WorldVisuals.SurfaceNormal(WorldVisuals.Surface.Bark));
                return material;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            foreach (var meshes in models.Values)
                foreach(var mesh in meshes)if(mesh)Object.Destroy(mesh);
            models.Clear();
            if (material) Object.Destroy(material);
            material = null;
        }

        internal Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, surfaceMask);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        private void Vertex(Vector3 p, Color color) { vertices.Add(p); colors.Add(color); uv.Add(new Vector2(p.x,p.y)); surfaceMask.Add(Vector2.zero); }

        private void Triangle(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        internal void Leaf(Vector3 basePoint, Vector3 axis, Vector3 halfWidth, Color color)
        {
            int k = vertices.Count;
            Vector3 horizontalAxis=new Vector3(axis.x,0f,axis.z);
            Vector3 curve=horizontalAxis.sqrMagnitude>.001f?horizontalAxis.normalized*axis.magnitude*.10f:Vector3.zero;
            Vector3 mid = basePoint + axis * .48f + curve*.55f;
            Vector3 tip = basePoint + axis + curve;
            Vector3 leafNormal=Vector3.Cross(axis,halfWidth);
            leafNormal=leafNormal.sqrMagnitude>.001f?leafNormal.normalized:Vector3.up;
            if(Vector3.Dot(leafNormal,Vector3.up)<0f)leafNormal=-leafNormal;
            Vertex(basePoint, color * .74f);
            Vertex(mid + halfWidth, color);
            Vertex(mid + leafNormal * halfWidth.magnitude * .28f, color * 1.12f);
            Vertex(mid - halfWidth, color * .91f);
            Vertex(tip, color);
            // The broad face follows the light when the blade points outward.
            Triangle(k,k+2,k+1);
            Triangle(k,k+3,k+2);
            Triangle(k+1,k+2,k+4);
            Triangle(k+2,k+3,k+4);
        }

        internal void GrassBlade(Vector3 basePoint,Vector3 axis,Vector3 halfWidth,Color color)
        {
            int k=vertices.Count;
            Vector3 horizontalAxis=new Vector3(axis.x,0f,axis.z);
            Vector3 bend=horizontalAxis.sqrMagnitude>.001f?horizontalAxis.normalized*axis.magnitude*.12f:Vector3.zero;
            Vector3 normal=Vector3.Cross(axis,halfWidth);
            normal=normal.sqrMagnitude>.001f?normal.normalized:Vector3.up;
            if(normal.y<0f)normal=-normal;
            for(int ring=0;ring<4;ring++)
            {
                float t=ring==0?0f:ring==1?.36f:ring==2?.74f:1f;
                float taper=ring==0?.26f:ring==1?1f:ring==2?.52f:.045f;
                Vector3 center=basePoint+axis*t+bend*t*t+
                    normal*(halfWidth.magnitude*.08f*Mathf.Sin(t*Mathf.PI));
                Vector3 width=halfWidth*taper;
                Color shade=color*Mathf.Lerp(.76f,1.08f,t);
                Vertex(center-width,shade*.88f);
                Vertex(center+width,shade);
            }
            for(int segment=0;segment<3;segment++)
            {
                int a=k+segment*2;
                Triangle(a,a+2,a+1);
                Triangle(a+1,a+2,a+3);
            }
        }

        private void Stem(Vector3 a, Vector3 b, float bottom, float top, int sides, Color color, bool woody = true)
        {
            int k = vertices.Count;
            Vector3 axis = (b-a).normalized;
            Vector3 s = Vector3.Cross(axis, Mathf.Abs(axis.y) > .85f ? Vector3.forward : Vector3.up).normalized;
            Vector3 t = Vector3.Cross(axis, s);
            float length=Vector3.Distance(a,b);
            for (int i=0; i<=sides; i++)
            {
                int ring=i%sides;
                float angle = 2f*Mathf.PI*ring/sides;
                Vector3 radial = s*Mathf.Cos(angle) + t*Mathf.Sin(angle);
                float ridge = .94f + .06f*Mathf.Cos(ring*2.4f);
                Color bark = color * (.78f + .22f*Mathf.Cos(ring*2.4f));
                Vertex(a+radial*bottom*ridge, bark);
                uv[uv.Count-1]=new Vector2((float)i/sides,0f);
                surfaceMask[surfaceMask.Count-1]=woody?Vector2.right:Vector2.zero;
                Vertex(b+radial*top*ridge, bark);
                uv[uv.Count-1]=new Vector2((float)i/sides,length);
                surfaceMask[surfaceMask.Count-1]=woody?Vector2.right:Vector2.zero;
                if(i==sides)continue;
                int j = k+i*2, next = j+2;
                Triangle(j,next,j+1);
                Triangle(next,next+1,j+1);
            }
        }

        private static Vector3 Direction(float angle) => new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));

        internal static void Tree(Transform parent, RaycastHit ground, float size, int variant, int region)
        {
            region = Mathf.Clamp(region, 0, RegionalBark.Length - 1);
            int key = region * 8 + variant;
            if (!models.TryGetValue(key, out Mesh[] meshes))
            {
                meshes=new[] { BuildTreeMesh(region,variant,0),BuildTreeMesh(region,variant,1) };
                models.Add(key,meshes);
            }
            var tree = Place(parent, meshes, ground.point, size, Quaternion.FromToRotation(Vector3.up,ground.normal));
            var trunk = tree.AddComponent<CapsuleCollider>();
            trunk.center = Vector3.up; trunk.height = 2f; trunk.radius = .14f;
        }

        private static Mesh BuildTreeMesh(int region,int variant,int detail)
        {
            var g = new VegetationGeometry();
            Color wood = RegionalBark[region];
            Color green = RegionalFoliage[region];
            Vector3 lean = Direction(variant) * RegionalLean[region];
            float stature = .88f + RegionalStature[region] + (variant%4)*.085f;
            Vector3 crown = Vector3.up*(3.45f*stature) + lean;
            Vector3 fork = Vector3.up*(1.40f*stature) + lean*.16f;
            Vector3 lower = Vector3.up*.58f + lean*.06f;
            int trunkSides=detail==0?16:8;
            g.Stem(Vector3.down*.14f, lower, .23f,.15f,trunkSides,wood);
            g.Stem(lower, fork, .15f,.11f,trunkSides,wood);
            g.Stem(fork,crown,.12f,.023f,detail==0?8:5,wood);
            for(int root=0;root<(detail==0?5:4);root++)
            {
                Vector3 direction=Direction(root*2.39996f+variant*.83f);
                Vector3 tip=direction*(.32f+(root%3)*.06f)+Vector3.up*.015f;
                g.Stem(Vector3.down*.10f,tip,.13f,.024f,detail==0?7:4,wood);
            }
            int branchCount=detail==0?RegionalBranches[region]:Mathf.Max(4,(RegionalBranches[region]*3+3)/4);
            int lateralCount=3;
            int spraysPerBranch=detail==0?7:4;
            int leavesPerSpray=detail==0?14:6;
            for (int i=0; i<branchCount; i++)
            {
                Vector3 dir = Direction(i*2.39996f + variant*.57f);
                Vector3 knee = dir*.23f + Vector3.up*.085f;
                g.Stem(Vector3.up*.18f,knee,.12f,.07f,detail==0?6:4,wood);
                g.Stem(knee,dir*(.47f+i%3*.08f)-Vector3.up*.12f,.075f,.012f,detail==0?5:3,wood);
                float level = i/(float)branchCount;
                Vector3 basePoint = Vector3.Lerp(fork,crown,level);
                float spread = (RegionalSpread[region] + (variant%3)*.08f)*1.2f;
                Vector3 elbow = basePoint + dir*((.31f-.14f*level)*spread) + Vector3.up*.18f;
                g.Stem(basePoint,elbow,.072f*(1-level*.6f),.038f,detail==0?6:4,wood);
                for (int j=0; j<lateralCount; j++)
                {
                    float sideAngle=(j-(lateralCount-1)*.5f)*38f;
                    Vector3 side = Quaternion.Euler(0,sideAngle,0)*dir;
                    Vector3 tip = elbow + side*((.52f-.22f*level)*spread) + Vector3.up*(.31f+.08f*j);
                    g.Stem(elbow,tip,.042f,.013f,detail==0?5:3,wood);
                    for (int n=0; n<spraysPerBranch; n++)
                    {
                        Vector3 spray = Quaternion.Euler(0,(n%2==0?1:-1)*56f,0)*side;
                        Vector3 start = Vector3.Lerp(elbow,tip,.27f+.70f*n/Mathf.Max(1f,spraysPerBranch-1f));
                        Vector3 end = start + spray*.25f + Vector3.up*.11f;
                        g.Stem(start,end,.014f,.004f,detail==0?4:3,wood);
                        for(int l=0;l<leavesPerSpray;l++)
                        {
                            Vector3 outwards = Quaternion.Euler(0,(l%2==0?1:-1)*54f,0)*spray;
                            float position=(l+1f)/leavesPerSpray;
                            float width=detail==0?.075f*(.85f+.05f*((l+variant)%6)):.095f;
                            g.Leaf(Vector3.Lerp(start,end,position),outwards*(detail==0?.30f:.39f)+Vector3.up*(.10f-.028f*l),
                                Vector3.Cross(Vector3.up,outwards)*width,green*(.79f+.065f*((l+i)%6)));
                        }
                    }
                }
            }
            return g.Finish(detail==0?"Verzweigter Laubbaum (nah)":"Verzweigter Laubbaum (fern)");
        }

        internal void Fern(Vector3 p, float scale, float angle)
        {
            Color green = new Color(.22f,.40f,.17f);
            for (int frond=0;frond<7;frond++)
            {
                Vector3 outward = Direction(angle+frond*2.39996f);
                Vector3 side = Vector3.Cross(Vector3.up,outward);
                Vector3 prev = p;
                for (int pair=1;pair<=6;pair++)
                {
                    float t = pair/6f;
                    Vector3 joint = p + scale*(outward*t*.59f + Vector3.up*(t*.96f-t*t*.61f));
                    Stem(prev,joint,.009f*scale,.006f*scale,3,green,false);
                    float length = (.045f+.14f*Mathf.Sin(t*Mathf.PI))*scale;
                    for (int sign=-1;sign<=1;sign+=2)
                    {
                        Vector3 ray = sign*side+outward*.52f;
                        Leaf(joint,ray*length,Vector3.Cross(Vector3.up,ray).normalized*length*.19f,green*(.84f+t*.3f));
                    }
                    prev = joint;
                }
            }
        }

        internal void Flowers(Vector3 p, float scale, float angle, bool golden)
        {
            Color petals = golden ? new Color(.96f,.72f,.22f) : new Color(.72f,.59f,.86f);
            for (int bloom=0;bloom<3;bloom++)
            {
                Vector3 dir = Direction(angle+bloom*2.4f);
                Vector3 tip = p+(dir*.13f+Vector3.up*(.31f+.065f*bloom))*scale;
                Stem(p,tip,.012f*scale,.008f*scale,4,new Color(.25f,.40f,.15f),false);
                Leaf(Vector3.Lerp(p,tip,.4f),dir*.16f*scale,Vector3.Cross(Vector3.up,dir)*.033f*scale,new Color(.29f,.44f,.18f));
                for (int i=0;i<5;i++)
                {
                    Vector3 ray = Direction(angle+i*Mathf.PI*.4f);
                    Leaf(tip,(ray*.082f+Vector3.up*.034f)*scale,Vector3.Cross(Vector3.up,ray)*.032f*scale,petals);
                }
                Stem(tip,tip+Vector3.up*.027f*scale,.022f*scale,.008f*scale,5,new Color(.87f,.52f,.10f),false);
            }
        }

        internal void Shrub(Vector3 p, float scale, float angle, bool upright)
        {
            Color foliage = upright ? new Color(.26f,.39f,.21f) : new Color(.39f,.47f,.23f);
            Color wood = new Color(.34f,.25f,.17f);
            for (int stem=0;stem<6;stem++)
            {
                Vector3 dir = Direction(angle+stem*2.39996f);
                Vector3 tip = p+(dir*(upright?.28f:.53f)+Vector3.up*(upright?.83f:.37f))*scale;
                Stem(p,tip,.035f*scale,.012f*scale,5,wood);
                for (int j=0;j<4;j++)
                {
                    Vector3 side = Quaternion.Euler(0,(j%2==0?1:-1)*56f,0)*dir;
                    Vector3 joint = Vector3.Lerp(p,tip,.34f+j*.19f);
                    Vector3 twig = joint+(side*.23f+Vector3.up*.14f)*scale;
                    Stem(joint,twig,.014f*scale,.004f*scale,4,wood);
                    for (int n=0;n<5;n++)
                    {
                        Vector3 ray = Quaternion.Euler(0,(n%2==0?1:-1)*52f,0)*side;
                        Leaf(Vector3.Lerp(joint,twig,.2f+n*.2f),(ray*.14f+Vector3.up*.045f)*scale,
                            Vector3.Cross(Vector3.up,ray)*(upright?.031f:.056f)*scale,foliage*(.85f+.06f*n));
                    }
                }
            }
        }

        private static GameObject Place(Transform parent, Mesh[] meshes, Vector3 position, float scale, Quaternion rotation)
        {
            var item = new GameObject("Verzweigter Laubbaum");
            item.transform.SetParent(parent,false);
            item.transform.SetPositionAndRotation(position,rotation);
            item.transform.localScale = Vector3.one*scale;
            var renderers=new Renderer[meshes.Length];
            for(int lod=0;lod<meshes.Length;lod++)
            {
                var part=new GameObject(lod==0?"Nahdetail":"Ferndetail");
                part.transform.SetParent(item.transform,false);
                part.AddComponent<MeshFilter>().sharedMesh=meshes[lod];
                renderers[lod]=part.AddComponent<MeshRenderer>();
                renderers[lod].sharedMaterial=Material;
            }
            var group=item.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.08f,new[] {renderers[0]}),new LOD(.015f,new[] {renderers[1]}) });
            group.RecalculateBounds();
            return item;
        }
    }
}
