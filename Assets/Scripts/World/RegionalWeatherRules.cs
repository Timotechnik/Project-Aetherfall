using System;

namespace Aetherfall.World
{
    // One deterministic policy for visual precipitation, rain audio and wet surfaces.
    // Time is saved gameplay seconds, not wall-clock time; no distant simulation is required.
    internal static class RegionalWeatherRules
    {
        internal const float HistorySeconds = 600f;
        internal const float HistoryStep = 10f;
        internal const float RefreshInterval = 1f;
        internal const int RainParticleCap = 192;
        internal const int AerosolParticleCap = 96;
        private const double DaySeconds = 1440.0;

        internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        internal static float Unit(float value) => Finite(value) ? Math.Max(0f, Math.Min(1f, value)) : 0f;
        internal static bool ValidZone(int zone) => zone >= 0 && zone < 5;
        internal static bool IsRainZone(int zone) => zone == 0 || zone == 3;

        internal static float RainStrength(float storm, int zone, bool sheltered) =>
            !IsRainZone(zone) || sheltered ? 0f : Unit((storm - .24f) / .76f);

        internal static float AerosolStrength(float storm, int zone, bool sheltered) =>
            !ValidZone(zone) || IsRainZone(zone) || sheltered ? 0f : Unit((storm - .24f) / .76f);

        internal static float RainEmission(float storm, int zone, bool sheltered, bool legacy) =>
            RainStrength(storm, zone, sheltered) * (legacy ? 38f : 96f);

        internal static float AerosolEmission(float storm, int zone, bool sheltered, bool legacy) =>
            AerosolStrength(storm, zone, sheltered) * (legacy ? 12f : 24f);

        internal static float BaselineWetness(float humidity) => .02f + .12f * Unit(humidity);

        internal static float DaylightAt(float elapsed)
        {
            double hour = (8.0 + Math.Max(0.0, Finite(elapsed) ? elapsed : 0f) / DaySeconds * 24.0) % 24.0;
            return Unit((float)((Math.Sin((hour - 6.0) * Math.PI / 12.0) + .13) * 1.45));
        }

        // Stable exponential solution for constant forcing within one interval.
        // Rain builds a water film; sunlight and airflow accelerate drying.
        internal static float StepWetness(float value, float rain, float humidity, float daylight,
            float wind, float seconds)
        {
            float wet = Unit(value), h = Unit(humidity), r = Unit(rain);
            if (!Finite(seconds) || seconds <= 0f) return wet;
            float baseline = BaselineWetness(h);
            float target = baseline + (1f - baseline) * r;
            float tau = target > wet
                ? 32f / (.35f + .65f * r)
                : 180f * (.6f + .7f * h) / (.55f + .55f * Unit(daylight) + .35f * Unit(wind));
            return Unit(target + (wet - target) * (float)Math.Exp(-seconds / tau));
        }

        // Reconstruct from a fixed, bounded history of the same regional storm field.
        // Anchored time bins also make save/load and travel to another region reproducible.
        internal static float ReconstructWetness(float elapsed, int zone, float humidity, float wind,
            Func<float, int, float> stormAt)
        {
            if (!ValidZone(zone) || stormAt == null) return 0f;
            float wet = BaselineWetness(humidity);
            if (!Finite(elapsed) || elapsed <= 0f || !IsRainZone(zone)) return wet;
            double end = elapsed;
            double t = Math.Max(0.0, end - HistorySeconds);
            for (int step = 0; step < (int)(HistorySeconds / HistoryStep) + 2 && t < end; step++)
            {
                double next = Math.Min(end, (Math.Floor(t / HistoryStep) + 1.0) * HistoryStep);
                if (next <= t) next = end;
                float midpoint = (float)(t + (next - t) * .5);
                float rain = RainStrength(stormAt(midpoint, zone), zone, false);
                wet = StepWetness(wet, rain, humidity, DaylightAt(midpoint), wind, (float)(next - t));
                t = next;
            }
            return wet;
        }

        // The global render scalar follows the local reconstructed value without
        // a hard jump when the nearest campaign region changes.
        internal static float BlendWetness(float current, float target, float seconds)
        {
            float from = Unit(current), to = Unit(target);
            if (!Finite(seconds) || seconds <= 0f) return from;
            return Unit(to + (from - to) * (float)Math.Exp(-seconds / 1.6f));
        }

        internal static bool NeedsRefresh(int previousZone, int zone, float lastElapsed, float elapsed) =>
            previousZone != zone || !Finite(lastElapsed) || !Finite(elapsed) ||
            elapsed < lastElapsed || elapsed - lastElapsed >= RefreshInterval;
    }
}
