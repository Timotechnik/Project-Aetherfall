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
                if(s.Root)s.Root.SetActive(!player||(s.Position-player.transform.position).sqrMagnitude<520f*520f);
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
                item.transform.rotation=root.transform.rotation*Quaternion.Euler(0,0,roll);
                item.transform.SetParent(root.transform,true);
                item.GetComponent<Collider>().enabled=false;
            }
            void Box(string n,float x,float y,float z,float w,float h,float d,Color c,float roll=0)=>Part(PrimitiveType.Cube,n,x,y,z,w,h,d,c,roll);
            void Cyl(string n,float x,float y,float z,float w,float h,Color c)=>Part(PrimitiveType.Cylinder,n,x,y,z,w,h,w,c);
            void Sphere(string n,float x,float y,float z,float r,Color c)=>Part(PrimitiveType.Sphere,n,x,y,z,r,r,r,c);
            void Quad(string n,float x,float y,float z,float w,float h,Color c,float pitch=0)=>Part(PrimitiveType.Quad,n,x,y,z,w,h,.05f,c,pitch);
            Color Dim(Color c,float m)=>new Color(c.r*m,c.g*m,c.b*m,c.a);
            Color Jitter(Color c,float a)=>new Color(Mathf.Clamp01(c.r+UnityEngine.Random.Range(-a,a)),Mathf.Clamp01(c.g+UnityEngine.Random.Range(-a,a)),Mathf.Clamp01(c.b+UnityEngine.Random.Range(-a,a)),c.a);
            switch(scene.Style)
            {
                case "embankment":
                    for(int i=0;i<7;i++){Box("Gebrochene Seemauer",0,1.3f,-15+i*5,1.8f,2.6f,4.7f,Rust);Cyl("Alter Poller",2,.8f,-15+i*5,.65f,.8f,Steel);}
                    for(int i=0;i<6;i++){Box("Schwemmholz",UnityEngine.Random.Range(-8f,-4f),.5f,-15+i*5+UnityEngine.Random.Range(-1f,1f),1.2f,.4f,2f,Dim(Rust,.6f),UnityEngine.Random.Range(-15f,15f));Box("Treibgut",UnityEngine.Random.Range(4f,8f),.5f,-15+i*5+UnityEngine.Random.Range(-1f,1f),.8f,.3f,1.5f,Dim(Steel,.5f),UnityEngine.Random.Range(-15f,15f));}
                    for(int i=0;i<4;i++){Cyl("Verrosteter Anker",UnityEngine.Random.Range(-10f,-6f),.6f,-15+i*7+UnityEngine.Random.Range(-2f,2f),.7f,.5f,Dim(Steel,.7f));Cyl("Kettenrest",UnityEngine.Random.Range(6f,10f),.6f,-15+i*7+UnityEngine.Random.Range(-2f,2f),.3f,.4f,Dim(Steel,.6f));}
                    for(int i=0;i<3;i++){Sphere("Findling",UnityEngine.Random.Range(-12f,-4f),1.2f,-15+i*8+UnityEngine.Random.Range(-1f,1f),UnityEngine.Random.Range(1.5f,2.5f),Dim(new Color(.2f,.2f,.2f),.9f));Sphere("Findling",UnityEngine.Random.Range(4f,12f),1.2f,-15+i*8+UnityEngine.Random.Range(-1f,1f),UnityEngine.Random.Range(1.5f,2.5f),Dim(new Color(.2f,.2f,.2f),.9f));}
                    break;
                case "pipe":
                    for(int i=0;i<7;i++){Box("Rohrsegment",0,1.2f,-15+i*5,1.1f,1.1f,4.7f,i%2==0?Rust:Steel);Box("Rohrfundament",0,.45f,-15+i*5,2,.9f,.8f,Steel);}
                    for(int i=-1;i<=1;i+=2)Cyl("Blindventil",0,2.05f,i*10,.7f,.17f,tint);
                    for(int i=0;i<5;i++){Box("Stützstrebe",-3.5f,1.5f,-15+i*6+UnityEngine.Random.Range(-1f,1f),.3f,2.5f,.3f,Dim(Steel,.8f),UnityEngine.Random.Range(-10f,10f));Box("Stützstrebe",3.5f,1.5f,-15+i*6+UnityEngine.Random.Range(-1f,1f),.3f,2.5f,.3f,Dim(Steel,.8f),UnityEngine.Random.Range(-10f,10f));}
                    for(int i=0;i<4;i++){Cyl("Druckmesser",0,2.5f,-15+i*7+UnityEngine.Random.Range(-1.5f,1.5f),.4f,.3f,Dim(tint,.7f));Box("Wartungsklappe",0,1.8f,-15+i*7+UnityEngine.Random.Range(-1.5f,1.5f),.8f,.4f,.1f,Dim(Rust,.6f));}
                    for(int i=0;i<3;i++){Sphere("Schlackenhaufen",UnityEngine.Random.Range(-6f,-3f),.8f,-15+i*8+UnityEngine.Random.Range(-2f,2f),UnityEngine.Random.Range(.8f,1.5f),Dim(Rust,.7f));Sphere("Schlackenhaufen",UnityEngine.Random.Range(3f,6f),.8f,-15+i*8+UnityEngine.Random.Range(-2f,2f),UnityEngine.Random.Range(.8f,1.5f),Dim(Rust,.7f));}
                    break;
                case "boats":
                    for(int i=0;i<3;i++){Box("Gekenterter Kahn",i*4-4,1,-9+i*9,2.4f,1.6f,7.2f,Rust,18+i*9);Box("Rumpfstrebe",i*4-4,2,-9+i*9,1.6f,.2f,6,Steel,18+i*9);}
                    for(int i=0;i<4;i++){Box("Zerborstene Ladung",i*4-4+UnityEngine.Random.Range(-1.5f,1.5f),.6f,-9+i*9+UnityEngine.Random.Range(-3f,3f),1.2f,.8f,1.2f,Dim(Rust,.6f),UnityEngine.Random.Range(-20f,20f));Cyl("Fass",i*4-4+UnityEngine.Random.Range(-2f,2f),.7f,-9+i*9+UnityEngine.Random.Range(-3f,3f),.5f,.8f,Dim(Steel,.6f));}
                    for(int i=0;i<3;i++){Box("Maststummel",i*4-4+UnityEngine.Random.Range(-1f,1f),2.5f,-9+i*9+UnityEngine.Random.Range(-2f,2f),.3f,3f,.3f,Dim(Rust,.7f));Box("Segelrest",i*4-4+UnityEngine.Random.Range(-1f,1f),3.5f,-9+i*9+UnityEngine.Random.Range(-2f,2f),2.5f,.1f,3f,Dim(new Color(.3f,.25f,.2f),.5f),UnityEngine.Random.Range(-15f,15f));}
                    for(int i=0;i<2;i++){Sphere("Ankerstein",UnityEngine.Random.Range(-8f,-4f),.8f,-9+i*14+UnityEngine.Random.Range(-2f,2f),UnityEngine.Random.Range(1.2f,2f),Dim(new Color(.15f,.15f,.15f),.9f));Sphere("Ankerstein",UnityEngine.Random.Range(4f,8f),.8f,-9+i*14+UnityEngine.Random.Range(-2f,2f),UnityEngine.Random.Range(1.2f,2f),Dim(new Color(.15f,.15f,.15f),.9f));}
                    break;
                case "supply":
                    for(int i=0;i<5;i++){Box("Verwitterte Transportkiste",-2,.6f,-10+i*5,2,1.2f,1.8f,Steel);Box("Versorgungsmarke",-2,.85f,-9+i*5,.8f,.3f,.04f,tint);}
                    Box("Wetterschutzträger",2,3,0,.7f,6,.7f,Rust);Box("Wetterschutzdach",0,5.8f,0,7,.35f,8,tint*.75f);
                    for(int i=0;i<4;i++){Box("Palette",-5.5f,.5f,-10+i*6+UnityEngine.Random.Range(-1f,1f),1.8f,.4f,1.8f,Dim(Rust,.6f));Box("Plane",-5.5f,1.1f,-10+i*6+UnityEngine.Random.Range(-1f,1f),2f,.1f,2f,Dim(new Color(.2f,.15f,.1f),.7f));}
                    for(int i=0;i<3;i++){Cyl("Kanister",-7,.7f,-10+i*8+UnityEngine.Random.Range(-1.5f,1.5f),.3f,.6f,Dim(Steel,.7f));Cyl("Ölfass",7,.7f,-10+i*8+UnityEngine.Random.Range(-1.5f,1.5f),.55f,.9f,Dim(Rust,.7f));}
                    for(int i=0;i<2;i++){Box("Gerüststrebe",-4,3.5f,-10+i*12+UnityEngine.Random.Range(-2f,2f),.2f,4f,.2f,Dim(Steel,.6f),UnityEngine.Random.Range(-15f,15f));Box("Gerüststrebe",4,3.5f,-10+i*12+UnityEngine.Random.Range(-2f,2f),.2f,4f,.2f,Dim(Steel,.6f),UnityEngine.Random.Range(-15f,15f));}
                    break;
                case "crystal":
                    for(int i=0;i<11;i++){float x=(i%3-1)*3.2f;Box("Resonanzader",x,2.4f+i%4,-15+i*3,1.2f,4.8f+i%4*2,1.6f,tint*(.8f+i%3*.16f),(i%5-2)*13);if(i%2==0)Cyl("Alter Messpfosten",5,.7f,-15+i*3,.25f,.7f,Steel);}
                    for(int i=0;i<8;i++){float x=UnityEngine.Random.Range(-8f,8f);float z=-15+i*4+UnityEngine.Random.Range(-1.5f,1.5f);Sphere("Kristallsplitter",x,1.5f,z,UnityEngine.Random.Range(.6f,1.4f),Jitter(tint,.15f));Sphere("Kristallsplitter",x+UnityEngine.Random.Range(-1f,1f),.8f,z+UnityEngine.Random.Range(-1f,1f),UnityEngine.Random.Range(.3f,.7f),Jitter(tint,.2f));}
                    for(int i=0;i<5;i++){Cyl("Messsonde",UnityEngine.Random.Range(-10f,-6f),1.2f,-15+i*6+UnityEngine.Random.Range(-2f,2f),.3f,1.5f,Dim(Steel,.8f));Cyl("Messsonde",UnityEngine.Random.Range(6f,10f),1.2f,-15+i*6+UnityEngine.Random.Range(-2f,2f),.3f,1.5f,Dim(Steel,.8f));}
                    for(int i=0;i<3;i++){Box("Resonanzanker",UnityEngine.Random.Range(-12f,-4f),.5f,-15+i*8+UnityEngine.Random.Range(-2f,2f),1.5f,.4f,1.5f,Dim(Steel,.7f),UnityEngine.Random.Range(-10f,10f));Box("Resonanzanker",UnityEngine.Random.Range(4f,12f),.5f,-15+i*8+UnityEngine.Random.Range(-2f,2f),1.5f,.4f,1.5f,Dim(Steel,.7f),UnityEngine.Random.Range(-10f,10f));}
                    break;
                case "cable":
                    for(int i=0;i<5;i++){Box("Lastseilanker",0,4.1f,-14+i*7,1.4f,8.2f,1.2f,Steel);Box("Abgerissener Seilträger",0,7.8f,-14+i*7,4,.28f,.4f,Rust);}
                    for(int i=0;i<6;i++){Box("Seilrolle",-5.5f,2.5f,-14+i*5+UnityEngine.Random.Range(-1.5f,1.5f),.8f,.8f,.4f,Dim(Steel,.7f));Box("Seilrolle",5.5f,2.5f,-14+i*5+UnityEngine.Random.Range(-1.5f,1.5f),.8f,.8f,.4f,Dim(Steel,.7f));}
                    for(int i=0;i<4;i++){Cyl("Spannanker",UnityEngine.Random.Range(-8f,-5f),.6f,-14+i*7+UnityEngine.Random.Range(-2f,2f),.6f,.8f,Dim(Steel,.8f));Cyl("Spannanker",UnityEngine.Random.Range(5f,8f),.6f,-14+i*7+UnityEngine.Random.Range(-2f,2f),.6f,.8f,Dim(Steel,.8f));}
                    for(int i=0;i<3;i++){Box("Kabelende",UnityEngine.Random.Range(-3f,3f),1.2f,-14+i*9+UnityEngine.Random.Range(-2f,2f),1.2f,.3f,.6f,Dim(Rust,.6f),UnityEngine.Random.Range(-20f,20f));Box("Isolatorhülse",UnityEngine.Random.Range(-3f,3f),3.5f,-14+i*9+UnityEngine.Random.Range(-2f,2f),.5f,.8f,.5f,Dim(tint,.6f));}
                    break;
                case "lab":
                    for(int i=0;i<4;i++){Box("Messsockel",0,.5f,-12+i*8,2,1,1.7f,Steel);Cyl("Probenzylinder",0,1.5f,-12+i*8,.75f,.6f,tint);Box("Umgelegter Messarm",3,.8f,-12+i*8,3,.35f,.4f,Rust,-25);}
                    for(int i=0;i<5;i++){Box("Gerätegestell",-5.5f,1.2f,-12+i*6+UnityEngine.Random.Range(-1.5f,1.5f),1.5f,2.2f,1.2f,Dim(Steel,.7f));Box("Kabeltrommel",-5.5f,.6f,-12+i*6+UnityEngine.Random.Range(-1.5f,1.5f),.8f,.5f,.8f,Dim(Rust,.6f));}
                    for(int i=0;i<4;i++){Cyl("Sensorkopf",UnityEngine.Random.Range(-3f,3f),2.2f,-12+i*7+UnityEngine.Random.Range(-2f,2f),.4f,.5f,Dim(tint,.8f));Box("Messplatte",UnityEngine.Random.Range(-3f,3f),.8f,-12+i*7+UnityEngine.Random.Range(-2f,2f),1.2f,.15f,1.2f,Dim(Steel,.7f));}
                    for(int i=0;i<3;i++){Sphere("Probenbehälter",UnityEngine.Random.Range(-7f,-4f),.9f,-12+i*8+UnityEngine.Random.Range(-2f,2f),UnityEngine.Random.Range(.5f,.9f),Dim(new Color(.2f,.3f,.4f),.7f));Sphere("Probenbehälter",UnityEngine.Random.Range(4f,7f),.9f,-12+i*8+UnityEngine.Random.Range(-2f,2f),UnityEngine.Random.Range(.5f,.9f),Dim(new Color(.2f,.3f,.4f),.7f));}
                    break;
                case "rail":
                    for(int i=0;i<10;i++)Box("Schwelle",0,.1f,-15+i*3.3f,3.8f,.2f,.4f,Rust);
                    for(int i=-1;i<=1;i+=2)for(int j=0;j<7;j++)Box("Schienenrest",i*1.1f,.26f,-15+j*5,.18f,.18f,4.6f,Steel);
                    Box("Stillgelegter Wagen",0,1.6f,4,3.4f,2.7f,7.2f,Rust);
                    for(int i=0;i<6;i++){Box("Schotterhaufen",UnityEngine.Random.Range(-6f,-3f),.5f,-15+i*5+UnityEngine.Random.Range(-1.5f,1.5f),2f,.6f,2f,Dim(new Color(.25f,.25f,.25f),.8f));Box("Schotterhaufen",UnityEngine.Random.Range(3f,6f),.5f,-15+i*5+UnityEngine.Random.Range(-1.5f,1.5f),2f,.6f,2f,Dim(new Color(.25f,.25f,.25f),.8f));}
                    for(int i=0;i<4;i++){Cyl("Prellbock",0,1.2f,-15+i*7+UnityEngine.Random.Range(-2f,2f),.8f,1.2f,Dim(Steel,.8f));Box("Weichenhebel",UnityEngine.Random.Range(-4f,-2f),.7f,-15+i*7+UnityEngine.Random.Range(-2f,2f),.4f,.8f,.4f,Dim(Rust,.7f));Box("Weichenhebel",UnityEngine.Random.Range(2f,4f),.7f,-15+i*7+UnityEngine.Random.Range(-2f,2f),.4f,.8f,.4f,Dim(Rust,.7f));}
                    for(int i=0;i<3;i++){Box("Oberleitungsmast",-5.5f,4.5f,-15+i*10+UnityEngine.Random.Range(-2f,2f),.4f,8f,.4f,Dim(Steel,.7f));Box("Oberleitungsmast",5.5f,4.5f,-15+i*10+UnityEngine.Random.Range(-2f,2f),.4f,8f,.4f,Dim(Steel,.7f));}
                    break;
                case "slag":
                    for(int i=0;i<12;i++)Box("Schlackebrocken",(i%4-1.5f)*2.8f,.6f+i%3*.3f,-13+i*2.4f,2.8f,1.2f+i%3*.6f,2.5f,i%2==0?Rust:Steel,i*17);
                    for(int i=0;i<8;i++){Sphere("Schlackekugel",UnityEngine.Random.Range(-10f,10f),.8f,-13+i*3+UnityEngine.Random.Range(-1f,1f),UnityEngine.Random.Range(.7f,1.5f),Dim(i%2==0?Rust:Steel,.7f));Sphere("Schlackekugel",UnityEngine.Random.Range(-10f,10f),.4f,-13+i*3+UnityEngine.Random.Range(-1f,1f),UnityEngine.Random.Range(.3f,.7f),Dim(i%2==0?Rust:Steel,.6f));}
                    for(int i=0;i<5;i++){Box("Schlackenwand",UnityEngine.Random.Range(-12f,-6f),1.5f,-13+i*5+UnityEngine.Random.Range(-1.5f,1.5f),.5f,3f,4f,Dim(Rust,.6f),UnityEngine.Random.Range(-10f,10f));Box("Schlackenwand",UnityEngine.Random.Range(6f,12f),1.5f,-13+i*5+UnityEngine.Random.Range(-1.5f,1.5f),.5f,3f,4f,Dim(Steel,.6f),UnityEngine.Random.Range(-10f,10f));}
                    for(int i=0;i<4;i++){Cyl("Abflussrohr",UnityEngine.Random.Range(-4f,4f),.5f,-13+i*6+UnityEngine.Random.Range(-2f,2f),.6f,.4f,Dim(Steel,.7f));Box("Ventilrest",UnityEngine.Random.Range(-4f,4f),.9f,-13+i*6+UnityEngine.Random.Range(-2f,2f),.5f,.5f,.5f,Dim(Rust,.7f));}
                    break;
                case "wind":
                    for(int i=0;i<5;i++){Box("Windschutzpfosten",0,3,-14+i*7,.4f,6,.4f,Steel);Box("Lamellenfeld",0,3,-14+i*7,.2f,3.2f,5.1f,tint*.8f,8);}
                    for(int i=0;i<6;i++){Box("Rotorblatt",UnityEngine.Random.Range(-8f,-4f),2.5f,-14+i*5+UnityEngine.Random.Range(-1.5f,1.5f),.15f,4f,1.5f,Dim(tint,.6f),UnityEngine.Random.Range(-30f,30f));Box("Rotorblatt",UnityEngine.Random.Range(4f,8f),2.5f,-14+i*5+UnityEngine.Random.Range(-1.5f,1.5f),.15f,4f,1.5f,Dim(tint,.6f),UnityEngine.Random.Range(-30f,30f));}
                    for(int i=0;i<4;i++){Cyl("Getriebegehäuse",UnityEngine.Random.Range(-6f,-3f),1.5f,-14+i*7+UnityEngine.Random.Range(-2f,2f),1.2f,1.5f,Dim(Steel,.8f));Cyl("Getriebegehäuse",UnityEngine.Random.Range(3f,6f),1.5f,-14+i*7+UnityEngine.Random.Range(-2f,2f),1.2f,1.5f,Dim(Steel,.8f));}
                    for(int i=0;i<3;i++){Box("Stabilisator",UnityEngine.Random.Range(-10f,-5f),.5f,-14+i*9+UnityEngine.Random.Range(-2f,2f),.3f,1.5f,.3f,Dim(Steel,.7f),UnityEngine.Random.Range(-15f,15f));Box("Stabilisator",UnityEngine.Random.Range(5f,10f),.5f,-14+i*9+UnityEngine.Random.Range(-2f,2f),.3f,1.5f,.3f,Dim(Steel,.7f),UnityEngine.Random.Range(-15f,15f));}
                    break;
                case "garden":
                    for(int i=0;i<6;i++){Box("Trockenes Hochbeet",0,.35f,-15+i*6,4,.65f,3.9f,Rust);for(int j=0;j<3;j++)Part(PrimitiveType.Sphere,"Wildwuchs",-1.3f+j*1.3f,.7f,-15+i*6,1.1f,1.3f,1.3f,new Color(.25f,.39f,.27f));}
                    for(int i=0;i<8;i++){Sphere("Stein",UnityEngine.Random.Range(-7f,-3f),.6f,-15+i*4+UnityEngine.Random.Range(-1.5f,1.5f),UnityEngine.Random.Range(.5f,1.2f),Dim(new Color(.2f,.2f,.18f),.9f));Sphere("Stein",UnityEngine.Random.Range(3f,7f),.6f,-15+i*4+UnityEngine.Random.Range(-1.5f,1.5f),UnityEngine.Random.Range(.5f,1.2f),Dim(new Color(.2f,.2f,.18f),.9f));}
                    for(int i=0;i<5;i++){Box("Rankgitter",-5.5f,1.5f,-15+i*6+UnityEngine.Random.Range(-1.5f,1.5f),.1f,3f,2.5f,Dim(Rust,.6f));Box("Rankgitter",5.5f,1.5f,-15+i*6+UnityEngine.Random.Range(-1.5f,1.5f),.1f,3f,2.5f,Dim(Rust,.6f));}
                    for(int i=0;i<4;i++){Cyl("Baumstumpf",UnityEngine.Random.Range(-9f,-5f),1f,-15+i*7+UnityEngine.Random.Range(-2f,2f),.8f,1.2f,Dim(new Color(.25f,.18f,.12f),.8f));Cyl("Baumstumpf",UnityEngine.Random.Range(5f,9f),1f,-15+i*7+UnityEngine.Random.Range(-2f,2f),.8f,1.2f,Dim(new Color(.25f,.18f,.12f),.8f));}
                    break;
                case "core":
                    for(int i=0;i<6;i++){Cyl("Isolator",0,2.4f,-15+i*6,1.6f,2.4f,Steel);Cyl("Resonanzring",0,4.8f,-15+i*6,2.5f,.14f,tint);}
                    for(int i=0;i<5;i++){Box("Kühlrippe",UnityEngine.Random.Range(-5f,5f),1.5f,-15+i*6+UnityEngine.Random.Range(-1.5f,1.5f),3f,.15f,1.5f,Dim(Steel,.7f),UnityEngine.Random.Range(-10f,10f));Box("Leitblech",UnityEngine.Random.Range(-5f,5f),3.5f,-15+i*6+UnityEngine.Random.Range(-1.5f,1.5f),2.5f,.1f,2f,Dim(tint,.6f),UnityEngine.Random.Range(-10f,10f));}
                    for(int i=0;i<4;i++){Cyl("Kondensator",UnityEngine.Random.Range(-7f,-4f),1.2f,-15+i*7+UnityEngine.Random.Range(-2f,2f),.8f,1.8f,Dim(Steel,.8f));Cyl("Kondensator",UnityEngine.Random.Range(4f,7f),1.2f,-15+i*7+UnityEngine.Random.Range(-2f,2f),.8f,1.8f,Dim(Steel,.8f));}
                    for(int i=0;i<3;i++){Sphere("Energieknoten",UnityEngine.Random.Range(-3f,3f),4.5f,-15+i*8+UnityEngine.Random.Range(-2f,2f),UnityEngine.Random.Range(.6f,1.2f),Jitter(tint,.2f));Sphere("Energieknoten",UnityEngine.Random.Range(-3f,3f),5.5f,-15+i*8+UnityEngine.Random.Range(-2f,2f),UnityEngine.Random.Range(.4f,.8f),Jitter(tint,.25f));}
                    break;
                case "rescue":
                    for(int i=0;i<4;i++){Box("Rettungsbank",0,.8f,-10+i*6,2.5f,.3f,1.3f,Steel);Box("Notfallbehälter",3,.7f,-10+i*6,1.2f,1.4f,1.2f,tint);}
                    for(int i=0;i<5;i++){Box("Versorgungskiste",-4.5f,.6f,-10+i*5+UnityEngine.Random.Range(-1.5f,1.5f),1.5f,1f,1.5f,Dim(Steel,.7f));Box("Medizinbeutel",-4.5f,1.8f,-10+i*5+UnityEngine.Random.Range(-1.5f,1.5f),.6f,.4f,.4f,Dim(new Color(.8f,.2f,.2f),.8f));}
                    for(int i=0;i<4;i++){Cyl("Wassertank",4.5f,1.2f,-10+i*6+UnityEngine.Random.Range(-1.5f,1.5f),.7f,1.5f,Dim(tint,.7f));Box("Notfalldecke",4.5f,.5f,-10+i*6+UnityEngine.Random.Range(-1.5f,1.5f),1.2f,.1f,1.2f,Dim(new Color(.7f,.7f,.8f),.6f));}
                    for(int i=0;i<3;i++){Box("Signalfeuer",UnityEngine.Random.Range(-6f,6f),.5f,-10+i*8+UnityEngine.Random.Range(-2f,2f),.8f,.3f,.8f,Dim(Rust,.6f));Cyl("Leuchtrakete",UnityEngine.Random.Range(-6f,6f),1f,-10+i*8+UnityEngine.Random.Range(-2f,2f),.15f,.8f,Dim(tint,.8f));}
                    break;
            }
        }
    }
}
