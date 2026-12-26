using UnityEngine;
using UnityEngine.InputSystem;
using Aetherfall.Campaign;
using Aetherfall.UI;
using Aetherfall.Core;

namespace Aetherfall.Player
{
    public readonly struct TouchControlLayout
    {
        public readonly Rect SafeArea;
        public readonly Rect MovementArea;
        public readonly Rect[] Buttons;

        public TouchControlLayout(Rect safeArea, Rect movementArea, Rect[] buttons)
        {
            SafeArea = safeArea;
            MovementArea = movementArea;
            Buttons = buttons;
        }
    }

    public static class TouchControlRouting
    {
        public static bool SelectController(bool mobile, bool touchActive, bool controllerConnected,
            bool controllerActive, bool controllerWasSelected)
        {
            if (!controllerConnected) return false;
            if (mobile && touchActive) return false;
            return controllerActive || controllerWasSelected;
        }

        public static TouchControlLayout CalculateLayout(Rect safeArea, int screenWidth, int screenHeight, int buttonCount)
        {
            if (safeArea.width < 1f || safeArea.height < 1f)
                safeArea = new Rect(0f, 0f, Mathf.Max(screenWidth, 1), Mathf.Max(screenHeight, 1));
            float size = Mathf.Min(safeArea.width / 9f, safeArea.height * 0.13f);
            float margin = size * 0.15f;
            float bottom = screenHeight - safeArea.yMin;
            var movementArea = new Rect(safeArea.xMin + margin, bottom - 2.45f * size, size * 2.2f, size * 2.2f);
            var buttons = new Rect[Mathf.Max(0, buttonCount)];
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i] = new Rect(safeArea.xMax - margin - (4 - i % 4) * (size + margin),
                    bottom - margin - (3 - i / 4) * (size + margin), size, size);
            }
            return new TouchControlLayout(safeArea, movementArea, buttons);
        }

        public static int ResolveRole(Vector2 point, Rect movementArea, Rect[] buttons)
        {
            if (movementArea.Contains(point)) return -2;
            for (int i = 0; i < buttons.Length; i++)
                if (buttons[i].Contains(point)) return i;
            return -1;
        }

        public static void ApplyButton(ref TouchActionState actions,int role,bool held,bool justPressed)
        {
            switch(role)
            {
                case 0: actions.Fire|=held; actions.FirePressed|=justPressed; break;
                case 1: actions.Glove|=justPressed; break;
                case 2: actions.Interact|=justPressed; break;
                case 3: actions.SwitchWeapon|=justPressed; break;
                case 4: actions.Reload|=justPressed; break;
                case 5: actions.Boost|=held; break;
                case 6: actions.Jump|=justPressed; actions.Handbrake|=held; break;
                case 7: actions.Datapad|=justPressed; break;
                case 8: actions.Pause|=justPressed; break;
                case 9: actions.Aim|=held; break;
                case 10: actions.Crouch|=justPressed; break;
                case 11: actions.Melee|=justPressed; break;
            }
        }

        public static void ProcessTouch(TouchRoleMap roles,ref TouchFrameInput frame,int fingerId,
            Vector2 point,Vector2 delta,bool began,bool finished,Rect movementArea,Rect[] buttons)
        {
            if(finished){roles.Remove(fingerId);return;}
            if(began||!roles.TryGetRole(fingerId,out _))
                roles.Set(fingerId,ResolveRole(point,movementArea,buttons));
            if(!roles.TryGetRole(fingerId,out int role))return;
            if(role==-2)
            {
                Vector2 offset=(point-movementArea.center)/(movementArea.width*.35f);
                frame.Move=Vector2.ClampMagnitude(new Vector2(offset.x,-offset.y),1f);
            }
            else if(role<0)frame.Look+=delta*.12f;
            else ApplyButton(ref frame.Actions,role,true,began);
        }
    }

    public struct TouchActionState
    {
        public bool Fire,FirePressed,Glove,Reload,Interact,Boost,Jump,SwitchWeapon,Pause,Datapad,Aim,Crouch,Melee,Handbrake;
    }

    public struct TouchFrameInput
    {
        public Vector2 Move,Look;
        public TouchActionState Actions;
    }

#if UNITY_EDITOR
    internal struct E2EGameplayInput
    {
        internal Vector2 Move, Look;
        internal bool Fire, FirePressed, Glove, Reload, Interact, Boost, Jump, Aim;
    }
