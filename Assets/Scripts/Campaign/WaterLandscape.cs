using System.Collections.Generic;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal static class WaterLandscape
    {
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

        internal static float Level(float x) => 1.65f + 1.2f*Mathf.InverseLerp(-900f,-410f,x)
            + 1.65f*Mathf.InverseLerp(-190f,305f,x);

        internal static float Bed(float original,float level,float shore)
        {
            if (shore>=32f) return original;
            float bed = Mathf.Max(.56f,level+shore*.105f);
            return Mathf.Lerp(bed,original,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(20f,32f,shore)));
        }

        internal static Mesh Build(Vector3[] ground,float[] shore,int width,int rows)
        {
            var vertices = new List<Vector3>();
            var depth = new List<Vector2>();
            var indices = new List<int>();
            var polygon = new Vector4[4];
            for(int z=0;z<rows;z++)
            for(int x=0;x<width-1;x++)
            {
                int a=z*width+x,b=a+1,c=a+width,d=c+1;
                Triangle(a,c,b);
                Triangle(b,c,d);
            }
            var mesh = new Mesh { name="Südliches Gewässernetz" };
            if(vertices.Count>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices); mesh.SetUVs(0,depth); mesh.SetTriangles(indices,0);
            mesh.RecalculateBounds();
            return mesh;

            Vector4 Sample(int i)
            {
                Vector3 p=ground[i];
                float level=Level(p.x);
                return new Vector4(p.x,level,p.z,level-p.y);
            }

            void Triangle(int a,int b,int c)
            {
                if(shore[a]>=0 && shore[b]>=0 && shore[c]>=0) return;
                int count=0;
                void Edge(int from,int to)
                {
                    bool wet=shore[from]<0;
                    if(wet) polygon[count++]=Sample(from);
                    if(wet==(shore[to]<0)) return;
                    Vector4 p=Sample(from),q=Sample(to);
                    // Intersect the actual sloping bed triangle with the local water plane.
                    polygon[count++]=Vector4.Lerp(p,q,p.w/(p.w-q.w));
                }
                Edge(a,b); Edge(b,c); Edge(c,a);
                int start=vertices.Count;
                for(int i=0;i<count;i++)
                {
                    Vector4 p=polygon[i];
                    vertices.Add(new Vector3(p.x,p.y,p.z));
                    depth.Add(new Vector2(Mathf.Max(0,p.w),0));
                }
                indices.Add(start); indices.Add(start+1); indices.Add(start+2);
                if(count==4){indices.Add(start); indices.Add(start+2); indices.Add(start+3);}
            }
        }
    }
}
