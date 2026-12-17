using System.Collections.Generic;
using Aetherfall.Campaign;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.World
{
    internal sealed class MeadowRenderer : MonoBehaviour
    {
        private const int PatchSize = 12;
        private readonly Dictionary<Vector2Int, GameObject> patches = new Dictionary<Vector2Int, GameObject>();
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
                previousRadius=radius;
            }
            retired.Clear();
            foreach (var pair in patches)
                if (Mathf.Abs(pair.Key.x-center.x)>radius || Mathf.Abs(pair.Key.y-center.y)>radius)
                    retired.Add(pair.Key);
            foreach (var key in retired)
            {
                Release(patches[key]);
                patches.Remove(key);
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
                patches.Add(key, Build(key));
                if (--budget==0) return;
            }
            filled = true;
        }

        private GameObject Build(Vector2Int key)
        {
            var random = new System.Random(unchecked(key.x*73856093 ^ key.y*19349663));
            float Next() => (float)random.NextDouble();
            var geometry = new VegetationGeometry();
            bool populated = false;
            int cells = WorldRenderRange.LegacyMode ? 10 : 19;
            Vector3 origin = new Vector3(key.x*PatchSize,0,key.y*PatchSize);
            for (int z=0;z<cells;z++)
            for (int x=0;x<cells;x++)
            {
                float dx = (x+Next())*PatchSize/cells, dz = (z+Next())*PatchSize/cells;
                float wx = origin.x+dx, wz = origin.z+dz;
                if (!WorldAtlas.MeadowSample(wx,wz,out float y,out float density)) continue;
                float habitat = Mathf.PerlinNoise(wx*.045f+23f,wz*.045f+79f);
                float coverage = Mathf.Clamp01(density*(.85f+.65f*habitat));
                if (Next()>coverage) continue;
                populated = true;
                var basePoint = new Vector3(dx,y-.025f,dz);
                Color green = Color.Lerp(new Color(.22f,.33f,.12f), new Color(.44f,.53f,.23f), Mathf.Clamp01(habitat*.7f+Next()*.3f));
                float angle = Next()*6.28f;
                int blades = WorldRenderRange.LegacyMode ? 4 : (density>.65f ? 5 : 3);
                for (int blade=0;blade<blades;blade++)
                {
                    angle += 2.4f;
                    Vector3 direction = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    geometry.Leaf(basePoint + direction*.05f,Vector3.up*(.14f+Next()*.26f+habitat*.10f)+direction*(.10f+Next()*.09f),
                        Vector3.Cross(Vector3.up,direction)*.032f,green);
                }
            }
            // Sample plants independently of blade density and visual quality.
            var plants = new System.Random(unchecked(key.x*83492791 ^ key.y*26544357 ^ 719));
            for (int i=0;i<4;i++)
            {
                float dx = (float)plants.NextDouble()*PatchSize, dz = (float)plants.NextDouble()*PatchSize;
                float wx = origin.x+dx, wz = origin.z+dz;
                if (!WorldAtlas.MeadowSample(wx,wz,out float y,out float density)) continue;
                float habitat = Mathf.PerlinNoise(wx*.033f+57f,wz*.033f+81f);
                float choice = (float)plants.NextDouble();
                float scale = .70f+(float)plants.NextDouble()*.65f;
                float angle = (float)plants.NextDouble()*2f*Mathf.PI;
                Vector3 plant = new Vector3(dx,y-.025f,dz);
                if (choice < .28f) geometry.Shrub(plant,scale,angle,habitat>.50f);
                else if (density>.55f && habitat>.45f) geometry.Fern(plant,scale,angle);
                else geometry.Flowers(plant,scale,angle,habitat<.48f);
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
