using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using Aetherfall.World;

namespace Aetherfall.Campaign
{
    internal sealed class WorldAtlas
    {
        internal sealed class Place
        {
            internal CampaignSite Site;
            internal string Style;
            internal string Description;
            internal bool IsOutpost;
        }
        internal sealed class Route
        {
            internal Place A, B;
            internal Vector2 Start, Delta, Minimum, Maximum;
            internal float InverseSquaredLength;

            internal Route(Place a, Place b)
            {
                A = a;
                B = b;
                Start = new Vector2(a.Site.Position.x, a.Site.Position.z);
                Vector2 end = new Vector2(b.Site.Position.x, b.Site.Position.z);
                Delta = end - Start;
                InverseSquaredLength = 1f / Delta.sqrMagnitude;
                Minimum = Vector2.Min(Start, end);
                Maximum = Vector2.Max(Start, end);
            }
        }
        internal static WorldAtlas Current { get; private set; }
        internal readonly List<Place> Places = new List<Place>();
        internal readonly List<Route> Routes = new List<Route>();
        internal IReadOnlyList<SettlementDefinition> Settlements { get; private set; }
        internal Texture2D MapTexture { get; private set; }
        internal const float MinX = -1150f, MaxX = 1250f, MinZ = -850f, MaxZ = 950f;
        internal static readonly Color[] Palette = {
            new Color(.26f,.63f,.65f), new Color(.66f,.43f,.85f),
            new Color(.78f,.51f,.28f), new Color(.44f,.67f,.83f),
            new Color(.60f,.38f,.65f) };
        internal static WorldAtlas Load(CampaignCatalog catalog)
        {
            var asset = Resources.Load<TextAsset>("WorldAtlas");
            if (!asset) throw new FormatException("Weltatlas fehlt.");
            var result = new WorldAtlas();
            var places = new Dictionary<string, Place>();
            var edges = new HashSet<string>();
            var styles = new HashSet<string> { "Wreck","Pump","Bunker","Market","Tower","Dock","Gate","Crystal","Lab","Bridge","Factory","Rail","Garden","Core" };
            foreach (string line in asset.text.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                string[] f = line.Trim().Split('|');
                if (f[0] == "P" && f.Length == 6)
                {
                    int chapter = int.Parse(f[1], CultureInfo.InvariantCulture);
                    var site = catalog.Sites.Single(s => s.Chapter == chapter && s.Name == f[3]);
                    if (!styles.Contains(f[4]) || string.IsNullOrWhiteSpace(f[5]) ||
                        result.Places.Any(p => p.Site == site)) throw new FormatException("Ungültiges Ortsprofil " + f[3]);
                    var p = new Place { Site = site, Style = f[4], Description = f[5], IsOutpost = int.Parse(f[2],CultureInfo.InvariantCulture)>=9 };
                    places.Add(f[1] + "/" + f[2], p);
                    result.Places.Add(p);
                }
                else if (f[0] == "R" && f.Length == 5)
                {
                    string a = f[1] + "/" + f[2], b = f[3] + "/" + f[4];
                    string key = string.CompareOrdinal(a,b) < 0 ? a + ":" + b : b + ":" + a;
                    if (a == b || !edges.Add(key)) throw new FormatException("Doppelter Weg " + key);
                    result.Routes.Add(new Route(places[a], places[b]));
                }
                else throw new FormatException("Unbekannter Atlas-Eintrag " + line);
            }
            if (result.Places.Count != catalog.Sites.Count) throw new FormatException("Atlas ist unvollständig.");
            var reached = new HashSet<Place> { result.Places[0] };
            int before;
            do {
                before = reached.Count;
                foreach (var route in result.Routes)
                    if (reached.Contains(route.A) || reached.Contains(route.B)) { reached.Add(route.A); reached.Add(route.B); }
            } while (reached.Count > before);
            if (reached.Count != result.Places.Count) throw new FormatException("Atlas enthält getrennte Wege.");
            return result;
        }
        internal static void Build(CampaignCatalog catalog)
        {
            Current = Load(catalog);
            Current.Settlements = SettlementCatalog.Load(catalog, CampaignDialogues.Load(catalog));
            var parent = new GameObject("Sektor 09 – Landschaft und Verkehrsnetz").transform;
            Current.BuildRelief(parent);
            var roadSectors = new Dictionary<Vector2Int, Transform>();
            foreach (var route in Current.Routes)
            {
                Vector3 a = route.A.Site.Position, b = route.B.Site.Position;
                Vector3 d = b - a;
                Vector3 mid = (a+b)/2f; mid.y = .52f;
                bool inter = route.A.Site.Chapter != route.B.Site.Chapter;
                var road = WorldGenerator.Primitive(PrimitiveType.Cube, "Trasse " + route.A.Site.Name + " – " + route.B.Site.Name,
                    mid, new Vector3(inter ? 9f : 6f,.028f,d.magnitude), new Color(.15f,.19f,.20f));
                d.y=0f;
                road.transform.rotation = Quaternion.LookRotation(d);
                WorldVisuals.ApplySurface(road.GetComponent<Renderer>(),WorldVisuals.Surface.Concrete);
                road.GetComponent<Collider>().enabled = false;
                Vector2Int sector = new Vector2Int(Mathf.FloorToInt(mid.x / 240f), Mathf.FloorToInt(mid.z / 240f));
                if (!roadSectors.TryGetValue(sector, out Transform sectorRoot))
                {
                    sectorRoot = new GameObject("Straßenabschnitt " + sector).transform;
                    sectorRoot.SetParent(parent, false);
                    roadSectors.Add(sector, sectorRoot);
                }
                road.transform.SetParent(sectorRoot,true);
                Vector3 side=Vector3.Cross(Vector3.up,d.normalized);
                float half=inter?4.5f:3f;
                // Gravel shoulders soften the hard transition between roads and surrounding terrain.
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var shoulder=WorldGenerator.Primitive(PrimitiveType.Cube,"Schotterbankett",mid+side*(half+.65f)*sign-Vector3.up*.006f,
                        new Vector3(1.3f,.018f,d.magnitude),Color.Lerp(Palette[route.A.Site.Chapter-1],new Color(.25f,.24f,.21f),.75f));
                    shoulder.transform.rotation=road.transform.rotation;
                    shoulder.GetComponent<Collider>().enabled=false;
                    shoulder.transform.SetParent(sectorRoot,true);
                    WorldVisuals.ApplySurface(shoulder.GetComponent<Renderer>(),WorldVisuals.Surface.Soil);
                    shoulder.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                // Continuous edge strips share one material and stay within the cleared travel lane.
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var edge=WorldGenerator.Primitive(PrimitiveType.Cube,"Trassenrand",mid+side*(half-.18f)*sign+Vector3.up*.025f,
                        new Vector3(.14f,.015f,d.magnitude),Palette[route.A.Site.Chapter-1]*.65f);
                    edge.transform.rotation=road.transform.rotation;
                    edge.GetComponent<Collider>().enabled=false;
                    edge.transform.SetParent(sectorRoot,true);
                }
                // Broken centre markings identify major routes without adding colliders.
                if(inter && !WorldRenderRange.LegacyMode)
                {
                    for(float distance=12f;distance<d.magnitude-12f;distance+=24f)
                    {
                        Vector3 point=a+d.normalized*distance;
                        point.y=road.transform.position.y+road.transform.localScale.y*.5f+.009f;
                        var marking=WorldGenerator.Primitive(PrimitiveType.Cube,"Fahrbahnmarkierung",point,
                            new Vector3(.16f,.012f,Mathf.Min(7f,distance)),new Color(.58f,.57f,.44f));
                        marking.transform.rotation=road.transform.rotation;
                        marking.GetComponent<Collider>().enabled=false;
                        marking.transform.SetParent(sectorRoot,true);
                    }
                }
                if(inter)
                {
                    for(float distance=45f;distance<d.magnitude-45f;distance+=45f)
                    {
                        Vector3 point=a+d.normalized*distance+side*5.5f;
                        if(Current.Places.Any(p=>Vector2.Distance(new Vector2(point.x,point.z),new Vector2(p.Site.Position.x,p.Site.Position.z))<40f))continue;
                        if(Current.Settlements.Any(t=>Vector2.Distance(new Vector2(point.x,point.z),new Vector2(t.Center.x,t.Center.z))<42f))continue;
                        point.y=1.05f;
                        var post=WorldGenerator.Primitive(PrimitiveType.Cube,"Fernwegmarkierung",point,new Vector3(.22f,1.1f,.22f),Palette[route.B.Site.Chapter-1]);
                        post.GetComponent<Collider>().enabled=false;post.transform.SetParent(sectorRoot,true);
                    }
                }
            }
            foreach (Transform sector in roadSectors.Values) WorldRenderRange.Instance?.Register(sector);
            foreach (var town in Current.Settlements)
            {
                var anchor=Current.Places.Single(p=>p.Site.Chapter==town.Chapter &&
                    Vector3.Distance(p.Site.Position,town.Center)<60f &&
                    (p.Site.Name.Contains("Siedlung")||p.Site.Name=="Schichthaus"||p.Site.Name=="Wintergarten"||p.Site.Name=="Atemgarten"));
                Vector3 a=anchor.Site.Position,b=town.Center,mid=(a+b)/2f;
                mid.y=.525f;
                var road=WorldGenerator.Primitive(PrimitiveType.Cube,"Zufahrt "+town.Name,mid,
                    new Vector3(5f,.025f,(b-a).magnitude),new Color(.19f,.24f,.24f));
                road.transform.rotation=Quaternion.LookRotation(b-a);
                road.GetComponent<Collider>().enabled=false;
                road.transform.SetParent(parent,true);
            }
            foreach (var place in Current.Places) Current.BuildSilhouette(parent, place);
            Physics.SyncTransforms();
            Current.BuildWildLandscape(parent);
        }
        private static Mesh landscapeRock;
        private static Mesh landscapeCrown;
        private static Mesh landscapeGrass;
        private static Mesh GrassMesh()
        {
            if(landscapeGrass)return landscapeGrass;
            var vertices=new Vector3[12];
            var uv=new Vector2[12];
            var triangles=new List<int>();
            for(int plane=0;plane<2;plane++)
            {
                Vector3 side=plane==0?Vector3.right:Vector3.forward;
                Vector3 bend=plane==0?Vector3.forward:Vector3.right;
                int k=plane*6;
                for(int row=0;row<3;row++)
                {
                    float t=row*.5f;
                    Vector3 center=Vector3.up*(t-.5f)+bend*t*t*.35f;
                    float width=.5f*(1f-t*.96f);
                    vertices[k+row*2]=center-side*width;
                    vertices[k+row*2+1]=center+side*width;
                    uv[k+row*2]=new Vector2(0,t);
                    uv[k+row*2+1]=new Vector2(1,t);
                }
                for(int row=0;row<2;row++)
                {
                    int v=k+row*2;
                    triangles.AddRange(new[]{v,v+1,v+2,v+1,v+3,v+2,v+2,v+1,v,v+2,v+3,v+1});
                }
            }
            landscapeGrass=new Mesh{name="Gebogene Grasblätter"};
            landscapeGrass.vertices=vertices;landscapeGrass.uv=uv;
            landscapeGrass.SetTriangles(triangles,0);
            var normals=new Vector3[12];
            var tangents=new Vector4[12];
            for(int i=0;i<12;i++){normals[i]=Vector3.up;tangents[i]=new Vector4(1,0,0,1);}
            landscapeGrass.normals=normals;landscapeGrass.tangents=tangents;
            landscapeGrass.RecalculateBounds();
            return landscapeGrass;
        }

