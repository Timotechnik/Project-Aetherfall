using System;
using System.Collections.Generic;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class SettlementArchitecture
    {
        private static readonly Color Steel = new Color(0.35f, 0.39f, 0.41f);
        private static readonly Color Brass = new Color(0.58f, 0.44f, 0.23f);
        private static readonly Color Sea = new Color(0.23f, 0.51f, 0.58f);
        private static readonly Color Green = new Color(0.27f, 0.63f, 0.38f);
        private static readonly Color Clay = new Color(0.37f, 0.29f, 0.21f);
        private static readonly Color Violet = new Color(0.46f, 0.35f, 0.58f);
        private static readonly Color Pale = new Color(0.54f, 0.67f, 0.73f);
        private readonly Transform root;
        private readonly Vector3 center;
        private readonly List<Action<CampaignDirector>> changes = new List<Action<CampaignDirector>>();

        internal SettlementArchitecture(SettlementDefinition town, Transform parent)
        {
            center = new Vector3(town.Center.x, 0f, town.Center.z);
            root = new GameObject(town.Name).transform;
            root.SetParent(parent, false);

            Box("Zentraler Hof", 0, 0.49f, 0, 41, 0.14f, 34, Steel);
            Box("Hofdurchgang", 0, 0.57f, -3, 5, 0.08f, 37, Pale);
            switch (town.Chapter)
            {
                case 1: Harbor(); break;
                case 2: Crystal(); break;
                case 3: Factory(); break;
                case 4: UpperCity(); break;
                case 5: Garden(); break;
            }
        }

        internal void Refresh(CampaignDirector campaign)
        {
            foreach (var update in changes) update(campaign);
        }

        private void Harbor()
        {
            Room("Verteilerhaus", -10, 5, Sea, Pale);
            Room("Fensterhaus", 10, 5, Steel, Sea, "N11");
            Box("Kanalbecken", 0, 0.63f, 12, 6, 0.15f, 9, Sea);
            for (int i = -1; i <= 1; i += 2)
            {
                Box("Stegkante", i * 4f, 0.63f, 12, 1.8f, 0.18f, 10, Steel);
                Cylinder("Lösch- und Retterpoller", i * 4f, 1.1f, 14, 0.55f, 0.5f, 0.55f, Brass);
            }
            Box("Handpegel mit Hochwassermarken", -5, 2.45f, -8, 0.9f, 3.8f, 0.17f, Pale);
            Renderer clinic = Box("Leitung zur Krankenstation", -9, 2.76f, 7.7f, 3f, 0.24f, 0.28f, Steel).GetComponent<Renderer>();
            Renderer well = Box("Leitung zu den Zapfstellen", -11, 2.33f, 7.7f, 3f, 0.24f, 0.28f, Steel).GetComponent<Renderer>();
            changes.Add(campaign =>
            {
                string first = campaign.ReadDecision("wasser");
                bool restored = campaign.IsMissionComplete("H02");
                clinic.material.color = !restored ? Steel : first == "station" ? Green : Sea;
                well.material.color = !restored ? Steel : first == "brunnen" ? Green : Sea;
            });
            var signal = Box("Nachtsignal am Fensterhaus", 10, 4.77f, 2.8f, 2.9f, 0.32f, 0.35f, Brass);
            TintAfter(signal, "N11", Brass, Sea);

            // Harbor facade & interior accents
            for (int i = -1; i <= 1; i += 2)
            {
                // Wall cornice trim - Verteilerhaus
                Box("Verteilerhaus Gesims", -10 + i * 4.88f, 3.85f, 5, 0.32f, 0.18f, 10.6f, Steel);
                // Wall cornice trim - Fensterhaus
                Box("Fensterhaus Gesims", 10 + i * 4.88f, 3.85f, 5, 0.32f, 0.18f, 10.6f, Steel);
            }
            // Ceiling beams Verteilerhaus
            for (int i = 0; i < 3; i++)
                Box("Verteilerhaus Deckenbalken", -10, 3.95f, 5 - 3f + i * 3f, 9.5f, 0.12f, 0.18f, Steel);
            // Ceiling beams Fensterhaus
            for (int i = 0; i < 3; i++)
                Box("Fensterhaus Deckenbalken", 10, 3.95f, 5 - 3f + i * 3f, 9.5f, 0.12f, 0.18f, Steel);
            // Mooring cleats on pier edges
            for (int i = -1; i <= 1; i += 2)
            {
                Box("Pollerklaue", i * 4f + 0.6f, 0.85f, 13.2f, 0.35f, 0.25f, 0.35f, Brass);
                Box("Pollerklaue", i * 4f - 0.6f, 0.85f, 13.2f, 0.35f, 0.25f, 0.35f, Brass);
            }
            // Crates near Verteilerhaus entrance (not blocking)
            Box("Hafen Kiste", -13.5f, 0.85f, 2f, 0.7f, 0.7f, 0.7f, Clay);
            Box("Hafen Kiste", -13.5f, 1.55f, 2f, 0.7f, 0.7f, 0.7f, Clay);
            Box("Hafen Fass", -14.2f, 0.9f, 3.5f, 0.5f, 0.8f, 0.5f, Brass);
            // Lanterns on Verteilerhaus exterior corners
            var lanternL = Cylinder("Verteilerhaus Laterne L", -14.9f, 2.8f, 0.2f, 0.18f, 0.6f, 0.18f, Brass);
            var lanternR = Cylinder("Verteilerhaus Laterne R", -5.1f, 2.8f, 0.2f, 0.18f, 0.6f, 0.18f, Brass);
            lanternL.GetComponent<Renderer>().material.color = Brass;
            lanternR.GetComponent<Renderer>().material.color = Brass;
            // Non-shadow casting point lights on lanterns
            AddPointLight(lanternL.transform.position + Vector3.up * 0.4f, new Color(1f, 0.85f, 0.5f), 3f, 0.6f);
            AddPointLight(lanternR.transform.position + Vector3.up * 0.4f, new Color(1f, 0.85f, 0.5f), 3f, 0.6f);
        }

        private void Crystal()
        {
            Room("Lesefenster", -10, 5, Violet, Steel, "N17");
            Room("Ladehalle", 10, 5, Steel, Violet);
            Table("Offene Lesefassung", -9.5f, 6.4f, Pale);
            for (int i = 0; i < 4; i++)
                Cylinder("Probenständer", -13f + i * 2f, 1.13f, 8.6f, 0.42f, 0.48f, 0.42f, i % 2 == 0 ? Sea : Violet);
            Box("Windenbrücke", 0, 4.75f, 10, 10f, 0.6f, 2.9f, Steel);
            for (int i = -1; i <= 1; i += 2)
                Box("Windenpfeiler", 4.55f * i, 2.7f, 10, 0.65f, 4.3f, 0.8f, Steel);
            Cylinder("Leer gehaltener Seilkorb", 0, 1.26f, 10.1f, 2.4f, 0.56f, 2.4f, Brass);
            var cart = Box("Rückgabe der Pflegebatterie", 12.8f, 1.12f, 7.5f, 1.7f, 0.75f, 1.2f, Pale);
            ShowAfter(cart, "N20");

            // Crystal facade & interior accents
            for (int i = -1; i <= 1; i += 2)
            {
                // Wall cornice trim - Lesefenster
                Box("Lesefenster Gesims", -10 + i * 4.88f, 3.85f, 5, 0.32f, 0.18f, 10.6f, Violet);
                // Wall cornice trim - Ladehalle
                Box("Ladehalle Gesims", 10 + i * 4.88f, 3.85f, 5, 0.32f, 0.18f, 10.6f, Steel);
            }
            // Ceiling crystal ribs - Lesefenster
            for (int i = 0; i < 4; i++)
                Box("Lesefenster Kristallrippe", -10, 3.95f, 5 - 3.5f + i * 2.3f, 0.15f, 0.25f, 9.5f, Violet);
            // Ceiling beams - Ladehalle
            for (int i = 0; i < 3; i++)
                Box("Ladehalle Deckenbalken", 10, 3.95f, 5 - 3f + i * 3f, 9.5f, 0.12f, 0.18f, Steel);
            // Crystal display shelves on Lesefenster side walls (interior, not blocking entrance)
            for (int i = -1; i <= 1; i += 2)
            {
                Box("Lesefenster Regal", -10 + i * 4.5f, 1.3f, 5 + 3.5f, 0.25f, 1.8f, 1.2f, Violet);
                Box("Lesefenster Regal", -10 + i * 4.5f, 2.6f, 5 + 3.5f, 0.25f, 1.0f, 1.2f, Violet);
            }
            // Crystal sample pedestals near Lesefenster entrance
            Cylinder("Kristallsockel", -11.5f, 0.9f, 0.5f, 0.35f, 0.6f, 0.35f, Sea);
            Cylinder("Kristallsockel", -8.5f, 0.9f, 0.5f, 0.35f, 0.6f, 0.35f, Violet);
            // Lanterns on Lesefenster exterior
            var crystalLanternL = Cylinder("Lesefenster Laterne L", -14.9f, 2.8f, 0.2f, 0.15f, 0.55f, 0.15f, Violet);
            var crystalLanternR = Cylinder("Lesefenster Laterne R", -5.1f, 2.8f, 0.2f, 0.15f, 0.55f, 0.15f, Violet);
            AddPointLight(crystalLanternL.transform.position + Vector3.up * 0.35f, new Color(0.7f, 0.5f, 1f), 2.5f, 0.5f);
            AddPointLight(crystalLanternR.transform.position + Vector3.up * 0.35f, new Color(0.7f, 0.5f, 1f), 2.5f, 0.5f);
            // Ladehalle wall-mounted cable guides
            for (int i = -1; i <= 1; i += 2)
                Box("Ladehalle Kabelrinne", 10 + i * 4.88f, 1.8f, 5 + 2f, 0.12f, 0.15f, 6f, Brass);
        }

        private void Factory()
        {
            Room("Wärmeraum", -10, 5, Clay, Brass, "N30");
            Room("Leitstand der Schicht", 10, 5, Steel, Clay);
            Box("Heizbank West", -13, 0.9f, 6.8f, 0.7f, 0.64f, 4f, Clay);
            Box("Heizbank Ost", -7.2f, 0.9f, 6.8f, 0.7f, 0.64f, 4f, Clay);
            Table("Leitungsplan", 11.6f, 7f, Brass);
            var civil = Box("Wärmerücklauf", 0, 2.95f, 12.5f, 18, 0.55f, 0.56f, Steel);
            var old = Box("Stillgelegter Direktionskreis", 0, 3.65f, 12.5f, 18, 0.48f, 0.48f, Brass);
            TintAfter(civil, "H16", Steel, Green);
            TintAfter(old, "H16", Brass, Steel);
            var light = Cylinder("Wärmeraumlampe", -10, 3.35f, 5, 1f, 0.24f, 1f, Steel);
            TintAfter(light, "N30", Steel, Brass);

            // Factory facade & interior accents
            for (int i = -1; i <= 1; i += 2)
            {
                // Wall cornice trim - Wärmeraum
                Box("Wärmeraum Gesims", -10 + i * 4.88f, 3.85f, 5, 0.32f, 0.18f, 10.6f, Clay);
                // Wall cornice trim - Leitstand
                Box("Leitstand Gesims", 10 + i * 4.88f, 3.85f, 5, 0.32f, 0.18f, 10.6f, Steel);
            }
            // Exposed pipe runs along Wärmeraum ceiling
            for (int i = 0; i < 4; i++)
                Cylinder("Wärmeraum Rohr", -10, 3.9f, 5 - 3.5f + i * 2.3f, 0.12f, 0.12f, 9.5f, Brass);
            // Exposed pipe runs along Leitstand ceiling
            for (int i = 0; i < 4; i++)
                Cylinder("Leitstand Rohr", 10, 3.9f, 5 - 3.5f + i * 2.3f, 0.12f, 0.12f, 9.5f, Steel);
            // Valve clusters on Wärmeraum side walls (interior, not blocking)
            for (int i = -1; i <= 1; i += 2)
            {
                Box("Wärmeraum Ventilblock", -10 + i * 4.5f, 1.5f, 5 + 4f, 0.4f, 0.6f, 0.4f, Brass);
                Box("Wärmeraum Ventilblock", -10 + i * 4.5f, 2.3f, 5 + 4f, 0.4f, 0.6f, 0.4f, Brass);
            }
            // Pressure gauges on Leitstand walls
            for (int i = -1; i <= 1; i += 2)
            {
                Cylinder("Leitstand Manometer", 10 + i * 4.5f, 1.8f, 5 + 3.5f, 0.25f, 0.25f, 0.15f, Brass);
                Cylinder("Leitstand Manometer", 10 + i * 4.5f, 2.5f, 5 + 3.5f, 0.25f, 0.25f, 0.15f, Brass);
            }
            // Industrial lanterns on Wärmeraum exterior
            var factoryLanternL = Cylinder("Wärmeraum Laterne L", -14.9f, 2.8f, 0.2f, 0.18f, 0.5f, 0.18f, Brass);
            var factoryLanternR = Cylinder("Wärmeraum Laterne R", -5.1f, 2.8f, 0.2f, 0.18f, 0.5f, 0.18f, Brass);
            AddPointLight(factoryLanternL.transform.position + Vector3.up * 0.3f, new Color(1f, 0.7f, 0.4f), 3f, 0.7f);
            AddPointLight(factoryLanternR.transform.position + Vector3.up * 0.3f, new Color(1f, 0.7f, 0.4f), 3f, 0.7f);
            // Cable trays on Leitstand exterior
            for (int i = -1; i <= 1; i += 2)
                Box("Leitstand Kabelrinne", 10 + i * 4.88f, 1.6f, 5 + 2f, 0.15f, 0.12f, 6f, Steel);
        }

        private void UpperCity()
        {
            Room("Anhörung am Fenster", -10, 5, Pale, Sea, "H23");
            Room("Wohnstromwarte", 10, 5, Sea, Pale);
            for (int i = 0; i < 4; i++)
                Box("Gartenlaube", -6f + i * 4f, 4.1f, -7.5f, 0.45f, 0.5f, 5.3f, Pale);
            var benchA = Box("Bank für die Delegation", -12.4f, 0.94f, 6.9f, 0.56f, 0.71f, 3.3f, Brass);
            var benchB = Box("Bank für Gastgeber", -7.7f, 0.94f, 6.9f, 0.56f, 0.71f, 3.3f, Brass);
            var aerial = Cylinder("Sender der öffentlichen Anhörung", -10f, 4.95f, 6.4f, 0.19f, 1.55f, 0.19f, Sea);
            changes.Add(campaign =>
            {
                bool roomReady = campaign.IsMissionComplete("H23");
                string hearing = campaign.ReadDecision("anhoerung");
                benchA.SetActive(roomReady && hearing != "sender");
                benchB.SetActive(roomReady && hearing != "sender");
                aerial.SetActive(roomReady && hearing == "sender");
            });
            var lantern = Box("Anzeige für den Wohnkreis", 10, 3.44f, 8.9f, 3.2f, 0.44f, 0.22f, Steel);
            TintAfter(lantern, "H22", Steel, Green);

            // UpperCity facade & interior accents
            for (int i = -1; i <= 1; i += 2)
            {
                // Wall cornice trim - Anhörung
                Box("Anhörung Gesims", -10 + i * 4.88f, 3.85f, 5, 0.32f, 0.18f, 10.6f, Pale);
                // Wall cornice trim - Wohnstromwarte
                Box("Wohnstromwarte Gesims", 10 + i * 4.88f, 3.85f, 5, 0.32f, 0.18f, 10.6f, Sea);
            }
            // Decorative ceiling moldings - Anhörung
            for (int i = 0; i < 3; i++)
                Box("Anhörung Stuckleiste", -10, 3.95f, 5 - 3f + i * 3f, 9.5f, 0.1f, 0.15f, Pale);
            // Decorative ceiling moldings - Wohnstromwarte
            for (int i = 0; i < 3; i++)
                Box("Wohnstromwarte Stuckleiste", 10, 3.95f, 5 - 3f + i * 3f, 9.5f, 0.1f, 0.15f, Sea);
            // Wall sconces on Anhörung interior walls (not blocking entrance)
            for (int i = -1; i <= 1; i += 2)
            {
                var sconce = Cylinder("Anhörung Wandleuchte", -10 + i * 4.5f, 2.2f, 5 + 3.8f, 0.18f, 0.35f, 0.18f, Brass);
                AddPointLight(sconce.transform.position + Vector3.forward * 0.2f, new Color(1f, 0.9f, 0.7f), 2.5f, 0.4f);
            }
            // Wall sconces on Wohnstromwarte interior walls
            for (int i = -1; i <= 1; i += 2)
            {
                var sconce = Cylinder("Wohnstromwarte Wandleuchte", 10 + i * 4.5f, 2.2f, 5 + 3.8f, 0.18f, 0.35f, 0.18f, Sea);
                AddPointLight(sconce.transform.position + Vector3.forward * 0.2f, new Color(0.6f, 0.85f, 1f), 2.5f, 0.4f);
            }
            // Decorative planters near Gartenlauben (not blocking paths)
            for (int i = 0; i < 4; i++)
            {
                Box("Gartenlaube Blumenkasten", -6f + i * 4f, 0.9f, -7.5f - 2.8f, 0.45f, 0.4f, 0.4f, Clay);
                Cylinder("Gartenlaube Pflanze", -6f + i * 4f, 1.4f, -7.5f - 2.8f, 0.3f, 0.6f, 0.3f, Green);
            }
            // Elegant lanterns on Anhörung exterior
            var upperLanternL = Cylinder("Anhörung Laterne L", -14.9f, 2.8f, 0.2f, 0.15f, 0.5f, 0.15f, Brass);
            var upperLanternR = Cylinder("Anhörung Laterne R", -5.1f, 2.8f, 0.2f, 0.15f, 0.5f, 0.15f, Brass);
            AddPointLight(upperLanternL.transform.position + Vector3.up * 0.3f, new Color(1f, 0.95f, 0.8f), 2.5f, 0.5f);
            AddPointLight(upperLanternR.transform.position + Vector3.up * 0.3f, new Color(1f, 0.95f, 0.8f), 2.5f, 0.5f);
        }

        private void Garden()
        {
            Room("Lesebank", -10, 5, Steel, Green, "H30");
            Room("Saatgutlager", 10, 5, Clay, Pale, "N55");
            for (int i = -1; i <= 1; i += 2)
            {
                Box("Gemeinschaftsbeet", i * 3.7f, 0.78f, 11.1f, 2.1f, 0.43f, 8f, Clay);
                for (int row = 0; row < 5; row++)
                {
                    var seedling = Cylinder("Setzling", i * 3.7f, 1.3f, 9f + row * 1.1f, 0.29f, 0.38f, 0.29f, Green);
                    seedling.GetComponent<Collider>().enabled = false;
                    ShowAfter(seedling, "N55");
                }
            }
            Box("Index der Freigaben", -9, 1.2f, 7.6f, 1.2f, 1.15f, 0.65f, Pale);
            var copies = Box("Regal mit gemeinsamen Lesefassungen", -12.6f, 1.7f, 7.6f, 0.82f, 2.15f, 2f, Steel);
            changes.Add(campaign => copies.SetActive(campaign.IsMissionComplete("H30") &&
                campaign.ReadDecision("stimmen") == "gemeinsam"));

            // Garden facade & interior accents
            for (int i = -1; i <= 1; i += 2)
            {
                // Wall cornice trim - Lesebank
                Box("Lesebank Gesims", -10 + i * 4.88f, 3.85f, 5, 0.32f, 0.18f, 10.6f, Steel);
                // Wall cornice trim - Saatgutlager
                Box("Saatgutlager Gesims", 10 + i * 4.88f, 3.85f, 5, 0.32f, 0.18f, 10.6f, Clay);
            }
            // Wooden ceiling beams - Lesebank
            for (int i = 0; i < 3; i++)
                Box("Lesebank Deckenbalken", -10, 3.95f, 5 - 3f + i * 3f, 9.5f, 0.15f, 0.2f, Clay);
            // Wooden ceiling beams - Saatgutlager
            for (int i = 0; i < 3; i++)
                Box("Saatgutlager Deckenbalken", 10, 3.95f, 5 - 3f + i * 3f, 9.5f, 0.15f, 0.2f, Clay);
            // Trellis on Lesebank side walls (interior, not blocking entrance)
            for (int i = -1; i <= 1; i += 2)
            {
                for (int v = 0; v < 3; v++)
                    Box("Lesebank Spalier", -10 + i * 4.5f, 1.2f + v * 0.9f, 5 + 4.2f, 0.08f, 0.7f, 0.08f, Clay);
                for (int h = 0; h < 4; h++)
                    Box("Lesebank Spalier", -10 + i * 4.5f - 1.2f + h * 0.8f, 1.2f, 5 + 4.2f, 0.08f, 0.08f, 2.5f, Clay);
            }
            // Seed storage shelves in Saatgutlager (interior walls)
            for (int i = -1; i <= 1; i += 2)
            {
                Box("Saatgutlager Regal", 10 + i * 4.5f, 1.3f, 5 + 3.5f, 0.3f, 1.6f, 1.5f, Clay);
                Box("Saatgutlager Regal", 10 + i * 4.5f, 2.5f, 5 + 3.5f, 0.3f, 1.0f, 1.5f, Clay);
            }
            // Garden lanterns on Lesebank exterior (warm green tint)
            var gardenLanternL = Cylinder("Lesebank Laterne L", -14.9f, 2.8f, 0.2f, 0.15f, 0.5f, 0.15f, Green);
            var gardenLanternR = Cylinder("Lesebank Laterne R", -5.1f, 2.8f, 0.2f, 0.15f, 0.5f, 0.15f, Green);
            AddPointLight(gardenLanternL.transform.position + Vector3.up * 0.3f, new Color(0.5f, 0.9f, 0.5f), 2.5f, 0.4f);
            AddPointLight(gardenLanternR.transform.position + Vector3.up * 0.3f, new Color(0.5f, 0.9f, 0.5f), 2.5f, 0.4f);
            // Saatgutlager exterior tool hooks
            for (int i = -1; i <= 1; i += 2)
                Box("Saatgutlager Werkzeughaken", 10 + i * 4.88f, 1.5f, 5 + 2f, 0.12f, 0.12f, 0.4f, Steel);
        }

        private void Room(string name, float x, float z, Color wall, Color roof, string opensAfter = null)
        {
            Box(name + " Boden", x, 0.64f, z, 10, 0.15f, 10, wall);
            Box(name + " Rückwand", x, 2.24f, z + 4.9f, 10, 3.2f, 0.35f, wall);
            for (int i = -1; i <= 1; i += 2)
            {
                Box(name + " Seitenwand", x + i * 4.88f, 2.24f, z, 0.32f, 3.2f, 10, wall);
                Box(name + " Eingangspfeiler", x + i * 3.38f, 2.25f, z - 4.9f, 3.22f, 3.2f, 0.35f, wall);
            }
            Box(name + " Dach", x, 4.1f, z, 10.45f, 0.53f, 10.6f, roof);
            Box(name + " Türsturz", x, 3.74f, z - 5f, 3.4f, 0.45f, 0.54f, roof);
            if (opensAfter != null)
            {
                var door = Box(name + " Sperrtür", x, 1.99f, z - 4.9f, 3.58f, 2.78f, 0.32f, Brass);
                changes.Add(campaign => door.SetActive(!campaign.IsMissionComplete(opensAfter)));
            }

            // Interior decorative accents - baseboard trim along walls (not blocking entrance)
            for (int i = -1; i <= 1; i += 2)
            {
                // Baseboard on side walls
                Box(name + " Sockelleiste", x + i * 4.88f, 0.72f, z, 0.32f, 0.12f, 10, wall);
                // Chair rail on side walls
                Box(name + " Stuhlleiste", x + i * 4.88f, 1.45f, z, 0.32f, 0.08f, 10, wall);
            }
            // Baseboard on back wall
            Box(name + " Rückwand Sockel", x, 0.72f, z + 4.9f, 10, 0.12f, 0.35f, wall);
            // Chair rail on back wall
            Box(name + " Rückwand Stuhlleiste", x, 1.45f, z + 4.9f, 10, 0.08f, 0.35f, wall);
            // Crown molding under ceiling (interior)
            for (int i = -1; i <= 1; i += 2)
                Box(name + " Kranzleiste", x + i * 4.88f, 3.85f, z, 0.32f, 0.15f, 10.3f, roof);
            Box(name + " Rückwand Kranzleiste", x, 3.85f, z + 4.9f, 10.3f, 0.15f, 0.35f, roof);
        }

        private void Table(string title, float x, float z, Color color) =>
            Box(title, x, 1.18f, z, 2.7f, 0.88f, 1.1f, color);

        private void ShowAfter(GameObject item, string mission) =>
            changes.Add(campaign => item.SetActive(campaign.IsMissionComplete(mission)));

        private void TintAfter(GameObject item, string mission, Color before, Color after)
        {
            var renderer = item.GetComponent<Renderer>();
            changes.Add(campaign => renderer.material.color = campaign.IsMissionComplete(mission) ? after : before);
        }

        private GameObject Box(string name, float x, float y, float z, float w, float h, float l, Color color) =>
            Prop(PrimitiveType.Cube, name, x, y, z, w, h, l, color);

        private GameObject Cylinder(string name, float x, float y, float z, float w, float h, float l, Color color) =>
            Prop(PrimitiveType.Cylinder, name, x, y, z, w, h, l, color);

        private GameObject Prop(PrimitiveType type, string name, float x, float y, float z, float w, float h, float l, Color color)
        {
            var item = WorldGenerator.Primitive(type, name, center + new Vector3(x, y, z), new Vector3(w, h, l), color);
            item.transform.SetParent(root, true);
            return item;
        }

        private void AddPointLight(Vector3 position, Color color, float range, float intensity)
        {
            var lightObj = new GameObject("PointLight");
            lightObj.transform.position = position;
            lightObj.transform.SetParent(root, true);
            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
        }
    }
}
