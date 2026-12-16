# Project LightMMORPG — Session history

Every session's status note, oldest first (later entries win). Moved out of `ARCHITECTURE.md` on 2026-12-08 so
sessions stop loading ~45K tokens of history up front. **Do not read this file whole**: `grep -n` it for the class,
system or feature you are touching and read only those entries (`Read` with offset/limit).

## Status
- Foundation: Unity project, packages, CI workflows, embedded FishNet — done.
- Session 1 (Core + config + tests) — done. Asmdefs per layout; Core: `CombatConstants`, `DamageCalculator` (+`BeamDamage`),
  `ComboChain`, `EnergyPool`, `Cooldown` (tick + absolute-time), `GuardMeter`, `HealthPool` (KO down timer). Runtime/Config:
  `AbilityDefinition` (+`AbilityKind`), `GameConfig` (`Load()`, material/VFX slots empty). `ProjectBuilder.BuildConfig` writes
  `Resources/GameConfig.asset` + `Data/Abilities/{EnergyBlast,ChargedBeam,PowerSurge}.asset`; other builder steps are stubs.
  24 EditMode tests green. Interpretations: guard drain = (absorbed 80%)/2; Power Surge pauses both regen and charge;
  guard recovers 20/s when not blocking and refills after break stun (not in spec, tune later).
- Session 2 (toon look) — done. `Art/Shaders/ToonLit.shader` (`LightMMORPG/ToonLit`: 3-band main light + shadows, banded
  additional lights incl. Forward+ cluster loop, SH ambient, rim, emission, clip-space inverted-hull outline, ShadowCaster/
  DepthOnly/DepthNormals, SRP-batcher CBUFFER) and `AuraAdditive.shader` (additive fresnel + procedural noise, HDR).
  `ProjectBuilder.BuildArt()` (in `ProjectBuilder.Art.cs`, class is now `partial`) writes `Art/Materials/` (Fighter_Orange/
  Blue/Green/Purple, Fighter_Skin, Fighter_Accent, Arena_Ground/Wall/Pillar, FX_Aura/Beam/Blast/Impact) and
  `Art/ArenaVolumeProfile.asset` (Bloom thr 1 / int 1.2, Neutral tonemapping, slight saturation/contrast) into `GameConfig`
  (new: `fighterPaletteMaterials[]` + `GetFighterMaterial(i)`, `fighterSkinMaterial`, `arenaWallMaterial`, `impactMaterial`,
  `arenaVolumeProfile`). Reusable helpers for session 3: `SetupToonEnvironment`, `CreateGlobalVolume`,
  `CreatePlaceholderFighter` (root → "Graphics" child), `AddAuraShell`. `BuildLookTestScene()` → `Scenes/LookTest.unity`
  (menu only, not in BuildAll). Screenshot: `-executeMethod ...ProjectBuilder.CaptureLookTest -lookTestOut <dir>` (no
  -nographics) renders `LookTest_PC.png` + `LookTest_Mobile.png` and logs how much the Volume changes the image.
  Left: glows wash toward white against the bright daytime backdrop (a darker/dusk arena would show bloom better);
  `Assets/Resources/BillingMode.json` (Unity IAP store setting, not FishNet) left untracked.
- Session 3 (networked player, camera, arena) — done. **Namespace note:** the camera code is in `LightMMORPG.Cameras`
  (folder `Camera/`), because a `LightMMORPG.Camera` namespace would shadow `UnityEngine.Camera` in all `LightMMORPG.*` code.
  Runtime asmdef now also references `UnityEngine.UI`.
  - Input (`Input/`): `GameAction` enum (Jump, Sprint, FlyDown, ToggleFlight, Dash, FlashStep, Light, Heavy, Block, Charge,
    Blast, Beam, Surge, LockOn), `GameInputBindings` (code-built map, gamepad layout in its doc comment), `TouchInputState`
    (static: `Move`, `LookDelta`, `Press/Release/Tap(GameAction)`) for the session-4 touch overlay, `PlayerInputReader`
    (exec order -100; `PlayerInputReader.Local`; `Move`, `Look`, `Held/Pressed/Released(GameAction)`; Beam = Pressed→Held→Released;
    static `MenuOpen` blocks input; `TouchMode`; `LockCursor()`; Esc unlocks, click re-locks; `-autowalk` arg walks in circles).
  - `Player/PlayerMotor` (TickNetworkBehaviour, demo prediction pattern): state `IsFlying/IsBlocking/IsCharging/IsSprinting/
    IsDashing/IsStunned/IsGrounded/StunRemaining/Velocity/FacingYaw/Forward/LastFlashStepTime`, `PlayerMotor.Local`,
    `OnLocalPlayerStarted`. Owner: `FaceAimFor(seconds)` — call when attacking so the character turns to camera yaw.
    Server: `ServerApplyKnockback(velocity, stunSeconds)`, `ServerTeleport(pos)`, `ServerSetSpeedMultiplier(x)` (Power Surge);
    all in the reconcile. Stunned = no input (block/charge too). IsBlocking/IsCharging come from replicated input, so they are
    valid on the server for damage resolution.
  - `Player/PlayerIdentity`: SyncVars `PaletteIndex` (lowest free 0–3, applied to the body material) and `DisplayName`;
    static `All` + `OnPlayerAdded/Removed` — use for HUD/scoreboard/targeting; `Motor`, `ClientId`.
  - `Player/PlayerProceduralAnimator` animates `Graphics/Model` (never `Graphics`, FishNet smooths it). Hooks:
    `PlayLunge(strength)`, `PlayRecoil(worldDir, strength)` — call from session-4 observers RPCs.
  - `Cameras/ThirdPersonCamera` (on Main Camera, `Instance`): `CurrentTarget` (PlayerIdentity or null), `AimDirection`
    (chest → target, else camera forward), `IsLockedOn`, `Yaw/Pitch`, `CycleTarget()/ClearTarget()`. Feeds the motor via
    `PlayerMotor.CameraYawProvider/LockedOnProvider`.
  - `Networking/NetworkBootstrap` (on NetworkManager): `StartHost/StartClient(ip)/StartServerOnly/StopAll`, `Status`.
    Args: `-host`, `-client [ip]`, `-server`, `-port N`, `-netlog` (logs all player positions every 2 s), `-quitafter S`.
    Batch mode / UNITY_SERVER without a flag = dedicated server. `Networking/ConnectMenu`: runtime uGUI (legacy `Text` with
    `LegacyRuntime.ttf`, no TMP), static helpers `CreatePanel/CreateText/CreateButton/CreateInputField`; creates an
    EventSystem with `InputSystemUIInputModule`.
  - Builder (`ProjectBuilder.Arena.cs`): `BuildPrefabs()` → `Prefabs/Player.prefab` (NetworkObject prediction Other,
    graphical object Graphics, teleport threshold 5 m; CharacterController h2.5 r0.45; reader, motor, identity, animator)
    and registers it in `Assets/DefaultPrefabObjects.asset` via FishNet's internal `Generator.GenerateFull` (reflection)
    with a manual fallback. `BuildArenaScene()` → `Scenes/Arena_01.unity` (r30 m round arena, walls + invisible
    barrier/ceiling at 30 m, 6 pillars with glowing crystals + point lights, 10 rocks, procedural dusk sky `Sky_Dusk.mat`,
    low orange sun, global Volume, 4 spawns at r18, Main Camera, NetworkManager + Tugboat 7770 + PlayerSpawner + bootstrap,
    ConnectMenu). `ConfigureBuildSettings()` puts Arena_01 first, windowed 1280x720, run in background.
    `BuildWindowsPlayer()` (`-buildTarget Win64`) → `Builds/Windows/LightMMORPG.exe`.
  - Verified: compile clean, BuildAll clean, 24 EditMode tests green, Windows build OK (102 MB). Smoke test (two
    `-batchmode -nographics` instances: `-host -netlog` and `-client 127.0.0.1 -autowalk -netlog`): both connected, 2 players
    spawned on both sides with distinct palettes, client's circle walk (8.5 m/s) seen on the server within ~0.6 m of the
    client's own position. Not verified: rendering/look of Arena_01, camera/lock-on feel, cursor lock, flight/dash/flash step
    by hand (needs a person at the keyboard). `Assets/Scenes/SampleScene.unity` (template) is still 2nd in the build list.
