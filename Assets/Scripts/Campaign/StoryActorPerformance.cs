using UnityEngine;
using Aetherfall.Audio;

namespace Aetherfall.Campaign
{
    // Procedural performance works on the current placeholder character models.
    // Replace this component with authored face/rig animation when final meshes arrive.
    internal sealed class StoryActorPerformance : MonoBehaviour
    {
        private Transform mouth,left,right;
        private float openness,gesture;
        private float phase;
        private Transform eyeA,eyeB;
        private Vector3 eyeScaleA,eyeScaleB;
        private float lastPerformance=-100f;
        private Transform bootA,bootB;
        private Vector3 bootPositionA,bootPositionB,previousPosition;
        private float gait,walkBlend;
        private Transform jacket;
        private Vector3 jacketScale;
        private Transform[] faceParts;
        private Vector3[] facePositions;
        private Quaternion[] faceRotations;
        private Vector3[] faceScales;
        private static readonly Vector3 HeadCenter=new Vector3(0,1.20f,0);
        private Transform legA,legB,soleA,soleB,capA,capB;
        private Vector3 capRestA,capRestB;
        private Vector3 legRestA,legRestB,soleRestA,soleRestB;
        private string emotionText;
        private StoryActorEmotion emotion;
        private float expressionAmount;
        private CivilPose civilianPose;
        private float civilianBlend;
        internal void SetCivilianPose(CivilPose pose){civilianPose=pose;}

