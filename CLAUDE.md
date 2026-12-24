# CLAUDE.md

Open-world first-person game: **life simulation (about 65%) and action (35%)** in the Vara Basin, year ~2300.
**Unity 6000.6.0f1**, **URP 17.6.0**. Android (4 GB phones, 30 fps) and low-end PCs are both primary; offline single
player and private online co-op (2-8) are both core. Read `Docs/STATUS.md` first each session; the docs map is below.
The seven arenas are kept as districts and regression grounds (Desert -> Kesar, Industrial -> Tovan, Snowbound -> Himra,
Rooftop -> Aroha, Fairground -> Luma, Auger House -> story, Mars -> later planet). The level code (32 levels per arena:
roster + strict clock + objective + stars) still runs when a scene is played without the world session (editor Play,
tests, the HUD editor).

The long-form history behind every rule below (the bugs, the measurements, the reports) is in
`Docs/DESIGN_NOTES.md`, with the same section names. Read the relevant section before
changing a system it covers. Where anything disagrees with a generic Unity skill, this file wins.

## Foundation and authority (highest priority; every session follows this)

Set 2026-12-12 on Ishaan's instruction. **Every session obeys the rule catalogue. Only the rules keeper session changes
it** (or this section): the keeper is listed in `.claude/rules-keeper.json` (first: "Kesar game rulebook and CLAUDE.md
foundation", 2026-12-12) and enforced by `Tools/hooks/guard-rules-keeper.py`. Any other session that needs a rule
changed appends it to `Docs/rules/REQUESTS.md` and tells Ishaan; it never works around the guard.

1. **Precedence:** Ishaan's words in the current conversation > approved rules in `Docs/rules/catalog/` (what the game
   does) > this file (how it is built) > other docs. A disagreement between them is raised with him, never settled
   silently by a session; until he answers, the higher one stands.
2. **Game rules live only in the catalogue** (`Docs/rules/CATALOG.md` = process; `Docs/rules/RULES_INDEX.md` = generated
   view, open questions, all tunables). The keeper adds his new ideas and its own as `proposed`. Only he approves, changes the meaning of,
   disables or retires a rule; each change is a revision with a `changes` line plus a `DECISIONS.md` line. IDs are
   never reused or renumbered.
3. **Code cites rule IDs** (`// LAW-006`) in the owner system and its test; rule numbers come from the rule's
   `parameters` through data, never typed into code. One owner system per rule; others react to its events.
4. **World laws (WORLD-001..007):** designs change only through their contract, copies change per type, overrides per
   placement id, state lives on placements by stable id, empty slots get a placeholder
   (`WORLD_ARCHITECTURE.md` "Designs, placements and slots").
5. **Scope guard (PROTOTYPE-004/005):** only the first-playable list is built now; other rules are recorded, not built,
   until he has evaluated the first one or two playable versions.
6. Change rules with `python3 Tools/rules.py` (`impact ID` first, then `set`/`approve`/`retire`/`add` with `-m WHY`):
   it logs the revision, regenerates the index and undoes a refused edit. `python3 Tools/check-game-rules.py` must pass before a commit.

## Docs map (read only what the task needs)

- `Docs/STATUS.md`: done, current milestone, known issues, pending decisions, next step. Short; read first.
- `Docs/ROADMAP.md`: milestones in dependency order. `Docs/DECISIONS.md`: one dated line per decision.
- `Docs/GAME_VISION.md`: what the game is. `Docs/STORY.md`: story (all names provisional).
- `Docs/WORLD_ARCHITECTURE.md`: grid, coordinates, data layers, streaming, save v2.
- `Docs/MULTIPLAYER.md`: identities, authority, origin per client, the hard cases.
- `Docs/CHARACTERS.md`: player/NPC records, simulation tiers, Humanity, relationships. `Docs/ECONOMY.md`: money, ledger, death costs.
- `Docs/ASSET_OPTIMIZATION.md`: **project-wide asset budgets and import policies (core requirement: 4 GB phones, integrated GPUs)**.
  Every asset category, existing and future (imported, generated, AI-generated, buildings, vehicles, characters, props,
  furniture, effects, lighting), must comply; new assets before they enter a build. Never resize source textures
  destructively, never bulk-change imports outside a measured pilot. Pilot: `Docs/optimisation/` (manifest, revert).
