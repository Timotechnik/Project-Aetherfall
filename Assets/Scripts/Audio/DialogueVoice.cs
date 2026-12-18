using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Aetherfall.Audio
{
    // All spoken lines are pre-rendered. No network, Android TTS service or Windows voice dependency at runtime.
    public sealed class DialogueVoice : MonoBehaviour
    {
        public static DialogueVoice Instance { get; private set; }
        private AudioSource source;
        private AudioClip current;
        private Transform speakingActor;
        private string currentText;
        private readonly float[] waveform=new float[256];
        private Dictionary<string,string> envelopes;
        private string currentEnvelope;
        private const int EnvelopeHz=50;
        public float MouthAmplitude {get;private set;}
        internal DialogueViseme CurrentViseme => Speaking&&current
            ?DialogueVisemeTimeline.At(currentText,source.time,current.length):DialogueViseme.Neutral;
        private readonly Queue<(string Speaker,string Text)> narration = new Queue<(string,string)>();
        private bool narrating;
        private float silentUntil;
        private float master = .7f, speech = 1f;
        public bool Speaking => source && source.isPlaying;
        public bool HasClip => current;
        public float Duration => current ? current.length : 0f;
        public static string Key(string speaker,string text)
        {
            using(var sha=SHA256.Create())
            {
                byte[] bytes=sha.ComputeHash(Encoding.UTF8.GetBytes(speaker+"\n"+text));
                var builder=new StringBuilder(64);
                foreach(byte b in bytes)builder.Append(b.ToString("x2"));
                return builder.ToString();
            }
        }
        private void Awake()
        {
            Instance=this;
            envelopes=ReadEnvelopes(false);
            var emitter=new GameObject("Dialogstimme");emitter.transform.SetParent(transform,false);
            source=emitter.AddComponent<AudioSource>();
            source.playOnAwake=false;source.spatialBlend=0;source.loop=false;source.ignoreListenerPause=true;source.priority=16;source.dopplerLevel=0;source.minDistance=2f;source.maxDistance=14f;source.rolloffMode=AudioRolloffMode.Linear;
            speech=PlayerPrefs.GetFloat("speechVolume",1f);
            master=PlayerPrefs.GetFloat("volume",.7f);
            Apply();
        }
        private void Apply(){if(source)source.volume=Mathf.Clamp01(master*speech);}
        public void SetVolume(float volume,float voice){master=volume;speech=voice;Apply();}
        public bool Play(string speaker,string text,Transform actor=null)
        {
            narration.Clear();narrating=false;silentUntil=0;
            return PlayInternal(speaker,text,actor);
        }
        private bool PlayInternal(string speaker,string text,Transform actor=null)
        {
            Release();
            string key=Key(speaker,text);
            current=Resources.Load<AudioClip>("Voice/"+key);
            envelopes.TryGetValue(key,out currentEnvelope);
            if(!current){Debug.LogWarning("Fehlende Sprachausgabe: "+speaker+" "+Key(speaker,text));return false;}
            currentText=text??"";
            speakingActor=actor;
            source.spatialBlend=actor ? .65f : 0f;
            if(actor)source.transform.position=actor.position+Vector3.up*1.15f;
            source.clip=current;source.Play();return true;
        }
        public void Narrate(IEnumerable<string> lines)
        {
            Stop();
            foreach(string text in lines)if(!string.IsNullOrWhiteSpace(text))narration.Enqueue(("Erzähler",text));
            narrating=true;AdvanceNarration();
        }
        private void AdvanceNarration()
        {
            while(narration.Count>0)
            {
                var line=narration.Dequeue();
                bool voiced = PlayInternal(line.Speaker,line.Text);
                float duration = voiced ? Mathf.Max(4f,current.length+1f) : Mathf.Clamp(line.Text.Length/14f,4f,20f);
                silentUntil = Time.unscaledTime + duration;
                Aetherfall.Core.GameManager.Instance.ShowStoryBanner(line.Text,duration);
                return;
            }
            narrating=false;Release();
        }
        private void Update()
        {
            if(speakingActor)source.transform.position=speakingActor.position+Vector3.up*1.15f;
            float amplitude=0;
            if(Speaking)
            {
                if(!string.IsNullOrEmpty(currentEnvelope))
                {
                    int frame=Mathf.Clamp(Mathf.FloorToInt(source.time*EnvelopeHz),0,currentEnvelope.Length/2-1);
                    amplitude=Convert.ToByte(currentEnvelope.Substring(frame*2,2),16)/255f;
                }
                else
                {
                    source.GetOutputData(waveform,0);
                    float sum=0;
                    foreach(float sample in waveform)sum+=sample*sample;
                    amplitude=Mathf.Sqrt(sum/waveform.Length);
                }
            }
            MouthAmplitude=Mathf.Lerp(MouthAmplitude,amplitude,Mathf.Min(1,Time.unscaledDeltaTime*18f));
            if(narrating&&!Speaking&&Time.timeScale>0&&Time.unscaledTime>=silentUntil)AdvanceNarration();
        }
        private void Release()
        {
            speakingActor=null;currentEnvelope=null;currentText=null;MouthAmplitude=0;
            if(source){source.Stop();source.clip=null;source.spatialBlend=0;}
            if(current){Resources.UnloadAsset(current);current=null;}
        }
        public void Stop(){narration.Clear();narrating=false;silentUntil=0;Release();}
        private void OnDestroy(){Stop();if(Instance==this)Instance=null;}
        private static Dictionary<string,string> ReadEnvelopes(bool required)
        {
            var result=new Dictionary<string,string>();
            var asset=Resources.Load<TextAsset>("Voice/envelopes");
            if(!asset)
            {
                if(required)throw new InvalidOperationException("Sprachhüllkurven fehlen; Sprachpaket neu erzeugen.");
                return result;
            }
            foreach(string raw in asset.text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(raw))continue;
                string[] f=raw.Trim().Split('|');
                if(f.Length!=2||f[0].Length!=64||f[1].Length<2||f[1].Length%2!=0||result.ContainsKey(f[0]))
                    throw new InvalidOperationException("Ungültige Sprachhüllkurve");
                foreach(char ch in f[1])
                    if(!Uri.IsHexDigit(ch))throw new InvalidOperationException("Ungültiger Hüllkurvenwert");
                result.Add(f[0],f[1]);
            }
            return result;
        }
        public static void ValidatePackagedVoices()
        {
            var requiredKeys=new HashSet<string>();
            void Read(string folder)
            {
                foreach(var asset in Resources.LoadAll<TextAsset>(folder))
                    foreach(var raw in asset.text.Split('\n'))
                    {
                        if(string.IsNullOrWhiteSpace(raw))continue;
                        var f=raw.Trim().Split('|');
                        switch(f[0])
                        {
                            case "L":requiredKeys.Add(Key(f[1],f[2]));break;
                            case "R":requiredKeys.Add(Key(f[3],f[4]));break;
                            case "C":requiredKeys.Add(Key("Kaelen",f[3]));requiredKeys.Add(Key(f[4],f[5]));break;
                            case "Z":requiredKeys.Add(Key("Erzähler",f[3]));break;
                        }
                    }
            }
            Read("Dialogue");Read("Settlements");
            foreach(string text in Aetherfall.Campaign.CampaignDirector.SideEpilogueTexts.Values)
                requiredKeys.Add(Key("Erzähler",text));
            foreach(var asset in Resources.LoadAll<TextAsset>("Campaign"))
                foreach(var raw in asset.text.Split('\n'))
                {
                    var f=raw.Trim().Split('|');
                    if(f.Length>=7&&f[0]=="M"&&f[1]=="H30")requiredKeys.Add(Key("Erzähler",f[6]));
                }
            var manifest=Resources.Load<TextAsset>("Voice/manifest");
            if(!manifest)throw new InvalidOperationException("Sprachausgabe fehlt. Zuerst Tools/generate_voices.py ausführen.");
            var keys=new HashSet<string>(manifest.text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries));
            if(!keys.SetEquals(requiredKeys))throw new InvalidOperationException("Sprachmanifest stimmt nicht mit Dialogen überein.");
            var animation=ReadEnvelopes(true);
            if(!requiredKeys.SetEquals(animation.Keys))throw new InvalidOperationException("Sprachhüllkurven unvollständig.");
            foreach(string k in requiredKeys)
            {
                var clip=Resources.Load<AudioClip>("Voice/"+k);
                if(!clip||clip.length<.2f)throw new InvalidOperationException("Fehlende Sprachdatei: "+k);
                if(Mathf.Abs(animation[k].Length/2f/EnvelopeHz-clip.length)>.15f)
                    throw new InvalidOperationException("Sprachdauer und Animation stimmen nicht überein: "+k);
                Resources.UnloadAsset(clip);
            }
            Debug.Log("Sprachabdeckung vollständig: "+requiredKeys.Count+" Clips.");
        }
    }
}