        internal void Initialize(Transform lip,Transform a,Transform b)
        {
            mouth=lip;left=a;right=b;phase=transform.position.x*.031f+transform.position.z*.017f;
            previousPosition=transform.position;
            jacket=transform.Find("Jacke");if(jacket)jacketScale=jacket.localScale;
            bootA=transform.Find("Linker Stiefel");bootB=transform.Find("Rechter Stiefel");
            legA=transform.Find("Linkes Hosenbein");legB=transform.Find("Rechtes Hosenbein");
            soleA=transform.Find("Linke Stiefelsohle");soleB=transform.Find("Rechte Stiefelsohle");
            capA=transform.Find("Linke Stiefelkappe");capB=transform.Find("Rechte Stiefelkappe");
            if(capA)capRestA=capA.localPosition;if(capB)capRestB=capB.localPosition;
            if(legA)legRestA=legA.localPosition;if(legB)legRestB=legB.localPosition;
            if(soleA)soleRestA=soleA.localPosition;if(soleB)soleRestB=soleB.localPosition;
            if(bootA)bootPositionA=bootA.localPosition;
            if(bootB)bootPositionB=bootB.localPosition;
            eyeA=transform.Find("Linkes Auge");eyeB=transform.Find("Rechtes Auge");
            if(eyeA)eyeScaleA=eyeA.localScale;
            if(eyeB)eyeScaleB=eyeB.localScale;
            var parts=new System.Collections.Generic.List<Transform>();
            foreach(Transform child in transform)
                if(child.name=="Kiefer"||child.name=="Wange"||child.name=="Hinterhaar"||child.name=="Seitenscheitel"||child.name=="Kurzer Haaransatz"||child.name=="Kopf"||child.name=="Kopfschutz"||child.name=="Haar"||child.name=="Nase"||child.name=="Ohr"||child.name=="Linke Augenbraue"||child.name=="Rechte Augenbraue"||child.name=="Linker Mundwinkel"||child.name=="Rechter Mundwinkel"||child.name.EndsWith(" Iris")||child.name.EndsWith(" Pupille")||child==eyeA||child==eyeB||child==mouth)parts.Add(child);
            faceParts=parts.ToArray();facePositions=new Vector3[faceParts.Length];faceRotations=new Quaternion[faceParts.Length];faceScales=new Vector3[faceParts.Length];
            for(int i=0;i<faceParts.Length;i++){facePositions[i]=faceParts[i].localPosition;faceRotations[i]=faceParts[i].localRotation;faceScales[i]=faceParts[i].localScale;}
        }
        internal void Perform(float amplitude,bool speaking,float dt,DialogueViseme viseme=DialogueViseme.Neutral)
        {
            lastPerformance=Time.unscaledTime;
            if(!mouth)return;
            float shapeOpenness=.22f;
            float targetWidth=.095f;
            float targetDepth=.019f;
            switch(viseme)
            {
                case DialogueViseme.Closed:shapeOpenness=.04f;targetWidth=.08f;targetDepth=.017f;break;
                case DialogueViseme.Open:shapeOpenness=.95f;targetDepth=.024f;break;
                case DialogueViseme.Wide:shapeOpenness=.55f;targetWidth=.12f;break;
                case DialogueViseme.Round:shapeOpenness=.62f;targetWidth=.068f;targetDepth=.025f;break;
            }
            float audioOpenness=Mathf.Clamp01(amplitude*8f);
            float targetOpenness=speaking?shapeOpenness*.7f+audioOpenness*.3f:0f;
            openness=Mathf.MoveTowards(openness,targetOpenness,dt*10f);
            gesture=Mathf.MoveTowards(gesture,speaking?1f:0f,dt*3f);
            Vector3 mouthScale=mouth.localScale;
            mouthScale.x=Mathf.MoveTowards(mouthScale.x,speaking?targetWidth:.095f,dt*.35f);
            mouthScale.y=.014f+.055f*openness;
            mouthScale.z=Mathf.MoveTowards(mouthScale.z,speaking?targetDepth:.019f,dt*.08f);
            mouth.localScale=mouthScale;
            float beat=Mathf.Sin(Time.unscaledTime*3.1f+phase)*gesture;
            float idle=Mathf.Sin(Time.unscaledTime*1.6f+phase)*(1f-gesture)*2f;
            if(left)left.localRotation=Quaternion.Euler(idle-gesture*(9f+12f*openness),0,-5f-gesture*4f);
            if(right)right.localRotation=Quaternion.Euler(-idle-gesture*(11f+15f*openness+5f*beat),0,5f+gesture*7f);
        }
        internal void SetEmotion(string text)
        {
            text=text??string.Empty;
            if(emotionText==text)return;
            emotionText=text;
            StoryActorEmotion next=ClassifyEmotion(text);
            if(next!=emotion)expressionAmount=0f;
            emotion=next;
        }
        internal static StoryActorEmotion ClassifyEmotion(string text)
        {
            if(string.IsNullOrWhiteSpace(text))return StoryActorEmotion.Neutral;
            if(ContainsCue(text,"verdammt","hasse","hass","wütend","zorn","wut"))return StoryActorEmotion.Angry;
            if(ContainsCue(text,"traurig","verloren","vermisst","vermiss","mein beileid","tut mir leid","schmerz","gestorben"))return StoryActorEmotion.Sad;
            if(ContainsCue(text,"angst","sorge","gefahr","fürchte","vorsicht","achtung","sterben","gefährlich"))return StoryActorEmotion.Concerned;
            if(ContainsCue(text,"danke","freue","freut","glücklich","geschafft","hoffnung","wunderbar","willkommen"))return StoryActorEmotion.Warm;
            if(text.IndexOf('?')>=0)return StoryActorEmotion.Curious;
            return StoryActorEmotion.Neutral;
        }
        private static bool ContainsCue(string text,params string[] cues)
        {
            foreach(string cue in cues)
                if(text.IndexOf(cue,System.StringComparison.OrdinalIgnoreCase)>=0)return true;
            return false;
        }
        private void LateUpdate()
        {
            float dt=Time.unscaledDeltaTime;
            if(dt<=0f){previousPosition=transform.position;return;}
            float now=Time.unscaledTime;
            Vector3 movement=transform.position-previousPosition;previousPosition=transform.position;movement.y=0;
            float distance=movement.magnitude;
            if(distance>=2f){walkBlend=0f;gait=0f;}
            float target=dt>0f&&distance<2f?Mathf.Clamp01(distance/Mathf.Max(.001f,dt)/1.35f):0f;
            walkBlend=Mathf.MoveTowards(walkBlend,target,Time.unscaledDeltaTime*5f);
            if(distance<2f&&dt>0f)gait=Mathf.Repeat(gait+distance*7f,Mathf.PI*2f);
            float stride=Mathf.Sin(gait)*walkBlend;
            expressionAmount=Mathf.MoveTowards(expressionAmount,emotion==StoryActorEmotion.Neutral?0f:1f,Time.unscaledDeltaTime*4f);
            if(jacket)jacket.localScale=Vector3.Scale(jacketScale,new Vector3(1f+Mathf.Sin(now*1.8f+phase)*.012f*(1f-walkBlend),1f,1f+Mathf.Sin(now*1.8f+phase)*.018f*(1f-walkBlend)));
            Vector3 stepA=new Vector3(0,Mathf.Max(0,stride)*.09f,stride*.12f);
            Vector3 stepB=new Vector3(0,Mathf.Max(0,-stride)*.09f,-stride*.12f);
            if(bootA)bootA.localPosition=bootPositionA+stepA;
            if(bootB)bootB.localPosition=bootPositionB+stepB;
            if(soleA)soleA.localPosition=soleRestA+stepA;
            if(soleB)soleB.localPosition=soleRestB+stepB;
            if(capA)capA.localPosition=capRestA+stepA;
            if(capB)capB.localPosition=capRestB+stepB;
            if(legA){legA.localPosition=legRestA+stepA*.45f;legA.localRotation=Quaternion.Euler(stride*12f,0,0);}
            if(legB){legB.localPosition=legRestB+stepB*.45f;legB.localRotation=Quaternion.Euler(-stride*12f,0,0);}
            // Rotate the complete face around a common pivot without changing hierarchy or dialogue anchors.
            Quaternion nod=Quaternion.Euler(Mathf.Sin(now*2.7f+phase)*gesture*3f+stride*1.5f,Mathf.Sin(now*.8f+phase)*(1f-gesture)*3f,0);
            ApplyFacialPose(nod);
            float cycle=Mathf.Repeat(now+phase,4.7f);
            float blink=cycle<.16f?1f-Mathf.Sin(cycle/.16f*Mathf.PI)*.92f:1f;
            if(faceParts!=null)for(int i=0;i<faceParts.Length;i++)if(faceParts[i]&&(faceParts[i].name.EndsWith(" Iris")||faceParts[i].name.EndsWith(" Pupille")))
            {
                var scale=faceScales[i];scale.y*=blink;faceParts[i].localScale=scale;
            }
            if(eyeA)eyeA.localScale=new Vector3(eyeScaleA.x,eyeScaleA.y*blink,eyeScaleA.z);
            if(eyeB)eyeB.localScale=new Vector3(eyeScaleB.x,eyeScaleB.y*blink,eyeScaleB.z);
            if(now-lastPerformance>.15f)
            {
                Perform(0f,false,Time.unscaledDeltaTime);
                lastPerformance=-100f;
                if(left)left.localRotation*=Quaternion.Euler(stride*18f,0,0);
                if(right)right.localRotation*=Quaternion.Euler(-stride*18f,0,0);
                // Only ambient residents choose these poses; authored dialogue gestures retain priority.
                float desired=civilianPose==CivilPose.Idle?0f:civilianPose==CivilPose.Carry?1f:1f-walkBlend;
                civilianBlend=Mathf.MoveTowards(civilianBlend,desired,dt*4f);
                ApplyCivilianPose(now);
            }
        }

#if UNITY_EDITOR
        internal void ReferenceCivilianPose(CivilPose pose,float elapsed)
        {
            civilianPose=pose;civilianBlend=1f;
            ApplyCivilianPose(elapsed);
        }
#endif