- `Docs/CLOUD_DEVELOPMENT.md`: **heavy headless Unity work (compile, import, builds, Verify*, generation) runs on the
  Lightning Studio via `Tools/Cloud/` (sync -> job id -> `cloud-wait.sh` in the background -> `cloud-logs.sh`/`cloud-fetch.sh`)**.
  Graphics, screenshots, bakes, FPS and device benchmarks stay on the laptop. Never fall back to a heavy local job silently.
- `.claude/skills/kesar-shop-interactions/`: **the approved Kirana v3 reference for every playable Kesar shop** (pickup, basket
  put-back, self-checkout, persistence, display doors, verification trip). Use it when building or reviewing any store.
- `Docs/rules/`: subsystem rules moved out of this file (COMBAT_AND_BODY, VEHICLES_AND_GLASS, ARENAS, UI).
- `Docs/DESERT_*.md`: the desert town's own notes (Kesar's base). `Docs/PHASE1_DESIGN.md`, `VISION_2200.md`: superseded, kept for history.

## Layout

- `Assets/Scripts/Runtime/`: all gameplay code, flat, global namespace.
- `Assets/Scripts/Editor/`: editor tooling, `namespace FPSKit.EditorTools`, every file wrapped
  in `#if UNITY_EDITOR`. No `.asmdef` anywhere; the folder name is what excludes it from builds.
- Concerns are split by file, not folder. Key files: `PlayerMotor`, `Weapon`/`WeaponData`,
  `BombThrower`/`BombProjectile`/`Explosion`, `EnemyAI`/`EnemyArchetype`, `LevelManager`/`LevelSet`/
  `LevelProgress`, `GameDirector`/`GameSession`, `Wallet`/`Loadout`/`StoreCatalog`, `Campaign`/
  `CampaignData`, `LevelObjective`, `GameInput`/`ControlSettings`, `HUDController`/`HudView`,
  `UITheme`/`UIKit`, `DeviceProfile`, `TouchControls`/`MobileInput`.
- `Assets/FPSKit_Generated/`: tool output (scenes, themes, levels, enemies, store, materials,
  prefabs). All regenerable. Art from `Assets/RPG_FPS_game_assets_industrial/`.

## Generated content: edit the generator, never the output

- `FPSKitSceneBuilder` (partial across `FPSKitOpenZone/Desert/Terrain/Industrial*/Factory/
  MeshKit/Park/Volcanic/DesertLife/SnowLife/LavaField/Textures.cs`) **destroys and rebuilds** each
  arena scene. `FPSKitMenuBuilder` (+ `FPSKitDashboard.cs`) does the same for `Menu.unity`.
  Fix scenes in the builders. Same for `Build/WebGL/`: edit `Assets/WebGLTemplates/FPSKit/`.
- Scenes are **binary**: grepping them for GUIDs finds nothing. Use `AssetDatabase.GetDependencies`.
- **Five generators need a reset to take effect**: changing `Configure` in `FPSKitEnemyRoster`,
  `FPSKitLevels`, `FPSKitStore`, `FPSKitThemes`, `FPSKitCampaign` does nothing until
  `FPSKitBatch.ResetEnemyArchetypes / ResetLevelSets / ResetStore / ResetThemes / ResetCampaign`
  runs. Then **verify by reading the `.asset`** (`grep -a`), not the log. Duplicate assignments
  in one `Configure` case silently keep the later one.
- Clear builder statics at the top of the per-arena build (`BuildFromTheme`), not in the branch
  that writes them; `BuildAllThemes` runs all arenas in one process.
- Shared builder helpers must gate on the layout mode (e.g. river hole only for `openZone`).
- `NoEntry` volumes must not inherit scale/shear; put them on an unscaled object.
- Git-ignored generated scenes (the stream patch) are never kept in the tracked Build Settings: `FPSKitSceneRegistry` registers
  them for the run that uses them and hands the list back; a pre-build check refuses a base without its tiles (`VerifySceneRegistry`).
- Retuned colours leave orphan materials; `FPSKitPrune` / `FPSKitBatch.PruneMaterials -fpskitApply`.
- Previews and store renders need a graphics device: `UNITY_GRAPHICS=1 Tools/unity-batch.sh
  FPSKitBatch.BuildDashboard`, else headless writes blank fallbacks. Render through
  `RenderPipeline.SubmitRenderRequest`, submit twice, `DynamicGI.UpdateEnvironment()` first.
- To see a built arena: `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.CaptureViews
  -fpskitTheme "<Theme>" -fpskitOut Build/Views`.

## Content is data

