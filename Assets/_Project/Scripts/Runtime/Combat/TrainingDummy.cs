using LightMMORPG.Core;
using LightMMORPG.Player;
using UnityEngine;

namespace LightMMORPG.Combat
{
    /// <summary>
    /// Server-side brain of the Training mode dummy: an ownerless fighter (same prefab as players), driven through
    /// <see cref="PlayerMotor.ServerBotInput"/> for movement and <see cref="PlayerCombat"/>'s <c>Server*</c> attacks, so it
    /// plays by exactly the same rules (power level, aura reserve, energy, cooldowns).
    /// <list type="bullet">
    /// <item><b>Spar</b> (default): fights back. Closes in (now and then rushing in from range), throws 2–4 hit combos
    /// (sometimes ending in a charged heavy: a short wind-up, now and then a full charge that sends you flying), guards or
    /// backs off after taking hits, sometimes dodges your opening blow with a dash aside, fires energy blasts from range, and
    /// powers up (Charge) when it has room, so it starts weak like everyone and gets stronger. Reaction times are human-ish
    /// so it's beatable.</item>
    /// <item><b>Stand</b> / <b>Block</b>: the old punching bag (faces you, optionally holds block).</item>
    /// </list>
    /// Its fighting style (overhaul T4, picked in the training pause menu) changes how it spars, so the owner can practise the reads:
    /// Rushdown rushes in more and turns some strings into a barrage, Counter blocks just as your blows come in to parry them (then
    /// punishes with the counter hit), Breaker throws more charged heavies (armored) and sweeps you when you turtle.
    /// It refills after a few calm seconds and walks back to its spot (teleport) after a knockout or when knocked far away.
    /// </summary>
    public sealed class TrainingDummy : MonoBehaviour
    {
        /// <summary>Straights / Hooks (duel plane D3): walks into reach and throws only linear blows (straights) or only tracking ones (the sweep), to practise the dodge triangle.</summary>
        /// <summary>
        /// Targeted combat T1: <see cref="DownGuard"/> holds the low guard (lows blocked, overheads land), <see cref="Crouch"/>
        /// crouches without guarding (head strikes pass over), <see cref="GuardMix"/> switches between the standing and the down
        /// guard every second or so, to practise reading and mixing high / low.
        /// </summary>
        public enum Behaviour { Spar, Stand, Block, DownGuard, Crouch, GuardMix, Straights, Hooks }

        /// <summary>The dummy of the running training session (server / host only), else null.</summary>
        public static TrainingDummy Instance { get; private set; }

        public const float RecoverAfter = 3f;
        private const float WanderLimit = 7f, SparLeash = 16f;

        public Behaviour Mode { get; set; } = Behaviour.Spar;
        public PlayerStats Stats => _stats;

        /// <summary>Label for the pause menu toggle.</summary>
        public string ModeLabel => Mode switch
        {
            Behaviour.Spar => "Dummy: Sparring",
            Behaviour.Block => "Dummy: Blocking",
            Behaviour.DownGuard => "Dummy: Down guard",
            Behaviour.Crouch => "Dummy: Crouching",
            Behaviour.GuardMix => "Dummy: Switches guard",
            Behaviour.Straights => "Dummy: Throws straights",
            Behaviour.Hooks => "Dummy: Throws hooks",
            _ => "Dummy: Standing",
        };

        /// <summary>The dummy's fighting style (its <see cref="PlayerStats.Style"/>).</summary>
        public FightingStyle Style => _stats != null ? _stats.FightingStyle : FightingStyles.Default;

        /// <summary>Label for the pause menu's style toggle.</summary>
        public string StyleLabel => "Dummy style: " + FightingStyles.Get(Style).Name;

        /// <summary>The next style for the pause menu toggle (Freestyle → Rushdown → Counter → Breaker → Freestyle). Server / host only.</summary>
        public void CycleStyle()
        {
            if (_stats == null || !_stats.IsServerStarted) return;
            ResetBrain();
            _stats.ServerSetStyle(FightingStyles.Next(Style), force: true);
        }

