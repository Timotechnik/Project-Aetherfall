using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Aetherfall.Audio;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class MissionFieldwork
    {
        internal sealed class Profile
        {
            internal string Mission, Mode, Hint;
            internal int Step, Rotation;
            internal string[] Labels;
            internal InvestigationCase Finding;
        }

        private readonly Profile profile;
        private readonly CampaignDirector director;
        private readonly FieldworkProgress saved;
        private readonly string key;
        private readonly Vector3[] points = new Vector3[3];
        private readonly Renderer[] lights = new Renderer[3];
        private readonly TextMesh[] signs = new TextMesh[3];
        private readonly bool[] logged = new bool[3];
        private int progress;
        private bool reviewed;
        private readonly Transform root;
        private readonly Vector3 station;
        private static readonly Color Waiting = new Color(.92f,.53f,.18f);
        private static readonly Color CompleteColor = new Color(.22f,.86f,.57f);
        internal bool Complete => progress == 3 && reviewed;
        internal string Mode => profile.Mode;
        internal bool ReplacesObjective => profile.Mode == "S" || profile.Mode == "R";
        internal string Prompt { get; private set; }

        internal static Dictionary<(string,int),Profile> Load(CampaignCatalog catalog)
        {
            var asset=Resources.Load<TextAsset>("MissionFieldwork");
            if(!asset)throw new FormatException("Missionsvertiefungen fehlen.");
            var result=new Dictionary<(string,int),Profile>();
            var covered=new HashSet<string>();
            foreach(string raw in asset.text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(raw))continue;
                string[] f=raw.Trim().Split('|');
                if(f.Length!=9||f[0]!="F"||f.Any(string.IsNullOrWhiteSpace))throw new FormatException("Ungültige Missionsvertiefung: "+raw);
                int step=int.Parse(f[2],CultureInfo.InvariantCulture)-1;
                int rotation=int.Parse(f[4],CultureInfo.InvariantCulture);
                if(!catalog.ById.TryGetValue(f[1],out var mission)||step<0||step>=mission.Objectives.Count||
                    rotation<0||rotation>2||!covered.Add(f[1])||f.Skip(5).Take(3).Distinct().Count()!=3)
                    throw new FormatException("Ungültige Missionszuordnung: "+f[1]);
                var kind=mission.Objectives[step].Kind;
                bool compatible=(f[3]=="I"||f[3]=="S")&&kind==ObjectiveKind.Scan||
                    f[3]=="R"&&kind==ObjectiveKind.Repair||f[3]=="K"&&kind==ObjectiveKind.Kinetic||
                    f[3]=="E"&&kind==ObjectiveKind.Escort||f[3]=="D"&&kind==ObjectiveKind.Defense;
                if(!compatible)throw new FormatException("Falscher Missionsablauf "+f[1]);
                result.Add((f[1],step),new Profile{Mission=f[1],Step=step,Mode=f[3],Rotation=rotation,
                    Labels=f.Skip(5).Take(3).ToArray(),Hint=f[8]});
            }
            if(covered.Count!=catalog.Missions.Count)throw new FormatException("Nicht alle Missionen sind vertieft.");
            var findings=Resources.Load<TextAsset>("FieldworkFindings");
            if(!findings)throw new FormatException("Feldbefunde fehlen.");
            var cases=new HashSet<(string,int)>();
            foreach(string raw in findings.text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(raw))continue;
                var f=raw.Trim().Split('|');
                if(f.Length!=10||f[0]!="Q"||f.Any(string.IsNullOrWhiteSpace))
                    throw new FormatException("Ungültiger Feldbefund: "+raw);
                var key=(f[1],int.Parse(f[2],CultureInfo.InvariantCulture)-1);
                if(!result.TryGetValue(key,out var p)||p.Mode!="S"||!cases.Add(key))
                    throw new FormatException("Feldbefund ohne Scanziel: "+f[1]);
                var file=new InvestigationCase(p.Mission,p.Step,"Feldbefund – "+catalog.ById[p.Mission].Title,f[6]);
                for(int i=0;i<3;i++)
                    file.Clues.Add(new EvidenceClue(new[]{"D",(i*3).ToString(CultureInfo.InvariantCulture),"0",p.Labels[i],f[3+i]}));
                int correct=(p.Rotation+1)%3;
                for(int i=0;i<3;i++)
                {
                    bool ok=i==correct;
                    int wrong=(i-correct+3)%3;
                    file.Conclusions.Add(new EvidenceConclusion(new[]{"A",ok?"1":"0",ok?f[7]:f[7+wrong],
                        ok?"Der Befund stimmt mit allen drei gesicherten Hinweisen überein.":"Vergleiche die drei Hinweise erneut. Diese Aussage widerspricht mindestens einem Beleg."}));
                }
                p.Finding=file;
            }
            if(result.Values.Any(p=>p.Mode=="S"&&p.Finding==null))
                throw new FormatException("Nicht alle Scanaufgaben besitzen einen Feldbefund.");
            return result;
        }

        internal MissionFieldwork(Profile p,Vector3 center,Transform parent,CampaignDirector owner)
        {
            director=owner;profile=p;station=center;
            key=p.Mission+"/"+(p.Step+1).ToString(CultureInfo.InvariantCulture);
            var records=GameManager.Instance.CurrentSave.fieldworkProgress;
            saved=records.Find(entry=>entry.id==key);
            if(saved==null){saved=new FieldworkProgress{id=key};records.Add(saved);}
            progress=Mathf.Clamp(saved.stage,0,3);reviewed=saved.stage==4;
            for(int i=0;i<3;i++)logged[i]=i<progress;
            root=new GameObject("Missionsvertiefung – "+p.Mission).transform;
            root.SetParent(parent,false);
            Physics.SyncTransforms();
            var chosen=new List<Vector3>();
            for(int i=0;i<3;i++)
            {
                // Visual positions are shuffled while the logical order is authored in the hint.
                int physical=(i+p.Rotation)%3;
                float angle=physical*120f+25f+p.Step*17f;
                Vector3 point=FindPoint(center,angle,chosen);
                chosen.Add(point);points[i]=point;
                var pedestal=WorldGenerator.Primitive(PrimitiveType.Cube,p.Labels[i],point+Vector3.down*.25f,
                    new Vector3(.9f,.8f,.9f),new Color(.25f,.31f,.35f));
                pedestal.transform.SetParent(root,true);pedestal.GetComponent<Collider>().enabled=false;
                var indicator=WorldGenerator.Primitive(PrimitiveType.Sphere,"Prüfstatus",point+Vector3.up*.29f,
                    Vector3.one*.27f,Waiting);
                indicator.transform.SetParent(root,true);indicator.GetComponent<Collider>().enabled=false;
                lights[i]=indicator.GetComponent<Renderer>();
                if(logged[i])WorldVisuals.SetColor(lights[i], CompleteColor);
                var sign=new GameObject("Prüfmarke");sign.transform.SetParent(root,false);
                sign.transform.position=point+Vector3.up*.62f;
                var label=sign.AddComponent<TextMesh>();label.text=p.Labels[i];label.fontSize=44;
                label.characterSize=.045f;label.anchor=TextAnchor.MiddleCenter;label.alignment=TextAlignment.Center;
                label.color=new Color(.94f,.95f,.91f);signs[i]=label;
            }
            if(Complete)root.gameObject.SetActive(false);
        }

        private static Vector3 FindPoint(Vector3 center,float angle,List<Vector3> chosen)
        {
            for(int ring=0;ring<4;ring++)for(int j=0;j<12;j++)
            {
                float a=(angle+j*30f)*Mathf.Deg2Rad;
                Vector3 p=center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(8f+ring*3f);
                if(!CampaignTerrain.IsInside(p)||chosen.Any(q=>Flat(q,p)<4f))continue;
                // Require a near-level accessible ground sample; do not place a target on a roof.
                if(!Physics.Raycast(new Vector3(p.x,4f,p.z),Vector3.down,out var hit,4.2f,~(1<<2),QueryTriggerInteraction.Ignore)||
                    hit.point.y>1.3f||Vector3.Angle(hit.normal,Vector3.up)>25f)continue;
                p.y=hit.point.y+1f;
                if(Physics.CheckSphere(p,.52f,~(1<<2),QueryTriggerInteraction.Ignore))continue;
                if(Physics.Linecast(p+Vector3.up*.2f,center+Vector3.up*.2f,~(1<<2),QueryTriggerInteraction.Ignore))continue;
                return p;
            }
            // Fall back to an unobstructed nearby walkable point. Never require interaction through a collider.
            for(int j=0;j<24;j++)
            {
                float a=(angle+j*15f)*Mathf.Deg2Rad;
                Vector3 p=center+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*5f;
                if(CampaignTerrain.IsInside(p)&&chosen.All(q=>Flat(q,p)>2.5f)&&
                    !Physics.CheckSphere(p,.5f,~(1<<2),QueryTriggerInteraction.Ignore))return p;
            }
            return center; // coincident markers remain individually interactable in logical order
        }
        private static float Flat(Vector3 a,Vector3 b)=>Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));
        internal Vector3 Marker(Vector3 player)
        {
            if(progress>=3)return station;
            if(profile.Mode=="R")
            {
                // No solution arrow: mark the nearest unresolved component.
                return Enumerable.Range(0,3).Where(i=>!logged[i]).OrderBy(i=>Flat(points[i],player)).Select(i=>points[i]).First();
            }
            return points[progress];
        }
