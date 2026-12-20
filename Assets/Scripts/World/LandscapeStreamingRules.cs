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
        internal static float VisibleRadius(bool legacy) => legacy ? 230f : 480f;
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
        internal static float Priority(float distanceSquared, bool detail) =>
            (float)Math.Sqrt(distanceSquared) + (detail ? 95f : 0f);
        internal static bool Continue(int slices, double elapsedMs, double budgetMs) =>
            slices < MaxSlices && (slices == 0 || elapsedMs < budgetMs);
    }
}
