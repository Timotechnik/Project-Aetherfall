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
    internal sealed class SettlementLife : MonoBehaviour
    {
        internal sealed class Resident
        {
            internal string Id,Name,Role,Unlock,DayTask,NightTask;
            internal int Chapter,Shift;
            internal SettlementDefinition Town;
            internal Transform Actor;
            internal Vector3 Day,Night,Rest,Target;
            internal bool Ready;
            internal float NextPlan;
            internal string Activity;
            internal Transform WorkKit, WorkItem;
            internal Vector3 WorkItemBase;
            internal bool Resting;
            internal float NextWalkingProbe;
            internal Vector3 WalkingProbe;
            internal bool WalkingAllowed;
            internal float BlockedSince;
            internal Vector3 Detour;
            internal bool HasDetour;
        }
        internal static SettlementLife Instance {get;private set;}
        internal IReadOnlyList<Resident> Residents {get;private set;}
        internal string NearbyDescription {get;private set;}
        private CampaignDirector director;
        private float refreshAt;
        private readonly Dictionary<SettlementDefinition,Light> townLights=new Dictionary<SettlementDefinition,Light>();

        internal static IReadOnlyList<Resident> Load(CampaignCatalog catalog,IReadOnlyList<SettlementDefinition> towns)
        {
            var asset=Resources.Load<TextAsset>("WorldResidents");
            if(!asset)throw new FormatException("Siedlungsbewohner fehlen.");
            var list=new List<Resident>();
            var ids=new HashSet<string>();
            foreach(string raw in asset.text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(raw))continue;
                var f=raw.Trim().Split('|');
                if(f.Length!=9||f[0]!="P"||f.Any(string.IsNullOrWhiteSpace)||!ids.Add(f[1]))
                    throw new FormatException("Ungültiger Bewohner "+raw);
                int chapter=int.Parse(f[2],CultureInfo.InvariantCulture),shift=int.Parse(f[8],CultureInfo.InvariantCulture);
                if(!catalog.ById.TryGetValue(f[5],out var mission)||mission.Chapter!=chapter||shift<0||shift>23)
                    throw new FormatException("Bewohnerfreigabe ungültig: "+f[1]);
                var town=towns.Single(t=>t.Chapter==chapter);
                list.Add(new Resident{Id=f[1],Chapter=chapter,Name=f[3],Role=f[4],Unlock=f[5],
                    DayTask=f[6],NightTask=f[7],Shift=shift,Town=town});
            }
            if(list.Count!=30||list.GroupBy(r=>r.Chapter).Any(g=>g.Count()!=6))
                throw new FormatException("Bewohnerzahl ungültig.");
            return list;
        }

        internal void Initialize(CampaignDirector owner,SettlementWorld settlements)
        {
            Instance=this;director=owner;Residents=Load(owner.Catalog,settlements.Sites);
            foreach(var town in settlements.Sites)
            {
                var lamp=new GameObject("Ziviles Nachtlicht – "+town.Name);
                lamp.transform.SetParent(transform,false);
                lamp.transform.position=town.Center+new Vector3(0,6,-5);
                var light=lamp.AddComponent<Light>();light.type=LightType.Point;
                light.color=new Color(1f,.79f,.50f);light.range=26f;
                light.shadows=LightShadows.None;light.renderMode=LightRenderMode.Auto;
                light.intensity=0;light.enabled=false;townLights.Add(town,light);
            }
        }
        private void OnDestroy(){if(Instance==this)Instance=null;}

        private static bool Clear(Vector3 from,Vector3 to)
        {
            Vector3 d=to-from;d.y=0;
            return d.sqrMagnitude<.001f||!Physics.SphereCast(from+Vector3.up*.25f,.31f,d.normalized,out _,d.magnitude,
                ~(1<<2),QueryTriggerInteraction.Ignore);
        }
        private static bool Ground(Vector3 p,out Vector3 point)
        {
            point=p;
            if(!Physics.Raycast(new Vector3(p.x,3.8f,p.z),Vector3.down,out var hit,4f,~(1<<2),QueryTriggerInteraction.Ignore)||
                hit.point.y>1.3f||Vector3.Angle(hit.normal,Vector3.up)>25f)return false;
            point.y=hit.point.y+.76f;
            return !Physics.CheckSphere(point+Vector3.up*.2f,.38f,~(1<<2),QueryTriggerInteraction.Ignore);
        }

        private bool Plan(Resident resident)
        {
            // Keep civilian loops in the public courtyard; never use locked rooms or task stations.
            var options=new List<Vector3>();
            var center=resident.Town.Center;
            for(int z=-15;z<=-3;z+=3)for(int x=-17;x<=17;x+=3)
            {
                if(resident.Town.Visits.Any(v=>Vector2.Distance(new Vector2(x,z),new Vector2(v.Offset.x,v.Offset.z))<3.8f))continue;
                if(Ground(center+new Vector3(x,0,z),out var p)&&
                    Residents.All(r=>r==resident||!r.Ready||r.Town!=resident.Town||
                        (r.Day-p).sqrMagnitude>4f&&(r.Night-p).sqrMagnitude>4f&&(r.Rest-p).sqrMagnitude>4f))
                    options.Add(p);
            }
            if(options.Count<3)return false;
            int start=(resident.Shift*7+int.Parse(resident.Id.Substring(3),CultureInfo.InvariantCulture)*11)%options.Count;
            for(int i=0;i<options.Count;i++)
            {
                Vector3 a=options[(start+i)%options.Count];
                var reachable=options.Where(p=>(p-a).sqrMagnitude>9&&(p-a).sqrMagnitude<105&&Clear(a,p)).ToList();
                for(int j=0;j<reachable.Count;j++)for(int k=j+1;k<reachable.Count;k++)
                {
                    if((reachable[j]-reachable[k]).sqrMagnitude<9||!Clear(reachable[j],reachable[k]))continue;
                    resident.Day=a;resident.Night=reachable[j];resident.Rest=reachable[k];
                    resident.Ready=true;return true;
                }
            }
            return false;
        }
        private static Transform KitPart(Transform parent,string name,PrimitiveType type,Vector3 position,Vector3 scale,Color color)
        {
            var obj=WorldGenerator.Primitive(type,name,parent.position+position,scale,color);
            obj.GetComponent<Collider>().enabled=false;obj.transform.SetParent(parent,true);
            return obj.transform;
        }
        private void BuildKit(Resident r)
        {
            // Small work props belong to the simulation, not to the replaceable character rig.
            var kit=new GameObject("Arbeitsutensilien – "+r.Name).transform;
            kit.SetParent(transform,false);r.WorkKit=kit;
            kit.position=r.Day+Vector3.right*.95f;
            Color color=WorldAtlas.Palette[r.Chapter-1];
            KitPart(kit,"Arbeitskiste",PrimitiveType.Cube,new Vector3(0,-.35f,0),
                new Vector3(.65f,.62f,.72f),new Color(.25f,.31f,.34f));
            switch(r.Chapter)
            {
                case 1:
                    KitPart(kit,"Wasserkanister",PrimitiveType.Cylinder,new Vector3(-.2f,.15f,0),new Vector3(.27f,.25f,.27f),color);
                    break;
                case 2:
                    KitPart(kit,"Probenbehälter",PrimitiveType.Cylinder,new Vector3(-.18f,.15f,0),new Vector3(.24f,.27f,.24f),color);
                    break;
                case 3:
                    KitPart(kit,"Filterpatrone",PrimitiveType.Cylinder,new Vector3(-.2f,.13f,0),new Vector3(.27f,.21f,.27f),color);
                    break;
                case 4:
                    KitPart(kit,"Messkassette",PrimitiveType.Cube,new Vector3(-.2f,.08f,0),new Vector3(.28f,.22f,.33f),color);
                    break;
                default:
                    KitPart(kit,"Zivile Reserve",PrimitiveType.Cube,new Vector3(-.18f,.08f,0),new Vector3(.28f,.22f,.30f),color);
                    break;
            }
            r.WorkItem=KitPart(kit,"Prüfgerät",PrimitiveType.Cube,new Vector3(.15f,.14f,.02f),
                new Vector3(.23f,.16f,.31f),new Color(.65f,.74f,.75f));
            r.WorkItemBase=r.WorkItem.localPosition;
            kit.gameObject.SetActive(false);
        }
        private void Refresh(PlayerController player)
        {
            bool synced = false;
            Vector3 position = player.transform.position;
            foreach(var resident in Residents)
            {
                bool near=(resident.Town.Center-position).sqrMagnitude<115f*115f;
                bool allowed=director.IsMissionComplete(resident.Town.Unlock)&&director.IsMissionComplete(resident.Unlock);
                if(!near||!allowed)
                {
                    if(resident.Actor)resident.Actor.gameObject.SetActive(false);
                    if(resident.WorkKit)resident.WorkKit.gameObject.SetActive(false);
                    continue;
                }
                if (!resident.Ready)
                {
                    if (!synced) { Physics.SyncTransforms(); synced = true; }
                    if (!Plan(resident)) continue;
                }
                if(!resident.Actor)
                {
                    resident.Actor=StoryActor.Create(transform,resident.Name,resident.Rest,false);
                    BuildKit(resident);
                }
                if (!resident.Actor.gameObject.activeSelf)
                {
                    resident.NextWalkingProbe = 0f;
                    resident.Actor.gameObject.SetActive(true);
                }
            }
            refreshAt=Time.time+1.5f;
        }
        private void Update()
        {
            NearbyDescription=null;
            var player=PlayerController.Instance;var game=GameManager.Instance;
            if(!player||!game||!game.HasStarted||Time.timeScale==0||player.currentHealth<=0)return;
            if(Time.time>=refreshAt)Refresh(player);
            float hour=DynamicWeatherAndZones.WorldHour;
            float night=1-Mathf.Clamp01((Mathf.Sin((hour-6f)*Mathf.PI/12f)+.13f)*1.45f);
            Vector3 position = player.transform.position;
            bool dialogue = CampaignConversation.ConsumesInput;
            foreach(var pair in townLights)
            {
                bool near=(pair.Key.Center-position).sqrMagnitude<95f*95f;
                var light=pair.Value;
                light.enabled=near&&night>.12f&&director.IsMissionComplete(pair.Key.Unlock);
                if(light.enabled)light.intensity=.85f*night;
            }
            float best=4.5f*4.5f;
            foreach(var r in Residents)
            {
                if(!r.Actor||!r.Actor.gameObject.activeSelf)continue;
                if(Time.time>=r.NextPlan)
                {
                    float adjusted=Mathf.Repeat(hour+r.Shift*.22f,24f);
                    bool day=adjusted>=6&&adjusted<18;
                    bool rest=adjusted>=12&&adjusted<13.4f||adjusted>=1&&adjusted<4&&r.Shift%3!=0;
                    r.Resting=rest;
                    Vector3 target = rest ? r.Rest : day ? r.Day : r.Night;
                    if (target != r.Target)
                    {
                        r.Target = target;
                        r.NextWalkingProbe = 0f;
                        r.HasDetour=false;
                        r.BlockedSince=0f;
                    }
                    r.Activity=rest?"Kurze Ruhepause":day?r.DayTask:r.NightTask;
                    r.NextPlan=Time.time+2f;
                }
                if (!dialogue) MoveResident(r);
                if(r.WorkKit)
                {
                    bool working=!r.Resting&&(r.Target-r.Actor.position).sqrMagnitude<.36f;
                    Vector3 side=r.Actor.rotation*Vector3.right;
                    r.WorkKit.position=r.Actor.position+side*.88f;
                    r.WorkKit.rotation=r.Actor.rotation;
                    if (r.WorkKit.gameObject.activeSelf != working) r.WorkKit.gameObject.SetActive(working);
                    if(working&&r.WorkItem)
                    {
                        float wave=.5f+.5f*Mathf.Sin(Time.time*1.9f+r.Shift);
                        r.WorkItem.localPosition=r.WorkItemBase+Vector3.up*(wave*.09f);
                        r.WorkItem.localRotation=Quaternion.Euler(wave*14f,0,0);
                    }
                }
                float distance=(r.Actor.position-position).sqrMagnitude;
                if(!player.IsInVehicle&&distance<best)
                {
                    best=distance;NearbyDescription=r.Name+" · "+r.Role+"\n"+r.Activity;
                }
            }
        }
        private static void MoveResident(Resident resident)
        {
            Vector3 position = resident.Actor.position;
            if(resident.HasDetour&&(resident.Detour-position).sqrMagnitude<.16f)
            {resident.HasDetour=false;resident.NextWalkingProbe=0f;}
            Vector3 delta = (resident.HasDetour?resident.Detour:resident.Target) - position;
            delta.y = 0f;
            if (delta.sqrMagnitude < .16f)
            {
                Vector3 look = resident.Town.Center - position;
                look.y = 0f;
                if (look.sqrMagnitude > .1f)
                    resident.Actor.rotation = Quaternion.RotateTowards(resident.Actor.rotation, Quaternion.LookRotation(-look),45f * Time.deltaTime);
                return;
            }

            // Probe a short, bounded stretch. Stop at it and recheck when the corridor changes.
            if (Time.time >= resident.NextWalkingProbe)
            {
                Vector3 next = position + Vector3.ClampMagnitude(delta, .40f);
                resident.WalkingAllowed = Ground(next, out resident.WalkingProbe) && Clear(position, resident.WalkingProbe);
                resident.NextWalkingProbe = Time.time + .18f;
                if(resident.WalkingAllowed)resident.BlockedSince=0f;
                else
                {
                    if(resident.BlockedSince==0f)resident.BlockedSince=Time.time;
                    if(Time.time-resident.BlockedSince>1.2f)
                    {
                        Vector3 side=Vector3.Cross(Vector3.up,delta.normalized);
                        foreach(float sign in new[]{1f,-1f})
                        {
                            Vector3 candidate=position+side*sign*1.5f+delta.normalized*.6f;
                            Vector3 local=candidate-resident.Town.Center;
                            if(Mathf.Abs(local.x)>17f||local.z< -15f||local.z> -3f)continue;
                            if(!Ground(candidate,out var detour)||!Clear(position,detour))continue;
                            resident.Detour=detour;resident.HasDetour=true;break;
                        }
                        resident.BlockedSince=Time.time;
                    }
                }
            }
            if (!resident.WalkingAllowed) return;
            resident.Actor.position = Vector3.MoveTowards(position, resident.WalkingProbe, 1.25f * Time.deltaTime);
            resident.Actor.rotation = Quaternion.RotateTowards(resident.Actor.rotation, Quaternion.LookRotation(-delta),120f * Time.deltaTime);
        }
    }
}
