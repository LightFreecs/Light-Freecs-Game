namespace LightMMORPG.Input
{
    /// <summary>Every button-like player action. Index into <see cref="TouchInputState"/> and <see cref="PlayerInputReader"/>.</summary>
    public enum GameAction
    {
        Jump,          // Space / South. Also "fly up" while flying (held).
        Sprint,        // Run (walk otherwise): hold Shift / click L3
        FlyDown,       // Ctrl / D-pad down
        ToggleFlight,  // F / D-pad up
        Dash,          // Q / East
        FlashStep,     // E / R3
        Light,         // LMB / West
        Heavy,         // RMB / North
        Block,         // R (hold) / LT
        Charge,        // C (hold) / D-pad left
        Blast,         // 1 / RT
        Beam,          // 2 (hold + release) / RB
        Surge,         // 3 / D-pad right
        Step,          // Tab / LB: duel plane, hold = run round the opponent (the sidestep is Dash + up / down); was LockOn
        Sword,         // X: the loadout's other weapon (overhaul T5/T6 hotbar; a blade = sword stance: Heavy becomes sword skills)
        Style,         // V: the loadout's other fighting style (overhaul T6 hotbar; gamepad: the Select radial)
        Item1,         // 4: the loadout's first battle item (overhaul T6)
        Item2,         // 5
        Item3,         // 6
        NextWeapon,    // mouse wheel (either way): the other weapon (overhaul T6)
        QuickMenu,     // gamepad Select: tap = the other weapon, hold = the radial (right stick) for styles and items (overhaul T6)
        Crouch,        // Z / D-pad down (on the ground; in the air D-pad down still flies down): targeted combat T2, every mode
    }

    public static class GameActions
    {
        public const int Count = (int)GameAction.Crouch + 1;
    }
}
