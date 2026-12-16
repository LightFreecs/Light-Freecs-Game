using System;
using System.Collections.Generic;
using LightMMORPG.Core;
using UnityEngine;

namespace LightMMORPG.Characters
{
    /// <summary>
    /// One full-body pose of a basic attack, in "attack space" (the fighter's facing; +Z forward, +X right, metres of the 2.3 m
    /// design body, scaled by rig height / 2.3 at play time). Limb targets are attack-space points, so a planted foot stays put
    /// while the body turns. Root = the whole model (Graphics/Model) offset and turn. Port of the Attack Bench
    /// (docs/bench/attack-bench.html, https://claude.ai/artifact/Btq5eM1mhUCJLQmYprZ2mB).
    /// </summary>
    public sealed class AttackPose
    {
        public Vector3 RootPos; public float RootYaw, RootPitch, RootRoll;
        public Vector3 HipsPos; public float HipsYaw, HipsPitch, HipsRoll;
        public float TorsoYaw, TorsoPitch, TorsoRoll;
        public float HeadYaw, HeadPitch;
        public Vector3 ArmL, ArmR; public float TwistL, TwistR;
        /// <summary>
        /// The wrist bent sideways, degrees: + towards the little finger (a held sword's blade swings forward, into line with the
        /// forearm), − towards the thumb. Zero = straight (every fist move). Applied after the fist roll (<see cref="AttackPoseSolver.Apply"/>).
        /// </summary>
        public float WristL, WristR;
        /// <summary>Hands: 0 = fist (every attack), 1 = open flat hand (the run's arm thrown back).</summary>
        public float OpenL, OpenR;
        /// <summary>
        /// Where the elbow points, in the chest's frame (+x right, +y up, +z forward); the length (0..1) is how much it overrides
        /// the solver's own elbow (<see cref="AttackPoseSolver.ElbowPole"/>). Zero = the solver's. The heavy's wind-up uses it to
        /// keep the elbow pointing at the floor while the chest leans far forward (the solver's own "down" tilts with the chest).
        /// </summary>
        public Vector3 ElbowL, ElbowR;
        public Vector3 LegL, LegR; public float FootYawL, FootYawR, FootPitchL, FootPitchR;

        public AttackPose Clone() => (AttackPose)MemberwiseClone();

        public Quaternion RootRotation => Quaternion.AngleAxis(RootYaw, Vector3.up) * Quaternion.AngleAxis(RootPitch, Vector3.right) * Quaternion.AngleAxis(RootRoll, Vector3.forward);

        public static void Lerp(AttackPose a, AttackPose b, float t, AttackPose o)
        {
            o.RootPos = Vector3.LerpUnclamped(a.RootPos, b.RootPos, t);
            o.RootYaw = L(a.RootYaw, b.RootYaw); o.RootPitch = L(a.RootPitch, b.RootPitch); o.RootRoll = L(a.RootRoll, b.RootRoll);
            o.HipsPos = Vector3.LerpUnclamped(a.HipsPos, b.HipsPos, t);
            o.HipsYaw = L(a.HipsYaw, b.HipsYaw); o.HipsPitch = L(a.HipsPitch, b.HipsPitch); o.HipsRoll = L(a.HipsRoll, b.HipsRoll);
            o.TorsoYaw = L(a.TorsoYaw, b.TorsoYaw); o.TorsoPitch = L(a.TorsoPitch, b.TorsoPitch); o.TorsoRoll = L(a.TorsoRoll, b.TorsoRoll);
            o.HeadYaw = L(a.HeadYaw, b.HeadYaw); o.HeadPitch = L(a.HeadPitch, b.HeadPitch);
            o.ArmL = Vector3.LerpUnclamped(a.ArmL, b.ArmL, t); o.ArmR = Vector3.LerpUnclamped(a.ArmR, b.ArmR, t);
            o.TwistL = L(a.TwistL, b.TwistL); o.TwistR = L(a.TwistR, b.TwistR);
            o.WristL = L(a.WristL, b.WristL); o.WristR = L(a.WristR, b.WristR);
            o.OpenL = L(a.OpenL, b.OpenL); o.OpenR = L(a.OpenR, b.OpenR);
            o.ElbowL = Vector3.LerpUnclamped(a.ElbowL, b.ElbowL, t); o.ElbowR = Vector3.LerpUnclamped(a.ElbowR, b.ElbowR, t);
            o.LegL = Vector3.LerpUnclamped(a.LegL, b.LegL, t); o.LegR = Vector3.LerpUnclamped(a.LegR, b.LegR, t);
            o.FootYawL = L(a.FootYawL, b.FootYawL); o.FootYawR = L(a.FootYawR, b.FootYawR);
            o.FootPitchL = L(a.FootPitchL, b.FootPitchL); o.FootPitchR = L(a.FootPitchR, b.FootPitchR);
            float L(float x, float y) => x + (y - x) * t;
        }

        /// <summary>o = wa·a + wb·b + wc·c + wd·d, field by field (spline weights; they sum to 1). o may not be one of the inputs.</summary>
        public static void Combine(AttackPose a, AttackPose b, AttackPose c, AttackPose d, float wa, float wb, float wc, float wd, AttackPose o)
        {
            o.RootPos = a.RootPos * wa + b.RootPos * wb + c.RootPos * wc + d.RootPos * wd;
            o.RootYaw = S(a.RootYaw, b.RootYaw, c.RootYaw, d.RootYaw); o.RootPitch = S(a.RootPitch, b.RootPitch, c.RootPitch, d.RootPitch);
            o.RootRoll = S(a.RootRoll, b.RootRoll, c.RootRoll, d.RootRoll);
            o.HipsPos = a.HipsPos * wa + b.HipsPos * wb + c.HipsPos * wc + d.HipsPos * wd;
            o.HipsYaw = S(a.HipsYaw, b.HipsYaw, c.HipsYaw, d.HipsYaw); o.HipsPitch = S(a.HipsPitch, b.HipsPitch, c.HipsPitch, d.HipsPitch);
            o.HipsRoll = S(a.HipsRoll, b.HipsRoll, c.HipsRoll, d.HipsRoll);
            o.TorsoYaw = S(a.TorsoYaw, b.TorsoYaw, c.TorsoYaw, d.TorsoYaw); o.TorsoPitch = S(a.TorsoPitch, b.TorsoPitch, c.TorsoPitch, d.TorsoPitch);
            o.TorsoRoll = S(a.TorsoRoll, b.TorsoRoll, c.TorsoRoll, d.TorsoRoll);
            o.HeadYaw = S(a.HeadYaw, b.HeadYaw, c.HeadYaw, d.HeadYaw); o.HeadPitch = S(a.HeadPitch, b.HeadPitch, c.HeadPitch, d.HeadPitch);
            o.ArmL = a.ArmL * wa + b.ArmL * wb + c.ArmL * wc + d.ArmL * wd; o.ArmR = a.ArmR * wa + b.ArmR * wb + c.ArmR * wc + d.ArmR * wd;
            o.TwistL = S(a.TwistL, b.TwistL, c.TwistL, d.TwistL); o.TwistR = S(a.TwistR, b.TwistR, c.TwistR, d.TwistR);
            o.WristL = S(a.WristL, b.WristL, c.WristL, d.WristL); o.WristR = S(a.WristR, b.WristR, c.WristR, d.WristR);
            o.OpenL = S(a.OpenL, b.OpenL, c.OpenL, d.OpenL); o.OpenR = S(a.OpenR, b.OpenR, c.OpenR, d.OpenR);
            o.ElbowL = a.ElbowL * wa + b.ElbowL * wb + c.ElbowL * wc + d.ElbowL * wd; o.ElbowR = a.ElbowR * wa + b.ElbowR * wb + c.ElbowR * wc + d.ElbowR * wd;
            o.LegL = a.LegL * wa + b.LegL * wb + c.LegL * wc + d.LegL * wd; o.LegR = a.LegR * wa + b.LegR * wb + c.LegR * wc + d.LegR * wd;
            o.FootYawL = S(a.FootYawL, b.FootYawL, c.FootYawL, d.FootYawL); o.FootYawR = S(a.FootYawR, b.FootYawR, c.FootYawR, d.FootYawR);
            o.FootPitchL = S(a.FootPitchL, b.FootPitchL, c.FootPitchL, d.FootPitchL); o.FootPitchR = S(a.FootPitchR, b.FootPitchR, c.FootPitchR, d.FootPitchR);
            float S(float x, float y, float z, float w) => x * wa + y * wb + z * wc + w * wd;
        }

        /// <summary>Left ↔ right: the same pose done by the other side (the second step of a walk or run cycle).</summary>
        public AttackPose Mirrored()
        {
            var o = new AttackPose();
            Mirror(this, o);
            return o;
        }

        /// <summary>o = <paramref name="a"/> done by the other side (left ↔ right), without allocating. o may not be a.</summary>
        public static void Mirror(AttackPose a, AttackPose o)
        {
            static Vector3 M(Vector3 v) => new(-v.x, v.y, v.z);
            o.RootPos = M(a.RootPos); o.RootYaw = -a.RootYaw; o.RootPitch = a.RootPitch; o.RootRoll = -a.RootRoll;
            o.HipsPos = M(a.HipsPos); o.HipsYaw = -a.HipsYaw; o.HipsPitch = a.HipsPitch; o.HipsRoll = -a.HipsRoll;
            o.TorsoYaw = -a.TorsoYaw; o.TorsoPitch = a.TorsoPitch; o.TorsoRoll = -a.TorsoRoll;
            o.HeadYaw = -a.HeadYaw; o.HeadPitch = a.HeadPitch;
            o.ArmL = M(a.ArmR); o.ArmR = M(a.ArmL); o.TwistL = -a.TwistR; o.TwistR = -a.TwistL; o.OpenL = a.OpenR; o.OpenR = a.OpenL;
            o.WristL = a.WristR; o.WristR = a.WristL;   // anatomical (towards the little finger on either hand), so no sign flip
            o.ElbowL = M(a.ElbowR); o.ElbowR = M(a.ElbowL);
            o.LegL = M(a.LegR); o.LegR = M(a.LegL); o.FootYawL = -a.FootYawR; o.FootYawR = -a.FootYawL; o.FootPitchL = a.FootPitchR; o.FootPitchR = a.FootPitchL;
        }
    }

    /// <summary>How the segment that arrives at a key moves: Snap = the strike (most of the travel in the first frame or two).</summary>
    public enum KeyEase : byte { Smooth, Snap, In }

    public sealed class AttackKey
    {
        public float T;
        public KeyEase Ease;
        public AttackPose Pose;
    }

    public enum StrikeLimb : byte { HandL, HandR, FootL, FootR }

    /// <summary>One hit of a basic combo: keyed poses plus when it lands and when its effects run (seconds from the press).</summary>
    public sealed class AttackMove
    {
        public string Name;
        public StrikeLimb Limb;
        /// <summary>When the strike lands (seconds).</summary>
        public float Hit;
        /// <summary>Speed lines on the striking limb run from x to y (seconds).</summary>
        public Vector2 Streak;
        /// <summary>Back in guard (seconds).</summary>
        public float Length;
        /// <summary>Finisher (bigger, longer hold).</summary>
        public bool Big;
        /// <summary>
        /// Duel plane D3, the dodge triangle: a tracking blow (a hook, a wide slash; every sweep) swings wide and catches a
        /// sidestep; a linear one (false: straights, thrusts, the charged punch) is faster but a sidestep slips it.
        /// </summary>
        public bool Tracks;
        /// <summary>
        /// Targeted combat T1: where the blow goes (<see cref="HitZone.None"/> = read from where it lands) and which guard
        /// stops it (Mid also covers a legs / crown zone: <see cref="HitZones.ResolveHeight"/> takes theirs).
        /// </summary>
        public HitZone Zone;
        public AttackHeight Height;
        /// <summary>The old hand-eased keys (moves not re-exported from Blender yet). Ignored when <see cref="Baked"/> is set.</summary>
        public AttackKey[] Keys;
        /// <summary>
        /// Baked curves: the move's Blender F-curves sampled at <see cref="BakeRate"/> (frame i = i / BakeRate s), exported by
        /// tools/attack_keys_blender.py (<c>export &lt;move&gt;</c>). Played with a Catmull-Rom spline through the samples, so every
        /// control keeps its own timing, handles and offsets from Blender (no per-key ease, no whole-body stop at each key).
        /// </summary>
        public AttackPose[] Baked;
        /// <summary>Where the Blender keys were (seconds; for reading and for <see cref="SampleFrom"/>). Baked moves only.</summary>
        public float[] KeyTimes;
        public const float BakeRate = 60f;

        public AttackPose FirstPose => Baked != null ? Baked[0] : Keys[0].Pose;
        public AttackPose LastPose => Baked != null ? Baked[Baked.Length - 1] : Keys[Keys.Length - 1].Pose;

        public static float Ease(KeyEase e, float u) => e switch
        {
            KeyEase.Snap => 1f - Mathf.Pow(1f - u, 5f),
            KeyEase.In => u * u,
            _ => 0.5f - 0.5f * Mathf.Cos(Mathf.PI * u),
        };

        /// <summary>The pose at time t (seconds), written into <paramref name="o"/>.</summary>
        public void Sample(float t, AttackPose o)
        {
            if (Baked != null) { SampleBaked(t, o); return; }
            if (t <= 0f) { AttackPose.Lerp(Keys[0].Pose, Keys[0].Pose, 0f, o); return; }
            for (int i = 1; i < Keys.Length; i++)
            {
                if (t > Keys[i].T) continue;
                float u = (t - Keys[i - 1].T) / Mathf.Max(1e-5f, Keys[i].T - Keys[i - 1].T);
                AttackPose.Lerp(Keys[i - 1].Pose, Keys[i].Pose, Ease(Keys[i].Ease, Mathf.Clamp01(u)), o);
                return;
            }
            var last = Keys[Keys.Length - 1].Pose;
            AttackPose.Lerp(last, last, 0f, o);
        }

        /// <summary>
        /// Like <see cref="Sample"/>, but the move starts from <paramref name="start"/> instead of its first key: a swing released
        /// from wherever the wind-up was (half drawn back after a tap, fully coiled after a long hold).
        /// </summary>
        public void SampleFrom(AttackPose start, float t, AttackPose o)
        {
            if (Baked != null)
            {
                // the curve plays as keyed, offset by (start - its first pose); the offset fades out by the second key
                float end = KeyTimes != null && KeyTimes.Length > 1 ? KeyTimes[1] : Mathf.Max(Hit, 1f / BakeRate);
                SampleBaked(t, o);
                if (t >= end) return;
                float k = 1f - Ease(KeyEase.Smooth, Mathf.Clamp01(t / Mathf.Max(1e-5f, end)));
                AttackPose.Combine(o, start, Baked[0], Baked[0], 1f, k, -k, 0f, o);
                return;
            }
            if (Keys.Length < 2 || t >= Keys[1].T) { Sample(t, o); return; }
            float u = Mathf.Clamp01(t / Mathf.Max(1e-5f, Keys[1].T));
            AttackPose.Lerp(start, Keys[1].Pose, Ease(Keys[1].Ease, u), o);
        }
        /// <summary>
        /// The baked curves at time t: a uniform Catmull-Rom spline through the samples (C1: no velocity kink at a sample),
        /// held on the last one. tools/attack_keys_blender.py (sample_baked) is the same code.
        /// </summary>
        private void SampleBaked(float t, AttackPose o)
        {
            var f = Baked;
            int n = f.Length;
            float x = Mathf.Max(0f, t) * BakeRate;
            int i = Mathf.FloorToInt(x);
            if (i >= n - 1) { AttackPose.Lerp(f[n - 1], f[n - 1], 0f, o); return; }
            float u = x - i, u2 = u * u, u3 = u2 * u;
            var p0 = f[Mathf.Max(0, i - 1)];
            var p3 = f[Mathf.Min(n - 1, i + 2)];
            AttackPose.Combine(p0, f[i], f[i + 1], p3,
                0.5f * (-u3 + 2f * u2 - u), 0.5f * (3f * u3 - 5f * u2 + 2f), 0.5f * (-3f * u3 + 4f * u2 + u), 0.5f * (u3 - u2), o);
        }
    }

    /// <summary>
    /// A moveset's charged heavy attack. Press: <see cref="WindUp"/> plays once (the fist is pulled back) and its last pose is held,
    /// coiling deeper towards <see cref="Coiled"/> as the charge builds (the animator adds a tremble). Release: <see cref="Swing"/>
    /// strikes from whatever pose the wind-up was holding; its <see cref="AttackMove.Hit"/> is when the fist lands, which is also
    /// when the server resolves the hit.
    /// </summary>
    public sealed class HeavyAttack
    {
        public string Name;
        public StrikeLimb Limb;
        public AttackMove WindUp;
        public AttackPose Coiled;
        public AttackMove Swing;
    }

    /// <summary>A basic-attack moveset: the guard, one move per combo hit (played in order, wrapping), the charged heavy, the power-up and the surge.</summary>
    public sealed class BasicMoveset
    {
        public string Id, Name;
        public AttackPose Guard;
        public AttackMove[] Moves;
        public HeavyAttack Heavy;
        /// <summary>Holding Charge: the keys drop the fighter into the power-up stance and the last one is held.</summary>
        public AttackMove Charge;
        /// <summary>Power Surge: the burst, played once when it's activated.</summary>
        public AttackMove Surge;
        /// <summary>
        /// Sword skills' strikes (the sword stance's set; null elsewhere): <c>Combat/SwordSkills</c> plays them by index, one per strike,
        /// each started on the skill's schedule and cross-faded from the strike before.
        /// </summary>
        public AttackMove[] Skills;
        /// <summary>
        /// The sweep (overhaul T3, Heavy while holding Block): a guard breaker with a readable wind-up that knocks a standing or blocking
        /// fighter off their feet. Keyed in Blender (<see cref="TechniquePoses"/>).
        /// </summary>
        public AttackMove Sweep;
        /// <summary>The air spike (overhaul T3, Heavy in the air): drives an airborne fighter down into the ground (<see cref="TechniquePoses"/>).</summary>
        public AttackMove Spike;

        /// <summary>
        /// Targeted combat T3, the aimed strings (null = the set has none: <see cref="Moves"/> plays). Head: the cheek hooks,
        /// alternating, and last the uppercut (the last entry, played on the combo's last hit). Body: one move per combo hit.
        /// LowKick = Down + Light, JumpIn = Light from the air, Hammer = Up + Heavy (the slow overhead).
        /// PLACEHOLDERS for now (copies of the Rush combo / charged punch) until each is keyed in Blender.
        /// </summary>
        public AttackMove[] Head, Body;
        public AttackMove LowKick, JumpIn;
        public HeavyAttack Hammer;

        public AttackMove Move(int comboIndex) => Moves[((comboIndex % Moves.Length) + Moves.Length) % Moves.Length];

        /// <summary>Targeted combat T3: the move light combo hit <paramref name="comboIndex"/> of string <paramref name="s"/> plays.</summary>
        public AttackMove Light(LightString s, int comboIndex, bool last)
        {
            switch (s)
            {
                case LightString.Head when Head != null && Head.Length >= 2:
                    return last ? Head[Head.Length - 1] : Head[Mathf.Max(0, comboIndex) % (Head.Length - 1)];
                case LightString.Body when Body != null && Body.Length > 0:
                    return Body[((comboIndex % Body.Length) + Body.Length) % Body.Length];
                case LightString.Legs when LowKick != null: return LowKick;
                case LightString.JumpIn when JumpIn != null: return JumpIn;
                default: return Move(comboIndex);
            }
        }

        /// <summary>Targeted combat T3: the heavy a stick aim winds up (Up = the hammer).</summary>
        public HeavyAttack HeavyFor(StrikeAim aim) => aim == StrikeAim.Head && Hammer != null ? Hammer : Heavy;
    }

    /// <summary>Whole-body reactions in attack space (like the moves), played by the victim's animator.</summary>
    public static class HitPoses
    {
        /// <summary>
        /// Sent flying by a charged heavy: folded over the blow (hips leading, chest and head forward), flying backwards (-Z) with the
        /// arms and legs trailing towards the attacker (+Z), hands open. The animator turns it to face back along the push and holds
        /// it while the fighter is in the air.
        /// </summary>
        public static readonly AttackPose Launched = new()
        {
            RootPos = new Vector3(0f, 0.12f, 0f), RootPitch = -34f, RootRoll = 4f,
            HipsPos = new Vector3(0f, -0.04f, -0.04f), HipsYaw = 4f, HipsPitch = 18f,
            TorsoYaw = -6f, TorsoPitch = 44f,
            HeadPitch = 30f,
            ArmL = new Vector3(-0.34f, 1.56f, 0.40f), TwistL = -10f, OpenL = 0.85f,
            ArmR = new Vector3(0.40f, 1.10f, 0.46f), TwistR = 10f, OpenR = 0.85f,
            LegL = new Vector3(-0.14f, 0.70f, 0.30f), FootYawL = -6f, FootPitchL = 35f,
            LegR = new Vector3(0.22f, 0.50f, 0.58f), FootYawR = 8f, FootPitchR = 30f,
        };

        /// <summary>
        /// A keyed reaction by name (overhaul T2; Blender actions <c>Hit.&lt;name&gt;</c> in <c>player.blend</c>, traced from the reference
        /// clips), or null. Played whole by the victim's animator over the base pose; key 0 is the impact drawing (shown through the
        /// hit-stop) and the last key is the guard. flinchHigh / flinchHighR: struck on the left / right of the face, the head snaps aside
        /// and back, the struck side's arm flung out, the body twisting away. flinchBody: folds over the blow.
        /// </summary>
        public static AttackMove Get(string name) => name != null && Keyed.TryGetValue(name, out var m) ? m : null;

        private static readonly Dictionary<string, AttackMove> Keyed = BuildHits();

