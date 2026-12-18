using System;
using Aetherfall.Audio;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    internal static class DialogueVisemeRegressionChecks
    {
        [MenuItem("Aetherfall/10. Dialogue viseme regressions")]
        public static void Run()
        {
            Require(DialogueVisemeTimeline.At("m",0f,1f)==DialogueViseme.Closed,"closed bilabial");
            Require(DialogueVisemeTimeline.At("a",0f,1f)==DialogueViseme.Open,"open vowel");
            Require(DialogueVisemeTimeline.At("i",0f,1f)==DialogueViseme.Wide,"wide vowel");
            Require(DialogueVisemeTimeline.At("o",0f,1f)==DialogueViseme.Round,"rounded vowel");
            Require(DialogueVisemeTimeline.At("sch",0f,1f)==DialogueViseme.Neutral,"German consonant cluster");
            Require(DialogueVisemeTimeline.At("ei",0f,1f)==DialogueViseme.Wide,"German diphthong");
            Require(DialogueVisemeTimeline.At("au",0f,1f)==DialogueViseme.Round,"rounded diphthong");
            Require(DialogueVisemeTimeline.At("",0f,1f)==DialogueViseme.Neutral,"empty text");
            Require(DialogueVisemeTimeline.At("a",0f,0f)==DialogueViseme.Neutral,"zero-duration clip");
            Require(DialogueVisemeTimeline.At("a",float.NaN,1f)==DialogueViseme.Neutral,"non-finite playback time");
            Require(DialogueVisemeTimeline.At("p",1f,1f)==DialogueViseme.Closed,"clip end boundary");
            Debug.Log("Dialogue viseme regression checks passed: vowel, closure, diphthong and invalid-timing cases.");
        }

        private static void Require(bool condition,string name)
        {
            if(!condition)throw new InvalidOperationException("Dialogue viseme regression failed: "+name);
        }
    }
}