New arena = `LevelTheme` asset (+ scene, `LevelSet`, `ArenaCatalog` entry, rebuild dashboard).
New enemy = `EnemyArchetype`. New item = `StoreCatalog` entry with a **new permanent `id`**.
New level = `LevelSet` entry. Add missing knobs to the ScriptableObject, not the builder.
Never rename serialized fields (`unlockWave` etc. keep old names on purpose).
Renaming an arena renames its save key: add the pair to `SaveMigration.CarryRenamedArenas`
(`VerifySaveRename`), or keep the key and change `displayName` as the Unknown Planet does.
Campaign order lives only in `FPSKitCampaign.ZoneOrder`; difficulty keys off that, not
`FPSKitThemes.Names`. Each arena's `enemyRoster` differs; Grunt/Runner/Marksman are in all.

## Statics and reloads (domain reload is OFF)

- Every static carrying state is cleared in a
  `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` hook on its
  class. `Wallet`, `Loadout`, `LevelProgress`, `PlayerProfile` are pure PlayerPrefs accessors
  and cache nothing: keep them that way.
- Non-serializable fields (`MaterialPropertyBlock`, `NavMeshPath`, delegates, plain classes) are
  created on demand via a null-checked property, never in `Awake` or a field initialiser.
- Play-mode tests: call `FPSKitPlayMode.SuspendStartScene()` and `SaveMigration.Apply()` in setup;
  restore every borrowed global (`Time.captureDeltaTime`, live `LevelSet` clocks) in `Detach`.

## Input

- All input via `GameInput` (Input System). Keyboard bindings come from `ControlSettings`
  (`Controls.asset`), never typed into `.inputactions`. Pad layout in `AddPadBindings` must match
  `InputPrompts.PadGlyph`. Read keys via `ControlSettings`/`GameInput`, not `Input.GetKey`.
- **Keep** `PlayerMotor.ReadMouseCounts()`'s fallback to `Input.GetAxisRaw` on an *empty* reading
  (Linux/X11 reports zero delta while locked). Hence `activeInputHandler: 2` (Both).
- Mouse controls are ignored while `MobileInput.Active` (touch 0 is also a mouse click).
- Mouse look needs `Cursor.lockState == Locked`; `HandleCursor` re-locks on play keys (not Escape).
- Escape/B = back, one press closes one thing (`OverlayPanel.AnyOpenThisFrame`).
- Aim assist: touch and stick only, never mouse; centre mass; gated on player turning/firing.
- Ishaan plays on a touchpad: hold-key-and-move-pointer is unperformable (disable-while-typing).
  Any hold-to-X control also accepts tap-to-latch.
- Sprint works in any direction and from standstill; the key alone runs forward
  (`SprintDrivesForward`, based on the key being *held*, applied after `EvaluateSprint`).

## Open world (phase 2a)

