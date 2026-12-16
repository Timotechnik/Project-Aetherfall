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
        internal void Initialize(Transform lip,Transform a,Transform b)
        {
            mouth=lip;left=a;right=b;phase=transform.position.x*.031f+transform.position.z*.017f;
        }
        internal void Perform(float amplitude,bool speaking,float dt)
        {
            if(!mouth)return;
            openness=Mathf.MoveTowards(openness,speaking?Mathf.Clamp01(amplitude*8f):0f,dt*10f);
            gesture=Mathf.MoveTowards(gesture,speaking?1f:0f,dt*3f);
            mouth.localScale=new Vector3(.095f,.014f+.055f*openness,.019f);
            float beat=Mathf.Sin(Time.unscaledTime*3.1f+phase)*gesture;
            float idle=Mathf.Sin(Time.unscaledTime*1.6f+phase)*(1f-gesture)*2f;
            if(left)left.localRotation=Quaternion.Euler(idle-gesture*(9f+12f*openness),0,-5f-gesture*4f);
            if(right)right.localRotation=Quaternion.Euler(-idle-gesture*(11f+15f*openness+5f*beat),0,5f+gesture*7f);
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
