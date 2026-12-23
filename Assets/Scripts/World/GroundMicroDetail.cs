using System.Collections.Generic;
using Aetherfall.Campaign;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aetherfall.World
{
    // Bounded near-camera 3D gravel and leaf litter, not individual colliders or actors.
    [RequireComponent(typeof(MeshFilter),typeof(MeshRenderer))]
    public sealed class GroundMicroDetail : MonoBehaviour
    {
        private const float Cell=4f;
        private const int Candidates=12;
        private static GroundMicroDetail instance;
        private Mesh mesh;
        private Material material;
        private Vector2Int center=new Vector2Int(int.MinValue,int.MinValue);
        private readonly List<Vector3> vertices=new List<Vector3>(8192);
        private readonly List<Color> colors=new List<Color>(8192);
        private readonly List<int> indices=new List<int>(24000);

        private void Awake()
        {
            instance=this;
            mesh=new Mesh{name="Near-camera grounded gravel and leaf litter"};
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh=mesh;
            Shader shader=Resources.Load<Shader>("GroundClutter");
            if(!shader)throw new System.InvalidOperationException("GroundClutter shader missing.");
            material=new Material(shader){name="Ground micro-relief"};
            var renderer=GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
        private void OnDestroy()
        {
            if(instance==this)instance=null;
            if(mesh)Destroy(mesh);if(material)Destroy(material);
        }
        private void LateUpdate()
        {
            Camera camera=Camera.main;
            if(camera)Refresh(camera.transform.position);
        }
        public static void RefreshForCamera(Vector3 position)
        {
            if(instance)instance.Refresh(position);
        }
        private void Refresh(Vector3 position)
        {
            if(!mesh)return;
            var renderer=GetComponent<MeshRenderer>();
            if(!WorldAtlas.Height(position.x,position.z,out float ground)||position.y-ground>12f)
            {
                renderer.enabled=false;return;
            }
            renderer.enabled=true;
            var next=new Vector2Int(Mathf.FloorToInt(position.x/Cell),Mathf.FloorToInt(position.z/Cell));
            if(next==center)return;
            center=next;vertices.Clear();colors.Clear();indices.Clear();
            int radius=WorldRenderRange.LegacyMode?2:3;
            for(int j=-radius;j<=radius;j++)
            for(int i=-radius;i<=radius;i++)
            {
                int x=center.x+i,z=center.y+j;
                var random=new System.Random(unchecked(90123^x*73856093^z*19349663));
                for(int k=0;k<Candidates;k++)
                {
                    float wx=(x+(float)random.NextDouble())*Cell,wz=(z+(float)random.NextDouble())*Cell;
                    float chance=(float)random.NextDouble(),choice=(float)random.NextDouble();
                    float size=.016f+(float)random.NextDouble()*.038f;
                    float angle=(float)random.NextDouble()*Mathf.PI*2f;
                    if(!WorldAtlas.SampleSurface(wx,wz,out var s)||s.RoadMask>.12f||
                        s.ShoreDistance<1.5f||s.Normal.y<.72f)continue;
                    float leaves=s.Materials.ForestFloor*.92f+s.Materials.Ground.z*.05f;
                    float stone=s.Materials.Secondary.y*.88f+s.Materials.Ground.w*.27f+s.Materials.Ground.x*.12f;
                    if(chance>leaves+stone)continue;
                    Vector3 p=new Vector3(wx,s.Height,wz);
                    Vector3 n=s.Normal.normalized;
                    Vector3 tangent=Vector3.ProjectOnPlane(new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle)),n).normalized;
                    Vector3 side=Vector3.Cross(n,tangent);
                    if(choice<leaves/Mathf.Max(.001f,leaves+stone))
                        Leaf(p,n,tangent,side,size);
                    else Stone(p,n,tangent,side,size,random);
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
        }
        private void Point(Vector3 p,Color c)
        {
            vertices.Add(transform.InverseTransformPoint(p));colors.Add(c);
        }
        private void Triangle(int a,int b,int c)
        {
            indices.Add(a);indices.Add(b);indices.Add(c);
        }
        private void Leaf(Vector3 p,Vector3 n,Vector3 t,Vector3 s,float size)
        {
            int k=vertices.Count;
            Color c=new Color(.20f,.105f,.041f);
            p+=n*.003f;
            Point(p-t*size,c);Point(p-s*size*.42f,c);
            Point(p+t*size*1.4f+n*.004f,c);Point(p+s*size*.38f,c);
            Point(p+n*.007f,new Color(.25f,.14f,.055f));
            for(int i=0;i<4;i++)Triangle(k+i,k+(i+1)%4,k+4);
        }
        private void Stone(Vector3 p,Vector3 n,Vector3 t,Vector3 s,float size,System.Random random)
        {
            int k=vertices.Count;const int sides=6;
            float tint=.17f+(float)random.NextDouble()*.13f;
            Color c=new Color(tint,tint*.94f,tint*.85f);
            for(int i=0;i<sides;i++)
            {
                float a=i*Mathf.PI*2f/sides,r=size*(.72f+(float)random.NextDouble()*.42f);
                Vector3 rim=t*Mathf.Cos(a)*r+s*Mathf.Sin(a)*r*.75f;
                Point(p+rim-n*.004f,c);
            }
            for(int i=0;i<sides;i++)
            {
                Vector3 rim=transform.TransformPoint(vertices[k+i])-p;
                Point(p+rim*.62f+n*size*.50f,c);
            }
            Point(p+n*size*.65f,c);
            for(int i=0;i<sides;i++)
            {
                int j=(i+1)%sides;
                Triangle(k+i,k+j,k+sides+i);
                Triangle(k+j,k+sides+j,k+sides+i);
                Triangle(k+sides+i,k+sides+j,k+sides*2);
            }
        }
    }
}
