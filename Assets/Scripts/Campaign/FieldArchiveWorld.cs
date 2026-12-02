using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Aetherfall.Audio;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.UI;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class FieldArchiveWorld : MonoBehaviour
    {
        internal sealed class Entry
        {
            internal string Id, Title, Body, Hint;
            internal int Chapter;
            internal Vector3 Position;
            internal GameObject Visual;
        }
        internal static FieldArchiveWorld Instance { get; private set; }
        internal IReadOnlyList<Entry> Entries { get; private set; }
        internal bool SignalNearby { get; private set; }
        internal static IReadOnlyList<Entry> Load()
        {
            var asset=Resources.Load<TextAsset>("FieldArchives");
            if(!asset)throw new FormatException("Feldarchive fehlen.");
            var list=new List<Entry>();
            var ids=new HashSet<string>();
            foreach(string line in asset.text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(line))continue;
                string[] f=line.Trim().Split('|');
                if(f.Length!=8||f[0]!="D"||f.Any(string.IsNullOrWhiteSpace)||!ids.Add(f[1]))
                    throw new FormatException("Ungültiges Feldarchiv: "+line);
                int chapter=int.Parse(f[2],CultureInfo.InvariantCulture);
                var p=new Vector3(float.Parse(f[3],CultureInfo.InvariantCulture),1.1f,float.Parse(f[4],CultureInfo.InvariantCulture));
                if(chapter<1||chapter>5||!CampaignTerrain.IsInside(p)||list.Any(e=>Vector3.Distance(e.Position,p)<30f))
                    throw new FormatException("Ungültiger Fundort "+f[1]);
                list.Add(new Entry{Id=f[1],Chapter=chapter,Position=p,Title=f[5],Body=f[6],Hint=f[7]});
            }
            if(list.Count!=30||Enumerable.Range(1,5).Any(c=>list.Count(e=>e.Chapter==c)!=6))
                throw new FormatException("Sechs Feldarchive je Region erforderlich.");
            return list;
        }
        internal bool Found(Entry entry)=>GameManager.Instance.CurrentSave.fieldArchiveIds.Contains(entry.Id);
        internal int FoundCount=>Entries.Count(Found);
        internal void Initialize()
        {
            Instance=this;
            Entries=Load();
            Physics.SyncTransforms();
            foreach(var e in Entries)
            {
                if(Found(e))continue;
                // The data points sit outside mission aprons; adapt to the actual mesh surface.
                if(Physics.Raycast(e.Position+Vector3.up*65f,Vector3.down,out RaycastHit hit,70f,~0,QueryTriggerInteraction.Ignore))
                    e.Position=new Vector3(e.Position.x,hit.point.y+.65f,e.Position.z);
                else throw new InvalidOperationException("Feldarchiv ohne Boden: "+e.Id);
                var root=new GameObject("Versteck "+e.Id);
                root.transform.SetParent(transform,false);
                root.transform.position=e.Position;
                e.Visual=root;
                Color local=WorldAtlas.Palette[e.Chapter-1];
                void Part(PrimitiveType shape,string name,Vector3 offset,Vector3 size,Color color)
                {
                    var item=WorldGenerator.Primitive(shape,name,e.Position+offset,size,color);
                    item.transform.SetParent(root.transform,true);
                    item.GetComponent<Collider>().enabled=false;
                }
                Part(PrimitiveType.Cube,"Verwitterte Datenkassette",Vector3.zero,new Vector3(.65f,.4f,.55f),new Color(.25f,.31f,.32f));
                Part(PrimitiveType.Cube,"Statusdiode",new Vector3(0,.23f,-.21f),new Vector3(.16f,.06f,.06f),new Color(.2f,.85f,.9f));
                Part(PrimitiveType.Cube,"Schuttwand",new Vector3(0,.45f,1.15f),new Vector3(3.2f,1.8f,.55f),local*.6f);
                Part(PrimitiveType.Cube,"Bruchstück",new Vector3(-1.35f,.2f,.15f),new Vector3(.6f,1.2f,2f),local*.7f);
            }
        }
        private void Update()
        {
            SignalNearby=false;
            var game=GameManager.Instance;var player=PlayerController.Instance;
            if(!game||!game.HasStarted||!player||player.IsInVehicle||player.currentHealth<=0||Time.timeScale==0||CampaignConversation.ConsumesInput||Entries==null)return;
            foreach(var entry in Entries)
            {
                if(Found(entry))continue;
                float d=(player.transform.position-entry.Position).sqrMagnitude;
                if(d<30f*30f)SignalNearby=true;
                if(d>2.2f*2.2f)continue;
                game.CurrentSave.fieldArchiveIds.Add(entry.Id);
                if(entry.Visual)Destroy(entry.Visual);
                game.ShowStoryBanner("FELDARCHIV · "+entry.Title+" – im Datapad gespeichert",8f);
                ProceduralAudioManager.Instance?.PlayLogPickup();
                game.SaveProgress();
                break;
            }
        }
        private void OnDestroy(){if(Instance==this)Instance=null;}
    }
}