        private void ApplyCivilianPose(float now)
        {
            if(civilianBlend<=.001f)return;
            float beat=Mathf.Sin(now*2.7f+phase),slow=Mathf.Sin(now*1.3f+phase);
            Vector3 a=new Vector3(0,0,-6),b=new Vector3(0,0,6);
            switch(civilianPose)
            {
                case CivilPose.Inspect:a.x=26;b.x=42+beat*8f;break;
                case CivilPose.Repair:a.x=40+beat*12f;b.x=48-beat*12f;break;
                case CivilPose.Sort:a.x=38+beat*13f;b.x=38-beat*13f;break;
                case CivilPose.Carry:a.x=b.x=50;a.z=25;b.z=-25;break;
                case CivilPose.Care:a.x=45+slow*5f;b.x=35-slow*7f;break;
                case CivilPose.Garden:a.x=23;b.x=42+slow*12f;break;
                case CivilPose.Radio:a.x=18;b.x=67+slow*3f;b.z=18;break;
                case CivilPose.Talk:a.x=15+slow*8f;b.x=34+beat*11f;break;
                case CivilPose.Listen:a.x=6;b.x=8;break;
            }
            if(left)left.localRotation=Quaternion.Slerp(left.localRotation,Quaternion.Euler(a),civilianBlend);
            if(right)right.localRotation=Quaternion.Slerp(right.localRotation,Quaternion.Euler(b),civilianBlend);
        }
        private void ApplyFacialPose(Quaternion nod)
        {
            if(faceParts==null)return;
            for(int i=0;i<faceParts.Length;i++)if(faceParts[i])
            {
                Vector3 expressionOffset=Vector3.zero;
                float browTilt=0f;
                float mouthTilt=0f;
                float side=faceParts[i].name=="Linke Augenbraue"||faceParts[i].name=="Linker Mundwinkel"?-1f:1f;
                if(faceParts[i].name=="Linke Augenbraue"||faceParts[i].name=="Rechte Augenbraue")
                {
                    switch(emotion)
                    {
                        case StoryActorEmotion.Curious:expressionOffset.y=.025f;browTilt=-side*5f;break;
                        case StoryActorEmotion.Warm:expressionOffset.y=.012f;browTilt=side*4f;break;
                        case StoryActorEmotion.Concerned:expressionOffset.y=.018f;browTilt=-side*9f;break;
                        case StoryActorEmotion.Angry:expressionOffset.y=-.012f;browTilt=side*12f;break;
                        case StoryActorEmotion.Sad:expressionOffset.y=-.012f;browTilt=-side*7f;break;
                    }
                    expressionOffset*=expressionAmount;
                    browTilt*=expressionAmount;
                }
                else if(faceParts[i].name=="Linker Mundwinkel"||faceParts[i].name=="Rechter Mundwinkel")
                {
                    switch(emotion)
                    {
                        case StoryActorEmotion.Warm:expressionOffset.y=.003f;mouthTilt=side*20f;break;
                        case StoryActorEmotion.Concerned:expressionOffset.y=-.002f;mouthTilt=-side*5f;break;
                        case StoryActorEmotion.Angry:expressionOffset.y=-.004f;mouthTilt=-side*12f;break;
                        case StoryActorEmotion.Sad:expressionOffset.y=-.005f;mouthTilt=-side*20f;break;
                    }
                    expressionOffset*=expressionAmount;
                    mouthTilt*=expressionAmount;
                }
                faceParts[i].localPosition=HeadCenter+nod*(facePositions[i]+expressionOffset-HeadCenter);
                faceParts[i].localRotation=nod*faceRotations[i]*Quaternion.Euler(0,0,browTilt+mouthTilt);
            }
        }
        internal void ResetPose()
        {
            openness=gesture=walkBlend=civilianBlend=0;
            civilianPose=CivilPose.Idle;
            emotionText=string.Empty;emotion=StoryActorEmotion.Neutral;expressionAmount=0f;
            lastPerformance=-100f;
            if(faceParts!=null)for(int i=0;i<faceParts.Length;i++)if(faceParts[i]){faceParts[i].localPosition=facePositions[i];faceParts[i].localRotation=faceRotations[i];faceParts[i].localScale=faceScales[i];}
            previousPosition=transform.position;gait=0f;
            if(jacket)jacket.localScale=jacketScale;
            if(eyeA)eyeA.localScale=eyeScaleA;if(eyeB)eyeB.localScale=eyeScaleB;
            if(bootA)bootA.localPosition=bootPositionA;if(bootB)bootB.localPosition=bootPositionB;
            if(soleA)soleA.localPosition=soleRestA;if(soleB)soleB.localPosition=soleRestB;
            if(capA)capA.localPosition=capRestA;if(capB)capB.localPosition=capRestB;
            if(legA){legA.localPosition=legRestA;legA.localRotation=Quaternion.identity;}
            if(legB){legB.localPosition=legRestB;legB.localRotation=Quaternion.identity;}
            if(mouth)mouth.localScale=new Vector3(.095f,.014f,.019f);
            if(left)left.localRotation=Quaternion.identity;
            if(right)right.localRotation=Quaternion.identity;
        }
    }
    internal enum StoryActorEmotion { Neutral, Curious, Warm, Concerned, Angry, Sad }
}