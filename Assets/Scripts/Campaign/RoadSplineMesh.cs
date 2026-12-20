using System;
using System.Collections.Generic;
using Aetherfall.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.Campaign
{
    public readonly struct RoadCenterline
    {
        public readonly Vector3[] Points;
        public readonly float[] ArcLengths;
        public float Length=>ArcLengths==null||ArcLengths.Length==0?0f:ArcLengths[ArcLengths.Length-1];

        public RoadCenterline(Vector3[] points,float[] arcLengths)
        {
            Points=points;
            ArcLengths=arcLengths;
        }
    }

    public static class RoadSplineMesh
    {
        public static RoadCenterline Resample(Vector3 start,Vector3 end,float lateralOffset,
            Func<float,float,float> heightSampler,float maximumStep=1f,float surfaceOffset=.035f)
        {
            if(!WorldSurfaceSampler.Finite(lateralOffset)||!WorldSurfaceSampler.Finite(maximumStep)||maximumStep<=0f||
               !WorldSurfaceSampler.Finite(surfaceOffset))throw new ArgumentOutOfRangeException(nameof(maximumStep));
            Vector3 delta=end-start;
            delta.y=0f;
            if(delta.sqrMagnitude<1e-4f)throw new ArgumentException("Road endpoints must have distinct horizontal positions.");
            Vector3 side=Vector3.Cross(Vector3.up,delta.normalized).normalized;
            Vector3 firstControl=start+delta/3f+side*lateralOffset;
            Vector3 secondControl=end-delta/3f-side*lateralOffset;
            int coarseSegments=Mathf.Max(24,Mathf.CeilToInt(delta.magnitude/Mathf.Min(2f,maximumStep)));
            var coarse=new Vector3[coarseSegments+1];
            var coarseLengths=new float[coarse.Length];
            for(int i=0;i<coarse.Length;i++)
            {
                float t=i/(float)coarseSegments;
                coarse[i]=Bezier(start,firstControl,secondControl,end,t);
                if(heightSampler!=null)
                {
                    float terrain=heightSampler(coarse[i].x,coarse[i].z);
                    if(WorldSurfaceSampler.Finite(terrain))coarse[i].y=terrain+surfaceOffset;
                }
                if(i>0)coarseLengths[i]=coarseLengths[i-1]+Vector3.Distance(coarse[i],coarse[i-1]);
            }
            float total=coarseLengths[coarseLengths.Length-1];
            if(!WorldSurfaceSampler.Finite(total)||total<1e-3f)throw new ArgumentException("Road spline has zero arc length.");
            int count=Mathf.Max(2,Mathf.CeilToInt(total/maximumStep)+1);
            var points=new Vector3[count];
            var arcLengths=new float[count];
            int segment=1;
            for(int i=0;i<count;i++)
            {
                float distance=Mathf.Min(i*maximumStep,total);
                while(segment<coarseLengths.Length-1&&coarseLengths[segment]<distance)segment++;
                float span=coarseLengths[segment]-coarseLengths[segment-1];
                float fraction=span>1e-6f?(distance-coarseLengths[segment-1])/span:0f;
                Vector3 point=Vector3.Lerp(coarse[segment-1],coarse[segment],Mathf.Clamp01(fraction));
                if(heightSampler!=null)
                {
                    float terrain=heightSampler(point.x,point.z);
                    if(WorldSurfaceSampler.Finite(terrain))point.y=terrain+surfaceOffset;
                }
                else point.y+=surfaceOffset;
                points[i]=point;
                arcLengths[i]=distance;
            }
            points[points.Length-1].x=end.x;
            points[points.Length-1].z=end.z;
            if(heightSampler!=null)
            {
                float endHeight=heightSampler(end.x,end.z);
                if(WorldSurfaceSampler.Finite(endHeight))points[points.Length-1].y=endHeight+surfaceOffset;
            }
            arcLengths[arcLengths.Length-1]=total;
            return new RoadCenterline(points,arcLengths);
        }

        public static Mesh BuildSurface(RoadCenterline centerline,float halfWidth,float crown=.065f)
        {
            if(!WorldSurfaceSampler.Finite(halfWidth)||halfWidth<=0f||!WorldSurfaceSampler.Finite(crown)||crown<0f)
                throw new ArgumentOutOfRangeException(nameof(halfWidth));
            return BuildRibbon(centerline,new[]{-halfWidth,-halfWidth*.75f,-halfWidth*.5f,-halfWidth*.25f,0f,halfWidth*.25f,halfWidth*.5f,halfWidth*.75f,halfWidth},
                new[]{0f,crown*.4375f,crown*.75f,crown*.9375f,crown,crown*.9375f,crown*.75f,crown*.4375f,0f},
                new[]{0,1,1,2,2,3,3,4,4,5,5,6,6,7,7,8},"Spline asphalt",null);
        }

        public static Mesh BuildSurface(RoadCenterline centerline,float halfWidth,float crown,
            Func<float,float,float> heightSampler)
        {
            if(!WorldSurfaceSampler.Finite(halfWidth)||halfWidth<=0f||!WorldSurfaceSampler.Finite(crown)||crown<0f)
                throw new ArgumentOutOfRangeException(nameof(halfWidth));
            return BuildRibbon(centerline,new[]{-halfWidth,-halfWidth*.75f,-halfWidth*.5f,-halfWidth*.25f,0f,halfWidth*.25f,halfWidth*.5f,halfWidth*.75f,halfWidth},
                new[]{0f,crown*.4375f,crown*.75f,crown*.9375f,crown,crown*.9375f,crown*.75f,crown*.4375f,0f},
                new[]{0,1,1,2,2,3,3,4,4,5,5,6,6,7,7,8},"Spline asphalt",heightSampler);
        }

        public static Mesh BuildShoulders(RoadCenterline centerline,float halfWidth,float shoulderWidth,
            Func<float,float,float> heightSampler)
        {
            if(!WorldSurfaceSampler.Finite(halfWidth)||halfWidth<=0f||
               !WorldSurfaceSampler.Finite(shoulderWidth)||shoulderWidth<=0f)
                throw new ArgumentOutOfRangeException(nameof(shoulderWidth));
            return BuildRibbon(centerline,
                new[]{-halfWidth-shoulderWidth,-halfWidth-shoulderWidth*.66f,-halfWidth-shoulderWidth*.33f,-halfWidth,halfWidth,halfWidth+shoulderWidth*.33f,halfWidth+shoulderWidth*.66f,halfWidth+shoulderWidth},
                new[]{-.025f,-.018f,-.009f,0f,0f,-.009f,-.018f,-.025f},new[]{0,1,1,2,2,3,4,5,5,6,6,7},"Spline gravel shoulders",heightSampler);
        }

        public static Mesh BuildJunction(Vector3 center,IReadOnlyList<Vector2> outwardDirections,
            IReadOnlyList<float> halfWidths,Func<float,float,float> heightSampler,float crown=.065f)
        {
            if(outwardDirections==null||halfWidths==null||outwardDirections.Count<2||
               outwardDirections.Count!=halfWidths.Count||!WorldSurfaceSampler.Finite(crown)||crown<0f)
                throw new ArgumentException("A road junction requires at least two valid approaches.");
            var points=new List<Vector2>(outwardDirections.Count*2);
            for(int i=0;i<outwardDirections.Count;i++)
            {
                Vector2 direction=outwardDirections[i].normalized;
                float halfWidth=halfWidths[i];
                if(direction.sqrMagnitude<.99f||!WorldSurfaceSampler.Finite(halfWidth)||halfWidth<=0f)
                    throw new ArgumentException("Road junction approaches need finite directions and widths.");
                Vector2 right=new Vector2(direction.y,-direction.x)*halfWidth;
                points.Add(new Vector2(center.x,center.z)+right);
                points.Add(new Vector2(center.x,center.z)-right);
                Vector2 approach=new Vector2(center.x,center.z)+direction*Mathf.Min(halfWidth,.75f);
                points.Add(approach+right);
                points.Add(approach-right);
            }
            points.Sort((a,b)=>a.x==b.x?a.y.CompareTo(b.y):a.x.CompareTo(b.x));
            var lower=new List<Vector2>();
            foreach(Vector2 point in points)
            {
                while(lower.Count>=2&&Cross(lower[lower.Count-2],lower[lower.Count-1],point)<=1e-5f)
                    lower.RemoveAt(lower.Count-1);
                lower.Add(point);
            }
            var upper=new List<Vector2>();
            for(int i=points.Count-1;i>=0;i--)
            {
                Vector2 point=points[i];
                while(upper.Count>=2&&Cross(upper[upper.Count-2],upper[upper.Count-1],point)<=1e-5f)
                    upper.RemoveAt(upper.Count-1);
                upper.Add(point);
            }
            lower.RemoveAt(lower.Count-1);
            upper.RemoveAt(upper.Count-1);
            lower.AddRange(upper);
            lower.Reverse();
            if(lower.Count<3)throw new ArgumentException("Road junction hull is degenerate.");

            // Subdivide the perimeter and radial profile so the junction follows terrain
            // rather than bridging it with a single large triangle fan.
            var perimeter=new List<Vector2>();
            for(int i=0;i<lower.Count;i++)
            {
                Vector2 a=lower[i],b=lower[(i+1)%lower.Count];
                int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(a,b)/.5f));
                for(int j=0;j<steps;j++)perimeter.Add(Vector2.Lerp(a,b,j/(float)steps));
            }
            const int rings=8;
            int n=perimeter.Count;
            var vertices=new Vector3[1+n*rings];
            var uv=new Vector2[vertices.Length];
            float centerHeight=heightSampler!=null?heightSampler(center.x,center.z):center.y;
            if(!WorldSurfaceSampler.Finite(centerHeight))centerHeight=center.y;
            vertices[0]=new Vector3(center.x,centerHeight+crown,center.z);
            uv[0]=new Vector2(center.x/6f,center.z/6f);
            Vector2 origin=new Vector2(center.x,center.z);
            for(int ring=1;ring<=rings;ring++)
            for(int i=0;i<n;i++)
            {
                float t=ring/(float)rings;
                Vector2 point=Vector2.Lerp(origin,perimeter[i],t);
                float terrain=heightSampler!=null?heightSampler(point.x,point.y):centerHeight;
                if(!WorldSurfaceSampler.Finite(terrain))terrain=centerHeight;
                int index=1+(ring-1)*n+i;
                vertices[index]=new Vector3(point.x,terrain+Mathf.Lerp(crown,.008f,t*t),point.y);
                uv[index]=new Vector2(point.x/6f,point.y/6f);
            }
            var triangles=new List<int>(n*(rings*2-1)*3);
            for(int i=0;i<n;i++)
            {
                int next=(i+1)%n;
                triangles.Add(0);triangles.Add(1+i);triangles.Add(1+next);
                for(int ring=1;ring<rings;ring++)
                {
                    int a=1+(ring-1)*n+i,b=1+(ring-1)*n+next,c=a+n,d=b+n;
                    triangles.Add(a);triangles.Add(c);triangles.Add(b);
                    triangles.Add(b);triangles.Add(c);triangles.Add(d);
                }
            }
            var mesh=new Mesh{name="Triangulated existing-road junction",indexFormat=vertices.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.vertices=vertices;
            mesh.uv=uv;
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Vector3 Sample(RoadCenterline centerline,float distance,out Vector3 tangent)
        {
            if(centerline.Points==null||centerline.ArcLengths==null||centerline.Points.Length<2||
               centerline.Points.Length!=centerline.ArcLengths.Length)throw new ArgumentException("Invalid road centerline.");
            distance=Mathf.Clamp(distance,0f,centerline.Length);
            int segment=Array.BinarySearch(centerline.ArcLengths,distance);
            if(segment<0)segment=~segment;
            segment=Mathf.Clamp(segment,1,centerline.ArcLengths.Length-1);
            float span=centerline.ArcLengths[segment]-centerline.ArcLengths[segment-1];
            float t=span>1e-6f?(distance-centerline.ArcLengths[segment-1])/span:0f;
            tangent=centerline.Points[segment]-centerline.Points[segment-1];
            tangent.y=0f;
            if(tangent.sqrMagnitude<1e-8f)throw new ArgumentException("Road sample has a vertical tangent.");
            tangent.Normalize();
            return Vector3.Lerp(centerline.Points[segment-1],centerline.Points[segment],Mathf.Clamp01(t));
        }

        private static Mesh BuildRibbon(RoadCenterline centerline,float[] offsets,float[] profileHeights,
            int[] connectedBands,string name,Func<float,float,float> heightSampler)
        {
            if(centerline.Points==null||centerline.ArcLengths==null||centerline.Points.Length<2||
               centerline.Points.Length!=centerline.ArcLengths.Length||offsets==null||profileHeights==null||
               offsets.Length!=profileHeights.Length||offsets.Length<2||connectedBands==null||connectedBands.Length%2!=0)
                throw new ArgumentException("Invalid road ribbon input.");
            int rows=offsets.Length,count=centerline.Points.Length;
            var vertices=new Vector3[count*rows];
            var uv=new Vector2[vertices.Length];
            var triangles=new List<int>((count-1)*connectedBands.Length*3);
            for(int i=0;i<count;i++)
            {
                Vector3 forward=centerline.Points[Mathf.Min(i+1,count-1)]-
                    centerline.Points[Mathf.Max(i-1,0)];
                forward.y=0f;
                if(forward.sqrMagnitude<1e-8f)throw new ArgumentException("Road spline contains a vertical or reversed tangent.");
                Vector3 right=Vector3.Cross(Vector3.up,forward.normalized).normalized;
                for(int row=0;row<rows;row++)
                {
                    int index=i*rows+row;
                    Vector3 point=centerline.Points[i]+right*offsets[row];
                    float terrain=heightSampler!=null?heightSampler(point.x,point.z):centerline.Points[i].y;
                    point.y=(WorldSurfaceSampler.Finite(terrain)?terrain:centerline.Points[i].y)+profileHeights[row];
                    vertices[index]=point;
                    float u=(offsets[row]-offsets[0])/Mathf.Max(1e-5f,offsets[rows-1]-offsets[0]);
                    uv[index]=new Vector2(u,centerline.ArcLengths[i]/6f);
                }
            }
            for(int i=0;i<count-1;i++)
            for(int band=0;band<connectedBands.Length;band+=2)
            {
                int first=connectedBands[band],last=connectedBands[band+1];
                if(first<0||last!=first+1||last>=rows)throw new ArgumentException("Road ribbon bands must be adjacent rows.");
                int a=i*rows+first,b=a+1,c=a+rows,d=c+1;
                triangles.Add(a);triangles.Add(c);triangles.Add(b);
                triangles.Add(b);triangles.Add(c);triangles.Add(d);
            }
            var mesh=new Mesh
            {
                name=name,
                indexFormat=vertices.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16
            };
            mesh.vertices=vertices;
            mesh.uv=uv;
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 Bezier(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t)
        {
            float oneMinus=1f-t;
            return oneMinus*oneMinus*oneMinus*a+3f*oneMinus*oneMinus*t*b+
                3f*oneMinus*t*t*c+t*t*t*d;
        }

        private static float Cross(Vector2 a,Vector2 b,Vector2 c) =>
            (b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
    }
}