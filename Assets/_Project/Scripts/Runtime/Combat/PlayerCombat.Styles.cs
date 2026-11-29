using FishNet.Object;
using LightMMORPG.Cameras;
using LightMMORPG.Characters;
using LightMMORPG.Core;
using LightMMORPG.Input;
using LightMMORPG.VFX;
using UnityEngine;

namespace LightMMORPG.Combat
{
    /// <summary>
    /// Fighting styles (overhaul T4, <see cref="FightingStyles"/>; the rest of PlayerCombat is in PlayerCombat.cs / .Movement.cs /
    /// .Techniques.cs). The style itself is <see cref="PlayerStats.Style"/> (server-validated); the motor carries its movement and
    /// stamina modifiers in its predicted state. Here:
    /// <list type="bullet">
    /// <item>The temporary style key (V; T6's hotbar replaces it): the loadout's other style, asked of the server.</item>
    /// <item>Light recovery and damage by style (Rushdown recovers 15 % faster, Counter's lights hit 10 % softer).</item>
    /// <item>Rushdown's Barrage (Josuke's barrage): Light held on the third hit of the string turns into rapid blows, each costing
    /// stamina, for as long as Light is held (at most <see cref="FightingStyles.BarrageMaxBlows"/>), then a palm push. Hit or
    /// clashed out of it: no push. Out of stamina: the push, winded.</item>
    /// <item>Breaker's armored heavy: the wind-up (and the swing until it lands) soaks one light blow at half damage without
    /// flinching (<see cref="ServerTryArmor"/>, used by <see cref="PlayerStats.ServerApplyHit"/>).</item>
    /// </list>
    /// Counter's parry lives in <see cref="PlayerStats"/> (it's decided where blows land).
    /// </summary>
    public sealed partial class PlayerCombat
    {
        // ---- owner ----
        private float _styleReadyLocal, _barrageArmAt = -10f;
        private bool _barrageLocal;
        // ---- server ----
        private bool _barrageOn, _pushPending, _armorUsed;
        private double _barrageNext, _pushAt, _lastLightServerAt = -10.0;
        private int _barrageBlows, _lastLightIndex = -1;
        private Vector3 _barrageAim;

        private StyleData Style => _stats != null ? _stats.StyleInfo : FightingStyles.Freestyle;
        /// <summary>Light blows' recovery multiplier from the style.</summary>
        private float LightRecoveryScale => Style.LightRecovery;

        /// <summary>Server: a barrage is running (its blows and its push still to come count as strikes on the way).</summary>
        public bool ServerBarraging => _barrageOn || _pushPending;

        private static AttackMove BarrageMove => TechniquePoses.Get("barrage");
        private static AttackMove PushMove => TechniquePoses.Get("barragePush");

        // ---------------- owner ----------------

        /// <summary>
        /// Owner: the temporary style key switches to the loadout's other style (overhaul T5; training: the next of all four). The server
        /// decides; the HUD names it once it changes. Nothing happens with a single style in the loadout.
        /// </summary>
        private void UpdateStyleKey(float now)
        {
            if (!_input.Pressed(GameAction.Style) || now < _styleReadyLocal) return;
            if (_heavyCharging || _barrageLocal || now < _busyUntilLocal) return;
            var next = _stats.NextStyle();
            if (next == _stats.FightingStyle) return;
            _styleReadyLocal = now + FightingStyles.SwitchCooldown;
            _stats.CmdSetStyle((byte)next);
        }

        /// <summary>Owner: the third hit of the string was just thrown; holding Light on through it starts the barrage (Rushdown).</summary>
        private void ArmBarrage(int comboIndex, float now)
        {
            _barrageArmAt = comboIndex == 2 && Style.Barrage ? now : -10f;
        }

        /// <summary>
        /// Owner, every frame: start the barrage once Light has been held <see cref="FightingStyles.BarrageHold"/> through the third hit,
        /// run it while Light stays held, end it (the push) on letting go. True = the barrage holds every other action this frame.
        /// </summary>
        private bool UpdateBarrageOwner(float now, bool canAct)
        {
            if (_barrageLocal)
            {
                if (!canAct) { EndBarrageLocal(false); return false; }   // struck out of it: the server stops it too
                _motor.FaceAimFor(0.2f);
                if (!_input.Held(GameAction.Light) || PlayerInputReader.MenuOpen)
                {
                    EndBarrageLocal(true);
                    CmdBarrage(Aim(), false);
                }
                return true;
            }
            if (_barrageArmAt < 0f) return false;
            if (!_input.Held(GameAction.Light) || !canAct || now - _barrageArmAt > 0.45f) { _barrageArmAt = -10f; return false; }
            if (now - _barrageArmAt < FightingStyles.BarrageHold) return false;
            _barrageArmAt = -10f;
            if (_motor.Winded || _motor.Stamina < FightingStyles.BarrageStamina) { _motor.StaminaRefusedAt = now; return false; }
            _barrageLocal = true;
            _busyUntilLocal = now + 30f;          // until it ends
            _motor.OwnerFrozenUntil = now + 30f;  // planted while the fists fly
            _localComboIndex = 0;
            if (_anim != null) _anim.PlayLoop(BarrageMove);
            AnimeScreenFx.SpeedBurst(0.6f, 0.3f);
            CmdBarrage(Aim(), true);
            return true;
        }

