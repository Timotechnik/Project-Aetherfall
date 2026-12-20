using System;
using System.Collections.Generic;
using System.Reflection;
using Aetherfall.Campaign;
using Aetherfall.World;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    public static class WorldSurfaceRegressionChecks
    {
        public static void Run()
        {
            var failures=new List<string>();
            int passed=0;
            void Execute(string name,Action check)
            {
                try { check(); passed++; Debug.Log("WORLD_CHECK_PASS: "+name); }
                catch(Exception error)
                {
                    failures.Add(name+": "+error);
                    Debug.LogError("WORLD_CHECK_FAIL: "+name+": "+error);
                }
            }
            Execute("CheckWeightNormalization",CheckWeightNormalization);
            Execute("CheckReferenceSectorGate",CheckReferenceSectorGate);
            Execute("CheckConservativeErosion",CheckConservativeErosion);
            Execute("CheckAnalyticNormal",CheckAnalyticNormal);
            Execute("CheckGridSampling",CheckGridSampling);
            Execute("CheckWaterPhysics",CheckWaterPhysics);
            Execute("CheckReferenceDeer",CheckReferenceDeer);
            Execute("CheckAdditionalWildlife",CheckAdditionalWildlife);
            Execute("CheckSettlementArchitecture",CheckSettlementArchitecture);
            Execute("CheckOrganicVegetation",CheckOrganicVegetation);
            Execute("CheckRoadSpline",CheckRoadSpline);
            Execute("CheckWorldShaders",CheckWorldShaders);
            Execute("GroundPbrAcceptance.Validate",GroundPbrAcceptance.Validate);
            Execute("CheckGroundMaterialBlend",CheckGroundMaterialBlend);
            Debug.Log($"WORLD_CHECK_SUMMARY: {passed} passed, {failures.Count} failed.");
            if(failures.Count>0)
                throw new InvalidOperationException("World regression failures:\n"+string.Join("\n",failures));
        }

        private static void CheckWeightNormalization()
        {
            SurfaceMaterialWeights normalized=WorldSurfaceSampler.NormalizeWeights(
                new SurfaceMaterialWeights(new Vector4(-2f,2f,0f,0f),new Vector4(0f,0f,3f,1f),2f));
            Require(Mathf.Abs(normalized.Sum-1f)<1e-6f,"all nine material channels normalize together");
            Require(Mathf.Abs(normalized.Ground.y-.25f)<1e-6f&&
                    Mathf.Abs(normalized.Secondary.z-.375f)<1e-6f&&Mathf.Abs(normalized.Secondary.w-.125f)<1e-6f&&
                    Mathf.Abs(normalized.ForestFloor-.25f)<1e-6f,"normalized channel proportions");
            SurfaceMaterialWeights zero=WorldSurfaceSampler.NormalizeWeights(
                new SurfaceMaterialWeights(Vector4.zero,Vector4.zero,0f));
            Require(zero.Ground.x==1f&&zero.Sum==1f,"zero-weight soil fallback");
            SurfaceMaterialWeights invalid=WorldSurfaceSampler.NormalizeWeights(
                new SurfaceMaterialWeights(new Vector4(float.NaN,1f,0f,0f),Vector4.zero,0f));
            Require(invalid.Ground.x==1f&&Mathf.Abs(invalid.Sum-1f)<1e-6f,"non-finite weight fallback");
        }

        private static void CheckReferenceSectorGate()
        {
            Require(WorldSurfaceSampler.ReferenceBlend(170f,710f)==1f,"full reference-sector interior blend");
            Require(WorldSurfaceSampler.ReferenceBlend(49.99f,710f)==0f&&
                    WorldSurfaceSampler.ReferenceBlend(290f,710f)==0f,"outside reference-sector legacy blend");
            Require(Mathf.Abs(WorldSurfaceSampler.ReferenceBlend(56f,710f)-.5f)<1e-6f,
                "smooth twelve-metre reference-sector edge");
        }

        private static void CheckConservativeErosion()
        {
            const int width=5,rows=4;
            int count=width*(rows+1);
            var heights=new float[count];
            var protection=new float[count];
            var blend=new float[count];
            var transport=new float[count];
            for(int z=0;z<=rows;z++)
            for(int x=0;x<width;x++)blend[z*width+x]=x==0||x==width-1||z==0||z==rows?0f:1f;
            heights[2*width+2]=3f;
            protection[2*width+3]=1f;
            float initialHeight=0f;
            for(int i=0;i<count;i++)initialHeight+=heights[i];

            Require(WorldSurfaceSampler.ApplyConservativeErosion(heights,protection,blend,transport,
                width,rows,1f,.35f,.08f,3),"buffered erosion accepts valid finite inputs");
            float finalHeight=0f,transportTotal=0f;
            bool moved=false;
            for(int i=0;i<count;i++)
            {
                finalHeight+=heights[i];
                transportTotal+=transport[i];
                Require(WorldSurfaceSampler.Finite(heights[i])&&WorldSurfaceSampler.Finite(transport[i]),
                    "erosion outputs remain finite");
                if(protection[i]>.5f||blend[i]==0f)
                    Require(heights[i]==(i==2*width+2?3f:0f),"protected and out-of-sector heights remain unchanged");
                if(Mathf.Abs(heights[i]-(i==2*width+2?3f:0f))>1e-6f)moved=true;
            }
            Require(Mathf.Abs(initialHeight-finalHeight)<1e-5f&&Mathf.Abs(transportTotal)<1e-5f,
                "height and transported material are conservative");
            Require(moved,"unprotected reference-sector terrain erodes");
            heights[0]=float.NaN;
            Require(!WorldSurfaceSampler.ApplyConservativeErosion(heights,protection,blend,transport,
                width,rows,1f),"non-finite erosion input rejection");
        }

        private static void CheckAnalyticNormal()
        {
            Vector3 normal=WorldSurfaceSampler.SurfaceNormal((x,z)=>2f*x-3f*z+4f,-7.5f,-3.25f,.25f);
            Vector3 expected=new Vector3(-2f,1f,3f).normalized;
            Require(Vector3.Distance(normal,expected)<1e-6f,"analytic ramp normal at negative coordinates");
            bool rejected=false;
            try { WorldSurfaceSampler.SurfaceNormal((x,z)=>x+z,0f,0f,0f); }
            catch(ArgumentOutOfRangeException) { rejected=true; }
            Require(rejected,"normal sampling rejects a non-positive step");
            for(int sx=-8;sx<=8;sx++)
            for(int sz=-8;sz<=8;sz++)
            {
                float dx=sx*.5f,dz=sz*.5f;
                Vector3 n=new Vector3(-dx,1f,-dz).normalized;
                Vector4 packed=WorldAtlas.GroundTangent(n);
                Vector3 tangent=new Vector3(packed.x,packed.y,packed.z);
                Vector3 bitangent=Vector3.Cross(n,tangent)*packed.w;
                Require(Vector3.Distance(tangent,new Vector3(1f,dx,0f).normalized)<1e-5f,
                    "ground tangent follows increasing world X");
                Require(Mathf.Abs(Vector3.Dot(n,tangent))<1e-5f&&
                    Mathf.Abs(bitangent.magnitude-1f)<1e-5f&&bitangent.z>0f,
                    "ground tangent basis is orthonormal with positive world Z handedness");
            }
        }

        private static void CheckGridSampling()
        {
            const int width=5,rows=4;
            const float grid=1f,minX=-2f,minZ=-3f;
            int count=width*(rows+1);
            var vertices=new Vector3[count];
            var ground=new Color[count];
            var secondary=new Color[count];
            var forestFloor=new float[count];
            var moisture=new float[count];
            var road=new float[count];
            var meadow=new float[count];
            var shore=new float[count];
            for(int z=0;z<=rows;z++)
            for(int x=0;x<width;x++)
            {
                int index=z*width+x;
                float wx=minX+x*grid,wz=minZ+z*grid;
                vertices[index]=new Vector3(wx,.25f*wx+.5f*wz+2f,wz);
                ground[index]=new Color(1f,2f,0f,0f);
                secondary[index]=new Color(0f,0f,1f,2f);
                forestFloor[index]=1f;
                moisture[index]=x/(float)(width-1);
                road[index]=.4f;
                meadow[index]=z/(float)rows;
                shore[index]=wx+wz;
            }

            Require(WorldSurfaceSampler.TrySample(vertices,ground,secondary,forestFloor,moisture,road,meadow,shore,
                width,rows,grid,minX,minZ,-.5f,-1.5f,out WorldSurfaceSample sample),
                "negative-coordinate global-grid sample");
            Require(Mathf.Abs(sample.Height-1.125f)<1e-6f,"mesh-triangle height interpolation");
            Require(Vector3.Distance(sample.Normal,new Vector3(-.25f,1f,-.5f).normalized)<1e-5f,
                "central-difference normal on an analytic ramp");
            Require(Mathf.Abs(sample.Materials.Sum-1f)<1e-6f&&Mathf.Abs(sample.Materials.Ground.x-1f/3f)<1e-6f&&
                    Mathf.Abs(sample.Materials.Ground.y-2f/3f)<1e-6f&&
                    Mathf.Abs(sample.Materials.Secondary.x+sample.Materials.Secondary.y+
                        sample.Materials.Secondary.z+sample.Materials.Secondary.w)<1e-6f&&
                    sample.Materials.ForestFloor==0f,"outside reference sector retains legacy ground weights");
            Require(Mathf.Abs(sample.Moisture-.375f)<1e-6f&&Mathf.Abs(sample.RoadMask-.4f)<1e-6f&&
                    Mathf.Abs(sample.VegetationDensity-.375f)<1e-6f,"sampled moisture, road and meadow fields");

            for(int i=0;i<vertices.Length;i++)
            {
                Vector3 shifted=vertices[i];
                shifted.x+=170f;shifted.z+=711f;
                vertices[i]=shifted;
            }
            float referenceMinX=minX+170f,referenceMinZ=minZ+711f;
            Require(WorldSurfaceSampler.TrySample(vertices,ground,secondary,forestFloor,moisture,road,meadow,shore,
                width,rows,grid,referenceMinX,referenceMinZ,169.5f,709.5f,out WorldSurfaceSample reference),
                "positive-coordinate reference-sector sample");
            Require(Mathf.Abs(reference.Materials.Sum-1f)<1e-6f&&Mathf.Abs(reference.Materials.Ground.y-2f/7f)<1e-6f&&
                    Mathf.Abs(reference.Materials.Secondary.z-1f/7f)<1e-6f&&Mathf.Abs(reference.Materials.Secondary.w-2f/7f)<1e-6f&&
                    Mathf.Abs(reference.Materials.ForestFloor-1f/7f)<1e-6f,
                "reference sector blends all nine material weights");

            Require(WorldSurfaceSampler.TrySample(vertices,ground,secondary,forestFloor,moisture,road,meadow,shore,
                width,rows,grid,referenceMinX,referenceMinZ,170f,709.5f,out WorldSurfaceSample boundary),
                "global tile-boundary sample");
            Require(Mathf.Abs(boundary.Height-1.25f)<1e-6f,"shared boundary height");
            Require(WorldSurfaceSampler.TrySample(vertices,ground,secondary,forestFloor,moisture,road,meadow,shore,
                width,rows,grid,referenceMinX,referenceMinZ,172f,712f,out WorldSurfaceSample maximum),"inclusive outer grid vertex");
            Require(WorldSurfaceSampler.Finite(maximum.Height)&&WorldSurfaceSampler.Finite(maximum.Normal.y),
                "finite sample at inclusive world bounds");
            Require(!WorldSurfaceSampler.TrySample(vertices,ground,secondary,forestFloor,moisture,road,meadow,shore,
                width,rows,grid,referenceMinX,referenceMinZ,referenceMinX-.01f,709.5f,out _),"out-of-bounds sample rejection");
            Require(!WorldSurfaceSampler.TrySample(vertices,ground,secondary,forestFloor,moisture,road,meadow,shore,
                width,rows,0f,minX,minZ,-.5f,-1.5f,out _),"invalid grid spacing rejection");
        }

        private static void CheckWaterPhysics()
        {
            float previous=WaterLandscape.RiverLevelAt(-1200f);
            foreach(float x in new[]{-900f,-700f,-500f,-350f,-190f,0f,305f,400f,580f})
            {
                float level=WaterLandscape.RiverLevelAt(x);
                Require(level>=previous,"monotonic river level");
                previous=level;
            }
            Require(Mathf.Abs(WaterLandscape.WaterLevel(-1175f,-725f)-
                    WaterLandscape.WaterLevel(-1200f,-735f))<1e-6f,"constant bay level");
            Require(Mathf.Abs(WaterLandscape.WaterLevel(425f,-720f)-
                    WaterLandscape.WaterLevel(440f,-720f))<1e-6f,"constant upland lake level");
            Require(Mathf.Abs(WaterLandscape.WaterLevel(-300f,-600f)-
                    WaterLandscape.WaterLevel(-310f,-598f))<1e-6f,"constant reed lake level");

            foreach(Vector4 wind in new[]{Vector4.zero,new Vector4(.6f,.8f,1f,1f),
                new Vector4(-1f,0f,.5f,.3f),new Vector4(0f,-1f,1f,0f)})
            foreach(float depth in new[]{0f,.05f,.25f,.5f,1f,3f})
            foreach(float time in new[]{0f,2.4f,11f,37f})
            foreach(float x in new[]{-1175f,-300f,-100f,425f})
            {
                const float z=-720f,step=.05f;
                float fade=Mathf.Clamp01(depth),strength=Mathf.Clamp01(wind.z),storm=Mathf.Clamp01(wind.w);
                float bound=(.051f+.072f*strength+.167f*storm)*fade;
                float height=WaterLandscape.WaveHeight(x,z,time,depth,wind);
                Require(Mathf.Abs(height)<=bound+1e-5f,"bounded three-component wave amplitude");
                Vector3 normal=WaterLandscape.WaveNormal(x,z,time,depth,wind);
                Require(Mathf.Abs(normal.magnitude-1f)<1e-5f&&normal.y>.95f,"unit upward wave normal");
                float dx=(WaterLandscape.WaveHeight(x+step,z,time,depth,wind)-
                    WaterLandscape.WaveHeight(x-step,z,time,depth,wind))/(2f*step);
                float dz=(WaterLandscape.WaveHeight(x,z+step,time,depth,wind)-
                    WaterLandscape.WaveHeight(x,z-step,time,depth,wind))/(2f*step);
                Vector3 numerical=new Vector3(-dx,1f,-dz).normalized;
                Require(Vector3.Distance(normal,numerical)<.004f,"analytic wave normal matches height gradient");
                float next=WaterLandscape.WaveHeight(x,z,time+.001f,depth,wind);
                Require(Mathf.Abs(height-next)<.001f,"continuous wave phase over time");
                if(depth==0f)Require(Mathf.Abs(height)<1e-7f&&Vector3.Distance(normal,Vector3.up)<1e-6f,
                    "waves vanish at clipped zero-depth shoreline");
            }

            WaterTraversalState state=WaterTraversalState.Dry;
            state=WaterLandscape.AdvanceTraversalState(state,true,.2f);
            Require(state==WaterTraversalState.Wading,"dry-to-wading transition");
            state=WaterLandscape.AdvanceTraversalState(state,true,.69f);
            Require(state==WaterTraversalState.Wading,"wading hysteresis below swim entry");
            state=WaterLandscape.AdvanceTraversalState(state,true,.70f);
            Require(state==WaterTraversalState.Swimming,"swimming entry at 0.70 immersion");
            state=WaterLandscape.AdvanceTraversalState(state,true,.56f);
            Require(state==WaterTraversalState.Swimming,"swimming hysteresis above exit threshold");
            state=WaterLandscape.AdvanceTraversalState(state,true,.55f);
            Require(state==WaterTraversalState.Wading,"swimming exit at 0.55 immersion");
            state=WaterLandscape.AdvanceTraversalState(state,false,0f);
            Require(state==WaterTraversalState.Dry,"wading-to-dry transition");
        }

        private static void CheckReferenceDeer()
        {
            var root=new GameObject("Temporary wildlife regression root");
            try
            {
                GameObject deer=WildlifeReference.CreateReferenceDeer(root.transform,Vector3.zero,0xD33);
                SkinnedMeshRenderer skin=deer?deer.GetComponent<SkinnedMeshRenderer>():null;
                Require(skin&&skin.sharedMesh&&skin.bones.Length==13&&
                        skin.sharedMesh.bindposes.Length==skin.bones.Length&&skin.sharedMesh.vertexCount>500,
                    "reference deer uses a weighted skinned anatomy mesh");
                BoneWeight[] weights=skin.sharedMesh.boneWeights;
                var influencedBones=new HashSet<int>();
                for(int i=0;i<weights.Length;i++)
                {
                    BoneWeight weight=weights[i];
                    float sum=weight.weight0+weight.weight1+weight.weight2+weight.weight3;
                    Require(Mathf.Abs(sum-1f)<1e-5f,"deer skin vertex weights normalize");
                    if(weight.weight0>0f)influencedBones.Add(weight.boneIndex0);
                    if(weight.weight1>0f)influencedBones.Add(weight.boneIndex1);
                    if(weight.weight2>0f)influencedBones.Add(weight.boneIndex2);
                    if(weight.weight3>0f)influencedBones.Add(weight.boneIndex3);
                }
                Require(influencedBones.Count==skin.bones.Length,"body, neck, head, ears and four limb pairs have weighted bones");
                Require(deer.GetComponentsInChildren<MeshRenderer>(true).Length==0&&
                        deer.GetComponent<CapsuleCollider>()&&deer.GetComponent<CapsuleCollider>().isTrigger,
                    "deer has no visible primitive joint pieces and a nonblocking interaction collider");
                Type motionType=typeof(WorldAtlas).Assembly.GetType("Aetherfall.Campaign.DeerReferenceMotion",true);
                Component motionComponent=deer.GetComponent(motionType);
                MethodInfo setState=motionType.GetMethod("SetReferenceState",BindingFlags.Instance|BindingFlags.Public);
                PropertyInfo current=motionType.GetProperty("CurrentState",BindingFlags.Instance|BindingFlags.NonPublic);
                Require(motionComponent&&setState!=null&&current!=null,"reference deer motion state controller is attached");
                foreach(string stateName in new[]{"Stand","Graze","Walk","Flee","Drink"})
                {
                    object state=Enum.Parse(typeof(DeerMotionState),stateName);
                    setState.Invoke(motionComponent,new[]{state});
                    Require(current.GetValue(motionComponent,null).Equals(state),
                        "reference deer state pose: "+stateName);
                }
                Material skinMaterial=skin.sharedMaterial;
                Require(skinMaterial&&skinMaterial.GetTexture("_MainTex")&&skinMaterial.GetTexture("_BumpMap"),
                    "weather-aware procedural deer hide maps are assigned");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void CheckAdditionalWildlife()
        {
            var root=new GameObject("Temporary additional wildlife regression root");
            var meshes=new List<Mesh>();
            try
            {
                Type factory=typeof(WildlifeReference);
                foreach(string methodName in new[]{"CreateHare","CreateBird","CreateForestMammal","CreateSmallWildlife"})
                {
                    MethodInfo method=factory.GetMethod(methodName,BindingFlags.Static|BindingFlags.NonPublic);
                    Require(method!=null,"wildlife production factory "+methodName);
                    bool variants=method.GetParameters().Length==4;
                    for(int variant=0;variant<(variants?2:1);variant++)
                    {
                        object[] args=variants?new object[]{root.transform,Vector3.zero,17,variant==1}:
                            new object[]{root.transform,Vector3.zero,17};
                        int before=root.transform.childCount;
                        method.Invoke(null,args);
                        Require(root.transform.childCount==before+1,methodName+" creates exactly one animal");
                        var animal=root.transform.GetChild(before);
                        string motionName=methodName=="CreateHare"?"HareMotion":
                            methodName=="CreateBird"?"WoodlandBirdMotion":
                            methodName=="CreateForestMammal"?"ForestMammalMotion":"SmallWildlifeMotion";
                        Type motionType=factory.Assembly.GetType("Aetherfall.Campaign."+motionName,true);
                        var motion=animal.GetComponent(motionType) as Behaviour;
                        Require(motion&&motion.enabled,methodName+" active movement controller");
                        var skin=animal.GetComponent<SkinnedMeshRenderer>();
                        Require(skin&&skin.sharedMesh&&skin.bones.Length>=3,methodName+" skinned geometry");
                        Mesh mesh=skin.sharedMesh;
                        meshes.Add(mesh);
                        Require(mesh.vertexCount>0&&mesh.bindposes.Length==skin.bones.Length&&
                            mesh.colors.Length==mesh.vertexCount&&mesh.uv.Length==mesh.vertexCount,
                            methodName+" complete mesh attributes");
                        RequireOrganicMesh(mesh,mesh.vertexCount,mesh.triangles.Length/3,methodName);
                        foreach(BoneWeight weight in mesh.boneWeights)
                        {
                            Require(Mathf.Abs(weight.weight0+weight.weight1+weight.weight2+weight.weight3-1f)<1e-5f,
                                methodName+" normalized bone weights");
                            float[] influences={weight.weight0,weight.weight1,weight.weight2,weight.weight3};
                            int[] indices={weight.boneIndex0,weight.boneIndex1,weight.boneIndex2,weight.boneIndex3};
                            for(int slot=0;slot<4;slot++)
                                Require(influences[slot]>=0f&&(influences[slot]==0f||
                                    (indices[slot]>=0&&indices[slot]<skin.bones.Length)),
                                    methodName+" valid bone influence");
                        }
                        Require(skin.sharedMaterial&&skin.sharedMaterial.shader.name=="Aetherfall/WildlifeSurface",
                            methodName+" integrated wildlife material");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                foreach(Mesh mesh in meshes)if(mesh)UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        private static void CheckSettlementArchitecture()
        {
            var parent=new GameObject("Temporary settlement regression root");
            try
            {
                Type type=typeof(WorldAtlas).Assembly.GetType("Aetherfall.Campaign.SettlementArchitecture",true);
                var constructor=type.GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic)[0];
                var assembly=typeof(WorldAtlas).Assembly;
                const BindingFlags staticMethods=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
                var catalogType=assembly.GetType("Aetherfall.Campaign.CampaignCatalog",true);
                var catalog=catalogType.GetMethod("Load",staticMethods, null,Type.EmptyTypes,null).Invoke(null,null);
                var dialoguesType=assembly.GetType("Aetherfall.Campaign.CampaignDialogues",true);
                var dialogues=dialoguesType.GetMethod("Load",staticMethods).Invoke(null,new[]{catalog});
                var towns=assembly.GetType("Aetherfall.Campaign.SettlementCatalog",true)
                    .GetMethod("Load",staticMethods).Invoke(null,new[]{catalog,dialogues}) as System.Collections.IEnumerable;
                Require(towns!=null,"settlement definitions available");
                int count=0;
                foreach(object town in towns)
                {
                    constructor.Invoke(new object[]{town,parent.transform});
                    Transform root=parent.transform.GetChild(parent.transform.childCount-1);
                    int panes=0,barriers=0,rooms=0;
                    foreach(Transform item in root)
                    {
                        if(item.name.EndsWith(" Rückfenster Glas"))
                        {
                            panes++;
                            Require(item.GetComponent<Renderer>()&&item.GetComponent<Collider>()&&!item.GetComponent<Collider>().enabled,
                                "window glass is visible without duplicate collision");
                        }
                        if(item.name.EndsWith(" Fenster Sicherheitskollision"))
                        {
                            barriers++;
                            var box=item.GetComponent<BoxCollider>();
                            Require(box&&box.enabled&&!box.isTrigger&&!item.GetComponent<Renderer>(),
                                "window has invisible solid collision");
                        }
                        if(item.name.EndsWith(" Innenbeleuchtung"))rooms++;
                        if(item.name.EndsWith(" Fassadenfuge")||item.name.EndsWith(" Stoßfuge")||item.name.EndsWith(" Dachfalz"))
                            Require(item.GetComponent<Collider>()&&!item.GetComponent<Collider>().enabled,"decorative facade does not block movement");
                    }
                    Require(rooms==2&&panes==10&&barriers==10,"settlement has two rooms and ten protected window openings");
                    count++;
                }
                Require(count==5,"all five settlements checked");
            }
            finally{UnityEngine.Object.DestroyImmediate(parent);}
        }

        private static void CheckOrganicVegetation()
        {
            Type geometryType=typeof(WorldAtlas).Assembly.GetType("Aetherfall.World.VegetationGeometry",true);
            Type leafFormType=geometryType.GetNestedType("LeafForm",BindingFlags.NonPublic);
            MethodInfo grassMethod=geometryType.GetMethod("GrassBlade",BindingFlags.Instance|BindingFlags.NonPublic);
            MethodInfo leafMethod=geometryType.GetMethod("Leaf",BindingFlags.Instance|BindingFlags.NonPublic);
            MethodInfo stumpMethod=geometryType.GetMethod("Stump",BindingFlags.Instance|BindingFlags.NonPublic);
            MethodInfo stemMethod=geometryType.GetMethod("Stem",BindingFlags.Instance|BindingFlags.NonPublic);
            MethodInfo finishMethod=geometryType.GetMethod("Finish",BindingFlags.Instance|BindingFlags.NonPublic);
            FieldInfo verticesField=geometryType.GetField("vertices",BindingFlags.Instance|BindingFlags.NonPublic);
            FieldInfo colorsField=geometryType.GetField("colors",BindingFlags.Instance|BindingFlags.NonPublic);
            FieldInfo indicesField=geometryType.GetField("indices",BindingFlags.Instance|BindingFlags.NonPublic);
            FieldInfo maskField=geometryType.GetField("surfaceMask",BindingFlags.Instance|BindingFlags.NonPublic);
            FieldInfo seamsField=geometryType.GetField("seamPairs",BindingFlags.Instance|BindingFlags.NonPublic);
            Require(grassMethod!=null&&leafMethod!=null&&stumpMethod!=null&&stemMethod!=null&&finishMethod!=null&&
                    verticesField!=null&&colorsField!=null&&indicesField!=null&&maskField!=null&&seamsField!=null,
                "production vegetation mesh builder and data are available");

            object grass=Activator.CreateInstance(geometryType,true);
            grassMethod.Invoke(grass,new object[]{Vector3.zero,new Vector3(0f,.8f,.15f),new Vector3(.035f,0f,0f),Color.green});
            var grassVertices=(List<Vector3>)verticesField.GetValue(grass);
            var grassColors=(List<Color32>)colorsField.GetValue(grass);
            var grassIndices=(List<int>)indicesField.GetValue(grass);
            var grassMask=(List<Vector2>)maskField.GetValue(grass);
            Require(grassVertices.Count==22&&grassIndices.Count==78,"reference grass has 22 vertices and 26 triangles");
            Require(grassColors[0].r==0&&grassColors[21].r==255&&
                    grassColors[0].g==0&&Mathf.Abs(grassColors[0].b-142)<=1&&grassColors[0].a==0,
                "grass wind weight is COLOR.r and tint is packed in GBA");
            Require(grassMask[0].y==0f&&grassMask[grassMask.Count-1].y==0f,
                "unapproved grass receives no advanced leaf-material blend");
            Vector3 rootSide=(grassVertices[2]-grassVertices[0]).normalized;
            Vector3 upperSide=(grassVertices[20]-grassVertices[18]).normalized;
            Vector3 upperTangent=(Vector3.up*.8f+new Vector3(0f,0f,.15f)*1.6f).normalized;
            Require(Mathf.Abs(Vector3.Dot(rootSide,Vector3.up))<1e-6f&&
                    Mathf.Abs(Vector3.Dot(upperSide,upperTangent))<.08f,
                "grass cross-section remains orthogonal to its analytic spline tangent");
            Mesh grassMesh=(Mesh)finishMethod.Invoke(grass,new object[]{"GrassBlade regression"});
            RequireOrganicMesh(grassMesh,22,26,"grass blade");
            UnityEngine.Object.DestroyImmediate(grassMesh);

            object leaf=Activator.CreateInstance(geometryType,true);
            object oval=Enum.Parse(leafFormType,"Oval");
            leafMethod.Invoke(leaf,new object[]{Vector3.zero,new Vector3(0f,.8f,0f),new Vector3(.16f,0f,0f),Color.green,12,oval,.08f});
            var leafVertices=(List<Vector3>)verticesField.GetValue(leaf);
            var leafColors=(List<Color32>)colorsField.GetValue(leaf);
            var leafIndices=(List<int>)indicesField.GetValue(leaf);
            var leafUv=(List<Vector2>)geometryType.GetField("uv",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(leaf);
            var leafMask=(List<Vector2>)maskField.GetValue(leaf);
            Require(leafVertices.Count==35&&leafIndices.Count==132,"12-segment leaf has 35 vertices and 44 triangles");
            Require(leafColors[0].r==0&&leafColors[leafColors.Count-1].r==255,
                "leaf wind weight rises from the petiole to the tip");
            Require(leafUv[leafUv.Count-1].y>4f,"leaf texture coordinates use world-scale detail");
            Require(leafMask[0].y==0f&&leafMask[leafMask.Count-1].y==0f,
                "unapproved leaf mesh remains on the legacy material profile");
            Mesh leafMesh=(Mesh)finishMethod.Invoke(leaf,new object[]{"Leaf regression"});
            RequireOrganicMesh(leafMesh,35,44,"segmented leaf");
            UnityEngine.Object.DestroyImmediate(leafMesh);

            object oak=Activator.CreateInstance(geometryType,true);
            object oakProfile=Enum.Parse(leafFormType,"OakLobed");
            leafMethod.Invoke(oak,new object[]{Vector3.zero,new Vector3(0f,.8f,0f),new Vector3(.16f,0f,0f),Color.green,12,oakProfile,.08f});
            var oakVertices=(List<Vector3>)verticesField.GetValue(oak);
            Require(Vector3.Distance(leafVertices[7],oakVertices[7])>.001f,"oak profile differs from oval contour");
            UnityEngine.Object.DestroyImmediate((Mesh)finishMethod.Invoke(oak,new object[]{"Oak leaf profile regression"}));

            PropertyInfo materialProperty=geometryType.GetProperty("Material",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
            Material vegetationMaterial=materialProperty!=null?(Material)materialProperty.GetValue(null):null;
            Require(vegetationMaterial&&vegetationMaterial.GetTexture("_LeafTex")&&
                    vegetationMaterial.GetTexture("_LeafNormal"),"procedural leaf albedo and normal maps are connected");
            object stem=Activator.CreateInstance(geometryType,true);
            stemMethod.Invoke(stem,new object[]{Vector3.zero,Vector3.up,.12f,.01f,8,Color.white,true,.5f});
            var stemMask=(List<Vector2>)maskField.GetValue(stem);
            var stemColors=(List<Color32>)colorsField.GetValue(stem);
            Require(stemMask.Count==29&&stemMask[0].x==1f&&stemMask[0].y==0f&&stemColors[0].r==128,
                "bark classification and progressive trunk stiffness are encoded");
            Mesh stemMesh=(Mesh)finishMethod.Invoke(stem,new object[]{"Stem seam regression"});
            Vector3[] normals=stemMesh.normals;
            foreach(Vector2Int seam in (List<Vector2Int>)seamsField.GetValue(stem))
                Require(Vector3.Distance(normals[seam.x],normals[seam.y])<1e-6f,"cylindrical stem seam normals are welded");
            Require(normals[27].y<-.99f&&normals[28].y>.99f,"stem cap normals face outward");
            RequireOrganicMesh(stemMesh,29,48,"capped stem");
            UnityEngine.Object.DestroyImmediate(stemMesh);

            MethodInfo buildTree=geometryType.GetMethod("BuildTreeMesh",BindingFlags.Static|BindingFlags.NonPublic);
            Mesh legacyTree=(Mesh)buildTree.Invoke(null,new object[]{0,0,0,false});
            Mesh referenceOak=(Mesh)buildTree.Invoke(null,new object[]{0,0,0,true});
            Vector2[] legacyBlend=legacyTree.uv2,oakBlend=referenceOak.uv2;
            Require(legacyTree.vertexCount>0&&referenceOak.vertexCount>0&&legacyBlend.Length==legacyTree.vertexCount&&
                    oakBlend.Length==referenceOak.vertexCount,"regional tree meshes are generated through the production builder");
            for(int i=0;i<legacyBlend.Length;i++)Require(legacyBlend[i].y==0f,"unapproved tree retains legacy leaf materials");
            for(int i=0;i<oakBlend.Length;i++)Require(oakBlend[i].y==1f,"reference oak alone receives advanced leaf materials");
            UnityEngine.Object.DestroyImmediate(legacyTree);
            UnityEngine.Object.DestroyImmediate(referenceOak);

            object stump=Activator.CreateInstance(geometryType,true);
            stumpMethod.Invoke(stump,new object[]{Vector3.zero,.4f,1.2f,3,new Color(.3f,.2f,.1f),new Color(.72f,.55f,.34f)});
            Mesh stumpMesh=(Mesh)finishMethod.Invoke(stump,new object[]{"Organic stump regression"});
            RequireOrganicMesh(stumpMesh,231,384,"organic cut stump with buttress roots");
            UnityEngine.Object.DestroyImmediate(stumpMesh);
        }

        private static void CheckRoadSpline()
        {
            Func<float,float,float> slope=(x,z)=>.1f*x+.05f*z;
            RoadCenterline path=RoadSplineMesh.Resample(Vector3.zero,new Vector3(30f,0f,0f),5f,slope,1f,0f);
            Require(path.Points.Length>30&&Mathf.Abs(path.Points[0].x)<1e-6f&&
                    Mathf.Abs(path.Points[path.Points.Length-1].x-30f)<1e-6f,"resampled road endpoints and sub-metre path");
            float previous=0f;
            for(int i=1;i<path.Points.Length;i++)
            {
                float step=Vector3.Distance(path.Points[i-1],path.Points[i]);
                Require(step<=1.001f&&path.ArcLengths[i]>=previous,"road arc-length spacing is bounded and monotonic");
                previous=path.ArcLengths[i];
            }
            Vector3 quarter=RoadSplineMesh.Sample(path,path.Length*.25f,out Vector3 tangent);
            Require(Mathf.Abs(quarter.z)>.1f&&Mathf.Abs(tangent.y)<1e-6f,
                "S-curve retains lateral curvature and horizontal frame tangent");
            Mesh asphalt=RoadSplineMesh.BuildSurface(path,3f,.065f,slope);
            RequireOrganicMesh(asphalt,path.Points.Length*9,(path.Points.Length-1)*16,"crowned asphalt ribbon");
            foreach(Vector3 normal in asphalt.normals)
                Require(normal.y>.95f,"road normals point up along a sloped route");
            Vector2[] uv=asphalt.uv;
            Require(Mathf.Abs(uv[(path.Points.Length-1)*9].y-path.Length/6f)<1e-4f,
                "road UV length is continuous and scaled in six-metre texture repeats");
            Mesh shoulders=RoadSplineMesh.BuildShoulders(path,3f,1.3f,slope);
            RequireOrganicMesh(shoulders,path.Points.Length*8,(path.Points.Length-1)*12,"separate gravel shoulder ribbons");
            Mesh junction=RoadSplineMesh.BuildJunction(new Vector3(5f,0f,5f),
                new[]{Vector2.right,Vector2.left,Vector2.up,Vector2.down},new[]{3f,3f,3f,3f},slope);
            Require(junction.vertexCount>5&&(junction.vertexCount-1)%8==0,"eight radial junction rings");
            RequireOrganicMesh(junction,junction.vertexCount,(junction.vertexCount-1)/8*15,"subdivided four-way road junction");
            foreach(Vector3 normal in junction.normals)
                Require(normal.y>.95f,"junction normals face upward");
            UnityEngine.Object.DestroyImmediate(asphalt);
            UnityEngine.Object.DestroyImmediate(shoulders);
            UnityEngine.Object.DestroyImmediate(junction);
        }

        private static void RequireOrganicMesh(Mesh mesh,int expectedVertices,int expectedTriangles,string name)
        {
            int actualVertices=mesh?mesh.vertexCount:0;
            int actualTriangles=mesh?mesh.triangles.Length/3:0;
            Require(mesh&&actualVertices==expectedVertices&&actualTriangles==expectedTriangles,
                $"{name} vertex/index counts (vertices={actualVertices}/{expectedVertices}, triangles={actualTriangles}/{expectedTriangles})");
            Vector3[] vertices=mesh.vertices;
            int[] indices=mesh.triangles;
            for(int i=0;i<vertices.Length;i++)
                Require(WorldSurfaceSampler.Finite(vertices[i].x)&&WorldSurfaceSampler.Finite(vertices[i].y)&&
                        WorldSurfaceSampler.Finite(vertices[i].z),name+" finite vertices");
            for(int i=0;i<indices.Length;i+=3)
            {
                int ia=indices[i],ib=indices[i+1],ic=indices[i+2];
                Require(ia>=0&&ib>=0&&ic>=0&&ia<vertices.Length&&ib<vertices.Length&&ic<vertices.Length,
                    name+" valid triangle indices");
                Vector3 ab=vertices[ib]-vertices[ia],ac=vertices[ic]-vertices[ia];
                float edgeProduct=ab.sqrMagnitude*ac.sqrMagnitude;
                float areaSquared=Vector3.Cross(ab,ac).sqrMagnitude;
                Require(edgeProduct>0f&&WorldSurfaceSampler.Finite(areaSquared)&&
                    areaSquared>edgeProduct*1e-10f,name+" nondegenerate triangles");
            }
        }

        private static void CheckWorldShaders()
        {
            Shader ground=Resources.Load<Shader>("GroundSurface");
            Shader water=Resources.Load<Shader>("SurfaceWater");
            Shader vegetation=Resources.Load<Shader>("Vegetation");
            Shader signs=Resources.Load<Shader>("WorldSign");
            Shader wildlife=Resources.Load<Shader>("WildlifeSurface");
            Shader rocks=Resources.Load<Shader>("WeatheredRock");
            Require(wildlife&&!ShaderUtil.ShaderHasError(wildlife),"wildlife surface shader compiles");
            Require(rocks&&!ShaderUtil.ShaderHasError(rocks),"weathered rock shader compiles");
            Require(ground&&!ShaderUtil.ShaderHasError(ground),"packed nine-channel ground shader compiles");
            Require(water&&!ShaderUtil.ShaderHasError(water),"shared physical water shader compiles");
            Require(vegetation&&!ShaderUtil.ShaderHasError(vegetation),"double-sided, texture-backed vegetation shader compiles");
            Require(signs&&!ShaderUtil.ShaderHasError(signs),"depth-tested world text shader compiles");
        }

        private static void CheckGroundMaterialBlend()
        {
            Shader shader=Resources.Load<Shader>("GroundSurface");
            var material=new Material(shader);
            var plane=new GameObject("Temporary production ground blend regression");
            Camera camera=null;
            Light light=null;
            RenderTexture target=null;
            Texture2D pixels=null;
            Texture2D regional=null;
            float previousBlend=Shader.GetGlobalFloat("_AetherfallReferenceMaterialBlend");
            float previousWetness=Shader.GetGlobalFloat("_AetherfallWeatherWetness");
            RenderTexture previousTarget=RenderTexture.active;
            try
            {
                var mesh=new Mesh{name="Ground material blend regression quad"};
                mesh.vertices=new[]{new Vector3(-2f,0f,-2f),new Vector3(2f,0f,-2f),
                    new Vector3(2f,0f,2f),new Vector3(-2f,0f,2f)};
                mesh.triangles=new[]{0,2,1,0,3,2};
                mesh.colors=new[]{new Color(.752f,0f,.027f,1f),new Color(.752f,0f,.027f,1f),
                    new Color(.752f,0f,.027f,1f),new Color(.752f,0f,.027f,1f)};
                mesh.SetUVs(1,new[]{new Vector2(0f,.001f),new Vector2(0f,.001f),new Vector2(0f,.001f),new Vector2(0f,.001f)});
                mesh.SetUVs(2,new[]{new Vector2(.22f,0f),new Vector2(.22f,0f),new Vector2(.22f,0f),new Vector2(.22f,0f)});
                mesh.SetUVs(3,new[]{Vector2.zero,Vector2.zero,Vector2.zero,Vector2.zero});
                mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                plane.layer=30;
                plane.AddComponent<MeshFilter>().sharedMesh=mesh;
                plane.AddComponent<MeshRenderer>().sharedMaterial=material;
                regional=new Texture2D(2,2,TextureFormat.RGBA32,false);
                var regionalColor=new Color(.48f,.45f,.39f,.35f);
                regional.SetPixels(new[]{regionalColor,regionalColor,regionalColor,regionalColor});
                regional.Apply();
                material.SetTexture("_MainTex",regional);
                material.SetTexture("_DetailTex",Resources.Load<Texture2D>("GroundDetail"));
                Texture2D secondary=Resources.Load<Texture2D>("GroundSecondary");
                if(secondary)material.SetTexture("_SecondaryTex",secondary);
                material.SetFloat("_HasSecondary",secondary?1f:0f);
                material.SetFloat("_HasRoadForest",0f);
                foreach(string name in new[]{"soil","sand","grass","forest","mud","gravel","rock"})
                foreach(string suffix in new[]{"albedo","maps"})
                {
                    var texture=Resources.Load<Texture2D>("GroundPBR/"+name+"_"+suffix);
                    Require(texture,"ground raster test uses actual PBR texture "+name+"_"+suffix);
                    material.SetTexture("_"+char.ToUpperInvariant(name[0])+name.Substring(1)+(suffix=="albedo"?"Albedo":"Maps"),texture);
                }
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",0f);
                camera=new GameObject("Temporary ground blend camera").AddComponent<Camera>();
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.025f,.03f,.04f);
                camera.cullingMask=1<<30;
                camera.orthographic=true;
                camera.orthographicSize=2.3f;
                camera.nearClipPlane=.1f;
                camera.farClipPlane=20f;
                camera.transform.position=new Vector3(0f,6f,0f);
                camera.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
                light=new GameObject("Temporary ground blend light").AddComponent<Light>();
                light.type=LightType.Directional;
                light.cullingMask=1<<30;
                light.intensity=1.1f;
                light.transform.rotation=Quaternion.Euler(40f,-28f,0f);
                target=new RenderTexture(160,160,24,RenderTextureFormat.ARGB32);
                pixels=new Texture2D(160,160,TextureFormat.RGBA32,false);
                camera.targetTexture=target;
                Shader.SetGlobalFloat("_AetherfallReferenceMaterialBlend",0f);
                material.SetFloat("_AetherfallReferenceMaterialBlend",0f);
                camera.Render();
                RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0f,0f,160f,160f),0,0);
                pixels.Apply();
                Color32[] legacy=pixels.GetPixels32();
                Color32 legacyCenter=legacy[80*160+80];
                float legacyMaterialValue=material.GetFloat("_AetherfallReferenceMaterialBlend");
                Shader.SetGlobalFloat("_AetherfallReferenceMaterialBlend",1f);
                material.SetFloat("_AetherfallReferenceMaterialBlend",1f);
                camera.Render();
                RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0f,0f,160f,160f),0,0);
                pixels.Apply();
                Color32[] advanced=pixels.GetPixels32();
                Color32 advancedCenter=advanced[80*160+80];
                var contrastColors=new[]{new Color(0f,0f,1f,0f),new Color(0f,0f,1f,0f),
                    new Color(0f,0f,1f,0f),new Color(0f,0f,1f,0f)};
                mesh.colors=contrastColors;
                camera.Render();
                RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0f,0f,160f,160f),0,0);
                pixels.Apply();
                Color32[] contrast=pixels.GetPixels32();
                int changed=0,controlChanged=0;
                for(int i=0;i<legacy.Length;i++)
                {
                    if(Mathf.Abs(legacy[i].r-advanced[i].r)>2||Mathf.Abs(legacy[i].g-advanced[i].g)>2||
                       Mathf.Abs(legacy[i].b-advanced[i].b)>2)changed++;
                    if(Mathf.Abs(legacy[i].r-contrast[i].r)>2||Mathf.Abs(legacy[i].g-contrast[i].g)>2||
                       Mathf.Abs(legacy[i].b-contrast[i].b)>2)controlChanged++;
                }
                Debug.Log($"Ground blend raster diagnostic: legacy property={legacyMaterialValue:F1}, advanced property={material.GetFloat("_AetherfallReferenceMaterialBlend"):F1}, " +
                    $"center RGBA={legacyCenter}/{advancedCenter}/{contrast[80*160+80]}, changed A/B/control pixels={changed}/{controlChanged}.");
                Require(controlChanged>32,"production ground shader raster output responds to vertex-color changes");
                Require(changed>32,$"the production ground shader material approval gate changes the render ({changed} pixels; center {legacyCenter}/{advancedCenter}).");
            }
            finally
            {
                Shader.SetGlobalFloat("_AetherfallReferenceMaterialBlend",previousBlend);
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",previousWetness);
                RenderTexture.active=previousTarget;
                if(camera)camera.targetTexture=null;
                if(pixels)UnityEngine.Object.DestroyImmediate(pixels);
                if(regional)UnityEngine.Object.DestroyImmediate(regional);
                if(target){target.Release();UnityEngine.Object.DestroyImmediate(target);}
                if(plane)
                {
                    MeshFilter filter=plane.GetComponent<MeshFilter>();
                    if(filter&&filter.sharedMesh)UnityEngine.Object.DestroyImmediate(filter.sharedMesh);
                    UnityEngine.Object.DestroyImmediate(plane);
                }
                if(camera)UnityEngine.Object.DestroyImmediate(camera.gameObject);
                if(light)UnityEngine.Object.DestroyImmediate(light.gameObject);
                if(material)UnityEngine.Object.DestroyImmediate(material);
            }
        }

        private static void Require(bool condition,string name)
        {
            if(!condition)throw new InvalidOperationException("World-surface regression failed: "+name);
        }
    }
}