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
            int radius = WorldRenderRange.LegacyMode ? 2 : 3;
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
                int detailTier=WorldRenderRange.LegacyMode?0:ring>=3?2:ring>=2?1:0;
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
            int budget = WorldRenderRange.LegacyMode ? 1 : 2;
            for (int ring=0;ring<=radius;ring++)
            for (int z=-ring;z<=ring;z++)
            for (int x=-ring;x<=ring;x++)
            {
                if (Mathf.Max(Mathf.Abs(x),Mathf.Abs(z)) != ring) continue;
                var key = center + new Vector2Int(x,z);
                if (patches.ContainsKey(key)) continue;
                int detailTier=WorldRenderRange.LegacyMode?0:ring>=3?2:ring>=2?1:0;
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
            int cells = WorldRenderRange.LegacyMode ? 10 : detailTier==2 ? 12 : detailTier==1 ? 15 : 19;
            Vector3 origin = new Vector3(key.x*PatchSize,0,key.y*PatchSize);
            int region=Mathf.Clamp(DynamicWeatherAndZones.GetZone(origin+new Vector3(PatchSize*.5f,0,PatchSize*.5f)),0,GrassBase.Length-1);
            float regionalCoverage=region==2?.72f:region==4?1.12f:1f;
            for (int z=0;z<cells;z++)
            for (int x=0;x<cells;x++)
            {
                float dx = (x+Next())*PatchSize/cells, dz = (z+Next())*PatchSize/cells;
                float wx = origin.x+dx, wz = origin.z+dz;
                if (!WorldAtlas.MeadowSample(wx,wz,out float y,out float density)) continue;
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
                int blades = WorldRenderRange.LegacyMode ? 4 : density>.65f ? (detailTier==0?6:detailTier==1?4:3) : (detailTier==2?2:3);
                if(region==2)blades=Mathf.Max(2,blades-1);
                else if((region==0||region==4)&&density>.45f)blades=Mathf.Min(detailTier==0?7:detailTier==1?5:4,blades+1);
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
            int plantAttempts=WorldRenderRange.LegacyMode?4:detailTier==0?8:detailTier==1?6:4;
            var plantFootprints = new List<Vector3>(plantAttempts);
            for (int i=0;i<plantAttempts;i++)
            {
                float dx = (float)plants.NextDouble()*PatchSize, dz = (float)plants.NextDouble()*PatchSize;
                float wx = origin.x+dx, wz = origin.z+dz;
                if (!WorldAtlas.MeadowSample(wx,wz,out float y,out float density)) continue;
                float habitat = Mathf.PerlinNoise(wx*.033f+57f,wz*.033f+81f);
                float plantDensity=region==2?.62f:region==4?1.18f:.92f;
                if((float)plants.NextDouble()>Mathf.Clamp01(density*plantDensity))continue;
                float choice = (float)plants.NextDouble();
                float scale = .70f+(float)plants.NextDouble()*.65f;
                float angle = (float)plants.NextDouble()*2f*Mathf.PI;
                bool shrub=choice<(region==0?.36f:.28f);
                bool fern=!shrub&&(((region==1||region==4)&&density>.45f&&habitat>.38f)||(density>.55f&&habitat>.45f));
                float radius=(shrub?.60f:fern?.80f:.30f)*scale;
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
                if (shrub) geometry.Shrub(plant,scale,angle,habitat>.50f);
                else if (fern) geometry.Fern(plant,scale,angle);
                else geometry.Flowers(plant,scale,angle,habitat<.48f);
                plantFootprints.Add(new Vector3(dx,radius,dz));
                populated = true;
            }
            if (!populated) return null;
            var patch = new GameObject("Wiesenabschnitt");
            patch.transform.SetParent(transform,false);
            patch.transform.position = origin;
            patch.AddComponent<MeshFilter>().sharedMesh = geometry.Finish(patch.name);
            var renderer = patch.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = VegetationGeometry.Material;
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
