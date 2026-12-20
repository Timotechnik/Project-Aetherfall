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
        private sealed class LocalEmitter
        {
            internal string Style;
            internal Vector3 Position;
            internal string Mission;
            internal AudioSource Source;
            internal bool Restored;
        }

        private const int Rate=22050;
        private static readonly AudioClip[] beds=new AudioClip[5];
        private static readonly AudioClip[] steps=new AudioClip[5];
        private static readonly AudioClip[] events=new AudioClip[5];
        private static readonly Dictionary<string,AudioClip> localClips=new Dictionary<string,AudioClip>();
        private static readonly string[] PlaceStyles={"Wreck","Pump","Bunker","Market","Tower","Dock","Gate","Crystal","Lab","Bridge","Factory","Rail","Garden","Core"};
        private static AudioClip engine;
        private static readonly AudioClip[] natureClips=new AudioClip[3];
        private readonly AudioSource[] layers=new AudioSource[2];
        private readonly List<LocalEmitter> emitters=new List<LocalEmitter>();
        private readonly List<LocalEmitter> audible=new List<LocalEmitter>();
        private readonly Stack<AudioSource> emitterPool=new Stack<AudioSource>();
        private AudioSource transientSource,vehicleSource,footsteps;
        private readonly AudioSource[] natureSources=new AudioSource[3];
        private readonly Vector3[] natureLocations=new Vector3[2];
        private readonly float[] naturePresence=new float[2];
        private float habitatRefreshAt;
        private Vector3 habitatListener;
        private bool habitatSampled;
        private bool wasGrounded;
        private float eventAt,duck=1f;
        private int active,zone=-1;
        private float fade=1f,stepDistance,refreshAt;
        private Vector3 previousPosition;
        private bool positioned;
        private float master=.7f,environment=.8f;
        internal static RegionalSoundscape Instance {get;private set;}
        internal void SetVolume(float volume,float ambience){master=Mathf.Clamp01(volume);environment=Mathf.Clamp01(ambience);}

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSoundBank()
        {
            if(engine)Destroy(engine);
            engine=null;
            foreach(var bank in new[]{beds,steps,events})
                for(int i=0;i<bank.Length;i++)
                {
                    if(bank[i])Destroy(bank[i]);
                    bank[i]=null;
                }
            foreach(var clip in localClips.Values)if(clip)Destroy(clip);
            localClips.Clear();
            for(int i=0;i<natureClips.Length;i++)
            {
                if(natureClips[i])Destroy(natureClips[i]);
                natureClips[i]=null;
            }
        }

        private void Awake()
        {
            Instance=this;
            SetVolume(PlayerPrefs.GetFloat("volume",.7f),PlayerPrefs.GetFloat("environmentVolume",.8f));
            transientSource=Source(gameObject,false,false);
            vehicleSource=Source(gameObject,false,true);
            vehicleSource.volume=0;
            eventAt=Time.unscaledTime+8f;
            for(int i=0;i<2;i++){layers[i]=Source(gameObject,false,true);layers[i].volume=0;}
            footsteps=Source(gameObject,false,false);
            string[] naturalNames={"Wind im Laub","Uferwasser","Regen"};
            for(int i=0;i<natureSources.Length;i++)
            {
                var obj=new GameObject(naturalNames[i]);
                obj.transform.SetParent(transform,false);
                var source=Source(obj,i<2,true);
                source.minDistance=i==0?7f:5f;source.maxDistance=58f;
                source.rolloffMode=AudioRolloffMode.Linear;
                source.priority=166;
                source.volume=0;
                natureSources[i]=source;
            }
            var atlas=WorldAtlas.Current;
            var history=EnvironmentStoryWorld.Instance;
            if(atlas!=null)
                foreach(var place in atlas.Places)
                {
                    var site=place.Site;
                    var record=history?history.ForSite(site):null;
                    emitters.Add(new LocalEmitter
                    {
                        Style=place.Style, Position=site.Position+new Vector3(0,2,-20), Mission=record?.Mission
                    });
                }
        }

        private void RefreshEmitters(Vector3 position)
        {
            var campaign = CampaignDirector.Instance;
            for (int i = audible.Count - 1; i >= 0; i--)
            {
                LocalEmitter entry = audible[i];
                if ((entry.Position - position).sqrMagnitude <= 70f * 70f) continue;
                entry.Source.Stop();
                entry.Source.clip = null;
                emitterPool.Push(entry.Source);
                entry.Source = null;
                audible.RemoveAt(i);
            }

            bool generated = false;
            foreach (LocalEmitter entry in emitters)
            {
                if (entry.Source)
                {
                    entry.Restored = entry.Mission != null && campaign && campaign.IsMissionComplete(entry.Mission);
                    continue;
                }
                if ((entry.Position - position).sqrMagnitude >= 68f * 68f) continue;
                if (!localClips.TryGetValue(entry.Style, out AudioClip clip))
                {
                    if (generated) continue;
                    clip = Local(entry.Style);
                    localClips.Add(entry.Style, clip);
                    generated = true;
                }

                AudioSource source;
                if (emitterPool.Count > 0) source = emitterPool.Pop();
                else
                {
                    var emitter = new GameObject("Zivile Ortsgeräusche");
                    emitter.transform.SetParent(transform, false);
                    source = Source(emitter, true, true);
                    source.minDistance = 6f;
                    source.maxDistance = 65f;
                    source.rolloffMode = AudioRolloffMode.Linear;
                }
                source.transform.position = entry.Position;
                source.clip = clip;
                source.volume = 0f;
                entry.Restored = entry.Mission != null && campaign && campaign.IsMissionComplete(entry.Mission);
                entry.Source = source;
                source.Play();
                audible.Add(entry);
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
                if (!beds[zone]) beds[zone] = Bed(zone);
                layers[active].Stop();layers[active].clip=beds[zone];layers[active].volume=0;layers[active].Play();
            }
            fade=Mathf.Min(1,fade+dt/2.5f);
            layers[active].volume=mix*.42f*fade;
            layers[1-active].volume=mix*.42f*(1-fade);
            if(fade>=1&&layers[1-active].isPlaying)layers[1-active].Stop();
            if(Time.unscaledTime>=refreshAt)
            {
                refreshAt=Time.unscaledTime+.4f;
                RefreshEmitters(player.transform.position);
            }
            UpdateNaturalAmbience(player.transform.position,playing,mix,dt);
            foreach (LocalEmitter entry in audible)
            {
                entry.Source.volume = mix * (entry.Restored ? .32f : .55f);
                entry.Source.pitch = entry.Restored ? .91f : 1f;
            }
            if(playing&&!dialogue&&Time.timeScale>0&&Time.unscaledTime>=eventAt)
            {
                if (!events[zone]) events[zone] = Event(zone);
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
                if (!vehicleSource.clip)
                {
                    if (!engine) engine = Engine();
                    vehicleSource.clip = engine;
                }
                if(!vehicleSource.isPlaying)vehicleSource.Play();
                float speed=movement.magnitude/Mathf.Max(dt,.001f);
                vehicleSource.pitch=Mathf.Lerp(vehicleSource.pitch,Mathf.Clamp(.65f+speed/24f,.65f,1.8f),dt*4f);
                vehicleSource.volume=mix*.42f;
            }
            else if(vehicleSource.isPlaying)vehicleSource.Stop();
            if(playing&&Time.timeScale>0&&!player.IsInVehicle&&grounded&&!wasGrounded&&player.currentHealth>0)
                PlayFootstep(mix*.38f);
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
                PlayFootstep(mix*(sprint ? .62f : .42f));
            }
        }
        // Find sound sources from actual surface samples, not a zone-name guess or a synthetic bird species.
        private void RefreshNaturalHabitat(Vector3 listener)
        {
            habitatListener=listener;habitatSampled=true;
            naturePresence[0]=naturePresence[1]=0f;
            float bestForest=0f,bestBank=0f;
            for(int i=0;i<17;i++)
            {
                float angle=(i-1)*Mathf.PI*.25f;
                float radius=i==0?0f:i<=8?12f:28f;
                Vector3 p=listener+new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle))*radius;
                if(!WorldAtlas.SampleSurface(p.x,p.z,out WorldSurfaceSample sample))continue;
                p.y=sample.Height+1.6f;
                if(sample.ShoreDistance>2f&&sample.RoadMask<.15f)
                {
                    float canopy=sample.VegetationDensity*(1f-radius/75f);
                    if(canopy>bestForest&&sample.VegetationDensity>=.14f)
                    {
                        bestForest=canopy;naturePresence[0]=Mathf.Clamp01(canopy*1.6f);
                        natureLocations[0]=p;
                    }
                }
                float shore=WaterLandscape.Shore(p.x,p.z);
                if(shore>=-12f&&shore<=12f&&sample.RoadMask<.2f)
                {
                    float bank=(1f-Mathf.Abs(shore)/13f)*(1f-radius/65f);
                    if(bank>bestBank)
                    {
                        bestBank=bank;naturePresence[1]=Mathf.Clamp01(bank);
                        p.y=shore<=0f?WaterLandscape.WaterLevel(p.x,p.z)+.15f:sample.Height+.25f;
                        natureLocations[1]=p;
                    }
                }
            }
        }

        private void UpdateNaturalAmbience(Vector3 listener,bool playing,float mix,float dt)
        {
            if(playing&&(!habitatSampled||Time.unscaledTime>=habitatRefreshAt||(listener-habitatListener).sqrMagnitude>75f*75f))
            {
                // Invalidate immediately on teleports so stale emitters never follow the player across the world.
                if(habitatSampled&&(listener-habitatListener).sqrMagnitude>75f*75f)
                {
                    for(int i=0;i<2;i++){natureSources[i].volume=0f;natureSources[i].Stop();}
                }
                RefreshNaturalHabitat(listener);
                habitatRefreshAt=Time.unscaledTime+1f;
            }
            Vector4 wind=Shader.GetGlobalVector("_AetherfallWind");
            float strength=Mathf.Clamp01(wind.z);
            for(int i=0;i<natureSources.Length;i++)
            {
                AudioSource source=natureSources[i];
                float presence=i<2?naturePresence[i]:DynamicWeatherAndZones.RainAtListener;
                float factor=i==0?(.30f+strength*.70f)*.38f:i==1?(.32f+strength*.38f)*.46f:.28f;
                float target=playing?mix*presence*factor:0f;
                if(i<2&&presence>0f)
                {
                    if(!source.isPlaying)source.transform.position=natureLocations[i];
                    else source.transform.position=Vector3.MoveTowards(source.transform.position,natureLocations[i],dt*8f);
                }
                if(target>.002f&&!source.isPlaying)
                {
                    if(!natureClips[i])natureClips[i]=Nature(i);
                    source.clip=natureClips[i];source.volume=0f;source.Play();
                }
                source.volume=Mathf.MoveTowards(source.volume,target,dt*.35f);
                if(target<=.002f&&source.volume<=.001f&&source.isPlaying)source.Stop();
            }
        }

        // Deterministic generated texture layers (original non-vocal wind, water and rain).
        // No claim of recorded calls or a missing wildlife asset.
        private static AudioClip Nature(int kind)
        {
            const int seconds=8;
            var data=new float[Rate*seconds];
            var rng=new System.Random(4163+kind*997);
            float low=0f,mid=0f,high=0f;
            for(int i=0;i<data.Length;i++)
            {
                float t=(float)i/Rate;
                float a=SmoothNoise(rng,ref low,.009f);
                float b=SmoothNoise(rng,ref mid,.065f);
                float c=SmoothNoise(rng,ref high,.45f);
                float swell=.57f+.28f*Sine(.25f,t)+.15f*Sine(.625f,t);
                float value=kind==0?(b*.9f+c*.13f+a*.52f)*swell:
                    kind==1?(a*.88f+b*.62f+c*.085f)*(.52f+.48f*Sine(.375f,t)*Sine(.375f,t)):
                    (c*.34f+b*.38f)*(.8f+.2f*Sine(.5f,t));
                // Zero endpoints suppress clicks when repeating or starting a layer.
                float taper=Mathf.Min(1f,Mathf.Min(i,data.Length-1-i)/(Rate*.08f));
                data[i]=Mathf.Clamp(value*taper,-.85f,.85f);
            }
            return Clip("Natur_"+kind,data);
        }

        private void PlayFootstep(float volume)
        {
            if (!steps[zone]) steps[zone] = Step(zone);
            footsteps.PlayOneShot(steps[zone], volume);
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
            foreach (LocalEmitter entry in audible) if (entry.Source) entry.Source.Stop();
            if(footsteps)footsteps.Stop();
            if(transientSource)transientSource.Stop();
            if(vehicleSource)vehicleSource.Stop();
            foreach(var source in natureSources)if(source)source.Stop();
        }
    }
}
