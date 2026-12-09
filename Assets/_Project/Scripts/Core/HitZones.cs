using UnityEngine;

namespace LightMMORPG.Core
{
    /// <summary>
    /// Targeted combat T1 (<c>docs/TARGETED_COMBAT_PLAN.md</c>): where on the body a blow lands. The zone picks the reaction;
    /// cheeks are the victim's own left / right. <see cref="None"/> on a move = read it from where the blow landed.
    /// </summary>
    public enum HitZone : byte { None, CheekL, CheekR, Chin, Stomach, Legs, Back, Crown }

    /// <summary>Targeted combat T1: which guard stops a blow (a separate property from its zone).</summary>
    public enum AttackHeight : byte
    {
        /// <summary>Stopped by the normal or the down guard (head and body strikes, the charged punch).</summary>
        Mid,
        /// <summary>Stopped only by the down guard (low kick, sweep).</summary>
        Low,
        /// <summary>Stopped only by the normal guard (the hammer, anything from the air).</summary>
        Overhead,
        /// <summary>From behind: nothing stops it.</summary>
        Back,
    }

    /// <summary>
    /// Targeted combat T2: where the stick aimed an attack when it was pressed (up = head, neutral = body, down or crouching =
    /// legs). <see cref="Auto"/> = the move's own zone (bots, the sword moveset until T6).
    /// </summary>
    public enum StrikeAim : byte { Auto, Body, Head, Legs }

    /// <summary>
    /// Targeted combat T3: which light string's moves play (<c>BasicMoveset.Light</c>). Combo = the set's own route (bots,
    /// the sword); Head = hooks to the cheeks ending in the uppercut; Body = blows to the stomach; Legs = the low kick;
    /// JumpIn = the strike from the air.
    /// </summary>
    public enum LightString : byte { Combo, Head, Body, Legs, JumpIn }

    /// <summary>Targeted combat T1: the guard a fighter holds. Down = Block held while crouching.</summary>
    public enum GuardHeight : byte { None, Normal, Down }

    /// <summary>Targeted combat T1: the rules for zones, heights, the two guards and the crouch.</summary>
    public static class HitZones
    {
        public static bool IsHead(HitZone z) => z == HitZone.CheekL || z == HitZone.CheekR || z == HitZone.Chin;

        /// <summary>Whether <paramref name="guard"/> stops a blow of <paramref name="height"/>.</summary>
        public static bool Blocks(GuardHeight guard, AttackHeight height) => guard switch
        {
            GuardHeight.Normal => height == AttackHeight.Mid || height == AttackHeight.Overhead,
            GuardHeight.Down => height == AttackHeight.Mid || height == AttackHeight.Low,
            _ => false,
        };

        public static GuardHeight Guard(bool blocking, bool crouching) =>
            !blocking ? GuardHeight.None : crouching ? GuardHeight.Down : GuardHeight.Normal;

        /// <summary>A head strike passes over a crouching fighter: no hit, no block.</summary>
        public static bool WhiffsOverCrouch(HitZone zone, bool crouching) => crouching && IsHead(zone);

        /// <summary>
        /// The height a blow resolves with: from behind always <see cref="AttackHeight.Back"/>; a move that names none (Mid with
        /// a legs / crown zone, a sweep, a spike) takes the height its zone implies.
        /// </summary>
        public static AttackHeight ResolveHeight(AttackHeight moveHeight, HitZone zone, HitAngle angle)
        {
            if (angle == HitAngle.Back) return AttackHeight.Back;
            if (moveHeight != AttackHeight.Mid) return moveHeight;
            return zone == HitZone.Legs ? AttackHeight.Low : zone == HitZone.Crown ? AttackHeight.Overhead : AttackHeight.Mid;
        }

        /// <summary>
        /// The zone a blow resolves to: from behind <see cref="HitZone.Back"/>; a move's own zone if it names one; else read
        /// from where it landed: <paramref name="height01"/> = how high on the body (0 feet, 1 top of the head),
        /// <paramref name="side"/> = which side of the victim's centre (+ = their right).
        /// </summary>
        public static HitZone ResolveZone(HitZone moveZone, HitAngle angle, float height01, float side)
        {
            if (angle == HitAngle.Back) return HitZone.Back;
            if (moveZone != HitZone.None) return moveZone;
            if (height01 >= CombatConstants.HeadZoneFrom) return side >= 0f ? HitZone.CheekR : HitZone.CheekL;
            if (height01 < CombatConstants.LegsZoneBelow) return HitZone.Legs;
            return HitZone.Stomach;
        }

