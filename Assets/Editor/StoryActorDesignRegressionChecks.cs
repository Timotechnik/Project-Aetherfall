using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using Aetherfall.Campaign;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    internal static class StoryActorDesignRegressionChecks
    {
        [MenuItem("Aetherfall/11. Story actor profile regressions")]
        public static void Run()
        {
            string path=Path.GetFullPath(Path.Combine(Application.dataPath,"..","audio-qa","voice-inventory.json"));
            if(!File.Exists(path))throw new FileNotFoundException("Voice inventory is required for character-profile regression.",path);
            string json=File.ReadAllText(path);
            Match map=Regex.Match(json,"\"bySpeaker\"\\s*:\\s*\\{(?<roles>[\\s\\S]*?)\\n\\s*\\}");
            Require(map.Success,"speaker inventory section");
            MatchCollection roles=Regex.Matches(map.Groups["roles"].Value,"\"([^\"\\r\\n]+)\"\\s*:\\s*\\d+");
            Require(roles.Count==51,"complete 51-role roster");
            var names=new HashSet<string>(StringComparer.Ordinal);
            var appearances=new HashSet<string>(StringComparer.Ordinal);
            foreach(Match role in roles)
            {
                string name=role.Groups[1].Value;
                Require(names.Add(name),"unique speaker name: "+name);
                StoryActorAppearance appearance=StoryActorDesign.For(name);
                Require(appearance.Name==name,"stable profile identity: "+name);
                Require(appearance.Stature>=.9f&&appearance.Stature<=1.1f&&appearance.Build>=.85f&&appearance.Build<=1.2f,
                    "bounded silhouette: "+name);
                Require(appearance.FaceWidth>=.9f&&appearance.FaceWidth<=1.1f&&appearance.FaceHeight>=.9f&&appearance.FaceHeight<=1.1f,
                    "bounded facial proportions: "+name);
                Require(appearance.HairStyle>=0&&appearance.HairStyle<4&&appearance.Equipment>=0&&appearance.Equipment<3,
                    "valid hair/equipment profile: "+name);
                Require(Finite(appearance.Clothing)&&Finite(appearance.Skin)&&Finite(appearance.Hair)&&Finite(appearance.Iris),
                    "finite profile colors: "+name);
                string signature=string.Join("|",new[]
                {
                    appearance.Clothing.r.ToString("F3",CultureInfo.InvariantCulture),
                    appearance.Clothing.g.ToString("F3",CultureInfo.InvariantCulture),
                    appearance.Clothing.b.ToString("F3",CultureInfo.InvariantCulture),
                    appearance.Skin.r.ToString("F3",CultureInfo.InvariantCulture),
                    appearance.Skin.g.ToString("F3",CultureInfo.InvariantCulture),
                    appearance.Hair.r.ToString("F3",CultureInfo.InvariantCulture),
                    appearance.Iris.g.ToString("F3",CultureInfo.InvariantCulture),
                    appearance.Stature.ToString("F3",CultureInfo.InvariantCulture),
                    appearance.Build.ToString("F3",CultureInfo.InvariantCulture),
                    appearance.FaceWidth.ToString("F3",CultureInfo.InvariantCulture),
                    appearance.HairStyle.ToString(CultureInfo.InvariantCulture),
                    appearance.Equipment.ToString(CultureInfo.InvariantCulture),
                    appearance.Helmet.ToString(),appearance.Beard.ToString()
                });
                Require(appearances.Add(signature),"distinct visual signature: "+name);
            }

            string[] protagonists={"Kaelen","Lyra","Nera","Selin","Yara","Meret","Bo","Imani","Mara","Tarek","Vex"};
            for(int i=0;i<protagonists.Length;i++)
            for(int j=i+1;j<protagonists.Length;j++)
                Require(StoryActorDesign.For(protagonists[i]).Clothing!=StoryActorDesign.For(protagonists[j]).Clothing,
                    "distinct named-character palettes");
            Require(StoryActorDesign.For("Yara").Helmet&&StoryActorDesign.For("Imani").Helmet&&
                StoryActorDesign.For("Vex").Helmet,"protective silhouettes");
            Require(StoryActorDesign.For("Bo").Beard&&StoryActorDesign.For("Tarek").Beard,
                "distinctive named-character facial hair");
            string actorSource=File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath,"Scripts/Campaign/StoryActor.cs")));
            Require(actorSource.Contains("Linker Mundwinkel")&&actorSource.Contains("Rechter Mundwinkel"),
                "separate left and right animated mouth corners");
            RequireEmotion("Danke, du hast uns gerettet.","Warm",
                "positive dialogue expression");
            RequireEmotion("Hörst du das?","Curious",
                "question dialogue expression");
            RequireEmotion("Achtung, Gefahr voraus!","Concerned",
                "warning dialogue expression");
            RequireEmotion("Ich vermisse sie.","Sad",
                "sad dialogue expression");
            RequireEmotion("Verdammt, wir wurden verraten!","Angry",
                "angry dialogue expression");
            RequireEmotion("Der Weg ist frei.","Neutral",
                "neutral dialogue expression");
            Debug.Log("Story actor profile regressions passed: 51 story roles and 11 individually styled protagonists.");
        }

        private static bool Finite(Color color) => !float.IsNaN(color.r)&&!float.IsInfinity(color.r)&&
            !float.IsNaN(color.g)&&!float.IsInfinity(color.g)&&!float.IsNaN(color.b)&&!float.IsInfinity(color.b);

        private static void RequireEmotion(string text,string expected,string name)
        {
            Type type=typeof(StoryActorDesign).Assembly.GetType("Aetherfall.Campaign.StoryActorPerformance",true);
            MethodInfo classify=type.GetMethod("ClassifyEmotion",BindingFlags.Static|BindingFlags.NonPublic);
            Require(classify!=null&&classify.Invoke(null,new object[]{text}).ToString()==expected,name);
        }

        private static void Require(bool condition,string name)
        {
            if(!condition)throw new InvalidOperationException("Story actor design regression failed: "+name);
        }
    }
}