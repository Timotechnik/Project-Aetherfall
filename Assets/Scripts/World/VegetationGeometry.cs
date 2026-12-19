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
            new Color(.36f,.28f,.20f), new Color(.31f,.27f,.25f), new Color(.35f,.25f,.18f),
            new Color(.28f,.30f,.32f), new Color(.31f,.22f,.15f)
        };
        private static readonly Color[] RegionalFoliage =
        {
            new Color(.41f,.49f,.24f), new Color(.34f,.43f,.39f), new Color(.43f,.40f,.23f),
            new Color(.35f,.40f,.36f), new Color(.26f,.43f,.16f)
        };
        private static readonly float[] RegionalLean = { .30f, .07f, .12f, .035f, .09f };
        private static readonly float[] RegionalSpread = { 1.34f, .92f, 1.02f, .76f, 1.16f };
        private static readonly float[] RegionalStature = { 0f, .10f, -.04f, .18f, .04f };
        private static readonly int[] RegionalBranches = { 7, 6, 6, 5, 7 };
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

        private void Vertex(Vector3 p, Color color) { vertices.Add(p); colors.Add(color); uv.Add(new Vector2(p.x,p.y)); surfaceMask.Add(Vector2.zero); }

        private void SetWindWeight(float weight)
        {
            Color32 tint=colors[colors.Count-1];
            colors[colors.Count-1]=new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(weight)*255f),
                tint.r,tint.g,tint.b);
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
            const int sections=7;
            if(axis.y<=0f||halfWidth.sqrMagnitude<1e-8f)return;
            int start=vertices.Count;
            Vector3 lean=new Vector3(axis.x,0f,axis.z);
            float width=halfWidth.magnitude;
            for(int ring=0;ring<sections;ring++)
            {
                float t=ring/(float)sections;
                float w=width*Mathf.Pow(1f-t,.85f)*Mathf.Lerp(.65f,1f,Mathf.Sin(Mathf.PI*t));
                Vector3 center=basePoint+Vector3.up*(axis.y*t)+lean*t*t;
                Vector3 tangent=(Vector3.up*axis.y+lean*(2f*t)).normalized;
                Vector3 side=Vector3.ProjectOnPlane(halfWidth,tangent).normalized;
                if(side.sqrMagnitude<1e-6f)side=Vector3.right;
                Vector3 normal=Vector3.Cross(tangent,side).normalized;
                side=Quaternion.AngleAxis(24f*t,tangent)*side;
                Color shade=color*Mathf.Lerp(.62f,1.12f,t);
                for(int column=0;column<3;column++)
                {
                    Vector3 point=center+side*((column-1)*w);
                    if(column==1)point+=normal*w*.24f;
                    Vertex(point,shade*(column==1?1.06f:.90f));
                    uv[uv.Count-1]=new Vector2(column*.5f,t);
                    surfaceMask[surfaceMask.Count-1]=new Vector2(0f,referenceMaterialBlend);
                    SetWindWeight(t*t);
                }
            }
            int tip=vertices.Count;
            Vertex(basePoint+Vector3.up*axis.y+lean,color);
            uv[uv.Count-1]=new Vector2(.5f,1f);
            surfaceMask[surfaceMask.Count-1]=new Vector2(0f,referenceMaterialBlend);
            SetWindWeight(1f);
            for(int segment=0;segment<sections-1;segment++)
            for(int column=0;column<2;column++)
            {
                int a=start+segment*3+column;
                Triangle(a,a+3,a+1);
                Triangle(a+1,a+3,a+4);
            }
            Triangle(tip-3,tip,tip-2);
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
            var g=new VegetationGeometry(referenceOak?1f:0f);
            Color wood = RegionalBark[region];
            Color green = RegionalFoliage[region];
            LeafForm leafForm=referenceOak?LeafForm.OakLobed:region==1?LeafForm.BirchSerrated:region==3?LeafForm.MaplePalmate:LeafForm.Oval;
            Vector3 lean = Direction(variant) * RegionalLean[region];
            float stature = .88f + RegionalStature[region] + (variant%4)*.085f;
            Vector3 crown = Vector3.up*(3.45f*stature) + lean;
            Vector3 fork = Vector3.up*(1.40f*stature) + lean*.16f;
            Vector3 lower = Vector3.up*.58f + lean*.06f;
            int trunkSides=detail==0?16:8;
            // Continuous tapered trunk, with a flared base and irregular growth axis.
            Vector3[] trunkPath={Vector3.down*.18f,Vector3.up*.12f,lower,
                Vector3.Lerp(lower,fork,.52f)+lean*.04f,fork,
                Vector3.Lerp(fork,crown,.45f)+Direction(variant+1)*.055f,crown};
            float[] trunkRadii={.29f,.25f,.155f,.132f,.115f,.073f,.023f};
            g.SweepPath(trunkPath,trunkRadii,detail==0?24:12,wood,true,1f);
            int rootCount=detail==0?9:5;
            for(int root=0;root<rootCount;root++)
            {
                Vector3 direction=Direction(root*2.39996f+variant*.83f);
                Vector3 lateral=Vector3.Cross(Vector3.up,direction);
                float reach=.46f+(root%4)*.11f;
                Vector3[] rootPath={direction*.10f+Vector3.up*.24f,
                    direction*.24f+Vector3.up*.13f,
                    direction*(reach*.62f)+lateral*.055f+Vector3.up*.035f,
                    direction*reach+lateral*.09f-Vector3.up*.09f};
                float[] rootRadii={.125f,.096f,.047f,.012f};
                g.SweepPath(rootPath,rootRadii,detail==0?10:5,wood,true,1f);
                if(detail==0)
                {
                    Vector3 branchEnd=direction*(reach*.86f)+lateral*(root%2==0?.23f:-.23f)-Vector3.up*.075f;
                    g.Stem(rootPath[2],branchEnd,.032f,.009f,6,wood,true,1f);
                }
            }
            int branchCount=detail==0?RegionalBranches[region]:Mathf.Max(4,(RegionalBranches[region]*3+3)/4);
            int lateralCount=3;
            int spraysPerBranch=detail==0?9:4;
            int leavesPerSpray=detail==0?18:6;
            for (int i=0; i<branchCount; i++)
            {
                Vector3 dir = Direction(i*2.39996f + variant*.57f);
                Vector3 knee = dir*.23f + Vector3.up*.085f;
                g.Stem(Vector3.up*.18f,knee,.12f,.07f,detail==0?6:4,wood,true,.72f);
                g.Stem(knee,dir*(.47f+i%3*.08f)-Vector3.up*.12f,.075f,.012f,detail==0?5:3,wood,true,.52f);
                float level = i/(float)branchCount;
                Vector3 basePoint = Vector3.Lerp(fork,crown,level);
                float spread = (RegionalSpread[region] + (variant%3)*.08f)*1.2f;
                Vector3 elbow = basePoint + dir*((.31f-.14f*level)*spread) + Vector3.up*.18f;
                g.Stem(basePoint,elbow,.072f*(1-level*.6f),.038f,detail==0?6:4,wood,true,.65f);
                for (int j=0; j<lateralCount; j++)
                {
                    float sideAngle=(j-(lateralCount-1)*.5f)*38f;
                    Vector3 side = Quaternion.Euler(0,sideAngle,0)*dir;
                    Vector3 tip = elbow + side*((.52f-.22f*level)*spread) + Vector3.up*(.31f+.08f*j);
                    g.Stem(elbow,tip,.042f,.013f,detail==0?5:3,wood,true,.45f);
                    for (int n=0; n<spraysPerBranch; n++)
                    {
                        Vector3 spray = Quaternion.Euler(0,(n%2==0?1:-1)*56f,0)*side;
                        Vector3 start = Vector3.Lerp(elbow,tip,.27f+.70f*n/Mathf.Max(1f,spraysPerBranch-1f));
                        Vector3 end = start + spray*.25f + Vector3.up*.11f;
                        g.Stem(start,end,.014f,.004f,detail==0?4:3,wood,true,.28f);
                        for(int l=0;l<leavesPerSpray;l++)
                        {
                            Vector3 outwards = Quaternion.Euler(0,(l%2==0?1:-1)*54f,0)*spray;
                            float position=(l+1f)/leavesPerSpray;
                            float width=detail==0?.058f*(.72f+.09f*((l+variant)%6)):.095f;
                            g.Leaf(Vector3.Lerp(start,end,position),outwards*(detail==0?.19f+.025f*((l+variant)%5):.39f)+Vector3.up*(.10f-.018f*l),
                                Vector3.Cross(Vector3.up,outwards)*width,green*(.79f+.065f*((l+i)%6)),
                                detail==0?12:5,leafForm,.08f);
                        }
                    }
                }
            }
            return g.Finish(detail==0?"Verzweigter Laubbaum (nah)":"Verzweigter Laubbaum (fern)");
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
            Color green = new Color(.22f,.40f,.17f);
            const int pairs=19,fronds=9;
            for(int frond=0;frond<fronds;frond++)
            {
                Vector3 outward = Direction(angle+frond*2.39996f);
                Vector3 side = Vector3.Cross(Vector3.up,outward);
                var spine=new Vector3[pairs+1];
                var radii=new float[pairs+1];
                float length=1.35f*scale,spread=.82f*scale;
                for(int pair=0;pair<=pairs;pair++)
                {
                    float t=pair/(float)pairs;
                    spine[pair]=p+outward*(spread*.65f*t*t)+Vector3.up*(length*(.8f*t-.32f*t*t));
                    radii[pair]=scale*Mathf.Lerp(.012f,.004f,t);
                }
                SweepPath(spine,radii,4,green,false,.55f);
                for(int pair=1;pair<pairs;pair++)
                {
                    float t=pair/(float)pairs;
                    Vector3 joint=spine[pair];
                    float leafletLength=(.045f+.14f*Mathf.Sin(t*Mathf.PI))*scale;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        Vector3 ray=(sign*side+outward*.52f).normalized;
                        Vector3 axis=ray*leafletLength+Vector3.up*leafletLength*.12f;
                        Leaf(joint,axis,Vector3.Cross(Vector3.up,axis).normalized*leafletLength*.16f,
                            green*(.84f+t*.3f),8,LeafForm.BirchSerrated,.12f);
                    }
                }
            }
        }

        internal void Flowers(Vector3 p, float scale, float angle, bool golden)
        {
            Color green=new Color(.27f,.43f,.16f);
            Color petals=golden?new Color(.96f,.72f,.22f):new Color(.72f,.59f,.86f);
            int species=Mathf.Abs(Mathf.FloorToInt(angle*13f))%3;
            int blooms=species==2?5:3;
            for(int bloom=0;bloom<blooms;bloom++)
            {
                Vector3 dir=Direction(angle+bloom*2.39996f);
                Vector3 tip=p+(dir*(.11f+.025f*bloom)+Vector3.up*(.26f+.055f*bloom))*scale;
                Vector3[] spine={p,Vector3.Lerp(p,tip,.32f)+dir*.025f*scale,
                    Vector3.Lerp(p,tip,.72f)-dir*.018f*scale,tip};
                float[] radii={.008f*scale,.006f*scale,.0045f*scale,.003f*scale};
                SweepPath(spine,radii,7,green,false,.55f);
                for(int l=0;l<4;l++)
                {
                    Vector3 ray=Direction(angle+bloom+l*2.39996f);
                    Leaf(Vector3.Lerp(p,tip,.18f+l*.16f),(ray*(.105f-.012f*l)+Vector3.up*.035f)*scale,
                        Vector3.Cross(Vector3.up,ray)*(.027f-.003f*l)*scale,green,10,LeafForm.BirchSerrated,.08f);
                }
                int heads=species==2?4:1;
                for(int head=0;head<heads;head++)
                {
                    Vector3 ray=Direction(angle+head*2.39996f);
                    Vector3 center=tip+(heads>1?(ray*.035f+Vector3.up*.035f*(head%2))*scale:Vector3.zero);
                    if(heads>1)Stem(tip,center,.0035f*scale,.002f*scale,5,green,false,.4f);
                    float size=scale*(species==2?.48f:1f);
                    int petalCount=species==0?13:species==1?5:6;
                    for(int i=0;i<5;i++)
                    {
                        Vector3 radial=Direction(angle+i*2f*Mathf.PI/5f);
                        Leaf(center-Vector3.up*.006f*size,(radial*.034f-Vector3.up*.018f)*size,
                            Vector3.Cross(Vector3.up,radial)*.009f*size,green,7,LeafForm.Oval,.02f);
                    }
                    for(int i=0;i<petalCount;i++)
                    {
                        Vector3 radial=Direction(angle+i*2f*Mathf.PI/petalCount);
                        float length=(species==1?.064f:.085f)*size;
                        Leaf(center,(radial*length+Vector3.up*length*(species==1?.65f:.18f)),
                            Vector3.Cross(Vector3.up,radial)*length*(species==1?.48f:.19f),
                            petals*(.86f+.035f*(i%5)),12,LeafForm.Petal,.02f);
                    }
                    Stem(center,center+Vector3.up*.014f*size,.019f*size,.015f*size,12,
                        new Color(.88f,.58f,.12f),false,.6f);
                    for(int stamen=0;stamen<12;stamen++)
                    {
                        Vector3 radial=Direction(stamen*2.39996f);
                        Vector3 basePoint=center+radial*.011f*size;
                        Vector3 top=basePoint+Vector3.up*(.017f+.003f*(stamen%3))*size;
                        Stem(basePoint,top,.0018f*size,.0012f*size,4,new Color(.94f,.76f,.27f),false,.5f);
                        Stem(top,top+Vector3.up*.004f*size,.003f*size,.002f*size,5,
                            new Color(.97f,.65f,.12f),false,.5f);
                    }
                }
            }
        }

        internal void Shrub(Vector3 p, float scale, float angle, bool upright)
        {
            Color foliage = upright ? new Color(.26f,.39f,.21f) : new Color(.39f,.47f,.23f);
            Color wood = new Color(.34f,.25f,.17f);
            for (int stem=0;stem<9;stem++)
            {
                Vector3 dir = Direction(angle+stem*2.39996f);
                Vector3 tip = p+(dir*(upright?.28f:.53f)+Vector3.up*(upright?.83f:.37f))*scale;
                Stem(p,tip,.035f*scale,.012f*scale,5,wood,true,.52f);
                for (int j=0;j<6;j++)
                {
                    Vector3 side = Quaternion.Euler(0,(j%2==0?1:-1)*56f,0)*dir;
                    Vector3 joint = Vector3.Lerp(p,tip,.24f+j*.13f);
                    Vector3 twig = joint+(side*.23f+Vector3.up*.14f)*scale;
                    Stem(joint,twig,.014f*scale,.004f*scale,4,wood,true,.30f);
                    for (int n=0;n<8;n++)
                    {
                        Vector3 ray = Quaternion.Euler(0,(n%2==0?1:-1)*52f,0)*side;
                        Leaf(Vector3.Lerp(joint,twig,.12f+n*.12f),(ray*.14f+Vector3.up*.045f)*scale,
                            Vector3.Cross(Vector3.up,ray)*(upright?.031f:.056f)*scale,foliage*(.80f+.035f*n),10,
                            upright?LeafForm.BirchSerrated:LeafForm.OakLobed,.08f);
                    }
                }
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
