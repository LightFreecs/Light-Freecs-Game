# Working rules for this repo

These rules come from the repo owner and apply to every session.

## Branches: always work on `main`
- Do all work on `main`. This file is the owner's explicit permission to commit and push to `main`,
  even if the session was started on another branch (such as a `claude/...` branch).
- If the session starts on another branch, switch to `main` first (`git fetch origin main && git checkout main && git pull`).
  If that session branch already holds commits, merge them into `main` first.
- When a task is done: commit it, merge everything into `main` and push `main`. Leave no uncommitted
  changes and no unmerged branches behind.
- If a push to `main` is rejected, merge `origin/main` in (`git pull --no-rebase`) and push again; never force-push `main`.

## At the start of every session: check for unmerged branches
- Run `git fetch origin --prune && git branch -r --no-merged origin/main` before starting the task.
- If anything is listed, tell the owner which branches they are and what they hold (`git log --oneline origin/main..<branch>`),
  and ask whether to merge or delete each one. Don't merge or delete without asking.
- Also check `git status` for uncommitted changes.

## After each task: phone notification
- When a task is finished (or blocked and waiting on the owner), send a phone push notification
  (the PushNotification tool) with a one-line summary of what was done or what's needed.

## Animations: always use Blender
- Every new or changed animation is made in Blender: posed and keyed on the character's rig (the player is `PlayerRig` in
  `ArtSource/Player/player.blend`, built by `tools/basebody_blender.py`). Don't write pose numbers by hand or pose straight on a web bench.
- Use the `blender` MCP server (Blender 4.5 in `D:\Blender`). If Blender can't be reached, stop and ask the owner; don't fall back to another method.
- The player's moves play as keyed poses through the game's IK (`BasicMovesets.cs`, `AttackPoseSolver`), so convert the Blender keys
  to those poses and check the result on the game's solver (`docs/bench/`) before it goes in.

## Keep token usage down
Past sessions averaged ~225 turns with 300–700K tokens of context re-sent on every turn; that, not the edits, is what
burns the usage limit. So:
- **One task per session.** When the task is done (committed, pushed, notified), stop. LightFreecs runs `/clear` (or a new
  session) between tasks; don't chain the next task on. If a session gets long mid-task, say so and suggest `/compact`.
- **Never read a big file whole.** `grep -n` first, then `Read` with offset/limit around the hit (~150 lines).
  Big files: `BasicMovesets.cs` (200 KB), `ToonHairLightModel.cs` (100 KB), `ProceduralCharacterBuilder.cs` (92 KB),
  `PlayerProceduralAnimator.cs` (73 KB), `ToonFacePainter.cs`, `PlayerCombat.cs`, `MainMenuUI*.cs`, `PlayerMotor.cs`,
  `PlayerStats.cs`, `tools/outfit_blender.py`, `tools/attack_keys_blender.py` (40–65 KB each), and every
  `docs/bench/*.html` (body-bench 685 KB, aura-bench 440 KB). No `cat` / `Get-Content` of these in the shell either.
- **Effort:** default `medium` (`.claude/settings.json`). Raise to `high` (`set_session_effort`) for Blender posing /
  modelling, new combat systems or a new bench; `low` for renames and one-line fixes.
- **Docs:** read `docs/ARCHITECTURE.md` (spec, ~15 KB). `docs/HISTORY.md` is the 160 KB session log: grep it, never read it
  whole, and add your status note with `python tools/history_add.py "Heading" "bullet" "bullet"` (no reading needed).
- Don't re-read a file that is already in context; read the lines around your edit, not the file again.
- **Pictures stay in context for the rest of the session.** Check benches with `get_page_text`, `read_page` or
  `javascript_tool` numbers (`__bench.limbs`, `scan`) first; take a screenshot only when the look itself is the question,
  at `scale: 0.5`. Blender `look` with `max_size` 512 or less. Don't re-screenshot to confirm a small change.
- **Batch:** several independent reads/greps go in one message; several bench actions go in one `browser_batch`.
- **Bench HTML has giant one-line blobs** (body-bench line 1850 = 600 KB of mesh data, aura-bench line 914 = 410 KB,
  the eye/face/head benches 30–70 KB lines). A plain `grep` that hits one dumps it all: use `grep -n -o ".\{0,80\}word.\{0,80\}"`
  or pipe through `cut -c1-200`, and Read benches with offset/limit that skip those lines.
- **Cap shell output:** pipe long logs through `grep`/`tail`; for the Unity log only search for `error CS`.

## Project notes
- Unity project; the spec is in `docs/ARCHITECTURE.md`, the session log in `docs/HISTORY.md` (grep it).
- CI (GitHub Actions, manual dispatch): `tests.yml`, `build-windows.yml`, `build-ios.yml` (unsigned .ipa for sideloading).
  An IPA can't be patched to add new code; rebuild it with `build-ios.yml` (~20 min).
- The Toon Head (`ToonHead.cs`, `ToonFacePainter.cs`, `Resources/Eyes`) is the definitive head and eye system.
