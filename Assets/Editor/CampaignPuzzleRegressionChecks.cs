using System;
using Aetherfall.Campaign;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    internal static class CampaignPuzzleRegressionChecks
    {
        [MenuItem("Aetherfall/15. Campaign repair puzzle regressions")]
        public static void Run()
        {
            for (int code = -128; code <= 128; code++)
            {
                int channel = 2 + ((code % 4 + 4) % 4);
                int power = 1 + ((code % 3 + 3) % 3);
                Require(RepairPuzzle.ChannelSetting(code) == channel, "Kanalwert aus Prüfcode");
                Require(RepairPuzzle.PowerSetting(code) == power, "Einspeisung aus Prüfcode");
                Require(RepairPuzzle.ChannelHint(code) ==
                    $"Prüfcode {code}: Kanal = 3 + Rest bei Teilung durch 4.", "Kanalhinweis bleibt lösbar");
                Require(RepairPuzzle.PowerHint(code) ==
                    $"Prüfcode {code}: Einspeisung = 2 + Rest bei Teilung durch 3.", "Einspeisungshinweis bleibt lösbar");
            }
            Debug.Log("Aetherfall CAMPAIGN PUZZLE PASS: repair targets are derivable without revealing the answer.");
        }

        private static void Require(bool condition, string step)
        {
            if (!condition) throw new InvalidOperationException("Campaign puzzle regression failed: " + step);
        }
    }
}