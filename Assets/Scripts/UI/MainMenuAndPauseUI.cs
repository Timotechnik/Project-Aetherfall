using Aetherfall.Audio;
using Aetherfall.Core;
using Aetherfall.Player;
using UnityEngine;
using UnityEngine.InputSystem;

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
        private int selected;
        private int handledFrame=-1;
        private int controlIndex;
        private int previousCount=1;
        private readonly GamepadMenuNavigation menuNavigation = new GamepadMenuNavigation();
        private GamepadMenuInput menuInput;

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
            var pad = Gamepad.current;
            menuInput = menuNavigation.Read(pad);
            if(IsMenuOpen&&Gamepad.current!=null&&Gamepad.current.buttonEast.wasPressedThisFrame)
            {
                if(confirmNew){confirmNew=false;selected=0;}
                else if(GameManager.Instance.HasStarted)OpenMenu(false);
                return;
            }
            if (!CampaignConversation.ConsumesInput && input && input.Pause && (GameManager.Instance.HasStarted || confirmNew) &&
                !GetComponent<WorkbenchAndInventoryUI>().IsOpen)
            {
                if (confirmNew) {confirmNew = false;selected=0;}
                else OpenMenu(!IsMenuOpen);
            }
        }

        public void OpenMenu(bool open)
        {
            menuNavigation.Reset(Gamepad.current);
            IsMenuOpen = open;
            confirmNew = false;
            selected=0;
            SetOverlayState(open);
        }

        public static void SetOverlayState(bool open)
        {
            if (GameInput.Current) GameInput.Current.ResetControls();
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
            if(!game)return;
            controlIndex=0;
            var pad=Gamepad.current;
            if(pad!=null&&handledFrame!=Time.frameCount&&Event.current.type==EventType.Repaint)
            {
                if(menuInput.Up)selected=(selected+previousCount-1)%previousCount;
                if(menuInput.Down)selected=(selected+1)%previousCount;
            }
            InterfaceSurface.ShadeScreen();
            using var surface = new InterfaceSurface(610f, 555f);
            Rect panel = surface.Centered(490f, 515f);
            float x = panel.x;
            float y = panel.y;
            InterfaceSurface.Panel(panel, game.HasStarted ? "AETHERFALL  /  PAUSE" : "PROJECT AETHERFALL");

            if (confirmNew)
            {
                InterfaceSurface.Fill(new Rect(x+25,y+42,440,3),new Color(1f,.55f,.3f));
                GUI.Label(new Rect(x + 45, y + 68, 400, 50), "Den vorhandenen Spielstand durch eine neue Kampagne ersetzen?", InterfaceSurface.Text(18));
                if (MenuButton(new Rect(x + 45, y + 126, 180, 38), "Neue Kampagne beginnen")) game.NewCampaign();
                if (MenuButton(new Rect(x + 240, y + 126, 180, 38), "Abbrechen")) {confirmNew = false;selected=0;}
                if (game.SaveFailed)
                    DrawSaveError(new Rect(x + 45, y + 178, 400, 60));
                FinishNavigation();
                return;
            }

            const float inner = 340f;
            float left = panel.center.x - inner / 2f;
            if (game.HasStarted || game.HasSavedCampaign)
            {
                if (MenuButton(new Rect(left, y + 40, inner, 35), game.HasStarted ? "Weiterspielen" : "Fortsetzen"))
                {
                    game.ContinueCampaign();
                    OpenMenu(false);
                }
            }

            if (MenuButton(new Rect(left, y + 83, inner, 35), "Neue Kampagne"))
            {
                if (game.HasSavedCampaign || game.HasStarted) {confirmNew = true;selected=1;previousCount=2;handledFrame=Time.frameCount;}
                else game.NewCampaign();
            }

            if (game.HasStarted && MenuButton(new Rect(left, y + 126, inner, 35), "Speichern"))
            {
                if (game.SaveProgress(true)) OpenMenu(false);
            }

            InterfaceSurface.Fill(new Rect(left,y+166,inner,1),InterfaceSurface.Accent);
            GUI.Label(new Rect(left, y + 173, inner, 21), $"Blickempfindlichkeit {sensitivity:F1}");
            float newSensitivity = MenuSlider(new Rect(left, y + 196, inner, 20), sensitivity, 0.5f, 6f);
            GUI.Label(new Rect(left, y + 228, inner, 21), $"Lautstärke {Mathf.RoundToInt(volume * 100f)} %");
            float newVolume = MenuSlider(new Rect(left, y + 251, inner, 20), volume, 0f, 1f);

            GUI.Label(new Rect(left,y+279,inner,21),$"Sprachausgabe {Mathf.RoundToInt(speech*100)} %");
            float newSpeech=MenuSlider(new Rect(left,y+302,inner,20),speech,0,1);
            GUI.Label(new Rect(left,y+331,inner,21),$"Umgebung {Mathf.RoundToInt(environment*100)} %");
            float newEnvironment=MenuSlider(new Rect(left,y+354,inner,20),environment,0,1);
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
            string controls = Gamepad.current!=null ? "Steuerkreuz · X Bestätigen · Options Pause" : Application.isMobilePlatform ? "Touch: Aktion · Datapad · Pause" : "E  Aktion      Tab  Datapad      Esc  Pause";
            GUI.Label(new Rect(left, y + 421, inner, 24), controls, InterfaceSurface.Text());
            if (game.SaveFailed)
                DrawSaveError(new Rect(left, y + 440, inner, 28));
            else if(game.HasStarted||game.HasSavedCampaign)
            {
                float minutes=Mathf.Max(0f,(float)game.CurrentSave.playTimeSeconds/60f);
                GUI.Label(new Rect(left,y+446,inner,22),$"Spielzeit {Mathf.FloorToInt(minutes/60f):00}:{Mathf.FloorToInt(minutes%60f):00} h · Tode {game.CurrentSave.deathsCount}",InterfaceSurface.Text());
            }
            if (MenuButton(new Rect(left, y + 470, inner, 34), "Beenden"))
            {
                PlayerPrefs.Save();
                if (!game.HasStarted || game.SaveProgress()) Application.Quit();
            }
            FinishNavigation();
        }

        private static void DrawSaveError(Rect area)
        {
            var style = InterfaceSurface.Text(14);
            style.normal.textColor = new Color(1f, .48f, .32f);
            GUI.Label(area, "Speichern fehlgeschlagen. Erneut versuchen.", style);
        }

        private bool Focus(Rect area)
        {
            bool focused=Gamepad.current!=null&&controlIndex==selected;
            controlIndex++;
            if(focused)InterfaceSurface.Fill(new Rect(area.x-7,area.y,4,area.height),InterfaceSurface.Accent);
            return focused;
        }

        private bool Confirm(bool focused)
        {
            return focused&&Event.current.type==EventType.Repaint&&handledFrame!=Time.frameCount&&Gamepad.current.buttonSouth.wasPressedThisFrame;
        }

        private bool MenuButton(Rect area,string label)
        {
            bool focused=Focus(area);
            var style=new GUIStyle(GUI.skin.button){fontSize=16,fontStyle=focused?FontStyle.Bold:FontStyle.Normal,wordWrap=true};
            style.normal.textColor=focused?InterfaceSurface.Accent:InterfaceSurface.Readable;
            style.hover.textColor=InterfaceSurface.Accent;
            if(focused)InterfaceSurface.Fill(new Rect(area.x-2,area.y-2,area.width+4,area.height+4),InterfaceSurface.Accent);
            return GUI.Button(area,label,style)||Confirm(focused);
        }

        private bool MenuToggle(Rect area,bool value,string label)
        {
            bool focused=Focus(area);
            bool next=GUI.Toggle(area,value,label);
            return Confirm(focused)?!value:next;
        }

        private float MenuSlider(Rect area,float value,float min,float max)
        {
            bool focused=Focus(area);
            float next=GUI.HorizontalSlider(area,value,min,max);
            if(focused&&Event.current.type==EventType.Repaint&&handledFrame!=Time.frameCount)
            {
                var pad=Gamepad.current;
                float step=(max-min)/20f;
                if(menuInput.Left)next-=step;
                if(menuInput.Right)next+=step;
            }
            return Mathf.Clamp(next,min,max);
        }

        private void FinishNavigation()
        {
            if(Event.current.type!=EventType.Repaint)return;
            previousCount=Mathf.Max(1,controlIndex);
            selected=Mathf.Clamp(selected,0,previousCount-1);
            handledFrame=Time.frameCount;
        }

        private void DrawPreference(Rect area, string key, string label)
        {
            bool enabled = PlayerPrefs.GetInt(key, 0) != 0;
            if (MenuToggle(area, enabled, label) == enabled) return;
            PlayerPrefs.SetInt(key, enabled ? 0 : 1);
            PlayerPrefs.Save();
        }
    }
}