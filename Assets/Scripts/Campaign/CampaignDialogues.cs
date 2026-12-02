using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class DialogueLine
    {
        public string Speaker { get; }
        public string Text { get; }
        public string Flag { get; }
        public string Value { get; }

        public DialogueLine(string speaker, string text, string flag = null, string value = null)
        {
            Speaker = speaker;
            Text = text;
            Flag = flag;
            Value = value;
        }
    }

    internal sealed class DialogueChoice
    {
        public string Flag { get; }
        public string Value { get; }
        public string Label { get; }
        public DialogueLine Response { get; }

        public DialogueChoice(string[] fields)
        {
            Flag = fields[1];
            Value = fields[2];
            Label = fields[3];
            Response = new DialogueLine(fields[4], fields[5]);
        }
    }

    internal sealed class DialogueScene
    {
        public string PrimarySpeaker { get; }
        public List<DialogueLine> Lines { get; } = new List<DialogueLine>();
        public List<DialogueChoice> Choices { get; } = new List<DialogueChoice>();

        public DialogueScene(string primarySpeaker) => PrimarySpeaker = primarySpeaker;
    }

    internal sealed class CampaignDialogues
    {
        private readonly Dictionary<(string Mission, int Step), DialogueScene> scenes =
            new Dictionary<(string Mission, int Step), DialogueScene>();
        private readonly List<DialogueLine> endings = new List<DialogueLine>();
        private readonly Dictionary<string, HashSet<string>> flags = new Dictionary<string, HashSet<string>>();

        internal bool RecognizesDecision(string flag, string value) =>
            flags.TryGetValue(flag, out HashSet<string> values) && values.Contains(value);

        internal DialogueScene Get(string mission, int step) =>
            scenes.TryGetValue((mission, step), out DialogueScene scene) ? scene : null;

        internal IEnumerable<string> Epilogue(Func<string, string> reading) =>
            endings.Where(line => reading(line.Flag) == line.Value).Select(line => line.Text);

        internal static CampaignDialogues Load(CampaignCatalog catalog)
        {
            var result = new CampaignDialogues();
            TextAsset[] assets = Resources.LoadAll<TextAsset>("Dialogue");
            Array.Sort(assets, (left, right) => StringComparer.Ordinal.Compare(left.name, right.name));
            foreach (TextAsset asset in assets)
            {
                DialogueScene scene = null;
                string[] lines = asset.text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    string[] fields = lines[i].Trim().Split('|');
                    try
                    {
                        switch (fields[0])
                        {
                            case "D":
                                RequireFields(fields, 4);
                                int step = int.Parse(fields[2], CultureInfo.InvariantCulture) - 1;
                                if (!catalog.ById.TryGetValue(fields[1], out CampaignMission mission) || step < 0 ||
                                    step >= mission.Objectives.Count || mission.Objectives[step].Kind != ObjectiveKind.Talk)
                                    throw new FormatException("Gespräch ist keinem Gesprächsziel zugeordnet.");
                                scene = new DialogueScene(fields[3]);
                                result.scenes.Add((mission.Id, step), scene);
                                break;
                            case "L":
                                RequireFields(fields, 3);
                                RequireScene(scene).Lines.Add(new DialogueLine(fields[1], fields[2]));
                                break;
                            case "C":
                                RequireFields(fields, 6);
                                RequireScene(scene).Choices.Add(new DialogueChoice(fields));
                                break;
                            case "R":
                                RequireFields(fields, 5);
                                RequireScene(scene).Lines.Add(new DialogueLine(fields[3], fields[4], fields[1], fields[2]));
                                break;
                            case "Z":
                                RequireFields(fields, 4);
                                result.endings.Add(new DialogueLine("", fields[3], fields[1], fields[2]));
                                break;
                            default:
                                throw new FormatException("Unbekannter Gesprächseintrag.");
                        }
                    }
                    catch (Exception exception) when (exception is FormatException || exception is ArgumentException ||
                        exception is OverflowException)
                    {
                        throw new FormatException($"{asset.name}, Zeile {i + 1}: {exception.Message}", exception);
                    }
                }
            }

            var flags = result.flags;
            foreach (DialogueScene scene in result.scenes.Values)
            {
                if (!scene.Lines.Any(line => line.Flag == null))
                    throw new FormatException("Gespräch ohne unbedingten Einstieg.");
                if (scene.Choices.Count == 0) continue;
                if (scene.Choices.Count != 2 || scene.Choices[0].Flag != scene.Choices[1].Flag ||
                    scene.Choices[0].Value == scene.Choices[1].Value ||
                    flags.ContainsKey(scene.Choices[0].Flag))
                    throw new FormatException("Entscheidung muss zwei eindeutige Antworten unter einer neuen Kennung haben.");
                flags.Add(scene.Choices[0].Flag, new HashSet<string>(scene.Choices.Select(choice => choice.Value)));
            }
            foreach (DialogueLine line in result.scenes.Values.SelectMany(scene => scene.Lines).Concat(result.endings))
            {
                if (line.Flag == null) continue;
                if (!flags.TryGetValue(line.Flag, out HashSet<string> values) || !values.Contains(line.Value))
                    throw new FormatException("Reaktion verweist auf eine unbekannte Antwort: " + line.Flag + "/" + line.Value);
            }
            return result;
        }

        private static void RequireFields(string[] fields, int count)
        {
            if (fields.Length != count || fields.Any(string.IsNullOrWhiteSpace))
                throw new FormatException("Falsche Anzahl oder leere Gesprächsfelder.");
        }

        private static DialogueScene RequireScene(DialogueScene scene) =>
            scene ?? throw new FormatException("Gesprächskopf fehlt.");
    }
}
