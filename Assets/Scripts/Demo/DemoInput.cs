using UnityEngine;

namespace Aetherfall.Demo
{
    [DefaultExecutionOrder(-200)]
    public class DemoInput : MonoBehaviour
    {
        public static DemoInput Current { get; private set; }

        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public bool Fire { get; private set; }
        public bool Winch { get; private set; }
        public bool Reload { get; private set; }
        public bool Interact { get; private set; }
        public bool Boost { get; private set; }
        public bool Glove { get; private set; }
        public bool SwitchWeapon { get; private set; }
        public bool Brake { get; private set; }

        private Rect movementArea;
        private Rect[] buttons;
        private static readonly string[] Labels = { "Feuer", "Laden", "Aktion", "Boost", "Bremse", "Winde", "Waffe", "Handschuh" };

        private void Awake()
        {
            Current = this;
            if (Application.isMobilePlatform) Input.simulateMouseWithTouches = false;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void Update()
        {
            Move = Vector2.ClampMagnitude(new Vector2(
                Axis(KeyCode.D, KeyCode.A, KeyCode.RightArrow, KeyCode.LeftArrow),
                Axis(KeyCode.W, KeyCode.S, KeyCode.UpArrow, KeyCode.DownArrow)), 1f);
            Look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 2f;
            Fire = Input.GetMouseButton(0);
            Winch = Input.GetMouseButton(1);
            Reload = Input.GetKeyDown(KeyCode.R);
            Interact = Input.GetKeyDown(KeyCode.E);
            Boost = Input.GetKey(KeyCode.LeftShift);
            Glove = Input.GetKeyDown(KeyCode.G);
            SwitchWeapon = false;
            Brake = Input.GetKey(KeyCode.Space);

            if (!Application.isMobilePlatform) return;

            UpdateTouchLayout();
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) continue;
                Vector2 screenPoint = new Vector2(touch.position.x, Screen.height - touch.position.y);
                if (movementArea.Contains(screenPoint))
                {
                    Vector2 offset = (screenPoint - movementArea.center) / (movementArea.width * 0.35f);
                    Move = Vector2.ClampMagnitude(new Vector2(offset.x, -offset.y), 1f);
                    continue;
                }
                int button = System.Array.FindIndex(buttons, area => area.Contains(screenPoint));
                switch (button)
                {
                    case 0: Fire = true; break;
                    case 1: Reload |= touch.phase == TouchPhase.Began; break;
                    case 2: Interact |= touch.phase == TouchPhase.Began; break;
                    case 3: Boost = true; break;
                    case 4: Brake = true; break;
                    case 5: Winch = true; break;
                    case 6: SwitchWeapon |= touch.phase == TouchPhase.Began; break;
                    case 7: Glove |= touch.phase == TouchPhase.Began; break;
                    default: Look += touch.deltaPosition * 0.12f; break;
                }
            }
        }

        private static float Axis(KeyCode positive, KeyCode negative, KeyCode alternatePositive, KeyCode alternateNegative)
        {
            return (Input.GetKey(positive) || Input.GetKey(alternatePositive) ? 1f : 0f)
                - (Input.GetKey(negative) || Input.GetKey(alternateNegative) ? 1f : 0f);
        }

        private void UpdateTouchLayout()
        {
            float size = Screen.height * 0.13f;
            float margin = size * 0.18f;
            movementArea = new Rect(margin, Screen.height - 2.45f * size, size * 2.2f, size * 2.2f);
            if (buttons == null) buttons = new Rect[Labels.Length];
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i] = new Rect(
                    Screen.width - margin - (4 - i % 4) * (size + margin),
                    Screen.height - margin - (2 - i / 4) * (size + margin), size, size);
            }
        }

        private void OnGUI()
        {
            if (!Application.isMobilePlatform || buttons == null) return;
            int originalSize = GUI.skin.box.fontSize;
            GUI.skin.box.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.026f), 14, 36);
            GUI.Box(movementArea, "Bewegen");
            for (int i = 0; i < buttons.Length; i++) GUI.Box(buttons[i], Labels[i]);
            GUI.skin.box.fontSize = originalSize;
        }
    }
}