- `WorldSession` (static: in the world or not, district, banking, death cost), `WorldSave` (one versioned JSON
  in persistentDataPath, cached and cleared in its hook; atomic write; a bad file is kept as `.bad`),
  `WorldDirector` (added by LevelManager in world mode: placement from the save, autosave, respawn),
  `LevelManager.World.cs` (population: no clock, no ending; target = share of `maxAliveAtOnce` + wanted stars;
  rung on the district's ladder = kills there / `worldKillsPerRung`; rests between groups).
- **Never raise `SaveMigration.Version`**: it runs `PlayerPrefs.DeleteAll` and would erase his wallet and progress. New save
  formats migrate in their own code (`Docs/WORLD_ARCHITECTURE.md` "Save v2"), tested on isolated data first.
- **Nothing ends the world but leaving.** A death respawns at the district's way in. Never call `Finish` in world mode.
- Coins in the world are carried (`GameDirector.CoinsEarned`) and banked only through `WorldSession.BankCarried`
  at safe points: autosave, leaving, the pause menu's return (no loss), death (`DeathCashShare` lost).
- **Single player is a host.** `NetSession.StartSolo` runs a Netcode for GameObjects host on the loopback; anything
  that decides an outcome asks `NetSession.IsAuthority` (true with no network). Scene management is off.
- The menu's mission card enters the world (`MainMenuController.EnterWorld`); every district is open; ALL LEVELS is hidden.
- Check: `FPSKitBatch.VerifyWorldFlow` (borrows and restores his real save and wallet).

## Gameplay invariants

- **The clock always ends a level** (level mode only; the world has none). Never require an empty arena; no objective may change what
  ends a level (only what scores). The leash (`IsLost`) discards lost/unreachable enemies with no
  score and queues one replacement each.
- Spawns require a complete `NavMesh.CalculatePath` to the (snapped) player. Builders keep
  unreachable navmesh out: `NoStanding` (flat tops), `NoEntry` (anything with an inside),
  `SealNavMeshOutside`. Kerbs/detail go on the backdrop layer, never a NavMeshModifier.
- Stars: weighted fraction (boss weight 5+); three stars only for a full clear. `LevelProgress`
  keeps the best; unlocking is only `LevelProgress.IsUnlocked`; zones only `Campaign.ArenaUnlocked`
  (previous holder down **and** star threshold). A level/zone with stars is always open.
  "Everything unlocked" reports: check **FPSKit > Debug > Unlock All Zones** first (SessionState: this editor session only, compiled out of builds).
- Child defeated and achievements are *derived*, never stored. Rank/XP derived.
- Coins: only `Wallet` moves them, `TrySpend` refuses negatives; buy = refuse, charge, then grant.
  Banked once in `GameSession.RecordResult` (every ending passes there); not combo-multiplied.
  `LevelResult` is a struct: fill it completely before passing it anywhere.
- Upgrades are multipliers on components (`Weapon`, `BlastSpec`), **never written into
  `WeaponData`/`BombData`/`EnemyArchetype`** (shared assets). `PlayerLoadout` and
  `PlayerProgression.Apply` are absolute and idempotent.
- Enemy `stoppingDistance` is a small fixed number (0.8) in both `FPSKitSceneBuilder` and
  `FPSKitEnemySetup`; `DesiredStandOff` subtracts it. Sight casts rationed at 0.1s, staggered.
  Nothing outruns a player sprint (8.2); speed cap 1.35x.
- Bomb: flies its own solved parabola with its own gravity; indicator draws the same equation;
  clamp range from the player; flight time scales with distance; touch uses `RangeFromPitch`.
  Blast damages each `Health` once. Audible reach is `maxRange`.
- Reserve ammo is per level (`LevelSet.Level.reserveMagazines`), a runtime flag on `Weapon`. Out of rounds altogether,
  the gun drops once (`Weapon.DropForFists`, a `GroundGun`) and the fists stay up until a gun is picked up (`GunPickup`:
  `GameAction.Interact`, E / D-pad up / RELOAD reads PICK UP on touch). One gun is carried. Check: `VerifyFists`.
- **Bodies, wounds and melee** (wounds, neck wound, grab and punch, punch, the player's view, reload, eye camera, captured
  animation): `Docs/rules/COMBAT_AND_BODY.md`, read before touching them. Core: a limb hit never kills (`Hitbox.Receive`);
  never reparent anything into the enemy's Animator hierarchy in play; never slow `Time.timeScale` for hit-stop; never a boss
  for grabs, neck wounds or severing.
- **Cars, glass, impacts**: `Docs/rules/VEHICLES_AND_GLASS.md`, read before touching them. Core: vehicles and people never
  collide as solids (`PeopleDoNotCollide`); impacts are pooled, never instantiated per shot.

## Terrain and arenas

- Ground heights: always ask `GroundHeightAt`. Slopes capped at 26 degrees (a vehicle is planned).
  No sub-grid ripples in heightfields (normal maps only). Flat pads are planned before terrain;
  nearest pad wins; claim `Radius + Blend`. `PlanX`/`BuildX` stay in the same order.
- Closed rock meshes are sunk to `LowestGroundIn` their footprint; check mesh winding (a face-out
  closed shape has 100% of normals pointing away from its centroid).
- Kill volumes follow the hazard exactly; nothing standable may sit inside one.
- Per-arena rules (Industrial, Fairground, Rooftop city, Desert town, desert light, realism audit): `Docs/rules/ARENAS.md`;
  read the arena's section before changing its builder.
- `FPSKitGraphics.Apply` must never write the three tier assets; only `FPSKitQualityTiers.Ensure` does. The dynamic UI fonts are never saved
  (`FPSKitFontHygiene`), except by `Rebuild Font Assets`.
- Art-pack lookups (`Pack`) may return null; always fall back.
- Generated textures are grayscale; colour stays on the material. `_NORMALMAP` keyword required. One exception (Ishaan 2026-12-24):
  the streetlight family's shared atlas `Lib_StreetFurniture` may have coloured cells, to cut materials and draws; no other asset.

## UI

- All UI rules: `Docs/rules/UI.md`, read before UI work. Core: built in C# (`UIKit`, builders), never prefabs/UXML;
  flat, matte, one amber accent (`UITheme.asset` is the spec); a handset gets its own layout, never a scaled desktop;
  landscape only; touch sizes in millimetres; no developer logs on the player's screen.

## Platforms

- WebGL uses the `PROJECT:FPSKit` template. Touch layer is added to staged scene copies
  (`StageTouchScenes`) for WebGL and Android, never to the real scenes.
- **Never change `companyName` or `productName`** (orphans every web save). Android app id is
  validated by `ResolveApplicationId`. **INTERNET is allowed (2026-12-07, for co-op and the loopback host); offline play
  never leaves the device**: no Wi-Fi/data needed, no sign-in or server, the solo host binds `127.0.0.1` and approves only
  itself (`VerifyWorldFlow` checks it), online starts only from an explicit multiplayer choice, no analytics/telemetry/ads
  SDKs or other requests. Any other permission is a failure in `verify-apk.sh`. Data Safety answers come from a measured
  traffic audit (`MULTIPLAYER.md` "Network and privacy"), never assumed. Signing only from `FPSKIT_*` env
  vars; never commit keystores. `targetSdkVersion` is explicit.
- Quality: three tiers, chosen once then the player's. Low render scale stays 1.0.

## Verifying

Use the `verify` skill. Checks run via `Tools/unity-batch.sh FPSKitBatch.<Verify*>`:
Controls, Replay, Levels, Store, Combat, Wounds, Bomb, Flow, Terrain, Reach, Zone, Devices, Statics,
Objectives, Rosters, Touch, HudLayout, SaveRename, WorldFlow, SceneRegistry; UI kit gallery via `FPSKitUIKit.VerifyGallery`.
CONTINUE through a full quit: `Tools/continue-test.sh` (two processes). Co-op (M1.5): `FPSKitBatch.BuildNetTest`, then
`Tools/net-test.sh [--lossy]` (six player processes on the loopback, own HOME each; on the Studio as `sh:` job steps). A Linux
player: `Tools/smoke-linux.sh <FPSKit.x86_64>` (boots headless, no sockets, clean quit). `Tools/quick-compile.sh` is a
seconds-long local compile check before a Studio round, not a substitute for `CompileCheck`. Streaming: `BuildDesertStreamPatch`, then
`VerifyDesertStream` (and `MeasureDesertBaseline` for the whole desert), each in its own process.
A play-mode test measuring speed must set `Time.captureDeltaTime = 1f/60f`. Tests that exist
to prove a rule must fail with the rule deleted (hence public `ControlSettings.CanRead`,
`DeviceProfile.FormFor`). If `VerifyReach` fails by more than a few percent, read the reported
extents before changing anything.

## Realism

Judge realism by `FPSKitBatch.AuditRealism`, never a screenshot alone; unsure is UNCERTAIN. Every downloaded asset goes in
`LICENSES.md`. Details: `Docs/rules/ARENAS.md` "Realism".

## Git safety and caches

- **Never discard or overwrite uncommitted work** (git checkout/restore/reset --hard/clean/stash drop/switch -f) without first
  inspecting the affected files (`git status --short`, `git diff`) and preserving them (copy, a patch in `Build/backups/`, or
  a kept stash). Enforced by `Tools/hooks/guard-git-discard.py` (PreToolUse hook in `.claude/settings.json`): it blocks
  these commands; rerun with `FPSKIT_PRESERVED=<backup>` and the user confirms.
- Tracked files never depend on git-ignored output (see `FPSKitSceneRegistry` above); a checkout must never break a check.
- **Keep the incremental Library and shader caches**, local and on the Studio: never delete `Library/` (except the
  no-sound corruption case, with Unity closed), never use `-forceReimport` or cache-clearing flags, never sync Library.
  A cold Studio rebuild costs 14.8 min of import plus 40 min of shaders.
- Validate dependencies before expensive work: stream walks refuse in seconds without a ready patch
  (`CheckStreamPatch`, the Studio runner's stream preflight); builds refuse a bad scene list before compiling.

## Conventions

- Tags/layers are provisioned in `EnsureProjectTagsAndLayers()` only.
- Tunables: `[Header]`-grouped public fields with plain-prose `[Tooltip]`s; doc comments say why.
- `.meta` files committed and kept in sync.
- `Tools/generate-placeholder-audio.py`: save/restore `random.getstate()` around new noise clips.
- Build with no sound: suspect a corrupted `Library/` first (delete it with Unity closed).
