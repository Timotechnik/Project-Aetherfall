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
    internal sealed class CivilianTraffic : MonoBehaviour
    {
        internal sealed class Journey
        {
            internal string Id,Unlock,Name,Role,Cargo;
            internal WorldAtlas.Route Route;
            internal int Chapter;
            internal Transform Actor;
            internal readonly List<Vector3> Path=new List<Vector3>();
            internal float Length;
            internal float[] CumulativeDistance;
            internal Vector3 Midpoint;
            internal float ActivationRadiusSquared;
            internal bool Prepared;
            internal bool PhaseInitialized;
            internal float Phase;
        }
        internal static CivilianTraffic Instance{get;private set;}
        internal IReadOnlyList<Journey> Journeys{get;private set;}
        internal string NearbyDescription{get;private set;}
        private CampaignDirector director;
        private float refreshAt;
        internal static IReadOnlyList<Journey> Load(CampaignCatalog catalog,WorldAtlas atlas)
        {
            var asset=Resources.Load<TextAsset>("CivilianJourneys");
            if(!asset)throw new FormatException("Zivile Reiseprofile fehlen.");
            var list=new List<Journey>();var ids=new HashSet<string>();
            foreach(string raw in asset.text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(raw))continue;
                var f=raw.Trim().Split('|');
                if(f.Length!=9||f[0]!="J"||f.Any(string.IsNullOrWhiteSpace)||!ids.Add(f[1]))
                    throw new FormatException("Ungültiges Reiseprofil "+raw);
                int c=int.Parse(f[2],CultureInfo.InvariantCulture);
                var edge=atlas.Routes.SingleOrDefault(r=>r.A.Site.Chapter==c&&r.B.Site.Chapter==c&&
                    ((r.A.Site.Name==f[3]&&r.B.Site.Name==f[4])||(r.A.Site.Name==f[4]&&r.B.Site.Name==f[3])));
                if(edge==null||!catalog.ById.TryGetValue(f[5],out var mission)||mission.Chapter!=c)
                    throw new FormatException("Zivile Reise ohne gültige Route/Freigabe "+f[1]);
                float radius = Vector3.Distance(edge.A.Site.Position, edge.B.Site.Position) * .5f + 130f;
                list.Add(new Journey
                {
                    Id=f[1],Chapter=c,Route=edge,Unlock=f[5],Name=f[6],Role=f[7],Cargo=f[8],
                    Midpoint=(edge.A.Site.Position+edge.B.Site.Position)*.5f,ActivationRadiusSquared=radius*radius
                });
            }
            if(list.Count!=10||list.GroupBy(j=>j.Chapter).Any(g=>g.Count()!=2))
                throw new FormatException("Jede Region braucht zwei zivile Reiseprofile.");
            return list;
        }
        internal void Initialize(CampaignDirector owner,WorldAtlas atlas)
        {
            Instance=this;director=owner;Journeys=Load(owner.Catalog,atlas);
        }
        private void OnDestroy(){if(Instance==this)Instance=null;}

        private static bool Ground(Vector3 p,out Vector3 point)
        {
            point=p;
            if(!Physics.Raycast(new Vector3(p.x,4f,p.z),Vector3.down,out var hit,4.2f,~(1<<2),QueryTriggerInteraction.Ignore)||
                hit.point.y>1.3f||Vector3.Angle(hit.normal,Vector3.up)>25f)return false;
            point.y=hit.point.y+.76f;
            return !Physics.CheckSphere(point+Vector3.up*.25f,.42f,~(1<<2),QueryTriggerInteraction.Ignore);
        }
        private static bool Clear(Vector3 a,Vector3 b)
        {
            Vector3 delta=b-a;delta.y=0;
            return delta.sqrMagnitude<.001f||!Physics.SphereCast(a+Vector3.up*.25f,.33f,delta.normalized,out _,delta.magnitude,~(1<<2),QueryTriggerInteraction.Ignore);
        }
        private void Prepare(Journey j)
        {
            j.Prepared=true;
            Vector3 a=j.Route.A.Site.Position,b=j.Route.B.Site.Position;
            Vector3 d=b-a;d.y=0;float length=d.magnitude;
            if(length<65f)return;
            Vector3 side=Vector3.Cross(Vector3.up,d.normalized);
            // Walk on the shoulder, not the central buggy lane. Keep clear of mission centres.
            var best=new List<Vector3>();
            foreach(float offset in new[]{5f,-5f,7f,-7f})
            {
                var current=new List<Vector3>();
                float margin=Mathf.Min(55f,length*.28f);
                for(float s=margin;s<=length-margin;s+=4f)
                {
                    Vector3 p=a+d.normalized*s+side*offset;
                    if(director.Catalog.Sites.Any(site=>Vector2.Distance(new Vector2(p.x,p.z),new Vector2(site.Position.x,site.Position.z))<36f)||
                        !Ground(p,out var ground)||(current.Count>0&&!Clear(current[current.Count-1],ground)))
                    {
                        if(current.Count>best.Count)best=new List<Vector3>(current);
                        current.Clear();continue;
                    }
                    current.Add(ground);
                }
                if(current.Count>best.Count)best=current;
            }
            if(best.Count<5)return;
            j.Path.AddRange(best);
            j.CumulativeDistance = new float[best.Count];
            for (int i = 1; i < best.Count; i++)
            {
                j.Length += Vector3.Distance(best[i - 1], best[i]);
                j.CumulativeDistance[i] = j.Length;
            }
        }
        private static Vector3 Sample(Journey j,float distance,out Vector3 direction)
        {
            int next = Array.BinarySearch(j.CumulativeDistance, distance);
            if (next < 0) next = ~next;
            next = Mathf.Clamp(next, 1, j.Path.Count - 1);
            Vector3 a = j.Path[next - 1], b = j.Path[next];
            float previous = j.CumulativeDistance[next - 1];
            float length = j.CumulativeDistance[next] - previous;
            direction = (b - a).normalized;
            return Vector3.Lerp(a, b, Mathf.Clamp01((distance - previous) / Mathf.Max(.01f, length)));
        }

        private void Refresh(PlayerController player)
        {
            bool synced = false;
            Vector3 position = player.transform.position;
            foreach(var j in Journeys)
            {
                bool close = director.IsMissionComplete(j.Unlock) && (position - j.Midpoint).sqrMagnitude < j.ActivationRadiusSquared;
                if(!close)
                {
                    if(j.Actor)j.Actor.gameObject.SetActive(false);
                    if(j.Path.Count==0)j.Prepared=false;
                    continue;
                }
                if (!j.Prepared)
                {
                    if (!synced) { Physics.SyncTransforms(); synced = true; }
                    Prepare(j);
                }
                if(j.Path.Count<5)continue;
                if(!j.Actor)j.Actor=StoryActor.Create(transform,j.Name,j.Path[0],false);
                if(!j.Actor.gameObject.activeSelf)j.PhaseInitialized=false;
                j.Actor.gameObject.SetActive(true);
            }
            refreshAt=Time.time+1.3f;
        }
        private void Update()
        {
            NearbyDescription=null;
            var player=PlayerController.Instance;var game=GameManager.Instance;
            if(!player||!game||!game.HasStarted||Time.timeScale==0||player.currentHealth<=0)return;
            if(Time.time>=refreshAt)Refresh(player);
            float best=6f*6f;
            bool dialogue = CampaignConversation.ConsumesInput;
            Vector3 position = player.transform.position;
            foreach(var j in Journeys)
            {
                if(!j.Actor||!j.Actor.gameObject.activeSelf||j.Length<1)continue;
                // Deterministic out-and-back journey resumes at the same time after loading.
                if(!j.PhaseInitialized)
                {
                    j.Phase=Mathf.Repeat(game.CurrentSave.playTimeSeconds*1.35f+j.Chapter*43f+(j.Id.EndsWith("2")?31f:0),2*j.Length);
                    j.Actor.position=Sample(j,j.Phase>j.Length?2*j.Length-j.Phase:j.Phase,out _);
                    j.PhaseInitialized=true;
                }
                float phase=Mathf.Repeat(j.Phase+1.35f*Time.deltaTime,2*j.Length);
                bool returning=phase>j.Length;
                var p=Sample(j,returning?2*j.Length-phase:phase,out Vector3 direction);
                if(returning)direction=-direction;
                if(!dialogue)
                {
                    // Wait for pedestrians or vehicles instead of walking through them.
                    if(Clear(j.Actor.position,p))
                    {
                        j.Actor.position=p;
                        j.Phase=phase;
                    }
                    direction.y=0;
                    if(direction.sqrMagnitude>.01f)j.Actor.rotation=Quaternion.RotateTowards(j.Actor.rotation,Quaternion.LookRotation(-direction),140f*Time.deltaTime);
                }
                float squared=(j.Actor.position-position).sqrMagnitude;
                if(squared<best&&!player.IsInVehicle)
                {
                    best=squared;NearbyDescription=j.Name+" · "+j.Role+"\n"+j.Cargo;
                }
            }
        }
    }
}
