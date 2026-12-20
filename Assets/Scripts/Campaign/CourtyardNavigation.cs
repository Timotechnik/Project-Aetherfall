using System;
using System.Collections.Generic;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    // Public courtyard only. Nodes use the actual constructed floor collider, not roofs, shelves
    // or a guessed world height. Static plans ignore moving actors; live steps do not.
    internal sealed class CourtyardNavigation
    {
        internal readonly List<Vector3> Nodes=new List<Vector3>();
        internal readonly float[,] Edges;
        private readonly int[] components;
        private readonly List<Vector3> fixtures=new List<Vector3>();
        private readonly Collider floor;
        private readonly SettlementDefinition town;
        private const float BodyRadius=.38f;
        private const int StaticMask=~(1<<2);
        private const float Height=.73f;

        internal CourtyardNavigation(SettlementDefinition town,Collider floor)
        {
            this.town=town;this.floor=floor;
            for(int z=-15;z<=-3;z+=3)
            for(int x=-18;x<=18;x+=3)
            {
                if(town.Visits.Exists(v=>Flat(v.Offset,new Vector3(x,0,z))<3.8f))continue;
                if(Ground(town.Center+new Vector3(x,0,z),out Vector3 p)&&Free(p,false))
                    Nodes.Add(p);
            }
            Edges=new float[Nodes.Count,Nodes.Count];
            for(int a=0;a<Nodes.Count;a++)
            for(int b=a+1;b<Nodes.Count;b++)
            {
                float distance=Flat(Nodes[a],Nodes[b]);
                if(distance>4.3f||distance<.1f||!Clear(Nodes[a],Nodes[b],false))continue;
                Edges[a,b]=Edges[b,a]=distance;
            }
            components=new int[Nodes.Count];
            for(int i=0;i<components.Length;i++)components[i]=-1;
            var queue=new Queue<int>();
            for(int i=0;i<components.Length;i++)
            {
                if(components[i]>=0)continue;
                components[i]=i;queue.Enqueue(i);
                while(queue.Count>0)
                {
                    int a=queue.Dequeue();
                    for(int b=0;b<components.Length;b++)
                        if(Edges[a,b]>0f&&components[b]<0){components[b]=i;queue.Enqueue(b);}
                }
            }
        }

        internal static float Flat(Vector3 a,Vector3 b)
        {
            float x=a.x-b.x,z=a.z-b.z;
            return Mathf.Sqrt(x*x+z*z);
        }

        internal bool Ground(Vector3 query,out Vector3 point,float stature=1f)
        {
            point=query;
            Vector3 local=query-town.Center;
            if(!floor||Mathf.Abs(local.x)>19f||local.z< -16f||local.z> -2f)return false;
            if(!floor.Raycast(new Ray(new Vector3(query.x,town.Center.y+7f,query.z),Vector3.down),out var hit,12f)||
                hit.normal.y<.92f)return false;
            point.y=hit.point.y+Height*stature;
            return true;
        }

        private bool Blocks(Collider collider,bool live,Transform own)
        {
            if(!collider||collider==floor||collider.isTrigger||
                (own&&collider.transform.IsChildOf(own)))return false;
            if(live)return true;
            if(collider.attachedRigidbody||collider.GetComponentInParent<TransientCheckpointSurface>())return false;
            return !WildLandscapeStreamer.Instance||!WildLandscapeStreamer.Instance.IsStreamedCollider(collider);
        }

        internal bool Free(Vector3 p,bool live,Transform own=null)
        {
            foreach(var fixture in fixtures)
                if(ResidentRoutineRules.CrossesFixture(p.x,p.z,p.x,p.z,fixture.x,fixture.z))return false;
            foreach(var collider in Physics.OverlapCapsule(p+Vector3.down*.25f,p+Vector3.up*.83f,BodyRadius,
                StaticMask,QueryTriggerInteraction.Ignore))
                if(Blocks(collider,live,own))return false;
            return true;
        }

        internal bool Clear(Vector3 a,Vector3 b,bool live,Transform own=null)
        {
            foreach(var fixture in fixtures)
                if(ResidentRoutineRules.CrossesFixture(a.x,a.z,b.x,b.z,fixture.x,fixture.z))return false;
            Vector3 d=b-a;d.y=0f;
            if(d.sqrMagnitude>.0001f)
                foreach(var hit in Physics.CapsuleCastAll(a+Vector3.down*.25f,a+Vector3.up*.83f,BodyRadius,d.normalized,
                    d.magnitude,StaticMask,QueryTriggerInteraction.Ignore))
                    if(Blocks(hit.collider,live,own))return false;
            return Free(b,live,own);
        }

        internal void ReserveFixture(int anchor)
        {
            Vector3 p=Nodes[anchor];
            fixtures.Add(p+Vector3.right*Mathf.Sign(p.x-town.Center.x)*.88f);
        }

        internal void FinishFixtures()
        {
            for(int a=0;a<Nodes.Count;a++)
            for(int b=a+1;b<Nodes.Count;b++)
                if(Edges[a,b]>0f&&!Clear(Nodes[a],Nodes[b],false))Edges[a,b]=Edges[b,a]=0f;
        }

        internal int Nearest(Vector3 p,bool live,Transform own=null)
        {
            int best=-1;float distance=float.PositiveInfinity;
            for(int i=0;i<Nodes.Count;i++)
            {
                float d=Flat(Nodes[i],p);
                if(d>=distance||d>6f||!Clear(p,Nodes[i],live,own))continue;
                best=i;distance=d;
            }
            return best;
        }

        internal int[] Route(int start,int goal,bool[] blocked=null)=>ResidentRoutineRules.Route(Edges,start,goal,blocked);

        // All anchors are reserved in stable ID order before a resident may be activated.
        internal bool SelectAnchors(int slot,HashSet<int> reserved,int partnerRest,
            out int day,out int night,out int rest,int layout=0)
        {
            day=night=rest=-1;
            float side=(slot<3?-1f:1f)*(layout%2==0?1f:-1f);
            float lane=side*(7f+((slot%3+layout/2)%3)*4.5f);
            var order=new List<int>();
            for(int i=0;i<Nodes.Count;i++)
            {
                Vector3 p=Nodes[i]-town.Center;
                if(Mathf.Abs(p.x)<5.5f||reserved.Contains(i))continue;
                // Keep work fixtures clear of the main central route and individual visit stations.
                if(!Ground(Nodes[i]+Vector3.right*Mathf.Sign(p.x)*.85f,out var prop)||!Free(prop,false))continue;
                order.Add(i);
            }
            order.Sort((a,b)=>{
                Vector3 want=town.Center+new Vector3(lane,0,-6f);
                int cmp=Flat(Nodes[a],want).CompareTo(Flat(Nodes[b],want));
                return cmp!=0?cmp:a.CompareTo(b);
            });
            foreach(int a in order)
            {
                int bestNight=-1;float score=float.PositiveInfinity;
                foreach(int b in order)
                {
                    if(a==b||Flat(Nodes[a],Nodes[b])<5f||components[a]!=components[b])continue;
                    float d=Flat(Nodes[b],town.Center+new Vector3(lane,0,-15f));
                    if(d<score){score=d;bestNight=b;}
                }
                if(bestNight<0)continue;
                int bestRest=-1;score=float.PositiveInfinity;
                for(int c=0;c<Nodes.Count;c++)
                {
                    if(c==a||c==bestNight||reserved.Contains(c)||Mathf.Abs(Nodes[c].x-town.Center.x)<5.5f||
                        components[a]!=components[c])continue;
                    float d=partnerRest>=0?Flat(Nodes[c],Nodes[partnerRest]):Flat(Nodes[c],town.Center+new Vector3(lane,0,-9f));
                    if(d<score){score=d;bestRest=c;}
                }
                if(bestRest<0)continue;
                day=a;night=bestNight;rest=bestRest;
                reserved.Add(day);reserved.Add(night);reserved.Add(rest);
                return true;
            }
            return false;
        }
    }
}
