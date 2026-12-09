# Targeted strikes, high / low guard, hit reactions by body part

Owner's ask (2026-12-08): every blow goes at a specific spot (face / cheek, stomach, legs, back), and the struck fighter reacts
the way that spot would: the cheek visibly takes the punch, the stomach caves and the body folds forward, a sweep drops them.
Decisions taken in the planning session:

- **Aiming like an anime fighting game:** the attack's direction picks the target, and the defender must guard **normal**
  (standing) or **down** (low) to match. Mixups between high and low are the core of the fight.
- **Full anime hit look:** the fist sinks in (cheek squash, stomach caves), head whip / body fold, spit and sweat burst,
  hit-stop freeze, camera punch.
- **Reactions link:** each reaction opens a follow-up target (gut hit bends them over, the chin is open for an uppercut).

## Where it stands today (so the plan reuses it)

- Reactions exist: `HitReaction { FlinchHigh, FlinchBody, Stagger, Knockdown, SpinOut, Launched, Clash }`
  (`PlayerStats.cs:25`), picked in `PlayerStats.PickReaction` only by **how high** the blow landed (two bands,
  `CombatConstants.FlinchHighFrom`). Keyed poses in `BasicMovesets.cs` `HitPoses`: flinchHigh / flinchHighR / flinchBody /
  stagger / knockdown / getUp / tech / winded / spinOut / clash.
- The Rush combo is a fixed route: Left straight, Right straight, Left body blow, Right power straight; Heavy = charged punch
  (launch); Block + Heavy = sweep kick (spin-out, knockdown); Heavy in the air = spike.
- Blocking is one guard (no high / low).
- `InjuryVisuals` already leaves bruises / face cuts where a blow landed; hit-stop, `CombatFx`, `ThirdPersonCamera.Punch` exist.

## The rules

### Aiming with the stick (owner, 2026-12-08)

The stick held when the attack is pressed picks **where** the blow lands (the zone); the zone decides the reaction. **Which
guard stops it** (the height) is a separate property of the move. In a duel's side view "up / down" is the stick's
up / down (with Step held, up / down stays the depth sidestep); out of a duel it is pushed forward / pulled back from the camera.

| Stick + attack | Zone | Height (what blocks it) |
|---|---|---|
| Up + Light | **Head**: a string of hooks to the cheeks (L / R), ending in the uppercut to the chin | Mid |
| Neutral + Light | **Body**: straights and blows to the stomach | Mid |
| Down + Light | **Legs**: low kick to the shin / knee | Low |
| Up + Heavy | **Crown**: slow, telegraphed overhead hammer (startup slow enough to see it coming) | Overhead |
| Neutral + Heavy | Body: charged punch (as today) | Mid |
| Down + Heavy | Legs: sweep (Block + Heavy stays as an alias) | Low |
| Any attack in the air | Crown: jump-in Light, spike | Overhead |

### Attack heights (what guard stops it)

