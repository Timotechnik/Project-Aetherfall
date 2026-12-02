using System;
using System.Collections.Generic;
using Aetherfall.Campaign;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.UI;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Audio
{
    internal sealed class RegionalSoundscape : MonoBehaviour
    {
        private const int Rate=22050;
        private readonly AudioClip[] beds=new AudioClip[5];
        private readonly AudioClip[] steps=new AudioClip[5];
        private readonly Dictionary<string,AudioClip> localClips=new Dictionary<string,AudioClip>();
        private readonly AudioClip[] events=new AudioClip[5];
        private readonly Dictionary<AudioSource,string> emitterMissions=new Dictionary<AudioSource,string>();
        private AudioSource transientSource,vehicleSource;
        private AudioClip engine;
        private bool wasGrounded;
        private float eventAt,duck=1f;
        private static readonly string[] PlaceStyles={"Wreck","Pump","Bunker","Market","Tower","Dock","Gate","Crystal","Lab","Bridge","Factory","Rail","Garden","Core"};
        private readonly AudioSource[] layers=new AudioSource[2];
        private readonly List<AudioSource> emitters=new List<AudioSource>();
        private AudioSource footsteps;
        private int active,zone=-1;
        private float fade=1f,stepDistance,refreshAt;
        private Vector3 previousPosition;
        private bool positioned;
        private float master=.7f,environment=.8f;
        internal static RegionalSoundscape Instance {get;private set;}
        internal void SetVolume(float volume,float ambience){master=Mathf.Clamp01(volume);environment=Mathf.Clamp01(ambience);}
        private void Awake()
        {
            Instance=this;
            SetVolume(PlayerPrefs.GetFloat("volume",.7f),PlayerPrefs.GetFloat("environmentVolume",.8f));
            for(int i=0;i<5;i++){beds[i]=Bed(i);steps[i]=Step(i);events[i]=Event(i);}
            foreach(string style in PlaceStyles)localClips[style]=Local(style);
            transientSource=Source(gameObject,false,false);
            vehicleSource=Source(gameObject,false,true);
            engine=Engine();vehicleSource.clip=engine;vehicleSource.volume=0;
            eventAt=Time.unscaledTime+8f;
            for(int i=0;i<2;i++){layers[i]=Source(gameObject,false,true);layers[i].volume=0;}
            footsteps=Source(gameObject,false,false);
            var atlas=WorldAtlas.Current;
            if(atlas!=null)
                foreach(var place in atlas.Places)
                {
                    var site=place.Site;
                    var obj=new GameObject("Umgebungston – "+site.Name);
                    obj.transform.SetParent(transform,false);
                    obj.transform.position=site.Position+new Vector3(0,2,-20);
                    var s=Source(obj,true,true);
                    s.clip=localClips[place.Style];s.minDistance=6;s.maxDistance=65;s.rolloffMode=AudioRolloffMode.Linear;
                    s.volume=0;
                    obj.SetActive(false);emitters.Add(s);
                    var history=EnvironmentStoryWorld.Instance;
                    if(history){var record=history.ForSite(site);if(record!=null)emitterMissions[s]=record.Mission;}
                }
        }
        private static AudioSource Source(GameObject obj,bool spatial,bool loop)
        {
            var s=obj.AddComponent<AudioSource>();s.playOnAwake=false;s.loop=loop;
            s.spatialBlend=spatial?1:0;s.dopplerLevel=0;s.priority=spatial?150:120;
            return s;
        }
        private void Update()
        {
            var player=PlayerController.Instance;var game=GameManager.Instance;
            if(!player||!game)return;
            float dt=Time.unscaledDeltaTime;
            bool dialogue=CampaignConversation.IsOpen||(DialogueVoice.Instance&&DialogueVoice.Instance.Speaking);
            bool playing=game.HasStarted;
            float targetDuck=dialogue ? .24f : Time.timeScale==0 ? .45f : 1f;
            duck=Mathf.MoveTowards(duck,targetDuck,dt*2.8f);
            float mix=master*environment*(playing ? 1f : .12f)*duck;
            int next=DynamicWeatherAndZones.GetZone(player.transform.position);
            if(next!=zone)
            {
                zone=next;active=1-active;fade=0;
                layers[active].Stop();layers[active].clip=beds[zone];layers[active].volume=0;layers[active].Play();
            }
            fade=Mathf.Min(1,fade+dt/2.5f);
            layers[active].volume=mix*.42f*fade;
            layers[1-active].volume=mix*.42f*(1-fade);
            if(fade>=1&&layers[1-active].isPlaying)layers[1-active].Stop();
            if(Time.unscaledTime>=refreshAt)
            {
                refreshAt=Time.unscaledTime+.4f;
                foreach(var s in emitters)
                {
                    if(!s)continue;
                    bool near=(s.transform.position-player.transform.position).sqrMagnitude<68f*68f;
                    if(near&&!s.gameObject.activeSelf){s.gameObject.SetActive(true);s.Play();}
                    else if(!near&&s.gameObject.activeSelf){s.Stop();s.gameObject.SetActive(false);}
                }
            }
            foreach(var s in emitters)if(s&&s.gameObject.activeSelf)
            {
                bool restored=emitterMissions.TryGetValue(s,out string mission)&&CampaignDirector.Instance&&CampaignDirector.Instance.IsMissionComplete(mission);
                s.volume=mix*(restored ? .32f : .55f);
                s.pitch=restored ? .91f : 1f;
            }
            if(playing&&!dialogue&&Time.timeScale>0&&Time.unscaledTime>=eventAt)
            {
                transientSource.PlayOneShot(events[zone],mix*.32f);
                eventAt=Time.unscaledTime+12f+Mathf.PerlinNoise(player.transform.position.x*.02f,player.transform.position.z*.02f)*14f;
            }
            Vector3 position=player.transform.position;
            if(!positioned){positioned=true;previousPosition=position;}
            Vector3 movement=position-previousPosition;movement.y=0;previousPosition=position;
            bool grounded=player.Controller.isGrounded;
            bool driving=playing&&Time.timeScale>0&&player.IsInVehicle&&player.currentHealth>0;
            if(driving)
            {
                if(!vehicleSource.isPlaying)vehicleSource.Play();
                float speed=movement.magnitude/Mathf.Max(dt,.001f);
                vehicleSource.pitch=Mathf.Lerp(vehicleSource.pitch,Mathf.Clamp(.65f+speed/24f,.65f,1.8f),dt*4f);
                vehicleSource.volume=mix*.42f;
            }
            else if(vehicleSource.isPlaying)vehicleSource.Stop();
            if(playing&&Time.timeScale>0&&!player.IsInVehicle&&grounded&&!wasGrounded&&player.currentHealth>0)
                footsteps.PlayOneShot(steps[zone],mix*.38f);
            wasGrounded=grounded;
            if(!playing||Time.timeScale==0||player.IsInVehicle||!grounded||player.currentHealth<=0||movement.magnitude>8)
            {stepDistance=0;return;}
            if(movement.sqrMagnitude<.000001f)return;
            stepDistance+=movement.magnitude;
            bool sprint=GameInput.Current&&GameInput.Current.Boost;
            if(stepDistance>=(sprint?2.45f:1.75f))
            {
                stepDistance=0;
                footsteps.pitch=.94f+(Mathf.PerlinNoise(position.x,position.z)*.12f);
                footsteps.PlayOneShot(steps[zone],mix*(sprint ? .62f : .42f));
            }
        }
        private static AudioClip Clip(string name,float[] data)
        {
            var c=AudioClip.Create(name,data.Length,1,Rate,false);c.SetData(data,0);return c;
        }
        private static float Sine(float hz,float t)=>Mathf.Sin(2*Mathf.PI*hz*t);
        private static float SmoothNoise(System.Random rng,ref float state,float alpha)
        {state+=alpha*((float)(rng.NextDouble()*2-1)-state);return state;}
        private static AudioClip Bed(int z)
        {
            const int seconds=16;
            var data=new float[Rate*seconds];var rng=new System.Random(140+z);float low=0,mid=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/Rate;
                float l=SmoothNoise(rng,ref low,.004f),m=SmoothNoise(rng,ref mid,.055f);
                float wind=.5f+.25f*Sine(.125f,t)+.17f*Sine(.3125f,t);
                float pulse=.5f+.5f*Sine(.25f,t);
                float v;
                switch(z)
                {
                    case 0:v=l*wind*1.6f+m*(.35f+.22f*Sine(.1875f,t))+Sine(44,t)*.025f;break; // wet wind and water wash
                    case 1:v=l*wind*.6f+m*.15f+(Sine(110,t)+.42f*Sine(221,t))*.075f*pulse;break; // mineral resonance
                    case 2:v=l*.8f+m*.16f+Sine(48,t)*.07f+Sine(96,t)*.026f+Mathf.Pow(pulse,8)*m*.5f;break; // ventilation and machinery
                    case 3:v=l*wind*2f+m*wind*.42f+Sine(196,t)*.015f*pulse;break; // elevated wind
                    default:v=l*.55f+Sine(37,t)*.09f+Sine(74,t)*.04f*pulse+m*.08f;break; // isolated reactor
                }
                // zero endpoints, soft seamless transition on loop repeat
                float edge=Mathf.Min(1f,Mathf.Min(i,data.Length-1-i)/(Rate*.18f));
                data[i]=Mathf.Clamp(v*edge,-.85f,.85f);
            }
            return Clip("Region_"+z,data);
        }
        private static AudioClip Local(string style)
        {
            var data=new float[Rate*8];var rng=new System.Random(700+Array.IndexOf(PlaceStyles,style));float low=0,high=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/Rate;
                float n=SmoothNoise(rng,ref low,.045f),h=SmoothNoise(rng,ref high,.22f);
                float wave=.5f+.5f*Sine(.5f,t);
                float v;
                switch(style)
                {
                    case "Pump":v=Sine(52,t)*.09f+n*.55f+h*.14f*wave;break;
                    case "Dock":v=n*.65f*wave+h*.2f+Sine(95,t)*.018f;break;
                    case "Wreck":v=n*.22f+Sine(145,t)*.045f*Mathf.Pow(wave,9);break;
                    case "Bunker":v=Sine(43,t)*.05f+n*.16f+Sine(86,t)*.025f;break;
                    case "Market":v=n*.18f+h*.09f*wave+Sine(132,t)*.015f*Mathf.Pow(wave,4);break;
                    case "Tower":v=n*.6f*wave+Sine(240,t)*.022f*Mathf.Pow(wave,7);break;
                    case "Gate":v=Sine(60,t)*.045f+Sine(205,t)*.035f*Mathf.Pow(wave,10);break;
                    case "Crystal":v=(Sine(330,t)+Sine(494,t)*.35f)*.1f*wave;break;
                    case "Lab":v=Sine(120,t)*.05f+Sine(670,t)*.025f*Mathf.Pow(wave,15);break;
                    case "Bridge":v=n*.45f*wave+Sine(102,t)*.035f*Mathf.Pow(wave,6);break;
                    case "Factory":v=Sine(56,t)*.11f+n*.55f*Mathf.Pow(wave,6);break;
                    case "Rail":v=Sine(92,t)*.05f*Mathf.Pow(wave,8)+h*.18f*Mathf.Pow(wave,10);break;
                    case "Garden":v=n*.35f*wave+h*.12f*Mathf.Pow(wave,2);break;
                    default:v=(Sine(64,t)+Sine(128,t)*.45f)*.13f*(.65f+.35f*wave);break;
                }
                float edge=Mathf.Min(1f,Mathf.Min(i,data.Length-1-i)/(Rate*.12f));
                data[i]=Mathf.Clamp(v*edge,-.8f,.8f);
            }
            return Clip("Ortsquelle_"+style,data);
        }
        private static AudioClip Event(int z)
        {
            var data=new float[Rate*3];var rng=new System.Random(1840+z);float low=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/Rate,env=Mathf.Sin(Mathf.PI*i/(data.Length-1));
                float noise=SmoothNoise(rng,ref low,.07f);
                switch(z)
                {
                    case 0:data[i]=noise*env*.45f;break; // isolated gust/splash
                    case 1:data[i]=(Sine(410,t)*.09f+Sine(617,t)*.035f)*env*env;break; // resonance echo
                    case 2:data[i]=noise*env*.32f+Sine(175,t)*Mathf.Exp(-t*3)*.035f;break;
                    case 3:data[i]=noise*env*.55f;break;
                    default:data[i]=Sine(52,t)*env*.13f+noise*env*.13f;break;
                }
            }
            return Clip("Umgebungsereignis_"+z,data);
        }
        private static AudioClip Engine()
        {
            var data=new float[Rate*2];
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/Rate;
                data[i]=Sine(45,t)*.17f+Sine(90,t)*.07f+Sine(135,t)*.028f;
            }
            return Clip("Buggy Motor",data);
        }
        private static AudioClip Step(int z)
        {
            var data=new float[(int)(Rate*.23f)];var rng=new System.Random(920+z);float low=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/Rate,env=Mathf.Exp(-t*(z==2?22:30));
                float thump=Sine(z==2?100:75,t)*Mathf.Exp(-t*47);
                float grit=SmoothNoise(rng,ref low,z==1?.7f:.32f);
                float ring=z==2||z==4?Sine(350,t)*Mathf.Exp(-t*19)*.12f:0;
                data[i]=(thump*.34f+grit*.62f+ring)*env;
            }
            return Clip("Schritt_"+z,data);
        }
        private void OnDestroy()
        {
            if(Instance==this)Instance=null;
            foreach(var s in layers)if(s)s.Stop();
            foreach(var s in emitters)if(s)s.Stop();
            if(footsteps)footsteps.Stop();
            if(transientSource)transientSource.Stop();
            if(vehicleSource)vehicleSource.Stop();
            if(engine)Destroy(engine);
            foreach(var bank in new[]{beds,steps,events})foreach(var clip in bank)if(clip)Destroy(clip);
            foreach(var clip in localClips.Values)if(clip)Destroy(clip);
        }
    }
}