#endif

    public sealed class TouchRoleMap
    {
        private readonly System.Collections.Generic.Dictionary<int, int> roles =
            new System.Collections.Generic.Dictionary<int, int>();

        public int Count => roles.Count;
        public void Set(int fingerId, int role) => roles[fingerId] = role;
        public bool TryGetRole(int fingerId, out int role) => roles.TryGetValue(fingerId, out role);
        public bool Remove(int fingerId) => roles.Remove(fingerId);
        public void Clear() => roles.Clear();
    }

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
        public bool JumpHeld { get; private set; }
        public bool SwitchWeapon { get; private set; }
        public bool Pause { get; private set; }
        public bool Datapad { get; private set; }

        public float Accelerate { get; private set; }
        public float Brake { get; private set; }
        public bool Handbrake { get; private set; }
        public bool Aim { get; private set; }
        public bool Melee { get; private set; }
        public bool Crouch { get; private set; }
        public bool ControllerConnected => Gamepad.current != null && Gamepad.current.enabled;
        public bool UsingController => usePad && ControllerConnected;
        public static Gamepad ActiveGamepad => Current && Current.UsingController ? Gamepad.current : null;
        private bool usePad;
        private bool waitForTriggers;
        private bool suspended, unfocused;
        private int resetFrame = -1;
        private Gamepad activePad;
        private bool driving;
        private Rect lastSafe;
        private int lastWidth;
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
            if (device is Gamepad connectedPad && (change == InputDeviceChange.Added || change == InputDeviceChange.Enabled))
            {
                activePad = connectedPad;
                usePad = true;
                ResetControls();
                return;
            }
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

        private readonly TouchRoleMap touchRoles=new TouchRoleMap();
        private Rect movementArea;
        private Rect[] buttons;
        private static readonly string[] Labels = { "Feuer", "Handschuh", "Aktion", "Waffe", "Laden", "Sprint", "Sprung", "Datapad", "Pause", "Zielen", "Ducken", "Nahkampf" };

        internal void ConsumeInteraction()=>Interact=false;
#if UNITY_EDITOR
        internal void ApplyE2EInput(E2EGameplayInput frame)
        {
            Move=Vector2.ClampMagnitude(frame.Move,1f);
            Look=frame.Look;
            Fire=frame.Fire;
            FirePressed=frame.FirePressed;
            Glove=frame.Glove;
            Reload=frame.Reload;
            Interact=frame.Interact;
            Boost=frame.Boost;
            Jump=frame.Jump;
            Aim=frame.Aim;
        }
#endif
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
            JumpHeld=false;
            Aim=Melee=Crouch=false;
            Move = Vector2.zero;
            Look = Vector2.zero;
            Fire = FirePressed = Glove = Reload = Interact = Boost = Jump = SwitchWeapon = Pause = Datapad = false;

        }

#if UNITY_EDITOR
        public System.Func<TouchFrameInput> EditorReplayInput { get; set; }
        private void ApplyEditorReplay(TouchFrameInput frame)
        {
            Move = Vector2.ClampMagnitude(frame.Move, 1f);
            Look = frame.Look;
            Fire = frame.Actions.Fire; FirePressed = frame.Actions.FirePressed;
            Glove = frame.Actions.Glove; Reload = frame.Actions.Reload;
            Interact = frame.Actions.Interact; Boost = frame.Actions.Boost;
            Jump = frame.Actions.Jump; JumpHeld = frame.Actions.Handbrake || Jump;
            Crouch = frame.Actions.Crouch; Aim = frame.Actions.Aim;
            Melee = frame.Actions.Melee; SwitchWeapon = frame.Actions.SwitchWeapon;
            Handbrake = frame.Actions.Handbrake;
        }
