using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using Aetherfall.World;

namespace Aetherfall.Campaign
{
    public sealed class WorldAtlas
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
            internal RoadCenterline Centerline;
            internal float HalfWidth;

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
        public const float MinX = -1150f, MaxX = 1250f, MinZ = -850f, MaxZ = 950f;
        internal static readonly Color[] Palette = {
            new Color(.26f,.63f,.65f), new Color(.66f,.43f,.85f),
            new Color(.78f,.51f,.28f), new Color(.44f,.67f,.83f),
            new Color(.60f,.38f,.65f) };

        // Regional decoration limits, in world units.
        // World bounds: MinX=-1150, MaxX=1250, MinZ=-850, MaxZ=950 (2400×1800 m)
        // Grid scan: 30×23 cells @ 80 m step = 690 candidates max
        // Per-region cap: 6 props, World cap: 30 props total
        // Prop-to-prop separation: 18 m minimum
        // Route corridor margin: 35 m, Settlement margin: 60 m, Mission site margin: 70 m, Silhouette margin: 75 m
        // LOD distance: 180 m from the nearest route → 50% scale, shadows off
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
                Vector3 d=b-a;d.y=0f;
                float chord=d.magnitude;
                int seed=unchecked(Mathf.RoundToInt(a.x*17f)^Mathf.RoundToInt(a.z*31f)^
                    Mathf.RoundToInt(b.x*47f)^Mathf.RoundToInt(b.z*73f));
                float lateralOffset=(seed&1)==0?1f:-1f;
                lateralOffset*=Mathf.Min(1.2f,chord*.005f);
                RoadCenterline centerline=RoadSplineMesh.Resample(a,b,lateralOffset,RoadTerrainHeight,1f,.035f);
                Vector3 mid=centerline.Points[centerline.Points.Length/2];
                bool inter = route.A.Site.Chapter != route.B.Site.Chapter;
                float half=inter?4.5f:3f;
                Mesh roadMesh=RoadSplineMesh.BuildSurface(centerline,half,.065f,RoadTerrainHeight);
                route.Centerline=centerline;
                route.HalfWidth=half;
                var road=new GameObject("Trasse "+route.A.Site.Name+" – "+route.B.Site.Name);
                road.AddComponent<MeshFilter>().sharedMesh=roadMesh;
                var roadRenderer=road.GetComponent<Renderer>();
                if(!roadRenderer)roadRenderer=road.AddComponent<MeshRenderer>();
                roadRenderer.sharedMaterial=WorldVisuals.SplineSurfaceBase;
                WorldVisuals.ApplySurface(roadRenderer,WorldVisuals.Surface.Asphalt);
                WorldVisuals.SetColor(roadRenderer,Color.white);
                var roadCollider=road.AddComponent<MeshCollider>();
                roadCollider.sharedMesh=roadMesh;
                roadCollider.convex=false;
                Vector2Int sector = new Vector2Int(Mathf.FloorToInt(mid.x / 240f), Mathf.FloorToInt(mid.z / 240f));
                if (!roadSectors.TryGetValue(sector, out Transform sectorRoot))
                {
                    sectorRoot = new GameObject("Straßenabschnitt " + sector).transform;
                    sectorRoot.SetParent(parent, false);
                    roadSectors.Add(sector, sectorRoot);
                }
                road.transform.SetParent(sectorRoot,false);
                Mesh shoulderMesh=RoadSplineMesh.BuildShoulders(centerline,half,1.3f,RoadTerrainHeight);
                var shoulders=new GameObject("Schotterbankett "+route.A.Site.Name+" – "+route.B.Site.Name);
                shoulders.AddComponent<MeshFilter>().sharedMesh=shoulderMesh;
                var shoulderRenderer=shoulders.AddComponent<MeshRenderer>();
                shoulderRenderer.sharedMaterial=WorldVisuals.SplineSurfaceBase;
                WorldVisuals.ApplySurface(shoulderRenderer,WorldVisuals.Surface.Soil);
                WorldVisuals.SetColor(shoulderRenderer,Color.Lerp(Palette[route.A.Site.Chapter-1],
                    new Color(.25f,.24f,.21f),.75f));
                shoulderRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                shoulders.transform.SetParent(sectorRoot,false);
                // Broken centre markings identify major routes without adding colliders.
                if(inter && !WorldRenderRange.LegacyMode)
                {
                    for(float distance=12f;distance<centerline.Length-12f;distance+=24f)
                    {
                        Vector3 point=RoadSplineMesh.Sample(centerline,distance,out Vector3 tangent);
                        point.y=RoadTerrainHeight(point.x,point.z)+.073f;
                        var marking=WorldGenerator.Primitive(PrimitiveType.Cube,"Fahrbahnmarkierung",point,
                            new Vector3(.16f,.012f,7f),new Color(.58f,.57f,.44f));
                        marking.transform.rotation=Quaternion.LookRotation(tangent,Vector3.up);
                        marking.GetComponent<Collider>().enabled=false;
                        marking.transform.SetParent(sectorRoot,true);
                    }
                }
                if(inter)
                {
                    for(float distance=45f;distance<centerline.Length-45f;distance+=45f)
                    {
                        Vector3 point=RoadSplineMesh.Sample(centerline,distance,out Vector3 tangent);
                        Vector3 side=Vector3.Cross(Vector3.up,tangent);
                        point+=side*(half+1.5f);
                        if(Current.Places.Any(p=>Vector2.Distance(new Vector2(point.x,point.z),new Vector2(p.Site.Position.x,p.Site.Position.z))<40f))continue;
                        if(Current.Settlements.Any(t=>Vector2.Distance(new Vector2(point.x,point.z),new Vector2(t.Center.x,t.Center.z))<42f))continue;
                        point.y=RoadTerrainHeight(point.x,point.z)+1.05f;
                        var post=WorldGenerator.Primitive(PrimitiveType.Cube,"Fernwegmarkierung",point,new Vector3(.22f,1.1f,.22f),Palette[route.B.Site.Chapter-1]);
                        post.GetComponent<Collider>().enabled=false;post.transform.SetParent(sectorRoot,true);
                    }
                }
            }
            foreach(Place place in Current.Places)
            {
                var directions=new List<Vector2>();
                var widths=new List<float>();
                foreach(Route route in Current.Routes)
                {
                    Vector3 direction;
                    if(route.A==place&&route.Centerline.Points!=null)
                        direction=route.Centerline.Points[1]-route.Centerline.Points[0];
                    else if(route.B==place&&route.Centerline.Points!=null)
                        direction=route.Centerline.Points[route.Centerline.Points.Length-2]-
                            route.Centerline.Points[route.Centerline.Points.Length-1];
                    else continue;
                    direction.y=0f;
                    if(direction.sqrMagnitude<1e-6f)continue;
                    directions.Add(new Vector2(direction.x,direction.z).normalized);
                    widths.Add(route.HalfWidth);
                }
                if(directions.Count<2)continue;
                if(directions.Count==2&&Vector2.Dot(directions[0],directions[1])<-.94f)continue;
                Vector3 center=place.Site.Position;
                Mesh junctionMesh;
                try{junctionMesh=RoadSplineMesh.BuildJunction(center,directions,widths,RoadTerrainHeight,.075f);}
                catch(ArgumentException exception)
                {
                    Debug.LogWarning($"Road junction omitted at {place.Site.Name}: {exception.Message}");
                    continue;
                }
                var junction=new GameObject("Triangulierte Straßenkreuzung "+place.Site.Name);
                junction.AddComponent<MeshFilter>().sharedMesh=junctionMesh;
                var renderer=junction.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=WorldVisuals.SplineSurfaceBase;
                WorldVisuals.ApplySurface(renderer,WorldVisuals.Surface.Asphalt);
                WorldVisuals.SetColor(renderer,Color.white);
                WorldVisuals.SetRoadMarkings(renderer,false);
                junction.AddComponent<MeshCollider>().sharedMesh=junctionMesh;
                Vector2Int sector=new Vector2Int(Mathf.FloorToInt(center.x/240f),Mathf.FloorToInt(center.z/240f));
                if(!roadSectors.TryGetValue(sector,out Transform sectorRoot))
                {
                    sectorRoot=new GameObject("Straßenabschnitt "+sector).transform;
                    sectorRoot.SetParent(parent,false);
                    roadSectors.Add(sector,sectorRoot);
                }
                junction.transform.SetParent(sectorRoot,false);
            }
            foreach (Transform sector in roadSectors.Values) WorldRenderRange.Instance?.Register(sector);
            foreach (var town in Current.Settlements)
            {
                var anchor=Current.Places.Single(p=>p.Site.Chapter==town.Chapter &&
                    Vector3.Distance(p.Site.Position,town.Center)<60f &&
                    (p.Site.Name.Contains("Siedlung")||p.Site.Name=="Schichthaus"||p.Site.Name=="Wintergarten"||p.Site.Name=="Atemgarten"));
                Vector3 a=anchor.Site.Position,b=town.Center;
                RoadCenterline access=RoadSplineMesh.Resample(a,b,0f,RoadTerrainHeight,1f,.035f);
                Mesh accessMesh=RoadSplineMesh.BuildSurface(access,2.5f,.055f,RoadTerrainHeight);
                var road=new GameObject("Zufahrt "+town.Name);
                road.AddComponent<MeshFilter>().sharedMesh=accessMesh;
                var renderer=road.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=WorldVisuals.SplineSurfaceBase;
                WorldVisuals.ApplySurface(renderer,WorldVisuals.Surface.Asphalt);
                WorldVisuals.SetColor(renderer,Color.white);
                var collider=road.AddComponent<MeshCollider>();
                collider.sharedMesh=accessMesh;
                road.transform.SetParent(parent,false);
                WorldRenderRange.Instance?.Register(road.transform);
            }
            foreach (var place in Current.Places) Current.BuildSilhouette(parent, place);
            Physics.SyncTransforms();
            Current.BuildRegionalDetails(parent);
            BuildWorldBoundary(parent);
            Physics.SyncTransforms();
            Current.IndexLandscapeObstacles(parent);
            WildLandscapeStreamer.Install(parent,Current);
            WildlifePopulation.Install(parent,Current);
            AerialFauna.Install(parent,Current);
        }

        private static float RoadTerrainHeight(float x,float z) =>
            Height(x,z,out float height)?height:0f;

        private static void BuildWorldBoundary(Transform parent)
        {
            parent.gameObject.AddComponent<WorldBoundaryReturn>();
        }

        private static Material rockMaterial;
        private static readonly Mesh[] landscapeRocks=new Mesh[4];
        private static readonly float[] UndergrowthDensity={.90f,.42f,.28f,.82f,.92f};
        private readonly List<MeshCollider> terrainColliders=new List<MeshCollider>();
        private readonly Dictionary<Vector2Int,List<Collider>> landscapeObstacles=new Dictionary<Vector2Int,List<Collider>>();
        private static Vector2Int LandscapeBucket(float x,float z) => new Vector2Int(
            Mathf.FloorToInt((x-MinX)/LandscapeStreamingRules.SectorSize),
            Mathf.FloorToInt((z-MinZ)/LandscapeStreamingRules.SectorSize));

        // Preserve the original ground-ray exclusion of fixed roads/access roads and structures.
        // Snapshot only the immutable atlas collision geometry, before any streamed objects exist.
        private void IndexLandscapeObstacles(Transform parent)
        {
            foreach(var collider in parent.GetComponentsInChildren<Collider>())
            {
                if(!collider.enabled||collider.isTrigger||collider.attachedRigidbody||
                    (Physics.DefaultRaycastLayers&(1<<collider.gameObject.layer))==0||
                    (collider is MeshCollider mesh&&terrainColliders.Contains(mesh)))continue;
                Bounds bounds=collider.bounds;
                Vector2Int min=LandscapeBucket(bounds.min.x,bounds.min.z);
                Vector2Int max=LandscapeBucket(bounds.max.x,bounds.max.z);
                for(int z=Mathf.Max(0,min.y);z<=Mathf.Min(7,max.y);z++)
                for(int x=Mathf.Max(0,min.x);x<=Mathf.Min(9,max.x);x++)
                {
                    var key=new Vector2Int(x,z);
                    if(!landscapeObstacles.TryGetValue(key,out var bucket))
                        landscapeObstacles.Add(key,bucket=new List<Collider>());
                    bucket.Add(collider);
                }
            }
        }
        // Settlements are constructed after the atlas, before the first gameplay
        // frame. Index their authored permanent collision geometry as well, never
        // streamed wildlife, actors or vegetation.
        internal void IndexSettlementObstacles(Transform settlementRoot)
        {
            if(settlementRoot)IndexLandscapeObstacles(settlementRoot);
        }

        private static Mesh LandscapeRock(int variant)
        {
            int index=variant&3;
            Mesh cached=landscapeRocks[index];
            if(cached)return cached;
            const int sides=48,rings=24;
            float phase=index*2.399963f;
            float shapeHeight=index==0?.78f:index==1?1.24f:index==2?.92f:1.08f;
            float shapeWidth=index==0?1.12f:index==1?.84f:index==2?1.20f:.96f;
            float lean=index==1?-.06f:index==3?.12f:0f;
            var vertices=new List<Vector3>((rings-1)*sides+2);
            var uv=new List<Vector2>(vertices.Capacity);
            var indices=new List<int>(sides*(rings-1)*6);
            for(int ring=1;ring<rings;ring++)
            {
                float t=(float)ring/rings;
                float profile=Mathf.Pow(Mathf.Sin(Mathf.PI*t),.58f);
                float layer=1f+.07f*Mathf.Sin(t*38f+phase)+.035f*Mathf.Sin(t*83f+phase*.7f);
                for(int side=0;side<sides;side++)
                {
                    float angle=2f*Mathf.PI*side/sides;
                    float cosine=Mathf.Cos(angle),sine=Mathf.Sin(angle);
                    float broad=Mathf.PerlinNoise(cosine*1.6f+phase+8f,sine*1.6f+t*3.2f+12f);
                    float fine=Mathf.PerlinNoise(cosine*4f+phase*2f+19f,sine*4f+t*7f+7f);
                    float irregular=1f+.17f*Mathf.Sin(3f*angle+phase)+.09f*Mathf.Cos(5f*angle-2f*t+phase)
                        +.045f*Mathf.Sin(11f*angle+9f*t);
                    float strata=Mathf.Sin((t*11f+cosine*.19f+sine*.13f+phase*.11f)*Mathf.PI);
                    float ledge=Mathf.Pow(Mathf.Abs(strata),.38f);
                    float fracture=Mathf.Pow(Mathf.Abs(Mathf.Sin(3f*angle+phase+t*5f)),.22f);
                    float radius=profile*shapeWidth*.5f*irregular*layer*(1f+(ledge-.5f)*.12f-(1f-fracture)*.13f);
                    float height=(t-.5f)*shapeHeight+(broad-.5f)*Mathf.Sin(Mathf.PI*t)*.10f*shapeHeight+
                        .045f*Mathf.Sin(angle+phase)*Mathf.Sin(Mathf.PI*t)*shapeHeight;
                    Vector3 point=new Vector3(cosine*radius+lean*(t-.5f),height,sine*radius-lean*(t-.5f)*.8f);
                    vertices.Add(point);
                    uv.Add(new Vector2((float)side/sides,t));
                    if(ring>1)
                    {
                        int previous=(ring-2)*sides,current=(ring-1)*sides;
                        int a=previous+side,b=previous+(side+1)%sides;
                        int c=current+side,d=current+(side+1)%sides;
                        indices.Add(a);indices.Add(c);indices.Add(b);
                        indices.Add(b);indices.Add(c);indices.Add(d);
                    }
                }
            }
            int bottom=vertices.Count;
            vertices.Add(new Vector3(lean*-.5f,-shapeHeight*.5f,lean*.4f));
            uv.Add(new Vector2(.5f,0f));
            int top=vertices.Count;
            vertices.Add(new Vector3(lean*.5f,shapeHeight*.5f,-lean*.4f));
            uv.Add(new Vector2(.5f,1f));
            int lastRing=(rings-2)*sides;
            for(int side=0;side<sides;side++)
            {
                int next=(side+1)%sides;
                indices.Add(bottom);indices.Add(side);indices.Add(next);
                indices.Add(top);indices.Add(lastRing+next);indices.Add(lastRing+side);
            }
            if(vertices.Count!=(rings-1)*sides+2||indices.Count!=sides*(rings-1)*6)
                throw new InvalidOperationException("Strata rock topology does not match the closed 48x24 profile.");
            cached=new Mesh{name=$"Verwitterter Landschaftsfels {index}"};
            cached.SetVertices(vertices);cached.SetUVs(0,uv);cached.SetTriangles(indices,0);cached.RecalculateNormals();
            var rockNormals=cached.normals;
            var tangents=new Vector4[vertices.Count];
            for(int ring=0;ring<rings-1;ring++)
            for(int side=0;side<sides;side++)
            {
                int tangentIndex=ring*sides+side;
                float angle=(float)side/sides*Mathf.PI*2f;
                Vector3 tangent=Vector3.ProjectOnPlane(new Vector3(-Mathf.Sin(angle),0f,Mathf.Cos(angle)),rockNormals[tangentIndex]).normalized;
                tangents[tangentIndex]=new Vector4(tangent.x,tangent.y,tangent.z,1f);
            }
            tangents[bottom]=new Vector4(1f,0f,0f,1f);
            tangents[top]=new Vector4(1f,0f,0f,1f);
            cached.tangents=tangents;
            cached.RecalculateBounds();
            landscapeRocks[index]=cached;
            return cached;
        }

        private const float LandscapeRayTop=140f,LandscapeRayLength=280f;

        // A terrain-only query is independent of which neighbouring scenery is already resident.
        internal bool TryLandscapeGround(float x,float z,out RaycastHit hit)
        {
            hit=default;
            float best=LandscapeRayLength;
            bool found=false;
            var ray=new Ray(new Vector3(x,LandscapeRayTop,z),Vector3.down);
            foreach(var terrain in terrainColliders)
            {
                if(!terrain)continue;
                Bounds bounds=terrain.bounds;
                if(x<bounds.min.x-.01f||x>bounds.max.x+.01f||z<bounds.min.z-.01f||z>bounds.max.z+.01f)continue;
                if(terrain.Raycast(ray,out RaycastHit candidate,LandscapeRayLength)&&(!found||candidate.distance<best))
                {
                    hit=candidate;best=candidate.distance;found=true;
                }
            }
            if(found&&LandscapeObstructed(x,z,ray,best)){hit=default;return false;}
            return found;
        }

        private bool LandscapeObstructed(float x,float z,Ray ray,float best)
        {
            if(!landscapeObstacles.TryGetValue(LandscapeBucket(x,z),out var obstacles))return false;
            foreach(var blocker in obstacles)
            {
                if(!blocker||!blocker.enabled)continue;
                Bounds bounds=blocker.bounds;
                if(x<bounds.min.x||x>bounds.max.x||z<bounds.min.z||z>bounds.max.z)continue;
                if(blocker.Raycast(ray,out var obstruction,best)&&obstruction.distance<best-.001f)return true;
            }
            return false;
        }

        internal bool TryWildCell(int cellX,int cellZ,out float px,out float pz,out int region)
        {
            float x=LandscapeStreamingRules.Center(MinX,cellX);
            float z=LandscapeStreamingRules.Center(MinZ,cellZ);
            var random=new System.Random(unchecked(90217 ^ (cellX*73856093) ^ (cellZ*19349663)));
            px=Mathf.Clamp(x+(float)(random.NextDouble()-.5)*35f,MinX+1f,MaxX-1f);
            pz=Mathf.Clamp(z+(float)(random.NextDouble()-.5)*35f,MinZ+1f,MaxZ-1f);
            float h=Relief(px,pz,out _,out region);
            return !(px> -106f&&px<241f&&pz> -106f&&pz<241f)&&h>=2f;
        }

        internal IEnumerator BuildWildSolids(Transform root,int cellX,int cellZ)
        {
            if(!TryWildCell(cellX,cellZ,out float px,out float pz,out _))yield break;
            float x=LandscapeStreamingRules.Center(MinX,cellX);
            float z=LandscapeStreamingRules.Center(MinZ,cellZ);
            var q=new Vector2(px,pz);
            bool centerClear=!Places.Any(p=>Vector2.Distance(q,new Vector2(p.Site.Position.x,p.Site.Position.z))<90f)&&
                !Settlements.Any(t=>Vector2.Distance(q,new Vector2(t.Center.x,t.Center.z))<70f)&&
                !Routes.Any(r=>q.x>=r.Minimum.x-45f&&q.x<=r.Maximum.x+45f&&q.y>=r.Minimum.y-45f&&q.y<=r.Maximum.y+45f&&DistanceToRoute(q,r)<45f);
            if(!centerClear)yield break;
            float habitat=Mathf.PerlinNoise(px*.009f+37f,pz*.009f+19f);
            int samples=Mathf.Clamp(Mathf.RoundToInt(5f+habitat*11f),5,16);
            // Continuous forest patches span cell boundaries; finer noise creates clearings.
            var treeTrunks=new List<Vector3>();
            bool TreeSpacing(float tx,float tz,float size)
            {
                foreach(var prior in treeTrunks)
                {
                    float dx=tx-prior.x,dz=tz-prior.z,minimum=Mathf.Max(3f,(size+prior.y)*.9f);
                    if(dx*dx+dz*dz<minimum*minimum)return false;
                }
                treeTrunks.Add(new Vector3(tx,size,tz));
                return true;
            }
            for(int fz=0;fz<10;fz++)
            for(int fx=0;fx<10;fx++)
            {
                if(((fz*10+fx)&7)==0)yield return null;
                var forestRandom=new System.Random(unchecked(17431 ^ (cellX*73856093) ^ (cellZ*19349663) ^ ((fz*10+fx+1)*83492791)));
                float tx=x-45f+(fx+.2f+.6f*(float)forestRandom.NextDouble())*9f;
                float tz=z-45f+(fz+.2f+.6f*(float)forestRandom.NextDouble())*9f;
                if(tx<=MinX||tx>=MaxX||tz<=MinZ||tz>=MaxZ)continue;
                if(tx>-106f&&tx<241f&&tz>-106f&&tz<241f)continue;
                float broad=Mathf.PerlinNoise(tx*.0035f+71f,tz*.0035f+29f);
                float clearing=Mathf.PerlinNoise(tx*.018f+12f,tz*.018f+83f);
                float density=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.43f,.68f,broad));
                if(clearing<.28f||forestRandom.NextDouble()>density*.85f)continue;
                Relief(tx,tz,out _,out int forestRegion);
                bool forestHabitat=forestRegion==0||forestRegion==3;
                // Individual trees beside existing water, not a second forest biome.
                if(!forestHabitat)
                {
                    if(!SampleSurface(tx,tz,out var bank)||bank.Moisture<.53f||
                        bank.ShoreDistance<15f||bank.ShoreDistance>48f||bank.RoadMask>.08f||
                        forestRandom.NextDouble()>.28f)continue;
                }
                var fp=new Vector2(tx,tz);
                if(Places.Any(p=>Vector2.Distance(fp,new Vector2(p.Site.Position.x,p.Site.Position.z))<100f)||
                   Settlements.Any(t=>Vector2.Distance(fp,new Vector2(t.Center.x,t.Center.z))<80f)||
                   Routes.Any(r=>fp.x>=r.Minimum.x-55f&&fp.x<=r.Maximum.x+55f&&fp.y>=r.Minimum.y-55f&&fp.y<=r.Maximum.y+55f&&DistanceToRoute(fp,r)<55f))continue;
                if(WaterLandscape.Shore(tx,tz)<15f)continue;
                if(!TryLandscapeGround(tx,tz,out var forestHit))continue;
                if(forestHit.normal.y<.78f)continue;
                float treeSize=1.1f+2.2f*(float)forestRandom.NextDouble();
                if(TreeSpacing(tx,tz,treeSize))
                    VegetationGeometry.Tree(root,forestHit,treeSize,forestRandom.Next(8),forestRegion);
            }
            for(int i=0;i<samples;i++)
            {
                yield return null;
                var sampleRandom=new System.Random(unchecked(90217 ^ (cellX*73856093) ^ (cellZ*19349663) ^ ((i+1)*83492791)));
                // Spread large scenery across the habitat rather than one 12 m clump.
                float angleSample=i*2.39996323f+(float)sampleRandom.NextDouble()*.35f;
                float radiusSample=30f*Mathf.Sqrt((i+.5f)/samples);
                float sx=px+Mathf.Cos(angleSample)*radiusSample;
                float sz=pz+Mathf.Sin(angleSample)*radiusSample;
                if(sx<=MinX||sx>=MaxX||sz<=MinZ||sz>=MaxZ)continue;
                // Sample the actual terrain mesh rather than the continuous height function.
                if(!TryLandscapeGround(sx,sz,out var hit))continue;
                if(WaterLandscape.Shore(sx,sz)<10f)continue;
                if(hit.normal.y<.72f)continue;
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
                Transform Part(PrimitiveType shape,string name,Vector3 offset,Vector3 scale,Color color,WorldVisuals.Surface surface,int rockVariant=0)
                {
                    Vector3 position=hit.point+offset;
                    if(position.x<=MinX||position.x>=MaxX||position.z<=MinZ||position.z>=MaxZ)return null;
                    // Ground-level props follow the mesh at their own footprint, not the cluster centre.
                    if(name=="Verwitterter Fels"||name=="Mineralsplitter")
                    {
                        if(TryLandscapeGround(position.x,position.z,out var groundHit))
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
                        obj.GetComponent<MeshFilter>().sharedMesh=LandscapeRock(rockVariant);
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
                    if(TreeSpacing(sx,sz,size))VegetationGeometry.Tree(root, hit, size, sampleRandom.Next(8), region);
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
                    float regionalWidth=region==2?1.28f:region==4?.82f:region==0?.94f:1f;
                    float regionalHeight=region==2?1.15f:region==4?.72f:1f;
                    float spread=region==2?.48f:region==4?.31f:.38f;
                    for(int rock=0;rock<pieces;rock++)
                    {
                        float angle=rock*2.399963f+i+region*.47f;
                        float factor=rock==0?1f:.28f+(float)sampleRandom.NextDouble()*.35f;
                        Vector3 offset=new Vector3(Mathf.Cos(angle)*size*spread*rock,size*.23f*factor,Mathf.Sin(angle)*size*spread*rock);
                        Color stone=Color.Lerp(Palette[region]*.42f,Palette[region]*.68f,(float)sampleRandom.NextDouble());
                        int rockVariant=(region*3+cellX*5+cellZ*7+i*2+rock)&3;
                        Vector3 rockScale=new Vector3(size*1.35f*factor*regionalWidth,size*.85f*factor*regionalHeight,size*factor*regionalWidth);
                        var piece=Part(PrimitiveType.Cube,"Verwitterter Fels",offset,rockScale,stone,WorldVisuals.Surface.Rock,rockVariant);
                        if(!piece)continue;
                        float yaw=Mathf.Repeat(piece.position.x*17.31f+piece.position.z*9.73f,360f);
                        piece.rotation=Quaternion.FromToRotation(Vector3.up,hit.normal)*Quaternion.Euler(12f+rock*9f,yaw,rock*13f);
                    }
                }
            }
        }

        internal sealed class UndergrowthCounts
        {
            internal int GrassClumps,GrassBlades,Ferns,Shrubs,Flowers,OtherPlants;
            internal readonly int[] GrassByRegion=new int[5];
            internal readonly Vector3[] FirstGrassByRegion=new Vector3[5];
        }

        internal IEnumerator BuildWildUndergrowth(Transform root,int cellX,int cellZ,List<Mesh> ownedMeshes,
            int detailTier=LandscapeStreamingRules.FullDetail,UndergrowthCounts counts=null)
        {
            if(!TryWildCell(cellX,cellZ,out float px,out float pz,out int cellRegion))yield break;
            const int candidates=192;
            const int MaxVerticesPerMesh=60000;
            var random=new System.Random(unchecked(0x5EED31 ^ cellX*19349663 ^ cellZ*83492791));
            var geometry=new VegetationGeometry(0f,detailTier);
            var footprints=new List<Vector3>(candidates);
            for(int i=0;i<candidates;i++)
            {
                if((i&15)==0)yield return null;
                // Stratified candidates distribute plants across the entire habitat cell.
                int column=i%16,row=i/16;
                float sx=px+((column+(float)random.NextDouble())/16f-.5f)*82f;
                float sz=pz+((row+(float)random.NextDouble())/12f-.5f)*82f;
                if(sx<=MinX||sx>=MaxX||sz<=MinZ||sz>=MaxZ)continue;
                if(!TryLandscapeGround(sx,sz,out var hit))continue;
                if(WaterLandscape.Shore(sx,sz)<10f||hit.normal.y<.72f)continue;
                var footprint=new Vector2(sx,sz);
                if(Places.Any(p=>Vector2.Distance(footprint,new Vector2(p.Site.Position.x,p.Site.Position.z))<90f)||
                   Settlements.Any(t=>Vector2.Distance(footprint,new Vector2(t.Center.x,t.Center.z))<70f)||
                   Routes.Any(route=>footprint.x>=route.Minimum.x-45f&&footprint.x<=route.Maximum.x+45f&&
                       footprint.y>=route.Minimum.y-45f&&footprint.y<=route.Maximum.y+45f&&DistanceToRoute(footprint,route)<45f))continue;
                Relief(sx,sz,out _,out int region);
                float habitat=Mathf.PerlinNoise(sx*.009f+37f,sz*.009f+19f);
                float localHabitat=Mathf.PerlinNoise(sx*.027f+117f,sz*.027f+53f);
                float chance=Mathf.Clamp01(UndergrowthDensity[region]*Mathf.Lerp(.42f,1.32f,habitat)*
                    Mathf.Lerp(.68f,1f,localHabitat));
                if(random.NextDouble()>chance)continue;
                float scale=.82f+(float)random.NextDouble()*.60f;
                float angle=(float)random.NextDouble()*Mathf.PI*2f;
                float choice=(float)random.NextDouble();
                float shore=WaterLandscape.Shore(sx,sz);
                bool bank=shore<18f;
                bool shrub=region==0?choice<.24f:region==3?choice<.16f:region==4?choice<.18f:region==2&&choice>.95f;
                bool fern=!shrub&&((region==0&&choice<.50f)||(region==3&&choice<.42f)||(region==4&&choice<.44f)||(region==1&&choice>.82f));
                bool bankPlant=!shrub&&!fern&&bank&&choice>.62f;
                bool moss=!shrub&&!fern&&!bankPlant&&bank&&choice>.48f;
                bool ivy=!shrub&&!fern&&!bankPlant&&!moss&&((region==0||region==3)&&choice>.46f&&choice<.58f);
                bool herb=!shrub&&!fern&&!bankPlant&&!moss&&!ivy&&choice>.34f;
                float radius=(shrub?.62f:fern?.46f:bankPlant?.38f:bank?.30f:.24f)*scale;
                bool crowded=false;
                for(int existing=0;existing<footprints.Count;existing++)
                {
                    Vector3 previous=footprints[existing];
                    float separation=radius+previous.y;
                    float dx=sx-previous.x,dz=sz-previous.z;
                    if(dx*dx+dz*dz<separation*separation){crowded=true;break;}
                }
                if(crowded)continue;
                Vector3 local=new Vector3(sx-px,hit.point.y,sz-pz);
                if(shrub) geometry.ShrubVariant(local,scale,angle,((cellX+cellZ+i+region)%3+3)%3);
                else if(fern) geometry.Fern(local,scale,angle);
                else if(bankPlant) geometry.BankPlant(local,scale*.95f,angle,((cellX+i)%2+2)%2);
                else if(moss) geometry.MossPatch(local,scale*.9f,angle);
                else if(ivy) geometry.IvyGround(local,scale*.9f,angle);
                else if(herb) geometry.Herb(local,scale*.85f,angle,((cellX+i+region)%2+2)%2);
                else geometry.Wildflower(local,scale*.9f,angle,((cellX*3+cellZ*5+i+region)%5+5)%5);
                if(counts!=null)
                {
                    if(shrub)counts.Shrubs++;
                    else if(fern)counts.Ferns++;
                    else if(bankPlant||moss||ivy||herb)counts.OtherPlants++;
                    else counts.Flowers++;
                }
                if(geometry.VertexCount>=MaxVerticesPerMesh)
                {
                    FinishBatch(geometry);
                    yield return null;
                    geometry=new VegetationGeometry(0f,detailTier);
                }
                footprints.Add(new Vector3(sx,radius,sz));
            }
            // Continuous meadow coverage, independently sampled from the larger plants.
            // Each accepted sample is grounded on the actual terrain mesh.
            const int meadowGrid=64;
            for(int gz=0;gz<meadowGrid;gz++)
            for(int gx=0;gx<meadowGrid;gx++)
            {
                if(((gz*meadowGrid+gx)&31)==0)yield return null;
                // Only grass uses the exact owned cell footprint. Keep the existing
                // authored jitter for tree/rock and large-plant placement.
                float sx=LandscapeStreamingRules.StratumPosition(MinX,MaxX,cellX,meadowGrid,gx,random.NextDouble());
                float sz=LandscapeStreamingRules.StratumPosition(MinZ,MaxZ,cellZ,meadowGrid,gz,random.NextDouble());
                if(sx<=MinX||sx>=MaxX||sz<=MinZ||sz>=MaxZ||WaterLandscape.Shore(sx,sz)<4f||
                   !MeadowSample(sx,sz,out _,out float surfaceDensity))continue;
                Relief(sx,sz,out _,out int region);
                float habitat=Mathf.PerlinNoise(sx*.009f+37f,sz*.009f+19f);
                float patch=Mathf.PerlinNoise(sx*.065f+81f,sz*.065f+31f);
                float coverage=Mathf.Clamp01(UndergrowthDensity[region]*Mathf.Lerp(.3f,1.8f,habitat)*Mathf.Lerp(.5f,1.3f,patch));
                // Ground material coverage and geometry share the actual sampled surface.
                coverage*=Mathf.Lerp(.45f,1f,Mathf.Clamp01(surfaceDensity*1.6f));
                if(random.NextDouble()>coverage)continue;
                var q=new Vector2(sx,sz);
                if(Places.Any(p=>Vector2.Distance(q,new Vector2(p.Site.Position.x,p.Site.Position.z))<90f)||
                   Settlements.Any(t=>Vector2.Distance(q,new Vector2(t.Center.x,t.Center.z))<70f)||
                   Routes.Any(route=>q.x>=route.Minimum.x-9f&&q.x<=route.Maximum.x+9f&&
                       q.y>=route.Minimum.y-9f&&q.y<=route.Maximum.y+9f&&DistanceToRoute(q,route)<9f))continue;
                if(!TryLandscapeGround(sx,sz,out var hit)||
                    hit.normal.y<.78f)continue;
                Color grassColor=Color.Lerp(new Color(.35f,.34f,.16f),new Color(.23f,.43f,.12f),habitat);
                Vector3 local=new Vector3(sx-px,hit.point.y-.015f,sz-pz);
                for(int blade=0;blade<5;blade++)
                {
                    float angle=(float)random.NextDouble()*Mathf.PI*2f;
                    Vector3 direction=new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle));
                    float height=.12f+(float)random.NextDouble()*.24f;
                    geometry.GrassBlade(local+direction*.06f,Vector3.up*height+direction*height*.32f,
                        Vector3.Cross(Vector3.up,direction)*(.012f+height*.025f),grassColor);
                }
                if(counts!=null)
                {
                    if(counts.GrassByRegion[region]==0)counts.FirstGrassByRegion[region]=hit.point;
                    counts.GrassByRegion[region]++;
                    counts.GrassClumps++;
                    counts.GrassBlades+=5;
                }
                if(geometry.VertexCount>=MaxVerticesPerMesh)
                {
                    FinishBatch(geometry);
                    yield return null;
                    geometry=new VegetationGeometry(0f,detailTier);
                }
            }
            if(geometry.VertexCount>0)FinishBatch(geometry);

            void FinishBatch(VegetationGeometry batch)
            {
                var detail=new GameObject("Unterwuchs Region "+cellRegion);
                detail.transform.SetParent(root,false);
                detail.transform.position=new Vector3(px,0f,pz);
                var mesh=batch.Finish("Regionaler Unterwuchs Region "+cellRegion);
                ownedMeshes.Add(mesh);
                detail.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=detail.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=VegetationGeometry.MaterialForTier(detailTier);
                renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
                renderer.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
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
            float scarpWidth=Mathf.Min(.34f,1f-rockLine);
            float cliff = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rockLine, rockLine + scarpWidth, bank));
            float talus=Mathf.SmoothStep(rockLine-.18f,rockLine,bank)*(1f-cliff);
            float massif = Mathf.PerlinNoise(x * .0035f + 14f, z * .0035f + 53f);
            float highland = Mathf.InverseLerp(7f, 25f, amplitude);
            float foothill = floor * (.62f + .54f * massif + .18f * weathering);
            float rockFace = cliff * (.38f + .66f * highland);
            float ridgeNoise=1f-Mathf.Abs(2f*Mathf.PerlinNoise(x*.018f+74f,z*.018f+29f)-1f);
            float ruggedness=highland*ridgeNoise*.16f;
            float scree=highland*talus*.06f;
            return amplitude * (.025f + foothill + rockFace + floor*(ruggedness+scree));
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
            internal Vector3[] Vertices;
            internal Color[] GroundWeights,SecondaryWeights;
            internal float[] ForestFloorWeights,Moisture,RoadSurface,VegetationDensity,ShoreDistance;
            internal int Width, Rows;
            internal float Grid;
            internal Mesh Water;
            internal Material WaterMaterial;
            internal Texture2D Map;
        }

        internal static bool MeadowSample(float x, float z, out float height, out float density)
        {
            height = density = 0f;
            if(!SampleSurface(x,z,out WorldSurfaceSample sample))return false;
            height=sample.Height;
            density=sample.VegetationDensity;
            return LandscapeStreamingRules.MeadowGround(density,sample.RoadMask,sample.ShoreDistance,sample.Normal.y);
        }

        // The small eye-height meadow patches also cover mission/settlement areas.
        // Reject colliders higher than the terrain so grass is not drawn through
        // building floors, paved access paths, or authored landscape structures.
        internal static bool MeadowVisualSample(float x,float z,out float height,out float density)
        {
            height=density=0f;
            if(!SampleSurface(x,z,out WorldSurfaceSample sample))return false;
            height=sample.Height; density=sample.VegetationDensity;
            return MeadowVisualSample(x,z,sample);
        }

        internal static bool MeadowVisualSample(float x,float z,WorldSurfaceSample sample)
        {
            if(Current==null||!LandscapeStreamingRules.MeadowGround(sample.VegetationDensity,sample.RoadMask,sample.ShoreDistance,sample.Normal.y))return false;
            // The surface sampler already interpolates the actual terrain triangles.
            // Test only nearby indexed obstructions, avoiding a second terrain raycast
            // for every one of the hundreds of close-range patch candidates.
            float distance=LandscapeRayTop-sample.Height;
            return distance>0f&&!Current.LandscapeObstructed(x,z,
                new Ray(new Vector3(x,LandscapeRayTop,z),Vector3.down),distance);
        }

        public static bool Height(float x,float z,out float height)
        {
            height=0f;
            if(!SampleSurface(x,z,out WorldSurfaceSample sample))return false;
            height=sample.Height;
            return true;
        }

        public static bool SampleSurface(float x,float z,out WorldSurfaceSample sample)
        {
            sample=default;
            ReliefAssets land=cachedRelief;
            return land!=null&&WorldSurfaceSampler.TrySample(land.Vertices,land.GroundWeights,
                land.SecondaryWeights,land.ForestFloorWeights,land.Moisture,land.RoadSurface,
                land.VegetationDensity,land.ShoreDistance,land.Width,land.Rows,land.Grid,
                MinX,MinZ,x,z,out sample);
        }

        private static ReliefAssets cachedRelief;
        internal static int ReliefBuildCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRelief()
        {
            Shader.SetGlobalFloat("_AetherfallReferenceMaterialBlend",0f);
            ReliefBuildCount = 0;
            for(int i=0;i<landscapeRocks.Length;i++)
            {
                if(landscapeRocks[i])UnityEngine.Object.Destroy(landscapeRocks[i]);
                landscapeRocks[i]=null;
            }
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
            Shader.SetGlobalFloat("_AetherfallReferenceMaterialBlend",1f);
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
            var groundDetails=new GameObject("Local ground relief and litter");
            groundDetails.transform.SetParent(parent,false);
            groundDetails.AddComponent<GroundMicroDetail>();
            var root = new GameObject("Begehbares Gelände").transform;
            root.SetParent(parent, false);
            foreach (ReliefTile tile in cachedRelief.Tiles)
            {
                var chunk = new GameObject(tile.Mesh.name);
                chunk.transform.SetParent(root, false);
                chunk.AddComponent<MeshFilter>().sharedMesh = tile.Mesh;
                chunk.AddComponent<MeshRenderer>().sharedMaterials = tile.Materials;
                var terrainCollider=chunk.AddComponent<MeshCollider>();
                terrainCollider.sharedMesh = tile.Mesh;
                terrainColliders.Add(terrainCollider);
                WorldRenderRange.Instance?.Register(chunk.transform);
            }
        }

        private ReliefAssets CreateReliefAssets()
        {
            int columns = WorldRenderRange.LegacyMode?160:400;
            int rows = WorldRenderRange.LegacyMode?120:300;
            int tileSize = WorldRenderRange.LegacyMode?40:100;
            float grid = WorldRenderRange.LegacyMode?15f:6f;
            int width = columns + 1;
            var vertices = new Vector3[width * (rows + 1)];
            var colors = new Color[vertices.Length];
            var normals = new Vector3[vertices.Length];
            var coastal = new float[vertices.Length];
            var shore = new float[vertices.Length];
            var weights = new Color[vertices.Length];
            var baseGrassWeights = new float[vertices.Length];
            var secondaryWeights = new Color[vertices.Length];
            var forestFloorWeights = new float[vertices.Length];
            var moistureValues = new float[vertices.Length];
            var developed = new float[vertices.Length];
            var roadSurface = new float[vertices.Length];
            var regions = new byte[vertices.Length];
            var erosionProtection = new float[vertices.Length];
            var erosionBlend = new float[vertices.Length];
            var materialTransport = new float[vertices.Length];
            var mapPixels = new Color[vertices.Length];
            for (int z = 0; z <= rows; z++)
            for (int x = 0; x <= columns; x++)
            {
                int index = z * width + x;
                float wx = MinX + x * grid;
                float wz = MinZ + z * grid;
                float height = Relief(wx, wz, out Color color, out int region, out coastal[index], out float nearestSite);
                regions[index]=(byte)region;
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
                    // Road coverage is independent of settlement disturbance.
                    if(wx<route.Minimum.x-18f||wx>route.Maximum.x+18f||
                       wz<route.Minimum.y-18f||wz>route.Maximum.y+18f)continue;
                    float distance=DistanceToRoute(groundPoint,route);
                    float halfWidth=route.A.Site.Chapter!=route.B.Site.Chapter?4.5f:3f;
                    roadSurface[index]=Mathf.Max(roadSurface[index],1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(halfWidth,halfWidth+2f,distance)));
                    disturbance=Mathf.Max(disturbance,1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(5f,18f,distance)));
                }
                developed[index]=disturbance;
                shore[index] = WaterLandscape.Shore(wx,wz);
                erosionBlend[index]=WorldSurfaceSampler.ReferenceBlend(wx,wz);
                erosionProtection[index]=roadSurface[index]>.02f||developed[index]>.12f||shore[index]<8f?1f:0f;
                height = WaterLandscape.Bed(height+.5f,WaterLandscape.WaterLevel(wx,wz),shore[index])-.5f;
                vertices[index] = new Vector3(wx, .5f + height, wz);
                // Continuous macro-scale erosion and vegetation tint, independent of tile boundaries.
                float macro = Mathf.PerlinNoise(wx*.021f+71f,wz*.021f+39f);
                float fine = Mathf.PerlinNoise(wx*.047f+13f,wz*.047f+83f);
                float exposed = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(2f,18f,height));
                Color soil = color * Mathf.Lerp(.83f,1.17f,macro);
                Color stone = Color.Lerp(color,new Color(.37f,.35f,.32f),.32f);
                colors[index] = Color.Lerp(soil,stone,exposed*Mathf.SmoothStep(0f,1f,fine)*.55f);
                colors[index] = Color.Lerp(colors[index],new Color(.30f,.29f,.26f),developed[index]*.55f);
                colors[index].a = 1f;
                float contourDistance=Mathf.Abs(Mathf.Repeat(height+2f,4f)-2f);
                float contour=height>.5f?Mathf.Lerp(.82f,1f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.15f,.85f,contourDistance))):1f;
                mapPixels[index] = Color.Lerp(color * .72f, color * 1.35f, Mathf.Clamp01(height / 22f)) * contour;
                mapPixels[index] = Color.Lerp(mapPixels[index],new Color(.42f,.39f,.33f),disturbance*.35f);
                mapPixels[index].a = 1f;
            }

            var erosionHeights=new float[vertices.Length];
            for(int i=0;i<vertices.Length;i++)erosionHeights[i]=vertices[i].y;
            if(!WorldSurfaceSampler.ApplyConservativeErosion(erosionHeights,erosionProtection,erosionBlend,
                materialTransport,width,rows,grid))
                throw new InvalidOperationException("Buffered reference-sector erosion produced an invalid terrain state.");
            for(int i=0;i<vertices.Length;i++)vertices[i].y=erosionHeights[i];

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
                moistureValues[i]=moisture;
                float stone = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.96f, .72f, normals[i].y));
                float sand = coastal[i] * (1f - Mathf.InverseLerp(2f, 10f, p.y))
                    * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.22f, .55f, 1f - moisture));
                sand = Mathf.Max(sand,1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,12f,shore[i])));
                float meadowClimate = Mathf.PerlinNoise(p.x*.0045f+113f,p.z*.0045f+29f);
                float grass = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.34f, .69f, moisture*.72f+meadowClimate*.28f));
                grass *= 1f-developed[i];
                float inland = (1f - stone) * (1f - sand);
                Vector4 groundWeights=new Vector4(inland*(1f-grass),(1f-stone)*sand,inland*grass,stone);
                baseGrassWeights[i]=groundWeights.z;
                float transportedSediment=materialTransport[i]*4f;
                // Trade coverage between families rather than layering every secondary on top of full grass.
                // All fields are global-coordinate functions and leave the authored heights untouched.
                float patches=Mathf.PerlinNoise(p.x*.035f+61f,p.z*.035f+83f);
                float forestHabitat=(regions[i]==0||regions[i]==3)?.95f:.18f;
                float forestFactor=forestHabitat*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.42f,.72f,moisture))*
                    Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.30f,.65f,patches))*(1f-developed[i]);
                float forestFloor=groundWeights.z*forestFactor;
                groundWeights.z-=forestFloor;
                float damp=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.53f,.82f,moisture));
                float mud=groundWeights.x*Mathf.Clamp01(damp*.86f+Mathf.Max(0f,transportedSediment)*.08f)*
                    Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.75f,.99f,normals[i].y));
                groundWeights.x-=mud;
                float moss=groundWeights.w*damp*(1f-developed[i])*Mathf.Clamp01(patches*1.35f);
                groundWeights.w-=moss;
                float gravel=groundWeights.w*Mathf.Clamp01((1f-moisture)*.78f+Mathf.Max(0f,-transportedSediment)*.04f);
                groundWeights.w-=gravel;
                float shoulder=groundWeights.x*developed[i]*(1f-roadSurface[i])*.62f;
                groundWeights.x-=shoulder;gravel+=shoulder;
                SurfaceMaterialWeights normalized=WorldSurfaceSampler.NormalizeWeights(
                    new SurfaceMaterialWeights(groundWeights,new Vector4(mud,gravel,moss,roadSurface[i]),forestFloor));
                weights[i]=new Color(normalized.Ground.x,normalized.Ground.y,
                    normalized.Ground.z,normalized.Ground.w);
                secondaryWeights[i]=new Color(normalized.Secondary.x,normalized.Secondary.y,
                    normalized.Secondary.z,normalized.Secondary.w);
                forestFloorWeights[i]=normalized.ForestFloor;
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


            var assets = new ReliefAssets
            {
                Width=width,Rows=rows,Grid=grid,Vertices=vertices,GroundWeights=weights,
                SecondaryWeights=secondaryWeights,ForestFloorWeights=forestFloorWeights,
                Moisture=moistureValues,RoadSurface=roadSurface,ShoreDistance=shore,
                VegetationDensity=new float[vertices.Length]
            };
            for (int i=0;i<vertices.Length;i++)
                assets.VegetationDensity[i]=baseGrassWeights[i]*Mathf.InverseLerp(.55f,1.3f,vertices[i].y)*
                    Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(2f,9f,shore[i]));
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
            var material = new Material(Resources.Load<Shader>("GroundSurface"));
            material.mainTexture = ground;
            GroundMaterialLibrary.Bind(material);
            if (!WorldRenderRange.LegacyMode) material.EnableKeyword("GROUND_BUMP");
            assets.Materials[0] = material;

            for (int z = 0; z < rows; z += tileSize)
            for (int x = 0; x < columns; x += tileSize)
                assets.Tiles.Add(CreateTile(x,z,tileSize,width,vertices,normals,weights,secondaryWeights,
                    forestFloorWeights,roadSurface,assets.Materials[0]));
            return assets;
        }

        private static ReliefTile CreateTile(int startX, int startZ, int size, int gridWidth,
            Vector3[] baseVertices,Vector3[] baseNormals,Color[] baseColors,Color[] secondaryWeights,
            float[] forestFloorWeights,float[] roadSurface,Material groundMaterial)
        {
            int side = size + 1;
            var vertices = new Vector3[side * side];
            var normals = new Vector3[vertices.Length];
            var colors = new Color[vertices.Length];
            var surfaceData=new Vector2[vertices.Length];
            var secondaryFirstData=new Vector2[vertices.Length];
            var secondarySecondData=new Vector2[vertices.Length];
            var triangles = new List<int>(size * size * 6);

            for (int z = 0; z <= size; z++)
            for (int x = 0; x <= size; x++)
            {
                int source = (startZ + z) * gridWidth + startX + x;
                int index = z * side + x;
                Vector3 vertex = vertices[index] = baseVertices[source];
                normals[index] = baseNormals[source];
                Color materialWeights=baseColors[source];
                // Ground materials apply globally; only erosion and vegetation remain reference-gated.
                colors[index]=new Color(materialWeights.r,materialWeights.g,materialWeights.b,1f);
                surfaceData[index]=new Vector2(roadSurface[source],forestFloorWeights[source]);
                Color secondary=secondaryWeights[source];
                secondaryFirstData[index]=new Vector2(secondary.r,secondary.g);
                secondarySecondData[index]=new Vector2(secondary.b,secondary.a);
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
            mesh.SetUVs(1,surfaceData);
            mesh.SetUVs(2,secondaryFirstData);
            mesh.SetUVs(3,secondarySecondData);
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

        private void BuildRegionalDetails(Transform parent)
        {
            var root = new GameObject("Regionale Details").transform;
            root.SetParent(parent, false);

            // Clearance limits: routes 35 m, settlements 60 m, mission sites 70 m,
            // silhouettes 75 m and prop-to-prop separation 18 m.
            // Terrain candidates stay at least 10 m from shore, above 2 m relief and below 44 degrees slope.
            // LOD: props more than 180 m from the nearest route use 50% scale and no shadows.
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
                    if (zone < 0 || zone > 4 || h < 2f || WaterLandscape.Shore(wx,wz)<10f) continue;
                    if(!Physics.Raycast(new Vector3(wx,70f,wz),Vector3.down,out var groundHit,70f,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                    if(!groundHit.collider.name.StartsWith("Geländekachel")||groundHit.normal.y<.72f)continue;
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

                    Vector3 pos = groundHit.point;
                    Color tint = Palette[zone];

                    // Deterministic seed from world position (stable across sessions)
                    int seed = (int)(wx * 1000f + wz) ^ (zone * 100000);
                    System.Random rng = new System.Random(seed);
                    int propType = rng.Next(0, 4); // 4 variants per biome

                    void AddProp(PrimitiveType shape, string name, Vector3 size, float yOffset, float shade, float rotY = 0f, bool castShadow = true)
                    {
                        var obj = WorldGenerator.Primitive(shape, name, pos + new Vector3(0, yOffset, 0), size, tint * shade);
                        obj.name = $"Regionaldetail_{zone}_{worldPlaced}_{name}";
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
                        WorldRenderRange.Instance?.Register(obj.transform);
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
            WildLandscapeStreamer.Instance?.EnsureSolidsNear(town.Center);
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
