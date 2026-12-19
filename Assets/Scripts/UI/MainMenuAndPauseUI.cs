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
        private float speech,environment,music;
        private bool confirmNew;
        private bool showPrivacy;
        private bool confirmDelete;
        private Vector2 privacyScroll;
        private int selected;
        private int handledFrame=-1;
        private int controlIndex;
        private int previousCount=1;
        private readonly GamepadMenuNavigation menuNavigation = new GamepadMenuNavigation();
        private GamepadMenuInput menuInput;

        private void Start()
        {
            sensitivity = ReadSetting("mouseSensitivity", 2.2f, .5f, 6f);
            volume = ReadSetting("volume", .7f, 0f, 1f);
            speech=ReadSetting("speechVolume",1f,0f,1f);
            environment=ReadSetting("environmentVolume",.8f,0f,1f);
            music=ReadSetting("musicVolume",.55f,0f,1f);
            ApplySettings();
            OpenMenu(!GameManager.Instance.HasStarted);
        }

        private void Update()
        {
            var input = GameInput.Current;
            var pad = GameInput.ActiveGamepad;
            menuInput = menuNavigation.Read(pad);
            if(IsMenuOpen&&showPrivacy&&!confirmDelete&&pad!=null)
                privacyScroll.y=MovePrivacyScroll(privacyScroll.y,pad.rightStick.ReadValue().y,Time.unscaledDeltaTime);
            if(IsMenuOpen&&pad!=null&&pad.buttonEast.wasPressedThisFrame)
            {
                if(confirmNew){confirmNew=false;selected=0;}
                else if(showPrivacy){showPrivacy=false;confirmDelete=false;selected=0;}
                else if(GameManager.Instance.HasStarted)OpenMenu(false);
                return;
            }
            if (!CampaignConversation.ConsumesInput && input && input.Pause &&
                (GameManager.Instance.HasStarted || confirmNew || showPrivacy) &&
                !GetComponent<WorkbenchAndInventoryUI>().IsOpen)
            {
                if (confirmNew) {confirmNew = false;selected=0;}
                else if(showPrivacy){showPrivacy=false;confirmDelete=false;selected=0;}
                else OpenMenu(!IsMenuOpen);
            }
        }

        public void OpenMenu(bool open)
        {
            menuNavigation.Reset(GameInput.ActiveGamepad);
            IsMenuOpen = open;
            confirmNew = false;
            showPrivacy = false;
            confirmDelete = false;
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
            if(MusicDirector.Instance)MusicDirector.Instance.SetVolume(volume,music);
        }

        private void OnGUI()
        {
            if (!IsMenuOpen) return;

            var game = GameManager.Instance;
            if(!game)return;
            controlIndex=0;
            var pad=GameInput.ActiveGamepad;
            if(pad!=null&&handledFrame!=Time.frameCount&&Event.current.type==EventType.Repaint)
            {
                if(menuInput.Up)selected=(selected+previousCount-1)%previousCount;
                if(menuInput.Down)selected=(selected+1)%previousCount;
            }
            InterfaceSurface.ShadeScreen();
            using var surface = new InterfaceSurface(610f, 650f);
            Rect panel = surface.Centered(490f, 610f);
            float x = panel.x;
            float y = panel.y;
            InterfaceSurface.Panel(panel, showPrivacy ? "AETHERFALL  /  DATENSCHUTZ UND LIZENZEN" :
                game.HasStarted ? "AETHERFALL  /  PAUSE" : "PROJECT AETHERFALL");

            if(showPrivacy)
            {
                DrawPrivacy(panel,game);
                return;
            }

            if (confirmNew)
            {
                InterfaceSurface.Fill(new Rect(x+25,y+42,440,3),new Color(1f,.55f,.3f));
                string replaceMessage=game.HasUnreadableSave
                    ? "Der vorhandene Spielstand ist nicht lesbar. Er wird erst nach deiner Bestätigung ersetzt."
                    : "Den vorhandenen Spielstand durch eine neue Kampagne ersetzen?";
                GUI.Label(new Rect(x + 45, y + 68, 400, 50), replaceMessage, InterfaceSurface.Text(18));
                if (MenuButton(new Rect(x + 45, y + 126, 180, 38), "Neue Kampagne beginnen")) game.NewCampaign(confirmReplace:true);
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
            else if(game.HasUnreadableSave)
                GUI.Label(new Rect(left,y+40,inner,38),
                    "Spielstand nicht lesbar · bleibt bis zur Bestätigung erhalten",InterfaceSurface.Text(13));

            if (MenuButton(new Rect(left, y + 83, inner, 35), "Neue Kampagne"))
            {
                if (game.HasSavedCampaign || game.HasStarted || game.HasUnreadableSave)
                {confirmNew = true;selected=1;previousCount=2;handledFrame=Time.frameCount;}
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
            GUI.Label(new Rect(left,y+383,inner,21),$"Musik {Mathf.RoundToInt(music*100)} %");
            float newMusic=MenuSlider(new Rect(left,y+406,inner,20),music,0,1);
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

            DrawPreference(new Rect(left, y + 433, 160, 30), InterfaceSurface.CompactHudKey, "Kompaktes HUD");
            DrawPreference(new Rect(left + 170f, y + 433, 178, 30), InterfaceSurface.LargeSubtitlesKey, "Große Untertitel");
            string controls = GameInput.ActiveGamepad!=null ? "Steuerkreuz · X Bestätigen · Options Pause" : Application.isMobilePlatform ? "Touch: Aktion · Datapad · Pause" : "E  Aktion      Tab  Datapad      Esc  Pause";
            GUI.Label(new Rect(left, y + 470, inner, 24), controls, InterfaceSurface.Text());
            if (game.SaveFailed)
                DrawSaveError(new Rect(left, y + 489, inner, 28));
            else if(game.HasStarted||game.HasSavedCampaign)
            {
                float minutes=Mathf.Max(0f,(float)game.CurrentSave.playTimeSeconds/60f);
                GUI.Label(new Rect(left,y+495,inner,22),$"Spielzeit {Mathf.FloorToInt(minutes/60f):00}:{Mathf.FloorToInt(minutes%60f):00} h · Tode {game.CurrentSave.deathsCount}",InterfaceSurface.Text());
            }
            if (MenuButton(new Rect(left, y + 519, inner, 34), "Beenden"))
            {
                PlayerPrefs.Save();
                if (!game.HasStarted || game.SaveProgress()) Application.Quit();
            }
            if (MenuButton(new Rect(left, y + 559, inner, 34), "Datenschutz & Rechte"))
            {
                showPrivacy=true;
                confirmDelete=false;
                selected=0;
                previousCount=2;
                privacyScroll=Vector2.zero;
            }
            FinishNavigation();
        }

        private void DrawPrivacy(Rect panel,GameManager game)
        {
            float x=panel.x+35f;
            float y=panel.y+55f;
            float width=panel.width-70f;
            if(confirmDelete)
            {
                GUI.Label(new Rect(x,y,width,95f),
                    "Der Vorgang entfernt den lokalen Spielstand einschließlich Haupt-, Sicherungs- und Legacy-Datei sowie alle Aetherfall-Einstellungen auf diesem Gerät. Die Aktion kann nicht rückgängig gemacht werden.",
                    InterfaceSurface.Text(17));
                GUI.Label(new Rect(x,y+105f,width,62f),
                    "Das Spiel erstellt beim Löschen keine Sicherung. Bereits vorhandene Android-/Gerätesicherungen werden hier nicht entfernt. Bei einem Datei-Löschfehler bleibt der Hauptstand erhalten.",
                    InterfaceSurface.Text(15));
                if(!string.IsNullOrEmpty(game.DataDeletionMessage))
                    GUI.Label(new Rect(x,y+185f,width,48f),game.DataDeletionMessage,InterfaceSurface.Text(14));
                if(MenuButton(new Rect(x+20f,y+390f,190f,42f),"Endgültig löschen"))
                {
                    confirmDelete=false;
                    selected=0;
                    game.DeleteLocalData();
                }
                if(MenuButton(new Rect(x+230f,y+390f,190f,42f),"Abbrechen"))
                {
                    confirmDelete=false;
                    selected=0;
                }
            }
            else
            {
                privacyScroll=GUI.BeginScrollView(new Rect(x,y,width,255f),privacyScroll,
                    new Rect(0,0,width-18f,600f));
                GUI.Label(new Rect(0,0,width-18f,590f),
                    "Offline-Einzelspiel: Das Spiel fordert keine persönlichen Angaben an und verwendet keine Konten, Werbung oder Telemetrie. Der Quellstand enthält keine Runtime-Netzwerkdienste; das Quellmanifest entfernt INTERNET, doch die vorhandene Test-APK enthält diese Berechtigung weiterhin. Ein neuer Manifest-Merge wurde noch nicht geprüft.\n\n"+
                    "Lokal gespeichert werden Kampagnenfortschritt, Position, Spielzeit, Upgrades, Munition und Einstellungen für Empfindlichkeit, Gesamt-, Sprach-, Musik- und Umgebungslautstärke, HUD und Untertitel. Android-Spielstände sind mit AES-GCM verschlüsselt; der nicht exportierbare Schlüssel liegt im Android Keystore. Der Unity-Editor nutzt für Teststände weiterhin Klartextformat 2.\n\n"+
                    "Komponentenhinweis: Unity Input System 1.7.0 steht unter der Unity Companion License. eSpeak NG und FFmpeg sind Buildwerkzeuge; die Lizenz dieser Werkzeuge klärt nicht die Weitergaberechte an den erzeugten Stimmen. Für Terraintextur, Projekttexte und generierte Clips ist die Herkunft/Freigabe noch nicht belegt.\n\n"+
                    "Dieser Teststand enthält Science-Fiction-Kampf- und Schusswaffendarstellungen. Eine offizielle Altersfreigabe sowie die vollständige Rechte- und Herkunftsbestätigung aller Projektinhalte stehen noch aus.",
                    InterfaceSurface.Text(15));
                GUI.EndScrollView();
                GUI.Label(new Rect(x,y+270f,width,42f),game.DataDeletionMessage,InterfaceSurface.Text(14));
                GUI.Label(new Rect(x,y+320f,width,30f),
                    "Version "+Application.version+" · Quellen-/Lizenzstatus: Prüfung offen, keine Weitergabefreigabe.",
                    InterfaceSurface.Text(13));
                GUI.Label(new Rect(x,y+352f,width,24f),
                    "Rechter Stick: Text scrollen · Kreuz: auswählen · Kreis: zurück",
                    InterfaceSurface.Text(13));
                if(MenuButton(new Rect(x+20f,y+390f,190f,42f),"Zurück"))
                {
                    showPrivacy=false;
                    selected=0;
                }
                if(MenuButton(new Rect(x+230f,y+390f,190f,42f),"Lokale Daten löschen"))
                {
                    confirmDelete=true;
                    selected=0;
                    previousCount=2;
                }
            }
            FinishNavigation();
        }

        private static void DrawSaveError(Rect area)
        {
            var style = InterfaceSurface.Text(14);
            style.normal.textColor = new Color(1f, .48f, .32f);
            GUI.Label(area, "Speichern fehlgeschlagen. Erneut versuchen.", style);
        }

        private static float ReadSetting(string key,float fallback,float minimum,float maximum)
        {
            float value=PlayerPrefs.GetFloat(key,fallback);
            return float.IsNaN(value)||float.IsInfinity(value)?fallback:Mathf.Clamp(value,minimum,maximum);
        }

        internal static float MovePrivacyScroll(float position,float stickY,float deltaTime)
        {
            return Mathf.Clamp(position-stickY*280f*Mathf.Max(0f,deltaTime),0f,345f);
        }

        private bool Focus(Rect area)
        {
            bool focused=GameInput.ActiveGamepad!=null&&controlIndex==selected;
            controlIndex++;
            if(focused)InterfaceSurface.Fill(new Rect(area.x-7,area.y,4,area.height),InterfaceSurface.Accent);
            return focused;
        }

        private bool Confirm(bool focused)
        {
            var pad=GameInput.ActiveGamepad;
            return focused&&pad!=null&&Event.current.type==EventType.Repaint&&handledFrame!=Time.frameCount&&pad.buttonSouth.wasPressedThisFrame;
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