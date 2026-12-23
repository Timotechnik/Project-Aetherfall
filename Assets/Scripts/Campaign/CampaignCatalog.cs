using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal enum ObjectiveKind { Talk, Scan, Repair, Kinetic, Defense, Escort, Boss, Landmark }

    public static class RepairPuzzle
    {
        public static int ChannelSetting(int code) => 2 + Remainder(code, 4);
        public static int PowerSetting(int code) => 1 + Remainder(code, 3);

        public static string ChannelHint(int code) =>
            $"Prüfcode {code}: Kanal = 3 + Rest bei Teilung durch 4.";

        public static string PowerHint(int code) =>
            $"Prüfcode {code}: Einspeisung = 2 + Rest bei Teilung durch 3.";

        private static int Remainder(int value, int divisor) => (value % divisor + divisor) % divisor;
    }

    internal sealed class CampaignSite
    {
        public string Name { get; }
        public Vector3 Position { get; }
        public int Chapter { get; }

        public CampaignSite(string name, Vector3 position, int chapter)
        {
            Name = name;
            Position = position;
            Chapter = chapter;
        }
    }

    internal sealed class CampaignObjective
    {
        public ObjectiveKind Kind { get; }
        public CampaignSite Site { get; }
        public string Instruction { get; }
        public string Result { get; }

        public CampaignObjective(ObjectiveKind kind, CampaignSite site, string instruction, string result)
        {
            Kind = kind;
            Site = site;
            Instruction = instruction;
            Result = result;
        }
    }

    internal sealed class CampaignMission
    {
        public string Id { get; }
        public int Chapter { get; }
        public string Title { get; }
        public bool IsMain { get; }
        public int BudgetMinutes { get; }
        public string[] Prerequisites { get; }
        public string Briefing { get; }
        public string Outcome { get; }
        public List<CampaignObjective> Objectives { get; } = new List<CampaignObjective>();

        public CampaignMission(string[] fields, int chapter, string previousMain)
        {
            Id = fields[1];
            Chapter = chapter;
            Title = fields[2];
            BudgetMinutes = int.Parse(fields[3], CultureInfo.InvariantCulture);
            IsMain = fields[0] == "M";
            Prerequisites = fields[4].Length > 0 ? fields[4].Split(',') :
                IsMain && previousMain != null ? new[] { previousMain } : Array.Empty<string>();
            Briefing = fields[5];
            Outcome = fields[6];
        }
    }

    internal sealed class CampaignCatalog
    {
        public IReadOnlyList<CampaignMission> Missions { get; }
        public IReadOnlyList<CampaignSite> Sites { get; }
        public IReadOnlyDictionary<int, string> Chapters { get; }
        public IReadOnlyDictionary<string, CampaignMission> ById { get; }

        private CampaignCatalog(List<CampaignMission> missions, List<CampaignSite> sites, Dictionary<int, string> chapters)
        {
            Missions = missions;
            Sites = sites;
            Chapters = chapters;
            ById = missions.ToDictionary(mission => mission.Id, StringComparer.Ordinal);
        }

        public static CampaignCatalog Load()
        {
            TextAsset[] chapters = Resources.LoadAll<TextAsset>("Campaign");
            Array.Sort(chapters, (left, right) => StringComparer.Ordinal.Compare(left.name, right.name));
            var names = new Dictionary<int, string>();
            var missions = new List<CampaignMission>();
            var sites = new List<CampaignSite>();
            string previousMain = null;

            foreach (TextAsset asset in chapters)
            {
                int chapter = 0;
                var chapterSites = new Dictionary<string, CampaignSite>();
                CampaignMission mission = null;
                string[] lines = asset.text.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    string[] fields = lines[i].Trim().Split('|');
                    try
                    {
                        switch (fields[0])
                        {
                            case "H":
                                chapter = int.Parse(fields[1], CultureInfo.InvariantCulture);
                                names.Add(chapter, fields[2]);
                                break;
                            case "L":
                                var position = new Vector3(float.Parse(fields[3], CultureInfo.InvariantCulture), 1.1f,
                                    float.Parse(fields[4], CultureInfo.InvariantCulture));
                                var site = new CampaignSite(fields[2], position, chapter);
                                chapterSites.Add(fields[1], site);
                                sites.Add(site);
                                break;
                            case "M":
                            case "N":
                                mission = new CampaignMission(fields, chapter, previousMain);
                                missions.Add(mission);
                                if (mission.IsMain) previousMain = mission.Id;
                                break;
                            default:
                                if (mission == null) throw new FormatException("Missionskopf fehlt.");
                                mission.Objectives.Add(new CampaignObjective(ParseKind(fields[0]),
                                    chapterSites[fields[1]], fields[2], fields[3]));
                                break;
                        }
                    }
                    catch (Exception exception) when (exception is FormatException || exception is ArgumentException ||
                        exception is IndexOutOfRangeException || exception is KeyNotFoundException)
                    {
                        throw new FormatException($"{asset.name}, Zeile {i + 1}: {exception.Message}", exception);
                    }
                }
            }

            var catalog = new CampaignCatalog(missions, sites, names);
            if (names.Count != 5 || names.Keys.Any(chapter => missions.Count(m => m.Chapter == chapter && m.IsMain) != 6) ||
                missions.Count(m => !m.IsMain) != 56 || missions.Any(m => m.Objectives.Count < (m.IsMain ? 4 : 2)))
                throw new FormatException("Die Kampagne muss fünf Kapitel, je sechs Hauptmissionen und 56 Nebenmissionen enthalten.");
            foreach (CampaignMission mission in missions)
                foreach (string prerequisite in mission.Prerequisites)
                    if (!catalog.ById.ContainsKey(prerequisite))
                        throw new FormatException($"{mission.Id} verweist auf eine unbekannte Mission {prerequisite}.");
            return catalog;
        }

        private static ObjectiveKind ParseKind(string value)
        {
            switch (value)
            {
                case "T": return ObjectiveKind.Talk;
                case "S": return ObjectiveKind.Scan;
                case "R": return ObjectiveKind.Repair;
                case "K": return ObjectiveKind.Kinetic;
                case "D": return ObjectiveKind.Defense;
                case "E": return ObjectiveKind.Escort;
                case "B": return ObjectiveKind.Boss;
                case "X": return ObjectiveKind.Landmark;
                default: throw new FormatException("Unbekanntes Missionsziel: " + value);
            }
        }
    }
}