#endif

        private void Update()
        {
            ClearFrame();
#if UNITY_EDITOR
            if (EditorReplayInput != null && Time.timeScale > 0f && !WorldLifeServices.ConsumesInput)
            {
                ApplyEditorReplay(EditorReplayInput());
                return;
            }
#endif
            if (suspended || unfocused || resetFrame == Time.frameCount) return;
            var pad = Gamepad.current;
            bool padConnected = pad != null && pad.enabled;
            bool mobile = Application.isMobilePlatform;
            bool vehicle = PlayerController.Instance && PlayerController.Instance.IsInVehicle;
            if (driving != vehicle)
            {
                driving = vehicle;
                ResetControls();
                return;
            }
            bool controllerActive = padConnected && HasControllerActivity(pad);
            bool selectPad = TouchControlRouting.SelectController(mobile, mobile && Input.touchCount > 0,
                padConnected, controllerActive, usePad);
            if (selectPad != usePad)
            {
                usePad = selectPad;
                touchRoles.Clear();
                waitForTriggers = selectPad;
            }
            activePad = padConnected ? pad : null;
            if (WorldLifeServices.ConsumesInput) return;
            if (waitForTriggers && (mobile || !Input.GetMouseButton(0)) && (pad == null || !pad.enabled ||
                (pad.leftTrigger.ReadValue() < .1f && pad.rightTrigger.ReadValue() < .1f)))
                waitForTriggers = false;
            Pause = Input.GetKeyDown(KeyCode.Escape);
            if (UsingController)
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
                JumpHeld = Input.GetKey(KeyCode.Space);

                return;
            }

            LayoutTouchControls();
            if (Time.timeScale == 0f) {touchRoles.Clear();return;}
            if(Input.touchCount==0)touchRoles.Clear();
            var touchFrame=new TouchFrameInput();
            for (int i = 0; i < Input.touchCount; i++)
            {
                UnityEngine.Touch touch = Input.GetTouch(i);
                bool pressed = touch.phase == UnityEngine.TouchPhase.Began;
                bool finished=touch.phase==UnityEngine.TouchPhase.Ended||touch.phase==UnityEngine.TouchPhase.Canceled;
                var point = new Vector2(touch.position.x, Screen.height - touch.position.y);
                TouchControlRouting.ProcessTouch(touchRoles,ref touchFrame,touch.fingerId,point,
                    touch.deltaPosition,pressed,finished,movementArea,buttons);
            }
            Move=touchFrame.Move;
            Look=touchFrame.Look;
            Fire=touchFrame.Actions.Fire;
            FirePressed=touchFrame.Actions.FirePressed;
            Glove=touchFrame.Actions.Glove;
            Reload=touchFrame.Actions.Reload;
            Interact=touchFrame.Actions.Interact;
            Boost=touchFrame.Actions.Boost;
            Jump=touchFrame.Actions.Jump;
            JumpHeld=touchFrame.Actions.Handbrake;
            SwitchWeapon=touchFrame.Actions.SwitchWeapon;
            Pause|=touchFrame.Actions.Pause;
            Datapad=touchFrame.Actions.Datapad;
            Aim=touchFrame.Actions.Aim;
            Crouch=touchFrame.Actions.Crouch;
            Melee=touchFrame.Actions.Melee;
            Handbrake=touchFrame.Actions.Handbrake;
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
            JumpHeld=pad.buttonSouth.isPressed;
            SwitchWeapon=pad.leftShoulder.wasPressedThisFrame;
        }

        private static float Axis(KeyCode positive, KeyCode negative, KeyCode positiveArrow, KeyCode negativeArrow)
        {
            return (Input.GetKey(positive) || Input.GetKey(positiveArrow) ? 1f : 0f)
                - (Input.GetKey(negative) || Input.GetKey(negativeArrow) ? 1f : 0f);
        }

        private static bool HasControllerActivity(Gamepad pad)
        {
            if (pad == null || !pad.enabled) return false;
            if (pad.leftStick.ReadValue().sqrMagnitude > .04f || pad.rightStick.ReadValue().sqrMagnitude > .04f ||
                pad.dpad.ReadValue().sqrMagnitude > .04f || pad.leftTrigger.ReadValue() > .1f ||
                pad.rightTrigger.ReadValue() > .1f) return true;
            return pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonWest.isPressed ||
                pad.buttonNorth.isPressed || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed ||
                pad.leftStickButton.isPressed || pad.rightStickButton.isPressed || pad.startButton.isPressed ||
                pad.selectButton.isPressed;
        }

        private void LayoutTouchControls()
        {
            Rect safe = Screen.safeArea;
            if (lastSafe != safe || lastWidth != Screen.width || lastHeight != Screen.height)
            {
                touchRoles.Clear();
                lastSafe = safe;
                lastWidth = Screen.width;
                lastHeight = Screen.height;
                var layout = TouchControlRouting.CalculateLayout(safe,Screen.width,Screen.height,Labels.Length);
                movementArea = layout.MovementArea;
                buttons = layout.Buttons;
            }
        }

        private void OnGUI()
        {
            if (UsingController || !Application.isMobilePlatform || buttons == null || Time.timeScale == 0f) return;
            var style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.Clamp(Mathf.RoundToInt(buttons[0].width * 0.17f), 10, 32) };
            GUI.Box(movementArea, "Bewegen", style);
            for (int i = 0; i < buttons.Length; i++) GUI.Box(buttons[i], Labels[i], style);
        }
    }
}