        /// <summary>
        /// Next mode for the pause menu toggle: Sparring → Standing → Blocking → Down guard → Crouching → Switches guard →
        /// Straights → Hooks → Sparring.
        /// </summary>
        public void CycleMode() => Mode = Mode switch
        {
            Behaviour.Spar => Behaviour.Stand,
            Behaviour.Stand => Behaviour.Block,
            Behaviour.Block => Behaviour.DownGuard,
            Behaviour.DownGuard => Behaviour.Crouch,
            Behaviour.Crouch => Behaviour.GuardMix,
            Behaviour.GuardMix => Behaviour.Straights,
            Behaviour.Straights => Behaviour.Hooks,
            _ => Behaviour.Spar,
        };

        private PlayerStats _stats;
        private PlayerMotor _motor;
        private PlayerCombat _combat;
        private Vector3 _home;
        private float _lastHealth;
        private float _calm;
        private bool _wasDown;

        // spar brain
        private PlayerMotor.ReplicateData _rd;
        private float _thinkAt, _blockUntil, _chargeUntil, _backOffUntil, _nextSwing, _nextCombo, _nextBlast;
        private float _heavyStart, _heavyReleaseAt;
        private int _comboLeft;
        private bool _finishHeavy;
        private float _strafe = 1f, _strafeFlip;
        // one-shot inputs for the next tick (a dodge's dash, a rush at the player): Update runs more often than the ticks
        private bool _dashLatch;
        private Vector3 _rushLatch;
        private float _dodgeUntil;
        private Vector2 _dodgeMove;
        private bool _sawStrike;
        private PlayerStats _seenTarget;
        private PlayerCombat _targetCombat;
        // styles (overhaul T4): the hit of the string in hand, a barrage planned / running, Counter's parry attempt
        private int _comboHit;
        private float _barrageAt = -1f, _barrageEnd = -1f;

        public static TrainingDummy Attach(GameObject fighter, Vector3 home)
        {
            var d = fighter.AddComponent<TrainingDummy>();
            d._stats = fighter.GetComponent<PlayerStats>();
            d._motor = fighter.GetComponent<PlayerMotor>();
            d._combat = fighter.GetComponent<PlayerCombat>();
            d._home = home;
            d._lastHealth = d._stats != null ? d._stats.Health.Value : 0f;
            if (d._motor != null) d._motor.ServerBotInput = d.BotInput;
            Instance = d;
            return d;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_motor != null) _motor.ServerBotInput = null;
        }

        private PlayerMotor.ReplicateData BotInput()
        {
            var rd = _rd;
            if (_dashLatch) { rd.Dash = true; _dashLatch = false; }
            if (_rushLatch.sqrMagnitude > 1e-4f) { rd.Lunge = _rushLatch; rd.Rush = true; _rushLatch = Vector3.zero; }
            return rd;
        }

        private PlayerCombat CombatOf(PlayerStats target)
        {
            if (target != _seenTarget) { _seenTarget = target; _targetCombat = target != null ? target.GetComponent<PlayerCombat>() : null; }
            return _targetCombat;
        }

