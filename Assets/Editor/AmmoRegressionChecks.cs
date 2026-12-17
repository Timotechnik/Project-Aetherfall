using Aetherfall.Player;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    public static class AmmoRegressionChecks
    {
        [MenuItem("Aetherfall/7. Munitionsversorgung prüfen")]
        public static void Run()
        {
            int[] capacity = { 18, 30, 8, 6, 3 };
            int[] limit = { 0, 180, 48, 30, 12 };
            int[] minimum = { 0, 30, 8, 6, 1 };
            int[] boss = { 0, 90, 16, 12, 3 };
            var loaded = new int[5];
            var reserve = new int[5];
            int cases = 0;
            for (int i = 0; i < 5; i++)
            for (int clip = 0; clip <= capacity[i]; clip++)
            for (int stock = 0; stock <= limit[i]; stock++)
            {
                loaded[i] = clip;
                reserve[i] = stock;
                int transfer = AmmoSupply.Transfer(i, capacity[i], loaded, reserve);
                int expected = i == 0 ? capacity[i] - clip : Mathf.Min(capacity[i] - clip, stock);
                Require(transfer == expected && loaded[i] == clip + expected &&
                    reserve[i] == (i == 0 ? stock : stock - expected), "Nachladen");
                loaded[i] = clip;
                reserve[i] = stock;
                AmmoSupply.Reward(reserve);
                Require(reserve[i] == Mathf.Min(limit[i], stock + minimum[i]), "Nachschub");
                for (int mode = 0; mode < 2; mode++)
                {
                    reserve[i] = stock;
                    int floor = mode == 0 ? minimum[i] : boss[i];
                    for (int retry = 0; retry < 3; retry++)
                    {
                        AmmoSupply.EnsureMinimum(loaded, reserve, mode == 1);
                        Require(reserve[i] == Mathf.Max(stock, floor - clip) && loaded[i] == clip,
                            "Wiedereinstieg");
                    }
                }
                cases++;
            }
            Debug.Log($"Aetherfall AMMO PASS · {cases} Kombinationen");
        }

        private static void Require(bool ok, string action)
        {
            if (!ok) throw new System.InvalidOperationException("Munition: " + action);
        }
    }
}
