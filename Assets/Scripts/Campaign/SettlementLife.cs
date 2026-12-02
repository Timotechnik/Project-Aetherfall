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
        }
        internal static SettlementLife Instance {get;private set;}
        internal IReadOnlyList<Resident> Residents {get;private set;}
        internal string NearbyDescription {get;private set;}
        private CampaignDirector director;
        private float refreshAt;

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
        private void Refresh(PlayerController player)
        {
            Physics.SyncTransforms();
            foreach(var resident in Residents)
            {
                bool near=(resident.Town.Center-player.transform.position).sqrMagnitude<115f*115f;
                bool allowed=director.IsMissionComplete(resident.Town.Unlock)&&director.IsMissionComplete(resident.Unlock);
                if(!near||!allowed)
                {
                    if(resident.Actor)resident.Actor.gameObject.SetActive(false);
                    continue;
                }
                if(!resident.Ready&&!Plan(resident))continue; // safe omission if no traversable courtyard remains
                if(!resident.Actor)
                    resident.Actor=StoryActor.Create(transform,resident.Name,resident.Rest,false);
                resident.Actor.gameObject.SetActive(true);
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
            float best=4.5f*4.5f;
            foreach(var r in Residents)
            {
                if(!r.Actor||!r.Actor.gameObject.activeSelf)continue;
                if(Time.time>=r.NextPlan)
                {
                    float adjusted=Mathf.Repeat(hour+r.Shift*.22f,24f);
                    bool day=adjusted>=6&&adjusted<18;
                    bool rest=adjusted>=12&&adjusted<13.4f||adjusted>=1&&adjusted<4&&r.Shift%3!=0;
                    r.Target=rest?r.Rest:day?r.Day:r.Night;
                    r.Activity=rest?"Kurze Ruhepause":day?r.DayTask:r.NightTask;
                    r.NextPlan=Time.time+2f;
                }
                if(!CampaignConversation.ConsumesInput)
                {
                    Vector3 delta=r.Target-r.Actor.position;delta.y=0;
                    if(delta.sqrMagnitude>.16f&&Clear(r.Actor.position,r.Target))
                    {
                        Vector3 dir=delta.normalized;
                        var next=Vector3.MoveTowards(r.Actor.position,new Vector3(r.Target.x,r.Actor.position.y,r.Target.z),1.25f*Time.deltaTime);
                        if(Ground(next,out var onGround))
                        {
                            r.Actor.position=onGround;
                            r.Actor.rotation=Quaternion.RotateTowards(r.Actor.rotation,Quaternion.LookRotation(-dir),120f*Time.deltaTime);
                        }
                    }
                    else if(delta.sqrMagnitude<.16f)
                    {
                        // Small work motions without activating the speaker animation.
                        Vector3 look=r.Town.Center-r.Actor.position;look.y=0;
                        if(look.sqrMagnitude>.1f)r.Actor.rotation=Quaternion.RotateTowards(r.Actor.rotation,Quaternion.LookRotation(-look),45f*Time.deltaTime);
                    }
                }
                float distance=(r.Actor.position-player.transform.position).sqrMagnitude;
                if(!player.IsInVehicle&&distance<best)
                {
                    best=distance;NearbyDescription=r.Name+" · "+r.Role+"\n"+r.Activity;
                }
            }
        }
    }
}