        private PlayerStats NearestPlayer()
        {
            PlayerStats best = null;
            float bestD = float.MaxValue;
            foreach (var p in PlayerStats.All)
            {
                if (p == null || p == _stats) continue;
                float d = (p.transform.position - transform.position).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        private void Update()
        {
            if (_stats == null || _motor == null || !_stats.IsServerStarted) return;
            float hp = _stats.Health.Value;
            bool hurt = hp < _lastHealth - 0.01f;
            if (hurt) _calm = 0f;
            else _calm += Time.deltaTime;
            _lastHealth = hp;

            var target = _stats.DuelPartner;   // duel plane D1: the dummy duels whoever it's linked with, else the nearest
            if (target == null || target.IsDown.Value) target = NearestPlayer();
            _rd = default;
            if (target != null) Face(target);

            if (_stats.IsDown.Value) { _wasDown = true; ResetBrain(); return; }
            if (_wasDown)
            {
                // the normal respawn picks a random spawn point: bring the dummy back to its spot instead
                _wasDown = false;
                _motor.ServerTeleport(_home);
                _calm = 0f;
                return;
            }

            if (Mode == Behaviour.Spar) Spar(target, hurt);
            else if (Mode == Behaviour.Straights || Mode == Behaviour.Hooks) { CancelHeavy(); Drill(target, Mode == Behaviour.Hooks); }
            else { CancelHeavy(); HoldGuard(); }

            if (_calm >= RecoverAfter && hp < _stats.MaxHealth - 0.01f && !InFight(target)) _stats.ServerRestore();
            Vector3 off = transform.position - _home;
            off.y = 0f;
            float leash = Mode == Behaviour.Spar || Mode == Behaviour.Straights || Mode == Behaviour.Hooks ? SparLeash : WanderLimit;
            if (off.sqrMagnitude > leash * leash && !_motor.IsStunned) _motor.ServerTeleport(_home);
        }

        /// <summary>The standing modes' guard (targeted combat T1): none, standing, down, a bare crouch, or switching.</summary>
        private void HoldGuard()
        {
            if (Mode == Behaviour.GuardMix && Time.time >= _mixSwitchAt)
            {
                _mixLow = !_mixLow;
                _mixSwitchAt = Time.time + Random.Range(0.7f, 1.6f);
            }
            _rd.Block = Mode == Behaviour.Block || Mode == Behaviour.DownGuard || Mode == Behaviour.GuardMix;
            _rd.Crouch = Mode == Behaviour.DownGuard || Mode == Behaviour.Crouch || (Mode == Behaviour.GuardMix && _mixLow);
        }

        private float _mixSwitchAt;
        private bool _mixLow;

        private void Face(PlayerStats target)
        {
            Vector3 to = target.transform.position - transform.position;
            if (new Vector2(to.x, to.z).sqrMagnitude <= 0.01f) return;
            _rd.CameraYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _rd.FaceAim = true;
            // duel plane D2: in a duel the dummy has the turn lag too, so a sidestep or a circle opens its side
            if (target == _stats.DuelPartner)
            {
                _rd.DuelFace = true;
                _rd.FaceYaw = _faceLag.Next(Time.time, _rd.CameraYaw, CombatConstants.DuelTurnLag);
            }
            else _faceLag.Clear();
        }

        private readonly PlayerMotor.YawDelay _faceLag = new PlayerMotor.YawDelay();

        // while sparring the dummy only heals when the player has stepped away (no free refills mid-fight)
        private bool InFight(PlayerStats target) =>
            Mode == Behaviour.Spar && target != null && !target.IsDown.Value && (target.transform.position - transform.position).sqrMagnitude < 10f * 10f;

        private void ResetBrain()
        {
            _comboLeft = 0;
            _chargeUntil = _blockUntil = _backOffUntil = _dodgeUntil = 0f;
            if (_barrageEnd > 0f && _combat != null) _combat.ServerBarrage(transform.forward, false);
            _barrageAt = _barrageEnd = -1f;
            _dashLatch = false;
            _rushLatch = Vector3.zero;
            if (_combat != null && _combat.ServerBeamCharging) _combat.ServerBeamCharge(false);
            CancelHeavy();
        }

        private void CancelHeavy()
        {
            if (_combat != null && _combat.ServerHeavyCharging) _combat.ServerHeavyCharge(false);
        }

        /// <summary>Winds up a heavy: mostly short holds, now and then a full charge that sends you flying.</summary>
        private void StartHeavy(float now)
        {
            _combat.ServerHeavyCharge(true);
            if (!_combat.ServerHeavyCharging) return;
            _heavyStart = now;
            _heavyReleaseAt = now + (Random.value < 0.25f ? CombatConstants.HeavyMaxChargeTime + 0.1f : Random.Range(0.12f, 0.9f));
        }

        // ---------------- sparring ----------------

        /// <summary>
        /// The dodge-triangle drill (duel plane D3): close in, then one blow every 1.2-2 s, a straight (the combo opener: linear,
        /// Step past it) or a hook (the sweep: tracking, it catches a Step; block or jump it). The fists have no keyed hook yet.
        /// </summary>
        private void Drill(PlayerStats target, bool hooks)
        {
            float now = Time.time;
            if (target == null || target.IsDown.Value || _combat == null || !_stats.ServerCanAct()) { _nextCombo = Mathf.Max(_nextCombo, now + 0.6f); return; }
            Vector3 to = target.transform.position - transform.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float dist = flat.magnitude;
            Vector3 aim = to.sqrMagnitude > 1e-4f ? to.normalized : transform.forward;
            if (dist > 2.1f)
            {
                _rd.Move = new Vector2(0f, 1f);
                _rd.Sprint = dist > 4.5f;
                return;
            }
            if (now < _nextCombo) return;
            bool thrown = hooks
                ? _combat.ServerTechnique(aim, flat.normalized * Mathf.Max(0f, dist - 1.2f), PlayerCombat.TechSweep)
                : _combat.ServerLight(aim);
            _nextCombo = now + (thrown ? Random.Range(1.2f, 2f) : 0.3f);
        }

        private void Spar(PlayerStats target, bool hurt)
        {
            float now = Time.time;
            if (target == null || target.IsDown.Value || _combat == null)
            {
                // nobody to fight: power up a little while waiting
                ResetBrain();
                if (_stats.Power.Value < 0.5f && !_stats.AuraDepleted) _rd.Charge = true;
                return;
            }
            // the player's blow on its way (the swing has started, it hasn't landed yet): noticed once per blow
            var theirs = CombatOf(target);
            bool incoming = theirs != null && theirs.ServerStrikeIncoming;
            bool freshStrike = incoming && !_sawStrike;
            _sawStrike = incoming;
            if (!_stats.ServerCanAct()) { _comboLeft = 0; _dodgeUntil = 0f; _barrageAt = _barrageEnd = -1f; CancelHeavy(); return; }

            Vector3 to = target.transform.position - transform.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float dist = flat.magnitude;
            Vector3 aim = to.sqrMagnitude > 1e-4f ? to.normalized : transform.forward;
            var style = _stats.StyleInfo;

            // Rushdown: the barrage (Light held on the third hit), let go after a while (or the server ends it: max blows)
            if (_barrageAt > 0f && now >= _barrageAt)
            {
                _barrageAt = -1f;
                if (_combat.ServerBarrage(aim, true)) _barrageEnd = now + Random.Range(0.45f, 1.1f);
            }
            if (_barrageEnd > 0f)
            {
                if (!_combat.ServerBarraging) _barrageEnd = -1f;
                else if (now >= _barrageEnd) { _combat.ServerBarrage(aim, false); _barrageEnd = -1f; }
                return;
            }

            // Counter: the player's blow coming in, the guard snaps up just before it lands (a parry, then the counter hit straight
            // after); not every time, so it can be baited and beaten (a feint, a sweep, a Breaker's armored heavy)
            if (style.Parry && freshStrike && dist < 4f && now >= _blockUntil && !_combat.ServerHeavyCharging && Random.value < 0.45f)
            {
                _blockUntil = now + 0.3f;
                _rd.Block = true;
                return;
            }
            if (style.Parry && _stats.ServerCounterReady && dist < 3f && _comboLeft == 0)
            {
                _blockUntil = 0f;
                _comboLeft = Random.Range(2, 4);
                _comboHit = 0;
                _finishHeavy = false;
                _nextSwing = now;
            }

            // winding up a heavy: hold it (shuffling in while out of reach), let go once the planned charge is reached
            if (_combat.ServerHeavyCharging)
            {
                _rd.Heavy = true;
                if (dist > 2.1f) _rd.Move = new Vector2(0f, 1f);
                if (now >= _heavyReleaseAt)
                {
                    _combat.ServerHeavyRelease(aim, now - _heavyStart);
                    _nextCombo = now + Random.Range(0.9f, 1.6f);
                }
                return;
            }

            // dodging: now and then a dash aside as the player's opening blow comes in (a dash's first moments slip past blows)
            if (now < _dodgeUntil) { _rd.Move = _dodgeMove; return; }
            if (freshStrike && dist < 5f && _comboLeft == 0 && now >= _blockUntil && _motor.DashReady
                && Random.value < (theirs.ServerBigStrikeIncoming ? 0.4f : 0.2f) * (style.Parry ? 0.5f : 1f))
            {
                _dodgeMove = new Vector2(_strafe, -0.35f);
                _dodgeUntil = now + 0.2f;
                _dashLatch = true;
                _rd.Move = _dodgeMove;
                return;
            }

            // taking hits: sometimes guard up, sometimes step out
            if (hurt && _comboLeft == 0 && now >= _blockUntil)
            {
                float r = Random.value;
                if (r < 0.3f) _blockUntil = now + Random.Range(0.5f, 1.0f);
                else if (r < 0.45f) _backOffUntil = now + Random.Range(0.4f, 0.7f);
                _chargeUntil = 0f;
            }
            if (now < _blockUntil) { _rd.Block = true; return; }
            if (now < _backOffUntil) { _rd.Move = new Vector2(_strafe * 0.4f, -1f); _rd.Sprint = true; return; }

            // powering up: only with room to breathe; the player rushing in breaks it off
            if (now < _chargeUntil)
            {
                if (dist < 4f || _stats.AuraDepleted || _stats.Power.Value >= 0.999f) _chargeUntil = 0f;
                else { _rd.Charge = true; return; }
            }

            if (now >= _thinkAt)
            {
                _thinkAt = now + Random.Range(0.18f, 0.35f);   // reaction time
                if (now >= _strafeFlip) { _strafe = Random.value < 0.5f ? -1f : 1f; _strafeFlip = now + Random.Range(1.2f, 2.8f); }
                // room to power up: charge towards ~70 % (and to full sometimes), keeping some aura in reserve
                bool room = dist > 7f && _comboLeft == 0;
                float want = Random.value < 0.25f ? 1f : 0.7f;
                if (room && !_stats.AuraDepleted && _stats.Aura.Value > _stats.MaxAura * 0.25f && _stats.Power.Value < want && Random.value < 0.6f)
                {
                    _chargeUntil = now + Random.Range(1.0f, 2.2f);
                    _rd.Charge = true;
                    return;
                }
                // from range: an energy blast now and then
                if (dist > 5f && dist < 20f && now >= _nextBlast && _combat.CanAfford(AttackKind.Blast) && Random.value < 0.5f)
                {
                    _combat.ServerBlast(aim);
                    _nextBlast = now + Random.Range(1.4f, 3.2f);
                }
                // far off: now and then rush in (a dash that stops in reach), straight into a combo
                // (Rushdown much more often, from further off)
                if (dist > 6f && dist < 22f * style.RushRange && _motor.DashReady
                    && Random.value < (style.Barrage ? 0.6f : 0.3f))
                {
                    _rushLatch = flat / dist * (dist - 1.3f);
                    _nextCombo = Mathf.Min(_nextCombo, now + 0.2f);
                }
            }

            if (dist > 2.1f)
            {
                // close in (run when far), weaving a little
                _rd.Move = new Vector2(dist < 4f ? _strafe * 0.25f : 0f, 1f);
                _rd.Sprint = dist > 4.5f;
                _comboLeft = 0;
                return;
            }

            // Breaker: you're turtling, so it sweeps you through the guard (its sweep knocks a blocker down)
            if (style.SweepThroughBlock && _comboLeft == 0 && target.Motor != null && target.Motor.IsBlocking && target.Motor.IsGrounded
                && Random.value < 0.02f)
            {
                if (_combat.ServerTechnique(aim, flat.normalized * Mathf.Max(0f, dist - 1.2f), PlayerCombat.TechSweep))
                    _nextCombo = now + Random.Range(0.9f, 1.5f);
                return;
            }

            // in range: combos with gaps in between (Breaker ends more of them in a charged heavy, Rushdown in a barrage)
            if (_comboLeft == 0 && now >= _nextCombo)
            {
                _comboLeft = style.Barrage ? Random.Range(3, 5) : Random.Range(2, 5);
                _comboHit = 0;
                _finishHeavy = Random.value < (style.ArmoredHeavy ? 0.6f : 0.3f);
                _nextSwing = now + Random.Range(0.05f, 0.2f);
            }
            if (_comboLeft > 0)
            {
                if (now >= _nextSwing)
                {
                    bool last = _comboLeft == 1;
                    if (last && _finishHeavy) StartHeavy(now);
                    else _combat.ServerLight(aim);
                    _comboLeft--;
                    _comboHit++;
                    _nextSwing = now + 0.32f * style.LightRecovery;
                    // the third hit thrown: Rushdown holds Light on into the barrage now and then
                    if (_comboHit == 3 && style.Barrage && Random.value < 0.5f)
                    {
                        _barrageAt = now + FightingStyles.BarrageHold;
                        _comboLeft = 0;
                    }
                    if (_comboLeft == 0) _nextCombo = now + Random.Range(0.7f, 1.5f) * (style.Barrage ? 0.7f : 1f);
                }
                return;
            }
            // between combos: circle a little, sometimes hop back out
            _rd.Move = new Vector2(_strafe * 0.6f, dist < 1.3f ? -0.6f : 0f);
            if (Random.value < 0.004f) _backOffUntil = now + 0.5f;
        }
    }
}
