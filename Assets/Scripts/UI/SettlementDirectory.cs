using System.Linq;
using Aetherfall.Campaign;
using UnityEngine;

namespace Aetherfall.UI
{
    internal sealed class SettlementDirectory
    {
        private int selected;
        private Vector2 scroll;

        internal void Draw(float x, float y)
        {
            var world = SettlementWorld.Instance;
            if (!world) return;

            var style = new GUIStyle(GUI.skin.label) { wordWrap = true };
            GUI.Label(new Rect(x, y, 275, 25), "Siedlungen");
            for (int i = 0; i < world.Sites.Count; i++)
            {
                var item = world.Sites[i];
                string state = world.Unlocked(item) ? $"{item.Visits.Count(world.Heard)}/{item.Visits.Count}" : "·";
                if (GUI.Toggle(new Rect(x, y + 32f + i * 41f, 268, 35), selected == i,
                    $"{item.Name}   {state}", GUI.skin.button) && selected != i)
                {
                    selected = i;
                    scroll = Vector2.zero;
                }
            }

            var site = world.Sites[selected];
            float right = x + 285f;
            GUI.Label(new Rect(right, y, 370, 28), site.Name, GUI.skin.box);
            if (!world.Unlocked(site))
            {
                GUI.Label(new Rect(right, y + 38f, 370, 72), "Die zivile Route zu diesem Ort öffnet sich im Laufe der Kampagne.", style);
                return;
            }

            string text = site.Description;
            foreach (var visit in site.Visits)
            {
                if (!world.VisitAvailable(visit)) continue;
                text += "\n\n" + (world.Heard(visit) ? "✓ " : "• ") + visit.Title + " · " + visit.Dialogue.PrimarySpeaker;
                if (world.Heard(visit))
                    foreach (var line in visit.Dialogue.Lines.Where(line => line.Flag == null || world.ReadDecision(line.Flag) == line.Value))
                        text += "\n" + line.Speaker + " · " + line.Text;
            }
            float textHeight = style.CalcHeight(new GUIContent(text), 346f);
            scroll = GUI.BeginScrollView(new Rect(right, y + 32f, 375, 195), scroll,
                new Rect(0, 0, 350, Mathf.Max(193, textHeight)));
            GUI.Label(new Rect(0, 0, 346, textHeight), text, style);
            GUI.EndScrollView();

            bool tracked = world.Tracked == site;
            if (GUI.Button(new Rect(right, y + 234f, 200, 30f), tracked ? "Ortsmarkierung entfernen" : "Ort markieren"))
                world.Track(tracked ? null : site);
        }
    }
}
