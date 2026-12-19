using System.Linq;
using Aetherfall.Campaign;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherfall.UI
{
    internal sealed class CampaignJournal : MonoBehaviour
    {
        private int chapter = 1;
        private bool initialized;
        private bool showSide;
        private string selectedId;
        private Vector2 listScroll;
        private Vector2 detailScroll;
        private readonly GamepadMenuNavigation navigation = new GamepadMenuNavigation();

        internal void ReadController(Gamepad pad)
        {
            var campaign=CampaignDirector.Instance;
            if(!campaign)return;
            GamepadMenuInput menuInput=navigation.Read(pad);
            if(!initialized){chapter=campaign.TrackedMission?.Chapter??5;selectedId=campaign.TrackedMission?.Id;showSide=campaign.TrackedMission!=null&&!campaign.TrackedMission.IsMain;initialized=true;}
            int next=chapter;
            if(menuInput.Left)next=(chapter+3)%5+1;
            if(menuInput.Right)next=chapter%5+1;
            if(next!=chapter){chapter=next;ResetSelection();}
            if(pad.buttonWest.wasPressedThisFrame){showSide=!showSide;ResetSelection();}
            var missions=campaign.Catalog.Missions.Where(m=>m.Chapter==chapter&&m.IsMain!=showSide).ToArray();
            if(missions.Length==0)return;
            int index=System.Array.FindIndex(missions,m=>m.Id==selectedId);
            if(index<0)index=0;
            else if(menuInput.Down)index=(index+1)%missions.Length;
            else if(menuInput.Up)index=(index+missions.Length-1)%missions.Length;
            if(selectedId!=missions[index].Id){selectedId=missions[index].Id;detailScroll=Vector2.zero;listScroll.y=Mathf.Max(0,index*32-96);}
            detailScroll.y=Mathf.Max(0,detailScroll.y-pad.rightStick.ReadValue().y*220f*Time.unscaledDeltaTime);
            if(pad.buttonSouth.wasPressedThisFrame&&campaign.IsAvailable(missions[index]))campaign.Select(missions[index]);
            if(pad.buttonNorth.wasPressedThisFrame){var main=campaign.CurrentMain();if(main!=null)campaign.Select(main);}
        }

        internal void Draw(float x, float y)
        {
            var campaign = CampaignDirector.Instance;
            if (!campaign) return;
            if (!initialized)
            {
                chapter = campaign.TrackedMission?.Chapter ?? 5;
                selectedId = campaign.TrackedMission?.Id;
                showSide = campaign.TrackedMission != null && !campaign.TrackedMission.IsMain;
                initialized = true;
            }

            for (int i = 1; i <= 5; i++)
            {
                if (GUI.Toggle(new Rect(x + 24 + (i - 1) * 62, y + 80, 57, 28), chapter == i, i.ToString(), GUI.skin.button) && chapter != i)
                {
                    chapter = i;
                    ResetSelection();
                }
            }

            bool nextShowSide = GUI.Toggle(new Rect(x + 350, y + 80, 160, 28), showSide,
                $"Nebenmissionen {campaign.CountCompleted(false)}/56", GUI.skin.button);
            if (nextShowSide != showSide)
            {
                showSide = nextShowSide;
                ResetSelection();
            }
            GUI.Label(new Rect(x + 518, y + 83, 183, 23), $"Hauptmissionen {campaign.CountCompleted(true)}/30");
            GUI.Label(new Rect(x + 25, y + 111, 660, 23), campaign.Catalog.Chapters[chapter]);

            CampaignMission[] missions = campaign.Catalog.Missions.Where(m => m.Chapter == chapter && m.IsMain != showSide).ToArray();
            if (selectedId == null && missions.Length > 0) selectedId = missions[0].Id;
            listScroll = GUI.BeginScrollView(new Rect(x + 24, y + 142, 257, 256), listScroll,
                new Rect(0, 0, 236, Mathf.Max(250, missions.Length * 32)));
            foreach (var mission in missions.Select((value, index) => new { value, index }))
            {
                string icon = campaign.IsComplete(mission.value) ? "✓ " :
                    campaign.TrackedMission == mission.value ? "› " : campaign.IsAvailable(mission.value) ? "" : "· ";
                if (GUI.Toggle(new Rect(0, mission.index * 32, 235, 29), selectedId == mission.value.Id, icon + mission.value.Title,
                    GUI.skin.button) && selectedId != mission.value.Id)
                {
                    selectedId = mission.value.Id;
                    detailScroll = Vector2.zero;
                }
            }
            GUI.EndScrollView();

            if (selectedId != null && campaign.Catalog.ById.TryGetValue(selectedId, out var selected))
                DrawMission(x + 298, y + 142, selected, campaign);
        }

        private void DrawMission(float x, float y, CampaignMission mission, CampaignDirector campaign)
        {
            const float width = 392f;
            bool available = campaign.IsAvailable(mission);
            bool complete = campaign.IsComplete(mission);
            GUI.Label(new Rect(x,y,width,25),mission.Title,InterfaceSurface.Text(16));
            int steps=campaign.CompletedSteps(mission);
            float progress=mission.Objectives.Count>0?Mathf.Clamp01((float)steps/mission.Objectives.Count):0f;
            InterfaceSurface.Fill(new Rect(x,y+25,width,4),new Color(.2f,.3f,.35f));
            InterfaceSurface.Fill(new Rect(x,y+25,width*progress,4),complete?new Color(.45f,.9f,.62f):InterfaceSurface.Accent);
            GUI.Label(new Rect(x,y+31,width,22),$"Ziele {steps}/{mission.Objectives.Count} · "+(complete?"Abgeschlossen":available?"Verfügbar":"Gesperrt"),InterfaceSurface.Text(14));
            string body = mission.Briefing;
            if (!available && !complete)
            {
                var requirements = mission.Prerequisites.Where(id => !campaign.IsComplete(campaign.Catalog.ById[id]))
                    .Select(id => campaign.Catalog.ById[id].Title);
                body += "\n\nFreischaltung: " + string.Join(", ", requirements);
            }
            else
            {
                var entries = mission.Objectives.Select((objective, index) =>
                {
                    string evidence = GetEvidence(campaign, mission, index, index < steps);
                    if (index >= steps) return "• " + objective.Instruction + evidence;
                    var scene = campaign.Dialogues.Get(mission.Id, index);
                    var answer = scene?.Choices.FirstOrDefault(choice => campaign.ReadDecision(choice.Flag) == choice.Value);
                    string record = answer == null ? "" : "\nEntscheidung: " + answer.Label;
                    return "✓ " + objective.Instruction + "\n" + objective.Result + record + evidence;
                });
                body += "\n\n" + string.Join("\n\n", entries);
            }

            if (complete) body += "\n\n" + mission.Outcome;
            if (complete && mission.Id == "H30")
            {
                string[] ending = campaign.Epilogue().ToArray();
                if (ending.Length > 0) body += "\n\nStimmen im Atemgarten\n" + string.Join("\n\n", ending);
            }

            var style = InterfaceSurface.Text();
            float contentHeight = style.CalcHeight(new GUIContent(body), width - 25f);
            detailScroll = GUI.BeginScrollView(new Rect(x, y + 55, width, 158), detailScroll,
                new Rect(0, 0, width - 23f, Mathf.Max(155, contentHeight)));
            GUI.Label(new Rect(0, 0, width - 25f, contentHeight), body, style);
            GUI.EndScrollView();

            if (available && campaign.TrackedMission != mission &&
                GUI.Button(new Rect(x, y + 220, 184, 32), "Mission verfolgen")) campaign.Select(mission);
            else if (available && campaign.TrackedMission == mission)
                GUI.Label(new Rect(x, y + 225, 185, 26), "Aktuell verfolgt");
            else if (complete)
                GUI.Label(new Rect(x, y + 225, 185, 26), "Abgeschlossen");
            else
                GUI.Label(new Rect(x, y + 225, 185, 26), "Noch gesperrt");

            var main = campaign.CurrentMain();
            if (main != null && campaign.TrackedMission != main &&
                GUI.Button(new Rect(x + 193, y + 220, 192, 32), "Zur Hauptgeschichte")) campaign.Select(main);
        }

        private static string GetEvidence(CampaignDirector campaign, CampaignMission mission, int index, bool resolved)
        {
            var file = campaign.Investigations.Get(mission.Id, index);
            if (file == null) return "";
            int mask = campaign.EvidenceMask(file);
            if (mask == 0) return "";
            string report = "\nAkte: " + file.Title;
            for (int i = 0; i < file.Clues.Count; i++)
                if ((mask & (1 << i)) != 0)
                    report += "\n• " + file.Clues[i].Title + " · " + file.Clues[i].Text;
            if (resolved && mask == file.FullMask)
                report += "\nBefund: " + file.Conclusions.First(conclusion => conclusion.Correct).Text;
            return report;
        }

        private void ResetSelection()
        {
            selectedId = null;
            listScroll = Vector2.zero;
            detailScroll = Vector2.zero;
        }
    }
}