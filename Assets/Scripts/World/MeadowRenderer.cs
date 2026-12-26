using System.Collections.Generic;
using Aetherfall.Campaign;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.World
{
    public sealed class MeadowRenderer : MonoBehaviour
    {
        private const int PatchSize = 12;
        private static readonly Color[] GrassBase =
        {
            new Color(.25f,.37f,.16f),new Color(.22f,.33f,.27f),new Color(.36f,.31f,.18f),
            new Color(.29f,.35f,.31f),new Color(.18f,.34f,.13f)
        };
        private static readonly Color[] GrassSunlit =
        {
            new Color(.57f,.62f,.29f),new Color(.48f,.57f,.45f),new Color(.64f,.52f,.29f),
            new Color(.58f,.64f,.58f),new Color(.42f,.60f,.20f)
        };
        private static readonly float[] GrassHeight = {1.08f,.96f,.76f,.88f,1.18f};
        private readonly Dictionary<Vector2Int, GameObject> patches = new Dictionary<Vector2Int, GameObject>();
        private readonly Dictionary<Vector2Int, int> patchDetails = new Dictionary<Vector2Int, int>();
        private readonly List<Vector2Int> retired = new List<Vector2Int>();
        private Vector2Int previous;
        private bool filled;
        private int previousRadius=-1;
        private static Vector3? inspectionFocus;

        private void LateUpdate()
        {
            var player = PlayerController.Instance;
            if (!player) return;
            Vector3 p = player.transform.position;
            var center = new Vector2Int(Mathf.FloorToInt(p.x/PatchSize), Mathf.FloorToInt(p.z/PatchSize));
            int radius = WorldRenderRange.LegacyMode ? MeadowStreamingRules.LegacyRadius : MeadowStreamingRules.QualityRadius;
            if (filled && center == previous && radius==previousRadius) return;
            if(previousRadius!=radius)
            {
                foreach(var patch in patches.Values) Release(patch);
                patches.Clear();
                patchDetails.Clear();
                previousRadius=radius;
            }
            retired.Clear();
            foreach (var pair in patches)
            {
                int ring=Mathf.Max(Mathf.Abs(pair.Key.x-center.x),Mathf.Abs(pair.Key.y-center.y));
                // Retain already-built outer patches for one extra ring. Never generate new meshes there.
                if(!MeadowStreamingRules.KeepLoaded(ring,radius))
                    retired.Add(pair.Key);
            }
            foreach (var key in retired)
            {
                Release(patches[key]);
                patches.Remove(key);
                patchDetails.Remove(key);
            }
            previous = center;
            filled = false;
            int budget = WorldRenderRange.LegacyMode ? 1 : 2;
            var stopwatch=System.Diagnostics.Stopwatch.StartNew();
            double budgetMilliseconds=WorldRenderRange.LegacyMode?2.0:4.0;
            for (int ring=0;ring<=radius;ring++)
            for (int z=-ring;z<=ring;z++)
            for (int x=-ring;x<=ring;x++)
            {
                if (Mathf.Max(Mathf.Abs(x),Mathf.Abs(z)) != ring) continue;
                var key = center + new Vector2Int(x,z);
                bool exists=patchDetails.TryGetValue(key,out int previousTier);
                int detailTier=MeadowStreamingRules.Tier(ring,exists?previousTier:-1,WorldRenderRange.LegacyMode);
                if(exists&&previousTier==detailTier)continue;
                // Keep the previous mesh visible until replacement generation succeeds.
                GameObject replacement=BuildTiered(key,detailTier);
                if(patches.TryGetValue(key,out GameObject before))Release(before);
                patches[key]=replacement;
                patchDetails[key]=detailTier;
                if(--budget==0||stopwatch.Elapsed.TotalMilliseconds>=budgetMilliseconds)return;
            }
            filled = true;
        }

        private GameObject Build(Vector2Int key) => BuildTiered(key,0);

        private GameObject BuildTiered(Vector2Int key,int detailTier)
        {
            if(!WorldRenderRange.LegacyMode)return BuildQualityTiered(key,detailTier);

            uint stream=1u;
            float Next() => MeadowStreamingRules.Next01(ref stream);
            var geometry = new VegetationGeometry(0f,detailTier);
            bool populated = false;
            int cells = WorldRenderRange.LegacyMode ? MeadowStreamingRules.LegacyCells : MeadowStreamingRules.QualityCells;
            Vector3 origin = new Vector3(key.x*PatchSize,0,key.y*PatchSize);
            int region=Mathf.Clamp(DynamicWeatherAndZones.GetZone(origin+new Vector3(PatchSize*.5f,0,PatchSize*.5f)),0,GrassBase.Length-1);
            float regionalCoverage=region==2?.72f:region==4?1.12f:1f;
            for (int z=0;z<cells;z++)
            for (int x=0;x<cells;x++)
            {
                stream=MeadowStreamingRules.CellSeed(key.x,key.y,x,z);
                if(!MeadowStreamingRules.KeepCandidate(stream,detailTier))continue;
                float dx = (x+Next())*PatchSize/cells, dz = (z+Next())*PatchSize/cells;
                float wx = origin.x+dx, wz = origin.z+dz;
                if (!WorldAtlas.MeadowVisualSample(wx,wz,out float y,out float density)) continue;
                float habitat = Mathf.PerlinNoise(wx*.045f+23f,wz*.045f+79f);
                float patchNoise = Mathf.PerlinNoise(wx*.11f+7f,wz*.11f+53f);
                float coverage = Mathf.Clamp01(density*(.72f+.55f*habitat+.35f*patchNoise)*regionalCoverage);
                if (Next()>coverage) continue;
                populated = true;
                var basePoint = new Vector3(dx,y-.025f,dz);
                Color dry = Color.Lerp(GrassBase[region]*.92f,new Color(.42f,.38f,.18f),.35f*(1f-habitat));
                Color lush = Color.Lerp(GrassBase[region],GrassSunlit[region],Mathf.Clamp01(habitat*.75f+patchNoise*.25f));
                Color green = Color.Lerp(dry,lush,Mathf.Clamp01(habitat*.8f+Next()*.2f));
                float angle = Next()*6.2831853f;
                int blades = WorldRenderRange.LegacyMode ? 4 : density>.65f ? (detailTier==0?8:detailTier==1?5:3) : (detailTier==2?3:4);
                if(region==2)blades=Mathf.Max(3,blades-1);
                else if((region==0||region==4)&&density>.45f)blades=Mathf.Min(detailTier==0?9:detailTier==1?6:4,blades+1);
                for (int blade=0;blade<blades;blade++)
                {
                    angle += 1.9f + Next()*1.2f;
                    Vector3 direction = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    float regionalHeight=GrassHeight[region];
                    float height=(.12f+Next()*.24f+habitat*.10f)*regionalHeight;
                    float lean=(.06f+Next()*.12f)*regionalHeight;
                    Vector3 axis=Vector3.up*height + direction*lean;
                    float bladeWidth=.012f+Next()*.010f+height*.02f;
                    Vector3 rootOffset=direction*(.02f+Next()*.05f);
                    Color bladeColor=Color.Lerp(green*.86f,green*1.12f,Next());
                    geometry.GrassBlade(basePoint+rootOffset,axis,
                        Vector3.Cross(Vector3.up,direction)*bladeWidth,bladeColor);
                }
            }
            populated |= AddPlants(key,detailTier,geometry,origin,region);
            if (!populated) return null;
            var patch = new GameObject("Wiesenabschnitt");
            patch.transform.SetParent(transform,false);
            patch.transform.position = origin;
            patch.AddComponent<MeshFilter>().sharedMesh = geometry.Finish(patch.name);
            var renderer = patch.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = VegetationGeometry.MaterialForTier(detailTier);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return patch;
        }

        private static bool AddPlants(Vector2Int key,int detailTier,VegetationGeometry geometry,Vector3 origin,int region)
        {
            bool populated=false;
            // Sample plants independently of blade density and visual quality.
            var plants = new System.Random(unchecked(key.x*83492791 ^ key.y*26544357 ^ 719));
            int plantAttempts=WorldRenderRange.LegacyMode?4:detailTier==0?10:detailTier==1?7:4;
            var plantFootprints = new List<Vector3>(plantAttempts);
            for (int i=0;i<plantAttempts;i++)
            {
                float dx = (float)plants.NextDouble()*PatchSize, dz = (float)plants.NextDouble()*PatchSize;
                float wx = origin.x+dx, wz = origin.z+dz;
                if (!WorldAtlas.MeadowVisualSample(wx,wz,out float y,out float density)) continue;
                float habitat = Mathf.PerlinNoise(wx*.033f+57f,wz*.033f+81f);
                float edge = Mathf.PerlinNoise(wx*.018f+13f,wz*.018f+91f);
                float plantDensity=region==2?.58f:region==4?1.15f:.95f;
                if((float)plants.NextDouble()>Mathf.Clamp01(density*plantDensity*Mathf.Lerp(.7f,1.2f,edge)))continue;
                float choice = (float)plants.NextDouble();
                float scale = .65f+(float)plants.NextDouble()*.70f;
                float angle = (float)plants.NextDouble()*2f*Mathf.PI;
                bool bank = WorldAtlas.SampleSurface(wx,wz,out var sample) && sample.ShoreDistance < 18f;
                bool shrub=choice<(region==0?.18f:region==3?.12f:.10f) && habitat>.45f;
                bool fern=!shrub&&((region==0||region==3||region==4)&&choice<.34f && habitat>.35f);
                bool bankPlant=!shrub&&!fern&&bank&&choice>.60f;
                bool moss=!shrub&&!fern&&!bankPlant&&bank&&choice>.48f;
                bool ivy=!shrub&&!fern&&!bankPlant&&!moss&&(region==0||region==3)&&choice>.42f&&choice<.56f;
                bool herb=!shrub&&!fern&&!bankPlant&&!moss&&!ivy&&choice>.30f&&choice<.50f;
                float radius=(shrub?.55f:fern?.50f:bank?.30f:.22f)*scale;
                bool crowded=false;
                for(int existing=0;existing<plantFootprints.Count;existing++)
                {
                    Vector3 previousPlant=plantFootprints[existing];
                    float separation=radius+previousPlant.y;
                    float offsetX=dx-previousPlant.x,offsetZ=dz-previousPlant.z;
                    if(offsetX*offsetX+offsetZ*offsetZ<separation*separation){crowded=true;break;}
                }
                if(crowded)continue;
                Vector3 plant = new Vector3(dx,y-.025f,dz);
                if (shrub) geometry.ShrubVariant(plant,scale,angle,((key.x+i)%3+3)%3);
                else if (fern) geometry.Fern(plant,scale,angle);
                else if (bankPlant) geometry.BankPlant(plant,scale*.95f,angle,((key.x+i)%2+2)%2);
                else if (moss) geometry.MossPatch(plant,scale*.9f,angle);
                else if (ivy) geometry.IvyGround(plant,scale*.85f,angle);
                else if (herb) geometry.Herb(plant,scale*.85f,angle,((key.y+i)%2+2)%2);
                else geometry.Wildflower(plant,scale*.88f,angle,((key.x*3+key.y*5+i)%5+5)%5);
                plantFootprints.Add(new Vector3(dx,radius,dz));
                populated = true;
            }
            return populated;
        }

        private static float TargetDensity(float distance)
        {
            if(distance<2.5f)return 46f;
            if(distance<6f)return Mathf.Lerp(46f,34f,(distance-2.5f)/3.5f);
            if(distance<12f)return Mathf.Lerp(34f,18f,(distance-6f)/6f);
            if(distance<24f)return Mathf.Lerp(18f,7f,(distance-12f)/12f);
            if(distance<48f)return Mathf.Lerp(7f,2.2f,(distance-24f)/24f);
            return 1.1f;
        }

        private static Vector3 FocusPosition()
        {
            if(inspectionFocus.HasValue)return inspectionFocus.Value;
            var player=PlayerController.Instance;
            if(player)return player.transform.position;
            var camera=Camera.main;
            return camera?camera.transform.position:Vector3.zero;
        }

        private static int ChooseSpecies(int region,float moisture,bool dry,bool mown,float group,ref uint stream)
        {
            float pick=MeadowStreamingRules.Next01(ref stream);
            float w0=dry?.24f:.22f;
            float w1=dry?.04f:(mown?.30f:.18f);
            float w2=dry?.14f:(mown?.26f:.22f);
            float w3=dry?.05f:(mown?.12f:.15f);
            float w4=dry?.17f:(region==4?.16f:.11f);
            float w5=dry?.36f:(mown?.02f:.12f);
            if(group<.36f){w5*=1.6f;w3*=.72f;}
            else if(group>.68f){w1*=1.35f;w2*=1.18f;}
            float total=w0+w1+w2+w3+w4+w5;
            float p=pick*total;
            if((p-=w0)<0f)return 0;
            if((p-=w1)<0f)return 1;
            if((p-=w2)<0f)return 2;
            if((p-=w3)<0f)return 3;
            if((p-=w4)<0f)return 4;
            return 5;
        }

        private GameObject BuildQualityTiered(Vector2Int key,int detailTier)
        {
            var geometry=new VegetationGeometry(0f,detailTier);
            Vector3 origin=new Vector3(key.x*PatchSize,0,key.y*PatchSize);
            Vector3 focus=FocusPosition();
            const int grid=82;
            float sampleFraction=detailTier==0?1f:detailTier==1?.5f:.25f;
            float maxDensity=(grid*grid)/(float)(PatchSize*PatchSize)*sampleFraction;
            bool populated=false;
            for(int z=0;z<grid;z++)
            for(int x=0;x<grid;x++)
            {
                uint stream=MeadowStreamingRules.CellSeed(key.x,key.y,x*7,z*11);
                if((stream&0x00FFFFFFu)/16777216f>=sampleFraction)continue;
                float dx=(x+MeadowStreamingRules.Next01(ref stream))*PatchSize/grid;
                float dz=(z+MeadowStreamingRules.Next01(ref stream))*PatchSize/grid;
                float wx=origin.x+dx,wz=origin.z+dz;
                if(!WorldAtlas.SampleSurface(wx,wz,out var sample))continue;
                if(sample.VegetationDensity<.08f||sample.RoadMask>.15f||sample.ShoreDistance<3f||
                   sample.Normal.y<.76f)continue;
                float edge=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(3f,5f,sample.ShoreDistance))*
                    (1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.05f,.15f,sample.RoadMask)))*
                    Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.76f,.84f,sample.Normal.y));
                if(edge<.01f)continue;
                float group=Mathf.PerlinNoise(wx*.55f+31.7f,wz*.55f+13.3f);
                float patch=Mathf.PerlinNoise(wx*.075f+71.1f,wz*.075f+43.2f);
                float coverage=Mathf.Clamp01(sample.VegetationDensity*(.52f+.56f*group)*(.58f+.68f*patch));
                float distance=Mathf.Sqrt((wx-focus.x)*(wx-focus.x)+(wz-focus.z)*(wz-focus.z));
                float target=TargetDensity(distance)*coverage*edge*(WorldRenderRange.LegacyMode?.85f:1f);
                float accept=Mathf.Clamp01(target/maxDensity);
                if(MeadowStreamingRules.Next01(ref stream)>accept||!WorldAtlas.MeadowVisualSample(wx,wz,sample))continue;
                int region=Mathf.Clamp(DynamicWeatherAndZones.GetZone(new Vector3(wx,sample.Height,wz)),0,4);
                bool dry=region==2||sample.Moisture<.30f;
                bool mown=!dry&&sample.Normal.y>.86f&&
                    Mathf.PerlinNoise(wx*.008f+17f,wz*.008f+59f)>.52f;
                float dryAmount=dry?Mathf.Clamp01(.55f+coverage*.45f):
                    Mathf.Clamp01((1f-sample.Moisture)*.72f+(group-.5f)*.28f);
                float mowScale=mown?.46f:1f;
                if(dry)mowScale=Mathf.Min(mowScale,.82f);
                float health=Mathf.Clamp01(.52f+group*.32f+sample.VegetationDensity*.22f);
                float scale=(.76f+MeadowStreamingRules.Next01(ref stream)*.52f)*
                    (region==2?.88f:1f)*Mathf.Lerp(.92f,1.08f,Mathf.Clamp01(GrassHeight[region]-.76f));
                float angle=MeadowStreamingRules.Next01(ref stream)*6.2831853f;
                int species=ChooseSpecies(region,sample.Moisture,dry,mown,group,ref stream);
                geometry.MeadowTuft(new Vector3(dx,sample.Height,dz),sample.Normal,species,
                    stream^0x9E3779B9u,scale,angle,health,dryAmount,mowScale,detailTier,out _);
                populated=true;
            }
            // Sparse meadow herbs share the same ground masks but stay off paths, water and steep banks.
            int herbGrid=detailTier==0?20:detailTier==1?14:8;
            float herbMax=(herbGrid*herbGrid)/(float)(PatchSize*PatchSize);
            for(int z=0;z<herbGrid;z++)
            for(int x=0;x<herbGrid;x++)
            {
                uint stream=MeadowStreamingRules.CellSeed(key.x*3+17,key.y*5+29,x,z);
                float dx=(x+MeadowStreamingRules.Next01(ref stream))*PatchSize/herbGrid;
                float dz=(z+MeadowStreamingRules.Next01(ref stream))*PatchSize/herbGrid;
                float wx=origin.x+dx,wz=origin.z+dz;
                if(!WorldAtlas.SampleSurface(wx,wz,out var sample))continue;
                if(sample.VegetationDensity<.12f||sample.RoadMask>.10f||sample.ShoreDistance<3.5f||
                   sample.Normal.y<.80f)continue;
                float group=Mathf.PerlinNoise(wx*.31f+11f,wz*.31f+53f);
                bool dry=Mathf.Clamp(DynamicWeatherAndZones.GetZone(new Vector3(wx,sample.Height,wz)),0,4)==2||sample.Moisture<.30f;
                bool mown=sample.Normal.y>.86f&&Mathf.PerlinNoise(wx*.008f+17f,wz*.008f+59f)>.52f;
                float target=(mown?.022f:dry?.075f:.09f)*(.35f+1.15f*group)*sample.VegetationDensity;
                if(MeadowStreamingRules.Next01(ref stream)>Mathf.Clamp01(target/herbMax)||!WorldAtlas.MeadowVisualSample(wx,wz,sample))continue;
                float distance=Mathf.Sqrt((wx-focus.x)*(wx-focus.x)+(wz-focus.z)*(wz-focus.z));
                if(distance>26f&&detailTier>=2)continue;
                float choice=MeadowStreamingRules.Next01(ref stream);
                int kind=choice<.36f?0:choice<.62f?1:choice<.82f?2:3;
                float scale=.72f+MeadowStreamingRules.Next01(ref stream)*.50f;
                float dryAmount=dry?1f:Mathf.Clamp01((1f-sample.Moisture)*.7f);
                geometry.MeadowHerb(new Vector3(dx,sample.Height,dz),sample.Normal,kind,stream^0x51ED270Bu,scale,dryAmount);
                populated=true;
            }
            int plantRegion=Mathf.Clamp(DynamicWeatherAndZones.GetZone(origin+new Vector3(PatchSize*.5f,0,PatchSize*.5f)),0,GrassBase.Length-1);
            populated |= AddPlants(key,detailTier,geometry,origin,plantRegion);
            if(!populated)return null;
            return FinishPatch(key,origin,geometry,"Wiesenabschnitt",VegetationGeometry.MeadowMaterial);
        }

        private GameObject FinishPatch(Vector2Int key,Vector3 origin,VegetationGeometry geometry,string name,Material material)
        {
            var patch = new GameObject(name);
            patch.transform.SetParent(transform,false);
            patch.transform.position = origin;
            patch.AddComponent<MeshFilter>().sharedMesh = geometry.Finish(name);
            var renderer = patch.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return patch;
        }

