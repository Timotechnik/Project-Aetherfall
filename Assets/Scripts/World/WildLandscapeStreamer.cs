using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using Aetherfall.Campaign;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.World
{
    // One owner for all transient scenery. Unity mesh/collider operations stay on the main thread.
    [DefaultExecutionOrder(-200)]
    public sealed class WildLandscapeStreamer : MonoBehaviour
    {
        private sealed class Stage
        {
            internal Transform Root;
            internal IEnumerator Work;
            internal readonly List<Mesh> OwnedMeshes = new List<Mesh>();
            internal bool Ready;
            internal int Tier=-1;
            internal WorldAtlas.UndergrowthCounts Counts;
        }

        private sealed class Cell
        {
            internal int X, Z, Region;
            internal float CX, CZ, Distance, ViewDistance;
            internal Transform Sector;
            internal readonly Stage Solid = new Stage();
            // The currently visible detail and at most one hidden replacement.
            internal Stage Detail = new Stage();
            internal Stage PendingDetail = new Stage();
            internal int WantedTier=LandscapeStreamingRules.FullDetail;
        }

        public static WildLandscapeStreamer Instance { get; private set; }
        private readonly List<Cell> cells = new List<Cell>();
        private WorldAtlas atlas;
        private Cell runningSolid, runningDetail;
        private readonly Stopwatch timer = new Stopwatch();
        private bool legacy;
        public int ResidentCells
        {
            get
            {
                int count=0;
                foreach(var cell in cells)if(cell.Solid.Root||cell.Detail.Root||cell.PendingDetail.Root)count++;
                return count;
            }
        }

        internal static void Install(Transform parent, WorldAtlas atlas)
        {
            var root=new GameObject("Wildlandschaft – Sektorstreaming");
            root.transform.SetParent(parent,false);
            var streamer=root.AddComponent<WildLandscapeStreamer>();
            streamer.atlas=atlas;
            streamer.legacy=WorldRenderRange.LegacyMode;
            Instance=streamer;
            var sectors=new Dictionary<Vector2Int,Transform>();
            for(int z=0;z<LandscapeStreamingRules.Count(WorldAtlas.MinZ,WorldAtlas.MaxZ);z++)
            for(int x=0;x<LandscapeStreamingRules.Count(WorldAtlas.MinX,WorldAtlas.MaxX);x++)
            {
                if(!atlas.TryWildCell(x,z,out _,out _,out int region))continue;
                var key=new Vector2Int(LandscapeStreamingRules.Sector(x),LandscapeStreamingRules.Sector(z));
                if(!sectors.TryGetValue(key,out Transform sector))
                {
                    sector=new GameObject($"Wildsektor {key.x}_{key.y}").transform;
                    sector.SetParent(root.transform,false);
                    sectors.Add(key,sector);
                }
                streamer.cells.Add(new Cell {
                    X=x,Z=z,Region=region,Sector=sector,
                    CX=LandscapeStreamingRules.Center(WorldAtlas.MinX,x),
                    CZ=LandscapeStreamingRules.Center(WorldAtlas.MinZ,z)
                });
            }
        }

        private static float Distance(Cell cell,Vector3 position) =>
            LandscapeStreamingRules.DistanceSquared(position.x,position.z,cell.CX,cell.CZ);

        internal bool IsStreamedCollider(Collider collider) => collider && collider.transform.IsChildOf(transform);

        internal bool SolidsReadyAt(Vector3 position)
        {
            foreach(var cell in cells)
                if(!cell.Solid.Ready&&LandscapeStreamingRules.Within(Distance(cell,position),0f))return false;
            return true;
        }

        private void Begin(Cell cell,bool detail,Stage stage=null,int tier=LandscapeStreamingRules.FullDetail)
        {
            stage=stage??(detail?cell.Detail:cell.Solid);
            if(stage.Ready||stage.Work!=null)return;
            var root=new GameObject($"Wildlandschaft {cell.X}_{cell.Z} "+(detail?"Unterwuchs":"Festkörper"));
            root.SetActive(false);
            root.transform.SetParent(cell.Sector,false);
            stage.Root=root.transform;
            stage.Tier=tier;
#if UNITY_EDITOR
            stage.Counts=detail?new WorldAtlas.UndergrowthCounts():null;
#endif
            stage.Work=detail
                ? atlas.BuildWildUndergrowth(stage.Root,cell.X,cell.Z,stage.OwnedMeshes,tier,stage.Counts)
                : atlas.BuildWildSolids(stage.Root,cell.X,cell.Z);
        }

        private static void ClearWork(Stage stage)
        {
            (stage.Work as IDisposable)?.Dispose();
            stage.Work=null;
        }

        private bool Step(Cell cell,bool detail,Stage stage=null,int tier=LandscapeStreamingRules.FullDetail,bool publish=true)
        {
            stage=stage??(detail?cell.Detail:cell.Solid);
            if(stage.Ready)return true;
            Begin(cell,detail,stage,tier);
            try
            {
                if(stage.Work.MoveNext())return false;
                ClearWork(stage);
                if(stage.Root.childCount==0)
                {
                    Release(stage);
                    stage.Ready=true; // Cache empty cells; they require no allocations on later visits.
                    stage.Tier=tier;
                    return true;
                }
                if(publish)Activate(stage);
                stage.Ready=true;
                return true;
            }
            catch
            {
                Release(stage);
                throw;
            }
        }

        private void Activate(Stage stage)
        {
            if(!stage.Root)return;
            stage.Root.gameObject.SetActive(true);
            WorldRenderRange.Instance?.Register(stage.Root,stage.OwnedMeshes.Count>0
                ? LandscapeStreamingRules.DetailVisibleRadius(legacy)
                : LandscapeStreamingRules.VisibleRadius(legacy));
        }

        private bool StepDetail(Cell cell,bool immediate=false)
        {
            Stage replacement=cell.PendingDetail;
            if(!Step(cell,true,replacement,cell.WantedTier,false))return false;
            // Publish only after all mesh batches are complete. Until then every
            // renderer in the replacement hierarchy was inactive and unregistered.
            try{Activate(replacement);}
            catch{Release(replacement,immediate);throw;}
            Stage previous=cell.Detail;
            Release(previous,immediate);
            cell.Detail=replacement;
            cell.PendingDetail=previous; // Reuse the cleared stage object.
            return true;
        }

        private static bool NeedsDetail(Cell cell) =>
            LandscapeStreamingRules.NeedsUndergrowth(cell.Detail.Ready,!cell.Detail.Root,
                cell.Detail.Tier,cell.WantedTier);

        private void Complete(Cell cell,bool detail)
        {
            while(!Step(cell,detail)) { }
            if(!detail&&runningSolid==cell)runningSolid=null;
        }

        private static void DisposeObject(UnityEngine.Object item,bool immediate)
        {
            if(!item)return;
#if UNITY_EDITOR
            if(immediate||!Application.isPlaying){UnityEngine.Object.DestroyImmediate(item);return;}
#endif
            UnityEngine.Object.Destroy(item);
        }

        private static void Release(Stage stage,bool immediate=false)
        {
            ClearWork(stage);
            if(stage.Root)
            {
                WorldRenderRange.Instance?.Unregister(stage.Root);
                stage.Root.gameObject.SetActive(false);
                DisposeObject(stage.Root.gameObject,immediate);
            }
            stage.Root=null;
            // Only unique cell meshes are owned here. Cached trees, rocks and materials survive.
            foreach(var mesh in stage.OwnedMeshes)DisposeObject(mesh,immediate);
            stage.OwnedMeshes.Clear();
            stage.Ready=false;
            stage.Tier=-1;
            stage.Counts=null;
        }

        // Called before checkpoint collision resolution and before movement after a large relocation.
        internal void EnsureSolidsNear(Vector3 position)
        {
            bool changed=false;
            foreach(var cell in cells)
            {
                if(cell.Solid.Ready||!LandscapeStreamingRules.Urgent(Distance(cell,position)))continue;
                Complete(cell,false);
                changed=true;
            }
            if(changed)Physics.SyncTransforms();
        }

        private Cell Next(bool detail)
        {
            Cell best=null;
            foreach(var cell in cells)
            {
                if(detail ? !NeedsDetail(cell)||!LandscapeStreamingRules.RequestDetail(cell.ViewDistance,legacy)
                          : cell.Solid.Ready||!LandscapeStreamingRules.Request(cell.Distance,legacy))continue;
                // Detail is only published after solid scenery for the same cell is available.
                if(detail&&!cell.Solid.Ready)continue;
                if(best==null||(detail?cell.ViewDistance<best.ViewDistance:cell.Distance<best.Distance))best=cell;
            }
            return best;
        }

        private void Update()
        {
            var player=PlayerController.Instance;
            if(!player)return;
            Vector3 position=player.transform.position;
            Vector3 eye=player.playerCamera?player.playerCamera.transform.position:position;
            EnsureSolidsNear(position);
            foreach(var cell in cells)
            {
                cell.Distance=Distance(cell,position);
                cell.ViewDistance=Mathf.Min(cell.Distance,Distance(cell,eye));
                if(!LandscapeStreamingRules.Retain(cell.Distance,legacy))
                {
                    // Empty cells can stay memorised, but no real objects or unique meshes survive eviction.
                    if(cell.PendingDetail.Root||cell.PendingDetail.Work!=null)Release(cell.PendingDetail);
                    if(runningDetail==cell)runningDetail=null;
                    if(cell.Detail.Root||cell.Detail.Work!=null)Release(cell.Detail);
                    if(cell.Solid.Root||cell.Solid.Work!=null)Release(cell.Solid);
                    continue;
                }
                // A close camera cannot display a lower tier merely because its player
                // root is farther away. The collision prefetch remains player-based.
                float viewDistance=cell.ViewDistance;
                if(!LandscapeStreamingRules.RetainDetail(viewDistance,legacy))
                {
                    if(cell.PendingDetail.Root||cell.PendingDetail.Work!=null)Release(cell.PendingDetail);
                    if(cell.Detail.Root||cell.Detail.Work!=null)Release(cell.Detail);
                    if(runningDetail==cell)runningDetail=null;
                    continue;
                }
                int current=cell.PendingDetail.Work!=null?cell.PendingDetail.Tier:cell.Detail.Tier;
                cell.WantedTier=LandscapeStreamingRules.UndergrowthTier(viewDistance,current,legacy);
                if(cell.Detail.Ready&&!cell.Detail.Root)cell.Detail.Tier=cell.WantedTier;
                if(cell.PendingDetail.Work!=null&&cell.PendingDetail.Tier!=cell.WantedTier)
                {
                    Release(cell.PendingDetail);
                    if(runningDetail==cell)runningDetail=null;
                }
            }
            if(runningSolid!=null&&!LandscapeStreamingRules.Request(runningSolid.Distance,legacy))
            {
                if(!runningSolid.Solid.Ready)Release(runningSolid.Solid);
                runningSolid=null;
            }
            if(runningDetail!=null&&(!LandscapeStreamingRules.RequestDetail(runningDetail.ViewDistance,legacy)||!NeedsDetail(runningDetail)))
            {
                Release(runningDetail.PendingDetail);
                runningDetail=null;
            }
            // Do not wait for a distant mesh rebuild when an urgently close cell
            // needs its authored tessellation. Keep the distant visible tier.
            if(runningDetail!=null)
            {
                Cell nearer=Next(true);
                if(nearer!=null&&nearer!=runningDetail&&
                    LandscapeStreamingRules.PreemptUndergrowth(runningDetail.ViewDistance,nearer.ViewDistance))
                {
                    Release(runningDetail.PendingDetail);
                    runningDetail=nearer;
                }
            }

            // At most one unfinished job per stage. The cap bounds work slices, not indivisible
            // mesh upload/cooking time; urgent collision reconstruction deliberately overrides it.
            timer.Restart();
            double budgetMs=legacy?2.0:4.0;
            bool physicsChanged=false;
            for(int slices=0;LandscapeStreamingRules.Continue(slices,timer.Elapsed.TotalMilliseconds,budgetMs);slices++)
            {
                if(runningSolid==null)runningSolid=Next(false);
                if(runningDetail==null)runningDetail=Next(true);
                if(runningSolid==null&&runningDetail==null)break;
                bool detail=runningSolid==null||(runningDetail!=null&&
                    LandscapeStreamingRules.Priority(runningDetail.ViewDistance,true)<
                    LandscapeStreamingRules.Priority(runningSolid.Distance,false));
                if(detail)
                {
                    if(StepDetail(runningDetail))runningDetail=null;
                }
                else if(Step(runningSolid,false))
                {
                    runningSolid=null;
                    physicsChanged=true;
                }
            }
            if(physicsChanged)Physics.SyncTransforms();
        }

        private void OnDestroy()
        {
            foreach(var cell in cells)
            {
                Release(cell.PendingDetail);
                Release(cell.Detail);
                Release(cell.Solid);
            }
            cells.Clear();
            if(Instance==this)Instance=null;
        }

        // A temporary residency scope is separate from movement-driven streaming. The map
        // needs actual distant tree/rock silhouettes, but blade-level detail is subpixel at
        // its 1024x768 overview. At most one map tile's extra solids are loaded at a time.
        private sealed class CaptureScope : IDisposable
        {
            private readonly List<Stage> temporary=new List<Stage>();
            private readonly List<Transform> hiddenDetails=new List<Transform>();
            private readonly bool immediate;
            internal CaptureScope(bool immediate=false){this.immediate=immediate;}
            internal void Keep(Stage stage)=>temporary.Add(stage);
            internal void Track(Stage stage){if(!stage.Ready&&stage.Work==null)temporary.Add(stage);}
            internal void HideDetail(Stage stage)
            {
                if(!stage.Ready||!stage.Root||!stage.Root.gameObject.activeSelf)return;
                hiddenDetails.Add(stage.Root);
                stage.Root.gameObject.SetActive(false);
            }
            public void Dispose()
            {
                for(int i=temporary.Count-1;i>=0;i--)
                {
                    Stage stage=temporary[i];
                    if(stage.Root||stage.Work!=null)Release(stage,immediate);
                }
                temporary.Clear();
                foreach(var detail in hiddenDetails)if(detail)detail.gameObject.SetActive(true);
                hiddenDetails.Clear();
                Physics.SyncTransforms();
            }
        }

        internal IDisposable PrepareAtlasTile(Vector3 center,float halfWidth,float halfDepth)
        {
            var scope=new CaptureScope();
            try
            {
                foreach(var cell in cells)
                {
                    scope.HideDetail(cell.Detail);
                    if(!LandscapeStreamingRules.TileIntersects(cell.CX,cell.CZ,center.x,center.z,halfWidth,halfDepth))continue;
                    scope.Track(cell.Solid);
                    Complete(cell,false);
                }
                Physics.SyncTransforms();
                return scope;
            }
            catch{scope.Dispose();throw;}
        }

#if UNITY_EDITOR
        // Explicit editor-only capture scope. Keep gameplay residency intact, build actual
        // reference cells in the requested region and release them even if capture fails.
        private Stage CaptureFullDetail(Cell cell,CaptureScope scope)
        {
            if(cell.Detail.Ready&&(!cell.Detail.Root||cell.Detail.Tier==LandscapeStreamingRules.FullDetail))
                return cell.Detail;
            var full=new Stage();
            scope.Keep(full);
            while(!Step(cell,true,full,LandscapeStreamingRules.FullDetail,false)) { }
            scope.HideDetail(cell.Detail);
            Activate(full);
            return full;
        }

        public IDisposable PrepareCaptureAt(Vector3 position,float radius)
        {
            var scope=new CaptureScope(true);
            try
            {
                foreach(var cell in cells)
                {
                    if(!LandscapeStreamingRules.Within(Distance(cell,position),radius))continue;
                    scope.Track(cell.Solid);Complete(cell,false);
                    CaptureFullDetail(cell,scope);
                }
                Physics.SyncTransforms();
                return scope;
            }
            catch{scope.Dispose();throw;}
        }

        // Whole-world acceptance walks ALL eligible runtime cells, not a few reference
        // meshes. Generate one hidden cell at a time; don't inflate live GPU memory or
        // disturb the normal gameplay residency/collision state.
        [Serializable] public sealed class SectorCoverage
        {
            public int x,z,terrainSamples,waterSamples,eligibleCells,emptyCells,solidMeshes,detailMeshes;
            public int trees,rocks,grassClumps,grassBlades,ferns,shrubs,flowers,otherPlants;
            public int[] treeSpeciesCounts=new int[EuropeanTreeRules.SpeciesCount];
            public int[] treeAgeCounts=new int[EuropeanTreeRules.AgeCount];
            public long solidVertices,detailVertices;
        }

        [Serializable] public sealed class WorldCoverage
        {
            public string mode,worldScene;
            public int gridCells,eligibleCells,generatedCells,terrainSamples,waterSamples;
            public int trees,rocks,grassClumps,grassBlades,ferns,shrubs,flowers,otherPlants;
            public int[] treeSpeciesCounts=new int[EuropeanTreeRules.SpeciesCount];
            public int[] treeAgeCounts=new int[EuropeanTreeRules.AgeCount];
            public string[] treeSpeciesNames=Enum.GetNames(typeof(EuropeanTreeSpecies));
            public SectorCoverage[] sectors;
            public Vector3[] regionalGrassPoints=new Vector3[5];
            public Vector3 treePoint,rockPoint;
            public bool[] regionalGrassFound=new bool[5];
            public bool treeFound,rockFound;
        }

        private static Mesh VerifyCoverageMesh(MeshFilter filter,bool detail)
        {
            Mesh mesh=filter.sharedMesh;
            var renderer=filter.GetComponent<MeshRenderer>();
            if(!mesh||!renderer||mesh.vertexCount<=0||mesh.subMeshCount<=0||
                mesh.GetIndexCount(0)==0||!renderer.sharedMaterial||!renderer.sharedMaterial.shader||
                !renderer.sharedMaterial.shader.isSupported)
                throw new InvalidOperationException("Missing or unsupported production geometry: "+filter.name);
            if(detail&&filter.GetComponent<Collider>())
                throw new InvalidOperationException("Decorative undergrowth must not add collision.");
            var collider=filter.GetComponent<MeshCollider>();
            if(collider&&collider.sharedMesh!=mesh)
                throw new InvalidOperationException("Collision mesh differs from rendered solid: "+filter.name);
            return mesh;
        }

        public WorldCoverage AuditCompleteWorld()
        {
            const float size=LandscapeStreamingRules.SectorSize;
            int nx=Mathf.CeilToInt((WorldAtlas.MaxX-WorldAtlas.MinX)/size);
            int nz=Mathf.CeilToInt((WorldAtlas.MaxZ-WorldAtlas.MinZ)/size);
            var result=new WorldCoverage
            {
                mode=legacy?"legacy":"quality",worldScene=gameObject.scene.name,
                gridCells=LandscapeStreamingRules.Count(WorldAtlas.MinX,WorldAtlas.MaxX)*
                    LandscapeStreamingRules.Count(WorldAtlas.MinZ,WorldAtlas.MaxZ),
                eligibleCells=cells.Count,sectors=new SectorCoverage[nx*nz]
            };
            for(int z=0;z<nz;z++)
            for(int x=0;x<nx;x++)
            {
                var sector=new SectorCoverage{x=x,z=z};
                result.sectors[z*nx+x]=sector;
                // Include the shortened north-edge row. Sample the authoritative
                // terrain triangles, including submerged terrain, in every sector.
                float left=WorldAtlas.MinX+x*size,bottom=WorldAtlas.MinZ+z*size;
                float right=Mathf.Min(left+size,WorldAtlas.MaxX),top=Mathf.Min(bottom+size,WorldAtlas.MaxZ);
                for(int sz=0;sz<8;sz++)
                for(int sx=0;sx<8;sx++)
                {
                    float wx=Mathf.Lerp(left,right,(sx+.5f)/8f),wz=Mathf.Lerp(bottom,top,(sz+.5f)/8f);
                    if(!WorldAtlas.SampleSurface(wx,wz,out var ground)||!WorldSurfaceSampler.Finite(ground.Height)
                        ||Mathf.Abs(ground.Materials.Sum-1f)>.002f)
                        throw new InvalidOperationException($"Terrain sample missing/invalid in sector {x}_{z} at {wx},{wz}.");
                    sector.terrainSamples++;result.terrainSamples++;
                    if(ground.ShoreDistance<0f){sector.waterSamples++;result.waterSamples++;}
                }
            }
            int[] regionScore=new int[5];
            foreach(var cell in cells)
            {
                int x=Mathf.Clamp(LandscapeStreamingRules.Sector(cell.X),0,nx-1);
                int z=Mathf.Clamp(LandscapeStreamingRules.Sector(cell.Z),0,nz-1);
                SectorCoverage sector=result.sectors[z*nx+x];sector.eligibleCells++;
                var solid=new Stage();var detail=new Stage();
                try
                {
                    while(!Step(cell,false,solid,LandscapeStreamingRules.FullDetail,false)) { }
                    while(!Step(cell,true,detail,LandscapeStreamingRules.FarDetail,false)) { }
                    if(!solid.Root&&!detail.Root)sector.emptyCells++;
                    result.generatedCells++;
                    if(solid.Root)
                    {
                        foreach(var group in solid.Root.GetComponentsInChildren<LODGroup>(true))
                        {
                            if(group.name!="Verzweigter Laubbaum")continue;
                            var lods=group.GetLODs();
                            if(lods.Length!=3||!group.GetComponent<CapsuleCollider>())
                                throw new InvalidOperationException("Tree needs three real LODs and trunk collision.");
                            EuropeanTreeSpecies species=default;int age=-1,form=-1;
                            for(int level=0;level<lods.Length;level++)
                            {
                                if(lods[level].renderers.Length!=1||!lods[level].renderers[0])
                                    throw new InvalidOperationException("Tree LOD renderer missing.");
                                var filter=lods[level].renderers[0].GetComponent<MeshFilter>();
                                string[] parts=filter&&filter.sharedMesh?filter.sharedMesh.name.Split(' '):Array.Empty<string>();
                                if(parts.Length!=9||parts[0]!="Verzweigter"||parts[1]!="Laubbaum"||
                                    !Enum.TryParse(parts[2],out EuropeanTreeSpecies actualSpecies)||
                                    (int)actualSpecies<0||(int)actualSpecies>=EuropeanTreeRules.SpeciesCount||
                                    parts[3]!="Alter"||!int.TryParse(parts[4],out int actualAge)||actualAge<0||actualAge>=EuropeanTreeRules.AgeCount||
                                    parts[5]!="Form"||!int.TryParse(parts[6],out int actualForm)||actualForm<0||actualForm>=EuropeanTreeRules.FormCount||
                                    parts[7]!="LOD"||!int.TryParse(parts[8],out int actualLevel)||actualLevel!=level)
                                    throw new InvalidOperationException("Unknown production tree mesh identity.");
                                if(level==0){species=actualSpecies;age=actualAge;form=actualForm;}
                                else if(species!=actualSpecies||age!=actualAge||form!=actualForm)
                                    throw new InvalidOperationException("Tree changes species, age or growth form across LODs.");
                            }
                            sector.treeSpeciesCounts[(int)species]++;result.treeSpeciesCounts[(int)species]++;
                            sector.treeAgeCounts[age]++;result.treeAgeCounts[age]++;
                            sector.trees++;result.trees++;
                            if(!result.treeFound){result.treeFound=true;result.treePoint=group.transform.position;}
                        }
                        foreach(var filter in solid.Root.GetComponentsInChildren<MeshFilter>(true))
                        {
                            Mesh mesh=VerifyCoverageMesh(filter,false);
                            sector.solidMeshes++;sector.solidVertices+=mesh.vertexCount;
                            if(filter.name!="Verwitterter Fels")continue;
                            if(!filter.GetComponent<MeshCollider>())throw new InvalidOperationException("Solid rock collision missing.");
                            sector.rocks++;result.rocks++;
                            if(!result.rockFound){result.rockFound=true;result.rockPoint=filter.transform.position;}
                        }
                    }
                    if(detail.Root)
                    {
                        foreach(var filter in detail.Root.GetComponentsInChildren<MeshFilter>(true))
                        {
                            Mesh mesh=VerifyCoverageMesh(filter,true);
                            sector.detailMeshes++;sector.detailVertices+=mesh.vertexCount;
                        }
                        var counts=detail.Counts;
                        if(counts==null||counts.GrassBlades!=counts.GrassClumps*5||
                            counts.GrassClumps+counts.Ferns+counts.Shrubs+counts.Flowers+counts.OtherPlants<=0)
                            throw new InvalidOperationException("Undergrowth geometry/count mismatch.");
                        sector.grassClumps+=counts.GrassClumps;result.grassClumps+=counts.GrassClumps;
                        sector.grassBlades+=counts.GrassBlades;result.grassBlades+=counts.GrassBlades;
                        sector.ferns+=counts.Ferns;result.ferns+=counts.Ferns;
                        sector.shrubs+=counts.Shrubs;result.shrubs+=counts.Shrubs;
                        sector.flowers+=counts.Flowers;result.flowers+=counts.Flowers;
                        sector.otherPlants+=counts.OtherPlants;result.otherPlants+=counts.OtherPlants;
                        for(int region=0;region<regionScore.Length;region++)
                            if(counts.GrassByRegion[region]>regionScore[region])
                            {
                                regionScore[region]=counts.GrassByRegion[region];
                                result.regionalGrassPoints[region]=counts.FirstGrassByRegion[region];
                                result.regionalGrassFound[region]=true;
                            }
                    }
                }
                finally{Release(detail,true);Release(solid,true);}
                if(result.generatedCells%25==0)
                    UnityEngine.Debug.Log($"WORLD_COVERAGE_PROGRESS {result.generatedCells}/{result.eligibleCells}");
            }
            if(result.generatedCells!=result.eligibleCells||!result.treeFound||!result.rockFound||
                result.grassBlades<=0||result.ferns<=0||result.shrubs<=0||result.flowers<=0||result.waterSamples<=0)
                throw new InvalidOperationException("World coverage missing a required natural asset family.");
            foreach(bool found in result.regionalGrassFound)
                if(!found)throw new InvalidOperationException("At least one world region lacks sampled grass geometry.");
            for(int i=0;i<result.treeSpeciesCounts.Length;i++)
                if(result.treeSpeciesCounts[i]==0)
                    throw new InvalidOperationException("No suitable generated tree found for "+result.treeSpeciesNames[i]+".");
            for(int age=0;age<result.treeAgeCounts.Length;age++)
                if(result.treeAgeCounts[age]==0)throw new InvalidOperationException("Tree age stage not represented: "+age);
            UnityEngine.Debug.Log("TREE_SPECIES_COVERAGE_PASS: "+string.Join(",",result.treeSpeciesCounts));
            return result;
        }

        // Real view residency for the final world preview: full-range trees and rocks,
        // distance-tiered undergrowth, no isolated reference meshes or altered lighting.
        public IDisposable PrepareWorldCamera(Vector3 position)
        {
            var scope=new CaptureScope(true);
            try
            {
                foreach(var cell in cells)
                {
                    float distance=Distance(cell,position);
                    if(!LandscapeStreamingRules.Within(distance,LandscapeStreamingRules.VisibleRadius(legacy)))continue;
                    scope.Track(cell.Solid);Complete(cell,false);
                    if(!LandscapeStreamingRules.Within(distance,LandscapeStreamingRules.DetailVisibleRadius(legacy)))continue;
                    int tier=LandscapeStreamingRules.UndergrowthTier(distance,-1,legacy);
                    if(cell.Detail.Ready&&(!cell.Detail.Root||cell.Detail.Tier==tier))continue;
                    var staged=new Stage();scope.Keep(staged);
                    while(!Step(cell,true,staged,tier,false)) { }
                    scope.HideDetail(cell.Detail);
                    Activate(staged);
                }
                Physics.SyncTransforms();
                return scope;
            }
            catch{scope.Dispose();throw;}
        }

        private static ulong Fingerprint(Stage stage)
        {
            ulong hash=14695981039346656037UL;
            void Int(int value){hash=unchecked((hash^(uint)value)*1099511628211UL);}
            void Float(float value)=>Int(BitConverter.SingleToInt32Bits(value));
            void Vec(Vector3 value){Float(value.x);Float(value.y);Float(value.z);}
            if(!stage.Root)return hash;
            foreach(var filter in stage.Root.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh=filter.sharedMesh;
                if(!mesh)throw new InvalidOperationException("Wildland mesh missing.");
                foreach(char c in mesh.name)Int(c);
                Vec(filter.transform.position);Vec(filter.transform.lossyScale);
                Quaternion rotation=filter.transform.rotation;
                Float(rotation.x);Float(rotation.y);Float(rotation.z);Float(rotation.w);
                Int(mesh.vertexCount);
                foreach(var vertex in mesh.vertices)Vec(vertex);
                foreach(var normal in mesh.normals)Vec(normal);
                foreach(var uv in mesh.uv){Float(uv.x);Float(uv.y);}
                foreach(int index in mesh.triangles)Int(index);
                foreach(var color in mesh.colors32){Int(color.r);Int(color.g);Int(color.b);Int(color.a);}
                var collider=filter.GetComponent<MeshCollider>();
                if(collider&&collider.sharedMesh!=mesh)throw new InvalidOperationException("Visual/collider mismatch.");
                if(stage.OwnedMeshes.Contains(mesh)&&filter.GetComponent<Collider>())
                    throw new InvalidOperationException("Undergrowth must remain collision-free.");
            }
            return hash;
        }

        private static int Vertices(Stage stage)
        {
            int count=0;
            foreach(Mesh mesh in stage.OwnedMeshes)if(mesh)count+=mesh.vertexCount;
            return count;
        }

        private void VerifyDetailTransition(Cell cell,int tier,int previousVertices)
        {
            cell.WantedTier=tier;
            Stage before=cell.Detail;
            Transform beforeRoot=before.Root;
            Mesh[] resources=before.OwnedMeshes.ToArray();
            if(StepDetail(cell,true)||!beforeRoot||!beforeRoot.gameObject.activeSelf||
                !cell.PendingDetail.Root||cell.PendingDetail.Root.gameObject.activeSelf)
                throw new InvalidOperationException("Detail replacement must be staged invisibly while the old mesh remains visible.");
            while(!StepDetail(cell,true)) { }
            if(beforeRoot||cell.Detail.Tier!=tier||!cell.Detail.Root||!cell.Detail.Root.gameObject.activeSelf||
                cell.PendingDetail.Work!=null||cell.PendingDetail.OwnedMeshes.Count!=0)
                throw new InvalidOperationException("Detail swap failed to publish exactly one resident generation.");
            foreach(Mesh mesh in resources)if(mesh)throw new InvalidOperationException("Superseded detail mesh survived.");
            int after=Vertices(cell.Detail);
            if(after<=0||after>=previousVertices)
                throw new InvalidOperationException("Distant tessellation did not reduce the actual mesh vertex count.");
        }

        public void VerifyRoundTrip()
        {
            int tested=0;
            for(int region=0;region<5;region++)
            {
                foreach(var cell in cells)
                {
                    if(cell.Region!=region||cell.Solid.Ready||cell.Solid.Work!=null||cell.Detail.Ready||
                        cell.Detail.Work!=null||cell.PendingDetail.Work!=null)continue;
                    Stage solid=cell.Solid,detail=cell.Detail;
                    try
                    {
                        // Cancel after a real iterator slice; an inactive staging root must not survive.
                        Begin(cell,true);
                        Step(cell,true);
                        Transform cancelled=detail.Root;
                        Release(detail,true);
                        if(cancelled||detail.Work!=null||detail.OwnedMeshes.Count!=0||detail.Ready)
                            throw new InvalidOperationException("Cancelled generation survived.");
                        Complete(cell,false);
                        Complete(cell,true);
                        if(!detail.Root)continue;
                        ulong solidHash=Fingerprint(solid),detailHash=Fingerprint(detail);
                        Mesh[] resources=detail.OwnedMeshes.ToArray();
                        if(resources.Length==0)throw new InvalidOperationException("Unique mesh ownership missing.");
                        Release(detail,true);Release(solid,true);
                        foreach(Mesh mesh in resources)
                            if(mesh)throw new InvalidOperationException("Evicted mesh survived.");
                        // Reverse build order: detail/solid output must not depend on other loaded colliders.
                        Complete(cell,true);Complete(cell,false);
                        if(solidHash!=Fingerprint(solid)||detailHash!=Fingerprint(detail))
                            throw new InvalidOperationException($"Wildland reload changed geometry in {cell.X}_{cell.Z}.");
                        int nearVertices=Vertices(cell.Detail);
                        VerifyDetailTransition(cell,LandscapeStreamingRules.MediumDetail,nearVertices);
                        int mediumVertices=Vertices(cell.Detail);
                        VerifyDetailTransition(cell,LandscapeStreamingRules.FarDetail,mediumVertices);
                        int farVertices=Vertices(cell.Detail);
                        // Cancel a requested upgrade after an actual iterator slice.
                        cell.WantedTier=LandscapeStreamingRules.FullDetail;
                        ulong farHash=Fingerprint(cell.Detail);
                        if(StepDetail(cell,true))throw new InvalidOperationException("Upgrade was not sliced.");
                        Release(cell.PendingDetail,true);
                        if(Fingerprint(cell.Detail)!=farHash||!cell.Detail.Root.gameObject.activeSelf)
                            throw new InvalidOperationException("Cancelling an upgrade corrupted the visible mesh.");
                        while(!StepDetail(cell,true)) { }
                        if(Fingerprint(cell.Detail)!=detailHash||Vertices(cell.Detail)!=nearVertices)
                            throw new InvalidOperationException("Returning to the near tier changed the original authored geometry.");
                        if(Fingerprint(solid)!=solidHash)
                            throw new InvalidOperationException("Detail tier swap changed solid scenery.");
                        UnityEngine.Debug.Log($"WILDLAND_DETAIL_LOD Region {region}: {nearVertices}/{mediumVertices}/{farVertices} actual vertices.");
                        tested++;
                        break;
                    }
                    finally{Release(cell.PendingDetail,true);Release(cell.Detail,true);Release(solid,true);}
                }
            }
            if(tested!=5)throw new InvalidOperationException($"Wildland round-trip covered only {tested}/5 regions.");
            Physics.SyncTransforms();
            UnityEngine.Debug.Log("WILDLAND_STREAMING_ROUNDTRIP_PASS: deterministic actual meshes, all detail tiers, cancelled stages and owned mesh disposal in 5 regions.");
        }

        public IDisposable PrepareCaptureReferences()
        {
            var scope=new CaptureScope(true);
            try
            {
                var rockVariants=new HashSet<string>();
                bool tree=false;
                const string rockPrefix="Verwitterter Landschaftsfels ";
                foreach(var cell in cells)
                {
                    if(tree&&rockVariants.Count==4)break;
                    bool temporary=!cell.Solid.Ready&&cell.Solid.Work==null;
                    Complete(cell,false);
                    bool useful=false;
                    if(cell.Solid.Root)
                    {
                        foreach(var filter in cell.Solid.Root.GetComponentsInChildren<MeshFilter>())
                        {
                            if(!filter.sharedMesh)continue;
                            if(!tree&&filter.transform.parent&&filter.transform.parent.name=="Verzweigter Laubbaum")
                            {tree=true;useful=true;}
                            if(filter.sharedMesh.name.StartsWith(rockPrefix,StringComparison.Ordinal)&&rockVariants.Add(filter.sharedMesh.name))
                                useful=true;
                        }
                    }
                    if(temporary&&useful)scope.Keep(cell.Solid);
                    else if(temporary&&cell.Solid.Root)Release(cell.Solid,true);
                }
                if(!tree||rockVariants.Count!=4)throw new InvalidOperationException("Missing real wildland tree or rock variants.");
                for(int region=0;region<5;region++)
                {
                    bool found=false;
                    foreach(var cell in cells)
                    {
                        if(cell.Region!=region)continue;
                        Stage detail=CaptureFullDetail(cell,scope);
                        if(detail.Root)
                        {
                            found=true;
                            break;
                        }
                    }
                    if(!found)throw new InvalidOperationException($"Missing real undergrowth in region {region}.");
                }
                Physics.SyncTransforms();
                return scope;
            }
            catch{scope.Dispose();throw;}
        }
#endif
    }
}
