using System;
using UnityEngine;

namespace Aetherfall.World
{
    public readonly struct SurfaceMaterialWeights
    {
        public readonly Vector4 Ground;
        public readonly Vector4 Secondary;
        public readonly float ForestFloor;

        public SurfaceMaterialWeights(Vector4 ground,Vector4 secondary,float forestFloor)
        {
            Ground=ground;
            Secondary=secondary;
            ForestFloor=forestFloor;
        }

        public float Sum => Ground.x+Ground.y+Ground.z+Ground.w+
            Secondary.x+Secondary.y+Secondary.z+Secondary.w+ForestFloor;
    }

    public readonly struct WorldSurfaceSample
    {
        public readonly float Height;
        public readonly SurfaceMaterialWeights Materials;
        public readonly float Moisture;
        public readonly Vector3 Normal;
        public readonly float RoadMask;
        public readonly float VegetationDensity;
        public readonly float ShoreDistance;

        public WorldSurfaceSample(float height,SurfaceMaterialWeights materials,float moisture,
            Vector3 normal,float roadMask,float vegetationDensity,float shoreDistance)
        {
            Height=height;
            Materials=materials;
            Moisture=moisture;
            Normal=normal;
            RoadMask=roadMask;
            VegetationDensity=vegetationDensity;
            ShoreDistance=shoreDistance;
        }
    }

    public static class WorldSurfaceSampler
    {
        public const float ReferenceSectorMinX=50f,ReferenceSectorMinZ=590f,ReferenceSectorSize=240f;
        private const float ReferenceSectorFade=12f;

        public static float ReferenceBlend(float x,float z)
        {
            if(!Finite(x)||!Finite(z))return 0f;
            float localX=x-ReferenceSectorMinX,localZ=z-ReferenceSectorMinZ;
            if(localX<0f||localX>ReferenceSectorSize||localZ<0f||localZ>ReferenceSectorSize)return 0f;
            float edge=Mathf.Min(Mathf.Min(localX,ReferenceSectorSize-localX),
                Mathf.Min(localZ,ReferenceSectorSize-localZ));
            return Mathf.SmoothStep(0f,1f,edge/ReferenceSectorFade);
        }

        public static bool ApplyConservativeErosion(float[] heights,float[] protection,float[] blend,
            float[] materialTransport,int width,int rows,float spacing,float talusSlope=.35f,
            float rate=.04f,int iterations=2)
        {
            if(heights==null||protection==null||blend==null||materialTransport==null||width<2||rows<1||
               !Finite(spacing)||spacing<=0f||!Finite(talusSlope)||talusSlope<0f||
               !Finite(rate)||rate<0f||rate>.5f||iterations<1||iterations>8)return false;
            long requiredLong=(long)width*(rows+1);
            if(requiredLong>int.MaxValue||heights.Length<requiredLong||protection.Length<requiredLong||
               blend.Length<requiredLong||materialTransport.Length<requiredLong)return false;
            int required=(int)requiredLong;
            for(int i=0;i<required;i++)
                if(!Finite(heights[i])||!Finite(protection[i])||!Finite(blend[i])||!Finite(materialTransport[i]))return false;

            var heightDelta=new float[required];
            var transportDelta=new float[required];
            for(int iteration=0;iteration<iterations;iteration++)
            {
                Array.Clear(heightDelta,0,required);
                Array.Clear(transportDelta,0,required);
                for(int z=0;z<=rows;z++)
                for(int x=0;x<width;x++)
                {
                    int index=z*width+x;
                    if(x+1<width)AccumulateTransfer(index,index+1,heights,protection,blend,
                        heightDelta,transportDelta,spacing,talusSlope,rate);
                    if(z+1<=rows)AccumulateTransfer(index,index+width,heights,protection,blend,
                        heightDelta,transportDelta,spacing,talusSlope,rate);
                }
                for(int i=0;i<required;i++)
                {
                    heights[i]+=heightDelta[i];
                    materialTransport[i]+=transportDelta[i];
                    if(!Finite(heights[i])||!Finite(materialTransport[i]))return false;
                }
            }
            return true;
        }

        private static void AccumulateTransfer(int first,int second,float[] heights,float[] protection,
            float[] blend,float[] heightDelta,float[] transportDelta,float spacing,float talusSlope,float rate)
        {
            if(protection[first]>.5f||protection[second]>.5f)return;
            float sharedBlend=Mathf.Min(Mathf.Clamp01(blend[first]),Mathf.Clamp01(blend[second]));
            if(sharedBlend<=0f)return;
            float difference=heights[first]-heights[second];
            float excess=Mathf.Abs(difference)-talusSlope*spacing;
            if(excess<=0f)return;
            float transfer=Mathf.Min(.08f,excess*rate)*sharedBlend;
            float signed=difference>0f?transfer:-transfer;
            heightDelta[first]-=signed;
            heightDelta[second]+=signed;
            transportDelta[first]-=signed;
            transportDelta[second]+=signed;
        }

