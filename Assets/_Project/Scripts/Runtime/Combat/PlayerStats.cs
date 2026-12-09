using System;
using System.Collections.Generic;
using System.Globalization;
using FishNet.Component.Spawning;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using LightMMORPG.Config;
using LightMMORPG.Core;
using LightMMORPG.Networking;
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
    public sealed partial class PlayerStats : NetworkBehaviour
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
        /// <summary>Client side, every machine (overhaul T4): (parrier, the parried attacker or null, where the blow met the guard).</summary>
        public static event Action<PlayerStats, PlayerStats, Vector3> OnParry;
        /// <summary>Client side, every machine: (victim, attacker or null, point): the blow was a counter hit (x1.5 after a parry).</summary>
        public static event Action<PlayerStats, PlayerStats, Vector3> OnCounterHit;
        /// <summary>
        /// Client side, every machine (duel plane D4): (victim, attacker or null, point, side, blocked): a blow landed from the
        /// flank (double guard cost, the victim turned round) or from behind (unblockable, longer stun).
        /// </summary>
        public static event Action<PlayerStats, PlayerStats, Vector3, HitAngle, bool> OnAngleHit;
        /// <summary>
        /// Client side, every machine (targeted combat T1): (victim, attacker or null, point, zone, height, wrong guard): where a
        /// melee blow landed and which guard it beat. Wrong guard = the victim was guarding, but at the other height (a low
        /// under a standing guard, an overhead over a down guard). Raised right after <see cref="OnHitFeedback"/>.
        /// </summary>
        public static event Action<PlayerStats, PlayerStats, Vector3, HitZone, AttackHeight, bool> OnZoneHit;
        /// <summary>Client side, every machine (targeted combat T1): (croucher, attacker or null, point): a head strike passed over a crouch.</summary>
        public static event Action<PlayerStats, PlayerStats, Vector3> OnDuck;
        /// <summary>Every machine (targeted combat T1): the zone of the last blow that landed on this fighter (from the hit message).</summary>
        public HitZone LastHitZone { get; private set; }
        /// <summary>Client side, every machine: (armored fighter, attacker or null, point): a Breaker's wind-up soaked a light blow.</summary>
        public static event Action<PlayerStats, PlayerStats, Vector3> OnArmor;
        /// <summary>Client side, every machine: (fighter, previous style, new style).</summary>
        public static event Action<PlayerStats, FightingStyle, FightingStyle> OnStyleChanged;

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
        public readonly SyncVar<bool> IsDown = new(false, new SyncTypeSettings(0f));
        public readonly SyncVar<float> DownRemaining = new(0f, new SyncTypeSettings(0.2f));
        public readonly SyncVar<int> Kos = new(0, new SyncTypeSettings(0f));
        public readonly SyncVar<int> Deaths = new(0, new SyncTypeSettings(0f));
        /// <summary>Account level shown next to the name (0 = none, e.g. the training dummy; guests are 1).</summary>
        public readonly SyncVar<int> Level = new(0);
        /// <summary>The fighter's validated stat points (<see cref="StatAllocation.Pack"/>); everyone derives <see cref="Numbers"/> from it.</summary>
        public readonly SyncVar<int> Build = new(0);
        /// <summary>The fighting style (<see cref="FightingStyle"/>, overhaul T4), validated by the server (<see cref="ServerSetStyle"/>).</summary>
        public readonly SyncVar<byte> Style = new((byte)FightingStyles.Default, new SyncTypeSettings(0f));
        /// <summary>
        /// The loadout the server accepted at spawn (overhaul T5, <see cref="Core.Loadout.Encode"/>; "" until it arrives, and for the
        /// dummy): the hotbar's weapons, styles and battle items (overhaul T6).
        /// </summary>
        public readonly SyncVar<string> LoadoutCode = new(string.Empty, new SyncTypeSettings(0f));

        public static PlayerStats Local { get; private set; }

        public PlayerIdentity Identity { get; private set; }
        public PlayerMotor Motor { get; private set; }
        public PlayerCombat Combat { get; private set; }
        /// <summary>The accepted loadout (<see cref="LoadoutCode"/>; the level-1 default until it arrives).</summary>
        public Loadout Loadout { get; private set; } = Loadout.Default(1);
        public string DisplayName => Identity != null ? Identity.DisplayName.Value : name;
        public bool SurgeActive => SurgeRemaining.Value > 0f;
        /// <summary>Combat numbers from the stat build (all 1 for an unallocated fighter). Same on server and clients.</summary>
        public FighterNumbers Numbers { get; private set; } = FighterNumbers.Base;
        public float MaxHealth => Numbers.MaxHealth(_config.maxHealth) * StyleInfo.MaxHealth;
        public float MaxEnergy => Numbers.MaxEnergy(_config.maxEnergy);
        public float MaxGuard => Numbers.MaxGuard(_config.maxGuard) * StyleInfo.MaxGuard;
        /// <summary>The fighting style's data (synced, same everywhere).</summary>
        public StyleData StyleInfo => FightingStyles.Get(Style.Value);
        public FightingStyle FightingStyle => (FightingStyle)Style.Value;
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
        // overhaul T4 (server): Counter's parry window (opened by a Block press) and the counter hit it earns, the last style change
        private bool _blockWasHeld;
        private double _parryOpenAt = -10.0, _lastBlockPress = -10.0, _counterUntil = -10.0, _styleChangedAt = -10.0;
        // duel plane D3 (server): the last Step, and the counter hit earned by stepping past a linear blow
        private double _lastSidestepAt = -10.0, _dodgeCounterUntil = -10.0;
        private static bool _verbose;

        private void Awake()
        {
            _config = GameConfig.Load();
            Identity = GetComponent<PlayerIdentity>();
            Motor = GetComponent<PlayerMotor>();
            if (Motor != null) Motor.ServerSidestepped += () =>
            {
                ServerTrySpendEnergy(CombatConstants.SidestepEnergy);   // duel plane D2
                _lastSidestepAt = Time.timeAsDouble;                    // D3: the dodge window
            };
            Combat = GetComponent<PlayerCombat>();
            LoadoutCode.OnChange += (_, next, _) => Loadout = Loadout.Validated(Loadout.Decode(next), Progression.MaxLevel);
            _health = new HealthPool(_config.maxHealth, _config.knockedOutDuration);
            _energy = new EnergyPool(_config.maxEnergy, _config.energyRegenPerSecond, _config.energyChargePerSecond);
            _guard = new GuardMeter(_config.maxGuard, CombatConstants.GuardRecoverPerSecond, _config.guardBreakStun);
            _verbose = Array.IndexOf(Environment.GetCommandLineArgs(), "-netlog") >= 0;
            Health.OnChange += OnHealthChanged;
            Build.OnChange += (_, next, _) => Numbers = FighterStats.Compute(StatAllocation.Unpack(next));
            Style.OnChange += (prev, next, asServer) =>
            {
                if (asServer && !IsClientStarted) return;
                if (prev != next) OnStyleChanged?.Invoke(this, (FightingStyle)prev, (FightingStyle)next);
            };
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
            if (!string.IsNullOrEmpty(LoadoutCode.Value)) Loadout = Loadout.Validated(Loadout.Decode(LoadoutCode.Value), Progression.MaxLevel);
            if (!IsOwner) return;
            Local = this;
            // signed-in players bring their level, stat points and loadout; guests level 1, the base stats and this run's loadout
            var store = Accounts.AccountStore.Instance;
            var account = store.Current;
            CmdSetBuild(account != null ? account.Level : 1, account != null ? account.stats.Pack() : 0, store.Loadout.Encode());
        }

        /// <summary>Training (a private local match): every piece of gear is allowed, whatever the level (overhaul T5).</summary>
        public static bool TrainingMatch => NetworkBootstrap.Instance != null && NetworkBootstrap.Instance.StartedMode == NetMode.Training;

        /// <summary>
        /// Server (and the owner's prediction, same rules): may this fighter use this gear now? In training, or for the ownerless dummy,
        /// any; otherwise only what's in the accepted loadout.
        /// </summary>
        public bool ServerAllows(GearData g)
        {
            if (g == null) return false;
            if (TrainingMatch || !Owner.IsValid) return true;
            return Loadout.Contains(g.Id);
        }

        /// <summary>The swap key's next weapon after <paramref name="current"/>: the other loadout weapon (training: the next of all).</summary>
        public GearData NextWeapon(GearData current) => NextOf(GearKind.Weapon, current);

        /// <summary>The swap key's next style: the other loadout style (training: the next of all); the current one if there's no other.</summary>
        public FightingStyle NextStyle()
        {
            var g = NextOf(GearKind.Style, Gear.ForStyle(FightingStyle));
            return g != null ? g.Style : FightingStyle;
        }

        private GearData NextOf(GearKind kind, GearData current)
        {
            var list = new List<GearData>();
            if (TrainingMatch) list.AddRange(Gear.OfKind(kind));
            else
                for (int i = 0; i < Gear.Slots(kind); i++)
                {
                    var g = Loadout.GearAt(kind, i);
                    if (g != null) list.Add(g);
                }
            if (list.Count == 0) return current;
            int at = current != null ? list.IndexOf(current) : -1;
            return list[(at + 1) % list.Count];
        }

        /// <summary>
        /// Owner → server, once per spawn: account level and stat points. The server never trusts the totals: the level
        /// is clamped to 1–50 and an allocation that does not fit it (over-spent, over the per-stat cap) is dropped.
        /// Accounts are device-local for now, so the level itself is the client's word until there are online accounts.
        /// </summary>
        [ServerRpc]
        private void CmdSetBuild(int level, int packed, string loadout)
        {
            if (_buildReceived) return; // no re-sending mid-match
            _buildReceived = true;
            level = FighterStats.ClampLevel(level);
            var claimed = StatAllocation.Unpack(packed);
            var build = FighterStats.Validated(level, claimed);
            if (build != claimed) Debug.Log("[Stats] " + DisplayName + " sent an invalid build (" + claimed + ") for level " + level + ": using base stats");
            Level.Value = level;
            ServerApplyBuild(build);
            ServerApplyLoadout(Loadout.Decode(loadout), TrainingMatch ? Progression.MaxLevel : level);
        }

        /// <summary>
        /// Server: accept a loadout (overhaul T5): validated against <paramref name="level"/> (locked or unknown gear dropped, the
        /// defaults fill the gaps), synced in <see cref="LoadoutCode"/>; the fighter starts with its first weapon and first style.
        /// </summary>
        [Server]
        public void ServerApplyLoadout(Loadout claimed, int level)
        {
            var l = Loadout.Validated(claimed, level);
            if (claimed != null && !l.SameAs(claimed))
                Debug.Log("[Stats] " + DisplayName + " loadout " + claimed.Encode() + " not allowed at level " + level + ": using " + l.Encode());
            Loadout = l;
            LoadoutCode.Value = l.Encode();
            var style = l.GearAt(GearKind.Style, 0);
            ServerSetStyle(style != null ? style.Style : FightingStyles.Default, force: true);
            var weapon = l.GearAt(GearKind.Weapon, 0);
            if (Combat != null)
            {
                Combat.ServerSetWeapon(weapon != null ? weapon.WeaponCode : Gear.FistsCode, force: true);
                Combat.ServerResetItems();   // overhaul T6: the items' charges for this life
            }
            Debug.Log("[Stats] " + DisplayName + " loadout " + l.Encode());
        }

        /// <summary>
        /// Owner -> server: switch to this fighting style (the hotbar, overhaul T6). The server checks it's a real style, the fighter can
        /// act and nothing of theirs is running, and the last switch was <see cref="FightingStyles.SwitchCooldown"/> ago.
        /// It must also be in the loadout (overhaul T5; training: any style).
        /// </summary>
        [ServerRpc]
        public void CmdSetStyle(byte style)
        {
            if (ServerSetStyle((FightingStyle)style)) { if (Combat != null) Combat.ServerStyleSwapped(); }   // the flourish holds attacks
            else if (Combat != null) Combat.ServerStyleRefused();                                          // the owner's cooldown is cleared
        }

        /// <summary>
        /// Server: change fighting style. False (nothing changed) when refused. Max health and guard keep their fill, the motor gets
        /// the movement modifiers (predicted through its reconcile), the guard its recovery speed.
        /// <paramref name="force"/> skips the checks (the training dummy's style picked in the pause menu).
        /// </summary>
        [Server]
        public bool ServerSetStyle(FightingStyle style, bool force = false)
        {
            if (!FightingStyles.IsValid((byte)style) || (byte)style == Style.Value) return false;
            if (!force)
            {
                if (!ServerAllows(Gear.ForStyle(style))) return false;   // overhaul T5: only the loadout's styles (training: any)
                var combat = GetComponent<PlayerCombat>();
                // the cooldown with a little slack for the owner's timing jitter (the owner gates on the full 4 s)
                if (!ServerCanAct() || Time.timeAsDouble - _styleChangedAt < FightingStyles.SwitchCooldown - 0.15
                    || (combat != null && (!combat.ServerHotbarFree || combat.ServerBarraging))) return false;
            }
            _styleChangedAt = Time.timeAsDouble;
            Style.Value = (byte)style;
            ApplyStyle();
            Debug.Log("[Stats] " + DisplayName + " style " + style);
            return true;
        }

        /// <summary>Server: the style's max health / guard and guard recovery; the motor's modifiers.</summary>
        private void ApplyStyle()
        {
            _health.SetMax(MaxHealth);
            _guard.SetMax(MaxGuard);
            _guard.SetRecoverRate(CombatConstants.GuardRecoverPerSecond * StyleInfo.GuardRecovery);
            if (Motor != null) Motor.ServerSetStyle(FightingStyle);
            _counterUntil = -10.0;
            _dodgeCounterUntil = -10.0;
            PushAll();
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
            ServerDuelEnd();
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
            ServerDuelTick();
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
            TrackParry();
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

        // ---------------- fighting styles (overhaul T4): parry, counter hit, armor ----------------

        /// <summary>
        /// Server tick: a fresh Block press (not one within <see cref="FightingStyles.ParryRearm"/> of the last) opens the parry window.
        /// Only a Counter fighter parries (<see cref="TryParry"/>), but every press is tracked so a style switch doesn't open one.
        /// </summary>
        private void TrackParry()
        {
            bool held = Motor != null && Motor.IsBlocking;
            if (held && !_blockWasHeld)
            {
                double now = Time.timeAsDouble;
                if (now - _lastBlockPress >= FightingStyles.ParryRearm) _parryOpenAt = now;
                _lastBlockPress = now;
            }
            _blockWasHeld = held;
        }

        /// <summary>Server: a parry (counter hit) earned and not spent yet.</summary>
        public bool ServerCounterReady => Time.timeAsDouble < _counterUntil;

        /// <summary>
        /// Server, a blow about to land on this fighter: Counter's parry. Block pressed at most <see cref="FightingStyles.ParryWindow"/>
        /// ago, still held, guard not broken, and a fist / foot / blade blow (a sweep goes under the guard; a Breaker's armored heavy
        /// can't be parried). The blow does nothing, the attacker is staggered and loses every blow still on its way, and this
        /// fighter's next blow is a counter hit.
        /// </summary>
        private bool TryParry(PlayerStats attacker, HitKind kind, Vector3 point)
        {
            if (attacker == null || attacker == this || !StyleInfo.Parry || Motor == null || !Motor.IsBlocking || _guard.IsBroken) return false;
            if (kind != HitKind.Light && kind != HitKind.Finisher && kind != HitKind.Heavy) return false;
            if (kind == HitKind.Heavy && attacker.StyleInfo.ArmoredHeavy) return false;   // Breaker beats Counter: armor through the parry
            double now = Time.timeAsDouble;
            if (now - _parryOpenAt > FightingStyles.ParryWindow) return false;
            _parryOpenAt = -10.0;
            _counterUntil = now + FightingStyles.CounterHitWindow;
            var theirCombat = attacker.GetComponent<PlayerCombat>();
            if (theirCombat != null) theirCombat.ServerCancelStrikes();
            if (attacker.Motor != null)
            {
                Vector3 dir = attacker.transform.position - transform.position;
                dir.y = 0f;
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : -Motor.Forward;
                attacker.Motor.ServerApplyKnockback(dir * FightingStyles.ParryPush, FightingStyles.ParryStagger, CombatMath.HitStopLight);
            }
            Motor.ServerApplyKnockback(Vector3.zero, 0f, CombatMath.HitStopLight);   // the parrier holds the deflection for the freeze
            Debug.Log("[Combat] " + DisplayName + " PARRIED " + attacker.DisplayName + "'s " + kind);
            RpcParry(attacker.NetworkObject, point);
            return true;
        }

        /// <summary>Server: in the dodge window of a dash or a rush (blows and blasts slip past, see <see cref="ServerApplyHit"/>).</summary>
        public bool ServerIsEvading => Motor != null && Motor.IsEvading && !_health.IsKnockedOut;

        /// <summary>
        /// Server (duel plane D3): a Step taken a moment ago (its <see cref="CombatConstants.SidestepTime"/> plus
        /// <see cref="CombatConstants.SidestepDodgeGrace"/>): linear blows, blasts and beams arriving now were aimed where this
        /// fighter was and slip past; tracking blows still land (<see cref="PlayerCombat"/>'s melee check decides which).
        /// </summary>
        public bool ServerSidestepDodging => !_health.IsKnockedOut && (Motor == null || !Motor.IsDowned)
            && Time.timeAsDouble - _lastSidestepAt <= CombatConstants.SidestepTime + CombatConstants.SidestepDodgeGrace;

        /// <summary>
        /// Server (duel plane D3): a linear blow stepped past. Nothing lands; everyone sees the dodge (afterimage, DODGE for the
        /// dodger) and this fighter's next blow within <see cref="CombatConstants.DodgeCounterWindow"/> is a counter hit.
        /// </summary>
        [Server]
        public void ServerSidestepDodge(PlayerStats attacker, Vector3 point, HitKind kind)
        {
            double now = Time.timeAsDouble;
            if (attacker != null && attacker != this) _dodgeCounterUntil = now + CombatConstants.DodgeCounterWindow;
            if (now - _lastDodgeFx > 0.25)
            {
                _lastDodgeFx = now;
                RpcDodge(attacker != null ? attacker.NetworkObject : null, point);
            }
            Debug.Log("[Combat] " + DisplayName + " stepped past " + (attacker != null ? attacker.DisplayName : "?") + "'s " + kind);
            ServerDuelRefresh(attacker);
        }

        /// <summary>
        /// Server: resolve one hit on this player. Applies surge (attacker) and block (this player), guard drain/break,
        /// hitstun + knockback through the motor, KO. Returns false if the hit was ignored (already down, or dodged: the first
        /// moments of a dash slip past every blow and blast, and everyone sees an afterimage).
        /// <paramref name="impact"/> (0..1) = how charged a heavy was: a blocked charged heavy pushes the guard back further,
        /// and clients scale the hit-stop, shake and launch with it. The victim holds still for the blow's hit-stop
        /// (<see cref="HitKinds.HitStop"/>) before the knockback carries them away, as long as every client freezes the poses.
        /// </summary>
        [Server]
        public bool ServerApplyHit(PlayerStats attacker, float baseDamage, float hitstun, Vector3 knockback, Vector3 point, HitKind kind, float impact = 0f,
                                   bool tracks = false, HitZone moveZone = HitZone.None, AttackHeight moveHeight = AttackHeight.Mid)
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
                    RpcDodge(attacker != null ? attacker.NetworkObject : null, point);
                }
                Debug.Log("[Combat] " + DisplayName + " dodged " + (attacker != null ? attacker.DisplayName : "?") + "'s " + kind);
                ServerDuelRefresh(attacker);
                return false;
            }
            // duel plane D4: the side it came from. Front: normal; flank: double guard cost and the victim is turned round;
            // back: no guard, no parry, a longer stun (the free follow-up)
            Vector3 towards = BlowSource(attacker, knockback, kind);
            HitAngle angle = Motor != null ? CombatMath.BlowAngle(Motor.FacingYaw, towards) : HitAngle.Front;
            // targeted combat T1: the zone (where it lands: the reaction) and the height (which guard stops it)
            bool melee = HitKinds.IsMelee(kind);
            HitZone zone = ResolveZone(attacker, melee, moveZone, angle, point, out bool fromAir);
            AttackHeight height = melee ? HitZones.ResolveHeight(fromAir ? AttackHeight.Overhead : moveHeight, zone, angle)
                                        : angle == HitAngle.Back ? AttackHeight.Back : AttackHeight.Mid;
            bool crouching = Motor != null && Motor.IsCrouching;
            if (melee && attacker != this && HitZones.WhiffsOverCrouch(zone, crouching))
            {
                // a head strike over a crouch: nothing lands, nothing is blocked, the attacker's recovery is open
                RpcDuck(attacker != null ? attacker.NetworkObject : null, point);
                Debug.Log("[Combat] " + DisplayName + " ducked under " + (attacker != null ? attacker.DisplayName : "?") + "'s " + kind + " (" + zone + ")");
                return false;
            }
            ServerDuelLink(attacker);   // duel plane D1: a blow that lands or meets the guard links the pair 1v1
            GuardHeight guard = Motor != null && !_guard.IsBroken && angle != HitAngle.Back ? Motor.Guard : GuardHeight.None;
            bool guardMatches = HitZones.Blocks(guard, height);
            bool wrongGuard = guard != GuardHeight.None && !guardMatches;   // a low under a standing guard, an overhead over a down one
            if (guardMatches && TryParry(attacker, kind, point)) return false;   // Counter (overhaul T4): nothing lands, the attacker is staggered
            bool surging = attacker != null && attacker._surge.IsActive;
            float dmgBase = surging ? baseDamage * attacker._surgeDamageMultiplier / CombatConstants.SurgeDamageMultiplier : baseDamage;
            // stat builds: attacker's Power, this player's Defense (both exactly 1 without points)
            if (attacker != null) dmgBase *= attacker.Numbers.DamageMultiplier;
            dmgBase *= Numbers.DamageTakenMultiplier;
            // power level (10 % at the start of a battle, charge to raise it) and exhaustion once the aura is spent
            if (attacker != null) dmgBase *= attacker._aura.StrengthMultiplier;
            dmgBase *= _aura.DamageTakenMultiplier;
            // a counter hit (the attacker parried a moment ago): the next fist / foot / blade blow hits x1.5
            bool blocking = guardMatches;
            if (angle == HitAngle.Back) hitstun *= CombatConstants.BackHitstunMultiplier;
            bool counterHit = attacker != null && attacker != this && HitKinds.IsMelee(kind) && attacker.ServerCounterReady;
            if (counterHit) { dmgBase *= FightingStyles.CounterHitMultiplier; attacker._counterUntil = -10.0; }
            // duel plane D3: the blow straight after stepping past a linear one (x1.2, the Counter style x1.35)
            else if (attacker != null && attacker != this && HitKinds.IsMelee(kind) && Time.timeAsDouble < attacker._dodgeCounterUntil)
            {
                dmgBase *= attacker.StyleInfo.Parry ? CombatConstants.DodgeCounterMultiplierCounterStyle : CombatConstants.DodgeCounterMultiplier;
                attacker._dodgeCounterUntil = -10.0;
                counterHit = true;
            }
            // D3: caught side-walking (no guard) by a tracking blow
            else if (tracks && !blocking && attacker != this && Motor != null && Motor.IsSideWalking)
            {
                dmgBase *= CombatConstants.SideWalkCaughtMultiplier;
                counterHit = true;
            }
            // Breaker's armored wind-up (overhaul T4): one light blow soaked at half damage, no flinch, the wind-up goes on
            var myCombat = GetComponent<PlayerCombat>();
            bool armored = !blocking && attacker != this && (kind == HitKind.Light || kind == HitKind.Finisher)
                           && myCombat != null && myCombat.ServerTryArmor();
            if (armored)
            {
                float soaked = DamageCalculator.Calculate(dmgBase * FightingStyles.ArmorDamageMultiplier, surging, false).HealthDamage;
                if (attacker != null && attacker != this) _lastAttacker = attacker;
                bool koA = _health.ApplyDamage(soaked);
                PushAll();
                Debug.Log("[Combat] " + DisplayName + " ARMOR soaked " + (attacker != null ? attacker.DisplayName : "?") + "'s " + kind
                          + " dmg=" + soaked.ToString("F0", CultureInfo.InvariantCulture));
                RpcHitFeedback(attacker != null ? attacker.NetworkObject : null, point, soaked, (byte)(1 << 7), (byte)kind, 0, 0, 0);
                if (koA) ServerKnockout();
                return true;
            }
            DamageResult r = DamageCalculator.Calculate(dmgBase, surging, blocking);

            bool guardBroke = false;
            Vector3 flat = new Vector3(knockback.x, 0f, knockback.z);
            // the spike (T3) drives an airborne fighter down into a ground bounce and the knockdown; on the ground it's a plain blow
            bool spiked = kind == HitKind.Spike && Motor != null && !Motor.IsGrounded;
            // a sweep on a guard: x3 guard damage; only a Breaker's (overhaul T4) knocks the blocker down through it
            bool sweptThrough = kind == HitKind.Sweep && blocking && attacker != null && attacker.StyleInfo.SweepThroughBlock;
            if (blocking)
            {
                // a sweep (T3) takes x3; a Breaker's blows x2 (overhaul T4)
                bool sweep = kind == HitKind.Sweep;
                guardBroke = _guard.Drain(r.GuardDamage
                                          * (sweep ? CombatConstants.SweepGuardMultiplier : 1f)
                                          * (attacker != null ? attacker.StyleInfo.GuardDamageDealt : 1f)
                                          * (attacker != null && attacker.Combat != null ? attacker.Combat.Weapon.GuardDamage : 1f)   // T5: the Bokken batters
                                          * (angle == HitAngle.Flank ? CombatConstants.FlankGuardMultiplier : 1f));               // D4: guard turned the wrong way
                float push = CombatMath.BlockedPushSpeed * (1f + 2f * (sweep ? 1f : impact));   // a charged heavy or a sweep shoves the guard back up to 3x
                float freeze = HitKinds.HitStop(kind, impact, guardBroke);       // block-stop: held for the impact, then pushed back
                if (spiked) Motor.ServerSpike(knockback, hitstun, freeze);
                else if (sweptThrough) Motor.ServerApplyKnockback(knockback, hitstun, freeze);   // swept off the feet through the block
                else if (guardBroke) Motor.ServerApplyKnockback(flat.normalized * push * 1.5f, _guard.BreakStunDuration, freeze);
                else Motor.ServerApplyKnockback(flat.normalized * push, 0f, freeze);
            }
            else if (spiked) Motor.ServerSpike(knockback, hitstun, HitKinds.HitStop(kind, impact));
            else if (Motor != null)
            {
                if (kind == HitKind.Spike) knockback.y = Mathf.Max(0f, knockback.y);   // a spike on someone standing: no slam
                Motor.ServerApplyKnockback(knockback, hitstun, HitKinds.HitStop(kind, impact));
            }
            if (angle == HitAngle.Flank && Motor != null) Motor.ServerFace(towards);   // D4: the flank blow wrenches the victim round to face it

            if (attacker != null && attacker != this) _lastAttacker = attacker;
            bool ko = _health.ApplyDamage(r.HealthDamage);
            PushAll();

            Debug.Log("[Combat] " + (attacker != null ? attacker.DisplayName : "?") + " hit " + DisplayName + " " + kind +
                      (kind == HitKind.Heavy ? " charge=" + impact.ToString("F2", CultureInfo.InvariantCulture) : "") +
                      " dmg=" + r.HealthDamage.ToString("F0", CultureInfo.InvariantCulture) + (blocking ? " (blocked)" : "") +
                      (angle != HitAngle.Front ? " from the " + (angle == HitAngle.Back ? "BACK" : "FLANK") : "") +
                      (melee ? " zone=" + zone + " " + height : "") + (wrongGuard ? " WRONG GUARD (" + guard + ")" : "") +
                      (guardBroke ? " GUARD BREAK" : "") + " hp=" + _health.Current.ToString("F0", CultureInfo.InvariantCulture));

            byte flags = (byte)((blocking ? 1 : 0) | (guardBroke ? 2 : 0) | ((int)PickReaction(kind, zone, point, blocking, guardBroke, spiked, sweptThrough) << 2)
                                | (counterHit ? 1 << 6 : 0));
            RpcHitFeedback(attacker != null ? attacker.NetworkObject : null, point, r.HealthDamage, flags, (byte)kind, (byte)Mathf.RoundToInt(impact * 255f), (byte)angle,
                           PackZone(melee ? zone : HitZone.None, height, wrongGuard));
            if (ko) ServerKnockout();
            return true;
        }

        /// <summary>
        /// Targeted combat T1: where a blow lands. From behind: the back; a move that names its zone: that one; else read from
        /// the landing point (how high on the body, which side). A melee blow thrown from a jump (not flying) at a fighter on
        /// the ground is an overhead (<paramref name="fromAir"/>); a head strike from there comes down on the crown.
        /// </summary>
        private HitZone ResolveZone(PlayerStats attacker, bool melee, HitZone moveZone, HitAngle angle, Vector3 point, out bool fromAir)
        {
            var am = attacker != null && attacker != this ? attacker.Motor : null;
            fromAir = melee && am != null && !am.IsGrounded && !am.IsFlying && Motor != null && Motor.IsGrounded;
            var col = Motor != null ? Motor.GetComponent<Collider>() : null;
            Bounds b = col != null ? col.bounds : new Bounds(transform.position + Vector3.up * 1.15f, new Vector3(1f, 2.3f, 1f));
            float h = (point.y - b.min.y) / Mathf.Max(0.5f, b.size.y);
            float side = HitZones.SideOf(point - b.center, Motor != null ? Motor.FacingYaw : transform.eulerAngles.y);
            HitZone zone = HitZones.ResolveZone(moveZone, angle, h, side);
            if (fromAir && (HitZones.IsHead(zone) || zone == HitZone.None)) zone = HitZone.Crown;
            return zone;
        }

        /// <summary>The hit message's zone byte: zone in bits 0-3, height in bits 4-5, wrong guard in bit 6.</summary>
        private static byte PackZone(HitZone zone, AttackHeight height, bool wrongGuard) =>
            (byte)(((int)zone & 15) | (((int)height & 3) << 4) | (wrongGuard ? 1 << 6 : 0));

        /// <summary>
        /// Duel plane D4: from this fighter towards where a blow came from. A body blow comes from the attacker; a blast or beam
        /// from the way it was travelling (back along its knockback), so a shot from across the field reads by its path.
        /// </summary>
        private Vector3 BlowSource(PlayerStats attacker, Vector3 knockback, HitKind kind)
        {
            if (attacker == null || attacker == this) return Vector3.zero;   // no source: counts as front
            var flat = new Vector3(knockback.x, 0f, knockback.z);
            if (!HitKinds.IsMelee(kind) && flat.sqrMagnitude > 1e-4f) return -flat;
            return attacker.transform.position - transform.position;
        }

        /// <summary>
        /// Server: the body's reaction to a blow (sent in the hit message's flags, bits 2-5). A charged heavy launches, a broken guard
        /// staggers, a blocked blow is only the guard's recoil; anything else flinches by how high it landed on the body (the head and
        /// chest from <see cref="CombatConstants.FlinchHighFrom"/> of the body's height up, the gut and legs below). A sweep spins the
        /// victim out (blocked only by a Breaker's, overhaul T4; the knockdown follows the landing), so does a spike that slams an airborne
        /// fighter down.
        /// </summary>
        private HitReaction PickReaction(HitKind kind, HitZone zone, Vector3 point, bool blocked, bool guardBroke, bool spiked, bool sweptThrough)
        {
            if ((kind == HitKind.Sweep && (!blocked || sweptThrough)) || spiked) return HitReaction.SpinOut;
            if (guardBroke) return HitReaction.Stagger;
            if (blocked) return HitReaction.None;
            if (kind == HitKind.Heavy) return HitReaction.Launched;
            // targeted combat T1: a known zone picks the flinch (its own reactions are keyed in targeted T4)
            if (zone != HitZone.None && zone != HitZone.Back) return HitZones.FlinchesHigh(zone) ? HitReaction.FlinchHigh : HitReaction.FlinchBody;
            var col = Motor != null ? Motor.GetComponent<Collider>() : null;
            Bounds b = col != null ? col.bounds : new Bounds(transform.position + Vector3.up * 1.15f, new Vector3(1f, 2.3f, 1f));
            float h = (point.y - b.min.y) / Mathf.Max(0.5f, b.size.y);
            return h >= CombatConstants.FlinchHighFrom ? HitReaction.FlinchHigh : HitReaction.FlinchBody;
        }

        private void ServerKnockout()
        {
            EndSurge();
            ServerDuelEnd();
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
            if (Combat != null) Combat.ServerResetItems();   // overhaul T6: battle items' charges are per life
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
        private void RpcHitFeedback(NetworkObject attacker, Vector3 point, float damage, byte flags, byte kind, byte impact, byte angle, byte zone)
        {
            PlayerStats a = attacker != null ? attacker.GetComponent<PlayerStats>() : null;
            if ((flags & (1 << 7)) != 0) { OnArmor?.Invoke(this, a, point); return; }   // soaked by a Breaker's armor: no reaction
            var z = (HitZone)(zone & 15);
            if (z != HitZone.None) LastHitZone = z;
            OnHitFeedback?.Invoke(this, a, point, damage, (flags & 1) != 0, (flags & 2) != 0, (HitKind)kind, impact / 255f, (HitReaction)((flags >> 2) & 15));
            if ((flags & (1 << 6)) != 0) OnCounterHit?.Invoke(this, a, point);
            if (angle != 0) OnAngleHit?.Invoke(this, a, point, (HitAngle)angle, (flags & 1) != 0);
            if (z != HitZone.None) OnZoneHit?.Invoke(this, a, point, z, (AttackHeight)((zone >> 4) & 3), (zone & (1 << 6)) != 0);
        }

        [ObserversRpc]
        private void RpcParry(NetworkObject attacker, Vector3 point)
        {
            PlayerStats a = attacker != null ? attacker.GetComponent<PlayerStats>() : null;
            OnParry?.Invoke(this, a, point);
        }

        [ObserversRpc]
        private void RpcKnockout(NetworkObject attacker)
        {
            PlayerStats a = attacker != null ? attacker.GetComponent<PlayerStats>() : null;
            OnKnockout?.Invoke(this, a);
        }

        [ObserversRpc]
        private void RpcDuck(NetworkObject attacker, Vector3 point)
        {
            PlayerStats a = attacker != null ? attacker.GetComponent<PlayerStats>() : null;
            OnDuck?.Invoke(this, a, point);
        }

        [ObserversRpc]
        private void RpcDodge(NetworkObject attacker, Vector3 point)
        {
            PlayerStats a = attacker != null ? attacker.GetComponent<PlayerStats>() : null;
            OnDodge?.Invoke(this, a, point);
        }
    }
}
