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

### Attack heights (what guard stops it)

| Height | Blocked by | Moves |
|---|---|---|
| **Mid** | normal or down guard | Light combo (face and stomach strikes), charged punch |
| **Low** | down guard only | Down + Light (low kick to the shin / knee), Down + Heavy (sweep) |
| **Overhead** | normal guard only | anything from the air (jump-in Light, spike), and the follow-up hammer on a buckled fighter |
| **Back** | nothing | any blow landing from behind (attacker more than ~110 degrees off the victim's facing) |

Down guard = Block held with the stick down (in a duel's side view, see `DUEL_PLANE_PLAN.md`; out of a duel: pulled back
from the camera). Holding it stops you moving. Touch: Block button + joystick down. Keyboard: Block + S. A blocked blow of
the wrong height is a clean hit. Lock-on is being replaced by the duel plane, so "the lock-on target" below means the duel
partner.

### Target zones and their reactions

| Zone | Strikes that go there | Reaction (keyed in Blender) | Visible hit | Opens |
|---|---|---|---|---|
| **Cheek L / R** | Light 1 and 2 (hooks / straights to the face) | head whips aside, body twists away, arm flung out | cheek squashes in, spit / sweat spray off the far side, face mark | the other cheek (alternating hooks chain faster) |
| **Chin** | Light 4 (uppercut), Up + Heavy | head snaps up, rises onto the toes; on a bent-over fighter: launch | jaw pushed up, spit straight up | air chase |
| **Stomach** | Light 3 (body blow) | doubles over the fist, feet slide back, stays bent over ~0.6 s | belly caves around the fist, shock ring out of the back, eyes wide, mouth open | chin (uppercut launches) and the overhead hammer |
| **Legs** | Down + Light (low kick) | knee buckles, drops to one knee ~0.5 s | shin flash, knee wobble | the face is low: a knee / overhead hammer crumples them |
| **Legs (sweep)** | Down + Heavy | spin-out, falls on the back (existing knockdown) | dust burst on landing | a ground hit (one stomp, limited) |
| **Back** | anything from behind | arches back, stumbles forward a step | spine bends in, shock ring out of the chest | free follow-up while they turn |
| **Crown** | overheads (jump-in, spike, hammer) | head driven down, crumples / spikes | head squash down | knockdown |

A follow-up into an opened zone within its window: +30 % damage and the bigger reaction (gut → chin = launch,
buckle → hammer = crumple to the ground). One link per opening, so it can't loop forever.

## Work split (one session each, in order; the owner tests by hand after each)

1. **T1 Rules (code only).** `HitZone` and `AttackHeight` enums (Core); each `AttackMove` gets a target zone and a height;
   the server resolves the zone (the move's zone, or Back from the attacker's angle); low guard state on the motor
   (synced, predicted); block only when the guard height matches; the hit message carries the zone (new byte, the reaction
   bits are nearly full). Reactions map to the existing poses for now. Training dummy gets a guard mode (none / normal /
   down / switching) to test mixups. Compile check.
2. **T2 Input.** Down + Light, Down + Heavy (sweep moves here; Block + Heavy stays as an alias), jump-in Light as an
   overhead, low guard on keyboard, gamepad and touch.
3. **T3 Strikes in Blender (effort high).** Retarget the Rush combo at the zones (left hook to the cheek, right hook to
   the other cheek, body blow sinking into the stomach, rising uppercut to the chin), low kick, jump-in strike,
   overhead hammer. `quality` / `check` clean for each.
4. **T4 Reactions in Blender (effort high).** Cheek L / R (stronger whip than today's flinch), chin snap, doubled over (deeper
   than flinchBody, holds), back arch + stumble, knee buckle, crown crumple, low guard pose, the down-guard block recoil.
5. **T5 The visible hit.** Shape keys built in Blender on the body / Toon Head (cheek squash L / R, belly cave, back dent,
   jaw up) driven by a fast impact curve at the zone; per-zone face expression (pained, eyes wide, mouth open); spit /
   sweat droplets and the through-the-body shock ring in `CombatFx`; stronger hit-stop + camera punch on zone hits.
6. **T6 Links.** Open states (bent over, buckled, turned away) with their windows, the follow-up bonus and bigger reactions,
   a short flash on the opened spot so the attacker can read it; the sword moveset gets the same zones.

## Open questions (decide when the task comes up)

- Down guard on touch: Block + joystick down (planned) or a separate low-guard button?
- Do enemies (the dummy, later NPCs) mix high / low at you, or only players?
- Ground hit after a sweep: allowed (one stomp) or not?
