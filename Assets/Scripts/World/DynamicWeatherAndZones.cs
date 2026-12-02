using Aetherfall.Graphics;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.World
{
    public class DynamicWeatherAndZones : MonoBehaviour
    {
        private static readonly (Color Fog, float Density, Color Sun)[] Weather =
        {
            (new Color(0.18f, 0.26f, 0.30f), 0.004f, new Color(0.85f, 0.92f, 1f)),
            (new Color(0.22f, 0.14f, 0.32f), 0.005f, new Color(0.95f, 0.75f, 1f)),
            (new Color(0.28f, 0.24f, 0.20f), 0.006f, new Color(1f, 0.85f, 0.65f)),
            (new Color(0.12f, 0.05f, 0.18f), 0.008f, new Color(0.75f, 0.45f, 0.95f))
        };

        private Light sun;
        private int currentZone = -1;
        public static int GetZone(Vector3 position) => (position.x >= 70f ? 1 : 0) + (position.z >= 70f ? 2 : 0);

        private void Start()
        {
            sun = FindObjectOfType<Light>();
            if (Camera.main) ProceduralAssetFactory.BuildViewmodelWeapon(Camera.main.transform);
        }

        private void Update()
        {
            if (!PlayerController.Instance) return;
            int zone = GetZone(PlayerController.Instance.transform.position);
            if (zone == currentZone) return;
            currentZone = zone;
            var weather = Weather[zone];
            RenderSettings.fogColor = weather.Fog;
            RenderSettings.fogDensity = weather.Density;
            if (sun) sun.color = weather.Sun;
        }
    }
}
