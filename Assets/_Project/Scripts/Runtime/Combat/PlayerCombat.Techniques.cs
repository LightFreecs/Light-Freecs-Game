using FishNet.Object;
using LightMMORPG.Characters;
using LightMMORPG.Core;
using LightMMORPG.Input;
using LightMMORPG.VFX;
using UnityEngine;

namespace LightMMORPG.Combat
{
    /// <summary>
    /// Techniques from the reference clips (overhaul T3; the rest of PlayerCombat is in PlayerCombat.cs / .Movement.cs):
    /// <list type="bullet">
    /// <item>Sweep (Heavy while holding Block, on the ground; SAO 0:21.5-0:26.6): a readable wind-up, then a low sweep (the fists' sweep
    /// kick, the sword's sweeping slash) that knocks a standing or blocking fighter off their feet (spin-out, then the knockdown) and
    /// takes x3 guard. Only grounded fighters are swept (a jump beats it), a dash's dodge window slips it.</item>
    /// <item>Spike (Heavy in the air, not flying): an axe-handle / downward cleave that drives an airborne fighter into the ground; they
    /// bounce once, then land in the knockdown (Dash techs). The air chase (the pursuit rush climbing to someone launched) gets you there.</item>
    /// <item>Clash (DBZ 0:03.50, 0:49.48; SAO 1:41.47; Naruto 0:30): a blow resolving on someone whose own blow lands within
    /// <see cref="CombatConstants.ClashWindow"/>, facing this fighter, meets it: nothing lands, both bounce apart (heavy on heavy = big).</item>
    /// <item>Feint: Block during a heavy's wind-up calls it off for <see cref="CombatConstants.StaminaFeint"/>.</item>
    /// </list>
    /// The moves are keyed in Blender (<see cref="TechniquePoses"/>, <see cref="BasicMoveset.Sweep"/> / <see cref="BasicMoveset.Spike"/>).
    /// </summary>
    public sealed partial class PlayerCombat
    {
        public const byte TechSweep = 1, TechSpike = 2;
        /// <summary>After a feint, the next heavy can't start for this long (seconds).</summary>
        private const float FeintLockout = 0.25f;

        private AttackMove TechniqueMove(byte tech) => tech == TechSweep ? Moveset.Sweep : tech == TechSpike ? Moveset.Spike : null;

        /// <summary>Owner: the technique a Heavy press makes now (in the air: the spike; holding Block on the ground: the sweep), or null.</summary>
        private AttackMove TechniqueFor(out byte tech)
        {
            tech = 0;
            if (_motor == null || _motor.IsFlying) return null;
            if (!_motor.IsGrounded) tech = TechSpike;
            else if (_input.Held(GameAction.Block)) tech = TechSweep;
            return TechniqueMove(tech);
        }

        /// <summary>Owner: throw the sweep / spike (refused winded or short of stamina: the HUD bar flashes).</summary>
        private void TryTechnique(byte tech, float now)
        {
            AttackMove m = TechniqueMove(tech);
            float cost = tech == TechSweep ? CombatConstants.StaminaSweep : CombatConstants.StaminaSpike;
            if (m == null) return;
            if (_motor.Winded) { _motor.StaminaRefusedAt = now; _heavyBufferedAt = -10f; return; }
            if (StaminaRefused(cost, now, ref _heavyBufferedAt)) return;
            _heavyBufferedAt = -10f;
            float cd = _config.heavyCooldown * _motor.RecoveryScale;
            _heavyReadyLocal = now + cd;
            _heavyCdDurLocal = cd;
            _nextLightLocal = Mathf.Max(_nextLightLocal, now + m.Length * 0.8f);
            _localComboIndex = 0;
            _motor.QueueSpend(cost);
            CommitRecovery(m);   // the guard drops for the whole move: a read sweep is punished
            float reach = tech == TechSweep ? CombatConstants.SweepLunge : CombatConstants.SpikeLunge;
            Vector3 aim = MeleeAim(reach, 0.3f, out Vector3 lunge, out bool assisted);
            if (!assisted) _motor.FaceAimFor(m.Length);
            _motor.QueueLunge(lunge);
            _motor.OwnerFrozenUntil = Mathf.Max(_motor.OwnerFrozenUntil, now + m.Hit + 0.05f);   // planted through the wind-up
            if (_anim != null) _anim.PlayTechnique(m);
            if (tech == TechSpike) AnimeScreenFx.SpeedBurst(0.5f, 0.25f);
            CmdTechnique(aim, lunge, tech);
        }

