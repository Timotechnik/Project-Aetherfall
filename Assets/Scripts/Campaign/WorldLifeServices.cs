using System;
using System.Collections.Generic;
using System.Linq;
using Aetherfall.Audio;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.UI;
using Aetherfall.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherfall.Campaign
{
    // Independent optional civilian services: no new campaign IDs, dialogue lines or mandatory goals.
    [DefaultExecutionOrder(-130)]
    internal sealed class WorldLifeServices : MonoBehaviour
    {
        internal sealed class Trader
        {
            internal SettlementLife.Resident Resident;
            internal string Title, Medical, Core;
        }
        internal sealed class Incident
        {
            internal CivilianTraffic.Journey Journey;
            internal string Title, Inspect, Repair, Result;
            internal Transform Root;
            internal Vector3 First, Second;
            internal Renderer FirstLamp, SecondLamp;
            internal bool Prepared;
            internal int Index;
        }
        internal sealed class Catalog
        {
            internal readonly List<Trader> Traders=new List<Trader>();
            internal readonly List<Incident> Incidents=new List<Incident>();
        }

        internal static WorldLifeServices Instance {get;private set;}
        internal static bool ConsumesInput => Instance && (Instance.openTrader!=null||Instance.closedFrame==Time.frameCount);
        internal string NearbyPrompt {get;private set;}
        internal int CompletedCount => Save.worldLifeEvents.Count(e=>e.stage==2);
        private Catalog content;
        private Trader openTrader;
        private int traderChoice;
        private readonly GamepadMenuNavigation traderNavigation = new GamepadMenuNavigation();
        private int closedFrame=-1;
        private float refreshAt;
        private SaveData Save => GameManager.Instance.CurrentSave;
        private CampaignDirector director;

        internal static Catalog Load(IReadOnlyList<SettlementLife.Resident> residents,IReadOnlyList<CivilianTraffic.Journey> journeys)
        {
            var asset=Resources.Load<TextAsset>("WorldLifeServices");
            if(!asset)throw new FormatException("Zivile Dienste fehlen.");
            var result=new Catalog();
            var ids=new HashSet<string>();
            foreach(string raw in asset.text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(raw))continue;
                var f=raw.Trim().Split('|');
                if(f.Length<2||f.Any(string.IsNullOrWhiteSpace)||!ids.Add(f[1]))
                    throw new FormatException("Ungültiger ziviler Dienst: "+raw);
                if(f[0]=="T"&&f.Length==5)
                {
                    var r=residents.SingleOrDefault(x=>x.Id==f[1]);
                    if(r==null)throw new FormatException("Versorgung ohne Bewohner: "+f[1]);
                    result.Traders.Add(new Trader{Resident=r,Title=f[2],Medical=f[3],Core=f[4]});
                }
                else if(f[0]=="E"&&f.Length==6)
                {
                    var j=journeys.SingleOrDefault(x=>x.Id==f[1]);
                    if(j==null)throw new FormatException("Hilfeereignis ohne zivile Route: "+f[1]);
                    result.Incidents.Add(new Incident{Journey=j,Title=f[2],Inspect=f[3],Repair=f[4],Result=f[5],Index=result.Incidents.Count});
                }
                else throw new FormatException("Unbekannter ziviler Dienst: "+raw);
            }
            if(result.Traders.Count!=5||result.Traders.Select(t=>t.Resident.Chapter).Distinct().Count()!=5||
                result.Incidents.Count!=10||result.Incidents.GroupBy(e=>e.Journey.Chapter).Any(g=>g.Count()!=2))
                throw new FormatException("Zivile Dienste sind unvollständig.");
            return result;
        }
        internal void Initialize(CampaignDirector owner,SettlementLife life,CivilianTraffic traffic)
        {
            director=owner;content=Load(life.Residents,traffic.Journeys);Instance=this;
        }
        private void OnDestroy(){if(Instance==this)Instance=null;}

        private WorldLifeEventProgress Record(Incident incident)
        {
            return Save.worldLifeEvents.Find(x=>x.id==incident.Journey.Id);
        }
        private int Stage(Incident incident)=>Record(incident)?.stage??0;
        private bool Available(Incident incident)
        {
            // Different roadside problems appear at different times. Once examined they remain available.
            if(Stage(incident)>0)return Stage(incident)<2;
            float hour=DynamicWeatherAndZones.WorldHour;
            float phase=Mathf.Repeat(hour+incident.Index*4.2f,24f);
            return phase>=3f&&phase<20f;
        }
        private static bool Clear(Vector3 a,Vector3 b)
        {
            Vector3 delta=b-a;delta.y=0;
            return delta.sqrMagnitude<.01f||!Physics.SphereCast(a+Vector3.up*.25f,.30f,delta.normalized,out _,delta.magnitude,~(1<<2),QueryTriggerInteraction.Ignore);
        }
        private static bool Ground(Vector3 p,out Vector3 point)
        {
            point=p;
            if(!Physics.Raycast(new Vector3(p.x,4f,p.z),Vector3.down,out var hit,4.2f,~(1<<2),QueryTriggerInteraction.Ignore)||
                hit.point.y>1.3f||Vector3.Angle(hit.normal,Vector3.up)>25f)return false;
            point.y=hit.point.y+.78f;
            return !Physics.CheckSphere(point+Vector3.up*.1f,.42f,~(1<<2),QueryTriggerInteraction.Ignore);
        }
        private bool Prepare(Incident e)
        {
            var path=e.Journey.Path;
            if(path.Count<5)return false;
            // Put both checkpoints on the outer shoulder, not on the road or the traveler's line.
            for(int i=1;i<path.Count-3;i++)
            {
                Vector3 p=path[i],q=path[i+2];
                Vector3 direction=q-p;direction.y=0;
                if(direction.sqrMagnitude<4)continue;
                Vector3 side=Vector3.Cross(Vector3.up,direction.normalized);
                foreach(float offset in new[]{3.5f,-3.5f,5f,-5f})
                {
                    Vector3 a=p+side*offset,b=q+side*offset;
                    if(!Ground(a,out a)||!Ground(b,out b)||!Clear(a,b)||!Clear(p,a)||!Clear(q,b))continue;
                    if(director.Catalog.Sites.Any(s=>Flat(s.Position,a)<39f||Flat(s.Position,b)<39f))continue;
                    if(content.Incidents.Any(other=>other!=e&&other.Prepared&&(Flat(other.First,a)<12||Flat(other.First,b)<12||Flat(other.Second,a)<12||Flat(other.Second,b)<12)))continue;
                    e.First=a;e.Second=b;e.Prepared=true;
                    e.Root=new GameObject("Zivile Hilfe – "+e.Title).transform;e.Root.SetParent(transform,false);
                    e.FirstLamp=Station(e.Root,e.First,e.Inspect);
                    e.SecondLamp=Station(e.Root,e.Second,e.Repair);
                    e.Root.gameObject.SetActive(false);return true;
                }
            }
            return false;
        }
        private static Renderer Station(Transform root,Vector3 position,string label)
        {
            var body=WorldGenerator.Primitive(PrimitiveType.Cube,label,position+Vector3.down*.24f,
                new Vector3(.80f,.76f,.64f),new Color(.25f,.39f,.39f));
            body.transform.SetParent(root,true);body.GetComponent<Collider>().enabled=false;
            var lamp=WorldGenerator.Primitive(PrimitiveType.Sphere,"Ziviler Prüfstatus",position+Vector3.up*.25f,
                Vector3.one*.27f,new Color(.93f,.57f,.17f));
            lamp.transform.SetParent(root,true);lamp.GetComponent<Collider>().enabled=false;
            return lamp.GetComponent<Renderer>();
        }
        private static float Flat(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
        private void Refresh(PlayerController player)
        {
            Physics.SyncTransforms();
            foreach(var e in content.Incidents)
            {
                int stage=Stage(e);
                bool unlocked=director.IsMissionComplete(e.Journey.Unlock);
                bool near=e.Journey.Path.Count>0&&e.Journey.Path.Any(p=>Flat(p,player.transform.position)<100f);
                if(unlocked&&near&&stage<2&&!e.Prepared)Prepare(e);
                if(!e.Prepared||!e.Root)continue;
                bool active=unlocked&&near&&stage<2&&Available(e);
                e.Root.gameObject.SetActive(active);
                if(active)WorldVisuals.SetColor(e.FirstLamp, stage==1?new Color(.2f,.84f,.54f):new Color(.93f,.57f,.17f));
            }
            refreshAt=Time.time+1.5f;
        }
        private void CompleteAction(Incident e)
        {
            var data=Record(e);
            if(data==null){data=new WorldLifeEventProgress{id=e.Journey.Id};Save.worldLifeEvents.Add(data);}
            if(data.stage==0)
            {
                data.stage=1;WorldVisuals.SetColor(e.FirstLamp, new Color(.2f,.84f,.54f));
                GameManager.Instance.ShowStoryBanner(e.Title+" – Prüfung erledigt. "+e.Repair+".",6f);
            }
            else if(data.stage==1)
            {
                data.stage=2;
                int tokens=InventoryRules.Quantity(Save,InventoryRules.SupplyTokenId);
                InventoryRules.Add(Save,InventoryRules.SupplyTokenId,2);
                int gained=InventoryRules.Quantity(Save,InventoryRules.SupplyTokenId)-tokens;
                e.Root.gameObject.SetActive(false);
                GameManager.Instance.ShowStoryBanner(e.Result+(gained>0?" +"+gained+" Versorgungsmarken.":" Markenlager voll."),8f);
            }
            else return;
            ProceduralAudioManager.Instance?.PlayLogPickup();GameManager.Instance.SaveProgress();
        }
        private void Update()
        {
            NearbyPrompt=null;
            var player=PlayerController.Instance;var game=GameManager.Instance;var input=GameInput.Current;
            var pad=GameInput.ActiveGamepad;
            if(openTrader!=null)
            {
                if(!player||!game||!game.HasStarted||player.currentHealth<=0||Input.GetKeyDown(KeyCode.Escape))CloseTrader();
                if(openTrader!=null&&pad!=null)
                {
                    if(pad.buttonEast.wasPressedThisFrame||pad.startButton.wasPressedThisFrame){CloseTrader();return;}
                    GamepadMenuInput menuInput=traderNavigation.Read(pad);
                    if(menuInput.Up)traderChoice=(traderChoice+2)%3;
                    if(menuInput.Down)traderChoice=(traderChoice+1)%3;
                    if(pad.buttonSouth.wasPressedThisFrame)
                    {
                        if(traderChoice==0)BuyMedical(player);
                        else if(traderChoice==1)BuyCore(openTrader);
                        else CloseTrader();
                    }
                }
                return;
            }
            if(!player||!game||!input||!game.HasStarted||Time.timeScale==0||CampaignConversation.ConsumesInput||player.currentHealth<=0||player.IsInVehicle)return;
            if(Time.time>=refreshAt)Refresh(player);
            Vector3 position=player.transform.position;
            // Existing mission/settlement interactions have priority, even before their Update runs.
            var objective=director.SceneObjective;
            if(objective&&Flat(objective.Marker,position)<22f)return;
            var town=SettlementWorld.Instance;
            if(town&&town.Sites.Any(s=>s.Visits.Any(v=>town.VisitAvailable(v)&&Flat(s.Center+v.Offset,position)<5f)))return;
            Trader bestTrader=null;Incident bestIncident=null;float best=3.2f;
            foreach(var t in content.Traders)
            {
                if(!t.Resident.Actor||!t.Resident.Actor.gameObject.activeSelf)continue;
                float distance=Vector3.Distance(t.Resident.Actor.position,position);
                if(distance<best){best=distance;bestTrader=t;bestIncident=null;}
            }
            foreach(var e in content.Incidents)
            {
                if(!e.Root||!e.Root.gameObject.activeSelf||Stage(e)>=2)continue;
                Vector3 target=Stage(e)==0?e.First:e.Second;
                float distance=Vector3.Distance(target,position);
                if(distance<best){best=distance;bestIncident=e;bestTrader=null;}
                else if(distance<27f&&bestTrader==null&&bestIncident==null)
                    {
                    Vector3 direction=target-position;
                    float angle=Vector3.SignedAngle(player.transform.forward,Vector3.ProjectOnPlane(direction,Vector3.up),Vector3.up);
                    string heading=Mathf.Abs(angle)<20?"voraus":Mathf.Abs(angle)>150?"hinter dir":angle<0?"links":"rechts";
                    NearbyPrompt="Ziviler Hilferuf: "+e.Title+" · "+Mathf.RoundToInt(distance)+" m · "+heading;
                }
            }
            if(bestTrader!=null)
            {
                NearbyPrompt="Aktion · "+bestTrader.Title+" · "+InventoryRules.Quantity(Save,InventoryRules.SupplyTokenId)+" Marken";
                if(input.Interact)
                {
                    input.ConsumeInteraction();openTrader=bestTrader;traderChoice=0;
                    traderNavigation.Reset(GameInput.ActiveGamepad);MainMenuAndPauseUI.SetOverlayState(true);
                }
            }
            else if(bestIncident!=null)
            {
                NearbyPrompt="Aktion · "+(Stage(bestIncident)==0?bestIncident.Inspect:bestIncident.Repair);
                if(input.Interact){input.ConsumeInteraction();CompleteAction(bestIncident);}
            }
        }
        private void CloseTrader()
        {
            openTrader=null;traderNavigation.Reset(GameInput.ActiveGamepad);
            closedFrame=Time.frameCount;MainMenuAndPauseUI.SetOverlayState(false);
        }
        private bool CoreAvailable(Trader t)=>!Save.worldLifeCorePurchases.Contains(t.Resident.Id);
        private bool CoreSpaceAvailable=>InventoryRules.Quantity(Save,InventoryRules.UpgradeCoreId)<
            InventoryRules.StackCapacity(InventoryRules.UpgradeCoreId);
        private void BuyMedical(PlayerController player)
        {
            if(player.currentHealth>=player.maxHealth-.01f||!InventoryRules.Remove(Save,InventoryRules.SupplyTokenId,1))return;
            player.Heal(35f);GameManager.Instance.SaveProgress();
        }
        private void BuyCore(Trader trader)
        {
            if(InventoryRules.Quantity(Save,InventoryRules.SupplyTokenId)<3||!CoreAvailable(trader)||!CoreSpaceAvailable)return;
            if(!InventoryRules.Add(Save,InventoryRules.UpgradeCoreId,1))return;
            if(!InventoryRules.Remove(Save,InventoryRules.SupplyTokenId,3))
            {InventoryRules.Remove(Save,InventoryRules.UpgradeCoreId,1);return;}
            Save.worldLifeCorePurchases.Add(trader.Resident.Id);GameManager.Instance.SaveProgress();
        }
        private void OnGUI()
        {
            if(openTrader==null)return;
            var player=PlayerController.Instance;if(!player)return;
            var previous=GUI.matrix;
            float scale=Mathf.Min(Screen.width/640f,Screen.height/460f);
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            float x=(Screen.width/scale-540f)/2,y=(Screen.height/scale-365f)/2;
            GUI.Box(new Rect(x,y,540,365),openTrader.Title);
            int tokens=InventoryRules.Quantity(Save,InventoryRules.SupplyTokenId);
            GUI.Label(new Rect(x+24,y+39,492,30),"Marken: "+tokens+" · Kerne: "+
                InventoryRules.Quantity(Save,InventoryRules.UpgradeCoreId)+" · Hilfe: "+CompletedCount+"/10");
            GUI.Label(new Rect(x+24,y+83,492,26),"Leben: "+Mathf.RoundToInt(player.currentHealth)+"/"+Mathf.RoundToInt(player.maxHealth));
            if(GameInput.ActiveGamepad!=null)
            {
                float focusY=traderChoice==0?118:traderChoice==1?178:302;
                InterfaceSurface.Fill(new Rect(x+14,y+focusY,4,38),InterfaceSurface.Accent);
            }
            bool enabled=GUI.enabled;
            GUI.enabled=enabled&&tokens>=1&&player.currentHealth<player.maxHealth-.01f;
            if(GUI.Button(new Rect(x+24,y+118,492,45),openTrader.Medical+" · +35 Leben · 1 Marke"))BuyMedical(player);
            bool coreAlreadyIssued=!CoreAvailable(openTrader);
            bool coreSpace=CoreSpaceAvailable;
            GUI.enabled=enabled&&tokens>=3&&!coreAlreadyIssued&&coreSpace;
            string coreLabel=coreAlreadyIssued?"Ersatzkern bereits ausgegeben":!coreSpace?"Kernlager voll":openTrader.Core+" · 3 Marken";
            if(GUI.Button(new Rect(x+24,y+178,492,45),coreLabel))BuyCore(openTrader);
            GUI.enabled=enabled;
            GUI.Label(new Rect(x+24,y+238,492,48),"Marken gibt es für freiwillige Hilfe an den zivilen Außenwegen. Keine Pflicht für die Kampagne.",new GUIStyle(GUI.skin.label){wordWrap=true});
            if(GUI.Button(new Rect(x+24,y+302,492,38),"Zurück"))CloseTrader();
            GUI.matrix=previous;
        }
    }
}
