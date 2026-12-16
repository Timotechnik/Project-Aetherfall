using System.Collections.Generic;
using System.Linq;
using Aetherfall.Core;
using Aetherfall.Audio;
using Aetherfall.Player;
using Aetherfall.UI;
using UnityEngine;

namespace Aetherfall.Campaign
{
    public class CampaignDirector : MonoBehaviour
    {
        public static CampaignDirector Instance { get; private set; }
        internal CampaignCatalog Catalog { get; private set; }
        internal CampaignDialogues Dialogues { get; private set; }
        internal InvestigationCatalog Investigations { get; private set; }
        internal Dictionary<(string,int),MissionFieldwork.Profile> FieldworkProfiles {get;private set;}
        private CampaignConversation conversation;
        private InvestigationBoard investigationBoard;
        internal CampaignMission TrackedMission { get; private set; }
        internal CampaignObjective Objective { get; private set; }
        internal CampaignObjectiveRuntime SceneObjective { get; private set; }
        internal int TrackedStep { get; private set; }
        private readonly Dictionary<CampaignSite, ChapterLandmark> landmarks = new Dictionary<CampaignSite, ChapterLandmark>();
        private SaveData Save => GameManager.Instance.CurrentSave;

        internal void Initialize(CampaignCatalog catalog)
        {
            Instance = this;
            Catalog = catalog;
            Dialogues = CampaignDialogues.Load(catalog);
            conversation = gameObject.AddComponent<CampaignConversation>();
            Investigations = InvestigationCatalog.Load(catalog);
            FieldworkProfiles=MissionFieldwork.Load(catalog);
            foreach(var pair in FieldworkProfiles)
                if((Investigations.Get(pair.Key.Item1,pair.Key.Item2)!=null)!=(pair.Value.Mode=="I"))
                    throw new System.FormatException("Feldaufgabe überschneidet eine bestehende Ermittlung: "+pair.Key);
            investigationBoard = gameObject.AddComponent<InvestigationBoard>();
            var progress = Save.missionProgress;
            progress.RemoveAll(entry => entry == null || string.IsNullOrEmpty(entry.id) ||
                !Catalog.ById.ContainsKey(entry.id));
            foreach (MissionProgress entry in progress)
                entry.completedSteps = Mathf.Clamp(entry.completedSteps, 0, Catalog.ById[entry.id].Objectives.Count);
            foreach (CampaignMission mission in catalog.Missions)
            {
                for (int step = 0; step < mission.Objectives.Count; step++)
                {
                    CampaignObjective objective = mission.Objectives[step];
                    if (objective.Kind != ObjectiveKind.Landmark) continue;
                    var landmark = new ChapterLandmark(transform, objective.Site);
                    landmark.Restore(CompletedSteps(mission) > step);
                    landmarks.Add(objective.Site, landmark);
                }
            }

            CampaignMission saved = null;
            if (!string.IsNullOrEmpty(Save.trackedMissionId))
                Catalog.ById.TryGetValue(Save.trackedMissionId, out saved);
            Select(saved ?? CurrentMain(), false);
            if (GameManager.Instance.HasStarted && string.IsNullOrEmpty(GameManager.Instance.ActiveBannerText))
                ShowTrackedBriefing();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        internal void OpenWorldConversation(DialogueScene scene, Transform actor, System.Action finish) =>
            conversation.Begin(scene, ReadDecision, _ => finish(), actor);

        internal bool IsMissionComplete(string missionId) =>
            Catalog.ById.TryGetValue(missionId, out CampaignMission mission) && IsComplete(mission);

        internal int CompletedSteps(CampaignMission mission)
        {
            var progress = Save.missionProgress.Find(item => item.id == mission.Id);
            return progress?.completedSteps ?? 0;
        }

        internal bool IsComplete(CampaignMission mission) => CompletedSteps(mission) >= mission.Objectives.Count;

        internal bool IsAvailable(CampaignMission mission) =>
            !IsComplete(mission) && mission.Prerequisites.All(id => IsComplete(Catalog.ById[id]));

        internal int CountCompleted(bool main) => Catalog.Missions.Count(m => m.IsMain == main && IsComplete(m));

        internal CampaignMission CurrentMain() => Catalog.Missions.FirstOrDefault(m => m.IsMain && IsAvailable(m));

        internal void Select(CampaignMission mission, bool save = true)
        {
            if (mission != null && !IsAvailable(mission)) mission = CurrentMain();
            if (SceneObjective) SceneObjective.Retire();
            SceneObjective = null;
            TrackedMission = mission;
            Save.trackedMissionId = mission?.Id ?? "";
            TrackedStep = mission == null ? 0 : CompletedSteps(mission);
            Objective = mission == null ? null : mission.Objectives[TrackedStep];

            if (Objective != null)
            {
                var stage = new GameObject($"{mission.Id} – {TrackedStep + 1}");
                stage.transform.SetParent(transform, false);
                SceneObjective = stage.AddComponent<CampaignObjectiveRuntime>();
                SceneObjective.Initialize(this, mission, Objective, TrackedStep);
            }
            if (save && GameManager.Instance.HasStarted)
            {
                ShowTrackedBriefing();
                GameManager.Instance.SaveProgress();
            }
        }

        internal void ShowTrackedBriefing()
        {
            if (TrackedMission != null && TrackedStep == 0)
                GameManager.Instance.ShowStoryBanner(TrackedMission.Briefing, 12f);
        }

        internal int EvidenceMask(InvestigationCase file)
        {
            var entry = Save.investigationProgress.Find(item => item.id == file.Key);
            return (entry?.mask ?? 0) & file.FullMask;
        }

        internal int CollectEvidence(InvestigationCase file, int index)
        {
            var entry = Save.investigationProgress.Find(item => item.id == file.Key);
            if (entry == null)
            {
                entry = new InvestigationProgress { id = file.Key };
                Save.investigationProgress.Add(entry);
            }
            entry.mask = (entry.mask | (1 << index)) & file.FullMask;
            GameManager.Instance.SaveProgress();
            return entry.mask;
        }

        internal void OpenFieldReview(InvestigationCase file,System.Action onComplete) =>
            investigationBoard.Open(file,onComplete);

        internal void OpenInvestigation(InvestigationCase file, System.Action onComplete)
        {
            if (EvidenceMask(file) == file.FullMask) investigationBoard.Open(file, onComplete);
        }

        internal string ReadDecision(string flag) => Save.storyDecisions.Find(decision => decision.id == flag)?.value;

        internal void BeginConversation(CampaignObjectiveRuntime source, DialogueScene scene, Transform actor)
        {
            if (source == SceneObjective)
                conversation.Begin(scene, ReadDecision, answer => FinishObjective(source, answer), actor);
        }

        internal void FinishObjective(CampaignObjectiveRuntime source, DialogueChoice answer = null)
        {
            if (source != SceneObjective || TrackedMission == null || !GameManager.Instance.HasStarted) return;
            if (answer != null && ReadDecision(answer.Flag) == null)
                Save.storyDecisions.Add(new StoryDecision { id = answer.Flag, value = answer.Value });
            CampaignMission mission = TrackedMission;
            CampaignObjective objective = Objective;
            MissionProgress progress = Save.missionProgress.Find(item => item.id == mission.Id);
            if (progress == null)
            {
                progress = new MissionProgress { id = mission.Id };
                Save.missionProgress.Add(progress);
            }

            progress.completedSteps = TrackedStep + 1;

            var game = GameManager.Instance;
            if (IsComplete(mission))
            {
                if (mission.IsMain)
                {
                    Save.upgradeCores++;
                    var next = CurrentMain();
                    if (next != null && next.Chapter != mission.Chapter)
                    {
                        Save.playerHealth = PlayerController.Instance.maxHealth;
                        PlayerController.Instance.Heal(PlayerController.Instance.maxHealth);
                    }
                    if (next == null) Save.campaignCompleted = true;
                }
                if (mission.Id == "H30")
                {
                    var voices = Epilogue().ToArray();
                    game.ShowStoryBanner(voices.Length==0?mission.Outcome:voices[0],20f);
                    if(DialogueVoice.Instance)
                        DialogueVoice.Instance.Narrate(voices.Length==0?new[]{mission.Outcome}:voices);
                }
                else game.ShowStoryBanner(mission.Outcome, 13f);
                // Preserve the main campaign after side quests, but do not replace
                // the final epilogue banner with another mission briefing.
                Select(CurrentMain(), false);
            }
            else
            {
                game.ShowStoryBanner(objective.Result, 12f);
                Select(mission, false);
            }
            game.SaveProgress();
        }

        internal static readonly Dictionary<string,string> SideEpilogueTexts = new Dictionary<string,string>
            {
                { "N01", "Die Gemeinschaftsküche am Salzspeicher führt wieder ihren eigenen Namen." },
                { "N02", "Ivos Familie kennt seine Meldung. Die Rettungsstege bleiben öffentlich verzeichnet." },
                { "N04", "Neras Wasserbilanz enthält auch den früher verborgenen Nebenabfluss." },
                { "N10", "Die Werft übergibt ihre Rettungsreserve nach einer öffentlichen Liste." },
                { "N12", "Am Außenkanal bestimmen die Angehörigen selbst, welche Namen gesendet werden." },
                { "N13", "Die Freiwilligen am Splitterfeld sammeln ihre Proben an gekennzeichneten Ständern." },
                { "N14", "Die Windenstation warnt ihre Besatzung auch ohne Stromnetz." },
                { "N16", "Die Funkerin hält über eine unabhängige Frequenz Verbindung zu ihrem Vater." },
                { "N18", "Der stufenlose Verbandpfad bleibt für die Helfer ausgeschildert." },
                { "N25", "Der Lehrling betreut den mechanischen Notaufzug am Westwall." },
                { "N27", "Die Familien der Filterkolonie erhalten ihre persönlichen Pfänder zurück." },
                { "N28", "Die Namensplatten der Gießerei bleiben ohne politische Vorauswahl erhalten." },
                { "N29", "Die Druckerei bewahrt Originalfassung und spätere Eingriffe getrennt auf." },
                { "N35", "Am Glasdach wird die nächste Probe gemeinsam genommen." },
                { "N37", "Die Delegationen nutzen den freigegebenen Windschutz." },
                { "N38", "Der Wohnring meldet seinen tatsächlichen Lichtbedarf." },
                { "N40", "Die Archivarin trägt den Nachtrag der Familien selbst vor." },
                { "N42", "Maras Abschaltprotokoll bewahrt die unabhängige Messreihe der Sternwache." },
                { "N46", "Der Außenstollen bleibt unter ziviler Aufsicht und gemeinsamer Kontrolle." },
                { "N49", "Die persönlichen Briefe im Ankerregister bleiben unter der Kontrolle ihrer Empfänger." },
                { "N50", "Die Wache übergibt den Regler freiwillig; ihr Rückzug wird getrennt verhandelt." },
                { "N52", "Die Wassermeister erhalten den unveränderten Kühlwasserbefund." },
                { "N11", "Nera öffnet das Nachtfenster an der Kaimauer. Die Kinder sehen den Himmel ohne Warnlicht." },
                { "N22", "Meret liest die ursprüngliche Uhrzeit der Rettungsmeldung im öffentlichen Archiv vor." },
                { "N33", "Bo meldet die erste freie Rückfahrt. Die Nachtschicht hält den Bahnsteig offen." },
                { "N44", "Mara bringt die Aussage der ausgeschiedenen Garde vor den Rat." },
                { "N54", "Die ehemaligen Anker senden ihre freigegebenen Zeugnisse selbst und behalten private Briefe bei sich." },
                { "N56", "Die erste Rückkehrerin aus Selins Liste spricht an allen fünf Sendern unter ihrem eigenen Namen." }
            };
        internal IEnumerable<string> Epilogue()
        {
            foreach (var voice in SideEpilogueTexts)
                if (Catalog.ById.TryGetValue(voice.Key, out CampaignMission sideMission) && IsComplete(sideMission))
                    yield return voice.Value;
            foreach (string ending in Dialogues.Epilogue(ReadDecision)) yield return ending;
        }

        internal ChapterLandmark GetLandmark(CampaignSite site) => landmarks[site];

        internal bool BossActive => Objective?.Kind == ObjectiveKind.Boss;

        internal void ReportBossDefeated()
        {
            if (BossActive && SceneObjective) FinishObjective(SceneObjective);
        }
    }
}
