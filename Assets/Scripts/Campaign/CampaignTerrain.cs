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
            point.x > WorldAtlas.MinX && point.x < WorldAtlas.MaxX && point.z > WorldAtlas.MinZ && point.z < WorldAtlas.MaxZ && point.y >= 0.5f && point.y < 90f;

        public static void Build(CampaignCatalog catalog)
        {
            WorldGenerator.Primitive(PrimitiveType.Cube, "Verbindungsland Sektor 09", new Vector3((WorldAtlas.MinX+WorldAtlas.MaxX)/2f, -0.5f, (WorldAtlas.MinZ+WorldAtlas.MaxZ)/2f),
                new Vector3(WorldAtlas.MaxX-WorldAtlas.MinX+4f, 1.98f, WorldAtlas.MaxZ-WorldAtlas.MinZ+4f), new Color(0.24f, 0.26f, 0.27f));

            WorldAtlas.Build(catalog);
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
                var profile=WorldAtlas.Current.Places.Find(p=>p.Site==site);
                if(profile.IsOutpost) BuildOutpost(root.transform,site,profile.Style,color);
                else BuildLandmark(root.transform, site, color);

                AddStructure(root.transform, PrimitiveType.Cylinder, "Weglicht", center + new Vector3(-16f, 1f, 13f),
                    new Vector3(0.6f, 1.4f, 0.6f), color * 1.6f);
            }
        }

        private static void BuildOutpost(Transform parent, CampaignSite site, string style, Color tint)
        {
            Vector3 p=site.Position;
            void Box(string n,float x,float y,float z,float w,float h,float d,Color c) =>
                AddStructure(parent,PrimitiveType.Cube,n,p+new Vector3(x,y,z),new Vector3(w,h,d),c);
            void Cylinder(string n,float x,float y,float z,float w,float h,Color c) =>
                AddStructure(parent,PrimitiveType.Cylinder,n,p+new Vector3(x,y,z),new Vector3(w,h,w),c);
            Color steel=Color.Lerp(tint,new Color(.22f,.24f,.25f),.5f);
            // Back and side structures only: objective cargo, waves and escort paths use the central apron.
            Box("Rückwand",0,2.4f,-23,34,4.8f,1,steel);
            switch(style)
            {
                case "Dock": case "Wreck":
                    for(int i=0;i<4;i++)Cylinder("Festmacher",-15+i*10,1.4f,-21,1.2f,1.4f,tint);
                    Box("Rumpf- oder Stegträger",0,4.8f,-23,28,.8f,6,tint);
                    // Facade details: cap at 8 objects
                    for(int i=0;i<4;i++){Box("Ladeklappe",-14+i*9,1.2f,-20.2f,3,.6f,.3f,steel);Cylinder("Bollard",-16+i*9,0.8f,-20.5f,.4f,.8f,steel);}
                    break;
                case "Pump": case "Factory":
                    for(int i=0;i<3;i++){Cylinder("Prozesstank",-12+i*12,4.8f,-25,6,4.5f,tint);Cylinder("Entlüfter",-12+i*12,11,-25,1.2f,2.2f,steel);}
                    Box("Sammelrohr",0,6,-21,32,1,1,tint*1.3f);
                    // Facade details: cap at 12 objects
                    for(int i=0;i<3;i++){Box("Ventilbank",-14+i*12,3.5f,-24.2f,4,.5f,.4f,steel);Cylinder("Messrohr",-10+i*12,9.5f,-24.5f,.3f,1.5f,tint*1.2f);}
                    break;
                case "Tower":
                    Box("Signalgerüst",0,12,-26,5,24,5,steel);
                    Cylinder("Antennenring",0,24,-26,9,.35f,tint*1.3f);
                    // Facade details: cap at 6 objects
                    for(int i=0;i<3;i++){Box("Antennenarm",-2.5f,14+i*4,-26,5,.15f,.3f,steel);Cylinder("Blinklicht",0,26+i*1.5f,-26,.5f,.5f,Color.red);}
                    break;
                case "Bridge": case "Gate":
                    for(int i=-1;i<=1;i+=2)Box("Tragstütze",i*13,6,-23,2,12,3,steel);
                    Box("Traverse",0,12,-23,28,1.3f,3,tint);
                    // Facade details: cap at 8 objects
                    for(int i=0;i<4;i++){Box("Seilanker",-12+i*8,12.5f,-22.5f,1.5f,.3f,1,steel);Cylinder("Laterne",-10+i*8,13.5f,-21.5f,.4f,1.2f,tint*1.5f);}
                    break;
                case "Crystal":
                    for(int i=0;i<5;i++){var r=WorldGenerator.Primitive(PrimitiveType.Cube,"Glasader",p+new Vector3(-14+i*7,4+i%2,-25),new Vector3(2,8+i%2*4,2),tint*1.2f);r.transform.rotation=Quaternion.Euler(6*i,17*i,12*(i-2));r.transform.SetParent(parent,true);}
                    // Facade details: cap at 10 objects
                    for(int i=0;i<5;i++){Cylinder("Prismenbasis",-14+i*7,0.5f,-25.5f,1.2f,.5f,tint*0.8f);Box("Reflektor",-14+i*7,9+i%2*4,-24.2f,1.5f,.2f,1.5f,Color.white);}
                    break;
                case "Rail":
                    for(int i=0;i<3;i++)Box("Abgestellter Wagen",-12+i*12,2,-25,10,3.8f,5,tint);
                    Box("Gleisrest",0,.0f,-21,34,.15f,.4f,steel);
                    // Facade details: cap at 9 objects
                    for(int i=0;i<3;i++){Box("Prellbock",-17+i*12,1.5f,-25.5f,2,1,1.5f,steel);Cylinder("Signal",-10+i*12,4.5f,-24.5f,.4f,2,tint*1.3f);}
                    break;
                case "Garden": case "Market":
                    for(int i=0;i<3;i++){Box("Standpfosten",-12+i*12,2,-23,.6f,4,.6f,steel);Box("Wetterdach",-12+i*12,4,-23,8,.35f,6,tint);}
                    // Facade details: cap at 12 objects
                    for(int i=0;i<3;i++){Box("Marktkiste",-14+i*12,1.2f,-21.5f,2,1,2,tint*0.9f);Cylinder("Blumentopf",-10+i*12,1.2f,-20.5f,.8f,.8f,Color.green);}
                    break;
                default:
                    for(int i=0;i<3;i++){Box("Archiv- oder Schutzkabine",-12+i*12,2.4f,-26,9,4.5f,6,steel);Box("Fensterband",-12+i*12,3,-22.9f,6,1,.15f,tint*1.4f);}
                    // Facade details: cap at 9 objects
                    for(int i=0;i<3;i++){Box("Lüftung",-10+i*12,5.5f,-25.2f,3,.4f,.3f,steel);Cylinder("Kamera",-8+i*12,4.5f,-25.5f,.5f,.5f,Color.black);}
                    break;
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
                    // Facade details: cap at 10 objects
                    for (int i = 0; i < 3; i++)
                    {
                        AddStructure(parent, PrimitiveType.Cube, "Kranausleger", center + new Vector3(-14f + i * 9f, 8.5f, -15f),
                            new Vector3(6f, 0.3f, 1f), color * 0.7f);
                        AddStructure(parent, PrimitiveType.Cylinder, "Seilrolle", center + new Vector3(-13f + i * 9f, 8.5f, -15.5f),
                            new Vector3(0.5f, 0.5f, 0.5f), Color.gray);
                    }
                    AddStructure(parent, PrimitiveType.Cube, "Geländer", center + new Vector3(-4f, 7.8f, -14.5f),
                        new Vector3(22f, 0.4f, 0.2f), Color.gray);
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
                    // Facade details: cap at 15 objects
                    for (int i = 0; i < 5; i++)
                    {
                        AddStructure(parent, PrimitiveType.Cube, "Kristallsplitter", center + new Vector3(-12f + i * 6f, 0.5f, -15f - i % 2),
                            new Vector3(1f, 1.5f + i % 3, 1f), color * (1.2f + i * 0.1f));
                        AddStructure(parent, PrimitiveType.Cylinder, "Leuchtmoos", center + new Vector3(-15f + i * 6f, 3f + i % 3, -18f),
                            new Vector3(0.6f, 0.3f, 0.6f), Color.Lerp(color, Color.cyan, 0.5f));
                    }
                    break;
                case 3:
                    for (int i = 0; i < 3; i++)
                        AddStructure(parent, PrimitiveType.Cylinder, "Dampfkessel",
                            center + new Vector3(-11f + i * 11f, 2.5f, -17f), new Vector3(5f, 2.5f + i, 5f), color);
                    AddStructure(parent, PrimitiveType.Cube, "Rohrtrasse", center + new Vector3(2f, 4f, -12f),
                        new Vector3(28f, 0.8f, 1.4f), color * 1.4f);
                    // Facade details: cap at 12 objects
                    for (int i = 0; i < 3; i++)
                    {
                        AddStructure(parent, PrimitiveType.Cylinder, "Druckventil", center + new Vector3(-11f + i * 11f, 5.5f + i, -15f),
                            new Vector3(1f, 1.5f, 1f), Color.Lerp(color, Color.red, 0.4f));
                        AddStructure(parent, PrimitiveType.Cube, "Messuhr", center + new Vector3(-9f + i * 11f, 5f + i, -15.5f),
                            new Vector3(1.5f, 1f, 0.3f), Color.black);
                    }
                    for (int i = 0; i < 4; i++)
                        AddStructure(parent, PrimitiveType.Cylinder, "Rohrhalter", center + new Vector3(2f + i * 7f, 3.5f, -11.5f),
                            new Vector3(0.3f, 0.5f, 0.3f), Color.gray);
                    break;
                case 4:
                    for (int i = 0; i < 4; i++)
                        AddStructure(parent, PrimitiveType.Cube, "Windpfeiler",
                            center + new Vector3(-14f + i * 8f, 6f, -16f), new Vector3(1.4f, 12f, 1.4f), color);
                    AddStructure(parent, PrimitiveType.Cube, "Deck der Oberstadt", center + new Vector3(-2f, 11f, -16f),
                        new Vector3(29f, 1.2f, 8f), color * 1.25f);
                    // Facade details: cap at 14 objects
                    for (int i = 0; i < 4; i++)
                    {
                        AddStructure(parent, PrimitiveType.Cube, "Rotorflügel", center + new Vector3(-14f + i * 8f, 12.5f, -16f),
                            new Vector3(8f, 0.2f, 1.4f), Color.Lerp(color, Color.white, 0.3f));
                        AddStructure(parent, PrimitiveType.Cylinder, "Nabe", center + new Vector3(-14f + i * 8f, 12.5f, -16f),
                            new Vector3(1.5f, 1.5f, 1.5f), Color.gray);
                    }
                    AddStructure(parent, PrimitiveType.Cube, "Brüstungszaun", center + new Vector3(-2f, 11.5f, -12f),
                        new Vector3(29f, 0.5f, 0.2f), Color.gray);
                    break;
                default:
                    for (int i = 0; i < 3; i++)
                        AddStructure(parent, PrimitiveType.Cube, "Kühlrippe",
                            center + new Vector3(-13f + i * 12f, 4f, -18f), new Vector3(3.2f, 9f, 7f), color);
                    AddStructure(parent, PrimitiveType.Cylinder, "Signalanker", center + new Vector3(12f, 7f, -15f),
                        new Vector3(1f, 3.8f, 1f), color * 1.8f);
                    // Facade details: cap at 10 objects
                    for (int i = 0; i < 3; i++)
                    {
                        AddStructure(parent, PrimitiveType.Cube, "Kühllamelle", center + new Vector3(-13f + i * 12f, 8.5f, -15f),
                            new Vector3(3.2f, 0.3f, 6f), Color.Lerp(color, Color.cyan, 0.3f));
                        AddStructure(parent, PrimitiveType.Cylinder, "Sensor", center + new Vector3(-10f + i * 12f, 9f, -15f),
                            new Vector3(0.5f, 1f, 0.5f), Color.yellow);
                    }
                    AddStructure(parent, PrimitiveType.Cube, "Antennenmast", center + new Vector3(12f, 11f, -15f),
                        new Vector3(0.5f, 4f, 0.5f), Color.gray);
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