- Session 4 (combat, powers, match loop, HUD, touch) — done.
  - Core: `BuffTimer` (Power Surge timer), `CombatMath` (melee hit centre, server charge validation `ValidateCharge`
    with 0.25 s slack, knockback vectors + tuning constants, `PickSpawn`, `LightAttackInterval` 0.25 s anti-spam).
    6 new EditMode tests (`CombatExtrasTests.cs`) → **30 green**.
  - `Combat/PlayerStats` (NetworkBehaviour): SyncVars `Health` (sent every tick), `Energy`/`Guard` (0.1 s), `GuardBroken`,
    `SurgeRemaining`, `IsDown`, `DownRemaining`, `Kos`, `Deaths`; name/palette stay on `PlayerIdentity`. Server tick runs the
    Core pools: regen 4/s, hold-Charge +30/s (motor's replicated `IsCharging`), guard recovery, surge expiry (pauses regen).
    `ServerApplyHit(attacker, dmg, hitstun, knockback, point, kind)` = surge + block (80%) + guard drain/break (1 s stun) +
    `PlayerMotor.ServerApplyKnockback`, KO credit to last attacker, down 5 s (motor kept stunned) → `ServerTeleport` to a
    random `PlayerSpawner.Spawns` point (avoids the previous one) with full stats. Client events `OnHitFeedback`, `OnKnockout`.
  - `Combat/PlayerCombat`: owner reads input, plays own swing/VFX at once, `[ServerRpc]` with aim (`ThirdPersonCamera.AimDirection`
    = lock-on target or camera forward; `AimOverride` hook for bots). Server validates alive/not stunned/cooldowns
    (`Cooldown` absolute time)/energy/combo (`ComboChain`); melee = `OverlapSphere` r1.2 at 1.3 m along aim; Energy Blast =
    server-simulated spherecast projectile list (no NetworkObject) + `RpcBlast` visual copies; Charged Beam = CmdBeamCharge
    (server records start) → CmdBeamFire(claimed charge, validated) → `SphereCastAll` r1 up to first world collider, pierces
    players, dmg 150→400; Power Surge via `ServerActivateSurge` (+35% dmg, +20% speed via `ServerSetSpeedMultiplier`).
    Observers RPCs are `ExcludeOwner`. Owner-side cooldown estimates feed the HUD (`Cooldown01`, `CanAfford`).
  - Feel: `VFX/CombatFx` (impact flash, blast visual, beam cylinder 0.4 s, hit-stop on both models, recoil, camera shake via
    new `ThirdPersonCamera.Shake/ShakeNear`), `BeamChargeVisual` (growing glow ball), `VFX/PlayerAura` (aura shell: surge
    big/steady, energy charge flickering). Animator: runtime fist/foot spheres, `PlayAttack(kind, index)` (jab L, jab R,
    kick, double-fist finisher, overhead heavy, cast poses), `HitStop`, KO topple + shrink-out before respawn.
  - UI (runtime uGUI, created by a "HUD" object the arena builder now adds): `UI/GameHud` (HP/energy/guard/surge bars top-left,
    ability icons with cooldown sweep + energy dimming bottom-centre on PC, target bar when locked on, name plates + HP above
    others, KO countdown, KO feed, corner scoreboard KOs/deaths — Tab stays lock-on), `UI/TouchControls` (floating joystick
    left, drag-look right, buttons for all actions incl. hold beam/block/charge, cooldown sweep on power buttons, writes
    `TouchInputState`), `SafeAreaFitter`, `UiKit`. `-touchui` forces touch mode on PC (`PlayerInputReader.ForceTouchUI`).
  - Smoke harness: new `-autoattack` (`Combat/CombatAutoPilot`, drives the local player through `TouchInputState`: approach,
    4-hit combo, heavy, back off, 3 blasts, full beam, charge when low, repeat). `-netlog` now also logs `[Combat]` on the
    server and `[Sync] <name> hp a -> b` on a remote client.
  - Verified: compile clean, BuildAll clean, 30 tests green, Windows build OK. Two `-batchmode -nographics` instances
    (`-host -netlog`, `-client 127.0.0.1 -autoattack -netlog`, ~75 s): server logged 47+ hits (light 30/30/40/60, heavy 110,
    blast 45, beam 400 at 1.5 s charge), 3 KOs credited to the attacker (KOs/deaths counted), respawns at different spawns
    with hp 1000; client log shows 50 `[Sync]` HP updates of the host's player incl. `-> 0` and `0 -> 1000`. No exceptions.
  - Not verified (needs a person / GPU): how any VFX, HUD, name plates or touch overlay look; touch on a real phone/notch;
    block/guard break and Power Surge in a live match (code paths compile, not exercised by the bot); hit-stop/shake feel.
  - Known gaps / later: no lag compensation (as planned); after a finisher the knocked-back target can leave the heavy's
    reach (bot's first heavy missed); beam is stopped by rocks/pillars (by design); scoreboard columns use a proportional
    font so they don't line up perfectly; `FishNet.Config.XML` / `ArenaVolumeProfile.asset` get regeneration churn from
    BuildAll (left uncommitted).
- Session 5 (verify, tidy, ship) — done.
  - Builder idempotency: `ArenaVolumeProfile` now reuses its Bloom/Tonemapping/ColorAdjustments sub-assets (stable fileIDs)
    instead of destroy + re-add; new `ProjectBuilder.SaveSceneStable` keeps the previous `.unity` file when the regenerated
    scene differs only in Unity's random object fileIDs (order-independent YAML compare). Used for Arena_01 and LookTest.
    `FishNet.Config.XML` just flips `Loaded` to true once (FishNet's own editor code) — committed as true, then stable.
  - Removed unused template packages: purchasing, analytics, collab-proxy, 2d.sprite, 2d.tilemap, multiplayer.center
    (visualscripting was not present). Deleted the IAP-generated `Assets/Resources/BillingMode.json`. Unity Connect
    settings flipped `m_Enabled` to 0 as a result.
  - CI review: GameCI images exist for 6000.5.1f1 (`ubuntu-…-windows-mono-3`, `linux-il2cpp-3`, `ios-3`; version
    auto-detected). Windows standalone backend is Mono, so building on Ubuntu is fine. Fixes: free-disk-space step on
    builder jobs, Library cache keyed on Assets/Packages/ProjectSettings, tests job gets `checks: write`, iOS Xcode
    project is tarred before upload-artifact (which drops exec bits/symlinks the Unity build phases need). Triggers
    unchanged (Windows/server: main + manual). Workflows not run (secrets not added yet).
  - Verified: compile clean without the removed packages, BuildAll clean and idempotent (2 consecutive runs leave git
    clean), 30/30 EditMode tests green, Windows build OK, `tools/Play.ps1` with `LIGHTMMORPG_NOLAUNCH=1` rebuilt in 39 s
    and exited 0, combat smoke (host + `-client -autoattack`, 75 s): 54 `[Combat]` hits, 3 KOs, 47 client `[Sync]`
    lines, 0 exceptions.
  - README rewritten: how to play, controls (PC/gamepad/touch), two-PC multiplayer (UDP 7770, firewall), adding the 3
    secrets, iOS .ipa + Sideloadly, known limitations.
  - Still for the user: add `UNITY_LICENSE`/`UNITY_EMAIL`/`UNITY_PASSWORD` secrets, run Tests / Build Windows / Build iOS,
    sideload and hand-test on a phone. Next steps: lag compensation, real art/audio, accounts + persistence, Android.
- Procedural characters (branch `design/procedural-characters`) — done, looks are placeholder-quality by design (the user
  will provide sketches to refine one hero).
  - `Scripts/Runtime/Characters/`: `CharacterRecipe` (serializable: height, muscle, bulk, proportions, head size, skin,
    hair style/colour/tip colour/spikes, eye shape/colour, brows, expression, outfit type (Gi / ArmoredSuit / JacketPants /
    CroppedJacket), legwear, colours, belt/wristbands/boots/laces, accessory, aura colour, seed), `CharacterPresets`
    (`ForPalette(i)` = the one in-game hero "Kaien" recoloured per palette; `Distinct(i)` = 4 different designs kept for
    later), `ProceduralCharacterBuilder` (`Build(recipe)` → GameObject; `GenerateData` thread-safe + `Upload` main thread;
    per-recipe cache; `Prewarm(recipes)` on worker threads — `PlayerIdentity` prewarms all 4 at game start),
    `SdfMesher` (SDF primitives: round-cone limbs / ellipsoids / boxes / cylinders / planes / custom; smooth-union groups;
    block-culled, multithreaded naive surface nets; distance-based skin weights), `FacePainter` (face texture: eyes, brows,
    nose, mouth by expression; two-tone hair gradient), `CharacterRig`, `ProceduralCharacter` (component on
    `Graphics/Model`; `[ExecuteAlways]`, generated objects are DontSave in edit mode).
  - Mesh: body/head/hands/outfit shells are separate SDF parts in ONE skinned mesh, one submesh per material slot
    (`LightMMORPG/ToonLit` instances, cached by colour). Outfit shells are the body primitives grown outwards, so they skin
    with the same weights. Hair = tapered Bezier clumps rigid on `Head`. Covered skin is not meshed. ~60–77k verts per hero,
    data generation ~200–300 ms on a worker thread (16-core PC), main-thread upload ~3–5 ms. Not under 50 ms cold — the
    prewarm + cache keeps it off the spawn frame. Later: LOD/decimation for iOS, Burst jobs if cold time matters.
  - **Rig for the animation session** (GameObject names = `CharacterBone` enum, under `Graphics/Model/Character_<name>/`):
    `Hips → Spine → Chest → UpperChest → Neck → Head`; `UpperChest → Left/RightShoulder → UpperArm → LowerArm → Hand →
    {Thumb, Index, Middle, Ring, Little}{Proximal, Intermediate}`; `Hips → Left/RightUpperLeg → LowerLeg → Foot → Toes`.
    Bind pose: all bone rotations identity (axes = model axes: +Y up, +Z forward, +X = character's right; Left* bones at
    −X), arms in an A-pose 40° from vertical, palms toward the thighs, thumbs forward. `CharacterRig`: `this[bone]`,
    `ResetPose()`, `ApplyRestPose()`, `SetModelRotation(bone, q)` (model-space, parents first), `GetModelRotation`,
    `Inherit`, `SetFingerCurl(side, 0..1)`, `SolveTwoBone(upperBone, target, pole, weight)` (model-space 2-bone IK),
    `Height`, `AuraColor`. Bone names follow Unity Humanoid naming (no Avatar is built yet).
  - `PlayerProceduralAnimator` drives the rig when `Graphics/Model` has a `ProceduralCharacter`: rest stance with fists,
    run swing (legs/arms), flight tuck, block guard and power-up stance via IK, attack targets via IK (old limb spheres are
    only used without a rig). Lean/bob/dash stretch/KO topple on `Model` unchanged. CharacterController height = hero height.
  - Builder: `BuildPrefabs` now makes `Player → Graphics → Model (+ProceduralCharacter)`; `BuildCharacterShowcase()` →
    `Scenes/CharacterShowcase.unity` (4 heroes, dusk light, global Volume; menu only, not in BuildAll);
    `CaptureCharacterShowcase -showcaseOut <dir>` (timings + Showcase_Full/Faces/Hero/Back.png),
    `CaptureShowcaseView -view "px,py,pz,lx,ly,lz,fov"` (debug close-up), `-partStats` logs per-part verts/ms.
  - Verified: compile clean, BuildAll clean + idempotent, 38/38 EditMode tests (8 new: mesh validity, NaNs, unit normals,
    weights sum 1, vertex budget 90k, determinism, seed changes output, rig hierarchy/IK), Windows build OK, smoke test
    (host + `-client -autoattack`, batchmode): 46 hits, KOs, 40 client syncs, 0 exceptions. Not verified: the rig
    animation in a rendered live match (headless only), iOS performance.
- Face part presets (branch `claude/sharp-dijkstra-ka57x9`) — the user wants presets *on top of* sliders, per part.
  - `Characters/FaceParts.cs`: `JawPreset`/`ChinPreset`/`NosePreset`/`EarPreset` (Classic = the original head, Head1 =
    traced from the user's Blockbench head, plus Square/Strong/Pointed/Small/Button/Long). Recipe fields under "Face
    parts": the preset + sliders that adjust it (jawWidth/Length/Forward/Thickness, chinSize/Length/Forward,
    noseSize/Length/Height, earSize/Height/Flare; 1 / 0 = preset as is). `FaceParts.Resolve(recipe)` → shapes used by
    `Ctx.Head()` (face ellipsoid width, jaw limbs, chin, nose limb, ears) and by `FacePainter` (nose lines follow the
    nose tip). Classic + neutral sliders reproduce the old head exactly. Kaien uses the Head1 part presets.
  - Not built yet: an in-game character creator; the presets/sliders are recipe fields (inspector on
    `ProceduralCharacter` with "Use Custom Recipe"). Note: `claude/trusting-allen-3heaok` (WIP) replaces the head with
    the Face Shape Bench SDF — when it lands, these part presets need porting onto its sliders/curves.
- Settings (branch `claude/sharp-dijkstra-ka57x9`) — the placeholder rows now work.
  - `Settings/GameSettings.cs` (PlayerPrefs `settings.*`, applied at startup via RuntimeInitializeOnLoadMethod, skipped in
    batch mode): graphics quality Low/Medium/High (render scale, MSAA, shadow distance on a runtime *copy* of the active
    URP asset, so the project asset never changes), frame-rate cap 30/60/120/unlimited (default 60; iOS would otherwise
    run at 30), look sensitivity ×0.25–3 and invert look Y (read live by `PlayerInputReader`), keyboard/mouse rebinds
    (binding overrides JSON, loaded in `GameInputBindings.EnsureCreated`; binding index 0 = keyboard/mouse).
  - Menu: `MainMenuUI` is now partial; `MainMenuUI.Settings.cs` builds the setting rows (click / Enter cycles the value)
    and a Controls dialog (`State.Controls`, 14 actions in two columns, interactive rebinding with Esc to cancel,
    duplicate-key toast, Reset to defaults). Audio row says "No sound yet"; Account row stays "coming soon".
  - Verified outside Unity only: compiled against Input System 1.19.0 source + uGUI source + Unity 2021.3 reference
    assemblies (URP asset stubbed). Not run in the editor: layout/fit of the two dialogs, rebinding feel, quality
    switching on a device.
- Accounts + leveling (branch `claude/sharp-dijkstra-ka57x9`) — built here; the user chose not to use the uncommitted
  accounts work on their PC.
  - Rules `Core/Progression.cs`: `MatchResult` (KOs, deaths, minutes, won, training) → `XpFor` itemised XP (100/KO,
    10/min up to 15 min, +50 finishing (≥2 min), +150 most KOs; training ×0.4 capped at 150, no win bonus; deaths cost
    nothing). Levels 1–50 (`XpToNext` = 250 + 50·level), `LevelFor`, `LevelProgress`, `AddXp` (level-ups + unlocks).
    Unlock table: face-part presets (ids = the preset enum names; Classic/Head1 free) and titles (Rookie 2, Brawler 10,
    Ace 20, Champion 30, Legend 50). Accounts store total XP only; level/title/unlocks are derived.
  - `Accounts/AccountStore.cs`: accounts on this device in `persistentDataPath/accounts.json` (storage behind two
    delegates → swap for an online backend later). Names 3–16 `[A-Za-z0-9_]` (case-insensitive unique), passwords
    ≥6, stored as salted PBKDF2-SHA256 (60k iterations) only. Stays signed in (`lastSignedIn`). `Record(MatchResult)`
    adds XP/stats (matches, wins, KOs, downs, training sessions, minutes); guests get a result but nothing is saved.
  - `Accounts/MatchTracker.cs`: `NetworkBootstrap.StartHost/StartClient/StartTraining` → `Begin`; `MatchSession.Leave`
    (and Application.quitting mid-match) → `Finish` reads `PlayerStats.Local` Kos/Deaths, won = most KOs (≥1),
    skips visits under 30 s with no KO.
  - `PlayerIdentity`: a signed-in owner sends its account name (`ServerSetName` ServerRpc, validated) → HUD names.
  - Menu (`MainMenuUI.Account.cs`): player card = account name, "Lv N · Title", XP bar, click → Account dialog
    (`State.Account`: Sign in / Create account tabs with SHOW/HIDE on password fields (`PasswordReveal`), confirm password and a live password-rule checklist; or profile: level, XP, stats, unlocked list, next unlock, sign out); Settings →
    Account row opens it too. Back in the menu after a match → results dialog (`State.Results`: XP lines, total,
    level bar, LEVEL UP + unlocks; guests get a "Create account" button). MenuTheme playerName/Level/Rank are unused now.
  - Tests: `ProgressionTests` (7) + `AccountTests` (6), run outside Unity with NUnit: pass. The whole runtime compiled
    against FishNet + Input System source and Unity 2021.3 reference assemblies (only library-version errors left).
  - Not done / not verified: face-part unlocks aren't enforced (no character creator yet), online accounts (needs a
    server), the dialogs' look and typing on iPhone/gamepad, a real two-player match with names.
- Whole-head presets (same branch) — optional, no fighter uses one now.
  - `CharacterRecipe.headPreset` (`HeadPreset` enum in `Characters/HeadPreset.cs`): `Procedural` (SDF head + painted
    face + hair) or a hand-made head mesh from `Resources/Heads/<name>.json` (`Head1` = the Blockbench head).
  - Builder: `PresetHead` appends the head vertices scaled by `headSize`, weights rigid on `Head` blending into `Neck`
    between `neckBottom` and `neckTop` (chin); skin submesh uses the recipe skin tone + shared skin material, other
    colours become `SlotKind.Detail` slots (no outline, soft shading). No procedural hair or face slot on preset heads.
    `HeadPresetLibrary.Preload` runs on the main thread in `GetOrGenerate`/`Prewarm` (Resources is main-thread only).
  - Adding a head: export ASCII FBX from Blockbench (head centred on X, facing +Z), then
    `python3 tools/blockbench_head.py Head.fbx Assets/_Project/Resources/Heads/<Name>.json --chin <model Y of chin> --cut <Y below which skin is dropped> [--drop parts]`,
    add `<Name>` to `HeadPreset`, write a `TextScriptImporter` meta (or let Unity make one). The tool fits chin→crown to
    the procedural head, mirrors X for Unity, makes winding consistent, closes tiny holes, smooths normals.
    Head1: `--chin 7.3 --cut 5` (drops the bust base). Sources (`.bbmodel`, cleaned FBX) live in
    `LightFreecs/BlockBench-Port` `models/Head1/`.
  - Verified outside Unity only (no editor in that session): compiled the Characters code + tests against Unity
    2021.3 reference assemblies, ran `GenerateData` for all 4 heroes with managed math stand-ins (no NaNs, unit normals,
    weights sum 1, crown exactly where the procedural crown is) and rendered it; part presets: every preset set at both
    slider extremes valid, all-Classic hero unchanged (same vertex count). Not yet seen in the
    real editor/game: the toon look of the eye pieces, outline on the head, neck blending while animating.
- Start menu (branch `design/start-menu`, from `design/procedural-characters`) — done. Design = the user's bench pick
  (https://claude.ai/artifact/8FrfjPP8Hq4ktScWhXDKwY, `bench/choice`): "Dusk Isle" layout + "Horizon Ribbon" buttons, Blue Sky
  default with Dusk and Night, cel-shaded clouds. The user says it is NOT final: every value lives in one asset for tweaking.
  - **Tweak here:** `Resources/MenuTheme.asset` (`Menu/MenuTheme.cs`): fonts, copy (title, ribbon items, player card, news),
    sizes/spacing in 1920×1080 reference px, fade/glow timing, camera framing/drift, and the 3 `SkyPreset`s (sky gradient,
    sun/moon, stars, key light, ambient, fog, cloud bands, island colours, UI accents). BuildAll only creates it when missing
    (keeps inspector edits); `LightMMORPG/Reset Menu Theme` or BuildAll with `-resetMenuTheme` restores the code defaults.
  - Scene `Scenes/MainMenu.unity` (`ProjectBuilder.BuildMainMenuScene`, in BuildAll; build settings: MainMenu, Arena_01, …)
    holds only camera, sun, global Volume (`Art/MenuVolumeProfile.asset`: bloom thr 1.25, **tonemapping None** — URP's
    default profile turns Neutral on, which greyed the UI) and `MainMenuScene`, which builds everything at runtime:
    `MenuSky` (preset → `SkyGradient` skybox, light, fog, materials; choice in PlayerPrefs `menu.sky`), `FloatingIsland`
    (procedural grass cap with drippy lip, flat-shaded rock + smooth-normal `OutlineOnly` shell, stone disc + glowing ring,
    pillars, boulders, bobbing hanging rocks), `MenuFighter` (player's palette from `PlayerProfile.Palette`, heroic idle pose
    via the rig + IK, faint aura shell + sparkles), `ToonClouds` (merged-sphere cumulus meshes, `ToonCloud` shader: 3 flat
    bands with noisy edges, highlight bubbles, glowing underside rim, noise-clipped wispy silhouettes; drifting; cloud bank
    below), camera drift + island bob.
  - UI `MainMenuUI` (runtime uGUI, Screen Space – Camera so RT screenshots include it, safe area, match height ≥16:9):
    title state (press any key / tap to start), ribbon (Story, Training, **Play Online** with sun dot + subtitle, Fighters,
    Abilities, Shop), player card, currency, Friends/Settings/Quit icons (Quit hidden on touch), patch news, toasts,
    Play Online dialog (Quick Match = toast, Host, IP field + Join, Server Only), Settings (working sky picker, other rows
    placeholders). Keyboard/gamepad via explicit navigation, hover selects, Esc/B goes back. Helpers in `MenuUi.cs`
    (generated rounded/glow/line/icon sprites, `LetterSpacing` mesh effect, `GlowSelectable`). Fonts: Roboto (Apache 2.0,
    `Art/Fonts`, bench used Exo 2 — swap in the theme).
  - Networking: `Networking/NetLaunch` hands mode + IP from the menu to the arena (`NetworkBootstrap` takes it, else the
    command line as before). `-host/-client/-server`/batch mode skip the menu (MainMenu loads Arena_01 at once), so the
    smoke tests are unchanged. `ConnectMenu` removed; Arena_01 has `MatchSession` (connecting card + Cancel, failure/timeout
    15 s → menu with error toast, server-only status card, Esc / gamepad Start / touch ❚❚ pause menu with Resume and Leave
    match → `NetLaunch.ReturnToMenu`, menu skips its title). Arena's NetworkManager is no longer DontDestroyOnLoad.
    `UiKit.UIFont` / `UiKit.EnsureEventSystem` replace the ConnectMenu helpers.
  - Test hooks (player): `-menuCapture <dir>` renders Title / Menu ×3 skies / PlayOnline / Settings at 1920×1080 and
    2532×1170 (iPhone 14 safe area) and quits (works in `-batchmode`); `-menuAutoplay host|join [-menuAutoplayIp ip]`
    presses the menu buttons (smoke test of the real flow).
  - Verified: compile clean, BuildAll clean + idempotent, 38/38 EditMode tests, Windows build OK, smoke tests (CLI host +
    `-client -autoattack`: 38 hits, 32 client syncs; menu-autoplay host + join: 46 hits, 39 syncs; 0 exceptions),
    `tools/Play.ps1` NOLAUNCH rebuilt in 54 s. Not verified by hand: mouse/keyboard/gamepad feel, real iPhone, Esc menu.
  - Differs from the bench: Roboto instead of Exo 2 (no download); a soft sky-tinted scrim behind the ribbon so it reads
    over white clouds; Quit really quits on PC; Server Only added to Play Online (the bench had Quick/Host/Join); no
    shooting star at night; no glass blur on panels (translucent fill only). Palette choice is local only (the server still
    assigns palettes) — hook it up with the character creator.
- Levels + fighter stats (branch `design/start-menu`, uncommitted at the time of writing) — a level now matters in play.
  - Rules `Core/FighterStats.cs` (pure): `StatId` Power / Vitality / Speed / Ki / Defense; `StatAllocation` (five public
    ints, JsonUtility-friendly, `Pack()`/`Unpack(int)` = 6 bits per stat for the network, `+` operator);
    `FighterStats.PointsFor(level)` = 1 point per level after the first (49 at level 50), `MaxPerStat` 20, `TryAdd` /
    `TryRemove` / `Respec()` (free), `IsValid(level, alloc)` and `Validated(level, alloc)` (invalid → base stats, never
    "trimmed"), `Compute(spent, bonus = default)` → `FighterNumbers` (multipliers, all exactly 1 with no points, so a
    level 1 / guest fighter is the original balance). Per point: Power +0.5% damage dealt; Vitality +0.75% max health;
    Speed +0.25% run / sprint / fly / dash; Ki +1% max energy and +1% regen + charge rate; Defense −0.4% damage taken
    and +1% guard meter. At the 20 cap: +10% dmg, 1150 HP, +5% speed, 120 energy, −8% taken, 120 guard. Levels give
    points only, nothing else.
  - **Plug points for the next sessions:** items = pass their summed points as `bonus` to `FighterStats.Compute`
    (spent + bonus counts up to `MaxEffectivePerStat` 30 per stat; `PlayerStats.ServerApplyBuild` is where the server
    turns an allocation into pools / speed — extend it with the bonus and sync it like `Build`). Minigames / quests =
    `AccountStore.GrantXp(amount)` (adds XP, saves, returns the `LevelUpResult`; guests get the result, nothing saved).
  - Persistence: `AccountRecord.stats` (+ `UnspentStatPoints`), `AccountStore.Stats` / `SetStats(alloc)` (refused for
    guests and for allocations that don't fit the level). `accounts.json` is now `version` 2 (`AccountStore.FileVersion`);
    version 1 files load with zero stats, and any saved allocation that isn't valid for the account's level is refunded
    on load.
  - Combat (server-authoritative): `PlayerStats` has SyncVars `Level` (0 = none: the training dummy; guests 1) and
    `Build` (packed allocation); every machine derives `Numbers` from `Build`, so `MaxHealth/MaxEnergy/MaxGuard` are
    the same everywhere. The owner sends `CmdSetBuild(level, packed)` once in `OnStartClient` when signed in; the server
    clamps the level to 1–50, drops an allocation that doesn't fit it, ignores re-sends, then `ServerApplyBuild`:
    pools get new maxima (`HealthPool.SetMax`, `EnergyPool.Configure`, `GuardMeter.SetMax`, fill fraction kept) and the
    motor gets `ServerSetStatSpeed` (new `StatSpeed` in the reconcile, multiplied with the Power Surge multiplier).
    `ServerApplyHit` multiplies by the attacker's `DamageMultiplier` and the victim's `DamageTakenMultiplier`.
    Training uses the same path (the dummy has base stats). **Limit:** accounts are device-local, so the *level* is the
    client's word; only the allocation-vs-level check is enforced until there are online accounts.
  - Menu: new ribbon item `stats` (in `MenuTheme` defaults and `MenuTheme.asset`) → `State.Stats`
    (`MainMenuUI.Stats.cs`): level + title, XP bar, points to spend, five rows (− / + , "n / 20", resulting numbers from
    `GameConfig` × multipliers), Reset, Done; edits a working copy and saves on Done / Esc. Guests see base numbers and
    get a toast. Results dialog adds "+N stat points" to LEVEL UP; the player card shows unspent points.
  - HUD: `PlayerStats.NameWithLevel` ("Name  Lv 12") on name plates, the lock-on target bar and the scoreboard.
  - `-menuCapture` also writes `Stats` (preview: level 24 with points spent, via `ShowStatsPreview`) and `Stats_Guest`.
  - Tests: `FighterStatsTests` (11): points per level, level-1 numbers = today's constants, cap numbers, bonus points,
    spend / cap / respec, validation rejecting over-spent builds, pack round trip, pool maxima, account save / load,
    guest, version 1 file + refund of a bad allocation.
- Toon Head (branch `claude/bench-continuation-ovh2yg`) — the user's pick from the Toon Head bench
  (https://claude.ai/artifact/1CQK8oY3jXA2pDiNgSt6Kd: "Ship this, it is perfect"). Replaces the SDF head of every hero.
  - `Characters/ToonHead.cs`: head measured from the user's Blockbench model (straightened, chin = 0, crown = 1 "head
    units"; tall round skull, eyes at 38 % of the head height, narrow V chin, forward nose, short back of the neck).
    `ToonHeadSettings` = the bench's 22 sliders (head width, skull height, back of head, face depth, cheek width/fullness,
    jaw width, face length, chin width/shape/forward, nose size/height, mouth height, eye size/height/spacing, brow height,
    ear size/height/angle, neck width) + `eyeStyle`; all 1 / 0 = the measured head. `ToonHeadPresets.Get(i)` = the bench
    shapes (Your model, Soft-V, Round, Sharp, Square-Jaw Hero, Long / Mature, Heart, Young). `Apply` → `ToonHeadShape`,
    `BuildMesh` (72 columns, 16 skull + 40 face + 3 jaw→neck + 5 neck rows, lofted ears; same index order as the bench —
    three.js and Unity mirror each other, so it already faces outward), `ShadowMap` (256², the painted face shadow).
  - `Characters/ToonFacePainter.cs`: paints eyes/brows/mouth into one 1024² RGBA face texture (transparent skin) laid on
    by a front planar projection (head x −0.5…0.5, y −0.1…0.9). Eyes: the three traced sketches from the Low-Poly Head
    bench (`Drawn`, `Tall`, `Wide`; small anti-aliased polygon/ellipse/stroke rasterizer) and the hand-made layered eye
    from the Eye Bench (`HandMade`: `Resources/Eyes/eye_{base,tone,highlight}.bytes` = PNG bytes, decoded once on the
    main thread by `ToonEyeLayers.EnsureLoaded`; falls back to `Drawn` if not loaded). Iris colour = `recipe.eyeColor`,
    brows from the hair colour. Brows rise for taller eyes like on the bench.
  - `Resources/Shaders/ToonFace.shader` (`LightMMORPG/ToonFace`, in Resources so builds include it): body N·L band +
    painted face shadow (light angle around the head → threshold, map → edge shape; head axes from the skinned tangent =
    model +X, forward = right × up), lit/shade = the body skin's colours (neck joins cleanly), SH ambient, faint rim, world
    cast shadows, features from `_BaseMap` × front weight (uv1.w), outline #9c5446 thinner across the face (uv1.z mask).
    Vertex data: uv1 = (sin θ, height, face mask, front weight), tangents = (1,0,0,1) on every vertex.
  - Builder: head on the `face` slot, placed by `HeadToModel` (1 head unit = 0.287 m × headSize, chin 0.027 below the
    Head bone); head rows skin to Head, neck rows blend into Neck; the body's SDF neck now ends inside the toon neck; the
    hair's scalp ellipsoid / hairline / ear cut-outs follow the toon skull. Heroes: Kaien = Your model + Drawn, Seiran =
    Sharp + Wide, Gorran = Square-Jaw Hero + Tall, Veyl = Heart + hand-made eye. Old `FacePainter` face (eyeShape, brows,
    expression) is unused by heads now (hair gradient still from it).
  - Tests: `ToonHeadTests` (all shape presets → valid mesh, outward normals + winding, sliders, painted eyes mirrored,
    shadow map gradient, recipe clone, character carries the face data). Written without a local Unity: compile + tests
    run on CI (Tests workflow, manual dispatch). Not yet seen in a rendered match; no in-game creator UI for the sliders
    yet (the settings live on `CharacterRecipe.toonHead`).
- Merge of the stats work (`ios-build/stats`) with the Toon Head (branch `claude/nice-rubin-zgndov`). The Toon Head and
  its eyes are the definitive head; the older head work on the stats branch was dropped: `EyeLayers` (1024² layered eye,
  `Resources/Eyes/eye_iris_tone.bytes`) and the hand-made preset head (`HeadPreset`, `Resources/Heads/Head1.json`,
  `SlotKind.Detail`, `tools/blockbench_head.py`). `Resources/Eyes/eye_*.bytes` are the Toon set read by `ToonEyeLayers`;
  `FacePainter` is back to the pre-stats version (hair gradient + texture upload only). Kept from stats: levels, accounts,
  settings, the Customize screen and `GenerateAsync` / `Build(recipe, gen)` (the preview now also frees its shadow map).
  **Open:** the Customize jaw / chin / nose / ear sliders still edit `FaceParts` (the old SDF head), so they do nothing on
  the Toon head; they need to be pointed at `ToonHeadSettings`. Not compiled locally (no Unity here): run the Tests workflow.
- Online accounts (Unity Gaming Services). Packages `com.unity.services.authentication` 3.8.1 + `com.unity.services.cloudsave`
  3.4.2 (asmdef refs `Unity.Services.Core/Authentication/CloudSave`).
  - `Accounts/OnlineAccounts.cs`: `Create` = `SignUpWithUsernamePasswordAsync`, `SignIn` = `SignInWithUsernamePasswordAsync`
    then Cloud Save player key `profile` (the `AccountRecord` as JSON, no password data) → `AccountStore.AttachOnline`.
    `SignOut` = `AuthenticationService.SignOut(clearCredentials)` + store sign-out. Every store change (match, GrantXp,
    SetStats) goes to `AccountStore.Upload` → latest-wins upload loop, retried every 30 s while offline;
    `MarkUploaded` clears `onlinePending`. Errors map to `AccountError` (Offline, NotSetUp, NameTaken, WrongPassword,
    PasswordWeak, Busy, Failed). Skipped in batch mode (dedicated server).
  - Stay signed in: `accounts.json` caches the online profile (`onlineCache`, `onlinePending`); at launch it shows at
    once and `Resume` restores the session from Unity's cached token (`SignInAnonymouslyAsync` only when
    `SessionTokenExists`, so guests never get anonymous accounts), then pulls the cloud copy (another device's progress)
    unless this device has unsent progress, which is pushed instead. Invalid / revoked session → signed out.
  - Device accounts from before stay readable: one still signed in shows the form with its name filled in; creating an
    online account with that name (or any device account whose old password matches) moves its XP / stats / stat
    points online and removes the device copy. Online passwords follow Unity's rule (8–30, upper + lower + digit +
    symbol: `AccountStore.IsStrongPassword`); names keep the 3–16 `[A-Za-z0-9_]` rule.
  - **Owner setup (once):** Edit → Project Settings → Services → link to a Unity Cloud project (writes `cloudProjectId`
    into ProjectSettings; commit it so CI builds have it), then Unity Cloud dashboard → Authentication → Identity
    providers → add Username & Password. Without a linked project the dialog says "Online accounts aren't set up".
  - Tests: `AccountTests` +4 (password rule, upload + offline cache, MarkUploaded ordering, device → online move).
    **Limit:** the client still writes its own profile (Cloud Save player data), so XP / level are the client's word;
    making them cheat-proof needs Cloud Code (server-side `Record`) or the dedicated server reporting results.
- One customizable hero + working Customize screen (closes the "Open" item of the Toon Head merge).
  - `CharacterPresets`: the four designs (Kaien / Seiran / Gorran / Veyl) are gone; `Hero()` is the one base fighter
    (the old Kaien body/outfit, base Toon Head, Drawn eye). `ForPalette(i)` = `Hero()` with the player slot's jacket
    colour; `Count` → `PaletteCount` (player slots, not characters). The old designs live on only as test fixtures
    (`Tests/EditMode/TestRecipes.cs`) to keep generator coverage of other hair / outfits / gear.
  - `PlayerAppearance` / `FaceCustomization` (PlayerPrefs key `profile.face.v4`, older saves ignored): `eyeStyle` (any of
    the four `ToonEyeStyle`s, not tied to a character) + `FaceSliders` = the 22 `ToonHeadSettings` sliders, each -1..1
    around the base head (`PlayerAppearance.Sliders` holds labels + ranges; `FaceSliders[i]` indexes them). `Apply`
    writes them into a clone of `recipe.toonHead`, so the sliders now reshape the real head. The recipe's old
    `FaceParts` fields (jaw/chin/nose/ear presets) are no longer touched by the player.
  - Customize screen (`MainMenuUI`): EYES row (Drawn / Tall / Wide / Hand-made, chosen one stays lit), HEAD & FACE
    sliders in three columns of 8, Reset / Done; panel 1040 wide, the close-up puts the head further left and dragging to
    turn only starts left of 42 % of the screen.
  - Tests: `ToonHeadTests` +4 (sliders and eye reach the toon head, every eye on any palette, JSON round trip + sanitize,
    all sliders at -1 / +1 give valid characters). Written without a local Unity: run the Tests workflow.
- Customize screen redesign (bench `docs/bench/customize-ui.html`, owner picked the serious "Bevel" style).
  - Moved to `MainMenuUI.Customize.cs`. Panel 880 wide, square corners + accent strip; five icon tabs (Eyes, Head,
    Jaw & Chin, Nose & Mouth, Ears & Neck; dot = something changed); Eyes tab has style tiles showing the real painted
    eyes (`ToonFacePainter.Paint` cropped once per style on first open); slider rows with − / + buttons, centred fill,
    bar handle, low/high labels, value tag and per-row reset; Random (top right), Reset all, Done.
  - Buttons are 9-sliced boxes with the top-left and bottom-right corners cut: `MenuUi.BevelFill / BevelEdge /
    BevelTop` (top edge lit); new line icons `MenuUi.IconKind.Eye … Minus`.
  - Keys: Z / C or LB / RB tabs, R / Y random, Backspace / X reset all, Enter (off a button) / Start done, Esc / B
    done; key hints follow the last device and hide on touch. Q / E still turn the fighter.
  - `-menuCapture` adds `Customize_Jaw` (Dusk, Jaw & Chin tab); `ShowCustomize(face, tab)`.
  - Verified: headless compile clean. Not run here (owner tests by hand): tests, build, screenshots, feel.
- Customize: panel removed (owner's sketch). Tabs float in a top-left bar (Z / C hints, "Drag your fighter" hint
  under them), Random sits in the top-right corner, and style tiles / sliders / Reset all / Done float in a frameless
  column on the right whose content edge lines up with Random. Frameless text has sky-coloured drop shadows
  (`Shade`), the slider track and low/high labels are a bit brighter. No CUSTOMIZE title any more.
  - Verified: headless compile clean. Not run here (owner tests by hand).
- Hair Bench styles in the game (owner: "ship hair 1 and 2", https://claude.ai/artifact/GEvJjo9jguhqtMwN4sXUxy).
  - `Characters/ToonHair.cs`: port of the bench's hair generator — big flat blades (cubic curve, 8 sides × 10 rings,
    tapering to a point, wide side out, roots inside the skull) + a base layer over the skull to the hairline that
    carries on under the back of the head (from the head mesh's own rows, cut straight across behind the neck).
    `HairStyle.Light` = the owner's Blockbench hair (`ToonHairLightModel.cs`, generated from the bench's `LIGHT_HAIR`:
    the right-half spikes mirrored, each moved rigidly onto this skull) + fill blades top/front/sides + spiky back,
    green-black; `HairStyle.Messy` = Messy layers (dome, bangs to the eyes, locks over the ears to the jaw, jagged nape),
    blue-black, and the head is built without ears. The bench head has eyes at 0.5 (game: ~0.38), so bench heights go
    through `Fit`: front = mouth / eyes / brows / crown landmarks, sides + back = nape / ear / crown, blended by angle.
    Not ported: the bench's front-view morph and its hair shader (zig-zag highlight band); the hair uses the usual
    Hair slot (toon lit, gradient texture with root = tip colour, outline).
  - Builder: `Hair()` → `ToonHairMesh` for these styles (rigid on Head, `HeadToModel`); `Head()` skips the ear
    triangles when `ToonHair.HidesEars`.
  - Player pick: `FaceCustomization.hair` (`PlayerHair` Light / Messy, default Light; travels with the face JSON),
    `PlayerAppearance.Apply` sets `hairStyle` + colours. `Hero()` defaults to Light. Customize: sixth tab HAIR
    (new `IconKind.Hair`) with two style tiles. Old spiky styles stay for the test recipes.
  - Hair colour: `FaceCustomization.hairColor` indexes `PlayerAppearance.HairColors` (10 swatches, 0 = moss black of
    Light, 1 = ink blue of Messy); any colour on any style, sets `hairColor` and `hairTipColor`. COLOUR row on the HAIR tab.
  - Hair tile portraits: `Menu/HairPreview.cs` draws the player's head (painted face, ears hidden for Messy) wearing each
    style on the CPU: 3/4 view, 2x supersampled depth-buffer raster, two-band toon + shine, ink where depth jumps.
    Redrawn only on the Hair tab when eyes / sliders / colour change (picking a style alone doesn't redraw).
  - Tests: `ToonHairTests` (both styles → valid mesh, crown faces out, choice applies / round-trips / sanitizes).
- Base mesh body (owner's pick from the Body Bench, https://claude.ai/artifact/8wYh2n1SzmuJDm45Wbtxoa: "It looks perfect").
  The hero's body is now the owner's anime base mesh (used with its author's permission), rigged to the same 42-bone
  `CharacterBone` skeleton, in trunks. Clothes are next; until then fighters wear only the trunks.
  - Bake: `tools/bake_base_body.py "character base.fbx" Assets/_Project/Resources/Bodies/BaseBody.bytes` (numpy; reads the
    binary FBX itself). Scales the mesh to chin 1.83 m / feet 0, faces +Z, removes its head with a slanted cut under the
    jaw (1.80 m front, 1.84 m back, inside the Toon Head's neck), measured joints for every bone (fingers + thumb included),
    skin weights = nearest bone segment within body regions (arm / leg / torso / hand: fingers by position across the
    hand, thumb at the front) then 14 rounds of mesh smoothing, top 4. Arms re-posed from the mesh's 14.6° to the rig's 40°
    A-pose (rotation about the shoulder joint, by weight). Trunks (6 mm out, 0.996–1.276 m) and waistband (9.5 mm out) are
    clipped copies of the body surface with interpolated weights. Output ~1.1 MB; the source FBX isn't in the repo.
    Waist fill (owner: the flanks dipped in "like bad nutrition"): before weighting, the torso sides between 1.22 and 1.47 m
    are pushed halfway towards a straight rib-to-hip line (50 % of the gap; 0.144 → 0.156 m half width at 1.37 m; the owner
    found a straight side too much, so a soft waist curve stays), weighted
    by |x|² so the middle of the front and back stays put.
  - Follow-ups after the owner's in-game check (menu pose, arms out by IK): (1) the lats bulged and the waist looked
    notched because torso skin below the armpit was weighted to the upper arm; now torso vertices may take the upper arm
    only above 1.56 m (shoulder cap) and arm weights on torso skin fade out from 1.60 to 1.50 m (moved to Chest /
    UpperChest). (2) "Use the neck from the model": the body keeps its own neck (cut 1.825 m front, 1.93 m back), its top
    turns 70 % with the Head bone from 1.79 to 1.86 m, and the Toon Head stops at a short collar (its first neck row,
    `ToonHead.MeshData.CollarTriangleCount`). `FitHeadNeckToBody` sizes that collar to the body's neck measured at
    `BaseBody.CollarY` (1.815 m; +3 %), times the player's neck-width slider; `FitNeck` (1.795 → 1.815 m) fits the
    neck's top just inside the collar either way.
  - Rig rework after the owner's screenshots (front: shoulders looked dropped with dark crease lines; a dark ring / hole
    under the jaw; side: a line over the shoulder; chest-side lines in the idle pose). Causes found by exporting the posed
    fighter from Unity (batch mode) and rendering it offline with the game's inverted-hull outline:
    (1) arm weights stepped from 1 to 0 within ~1 cm over the shoulder (14 smoothing rounds only reach 2-3 edges of this
    1 cm mesh) and the elbow blend was a 1 cm zig-zag, so joints folded into creases that the outline drew as lines;
    (2) the bake raised the arms 14.6° → 40° by plain linear skinning, which sank the shoulder tops (and the game's skinning
    back down sank them again); (3) the mesh's neck is a separate piece only a few mm into the shoulders, skinned apart
    from the body; (4) the collar was 3 % wider than the body's neck (front: a 2 mm gap showing the collar's dark inner
    hull) and the body's neck stopped 1.5 cm under the collar at the sides (a see-through gap).
    Now: weights by heat diffusion (bone heat: (L + M H) w = M H p, cotangent Laplacian, H = 1 / d² with d clamped to
    6-50 mm, p = nearest allowed bone / the hand rules), so every joint blends over about a limb's thickness; arm weight is
    pinned off the ribs / lats below the armpit (1.53 → 1.47 m) and off the trapezius next to the neck (|x| 0.12 → 0.07 m)
    with a ramped pin. The repose is inverse skinning: bind positions B = c + M⁻¹(g − c), M = (1 − w) I + w R_down, so
    the game's skinning lands exactly on the sculpt with the arms at 14.6° (rest pose 11°, menu ~30°). The mesh's head +
    neck piece is dropped and the body's neck opening (50-vertex loop, 1.79 m front / 1.81 m back) is extruded into a
    clean tube up to 2.03 m (24 rows, rounding into an ellipse over the first 3 cm), fully on the Head bone from just
    above the collar's bottom row (1.814 m front → 1.907 m back). In the builder the collar matches the body's neck
    (no +3 %), `FitNeck` puts the tube 3 % outside it (`NeckOverCollar`) and tapers it to 60 % from 1.2 cm above the
    head's neck top (`ToonHead.NeckTopHeight`, so a narrow jaw + wide neck can't push it out), and the collar's bottom
    row is tucked to 85 % (`CollarRimTuck`, `ToonHead.MeshData.CollarRimStart`), so both edges stay hidden.
    Checked offline (menu, idle, arms down / up, guard, punch, head turned ±40° / tilted, neck slider 0.75 / 1.35 with a
    narrow jaw): no neck gap or ring, no shoulder creases. Arms raised to horizontal still lift the trapezius a little
    (linear skinning; an automatic clavicle lift would be the next step).
  - `Characters/BaseBody.cs`: loads/parses `Resources/Bodies/BaseBody.bytes` ("LBB1": chin, neck z, trunks range, joints,
    body / trunks / band parts). `EnsureLoaded` runs on the main thread wherever `ToonEyeLayers.EnsureLoaded` does.
  - `CharacterRecipe.body` (`BodyModel.Procedural` = the old SDF body + outfits, still used by the test recipes;
    `BaseMesh` = this body; `Hero()` uses it), `trunksColor` (navy); the waistband takes `outfitPrimary` (player slot colour).
  - Builder (`ProceduralCharacterBuilder.BaseMesh.cs`): bones = baked joints; Head bone placed so the Toon Head's chin sits
    on the body's chin and its neck is centred on the body's neck. Sliders, 1 = as modelled: `bulk` scales every vertex
    away from its weighted bone segments, `muscle` the arms / legs / chest front, `shoulderWidth` slides the arm chains
    (and the chest edge) sideways by 0.22 m × (s − 1), `waist` scales the torso around 1.30 m. The top of the neck is
    squeezed into the Toon Head's neck ellipse (follows the head's neck-width slider). Hands() / SDF outfits are skipped.
  - Player sliders: `FaceSliders` 22–25 = body Build / Muscle / Shoulders / Waist (`HeadCount` = 22 head sliders), saved and
    synced with the face JSON. Customize: seventh tab BODY (`IconKind.Body`); on it the menu camera pulls back to the
    whole fighter (`MainMenuUI.BodyTabOpen`, `MainMenuScene._bodyView`).
  - Rig check (offline, Python LBS with the rig's rest pose): fists, bent elbows, a 70° knee lift and a spine twist deform
    cleanly. Known: thumbs sit a little high in the fist (the `SetFingerCurl` thumb angles were made for the old hand);
    trunks pinch at the hip crease on very high knees.
  - Tests: `ProceduralCharacterTests` +2 (body sliders at −1/0/1 give valid meshes, chin meets the head, arm sides; soles on
    feet / toes, hands on arm bones). Verified: headless compile clean only (owner tests by hand).
- Brow Bench in the game (2026-11-18): brows, new eyes and the moving face from `docs/bench/brow-bench.html` (commit 7511933),
  bench numbers kept as they are.
  - `ToonHead.cs`: `ToonEyeStyle` + `Sharp`, `Arch` (appended, saves keep their index); `ToonBrowStyle { Classic, Sharp, Peak, Block }`;
    `ToonExpression` (Neutral, Determined, Angry, Sad, Surprised, Happy, Joy); `ToonHeadSettings.browStyle / browSize /
    browAngle / browSpacing`; `ToonHeadShape.BrowY0` (brow line at brow height 0, where the measured brows are fitted).
  - `ToonFacePainter.cs`: Sharp and Arch `SketchEye` data; the measured Sharp / Peak / Block brow outlines, Sharp and Block
    levelled at rest (principal axis, `Level`), each resting its gap (0.12 / 0.34 / 0.06 eye widths) above the chosen eye's
    upper lid (`Poke`), Classic as before; nose side = the bench default (pointed ends near the nose). `Paint` = everything
    at rest (previews); `PaintLive` = the static layer only (no irises, no brows) + a `ToonFaceRig`.
  - Moving face: `ToonFaceRig` (eye mask 1024² RGBA: R = eye white minus lid lines, G = height in the white, B = white
    height; brow map RGHalf in the brow's bending frame: R = coverage, G = middle line), uploaded by the builder as
    `GeneratedCharacter.FaceEyeMask / FaceBrowMap` and written into the face material (`ApplyTo`). `ToonFace.shader` draws
    per pixel the iris (look offset, size, dark top / gradient, ring, shines) inside the mask, the lids (skin from the top and
    bottom by the lid amounts, with their edge lines), and the brows by inverting the player's transform and the
    expression's bend (pinch solved with 3 Newton steps) and sampling the brow map. The face texture is never repainted.
    The hand-made eye stays painted (only its brows move).
  - `ToonFaceAnimator` (added by `ProceduralCharacterBuilder.Build`): per-frame property block on the face material slot:
    look-at (`LookTarget` / `LookPoint`, else wander; per-eye direction with depth ≥ 0.4 head units, clamped to the travel
    ellipse, 55 ms smoothing, brows follow the gaze 0.005), blink (60 / 110 ms, every 2.5–5.5 s, 15 % double), expressions
    (`Play`, `PlayNext`; 0.28 s overshoot blend, 2.6 s then back to Neutral). Head units → head bone: `HeadUnitOrigin/Scale`.
    Per-style expression shapes are deferred (owner).
  - Player data: `FaceCustomization.browStyle`; `FaceSliders` 26–28 = brow size / angle / spacing (brow height stays 17);
    synced with the face JSON. Customize: new BROWS tab (`IconKind.Brow`) with four brow tiles (previews over the Sharp eye)
    and size / angle / height / spacing; the Eyes tab has six eye tiles and size / height / spacing. The menu fighter looks
    at the camera; tapping / clicking it in Customize plays the next expression.
  - Verified: headless compile clean only (owner tests by hand).
- Basic attack movesets (2026-11-18): the light combo now plays a full-body moveset from the Attack Bench
  (`docs/bench/attack-bench.html`, https://claude.ai/artifact/Btq5eM1mhUCJLQmYprZ2mB, version 3), made after the owner's
  reference clip (a straight-punch rush and a thrusting kick). Owner: "ship that as basic attack", and plan for several
  basic-attack movesets picked from an inventory later (not built yet).
  - `Characters/BasicMovesets.cs`: `AttackPose` (root offset / turn, hips, torso, head, fist targets + fist roll, foot targets
    + foot yaw / pitch; attack space, 2.3 m design metres), `AttackKey` (time, `KeyEase` Smooth / Snap / In), `AttackMove`
    (keys, striking limb, hit time, speed-line window, length, finisher flag, background window), `BasicMoveset` (guard +
    moves, `Move(comboIndex)` wraps), `BasicMovesets` (registry: `Get(id)`, `All`, `DefaultId = "rush"`). Only set today:
    **Rush** = left straight, right straight, left body blow, right power straight (finisher; the owner dropped the bench's
    thrust kick and its speed-line background), bench numbers otherwise unchanged.
    `AttackPoseSolver.Apply` = the bench's applyPose (torso turn over three spine bones, head kept on the target ≤ 55°,
    hinge IK for arms / legs, fist roll split over forearm + hand, planted feet flat / kicking foot square to the shin).
    `KeepOutOfTorso`: every fist target is pushed out of an elliptic cylinder round the posed spine (measured torso + room
    for the fist), so no pose or blend sinks a fist into the body (owner: "sometimes the fist goes into the body").
  - `CharacterRig`: `ModelPosition` (posed joint position), `BindLocal`, `BindPalm`, `SolveTwoBoneHinged` (IK from the posed
    shoulder / hip, both bones on one hinge axis so elbows and knees never wring; the old `SolveTwoBone` is kept for the
    other actions).
  - `PlayerProceduralAnimator`: `Moveset` / `SetMoveset(id)` (default Rush; this is where an equipped set will plug in,
    e.g. from the player's loadout, and it must be set on every client, like the appearance). `PlayAttack(Light, i)` plays
    move i of the set (60 ms cross-fade from the previous hit); guard held 0.35 s after the combo, then relax 0.3 s;
    blocking / charging / down cut it short. Blended per bone over the base pose; legs keep the run / flight cycle in
    proportion to speed. Root offset / turn go on Graphics/Model. The guard fades in / out in POSE space (turns scaled, fists
    from the base pose's own wrists), never by slerping arm rotations, which swept fists through the body. Heavy, blast, beam, surge still use the old poses.
  - Effects (`VFX/AttackFx.cs`, shader `Resources/Shaders/FxUnlit.shader`): `LimbSpeedLines` (ink lines + pale limb copy on
    the striking forearm / shin, Graphics space, samples every 1/120 s of animation time, frozen with the pose in hit-stop),
    `AttackFx.SpawnSpark` (yellow spark billboard, replaces the sphere flash for unblocked melee hits in `CombatFx`),
    `SpeedLineBackdrop` (finisher, local player only: camera-facing sheet of streaming lines 22 m ahead, depth-tested so the
    fighters draw in front; removed again at the owner's request). Hit-stop and camera shake are the existing `CombatFx` ones. No sound yet.
  - Not done (owner, later): the inventory / equipping UI and syncing the chosen set; heavy attack rework.
  - Verified: headless compile only (owner tests by hand).
- Walk / run + shoulders (2026-11-18): walking is the default, holding Run (Shift) runs; the run copies the owner's reference
  clip (an anime sprint), the walk goes with it. Built on the Locomotion Bench (`docs/bench/locomotion-bench.html`,
  https://claude.ai/artifact/LxGr1pGWyvjHQ75MTpnr5S); the owner asked for several running styles later.
  - The clip (5 s screen recording, 24 fps anime on ones): a step every 0.17 s (6 steps/s), body leant ~50° and low, the back
    leg thrown up straight level with the hips, one fist tucked under the chin, the other arm thrown straight back with the
    hand open, gritted teeth. In the drawings a foot stays down ~90 % of the step (the background slides), which would skate
    at game speed, so the run keeps the poses and the rhythm but a foot is down 45 % of the step and the rest is a short leap.
  - Rules: `CombatConstants.WalkSpeed` 2.2 / `RunSpeed` 8 (old 8 run / 13 sprint gone: `GameConfig.walkSpeed` replaces
    `sprintSpeed`); `PlayerMotor`: `IsSprinting` = running, speed = run when `ReplicateData.Sprint` else walk.
    `PlayerInputReader.Run`: Sprint held (Shift), or a gamepad click of the Sprint button latches until the stick is let go,
    or `TouchInputState.Move` pushed past 0.9 (touch stick at its edge; also makes `-autoattack` run). Touch button "RUN",
    Controls row "Run (hold)", stats screen "Walk · Run".
  - `Characters/LocomotionStyles.cs`: `GaitCycle` (speed, step length, stance in steps, touchdown z, keys for the right
    foot's step; the left step = `AttackPose.Mirrored()`; Catmull-Rom through the keys via `AttackPose.Combine`; the planted
    foot is laid on the ground exactly: z = touch − step × steps since touchdown; other speeds scale the stride by
    √(v / speed), cadence takes the rest, so feet never skate), `LocomotionStyle` (Walk + Run), `LocomotionStyles` registry
    (`Get(id)`, `All`, `DefaultId = "shonen"`): **Shonen Sprint** only. Adding a style = an entry in `All` (make it on the bench).
  - `AttackPose`: `OpenL/OpenR` (0 fist, 1 open hand; solver curls 1 − open), `Combine` (weighted sum of four poses),
    `Mirrored()`. Solver: planted feet up on their toes keep the toes flat.
  - `PlayerProceduralAnimator`: `Locomotion` / `SetLocomotionStyle(id)` (set on every client when styles become a choice).
    `UpdateLocomotion` (from the smoothed Graphics movement, same on every client): gait weight by speed, walk ↔ run by speed,
    step phase advances with distance covered, direction of travel vs facing (lock-on strafing turned the steps, backing off
    played the cycle backwards; replaced by "Locked-on locomotion" below), stride holds in the air (> 0.12 s off the ground) and during a dash; flying / stunned / down =
    no steps. `PoseLocomotion` lays the gait over the rest (+ flight) pose in pose space (first quarter of the blend per bone
    from the rest pose). `ApplyMove` now blends attacks in pose space from that base pose (turns, wrists, feet), so a punch
    while walking or running keeps the legs going. The whole-model lean and step bob are gone for rigged fighters on the
    ground (the gait has its own). Running holds the face's Determined expression.
  - Shoulders (owner: "weird looking on the shoulders and on the basic attack"): the bake had the top of the shoulder
    (trapezius slope, cap over the joint) 60-95 % on the upper arm and the collarbone never moved, so a raised arm swung that
    skin backwards round the joint: the cap caved in, the arm looked like it came out of the chest. `tools/shoulder_weights.py`
    (applied to `BaseBody.bytes`; `bake_base_body.py` now calls it too) moves the upper arm's weight there to the collarbone by
    distance along the arm (all collarbone above −0.13 m, all arm past +0.05 m, the cap keeps 25 %), and re-solves the bind
    positions with the bake's inverse skinning so the arms-down sculpt is unchanged (checked: error 3e-16). `CharacterRig.FollowArm`
    turns the collarbone part of the way with the arm (25 % of the rise above the A-pose, ≤ 25° up; ≤ 14° forward on a real
    reach, ≤ 8° back), called by the solver before each arm's IK; arms at or below the A-pose leave it alone. Seen on the bench
    (old/new toggle): punches come out of a round shoulder, idle shoulders sit square instead of dropping, the guard lifts the
    shoulders a little like a boxer's, the run's arm thrown back no longer kinks at the shoulder. The old SolveTwoBone users
    (block, charge, heavy, menu) get the new weights but no collarbone motion.
  - Verified: headless compile only (owner tests by hand). Not seen in a rendered match: the gait at network-smoothed speeds,
    strafing / backwards steps, the shoulders with the Toon Head and outline shader.
- Limb fixes + player body in Blender (2026-11-19; owner: "limbs sometimes twist ... and go inside other parts of the body").
  Measured on the Locomotion Bench (every walk / run phase, punches standing / walking / running: knee direction vs the leg's
  front, elbow / forearm / wrist inside the torso, leg vs leg, forearm vs thigh, elbow jumps between frames): 82 bad frames,
  all in the run. Now 0.
  - Knees: `AttackPoseSolver.KneePole` = the front of the leg (cross(hip→foot, foot-yawed right)) wherever the foot is. The old
    pole (in front of and above the foot) sat above the hip when the run threw the foot up behind, so for ~25 % of every
    step the knee bent backwards.
  - Elbows: `ElbowPole` keeps the old aim (down, out, a little back in the chest frame) but swings the elbow out to the side
    until it clears the torso (`InsideTorso`, the KeepOutOfTorso cylinder + 5 cm). The run's fist under the chin had sunk its
    elbow into the chest and flipped it ~58° once a step.
  - Block / charge / heavy / blast / beam / surge used the plain `SolveTwoBone` from the bind shoulder (missed targets once
    the body leant, forearm roll from shortest-arc aiming): now `AttackPoseSolver.ArmTo` / `LegTo` (keep out of torso,
    collarbone follows, hinge IK from the posed shoulder, the poles above). Block = a cross block in front of the face, left
    forearm in front (before: chest height, forearms 2 cm apart, each fist in the other arm). `MenuFighter` still uses
    `SolveTwoBone` (owner-approved menu pose, unchanged).
  - Body deformation checked on the bench at the extremes (run knee folded ~130°, push-off hip, block elbows): only a small
    natural pinch behind the folded knee; no weight changes needed.
  - Follow-up (owner: "hand while punching goes back into the shoulder, shoulders when walking look stiff and twist like
    rubber"), measured on the bench with the real skinned mesh (hand vertices vs torso / collarbone / upper-arm vertices,
    behind their normals) and the upper arm's roll about its own axis:
    - Guard fist sank up to 5 cm into the front of its own shoulder in 76 punch frames → 4 frames, ≤ 1.7 cm (skin contact).
      `AttackPoseSolver.FistCentre` (7 cm past the wrist in the hand frame, measured) + `FistClearance` (shoulder-girdle
      ellipsoid round the posed shoulders + the torso cylinder, fist radius 6.5 cm, out through the front so a guard stays in
      front of the chest); `SolveArm` re-solves up to three times. Used by `Apply` and `ArmTo`.
    - Walking arms rolled −97° … −27° about themselves each step (rest 7°): `ElbowPole` now carries the rest stance's elbow
      aim along with the swing (`CharacterRig.RestArm`), blending to the chest-frame aim for raises of 70°-120°+. Walk roll
      now −2° … 10°, run 32° … 54°.
    - `FollowArm` forward / back now follows the arm's swing from rest (clamp((z − 0.14) × 17, −8°, 14°)), so walking arms
      roll the shoulders a little instead of leaving them fixed.
    - Knee / elbow / leg checks above still 0 bad frames.
  - Elbows (owner: "the elbow bend looks too rubbery ... flattens when it gets bent"): the heat weights blended upper arm →
    forearm over ±8 cm of a ~9 cm thick arm on every side, so a bent elbow became a long soft U. `tools/joint_weights.py`
    (applied to `BaseBody.bytes`) re-splits the two bones by distance along the limb and round it: ±1.2 cm at the back (the
    point rides with the forearm, centre −0.8 cm) widening to ±4.5 cm on the inside of the bend (no pinch). Only the split
    changes (sum kept, so the bind shape is untouched). `--knees` does the same for knees (not applied; ask the owner).
  - `tools/basebody_blender.py`: `import` → `ArtSource/Player/player.blend` (body + trunks + band, the game's 42 bones as
    "PlayerRig", weights as vertex groups, game coordinates with a display turn), `export` writes edited shapes / weights back
    into `BaseBody.bytes` (same vertex layout), `check` round-trips (positions exact, weights within 6e-8).
  - Verified: headless compile only (owner tests by hand).
- Charge aura + aura colour (2026-11-19; owner: the classic anime flame aura from a reference clip, "1:1", lightning left out;
  players pick their aura colour).
  - `Resources/VFX/AnimeAura.shader` (bench `docs/bench/aura-bench.html`, same code in GLSL; keep the two in step).
    History 2026-11-21: the spiky egg was "not dynamic enough"; a wide radial fan was "uneven, too wide"; a body-hugging
    teardrop was then replaced by "copy this one 1:1" (owner's green-screen reference of the classic tiered power-up
    aura). Now the outline IS that reference, traced from the keyed image (`TIP` / `NOTCH`: right half in aura-height
    units, the 6 traced tiers × (tip, notch) at 1..6, index 0 = the bottom corner, 7 = the spire; the peak (0, 1) on the
    axis; signed distance via iq's sdPolygon; overlay IoU check against the reference's silhouette: within a few px).
    **Owner approved the traced outline in game (2026-11-21, acb5c04): "Looks great".** Keep it; tune motion, not shape.
    Rising tiers (2026-11-21, owner, from a gif of the classic power-up aura: "the bottom spikes should rise up and become
    the middle spikes and the middle becomes the top", lightning ignored). Measured from the gif (9 frames × 100 ms): only
    4 distinct aura drawings cycle (A B C C D A B C D), ~0.45 s a cycle, and each drawing lifts every spike ~¼ of the way
    to the one above, so the pattern repeats every cycle. Shader: a conveyor of 7 tiers a side (33-vertex polygon);
    drawing `dn = floor(t / DRAWING)` (0.1125 s), phase `ph = frac(dn / 4)`; tier j sits at lerp(tier j, tier j+1, ph),
    so tier 0 grows out of the bottom corner and tier 6 melts into the spire, and at ph = 0 the outline is exactly the
    traced one. Each tier keeps its own reach (0.9-1.1, hashed from its birth cycle `cyc - j`) all the way up (this
    replaced the per-tip lick / pump); growing and melting tiers get reach and boil × their size. The boil (±0.007),
    the peak flicker (±3 %) and the sway run on the same drawing clock (~9/s, the boil was 12/s), so every drawing
    changes the whole outline at once like hand-drawn frames. `dn` wraps at 1024 (a multiple of 4) so the hashes keep
    float precision; `max(dot(e, e), 1e-8)` keeps the coincident vertices of a tier not grown yet harmless. Checked
    offline: 12 000 drawings × sway extremes, no self-crossing polygon. Not yet seen by the owner in game.
    Aura height `hgt` 0.865-0.996 by power (× 0.6-1 with `_Fade`) so the see-through arch (`Hollow`: half-width
    0.173·(1-(y/0.7)²)^0.65, top at 0.70 hgt) tops out just over the head (0.62). Band: opaque-ish (a 0.78) with
    vertical streaks flowing up and a brighter rim; hollow: faint tint + flame flicks rising (`Flicks`). Premultiplied
    (HDR rgb for Bloom). `_Front = 1` draws only the flicks (over the fighter).
  - `VFX.AnimeAura`: two camera-facing (about the vertical) quads at the feet, flame 0.18 h behind the fighter, flicks
    0.16 h in front; the quad spans aura space x ±0.55, y -0.04..1.21 (`SpanX`/`SpanY`, fighter = 0.62); flares up when it appears, shrinks away when it stops; per-fighter
    time offset. `PlayerAura` uses it (charging: size 0.85, Power Surge: 1) in the rig's aura colour; the old capsule shell
    is gone from the game (the menu keeps its soft shell outside the Body tab).
  - Aura colour: `FaceCustomization.auraColor` → `PlayerAppearance.AuraColors` (Gold, Flame, Crimson, Rose, Violet, Blue,
    Sky, Emerald, Lime, White; 0 = gold, also for older saves) → `recipe.auraColor` (× 1.8 HDR). Synced with the face JSON
    (`PlayerIdentity.Face`), so everyone sees each player's colour. Customize → Body: AURA swatches under the body sliders;
    the menu fighter shows the flame aura while the Body tab is open and recolours it without rebuilding the hero.
  - Verified: headless compile only (owner tests by hand). Rising tiers: headless compile, the AnimeAura pass compiled in
    batchmode (Direct3D11, 0 messages) and the bench's GLSL links; not yet seen in game.
  - **3D aura (2026-11-22; owner: "the shape is good but it looks too flat", and a leaning fighter left the aura behind).** This
    replaces the two camera-facing quads above; `TIP` / `NOTCH`, the rise and its timing are unchanged.
    - Modelled in Blender: `tools/aura_blender.py` (`poses`, `build`, `check`, `export`) → `ArtSource/Aura/aura.blend` →
      `Resources/VFX/AuraFlame.bytes` + the data embedded in `docs/bench/aura-bench.html`. Eight drawings `Aura.d0..7` (same topology, keyed on the
      timeline at 80 fps = 9 frames each): 8 rings on a conveyor × 7 blades whose (radius, height) profile is that tier's
      root → tip → notch, over an inner skin of wider tongues, a 3-blade spire and rising flicks. Edit a drawing's vertices by
      hand and run `export`, or change the numbers and run `build` (which overwrites hand edits). `check` compares the
      silhouette with the traced outline from 18 yaws on 2 drawings (IoU: mean 0.90, worst 0.89).
    - `VFX.AnimeAura` swaps the drawing's mesh and draws it twice with `Graphics.RenderMesh` (no GameObjects, so the model's
      dash stretch and tilt can't shear it): the far half of the ring, then the near half (queue +1). The vertex shader
      picks the half per blade (`az` against the camera) and collapses the others, so blending is right from every side.
    - Follows the body: `Body` (the `CharacterRig`) gives feet, hips and head top; a parabola through them bends the flame
      **sideways only** (it keeps rising), each point with a little lag. Above the head the slope fades out and only the tip
      drags behind a moving fighter (0.05 s of speed, 0.55 m at most; a jump over 4 m in one frame is a flash step and snaps).
      In the keyed poses the head top is 0.50 m forward (charge) and 0.37 m back (surge) of the feet's axis.
    - Look: bright rim only where the flame turns away at its outline (inner blades stay calm, so it keeps the outline's
      bold read), the far side is a darker wall, the near side clears the see-through arch (measured where the view ray
      crosses the fighter's plane; its edge is ragged per blade). No MSAA in the project: blade edges are antialiased in the
      shader from the `edge` attribute.
    - Smooth rise + upright charge (2026-11-22, owner: the stepped motion "doesn't look smooth", and no forward bend while
      charging). The rise speed is unchanged, but each mesh now also holds the next key (`Aura.d8` closes the loop: d0 with
      every ring two places on) and the vertex shader blends them (`_Morph`); rings that aren't alive collapse to one point so
      they can't streak across. `AnimeAura.Lean` scales the spine bend; `PlayerAura` sets 0 while charging, 1 otherwise.
    - Verified: headless compile, the AnimeAura pass compiled in batchmode (Direct3D11, 0 messages), and the bench (same shader
      in GLSL) on the real charge / surge poses from every side and from the game's camera. In those poses the head was
      58-67 % inside the arch in the worst (side) view before and is 100 % inside from every yaw now. Not played in Unity yet.
- Power level + aura reserve (2026-11-19; owner: battles start at 10 % strength with a full aura reserve that never
  recovers, charge up to 100 %, high strength and energy attacks exhaust it, then strength and defence dip): rules under
  "Gameplay rules". `Core/AuraReserve` (pure, `Tests/EditMode/AuraReserveTests`), `PlayerStats` SyncVars `Power`, `Aura`,
  `Exhaustion` (server ticks with the motor's Charge input, reset on respawn / `ServerRestore`), damage in
  `ServerApplyHit` × attacker strength × own exhaustion; `PlayerCombat.CanAfford` / server checks need energy and aura.
  - Verified: headless compile only (owner tests by hand; the new EditMode tests were not run).
- Battle HUD (2026-11-19; owner approved `docs/bench/hud-bench.html`: "the ui looks perfect ... ship it"; an opponent's
  power level is NOT shown, you shouldn't be able to read their ceiling; a way to "feel" how strong they are is for later).
  - `UI/HudShapes.cs`: `SlantShape` (parallelogram span of a rect, 20 deg lean, gradient, ticks, grow for outlines, mirror),
    `RingShape` (ring / disc / arc / radial notches), `ChevronShape`. `UI/HudBar.cs`: shadow, white edge, dark back, damage
    trail (held 0.5 s white, then drains red), gradient fill + gloss band, ticks; `HudBar.Label` (bold italic + drop shadow).
  - `GameHud`: power gauge top-left (strength ring in the aura colour, 10 % start notch, glow + rising chevrons while
    charging, FULL POWER / AURA SPENT / EXHAUSTED, outer Surge countdown ring), name + Lv, HP (ticks every 10 %, pulses
    below 30 %), guard strip (GUARD BREAK), energy (spend trail), aura reserve fuse with an ember and the burn rate, Surge
    timer. Target: mirrored bar top-right (name, Lv, HP, guard). Name plates use the slanted bar. Scoreboard moved under
    the target (top-right, y -150).
  - Verified: headless compile only (owner tests by hand).
- Sparring dummy + hit reactions where the hit lands (2026-11-19; owner: "hook up training ai so it fights back ... i want
  the reactions to match where the fist/attack are being hit").
  - `PlayerCombat`: the server half of every attack is a public `Server*` method (`ServerLight/Heavy/Blast/BeamCharge/
    BeamFire/Surge`; the `[ServerRpc]` Cmds just call them), so a server-driven fighter attacks through the same rules.
    Melee hits report the spot on the victim nearest the striking limb at the move's impact frame (`StrikePoint`: the
    attacker's moveset sampled at `AttackMove.Hit`, limb + root offset, scaled by the capsule height); heavy = its swing's
    impact key (the face since 2026-11-22). Default "Rush": straights land at chest height (1.55 of 2.3), the body blow at the gut (1.2).
  - `TrainingDummy` modes Spar (default) / Stand / Block (pause menu cycles them). Spar: closes in (runs when far, weaves),
    2-4 hit combos 0.32 s apart (30 % end in a heavy) with 0.7-1.5 s gaps, guards (30 %) or backs off (15 %) after taking a
    hit, energy blasts from 5-20 m, powers up with Charge when 7+ m away (to ~70 %, sometimes full; keeps 25 % aura; the
    player rushing within 4 m breaks it off), 0.18-0.35 s reaction time. Heals only when the player is 10+ m away; leash
    16 m.
  - `PlayerProceduralAnimator.PlayHitReaction(point, push, strength, big)` (from `CombatFx.OnHit`, every hit kind): on
    top of the finished pose, snaps in over 0.05 s and eases out (0.38 s, 0.62 s big). By the struck height on the victim
    rig: head (> 80 %) head/neck snap away; chest (60-80 %) spine bends + twists away about cross(joint → point, push),
    head lags; gut (40-60 %) folds over the fist (chest / upper chest forward), hips knocked back, knees give; legs buckle
    the struck knee, hips drop, lean over. Blocked 0.3, light 1, blast 1.2, finisher / heavy 1.6, beam 1.8; big hits flash
    a Surprised face. `RotateSubtree` keeps the rig's cached model rotations right.
  - Verified: headless compile only (owner tests by hand).
  - Head shots (2026-11-20; owner: "have some of those hits aim for the head too"): Rush's left straight and right power straight aim at the face (fist target 1.95 of 2.3, torso pitch 15 / 18 -> 8 / 10 so the reach stays the same; the arm angles ~20 deg up because the anime head sits high). Combo zones: head, chest, gut, head. Attack Bench jab updated to match (it has no power straight; the game replaced its kick finisher).
- Bruises + swollen eye (2026-11-20; owner: "add bruising when hit and at low hp ... close one of the eyes when heavily
  injured"). `VFX/InjuryVisuals` (clients, from `OnHitFeedback` + synced health):
  - Clean hits (not blocked) leave a bruise where they landed: the reported point → nearest bone segment → bind pose
    (identity bind rotations; pulled 25 % towards the bone, the point sits on the hit capsule). Up to 8 per fighter, hits
    within 8 cm darken the same one (+70 % of the hit), the weakest is replaced. Light 0.35, blast 0.4, big 0.6.
  - Fighter meshes carry the bind pose in UV2 (`ProceduralCharacterBuilder.Upload`); `LightMMORPG/ToonLit` reads
    `_Bruises[8]` (xyz bind spot, w strength) + `_BruiseParams` (count, radius 8.5 cm × height / 2.3, strength boost) from a
    MaterialPropertyBlock on the skin slots only (`CharacterRig.Body / SkinSlots / FaceSlot`): mottled red-purple tint.
  - Head hits (above 80 % of the height) bruise the face instead. `LightMMORPG/ToonFace` `_Injury` (face bruises, swollen
    eye, which eye): purple swelling round one eye (the same eye on every client, from the object id), a bruise on the
    other cheek; lids are tinted too.
  - Low health: below 60 % every bruise darkens (× 1 + low) and the face bruises come up; under 30 % health that eye
    swells shut (fully at 15 %, a slit left; the upper lid ignores expressions and blinks); shut while knocked out.
    Back to full health (respawn, dummy refill) clears it all.
  - Verified: headless compile only (owner tests by hand).
  - Dev screenshots: player `-injuryCapture <dir>` renders the menu fighter's face and body at 85 / 50 / 20 / 8 % health with preset bruises (`InjuryVisuals.ApplyPreview`) and quits.
  - Restyled to the owner's anime reference art (2026-11-20: "I like this style better do 1:1"): damage = clusters of short
    parallel dark-red scratch strokes (`Hatch`, slanting down-across, tapered, staggered; 3, or 5 when strong, plus a
    smaller satellite cluster) over a faint brownish-purple smudge. Body strokes lie in the skin's tangent plane at the
    bruise (`_BruiseN` = outward direction in the bind pose + a seed, from the hit point's offset to the nearest bone;
    only on that side of the limb). Face: strokes + smudge on both cheeks, then the brow above the shut eye / the other
    cheekbone, then a scratch over the nose bridge as the fighter gets more hurt (`_Injury.x`). The hurt eye shuts from
    30 % health (fully at 20 %) as a straight horizontal line at the iris height (owner: "make the eye a horizontal line"):
    the painted outline / lashes round it are hidden (eye mask dilated 0.024 uv), the white becomes skin.
  - More damage, cuts and variety (2026-11-20; owner: "the more damage, the more scratches ... blood lines on the face ...
    not always the same"): up to 16 body marks (`InjuryVisuals.MaxBruises`), strokes per mark 3 / 5 / 7 as hits stack on
    it, up to 3 satellite clusters round a well-beaten spot; low health scatters scratches all over the skin
    (`_BruiseScatter`: bind-pose cells, a new set each battle). Fighter meshes carry bind normals in UV3 so strokes lie in
    the skin's tangent plane everywhere. Head hits put marks where they struck the face (`_FaceMarks[6]`, head units via
    `ToonFaceAnimator.ToHeadUnits`): scratches, then a cut with a blood trickle once the spot has taken a few. Low-health
    face: cheeks, brow, nose bridge, then cuts bleeding down the face (over the shut eye: the lids carry the blood too).
    The face layout is jittered by a per-battle seed (`_Injury.w`), body marks by per-hit seeds. Note: `line` is reserved
    in HLSL (it broke the face shader once).
  - Verified: Windows build + `-injuryCapture` screenshots at 85 / 50 / 20 / 8 % health (preset hits, menu fighter).
- Skin tone (2026-11-20; owner: "give the players the option to change skin color"): `FaceCustomization.skinTone` -> `PlayerAppearance.SkinTones` (Peach = the default hero, also older saves; Porcelain, Rosy, Golden, Tan, Olive, Bronze, Brown, Deep, Ebony) -> `recipe.skinTone` (body skin slot + painted face), synced with the face JSON. Customize: a ninth tab `Skin` (drop icon, `MenuUi.IconKind.Skin`), two rows of named swatches, the camera pulls back to the whole fighter (`WholeFighterView`); Random picks one too. `-menuCapture` adds `Customize_Skin`. Verified: Windows build + PC / iPhone captures.
- Faster iOS builds (2026-11-20; owner: "update the ipa without waiting so long"): `build-ios.yml` was ~17 min (disk cleanup 2-3 min, Unity export ~5 min, xcodebuild 7m50s). Now: IL2CPP code generation "faster (smaller) builds" for iPhone (`il2cppCodeGeneration: iPhone: 1`); ccache on the macOS job, including IL2CPP's own C++ build (its script phase gets a toolchain mirror whose clang / clang++ go through ccache, via `IL2CPP_CCACHE_TOOLCHAIN` patched into the exported pbxproj); `xcodebuild build` (not archive), no dSYM / index store; no disk cleanup (runner has ~88 GB free). Measured: warm ccache 538 / 592 hits, xcodebuild 43 s, macOS job 1m45s; whole run ~8 min expected without the cleanup (10m53s with it). The first build after a big code change is slower (fewer hits). In-game updates (HybridCLR) are on hold: HybridCLR v9 dropped Unity 6000.5 (non-LTS).
- Eyes from the side (2026-11-21; owner: "the eyes look flat and crooked from the side"): the eyes are painted by a front planar projection onto the round face, so in profile the inner half was squeezed onto the profile line and the eye leaned forward with the forehead. `ToonHead.Surface` now applies `EyeSocket` (front only, depth only, so the front view and the painted face are unchanged): around each eye it subtracts the forehead's lean measured down the eye centre (`BaseFrontZ(EyeX, y) - ToonHeadShape.EyeZ`; below the eye centre the negative lean is soft-capped with tanh so the cheek never comes forward) plus `EyeSetBack` 0.012, so the eye stands upright and sits back. Across the eye the face keeps its own smooth curve (version 1 used a flat plane turned 24° outward; its crease beside the outer corner made the outer top lid line wobble in profile, owner: "the outer top line of the eye looks a bit squiggly"), and the change fades with a smootherstep from 0.8 half-widths past the eye centre over 0.2 head units (and to nothing as the surface turns to the side, z < 0.08). The region follows eye size / height / spacing and its inner edge stops 0.008 short of the middle, so the nose bridge never sinks; `NoseBridge` raises the bridge 0.010 from the nose up to the eyes. Owner's head: deepest change 0.063 under the inner end of the brow, at most 0.010 forward (the bridge), 489 / 5,080 vertices move > 1 mm. `ToonHead.FrontZ` (with the upright eye areas) replaces the painter's private copy (`ToonFaceRig.EyeCentre`). The hair is still built on the plain surface (`Surface(..., eyePlates: false)` in `ToonHair`), so bangs hang as before. Checked in Blender (MCP) on the owner's saved face and Round + Wide, Square-Jaw + Drawn, Young + Sharp via a dotnet harness exporting `BuildMesh` + `Paint`; bench `docs/bench/eye-side-bench.html` (https://claude.ai/artifact/K8P8NK95dq5Uw8BvCpaLig, before / after with one camera; data in `docs/bench/eye-side-bench/`). Owner approved version 2 on the bench ("Looks good"). Verified: headless compile only (owner tests by hand).
- Locked-on locomotion (2026-11-21; owner: "when the player is locked into a opponent with tab the running is very weird because the
  animation plays as if im running forward but with different direction"). Before, lock-on only turned the forward walk / run's steps up to
  75° and played them backwards past 115°, so the body kept doing the forward sprint (50° lean, arm thrown back) sideways and backwards.
  Now the fighter keeps facing the opponent and each direction has its own gait. Built on the Locomotion Bench ("Locked on" pad).
  - `Characters/LocomotionStyles.cs`: `GaitCycle.Axis` (`GaitAxis` Forward / Back / Right: the planted feet slide back along it),
    `WholeCycle` (keys over both steps, u 0..2, for gaits whose two steps differ) + `TouchL` (the left foot's touchdown); the
    sidestep's stride scales about each foot's slide centre so the stance keeps its width. `LocomotionStyle.WalkSide / WalkBack /
    RunBack` (null = the walk turned all the way instead). Shonen: **Sidestep** (right; left = its mirror a step later): a low
    boxer's shuffle, the feet never cross, 0.40 m steps at 5.5 / s, a foot down 0.75 steps (a short float), fists loosely in front of
    the belly; **Backpedal**: 0.52 m at 4.2 / s, lands behind on the toes, leaves the floor in front heel last, slight lean towards
    the opponent; **Run backwards**: 8/7 m at 7 / s, a foot down 0.42 steps, on the balls of the feet, the foot swings back under
    the hips and reaches back to land, fists pumping.
  - `AttackPose.Mirror(a, o)` (no allocation; `Mirrored()` uses it).
  - `PlayerProceduralAnimator`: `_travelYaw` covers the full circle (0 ahead, +90 right, ±180 back). Walk (`WalkParts`): the nearest
    of forward / sidestep right / backpedal / sidestep left, turned the rest of the way to the travel direction (`Warp`: the feet and
    their slide all the way, so planted feet never skate; hips 0.5 of the turn, chest 0.1, arms with the chest, the head stays on
    the opponent); within 15° of a diagonal it cross-fades with its neighbour turned to the same direction (50 / 50 on keyboard
    diagonals). Run: the run turned towards the travel direction (hips all the way, chest 0.6, so at 90° the head can still look at
    the opponent) up to 120°; past 120° (back below 105°) the backwards run (turned ≤ 75°), with a 0.2 s hip-flip cross-fade. The
    step length is the blend's. Attacks on the move: the hips keep half of that turn (the torso takes it back, the chest strikes
    square), so the stepping legs don't twist under a pelvis facing the opponent. The dummy's back-off (Sprint + back) now runs
    backwards facing the player.
  - Bench (`docs/bench/locomotion-bench.html`, now https://claude.ai/artifact/Ph9yxzQGpmUr8nfDrpfwBY; the old link no longer opens from
    the owner's account; the published page carries `BaseBody.b64.txt`): Locked on pad (8 directions, WASD / arrows), a faint opponent ahead, the
    floor scrolls in 2D; `__bench.check(gait, shift, dir)` (worst planted-foot slip against the moving floor, closest / widest
    feet), `__bench.sheet(phases, cam)` (contact sheet of held phases). Measured: slip ≤ 6 mm in every direction at walk and run,
    except the sidestep's last frame before touchdown (a ~2 cm skim 3-7 mm above the floor); feet never closer than 10 cm while
    both are low (diagonals, the swinging foot lifted). The game's `GaitCycle.Sample` matches the bench's sampler to 1e-5 for all
    five gaits (dotnet harness against the built `LightMMORPG.dll`).
  - Verified: headless compile only (owner tests by hand). Not seen in a rendered match: lock-on at network-smoothed speeds, the
    remote view of another player strafing.
- Charged heavy attack (2026-11-21; owner: "pull back the fist and swing forward with extreme strength ... send the opponent
  flying depending on how much the user held the key ... the more time is held the more it should damage"). Closes the "heavy
  attack rework" left open by the basic movesets. Numbers under "Gameplay rules".
  - Rules: `CombatConstants.HeavyMaxDamage` 300 / `HeavyMaxChargeTime` 1.5 / `HeavyMaxHitstun` 1.3 / `HeavyChargeMoveMultiplier`
    0.35 (`HeavyDamage` 110 is now the tap); `CombatMath.Charge01`, `HeavyKnockback(dir, charge01)` (15 → 32 m/s, lift 8 → 14),
    `HeavyAirTime` (hang time, `FighterGravity` 28 = the motor's); `DamageCalculator.HeavyDamage(chargeTime)`. GameConfig mirrors
    them (`heavyMaxDamage`, `heavyMaxChargeTime`, `heavyMaxHitstun`, `heavyChargeMoveMultiplier`). Tests in `CombatExtrasTests`.
  - Flow (`PlayerCombat`): press = wind-up (`CmdHeavyCharge(true)` → `ServerHeavyCharge`, observers `RpcHeavyCharge`); release =
    `CmdHeavyRelease(aim, claimed seconds)` → `ServerHeavyRelease` validates like the beam (`ValidateCharge`), uses the cooldown
    (server copy 0.15 s shorter as jitter slack), sends `RpcSwing(Heavy, charge × 255)` and resolves the hit
    `Heavy.Swing.Hit` (0.09 s) later in `ServerTick` (so every client sees the impact at contact; lost if the attacker is
    stunned / KO'd before then). Block, Charge, being hit or a menu opening calls the wind-up off; no other attack while it is
    held; a jab can't cut the swing off for 0.3 s. `PlayerMotor.ReplicateData.Heavy` (owner: `OwnerHeavyCharging`) → slow
    shuffle, no running (`IsChargingHeavy`). `TrainingDummy` ends 30 % of combos in a charged heavy (short holds, 25 % full).
    `-autoattack` holds it ~1 s.
  - Hits: `PlayerStats.ServerApplyHit(..., impact)` (impact = the heavy's charge; a blocked charged heavy pushes the guard up to
    3×) → `RpcHitFeedback` carries it → `OnHitFeedback` has a new `float impact` argument (CombatFx, InjuryVisuals). KO paths use
    the new `PlayerMotor.ServerStun` instead of a zero knockback, so a finishing blow's knockback carries on (a heavy KO flies).
  - Animation (`BasicMovesets`): `BasicMoveset.Heavy` = `HeavyAttack` (WindUp move, Coiled pose, Swing move); Rush's "Charged
    punch": the body turns away (chest ~48°, head kept on the target), right fist cocked back beside the head, left arm reaching
    for the target with the hand half open, weight on the back leg; full charge coils deeper. Swing: hips and shoulders whip round
    (chest -54°), the left foot drives into a lunge (root +0.42), the fist shoots at the solar plexus (1.32 of 2.3) and holds,
    then a step back (0.62 s). `AttackMove.SampleFrom` = sample from a given start pose (the swing starts from the held pose).
    Made on a scratch copy of the Locomotion Bench (the game's solver), checked from the side, front and game camera.
  - `PlayerProceduralAnimator`: `PlayHeavyWindUp` / `PlayHeavySwing(charge01)` / `CancelHeavy`, `HeavyCharge01`; the held pose
    coils towards Coiled with the charge and trembles (0.3 → 1.5 cm); Angry face while winding up / swinging; a flash at the
    fist at full charge; speed lines on the swing; called-off wind-ups and swings cut by a jab cross-fade (`_fadeFrom`).
    `ApplyMove`'s blend is now `BlendOverBase` (shared). Victims: `PlayLaunch(push, impact)` blends `HitPoses.Launched` (folded
    over the blow, flying back with arms and legs trailing, hands open; turned to face back along the push) for the hang time,
    then eases out over 0.3 s as they land and skid.
  - Effects: `CombatFx.OnHit` — hit-stop +0.12 s, bigger recoil / reaction / camera shake and a shockwave flash (charge > 0.2),
    all scaled by the charge; `PlayerAura` flares from a quarter charge up to near full size; HUD heavy icon and touch button
    fill from the bottom with the charge and pulse at full; labels "RMB hold" / "HEAVY (hold)" / "Heavy attack (hold)".
  - Verified: headless compile only (owner tests by hand). Not seen in game: the poses on the Toon Head + hair (the cocked fist
    sits near the ear), the launch arc against walls, the remote view of a wind-up.
- Heavy attack re-made from the owner's reference clip (2026-11-22; owner: "make a heavy attack and base it on this video here
  1:1, face close up not necessary"; a 13.7 s anime clip of a cocked haymaker to the face that sends the opponent flying). Only
  the animation changed; the charge rules, flow and effects above stay.
  - Method: ffmpeg frames (4 / 12 / 60 fps) → the key poses (the clench beside the head, the cocked arm, the full-body impact,
    the held follow-through, the slump); each built on a scratch Locomotion Bench and rendered from a camera matching its shot,
    side by side with the frame, then timed as a game move. The clip's wind-up shot is mirrored (its punch is a right), so the
    whole attack is right-handed. The face close-ups (attacker yelling, victim's face) were left out as asked.
  - Rush's "Charged punch": WindUp 0.30 s (0.10 the fist up beside the cheek, elbow out; 0.30 cocked: elbow up and back, fist at
    the shoulder — re-aimed to beside the head the same day, see the limb audit below — chest 48° away and leaning 30°+ in, head on the target, left arm hanging loose); Coiled = deeper (elbow
    higher, 10 cm lower, more lean). Swing 1.02 s, `Hit` 0.10 (was 0.09): 0.05 the elbow leads round at shoulder height, 0.10
    the fist on the face (1.92 of 2.3, arm straight, head thrown back, left arm out low, lunge +0.40), 0.16 sweeping up and to
    the left, 0.24-0.52 the follow-through held (arm straight across the face and over to the left, chest arched and leaning
    left, head back), 0.70-0.82 slumped deep over the front knee with the arms hanging, 0.92 the lead foot steps back, 0.97
    the back foot follows, 1.02 guard. Planted feet stay put from the impact to the step (checked in the bench); the wind-up's
    lead foot steps out instead of sliding. The full-charge hit-stop (0.23 s) freezes it on the impact frame like the clip's
    slow-motion close-up.
  - `AttackPose.ElbowL / ElbowR` (new): where the elbow points in the chest's frame, length = weight; zero = the solver's own.
    `AttackPoseSolver.ElbowPole(..., hint)` blends its pole towards it before the torso check; `Apply` passes the pose's,
    `ArmTo` none. Lerp / Combine / Mirror carry it. The solver alone always drops a raised elbow, so the cocked haymaker (and
    the drive with the elbow leading) set it. The Locomotion Bench has the same hint and `__bench.atk(pose)` (hold a whole
    attack pose through the attack layer, root offset included).
  - Verified: headless compile only (owner tests by hand). Not seen in game: the poses on the Toon Head + hair, the swing on a
    moving fighter (the legs keep walking under it), the remote view.
- Limb audit + heavy arm fix (2026-11-22; owner, with a screenshot of the charge hold from the game camera: "the elbow bends weird
  and the arm ends up looking terrible ... run a check make sure the limbs dont rubberband and look weird at certain scenes").
  - Method: a scratch Locomotion Bench with the game's Rush numbers ported (C# field names), the animator's held wind-up / swing,
    and per-frame measures: elbow bend, the upper arm's roll about itself against the collarbone (swing-twist about its bind
    axis), arm segments inside the torso / through the head, and continuity (the elbow moving further than the wrist in one
    step, the elbow's aim turning, sampled at 1/600 s for moves and 0.0025 phase for gaits). Covered: guard, the four lights,
    the combo chained, the heavy wind-up / hold (0-1 charge) / swing (tap, half, full), cancels, a jab cutting into the swing,
    the launched pose, walk / run in every direction, attacks and the heavy hold while walking / running, the guard relaxing,
    block / power-up / beam (`ArmTo`) standing and walking. Legs were fine everywhere (knees always forward, bend ≤ 135°).
  - Found: (1) the cocked heavy arm was folded shut (bend 147-157°, fist 12-15 cm from the shoulder) with the upper arm rolled
    160-170°, the skin wrung round the shoulder (the screenshot); (2) the run (default style) flipped an arm behind the neck for
    a frame every stride: roll 125-158°, the elbow jumping 25-50 cm; (3) the guard relaxing into a run after a combo flipped both
    arms (roll 158-170°, 25 cm pops); (4) the heavy's elbow whipped up from the guard in one frame; (5) the swing's arm folded
    into the stomach (2.6 cm into the chest) on its way from over the head to the slump; plus 3-4 cm steps in the punches.
  - Solver fixes (`AttackPoseSolver`, the bench has the same): `FistClearance` lets a fist out of the shoulder girdle through its
    front unless it is well behind the shoulders' plane (then along the ellipsoid's radius, blended), instead of front-or-back
    by the sign, which flipped the run's chin fist (over the top of the leaning shoulders) to behind the neck; the torso
    cylinder's girth (`Girth`: `KeepOutOfTorso`, `KeepOutOfTorsoRoom`, `InsideTorso`) fades out at the hips and the neck instead
    of stopping dead (a chin-height fist was shoved sideways one frame, not the next); `ElbowPole` turns its pole round the arm
    (`TurnTowards`, the long way round by the outside when almost opposite) instead of lerping (which stalled, then flipped),
    for the pose's elbow hint and for swinging the elbow out of the torso, found in tenths then halved down to the edge, so it
    slides instead of stepping. `KeepOutOfTorso` = `KeepOutOfTorsoRoom` with the fist's room.
  - After (same scans): run forward roll ≤ 20°, worst single-step pop 0.4 cm (was 27), elbow aim ≤ 2° a step (was 94); the
    guard relaxing into a run: roll ≤ 23°, pops ≤ 3 cm; walks unchanged; punches' rolls unchanged (≤ 59°), their steps smaller.
  - Heavy poses: raise / cock / Coiled re-aimed (placed from the posed shoulder in the chest's frame: elbow up, out and back,
    bent ~105-115°, the forearm up the chest to the fist beside the head; roll ~80-87°, a thrower's cocked arm) — from the
    game camera the elbow sticks up beside the head with the fist loaded out to the side. With a 52-60° forward lean a fist
    raised beside the head in world terms needs a 140-160° roll, so the forearm points up the chest instead. New swing key
    0.57 (In) between the held follow-through and the slump (0.70, now Snap; speeds matched): the arm drops in an arc out in
    front. Body, timing, `Hit` and the hold's coil / tremble unchanged.
  - Bench: `__bench.limbs()` (bend / roll / arm in torso per arm, knee bend) and `__bench.scan(gait, shift, dir)` (worst roll
    and single-step elbow pop over a gait cycle) for checking new poses.
  - Not changed: the block's arms are nearly straight and roll ~95° while walking (no pops); a jab pressed within 0.05 s of a
    heavy's release passes the left fist near the shoulder for a frame of the 0.06 s cross-fade.
  - Verified: headless compile only (owner tests by hand).
- Heavy wind-up: elbow down (2026-11-22; owner: "the windup of the heavy punch still looks like its bending the elbow wrong the
  elbow should be down", approved on a bench before the commit: `docs/bench/heavy-windup-bench.html`,
  https://claude.ai/artifact/2M5MydQdsjRYCsoU7AUQJB).
  - Only `ArmR` / `ElbowR` of four keys changed: raise, cock, Coiled and the swing's 0.05 s key. Body, feet, timing, `Hit` and
    the rest of the swing are unchanged.
  - Measured on the bench: the elbow was 22-24 cm above the shoulder when cocked / fully charged and is now 19 cm below (17-25 cm
    below for the whole wind-up); worst upper-arm roll 84° → 67°; the fist on release clipped the face by 1 cm, now clears it by 6 cm.
  - New rule from the owner (`CLAUDE.md`): every animation is made in Blender. This wind-up predates the rule and was accepted
    "for now". Nothing moves keys between Blender and `BasicMovesets` yet.
  - Verified: headless compile only (owner tests by hand). Not seen in game on the Toon Head + hair.
- Blender key bridge (2026-11-22): `tools/attack_keys_blender.py` moves player attacks between `BuildRush` and `PlayerRig`.
  No game code or animation changed.
  - Workflow: `blender --background --python tools/attack_keys_blender.py -- load heavy` adds the control bones and one action
    per move (`Rush.windup`, `Rush.swing`, `Rush.coiled`; one keyframe per `AttackKey`, 100 fps) to `ArtSource/Player/player.blend`.
    Open the file, run the script from the Text Editor (installs the live solver), and key the `c.*` bones. `-- export heavy` writes
    `ArtSource/Player/export/heavy.cs.txt`, C# to paste into `BuildRush`; update `Hit`, `Streak` and `Length` by hand if the timing
    changed (export warns when the last key no longer matches `Length`). `-- check <move>` is the round-trip test and saves nothing.
  - Controls hold the game's own numbers in armature space (the rig's display turn stays on the object): `c.Root`, `c.Hips`,
    `c.Torso`, `c.Head`, fist targets `c.ArmL/R` (custom properties `Twist`, `Open`), elbow aims `c.ElbowL/R` (chest frame, from the
    shoulder, length = weight), foot targets `c.LegL/R` (pitch, yaw). Body bones are solved, never keyed. `AttackPose` has no knee
    value: the knee follows the foot's yaw.
  - Eases are Blender's exact curves on the key before the segment: Smooth = Sine in-out, Snap = Quintic out, In = Quadratic in.
  - `load` refuses to replace an existing action without `--force`. `basebody_blender.py import` rebuilds `player.blend` from
    scratch and would delete the actions and controls, so export first.
  - The game's solver keeps state between frames: the left fist's clearance reads the right collarbone from the previous frame, which
    moved the left elbow up to 4 cm on some keys depending on what came before. The tool solves each pose until it settles (a held
    frame); a fast transition in game can differ from it by up to that much.
  - Verified on all 37 Rush keys: values round-trip through Blender and the exported C# within 0.0001 m / 0.001° (tolerance; measured
    zero after rounding); the heavy's 688 values equal the bench's tables; all 42 joints match the solver copy in
    `docs/bench/heavy-windup-bench.html` within 0.001 mm; the exported heavy compiles against the game's types. Run headless on copies
    of the .blend: the live solver was driven by frame changes, not by dragging in the GUI, and nothing was played in Unity.
- Power-up and Power Surge poses (2026-11-22; owner sent two anime stills: "lets make the pose for the charging animation ... second pose
  is for the surge"). Posed and keyed on `PlayerRig` in Blender (actions `Rush.charge`, `Rush.surge` in `player.blend`, which now holds the
  `c.*` controls), exported with `tools/attack_keys_blender.py` (now knows `charge` / `surge`) into `BasicMoveset.Charge` / `.Surge`.
  - Charge: the feet hop apart and the stance lands in 0.2 s (wide, knees over the toes, head bowed, elbows down, fists out at the sides);
    the last key is held for as long as Charge is, with the old tremble. In the air the legs keep the flight pose and the fists stay with
    the chest.
  - Surge: 1.12 s, once: a dip, the burst a touch past the pose, held (tall, chest out, head back, right fist by the shoulder, left fist
    low), a hop back into the guard. It plays over a held charge and the stance comes back after it; a light attack or a block cuts it
    off, and while moving the legs keep stepping under it.
  - Animator: both go through the moveset layer (`StartMove`, `SetPowerUp`), cross-fading from what's on screen. The old charge arm targets
    and, for rigged fighters, the old surge cast are gone. A blast or beam cast while powering up still reaches out of the stance.
  - Verified: all 9 keys round-trip through Blender and the C#; all 42 joints match the Locomotion Bench's solver within 0.003 mm; no arm in
    the torso on the new keys, no elbow or knee pops; worst upper-arm roll 76° (the charge hold). Headless compile only: nothing was played
    in Unity, so the transitions, flight and the Toon Head on the bowed / thrown-back head are not seen in game. The face is unchanged.

### 2026-11-25 — Anime fight feel + sword stance (phase 1)
Gap-closing attack lunges (predicted in `PlayerMotor`, swept hits on the server), 0.3 s input buffer, FOV punch /
impact frame / speed lines (`VFX/AnimeScreenFx`), sword stance (X) with a placeholder blade + slash trail
(`VFX/SwordVisual`) and three sword skills (`Combat/SwordSkills.cs`: hold Heavy = pre-motion, release = system dash +
strikes + post-motion delay). Strikes still replay the fist moves; phase 2 = sword moves keyed in Blender. Details and
next steps: `docs/COMBAT_PLAN.md`. Compile-checked only; the owner tests in game.

### 2026-11-26 — Combat feel: smooth fights, movement that serves the battle
Owner: "it does not feel smooth and the movement doesn't help the battle system". Code only, no animation changed (summary
and tuning knobs in `docs/COMBAT_PLAN.md`, rules under "Gameplay rules" above).
- Found: light hits were resolved on the press (on the host the victim reacted before the fist arrived, and the attacker froze
  in its wind-up); the hit-stop froze only the poses while the bodies kept sliding (a frozen victim drifting back); movement
  started and stopped dead, lunges ran at a constant speed into a dead stop; the dash was only a reposition; locked-on
  sidesteps spiralled away from the opponent; closing the gap after a launch meant running after them.
- `PlayerMotor`: acceleration (`MoveVelocity`), eased lunges (`LungeDuration`), hit-stop freeze (`FreezeTimer`, set by
  `ServerApplyKnockback(..., freeze)`), dodge window (`EvadeTimer`), rush (`ReplicateData.Rush`, `QueueRush`,
  `OwnerDashOverride`), lock-on orbit (`LockTargetProvider` from the camera: the exact bearing, sidesteps turned by half their
  arc, `CombatMath.OrbitChordDegrees`). All in the reconcile.
- `PlayerCombat.Movement.cs` (partial class): queued light hits (`QueueLightHit` / `ServerLightHits`), rush / pursuit on Dash
  (`TryRush`), `ServerStrikeIncoming` for the dummy. `PlayerStats`: `HitKinds.IsBig / HitStop` (shared with `CombatFx`), the
  dodge (`ServerIsEvading`, `OnDodge` / `RpcDodge`; blasts fly through a dodger). `VFX/Afterimage.cs`: baked-body ghosts with
  the aura glow (`AfterimageTrail` on every fighter: dash / rush trail, flash-step vanish; `CombatFx.OnDodge`).
- `TrainingDummy`: one-shot inputs are latched for the next tick (`BotInput`), it rushes in from 6-22 m (30 % a think) and
  dodges the player's opening blow (20 %, heavies / skills 40 %).
- Tests: `CombatFeelTests` (eased dashes cover the exact distance, hit-stop order, sidesteps keep the distance).
- Not done: a remote attacker's own hit-stop isn't predicted (it shows ~one round trip after the impact frame); the dash's
  dodge window is on server time (no lag compensation).
- Verified: headless compile only; nothing was played (the owner tests by hand).

### 2026-11-26 — Sword moveset (combat phase 2)
Sword stance now has its own moveset, keyed in Blender: `BasicMovesets.Sword` (`BuildSword`, id `sword`): a 4-hit light combo
(diagonal slash down-right, rising slash, horizontal sweep, thrust finisher), the sword skills' pre-motion as its heavy wind-up
(low, blade drawn back at the hip, tip forward; Coiled = deeper) and the skills' strikes in `BasicMoveset.Skills` (Twin Fang x2,
Quartet Edge x4, Comet Thrust, which is also the sword's plain heavy swing). Charge / Surge are Rush's. Details and numbers:
`docs/COMBAT_PLAN.md` ("phase 2"); bench `docs/bench/sword-bench.html` (+ `sword-bench.json`).
- `AttackPose.WristL / WristR` (new): the wrist bent sideways, degrees, + towards the little finger (a held blade swings into
  line with the forearm). `AttackPoseSolver.Apply` turns the hand by it after the fist roll, about `WristAxis` (in the hand's
  bind frame, square to the thumb and the forearm). Lerp / Combine / Mirror carry it (mirrored without a sign flip). Zero in
  every fist move, so nothing else changed.
- `tools/attack_keys_blender.py`: the `Wrist` custom property on `c.ArmL/R` (added to existing files by `ensure_controls`;
  actions keyed before it read 0), the Sword moves (`sword`, `sword.<move>`, actions `Sword.<move>`, read back from
  `BuildSword`), and `check` poses keys between frames (0.025 s = frame 2.5) at their own time. Round trip OK on all Rush and
  Sword keys. `player.blend` has `SwordProxy`, the game's placeholder blade parented to the `RightHand` bone, for posing.
- `VFX/SwordVisual`: built in the hand's own frame from the bind pose (rides the fist roll and the wrist, whatever pose it was
  drawn in); the blade, glow and guard turned so the flat faces the palm (edges along the forearm, like a real grip); the slash
  ribbon only grows during a strike (`PlayerProceduralAnimator.InStrike`).
- `PlayerProceduralAnimator`: `MovesetId`, `PlayStrike(move)` (a skill's strike), `InStrike`, and the heavy it started is kept
  (`HeavyNow`), so a moveset switch can't swap a wind-up or swing under it.
- `PlayerCombat`: `SyncSwordMoveset` (every instance: Sword set while the sword is drawn, owner predicted, others from the
  SyncVar; the fighter's own set back when sheathed), `Moveset` = the Sword set while `SwordDrawn` (server hit timing and strike
  points), skill strikes from `SwordSkills.StrikeMove` (`Moves` index `BasicMovesets.Sword.Skills`; -1 still = the heavy
  swing), no sheathing during a skill or its post-motion delay.
- Verified: the keys round-trip Blender ↔ C# exactly; the bench's solver (with the wrist) matches the tool's within 0.0012 mm on
  all 69 sword keys; headless compile. Nothing was played in Unity (the owner tests by hand): not seen with the Toon Head and hair,
  on a moving fighter, or over the network.

### 2026-11-26 — Overhaul T1: reference breakdown + pacing core (stamina, recovery cancels, hit-stop)
Task T1 of `docs/OVERHAUL_PLAN.md`. Code only, no animation changed. Rules: "Gameplay rules" above (Stamina, Recovery, Hit-stop).
- Reference breakdown of the six clips (ffmpeg brightness / frame-change data + frame strips, frames kept out of the repo):
  `docs/COMBAT_PLAN.md` "Reference breakdown", with clip timestamps for T2 (hit reactions) and T3 (techniques).
- Stamina: `Core/StaminaPool.cs` (pure; regen delay, multipliers, Winded until 40). `PlayerMotor` carries it in the predicted state
  (`ReconcileData.Stamina / StaminaIdle / Winded`): dash / rush / flash step are paid and gated inside `Simulate`, attack costs ride the
  input (`ReplicateData.Spend`, `QueueSpend`), so the owner never predicts a dash the server refuses. Server-driven fighters (the
  dummy) pay in `ServerSpendStamina`; a perfect dodge refunds through `ServerRefundStamina`; respawn / `ServerRestore` refill.
  `PlayerStats.Stamina` / `Winded` SyncVars mirror the server's motor; guard damage x1.5 winded. `PlayerCombat`: a short light is a
  tired swing (`CmdLight(.., tired)`: x0.6, no finisher knockback), the heavy needs 10 to wind up and pays 10 + 8 x charge at the
  release (winded = tap only), skills pick the highest tier both energy and stamina allow (none winded), light interval and heavy
  cooldown x1.3 winded. `TryRush` won't rush when short (the press falls back to the plain dash).
- Recovery cancels: `ReplicateData.Commit / CommitHit / Connected` (`QueueCommit` on every light / heavy, `QueueConnected` when the
  server's hit feedback names us as the attacker, blocked too). While `RecoveryLocked`, Dash / Block / Jump / Run are dropped from the
  input; after the impact of a blow that landed they cut the rest (dash +4). `PlayerProceduralAnimator.RecoveryHandover` / `HandOver`:
  a dash or a jump after the impact, or moving off in the last 35 % of the recovery, cross-fades to locomotion in 0.1 s (also after a
  finished combo while moving, instead of holding the guard 0.35 s).
- Hit-stop re-tuned to the clips (`CombatMath.HitStopLight` 0.07 / `HitStopBig` 0.15 / `HitStopCharge` +0.15). Hitstun unchanged
  (light 0.35 s + 0.07 freeze still covers the next jab at 0.25 + ~0.08 s, winded too; finishers 0.6 + 0.15).
- HUD (`GameHud`): a stamina bar under the aura (own motor's predicted value), flashing with NO STAMINA on a refused action, WINDED
  when dry; the surge countdown moved down a row. Dummy (`TrainingDummy`): pays by the same rules, won't dodge / rush without the
  stamina, and below 24 (or winded) finishes its combo, then backs off and circles until it's back.
- Tuning knobs: `CombatConstants` (MaxStamina, StaminaRegenPerSecond / Delay / Still / Moving / Guarding, Stamina* costs,
  StaminaDashCancel, StaminaDodgeRefund, WindedRecoverAt, WindedRecoveryMultiplier, WindedGuardDamageMultiplier,
  TiredDamageMultiplier), `CombatMath.HitStopLight / HitStopBig / HitStopCharge`, `PlayerProceduralAnimator.HandoverFade /
  HandoverShare`, `TrainingDummy.LowStamina`.
- Not done / known limits: the Connected flag isn't tied to a particular blow (a late hit report can unlock the next blow of a string
  early; harmless on the host); the server trusts the owner's tired flag and attack spends (prototype, like the level); the dummy has no
  committed recovery (its attacks don't go through the owner input). The winded pose comes in T2.
- Verified: headless compile only (exit 0); nothing was played (the owner tests by hand).

### 2026-11-26 — Overhaul T2 (part 1): keyed hit reactions — flinches and stagger
Task T2 of `docs/OVERHAUL_PLAN.md`, stopped at 99 % weekly usage with knockdown / get-up / tech, winded and spin-out left (plan "Status").
- Keyed in Blender on `PlayerRig` (actions `Hit.flinchHigh`, `Hit.flinchHighR`, `Hit.flinchBody`, `Hit.stagger` in `player.blend`), traced
  from the clip frames in `COMBAT_PLAN.md` (DBZ 0:16.40 / Naruto 1:47.7 head snapped aside and back with the struck side's arm flung out;
  Hisoka 0:18.42 / DBZ 0:34.57 folded ~80° over the blow; SAO 1:41.47 thrown back off the clash, arms wide). Key 0 = the impact drawing,
  the last key = the Rush guard. `flinchHighR` is the left one mirrored (upper body only; the feet stay planted).
- `HitPoses.Get(name)` / `BuildHits()` (between `// <hit keys>` markers, generated from the actions). `tools/attack_keys_blender.py`
  knows `hit.*` moves (`HIT_MOVES`, actions `Hit.<name>`, reads `BuildHits` back; `read_builder` takes any return type).
- `HitReaction` (`PlayerStats.cs`: None, FlinchHigh, FlinchBody, Stagger, Knockdown, SpinOut, Launched): the server picks it
  (`PlayerStats.PickReaction`: guard broken = Stagger, blocked = None, charged heavy = Launched, else by the struck height against the
  collider: from `CombatConstants.FlinchHighFrom` (0.62) up = FlinchHigh) and sends it in the hit message's flags (bits 2-5);
  `OnHitFeedback` gained the reaction as its last argument.
- `PlayerProceduralAnimator.PlayHitReaction(.., reaction)`: a keyed reaction plays whole over the base pose (legs too, not in flight),
  turned towards the blow (at most `ReactMaxTurn` 45°), and ends the victim's own move / heavy. Its impact key is posed once inside the
  hit-stop, so the freeze shows the struck drawing. Duration: `ReactLight` 0.45 s, `ReactBig` 0.75 s, `ReactStagger` = guard-break stun +
  0.15; fade out `ReactOut` 0.12 s; once the fighter is no longer stunned, their own attack / block / dash / power-up cuts it in
  `ReactCut` 0.08 s. Reactions without keys (Launched, blocked hits) keep the procedural recoil.
- Checked on the tool's copy of the game's solver (`attack_keys_blender.py`, matches the bench's to 0.001 mm), every 1/600 s: worst
  upper-arm roll 58° (flinches) / 76° (stagger), elbow pops under 3 mm, elbows and fists at least 22 cm from the torso's axis. No
  `docs/bench/` page for them yet. Headless compile only (exit 0); nothing played, not seen with the Toon Head and hair.

### 2026-11-28 — Overhaul T2 (part 2): stopped before any keys
Weekly usage reached 100 % while planning the knockdown, so nothing in the game changed. Worked out (side-session notes
`t2-hit-reactions/README.md`): lying poses on the solver (`RootPitch` -90 pivots about the feet; place the hips with `RootPos`), a predicted
down / tech state in `PlayerMotor` (launch lift above a `KnockdownMinLift`, Dash buffered before landing = tech for stamina), and ending
big root turns at 0 so the fade-out never spins. Left for T2: knockdown + get-up + tech, winded, spin-out, the bench page.

### 2026-11-29 — Overhaul T2 (part 3): knockdown, tech, winded, spin-out — T2 done
- **Knockdown** (1abbbe7; keys made by the 2026-11-28 session in Blender, left uncommitted, checked and wired here): `PlayerMotor`
  carries a predicted, reconciled down state (`Launched`, `LaunchDir`, `TechBuffer`, `DownTimer`, `DownKind`). A knockback with an upward
  speed from `CombatConstants.KnockdownMinLift` (7 m/s: a charged heavy's 8 launches, a finisher's 5 only hops) marks a launch; when it
  comes down (grounded and falling) `Land()` puts the fighter on the back for `KnockdownTime` 0.8 s + `GetUpTime` 0.6 s (`DownKind` 1),
  or, with Dash pressed within `TechWindow` 0.25 s before or at the landing and `StaminaTech` 20 to spend (not winded), techs
  (`DownKind` 2): `TechTime` 0.5 s, pushed on along the launch at `TechSpeed` 6 m/s. They land facing the attacker (the yaw turned back
  along the launch) and keep that facing while down. Down = stunned (can't act) and `PlayerStats.ServerApplyHit` ignores every blow.
- **Playback**: `PlayerProceduralAnimator.UpdateDown` follows `PlayerMotor.DownKind` on every client: knockdown chained straight into the
  get-up (`_reactNext`, no fade between them), or the tech; the launched pose hands over at the landing; no dazed wobble while lying.
- **Winded** (942f11b, `Hit.winded`, 0.9 s loop): bent over, hands braced on the thighs, head up, a quick in-breath and a longer heave.
  No clip in the breakdown shows a winded fighter, so it's a design, not a trace. Plays while `PlayerMotor.Winded` /
  `PlayerStats.Winded` and standing still with nothing else going on (grounded, not moving, attacking, blocking, charging, dashing,
  stunned or reacting); fades in `WindIn` 0.3 s, out `WindOut` 0.12 s.
- **Spin-out** (942f11b, `Hit.spinOut`, 0.55 s), traced from SAO 0:24.0-0:26.6 (swept off the feet, laid out ~60° from upright, turning
  through the air, slammed onto the back): one turn about the vertical while tipping back, keyed every 45° of the turn with the limbs
  posed relative to the body (straight lines between attack-space targets across a big turn cut through the chest), ending on the
  knockdown's first key. `HitReaction.SpinOut` plays it at its own pace and holds the last key while airborne, so the landing's knockdown
  takes over. The server doesn't send it yet: T3's sweep picks it in `PickReaction` and must lift >= `KnockdownMinLift`.
- **Bench**: `docs/bench/hit-bench.html` (+ `hit-bench.json`, from `check hit --dump` through `tools/hit_bench_json.py`) plays every
  reaction at the game's timing on the game's solver and measures them every 1/600 s: worst upper-arm roll 91° (spin-out; the knockdown
  it lands in is 82°), elbow pops at most 1.5 cm (tech), elbows / wrists at least 22 cm from the torso's axis. All nine `Hit.*` actions
  round-trip exactly (`attack_keys_blender.py check hit`).
- Headless compile only (exit 0); nothing played, not seen with the Toon Head and hair.

### 2026-11-29 — Overhaul T3: techniques from the clips (sweep, air chase + spike, clash, feint)
Task T3 of `docs/OVERHAUL_PLAN.md`. The starting list changed with the clips: DBZ 0:49.48 ("driven into the ground" in the breakdown) is a
mid-air collision on a second look (frames 0:48.6-0:54.6; corrected in `COMBAT_PLAN.md`), so the clash has four clips and the spike none.
- **Keys** (Blender, `PlayerRig`, actions `Technique.sweep / swordSweep / spike / swordSpike` and `Hit.clash` in `player.blend`): generated
  into `TechniquePoses.BuildTechs` (between `// <tech keys>` markers in `BasicMovesets.cs`) and `HitPoses.BuildHits`; `BasicMoveset.Sweep /
  Spike` point at them (Rush: sweep, spike; Sword: swordSweep, swordSpike). `tools/attack_keys_blender.py` knows `tech.*` (`TECH_MOVES`,
  `read_techs`) and `hit.clash`; round trip exact on all 14 keyed moves. Posing script (side-session notes `t3-techniques/`) reuses the
  sword kit (blade aim + edge search) and the T2 helpers.
  - Sweeping slash (sword), traced from SAO 0:21.5-0:24.0 (the Gleam Eyes bent forward, the blade drawn back low, one flat arc at knee height
    across the front) and 0:24-0:26.6 (the players under it laid out, spinning): a forehand from the right, wind-up 0.26 s, the hit at 0.38 s
    with the blade tip 0.36 m off the floor, follow-through to the left, 0.86 s.
  - Sweep kick (fists, a design; no clip has one): a squat on the front foot, hands down, the back leg swung round flat along the floor
    (foot 12 cm up at the hit, 0.38 s), 0.84 s.
  - Air spike (a design): fists = a double axe-handle (clasped overhead, knees tucked, hammered down, legs kicked back); sword = a downward
    cleave beside the head. Hit at 0.18 s, 0.56 s.
  - Clash recoil (`Hit.clash`, DBZ 0:03.50-0:05.07, SAO 1:41.47, Naruto 0:30): the striking arm knocked up and out, leaning back onto the
    back foot, 0.42 s (0.65 s after a big clash).
- **Sweep** (Heavy while holding Block, on the ground, not winded; 16 stamina, the heavy's cooldown): the guard drops for the whole move
  (it commits like a blow), the hit lands at the move's Hit. `HitKind.Sweep`: x3 guard damage and it goes under the guard; standing or
  blocking, the victim gets `HitReaction.SpinOut` and a knockback lifting 7.5 m/s (>= `KnockdownMinLift`), so the spin-out holds in the air
  and the motor's knockdown (or tech) follows the landing. Only grounded fighters are swept (a jump beats it); a dash's dodge slips it.
- **Air chase**: the pursuit rush (after your finisher / heavy / beam / launch) at a victim above you climbs with them (`PlayerMotor`: a rush
  climbing > `AirChaseMinClimb` keeps its height, no gravity on the way, `AirChaseHang` 3.5 m/s up at the end).
- **Air spike** (Heavy in the air, not flying; 14 stamina, heavy cooldown): `HitKind.Spike`, hit capsule reaching 1.6 m below. An airborne
  victim: `PlayerMotor.ServerSpike` (out of flight, driven down at 26 m/s, `_bounce` in the predicted / reconciled state): the first landing
  bounces (`SpikeBounce` 5 m/s), the second is the knockdown, or the tech with Dash (T2's buffer). Reaction `SpinOut` (held while
  `PlayerMotor.IsLaunched`, so the bounce doesn't stand them up). A grounded victim takes it as a plain big blow.
- **Clash** (`PlayerCombat.ServerTryClash`, in `MeleeHits`): a fist / foot / blade blow (Light, Finisher, Heavy; not sweeps or spikes)
  resolving on someone whose own pending blow lands within `ClashWindow` 0.1 s and faces us (`ClashFacing` cos 0.4): every pending blow of
  both is spent, both pushed apart (7 m/s, 0.25 s stun, 0.1 s hit-stop; heavy on heavy or a skill strike = big: 12 m/s, 0.4 s, 0.25 s).
  `RpcClash` -> `CombatFx.PlayClash`: both freeze and play `Hit.clash` (new `HitReaction.Clash`) turned away from each other, sparks + flash
  at the meeting point, impact frame / punch-in / shake for the fighters in it.
- **Feint**: Block during a heavy's wind-up calls it off for `StaminaFeint` 8 (short: it still cancels, spending what's left) and the next
  heavy waits `FeintLockout` 0.25 s. Holding Charge still cancels for free.
- Animator: `PlayTechnique(move)` plays a technique whose keyed legs own the legs even while moving or airborne.
- Bench: `docs/bench/tech-bench.html` + `tech-bench.json` (`tools/tech_bench.py` from `check tech / hit --dump`; the hit bench's rig and
  solver plus the sword bench's blade): every technique and the victim's chains (swept -> spin-out -> knockdown, spiked -> tech), measured
  every 1/600 s: arm twist <= 61 deg, elbow pops <= 2.0 cm, torso room >= 20 cm, strike heights at the hit (sword sweep tip 36 cm, sweep
  foot 12 cm).
- Tuning knobs: `CombatConstants` (SweepDamage, SweepGuardMultiplier, SweepLift, SweepPush, SweepHitstun, StaminaSweep, SweepLunge,
  SpikeDamage, SpikeSpeed, SpikePush, SpikeBounce, SpikeHitstun, StaminaSpike, SpikeLunge, AirChaseHang, ClashWindow, ClashPush / Big,
  ClashStop / Big, ClashStun / Big, ClashFacing, StaminaFeint), `PlayerMotor.AirChaseMinClimb`, `PlayerCombat.FeintLockout`,
  `PlayerProceduralAnimator.ClashBig`; the poses in `player.blend` (`Technique.*`, `Hit.clash`).
- Not done / known limits: the sparring dummy doesn't sweep, spike, feint or clash on purpose (it can clash by accident); no spike while
  flying (a flying Heavy is still the charged heavy); no ground-slam dust on the bounce; a clash is decided on the server only (the owner's
  own blow plays on until the clash message arrives). Headless compile only (exit 0); nothing played.

### 2026-11-29 — Overhaul T4: fighting styles (Freestyle, Rushdown, Counter, Breaker)
Task T4 of `docs/OVERHAUL_PLAN.md`. Rules: "Gameplay rules" above (Fighting styles).
- **Data**: `Core/FightingStyles.cs` (`FightingStyle` enum, byte values on the wire; `StyleData` per style: modifiers, signature flags,
  stance key; the signature numbers as constants). No clip shows a style's stance or these signatures, so they're designs.
- **Style**: `PlayerStats.Style` SyncVar (byte). `CmdSetStyle` -> `ServerSetStyle`: a real style, the fighter can act, nothing of theirs
  on its way (blow, wind-up, barrage), at most one switch per `FightingStyles.SwitchCooldown` (1 s). T5 adds the loadout check, T6 the
  hotbar (its 4 s cooldown and flourish). `ApplyStyle`: max HP / guard (`MaxHealth` / `MaxGuard` include the style, fill kept), guard
  refill (`GuardMeter.SetRecoverRate`), the motor's style. The motor carries the style in `ReconcileData.Style`, so the owner predicts
  with the same numbers: `SpeedScale` x Speed, plain dash `dashDuration` x DashDistance, `DashCost` / `RushCost` (x DashStamina /
  RushStamina), `RushReach` (16 m x RushRange), the evade window (`EvadeTime`), stamina regen x StaminaRegen.
- **Light blows**: interval and committed recovery x `LightRecovery` (owner and server), damage x `LightDamage` (`QueueLightHit`).
- **Rushdown, Barrage** (`PlayerCombat.Styles.cs`): Light held `BarrageHold` 0.12 s through the third hit of the string (fists, not tired)
  -> `CmdBarrage(on)`; the server checks the style and that its last light was hit 3 within 0.6 s, then lands a blow every
  `BarrageInterval` 0.075 s (`BarrageDamage` 9 x LightDamage, `BarrageHitstun` 0.22, a tiny push, `HitKind.Light`, alternating fists
  at face / chest height), spending `BarrageStamina` 3 each on the server's motor (the reconcile tells the owner). Letting go, 14 blows
  (`BarrageMaxBlows`) or running dry (winded) ends it in the push (`Technique.barragePush`, hit at 0.13 s: `BarragePushDamage` 45,
  `BarragePushSpeed` 13 / `BarragePushLift` 2.5, stun 0.6, `HitKind.Finisher`, so the pursuit dash can follow). Struck, clashed or parried:
  no push (`ServerCancelStrikes` -> `CancelBarrage`). `RpcBarrage` 1 / 2 / 0 plays the loop (`PlayerProceduralAnimator.PlayLoop`), the push,
  or stops it everywhere; the owner plants (`OwnerFrozenUntil`) and plays its own at once.
- **Counter, Parry** (`PlayerStats.TryParry`, before any damage): a fresh Block press (`TrackParry`: not within `ParryRearm` 0.45 s of the
  last press) at most `ParryWindow` 0.15 s before a Light / Finisher / Heavy lands, still held, guard not broken: nothing lands, the
  attacker is pushed `ParryPush` 4 m/s and stunned `ParryStagger` 0.7 s, loses every blow on its way, and the parrier's next melee blow
  within `CounterHitWindow` 1.2 s is a counter hit (`CounterHitMultiplier` x1.5; hit flag bit 6 -> `PlayerStats.OnCounterHit`). A
  sweep goes under it, a Breaker's heavy through it (it just blocks). `RpcParry` -> `CombatFx.OnParry`: the parrier plays
  `Technique.parry`, the attacker `Hit.stagger`, both freeze a light hit-stop, a flash, PARRY / PARRIED callouts.
- **Breaker**: `PlayerCombat.ServerTryArmor`: while a heavy is wound up or on its way, the first Light / Finisher (not blocking) is soaked
  at `ArmorDamageMultiplier` x0.5 with no knockback, stun or reaction (flag bit 7 -> `OnArmor`: a dull flash, ARMOR callout); every new
  wind-up brings it back. Guard damage dealt x2 (`GuardDamageDealt`). **Sweep change**: only a Breaker's sweep knocks a blocker down
  (`SweepThroughBlock`); anyone else's blocked sweep still takes x3 guard and shoves the guard back 3x, with no spin-out (T3 knocked
  every blocker down).
- **Stances** (Blender, `PlayerRig`, actions `Stance.freestyle / rushdown / counter / breaker`, `StancePoses.BuildStances` between
  `// <stance keys>` markers; `attack_keys_blender.py` knows `stance.*`): Freestyle = the Rush guard, a breath every 1.2 s; Rushdown =
  leaning in behind a high guard at the cheeks, elbows tucked, bouncing twice a second (0.5 s); Counter = side-on and low on the back
  foot, the lead hand held out open, the rear by the chin (1.6 s); Breaker = wide, square, sunk and hunched, fists low and wide (1.4 s).
  `PlayerProceduralAnimator.UpdateStance` / `ApplyStance`: under everything else while standing on the ground (legs too), upper body at
  `StanceWalk` 0.6 while walking, none running / flying / blocking / powering up / stunned / with the sword drawn; it becomes the base
  pose the moves blend from and back to; a new style fades its stance in (`StanceFade` 0.25 s). Stance keys have no root offset.
- **Signature keys** (`Technique.barrage` loop 0.15 s, `barragePush` 0.52 s, `parry` 0.45 s, in `TechniquePoses.BuildTechs`). Bench:
  `docs/bench/style-bench.html` + `.json` (`tools/style_bench.py` from `check stance / tech / hit --dump`): the four stances looped and the
  signatures, measured every 1/600 s: arm twist <= 80 deg (parry), torso room >= 17 cm, stance elbow pops 0, the strikes' snaps
  2.6-3.6 cm (barrage at its loop seam, push, parry). All stance, tech and hit actions round-trip exactly.
- **Input / HUD**: `GameAction.Style` (V, no gamepad button; rebindable; a STYLE touch button), the HUD names the style beside the
  stamina bar; `CombatFx.OnStyleChanged` flashes the aura and calls the style out for its owner.
- **Dummy** (`TrainingDummy.CycleStyle`, the training pause menu's "Dummy style" row, `ServerSetStyle(.., force)`): Rushdown rushes more
  (and from further) and turns half its 3+ hit strings into a barrage; Counter blocks into ~45 % of your fresh blows (a parry when the
  timing lands) and punishes with a string while the counter hit is up, dodges less; Breaker ends 60 % of strings in a charged (armored)
  heavy and sweeps you when you hold block.
- Tuning knobs: `Core/FightingStyles.cs` (each style's `StyleData` numbers; Barrage*, Parry*, CounterHit*, ArmorDamageMultiplier,
  SwitchCooldown), `PlayerProceduralAnimator.StanceFade / StanceWalk`, `TrainingDummy` (the 0.45 parry chance, 0.5 barrage chance, 0.6
  armored-heavy share, 0.02 sweep chance per frame), the poses in `player.blend` (`Stance.*`, `Technique.barrage / barragePush / parry`;
  side-session notes `t4-styles/style_design.py`).
- Not done / known limits: the server spends the barrage's stamina (the owner's bar catches up through the reconcile); the parry window
  is measured on the server, so latency narrows it for a remote client (exact on the host); no gamepad style button until T6; the sword
  stance has no style stance (T9 gives the sword its own); the bench page wasn't opened in a browser here (its script syntax-checks).
  Headless compile only (exit 0); nothing played, not seen with the Toon Head and hair.

### 2026-11-29 — Overhaul T5: gear, loadout, unlocks, the LOADOUT screen
Task T5 of `docs/OVERHAUL_PLAN.md`, narrowed by the owner to the features plus ONE test piece of gear (the Bokken): no other items,
weapons or outfits from the plan's starting table.
- **Catalog** (`Core/Gear.cs`): `GearKind { Weapon, Style, Item, Outfit }`, `GearData` (id, kind, name, description, unlock level,
  default flag, tags; weapons: `WeaponCode` on the wire, `Blade`, `Damage`, `GuardDamage`, `Model`; styles: `Style`). Entries: Fists 1,
  Sword 1 (x1.1 damage, the old `SwordDamageMul`), **Bokken 2** (the test piece), Freestyle 1, Rushdown 3, Counter 5, Breaker 7, the
  default outfit 1. Ids are saved and sent: never rename one.
- **Loadout** (`Core/Gear.cs`, `[Serializable]` so JsonUtility saves it): `Validated(l, level)` keeps per kind every real, unlocked,
  not-yet-used id in its slot, empties the rest, then fills empty slots with the kind's defaults (Fists + Sword, Freestyle, the default
  outfit; items have none, styles slot 2 stays empty until a second style is picked). `With(kind, slot, id)` swaps a piece that's already
  in the other slot. `Encode` / `Decode` ("w=fists,sword;s=freestyle,;i=,,;o=outfit.default") for the network.
- **Unlocks**: `Progression.Unlocks` = the face parts / titles + every gear piece above level 1 (`UnlockKind.Weapon / Style / Item /
  Outfit`, appended), so the level-up / results screen lists "Weapon: Bokken" at level 2 and the styles at 3 / 5 / 7.
- **Account**: `AccountRecord.loadout`, `AccountStore.FileVersion` 3. Version 2 files (and cloud profiles without one) load with the
  default loadout; every load / `AttachOnline` validates it against the level. `AccountStore.Loadout` (a validated copy) and
  `SetLoadout` (validates and saves: the device file, or cache + cloud upload for an online account; `SameProgress` compares it so a
  loadout change is uploaded). Guests get a loadout for this run only (level 1). `Clone` deep-copies it.
- **Spawn** (`PlayerStats`): the owner always sends `CmdSetBuild(level, stats, loadout)` now (guests: level 1, base stats);
  `ServerApplyLoadout` validates at the level (`TrainingMatch` = `NetworkBootstrap.StartedMode == Training`: level 50), syncs
  `LoadoutCode`, forces style 1 and weapon 1. `ServerAllows(gear)`: in the loadout (training or the ownerless dummy: anything);
  `ServerSetStyle` checks it (T4's "for T5"), so does `PlayerCombat.ServerSetWeapon`.
- **Weapons in the match** (`PlayerCombat`): the synced `_sword` bool became `_weapon` (a `WeaponCode`); `SwordDrawn` = the weapon is a
  blade (sword moveset, reach, sword skills). X (`GameAction.Sword`, touch button now "WEAPON") swaps to `PlayerStats.NextWeapon`: the
  other loadout weapon (training: the next of all three), predicted by the owner, `CmdSetWeapon` -> `ServerSetWeapon`. Light /
  technique damage x `Weapon.Damage`, guard damage x `Weapon.GuardDamage` (in `PlayerStats.ServerApplyHit`, on top of the style's). V
  likewise switches to `PlayerStats.NextStyle` (nothing with a single style).
- **Bokken model** (Blender, `tools/weapon_blender.py`, `ArtSource/Weapons/weapons.blend` -> `Resources/Weapons/Bokken.bytes`, 'LMW1':
  positions + normals + a colour per submesh): a curved oak blade (sori 2.2 cm, the edge side a wedge, slanted tip), oval grip, black
  tsuba disc and stopper; built in the sword's blade frame and length (fist at 0, blade 0.11-1.06 m) so the glow, the trail and the hold
  are the sword's. `SwordVisual.SetModel` swaps the cubes for it (rebuilt on a change; a missing / broken file falls back to the cubes;
  a blade swap or a rebuilt rig no longer adds a second trail). `live()` builds it in a scene of its own in the open Blender and writes
  weapons.blend without touching player.blend. Same moves as the sword (no new animation).
- **LOADOUT screen** (`MainMenuUI.Loadout.cs`, ribbon item "Loadout" in place of the Abilities placeholder, in `MenuTheme.cs` and
  `Resources/MenuTheme.asset`): frameless like Customize, the fighter stays in view holding the first weapon (`MenuFighter.SetWeapon`);
  left the 8 slots by kind ("starts with" on slot 1), right the pool of the picked slot's kind as a 3-column grid (locked = 45 % alpha and
  "Lv N"; "Slot 1 / 2" / "Equipped" on what's in), an "Empty" tile for styles and items, the focused piece's description panel (name,
  tags, text, unlock line), Done. A tile fills the slot and saves at once; a locked one toasts its level. Keyboard / gamepad navigate the
  slot column and the grid; Cancel closes.
- How to see the test gear: as a guest (or a level-1 account) open LOADOUT -> a weapon slot: the Bokken is dimmed "Lv 2"; reach level 2
  (about 3 KOs in a match) and it unlocks (the results screen lists it); pick it for weapon 1 (the menu fighter holds it), start a match:
  you spawn with it in hand, X swaps to the other weapon. In Training it's always allowed (X cycles Fists / Sword / Bokken).
- Tuning knobs: `Core/Gear.cs` (each `GearData`: `UnlockLevel`, `Damage`, `GuardDamage`, `IsDefault`; `Gear.Slots`), the Bokken's shape in
  `tools/weapon_blender.py` (WOOD / TSUBA colours, SORI, `section()` thickness / width, BLADE_START / END), then re-run `live()`; the
  screen's layout constants at the top of `MainMenuUI.Loadout.cs` (PoolColumns, LoTileW / LoTileH / LoTileGap).
- Not done / known limits: items and outfits have nothing but their slots (T6 / T7); the level is the client's word, like the stat
  build; an owner's weapon swap the server refused isn't rolled back (both sides use the same synced loadout, so they agree); the screen
  wasn't seen running (compile check only); a menu fighter holding a blade keeps its idle pose (the blade points forward from the
  hanging fist).

### 2026-11-29 — Overhaul T6: in-match quick inventory + the Stamina Draught
Task T6 of `docs/OVERHAUL_PLAN.md`, narrowed like T5: every T6 feature, but ONE battle item (the Stamina Draught), not the other four.
- **Data**: `GearData` item fields (`Charges`, `Cooldown`, `UseMove`, `UseTime`, `EffectAt`, `Prop`, `PropFrom` / `PropTo`,
  `StaminaRestore`); `Gear.StaminaDraught` ("stamina_draught", Lv 1, not a default: pick it in LOADOUT). `Core/ItemBelt.cs`: `Hotbar`
  (the shared numbers) and `ItemBelt` (charges per slot per life, cooldowns, `Pack` for the wire), pure so the owner predicts with the
  server's rules. `StaminaPool.Restore` (adds and ends Winded whatever the fill), `PlayerMotor.ServerRestoreStamina` (the reconcile
  tells the owner). `FightingStyles.SwitchCooldown` 1 -> 4 s.
- **Input** (`GameAction` + `GameInputBindings`): `Sword` (X, keyboard only now), `Style` (V), `Item1-3` (4 / 5 / 6), `NextWeapon`
  (`<Mouse>/scroll/up` + `/scroll/down`), `QuickMenu` (`<Gamepad>/select` only; `Button` takes a null keyboard path). All but QuickMenu
  are in Settings -> Key bindings (binding 0; the wheel can be rebound to a key, Reset brings it back). `PlayerInputReader.StickLookBlocked`
  while the radial is open.
- **Owner** (`PlayerCombat.Items.cs`, `UpdateHotbar` replaces T5's X block and T4's `UpdateStyleKey`): `HotbarFree` = can act, nothing
  wound up / barraging / busy / planted / in use, no light or heavy of ours still on its way. Weapon: the next loadout weapon at once
  (`ShowWeapon`), 0.3 s busy + `PlayerMotor.OwnerOpenUntil` (Block and Charge zeroed in the replicate: open). Style: 4 s local cooldown,
  `Technique.flourish` played at once (`PlayStrike`), attacks held `FlourishLock`. Item: `ItemBelt.TryUse` locally, planted
  (`OwnerFrozenUntil`) and open for UseTime, `PlayTechnique(drink)` + `PropVisual.Show` for PropFrom..PropTo; struck (can't act) = the
  prop goes and control comes back. Gamepad: let go of Select before `RadialHold` 0.25 s = the weapon swap; held past it = `RadialOpen`;
  the right stick past `RadialDeadzone` 0.5 picks one of 5 entries (72 deg apart clockwise from the top: style 1, style 2, item 1, 2, 3);
  let go uses it (none picked = nothing).
- **Server**: `ServerSetWeapon` (not forced) refuses a weapon outside the loadout or when `!ServerCanDraw` (stunned, a strike on its way,
  winding up, a beam charging, busy, an item in use) and tells the owner (`TargetWeaponRefused`: back to the synced weapon); accepted =
  `_serverBusyUntil` 0.24 s. `CmdSetStyle` -> `ServerSetStyle` (cooldown 4 s - 0.15 slack, `ServerHotbarFree`) -> `ServerStyleSwapped`
  (attacks held 0.28 s) or `TargetStyleRefused` (the owner's cooldown cleared). `CmdUseItem(slot)` -> `ServerUseItem`: the loadout's item,
  `ServerCanAct`, `ServerHotbarFree`, `ItemBelt.TryUse` (0.2 s cooldown slack); the `_itemCharges` SyncVar (packed) and `RpcUseItem`
  (others play the drink + flask); `ServerItemTick` at EffectAt: `ServerRestoreStamina(60)` + `RpcItemTookEffect` (`CombatFx.OnItemUsed`:
  a green flash, "+60 STAMINA" for the drinker); stunned first = `RpcItemSpilled` ("SPILLED"). Refused = `TargetItemRefused` (the
  server's charges, the use undone). `ServerResetItems` at `ServerApplyLoadout` and every `ServerRespawn` (charges per life). The owner's
  belt takes the server's charges idempotently (`SyncBelt`, also at client start: a rise = a refill, cooldowns cleared).
- **HUD** (`UI/HotbarHud.cs`, built by `GameHud` above the ability icons; hidden in touch mode): 7 slots from `PlayerStats.Loadout`: the
  weapon in hand / the style in use lit, the draw / the style cooldown / each item's cooldown as a sweep, "xN" charges (an empty item
  dimmed), green while in use, the key from the player's bindings, a Select hint when a gamepad is there. The radial: a dark ring in the
  middle of the screen with the 5 entries, the picked one lit. The style tag lost its "[V]". **Touch** (`TouchControls`): WEAPON (the
  weapon's name, the draw sweep), STYLE (the style, its cooldown), new ITEM 1-3 buttons (name, "xN", cooldown; dimmed without a charge)
  under the top-right row (`TouchActionButton.LabelFn / CooldownFn / ReadyFn`).
- **Flask** (Blender, `tools/prop_blender.py`: a lathed vial, tonic-green body with a paper band, clear neck, cork; 0.198 m tall, 5.7 cm
  wide; `live()` builds a "Props" scene in the open Blender, writes `ArtSource/Props/props.blend`, exports
  `Resources/Props/StaminaDraught.bytes` through weapon_blender.py's 'LMW1' exporter; `cleanup()` removes the scene, player.blend
  untouched). `VFX/BakedMesh.cs` (the 'LMW1' loader, now shared with `SwordVisual`) and `VFX/PropVisual.cs`: the left fist's frame like
  the sword's blade (25 % of the forearm past the wrist, z out of the thumb side tipped 0.35 along the forearm), scaled by the forearm,
  shown between two times.
- **Keys** (Blender, `PlayerRig`: `Technique.drink` 0.95 s and `Technique.flourish` 0.45 s in `TechniquePoses.BuildTechs`; `tech.drink` /
  `tech.flourish` in `attack_keys_blender.py`; side-session notes `t6-items/item_design.py`). Drink, a design (no clip drinks): the flask
  pulled from the left hip (0.14), brought to the lips neck first and level (0.30), tipped up past level with the head thrown back and the
  elbow raised out to the side, the free fist on the hip (0.40), the last of it tipped further (0.62), the arm swung down open (the flask
  tossed, 0.74, Snap), the guard (0.95). The fist, its roll, the wrist and the elbow aim were solved on the game's solver so the flask's lip
  sits on the Toon Head's mouth (head bone + (0, 0.020, 0.096)) at 0.30 / 0.40 / 0.62, the neck within 4.6 / 4.1 / 6.9 deg of the aimed
  tilt. Flourish, a design: the right fist driven into the open left palm in front of the chest with a small bow and a sink, held, the
  guard (the new style's stance takes over). Measured every 1/600 s: drink arm twist 58 deg, elbow pop 1.1 cm (the throw-down), torso
  room 22 cm; flourish 18 deg / 0.15 cm / 20 cm. Every Technique.* action round-trips exactly (`check tech`). Bench:
  `docs/bench/item-bench.html` + `.json` (`tools/item_bench.py` from `check tech / hit --dump`): the drink with the flask in the fist, the
  drink struck at 0.3 s (spilled, into the flinch), the flourish.
- Tuning knobs: `Core/Gear.cs` (the Stamina Draught: Charges 2, Cooldown 15, StaminaRestore 60, UseTime 0.95, EffectAt 0.55, PropFrom
  0.08 / PropTo 0.8), `Core/ItemBelt.cs` `Hotbar` (DrawTime 0.3, FlourishLock 0.35, RadialHold 0.25, RadialDeadzone 0.5),
  `FightingStyles.SwitchCooldown` 4, the server slacks (`PlayerCombat.Items.cs`: 0.2 s item cooldown, x0.8 busy; `PlayerStats.ServerSetStyle`:
  0.15 s), the layout constants at the top of `UI/HotbarHud.cs`, the flask's shape / colours in `tools/prop_blender.py` (PROFILE, TONIC /
  GLASS / LABEL / CORK, then re-run `live()`), the poses in `player.blend` (`t6-items/item_design.py`).
- Not done / known limits: one item only (Healing Salve, Smoke Bomb, Blink Charm, Iron Tonic not made); the weapon draw has no draw
  animation (the weapon just appears; the 0.3 s is the rule, not a pose); gamepad buttons aren't rebindable (as before); in Training X
  cycles all three weapons but the hotbar shows the loadout's two (a weapon outside it lights neither slot); a refused drink the owner
  already started plays its animation out; the sparring dummy doesn't use items; the bench page wasn't opened in a browser here (its
  script syntax-checks). Headless compile only; nothing played, not seen with the Toon Head and hair.

### 2026-11-29 — Line art on the fighter (outline, inner contours, anatomy strokes)
Owner: "lets work on adding liner art to the character model" — all three kinds, no reference ("your call").
- **Outline** (`ToonLit` / `ToonFace` Outline passes): new `_OutlineTaper` (thin on the lit side x0.6, heavy in shade x1.3, by the main
  light) and `_OutlineDistance` (width x sqrt(6 m / distance), clamped 0.45..1.3: thinner far away, a little heavier in close-ups).
  Fighters: taper 0.35 (head 0.25), distance 0.5; scenery keeps 0 (unchanged). Fighter meshes carry the hull's data in the **tangent**
  (skinned, so it turns with the bones): xyz = the normal averaged over every vertex at the same spot (0.2 mm grid; split vertices and
  part seams no longer crack the hull; opposite blade sides that cancel keep their own), w = 2 + a width factor from the bone weights
  (fingers 0.55, hands 0.75, toes 0.8). `ToonLit` uses it when w > 1.5; the head keeps tangent = +X for ToonFace
  (`Ctx.OutlineTangents`).
- **Inner contour lines** (`ToonLit.InnerLines`, `_InnerLineStrength` 0.85, hair 0.7, `_InnerLineWidth` 1.2 px at 1080p, fade by 30 m):
  4 neighbours in the camera depth + normals; ink where a neighbour's surface turns away sharply (normal difference 0.2..0.45) at about
  the same depth (within 8-14 cm) or a little in front - creases, folds, an arm pressed to the side, overlapping hair blades, the
  contacts the inverted hull misses. Silhouettes against the background stay the outline's job. The textures come from the new
  renderer feature `VFX/FighterLineInputs` (on PC_Renderer and Mobile_Renderer: asks for Depth + Normal, i.e. a DepthNormals prepass;
  on mobile that is a new extra pass) which sets the global `_FighterLineInputs` = 1; without it the shader draws none.
- **Anatomy strokes** (Blender, `tools/body_lines_blender.py`, strokes in `ArtSource/Player/body_lines.json`): traced on the base mesh
  from orthographic matcap views of its sculpt - front: collarbones, the notch, neck tendons, pec undersides, sternum, deltoid groove,
  abs (centre line + two pairs of ticks), navel, hip V-lines, kneecaps, the knee's inner / outer marks, elbow creases; back: spine
  (upper / lower), shoulder blades, lat edges, back of the knees; side: three serratus ticks. Baked to signed distances in three flat
  projections (R front, G back over |x|, y; B side over z, y; 512 x 1600, +-10 mm) -> `Resources/Bodies/BodyLines.bytes` ('LBL1' +
  rect + PNG, `Characters/BodyLineArt.cs`). The body's vertices keep their base-mesh position (+ arm weight) in **uv4**
  (`GeneratedCharacter.LineCoords`, `MeshBody`), so the strokes stay on the same skin whatever the sliders, the height and the pose;
  each projection counts where the bind normal faces it (the side one off the arms). Far away a stroke grows to ~1.2 px
  (`_LineMinPixels`) and lightens to 55 %, so the body keeps its lines at the 6 m camera. Skin only, colour (0.4, 0.19, 0.16) at 0.9.
  In the live Blender `live()` bakes and shows them on a linked copy of PlayerBody with the same projections (pose the rig: they bend
  with it); `curves()` / `save()` lay the strokes out as editable curves and write them back; `cleanup()`. player.blend is not saved.
- Tuning knobs: `SetLineArt` / `GetFaceMaterial` in `ProceduralCharacterBuilder.cs` (taper, distance, inner strength / width, line colour,
  strength, min pixels), `LineWidthFactor`, the thresholds in `ToonLit.InnerLines`, the strokes in `body_lines.json` (then `live()` or
  `blender --background --python tools/body_lines_blender.py -- bake`).
- Not done / known limits: headless compile + every ToonLit / ToonFace pass compiled for D3D and Metal; nothing played or seen in the
  game (the Blender preview shows the strokes, not the in-game outline / inner lines). Anatomy strokes are symmetric (one side draws
  both) and on the BaseMesh body only (not the old SDF body, not outfits); the trunks cover the hips' lower V. Inner-line thresholds are
  first guesses: watch for speckle on the hair and lines on the ground contact of the feet. Mobile pays for a DepthNormals prepass.
- 2026-11-29 Close combat camera (owner: "get the camera closer ... make the characters feel bigger and more solid"; compile-checked, not
  played). `ThirdPersonCamera`: free camera 3.6 m back (was 6), pivot at shoulder height 1.55 (was 1.9), shoulder 0.6, base FOV 50 set by
  the camera itself (was the scene camera's 60). Locked on: 3.4 m + 0.18 m per metre between the fighters, at most +4 (was 6 + 0.25 / m up
  to +6), the framing centre a quarter of the way to the opponent (was 0.15), looking down 6 degrees (was 10). Knobs: the fields under
  "Orbit" and "Lock-on framing" (the scene's `Arena_01` keeps distance / pivotHeight / shoulderOffset; the new fields use the code defaults).
- 2026-11-29 Stamina removed, HUD trimmed, SAO-style level (owner: "too many bars ... keep Health and Aura as well as percentage of the
  power ... we shouldnt keep the winded mechanic", then "remove stamina fully"; compile-checked, not played). **Stamina is gone**: no
  `StaminaPool`, no `Stamina` / `Winded` SyncVars, no costs on lights / heavies / skills / dash / rush / flash step / tech / sweep / spike /
  feint / barrage, no tired swings, no winded recovery or guard penalty, no perfect-dodge refund; the motor's predicted state and input
  lost `Stamina`, `StaminaIdle`, `Winded`, `Spend`; the styles lost `DashStamina` / `RushStamina` / `StaminaRegen`; the dummy no longer
  backs off to catch its breath (it still pauses between combos). The **Stamina Draught** is out of the catalog (`Gear.cs`), so the
  T6 item system has no items (old loadouts holding it get an empty slot); the `Technique.drink` pose and the `Hit.winded` pose stay keyed
  but unused. **HUD** (`GameHud`): the power gauge, the name, the HP bar with a dark slanted plate under its right end ("HP / max  LV n",
  like SAO's bar), the aura fuse and the style tag; the guard, energy, stamina and surge bars and the target's guard bar are gone (Surge's
  countdown is still the gauge's outer ring; GUARD BREAK still shows centre screen; unaffordable abilities still dim). Knobs: the
  `HPPlate` rect / `LevelText` in `GameHud.BuildPlayer`.

### 2026-11-29 — Overhaul T7: the first outfit (Turtleneck & Kung Fu Pants), modelled in Blender, with a cloth effect
Owner: "make the first outfit" from three reference pictures (a navy long-sleeved turtleneck, baggy white kung fu pants tied with a black
cloth sash and gathered at the ankles, black slip-on shoes): "a 3 piece outfit meaning shoes, pants, shirt", named after the real
clothes, "should have clothes effect". Only the headless compile was checked (owner tests by hand); nothing played or seen in Unity.
- **Blender** (`tools/outfit_blender.py`, run in the live Blender with player.blend open: `live()`, `pose("kick" | "stride" | "guard")`,
  `cleanup()`; headless `blender --background ArtSource/Player/player.blend --python tools/outfit_blender.py -- build`). Builds in a scene
  of its own ("Outfits": rest-pose copies `OF_Rig` / `OF_Body` of PlayerRig / PlayerBody, so player.blend is never touched), writes
  `ArtSource/Outfits/outfits.blend` and `Resources/Outfits/KungFu.bytes`. `OF_Body` is shown as the game draws it (no trunks, the
  covered skin left out). Every piece starts from the base body's own surface so it fits and skins like it:
  - **Turtleneck** (navy 0.12 / 0.15 / 0.38): the body's torso (from 1.03 m, tucked in the pants) and arms (to 93 % of the forearm) copied,
    lifted 6-11 mm along the normals (looser at the waist and forearm), the torso smoothed (a knit over the abs, not into them), folds
    (crumple above the cuffs, the crook of the elbow, waist blousing); the rolled collar is a loft whose rings are ray-cast onto the
    body's neck at each height (under the shirt's edge at the base, the inner wall, the roll over the top, the folded-down outer layer),
    each collar vertex above 1.79 m anchored to the body vertex under it so it follows the game's neck fit (`FitNeck`). Weights: the body's.
  - **Kung Fu Pants** (white 0.93 / 0.94 / 0.97), reworked the same day (owner: "loose in the hip when it shouldnt be", the belt
    "should also be straight and should have belt loops", "1:1", then "too inflated ... more straight"): snug over the hips and seat
    (`HIP_GAP` 0.8-1.6 cm, no pleats), then two straight wide legs measured on references 2 and 3 as shares of the hip width (0.446 m
    across the belt): `LEG_WIDTH` 0.62 at the crotch, ~0.67 from the knee down, `LEG_DEPTH` 13.5 cm half depth, flat inner walls
    `LEG_INNER_X` 1.2 cm off the middle; at the ankle a gathered cuff band (hem up to `CUFF_TOP` 16.5 cm, pleated) with the leg's
    cloth lapping over it, the hem's edge rolling in to `HEM_GAP` off the ankle. Pieces: the leg balloons (the body's legs pushed
    onto that elliptical cross-section round each leg's centre line), a seat/waist loft (`hip_loft`: rings of the body's convex
    outline, hollows bridged), a crotch panel down to `CROTCH_Y` 0.89; each voxel-remeshed alone (the remesher counts overlaps as
    outside), unioned with the MANIFOLD boolean (EXACT returns nothing here), remeshed again (`VOXEL` 11.5 mm), cut level at the waist
    (`WAIST_Y` 1.166) and at the hem (lower at the heel), the cut edges kept on their planes while smoothing; folds along the
    normals (`pants_folds`: cuff pleats, the lap over the cuff, the crumple above it, long slanted drape folds, the back of the knee).
    Weights: the leg balloons carry the body's leg weights out, the seat takes the body's own, the middle of the crotch hangs from the
    hips (0.6) and both thighs; smoothed 6 rounds. The shirt is tucked tight under the waist (`shirt_offset`, `tuck`). **Belt**
    (black, `SASH_Y0 / Y1` 1.118-1.158): a straight, level 4 cm strap (one radius per angle: the pants' widest within the strap,
    smoothed round the waist; a closed flat band 4 mm thick), a compact square knot at the front centre, two tails (27 / 24 cm) hanging
    straight down side by side (leaning out only as far as the cloth under them needs), on three cloth bones each. **Belt loops**
    (white, pants material, `BELT_LOOPS` at +-62, +-118, 180 degrees): strips over the belt, their ends tucked onto the pants.
  - The tool evaluates its remeshes in the Outfits scene's own depsgraph (`depsgraph()`; the window's scene used to decide what got
    evaluated, so a run from another scene built different meshes).
  - **Kung Fu Shoes** (black, sole dark grey): the feet puffed out (more round the toes so they melt into one toe box), voxel-remeshed
    (7.5 mm), the opening cut along `shoe_edge` (heel 10.4 cm, down to 7.5 cm over the instep, the vamp covers the toes), the rim smoothed
    onto that curve and tucked onto the foot; flat sole 4 mm under the foot.
  - Cloth bones (`cloth_bones`, `CLOTH_PARAMS` = stiffness 1/s, damping 1/s, gravity, max angle): `Cloth.ThighL/R` (on the upper legs,
    weighted up to 0.34 on the loose thigh cloth), `Cloth.ShinL/R` (on the lower legs from the knee, up to 0.62 on the shin balloon: the cuff
    stays on the ankle), `Cloth.SashL0-2 / R0-2` (the tails). Checked in Blender: a high front kick, a back kick, arms overhead + a knee raise.
  - Counts: Turtleneck 10.8k vertices, pants + belt + loops 18.7k, shoes 4.4k; 36.6k of the body's 51.7k triangles are hidden under them.
- **File** 'LOF1' (format in the tool's docstring): cloth bones, then pieces (name, slot top / bottom / feet, "covers the hips" flag, the
  body triangles hidden under it, its parts: material key, sRGB colour, kind cloth / dark, mesh with 4 bones + weights a vertex, anchors).
- **Game**: `Characters/OutfitModels.cs` loads / parses it (`EnsureLoaded` on the main thread next to `BaseBody.EnsureLoaded`; a missing
  file logs once and the fighter keeps the trunks). `CharacterRecipe.outfitModel` ("" = trunks). The builder (`BaseMesh.cs`): the body
  leaves out the hidden triangles and only emits the vertices still used (line-art coords follow); an outfit with pants drops the trunks
  and waistband; each part is its own ToonLit slot (`outfit.<key>`, Cloth / Dark), reshaped by the body sliders through its weights'
  body bones (`BaseBody.Part.BoneIndex`; the real ones incl. cloth bones in `SkinBones`), collar anchors add their body vertex's neck fit.
  Cloth bones are bones 42+ of the SkinnedMeshRenderer (`GeneratedCharacter.ClothBones / ClothHeads / ClothTips`, bind poses after the 42),
  children of their body bones; `CharacterRig` still gets the 42 only.
- **Cloth effect** (`Characters/ClothSway.cs`, `[DefaultExecutionOrder(250)]`: after the poses at 200, before the face at 300): each frame
  every cloth bone goes back to its bind rotation under its posed parent; its tip is a damped particle (fixed 120 Hz steps) pulled towards
  the animated tip (`1 - exp(-stiffness dt)`), plus gravity, kept at the bone's length and within `MaxAngle` of the pose; the bone turns
  to it. Bones that jump more than 0.75 m in a frame (respawn) snap. Visual only, nothing synced. `Strength` scales the cone (0 = rigid).
- **Gear / plumbing**: `Gear.KungFuOutfit` = "outfit.kungfu" ("Turtleneck & Kung Fu Pants", `Model` "KungFu", `Pieces` Turtleneck / Kung Fu
  Pants / Kung Fu Shoes, level 1, not a default: the Default outfit stays the trunks). `PlayerAppearance.ForPalette(palette, face, outfit)`
  and `OutfitModel(loadout)`. Match: `PlayerIdentity.OutfitModel` from the synced `PlayerStats.LoadoutCode` (rebuilds when it changes; the
  owner uses its saved loadout until the server's copy arrives, which is also what the prewarm builds). Menu: `MenuFighter.SetOutfit`
  rebuilds in the background like a face change; the LOADOUT screen sets it with the first weapon (`ShowLoadoutWeapon`).
- Test: `ProceduralCharacterTests.KungFuOutfit_ThreePiecesWithClothBones` (three pieces, cloth bones, valid weights / indices, within
  the vertex budget at slider extremes, no trunks).
- Tuning knobs: in `tools/outfit_blender.py` (then `live()`): the colours (NAVY / WHITE / SASH / SHOE / SOLE), `SHIRT_HEM`, `SLEEVE_END`,
  `shirt_offset`, the collar (`COLLAR_*`, `gap_at`, the profile in `build_collar`), `LEG_R`, `HIP_GAP`, `CROTCH_Y`, `WAIST_Y`,
  `PANTS_BOTTOM`, `LEG_WIDTH`, `LEG_DEPTH`, `CUFF_TOP`, `HEM_GAP`, `VOXEL`, `pants_folds`, `SASH_Y0 / Y1`, the knot and tails in
  `build_sash`, `BELT_LOOPS`, `shoe_edge`, `CLOTH_PARAMS` and the cloth weights
  (`shin` / `thigh` in `build_pants`). In the game: `ClothSway` (`Step`, `SnapDistance`, `Strength`).
- Not done / known limits: no Customize "Clothes" tab (the loadout's Outfit slot is the one place to pick it); pieces can't be mixed
  across outfits yet (there is one outfit); the cloth bones don't collide with the legs (a cone limit instead), and the sash heads don't
  move with the waist slider (the tails' vertices do); the shoulders bunch a little with the arms overhead (the body's own skinning);
  the anatomy line strokes are under the clothes (hidden with the skin), the inner lines draw the folds; nothing was seen in Unity.

### 2026-12-08 — Benches retired; animation quality in Blender as text; reference clips
- Owner's call: the web benches (docs/bench/, 9.2 MB, 36 files) and their tools (hit_bench_json, tech_bench, style_bench, item_bench) are deleted to cut token use. aura_blender.py export skips the bench write when the page is gone. Old notes above still name bench pages; they are history.
- attack_keys_blender.py quality <move> [--cs]: plays the move frame by frame (100 fps) through the solver port and prints, as text, the timing, per-hand strike (peak speed, windup / fast / recovery, anticipation, follow-through, arc, travel and direction), holds, and problems: POP, FLIP, SNAP (first frame of a Snap segment), TOO FAST, REACH, SLIDE. Analysis in tools/motion_quality.py (no bpy).
- tools/reference_motion_blender.py: metrics / compare <move> <clip> for Mixamo FBX or BVH clips in ArtSource/Reference/Motion/ (git-ignored), scaled to our height, faced +Z from the rest pose (toes catch mirrored axes, --turn), measured like our moves; R.show() puts a clip beside PlayerRig and a save_pre guard removes it before every save. Clips are a yardstick only, never retargeted or shipped.
- Verified headless: the right jab baked to BVH and read back as a reference compares equal to the direct measurement (timing, speeds, anticipation, direction); show() + save guard tested on a copy. Not yet tried on a real Mixamo / CMU clip.
- First findings with --cs: heavy swing and jab have Snap impact frames of 50-60 cm, fists 11-20 cm off target (REACH) and planted feet sliding 6-21 cm; worth a cleanup pass move by move.
- Workflow and checklist: docs/ANIMATION.md.

### 2026-12-08 — Touch button textures: 6 candidates
- tools/touch_buttons.py renders 6 grayscale tintable button styles (ki orb, aura flame, scouter hex, ink enso, shonen burst, martial seal) to ArtSource/UI/TouchButtons/ + preview_sheet.png
- Awaiting the owner's pick; not wired into TouchControls.cs yet (needs sprite + idle alpha ~0.9 instead of 0.4)

### 2026-12-08 — Touch buttons round 2: ink brush only
- Owner rejected 5 geometric styles; kept the ink enso idea. tools/touch_buttons.py now simulates ~110 bristles drying out at their own rates
- 3 candidates in ArtSource/UI/TouchButtons: ink_a_enso, ink_b_sumi_paper, ink_c_slash; awaiting pick, not wired into TouchControls.cs yet

### 2026-12-08 — Touch buttons: Ink Enso (A) in deep blue, wired in
- TouchControls.cs: every action button uses Resources/UI/TouchButton (ink_a_enso, grayscale, tinted); cooldown sweep is the same shape, Filled vertical; idle alpha 0.9, held = brighter + 0.93 scale
- Owner dislikes orange: palette is deep blue / indigo / azure / cyan / teal / steel
- Verified: headless compile only (0 error CS); owner tests on device

### 2026-12-08 — Touch joystick: ki core look
- Owner: joystick texture away from the ink buttons, cool and easy to see. tools/touch_joystick.py draws Resources/UI/JoystickBase/Knob/Glow.png (preview ArtSource/UI/TouchJoystick/preview.png): glowing azure ring with ticks + 4 chevrons on dark glass, glossy orb knob with a white-cyan rim and glowing core, and a glow arc that TouchJoystick rotates toward the push and fades in with push strength. Idle dims to 70%/85%; knob grows 6% while held. Compile-checked only.

### 2026-12-08 — Targeted combat plan (2026-12-08)
- Owner's rework: strikes aimed at cheek/chin/stomach/legs/back/crown, each with its own reaction and visible hit
- Mid/Low/Overhead/Back heights, normal vs down guard; reactions open follow-ups
- Plan T1-T6 in docs/TARGETED_COMBAT_PLAN.md, nothing built yet

### 2026-12-08 — Plan: duel plane replaces lock-on
- Owner dislikes the generic lock-on; chose a side-view duel camera (option 3) as a hybrid with a Step button into depth for dodges and ambushes.
- docs/DUEL_PLANE_PLAN.md: duel link (auto on hit exchange, 1v1), ~70 deg side camera, stick left/right = towards/away, down = low modifier, Step tap = sidestep / hold = roam, axis freeze + turn lag, linear vs tracking dodge triangle, Front/Flank/Back angles; D1-D6, not started.
- TARGETED_COMBAT_PLAN down guard now Block + stick down (side view); D4 needs Targeted T1.

### 2026-12-08 — Duel plane: 1v1 only
- Owner: no big crowd fights; group battles may become a separate mode later. DUEL_PLANE_PLAN D6 is now air duels only; third-player ambush and group framing dropped.

### 2026-12-08 — Duel plane: always-side camera
- Owner: in a fight the camera stays a true 90-degree side view at all times, following the player (2D anime fighter look); left/right only move forwards/back; sidestep = Step + up/down (owner's pick).
- Free 3D roam and the axis freeze are gone: hold Step = side-walk circling, the camera turns with the duel axis; dodges and flanks come from moving off the old line + turn lag. 70-degree camera question closed.

### 2026-12-08 — Duel plane D1: duel link + side camera
- Lock-on removed (Tab cycle, cube marker, behind-the-back framing). PlayerStats.Duel.cs: server-owned DuelPartnerObject SyncVar, linked when a blow lands or is blocked (1v1, moves to the new fighter), ends on KO / >20 m for 2 s / 4 s idle and >8 m; owner predicts on its own attack or Rush (1 s).
- ThirdPersonCamera: true side view in a duel (perpendicular to the axis, side kept from the start through crossovers, distance fits both fighters by FOV/aspect, no shoulder offset); free orbit otherwise.
- PlayerMotor.DuelAxisInput: stick left/right on screen = towards/away, up/down ignored (low/rising modifiers later), faces the opponent; no server rule changes.
- Melee assist + Rush: duel opponent first, else the stick's direction (camera fwd with no stick), Rush within 8 m. HUD target = duel opponent. Dummy duels its partner.
- Tab / R3 / touch LOCK now do nothing until D2 makes them Step. Compile clean; awaiting owner play test.

### 2026-12-08 — Duel camera: closer framing
- Owner: side view felt good but fighters small in empty space. duelMinDistance 4.6 -> 3.3, duelEdgeMargin 1.4 -> 0.8, new duelPivotHeight 1.2 (centres on the body's middle so feet and heads stay in). Compile clean.

### 2026-12-08 — Duel plane D2: Step and side-walk
- GameAction.LockOn renamed Step (Tab / gamepad LB / touch STEP); flash step moved to R3 on gamepad; saved Lock-on rebinds carry over (GameSettings.LoadBindings renames them).
- Tap Step = sidestep 1.8 m in 0.3 s (whole ticks, eased), 0.4 s cooldown, 8 energy (server spends it, owner won't step without it). In a duel stick up = into the screen, down / none = towards the camera, bent along the circle's chord so the gap holds; free mode = stick's side on screen. Predicted + reconciled (StepTimer/Duration/Velocity/Cooldown). Dash, flash step, a blow's lunge, knockback, stun and teleport cut it.
- Hold Step + up / down in a duel = side-walk round the opponent at walk / run speed, chord-corrected, guard dropped; left / right still towards / away. IsSideWalking exposed for D3.
- Turn lag: in a duel the fighter faces the partner's bearing from 0.3 s ago (PlayerMotor.YawDelay, ReplicateData.DuelFace/FaceYaw); own Step / side-walk faces at once. The training dummy has the lag too. Camera already turns with the axis (D1 framing), no change.
- Placeholder: sidestep uses the dash pose + dash afterimage trail. No evade window yet (D3 decides linear vs tracking). Headless compile clean; awaiting owner play test.

### 2026-12-08 — Duel plane D3: dodge triangle
- AttackMove.Tracks (linear default); tracking = every sweep + the sword's Horizontal sweep. The fists have no keyed hook yet (D5).
- Melee check queries a zone 0.6 m wider: tracking blows land in all of it (catch one Step); linear ones only in their own zone, and a fighter who stepped within 0.5 s (0.3 step + 0.2 grace) slips them: DODGE callout, afterimage, no damage. Blasts and beams are linear too.
- Stepping past a linear blow opens a 0.4 s counter window: next melee blow x1.2 (Counter style x1.35) + the Counter callout. Caught side-walking by a tracking blow: counter hit x1.2 on the walker.
- Training dummy: two new modes in the pause toggle, Throws straights (combo opener) and Throws hooks (the sweep). Headless compile clean; awaiting owner play test.

### 2026-12-08 — Duel plane D4: flank and ambush + ki sense; two-mode camera split
- Server reads each blow's side (CombatMath.BlowAngle, HitAngle in Core): flank = x2 guard drain + victim wrenched round (PlayerMotor.ServerFace); back = unblockable, no parry, x1.35 hitstun. Blasts/beams read by their path, body blows by the attacker's position.
- Callouts Flank / Back attack (attacker), Flanked / Guard turned / From behind (victim) via PlayerStats.OnAngleHit.
- Ki sense: GameHud edge rings for off-screen fighters within 25 m outside a duel; gold = strongest power, red pulse = heavy windup or beam charge.
- Targeted T1 not built: Back is its own rule for now; back-arch pose is Blender work later.
- Owner: the 2D side view is for PvP only; the RPG/world mode gets an Elden Ring-style target lock with multi-player fights in the wild. Written into DUEL_PLANE_PLAN.md as W1. Headless compile clean; awaiting owner play test.

### 2026-12-08 — Duel plane D5: keyed steps in Blender (2026-12-08)
- StepPoses in BasicMovesets.cs from Blender actions Step.* (player.blend): side/sideL, air/airL, walk, turn/turnL, cross/crossL. Keyed through the MCP on PlayerRig c.* controls; quality clean for all nine (the sidestep's quality includes the motor's 1.8 m / 0.3 s travel, new STEP_TRAVEL in attack_keys_blender.py), check round trip OK.
- Sidestep: push off in 0.02 s, glide low leaning into the step, land after the travel ends (0.30-0.37 s) with a lean back and a crouch, so feet never skate. Left variants = guard + mirror(move - guard): same orthodox stance, mirrored motion.
- PlayerProceduralAnimator.UpdateSteps: sidestep start plays side/air to the motor's side (PlayerMotor.SidestepVelocity, legs owned, no hips-keep twist); side-walk loops the lowered guard over the shuffle legs; standing in a duel, turning with the partner 25+ deg off plays turn (120+ cross), StretchTurn bends the 90/180 keys to the real angle. Sword drawn: the sidestep keeps the dash pose.
- No reference clip in ArtSource/Reference/Motion (none downloaded); keyed from the ANIMATION.md checklist. Compile check only; awaiting the owner's in-game look.

### 2026-12-08 — Duel controls: Dash sidesteps, Step runs round
- Owner's ask: Step no longer sidesteps. Dash + stick up / down in a duel = the sidestep (into / out of the screen, same move, poses and stamina); Dash left / right or none = dash / Rush as before.
- Hold Step = run round the opponent at run speed (stick up = into the screen, down or none = towards the camera). Free mode: Step does nothing.
- PlayerMotor.Update / DuelAxisInput; labels + DUEL_PLANE_PLAN.md updated. Compile check only; awaiting the owner's play test.

### 2026-12-08 — Charged punch: shoulder no longer drops in the follow-through
- Owner: in some attacks a shoulder sinks below the chest. Measured every move in Blender: in the chest's frame the shoulder cap never sinks more than ~2-4 cm (same as the guard), so it is not skinning; the charged punch's held follow-through rolled the chest 20-22 deg, tilting the shoulder line 27 deg (next worst move 11 deg).
- TorsoRoll keyed down in Blender (c.Torso): 0.16 s 12->6, 0.24 s 22->9, held 0.52 s 20->8 (the drop key follows, 10->4); tilt now 15.5 deg. quality unchanged (the existing REACH/SLIDE lines), check OK. Awaiting the owner's in-game look.

### 2026-12-08 — 2026-12-08 Targeted combat T1: zones, heights, down guard, crouch
- Owner: the stick picks the zone (up = head string, neutral = body, down = legs; Up + Heavy = slow overhead hammer) and stick down crouches; plan updated (TARGETED_COMBAT_PLAN.md: Aiming with the stick, Crouch).
- Core/HitZones.cs: HitZone / AttackHeight / GuardHeight + rules. Mid blocked by both guards, Low only by the down guard, Overhead only standing, Back by nothing. Head zones whiff over a crouch.
- AttackMove.Zone/Height on the Rush combo, charged punch, sweeps, spikes; others read the zone from the landing point. Jump-in melee on a grounded fighter = overhead (crown).
- PlayerMotor: ReplicateData.Crouch, IsCrouching, Guard; in a duel stick down (no Step) crouches and stands still, + Block = down guard. Crouch borrows the guard's dip (keyed pose in T4).
- PlayerStats.ServerApplyHit resolves zone + height, height-aware block and parry, wrong-guard / duck feedback (CombatFx callouts Low / Overhead / Duck / Whiff), zone byte in RpcHitFeedback (OnZoneHit, LastHitZone); PickReaction uses the zone.
- TrainingDummy modes: Down guard, Crouching, Switches guard. Compile check clean; not played. Next: T2 input (stick zones, crouch bind out of a duel).

### 2026-12-09 — Targeted combat T2: stick aims the zone, Crouch button
- Stick when Light / Heavy is pressed picks the zone (StrikeAim, HitZones.AimFromStick): up = head string (cheek, cheek, chin), neutral = body (stomach), down or crouching = legs low kick (Low); Light from the air = crown overhead. Sent with CmdLight / CmdHeavyRelease; server sets zone + height.
- Up + Heavy = overhead hammer (crown), min wind-up 0.45 s (HammerMinWindup); Down + Heavy or from a crouch = sweep (Block + Heavy alias kept). Sword out keeps its move zones until T6.
- Owner: Crouch is its own button in every mode: keyboard Z, gamepad D-pad down (shared with Fly down: ground = crouch, air = fly down), touch CROUCH by BLOCK; Block + stick down = down guard in every mode. Rebindable in Settings.
- Placeholder poses until T3. Headless compile clean; not played. Next: T3 strikes in Blender (effort high).

### 2026-12-09 — Targeted combat T3 (part 1): aimed strike slots with placeholder poses
- BasicMoveset gets Head (hooks + uppercut), Body, LowKick, JumpIn and Hammer slots, filled with copies of the Rush combo / charged punch (Placeholder() in BuildRush) until each is keyed in Blender.
- LightString (HitZones.StringFor) packed into the light swing byte (PackLight / UnpackLight); hammer flag in CmdHeavyCharge / RpcHeavyCharge; server queues each light hit with its aimed move.
- Compile check clean; not played. Next: key the head string, body string, low kick, jump-in and hammer in Blender (quality / check each) and replace the placeholders.

### 2026-12-16 — Animation playback fix: baked curves + inertialization (2026-12-16)
- export <move> now samples every c.* control's Blender F-curve at 60 Hz (AttackMove.Baked + KeyTimes); the game plays them through a Catmull-Rom spline (SampleBaked, Python sample_baked). Old Keys moves still play on the eased-key path. SampleFrom on a baked move = curve + (held pose - first sample) fading out by KeyTimes[1].
- quality / check measure what the game plays (Python copies of both samplers; check = C# -> action -> bake -> C# per sample). Fixed the reader choking on HitZone / AttackHeight (quality was broken since T1).
- PoseInertializer (bone-level, critically damped): the move layer switches on/off at once and the gap + its speed settle in 0.1 s (start, cancel), 0.15 s (handover to walking), 0.2 s (guard relax). Replaces the fixed _moveWeight fades. Upper-body-only blend while walking kept.
- Proof: right jab re-exported from Rush.right in player.blend (not reposed). quality right --cs before: POP 0, FLIP 0, SNAP 1 (HandR 60 cm in one frame), TOO FAST 0; after: POP 0, FLIP 0, SNAP 0, TOO FAST 2 (HandR 30 m/s, ElbowR 29 m/s at 0.03 s; peak 60 -> 30 m/s). Anticipation 6.9 -> 2.2 cm: the 0.03 s pull-back is shorter than a 60 Hz sample.
- Compile clean (batchmode). Not played; owner tests by hand. Next: key new moves in Blender with Bezier curves; the jab's impact wants a frame more of travel.

### 2026-12-16 — Charged punch redo (2026-12-16)
- New heavy from the owner's references (turned-away crouch wind-up, straight lunge, anime cheek hit), keyed headless on PlayerRig (actions Rush.windup / Rush.coiled / Rush.swing in player.blend; the MCP was not connected) and exported baked (60 Hz) into BuildRush.
- Wind-up 0.28 s: back to the opponent, deep hunched crouch, fist behind the hip, elbow down, head looking back; lead foot steps. Coiled = deeper. Swing 0.72 s: hips lead, lunge, straight right into the opponent's left cheek at Hit 0.18 (Zone CheekL), sink + hold, two-step recovery.
- quality: windup clean; swing clean except FootR SLIDE 16.6 cm (deliberate back-foot drag with the lunge). check heavy round trip OK. Compile clean. Not played.
- CLAUDE.md: key with the Blender MCP when connected, otherwise headless; no more stop-and-ask.
- Next: the cheek-impact reaction on the opponent (cheek squash face shape, head snap, hit-stop, flash) to go with this punch.

### 2026-12-16 — Charged punch: straight fist + slow punch-out (2026-12-16)
- Owner: the hand leaned back while the arm travelled, and it played too fast; wanted a straight fist and a slow punch-out on contact.
- Release re-keyed: the fist swings out round the side, then 0.11-0.22 s is keyed every 0.01 s with the elbow placed so the forearm aims at the cheek (measured: within ~10 deg from 0.12 s, 0 at contact); the fist arrives at ~8 m/s instead of easing to a stop.
- Contact moved to 0.22 s (Hit 0.22, Streak 0.08-0.30), then the fist pushes ~12 cm on through the cheek over 0.36 s as the body leans in; Length 1.08 s.
- quality: windup clean, swing clean except the deliberate back-foot drag (24 cm); check heavy OK; compile clean. Not played.