        public static SurfaceMaterialWeights NormalizeWeights(SurfaceMaterialWeights weights)
        {
            Vector4 ground=weights.Ground;
            Vector4 secondary=weights.Secondary;
            float forestFloor=weights.ForestFloor;
            if(!Finite(ground.x)||!Finite(ground.y)||!Finite(ground.z)||!Finite(ground.w)||
               !Finite(secondary.x)||!Finite(secondary.y)||!Finite(secondary.z)||!Finite(secondary.w)||
               !Finite(forestFloor))
                return DefaultWeights();

            ground=new Vector4(Mathf.Max(0f,ground.x),Mathf.Max(0f,ground.y),
                Mathf.Max(0f,ground.z),Mathf.Max(0f,ground.w));
            secondary=new Vector4(Mathf.Max(0f,secondary.x),Mathf.Max(0f,secondary.y),
                Mathf.Max(0f,secondary.z),Mathf.Max(0f,secondary.w));
            forestFloor=Mathf.Max(0f,forestFloor);
            float total=ground.x+ground.y+ground.z+ground.w+
                secondary.x+secondary.y+secondary.z+secondary.w+forestFloor;
            if(!Finite(total)||total<=1e-6f)return DefaultWeights();
            return new SurfaceMaterialWeights(ground/total,secondary/total,forestFloor/total);
        }

        public static Vector3 SurfaceNormal(Func<float,float,float> height,float x,float z,float step=.25f)
        {
            if(height==null)throw new ArgumentNullException(nameof(height));
            if(!Finite(step)||step<=0f)throw new ArgumentOutOfRangeException(nameof(step));
            float left=height(x-step,z),right=height(x+step,z);
            float near=height(x,z-step),far=height(x,z+step);
            if(!Finite(left)||!Finite(right)||!Finite(near)||!Finite(far))
                throw new InvalidOperationException("Terrain height must be finite when computing a surface normal.");
            return new Vector3(left-right,2f*step,near-far).normalized;
        }