        private static Mesh LandscapeMesh(bool crown)
        {
            Mesh cached=crown?landscapeCrown:landscapeRock;
            if(cached)return cached;
            int sides=crown?12:9,rings=crown?7:5;
            var vertices=new List<Vector3>();
            var uv=new List<Vector2>();
            var indices=new List<int>();
            for(int j=0;j<=rings;j++)
            {
                float v=(float)j/rings,latitude=Mathf.PI*v;
                for(int i=0;i<=sides;i++)
                {
                    float u=(float)i/sides,angle=u*Mathf.PI*2f;
                    float variation=1f+(Mathf.PerlinNoise(Mathf.Cos(angle)*2f+8f,Mathf.Sin(angle)*2f+v*5f+12f)-.5f)*(crown?.55f:.8f);
                    float radius=Mathf.Sin(latitude)*variation*.5f;
                    vertices.Add(new Vector3(Mathf.Cos(angle)*radius,Mathf.Cos(latitude)*.5f,Mathf.Sin(angle)*radius));
                    uv.Add(new Vector2(u,v));
                    if(j<rings&&i<sides)
                    {
                        int a=j*(sides+1)+i,b=a+1,c=a+sides+1,d=c+1;
                        if(j>0){indices.Add(a);indices.Add(b);indices.Add(c);}
                        if(j<rings-1){indices.Add(b);indices.Add(d);indices.Add(c);}
                    }
                }
            }
            cached=new Mesh{name=crown?"Unregelmäßige Baumkrone":"Verwitterter Landschaftsfels"};
            cached.SetVertices(vertices);cached.SetUVs(0,uv);cached.SetTriangles(indices,0);cached.RecalculateNormals();
            var normals=cached.normals;
            for(int j=0;j<=rings;j++)
            {
                int first=j*(sides+1),last=first+sides;
                Vector3 n=(normals[first]+normals[last]).normalized;
                normals[first]=normals[last]=n;
                if(j==0||j==rings)for(int i=0;i<=sides;i++)normals[first+i]=j==0?Vector3.up:Vector3.down;
            }
            cached.normals=normals;
            // Supply a stable tangent basis for the shared normal-mapped surface materials.
            var tangents=new Vector4[vertices.Count];
            for(int j=0;j<=rings;j++)
            for(int i=0;i<=sides;i++)
            {
                int index=j*(sides+1)+i;
                float angle=(float)(i%sides)/sides*Mathf.PI*2f;
                Vector3 tangent=Vector3.ProjectOnPlane(new Vector3(-Mathf.Sin(angle),0f,Mathf.Cos(angle)),normals[index]).normalized;
                tangents[index]=new Vector4(tangent.x,tangent.y,tangent.z,1f);
            }
            cached.tangents=tangents;
            cached.RecalculateBounds();
            if(crown)landscapeCrown=cached;else landscapeRock=cached;
            return cached;
        }

