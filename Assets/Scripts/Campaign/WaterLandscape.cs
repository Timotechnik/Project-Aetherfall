using System.Collections.Generic;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    public enum WaterTraversalState { Dry, Wading, Swimming }

    public static class WaterLandscape
    {
        private const int HighQualityCoastSubdivisions=3;
        private const float Gravity=9.81f;
        private const float LongWavelength=15f,ShortWavelength=5.5f;
        private static float MainChannel(float x) =>
            -725f + 32f*Mathf.Sin(x*.009f) + 10f*Mathf.Sin(x*.022f);

        private static float Basin(float x,float z,float cx,float cz,float rx,float rz) =>
            (new Vector2((x-cx)/rx,(z-cz)/rz).magnitude-1f)*Mathf.Min(rx,rz);

        // Negative inside the water. Overlapping basins and channels form a single shoreline.
        internal static float Shore(float x,float z)
        {
            if (z > -400f || x > 580f) return 1000f;
            float riverX = Mathf.Clamp(x,-1040f,425f);
            float river = new Vector2(x-riverX,z-MainChannel(riverX)).magnitude - 19f;
            float t = Mathf.Clamp01((x+635f)/335f);
            float tributaryZ = Mathf.Lerp(MainChannel(-635f),-600f,t) + Mathf.Sin(t*2f*Mathf.PI)*19f;
            float tributary = new Vector2(x-Mathf.Lerp(-635f,-300f,t),z-tributaryZ).magnitude-15f;
            float bay = Basin(x,z,-1175f,-725f,260f,168f) + 8f*Mathf.Sin(z*.039f);
            float uplandLake = Basin(x,z,425f,MainChannel(425f),111f,58f) + 3f*Mathf.Sin(x*.056f);
            float reedLake = Basin(x,z,-300f,-600f,85f,46f) + 3f*Mathf.Sin(x*.071f);
            return Mathf.Min(Mathf.Min(river,tributary),Mathf.Min(bay,Mathf.Min(uplandLake,reedLake)));
        }

        private static float RiverLevel(float x) => 1.65f + 1.2f*Mathf.InverseLerp(-900f,-410f,x)
            + 1.65f*Mathf.InverseLerp(-190f,305f,x);

        public static float RiverLevelAt(float x) => RiverLevel(x);
        internal static float Level(float x) => RiverLevel(x);

        public static float WaterLevel(float x,float z)
        {
            if(Basin(x,z,-1175f,-725f,260f,168f)<0f)return RiverLevel(-900f);
            if(Basin(x,z,425f,MainChannel(425f),111f,58f)<0f)return RiverLevel(425f);
            if(Basin(x,z,-300f,-600f,85f,46f)<0f)return RiverLevel(-300f);
            return RiverLevel(x);
        }

        public static WaterTraversalState AdvanceTraversalState(WaterTraversalState current,bool inWater,float immersion)
        {
            if(!inWater)return WaterTraversalState.Dry;
            if(current==WaterTraversalState.Swimming&&immersion>.55f)return WaterTraversalState.Swimming;
            if(immersion>=.70f)return WaterTraversalState.Swimming;
            return WaterTraversalState.Wading;
        }

        public static float SurfaceHeight(float x,float z,float time,float depth,Vector4 wind) =>
            WaterLevel(x,z)+WaveHeight(x,z,time,depth,wind);

        public static float WaveHeight(float x,float z,float time,float depth,Vector4 wind)
        {
            WaveProfile(x,z,time,depth,wind,out float height,out _);
            return height;
        }

        public static Vector3 WaveNormal(float x,float z,float time,float depth,Vector4 wind)
        {
            WaveProfile(x,z,time,depth,wind,out _,out Vector3 normal);
            return normal;
        }

        private static void WaveProfile(float x,float z,float time,float depth,Vector4 wind,
            out float height,out Vector3 normal)
        {
            Vector2 direction=new Vector2(wind.x,wind.y);
            if(direction.sqrMagnitude<1e-6f)direction=new Vector2(.6f,.8f);
            direction.Normalize();
            Vector2 across=new Vector2(-direction.y,direction.x);
            Vector2 longDirection=(direction*.9f+across*.4358899f).normalized;
            Vector2 shortDirection=(-direction*.5f+across*.8660254f).normalized;
            float longK=2f*Mathf.PI/LongWavelength,shortK=2f*Mathf.PI/ShortWavelength;
            float longOmega=Mathf.Sqrt(Gravity*longK),shortOmega=Mathf.Sqrt(Gravity*shortK);
            float windStrength=Mathf.Clamp01(wind.z),storm=Mathf.Clamp01(wind.w),depthFade=Mathf.Clamp01(depth);
            float longAmplitude=(.035f+.045f*windStrength+.11f*storm)*depthFade;
            float shortAmplitude=(.012f+.018f*windStrength+.045f*storm)*depthFade;
            float longPhase=longK*Vector2.Dot(new Vector2(x,z),longDirection)-longOmega*time;
            float shortPhase=shortK*Vector2.Dot(new Vector2(x,z),shortDirection)-shortOmega*time;
            float longSine=Mathf.Sin(longPhase),shortSine=Mathf.Sin(shortPhase);
            float longSlope=longAmplitude*longK*Mathf.Cos(longPhase);
            float shortSlope=shortAmplitude*shortK*Mathf.Cos(shortPhase);
            Vector2 rippleDirection=(direction*.72f+across*.693974f).normalized;
            float rippleK=2f*Mathf.PI/1.7f;
            float rippleAmplitude=(.004f+.009f*windStrength+.012f*storm)*depthFade;
            float ripplePhase=rippleK*Vector2.Dot(new Vector2(x,z),rippleDirection)-Mathf.Sqrt(Gravity*rippleK)*time;
            float rippleSlope=rippleAmplitude*rippleK*Mathf.Cos(ripplePhase);
            height=longAmplitude*longSine+shortAmplitude*shortSine+rippleAmplitude*Mathf.Sin(ripplePhase);
            Vector2 slope=longSlope*longDirection+shortSlope*shortDirection+rippleSlope*rippleDirection;
            normal=new Vector3(-slope.x,1f,-slope.y).normalized;
        }

        internal static float Bed(float original,float level,float shore)
        {
            if (shore>=32f) return original;
            float bankSlope=Mathf.Lerp(.075f,.135f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-15f,8f,shore)));
            float bed = Mathf.Max(.56f,level+shore*bankSlope);
            return Mathf.Lerp(bed,original,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(20f,32f,shore)));
        }

        internal static Mesh Build(Vector3[] ground,float[] shore,int width,int rows)
        {
            int subdivisions=WorldRenderRange.LegacyMode?1:HighQualityCoastSubdivisions;
            int fineWidth=(width-1)*subdivisions+1;
            int fineRows=rows*subdivisions;
            var fineGround=new Vector3[fineWidth*(fineRows+1)];
            var fineShore=new float[fineGround.Length];
            for(int z=0;z<=fineRows;z++)
            for(int x=0;x<fineWidth;x++)
            {
                float sourceX=(float)x/subdivisions,sourceZ=(float)z/subdivisions;
                int x0=Mathf.Min(Mathf.FloorToInt(sourceX),width-2),z0=Mathf.Min(Mathf.FloorToInt(sourceZ),rows-1);
                float tx=sourceX-x0,tz=sourceZ-z0;
                int a=z0*width+x0,b=a+1,c=a+width,d=c+1;
                int index=z*fineWidth+x;
                Vector3 near=Vector3.Lerp(ground[a],ground[b],tx),far=Vector3.Lerp(ground[c],ground[d],tx);
                Vector3 point=Vector3.Lerp(near,far,tz);
                point.y=tx+tz<=1f
                    ? ground[a].y*(1f-tx-tz)+ground[b].y*tx+ground[c].y*tz
                    : ground[d].y*(tx+tz-1f)+ground[b].y*(1f-tz)+ground[c].y*(1f-tx);
                fineGround[index]=point;
                // Evaluate the actual curved shoreline at each refined vertex.
                // Clip against the triangulated terrain as well to avoid water over dry banks.
                fineShore[index]=Mathf.Max(Shore(point.x,point.z),(point.y-WaterLevel(point.x,point.z))/.105f);
            }
            var vertices = new List<Vector3>();
            var depth = new List<Vector2>();
            var indices = new List<int>();
            var polygon = new Vector4[4];
            var polygonShore = new float[4];
            for(int z=0;z<fineRows;z++)
            for(int x=0;x<fineWidth-1;x++)
            {
                int a=z*fineWidth+x,b=a+1,c=a+fineWidth,d=c+1;
                Triangle(a,c,b);
                Triangle(b,c,d);
            }
            var mesh = new Mesh { name=subdivisions>1?"Südliches Gewässernetz – verfeinerte Ufer":"Südliches Gewässernetz" };
            if(vertices.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetUVs(0,depth); mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;

            Vector4 Sample(int i)
            {
                Vector3 p=fineGround[i];
                float level=WaterLevel(p.x,p.z);
                return new Vector4(p.x,level,p.z,level-p.y);
            }

            void Triangle(int a,int b,int c)
            {
                if(fineShore[a]>=0 && fineShore[b]>=0 && fineShore[c]>=0) return;
                int count=0;
                void Edge(int from,int to)
                {
                    bool wet=fineShore[from]<0;
                    if(wet)
                    {
                        polygon[count]=Sample(from);
                        polygonShore[count++]=Mathf.Max(0f,-fineShore[from]);
                    }
                    if(wet==(fineShore[to]<0)) return;
                    float t=fineShore[from]/(fineShore[from]-fineShore[to]);
                    polygon[count]=Vector4.Lerp(Sample(from),Sample(to),t);
                    polygonShore[count++]=0f;
                }
                Edge(a,b); Edge(b,c); Edge(c,a);
                int start=vertices.Count;
                for(int i=0;i<count;i++)
                {
                    Vector4 p=polygon[i];
                    vertices.Add(new Vector3(p.x,p.y,p.z));
                    depth.Add(new Vector2(Mathf.Max(0,p.w),polygonShore[i]));
                }
                indices.Add(start); indices.Add(start+1); indices.Add(start+2);
                if(count==4){indices.Add(start); indices.Add(start+2); indices.Add(start+3);}
            }
        }
    }
}
