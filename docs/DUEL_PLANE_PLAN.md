# Duel plane: side-view duels with a Step button into the third dimension

Owner's ask (2026-12-08): drop the generic lock-on (Tab / R3 / touch LOCK picks a target, the camera swings behind you and
you orbit them). Instead, when two fighters engage the camera goes **side-on** and the fight reads like a 2D fighting game,
but it is a **hybrid**: a **Step** button lets a fighter leave the line into the third dimension, to **dodge** attacks and
to **ambush** (flank or get behind) an opponent.

## Two modes, two cameras (owner, 2026-12-08, later the same day)

- **PvP mode (player vs player matches, today's arena `Arena_01`):** everything in this plan: the duel link, the true
  2D side view, Step into depth. Always 1v1.
- **RPG / world mode (story and open-world progression, not built yet):** an **Elden Ring-style** third-person camera with
  a **target lock** (lock onto one enemy, the camera stays behind you looking past you at them, flick to switch targets).
  Players met **in the wild** are fought here too, and there a fight can be **more than one player at a time**. No side
  view in this mode.
- What carries over to the world: the flank / back rules (D4, they matter most with several attackers), ki sense, Step
  as a dodge (no side view: a plain sidestep relative to the lock target), the dodge triangle.
- The lock-on that D1 removed comes back for the world mode only (work item W1 below); the arena keeps the duel link.

## Where it stands today (so the plan reuses it)

- Lock-on lives in `ThirdPersonCamera.cs` (`CycleTarget`, `ValidateTarget`, lock-on framing ~lines 147-163, the cube
  `LockOnMarker`). It feeds `PlayerMotor.LockedOnProvider` / `LockTargetProvider`.
- `PlayerMotor.OrbitLockTarget` turns the input into moves relative to the opponent's bearing (`rd.CameraYaw` = bearing,
  sideways circles them). That is already the right hook: the duel axis is sent the same way, so the **server needs no new
  movement rules**; a dodge works because the body really is off the line when the blow sweeps.
- Rush (Dash at the lock target), pursuit, melee assist (`PlayerCombat.cs:387`) aim at the lock target, else the nearest
  fighter in front.
- Dash has a dodge window, flash step is a ~7 m teleport, flight exists (Jump / FlyDown while flying).
- `GameAction.LockOn` (Tab / R3, touch LOCK button in `TouchControls.cs:89`).

## The rules

### Free mode (no duel)
- Normal third-person camera, no lock and no button for it.
- **The attack direction picks the target:** an attack (or Rush) goes at the best enemy within ~8 m in the stick's
  direction (camera forward with no stick). This replaces the lock target in melee assist and Rush.
- **Ki sense:** small glowing markers at the screen edge for enemies off screen within ~25 m, brighter for the strongest ki
  and for anyone winding up a big attack.

### The duel link
- **Starts** when you land or get blocked by a blow on someone, or they do it to you, or you Rush into them. It is always
  1v1: hitting a different fighter moves your duel to them.
- **Ends** on a KO, when the pair is more than 20 m apart for 2 s, or after 4 s with no blow thrown and more than 8 m apart.
- The server owns the link (`DuelPartner` synced on both fighters, set on the hit exchange); the owner predicts the start
  the moment its own attack goes out, so the camera doesn't wait for the round trip.

### Side-view camera and input
- **For the whole fight the camera is a true side view (90 degrees), like a 2D anime fighter**, and it never leaves it.
  The **duel axis** is the line through both fighters; the camera stays at right angles to it, on the side it was nearer
  to when the duel started, following the player across the arena with both fighters in frame (distance grows with the
  gap). Perspective stays on, so a sidestep still reads as going into / out of the screen. Smooth follow, no snapping.
- Movement is **only forwards and back**: stick / A-D **left / right = towards / away from** the opponent, as seen on
  screen (when the fighters cross over, it stays screen-relative, like a 2D fighter).