        /// <summary>Owner: Block during the wind-up = the feint (stamina; short, it still cancels and spends what's left).</summary>
        private void Feint(float now)
        {
            if (_motor.Stamina < CombatConstants.StaminaFeint) _motor.StaminaRefusedAt = now;
            _motor.QueueSpend(CombatConstants.StaminaFeint);
            CancelHeavy();
            _heavyReadyLocal = Mathf.Max(_heavyReadyLocal, now + FeintLockout);
            _heavyBufferedAt = -10f;
        }

        [ServerRpc] private void CmdTechnique(Vector3 aim, Vector3 lunge, byte tech) => ServerTechnique(aim, lunge, tech);

        /// <summary>
        /// Server: a sweep (on the ground) or a spike (in the air, not flying). Shares the heavy's cooldown; resolves when the move's
        /// foot / fist / blade arrives (<see cref="AttackMove.Hit"/>). False when refused (can't act, busy, winded, wrong place, cooldown).
        /// </summary>
        [Server]
        public bool ServerTechnique(Vector3 aim, Vector3 lunge, byte tech)
        {
            AttackMove m = TechniqueMove(tech);
            if (m == null || !_stats.ServerCanAct() || Now < _serverBusyUntil || _motor.Winded || _motor.IsFlying) return false;
            if (tech == TechSpike && _motor.IsGrounded) return false;
            if (!_heavyCd.TryUse(Now)) return false;
            if (!Owner.IsValid) _motor.ServerSpendStamina(tech == TechSweep ? CombatConstants.StaminaSweep : CombatConstants.StaminaSpike);
            if (_serverHeavyCharging) { _serverHeavyCharging = false; RpcHeavyCharge(false); }
            _combo.Reset();
            _techPending = true;
            _techKind = tech;
            _techMove = m;
            _techAt = Now + m.Hit;
            _techAim = SafeDir(aim, _motor.Forward);
            _techFrom = ServerChest;
            _techSweep = ClampLunge(lunge, tech == TechSweep ? CombatConstants.SweepLunge : CombatConstants.SpikeLunge);
            _serverBusyUntil = Now + m.Length * 0.8f;
            RpcTechnique(tech);
            return true;
        }

        /// <summary>Server: the technique's blow lands now (lost if this fighter was hit or knocked out first).</summary>
        private void ServerTechniqueHit()
        {
            _techPending = false;
            if (!_stats.ServerCanAct() || _techMove == null) return;
            Vector3 strike = StrikePoint(_techAim, _techMove);
            float mul = _sword.Value ? SwordDamageMul : 1f;
            if (_techKind == TechSweep)
            {
                Vector3 kb = CombatMath.Knockback(_techAim, CombatConstants.SweepPush, CombatConstants.SweepLift);
                MeleeHits(_techAim, CombatConstants.SweepDamage * mul, CombatConstants.SweepHitstun, kb, HitKind.Sweep, strike, 0f,
                    _techSweep, _techFrom, groundedOnly: true);
            }
            else
            {
                Vector3 flat = new Vector3(_techAim.x, 0f, _techAim.z);
                flat = flat.sqrMagnitude > 1e-4f ? flat.normalized : _motor.Forward;
                Vector3 kb = flat * CombatConstants.SpikePush + Vector3.down * CombatConstants.SpikeSpeed;
                // the hammer comes down: the strike reaches below the attacker too
                MeleeHits(_techAim, CombatConstants.SpikeDamage * mul, CombatConstants.SpikeHitstun, kb, HitKind.Spike, strike, 0f,
                    _techSweep + Vector3.down * (1.6f * DesignScale), _techFrom);
            }
        }

