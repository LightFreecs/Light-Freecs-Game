namespace LightMMORPG.Core
{
    /// <summary>Prototype gameplay numbers (see docs/ARCHITECTURE.md "Gameplay rules"). Shared by prediction and server code.</summary>
    public static class CombatConstants
    {
        // Stats
        public const float MaxHealth = 1000f;
        public const float MaxEnergy = 100f;
        public const float EnergyRegenPerSecond = 4f;
        public const float EnergyChargePerSecond = 30f;

        // Movement: walking is the default, holding Run (Shift) runs (the Locomotion Bench gaits are made for these speeds)
        public const float WalkSpeed = 2.2f;
        public const float RunSpeed = 8f;
        public const float FlySpeed = 11f;
        public const float DashSpeed = 25f;
        public const float DashDuration = 0.18f;
        public const float DashCooldown = 0.6f;
        public const float FlashStepDistance = 7f;
        public const float FlashStepCooldown = 2.5f;

        // Step (duel plane D2): a quick sidestep off the duel line, or held + up / down, a side-walk round the opponent
        /// <summary>Metres sideways a tapped Step travels.</summary>
        public const float SidestepDistance = 1.8f;
        /// <summary>Seconds a tapped Step takes.</summary>
        public const float SidestepTime = 0.3f;
        /// <summary>Seconds after a Step before the next one (starts with it, so a little longer than the step itself).</summary>
        public const float SidestepCooldown = 0.4f;
        /// <summary>Energy a tapped Step costs (spent by the server; the owner won't step without it).</summary>
        public const float SidestepEnergy = 8f;
        /// <summary>
        /// The turn lag: in a duel a fighter faces where their partner was this many seconds ago, so a sidestep or a circle
        /// opens their side for a moment. Stepping or side-walking yourself turns at once (the counter to a flank).
        /// </summary>
        public const float DuelTurnLag = 0.3f;

        // The dodge triangle (duel plane D3): straight beats hook, hook beats sidestep, sidestep beats straight
        /// <summary>Metres a tracking blow's hit zone reaches past a linear one's: enough to catch one tapped Step.</summary>
        public const float TrackingExtraRadius = 0.6f;
        /// <summary>Seconds after a Step ends that a linear blow arriving still counts as stepped past (it was thrown at the old spot).</summary>
        public const float SidestepDodgeGrace = 0.2f;
        /// <summary>Seconds after slipping a linear blow with a Step that the dodger's next blow is a counter hit.</summary>
        public const float DodgeCounterWindow = 0.4f;
        /// <summary>That counter hit's damage (the Counter style's is <see cref="DodgeCounterMultiplierCounterStyle"/>).</summary>
        public const float DodgeCounterMultiplier = 1.2f;
        public const float DodgeCounterMultiplierCounterStyle = 1.35f;
        /// <summary>Caught side-walking by a tracking blow (no guard while side-walking): a counter hit on the walker.</summary>
        public const float SideWalkCaughtMultiplier = 1.2f;

        // Flank and ambush (duel plane D4): the blow's angle to the victim's facing, read by the server as it lands
        /// <summary>Degrees off the victim's facing from which a blow is a flank (below it: front).</summary>
        public const float FlankFromDegrees = 60f;
        /// <summary>Degrees off the victim's facing from which a blow is from behind (unblockable, no parry).</summary>
        public const float BackFromDegrees = 110f;
        /// <summary>A flank blow on a guard drains this much more guard (the guard is turned the wrong way).</summary>
        public const float FlankGuardMultiplier = 2f;
        /// <summary>A blow from behind stuns this much longer: the free follow-up.</summary>
        public const float BackHitstunMultiplier = 1.35f;

        // Ki sense (duel plane D4): screen-edge markers for fighters off screen, outside a duel
        /// <summary>Metres within which an off-screen fighter shows as a ki-sense marker at the screen edge.</summary>
        public const float KiSenseRange = 25f;

        // Melee
        public static readonly float[] LightComboDamage = { 30f, 30f, 40f, 60f };
        public const int LightComboLength = 4;
        public const float ComboWindow = 0.6f;
        /// <summary>Heavy attack damage for a tap (no charge). Holding Heavy charges it up to <see cref="HeavyMaxDamage"/>.</summary>
        public const float HeavyDamage = 110f;
        /// <summary>Heavy attack damage when held for the full <see cref="HeavyMaxChargeTime"/>.</summary>
        public const float HeavyMaxDamage = 300f;
        /// <summary>Seconds of holding Heavy for a full charge (damage, knockback and hitstun all grow until then).</summary>
        public const float HeavyMaxChargeTime = 1.5f;
        /// <summary>Movement speed while winding up a heavy (share of the walk / fly speed; no running).</summary>
        public const float HeavyChargeMoveMultiplier = 0.35f;
        public const float HeavyCooldown = 1.2f;
        public const float MeleeHitRadius = 1.2f;
        public const float MeleeHitForwardOffset = 1.3f;

        // Block / guard
        public const float BlockMoveMultiplier = 0.35f;
        public const float BlockDamageReduction = 0.8f;
        public const float MaxGuard = 100f;
        /// <summary>Guard meter drain per point of blocked (absorbed) damage.</summary>
        public const float GuardDrainPerBlockedDamage = 0.5f;
        public const float GuardBreakStun = 1.0f;
        /// <summary>Hit reactions (overhaul T2): a blow landing this high on the body (share of its height) or higher flinches the head; lower folds the body.</summary>
        public const float FlinchHighFrom = 0.62f;
        /// <summary>Targeted combat T1: a blow whose move names no zone is a head (cheek) hit from this share of the body's height up.</summary>
        public const float HeadZoneFrom = 0.78f;
        /// <summary>Targeted combat T1: ... and a legs hit below this share (between the two: the stomach).</summary>
        public const float LegsZoneBelow = 0.42f;
        /// <summary>Targeted combat T1: how far down the stick goes (0..1) before a fighter in a duel crouches.</summary>
        public const float CrouchStick = 0.5f;
        /// <summary>Targeted combat T2: how far up / down the stick goes (0..1) when an attack is pressed to aim it at the head / legs.</summary>
        public const float AimStick = 0.5f;
        /// <summary>Targeted combat T2: the overhead hammer (Up + Heavy) swings no sooner than this after the wind-up starts (seconds), so it can be read.</summary>
        public const float HammerMinWindup = 0.45f;
        /// <summary>Prototype value (not in spec): guard refill rate while not blocking.</summary>
        public const float GuardRecoverPerSecond = 20f;

        // Hitstun
        public const float LightHitstun = 0.35f;
        public const float HeavyHitstun = 0.6f;
        /// <summary>Hitstun of a fully charged heavy: covers the flight, so the victim can't act until it has landed.</summary>
        public const float HeavyMaxHitstun = 1.3f;

        // Knockdown (overhaul T2): a launch (a charged heavy's lift, not a finisher's hop) lands the fighter on their back, then they
        // get up; no blow lands on a fighter on the floor or mid-tech. Dash pressed just before (or as) they land = the tech: a
        // flip back onto the feet, out of the knockdown in a fraction of the time.
        /// <summary>Upward knockback speed (m/s) from which a landing is a knockdown (<c>CombatMath.FinisherLift</c> 5 hops, <c>HeavyLift</c> 8 launches).</summary>
        public const float KnockdownMinLift = 7f;
        /// <summary>On the back after landing (the keyed fall, then still), before the get-up.</summary>
        public const float KnockdownTime = 0.8f;
        public const float GetUpTime = 0.6f;
        /// <summary>Dash pressed this long before landing (or while landing) techs.</summary>
        public const float TechWindow = 0.25f;
        public const float TechTime = 0.5f;
        /// <summary>The tech flip's push back along the launch (m/s, it slows like a knockback): ~0.8 m.</summary>
        public const float TechSpeed = 6f;

        // Techniques (overhaul T3, docs/OVERHAUL_PLAN.md; keyed in Blender, TechniquePoses).
        // Sweep: Heavy while holding Block. A readable wind-up, then a low sweep that knocks a standing or blocking fighter off their
        // feet (spin-out, then the knockdown). Shares the heavy's cooldown. Loses to a jump (only grounded fighters are swept) or a dash.
        public const float SweepDamage = 70f;
        /// <summary>Guard damage of a blocked sweep, times the normal (it still knocks the blocker down).</summary>
        public const float SweepGuardMultiplier = 3f;
        /// <summary>Upward speed of the sweep's knockback (at least <see cref="KnockdownMinLift"/>, so the landing is a knockdown).</summary>
        public const float SweepLift = 7.5f;
        public const float SweepPush = 5f;
        public const float SweepHitstun = 0.9f;
        /// <summary>The sweep's step in towards the target before the wind-up (metres, design scale).</summary>
        public const float SweepLunge = 1.4f;
        // Air spike: Heavy in the air (jumped, or carried up by the air chase). Drives an airborne fighter down; they bounce off the
        // ground once, then land in the knockdown (Dash before the second landing techs, as after a launch).
        public const float SpikeDamage = 110f;
        public const float SpikeSpeed = 26f;
        public const float SpikePush = 3f;
        /// <summary>The ground bounce (m/s up; below <see cref="KnockdownMinLift"/>, it's part of the spike's knockdown).</summary>
        public const float SpikeBounce = 5f;
        public const float SpikeHitstun = 1.2f;
        public const float SpikeLunge = 2.2f;
        /// <summary>Air chase (the pursuit dash to someone launched): hangs this fast upwards (m/s) at the end, to throw the spike.</summary>
        public const float AirChaseHang = 3.5f;
        // Clash: two blows that meet (the other's lands within ClashWindow of yours, both facing each other) bounce off each other.
        public const float ClashWindow = 0.1f;
        public const float ClashPush = 7f;
        public const float ClashPushBig = 12f;
        public const float ClashStop = 0.1f;
        /// <summary>Heavy against heavy (or a skill's strike): the big clash.</summary>
        public const float ClashStopBig = 0.25f;
        public const float ClashStun = 0.25f;
        public const float ClashStunBig = 0.4f;
        /// <summary>Blows only clash when the other fighter faces this one at least this much (cosine).</summary>
        public const float ClashFacing = 0.4f;
        // Feint: Block during a heavy wind-up calls it off (PlayerCombat.FeintLockout).

        // Powers
        public const float SurgeDamageMultiplier = 1.35f;
        public const float SurgeSpeedMultiplier = 1.2f;
        public const float SurgeDuration = 10f;

        public const float BeamMinDamage = 150f;
        public const float BeamMaxDamage = 400f;
        public const float BeamMaxChargeTime = 1.5f;

        // Power level + aura reserve (AuraReserve): battles start weak with a full reserve that never refills
        /// <summary>Power level at the start of every battle (share of full strength).</summary>
        public const float StartPower = 0.1f;
        /// <summary>Power level gained per second of holding Charge (10 % → 100 % in 3.6 s; Ki speeds it up).</summary>
        public const float PowerChargePerSecond = 0.25f;
        /// <summary>Aura reserve with no Ki points.</summary>
        public const float AuraReserve = 1000f;
        /// <summary>Aura burnt per second while at 100 % power (none at the start level).</summary>
        public const float AuraUpkeepAtFullPower = 10f;
        /// <summary>Upkeep curve: (power above the start level)^this, so half power costs ~1/3 of full.</summary>
        public const float AuraUpkeepExponent = 1.5f;
        /// <summary>Seconds after the reserve runs dry until exhaustion is total.</summary>
        public const float ExhaustRampTime = 30f;
        /// <summary>Strength lost at total exhaustion (0.4 = down to 60 %).</summary>
        public const float ExhaustStrengthLoss = 0.4f;
        /// <summary>Extra damage taken at total exhaustion (0.4 = 140 %).</summary>
        public const float ExhaustDefenseLoss = 0.4f;

        // KO
        public const float KnockedOutDuration = 5f;
    }
}
