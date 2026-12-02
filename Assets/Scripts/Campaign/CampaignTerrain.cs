using System.Collections.Generic;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal static class CampaignTerrain
    {
        private static readonly Color[] Colors =
        {
            new Color(0.27f, 0.44f, 0.45f), new Color(0.50f, 0.33f, 0.63f),
            new Color(0.44f, 0.32f, 0.20f), new Color(0.29f, 0.46f, 0.56f),
            new Color(0.36f, 0.27f, 0.49f)
        };

        public static bool IsInside(Vector3 point) =>
            point.x > -545f && point.x < 625f && point.z > -275f && point.z < 625f && point.y >= 0.5f && point.y < 90f;

        public static void Build(CampaignCatalog catalog)
        {
            WorldGenerator.Primitive(PrimitiveType.Cube, "Verbindungsland Sektor 09", new Vector3(40, -0.5f, 175),
                new Vector3(1174, 1.98f, 904), new Color(0.24f, 0.26f, 0.27f));

            BuildPaths(catalog.Sites);
            var specializedSites = new HashSet<CampaignSite>();
            foreach (CampaignMission mission in catalog.Missions)
                foreach (CampaignObjective objective in mission.Objectives)
                    if (objective.Kind == ObjectiveKind.Landmark) specializedSites.Add(objective.Site);

            var district = new GameObject("Kampagnenschauplätze");
            foreach (CampaignSite site in catalog.Sites)
            {
                if (specializedSites.Contains(site)) continue;
                Vector3 center = site.Position;
                Color color = Colors[site.Chapter - 1];
                var root = new GameObject(site.Name);
                root.transform.SetParent(district.transform, false);

                AddStructure(root.transform, PrimitiveType.Cube, "Vorplatz", center + Vector3.down * 0.85f,
                    new Vector3(35f, 0.8f, 37f), color * 0.7f);
                BuildLandmark(root.transform, site, color);

                AddStructure(root.transform, PrimitiveType.Cylinder, "Weglicht", center + new Vector3(-16f, 1f, 13f),
                    new Vector3(0.6f, 1.4f, 0.6f), color * 1.6f);
            }
        }

        private static void BuildPaths(IReadOnlyList<CampaignSite> sites)
        {
            var linked = new HashSet<int> { 0 };
            while (linked.Count < sites.Count)
            {
                float bestDistance = float.PositiveInfinity;
                int from = -1;
                int to = -1;
                foreach (int connected in linked)
                {
                    for (int i = 0; i < sites.Count; i++)
                    {
                        if (linked.Contains(i)) continue;
                        float distance = (sites[connected].Position - sites[i].Position).sqrMagnitude;
                        if (distance >= bestDistance) continue;
                        bestDistance = distance;
                        from = connected;
                        to = i;
                    }
                }
                Vector3 start = sites[from].Position;
                Vector3 end = sites[to].Position;
                Vector3 direction = end - start;
                Vector3 midpoint = (start + end) / 2f;
                midpoint.y = 0.512f;
                var road = WorldGenerator.Primitive(PrimitiveType.Cube, "Verbindungsweg", midpoint,
                    new Vector3(7f, 0.025f, direction.magnitude), new Color(0.16f, 0.19f, 0.20f));
                road.transform.rotation = Quaternion.LookRotation(direction);
                road.GetComponent<Collider>().enabled = false;
                linked.Add(to);
            }
        }

        private static void BuildLandmark(Transform parent, CampaignSite site, Color color)
        {
            Vector3 center = site.Position;
            switch (site.Chapter)
            {
                case 1:
                    for (int i = 0; i < 3; i++)
                        AddStructure(parent, PrimitiveType.Cube, "Kaikran", center + new Vector3(-14f + i * 9f, 4f, -16f),
                            new Vector3(1.7f, 8f, 2.2f), color);
                    AddStructure(parent, PrimitiveType.Cube, "Kaigang", center + new Vector3(-4f, 7.4f, -16f),
                        new Vector3(22f, 0.9f, 3f), color * 0.8f);
                    break;
                case 2:
                    for (int i = 0; i < 5; i++)
                    {
                        var rock = WorldGenerator.Primitive(PrimitiveType.Cube, "Bruchkristall",
                            center + new Vector3(-14f + i * 6f, 2f + i % 3, -17f), new Vector3(2f, 7f + i % 3, 2f),
                            color * (1.1f + i * 0.11f));
                        rock.transform.rotation = Quaternion.Euler(i * 12f, i * 32f, 18f - i * 7f);
                        rock.transform.SetParent(parent, true);
                    }
                    break;
                case 3:
                    for (int i = 0; i < 3; i++)
                        AddStructure(parent, PrimitiveType.Cylinder, "Dampfkessel",
                            center + new Vector3(-11f + i * 11f, 2.5f, -17f), new Vector3(5f, 2.5f + i, 5f), color);
                    AddStructure(parent, PrimitiveType.Cube, "Rohrtrasse", center + new Vector3(2f, 4f, -12f),
                        new Vector3(28f, 0.8f, 1.4f), color * 1.4f);
                    break;
                case 4:
                    for (int i = 0; i < 4; i++)
                        AddStructure(parent, PrimitiveType.Cube, "Windpfeiler",
                            center + new Vector3(-14f + i * 8f, 6f, -16f), new Vector3(1.4f, 12f, 1.4f), color);
                    AddStructure(parent, PrimitiveType.Cube, "Deck der Oberstadt", center + new Vector3(-2f, 11f, -16f),
                        new Vector3(29f, 1.2f, 8f), color * 1.25f);
                    break;
                default:
                    for (int i = 0; i < 3; i++)
                        AddStructure(parent, PrimitiveType.Cube, "Kühlrippe",
                            center + new Vector3(-13f + i * 12f, 4f, -18f), new Vector3(3.2f, 9f, 7f), color);
                    AddStructure(parent, PrimitiveType.Cylinder, "Signalanker", center + new Vector3(12f, 7f, -15f),
                        new Vector3(1f, 3.8f, 1f), color * 1.8f);
                    break;
            }
        }

        private static void AddStructure(Transform parent, PrimitiveType shape, string name, Vector3 position, Vector3 scale, Color color)
        {
            var structure = WorldGenerator.Primitive(shape, name, position, scale, color);
            structure.transform.SetParent(parent, true);
        }
    }
}
