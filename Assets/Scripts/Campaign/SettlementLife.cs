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
    public sealed class SettlementLife : MonoBehaviour
    {
        internal sealed class Resident
        {
            internal string Id,Name,Role,Unlock,DayTask,NightTask,Activity;
            internal int Chapter,Shift,Slot;
            internal SettlementDefinition Town;
            internal Transform Actor,Parcel;
            internal StoryActorPerformance Performance;
            internal ResidentWorkplace DayStation,NightStation;
            internal CourtyardNavigation Court;
            internal int Day=-1,Night=-1,Rest=-1,Target=-1;
            internal int[] Route=Array.Empty<int>();
            internal int Waypoint;
            internal bool Ready,WeatherHold,ProbeAllowed;
            internal CivilRoutine Routine;
            internal CivilDuty Duty;
            internal float NextPlan,NextPath,NextProbe;
            internal Vector3 Probe;
            internal Resident Partner;
        }
        public static SettlementLife Instance {get;private set;}
        internal IReadOnlyList<Resident> Residents {get;private set;}
        internal string NearbyDescription {get;private set;}
        private CampaignDirector director;
        private SettlementWorld settlements;
        private float refreshAt;
        private readonly Dictionary<SettlementDefinition,Light> townLights=new Dictionary<SettlementDefinition,Light>();
        private readonly HashSet<SettlementDefinition> planned=new HashSet<SettlementDefinition>();
        private readonly Dictionary<SettlementDefinition,float> planRetry=new Dictionary<SettlementDefinition,float>();

        internal static IReadOnlyList<Resident> Load(CampaignCatalog catalog,IReadOnlyList<SettlementDefinition> towns)
        {
            var asset=Resources.Load<TextAsset>("WorldResidents");
            if(!asset)throw new FormatException("Siedlungsbewohner fehlen.");
            var list=new List<Resident>();var ids=new HashSet<string>();
            foreach(string raw in asset.text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(raw))continue;
                var f=raw.Trim().Split('|');
                if(f.Length!=9||f[0]!="P"||f.Any(string.IsNullOrWhiteSpace)||!ids.Add(f[1]))
                    throw new FormatException("Ungültiger Bewohner "+raw);
                int chapter=int.Parse(f[2],CultureInfo.InvariantCulture),shift=int.Parse(f[8],CultureInfo.InvariantCulture);
                if(!catalog.ById.TryGetValue(f[5],out var mission)||mission.Chapter!=chapter||shift<0||shift>23||
                    !ResidentRoutineRules.ValidId(f[1],chapter,out int slot))
                    throw new FormatException("Bewohnerfreigabe ungültig: "+f[1]);
                var town=towns.Single(t=>t.Chapter==chapter);
                list.Add(new Resident{Id=f[1],Chapter=chapter,Slot=slot,Name=f[3],Role=f[4],Unlock=f[5],
                    DayTask=f[6],NightTask=f[7],Shift=shift,Town=town});
            }
            if(list.Count!=30||list.GroupBy(r=>r.Chapter).Any(g=>g.Count()!=6))
                throw new FormatException("Bewohnerzahl ungültig.");
            list.Sort((a,b)=>string.CompareOrdinal(a.Id,b.Id));
            foreach(var r in list)r.Partner=list.Single(p=>p.Chapter==r.Chapter&&p.Slot==ResidentRoutineRules.Partner(r.Slot));
            return list;
        }

        internal void Initialize(CampaignDirector owner,SettlementWorld settlements)
        {
            Instance=this;director=owner;this.settlements=settlements;Residents=Load(owner.Catalog,settlements.Sites);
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

        private bool PlanTown(SettlementDefinition town)
        {
            if(planned.Contains(town))return true;
            if(planRetry.TryGetValue(town,out float next)&&Time.unscaledTime<next)return false;
            Physics.SyncTransforms();
            var group=Residents.Where(r=>r.Town==town).ToArray();
            // Try six stable lane assignments, not the same impossible layout repeatedly.
            // Every assignment is transactional, including plots for locked residents.
            for(int layout=0;layout<6;layout++)
            {
                var court=new CourtyardNavigation(town,settlements.CourtyardFloor(town));
                var reserved=new HashSet<int>();
                var assignments=new (int day,int night,int rest)[group.Length];
                bool valid=true;
                for(int i=0;i<group.Length;i++)
                {
                    int partner=group[i].Slot%2==1?assignments[i-1].rest:-1;
                    if(!court.SelectAnchors(group[i].Slot,reserved,partner,out int day,out int night,out int rest,layout))
                    {valid=false;break;}
                    assignments[i]=(day,night,rest);
                }
                if(!valid)continue;
                foreach(var a in assignments){court.ReserveFixture(a.day);court.ReserveFixture(a.night);}
                court.FinishFixtures();
                foreach(var a in assignments)
                    if(court.Route(a.day,a.night).Length==0||court.Route(a.day,a.rest).Length==0||
                        court.Route(a.night,a.rest).Length==0){valid=false;break;}
                if(!valid)continue;
                for(int i=0;i<group.Length;i++)
                {
                    Resident r=group[i];
                    r.Day=assignments[i].day;r.Night=assignments[i].night;r.Rest=assignments[i].rest;
                    r.Court=court;r.Ready=true;
                }
                planned.Add(town);return true;
            }
            planRetry[town]=Time.unscaledTime+8f;
            Debug.LogWarning("Kein zusammenhängender ziviler Hofplan ohne blockierte Wege: "+town.Name);
            return false;
        }

        private void BuildStations(Resident r)
        {
            Color accent=WorldAtlas.Palette[r.Chapter-1];
            r.DayStation=new ResidentWorkplace(transform,r.Name+" – "+r.DayTask,r.Court.Nodes[r.Day],
                r.Town.Center,ResidentRoutineRules.Duty(r.Chapter,r.Slot,false),accent);
            r.NightStation=new ResidentWorkplace(transform,r.Name+" – "+r.NightTask,r.Court.Nodes[r.Night],
                r.Town.Center,ResidentRoutineRules.Duty(r.Chapter,r.Slot,true),accent);
        }

        private bool CrowdClear(Resident r,Vector3 position,PlayerController player,bool strict)
        {
            bool Safe(Vector3 other,float limit)
            {
                if(Mathf.Abs(other.y-position.y)>1.9f)return true;
                float distance=CourtyardNavigation.Flat(other,position);
                return distance>=limit||(!strict&&r.Actor&&distance>CourtyardNavigation.Flat(other,r.Actor.position)+.001f);
            }
            if(player&&!Safe(player.transform.position,1.05f))return false;
            foreach(var other in Residents)
                if(other!=r&&other.Town==r.Town&&other.Actor&&other.Actor.gameObject.activeSelf&&!Safe(other.Actor.position,.94f))return false;
            return true;
        }

        private void ChooseRoutine(Resident r,float hour,float elapsed)
        {
            r.WeatherHold=ResidentRoutineRules.WeatherHold(DynamicWeatherAndZones.StormAt(r.Town.Center,elapsed),r.WeatherHold);
            bool day=ResidentRoutineRules.OnShift(hour,r.Shift);
            r.Duty=ResidentRoutineRules.Duty(r.Chapter,r.Slot,!day);
            r.Routine=ResidentRoutineRules.Routine(hour,r.Shift,r.Slot,r.Duty,r.WeatherHold);
            bool working=r.Routine==CivilRoutine.DayWork||r.Routine==CivilRoutine.NightWork;
            int target=working?(day?r.Day:r.Night):r.Rest;
            if(working&&ResidentRoutineRules.MobileDuty(r.Duty)&&ResidentRoutineRules.AlternateLeg(elapsed,r.Slot))
                target=day?r.Night:r.Day;
            if(target!=r.Target)
            {
                r.Target=target;r.Route=Array.Empty<int>();r.Waypoint=0;r.NextPath=0;r.NextProbe=0;r.ProbeAllowed=false;
            }
            r.Activity=r.Routine==CivilRoutine.WeatherPause?"Witterungspause":r.Routine==CivilRoutine.Social?"Treffpunkt aufsuchen":
                r.Routine==CivilRoutine.Rest?"Ruhepause":day?r.DayTask:r.NightTask;
            r.NextPlan=Time.time+.75f;
        }

        private bool Spawn(Resident r,PlayerController player)
        {
            float stature=StoryActorDesign.For(r.Name).Stature;
            int preferred=r.Target>=0?r.Target:r.Rest;
            var order=Enumerable.Range(0,r.Court.Nodes.Count).OrderBy(i=>CourtyardNavigation.Flat(
                r.Court.Nodes[i],r.Court.Nodes[preferred]));
            foreach(int node in order)
            {
                if(node!=preferred&&r.Court.Route(node,preferred).Length==0)continue;
                if(Residents.Any(other=>other!=r&&other.Town==r.Town&&other.Ready&&
                    (node==other.Day||node==other.Night||node==other.Rest)))continue;
                if(!r.Court.Ground(r.Court.Nodes[node],out var p,stature)||!r.Court.Free(p,true,r.Actor)||!CrowdClear(r,p,player,true))continue;
                if(!r.Actor)
                {
                    r.Actor=StoryActor.Create(transform,r.Name,p,false);
                    r.Performance=r.Actor.GetComponent<StoryActorPerformance>();
                    var parcel=WorldGenerator.Primitive(PrimitiveType.Cube,"Ziviles Transportpaket",p,
                        new Vector3(.38f,.26f,.26f),WorldAtlas.Palette[r.Chapter-1]);
                    parcel.GetComponent<Collider>().enabled=false;parcel.transform.SetParent(r.Actor,false);
                    parcel.transform.localPosition=new Vector3(0,.35f,-.46f);
                    parcel.transform.localScale=new Vector3(.38f,.26f,.26f);
                    parcel.SetActive(false);r.Parcel=parcel.transform;
                    BuildStations(r);
                }
                else r.Actor.position=p;
                r.Actor.gameObject.SetActive(true);
                r.DayStation.Root.gameObject.SetActive(true);r.NightStation.Root.gameObject.SetActive(true);
                r.Performance?.ResetPose();
                r.Route=Array.Empty<int>();r.Waypoint=0;r.NextPath=0;r.NextProbe=0;r.ProbeAllowed=false;
                return true;
            }
            return false;
        }

        private void Refresh(PlayerController player,float hour,float elapsed)
        {
            foreach(var resident in Residents)
            {
                bool active=resident.Actor&&resident.Actor.gameObject.activeSelf;
                Vector3 p=resident.Town.Center-player.transform.position;p.y=0f;
                bool allowed=director.IsMissionComplete(resident.Town.Unlock)&&director.IsMissionComplete(resident.Unlock);
                if(!ResidentRoutineRules.ResidentNear(p.sqrMagnitude,active)||!allowed)
                {
                    if(resident.Actor)resident.Actor.gameObject.SetActive(false);
                    if(resident.DayStation!=null)resident.DayStation.Root.gameObject.SetActive(false);
                    if(resident.NightStation!=null)resident.NightStation.Root.gameObject.SetActive(false);
                    continue;
                }
                if(!resident.Ready&&!PlanTown(resident.Town))continue;
                if(!active)
                {
                    ChooseRoutine(resident,hour,elapsed);
                    Spawn(resident,player);
                }
            }
            refreshAt=Time.time+1.25f;
        }
        private void Repath(Resident r)
        {
            int start=r.Court.Nearest(r.Actor.position,false,r.Actor);
            bool[] blocked=new bool[r.Court.Nodes.Count];
            foreach(var other in Residents)
            {
                if(other==r||other.Town!=r.Town||!other.Actor||!other.Actor.gameObject.activeSelf)continue;
                for(int i=0;i<blocked.Length;i++)
                    if(CourtyardNavigation.Flat(other.Actor.position,r.Court.Nodes[i])<1.6f)blocked[i]=true;
            }
            r.Route=r.Court.Route(start,r.Target,blocked);
            r.Waypoint=0;r.NextPath=Time.time+.65f;
            r.NextProbe=0;r.ProbeAllowed=false;
        }

        private static bool Arrived(Resident r) => r.Target>=0&&CourtyardNavigation.Flat(r.Actor.position,r.Court.Nodes[r.Target])<.38f;
        private void MoveResident(Resident r,PlayerController player)
        {
            if(Arrived(r))return;
            if((r.Route.Length==0||r.Waypoint>=r.Route.Length)&&Time.time>=r.NextPath)Repath(r);
            if(r.Waypoint>=r.Route.Length)return;
            Vector3 position=r.Actor.position,waypoint=r.Court.Nodes[r.Route[r.Waypoint]];
            Vector3 delta=waypoint-position;delta.y=0;
            if(delta.sqrMagnitude<.045f)
            {
                r.Waypoint++;r.NextProbe=0;r.ProbeAllowed=false;return;
            }
            if(Time.time>=r.NextProbe)
            {
                Vector3 candidate=position+Vector3.ClampMagnitude(delta,.30f);
                r.ProbeAllowed=r.Court.Ground(candidate,out r.Probe,r.Actor.lossyScale.y)&&
                    r.Court.Clear(position,r.Probe,true,r.Actor)&&CrowdClear(r,r.Probe,player,false);
                r.NextProbe=Time.time+.15f;
                if(!r.ProbeAllowed&&Time.time>=r.NextPath)
                {r.Route=Array.Empty<int>();r.Waypoint=0;}
            }
            if(!r.ProbeAllowed)return;
            Vector3 next=Vector3.MoveTowards(position,r.Probe,1.25f*Time.deltaTime);
            if(!CrowdClear(r,next,player,false)){r.NextProbe=0;return;}
            r.Actor.position=next;
            Face(r,delta,120f);
        }

        private static void Face(Resident r,Vector3 direction,float speed=90f)
        {
            direction.y=0f;
            if(direction.sqrMagnitude>.001f)
                r.Actor.rotation=Quaternion.RotateTowards(r.Actor.rotation,Quaternion.LookRotation(-direction),speed*Time.deltaTime);
        }

        private void PerformRoutine(Resident r,PlayerController player,float elapsed)
        {
            bool arrived=Arrived(r),working=r.Routine==CivilRoutine.DayWork||r.Routine==CivilRoutine.NightWork;
            bool mobile=working&&ResidentRoutineRules.MobileDuty(r.Duty);
            bool carrying=mobile&&!arrived&&r.Duty==CivilDuty.Carry&&r.Route.Length>0&&r.Waypoint<r.Route.Length&&r.ProbeAllowed;
            ResidentWorkplace current=r.Target==r.Day?r.DayStation:r.Target==r.Night?r.NightStation:null;
            bool atWork=working&&arrived&&current!=null;
            CivilPose pose=carrying?CivilPose.Carry:atWork?ResidentRoutineRules.Pose(r.Duty):CivilPose.Idle;
            if(atWork&&r.Duty==CivilDuty.Carry)pose=CivilPose.Sort;
            if(r.Parcel&&r.Parcel.gameObject.activeSelf!=carrying)r.Parcel.gameObject.SetActive(carrying);
            r.DayStation?.Animate(atWork&&current==r.DayStation,elapsed,r.Slot);
            r.NightStation?.Animate(atWork&&current==r.NightStation,elapsed,r.Slot);
            if(atWork)Face(r,current.Facing);
            else if(arrived)
            {
                Resident other=r.Partner;
                bool meeting=r.Routine==CivilRoutine.Social&&other.Actor&&other.Actor.gameObject.activeSelf&&
                    other.Routine==CivilRoutine.Social&&Arrived(other)&&
                    CourtyardNavigation.Flat(r.Actor.position,other.Actor.position)<=ResidentRoutineRules.SocialDistance&&
                    r.Court.Clear(r.Actor.position,other.Actor.position,false,r.Actor);
                if(meeting)
                {
                    Face(r,other.Actor.position-r.Actor.position);
                    pose=ResidentRoutineRules.SpeakingTurn(elapsed,r.Slot)?CivilPose.Talk:CivilPose.Listen;
                    r.Activity="Austausch mit "+other.Name;
                }
                else if(r.Routine==CivilRoutine.Social)r.Activity="Treffpause";
                if(!meeting&&player&&!player.IsInVehicle&&CourtyardNavigation.Flat(r.Actor.position,player.transform.position)<2.6f)
                {
                    Face(r,player.transform.position-r.Actor.position);
                    pose=CivilPose.Listen;
                }
            }
            r.Performance?.SetCivilianPose(pose);
        }

        private void Update()
        {
            NearbyDescription=null;
            var player=PlayerController.Instance;var game=GameManager.Instance;
            if(!player||!game||!game.HasStarted||Time.timeScale==0||player.currentHealth<=0)return;
            float hour=DynamicWeatherAndZones.WorldHour,elapsed=game.CurrentSave.playTimeSeconds;
            if(Time.time>=refreshAt)Refresh(player,hour,elapsed);
            float night=1-Mathf.Clamp01((Mathf.Sin((hour-6f)*Mathf.PI/12f)+.13f)*1.45f);
            Vector3 position=player.transform.position;
            bool dialogue=CampaignConversation.ConsumesInput||WorldLifeServices.ConsumesInput;
            foreach(var pair in townLights)
            {
                bool near=(pair.Key.Center-position).sqrMagnitude<95f*95f;
                Light light=pair.Value;
                light.enabled=near&&night>.12f&&director.IsMissionComplete(pair.Key.Unlock);
                if(light.enabled)light.intensity=.85f*night;
            }
            float best=4.5f*4.5f;
            // Plan all active participants before moving or animating either partner.
            foreach(var r in Residents)
                if(r.Actor&&r.Actor.gameObject.activeSelf&&Time.time>=r.NextPlan&&!dialogue)
                    ChooseRoutine(r,hour,elapsed);
            foreach(var r in Residents)
            {
                if(!r.Actor||!r.Actor.gameObject.activeSelf)continue;
                if(!dialogue){MoveResident(r,player);PerformRoutine(r,player,elapsed);}
                else r.Performance?.SetCivilianPose(CivilPose.Idle);
                float distance=(r.Actor.position-position).sqrMagnitude;
                if(!player.IsInVehicle&&distance<best)
                {
                    best=distance;NearbyDescription=r.Name+" · "+r.Role+"\n"+r.Activity;
                }
            }
        }

#if UNITY_EDITOR
        // Explicit editor acceptance entry point: actual world floor, all assignments and routes.
        // This does not open locked missions or spawn out-of-order gameplay characters.
        private sealed class ReferenceScope : IDisposable
        {
            internal Transform Root;
            public void Dispose(){if(Root)UnityEngine.Object.DestroyImmediate(Root.gameObject);}
        }

        public IDisposable PrepareCourtyardReference(bool social,out Vector3 target,out Vector3 camera)
        {
            target=camera=default;
            VerifyCourtyardRoutes();
            foreach(var r in Residents)
            {
                Resident other=r.Partner;
                if(r.Slot%2!=0||!r.Ready||!other.Ready||
                    (r.Actor&&r.Actor.gameObject.activeSelf)||(other.Actor&&other.Actor.gameObject.activeSelf))continue;
                int a=social?r.Rest:r.Day,b=social?other.Rest:other.Day;
                Vector3 first=r.Court.Nodes[a],second=r.Court.Nodes[b];
                float span=CourtyardNavigation.Flat(first,second);
                if(social&&(span>ResidentRoutineRules.SocialDistance||!r.Court.Clear(first,second,false)))continue;
                if(!social&&span>12f)continue;
                var scope=new ReferenceScope{Root=new GameObject("Editor reference – civic courtyard").transform};
                scope.Root.SetParent(transform,false);
                try
                {
                    if(!r.Court.Ground(first,out first,StoryActorDesign.For(r.Name).Stature)||
                        !r.Court.Ground(second,out second,StoryActorDesign.For(other.Name).Stature))
                        throw new InvalidOperationException("Reference actor feet lack a courtyard surface.");
                    var actorA=StoryActor.Create(scope.Root,r.Name,first,false);
                    var actorB=StoryActor.Create(scope.Root,other.Name,second,false);
                    if(social)
                    {
                        actorA.rotation=Quaternion.LookRotation(first-second);
                        actorB.rotation=Quaternion.LookRotation(second-first);
                        actorA.GetComponent<StoryActorPerformance>().ReferenceCivilianPose(CivilPose.Talk,3.8f);
                        actorB.GetComponent<StoryActorPerformance>().ReferenceCivilianPose(CivilPose.Listen,3.8f);
                    }
                    else
                    {
                        var stationA=new ResidentWorkplace(scope.Root,r.DayTask,r.Court.Nodes[a],r.Town.Center,
                            ResidentRoutineRules.Duty(r.Chapter,r.Slot,false),WorldAtlas.Palette[r.Chapter-1]);
                        var stationB=new ResidentWorkplace(scope.Root,other.DayTask,r.Court.Nodes[b],other.Town.Center,
                            ResidentRoutineRules.Duty(other.Chapter,other.Slot,false),WorldAtlas.Palette[other.Chapter-1]);
                        stationA.Animate(true,3.8f,r.Slot);stationB.Animate(true,3.8f,other.Slot);
                        actorA.rotation=Quaternion.LookRotation(-stationA.Facing);
                        actorB.rotation=Quaternion.LookRotation(-stationB.Facing);
                        actorA.GetComponent<StoryActorPerformance>().ReferenceCivilianPose(ResidentRoutineRules.Pose(ResidentRoutineRules.Duty(r.Chapter,r.Slot,false)),3.8f);
                        actorB.GetComponent<StoryActorPerformance>().ReferenceCivilianPose(ResidentRoutineRules.Pose(ResidentRoutineRules.Duty(other.Chapter,other.Slot,false)),3.8f);
                    }
                    target=(first+second)*.5f+Vector3.up*.45f;
                    Vector3 side=Vector3.Cross(Vector3.up,(second-first).normalized);
                    camera=target+side*Mathf.Max(5.5f,span*1.25f)+Vector3.up*2.35f;
                    Physics.SyncTransforms();
                    return scope;
                }
                catch{scope.Dispose();throw;}
            }
            throw new InvalidOperationException("No suitable grounded civic reference pair.");
        }

        public void VerifyCourtyardRoutes()
        {
            Physics.SyncTransforms();
            int verified=0;
            foreach(var town in settlements.Sites)
            {
                if(!PlanTown(town))throw new InvalidOperationException("No valid six-resident plan: "+town.Name);
                var reserved=new HashSet<int>();
                foreach(var r in Residents.Where(r=>r.Town==town))
                {
                    if(!r.Ready||!reserved.Add(r.Day)||!reserved.Add(r.Night)||!reserved.Add(r.Rest))
                        throw new InvalidOperationException("Duplicate/missing resident plot "+r.Id);
                    foreach(var pair in new[]{(r.Day,r.Night),(r.Night,r.Rest),(r.Rest,r.Day)})
                    {
                        var route=r.Court.Route(pair.Item1,pair.Item2);
                        if(route.Length<2||route[0]!=pair.Item1||route[route.Length-1]!=pair.Item2)
                            throw new InvalidOperationException("Unreachable resident plot "+r.Id);
                        for(int i=1;i<route.Length;i++)
                            if(!r.Court.Clear(r.Court.Nodes[route[i-1]],r.Court.Nodes[route[i]],false))
                                throw new InvalidOperationException("Blocked actual courtyard path "+r.Id);
                    }
                    verified++;
                }
            }
            if(verified!=30)throw new InvalidOperationException("Resident coverage "+verified);
            Debug.Log("SETTLEMENT_COURTYARD_ROUTES_PASS: 30 residents, 90 distinct plots, 90 grounded path checks.");
        }
#endif
    }
}
