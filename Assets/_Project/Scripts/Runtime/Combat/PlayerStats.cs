using System;
using System.Collections.Generic;
using System.Globalization;
using FishNet.Component.Spawning;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightMMORPG.Config;
using LightMMORPG.Core;
using LightMMORPG.Player;
using UnityEngine;

namespace LightMMORPG.Combat
{
    /// <summary>Sweep / Spike: the overhaul T3 techniques (Heavy while blocking / Heavy in the air).</summary>
    public enum HitKind : byte { Light, Finisher, Heavy, Blast, Beam, Sweep, Spike }

    /// <summary>
    /// How the victim's body reacts to a blow (overhaul T2), picked by the server and carried by the hit message. None = a blocked blow
    /// (the guard's small recoil). Flinches by where it landed: High (head / chest: the head snaps aside and back) or Body (folds over
    /// it). Stagger = the guard broken; Launched = sent flying by a charged heavy; SpinOut = swept off the feet (or spiked down);
    /// Clash = bounced off a clash (sent by PlayerCombat's clash message, not a hit). Reactions without keyed poses yet play the old
    /// procedural recoil.
    /// </summary>
    public enum HitReaction : byte { None, FlinchHigh, FlinchBody, Stagger, Knockdown, SpinOut, Launched, Clash }

    public static class HitKinds
    {
        /// <summary>The big blows: finishers, heavies, beams and any guard break (longer hit-stop, bigger reactions).</summary>
        public static bool IsBig(HitKind kind, bool guardBreak = false) =>
            guardBreak || kind == HitKind.Finisher || kind == HitKind.Heavy || kind == HitKind.Beam || kind == HitKind.Sweep
            || kind == HitKind.Spike;

        /// <summary>A blow thrown with the body (fists, feet, blade), as opposed to a blast or a beam.</summary>
        public static bool IsMelee(HitKind kind) =>
            kind == HitKind.Light || kind == HitKind.Finisher || kind == HitKind.Heavy || kind == HitKind.Sweep || kind == HitKind.Spike;

        /// <summary>
        /// A blow's hit-stop in seconds (<see cref="CombatMath.HitStop"/>): the server freezes the victim this long and every
        /// client freezes the poses as long. <paramref name="impact"/> = how charged a heavy was.
        /// </summary>
        public static float HitStop(HitKind kind, float impact, bool guardBreak = false) =>
            CombatMath.HitStop(IsBig(kind, guardBreak), kind == HitKind.Heavy ? impact : 0f);
    }

    /// <summary>
    /// Server-authoritative fighter stats. The server owns the Core pools (<see cref="HealthPool"/>, <see cref="EnergyPool"/>,
    /// <see cref="GuardMeter"/>, <see cref="BuffTimer"/>) and mirrors them into SyncVars every tick; clients only read.
    /// Energy regen / hold-to-charge (the motor's replicated Charge input; it also raises the power level, <see cref="AuraReserve"/>),
    /// the aura reserve, guard recovery, Power Surge, KO → down →
    /// respawn and the KO/death score all run here. Name and palette live on <see cref="PlayerIdentity"/>.
    /// </summary>
    public sealed class PlayerStats : NetworkBehaviour
    {
        public static readonly List<PlayerStats> All = new();
        /// <summary>
        /// Client side, every machine: (victim, attacker or null, point, health damage, blocked, guard broken, kind, impact).
        /// Impact 0..1 = how charged a heavy was (0 for every other hit); a charged heavy sends the victim flying.
        /// </summary>
        /// The last value is the body's reaction (<see cref="HitReaction"/>).
        public static event Action<PlayerStats, PlayerStats, Vector3, float, bool, bool, HitKind, float, HitReaction> OnHitFeedback;
        /// <summary>Client side, every machine: (victim, attacker or null).</summary>
        public static event Action<PlayerStats, PlayerStats> OnKnockout;
        /// <summary>Client side, every machine: (dodger, attacker or null, where the blow / blast would have landed).</summary>
        public static event Action<PlayerStats, PlayerStats, Vector3> OnDodge;

