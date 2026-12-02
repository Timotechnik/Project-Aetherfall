#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal static class CheckCampaignContent
    {
        [MenuItem("Aetherfall/2. Kampagnendaten prüfen")]
        private static void Run()
        {
            var campaign = CampaignCatalog.Load();
            var dialogues = CampaignDialogues.Load(campaign);
            var atlas = WorldAtlas.Load(campaign);
            var fieldArchives = FieldArchiveWorld.Load();
            var environment = EnvironmentStoryWorld.Load(campaign);
            var corridors = RegionalCorridorWorld.Load(atlas);
            var fieldwork = MissionFieldwork.Load(campaign);
            if (campaign.Missions.Any(m => m.Objectives.Select((o,i) => new { o,i }).Any(s => s.o.Kind == ObjectiveKind.Talk && dialogues.Get(m.Id,s.i) == null)))
                throw new System.FormatException("Gesprächsziel ohne Dialogszene.");
            InvestigationCatalog.Load(campaign);
            var places = SettlementCatalog.Load(campaign, dialogues);
            var residents=SettlementLife.Load(campaign,places);
            var journeys=CivilianTraffic.Load(campaign,atlas);
            var services=WorldLifeServices.Load(residents,journeys);
            int steps = campaign.Missions.Sum(mission => mission.Objectives.Count);
            int hours = campaign.Missions.Sum(mission => mission.BudgetMinutes) / 60;
            Debug.Log($"Aetherfall: {campaign.Missions.Count} Missionen, {steps} Teilziele, " +
                $"{places.Count} Siedlungen, {atlas.Places.Count} Atlasorte, {atlas.Routes.Count} Wege, {fieldArchives.Count} Feldarchive, {environment.Count} Umweltgeschichten, {corridors.Count} Landschaftskorridore, {fieldwork.Count} Missionsvertiefungen, {residents.Count} Bewohner, {journeys.Count} zivile Reiseprofile, {services.Traders.Count} Versorgungsstellen, {services.Incidents.Count} Hilfeereignisse. Zielumfang {hours} Stunden. Inhaltsprüfung ohne Export.");
        }
    }
}
#endif
