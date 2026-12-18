using System.Collections.Generic;
using System.Linq;
using Aetherfall.Audio;
using Aetherfall.Campaign;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.UI
{
    // The persistent mission/settlement contact is reused. Other voices receive
    // temporary, non-colliding actors only for the current conversation.
    internal sealed class ConversationCast
    {
        private readonly Dictionary<string,Transform> actors=new Dictionary<string,Transform>();
        private readonly List<Transform> temporary=new List<Transform>();
        private Transform focus;
        private readonly Transform primary;
        internal ConversationCast(Transform contact,IEnumerable<string> names)
        {
            primary=contact;focus=contact;
            if(!contact)return;
            actors[contact.name]=contact;
            var player=PlayerController.Instance;
            Vector3 facing=player?player.transform.position-contact.position:Vector3.back;
            facing.y=0;
            if(facing.sqrMagnitude<.01f)facing=Vector3.back;
            facing.Normalize();
            Vector3 across=Vector3.Cross(Vector3.up,facing);
            int i=0;
            foreach(string name in names.Where(n=>n!="Kaelen"&&n!="Erzähler").Distinct())
            {
                if(actors.ContainsKey(name))continue;
                int side=i%2==0?1:-1;
                float row=1.35f+(i/2)*1.1f;
                Vector3 p=contact.position+across*(row*side)-facing*(.25f+i/2*.35f);
                // Keep the speaker feet aligned with nearby walkable terrain.
                if(Physics.Raycast(p+Vector3.up*2.5f,Vector3.down,out RaycastHit hit,5f,~(1<<2),QueryTriggerInteraction.Ignore))
                {
                    float y=hit.point.y+.76f;
                    if(Mathf.Abs(y-contact.position.y)<.8f)p.y=y;
                }
                var actor=StoryActor.Create(contact.parent,name,p,false);
                temporary.Add(actor);actors[name]=actor;i++;
            }
        }
        internal Transform Speaker(string name)
        {
            if(name=="Kaelen"||name=="Erzähler")return null;
            return actors.TryGetValue(name,out var actor)?actor:null;
        }
        internal void Select(string speaker)
        {
            var actor=Speaker(speaker);
            if(actor)focus=actor;
        }
        internal void Tick(string speaker,string text,float dt)
        {
            var player=PlayerController.Instance;
            if(!player)return;
            if(focus)player.FocusConversation(focus.position+Vector3.up*1.16f,dt);
            var voice=DialogueVoice.Instance;
            foreach(var pair in actors)
            {
                var actor=pair.Value;if(!actor)continue;
                Vector3 look=player.transform.position-actor.position;look.y=0;
                if(look.sqrMagnitude>.01f)actor.rotation=Quaternion.RotateTowards(actor.rotation,Quaternion.LookRotation(-look),150f*dt);
                bool activeLine=pair.Key==speaker;
                bool speaks=activeLine&&voice&&voice.Speaking;
                var performance=actor.GetComponent<StoryActorPerformance>();
                if(performance)
                {
                    performance.SetEmotion(activeLine?text:null);
                    performance.Perform(speaks?voice.MouthAmplitude:0,speaks,dt,
                        speaks?voice.CurrentViseme:DialogueViseme.Neutral);
                }
            }
        }
        internal void Dispose()
        {
            if(primary)
            {
                var performance=primary.GetComponent<StoryActorPerformance>();
                if(performance)performance.ResetPose();
            }
            foreach(var actor in temporary)if(actor)Object.Destroy(actor.gameObject);
            actors.Clear();temporary.Clear();focus=null;
        }
    }
}