        public static bool TrySample(Vector3[] vertices,Color[] groundWeights,Color[] secondaryWeights,
            float[] forestFloorWeights,float[] moisture,float[] roadMask,float[] vegetationDensity,
            float[] shoreDistance,int width,int rows,float grid,float minX,float minZ,float x,float z,
            out WorldSurfaceSample sample,float normalStep=.25f)
        {
            sample=default;
            if(vertices==null||groundWeights==null||secondaryWeights==null||forestFloorWeights==null||
               moisture==null||roadMask==null||vegetationDensity==null||shoreDistance==null||
               width<2||rows<1||!Finite(grid)||grid<=0f||!Finite(minX)||!Finite(minZ)||
               !Finite(x)||!Finite(z)||!Finite(normalStep)||normalStep<=0f)
                return false;
            long required=(long)width*(rows+1);
            if(required>int.MaxValue||vertices.Length<required||groundWeights.Length<required||
               secondaryWeights.Length<required||forestFloorWeights.Length<required||moisture.Length<required||
               roadMask.Length<required||vegetationDensity.Length<required||shoreDistance.Length<required)
                return false;

            float maxX=minX+(width-1)*grid,maxZ=minZ+rows*grid;
            if(x<minX||x>maxX||z<minZ||z>maxZ)return false;
            if(!TryLocate(x,z,width,rows,grid,minX,minZ,out int a,out int b,out int c,out int d,out float u,out float v))
                return false;

            float height=Interpolate(vertices[a].y,vertices[b].y,vertices[c].y,vertices[d].y,u,v);
            Color ground=Interpolate(groundWeights[a],groundWeights[b],groundWeights[c],groundWeights[d],u,v);
            Color secondary=Interpolate(secondaryWeights[a],secondaryWeights[b],secondaryWeights[c],secondaryWeights[d],u,v);
            float forestFloor=Interpolate(forestFloorWeights[a],forestFloorWeights[b],forestFloorWeights[c],forestFloorWeights[d],u,v);
            float wetness=Interpolate(moisture[a],moisture[b],moisture[c],moisture[d],u,v);
            float road=Interpolate(roadMask[a],roadMask[b],roadMask[c],roadMask[d],u,v);
            float meadow=Interpolate(vegetationDensity[a],vegetationDensity[b],vegetationDensity[c],vegetationDensity[d],u,v);
            float shore=Interpolate(shoreDistance[a],shoreDistance[b],shoreDistance[c],shoreDistance[d],u,v);
            if(!Finite(height)||!Finite(forestFloor)||!Finite(wetness)||!Finite(road)||!Finite(meadow)||!Finite(shore))
                return false;

            float x0=Mathf.Max(minX,x-normalStep),x1=Mathf.Min(maxX,x+normalStep);
            float z0=Mathf.Max(minZ,z-normalStep),z1=Mathf.Min(maxZ,z+normalStep);
            if(x1<=x0||z1<=z0||!TryHeight(vertices,width,rows,grid,minX,minZ,x0,z,out float hLeft)||
               !TryHeight(vertices,width,rows,grid,minX,minZ,x1,z,out float hRight)||
               !TryHeight(vertices,width,rows,grid,minX,minZ,x,z0,out float hNear)||
               !TryHeight(vertices,width,rows,grid,minX,minZ,x,z1,out float hFar))
                return false;
            Vector3 normal=new Vector3(hLeft-hRight,x1-x0,hNear-hFar).normalized;
            if(!Finite(normal.x)||!Finite(normal.y)||!Finite(normal.z)||normal.sqrMagnitude<.99f)return false;

            SurfaceMaterialWeights advanced=NormalizeWeights(new SurfaceMaterialWeights(
                new Vector4(ground.r,ground.g,ground.b,ground.a),
                new Vector4(secondary.r,secondary.g,secondary.b,secondary.a),forestFloor));
            // The same nine-channel ground surface is used across the whole small world.
            // ReferenceBlend remains the independent erosion/vegetation reference gate.
            float asphalt=Mathf.Max(Mathf.Clamp01(road),advanced.Secondary.w);
            float natural=advanced.Sum-advanced.Secondary.w;
            float scale=(1f-asphalt)/Mathf.Max(1e-6f,natural);
            var materials=natural>1e-6f
                ?new SurfaceMaterialWeights(advanced.Ground*scale,
                    new Vector4(advanced.Secondary.x*scale,advanced.Secondary.y*scale,advanced.Secondary.z*scale,asphalt),
                    advanced.ForestFloor*scale)
                :new SurfaceMaterialWeights(new Vector4(1f-asphalt,0f,0f,0f),new Vector4(0f,0f,0f,asphalt),0f);
            sample=new WorldSurfaceSample(height,materials,Mathf.Clamp01(wetness),normal,
                Mathf.Clamp01(road),Mathf.Clamp01(meadow),shore);
            return true;
        }

        private static bool TryHeight(Vector3[] vertices,int width,int rows,float grid,float minX,float minZ,
            float x,float z,out float height)
        {
            height=0f;
            if(!TryLocate(x,z,width,rows,grid,minX,minZ,out int a,out int b,out int c,out int d,out float u,out float v))
                return false;
            height=Interpolate(vertices[a].y,vertices[b].y,vertices[c].y,vertices[d].y,u,v);
            return Finite(height);
        }

        private static bool TryLocate(float x,float z,int width,int rows,float grid,float minX,float minZ,
            out int a,out int b,out int c,out int d,out float u,out float v)
        {
            a=b=c=d=0;
            u=v=0f;
            float gx=(x-minX)/grid,gz=(z-minZ)/grid;
            if(!Finite(gx)||!Finite(gz)||gx<0f||gz<0f||gx>width-1||gz>rows)return false;
            int ix=Mathf.Min(Mathf.FloorToInt(gx),width-2);
            int iz=Mathf.Min(Mathf.FloorToInt(gz),rows-1);
            u=gx-ix;
            v=gz-iz;
            a=iz*width+ix;
            b=a+1;
            c=a+width;
            d=c+1;
            return true;
        }

        private static float Interpolate(float a,float b,float c,float d,float u,float v) => u+v<=1f
            ?a*(1f-u-v)+b*u+c*v
            :d*(u+v-1f)+b*(1f-v)+c*(1f-u);

        private static Color Interpolate(Color a,Color b,Color c,Color d,float u,float v) => u+v<=1f
            ?a*(1f-u-v)+b*u+c*v
            :d*(u+v-1f)+b*(1f-v)+c*(1f-u);

        private static SurfaceMaterialWeights DefaultWeights() =>
            new SurfaceMaterialWeights(new Vector4(1f,0f,0f,0f),Vector4.zero,0f);

        public static bool Finite(float value) => !float.IsNaN(value)&&!float.IsInfinity(value);
    }
}