        public readonly SyncVar<float> Health = new(CombatConstants.MaxHealth, new SyncTypeSettings(0f));
        public readonly SyncVar<float> Energy = new(CombatConstants.MaxEnergy, new SyncTypeSettings(0.1f));
        public readonly SyncVar<float> Guard = new(CombatConstants.MaxGuard, new SyncTypeSettings(0.1f));
        public readonly SyncVar<bool> GuardBroken = new(false, new SyncTypeSettings(0f));
        public readonly SyncVar<float> SurgeRemaining = new(0f, new SyncTypeSettings(0.25f));
        /// <summary>Power level (share of full strength, 0.1 at the start of a battle; hold Charge to raise it). See <see cref="AuraReserve"/>.</summary>
        public readonly SyncVar<float> Power = new(CombatConstants.StartPower, new SyncTypeSettings(0.1f));
        /// <summary>Aura reserve left (never refills until the next battle / respawn).</summary>
        public readonly SyncVar<float> Aura = new(CombatConstants.AuraReserve, new SyncTypeSettings(0.1f));
        /// <summary>0 while there is aura left, then rising to 1: strength and defence sink.</summary>
        public readonly SyncVar<float> Exhaustion = new(0f, new SyncTypeSettings(0.25f));
        /// <summary>Stamina (overhaul T1), mirrored from the motor's server state (the owner's HUD reads its own predicted motor).</summary>
        public readonly SyncVar<float> Stamina = new(CombatConstants.MaxStamina, new SyncTypeSettings(0.1f));
        /// <summary>Ran out of stamina and hasn't recovered to <see cref="CombatConstants.WindedRecoverAt"/> yet.</summary>
        public readonly SyncVar<bool> Winded = new(false, new SyncTypeSettings(0f));
        public readonly SyncVar<bool> IsDown = new(false, new SyncTypeSettings(0f));
        public readonly SyncVar<float> DownRemaining = new(0f, new SyncTypeSettings(0.2f));
        public readonly SyncVar<int> Kos = new(0, new SyncTypeSettings(0f));
        public readonly SyncVar<int> Deaths = new(0, new SyncTypeSettings(0f));
        /// <summary>Account level shown next to the name (0 = none, e.g. the training dummy; guests are 1).</summary>
        public readonly SyncVar<int> Level = new(0);
        /// <summary>The fighter's validated stat points (<see cref="StatAllocation.Pack"/>); everyone derives <see cref="Numbers"/> from it.</summary>
        public readonly SyncVar<int> Build = new(0);

        public static PlayerStats Local { get; private set; }

        public PlayerIdentity Identity { get; private set; }
        public PlayerMotor Motor { get; private set; }
        public string DisplayName => Identity != null ? Identity.DisplayName.Value : name;
        public bool SurgeActive => SurgeRemaining.Value > 0f;
        /// <summary>Combat numbers from the stat build (all 1 for an unallocated fighter). Same on server and clients.</summary>
        public FighterNumbers Numbers { get; private set; } = FighterNumbers.Base;
        public float MaxHealth => Numbers.MaxHealth(_config.maxHealth);
        public float MaxEnergy => Numbers.MaxEnergy(_config.maxEnergy);
        public float MaxGuard => Numbers.MaxGuard(_config.maxGuard);
        public float MaxAura => Numbers.MaxAura();
        /// <summary>Damage dealt multiplier from the power level and exhaustion (synced values, same everywhere).</summary>
        public float Strength => AuraReserve.Strength(Power.Value, Exhaustion.Value);
        public bool AuraDepleted => Aura.Value <= 0f;
        /// <summary>"Name  Lv 12" for the HUD (just the name when the level is unknown).</summary>
        public string NameWithLevel => Level.Value > 0 ? DisplayName + "  Lv " + Level.Value : DisplayName;
        public float SurgeDuration => _config.powerSurge != null ? _config.powerSurge.duration : CombatConstants.SurgeDuration;

        private GameConfig _config;
        private HealthPool _health;
        private EnergyPool _energy;
        private GuardMeter _guard;
        private readonly BuffTimer _surge = new();
        private readonly AuraReserve _aura = new();
        private float _surgeDamageMultiplier = CombatConstants.SurgeDamageMultiplier;
        private bool _surgePausesRegen = true;
        private PlayerStats _lastAttacker;
        private int _lastSpawn = -1;
        private bool _buildReceived;
        private double _lastDodgeFx = -10.0;
        private static bool _verbose;

