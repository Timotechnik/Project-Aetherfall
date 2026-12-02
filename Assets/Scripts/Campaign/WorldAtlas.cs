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
                    result.Routes.Add(new Route { A = places[a], B = places[b] });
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
            foreach (var route in Current.Routes)
            {
                Vector3 a = route.A.Site.Position, b = route.B.Site.Position;
                Vector3 d = b - a;
                Vector3 mid = (a+b)/2f; mid.y = .52f;
                bool inter = route.A.Site.Chapter != route.B.Site.Chapter;
                var road = WorldGenerator.Primitive(PrimitiveType.Cube, "Trasse " + route.A.Site.Name + " – " + route.B.Site.Name,
                    mid, new Vector3(inter ? 9f : 6f,.028f,d.magnitude), new Color(.15f,.19f,.20f));
                road.transform.rotation = Quaternion.LookRotation(d);
                road.GetComponent<Collider>().enabled = false;
                road.transform.SetParent(parent,true);
            }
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
            Current.BuildRegionalDetails(parent);
        }
        private float DistanceToRoute(Vector2 q, Route route)
        {
            var a = new Vector2(route.A.Site.Position.x, route.A.Site.Position.z);
            var b = new Vector2(route.B.Site.Position.x, route.B.Site.Position.z);
            var d = b-a;
            float t = Mathf.Clamp01(Vector2.Dot(q-a,d)/d.sqrMagnitude);
            return Vector2.Distance(q,a+d*t);
        }
        private static readonly float[] ReliefHeights = { 7f,25f,11f,17f,15f };
        private float Relief(float x,float z,out Color color,out int c)
        {
            Vector2 p = new Vector2(x,z);
            var nearest = Places[0];
            float distance = float.PositiveInfinity;
            foreach (var place in Places)
            {
                float d = Vector2.Distance(p,new Vector2(place.Site.Position.x,place.Site.Position.z));
                if (d < distance) { distance = d; nearest = place; }
            }
            c = nearest.Site.Chapter-1;
            color = Color.Lerp(new Color(.22f,.25f,.26f),Palette[c],.36f);
            // Keep mission stations, settlements, old props and all travel lanes at their existing height.
            if (distance < 66f) return 0;
            float clearance = Mathf.Clamp01((distance-66f)/32f);
            float legacyDistance = Mathf.Max(Mathf.Max(-85f-x,x-220f),Mathf.Max(-85f-z,z-220f));
            clearance = Mathf.Min(clearance,Mathf.Clamp01(legacyDistance/30f));
            float edge = Mathf.Min(Mathf.Min(x-MinX,MaxX-x),Mathf.Min(z-MinZ,MaxZ-z));
            clearance = Mathf.Min(clearance,Mathf.Clamp01(edge/24f));
            foreach(var town in Settlements)
                clearance=Mathf.Min(clearance,Mathf.Clamp01((Vector2.Distance(p,new Vector2(town.Center.x,town.Center.z))-42f)/28f));
            foreach (var route in Routes)
                clearance = Mathf.Min(clearance,Mathf.Clamp01((DistanceToRoute(p,route)-26f)/34f));
            float n = Mathf.PerlinNoise((x+1200f)*.017f,(z+1200f)*.017f);
            float ridge = Mathf.PerlinNoise((x+500f)*.034f,(z+500f)*.034f);
            return clearance*ReliefHeights[c]*(.18f+.65f*n+.17f*ridge);
        }
        private void BuildRelief(Transform parent)
        {
            // 15 m mesh, fixed topology, textured even on flat ground.
            const int nx=160, nz=120;
            const float grid=15f;
            var vertices = new List<Vector3>((nx+1)*(nz+1));
            var colors = new List<Color>(vertices.Capacity);
            var uv = new List<Vector2>(vertices.Capacity);
            var zones = new List<int>(vertices.Capacity);
            var mapPixels = new Color[vertices.Capacity];
            for (int z=0;z<=nz;z++) for (int x=0;x<=nx;x++)
            {
                float wx=MinX+x*grid,wz=MinZ+z*grid;
                float h=Relief(wx,wz,out Color color,out int zone);
                vertices.Add(new Vector3(wx,.50f+h,wz)); colors.Add(color);zones.Add(zone);
                uv.Add(new Vector2(wx/18f,wz/18f));
                float contour = h > .5f && h % 4f < .7f ? .82f : 1f;
                mapPixels[vertices.Count-1]=Color.Lerp(color*.72f,color*1.35f,Mathf.Clamp01(h/22f))*contour;
                mapPixels[vertices.Count-1].a=1f;
            }
            var tris=Enumerable.Range(0,5).Select(_=>new List<int>()).ToArray();
            for(int z=0;z<nz;z++) for(int x=0;x<nx;x++)
            {
                int a=z*(nx+1)+x,b=a+1,c=a+nx+1,d=c+1;
                var region=tris[zones[a]];
                region.Add(a);region.Add(c);region.Add(b);region.Add(b);region.Add(c);region.Add(d);
            }
            var mesh=new Mesh { name="Sektor 09 Relief" };
            mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.subMeshCount=5;
            for(int i=0;i<5;i++)mesh.SetTriangles(tris[i],i);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            MapTexture=new Texture2D(nx+1,nz+1,TextureFormat.RGBA32,false) { name="Topografie Sektor 09",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
            MapTexture.SetPixels(mapPixels);MapTexture.Apply(false,true);
            var root=new GameObject("Begehbares Gelände");root.transform.SetParent(parent,false);
            root.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=root.AddComponent<MeshRenderer>();
            var materials=new Material[5];
            for(int i=0;i<materials.Length;i++)
            {
                if(WorldGenerator.PrimitiveMaterial) materials[i]=new Material(WorldGenerator.PrimitiveMaterial);
                else { var shader=Shader.Find("Standard");if(shader)materials[i]=new Material(shader); }
                if(materials[i])
                {
                    materials[i].color=Color.white;
                    materials[i].mainTexture=GroundTexture(i);
                    if(materials[i].HasProperty("_Glossiness"))materials[i].SetFloat("_Glossiness",i==1?.24f:.06f);
                }
            }
            renderer.sharedMaterials=materials;
            root.AddComponent<MeshCollider>().sharedMesh=mesh;
        }
        private static Texture2D GroundTexture(int region)
        {
            const int size=128;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,true){name="Bodentextur Region "+(region+1),wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
            Color[] baseColors={new Color(.23f,.29f,.28f),new Color(.30f,.23f,.38f),new Color(.31f,.26f,.21f),new Color(.35f,.40f,.38f),new Color(.20f,.19f,.24f)};
            var data=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                float grain=Mathf.PerlinNoise(x*.17f+region*13,y*.17f+region*9);
                float broad=Mathf.PerlinNoise(x*.043f+region*8,y*.043f+region*11);
                Color c=baseColors[region]*(.75f+grain*.32f+broad*.25f);
                if(region==0 && Mathf.Abs(Mathf.Sin(y*.21f+broad*4))<.13f)c=Color.Lerp(c,new Color(.42f,.43f,.35f),.27f); // salt / silt lines
                if(region==1 && Mathf.Abs(Mathf.Sin(x*.16f+y*.13f+broad*4))<.09f)c=Color.Lerp(c,new Color(.66f,.45f,.82f),.37f); // mineral veins
                if(region==2 && grain>.74f)c=Color.Lerp(c,new Color(.46f,.28f,.16f),.45f); // rust / slag
                if(region==3 && broad>.61f)c=Color.Lerp(c,new Color(.25f,.39f,.27f),.35f); // moss in windbreaks
                if(region==4 && Mathf.Abs(Mathf.Sin(x*.22f-y*.18f+grain))<.08f)c=Color.Lerp(c,new Color(.41f,.34f,.45f),.25f); // fractured dark aggregate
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
        }

        private void BuildRegionalDetails(Transform parent)
        {
            var root = new GameObject("Regionale Details").transform;
            root.SetParent(parent, false);

            // Deterministic seed per region for reproducible placement
            for (int region = 0; region < 5; region++)
            {
                Color tint = Palette[region];
                int placed = 0;
                const int maxProps = 4;

                // Scan a grid across the region bounds for candidate positions
                for (int gx = 0; gx < 12 && placed < maxProps; gx++)
                {
                    for (int gz = 0; gz < 10 && placed < maxProps; gz++)
                    {
                        float wx = MinX + 50f + gx * 200f;
                        float wz = MinZ + 50f + gz * 200f;
                        if (wx > MaxX - 50f || wz > MaxZ - 50f) continue;

                        Vector2 q = new Vector2(wx, wz);

                        // Exclude route corridors with conservative margin
                        bool nearRoute = false;
                        foreach (var route in Routes)
                        {
                            if (DistanceToRoute(q, route) < 30f) { nearRoute = true; break; }
                        }
                        if (nearRoute) continue;

                        // Exclude settlements with conservative margin
                        bool nearSettlement = false;
                        foreach (var town in Settlements)
                        {
                            if (Vector2.Distance(q, new Vector2(town.Center.x, town.Center.z)) < 50f) { nearSettlement = true; break; }
                        }
                        if (nearSettlement) continue;

                        // Exclude mission/site footprints with conservative margin
                        bool nearSite = false;
                        foreach (var place in Places)
                        {
                            if (place.Site.Chapter != region + 1) continue;
                            if (Vector2.Distance(q, new Vector2(place.Site.Position.x, place.Site.Position.z)) < 55f) { nearSite = true; break; }
                        }
                        if (nearSite) continue;

                        // Exclude silhouette centers (approximate by checking distance to any place of this chapter)
                        bool nearSilhouette = false;
                        foreach (var place in Places)
                        {
                            if (place.Site.Chapter != region + 1) continue;
                            // Silhouettes are placed ~43 units from site center
                            if (Vector2.Distance(q, new Vector2(place.Site.Position.x, place.Site.Position.z)) < 65f) { nearSilhouette = true; break; }
                        }
                        if (nearSilhouette) continue;

                        float h = Relief(wx, wz, out _, out _);
                        Vector3 pos = new Vector3(wx, 0.5f + h, wz);

                        // Deterministic prop selection per region and grid cell
                        int seed = region * 1000 + gx * 100 + gz * 10;
                        System.Random rng = new System.Random(seed);
                        int propType = rng.Next(0, 3);

                        void AddProp(PrimitiveType shape, string name, Vector3 size, float yOffset, float shade, float rotY = 0f)
                        {
                            var obj = WorldGenerator.Primitive(shape, name, pos + new Vector3(0, yOffset, 0), size, tint * shade);
                            obj.transform.rotation = Quaternion.Euler(0, rotY, 0);
                            obj.GetComponent<Collider>().enabled = false;
                            obj.transform.SetParent(root, true);
                        }

                        switch (region)
                        {
                            case 0: // Chapter 1 - Coastal/Industrial: rusted pipes, debris, vents
                                switch (propType)
                                {
                                    case 0: AddProp(PrimitiveType.Cylinder, "Rohrleitung", new Vector3(1.2f, 4f, 1.2f), 2f, 0.6f, rng.Next(0, 360)); break;
                                    case 1: AddProp(PrimitiveType.Cube, "Trümmerhaufen", new Vector3(3f, 1.5f, 3f), 0.75f, 0.5f, rng.Next(0, 360)); break;
                                    case 2: AddProp(PrimitiveType.Cube, "Lüftungsschacht", new Vector3(2f, 2.5f, 2f), 1.25f, 0.7f, rng.Next(0, 360)); break;
                                }
                                break;
                            case 1: // Chapter 2 - Purple/Mystical: crystals, monoliths, energy nodes
                                switch (propType)
                                {
                                    case 0: AddProp(PrimitiveType.Cube, "Kristallsplitter", new Vector3(1.5f, 5f, 1.5f), 2.5f, 0.8f, rng.Next(0, 360)); break;
                                    case 1: AddProp(PrimitiveType.Cylinder, "Monolith", new Vector3(2f, 6f, 2f), 3f, 0.6f, rng.Next(0, 360)); break;
                                    case 2: AddProp(PrimitiveType.Sphere, "Energieknoten", new Vector3(2.5f, 2.5f, 2.5f), 1.25f, 1.2f, 0); break;
                                }
                                break;
                            case 2: // Chapter 3 - Orange/Rust: industrial machinery, tanks, conveyor parts
                                switch (propType)
                                {
                                    case 0: AddProp(PrimitiveType.Cylinder, "Lagertank", new Vector3(3f, 4f, 3f), 2f, 0.6f, rng.Next(0, 360)); break;
                                    case 1: AddProp(PrimitiveType.Cube, "Förderbandstück", new Vector3(5f, 1f, 2f), 0.5f, 0.5f, rng.Next(0, 360)); break;
                                    case 2: AddProp(PrimitiveType.Cube, "Maschinengestell", new Vector3(2.5f, 3f, 2.5f), 1.5f, 0.7f, rng.Next(0, 360)); break;
                                }
                                break;
                            case 3: // Chapter 4 - Blue/Tech: antennae, sensor arrays, comm relays
                                switch (propType)
                                {
                                    case 0: AddProp(PrimitiveType.Cylinder, "Antennenmast", new Vector3(0.5f, 8f, 0.5f), 4f, 0.6f, 0); break;
                                    case 1: AddProp(PrimitiveType.Cube, "Sensormast", new Vector3(1.5f, 4f, 1.5f), 2f, 0.7f, rng.Next(0, 360)); break;
                                    case 2: AddProp(PrimitiveType.Cube, "Relaisstation", new Vector3(3f, 2f, 3f), 1f, 0.5f, rng.Next(0, 360)); break;
                                }
                                break;
                            case 4: // Chapter 5 - Dark/Core: fractured pillars, void anchors, containment units
                                switch (propType)
                                {
                                    case 0: AddProp(PrimitiveType.Cube, "Säulenfragment", new Vector3(2f, 7f, 2f), 3.5f, 0.6f, rng.Next(0, 360)); break;
                                    case 1: AddProp(PrimitiveType.Cylinder, "Voidanker", new Vector3(2.5f, 3f, 2.5f), 1.5f, 0.8f, rng.Next(0, 360)); break;
                                    case 2: AddProp(PrimitiveType.Cube, "Eindämmungseinheit", new Vector3(2.5f, 2.5f, 2.5f), 1.25f, 0.7f, rng.Next(0, 360)); break;
                                }
                                break;
                        }
                        placed++;
                    }
                }
            }
        }
    }
}
