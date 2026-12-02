using System.Linq;
using Aetherfall.Campaign;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.UI
{
    internal sealed class WorldMapView
    {
        private int chapter;
        private WorldAtlas.Place selected;
        private Vector2 detailScroll;
        private static readonly string[] Regions={"Alle","Hafen","Brüche","Industrie","Oberstadt","Monolith"};
        internal void Draw(float x,float y)
        {
            var atlas=WorldAtlas.Current;
            var director=CampaignDirector.Instance;
            if(atlas==null || !director) return;
            for(int i=0;i<6;i++)
                if(GUI.Toggle(new Rect(x+i*76,y,73,27),chapter==i,Regions[i],GUI.skin.button)&&chapter!=i)
                { chapter=i;selected=null;detailScroll=Vector2.zero; }
            var visible=atlas.Places.Where(p=>chapter==0||p.Site.Chapter==chapter).ToArray();
            Rect map=new Rect(x,y+34,440,230);
            float minX=chapter==0?-545:visible.Min(p=>p.Site.Position.x)-40;
            float maxX=chapter==0?625:visible.Max(p=>p.Site.Position.x)+40;
            float minZ=chapter==0?-275:visible.Min(p=>p.Site.Position.z)-40;
            float maxZ=chapter==0?625:visible.Max(p=>p.Site.Position.z)+40;
            float scale=Mathf.Min((map.width-16)/(maxX-minX),(map.height-16)/(maxZ-minZ));
            Vector2 Point(Vector3 v)=>new Vector2(map.center.x+(v.x-(minX+maxX)/2)*scale,map.center.y-(v.z-(minZ+maxZ)/2)*scale);
            bool Inside(Vector3 v)=>v.x>=minX&&v.x<=maxX&&v.z>=minZ&&v.z<=maxZ;
            var old=GUI.color;
            Fill(map,new Color(.08f,.12f,.15f,.98f));
            GUI.Label(new Rect(map.x+7,map.y+3,42,22),"N ↑");
            foreach(var route in atlas.Routes)
            {
                if(!visible.Contains(route.A)||!visible.Contains(route.B))continue;
                Line(Point(route.A.Site.Position),Point(route.B.Site.Position),new Color(.44f,.49f,.5f),1.2f);
            }
            var objective=director.Objective;
            foreach(var place in visible)
            {
                Vector2 pos=Point(place.Site.Position);
                bool target=objective?.Site==place.Site;
                GUI.color=target?Color.yellow:WorldAtlas.Palette[place.Site.Chapter-1];
                float size=chapter==0?11:16;
                if(GUI.Button(new Rect(pos.x-size/2,pos.y-size/2,size,size),""))
                {selected=place;detailScroll=Vector2.zero;}
                GUI.color=old;
                if(chapter!=0)GUI.Label(new Rect(pos.x+9,pos.y-10,125,20),place.Site.Name);
            }
            if(PlayerController.Instance&&Inside(PlayerController.Instance.transform.position))
            {
                Vector2 p=Point(PlayerController.Instance.transform.position);
                Fill(new Rect(p.x-3,p.y-3,6,6),Color.white);
            }
            GUI.color=old;
            GUI.Label(new Rect(x,y+269,440,24),"Weiß: Kaelen · Gelb: Missionsziel · Linien: Wege");
            Rect panel=new Rect(x+452,y+34,215,230);
            GUI.Box(panel,"Ortsatlas");
            if(selected==null){GUI.Label(new Rect(panel.x+9,panel.y+30,197,75),"Wähle einen Ort auf der Karte.",new GUIStyle(GUI.skin.label){wordWrap=true});return;}
            var style=new GUIStyle(GUI.skin.label){wordWrap=true};
            string body=selected.Site.Name+"\n\n"+selected.Description;
            var open=director.Catalog.Missions.Where(m=>director.IsAvailable(m)&&m.Objectives[director.CompletedSteps(m)].Site==selected.Site).ToArray();
            if(open.Length>0)body+="\n\nVerfügbare Ziele:\n"+string.Join("\n",open.Select(m=>m.Title));
            float height=style.CalcHeight(new GUIContent(body),178);
            detailScroll=GUI.BeginScrollView(new Rect(panel.x+8,panel.y+27,199,192),detailScroll,new Rect(0,0,178,Mathf.Max(190,height+open.Length*30)));
            GUI.Label(new Rect(0,0,178,height),body,style);
            for(int i=0;i<open.Length;i++)
                if(GUI.Button(new Rect(0,height+i*30,178,28),"Verfolgen: "+open[i].Title))director.Select(open[i]);
            GUI.EndScrollView();
        }
        private static void Fill(Rect r,Color color)
        { var previous=GUI.color;GUI.color=color;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=previous; }
        private static void Line(Vector2 a,Vector2 b,Color color,float width)
        {
            Vector2 d=b-a;var old=GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,a);
            Fill(new Rect(a.x,a.y-width/2,d.magnitude,width),color);GUI.matrix=old;
        }
    }
}
