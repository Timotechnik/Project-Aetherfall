using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class RegionalCorridorWorld : MonoBehaviour
    {
        internal sealed class Scene
        {
            internal string Id, Style, Title;
            internal Vector3 Position, Along;
            internal int Chapter;
            internal GameObject Root;
        }
        private IReadOnlyList<Scene> scenes;
        private float refreshAt;
        private static readonly Color Steel=new Color(.25f,.28f,.29f);
        private static readonly Color Rust=new Color(.48f,.27f,.17f);
        internal static IReadOnlyList<Scene> Load(WorldAtlas atlas)
        {
            var asset=Resources.Load<TextAsset>("RegionalCorridors");
            if(!asset)throw new FormatException("Landschaftskorridore fehlen.");
            var list=new List<Scene>();
            var styles=new HashSet<string>{"embankment","pipe","boats","supply","crystal","cable","lab","rail","slag","wind","garden","core","rescue"};
            foreach(string line in asset.text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(line))continue;
                var f=line.Trim().Split('|');
                if(f.Length!=9||f[0]!="C"||f.Any(string.IsNullOrWhiteSpace)||!styles.Contains(f[7]))
                    throw new FormatException("Ungültiger Landschaftskorridor: "+line);
                int c=int.Parse(f[2],CultureInfo.InvariantCulture);
                var a=atlas.Places.Single(p=>p.Site.Chapter==c&&p.Site.Name==f[3]);
                var b=atlas.Places.Single(p=>p.Site.Chapter==c&&p.Site.Name==f[4]);
                if(!atlas.Routes.Any(r=>r.A==a&&r.B==b||r.A==b&&r.B==a))throw new FormatException("Korridor ohne Atlasroute");
                var pos=new Vector3(float.Parse(f[5],CultureInfo.InvariantCulture),1.1f,float.Parse(f[6],CultureInfo.InvariantCulture));
                if(!CampaignTerrain.IsInside(pos)||list.Any(s=>s.Id==f[1]||Vector3.Distance(s.Position,pos)<60))
                    throw new FormatException("Ungültige Korridorposition");
                list.Add(new Scene{Id=f[1],Chapter=c,Position=pos,Along=(b.Site.Position-a.Site.Position).normalized,Style=f[7],Title=f[8]});
            }
            if(list.Count!=25||Enumerable.Range(1,5).Any(c=>list.Count(s=>s.Chapter==c)!=5))throw new FormatException("Korridore unvollständig.");
            return list;
        }
        internal void Initialize(WorldAtlas atlas)
        {
            scenes=Load(atlas);
            Physics.SyncTransforms();
            foreach(var s in scenes)Build(s);
            Refresh();
        }
        private void Update()
        {
            if(Time.unscaledTime>=refreshAt)Refresh();
        }
        private void Refresh()
        {
            var player=PlayerController.Instance;
            foreach(var s in scenes)
                if(s.Root)
                {
                    float radius=(WorldRenderRange.LegacyMode?320f:520f)+(s.Root.activeSelf?30f:0f);
                    bool visible=!player||(s.Position-player.transform.position).sqrMagnitude<radius*radius;
                    if(s.Root.activeSelf!=visible)s.Root.SetActive(visible);
                }
            refreshAt=Time.unscaledTime+.6f;
        }
        private void Build(Scene scene)
        {
            var root=new GameObject("Landschaft – "+scene.Title);
            scene.Root=root;
            root.transform.SetParent(transform,false);
            root.transform.position=scene.Position;
            root.transform.rotation=Quaternion.LookRotation(scene.Along);
            Color tint=WorldAtlas.Palette[scene.Chapter-1];
            // Ground each part individually to follow the actual terrain instead of floating above slopes.
            void Part(PrimitiveType shape,string name,float x,float y,float z,float w,float h,float depth,Color color,float roll=0)
            {
                Vector3 p=root.transform.TransformPoint(new Vector3(x,0,z));
                if(!Physics.Raycast(new Vector3(p.x,70,p.z),Vector3.down,out RaycastHit hit,75,~0,QueryTriggerInteraction.Ignore))return;
                p.y=hit.point.y+y;
                var item=WorldGenerator.Primitive(shape,name,p,new Vector3(w,h,depth),color);
                if(name=="Resonanzader")item.GetComponent<MeshFilter>().sharedMesh=WorldGenerator.CrystalMesh();
                if(name!="Wildgras"&&name!="Wildwuchs")
                    WorldVisuals.ApplySurface(item.GetComponent<Renderer>(),name=="Resonanzader"?WorldVisuals.Surface.Crystal:
                        name=="Verwittertes Gestein"||name=="Schlackebrocken"?WorldVisuals.Surface.Soil:
                        name=="Kahnplanke"||name=="Schwelle"?WorldVisuals.Surface.Wood:WorldVisuals.Surface.Metal);
                item.transform.rotation=root.transform.rotation*Quaternion.Euler(0,0,roll);
                item.transform.SetParent(root.transform,true);
                item.GetComponent<Collider>().enabled=false;
            }
            void Box(string n,float x,float y,float z,float w,float h,float d,Color c,float roll=0)=>Part(PrimitiveType.Cube,n,x,y,z,w,h,d,c,roll);
            void Cyl(string n,float x,float y,float z,float w,float h,Color c)=>Part(PrimitiveType.Cylinder,n,x,y,z,w,h,w,c);
            void Stump(float x,float z,float radius,float height,int variant,Color color)
            {
                Vector3 world=root.transform.TransformPoint(new Vector3(x,0f,z));
                if(!Physics.Raycast(new Vector3(world.x,70f,world.z),Vector3.down,out RaycastHit hit,75f,
                    Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return;
                var geometry=new VegetationGeometry();
                geometry.Stump(Vector3.zero,radius,height,variant,color,
                    Color.Lerp(color,new Color(.72f,.58f,.39f),.68f));
                var stump=new GameObject("Organic Baumstumpf "+scene.Id+" "+variant);
                stump.transform.SetParent(root.transform,false);
                stump.transform.position=new Vector3(world.x,hit.point.y,world.z);
                stump.transform.rotation=root.transform.rotation;
                var mesh=geometry.Finish("Conservative organic cut-stump mesh");
                stump.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=stump.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=VegetationGeometry.Material;
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Deterministic regional ground cover, kept beside the central corridor.
            int seed=17;
            foreach(char ch in scene.Id)seed=unchecked(seed*31+ch);
            var random=new System.Random(seed);
            Color leaf=scene.Chapter==1?new Color(.39f,.46f,.28f):
                scene.Chapter==4?new Color(.32f,.48f,.33f):new Color(.29f,.37f,.25f);
            for(int i=0;i<8;i++)
            {
                float x=(i%2==0?-1:1)*(7f+(float)random.NextDouble()*4f);
                float z=-17f+i*4.8f;
                if(scene.Chapter==1||scene.Chapter==4||scene.Style=="garden")
                {
                    for(int blade=0;blade<3;blade++)
                        Box("Wildgras",x+(blade-1)*.18f,.32f,z,.09f,.64f,.12f,leaf,(blade-1)*24);
                }
                else
                {
                    float size=.35f+(float)random.NextDouble()*.65f;
                    Box("Verwittertes Gestein",x,size*.28f,z,size,size*.56f,size*.8f,
                        Color.Lerp(Steel,tint,.35f),i*19);
                }
            }
            // Small infrastructure markers establish a common visual language.
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*6.5f;
                Box("Wegmarkenpfosten",x,.65f,-19,.16f,1.3f,.16f,Steel);
                Box("Regionales Kennfeld",x,1.2f,-19,.42f,.22f,.12f,tint*1.35f);
            }
            float Range(float min,float max)=>min+(float)random.NextDouble()*(max-min);
            void Sphere(string n,float x,float y,float z,float r,Color c)=>Part(PrimitiveType.Sphere,n,x,y,z,r,r,r,c);
            Color Dim(Color c,float m)=>new Color(c.r*m,c.g*m,c.b*m,c.a);
            Color Jitter(Color c,float a)=>new Color(Mathf.Clamp01(c.r+Range(-a,a)),Mathf.Clamp01(c.g+Range(-a,a)),Mathf.Clamp01(c.b+Range(-a,a)),c.a);
            switch(scene.Style)
            {
                case "embankment":
                    for(int i=0;i<7;i++){Box("Gebrochene Seemauer",0,1.3f,-15+i*5,1.8f,2.6f,4.7f,Rust);Cyl("Alter Poller",2,.8f,-15+i*5,.65f,.8f,Steel);}
                    for(int i=0;i<4;i++)Box("Mauerabdeckung",0,2.65f,-15+i*10,2.1f,.18f,4.5f,Steel);
                    for(int i=0;i<6;i++){Box("Schwemmholz",Range(-8f,-4f),.5f,-15+i*5+Range(-1f,1f),1.2f,.4f,2f,Dim(Rust,.6f),Range(-15f,15f));Box("Treibgut",Range(4f,8f),.5f,-15+i*5+Range(-1f,1f),.8f,.3f,1.5f,Dim(Steel,.5f),Range(-15f,15f));}
                    for(int i=0;i<4;i++){Cyl("Verrosteter Anker",Range(-10f,-6f),.6f,-15+i*7+Range(-2f,2f),.7f,.5f,Dim(Steel,.7f));Cyl("Kettenrest",Range(6f,10f),.6f,-15+i*7+Range(-2f,2f),.3f,.4f,Dim(Steel,.6f));}
                    for(int i=0;i<3;i++){Sphere("Findling",Range(-12f,-4f),1.2f,-15+i*8+Range(-1f,1f),Range(1.5f,2.5f),Dim(new Color(.2f,.2f,.2f),.9f));Sphere("Findling",Range(4f,12f),1.2f,-15+i*8+Range(-1f,1f),Range(1.5f,2.5f),Dim(new Color(.2f,.2f,.2f),.9f));}
                    break;
                case "pipe":
                    for(int i=0;i<7;i++){Box("Rohrsegment",0,1.2f,-15+i*5,1.1f,1.1f,4.7f,i%2==0?Rust:Steel);Box("Rohrfundament",0,.45f,-15+i*5,2,.9f,.8f,Steel);}
                    for(int i=-1;i<=1;i+=2)Cyl("Blindventil",0,2.05f,i*10,.7f,.17f,tint);
                    for(int i=0;i<5;i++){Box("Stützstrebe",-3.5f,1.5f,-15+i*6+Range(-1f,1f),.3f,2.5f,.3f,Dim(Steel,.8f),Range(-10f,10f));Box("Stützstrebe",3.5f,1.5f,-15+i*6+Range(-1f,1f),.3f,2.5f,.3f,Dim(Steel,.8f),Range(-10f,10f));}
                    for(int i=0;i<4;i++){Cyl("Druckmesser",0,2.5f,-15+i*7+Range(-1.5f,1.5f),.4f,.3f,Dim(tint,.7f));Box("Wartungsklappe",0,1.8f,-15+i*7+Range(-1.5f,1.5f),.8f,.4f,.1f,Dim(Rust,.6f));}
                    for(int i=0;i<3;i++){Sphere("Schlackenhaufen",Range(-6f,-3f),.8f,-15+i*8+Range(-2f,2f),Range(.8f,1.5f),Dim(Rust,.7f));Sphere("Schlackenhaufen",Range(3f,6f),.8f,-15+i*8+Range(-2f,2f),Range(.8f,1.5f),Dim(Rust,.7f));}
                    break;
                case "boats":
                    for(int i=0;i<3;i++){Box("Gekenterter Kahn",i*4-4,1,-9+i*9,2.4f,1.6f,7.2f,Rust,18+i*9);Box("Rumpfstrebe",i*4-4,2,-9+i*9,1.6f,.2f,6,Steel,18+i*9);}
                    for(int i=0;i<3;i++)Box("Kahnplanke",i*4-4,.35f,-9+i*9,2.6f,.15f,1.2f,Steel);
                    for(int i=0;i<4;i++){Box("Zerborstene Ladung",i*4-4+Range(-1.5f,1.5f),.6f,-9+i*9+Range(-3f,3f),1.2f,.8f,1.2f,Dim(Rust,.6f),Range(-20f,20f));Cyl("Fass",i*4-4+Range(-2f,2f),.7f,-9+i*9+Range(-3f,3f),.5f,.8f,Dim(Steel,.6f));}
                    for(int i=0;i<3;i++){Box("Maststummel",i*4-4+Range(-1f,1f),2.5f,-9+i*9+Range(-2f,2f),.3f,3f,.3f,Dim(Rust,.7f));Box("Segelrest",i*4-4+Range(-1f,1f),3.5f,-9+i*9+Range(-2f,2f),2.5f,.1f,3f,Dim(new Color(.3f,.25f,.2f),.5f),Range(-15f,15f));}
                    for(int i=0;i<2;i++){Sphere("Ankerstein",Range(-8f,-4f),.8f,-9+i*14+Range(-2f,2f),Range(1.2f,2f),Dim(new Color(.15f,.15f,.15f),.9f));Sphere("Ankerstein",Range(4f,8f),.8f,-9+i*14+Range(-2f,2f),Range(1.2f,2f),Dim(new Color(.15f,.15f,.15f),.9f));}
                    break;
                case "supply":
                    for(int i=0;i<5;i++){Box("Verwitterte Transportkiste",-2,.6f,-10+i*5,2,1.2f,1.8f,Steel);Box("Versorgungsmarke",-2,.85f,-9+i*5,.8f,.3f,.04f,tint);}
                    Box("Wetterschutzträger",2,3,0,.7f,6,.7f,Rust);Box("Wetterschutzdach",0,5.8f,0,7,.35f,8,tint*.75f);
                    for(int i=0;i<4;i++){Box("Palette",-5.5f,.5f,-10+i*6+Range(-1f,1f),1.8f,.4f,1.8f,Dim(Rust,.6f));Box("Plane",-5.5f,1.1f,-10+i*6+Range(-1f,1f),2f,.1f,2f,Dim(new Color(.2f,.15f,.1f),.7f));}
                    for(int i=0;i<3;i++){Cyl("Kanister",-7,.7f,-10+i*8+Range(-1.5f,1.5f),.3f,.6f,Dim(Steel,.7f));Cyl("Ölfass",7,.7f,-10+i*8+Range(-1.5f,1.5f),.55f,.9f,Dim(Rust,.7f));}
                    for(int i=0;i<2;i++){Box("Gerüststrebe",-4,3.5f,-10+i*12+Range(-2f,2f),.2f,4f,.2f,Dim(Steel,.6f),Range(-15f,15f));Box("Gerüststrebe",4,3.5f,-10+i*12+Range(-2f,2f),.2f,4f,.2f,Dim(Steel,.6f),Range(-15f,15f));}
                    break;
                case "crystal":
                    for(int i=0;i<11;i++){float x=(i%3-1)*3.2f;Box("Resonanzader",x,2.4f+i%4,-15+i*3,1.2f,4.8f+i%4*2,1.6f,tint*(.8f+i%3*.16f),(i%5-2)*13);if(i%2==0)Cyl("Alter Messpfosten",5,.7f,-15+i*3,.25f,.7f,Steel);}
                    for(int i=0;i<4;i++)Box("Messmarkierung",5,.12f,-12+i*8,.6f,.12f,.6f,Steel);
                    for(int i=0;i<8;i++){float x=Range(-8f,8f);float z=-15+i*4+Range(-1.5f,1.5f);Sphere("Kristallsplitter",x,1.5f,z,Range(.6f,1.4f),Jitter(tint,.15f));Sphere("Kristallsplitter",x+Range(-1f,1f),.8f,z+Range(-1f,1f),Range(.3f,.7f),Jitter(tint,.2f));}
                    for(int i=0;i<5;i++){Cyl("Messsonde",Range(-10f,-6f),1.2f,-15+i*6+Range(-2f,2f),.3f,1.5f,Dim(Steel,.8f));Cyl("Messsonde",Range(6f,10f),1.2f,-15+i*6+Range(-2f,2f),.3f,1.5f,Dim(Steel,.8f));}
                    for(int i=0;i<3;i++){Box("Resonanzanker",Range(-12f,-4f),.5f,-15+i*8+Range(-2f,2f),1.5f,.4f,1.5f,Dim(Steel,.7f),Range(-10f,10f));Box("Resonanzanker",Range(4f,12f),.5f,-15+i*8+Range(-2f,2f),1.5f,.4f,1.5f,Dim(Steel,.7f),Range(-10f,10f));}
                    break;
                case "cable":
                    for(int i=0;i<5;i++){Box("Lastseilanker",0,4.1f,-14+i*7,1.4f,8.2f,1.2f,Steel);Box("Abgerissener Seilträger",0,7.8f,-14+i*7,4,.28f,.4f,Rust);}
                    for(int i=0;i<6;i++){Box("Seilrolle",-5.5f,2.5f,-14+i*5+Range(-1.5f,1.5f),.8f,.8f,.4f,Dim(Steel,.7f));Box("Seilrolle",5.5f,2.5f,-14+i*5+Range(-1.5f,1.5f),.8f,.8f,.4f,Dim(Steel,.7f));}
                    for(int i=0;i<4;i++){Cyl("Spannanker",Range(-8f,-5f),.6f,-14+i*7+Range(-2f,2f),.6f,.8f,Dim(Steel,.8f));Cyl("Spannanker",Range(5f,8f),.6f,-14+i*7+Range(-2f,2f),.6f,.8f,Dim(Steel,.8f));}
                    for(int i=0;i<3;i++){Box("Kabelende",Range(-3f,3f),1.2f,-14+i*9+Range(-2f,2f),1.2f,.3f,.6f,Dim(Rust,.6f),Range(-20f,20f));Box("Isolatorhülse",Range(-3f,3f),3.5f,-14+i*9+Range(-2f,2f),.5f,.8f,.5f,Dim(tint,.6f));}
                    break;
                case "lab":
                    for(int i=0;i<4;i++){Box("Messsockel",0,.5f,-12+i*8,2,1,1.7f,Steel);Cyl("Probenzylinder",0,1.5f,-12+i*8,.75f,.6f,tint);Box("Umgelegter Messarm",3,.8f,-12+i*8,3,.35f,.4f,Rust,-25);}
                    for(int i=0;i<5;i++){Box("Gerätegestell",-5.5f,1.2f,-12+i*6+Range(-1.5f,1.5f),1.5f,2.2f,1.2f,Dim(Steel,.7f));Box("Kabeltrommel",-5.5f,.6f,-12+i*6+Range(-1.5f,1.5f),.8f,.5f,.8f,Dim(Rust,.6f));}
                    for(int i=0;i<4;i++){Cyl("Sensorkopf",Range(-3f,3f),2.2f,-12+i*7+Range(-2f,2f),.4f,.5f,Dim(tint,.8f));Box("Messplatte",Range(-3f,3f),.8f,-12+i*7+Range(-2f,2f),1.2f,.15f,1.2f,Dim(Steel,.7f));}
                    for(int i=0;i<3;i++){Sphere("Probenbehälter",Range(-7f,-4f),.9f,-12+i*8+Range(-2f,2f),Range(.5f,.9f),Dim(new Color(.2f,.3f,.4f),.7f));Sphere("Probenbehälter",Range(4f,7f),.9f,-12+i*8+Range(-2f,2f),Range(.5f,.9f),Dim(new Color(.2f,.3f,.4f),.7f));}
                    break;
                case "rail":
                    for(int i=0;i<10;i++)Box("Schwelle",0,.1f,-15+i*3.3f,3.8f,.2f,.4f,Rust);
                    for(int i=-1;i<=1;i+=2)for(int j=0;j<7;j++)Box("Schienenrest",i*1.1f,.26f,-15+j*5,.18f,.18f,4.6f,Steel);
                    Box("Stillgelegter Wagen",0,1.6f,4,3.4f,2.7f,7.2f,Rust);
                    for(int i=0;i<6;i++){Box("Schotterhaufen",Range(-6f,-3f),.5f,-15+i*5+Range(-1.5f,1.5f),2f,.6f,2f,Dim(new Color(.25f,.25f,.25f),.8f));Box("Schotterhaufen",Range(3f,6f),.5f,-15+i*5+Range(-1.5f,1.5f),2f,.6f,2f,Dim(new Color(.25f,.25f,.25f),.8f));}
                    for(int i=0;i<4;i++){Cyl("Prellbock",0,1.2f,-15+i*7+Range(-2f,2f),.8f,1.2f,Dim(Steel,.8f));Box("Weichenhebel",Range(-4f,-2f),.7f,-15+i*7+Range(-2f,2f),.4f,.8f,.4f,Dim(Rust,.7f));Box("Weichenhebel",Range(2f,4f),.7f,-15+i*7+Range(-2f,2f),.4f,.8f,.4f,Dim(Rust,.7f));}
                    for(int i=0;i<3;i++){Box("Oberleitungsmast",-5.5f,4.5f,-15+i*10+Range(-2f,2f),.4f,8f,.4f,Dim(Steel,.7f));Box("Oberleitungsmast",5.5f,4.5f,-15+i*10+Range(-2f,2f),.4f,8f,.4f,Dim(Steel,.7f));}
                    break;
                case "slag":
                    for(int i=0;i<12;i++)Box("Schlackebrocken",(i%4-1.5f)*2.8f,.6f+i%3*.3f,-13+i*2.4f,2.8f,1.2f+i%3*.6f,2.5f,i%2==0?Rust:Steel,i*17);
                    for(int i=0;i<8;i++){Sphere("Schlackekugel",Range(-10f,10f),.8f,-13+i*3+Range(-1f,1f),Range(.7f,1.5f),Dim(i%2==0?Rust:Steel,.7f));Sphere("Schlackekugel",Range(-10f,10f),.4f,-13+i*3+Range(-1f,1f),Range(.3f,.7f),Dim(i%2==0?Rust:Steel,.6f));}
                    for(int i=0;i<5;i++){Box("Schlackenwand",Range(-12f,-6f),1.5f,-13+i*5+Range(-1.5f,1.5f),.5f,3f,4f,Dim(Rust,.6f),Range(-10f,10f));Box("Schlackenwand",Range(6f,12f),1.5f,-13+i*5+Range(-1.5f,1.5f),.5f,3f,4f,Dim(Steel,.6f),Range(-10f,10f));}
                    for(int i=0;i<4;i++){Cyl("Abflussrohr",Range(-4f,4f),.5f,-13+i*6+Range(-2f,2f),.6f,.4f,Dim(Steel,.7f));Box("Ventilrest",Range(-4f,4f),.9f,-13+i*6+Range(-2f,2f),.5f,.5f,.5f,Dim(Rust,.7f));}
                    break;
                case "wind":
                    for(int i=0;i<5;i++){Box("Windschutzpfosten",0,3,-14+i*7,.4f,6,.4f,Steel);Box("Lamellenfeld",0,3,-14+i*7,.2f,3.2f,5.1f,tint*.8f,8);}
                    for(int i=0;i<5;i++)Box("Lamellenabschluss",0,4.7f,-14+i*7,.4f,.18f,5.3f,Steel);
                    for(int i=0;i<6;i++){Box("Rotorblatt",Range(-8f,-4f),2.5f,-14+i*5+Range(-1.5f,1.5f),.15f,4f,1.5f,Dim(tint,.6f),Range(-30f,30f));Box("Rotorblatt",Range(4f,8f),2.5f,-14+i*5+Range(-1.5f,1.5f),.15f,4f,1.5f,Dim(tint,.6f),Range(-30f,30f));}
                    for(int i=0;i<4;i++){Cyl("Getriebegehäuse",Range(-6f,-3f),1.5f,-14+i*7+Range(-2f,2f),1.2f,1.5f,Dim(Steel,.8f));Cyl("Getriebegehäuse",Range(3f,6f),1.5f,-14+i*7+Range(-2f,2f),1.2f,1.5f,Dim(Steel,.8f));}
                    for(int i=0;i<3;i++){Box("Stabilisator",Range(-10f,-5f),.5f,-14+i*9+Range(-2f,2f),.3f,1.5f,.3f,Dim(Steel,.7f),Range(-15f,15f));Box("Stabilisator",Range(5f,10f),.5f,-14+i*9+Range(-2f,2f),.3f,1.5f,.3f,Dim(Steel,.7f),Range(-15f,15f));}
                    break;
                case "garden":
                    for(int i=0;i<6;i++){Box("Trockenes Hochbeet",0,.35f,-15+i*6,4,.65f,3.9f,Rust);for(int j=0;j<3;j++)Part(PrimitiveType.Sphere,"Wildwuchs",-1.3f+j*1.3f,.7f,-15+i*6,1.1f,1.3f,1.3f,new Color(.25f,.39f,.27f));}
                    for(int i=0;i<6;i++)Box("Bewässerungsleitung",2.3f,.22f,-15+i*6,.15f,.15f,5.5f,Steel);
                    for(int i=0;i<8;i++){Sphere("Stein",Range(-7f,-3f),.6f,-15+i*4+Range(-1.5f,1.5f),Range(.5f,1.2f),Dim(new Color(.2f,.2f,.18f),.9f));Sphere("Stein",Range(3f,7f),.6f,-15+i*4+Range(-1.5f,1.5f),Range(.5f,1.2f),Dim(new Color(.2f,.2f,.18f),.9f));}
                    for(int i=0;i<5;i++){Box("Rankgitter",-5.5f,1.5f,-15+i*6+Range(-1.5f,1.5f),.1f,3f,2.5f,Dim(Rust,.6f));Box("Rankgitter",5.5f,1.5f,-15+i*6+Range(-1.5f,1.5f),.1f,3f,2.5f,Dim(Rust,.6f));}
                    for(int i=0;i<4;i++)
                    {
                        Stump(Range(-9f,-5f),-15+i*7+Range(-2f,2f),.4f,1.2f,i*2,Dim(new Color(.25f,.18f,.12f),.8f));
                        Stump(Range(5f,9f),-15+i*7+Range(-2f,2f),.4f,1.2f,i*2+1,Dim(new Color(.25f,.18f,.12f),.8f));
                    }
                    break;
                case "core":
                    for(int i=0;i<6;i++){Cyl("Isolator",0,2.4f,-15+i*6,1.6f,2.4f,Steel);Cyl("Resonanzring",0,4.8f,-15+i*6,2.5f,.14f,tint);}
                    for(int i=0;i<5;i++){Box("Kühlrippe",Range(-5f,5f),1.5f,-15+i*6+Range(-1.5f,1.5f),3f,.15f,1.5f,Dim(Steel,.7f),Range(-10f,10f));Box("Leitblech",Range(-5f,5f),3.5f,-15+i*6+Range(-1.5f,1.5f),2.5f,.1f,2f,Dim(tint,.6f),Range(-10f,10f));}
                    for(int i=0;i<4;i++){Cyl("Kondensator",Range(-7f,-4f),1.2f,-15+i*7+Range(-2f,2f),.8f,1.8f,Dim(Steel,.8f));Cyl("Kondensator",Range(4f,7f),1.2f,-15+i*7+Range(-2f,2f),.8f,1.8f,Dim(Steel,.8f));}
                    for(int i=0;i<3;i++){Sphere("Energieknoten",Range(-3f,3f),4.5f,-15+i*8+Range(-2f,2f),Range(.6f,1.2f),Jitter(tint,.2f));Sphere("Energieknoten",Range(-3f,3f),5.5f,-15+i*8+Range(-2f,2f),Range(.4f,.8f),Jitter(tint,.25f));}
                    break;
                case "rescue":
                    for(int i=0;i<4;i++){Box("Rettungsbank",0,.8f,-10+i*6,2.5f,.3f,1.3f,Steel);Box("Notfallbehälter",3,.7f,-10+i*6,1.2f,1.4f,1.2f,tint);}
                    for(int i=0;i<5;i++){Box("Versorgungskiste",-4.5f,.6f,-10+i*5+Range(-1.5f,1.5f),1.5f,1f,1.5f,Dim(Steel,.7f));Box("Medizinbeutel",-4.5f,1.8f,-10+i*5+Range(-1.5f,1.5f),.6f,.4f,.4f,Dim(new Color(.8f,.2f,.2f),.8f));}
                    for(int i=0;i<4;i++){Cyl("Wassertank",4.5f,1.2f,-10+i*6+Range(-1.5f,1.5f),.7f,1.5f,Dim(tint,.7f));Box("Notfalldecke",4.5f,.5f,-10+i*6+Range(-1.5f,1.5f),1.2f,.1f,1.2f,Dim(new Color(.7f,.7f,.8f),.6f));}
                    for(int i=0;i<3;i++){Box("Signalfeuer",Range(-6f,6f),.5f,-10+i*8+Range(-2f,2f),.8f,.3f,.8f,Dim(Rust,.6f));Cyl("Leuchtrakete",Range(-6f,6f),1f,-10+i*8+Range(-2f,2f),.15f,.8f,Dim(tint,.8f));}
                    break;
            }
        }
    }
}
