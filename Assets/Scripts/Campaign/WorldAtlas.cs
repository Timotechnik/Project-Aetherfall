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
            BuildWorldBoundary(parent);
            Physics.SyncTransforms();
        }
        private static void BuildWorldBoundary(Transform parent)
        {
            parent.gameObject.AddComponent<WorldBoundaryReturn>();
        }

        private static Material rockMaterial;
        private static Mesh landscapeRock;
        private static Mesh LandscapeRock()
        {
            Mesh cached=landscapeRock;
            if(cached)return cached;
            const int sides=9,rings=5;
            var vertices=new List<Vector3>();
            var uv=new List<Vector2>();
            var indices=new List<int>();
            for(int j=0;j<=rings;j++)
            {
                float v=(float)j/rings,latitude=Mathf.PI*v;
                for(int i=0;i<=sides;i++)
                {
                    float u=(float)i/sides,angle=(float)(i%sides)/sides*Mathf.PI*2f;
                    float variation=1f+(Mathf.PerlinNoise(Mathf.Cos(angle)*2f+8f,Mathf.Sin(angle)*2f+v*5f+12f)-.5f)*.8f;
                    float radius=(j==0||j==rings)?0f:Mathf.Sin(latitude)*variation*.5f;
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
            cached=new Mesh{name="Verwitterter Landschaftsfels"};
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
            landscapeRock=cached;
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
                   Routes.Any(r=>q.x>=r.Minimum.x-45f&&q.x<=r.Maximum.x+45f&&q.y>=r.Minimum.y-45f&&q.y<=r.Maximum.y+45f&&DistanceToRoute(q,r)<45f))continue;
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
                    if(WaterLandscape.Shore(sx,sz)<10f)continue;
                    if(hit.normal.y<.72f||!hit.collider.GetComponent<MeshCollider>()||!hit.collider.name.StartsWith("Geländekachel"))continue;
                    float size=1f+(float)sampleRandom.NextDouble()*2f;
                    Relief(sx,sz,out _,out int region);
                    // Validate individual cluster samples as well as their centre.
                    var samplePosition=new Vector2(sx,sz);
                    if(Places.Any(p=>Vector2.Distance(samplePosition,new Vector2(p.Site.Position.x,p.Site.Position.z))<90f)||
                       Settlements.Any(t=>Vector2.Distance(samplePosition,new Vector2(t.Center.x,t.Center.z))<70f)||
                       Routes.Any(r=>samplePosition.x>=r.Minimum.x-45f&&samplePosition.x<=r.Maximum.x+45f&&samplePosition.y>=r.Minimum.y-45f&&samplePosition.y<=r.Maximum.y+45f&&DistanceToRoute(samplePosition,r)<45f))continue;
                    float localHabitat=Mathf.PerlinNoise(sx*.027f+117f,sz*.027f+53f);
                    float slopeSuitability=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.72f,.96f,hit.normal.y));
                    bool tree=(region==0||region==3)&&sampleRandom.NextDouble()<(.20f+habitat*.45f+localHabitat*.25f)*slopeSuitability;
                    Transform Part(PrimitiveType shape,string name,Vector3 offset,Vector3 scale,Color color,WorldVisuals.Surface surface)
                    {
                        Vector3 position=hit.point+offset;
                        // Ground-level props follow the mesh at their own footprint, not the cluster centre.
                        if(name=="Verwitterter Fels"||name=="Mineralsplitter")
                        {
                            if(Physics.Raycast(new Vector3(position.x,70f,position.z),Vector3.down,out var groundHit,70f,
                                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) &&
                                groundHit.collider.GetComponent<MeshCollider>() &&
                                groundHit.collider.name.StartsWith("Geländekachel"))
                                position.y=groundHit.point.y+offset.y;
                            else return null;
                            if(WaterLandscape.Shore(position.x,position.z)<10f)return null;
                            if(groundHit.normal.y<.72f)return null;
                            var footprint=new Vector2(position.x,position.z);
                            // The irregular rock mesh can extend beyond the nominal unit cube.
                            float radius=.7f*scale.magnitude;
                            if(Places.Any(p=>Vector2.Distance(footprint,new Vector2(p.Site.Position.x,p.Site.Position.z))<90f+radius)||
                               Settlements.Any(t=>Vector2.Distance(footprint,new Vector2(t.Center.x,t.Center.z))<70f+radius)||
                               Routes.Any(route=>footprint.x>=route.Minimum.x-45f-radius && footprint.x<=route.Maximum.x+45f+radius && footprint.y>=route.Minimum.y-45f-radius && footprint.y<=route.Maximum.y+45f+radius && DistanceToRoute(footprint,route)<45f+radius))return null;
                        }
                        var obj=WorldGenerator.Primitive(shape,name,position,scale,color);
                        var collider=obj.GetComponent<Collider>();
                        collider.enabled=false;
                        obj.transform.SetParent(root,true);
                        var renderer=obj.GetComponent<Renderer>();
                        if(WorldRenderRange.LegacyMode && name=="Mineralsplitter")
                            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                        if(name=="Mineralsplitter")obj.GetComponent<MeshFilter>().sharedMesh=WorldGenerator.CrystalMesh();
                        else if(name=="Verwitterter Fels")
                        {
                            obj.GetComponent<MeshFilter>().sharedMesh=LandscapeRock();
                        }
                        // Static scenery uses the same surface for collision and rendering.
                        // A shared mesh avoids invisible box corners and quality-dependent obstacles.
                        var solid=obj.AddComponent<MeshCollider>();
                        solid.sharedMesh=obj.GetComponent<MeshFilter>().sharedMesh;
                        solid.convex=false;
                        if (name=="Verwitterter Fels")
                        {
                            if (!rockMaterial)
                            {
                                var shader = Resources.Load<Shader>("WeatheredRock");
                                if(shader && shader.isSupported)
                                {
                                    rockMaterial = new Material(shader);
                                    rockMaterial.SetTexture("_Grain",Resources.Load<Texture2D>("GroundDetail"));
                                }
                            }
                            if(rockMaterial) renderer.sharedMaterial = rockMaterial;
                            else WorldVisuals.ApplySurface(renderer,WorldVisuals.Surface.Rock);
                        }
                        else WorldVisuals.ApplySurface(renderer,surface);
                        return obj.transform;
                    }
                    if(tree)
                    {
                        VegetationGeometry.Tree(root, hit, size, sampleRandom.Next(8), region == 0);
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
                            var crystal=Part(PrimitiveType.Cube,"Mineralsplitter",offset,new Vector3(size*.6f,size*1.6f,size*.6f)*factor,mineral,WorldVisuals.Surface.Crystal);
                            if(!crystal)continue;
                            crystal.rotation=Quaternion.FromToRotation(Vector3.up,hit.normal)*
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
                            var piece=Part(PrimitiveType.Cube,"Verwitterter Fels",offset,new Vector3(size*1.35f*factor,size*.85f*factor,size*factor),stone,WorldVisuals.Surface.Rock);
                            if(!piece)continue;
                            float yaw=Mathf.Repeat(piece.position.x*17.31f+piece.position.z*9.73f,360f);
                            piece.rotation=Quaternion.FromToRotation(Vector3.up,hit.normal)*Quaternion.Euler(12f+rock*9f,yaw,rock*13f);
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
        private float Relief(float x,float z,out Color color,out int c) => Relief(x,z,out color,out c,out _);

        private float Relief(float x,float z,out Color color,out int c,out float coastal) => Relief(x,z,out color,out c,out coastal,out _);

        private float Relief(float x,float z,out Color color,out int c,out float coastal,out float nearestSite)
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
            nearestSite = distance;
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
            coastal = w0 / totalWeight;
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
            internal Vector2[] Meadow;
            internal int Width, Rows;
            internal float Grid;
            internal Mesh Water;
            internal Material WaterMaterial;
            internal Texture2D Map;
        }

        internal static bool MeadowSample(float x, float z, out float height, out float density)
        {
            height = density = 0f;
            var land = cachedRelief;
            if (land == null || x < MinX || z < MinZ || x >= MaxX || z >= MaxZ) return false;
            float gx = (x-MinX)/land.Grid, gz = (z-MinZ)/land.Grid;
            int ix = Mathf.Min(Mathf.FloorToInt(gx),land.Width-2);
            int iz = Mathf.Min(Mathf.FloorToInt(gz),land.Rows-1);
            float u = gx-ix, v = gz-iz;
            int a = iz*land.Width+ix, b = a+1, c = a+land.Width, d = c+1;
            // Match the exact diagonal and barycentric heights of the physics mesh.
            Vector2 point = u+v<=1f
                ? land.Meadow[a]*(1f-u-v)+land.Meadow[b]*u+land.Meadow[c]*v
                : land.Meadow[d]*(u+v-1f)+land.Meadow[b]*(1f-v)+land.Meadow[c]*(1f-u);
            height = point.x;
            density = point.y;
            return density > .08f;
        }

        private static ReliefAssets cachedRelief;
        internal static int ReliefBuildCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRelief()
        {
            ReliefBuildCount = 0;
            if(landscapeRock)UnityEngine.Object.Destroy(landscapeRock);
            landscapeRock=null;
            if(rockMaterial)UnityEngine.Object.Destroy(rockMaterial);
            rockMaterial=null;
            if (cachedRelief == null) return;
            foreach (ReliefTile tile in cachedRelief.Tiles)
                if (tile.Mesh) UnityEngine.Object.Destroy(tile.Mesh);
            foreach (Material material in cachedRelief.Materials)
                if (material) UnityEngine.Object.Destroy(material);
            foreach (Texture2D texture in cachedRelief.GroundTextures)
                if (texture) UnityEngine.Object.Destroy(texture);
            if (cachedRelief.Water) UnityEngine.Object.Destroy(cachedRelief.Water);
            if (cachedRelief.WaterMaterial) UnityEngine.Object.Destroy(cachedRelief.WaterMaterial);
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
            var water = new GameObject(cachedRelief.Water.name);
            water.transform.SetParent(parent,false);
            water.AddComponent<MeshFilter>().sharedMesh = cachedRelief.Water;
            var waterRenderer = water.AddComponent<MeshRenderer>();
            waterRenderer.sharedMaterial = cachedRelief.WaterMaterial;
            waterRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            parent.gameObject.AddComponent<MeadowRenderer>();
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

        private static void SetGroundTexture(Material material,string property,string asset)
        {
            var texture=Resources.Load<Texture2D>("GroundPBR/"+asset);
            if(!texture)throw new System.InvalidOperationException("Missing terrain PBR texture Assets/Resources/GroundPBR/"+asset+".png");
            if(!material.HasProperty(property))
                throw new System.InvalidOperationException("Missing terrain shader property "+property);
            if(texture.width!=4096 || texture.height!=4096 || texture.mipmapCount<2)
                throw new System.InvalidOperationException("Invalid 4K terrain texture or missing mipmaps: "+asset);
            material.SetTexture(property,texture);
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
            var coastal = new float[vertices.Length];
            var shore = new float[vertices.Length];
            var weights = new Color[vertices.Length];
            var developed = new float[vertices.Length];
            var mapPixels = new Color[vertices.Length];
            for (int z = 0; z <= rows; z++)
            for (int x = 0; x <= columns; x++)
            {
                int index = z * width + x;
                float wx = MinX + x * grid;
                float wz = MinZ + z * grid;
                float height = Relief(wx, wz, out Color color, out _, out coastal[index], out float nearestSite);
                // Fade meadow growth and tint around developed sites without changing relief.
                float disturbance=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(30f,62f,nearestSite));
                var groundPoint=new Vector2(wx,wz);
                foreach(var town in Settlements)
                {
                    if(disturbance>=1f)break;
                    float dx=wx-town.Center.x,dz=wz-town.Center.z;
                    float squared=dx*dx+dz*dz;
                    if(squared>=44f*44f)continue;
                    float distance=Mathf.Sqrt(squared);
                    disturbance=Mathf.Max(disturbance,1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(24f,44f,distance)));
                }
                foreach(var route in Routes)
                {
                    if(disturbance>=1f)break;
                    if(wx<route.Minimum.x-18f||wx>route.Maximum.x+18f||
                       wz<route.Minimum.y-18f||wz>route.Maximum.y+18f)continue;
                    float distance=DistanceToRoute(groundPoint,route);
                    disturbance=Mathf.Max(disturbance,1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(5f,18f,distance)));
                }
                developed[index]=disturbance;
                shore[index] = WaterLandscape.Shore(wx,wz);

                height = WaterLandscape.Bed(height+.5f,WaterLandscape.Level(wx),shore[index])-.5f;
                vertices[index] = new Vector3(wx, .5f + height, wz);
                // Continuous macro-scale erosion and vegetation tint, independent of tile boundaries.
                float macro = Mathf.PerlinNoise(wx*.021f+71f,wz*.021f+39f);
                float fine = Mathf.PerlinNoise(wx*.047f+13f,wz*.047f+83f);
                float exposed = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(2f,18f,height));
                Color soil = color * Mathf.Lerp(.83f,1.17f,macro);
                Color stone = Color.Lerp(color,new Color(.37f,.35f,.32f),.32f);
                colors[index] = Color.Lerp(soil,stone,exposed*Mathf.SmoothStep(0f,1f,fine)*.55f);
                colors[index] = Color.Lerp(colors[index],new Color(.30f,.29f,.26f),developed[index]*.55f);
                float shoreMoisture=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1f,72f,Mathf.Max(0f,shore[index])));
                float soilMoisture=Mathf.PerlinNoise(wx*.0091f+241f,wz*.0091f+53f);
                colors[index].a=Mathf.Clamp01(.08f+soilMoisture*.42f+shoreMoisture*.50f);
                float contourDistance=Mathf.Abs(Mathf.Repeat(height+2f,4f)-2f);
                float contour=height>.5f?Mathf.Lerp(.82f,1f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.15f,.85f,contourDistance))):1f;
                mapPixels[index] = Color.Lerp(color * .72f, color * 1.35f, Mathf.Clamp01(height / 22f)) * contour;
                mapPixels[index] = Color.Lerp(mapPixels[index],new Color(.42f,.39f,.33f),disturbance*.35f);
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
                Vector3 p = vertices[i];
                float moisture = Mathf.PerlinNoise(p.x * .012f + 71f, p.z * .012f + 39f);
                float stone = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.96f, .72f, normals[i].y));
                float sand = coastal[i] * (1f - Mathf.InverseLerp(2f, 10f, p.y))
                    * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.22f, .55f, 1f - moisture));
                sand = Mathf.Max(sand,1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,12f,shore[i])));
                float meadowClimate = Mathf.PerlinNoise(p.x*.0045f+113f,p.z*.0045f+29f);
                float grass = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.34f, .69f, moisture*.72f+meadowClimate*.28f));
                grass *= 1f-developed[i];
                float inland = (1f - stone) * (1f - sand);
                weights[i] = new Color(inland * (1f - grass), (1f - stone) * sand, inland * grass, stone);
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
                Color baseColor=shore[i]<0f ? Color.Lerp(new Color(.12f,.40f,.43f),new Color(.06f,.23f,.31f),Mathf.Clamp01(-shore[i]/18f)) : mapPixels[i];
                if(shore[i]<0f) shade=1f;
                else if(shore[i]<9f)
                    baseColor=Color.Lerp(new Color(.54f,.48f,.34f),baseColor,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,9f,shore[i])));
                Color ink=Color.Lerp(baseColor,new Color(.10f,.19f,.22f),.18f);
                mapPixels[i]=new Color(Mathf.Clamp01(ink.r*shade),Mathf.Clamp01(ink.g*shade),Mathf.Clamp01(ink.b*shade),1f);
            }


            var assets = new ReliefAssets { Width = width, Rows = rows, Grid = grid, Meadow = new Vector2[vertices.Length] };
            for (int i=0;i<vertices.Length;i++)
                assets.Meadow[i] = new Vector2(vertices[i].y, weights[i].b * Mathf.InverseLerp(.55f,1.3f,vertices[i].y) * Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(2f,9f,shore[i])));
            assets.Water = WaterLandscape.Build(vertices,shore,width,rows);
            assets.WaterMaterial = new Material(Resources.Load<Shader>("SurfaceWater"));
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
            var groundShader = Resources.Load<Shader>("GroundSurface");
            if (!groundShader || !groundShader.isSupported)
                throw new System.InvalidOperationException("The Aetherfall PBR ground shader is missing or unsupported.");
            var material = new Material(groundShader) { name = "Aetherfall terrain PBR", enableInstancing = true };
            material.mainTexture = ground;
            SetGroundTexture(material, "_SoilAlbedo", "soil_albedo");
            SetGroundTexture(material, "_SoilMaps", "soil_maps");
            SetGroundTexture(material, "_SandAlbedo", "sand_albedo");
            SetGroundTexture(material, "_SandMaps", "sand_maps");
            SetGroundTexture(material, "_GrassAlbedo", "grass_albedo");
            SetGroundTexture(material, "_GrassMaps", "grass_maps");
            SetGroundTexture(material, "_ForestAlbedo", "forest_albedo");
            SetGroundTexture(material, "_ForestMaps", "forest_maps");
            SetGroundTexture(material, "_MudAlbedo", "mud_albedo");
            SetGroundTexture(material, "_MudMaps", "mud_maps");
            SetGroundTexture(material, "_GravelAlbedo", "gravel_albedo");
            SetGroundTexture(material, "_GravelMaps", "gravel_maps");
            SetGroundTexture(material, "_RockAlbedo", "rock_albedo");
            SetGroundTexture(material, "_RockMaps", "rock_maps");
            assets.Materials[0] = material;

            for (int z = 0; z < rows; z += tileSize)
            for (int x = 0; x < columns; x += tileSize)
                assets.Tiles.Add(CreateTile(x, z, tileSize, width, vertices, normals, weights, assets.Materials[0], rows + 1));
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
                if(WaterLandscape.Shore(candidate.x,candidate.z)<12f)continue;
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
                    name=="Pflanzenkrone"?WorldVisuals.Surface.Grass:
                    name.StartsWith("Mauerbruch")||name=="Schutzbau"||name=="Tankfundament"||name=="Torfuß"?WorldVisuals.Surface.Concrete:WorldVisuals.Surface.Metal);
                obj.GetComponent<Collider>().enabled=false;
                obj.transform.SetParent(root,true);
            }
            switch(p.Style)
            {
                case "Wreck":
                    Part(PrimitiveType.Cube,"Rumpfbruch",-9,3,0,16,4,5,.65f,18);
                    Part(PrimitiveType.Cube,"Tragfläche",8,5,0,12,1,7,.9f,-23);
                    for(int i=0;i<5;i++)
                    {
                        float x=-15+i*2.7f;
                        Part(PrimitiveType.Cube,"Rumpfspant",x,3.2f+(x+9)*.325f,2.58f,.18f,3.3f,.18f,.42f,18);
                        Part(PrimitiveType.Cube,"Trümmerblech",-13+i*5.5f,.45f+i%2*.22f,4+i%3*.7f,1.8f,.14f,1.1f,.5f+i*.08f,i*13-22);
                    }
                    break;
                case "Pump":
                    for(int i=0;i<3;i++)Part(PrimitiveType.Cylinder,"Drucktank",-10+i*10,3,0,5,3,5,.65f+i*.12f);
                    Part(PrimitiveType.Cube,"Sammelleitung",0,6,0,26,1,1);
                    for(int i=0;i<3;i++)
                    {
                        Part(PrimitiveType.Cylinder,"Tankfundament",-10+i*10,.3f,0,6,.3f,6,.48f);
                        Part(PrimitiveType.Cylinder,"Ventil",-10+i*10,3,3,.8f,.3f,.8f,1.3f);
                    }
                    break;
                case "Bunker":
                    Part(PrimitiveType.Cube,"Schutzbau",0,2,0,24,4,7,.55f);
                    Part(PrimitiveType.Cube,"Funkmast",10,8,0,1,12,1,1.3f);
                    for(int i=0;i<6;i++)
                    {
                        float x=-10+i*4f;
                        Part(PrimitiveType.Cube,"Mauerbruchplatte",x,2.1f,3.55f,3.6f,2.9f,.12f,.46f+i%3*.08f);
                        Part(PrimitiveType.Cube,"Mauerbruchschutt",x,.35f,4.2f+i%2*.55f,1.4f,.55f,.9f,.42f,i*17-35);
                    }
                    break;
                case "Market":
                    for(int i=0;i<4;i++){Part(PrimitiveType.Cube,"Standrahmen",-12+i*8,2,0,1,4,1,.65f);Part(PrimitiveType.Cube,"Sonnensegel",-12+i*8,4,0,6,.35f,6,1.1f,8);}
                    break;
                case "Tower":
                    Part(PrimitiveType.Cube,"Turmschaft",0,10,0,4,20,4,.65f);
                    Part(PrimitiveType.Cylinder,"Signalring",0,20,0,8,.35f,8,1.4f);
                    Part(PrimitiveType.Cube,"Antennenspitze",0,24,0,.4f,7,.4f);
                    for(int i=0;i<5;i++)Part(PrimitiveType.Cube,"Turmwartungsring",0,3+i*3.4f,0,4.4f,.22f,4.4f,.48f);
                    break;
                case "Dock":
                    for(int i=0;i<5;i++)Part(PrimitiveType.Cylinder,"Dalbe",-14+i*7,2,0,1,2,1,.6f);
                    Part(PrimitiveType.Cube,"Fährsteg",0,4,0,29,.6f,3);
                    for(int i=0;i<8;i++)Part(PrimitiveType.Cube,"Stegquerprofil",-12+i*3.4f,3.55f,0,.24f,.45f,3.5f,.55f);
                    break;
                case "Gate":
                    Part(PrimitiveType.Cube,"Torpfosten",-11,6,0,3,12,3,.65f);
                    Part(PrimitiveType.Cube,"Torpfosten",11,6,0,3,12,3,.65f);
                    Part(PrimitiveType.Cube,"Querträger",0,12,0,25,2,3);
                    for(int side=-1;side<=1;side+=2)
                    {
                        Part(PrimitiveType.Cube,"Torverstärkung",side*11,5,1.65f,.4f,9,.35f,.48f);
                        Part(PrimitiveType.Cube,"Torfuß",side*11,.5f,0,4.5f,1,4.5f,.5f);
                    }
                    break;
                case "Crystal":
                    for(int i=0;i<6;i++)Part(PrimitiveType.Cube,"Resonanzsplitter",-15+i*6,4+i%3,0,2,8+i%3*3,2,.8f+i*.11f,(i-2)*13);
                    break;
                case "Lab":
                    for(int i=0;i<3;i++){Part(PrimitiveType.Cube,"Messkabine",-10+i*10,2,0,7,4,5,.65f);Part(PrimitiveType.Cube,"Sichtfenster",-10+i*10,3,2.7f,5,1.2f,.15f,1.45f);}
                    break;
                case "Bridge":
                    for(int i=0;i<3;i++)Part(PrimitiveType.Cube,"Träger",-12+i*12,8,0,2,16,2,.65f);
                    Part(PrimitiveType.Cube,"Lasttraverse",0,16,0,30,1,4,1.2f);
                    for(int i=0;i<4;i++)Part(PrimitiveType.Cube,"Diagonalverband",-9+i*6,12,1.4f,.35f,8,.35f,.7f,i%2==0?38:-38);
                    break;
                case "Factory":
                    for(int i=0;i<3;i++){Part(PrimitiveType.Cylinder,"Kessel",-10+i*10,4,0,7,4,7,.65f);Part(PrimitiveType.Cylinder,"Schornstein",-10+i*10,11,0,1.5f,5,1.5f);}
                    break;
                case "Rail":
                    for(int i=0;i<4;i++)Part(PrimitiveType.Cube,"Frachtwagen",-12+i*8,2,0,7,3,4,.7f+i*.1f);
                    Part(PrimitiveType.Cube,"Gleis",0,.1f,2,34,.15f,.35f);
                    for(int i=0;i<4;i++)
                    {
                        float x=-12+i*8;
                        for(int j=0;j<3;j++)Part(PrimitiveType.Cube,"Frachtwagenrippe",x-2.4f+j*2.4f,2,2.06f,.15f,2.7f,.14f,.46f);
                        Part(PrimitiveType.Cube,"Frachtwagenrahmen",x,.52f,2.08f,6.8f,.24f,.16f,.45f);
                    }
                    break;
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
    internal sealed class WorldBoundaryReturn : MonoBehaviour
    {
        private bool warned;
        private readonly Dictionary<string,(Vector3 foot,Vector3 parking)> points=new Dictionary<string,(Vector3,Vector3)>();
        private static bool Ground(Vector3 q,out Vector3 point)
        {
            point=Vector3.zero;
            if(WaterLandscape.Shore(q.x,q.z)<5f)return false;
            if(!Physics.Raycast(q+Vector3.up*100f,Vector3.down,out var hit,150f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            if(!hit.collider.name.StartsWith("Geländekachel")||hit.normal.y<.92f)return false;
            if(Physics.CheckBox(hit.point+Vector3.up*2.1f,new Vector3(2f,1.9f,3f),Quaternion.identity,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return false;
            point=hit.point;return true;
        }
        private void LateUpdate()
        {
            var player=Aetherfall.Player.PlayerController.Instance;
            var game=Aetherfall.Core.GameManager.Instance;
            if(!player || !game || !game.HasStarted || Time.timeScale==0f || player.currentHealth<=0f) return;
            Vector3 p=player.transform.position;
            float edge=Mathf.Min(Mathf.Min(p.x-WorldAtlas.MinX,WorldAtlas.MaxX-p.x),
                Mathf.Min(p.z-WorldAtlas.MinZ,WorldAtlas.MaxZ-p.z));
            if(edge>55f){warned=false;return;}
            if(!warned){game.ShowStoryBanner("Du verlässt das Spielgebiet. Kehre um oder du wirst zur nächsten Siedlung zurückgebracht.",6f);warned=true;}
            if(edge>3f)return;
            var atlas=WorldAtlas.Current;
            if(atlas==null)return;
            var town=atlas.Settlements.OrderBy(t=>(t.Center-p).sqrMagnitude).FirstOrDefault();
            if(town==null)return;
            if(!points.TryGetValue(town.Id,out var spawn))
            {
                // Resolve once per world, then reuse the same designated pair.
                for(int ring=0;ring<3;ring++)
                for(int i=0;i<24;i++)
                {
                    float angle=i*Mathf.PI/12f;
                    Vector3 direction=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    Vector3 q=town.Center+direction*(46f+ring*8f);
                    if(!Ground(q,out var foot)||!Ground(q+direction*8f,out var parking))continue;
                    spawn=(foot,parking);
                    points[town.Id]=spawn;
                    goto Found;
                }
                return;
            }
            Found:
            if(player.IsInVehicle)
            {
                var buggy=FindObjectsOfType<Aetherfall.Vehicles.BuggyController>().FirstOrDefault(v=>v.HasDriver(player));
                if(!buggy)return;
                buggy.ParkForBoundaryReturn(spawn.parking+Vector3.up*1.2f);
            }
            player.ReturnToWorld(spawn.foot+Vector3.up*(player.Controller.height*.5f-player.Controller.center.y+.1f));
            warned=false;
            game.ShowStoryBanner("Zurück bei "+town.Name,4f);
        }
    }

}