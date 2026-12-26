using System;

namespace Aetherfall.Campaign
{
    // Independent of Unity so that the very same rules can be exercised outside a scene.
    public enum DeerMotionState { Stand, Graze, Walk, Flee, Drink }

    public static class WildlifeBehaviour
    {
        public const int SectorSize = 240;
        public const int MaxAnimalsPerSector = 3;
        public const int MaxActive = 12;
        public const int LegacyMaxActive = 6;
        public const float SpawnMin = 36f, SpawnRadius = 210f, SleepRadius = 275f;
        public const float StartleRadius = 16f, SafeRadius = 30f;
        public const float DrinkDistance = 1.8f;
        public const float HomeRadius = 52f;
        public const float MinSpacing = 3.2f;

        public static bool SuitableGround(float shore, float slopeUp, float road, float vegetation, bool nursery)
        {
            return Finite(shore) && Finite(slopeUp) && Finite(road) && Finite(vegetation)
                && shore > (nursery ? 3f : .45f) && slopeUp >= (nursery ? .84f : .76f)
                && road < .12f && (!nursery || vegetation >= .13f);
        }

        public static bool MaySpawn(float distanceSquared, int active, int limit) =>
            active < limit && distanceSquared >= SpawnMin * SpawnMin && distanceSquared <= SpawnRadius * SpawnRadius;

        public static bool MaySleep(float distanceSquared) => distanceSquared > SleepRadius * SleepRadius;

        public static bool IsFeedingTime(float hour)
        {
            if (!Finite(hour)) return false;
            hour = ((hour % 24f) + 24f) % 24f;
            return hour >= 4f && hour < 9f || hour >= 17f && hour < 22f;
        }

        public static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        internal static float Unit(float value) => Finite(value) ? Math.Max(0f, Math.Min(1f, value)) : 0f;

        // Explicit stable 32-bit hash; independent of Unity Random and runtime string hashing.
        public static uint Seed(int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)x * 0x9E3779B1u ^ (uint)z * 0x85EBCA77u ^ (uint)salt * 0xC2B2AE3Du;
                h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
                return h;
            }
        }

        public static float Fraction(uint seed) => (seed & 0x00FFFFFFu) / 16777216f;
    }

    // One instance per population record, not per pooled actor. Only local active animals advance.
    public sealed class DeerNeeds
    {
        public float Hunger { get; private set; }
        public float Thirst { get; private set; }
        public float Fatigue { get; private set; }
        public float Alarm { get; private set; }
        public DeerMotionState State { get; private set; }

        public DeerNeeds(float hunger, float thirst, float fatigue)
        {
            Hunger = WildlifeBehaviour.Unit(hunger);
            Thirst = WildlifeBehaviour.Unit(thirst);
            Fatigue = WildlifeBehaviour.Unit(fatigue);
        }

        public DeerMotionState Step(float seconds, float hour, float storm, float shore, float forage,
            float playerDistance, bool herdAlarm, DeerMotionState actualPrevious, bool nearWaterFacing, float moisture)
        {
            float dt = WildlifeBehaviour.Finite(seconds) ? Math.Max(0f, Math.Min(seconds, 1f)) : 0f;
            storm = WildlifeBehaviour.Unit(storm);
            forage = WildlifeBehaviour.Unit(forage);
            moisture = WildlifeBehaviour.Unit(moisture);
            // Rates describe game-time seconds (a world day lasts 1440 actual play seconds).
            Hunger = WildlifeBehaviour.Unit(Hunger + dt * (actualPrevious == DeerMotionState.Graze && forage >= .13f
                ? -.016f * forage - .004f : .0018f));
            bool moistureForage = shore > 65f && forage >= .13f && moisture >= .32f;
            float thirstRate = actualPrevious == DeerMotionState.Drink && nearWaterFacing &&
                shore <= WildlifeBehaviour.DrinkDistance ? -.032f :
                actualPrevious == DeerMotionState.Graze && moistureForage ? -.010f * moisture :
                actualPrevious == DeerMotionState.Flee ? .008f : .0025f;
            Thirst = WildlifeBehaviour.Unit(Thirst + dt * thirstRate);
            Fatigue = WildlifeBehaviour.Unit(Fatigue + dt * (actualPrevious == DeerMotionState.Stand
                ? -.007f : actualPrevious == DeerMotionState.Flee ? .020f : .002f));

            bool close = playerDistance < WildlifeBehaviour.StartleRadius;
            if (close || herdAlarm) Alarm = 6f;
            else if (playerDistance >= WildlifeBehaviour.SafeRadius) Alarm = Math.Max(0f, Alarm - dt);
            // Remain alert between the enter/leave thresholds, without flickering or re-triggering peers.
            if (close || herdAlarm || Alarm > 0f) return State = DeerMotionState.Flee;

            if (Thirst >= .65f || State == DeerMotionState.Drink && Thirst > .26f)
                return State = shore <= WildlifeBehaviour.DrinkDistance && nearWaterFacing
                    ? DeerMotionState.Drink : moistureForage ? DeerMotionState.Graze : DeerMotionState.Walk;
            if (Fatigue >= .78f || storm >= .82f && Hunger < .84f)
                return State = DeerMotionState.Stand;

            bool hungry = Hunger >= (WildlifeBehaviour.IsFeedingTime(hour) ? .34f : .67f)
                || State == DeerMotionState.Graze && Hunger > .20f;
            if (hungry) return State = forage >= .13f ? DeerMotionState.Graze : DeerMotionState.Walk;
            if (WildlifeBehaviour.IsFeedingTime(hour) && Fatigue < .60f && storm < .70f)
                return State = DeerMotionState.Walk;
            return State = DeerMotionState.Stand;
        }
    }
}
