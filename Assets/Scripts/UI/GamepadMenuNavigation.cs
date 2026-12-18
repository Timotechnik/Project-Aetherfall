using UnityEngine;
using UnityEngine.InputSystem;

namespace Aetherfall.UI
{
    internal readonly struct GamepadMenuInput
    {
        internal readonly bool Up;
        internal readonly bool Down;
        internal readonly bool Left;
        internal readonly bool Right;

        internal GamepadMenuInput(bool up, bool down, bool left, bool right)
        {
            Up = up;
            Down = down;
            Left = left;
            Right = right;
        }
    }

    internal sealed class GamepadMenuNavigation
    {
        private const float PressThreshold = 0.65f;
        private const float ReleaseThreshold = 0.35f;
        private int previousVertical;
        private int previousHorizontal;

        internal void Reset(Gamepad gamepad)
        {
            Vector2 stick = gamepad != null && gamepad.enabled ? gamepad.leftStick.ReadValue() : Vector2.zero;
            previousVertical = Direction(stick.y, 0);
            previousHorizontal = Direction(stick.x, 0);
        }

        internal GamepadMenuInput Read(Gamepad gamepad)
        {
            if (gamepad == null || !gamepad.enabled)
            {
                previousVertical = 0;
                previousHorizontal = 0;
                return default;
            }

            Vector2 stick = gamepad.leftStick.ReadValue();
            int vertical = Direction(stick.y, previousVertical);
            int horizontal = Direction(stick.x, previousHorizontal);
            var input = new GamepadMenuInput(
                gamepad.dpad.up.wasPressedThisFrame || vertical > 0 && previousVertical <= 0,
                gamepad.dpad.down.wasPressedThisFrame || vertical < 0 && previousVertical >= 0,
                gamepad.dpad.left.wasPressedThisFrame || horizontal < 0 && previousHorizontal >= 0,
                gamepad.dpad.right.wasPressedThisFrame || horizontal > 0 && previousHorizontal <= 0);
            previousVertical = vertical;
            previousHorizontal = horizontal;
            return input;
        }

        private static int Direction(float value, int previous)
        {
            if (previous > 0 && value > ReleaseThreshold) return 1;
            if (previous < 0 && value < -ReleaseThreshold) return -1;
            if (value >= PressThreshold) return 1;
            if (value <= -PressThreshold) return -1;
            return 0;
        }
    }
}