#if UNITY_EDITOR
        internal Vector3 E2EMarker(Vector3 player)
        {
            if (Complete) return station;
            if (profile.Mode == "R" && progress < points.Length) return points[progress];
            return Marker(player);
        }
#endif
        private void Confirm()
        {
            reviewed=true;Persist();if(root)root.gameObject.SetActive(false);
            ProceduralAudioManager.Instance?.PlayLogPickup();
        }
        private void Persist()
        {
            saved.stage=reviewed?4:progress;
            GameManager.Instance.SaveProgress();
        }
        internal void Tick(PlayerController player,GameInput input)
        {
            Prompt=null;
            Vector3 p=player.transform.position;
            foreach(var sign in signs)
                if(sign&&player.playerCamera)
                {
                    Vector3 look=sign.transform.position-player.playerCamera.transform.position;
                    if(look.sqrMagnitude>.01f)sign.transform.rotation=Quaternion.LookRotation(look);
                }
            if(Complete||player.IsInVehicle)return;
            if(progress==3)
            {
                Prompt="Prüfungen vollständig · am ursprünglichen Ziel bestätigen";
                if(Flat(p,station)<3.2f&&Mathf.Abs(p.y-station.y)<2.4f&&input.Interact)
                {
                    input.ConsumeInteraction();
                    if(profile.Finding!=null)director.OpenFieldReview(profile.Finding,Confirm);
                    else Confirm();
                }
                return;
            }
            int next=progress;
            if(profile.Mode=="R")
            {
                next=Enumerable.Range(0,3).Where(i=>!logged[i]).OrderBy(i=>Flat(points[i],p)).ThenBy(i=>i).First();
            }
            bool nearby=Flat(p,points[next])<2.8f&&Mathf.Abs(p.y-points[next].y)<2.4f;
            Prompt=$"{progress}/3 · {profile.Hint}";
            if(!nearby)return;
            Prompt=$"Aktion · {profile.Labels[next]} ({progress}/3)";
            if(!input.Interact)return;
            input.ConsumeInteraction();
            if(profile.Mode=="R"&&next!=progress)
            {
                progress=0;Array.Clear(logged,0,logged.Length);Persist();
                foreach(var light in lights)WorldVisuals.SetColor(light, Waiting);
                GameManager.Instance.ShowStoryBanner("Schaltfolge unterbrochen. "+profile.Hint,8f);
                return;
            }
            logged[next]=true;WorldVisuals.SetColor(lights[next], CompleteColor);progress++;Persist();
            ProceduralAudioManager.Instance?.PlayLogPickup();
            string evidence=profile.Finding!=null?profile.Finding.Clues[next].Text:profile.Labels[next]+" bestätigt";
            GameManager.Instance.ShowStoryBanner(evidence+" · "+progress+"/3",7f);
        }
    }
}
