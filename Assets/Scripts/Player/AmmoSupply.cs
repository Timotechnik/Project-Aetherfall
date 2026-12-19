using System;

namespace Aetherfall.Player
{
    public static class AmmoSupply
    {
        // Pistol, rifle, shotgun, bolt launcher, rocket launcher.
        private static readonly int[] ClipLimits = { 18, 30, 8, 6, 3 };
        private static readonly int[] ReserveLimits = { 0, 180, 48, 30, 12 };
        private static readonly int[] Restock = { 0, 30, 8, 6, 1 };
        private static readonly int[] RetryMinimum = { 0, 30, 8, 6, 1 };
        private static readonly int[] BossMinimum = { 0, 90, 16, 12, 3 };

        public static int ClampReserve(int index, int amount) =>
            Math.Min(ReserveLimits[index], Math.Max(0, amount));

        public static int ClampLoaded(int index, int amount) =>
            Math.Min(ClipLimits[index], Math.Max(0, amount));

        public static void Reward(int[] reserve)
        {
            for (int i = 1; i < ReserveLimits.Length; i++)
                reserve[i] = ClampReserve(i, ClampReserve(i, reserve[i]) + Restock[i]);
        }

        // Count loaded rounds as well. A retry or repeated save/load cannot stack grants.
        public static void EnsureMinimum(int[] loaded, int[] reserve, bool boss)
        {
            var minimum = boss ? BossMinimum : RetryMinimum;
            for (int i = 1; i < minimum.Length; i++)
                reserve[i] = Math.Max(ClampReserve(i, reserve[i]), minimum[i] - Math.Max(0, loaded[i]));
        }

        public static int Transfer(int index, int capacity, int[] loaded, int[] reserve)
        {
            int needed = Math.Max(0, capacity - loaded[index]);
            int rounds = index == 0 ? needed : Math.Min(needed, Math.Max(0, reserve[index]));
            loaded[index] += rounds;
            if (index != 0) reserve[index] -= rounds;
            return rounds;
        }
    }
}
