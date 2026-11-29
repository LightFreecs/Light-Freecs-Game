namespace LightMMORPG.Core
{
    /// <summary>
    /// Fighting styles (overhaul T4, docs/OVERHAUL_PLAN.md): how a fighter wins, not just their numbers. Counterplay triangle:
    /// Rushdown beats Breaker (too fast to wind up on), Breaker beats Counter (armor and guard crush beat parries and turtling),
    /// Counter beats Rushdown (parries punish mashing and barrages). Freestyle is the even middle. Byte values go over the wire
    /// (<c>PlayerStats.Style</c>) and into the motor's predicted state; don't renumber them.
    /// </summary>
    public enum FightingStyle : byte { Freestyle = 0, Rushdown = 1, Counter = 2, Breaker = 3 }

    /// <summary>One style's modifiers (all 1 / 0 / false = Freestyle) and its signature technique.</summary>
    public sealed class StyleData
    {
        public FightingStyle Id;
        public string Name;
        /// <summary>One line for the HUD / menus.</summary>
        public string Blurb;
        /// <summary>Its signature technique, for the HUD / menus.</summary>
        public string Signature;
        /// <summary>The style's stance idle (a keyed loop, <c>StancePoses</c>, Blender action <c>Stance.&lt;key&gt;</c>).</summary>
        public string StanceKey;

        // ---- movement ----
        /// <summary>Walking / running / flying / dashing speed.</summary>
        public float Speed = 1f;
        /// <summary>A plain dash's distance (its burst duration; the speed stays the dash's).</summary>
        public float DashDistance = 1f;
        /// <summary>A rush's reach (16 m base).</summary>
        public float RushRange = 1f;
        /// <summary>Stamina a dash costs (the dash-cancel extra included).</summary>
        public float DashStamina = 1f;
        /// <summary>Stamina a rush costs.</summary>
        public float RushStamina = 1f;
        /// <summary>How fast stamina comes back.</summary>
        public float StaminaRegen = 1f;
        /// <summary>The dodge window at the start of a dash / rush, seconds (<c>CombatMath.DashEvadeTime</c> = 0.15).</summary>
        public float EvadeTime = CombatMath.DashEvadeTime;

        // ---- offence ----
        /// <summary>Light blows' damage.</summary>
        public float LightDamage = 1f;
        /// <summary>Light blows' recovery: the time to the next light and the committed recovery.</summary>
        public float LightRecovery = 1f;
        /// <summary>Guard damage this fighter's blows deal.</summary>
        public float GuardDamageDealt = 1f;

        // ---- defence ----
        public float MaxHealth = 1f;
        public float MaxGuard = 1f;
        /// <summary>Guard refill speed while not blocking.</summary>
        public float GuardRecovery = 1f;

        // ---- signatures ----
        /// <summary>Rushdown: hold Light on the third hit of the string for the barrage.</summary>
        public bool Barrage;
        /// <summary>Counter: Block pressed just before a blow lands parries it.</summary>
        public bool Parry;
        /// <summary>Breaker: a heavy's wind-up absorbs one light blow at half damage, without flinching.</summary>
        public bool ArmoredHeavy;
        /// <summary>Breaker: the sweep knocks down through a block (anyone else's blocked sweep only crushes the guard).</summary>
        public bool SweepThroughBlock;
    }

    /// <summary>The style table and the signature techniques' numbers. Pure data, shared by prediction and server code.</summary>
    public static class FightingStyles
    {
        public const FightingStyle Default = FightingStyle.Freestyle;
        public const int Count = 4;

        // ---- Barrage (Rushdown, Josuke's barrage): hold Light on the third hit ----
        /// <summary>Light held this long after the third hit's press starts the barrage.</summary>
        public const float BarrageHold = 0.12f;
        /// <summary>Seconds between barrage blows (each one is a fist landing).</summary>
        public const float BarrageInterval = 0.075f;
        /// <summary>At most this many blows, then the push.</summary>
        public const int BarrageMaxBlows = 14;
        public const float BarrageDamage = 9f;
        /// <summary>Stamina per barrage blow (spent down to 0: run dry and it ends, winded).</summary>
        public const float BarrageStamina = 3f;
        /// <summary>Each blow holds the victim this long (more than the interval, so they stay in it).</summary>
        public const float BarrageHitstun = 0.22f;
        /// <summary>The closing push (a palm strike): damage, speed (m/s), lift, stun.</summary>
        public const float BarragePushDamage = 45f;
        public const float BarragePushSpeed = 13f;
        public const float BarragePushLift = 2.5f;
        public const float BarragePushStun = 0.6f;
        /// <summary>The barrage drifts forward this fast (m/s) so it stays on someone pushed back by the blows.</summary>
        public const float BarrageDrift = 1.6f;

        // ---- Parry (Counter) ----
        /// <summary>Block pressed at most this long before a blow lands parries it.</summary>
        public const float ParryWindow = 0.15f;
        /// <summary>A new parry window opens only this long after the last Block press (no mashing Block).</summary>
        public const float ParryRearm = 0.45f;
        /// <summary>The parried attacker is staggered this long.</summary>
        public const float ParryStagger = 0.7f;
        /// <summary>The parried attacker is pushed back this fast (m/s).</summary>
        public const float ParryPush = 4f;
        /// <summary>The parrier's next blow within this long is a counter hit.</summary>
        public const float CounterHitWindow = 1.2f;
        public const float CounterHitMultiplier = 1.5f;

        // ---- Armored heavy (Breaker) ----
        /// <summary>A light blow on an armored wind-up deals this share of its damage (and doesn't flinch or stop the wind-up).</summary>
        public const float ArmorDamageMultiplier = 0.5f;

        /// <summary>Changing style from the hotbar (overhaul T6): at most once per this long (owner and server), with a stance flourish.</summary>
        public const float SwitchCooldown = 4f;

        public static readonly StyleData Freestyle = new()
        {
            Id = FightingStyle.Freestyle, Name = "Freestyle", StanceKey = "freestyle",
            Blurb = "The even middle: no strengths, no weaknesses.",
            Signature = "None (every technique, no changes)",
        };

        public static readonly StyleData Rushdown = new()
        {
            Id = FightingStyle.Rushdown, Name = "Rushdown", StanceKey = "rushdown",
            Blurb = "Fast and relentless: beats Breaker, loses to Counter.",
            Signature = "Barrage: hold Light on the third hit",
            Speed = 1.10f, DashStamina = 0.70f, RushStamina = 0.70f, LightRecovery = 0.85f, RushRange = 1.25f,
            MaxGuard = 0.75f,
            Barrage = true,
        };

        public static readonly StyleData Counter = new()
        {
            Id = FightingStyle.Counter, Name = "Counter", StanceKey = "counter",
            Blurb = "Patient and punishing: beats Rushdown, loses to Breaker.",
            Signature = "Parry: Block just before a blow lands",
            EvadeTime = 0.22f, GuardRecovery = 1.5f, DashStamina = 1.20f, LightDamage = 0.90f,
            Parry = true,
        };

        public static readonly StyleData Breaker = new()
        {
            Id = FightingStyle.Breaker, Name = "Breaker", StanceKey = "breaker",
            Blurb = "Heavy and armored: beats Counter, loses to Rushdown.",
            Signature = "Armored heavies, sweeps through the guard",
            GuardDamageDealt = 2f, MaxHealth = 1.10f, StaminaRegen = 0.85f, DashDistance = 0.85f,
            ArmoredHeavy = true, SweepThroughBlock = true,
        };

        public static readonly StyleData[] All = { Freestyle, Rushdown, Counter, Breaker };

        public static bool IsValid(byte id) => id < Count;

        /// <summary>The style's data (Freestyle for an unknown id).</summary>
        public static StyleData Get(FightingStyle id) => Get((byte)id);

        public static StyleData Get(byte id) => id < Count ? All[id] : Freestyle;

        /// <summary>The next style in the table (the temporary cycle key until T6's hotbar).</summary>
        public static FightingStyle Next(FightingStyle id) => (FightingStyle)(((byte)id + 1) % Count);
    }
}