        // <hit keys> generated from the Blender actions Hit.* (player.blend; tools/attack_keys_blender.py reads it back)
        private static Dictionary<string, AttackMove> BuildHits()
        {
            AttackKey K(float t, KeyEase e, AttackPose p) => new() { T = t, Ease = e, Pose = p };

            var flinchHigh = new AttackMove
            {
                Name = "Flinch high", Length = 0.45f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, RootPitch = -4f, HipsPos = new Vector3(0f, -0.07f, -0.03f), HipsYaw = 6f, HipsPitch = 3f,
                        TorsoYaw = 22f, TorsoPitch = -10f, TorsoRoll = 8f, HeadYaw = 38f, HeadPitch = -30f,
                        ArmL = new Vector3(-0.5876f, 1.3855f, 0.1778f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.1937f, 1.1688f, -0.2152f), TwistR = 10f, OpenR = 0.3f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 34f,
                    }),
                    K(0.16f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, RootPitch = -7f, HipsPos = new Vector3(0f, -0.09f, -0.06f), HipsYaw = 6f, HipsPitch = 3f,
                        TorsoYaw = 30f, TorsoPitch = -16f, TorsoRoll = 12f, HeadYaw = 46f, HeadPitch = -36f,
                        ArmL = new Vector3(-0.6328f, 1.2776f, 0.1169f), OpenL = 0.85f, ArmR = new Vector3(0.1255f, 1.0989f, -0.5051f),
                        TwistR = 10f, OpenR = 0.6f, LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f,
                        LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, RootPitch = -3f, HipsPos = new Vector3(0f, -0.07f, -0.03f), HipsYaw = 6f, HipsPitch = 3f,
                        TorsoYaw = 14f, TorsoPitch = -5f, TorsoRoll = 5f, HeadYaw = 20f, HeadPitch = -16f,
                        ArmL = new Vector3(-0.4987f, 1.3222f, 0.1875f), TwistL = -12f, OpenL = 0.35f,
                        ArmR = new Vector3(0.207f, 1.259f, -0.0193f), TwistR = 15f, OpenR = 0.2f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 34f,
                    }),
                    K(0.45f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var flinchHighR = new AttackMove
            {
                Name = "Flinch high (struck on the right)", Length = 0.45f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, RootPitch = -4f, HipsPos = new Vector3(0f, -0.07f, -0.03f), HipsYaw = 6f, HipsPitch = 3f,
                        TorsoYaw = -14f, TorsoPitch = -10f, TorsoRoll = -8f, HeadYaw = -38f, HeadPitch = -30f,
                        ArmL = new Vector3(-0.1437f, 1.2288f, -0.0952f), TwistL = -10f, OpenL = 0.3f,
                        ArmR = new Vector3(0.6376f, 1.3255f, 0.0578f), TwistR = 10f, OpenR = 0.6f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 34f,
                    }),
                    K(0.16f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, RootPitch = -7f, HipsPos = new Vector3(0f, -0.09f, -0.06f), HipsYaw = 6f, HipsPitch = 3f,
                        TorsoYaw = -22f, TorsoPitch = -16f, TorsoRoll = -12f, HeadYaw = -46f, HeadPitch = -36f,
                        ArmL = new Vector3(-0.0755f, 1.1589f, -0.3851f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.6828f, 1.2176f, -0.0031f), OpenR = 0.85f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, RootPitch = -3f, HipsPos = new Vector3(0f, -0.07f, -0.03f), HipsYaw = 6f, HipsPitch = 3f,
                        TorsoYaw = -6f, TorsoPitch = -5f, TorsoRoll = -5f, HeadYaw = -20f, HeadPitch = -16f,
                        ArmL = new Vector3(-0.157f, 1.319f, 0.1007f), TwistL = -15f, OpenL = 0.2f,
                        ArmR = new Vector3(0.5487f, 1.2622f, 0.0675f), TwistR = 12f, OpenR = 0.35f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 34f,
                    }),
                    K(0.45f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var flinchBody = new AttackMove
            {
                Name = "Flinch body", Length = 0.5f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.04f), RootYaw = 12f, RootPitch = 6f, HipsPos = new Vector3(0f, -0.13f, -0.1f),
                        HipsYaw = 6f, HipsPitch = 18f, TorsoYaw = 2f, TorsoPitch = 40f, HeadPitch = 16f,
                        ArmL = new Vector3(-0.1851f, 1.0167f, 0.5484f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.3783f, 1.0502f, 0.4099f), TwistR = 10f, OpenR = 0.6f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 34f,
                    }),
                    K(0.18f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.06f), RootYaw = 12f, RootPitch = 8f,
                        HipsPos = new Vector3(0f, -0.17f, -0.12f), HipsYaw = 6f, HipsPitch = 22f, TorsoYaw = 2f, TorsoPitch = 50f,
                        HeadPitch = 22f, ArmL = new Vector3(-0.1592f, 0.8455f, 0.5132f), OpenL = 0.85f,
                        ArmR = new Vector3(0.3982f, 0.8722f, 0.3851f), OpenR = 0.85f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.34f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.03f), RootYaw = 12f, RootPitch = 3f,
                        HipsPos = new Vector3(0f, -0.11f, -0.06f), HipsYaw = 6f, HipsPitch = 11f, TorsoYaw = 3f, TorsoPitch = 26f,
                        HeadPitch = 6f, ArmL = new Vector3(-0.2354f, 1.2042f, 0.4747f), TwistL = -15f, OpenL = 0.3f,
                        ArmR = new Vector3(0.3509f, 1.2232f, 0.3104f), TwistR = 15f, OpenR = 0.3f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 34f,
                    }),
                    K(0.5f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var stagger = new AttackMove
            {
                Name = "Stagger (guard broken)", Length = 1f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, RootPitch = -5f, HipsPos = new Vector3(0f, -0.07f, -0.05f), HipsYaw = 6f, HipsPitch = 3f,
                        TorsoPitch = -16f, HeadPitch = -22f, ArmL = new Vector3(-0.6415f, 1.7795f, -0.0789f), TwistL = -30f,
                        OpenL = 0.85f, ArmR = new Vector3(0.529f, 1.7835f, -0.2715f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 34f,
                    }),
                    K(0.2f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.06f), RootYaw = 12f, RootPitch = -8f,
                        HipsPos = new Vector3(0f, -0.1f, -0.08f), HipsYaw = 6f, HipsPitch = 3f, TorsoPitch = -22f, HeadPitch = -26f,
                        ArmL = new Vector3(-0.6812f, 1.7579f, -0.3974f), TwistL = -30f, OpenL = 0.9f,
                        ArmR = new Vector3(0.5039f, 1.733f, -0.5368f), TwistR = 30f, OpenR = 0.9f,
                        LegL = new Vector3(-0.17f, 0.26f, 0.3f), FootYawL = 14f, FootPitchL = -20f,
                        LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.42f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.03f), RootYaw = 12f, HipsPos = new Vector3(0f, -0.12f, -0.04f), HipsYaw = 6f,
                        HipsPitch = 3f, TorsoYaw = 2f, TorsoPitch = -4f, HeadPitch = -8f,
                        ArmL = new Vector3(-0.5492f, 1.2657f, 0.1069f), TwistL = -20f, OpenL = 0.6f,
                        ArmR = new Vector3(0.526f, 1.2583f, -0.0657f), TwistR = 20f, OpenR = 0.6f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 34f,
                    }),
                    K(0.7f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.09f, -0.02f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 3f,
                        TorsoPitch = 6f, ArmL = new Vector3(-0.373f, 1.3238f, 0.354f), TwistL = -20f, OpenL = 0.3f,
                        ArmR = new Vector3(0.37f, 1.2992f, 0.1701f), TwistR = 20f, OpenR = 0.3f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 34f,
                    }),
                    K(1f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var knockdown = new AttackMove
            {
                Name = "Knockdown (on the back)", Length = 0.8f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, -0.0631f, 0.1776f), RootPitch = -78f, TorsoPitch = -6f, HeadPitch = -14f,
                        ArmL = new Vector3(-0.4242f, 0.213f, -1.8657f), TwistL = -30f, OpenL = 0.85f,
                        ArmR = new Vector3(0.4692f, 0.2328f, -1.8377f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(-0.15f, 0.78f, -0.5f), FootPitchL = 20f, LegR = new Vector3(0.19f, 0.58f, -0.3f),
                        FootPitchR = 20f,
                    }),
                    K(0.12f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.1518f, 0.138f), RootPitch = -86f, TorsoPitch = -2f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.6111f, 0.2088f, -1.7274f), TwistL = -30f, OpenL = 0.85f,
                        ArmR = new Vector3(0.6111f, 0.2089f, -1.7274f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(-0.15f, 0.4f, -0.4f), FootPitchL = 10f, LegR = new Vector3(0.2f, 0.3f, -0.2f),
                        FootPitchR = 10f,
                    }),
                    K(0.32f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.14f, 0.12f), RootPitch = -90f, HeadYaw = 18f, HeadPitch = 8f,
                        ArmL = new Vector3(-0.6466f, 0.1698f, -1.6226f), TwistL = -20f, OpenL = 0.7f,
                        ArmR = new Vector3(0.6246f, 0.1702f, -1.7012f), TwistR = 20f, OpenR = 0.7f,
                        LegL = new Vector3(-0.14f, 0.1f, -0.52f), LegR = new Vector3(0.2f, 0.1f, -0.04f), FootPitchR = -25f,
                    }),
                    K(0.8f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.14f, 0.12f), RootPitch = -90f, TorsoPitch = 3f, HeadYaw = 18f, HeadPitch = 12f,
                        ArmL = new Vector3(-0.6466f, 0.1698f, -1.6226f), TwistL = -20f, OpenL = 0.7f,
                        ArmR = new Vector3(0.6246f, 0.1702f, -1.7012f), TwistR = 20f, OpenR = 0.7f,
                        LegL = new Vector3(-0.14f, 0.1f, -0.52f), LegR = new Vector3(0.2f, 0.1f, -0.04f), FootPitchR = -25f,
                    }),
                },
            };

            var getUp = new AttackMove
            {
                Name = "Get up", Length = 0.6f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.14f, 0.12f), RootPitch = -90f, TorsoPitch = 3f, HeadYaw = 18f, HeadPitch = 12f,
                        ArmL = new Vector3(-0.6466f, 0.1698f, -1.6226f), TwistL = -20f, OpenL = 0.7f,
                        ArmR = new Vector3(0.6246f, 0.1702f, -1.7012f), TwistR = 20f, OpenR = 0.7f,
                        LegL = new Vector3(-0.14f, 0.1f, -0.52f), LegR = new Vector3(0.2f, 0.1f, -0.04f), FootPitchR = -25f,
                    }),
                    K(0.2f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, -0.4942f, 0.2032f), RootPitch = -55f, TorsoPitch = 28f, HeadPitch = 12f,
                        ArmL = new Vector3(-0.3565f, 0.1302f, -1.3008f), TwistL = -10f, OpenL = 0.9f,
                        ArmR = new Vector3(0.3136f, 0.6493f, -0.7318f), TwistR = 10f, OpenR = 0.3f,
                        LegL = new Vector3(-0.15f, 0.1f, -0.18f), FootPitchL = 45f, LegR = new Vector3(0.2f, 0.1f, 0.06f),
                        FootPitchR = 30f,
                    }),
                    K(0.4f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, -0.5328f, -0.153f), RootPitch = -6f, TorsoPitch = 30f, HeadPitch = -8f,
                        ArmL = new Vector3(-0.284f, 0.7129f, -0.0033f), TwistL = -20f, OpenL = 0.9f,
                        ArmR = new Vector3(0.2992f, 0.9878f, 0.1364f), TwistR = 20f, OpenR = 0.2f,
                        LegL = new Vector3(-0.16f, 0.1f, 0.12f), FootYawL = 10f, LegR = new Vector3(0.21f, 0.12f, -0.62f),
                        FootYawR = 20f, FootPitchR = -40f,
                    }),
                    K(0.6f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var tech = new AttackMove
            {
                Name = "Tech (flip up)", Length = 0.5f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, -0.4729f, 0.1846f), RootPitch = 326f, TorsoPitch = 20f, HeadPitch = 20f,
                        ArmL = new Vector3(-0.281f, 1.0359f, -0.3011f), TwistL = -20f, OpenL = 0.3f,
                        ArmR = new Vector3(0.281f, 1.0359f, -0.3011f), TwistR = 20f, OpenR = 0.3f,
                        LegL = new Vector3(-0.13f, 0.2347f, 0.2501f), LegR = new Vector3(0.14f, 0.2212f, 0.3195f),
                    }),
                    K(0.1f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 1.1158f, 0.7577f), RootPitch = 262f, TorsoPitch = 30f, HeadPitch = 25f,
                        ArmL = new Vector3(-0.2812f, 1.3849f, -0.8056f), TwistL = -20f, OpenL = 0.2f,
                        ElbowL = new Vector3(-0.4f, -0.9f, 0f), ArmR = new Vector3(0.2812f, 1.3849f, -0.8056f), TwistR = 20f,
                        OpenR = 0.2f, ElbowR = new Vector3(0.4f, -0.9f, 0f), LegL = new Vector3(-0.13f, 1.1758f, -0.1091f),
                        LegR = new Vector3(0.14f, 1.1758f, -0.1091f),
                    }),
                    K(0.15f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 1.9718f, 0.4472f), RootPitch = 221f, TorsoPitch = 30f, HeadPitch = 25f,
                        ArmL = new Vector3(-0.2812f, 1.1494f, -0.909f), TwistL = -20f, OpenL = 0.2f,
                        ElbowL = new Vector3(-0.4f, -0.9f, 0f), ArmR = new Vector3(0.2811f, 1.1494f, -0.909f), TwistR = 20f,
                        OpenR = 0.2f, ElbowR = new Vector3(0.4f, -0.9f, 0f), LegL = new Vector3(-0.13f, 1.4484f, -0.2463f),
                        LegR = new Vector3(0.14f, 1.4484f, -0.2463f),
                    }),
                    K(0.2f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 2.34f, -0.21f), RootPitch = 180f, TorsoPitch = 30f, HeadPitch = 25f,
                        ArmL = new Vector3(-0.2812f, 0.829f, -0.6943f), TwistL = -20f, OpenL = 0.2f,
                        ElbowL = new Vector3(-0.4f, -0.9f, 0f), ArmR = new Vector3(0.2812f, 0.8291f, -0.6942f), TwistR = 20f,
                        OpenR = 0.2f, ElbowR = new Vector3(0.4f, -0.9f, 0f), LegL = new Vector3(-0.13f, 1.49f, -0.39f),
                        LegR = new Vector3(0.14f, 1.49f, -0.39f),
                    }),
                    K(0.25f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 1.4103f, -1.1722f), RootPitch = 112f, TorsoPitch = 24f, HeadPitch = 10f,
                        ArmL = new Vector3(-0.2809f, 0.4182f, 0.0623f), TwistL = -20f, OpenL = 0.5f,
                        ElbowL = new Vector3(-0.4f, -0.9f, 0f), ArmR = new Vector3(0.2809f, 0.4187f, 0.0619f), TwistR = 20f,
                        OpenR = 0.5f, ElbowR = new Vector3(0.4f, -0.9f, 0f), LegL = new Vector3(-0.13f, 0.8236f, -0.6543f),
                        LegR = new Vector3(0.14f, 0.8236f, -0.6543f),
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, -0.179f, -0.8449f), RootPitch = 45f, TorsoPitch = 10f, HeadPitch = -20f,
                        ArmL = new Vector3(-0.4062f, 0.6077f, 0.4153f), TwistL = -20f, OpenL = 0.8f,
                        ElbowL = new Vector3(-0.4f, -0.9f, 0f), ArmR = new Vector3(0.406f, 0.6073f, 0.4143f), TwistR = 20f,
                        OpenR = 0.8f, ElbowR = new Vector3(0.4f, -0.9f, 0f), LegL = new Vector3(-0.16f, 0.12f, 0.08f),
                        FootPitchL = -45f, LegR = new Vector3(0.21f, 0.12f, -0.24f), FootPitchR = -45f,
                    }),
                    K(0.38f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.0286f, -0.3511f, -0.1346f), RootYaw = 12f, RootPitch = 8f,
                        HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 22f,
                        HeadPitch = -14f, ArmL = new Vector3(-0.3103f, 1.0338f, 0.5708f), TwistL = -20f, OpenL = 0.4f,
                        ElbowL = new Vector3(-0.2f, -0.45f, 0f), ArmR = new Vector3(0.3996f, 1.0498f, 0.4075f), TwistR = 20f,
                        OpenR = 0.4f, ElbowR = new Vector3(0.2f, -0.45f, 0f), LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.5f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var winded = new AttackMove
            {
                Name = "Winded (bent over, breathing hard)", Length = 0.9f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 6f, HipsPos = new Vector3(0f, -0.18f, -0.13f), HipsYaw = 3f, HipsPitch = 27f, TorsoYaw = 2f,
                        TorsoPitch = 42f, HeadPitch = -34f, ArmL = new Vector3(-0.14f, 0.73f, 0.32f), TwistL = -35f, OpenL = 0.9f,
                        ArmR = new Vector3(0.26f, 0.7f, 0.22f), TwistR = 35f, OpenR = 0.9f, LegL = new Vector3(-0.21f, 0.105f, 0.14f),
                        FootYawL = 10f, LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 22f,
                    }),
                    K(0.35f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 6f, HipsPos = new Vector3(0f, -0.168f, -0.13f), HipsYaw = 3f, HipsPitch = 25f, TorsoYaw = 2f,
                        TorsoPitch = 33f, HeadPitch = -40f, ArmL = new Vector3(-0.14f, 0.73f, 0.32f), TwistL = -35f, OpenL = 0.9f,
                        ArmR = new Vector3(0.26f, 0.7f, 0.22f), TwistR = 35f, OpenR = 0.9f, LegL = new Vector3(-0.21f, 0.105f, 0.14f),
                        FootYawL = 10f, LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 22f,
                    }),
                    K(0.9f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 6f, HipsPos = new Vector3(0f, -0.18f, -0.13f), HipsYaw = 3f, HipsPitch = 27f, TorsoYaw = 2f,
                        TorsoPitch = 42f, HeadPitch = -34f, ArmL = new Vector3(-0.14f, 0.73f, 0.32f), TwistL = -35f, OpenL = 0.9f,
                        ArmR = new Vector3(0.26f, 0.7f, 0.22f), TwistR = 35f, OpenR = 0.9f, LegL = new Vector3(-0.21f, 0.105f, 0.14f),
                        FootYawL = 10f, LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 22f,
                    }),
                },
            };

            var spinOut = new AttackMove
            {
                Name = "Spin-out (swept off the feet)", Length = 0.55f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.05f, -0.05f), RootYaw = -360f, RootPitch = -22f,
                        HipsPos = new Vector3(0f, -0.06f, -0.04f), HipsYaw = 6f, HipsPitch = -6f, TorsoYaw = 4f, TorsoPitch = -12f,
                        TorsoRoll = 6f, HeadYaw = -350f, HeadPitch = -22f, ArmL = new Vector3(-0.5485f, 1.7551f, -0.6902f),
                        TwistL = -30f, OpenL = 0.85f, ArmR = new Vector3(0.4802f, 1.735f, -0.901f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(-0.15f, 0.5f, 0.45f), FootYawL = -360f, FootPitchL = 30f,
                        LegR = new Vector3(0.2f, 0.36f, 0.3f), FootYawR = -360f, FootPitchR = 25f,
                    }),
                    K(0.0688f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.026f, 0.0949f, -0.026f), RootYaw = -315f, RootPitch = -28.872f, RootRoll = 4.229f,
                        HipsPos = new Vector3(0f, -0.06f, -0.04f), HipsYaw = 6f, HipsPitch = -5.471f, TorsoYaw = 4f,
                        TorsoPitch = -10.414f, TorsoRoll = 7.057f, HeadYaw = -303.943f, HeadPitch = -19.886f,
                        ArmL = new Vector3(-1.0735f, 1.6389f, -0.1009f), TwistL = -30f, OpenL = 0.85f,
                        ArmR = new Vector3(-0.4729f, 1.6203f, -1.0075f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(0.1056f, 0.5211f, 0.3177f), FootYawL = -315f, FootPitchL = 27.357f,
                        LegR = new Vector3(0.3274f, 0.3864f, 0.0445f), FootYawR = -315f, FootPitchR = 23.678f,
                    }),
                    K(0.1375f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.0111f, 0.1822f, 0f), RootYaw = -270f, RootPitch = -42.222f, RootRoll = 12.445f,
                        HipsPos = new Vector3(0f, -0.06f, -0.04f), HipsYaw = 6f, HipsPitch = -4.444f, TorsoYaw = 4f,
                        TorsoPitch = -7.333f, TorsoRoll = 9.111f, HeadYaw = -256.889f, HeadPitch = -15.778f,
                        ArmL = new Vector3(-1.103f, 1.4133f, 0.9583f), TwistL = -30f, OpenL = 0.85f,
                        ArmR = new Vector3(-1.3301f, 1.3975f, -0.1795f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(0.0067f, 0.5622f, 0.15f), FootYawL = -270f, FootPitchL = 22.222f,
                        LegR = new Vector3(0.1911f, 0.4378f, -0.2f), FootYawR = -270f, FootPitchR = 21.111f,
                    }),
                    K(0.2063f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.0002f, 0.2198f, -0.0002f), RootYaw = -225f, RootPitch = -48.048f, RootRoll = 15.981f,
                        HipsPos = new Vector3(0f, -0.06f, -0.04f), HipsYaw = 6f, HipsPitch = -3.983f, TorsoYaw = 4f, TorsoPitch = -6f,
                        TorsoRoll = 9.986f, HeadYaw = -211.01f, HeadPitch = -13.995f, ArmL = new Vector3(-0.1044f, 1.3142f, 1.6238f),
                        TwistL = -30f, OpenL = 0.85f, ArmR = new Vector3(-1.0943f, 1.2994f, 0.9608f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(0.0207f, 0.5803f, 0.1914f), FootYawL = -225f, FootPitchL = 20f,
                        LegR = new Vector3(-0.0289f, 0.4602f, -0.2539f), FootYawR = -225f, FootPitchR = 20f,
                    }),
                    K(0.275f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.1891f, -0.0309f), RootYaw = -180f, RootPitch = -54.173f, RootRoll = 13.531f,
                        HipsPos = new Vector3(0f, -0.0538f, -0.0338f), HipsYaw = 6f, HipsPitch = -1.839f, TorsoYaw = 4f,
                        TorsoPitch = -6f, TorsoRoll = 8.148f, HeadYaw = -167.235f, HeadPitch = -13.383f,
                        ArmL = new Vector3(0.942f, 1.1372f, 1.359f), TwistL = -30f, OpenL = 0.85f,
                        ArmR = new Vector3(-0.1884f, 1.0878f, 1.5143f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(0.15f, 0.617f, 0.2064f), FootYawL = -180f, FootPitchL = 20f,
                        LegR = new Vector3(-0.1969f, 0.4878f, -0.0489f), FootYawR = -180f, FootPitchR = 20f,
                    }),
                    K(0.3438f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.0578f, 0.1383f, -0.0578f), RootYaw = -135f, RootPitch = -64.344f, RootRoll = 9.462f,
                        HipsPos = new Vector3(0f, -0.0437f, -0.0237f), HipsYaw = 6f, HipsPitch = 1.72f, TorsoYaw = 4f,
                        TorsoPitch = -6f, TorsoRoll = 5.097f, HeadYaw = -124.269f, HeadPitch = -12.366f,
                        ArmL = new Vector3(1.6326f, 0.8433f, 0.6111f), TwistL = -30f, OpenL = 0.85f,
                        ArmR = new Vector3(0.8988f, 0.7365f, 1.3862f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(0.3527f, 0.6781f, 0.1406f), FootYawL = -135f, FootPitchL = 20f,
                        LegR = new Vector3(-0.0408f, 0.5335f, 0.2305f), FootYawR = -135f, FootPitchR = 20f,
                    }),
                    K(0.4125f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.1013f, 0.1169f, 0f), RootYaw = -90f, RootPitch = -68.17f, RootRoll = 7.864f,
                        HipsPos = new Vector3(0f, -0.0393f, -0.0197f), HipsYaw = 5.898f, HipsPitch = 2.949f, TorsoYaw = 3.932f,
                        TorsoPitch = -6f, TorsoRoll = 3.932f, HeadYaw = -80.17f, HeadPitch = -12.034f,
                        ArmL = new Vector3(1.6717f, 0.7287f, -0.6396f), TwistL = -30f, OpenL = 0.85f,
                        ArmR = new Vector3(1.6554f, 0.6037f, 0.402f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(0.4017f, 0.7014f, -0.15f), FootYawL = -90f, FootPitchL = 20f,
                        LegR = new Vector3(0.2017f, 0.5505f, 0.19f), FootYawR = -90f, FootPitchR = 20f,
                    }),
                    K(0.4813f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.1017f, 0.0165f, 0.1017f), RootYaw = -45f, RootPitch = -73.653f, RootRoll = 3.478f,
                        HipsPos = new Vector3(0f, -0.0174f, -0.0087f), HipsYaw = 2.608f, HipsPitch = 1.304f, TorsoYaw = 1.739f,
                        TorsoPitch = -6f, TorsoRoll = 1.739f, HeadYaw = -40.653f, HeadPitch = -13.131f,
                        ArmL = new Vector3(0.8913f, 0.4411f, -1.6259f), TwistL = -30f, OpenL = 0.85f,
                        ArmR = new Vector3(1.5532f, 0.3969f, -0.9317f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(0.2167f, 0.7452f, -0.4289f), FootYawL = -45f, FootPitchL = 20f,
                        LegR = new Vector3(0.3157f, 0.567f, -0.047f), FootYawR = -45f, FootPitchR = 20f,
                    }),
                    K(0.55f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, -0.0631f, 0.1776f), RootPitch = -78f, TorsoPitch = -6f, HeadPitch = -14f,
                        ArmL = new Vector3(-0.4242f, 0.213f, -1.8657f), TwistL = -30f, OpenL = 0.85f,
                        ArmR = new Vector3(0.4692f, 0.2328f, -1.8377f), TwistR = 30f, OpenR = 0.85f,
                        LegL = new Vector3(-0.15f, 0.78f, -0.5f), FootPitchL = 20f, LegR = new Vector3(0.19f, 0.58f, -0.3f),
                        FootPitchR = 20f,
                    }),
                },
            };

            var clash = new AttackMove
            {
                Name = "Clash (bounced off)", Length = 0.42f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.05f), RootYaw = 12f, RootPitch = -4f,
                        HipsPos = new Vector3(0f, -0.08f, -0.04f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 14f, TorsoPitch = -12f,
                        HeadPitch = -18f, ArmL = new Vector3(-0.4524f, 1.8096f, 0.1841f), TwistL = -40f, OpenL = 0.7f,
                        ArmR = new Vector3(0.4162f, 1.3358f, -0.2155f), TwistR = 20f, OpenR = 0.3f,
                        LegL = new Vector3(-0.18f, 0.2f, 0.24f), FootYawL = 14f, FootPitchL = -15f,
                        LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.14f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.1f), RootYaw = 12f, RootPitch = -6f, HipsPos = new Vector3(0f, -0.1f, -0.06f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 18f, TorsoPitch = -16f, HeadPitch = -20f,
                        ArmL = new Vector3(-0.53f, 1.8099f, -0.0004f), TwistL = -40f, OpenL = 0.8f,
                        ArmR = new Vector3(0.3977f, 1.269f, -0.4419f), TwistR = 20f, OpenR = 0.4f,
                        LegL = new Vector3(-0.18f, 0.26f, 0.2f), FootYawL = 14f, FootPitchL = -20f,
                        LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.27f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.06f), RootYaw = 12f, RootPitch = -1f,
                        HipsPos = new Vector3(0f, -0.09f, -0.02f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 8f, HeadPitch = -8f,
                        ArmL = new Vector3(-0.3513f, 1.4637f, 0.3661f), TwistL = -25f, OpenL = 0.3f,
                        ArmR = new Vector3(0.3414f, 1.3042f, 0.0536f), TwistR = 20f, OpenR = 0.2f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 34f,
                    }),
                    K(0.42f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };
            return new Dictionary<string, AttackMove>
            {
                ["flinchHigh"] = flinchHigh,
                ["flinchHighR"] = flinchHighR,
                ["flinchBody"] = flinchBody,
                ["stagger"] = stagger,
                ["knockdown"] = knockdown,
                ["getUp"] = getUp,
                ["tech"] = tech,
                ["winded"] = winded,
                ["spinOut"] = spinOut,
                ["clash"] = clash,
            };
        }
        // </hit keys>
    }

    /// <summary>
    /// Fighting-style stance idles (overhaul T4; Blender actions <c>Stance.&lt;key&gt;</c> in <c>player.blend</c>, keyed on PlayerRig through
    /// tools/attack_keys_blender.py): one breathing loop per style (<c>Core.FightingStyles</c>' StanceKey: freestyle, rushdown, counter,
    /// breaker), played under everything else while standing (upper body while walking), so the opponent can read the style at a
    /// glance. Each loop's last key equals its first; no root offset (the moves blend from the stance as their base pose).
    /// </summary>
    public static class StancePoses
    {
        public static AttackMove Get(string key) => key != null && Keyed.TryGetValue(key, out var m) ? m : null;

        private static readonly Dictionary<string, AttackMove> Keyed = BuildStances();

        // <stance keys> generated from the Blender actions Stance.* (player.blend; tools/attack_keys_blender.py reads it back)
        private static Dictionary<string, AttackMove> BuildStances()
        {
            AttackKey K(float t, KeyEase e, AttackPose p) => new() { T = t, Ease = e, Pose = p };

            var freestyle = new AttackMove
            {
                Name = "Freestyle stance", Length = 1.2f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 18f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f,
                        HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.6f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.082f, 0f), HipsYaw = 18f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 8f,
                        HeadPitch = -8f, ArmL = new Vector3(-0.07f, 1.535f, 0.33f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.47f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(1.2f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 18f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f,
                        HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var rushdown = new AttackMove
            {
                Name = "Rushdown stance", Length = 0.5f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.11f, 0.03f), HipsYaw = 14f, HipsPitch = 10f, TorsoYaw = 2f, TorsoPitch = 22f,
                        HeadPitch = -22f, ArmL = new Vector3(-0.1f, 1.7f, 0.46f), TwistL = -35f,
                        ElbowL = new Vector3(-0.3f, -0.85f, 0.1f), ArmR = new Vector3(0.12f, 1.65f, 0.4f), TwistR = 35f,
                        ElbowR = new Vector3(0.3f, -0.85f, 0.1f), LegL = new Vector3(-0.17f, 0.105f, 0.2f), FootYawL = 10f,
                        LegR = new Vector3(0.2f, 0.105f, -0.18f), FootYawR = 30f,
                    }),
                    K(0.25f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.05f, 0.03f), HipsYaw = 11f, HipsPitch = 10f, TorsoYaw = -3f, TorsoPitch = 22f,
                        HeadPitch = -22f, ArmL = new Vector3(-0.1f, 1.73f, 0.46f), TwistL = -35f,
                        ElbowL = new Vector3(-0.3f, -0.85f, 0.1f), ArmR = new Vector3(0.12f, 1.68f, 0.4f), TwistR = 35f,
                        ElbowR = new Vector3(0.3f, -0.85f, 0.1f), LegL = new Vector3(-0.17f, 0.13f, 0.2f), FootYawL = 10f,
                        LegR = new Vector3(0.2f, 0.13f, -0.18f), FootYawR = 30f,
                    }),
                    K(0.5f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.11f, 0.03f), HipsYaw = 14f, HipsPitch = 10f, TorsoYaw = 2f, TorsoPitch = 22f,
                        HeadPitch = -22f, ArmL = new Vector3(-0.1f, 1.7f, 0.46f), TwistL = -35f,
                        ElbowL = new Vector3(-0.3f, -0.85f, 0.1f), ArmR = new Vector3(0.12f, 1.65f, 0.4f), TwistR = 35f,
                        ElbowR = new Vector3(0.3f, -0.85f, 0.1f), LegL = new Vector3(-0.17f, 0.105f, 0.2f), FootYawL = 10f,
                        LegR = new Vector3(0.2f, 0.105f, -0.18f), FootYawR = 30f,
                    }),
                },
            };

            var counter = new AttackMove
            {
                Name = "Counter stance", Length = 1.6f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.15f, -0.05f), HipsYaw = 38f, HipsPitch = 2f, TorsoYaw = 8f, TorsoPitch = 3f,
                        HeadYaw = -30f, HeadPitch = -2f, ArmL = new Vector3(-0.03f, 1.56f, 0.56f), TwistL = -45f, OpenL = 0.85f,
                        ArmR = new Vector3(0.12f, 1.72f, 0.18f), TwistR = 30f, OpenR = 0.6f, LegL = new Vector3(-0.1f, 0.105f, 0.4f),
                        FootYawL = 24f, LegR = new Vector3(0.26f, 0.105f, -0.3f), FootYawR = 72f,
                    }),
                    K(0.8f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.17f, -0.05f), HipsYaw = 38f, HipsPitch = 2f, TorsoYaw = 8f, TorsoPitch = 5f,
                        HeadYaw = -30f, HeadPitch = -2f, ArmL = new Vector3(-0.01f, 1.59f, 0.53f), TwistL = -45f, OpenL = 0.85f,
                        ArmR = new Vector3(0.12f, 1.705f, 0.18f), TwistR = 30f, OpenR = 0.6f, LegL = new Vector3(-0.1f, 0.105f, 0.4f),
                        FootYawL = 24f, LegR = new Vector3(0.26f, 0.105f, -0.3f), FootYawR = 72f,
                    }),
                    K(1.6f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.15f, -0.05f), HipsYaw = 38f, HipsPitch = 2f, TorsoYaw = 8f, TorsoPitch = 3f,
                        HeadYaw = -30f, HeadPitch = -2f, ArmL = new Vector3(-0.03f, 1.56f, 0.56f), TwistL = -45f, OpenL = 0.85f,
                        ArmR = new Vector3(0.12f, 1.72f, 0.18f), TwistR = 30f, OpenR = 0.6f, LegL = new Vector3(-0.1f, 0.105f, 0.4f),
                        FootYawL = 24f, LegR = new Vector3(0.26f, 0.105f, -0.3f), FootYawR = 72f,
                    }),
                },
            };

            var breaker = new AttackMove
            {
                Name = "Breaker stance", Length = 1.4f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.19f, 0f), HipsYaw = 6f, HipsPitch = 10f, TorsoYaw = 4f, TorsoPitch = 28f,
                        HeadPitch = -28f, ArmL = new Vector3(-0.34f, 1.24f, 0.48f), TwistL = -60f,
                        ArmR = new Vector3(0.34f, 1.2f, 0.42f), TwistR = 60f, LegL = new Vector3(-0.33f, 0.105f, 0.14f),
                        FootYawL = -8f, LegR = new Vector3(0.33f, 0.105f, -0.12f), FootYawR = 26f,
                    }),
                    K(0.55f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.21f, 0f), HipsYaw = 6f, HipsPitch = 10f, TorsoYaw = 4f, TorsoPitch = 23f,
                        HeadPitch = -23f, ArmL = new Vector3(-0.36f, 1.29f, 0.47f), TwistL = -60f,
                        ArmR = new Vector3(0.36f, 1.25f, 0.41f), TwistR = 60f, LegL = new Vector3(-0.33f, 0.105f, 0.14f),
                        FootYawL = -8f, LegR = new Vector3(0.33f, 0.105f, -0.12f), FootYawR = 26f,
                    }),
                    K(1.4f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.19f, 0f), HipsYaw = 6f, HipsPitch = 10f, TorsoYaw = 4f, TorsoPitch = 28f,
                        HeadPitch = -28f, ArmL = new Vector3(-0.34f, 1.24f, 0.48f), TwistL = -60f,
                        ArmR = new Vector3(0.34f, 1.2f, 0.42f), TwistR = 60f, LegL = new Vector3(-0.33f, 0.105f, 0.14f),
                        FootYawL = -8f, LegR = new Vector3(0.33f, 0.105f, -0.12f), FootYawR = 26f,
                    }),
                },
            };
            return new Dictionary<string, AttackMove>
            {
                ["freestyle"] = freestyle,
                ["rushdown"] = rushdown,
                ["counter"] = counter,
                ["breaker"] = breaker,
            };
        }
        // </stance keys>
    }

    /// <summary>
    /// Techniques (overhaul T3; Blender actions <c>Technique.&lt;name&gt;</c> in <c>player.blend</c>): the sweep and the air spike for the
    /// fists (sweep, spike) and the sword (swordSweep, swordSpike). <see cref="BasicMoveset.Sweep"/> / <see cref="BasicMoveset.Spike"/>
    /// point at them; the server times the blow by the move's <see cref="AttackMove.Hit"/>. Overhaul T4 adds the style signatures:
    /// Rushdown's barrage (a loop, <c>barrage</c>) and its closing palm push (<c>barragePush</c>), Counter's deflection (<c>parry</c>).
    /// </summary>
    public static class TechniquePoses
    {
        public static AttackMove Get(string name) => name != null && Keyed.TryGetValue(name, out var m) ? m : null;

        private static readonly Dictionary<string, AttackMove> Keyed = BuildTechs();

        // <tech keys> generated from the Blender actions Technique.* (player.blend; tools/attack_keys_blender.py reads it back)
        private static Dictionary<string, AttackMove> BuildTechs()
        {
            AttackKey K(float t, KeyEase e, AttackPose p) => new() { T = t, Ease = e, Pose = p };

            var sweep = new AttackMove
            {
                Name = "Sweep kick", Zone = HitZone.Legs, Height = AttackHeight.Low, Limb = StrikeLimb.FootR, Hit = 0.38f, Streak = new Vector2(0.28f, 0.48f), Length = 0.84f, Big = true,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.24f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 46f, HipsPos = new Vector3(0f, -0.46f, 0.04f), HipsYaw = 8f, HipsPitch = 18f, TorsoYaw = 6f,
                        TorsoPitch = 34f, HeadPitch = -28f, ArmL = new Vector3(-0.0225f, 0.6521f, 0.5818f), TwistL = -10f,
                        OpenL = 0.9f, ArmR = new Vector3(0.6471f, 0.6923f, 0.0144f), TwistR = 10f, OpenR = 0.7f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.24f), FootYawL = 30f, LegR = new Vector3(0.6f, 0.11f, -0.32f),
                        FootYawR = 74f,
                    }),
                    K(0.31f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 30f, HipsPos = new Vector3(0f, -0.54f, 0.04f), HipsYaw = 8f, HipsPitch = 18f, TorsoPitch = 34f,
                        HeadPitch = -28f, ArmL = new Vector3(-0.1408f, 0.5637f, 0.5743f), TwistL = -10f, OpenL = 0.9f,
                        ArmR = new Vector3(0.6663f, 0.6499f, 0.0043f), TwistR = 10f, OpenR = 0.7f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.24f), FootYawL = 30f, LegR = new Vector3(0.86f, 0.12f, 0.28f),
                        FootYawR = 64f,
                    }),
                    K(0.38f, KeyEase.In, new AttackPose
                    {
                        RootYaw = -6f, HipsPos = new Vector3(0f, -0.54f, 0.04f), HipsYaw = 8f, HipsPitch = 18f, TorsoYaw = -12f,
                        TorsoPitch = 34f, HeadPitch = -28f, ArmL = new Vector3(-0.3331f, 0.5644f, 0.4784f), TwistL = -10f,
                        OpenL = 0.9f, ArmR = new Vector3(0.4871f, 0.7203f, 0.0625f), TwistR = 10f, OpenR = 0.7f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.24f), FootYawL = 30f, LegR = new Vector3(0.24f, 0.12f, 1f),
                        FootYawR = 12f,
                    }),
                    K(0.48f, KeyEase.Snap, new AttackPose
                    {
                        RootYaw = -46f, HipsPos = new Vector3(0f, -0.54f, 0.04f), HipsYaw = 8f, HipsPitch = 18f, TorsoYaw = -18f,
                        TorsoPitch = 34f, HeadPitch = -28f, ArmL = new Vector3(-0.3924f, 0.5756f, 0.2627f), TwistL = -10f,
                        OpenL = 0.9f, ArmR = new Vector3(0.2075f, 0.8053f, 0.0312f), TwistR = 10f, OpenR = 0.7f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.24f), FootYawL = 30f, LegR = new Vector3(-0.6f, 0.12f, 0.72f),
                        FootYawR = -44f,
                    }),
                    K(0.64f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = -12f, HipsPos = new Vector3(0f, -0.26f, 0f), HipsYaw = 8f, HipsPitch = 10f, TorsoYaw = -4f,
                        TorsoPitch = 20f, HeadPitch = -14f, ArmL = new Vector3(-0.3854f, 1.0937f, 0.4343f), TwistL = -10f,
                        OpenL = 0.9f, ArmR = new Vector3(0.3912f, 1.092f, 0.4408f), TwistR = 10f, OpenR = 0.7f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.24f), FootYawL = 30f, LegR = new Vector3(0.12f, 0.42f, 0.28f),
                        FootYawR = 10f, FootPitchR = -20f,
                    }),
                    K(0.84f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var swordSweep = new AttackMove
            {
                Name = "Sweeping slash", Zone = HitZone.Legs, Height = AttackHeight.Low, Limb = StrikeLimb.HandR, Hit = 0.38f, Streak = new Vector2(0.3f, 0.5f), Length = 0.86f, Big = true,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.26f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.04f), RootYaw = 62f, HipsPos = new Vector3(0f, -0.34f, 0f), HipsYaw = 15.5f,
                        HipsPitch = 12f, TorsoYaw = 20f, TorsoPitch = 26f, HeadPitch = -22f, ArmL = new Vector3(-0.22f, 1.02f, 0.62f),
                        TwistL = -30f, OpenL = 0.9f, ArmR = new Vector3(0.5927f, 1.1457f, -0.3195f), TwistR = -113.69f, WristR = 0.98f,
                        ElbowR = new Vector3(0.3291f, -0.895f, 0.3012f), LegL = new Vector3(-0.3f, 0.105f, 0.52f), FootYawL = 8f,
                        LegR = new Vector3(0.34f, 0.105f, -0.34f), FootYawR = 48f,
                    }),
                    K(0.38f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.14f), HipsPos = new Vector3(0f, -0.42f, 0f), HipsPitch = 14f, TorsoPitch = 30f,
                        HeadPitch = -26f, ArmL = new Vector3(-0.52f, 1.05f, 0.05f), TwistL = -30f, OpenL = 0.85f,
                        ArmR = new Vector3(0.3457f, 0.7579f, 0.6771f), TwistR = -71.26f, WristR = 50f,
                        ElbowR = new Vector3(0.407f, -0.8844f, -0.2286f), LegL = new Vector3(-0.3f, 0.105f, 0.6f), FootYawL = 8f,
                        LegR = new Vector3(0.34f, 0.105f, -0.34f), FootYawR = 40f,
                    }),
                    K(0.46f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.14f), RootYaw = -30f, HipsPos = new Vector3(0f, -0.42f, 0f), HipsYaw = -7.5f,
                        HipsPitch = 14f, TorsoYaw = -10f, TorsoPitch = 30f, HeadPitch = -24f,
                        ArmL = new Vector3(-0.52f, 1.08f, -0.15f), TwistL = -30f, OpenL = 0.85f,
                        ArmR = new Vector3(-0.1455f, 0.7531f, 0.7694f), TwistR = 16.9f, WristR = 46.71f,
                        ElbowR = new Vector3(0.6816f, -0.6755f, -0.2814f), LegL = new Vector3(-0.3f, 0.105f, 0.6f), FootYawL = 6f,
                        LegR = new Vector3(0.34f, 0.105f, -0.34f), FootYawR = 34f,
                    }),
                    K(0.58f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.14f), RootYaw = -58f, HipsPos = new Vector3(0f, -0.4f, 0f), HipsYaw = -14.5f,
                        HipsPitch = 12f, TorsoYaw = -20f, TorsoPitch = 26f, HeadPitch = -20f, ArmL = new Vector3(-0.5f, 1.1f, -0.28f),
                        TwistL = -30f, OpenL = 0.85f, ArmR = new Vector3(-0.5884f, 0.9101f, 0.5188f), TwistR = 40.3f, WristR = 25.93f,
                        ElbowR = new Vector3(0.6797f, -0.7056f, -0.2003f), LegL = new Vector3(-0.3f, 0.105f, 0.6f), FootYawL = 4f,
                        LegR = new Vector3(0.34f, 0.105f, -0.34f), FootYawR = 30f,
                    }),
                    K(0.86f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };

            var spike = new AttackMove
            {
                Name = "Axe-handle spike", Zone = HitZone.Crown, Height = AttackHeight.Overhead, Limb = StrikeLimb.HandR, Hit = 0.18f, Streak = new Vector2(0.12f, 0.28f), Length = 0.56f, Big = true,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.12f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPitch = -6f, TorsoPitch = -16f, HeadPitch = 14f, ArmL = new Vector3(-0.06f, 2.27f, -0.06f), TwistL = -50f,
                        ElbowL = new Vector3(-0.62f, -0.1f, -0.05f), ArmR = new Vector3(0.06f, 2.27f, -0.06f), TwistR = 50f,
                        ElbowR = new Vector3(0.62f, -0.1f, -0.05f), LegL = new Vector3(-0.16f, 0.55f, 0.26f), FootPitchL = 30f,
                        LegR = new Vector3(0.17f, 0.46f, -0.04f), FootPitchR = 30f,
                    }),
                    K(0.18f, KeyEase.In, new AttackPose
                    {
                        HipsPitch = 14f, TorsoPitch = 46f, HeadPitch = 30f, ArmL = new Vector3(-0.05f, 0.86f, 0.66f), TwistL = -40f,
                        ElbowL = new Vector3(-0.62f, -0.1f, -0.05f), ArmR = new Vector3(0.05f, 0.86f, 0.66f), TwistR = 40f,
                        ElbowR = new Vector3(0.62f, -0.1f, -0.05f), LegL = new Vector3(-0.16f, 0.4f, -0.3f), FootPitchL = 40f,
                        LegR = new Vector3(0.17f, 0.5f, -0.42f), FootPitchR = 40f,
                    }),
                    K(0.28f, KeyEase.Snap, new AttackPose
                    {
                        HipsPitch = 14f, TorsoPitch = 54f, HeadPitch = 34f, ArmL = new Vector3(-0.05f, 0.66f, 0.52f), TwistL = -40f,
                        ElbowL = new Vector3(-0.62f, -0.1f, -0.05f), ArmR = new Vector3(0.05f, 0.66f, 0.52f), TwistR = 40f,
                        ElbowR = new Vector3(0.62f, -0.1f, -0.05f), LegL = new Vector3(-0.16f, 0.4f, -0.3f), FootPitchL = 40f,
                        LegR = new Vector3(0.17f, 0.5f, -0.42f), FootPitchR = 40f,
                    }),
                    K(0.56f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var swordSpike = new AttackMove
            {
                Name = "Downward cleave", Zone = HitZone.Crown, Height = AttackHeight.Overhead, Limb = StrikeLimb.HandR, Hit = 0.18f, Streak = new Vector2(0.12f, 0.28f), Length = 0.56f, Big = true,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.12f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPitch = -6f, TorsoPitch = -14f, HeadPitch = 12f, ArmL = new Vector3(-0.55f, 1.75f, 0.1f), TwistL = -20f,
                        OpenL = 0.8f, ArmR = new Vector3(0.3268f, 2.0657f, 0.0005f), TwistR = -93.2f, WristR = 18.81f,
                        ElbowR = new Vector3(0.8035f, -0.5084f, 0.3097f), LegL = new Vector3(-0.16f, 0.55f, 0.26f), FootPitchL = 30f,
                        LegR = new Vector3(0.17f, 0.46f, -0.04f), FootPitchR = 30f,
                    }),
                    K(0.15f, KeyEase.In, new AttackPose
                    {
                        HipsPitch = 2f, TorsoPitch = 12f, HeadPitch = 18f, ArmL = new Vector3(-0.55f, 1.55f, 0.05f), TwistL = -20f,
                        OpenL = 0.8f, ArmR = new Vector3(0.4098f, 1.943f, 0.4f), TwistR = -90.23f, WristR = 34.69f,
                        ElbowR = new Vector3(0.8684f, -0.4949f, 0.0308f), LegL = new Vector3(-0.16f, 0.55f, 0.26f), FootPitchL = 30f,
                        LegR = new Vector3(0.17f, 0.46f, -0.04f), FootPitchR = 30f,
                    }),
                    K(0.18f, KeyEase.In, new AttackPose
                    {
                        HipsPitch = 12f, TorsoPitch = 42f, HeadPitch = 28f, ArmL = new Vector3(-0.55f, 1.35f, -0.1f), TwistL = -20f,
                        OpenL = 0.8f, ArmR = new Vector3(0.2577f, 1.3606f, 0.7412f), TwistR = 129.76f, WristR = 44.04f,
                        ElbowR = new Vector3(0.94f, -0.3212f, 0.1155f), LegL = new Vector3(-0.16f, 0.4f, -0.3f), FootPitchL = 40f,
                        LegR = new Vector3(0.17f, 0.5f, -0.42f), FootPitchR = 40f,
                    }),
                    K(0.28f, KeyEase.Snap, new AttackPose
                    {
                        HipsPitch = 14f, TorsoPitch = 50f, HeadPitch = 30f, ArmL = new Vector3(-0.55f, 1.3f, -0.15f), TwistL = -20f,
                        OpenL = 0.8f, ArmR = new Vector3(0.2335f, 1.1021f, 0.5638f), TwistR = 147.9f, WristR = 38.91f,
                        ElbowR = new Vector3(0.8507f, -0.5242f, 0.0389f), LegL = new Vector3(-0.16f, 0.4f, -0.3f), FootPitchL = 40f,
                        LegR = new Vector3(0.17f, 0.5f, -0.42f), FootPitchR = 40f,
                    }),
                    K(0.56f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };

            var barrage = new AttackMove
            {
                Name = "Barrage", Limb = StrikeLimb.HandL, Hit = 0f, Streak = new Vector2(0f, 0.15f), Length = 0.15f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 18f, HipsPos = new Vector3(0f, -0.1f, 0.04f), HipsYaw = 6f, HipsPitch = 8f, TorsoYaw = 10f,
                        TorsoPitch = 12f, HeadPitch = -12f, ArmL = new Vector3(-0.05f, 1.86f, 0.98f), TwistL = -60f,
                        ArmR = new Vector3(0.14f, 1.62f, 0.3f), TwistR = 25f, LegL = new Vector3(-0.18f, 0.105f, 0.34f),
                        FootYawL = 12f, LegR = new Vector3(0.22f, 0.105f, -0.24f), FootYawR = 34f,
                    }),
                    K(0.075f, KeyEase.Snap, new AttackPose
                    {
                        RootYaw = 6f, HipsPos = new Vector3(0f, -0.1f, 0.04f), HipsYaw = -2f, HipsPitch = 8f, TorsoYaw = -12f,
                        TorsoPitch = 12f, HeadPitch = -12f, ArmL = new Vector3(-0.13f, 1.66f, 0.32f), TwistL = -25f,
                        ArmR = new Vector3(0.04f, 1.78f, 0.98f), TwistR = 60f, LegL = new Vector3(-0.18f, 0.105f, 0.34f),
                        FootYawL = 12f, LegR = new Vector3(0.22f, 0.105f, -0.24f), FootYawR = 34f,
                    }),
                    K(0.15f, KeyEase.Snap, new AttackPose
                    {
                        RootYaw = 18f, HipsPos = new Vector3(0f, -0.1f, 0.04f), HipsYaw = 6f, HipsPitch = 8f, TorsoYaw = 10f,
                        TorsoPitch = 12f, HeadPitch = -12f, ArmL = new Vector3(-0.05f, 1.86f, 0.98f), TwistL = -60f,
                        ArmR = new Vector3(0.14f, 1.62f, 0.3f), TwistR = 25f, LegL = new Vector3(-0.18f, 0.105f, 0.34f),
                        FootYawL = 12f, LegR = new Vector3(0.22f, 0.105f, -0.24f), FootYawR = 34f,
                    }),
                },
            };

            var barragePush = new AttackMove
            {
                Name = "Barrage push", Limb = StrikeLimb.HandR, Hit = 0.13f, Streak = new Vector2(0.07f, 0.18f), Length = 0.52f, Big = true,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.1f, 0.04f), HipsYaw = 6f, HipsPitch = 8f, TorsoYaw = 6f,
                        TorsoPitch = 12f, HeadPitch = -12f, ArmL = new Vector3(-0.1f, 1.7f, 0.4f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.62f, 0.32f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.34f),
                        FootYawL = 12f, LegR = new Vector3(0.22f, 0.105f, -0.24f), FootYawR = 34f,
                    }),
                    K(0.07f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 30f, HipsPos = new Vector3(0f, -0.12f, -0.02f), HipsYaw = 10f, HipsPitch = 3f, TorsoYaw = 18f,
                        TorsoPitch = 6f, HeadPitch = -8f, ArmL = new Vector3(-0.22f, 1.62f, 0.5f), TwistL = -30f, OpenL = 0.6f,
                        ArmR = new Vector3(0.3f, 1.3f, -0.1f), TwistR = 70f, OpenR = 1f, LegL = new Vector3(-0.18f, 0.105f, 0.34f),
                        FootYawL = 12f, LegR = new Vector3(0.22f, 0.105f, -0.24f), FootYawR = 34f,
                    }),
                    K(0.13f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.16f), RootYaw = -10f, HipsPos = new Vector3(0f, -0.12f, 0.06f), HipsYaw = -6f,
                        HipsPitch = 8f, TorsoYaw = -14f, TorsoPitch = 10f, HeadPitch = -10f, ArmL = new Vector3(-0.3f, 1.5f, 0.1f),
                        TwistL = -20f, OpenL = 0.5f, ArmR = new Vector3(0.06f, 1.68f, 1.12f), TwistR = 80f, OpenR = 1f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.56f), FootYawL = 10f, LegR = new Vector3(0.22f, 0.105f, -0.2f),
                        FootYawR = 40f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.16f), RootYaw = -10f, HipsPos = new Vector3(0f, -0.12f, 0.06f), HipsYaw = -6f,
                        HipsPitch = 8f, TorsoYaw = -14f, TorsoPitch = 8f, HeadPitch = -10f, ArmL = new Vector3(-0.3f, 1.5f, 0.1f),
                        TwistL = -20f, OpenL = 0.5f, ArmR = new Vector3(0.06f, 1.68f, 1.08f), TwistR = 80f, OpenR = 1f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.56f), FootYawL = 10f, LegR = new Vector3(0.22f, 0.105f, -0.2f),
                        FootYawR = 40f,
                    }),
                    K(0.52f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var parry = new AttackMove
            {
                Name = "Parry", Limb = StrikeLimb.HandL, Hit = 0.06f, Streak = new Vector2(0f, 0.1f), Length = 0.45f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.15f, -0.05f), HipsYaw = 38f, HipsPitch = 3f, TorsoYaw = 8f, TorsoPitch = 6f,
                        HeadYaw = -30f, HeadPitch = -6f, ArmL = new Vector3(-0.02f, 1.6f, 0.62f), TwistL = -45f, OpenL = 0.85f,
                        ArmR = new Vector3(0.12f, 1.72f, 0.18f), TwistR = 30f, OpenR = 0.6f, LegL = new Vector3(-0.1f, 0.105f, 0.4f),
                        FootYawL = 24f, LegR = new Vector3(0.26f, 0.105f, -0.3f), FootYawR = 72f,
                    }),
                    K(0.06f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.06f), RootYaw = 24f, HipsPos = new Vector3(0f, -0.17f, -0.06f), HipsYaw = 10f,
                        HipsPitch = 3f, TorsoYaw = 20f, TorsoPitch = -4f, HeadYaw = -14f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.52f, 1.88f, 0.44f), TwistL = -85f, OpenL = 0.9f, ArmR = new Vector3(0.1f, 1.76f, 0.24f),
                        TwistR = 35f, OpenR = 0.2f, LegL = new Vector3(-0.1f, 0.105f, 0.4f), FootYawL = 24f,
                        LegR = new Vector3(0.26f, 0.105f, -0.3f), FootYawR = 72f,
                    }),
                    K(0.22f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.06f), RootYaw = 24f, HipsPos = new Vector3(0f, -0.17f, -0.06f), HipsYaw = 10f,
                        HipsPitch = 3f, TorsoYaw = 22f, TorsoPitch = -4f, HeadYaw = -14f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.56f, 1.9f, 0.4f), TwistL = -85f, OpenL = 0.9f, ArmR = new Vector3(0.1f, 1.76f, 0.24f),
                        TwistR = 35f, OpenR = 0.2f, LegL = new Vector3(-0.1f, 0.105f, 0.4f), FootYawL = 24f,
                        LegR = new Vector3(0.26f, 0.105f, -0.3f), FootYawR = 72f,
                    }),
                    K(0.45f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var drink = new AttackMove
            {
                Name = "Drink", Limb = StrikeLimb.HandL, Hit = 0f, Streak = new Vector2(-1f, -1f), Length = 0.95f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.14f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 6f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 2f, HipsPitch = 3f, TorsoYaw = -8f,
                        TorsoPitch = 6f, HeadYaw = -10f, HeadPitch = 6f, ArmL = new Vector3(-0.26f, 1.04f, 0.04f), TwistL = -70f,
                        ElbowL = new Vector3(-0.6f, -0.5f, -0.3f), ArmR = new Vector3(0.16f, 1.5f, 0.24f), TwistR = 20f,
                        LegL = new Vector3(-0.17f, 0.105f, 0.2f), FootYawL = 10f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 30f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 3f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = -4f,
                        TorsoPitch = 2f, HeadYaw = -3f, HeadPitch = -8f, ArmL = new Vector3(-0.0711f, 1.779f, 0.262f), TwistL = 15f,
                        ElbowL = new Vector3(-0.6f, -0.25f, 0.6f), ArmR = new Vector3(0.2f, 1.4f, 0.2f), TwistR = 25f,
                        LegL = new Vector3(-0.17f, 0.105f, 0.2f), FootYawL = 10f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 30f,
                    }),
                    K(0.4f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.04f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = -4f, TorsoPitch = -2f,
                        HeadPitch = -30f, ArmL = new Vector3(-0.0725f, 1.9555f, 0.1367f), TwistL = 30f, WristL = -30f,
                        ElbowL = new Vector3(-0.8f, 0.35f, 0.3f), ArmR = new Vector3(0.26f, 1.18f, 0.02f), TwistR = 40f,
                        LegL = new Vector3(-0.17f, 0.105f, 0.2f), FootYawL = 10f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 30f,
                    }),
                    K(0.62f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.035f, -0.01f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = -4f, TorsoPitch = -5f,
                        HeadPitch = -36f, ArmL = new Vector3(-0.074f, 1.9723f, 0.0832f), TwistL = 30f, WristL = -30f,
                        ElbowL = new Vector3(-0.8f, 0.35f, 0.3f), ArmR = new Vector3(0.26f, 1.18f, 0.02f), TwistR = 40f,
                        LegL = new Vector3(-0.17f, 0.105f, 0.2f), FootYawL = 10f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 30f,
                    }),
                    K(0.74f, KeyEase.Snap, new AttackPose
                    {
                        RootYaw = 4f, HipsPos = new Vector3(0f, -0.07f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = -6f,
                        TorsoPitch = 10f, HeadYaw = -6f, HeadPitch = 6f, ArmL = new Vector3(-0.4f, 1.16f, 0.2f), TwistL = -40f,
                        OpenL = 0.7f, ArmR = new Vector3(0.18f, 1.42f, 0.22f), TwistR = 20f, LegL = new Vector3(-0.17f, 0.105f, 0.2f),
                        FootYawL = 10f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 30f,
                    }),
                    K(0.95f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var flourish = new AttackMove
            {
                Name = "Style flourish", Limb = StrikeLimb.HandR, Hit = 0f, Streak = new Vector2(-1f, -1f), Length = 0.45f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.1f, KeyEase.Snap, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.1f, 0f), HipsPitch = 4f, TorsoPitch = 10f, HeadPitch = 8f,
                        ArmL = new Vector3(-0.02f, 1.52f, 0.38f), TwistL = -80f, OpenL = 1f, ArmR = new Vector3(0.03f, 1.52f, 0.34f),
                        TwistR = 80f, LegL = new Vector3(-0.2f, 0.105f, 0.1f), FootYawL = 8f, LegR = new Vector3(0.22f, 0.105f, -0.1f),
                        FootYawR = 20f,
                    }),
                    K(0.24f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.115f, 0f), HipsPitch = 4f, TorsoPitch = 10f, HeadPitch = 12f,
                        ArmL = new Vector3(-0.02f, 1.52f, 0.38f), TwistL = -80f, OpenL = 1f, ArmR = new Vector3(0.03f, 1.52f, 0.34f),
                        TwistR = 80f, LegL = new Vector3(-0.2f, 0.105f, 0.1f), FootYawL = 8f, LegR = new Vector3(0.22f, 0.105f, -0.1f),
                        FootYawR = 20f,
                    }),
                    K(0.45f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };
            return new Dictionary<string, AttackMove>
            {
                ["sweep"] = sweep,
                ["swordSweep"] = swordSweep,
                ["spike"] = spike,
                ["swordSpike"] = swordSpike,
                ["barrage"] = barrage,
                ["barragePush"] = barragePush,
                ["parry"] = parry,
                ["drink"] = drink,
                ["flourish"] = flourish,
            };
        }
        // </tech keys>
    }

    /// <summary>
    /// Duel plane D5: the keyed steps of a duel (Blender actions Step.*, tools/attack_keys_blender.py). The sidestep on the
    /// ground (<c>side</c>) and in the air (<c>air</c>) play over the motor's own 1.8 m / 0.3 s travel: the feet push off in
    /// the first frames and land once the travel ends, so nothing skates. <c>walk</c> is the side-walk's lowered guard (a loop,
    /// upper body over the side shuffle). <c>turn</c> / <c>cross</c> are the quick turn (keyed as 90 degrees) and the
    /// crossover turn when the sides swap (180 degrees): RootYaw runs from the old facing to the new one, and the animator
    /// stretches it to the real angle. Keyed to the right; each <c>...L</c> is the same motion to the left from the same
    /// stance (the lead foot stays the lead foot). <see cref="AttackMove.Hit"/> = the length: they strike nothing.
    /// </summary>
    public static class StepPoses
    {
        public static AttackMove Get(string name) => name != null && Keyed.TryGetValue(name, out var m) ? m : null;

        private static readonly Dictionary<string, AttackMove> Keyed = BuildSteps();

        // <step keys> generated from the Blender actions Step.* (player.blend; tools/attack_keys_blender.py reads it back)
        private static Dictionary<string, AttackMove> BuildSteps()
        {
            AttackKey K(float t, KeyEase e, AttackPose p) => new() { T = t, Ease = e, Pose = p };

            var side = new AttackMove
            {
                Name = "Sidestep", Limb = StrikeLimb.HandR, Hit = 0.48f, Streak = new Vector2(-1f, -1f), Length = 0.48f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.02f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.1f, 0f, 0f), RootYaw = 12f, RootRoll = -2f, HipsPos = new Vector3(0f, -0.12f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 0.8f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.1159f, 1.4915f, 0.32f), TwistL = -20f, ArmR = new Vector3(0.0719f, 1.4249f, 0.2f),
                        TwistR = 20f, LegL = new Vector3(-0.3f, 0.105f, 0.22f), FootYawL = 14f,
                        LegR = new Vector3(0.13f, 0.16f, -0.21f), FootYawR = 32f, FootPitchR = 6f,
                    }),
                    K(0.05f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.1f, 0f, 0f), RootYaw = 12f, RootRoll = -6f, HipsPos = new Vector3(0f, -0.17f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 2.4f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0217f, 1.4001f, 0.34f), TwistL = -20f, ArmR = new Vector3(0.172f, 1.3295f, 0.25f),
                        TwistR = 20f, LegL = new Vector3(-0.42f, 0.19f, 0.22f), FootYawL = 14f, FootPitchL = 30f,
                        LegR = new Vector3(0.2f, 0.22f, -0.18f), FootYawR = 28f,
                    }),
                    K(0.12f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.08f, 0f, 0f), RootYaw = 12f, RootRoll = -5f, HipsPos = new Vector3(0f, -0.16f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 2f, HeadPitch = -6f,
                        ArmL = new Vector3(0.1319f, 1.4112f, 0.34f), TwistL = -20f, ArmR = new Vector3(0.3268f, 1.344f, 0.25f),
                        TwistR = 20f, LegL = new Vector3(-0.27f, 0.3f, 0.2f), FootYawL = 14f, FootPitchL = 20f,
                        LegR = new Vector3(0.48f, 0.22f, -0.17f), FootYawR = 28f,
                    }),
                    K(0.2f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.16f, 0f, 0f), RootYaw = 12f, RootRoll = -2f, HipsPos = new Vector3(0f, -0.15f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 0.8f, HeadPitch = -6f,
                        ArmL = new Vector3(0.1327f, 1.4219f, 0.34f), TwistL = -20f, ArmR = new Vector3(0.3309f, 1.3649f, 0.25f),
                        TwistR = 20f, LegL = new Vector3(-0.2f, 0.27f, 0.21f), FootYawL = 14f, FootPitchL = 12f,
                        LegR = new Vector3(0.5f, 0.19f, -0.19f), FootYawR = 30f,
                    }),
                    K(0.27f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.1f, 0f, 0f), RootYaw = 12f, RootRoll = 2f, HipsPos = new Vector3(0f, -0.15f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -0.8f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0326f, 1.4163f, 0.34f), TwistL = -20f, ArmR = new Vector3(0.169f, 1.3733f, 0.25f),
                        TwistR = 20f, LegL = new Vector3(-0.24f, 0.21f, 0.22f), FootYawL = 14f, FootPitchL = 8f,
                        LegR = new Vector3(0.31f, 0.17f, -0.21f), FootYawR = 32f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.02f, 0f, 0f), RootYaw = 12f, RootRoll = 4f, HipsPos = new Vector3(0f, -0.16f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -1.6f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.1651f, 1.4007f, 0.34f), TwistL = -20f, ArmR = new Vector3(0.0379f, 1.3648f, 0.25f),
                        TwistR = 20f, LegL = new Vector3(-0.28f, 0.18f, 0.22f), FootYawL = 14f, FootPitchL = 6f,
                        LegR = new Vector3(0.2f, 0.135f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.33f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.06f, 0f, 0f), RootYaw = 12f, RootRoll = 5f, HipsPos = new Vector3(0f, -0.21f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -2f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.1522f, 1.3572f, 0.33f), TwistL = -20f, ArmR = new Vector3(0.0514f, 1.3249f, 0.26f),
                        TwistR = 20f, LegL = new Vector3(-0.19f, 0.14f, 0.22f), FootYawL = 14f, FootPitchL = 3f,
                        LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.37f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.04f, 0f, 0f), RootYaw = 12f, RootRoll = 3f, HipsPos = new Vector3(0f, -0.18f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -1.2f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.1194f, 1.3937f, 0.33f), TwistL = -20f, ArmR = new Vector3(0.0829f, 1.3543f, 0.26f),
                        TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f,
                        LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.48f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var sideL = new AttackMove
            {
                Name = "Sidestep left", Limb = StrikeLimb.HandR, Hit = 0.48f, Streak = new Vector2(-1f, -1f), Length = 0.48f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.02f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.1f, 0f, 0f), RootYaw = 12f, RootRoll = 2f, HipsPos = new Vector3(0f, -0.12f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -0.8f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0219f, 1.4849f, 0.32f), TwistL = -20f, ArmR = new Vector3(0.1659f, 1.4315f, 0.2f),
                        TwistR = 20f, LegL = new Vector3(-0.09f, 0.16f, 0.23f), FootYawL = 16f, FootPitchL = 6f,
                        LegR = new Vector3(0.34f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.05f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.1f, 0f, 0f), RootYaw = 12f, RootRoll = 6f, HipsPos = new Vector3(0f, -0.17f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -2.4f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.122f, 1.3895f, 0.37f), TwistL = -20f, ArmR = new Vector3(0.0717f, 1.3401f, 0.22f),
                        TwistR = 20f, LegL = new Vector3(-0.16f, 0.22f, 0.26f), FootYawL = 20f,
                        LegR = new Vector3(0.46f, 0.19f, -0.22f), FootYawR = 34f, FootPitchR = 30f,
                    }),
                    K(0.12f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.08f, 0f, 0f), RootYaw = 12f, RootRoll = 5f, HipsPos = new Vector3(0f, -0.16f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -2f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.2768f, 1.404f, 0.37f), TwistL = -20f, ArmR = new Vector3(-0.0819f, 1.3512f, 0.22f),
                        TwistR = 20f, LegL = new Vector3(-0.44f, 0.22f, 0.27f), FootYawL = 20f,
                        LegR = new Vector3(0.31f, 0.3f, -0.24f), FootYawR = 34f, FootPitchR = 20f,
                    }),
                    K(0.2f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.16f, 0f, 0f), RootYaw = 12f, RootRoll = 2f, HipsPos = new Vector3(0f, -0.15f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -0.8f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.2809f, 1.4249f, 0.37f), TwistL = -20f, ArmR = new Vector3(-0.0827f, 1.3619f, 0.22f),
                        TwistR = 20f, LegL = new Vector3(-0.46f, 0.19f, 0.25f), FootYawL = 18f,
                        LegR = new Vector3(0.24f, 0.27f, -0.23f), FootYawR = 34f, FootPitchR = 12f,
                    }),
                    K(0.27f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.1f, 0f, 0f), RootYaw = 12f, RootRoll = -2f, HipsPos = new Vector3(0f, -0.15f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 0.8f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.119f, 1.4333f, 0.37f), TwistL = -20f, ArmR = new Vector3(0.0826f, 1.3563f, 0.22f),
                        TwistR = 20f, LegL = new Vector3(-0.27f, 0.17f, 0.23f), FootYawL = 16f,
                        LegR = new Vector3(0.28f, 0.21f, -0.22f), FootYawR = 34f, FootPitchR = 8f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.02f, 0f, 0f), RootYaw = 12f, RootRoll = -4f, HipsPos = new Vector3(0f, -0.16f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 1.6f, HeadPitch = -6f,
                        ArmL = new Vector3(0.0121f, 1.4248f, 0.37f), TwistL = -20f, ArmR = new Vector3(0.2151f, 1.3407f, 0.22f),
                        TwistR = 20f, LegL = new Vector3(-0.16f, 0.135f, 0.22f), FootYawL = 14f,
                        LegR = new Vector3(0.32f, 0.18f, -0.22f), FootYawR = 34f, FootPitchR = 6f,
                    }),
                    K(0.33f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.06f, 0f, 0f), RootYaw = 12f, RootRoll = -5f, HipsPos = new Vector3(0f, -0.21f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 2f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0014f, 1.3849f, 0.38f), TwistL = -20f, ArmR = new Vector3(0.2022f, 1.2972f, 0.21f),
                        TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f,
                        LegR = new Vector3(0.23f, 0.14f, -0.22f), FootYawR = 34f, FootPitchR = 3f,
                    }),
                    K(0.37f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.04f, 0f, 0f), RootYaw = 12f, RootRoll = -3f, HipsPos = new Vector3(0f, -0.18f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 1.2f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0329f, 1.4143f, 0.38f), TwistL = -20f, ArmR = new Vector3(0.1694f, 1.3337f, 0.21f),
                        TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f,
                        LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.48f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var air = new AttackMove
            {
                Name = "Air sidestep", Limb = StrikeLimb.HandR, Hit = 0.46f, Streak = new Vector2(-1f, -1f), Length = 0.46f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.04f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.57f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.51f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.15f, 0.24f, 0.1f), FootYawL = 8f,
                        FootPitchL = 25f, LegR = new Vector3(0.17f, 0.21f, -0.14f), FootYawR = 20f, FootPitchR = 25f,
                    }),
                    K(0.04f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.19f, 0f, 0f), RootYaw = 12f, RootRoll = -10f, HipsPos = new Vector3(0f, -0.08f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 3f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0066f, 1.481f, 0.34f), TwistL = -20f, ArmR = new Vector3(0.1817f, 1.397f, 0.25f),
                        TwistR = 20f, LegL = new Vector3(-0.34f, 0.4f, 0.14f), FootYawL = 8f, FootPitchL = 30f,
                        LegR = new Vector3(0.06f, 0.3f, -0.12f), FootYawR = 20f, FootPitchR = 20f,
                    }),
                    K(0.12f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.03f, 0f, 0f), RootYaw = 12f, RootRoll = -8f, HipsPos = new Vector3(0f, -0.1f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 2.4f, HeadPitch = -6f,
                        ArmL = new Vector3(0.1609f, 1.4664f, 0.34f), TwistL = -20f, ArmR = new Vector3(0.352f, 1.3891f, 0.25f),
                        TwistR = 20f, LegL = new Vector3(-0.27f, 0.42f, 0.12f), FootYawL = 8f, FootPitchL = 30f,
                        LegR = new Vector3(0.33f, 0.3f, -0.12f), FootYawR = 20f, FootPitchR = 15f,
                    }),
                    K(0.22f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.18f, 0f, 0f), RootYaw = 12f, RootRoll = -2f, HipsPos = new Vector3(0f, -0.08f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 0.6f, HeadPitch = -6f,
                        ArmL = new Vector3(0.1527f, 1.4919f, 0.34f), TwistL = -20f, ArmR = new Vector3(0.3509f, 1.4349f, 0.25f),
                        TwistR = 20f, LegL = new Vector3(-0.17f, 0.36f, 0.1f), FootYawL = 8f, FootPitchL = 28f,
                        LegR = new Vector3(0.48f, 0.26f, -0.14f), FootYawR = 20f, FootPitchR = 18f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.04f, 0f, 0f), RootYaw = 12f, RootRoll = 6f, HipsPos = new Vector3(0f, -0.1f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -1.8f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.1974f, 1.4534f, 0.34f), TwistL = -20f, ArmR = new Vector3(0.0067f, 1.4245f, 0.25f),
                        TwistR = 20f, LegL = new Vector3(-0.18f, 0.3f, 0.1f), FootYawL = 8f, FootPitchL = 25f,
                        LegR = new Vector3(0.26f, 0.22f, -0.14f), FootYawR = 20f, FootPitchR = 22f,
                    }),
                    K(0.36f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.06f, 0f, 0f), RootYaw = 12f, RootRoll = 4f, HipsPos = new Vector3(0f, -0.07f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -1.2f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.1265f, 1.5107f, 0.33f), TwistL = -20f, ArmR = new Vector3(0.0765f, 1.4748f, 0.25f),
                        TwistR = 20f, LegL = new Vector3(-0.14f, 0.26f, 0.1f), FootYawL = 8f, FootPitchL = 25f,
                        LegR = new Vector3(0.2f, 0.21f, -0.14f), FootYawR = 20f, FootPitchR = 25f,
                    }),
                    K(0.46f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.04f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.57f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.51f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.15f, 0.24f, 0.1f), FootYawL = 8f,
                        FootPitchL = 25f, LegR = new Vector3(0.17f, 0.21f, -0.14f), FootYawR = 20f, FootPitchR = 25f,
                    }),
                },
            };

            var airL = new AttackMove
            {
                Name = "Air sidestep left", Limb = StrikeLimb.HandR, Hit = 0.46f, Streak = new Vector2(-1f, -1f), Length = 0.46f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.04f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.57f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.51f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.13f, 0.21f, 0.3f), FootYawL = 28f,
                        FootPitchL = 25f, LegR = new Vector3(0.19f, 0.24f, -0.34f), FootYawR = 40f, FootPitchR = 25f,
                    }),
                    K(0.04f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0.19f, 0f, 0f), RootYaw = 12f, RootRoll = 10f, HipsPos = new Vector3(0f, -0.08f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -3f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.1317f, 1.457f, 0.37f), TwistL = -20f, ArmR = new Vector3(0.0566f, 1.421f, 0.22f),
                        TwistR = 20f, LegL = new Vector3(-0.02f, 0.3f, 0.32f), FootYawL = 28f, FootPitchL = 20f,
                        LegR = new Vector3(0.38f, 0.4f, -0.3f), FootYawR = 40f, FootPitchR = 30f,
                    }),
                    K(0.12f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.03f, 0f, 0f), RootYaw = 12f, RootRoll = 8f, HipsPos = new Vector3(0f, -0.1f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -2.4f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.302f, 1.4491f, 0.37f), TwistL = -20f, ArmR = new Vector3(-0.1109f, 1.4064f, 0.22f),
                        TwistR = 20f, LegL = new Vector3(-0.29f, 0.3f, 0.32f), FootYawL = 28f, FootPitchL = 15f,
                        LegR = new Vector3(0.31f, 0.42f, -0.32f), FootYawR = 40f, FootPitchR = 30f,
                    }),
                    K(0.22f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.18f, 0f, 0f), RootYaw = 12f, RootRoll = 2f, HipsPos = new Vector3(0f, -0.08f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = -0.6f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.3009f, 1.4949f, 0.37f), TwistL = -20f, ArmR = new Vector3(-0.1027f, 1.4319f, 0.22f),
                        TwistR = 20f, LegL = new Vector3(-0.44f, 0.26f, 0.3f), FootYawL = 28f, FootPitchL = 18f,
                        LegR = new Vector3(0.21f, 0.36f, -0.34f), FootYawR = 40f, FootPitchR = 28f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.04f, 0f, 0f), RootYaw = 12f, RootRoll = -6f, HipsPos = new Vector3(0f, -0.1f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 1.8f, HeadPitch = -6f,
                        ArmL = new Vector3(0.0433f, 1.4845f, 0.37f), TwistL = -20f, ArmR = new Vector3(0.2474f, 1.3934f, 0.22f),
                        TwistR = 20f, LegL = new Vector3(-0.22f, 0.22f, 0.3f), FootYawL = 28f, FootPitchL = 22f,
                        LegR = new Vector3(0.22f, 0.3f, -0.34f), FootYawR = 40f, FootPitchR = 25f,
                    }),
                    K(0.36f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(-0.06f, 0f, 0f), RootYaw = 12f, RootRoll = -4f, HipsPos = new Vector3(0f, -0.07f, 0f),
                        HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f, TorsoPitch = 6f, TorsoRoll = 1.2f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0265f, 1.5348f, 0.37f), TwistL = -20f, ArmR = new Vector3(0.1765f, 1.4507f, 0.21f),
                        TwistR = 20f, LegL = new Vector3(-0.16f, 0.21f, 0.3f), FootYawL = 28f, FootPitchL = 25f,
                        LegR = new Vector3(0.18f, 0.26f, -0.34f), FootYawR = 40f, FootPitchR = 25f,
                    }),
                    K(0.46f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.04f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.57f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.51f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.13f, 0.21f, 0.3f), FootYawL = 28f,
                        FootPitchL = 25f, LegR = new Vector3(0.19f, 0.24f, -0.34f), FootYawR = 40f, FootPitchR = 25f,
                    }),
                },
            };

            var walk = new AttackMove
            {
                Name = "Side-walk guard", Limb = StrikeLimb.HandR, Hit = 0.6f, Streak = new Vector2(-1f, -1f), Length = 0.6f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -10f, ArmL = new Vector3(-0.1f, 1.31f, 0.31f), TwistL = -10f, OpenL = 0.3f,
                        ArmR = new Vector3(0.15f, 1.25f, 0.21f), TwistR = 10f, OpenR = 0.3f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 6f,
                        TorsoPitch = 8f, TorsoRoll = 2f, HeadPitch = -9f, ArmL = new Vector3(-0.1f, 1.33f, 0.32f), TwistL = -10f,
                        OpenL = 0.3f, ArmR = new Vector3(0.15f, 1.235f, 0.2f), TwistR = 10f, OpenR = 0.3f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                        FootYawR = 34f,
                    }),
                    K(0.6f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -10f, ArmL = new Vector3(-0.1f, 1.31f, 0.31f), TwistL = -10f, OpenL = 0.3f,
                        ArmR = new Vector3(0.15f, 1.25f, 0.21f), TwistR = 10f, OpenR = 0.3f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var turn = new AttackMove
            {
                Name = "Quick turn", Limb = StrikeLimb.HandR, Hit = 0.3f, Streak = new Vector2(-1f, -1f), Length = 0.3f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = -78f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadYaw = -90f, HeadPitch = -6f, ArmL = new Vector3(-0.32f, 1.55f, -0.07f), TwistL = -20f,
                        ArmR = new Vector3(-0.2f, 1.49f, 0.12f), TwistR = 20f, LegL = new Vector3(-0.22f, 0.105f, -0.18f),
                        FootYawL = -76f, LegR = new Vector3(0.22f, 0.105f, 0.22f), FootYawR = -56f,
                    }),
                    K(0.04f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = -74f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 16f,
                        TorsoPitch = 6f, HeadYaw = -56f, HeadPitch = -6f, ArmL = new Vector3(-0.3241f, 1.51f, -0.0475f), TwistL = -20f,
                        ArmR = new Vector3(-0.1911f, 1.45f, 0.1337f), TwistR = 20f, LegL = new Vector3(-0.22f, 0.105f, -0.18f),
                        FootYawL = -76f, LegR = new Vector3(0.22f, 0.105f, 0.22f), FootYawR = -56f,
                    }),
                    K(0.07f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = -60f, HipsPos = new Vector3(0f, -0.09f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 18f,
                        TorsoPitch = 6f, HeadYaw = -37f, HeadPitch = -6f, ArmL = new Vector3(-0.3481f, 1.48f, 0.029f), TwistL = -20f,
                        ArmR = new Vector3(-0.2007f, 1.43f, 0.1914f), TwistR = 20f, LegL = new Vector3(-0.22f, 0.15f, -0.18f),
                        FootYawL = -76f, LegR = new Vector3(0.22f, 0.15f, 0.22f), FootYawR = -56f,
                    }),
                    K(0.13f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.08f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 8f, TorsoPitch = 6f,
                        HeadYaw = -2f, HeadPitch = -6f, ArmL = new Vector3(-0.1489f, 1.49f, 0.3159f), TwistL = -20f,
                        ArmR = new Vector3(0.0654f, 1.44f, 0.2695f), TwistR = 20f, LegL = new Vector3(-0.202f, 0.15f, 0.2f),
                        FootYawL = 8f, LegR = new Vector3(0.2418f, 0.15f, -0.1958f), FootYawR = 28f,
                    }),
                    K(0.16f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 10f, HipsPos = new Vector3(0f, -0.09f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4.8f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.0918f, 1.48f, 0.337f), TwistL = -20f,
                        ArmR = new Vector3(0.1112f, 1.43f, 0.254f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.14f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.14f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.19f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.13f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.08f, 1.44f, 0.34f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.39f, 0.25f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var turnL = new AttackMove
            {
                Name = "Quick turn left", Limb = StrikeLimb.HandR, Hit = 0.3f, Streak = new Vector2(-1f, -1f), Length = 0.3f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 102f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadYaw = 90f, HeadPitch = -6f, ArmL = new Vector3(0.32f, 1.55f, 0.07f), TwistL = -20f,
                        ArmR = new Vector3(0.2f, 1.49f, -0.12f), TwistR = 20f, LegL = new Vector3(0.22f, 0.105f, 0.18f),
                        FootYawL = 104f, LegR = new Vector3(-0.22f, 0.105f, -0.22f), FootYawR = 124f,
                    }),
                    K(0.04f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 98f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = -8f,
                        TorsoPitch = 6f, HeadYaw = 56f, HeadPitch = -6f, ArmL = new Vector3(0.3143f, 1.51f, 0.0922f), TwistL = -20f,
                        ArmR = new Vector3(0.2079f, 1.45f, -0.1058f), TwistR = 20f, LegL = new Vector3(0.22f, 0.105f, 0.18f),
                        FootYawL = 104f, LegR = new Vector3(-0.22f, 0.105f, -0.22f), FootYawR = 124f,
                    }),
                    K(0.07f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 84f, HipsPos = new Vector3(0f, -0.09f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = -10f,
                        TorsoPitch = 6f, HeadYaw = 37f, HeadPitch = -6f, ArmL = new Vector3(0.2986f, 1.48f, 0.1812f), TwistL = -20f,
                        ArmR = new Vector3(0.2748f, 1.43f, -0.0369f), TwistR = 20f, LegL = new Vector3(0.22f, 0.15f, 0.18f),
                        FootYawL = 104f, LegR = new Vector3(-0.22f, 0.15f, -0.22f), FootYawR = 124f,
                    }),
                    K(0.13f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 24f, HipsPos = new Vector3(0f, -0.08f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoPitch = 6f,
                        HeadYaw = 2f, HeadPitch = -6f, ArmL = new Vector3(-0.0076f, 1.49f, 0.3492f), TwistL = -20f,
                        ArmR = new Vector3(0.1694f, 1.44f, 0.2196f), TwistR = 20f, LegL = new Vector3(-0.156f, 0.15f, 0.2376f),
                        FootYawL = 20f, LegR = new Vector3(0.1958f, 0.15f, -0.2418f), FootYawR = 40f,
                    }),
                    K(0.16f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 14f, HipsPos = new Vector3(0f, -0.09f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 3.2f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.0681f, 1.48f, 0.3426f), TwistL = -20f,
                        ArmR = new Vector3(0.1287f, 1.43f, 0.2457f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.14f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.14f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.19f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.13f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.08f, 1.44f, 0.34f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.39f, 0.25f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var cross = new AttackMove
            {
                Name = "Crossover turn", Limb = StrikeLimb.HandR, Hit = 0.38f, Streak = new Vector2(-1f, -1f), Length = 0.38f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = -168f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadYaw = -180f, HeadPitch = -6f, ArmL = new Vector3(0.07f, 1.55f, -0.32f), TwistL = -20f,
                        ArmR = new Vector3(-0.12f, 1.49f, -0.2f), TwistR = 20f, LegL = new Vector3(0.18f, 0.105f, -0.22f),
                        FootYawL = -166f, LegR = new Vector3(-0.22f, 0.105f, 0.22f), FootYawR = -146f,
                    }),
                    K(0.05f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = -163f, HipsPos = new Vector3(0f, -0.13f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 18f,
                        TorsoPitch = 6f, HeadYaw = -140f, HeadPitch = -6f, ArmL = new Vector3(0.0418f, 1.48f, -0.3249f), TwistL = -20f,
                        ArmR = new Vector3(-0.137f, 1.42f, -0.1888f), TwistR = 20f, LegL = new Vector3(0.18f, 0.105f, -0.22f),
                        FootYawL = -166f, LegR = new Vector3(-0.22f, 0.105f, 0.22f), FootYawR = -146f,
                    }),
                    K(0.08f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.02f, 0f), RootYaw = -153f, HipsPos = new Vector3(0f, -0.09f, 0f), HipsYaw = 6f,
                        HipsPitch = 3f, TorsoYaw = 22f, TorsoPitch = 6f, HeadYaw = -120f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0107f, 1.5f, -0.3491f), TwistL = -20f, ArmR = new Vector3(-0.1806f, 1.45f, -0.2104f),
                        TwistR = 20f, LegL = new Vector3(0.18f, 0.17f, -0.22f), FootYawL = -166f,
                        LegR = new Vector3(-0.22f, 0.17f, 0.22f), FootYawR = -146f,
                    }),
                    K(0.14f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.06f, 0f), RootYaw = -88f, HipsPos = new Vector3(0f, -0.05f, 0f), HipsYaw = 6f,
                        HipsPitch = 3f, TorsoYaw = 20f, TorsoPitch = 6f, HeadYaw = -60f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.3209f, 1.58f, -0.1378f), TwistL = -20f, ArmR = new Vector3(-0.267f, 1.53f, 0.0748f),
                        TwistR = 20f, LegL = new Vector3(-0.077f, 0.27f, -0.2736f), FootYawL = -111f,
                        LegR = new Vector3(0.054f, 0.27f, 0.3064f), FootYawR = -91f,
                    }),
                    K(0.2f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.04f, 0f), RootYaw = -16f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f,
                        HipsPitch = 3f, TorsoYaw = 10f, TorsoPitch = 6f, HeadYaw = -13f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.2303f, 1.55f, 0.2626f), TwistL = -20f, ArmR = new Vector3(-0.0114f, 1.5f, 0.2771f),
                        TwistR = 20f, LegL = new Vector3(-0.2493f, 0.22f, 0.1366f), FootYawL = -8f,
                        LegR = new Vector3(0.2864f, 0.22f, -0.1216f), FootYawR = 12f,
                    }),
                    K(0.24f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 8f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 5.6f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.1035f, 1.47f, 0.3336f), TwistL = -20f,
                        ArmR = new Vector3(0.1023f, 1.42f, 0.2578f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.14f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.14f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.27f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.16f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.08f, 1.41f, 0.34f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.36f, 0.25f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.38f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };

            var crossL = new AttackMove
            {
                Name = "Crossover turn left", Limb = StrikeLimb.HandR, Hit = 0.38f, Streak = new Vector2(-1f, -1f), Length = 0.38f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 192f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadYaw = 180f, HeadPitch = -6f, ArmL = new Vector3(0.07f, 1.55f, -0.32f), TwistL = -20f,
                        ArmR = new Vector3(-0.12f, 1.49f, -0.2f), TwistR = 20f, LegL = new Vector3(0.18f, 0.105f, -0.22f),
                        FootYawL = 194f, LegR = new Vector3(-0.22f, 0.105f, 0.22f), FootYawR = 214f,
                    }),
                    K(0.05f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 187f, HipsPos = new Vector3(0f, -0.13f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = -10f,
                        TorsoPitch = 6f, HeadYaw = 140f, HeadPitch = -6f, ArmL = new Vector3(0.0976f, 1.48f, -0.3127f), TwistL = -20f,
                        ArmR = new Vector3(-0.1021f, 1.42f, -0.2097f), TwistR = 20f, LegL = new Vector3(0.18f, 0.105f, -0.22f),
                        FootYawL = 194f, LegR = new Vector3(-0.22f, 0.105f, 0.22f), FootYawR = 214f,
                    }),
                    K(0.08f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.02f, 0f), RootYaw = 177f, HipsPos = new Vector3(0f, -0.09f, 0f), HipsYaw = 6f,
                        HipsPitch = 3f, TorsoYaw = -14f, TorsoPitch = 6f, HeadYaw = 120f, HeadPitch = -6f,
                        ArmL = new Vector3(0.1653f, 1.5f, -0.3077f), TwistL = -20f, ArmR = new Vector3(-0.0512f, 1.45f, -0.2725f),
                        TwistR = 20f, LegL = new Vector3(0.18f, 0.17f, -0.22f), FootYawL = 194f,
                        LegR = new Vector3(-0.22f, 0.17f, 0.22f), FootYawR = 214f,
                    }),
                    K(0.14f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.06f, 0f), RootYaw = 112f, HipsPos = new Vector3(0f, -0.05f, 0f), HipsYaw = 6f,
                        HipsPitch = 3f, TorsoYaw = -12f, TorsoPitch = 6f, HeadYaw = 60f, HeadPitch = -6f,
                        ArmL = new Vector3(0.3487f, 1.58f, 0.0197f), TwistL = -20f, ArmR = new Vector3(0.2254f, 1.53f, -0.1616f),
                        TwistR = 20f, LegL = new Vector3(0.2835f, 0.27f, 0.0213f), FootYawL = 139f,
                        LegR = new Vector3(-0.3064f, 0.27f, -0.054f), FootYawR = 159f,
                    }),
                    K(0.2f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0.04f, 0f), RootYaw = 40f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f,
                        HipsPitch = 3f, TorsoYaw = -2f, TorsoPitch = 6f, HeadYaw = 13f, HeadPitch = -6f,
                        ArmL = new Vector3(0.089f, 1.55f, 0.3378f), TwistL = -20f, ArmR = new Vector3(0.2233f, 1.5f, 0.1644f),
                        TwistR = 20f, LegL = new Vector3(-0.0845f, 0.22f, 0.2714f), FootYawL = 36f,
                        LegR = new Vector3(0.1216f, 0.22f, -0.2864f), FootYawR = 56f,
                    }),
                    K(0.24f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 2.4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.0561f, 1.47f, 0.3448f), TwistL = -20f,
                        ArmR = new Vector3(0.1371f, 1.42f, 0.241f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.14f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.14f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.27f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.16f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.08f, 1.41f, 0.34f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.36f, 0.25f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                    K(0.38f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }),
                },
            };
            return new Dictionary<string, AttackMove>
            {
                ["side"] = side,
                ["sideL"] = sideL,
                ["air"] = air,
                ["airL"] = airL,
                ["walk"] = walk,
                ["turn"] = turn,
                ["turnL"] = turnL,
                ["cross"] = cross,
                ["crossL"] = crossL,
            };
        }
        // </step keys>
    }

    /// <summary>
    /// The basic-attack movesets. Built so fighters can later equip one from an inventory: everything that plays a basic
    /// attack asks for a set by id (<see cref="Get"/>), and adding a set is adding an entry to <see cref="All"/>. Today there are
    /// two: <see cref="Rush"/>, the default for every fighter, and <see cref="Sword"/>, played while the sword is drawn.
    /// </summary>
    public static class BasicMovesets
    {
        public const string DefaultId = "rush";
        /// <summary>The sword stance's set (<c>PlayerCombat</c> switches a fighter's animator to it while the sword is drawn).</summary>
        public const string SwordId = "sword";

        /// <summary>
        /// "Rush", from the owner's reference clip (a straight-punch rush): left straight, right straight, left body blow,
        /// right power straight (finisher). Numbers = the Attack Bench (the owner dropped the kick finisher). The left straight and
        /// the power straight go to the face (chin height, owner 2026-11-20: "have some of those hits aim for the head"), the
        /// right straight to the chest and the body blow to the gut, so the hit reactions differ along the combo.
        /// </summary>
        public static readonly BasicMoveset Rush = BuildRush();

        /// <summary>The sword stance: slashes, a thrust, the sword skills' pre-motion and strikes (<see cref="BuildSword"/>).</summary>
        public static readonly BasicMoveset Sword = BuildSword(Rush);

        public static readonly IReadOnlyList<BasicMoveset> All = new[] { Rush, Sword };

        private static readonly Dictionary<string, BasicMoveset> ById = BuildIndex();

        public static BasicMoveset Get(string id) => id != null && ById.TryGetValue(id, out var s) ? s : Rush;

        private static Dictionary<string, BasicMoveset> BuildIndex()
        {
            var d = new Dictionary<string, BasicMoveset>();
            foreach (var s in All) d[s.Id] = s;
            return d;
        }

        private static BasicMoveset BuildRush()
        {
            var guard = new AttackPose
            {
                RootYaw = 12f,
                HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f,
                TorsoYaw = 4f, TorsoPitch = 6f,
                HeadPitch = -6f,
                ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                ArmR = new Vector3(0.12f, 1.49f, 0.20f), TwistR = 20f,
                LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f,
                LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
            };
            AttackPose P(Action<AttackPose> edit = null) { var p = guard.Clone(); edit?.Invoke(p); return p; }
            AttackKey K(float t, KeyEase e, AttackPose p) => new() { T = t, Ease = e, Pose = p };

            var left = new AttackMove
            {
                Name = "Left straight", Zone = HitZone.CheekR, Limb = StrikeLimb.HandL, Hit = 0.07f, Streak = new Vector2(0.025f, 0.11f), Length = 0.28f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, P()),
                    K(0.03f, KeyEase.Smooth, P(p => { p.RootYaw = 14f; p.ArmL = new Vector3(-0.10f, 1.62f, 0.25f); })),
                    K(0.07f, KeyEase.Snap, P(p =>
                    {
                        p.RootYaw = 26f; p.RootPos = new Vector3(0f, 0f, 0.06f); p.HipsYaw = 6f; p.HipsPitch = 7f; p.TorsoYaw = 6f; p.TorsoPitch = 8f;
                        p.ArmL = new Vector3(-0.02f, 1.95f, 0.97f); p.TwistL = -60f; p.ArmR = new Vector3(0.14f, 1.46f, 0.12f); p.TwistR = 20f;
                        p.LegL = new Vector3(-0.18f, 0.105f, 0.30f);
                    })),
                    K(0.15f, KeyEase.Smooth, P(p =>
                    {
                        p.RootYaw = 25f; p.RootPos = new Vector3(0f, 0f, 0.06f); p.HipsYaw = 6f; p.HipsPitch = 7f; p.TorsoYaw = 6f; p.TorsoPitch = 8f;
                        p.ArmL = new Vector3(-0.03f, 1.94f, 0.91f); p.TwistL = -55f; p.ArmR = new Vector3(0.14f, 1.46f, 0.12f); p.TwistR = 20f;
                        p.LegL = new Vector3(-0.18f, 0.105f, 0.30f);
                    })),
                    K(0.28f, KeyEase.Smooth, P()),
                },
            };
            var right = new AttackMove
            {
                Name = "Right straight", Zone = HitZone.CheekL, Limb = StrikeLimb.HandR, Hit = 0.07f, Streak = new Vector2(0.025f, 0.11f), Length = 0.28f,
                KeyTimes = new[] { 0f, 0.03f, 0.07f, 0.15f, 0.28f },
                Baked = new[]
                {
                    new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }, // 0.000 s
                    new AttackPose
                    {
                        RootYaw = 10.826f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.1376f, 1.4724f, 0.1531f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }, // 0.017 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.0282f), RootYaw = 0.828f, HipsPos = new Vector3(0f, -0.06f, 0f),
                        HipsYaw = 1.061f, HipsPitch = 4.411f, TorsoYaw = -0.939f, TorsoPitch = 9.175f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0912f, 1.5218f, 0.2565f), TwistL = -20f, ArmR = new Vector3(0.1077f, 1.4953f, 0.4304f),
                        TwistR = 34.111f, LegL = new Vector3(-0.18f, 0.105f, 0.2412f), FootYawL = 14f,
                        LegR = new Vector3(0.2129f, 0.105f, -0.1918f), FootYawR = 23.77f, FootPitchR = 7.055f,
                    }, // 0.033 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.0775f), RootYaw = -15.187f, HipsPos = new Vector3(0f, -0.06f, 0f),
                        HipsYaw = -7.562f, HipsPitch = 6.875f, TorsoYaw = -9.562f, TorsoPitch = 14.719f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.1281f, 1.4725f, 0.1456f), TwistL = -20f, ArmR = new Vector3(0.0337f, 1.5569f, 0.9725f),
                        TwistR = 58.75f, LegL = new Vector3(-0.18f, 0.105f, 0.2781f), FootYawL = 14f,
                        LegR = new Vector3(0.2006f, 0.105f, -0.1425f), FootYawR = 5.906f, FootPitchR = 19.375f,
                    }, // 0.050 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.08f), RootYaw = -16f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = -8f,
                        HipsPitch = 7f, TorsoYaw = -10f, TorsoPitch = 15f, HeadPitch = -6f, ArmL = new Vector3(-0.13f, 1.47f, 0.14f),
                        TwistL = -20f, ArmR = new Vector3(0.03f, 1.56f, 1f), TwistR = 60f, LegL = new Vector3(-0.18f, 0.105f, 0.28f),
                        FootYawL = 14f, LegR = new Vector3(0.2f, 0.105f, -0.14f), FootYawR = 5f, FootPitchR = 20f,
                    }, // 0.067 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.08f), RootYaw = -15.933f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = -8f,
                        HipsPitch = 7f, TorsoYaw = -10f, TorsoPitch = 15f, HeadPitch = -6f, ArmL = new Vector3(-0.13f, 1.47f, 0.14f),
                        TwistL = -20f, ArmR = new Vector3(0.0307f, 1.56f, 0.996f), TwistR = 59.665f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.28f), FootYawL = 14f, LegR = new Vector3(0.2f, 0.105f, -0.14f),
                        FootYawR = 5f, FootPitchR = 20f,
                    }, // 0.083 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.08f), RootYaw = -15.691f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = -8f,
                        HipsPitch = 7f, TorsoYaw = -10f, TorsoPitch = 15f, HeadPitch = -6f, ArmL = new Vector3(-0.13f, 1.47f, 0.14f),
                        TwistL = -20f, ArmR = new Vector3(0.0331f, 1.56f, 0.9815f), TwistR = 58.457f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.28f), FootYawL = 14f, LegR = new Vector3(0.2f, 0.105f, -0.14f),
                        FootYawR = 5f, FootPitchR = 20f,
                    }, // 0.100 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.08f), RootYaw = -15.371f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = -8f,
                        HipsPitch = 7f, TorsoYaw = -10f, TorsoPitch = 15f, HeadPitch = -6f, ArmL = new Vector3(-0.13f, 1.47f, 0.14f),
                        TwistL = -20f, ArmR = new Vector3(0.0363f, 1.56f, 0.9622f), TwistR = 56.853f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.28f), FootYawL = 14f, LegR = new Vector3(0.2f, 0.105f, -0.14f),
                        FootYawR = 5f, FootPitchR = 20f,
                    }, // 0.117 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.08f), RootYaw = -15.103f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = -8f,
                        HipsPitch = 7f, TorsoYaw = -10f, TorsoPitch = 15f, HeadPitch = -6f, ArmL = new Vector3(-0.13f, 1.47f, 0.14f),
                        TwistL = -20f, ArmR = new Vector3(0.039f, 1.56f, 0.9462f), TwistR = 55.517f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.28f), FootYawL = 14f, LegR = new Vector3(0.2f, 0.105f, -0.14f),
                        FootYawR = 5f, FootPitchR = 20f,
                    }, // 0.133 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.08f), RootYaw = -15f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = -8f,
                        HipsPitch = 7f, TorsoYaw = -10f, TorsoPitch = 15f, HeadPitch = -6f, ArmL = new Vector3(-0.13f, 1.47f, 0.14f),
                        TwistL = -20f, ArmR = new Vector3(0.04f, 1.56f, 0.94f), TwistR = 55f,
                        LegL = new Vector3(-0.18f, 0.105f, 0.28f), FootYawL = 14f, LegR = new Vector3(0.2f, 0.105f, -0.14f),
                        FootYawR = 5f, FootPitchR = 20f,
                    }, // 0.150 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.0768f), RootYaw = -13.92f, HipsPos = new Vector3(0f, -0.06f, 0f),
                        HipsYaw = -7.44f, HipsPitch = 6.84f, TorsoYaw = -9.44f, TorsoPitch = 14.64f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.1276f, 1.4732f, 0.1472f), TwistL = -20f, ArmR = new Vector3(0.0432f, 1.5572f, 0.9104f),
                        TwistR = 53.6f, LegL = new Vector3(-0.18f, 0.105f, 0.2776f), FootYawL = 14f,
                        LegR = new Vector3(0.2008f, 0.105f, -0.1432f), FootYawR = 6.16f, FootPitchR = 19.2f,
                    }, // 0.167 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.0677f), RootYaw = -10.852f, HipsPos = new Vector3(0f, -0.06f, 0f),
                        HipsYaw = -5.849f, HipsPitch = 6.385f, TorsoYaw = -7.849f, TorsoPitch = 13.617f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.1208f, 1.4823f, 0.1677f), TwistL = -20f, ArmR = new Vector3(0.0523f, 1.5492f, 0.8263f),
                        TwistR = 49.623f, LegL = new Vector3(-0.18f, 0.105f, 0.2708f), FootYawL = 14f,
                        LegR = new Vector3(0.2031f, 0.105f, -0.1523f), FootYawR = 9.455f, FootPitchR = 16.927f,
                    }, // 0.183 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.0542f), RootYaw = -6.287f, HipsPos = new Vector3(0f, -0.06f, 0f),
                        HipsYaw = -3.482f, HipsPitch = 5.709f, TorsoYaw = -5.482f, TorsoPitch = 12.096f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.1106f, 1.4958f, 0.1981f), TwistL = -20f, ArmR = new Vector3(0.0658f, 1.5374f, 0.7012f),
                        TwistR = 43.706f, LegL = new Vector3(-0.18f, 0.105f, 0.2606f), FootYawL = 14f,
                        LegR = new Vector3(0.2065f, 0.105f, -0.1658f), FootYawR = 14.358f, FootPitchR = 13.546f,
                    }, // 0.200 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.0384f), RootYaw = -0.956f, HipsPos = new Vector3(0f, -0.06f, 0f),
                        HipsYaw = -0.718f, HipsPitch = 4.919f, TorsoYaw = -2.718f, TorsoPitch = 10.319f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0988f, 1.5116f, 0.2336f), TwistL = -20f, ArmR = new Vector3(0.0816f, 1.5236f, 0.5551f),
                        TwistR = 36.795f, LegL = new Vector3(-0.18f, 0.105f, 0.2488f), FootYawL = 14f,
                        LegR = new Vector3(0.2104f, 0.105f, -0.1816f), FootYawR = 20.084f, FootPitchR = 9.597f,
                    }, // 0.217 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.0229f), RootYaw = 4.287f, HipsPos = new Vector3(0f, -0.06f, 0f),
                        HipsYaw = 2.001f, HipsPitch = 4.143f, TorsoYaw = 0.001f, TorsoPitch = 8.571f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0871f, 1.5271f, 0.2686f), TwistL = -20f, ArmR = new Vector3(0.0971f, 1.51f, 0.4114f),
                        TwistR = 29.998f, LegL = new Vector3(-0.18f, 0.105f, 0.2371f), FootYawL = 14f,
                        LegR = new Vector3(0.2143f, 0.105f, -0.1971f), FootYawR = 25.716f, FootPitchR = 5.713f,
                    }, // 0.233 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.0101f), RootYaw = 8.605f, HipsPos = new Vector3(0f, -0.06f, 0f),
                        HipsYaw = 4.24f, HipsPitch = 3.503f, TorsoYaw = 2.24f, TorsoPitch = 7.132f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0775f, 1.5399f, 0.2974f), TwistL = -20f, ArmR = new Vector3(0.1099f, 1.4988f, 0.2931f),
                        TwistR = 24.401f, LegL = new Vector3(-0.18f, 0.105f, 0.2275f), FootYawL = 14f,
                        LegR = new Vector3(0.2175f, 0.105f, -0.2099f), FootYawR = 30.353f, FootPitchR = 2.515f,
                    }, // 0.250 s
                    new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.0021f), RootYaw = 11.305f, HipsPos = new Vector3(0f, -0.06f, 0f),
                        HipsYaw = 5.64f, HipsPitch = 3.103f, TorsoYaw = 3.64f, TorsoPitch = 6.232f, HeadPitch = -6f,
                        ArmL = new Vector3(-0.0715f, 1.5479f, 0.3154f), TwistL = -20f, ArmR = new Vector3(0.1179f, 1.4918f, 0.219f),
                        TwistR = 20.901f, LegL = new Vector3(-0.18f, 0.105f, 0.2215f), FootYawL = 14f,
                        LegR = new Vector3(0.2195f, 0.105f, -0.2179f), FootYawR = 33.254f, FootPitchR = 0.515f,
                    }, // 0.267 s
                    new AttackPose
                    {
                        RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                        ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                        FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                    }, // 0.283 s
                },
            };
            var body = new AttackMove
            {
                Name = "Left body blow", Zone = HitZone.Stomach, Limb = StrikeLimb.HandL, Hit = 0.08f, Streak = new Vector2(0.03f, 0.12f), Length = 0.30f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, P()),
                    K(0.03f, KeyEase.Smooth, P(p => { p.HipsPos = new Vector3(0f, -0.10f, 0f); p.ArmL = new Vector3(-0.12f, 1.40f, 0.22f); })),
                    K(0.08f, KeyEase.Snap, P(p =>
                    {
                        p.RootYaw = 22f; p.RootPos = new Vector3(0f, 0f, 0.08f); p.HipsYaw = 6f; p.HipsPitch = 8f; p.HipsPos = new Vector3(0f, -0.15f, 0f);
                        p.TorsoYaw = 6f; p.TorsoPitch = 16f;
                        p.ArmL = new Vector3(-0.02f, 1.20f, 0.98f); p.TwistL = -60f; p.ArmR = new Vector3(0.12f, 1.50f, 0.16f); p.TwistR = 20f;
                        p.LegL = new Vector3(-0.18f, 0.105f, 0.34f);
                    })),
                    K(0.16f, KeyEase.Smooth, P(p =>
                    {
                        p.RootYaw = 21f; p.RootPos = new Vector3(0f, 0f, 0.08f); p.HipsYaw = 6f; p.HipsPitch = 8f; p.HipsPos = new Vector3(0f, -0.15f, 0f);
                        p.TorsoYaw = 6f; p.TorsoPitch = 16f;
                        p.ArmL = new Vector3(-0.03f, 1.21f, 0.92f); p.TwistL = -55f; p.ArmR = new Vector3(0.12f, 1.50f, 0.16f); p.TwistR = 20f;
                        p.LegL = new Vector3(-0.18f, 0.105f, 0.34f);
                    })),
                    K(0.30f, KeyEase.Smooth, P()),
                },
            };
            var power = new AttackMove
            {
                Name = "Right power straight", Zone = HitZone.Chin, Limb = StrikeLimb.HandR, Hit = 0.10f, Streak = new Vector2(0.04f, 0.14f), Length = 0.40f, Big = true,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, P()),
                    K(0.05f, KeyEase.Smooth, P(p => { p.RootYaw = 20f; p.HipsPos = new Vector3(0f, -0.09f, 0f); p.ArmR = new Vector3(0.17f, 1.52f, 0.08f); })),
                    K(0.10f, KeyEase.Snap, P(p =>
                    {
                        p.RootYaw = -22f; p.RootPos = new Vector3(0f, 0f, 0.16f); p.HipsYaw = -10f; p.HipsPitch = 9f; p.HipsPos = new Vector3(0f, -0.10f, 0f);
                        p.TorsoYaw = -12f; p.TorsoPitch = 10f;
                        p.ArmR = new Vector3(0.03f, 1.95f, 1.06f); p.TwistR = 60f; p.ArmL = new Vector3(-0.13f, 1.46f, 0.14f); p.TwistL = -20f;
                        p.LegR = new Vector3(0.20f, 0.105f, -0.06f); p.FootYawR = 5f; p.FootPitchR = 25f; p.LegL = new Vector3(-0.18f, 0.105f, 0.40f);
                    })),
                    K(0.24f, KeyEase.Smooth, P(p =>
                    {
                        p.RootYaw = -21f; p.RootPos = new Vector3(0f, 0f, 0.16f); p.HipsYaw = -10f; p.HipsPitch = 9f; p.HipsPos = new Vector3(0f, -0.10f, 0f);
                        p.TorsoYaw = -12f; p.TorsoPitch = 10f;
                        p.ArmR = new Vector3(0.04f, 1.94f, 1.00f); p.TwistR = 55f; p.ArmL = new Vector3(-0.13f, 1.46f, 0.14f); p.TwistL = -20f;
                        p.LegR = new Vector3(0.20f, 0.105f, -0.06f); p.FootYawR = 5f; p.FootPitchR = 25f; p.LegL = new Vector3(-0.18f, 0.105f, 0.40f);
                    })),
                    K(0.40f, KeyEase.Smooth, P()),
                },
            };
            // the charged heavy (2026-12-16, the owner's three references: a turned-away crouch, a straight lunge, an anime cheek hit).
            // Keyed on PlayerRig in Blender (actions Rush.windup / Rush.coiled / Rush.swing in ArtSource/Player/player.blend), exported
            // with tools/attack_keys_blender.py (export heavy) as baked 60 Hz curves.
            // Wind-up: the hips and chest turn away until the back faces the opponent, a deep hunched crouch, the right fist drawn back
            // past the hip with the elbow down, the head looking back over the shoulder at the target; the lead foot steps out.
            // Full charge coils deeper (lower, more turn, the fist further back). Release: the hips lead, the fist swings out round
            // the side, then (owner 2026-12-16: "the fist goes straight") from 0.11 s it is keyed every 0.01 s with the forearm
            // aimed at the cheek, the elbow rising from low behind it onto the shoulder->cheek line, and lands on the opponent's
            // left cheek at speed (0.22 s). Then the slow punch-out ("when it connects ... a slow punch out"): the fist keeps
            // pushing ~12 cm through the cheek over 0.36 s as the body leans in, before the two-step recovery into the guard.
            // The back foot drags forward with the lunge (heel up): that SLIDE in `quality swing` is deliberate.
            var coiled = new AttackPose
            {
                RootPos = new Vector3(0f, 0f, -0.1f), RootYaw = 70f, RootPitch = 8f, HipsPos = new Vector3(0f, -0.42f, -0.05f),
                HipsYaw = 14f, HipsPitch = 12f, TorsoYaw = 28f, TorsoPitch = 36f, TorsoRoll = -6f, HeadPitch = -6f,
                ArmL = new Vector3(-0.02f, 0.98f, 0.46f), TwistL = -15f, OpenL = 0.15f, ArmR = new Vector3(0.16f, 0.9f, -0.5f),
                TwistR = 35f, ElbowR = new Vector3(0.2f, -0.7f, -0.5f), LegL = new Vector3(-0.22f, 0.105f, 0.44f),
                FootYawL = 24f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 65f,
            };
            var heavy = new HeavyAttack
            {
                Name = "Charged punch", Limb = StrikeLimb.HandR, Coiled = coiled,
                WindUp = new AttackMove
                {
                    Name = "Charged punch wind-up", Limb = StrikeLimb.HandR, Hit = 0.28f, Streak = new Vector2(-1f, -1f), Length = 0.28f,
                    KeyTimes = new[] { 0f, 0.1f, 0.28f },
                    Baked = new[]
                    {
                        new AttackPose
                        {
                            RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                            TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                            ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                            FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                        }, // 0.000 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0018f), RootYaw = 13.298f, RootPitch = 0.367f,
                            HipsPos = new Vector3(0f, -0.0638f, -0.0009f), HipsYaw = 6.179f, HipsPitch = 3.231f, TorsoYaw = 4.449f,
                            TorsoPitch = 6.538f, TorsoRoll = -0.219f, HeadPitch = -5.852f, ArmL = new Vector3(-0.0737f, 1.5393f, 0.3237f),
                            TwistL = -20f, OpenL = 0.0055f, ArmR = new Vector3(0.1422f, 1.4721f, 0.1896f), TwistR = 20.548f,
                            ElbowR = new Vector3(0.0148f, -0.0519f, -0.0258f), LegL = new Vector3(-0.1818f, 0.1165f, 0.2255f),
                            FootYawL = 14.29f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34.725f,
                        }, // 0.017 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0066f), RootYaw = 16.774f, RootPitch = 1.309f,
                            HipsPos = new Vector3(0f, -0.0744f, -0.0033f), HipsYaw = 6.663f, HipsPitch = 3.851f, TorsoYaw = 5.658f,
                            TorsoPitch = 7.989f, TorsoRoll = -0.79f, HeadPitch = -5.481f, ArmL = new Vector3(-0.083f, 1.5101f, 0.3337f),
                            TwistL = -20f, OpenL = 0.0198f, ArmR = new Vector3(0.1978f, 1.4253f, 0.1612f), TwistR = 21.975f,
                            ElbowR = new Vector3(0.0519f, -0.1815f, -0.0914f), LegL = new Vector3(-0.1865f, 0.1452f, 0.2403f),
                            FootYawL = 15.062f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 36.675f,
                        }, // 0.033 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0137f), RootYaw = 21.807f, RootPitch = 2.583f,
                            HipsPos = new Vector3(0f, -0.0905f, -0.0068f), HipsYaw = 7.369f, HipsPitch = 4.749f, TorsoYaw = 7.423f,
                            TorsoPitch = 10.107f, TorsoRoll = -1.583f, HeadPitch = -5f, ArmL = new Vector3(-0.095f, 1.467f, 0.3481f),
                            TwistL = -20f, OpenL = 0.0396f, ArmR = new Vector3(0.27f, 1.3596f, 0.1189f), TwistR = 23.958f,
                            ElbowR = new Vector3(0.1f, -0.35f, -0.1792f), LegL = new Vector3(-0.1929f, 0.1825f, 0.2618f),
                            FootYawL = 16.167f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 39.513f,
                        }, // 0.050 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0222f), RootYaw = 27.771f, RootPitch = 3.951f,
                            HipsPos = new Vector3(0f, -0.111f, -0.0111f), HipsYaw = 8.215f, HipsPitch = 5.813f, TorsoYaw = 9.538f,
                            TorsoPitch = 12.646f, TorsoRoll = -2.469f, HeadPitch = -4.519f, ArmL = new Vector3(-0.107f, 1.4146f, 0.3652f),
                            TwistL = -20f, OpenL = 0.0617f, ArmR = new Vector3(0.3422f, 1.2851f, 0.0668f), TwistR = 26.173f,
                            ElbowR = new Vector3(0.1481f, -0.5185f, -0.2716f), LegL = new Vector3(-0.1998f, 0.2198f, 0.2873f),
                            FootYawL = 17.457f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 42.905f,
                        }, // 0.067 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0312f), RootYaw = 34.043f, RootPitch = 5.17f,
                            HipsPos = new Vector3(0f, -0.1345f, -0.0156f), HipsYaw = 9.119f, HipsPitch = 6.934f, TorsoYaw = 11.799f,
                            TorsoPitch = 15.358f, TorsoRoll = -3.318f, HeadPitch = -4.148f, ArmL = new Vector3(-0.1163f, 1.3574f, 0.3831f),
                            TwistL = -20f, OpenL = 0.0829f, ArmR = new Vector3(0.3978f, 1.2118f, 0.0092f), TwistR = 28.295f,
                            ElbowR = new Vector3(0.1852f, -0.6481f, -0.3511f), LegL = new Vector3(-0.2058f, 0.2485f, 0.3143f),
                            FootYawL = 18.784f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 46.512f,
                        }, // 0.083 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.04f), RootYaw = 40f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.16f, -0.02f), HipsYaw = 10f, HipsPitch = 8f, TorsoYaw = 14f, TorsoPitch = 18f,
                            TorsoRoll = -4f, HeadPitch = -4f, ArmL = new Vector3(-0.12f, 1.3f, 0.4f), TwistL = -20f, OpenL = 0.1f,
                            ArmR = new Vector3(0.42f, 1.15f, -0.05f), TwistR = 30f, ElbowR = new Vector3(0.2f, -0.7f, -0.4f),
                            LegL = new Vector3(-0.21f, 0.26f, 0.34f), FootYawL = 20f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                            FootYawR = 50f,
                        }, // 0.100 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0479f), RootYaw = 45.135f, RootPitch = 6.506f,
                            HipsPos = new Vector3(0f, -0.1862f, -0.0239f), HipsYaw = 10.789f, HipsPitch = 8.922f, TorsoYaw = 15.973f,
                            TorsoPitch = 20.368f, TorsoRoll = -4.506f, HeadPitch = -4.048f, ArmL = new Vector3(-0.1176f, 1.2461f, 0.4145f),
                            TwistL = -19.879f, OpenL = 0.1126f, ArmR = new Vector3(0.4147f, 1.102f, -0.1071f), TwistR = 31.264f,
                            ElbowR = new Vector3(0.2f, -0.7f, -0.4253f), LegL = new Vector3(-0.2125f, 0.2563f, 0.3624f),
                            FootYawL = 21.011f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 53.092f,
                        }, // 0.117 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0548f), RootYaw = 49.408f, RootPitch = 6.918f,
                            HipsPos = new Vector3(0f, -0.2125f, -0.0274f), HipsYaw = 11.478f, HipsPitch = 9.691f, TorsoYaw = 17.694f,
                            TorsoPitch = 22.433f, TorsoRoll = -4.918f, HeadPitch = -4.18f, ArmL = new Vector3(-0.111f, 1.1967f, 0.4264f),
                            TwistL = -19.549f, OpenL = 0.123f, ArmR = new Vector3(0.4002f, 1.0628f, -0.1611f), TwistR = 32.295f,
                            ElbowR = new Vector3(0.2f, -0.7f, -0.4459f), LegL = new Vector3(-0.2146f, 0.246f, 0.3812f), FootYawL = 21.836f,
                            LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 55.755f,
                        }, // 0.133 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0607f), RootYaw = 52.899f, RootPitch = 7.247f,
                            HipsPos = new Vector3(0f, -0.2384f, -0.0304f), HipsYaw = 12.071f, HipsPitch = 10.322f, TorsoYaw = 19.177f,
                            TorsoPitch = 24.213f, TorsoRoll = -5.247f, HeadPitch = -4.377f, ArmL = new Vector3(-0.1011f, 1.1519f, 0.4361f),
                            TwistL = -19.057f, OpenL = 0.1312f, ArmR = new Vector3(0.3785f, 1.0316f, -0.2114f), TwistR = 33.116f,
                            ElbowR = new Vector3(0.2f, -0.7f, -0.4623f), LegL = new Vector3(-0.2162f, 0.2308f, 0.3968f),
                            FootYawL = 22.493f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 58.017f,
                        }, // 0.150 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0657f), RootYaw = 55.684f, RootPitch = 7.501f,
                            HipsPos = new Vector3(0f, -0.2632f, -0.0329f), HipsYaw = 12.574f, HipsPitch = 10.829f, TorsoYaw = 20.434f,
                            TorsoPitch = 25.721f, TorsoRoll = -5.501f, HeadPitch = -4.62f, ArmL = new Vector3(-0.089f, 1.1119f, 0.4437f),
                            TwistL = -18.45f, OpenL = 0.1375f, ArmR = new Vector3(0.3518f, 1.0074f, -0.2575f), TwistR = 33.752f,
                            ElbowR = new Vector3(0.2f, -0.7f, -0.475f), LegL = new Vector3(-0.2175f, 0.212f, 0.4094f), FootYawL = 23.002f,
                            LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 59.906f,
                        }, // 0.167 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0699f), RootYaw = 57.843f, RootPitch = 7.69f,
                            HipsPos = new Vector3(0f, -0.2864f, -0.035f), HipsYaw = 12.991f, HipsPitch = 11.223f, TorsoYaw = 21.478f,
                            TorsoPitch = 26.974f, TorsoRoll = -5.69f, HeadPitch = -4.889f, ArmL = new Vector3(-0.0755f, 1.0769f, 0.4495f),
                            TwistL = -17.777f, OpenL = 0.1423f, ArmR = new Vector3(0.3222f, 0.9894f, -0.2989f), TwistR = 34.226f,
                            ElbowR = new Vector3(0.2f, -0.7f, -0.4845f), LegL = new Vector3(-0.2185f, 0.1911f, 0.4194f), FootYawL = 23.38f,
                            LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 61.449f,
                        }, // 0.183 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0733f), RootYaw = 59.452f, RootPitch = 7.824f,
                            HipsPos = new Vector3(0f, -0.3074f, -0.0366f), HipsYaw = 13.329f, HipsPitch = 11.519f, TorsoYaw = 22.323f,
                            TorsoPitch = 27.987f, TorsoRoll = -5.824f, HeadPitch = -5.166f, ArmL = new Vector3(-0.0617f, 1.047f, 0.4537f),
                            TwistL = -17.085f, OpenL = 0.1456f, ArmR = new Vector3(0.2917f, 0.9767f, -0.3351f), TwistR = 34.561f,
                            ElbowR = new Vector3(0.2f, -0.7f, -0.4912f), LegL = new Vector3(-0.2191f, 0.1696f, 0.427f), FootYawL = 23.649f,
                            LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 62.674f,
                        }, // 0.200 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0759f), RootYaw = 60.591f, RootPitch = 7.913f,
                            HipsPos = new Vector3(0f, -0.3257f, -0.038f), HipsYaw = 13.592f, HipsPitch = 11.731f, TorsoYaw = 22.98f,
                            TorsoPitch = 28.776f, TorsoRoll = -5.913f, HeadPitch = -5.431f, ArmL = new Vector3(-0.0484f, 1.0224f, 0.4567f),
                            TwistL = -16.421f, OpenL = 0.1478f, ArmR = new Vector3(0.2625f, 0.9683f, -0.3655f), TwistR = 34.782f,
                            ElbowR = new Vector3(0.2f, -0.7f, -0.4956f), LegL = new Vector3(-0.2196f, 0.1491f, 0.4326f),
                            FootYawL = 23.826f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 63.609f,
                        }, // 0.217 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0779f), RootYaw = 61.337f, RootPitch = 7.965f,
                            HipsPos = new Vector3(0f, -0.3406f, -0.0389f), HipsYaw = 13.785f, HipsPitch = 11.872f, TorsoYaw = 23.463f,
                            TorsoPitch = 29.356f, TorsoRoll = -5.965f, HeadPitch = -5.666f, ArmL = new Vector3(-0.0367f, 1.0032f, 0.4585f),
                            TwistL = -15.834f, OpenL = 0.1491f, ArmR = new Vector3(0.2367f, 0.9633f, -0.3898f), TwistR = 34.913f,
                            ElbowR = new Vector3(0.2f, -0.7f, -0.4983f), LegL = new Vector3(-0.2198f, 0.1309f, 0.4364f), FootYawL = 23.93f,
                            LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 64.281f,
                        }, // 0.233 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0791f), RootYaw = 61.768f, RootPitch = 7.991f,
                            HipsPos = new Vector3(0f, -0.3517f, -0.0396f), HipsYaw = 13.914f, HipsPitch = 11.954f, TorsoYaw = 23.785f,
                            TorsoPitch = 29.742f, TorsoRoll = -5.991f, HeadPitch = -5.852f, ArmL = new Vector3(-0.0274f, 0.9897f, 0.4595f),
                            TwistL = -15.37f, OpenL = 0.1498f, ArmR = new Vector3(0.2163f, 0.9609f, -0.4072f), TwistR = 34.977f,
                            ElbowR = new Vector3(0.2f, -0.7f, -0.4995f), LegL = new Vector3(-0.22f, 0.1165f, 0.4387f), FootYawL = 23.981f,
                            LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 64.718f,
                        }, // 0.250 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0798f), RootYaw = 61.963f, RootPitch = 7.999f,
                            HipsPos = new Vector3(0f, -0.3583f, -0.0399f), HipsYaw = 13.984f, HipsPitch = 11.992f, TorsoYaw = 23.959f,
                            TorsoPitch = 29.951f, TorsoRoll = -5.999f, HeadPitch = -5.969f, ArmL = new Vector3(-0.0216f, 0.9819f, 0.4599f),
                            TwistL = -15.078f, OpenL = 0.15f, ArmR = new Vector3(0.2034f, 0.9601f, -0.4174f), TwistR = 34.998f,
                            ElbowR = new Vector3(0.2f, -0.7f, -0.5f), LegL = new Vector3(-0.22f, 0.1074f, 0.4398f), FootYawL = 23.998f,
                            LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 64.947f,
                        }, // 0.267 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.08f), RootYaw = 62f, RootPitch = 8f,
                            HipsPos = new Vector3(0f, -0.36f, -0.04f), HipsYaw = 14f, HipsPitch = 12f, TorsoYaw = 24f, TorsoPitch = 30f,
                            TorsoRoll = -6f, HeadPitch = -6f, ArmL = new Vector3(-0.02f, 0.98f, 0.46f), TwistL = -15f, OpenL = 0.15f,
                            ArmR = new Vector3(0.2f, 0.96f, -0.42f), TwistR = 35f, ElbowR = new Vector3(0.2f, -0.7f, -0.5f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.44f), FootYawL = 24f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                            FootYawR = 65f,
                        }, // 0.283 s
                    },
                },
                Swing = new AttackMove
                {
                    Name = "Charged punch", Zone = HitZone.CheekL, Limb = StrikeLimb.HandR, Hit = 0.22f, Streak = new Vector2(0.08f, 0.30f), Length = 1.08f, Big = true,
                    KeyTimes = new[] { 0f, 0.05f, 0.11f, 0.12f, 0.13f, 0.14f, 0.15f, 0.16f, 0.17f, 0.18f, 0.19f, 0.2f, 0.21f, 0.22f, 0.4f, 0.58f, 0.72f, 0.86f, 0.98f, 1.08f },
                    Baked = new[]
                    {
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.08f), RootYaw = 62f, RootPitch = 8f,
                            HipsPos = new Vector3(0f, -0.36f, -0.04f), HipsYaw = 14f, HipsPitch = 12f, TorsoYaw = 24f, TorsoPitch = 30f,
                            TorsoRoll = -6f, HeadPitch = -6f, ArmL = new Vector3(-0.02f, 0.98f, 0.46f), TwistL = -15f, OpenL = 0.15f,
                            ArmR = new Vector3(0.2f, 0.96f, -0.42f), TwistR = 35f, ElbowR = new Vector3(0.2f, -0.7f, -0.5f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.44f), FootYawL = 24f, LegR = new Vector3(0.22f, 0.105f, -0.22f),
                            FootYawR = 65f,
                        }, // 0.000 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0592f), RootYaw = 59.082f, RootPitch = 8f,
                            HipsPos = new Vector3(0f, -0.3497f, -0.0369f), HipsYaw = 13.048f, HipsPitch = 11.481f, TorsoYaw = 23.287f,
                            TorsoPitch = 29.304f, TorsoRoll = -4.963f, HeadPitch = -6f, ArmL = new Vector3(-0.0322f, 0.9967f, 0.4607f),
                            TwistL = -16.296f, OpenL = 0.137f, ArmR = new Vector3(0.2778f, 0.9894f, -0.3815f), TwistR = 35.728f,
                            ElbowR = new Vector3(0.2022f, -0.713f, -0.4981f), LegL = new Vector3(-0.2174f, 0.1134f, 0.4523f),
                            FootYawL = 22.96f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 63.898f, FootPitchR = 0.63f,
                        }, // 0.017 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, -0.0118f), RootYaw = 52.164f, RootPitch = 8f,
                            HipsPos = new Vector3(0f, -0.3261f, -0.0293f), HipsYaw = 10.762f, HipsPitch = 10.519f, TorsoYaw = 21.684f,
                            TorsoPitch = 27.719f, TorsoRoll = -3.037f, HeadPitch = -6f, ArmL = new Vector3(-0.0621f, 1.0401f, 0.4659f),
                            TwistL = -18.704f, OpenL = 0.113f, ArmR = new Vector3(0.4222f, 1.0588f, -0.2763f), TwistR = 37.566f,
                            ElbowR = new Vector3(0.2156f, -0.737f, -0.4852f), LegL = new Vector3(-0.2126f, 0.134f, 0.4823f),
                            FootYawL = 20.587f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 61.241f, FootPitchR = 2.149f,
                        }, // 0.033 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.04f), RootYaw = 44f, RootPitch = 8f, HipsPos = new Vector3(0f, -0.3f, -0.02f),
                            HipsYaw = 8f, HipsPitch = 10f, TorsoYaw = 20f, TorsoPitch = 26f, TorsoRoll = -2f, HeadPitch = -6f,
                            ArmL = new Vector3(-0.1f, 1.1f, 0.48f), TwistL = -20f, OpenL = 0.1f, ArmR = new Vector3(0.5f, 1.14f, -0.12f),
                            TwistR = 40f, ElbowR = new Vector3(0.25f, -0.75f, -0.45f), LegL = new Vector3(-0.21f, 0.16f, 0.52f),
                            FootYawL = 18f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 58f, FootPitchR = 4f,
                        }, // 0.050 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.0791f), RootYaw = 36.767f, RootPitch = 8f,
                            HipsPos = new Vector3(0f, -0.2797f, -0.0114f), HipsYaw = 5.46f, HipsPitch = 10f, TorsoYaw = 18.789f,
                            TorsoPitch = 24.723f, TorsoRoll = -2f, HeadPitch = -6f, ArmL = new Vector3(-0.1375f, 1.1659f, 0.5067f),
                            TwistL = -20f, OpenL = 0.1f, ArmR = new Vector3(0.4819f, 1.2098f, 0.0697f), TwistR = 42.605f,
                            ElbowR = new Vector3(0.3111f, -0.7092f, -0.2103f), LegL = new Vector3(-0.21f, 0.1851f, 0.5574f),
                            FootYawL = 16.057f, LegR = new Vector3(0.22f, 0.105f, -0.2198f), FootYawR = 54.9f, FootPitchR = 5.78f,
                        }, // 0.067 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.1092f), RootYaw = 30.342f, RootPitch = 8f,
                            HipsPos = new Vector3(0f, -0.2642f, -0.0047f), HipsYaw = 3.212f, HipsPitch = 10f, TorsoYaw = 17.602f,
                            TorsoPitch = 23.746f, TorsoRoll = -2f, HeadPitch = -6f, ArmL = new Vector3(-0.1722f, 1.226f, 0.5422f),
                            TwistL = -20f, OpenL = 0.1f, ArmR = new Vector3(0.4407f, 1.265f, 0.2659f), TwistR = 45.324f,
                            ElbowR = new Vector3(0.3871f, -0.6239f, 0.2302f), LegL = new Vector3(-0.21f, 0.2054f, 0.5947f),
                            FootYawL = 14.568f, LegR = new Vector3(0.22f, 0.105f, -0.2183f), FootYawR = 51.679f, FootPitchR = 7.704f,
                        }, // 0.083 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.1388f), RootYaw = 24.027f, RootPitch = 8f,
                            HipsPos = new Vector3(0f, -0.2497f, -0.0007f), HipsYaw = 1.166f, HipsPitch = 10f, TorsoYaw = 15.737f,
                            TorsoPitch = 22.745f, TorsoRoll = -2f, HeadPitch = -6f, ArmL = new Vector3(-0.2034f, 1.2683f, 0.5796f),
                            TwistL = -20f, OpenL = 0.1f, ArmR = new Vector3(0.3963f, 1.307f, 0.4392f), TwistR = 48.192f,
                            ElbowR = new Vector3(0.4617f, -0.5496f, 0.6031f), LegL = new Vector3(-0.21f, 0.2178f, 0.6342f),
                            FootYawL = 13.08f, LegR = new Vector3(0.22f, 0.105f, -0.2142f), FootYawR = 47.826f, FootPitchR = 10.139f,
                        }, // 0.100 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.1766f), RootYaw = 17.137f, RootPitch = 7.979f,
                            HipsPos = new Vector3(0f, -0.2327f, 0f), HipsYaw = -0.762f, HipsPitch = 9.958f, TorsoYaw = 12.506f,
                            TorsoPitch = 21.406f, TorsoRoll = -1.947f, HeadPitch = -6.021f, ArmL = new Vector3(-0.2301f, 1.2834f, 0.612f),
                            TwistL = -20.053f, OpenL = 0.0995f, ArmR = new Vector3(0.3676f, 1.3384f, 0.5634f), TwistR = 51.245f,
                            ElbowR = new Vector3(0.52f, -0.5429f, 0.659f), LegL = new Vector3(-0.2101f, 0.2188f, 0.6783f),
                            FootYawL = 11.15f, LegR = new Vector3(0.2201f, 0.105f, -0.2062f), FootYawR = 42.846f, FootPitchR = 13.447f,
                        }, // 0.117 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.2253f), RootYaw = 9.536f, RootPitch = 7.768f,
                            HipsPos = new Vector3(0f, -0.2122f, 0f), HipsYaw = -2.596f, HipsPitch = 9.536f, TorsoYaw = 7.807f,
                            TorsoPitch = 19.638f, TorsoRoll = -1.421f, HeadPitch = -6.232f, ArmL = new Vector3(-0.2521f, 1.2902f, 0.636f),
                            TwistL = -20.579f, OpenL = 0.0942f, ArmR = new Vector3(0.3407f, 1.3783f, 0.6893f), TwistR = 54.458f,
                            ElbowR = new Vector3(0.5867f, -0.5275f, 0.6137f), LegL = new Vector3(-0.2112f, 0.2067f, 0.7266f),
                            FootYawL = 8.648f, LegR = new Vector3(0.2212f, 0.105f, -0.1936f), FootYawR = 36.731f, FootPitchR = 17.629f,
                        }, // 0.133 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.2802f), RootYaw = 1.803f, RootPitch = 7.399f,
                            HipsPos = new Vector3(0f, -0.1901f, 0f), HipsYaw = -4.27f, HipsPitch = 8.798f, TorsoYaw = 2.288f,
                            TorsoPitch = 17.649f, TorsoRoll = -0.497f, HeadPitch = -6.601f, ArmL = new Vector3(-0.2696f, 1.2948f, 0.6529f),
                            TwistL = -21.503f, OpenL = 0.085f, ArmR = new Vector3(0.3016f, 1.4365f, 0.8255f), TwistR = 57.739f,
                            ElbowR = new Vector3(0.6849f, -0.4611f, 0.5642f), LegL = new Vector3(-0.213f, 0.1854f, 0.7755f),
                            FootYawL = 5.859f, LegR = new Vector3(0.223f, 0.105f, -0.1779f), FootYawR = 30.113f, FootPitchR = 22.226f,
                        }, // 0.150 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.3361f), RootYaw = -5.436f, RootPitch = 6.955f,
                            HipsPos = new Vector3(0f, -0.1687f, 0f), HipsYaw = -5.716f, HipsPitch = 7.909f, TorsoYaw = -3.348f,
                            TorsoPitch = 15.666f, TorsoRoll = 0.614f, HeadPitch = -7.045f, ArmL = new Vector3(-0.2828f, 1.2977f, 0.6642f),
                            TwistL = -22.614f, OpenL = 0.0739f, ArmR = new Vector3(0.2486f, 1.5168f, 0.9513f), TwistR = 60.987f,
                            ElbowR = new Vector3(0.8054f, -0.3334f, 0.4864f), LegL = new Vector3(-0.2152f, 0.1599f, 0.8211f),
                            FootYawL = 3.091f, LegR = new Vector3(0.2252f, 0.105f, -0.161f), FootYawR = 23.663f, FootPitchR = 26.748f,
                        }, // 0.167 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.3877f), RootYaw = -11.557f, RootPitch = 6.519f,
                            HipsPos = new Vector3(0f, -0.1501f, 0f), HipsYaw = -6.865f, HipsPitch = 7.037f, TorsoYaw = -8.399f,
                            TorsoPitch = 13.916f, TorsoRoll = 1.704f, HeadPitch = -7.481f, ArmL = new Vector3(-0.2921f, 1.2993f, 0.6714f),
                            TwistL = -23.704f, OpenL = 0.063f, ArmR = new Vector3(0.1879f, 1.6135f, 1.0557f), TwistR = 64.102f,
                            ElbowR = new Vector3(0.9052f, -0.1381f, 0.3948f), LegL = new Vector3(-0.2174f, 0.1348f, 0.8596f),
                            FootYawL = 0.657f, LegR = new Vector3(0.2274f, 0.105f, -0.1447f), FootYawR = 18.055f, FootPitchR = 30.704f,
                        }, // 0.183 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.4296f), RootYaw = -15.933f, RootPitch = 6.174f,
                            HipsPos = new Vector3(0f, -0.1365f, 0f), HipsYaw = -7.646f, HipsPitch = 6.349f, TorsoYaw = -12.165f,
                            TorsoPitch = 12.624f, TorsoRoll = 2.564f, HeadPitch = -7.826f, ArmL = new Vector3(-0.2977f, 1.2999f, 0.6759f),
                            TwistL = -24.564f, OpenL = 0.0544f, ArmR = new Vector3(0.1255f, 1.7187f, 1.1342f), TwistR = 66.986f,
                            ElbowR = new Vector3(0.9371f, 0.1321f, 0.3231f), LegL = new Vector3(-0.2191f, 0.115f, 0.8871f),
                            FootYawL = -1.135f, LegR = new Vector3(0.2291f, 0.105f, -0.1308f), FootYawR = 13.963f, FootPitchR = 33.604f,
                        }, // 0.200 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.4568f), RootYaw = -17.938f, RootPitch = 6.005f,
                            HipsPos = new Vector3(0f, -0.1302f, 0f), HipsYaw = -7.99f, HipsPitch = 6.011f, TorsoYaw = -13.944f,
                            TorsoPitch = 12.019f, TorsoRoll = 2.987f, HeadPitch = -7.995f, ArmL = new Vector3(-0.2999f, 1.3f, 0.6793f),
                            TwistL = -24.987f, OpenL = 0.0501f, ArmR = new Vector3(0.0776f, 1.8129f, 1.1897f), TwistR = 69.538f,
                            ElbowR = new Vector3(0.8229f, 0.4654f, 0.3072f), LegL = new Vector3(-0.22f, 0.1053f, 0.8996f),
                            FootYawL = -1.974f, LegR = new Vector3(0.23f, 0.105f, -0.1212f), FootYawR = 12.059f, FootPitchR = 34.958f,
                        }, // 0.217 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.4702f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1301f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 12.056f,
                            TorsoRoll = 3f, HeadPitch = -7.98f, ArmL = new Vector3(-0.3f, 1.3f, 0.683f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0696f, 1.8285f, 1.2052f), TwistR = 71.672f,
                            ElbowR = new Vector3(0.7483f, 0.4349f, 0.284f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.116f), FootYawR = 12f, FootPitchR = 35f,
                        }, // 0.233 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.4804f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1304f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 12.271f,
                            TorsoRoll = 3f, HeadPitch = -7.904f, ArmL = new Vector3(-0.3f, 1.3f, 0.6872f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0692f, 1.8267f, 1.2117f), TwistR = 73.401f,
                            ElbowR = new Vector3(0.6985f, 0.3114f, 0.2556f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.1119f), FootYawR = 12f, FootPitchR = 35f,
                        }, // 0.250 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.4882f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1309f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 12.627f,
                            TorsoRoll = 3f, HeadPitch = -7.779f, ArmL = new Vector3(-0.3f, 1.3f, 0.6921f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0687f, 1.8248f, 1.2181f), TwistR = 74.78f,
                            ElbowR = new Vector3(0.6486f, 0.1879f, 0.2272f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.1089f), FootYawR = 12f, FootPitchR = 35f,
                        }, // 0.267 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.494f), RootYaw = -18f, RootPitch = 6f, HipsPos = new Vector3(0f, -0.1316f, 0f),
                            HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 13.104f, TorsoRoll = 3f, HeadPitch = -7.612f,
                            ArmL = new Vector3(-0.3f, 1.3f, 0.6973f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0682f, 1.823f, 1.2246f), TwistR = 75.866f,
                            ElbowR = new Vector3(0.5988f, 0.0644f, 0.1988f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.1066f), FootYawR = 12f, FootPitchR = 35f,
                        }, // 0.283 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.4981f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1325f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 13.679f,
                            TorsoRoll = 3f, HeadPitch = -7.413f, ArmL = new Vector3(-0.3f, 1.3f, 0.7029f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0678f, 1.8211f, 1.2311f), TwistR = 76.715f,
                            ElbowR = new Vector3(0.549f, -0.0591f, 0.1704f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.1051f), FootYawR = 12f, FootPitchR = 35f,
                        }, // 0.300 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.501f), RootYaw = -18f, RootPitch = 6f, HipsPos = new Vector3(0f, -0.1336f, 0f),
                            HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 14.331f, TorsoRoll = 3f, HeadPitch = -7.19f,
                            ArmL = new Vector3(-0.3f, 1.3f, 0.7089f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0673f, 1.8193f, 1.2376f), TwistR = 77.384f,
                            ElbowR = new Vector3(0.4991f, -0.1826f, 0.142f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.104f), FootYawR = 12f, FootPitchR = 35f,
                        }, // 0.317 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5031f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1347f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 15.039f,
                            TorsoRoll = 3f, HeadPitch = -6.951f, ArmL = new Vector3(-0.3f, 1.3f, 0.715f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0669f, 1.8174f, 1.2441f), TwistR = 77.929f,
                            ElbowR = new Vector3(0.4493f, -0.3061f, 0.1136f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.1032f), FootYawR = 12f, FootPitchR = 35f,
                        }, // 0.333 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5046f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1359f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 15.782f,
                            TorsoRoll = 3f, HeadPitch = -6.704f, ArmL = new Vector3(-0.3f, 1.3f, 0.7213f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0664f, 1.8156f, 1.2506f), TwistR = 78.407f,
                            ElbowR = new Vector3(0.3995f, -0.4295f, 0.0852f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.1026f), FootYawR = 12f, FootPitchR = 35f,
                        }, // 0.350 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.506f), RootYaw = -18f, RootPitch = 6f, HipsPos = new Vector3(0f, -0.1373f, 0f),
                            HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 16.537f, TorsoRoll = 3f, HeadPitch = -6.457f,
                            ArmL = new Vector3(-0.3f, 1.3f, 0.7276f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0659f, 1.8137f, 1.257f), TwistR = 78.874f,
                            ElbowR = new Vector3(0.3497f, -0.553f, 0.0568f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.102f), FootYawR = 12f, FootPitchR = 35f,
                        }, // 0.367 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5077f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1386f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 17.283f,
                            TorsoRoll = 3f, HeadPitch = -6.22f, ArmL = new Vector3(-0.3f, 1.3f, 0.7338f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0655f, 1.8119f, 1.2635f), TwistR = 79.386f,
                            ElbowR = new Vector3(0.2998f, -0.6765f, 0.0284f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.1012f), FootYawR = 12f, FootPitchR = 35f,
                        }, // 0.383 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.51f), RootYaw = -18f, RootPitch = 6f, HipsPos = new Vector3(0f, -0.14f, 0f),
                            HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 18f, TorsoRoll = 3f, HeadPitch = -6f,
                            ArmL = new Vector3(-0.3f, 1.3f, 0.74f), TwistL = -25f, OpenL = 0.05f, ArmR = new Vector3(0.065f, 1.81f, 1.27f),
                            TwistR = 80f, ElbowR = new Vector3(0.25f, -0.8f, 0f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.1f), FootYawR = 12f, FootPitchR = 35f,
                        }, // 0.400 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5133f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1414f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 18.668f,
                            TorsoRoll = 3f, HeadPitch = -5.803f, ArmL = new Vector3(-0.3f, 1.2995f, 0.746f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0648f, 1.8078f, 1.2768f), TwistR = 80.756f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.0984f),
                            FootYawR = 12f, FootPitchR = 35.121f,
                        }, // 0.417 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5173f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1427f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 19.283f,
                            TorsoRoll = 3f, HeadPitch = -5.626f, ArmL = new Vector3(-0.3f, 1.2982f, 0.7517f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0647f, 1.8055f, 1.2835f), TwistR = 81.629f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.0964f),
                            FootYawR = 12f, FootPitchR = 35.451f,
                        }, // 0.433 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5219f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1441f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 19.841f,
                            TorsoRoll = 3f, HeadPitch = -5.463f, ArmL = new Vector3(-0.3f, 1.2962f, 0.7571f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0646f, 1.8033f, 1.29f), TwistR = 82.579f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.0941f),
                            FootYawR = 12f, FootPitchR = 35.943f,
                        }, // 0.450 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5268f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1453f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 20.341f,
                            TorsoRoll = 3f, HeadPitch = -5.308f, ArmL = new Vector3(-0.3f, 1.2938f, 0.762f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0644f, 1.8011f, 1.2962f), TwistR = 83.564f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.0916f),
                            FootYawR = 12f, FootPitchR = 36.55f,
                        }, // 0.467 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5318f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1464f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 20.78f,
                            TorsoRoll = 3f, HeadPitch = -5.154f, ArmL = new Vector3(-0.3f, 1.2911f, 0.7665f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0642f, 1.7989f, 1.302f), TwistR = 84.542f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.0891f),
                            FootYawR = 12f, FootPitchR = 37.223f,
                        }, // 0.483 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5366f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1475f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 21.155f,
                            TorsoRoll = 3f, HeadPitch = -4.997f, ArmL = new Vector3(-0.3f, 1.2883f, 0.7705f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0639f, 1.7969f, 1.3071f), TwistR = 85.474f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.0867f),
                            FootYawR = 12f, FootPitchR = 37.915f,
                        }, // 0.500 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.541f), RootYaw = -18f, RootPitch = 6f, HipsPos = new Vector3(0f, -0.1484f, 0f),
                            HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 21.465f, TorsoRoll = 3f, HeadPitch = -4.83f,
                            ArmL = new Vector3(-0.3f, 1.2857f, 0.7739f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0635f, 1.795f, 1.3116f), TwistR = 86.318f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.0845f),
                            FootYawR = 12f, FootPitchR = 38.579f,
                        }, // 0.517 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5448f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1491f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 21.706f,
                            TorsoRoll = 3f, HeadPitch = -4.647f, ArmL = new Vector3(-0.3f, 1.2833f, 0.7766f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0629f, 1.7933f, 1.3153f), TwistR = 87.033f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.0826f),
                            FootYawR = 12f, FootPitchR = 39.166f,
                        }, // 0.533 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5477f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1496f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 21.877f,
                            TorsoRoll = 3f, HeadPitch = -4.442f, ArmL = new Vector3(-0.3f, 1.2815f, 0.7786f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0621f, 1.7919f, 1.318f), TwistR = 87.578f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.0811f),
                            FootYawR = 12f, FootPitchR = 39.63f,
                        }, // 0.550 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5495f), RootYaw = -18f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1499f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14f, TorsoPitch = 21.976f,
                            TorsoRoll = 3f, HeadPitch = -4.21f, ArmL = new Vector3(-0.3f, 1.2803f, 0.7797f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.061f, 1.7907f, 1.3196f), TwistR = 87.912f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.0802f),
                            FootYawR = 12f, FootPitchR = 39.922f,
                        }, // 0.567 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.55f), RootYaw = -18.003f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.15f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14.003f, TorsoPitch = 21.98f,
                            TorsoRoll = 3f, HeadPitch = -3.944f, ArmL = new Vector3(-0.3f, 1.28f, 0.7799f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0597f, 1.7899f, 1.32f), TwistR = 87.99f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.08f),
                            FootYawR = 12f, FootPitchR = 40f,
                        }, // 0.583 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5499f), RootYaw = -18.111f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1494f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14.111f,
                            TorsoPitch = 21.335f, TorsoRoll = 3f, HeadPitch = -3.645f, ArmL = new Vector3(-0.3f, 1.2801f, 0.7766f),
                            TwistL = -25f, OpenL = 0.05f, ArmR = new Vector3(0.0571f, 1.7892f, 1.3198f), TwistR = 87.65f,
                            ElbowR = new Vector3(0.25f, -0.8f, 0f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 12f, FootPitchR = 39.985f,
                        }, // 0.600 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5491f), RootYaw = -18.34f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1483f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14.34f,
                            TorsoPitch = 19.962f, TorsoRoll = 3f, HeadPitch = -3.329f, ArmL = new Vector3(-0.3f, 1.2804f, 0.7694f),
                            TwistL = -25f, OpenL = 0.05f, ArmR = new Vector3(0.0532f, 1.7882f, 1.3186f), TwistR = 86.817f,
                            ElbowR = new Vector3(0.25f, -0.8f, 0f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 12f, FootPitchR = 39.91f,
                        }, // 0.617 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5472f), RootYaw = -18.65f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1468f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -14.65f,
                            TorsoPitch = 18.102f, TorsoRoll = 3f, HeadPitch = -3.011f, ArmL = new Vector3(-0.3f, 1.2811f, 0.7594f),
                            TwistL = -25f, OpenL = 0.05f, ArmR = new Vector3(0.0486f, 1.7863f, 1.3156f), TwistR = 85.479f,
                            ElbowR = new Vector3(0.25f, -0.8f, 0f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 12f, FootPitchR = 39.724f,
                        }, // 0.633 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5437f), RootYaw = -19f, RootPitch = 6f, HipsPos = new Vector3(0f, -0.145f, 0f),
                            HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -15f, TorsoPitch = 16f, TorsoRoll = 3f, HeadPitch = -2.709f,
                            ArmL = new Vector3(-0.3f, 1.2825f, 0.7475f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.0435f, 1.783f, 1.31f), TwistR = 83.627f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.08f),
                            FootYawR = 12f, FootPitchR = 39.375f,
                        }, // 0.650 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5381f), RootYaw = -19.35f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1432f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -15.35f,
                            TorsoPitch = 13.898f, TorsoRoll = 3f, HeadPitch = -2.441f, ArmL = new Vector3(-0.3f, 1.2847f, 0.7347f),
                            TwistL = -25f, OpenL = 0.05f, ArmR = new Vector3(0.0387f, 1.7776f, 1.301f), TwistR = 81.25f,
                            ElbowR = new Vector3(0.25f, -0.8f, 0f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 12f, FootPitchR = 38.814f,
                        }, // 0.667 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5299f), RootYaw = -19.66f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1417f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -15.66f,
                            TorsoPitch = 12.038f, TorsoRoll = 3f, HeadPitch = -2.222f, ArmL = new Vector3(-0.3f, 1.288f, 0.7221f),
                            TwistL = -25f, OpenL = 0.05f, ArmR = new Vector3(0.0345f, 1.7696f, 1.2878f), TwistR = 78.338f,
                            ElbowR = new Vector3(0.25f, -0.8f, 0f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 12f, FootPitchR = 37.989f,
                        }, // 0.683 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5185f), RootYaw = -19.889f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.1406f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -15.889f,
                            TorsoPitch = 10.665f, TorsoRoll = 3f, HeadPitch = -2.07f, ArmL = new Vector3(-0.3f, 1.2926f, 0.7107f),
                            TwistL = -25f, OpenL = 0.05f, ArmR = new Vector3(0.0315f, 1.7584f, 1.2696f), TwistR = 74.882f,
                            ElbowR = new Vector3(0.25f, -0.8f, 0f), LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f,
                            LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 12f, FootPitchR = 36.851f,
                        }, // 0.700 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.5035f), RootYaw = -19.997f, RootPitch = 6f,
                            HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -8f, HipsPitch = 6f, TorsoYaw = -15.997f, TorsoPitch = 10.02f,
                            TorsoRoll = 3f, HeadPitch = -2.002f, ArmL = new Vector3(-0.3f, 1.2986f, 0.7015f), TwistL = -25f, OpenL = 0.05f,
                            ArmR = new Vector3(0.03f, 1.7435f, 1.2456f), TwistR = 70.87f, ElbowR = new Vector3(0.25f, -0.8f, 0f),
                            LegL = new Vector3(-0.22f, 0.105f, 0.9f), FootYawL = -2f, LegR = new Vector3(0.23f, 0.105f, -0.08f),
                            FootYawR = 12f, FootPitchR = 35.349f,
                        }, // 0.717 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.4838f), RootYaw = -19.652f, RootPitch = 5.952f,
                            HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -7.865f, HipsPitch = 5.984f, TorsoYaw = -15.678f,
                            TorsoPitch = 10f, TorsoRoll = 2.924f, HeadPitch = -2.035f, ArmL = new Vector3(-0.2972f, 1.3065f, 0.6953f),
                            TwistL = -24.873f, OpenL = 0.0487f, ArmR = new Vector3(0.0333f, 1.7191f, 1.2082f), TwistR = 66.308f,
                            OpenR = 0.0013f, ElbowR = new Vector3(0.2436f, -0.7796f, 0f), LegL = new Vector3(-0.2195f, 0.1089f, 0.8956f),
                            FootYawL = -1.848f, LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 12.103f, FootPitchR = 33.329f,
                        }, // 0.733 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.4586f), RootYaw = -18.347f, RootPitch = 5.77f,
                            HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -7.356f, HipsPitch = 5.925f, TorsoYaw = -14.49f,
                            TorsoPitch = 10f, TorsoRoll = 2.646f, HeadPitch = -2.167f, ArmL = new Vector3(-0.2869f, 1.3166f, 0.6919f),
                            TwistL = -24.41f, OpenL = 0.0441f, ArmR = new Vector3(0.0453f, 1.6776f, 1.1464f), TwistR = 61.317f,
                            OpenR = 0.0059f, ElbowR = new Vector3(0.2205f, -0.7055f, 0f), LegL = new Vector3(-0.2175f, 0.1233f, 0.8786f),
                            FootYawL = -1.273f, LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 12.499f, FootPitchR = 30.649f,
                        }, // 0.750 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.4291f), RootYaw = -16.27f, RootPitch = 5.477f,
                            HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -6.544f, HipsPitch = 5.828f, TorsoYaw = -12.63f,
                            TorsoPitch = 10f, TorsoRoll = 2.222f, HeadPitch = -2.376f, ArmL = new Vector3(-0.2705f, 1.3287f, 0.6904f),
                            TwistL = -23.704f, OpenL = 0.037f, ArmR = new Vector3(0.0637f, 1.6244f, 1.0659f), TwistR = 56.068f,
                            OpenR = 0.013f, ElbowR = new Vector3(0.1852f, -0.5926f, 0f), LegL = new Vector3(-0.2145f, 0.1452f, 0.8502f),
                            FootYawL = -0.339f, LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 13.16f, FootPitchR = 27.464f,
                        }, // 0.767 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.3965f), RootYaw = -13.625f, RootPitch = 5.099f,
                            HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -5.505f, HipsPitch = 5.704f, TorsoYaw = -10.316f,
                            TorsoPitch = 10f, TorsoRoll = 1.714f, HeadPitch = -2.642f, ArmL = new Vector3(-0.2495f, 1.3425f, 0.69f),
                            TwistL = -22.856f, OpenL = 0.0286f, ArmR = new Vector3(0.0857f, 1.5653f, 0.9726f), TwistR = 50.735f,
                            OpenR = 0.0214f, ElbowR = new Vector3(0.1428f, -0.457f, 0f), LegL = new Vector3(-0.2105f, 0.1715f, 0.8119f),
                            FootYawL = 0.878f, LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 14.047f, FootPitchR = 23.94f,
                        }, // 0.783 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.3619f), RootYaw = -10.62f, RootPitch = 4.661f,
                            HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -4.316f, HipsPitch = 5.559f, TorsoYaw = -7.767f,
                            TorsoPitch = 10f, TorsoRoll = 1.181f, HeadPitch = -2.944f, ArmL = new Vector3(-0.2255f, 1.3577f, 0.69f),
                            TwistL = -21.968f, OpenL = 0.0197f, ArmR = new Vector3(0.1088f, 1.5059f, 0.8726f), TwistR = 45.49f,
                            OpenR = 0.0303f, ElbowR = new Vector3(0.0984f, -0.3149f, 0f), LegL = new Vector3(-0.206f, 0.199f, 0.7652f),
                            FootYawL = 2.304f, LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 15.124f, FootPitchR = 20.239f,
                        }, // 0.800 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.3267f), RootYaw = -7.46f, RootPitch = 4.191f,
                            HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -3.056f, HipsPitch = 5.403f, TorsoYaw = -5.199f,
                            TorsoPitch = 10f, TorsoRoll = 0.684f, HeadPitch = -3.26f, ArmL = new Vector3(-0.2003f, 1.3741f, 0.6894f),
                            TwistL = -21.141f, OpenL = 0.0114f, ArmR = new Vector3(0.1303f, 1.4522f, 0.7719f), TwistR = 40.505f,
                            OpenR = 0.0386f, ElbowR = new Vector3(0.057f, -0.1825f, 0f), LegL = new Vector3(-0.2013f, 0.2246f, 0.7115f),
                            FootYawL = 3.863f, LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 16.354f, FootPitchR = 16.527f,
                        }, // 0.817 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.2918f), RootYaw = -4.352f, RootPitch = 3.714f,
                            HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -1.802f, HipsPitch = 5.243f, TorsoYaw = -2.831f,
                            TorsoPitch = 10f, TorsoRoll = 0.285f, HeadPitch = -3.57f, ArmL = new Vector3(-0.1753f, 1.3913f, 0.6876f),
                            TwistL = -20.475f, OpenL = 0.0048f, ArmR = new Vector3(0.1476f, 1.4098f, 0.6765f), TwistR = 35.953f,
                            OpenR = 0.0452f, ElbowR = new Vector3(0.0238f, -0.076f, 0f), LegL = new Vector3(-0.1966f, 0.2453f, 0.6523f),
                            FootYawL = 5.48f, LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 17.699f, FootPitchR = 12.967f,
                        }, // 0.833 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.2586f), RootYaw = -1.501f, RootPitch = 3.255f,
                            HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -0.631f, HipsPitch = 5.088f, TorsoYaw = -0.88f,
                            TorsoPitch = 10f, TorsoRoll = 0.044f, HeadPitch = -3.852f, ArmL = new Vector3(-0.1523f, 1.4091f, 0.6837f),
                            TwistL = -20.073f, OpenL = 0.0007f, ArmR = new Vector3(0.1581f, 1.3845f, 0.5925f), TwistR = 32.006f,
                            OpenR = 0.0493f, ElbowR = new Vector3(0.0036f, -0.0117f, 0f), LegL = new Vector3(-0.1923f, 0.2577f, 0.5892f),
                            FootYawL = 7.08f, LegR = new Vector3(0.23f, 0.105f, -0.08f), FootYawR = 19.123f, FootPitchR = 9.725f,
                        }, // 0.850 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.2282f), RootYaw = 0.889f, RootPitch = 2.841f,
                            HipsPos = new Vector3(0f, -0.1397f, 0f), HipsYaw = 0.381f, HipsPitch = 4.945f, TorsoYaw = 0.47f,
                            TorsoPitch = 9.992f, HeadPitch = -4.087f, ArmL = new Vector3(-0.1327f, 1.4273f, 0.6757f), TwistL = -20f,
                            ArmR = new Vector3(0.1598f, 1.3806f, 0.5257f), TwistR = 28.833f, OpenR = 0.0498f,
                            LegL = new Vector3(-0.1886f, 0.2586f, 0.5236f), FootYawL = 8.588f,
                            LegR = new Vector3(0.23f, 0.1058f, -0.0804f), FootYawR = 20.589f, FootPitchR = 6.962f,
                        }, // 0.867 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.2011f), RootYaw = 2.745f, RootPitch = 2.482f,
                            HipsPos = new Vector3(0f, -0.137f, 0f), HipsYaw = 1.204f, HipsPitch = 4.817f, TorsoYaw = 1.402f,
                            TorsoPitch = 9.904f, HeadPitch = -4.267f, ArmL = new Vector3(-0.1172f, 1.4454f, 0.6537f), TwistL = -20f,
                            ArmR = new Vector3(0.158f, 1.3867f, 0.4778f), TwistR = 26.476f, OpenR = 0.0483f,
                            LegL = new Vector3(-0.1857f, 0.2447f, 0.4576f), FootYawL = 9.953f,
                            LegR = new Vector3(0.23f, 0.1144f, -0.0844f), FootYawR = 22.068f, FootPitchR = 4.748f,
                        }, // 0.883 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.1767f), RootYaw = 4.156f, RootPitch = 2.169f,
                            HipsPos = new Vector3(0f, -0.1317f, 0f), HipsYaw = 1.87f, HipsPitch = 4.696f, TorsoYaw = 2.038f,
                            TorsoPitch = 9.728f, HeadPitch = -4.408f, ArmL = new Vector3(-0.1054f, 1.4631f, 0.6189f), TwistL = -20f,
                            ArmR = new Vector3(0.1545f, 1.398f, 0.445f), TwistR = 24.806f, OpenR = 0.0452f,
                            LegL = new Vector3(-0.1836f, 0.2198f, 0.3942f), FootYawL = 11.153f,
                            LegR = new Vector3(0.23f, 0.1296f, -0.0923f), FootYawR = 23.542f, FootPitchR = 3.035f,
                        }, // 0.900 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.1545f), RootYaw = 5.227f, RootPitch = 1.893f,
                            HipsPos = new Vector3(0f, -0.1246f, 0f), HipsYaw = 2.414f, HipsPitch = 4.577f, TorsoYaw = 2.443f,
                            TorsoPitch = 9.475f, HeadPitch = -4.523f, ArmL = new Vector3(-0.0966f, 1.48f, 0.5752f), TwistL = -20f,
                            ArmR = new Vector3(0.1498f, 1.4128f, 0.4228f), TwistR = 23.686f, OpenR = 0.041f,
                            LegL = new Vector3(-0.182f, 0.189f, 0.3364f), FootYawL = 12.168f, LegR = new Vector3(0.23f, 0.1485f, -0.1033f),
                            FootYawR = 24.994f, FootPitchR = 1.766f,
                        }, // 0.917 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.1339f), RootYaw = 6.06f, RootPitch = 1.643f,
                            HipsPos = new Vector3(0f, -0.116f, 0f), HipsYaw = 2.872f, HipsPitch = 4.45f, TorsoYaw = 2.681f,
                            TorsoPitch = 9.155f, HeadPitch = -4.629f, ArmL = new Vector3(-0.0902f, 1.4957f, 0.5268f), TwistL = -20f,
                            ArmR = new Vector3(0.1445f, 1.4293f, 0.4069f), TwistR = 22.976f, OpenR = 0.0359f,
                            LegL = new Vector3(-0.181f, 0.1571f, 0.2871f), FootYawL = 12.98f, LegR = new Vector3(0.23f, 0.1681f, -0.1166f),
                            FootYawR = 26.405f, FootPitchR = 0.885f,
                        }, // 0.933 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.1143f), RootYaw = 6.758f, RootPitch = 1.41f,
                            HipsPos = new Vector3(0f, -0.1067f, 0f), HipsYaw = 3.279f, HipsPitch = 4.31f, TorsoYaw = 2.815f,
                            TorsoPitch = 8.78f, HeadPitch = -4.74f, ArmL = new Vector3(-0.0856f, 1.5098f, 0.4776f), TwistL = -20f,
                            ArmR = new Vector3(0.1389f, 1.4458f, 0.3932f), TwistR = 22.54f, OpenR = 0.0303f,
                            LegL = new Vector3(-0.1803f, 0.1292f, 0.2493f), FootYawL = 13.568f,
                            LegR = new Vector3(0.23f, 0.1852f, -0.1315f), FootYawR = 27.76f, FootPitchR = 0.335f,
                        }, // 0.950 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.0953f), RootYaw = 7.423f, RootPitch = 1.183f,
                            HipsPos = new Vector3(0f, -0.0973f, 0f), HipsYaw = 3.672f, HipsPitch = 4.149f, TorsoYaw = 2.91f,
                            TorsoPitch = 8.361f, HeadPitch = -4.871f, ArmL = new Vector3(-0.0822f, 1.522f, 0.4317f), TwistL = -20f,
                            ArmR = new Vector3(0.1337f, 1.4606f, 0.3772f), TwistR = 22.238f, OpenR = 0.0245f,
                            LegL = new Vector3(-0.1801f, 0.1103f, 0.2261f), FootYawL = 13.913f,
                            LegR = new Vector3(0.23f, 0.1967f, -0.1473f), FootYawR = 29.041f, FootPitchR = 0.06f,
                        }, // 0.967 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.0761f), RootYaw = 8.157f, RootPitch = 0.953f,
                            HipsPos = new Vector3(0f, -0.0883f, 0f), HipsYaw = 4.086f, HipsPitch = 3.96f, TorsoYaw = 3.029f,
                            TorsoPitch = 7.907f, HeadPitch = -5.037f, ArmL = new Vector3(-0.0795f, 1.5318f, 0.393f), TwistL = -20f,
                            ArmR = new Vector3(0.1292f, 1.4719f, 0.3548f), TwistR = 21.932f, OpenR = 0.0189f,
                            LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.23f, 0.1997f, -0.1631f),
                            FootYawR = 30.23f,
                        }, // 0.983 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.0569f), RootYaw = 9.009f, RootPitch = 0.717f,
                            HipsPos = new Vector3(0f, -0.0801f, 0f), HipsYaw = 4.535f, HipsPitch = 3.743f, TorsoYaw = 3.209f,
                            TorsoPitch = 7.437f, HeadPitch = -5.242f, ArmL = new Vector3(-0.0769f, 1.539f, 0.3642f), TwistL = -20f,
                            ArmR = new Vector3(0.1257f, 1.4798f, 0.3241f), TwistR = 21.54f, OpenR = 0.0136f,
                            LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.229f, 0.1901f, -0.1783f),
                            FootYawR = 31.306f,
                        }, // 1.000 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.0387f), RootYaw = 9.9f, RootPitch = 0.49f,
                            HipsPos = new Vector3(0f, -0.0731f, 0f), HipsYaw = 4.985f, HipsPitch = 3.52f, TorsoYaw = 3.425f,
                            TorsoPitch = 6.983f, HeadPitch = -5.463f, ArmL = new Vector3(-0.0746f, 1.5441f, 0.344f), TwistL = -20f,
                            ArmR = new Vector3(0.1232f, 1.4849f, 0.2891f), TwistR = 21.101f, OpenR = 0.009f,
                            LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.227f, 0.171f, -0.1922f),
                            FootYawR = 32.241f,
                        }, // 1.017 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.0226f), RootYaw = 10.737f, RootPitch = 0.288f,
                            HipsPos = new Vector3(0f, -0.0674f, 0f), HipsYaw = 5.397f, HipsPitch = 3.311f, TorsoYaw = 3.645f,
                            TorsoPitch = 6.578f, HeadPitch = -5.675f, ArmL = new Vector3(-0.0726f, 1.5473f, 0.3311f), TwistL = -20f,
                            ArmR = new Vector3(0.1216f, 1.488f, 0.2545f), TwistR = 20.671f, OpenR = 0.0051f,
                            LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.2245f, 0.1478f, -0.204f),
                            FootYawR = 33.007f,
                        }, // 1.033 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.01f), RootYaw = 11.428f, RootPitch = 0.128f,
                            HipsPos = new Vector3(0f, -0.0631f, 0f), HipsYaw = 5.729f, HipsPitch = 3.141f, TorsoYaw = 3.836f,
                            TorsoPitch = 6.257f, HeadPitch = -5.852f, ArmL = new Vector3(-0.0711f, 1.5491f, 0.3237f), TwistL = -20f,
                            ArmR = new Vector3(0.1206f, 1.4895f, 0.2251f), TwistR = 20.308f, OpenR = 0.0022f,
                            LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.2222f, 0.1255f, -0.213f),
                            FootYawR = 33.574f,
                        }, // 1.050 s
                        new AttackPose
                        {
                            RootPos = new Vector3(0f, 0f, 0.0021f), RootYaw = 11.877f, RootPitch = 0.027f,
                            HipsPos = new Vector3(0f, -0.0606f, 0f), HipsYaw = 5.942f, HipsPitch = 3.03f, TorsoYaw = 3.964f,
                            TorsoPitch = 6.054f, HeadPitch = -5.968f, ArmL = new Vector3(-0.0702f, 1.5499f, 0.3206f), TwistL = -20f,
                            ArmR = new Vector3(0.1201f, 1.49f, 0.2055f), TwistR = 20.067f, OpenR = 0.0005f,
                            LegL = new Vector3(-0.18f, 0.105f, 0.22f), FootYawL = 14f, LegR = new Vector3(0.2205f, 0.1096f, -0.2185f),
                            FootYawR = 33.913f,
                        }, // 1.067 s
                        new AttackPose
                        {
                            RootYaw = 12f, HipsPos = new Vector3(0f, -0.06f, 0f), HipsYaw = 6f, HipsPitch = 3f, TorsoYaw = 4f,
                            TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.07f, 1.55f, 0.32f), TwistL = -20f,
                            ArmR = new Vector3(0.12f, 1.49f, 0.2f), TwistR = 20f, LegL = new Vector3(-0.18f, 0.105f, 0.22f),
                            FootYawL = 14f, LegR = new Vector3(0.22f, 0.105f, -0.22f), FootYawR = 34f,
                        }, // 1.083 s
                    },
                },
            };
            // the power-up and Power Surge, posed and keyed in Blender from the owner's two references
            // (ArtSource/Player/player.blend, actions Rush.charge and Rush.surge; exported with tools/attack_keys_blender.py)
            var charge = new AttackMove
            {
                Name = "Power-up", Limb = StrikeLimb.HandR, Hit = 0f, Streak = new Vector2(-1f, -1f), Length = 0.20f,
                Keys = new[]
                {
                    // the feet hop apart, the fists gather in front of the stomach...
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.1f, -0.01f), HipsPitch = 3f, TorsoPitch = 10f, HeadPitch = 14f,
                        ArmL = new Vector3(-0.1841f, 1.3344f, 0.318f), TwistL = 20f,
                        ElbowL = new Vector3(-0.3446f, -0.8842f, -0.3152f), ArmR = new Vector3(0.1841f, 1.3344f, 0.318f),
                        TwistR = -20f, ElbowR = new Vector3(0.3446f, -0.8842f, -0.3152f), LegL = new Vector3(-0.31f, 0.17f, 0.02f),
                        FootYawL = -24f, LegR = new Vector3(0.31f, 0.17f, 0.02f), FootYawR = 24f,
                    }),
                    // ...and the stance lands: wide, knees out, head bowed, elbows down, fists out to the sides. Held while charging.
                    K(0.2f, KeyEase.Snap, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.21f, -0.015f), HipsPitch = 6f, TorsoPitch = 22f, HeadPitch = 42f,
                        ArmL = new Vector3(-0.4787f, 1.2284f, 0.2631f), TwistL = 50f, ElbowL = new Vector3(0.3397f, -0.9398f, 0.0372f),
                        ArmR = new Vector3(0.4787f, 1.2284f, 0.2631f), TwistR = -50f,
                        ElbowR = new Vector3(-0.3397f, -0.9398f, 0.0372f), LegL = new Vector3(-0.44f, 0.105f, 0.05f), FootYawL = -44f,
                        LegR = new Vector3(0.44f, 0.105f, 0.05f), FootYawR = 44f,
                    }),
                },
            };
            var surge = new AttackMove
            {
                Name = "Power surge", Limb = StrikeLimb.HandR, Hit = 0f, Streak = new Vector2(-1f, -1f), Length = 1.12f,
                Keys = new[]
                {
                    // a quick dip, the fists chambered low...
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.12f, -0.01f), HipsPitch = 4f, TorsoPitch = 12f, HeadPitch = 16f,
                        ArmL = new Vector3(-0.2938f, 1.311f, 0.3389f), TwistL = 20f,
                        ElbowL = new Vector3(-0.1125f, -0.9307f, -0.3481f), ArmR = new Vector3(0.2938f, 1.311f, 0.3389f),
                        TwistR = -20f, ElbowR = new Vector3(0.1125f, -0.9307f, -0.3481f), LegL = new Vector3(-0.31f, 0.17f, -0.02f),
                        FootYawL = -22f, LegR = new Vector3(0.3f, 0.17f, -0.02f), FootYawR = 26f,
                    }),
                    K(0.1f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(0f, -0.2f, -0.02f), HipsPitch = 7f, TorsoPitch = 22f, HeadPitch = 32f,
                        ArmL = new Vector3(-0.3977f, 1.167f, 0.3316f), TwistL = 20f, ElbowL = new Vector3(0.0912f, -0.9545f, -0.2838f),
                        ArmR = new Vector3(0.3977f, 1.167f, 0.3316f), TwistR = -20f,
                        ElbowR = new Vector3(-0.0912f, -0.9545f, -0.2838f), LegL = new Vector3(-0.4f, 0.105f, -0.06f), FootYawL = -30f,
                        LegR = new Vector3(0.38f, 0.105f, -0.04f), FootYawR = 36f,
                    }),
                    // ...the burst, a touch past the pose...
                    K(0.2f, KeyEase.Snap, new AttackPose
                    {
                        HipsPos = new Vector3(-0.05f, -0.075f, 0.04f), HipsYaw = 2f, HipsPitch = -7f, TorsoYaw = -4f,
                        TorsoPitch = -18f, TorsoRoll = -5f, HeadYaw = -14f, HeadPitch = -30f,
                        ArmL = new Vector3(-0.4822f, 1.3022f, 0.0938f), TwistL = 30f,
                        ElbowL = new Vector3(0.2913f, -0.556f, -0.7784f), ArmR = new Vector3(0.3762f, 1.4929f, -0.0393f),
                        TwistR = -40f, ElbowR = new Vector3(0.0072f, -0.8441f, -0.5362f), LegL = new Vector3(-0.4f, 0.105f, -0.06f),
                        FootYawL = -30f, LegR = new Vector3(0.38f, 0.105f, -0.04f), FootYawR = 36f,
                    }),
                    // ...and the pose, held: standing tall, chest out, head thrown back, one fist by the shoulder and the other low
                    K(0.38f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(-0.06f, -0.08f, 0.03f), HipsYaw = 2f, HipsPitch = -5f, TorsoYaw = -4f, TorsoPitch = -14f,
                        TorsoRoll = -5f, HeadYaw = -14f, HeadPitch = -25f, ArmL = new Vector3(-0.4822f, 1.3022f, 0.0938f),
                        TwistL = 30f, ElbowL = new Vector3(0.2913f, -0.556f, -0.7784f),
                        ArmR = new Vector3(0.3762f, 1.4929f, -0.0393f), TwistR = -40f,
                        ElbowR = new Vector3(0.0072f, -0.8441f, -0.5362f), LegL = new Vector3(-0.4f, 0.105f, -0.06f), FootYawL = -30f,
                        LegR = new Vector3(0.38f, 0.105f, -0.04f), FootYawR = 36f,
                    }),
                    K(0.88f, KeyEase.Smooth, new AttackPose
                    {
                        HipsPos = new Vector3(-0.06f, -0.08f, 0.03f), HipsYaw = 2f, HipsPitch = -5f, TorsoYaw = -4f, TorsoPitch = -14f,
                        TorsoRoll = -5f, HeadYaw = -14f, HeadPitch = -25f, ArmL = new Vector3(-0.4822f, 1.3022f, 0.0938f),
                        TwistL = 30f, ElbowL = new Vector3(0.2913f, -0.556f, -0.7784f),
                        ArmR = new Vector3(0.3762f, 1.4929f, -0.0393f), TwistR = -40f,
                        ElbowR = new Vector3(0.0072f, -0.8441f, -0.5362f), LegL = new Vector3(-0.4f, 0.105f, -0.06f), FootYawL = -30f,
                        LegR = new Vector3(0.38f, 0.105f, -0.04f), FootYawR = 36f,
                    }),
                    // the feet hop back in, into the guard
                    K(1f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 6.6f, HipsPos = new Vector3(-0.027f, -0.069f, 0.0135f), HipsYaw = 4.2f, HipsPitch = -0.6f,
                        TorsoYaw = 0.4f, TorsoPitch = -3f, TorsoRoll = -2.25f, HeadYaw = -6.3f, HeadPitch = -14.55f,
                        ArmL = new Vector3(-0.2555f, 1.4385f, 0.2182f), TwistL = 2.5f,
                        ElbowL = new Vector3(0.1311f, -0.2502f, -0.3503f), ArmR = new Vector3(0.2353f, 1.4913f, 0.0923f), TwistR = -7f,
                        ElbowR = new Vector3(0.0032f, -0.3798f, -0.2413f), LegL = new Vector3(-0.29f, 0.17f, 0.08f), FootYawL = -5.8f,
                        LegR = new Vector3(0.3f, 0.17f, -0.13f), FootYawR = 34.9f,
                    }),
                    K(1.12f, KeyEase.Smooth, P()),
                },
            };
            return new BasicMoveset
            {
                Id = DefaultId, Name = "Rush", Guard = guard, Moves = new[] { left, right, body, power }, Heavy = heavy, Charge = charge, Surge = surge,
                Sweep = TechniquePoses.Get("sweep"), Spike = TechniquePoses.Get("spike"),
                // targeted combat T3: PLACEHOLDER poses (the combo's / charged punch's) until each strike is keyed in Blender
                Head = new[]
                {
                    Placeholder(left, "Left hook (placeholder)", HitZone.CheekR, AttackHeight.Mid, tracks: true),
                    Placeholder(right, "Right hook (placeholder)", HitZone.CheekL, AttackHeight.Mid, tracks: true),
                    Placeholder(power, "Rising uppercut (placeholder)", HitZone.Chin, AttackHeight.Mid),
                },
                Body = new[]
                {
                    Placeholder(left, "Left straight to the body (placeholder)", HitZone.Stomach, AttackHeight.Mid),
                    Placeholder(right, "Right straight to the body (placeholder)", HitZone.Stomach, AttackHeight.Mid),
                    Placeholder(body, "Left body blow (placeholder)", HitZone.Stomach, AttackHeight.Mid),
                    Placeholder(power, "Right power blow to the body (placeholder)", HitZone.Stomach, AttackHeight.Mid),
                },
                LowKick = Placeholder(body, "Low kick (placeholder)", HitZone.Legs, AttackHeight.Low),
                JumpIn = Placeholder(left, "Jump-in strike (placeholder)", HitZone.Crown, AttackHeight.Overhead),
                Hammer = new HeavyAttack
                {
                    Name = "Overhead hammer (placeholder)", Limb = heavy.Limb, WindUp = heavy.WindUp, Coiled = heavy.Coiled,
                    Swing = Placeholder(heavy.Swing, "Overhead hammer (placeholder)", HitZone.Crown, AttackHeight.Overhead),
                },
            };
        }

        /// <summary>
        /// Targeted combat T3: a stand-in for a strike not keyed yet: <paramref name="src"/>'s keys and timing under a new name,
        /// zone and height (the keys are shared, never written).
        /// </summary>
        private static AttackMove Placeholder(AttackMove src, string name, HitZone zone, AttackHeight height, bool tracks = false) => new AttackMove
        {
            Name = name, Limb = src.Limb, Hit = src.Hit, Streak = src.Streak, Length = src.Length, Big = src.Big,
            Tracks = tracks || src.Tracks, Zone = zone, Height = height, Keys = src.Keys, Baked = src.Baked, KeyTimes = src.KeyTimes,
        };

        /// <summary>
        /// "Sword", the sword stance (docs/COMBAT_PLAN.md phase 2, 2026-11-26): posed and keyed in Blender on PlayerRig
        /// (ArtSource/Player/player.blend, actions Sword.*), exported with tools/attack_keys_blender.py (<c>-- export sword</c>) and checked on
        /// the game's solver (docs/bench/sword-bench.html). The blade is VFX/SwordVisual's, in the right fist on the thumb side; every key
        /// bends the wrist (<see cref="AttackPose.WristR"/>) and rolls the fist (<see cref="AttackPose.TwistR"/>) so the blade points where
        /// the cut needs it and travels edge first (at each hit the fist is still on the side the cut comes from, the blade reaching
        /// across the target). Light combo: diagonal slash down-right, rising slash back, horizontal sweep, thrust (finisher). Heavy = the
        /// sword skills' pre-motion (low stance, blade drawn back at the hip, tip forward); its Swing, when there's no energy for a skill,
        /// is the Comet Thrust. <see cref="BasicMoveset.Skills"/> = the strikes of <c>Combat/SwordSkills</c>. Charge and Surge are Rush's.
        /// </summary>
        private static BasicMoveset BuildSword(BasicMoveset rush)
        {
            AttackKey K(float t, KeyEase e, AttackPose p) => new() { T = t, Ease = e, Pose = p };

            // the guard between combo hits: the fist low at the right hip, the blade angled up at the opponent, the left hand open
            var guard = new AttackPose
            {
                RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
            };
            // the pre-motion held at full charge: lower, the hand drawn further back, the tip a touch higher
            var coiled = new AttackPose
            {
                RootPos = new Vector3(0f, 0f, -0.08f), RootYaw = 26f, HipsPos = new Vector3(0f, -0.34f, 0f), HipsYaw = 6.5f,
                HipsPitch = 12f, TorsoYaw = 8f, TorsoPitch = 30f, HeadPitch = -18f, ArmL = new Vector3(-0.3f, 1.3f, 0.7f),
                TwistL = -40f, OpenL = 0.95f, ArmR = new Vector3(0.3317f, 0.8475f, 0.0056f), TwistR = 1.15f, WristR = 15.79f,
                ElbowR = new Vector3(0.556f, -0.6859f, -0.4695f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
            };
            // diagonal slash down-right: a backhand from over the left shoulder down across to the right hip
            var slash1 = new AttackMove
            {
                Name = "Diagonal slash", Limb = StrikeLimb.HandR, Hit = 0.1f, Streak = new Vector2(0.05f, 0.21f), Length = 0.4f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.05f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = -30f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = -7.5f, HipsPitch = 4f, TorsoYaw = -18f,
                        TorsoPitch = 2f, HeadPitch = -8f, ArmL = new Vector3(-0.1f, 1.3f, 0.3f), TwistL = -20f, OpenL = 0.5f,
                        ArmR = new Vector3(-0.2006f, 1.7086f, 0.4275f), TwistR = -63.24f, WristR = 29.5f,
                        ElbowR = new Vector3(0.8223f, -0.5033f, 0.2656f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.1f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.1f), RootYaw = 4f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 1f,
                        HipsPitch = 4f, TorsoYaw = 1.2f, TorsoPitch = 12f, HeadPitch = -4f, ArmL = new Vector3(-0.32f, 1.22f, 0.05f),
                        TwistL = -25f, OpenL = 0.75f, ArmR = new Vector3(0.284f, 1.4885f, 0.6578f), TwistR = -157.2f, WristR = 35.76f,
                        ElbowR = new Vector3(-0.0011f, -0.9849f, 0.1731f), LegL = new Vector3(-0.19f, 0.105f, 0.34f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.21f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.12f), RootYaw = 24f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f,
                        HipsPitch = 4f, TorsoYaw = 10f, TorsoPitch = 16f, HeadPitch = -4f, ArmL = new Vector3(-0.34f, 1.3f, 0.2f),
                        TwistL = -25f, OpenL = 0.75f, ArmR = new Vector3(0.4969f, 1.1772f, 0.2443f), TwistR = -133.2f, WristR = 22.83f,
                        ElbowR = new Vector3(-0.2918f, -0.88f, -0.3748f), LegL = new Vector3(-0.19f, 0.105f, 0.34f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.4f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };
            // rising slash back: a forehand from low on the right up across to above the left shoulder, then the blade comes back down in front
            var slash2 = new AttackMove
            {
                Name = "Rising slash", Limb = StrikeLimb.HandR, Hit = 0.1f, Streak = new Vector2(0.045f, 0.21f), Length = 0.42f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.045f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 30f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 7.5f, HipsPitch = 4f, TorsoYaw = 12f,
                        TorsoPitch = 14f, HeadPitch = -4f, ArmL = new Vector3(-0.28f, 1.28f, 0.26f), TwistL = -20f, OpenL = 0.7f,
                        ArmR = new Vector3(0.4485f, 1.1874f, 0.0858f), TwistR = -123.62f, WristR = 2.29f,
                        ElbowR = new Vector3(-0.9296f, -0.3335f, -0.1571f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.1f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.1f), RootYaw = -6f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = -1.5f,
                        HipsPitch = 4f, TorsoYaw = -1.8f, TorsoPitch = 6f, HeadPitch = -4f, ArmL = new Vector3(-0.3f, 1.18f, 0.12f),
                        TwistL = -25f, OpenL = 0.75f, ArmR = new Vector3(0.1783f, 1.5642f, 0.6955f), TwistR = -80f, WristR = 50f,
                        ElbowR = new Vector3(0.9751f, -0.217f, -0.0462f), LegL = new Vector3(-0.19f, 0.105f, 0.34f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.21f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.12f), RootYaw = -26f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = -6.5f,
                        HipsPitch = 4f, TorsoYaw = -12f, HeadPitch = -8f, ArmL = new Vector3(-0.2f, 1.05f, 0.3f), TwistL = -20f,
                        OpenL = 0.7f, ArmR = new Vector3(-0.1055f, 1.879f, 0.5106f), TwistR = -47.65f, WristR = 50f,
                        ElbowR = new Vector3(0.9624f, -0.1244f, 0.2416f), LegL = new Vector3(-0.19f, 0.105f, 0.34f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.31f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.06f), RootYaw = -8f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = -2f,
                        HipsPitch = 4f, TorsoYaw = -2.4f, TorsoPitch = 6f, HeadPitch = -4f, ArmL = new Vector3(-0.2f, 1.2f, 0.3f),
                        TwistL = -15f, OpenL = 0.7f, ArmR = new Vector3(0.1635f, 1.3415f, 0.5753f), TwistR = -47.39f, WristR = 32.72f,
                        ElbowR = new Vector3(0.3652f, -0.8927f, -0.2642f), LegL = new Vector3(-0.19f, 0.105f, 0.34f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.42f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };
            // horizontal sweep: a backhand at chest height from the left across to the right
            var slash3 = new AttackMove
            {
                Name = "Horizontal sweep", Limb = StrikeLimb.HandR, Hit = 0.1f, Streak = new Vector2(0.05f, 0.21f), Length = 0.4f, Tracks = true,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.05f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = -30f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = -7.5f, HipsPitch = 4f, TorsoYaw = -14f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.12f, 1.2f, 0.36f), TwistL = -15f, OpenL = 0.6f,
                        ArmR = new Vector3(-0.1781f, 1.4658f, 0.3932f), TwistR = -40.39f, WristR = 48.35f,
                        ElbowR = new Vector3(0.9837f, 0.1441f, 0.1078f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.1f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.12f), RootYaw = 2f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 0.5f,
                        HipsPitch = 4f, TorsoYaw = 0.6f, TorsoPitch = 10f, HeadPitch = -4f, ArmL = new Vector3(-0.36f, 1.3f, -0.02f),
                        TwistL = -30f, OpenL = 0.8f, ArmR = new Vector3(0.2277f, 1.4499f, 0.6833f), TwistR = -144.33f, WristR = 47.85f,
                        ElbowR = new Vector3(0.6746f, -0.733f, 0.0869f), LegL = new Vector3(-0.19f, 0.105f, 0.36f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.21f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.12f), RootYaw = 30f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 7.5f,
                        HipsPitch = 4f, TorsoYaw = 12f, TorsoPitch = 12f, HeadPitch = -4f, ArmL = new Vector3(-0.4f, 1.32f, 0.1f),
                        TwistL = -30f, OpenL = 0.8f, ArmR = new Vector3(0.6181f, 1.458f, 0.2305f), TwistR = -128.28f, WristR = 0.31f,
                        ElbowR = new Vector3(0.2521f, -0.967f, 0.0378f), LegL = new Vector3(-0.19f, 0.105f, 0.36f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.4f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };
            // thrust (finisher): drawn back to the right hip with the tip forward, then a lunge (the lead foot steps in) and the blade drives at the chest
            var thrust = new AttackMove
            {
                Name = "Thrust", Limb = StrikeLimb.HandR, Hit = 0.13f, Streak = new Vector2(0.06f, 0.17f), Length = 0.48f, Big = true,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.06f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.04f), RootYaw = 28f, HipsPos = new Vector3(0f, -0.16f, 0f), HipsYaw = 7f,
                        HipsPitch = 4f, TorsoYaw = 10f, TorsoPitch = 10f, HeadPitch = -4f, ArmL = new Vector3(-0.1f, 1.32f, 0.4f),
                        TwistL = -10f, OpenL = 0.85f, ArmR = new Vector3(0.248f, 1.0649f, -0.0579f), TwistR = -29.53f, WristR = 22.03f,
                        ElbowR = new Vector3(0.8912f, -0.2859f, -0.3521f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.1f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.213f), RootYaw = 6f, HipsPos = new Vector3(0f, -0.193f, 0f), HipsYaw = 1.5f,
                        HipsPitch = 6.2f, TorsoYaw = 2.52f, TorsoPitch = 14.4f, HeadPitch = -8.4f,
                        ArmL = new Vector3(-0.276f, 1.243f, 0.07f), TwistL = -23.75f, OpenL = 0.8775f,
                        ArmR = new Vector3(0.1873f, 1.1521f, 0.5852f), TwistR = -51.64f, WristR = 37.414f,
                        ElbowR = new Vector3(0.6301f, -0.6286f, -0.1673f), LegL = new Vector3(-0.2f, 0.2f, 0.52f), FootYawL = 7.6f,
                        LegR = new Vector3(0.25f, 0.105f, -0.22f), FootYawR = 30.5f, FootPitchR = 15.4f,
                    }),
                    K(0.13f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.42f), RootYaw = -12f, HipsPos = new Vector3(0f, -0.22f, 0f), HipsYaw = -3f,
                        HipsPitch = 8f, TorsoYaw = -3.6f, TorsoPitch = 18f, HeadPitch = -12f, ArmL = new Vector3(-0.42f, 1.18f, -0.2f),
                        TwistL = -35f, OpenL = 0.9f, ArmR = new Vector3(0.1377f, 1.2235f, 1.1114f), TwistR = -69.73f, WristR = 50f,
                        ElbowR = new Vector3(0.4164f, -0.909f, -0.0161f), LegL = new Vector3(-0.21f, 0.105f, 0.78f), FootYawL = 4f,
                        LegR = new Vector3(0.25f, 0.105f, -0.22f), FootYawR = 26f, FootPitchR = 28f,
                    }),
                    K(0.26f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.42f), RootYaw = -12f, HipsPos = new Vector3(0f, -0.22f, 0f), HipsYaw = -3f,
                        HipsPitch = 8f, TorsoYaw = -3.6f, TorsoPitch = 18f, HeadPitch = -12f, ArmL = new Vector3(-0.42f, 1.18f, -0.2f),
                        TwistL = -35f, OpenL = 0.9f, ArmR = new Vector3(0.1377f, 1.2235f, 1.1114f), TwistR = -69.73f, WristR = 50f,
                        ElbowR = new Vector3(0.4164f, -0.909f, -0.0161f), LegL = new Vector3(-0.21f, 0.105f, 0.78f), FootYawL = 4f,
                        LegR = new Vector3(0.25f, 0.105f, -0.22f), FootYawR = 26f, FootPitchR = 28f,
                    }),
                    K(0.38f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.21f), RootYaw = 2f, HipsPos = new Vector3(0f, -0.16f, 0f), HipsYaw = 1.5f,
                        HipsPitch = 6f, TorsoYaw = 0.2f, TorsoPitch = 13f, HeadPitch = -8f, ArmL = new Vector3(-0.29f, 1.27f, 0.08f),
                        TwistL = -22.5f, OpenL = 0.75f, ArmR = new Vector3(0.2353f, 1.1617f, 0.6144f), TwistR = -35.46f,
                        WristR = 23.07f, ElbowR = new Vector3(0.3449f, -0.7541f, -0.3843f), LegL = new Vector3(-0.2f, 0.22f, 0.48f),
                        FootYawL = 8f, LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 31f, FootPitchR = 14f,
                    }),
                    K(0.48f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };
            // the pre-motion: the lead foot steps out into a deep crouch, the sword hand drawn back at the right hip with the tip forward, the left hand reaching out
            var windup = new AttackMove
            {
                Name = "Sword pre-motion", Limb = StrikeLimb.HandR, Hit = 0.25f, Streak = new Vector2(-1f, -1f), Length = 0.25f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                    K(0.12f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.02f), RootYaw = 21f, HipsPos = new Vector3(0f, -0.19f, 0f), HipsYaw = 6.25f,
                        HipsPitch = 8f, TorsoYaw = 6f, TorsoPitch = 16f, HeadPitch = -9f, ArmL = new Vector3(-0.23f, 1.33f, 0.51f),
                        TwistL = -25f, OpenL = 0.775f, ArmR = new Vector3(0.3329f, 1.0021f, 0.087f), TwistR = -1f, WristR = 7.035f,
                        ElbowR = new Vector3(0.4272f, -0.6298f, -0.6141f), LegL = new Vector3(-0.22f, 0.19f, 0.36f), FootYawL = 11f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 40f,
                    }),
                    K(0.25f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.04f), RootYaw = 26f, HipsPos = new Vector3(0f, -0.28f, 0f), HipsYaw = 6.5f,
                        HipsPitch = 12f, TorsoYaw = 8f, TorsoPitch = 24f, HeadPitch = -14f, ArmL = new Vector3(-0.3f, 1.3f, 0.66f),
                        TwistL = -40f, OpenL = 0.95f, ArmR = new Vector3(0.3328f, 0.9041f, 0.0566f), TwistR = -0.81f, WristR = 17.93f,
                        ElbowR = new Vector3(0.581f, -0.6604f, -0.4757f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                },
            };
            // Twin Fang 1: from the pre-motion the sword rises past the right side, over the right shoulder, and cuts down across to the left hip
            var fang1 = new AttackMove
            {
                Name = "Twin Fang 1", Limb = StrikeLimb.HandR, Hit = 0.1f, Streak = new Vector2(0.06f, 0.19f), Length = 0.36f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.04f), RootYaw = 26f, HipsPos = new Vector3(0f, -0.28f, 0f), HipsYaw = 6.5f,
                        HipsPitch = 12f, TorsoYaw = 8f, TorsoPitch = 24f, HeadPitch = -14f, ArmL = new Vector3(-0.3f, 1.3f, 0.66f),
                        TwistL = -40f, OpenL = 0.95f, ArmR = new Vector3(0.3328f, 0.9041f, 0.0566f), TwistR = -0.81f, WristR = 17.93f,
                        ElbowR = new Vector3(0.581f, -0.6604f, -0.4757f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.03f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 24f, HipsPos = new Vector3(0f, -0.22f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 9f,
                        TorsoPitch = 14f, HeadPitch = -10f, ArmL = new Vector3(-0.28f, 1.22f, 0.52f), TwistL = -25f, OpenL = 0.8f,
                        ArmR = new Vector3(0.4581f, 1.2284f, 0.1747f), TwistR = -64.55f, WristR = 5.95f,
                        ElbowR = new Vector3(0.8373f, -0.5241f, -0.1559f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.06f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 22f, HipsPos = new Vector3(0f, -0.18f, 0f), HipsYaw = 5.5f, HipsPitch = 4f, TorsoYaw = 10f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.26f, 1.15f, 0.42f), TwistL = -20f, OpenL = 0.7f,
                        ArmR = new Vector3(0.3738f, 1.7749f, 0.0952f), TwistR = -158.15f, WristR = -10.43f,
                        ElbowR = new Vector3(0.9863f, 0.0334f, -0.1615f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.1f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.12f), RootYaw = -10f, HipsPos = new Vector3(0f, -0.16f, 0f), HipsYaw = -2.5f,
                        HipsPitch = 4f, TorsoYaw = -3f, TorsoPitch = 12f, HeadPitch = -4f, ArmL = new Vector3(-0.12f, 1.05f, -0.1f),
                        TwistL = -20f, OpenL = 0.7f, ArmR = new Vector3(0.3722f, 1.524f, 0.73f), TwistR = -23.86f, WristR = 36.93f,
                        ElbowR = new Vector3(0.5122f, 0.5959f, -0.6185f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.19f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.14f), RootYaw = -26f, HipsPos = new Vector3(0f, -0.18f, 0f), HipsYaw = -6.5f,
                        HipsPitch = 4f, TorsoYaw = -12f, TorsoPitch = 16f, HeadPitch = -4f, ArmL = new Vector3(-0.02f, 1.02f, -0.16f),
                        TwistL = -20f, OpenL = 0.7f, ArmR = new Vector3(-0.1455f, 1.0978f, 0.6042f), TwistR = 8.7f, WristR = 45.28f,
                        ElbowR = new Vector3(0.9716f, 0.2119f, 0.1049f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.36f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };
            // Twin Fang 2: lifted over the left shoulder and cut down across to the right hip, crossing the first (an X); held, then the guard
            var fang2 = new AttackMove
            {
                Name = "Twin Fang 2", Limb = StrikeLimb.HandR, Hit = 0.09f, Streak = new Vector2(0.05f, 0.18f), Length = 0.46f, Big = true,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.14f), RootYaw = -26f, HipsPos = new Vector3(0f, -0.18f, 0f), HipsYaw = -6.5f,
                        HipsPitch = 4f, TorsoYaw = -12f, TorsoPitch = 16f, HeadPitch = -4f, ArmL = new Vector3(-0.02f, 1.02f, -0.16f),
                        TwistL = -20f, OpenL = 0.7f, ArmR = new Vector3(-0.1455f, 1.0978f, 0.6042f), TwistR = 8.7f, WristR = 45.28f,
                        ElbowR = new Vector3(0.9716f, 0.2119f, 0.1049f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.05f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.14f), RootYaw = -30f, HipsPos = new Vector3(0f, -0.16f, 0f), HipsYaw = -7.5f,
                        HipsPitch = 4f, TorsoYaw = -16f, TorsoPitch = 4f, HeadPitch = -8f, ArmL = new Vector3(-0.1f, 1.3f, 0.32f),
                        TwistL = -20f, OpenL = 0.55f, ArmR = new Vector3(-0.1924f, 1.6885f, 0.5259f), TwistR = -80.09f,
                        WristR = 33.21f, ElbowR = new Vector3(0.9841f, -0.0506f, 0.1704f), LegL = new Vector3(-0.24f, 0.105f, 0.44f),
                        FootYawL = 10f, LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.09f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.18f), RootYaw = 6f, HipsPos = new Vector3(0f, -0.16f, 0f), HipsYaw = 1.5f,
                        HipsPitch = 4f, TorsoYaw = 1.8f, TorsoPitch = 12f, HeadPitch = -4f, ArmL = new Vector3(-0.34f, 1.22f, 0.04f),
                        TwistL = -25f, OpenL = 0.75f, ArmR = new Vector3(0.2871f, 1.4281f, 0.7305f), TwistR = -159.32f,
                        WristR = 36.55f, ElbowR = new Vector3(0.1082f, -0.978f, 0.1782f), LegL = new Vector3(-0.24f, 0.105f, 0.44f),
                        FootYawL = 10f, LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.18f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.18f), RootYaw = 28f, HipsPos = new Vector3(0f, -0.18f, 0f), HipsYaw = 7f,
                        HipsPitch = 4f, TorsoYaw = 12f, TorsoPitch = 18f, HeadPitch = -4f, ArmL = new Vector3(-0.36f, 1.28f, 0.16f),
                        TwistL = -25f, OpenL = 0.75f, ArmR = new Vector3(0.4906f, 1.0905f, 0.2772f), TwistR = -125.51f,
                        WristR = 25.34f, ElbowR = new Vector3(-0.3256f, -0.8731f, -0.3629f), LegL = new Vector3(-0.24f, 0.105f, 0.44f),
                        FootYawL = 10f, LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.18f), RootYaw = 28f, HipsPos = new Vector3(0f, -0.18f, 0f), HipsYaw = 7f,
                        HipsPitch = 4f, TorsoYaw = 12f, TorsoPitch = 18f, HeadPitch = -4f, ArmL = new Vector3(-0.36f, 1.28f, 0.16f),
                        TwistL = -25f, OpenL = 0.75f, ArmR = new Vector3(0.4906f, 1.0905f, 0.2772f), TwistR = -125.51f,
                        WristR = 25.34f, ElbowR = new Vector3(-0.3256f, -0.8731f, -0.3629f), LegL = new Vector3(-0.24f, 0.105f, 0.44f),
                        FootYawL = 10f, LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.46f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };
            // Quartet Edge 1: up past the right side and across the top of the square, right to left
            var quartet1 = new AttackMove
            {
                Name = "Quartet Edge 1", Limb = StrikeLimb.HandR, Hit = 0.09f, Streak = new Vector2(0.05f, 0.15f), Length = 0.32f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.04f), RootYaw = 26f, HipsPos = new Vector3(0f, -0.28f, 0f), HipsYaw = 6.5f,
                        HipsPitch = 12f, TorsoYaw = 8f, TorsoPitch = 24f, HeadPitch = -14f, ArmL = new Vector3(-0.3f, 1.3f, 0.66f),
                        TwistL = -40f, OpenL = 0.95f, ArmR = new Vector3(0.3328f, 0.9041f, 0.0566f), TwistR = -0.81f, WristR = 17.93f,
                        ElbowR = new Vector3(0.581f, -0.6604f, -0.4757f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.025f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 24f, HipsPos = new Vector3(0f, -0.22f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 9f,
                        TorsoPitch = 14f, HeadPitch = -10f, ArmL = new Vector3(-0.36f, 1.16f, 0.3f), TwistL = -25f, OpenL = 0.8f,
                        ArmR = new Vector3(0.4864f, 1.2368f, 0.1685f), TwistR = -57.84f, WristR = 16.27f,
                        ElbowR = new Vector3(0.6813f, -0.7044f, -0.1991f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.05f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 26f, HipsPos = new Vector3(0f, -0.16f, 0f), HipsYaw = 6.5f, HipsPitch = 4f, TorsoYaw = 10f,
                        TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.42f, 1.12f, 0.16f), TwistL = -20f, OpenL = 0.7f,
                        ArmR = new Vector3(0.5109f, 1.6957f, 0.1019f), TwistR = -138.93f, WristR = -14.28f,
                        ElbowR = new Vector3(0.8402f, -0.5203f, 0.1528f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.09f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.1f), HipsPos = new Vector3(0f, -0.14f, 0f), HipsPitch = 4f, TorsoPitch = 6f,
                        HeadPitch = -6f, ArmL = new Vector3(-0.36f, 1.28f, 0.02f), TwistL = -30f, OpenL = 0.8f,
                        ArmR = new Vector3(0.547f, 1.6023f, 0.5293f), TwistR = -48.2f, WristR = 33.72f,
                        ElbowR = new Vector3(0.5544f, 0.4663f, -0.6894f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.15f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.12f), RootYaw = -24f, HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -6f,
                        HipsPitch = 4f, TorsoYaw = -10f, TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.1f, 1.1f, -0.12f),
                        TwistL = -20f, OpenL = 0.7f, ArmR = new Vector3(-0.1938f, 1.6754f, 0.5729f), TwistR = 2.51f, WristR = 31.7f,
                        ElbowR = new Vector3(0.9664f, -0.0435f, 0.2534f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.32f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };
            // Quartet Edge 2: down the left side
            var quartet2 = new AttackMove
            {
                Name = "Quartet Edge 2", Limb = StrikeLimb.HandR, Hit = 0.07f, Streak = new Vector2(0.04f, 0.13f), Length = 0.3f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.12f), RootYaw = -24f, HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -6f,
                        HipsPitch = 4f, TorsoYaw = -10f, TorsoPitch = 6f, HeadPitch = -6f, ArmL = new Vector3(-0.1f, 1.1f, -0.12f),
                        TwistL = -20f, OpenL = 0.7f, ArmR = new Vector3(-0.1938f, 1.6754f, 0.5729f), TwistR = 2.51f, WristR = 31.7f,
                        ElbowR = new Vector3(0.9664f, -0.0435f, 0.2534f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.04f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.12f), RootYaw = -26f, HipsPos = new Vector3(0f, -0.14f, 0f), HipsYaw = -6.5f,
                        HipsPitch = 4f, TorsoYaw = -14f, TorsoPitch = 2f, HeadPitch = -8f, ArmL = new Vector3(-0.1f, 1.2f, 0.3f),
                        TwistL = -20f, OpenL = 0.55f, ArmR = new Vector3(-0.1229f, 1.7598f, 0.5291f), TwistR = 14.8f, WristR = 46.32f,
                        ElbowR = new Vector3(0.1875f, -0.7467f, 0.6381f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.07f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.14f), RootYaw = -12f, HipsPos = new Vector3(0f, -0.16f, 0f), HipsYaw = -3f,
                        HipsPitch = 4f, TorsoYaw = -6f, TorsoPitch = 14f, HeadPitch = -4f, ArmL = new Vector3(-0.12f, 1.05f, -0.12f),
                        TwistL = -20f, OpenL = 0.7f, ArmR = new Vector3(-0.063f, 1.6283f, 0.732f), TwistR = 97.53f, WristR = 16.02f,
                        ElbowR = new Vector3(0.973f, 0.2287f, 0.0311f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.13f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.14f), RootYaw = -6f, HipsPos = new Vector3(0f, -0.2f, 0f), HipsYaw = -1.5f,
                        HipsPitch = 4f, TorsoYaw = -2f, TorsoPitch = 20f, HeadPitch = -4f, ArmL = new Vector3(-0.12f, 1.02f, -0.1f),
                        TwistL = -20f, OpenL = 0.7f, ArmR = new Vector3(0.1252f, 1.053f, 0.5914f), TwistR = 118.71f, WristR = 43.05f,
                        ElbowR = new Vector3(0.9851f, 0.1294f, 0.113f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.3f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };
            // Quartet Edge 3: across the bottom, left to right
            var quartet3 = new AttackMove
            {
                Name = "Quartet Edge 3", Limb = StrikeLimb.HandR, Hit = 0.08f, Streak = new Vector2(0.04f, 0.14f), Length = 0.32f,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.14f), RootYaw = -6f, HipsPos = new Vector3(0f, -0.2f, 0f), HipsYaw = -1.5f,
                        HipsPitch = 4f, TorsoYaw = -2f, TorsoPitch = 20f, HeadPitch = -4f, ArmL = new Vector3(-0.12f, 1.02f, -0.1f),
                        TwistL = -20f, OpenL = 0.7f, ArmR = new Vector3(0.1252f, 1.053f, 0.5914f), TwistR = 118.71f, WristR = 43.05f,
                        ElbowR = new Vector3(0.9851f, 0.1294f, 0.113f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.04f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.14f), RootYaw = -28f, HipsPos = new Vector3(0f, -0.22f, 0f), HipsYaw = -7f,
                        HipsPitch = 4f, TorsoYaw = -12f, TorsoPitch = 22f, HeadPitch = -4f, ArmL = new Vector3(-0.12f, 1.05f, 0.3f),
                        TwistL = -20f, OpenL = 0.6f, ArmR = new Vector3(-0.1902f, 1.1163f, 0.5823f), TwistR = 23.87f, WristR = 29.7f,
                        ElbowR = new Vector3(0.9432f, -0.3323f, -0.0028f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.08f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.16f), RootYaw = 2f, HipsPos = new Vector3(0f, -0.24f, 0f), HipsYaw = 0.5f,
                        HipsPitch = 4f, TorsoYaw = 0.6f, TorsoPitch = 24f, HeadPitch = -4f, ArmL = new Vector3(-0.36f, 1.18f, -0.04f),
                        TwistL = -30f, OpenL = 0.8f, ArmR = new Vector3(-0.0584f, 1.1388f, 0.615f), TwistR = -85.3f, WristR = 25.04f,
                        ElbowR = new Vector3(0.0793f, -0.9936f, -0.0803f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.14f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.16f), RootYaw = 28f, HipsPos = new Vector3(0f, -0.24f, 0f), HipsYaw = 7f,
                        HipsPitch = 4f, TorsoYaw = 12f, TorsoPitch = 24f, HeadPitch = -4f, ArmL = new Vector3(-0.4f, 1.24f, 0.1f),
                        TwistL = -30f, OpenL = 0.8f, ArmR = new Vector3(0.5429f, 1.0962f, 0.3301f), TwistR = -120.5f, WristR = -5.57f,
                        ElbowR = new Vector3(0.2476f, -0.9565f, -0.1544f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.32f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };
            // Quartet Edge 4: up the right side, the launcher; held overhead, the blade brought down in front, then the guard
            var quartet4 = new AttackMove
            {
                Name = "Quartet Edge 4", Limb = StrikeLimb.HandR, Hit = 0.09f, Streak = new Vector2(0.04f, 0.18f), Length = 0.58f, Big = true,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.16f), RootYaw = 28f, HipsPos = new Vector3(0f, -0.24f, 0f), HipsYaw = 7f,
                        HipsPitch = 4f, TorsoYaw = 12f, TorsoPitch = 24f, HeadPitch = -4f, ArmL = new Vector3(-0.4f, 1.24f, 0.1f),
                        TwistL = -30f, OpenL = 0.8f, ArmR = new Vector3(0.5429f, 1.0962f, 0.3301f), TwistR = -120.5f, WristR = -5.57f,
                        ElbowR = new Vector3(0.2476f, -0.9565f, -0.1544f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.04f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.16f), RootYaw = 24f, HipsPos = new Vector3(0f, -0.26f, 0f), HipsYaw = 6f,
                        HipsPitch = 4f, TorsoYaw = 10f, TorsoPitch = 26f, HeadPitch = -4f, ArmL = new Vector3(-0.34f, 1.2f, 0.16f),
                        TwistL = -30f, OpenL = 0.8f, ArmR = new Vector3(0.4359f, 0.9959f, 0.3489f), TwistR = -140.49f, WristR = -0.54f,
                        ElbowR = new Vector3(-0.5069f, -0.808f, -0.3002f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.09f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.2f), RootYaw = 14f, HipsPos = new Vector3(0f, -0.18f, 0f), HipsYaw = 3.5f,
                        HipsPitch = 4f, TorsoYaw = 6f, TorsoPitch = 8f, HeadPitch = -12f, ArmL = new Vector3(-0.3f, 1.1f, -0.08f),
                        TwistL = -25f, OpenL = 0.75f, ArmR = new Vector3(0.4199f, 1.4673f, 0.6451f), TwistR = -87.07f, WristR = 43.43f,
                        ElbowR = new Vector3(0.9485f, -0.304f, 0.0896f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.18f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.22f), RootYaw = 10f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 2.5f,
                        HipsPitch = 4f, TorsoYaw = 4f, TorsoPitch = -8f, HeadPitch = -26f, ArmL = new Vector3(-0.36f, 1f, 0f),
                        TwistL = -25f, OpenL = 0.75f, ArmR = new Vector3(0.2811f, 1.9971f, 0.3363f), TwistR = -119.55f, WristR = 7.72f,
                        ElbowR = new Vector3(0.9871f, -0.1108f, 0.1159f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.34f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.22f), RootYaw = 10f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 2.5f,
                        HipsPitch = 4f, TorsoYaw = 4f, TorsoPitch = -8f, HeadPitch = -26f, ArmL = new Vector3(-0.36f, 1f, 0f),
                        TwistL = -25f, OpenL = 0.75f, ArmR = new Vector3(0.2811f, 1.9971f, 0.3363f), TwistR = -119.55f, WristR = 7.72f,
                        ElbowR = new Vector3(0.9871f, -0.1108f, 0.1159f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.46f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.12f), RootYaw = 6f, HipsPos = new Vector3(0f, -0.12f, 0f), HipsYaw = 1.5f,
                        HipsPitch = 4f, TorsoYaw = 2f, TorsoPitch = 6f, HeadPitch = -8f, ArmL = new Vector3(-0.22f, 1.2f, 0.3f),
                        TwistL = -15f, OpenL = 0.7f, ArmR = new Vector3(0.2867f, 1.3389f, 0.5558f), TwistR = -70.25f, WristR = 26.57f,
                        ElbowR = new Vector3(0.8132f, -0.5731f, -0.1013f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.58f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };
            // Comet Thrust: from the coiled pre-motion the body launches, the arm drives the blade straight through and the lunge is held through the dash
            var comet = new AttackMove
            {
                Name = "Comet Thrust", Limb = StrikeLimb.HandR, Hit = 0.12f, Streak = new Vector2(0.05f, 0.3f), Length = 0.8f, Big = true,
                Keys = new[]
                {
                    K(0f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, -0.08f), RootYaw = 26f, HipsPos = new Vector3(0f, -0.34f, 0f), HipsYaw = 6.5f,
                        HipsPitch = 12f, TorsoYaw = 8f, TorsoPitch = 30f, HeadPitch = -18f, ArmL = new Vector3(-0.3f, 1.3f, 0.7f),
                        TwistL = -40f, OpenL = 0.95f, ArmR = new Vector3(0.3317f, 0.8475f, 0.0056f), TwistR = 1.15f, WristR = 15.79f,
                        ElbowR = new Vector3(0.556f, -0.6859f, -0.4695f), LegL = new Vector3(-0.24f, 0.105f, 0.44f), FootYawL = 10f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f,
                    }),
                    K(0.05f, KeyEase.In, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.1f), RootYaw = 10f, HipsPos = new Vector3(0f, -0.28f, 0f), HipsYaw = 2.5f,
                        HipsPitch = 12f, TorsoYaw = 3f, TorsoPitch = 24f, HeadPitch = -14f, ArmL = new Vector3(-0.36f, 1.2f, -0.1f),
                        TwistL = -30f, OpenL = 0.85f, ArmR = new Vector3(0.3595f, 0.9628f, 0.501f), TwistR = -17.18f, WristR = 40.02f,
                        ElbowR = new Vector3(0.4396f, -0.8661f, -0.2379f), LegL = new Vector3(-0.22f, 0.2f, 0.62f), FootYawL = 8f,
                        LegR = new Vector3(0.3f, 0.105f, -0.3f), FootYawR = 44f, FootPitchR = 20f,
                    }),
                    K(0.12f, KeyEase.Snap, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.525f), RootYaw = -12f, HipsPos = new Vector3(0f, -0.235f, 0f), HipsYaw = -3f,
                        HipsPitch = 8f, TorsoYaw = -3.6f, TorsoPitch = 19f, HeadPitch = -12f, ArmL = new Vector3(-0.42f, 1.18f, -0.2f),
                        TwistL = -35f, OpenL = 0.9f, ArmR = new Vector3(0.1364f, 1.2076f, 1.2206f), TwistR = -69.73f, WristR = 50f,
                        ElbowR = new Vector3(0.4164f, -0.9092f, -0.0003f), LegL = new Vector3(-0.21f, 0.105f, 0.91f), FootYawL = 4f,
                        LegR = new Vector3(0.25f, 0.105f, -0.22f), FootYawR = 26f, FootPitchR = 28f,
                    }),
                    K(0.46f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.525f), RootYaw = -12f, HipsPos = new Vector3(0f, -0.235f, 0f), HipsYaw = -3f,
                        HipsPitch = 8f, TorsoYaw = -3.6f, TorsoPitch = 19f, HeadPitch = -12f, ArmL = new Vector3(-0.42f, 1.18f, -0.2f),
                        TwistL = -35f, OpenL = 0.9f, ArmR = new Vector3(0.1364f, 1.2076f, 1.2206f), TwistR = -69.73f, WristR = 50f,
                        ElbowR = new Vector3(0.4164f, -0.9092f, -0.0003f), LegL = new Vector3(-0.21f, 0.105f, 0.91f), FootYawL = 4f,
                        LegR = new Vector3(0.25f, 0.105f, -0.22f), FootYawR = 26f, FootPitchR = 28f,
                    }),
                    K(0.64f, KeyEase.Smooth, new AttackPose
                    {
                        RootPos = new Vector3(0f, 0f, 0.2625f), RootYaw = 2f, HipsPos = new Vector3(0f, -0.1675f, 0f), HipsYaw = 1.5f,
                        HipsPitch = 6f, TorsoYaw = 0.2f, TorsoPitch = 13.5f, HeadPitch = -8f, ArmL = new Vector3(-0.29f, 1.27f, 0.08f),
                        TwistL = -22.5f, OpenL = 0.75f, ArmR = new Vector3(0.2347f, 1.1538f, 0.669f), TwistR = -35.46f,
                        WristR = 23.07f, ElbowR = new Vector3(0.3449f, -0.7541f, -0.3764f), LegL = new Vector3(-0.2f, 0.22f, 0.52f),
                        FootYawL = 8f, LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 31f, FootPitchR = 14f,
                    }),
                    K(0.8f, KeyEase.Smooth, new AttackPose
                    {
                        RootYaw = 16f, HipsPos = new Vector3(0f, -0.1f, 0f), HipsYaw = 6f, HipsPitch = 4f, TorsoYaw = 4f,
                        TorsoPitch = 8f, HeadPitch = -4f, ArmL = new Vector3(-0.16f, 1.36f, 0.36f), TwistL = -10f, OpenL = 0.6f,
                        ArmR = new Vector3(0.333f, 1.1f, 0.1174f), TwistR = -1.19f, WristR = -3.86f,
                        ElbowR = new Vector3(0.2734f, -0.5991f, -0.7525f), LegL = new Vector3(-0.19f, 0.105f, 0.26f), FootYawL = 12f,
                        LegR = new Vector3(0.23f, 0.105f, -0.22f), FootYawR = 36f,
                    }),
                },
            };
            var heavy = new HeavyAttack { Name = "Sword pre-motion", Limb = StrikeLimb.HandR, WindUp = windup, Coiled = coiled, Swing = comet };
            return new BasicMoveset
            {
                Id = SwordId, Name = "Sword", Guard = guard, Moves = new[] { slash1, slash2, slash3, thrust }, Heavy = heavy,
                Charge = rush.Charge, Surge = rush.Surge, Sweep = TechniquePoses.Get("swordSweep"), Spike = TechniquePoses.Get("swordSpike"),
                Skills = new[] { fang1, fang2, quartet1, quartet2, quartet3, quartet4, comet },
            };
        }
    }

    /// <summary>Poses the rig to an <see cref="AttackPose"/> (port of the Attack Bench's applyPose). Writes model rotations only.</summary>
    public static class AttackPoseSolver
    {
        // the base body's torso round the spine (measured, 2.3 m design metres) plus room for the fist beyond the wrist
        private const float TorsoSide = 0.19f, TorsoFront = 0.135f, TorsoBack = 0.12f, FistRoom = 0.07f;

        private static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// How much of the torso's girth there is at u along the spine (0 hips → 1 neck): full in between, fading to nothing over the
        /// first 10 % and the last 15 %. The cylinder used to stop dead at the neck, so a fist at chin height (the run's) was shoved
        /// sideways one frame and left alone the next, and the elbow jumped with it.
        /// </summary>
        private static float Girth(float u) => Smooth(0f, 0.1f, u) * Smooth(1f, 0.85f, u);

        /// <summary>
        /// Moves a wrist target out of the torso: an elliptic cylinder round the posed spine (hips → neck) in the chest's frame.
        /// Every pose and every blend between poses goes through this, so a fist can never sink into the chest or stomach.
        /// </summary>
        public static Vector3 KeepOutOfTorso(CharacterRig rig, Vector3 target, float hs) => KeepOutOfTorsoRoom(rig, target, FistRoom, hs);

        /// <summary>Is p inside the torso (the elliptic cylinder of <see cref="KeepOutOfTorso"/>) grown by room (design metres)?</summary>
        public static bool InsideTorso(CharacterRig rig, Vector3 p, float room, float hs)
        {
            Vector3 a = rig.ModelPosition(CharacterBone.Hips), b = rig.ModelPosition(CharacterBone.Neck), axis = b - a;
            float len2 = axis.sqrMagnitude;
            if (len2 < 1e-6f) return false;
            float u = Vector3.Dot(p - a, axis) / len2;
            // the girth fades out just past the hips and the neck (an edge here made the elbow step)
            float g = Smooth(-0.05f, 0.05f, u) * Smooth(1.05f, 0.9f, u);
            if (g <= 0f) return false;
            Vector3 o = Quaternion.Inverse(rig.GetModelRotation(CharacterBone.Chest)) * (p - (a + axis * u));
            float rx = (TorsoSide + room) * hs * g, rz = ((o.z >= 0f ? TorsoFront : TorsoBack) + room) * hs * g;
            return (o.x / rx) * (o.x / rx) + (o.z / rz) * (o.z / rz) < 1f;
        }

        /// <summary>
        /// Turns a towards b round <paramref name="axis"/> (both perpendicular to it) by t: an even swing. A plain lerp between two
        /// far-apart aims barely moves and then flips through the middle in a frame (the heavy's elbow whipped up from the guard).
        /// Almost opposite, it goes round by <paramref name="outside"/> (the outside of the arm), not through the body.
        /// </summary>
        private static Vector3 TurnTowards(Vector3 a, Vector3 b, float t, Vector3 axis, Vector3 outside)
        {
            float ang = Mathf.Atan2(Vector3.Dot(axis, Vector3.Cross(a, b)), Mathf.Clamp(Vector3.Dot(a, b), -1f, 1f)) * Mathf.Rad2Deg;
            if (Mathf.Abs(ang) > 150f)
            {
                float alt = ang - Mathf.Sign(ang) * 360f;
                if (Vector3.Dot(Quaternion.AngleAxis(alt * 0.5f, axis) * a, outside) > Vector3.Dot(Quaternion.AngleAxis(ang * 0.5f, axis) * a, outside)) ang = alt;
            }
            return (Quaternion.AngleAxis(ang * t, axis) * a).normalized;
        }

        /// <summary>
        /// Where the elbow points (a pole for the hinge IK). The rest stance's elbow aim carried along with the arm's swing
        /// (<see cref="CharacterRig.RestArm"/>), so a swinging arm doesn't roll about itself and wring the shoulder; for big
        /// raises (70°-120° from rest and beyond: guard, fist at the chin) it blends to down, out and a little back in the chest's
        /// frame. A pose's own elbow aim (<paramref name="hint"/>, <see cref="AttackPose.ElbowL"/> / <see cref="AttackPose.ElbowR"/>
        /// in the chest's frame, its length the weight) overrides that, turned to round the arm (<see cref="TurnTowards"/>). If the
        /// elbow would sink into the torso (the run's fist under the chin with the body leant far forward), it swings round to the
        /// outside just far enough to clear it (found in tenths, then halved down to the edge, so it slides instead of stepping).
        /// </summary>
        public static Vector3 ElbowPole(CharacterRig rig, int side, Vector3 shoulder, Vector3 fist, Quaternion chest, float hs, Vector3 hint = default)
        {
            var ua = (CharacterBone)CharacterBones.Side(CharacterBone.LeftUpperArm, side);
            float l1 = rig.BindLocal(ua + 1).magnitude, l2 = rig.BindLocal(ua + 2).magnitude;
            Vector3 to = fist - shoulder;
            float dist = Mathf.Clamp(to.magnitude, Mathf.Abs(l1 - l2) + 1e-3f, l1 + l2 - 1e-3f);
            Vector3 dir = to.sqrMagnitude > 1e-10f ? to.normalized : Vector3.down;
            Vector3 Perp(Vector3 v) { Vector3 w = Vector3.ProjectOnPlane(v, dir); return w.sqrMagnitude < 1e-6f ? Vector3.zero : w.normalized; }
            Vector3 outward = Perp(chest * new Vector3(side, -0.25f, 0f));
            if (outward == Vector3.zero) outward = Perp(chest * Vector3.down);
            Vector3 chestPole = Perp(chest * new Vector3(side * 0.5f, -0.7f, -0.25f));
            if (chestPole == Vector3.zero) chestPole = outward;
            rig.RestArm(side, out Vector3 restDir, out Vector3 restElbow);
            restDir = chest * restDir;
            Vector3 carried = Perp(Quaternion.FromToRotation(restDir, dir) * (chest * restElbow));
            if (carried == Vector3.zero) carried = chestPole;
            float swing = Vector3.Angle(restDir, dir);
            float tb = Mathf.Clamp01((swing - 70f) / 50f);
            Vector3 basePole = Vector3.Lerp(carried, chestPole, tb * tb * (3f - 2f * tb)).normalized;
            if (basePole == Vector3.zero) basePole = chestPole;
            float hw = hint.magnitude;
            if (hw > 1e-4f)
            {
                Vector3 aim = Perp(chest * hint);
                if (aim != Vector3.zero) basePole = TurnTowards(basePole, aim, Mathf.Min(1f, hw), dir, outward);
            }
            float angA = Mathf.Acos(Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f));
            Vector3 along = dir * (Mathf.Cos(angA) * l1);
            float off = Mathf.Sin(angA) * l1;
            bool Sinks(float t) => InsideTorso(rig, shoulder + along + TurnTowards(basePole, outward, t, dir, outward) * off, 0.05f, hs);
            float lo = 0f, hi = -1f;
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                if (!Sinks(t)) { hi = t; break; }
                lo = t;
            }
            if (hi > 0f)
                for (int k = 0; k < 6; k++)
                {
                    float m = (lo + hi) * 0.5f;
                    if (Sinks(m)) lo = m; else hi = m;
                }
            return shoulder + TurnTowards(basePole, outward, hi < 0f ? 1f : hi, dir, outward) * hs;
        }

        // the fist, measured on the base body: centre 7 cm past the wrist joint in the hand's frame, ~5.5 cm round (+1 cm margin)
        private static readonly Vector3 FistLocal = new(0.025f, -0.069f, 0.017f);
        private const float FistRadius = 0.065f;

        /// <summary>Centre of a posed fist (model space).</summary>
        public static Vector3 FistCentre(CharacterRig rig, int side, float hs)
        {
            var hand = (CharacterBone)CharacterBones.Side(CharacterBone.LeftHand, side);
            return rig.ModelPosition(hand) + rig.GetModelRotation(hand) * (new Vector3(side * FistLocal.x, FistLocal.y, FistLocal.z) * hs);
        }

        /// <summary>
        /// How far a fist centre must move to clear the body: the shoulder girdle (an ellipsoid round the posed shoulders and upper
        /// chest, 0.27 wide, 0.14 high, 0.14 / 0.13 deep, which the torso cylinder is too narrow for) and the torso cylinder. Zero
        /// when clear. The guard fist used to sink up to 5 cm into the front of its own shoulder during punches. A fist is let out
        /// through the girdle's front, so a guard stays in front of the chest instead of flying out wide; only well behind the
        /// shoulders' plane does it go out along the ellipsoid's radius (back / up / out), blended in between. The plain
        /// front-or-back choice flipped the run's fist at the chin (over the top of the leaning shoulders) to behind the neck and
        /// back every stride, the arm wringing round with it.
        /// </summary>
        public static Vector3 FistClearance(CharacterRig rig, Vector3 c, float hs)
        {
            Quaternion chest = rig.GetModelRotation(CharacterBone.UpperChest);
            Vector3 mid = (rig.ModelPosition(CharacterBone.LeftUpperArm) + rig.ModelPosition(CharacterBone.RightUpperArm)) * 0.5f
                          + chest * (new Vector3(0f, -0.02f, 0.02f) * hs);
            Vector3 o = Quaternion.Inverse(chest) * (c - mid);
            float ax = (0.27f + FistRadius) * hs, ay = (0.14f + FistRadius) * hs, az = ((o.z >= 0f ? 0.14f : 0.13f) + FistRadius) * hs;
            float s = (o.x / ax) * (o.x / ax) + (o.y / ay) * (o.y / ay) + (o.z / az) * (o.z / az);
            Vector3 push = Vector3.zero;
            if (s < 1f)
            {
                float zFront = Mathf.Sqrt(Mathf.Max(0f, 1f - (o.x / ax) * (o.x / ax) - (o.y / ay) * (o.y / ay))) * (0.14f + FistRadius) * hs;
                Vector3 front = new Vector3(0f, 0f, zFront - o.z), radial = o * (1f / Mathf.Sqrt(Mathf.Max(s, 1e-6f)) - 1f);
                push = chest * Vector3.Lerp(radial, front, Smooth(-0.6f * az, -0.2f * az, o.z));
            }
            Vector3 p = c + push;
            return push + (KeepOutOfTorsoRoom(rig, p, FistRadius, hs) - p);
        }

        private static Vector3 KeepOutOfTorsoRoom(CharacterRig rig, Vector3 target, float room, float hs)
        {
            Vector3 a = rig.ModelPosition(CharacterBone.Hips), b = rig.ModelPosition(CharacterBone.Neck), axis = b - a;
            float len2 = axis.sqrMagnitude;
            if (len2 < 1e-6f) return target;
            float u = Vector3.Dot(target - a, axis) / len2;
            float g = Girth(u);
            if (g <= 0f) return target;
            Vector3 c = a + axis * u;
            Quaternion chest = rig.GetModelRotation(CharacterBone.Chest);
            Vector3 o = Quaternion.Inverse(chest) * (target - c);
            float rx = (TorsoSide + room) * hs * g, rz = ((o.z >= 0f ? TorsoFront : TorsoBack) + room) * hs * g;
            float k = (o.x / rx) * (o.x / rx) + (o.z / rz) * (o.z / rz);
            if (k >= 1f) return target;
            if (k < 1e-6f) o = new Vector3(0f, o.y, rz);
            else { float s = 1f / Mathf.Sqrt(k); o.x *= s; o.z *= s; }
            return c + chest * o;
        }

        /// <summary>
        /// Arm IK with the body in the way: collarbone follows, hinge IK from the posed shoulder, then the fist is checked against
        /// the shoulders and torso (<see cref="FistClearance"/>) and moved out and solved again (up to three passes).
        /// <paramref name="elbowHint"/> = the pose's own elbow aim (chest frame, zero = the solver's).
        /// </summary>
        private static void SolveArm(CharacterRig rig, int side, Vector3 fist, Quaternion chest, float weight, float hs, Quaternion? clavicleFrom, Vector3 elbowHint = default)
        {
            var sh = (CharacterBone)CharacterBones.Side(CharacterBone.LeftShoulder, side);
            var ua = sh + 1;
            Quaternion armU = rig.GetModelRotation(ua), armM = rig.GetModelRotation(ua + 1), armE = rig.GetModelRotation(ua + 2);
            for (int pass = 0; pass < 3; pass++)
            {
                if (clavicleFrom.HasValue) rig.SetModelRotation(sh, clavicleFrom.Value); else rig.Inherit(sh);
                Quaternion before = rig.GetModelRotation(sh);
                rig.FollowArm(side, fist - rig.ModelPosition(ua));
                rig.SetModelRotation(sh, Quaternion.Slerp(before, rig.GetModelRotation(sh), weight));
                // the arm starts each pass from the same rotations, so a partial weight blends from the incoming pose
                rig.SetModelRotation(ua, armU); rig.SetModelRotation(ua + 1, armM); rig.SetModelRotation(ua + 2, armE);
                Vector3 shoulder = rig.ModelPosition(ua);
                rig.SolveTwoBoneHinged(ua, fist, ElbowPole(rig, side, shoulder, fist, chest, hs, elbowHint), weight, Vector3.back);
                Vector3 push = FistClearance(rig, FistCentre(rig, side, hs), hs);
                if (push.magnitude < 0.002f * hs) break;
                fist += push * 1.15f;
            }
        }

        /// <summary>
        /// Where the knee points: the front of the leg, wherever the foot is (in front, under the hip or kicked up behind), turned
        /// with the foot's yaw. The old pole (in front of and above the foot) sat above the hip when the run threw a foot up behind,
        /// and the knee bent backwards.
        /// </summary>
        public static Vector3 KneePole(Vector3 hip, Vector3 foot, float footYaw, float hs)
        {
            Vector3 dir = (foot - hip).normalized, right = Quaternion.AngleAxis(footYaw, Vector3.up) * Vector3.right;
            Vector3 n = Vector3.Cross(dir, right);
            if (n.sqrMagnitude < 1e-6f) n = Quaternion.AngleAxis(footYaw, Vector3.up) * Vector3.forward;
            return (hip + foot) * 0.5f + n.normalized * (0.5f * hs);
        }

        /// <summary>
        /// One arm to a fist target (model space) over whatever pose the rig is in: kept out of the torso, the collarbone follows,
        /// hinge IK from the posed shoulder with <see cref="ElbowPole"/>. For the older action poses (block, charge, heavy, blast,
        /// beam, surge), which used the plain two-bone IK from the bind shoulder and could twist the forearm.
        /// </summary>
        public static void ArmTo(CharacterRig rig, int side, Vector3 target, float weight, float hs)
        {
            if (weight <= 0f) return;
            var sh = (CharacterBone)CharacterBones.Side(CharacterBone.LeftShoulder, side);
            Quaternion chest = rig.GetModelRotation(CharacterBone.UpperChest);
            Vector3 fist = KeepOutOfTorso(rig, target, hs);
            SolveArm(rig, side, fist, chest, weight, hs, rig.GetModelRotation(sh));
            rig.SetFingerCurl(side, 1f);
        }

        /// <summary>
        /// The axis a hand bends sideways about (<see cref="AttackPose.WristL"/>), in the hand's own (bind) frame: square to the
        /// thumb and the forearm, turned so + takes the thumb side towards the forearm's far end (towards the little finger).
        /// </summary>
        public static Vector3 WristAxis(CharacterRig rig, int side)
        {
            var hand = (CharacterBone)CharacterBones.Side(CharacterBone.LeftHand, side);
            var thumb = (CharacterBone)CharacterBones.Side(CharacterBone.LeftThumbProximal, side);
            Vector3 fore = rig.BindLocal(hand).normalized;
            Vector3 up = Vector3.ProjectOnPlane(rig.BindLocal(thumb), fore).normalized;
            return Vector3.Cross(up, fore).normalized;
        }

        /// <summary>One leg to a foot target (model space) with <see cref="KneePole"/>, over the current pose.</summary>
        public static void LegTo(CharacterRig rig, int side, Vector3 target, float weight, float hs)
        {
            if (weight <= 0f) return;
            var ul = (CharacterBone)CharacterBones.Side(CharacterBone.LeftUpperLeg, side);
            rig.SolveTwoBoneHinged(ul, target, KneePole(rig.ModelPosition(ul), target, 0f, hs), weight, Vector3.forward);
        }

        /// <summary>
        /// Overwrites the rig with the attack pose. <paramref name="hs"/> = rig height / 2.3 (design scale). The root offset / turn
        /// is NOT applied here (the caller moves Graphics/Model); limb targets are converted from attack space with it.
        /// </summary>
        public static void Apply(CharacterRig rig, AttackPose P, float hs)
        {
            Quaternion RQ = P.RootRotation, RQi = Quaternion.Inverse(RQ);
            Vector3 RP = P.RootPos * hs;
            Vector3 ToModel(Vector3 a) => RQi * (a * hs - RP);

            // hips + torso (the turn spread over three spine bones)
            rig[CharacterBone.Hips].localPosition = rig.BindLocal(CharacterBone.Hips) + P.HipsPos * hs;
            Quaternion H = Quaternion.AngleAxis(P.HipsYaw, Vector3.up) * Quaternion.AngleAxis(P.HipsPitch, Vector3.right) * Quaternion.AngleAxis(P.HipsRoll, Vector3.forward);
            rig.SetModelRotation(CharacterBone.Hips, H);
            Quaternion T(float f) => Quaternion.AngleAxis(P.TorsoYaw * f, Vector3.up) * Quaternion.AngleAxis(P.TorsoPitch * f, Vector3.right) * Quaternion.AngleAxis(P.TorsoRoll * f, Vector3.forward);
            rig.SetModelRotation(CharacterBone.Spine, H * T(0.35f));
            rig.SetModelRotation(CharacterBone.Chest, H * T(0.7f));
            rig.SetModelRotation(CharacterBone.UpperChest, H * T(1f));
            Quaternion chest = rig.GetModelRotation(CharacterBone.UpperChest);

            // head looks along the attack direction, at most 55° from the chest
            float chestYaw = P.HipsYaw + P.TorsoYaw;
            float headYaw = chestYaw + Mathf.Clamp(P.HeadYaw - P.RootYaw - chestYaw, -55f, 55f);
            Quaternion head = Quaternion.AngleAxis(headYaw, Vector3.up) * Quaternion.AngleAxis(P.HeadPitch, Vector3.right);
            rig.SetModelRotation(CharacterBone.Neck, Quaternion.Slerp(chest, head, 0.5f));
            rig.SetModelRotation(CharacterBone.Head, head);

            // arms: the collarbone follows the arm a little (CharacterRig.FollowArm), then hinge IK from it to the fist (elbows
            // down and out), fist roll over forearm + hand, fist (or the open hand of the run's arm thrown back)
            for (int side = -1; side <= 1; side += 2)
            {
                var sh = (CharacterBone)CharacterBones.Side(CharacterBone.LeftShoulder, side);
                var ua = sh + 1;
                rig.Inherit(sh);
                Vector3 fist = KeepOutOfTorso(rig, ToModel(side < 0 ? P.ArmL : P.ArmR), hs);
                rig.SetModelRotation(ua, chest); rig.SetModelRotation(ua + 1, chest); rig.SetModelRotation(ua + 2, chest);
                SolveArm(rig, side, fist, chest, 1f, hs, null, side < 0 ? P.ElbowL : P.ElbowR);
                float twist = side < 0 ? P.TwistL : P.TwistR;
                Vector3 fore = (rig.ModelPosition(ua + 2) - rig.ModelPosition(ua + 1)).normalized;
                Quaternion roll = Quaternion.AngleAxis(twist * 0.5f, fore);
                rig.SetModelRotation(ua + 1, roll * rig.GetModelRotation(ua + 1));
                rig.SetModelRotation(ua + 2, roll * rig.GetModelRotation(ua + 1));
                // the wrist bent sideways (a held sword's blade swung forward towards the forearm's line, or back)
                float wrist = side < 0 ? P.WristL : P.WristR;
                if (wrist != 0f) rig.SetModelRotation(ua + 2, rig.GetModelRotation(ua + 2) * Quaternion.AngleAxis(wrist, WristAxis(rig, side)));
                rig.SetFingerCurl(side, 1f - Mathf.Clamp01(side < 0 ? P.OpenL : P.OpenR));
            }

            // legs: hinge IK to the foot targets, knees towards the toes; planted foot flat, lifted foot square to the shin;
            // a planted foot up on its toes (pitch > 0, push-off) keeps the toes flat on the floor
            for (int side = -1; side <= 1; side += 2)
            {
                var ul = (CharacterBone)CharacterBones.Side(CharacterBone.LeftUpperLeg, side);
                Vector3 t = side < 0 ? P.LegL : P.LegR;
                float fy = (side < 0 ? P.FootYawL : P.FootYawR) - P.RootYaw, fp = side < 0 ? P.FootPitchL : P.FootPitchR;
                rig.SetModelRotation(ul, H); rig.SetModelRotation(ul + 1, H); rig.SetModelRotation(ul + 2, H);
                Vector3 foot = ToModel(t);
                rig.SolveTwoBoneHinged(ul, foot, KneePole(rig.ModelPosition(ul), foot, fy, hs), 1f, Vector3.forward);
                Quaternion planted = Quaternion.AngleAxis(fy, Vector3.up) * Quaternion.AngleAxis(fp, Vector3.right);
                Quaternion lifted = rig.GetModelRotation(ul + 1) * Quaternion.AngleAxis(fp, Vector3.right);
                float lift = AttackMove.Ease(KeyEase.Smooth, Mathf.Clamp01((t.y - 0.2f) / 0.25f));
                Quaternion footRot = Quaternion.Slerp(planted, lifted, lift);
                rig.SetModelRotation(ul + 2, footRot);
                if (fp > 0f) rig.SetModelRotation(ul + 3, Quaternion.Slerp(Quaternion.AngleAxis(fy, Vector3.up), footRot, lift));
                else rig.Inherit(ul + 3);
            }
        }
    }
}
