using System;

namespace Aetherfall.World
{
    // Pure streaming and sampling rules; used by the real runtime and the SDK regression harness.
    public static class MeadowStreamingRules
    {
        public const int QualityCells = 19;
        public const int LegacyCells = 10;
        public const int QualityRadius = 4;
        public const int LegacyRadius = 2;

        public static int Tier(int ring, int current, bool legacy)
        {
            if (legacy || ring <= 1) return 0;
            if (ring == 2 && current >= 0 && current <= 2) return current;
            if (ring == 2) return 1;
            return current == 1 ? 1 : 2;
        }

        public static bool KeepLoaded(int ring, int radius) => ring <= radius + 1;

        public static uint CellSeed(int patchX, int patchZ, int cellX, int cellZ)
        {
            unchecked
            {
                uint h = (uint)patchX*0x9E3779B1u ^ (uint)patchZ*0x85EBCA77u
                    ^ (uint)cellX*0xC2B2AE3Du ^ (uint)cellZ*0x27D4EB2Fu ^ 0x4D454144u;
                h ^= h>>16; h *= 0x7FEB352Du; h ^= h>>15; h *= 0x846CA68Bu; h ^= h>>16;
                return h == 0 ? 1u : h;
            }
        }

        public static bool KeepCandidate(uint seed, int tier)
        {
            // All lower-detail grass positions are an exact subset of the full 19x19 master strata.
            // These fractions preserve approximately the former 15x15 and 12x12 candidate budgets.
            float rank = (seed & 0x00FFFFFFu) / 16777216f;
            return tier <= 0 || rank < (tier == 1 ? 225f/361f : 144f/361f);
        }

        public static float Next01(ref uint stream)
        {
            if (stream == 0u) stream = 1u;
            stream ^= stream << 13; stream ^= stream >> 17; stream ^= stream << 5;
            return (stream & 0x00FFFFFFu) / 16777216f;
        }
    }
}
