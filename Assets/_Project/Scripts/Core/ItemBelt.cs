namespace LightMMORPG.Core
{
    /// <summary>The in-match quick inventory's rules (overhaul T6, docs/OVERHAUL_PLAN.md): the numbers both the owner and the server use.</summary>
    public static class Hotbar
    {
        /// <summary>A weapon swap is a draw: this long with no attacks and no guard (you're open). Not during an attack or a stun.</summary>
        public const float DrawTime = 0.3f;
        /// <summary>After a style swap: no attacks while the stance flourish (Technique.flourish) plays.</summary>
        public const float FlourishLock = 0.35f;
        /// <summary>Gamepad: Select held this long opens the radial (a shorter press is a tap: the other weapon).</summary>
        public const float RadialHold = 0.25f;
        /// <summary>Gamepad radial: the right stick must be pushed this far to pick an entry.</summary>
        public const float RadialDeadzone = 0.5f;
        /// <summary>The radial's entries: styles 1 / 2, then items 1-3.</summary>
        public const int RadialEntries = 5;
    }

    /// <summary>
    /// Battle items' charges and cooldowns for one fighter (overhaul T6), pure so the server and the owner's prediction run the same
    /// rules. Charges are per life (<see cref="Reset"/> at spawn and every respawn); each use starts the item's cooldown. Slots are the
    /// loadout's three item slots.
    /// </summary>
    public sealed class ItemBelt
    {
        public const int Slots = 3;
        private readonly int[] _charges = new int[Slots];
        private readonly double[] _readyAt = new double[Slots];
        private readonly float[] _cooldown = new float[Slots];

        /// <summary>Full charges for every item in the loadout, no cooldowns (a new life).</summary>
        public void Reset(Loadout l)
        {
            for (int i = 0; i < Slots; i++)
            {
                var g = l?.GearAt(GearKind.Item, i);
                _charges[i] = g != null ? g.Charges : 0;
                _readyAt[i] = 0.0;
                _cooldown[i] = g != null ? g.Cooldown : 0f;
            }
        }

        public int Charges(int slot) => Valid(slot) ? _charges[slot] : 0;

        /// <summary>
        /// The item in a slot could be used at <paramref name="now"/>: there is one, it has a charge left and is off cooldown
        /// (<paramref name="slack"/> seconds early is allowed: the server's allowance for the owner's timing jitter).
        /// </summary>
        public bool CanUse(Loadout l, int slot, double now, double slack = 0.0) =>
            Valid(slot) && l?.GearAt(GearKind.Item, slot) != null && _charges[slot] > 0 && now + slack >= _readyAt[slot];

        /// <summary>Spend a charge and start the cooldown; false (nothing changed) when it can't be used now.</summary>
        public bool TryUse(Loadout l, int slot, double now, double slack = 0.0)
        {
            if (!CanUse(l, slot, now, slack)) return false;
            var g = l.GearAt(GearKind.Item, slot);
            _charges[slot]--;
            _cooldown[slot] = g.Cooldown;
            _readyAt[slot] = now + g.Cooldown;
            return true;
        }

        /// <summary>Remaining cooldown, 1 (just used) to 0 (ready).</summary>
        public float Cooldown01(int slot, double now)
        {
            if (!Valid(slot) || _cooldown[slot] <= 0f) return 0f;
            double left = _readyAt[slot] - now;
            return left <= 0.0 ? 0f : (float)System.Math.Min(1.0, left / _cooldown[slot]);
        }

        /// <summary>Set a slot from the server's word (the owner's prediction): its charges, and whether its cooldown is cleared.</summary>
        public void Set(int slot, int charges, bool clearCooldown)
        {
            if (!Valid(slot)) return;
            _charges[slot] = System.Math.Max(0, charges);
            if (clearCooldown) _readyAt[slot] = 0.0;
        }

        /// <summary>The charges packed 8 bits a slot (for a SyncVar).</summary>
        public int Pack()
        {
            int p = 0;
            for (int i = 0; i < Slots; i++) p |= (System.Math.Min(255, _charges[i]) & 255) << (8 * i);
            return p;
        }

        public static int Unpack(int packed, int slot) => slot >= 0 && slot < Slots ? (packed >> (8 * slot)) & 255 : 0;

        private static bool Valid(int slot) => slot >= 0 && slot < Slots;
    }
}
