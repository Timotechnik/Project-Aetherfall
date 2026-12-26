using System;
using System.Collections.Generic;
using System.Linq;
using Aetherfall.Campaign;
using Aetherfall.Audio;
using Aetherfall.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherfall.UI
{
    internal sealed class CampaignConversation : MonoBehaviour
    {
        internal static bool IsOpen => active && active.scene != null;
        internal static bool ConsumesInput => IsOpen || lastClosedFrame == Time.frameCount || InvestigationBoard.ConsumesInput;
        private static CampaignConversation active;
        private static int lastClosedFrame = -1;
        private DialogueScene scene;
        private List<DialogueLine> lines;
        private Action<DialogueChoice> completed;
        private DialogueChoice answer;
        private int lineIndex;
        private int openedFrame;
        private float advanceAt;
        private int lastAdvanceFrame=-1;
        private Vector2 subtitleScroll;
        private bool autoAdvance;
        private bool playingChoice;
        private int controllerChoice;
        private readonly GamepadMenuNavigation menuNavigation = new GamepadMenuNavigation();
        private ConversationCast cast;
        private DialogueLine CurrentLine => playingChoice ? new DialogueLine("Kaelen",answer.Label) : lineIndex < lines.Count ? lines[lineIndex] : answer?.Response;

        internal void Begin(DialogueScene dialogue, Func<string, string> read, Action<DialogueChoice> onCompleted, Transform actor)
        {
            if (ConsumesInput) return;
            scene = dialogue;
            lines = dialogue.Lines.Where(line => line.Flag == null || read(line.Flag) == line.Value).ToList();
            completed = onCompleted;
            lineIndex = 0;
            answer = null;
            openedFrame = Time.frameCount;
            active = this;
            MainMenuAndPauseUI.SetOverlayState(true);
            menuNavigation.Reset(GameInput.ActiveGamepad);
            autoAdvance=PlayerPrefs.GetInt("dialogueAuto",1)!=0;
            playingChoice=false;
            controllerChoice=0;
            cast=new ConversationCast(actor,lines.Select(l=>l.Speaker).Concat(scene.Choices.Select(choice=>choice.Response.Speaker)));
            SpeakCurrent();
        }

        private void Update()
        {
            if (scene == null || openedFrame == Time.frameCount) return;
            var pad=GameInput.ActiveGamepad;
            if (Input.GetKeyDown(KeyCode.Escape) || (pad != null &&
                (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)))
            {
                Close(false);
                return;
            }
            var menuInput=menuNavigation.Read(pad);
            var gameInput=GameInput.Current;
            cast?.Tick(CurrentLine?.Speaker,CurrentLine?.Text,Time.unscaledDeltaTime);
            if(autoAdvance&&!AwaitingChoice&&Time.unscaledTime>=advanceAt&&(!DialogueVoice.Instance||!DialogueVoice.Instance.Speaking))
            {
                Next();return;
            }
            if(pad!=null)
            {
                if(AwaitingChoice)
                {
                    if(menuInput.Up)controllerChoice=Mathf.Max(0,controllerChoice-1);
                    if(menuInput.Down)controllerChoice=Mathf.Min(scene.Choices.Count-1,controllerChoice+1);
                    if(pad.buttonSouth.wasPressedThisFrame)Choose(controllerChoice);
                }
                else if(pad.buttonSouth.wasPressedThisFrame)Next();
                return;
            }
            if(Application.isMobilePlatform)return;
            if (AwaitingChoice)
            {
                if (gameInput&&gameInput.Interact)
                {
                    gameInput.ConsumeInteraction();
                    Choose(controllerChoice);
                }
                if (Input.GetKeyDown(KeyCode.Alpha1)) Choose(0);
                if (Input.GetKeyDown(KeyCode.Alpha2)) Choose(1);
            }
            else if (gameInput&&gameInput.Interact)
            {
                gameInput.ConsumeInteraction();
                Next();
            }
            else if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return))
                Next();
        }

        private bool AwaitingChoice => lineIndex >= lines.Count && answer == null && scene.Choices.Count > 0;

        private void SpeakCurrent()
        {
            subtitleScroll=Vector2.zero;
            var line=CurrentLine;
            if(line==null){DialogueVoice.Instance?.Stop();advanceAt=float.PositiveInfinity;return;}
            var voice=DialogueVoice.Instance;
            cast?.Select(line.Speaker);
            bool played=voice&&voice.Play(line.Speaker,line.Text,cast?.Speaker(line.Speaker));
            advanceAt=Time.unscaledTime+(played?Mathf.Max(1f,voice.Duration+.35f):Mathf.Clamp(line.Text.Length/13f,2.4f,14f));
        }

        private void Next()
        {
            if(scene==null||AwaitingChoice||lastAdvanceFrame==Time.frameCount)return;
            lastAdvanceFrame=Time.frameCount;
            if(playingChoice){playingChoice=false;SpeakCurrent();return;}
            if (lineIndex + 1 < lines.Count)
                lineIndex++;
            else if (lineIndex < lines.Count && scene.Choices.Count > 0)
                lineIndex = lines.Count;
            else
            {Close(true);return;}
            SpeakCurrent();
        }

        private void Choose(int index)
        {
            if (scene!=null && AwaitingChoice && lastAdvanceFrame!=Time.frameCount && index >= 0 && index < scene.Choices.Count)
            {
                lastAdvanceFrame=Time.frameCount;
                answer=scene.Choices[index];playingChoice=true;SpeakCurrent();
            }
        }

        private void Close(bool finish)
        {
            DialogueVoice.Instance?.Stop();
            cast?.Dispose();cast=null;
            var callback = completed;
            var decision = answer;
            scene = null;
            completed = null;
            lines = null;
            active = null;
            lastClosedFrame = Time.frameCount;
            MainMenuAndPauseUI.SetOverlayState(false);
            if (finish) callback?.Invoke(decision);
        }

        private void OnDestroy()
        {
            if (active == this)
            {
                DialogueVoice.Instance?.Stop();
                cast?.Dispose();cast=null;
                active = null;
                MainMenuAndPauseUI.SetOverlayState(false);
            }
        }

        private void OnGUI()
        {
            if (scene == null) return;
            // Keep the conversation partner and the world visible behind the subtitles.
            using var surface = new InterfaceSurface(730f, 425f);
            const float width = 686f;
            const float height = 238f;
            float x = (surface.Width - width) / 2f;
            float y = surface.Height - height - 19f;

            DialogueLine line = CurrentLine;
            InterfaceSurface.Panel(new Rect(x, y, width, height), line?.Speaker ?? "Kaelen · Antwort auswählen");
            int subtitleSize = PlayerPrefs.GetInt(InterfaceSurface.LargeSubtitlesKey, 0) == 0 ? 17 : 22;
            var style = InterfaceSurface.Text(subtitleSize);
            if (AwaitingChoice)
            {
                for (int i = 0; i < scene.Choices.Count; i++)
                    if (GUI.Button(new Rect(x + 24f, y + 44f + 69f * i, width - 48f, 60f),
                        $"{(GameInput.ActiveGamepad!=null&&i==controllerChoice?"> ":"")}{i + 1}. {scene.Choices[i].Label}", new GUIStyle(GUI.skin.button) { wordWrap = true, fontSize = subtitleSize - 2 }))
                        Choose(i);
            }
            else
            {
                string text=line?.Text??"";
                float contentHeight=style.CalcHeight(new GUIContent(text),width-77);
                subtitleScroll=GUI.BeginScrollView(new Rect(x+28,y+43,width-56,104),subtitleScroll,
                    new Rect(0,0,width-77,Mathf.Max(103,contentHeight)));
                GUI.Label(new Rect(0,0,width-77,Mathf.Max(103,contentHeight)),text,style);
                GUI.EndScrollView();
                bool nextAuto=GUI.Toggle(new Rect(x+28f,y+151f,260f,25f),autoAdvance,"Automatischer Gesprächsfluss");
                if(nextAuto!=autoAdvance){autoAdvance=nextAuto;PlayerPrefs.SetInt("dialogueAuto",autoAdvance?1:0);PlayerPrefs.Save();}
                string label = playingChoice || answer == null && (lineIndex + 1 < lines.Count || scene.Choices.Count > 0)
                    ? "Weiter" : "Gespräch beenden";
                if (GUI.Button(new Rect(x + width - 219f, y + 185f, 192f, 38f), label)) Next();
                if(DialogueVoice.Instance&&DialogueVoice.Instance.Speaking)
                    GUI.Label(new Rect(x+308f,y+151f,160f,25f),"Sprachausgabe läuft");
            }

            if (scene != null && GUI.Button(new Rect(x + 25f, y + 185f, 164f, 38f), "Unterbrechen"))
                Close(false);
        }
    }
}