        /// <summary>
        /// Targeted combat T2: the aim from the stick's up / down (<paramref name="stickY"/>, -1..1) when an attack is pressed.
        /// Crouching throws the low moves; with Step held in a duel up / down is the depth step, so it aims at the body.
        /// </summary>
        public static StrikeAim AimFromStick(float stickY, bool crouching, bool stepHeld)
        {
            if (crouching) return StrikeAim.Legs;
            if (stepHeld) return StrikeAim.Body;
            return stickY > CombatConstants.AimStick ? StrikeAim.Head
                 : stickY < -CombatConstants.AimStick ? StrikeAim.Legs : StrikeAim.Body;
        }

        /// <summary>
        /// Targeted combat T2: the zone and height of light combo hit <paramref name="comboIndex"/> (0-based, of
        /// <paramref name="comboLength"/>) thrown with <paramref name="aim"/>. From the air (jump-in) it is an overhead to the crown.
        /// Head string: cheek, other cheek, ... the last hit the chin (the uppercut). Body string: the stomach. Legs: the low kick.
        /// False = <see cref="StrikeAim.Auto"/>: keep the move's own.
        /// </summary>
        public static bool LightZone(StrikeAim aim, int comboIndex, int comboLength, bool fromAir, out HitZone zone, out AttackHeight height)
        {
            zone = HitZone.None;
            height = AttackHeight.Mid;
            if (aim == StrikeAim.Auto) return false;
            if (fromAir) { zone = HitZone.Crown; height = AttackHeight.Overhead; return true; }
            switch (aim)
            {
                case StrikeAim.Head:
                    zone = comboIndex >= comboLength - 1 ? HitZone.Chin : CheekFacing(comboIndex % 2 == 0);
                    break;
                case StrikeAim.Legs:
                    zone = HitZone.Legs;
                    height = AttackHeight.Low;
                    break;
                default:
                    zone = HitZone.Stomach;
                    break;
            }
            return true;
        }

        /// <summary>
        /// Targeted combat T2: the zone and height of a released heavy: Up = the overhead hammer to the crown, otherwise the
        /// charged punch to the stomach (Down + Heavy is the sweep, a technique of its own). False = keep the move's own.
        /// </summary>
        public static bool HeavyZone(StrikeAim aim, out HitZone zone, out AttackHeight height)
        {
            zone = HitZone.None;
            height = AttackHeight.Mid;
            if (aim == StrikeAim.Auto) return false;
            if (aim == StrikeAim.Head) { zone = HitZone.Crown; height = AttackHeight.Overhead; }
            else zone = HitZone.Stomach;
            return true;
        }

        /// <summary>Targeted combat T3: the light string a stick aim plays (from the air: the jump-in).</summary>
        public static LightString StringFor(StrikeAim aim, bool fromAir) => aim switch
        {
            StrikeAim.Auto => LightString.Combo,
            _ when fromAir => LightString.JumpIn,
            StrikeAim.Head => LightString.Head,
            StrikeAim.Legs => LightString.Legs,
            _ => LightString.Body,
        };

        /// <summary>
        /// Targeted combat T3: a light swing in one byte for the swing RPC / animator: bits 0-3 the combo hit, 4-6 the string,
        /// 7 = the combo's last hit (the head string's uppercut).
        /// </summary>
        public static byte PackLight(LightString s, int comboIndex, bool last) =>
            (byte)((comboIndex & 15) | (((int)s & 7) << 4) | (last ? 128 : 0));

        public static void UnpackLight(int packed, out LightString s, out int comboIndex, out bool last)
        {
            comboIndex = packed & 15;
            int si = (packed >> 4) & 7;
            s = si <= (int)LightString.JumpIn ? (LightString)si : LightString.Combo;
            last = (packed & 128) != 0;
        }

        /// <summary>The reaction family a zone maps to until T4 keys its own (true = the high flinch).</summary>
        public static bool FlinchesHigh(HitZone zone) => IsHead(zone) || zone == HitZone.Crown;

        /// <summary>Which cheek a fist from the attacker's <paramref name="leftHand"/> meets when they face each other.</summary>
        public static HitZone CheekFacing(bool leftHand) => leftHand ? HitZone.CheekR : HitZone.CheekL;

        /// <summary>The victim-side sign (+ = their right) of <paramref name="offset"/> from their centre, for <see cref="ResolveZone"/>.</summary>
        public static float SideOf(Vector3 offset, float victimYaw)
        {
            Vector3 right = Quaternion.Euler(0f, victimYaw, 0f) * Vector3.right;
            return Vector3.Dot(new Vector3(offset.x, 0f, offset.z), right);
        }
    }
}
