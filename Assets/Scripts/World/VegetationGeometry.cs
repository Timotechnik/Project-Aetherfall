using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aetherfall.World
{
    internal sealed class VegetationGeometry
    {
        internal enum LeafForm { Oval, OakLobed, MaplePalmate, BirchSerrated, Needle, Petal }
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> indices = new List<int>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<Vector2> surfaceMask = new List<Vector2>();
        private readonly List<Vector2Int> seamPairs = new List<Vector2Int>();
        private readonly float referenceMaterialBlend;
        private static readonly Dictionary<int, Mesh[]> models = new Dictionary<int, Mesh[]>();
        private static readonly Color[] RegionalBark =
        {
            new Color(.34f,.27f,.20f), new Color(.40f,.39f,.36f), new Color(.31f,.25f,.18f),
            new Color(.28f,.30f,.32f), new Color(.30f,.23f,.16f)
        };
        private static readonly Color[] RegionalFoliage =
        {
            new Color(.26f,.46f,.18f), new Color(.32f,.52f,.20f), new Color(.22f,.40f,.16f),
            new Color(.28f,.44f,.24f), new Color(.24f,.43f,.17f)
        };
        private static readonly float[] RegionalLean = { .16f, .05f, .10f, .04f, .08f };
        private static readonly float[] RegionalSpread = { 1.28f, .88f, 1.38f, .72f, 1.10f };
        private static readonly float[] RegionalStature = { .05f, .12f, -.02f, .22f, .02f };
        private static readonly int[] RegionalBranches = { 8, 6, 8, 5, 7 };
        private static Material material;
        internal int VertexCount => vertices.Count;
        internal VegetationGeometry() : this(0f) { }
        internal VegetationGeometry(float referenceMaterialBlend=0f)
        {
            this.referenceMaterialBlend=Mathf.Clamp01(referenceMaterialBlend);
        }
        internal static Material Material
        {
            get
            {
                if(material) return material;
                material = new Material(Resources.Load<Shader>("Vegetation")) { enableInstancing = true };
                material.SetTexture("_BarkTex", WorldVisuals.SurfaceTexture(WorldVisuals.Surface.Bark));
                material.SetTexture("_BarkNormal", WorldVisuals.SurfaceNormal(WorldVisuals.Surface.Bark));
                material.SetTexture("_LeafTex",WorldVisuals.SurfaceTexture(WorldVisuals.Surface.Leaf));
                material.SetTexture("_LeafNormal",WorldVisuals.SurfaceNormal(WorldVisuals.Surface.Leaf));
                return material;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            foreach (var meshes in models.Values)
                foreach(var mesh in meshes)if(mesh)UnityEngine.Object.Destroy(mesh);
            models.Clear();
            if (material) UnityEngine.Object.Destroy(material);
            material = null;
        }

        internal Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, surfaceMask);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            Vector3[] normals=mesh.normals;
            foreach(Vector2Int pair in seamPairs)
            {
                Vector3 average=normals[pair.x]+normals[pair.y];
                if(average.sqrMagnitude>1e-8f)average.Normalize();
                else average=Vector3.up;
                normals[pair.x]=normals[pair.y]=average;
            }
            mesh.normals=normals;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Vertex(Vector3 p, Color color)
        {
            vertices.Add(p);
            Color32 c = color;
            // Encode: R=wind weight (set later), GBA=albedo tint. Default weight 0.
            colors.Add(new Color32(0,c.r,c.g,c.b));
            uv.Add(new Vector2(p.x,p.y));
            surfaceMask.Add(Vector2.zero);
        }

        private void SetWindWeight(float weight)
        {
            Color32 tint=colors[colors.Count-1];
            colors[colors.Count-1]=new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(weight)*255f),
                tint.g,tint.b,tint.a);
        }

        private void Triangle(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        internal void Leaf(Vector3 basePoint,Vector3 axis,Vector3 halfWidth,Color color,int segments=12,
            LeafForm form=LeafForm.Oval,float serration=.08f)
        {
            if(segments<3||segments>128||axis.sqrMagnitude<1e-8f||halfWidth.sqrMagnitude<1e-8f||
               !WorldSurfaceSampler.Finite(serration)||serration<0f||serration>.2f)
                throw new ArgumentOutOfRangeException(nameof(segments));
            int start=vertices.Count;
            Vector3 tangent=axis.normalized;
            Vector3 side=Vector3.ProjectOnPlane(halfWidth,tangent).normalized;
            if(side.sqrMagnitude<1e-6f)side=Vector3.Cross(tangent,Vector3.up).normalized;
            if(side.sqrMagnitude<1e-6f)side=Vector3.right;
            Vector3 leafNormal=Vector3.Cross(tangent,side).normalized;
            if(Vector3.Dot(leafNormal,Vector3.up)<0f)leafNormal=-leafNormal;
            float width=halfWidth.magnitude;
            float uvWidth=width*2f*6f,uvLength=axis.magnitude*6f;
            Vertex(basePoint,color*.74f);
            uv[uv.Count-1]=new Vector2(uvWidth*.5f,0f);
            surfaceMask[surfaceMask.Count-1]=new Vector2(0f,referenceMaterialBlend);
            SetWindWeight(0f);
            for(int i=1;i<segments;i++)
            {
                float t=i/(float)segments;
                float contour=Mathf.Pow(Mathf.Sin(Mathf.PI*t),.8f);
                switch(form)
                {
                    case LeafForm.OakLobed:contour*=.72f+.28f*Mathf.Abs(Mathf.Sin(t*Mathf.PI*5f));break;
                    case LeafForm.MaplePalmate:contour*=.62f+.38f*Mathf.Abs(Mathf.Sin(t*Mathf.PI*3f));break;
                    case LeafForm.BirchSerrated:contour*=1f+serration*(i%2==0?1f:-1f);break;
                    case LeafForm.Needle:contour=Mathf.Lerp(.18f,.035f,t);break;
                    case LeafForm.Petal:contour=Mathf.Pow(Mathf.Sin(Mathf.PI*t),.62f);break;
                }
                float halfWidthAtT=width*contour;
                Vector3 center=basePoint+axis*t+leafNormal*(width*.28f*Mathf.Sin(Mathf.PI*t));
                Vector3 edge=center-leafNormal*(halfWidthAtT*.15f);
                Vertex(edge-side*halfWidthAtT,color*(.86f+.14f*t));
                uv[uv.Count-1]=new Vector2(0f,t*uvLength);
                surfaceMask[surfaceMask.Count-1]=new Vector2(0f,referenceMaterialBlend);
                SetWindWeight(t*t);
                Vertex(center,color*1.12f);
                uv[uv.Count-1]=new Vector2(uvWidth*.5f,t*uvLength);
                surfaceMask[surfaceMask.Count-1]=new Vector2(0f,referenceMaterialBlend);
                SetWindWeight(t*t);
                Vertex(edge+side*halfWidthAtT,color*(.91f+.09f*t));
                uv[uv.Count-1]=new Vector2(uvWidth,t*uvLength);
                surfaceMask[surfaceMask.Count-1]=new Vector2(0f,referenceMaterialBlend);
                SetWindWeight(t*t);
            }
            Vertex(basePoint+axis,color);
            uv[uv.Count-1]=new Vector2(uvWidth*.5f,uvLength);
            surfaceMask[surfaceMask.Count-1]=new Vector2(0f,referenceMaterialBlend);
            SetWindWeight(1f);
            int tip=start+2+3*(segments-1)-1;
            Triangle(start,start+1,start+2);
            Triangle(start+2,start+3,start);
            for(int ring=1;ring<segments-1;ring++)
            {
                int previous=start+1+(ring-1)*3,current=start+1+ring*3;
                Triangle(previous,current,previous+1);
                Triangle(previous+1,current,current+1);
                Triangle(previous+1,current+1,previous+2);
                Triangle(previous+2,current+1,current+2);
            }
            int last=start+1+(segments-2)*3;
            Triangle(last,tip,last+1);
            Triangle(last+1,tip,last+2);
        }

        internal void GrassBlade(Vector3 basePoint,Vector3 axis,Vector3 halfWidth,Color color)
        {
            const int sections=5;
            if(axis.y<=0f||halfWidth.sqrMagnitude<1e-8f)return;
            int start=vertices.Count;
            Vector3 lean=new Vector3(axis.x,0f,axis.z);
            float width=halfWidth.magnitude*.5f;
            for(int ring=0;ring<sections;ring++)
            {
                float t=ring/(float)sections;
                float halfWidthAtT=width*Mathf.Pow(1f-t,.8f);
                Vector3 center=basePoint+Vector3.up*(axis.y*t)+lean*t*t;
                Vector3 tangent=(Vector3.up*axis.y+lean*(2f*t)).normalized;
                Vector3 side=Vector3.ProjectOnPlane(halfWidth,tangent).normalized;
                if(side.sqrMagnitude<1e-6f)side=Vector3.Cross(Vector3.up,tangent).normalized;
                if(side.sqrMagnitude<1e-6f)side=Vector3.right;
                Color shade=color*Mathf.Lerp(.76f,1.08f,t);
                Vertex(center-side*halfWidthAtT,shade*.88f);
                surfaceMask[surfaceMask.Count-1]=new Vector2(0f,referenceMaterialBlend);
                SetWindWeight(t*t);
                Vertex(center+side*halfWidthAtT,shade);
                surfaceMask[surfaceMask.Count-1]=new Vector2(0f,referenceMaterialBlend);
                SetWindWeight(t*t);
            }
            int tip=start+sections*2;
            Vertex(basePoint+Vector3.up*axis.y+lean,color);
            surfaceMask[surfaceMask.Count-1]=new Vector2(0f,referenceMaterialBlend);
            SetWindWeight(1f);
            for(int segment=0;segment<sections-1;segment++)
            {
                int a=start+segment*2;
                Triangle(a,a+2,a+1);
                Triangle(a+1,a+2,a+3);
            }
            Triangle(tip-2,tip,tip-1);
        }

        private void Stem(Vector3 a,Vector3 b,float bottom,float top,int sides,Color color,
            bool woody=true,float stiffness=1f)
        {
            Vector3 delta=b-a;
            float length=delta.magnitude;
            if(length<1e-5f||bottom<=0f||top<=0f||sides<3||sides>128)
                throw new ArgumentException("Invalid organic stem profile.");
            Vector3 axis=delta/length;
            Vector3 bendAxis=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;
            float bend=length*(1f-Mathf.Clamp01(stiffness))*.035f;
            Vector3[] points={a,Vector3.Lerp(a,b,.5f)+bendAxis*bend,b};
            float middleRadius=Mathf.Max(top,bottom*Mathf.Pow(.5f,.8f));
            float[] radii={bottom,middleRadius,top};
            SweepPath(points,radii,sides,color,woody,stiffness);
        }

        internal void SweepPath(IReadOnlyList<Vector3> points,IReadOnlyList<float> radii,int sides,
            Color color,bool woody=true,float stiffness=1f)
        {
            if(points==null||radii==null||points.Count<2||points.Count!=radii.Count||sides<3||sides>128)
                throw new ArgumentException("Invalid organic sweep profile.");
            float length=0f;
            for(int i=0;i<points.Count;i++)
            {
                if(radii[i]<=0f||float.IsNaN(radii[i])||float.IsInfinity(radii[i]))
                    throw new ArgumentException("Organic sweep radius must be positive and finite.");
                if(i>0)
                {
                    float segmentLength=Vector3.Distance(points[i],points[i-1]);
                    if(segmentLength<1e-5f)throw new ArgumentException("Organic sweep contains duplicate points.");
                    length+=segmentLength;
                }
            }
            int start=vertices.Count,ringStride=sides+1;
            Vector3 previousTangent=Vector3.zero,frameNormal=Vector3.zero;
            float distance=0f,rigidity=Mathf.Clamp01(stiffness);
            for(int i=0;i<points.Count;i++)
            {
                if(i>0)distance+=Vector3.Distance(points[i],points[i-1]);
                int before=Mathf.Max(0,i-1),after=Mathf.Min(points.Count-1,i+1);
                Vector3 tangent=(points[after]-points[before]).normalized;
                if(tangent.sqrMagnitude<.99f)throw new ArgumentException("Organic sweep tangent is degenerate.");
                if(i==0)
                {
                    frameNormal=Vector3.ProjectOnPlane(Mathf.Abs(tangent.y)<.9f?Vector3.up:Vector3.right,tangent).normalized;
                    if(frameNormal.sqrMagnitude<1e-6f)frameNormal=Vector3.Cross(tangent,Vector3.forward).normalized;
                }
                else
                {
                    frameNormal=Quaternion.FromToRotation(previousTangent,tangent)*frameNormal;
                    frameNormal=Vector3.ProjectOnPlane(frameNormal,tangent).normalized;
                    if(frameNormal.sqrMagnitude<1e-6f)frameNormal=Vector3.Cross(tangent,Vector3.right).normalized;
                }
                Vector3 frameBinormal=Vector3.Cross(tangent,frameNormal).normalized;
                for(int j=0;j<=sides;j++)
                {
                    int ring=j%sides;
                    float angle=2f*Mathf.PI*ring/sides;
                    float ridge=.94f+.06f*Mathf.Cos(ring*2.4f);
                    Vector3 radial=frameNormal*Mathf.Cos(angle)+frameBinormal*Mathf.Sin(angle);
                    Color bark=color*(.78f+.22f*Mathf.Cos(ring*2.4f));
                    Vertex(points[i]+radial*radii[i]*ridge,bark);
                    uv[uv.Count-1]=new Vector2((float)j/sides,distance);
                    surfaceMask[surfaceMask.Count-1]=new Vector2(woody?1f:0f,referenceMaterialBlend);
                    SetWindWeight(1f-rigidity);
                    if(j==sides)seamPairs.Add(new Vector2Int(start+i*ringStride,start+i*ringStride+sides));
                }
                if(i>0)
                {
                    int previous=start+(i-1)*ringStride,current=start+i*ringStride;
                    for(int j=0;j<sides;j++)
                    {
                        int a=previous+j,b=a+1,c=current+j,d=c+1;
                        Triangle(a,b,c);
                        Triangle(b,d,c);
                    }
                }
                previousTangent=tangent;
            }
            int bottomCenter=vertices.Count;
            Vertex(points[0],color*.76f);
            surfaceMask[surfaceMask.Count-1]=new Vector2(woody?1f:0f,referenceMaterialBlend);
            SetWindWeight(1f-rigidity);
            int topCenter=vertices.Count;
            Vertex(points[points.Count-1],color);
            surfaceMask[surfaceMask.Count-1]=new Vector2(woody?1f:0f,referenceMaterialBlend);
            SetWindWeight(1f-rigidity);
            int lastRing=start+(points.Count-1)*ringStride;
            for(int j=0;j<sides;j++)
            {
                Triangle(bottomCenter,start+j+1,start+j);
                Triangle(topCenter,lastRing+j,lastRing+j+1);
            }
        }

        private static Vector3 Direction(float angle) => new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));

        internal static void Tree(Transform parent, RaycastHit ground, float size, int variant, int region)
        {
            region = Mathf.Clamp(region, 0, RegionalBark.Length - 1);
            bool referenceOak=WorldSurfaceSampler.ReferenceBlend(ground.point.x,ground.point.z)>.999f;
            int key=(region*8+variant)*2+(referenceOak?1:0);
            if (!models.TryGetValue(key, out Mesh[] meshes))
            {
                meshes=new[]{BuildTreeMesh(region,variant,0,referenceOak),BuildTreeMesh(region,variant,1,referenceOak)};
                models.Add(key,meshes);
            }
            var tree = Place(parent, meshes, ground.point, size, Quaternion.FromToRotation(Vector3.up,ground.normal));
            var trunk = tree.AddComponent<CapsuleCollider>();
            trunk.center = Vector3.up; trunk.height = 2f; trunk.radius = .14f;
        }

        private static Mesh BuildTreeMesh(int region,int variant,int detail,bool referenceOak)
        {
            // European species mix by region: 0=Stieleiche,1=Rotbuche,2=Waldkiefer,3=Hainbuche,4=Birke
            int species = referenceOak ? 0 : (region==1 ? (variant%3==0?3:1) : region==2 ? (variant%2==0?2:0) : region==3 ? (variant%2==0?3:1) : region==4 ? (variant%3==0?4:0) : (variant%3==0?0:1));
            var g=new VegetationGeometry(referenceOak?1f:0f);
            Color wood = species==1?new Color(.42f,.41f,.38f):species==2?new Color(.40f,.28f,.18f):species==3?new Color(.36f,.34f,.30f):species==4?new Color(.72f,.72f,.68f):new Color(.34f,.27f,.19f);
            Color green = species==1?new Color(.24f,.46f,.18f):species==2?new Color(.20f,.38f,.18f):species==3?new Color(.28f,.48f,.20f):species==4?new Color(.34f,.56f,.24f):new Color(.24f,.44f,.17f);
            LeafForm leafForm=species==0?LeafForm.OakLobed:species==1?LeafForm.Oval:species==2?LeafForm.Needle:species==3?LeafForm.BirchSerrated:LeafForm.BirchSerrated;
            Vector3 lean = Direction(variant*2.1f) * (species==4?.06f:species==2?.04f:RegionalLean[Mathf.Clamp(region,0,4)]*.75f);
            float stature = (species==2?1.12f:species==4?.95f:1.0f) * (.90f + RegionalStature[Mathf.Clamp(region,0,4)] + (variant%4)*.07f);
            Vector3 crown = Vector3.up*(species==2?4.1f:3.45f)*stature + lean*(species==2?.4f:1f);
            Vector3 fork = Vector3.up*(species==2?2.0f:1.35f)*stature + lean*.16f;
            Vector3 lower = Vector3.up*(.58f*stature) + lean*.05f;
            int trunkSides=detail==0?16:8;
            g.Stem(Vector3.down*.16f, lower, species==4?.16f:.24f, species==4?.11f:.16f, trunkSides, wood);
            g.Stem(lower, fork, species==4?.11f:.16f, species==4?.08f:.11f, trunkSides, wood);
            if(species!=2) g.Stem(fork, crown, species==4?.08f:.11f, .024f, detail==0?8:5, wood);
            else g.Stem(fork, crown, .10f, .05f, detail==0?10:6, wood); // pine trunk continues
            int rootCount=detail==0?6:4;
            for(int root=0;root<rootCount;root++)
            {
                Vector3 direction=Direction(root*2.39996f+variant*.83f);
                float lift=.012f+.01f*(root%2);
                Vector3 mid=direction*(.18f+(root%3)*.05f)+Vector3.up*lift;
                Vector3 tip=direction*(.42f+(root%3)*.08f)-Vector3.up*.01f;
                g.Stem(Vector3.down*.10f+direction*.04f,mid,.12f,.05f,detail==0?7:4,wood*(.95f+.02f*(root%2)));
                g.Stem(mid,tip,.05f,.015f,detail==0?5:3,wood*.92f);
            }
            int branchCount=detail==0?(species==2?10:RegionalBranches[Mathf.Clamp(region,0,4)]+1):Mathf.Max(4,(RegionalBranches[Mathf.Clamp(region,0,4)]*3+3)/4);
            int lateralCount=species==2?2:3;
            int spraysPerBranch=detail==0?(species==2?5:7):4;
            int leavesPerSpray=detail==0?(species==2?10:14):6;
            for (int i=0; i<branchCount; i++)
            {
                Vector3 dir = Direction(i*2.39996f + variant*.57f + (species==4?i*.2f:0f));
                float level = i/(float)Mathf.Max(1,branchCount-1);
                Vector3 basePoint = Vector3.Lerp(fork,crown,level);
                float spread = (RegionalSpread[Mathf.Clamp(region,0,4)] + (variant%3)*.07f)*(species==2?.75f:species==1?.95f:1.2f);
                float up = species==2?(.02f+.08f*(1f-level)):(.16f+.10f*(1f-level));
                Vector3 elbow = basePoint + dir*((.28f-.10f*level)*spread) + Vector3.up*up;
                g.Stem(basePoint,elbow,.065f*(1-level*.55f),.032f,detail==0?6:4,wood,true,.65f);
                for (int j=0; j<lateralCount; j++)
                {
                    float sideAngle=(j-(lateralCount-1)*.5f)*(species==2?24f:38f);
                    Vector3 side = Quaternion.Euler(0,sideAngle,0)*dir;
                    float branchLen=(.45f-.16f*level)*spread;
                    Vector3 tip = elbow + side*branchLen + Vector3.up*(species==2?.05f:.28f+.08f*j);
                    g.Stem(elbow,tip,.036f,.012f,detail==0?5:3,wood,true,.45f);
                    for (int n=0; n<spraysPerBranch; n++)
                    {
                        Vector3 spray = Quaternion.Euler(0,(n%2==0?1:-1)*(species==2?34f:56f),0)*side;
                        Vector3 start = Vector3.Lerp(elbow,tip,.25f+.72f*n/Mathf.Max(1f,spraysPerBranch-1f));
                        Vector3 end = start + spray*(species==2?.34f:.24f) + Vector3.up*(species==2?.02f:.10f);
                        g.Stem(start,end,.012f,.004f,detail==0?4:3,wood,true,.28f);
                        for(int l=0;l<leavesPerSpray;l++)
                        {
                            Vector3 outwards = Quaternion.Euler(0,(l%2==0?1:-1)*(species==2?28f:54f),0)*spray;
                            float position=(l+1f)/leavesPerSpray;
                            float width=species==2?(detail==0?.018f:.024f):(detail==0?.072f*(.82f+.05f*((l+variant)%6)):.092f);
                            Vector3 leafAxis=outwards*(detail==0?(species==2?.16f:.28f):(species==2?.20f:.36f)) + Vector3.up*(species==2?-.02f:(.10f-.03f*l));
                            Color leafColor=green*(.78f+.07f*((l+i+variant)%7));
                            if(species==4) leafColor=Color.Lerp(leafColor,new Color(.44f,.62f,.22f),.25f);
                            g.Leaf(Vector3.Lerp(start,end,position),leafAxis,Vector3.Cross(Vector3.up,outwards).normalized*width,leafColor,
                                detail==0?(species==2?5:12):5,leafForm,species==3?.10f:.06f);
                        }
                    }
                }
            }
            // add a few hanging/lower inner twigs for natural crown volume
            if(species!=2)
            {
                int inner=detail==0?10:4;
                for(int k=0;k<inner;k++)
                {
                    Vector3 dir=Direction(k*2.1f+variant);
                    Vector3 start=Vector3.Lerp(fork,crown,.25f+.55f*((k%5)/5f))+dir*(.12f+.08f*(k%3));
                    Vector3 end=start+dir*.22f+Vector3.up*(.06f-.12f*(k%2));
                    g.Stem(start,end,.010f,.003f,4,wood,true,.25f);
                    for(int l=0;l<(detail==0?6:3);l++) g.Leaf(Vector3.Lerp(start,end,(l+1f)/7f),dir*.18f+Vector3.up*(.08f-.03f*l),Vector3.Cross(Vector3.up,dir).normalized*(detail==0?.065f:.085f),green*(.80f+.05f*l),detail==0?10:4,leafForm,.07f);
                }
            }
            return g.Finish(detail==0?"Europäischer Laubbaum (nah)":"Europäischer Laubbaum (fern)");
        }

        internal void Stump(Vector3 basePoint,float radius,float height,int variant,Color bark,Color cut)
        {
            if(!WorldSurfaceSampler.Finite(radius)||!WorldSurfaceSampler.Finite(height)||radius<=0f||height<=.1f)
                throw new ArgumentOutOfRangeException(nameof(radius));
            float phase=variant*2.39996f;
            Vector3[] spine={basePoint,basePoint+Vector3.up*(height*.22f),basePoint+Vector3.up*(height*.68f),
                basePoint+Vector3.up*height};
            float[] barkRadii={radius*.76f,radius,radius*.90f,radius*.82f};
            SweepPath(spine,barkRadii,16,bark,true,1f);
            for(int root=0;root<6;root++)
            {
                float angle=phase+root*Mathf.PI/3f;
                Vector3 outward=new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle));
                Vector3[] rootPoints={basePoint+Vector3.up*.045f+outward*radius*.38f,
                    basePoint+Vector3.up*.015f+outward*radius*1.12f};
                float[] rootRadii={radius*.18f,radius*.035f};
                SweepPath(rootPoints,rootRadii,6,bark*(.78f+.08f*(root%3)),true,1f);
            }

            const int sides=16;
            float[] ringRadii={radius*.80f,radius*.63f,radius*.46f,radius*.22f};
            int cutStart=vertices.Count;
            for(int ring=0;ring<ringRadii.Length;ring++)
            for(int side=0;side<sides;side++)
            {
                float angle=2f*Mathf.PI*side/sides;
                float scallop=Mathf.Sin(angle*3f+phase)*.008f*radius;
                float radial=ringRadii[ring]+scallop;
                float y=height+.008f+ring*.001f+Mathf.Sin(angle*5f+phase)*.004f*radius;
                Vertex(basePoint+new Vector3(Mathf.Cos(angle)*radial,y,Mathf.Sin(angle)*radial),
                    cut*(ring%2==0?1f:.82f));
                uv[uv.Count-1]=new Vector2(.5f+Mathf.Cos(angle)*radial/(2f*radius),
                    .5f+Mathf.Sin(angle)*radial/(2f*radius));
                surfaceMask[surfaceMask.Count-1]=new Vector2(1f,referenceMaterialBlend);
                SetWindWeight(0f);
            }
            for(int ring=0;ring<ringRadii.Length-1;ring++)
            for(int side=0;side<sides;side++)
            {
                int next=(side+1)%sides;
                int outer=cutStart+ring*sides+side,outerNext=cutStart+ring*sides+next;
                int inner=cutStart+(ring+1)*sides+side,innerNext=cutStart+(ring+1)*sides+next;
                Triangle(outer,inner,outerNext);
                Triangle(outerNext,inner,innerNext);
            }
            int center=vertices.Count;
            Vertex(basePoint+Vector3.up*(height+.013f),cut*.93f);
            surfaceMask[surfaceMask.Count-1]=new Vector2(1f,referenceMaterialBlend);
            SetWindWeight(0f);
            int finalRing=cutStart+(ringRadii.Length-1)*sides;
            for(int side=0;side<sides;side++)
            {
                int next=(side+1)%sides;
                Triangle(center,finalRing+next,finalRing+side);
            }
        }

        internal void Fern(Vector3 p, float scale, float angle)
        {
            Color green = new Color(.20f,.38f,.16f);
            const int pairs=14,fronds=8;
            for(int frond=0;frond<fronds;frond++)
            {
                Vector3 outward = Direction(angle+frond*2.39996f+frond*.08f);
                Vector3 side = Vector3.Cross(Vector3.up,outward);
                var spine=new Vector3[pairs+1];
                var radii=new float[pairs+1];
                float length=(1.15f+.35f*(frond%3)*.2f)*scale,spread=(.72f+.18f*(frond%2))*scale;
                for(int pair=0;pair<=pairs;pair++)
                {
                    float t=pair/(float)pairs;
                    spine[pair]=p+outward*(spread*(.55f+.25f*(frond%2))*t*t)+Vector3.up*(length*(.82f*t-.34f*t*t));
                    radii[pair]=scale*Mathf.Lerp(.012f,.0035f,t);
                }
                SweepPath(spine,radii,4,green*(.92f+.06f*(frond%3)),false,.55f);
                for(int pair=1;pair<pairs;pair++)
                {
                    float t=pair/(float)pairs;
                    Vector3 joint=spine[pair];
                    float leafletLength=(.04f+.15f*Mathf.Sin(t*Mathf.PI))*scale;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        Vector3 ray=(sign*side+outward*.52f).normalized;
                        Vector3 axis=ray*leafletLength+Vector3.up*leafletLength*(.10f+.08f*t);
                        Leaf(joint,axis,Vector3.Cross(Vector3.up,axis).normalized*leafletLength*.16f,
                            green*(.78f+t*.34f),5,LeafForm.Needle,.025f);
                    }
                }
            }
        }

        internal void Flowers(Vector3 p, float scale, float angle, bool golden) => Wildflower(p,scale,angle,golden?1:2);

        internal void Wildflower(Vector3 p,float scale,float angle,int species)
        {
            Color stemColor=new Color(.22f,.40f,.14f);
            if(species==0) // Gänseblümchen (daisy)
            {
                for(int b=0;b<4;b++)
                {
                    Vector3 dir=Direction(angle+b*1.7f);
                    float h=(.10f+b*.025f)*scale;
                    Vector3 tip=p+(dir*.03f+Vector3.up*h);
                    Stem(p,tip,.006f*scale,.004f*scale,4,stemColor,false,.65f);
                    for(int i=0;i<10;i++){Vector3 ray=Direction(angle+i*.628f); Leaf(tip,(ray*.028f+Vector3.up*.01f)*scale,Vector3.Cross(Vector3.up,ray)*.01f*scale,new Color(.96f,.95f,.92f),5,LeafForm.Petal,.01f);} 
                    Stem(tip,tip+Vector3.up*.01f*scale,.012f*scale,.010f*scale,7,new Color(.96f,.82f,.18f),false,.7f);
                }
            }
            else if(species==1) // Kornblume (cornflower)
            {
                for(int b=0;b<3;b++)
                {
                    Vector3 dir=Direction(angle+b*2.1f);
                    Vector3 tip=p+(dir*.08f+Vector3.up*(.42f+b*.08f))*scale;
                    Stem(p,tip,.008f*scale,.004f*scale,4,stemColor,false,.45f);
                    Leaf(Vector3.Lerp(p,tip,.35f),dir*.16f*scale+Vector3.up*.04f*scale,Vector3.Cross(Vector3.up,dir)*.018f*scale,new Color(.24f,.42f,.18f),5,LeafForm.Needle,.04f);
                    for(int i=0;i<10;i++){Vector3 ray=Direction(angle+i*.628f+b*.2f); Vector3 a=(ray*.055f+Vector3.up*(.02f+.01f*(i%2)))*scale; Leaf(tip,a,Vector3.Cross(Vector3.up,ray)*.012f*scale,new Color(.22f,.34f,.86f),5,LeafForm.Petal,.06f);} 
                    Stem(tip,tip+Vector3.up*.012f*scale,.010f*scale,.008f*scale,6,new Color(.35f,.22f,.58f),false,.6f);
                }
            }
            else if(species==2) // Wiesensalbei/lila (meadow clary style)
            {
                for(int b=0;b<3;b++)
                {
                    Vector3 dir=Direction(angle+b*2.2f);
                    Vector3 tip=p+(dir*.06f+Vector3.up*(.30f+b*.06f))*scale;
                    Stem(p,tip,.009f*scale,.005f*scale,4,stemColor,false,.55f);
                    Leaf(Vector3.Lerp(p,tip,.28f),dir*.12f*scale+Vector3.up*.02f*scale,Vector3.Cross(Vector3.up,dir)*.03f*scale,new Color(.28f,.42f,.18f),6,LeafForm.Oval,.05f);
                    for(int i=0;i<7;i++){float t=.45f+i*.07f; Vector3 node=Vector3.Lerp(p,tip,t); Vector3 ray=Direction(angle+i*1.3f+b); Leaf(node,(ray*.035f+Vector3.up*.03f)*scale,Vector3.Cross(Vector3.up,ray)*.014f*scale,new Color(.58f,.42f,.78f)*( .9f+.05f*i),5,LeafForm.Petal,.02f);} 
                }
            }
            else if(species==3) // Klatschmohn (poppy)
            {
                for(int b=0;b<3;b++)
                {
                    Vector3 dir=Direction(angle+b*2.0f);
                    Vector3 tip=p+(dir*(.05f+b*.02f)+Vector3.up*(.34f+b*.07f))*scale;
                    Stem(p,tip,.007f*scale,.004f*scale,4,new Color(.24f,.43f,.16f),false,.35f);
                    for(int i=0;i<4;i++){Vector3 ray=Direction(angle+i*1.57f+b*.3f); Leaf(tip,(ray*.055f+Vector3.up*.02f)*scale,Vector3.Cross(Vector3.up,ray)*.04f*scale,new Color(.86f,.16f,.14f),6,LeafForm.Petal,.01f);} 
                    Stem(tip,tip+Vector3.up*.01f*scale,.012f*scale,.01f*scale,7,new Color(.18f,.16f,.12f),false,.7f);
                }
            }
            else // Dotterblume/Butterblume (buttercup)
            {
                for(int b=0;b<3;b++)
                {
                    Vector3 dir=Direction(angle+b*2.4f);
                    Vector3 tip=p+(dir*.11f+Vector3.up*(.28f+.06f*b))*scale;
                    Stem(p,tip,.010f*scale,.006f*scale,4,stemColor,false,.5f);
                    Leaf(Vector3.Lerp(p,tip,.38f),dir*.14f*scale,Vector3.Cross(Vector3.up,dir)*.03f*scale,new Color(.27f,.42f,.17f),6,LeafForm.Oval,.05f);
                    for(int i=0;i<7;i++){Vector3 ray=Direction(angle+i*.897f); Leaf(tip,(ray*.055f+Vector3.up*.025f)*scale,Vector3.Cross(Vector3.up,ray)*.024f*scale,new Color(.96f,.78f,.18f),6,LeafForm.Petal,.015f);} 
                    Stem(tip,tip+Vector3.up*.012f*scale,.018f*scale,.015f*scale,8,new Color(.92f,.68f,.16f),false,.65f);
                }
            }
        }

        internal void Herb(Vector3 p,float scale,float angle,int species)
        {
            Color stem=new Color(.26f,.44f,.17f);
            if(species==0) // Schafgarbe/yarrow-like
            {
                for(int s=0;s<3;s++){Vector3 dir=Direction(angle+s*2.1f); Vector3 tip=p+(dir*.05f+Vector3.up*(.34f+s*.06f))*scale; Stem(p,tip,.007f*scale,.003f*scale,4,stem,false,.45f);
                    for(int i=0;i<5;i++){Vector3 j=Vector3.Lerp(p,tip,.2f+i*.15f); Vector3 side=Vector3.Cross(Vector3.up,dir); Leaf(j,(dir*.06f+side*(i%2==0?1:-1)*.05f)*scale,Vector3.Cross(Vector3.up,dir)*.012f*scale,new Color(.28f,.45f,.18f),4,LeafForm.Needle,.05f);} 
                    for(int i=0;i<10;i++){Vector3 ray=Direction(angle+i*.628f); Vector3 c=tip+Vector3.up*.015f*scale; Stem(c,c+(ray*.025f+Vector3.up*.015f)*scale,.003f*scale,.002f*scale,3,stem,false,.3f); Leaf(c+(ray*.018f+Vector3.up*.01f)*scale,(ray*.012f+Vector3.up*.008f)*scale,Vector3.Cross(Vector3.up,ray)*.008f*scale,new Color(.95f,.93f,.86f),4,LeafForm.Petal,.01f);} }
            }
            else // Breitwegerich/plantain-like herb clump
            {
                for(int i=0;i<8;i++){Vector3 dir=Direction(angle+i*.82f); Leaf(p,(dir*(.10f+.04f*(i%3))+Vector3.up*(.05f+.02f*(i%2)))*scale,Vector3.Cross(Vector3.up,dir)*(.03f+.01f*(i%2))*scale,new Color(.24f,.40f,.15f)*(0.9f+.05f*(i%3)),6,LeafForm.Oval,.03f);} 
                Vector3 tip=p+Vector3.up*.28f*scale; Stem(p,tip,.006f*scale,.003f*scale,4,stem,false,.55f);
                for(int i=0;i<10;i++){float t=.35f+i*.055f; Vector3 n=Vector3.Lerp(p,tip,t); Stem(n,n+Direction(angle+i*.7f)*.012f*scale,.003f*scale,.002f*scale,3,new Color(.38f,.46f,.20f),false,.3f);} 
            }
        }

        internal void MossPatch(Vector3 p,float scale,float angle)
        {
            Color moss=new Color(.20f,.34f,.14f);
            for(int i=0;i<7;i++)
            {
                Vector3 dir=Direction(angle+i*0.9f);
                float w=(.08f+.05f*(i%3))*scale;
                float h=(.012f+.01f*(i%2))*scale;
                Leaf(p+Vector3.up*(.003f*i),dir*w+Vector3.up*h,Vector3.Cross(Vector3.up,dir)*w*.55f,moss*(.82f+.06f*(i%4)),5,LeafForm.Oval,.02f);
            }
        }

        internal void IvyGround(Vector3 p,float scale,float angle)
        {
            Color ivy=new Color(.16f,.34f,.14f);
            for(int vine=0;vine<5;vine++)
            {
                Vector3 dir=Direction(angle+vine*1.25f);
                Vector3 a=p+dir*(.05f*scale);
                Vector3 b=p+dir*((.28f+.08f*(vine%3))*scale)+Vector3.up*(.015f*scale);
                Stem(a,b,.008f*scale,.004f*scale,4,new Color(.28f,.24f,.16f),false,.35f);
                for(int i=0;i<5;i++){float t=i/4f; Vector3 n=Vector3.Lerp(a,b,t); Vector3 side=Vector3.Cross(Vector3.up,dir); for(int s=-1;s<=1;s+=2){Vector3 ray=(side*s*.8f+dir*.4f).normalized; Leaf(n+Vector3.up*.01f*scale,(ray*.06f+Vector3.up*.03f)*scale,Vector3.Cross(Vector3.up,ray)*.045f*scale,ivy*(.88f+.05f*i),5,LeafForm.MaplePalmate,.02f);} }
            }
        }

        internal void BankPlant(Vector3 p,float scale,float angle,int species)
        {
            Color stem=new Color(.24f,.42f,.16f);
            if(species==0) // Schilf/reed
            {
                for(int i=0;i<8;i++)
                {
                    Vector3 dir=Direction(angle+i*.55f + (i%2)*.2f);
                    float h=(.75f+.35f*(i%4)*.25f)*scale;
                    Vector3 tip=p+dir*(.08f*scale*(i%3))+Vector3.up*h;
                    Stem(p+dir*.02f*scale,tip,.010f*scale,.004f*scale,4,new Color(.33f,.44f,.18f),false,.35f);
                    Leaf(Vector3.Lerp(p,tip,.45f),dir*.28f*scale+Vector3.up*.18f*scale,Vector3.Cross(Vector3.up,dir)*.03f*scale,new Color(.28f,.46f,.18f),5,LeafForm.Needle,.02f);
                    if(i%2==0){Vector3 head=tip+Vector3.up*.12f*scale; Stem(tip,head,.012f*scale,.010f*scale,5,new Color(.42f,.30f,.18f),false,.45f);} 
                }
            }
            else // Rohrkolben/cattail-like
            {
                for(int i=0;i<5;i++)
                {
                    Vector3 dir=Direction(angle+i*.9f);
                    float h=(.85f+.2f*(i%3))*scale;
                    Vector3 tip=p+dir*(.06f*scale)+Vector3.up*h;
                    Stem(p+dir*.015f*scale,tip,.011f*scale,.004f*scale,4,new Color(.28f,.45f,.18f),false,.35f);
                    Leaf(Vector3.Lerp(p,tip,.4f),dir*.34f*scale+Vector3.up*.16f*scale,Vector3.Cross(Vector3.up,dir)*.035f*scale,new Color(.25f,.44f,.18f),5,LeafForm.Needle,.02f);
                    Vector3 headBase=tip+Vector3.up*.05f*scale; Vector3 headTop=headBase+Vector3.up*.16f*scale;
                    Stem(headBase,headTop,.018f*scale,.014f*scale,6,new Color(.36f,.24f,.14f),false,.6f);
                    Stem(headTop,headTop+Vector3.up*.06f*scale,.005f*scale,.003f*scale,4,stem,false,.4f);
                }
            }
        }

        internal void Shrub(Vector3 p, float scale, float angle, bool upright) => ShrubVariant(p,scale,angle,upright?0:1);

        internal void ShrubVariant(Vector3 p,float scale,float angle,int variant)
        {
            bool upright=variant%2==0;
            Color foliage = variant==2?new Color(.22f,.35f,.18f):upright ? new Color(.25f,.40f,.20f) : new Color(.36f,.46f,.22f);
            Color wood = variant==2?new Color(.30f,.22f,.15f):new Color(.34f,.25f,.17f);
            int stems=variant==2?8:6;
            for (int stem=0;stem<stems;stem++)
            {
                Vector3 dir = Direction(angle+stem*2.39996f);
                float h=(upright?.75f:.34f)+(stem%3)*.08f;
                float splay=(upright?.22f:.52f)+(stem%2)*.08f;
                Vector3 tip = p+(dir*(splay*scale)+Vector3.up*(h*scale));
                Stem(p,tip,(upright?.032f:.028f)*scale,.010f*scale,5,wood,true,.52f);
                for (int j=0;j<4;j++)
                {
                    Vector3 side = Quaternion.Euler(0,(j%2==0?1:-1)*56f,0)*dir;
                    Vector3 joint = Vector3.Lerp(p,tip,.30f+j*.18f);
                    Vector3 twig = joint+(side*.20f+Vector3.up*(.12f+.03f*j))*scale;
                    Stem(joint,twig,.012f*scale,.004f*scale,4,wood,true,.30f);
                    for (int n=0;n<6;n++)
                    {
                        Vector3 ray = Quaternion.Euler(0,(n%2==0?1:-1)*48f,0)*side;
                        Leaf(Vector3.Lerp(joint,twig,.18f+n*.16f),(ray*(.12f+.02f*(n%2))+Vector3.up*.04f)*scale,
                            Vector3.Cross(Vector3.up,ray)*(upright?.028f:.048f)*scale,foliage*(.82f+.06f*n),6,
                            upright?LeafForm.BirchSerrated:LeafForm.OakLobed,.06f);
                    }
                }
            }
            if(variant==1)
            {
                for(int b=0;b<10;b++){Vector3 dir=Direction(angle+b*.62f); Vector3 tip=p+(dir*(.12f+.08f*(b%3))*scale+Vector3.up*(.18f+.05f*(b%2))*scale); for(int ptl=0;ptl<5;ptl++){Vector3 ray=Direction(angle+b+ptl*1.256f); Leaf(tip,(ray*.02f+Vector3.up*.012f)*scale,Vector3.Cross(Vector3.up,ray)*.008f*scale,new Color(.92f,.90f,.86f),4,LeafForm.Petal,.01f);} }
            }
        }

        private static GameObject Place(Transform parent, Mesh[] meshes, Vector3 position, float scale, Quaternion rotation)
        {
            var item = new GameObject("Verzweigter Laubbaum");
            item.transform.SetParent(parent,false);
            item.transform.SetPositionAndRotation(position,rotation);
            item.transform.localScale = Vector3.one*scale;
            var renderers=new Renderer[meshes.Length];
            for(int lod=0;lod<meshes.Length;lod++)
            {
                var part=new GameObject(lod==0?"Nahdetail":"Ferndetail");
                part.transform.SetParent(item.transform,false);
                part.AddComponent<MeshFilter>().sharedMesh=meshes[lod];
                renderers[lod]=part.AddComponent<MeshRenderer>();
                renderers[lod].sharedMaterial=Material;
            }
            var group=item.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.08f,new[] {renderers[0]}),new LOD(.015f,new[] {renderers[1]}) });
            group.RecalculateBounds();
            return item;
        }
    }
}
