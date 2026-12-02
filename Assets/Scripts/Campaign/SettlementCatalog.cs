using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class SettlementDefinition
    {
        internal string Id { get; }
        internal string Name { get; }
        internal string Description { get; }
        internal string Unlock { get; }
        internal Vector3 Center { get; }
        internal int Chapter { get; }
        internal List<SettlementVisit> Visits { get; } = new List<SettlementVisit>();

        internal SettlementDefinition(string[] fields, CampaignSite anchor)
        {
            Chapter = anchor.Chapter;
            Id = Chapter.ToString(CultureInfo.InvariantCulture);
            Name = fields[3];
            Center = anchor.Position + ParseOffset(fields[4], fields[5]);
            Unlock = fields[6];
            Description = fields[7];
        }

        internal static Vector3 ParseOffset(string x, string z) => new Vector3(
            float.Parse(x, CultureInfo.InvariantCulture), 0f, float.Parse(z, CultureInfo.InvariantCulture));
    }

    internal sealed class SettlementVisit
    {
        internal string Id { get; }
        internal Vector3 Offset { get; }
        internal string Title { get; }
        internal string Unlock { get; }
        internal DialogueScene Dialogue { get; }

        internal SettlementVisit(string[] fields)
        {
            Id = fields[1];
            Offset = SettlementDefinition.ParseOffset(fields[2], fields[3]);
            Dialogue = new DialogueScene(fields[4]);
            Title = fields[5];
            Unlock = fields[6];
        }
    }

    internal static class SettlementCatalog
    {
        internal static IReadOnlyList<SettlementDefinition> Load(CampaignCatalog campaign, CampaignDialogues dialogues)
        {
            var sites = new List<SettlementDefinition>();
            var visits = new HashSet<string>();
            foreach (TextAsset asset in Resources.LoadAll<TextAsset>("Settlements"))
            {
                SettlementDefinition site = null;
                SettlementVisit visit = null;
                string[] lines = asset.text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    string[] fields = lines[i].Trim().Split('|');
                    try
                    {
                        if (fields.Any(string.IsNullOrWhiteSpace)) throw new FormatException("Leeres Feld.");
                        switch (fields[0])
                        {
                            case "S":
                                if (site != null || fields.Length != 8 || !campaign.ById.ContainsKey(fields[6]))
                                    throw new FormatException("Ungültiger Siedlungseintrag.");
                                int chapter = int.Parse(fields[1], CultureInfo.InvariantCulture);
                                var anchor = campaign.Sites.SingleOrDefault(item => item.Chapter == chapter && item.Name == fields[2]);
                                if (anchor == null) throw new FormatException("Der zugehörige Schauplatz fehlt.");
                                site = new SettlementDefinition(fields, anchor);
                                if (!CampaignTerrain.IsInside(site.Center)) throw new FormatException("Siedlung liegt außerhalb der Welt.");
                                sites.Add(site);
                                break;
                            case "V":
                                if (site == null || fields.Length != 7 || !campaign.ById.ContainsKey(fields[6]) || !visits.Add(fields[1]))
                                    throw new FormatException("Ungültige Siedlungsbegegnung.");
                                visit = new SettlementVisit(fields);
                                site.Visits.Add(visit);
                                break;
                            case "L":
                                if (visit == null || fields.Length != 3) throw new FormatException("Dialogzeile ohne Begegnung.");
                                visit.Dialogue.Lines.Add(new DialogueLine(fields[1], fields[2]));
                                break;
                            case "R":
                                if (visit == null || fields.Length != 5 || !dialogues.RecognizesDecision(fields[1], fields[2]))
                                    throw new FormatException("Unbekannte Entscheidung in der Siedlungsreaktion.");
                                visit.Dialogue.Lines.Add(new DialogueLine(fields[3], fields[4], fields[1], fields[2]));
                                break;
                            default:
                                throw new FormatException("Unbekannter Siedlungseintrag.");
                        }
                    }
                    catch (Exception exception) when (exception is FormatException || exception is ArgumentException ||
                        exception is OverflowException)
                    {
                        throw new FormatException($"{asset.name}, Zeile {i + 1}: {exception.Message}", exception);
                    }
                }
            }

            var sorted = sites.OrderBy(site => site.Chapter).ToArray();
            if (sorted.Length != 5 || sorted.Select(site => site.Chapter).Distinct().Count() != 5 ||
                sorted.Any(site => site.Visits.Count != 3 || site.Visits.Any(visit =>
                    !visit.Dialogue.Lines.Any(line => line.Flag == null))))
                throw new FormatException("Jedes Kapitel braucht eine Siedlung mit drei vollständigen Begegnungen.");
            return sorted;
        }
    }
}