        private void Awake()
        {
            _config = GameConfig.Load();
            Identity = GetComponent<PlayerIdentity>();
            Motor = GetComponent<PlayerMotor>();
            _health = new HealthPool(_config.maxHealth, _config.knockedOutDuration);
            _energy = new EnergyPool(_config.maxEnergy, _config.energyRegenPerSecond, _config.energyChargePerSecond);
            _guard = new GuardMeter(_config.maxGuard, CombatConstants.GuardRecoverPerSecond, _config.guardBreakStun);
            _verbose = Array.IndexOf(Environment.GetCommandLineArgs(), "-netlog") >= 0;
            Health.OnChange += OnHealthChanged;
            Build.OnChange += (_, next, _) => Numbers = FighterStats.Compute(StatAllocation.Unpack(next));
        }

        public override void OnStartNetwork()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        public override void OnStopNetwork()
        {
            All.Remove(this);
            if (Local == this) Local = null;
        }

        public override void OnStartClient()
        {
            Numbers = FighterStats.Compute(StatAllocation.Unpack(Build.Value)); // late joiners: value already synced
            if (!IsOwner) return;
            Local = this;
            // signed-in players bring their level and stat points; guests keep the base stats
            var account = Accounts.AccountStore.Instance.Current;
            if (account != null) CmdSetBuild(account.Level, account.stats.Pack());
        }

        /// <summary>
        /// Owner → server, once per spawn: account level and stat points. The server never trusts the totals: the level
        /// is clamped to 1–50 and an allocation that does not fit it (over-spent, over the per-stat cap) is dropped.
        /// Accounts are device-local for now, so the level itself is the client's word until there are online accounts.
        /// </summary>
        [ServerRpc]
        private void CmdSetBuild(int level, int packed)
        {
            if (_buildReceived) return; // no re-sending mid-match
            _buildReceived = true;
            level = FighterStats.ClampLevel(level);
            var claimed = StatAllocation.Unpack(packed);
            var build = FighterStats.Validated(level, claimed);
            if (build != claimed) Debug.Log("[Stats] " + DisplayName + " sent an invalid build (" + claimed + ") for level " + level + ": using base stats");
            Level.Value = level;
            ServerApplyBuild(build);
        }

        /// <summary>Server: use this stat build (max health / energy / guard keep their current fill, speed goes to the motor).</summary>
        [Server]
        public void ServerApplyBuild(StatAllocation build)
        {
            Build.Value = build.Pack();
            Numbers = FighterStats.Compute(build);
            _health.SetMax(MaxHealth);
            _energy.Configure(MaxEnergy, _config.energyRegenPerSecond * Numbers.EnergyRegenMultiplier,
                _config.energyChargePerSecond * Numbers.EnergyRegenMultiplier);
            _guard.SetMax(MaxGuard);
            _aura.SetMax(MaxAura);
            if (Motor != null) Motor.ServerSetStatSpeed(Numbers.SpeedMultiplier);
            PushAll();
            Debug.Log("[Stats] " + DisplayName + " level " + Level.Value + " build " + build + " hp=" + MaxHealth.ToString("F0", CultureInfo.InvariantCulture));
        }

        public override void OnStartServer()
        {
            TimeManager.OnTick += ServerTick;
            if (Owner.IsValid) Level.Value = 1; // until the owner reports its account level
            PushAll();
        }

        public override void OnStopServer()
        {
            if (TimeManager != null) TimeManager.OnTick -= ServerTick;
        }

        private void OnHealthChanged(float prev, float next, bool asServer)
        {
            // Client-side sync log for the smoke test (non-host client only, so it proves replication).
            if (_verbose && !asServer && !IsServerStarted && Mathf.Abs(prev - next) > 0.01f)
                Debug.Log("[Sync] " + DisplayName + " hp " + prev.ToString("F0", CultureInfo.InvariantCulture) + " -> " + next.ToString("F0", CultureInfo.InvariantCulture));
        }

        // ---------------- server ----------------

        private void ServerTick()
        {
            float dt = (float)TimeManager.TickDelta;
            if (_health.IsKnockedOut)
            {
                if (_health.Tick(dt)) ServerRespawn();
                else
                {
                    Motor.ServerStun(_health.DownRemaining + 0.2f); // no input while down (a launched KO still flies and lands)
                    DownRemaining.Value = _health.DownRemaining;
                }
                return;
            }

            if (_surge.Tick(dt)) EndSurge();
            _energy.RegenPaused = _surge.IsActive && _surgePausesRegen;
            _energy.Tick(dt, Motor != null && Motor.IsCharging);
            _aura.Tick(dt, Motor != null && Motor.IsCharging, CombatConstants.PowerChargePerSecond * Numbers.EnergyRegenMultiplier);
            _guard.Tick(dt, Motor != null && Motor.IsBlocking);
            PushAll();
        }

