using UnityEngine;
using UnityEngine.InputSystem;
using Aetherfall.Campaign;
using Aetherfall.UI;
using Aetherfall.Core;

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
        public bool ControllerConnected => usePad && Gamepad.current != null;
        private bool usePad;
        private bool waitForTriggers;
        private bool suspended, unfocused;
        private int resetFrame = -1;
        private Gamepad activePad;
        private bool driving;
        private Rect lastSafe;
        private int lastHeight;

        internal void ResetControls()
        {
            ClearFrame();
            touchRoles.Clear();
            waitForTriggers = true;
            resetFrame = Time.frameCount;
        }

        private void OnEnable() => InputSystem.onDeviceChange += DeviceChanged;
        private void OnDisable()
        {
            InputSystem.onDeviceChange -= DeviceChanged;
            ResetControls();
        }

        private void DeviceChanged(InputDevice device, InputDeviceChange change)
        {
            if (device != activePad || (change != InputDeviceChange.Removed &&
                change != InputDeviceChange.Disconnected && change != InputDeviceChange.Disabled)) return;
            activePad = null;
            bool lostControl = usePad;
            usePad = false;
            if (lostControl) Interrupt();
        }

        private void OnApplicationPause(bool paused)
        {
            suspended = paused;
            if (paused) Interrupt();
            else ResetControls();
        }

        private void OnApplicationFocus(bool focused)
        {
            unfocused = !focused;
            if (!focused) Interrupt();
            else ResetControls();
        }

        private void Interrupt()
        {
            ResetControls();
            var game = GameManager.Instance;
            var menu = GetComponent<MainMenuAndPauseUI>();
            if (game && game.HasStarted && menu && Time.timeScale > 0f)
                menu.OpenMenu(true);
        }

        private static bool PadActivity(Gamepad pad) =>
            pad.leftStick.ReadValue().sqrMagnitude > .09f || pad.rightStick.ReadValue().sqrMagnitude > .09f ||
            pad.leftTrigger.wasPressedThisFrame || pad.rightTrigger.wasPressedThisFrame ||
            pad.buttonSouth.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame ||
            pad.buttonEast.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame ||
            pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame ||
            pad.leftStickButton.wasPressedThisFrame || pad.rightStickButton.wasPressedThisFrame ||
            pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame ||
            pad.dpad.ReadValue().sqrMagnitude > .1f;
        private readonly System.Collections.Generic.Dictionary<int,int> touchRoles=new System.Collections.Generic.Dictionary<int,int>();
        private Rect movementArea;
        private Rect[] buttons;
        private static readonly string[] Labels = { "Feuer", "Handschuh", "Aktion", "Waffe", "Laden", "Sprint", "Sprung", "Datapad", "Pause", "Zielen", "Ducken", "Nahkampf" };

        internal void ConsumeInteraction()=>Interact=false;
        private void Awake()
        {
            Current = this;
            activePad = Gamepad.current;
            usePad = activePad != null;
        }
        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void ClearFrame()
        {
            Accelerate=Brake=0f;
            Handbrake=false;
            Aim=Melee=Crouch=false;
            Move = Vector2.zero;
            Look = Vector2.zero;
            Fire = FirePressed = Glove = Reload = Interact = Boost = Jump = SwitchWeapon = Pause = Datapad = false;

        }

        private void Update()
        {
            ClearFrame();
            if (suspended || unfocused || resetFrame == Time.frameCount || WorldLifeServices.ConsumesInput) return;
            var pad = Gamepad.current;
            bool mobile = Application.isMobilePlatform;
            bool vehicle = PlayerController.Instance && PlayerController.Instance.IsInVehicle;
            if (driving != vehicle)
            {
                driving = vehicle;
                ResetControls();
                return;
            }
            if (mobile && Input.touchCount > 0)
            {
                if (usePad)
                {
                    // Reveal touch controls without activating an invisible button.
                    usePad = false;
                    ResetControls();
                    LayoutTouchControls();
                    return;
                }
            }
            else if (pad != null && pad.enabled && PadActivity(pad))
            {
                activePad = pad;
                usePad = true;
            }
            if (pad == null || !pad.enabled) usePad = false;
            if (waitForTriggers && (mobile || !Input.GetMouseButton(0)) && (pad == null || !pad.enabled ||
                (pad.leftTrigger.ReadValue() < .1f && pad.rightTrigger.ReadValue() < .1f)))
                waitForTriggers = false;
            Pause = Input.GetKeyDown(KeyCode.Escape);
            if (ControllerConnected)
            {
                touchRoles.Clear();
                ReadController(pad);
                return;
            }
            if (!mobile)
            {
                Datapad = Input.GetKeyDown(KeyCode.Tab);
                if (Time.timeScale == 0f) return;
                Move = Vector2.ClampMagnitude(new Vector2(
                    Axis(KeyCode.D, KeyCode.A, KeyCode.RightArrow, KeyCode.LeftArrow),
                    Axis(KeyCode.W, KeyCode.S, KeyCode.UpArrow, KeyCode.DownArrow)), 1f);
                Look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
                Fire = !waitForTriggers && Input.GetMouseButton(0);
                FirePressed = !waitForTriggers && Input.GetMouseButtonDown(0);
                Glove = Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.G);
                Aim=Input.GetKey(KeyCode.LeftAlt);
                Melee=Input.GetKeyDown(KeyCode.V);
                Crouch=Input.GetKeyDown(KeyCode.C);
                Reload = Input.GetKeyDown(KeyCode.R);
                Interact = Input.GetKeyDown(KeyCode.E);
                Boost = Input.GetKey(KeyCode.LeftShift);
                Jump = Input.GetKeyDown(KeyCode.Space);

                return;
            }

            LayoutTouchControls();
            if (Time.timeScale == 0f) {touchRoles.Clear();return;}
            if(Input.touchCount==0)touchRoles.Clear();
            for (int i = 0; i < Input.touchCount; i++)
            {
                UnityEngine.Touch touch = Input.GetTouch(i);
                if (touch.phase == UnityEngine.TouchPhase.Ended || touch.phase == UnityEngine.TouchPhase.Canceled) {touchRoles.Remove(touch.fingerId);continue;}
                bool pressed = touch.phase == UnityEngine.TouchPhase.Began;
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
            Pause |= pad.startButton.wasPressedThisFrame;
            Datapad=pad.selectButton.wasPressedThisFrame;
            if(Time.timeScale==0f)return;
            Move=Vector2.ClampMagnitude(pad.leftStick.ReadValue(),1f);
            Look=pad.rightStick.ReadValue()*90f*Time.unscaledDeltaTime;
            if (!waitForTriggers)
            {
                Accelerate=pad.rightTrigger.ReadValue();
                Brake=pad.leftTrigger.ReadValue();
                Aim=pad.leftTrigger.isPressed;
                Fire=pad.rightTrigger.isPressed;
                FirePressed=pad.rightTrigger.wasPressedThisFrame;
            }
            Handbrake=pad.buttonSouth.isPressed;
            Melee=pad.rightStickButton.wasPressedThisFrame;
            Crouch=pad.buttonEast.wasPressedThisFrame;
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
            if (safe.width < 1f || safe.height < 1f) safe = new Rect(0,0,Screen.width,Screen.height);
            if (lastSafe != safe || lastHeight != Screen.height)
            {
                touchRoles.Clear();
                lastSafe = safe;
                lastHeight = Screen.height;
            }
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
