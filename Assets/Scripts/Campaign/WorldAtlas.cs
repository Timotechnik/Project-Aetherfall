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

        // Material/Texture cache for 5 regions (shared, reused, GPU instancing when supported)
        // Memory budget: 5 textures × 128² × RGBA32 = 320 KB + 5 materials ≈ 350 KB total
        private static Texture2D[] s_GroundTextures;
        private static Material[] s_GroundMaterials;
        private static bool s_MaterialsInitialized;

        // Decoration bounds & LOD constants (explicit, verified)
        // World bounds: MinX=-1150, MaxX=1250, MinZ=-850, MaxZ=950 (2400×1800 m)
        // Grid scan: 30×23 cells @ 80 m step = 690 candidates max
        // Per-region cap: 6 props, World cap: 30 props total
        // Prop-to-prop separation: 18 m minimum
        // Route corridor margin: 35 m, Settlement margin: 60 m, Mission site margin: 70 m, Silhouette margin: 75 m
        // LOD distance: 180 m from nearest route midpoint → 50% scale, shadows off
        // All colliders disabled on decoration props (no gameplay impact)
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
            // Vertex count: (160+1)×(120+1) = 19,321 vertices
            // Index count: 160×120×2×3 = 115,200 indices (5 submeshes, ~23k each)
            // Memory: ~19k verts × (12+16+8+4) bytes ≈ 770 KB mesh + 350 KB textures/materials
            const int nx = 160, nz = 120;
            const float grid = 15f;
            var vertices = new List<Vector3>((nx + 1) * (nz + 1));
            var colors = new List<Color>(vertices.Capacity);
            var uv = new List<Vector2>(vertices.Capacity);
            var zones = new List<int>(vertices.Capacity);
            var mapPixels = new Color[vertices.Capacity];
            for (int z = 0; z <= nz; z++)
            {
                for (int x = 0; x <= nx; x++)
                {
                    float wx = MinX + x * grid, wz = MinZ + z * grid;
                    float h = Relief(wx, wz, out Color color, out int zone);
                    vertices.Add(new Vector3(wx, .50f + h, wz));
                    colors.Add(color);
                    zones.Add(zone);
                    uv.Add(new Vector2(wx / 18f, wz / 18f));
                    float contour = h > .5f && h % 4f < .7f ? .82f : 1f;
                    mapPixels[vertices.Count - 1] = Color.Lerp(color * .72f, color * 1.35f, Mathf.Clamp01(h / 22f)) * contour;
                    mapPixels[vertices.Count - 1].a = 1f;
                }
            }
            var tris = Enumerable.Range(0, 5).Select(_ => new List<int>()).ToArray();
            for (int z = 0; z < nz; z++)
            {
                for (int x = 0; x < nx; x++)
                {
                    int a = z * (nx + 1) + x, b = a + 1, c = a + nx + 1, d = c + 1;
                    var region = tris[zones[a]];
                    region.Add(a); region.Add(c); region.Add(b);
                    region.Add(b); region.Add(c); region.Add(d);
                }
            }
            var mesh = new Mesh { name = "Sektor 09 Relief" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = 5;
            for (int i = 0; i < 5; i++)
                mesh.SetTriangles(tris[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            MapTexture = new Texture2D(nx + 1, nz + 1, TextureFormat.RGBA32, false)
            {
                name = "Topografie Sektor 09",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            MapTexture.SetPixels(mapPixels);
            MapTexture.Apply(false, true);

            var root = new GameObject("Begehbares Gelände");
            root.transform.SetParent(parent, false);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();

            // Initialize shared materials once (cached, GPU instancing when supported)
            if (!s_MaterialsInitialized)
            {
                s_GroundMaterials = new Material[5];
                for (int i = 0; i < 5; i++)
                {
                    Shader shader = WorldGenerator.PrimitiveMaterial ? WorldGenerator.PrimitiveMaterial.shader : Shader.Find("Standard");
                    if (shader == null) shader = Shader.Find("Standard");
                    var mat = new Material(shader) { name = "Ground Region " + (i + 1) };
                    mat.color = Color.white;
                    mat.mainTexture = GroundTexture(i);
                    if (mat.HasProperty("_Glossiness"))
                        mat.SetFloat("_Glossiness", i == 1 ? .24f : .06f);
                    // Enable GPU instancing if shader supports it (Standard shader does)
                    mat.enableInstancing = true;
                    s_GroundMaterials[i] = mat;
                }
                s_MaterialsInitialized = true;
            }
            renderer.sharedMaterials = s_GroundMaterials;

            root.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
        private static Texture2D GroundTexture(int region)
        {
            // Return cached texture if available (shared across all atlas instances)
            if (s_GroundTextures != null && region >= 0 && region < s_GroundTextures.Length && s_GroundTextures[region] != null)
                return s_GroundTextures[region];

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Bodentextur Region " + (region + 1),
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            Color[] baseColors = {
                new Color(.23f,.29f,.28f), new Color(.30f,.23f,.38f),
                new Color(.31f,.26f,.21f), new Color(.35f,.40f,.38f),
                new Color(.20f,.19f,.24f)
            };
            var data = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float grain = Mathf.PerlinNoise(x * .17f + region * 13, y * .17f + region * 9);
                    float broad = Mathf.PerlinNoise(x * .043f + region * 8, y * .043f + region * 11);
                    Color c = baseColors[region] * (.75f + grain * .32f + broad * .25f);
                    if (region == 0 && Mathf.Abs(Mathf.Sin(y * .21f + broad * 4)) < .13f)
                        c = Color.Lerp(c, new Color(.42f, .43f, .35f), .27f); // salt / silt lines
                    if (region == 1 && Mathf.Abs(Mathf.Sin(x * .16f + y * .13f + broad * 4)) < .09f)
                        c = Color.Lerp(c, new Color(.66f, .45f, .82f), .37f); // mineral veins
                    if (region == 2 && grain > .74f)
                        c = Color.Lerp(c, new Color(.46f, .28f, .16f), .45f); // rust / slag
                    if (region == 3 && broad > .61f)
                        c = Color.Lerp(c, new Color(.25f, .39f, .27f), .35f); // moss in windbreaks
                    if (region == 4 && Mathf.Abs(Mathf.Sin(x * .22f - y * .18f + grain)) < .08f)
                        c = Color.Lerp(c, new Color(.41f, .34f, .45f), .25f); // fractured dark aggregate
                    c.a = 1;
                    data[y * size + x] = c;
                }
            }
            tex.SetPixels(data);
            tex.Apply(true, true);

            // Cache for reuse
            if (s_GroundTextures == null) s_GroundTextures = new Texture2D[5];
            s_GroundTextures[region] = tex;
            return tex;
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

            // Safety margins (conservative, world units) — VERIFIED UNCHANGED FROM PREVIOUS FIX:
            // - Route corridors: 35 m (was 30 m)
            // - Settlements: 60 m (was 50 m)
            // - Mission sites: 70 m (was 55 m, now all chapters)
            // - Silhouettes: 75 m (was 65 m, now all chapters)
            // - Prop-to-prop: 18 m minimum separation
            // Per-region cap: 6 props (was 4), world cap: 30 props total
            // LOD: props beyond 180 m from any route midpoint use 50% scale and no shadow casting
            // Grid scan: 30×23 cells @ 80 m step = 690 candidates max (world bounds: 2400×1800 m)
            // All colliders disabled on decoration props (no gameplay impact)
            // Memory budget: ≤30 props × ~2-4 primitives each = ≤120 GameObjects, negligible

            var placedProps = new List<Vector2>(); // track 2D positions for prop-to-prop separation
            int worldPlaced = 0;
            const int worldCap = 30;
            const int perRegionCap = 6;
            int[] regionCounts = new int[5];

            // Scan a unified grid across the entire world bounds (step 80 m)
            for (int gx = 0; gx < 30 && worldPlaced < worldCap; gx++)
            {
                for (int gz = 0; gz < 23 && worldPlaced < worldCap; gz++)
                {
                    float wx = MinX + 40f + gx * 80f;
                    float wz = MinZ + 40f + gz * 80f;
                    if (wx > MaxX - 40f || wz > MaxZ - 40f) continue;

                    Vector2 q = new Vector2(wx, wz);

                    // Determine actual biome region from Relief at this position
                    float h = Relief(wx, wz, out _, out int zone);
                    if (zone < 0 || zone > 4) continue;
                    if (regionCounts[zone] >= perRegionCap) continue;

                    // Exclude ALL route corridors with conservative margin
                    bool nearRoute = false;
                    float minRouteDist = float.MaxValue;
                    foreach (var route in Routes)
                    {
                        float d = DistanceToRoute(q, route);
                        if (d < minRouteDist) minRouteDist = d;
                        if (d < 35f) { nearRoute = true; break; }
                    }
                    if (nearRoute) continue;

                    // Exclude ALL settlements with conservative margin
                    bool nearSettlement = false;
                    foreach (var town in Settlements)
                    {
                        if (Vector2.Distance(q, new Vector2(town.Center.x, town.Center.z)) < 60f) { nearSettlement = true; break; }
                    }
                    if (nearSettlement) continue;

                    // Exclude ALL mission sites regardless of chapter
                    bool nearSite = false;
                    foreach (var place in Places)
                    {
                        if (Vector2.Distance(q, new Vector2(place.Site.Position.x, place.Site.Position.z)) < 70f) { nearSite = true; break; }
                    }
                    if (nearSite) continue;

                    // Exclude ALL silhouette footprints (approximate: 43 m from site center + 32 m radius)
                    bool nearSilhouette = false;
                    foreach (var place in Places)
                    {
                        if (Vector2.Distance(q, new Vector2(place.Site.Position.x, place.Site.Position.z)) < 75f) { nearSilhouette = true; break; }
                    }
                    if (nearSilhouette) continue;

                    // Prop-to-prop separation
                    bool nearProp = false;
                    foreach (var pp in placedProps)
                    {
                        if (Vector2.Distance(q, pp) < 18f) { nearProp = true; break; }
                    }
                    if (nearProp) continue;

                    Vector3 pos = new Vector3(wx, 0.5f + h, wz);
                    Color tint = Palette[zone];

                    // Deterministic seed from world position (stable across sessions)
                    int seed = (int)(wx * 1000f + wz) ^ (zone * 100000);
                    System.Random rng = new System.Random(seed);
                    int propType = rng.Next(0, 4); // 4 variants per biome

                    void AddProp(PrimitiveType shape, string name, Vector3 size, float yOffset, float shade, float rotY = 0f, bool castShadow = true)
                    {
                        var obj = WorldGenerator.Primitive(shape, name, pos + new Vector3(0, yOffset, 0), size, tint * shade);
                        obj.transform.rotation = Quaternion.Euler(0, rotY, 0);
                        var col = obj.GetComponent<Collider>();
                        if (col) col.enabled = false;
                        var rend = obj.GetComponent<Renderer>();
                        if (rend)
                        {
                            // Distance LOD: far from travel corridors -> smaller, no shadows
                            if (minRouteDist > 180f)
                            {
                                obj.transform.localScale *= 0.5f;
                                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                                rend.receiveShadows = false;
                            }
                            else
                            {
                                rend.shadowCastingMode = castShadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                            }
                        }
                        obj.transform.SetParent(root, true);
                    }

                    // Biome-specific decoration: vegetation, rock, water-like visual details
                    // All props are decorative only (colliders disabled), no gameplay impact
                    switch (zone)
                    {
                        case 0: // Chapter 1 - Coastal/Industrial: salt flats, rusted debris, brine pools (visual)
                            switch (propType)
                            {
                                case 0: // Salt-crusted pipe cluster
                                    AddProp(PrimitiveType.Cylinder, "Salzrohr", new Vector3(1f, 3.5f, 1f), 1.75f, 0.55f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cylinder, "Salzrohr", new Vector3(0.7f, 2.5f, 0.7f), 1.25f, 0.5f, rng.Next(0, 360));
                                    break;
                                case 1: // Rusted debris pile
                                    AddProp(PrimitiveType.Cube, "Rosthaufen", new Vector3(2.5f, 1.2f, 2.5f), 0.6f, 0.45f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cube, "Rostplatte", new Vector3(1.5f, 0.3f, 1.5f), 1.05f, 0.4f, rng.Next(0, 360));
                                    break;
                                case 2: // Brine pool (visual only, flat cylinder)
                                    AddProp(PrimitiveType.Cylinder, "Salzlacke", new Vector3(3f, 0.15f, 3f), 0.075f, 0.35f, 0, false);
                                    AddProp(PrimitiveType.Cylinder, "Salzkruste", new Vector3(2.8f, 0.1f, 2.8f), 0.125f, 0.6f, 0, false);
                                    break;
                                case 3: // Vent with mineral staining
                                    AddProp(PrimitiveType.Cube, "Mineralventil", new Vector3(1.8f, 2.2f, 1.8f), 1.1f, 0.6f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cylinder, "Dampfaustritt", new Vector3(0.6f, 1.5f, 0.6f), 2.35f, 0.3f, 0, false);
                                    break;
                            }
                            break;
                        case 1: // Chapter 2 - Purple/Mystical: crystal formations, resonance nodes, void-touched flora
                            switch (propType)
                            {
                                case 0: // Crystal cluster
                                    AddProp(PrimitiveType.Cube, "Resonanzkristall", new Vector3(1.2f, 4.5f, 1.2f), 2.25f, 0.85f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cube, "Kleinkristall", new Vector3(0.6f, 2f, 0.6f), 1f, 0.7f, rng.Next(0, 360));
                                    break;
                                case 1: // Monolith with floating shards
                                    AddProp(PrimitiveType.Cylinder, "Monolith", new Vector3(1.8f, 5.5f, 1.8f), 2.75f, 0.65f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Sphere, "Schwebender Splitter", new Vector3(0.8f, 0.8f, 0.8f), 4.5f, 1.1f, 0, false);
                                    break;
                                case 2: // Energy node (visual glow proxy)
                                    AddProp(PrimitiveType.Sphere, "Energieknoten", new Vector3(2.2f, 2.2f, 2.2f), 1.1f, 1.15f, 0, false);
                                    AddProp(PrimitiveType.Cylinder, "Feldring", new Vector3(2.5f, 0.2f, 2.5f), 0.1f, 0.4f, 0, false);
                                    break;
                                case 3: // Void-touched flora (crystal "plants")
                                    AddProp(PrimitiveType.Cylinder, "Kristallflora", new Vector3(0.8f, 3f, 0.8f), 1.5f, 0.9f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Sphere, "Blüte", new Vector3(1.2f, 1.2f, 1.2f), 3.2f, 1.2f, 0, false);
                                    break;
                            }
                            break;
                        case 2: // Chapter 3 - Orange/Rust: industrial scrap, slag heaps, machinery husks
                            switch (propType)
                            {
                                case 0: // Storage tank ruin
                                    AddProp(PrimitiveType.Cylinder, "Lagertankruine", new Vector3(2.8f, 3.5f, 2.8f), 1.75f, 0.55f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cylinder, "Rohrrest", new Vector3(0.5f, 2f, 0.5f), 3.5f, 0.4f, rng.Next(0, 360));
                                    break;
                                case 1: // Slag heap
                                    AddProp(PrimitiveType.Cube, "Schlackehaufen", new Vector3(4f, 1.5f, 4f), 0.75f, 0.5f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Sphere, "Schlackekugel", new Vector3(1.2f, 1.2f, 1.2f), 1.6f, 0.45f, 0, false);
                                    break;
                                case 2: // Conveyor fragment
                                    AddProp(PrimitiveType.Cube, "Förderfragment", new Vector3(4.5f, 0.8f, 1.8f), 0.4f, 0.45f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cube, "Rollenrest", new Vector3(0.6f, 0.6f, 1.8f), 0.7f, 0.4f, 0, false);
                                    break;
                                case 3: // Machinery husk
                                    AddProp(PrimitiveType.Cube, "Maschinengerippe", new Vector3(2.2f, 2.8f, 2.2f), 1.4f, 0.6f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cylinder, "Wellenrest", new Vector3(0.4f, 1.5f, 0.4f), 2.5f, 0.5f, rng.Next(0, 360));
                                    break;
                            }
                            break;
                        case 3: // Chapter 4 - Blue/Tech: antenna arrays, sensor posts, data caches
                            switch (propType)
                            {
                                case 0: // Antenna array
                                    AddProp(PrimitiveType.Cylinder, "Antennenmast", new Vector3(0.4f, 7f, 0.4f), 3.5f, 0.55f, 0);
                                    AddProp(PrimitiveType.Cube, "Querarm", new Vector3(3f, 0.3f, 0.3f), 5f, 0.5f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cube, "Querarm", new Vector3(0.3f, 0.3f, 3f), 5f, 0.5f, rng.Next(0, 360));
                                    break;
                                case 1: // Sensor post
                                    AddProp(PrimitiveType.Cube, "Sensormast", new Vector3(1.2f, 3.5f, 1.2f), 1.75f, 0.65f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Sphere, "Sensorkopf", new Vector3(1f, 1f, 1f), 3.7f, 0.8f, 0, false);
                                    break;
                                case 2: // Data cache (visual)
                                    AddProp(PrimitiveType.Cube, "Datenknoten", new Vector3(2.5f, 1.8f, 2.5f), 0.9f, 0.5f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cylinder, "Lichtring", new Vector3(2.8f, 0.15f, 2.8f), 0.075f, 0.3f, 0, false);
                                    break;
                                case 3: // Comm relay
                                    AddProp(PrimitiveType.Cylinder, "Relaismast", new Vector3(0.5f, 6f, 0.5f), 3f, 0.5f, 0);
                                    AddProp(PrimitiveType.Cube, "Schüssel", new Vector3(2.5f, 0.5f, 2.5f), 5.5f, 0.6f, rng.Next(0, 360));
                                    break;
                            }
                            break;
                        case 4: // Chapter 5 - Dark/Core: fractured pillars, void anchors, containment husks
                            switch (propType)
                            {
                                case 0: // Fractured pillar
                                    AddProp(PrimitiveType.Cube, "Säulenfragment", new Vector3(1.8f, 6.5f, 1.8f), 3.25f, 0.55f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cube, "Bruchstück", new Vector3(0.8f, 1.5f, 0.8f), 4.5f, 0.5f, rng.Next(0, 360));
                                    break;
                                case 1: // Void anchor
                                    AddProp(PrimitiveType.Cylinder, "Voidanker", new Vector3(2.2f, 2.5f, 2.2f), 1.25f, 0.75f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Sphere, "Voidkern", new Vector3(1.5f, 1.5f, 1.5f), 2.2f, 1.1f, 0, false);
                                    break;
                                case 2: // Containment husk
                                    AddProp(PrimitiveType.Cube, "Eindämmungshülle", new Vector3(2.2f, 2.2f, 2.2f), 1.1f, 0.6f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cylinder, "Feldprojektor", new Vector3(0.6f, 1.8f, 0.6f), 2.2f, 0.4f, 0, false);
                                    break;
                                case 3: // Fractured ground (visual)
                                    AddProp(PrimitiveType.Cube, "Bodenriss", new Vector3(3.5f, 0.3f, 1.5f), 0.15f, 0.4f, rng.Next(0, 360));
                                    AddProp(PrimitiveType.Cube, "Rissdetail", new Vector3(1.5f, 0.2f, 0.5f), 0.25f, 0.35f, rng.Next(0, 360), false);
                                    break;
                            }
                            break;
                    }

                    placedProps.Add(q);
                    regionCounts[zone]++;
                    worldPlaced++;
                }
            }
        }
    }
}