        private void PushAll()
        {
            Health.Value = _health.Current;
            Energy.Value = _energy.Current;
            Guard.Value = _guard.Current;
            GuardBroken.Value = _guard.IsBroken;
            SurgeRemaining.Value = _surge.Remaining;
            Power.Value = _aura.Power;
            Aura.Value = _aura.Current;
            Exhaustion.Value = _aura.Exhaustion;
            IsDown.Value = _health.IsKnockedOut;
            DownRemaining.Value = _health.DownRemaining;
            if (Motor != null)
            {
                Stamina.Value = Motor.Stamina;
                Winded.Value = Motor.Winded;
            }
        }

        /// <summary>Server: full health, energy and guard (training dummy recovering between combos). Ignored while down.</summary>
        [Server]
        public void ServerRestore()
        {
            if (_health.IsKnockedOut) return;
            _health.Reset();
            _energy.Refill();
            _guard.Reset();
            _aura.Reset();
            if (Motor != null) Motor.ServerRefillStamina();
            PushAll();
        }

        [Server] public bool ServerCanAct() => !_health.IsKnockedOut && (Motor == null || !Motor.IsStunned);
        [Server] public bool ServerHasEnergy(float amount) => _energy.CanSpend(amount);

        [Server]
        public bool ServerTrySpendEnergy(float amount)
        {
            if (!_energy.TrySpend(amount)) return false;
            Energy.Value = _energy.Current;
            return true;
        }

        [Server] public bool ServerHasAura(float amount) => _aura.CanSpend(amount);

        /// <summary>Server: spend aura reserve (energy attacks, later specials). False (nothing spent) when there isn't enough.</summary>
        [Server]
        public bool ServerTrySpendAura(float amount)
        {
            if (!_aura.TrySpend(amount)) return false;
            Aura.Value = _aura.Current;
            return true;
        }

        [Server]
        public bool ServerActivateSurge(AbilityDefinition def)
        {
            if (_surge.IsActive || _health.IsKnockedOut) return false;
            _surge.Activate(def.duration);
            _surgeDamageMultiplier = def.damageMultiplier;
            _surgePausesRegen = def.pausesEnergyRegen;
            Motor.ServerSetSpeedMultiplier(def.speedMultiplier);
            SurgeRemaining.Value = _surge.Remaining;
            Debug.Log("[Combat] " + DisplayName + " Power Surge ON (" + def.duration + " s)");
            return true;
        }

        private void EndSurge()
        {
            _surge.Clear();
            if (Motor != null) Motor.ServerSetSpeedMultiplier(1f);
            SurgeRemaining.Value = 0f;
        }

        /// <summary>Server: in the dodge window of a dash or a rush (blows and blasts slip past, see <see cref="ServerApplyHit"/>).</summary>
        public bool ServerIsEvading => Motor != null && Motor.IsEvading && !_health.IsKnockedOut;

