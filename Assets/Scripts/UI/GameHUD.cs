using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.UI
{
    public class GameHUD : MonoBehaviour
    {
        private WeaponSystem weapons;
        private KineticGlove glove;

        private void Start()
        {
            var player = PlayerController.Instance;
            if (!player) return;
            weapons = player.GetComponent<WeaponSystem>();
            glove = player.GetComponent<KineticGlove>();
        }

        private void OnGUI()
        {
            var game = GameManager.Instance;
            var player = PlayerController.Instance;
            if (!game || !player || Time.timeScale == 0f) return;
            var save = game.CurrentSave;
            var previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float width = Screen.width / scale;
            float height = Screen.height / scale;

            GUI.Box(new Rect(15, 15, 295, 89), "SEKTOR 09");
            string mission = save.campaignCompleted ? "Kampagne abgeschlossen" : $"Akt {save.currentAct} · {StoryData.Missions[save.currentAct - 1].Title}";
            GUI.Label(new Rect(24, 40, 280, 20), mission);
            if (!save.campaignCompleted)
            {
                Vector3 target = WorldGenerator.GetMissionPosition(save.currentAct, save.bossEncounterStarted);
                Vector3 direction = target - player.transform.position;
                float angle = Vector3.SignedAngle(player.transform.forward, Vector3.ProjectOnPlane(direction, Vector3.up), Vector3.up);
                string heading = Mathf.Abs(angle) <= 15f ? "voraus" : Mathf.Abs(angle) >= 150f ? "hinter dir" : angle < 0f ? "links" : "rechts";
                GUI.Label(new Rect(24, 60, 280, 20), $"Missionsziel {Mathf.RoundToInt(direction.magnitude)} m · {heading}");
            }
            GUI.Label(new Rect(24, 79, 280, 20), $"Logs {save.loreCollected}/6 · Tresore {save.vaultsOpened}/3 · Tode {save.deathsCount}");

            GUI.Box(new Rect(width - 245, 15, 230, 89), "KINETIK-ANZUG");
            GUI.Label(new Rect(width - 235, 39, 220, 20), $"Leben {player.currentHealth:0}/{player.maxHealth:0} · Energie {player.suitEnergy:0} %");
            if (weapons)
            {
                int index = (int)weapons.currentWeapon;
                GUI.Label(new Rect(width - 235, 59, 220, 20), $"{weapons.currentWeapon} · {weapons.currentAmmo[index]}/{weapons.reserveAmmo[index]}");
            }
            if (glove && glove.IsHoldingObject)
                GUI.Label(new Rect(width - 235, 79, 220, 20), "Handschuh hält ein Objekt");

            GUI.Label(new Rect(width / 2f - 4f, height / 2f - 10f, 18, 20), "+");
            if (!string.IsNullOrEmpty(game.ActiveBannerText))
            {
                float bannerWidth = Mathf.Min(width - 36f, 650f);
                float left = (width - bannerWidth) / 2f;
                GUI.Box(new Rect(left, 120, bannerWidth, 73), "NACHRICHT");
                GUI.Label(new Rect(left + 15, 147, bannerWidth - 30, 43), game.ActiveBannerText,
                    new GUIStyle(GUI.skin.label) { wordWrap = true });
            }
            GUI.matrix = previous;
        }
    }
}
