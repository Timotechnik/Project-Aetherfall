using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.UI;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class EnvironmentStoryWorld : MonoBehaviour
    {
        internal sealed class Story
        {
            internal CampaignSite Site;
            internal Vector3 Position;
            internal string Id, Style, Mission, Title, Before, After;
            internal GameObject Root, BeforeMarker, AfterMarker;
            internal bool Restored;
        }
        internal static EnvironmentStoryWorld Instance { get; private set; }
        internal IReadOnlyList<Story> Stories { get; private set; }
        internal Story Nearby { get; private set; }
        private CampaignDirector director;
        private float refreshAt;
        private static readonly Color Steel=new Color(.27f,.30f,.32f);
        private static readonly Color Rust=new Color(.52f,.29f,.19f);
        private static readonly Color Paper=new Color(.77f,.73f,.57f);
        private static readonly Color Amber=new Color(.95f,.48f,.15f);
        private static readonly Color Civil=new Color(.28f,.8f,.59f);

        internal static IReadOnlyList<Story> Load(CampaignCatalog catalog)
        {
            var asset=Resources.Load<TextAsset>("EnvironmentStories");
            if(!asset)throw new FormatException("Umweltgeschichten fehlen.");
            var styles=new HashSet<string>{"wreck","water","radio","market","signal","rescue","gate","supply","crystal","lab","rail","labor","archive","garden","civic","core"};
            var list=new List<Story>();
            foreach(string line in asset.text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(line))continue;
                var f=line.Trim().Split('|');
                if(f.Length!=11||f[0]!="E"||f.Any(string.IsNullOrWhiteSpace)||!styles.Contains(f[6]))
                    throw new FormatException("Ungültige Umweltgeschichte: "+line);
                int chapter=int.Parse(f[1],CultureInfo.InvariantCulture);
                var site=catalog.Sites.Single(s=>s.Chapter==chapter&&s.Name==f[3]);
                if(!catalog.ById.TryGetValue(f[7],out var mission)||mission.Chapter!=chapter)
                    throw new FormatException("Unpassende Ortsmission "+f[7]);
                var p=new Vector3(float.Parse(f[4],CultureInfo.InvariantCulture),1.1f,float.Parse(f[5],CultureInfo.InvariantCulture));
                if(!CampaignTerrain.IsInside(p)||Vector3.Distance(p,site.Position)>105f||
                    list.Any(e=>e.Site==site||Vector3.Distance(e.Position,p)<18f))
                    throw new FormatException("Ungeeigneter Umweltort "+site.Name);
                list.Add(new Story{Id=f[1]+"/"+f[2],Site=site,Position=p,Style=f[6],Mission=f[7],Title=f[8],Before=f[9],After=f[10]});
            }
            if(list.Count!=catalog.Sites.Count)throw new FormatException("Nicht jeder Schauplatz besitzt eine Umweltgeschichte.");
            return list;
        }
        internal void Initialize(CampaignDirector owner)
        {
            Instance=this;director=owner;Stories=Load(owner.Catalog);
            Physics.SyncTransforms();
            foreach(var story in Stories)
            {
                if(!Physics.Raycast(story.Position+Vector3.up*60f,Vector3.down,out RaycastHit hit,65f,~0,QueryTriggerInteraction.Ignore))
                    throw new InvalidOperationException("Umweltort ohne Boden "+story.Site.Name);
                story.Position=hit.point;
                Build(story);
            }
            Refresh();
        }
        internal Story ForSite(CampaignSite site)=>Stories.FirstOrDefault(s=>s.Site==site);
        internal string CurrentText(Story s)=>director.IsMissionComplete(s.Mission)?s.After:s.Before;
        internal bool IsResolved(Story s)=>director.IsMissionComplete(s.Mission);
        internal bool Discovered(Story s)=>GameManager.Instance.CurrentSave.environmentStoryIds.Contains(s.Id);
        internal int DiscoveredCount=>Stories.Count(Discovered);
        private void Refresh()
        {
            foreach(var s in Stories)
            {
                bool restored=IsResolved(s);
                s.Restored=restored;
                if(s.BeforeMarker.activeSelf==restored)s.BeforeMarker.SetActive(!restored);
                if(s.AfterMarker.activeSelf!=restored)s.AfterMarker.SetActive(restored);
                var player=PlayerController.Instance;
                float radius=WorldRenderRange.DetailRadius+(s.Root.activeSelf?25f:0f);
                bool visible=!player||(s.Position-player.transform.position).sqrMagnitude<radius*radius;
                if(s.Root.activeSelf!=visible)s.Root.SetActive(visible);
            }
            refreshAt=Time.unscaledTime+1f;
        }
        private void Update()
        {
            if(Time.unscaledTime>=refreshAt)Refresh();
            Nearby=null;
            var player=PlayerController.Instance;
            if(!player||player.IsInVehicle||player.currentHealth<=0||!GameManager.Instance.HasStarted||Time.timeScale==0||CampaignConversation.ConsumesInput)return;
            float best=9f*9f;
            foreach(var s in Stories)
            {
                float d=(player.transform.position-s.Position).sqrMagnitude;
                if(d<best){best=d;Nearby=s;}
            }
            if(Nearby!=null&&best<5.5f*5.5f&&!Discovered(Nearby))
            {
                GameManager.Instance.CurrentSave.environmentStoryIds.Add(Nearby.Id);
                GameManager.Instance.SaveProgress();
            }
        }
        private void OnDestroy(){if(Instance==this)Instance=null;}

        private void Build(Story story)
        {
            var root=new GameObject("Umweltgeschichte – "+story.Title);
            root.transform.SetParent(transform,false);
            root.transform.position=story.Position;
            var forward=story.Site.Position-story.Position;forward.y=0;
            if(forward.sqrMagnitude>.1f)root.transform.rotation=Quaternion.LookRotation(forward);
            story.Root=root;
            Color region=WorldAtlas.Palette[story.Site.Chapter-1];
            GameObject Part(Transform parent,PrimitiveType shape,string name,Vector3 at,Vector3 size,Color color,float roll=0)
            {
                var obj=WorldGenerator.Primitive(shape,name,root.transform.TransformPoint(at),size,color);
                if(name=="Unruhige Glasader")
                {
                    obj.GetComponent<MeshFilter>().sharedMesh=WorldGenerator.CrystalMesh();
                    WorldVisuals.ApplySurface(obj.GetComponent<Renderer>(),WorldVisuals.Surface.Crystal);
                }
                else if(name=="Ortsplatte"||name=="Ankunftsbeet")
                    WorldVisuals.ApplySurface(obj.GetComponent<Renderer>(),name=="Ortsplatte"?WorldVisuals.Surface.Concrete:WorldVisuals.Surface.Soil);
                else if(name.Contains("Träger")||name.Contains("Schienen")||name.Contains("Gehäuse")||name.Contains("Stütze"))
                    WorldVisuals.ApplySurface(obj.GetComponent<Renderer>(),WorldVisuals.Surface.Metal);
                obj.transform.rotation=root.transform.rotation*Quaternion.Euler(0,0,roll);
                obj.transform.SetParent(parent,true);
                obj.GetComponent<Collider>().enabled=false; // scenery must never block active objectives
                return obj;
            }
            void Box(string n,float x,float y,float z,float w,float h,float d,Color c,float roll=0)
                =>Part(root.transform,PrimitiveType.Cube,n,new Vector3(x,y,z),new Vector3(w,h,d),c,roll);
            void Cyl(string n,float x,float y,float z,float w,float h,Color c)
                =>Part(root.transform,PrimitiveType.Cylinder,n,new Vector3(x,y,z),new Vector3(w,h,w),c);
            Box("Ortsplatte",0,.05f,0,8,.1f,5,Steel);
            switch(story.Style)
            {
                case "wreck":
                    Box("Verformte Rumpfplatte",-1,1,-1,5,1.8f,1.4f,Rust,17);
                    Box("Abgebrochener Träger",2,1.5f,-1,2.8f,.35f,1,Steel,-35);
                    for(int i=0;i<3;i++)Box("Frachtverschluss",-2+i*1.1f,.42f,1.1f,.8f,.7f,.7f,region);
                    break;
                case "water":
                    for(int i=-1;i<=1;i+=2){Cyl("Wasserspeicher",i*2,1.15f,-1.2f,1.8f,1.1f,region*.8f);Cyl("Ventil",i*2,2.35f,-1.2f,.45f,.12f,Rust);}
                    Box("Abzweigleitung",0,.8f,-.2f,5,.25f,.25f,Rust);
                    Box("Pegelplatte",0,1.25f,-1.6f,.4f,2.4f,.12f,Paper);
                    for(int i=0;i<6;i++)Box("Pegelstrich",0,.35f+i*.32f,-1.52f,.33f,.045f,.035f,Steel);
                    break;
                case "radio":
                    Box("Funkkonsole",-1,.75f,-.7f,2.2f,1.5f,.8f,Steel);
                    Box("Empfangsanzeige",-1,1.4f,-.22f,1.5f,.55f,.08f,region);
                    Cyl("Antennenmast",2,2.8f,-1.1f,.28f,2.8f,Steel);
                    Box("Richtantenne",2,5,-1.1f,3.8f,.2f,.3f,Paper);
                    for(int i=0;i<3;i++)Box("Kopplung",.5f+i*.7f,.35f,.2f,.5f,.6f,.6f,Rust);
                    break;
                case "market":
                    for(int i=-1;i<=1;i+=2){Box("Ausgabetisch",i*2,.75f,-.65f,2.5f,.18f,1.1f,Paper);Box("Stütze",i*2,.35f,-.65f,.4f,.7f,.4f,Steel);Box("Windsegel",i*2,2.6f,-.8f,2.7f,.15f,1.6f,region);}
                    for(int i=0;i<3;i++)Box("Verzeichnete Kiste",-1.1f+i*1.05f,.4f,.3f,.7f,.7f,.7f,Rust);
                    break;
                case "signal":
                    for(int i=-1;i<=1;i+=2){Cyl("Signalstütze",i*1.7f,1.6f,-.8f,.22f,1.6f,Steel);Box("Messanzeige",i*1.7f,3.3f,-.8f,.85f,.55f,.35f,region);}
                    Box("Kabelsammler",0,.4f,-.8f,3.5f,.6f,.65f,Rust);
                    break;
                case "rescue":
                    for(int i=-1;i<=1;i+=2){Box("Rettungsliege",i*1.6f,.6f,-.5f,.8f,.18f,2,Paper);Box("Liegestütze",i*1.6f,.28f,-.5f,.55f,.55f,1.4f,Steel);Box("Rettungsgurt",i*1.6f,.74f,-.5f,.85f,.09f,.18f,Rust);}
                    Box("Verbandskasten",0,.4f,1.2f,.8f,.8f,.5f,region);
                    break;
                case "gate":
                    for(int i=-1;i<=1;i+=2)Box("Rahmenstütze",i*2.7f,1.8f,-1.3f,.55f,3.6f,.55f,Steel);
                    Box("Traversenrahmen",0,3.6f,-1.3f,5.9f,.38f,.55f,Rust);
                    Box("Handregler",-2.7f,1.2f,-.8f,.8f,.7f,.32f,region);
                    break;
                case "supply":
                    for(int i=0;i<4;i++){Box("Versorgungskiste",-2.4f+i*1.6f,.5f,-.8f,1.35f,.9f,1.25f,Steel);Box("Kennzeichnung",-2.4f+i*1.6f,.65f,-.11f,.7f,.3f,.04f,Paper);}
                    Box("Regalträger",0,1.2f,-1.2f,6,.2f,1.3f,Rust);
                    break;
                case "crystal":
                    for(int i=0;i<5;i++){Box("Unruhige Glasader",-2.9f+i*1.4f,1.4f+i%2*.6f,-.9f,.48f,2.8f+i%2, .65f,region*(.9f+i*.08f),i*9-18);Cyl("Probenhalter",-2.9f+i*1.4f,.25f,.5f,.55f,.25f,Steel);}
                    break;
                case "lab":
                    Box("Prüfbank",0,.78f,-.8f,4.4f,.2f,1.2f,Steel);
                    for(int i=0;i<3;i++){Cyl("Probenzylinder",-1.5f+i*1.5f,1.25f,-.8f,.42f,.36f,region);Box("Probenetikett",-1.5f+i*1.5f,.86f,-.17f,.55f,.13f,.03f,Paper);}
                    Box("Messfeld",0,1.7f,-1.4f,2.6f,.6f,.12f,Steel);
                    break;
                case "rail":
                    for(int i=0;i<5;i++)Box("Schwelle",-2+i*1.05f,.13f,-.8f,.22f,.13f,2.3f,Rust);
                    for(int i=-1;i<=1;i+=2)Box("Schienenrest",0,.25f,-.8f+i*.65f,5.2f,.16f,.12f,Steel);
                    Box("Handlastwagen",-1.8f,.7f,-.8f,2.1f,.5f,1.2f,region);
                    break;
                case "labor":
                    Box("Schichtanschlag",0,1.7f,-1.2f,4.6f,1.7f,.2f,Steel);
                    for(int i=0;i<6;i++)Box("Namensmarke",-1.8f+i*.7f,1.7f,-1.07f,.45f,.8f,.035f,Paper);
                    Box("Werkzeugkasten",1.9f,.4f,.45f,1.2f,.7f,.65f,Rust);
                    break;
                case "archive":
                    Box("Archivschrank",0,1.05f,-1.3f,4,2.1f,.9f,Steel);
                    for(int i=0;i<6;i++)Box("Registraturfach",-1.5f+i%3*1.5f,.6f+i/3*.9f,-.81f,1.2f,.55f,.1f,Paper);
                    Box("Lesepult",0,.82f,.35f,1.5f,.14f,1,region);
                    break;
                case "garden":
                    for(int i=-1;i<=1;i+=2){Box("Ankunftsbeet",i*2,.25f,-.8f,2.1f,.4f,2,Rust);for(int j=0;j<3;j++)Cyl("Samenmarke",i*2-.6f+j*.6f,.5f,-.8f,.15f,.23f,Paper);}
                    Box("Wartebank",0,.5f,1.1f,2.4f,.18f,.55f,Steel);
                    break;
                case "civic":
                    Box("Gemeinsamer Ratstisch",0,.85f,-.5f,3.4f,.2f,1.6f,Paper);
                    for(int i=-1;i<=1;i++)Box("Getrennte Freigabe",i*1.05f,1.07f,-.55f,.6f,.23f,.55f,Steel);
                    break;
                case "core":
                    for(int i=0;i<5;i++){Cyl("Leitungsisolator",-2.8f+i*1.4f,1.05f,-1.3f,.75f,1.05f,region*.7f);Box("Indexspur",-2.8f+i*1.4f,1.1f,-.88f,.35f,.15f,.05f,Paper);}
                    Box("Getrennte Leitungsleiste",0,.35f,-.6f,6,.25f,.25f,Steel);
                    break;
            }
            // Readable, two-sided signs are non-interactive environmental information.
            Box("Ortsgeschichtstafel",0,1.55f,1.8f,5.7f,.85f,.12f,Steel);
            void Label(Transform parent,string name,string value,Vector3 local,bool reverse,Color color,float size)
            {
                var obj=new GameObject(name);obj.transform.SetParent(parent,false);obj.transform.localPosition=local;
                obj.transform.localRotation=Quaternion.Euler(0,reverse?180:0,0);
                var text=obj.AddComponent<TextMesh>();text.text=value;text.anchor=TextAnchor.MiddleCenter;
                text.alignment=TextAlignment.Center;text.fontSize=44;text.characterSize=size;text.color=color;
            }
            string title=story.Title.Length>30?Wrap(story.Title,27):story.Title;
            Label(root.transform,"Ortsname vorne",title,new Vector3(0,1.55f,1.73f),false,Paper,.045f);
            Label(root.transform,"Ortsname hinten",title,new Vector3(0,1.55f,1.87f),true,Paper,.045f);
            GameObject State(string name,Color color,bool complete)
            {
                var state=new GameObject(name);state.transform.SetParent(root.transform,false);
                Part(state.transform,PrimitiveType.Cube,"Statusstreifen",new Vector3(0,2.07f,1.8f),new Vector3(5.5f,.17f,.15f),color);
                Part(state.transform,PrimitiveType.Cube,complete?"Ziviler Freigabevermerk":"Alter Vermerk",new Vector3(0,.83f,1.8f),new Vector3(3.2f,.35f,.12f),Steel);
                Label(state.transform,"Vermerk vorn",name,new Vector3(0,.83f,1.73f),false,color,.039f);
                Label(state.transform,"Vermerk hinten",name,new Vector3(0,.83f,1.87f),true,color,.039f);
                // Replace a genuine thematic record/indicator after the associated mission.
                string marker=story.Style=="archive"||story.Style=="labor"||story.Style=="lab"?"Datenvermerk":story.Style=="water"||story.Style=="radio"||story.Style=="core"||story.Style=="signal"?"Kreisstatus":"Ortsvermerk";
                Part(state.transform,PrimitiveType.Cube,marker,new Vector3(0,1.05f,.8f),new Vector3(.65f,.26f,.1f),color);
                void Mark(string title,Vector3 position,Vector3 scale,Color shade,float roll=0)
                    =>Part(state.transform,PrimitiveType.Cube,title,position,scale,shade,roll);
                switch(story.Style)
                {
                    case "gate":
                        if(!complete)Mark("Alte Sperrkennzeichnung",new Vector3(0,1.3f,-1.3f),new Vector3(5.2f,.35f,.28f),Amber);
                        else for(int i=-1;i<=1;i+=2)Mark("Ziviler Durchlassvermerk",new Vector3(i*2.7f,1.3f,-.95f),new Vector3(.6f,.6f,.15f),Civil);
                        break;
                    case "water": case "radio": case "core": case "signal":
                        for(int i=0;i<3;i++)Mark(complete?"Dokumentierter Teilkreis":"Ungeprüfter Teilkreis",new Vector3(-1.3f+i*1.3f,.25f,.8f),new Vector3(1,.08f,.18f),complete?(i==1?Paper:Civil):Amber);
                        break;
                    case "archive": case "labor": case "lab":
                        if(complete)for(int i=0;i<3;i++)Mark("Freigegebener Aktenvermerk",new Vector3(-1.3f+i*1.3f,1.2f,-.35f),new Vector3(.6f,.12f,.4f),Paper,i*8-8);
                        else Mark("Versiegelte Unterlage",new Vector3(0,1.2f,-.35f),new Vector3(1.6f,.14f,.5f),Rust);
                        break;
                    case "garden":
                        if(complete&&story.Mission=="H30")for(int i=-1;i<=1;i+=2)for(int j=0;j<3;j++)
                            Part(state.transform,PrimitiveType.Sphere,"Setzling",new Vector3(i*2-.6f+j*.6f,.75f,-.8f),new Vector3(.35f,.7f,.35f),Civil*.65f);
                        else Mark(complete?"Freigegebene Wartetafel":"Alte Zugangstafel",new Vector3(0,.8f,1.1f),new Vector3(1.6f,.16f,.18f),color);
                        break;
                    case "civic":
                        for(int i=-1;i<=1;i++)Mark("Freigabemarke",new Vector3(i*1.05f,1.23f,-.55f),new Vector3(.34f,.09f,.34f),complete?Civil:(i==0?Amber:Steel));
                        break;
                    default:
                        Mark(complete?"Ziviler Ortsvermerk":"Alter Bestandsvermerk",new Vector3(-2,.35f,.75f),new Vector3(1.05f,.24f,.5f),color);
                        break;
                }
                return state;
            }
            story.BeforeMarker=State("Alter Zustand",Amber,false);
            story.AfterMarker=State("Dokumentiert",Civil,true);
        }
        private static string Wrap(string value,int width)
        {
            var words=value.Split(' ');string output="",line="";
            foreach(var word in words)
            {
                if(line.Length>0&&line.Length+word.Length+1>width){output+=line+"\n";line="";}
                line+=(line.Length==0?"":" ")+word;
            }
            return output+line;
        }
    }
}
