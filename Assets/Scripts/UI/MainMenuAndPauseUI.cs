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
        private float speech,environment;
        private bool confirmNew;

        private void Start()
        {
            sensitivity = PlayerPrefs.GetFloat("mouseSensitivity", 2.2f);
            volume = PlayerPrefs.GetFloat("volume", 0.7f);
            speech=PlayerPrefs.GetFloat("speechVolume",1f);
            environment=PlayerPrefs.GetFloat("environmentVolume",.8f);
            ApplySettings();
            OpenMenu(!GameManager.Instance.HasStarted);
        }

        private void Update()
        {
            var input = GameInput.Current;
            if (!CampaignConversation.ConsumesInput && input && input.Pause && (GameManager.Instance.HasStarted || confirmNew) &&
                !GetComponent<WorkbenchAndInventoryUI>().IsOpen)
            {
                if (confirmNew) confirmNew = false;
                else OpenMenu(!IsMenuOpen);
            }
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
            if(DialogueVoice.Instance)DialogueVoice.Instance.SetVolume(volume,speech);
            if(RegionalSoundscape.Instance)RegionalSoundscape.Instance.SetVolume(volume,environment);
        }

        private void OnGUI()
        {
            if (!IsMenuOpen) return;

            var game = GameManager.Instance;
            InterfaceSurface.ShadeScreen();
            using var surface = new InterfaceSurface(610f, 555f);
            Rect panel = surface.Centered(490f, 515f);
            float x = panel.x;
            float y = panel.y;
            InterfaceSurface.Panel(panel, game.HasStarted ? "AETHERFALL  /  PAUSE" : "PROJECT AETHERFALL");

            if (confirmNew)
            {
                GUI.Label(new Rect(x + 45, y + 68, 400, 50), "Den vorhandenen Spielstand durch eine neue Kampagne ersetzen?", InterfaceSurface.Text(18));
                if (GUI.Button(new Rect(x + 45, y + 126, 180, 38), "Neue Kampagne beginnen")) game.NewCampaign();
                if (GUI.Button(new Rect(x + 240, y + 126, 180, 38), "Abbrechen")) confirmNew = false;
                return;
            }

            const float inner = 340f;
            float left = panel.center.x - inner / 2f;
            if (game.HasStarted || SaveSystem.HasSave)
            {
                if (GUI.Button(new Rect(left, y + 40, inner, 35), game.HasStarted ? "Weiterspielen" : "Fortsetzen"))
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

            GUI.Label(new Rect(left,y+279,inner,21),$"Sprachausgabe {Mathf.RoundToInt(speech*100)} %");
            float newSpeech=GUI.HorizontalSlider(new Rect(left,y+302,inner,20),speech,0,1);
            GUI.Label(new Rect(left,y+331,inner,21),$"Umgebung {Mathf.RoundToInt(environment*100)} %");
            float newEnvironment=GUI.HorizontalSlider(new Rect(left,y+354,inner,20),environment,0,1);
            if (!Mathf.Approximately(newSensitivity, sensitivity) || !Mathf.Approximately(newVolume, volume)
                || !Mathf.Approximately(newSpeech,speech)||!Mathf.Approximately(newEnvironment,environment))
            {
                sensitivity = newSensitivity;
                volume = newVolume;
                speech=newSpeech;environment=newEnvironment;
                ApplySettings();
                PlayerPrefs.SetFloat("mouseSensitivity", sensitivity);
                PlayerPrefs.SetFloat("volume", volume);
                PlayerPrefs.SetFloat("speechVolume",speech);
                PlayerPrefs.SetFloat("environmentVolume",environment);
                PlayerPrefs.Save();
            }

            DrawPreference(new Rect(left, y + 384, 160, 30), InterfaceSurface.CompactHudKey, "Kompaktes HUD");
            DrawPreference(new Rect(left + 170f, y + 384, 178, 30), InterfaceSurface.LargeSubtitlesKey, "Große Untertitel");
            string controls = Application.isMobilePlatform ? "Touch: Aktion · Datapad · Pause" : "E  Aktion      Tab  Datapad      Esc  Pause";
            GUI.Label(new Rect(left, y + 421, inner, 24), controls, InterfaceSurface.Text());
            if (game.HasStarted)
                GUI.Label(new Rect(left, y + 446, inner, 22), $"Tode · {game.CurrentSave.deathsCount}", InterfaceSurface.Text());
            if (GUI.Button(new Rect(left, y + 470, inner, 34), "Beenden"))
            {
                PlayerPrefs.Save();
                Application.Quit();
            }
        }

        private static void DrawPreference(Rect area, string key, string label)
        {
            bool enabled = PlayerPrefs.GetInt(key, 0) != 0;
            if (GUI.Toggle(area, enabled, label) == enabled) return;
            PlayerPrefs.SetInt(key, enabled ? 0 : 1);
            PlayerPrefs.Save();
        }
    }
}