        /// <summary>
        /// Server: resolve one hit on this player. Applies surge (attacker) and block (this player), guard drain/break,
        /// hitstun + knockback through the motor, KO. Returns false if the hit was ignored (already down, or dodged: the first
        /// moments of a dash slip past every blow and blast, and everyone sees an afterimage).
        /// <paramref name="impact"/> (0..1) = how charged a heavy was: a blocked charged heavy pushes the guard back further,
        /// and clients scale the hit-stop, shake and launch with it. The victim holds still for the blow's hit-stop
        /// (<see cref="HitKinds.HitStop"/>) before the knockback carries them away, as long as every client freezes the poses.
        /// </summary>
        [Server]
        public bool ServerApplyHit(PlayerStats attacker, float baseDamage, float hitstun, Vector3 knockback, Vector3 point, HitKind kind, float impact = 0f)
        {
            impact = Mathf.Clamp01(impact);
            if (_health.IsKnockedOut) return false;
            if (Motor != null && Motor.IsDowned) return false;   // on the floor or mid-tech (overhaul T2): nothing lands
            if (attacker != this && ServerIsEvading)
            {
                double now = Time.timeAsDouble;
                if (now - _lastDodgeFx > 0.25)
                {
                    _lastDodgeFx = now;
                    Motor.ServerRefundStamina(CombatConstants.StaminaDodgeRefund);   // a perfect dodge pays some of the dash back
                    RpcDodge(attacker != null ? attacker.NetworkObject : null, point);
                }
                Debug.Log("[Combat] " + DisplayName + " dodged " + (attacker != null ? attacker.DisplayName : "?") + "'s " + kind);
                return false;
            }
            bool surging = attacker != null && attacker._surge.IsActive;
            float dmgBase = surging ? baseDamage * attacker._surgeDamageMultiplier / CombatConstants.SurgeDamageMultiplier : baseDamage;
            // stat builds: attacker's Power, this player's Defense (both exactly 1 without points)
            if (attacker != null) dmgBase *= attacker.Numbers.DamageMultiplier;
            dmgBase *= Numbers.DamageTakenMultiplier;
            // power level (10 % at the start of a battle, charge to raise it) and exhaustion once the aura is spent
            if (attacker != null) dmgBase *= attacker._aura.StrengthMultiplier;
            dmgBase *= _aura.DamageTakenMultiplier;
            bool blocking = Motor != null && Motor.IsBlocking && !_guard.IsBroken;
            DamageResult r = DamageCalculator.Calculate(dmgBase, surging, blocking);

            bool guardBroke = false;
            Vector3 flat = new Vector3(knockback.x, 0f, knockback.z);
            // the spike (T3) drives an airborne fighter down into a ground bounce and the knockdown; on the ground it's a plain blow
            bool spiked = kind == HitKind.Spike && Motor != null && !Motor.IsGrounded;
            if (blocking)
            {
                // winded: the guard gives way faster; a sweep (T3) takes x3 and goes under the guard anyway
                bool sweep = kind == HitKind.Sweep;
                guardBroke = _guard.Drain(r.GuardDamage * (Motor.Winded ? CombatConstants.WindedGuardDamageMultiplier : 1f)
                                          * (sweep ? CombatConstants.SweepGuardMultiplier : 1f));
                float push = CombatMath.BlockedPushSpeed * (1f + 2f * impact);   // a charged heavy shoves the guard back up to 3x
                float freeze = HitKinds.HitStop(kind, impact, guardBroke);       // block-stop: held for the impact, then pushed back
                if (spiked) Motor.ServerSpike(knockback, hitstun, freeze);
                else if (sweep) Motor.ServerApplyKnockback(knockback, hitstun, freeze);   // swept off the feet through the block
                else if (guardBroke) Motor.ServerApplyKnockback(flat.normalized * push * 1.5f, _guard.BreakStunDuration, freeze);
                else Motor.ServerApplyKnockback(flat.normalized * push, 0f, freeze);
            }
            else if (spiked) Motor.ServerSpike(knockback, hitstun, HitKinds.HitStop(kind, impact));
            else if (Motor != null)
            {
                if (kind == HitKind.Spike) knockback.y = Mathf.Max(0f, knockback.y);   // a spike on someone standing: no slam
                Motor.ServerApplyKnockback(knockback, hitstun, HitKinds.HitStop(kind, impact));
            }

            if (attacker != null && attacker != this) _lastAttacker = attacker;
            bool ko = _health.ApplyDamage(r.HealthDamage);
            PushAll();

            Debug.Log("[Combat] " + (attacker != null ? attacker.DisplayName : "?") + " hit " + DisplayName + " " + kind +
                      (kind == HitKind.Heavy ? " charge=" + impact.ToString("F2", CultureInfo.InvariantCulture) : "") +
                      " dmg=" + r.HealthDamage.ToString("F0", CultureInfo.InvariantCulture) + (blocking ? " (blocked)" : "") +
                      (guardBroke ? " GUARD BREAK" : "") + " hp=" + _health.Current.ToString("F0", CultureInfo.InvariantCulture));

            byte flags = (byte)((blocking ? 1 : 0) | (guardBroke ? 2 : 0) | ((int)PickReaction(kind, point, blocking, guardBroke, spiked) << 2));
            RpcHitFeedback(attacker != null ? attacker.NetworkObject : null, point, r.HealthDamage, flags, (byte)kind, (byte)Mathf.RoundToInt(impact * 255f));
            if (ko) ServerKnockout();
            return true;
        }

