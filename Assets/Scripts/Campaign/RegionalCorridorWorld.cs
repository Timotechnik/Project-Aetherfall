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
            switch(scene.Style)
            {
                case "embankment":
                    for(int i=0;i<7;i++){Box("Gebrochene Seemauer",0,1.3f,-15+i*5,1.8f,2.6f,4.7f,Rust);Cyl("Alter Poller",2,.8f,-15+i*5,.65f,.8f,Steel);}
                    for(int i=0;i<4;i++)Box("Mauerabdeckung",0,2.65f,-15+i*10,2.1f,.18f,4.5f,Steel);
                    break;
                case "pipe":
                    for(int i=0;i<7;i++){Box("Rohrsegment",0,1.2f,-15+i*5,1.1f,1.1f,4.7f,i%2==0?Rust:Steel);Box("Rohrfundament",0,.45f,-15+i*5,2,.9f,.8f,Steel);}
                    for(int i=-1;i<=1;i+=2)Cyl("Blindventil",0,2.05f,i*10,.7f,.17f,tint);break;
                case "boats":
                    for(int i=0;i<3;i++){Box("Gekenterter Kahn",i*4-4,1,-9+i*9,2.4f,1.6f,7.2f,Rust,18+i*9);Box("Rumpfstrebe",i*4-4,2,-9+i*9,1.6f,.2f,6,Steel,18+i*9);}
                    for(int i=0;i<3;i++)Box("Kahnplanke",i*4-4,.35f,-9+i*9,2.6f,.15f,1.2f,Steel);
                    break;
                case "supply":
                    for(int i=0;i<5;i++){Box("Verwitterte Transportkiste",-2,.6f,-10+i*5,2,1.2f,1.8f,Steel);Box("Versorgungsmarke",-2,.85f,-9+i*5,.8f,.3f,.04f,tint);}
                    Box("Wetterschutzträger",2,3,0,.7f,6,.7f,Rust);Box("Wetterschutzdach",0,5.8f,0,7,.35f,8,tint*.75f);break;
                case "crystal":
                    for(int i=0;i<11;i++){float x=(i%3-1)*3.2f;Box("Resonanzader",x,2.4f+i%4,-15+i*3,1.2f,4.8f+i%4*2,1.6f,tint*(.8f+i%3*.16f),(i%5-2)*13);if(i%2==0)Cyl("Alter Messpfosten",5,.7f,-15+i*3,.25f,.7f,Steel);}
                    for(int i=0;i<4;i++)Box("Messmarkierung",5,.12f,-12+i*8,.6f,.12f,.6f,Steel);
                    break;
                case "cable":
                    for(int i=0;i<5;i++){Box("Lastseilanker",0,4.1f,-14+i*7,1.4f,8.2f,1.2f,Steel);Box("Abgerissener Seilträger",0,7.8f,-14+i*7,4,.28f,.4f,Rust);}
                    break;
                case "lab":
                    for(int i=0;i<4;i++){Box("Messsockel",0,.5f,-12+i*8,2,1,1.7f,Steel);Cyl("Probenzylinder",0,1.5f,-12+i*8,.75f,.6f,tint);Box("Umgelegter Messarm",3,.8f,-12+i*8,3,.35f,.4f,Rust,-25);}
                    break;
                case "rail":
                    for(int i=0;i<10;i++)Box("Schwelle",0,.1f,-15+i*3.3f,3.8f,.2f,.4f,Rust);
                    for(int i=-1;i<=1;i+=2)for(int j=0;j<7;j++)Box("Schienenrest",i*1.1f,.26f,-15+j*5,.18f,.18f,4.6f,Steel);
                    Box("Stillgelegter Wagen",0,1.6f,4,3.4f,2.7f,7.2f,Rust);break;
                case "slag":
                    for(int i=0;i<12;i++)Box("Schlackebrocken",(i%4-1.5f)*2.8f,.6f+i%3*.3f,-13+i*2.4f,2.8f,1.2f+i%3*.6f,2.5f,i%2==0?Rust:Steel,i*17);
                    break;
                case "wind":
                    for(int i=0;i<5;i++){Box("Windschutzpfosten",0,3,-14+i*7,.4f,6,.4f,Steel);Box("Lamellenfeld",0,3,-14+i*7,.2f,3.2f,5.1f,tint*.8f,8);}
                    for(int i=0;i<5;i++)Box("Lamellenabschluss",0,4.7f,-14+i*7,.4f,.18f,5.3f,Steel);
                    break;
                case "garden":
                    for(int i=0;i<6;i++){Box("Trockenes Hochbeet",0,.35f,-15+i*6,4,.65f,3.9f,Rust);for(int j=0;j<3;j++)Part(PrimitiveType.Sphere,"Wildwuchs",-1.3f+j*1.3f,.7f,-15+i*6,1.1f,1.3f,1.3f,new Color(.25f,.39f,.27f));}
                    for(int i=0;i<6;i++)Box("Bewässerungsleitung",2.3f,.22f,-15+i*6,.15f,.15f,5.5f,Steel);
                    break;
                case "core":
                    for(int i=0;i<6;i++){Cyl("Isolator",0,2.4f,-15+i*6,1.6f,2.4f,Steel);Cyl("Resonanzring",0,4.8f,-15+i*6,2.5f,.14f,tint);}
                    break;
                case "rescue":
                    for(int i=0;i<4;i++){Box("Rettungsbank",0,.8f,-10+i*6,2.5f,.3f,1.3f,Steel);Box("Notfallbehälter",3,.7f,-10+i*6,1.2f,1.4f,1.2f,tint);}
                    break;
            }
        }
    }
}