        private void BuildWildLandscape(Transform parent)
        {
            // Deterministic clusters outside mission, settlement and road clearance areas.
            for(float z=MinZ+45f;z<MaxZ-45f;z+=90f)
            for(float x=MinX+45f;x<MaxX-45f;x+=90f)
            {
                // Independent cell seeds keep neighbouring clusters stable across quality settings.
                int cellX=Mathf.RoundToInt((x-MinX-45f)/90f);
                int cellZ=Mathf.RoundToInt((z-MinZ-45f)/90f);
                var random=new System.Random(unchecked(90217 ^ (cellX*73856093) ^ (cellZ*19349663)));
                float px=x+(float)(random.NextDouble()-.5)*35f;
                float pz=z+(float)(random.NextDouble()-.5)*35f;
                var q=new Vector2(px,pz);
                if(Places.Any(p=>Vector2.Distance(q,new Vector2(p.Site.Position.x,p.Site.Position.z))<90f)||
                   Settlements.Any(t=>Vector2.Distance(q,new Vector2(t.Center.x,t.Center.z))<70f)||
                   Routes.Any(r=>DistanceToRoute(q,r)<45f))continue;
                if(px> -106f&&px<241f&&pz> -106f&&pz<241f)continue;
                float h=Relief(px,pz,out _,out _);
                if(h<2f)continue;
                // Cluster density follows broad ecological patches rather than a uniform grid.
                float habitat=Mathf.PerlinNoise(px*.009f+37f,pz*.009f+19f);
                int samples=Mathf.Clamp(Mathf.RoundToInt(2f+habitat*5f),2,6);
                var root=new GameObject("Wildlandschaft "+cellX+"_"+cellZ).transform;
                root.SetParent(parent,false);
                for(int i=0;i<samples;i++)
                {
                    var sampleRandom=new System.Random(unchecked(90217 ^ (cellX*73856093) ^ (cellZ*19349663) ^ ((i+1)*83492791)));
                    float sx=px+(float)(sampleRandom.NextDouble()-.5)*12f;
                    float sz=pz+(float)(sampleRandom.NextDouble()-.5)*12f;
                    // Sample the actual terrain mesh rather than the continuous height function.
                    if(!Physics.Raycast(new Vector3(sx,70f,sz),Vector3.down,out var hit,70f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    if(hit.normal.y<.72f||!hit.collider.GetComponent<MeshCollider>()||!hit.collider.name.StartsWith("Geländekachel"))continue;
                    float size=1f+(float)sampleRandom.NextDouble()*2f;
                    Relief(sx,sz,out _,out int region);
                    // Validate individual cluster samples as well as their centre.
                    var samplePosition=new Vector2(sx,sz);
                    if(Places.Any(p=>Vector2.Distance(samplePosition,new Vector2(p.Site.Position.x,p.Site.Position.z))<90f)||
                       Settlements.Any(t=>Vector2.Distance(samplePosition,new Vector2(t.Center.x,t.Center.z))<70f)||
                       Routes.Any(r=>DistanceToRoute(samplePosition,r)<45f))continue;
                    float localHabitat=Mathf.PerlinNoise(sx*.027f+117f,sz*.027f+53f);
                    float slopeSuitability=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.72f,.96f,hit.normal.y));
                    bool tree=(region==0||region==3)&&sampleRandom.NextDouble()<(.20f+habitat*.45f+localHabitat*.25f)*slopeSuitability;
                    void Part(PrimitiveType shape,string name,Vector3 offset,Vector3 scale,Color color,WorldVisuals.Surface surface)
                    {
                        Vector3 position=hit.point+offset;
                        // Ground-level props follow the mesh at their own footprint, not the cluster centre.
                        if(name=="Grashalm"||name=="Bodengebüsch"||name=="Verwitterter Fels"||name=="Mineralsplitter")
                        {
                            if(Physics.Raycast(new Vector3(position.x,70f,position.z),Vector3.down,out var groundHit,70f,
                                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                                groundHit.collider.GetComponent<MeshCollider>() &&
                                groundHit.collider.name.StartsWith("Geländekachel"))
                                position.y=groundHit.point.y+offset.y;
                        }
                        var obj=WorldGenerator.Primitive(shape,name,position,scale,color);
                        var collider=obj.GetComponent<Collider>();
                        collider.enabled=name=="Stamm"||name=="Verwitterter Fels"||name=="Mineralsplitter";
                        // Collision-bearing geometry must not depend on visual quality.
                        if(name=="Stamm" && collider is CapsuleCollider trunk)
                            trunk.radius=.38f;
                        if((name=="Verwitterter Fels"||name=="Mineralsplitter") && collider is BoxCollider box)
                            box.size=new Vector3(.65f,.85f,.65f);
                        obj.transform.SetParent(root,true);
                        var renderer=obj.GetComponent<Renderer>();
                        if(name=="Grashalm"||name=="Bodengebüsch"||name=="Ast"||
                           (WorldRenderRange.LegacyMode && name=="Mineralsplitter"))
                            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                        if(name=="Grashalm"||name=="Ast")
                            renderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
                        if(name=="Mineralsplitter")obj.GetComponent<MeshFilter>().sharedMesh=WorldGenerator.CrystalMesh();
                        else if(name=="Laubgruppe"||name=="Gipfellaub"||name=="Bodengebüsch")obj.GetComponent<MeshFilter>().sharedMesh=LandscapeMesh(true);
                        else if(name=="Verwitterter Fels")obj.GetComponent<MeshFilter>().sharedMesh=LandscapeMesh(false);
                        WorldVisuals.ApplySurface(renderer,surface);
                    }
                    if(tree)
                    {
                        Color foliage=Color.Lerp(new Color(.19f,.30f,.17f),new Color(.36f,.45f,.24f),(float)sampleRandom.NextDouble());
                        Color bark=new Color(.25f,.19f,.13f);
                        Part(PrimitiveType.Cylinder,"Stamm",Vector3.up*size,new Vector3(.35f,size,.35f),bark,WorldVisuals.Surface.Wood);
                        bool coastal=region==0;
                        float crownVariation=.8f+(float)sampleRandom.NextDouble()*.4f;
                        foliage=Color.Lerp(foliage,new Color(.48f,.49f,.25f),localHabitat*.3f);
                        int branches=WorldRenderRange.LegacyMode?3:6;
                        for(int branch=0;branch<branches;branch++)
                        {
                            float angle=(WorldRenderRange.LegacyMode?branch*2:branch)*2.399963f+i;
                            float level=(WorldRenderRange.LegacyMode?branch*2:branch)/6f;
                            Vector3 direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                            float spread=size*crownVariation*(coastal ? .65f : .85f)*(1f-level*.55f);
                            Vector3 start=Vector3.up*size*(.85f+level*.85f);
                            Vector3 end=start+direction*spread+Vector3.up*size*.48f;
                            Vector3 axis=end-start;
                            Part(PrimitiveType.Cylinder,"Ast",(start+end)*.5f,new Vector3(.12f,axis.magnitude*.5f,.12f),bark,WorldVisuals.Surface.Wood);
                            root.GetChild(root.childCount-1).rotation=Quaternion.FromToRotation(Vector3.up,axis);
                            Part(PrimitiveType.Sphere,"Laubgruppe",end,new Vector3(spread*1.35f,size*(coastal ? .48f : .72f),spread*1.15f),foliage*(.85f+level*.15f),WorldVisuals.Surface.Soil);
                        }
                        Part(PrimitiveType.Sphere,"Gipfellaub",Vector3.up*size*2.1f,new Vector3(size*.85f,size*.75f,size*.8f),foliage,WorldVisuals.Surface.Soil);
                    }
                    else if(region==1)
                    {
                        const int shards=4;
                        for(int shard=0;shard<shards;shard++)
                        {
                            float angle=shard*2.399963f+i;
                            float factor=shard==0?1f:.35f+localHabitat*.3f;
                            float radius=shard==0?0f:size*.38f;
                            Vector3 offset=new Vector3(Mathf.Cos(angle)*radius,size*.65f*factor,Mathf.Sin(angle)*radius);
                            Color mineral=Color.Lerp(Palette[region]*.75f,Palette[region],factor);
                            Part(PrimitiveType.Cube,"Mineralsplitter",offset,new Vector3(size*.6f,size*1.6f,size*.6f)*factor,mineral,WorldVisuals.Surface.Crystal);
                            root.GetChild(root.childCount-1).rotation=Quaternion.FromToRotation(Vector3.up,hit.normal)*
                                Quaternion.Euler(shard==0?5f:22f,angle*Mathf.Rad2Deg,shard==0?0f:12f);
                        }
                    }
                    else
                    {
                        const int pieces=4;
                        for(int rock=0;rock<pieces;rock++)
                        {
                            float angle=rock*2.399963f+i;
                            float factor=rock==0?1f:.28f+(float)sampleRandom.NextDouble()*.35f;
                            Vector3 offset=new Vector3(Mathf.Cos(angle)*size*.55f*rock,size*.23f*factor,Mathf.Sin(angle)*size*.55f*rock);
                            Color stone=Color.Lerp(Palette[region]*.42f,Palette[region]*.68f,(float)sampleRandom.NextDouble());
                            Part(PrimitiveType.Cube,"Verwitterter Fels",offset,new Vector3(size*1.35f*factor,size*.85f*factor,size*factor),stone,WorldVisuals.Surface.Soil);
                            var piece=root.GetChild(root.childCount-1);
                            piece.GetComponent<MeshFilter>().sharedMesh=LandscapeMesh(false);
                            piece.rotation=Quaternion.FromToRotation(Vector3.up,hit.normal)*Quaternion.Euler(12f+rock*9f,angle*Mathf.Rad2Deg,rock*13f);
                        }
                    }
                    // Low vegetation shares the existing cluster visibility budget.
                    if(region==0||region==3)
                    {
                        int blades=WorldRenderRange.LegacyMode?4:Mathf.Clamp(Mathf.RoundToInt(5f+localHabitat*12f*slopeSuitability),5,16);
                        for(int blade=0;blade<blades;blade++)
                        {
                            float angle=blade*2.399963f+i;
                            float radius=.25f+blade*.18f+(float)sampleRandom.NextDouble()*.35f;
                            Vector3 offset=new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
                            float height=.18f+.52f*(float)sampleRandom.NextDouble();
                            Part(PrimitiveType.Cube,"Grashalm",offset+Vector3.up*height*.5f,new Vector3(.055f,height,.12f),Color.Lerp(region==0?new Color(.30f,.35f,.17f):new Color(.16f,.29f,.12f),region==0?new Color(.54f,.56f,.29f):new Color(.37f,.49f,.22f),(float)sampleRandom.NextDouble()),WorldVisuals.Surface.Soil);
                            var grass=root.GetChild(root.childCount-1);
                            grass.GetComponent<MeshFilter>().sharedMesh=GrassMesh();
                            grass.rotation=Quaternion.FromToRotation(Vector3.up,hit.normal)*Quaternion.Euler(8f+blade*3f,angle*Mathf.Rad2Deg,12f);
                        }
                        if(!WorldRenderRange.LegacyMode && localHabitat>.42f && slopeSuitability>.35f)
                        {
                            for(int leaf=0;leaf<5;leaf++)
                            {
                                float angle=leaf*2.399963f+i;
                                float spread=leaf==0?0f:.34f;
                                float height=leaf==0?.48f:.27f;
                                Vector3 offset=new Vector3(.9f+Mathf.Cos(angle)*spread,height,.6f+Mathf.Sin(angle)*spread);
                                Color green=Color.Lerp(new Color(.16f,.26f,.12f),new Color(.38f,.46f,.23f),leaf/4f);
                                Part(PrimitiveType.Sphere,"Bodengebüsch",offset,new Vector3(.62f,.48f,.57f),green,WorldVisuals.Surface.Soil);
                                root.GetChild(root.childCount-1).rotation=Quaternion.Euler(12f,angle*Mathf.Rad2Deg,18f);
                            }
                        }
                    }
                }
                if(root.childCount==0)UnityEngine.Object.Destroy(root.gameObject);
                else
                {
                    // Avoid duplicating procedural meshes in memory for distant scenery.
                    WorldRenderRange.Instance?.Register(root,WorldRenderRange.LegacyMode?230f:480f);
                }
            }
        }

        private float DistanceToRoute(Vector2 q, Route route)
        {
            Vector2 offset = q - route.Start;
            float t = Mathf.Clamp01(Vector2.Dot(offset, route.Delta) * route.InverseSquaredLength);
            return (offset - route.Delta * t).magnitude;
        }
        private static readonly float[] ReliefHeights = { 7f,25f,11f,17f,15f };
        private float Relief(float x,float z,out Color color,out int c)
        {
            Vector2 p = new Vector2(x,z);
            var nearest = Places[0];
            float closestSquared = float.PositiveInfinity;
            foreach (var place in Places)
            {
                float xDistance = x - place.Site.Position.x;
                float zDistance = z - place.Site.Position.z;
                float squared = xDistance * xDistance + zDistance * zDistance;
                if (squared < closestSquared) { closestSquared = squared; nearest = place; }
            }
            float distance = Mathf.Sqrt(closestSquared);
            c = nearest.Site.Chapter-1;
            color = Color.Lerp(new Color(.22f,.25f,.26f),Palette[c],.36f);
            // Blend elevation amplitudes across regional boundaries without moving mission sites.
            float weightedHeight=0f,totalWeight=0f;
            float w0=0f,w1=0f,w2=0f,w3=0f,w4=0f;
            foreach(var place in Places)
            {
                float dx=x-place.Site.Position.x,dz=z-place.Site.Position.z;
                float squared=dx*dx+dz*dz;
                if(squared>=(distance+120f)*(distance+120f))continue;
                float delta=Mathf.Sqrt(squared)-distance;
                float weight=1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01(delta/120f));
                weightedHeight+=ReliefHeights[place.Site.Chapter-1]*weight;
                switch(place.Site.Chapter-1)
                {
                    case 0:w0+=weight;break;
                    case 1:w1+=weight;break;
                    case 2:w2+=weight;break;
                    case 3:w3+=weight;break;
                    case 4:w4+=weight;break;
                }
                totalWeight+=weight;
            }
            float amplitude=totalWeight>0f?weightedHeight/totalWeight:ReliefHeights[c];
            if(totalWeight>0f)
            {
                Color weightedColor=Color.black;
                if(w0>0f)weightedColor+=RegionalGroundColor(0,x,z)*w0;
                if(w1>0f)weightedColor+=RegionalGroundColor(1,x,z)*w1;
                if(w2>0f)weightedColor+=RegionalGroundColor(2,x,z)*w2;
                if(w3>0f)weightedColor+=RegionalGroundColor(3,x,z)*w3;
                if(w4>0f)weightedColor+=RegionalGroundColor(4,x,z)*w4;
                color=Color.Lerp(new Color(.22f,.25f,.26f),weightedColor/totalWeight,.36f);
            }
            // Keep mission stations, settlements, old props and all travel lanes at their existing height.
            if (distance < 66f) return 0;
            float clearance = Mathf.Clamp01((distance-66f)/32f);
            float legacyDistance = Mathf.Max(Mathf.Max(-85f-x,x-220f),Mathf.Max(-85f-z,z-220f));
            clearance = Mathf.Min(clearance,Mathf.Clamp01(legacyDistance/30f));
            float edge = Mathf.Min(Mathf.Min(x-MinX,MaxX-x),Mathf.Min(z-MinZ,MaxZ-z));
            clearance = Mathf.Min(clearance,Mathf.Clamp01(edge/24f));
            foreach(var town in Settlements)
                clearance=Mathf.Min(clearance,Mathf.Clamp01((Vector2.Distance(p,new Vector2(town.Center.x,town.Center.z))-42f)/28f));
            if (clearance <= 0f) return 0f;
            foreach (var route in Routes)
            {
                if (p.x < route.Minimum.x - 60f || p.x > route.Maximum.x + 60f ||
                    p.y < route.Minimum.y - 60f || p.y > route.Maximum.y + 60f) continue;
                clearance = Mathf.Min(clearance, Mathf.Clamp01((DistanceToRoute(p, route) - 26f) / 34f));
                if (clearance <= 0f) return 0f;
            }
            return Mathf.SmoothStep(0f, 1f, clearance) * ValleyRelief(x, z, amplitude);
        }

