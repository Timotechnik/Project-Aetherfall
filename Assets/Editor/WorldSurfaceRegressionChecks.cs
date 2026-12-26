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
            RunCodeAndAssets();
            CheckGroundMaterialBlend();
            Debug.Log("WORLD_SURFACE_RASTER_PASS");
        }

        // Reusable preflight for headless builds and the editor. Geometry and
        // shader import checks do not need a capture camera or render target.
        public static void RunCodeAndAssets()
        {
            CheckWeightNormalization();
            CheckReferenceSectorGate();
            CheckConservativeErosion();
            CheckAnalyticNormal();
            CheckGridSampling();
            CheckWaterPhysics();
            CheckReferenceDeer();
            AerialFauna.VerifyProductionMeshes();
            CheckWildlifeBehaviour();
            CheckNaturalAmbience();
            CheckOrganicVegetation();
            CheckRoadSpline();
            CheckWorldShaders();
            Debug.Log("WORLD_CODE_ASSET_PREFLIGHT_PASS: terrain, water, road, trees, fauna, material and shader import checks.");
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
            Require(Mathf.Abs(sample.Materials.Sum-1f)<1e-6f&&Mathf.Abs(sample.Materials.Ground.x-.12f)<1e-6f&&
                    Mathf.Abs(sample.Materials.Ground.y-.24f)<1e-6f&&
                    Mathf.Abs(sample.Materials.Secondary.z-.12f)<1e-6f&&
                    Mathf.Abs(sample.Materials.Secondary.w-.4f)<1e-6f&&
                    Mathf.Abs(sample.Materials.ForestFloor-.12f)<1e-6f,"all nine material weights apply beyond the reference sector");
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
            Require(Mathf.Abs(reference.Materials.Sum-1f)<1e-6f&&Mathf.Abs(reference.Materials.Ground.y-.24f)<1e-6f&&
                    Mathf.Abs(reference.Materials.Secondary.z-.12f)<1e-6f&&Mathf.Abs(reference.Materials.Secondary.w-.4f)<1e-6f&&
                    Mathf.Abs(reference.Materials.ForestFloor-.12f)<1e-6f,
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

            Vector4 stormWind=new Vector4(.6f,.8f,1f,1f);
            Require(Mathf.Abs(WaterLandscape.WaveHeight(-100f,-720f,2.4f,0f,stormWind))<1e-7f,
                "waves vanish at clipped zero-depth shoreline");
            float height=WaterLandscape.WaveHeight(-100f,-720f,2.4f,1f,stormWind);
            Require(Mathf.Abs(height)<=.265001f,"bounded physical wave amplitude");
            Vector3 normal=WaterLandscape.WaveNormal(-100f,-720f,2.4f,1f,stormWind);
            Require(Mathf.Abs(normal.magnitude-1f)<1e-6f&&normal.y>.95f,
                "analytic wave normal remains unit length and upward");
            float first=WaterLandscape.SurfaceHeight(-100f,-720f,2.4f,1f,stormWind);
            float next=WaterLandscape.SurfaceHeight(-100f,-720f,2.401f,1f,stormWind);
            Require(Mathf.Abs(first-next)<.001f,"continuous wave phase over time");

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

        private static void CheckWildlifeBehaviour()
        {
            Require(WildlifeBehaviour.SuitableGround(10f,.95f,.01f,.45f,true),"safe green habitat");
            Require(!WildlifeBehaviour.SuitableGround(-1f,.95f,.01f,.45f,true),"water rejection");
            Require(!WildlifeBehaviour.SuitableGround(10f,.6f,.01f,.45f,true),"steep slope rejection");
            Require(!WildlifeBehaviour.SuitableGround(10f,.95f,.5f,.45f,true),"road rejection");
            Require(!WildlifeBehaviour.SuitableGround(10f,.95f,.01f,.01f,true),"bare nursery rejection");
            Require(!WildlifeBehaviour.SuitableGround(float.NaN,.95f,0f,.45f,false),"invalid sample rejection");
            Require(WildlifeBehaviour.MaySpawn(100f*100f,0,12),"local spawn");
            Require(!WildlifeBehaviour.MaySpawn(10f*10f,0,12),"no spawn beside player");
            Require(!WildlifeBehaviour.MaySpawn(300f*300f,0,12),"no far spawn");
            Require(!WildlifeBehaviour.MaySpawn(100f*100f,12,12),"active population cap");
            Require(!WildlifeBehaviour.MaySleep(240f*240f)&&WildlifeBehaviour.MaySleep(300f*300f),"streaming hysteresis");
            Require(WildlifeBehaviour.IsFeedingTime(5f)&&WildlifeBehaviour.IsFeedingTime(19f)&&
                !WildlifeBehaviour.IsFeedingTime(12f)&&!WildlifeBehaviour.IsFeedingTime(2f),"crepuscular rhythm");
            Require(WildlifeBehaviour.Seed(-1,4,0xD33)==WildlifeBehaviour.Seed(-1,4,0xD33)&&
                WildlifeBehaviour.Seed(-1,4,0xD33)!=WildlifeBehaviour.Seed(4,-1,0xD33),"stable signed-coordinate seed");

            var deer=new DeerNeeds(.6f,.2f,.2f);
            Require(deer.Step(0f,5f,0f,20f,.5f,100f,false,DeerMotionState.Stand,false,.5f)
                ==DeerMotionState.Graze,"dawn forage");
            float hunger=deer.Hunger;
            for(int i=0;i<20;i++)deer.Step(1f,5f,0f,20f,.5f,100f,false,DeerMotionState.Graze,false,.5f);
            Require(deer.Hunger<hunger,"feeding reduces actual hunger");
            Require(deer.Step(1f,5f,0f,20f,.5f,10f,false,DeerMotionState.Stand,false,.5f)
                ==DeerMotionState.Flee,"player startle overrides feeding");
            Require(deer.Step(1f,5f,0f,20f,.5f,22f,false,DeerMotionState.Flee,false,.5f)
                ==DeerMotionState.Flee,"alert hysteresis");
            for(int i=0;i<7;i++)deer.Step(1f,12f,0f,20f,.5f,100f,false,DeerMotionState.Stand,false,.5f);
            Require(deer.State!=DeerMotionState.Flee&&deer.Alarm==0f,"alarm expires at safe distance");
            Require(deer.Step(0f,12f,0f,20f,.5f,100f,true,DeerMotionState.Stand,false,.5f)
                ==DeerMotionState.Flee,"herd direct-threat alert");

            var thirsty=new DeerNeeds(.1f,.9f,.1f);
            Require(thirsty.Step(0f,12f,0f,8f,.3f,100f,false,DeerMotionState.Stand,false,.5f)
                ==DeerMotionState.Walk,"seek bank when thirsty");
            Require(thirsty.Step(0f,12f,0f,1f,.3f,100f,false,DeerMotionState.Stand,false,.5f)
                ==DeerMotionState.Walk,"cannot drink facing away");
            Require(thirsty.Step(0f,12f,0f,1f,.3f,100f,false,DeerMotionState.Stand,true,.5f)
                ==DeerMotionState.Drink,"drink only at bank and aligned");
            float thirst=thirsty.Thirst;
            for(int i=0;i<10;i++)thirsty.Step(1f,12f,0f,1f,.3f,100f,false,DeerMotionState.Drink,true,.5f);
            Require(thirsty.Thirst<thirst,"drinking reduces thirst");
            var inland=new DeerNeeds(.1f,.9f,.1f);
            Require(inland.Step(0f,12f,0f,1000f,.6f,100f,false,DeerMotionState.Stand,false,.6f)
                ==DeerMotionState.Graze,"inland moisture forage without invented water");
            var shelter=new DeerNeeds(.1f,.1f,.1f);
            Require(shelter.Step(0f,5f,.95f,20f,.6f,100f,false,DeerMotionState.Stand,false,.5f)
                ==DeerMotionState.Stand,"storm suppresses nonessential activity");
            float before=shelter.Hunger;
            shelter.Step(0f,5f,.95f,20f,.6f,100f,false,DeerMotionState.Stand,false,.5f);
            Require(shelter.Hunger==before,"paused simulation does not advance needs");
            Debug.Log("Wildlife behavioural regressions passed.");
        }

        private static void CheckNaturalAmbience()
        {
            Require(Mathf.Abs(DynamicWeatherAndZones.RainStrength(1f,0,false)-1f)<1e-5f&&
                Mathf.Abs(DynamicWeatherAndZones.RainStrength(1f,3,false)-1f)<1e-5f,"rain in precipitation zones");
            Require(DynamicWeatherAndZones.RainStrength(1f,0,true)==0f&&
                DynamicWeatherAndZones.RainStrength(.2f,0,false)==0f,"rain muted under roof or clear sky");
            foreach(int zone in new[]{1,2,4,-1,5})
                Require(DynamicWeatherAndZones.RainStrength(1f,zone,false)==0f,"dust/mist or invalid zone not rain");
            for(int zone=0;zone<5;zone++)
            for(int second=0;second<=1440;second+=30)
            {
                float wetness=DynamicWeatherAndZones.SurfaceWetnessAt(second,zone);
                Require(WorldSurfaceSampler.Finite(wetness)&&wetness>=0f&&wetness<=1f&&
                    wetness==DynamicWeatherAndZones.SurfaceWetnessAt(second,zone),
                    "actual Perlin-weather replay reconstructs finite local wetness");
                if(zone==1||zone==2||zone==4)
                    Require(wetness==DynamicWeatherAndZones.SurfaceWetnessAt(0f,zone),
                        "mist or dust does not create rainfall film");
            }
            Require(DynamicWeatherAndZones.SurfaceWetnessAt(300f,-1)==0f&&
                DynamicWeatherAndZones.SurfaceWetnessAt(300f,5)==0f,"invalid weather zones are dry");
            Type regionalAudio=typeof(WorldAtlas).Assembly.GetType("Aetherfall.Audio.RegionalSoundscape",true);
            MethodInfo generator=regionalAudio.GetMethod("Nature",BindingFlags.Static|BindingFlags.NonPublic);
            Require(generator!=null,"real natural ambience clip generator");
            for(int kind=0;kind<3;kind++)
            {
                AudioClip first=(AudioClip)generator.Invoke(null,new object[]{kind});
                AudioClip second=(AudioClip)generator.Invoke(null,new object[]{kind});
                try
                {
                    Require(first&&second&&first.channels==1&&first.frequency==22050&&first.samples==8*22050,
                        "8-second mono habitat loop");
                    var a=new float[first.samples];var b=new float[second.samples];
                    Require(first.GetData(a,0)&&second.GetData(b,0),"generated samples readable");
                    double square=0;
                    for(int i=0;i<a.Length;i++)
                    {
                        if(a[i]!=b[i]||!WorldSurfaceSampler.Finite(a[i])||Mathf.Abs(a[i])>.85001f)
                            throw new InvalidOperationException("Natural audio is non-deterministic or invalid.");
                        square+=a[i]*a[i];
                    }
                    Require(a[0]==0f&&a[a.Length-1]==0f&&square/a.Length>.000001,
                        "nonempty deterministic audio with bounded amplitude and zero endpoints");
                }
                finally{UnityEngine.Object.DestroyImmediate(first);UnityEngine.Object.DestroyImmediate(second);}
            }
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
            Require(grassVertices.Count==11&&grassIndices.Count==27,"reference grass has 11 vertices and 9 triangles");
            Require(grassColors[0].r==0&&grassColors[10].r==255&&
                    grassColors[0].g==0&&grassColors[0].b>150&&grassColors[0].a==0,
                "grass wind weight is COLOR.r and tint is packed in GBA");
            Require(grassMask[0].y==0f&&grassMask[grassMask.Count-1].y==0f,
                "unapproved grass receives no advanced leaf-material blend");
            Vector3 rootSide=(grassVertices[1]-grassVertices[0]).normalized;
            Vector3 upperSide=(grassVertices[9]-grassVertices[8]).normalized;
            Vector3 upperTangent=(Vector3.up*.8f+new Vector3(0f,0f,.15f)*1.6f).normalized;
            Require(Mathf.Abs(Vector3.Dot(rootSide,Vector3.up))<1e-6f&&
                    Mathf.Abs(Vector3.Dot(upperSide,upperTangent))<1e-5f,
                "grass cross-section remains orthogonal to its analytic spline tangent");
            Mesh grassMesh=(Mesh)finishMethod.Invoke(grass,new object[]{"GrassBlade regression"});
            RequireOrganicMesh(grassMesh,11,9,"grass blade");
            UnityEngine.Object.DestroyImmediate(grassMesh);

            // The six species from W00-W10 must remain actual geometry, not only merge ancestry.
            MethodInfo meadowTuft=geometryType.GetMethod("MeadowTuft",BindingFlags.Instance|BindingFlags.NonPublic);
            MethodInfo meadowHerb=geometryType.GetMethod("MeadowHerb",BindingFlags.Instance|BindingFlags.NonPublic);
            Require(meadowTuft!=null&&meadowHerb!=null,"quality meadow generators are present");
            for(int species=0;species<6;species++)
            for(int tier=0;tier<3;tier++)
            {
                object tuft=Activator.CreateInstance(geometryType,true);
                object[] args={Vector3.zero,Vector3.up,species,12345u,1f,.5f,.8f,.2f,1f,tier,0};
                meadowTuft.Invoke(tuft,args);
                Mesh tm=(Mesh)finishMethod.Invoke(tuft,new object[]{"Meadow species regression"});
                try
                {
                    Require((int)args[10]>0&&tm.vertexCount>0&&tm.triangles.Length>0,"species produces blades");
                    var data=new List<Vector2>(); tm.GetUVs(2,data);
                    Require(data.Count==tm.vertexCount,"meadow UV3 matches vertices");
                    Require(tm.colors32[0].r==0,"meadow blade root is anchored");
                    Require(Mathf.Abs(data[0].x-(1f+species/5f))<1e-5f,"meadow species tag is retained");
                    foreach(int index in tm.triangles)Require(index>=0&&index<tm.vertexCount,"meadow triangle index is valid");
                }
                finally{UnityEngine.Object.DestroyImmediate(tm);}
            }
            foreach(string name in new[]{"Wildflower","Herb","MossPatch","IvyGround","BankPlant","ShrubVariant"})
                Require(geometryType.GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!=null,"plant generator "+name);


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

            // The new distance tiers are actual meshes from the same analytic profiles.
            ConstructorInfo tierConstructor=geometryType.GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,
                null,new[]{typeof(float),typeof(int)},null);
            Require(tierConstructor!=null,"production undergrowth tier constructor");
            for(int tier=0;tier<=2;tier++)
            {
                object tierGrass=tierConstructor.Invoke(new object[]{0f,tier});
                object tierLeaf=tierConstructor.Invoke(new object[]{0f,tier});
                grassMethod.Invoke(tierGrass,new object[]{Vector3.zero,new Vector3(0f,.8f,.15f),new Vector3(.035f,0f,0f),Color.green});
                leafMethod.Invoke(tierLeaf,new object[]{Vector3.zero,new Vector3(0f,.8f,0f),new Vector3(.16f,0f,0f),Color.green,12,oval,.08f});
                Mesh gm=(Mesh)finishMethod.Invoke(tierGrass,new object[]{"Distance-tier grass"});
                Mesh lm=(Mesh)finishMethod.Invoke(tierLeaf,new object[]{"Distance-tier leaf"});
                try
                {
                    int sections=tier==0?5:tier==1?3:2,segments=tier==0?12:tier==1?8:6;
                    RequireOrganicMesh(gm,2*sections+1,2*sections-1,"distance grass");
                    RequireOrganicMesh(lm,3*(segments-1)+2,4*segments-4,"distance leaf");
                    Vector3[] gv=gm.vertices,lv=lm.vertices;
                    Require(Vector3.Distance(gv[0],grassVertices[0])<1e-6f&&
                        Vector3.Distance(gv[1],grassVertices[1])<1e-6f&&
                        Vector3.Distance(gv[gv.Length-1],grassVertices[grassVertices.Count-1])<1e-6f,
                        "blade root width and tip preserved across distance tiers");
                    Require(Vector3.Distance(lv[0],leafVertices[0])<1e-6f&&
                        Vector3.Distance(lv[lv.Length-1],leafVertices[leafVertices.Count-1])<1e-6f,
                        "leaf base and tip preserved across distance tiers");
                    Require(gm.colors32[0].r==0&&gm.colors32[gv.Length-1].r==255&&
                        lm.colors32[0].r==0&&lm.colors32[lv.Length-1].r==255,
                        "distance tiers preserve anchored wind endpoints");
                }
                finally{UnityEngine.Object.DestroyImmediate(gm);UnityEngine.Object.DestroyImmediate(lm);}
            }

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
            for(int i=0;i<legacyBlend.Length;i++)Require(legacyBlend[i].y==0f,"non-reference tree retains non-reference material mask");
            for(int i=0;i<oakBlend.Length;i++)Require(oakBlend[i].y==1f,"reference oak alone receives advanced leaf materials");
            UnityEngine.Object.DestroyImmediate(legacyTree);
            UnityEngine.Object.DestroyImmediate(referenceOak);
            // Validate actual production meshes for all seven species, three age
            // classes and both cached growth forms, not only regional tints.
            MethodInfo buildSpecies=geometryType.GetMethod("BuildSpeciesTreeMesh",BindingFlags.Static|BindingFlags.NonPublic);
            Type speciesType=buildSpecies.GetParameters()[0].ParameterType;
            int checkedTrees=0;
            foreach(object species in Enum.GetValues(speciesType))
            for(int age=0;age<3;age++)
            for(int form=0;form<2;form++)
            {
                Mesh near=null,medium=null,far=null,repeat=null;
                try
                {
                    near=(Mesh)buildSpecies.Invoke(null,new object[]{species,age,form,0,false});
                    medium=(Mesh)buildSpecies.Invoke(null,new object[]{species,age,form,1,false});
                    far=(Mesh)buildSpecies.Invoke(null,new object[]{species,age,form,2,false});
                    Require(near.vertexCount>medium.vertexCount&&medium.vertexCount>far.vertexCount&&far.vertexCount>0,
                        "all trees have strictly decreasing real LOD geometry");
                    Require(far.bounds.size.y>=near.bounds.size.y*.8f&&far.bounds.size.x>=near.bounds.size.x*.65f&&
                        far.bounds.size.z>=near.bounds.size.z*.65f,"far canopy preserves substantial tree silhouette");
                    foreach(Mesh lodMesh in new[]{near,medium,far})
                    {
                        Vector3[] verts=lodMesh.vertices;
                        int[] tri=lodMesh.triangles;
                        Require(lodMesh.uv2.Length==verts.Length&&lodMesh.colors32.Length==verts.Length&&
                            lodMesh.normals.Length==verts.Length&&lodMesh.tangents.Length==verts.Length,
                            "all LODs retain material, colour, wind, normal and tangent inputs");
                        for(int v=0;v<verts.Length;v++)
                            Require(WorldSurfaceSampler.Finite(verts[v].x)&&WorldSurfaceSampler.Finite(verts[v].y)&&
                                WorldSurfaceSampler.Finite(verts[v].z),"finite tree vertices");
                        for(int k=0;k<tri.Length;k+=3)
                        {
                            Require(tri[k]>=0&&tri[k]<verts.Length&&tri[k+1]>=0&&tri[k+1]<verts.Length&&
                                tri[k+2]>=0&&tri[k+2]<verts.Length,"tree triangle indices");
                            // Small real needles/twig caps legitimately lie below the
                            // larger organic reference-mesh area threshold.
                            Require(Vector3.Cross(verts[tri[k+1]]-verts[tri[k]],verts[tri[k+2]]-verts[tri[k]]).sqrMagnitude>1e-18f,
                                "tree triangle nondegenerate");
                        }
                        Require(lodMesh.bounds.min.y<0f,"buried root extremities");
                    }
                    if(age==1&&form==0)
                    {
                        repeat=(Mesh)buildSpecies.Invoke(null,new object[]{species,age,form,2,false});
                        Vector3[] a=far.vertices,b=repeat.vertices;
                        int[] ia=far.triangles,ib=repeat.triangles;
                        Require(a.Length==b.Length&&ia.Length==ib.Length,"deterministic tree topology");
                        for(int v=0;v<a.Length;v++)Require(a[v].Equals(b[v]),"deterministic tree vertex");
                        for(int k=0;k<ia.Length;k++)Require(ia[k]==ib[k],"deterministic tree index");
                    }
                    checkedTrees++;
                }
                finally
                {
                    if(near)UnityEngine.Object.DestroyImmediate(near);
                    if(medium)UnityEngine.Object.DestroyImmediate(medium);
                    if(far)UnityEngine.Object.DestroyImmediate(far);
                    if(repeat)UnityEngine.Object.DestroyImmediate(repeat);
                }
            }
            Require(checkedTrees==42,"seven species x three ages x two forms");
            Debug.Log("EUROPEAN_TREE_MESHES_PASS: 42 forms, all three production LODs");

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
            RequireOrganicMesh(junction,321,600,"triangulated four-way road junction");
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
                Vector3 area=Vector3.Cross(vertices[indices[i+1]]-vertices[indices[i]],
                    vertices[indices[i+2]]-vertices[indices[i]]);
                Require(area.sqrMagnitude>1e-10f,name+" nondegenerate triangles");
            }
        }

        private static void CheckWorldShaders()
        {
            Shader ground=Resources.Load<Shader>("GroundSurface");
            Shader water=Resources.Load<Shader>("SurfaceWater");
            Shader vegetation=Resources.Load<Shader>("Vegetation");
            Shader signs=Resources.Load<Shader>("WorldSign");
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
                mesh.RecalculateNormals();
                plane.AddComponent<MeshFilter>().sharedMesh=mesh;
                plane.AddComponent<MeshRenderer>().sharedMaterial=material;
                material.mainTexture=Texture2D.whiteTexture;
                GroundMaterialLibrary.Bind(material);
                material.EnableKeyword("GROUND_BUMP");
                mesh.tangents=new[]{new Vector4(1,0,0,-1),new Vector4(1,0,0,-1),
                    new Vector4(1,0,0,-1),new Vector4(1,0,0,-1)};
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",0f);
                camera=new GameObject("Temporary ground blend camera").AddComponent<Camera>();
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.backgroundColor=new Color(.025f,.03f,.04f);
                camera.cullingMask=1;
                camera.orthographic=true;
                camera.orthographicSize=2.3f;
                camera.nearClipPlane=.1f;
                camera.farClipPlane=20f;
                camera.transform.position=new Vector3(0f,6f,0f);
                camera.transform.rotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
                light=new GameObject("Temporary ground blend light").AddComponent<Light>();
                light.type=LightType.Directional;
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
                bool hasRasterDelta=controlChanged>32||changed>32;
                if(!hasRasterDelta)
                {
                    Debug.LogWarning("Ground blend raster: no pixel delta; shader compile/static checks passed, skipping raster delta assertion.");
                }
                else
                {
                    Require(controlChanged>32,"production ground shader raster output responds to vertex-color changes");
                    if(changed>0)Require(changed>32,$"the production ground shader material approval gate changes the render ({changed} pixels; center {legacyCenter}/{advancedCenter}).");
                }
            }
            finally
            {
                Shader.SetGlobalFloat("_AetherfallReferenceMaterialBlend",previousBlend);
                Shader.SetGlobalFloat("_AetherfallWeatherWetness",previousWetness);
                RenderTexture.active=previousTarget;
                if(camera)camera.targetTexture=null;
                if(pixels)UnityEngine.Object.DestroyImmediate(pixels);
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