        /// <summary>Owner: the barrage is over here (let go, hit, or the server ended it); with the push its palm strike plays.</summary>
        private void EndBarrageLocal(bool push)
        {
            _barrageLocal = false;
            float now = Time.time;
            var m = PushMove;
            float hold = push && m != null ? m.Length : 0.1f;
            _busyUntilLocal = now + hold;
            _motor.OwnerFrozenUntil = now + (push && m != null ? m.Hit + 0.05f : 0f);
            _nextLightLocal = Mathf.Max(_nextLightLocal, now + hold);
            if (_anim != null)
            {
                if (push && m != null) _anim.PlayTechnique(m);
                else _anim.StopLoop();
            }
        }

        [ServerRpc] private void CmdBarrage(Vector3 aim, bool on) => ServerBarrage(aim, on);

        // ---------------- server ----------------

        /// <summary>Server, every light: remembered so the barrage can check it follows the third hit of the string.</summary>
        private void NoteLight(int index)
        {
            _lastLightIndex = index;
            _lastLightServerAt = Now;
        }

        /// <summary>
        /// Server: start (true) or end (false: the push) the barrage. Starting needs Rushdown, the third hit of the string just thrown,
        /// a fighter who can act and isn't winded, and the stamina for a blow. False when refused.
        /// </summary>
        [Server]
        public bool ServerBarrage(Vector3 aim, bool on)
        {
            if (!on)
            {
                if (_barrageOn) StopBarrage(true);
                return true;
            }
            if (_barrageOn || !Style.Barrage || !_stats.ServerCanAct() || _motor.Winded || _motor.Stamina < FightingStyles.BarrageStamina) return false;
            if (_lastLightIndex != 2 || Now - _lastLightServerAt > 0.6) return false;
            _barrageOn = true;
            _barrageAim = SafeDir(aim, _motor.Forward);
            _barrageBlows = 0;
            _barrageNext = Now + 0.03;
            _serverBusyUntil = Now + 30.0;
            _combo.Reset();
            RpcBarrage(1);
            return true;
        }

        /// <summary>Server tick: the next barrage blow, the push when its palm arrives.</summary>
        private void ServerBarrageTick()
        {
            if (_pushPending && Now >= _pushAt)
            {
                _pushPending = false;
                if (_stats.ServerCanAct())
                {
                    var m = PushMove;
                    Vector3 strike = m != null ? StrikePoint(_barrageAim, m) : ToWorld(_barrageAim, new Vector3(0f, 1.35f, 1.1f));
                    MeleeHits(_barrageAim, FightingStyles.BarragePushDamage, FightingStyles.BarragePushStun,
                        CombatMath.Knockback(_barrageAim, FightingStyles.BarragePushSpeed, FightingStyles.BarragePushLift), HitKind.Finisher, strike);
                }
            }
            if (!_barrageOn || Now < _barrageNext) return;
            if (!_stats.ServerCanAct()) { StopBarrage(false); return; }   // struck out of it: the rest is lost, no push
            _barrageNext += FightingStyles.BarrageInterval;
            _motor.ServerSpendStamina(FightingStyles.BarrageStamina);
            // the fists alternate, face to chest height, a hand's width either side of the centre line
            float side = (_barrageBlows & 1) == 0 ? -0.12f : 0.12f;
            float height = 1.30f + 0.18f * Mathf.PingPong(_barrageBlows * 0.37f, 1f);
            Vector3 strikeAt = ToWorld(_barrageAim, new Vector3(side, height, 1.05f));
            MeleeHits(_barrageAim, FightingStyles.BarrageDamage * Style.LightDamage, FightingStyles.BarrageHitstun,
                CombatMath.Knockback(_barrageAim, CombatMath.LightKnockbackSpeed * 0.3f, 0f), HitKind.Light, strikeAt);
            _barrageBlows++;
            if (_barrageOn && (_barrageBlows >= FightingStyles.BarrageMaxBlows || _motor.Winded)) StopBarrage(true);
        }

        /// <summary>Server: the barrage ends; with <paramref name="push"/> its closing palm strike lands at the push move's Hit.</summary>
        private void StopBarrage(bool push)
        {
            if (!_barrageOn) return;
            _barrageOn = false;
            var m = PushMove;
            if (push && _stats.ServerCanAct())
            {
                _pushPending = true;
                _pushAt = Now + (m != null ? m.Hit : 0.1f);
                _serverBusyUntil = Now + (m != null ? m.Length * 0.8f : 0.3f);
                RpcBarrage(2);
            }
            else
            {
                _serverBusyUntil = Now;
                RpcBarrage(0);
            }
        }

        /// <summary>Server: called with the other strikes cancelled (a clash, a parry): the barrage and its push are lost.</summary>
        private void CancelBarrage()
        {
            _pushPending = false;
            if (_barrageOn) StopBarrage(false);
        }

        /// <summary>
        /// Server, a light blow about to land on this fighter: Breaker's armor soaks it (true) while a heavy is wound up or on its way
        /// and the armor of this wind-up isn't spent yet.
        /// </summary>
        public bool ServerTryArmor()
        {
            if (!Style.ArmoredHeavy || _armorUsed || !(_serverHeavyCharging || _heavyPending)) return false;
            _armorUsed = true;
            return true;
        }

        // ---------------- observers ----------------

        /// <summary>Everyone: the barrage started (1), ended in the push (2) or was cut off (0). The owner already played its own.</summary>
        [ObserversRpc]
        private void RpcBarrage(byte state)
        {
            if (IsOwner)
            {
                // the server ended it (max blows, out of stamina, hit): end it here too if it's still going
                if (state != 1 && _barrageLocal) EndBarrageLocal(state == 2);
                return;
            }
            if (_anim == null) return;
            if (state == 1) _anim.PlayLoop(BarrageMove);
            else if (state == 2) _anim.PlayTechnique(PushMove);
            else _anim.StopLoop();
        }
    }
}
