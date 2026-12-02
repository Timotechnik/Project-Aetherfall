using Aetherfall.AI;
using Aetherfall.Core;
using Aetherfall.Weapons;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Demo
{
    public class DemoHud : MonoBehaviour
    {
        public HealthComponent health;
        public WeaponSystem weapons;
        public QuestAndWorldManager world;

        private void Update()
        {
            if (GameManager.Instance && GameManager.Instance.CurrentState == GameState.GameOver &&
                Application.isMobilePlatform && DemoInput.Current && DemoInput.Current.Interact)
                GameManager.Instance.RestartCurrentScene();
        }

        private void OnGUI()
        {
            var game = GameManager.Instance;
            if (!game || !health || !weapons || !world) return;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            GUI.Box(new Rect(12, 12, 460, 92), "PROJECT AETHERFALL");
            GUI.Label(new Rect(23, 36, 445, 24), $"Leben {health.currentHealth:0}   |   {weapons.AmmoStatus}   |   Tode {game.Progress.deathsCount}");
            GUI.Label(new Rect(23, 57, 445, 24), world.Status);
            GUI.Label(new Rect(23, 77, 445, 24), Application.isMobilePlatform
                ? "Freie Fläche zum Umsehen. Aktion in Objektnähe."
                : "WASD · Maus · E Interaktion · R Laden · 1–5 Waffen · G Handschuh");
            if (PlayerController.CanMove(game.CurrentState))
                GUI.Label(new Rect(width / 2f - 4f, height / 2f - 10f, 18, 20), "+");
            if (game.CurrentState == GameState.GameOver)
            {
                var restartArea = new Rect(width / 2f - 115, height / 2f, 230, 42);
                if (Application.isMobilePlatform) GUI.Box(restartArea, "Aktion antippen zum Neustart");
                else if (GUI.Button(restartArea, "Szene neu starten")) game.RestartCurrentScene();
            }
            GUI.matrix = previous;
        }
    }
}