- Stick **down** = the low / crouch modifier: Block + down = **down guard**, down + Light / Heavy = the low moves (this
  replaces "stick pulled back" in `TARGETED_COMBAT_PLAN.md`). Stick **up** = the rising modifier (Up + Heavy = uppercut).
- Up / down do **not** move you in depth. Only Step does.
- Flying: the plane is vertical too; Jump / FlyDown fly up and down along it.

### Step (the third dimension)
- **Dash + stick up / down** = a quick sidestep ~1.8 m off the line (up = into the screen, down = towards the camera),
  ~0.3 s, 8 stamina. A short window where linear blows miss you. Dash with the stick left / right or none stays the dash
  along the line (or the Rush). Changed 2026-12-08 at the owner's ask: Step used to do the sidestep on a tap.
- **Hold Step** = **run round them**: circling the opponent at run speed (stick up = into the screen, down or none =
  towards the camera; left / right still closes / opens the gap; guard can't be held). Used to circle, flank and get
  behind. Tapping Step does nothing else. Outside a duel Step does nothing (Dash already goes where the stick points).
- The camera **keeps the side view all the time**: as you step or circle, the duel axis turns with you and the camera
  turns with it, so on screen the fighters stay left and right and the arena rotates behind them. The dodge still works:
  a blow already thrown flies along the old line, and you have left it.
- **Turn lag:** when your duel partner sidesteps or circles, your fighter takes 0.3 s to turn to face them again. Pressing
  Step yourself turns at once (the counter to a flank). That gap is what makes the ambush work: circle fast enough and
  you strike their side or back.
- In the air: the same, with an air sidestep.

### Dodge triangle (linear vs tracking)
Each `AttackMove` gets `Tracks`: **linear** (straights, Rush, charged punch, beams, blasts) or **tracking** (hooks,
sweep, spinning kicks, the sword's wide slashes: a wider sweep that catches a sidestep).
- Straight beats hook (it's faster), hook beats sidestep (it tracks), sidestep beats straight (it misses).
- A sidestep that makes a linear blow miss gives a **counter window** (0.4 s, +20 % damage, the Counter style more).

### Flank and ambush
The server reads the attacker's angle to the victim's facing when a blow lands:

| Angle | Name | Effect |
|---|---|---|
| under 60 degrees | **Front** | normal rules |
| 60-110 degrees | **Flank** | a block costs double guard; the reaction turns the victim to face the blow |
| over 110 degrees | **Back** | unblockable (the "Back" height in `TARGETED_COMBAT_PLAN.md`), back-arch reaction, free follow-up |

- The ambush is the duel partner's own move: sidestep / side-walk round them, use the turn lag, strike from the flank or back.
- PvP duels are 1v1 by design. In the RPG world fights can be several players at once (owner, 2026-12-08): that is
  the world mode's lock-on camera (W1), and the same angle rules make a second attacker behind you dangerous.
- Side-walking costs nothing while held but you can't block; caught by a tracking blow, you take a counter hit.

### Inputs

| | Keyboard | Gamepad | Touch |
|---|---|---|---|
| Step | Tab (the old lock-on key) | LB (flash step moves to R3) | the LOCK button becomes STEP |
| Depth side | W / S with Step | left stick up / down with Step | joystick up / down with STEP |

`GameAction.LockOn` is renamed `Step`; saved rebinds of LockOn carry over to it.

## Work split (one session each, in order; the owner tests by hand after each)

1. **D1 Duel link + side camera (code).** `DuelPartner` link (server-owned, owner-predicted), start / end rules; the
   side-view framing replaces the lock-on framing in `ThirdPersonCamera`; `OrbitLockTarget` becomes the duel-axis
   mapping (left / right = towards / away, screen-relative); Rush, pursuit and melee assist aim at the duel partner, else
   by attack direction (free mode). Remove `CycleTarget`, the cube marker and the LOCK button's lock. Training dummy can
   duel. Compile check.
2. **D2 Step and side-walk (code).** `GameAction.Step` (rename LockOn, keep saved binds, touch STEP, gamepad LB with
   flash step on R3); tap sidestep and hold side-walk on the motor (predicted, ticks, stamina); the side camera turning
   with the axis as you circle; turn lag + instant turn on Step. Afterimage on sidesteps. Placeholder poses (the dash's).
3. **D3 Dodge triangle (code).** `Tracks` on `AttackMove`, a wider sweep for tracking moves, the counter window after a
   sidestep dodge, "DODGE" / "COUNTER" pop text. Dummy option: throws straights or hooks at you.
4. **D4 Flank and ambush (code). Done 2026-12-08.** `CombatMath.BlowAngle` / `HitAngle` (Core); the server reads the
   blow's side in `ServerApplyHit` (body blows from the attacker, blasts / beams back along their path): flank = x2 guard
   drain and the victim is turned round to face it; back = no guard, no parry, x1.35 stun. Callouts ("Flank" /
   "Back attack", "Flanked" / "From behind"). Ki-sense edge rings in `GameHud` outside a duel (25 m, gold = strongest
   power, red pulse = winding up a heavy or a beam). Targeted T1 wasn't built yet, so Back is its own rule; when T1 adds
   `AttackHeight.Back` it should read `HitAngle.Back` instead of a second check. The back-arch reaction pose is Blender
   work (T4 / D5); for now the normal flinch plays.
5. **D5 Moves in Blender (effort high). Done 2026-12-08.** `StepPoses` (Blender actions `Step.*`, `tools/attack_keys_blender.py`
   group `step`): `side` / `air` (the sidestep on the ground and in the air, over the motor's 1.8 m / 0.3 s travel: push off in
   the first frames, land after the travel, so no foot skates; `quality` adds that travel), `walk` (the side-walk's lowered,
   half-open guard, an upper-body loop over the side shuffle gait), `turn` (keyed as 90 degrees) and `cross` (180, a hop-spin
   when the sides swap). Keyed to the right; each `...L` is the same motion to the left from the same orthodox stance (not a
   mirror, which would swap the lead foot). The animator plays the step to the motor's side when a sidestep starts, loops
   `walk` while side-walking, and standing in a duel plays `turn` once the body starts turning with the partner 25+ degrees
   off the facing (`cross` from 120), stretched to the real angle. With the sword drawn the sidestep still borrows the dash
   pose (the steps are keyed with fists). All `quality` clean, `check` round trip OK. No reference clip was in the library;
   keyed from the checklist. The back-arch reaction (D4) is still to key (Targeted T4).
6. **D6 Air duels.** Duel plane in flight (vertical framing, air sidestep, the camera following height changes).
   No group-fight framing: big battles, if ever, are a separate mode.

7. **W1 World camera (RPG mode, code).** A game-mode switch (PvP arena vs world); in the world the duel link and side
   view stay off and a target lock comes back: Elden Ring-style follow camera behind the player, lock / unlock press,
   flick the stick / mouse to switch targets, lock breaks on distance or line of sight; movement relative to the camera,
   strafing round the lock target; Rush / melee assist aim at it. Several attackers at once. Needs a world scene (or a
   test toggle in the arena) to try it.

### Order with the targeted-combat plan
D1-D3 can go before or after Targeted T1. D4 needs Targeted T1 (`AttackHeight.Back`). Targeted T2 (inputs) should come
after D1, so the low moves and down guard use stick **down** in the side view from the start.

## Open questions (decide when the task comes up)

- Gamepad: Step on LB with flash step moved to R3 (planned), or Step on R3?
- Should a duel also be startable by hand (a "challenge" press), or only by fighting (planned)?
- Side-walk: free while held (planned) or does it drain stamina?

Decided 2026-12-08: true 90-degree side camera for the whole fight, following the player; A-D / stick left-right only
move forwards and back; sidesteps are Step + up / down (stick down alone stays the low modifier).
