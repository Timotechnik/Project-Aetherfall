using System;
using System.Collections.Generic;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class SettlementRoomLight : MonoBehaviour
    {
        private Light fixture;
        private float nextCheck;
        private void Awake(){fixture=GetComponent<Light>();}
        private void Update()
        {
            if(Time.unscaledTime<nextCheck)return;
            nextCheck=Time.unscaledTime+.3f;
            var player=Aetherfall.Player.PlayerController.Instance;
            if(fixture)fixture.enabled=player&&(player.transform.position-transform.position).sqrMagnitude<225f;
        }
    }

    internal sealed class SettlementArchitecture
    {
        private static readonly Color Steel = new Color(0.35f, 0.39f, 0.41f);
        private static readonly Color Brass = new Color(0.58f, 0.44f, 0.23f);
        private static readonly Color Sea = new Color(0.23f, 0.51f, 0.58f);
        private static readonly Color Green = new Color(0.27f, 0.63f, 0.38f);
        private static readonly Color Clay = new Color(0.37f, 0.29f, 0.21f);
        private static readonly Color Violet = new Color(0.46f, 0.35f, 0.58f);
        private static readonly Color Pale = new Color(0.54f, 0.67f, 0.73f);
        private static readonly Color Glass = new Color(.30f,.55f,.72f,.24f);
        private readonly Transform root;
        private readonly Vector3 center;
        private readonly List<Action<CampaignDirector>> changes = new List<Action<CampaignDirector>>();
        private bool nonBlockingDetails;
        internal Transform Root => root;
        internal Collider CourtyardFloor { get; }

        internal SettlementArchitecture(SettlementDefinition town, Transform parent)
        {
            center = new Vector3(town.Center.x, 0f, town.Center.z);
            root = new GameObject(town.Name).transform;
            root.SetParent(parent, false);

            CourtyardFloor=Box("Zentraler Hof", 0, 0.49f, 0, 41, 0.14f, 34, Steel).GetComponent<Collider>();
            Box("Hofdurchgang", 0, 0.57f, -3, 5, 0.08f, 37, Pale);
            CourtyardDetails(town.Chapter);
            switch (town.Chapter)
            {
                case 1: Harbor(); break;
                case 2: Crystal(); break;
                case 3: Factory(); break;
                case 4: UpperCity(); break;
                case 5: Garden(); break;
            }
        }

        private void CourtyardDetails(int chapter)
        {
            Color accent=chapter==1?Sea:chapter==2?Violet:chapter==3?Brass:chapter==4?Pale:Green;
            void Detail(string name,float x,float y,float z,float w,float h,float l,Color color)
            {
                Box(name,x,y,z,w,h,l,color).GetComponent<Collider>().enabled=false;
            }
            // Flush markings and paving joints preserve all resident and player routes.
            for(int i=0;i<8;i++)
            {
                float z=-15f+i*4f;
                Detail("Hof Pflasterfuge",0,.565f,z,40f,.008f,.035f,Steel*.62f);
                for(int side=-1;side<=1;side+=2)
                    Detail("Hof Wegmarkierung",side*2.35f,.614f,z,.10f,.008f,1.3f,accent);
            }
            for(int side=-1;side<=1;side+=2)
            {
                Detail("Hof Randstreifen",side*19.7f,.566f,0,.24f,.008f,32f,accent);
                for(int i=0;i<4;i++)
                {
                    float z=-12f+i*8f;
                    Detail("Hof Entwässerung",side*18.9f,.568f,z,.55f,.012f,1.1f,Steel*.55f);
                    for(int slat=0;slat<4;slat++)
                        Detail("Hof Gittersteg",side*18.9f,.579f,z-.39f+slat*.26f,.50f,.012f,.045f,Steel);
                }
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
            WallRack("Verteilerhaus Ersatzventile", -10, 5, Sea, Brass);
            WallRack("Fensterhaus Rettungsausrüstung", 10, 5, Steel, Pale);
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
                WorldVisuals.SetColor(clinic, !restored ? Steel : first == "station" ? Green : Sea);
                WorldVisuals.SetColor(well, !restored ? Steel : first == "brunnen" ? Green : Sea);
            });
            var signal = Box("Nachtsignal am Fensterhaus", 10, 4.77f, 2.8f, 2.9f, 0.32f, 0.35f, Brass);
            TintAfter(signal, "N11", Brass, Sea);

            nonBlockingDetails = true;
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
            nonBlockingDetails = false;
        }

        private void Crystal()
        {
            Room("Lesefenster", -10, 5, Violet, Steel, "N17");
            Room("Ladehalle", 10, 5, Steel, Violet);
            WallRack("Lesefenster Probenregister", -10, 5, Violet, Pale);
            WallRack("Ladehalle Lastwerkzeug", 10, 5, Steel, Brass);
            Table("Offene Lesefassung", -9.5f, 6.4f, Pale);
            for (int i = 0; i < 4; i++)
                Cylinder("Probenständer", -13f + i * 2f, 1.13f, 8.6f, 0.42f, 0.48f, 0.42f, i % 2 == 0 ? Sea : Violet);
            Box("Windenbrücke", 0, 4.75f, 10, 10f, 0.6f, 2.9f, Steel);
            for (int i = -1; i <= 1; i += 2)
                Box("Windenpfeiler", 4.55f * i, 2.7f, 10, 0.65f, 4.3f, 0.8f, Steel);
            Cylinder("Leer gehaltener Seilkorb", 0, 1.26f, 10.1f, 2.4f, 0.56f, 2.4f, Brass);
            var cart = Box("Rückgabe der Pflegebatterie", 12.8f, 1.12f, 7.5f, 1.7f, 0.75f, 1.2f, Pale);
            ShowAfter(cart, "N20");

            nonBlockingDetails = true;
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
            nonBlockingDetails = false;
        }

        private void Factory()
        {
            Room("Wärmeraum", -10, 5, Clay, Brass, "N30");
            Room("Leitstand der Schicht", 10, 5, Steel, Clay);
            WallRack("Wärmeraum Filterreserve", -10, 5, Clay, Pale);
            WallRack("Leitstand Messgeräte", 10, 5, Steel, Brass);
            Box("Heizbank West", -13, 0.9f, 6.8f, 0.7f, 0.64f, 4f, Clay);
            Box("Heizbank Ost", -7.2f, 0.9f, 6.8f, 0.7f, 0.64f, 4f, Clay);
            Table("Leitungsplan", 11.6f, 7f, Brass);
            var civil = Box("Wärmerücklauf", 0, 2.95f, 12.5f, 18, 0.55f, 0.56f, Steel);
            var old = Box("Stillgelegter Direktionskreis", 0, 3.65f, 12.5f, 18, 0.48f, 0.48f, Brass);
            TintAfter(civil, "H16", Steel, Green);
            TintAfter(old, "H16", Brass, Steel);
            var light = Cylinder("Wärmeraumlampe", -10, 3.35f, 5, 1f, 0.24f, 1f, Steel);
            TintAfter(light, "N30", Steel, Brass);

            nonBlockingDetails = true;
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
            nonBlockingDetails = false;
        }

        private void UpperCity()
        {
            Room("Anhörung am Fenster", -10, 5, Pale, Sea, "H23");
            Room("Wohnstromwarte", 10, 5, Sea, Pale);
            WallRack("Anhörung Aktenfächer", -10, 5, Pale, Clay);
            WallRack("Wohnstromwarte Sicherungen", 10, 5, Sea, Brass);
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

            nonBlockingDetails = true;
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
            nonBlockingDetails = false;
        }

        private void Garden()
        {
            Room("Lesebank", -10, 5, Steel, Green, "H30");
            Room("Saatgutlager", 10, 5, Clay, Pale, "N55");
            WallRack("Lesebank Archivfächer", -10, 5, Steel, Pale);
            WallRack("Saatgutlager Pflanzbehälter", 10, 5, Clay, Green);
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

            nonBlockingDetails = true;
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
            nonBlockingDetails = false;
        }

        private void Room(string name, float x, float z, Color wall, Color roof, string opensAfter = null)
        {
            Box(name + " Boden", x, 0.64f, z, 10, 0.15f, 10, wall);
            WindowedRearWall(name,x,z,wall);
            for (int i = -1; i <= 1; i += 2)
            {
                Box(name + " Seitenwand", x + i * 4.88f, 2.24f, z, 0.32f, 3.2f, 10, wall);
                Box(name + " Eingangspfeiler", x + i * 3.38f, 2.25f, z - 4.9f, 3.22f, 3.2f, 0.35f, wall);
            }
            if(name=="Fensterhaus")PitchedReferenceRoof(name,x,z,roof);
            else Box(name+" Dach",x,4.1f,z,10.45f,.53f,10.6f,roof);
            Box(name + " Türsturz", x, 3.74f, z - 5f, 3.4f, 0.45f, 0.54f, roof);
            // Wall-mounted fittings leave the entrance and central walking lane clear.
            for (int side = -1; side <= 1; side += 2)
            {
                Box(name + " Sockelleiste", x + side * 4.65f, 0.83f, z, 0.12f, 0.23f, 9.3f, roof);
                Box(name + " Kabelkanal", x + side * 4.65f, 3.38f, z, 0.18f, 0.16f, 9.3f, Steel);
                Box(name + " Deckenleuchte", x + side * 2.8f, 3.78f, z - 1.8f, 1.8f, 0.12f, 0.32f, Pale);
                Box(name + " Deckenleuchte hinten", x + side * 2.8f, 3.78f, z + 2.1f, 1.8f, 0.12f, 0.32f, Pale);
                Box(name + " Türrahmen", x + side * 1.85f, 2.13f, z - 5.13f, 0.14f, 2.9f, 0.14f, roof);
            }
            Box(name + " Rückwand-Kabelkanal", x, 3.38f, z + 4.65f, 9.3f, 0.16f, 0.18f, Steel);
            Box(name + " Türschildträger", x, 3.55f, z - 5.31f, 2.2f, 0.22f, 0.12f, roof);
            // Decorative facade details remain outside the physical room envelope.
            GameObject Trim(string label,float dx,float y,float dz,float w,float h,float l,Color color)
            {
                GameObject item=Box(name+" "+label,x+dx,y,z+dz,w,h,l,color);
                item.GetComponent<Collider>().enabled=false;
                return item;
            }
            for(int side=-1;side<=1;side+=2)
            {
                Trim("Fassadensockel",side*5.04f,.88f,0,.14f,.38f,10.2f,roof);
                Trim("Dachkante",side*5.18f,4.35f,0,.18f,.32f,10.7f,roof);
                for(int bay=-1;bay<=1;bay++)
                {
                    Trim("Fassadenstrebe",side*5.08f,2.4f,bay*3.1f,.19f,2.9f,.24f,roof);
                    Trim("Wartungspaneel",side*5.08f,2.2f,bay*3.1f+1.1f,.13f,.85f,1.35f,Steel);
                }
                Trim("Eingangsblende",side*3.4f,2.55f,-5.13f,2.5f,.85f,.12f,roof);
                Trim("Eingangsleuchte",side*2.15f,3.35f,-5.22f,.28f,.45f,.22f,Pale);
            }
            Trim("Dachabschluss",0,4.35f,-5.22f,10.6f,.32f,.18f,roof);
            Trim("Dachabschluss hinten",0,4.35f,5.22f,10.6f,.32f,.18f,roof);
            for(int bay=-2;bay<=2;bay++)
            {
                float windowX=bay*1.9f;
                GameObject pane=Trim("Rückfenster Glas",windowX,2.30f,4.92f,1.52f,2.14f,.035f,Glass);
                Renderer paneRenderer=pane.GetComponent<Renderer>();
                if(WorldVisuals.WindowGlassMaterial)
                {
                    paneRenderer.sharedMaterial=WorldVisuals.WindowGlassMaterial;
                    paneRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                WorldVisuals.SetColor(paneRenderer,Glass);
                Color frame=Color.Lerp(roof,Pale,.28f);
                Trim("Rückfensterrahmen links",windowX-.82f,2.30f,5.16f,.12f,2.30f,.14f,frame);
                Trim("Rückfensterrahmen rechts",windowX+.82f,2.30f,5.16f,.12f,2.30f,.14f,frame);
                Trim("Rückfenster Sturz",windowX,3.45f,5.16f,1.78f,.16f,.14f,frame);
                Trim("Rückfenster Sohlbank",windowX,1.15f,5.17f,1.92f,.16f,.22f,roof);
                Trim("Rückfenster Mittelstrebe",windowX,2.30f,5.17f,.065f,2.08f,.15f,frame);
                Trim("Rückfenster Quersprosse",windowX,2.30f,5.17f,1.50f,.065f,.15f,frame);
            }
            // Window openings retain the original solid collision envelope.
            for(int bay=-2;bay<=2;bay++)
            {
                var barrier=new GameObject(name+" Fenster Sicherheitskollision");
                barrier.transform.SetParent(root,false);
                barrier.transform.position=center+new Vector3(x+bay*1.9f,2.30f,z+4.9f);
                barrier.AddComponent<BoxCollider>().size=new Vector3(1.52f,2.14f,.12f);
            }
            // Raised roof seams, facade panel joints and rainwater fittings.
            bool pitched=name=="Fensterhaus";
            for(int side=-1;side<=1;side+=2)
            {
                for(int course=0;course<8;course++)
                {
                    float y=1.08f+course*.34f;
                    Trim("Fassadenfuge",side*5.045f,y,0,.018f,.018f,9.7f,wall*.68f);
                    for(int panel=0;panel<9;panel++)
                    {
                        float dz=-4.5f+panel*1.08f+(course%2)*.24f;
                        if(dz<4.8f)Trim("Stoßfuge",side*5.048f,y+.17f,dz,.018f,.32f,.016f,wall*.73f);
                    }
                }
                Trim("Regenfallrohr",side*5.22f,2.48f,4.65f,.14f,3.35f,.14f,Steel);
                for(int clamp=0;clamp<4;clamp++)
                    Trim("Rohrschelle",side*5.22f,1.05f+clamp*.86f,4.65f,.19f,.065f,.19f,roof);
                for(int seam=0;seam<15;seam++)
                {
                    float dz=-4.9f+seam*.70f;
                    float roofY=pitched?4.02f+1.06f*.5f:4.39f;
                    var rib=Trim("Dachfalz",side*2.65f,roofY+.025f,dz,5.25f,.055f,.045f,roof*.82f);
                    if(pitched)rib.transform.rotation=Quaternion.Euler(0,0,-side*Mathf.Atan2(1.06f,5.4f)*Mathf.Rad2Deg);
                }
            }
            // Shallow interior wall fittings leave floor space and quest interactions intact.
            for(int side=-1;side<=1;side+=2)
            {
                Trim("Innenwandrahmen",side*4.68f,2.1f,-1.1f,.12f,1.35f,2.1f,roof);
                Trim("Bedienfeld",side*4.59f,2.1f,-1.1f,.08f,1.08f,1.8f,Steel);
                for(int button=0;button<3;button++)
                    Trim("Kontrollanzeige",side*4.53f,2.3f,-1.65f+button*.55f,.06f,.18f,.28f,button==0?Green:Pale);
                Trim("Lüftungsgitter",side*4.65f,3.05f,2.9f,.12f,.45f,1.45f,Steel);
                for(int slat=0;slat<4;slat++)
                    Trim("Lüftungslamelle",side*4.57f,2.9f+slat*.1f,2.9f,.06f,.035f,1.35f,roof);
            }
            // Regional wall finishes, utility access and room identity without blocking navigation.
            for(int side=-1;side<=1;side+=2)
            {
                Trim("Innenwandverkleidung",side*4.68f,1.28f,1.6f,.08f,.65f,5.1f,Color.Lerp(wall,roof,.35f));
                Trim("Wartungsklappe",side*4.58f,1.35f,2.4f,.08f,.48f,.65f,Steel);
                Trim("Klappengriff",side*4.51f,1.35f,2.4f,.06f,.06f,.24f,roof);
                Trim("Deckenleuchtenfassung",side*2.8f,3.83f,-1.8f,1.95f,.08f,.42f,Steel);
                Trim("Deckenleuchtenfassung hinten",side*2.8f,3.83f,2.1f,1.95f,.08f,.42f,Steel);
            }
            Trim("Eingangsschwelle",0,.722f,-4.8f,3.25f,.015f,.45f,roof);
            Trim("Rückwandabschluss",0,1.05f,4.68f,9.3f,.14f,.10f,roof);
            // One shadowless interior light per existing room, enabled only nearby.
            var lamp=new GameObject(name+" Innenbeleuchtung");
            lamp.transform.SetParent(root,false);
            lamp.transform.position=center+new Vector3(x,3.55f,z);
            var light=lamp.AddComponent<Light>();
            light.type=LightType.Point;light.color=Color.Lerp(Pale,Color.white,.65f);
            light.range=8f;light.intensity=.85f;light.shadows=LightShadows.None;
            light.enabled=false;
            lamp.AddComponent<SettlementRoomLight>();
            // Room identity and low-cost baked-looking fixtures; no new collision.
            bool previousDetails=nonBlockingDetails;
            nonBlockingDetails=true;
            try
            {
                GameObject plaque=Box(name+" Beschriftungsplatte",x+3.15f,3.25f,z-5.02f,2.5f,.46f,.08f,
                    new Color(.12f,.18f,.20f));
                WorldVisuals.ApplySurface(plaque.GetComponent<Renderer>(),WorldVisuals.Surface.Facade);
                WorldVisuals.SetColor(plaque.GetComponent<Renderer>(),new Color(.12f,.18f,.20f));
            }
            finally{nonBlockingDetails=previousDetails;}
            var sign=new GameObject(name+" Beschriftung");
            sign.transform.SetParent(root,false);
            sign.transform.position=center+new Vector3(x+3.15f,3.25f,z-5.09f);
            sign.transform.rotation=Quaternion.LookRotation(Vector3.back,Vector3.up);
            var lettering=sign.AddComponent<TextMesh>();
            lettering.text=name;lettering.anchor=TextAnchor.MiddleCenter;lettering.alignment=TextAlignment.Center;
            lettering.characterSize=.095f;lettering.fontSize=48;lettering.color=Pale;
            var signRenderer=sign.GetComponent<Renderer>();
            Material signMaterial=WorldVisuals.WorldSignMaterial(lettering.font);
            if(signRenderer&&signMaterial)
            {
                signRenderer.sharedMaterial=signMaterial;
                signRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            for(int i=-2;i<=2;i++)
            {
                Trim("Bodenfuge",i*1.8f,.721f,0,.025f,.012f,9.3f,roof*.65f);
                Trim("Deckenstrebe",i*1.8f,3.79f,0,.14f,.12f,9.2f,Steel);
            }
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
            if(name!="Fensterhaus")Box(name+" Rückwand Stuhlleiste",x,1.45f,z+4.9f,10f,.08f,.35f,wall);
            // Crown molding under ceiling (interior)
            for (int i = -1; i <= 1; i += 2)
                Box(name + " Kranzleiste", x + i * 4.88f, 3.85f, z, 0.32f, 0.15f, 10.3f, roof);
            Box(name + " Rückwand Kranzleiste", x, 3.85f, z + 4.9f, 10.3f, 0.15f, 0.35f, roof);
        }

        private void WindowedRearWall(string name,float x,float z,Color wall)
        {
            const float leftBound=-5f,rightBound=5f,bottom=.64f,top=3.84f;
            const float halfWindow=.76f,windowBottom=1.23f,windowTop=3.37f;
            float cursor=leftBound;
            for(int bay=-2;bay<=2;bay++)
            {
                float windowX=bay*1.9f,left=windowX-halfWindow,right=windowX+halfWindow;
                if(left>cursor)
                    Box(name+" Rückwand Pfeiler",x+(cursor+left)*.5f,2.24f,z+4.9f,left-cursor,3.2f,.35f,wall);
                Box(name+" Rückwand Brüstung",x+windowX,(bottom+windowBottom)*.5f,z+4.9f,
                    halfWindow*2f,windowBottom-bottom,.35f,wall);
                Box(name+" Rückwand Sturz",x+windowX,(windowTop+top)*.5f,z+4.9f,
                    halfWindow*2f,top-windowTop,.35f,wall);
                cursor=right;
            }
            if(cursor<rightBound)
                Box(name+" Rückwand Pfeiler",x+(cursor+rightBound)*.5f,2.24f,z+4.9f,
                    rightBound-cursor,3.2f,.35f,wall);

            bool previousDetails=nonBlockingDetails;
            nonBlockingDetails=true;
            try
            {
                for(int bay=-2;bay<=2;bay++)
                {
                    float windowX=bay*1.9f;
                    Color reveal=Color.Lerp(wall,Pale,.22f);
                    Box(name+" Fensterlaibung links",x+windowX-halfWindow+.045f,
                        (windowBottom+windowTop)*.5f,z+4.9f,.09f,windowTop-windowBottom,.35f,reveal);
                    Box(name+" Fensterlaibung rechts",x+windowX+halfWindow-.045f,
                        (windowBottom+windowTop)*.5f,z+4.9f,.09f,windowTop-windowBottom,.35f,reveal);
                    Box(name+" Fensterlaibung oben",x+windowX,windowTop-.04f,z+4.9f,
                        halfWindow*2f-.12f,.08f,.35f,reveal);
                    Box(name+" Fensterlaibung unten",x+windowX,windowBottom+.04f,z+4.9f,
                        halfWindow*2f-.12f,.08f,.35f,reveal);
                }
            }
            finally{nonBlockingDetails=previousDetails;}
        }

        private void PitchedReferenceRoof(string name,float x,float z,Color color)
        {
            const float halfWidth=5.4f,halfLength=5.5f,eave=4.02f,ridge=5.08f,thickness=.24f;
            Vector3 lf=new Vector3(-halfWidth,eave,-halfLength),rf=new Vector3(halfWidth,eave,-halfLength);
            Vector3 lb=new Vector3(-halfWidth,eave,halfLength),rb=new Vector3(halfWidth,eave,halfLength);
            Vector3 cf=new Vector3(0f,ridge,-halfLength),cb=new Vector3(0f,ridge,halfLength);
            Vector3 lfb=lf+Vector3.down*thickness,rfb=rf+Vector3.down*thickness;
            Vector3 lbb=lb+Vector3.down*thickness,rbb=rb+Vector3.down*thickness;
            Vector3 cfb=cf+Vector3.down*thickness,cbb=cb+Vector3.down*thickness;
            var vertices=new List<Vector3>(48);
            var triangles=new List<int>(72);
            AddQuad(vertices,triangles,lf,lb,cf,cb,false);
            AddQuad(vertices,triangles,cf,cb,rf,rb,false);
            AddQuad(vertices,triangles,lfb,cfb,lbb,cbb,false);
            AddQuad(vertices,triangles,cfb,cbb,rfb,rbb,true);
            AddQuad(vertices,triangles,lf,lb,lfb,lbb,true);
            AddQuad(vertices,triangles,rf,rb,rfb,rbb,false);
            AddQuad(vertices,triangles,cf,cb,cfb,cbb,true);
            AddQuad(vertices,triangles,lf,cf,lfb,cfb,false);
            AddQuad(vertices,triangles,cf,rf,cfb,rfb,false);
            AddQuad(vertices,triangles,lb,lbb,cb,cbb,false);
            AddQuad(vertices,triangles,cb,cbb,rb,rbb,false);
            AddTriangle(vertices,triangles,lf,cf,rf);
            AddTriangle(vertices,triangles,lb,rb,cb);
            var uv=new Vector2[vertices.Count];
            for(int i=0;i<vertices.Count;i++)uv[i]=new Vector2(vertices[i].x/3f,vertices[i].z/3f);
            var mesh=new Mesh{name="Pitched reference roof: "+name};
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var roofObject=new GameObject(name+" Geneigtes Dach");
            roofObject.transform.SetParent(root,false);
            roofObject.transform.localPosition=center+new Vector3(x,0f,z);
            roofObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=roofObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=WorldVisuals.SplineSurfaceBase;
            WorldVisuals.ApplySurface(renderer,WorldVisuals.Surface.Metal);
            WorldVisuals.SetColor(renderer,color);
            roofObject.AddComponent<MeshCollider>().sharedMesh=mesh;

            bool previousDetails=nonBlockingDetails;
            nonBlockingDetails=true;
            try
            {
                Box(name+" Dachrinne links",x-halfWidth-.08f,eave-.02f,z,.16f,.12f,halfLength*2f+.25f,Steel);
                Box(name+" Dachrinne rechts",x+halfWidth+.08f,eave-.02f,z,.16f,.12f,halfLength*2f+.25f,Steel);
                Box(name+" Firstabdeckung",x,ridge+.03f,z,.20f,.12f,halfLength*2f+.2f,Steel);
            }
            finally{nonBlockingDetails=previousDetails;}
        }

        private static void AddQuad(List<Vector3> vertices,List<int> triangles,
            Vector3 a,Vector3 b,Vector3 c,Vector3 d,bool reverse)
        {
            int start=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);vertices.Add(d);
            if(reverse)
            {
                triangles.Add(start);triangles.Add(start+2);triangles.Add(start+1);
                triangles.Add(start+2);triangles.Add(start+3);triangles.Add(start+1);
            }
            else
            {
                triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);
                triangles.Add(start+2);triangles.Add(start+1);triangles.Add(start+3);
            }
        }

        private static void AddTriangle(List<Vector3> vertices,List<int> triangles,Vector3 a,Vector3 b,Vector3 c)
        {
            int start=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);
            triangles.Add(start);triangles.Add(start+1);triangles.Add(start+2);
        }

        // Shallow decorative racks at the rear wall; no new collision or mission gates.
        private void WallRack(string name, float x, float z, Color frame, Color contents)
        {
            void Detail(string label, float dx, float y, float dz, float w, float h, float l, Color color)
            {
                var item = Box(name + " " + label, x + dx, y, z + dz, w, h, l, color);
                item.GetComponent<Collider>().enabled = false;
            }
            for (int side = -1; side <= 1; side += 2)
                Detail("Stütze", side * 1.45f, 2.45f, 4.55f, 0.12f, 1.4f, 0.25f, frame);
            for (int row = 0; row < 2; row++)
            {
                float y = 2.02f + row * 0.65f;
                Detail("Fachboden", 0, y, 4.55f, 3f, 0.09f, 0.35f, frame);
                for (int slot = 0; slot < 4; slot++)
                    Detail("Behälter", -1.05f + slot * 0.7f, y + 0.21f, 4.55f,
                        0.48f, 0.32f, 0.25f, slot % 2 == 0 ? contents : frame);
            }
        }

        private void Table(string title, float x, float z, Color color)
        {
            Box(title, x, 1.18f, z, 2.7f, 0.88f, 1.1f, color);
            Box(title+" Arbeitsplatte",x,1.65f,z,2.76f,.06f,1.16f,color*.85f).GetComponent<Collider>().enabled=false;
            Box(title+" Dokumentenauflage",x-.55f,1.69f,z,.65f,.025f,.46f,Pale).GetComponent<Collider>().enabled=false;
            Box(title+" Bedienleiste",x+.75f,1.70f,z+.22f,.55f,.06f,.16f,Steel).GetComponent<Collider>().enabled=false;
        }

        private void ShowAfter(GameObject item, string mission) =>
            changes.Add(campaign => item.SetActive(campaign.IsMissionComplete(mission)));

        private void TintAfter(GameObject item, string mission, Color before, Color after)
        {
            var renderer = item.GetComponent<Renderer>();
            changes.Add(campaign => WorldVisuals.SetColor(renderer, campaign.IsMissionComplete(mission) ? after : before));
        }

        private GameObject Box(string name, float x, float y, float z, float w, float h, float l, Color color) =>
            Prop(PrimitiveType.Cube, name, x, y, z, w, h, l, color);

        private GameObject Cylinder(string name, float x, float y, float z, float w, float h, float l, Color color) =>
            Prop(PrimitiveType.Cylinder, name, x, y, z, w, h, l, color);

        private GameObject Prop(PrimitiveType type, string name, float x, float y, float z, float w, float h, float l, Color color)
        {
            var item = WorldGenerator.Primitive(type, name, center + new Vector3(x, y, z), new Vector3(w, h, l), color);
            if(!name.Contains("Setzling")&&!name.Contains("Anzeige")&&!name.Contains("Leuchte"))
            {
                bool facade=name.Contains("Seitenwand")||name.Contains("Rückwand")||
                    name.Contains("Eingangspfeiler")||name.Contains("Fensterlaibung");
                var surface=facade?WorldVisuals.Surface.Facade:name.EndsWith("Boden")||name.Contains("Hof")?
                    WorldVisuals.Surface.Concrete:name.Contains("Bank")||name.Contains("Tisch")?
                    WorldVisuals.Surface.Wood:name.Contains("Beet")?WorldVisuals.Surface.Soil:WorldVisuals.Surface.Metal;
                WorldVisuals.ApplySurface(item.GetComponent<Renderer>(),surface);
            }
            item.transform.SetParent(root, true);
            if (nonBlockingDetails)
            {
                var collider = item.GetComponent<Collider>();
                if (collider) collider.enabled = false;
            }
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
            light.enabled = false;
            lightObj.AddComponent<SettlementRoomLight>();
        }
    }
}