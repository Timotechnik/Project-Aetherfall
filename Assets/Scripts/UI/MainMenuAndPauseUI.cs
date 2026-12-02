using Aetherfall.Audio;
using Aetherfall.Core;
using Aetherfall.Player;
using UnityEngine;

namespace Aetherfall.UI
{
    [DefaultExecutionOrder(-150)]
    public class MainMenuAndPauseUI : MonoBehaviour
    {
        public bool IsMenuOpen { get; private set; }
        private float sensitivity;
        private float volume;
        private bool confirmNew;

        private void Start()
        {
            sensitivity = PlayerPrefs.GetFloat("mouseSensitivity", 2.2f);
            volume = PlayerPrefs.GetFloat("volume", 0.7f);
            ApplySettings();
            OpenMenu(!GameManager.Instance.HasStarted);
        }

        private void Update()
        {
            var input = GameInput.Current;
            if (!CampaignConversation.ConsumesInput && input && input.Pause && GameManager.Instance.HasStarted &&
                !GetComponent<WorkbenchAndInventoryUI>().IsOpen)
                OpenMenu(!IsMenuOpen);
        }

        public void OpenMenu(bool open)
        {
            IsMenuOpen = open;
            confirmNew = false;
            SetOverlayState(open);
        }

        public static void SetOverlayState(bool open)
        {
            Time.timeScale = open ? 0f : 1f;
            Cursor.lockState = open || Application.isMobilePlatform ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = open;
        }

        private void ApplySettings()
        {
            if (PlayerController.Instance) PlayerController.Instance.mouseSensitivity = sensitivity;
            if (ProceduralAudioManager.Instance) ProceduralAudioManager.Instance.SetVolume(volume);
        }

        private void OnGUI()
        {
            if (!IsMenuOpen) return;

            var game = GameManager.Instance;
            GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "");
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 610f, Screen.height / 465f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            const float width = 470f;
            const float height = 385f;
            float x = (Screen.width / scale - width) / 2f;
            float y = (Screen.height / scale - height) / 2f;
            GUI.Box(new Rect(x, y, width, height), game.HasStarted ? "PROJECT AETHERFALL · PAUSE" : "PROJECT AETHERFALL");

            if (confirmNew)
            {
                GUI.Label(new Rect(x + 45, y + 78, 380, 30), "Den vorhandenen Spielstand durch eine neue Kampagne ersetzen?");
                if (GUI.Button(new Rect(x + 45, y + 126, 180, 38), "Neue Kampagne beginnen")) game.NewCampaign();
                if (GUI.Button(new Rect(x + 240, y + 126, 180, 38), "Abbrechen")) confirmNew = false;
                GUI.matrix = previous;
                return;
            }

            float left = x + 65f;
            const float inner = 340f;
            if (game.HasStarted || SaveSystem.HasSave)
            {
                if (GUI.Button(new Rect(left, y + 40, inner, 35), "Fortsetzen"))
                {
                    game.ContinueCampaign();
                    OpenMenu(false);
                }
            }

            if (GUI.Button(new Rect(left, y + 83, inner, 35), "Neue Kampagne"))
            {
                if (SaveSystem.HasSave || game.HasStarted) confirmNew = true;
                else game.NewCampaign();
            }

            if (game.HasStarted && GUI.Button(new Rect(left, y + 126, inner, 35), "Speichern"))
            {
                game.SaveProgress();
                OpenMenu(false);
            }

            GUI.Label(new Rect(left, y + 173, inner, 21), $"Blickempfindlichkeit {sensitivity:F1}");
            float newSensitivity = GUI.HorizontalSlider(new Rect(left, y + 196, inner, 20), sensitivity, 0.5f, 6f);
            GUI.Label(new Rect(left, y + 228, inner, 21), $"Lautstärke {Mathf.RoundToInt(volume * 100f)} %");
            float newVolume = GUI.HorizontalSlider(new Rect(left, y + 251, inner, 20), volume, 0f, 1f);

            if (!Mathf.Approximately(newSensitivity, sensitivity) || !Mathf.Approximately(newVolume, volume))
            {
                sensitivity = newSensitivity;
                volume = newVolume;
                ApplySettings();
                PlayerPrefs.SetFloat("mouseSensitivity", sensitivity);
                PlayerPrefs.SetFloat("volume", volume);
            }

            string status = game.CurrentSave.deathsCount == 0 ? "Perfekter Lauf · 0 Tode" : $"Tode · {game.CurrentSave.deathsCount}";
            GUI.Label(new Rect(left, y + 281, inner, 25), status);
            if (GUI.Button(new Rect(left, y + 324, inner, 34), "Beenden"))
            {
                PlayerPrefs.Save();
                Application.Quit();
            }
            GUI.matrix = previous;
        }
    }
}
