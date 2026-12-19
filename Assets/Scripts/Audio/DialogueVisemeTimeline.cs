using UnityEngine;

namespace Aetherfall.Audio
{
    public enum DialogueViseme { Neutral, Closed, Open, Wide, Round }

    public static class DialogueVisemeTimeline
    {
        public static DialogueViseme At(string text,float playbackTime,float duration)
        {
            if(string.IsNullOrEmpty(text)||duration<=0f||float.IsNaN(playbackTime)||float.IsInfinity(playbackTime)||
                float.IsNaN(duration)||float.IsInfinity(duration))
                return DialogueViseme.Neutral;
            float total=TotalWeight(text);
            if(total<=0f)return DialogueViseme.Neutral;
            float target=Mathf.Clamp01(playbackTime/duration)*total;
            float elapsed=0f;
            for(int index=0;index<text.Length;)
            {
                int length=SegmentLength(text,index);
                float weight=SegmentWeight(text,index,length);
                if(target<=elapsed+weight)return SegmentShape(text,index,length);
                elapsed+=weight;
                index+=length;
            }
            return DialogueViseme.Neutral;
        }

        private static float TotalWeight(string text)
        {
            float total=0f;
            for(int index=0;index<text.Length;)
            {
                int length=SegmentLength(text,index);
                total+=SegmentWeight(text,index,length);
                index+=length;
            }
            return total;
        }

        private static int SegmentLength(string text,int index)
        {
            char current=char.ToLowerInvariant(text[index]);
            if(index+2<text.Length&&current=='s'&&char.ToLowerInvariant(text[index+1])=='c'&&
                char.ToLowerInvariant(text[index+2])=='h')return 3;
            if(index+1>=text.Length)return 1;
            char next=char.ToLowerInvariant(text[index+1]);
            if((current=='c'&&next=='h')||(current=='e'&&next=='i')||(current=='i'&&next=='e')||
                (current=='a'&&next=='u')||(current=='e'&&next=='u')||(current=='ä'&&next=='u')||
                (current=='q'&&next=='u'))return 2;
            return 1;
        }

        private static float SegmentWeight(string text,int index,int length)
        {
            if(length>1)return length==3 ? .17f : .15f;
            char value=char.ToLowerInvariant(text[index]);
            if(char.IsWhiteSpace(value))return .055f;
            if(!char.IsLetter(value))return .09f;
            if(IsVowel(value))return .19f;
            if(value=='m'||value=='b'||value=='p')return .14f;
            return .105f;
        }

        private static DialogueViseme SegmentShape(string text,int index,int length)
        {
            char current=char.ToLowerInvariant(text[index]);
            if(length>1)
            {
                char next=char.ToLowerInvariant(text[index+1]);
                if((current=='e'&&next=='i')||(current=='i'&&next=='e'))return DialogueViseme.Wide;
                if((current=='a'&&next=='u')||(current=='e'&&next=='u')||
                    (current=='ä'&&next=='u')||(current=='q'&&next=='u'))return DialogueViseme.Round;
                return DialogueViseme.Neutral;
            }
            if(current=='m'||current=='b'||current=='p')return DialogueViseme.Closed;
            if(current=='a'||current=='ä')return DialogueViseme.Open;
            if(current=='e'||current=='i'||current=='y')return DialogueViseme.Wide;
            if(current=='o'||current=='ö'||current=='u'||current=='ü'||current=='w')return DialogueViseme.Round;
            return DialogueViseme.Neutral;
        }

        private static bool IsVowel(char value) => value=='a'||value=='ä'||value=='e'||value=='i'||
            value=='o'||value=='ö'||value=='u'||value=='ü'||value=='y';
    }
}