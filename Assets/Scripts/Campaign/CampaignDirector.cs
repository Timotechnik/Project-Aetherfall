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
        internal InvestigationCase CurrentInvestigation => investigationBoard ? investigationBoard.CurrentCase : null;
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
            // Merge duplicate save records without discarding the furthest recorded progress.
            var merged=progress.GroupBy(entry=>entry.id).Select(group=>new MissionProgress
                {id=group.Key,completedSteps=group.Max(entry=>entry.completedSteps)}).ToList();
            progress.Clear();
            progress.AddRange(merged);
            Save.storyDecisions.RemoveAll(entry=>entry==null||string.IsNullOrEmpty(entry.id)||
                !Dialogues.RecognizesDecision(entry.id,entry.value));
            var decisions=Save.storyDecisions.GroupBy(entry=>entry.id).Select(group=>group.First()).ToList();
            Save.storyDecisions.Clear();
            Save.storyDecisions.AddRange(decisions);
            // Invalid prerequisite chains must not unlock later story stages.
            bool repaired;
            do
            {
                repaired=false;
                foreach(var entry in progress)
                    if(entry.completedSteps>0&&!Catalog.ById[entry.id].Prerequisites.All(id=>IsComplete(Catalog.ById[id])))
                    {entry.completedSteps=0;repaired=true;}
            }while(repaired);
            Save.campaignCompleted=Catalog.Missions.Where(m=>m.IsMain).All(IsComplete);
            SyncCharacterProgress();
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
            Select(saved ?? CurrentMain() ?? Catalog.Missions.FirstOrDefault(IsAvailable), false);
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
            if (mission != null && !IsAvailable(mission)) mission = CurrentMain() ?? Catalog.Missions.FirstOrDefault(IsAvailable);
            if (mission==TrackedMission&&SceneObjective&&TrackedStep==CompletedSteps(mission))return;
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
                stage.AddComponent<TransientCheckpointSurface>();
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
            int mask=0;
            foreach(var entry in Save.investigationProgress)
                if(entry!=null&&entry.id==file.Key)mask|=entry.mask;
            return mask & file.FullMask;
        }

        internal int CollectEvidence(InvestigationCase file, int index)
        {
            if(index<0||index>=31||((1<<index)&file.FullMask)==0)return EvidenceMask(file);
            var entry = Save.investigationProgress.Find(item => item.id == file.Key);
            if (entry == null)
            {
                entry = new InvestigationProgress { id = file.Key };
                Save.investigationProgress.Add(entry);
            }
            entry.mask = (EvidenceMask(file) | (1 << index)) & file.FullMask;
            Save.investigationProgress.RemoveAll(other=>other!=entry&&other!=null&&other.id==file.Key);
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
            if (!source || source != SceneObjective || TrackedMission == null || !GameManager.Instance.HasStarted || !PlayerController.Instance || PlayerController.Instance.currentHealth<=0f) return;
            if(answer!=null&&!Dialogues.RecognizesDecision(answer.Flag,answer.Value))return;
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
            var weapons = PlayerController.Instance.GetComponent<WeaponSystem>();
            if (weapons && progress.completedSteps < mission.Objectives.Count &&
                mission.Objectives[progress.completedSteps].Kind == ObjectiveKind.Boss)
                AmmoSupply.EnsureMinimum(weapons.currentAmmo, weapons.reserveAmmo, true);
            if (IsComplete(mission))
            {
                if (mission.IsMain)
                {
                    InventoryRules.GrantOnce(Save,"mission."+mission.Id+".core",InventoryRules.UpgradeCoreId,1);
                    if (weapons && InventoryRules.TryClaimOnce(Save,"mission."+mission.Id+".ammo"))
                        AmmoSupply.Reward(weapons.reserveAmmo);
                    var next = CurrentMain();
                    if (next != null && next.Chapter != mission.Chapter)
                    {
                        Save.playerHealth = PlayerController.Instance.maxHealth;
                        PlayerController.Instance.Heal(PlayerController.Instance.maxHealth);
                    }
                    Save.campaignCompleted=Catalog.Missions.Where(m=>m.IsMain).All(IsComplete);
                }
                if (mission.Id == "H30")
                {
                    var voices = new[] { mission.Outcome }.Concat(Epilogue()).Distinct().ToArray();
                    game.ShowStoryBanner(voices.Length==0?mission.Outcome:voices[0],20f);
                    if(DialogueVoice.Instance)
                        DialogueVoice.Instance.Narrate(voices.Length==0?new[]{mission.Outcome}:voices);
                }
                else game.ShowStoryBanner(mission.Outcome, 13f);
                // Preserve the main campaign after side quests, but do not replace
                // the final epilogue banner with another mission briefing.
                Select(CurrentMain() ?? Catalog.Missions.FirstOrDefault(IsAvailable), false);
            }
            else
            {
                game.ShowStoryBanner(objective.Result, 12f);
                Select(mission, false);
            }
            SyncCharacterProgress();
            game.SaveProgress();
        }

        private void SyncCharacterProgress()
        {
            int experience=0;
            foreach(CampaignMission mission in Catalog.Missions)
            {
                if(!IsComplete(mission))continue;
                experience+=InventoryRules.MissionExperience(mission.IsMain,mission.Chapter);
                if(!mission.IsMain)continue;
                InventoryRules.MarkClaimed(Save,"mission."+mission.Id+".core");
                InventoryRules.MarkClaimed(Save,"mission."+mission.Id+".ammo");
            }
            Save.characterExperience=experience;
            Save.characterLevel=InventoryRules.LevelForExperience(experience);
        }

        internal static readonly Dictionary<string,string> SideEpilogueTexts = new Dictionary<string,string>
            {
                { "N03", "Die mobile Intensivliege kann im Hafen bleiben." },
                { "N05", "Die Gedenkliste bleibt bei den Familien und wird zur Quelle für spätere Nachforschungen." },
                { "N06", "Das Boot bleibt als Genossenschaftsfähre im Hafen." },
                { "N07", "Die Stimme ist eine alte Fernleitung zu einem verschütteten Sanitätsposten." },
                { "N08", "Der Beutel enthält die unverschickten Papiere einer Sackgassenfamilie." },
                { "N09", "Die Zeichen stammen von den Hafenleuten und markieren tragfähigen Boden." },
                { "N15", "Eine Familie erhält einen echten Hinweis auf ihren Vermissten." },
                { "N17", "Das Archiv kann auch aus der Siedlung eingesehen werden." },
                { "N19", "Die gefälschte Schichtliste wird beim Rat öffentlich gemacht." },
                { "N20", "Die Batterie wird zurückgegeben und der Lift läuft aus einem separaten Kreis." },
                { "N21", "Der Kurier kann seine Aussage unter eigenem Namen abgeben." },
                { "N23", "Eine Hafenfamilie erhält einen Brief und ein Zeichen, das nur sie kennt." },
                { "N24", "Die Liste wird von allen Schichten gemeinsam geführt." },
                { "N26", "Das Depot richtet eine echte Rotationsliste ein." },
                { "N30", "Die Häuser laufen vorerst am Rückwasser des Depots." },
                { "N31", "Der Ast wird zum öffentlichen Werkstor, nicht zum neuen Sperrgürtel." },
                { "N32", "Bo ermöglicht ihm ein öffentliches Zeugnis ohne Uniform." },
                { "N34", "Die Hafenfamilie bekommt die Nachricht ihrer Ankunft." },
                { "N36", "Ein Kontakt kommt zustande, ohne dass jemand Reisepapiere kaufen muss." },
                { "N39", "Seine Familie behält das Wohnrecht, während der Pass als Beweis erhalten bleibt." },
                { "N41", "Die Überlaufleitung wird unabhängig und bleibt im Besitz der Bewohner." },
                { "N43", "Die Ratssiedlungen erhalten eine Karte ohne stillschweigende Ausschlüsse." },
                { "N45", "Die Sitzordnung reserviert einen festen Platz für Rückkehrer." },
                { "N47", "Beide Anker erhalten eigene offene Datensätze." },
                { "N48", "Eine Familie nimmt ihn auf und behält Verbindung zur Sanitätsstation." },
                { "N51", "Der Rat erhält ein verlässliches Warnsignal für die Überladung." },
                { "N53", "Die Reserveleitung bleibt auch nach der Überladung dicht." },
                { "N55", "Der Garten wird ein gemeinsamer Ankunftsort. Sein Wasser kommt vom Hafen." },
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
            foreach (string ending in Dialogues.Epilogue(ReadDecision)) yield return ending;
            foreach (var voice in SideEpilogueTexts.OrderBy(pair => pair.Key, System.StringComparer.Ordinal))
                if (Catalog.ById.TryGetValue(voice.Key, out CampaignMission sideMission) && IsComplete(sideMission))
                    yield return voice.Value;
        }

        internal ChapterLandmark GetLandmark(CampaignSite site) => landmarks[site];

        internal bool BossActive => Objective?.Kind == ObjectiveKind.Boss;

        internal void ReportBossDefeated()
        {
            if (BossActive && SceneObjective) FinishObjective(SceneObjective);
        }
    }
}