        private static float ValleyRelief(float x, float z, float amplitude)
        {
            // Oblique, meandering drainage divides. The signed cross-section gives
            // each valley a long approach on one bank and a rock scarp on the other.
            float along = .8f * z + .6f * x;
            float across = .8f * x - .6f * z;
            float bend = 56f * Mathf.Sin(along / 147f) + 22f * Mathf.Sin(along / 69f);
            float warp = Mathf.PerlinNoise(x * .0024f + 32f, z * .0024f + 17f);
            float phase = (across - bend + 110f * (warp - .5f)) / 420f;
            float bank = Mathf.Sin(phase * Mathf.PI);
            float distance = Mathf.Abs(bank);
            float floor = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .94f, distance));
            float weathering = Mathf.PerlinNoise(x * .009f + 61f, z * .009f + 42f);
            float rockLine = .55f + .18f * weathering;
            float cliff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rockLine, rockLine + .09f, bank));
            float massif = Mathf.PerlinNoise(x * .0035f + 14f, z * .0035f + 53f);
            float highland = Mathf.InverseLerp(7f, 25f, amplitude);
            float foothill = floor * (.62f + .54f * massif + .18f * weathering);
            float rockFace = cliff * (.38f + .66f * highland);
            return amplitude * (.025f + foothill + rockFace);
        }
        // World-space regional patterns are blended with the same weights as relief.
        // No hard material boundary or per-tile random seed is introduced.
        private static Color RegionalGroundColor(int region,float x,float z)
        {
            Color baseColor=Palette[region];
            float broad=Mathf.PerlinNoise(x*.018f+region*19f+101f,z*.018f+43f);
            float grain=Mathf.PerlinNoise(x*.055f+region*23f+67f,z*.055f+91f);
            float pattern;
            Color accent;
            switch(region)
            {
                case 0:
                    pattern=1f-Mathf.Abs(Mathf.Sin(z*.045f+broad*4f));
                    accent=new Color(.42f,.43f,.35f);break;
                case 1:
                    pattern=1f-Mathf.Abs(Mathf.Sin((x+z)*.065f+broad*5f));
                    accent=new Color(.66f,.45f,.82f);break;
                case 2:
                    pattern=grain;accent=new Color(.46f,.28f,.16f);break;
                case 3:
                    pattern=broad;accent=new Color(.25f,.39f,.27f);break;
                default:
                    pattern=1f-Mathf.Abs(Mathf.Sin((x-z)*.045f+broad*4f));
                    accent=new Color(.41f,.34f,.45f);break;
            }
            return Color.Lerp(baseColor,accent,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.48f,.9f,pattern))*.65f);
        }

        private sealed class ReliefTile
        {
            internal Mesh Mesh;
            internal Material[] Materials;
        }

        private sealed class ReliefAssets
        {
            internal readonly List<ReliefTile> Tiles = new List<ReliefTile>();
            internal readonly Material[] Materials = new Material[5];
            internal readonly Texture2D[] GroundTextures = new Texture2D[5];
            internal readonly Texture2D[] GroundNormals = new Texture2D[5];
            internal Texture2D Map;
        }

        private static ReliefAssets cachedRelief;
        internal static int ReliefBuildCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRelief()
        {
            ReliefBuildCount = 0;
            if(landscapeRock)UnityEngine.Object.Destroy(landscapeRock);
            if(landscapeCrown)UnityEngine.Object.Destroy(landscapeCrown);
            if(landscapeGrass)UnityEngine.Object.Destroy(landscapeGrass);
            landscapeGrass=null;landscapeRock=null;landscapeCrown=null;
            if (cachedRelief == null) return;
            foreach (ReliefTile tile in cachedRelief.Tiles)
                if (tile.Mesh) UnityEngine.Object.Destroy(tile.Mesh);
            foreach (Material material in cachedRelief.Materials)
                if (material) UnityEngine.Object.Destroy(material);
            foreach (Texture2D texture in cachedRelief.GroundTextures)
                if (texture) UnityEngine.Object.Destroy(texture);
            foreach(Texture2D normal in cachedRelief.GroundNormals)if(normal)UnityEngine.Object.Destroy(normal);
            if (cachedRelief.Map) UnityEngine.Object.Destroy(cachedRelief.Map);
            cachedRelief = null;
        }

        private void BuildRelief(Transform parent)
        {
            // The authored terrain is immutable during play. Reuse its meshes and textures on scene reload.
            if (cachedRelief == null)
            {
                cachedRelief = CreateReliefAssets();
                ReliefBuildCount++;
            }
            MapTexture = cachedRelief.Map;
            var root = new GameObject("Begehbares Gelände").transform;
            root.SetParent(parent, false);
            foreach (ReliefTile tile in cachedRelief.Tiles)
            {
                var chunk = new GameObject(tile.Mesh.name);
                chunk.transform.SetParent(root, false);
                chunk.AddComponent<MeshFilter>().sharedMesh = tile.Mesh;
                chunk.AddComponent<MeshRenderer>().sharedMaterials = tile.Materials;
                chunk.AddComponent<MeshCollider>().sharedMesh = tile.Mesh;
                WorldRenderRange.Instance?.Register(chunk.transform);
            }
        }

        private ReliefAssets CreateReliefAssets()
        {
            int columns = WorldRenderRange.LegacyMode?160:320;
            int rows = WorldRenderRange.LegacyMode?120:240;
            int tileSize = WorldRenderRange.LegacyMode?40:80;
            float grid = WorldRenderRange.LegacyMode?15f:7.5f;
            int width = columns + 1;
            var vertices = new Vector3[width * (rows + 1)];
            var colors = new Color[vertices.Length];
            var normals = new Vector3[vertices.Length];
                        var mapPixels = new Color[vertices.Length];
            for (int z = 0; z <= rows; z++)
            for (int x = 0; x <= columns; x++)
            {
                int index = z * width + x;
                float wx = MinX + x * grid;
                float wz = MinZ + z * grid;
                float height = Relief(wx, wz, out Color color, out _);
                vertices[index] = new Vector3(wx, .5f + height, wz);
                // Continuous macro-scale erosion and vegetation tint, independent of tile boundaries.
                float macro = Mathf.PerlinNoise(wx*.021f+71f,wz*.021f+39f);
                float fine = Mathf.PerlinNoise(wx*.047f+13f,wz*.047f+83f);
                float exposed = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(2f,18f,height));
                Color soil = color * Mathf.Lerp(.83f,1.17f,macro);
                Color stone = Color.Lerp(color,new Color(.37f,.35f,.32f),.32f);
                colors[index] = Color.Lerp(soil,stone,exposed*Mathf.SmoothStep(0f,1f,fine)*.55f);
                colors[index].a = 1f;
                                float contour = height > .5f && height % 4f < .7f ? .82f : 1f;
                mapPixels[index] = Color.Lerp(color * .72f, color * 1.35f, Mathf.Clamp01(height / 22f)) * contour;
                mapPixels[index].a = 1f;
            }

            // Accumulate the same two triangles per cell as the original mesh, across tile boundaries.
            for (int z = 0; z < rows; z++)
            for (int x = 0; x < columns; x++)
            {
                int a = z * width + x, b = a + 1, c = a + width, d = c + 1;
                Vector3 first = Vector3.Cross(vertices[c] - vertices[a], vertices[b] - vertices[a]);
                Vector3 second = Vector3.Cross(vertices[c] - vertices[b], vertices[d] - vertices[b]);
                normals[a] += first;
                normals[b] += first + second;
                normals[c] += first + second;
                normals[d] += second;
            }
            for (int i = 0; i < normals.Length; i++)
            {
                normals[i].Normalize();
                // Exposed slopes reveal underlying rock without changing collision geometry.
                float slope=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.98f,.76f,normals[i].y));
                float elevation=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1f,5f,vertices[i].y-.5f));
                Color rock=Color.Lerp(colors[i],new Color(.34f,.32f,.30f),.65f);
                colors[i]=Color.Lerp(colors[i],rock,slope*elevation);
                colors[i].a=1f;
            }
            // Cartographic hillshade uses the actual terrain normals, not invented elevation.
            Vector3 mapLight=new Vector3(-.65f,.8f,.55f).normalized;
            for(int i=0;i<mapPixels.Length;i++)
            {
                float shade=Mathf.Lerp(.62f,1.22f,Mathf.Clamp01(Vector3.Dot(normals[i],mapLight)*.5f+.5f));
                Color baseColor=mapPixels[i];
                Color ink=Color.Lerp(baseColor,new Color(.10f,.19f,.22f),.18f);
                mapPixels[i]=new Color(Mathf.Clamp01(ink.r*shade),Mathf.Clamp01(ink.g*shade),Mathf.Clamp01(ink.b*shade),1f);
            }


            var assets = new ReliefAssets();
            assets.Map = new Texture2D(width, rows + 1, TextureFormat.RGBA32, false)
            {
                name = "Topografie Sektor 09", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            assets.Map.SetPixels(mapPixels);
            assets.Map.Apply(false, true);

            // A continuous world-space base map removes material seams at region borders.
            var ground = new Texture2D(width, rows + 1, TextureFormat.RGBA32, true)
            {
                name = "Kontinuierliche Landschaftsfarben", wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            ground.SetPixels(colors);
            ground.Apply(true, true);
            assets.GroundTextures[0] = ground;
            int detailSize = WorldRenderRange.LegacyMode ? 128 : 256;
            var detail = new Texture2D(detailSize, detailSize, TextureFormat.RGBA32, true)
            {
                name = "Nahtlose Bodendetails", wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear, anisoLevel = WorldRenderRange.LegacyMode ? 1 : 4
            };
            var detailPixels = new Color[detailSize * detailSize];
            for (int y = 0; y < detailSize; y++)
            for (int x = 0; x < detailSize; x++)
            {
                float u = (float)x / detailSize, v = (float)y / detailSize;
                float grain = .5f + (GroundNoise(u,v,32f,17f)-.5f)*.35f
                    + (GroundNoise(u,v,76f,36f)-.5f)*.15f;
                detailPixels[y*detailSize+x] = new Color(grain,grain,grain,1f);
            }
            detail.SetPixels(detailPixels);
            detail.Apply(true,true);
            assets.GroundTextures[1] = detail;
            if (!WorldRenderRange.LegacyMode) assets.GroundNormals[0] = GroundNormal(0);
            Shader fallback = WorldGenerator.PrimitiveMaterial ? null : Shader.Find("Standard");
            for (int region = 0; region < 1; region++)
            {
                Material material = WorldGenerator.PrimitiveMaterial ? new Material(WorldGenerator.PrimitiveMaterial) :
                    fallback ? new Material(fallback) : null;
                if (!material) continue;
                assets.Materials[region] = material;
                material.color = Color.white;
                material.mainTexture = ground;
                if (material.HasProperty("_DetailAlbedoMap") && material.HasProperty("_UVSec"))
                {
                    material.SetTexture("_DetailAlbedoMap",detail);
                    material.SetFloat("_UVSec",1f);
                    material.EnableKeyword("_DETAIL_MULX2");
                    if (assets.GroundNormals[0] && material.HasProperty("_DetailNormalMap"))
                    {
                        material.SetTexture("_DetailNormalMap",assets.GroundNormals[0]);
                        material.EnableKeyword("_NORMALMAP");
                        if (material.HasProperty("_DetailNormalMapScale")) material.SetFloat("_DetailNormalMapScale",.65f);
                    }
                }
                if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness",.08f);
            }

            for (int z = 0; z < rows; z += tileSize)
            for (int x = 0; x < columns; x += tileSize)
                assets.Tiles.Add(CreateTile(x, z, tileSize, width, vertices, normals, colors, assets.Materials[0], rows + 1));
            return assets;
        }

        private static ReliefTile CreateTile(int startX, int startZ, int size, int gridWidth,
            Vector3[] baseVertices, Vector3[] baseNormals, Color[] baseColors, Material groundMaterial, int gridHeight)
        {
            int side = size + 1;
            var vertices = new Vector3[side * side];
            var normals = new Vector3[vertices.Length];
            var colors = new Color[vertices.Length];
            var uv = new Vector2[vertices.Length];
            var triangles = new List<int>(size * size * 6);

            for (int z = 0; z <= size; z++)
            for (int x = 0; x <= size; x++)
            {
                int source = (startZ + z) * gridWidth + startX + x;
                int index = z * side + x;
                Vector3 vertex = vertices[index] = baseVertices[source];
                normals[index] = baseNormals[source];
                colors[index] = baseColors[source];
                uv[index] = new Vector2(vertex.x / 18f, vertex.z / 18f);
                if (x == size || z == size) continue;
                var region = triangles;
                int a = index, b = a + 1, c = a + side, d = c + 1;
                region.Add(a); region.Add(c); region.Add(b);
                region.Add(b); region.Add(c); region.Add(d);
            }

            var mesh = new Mesh { name = $"Geländekachel {startX / size}:{startZ / size}" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.colors = colors;
            mesh.uv2 = uv;
            var worldUV = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
                worldUV[i] = new Vector2((Mathf.InverseLerp(MinX,MaxX,vertices[i].x)*(gridWidth-1)+.5f)/gridWidth,
                    (Mathf.InverseLerp(MinZ,MaxZ,vertices[i].z)*(gridHeight-1)+.5f)/gridHeight);
            mesh.uv = worldUV;
            mesh.subMeshCount = 1;
            mesh.SetTriangles(triangles, 0, false);
            // Ground normal maps require a consistent tangent basis across tile boundaries.
            var tangents = new Vector4[normals.Length];
            for (int i = 0; i < normals.Length; i++)
            {
                Vector3 tangent = Vector3.ProjectOnPlane(Vector3.right, normals[i]).normalized;
                if (tangent.sqrMagnitude < .001f) tangent = Vector3.Cross(normals[i], Vector3.forward).normalized;
                tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, -1f);
            }
            mesh.tangents = tangents;
            mesh.RecalculateBounds();
            return new ReliefTile { Mesh = mesh, Materials = new[] { groundMaterial } };
        }

        // Periodic noise avoids visible seams where the ground texture repeats.
        private static float GroundNoise(float u,float v,float frequency,float seed)
        {
            float x=u*frequency,y=v*frequency;
            float a=Mathf.Lerp(Mathf.PerlinNoise(seed+x,seed+y),Mathf.PerlinNoise(seed+x-frequency,seed+y),u);
            float b=Mathf.Lerp(Mathf.PerlinNoise(seed+x,seed+y-frequency),Mathf.PerlinNoise(seed+x-frequency,seed+y-frequency),u);
            return Mathf.Lerp(a,b,v);
        }

        private static Texture2D GroundNormal(int region)
        {
            const int size=256;
            var heights=new float[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(float)x/size,v=(float)y/size,seed=17f+region*31f;
                heights[y*size+x]=GroundNoise(u,v,32f,seed)*.5f+GroundNoise(u,v,12f,seed+41f)*.35f+GroundNoise(u,v,76f,seed+19f)*.15f;
            }
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float dx=heights[y*size+(x+1)%size]-heights[y*size+(x+size-1)%size];
                float dy=heights[((y+1)%size)*size+x]-heights[((y+size-1)%size)*size+x];
                Vector3 n=new Vector3(-dx*2f,-dy*2f,1f).normalized;
                pixels[y*size+x]=new Color(n.x*.5f+.5f,n.y*.5f+.5f,n.z*.5f+.5f,1f);
            }
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true,true){name="Geländenormalen "+region,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};
            tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
        }

        private static Texture2D GroundTexture(int region)
        {
            int size=WorldRenderRange.LegacyMode?128:256;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true){name="Bodentextur Region "+(region+1),wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=WorldRenderRange.LegacyMode?1:4};
            Color[] baseColors={new Color(.23f,.29f,.28f),new Color(.30f,.23f,.38f),new Color(.31f,.26f,.21f),new Color(.35f,.40f,.38f),new Color(.20f,.19f,.24f)};
            var data=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float u=(float)x/size,v=(float)y/size,seed=17f+region*31f;
                float grain=GroundNoise(u,v,32f,seed);
                float broad=GroundNoise(u,v,4f,seed+7f);
                float detail=GroundNoise(u,v,76f,seed+19f);
                float medium=GroundNoise(u,v,12f,seed+41f);
                Color c=baseColors[region]*(.62f+grain*.25f+broad*.34f+detail*.18f+medium*.17f);
                float tau=2f*Mathf.PI;
                if(region==0 && Mathf.Abs(Mathf.Sin(tau*(v*5f+broad*.8f)))<.16f)c=Color.Lerp(c,new Color(.42f,.43f,.35f),.32f);
                if(region==1 && Mathf.Abs(Mathf.Sin(tau*(u*3f+v*2f+broad*.8f)))<.12f)c=Color.Lerp(c,new Color(.66f,.45f,.82f),.42f);
                if(region==2 && grain>.68f)c=Color.Lerp(c,new Color(.46f,.28f,.16f),.45f);
                if(region==3 && broad>.56f)c=Color.Lerp(c,new Color(.25f,.39f,.27f),Mathf.Clamp01((broad-.56f)*3f));
                if(region==4 && Mathf.Abs(Mathf.Sin(tau*(u*4f-v*3f+medium*.6f)))<.10f)c=Color.Lerp(c,new Color(.41f,.34f,.45f),.30f);
                float gravel=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.62f,.84f,grain));
                c=Color.Lerp(c,baseColors[region]*1.35f,gravel*.28f);
                float erosion=Mathf.Abs(Mathf.Sin(tau*(u*2f+v*3f+broad*.65f)));
                c*=Mathf.Lerp(.84f,1f,Mathf.SmoothStep(0f,1f,erosion));
                c.a=1;data[y*size+x]=c;
            }
            tex.SetPixels(data);tex.Apply(true,true);return tex;
        }
        private void BuildSilhouette(Transform parent,Place p)
        {
            var root=new GameObject("Ortskulisse – "+p.Site.Name).transform;
            root.SetParent(parent,false);
            // Keep the existing objective footprints free. The silhouettes are scenery,
            // not traversal obstacles; physical mission buildings remain unchanged.
            Vector3 center=Vector3.zero;
            bool found=false;
            for(int i=0;i<16;i++)
            {
                float angle=-Mathf.PI/2f+i*Mathf.PI/8f;
                Vector3 candidate=p.Site.Position+new Vector3(Mathf.Cos(angle)*43f,0,Mathf.Sin(angle)*43f);
                if(candidate.x<MinX+20||candidate.x>MaxX-20||candidate.z<MinZ+20||candidate.z>MaxZ-20)continue;
                if(Places.Any(other=>other!=p&&Vector3.Distance(candidate,other.Site.Position)<40f))continue;
                if(Settlements.Any(t=>Vector3.Distance(candidate,t.Center)<42f))continue;
                var q=new Vector2(candidate.x,candidate.z);
                if(Routes.Any(r=>DistanceToRoute(q,r)<19f))continue;
                center=candidate;
                center.y=.49f+Relief(center.x,center.z,out _,out _);
                found=true;break;
            }
            // Dense story areas already have physical landmarks; do not overlay them.
            if(!found){UnityEngine.Object.Destroy(root.gameObject);return;}
            Color tint=Palette[p.Site.Chapter-1];
            void Part(PrimitiveType shape,string name,float x,float y,float z,float w,float h,float depth,float shade=1f,float roll=0f)
            {
                var obj=WorldGenerator.Primitive(shape,name,center+new Vector3(x,y,z),new Vector3(w,h,depth),tint*shade);
                obj.transform.rotation=Quaternion.Euler(0,0,roll);
                if(name=="Resonanzsplitter")obj.GetComponent<MeshFilter>().sharedMesh=WorldGenerator.CrystalMesh();
                WorldVisuals.ApplySurface(obj.GetComponent<Renderer>(),name=="Resonanzsplitter"?WorldVisuals.Surface.Crystal:
                    name=="Pflanzenkrone"?WorldVisuals.Surface.Soil:WorldVisuals.Surface.Metal);
                obj.GetComponent<Collider>().enabled=false;
                obj.transform.SetParent(root,true);
            }
            switch(p.Style)
            {
                case "Wreck":
                    Part(PrimitiveType.Cube,"Rumpfbruch",-9,3,0,16,4,5,.65f,18);
                    Part(PrimitiveType.Cube,"Tragfläche",8,5,0,12,1,7,.9f,-23);break;
                case "Pump":
                    for(int i=0;i<3;i++)Part(PrimitiveType.Cylinder,"Drucktank",-10+i*10,3,0,5,3,5,.65f+i*.12f);
                    Part(PrimitiveType.Cube,"Sammelleitung",0,6,0,26,1,1);break;
                case "Bunker":
                    Part(PrimitiveType.Cube,"Schutzbau",0,2,0,24,4,7,.55f);
                    Part(PrimitiveType.Cube,"Funkmast",10,8,0,1,12,1,1.3f);break;
                case "Market":
                    for(int i=0;i<4;i++){Part(PrimitiveType.Cube,"Standrahmen",-12+i*8,2,0,1,4,1,.65f);Part(PrimitiveType.Cube,"Sonnensegel",-12+i*8,4,0,6,.35f,6,1.1f,8);}
                    break;
                case "Tower":
                    Part(PrimitiveType.Cube,"Turmschaft",0,10,0,4,20,4,.65f);
                    Part(PrimitiveType.Cylinder,"Signalring",0,20,0,8,.35f,8,1.4f);
                    Part(PrimitiveType.Cube,"Antennenspitze",0,24,0,.4f,7,.4f);break;
                case "Dock":
                    for(int i=0;i<5;i++)Part(PrimitiveType.Cylinder,"Dalbe",-14+i*7,2,0,1,2,1,.6f);
                    Part(PrimitiveType.Cube,"Fährsteg",0,4,0,29,.6f,3);break;
                case "Gate":
                    Part(PrimitiveType.Cube,"Torpfosten",-11,6,0,3,12,3,.65f);
                    Part(PrimitiveType.Cube,"Torpfosten",11,6,0,3,12,3,.65f);
                    Part(PrimitiveType.Cube,"Querträger",0,12,0,25,2,3);break;
                case "Crystal":
                    for(int i=0;i<6;i++)Part(PrimitiveType.Cube,"Resonanzsplitter",-15+i*6,4+i%3,0,2,8+i%3*3,2,.8f+i*.11f,(i-2)*13);
                    break;
                case "Lab":
                    for(int i=0;i<3;i++){Part(PrimitiveType.Cube,"Messkabine",-10+i*10,2,0,7,4,5,.65f);Part(PrimitiveType.Cube,"Sichtfenster",-10+i*10,3,2.7f,5,1.2f,.15f,1.45f);}
                    break;
                case "Bridge":
                    for(int i=0;i<3;i++)Part(PrimitiveType.Cube,"Träger",-12+i*12,8,0,2,16,2,.65f);
                    Part(PrimitiveType.Cube,"Lasttraverse",0,16,0,30,1,4,1.2f);break;
                case "Factory":
                    for(int i=0;i<3;i++){Part(PrimitiveType.Cylinder,"Kessel",-10+i*10,4,0,7,4,7,.65f);Part(PrimitiveType.Cylinder,"Schornstein",-10+i*10,11,0,1.5f,5,1.5f);}
                    break;
                case "Rail":
                    for(int i=0;i<4;i++)Part(PrimitiveType.Cube,"Frachtwagen",-12+i*8,2,0,7,3,4,.7f+i*.1f);
                    Part(PrimitiveType.Cube,"Gleis",0,.1f,2,34,.15f,.35f);break;
                case "Garden":
                    for(int i=0;i<4;i++){Part(PrimitiveType.Cube,"Hochbeet",-12+i*8,.5f,0,6,1,5,.65f);Part(PrimitiveType.Sphere,"Pflanzenkrone",-12+i*8,3,0,4,4,4,1.2f);}
                    break;
                default:
                    for(int i=0;i<5;i++)Part(PrimitiveType.Cube,"Abschirmrippe",-14+i*7,6,0,2,12+i%2*4,5,.55f+i*.1f);
                    Part(PrimitiveType.Cylinder,"Netzknoten",0,13,0,5,1,5,1.4f);break;
            }
            WorldRenderRange.Instance?.Register(root);
        }
    }
}