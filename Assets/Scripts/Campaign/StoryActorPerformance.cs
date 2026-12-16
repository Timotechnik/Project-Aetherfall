using UnityEngine;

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
        internal void Initialize(Transform lip,Transform a,Transform b)
        {
            mouth=lip;left=a;right=b;phase=transform.position.x*.031f+transform.position.z*.017f;
            eyeA=transform.Find("Linkes Auge");eyeB=transform.Find("Rechtes Auge");
            if(eyeA)eyeScaleA=eyeA.localScale;
            if(eyeB)eyeScaleB=eyeB.localScale;
        }
        internal void Perform(float amplitude,bool speaking,float dt)
        {
            lastPerformance=Time.unscaledTime;
            if(!mouth)return;
            openness=Mathf.MoveTowards(openness,speaking?Mathf.Clamp01(amplitude*8f):0f,dt*10f);
            gesture=Mathf.MoveTowards(gesture,speaking?1f:0f,dt*3f);
            mouth.localScale=new Vector3(.095f,.014f+.055f*openness,.019f);
            float beat=Mathf.Sin(Time.unscaledTime*3.1f+phase)*gesture;
            float idle=Mathf.Sin(Time.unscaledTime*1.6f+phase)*(1f-gesture)*2f;
            if(left)left.localRotation=Quaternion.Euler(idle-gesture*(9f+12f*openness),0,-5f-gesture*4f);
            if(right)right.localRotation=Quaternion.Euler(-idle-gesture*(11f+15f*openness+5f*beat),0,5f+gesture*7f);
        }
        private void LateUpdate()
        {
            float now=Time.unscaledTime;
            float cycle=Mathf.Repeat(now+phase,4.7f);
            float blink=cycle<.16f?1f-Mathf.Sin(cycle/.16f*Mathf.PI)*.92f:1f;
            if(eyeA)eyeA.localScale=new Vector3(eyeScaleA.x,eyeScaleA.y*blink,eyeScaleA.z);
            if(eyeB)eyeB.localScale=new Vector3(eyeScaleB.x,eyeScaleB.y*blink,eyeScaleB.z);
            if(now-lastPerformance>.15f)
            {
                Perform(0f,false,Time.unscaledDeltaTime);
                lastPerformance=-100f;
            }
        }
        internal void ResetPose()
        {
            openness=gesture=0;
            if(mouth)mouth.localScale=new Vector3(.095f,.014f,.019f);
            if(left)left.localRotation=Quaternion.identity;
            if(right)right.localRotation=Quaternion.identity;
        }
    }
}