        // ---------------- clash ----------------

        /// <summary>
        /// Server: does a blow of this fighter land within <see cref="CombatConstants.ClashWindow"/> from now, thrown at
        /// <paramref name="attacker"/> (facing them)? <paramref name="big"/> = a heavy or a sword skill's strike.
        /// </summary>
        public bool ServerClashingBlow(PlayerStats attacker, out bool big)
        {
            big = false;
            if (attacker == null || !_stats.ServerCanAct()) return false;
            double soonest = double.MaxValue;
            Vector3 aim = Vector3.zero;
            foreach (var h in _lightHits)
                if (h.At < soonest) { soonest = h.At; aim = h.Aim; big = false; }
            if (_heavyPending && _heavyHitAt < soonest) { soonest = _heavyHitAt; aim = _heavyAim; big = true; }
            if (_skillHits.Count > 0 && _skillHits[0].At < soonest) { soonest = _skillHits[0].At; aim = _skillAim; big = true; }
            if (soonest - Now > CombatConstants.ClashWindow) return false;
            Vector3 to = attacker.transform.position - transform.position;
            to.y = 0f;
            aim.y = 0f;
            if (to.sqrMagnitude < 1e-4f || aim.sqrMagnitude < 1e-4f) return false;
            return Vector3.Dot(aim.normalized, to.normalized) >= CombatConstants.ClashFacing;
        }

        /// <summary>Server: every blow of this fighter still on its way is spent (a clash stopped them).</summary>
        public void ServerCancelStrikes()
        {
            _lightHits.Clear();
            _heavyPending = false;
            _skillHits.Clear();
            _techPending = false;
            CancelBarrage();
        }

        /// <summary>
        /// Server, a blow of ours resolving on <paramref name="target"/>: if their own blow meets it, both bounce off (pushed apart,
        /// a short hit-stop and stun, nothing lands; heavy on heavy = the big clash) and true is returned. Fists, feet and blades only:
        /// sweeps and spikes go under / over the other blow.
        /// </summary>
        private bool ServerTryClash(PlayerStats target, HitKind kind, Vector3 point)
        {
            if (kind != HitKind.Light && kind != HitKind.Finisher && kind != HitKind.Heavy) return false;
            var other = target.GetComponent<PlayerCombat>();
            if (other == null || other == this || target.Motor == null || !other.ServerClashingBlow(_stats, out bool otherBig)) return false;
            bool big = kind == HitKind.Heavy && otherBig;
            ServerCancelStrikes();
            other.ServerCancelStrikes();
            Vector3 dir = target.transform.position - transform.position;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : _motor.Forward;
            float push = big ? CombatConstants.ClashPushBig : CombatConstants.ClashPush;
            float stop = big ? CombatConstants.ClashStopBig : CombatConstants.ClashStop;
            float stun = big ? CombatConstants.ClashStunBig : CombatConstants.ClashStun;
            _motor.ServerApplyKnockback(-dir * push, stun, stop);
            target.Motor.ServerApplyKnockback(dir * push, stun, stop);
            Debug.Log("[Combat] CLASH " + _stats.DisplayName + " / " + target.DisplayName + (big ? " (big)" : ""));
            RpcClash(target.NetworkObject, point, big);
            return true;
        }

        // ---------------- observers ----------------

        /// <summary>Everyone else: this fighter threw a sweep / spike.</summary>
        [ObserversRpc(ExcludeOwner = true)]
        private void RpcTechnique(byte tech)
        {
            if (_anim != null) _anim.PlayTechnique(TechniqueMove(tech));
        }

        /// <summary>Everyone: this fighter's blow and <paramref name="other"/>'s met at <paramref name="point"/>.</summary>
        [ObserversRpc]
        private void RpcClash(NetworkObject other, Vector3 point, bool big)
        {
            var b = other != null ? other.GetComponent<PlayerStats>() : null;
            CombatFx.PlayClash(_stats, b, point, big);
        }
    }
}
