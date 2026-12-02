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
            InvestigationCatalog.Load(campaign);
            var places = SettlementCatalog.Load(campaign, dialogues);
            int steps = campaign.Missions.Sum(mission => mission.Objectives.Count);
            int hours = campaign.Missions.Sum(mission => mission.BudgetMinutes) / 60;
            Debug.Log($"Aetherfall: {campaign.Missions.Count} Missionen, {steps} Teilziele, " +
                $"{places.Count} Siedlungen. Zielumfang {hours} Stunden. Inhaltsprüfung ohne Export.");
        }
    }
}
#endif