#if UNITY_EDITOR
        private sealed class InspectionFocusScope : System.IDisposable
        {
            private readonly Vector3? previousFocus=inspectionFocus;
            private bool disposed;
            internal InspectionFocusScope(Vector3 position){inspectionFocus=position;}
            public void Dispose(){if(!disposed){disposed=true;inspectionFocus=previousFocus;}}
        }
        public static System.IDisposable OverrideInspectionFocus(Vector3 position)=>new InspectionFocusScope(position);

        private sealed class CameraScope : System.IDisposable
        {
            internal System.IDisposable Focus;
            internal readonly List<GameObject> Created=new List<GameObject>();
            internal readonly List<GameObject> Hidden=new List<GameObject>();
            public void Dispose()
            {
                Focus?.Dispose();
                foreach(var patch in Created)
                {
                    if(!patch)continue;
                    patch.SetActive(false);
                    var mesh=patch.GetComponent<MeshFilter>().sharedMesh;
                    UnityEngine.Object.DestroyImmediate(patch);
                    if(mesh)UnityEngine.Object.DestroyImmediate(mesh);
                }
                foreach(var patch in Hidden)if(patch)patch.SetActive(true);
                Created.Clear();Hidden.Clear();
            }
        }

        // Use the same runtime patch generator for a moved inspection camera.
        public static System.IDisposable PrepareWorldCamera(Vector3 position)
        {
            var meadow=FindFirstObjectByType<MeadowRenderer>();
            if(!meadow)throw new System.InvalidOperationException("MainWorld meadow renderer absent.");
            var scope=new CameraScope();
            scope.Focus=OverrideInspectionFocus(position);
            try
            {
                foreach(var patch in meadow.patches.Values)
                    if(patch&&patch.activeSelf){scope.Hidden.Add(patch);patch.SetActive(false);}
                var center=new Vector2Int(Mathf.FloorToInt(position.x/PatchSize),Mathf.FloorToInt(position.z/PatchSize));
                bool legacy=WorldRenderRange.LegacyMode;
                int radius=legacy?MeadowStreamingRules.LegacyRadius:MeadowStreamingRules.QualityRadius;
                for(int z=-radius;z<=radius;z++)
                for(int x=-radius;x<=radius;x++)
                {
                    int ring=Mathf.Max(Mathf.Abs(x),Mathf.Abs(z));
                    int tier=MeadowStreamingRules.Tier(ring,-1,legacy);
                    var patch=meadow.BuildTiered(center+new Vector2Int(x,z),tier);
                    if(patch)scope.Created.Add(patch);
                }
                return scope;
            }
            catch{scope.Dispose();throw;}
        }
#endif

        private static void Release(GameObject patch)
        {
            if (!patch) return;
            patch.SetActive(false);
            Destroy(patch.GetComponent<MeshFilter>().sharedMesh);
            Destroy(patch);
        }

        private void OnDestroy()
        {
            foreach (var patch in patches.Values) Release(patch);
        }
    }
}
