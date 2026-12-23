#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Aetherfall.UI
{
    public static class GamepadMenuNavigationRegressionChecks
    {
        public static void Run()
        {
            Gamepad pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                var navigation = new GamepadMenuNavigation();
                InputSystem.QueueStateEvent(pad, new GamepadState());
                InputSystem.Update();
                navigation.Reset(pad);

                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(0f, 0.8f) });
                InputSystem.Update();
                GamepadMenuInput up = navigation.Read(pad);
                Require(up.Up && navigation.StickNavigating, "Linker Stick nach oben und Auswahlzustand");
                Require(!WorldMapView.CanPanWorldMap(false,navigation.StickNavigating),
                    "Der Stick bewegt nicht gleichzeitig Ortsauswahl und Karte");
                Require(WorldMapView.CanPanWorldMap(true,navigation.StickNavigating),
                    "Modifier ermöglicht Kartenpan bei gehaltener Sticknavigation");

                InputSystem.Update();
                GamepadMenuInput held = navigation.Read(pad);
                Require(!held.Up && !held.Down && navigation.StickNavigating,
                    "Gedrückte Richtung löst nicht pro Frame erneut aus und bleibt vom Kartenpanning getrennt");

                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(0f, -0.8f) });
                InputSystem.Update();
                GamepadMenuInput reversed = navigation.Read(pad);
                Require(reversed.Down && !reversed.Up && navigation.StickNavigating,
                    "Linker Stick kehrt die Richtung um");

                InputSystem.QueueStateEvent(pad, new GamepadState());
                InputSystem.Update();
                navigation.Read(pad);
                Require(!navigation.StickNavigating, "Loslassen gibt die analoge Kartensteuerung frei");

                InputSystem.QueueStateEvent(pad, new GamepadState(GamepadButton.DpadUp));
                InputSystem.Update();
                GamepadMenuInput dpad = navigation.Read(pad);
                Require(dpad.Up && !navigation.StickNavigating,
                    $"Steuerkreuz bleibt ohne Analogbewegung verfügbar (up={dpad.Up}, engaged={navigation.StickNavigating}, raw={pad.dpad.up.ReadValue()})");
                Require(Mathf.Approximately(MainMenuAndPauseUI.MovePrivacyScroll(100f, -1f, .5f), 240f),
                    "Rechter Stick scrollt den Rechtetext abwärts");
                Require(Mathf.Approximately(MainMenuAndPauseUI.MovePrivacyScroll(100f, 1f, .5f), 0f),
                    "Rechter Stick scrollt den Rechtetext aufwärts");
                Require(Mathf.Approximately(MainMenuAndPauseUI.MovePrivacyScroll(340f, -1f, .5f), 345f),
                    "Rechter Stick bleibt am Ende des Texts begrenzt");
                Debug.Log("Aetherfall GAMEPAD MENU NAVIGATION PASS · Stick, Halten, Umkehr, Freigabe und Steuerkreuz");
            }
            finally
            {
                InputSystem.RemoveDevice(pad);
            }
        }

        private static void Require(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("Gamepad-Menünavigation: " + name);
        }
    }
}
#endif