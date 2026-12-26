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
        private float speech,environment,music;
        private bool confirmNew;

        private void Start()
        {
            sensitivity = PlayerPrefs.GetFloat("mouseSensitivity", 2.2f);
            volume = PlayerPrefs.GetFloat("volume", 0.7f);
            speech=PlayerPrefs.GetFloat("speechVolume",1f);
            environment=PlayerPrefs.GetFloat("environmentVolume",.8f);
            music=PlayerPrefs.GetFloat("musicVolume",.55f);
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
            if(DialogueVoice.Instance)DialogueVoice.Instance.SetVolume(volume,speech);
            if(RegionalSoundscape.Instance)RegionalSoundscape.Instance.SetVolume(volume,environment);
            if(MusicDirector.Instance)MusicDirector.Instance.SetVolume(volume,music);
        }

        private void OnGUI()
        {
            if (!IsMenuOpen) return;

            var game = GameManager.Instance;
            GUI.Box(new Rect(0, 0, Screen.width, Screen.height), "");
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 610f, Screen.height / 575f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            const float width = 470f;
            const float height = 540f;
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

            GUI.Label(new Rect(left,y+279,inner,21),$"Sprachausgabe {Mathf.RoundToInt(speech*100)} %");
            float newSpeech=GUI.HorizontalSlider(new Rect(left,y+302,inner,20),speech,0,1);
            GUI.Label(new Rect(left,y+331,inner,21),$"Umgebung {Mathf.RoundToInt(environment*100)} %");
            float newEnvironment=GUI.HorizontalSlider(new Rect(left,y+354,inner,20),environment,0,1);
            GUI.Label(new Rect(left,y+383,inner,21),$"Musik {Mathf.RoundToInt(music*100)} %");
            float newMusic=GUI.HorizontalSlider(new Rect(left,y+406,inner,20),music,0,1);
            if (!Mathf.Approximately(newSensitivity, sensitivity) || !Mathf.Approximately(newVolume, volume)
                || !Mathf.Approximately(newSpeech,speech)||!Mathf.Approximately(newEnvironment,environment)
                ||!Mathf.Approximately(newMusic,music))
            {
                sensitivity = newSensitivity;
                volume = newVolume;
                speech=newSpeech;environment=newEnvironment;music=newMusic;
                ApplySettings();
                PlayerPrefs.SetFloat("mouseSensitivity", sensitivity);
                PlayerPrefs.SetFloat("volume", volume);
                PlayerPrefs.SetFloat("speechVolume",speech);
                PlayerPrefs.SetFloat("environmentVolume",environment);
                PlayerPrefs.SetFloat("musicVolume",music);
                PlayerPrefs.Save();
            }

            string status = game.CurrentSave.deathsCount == 0 ? "Perfekter Lauf · 0 Tode" : $"Tode · {game.CurrentSave.deathsCount}";
            GUI.Label(new Rect(left, y + 443, inner, 25), status);
            if (GUI.Button(new Rect(left, y + 486, inner, 34), "Beenden"))
            {
                PlayerPrefs.Save();
                Application.Quit();
            }
            GUI.matrix = previous;
        }
    }
}
