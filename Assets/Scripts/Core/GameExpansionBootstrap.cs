using Aetherfall.AI;
using Aetherfall.Audio;
using Aetherfall.UI;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Core
{
    public class GameExpansionBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            gameObject.AddComponent<ProceduralAudioManager>();
            gameObject.AddComponent<MainMenuAndPauseUI>();
            gameObject.AddComponent<WorkbenchAndInventoryUI>();
            gameObject.AddComponent<DynamicWeatherAndZones>();
            CreateBoss();
            CreateRelayTowers();
        }

        private static void CreateBoss()
        {
            if (GameManager.Instance.CurrentSave.campaignCompleted) return;
            WorldGenerator.Primitive(PrimitiveType.Sphere, "ArchonMonolithCore_Boss",
                WorldGenerator.BossPosition, Vector3.one * 8f, new Color(0.35f, 0.05f, 0.45f))
                .AddComponent<BossMonolithCore>();
        }

        private static void CreateRelayTowers()
        {
            Vector3[] points =
            {
                new Vector3(45, 0, 45), new Vector3(-53, 0, 48), new Vector3(160, 0, 60),
                new Vector3(197, 0, 176), new Vector3(-47, 0, 140), new Vector3(65, 0, 180)
            };
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 basePoint = points[i];
                var tower = WorldGenerator.Primitive(PrimitiveType.Cylinder, "RelayTower_" + (i + 1),
                    basePoint + Vector3.up * 3, new Vector3(2.2f, 2.5f, 2.2f), new Color(0.1f, 0.6f, 0.95f));
                for (int step = 0; step < 5; step++)
                {
                    float rise = (step + 1) * 0.8f;
                    Vector3 offset = new Vector3(0f, 0.5f + rise / 2f, -5.8f + step * 0.98f);
                    WorldGenerator.Primitive(PrimitiveType.Cube, "Relaisstufe", basePoint + offset,
                        new Vector3(2.4f, rise, 1.05f), new Color(0.18f, 0.23f, 0.30f));
                }
                WorldGenerator.Primitive(PrimitiveType.Cube, "Relaisplattform", basePoint + new Vector3(0, 4.1f, -1.15f),
                    new Vector3(3.2f, 0.8f, 3f), new Color(0.18f, 0.23f, 0.30f));
                var relay = tower.AddComponent<RelayTowerSystem>();
                relay.relayId = i;
                relay.activationPoint = basePoint + new Vector3(0, 5.2f, -1.5f);
                relay.sectorName = $"Sektor-Turm {i + 1:00}";
            }
        }
    }
}
