using System;

namespace Aetherfall.World
{
    // Pure policy shared with the independent .NET verification harness.
    internal static class LandscapeStreamingRules
    {
        internal const float CellSize = 90f;
        internal const float SectorSize = 240f;
        // Jitter, geometry footprints and tree crowns can extend outside nominal cells.
        internal const float CellReach = 80f;
        internal const float CollisionPrefetch = 100f;
        internal const int MaxSlices = 24;
        internal const int AtlasColumns = 4, AtlasRows = 3, AtlasTilePixels = 256;
        internal const float AtlasTileMargin = 80f;
        internal static float TileCenter(float min,float max,int count,int index) =>
            min+(max-min)*(index+.5f)/count;
        internal static bool TileIntersects(float cx,float cz,float tileX,float tileZ,float halfWidth,float halfDepth) =>
            Math.Abs(cx-tileX)<=halfWidth+CellReach+AtlasTileMargin&&
            Math.Abs(cz-tileZ)<=halfDepth+CellReach+AtlasTileMargin;

        internal static float VisibleRadius(bool legacy) => legacy ? 230f : 480f;
        // The terrain texture carries distant grass colour. Blade-sized geometry has its
        // own shorter residency budget; trees/rocks and collision keep the original range.
        internal static float DetailVisibleRadius(bool legacy) => legacy ? 100f : 190f;
        internal static float DetailLoadRadius(bool legacy) => DetailVisibleRadius(legacy)+75f;
        internal static float DetailRetainRadius(bool legacy) => DetailLoadRadius(legacy)+80f;
        internal static bool RequestDetail(float distanceSquared,bool legacy) => Within(distanceSquared,DetailLoadRadius(legacy));
        internal static bool RetainDetail(float distanceSquared,bool legacy) => Within(distanceSquared,DetailRetainRadius(legacy));

        // Half-open, non-overlapping cell strata. Clip the last partial cell to the atlas
        // edge rather than producing a band of missing or overlapping grass.
        internal static float StratumPosition(float min,float max,int cell,int strata,int sample,double jitter)
        {
            float start=min+cell*CellSize,end=Math.Min(max,start+CellSize);
            if(cell<0||start>=end||strata<=0||sample<0||sample>=strata||
               double.IsNaN(jitter)||jitter<0f||jitter>=1f)throw new ArgumentOutOfRangeException(nameof(sample));
            float upper=start+(end-start)*(sample+1f)/strata;
            return Math.Min(upper-.001f,(float)(start+(end-start)*(sample+jitter)/strata));
        }

        internal static bool MeadowGround(float density,float road,float shore,float normalY) =>
            density>.08f&&density<=1f&&road>=0f&&road<.16f&&shore>2.5f&&normalY>=.76f&&normalY<=1.001f;
        internal static float LoadRadius(bool legacy) => VisibleRadius(legacy) + 115f;
        // Cover the renderer's existing 65 m visibility hysteresis and avoid allocation churn.
        internal static float RetainRadius(bool legacy) => LoadRadius(legacy) + 90f;
        internal static int Count(float min, float max) =>
            Math.Max(0, (int)Math.Ceiling((max - min) / CellSize));
        internal static float Center(float min, int index) => min + CellSize * (index + .5f);
        internal static int Sector(int index) => (int)Math.Floor(Center(0f, index) / SectorSize);
        internal static float DistanceSquared(float x, float z, float cx, float cz)
        {
            float dx = Math.Max(0f, Math.Abs(x - cx) - CellReach);
            float dz = Math.Max(0f, Math.Abs(z - cz) - CellReach);
            return dx * dx + dz * dz;
        }
        internal static bool Within(float distanceSquared, float radius) =>
            !float.IsNaN(distanceSquared) && distanceSquared >= 0f && distanceSquared <= radius * radius;
        internal static bool Request(float distanceSquared, bool legacy) => Within(distanceSquared, LoadRadius(legacy));
        internal static bool Retain(float distanceSquared, bool legacy) => Within(distanceSquared, RetainRadius(legacy));
        internal static bool Urgent(float distanceSquared) => Within(distanceSquared, CollisionPrefetch);
        // Distances are to the conservative padded cell footprint, not to its centre.
        // Tier 0 reproduces the authored mesh, 1/2 only reduce tessellation, never instance count.
        internal const int FullDetail = 0, MediumDetail = 1, FarDetail = 2;
        internal static int UndergrowthTier(float distanceSquared, int current, bool legacy)
        {
            float nearEnter=legacy?50f:70f,nearExit=legacy?75f:100f;
            float midEnter=legacy?120f:180f,midExit=legacy?160f:225f;
            if(Within(distanceSquared,current==FullDetail?nearExit:nearEnter))return FullDetail;
            float midLimit=current==FullDetail||current==MediumDetail?midExit:midEnter;
            return Within(distanceSquared,midLimit)?MediumDetail:FarDetail;
        }

        internal static bool NeedsUndergrowth(bool ready,bool empty,int current,int desired) =>
            !ready||(!empty&&current!=desired);

        internal static bool PreemptUndergrowth(float runningDistance,float nearerDistance) =>
            !float.IsNaN(runningDistance)&&!float.IsInfinity(runningDistance)&&
            runningDistance>160f*160f&&Within(nearerDistance,80f);

        internal static int GrassSections(int tier) =>
            tier==FullDetail?5:tier==MediumDetail?3:2;

        internal static int LeafSegments(int segments,int tier) =>
            tier==FullDetail?segments:Math.Max(3,tier==MediumDetail?(segments*2+2)/3:(segments+1)/2);

        internal static int StemSides(int sides,int tier) =>
            tier==FullDetail?sides:Math.Min(sides,Math.Max(3,tier==MediumDetail?Math.Max(4,(sides*2+2)/3):(sides+1)/2));

        internal static float Priority(float distanceSquared, bool detail) =>
            (float)Math.Sqrt(distanceSquared) + (detail ? 95f : 0f);
        internal static bool Continue(int slices, double elapsedMs, double budgetMs) =>
            slices < MaxSlices && (slices == 0 || elapsedMs < budgetMs);
    }
}
