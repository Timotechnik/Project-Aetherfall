using System;
using System.Collections.Generic;

namespace Aetherfall.Campaign
{
    internal enum CivilDuty { Meter, Repair, Sort, Carry, Patrol, Care, Garden, Radio, Log }
    internal enum CivilRoutine { DayWork, NightWork, Rest, Social, WeatherPause }
    internal enum CivilPose { Idle, Inspect, Repair, Sort, Carry, Care, Garden, Radio, Talk, Listen }

    internal static class ResidentRoutineRules
    {
        // Explicit profile order matches the six authored resident IDs in each chapter.
        private static readonly CivilDuty[,] Day = {
            {CivilDuty.Meter,CivilDuty.Repair,CivilDuty.Sort,CivilDuty.Meter,CivilDuty.Carry,CivilDuty.Patrol},
            {CivilDuty.Repair,CivilDuty.Meter,CivilDuty.Carry,CivilDuty.Care,CivilDuty.Radio,CivilDuty.Log},
            {CivilDuty.Sort,CivilDuty.Log,CivilDuty.Repair,CivilDuty.Patrol,CivilDuty.Sort,CivilDuty.Log},
            {CivilDuty.Meter,CivilDuty.Care,CivilDuty.Meter,CivilDuty.Garden,CivilDuty.Carry,CivilDuty.Sort},
            {CivilDuty.Care,CivilDuty.Meter,CivilDuty.Care,CivilDuty.Repair,CivilDuty.Garden,CivilDuty.Log}
        };
        private static readonly CivilDuty[,] Night = {
            {CivilDuty.Carry,CivilDuty.Log,CivilDuty.Log,CivilDuty.Meter,CivilDuty.Sort,CivilDuty.Patrol},
            {CivilDuty.Repair,CivilDuty.Sort,CivilDuty.Log,CivilDuty.Care,CivilDuty.Radio,CivilDuty.Log},
            {CivilDuty.Sort,CivilDuty.Log,CivilDuty.Meter,CivilDuty.Meter,CivilDuty.Sort,CivilDuty.Log},
            {CivilDuty.Meter,CivilDuty.Patrol,CivilDuty.Log,CivilDuty.Meter,CivilDuty.Log,CivilDuty.Patrol},
            {CivilDuty.Patrol,CivilDuty.Meter,CivilDuty.Care,CivilDuty.Radio,CivilDuty.Sort,CivilDuty.Log}
        };

        internal const float EnterRadius=115f, RetainRadius=145f;
        internal const float SocialDistance=3.6f;
        internal static bool ValidId(string id,int chapter,out int slot)
        {
            slot=-1;
            if(chapter<1||chapter>5||id==null||id.Length!=4||id[0]!='P'||
                id[1]!='0'+chapter||id[2]!='-'||id[3]<'1'||id[3]>'6')return false;
            slot=id[3]-'1';
            return true;
        }
        internal static CivilDuty Duty(int chapter,int slot,bool night)
        {
            if(chapter<1||chapter>5||slot<0||slot>=6)throw new ArgumentOutOfRangeException();
            return (night?Night:Day)[chapter-1,slot];
        }
        internal static int Partner(int slot) => slot^1;
        internal static float Wrap(float hour) => hour-(float)Math.Floor(hour/24f)*24f;
        internal static bool OnShift(float hour,int shift)
        {
            float adjusted=Wrap(hour+shift*.22f);
            return adjusted>=6f&&adjusted<18f;
        }
        internal static bool WeatherHold(float storm,bool holding)
        {
            if(float.IsNaN(storm)||float.IsInfinity(storm))return true;
            return storm>=(holding?.58f:.82f);
        }
        internal static CivilRoutine Routine(float hour,int shift,int slot,CivilDuty duty,bool weatherHold)
        {
            if(float.IsNaN(hour)||float.IsInfinity(hour)||slot<0||slot>=6)return CivilRoutine.Rest;
            float time=Wrap(hour);
            float pair=slot/2;
            if(weatherHold&&(duty==CivilDuty.Carry||duty==CivilDuty.Patrol||duty==CivilDuty.Garden))
                return CivilRoutine.WeatherPause;
            // Each pair shares a meeting period; pairs use staggered windows.
            float lunch=11.6f+pair*.5f,evening=17.8f+pair*.45f;
            if(time>=lunch&&time<lunch+.55f||time>=evening&&time<evening+.50f)
                return CivilRoutine.Social;
            float adjusted=Wrap(time+shift*.22f);
            if(adjusted>=1f&&adjusted<4f&&slot!=5)return CivilRoutine.Rest;
            return OnShift(time,shift)?CivilRoutine.DayWork:CivilRoutine.NightWork;
        }
        internal static bool MobileDuty(CivilDuty duty) => duty==CivilDuty.Carry||duty==CivilDuty.Patrol;
        internal static bool AlternateLeg(float elapsed,int slot) =>
            !float.IsNaN(elapsed)&&!float.IsInfinity(elapsed)&&elapsed>=0f&&((int)Math.Floor((elapsed+slot*7f)/45f)&1)!=0;
        internal static bool SpeakingTurn(float elapsed,int slot) =>
            !float.IsNaN(elapsed)&&!float.IsInfinity(elapsed)&&((int)Math.Floor(Math.Max(0f,elapsed)/3.2f)&1)==(slot&1);
        internal static CivilPose Pose(CivilDuty duty)
        {
            switch(duty)
            {
                case CivilDuty.Meter:case CivilDuty.Log:return CivilPose.Inspect;
                case CivilDuty.Repair:return CivilPose.Repair;
                case CivilDuty.Sort:return CivilPose.Sort;
                case CivilDuty.Carry:return CivilPose.Carry;
                case CivilDuty.Care:return CivilPose.Care;
                case CivilDuty.Garden:return CivilPose.Garden;
                case CivilDuty.Radio:return CivilPose.Radio;
                default:return CivilPose.Idle;
            }
        }
        internal static bool ResidentNear(float distanceSquared,bool active) =>
            distanceSquared>=0f&&distanceSquared<=(active?RetainRadius*RetainRadius:EnterRadius*EnterRadius);

