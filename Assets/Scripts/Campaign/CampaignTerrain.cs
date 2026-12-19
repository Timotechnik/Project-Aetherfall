using System.Collections.Generic;
using Aetherfall.Graphics;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal static class CampaignTerrain
    {
        private static readonly Color[] Colors =
        {
            new Color(0.27f, 0.44f, 0.45f), new Color(0.50f, 0.33f, 0.63f),
            new Color(0.44f, 0.32f, 0.20f), new Color(0.29f, 0.46f, 0.56f),
            new Color(0.36f, 0.27f, 0.49f)
        };

        public static bool IsInside(Vector3 point) =>
            point.x > WorldAtlas.MinX && point.x < WorldAtlas.MaxX && point.z > WorldAtlas.MinZ && point.z < WorldAtlas.MaxZ && point.y >= 0.5f && point.y < 90f;

        public static void Build(CampaignCatalog catalog)
        {
            WorldGenerator.Primitive(PrimitiveType.Cube, "Verbindungsland Sektor 09", new Vector3((WorldAtlas.MinX+WorldAtlas.MaxX)/2f, -0.5f, (WorldAtlas.MinZ+WorldAtlas.MaxZ)/2f),
                new Vector3(WorldAtlas.MaxX-WorldAtlas.MinX+4f, 1.98f, WorldAtlas.MaxZ-WorldAtlas.MinZ+4f), new Color(0.24f, 0.26f, 0.27f));

            WorldAtlas.Build(catalog);
            var specializedSites = new HashSet<CampaignSite>();
            foreach (CampaignMission mission in catalog.Missions)
                foreach (CampaignObjective objective in mission.Objectives)
                    if (objective.Kind == ObjectiveKind.Landmark) specializedSites.Add(objective.Site);

            var district = new GameObject("Kampagnenschauplätze");
            foreach (CampaignSite site in catalog.Sites)
            {
                Vector3 center = site.Position;
                Color color = Colors[site.Chapter - 1];
                if(specializedSites.Contains(site)||site.Name=="Wrackfeld")
                {
                    if(site.Name=="Wrackfeld")
                    {
                        var wreckRoot=new GameObject("Wrackfeld Shuttle");
                        wreckRoot.transform.SetParent(district.transform,false);
                        wreckRoot.transform.position=center;
                        BuildWreckedShuttle(wreckRoot.transform,site,color);
                        WorldRenderRange.Instance?.Register(wreckRoot.transform);
                    }
                    continue;
                }
                var root = new GameObject(site.Name);
                root.transform.SetParent(district.transform, false);

                Color apronColor = Color.Lerp(color, new Color(.78f,.72f,.59f), .72f);
                AddStructure(root.transform, PrimitiveType.Cube, "Vorplatz", center + Vector3.down * 0.85f,
                    new Vector3(35f, 0.8f, 37f), apronColor);
                var profile=WorldAtlas.Current.Places.Find(p=>p.Site==site);
                if(profile.IsOutpost) BuildOutpost(root.transform,site,profile.Style,color);
                else BuildLandmark(root.transform, site, color);

                AddStructure(root.transform, PrimitiveType.Cylinder, "Weglicht", center + new Vector3(-16f, 1f, 13f),
                    new Vector3(0.6f, 1.4f, 0.6f), color * 1.6f);
                foreach(Renderer renderer in root.GetComponentsInChildren<Renderer>())
                {
                    var surface=renderer.name.Contains("kristall")||renderer.name=="Glasader"||renderer.name.Contains("Wrack_Glas")?WorldVisuals.Surface.Crystal:
                        renderer.name.Contains("Wrack_Hitzespur")?WorldVisuals.Surface.Soil:
                        renderer.name=="Vorplatz"?WorldVisuals.Surface.Sand:
                        renderer.name=="Rückwand"?WorldVisuals.Surface.Concrete:WorldVisuals.Surface.Metal;
                    WorldVisuals.ApplySurface(renderer,surface);
                }
                if(profile.IsOutpost) AddOutpostCladding(root.transform,site,profile.Style,color);
                AddRegionalDetails(root.transform, site, color, profile.IsOutpost);
                AddFunctionalDetails(root.transform, site, profile.Style, color, profile.IsOutpost);
                AddNightMarker(root.transform,site,color);
                // Choose an annex location only if it does not occupy another site's or settlement's space.
                Vector3 annex=site.Position+new Vector3(23f,0,-12f);
                if(CanPlaceAnnex(site,annex))AddServiceRoom(root.transform,site,profile.Style,color,annex);
                else
                {
                    annex=site.Position+new Vector3(-23f,0,-12f);
                    if(CanPlaceAnnex(site,annex))AddServiceRoom(root.transform,site,profile.Style,color,annex);
                }
                WorldRenderRange.Instance?.Register(root.transform);
            }
        }

        private static bool CanPlaceAnnex(CampaignSite site,Vector3 p)
        {
            if(p.x<WorldAtlas.MinX+8||p.x>WorldAtlas.MaxX-8||p.z<WorldAtlas.MinZ+8||p.z>WorldAtlas.MaxZ-8)return false;
            var q=new Vector2(p.x,p.z);
            foreach(var place in WorldAtlas.Current.Places)
                if(place.Site!=site&&Vector2.Distance(q,new Vector2(place.Site.Position.x,place.Site.Position.z))<40f)return false;
            foreach(var town in WorldAtlas.Current.Settlements)
                if(Vector2.Distance(q,new Vector2(town.Center.x,town.Center.z))<34f)return false;
            foreach(var route in WorldAtlas.Current.Routes)
            {
                Vector2 offset=q-route.Start;
                float t=Mathf.Clamp01(Vector2.Dot(offset,route.Delta)*route.InverseSquaredLength);
                if((offset-route.Delta*t).sqrMagnitude<12f*12f)return false;
            }
            return true;
        }

        private static void AddServiceRoom(Transform parent,CampaignSite site,string style,Color tint,Vector3 p)
        {
            float width=style=="Factory"||style=="Rail"?1.25f:style=="Tower"||style=="Gate"?.85f:1f;
            float depth=style=="Lab"||style=="Bunker"?1.25f:1f;
            float height=style=="Factory"||style=="Tower"?1.25f:1f;
            Color wall=Color.Lerp(tint,new Color(.28f,.30f,.32f),.65f);
            Color floor=new Color(.26f,.28f,.29f);
            void Box(string name,float x,float y,float z,float w,float h,float d,Color c,bool solid=true)
            {
                var obj=WorldGenerator.Primitive(PrimitiveType.Cube,name,p+new Vector3(x*width,.49f+(y-.49f)*height,z*depth),new Vector3(w*width,h*height,d*depth),c);
                obj.transform.SetParent(parent,true);
                obj.GetComponent<Collider>().enabled=solid;
                WorldVisuals.ApplySurface(obj.GetComponent<Renderer>(),name=="Boden"||name=="Eingangsrampe"?WorldVisuals.Surface.Concrete:WorldVisuals.Surface.Metal);
            }
            // Ground plane is at .49; floor top .60, open entrance faces the apron.
            Box("Boden",0,.54f,0,8,.12f,8,floor);
            Box("Rückwand",0,2.1f,-3.85f,8,3,.3f,wall);
            for(int side=-1;side<=1;side+=2)
            {
                Box("Seitenwand",side*3.85f,2.1f,0,.3f,3,8,wall);
                Box("Eingangswand",side*2.7f,2.1f,3.85f,2.6f,3,.3f,wall);
                Box("Türrahmen",side*1.35f,1.9f,3.85f,.14f,2.6f,.42f,tint);
                Box("Sockelleiste",side*3.64f,.72f,0,.08f,.18f,7.4f,floor,false);
            }
            Box("Sturz",0,3.25f,3.85f,2.8f,.7f,.3f,wall);
            Box("Dach",0,3.75f,0,8.4f,.3f,8.4f,wall);
            // Facade cladding stays flush with the existing collision shell.
            for(int side=-1;side<=1;side+=2)
            {
                Box("Dachkante",side*4.12f,3.76f,0,.12f,.32f,8.4f,floor,false);
                Box("Fassadensockel",side*4.015f,.85f,0,.035f,.36f,7.6f,floor,false);
                for(int panel=0;panel<4;panel++)
                {
                    float z=-2.7f+panel*1.8f;
                    Box("Fassadenpaneel",side*4.015f,2.1f,z,.035f,1.9f,1.68f,Color.Lerp(wall,tint,.12f+(panel%2)*.10f),false);
                    Box("Paneelfuge",side*4.04f,2.1f,z+.84f,.025f,1.9f,.035f,floor,false);
                }
            }
            Box("Dachrinne",0,3.67f,-4.18f,8.2f,.13f,.13f,floor,false);
            Box("Eingangsschild",0,3.24f,4.02f,1.65f,.24f,.04f,tint*1.3f,false);
            Box("Deckenleuchte",0,3.52f,0,1.4f,.1f,.28f,tint*1.6f,false);
            // Recessed trim and service conduits stay outside the walking envelope.
            for(int side=-1;side<=1;side+=2)
            {
                Box("Wandabschluss",side*3.62f,3.38f,0,.12f,.18f,7.2f,floor,false);
                Box("Kabeltrasse",side*3.48f,3.18f,-.2f,.16f,.12f,6.8f,wall,false);
                for(int i=0;i<4;i++)
                    Box("Wandfuge",side*3.68f,2.1f,-2.7f+i*1.8f,.025f,2.5f,.035f,floor,false);
                Box("Türmarkierung",side*1.55f,1.8f,4.02f,.16f,.65f,.035f,tint*1.3f,false);
            }
            for(int i=0;i<3;i++)
                Box("Bodenfuge",0,.605f,-2f+i*2f,6.9f,.008f,.035f,wall,false);
            Box("Lüftungsgitter",0,2.95f,-3.68f,1.6f,.35f,.04f,floor,false);
            for(int i=0;i<7;i++)
                Box("Lüftungslamelle",-.66f+i*.22f,2.95f,-3.65f,.06f,.28f,.035f,wall,false);
            Box("Werkbank",0,1.45f,-2.8f,5,.18f,1.1f,floor);
            Box("Werkbankrückwand",0,1.94f,-3.39f,4.8f,.78f,.06f,wall,false);
            for(int i=0;i<5;i++)
            {
                Box("Werkzeughalter",-1.8f+i*.9f,2.02f,-3.34f,.12f,.38f,.06f,floor,false);
                Box("Schubladenfront",-1.8f+i*.9f,1.30f,-2.22f,.82f,.16f,.035f,wall,false);
                Box("Schubladengriff",-1.8f+i*.9f,1.30f,-2.18f,.24f,.035f,.045f,tint,false);
            }
            for(int side=-1;side<=1;side+=2)Box("Bankstütze",side*2,1.02f,-2.8f,.16f,.84f,.85f,wall);
            string equipment=style=="Lab"||style=="Crystal"||style=="Core"?"Messstation":
                style=="Pump"||style=="Factory"?"Ventilprüfstand":
                style=="Market"||style=="Garden"?"Versorgungskiste":
                style=="Tower"||style=="Gate"?"Funkgerät":"Wartungskoffer";
            for(int i=0;i<3;i++)
            {
                Box(equipment,-1.7f+i*1.7f,1.72f,-2.8f,.7f,.36f,.65f,tint,false);
                Box("Kennzeichnung",-1.7f+i*1.7f,1.78f,-2.45f,.45f,.12f,.03f,tint*1.5f,false);
            }
            // Functional equipment fronts face the accessible aisle.
            for(int i=0;i<3;i++)
            {
                float x=-1.7f+i*1.7f;
                Box("Gerätefront",x,1.72f,-2.46f,.58f,.25f,.035f,floor,false);
                Box("Geräteanzeige",x-.13f,1.77f,-2.43f,.24f,.09f,.025f,tint*1.5f,false);
                Box("Geräteschalter",x+.18f,1.68f,-2.43f,.09f,.08f,.025f,wall,false);
            }
            for(int side=-1;side<=1;side+=2)
            {
                Box("Deckenstrebe",side*2.4f,3.54f,0,.14f,.10f,7.2f,floor,false);
                Box("Wandanschluss",side*3.65f,2.65f,1.8f,.08f,.32f,.48f,floor,false);
            }
            Box("Eingangsrampe",0,.52f,4.35f,2.6f,.06f,1.1f,floor);
            switch(style)
            {
                case "Lab": case "Crystal": case "Core":
                    Box("Probenregal",-3.15f,1.6f,-.5f,.65f,2,3.2f,wall);
                    for(int i=0;i<3;i++)Box("Probenkassette",-2.78f,1.4f+i*.35f,-.5f,.12f,.22f,2.6f,tint,false);
                    Box("Probenregister",-2.76f,2.25f,-.5f,.08f,.24f,1.7f,floor,false);
                    break;
                case "Factory": case "Pump": case "Rail":
                    Box("Ersatzteilregal",3.1f,1.6f,-.6f,.8f,2,3.2f,wall);
                    for(int i=0;i<3;i++)Box("Werkzeugablage",2.65f,1.1f+i*.5f,-.6f,.16f,.12f,2.8f,tint,false);
                    Box("Dachentlüftung",2.4f,4.1f,-2f,1.2f,.5f,1.2f,wall);
                    for(int i=0;i<4;i++)Box("Entlüftungslamelle",2.4f,3.95f+i*.10f,-1.38f,1.05f,.04f,.035f,floor,false);
                    break;
                case "Market": case "Garden":
                    Box("Vorratsbank",-3.05f,.95f,0,1.1f,.7f,3.2f,wall);
                    for(int i=0;i<3;i++)Box("Vorratsbehälter",-3.05f,1.5f,-1+i,.65f,.4f,.7f,tint,false);
                    break;
                case "Tower": case "Gate":
                    Box("Funkkonsole",3.1f,1.5f,-.5f,.9f,1.8f,2.4f,wall);
                    Box("Funkanzeige",2.59f,1.9f,-.5f,.08f,.5f,1.7f,tint*1.6f,false);
                    Box("Dachantenne",0,4.8f,-2f,.14f,2,.14f,wall);
                    break;
                default:
                    Box("Materialschrank",-3.1f,1.55f,-.5f,.9f,1.9f,2.8f,wall);
                    for(int i=0;i<2;i++)Box("Schrankgriff",-2.59f,1.55f,-1+i,.08f,.25f,.08f,tint,false);
                    break;
            }
        }

        private static void AddNightMarker(Transform parent,CampaignSite site,Color tint)
        {
            // Bright passive marker, no additional realtime light or shadow pass.
            var marker=WorldGenerator.Primitive(PrimitiveType.Cube,"Leuchtmarke",
                site.Position+new Vector3(-16f,2.55f,13f),new Vector3(.38f,.25f,.38f),tint*1.6f);
            marker.transform.SetParent(parent,true);
            marker.GetComponent<Collider>().enabled=false;
        }

        private static void AddRegionalDetails(Transform parent, CampaignSite site, Color tint, bool outpost)
        {
            Vector3 p = site.Position;
            Color dark = Color.Lerp(tint, new Color(.16f,.19f,.21f), .7f);
            float rear = outpost ? -22.4f : -16f;
            void Detail(string name, float x, float y, float z, float w, float h, float d, Color c)
            {
                var item = WorldGenerator.Primitive(PrimitiveType.Cube, name,
                    p + new Vector3(x,y,z), new Vector3(w,h,d), c);
                item.transform.SetParent(parent,true);
                item.GetComponent<Collider>().enabled = false;
            }
            // Regional facade details share the existing rear service strip.
            for (int i = 0; i < 5; i++)
            {
                float x = -12f + i * 6f;
                Color accent = Color.Lerp(dark, tint, .25f + .1f * (i % 3));
                Detail("Wartungsblende", x, .85f, rear + .12f, 1.8f, .32f, .09f, accent);
                for (int side = -1; side <= 1; side += 2)
                    Detail("Befestigung", x + side * .72f, .85f, rear + .18f,
                        .08f, .08f, .045f, dark);
            }
            // Keep the central mission apron and road access free.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side*15f;
                Detail("Orientierungsmarke", x,.12f,-9f,.24f,.04f,5f,tint*1.35f);
                Detail("Wartungsmarke", x,.12f,-5f,.8f,.04f,.3f,tint*1.35f);
                switch (site.Chapter)
                {
                    case 1:
                        Detail("Kai-Rettungskasten", x,1.3f,rear,.8f,.65f,.4f,new Color(.72f,.32f,.12f));
                        Detail("Wasserstandsmarke", x,2.1f,rear+.25f,.2f,2f,.08f,tint);
                        break;
                    case 2:
                        Detail("Resonanz-Messgehäuse", x,1.6f,rear,.65f,1.1f,.45f,dark);
                        Detail("Messanzeige", x,1.8f,rear+.25f,.4f,.3f,.08f,tint*1.4f);
                        break;
                    case 3:
                        Detail("Leitungskasten", x,1.4f,rear,.85f,.9f,.4f,dark);
                        Detail("Absperrkennzeichnung", x,1.6f,rear+.23f,.55f,.15f,.08f,new Color(.8f,.56f,.17f));
                        break;
                    case 4:
                        Detail("Windmessgehäuse", x,2.1f,rear,.55f,.7f,.45f,dark);
                        Detail("Ziviles Kennfeld", x,1.4f,rear+.25f,.75f,.3f,.08f,tint*1.4f);
                        break;
                    case 5:
                        Detail("Isolatorgehäuse", x,1.6f,rear,.75f,1.2f,.45f,dark);
                        Detail("Resonanzstreifen", x,1.6f,rear+.25f,.14f,.85f,.08f,tint*1.5f);
                        break;
                }
            }
        }

        private static void AddFunctionalDetails(Transform parent, CampaignSite site, string style, Color tint, bool outpost)
        {
            Vector3 p=site.Position;
            float rear=outpost?-30f:-25f;
            Color steel=new Color(.24f,.27f,.29f);
            Color mark=Color.Lerp(tint,new Color(.85f,.72f,.42f),.35f);
            void Part(PrimitiveType shape,string name,float x,float y,float z,float w,float h,float d,Color c)
            {
                var item=WorldGenerator.Primitive(shape,name,p+new Vector3(x,y,z),new Vector3(w,h,d),c);
                item.transform.SetParent(parent,true);
                item.GetComponent<Collider>().enabled=false;
            }
            void Box(string n,float x,float y,float z,float w,float h,float d,Color c)=>Part(PrimitiveType.Cube,n,x,y,z,w,h,d,c);
            void Cyl(string n,float x,float y,float z,float w,float h,Color c)=>Part(PrimitiveType.Cylinder,n,x,y,z,w,h,w,c);
            // Rear service strips leave the central objective apron unchanged.
            switch(style)
            {
                case "Dock": case "Wreck":
                    for(int i=0;i<4;i++){float x=-12+i*8;Cyl("Mooring bollard",x,.65f,rear,.7f,.65f,steel);Box("Kai-Bohlen",x,.1f,rear+1,7.5f,.2f,1.6f,mark);}
                    break;
                case "Pump": case "Factory":
                    for(int i=0;i<3;i++){float x=-10+i*10;Cyl("Ventilgehäuse",x,.8f,rear,1.4f,.8f,steel);Cyl("Ventilrad",x,1.7f,rear,1.1f,.12f,mark);}
                    Box("Rücklaufleitung",0,.45f,rear,25,.5f,.5f,tint);break;
                case "Bunker": case "Lab":
                    for(int i=0;i<3;i++){float x=-10+i*10;Box("Archivschrank",x,1.1f,rear,2,2.2f,.8f,steel);Box("Kennfeld",x,1.7f,rear+.43f,1.3f,.25f,.08f,mark);Box("Sockel",x,.12f,rear,2.4f,.24f,1.2f,tint);}
                    break;
                case "Market": case "Garden":
                    for(int i=0;i<3;i++){float x=-10+i*10;Box("Pflanzkasten",x,.35f,rear,3,.7f,1.6f,steel);for(int j=0;j<3;j++)Part(PrimitiveType.Sphere,"Bodendecker",x+j*.8f-.8f,.8f,rear,.75f,.8f,.75f,new Color(.29f,.43f,.27f));}
                    break;
                case "Tower":
                    for(int i=-1;i<=1;i+=2){Box("Antennenstütze",i*9,2.4f,rear,.4f,4.8f,.4f,steel);Box("Signalpanel",i*9,4.5f,rear,2,.8f,.25f,mark);}
                    Box("Kabelkanal",0,.2f,rear,20,.4f,.6f,steel);break;
                case "Bridge": case "Gate":
                    for(int i=-1;i<=1;i+=2){Box("Wartungspfosten",i*12,1.4f,rear,.4f,2.8f,.4f,steel);Box("Warnfeld",i*12,2.1f,rear+.23f,.65f,.4f,.08f,mark);}
                    break;
                case "Crystal": case "Core":
                    for(int i=0;i<4;i++){float x=-12+i*8;Cyl("Messsockel",x,.35f,rear,1.2f,.35f,steel);Cyl("Resonanzsonde",x,1.3f,rear,.22f,1.3f,tint);Cyl("Sensorkopf",x,2.65f,rear,.55f,.15f,mark);}
                    break;
                case "Rail":
                    for(int i=0;i<6;i++)Box("Gleisschwelle",-12+i*4,.12f,rear,.4f,.24f,3.2f,steel);
                    for(int i=-1;i<=1;i+=2)Box("Abstellgleis",0,.28f,rear+i,25,.15f,.14f,mark);
                    break;
            }
        }

        private static void AddOutpostCladding(Transform parent, CampaignSite site, string style, Color tint)
        {
            Color steel=Color.Lerp(tint,new Color(.19f,.22f,.24f),.65f);
            Color warning=new Color(.73f,.48f,.16f);
            void Panel(string name,Vector3 offset,Vector3 scale,Color color,float roll=0f)
            {
                var obj=WorldGenerator.Primitive(PrimitiveType.Cube,name,site.Position+offset,scale,color);
                obj.transform.rotation=Quaternion.Euler(0,0,roll);
                obj.transform.SetParent(parent,true);
                obj.GetComponent<Collider>().enabled=false;
                WorldVisuals.ApplySurface(obj.GetComponent<Renderer>(),WorldVisuals.Surface.Metal);
            }
            // Cladding and reinforcement follow existing structures; no new collision footprint.
            for(int i=0;i<8;i++)
            {
                float x=-14f+i*4f;
                Panel("Rückwandsegment",new Vector3(x,2.4f,-22.46f),new Vector3(3.75f,3.8f,.08f),Color.Lerp(steel,tint,.12f+(i%3)*.07f));
                Panel("Verstärkungsprofil",new Vector3(x-1.9f,2.4f,-22.38f),new Vector3(.16f,4.4f,.12f),steel);
            }
            switch(style)
            {
                case "Rail":
                    for(int i=0;i<3;i++)
                    {
                        float x=-12+i*12;
                        for(int j=0;j<4;j++)Panel("Wagenfenster",new Vector3(x-3.3f+j*2.2f,2.8f,-22.45f),new Vector3(1.45f,.85f,.08f),steel*.45f);
                        Panel("Wagenzierstreifen",new Vector3(x,1.8f,-22.43f),new Vector3(9.6f,.18f,.08f),warning);
                    }
                    break;
                case "Tower":
                    for(int i=0;i<5;i++)
                    {
                        float y=2.4f+i*4.5f;
                        Panel("Gerüstquerprofil",new Vector3(0,y,-23.45f),new Vector3(5.2f,.22f,.16f),tint);
                        Panel("Gerüstdiagonale",new Vector3(0,y,-23.35f),new Vector3(5.8f,.18f,.14f),steel,i%2==0?40f:-40f);
                    }
                    break;
                case "Bridge": case "Gate":
                    for(int side=-1;side<=1;side+=2)
                        for(int i=0;i<4;i++)Panel("Stützenverstärkung",new Vector3(side*13,1.5f+i*3f,-21.45f),new Vector3(2.05f,.24f,.12f),tint);
                    break;
                case "Pump": case "Factory":
                    for(int i=0;i<3;i++)
                        Panel("Tankkennfeld",new Vector3(-12+i*12,6.8f,-21.96f),new Vector3(1.4f,.65f,.08f),warning);
                    break;
            }
        }

        private static void BuildOutpost(Transform parent, CampaignSite site, string style, Color tint)
        {
            Vector3 p=site.Position;
            void Box(string n,float x,float y,float z,float w,float h,float d,Color c,bool collidable=true) =>
                AddStructure(parent,PrimitiveType.Cube,n,p+new Vector3(x,y,z),new Vector3(w,h,d),c,collidable);
            void Cylinder(string n,float x,float y,float z,float w,float h,Color c,bool collidable=true) =>
                AddStructure(parent,PrimitiveType.Cylinder,n,p+new Vector3(x,y,z),new Vector3(w,h,w),c,collidable);
            Color steel=Color.Lerp(tint,new Color(.22f,.24f,.25f),.5f);
            // Back and side structures only: objective cargo, waves and escort paths use the central apron.
            Box("Rückwand",0,2.4f,-23,34,4.8f,1,steel);
            switch(style)
            {
                case "Dock": case "Wreck":
                    for(int i=0;i<4;i++)Cylinder("Festmacher",-15+i*10,1.4f,-21,1.2f,1.4f,tint);
                    Box("Rumpf- oder Stegträger",0,4.8f,-23,28,.8f,6,tint);
                    // Facade details: cap at 8 objects
                    for(int i=0;i<4;i++){Box("Ladeklappe",-14+i*9,1.2f,-20.2f,3,.6f,.3f,steel,false);Cylinder("Bollard",-16+i*9,0.8f,-20.5f,.4f,.8f,steel,false);}
                    break;
                case "Pump": case "Factory":
                    for(int i=0;i<3;i++){Cylinder("Prozesstank",-12+i*12,4.8f,-25,6,4.5f,tint);Cylinder("Entlüfter",-12+i*12,11,-25,1.2f,2.2f,steel);}
                    Box("Sammelrohr",0,6,-21,32,1,1,tint*1.3f);
                    // Facade details: cap at 12 objects
                    for(int i=0;i<3;i++){Box("Ventilbank",-14+i*12,3.5f,-24.2f,4,.5f,.4f,steel,false);Cylinder("Messrohr",-10+i*12,9.5f,-24.5f,.3f,1.5f,tint*1.2f,false);}
                    break;
                case "Tower":
                    Box("Signalgerüst",0,12,-26,5,24,5,steel);
                    Cylinder("Antennenring",0,24,-26,9,.35f,tint*1.3f);
                    // Facade details: cap at 6 objects
                    for(int i=0;i<3;i++){Box("Antennenarm",-2.5f,14+i*4,-26,5,.15f,.3f,steel,false);Cylinder("Blinklicht",0,26+i*1.5f,-26,.5f,.5f,Color.red,false);}
                    break;
                case "Bridge": case "Gate":
                    for(int i=-1;i<=1;i+=2)Box("Tragstütze",i*13,6,-23,2,12,3,steel);
                    Box("Traverse",0,12,-23,28,1.3f,3,tint);
                    // Facade details: cap at 8 objects
                    for(int i=0;i<4;i++){Box("Seilanker",-12+i*8,12.5f,-22.5f,1.5f,.3f,1,steel,false);Cylinder("Laterne",-10+i*8,13.5f,-21.5f,.4f,1.2f,tint*1.5f,false);}
                    break;
                case "Crystal":
                    for(int i=0;i<5;i++){var r=WorldGenerator.Primitive(PrimitiveType.Cube,"Glasader",p+new Vector3(-14+i*7,4+i%2,-25),new Vector3(2,8+i%2*4,2),tint*1.2f);r.GetComponent<MeshFilter>().sharedMesh=WorldGenerator.CrystalMesh();r.transform.rotation=Quaternion.Euler(6*i,17*i,12*(i-2));r.transform.SetParent(parent,true);}
                    // Keep the shared crystal topology; add only collision-free bases and reflectors.
                    for(int i=0;i<5;i++){Cylinder("Prismenbasis",-14+i*7,0.5f,-25.5f,1.2f,.5f,tint*0.8f,false);Box("Reflektor",-14+i*7,9+i%2*4,-24.2f,1.5f,.2f,1.5f,Color.white,false);}
                    break;
                case "Rail":
                    for(int i=0;i<3;i++)Box("Abgestellter Wagen",-12+i*12,2,-25,10,3.8f,5,tint);
                    Box("Gleisrest",0,.0f,-21,34,.15f,.4f,steel);
                    // Facade details: cap at 9 objects
                    for(int i=0;i<3;i++){Box("Prellbock",-17+i*12,1.5f,-25.5f,2,1,1.5f,steel,false);Cylinder("Signal",-10+i*12,4.5f,-24.5f,.4f,2,tint*1.3f,false);}
                    break;
                case "Garden": case "Market":
                    for(int i=0;i<3;i++){Box("Standpfosten",-12+i*12,2,-23,.6f,4,.6f,steel);Box("Wetterdach",-12+i*12,4,-23,8,.35f,6,tint);}
                    // Facade details: cap at 12 objects
                    for(int i=0;i<3;i++){Box("Marktkiste",-14+i*12,1.2f,-21.5f,2,1,2,tint*0.9f,false);Cylinder("Blumentopf",-10+i*12,1.2f,-20.5f,.8f,.8f,Color.green,false);}
                    break;
                default:
                    for(int i=0;i<3;i++){Box("Archiv- oder Schutzkabine",-12+i*12,2.4f,-26,9,4.5f,6,steel);Box("Fensterband",-12+i*12,3,-22.9f,6,1,.15f,tint*1.4f);}
                    // Facade details: cap at 9 objects
                    for(int i=0;i<3;i++){Box("Lüftung",-10+i*12,5.5f,-25.2f,3,.4f,.3f,steel,false);Cylinder("Kamera",-8+i*12,4.5f,-25.5f,.5f,.5f,Color.black,false);}
                    break;
            }
        }

        private static void BuildWreckedShuttle(Transform parent,CampaignSite site,Color tint)
        {
            Vector3 center=site.Position;
            Color hull=Color.Lerp(new Color(.12f,.15f,.18f),tint,.35f);
            Color torn=Color.Lerp(hull,new Color(.68f,.35f,.17f),.48f);
            Color glass=new Color(.07f,.20f,.27f);
            void Part(PrimitiveType shape,string name,Vector3 offset,Vector3 scale,Vector3 rotation,Color color)
            {
                var part=WorldGenerator.Primitive(shape,name,center+offset,scale,color);
                part.transform.rotation=Quaternion.Euler(rotation);
                part.transform.SetParent(parent,true);
                var collider=part.GetComponent<Collider>();
                if(collider)collider.enabled=false;
                WorldVisuals.ApplySurface(part.GetComponent<Renderer>(),
                    name.Contains("Wrack_Glas")?WorldVisuals.Surface.Crystal:
                    name.Contains("Wrack_Hitzespur")?WorldVisuals.Surface.Soil:WorldVisuals.Surface.Metal);
            }

            Part(PrimitiveType.Capsule,"Wrack_Rumpf_Hauptsektion",new Vector3(0f,.9f,-19f),
                new Vector3(1.7f,3.8f,1.35f),new Vector3(84f,0f,-8f),hull);
            Part(PrimitiveType.Capsule,"Wrack_Rumpf_Heck",new Vector3(.1f,.85f,-25.3f),
                new Vector3(1.15f,2.4f,1f),new Vector3(76f,0f,13f),torn);
            Part(PrimitiveType.Sphere,"Wrack_Glas_Cockpit",new Vector3(0f,1.55f,-16.3f),
                new Vector3(1.75f,.95f,1.5f),new Vector3(14f,0f,0f),glass);
            Part(PrimitiveType.Cube,"Wrack_Cockpitrahmen",new Vector3(0f,1.65f,-16.45f),
                new Vector3(1.95f,.12f,1.72f),new Vector3(14f,0f,0f),hull);

            Part(PrimitiveType.Cube,"Wrack_LinkesTragflächenstück",new Vector3(-3.2f,.3f,-19.1f),
                new Vector3(6.4f,.28f,2.3f),new Vector3(0f,0f,8f),hull);
            Part(PrimitiveType.Cube,"Wrack_RechtesTragflächenstück",new Vector3(3.1f,.55f,-20.5f),
                new Vector3(4.6f,.24f,1.8f),new Vector3(0f,0f,-19f),torn);
            Part(PrimitiveType.Cube,"Wrack_AbgerisseneFlügelspitze",new Vector3(-6.8f,.6f,-22.2f),
                new Vector3(2.5f,.20f,1.3f),new Vector3(0f,0f,-34f),torn);
            Part(PrimitiveType.Cube,"Wrack_Heckflosse",new Vector3(.2f,1.2f,-26.2f),
                new Vector3(.28f,2.4f,1.8f),new Vector3(0f,0f,17f),hull);
            Part(PrimitiveType.Cube,"Wrack_AbgebrocheneHeckflosse",new Vector3(1.6f,.7f,-27.1f),
                new Vector3(1.8f,.18f,1.1f),new Vector3(0f,0f,-26f),torn);

            for(int side=-1;side<=1;side+=2)
            {
                float x=side*2.15f;
                Part(PrimitiveType.Cylinder,side<0?"Wrack_Triebwerk_Links":"Wrack_Triebwerk_Rechts",
                    new Vector3(x,.25f,-20.3f),new Vector3(.72f,1.7f,.72f),new Vector3(88f,0f,side*7f),hull*.72f);
                Part(PrimitiveType.Cube,side<0?"Wrack_Fahrwerksstrebe_Links":"Wrack_Fahrwerksstrebe_Rechts",
                    new Vector3(x,.12f,-18.5f),new Vector3(.16f,1.15f,.18f),new Vector3(0f,0f,side*24f),torn);
            }

            Part(PrimitiveType.Cube,"Wrack_Hitzespur",new Vector3(0f,-.58f,-20f),
                new Vector3(9f,.035f,15f),new Vector3(0f,0f,0f),new Color(.12f,.10f,.085f));
            Vector3[] debris=
            {
                new Vector3(-5.3f,-.55f,-16.3f),new Vector3(5.1f,-.55f,-17.2f),
                new Vector3(-4.2f,-.55f,-25.8f),new Vector3(3.8f,-.55f,-27.4f),
                new Vector3(6.7f,-.55f,-22.8f),new Vector3(-7.3f,-.55f,-19.7f)
            };
            for(int i=0;i<debris.Length;i++)
            {
                Vector3 size=new Vector3(.55f+i%3*.22f,.10f,.8f+i%2*.35f);
                Part(PrimitiveType.Cube,"Wrack_Trümmerplatte_"+i,debris[i],size,
                    new Vector3(0f,i*31f, i%2==0?18f:-23f),i%2==0?torn:hull);
            }
        }

        private static void BuildLandmark(Transform parent, CampaignSite site, Color color)
        {
            Vector3 center = site.Position;
            switch (site.Chapter)
            {
                case 1:
                    for (int i = 0; i < 3; i++)
                        AddStructure(parent, PrimitiveType.Cube, "Kaikran", center + new Vector3(-14f + i * 9f, 4f, -16f),
                            new Vector3(1.7f, 8f, 2.2f), color);
                    AddStructure(parent, PrimitiveType.Cube, "Kaigang", center + new Vector3(-4f, 7.4f, -16f),
                        new Vector3(22f, 0.9f, 3f), color * 0.8f);
                    // Facade details: cap at 10 objects
                    for (int i = 0; i < 3; i++)
                    {
                        AddStructure(parent, PrimitiveType.Cube, "Kranausleger", center + new Vector3(-14f + i * 9f, 8.5f, -15f),
                            new Vector3(6f, 0.3f, 1f), color * 0.7f, false);
                        AddStructure(parent, PrimitiveType.Cylinder, "Seilrolle", center + new Vector3(-13f + i * 9f, 8.5f, -15.5f),
                            new Vector3(0.5f, 0.5f, 0.5f), Color.gray, false);
                    }
                    AddStructure(parent, PrimitiveType.Cube, "Geländer", center + new Vector3(-4f, 7.8f, -14.5f),
                        new Vector3(22f, 0.4f, 0.2f), Color.gray, false);
                    break;
                case 2:
                    for (int i = 0; i < 5; i++)
                    {
                        var rock = WorldGenerator.Primitive(PrimitiveType.Cube, "Bruchkristall",
                            center + new Vector3(-14f + i * 6f, 2f + i % 3, -17f), new Vector3(2f, 7f + i % 3, 2f),
                            color * (1.1f + i * 0.11f));
                        rock.GetComponent<MeshFilter>().sharedMesh = WorldGenerator.CrystalMesh();
                        rock.transform.rotation = Quaternion.Euler(i * 12f, i * 32f, 18f - i * 7f);
                        rock.transform.SetParent(parent, true);
                    }
                    // Facade details: cap at 15 objects
                    for (int i = 0; i < 5; i++)
                    {
                        AddStructure(parent, PrimitiveType.Cube, "Kristallsplitter", center + new Vector3(-12f + i * 6f, 0.5f, -15f - i % 2),
                            new Vector3(1f, 1.5f + i % 3, 1f), color * (1.2f + i * 0.1f), false);
                        AddStructure(parent, PrimitiveType.Cylinder, "Leuchtmoos", center + new Vector3(-15f + i * 6f, 3f + i % 3, -18f),
                            new Vector3(0.6f, 0.3f, 0.6f), Color.Lerp(color, Color.cyan, 0.5f), false);
                    }
                    break;
                case 3:
                    for (int i = 0; i < 3; i++)
                        AddStructure(parent, PrimitiveType.Cylinder, "Dampfkessel",
                            center + new Vector3(-11f + i * 11f, 2.5f, -17f), new Vector3(5f, 2.5f + i, 5f), color);
                    AddStructure(parent, PrimitiveType.Cube, "Rohrtrasse", center + new Vector3(2f, 4f, -12f),
                        new Vector3(28f, 0.8f, 1.4f), color * 1.4f);
                    // Facade details: cap at 12 objects
                    for (int i = 0; i < 3; i++)
                    {
                        AddStructure(parent, PrimitiveType.Cylinder, "Druckventil", center + new Vector3(-11f + i * 11f, 5.5f + i, -15f),
                            new Vector3(1f, 1.5f, 1f), Color.Lerp(color, Color.red, 0.4f), false);
                        AddStructure(parent, PrimitiveType.Cube, "Messuhr", center + new Vector3(-9f + i * 11f, 5f + i, -15.5f),
                            new Vector3(1.5f, 1f, 0.3f), Color.black, false);
                    }
                    for (int i = 0; i < 4; i++)
                        AddStructure(parent, PrimitiveType.Cylinder, "Rohrhalter", center + new Vector3(2f + i * 7f, 3.5f, -11.5f),
                            new Vector3(0.3f, 0.5f, 0.3f), Color.gray, false);
                    break;
                case 4:
                    for (int i = 0; i < 4; i++)
                        AddStructure(parent, PrimitiveType.Cube, "Windpfeiler",
                            center + new Vector3(-14f + i * 8f, 6f, -16f), new Vector3(1.4f, 12f, 1.4f), color);
                    AddStructure(parent, PrimitiveType.Cube, "Deck der Oberstadt", center + new Vector3(-2f, 11f, -16f),
                        new Vector3(29f, 1.2f, 8f), color * 1.25f);
                    // Facade details: cap at 14 objects
                    for (int i = 0; i < 4; i++)
                    {
                        AddStructure(parent, PrimitiveType.Cube, "Rotorflügel", center + new Vector3(-14f + i * 8f, 12.5f, -16f),
                            new Vector3(8f, 0.2f, 1.4f), Color.Lerp(color, Color.white, 0.3f), false);
                        AddStructure(parent, PrimitiveType.Cylinder, "Nabe", center + new Vector3(-14f + i * 8f, 12.5f, -16f),
                            new Vector3(1.5f, 1.5f, 1.5f), Color.gray, false);
                    }
                    AddStructure(parent, PrimitiveType.Cube, "Brüstungszaun", center + new Vector3(-2f, 11.5f, -12f),
                        new Vector3(29f, 0.5f, 0.2f), Color.gray, false);
                    break;
                default:
                    for (int i = 0; i < 3; i++)
                        AddStructure(parent, PrimitiveType.Cube, "Kühlrippe",
                            center + new Vector3(-13f + i * 12f, 4f, -18f), new Vector3(3.2f, 9f, 7f), color);
                    AddStructure(parent, PrimitiveType.Cylinder, "Signalanker", center + new Vector3(12f, 7f, -15f),
                        new Vector3(1f, 3.8f, 1f), color * 1.8f);
                    // Facade details: cap at 10 objects
                    for (int i = 0; i < 3; i++)
                    {
                        AddStructure(parent, PrimitiveType.Cube, "Kühllamelle", center + new Vector3(-13f + i * 12f, 8.5f, -15f),
                            new Vector3(3.2f, 0.3f, 6f), Color.Lerp(color, Color.cyan, 0.3f), false);
                        AddStructure(parent, PrimitiveType.Cylinder, "Sensor", center + new Vector3(-10f + i * 12f, 9f, -15f),
                            new Vector3(0.5f, 1f, 0.5f), Color.yellow, false);
                    }
                    AddStructure(parent, PrimitiveType.Cube, "Antennenmast", center + new Vector3(12f, 11f, -15f),
                        new Vector3(0.5f, 4f, 0.5f), Color.gray, false);
                    break;
            }
        }

        private static void AddStructure(Transform parent, PrimitiveType shape, string name, Vector3 position, Vector3 scale, Color color, bool collidable = true)
        {
            var structure = WorldGenerator.Primitive(shape, name, position, scale, color);
            if (name == "Vorplatz") structure.GetComponent<MeshFilter>().sharedMesh = ProceduralAssetFactory.ApronMesh;
            if (!collidable) structure.GetComponent<Collider>().enabled = false;
            structure.transform.SetParent(parent, true);
        }
    }
}