| Height | Blocked by | Moves |
|---|---|---|
| **Mid** | normal or down guard | head and body strings, charged punch |
| **Low** | down guard only | Down + Light (low kick), Down + Heavy (sweep) |
| **Overhead** | normal guard only | Up + Heavy hammer, anything from the air (jump-in Light, spike), the follow-up hammer on a buckled fighter |
| **Back** | nothing | any blow landing from behind (attacker more than ~110 degrees off the victim's facing) |

Down guard = Block held while crouching (stick down). Holding it stops you moving. Touch: Block button + joystick down.
Keyboard: Block + S. A blocked blow of the wrong height is a clean hit. Lock-on is being replaced by the duel plane, so
"the lock-on target" below means the duel partner.

### Crouch (owner, 2026-12-08)

- **Stick down with no attack and no Block = crouch.** In a duel's side view: stick / S / joystick down. Out of a duel
  pulled-back is walking backwards, so crouch gets its own bind there (keyboard C, gamepad and touch decided in T2).
  Crouching stops you walking; releasing stands you up. Synced and predicted like the guard.
- **Head-zone strikes whiff over a crouching fighter** (they pass above the head: no hit, no block, the attacker is open).
  Body blows, lows and overheads still land; an overhead on a crouching fighter gets the crown crumple.
- **Crouch + Block = down guard** (blocks low and mid, not overheads). Down + attack from a crouch throws the low moves.
- So the read is: head string loses to a crouch, a crouch loses to a body blow or the hammer, the hammer is slow enough
  to stand up and block, and a low beats a standing guard.

### Target zones and their reactions

| Zone | Strikes that go there | Reaction (keyed in Blender) | Visible hit | Opens |
|---|---|---|---|---|
| **Cheek L / R** | the head string's hooks (Up + Light 1 and 2) | head whips aside, body twists away, arm flung out | cheek squashes in, spit / sweat spray off the far side, face mark | the other cheek (alternating hooks chain faster) |
| **Chin** | the head string's last hit (uppercut) | head snaps up, rises onto the toes; on a bent-over fighter: launch | jaw pushed up, spit straight up | air chase |
| **Stomach** | the body string (Neutral + Light), charged punch | doubles over the fist, feet slide back, stays bent over ~0.6 s | belly caves around the fist, shock ring out of the back, eyes wide, mouth open | chin (uppercut launches) and the overhead hammer |
| **Legs** | Down + Light (low kick) | knee buckles, drops to one knee ~0.5 s | shin flash, knee wobble | the face is low: a knee / overhead hammer crumples them |
| **Legs (sweep)** | Down + Heavy | spin-out, falls on the back (existing knockdown) | dust burst on landing | a ground hit (one stomp, limited) |
| **Back** | anything from behind | arches back, stumbles forward a step | spine bends in, shock ring out of the chest | free follow-up while they turn |
| **Crown** | overheads (Up + Heavy hammer, jump-in, spike) | head driven down, crumples / spikes | head squash down | knockdown |

A follow-up into an opened zone within its window: +30 % damage and the bigger reaction (gut → chin = launch,
buckle → hammer = crumple to the ground). One link per opening, so it can't loop forever.

## Work split (one session each, in order; the owner tests by hand after each)

1. **T1 Rules (code only). Done 2026-12-08.** `Core/HitZones.cs` (`HitZone`, `AttackHeight`, `GuardHeight`, the rules);
   `AttackMove.Zone` / `Height` set on the Rush combo (L / R straights to the R / L cheek, body blow to the stomach, power
   straight to the chin), the charged punch (stomach), sweeps (legs, low) and spikes (crown, overhead); other moves read the
   zone from where they land. A melee blow from a jump onto a grounded fighter is an overhead. `PlayerMotor.Crouch`
   (duel: stick down, no Step; crouching stands still; Block + crouch = down guard); the crouch borrows the guard's dip
   until T4 keys its pose. Wrong-height guard = clean hit with a "Low" / "Overhead" callout; a head strike over a crouch
   whiffs ("Duck" / "Whiff"). Zone byte in the hit message (`OnZoneHit`, `LastHitZone`). Dummy modes: Down guard,
   Crouching, Switches guard. Crouch out of a duel (its own bind) is still T2.
   Original scope: `HitZone` and `AttackHeight` enums (Core); each `AttackMove` gets a target zone and a height;
   the server resolves the zone (the move's zone, or Back from the attacker's angle); low guard state on the motor
   (synced, predicted) and a **crouch** state (head-zone strikes whiff over it); block only when the guard height matches;
   the hit message carries the zone (new byte, the reaction bits are nearly full). Reactions map to the existing poses for
   now. Training dummy gets a guard mode (none / normal / down / crouch / switching) to test mixups. Compile check.
2. **T2 Input. Done 2026-12-09.** `StrikeAim` (Auto / Body / Head / Legs, `HitZones.AimFromStick`) read from the stick when
   Light / Heavy is pressed (crouching = Legs, Step held = Body; sword out = Auto until T6) and sent with `CmdLight` /
   `CmdHeavyRelease`; the server sets the zone (`HitZones.LightZone` / `HeavyZone`): head string cheek R, cheek L, ... last
   hit the chin; body string the stomach; legs the low kick (Low); a Light from the air = crown, overhead. Up + Heavy = the
   hammer (crown, overhead), no sooner than `HammerMinWindup` 0.45 s into the wind-up. Down + Heavy (or from a crouch) =
   the sweep. **Crouch button in every mode** (owner): keyboard Z, gamepad D-pad down (shared with Fly down: crouch on the
   ground, fly down in the air), touch CROUCH next to BLOCK; Block + stick down = down guard in every mode (owner: the
   touch default). Placeholder poses (the Rush combo's / charged punch's) until T3.
   Original scope: The stick picks the zone (Up / Neutral / Down + Light, Up / Down + Heavy; Block + Heavy stays as a sweep
   alias), jump-in Light as an overhead, crouch (stick down in a duel, its own bind out of one) and down guard on keyboard,
   gamepad and touch. Placeholder poses until T3 / T4.
3. **T3 Strikes in Blender (effort high). Slots in, placeholder poses 2026-12-09.** `BasicMoveset.Head` (hook L / hook R
   alternating, last entry = the uppercut on the combo's last hit), `Body` (one per combo hit), `LowKick`, `JumpIn`,
   `Hammer` (a `HeavyAttack`); picked by `BasicMoveset.Light(LightString, comboIndex, last)` / `HeavyFor(aim)`.
   `LightString` (Combo / Head / Body / Legs / JumpIn, `HitZones.StringFor`) rides in the light swing byte
   (`HitZones.PackLight`); the hammer flag rides in `CmdHeavyCharge` / `RpcHeavyCharge` so everyone sees its wind-up.
   The server times / places each blow from the aimed move. **Every slot is a copy of a Rush combo / charged punch move
   (`Placeholder(...)` in `BuildRush`, names end "(placeholder)")**; still to do: key each in Blender and swap it in.
   Original scope: Split the Rush combo into a head string (left hook to the cheek, right hook
   to the other cheek, rising uppercut to the chin) and a body string (straights and blows sinking into the stomach), low
   kick, jump-in strike, the slow overhead hammer. `quality` / `check` clean for each.
4. **T4 Reactions in Blender (effort high).** Cheek L / R (stronger whip than today's flinch), chin snap, doubled over (deeper
   than flinchBody, holds), back arch + stumble, knee buckle, crown crumple, low guard pose, the crouch and the down-guard block recoil.
5. **T5 The visible hit.** Shape keys built in Blender on the body / Toon Head (cheek squash L / R, belly cave, back dent,
   jaw up) driven by a fast impact curve at the zone; per-zone face expression (pained, eyes wide, mouth open); spit /
   sweat droplets and the through-the-body shock ring in `CombatFx`; stronger hit-stop + camera punch on zone hits.
6. **T6 Links.** Open states (bent over, buckled, turned away) with their windows, the follow-up bonus and bigger reactions,
   a short flash on the opened spot so the attacker can read it; the sword moveset gets the same zones.

## Open questions (decide when the task comes up)

- ~~Down guard on touch~~: Block + joystick down (owner 2026-12-09).
- ~~Crouch out of a duel~~: its own Crouch button in every mode (owner 2026-12-09; Z / D-pad down / touch CROUCH).
- Do enemies (the dummy, later NPCs) mix high / low at you, or only players?
- Ground hit after a sweep: allowed (one stomp) or not?
