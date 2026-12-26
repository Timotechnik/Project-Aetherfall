using System;
using System.Collections.Generic;
using Aetherfall.Campaign;
using Aetherfall.Core;
using Aetherfall.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.World
{
    // Bounded ambient blackbirds and peacock butterflies. No independent world,
    // physics bodies, combat, save IDs or high-distance simulation.
    public sealed class AerialFauna : MonoBehaviour
    {
        private sealed class Actor
        {
            internal Transform Root, Left, Right;
            internal bool Insect,Active;
            internal Vector3 Anchor;
            internal float Heading,Clock;
        }
        private sealed class Geometry
        {
            private readonly List<Vector3> v=new List<Vector3>();
            private readonly List<Color> c=new List<Color>();
            private readonly List<int> t=new List<int>();
            private int Point(Vector3 p,Color color){int i=v.Count;v.Add(p);c.Add(color);return i;}
            private void Tri(int a,int b,int d){t.Add(a);t.Add(b);t.Add(d);}
            // Closed smoothly tessellated volumes with single end poles.
            internal void Oval(Vector3 center,Vector3 r,Color color,int sides=14,int rings=8)
            {
                int bottom=Point(center-Vector3.up*r.y,color);
                int start=v.Count;
                for(int j=1;j<rings;j++)
                {
                    float polar=Mathf.PI*j/rings;
                    for(int i=0;i<sides;i++)
                    {
                        float angle=i*2f*Mathf.PI/sides;
                        Vector3 p=new Vector3(Mathf.Sin(polar)*Mathf.Cos(angle),-Mathf.Cos(polar),Mathf.Sin(polar)*Mathf.Sin(angle));
                        Point(center+Vector3.Scale(p,r),color*(.86f+.14f*(.5f+.5f*p.y)));
                    }
                }
                int top=Point(center+Vector3.up*r.y,color);
                for(int i=0;i<sides;i++)
                {
                    int next=(i+1)%sides;
                    Tri(bottom,start+i,start+next);
                    for(int j=0;j<rings-2;j++)
                    {
                        int a=start+j*sides+i,b=start+j*sides+next,d=a+sides,e=b+sides;
                        Tri(a,d,b);Tri(b,d,e);
                    }
                    int outer=start+(rings-2)*sides;
                    Tri(outer+i,top,outer+next);
                }
            }
            // Curved, tapered individual feather with ridge and pointed tip.
            internal void Feather(Vector3 root,Vector3 axis,Vector3 side,Color shade)
            {
                bool reverse=Vector3.Cross(axis,side).y<0f;
                void Face(int a,int b,int c){if(reverse)Tri(a,c,b);else Tri(a,b,c);}
                int start=Point(root,shade*.82f);
                for(int i=1;i<=5;i++)
                {
                    float u=i/6f;
                    Vector3 middle=root+axis*u+Vector3.up*(Mathf.Sin(Mathf.PI*u)*side.magnitude*.28f);
                    Vector3 width=side*Mathf.Pow(Mathf.Sin(Mathf.PI*u),.65f);
                    int left=Point(middle-width,shade*.86f),right=Point(middle+width,shade);
                    if(i==1)Face(start,left,right);
                    else{Face(left-2,left,right-2);Face(right-2,left,right);}
                }
                int tip=Point(root+axis,shade*.92f);
                Face(tip-2,tip,tip-1);
            }
            // Two curved wing lobes with pigment rings and an eye spot on each.
            internal void WingLobe(Vector3 center,Vector2 extent,int mirror,Color ground)
            {
                const int sides=24,rings=6;
                void Face(int a,int b,int c){if(mirror>0)Tri(a,c,b);else Tri(a,b,c);}
                int middle=Point(center,new Color(.12f,.09f,.12f));
                int start=v.Count;
                for(int ring=1;ring<=rings;ring++)
                for(int i=0;i<sides;i++)
                {
                    float a=2f*Mathf.PI*i/sides,u=ring/(float)rings;
                    float edge=1f+.08f*Mathf.Sin(a*3f);
                    Vector3 p=center+new Vector3(mirror*extent.x*Mathf.Cos(a)*u*edge,
                        .004f*Mathf.Sin(Mathf.PI*u),extent.y*Mathf.Sin(a)*u*edge);
                    Color shade=ring==1?new Color(.12f,.15f,.23f):ring==2?new Color(.49f,.65f,.73f):
                        ring==3?new Color(.11f,.08f,.13f):ring==rings?new Color(.20f,.12f,.075f):ground;
                    Point(p,shade);
                }
                for(int i=0;i<sides;i++)
                {
                    int next=(i+1)%sides;
                    Face(middle,start+i,start+next);
                    for(int j=0;j<rings-1;j++)
                    {
                        int a=start+j*sides+i,b=start+j*sides+next,d=a+sides,e=b+sides;
                        Face(a,d,b);Face(b,d,e);
                    }
                }
            }
            internal Mesh Finish(string name)
            {
                var m=new Mesh{name=name};
                m.SetVertices(v);m.SetColors(c);m.SetTriangles(t,0);
                m.RecalculateNormals();m.RecalculateBounds();return m;
            }
        }

        private readonly List<Actor> pool=new List<Actor>();
        private readonly Mesh[] meshes=new Mesh[6];
        private Material material;
        private WorldAtlas atlas;
        private float refreshAt;
        private int sequence;
        internal static void Install(Transform parent,WorldAtlas atlas)
        {
            var root=new GameObject("Europäische Flugfauna");
            root.transform.SetParent(parent,false);
            var ambient=root.AddComponent<AerialFauna>();
            ambient.atlas=atlas;
        }
        private void EnsureModels()
        {
            if(material)return;
            Shader shader=Resources.Load<Shader>("AerialFauna");
            if(!shader||!shader.isSupported)throw new InvalidOperationException("Aerial fauna shader missing.");
            material=new Material(shader){enableInstancing=true};
            Geometry body=new Geometry();
            Color black=new Color(.095f,.085f,.078f),bill=new Color(.87f,.49f,.075f);
            body.Oval(new Vector3(0,.067f,0),new Vector3(.041f,.043f,.086f),black);
            body.Oval(new Vector3(0,.100f,.066f),new Vector3(.030f,.033f,.037f),black);
            body.Oval(new Vector3(0,.097f,.104f),new Vector3(.011f,.010f,.023f),bill,10,6);
            for(int side=-1;side<=1;side+=2)
            {
                body.Oval(new Vector3(side*.026f,.113f,.076f),Vector3.one*.006f,new Color(.77f,.54f,.17f),10,6);
                body.Oval(new Vector3(side*.030f,.113f,.077f),Vector3.one*.004f,Color.black,8,5);
                body.Oval(new Vector3(side*.016f,.020f,-.020f),new Vector3(.003f,.023f,.004f),new Color(.30f,.24f,.18f),8,5);
                body.Oval(new Vector3(side*.016f,.004f,-.006f),new Vector3(.009f,.004f,.018f),new Color(.30f,.24f,.18f),8,5);
            }
            for(int i=-3;i<=3;i++)
                body.Feather(new Vector3(i*.004f,.06f,-.060f),new Vector3(i*.007f,-.012f,-.075f),
                    Vector3.right*.008f,black);
            meshes[0]=body.Finish("Blackbird body – organic contours");
            for(int side=0;side<2;side++)
            {
                int mirror=side==0?-1:1;
                Geometry g=new Geometry();
                for(int n=0;n<11;n++)
                {
                    float s=n/10f;
                    g.Feather(new Vector3(mirror*(.010f+.102f*s),0,.020f-.018f*s),
                        new Vector3(mirror*(.105f-.067f*s),.007f,-.074f+.030f*s),
                        Vector3.forward*(.014f-.005f*s),black*(.88f+s*.30f));
                }
                for(int n=0;n<6;n++)
                    g.Feather(new Vector3(mirror*n*.017f,.004f,.035f),
                        new Vector3(mirror*.053f,.009f,-.039f),Vector3.forward*.012f,black*1.14f);
                meshes[1+side]=g.Finish("Blackbird wing feathers "+side);
            }
            body=new Geometry();
            body.Oval(new Vector3(0,.006f,0),new Vector3(.0026f,.003f,.016f),new Color(.17f,.12f,.095f),10,8);
            for(int side=-1;side<=1;side+=2)
                body.Oval(new Vector3(side*.0024f,.008f,.016f),new Vector3(.0012f,.0012f,.010f),
                    new Color(.22f,.16f,.12f),8,5);
            for(int side=-1;side<=1;side+=2)
            for(int leg=0;leg<3;leg++)
                body.Oval(new Vector3(side*.0035f,.0025f,-.004f+leg*.005f),
                    new Vector3(.0033f,.0018f,.0009f),new Color(.14f,.10f,.075f),8,5);
            meshes[3]=body.Finish("Peacock butterfly body");
            for(int side=0;side<2;side++)
            {
                int mirror=side==0?-1:1;
                Geometry g=new Geometry();Color wing=new Color(.72f,.24f,.07f);
                g.WingLobe(new Vector3(mirror*.013f,0,.006f),new Vector2(.015f,.013f),mirror,wing);
                g.WingLobe(new Vector3(mirror*.011f,-.001f,-.012f),new Vector2(.012f,.012f),mirror,wing*.85f);
                meshes[4+side]=g.Finish("Peacock butterfly patterned wing "+side);
            }
        }
        private Transform Part(Transform parent,string name,Mesh mesh,Vector3 offset)
        {
            var part=new GameObject(name).transform;
            part.SetParent(parent,false);part.localPosition=offset;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return part;
        }
        private Actor Take(bool insect)
        {
            foreach(var a in pool)if(a.Insect==insect&&!a.Active)return a;
            EnsureModels();
            var root=new GameObject(insect?"Tagpfauenauge":"Amsel").transform;
            root.SetParent(transform,false);
            int i=insect?3:0;
            Part(root,"Body",meshes[i],Vector3.zero);
            float span=insect?.002f:.031f,y=insect?.007f:.079f;
            var actor=new Actor{Root=root,Insect=insect,
                Left=Part(root,"Left wing",meshes[i+1],new Vector3(-span,y,0)),
                Right=Part(root,"Right wing",meshes[i+2],new Vector3(span,y,0))};
            pool.Add(actor);return actor;
        }
        private static Vector3 Path(Vector3 anchor,float heading,float phase,bool insect)
        {
            float angle=phase*2f*Mathf.PI,radius=AerialFaunaRules.PathRadius(insect);
            Vector3 local=new Vector3(Mathf.Sin(angle)*radius,0,(1f-Mathf.Cos(angle))*radius);
            return anchor+Quaternion.Euler(0,heading,0)*local;
        }
        private bool TrySpawn(Vector3 player,bool insect)
        {
            for(int attempt=0;attempt<3;attempt++)
            {
                uint seed=EuropeanTreeRules.Hash(Mathf.FloorToInt(player.x/12f),Mathf.FloorToInt(player.z/12f),++sequence);
                float angle=AerialFaunaRules.Fraction(seed)*360f;
                float distance=Mathf.Lerp(AerialFaunaRules.SpawnMin(insect),AerialFaunaRules.SpawnMax(insect),
                    AerialFaunaRules.Fraction(seed>>8|seed<<24));
                Vector3 p=player+Quaternion.Euler(0,angle,0)*Vector3.forward*distance;
                if(!WorldAtlas.MeadowVisualSample(p.x,p.z,out p.y,out _))continue;
                if(WildLandscapeStreamer.Instance&&!WildLandscapeStreamer.Instance.SolidsReadyAt(p))continue;
                bool suitable=true;
                for(int k=0;k<12;k++)
                {
                    Vector3 q=Path(p,angle,k/12f,insect);
                    if(!WorldAtlas.SampleSurface(q.x,q.z,out var s)||
                        !AerialFaunaRules.Habitat(insect,s.VegetationDensity,s.RoadMask,s.ShoreDistance,s.Normal.y,s.Materials.ForestFloor))
                    {suitable=false;break;}
                    if(!WorldAtlas.MeadowVisualSample(q.x,q.z,out float ground,out _))
                    {suitable=false;break;}
                    q.y=ground+AerialFaunaRules.Height(k/12f,insect)+(insect?.09f:.20f);
                    if(Physics.CheckSphere(q,insect?.05f:.14f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    {suitable=false;break;}
                }
                if(!suitable)continue;
                foreach(var a in pool)if(a.Active&&a.Insect==insect&&(a.Anchor-p).sqrMagnitude<(insect?1.5f:16f))
                {suitable=false;break;}
                if(!suitable)continue;
                var actor=Take(insect);actor.Anchor=p;actor.Heading=angle;actor.Clock=0f;
                actor.Active=true;actor.Root.gameObject.SetActive(true);
                actor.Root.SetPositionAndRotation(p,Quaternion.Euler(0,angle+90f,0));
                return true;
            }
            return false;
        }
        private static void Retire(Actor a){a.Active=false;a.Root.gameObject.SetActive(false);}
        private void Update()
        {
            var player=PlayerController.Instance;
            if(!player||atlas==null||Time.deltaTime<=0f)return;
            Vector3 position=player.transform.position;
            float hour=DynamicWeatherAndZones.WorldHour;
            var game=GameManager.Instance;
            float elapsed=game&&game.CurrentSave!=null?game.CurrentSave.playTimeSeconds:Time.time;
            int birds=0,insects=0;
            foreach(var a in pool)
            {
                if(!a.Active)continue;
                float limit=AerialFaunaRules.RetireDistance(a.Insect);
                if((position-a.Anchor).sqrMagnitude>limit*limit||
                    !AerialFaunaRules.ActiveWeather(a.Insect,hour,DynamicWeatherAndZones.StormAt(a.Anchor,elapsed)))
                {Retire(a);continue;}
                float duration=AerialFaunaRules.FlightDuration(a.Insect);
                a.Clock=Mathf.Repeat(a.Clock+Mathf.Min(.1f,Time.deltaTime),duration+AerialFaunaRules.RestDuration(a.Insect));
                if(a.Clock>=duration&&(position-a.Root.position).sqrMagnitude<(a.Insect?.25f:9f))
                    a.Clock=0f;
                bool flight=a.Clock<duration;
                float phase=flight?Mathf.SmoothStep(0f,1f,a.Clock/duration):1f;
                Vector3 p=Path(a.Anchor,a.Heading,phase,a.Insect);
                if(!WorldAtlas.SampleSurface(p.x,p.z,out var ground)||ground.ShoreDistance<=0f){Retire(a);continue;}
                p.y=ground.Height+AerialFaunaRules.Height(phase,a.Insect)+.002f;
                if(flight)
                {
                    Vector3 delta=p-a.Root.position;
                    float length=delta.magnitude;
                    // Sample the central body, not the tiny toes against the terrain.
                    Vector3 center=a.Root.position+Vector3.up*(a.Insect?.009f:.075f);
                    if(length>.001f&&Physics.SphereCast(center,a.Insect?.004f:.027f,delta/length,
                        out _,length,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    {Retire(a);continue;}
                }
                Vector3 forward=Quaternion.Euler(0,a.Heading-phase*360f+90f,0)*Vector3.forward;
                a.Root.SetPositionAndRotation(p,Quaternion.LookRotation(forward,Vector3.up));
                bool glide=!a.Insect&&phase>.34f&&phase<.66f;
                float flap=flight?(glide?6f:Mathf.Sin(a.Clock*(a.Insect?10f:5.8f)*2f*Mathf.PI)*(a.Insect?54f:43f)):(a.Insect?62f:-64f);
                if(!flight&&!a.Insect)
                {
                    a.Left.localRotation=Quaternion.Euler(0,-65f,-8f);
                    a.Right.localRotation=Quaternion.Euler(0,65f,8f);
                }
                else
                {
                    a.Left.localRotation=Quaternion.Euler(0,0,-flap);
                    a.Right.localRotation=Quaternion.Euler(0,0,flap);
                }
                if(a.Insect)insects++;else birds++;
            }
            if(Time.time<refreshAt)return;
            refreshAt=Time.time+.45f;
            float storm=DynamicWeatherAndZones.StormAt(position,elapsed);
            bool legacy=WorldRenderRange.LegacyMode;
            // At most one successful activation per refresh; all meshes are shared.
            if(birds<AerialFaunaRules.Limit(false,legacy)&&AerialFaunaRules.ActiveWeather(false,hour,storm)&&TrySpawn(position,false))return;
            if(insects<AerialFaunaRules.Limit(true,legacy)&&AerialFaunaRules.ActiveWeather(true,hour,storm))TrySpawn(position,true);
        }
#if UNITY_EDITOR
        public static void VerifyProductionMeshes()
        {
            var root=new GameObject("Aerial fauna mesh regression");
            try
            {
                var fauna=root.AddComponent<AerialFauna>();
                fauna.EnsureModels();
                foreach(Mesh mesh in fauna.meshes)
                {
                    if(!mesh||mesh.vertexCount<=0||mesh.colors.Length!=mesh.vertexCount||
                        mesh.normals.Length!=mesh.vertexCount)throw new InvalidOperationException("Fauna mesh incomplete.");
                    Vector3[] v=mesh.vertices;int[] t=mesh.triangles;
                    foreach(Vector3 p in v)
                        if(!WorldSurfaceSampler.Finite(p.x)||!WorldSurfaceSampler.Finite(p.y)||!WorldSurfaceSampler.Finite(p.z))
                            throw new InvalidOperationException("Fauna mesh non-finite vertex.");
                    if(t.Length==0||t.Length%3!=0)throw new InvalidOperationException("Fauna mesh indices incomplete.");
                    for(int i=0;i<t.Length;i+=3)
                        if(Vector3.Cross(v[t[i+1]]-v[t[i]],v[t[i+2]]-v[t[i]]).sqrMagnitude<=1e-22f)
                            throw new InvalidOperationException("Fauna mesh degenerate triangle.");
                }
                Debug.Log("AERIAL_FAUNA_MESH_PASS: two organic bodies and four patterned/feathered wing meshes.");
            }
            finally{DestroyImmediate(root);}
        }
#endif
        private void OnDestroy()
        {
            foreach(var mesh in meshes)if(mesh){if(Application.isPlaying)Destroy(mesh);else DestroyImmediate(mesh);}
            if(material){if(Application.isPlaying)Destroy(material);else DestroyImmediate(material);}
        }
    }
}