        /// <summary>
        /// Server: the body's reaction to a blow (sent in the hit message's flags, bits 2-5). A charged heavy launches, a broken guard
        /// staggers, a blocked blow is only the guard's recoil; anything else flinches by how high it landed on the body (the head and
        /// chest from <see cref="CombatConstants.FlinchHighFrom"/> of the body's height up, the gut and legs below). A sweep spins the
        /// victim out (blocked or not; the knockdown follows the landing), so does a spike that slams an airborne fighter down.
        /// </summary>
        private HitReaction PickReaction(HitKind kind, Vector3 point, bool blocked, bool guardBroke, bool spiked)
        {
            if (kind == HitKind.Sweep || spiked) return HitReaction.SpinOut;
            if (guardBroke) return HitReaction.Stagger;
            if (blocked) return HitReaction.None;
            if (kind == HitKind.Heavy) return HitReaction.Launched;
            var col = Motor != null ? Motor.GetComponent<Collider>() : null;
            Bounds b = col != null ? col.bounds : new Bounds(transform.position + Vector3.up * 1.15f, new Vector3(1f, 2.3f, 1f));
            float h = (point.y - b.min.y) / Mathf.Max(0.5f, b.size.y);
            return h >= CombatConstants.FlinchHighFrom ? HitReaction.FlinchHigh : HitReaction.FlinchBody;
        }

        private void ServerKnockout()
        {
            EndSurge();
            Deaths.Value++;
            PlayerStats killer = _lastAttacker;
            if (killer != null && killer != this && killer.IsSpawned) killer.Kos.Value++;
            Motor.ServerStun(_health.DownRemaining + 0.2f);   // the finishing blow's knockback carries on (a heavy KO flies)
            PushAll();
            Debug.Log("[Combat] KO! " + DisplayName + " knocked out by " + (killer != null ? killer.DisplayName : "?") +
                      " — score " + (killer != null ? killer.DisplayName + " KOs=" + killer.Kos.Value + ", " : "") + DisplayName + " deaths=" + Deaths.Value);
            RpcKnockout(killer != null ? killer.NetworkObject : null);
            _lastAttacker = null;
        }

        private void ServerRespawn()
        {
            _health.Reset();
            _energy.Refill();
            _guard.Reset();
            _aura.Reset(); // a new battle: back to 10 % power, full aura
            EndSurge();
            Motor.ServerRefillStamina();
            Vector3 pos = transform.position + Vector3.up;
            var spawner = FindAnyObjectByType<PlayerSpawner>();
            if (spawner != null && spawner.Spawns != null && spawner.Spawns.Length > 0)
            {
                int i = CombatMath.PickSpawn(spawner.Spawns.Length, UnityEngine.Random.value, _lastSpawn);
                _lastSpawn = i;
                if (spawner.Spawns[i] != null) pos = spawner.Spawns[i].position;
            }
            Motor.ServerTeleport(pos);
            PushAll();
            Debug.Log("[Combat] Respawn " + DisplayName + " at (" + pos.x.ToString("F1", CultureInfo.InvariantCulture) + ", " +
                      pos.z.ToString("F1", CultureInfo.InvariantCulture) + ") hp=" + _health.Current);
        }

        // ---------------- observers ----------------

        [ObserversRpc]
        private void RpcHitFeedback(NetworkObject attacker, Vector3 point, float damage, byte flags, byte kind, byte impact)
        {
            PlayerStats a = attacker != null ? attacker.GetComponent<PlayerStats>() : null;
            OnHitFeedback?.Invoke(this, a, point, damage, (flags & 1) != 0, (flags & 2) != 0, (HitKind)kind, impact / 255f, (HitReaction)((flags >> 2) & 15));
        }

        [ObserversRpc]
        private void RpcKnockout(NetworkObject attacker)
        {
            PlayerStats a = attacker != null ? attacker.GetComponent<PlayerStats>() : null;
            OnKnockout?.Invoke(this, a);
        }

        [ObserversRpc]
        private void RpcDodge(NetworkObject attacker, Vector3 point)
        {
            PlayerStats a = attacker != null ? attacker.GetComponent<PlayerStats>() : null;
            OnDodge?.Invoke(this, a, point);
        }
    }
}