        internal const float TravellerEnter=105f,TravellerRetain=135f,TravellerMinimum=12f;
        internal static float JourneyPhase(float elapsed,float length,int chapter,int variant)
        {
            if(!(length>0f)||float.IsInfinity(length)||float.IsNaN(elapsed)||float.IsInfinity(elapsed))return 0f;
            float cycle=length*2f;
            float value=Math.Max(0f,elapsed)*1.35f+chapter*43f+variant*31f;
            return value-(float)Math.Floor(value/cycle)*cycle;
        }
        internal static float JourneyDistance(float phase,float length) => phase<=length?phase:2f*length-phase;
        internal static bool TravellerNear(float distanceSquared,bool active) =>
            distanceSquared>=0f&&distanceSquared<=(active?TravellerRetain*TravellerRetain:TravellerEnter*TravellerEnter)&&
            (active||distanceSquared>=TravellerMinimum*TravellerMinimum);

        // Slab intersection with the padded rectangular bench footprint.
        internal static bool CrossesFixture(float ax,float az,float bx,float bz,float cx,float cz)
        {
            float t0=0f,t1=1f;
            bool Axis(float start,float end,float min,float max)
            {
                float d=end-start;
                if(Math.Abs(d)<.00001f)return start>=min&&start<=max;
                float lo=(min-start)/d,hi=(max-start)/d;
                if(lo>hi){float swap=lo;lo=hi;hi=swap;}
                t0=Math.Max(t0,lo);t1=Math.Min(t1,hi);
                return t0<=t1;
            }
            return Axis(ax,bx,cx-.65f,cx+.65f)&&Axis(az,bz,cz-.89f,cz+.89f);
        }

        // A small deterministic weighted graph. Negative, zero and non-finite costs are not edges.
        // Ties use the authored node order, so geometry/loading order cannot influence the result.
        internal static int[] Route(float[,] edges,int start,int goal,bool[] blocked=null)
        {
            if(edges==null)return Array.Empty<int>();
            int count=edges.GetLength(0);
            if(edges.GetLength(1)!=count||start<0||start>=count||goal<0||goal>=count||
                (blocked!=null&&blocked.Length!=count))return Array.Empty<int>();
            if(blocked!=null&&blocked[goal]&&start!=goal)return Array.Empty<int>();
            var distance=new float[count];var visited=new bool[count];var previous=new int[count];
            for(int i=0;i<count;i++){distance[i]=float.PositiveInfinity;previous[i]=-1;}
            distance[start]=0;
            for(int step=0;step<count;step++)
            {
                int next=-1;
                for(int i=0;i<count;i++)
                    if(!visited[i]&&(i==start||blocked==null||!blocked[i])&&
                        (next<0||distance[i]<distance[next]))next=i;
                if(next<0||float.IsInfinity(distance[next]))break;
                if(next==goal)
                {
                    var path=new List<int>();
                    for(int i=goal;i>=0;i=previous[i])path.Add(i);
                    path.Reverse();return path.ToArray();
                }
                visited[next]=true;
                for(int i=0;i<count;i++)
                {
                    float cost=edges[next,i];
                    if(visited[i]||blocked!=null&&blocked[i]||!(cost>0f)||float.IsInfinity(cost))continue;
                    float candidate=distance[next]+cost;
                    if(candidate<distance[i]){distance[i]=candidate;previous[i]=next;}
                }
            }
            return Array.Empty<int>();
        }
    }
}
