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
            internal float RetryAt,ShoulderSign;
            internal StoryActorPerformance Performance;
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

        internal static bool TryRoadGround(Vector3 p,out Vector3 point,float stature=1f)
        {
            point=p;
            // Roads follow the actual terrain; do not reject elevated regions using a fixed y=1.3 limit.
            if(WorldAtlas.Current==null||!WorldAtlas.Current.TryLandscapeGround(p.x,p.z,out var hit)||
                hit.normal.y<.906f||WaterLandscape.Shore(p.x,p.z)<3f)return false;
            point.y=hit.point.y+.73f*stature;
            return true;
        }

        internal static bool RoadClear(Vector3 a,Vector3 b,bool live,Transform own=null)
        {
            bool Blocks(Collider collider)
            {
                if(!collider||collider.isTrigger||(own&&collider.transform.IsChildOf(own)))return false;
                if(live)return true;
                if(collider.attachedRigidbody||collider.GetComponentInParent<TransientCheckpointSurface>())return false;
                return !WildLandscapeStreamer.Instance||!WildLandscapeStreamer.Instance.IsStreamedCollider(collider);
            }
            Vector3 delta=b-a;delta.y=0;
            if(delta.sqrMagnitude>.0001f)
                foreach(var hit in Physics.CapsuleCastAll(a+Vector3.down*.24f,a+Vector3.up*.83f,.34f,delta.normalized,
                    delta.magnitude,~(1<<2),QueryTriggerInteraction.Ignore))
                    if(Blocks(hit.collider))return false;
            foreach(var collider in Physics.OverlapCapsule(b+Vector3.down*.24f,b+Vector3.up*.83f,.34f,
                ~(1<<2),QueryTriggerInteraction.Ignore))
                if(Blocks(collider))return false;
            return true;
        }

        private void Prepare(Journey j)
        {
            j.RetryAt=Time.time+5f;
            var centerline=j.Route.Centerline;
            float length=centerline.Length;
            if(length<65f)return;
            // Follow the actual sampled road spline and its varying tangent, not the endpoint chord.
            // Evaluate both outer shoulders with the original mission-centre clearance.
            var best=new List<Vector3>();float bestSign=0f;
            float stature=StoryActorDesign.For(j.Name).Stature;
            foreach(float offset in new[]{1.05f,-1.05f,2.1f,-2.1f,3.8f,-3.8f})
            {
                var current=new List<Vector3>();
                float margin=Mathf.Min(55f,length*.28f);
                for(float s=margin;s<=length-margin;s+=2.5f)
                {
                    Vector3 middle=RoadSplineMesh.Sample(centerline,s,out var tangent);
                    Vector3 side=Vector3.Cross(Vector3.up,tangent);
                    Vector3 p=middle+side*Mathf.Sign(offset)*(j.Route.HalfWidth+Mathf.Abs(offset));
                    if(director.Catalog.Sites.Any(site=>Vector2.Distance(new Vector2(p.x,p.z),new Vector2(site.Position.x,site.Position.z))<36f)||
                        !TryRoadGround(p,out var ground,stature)||!RoadClear(ground,ground,false)||
                        (current.Count>0&&!RoadClear(current[current.Count-1],ground,false)))
                    {
                        if(current.Count>best.Count){best=new List<Vector3>(current);bestSign=Mathf.Sign(offset);}
                        current.Clear();continue;
                    }
                    current.Add(ground);
                }
                if(current.Count>best.Count){best=current;bestSign=Mathf.Sign(offset);}
            }
            if(best.Count<5)return;
            j.Path.AddRange(best);
            j.CumulativeDistance=new float[best.Count];
            for(int i=1;i<best.Count;i++)
            {
                j.Length+=Vector3.Distance(best[i-1],best[i]);
                j.CumulativeDistance[i]=j.Length;
            }
            j.ShoulderSign=bestSign;
            j.Prepared=true;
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

        private bool CrowdClear(Journey j,Vector3 point,PlayerController player)
        {
            bool Safe(Vector3 other)
            {
                if(Mathf.Abs(point.y-other.y)>2f)return true;
                float distance=CourtyardNavigation.Flat(point,other);
                return distance>=1.05f||(j.Actor&&j.Actor.gameObject.activeSelf&&
                    distance>CourtyardNavigation.Flat(j.Actor.position,other)+.001f);
            }
            if(player&&!Safe(player.transform.position))return false;
            foreach(var other in Journeys)
                if(other!=j&&other.Actor&&other.Actor.gameObject.activeSelf&&!Safe(other.Actor.position))return false;
            return true;
        }

        private void Refresh(PlayerController player)
        {
            bool synced=false;
            Vector3 position=player.transform.position;
            float elapsed=GameManager.Instance.CurrentSave.playTimeSeconds;
            foreach(var j in Journeys)
            {
                bool close=director.IsMissionComplete(j.Unlock)&&(position-j.Midpoint).sqrMagnitude<j.ActivationRadiusSquared;
                if(!close)
                {
                    if(j.Actor)j.Actor.gameObject.SetActive(false);
                    j.PhaseInitialized=false;
                    continue;
                }
                if(!j.Prepared&&Time.time>=j.RetryAt)
                {
                    if(!synced){Physics.SyncTransforms();synced=true;}
                    Prepare(j);
                }
                if(!j.Prepared||j.Path.Count<5)continue;
                bool active=j.Actor&&j.Actor.gameObject.activeSelf;
                float phase=active?j.Phase:ResidentRoutineRules.JourneyPhase(elapsed,j.Length,j.Chapter,j.Id.EndsWith("2")?1:0);
                Vector3 p=active?j.Actor.position:Sample(j,ResidentRoutineRules.JourneyDistance(phase,j.Length),out _);
                float flat=CourtyardNavigation.Flat(position,p);
                if(!ResidentRoutineRules.TravellerNear(flat*flat,active))
                {
                    if(j.Actor)j.Actor.gameObject.SetActive(false);
                    j.PhaseInitialized=false;
                    continue;
                }
                if(active)continue;
                if(!TryRoadGround(p,out p,StoryActorDesign.For(j.Name).Stature))continue;
                if((WildLandscapeStreamer.Instance&&!WildLandscapeStreamer.Instance.SolidsReadyAt(p))||
                    !RoadClear(p,p,true,j.Actor)||!CrowdClear(j,p,player))continue;
                if(!j.Actor)
                {
                    j.Actor=StoryActor.Create(transform,j.Name,p,false);
                    j.Performance=j.Actor.GetComponent<StoryActorPerformance>();
                    var cargo=WorldGenerator.Primitive(PrimitiveType.Cube,j.Cargo,p,new Vector3(.38f,.26f,.26f),WorldAtlas.Palette[j.Chapter-1]);
                    cargo.GetComponent<Collider>().enabled=false;cargo.transform.SetParent(j.Actor,false);
                    cargo.transform.localPosition=new Vector3(0,.35f,-.46f);
                    cargo.transform.localScale=new Vector3(.38f,.26f,.26f);
                    WorldVisuals.ApplySurface(cargo.GetComponent<Renderer>(),WorldVisuals.Surface.Fabric);
                }
                else j.Actor.position=p;
                j.Phase=phase;j.PhaseInitialized=true;
                j.Actor.gameObject.SetActive(true);
                j.Performance?.ResetPose();
                j.Performance?.SetCivilianPose(CivilPose.Carry);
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
            bool dialogue = CampaignConversation.ConsumesInput||WorldLifeServices.ConsumesInput;
            Vector3 position = player.transform.position;
            foreach(var j in Journeys)
            {
                if(!j.Actor||!j.Actor.gameObject.activeSelf||j.Length<1)continue;
                // Deterministic out-and-back journey resumes at the same time after loading.
                if(!j.PhaseInitialized)continue;
                float phase=Mathf.Repeat(j.Phase+1.35f*Time.deltaTime,2*j.Length);
                bool returning=phase>j.Length;
                var p=Sample(j,ResidentRoutineRules.JourneyDistance(phase,j.Length),out Vector3 direction);
                if(returning)direction=-direction;
                if(!dialogue)
                {
                    // Wait for pedestrians or vehicles instead of walking through them.
                    if(TryRoadGround(p,out p,j.Actor.lossyScale.y)&&
                        (!WildLandscapeStreamer.Instance||WildLandscapeStreamer.Instance.SolidsReadyAt(p))&&
                        RoadClear(j.Actor.position,p,true,j.Actor)&&CrowdClear(j,p,player))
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
