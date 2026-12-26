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
        private readonly List<Vector2> grassData = new List<Vector2>();
        private readonly float referenceMaterialBlend;
        private readonly int undergrowthTier;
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
        internal VegetationGeometry(float referenceMaterialBlend=0f) : this(referenceMaterialBlend,LandscapeStreamingRules.FullDetail) { }
        internal VegetationGeometry(float referenceMaterialBlend,int undergrowthTier)
        {
            if(undergrowthTier<LandscapeStreamingRules.FullDetail||undergrowthTier>LandscapeStreamingRules.FarDetail)
                throw new ArgumentOutOfRangeException(nameof(undergrowthTier));
            this.undergrowthTier=undergrowthTier;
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
        private static Material meadowMaterial;
        internal static Material MeadowMaterial
        {
            get
            {
                if(meadowMaterial) return meadowMaterial;
                meadowMaterial = new Material(Resources.Load<Shader>("Vegetation")) { enableInstancing = true, name = "Meadow foliage" };
                meadowMaterial.SetFloat("_MeadowMode", 1f);
                meadowMaterial.SetTexture("_BarkTex", WorldVisuals.SurfaceTexture(WorldVisuals.Surface.Bark));
                meadowMaterial.SetTexture("_BarkNormal", WorldVisuals.SurfaceNormal(WorldVisuals.Surface.Bark));
                meadowMaterial.SetTexture("_LeafTex",WorldVisuals.SurfaceTexture(WorldVisuals.Surface.Leaf));
                meadowMaterial.SetTexture("_LeafNormal",WorldVisuals.SurfaceNormal(WorldVisuals.Surface.Leaf));
                return meadowMaterial;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            foreach (var meshes in models.Values)
                foreach(var mesh in meshes)if(mesh)UnityEngine.Object.Destroy(mesh);
            models.Clear();
            if (material) UnityEngine.Object.Destroy(material);
            if (meadowMaterial) UnityEngine.Object.Destroy(meadowMaterial);
            material = null;
            meadowMaterial = null;
        }

        internal Mesh Finish(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, surfaceMask);
            mesh.SetUVs(2, grassData);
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

        private void Vertex(Vector3 p, Color color) { vertices.Add(p); colors.Add(color); uv.Add(new Vector2(p.x,p.y)); surfaceMask.Add(Vector2.zero); grassData.Add(Vector2.zero); }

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
            segments=LandscapeStreamingRules.LeafSegments(segments,undergrowthTier);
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
            int sections=LandscapeStreamingRules.GrassSections(undergrowthTier);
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
            sides=LandscapeStreamingRules.StemSides(sides,undergrowthTier);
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
                meshes=new[]{BuildTreeMesh(region,variant,0,referenceOak),BuildTreeMesh(region,variant,1,referenceOak),
                    BuildTreeMesh(region,variant,2,referenceOak)};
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
            LeafForm leafForm=referenceOak?LeafForm.OakLobed:LeafForm.Oval;
            Vector3 lean = Direction(variant) * RegionalLean[region];
            float stature = .88f + RegionalStature[region] + (variant%4)*.085f;
            Vector3 crown = Vector3.up*(3.45f*stature) + lean;
            Vector3 fork = Vector3.up*(1.40f*stature) + lean*.16f;
            Vector3 lower = Vector3.up*.58f + lean*.06f;
            int trunkSides=detail==0?16:8;
            g.Stem(Vector3.down*.14f, lower, .23f,.15f,trunkSides,wood);
            g.Stem(lower, fork, .15f,.11f,trunkSides,wood);
            g.Stem(fork,crown,.12f,.023f,detail==0?8:5,wood);
            for(int root=0;root<(detail==0?5:4);root++)
            {
                Vector3 direction=Direction(root*2.39996f+variant*.83f);
                Vector3 tip=direction*(.32f+(root%3)*.06f)+Vector3.up*.015f;
                g.Stem(Vector3.down*.10f,tip,.13f,.024f,detail==0?7:4,wood);
            }
            int branchCount=detail==0?RegionalBranches[region]:Mathf.Max(4,(RegionalBranches[region]*3+3)/4);
            int lateralCount=3;
            int spraysPerBranch=detail==0?7:detail==1?4:3;
            int leavesPerSpray=detail==0?14:detail==1?6:3;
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
                            float width=detail==0?.075f*(.85f+.05f*((l+variant)%6)):detail==1?.095f:.155f;
                            g.Leaf(Vector3.Lerp(start,end,position),outwards*(detail==0?.30f:detail==1?.39f:.43f)+Vector3.up*(.10f-.028f*l),
                                Vector3.Cross(Vector3.up,outwards)*width,green*(.79f+.065f*((l+i)%6)),
                                detail==0?12:detail==1?5:3,leafForm,.08f);
                        }
                    }
                }
            }
            return g.Finish(detail==0?"Verzweigter Laubbaum (nah)":detail==1?"Verzweigter Laubbaum (fern)":"Verzweigter Laubbaum (Horizont)");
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
            const int pairs=14,fronds=7;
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
                            green*(.84f+t*.3f),4,LeafForm.Needle,.025f);
                    }
                }
            }
        }

        internal void Flowers(Vector3 p, float scale, float angle, bool golden)
        {
            Color petals = golden ? new Color(.96f,.72f,.22f) : new Color(.72f,.59f,.86f);
            for (int bloom=0;bloom<3;bloom++)
            {
                Vector3 dir = Direction(angle+bloom*2.4f);
                Vector3 tip = p+(dir*.13f+Vector3.up*(.31f+.065f*bloom))*scale;
                Stem(p,tip,.012f*scale,.008f*scale,4,new Color(.25f,.40f,.15f),false,.55f);
                Leaf(Vector3.Lerp(p,tip,.4f),dir*.16f*scale,Vector3.Cross(Vector3.up,dir)*.033f*scale,
                    new Color(.29f,.44f,.18f),6,LeafForm.Oval,.05f);
                for (int i=0;i<8;i++)
                {
                    Vector3 ray=Direction(angle+i*Mathf.PI*.25f);
                    Vector3 petalAxis=(ray*.082f+Vector3.up*.034f)*scale;
                    Leaf(tip,petalAxis,Vector3.Cross(Vector3.up,ray)*.032f*scale,
                        petals,6,LeafForm.Petal,.02f);
                }
                Stem(tip,tip+Vector3.up*.012f*scale,.026f*scale,.023f*scale,8,
                    new Color(.96f,.75f,.24f),false,.6f);
                Stem(tip,tip+Vector3.up*.027f*scale,.022f*scale,.008f*scale,5,new Color(.87f,.52f,.10f),false,.35f);
            }
        }

        internal void Shrub(Vector3 p, float scale, float angle, bool upright)
        {
            Color foliage = upright ? new Color(.26f,.39f,.21f) : new Color(.39f,.47f,.23f);
            Color wood = new Color(.34f,.25f,.17f);
            for (int stem=0;stem<6;stem++)
            {
                Vector3 dir = Direction(angle+stem*2.39996f);
                Vector3 tip = p+(dir*(upright?.28f:.53f)+Vector3.up*(upright?.83f:.37f))*scale;
                Stem(p,tip,.035f*scale,.012f*scale,5,wood,true,.52f);
                for (int j=0;j<4;j++)
                {
                    Vector3 side = Quaternion.Euler(0,(j%2==0?1:-1)*56f,0)*dir;
                    Vector3 joint = Vector3.Lerp(p,tip,.34f+j*.19f);
                    Vector3 twig = joint+(side*.23f+Vector3.up*.14f)*scale;
                    Stem(joint,twig,.014f*scale,.004f*scale,4,wood,true,.30f);
                    for (int n=0;n<5;n++)
                    {
                        Vector3 ray = Quaternion.Euler(0,(n%2==0?1:-1)*52f,0)*side;
                        Leaf(Vector3.Lerp(joint,twig,.2f+n*.2f),(ray*.14f+Vector3.up*.045f)*scale,
                            Vector3.Cross(Vector3.up,ray)*(upright?.031f:.056f)*scale,foliage*(.85f+.06f*n),6,
                            upright?LeafForm.BirchSerrated:LeafForm.OakLobed,.08f);
                    }
                }
            }
        }


        internal enum MeadowSpecies { Festuca, Lolium, Poa, Dactylis, Agrostis, DryStem }

        private struct MeadowRng
        {
            internal uint State;
            internal MeadowRng(uint seed) { State = seed == 0u ? 1u : seed; }
            internal float Next()
            {
                State ^= State << 13; State ^= State >> 17; State ^= State << 5;
                return (State & 0x00FFFFFFu) / 16777216f;
            }
            internal float Range(float min, float max) => min + (max - min) * Next();
        }

        private static Color MeadowBlend(Color a, Color b, float t) => Color.Lerp(a, b, Mathf.Clamp01(t));

        // Ridge-shaped, tapered blade with a narrow root, widest part near the lower third and a fine tip.
        internal void MeadowBlade(Vector3 basePoint, float height, float halfWidth, float bend, float leanAngle,
            Color baseColor, Color tipColor, int species, float translucency, int sections, uint seed)
        {
            if (height <= 0f || halfWidth <= 0f) return;
            sections = Mathf.Clamp(sections, 2, 6);
            var rng = new MeadowRng(seed);
            Vector3 direction = new Vector3(Mathf.Cos(leanAngle), 0f, Mathf.Sin(leanAngle));
            Vector3 lateral = Vector3.Cross(Vector3.up, direction).normalized;
            int start = vertices.Count;
            for (int ring = 0; ring < sections; ring++)
            {
                float t = ring / (float)sections;
                Vector3 center = basePoint + Vector3.up * (height * (t - bend * .18f * t * t)) +
                    direction * (bend * height * t * t);
                Vector3 tangent = (Vector3.up * (height * (1f - bend * .36f * t)) +
                    direction * (bend * height * 2f * t)).normalized;
                Vector3 side = Vector3.ProjectOnPlane(lateral, tangent).normalized;
                if (side.sqrMagnitude < 1e-6f) side = lateral;
                Vector3 ridge = Vector3.Cross(tangent, side).normalized;
                if (ridge.y < 0f) ridge = -ridge;
                float profile = t < .32f
                    ? Mathf.Lerp(.34f, 1f, Mathf.SmoothStep(0f, 1f, t / .32f))
                    : Mathf.Pow(1f - (t - .32f) / .68f, 1.15f);
                float w = halfWidth * Mathf.Max(.02f, profile);
                float twist = (rng.Next() - .5f) * .35f * t;
                side = Quaternion.AngleAxis(twist * Mathf.Rad2Deg, tangent) * side;
                Color tint = Color.Lerp(baseColor, tipColor, Mathf.SmoothStep(0f, 1f, t));
                tint *= .72f + .28f * t;
                float wind = t * t;
                Vector3 pLeft = center - side * w;
                Vector3 pCenter = center + ridge * (w * .18f);
                Vector3 pRight = center + side * w;
                AddMeadowVertex(pLeft, tint * .90f, wind, 0f, t, species, translucency);
                AddMeadowVertex(pCenter, tint * 1.08f, wind, .5f, t, species, translucency);
                AddMeadowVertex(pRight, tint * .94f, wind, 1f, t, species, translucency);
            }
            Vector3 tipPoint = basePoint + Vector3.up * (height * (1f - bend * .18f)) +
                direction * (bend * height);
            AddMeadowVertex(tipPoint, tipColor * 1.04f, 1f, .5f, 1f, species, translucency);
            int tip = start + sections * 3;
            for (int segment = 0; segment < sections - 1; segment++)
            {
                int a = start + segment * 3;
                int b = a + 3;
                Triangle(a, b, a + 1);
                Triangle(a + 1, b, b + 1);
                Triangle(a + 1, b + 1, a + 2);
                Triangle(a + 2, b + 1, b + 2);
            }
            int last = start + (sections - 1) * 3;
            Triangle(last, tip, last + 1);
            Triangle(last + 1, tip, last + 2);
        }

        private void AddMeadowVertex(Vector3 p, Color tint, float wind, float u, float v, int species, float translucency)
        {
            vertices.Add(p);
            Color32 stored = tint;
            colors.Add(new Color32((byte)Mathf.RoundToInt(Mathf.Clamp01(wind) * 255f), stored.r, stored.g, stored.b));
            uv.Add(new Vector2(u, v));
            surfaceMask.Add(Vector2.zero);
            grassData.Add(new Vector2(species / 5f, Mathf.Clamp01(translucency)));
        }

        private void MeadowSpikelet(Vector3 center, float size, Color color, Vector3 axis, float wind)
        {
            Vector3 tangent = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.up;
            Vector3 side = Vector3.Cross(tangent, Vector3.up);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.right;
            side.Normalize();
            Vector3 other = Vector3.Cross(tangent, side).normalized;
            int start = vertices.Count;
            AddMeadowVertex(center - tangent * size, color * .82f, wind, .5f, 0f, 5, .5f);
            AddMeadowVertex(center - side * size * .62f, color, wind, 0f, .5f, 5, .5f);
            AddMeadowVertex(center + tangent * size * 1.25f, color * 1.12f, wind, .5f, 1f, 5, .5f);
            AddMeadowVertex(center + side * size * .62f, color * .96f, wind, 1f, .5f, 5, .5f);
            AddMeadowVertex(center + other * size * .35f, color * .92f, wind, .5f, .5f, 5, .5f);
            Triangle(start, start + 1, start + 4);
            Triangle(start + 1, start + 2, start + 4);
            Triangle(start + 2, start + 3, start + 4);
            Triangle(start + 3, start, start + 4);
        }

        internal void MeadowTuft(Vector3 basePoint, Vector3 groundNormal, int species, uint seed,
            float scale, float leanAngle, float health, float dryness, float mowScale, int detailTier, out int bladeCount)
        {
            species = Mathf.Clamp(species, 0, 5);
            var rng = new MeadowRng(seed);
            float[] bladeRanges = species == 5 ? new[] { 1f, 3f } : species == 2 || species == 4 ? new[] { 9f, 15f } :
                species == 3 ? new[] { 6f, 11f } : new[] { 6f, 11f };
            int maxBlades = Mathf.RoundToInt(Mathf.Lerp(bladeRanges[0], bladeRanges[1], rng.Next()));
            if (detailTier == 1) maxBlades = Mathf.Max(species == 5 ? 1 : 2, maxBlades * 2 / 3);
            else if (detailTier >= 2) maxBlades = Mathf.Max(species == 5 ? 1 : 2, maxBlades / 2);
            bladeCount = maxBlades;
            float tuftRadius = (species == 3 || species == 2 ? .075f : species == 1 || species == 4 ? .055f : .035f) * scale;
            Vector3 normal = groundNormal.sqrMagnitude > .01f ? groundNormal.normalized : Vector3.up;
            for (int blade = 0; blade < maxBlades; blade++)
            {
                float radial = rng.Next() * 2f * Mathf.PI;
                float distance = Mathf.Sqrt(rng.Next()) * tuftRadius;
                Vector3 offset = new Vector3(Mathf.Cos(radial) * distance, 0f, Mathf.Sin(radial) * distance);
                float planeY = -(normal.x * offset.x + normal.z * offset.z) / Mathf.Max(.55f, normal.y);
                Vector3 origin = basePoint + offset + Vector3.up * (planeY - .018f * scale);
                float t = rng.Next();
                float height;
                float width;
                float bend;
                Color baseColor, tipColor;
                float translucency;
                switch (species)
                {
                    case 0: // Festuca: narrow upright tussock blades
                        height = Mathf.Lerp(.16f, .42f, t); width = rng.Range(.0024f, .0048f); bend = rng.Range(.05f, .20f);
                        baseColor = new Color(.10f, .16f, .055f); tipColor = new Color(.28f, .34f, .15f); translucency = .38f; break;
                    case 1: // Lolium: broad, deeper green leaves
                        height = Mathf.Lerp(.11f, .30f, t); width = rng.Range(.006f, .0115f); bend = rng.Range(.12f, .36f);
                        baseColor = new Color(.085f, .18f, .045f); tipColor = new Color(.24f, .42f, .12f); translucency = .46f; break;
                    case 2: // Poa: fine blue-green tufts
                        height = Mathf.Lerp(.055f, .21f, t); width = rng.Range(.0018f, .0038f); bend = rng.Range(.18f, .52f);
                        baseColor = new Color(.13f, .21f, .11f); tipColor = new Color(.35f, .47f, .31f); translucency = .60f; break;
                    case 3: // Dactylis: coarse grey-green clump
                        height = Mathf.Lerp(.22f, .49f, t); width = rng.Range(.0055f, .010f); bend = rng.Range(.10f, .30f);
                        baseColor = new Color(.14f, .20f, .085f); tipColor = new Color(.32f, .40f, .24f); translucency = .34f; break;
                    case 4: // Agrostis: very fine, bent, reddish stems
                        height = Mathf.Lerp(.07f, .25f, t); width = rng.Range(.0013f, .0028f); bend = rng.Range(.28f, .68f);
                        baseColor = new Color(.13f, .19f, .075f); tipColor = new Color(.38f, .36f, .21f); translucency = .64f; break;
                    default: // Dry stem with seed head
                        height = Mathf.Lerp(.34f, .68f, t); width = rng.Range(.0014f, .0026f); bend = rng.Range(.04f, .22f);
                        baseColor = new Color(.27f, .23f, .12f); tipColor = new Color(.60f, .53f, .32f); translucency = .42f; break;
                }
                height *= scale * Mathf.Lerp(.74f, 1.06f, health) * mowScale;
                if (dryness > .4f && species != 5) height *= 1f - .12f * dryness;
                if (species == 1 || species == 2) height *= Mathf.Lerp(1f, .72f, mowScale < .8f ? 1f : 0f);
                if (mowScale < .8f && species == 5) { height *= .55f; }
                width *= Mathf.Lerp(.85f, 1.12f, health);
                bend *= Mathf.Lerp(.85f, 1.15f, health);
                float brightness = rng.Range(.82f, 1.12f);
                Color b = baseColor * brightness;
                Color tip = tipColor * rng.Range(.88f, 1.10f);
                // Dryness shifts tips toward muted straw, stronger on lower-moisture ground.
                tip = MeadowBlend(tip, new Color(.55f, .47f, .25f), Mathf.Clamp01(dryness * rng.Range(.35f, .95f)));
                if (species == 5)
                    tip = MeadowBlend(tip, new Color(.70f, .62f, .38f), .25f);
                float bladeAngle = leanAngle + radial * .45f + rng.Range(-.55f, .55f);
                int sections = detailTier == 0 ? (species == 3 ? 6 : 5) : detailTier == 1 ? 3 : 2;
                MeadowBlade(origin, height, width * .5f, bend, bladeAngle, b, tip, species, translucency, sections,
                    seed ^ (uint)(blade * 0x9E3779B9u + 0x51ED270Bu));
                if (species == 5 && blade < 2)
                {
                    Vector3 dir = new Vector3(Mathf.Cos(bladeAngle), 0f, Mathf.Sin(bladeAngle));
                    Vector3 tipBase = origin + Vector3.up * (height * (1f - bend * .18f)) + dir * (bend * height);
                    float head = Mathf.Max(.018f, height * .075f);
                    for (int s = 0; s < 3; s++)
                    {
                        Vector3 spike = tipBase - dir * (head * .9f * s) - Vector3.up * (head * .7f * s);
                        MeadowSpikelet(spike, head * (1f - s * .12f), tip * .98f, Vector3.up, 1f);
                    }
                }
            }
        }

        internal void MeadowHerb(Vector3 basePoint, Vector3 groundNormal, int kind, uint seed, float scale, float dry)
        {
            var rng = new MeadowRng(seed);
            Vector3 normal = groundNormal.sqrMagnitude > .01f ? groundNormal.normalized : Vector3.up;
            Color stem = new Color(.16f, .24f, .09f);
            Color leafGreen = new Color(.18f, .34f, .11f);
            if (kind == 1) // daisy
            {
                Vector3 p = basePoint;
                float h = rng.Range(.08f, .20f) * scale;
                Vector3 dir = new Vector3(rng.Range(-.25f, .25f), 1f, rng.Range(-.25f, .25f)).normalized;
                Vector3 tip = p + dir * h;
                Stem(p, tip, .0045f * scale, .0022f * scale, 4, stem, false, .55f);
                for (int i = 0; i < 2; i++)
                {
                    Vector3 side = new Vector3(Mathf.Cos(i * 2.5f + rng.Next() * 6f), .15f, Mathf.Sin(i * 2.5f + rng.Next() * 6f));
                    Leaf(Vector3.Lerp(p, tip, .25f + i * .2f), side * (.045f * scale), Vector3.Cross(Vector3.up, side) * (.012f * scale),
                        leafGreen * rng.Range(.85f, 1.08f), 5, LeafForm.Oval, .06f);
                }
                float petalLength = rng.Range(.026f, .038f) * scale;
                for (int i = 0; i < 10; i++)
                {
                    float a = i * Mathf.PI * 2f / 10f + rng.Next() * .2f;
                    Vector3 ray = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 petalAxis = ray * petalLength + Vector3.up * (.006f * scale);
                    Leaf(tip, petalAxis, Vector3.Cross(Vector3.up, ray) * (.0085f * scale),
                        new Color(.90f, .89f, .82f) * rng.Range(.95f, 1.04f), 4, LeafForm.Petal, .02f);
                }
                Stem(tip, tip + Vector3.up * (.012f * scale), .009f * scale, .006f * scale, 7,
                    new Color(.86f, .66f, .13f), false, .7f);
            }
            else if (kind == 2) // dandelion
            {
                Vector3 p = basePoint;
                float h = rng.Range(.06f, .16f) * scale;
                Vector3 dir = new Vector3(rng.Range(-.22f, .22f), 1f, rng.Range(-.22f, .22f)).normalized;
                Vector3 tip = p + dir * h;
                Stem(p, tip, .0045f * scale, .0025f * scale, 4, new Color(.22f, .30f, .11f), false, .5f);
                for (int i = 0; i < 4; i++)
                {
                    float a = rng.Next() * 6.283f;
                    Vector3 ray = new Vector3(Mathf.Cos(a), .12f, Mathf.Sin(a));
                    Leaf(p + Vector3.up * .008f * scale, ray * (.085f * scale), Vector3.Cross(Vector3.up, ray) * (.018f * scale),
                        leafGreen * rng.Range(.8f, 1.05f), 6, LeafForm.BirchSerrated, .12f);
                }
                float petalLength = rng.Range(.021f, .030f) * scale;
                for (int i = 0; i < 14; i++)
                {
                    float a = i * Mathf.PI * 2f / 14f + rng.Next() * .2f;
                    Vector3 ray = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Leaf(tip, ray * petalLength + Vector3.up * (.004f * scale),
                        Vector3.Cross(Vector3.up, ray) * (.006f * scale),
                        new Color(.93f, .70f, .10f) * rng.Range(.92f, 1.05f), 3, LeafForm.Petal, .02f);
                }
                Stem(tip, tip + Vector3.up * (.008f * scale), .010f * scale, .007f * scale, 7,
                    new Color(.84f, .62f, .10f), false, .65f);
            }
            else if (kind == 0) // clover
            {
                int stems = detailTierSafe(seed) ? 2 : 3;
                for (int s = 0; s < stems; s++)
                {
                    float a0 = rng.Next() * 6.283f;
                    Vector3 dir = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * (.035f * scale) + Vector3.up * (rng.Range(.045f, .11f) * scale);
                    Vector3 tip = basePoint + dir;
                    Stem(basePoint, tip, .0035f * scale, .002f * scale, 4, stem, false, .6f);
                    for (int l = 0; l < 3; l++)
                    {
                        float a = a0 + l * 2.094f + rng.Next() * .25f;
                        Vector3 ray = new Vector3(Mathf.Cos(a), .16f, Mathf.Sin(a));
                        Leaf(tip, ray * (.030f * scale), Vector3.Cross(Vector3.up, ray) * (.015f * scale),
                            leafGreen * rng.Range(.86f, 1.06f), 4, LeafForm.Oval, .04f);
                    }
                    if (rng.Next() > .42f)
                    {
                        Vector3 flower = tip + Vector3.up * (.016f * scale);
                        Stem(tip, flower, .004f * scale, .004f * scale, 5, new Color(.56f, .35f, .46f), false, .7f);
                        for (int p = 0; p < 5; p++)
                        {
                            float a = p * 1.256f + rng.Next() * .4f;
                            Vector3 ray = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            Leaf(flower, ray * (.010f * scale) + Vector3.up * (.005f * scale),
                                Vector3.Cross(Vector3.up, ray) * (.006f * scale),
                                new Color(.74f, .58f, .70f), 3, LeafForm.Petal, .02f);
                        }
                    }
                }
            }
            else // small meadow herb
            {
                float h = rng.Range(.10f, .22f) * scale;
                Vector3 dir = new Vector3(rng.Range(-.3f, .3f), 1f, rng.Range(-.3f, .3f)).normalized;
                Vector3 tip = basePoint + dir * h;
                Stem(basePoint, tip, .004f * scale, .002f * scale, 4, stem, false, .52f);
                for (int i = 0; i < 3; i++)
                {
                    float a = rng.Next() * 6.283f;
                    Vector3 ray = new Vector3(Mathf.Cos(a), .2f, Mathf.Sin(a));
                    Leaf(Vector3.Lerp(basePoint, tip, .25f + i * .18f), ray * (.04f * scale), Vector3.Cross(Vector3.up, ray) * (.012f * scale),
                        leafGreen * rng.Range(.82f, 1.08f), 5, LeafForm.Oval, .05f);
                }
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 1.256f + rng.Next() * .3f;
                    Vector3 ray = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Leaf(tip, ray * (.014f * scale) + Vector3.up * (.004f * scale),
                        Vector3.Cross(Vector3.up, ray) * (.005f * scale),
                        new Color(.86f, .84f, .68f) * rng.Range(.9f, 1.05f), 3, LeafForm.Petal, .02f);
                }
            }
        }

        private static bool detailTierSafe(uint seed) => (seed & 1u) == 0u;

        private static GameObject Place(Transform parent, Mesh[] meshes, Vector3 position, float scale, Quaternion rotation)
        {
            var item = new GameObject("Verzweigter Laubbaum");
            item.transform.SetParent(parent,false);
            item.transform.SetPositionAndRotation(position,rotation);
            item.transform.localScale = Vector3.one*scale;
            var renderers=new Renderer[meshes.Length];
            for(int lod=0;lod<meshes.Length;lod++)
            {
                var part=new GameObject(lod==0?"Nahdetail":lod==1?"Ferndetail":"Horizontdetail");
                part.transform.SetParent(item.transform,false);
                part.AddComponent<MeshFilter>().sharedMesh=meshes[lod];
                renderers[lod]=part.AddComponent<MeshRenderer>();
                renderers[lod].sharedMaterial=Material;
                if(lod==2)renderers[lod].shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var group=item.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(.08f,new[] {renderers[0]}),new LOD(.025f,new[] {renderers[1]}),
                new LOD(.008f,new[] {renderers[2]}) });
            group.RecalculateBounds();
            return item;
        }
    }
}
