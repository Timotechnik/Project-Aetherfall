using UnityEngine;
using UnityEngine.InputSystem;
using Aetherfall.Campaign;

namespace Aetherfall.Player
{
    [DefaultExecutionOrder(-200)]
    public class GameInput : MonoBehaviour
    {
        public static GameInput Current { get; private set; }

        public Vector2 Move { get; private set; }
        public Vector2 Look { get; private set; }
        public bool Fire { get; private set; }
        public bool FirePressed { get; private set; }
        public bool Glove { get; private set; }
        public bool Reload { get; private set; }
        public bool Interact { get; private set; }
        public bool Boost { get; private set; }
        public bool Jump { get; private set; }
        public bool SwitchWeapon { get; private set; }
        public bool Pause { get; private set; }
        public bool Datapad { get; private set; }

        public float Accelerate { get; private set; }
        public float Brake { get; private set; }
        public bool Handbrake { get; private set; }
        public bool Aim { get; private set; }
        public bool Melee { get; private set; }
        public bool Crouch { get; private set; }
        public bool ControllerConnected => Gamepad.current != null;
        private readonly System.Collections.Generic.Dictionary<int,int> touchRoles=new System.Collections.Generic.Dictionary<int,int>();
        private Rect movementArea;
        private Rect[] buttons;
        private static readonly string[] Labels = { "Feuer", "Handschuh", "Aktion", "Waffe", "Laden", "Sprint", "Sprung", "Datapad", "Pause", "Zielen", "Ducken", "Nahkampf" };

        internal void ConsumeInteraction()=>Interact=false;
        private void Awake() => Current = this;
        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void Update()
        {
            Accelerate=Brake=0f;
            Handbrake=false;
            Aim=Melee=Crouch=false;
            Move = Vector2.zero;
            Look = Vector2.zero;
            Fire = FirePressed = Glove = Reload = Interact = Boost = Jump = SwitchWeapon = Pause = Datapad = false;

            if(WorldLifeServices.ConsumesInput)return;
            if(Gamepad.current != null)
            {
                touchRoles.Clear();
                ReadController(Gamepad.current);
                return;
            }
            if (!Application.isMobilePlatform)
            {
                Move = Vector2.ClampMagnitude(new Vector2(
                    Axis(KeyCode.D, KeyCode.A, KeyCode.RightArrow, KeyCode.LeftArrow),
                    Axis(KeyCode.W, KeyCode.S, KeyCode.UpArrow, KeyCode.DownArrow)), 1f);
                Look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
                Fire = Input.GetMouseButton(0);
                FirePressed = Input.GetMouseButtonDown(0);
                Glove = Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.G);
                Aim=Input.GetKey(KeyCode.LeftAlt);
                Melee=Input.GetKeyDown(KeyCode.V);
                Crouch=Input.GetKeyDown(KeyCode.C);
                Reload = Input.GetKeyDown(KeyCode.R);
                Interact = Input.GetKeyDown(KeyCode.E);
                Boost = Input.GetKey(KeyCode.LeftShift);
                Jump = Input.GetKeyDown(KeyCode.Space);
                Pause = Input.GetKeyDown(KeyCode.Escape);
                Datapad = Input.GetKeyDown(KeyCode.Tab);
                return;
            }

            LayoutTouchControls();
            if (Time.timeScale == 0f) {touchRoles.Clear();return;}
            if(Input.touchCount==0)touchRoles.Clear();
            for (int i = 0; i < Input.touchCount; i++)
            {
                UnityEngine.Touch touch = Input.GetTouch(i);
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled) {touchRoles.Remove(touch.fingerId);continue;}
                bool pressed = touch.phase == TouchPhase.Began;
                var point = new Vector2(touch.position.x, Screen.height - touch.position.y);
                if(pressed)touchRoles[touch.fingerId]=movementArea.Contains(point)?-2:System.Array.FindIndex(buttons,area=>area.Contains(point));
                if(!touchRoles.TryGetValue(touch.fingerId,out int role))continue;
                if (role==-2)
                {
                    Vector2 offset = (point - movementArea.center) / (movementArea.width * 0.35f);
                    Move = Vector2.ClampMagnitude(new Vector2(offset.x, -offset.y), 1f);
                    continue;
                }

                int button = role;
                switch (button)
                {
                    case 0: Fire = true; FirePressed |= pressed; break;
                    case 1: Glove |= pressed; break;
                    case 2: Interact |= pressed; break;
                    case 3: SwitchWeapon |= pressed; break;
                    case 4: Reload |= pressed; break;
                    case 5: Boost = true; break;
                    case 6: Jump |= pressed; Handbrake=true; break;
                    case 7: Datapad |= pressed; break;
                    case 8: Pause |= pressed; break;
                    case 9: Aim = true; break;
                    case 10: Crouch |= pressed; break;
                    case 11: Melee |= pressed; break;
                    default: Look += touch.deltaPosition * 0.12f; break;
                }
            }
        }

        private void ReadController(Gamepad pad)
        {
            Pause=pad.startButton.wasPressedThisFrame;
            Datapad=pad.selectButton.wasPressedThisFrame;
            if(Time.timeScale==0f)return;
            Move=Vector2.ClampMagnitude(pad.leftStick.ReadValue(),1f);
            Look=pad.rightStick.ReadValue()*90f*Time.unscaledDeltaTime;
            Accelerate=pad.rightTrigger.ReadValue();
            Brake=pad.leftTrigger.ReadValue();
            Handbrake=pad.buttonSouth.isPressed;
            Aim=pad.leftTrigger.isPressed;
            Melee=pad.rightStickButton.wasPressedThisFrame;
            Crouch=pad.buttonEast.wasPressedThisFrame;
            Fire=pad.rightTrigger.isPressed;
            FirePressed=pad.rightTrigger.wasPressedThisFrame;
            Glove=pad.rightShoulder.wasPressedThisFrame;
            Reload=pad.buttonWest.wasPressedThisFrame;
            Interact=pad.buttonNorth.wasPressedThisFrame;
            Boost=pad.leftStickButton.isPressed;
            Jump=pad.buttonSouth.wasPressedThisFrame;
            SwitchWeapon=pad.leftShoulder.wasPressedThisFrame;
        }

        private static float Axis(KeyCode positive, KeyCode negative, KeyCode positiveArrow, KeyCode negativeArrow)
        {
            return (Input.GetKey(positive) || Input.GetKey(positiveArrow) ? 1f : 0f)
                - (Input.GetKey(negative) || Input.GetKey(negativeArrow) ? 1f : 0f);
        }

        private void LayoutTouchControls()
        {
            Rect safe = Screen.safeArea;
            float size = Mathf.Min(safe.width / 9f, safe.height * 0.13f);
            float margin = size * 0.15f;
            float bottom = Screen.height - safe.yMin;
            movementArea = new Rect(safe.xMin + margin, bottom - 2.45f * size, size * 2.2f, size * 2.2f);
            buttons ??= new Rect[Labels.Length];
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i] = new Rect(safe.xMax - margin - (4 - i % 4) * (size + margin),
                    bottom - margin - (3 - i / 4) * (size + margin), size, size);
            }
        }

        private void OnGUI()
        {
            if (ControllerConnected || !Application.isMobilePlatform || buttons == null || Time.timeScale == 0f) return;
            var style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.Clamp(Mathf.RoundToInt(buttons[0].width * 0.17f), 10, 32) };
            GUI.Box(movementArea, "Bewegen", style);
            for (int i = 0; i < buttons.Length; i++) GUI.Box(buttons[i], Labels[i], style);
        }
    }
}
