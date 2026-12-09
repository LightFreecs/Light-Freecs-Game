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
