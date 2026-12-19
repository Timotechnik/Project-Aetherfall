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
                Require(up.Up, "Linker Stick nach oben");

                InputSystem.Update();
                GamepadMenuInput held = navigation.Read(pad);
                Require(!held.Up && !held.Down, "Gedrückte Richtung löst nicht pro Frame erneut aus");

                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = new Vector2(0f, -0.8f) });
                InputSystem.Update();
                GamepadMenuInput reversed = navigation.Read(pad);
                Require(reversed.Down && !reversed.Up, "Linker Stick kehrt die Richtung um");
                Debug.Log("Aetherfall GAMEPAD MENU NAVIGATION PASS · Stickrichtung, Halten und Umkehr");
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