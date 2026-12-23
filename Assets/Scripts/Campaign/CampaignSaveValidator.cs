using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Aetherfall.Core;

namespace Aetherfall.Campaign
{
    public static class CampaignSaveValidator
    {
        private sealed class DefenseRule
        {
            internal string MissionId;
            internal int Step;
            internal int MaxWaves;
        }

        private sealed class FieldworkRule
        {
            internal string MissionId;
            internal int Step;
        }

        private sealed class InvestigationRule
        {
            internal string MissionId;
            internal int Step;
            internal int FullMask;
        }

        private sealed class FreightRule
        {
            internal string MissionId;
            internal int Step;
        }

        private sealed class SettlementVisitRule
        {
            internal string[] Unlocks;
        }

        private sealed class Rules
        {
            internal CampaignCatalog Campaign;
            internal CampaignDialogues Dialogues;
            internal Dictionary<string, InvestigationRule> InvestigationRules;
            internal Dictionary<string, FieldworkRule> FieldworkRules;
            internal Dictionary<string, DefenseRule> DefenseRules;
            internal Dictionary<string, FreightRule> FreightRules;
            internal HashSet<string> SettlementIds;
            internal Dictionary<string, SettlementVisitRule> SettlementVisitRules;
            internal HashSet<string> FieldArchiveIds;
            internal HashSet<string> EnvironmentStoryIds;
            internal Dictionary<string, string> WorldLifeEventUnlocks;
            internal Dictionary<string, string> WorldLifeCoreUnlocks;
        }

        private static Rules cachedRules;

        public static bool IsValid(SaveData save)
        {
            if (save == null || save.missionProgress == null || save.storyDecisions == null ||
                save.investigationProgress == null || save.fieldworkProgress == null ||
                save.defenses == null || save.inspectedFreight == null || save.settlementVisits == null ||
                save.fieldArchiveIds == null || save.environmentStoryIds == null ||
                save.worldLifeEvents == null || save.worldLifeCorePurchases == null)
                return false;

            Rules rules = cachedRules ?? (cachedRules = LoadRules());
            var progress = new Dictionary<string, int>();
            foreach (MissionProgress entry in save.missionProgress)
            {
                if (entry == null || entry.id == null ||
                    !rules.Campaign.ById.TryGetValue(entry.id, out CampaignMission mission) ||
                    entry.completedSteps < 0 || entry.completedSteps > mission.Objectives.Count)
                    return false;
                if (!progress.TryGetValue(entry.id, out int recordedSteps) || entry.completedSteps > recordedSteps)
                    progress[entry.id] = entry.completedSteps;
            }

            foreach (KeyValuePair<string, int> entry in progress)
            {
                if (entry.Value == 0) continue;
                CampaignMission mission = rules.Campaign.ById[entry.Key];
                foreach (string prerequisite in mission.Prerequisites)
                    if (!progress.TryGetValue(prerequisite, out int steps) ||
                        steps < rules.Campaign.ById[prerequisite].Objectives.Count)
                        return false;
            }

            if (!string.IsNullOrEmpty(save.trackedMissionId) &&
                !rules.Campaign.ById.ContainsKey(save.trackedMissionId))
                return false;
            if (!string.IsNullOrEmpty(save.trackedSettlementId) &&
                !rules.SettlementIds.Contains(save.trackedSettlementId))
                return false;
            if (save.storyDecisions.Any(entry => entry == null || entry.id == null || entry.value == null ||
                !rules.Dialogues.RecognizesDecision(entry.id, entry.value)))
                return false;
            if (save.investigationProgress.Any(entry => entry == null ||
                entry.id == null ||
                !rules.InvestigationRules.TryGetValue(entry.id, out InvestigationRule rule) ||
                (entry.mask & ~rule.FullMask) != 0 ||
                rule.Step > 0 && (!progress.TryGetValue(rule.MissionId, out int completedSteps) ||
                    completedSteps < rule.Step)))
                return false;
            if (save.fieldworkProgress.Any(entry => entry == null ||
                entry.id == null ||
                !rules.FieldworkRules.TryGetValue(entry.id, out FieldworkRule rule) ||
                rule.Step > 0 && (!progress.TryGetValue(rule.MissionId, out int completedSteps) ||
                    completedSteps < rule.Step) ||
                entry.stage < 0 || entry.stage > 4))
                return false;
            if (save.defenses.Any(entry => entry == null ||
                entry.id == null ||
                !rules.DefenseRules.TryGetValue(entry.id, out DefenseRule rule) ||
                rule.Step > 0 && (!progress.TryGetValue(rule.MissionId, out int completedSteps) ||
                    completedSteps < rule.Step) ||
                entry.cleared < 0 || entry.cleared > rule.MaxWaves ||
                float.IsNaN(entry.seconds) || float.IsInfinity(entry.seconds) ||
                entry.seconds < 0f || entry.seconds > 8f))
                return false;
            if (save.inspectedFreight.Any(id => id == null ||
                !rules.FreightRules.TryGetValue(id, out FreightRule rule) ||
                rule.Step > 0 && (!progress.TryGetValue(rule.MissionId, out int completedSteps) ||
                    completedSteps < rule.Step)) ||
                save.settlementVisits.Any(id => id == null ||
                    !rules.SettlementVisitRules.TryGetValue(id, out SettlementVisitRule rule) ||
                    rule.Unlocks.Any(unlock => !progress.TryGetValue(unlock, out int steps) ||
                        steps < rules.Campaign.ById[unlock].Objectives.Count)) ||
                save.fieldArchiveIds.Any(id => !rules.FieldArchiveIds.Contains(id)) ||
                save.environmentStoryIds.Any(id => !rules.EnvironmentStoryIds.Contains(id)) ||
                save.worldLifeEvents.Any(entry => entry == null || entry.id == null ||
                    !rules.WorldLifeEventUnlocks.TryGetValue(entry.id, out string unlock) ||
                    entry.stage < 1 || entry.stage > 2 ||
                    !progress.TryGetValue(unlock, out int completedSteps) ||
                    completedSteps < rules.Campaign.ById[unlock].Objectives.Count) ||
                save.worldLifeCorePurchases.Any(id => id == null ||
                    !rules.WorldLifeCoreUnlocks.TryGetValue(id, out string unlock) ||
                    !progress.TryGetValue(unlock, out int completedSteps) ||
                    completedSteps < rules.Campaign.ById[unlock].Objectives.Count))
                return false;

            bool allMainMissionsComplete = rules.Campaign.Missions
                .Where(mission => mission.IsMain)
                .All(mission => progress.TryGetValue(mission.Id, out int steps) && steps >= mission.Objectives.Count);
            return !save.campaignCompleted || allMainMissionsComplete;
        }

