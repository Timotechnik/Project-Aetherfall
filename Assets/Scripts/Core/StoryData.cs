using System.Collections.Generic;

namespace Aetherfall.Core
{
    public static class StoryData
    {
        public struct MissionInfo
        {
            public int Act;
            public string Title;
            public string Zone;
            public string Objective;
            public string CutsceneDialog;
        }

        public static readonly List<MissionInfo> Missions = new List<MissionInfo>
        {
             new MissionInfo
             {
                 Act = 1,
                 Title = "Akt I: Der Stille Absturz",
                 Zone = "Versunkener Hafen",
                 Objective = "Erreiche den U-Bahn-Bunker der Freien Funker und kalibriere deinen Kinetik-Handschuh.",
                 CutsceneDialog = "[FUNKSPRUCH - LYRA]: Kaelen! Der Konduktor-Sturm hat deinen Heli zerlegt. Schnapp dir den Kinetik-Handschuh aus der Wrackkiste und komm zum Hafen-Bunker!"
             },
             new MissionInfo
             {
                 Act = 2,
                 Title = "Akt II: Echos im Rostbecken",
                 Zone = "Versunkener Hafen",
                 Objective = "Sammle 3 Daten-Logs in der offenen Welt und finde den ersten Bauplan-Tresor.",
                 CutsceneDialog = "[LYRA]: Bevor wir angreifen, brauchen wir Aufklärung. Erkunde Sektor 09 frei – mit dem Buggy draußen vor dem Tor bist du schneller."
             },
             new MissionInfo

            {
                Act = 3,
                Title = "Akt III: Gravitationsbruch",
                Zone = "Kristall-Brüche",
                Objective = "Durchquere die Schwerkraft-Anomalie und zerstöre den Relais-Störsender des Syndikats.",
                 CutsceneDialog = "[WARNUNG - ANZUG]: Magnetfeld-Fluktuation erkannt. Nutze den Kinetik-Handschuh (Rechtsklick), um schwebende Trümmer als Deckung zu nutzen."
             },
             new MissionInfo
             {
                 Act = 4,
                 Title = "Akt IV: Signalverlust (Verrat)",
                 Zone = "Industrie-Park Nord",
                 Objective = "Infiltriere das Kontrollzentrum und entkomme dem Hinterhalt des Helios-Syndikats.",
                 CutsceneDialog = "[KOMMANDANT VEX]: Du kommst zu spät, Ingenieur. Euer Anführer hat euch für einen Platz in der Oberstadt verkauft. Einheiten, eliminieren!"
             },
             new MissionInfo
             {
                 Act = 5,
                 Title = "Akt V: Der Aufstieg zum Monolithen",
                 Zone = "Basis-Monolith",
                 Objective = "Sammle 3 Entschlüsselungs-Kerne in der offenen Welt und öffne das Haupttor des Monolithen.",
                 CutsceneDialog = "[LYRA]: Der Monolith lädt sich für eine globale Entladung auf. Nur mit 3 Kernen aus den Außenposten können wir das Kraftfeld brechen."
             },
             new MissionInfo
             {
                 Act = 6,
                 Title = "Akt VI: Kern-Überladung",
                 Zone = "Basis-Monolith (Kern)",
                 Objective = "Reiße alle 4 Kühlstäbe im Reaktorkern heraus, ohne zu sterben.",
                 CutsceneDialog = "[SYSTEM]: Gravitationsdämpfer offline. Kühlstäbe freigelegt. Überladung einleiten!"
             }
        };

        public static readonly string[] LoreEntries = new string[]
        {
            "LOG 01 [Jahr 0]: Die Konduktoren landeten lautlos. Kein Schuss fiel, doch innerhalb von 48 Stunden brachen alle Stromnetze zusammen.",
            "LOG 02 [Helios-Akte 44]: Sektor 09 wird abgeriegelt. Die Arbeiter im Rostbecken dürfen nicht erfahren, dass die Konduktoren unsere Atmosphäre abpumpen.",
            "LOG 03 [Dr. Aris Thorne]: Der MK-IV Kinetik-Handschuh nutzt dieselbe Resonanzfrequenz wie die Konduktoren. Damit lassen sich tonnenschwere Objekte bewegen.",
            "LOG 04 [Widerstand-Notiz]: Zwischen den Einsätzen sollten wir jedes Wrack durchsuchen. Das Syndikat versteckt Waffen-Upgrades in magnetisch verriegelten Tresoren.",
            "LOG 05 [Kristall-Bruch Bericht]: Die lila Kristalle sind keine Steine – es sind kristallisierte Magnetfelder. Sie heben die Schwerkraft lokal auf.",
            "LOG 06 [Letzte Übertragung]: Wenn du das hier hörst, Kaelen: Traue niemandem aus dem hohen Rat. Der Monolith ist keine Energiequelle, sondern ein Sender."
        };
    }
}
