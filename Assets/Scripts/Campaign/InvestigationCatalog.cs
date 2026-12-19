using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class EvidenceClue
    {
        internal string Kind { get; }
        internal Vector3 Offset { get; }
        internal string Title { get; }
        internal string Text { get; }

        internal EvidenceClue(string[] fields)
        {
            Kind = fields[0];
            Offset = new Vector3(float.Parse(fields[1], CultureInfo.InvariantCulture), 0f,
                float.Parse(fields[2], CultureInfo.InvariantCulture));
            Title = fields[3];
            Text = fields[4];
        }
    }

    internal sealed class EvidenceConclusion
    {
        internal bool Correct { get; }
        internal string Text { get; }
        internal string Feedback { get; }

        internal EvidenceConclusion(string[] fields)
        {
            if (fields[1] != "0" && fields[1] != "1") throw new FormatException("Antwort muss 0 oder 1 als Ergebnis haben.");
            Correct = fields[1] == "1";
            Text = fields[2];
            Feedback = fields[3];
        }
    }

    internal sealed class InvestigationCase
    {
        internal string Key { get; }
        internal string Title { get; }
        internal string Question { get; }
        internal List<EvidenceClue> Clues { get; } = new List<EvidenceClue>();
        internal List<EvidenceConclusion> Conclusions { get; } = new List<EvidenceConclusion>();
        internal int FullMask => (1 << Clues.Count) - 1;

        internal InvestigationCase(string mission, int step, string title, string question)
        {
            Key = mission + "/" + (step + 1).ToString(CultureInfo.InvariantCulture);
            Title = title;
            Question = question;
        }
    }

    internal sealed class InvestigationCatalog
    {
        private readonly Dictionary<(string Mission, int Step), InvestigationCase> cases =
            new Dictionary<(string Mission, int Step), InvestigationCase>();

        internal InvestigationCase Get(string mission, int step) =>
            cases.TryGetValue((mission, step), out InvestigationCase file) ? file : null;

        internal bool TryGetByKey(string key, out InvestigationCase file)
        {
            file = cases.Values.FirstOrDefault(entry => entry.Key == key);
            return file != null;
        }

        internal static InvestigationCatalog Load(CampaignCatalog campaign)
        {
            var catalog = new InvestigationCatalog();
            foreach (TextAsset asset in Resources.LoadAll<TextAsset>("Investigations"))
            {
                InvestigationCase file = null;
                string[] lines = asset.text.Split('\n');
                for (int line = 0; line < lines.Length; line++)
                {
                    if (string.IsNullOrWhiteSpace(lines[line])) continue;
                    string[] fields = lines[line].Trim().Split('|');
                    try
                    {
                        if (fields.Any(string.IsNullOrWhiteSpace)) throw new FormatException("Leeres Feld.");
                        switch (fields[0])
                        {
                            case "I":
                                if (fields.Length != 5) throw new FormatException("Ungültiger Fallkopf.");
                                int step = int.Parse(fields[2], CultureInfo.InvariantCulture) - 1;
                                if (!campaign.ById.TryGetValue(fields[1], out CampaignMission mission) || step < 0 ||
                                    step >= mission.Objectives.Count || mission.Objectives[step].Kind != ObjectiveKind.Scan)
                                    throw new FormatException("Fall steht an keinem Ermittlungsziel.");
                                file = new InvestigationCase(mission.Id, step, fields[3], fields[4]);
                                catalog.cases.Add((mission.Id, step), file);
                                break;
                            case "D":
                            case "F":
                            case "P":
                                if (file == null || fields.Length != 5) throw new FormatException("Ungültige Spur.");
                                file.Clues.Add(new EvidenceClue(fields));
                                break;
                            case "A":
                                if (file == null || fields.Length != 4) throw new FormatException("Ungültiger Schluss.");
                                file.Conclusions.Add(new EvidenceConclusion(fields));
                                break;
                            default:
                                throw new FormatException("Unbekannter Eintrag.");
                        }
                    }
                    catch (Exception exception) when (exception is FormatException || exception is ArgumentException ||
                        exception is OverflowException)
                    {
                        throw new FormatException($"{asset.name}, Zeile {line + 1}: {exception.Message}", exception);
                    }
                }
            }

            foreach (InvestigationCase file in catalog.cases.Values)
            {
                if (file.Clues.Count != 3 || file.Clues.Select(clue => clue.Offset).Distinct().Count() != 3 ||
                    file.Conclusions.Count != 3 || file.Conclusions.Count(conclusion => conclusion.Correct) != 1)
                    throw new FormatException(file.Key + " braucht drei getrennte Spuren und genau eine belegte Schlussfolgerung.");
            }
            return catalog;
        }
    }
}
