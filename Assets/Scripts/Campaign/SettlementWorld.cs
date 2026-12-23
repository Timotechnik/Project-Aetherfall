using System.Collections.Generic;
using System.Linq;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.UI;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class SettlementWorld : MonoBehaviour
    {
        private sealed class SceneVisit
        {
            internal SettlementDefinition Site;
            internal SettlementVisit Visit;
            internal Vector3 Position;
            internal Transform Actor;
        }

        internal static SettlementWorld Instance { get; private set; }
        internal IReadOnlyList<SettlementDefinition> Sites { get; private set; }
        internal string NearbyPrompt { get; private set; }
        private SaveData Save => GameManager.Instance.CurrentSave;
        private CampaignDirector director;
        private readonly List<SettlementArchitecture> buildings = new List<SettlementArchitecture>();
        private readonly List<SceneVisit> visits = new List<SceneVisit>();
        private float refreshAfter;

        internal void Initialize(CampaignDirector campaign)
        {
            Instance = this;
            director = campaign;
            Sites = SettlementCatalog.Load(director.Catalog, director.Dialogues);
            foreach (SettlementDefinition site in Sites)
            {
                var building=new SettlementArchitecture(site,transform);
                buildings.Add(building);
                WorldRenderRange.Instance?.Register(building.Root,WorldRenderRange.SettlementRadius);
                foreach (SettlementVisit visit in site.Visits)
                    visits.Add(new SceneVisit { Site = site, Visit = visit, Position = site.Center + visit.Offset });
            }
            // All architecture exists before indexing; sync once, not for each grass blade.
            Physics.SyncTransforms();
            foreach(var building in buildings)WorldAtlas.Current?.IndexSettlementObstacles(building.Root);
            Refresh();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Refresh()
        {
            foreach (SettlementArchitecture building in buildings) building.Refresh(director);
            foreach (SceneVisit entry in visits)
            {
                if (entry.Actor) continue;
                if (Unlocked(entry.Site) && director.IsMissionComplete(entry.Visit.Unlock))
                    entry.Actor = StoryActor.Create(transform, entry.Visit.Dialogue.PrimarySpeaker, entry.Position);
            }
            refreshAfter = Time.time + 0.6f;
        }

        private void Update()
        {
            NearbyPrompt = null;
            var player = PlayerController.Instance;
            var input = GameInput.Current;
            if (!GameManager.Instance.HasStarted || !player || !input || Time.timeScale == 0f) return;
            if (Time.time >= refreshAfter) Refresh();
            if (CampaignConversation.ConsumesInput || player.IsInVehicle || player.currentHealth <= 0f) return;
            Vector3 position = player.transform.position;
            SceneVisit match = null;
            float closest = 3.2f * 3.2f;
            foreach (SceneVisit candidate in visits)
            {
                if (!candidate.Actor) continue;
                float squared = (position - candidate.Position).sqrMagnitude;
                if (squared >= closest) continue;
                closest = squared;
                match = candidate;
            }
            if (match == null) return;

            NearbyPrompt = $"Aktion · {match.Visit.Dialogue.PrimarySpeaker} ansprechen";
            Vector3 look = position - match.Position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.05f)
                match.Actor.rotation = Quaternion.RotateTowards(match.Actor.rotation, Quaternion.LookRotation(-look), 140f * Time.deltaTime);
            if (!input.Interact) return;
            input.ConsumeInteraction();

            SettlementVisit visit = match.Visit;
            director.OpenWorldConversation(visit.Dialogue, match.Actor, () =>
            {
                if (!Save.settlementVisits.Contains(visit.Id))
                {
                    Save.settlementVisits.Add(visit.Id);
                    GameManager.Instance.SaveProgress();
                }
            });
        }

        internal Collider CourtyardFloor(SettlementDefinition site)
        {
            for(int i=0;i<Sites.Count;i++)if(Sites[i]==site)return buildings[i].CourtyardFloor;
            return null;
        }

        internal bool Unlocked(SettlementDefinition site) => director.IsMissionComplete(site.Unlock);
        internal bool VisitAvailable(SettlementVisit visit) => director.IsMissionComplete(visit.Unlock);
        internal bool Heard(SettlementVisit visit) => Save.settlementVisits.Contains(visit.Id);
        internal string ReadDecision(string flag) => director.ReadDecision(flag);
        internal SettlementDefinition Tracked => Sites.FirstOrDefault(site => site.Id == Save.trackedSettlementId && Unlocked(site));

        internal void Track(SettlementDefinition site)
        {
            Save.trackedSettlementId = site != null && Unlocked(site) ? site.Id : "";
            GameManager.Instance.SaveProgress();
        }
    }
}