        private static Rules LoadRules()
        {
            CampaignCatalog campaign = CampaignCatalog.Load();
            CampaignDialogues dialogues = CampaignDialogues.Load(campaign);
            InvestigationCatalog investigations = InvestigationCatalog.Load(campaign);
            var fieldwork = MissionFieldwork.Load(campaign);
            var settlements = SettlementCatalog.Load(campaign, dialogues);
            WorldAtlas atlas = WorldAtlas.Load(campaign);
            var residents = SettlementLife.Load(campaign, settlements);
            var journeys = CivilianTraffic.Load(campaign, atlas);
            var services = WorldLifeServices.Load(residents, journeys);

            var result = new Rules
            {
                Campaign = campaign,
                Dialogues = dialogues,
                InvestigationRules = new Dictionary<string, InvestigationRule>(),
                FieldworkRules = new Dictionary<string, FieldworkRule>(),
                DefenseRules = new Dictionary<string, DefenseRule>(),
                FreightRules = new Dictionary<string, FreightRule>(),
                SettlementIds = new HashSet<string>(settlements.Select(site => site.Id)),
                SettlementVisitRules = settlements.SelectMany(site => site.Visits.Select(visit => new
                {
                    visit.Id,
                    Rule = new SettlementVisitRule { Unlocks = new[] { site.Unlock, visit.Unlock } },
                })).ToDictionary(entry => entry.Id, entry => entry.Rule),
                FieldArchiveIds = new HashSet<string>(FieldArchiveWorld.Load().Select(entry => entry.Id)),
                EnvironmentStoryIds = new HashSet<string>(EnvironmentStoryWorld.Load(campaign)
                    .Select(story => story.Id)),
                WorldLifeEventUnlocks = services.Incidents.ToDictionary(
                    incident => incident.Journey.Id, incident => incident.Journey.Unlock),
                WorldLifeCoreUnlocks = services.Traders.ToDictionary(
                    trader => trader.Resident.Id, trader => trader.Resident.Unlock),
            };

            foreach (var entry in fieldwork)
            {
                string key = entry.Key.Item1 + "/" + (entry.Key.Item2 + 1).ToString(CultureInfo.InvariantCulture);
                result.FieldworkRules.Add(key, new FieldworkRule
                {
                    MissionId = entry.Key.Item1,
                    Step = entry.Key.Item2,
                });
            }

            foreach (CampaignMission mission in campaign.Missions)
                for (int step = 0; step < mission.Objectives.Count; step++)
                {
                    string key = mission.Id + "/" + step;
                    InvestigationCase investigation = investigations.Get(mission.Id, step);
                    if (investigation != null)
                        result.InvestigationRules.Add(investigation.Key, new InvestigationRule
                        {
                            MissionId = mission.Id,
                            Step = step,
                            FullMask = investigation.FullMask,
                        });
                    if (mission.Objectives[step].Kind == ObjectiveKind.Kinetic)
                        result.FreightRules.Add(key, new FreightRule
                        {
                            MissionId = mission.Id,
                            Step = step,
                        });
                    if (mission.Objectives[step].Kind == ObjectiveKind.Defense)
                        result.DefenseRules.Add(key, new DefenseRule
                        {
                            MissionId = mission.Id,
                            Step = step,
                            MaxWaves = mission.IsMain ? 2 + (mission.Chapter >= 3 ? 1 : 0) : 1,
                        });
                }
            return result;
        }
    }
}