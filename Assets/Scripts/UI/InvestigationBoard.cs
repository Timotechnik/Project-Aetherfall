using System;
using Aetherfall.Campaign;
using Aetherfall.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherfall.UI
{
    internal sealed class InvestigationBoard : MonoBehaviour
    {
        internal static bool ConsumesInput => active && active.file != null || lastClosedFrame == Time.frameCount;
        internal static bool IsOpen => active && active.file != null;
        internal InvestigationCase CurrentCase => file;
        internal int SelectedChoice => choice;
        internal bool HasSelection => selected != null;
        private static InvestigationBoard active;
        private static int lastClosedFrame = -1;
        private InvestigationCase file;
        private EvidenceConclusion selected;
        private Action onComplete;
        private Vector2 notesScroll;
        private int openedFrame;
        private int choice;
        private int lastMoveFrame=-1;
        private readonly GamepadMenuNavigation menuNavigation = new GamepadMenuNavigation();

        internal void Open(InvestigationCase investigation, Action completed)
        {
            if (ConsumesInput || CampaignConversation.IsOpen) return;
            active = this;
            file = investigation;
            onComplete = completed;
            selected = null;
            notesScroll = Vector2.zero;
            openedFrame = Time.frameCount;
            choice=0;
            MainMenuAndPauseUI.SetOverlayState(true);
            menuNavigation.Reset(GameInput.ActiveGamepad);
        }

        private void Update()
        {
            if (file == null || openedFrame == Time.frameCount) return;
            var pad=GameInput.ActiveGamepad;
            if (Input.GetKeyDown(KeyCode.Escape) || (pad != null &&
                (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)))
            {
                Close(false);
                return;
            }
            var menuInput=menuNavigation.Read(pad);
            if(pad!=null)
            {
                notesScroll.y=Mathf.Max(0,notesScroll.y-pad.rightStick.ReadValue().y*220f*Time.unscaledDeltaTime);
                if(selected==null)
                {
                    if(menuInput.Up)choice=Mathf.Max(0,choice-1);
                    if(menuInput.Down)choice=Mathf.Min(file.Conclusions.Count-1,choice+1);
                    if(pad.buttonSouth.wasPressedThisFrame)Select(choice);
                }
                else if(pad.buttonSouth.wasPressedThisFrame)Confirm();
                return;
            }
            if(Application.isMobilePlatform)return;
            var input=GameInput.Current;
            if (selected == null)
            {
                if(input&&Mathf.Abs(input.Move.y)>.65f&&lastMoveFrame!=Time.frameCount)
                {
                    choice=(choice+(input.Move.y>0f?file.Conclusions.Count-1:1))%file.Conclusions.Count;
                    lastMoveFrame=Time.frameCount;
                }
                if(input&&input.Interact)
                {
                    input.ConsumeInteraction();
                    Select(choice);
                }
                if (Input.GetKeyDown(KeyCode.Alpha1)) Select(0);
                if (Input.GetKeyDown(KeyCode.Alpha2)) Select(1);
                if (Input.GetKeyDown(KeyCode.Alpha3)) Select(2);
            }
            else if (input&&input.Interact)
            {
                input.ConsumeInteraction();
                Confirm();
            }
            else if (Input.GetKeyDown(KeyCode.Return))
                Confirm();
        }

        private void Select(int index) => selected = file.Conclusions[index];

        private void Confirm()
        {
            if (selected.Correct) Close(true);
            else selected = null;
        }

        private void Close(bool solved)
        {
            var action = onComplete;
            onComplete = null;
            active = null;
            file = null;
            selected = null;
            lastClosedFrame = Time.frameCount;
            MainMenuAndPauseUI.SetOverlayState(false);
            if (solved) action?.Invoke();
        }

        private void OnDestroy()
        {
            if (active == this)
            {
                active = null;
                MainMenuAndPauseUI.SetOverlayState(false);
            }
        }

        private void OnGUI()
        {
            if (file == null) return;
            InterfaceSurface.ShadeScreen();
            using var surface = new InterfaceSurface(862f, 465f);
            Rect panel = surface.Centered(820f, 430f);
            float x = panel.x;
            float y = panel.y;
            InterfaceSurface.Panel(panel, file.Title);
            var label = InterfaceSurface.Text();
            var button = new GUIStyle(GUI.skin.button) { wordWrap = true, fontSize = 14 };
            GUI.Label(new Rect(x + 24f, y + 38f, 329f, 38f), "Gesicherte Belege", label);
            GUI.Label(new Rect(x + 397f, y + 38f, 398f, 57f), file.Question, label);
            string notes = "";
            for (int i = 0; i < file.Clues.Count; i++)
                notes += $"{i + 1}. {file.Clues[i].Title}\n{file.Clues[i].Text}\n\n";
            float notesHeight = label.CalcHeight(new GUIContent(notes), 338f);
            notesScroll = GUI.BeginScrollView(new Rect(x + 23f, y + 75f, 358f, 290f), notesScroll,
                new Rect(0f, 0f, 339f, Mathf.Max(290f, notesHeight)));
            GUI.Label(new Rect(0f, 0f, 338f, notesHeight), notes, label);
            GUI.EndScrollView();

            if (selected == null)
            {
                for (int i = 0; i < file.Conclusions.Count; i++)
                    if (GUI.Button(new Rect(x + 400f, y + 106f + i * 70f, 395f, 60f),
                        $"{(GameInput.ActiveGamepad!=null&&i==choice?"> ":"")}{i + 1}. {file.Conclusions[i].Text}", button)) Select(i);
            }
            else
            {
                GUI.Label(new Rect(x + 399f, y + 104f, 392f, 136f), selected.Feedback, label);
                if (GUI.Button(new Rect(x + 400f, y + 253f, 395f, 49f),
                    selected.Correct ? "Befund ins Datapad übernehmen" : "Belege erneut vergleichen", button))
                    Confirm();
            }
            if (file != null && GUI.Button(new Rect(x + 24f, y + 382f, 170f, 31f), "Schließen", button)) Close(false);
        }
    }
}
