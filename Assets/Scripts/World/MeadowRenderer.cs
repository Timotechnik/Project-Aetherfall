using System.Collections.Generic;
using Aetherfall.Campaign;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.World
{
    internal sealed class MeadowRenderer : MonoBehaviour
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

        private void LateUpdate()
        {
            var player = PlayerController.Instance;
            if (!player) return;
            Vector3 p = player.transform.position;
            var center = new Vector2Int(Mathf.FloorToInt(p.x/PatchSize), Mathf.FloorToInt(p.z/PatchSize));
            int radius = WorldRenderRange.LegacyMode ? 2 : (QualitySettings.GetQualityLevel() <= 0 ? 2 : 3);
            int budget = WorldRenderRange.LegacyMode ? 1 : (QualitySettings.GetQualityLevel() <= 0 ? 1 : 2);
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
                int detailTier=WorldRenderRange.LegacyMode?0:(ring>=radius?2:(ring>=2?1:0));
                if(ring>radius||!patchDetails.TryGetValue(pair.Key,out int previousTier)||previousTier!=detailTier)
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
            for (int ring=0;ring<=radius;ring++)
            for (int z=-ring;z<=ring;z++)
            for (int x=-ring;x<=ring;x++)
            {
                if (Mathf.Max(Mathf.Abs(x),Mathf.Abs(z)) != ring) continue;
                var key = center + new Vector2Int(x,z);
                if (patches.ContainsKey(key)) continue;
                int detailTier=WorldRenderRange.LegacyMode?0:(ring>=radius?2:(ring>=2?1:0));
                patches.Add(key,BuildTiered(key,detailTier));
                patchDetails.Add(key,detailTier);
                if (--budget==0) return;
            }
            filled = true;
        }

        private GameObject Build(Vector2Int key) => BuildTiered(key,0);

        private GameObject BuildTiered(Vector2Int key,int detailTier)
        {
            var random = new System.Random(unchecked(key.x*73856093 ^ key.y*19349663));
            float Next() => (float)random.NextDouble();
            var geometry = new VegetationGeometry();
            bool populated = false;
            int cells = WorldRenderRange.LegacyMode ? 10 : detailTier==2 ? 12 : detailTier==1 ? 16 : 22;
            Vector3 origin = new Vector3(key.x*PatchSize,0,key.y*PatchSize);
            int region=Mathf.Clamp(DynamicWeatherAndZones.GetZone(origin+new Vector3(PatchSize*.5f,0,PatchSize*.5f)),0,GrassBase.Length-1);
            float regionalCoverage=region==2?.72f:region==4?1.12f:1f;
            for (int z=0;z<cells;z++)
            for (int x=0;x<cells;x++)
            {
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
                if (shrub) geometry.ShrubVariant(plant,scale,angle,((key.x+i)%3));
                else if (fern) geometry.Fern(plant,scale,angle);
                else if (bankPlant) geometry.BankPlant(plant,scale*.95f,angle,(key.x+i)%2);
                else if (moss) geometry.MossPatch(plant,scale*.9f,angle);
                else if (ivy) geometry.IvyGround(plant,scale*.85f,angle);
                else if (herb) geometry.Herb(plant,scale*.85f,angle,(key.y+i)%2);
                else geometry.Wildflower(plant,scale*.88f,angle,(key.x*3+key.y*5+i)%5);
                plantFootprints.Add(new Vector3(dx,radius,dz));
                populated = true;
            }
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

        private static void Release(GameObject patch)
        {
            if (!patch) return;
            Destroy(patch.GetComponent<MeshFilter>().sharedMesh);
            Destroy(patch);
        }

        private void OnDestroy()
        {
            foreach (var patch in patches.Values) Release(patch);
        }
    }
}
