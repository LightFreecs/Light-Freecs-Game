using UnityEngine.InputSystem;

namespace LightMMORPG.Input
{
    /// <summary>
    /// Code-built Input System actions (no .inputactions asset). One shared map for the local player.
    /// PC: WASD move, mouse look, Shift sprint, Space jump/fly up, Ctrl fly down, F flight, Q dash, E flash step,
    /// LMB light, RMB heavy, R block, C charge, 1 blast, 2 beam (hold+release), 3 surge, Tab lock-on.
    /// Gamepad: LS move, RS look, L3 sprint, A jump/fly up, B dash, X light, Y heavy, LT block, RT blast, RB beam,
    /// LB flash step, R3 lock-on, D-pad up flight / down fly down (on the ground: crouch) / left charge / right surge. Z crouch.
    /// Hotbar (overhaul T6): X / mouse wheel the other weapon, V the other style, 4 / 5 / 6 items; gamepad Select tap = the other
    /// weapon, Select held = the radial (right stick) for styles and items.
    /// </summary>
    public static class GameInputBindings
    {
        public static InputActionMap Map { get; private set; }
        public static InputAction Move { get; private set; }
        public static InputAction MouseLook { get; private set; }
        public static InputAction StickLook { get; private set; }
        public static InputAction UnlockCursor { get; private set; }
        private static InputAction[] _buttons;

        public static InputAction Get(GameAction a)
        {
            EnsureCreated();
            return _buttons[(int)a];
        }

        public static void EnsureCreated()
        {
            if (Map != null) return;
            Map = new InputActionMap("Gameplay");

            Move = Map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            Move.AddBinding("<Gamepad>/leftStick").WithProcessor("stickDeadzone");

            MouseLook = Map.AddAction("MouseLook", InputActionType.Value, "<Mouse>/delta", expectedControlLayout: "Vector2");
            StickLook = Map.AddAction("StickLook", InputActionType.Value, "<Gamepad>/rightStick", processors: "stickDeadzone", expectedControlLayout: "Vector2");
            UnlockCursor = Map.AddAction("UnlockCursor", InputActionType.Button, "<Keyboard>/escape");

            _buttons = new InputAction[GameActions.Count];
            Button(GameAction.Jump, "<Keyboard>/space", "<Gamepad>/buttonSouth");
            Button(GameAction.Sprint, "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
            Button(GameAction.FlyDown, "<Keyboard>/leftCtrl", "<Gamepad>/dpad/down");
            Button(GameAction.ToggleFlight, "<Keyboard>/f", "<Gamepad>/dpad/up");
            Button(GameAction.Dash, "<Keyboard>/q", "<Gamepad>/buttonEast");
            Button(GameAction.FlashStep, "<Keyboard>/e", "<Gamepad>/rightStickPress");
            Button(GameAction.Light, "<Mouse>/leftButton", "<Gamepad>/buttonWest");
            Button(GameAction.Heavy, "<Mouse>/rightButton", "<Gamepad>/buttonNorth");
            Button(GameAction.Block, "<Keyboard>/r", "<Gamepad>/leftTrigger");
            Button(GameAction.Charge, "<Keyboard>/c", "<Gamepad>/dpad/left");
            Button(GameAction.Blast, "<Keyboard>/1", "<Gamepad>/rightTrigger");
            Button(GameAction.Beam, "<Keyboard>/2", "<Gamepad>/rightShoulder");
            Button(GameAction.Surge, "<Keyboard>/3", "<Gamepad>/dpad/right");
            Button(GameAction.Step, "<Keyboard>/tab", "<Gamepad>/leftShoulder");
            // the hotbar (overhaul T6): X / wheel = the other weapon, V = the other style, 4 / 5 / 6 = items; gamepad Select tap / hold
            Button(GameAction.Sword, "<Keyboard>/x", null);
            Button(GameAction.Style, "<Keyboard>/v", null);
            Button(GameAction.Item1, "<Keyboard>/4", null);
            Button(GameAction.Item2, "<Keyboard>/5", null);
            Button(GameAction.Item3, "<Keyboard>/6", null);
            Button(GameAction.NextWeapon, "<Mouse>/scroll/up", null);
            Button(GameAction.QuickMenu, null, "<Gamepad>/select");
            // targeted combat T2: crouch in every mode (in a duel stick down crouches too). The pad has no free button, so it
            // shares D-pad down with Fly down: on the ground it crouches, in the air it flies down.
            Button(GameAction.Crouch, "<Keyboard>/z", "<Gamepad>/dpad/down");
            // Extra keyboard aliases.
            _buttons[(int)GameAction.Sprint].AddBinding("<Keyboard>/rightShift");
            _buttons[(int)GameAction.FlyDown].AddBinding("<Keyboard>/rightCtrl");
            _buttons[(int)GameAction.NextWeapon].AddBinding("<Mouse>/scroll/down");

            Settings.GameSettings.LoadBindings(Map); // player rebinds (Settings → Controls)
            Map.Enable();
        }

        private static void Button(GameAction a, string kb, string pad)
        {
            var action = Map.AddAction(a.ToString(), InputActionType.Button);
            if (kb != null) action.AddBinding(kb);   // binding 0 = keyboard / mouse (Settings rebinds it); QuickMenu has none
            if (pad != null) action.AddBinding(pad);
            _buttons[(int)a] = action;
        }
    }
}
