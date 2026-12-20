using System;
using System.Collections.Generic;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    // Extends the existing atlas, not a second world. Sector records are cheap; skinned actors are pooled.
    public sealed class WildlifePopulation : MonoBehaviour
    {
        private sealed class Animal
        {
            internal int Id, Group, Seed;
            internal Vector3 Home, Position;
            internal Quaternion Rotation;
            internal DeerNeeds Needs;
            internal DeerReferenceMotion Motion;
        }

        private readonly List<Animal> animals = new List<Animal>();
        private readonly List<Animal> candidates = new List<Animal>();
        private readonly List<Animal> active = new List<Animal>();
        private readonly Stack<DeerReferenceMotion> pool = new Stack<DeerReferenceMotion>();
        private readonly HashSet<int> alarmedGroups = new HashSet<int>();
        private WorldAtlas atlas;
        private float refreshAt;
        private int activeCount;
        public int PlannedCount => animals.Count;
        public int ActiveCount => activeCount;
        private int Limit => WorldRenderRange.LegacyMode ? WildlifeBehaviour.LegacyMaxActive : WildlifeBehaviour.MaxActive;
        public static WildlifePopulation Instance { get; private set; }

        internal static void Install(Transform parent, WorldAtlas atlas)
        {
            var root = new GameObject("Europäische Wildtiere – Lebensräume");
            root.transform.SetParent(parent, false);
            var life = root.AddComponent<WildlifePopulation>();
            life.atlas = atlas;
            life.RegisterHabitats();
            Instance = life;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private static float FlatSquared(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x*x + z*z;
        }

        // Stable two-stage search. No random Unity global state, no full-world skinned mesh allocation.
        private void RegisterHabitats()
        {
            int nx = Mathf.CeilToInt((WorldAtlas.MaxX - WorldAtlas.MinX) / WildlifeBehaviour.SectorSize);
            int nz = Mathf.CeilToInt((WorldAtlas.MaxZ - WorldAtlas.MinZ) / WildlifeBehaviour.SectorSize);
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                float bestScore = float.NegativeInfinity;
                Vector3 best = default;
                for (int trial = 0; trial < 18; trial++)
                {
                    uint hash = WildlifeBehaviour.Seed(x, z, 0xD33 + trial * 7919);
                    float px = WorldAtlas.MinX + x * WildlifeBehaviour.SectorSize + 24f + WildlifeBehaviour.Fraction(hash) * 192f;
                    float pz = WorldAtlas.MinZ + z * WildlifeBehaviour.SectorSize + 24f + WildlifeBehaviour.Fraction(hash >> 7 | hash << 25) * 192f;
                    var point = new Vector3(px, 0f, pz);
                    if (!TryGround(point, true, out point, out WorldSurfaceSample s, planning:true)) continue;
                    float waterAccess = s.ShoreDistance < 65f ? .35f * (1f - s.ShoreDistance / 65f) : 0f;
                    float score = s.VegetationDensity * 2f + s.Moisture * .30f + waterAccess + s.Normal.y * .1f;
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = point;
                }
                if (float.IsNegativeInfinity(bestScore)) continue;
                int group = z * nx + x;
                int target = 2 + (int)(WildlifeBehaviour.Seed(x, z, 209) % 2);
                for (int member = 0; member < Mathf.Min(target, WildlifeBehaviour.MaxAnimalsPerSector); member++)
                {
                    uint hash = WildlifeBehaviour.Seed(x, z, 0xD33 + member);
                    Vector3 origin = best;
                    bool located = false;
                    for (int attempt = 0; attempt < 12; attempt++)
                    {
                        float angle = (WildlifeBehaviour.Fraction(hash) * 360f + attempt * 137.50776f) * Mathf.Deg2Rad;
                        float radius = member == 0 && attempt == 0 ? 0f : 5f + attempt * .9f;
                        Vector3 point = best + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
                        if (!TryGround(point, true, out point, out _, planning:true)) continue;
                        if (animals.Exists(a => FlatSquared(a.Home, point) < 6f * 6f)) continue;
                        origin = point;
                        located = true;
                        break;
                    }
                    if (!located) continue;
                    animals.Add(new Animal {
                        Id = group * WildlifeBehaviour.MaxAnimalsPerSector + member, Group = group,
                        Seed = (int)(hash & 0x7FFFFFFFu), Home = origin, Position = origin,
                        Rotation = Quaternion.Euler(0f, WildlifeBehaviour.Fraction(hash) * 360f, 0f),
                        Needs = new DeerNeeds(.25f + WildlifeBehaviour.Fraction(hash) * .28f,
                            .22f + WildlifeBehaviour.Fraction(hash >> 5) * .35f,
                            .12f + WildlifeBehaviour.Fraction(hash >> 9) * .30f)
                    });
                }
            }
            Debug.Log($"Wildlife habitats: {animals.Count} deer records; max {Limit} live rigs. No unapproved species.");
        }

        internal bool TryGround(Vector3 point, bool nursery, out Vector3 grounded, out WorldSurfaceSample sample, bool planning=false)
        {
            grounded = point;
            if (!WorldAtlas.SampleSurface(point.x, point.z, out sample) ||
                !WildlifeBehaviour.SuitableGround(sample.ShoreDistance, sample.Normal.y, sample.RoadMask, sample.VegetationDensity, nursery))
                return false;
            // Do not seed or wander into settlements, sites, roads or outside the atlas.
            float siteMargin = nursery ? 85f : 55f;
            float settlementMargin = nursery ? 85f : 60f;
            foreach (var place in atlas.Places)
                if (FlatSquared(point, place.Site.Position) < siteMargin * siteMargin) return false;
            foreach (var town in atlas.Settlements)
                if (FlatSquared(point, town.Center) < settlementMargin * settlementMargin) return false;
            if (WaterLandscape.Shore(point.x, point.z) <= .35f) return false;
            grounded.y = sample.Height;
            var streamer=WildLandscapeStreamer.Instance;
            if(!planning&&streamer&&!streamer.SolidsReadyAt(point))return false;
            // Habitat planning is independent of which cells currently happen to be resident.
            // Live locomotion and activation always test real loaded scenery.
            if(planning)
            {
                foreach(var collider in Physics.OverlapCapsule(grounded+Vector3.up*.74f,grounded+Vector3.up*1.70f,
                    .42f,~(1<<2),QueryTriggerInteraction.Ignore))
                    if(!streamer||!streamer.IsStreamedCollider(collider))return false;
                return true;
            }
            // Triggers (including the harmless deer collider) never obstruct locomotion.
            return !Physics.CheckCapsule(grounded + Vector3.up * .74f, grounded + Vector3.up * 1.70f,
                .42f, ~(1 << 2), QueryTriggerInteraction.Ignore);
        }

        internal bool HasSpace(DeerReferenceMotion actor, Vector3 point)
        {
            foreach (var a in active)
                if (a.Motion && a.Motion != actor && FlatSquared(a.Motion.transform.position, point) <
                    WildlifeBehaviour.MinSpacing * WildlifeBehaviour.MinSpacing) return false;
            return true;
        }

        // Only direct player alarm is propagated, so peers cannot keep one another frightened forever.
        internal bool HerdAlarm(int group) => alarmedGroups.Contains(group);

        private void RebuildAlarm(Vector3 player)
        {
            alarmedGroups.Clear();
            foreach (var a in active)
                if (a.Motion && FlatSquared(a.Motion.transform.position, player) <
                    WildlifeBehaviour.StartleRadius * WildlifeBehaviour.StartleRadius)
                    alarmedGroups.Add(a.Group);
        }

        private bool FindLiveHabitat(Animal a,out Vector3 position,Vector3? spawnCenter=null)
        {
            bool Accept(Vector3 p)=>HasSpace(null,p)&&
                (!spawnCenter.HasValue||WildlifeBehaviour.MaySpawn(FlatSquared(p,spawnCenter.Value),activeCount,Limit));
            if(TryGround(a.Position,false,out position,out _)&&Accept(position))return true;
            if(TryGround(a.Home,true,out position,out _)&&Accept(position))return true;
            for(int i=0;i<16;i++)
            {
                float angle=(a.Seed%360)*Mathf.Deg2Rad+i*2.39996323f;
                Vector3 p=a.Home+new Vector3(Mathf.Cos(angle),0f,Mathf.Sin(angle))*(3f+i*.65f);
                if(TryGround(p,true,out position,out _)&&Accept(position))return true;
            }
            return false;
        }

        private void Activate(Animal a,Vector3? spawnCenter=null)
        {
            if (a.Motion || activeCount >= Limit) return;
            if(!FindLiveHabitat(a,out Vector3 position,spawnCenter))return;
            DeerReferenceMotion motion;
            if (pool.Count != 0) motion = pool.Pop();
            else motion = WildlifeReference.CreateReferenceDeer(transform, position, a.Seed).GetComponent<DeerReferenceMotion>();
            motion.gameObject.name = "Wildlife Deer " + a.Id;
            motion.transform.SetPositionAndRotation(position, a.Rotation);
            motion.BindPopulation(this, a.Group, a.Seed, a.Home, a.Needs);
            a.Motion = motion;
            active.Add(a);
            activeCount++;
            motion.gameObject.SetActive(true);
        }

        private void Sleep(Animal a)
        {
            if (!a.Motion) return;
            a.Position = a.Motion.transform.position;
            a.Rotation = a.Motion.transform.rotation;
            a.Motion.gameObject.SetActive(false);
            pool.Push(a.Motion);
            a.Motion = null;
            active.Remove(a);
            activeCount--;
        }

        private void Refresh(Vector3 player)
        {
            candidates.Clear();
            foreach (var a in animals)
            {
                if (a.Motion)
                {
                    if (WildlifeBehaviour.MaySleep(FlatSquared(a.Motion.transform.position, player))) Sleep(a);
                    continue;
                }
                if (WildlifeBehaviour.MaySpawn(FlatSquared(a.Position, player), activeCount, Limit)) candidates.Add(a);
            }
            candidates.Sort((a,b) => {
                int cmp = FlatSquared(a.Position,player).CompareTo(FlatSquared(b.Position,player));
                return cmp != 0 ? cmp : a.Id.CompareTo(b.Id);
            });
            // One new rig per refresh; warmed rigs may be reused without allocating another mesh.
            if (candidates.Count > 0 && activeCount < Limit)
            {
                foreach (var a in candidates)
                {
                    int before=activeCount;
                    // Activate tests range and real loaded collision geometry for every candidate,
                    // including deterministic alternate positions, rather than rejecting a blocked home.
                    Activate(a,player);
                    if (activeCount != before) break;
                }
            }
        }

        private void Update()
        {
            var player=PlayerController.Instance;
            var game=GameManager.Instance;
            if (!player || !game || !game.HasStarted || Time.deltaTime <= 0f || player.currentHealth <= 0f) return;
            if (Time.time < refreshAt) return;
            refreshAt = Time.time + .5f;
            Vector3 position=player.transform.position;
            Refresh(position);
            RebuildAlarm(position);
        }

#if UNITY_EDITOR
        // Capture existing production habitat records, not an isolated mock deer.
        public GameObject PrepareReferenceForCapture()
        {
            // Prefer a complete group and select from actual viable records, not an arbitrary scene object.
            candidates.Clear();
            candidates.AddRange(animals);
            candidates.Sort((a,b)=>{
                float Score(Animal value)
                {
                    Vector3 p=value.Motion?value.Motion.transform.position:value.Position;
                    if(!WorldAtlas.SampleSurface(p.x,p.z,out WorldSurfaceSample sample))return -1000f;
                    return sample.VegetationDensity-Mathf.Min(sample.ShoreDistance,100f)*.006f;
                }
                int cmp=Score(b).CompareTo(Score(a));
                return cmp!=0?cmp:a.Id.CompareTo(b.Id);
            });
            var checkedGroups=new HashSet<int>();
            foreach(var candidate in candidates)
            {
                if(!checkedGroups.Add(candidate.Group))continue;
                WildLandscapeStreamer.Instance?.EnsureSolidsNear(candidate.Home);
                int present=0,available=0;
                foreach(var a in animals)
                {
                    if(a.Group!=candidate.Group)continue;
                    if(a.Motion)present++;
                    else if(FindLiveHabitat(a,out _))available++;
                }
                if(present+Mathf.Min(available,Limit-activeCount)<2)continue;
                var added=new List<Animal>();
                foreach(var a in animals)
                {
                    if(a.Group!=candidate.Group||a.Motion)continue;
                    Activate(a);
                    if(a.Motion)added.Add(a);
                }
                if(present+added.Count<2)
                {
                    foreach(var a in added)Sleep(a);
                    continue;
                }
                foreach(var a in active)if(a.Group==candidate.Group)return a.Motion.gameObject;
            }
            return null;
        }

        public Vector3[] CaptureHerdPositions(GameObject deer)
        {
            Animal selected=active.Find(a=>a.Motion&&a.Motion.gameObject==deer);
            if(selected==null)return Array.Empty<Vector3>();
            var positions=new List<Vector3>();
            foreach(var a in active)
                if(a.Group==selected.Group&&a.Motion)positions.Add(a.Motion.transform.position);
            return positions.ToArray();
        }

        public void VerifyHabitatRecords()
        {
            if(animals.Count<=1||activeCount!=active.Count||activeCount>Limit||
               activeCount+pool.Count>Limit)
                throw new InvalidOperationException("Wildlife population or rig allocation budget is invalid.");
            var ids=new HashSet<int>();
            var counts=new Dictionary<int,int>();
            foreach(var a in animals)
            {
                if(!ids.Add(a.Id)||!TryGround(a.Home,true,out _,out _,planning:true))
                    throw new InvalidOperationException("Invalid or duplicate deer habitat "+a.Id);
                counts.TryGetValue(a.Group,out int count);
                counts[a.Group]=count+1;
                if(counts[a.Group]>WildlifeBehaviour.MaxAnimalsPerSector)
                    throw new InvalidOperationException("Population per sector exceeded.");
            }
            Debug.Log($"Wildlife population verified: {animals.Count} habitat records in {counts.Count} sectors, {activeCount} active rigs.");
        }
#endif
    }
}
