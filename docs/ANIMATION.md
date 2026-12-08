# Animation: workflow and checklist

Every move is keyed in Blender on `PlayerRig` (`ArtSource/Player/player.blend`) and checked there, as text. The web benches
were retired on 2026-12-08: Blender runs a copy of the game's own solver (`tools/attack_keys_blender.py`), so what Blender
shows is what the game draws, and `quality` turns it into numbers.

Blender: `D:\Blender\blender-4.5.10-windows-x64\blender.exe` (below: `blender`). Headless runs print text and cost little;
the `blender` MCP is for keying in the open file.

## Workflow for one move

1. **Find a reference.** One or two clips of the same kind of move from a free motion library (below), dropped in
   `ArtSource/Reference/Motion/`. They are a yardstick only: never retarget, ship or copy their curves.
   Find the part you need: `blender --background --python tools/reference_motion_blender.py -- metrics jab.fbx`
   (then again with `--start s --end s` around the strike).
2. **Compare.** `blender --background --python tools/reference_motion_blender.py -- compare right jab.fbx --start 0.3 --end 1.1`
   prints both reports and a side-by-side table: timing shares (windup / fast window / recovery), peak speed, anticipation,
   follow-through, arc, holds. Decide what ours should take from it (usually weight, arcs, overlap), and what stays ours (anime
   speed, holds, bigger poses).
3. **Look at it beside ours, if needed.** In Blender (MCP or console):
   `import sys; sys.path.insert(0, r"D:\Big Projects\LightFreecs Game\tools"); import reference_motion_blender as R; R.show("jab.fbx", start=0.3)`.
   It stands 1.2 m to PlayerRig's side at the same height, starting at frame 0, and is removed before every save (`R.clear()`).
4. **Key our own move** on the `c.*` controls (`attack_keys_blender.py`: `load <move>`, key, then the live solver in the GUI).
   Key poses first (guard, anticipation, contact, follow-through, settle), then the in-betweens and offsets.
5. **Check, as text, until clean:** `blender --background --python tools/attack_keys_blender.py -- quality <move>` (measures
   the keyed action in player.blend; `--cs` measures what is in BasicMovesets.cs). Then `check <move>` (round trip).
6. **Export** (`export <move>`), paste into `BasicMovesets.cs`, compile check, commit.
7. **The owner reviews in the game.** Notes as "move, about when, what" (e.g. "swing, at the hit: elbow too high").
8. Add the status note: `python tools/history_add.py "Heading" "bullet" ...`.

At most one picture a round, and only when the look itself is the question: a Blender `look` at `max_size` 512 or less.

## What `quality` reports

| Line | Means | Fix |
|---|---|---|
| `POP` | a joint jumps in one frame with still neighbours: a solver flip, an elbow pole switching side, a bad key | move the elbow aim (`c.Elbow*`), or add a key between |
| `FLIP` | a bone turns ≥ 6° in one frame, 3× its neighbours: forearm / wrist / spine twist flipping | ease the `Twist` / `Wrist`, keep the elbow aim on one side |
| `SNAP` | the first frame of a Snap segment (a quintic ease-out covers ~67% of its travel in one frame at 100 fps) | fine as an impact frame; lengthen the segment or ease it Smooth if it reads as a pop |
| `TOO FAST` | faster than 25 m/s outside a Snap: reads as a teleport | give the segment more time |
| `REACH` | the fist lands > 10 cm off its target: the target is inside the body (the solver pushes it out) or out of reach | move the target |
| `SLIDE` | a foot slides > 2 cm while planted | keep the target still, or lift the foot (y over 0.2) to step |
| `holds` | stretches where everything is nearly still (≥ 0.05 s) | anime impact holds live here |
| strike line | per hand: peak speed and when, windup / fast / recovery, anticipation, follow-through, arc (1 = straight), travel and direction | compare with the checklist and the reference |

## The checklist (every move)

1. **Read in one sentence.** What the move is and where it lands. Key the extremes first, in-betweens last.
2. **Anticipation.** Before a fast move the hand (or blade) pulls back against the strike: about 5-15 cm for a jab, 20-40 cm
   for a heavy, with the hips and torso counter-turning. Heavier = longer windup (jab ~0.05-0.08 s, heavy 0.15-0.3 s).
3. **Contact.** A short fast window that peaks on the hit frame (`Hit` in the move). Snap into the contact key. Outside the
   Snap frame, keep joints under ~25 m/s.
4. **Impact hold.** 0.04-0.10 s nearly still on or right after contact; it is what makes anime hits read.
5. **Follow-through and overlap.** After contact the fist carries on 3-10 cm; the torso and head land 0.02-0.04 s after the
   arm (offset their keys), and the off hand pulls back to guard.
6. **Arcs.** Hooks, uppercuts and slashes travel on a curve (arc ≥ 1.15); jabs and thrusts go straight (~1.0).
7. **Weight.** Hips lead the strike; planted feet don't slide unless it is a deliberate skid; the head stays steady.
8. **Recovery.** Back to the guard on a Smooth ease. The reference's recovery share is a good guide; cancels may cut it.
9. **Clean.** `quality` shows no `POP`, `FLIP`, `TOO FAST`, `REACH`, or unplanned `SLIDE`. `SNAP` lines only where you meant them.
10. **Silhouette.** Readable from the game camera (behind the shoulder, 50° lens): arms clear of the body at the key poses.

## Free reference libraries

Download clips yourself (accounts and licence terms are yours to accept). Keep them in `ArtSource/Reference/Motion/`; the
folder is git-ignored because these licences allow use, not redistribution in a public repo.

- **Mixamo** (Adobe account, free): many fighting moves (punches, kicks, sword combos). Download as FBX, "Without Skin",
  30 fps or more, "In Place" off if the step matters. Bone names `mixamorig:*` are read automatically.
- **CMU Graphics Lab Motion Capture Database** (free): real mocap, BVH conversions are widely mirrored. Boxing and
  martial-arts takes exist among the subjects. Bone names like `LeftHand`, `LeftForeArm`, `LeftUpLeg` are read automatically.

Any other FBX / BVH works if its bones are named like those (hips, head, hands, forearms, feet, upper legs; prefixes before
`:` are ignored). If a clip's `direction` reads sideways, add `--turn 90` (or -90 / 180).
