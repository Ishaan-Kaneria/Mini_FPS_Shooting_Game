# CLAUDE.md

Level-based FPS built on **Unity 6000.6.0f1** with the **Universal Render Pipeline** (com.unity.render-pipelines.universal 17.6.0). **Seven arenas played as a campaign**, each with a ladder of 32 levels. A level is a fixed crowd of NavMesh-driven enemies, a strict clock, an objective, and one to three stars. Clearing a level unlocks the next; clearing a zone's last level puts down the child who holds it and opens the next zone.

## Layout

Scripts live in `Assets/Scripts`, split into exactly two folders:

- `Assets/Scripts/Runtime/` — all gameplay MonoBehaviours and ScriptableObjects, flat (no subfolders), **global namespace**.
- `Assets/Scripts/Editor/` — editor-only tooling under `namespace FPSKit.EditorTools`, every file wrapped in `#if UNITY_EDITOR`. The folder name `Editor` is what keeps this code out of player builds; there are no `.asmdef` files anywhere, so moving these files breaks the build.

There is no `Core/`, `Player/`, `Weapons/`, `Enemies/` or `UI/` folder — those concerns are separated by file, not by directory:

| Concern  | Files |
|---|---|
| Player   | `PlayerMotor.cs` (CharacterController move/look/recoil/shake), `WeaponSway.cs`, `PlayerProgression.cs` (per-level rifle upgrades), `PlayerLoadout.cs` (turns what was bought into what is carried) |
| Weapons  | `Weapon.cs`, `WeaponData.cs` (ScriptableObject, `FireMode` Single/Burst/Auto), `ImpactLibrary.cs`, `TracerProjectile.cs` (flies its own tracer, so the shot outlives whoever fired it) |
| Explosives | `BombThrower.cs` (the aiming ring and the throw), `BombProjectile.cs` (flies its own solved arc), `BombAimIndicator.cs`, `Explosion.cs` (the blast, and the static that works out who it hurt), `BombData.cs` (ScriptableObject, carries `BlastSpec`) |
| Economy  | `Wallet.cs` (coins in PlayerPrefs), `Loadout.cs` (what is owned, upgraded and equipped), `StoreCatalog.cs` (ScriptableObject: stock and prices), `StorePanel.cs`, `StoreItemCard.cs`, `ConsumableData.cs`, `ConsumableBelt.cs` |
| Enemies  | `EnemyAI.cs` (NavMeshAgent, `State` Idle/Chase/Attack/Stagger/Retreat/Dead), `EnemyArchetype.cs`, `Health.cs`, `Hitbox.cs`, `RagdollController.cs`, `EnemyLimbAnimator.cs` (swings the limbs off agent velocity -- there is no AnimatorController anywhere in the project) |
| Levels   | `LevelManager.cs` — runs one level: a fixed roster, a strict clock, golden-angle ring spawns that avoid the player's view, an enemy leash that replaces what it discards, and a weighted score cut into stars. `LevelSet.cs` (ScriptableObject, one ladder per arena), `LevelResult.cs` (how a level ended), `LevelProgress.cs` (stars and unlocks in PlayerPrefs) |
| Run state | `GameDirector.cs` — score, combo, pause, end of level, return-to-dashboard, PlayerPrefs records; `GameSession.cs` (what survives a scene change), `PlayerProfile.cs` (PlayerPrefs stats) |
| Dashboard | `ArenaCard.cs`, `ArenaCatalog.cs` (ScriptableObject), `LevelSelectPanel.cs`, `LevelButton.cs` -- the rest is under Menus |
| Machinery | `MachineTravel.cs` (crane trolleys, dust devils), `MachineSpin.cs` (roof fans, pumpjack cranks), `MachineRock.cs` (pumpjack beams) -- position from the clock, no state, no collider |
| Feedback | `HUDController.cs`, `LevelResultsUI.cs` (the stars screen), `Minimap.cs` (the map in the corner), `MinimapMarker.cs`, `EnemyHealthBar.cs`, `DamageNumber.cs`, `Pickup.cs`, `TransientFlash.cs` (shrinks a spawned flash out of sight), `OneShotAudio.cs` (pooled positional one-shots), `ScrollingWater.cs` (drags the river's texture along it) |
| UI       | the touch stack: `TouchControls.cs`, `TouchButton.cs`, `TouchLookArea.cs`, `VirtualJoystick.cs`, `MobileInput.cs`, `TouchLayout.cs` (mirror, tap/hold aim, auto-fire) |
| Input    | `GameInput.cs` (Input System maps, schemes, last-used device), `InputPrompts.cs` (glyphs for keys, pads, touch), `GameSettings.cs` (the player's settings, over PlayerPrefs) |
| Menus    | `MainMenuController.cs`, `MenuTopBar.cs`, `MissionCard.cs`, `NextRewardCard.cs`, `LoadoutStrip.cs`, `LoadoutPanel.cs`, `InfoPanel.cs`, `SettingsPanel.cs`, `PlayerRank.cs` (derived rank/XP), `Missions.cs` (next level, difficulty, rewards) |
| Devices  | `ScreenInfo.cs` (the screen, simulable), `SafeAreaCanvas.cs`, `UIScaleBinder.cs`, `UINavigator.cs` / `UIFocusRing.cs` / `UIDefaultSelection.cs` (pad navigation), `UITextFloor.cs`, `UIBootstrap.cs` (applies all of it per scene), `QualityTiers.cs`, `DynamicResolution.cs` |
| Achievements | `Achievements.cs` (twenty thresholds, all derived), `PlayerStats.cs` (the lifetime counters they read), `AchievementsPanel.cs`, `AchievementRow.cs` |
| Instructions | `InstructionsPanel.cs` (written from the live bindings), `InstructionRow.cs` |
| Screens  | `OverlayPanel.cs` (the base every overlay shares), `UITheme.cs` (the theme ScriptableObject: colour, type, icon and motion tokens), `UIKit.cs` (builds the components below), `FlatRect.cs`, `FlatButton.cs`, `UITooltip.cs`/`UITooltipView.cs`, `UITabBar.cs`, `UIProgressBar.cs`, `UIStatBar.cs`, `UIToast.cs`/`UIToastStack.cs`, `DeviceProfile.cs` (reach, form, orientation), `PhoneUI.cs` (the one-line question, delegating to it) |
| Campaign | `Campaign.cs` (the player's side: identity, powers, beats read, the one gate), `CampaignData.cs` (ScriptableObject: the zones in order, the eight names, the beats), `SaveMigration.cs` (the one-time wipe), `StoryPanel.cs` (the opening and the beat cards), `DossierPanel.cs` / `DossierRow.cs` (THE LIST) |
| Objectives | `LevelObjective.cs` (the six, and the invariant that none of them may end a level) |
| Config   | `ControlSettings.cs`, `LevelTheme.cs` |

`Assets/FPSKit_Generated/` holds tool output: generated scenes, themes, `Levels/` (LevelSet assets), `Enemies/` (EnemyArchetype assets), `Store/` (the catalog plus its WeaponData, BombData and ConsumableData), materials, `Controls.asset`, `TestRifle.asset`, `ImpactLibrary.asset`, `MinimapBlip.png`, `Enemy.prefab`, `Bomb.prefab`, `Explosion.prefab`, `Pickup_*.prefab`, post-FX volume profiles. Treat everything in it as regenerable. Art comes from `Assets/RPG_FPS_game_assets_industrial/`.

## Input: the Input System, with one legacy read left

All input goes through **`GameInput`** (the Input System): a `Gameplay` action map and a `UI`
map, control schemes `Keyboard&Mouse`, `Gamepad` and `Touch`, and `GameInput.Scheme` -- the
device the player actuated last, past a threshold so a resting pad cannot flip it. Prompts
(`InputPrompts`), the focus ring, the key strip, HOW TO PLAY and the touch layer all follow
`GameInput.SchemeChanged`. This replaced the legacy `UnityEngine.Input` API in September 2026,
at Ishaan's request; the earlier "legacy only" rule is gone.

Five things about it are worth not re-deriving:

- **The keyboard bindings are written from `ControlSettings`**, not typed into an .inputactions
  file. The asset's three presets are what the instruction strip and HOW TO PLAY describe, so
  a second list of keys would be a second answer. `GameInput.Bind(controls)` rewrites them;
  `ControlSettings.Revision` says when. `ControlSettings.Held/Pressed(KeyCode)` still exist
  and read the Input System. The pad layout is fixed in `AddPadBindings` and must match
  `InputPrompts.PadGlyph`.
- **The one legacy read is `PlayerMotor.ReadMouseCounts()`'s fallback**, and it must stay.
  It prefers `Mouse.current.delta` and falls back to `Input.GetAxisRaw` **on an empty reading,
  not only on a missing package.** On Linux/X11 `Mouse.current.delta` reports zero on every
  frame the cursor is locked while the device is present and every other control on it works.
  Written as an unconditional `return`, that is a game with no mouse look at all, with nothing
  logged. It took 296 consecutive frames of `LookDeltaDegrees` at exactly zero to see. It must
  stay `GetAxisRaw` -- the smoothed axis keeps reporting after the mouse stops. That read is
  why `activeInputHandler` stays `2` (**Both**).
- **The mouse rule moved with it.** Unity maps touch 0 onto the mouse in a browser, so
  `GameInput.Held/Pressed` ignore every mouse control while `MobileInput.Active`, and a mouse
  event never switches the scheme away from touch. `VerifyInput` presses a virtual mouse to
  prove it.
- **Aim assist is for thumbs and sticks.** `TouchAimAssist.Adjust` takes a strength (the
  player's setting) and the caller decides who gets it: the touch look and the right stick,
  never the mouse. The stick look has its own deadzone and response curve (`GameInput.Shape`,
  radial, curve on magnitude only). L3 latches sprint until the stick centres; B toggles crouch.
- **Escape and B mean "back", and one press closes one thing.** `GameInput.BackPressed` is
  what every overlay closes on; `OverlayPanel.AnyOpenThisFrame` stops the pause menu under the
  settings from also resuming on the same press.

`Assets/InputSystem_Actions.inputactions` is leftover from the Unity template and is not
referenced by anything. Tests can now press real buttons: `InputSystem.AddDevice` plus
`QueueStateEvent` is how `VerifyInput` drives a pad, a DualShock, a keyboard and a mouse.

**Mouse look is gated on the pointer lock, and losing it is silent.** `PlayerMotor.HandleLook`
reads no mouse at all unless `Cursor.lockState == Locked`, and the lock is dropped
constantly by things the game does not control: Escape releases it in every browser, the
editor drops it the moment the Game view loses focus, and alt-tab drops it anywhere. What
a player sees is the keyboard still working and the mouse dead -- they can walk, they can
hold the bomb key and watch the ring sit there, and turning does nothing, with nothing
logged because nothing went wrong. Recovery used to be a left click and nothing else,
which is undiscoverable, and worse while a bomb is up because that is the one button
`Weapon` suppresses -- so the click that would have fixed it also produced no shot and no
sign it had done anything. `HandleCursor` now re-locks on any key that means "I am
playing", held rather than pressed, rate limited because WebGL only grants a lock off a
real gesture. Escape is deliberately not on that list: it is the pause key, and re-locking
the pointer on the frame the pause menu opens takes the cursor away from the menu it just
opened.

Bindings are not hard-coded: they live in the `ControlSettings` ScriptableObject (`FPSKit_Generated/Controls.asset`). What ships there is the `StandardFPS` preset — **arrows and W/A/S/D both move, left click fires, right click aims, Space jumps, Shift sprints, Ctrl/C crouch, R reloads** — and `ControlSettings.Preset` also carries `ArrowsAndMouse` and `ArrowsAndSpace` (arrows move, Space fires, double-tap Space sprints, click jumps), applied from the custom inspector. Read new keys through `ControlSettings` helpers rather than calling `Input.GetKey` with a literal `KeyCode`.

## The scene builder regenerates everything

`FPSKitSceneBuilder.cs` (~3200 lines) drives the **FPSKit** menu:

- **FPSKit > Build Scene > [Industrial Warehouse | Desert Outpost | Snowbound Station | Night Rooftop | Abandoned Fairground | Mars Colony | The Auger House]** — each calls `BuildScene(themeName)`.
- **FPSKit > Build Scene > From Selected Theme Asset** — builds from whatever `LevelTheme` is selected in the Project window, built-in or not. This is how a new arena gets made without touching code.
- **FPSKit > Build Scene > Build ALL Themes** — builds and saves one scene per theme, registering them in Build Settings so the in-game restart works.
- **FPSKit > Add Gameplay To Current Scene** — the non-destructive path: injects player, enemies, level manager, HUD, post-FX and a baked NavMesh into an existing level, leaving geometry and baked lighting alone. Refuses to run twice (bails if a `Player`-tagged object exists).

**`BuildScene` is destructive.** It calls `EditorSceneManager.NewScene(..., NewSceneMode.Single)` and constructs the entire scene from scratch — lighting, skybox, arena geometry, player rig, weapon data, enemy prefab, spawn points, baked NavMesh, level manager, HUD, results screen, post-processing — then saves over `Assets/FPSKit_Generated/Scenes/<Theme>.unity`. Any hand-tuning done in the Unity editor to a generated scene is lost on the next build.

So: **fix scene content by editing the builder, not the `.unity` file.** Hand-editing a generated scene is only appropriate for a throwaway experiment. The same applies to the generated assets it writes (`Controls.asset`, `Enemy.prefab`, themes, materials) — the builder and `FPSKitThemes` recreate or re-dirty them.

**Generated scenes are saved in binary, so you cannot grep them.** A GUID lives in one
as sixteen raw bytes rather than as the hex string a text search looks for, so grepping
the scenes for a material or a prefab finds nothing and reports it as unreferenced —
which is a very convincing way to talk yourself into deleting a whole arena. Ask
`AssetDatabase.GetDependencies` instead; it is the only answer that is true, and it is
the same one the build uses.

**The material folder grows on its own.** `FPSKitSceneBuilder.MakeMaterialAt` names a
material after its theme, its role and its colour (`DesertOutpost_Crate_8A6A44`) and
reuses the asset already at that path, which is what stops a rebuild churning every
material in the project. The cost is that retuning one colour writes a *new* material
and leaves the old one on disk forever, referenced by nothing and named closely enough
to its replacement to look deliberate. `FPSKitPrune.cs` (**FPSKit > Prune Unused
Generated Materials**, or `FPSKitBatch.PruneMaterials`, which reports and only deletes
with `-fpskitApply`) is how that is cleared; anything the builder still wants, it
recreates on the next build.

`FPSKitSceneBuilder` is partial across several files, all of them the same class: `FPSKitOpenZone.cs` (where the open-zone arena's pieces go), `FPSKitDesert.cs` (what they are made of), `FPSKitTerrain.cs` (the heightfield), `FPSKitIndustrial.cs` and `FPSKitIndustrialParts.cs` (the plant and its fittings), `FPSKitFactory.cs` (the big industrial structures -- halls, chimneys, silos, cooling towers, cranes, and what the ground is wearing), `FPSKitIndustrialDense.cs` (narrow roads, walled compounds and gates, street tunnels, and the buildings packed against the walls), `FPSKitIndustrialWorks.cs` (roof routes, walk-in warehouses, the railway siding, silo conveyors, roof fans), `FPSKitMeshKit.cs` (procedural meshes, noise, and the `Hide`/`NoStanding`/`NoEntry`/`SealNavMeshOutside`/`Mark` bookkeeping every generated object needs) and `FPSKitPark.cs` (the abandoned fairground: hollows, shafts, rides and what stands between them), `FPSKitVolcanic.cs` (the Unknown Planet's dressing: sky, cones, vents, lava), `FPSKitDesertLife.cs` (the desert's town, oasis, fields, oil field, wrecks, track and dust -- planned before the ground, built after it), `FPSKitSnowLife.cs` (Snowbound's station, pine forest, ice caves, crevasses cut as real holes in the terrain, the frozen waterfall), `FPSKitLavaField.cs` (its ground: flows, pits, and everything draped on the plain) and `FPSKitTextures.cs` (the detail maps). Splitting is not tidiness -- they share the whole rest of the builder, so a split anywhere else would mean passing half of it around.

Other editor tools: `FPSKitThemes.cs` (creates/resets `LevelTheme` assets), `FPSKitLevels.cs` (creates/resets `LevelSet` assets), `FPSKitEnemyRoster.cs` (creates/resets `EnemyArchetype` assets), `FPSKitStore.cs` (creates/resets the `StoreCatalog` and its stock), `FPSKitArtTools.cs` (**FPSKit > Art Pack Setup**), `FPSKitEnemySetup.cs` (**FPSKit > Enemy Setup**), `FPSKitMobileControls.cs` (**FPSKit > Add Mobile Touch Controls**), `ControlSettingsEditor.cs` (custom inspector with control presets), `FPSKitGraphics.cs` (the render settings that live on the pipeline asset rather than in any scene, applied alongside `EnsureProjectTagsAndLayers`), `FPSKitAudioImportPolicy.cs` (stamps import settings on a clip the moment it lands under `Assets/Audio/`).

The headless side is `FPSKitBatch.cs`, which exposes the builder and the tests as public `-executeMethod` entry points because the menu items are private. It is what `Tools/unity-batch.sh` calls, and the checks behind it are `FPSKitControlsTest.cs` (`VerifyControls`, which audits every binding in every preset for collisions and then plays a level driving each action in turn), `FPSKitPlayTest.cs` (`VerifyReplay`), `FPSKitLevelTest.cs` (`VerifyLevels`, which plays one level to a failure and then to a three-star clear), `FPSKitStoreTest.cs` (`VerifyStore`, which buys a gun and two upgrades and then checks both reached the player), `FPSKitCombatTest.cs` (`VerifyCombat`), `FPSKitBombTest.cs` (`VerifyBomb`, which sweeps the aim a degree at a time, holds the key for real and turns the view under it, throws at both ends of the range and listens), `FPSKitFlowTest.cs` (`VerifyFlow`), `FPSKitTerrainTest.cs` (`VerifyTerrain`, below), `FPSKitReachTest.cs` (`VerifyReach`, below -- the one that asks whether the navmesh an arena bakes is navmesh anything can get to) `FPSKitDeviceTest.cs` (`VerifyDevices`, which asserts every class of screen is laid out for the hands that are on it, and builds nothing) and `FPSKitStaticProbe.cs` (`VerifyStatics`, which finds statics by reflection, so a new class with one is audited without being registered anywhere), `FPSKitObjectiveTest.cs` (`VerifyObjectives`, which plays all six objectives in one session and proves an unsatisfiable one still lets the clock end the level) and `FPSKitRosterTest.cs` (`VerifyRosters`, which opens every built arena and fails if two of them field the same enemies -- no play mode, no graphics).

`FPSKitViews.cs` (`FPSKitBatch.CaptureViews`) is not a test -- it renders a built arena from fixed viewpoints to PNGs, because a generated scene is otherwise write-only from the command line: it is saved in binary so it cannot be read, its geometry is procedural so the code is not a description of the result, and every check here answers whether a level *works* rather than what it looks like. `VerifyZone` would pass just as happily on an arena whose cliffs were inside out. It needs a real graphics device:

```
UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.CaptureViews \
    -fpskitTheme "Desert Outpost" -fpskitOut Build/Views
```

Render through `RenderPipeline.SubmitRenderRequest` and submit twice, for the same two reasons the dashboard's arena previews do.

**A play-mode test that measures speed must set `Time.captureDeltaTime`.** Under
`-batchmode -nographics` the game's delta time is very nearly zero, so anything that
accumulates per frame barely moves: movement ramps at 55 m/s^2, and fifty frames worth
half a millisecond each reached 1.2 m/s against a 5.6 m/s walk. Every speed in
`VerifyControls` was measuring the batch frame rate rather than the game, and it read as
four separate product bugs. `Time.captureDeltaTime = 1f/60f` pins the step; it is a
global, so it goes back to 0 in `Detach` like every other borrowed piece of state. The
same test throws away the first third of each measurement burst, because a burst starts
at whatever speed the previous one left behind -- walking measured straight after
sprinting is a sprint.

**Sprint is not forward-only and does not need movement.** `EvaluateSprint` used to test
`moveInput.y > 0.1f`, so the sprint key did nothing at all while strafing or backing up,
and nothing while standing still. Both are now gone: any direction sprints, and holding
the key while stationary engages it so the first step out of cover is already at full
speed (`ControlSettings.sprintNeedsMovement` restores the old requirement).

**And the sprint key on its own runs forward.** Engaging a sprint with no direction key
down used to cost nothing and do nothing visible: `IsSprinting` went true, there was no
speed to apply, `PlanarSpeed01` stayed at zero, and what the player saw was a key that
works with the movement keys and is dead without them -- which reads as sprint being
broken, because from the outside it is. `PlayerMotor.SprintDrivesForward` now supplies
`(0, 1)` when the key is held and nothing else is, so the key *is* a run
(`ControlSettings.sprintDrivesForward` turns it off). Three details hold it together: a
direction key always wins, since the substitution only ever fills in for no direction at
all; it happens *after* `EvaluateSprint`, so it cannot talk itself into a sprint the
controls did not grant; and it asks for the key to be **held** rather than for
`IsSprinting`, or a double-tap-latched sprint -- the `ArrowsAndSpace` preset, where the
sprint key is also the fire key -- would become a permanent auto-run with no visible way
to stop it. The same reason `EvaluateSprint` counts a held sprint key as "moving": the
key is about to produce the movement itself, and without that the latch drops on the
frame it was taken. `VerifyControls` step 4 is the regression test, and it is the one
burst measured at the *end* of its frames rather than at its peak, because it starts at
whatever the sideways sprint before it left behind and friction sheds that in ten
frames.

`Weapon` keys its sprint FOV widen off actual speed rather than off `IsSprinting`, which
is what kept the view from pulling out while the player had not moved -- still the right
way round now that the key does move them.

**Five generators, five reset entry points, one trap.** `FPSKitBatch.ResetEnemyArchetypes`, `ResetLevelSets`, `ResetStore`, `ResetThemes` and `ResetCampaign` exist because the roster, the level ladders, the store, the themes and the campaign are all generated once and then left alone. Retuning a number in `FPSKitEnemyRoster.Configure`, `FPSKitLevels.Configure`, `FPSKitStore.Configure`, `FPSKitThemes.Configure` or `FPSKitCampaign.Configure` does **not** reach the assets the game reads until the matching reset is run. `ResetCampaign` has the widest blast radius of the five, because the campaign decides what order the arenas are played in and which of them are locked. A price or a level clock changed in code and never reset is a change that compiles, builds and ships without doing anything.

`FPSKitCombatTest` and `FPSKitLevelTest` both retune the live `LevelSet` while they run -- one lengthening the clock so the fight outlives it, the other shortening it so the test does not sit through a full level -- and both put it back in `Detach`. The set is a shared asset: a test that left level one with a four-minute clock would be a test that broke the game to pass.

## The web build has its own page

`Assets/WebGLTemplates/FPSKit/index.html` is the page a browser player actually sees, and `FPSKitBatch.ConfigureWebGL` selects it with `PlayerSettings.WebGL.template = "PROJECT:FPSKit"`. `BuildWebGL` throws if the folder is missing rather than let the build fall back to Unity's stock page, which is a 960×600 canvas in the corner of a white document titled "Unity Web Player", with no statement of the controls and an `alert()` for a loading failure.

`Build/WebGL/` is output. Editing the `index.html` in there fixes nothing past the next build — **change the template**, the same way scene fixes go in the builder rather than the `.unity` file.

The page owns what only the browser can answer: pointer/keyboard focus, suppressing the context menu over the arena, capping `devicePixelRatio` on phones, and the `(any-pointer: coarse)` test behind `Assets/Plugins/WebGL/FPSKitWebDevice.jslib`, which `WebDevice.IsTouchOnly` reads. That test exists because `Application.isMobilePlatform` on WebGL is a user-agent match an iPad fails — it has called itself a Macintosh since iPadOS 13 — so `TouchControls` would hide the on-screen controls on the one device with no other way to play.

## A touch is also a mouse click, and that was the worst bug in the game

**Unity maps touch 0 onto `KeyCode.Mouse0`** on mobile and in a browser. The default
fire binding is `Mouse0`, and `ControlSettings.Held` went straight to
`Input.GetKey` -- so on a phone the gun fired continuously while the player dragged the
move stick, and once for every tap on any button or on empty space. The legacy read
bypasses the EventSystem entirely, so it made no difference that the joystick had
swallowed the touch as far as UI was concerned. The same mapping fires the jump in the
`ArrowsAndSpace` preset, where `Mouse0` is the jump key.

It is invisible on a desktop, invisible in the editor, and it is not in the touch layer,
which is where anybody would look. `ControlSettings.Readable` now refuses mouse bindings
whenever `MobileInput.Active`: on a touch device the on-screen controls are the only
thing that speaks for touch. Keyboard bindings stay readable, because a tablet with a
keyboard should work. Desktop is untouched -- `MobileInput.Active` is false there,
including on a touchscreen laptop, which `TouchControls` deliberately does not count as
a touch device.

`ControlSettings.CanRead` is public **only** so `VerifyTouch` can assert the rule. Batch
mode has no mouse to press, so a check written against `Held` would pass identically with
the rule deleted -- which is a worse test than none.

## The on-screen controls are tuned in millimetres, not pixels

`TouchProfile` (`FPSKit_Generated/TouchProfile.asset`) holds every number the touch stack
is tuned by, for the reason `ControlSettings` is an asset: touch feel is a dozen settings
that only make sense together. `TouchMetrics` converts pixels to physical distance, and
falls back to a typical phone when `Screen.dpi` reports something impossible -- which it
does, including 0, on plenty of Android devices.

Four things in that stack are worth not re-deriving:

- **The fire button is drag-fire.** Press it and keep dragging: the trigger stays down
  while the same gesture turns the view. A phone has two thumbs, the left one moves, so
  the right one must aim *and* shoot -- and if holding fire occupies it, every fight is a
  choice between firing where the enemy was and tracking them without firing. Players
  report that as the game being unresponsive, never as a layout problem.
- **Look is corrected for screen density before it becomes degrees.** Raw pixels mean the
  same physical swipe turns twice as far on a 1440p phone as on a 720p one.
  `TouchLookArea` normalises to a reference density, so `PlayerMotor.touchSensitivity`
  and `VerifyBomb` keep working in one unit and neither has to know what a screen is.
- **Sprint comes from pushing the stick**, not from a button -- the sprint button and the
  look surface want the same thumb, so a sprint costing a button press is a sprint taken
  while unable to aim. It latches, because easing off to steer is not stopping. Button
  and stick are two sources on `MobileInput` for the same reason the two fire sources
  are: sharing one bool means whichever wrote last wins.
- **Everything hangs off `SafeAreaFitter`.** A canvas fills the panel, cutout included,
  and the pause button is anchored top-right -- which on a landscape phone is where the
  front camera is. It is also the only way out of a level.

**Aim assist is touch-only and it is not a concession.** A mouse resolves a hundredth of
a degree; a thumb moving a contact patch the size of its target resolves about one. With
no assist the player is not being tested on aim but on a motor task nobody can perform,
and that reads as the game not registering input rather than as difficulty.
`TouchAimAssist` slows the look inside a 6-degree cone -- the half nobody notices and the
half that does the work -- and adds weak adhesion toward the target, **gated on the
player already turning or firing**. Without that gate it is magnetism: the camera
creeping toward enemies while the player stands still, which feels like the game
wrestling them for control. It aims at centre mass, never the head, or it would hand out
the headshot bonus for pointing vaguely at somebody; it needs line of sight; and it is
skipped while `LookCaptured`, because those degrees move the bomb reticle rather than the
head.

`VerifyTouch` is the regression test for all of it. It builds the layer into a real arena
and fails on a missing or unwired part, on two buttons overlapping (one thumb, two
actions -- invisible in an editor where a mouse presses one pixel), and on the mouse rule
above. Until it existed the touch layer was exercised by nothing until a player had the
finished app, and a control that fails to wire does not throw or log: it produces a game
where the thumb does nothing.

## The Android build exists, and one setting in it is permanent

`FPSKitBatch.BuildAndroid` (`-buildTarget Android`) produces the App Bundle Google Play
wants, or an APK with `-fpskitApk` for a real device. Four things about it are worth not
re-deriving:

- **The touch layer is not optional, and it is not in the scenes.** `StageTouchScenes`
  copies every arena, runs `FPSKitMobileControls.AddMobileControls` into the copy, and
  builds the copies — the same trick `BuildWebGL` uses, now shared rather than written
  twice. Skip it and the game is not merely awkward on a phone: `TouchControls` switches
  `MobileInput` on because `Application.isMobilePlatform` is true, finds no joystick, no
  look area and no buttons in the scene, and the player lands in an arena unable to move,
  look or fire, with nothing logged. The copies are throwaway because a generated scene
  carrying something the builder does not put there is a half-state the next `BuildScene`
  would silently wipe.
- **The application id is refused rather than warned about.** It is the app's identity on
  Play: permanent after the first upload, unchangeable by anyone, and changing your mind
  means a new listing with no installs and no reviews. The project shipped with the URP
  template's `com.UnityTechnologies.com.unity.template.urpblank`, which is a placeholder
  *and* a claim to be Unity Technologies. `ResolveApplicationId` throws on any id
  matching `ForbiddenIdFragments`, because a warning in a build log is read after the
  upload.
- **`companyName` and `productName` must not be touched to fix that.** They are what
  Unity derives the WebGL storage path from, so renaming either orphans every browser
  player's coins, stars and purchases — the data stays in their IndexedDB and the game
  looks somewhere else for it. Only `applicationIdentifier.Android` was changed, which is
  per-platform and touches nothing on the web.
- **INTERNET permission: superseded 2026-12-07.** Until Phase 2a the game had no network
  code, so `ConfigureAndroid` sets `forceInternetPermission = false`. Phase 2a made single player
  a Netcode host on the loopback (2026-12-05), and Android requires INTERNET for any socket, even
  127.0.0.1, so Unity adds it anyway; the first cloud APK (2026-12-07) carried it. His decision
  (option A): accept it, for co-op and the loopback host, with offline play kept on the device:
  loopback-only and self-only approval (`NetSession`, checked by `VerifyWorldFlow`), online only from
  an explicit choice, no analytics/ads SDKs, Data Safety answered from a measured traffic audit.
  `verify-apk.sh` allows INTERNET and ACCESS_NETWORK_STATE and fails on anything else unexpected.

Signing comes from `FPSKIT_KEYSTORE`, `FPSKIT_KEYSTORE_PASS`, `FPSKIT_KEY_ALIAS` and
`FPSKIT_KEY_PASS` in the environment and never from the repository — this repo is public,
and a committed keystore is a signing key published to the world. `.gitignore` refuses
`*.keystore`, `*.jks`, `*.p12`, `*.pepk` and `keystore.properties` by pattern rather than
by discipline, because `git add -A` does not ask. With no key set the build is
debug-signed and says so: that installs on a device and Play rejects it.

`targetSdkVersion` is set explicitly rather than left on Automatic, which means "the
highest SDK installed" — and a preview SDK is something an editor install quietly
acquires. An app targeting one is not publishable, and the setting that caused it reads
as the sensible choice. Play's floor rises every year, so `TargetSdk` is a number to
check against the Console before a release.

## The game boots into a dashboard

`Menu.unity` is scene 0, built by `FPSKitMenuBuilder.cs` (**FPSKit > Build Dashboard**,
or `FPSKitBatch.BuildDashboard`). It is destructive in the same way the scene builder is
and fixed the same way — edit the builder, not the scene.

The loop is: dashboard → level select → arena → results → back to the dashboard, or
straight into the next level.

**An arena card opens a ladder, it does not start a run.** `MainMenuController.Choose`
opens `LevelSelectPanel` over the dashboard; only `MainMenuController.Launch` loads a
scene, and it refuses a level `LevelProgress` says is locked. The level select and the
results screen both put their choice in `GameSession` and then load, so there is one
way a level ever begins.

- **Esc or P** pause, and the same key resumes. Both, because a browser takes Escape to
  release pointer lock, so a web player pressing it gets their cursor back and no menu.
- **R is RELOAD**, never resume, and **no key leaves a level**: that is the pause menu's
  QUIT TO MENU, behind a `ConfirmDialog`. A single Q that threw a level away was one key
  from reload. `GameDirector.resumeKey`/`quitKey` are kept only so scenes that serialized
  them still load; nothing reads them during play. RESTART is `RestartRun`, which records
  the attempt first, like leaving does.
- On the results screen the same keys mean three different things -- **R** replay,
  **Space** next level, **Q** dashboard -- and `LevelResultsUI` owns them.
  `GameDirector` used to take any of its keys as "I have read this" and go back to the
  menu, which was right when the menu was the only place to go; leaving that in would
  steal two of the three.
- Q is a *scene load*, not `Application.Quit`. That is the whole fix: quitting used to
  call `Application.Quit`, which does nothing in a browser, so the HUD hid the key rather
  than admit there was nowhere to go. The dashboard's **Exit Game** button is the only
  thing left that really means "leave", and it is shown everywhere: on the web
  `GameDirector.ExitApplication` hands over to `WebDevice.Exit` and the `FPSKitExit`
  jslib export, which closes the tab where the browser allows it and otherwise replaces
  the page with a sign-off, because `Application.Quit` there just leaves a dead canvas.
  There is no longer a `CanQuit` gate — it was a leftover that nothing consulted, and
  the tooltip claiming the row was hidden in a browser described a build that never
  shipped.
- `HUDController.instructionText` is the strip across the top of the arena. It is written
  from the live bindings, never hard-coded, and hidden on a touch-only device. It lists
  the bomb and drink keys **only when the player is carrying that equipment** -- naming a
  key somebody has nothing to use it with is worse than saying nothing, because they try
  it, nothing happens, and then they distrust the rest of the strip.
- **The briefing does the teaching.** `HUDController.EquipmentHint` puts one sentence
  under the countdown at the start of a level saying that the bomb is *held* and that
  releasing it is the throw, and another naming the drink key, what it gives back and
  how many are left. Those are the least guessable controls in the game, a key listed in
  a strip is something you notice on your third run, and the briefing is the one moment
  with nothing else happening. Same rule: only for equipment being carried, and the
  drink line is built from the `ConsumableData` so a drink retuned to restore no shield
  stops claiming that it does.

**Play in the editor starts at the dashboard**, whatever scene is open. Build Settings
order only decides what a *player* boots into; the editor plays what is in the hierarchy,
so pressing Play with an arena open dropped you into that arena. `FPSKitPlayMode` sets
`playModeStartScene` from `[InitializeOnLoad]` rather than once at build time, because
Unity keeps that in gitignored per-user settings and a fresh clone would lose it. Toggle
it with **FPSKit > Play Starts At Dashboard**.

Every play-mode test therefore calls `FPSKitPlayMode.SuspendStartScene()` before entering
play mode and restores it in `Detach` — each one opens the scene it means to exercise, and
would otherwise be handed the dashboard and fail on its first assertion.

**The store is `Store.asset`, not code.** The Store button on the dashboard opens
`StorePanel` over the arenas, exactly the way an arena card opens the level select. Both
are on the canvas, both hide `MainMenuController.dashboardOnly` while they are up, and
both put back what was showing rather than switching everything on -- the result strip
only appears after a level, and Exit Game is hidden in a browser.

**The arena list is `ArenaCatalog.asset`, not code.** Adding an arena means a theme, a
built scene, a `LevelSet` and an entry in the catalog — the dashboard clones its card
template per entry at runtime, and the level select clones a tile per level, so the menu
scene never needs rebuilding for new content.

**A panel's component does not live on the panel.** `LevelSelectPanel` and
`LevelResultsUI` are on the canvas and point at a child they switch on and off. Put the
component on the object it hides and it can never be shown: the builder leaves the panel
off, so `Awake` has not run, and the first `SetActive(true)` is what finally runs it --
which switches the object straight back off. The screen then simply never opens, with
nothing logged. `HideAtLoad` says so now instead.

Four things about that screen are worth not re-deriving:

- **Build every button with `FPSKitMenuBuilder.MakeButton`.** Everything else this file
  draws is `raycastTarget = false`, because most of it is decoration and a canvas full of
  click targets is a canvas where the wrong thing gets clicked. Miss the exception on a
  `Button`'s own graphic and it is inert *silently*: it highlights nothing, receives
  nothing, and looks exactly like a button whose handler is broken. That is what Exit Game
  did. One helper owns that detail now.
  `VerifyFlow` fires a real raycast at every button and fails if one is unreachable —
  checking that a listener is attached would not have caught it, because one always was.
  Two things that test gets wrong if you write it casually: raycast at
  `rect.TransformPoint(rect.rect.center)` rather than `rect.position`, which is the pivot
  and sits on the boundary for a corner-anchored button; and give a panel a frame after
  enabling it before raycasting, because a graphic enabled this frame is not in the canvas
  yet.
- **Panels lay out in fractions of a measured box, not pixels from an edge.** The record
  panel placed its rows a fixed distance down and pinned a hint block to the bottom, which
  is fine at one window height and collides at any shorter one — "TOTAL KILLS" ran into
  the text below it. Splitting a measured box `n` ways cannot collide at any size.
- **The grid must fit vertically as well as horizontally.** A `GridLayoutGroup` neither
  clips nor scrolls; content that does not fit is simply drawn past the edge, which cut
  the descriptions off the bottom row. `FitGrid` takes the smaller of what the width
  allows and what the height allows.

- **Nothing may write `anchoredPosition` on a card.** A `GridLayoutGroup` owns that
  property on every child it places, so the hover animation doing so dragged all six
  cards onto one spot — a grid that looked like a single card with five hidden under it,
  while every structural check still counted six. `HoverCard` animates `localScale`
  instead, and `VerifyFlow` fails if two cards share a position.
- **Every clickable tile is a `HoverCard`.** `ArenaCard`, `LevelButton` and
  `StoreItemCard` share one base rather than three copies of the same twenty lines —
  the copies had already drifted to three different growth amounts nobody chose, and
  the three screens sit on top of each other, so a card that grows differently from the
  one it replaced reads as the interface being slightly unreliable. Same reasoning as
  `UIText`. A subclass overrides `ApplyHover` and calls base to add what is particular
  to it (`ArenaCard` brightens its preview), and overrides `Hoverable` to say when the
  pointer should do nothing at all — `LevelButton` returns `Unlocked`, because a locked
  tile that lights up and then does nothing reads as broken rather than as locked.
- **Cell sizes are computed, not fixed.** A fixed cell is only right at one aspect ratio:
  three 404px cards fit 16:9 and slide under the record panel at 4:3, and a browser window
  is whatever shape the player left it. Card internals are anchored as fractions for the
  same reason, and the text auto-sizes.

TMP has no closing `</alpha>` tag — `<alpha=#99>` applies from where it appears. Writing
one prints those eight characters on screen, which is what the instruction strip and the
dashboard hint both did. Use `<color=…></color>`; `VerifyFlow` checks for it.

## The desert has ground, not a floor

The open zone's ground is a heightfield, not a slab. `LevelTheme.duneHeight` is the
switch: zero leaves the flat banks the walled arenas use, and anything above it builds
`FPSKitTerrain.BuildDuneField` -- a dune field of crossed asymmetric ridge trains over
broad basins, meshed as chunks with the river cut out of it as a true hole so the
navigation bake still gets no floor over the water.

Five things about it are worth not re-deriving:

- **The angle of repose is enforced, not hoped for.** Summed sine waves overshoot
  wherever two slipfaces land on top of each other. Three separate limits care: sand
  stands at about 33 degrees, the NavMesh will not bake past `agentSlope` (45), and the
  player's `CharacterController` stops at its `slopeLimit` (50) -- and **a wheeled
  vehicle gives up long before any of them**, which is why `ReposeDegrees` is 26 and not
  a compromise with the other three. `RelaxToRepose` is thermal erosion run as thirty
  Gauss-Seidel sweeps, and a sweep moves sand one cell, so the count is a *distance*: at
  ten, the steepest ground in the arena was still on the lip of a flattened pad, because
  the relaxation had not reached that far before it stopped. That it also rounds crests
  and piles a toe at the bottom of each slipface -- which is most of what makes the field
  read as sand rather than as mathematics -- is the bonus.
- **The dune wavelength is what sets the slope, and it is deliberately short enough to
  overshoot.** A dune's gradient is its height over its length, so `duneWavelength` is
  the knob that decides whether the field survives the relaxation intact. Set long enough
  not to overshoot, it comes back as smooth swells with no crest in it. Set short, the
  primary train is cut back to exactly the repose angle -- which is what a slipface *is*,
  sand piled until it slides.
- **There are no ripples in the heightfield.** A wind ripple is a couple of metres crest
  to crest and the grid is three, so putting one in the field samples it below its own
  Nyquist rate: what comes out is not ripples but a field of hard kinks at the grid
  spacing. Invisible on foot, and under a wheel it is a surface that chatters everywhere.
  The ripples live in the sand normal map instead. `SmoothField` then takes the creases
  out of what the relaxation leaves behind -- erosion stops the instant nothing is too
  steep, so it hands back planes meeting at the limiting angle, and smooth vertex normals
  hide those creases from the eye completely but not from a collider.
- **Everything asks the terrain where the ground is.** `GroundHeightAt` is the single
  answer and every pass that places anything calls it. A rock placed at y=0 on a dune
  field is buried or hovering, and which one changes per rebuild. `BuildPlayer` asks it
  too, rather than starting the player at a fixed `y = 1`.
- **Flat ground is reserved before the terrain exists, not carved after.** A compound is
  four straight walls at right angles and there is no version of that which follows a
  hill; a boulder needs no such thing and looks better half-buried. So `BuildOpenZone`
  runs in two halves -- `PlanCrossings`/`PlanLandmarks`/`PlanOutposts`/`PlanVantages`
  choose sites and call `FlattenPad`, then the terrain is generated with those sites
  already flat in it, and only then is anything built. `PlanX` and `BuildX` have to stay
  in the same order as each other, because the second reads the list the first wrote.

The village plot bound includes the full house footprint, so no outer wall crosses from
the level pad onto the sloping dune blend. Each hamlet's pad covers its complete rectangular
ground footprint. House doors and windows carry timber sunshades to break up the plain
facades and keep the architecture suited to the desert heat.

**Two pads that must agree have to be pinned to one height, and the nearest pad wins.**
Both of those are bugs that were written first and found by `VerifyTerrain`:

- A raised deck and the foot of its own ramp were each pinned to whatever the dunes were
  doing under them. The ramp is one rigid plank between the two, so they have to be
  level; pinned separately they were two flat discs metres apart in height with a couple
  of metres of sand between them, and that sand was the steepest ground in the arena and
  the one place relaxation could not touch, because both sides of the step were held.
- Overlapping pads were applied **in turn**, each lerping the height it was handed
  towards its own target -- so the *last* pad to mention a point decided it, however far
  away that pad was. A vantage sixty metres from a bridge, planned after it and therefore
  applied after it, reached the end of the deck through the tail of its own blend and
  pulled the sand there most of the way down to deck height. The bridge then ended at a
  step no agent could climb: the navmesh stopped at the water, the far half of the level
  became unreachable, and the bridge was still standing there looking exactly right. The
  pad with the smallest `t` now wins outright.

`Tools/unity-batch.sh FPSKitBatch.VerifyTerrain` is the regression test, and it makes
three assertions that pull against each other on purpose: **relief** (the ground has to
rise and fall by enough to hide a person, or the dunes are decoration), **gradient**
(and never by more than a vehicle can climb, measured at 1.5m -- about a wheelbase), and
**chatter** (and the gradient must not jump between adjacent steps, which is the thing
smooth normals hide completely and a collider does not). It raycasts the built scene
rather than re-running the generator, so what is checked is the collider the game
actually uses. **It filters on the `Sand` tag, not on the surface normal** -- the top of
a boulder is as near-level as a dune is, so a normal test kept half the rocks in the
arena and each one contributed two enormous steps.

## Surfaces are textured, and the textures are generated

`FPSKitTextures.cs` renders tiling albedo and normal maps for sand, rock, timber, adobe,
water, concrete, metal, snow and tile into `FPSKit_Generated/Textures/`. Every generated arena was flat-shaded before
this -- one solid colour per material -- which is readable and completely scaleless: a
dune the size of a house and one the size of a stadium are the same wash of orange, and a
player walking over the second cannot tell they are moving.

- **The maps are grayscale and the colour stays on the material.** Tinting a grey detail
  map with `_BaseColor` keeps `LevelTheme` in charge of what colour an arena is, which is
  the whole point of the theme being an asset. A coloured texture would quietly override
  it and a theme retune would then do nothing.
- **They are regenerated on every build rather than cached.** The generator is a pure
  function of constants, so the PNG bytes are identical every time and git sees no change
  -- which means there is no "reset the textures" step to forget, unlike the theme,
  roster, level and store generators.
- **They are written as PNGs and imported, not created as `Texture2D` assets.** A normal
  map has to go through the importer to be encoded the way the shader unpacks it.
  `MakeDetailMaterial` must also `EnableKeyword("_NORMALMAP")`: URP's Lit shader only
  samples the map when that keyword is on, and setting the texture does not set it -- the
  map is then assigned, visible in the inspector, and doing nothing.
- **Noise for a texture has to wrap.** `TileNoise` wraps its lattice at the period. A
  texture tiled across four hundred metres shows its seam as a hard line every few
  metres, and a hard line repeated in a grid is more visible than having no texture.
- **Each surface needs its own map.** Adobe borrowed sand's, and sand's detail is wind
  ripples -- parallel, evenly spaced, all the same size -- which on a vertical wall is
  not mud brick, it is corrugated iron.
- Sand's broad warp varies ripple spacing and breaks up crests, while remaining periodic
  at tile edges so the generated detail does not seam.

`Sand` is a surface tag, provisioned in `EnsureProjectTagsAndLayers` with the rest and
carrying its own `ImpactLibrary` entry. It is the tag a player sees and hears most: every
footstep across a dune field and most bullet impacts land on it, and a round cracking off
stone where it should throw up dust is wrong in a way nobody can name and everybody
notices.

## The river is a canyon, and the fence is a fence

`FPSKitDesert.cs` owns what the open zone is made of. Three pieces of it have traps in
them:

- **The canyon's top shelf must stay on the navmesh.** The wall is built as three
  stratified bands from one shared grid of points, and `CanyonBands` splits them at row
  two rather than anywhere prettier: the bridge decks are flush with that top shelf, and
  a lip laid unwalkable over the end of a bridge cuts the crossing in half -- silently,
  because the bridge is still visibly there and the path around it still completes.
  Everything below row two is held off the bake by `NoStanding`, because the bench and
  the talus are both shallower than the agent slope and would otherwise bake as islands
  twenty metres down, inside the kill volume, for the spawner to find.
- **The lip has to sit on top of the sand it overlaps.** A heightfield can only end on a
  cell boundary and the river does not, so the terrain's edge is a staircase; the first
  two rows of the canyon profile are nearly flat, six metres wide and *above* the rim to
  cover it. Get the sign wrong and the terrain pokes back through the rock.
- **The river is sliced, and the cliffs are hidden.** The minimap draws the footprint of
  what it is given, so one four-hundred-metre cliff mesh comes back as an axis-aligned
  rectangle over a third of the map with the meander nowhere in it. The cliffs, the bed,
  the fence runs and the bridge gates are all `Hide`-den; the water is cut into slices
  that follow the bend and each one is `Mark`-ed, which is what actually tells the player
  where the river is.

**The apron stops where the terrain stops.** It used to run under the whole arena, which
was invisible under a flat floor; under a heightfield it is a sheet at y=0 cutting up
through every hollow that dips below zero. It is also built as meshes with world-space
UVs rather than as scaled cubes -- a cube's UVs run nought to one across whichever face,
so a kilometre-wide slab stretches one tile of texture across the whole kilometre, which
reads as smeared streaks all along the horizon.

**A boulder needs `NoStanding` too.** A NavMeshSurface reads any surface shallower than
the agent slope as walkable, so the dome on top of every rock, the crown of every palm
and the sheet of every tarpaulin bakes as an island nothing can path to -- harmless until
`LevelManager` samples the mesh near the player to place a spawn, finds one, and puts an
enemy on a tree.

**The kill volume is the river, not the corridor the river wanders about in.** It is a
chain of boxes following `GorgeCentreAt`, each as wide as the bed plus the foot of the
talus, with its lid two and a half metres over the water. Written as one axis-aligned box
as wide as `hazardWidth + hazardMeander * 2.5` with its lid five metres under *zero*, it
described a hundred-and-thirty-metre band of the arena rather than the water -- which was
survivable on a flat floor and lethal the moment the floor became a dune field, because a
dune field has basins in it. The sand on the western approach bottoms out thirteen metres
down, eight metres inside that lid, so four thousand square metres of ordinary walkable
sand nowhere near the river killed the player outright the instant they stepped on it.
From inside the game that is "I walked towards the river and died", with no water, no
edge and no fall anywhere in sight. `VerifyZone` now raycasts the built arena and fails if
any ground the level says is standable -- tagged `Sand`, or covered by navmesh -- is
inside the trigger.

**A mesh wound inside out does not look like a hole, and that is what makes it
expensive.** `ButteMesh` took its wall quads *around* each ring rather than *up* the wall,
so every face of every butte and every backdrop mesa pointed at its own axis. A butte is a
big closed solid, so with the near wall culled away the eye is shown the **inside of the
far wall** -- a perfectly convincing silhouette, lit backwards. What that produces is a
hill with no lit face anywhere on it, in shadow from every direction and at every time of
day, which reads as a rock in the shade and not as a rendering fault. The collider is
unaffected, so the player walks at the hillside, passes through a surface that is not
drawn, and stops dead against nothing: from inside the game they are standing in the
middle of a hill, trapped by something invisible. Ishaan's report was "this hill is the
bug, I get inside and get trapped", with a screenshot of a uniformly dark brown mound,
and that screenshot is the whole diagnosis.

`VerifyZone` measures it now rather than looking at it: for a closed shape that contains
its own centroid every face normal points away from that centroid, so counting how many do
is a direct read of the winding that needs no camera, no lighting and no opinion. Only the
genuinely closed star-shaped pieces are checked -- a fence run, a cliff band, a welded run
of boulders or a flat sheet of water has a centroid the test means nothing about, and each
of those sits somewhere between 34% and 84% while a correct butte is at 100%.

**Every rock in the arena is hollow, so every rock has to be buried.** A boulder and a
butte are both closed shells cut off flat underneath, which is exactly right on a plane:
put the cut a little below the ground and it is buried all the way round. On a dune field
the ground under a forty-metre butte varies by ten metres, so a cut pinned to the height
at the rock's *centre* stands clear of the sand downhill of it -- and the gap that leaves
is a doorway into the inside of a closed mesh. The inside of a closed mesh is not drawn at
all, because every face of it is a backface, so the player walks in through a gap they can
see, the view fills with rock at angles that correspond to nothing, and they are wedged
inside geometry that is invisible and cannot be climbed. `LowestGroundIn` is the fix:
every rock is sunk to the lowest the heightfield gets anywhere under its own footprint,
scanned cell by cell rather than round a ring of spokes -- ten spokes at half a
twenty-metre radius are eight metres apart, and a dune drops several metres in eight.
`VerifyZone` measures `bounds.min.y` against the sand at sixteen points under every rock
and fails on a gap. **Not by raycasting upwards from the sand**, which was the first
attempt and measures the wrong thing: a ray up from inside a properly buried butte leaves
through the underside of a weathering ledge seven metres up and reports seven metres of
air under a rock that is buried six metres deep.

**`BoulderMesh` is a unit icosphere, so it comes out about 2.6x whatever scale it is
given.** `BoulderSpread` is that number, and `Boulder` takes a *width* in metres because
every call site was already writing one -- a "four metre boulder" was arriving eleven
metres across, which is not cover, it is a dome, and a field of them was most of what made
this arena's rock read as lumpy blobs. A butte is the landmark; a boulder is something to
crouch behind.

**A butte's lowest weathering ledge is suppressed.** `ButteMesh` steps its rings out every
third band, which is what tells you how tall it is from across the map -- but at the foot
of a forty-metre butte that is a three-metre overhang at head height with an alcove under
it, and the player walks into what reads as a cave and is not one. The bands above eye
level say everything the bottom one did.

**The raised decks are the positions the level is meant to be fought from, and there used
to be one of them.** `PlanVantages` claimed a single circle big enough for the deck *and*
the whole run of its ramp -- about twenty-three metres, when the ramp only ever leaves in
one direction -- and gave each vantage exactly one attempt, thrown thirty-six to sixty
metres from a landmark that had already claimed twenty-five of those metres. The
arithmetic almost never came out, so nine in ten were silently dropped. The deck claims
the deck, the ramp foot claims the ramp foot, and each vantage gets ten throws; seven to
ten now land.

**The map's edge is a sand hill, not a row of rocks.** `BuildBoundary` builds one
continuous dune ridge wrapped round the arena as a square annulus: a profile that rises
out of the sand six metres inside the boundary, crests twenty metres outside it and lies
back down, so the four sides are the same function of `max(|x|, |z|)` and meet exactly
along the diagonal with no corner to get wrong. What it replaces was a row of the same
stepped butte mesh the horizon is made of, each squashed onto a footprint half as wide as
it was tall -- and a butte steps *out* every third band, which at mesa proportions is a
weathered bench and at those proportions is a flange sticking out sideways. Forty of them
in a row came out as black spikes with a head-height pocket under every flange: a hill
you cannot see, that you walk into and cannot walk back out of. **The seal moved too, and
that is half the fix** -- it used to sit a metre inside the arena boundary while the rocks
were placed on or outside it, so the player was stopped by an invisible wall standing in
open sand with the thing meant to stop them either twenty metres behind them or seven
metres out of reach. It is now at the toe of the hill: the sand is what stops you, and it
carries on rising in front of you. The outcrops on it are boulders rather than buttes,
because a boulder is round and has nothing to get caught under.

**Two things flip in that ridge's winding, not one.** The grid's axes are "outward" and
"along"; which world axis each of those is depends on which side is being built, and which
way outward points depends on the side's sign -- so a face is up when
`cross(alongStep, outwardStep).y` is positive, which is `sign > 0` on the runs that go in
x and `sign < 0` on the runs that go in z. Keyed on the sign alone, the north and south
runs came out inside out: a twenty-metre hill drawn from no angle above it, that a raycast
passes straight through, with the rocks sunk into it left hanging in the air over the
dunes. It was found by the buried-rock check above reporting nineteen metres of air under
an outcrop, not by looking at the arena -- the one side that had been photographed was one
of the two that were right.

## The industrial zone is a plant, not a yard with crates in it

`LevelTheme.industrialZone` is the third layout mode beside the walled box and the open
zone, and Industrial Warehouse is built with it at 500x500m. `FPSKitIndustrial.cs` is
the plan; `FPSKitIndustrialParts.cs` is the small fittings the art pack does not contain
-- stairs, catwalks, railings, signage; `FPSKitFactory.cs` is the big structures it does
not contain either.

A ring road, two avenues and three cross streets cut the site into 16 blocks, and each
block gets a district **by its shape** rather than at random: *power house* (a cooling
tower, its boiler hall, two stacks and a transformer compound), *works* (a production
hall with a stack and a silo bank), *tank farm* (tanks inside a chest-high bund, with a
pipe run and catwalk leaving it), *container yard* (stacked rows making lanes, a gantry
crane across them, walk-through containers as the flank) and *depot* (the low-rise
filler). Pipe bridges cross the streets between neighbouring districts.

**Mass is what an industrial site is made of, and it cannot be added as scatter.** The
pack's biggest building is a hangar about twenty-five metres long and seven high; the
site is five hundred metres square. Built from those alone -- which is what the first
version of this was -- nothing on the map is taller than a lamp post: from the ground the
whole arena is one flat horizon with small sheds dotted over it, and from the air it is a
car park with a grid painted on it. No amount of barrels and pallets fixes that, because
the problem is the silhouette. So `FPSKitFactory.cs` builds a sixty-metre production hall
with a walkable roof, forty-metre brick stacks, banks of silos, a cooling tower, gantry
cranes and pipe bridges. Truck-door corners get concrete-footed safety bollards, and
stormwater grates sit in the road gutters. The pack's sheds are demoted to the outbuildings they are
the right size for. Three rules hold that file together:

- **a hall's roof is reached by its own stairs and is meant to be fought over**, which is
  why it is flat with a parapet rather than pitched -- a pitched roof has to be held off
  the bake and can never be stood on, and a deck with chest-high cover on four sides and
  two stairs to it is the best position in the district;
- **the stairs run *along* the wall, not out from it.** A twelve-metre climb at a
  walkable pitch is nineteen metres of flight; straight out from the wall that reaches
  past the edge of the block and through whatever the district put there;
- **anything a player can walk into has two ways out.** The hall has a roller door at
  each end and a personnel door in each side wall.

**The ground is wearing something.** A uniform surface is the loudest artificial thing in
an outdoor level and the hardest to name: a quarter of a million square metres of one
tint of one texture has no near detail at all, so the eye cannot judge distance and the
site reads as a car park however many sheds are on it. `BuildYardDetail` lays kerbs
(which draw the street plan at eye level rather than only from the air), worn patches,
spills, markings and grated storm drains along straight road gutters. All of it is faded
and close in value to what it sits on -- the
first cut was saturated yellow hatching at full opacity across every junction, which was
the loudest thing in the arena from every angle, and the job of ground detail is to be
noticed without being looked at.

**A street is a corridor, not a gap between car parks.** Ishaan's next verdict was "very
empty, the roads are quite big", and it was one fact: twenty-metre carriageways between
hundred-metre yards with buildings stood in the middle, so every eye-level view was forty
metres of open asphalt. `FPSKitIndustrialDense.cs` narrows every road to ten metres of
carriageway (`CarriageHalf`; still two lanes for the car) inside the same twenty-metre tile
grid, walls every block at `CompoundLine` with gates, spans three streets with buildings the
road runs through, and packs buildings against the compound walls. Four rules hold it up:

- **Two gates on two sides, or no wall.** A walled yard is a building for navigation
  purposes: one way in is a cul-de-sac, none is an island. Gates go where the ground just
  inside is clear, and everything built afterwards keeps off the gate approaches.
- **Free ground is asked of the physics scene**, not of the claim circles -- districts
  claim almost none of what they scatter. Loose pack clutter (pallets, barrels, crates)
  gives way to a building; anything structural vetoes it.
- **The districts are compact.** The container yard used to space its boxes evenly from
  edge to edge and the depot scattered its stock over the whole block, which left no
  footprint anywhere and no yard either: the block looked empty from the ground and was
  full to anything placed later. Stacks take a band along one side; stock one laydown area.
- **Closed buildings are sealed with `SealBox`**, a world-space volume -- not `NoEntry`.

**High ground is reached by stairs, and every walkway has one at each end.** There is no
climbing in the game. Roof routes (`RoofRow`) put a stair up the yard face of the first and
last building, landing flush where the parapet is open, and bridge the roofs between; their
shells stay on the bake and `SealBox` stops a metre under the roof. Every pipe-run catwalk
now has a stair at both ends (Ishaan: "the catwalk has only one direction stairs"); the far
one is checked against the ground *past the end of the pipes*, because the deck is exactly
the pipe run's length and counting its own trestle refused all four. `VerifyReach` samples
near eye level, so it does not measure the roofs.

**Nothing on this site may shine.** The pack's concrete comes at smoothness 0.5, and with no
baked reflection anywhere in the kit, gloss reflects Unity's default grey-blue: the compound
walls read as brushed silver ("the shiny silver wall doesn't fit"). `Matte` takes it off.
The same missing reflection is why the catwalks were invisible for a different reason: they
were the transparent lattice all over, tiled so finely it mipped to nothing, so the stair
stood in plain view and the bridge it led to did not. Walkways are a solid deck on a
safety-yellow frame now. `CaptureViews` runs every particle system forward before
rendering, because particles do not simulate in edit mode and no plume had ever been seen.

**None of it is a NavMeshModifier.** Flat ground detail is kept off the bake by *layer*
-- the backdrop layer, which the NavMeshSurface already excludes and which the apron
already uses. A modifier does not exclude geometry, it marks it *Not Walkable*, so a kerb
round every road tile is an unwalkable line drawn between every carriageway and every
block: two thirds of the site came back severed from the rest, and the only symptom was a
level that quietly never ended.

Two facts out of the pack decided the whole design, and **`Map_v1.unity` is binary, so
they came from `AssetDatabase` and not from grepping it**: `Hangar_v2` and `Hangar_v3`
carry non-convex mesh colliders, so they are hollow and the player can walk inside them;
and the road set is modelled on a **20m tile grid**, so a street network is a matter of
laying tiles. `Hangar_v4` is a solid box -- a silo, not a shed.

The large production halls now have dark clerestory glazing between their wall ribs and
steel loading canopies over both vehicle doors. These break up blank wall planes and
make the open bays read as working docks; both details are visual-only on the backdrop
layer, so they do not alter the proven navigation.

Four things about it each cost a rebuild, and all four are the same failure: the change
compiled, the build reported success, and nothing happened.

- **`FPSKitThemes.Configure` does not reach the asset without `ResetThemes`.** The first
  build of this rebuilt the old 110x150 box and said it had succeeded. Same trap as the
  roster, the ladders and the store; it was caught only because the zone's own log line
  was missing from the output.
- **Fog is exponential-squared, and 0.009 was calibrated for a 110m box.** By 250m it is
  all but opaque, so on a 500m site the far half of the map is simply not there -- and
  what that reads as is an *empty* arena rather than a foggy one. 0.0032 here; the
  desert is at 0.0011.
- **The yard and the roads must not be the same surface.** Both started as the pack's
  dark asphalt, and from the air the street grid the entire layout is organised around
  was invisible: one black field with sheds round the edge. The yard is the same asphalt
  tinted pale. Do **not** floor it in the pack's concrete instead -- that asset is a
  *wall* panel with strong horizontal banding, and tiled across 500m it reads as
  corrugated iron laid flat.
- **A base colour multiplies the albedo, so it cannot brighten a dark texture.** The
  first pale yard was tinted light grey, which on asphalt at 0.15 came out at 0.10 --
  darker than it started. Brightening needs a tint above 1.

**Anything with a flat or gently curved top and no way up is kept off the bake**
(`NoStanding`): bund caps, the boundary wall, pipe runs, roof plant, **every** container
rather than only the stacked ones, and the tanks and silos. A `NavMeshSurface` takes any
surface shallower than the agent slope, which includes the top third of a cylinder --
fifteen tanks is fifteen perches the spawner can choose and nothing can path to. The
catwalk decks and the hall roofs stay bakeable on purpose, because they are reached by
stairs and are meant to be stood on.

**`NoStanding` is not enough for anything with an inside; that needs `NoEntry`.** A
modifier marks the geometry it is on, and the floor inside one of the pack's sheds is not
the shed -- it is the site's own yard slab running underneath it. So `NoStanding` takes
the roof off the bake and leaves the room: a slab of navmesh the size of a shed, walled
in on four sides, joined to nothing. `NoEntry` puts a `NavMeshModifierVolume` over the
whole footprint instead, which asks the right question -- nothing in this box is
walkable, whatever it is made of. **Every pack shed gets one, including the hollow ones**,
and that is a measurement rather than a precaution: `Hangar_v2` and `Hangar_v3` carry
non-convex colliders so a *player* can walk inside them, but their door openings do not
admit a half-metre agent. Sixteen of those were sixteen rooms the spawner could stand an
enemy in for a whole level. The interior fight belongs to the hall, whose doorways are
eleven metres wide and are checked.

**Every art-pack lookup is allowed to fail.** `Pack` returns null and warns once, and
every caller falls back to a built shape or skips that dressing, because the pack is
third-party and a project without it must still build a playable arena.

The level ladder is deliberately not retuned for the larger site: it is shared by all
seven arenas, and `maxSpawnDistanceFromPlayer` already clamps to 80m on a wide arena, so
the fight stays local to the player however big the map is.

## Baked is not the same question as reachable

A `NavMeshSurface` bakes wherever an agent fits. It never asks whether one could arrive.
So every arena is full of walkable ground joined to nothing -- the floor inside a sealed
shed, the roof of a container, the cap of a bund, the four metres of yard outside the
fence, the deck of a walkway whose stair faces the wrong way, a hollow between three
boulders.

**What that costs is a level that quietly does not end.** `LevelManager` places a spawn
by sampling the navmesh near the player; `NavMesh.SamplePosition` answers "is there
walkable ground near here", and every one of those islands says yes. The enemy arrives,
stands in a room for the rest of the round, and nothing is logged, nothing errors and
nothing moves. The player hunts an arena that sounds occupied and is not, the clock runs
out, and they are scored against kills that were never available. When the check below
was first written, **two thirds of the industrial site could not reach the player**, and
every other build check in the repo was green.

Three things answer it, at three different levels:

- **The spawner refuses it.** `LevelManager.requireReachableSpawns` makes every spawn --
  the ring around the player and the authored points both -- demand a *complete*
  `NavMesh.CalculatePath` to the player, not merely a sample. The player is snapped onto
  the mesh first, because they spend a good deal of a level off it (mid-jump, on a crate,
  on a catwalk) and a destination off the mesh would make every route incomplete and
  refuse every spawn in the level.
- **The leash discards it.** `IsWalledIn` is a fourth condition on `IsLost`, beside the
  distance, the fall and the off-mesh tests, and it catches the one none of those can:
  an enemy sealed inside a shed forty metres away is inside every other limit and will
  stand there forever. Rationed at `reachCheckInterval` with the first check offset per
  enemy, because a *failing* path query is the expensive one -- it searches the whole
  island the agent is on before it can say no.
- **The builder does not make it.** `NoStanding` for anything with a flat top and no way
  up, `NoEntry` for anything with an inside, and `SealNavMeshOutside` for the ring of
  ground beyond whatever holds the player in -- the dune field runs forty metres past the
  boundary before it fades, and the plant's yard slab runs out to the boundary wall
  behind its fence.

`Tools/unity-batch.sh FPSKitBatch.VerifyReach` is the regression test. It samples the
navmesh across every built arena and fails if more than 2% of it cannot path to the
player. Not zero, deliberately: a dead end behind a chimney and the inside of a ring of
crates are real places a real arena has, they are a few square metres each, and the
spawner already refuses them. What the threshold is for is the other kind -- a building,
a district, or everything outside a fence, which is percent rather than fractions of one.

Two things it will not catch if written casually, both of which cost a run here:

- **Sample from just above the ground, not from the sky.** The search radius is measured
  from the point given, so a probe dropped from sixty metres up finds nothing anywhere
  and the whole test passes on an empty set.
- **`NavMeshPath` must be created on demand, never in a field initialiser.** A field
  initialiser runs inside the MonoBehaviour's constructor, and Unity refuses to build one
  there: it throws `InitializeNavMeshPath is not allowed to be called from a MonoBehaviour
  constructor`, leaves the field null, and the exception is filed against the construction
  of the object rather than against anything you wrote. Every route query then throws a
  `NullReferenceException` inside the spawn coroutine, every spawn fails, and the arena
  stays empty until the clock ends it. Same rule and same symptom as `EnemyAI.Block` --
  a private property with a null check, and nothing in `Awake`.

## The map reads the level, it does not have one

`Minimap` is the square in the top-left of the HUD: the level from above, turning under
a player arrow that stays put, every live enemy on it in the colour its archetype is
wearing. `FPSKitSceneBuilder.BuildMinimap` builds the frame; everything inside it is
worked out at runtime.

**It is drawn, not rendered.** A second camera pointed at the floor is the obvious
build and the wrong one: it costs a full extra pass over the arena every frame on a
platform where the whole game has to fit in a browser tab, and what it produces is a
top-down photograph of grey boxes on a grey floor. Instead `ScanStructures` walks the
scene once, keeps the footprint of everything solid, and redraws those footprints as
flat quads — a few dozen of them, tone-separated into walls and cover by height.

That is also what makes it work in a level the kit never built. There is no plan of the
arena anywhere, so **a rebuilt arena cannot disagree with its map**, and
**FPSKit > Add Gameplay To Current Scene** drops it into somebody else's level correct
on the first frame. Four things fall out of that and are worth not re-deriving:

- **Footprints come from local bounds through the transform, never from world bounds.**
  A world bounding box is axis aligned, so a cover wall laid at forty-five degrees comes
  back as a square twice its size — and half of what the builder places is turned.
- **A stack of crates is one shape from above.** Three cubes on the same square metre
  are three identical quads, and the arena is built out of stacks: collapsing them
  (`Covered`) is most of the difference between a map and a field of speckle. The other
  half is `minStructureSize`, measured on the *long* side so a thin cover wall survives
  and a crate does not.
- **Actors are never scenery.** The structure sweep happens once, so an enemy standing
  in it would be baked into the map as a wall for the rest of the level. Anything with a
  `Health` or a `Pickup` above it is skipped and drawn live instead.
- **Nothing it draws is clickable.** The pause menu and the results screen are on the
  same canvas; every quad it makes has `raycastTarget` off, the same rule as
  `FPSKitMenuBuilder`.

**`MinimapMarker` is the seam.** Geometry can say how tall something is and not what it
is, so a river is a grey box and so is the bridge over it. Drop the component on an
object and the map draws it the component's way — colour, footprint or pip, and a draw
order so a bridge lands on top of its water — skipping every filter above. A new kind of
terrain is a marker, not a branch in the minimap.

**The projection is the part to be careful with.** Unity turns `+Z` into
`(sin y, cos y)`, so the rotation that puts the player's forward at the top of the map
is by the yaw itself and not by its negative. Get that sign wrong and the map is correct
whenever the player faces a cardinal direction and mirrored the rest of the time, which
is very easy not to notice. `FPSKitLevelTest` is the regression test: with the level
full, it projects every nearby enemy from first principles — how far along the player's
right, how far along their forward — and fails if a pip is more than four pixels from
where that says it should be. It is written with dot products rather than with the sine
and cosine the component uses, because a test that repeated the formula would repeat the
mistake with it. It also fails a map drawing nothing, which otherwise looks exactly like
a map that works.

## Content is data, not code

Three ScriptableObject types are the extension points, and all three exist so that adding content never means editing the builder:

- **A new arena is a `LevelTheme` asset.** Duplicate one in `FPSKit_Generated/Themes/`, retune it, select it, then **FPSKit > Build Scene > From Selected Theme Asset**. The six named menu entries are just shortcuts to the built-in assets. Re-run **FPSKit > Build Dashboard** afterwards so it gets a card and a preview.
- **A new enemy is an `EnemyArchetype` asset.** Duplicate one in `FPSKit_Generated/Enemies/`, change the numbers, add it to the LevelManager's roster. There is one base `Enemy.prefab`; an archetype is *stamped onto* an instance at spawn (stats, scale, colour via `MaterialPropertyBlock`, behaviour, score, drops). `EnemyArchetype.Role` decides whether it joins the normal mix, counts as an elite, or is drawn only for boss levels. Its `unlockWave` / `weightGrowthPerWave` / `retireWave` fields are difficulty *steps* now, not wave numbers -- the names are kept because renaming a serialized field silently drops the value out of every asset already written with the old one.
- **A new gun, bomb or supply is an entry in the `StoreCatalog`.** The stock lives in `FPSKit_Generated/Store/`: a `WeaponData` per gun, a `BombData` per explosive, a `ConsumableData` per supply, and one catalog that prices them. Duplicate an asset, add an entry with a **new, permanent `id`** -- ownership and upgrade level are filed under it, so renaming one forgets every purchase of that item -- and the store clones a card for it at runtime.
- **A new level is an entry in a `LevelSet`.** The ladders live in `FPSKit_Generated/Levels/`, one asset per arena, each a plain list. Add an entry in the Inspector and re-run **FPSKit > Build Dashboard** so the arena card picks up the new count; the level select clones a tile per entry at runtime, so nothing needs rebuilding for the tiles themselves.

When adding either, prefer a new asset over a new branch in the builder. If a knob genuinely does not exist yet, add it to the ScriptableObject — not to `FPSKitSceneBuilder`.

## Domain reload is OFF — every static needs a reset hook

`ProjectSettings/EditorSettings.asset` has `m_EnterPlayModeOptionsEnabled: 1` and `m_EnterPlayModeOptions: 3`, which is `DisableDomainReload | DisableSceneReload`. Entering play mode is fast, and **no C# static is ever reset between play sessions.**

That makes a specific bug class very easy to write and very hard to spot: the game works the first time you press Play and is dead the second, while every compile and build check still passes. A gate left false, a cached singleton pointing at a destroyed object, a shutdown flag set by the `OnApplicationQuit` that fires when play mode exits.

So: **any static field that carries state must be cleared in a `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` hook on its own class.** That hook runs before the first scene loads on every play session, with or without a domain reload. The classes that currently own one are `PlayerMotor`, `GameDirector`, `GameSession`, `DamageNumber`, `EnemyHealthBar`, `MobileInput` and `OneShotAudio`. `Time.timeScale` is not a static but persists the same way, and `GameDirector` resets it in the same hook.

`Wallet`, `Loadout`, `LevelProgress` and `PlayerProfile` are static and deliberately have **no** hook, because they hold no state: every one of them is a set of accessors straight over PlayerPrefs, so there is nothing cached to go stale between sessions. That is the reason they are written that way and not merely a convenience -- a cached balance would be one more thing to clear, and the one nobody would think to.

`Tools/unity-batch.sh FPSKitBatch.VerifyReplay` is the regression test: it plays two real sessions back to back, ends the first on a scored level (the messiest state a player can leave -- frozen clock, no input, free cursor), and fails if the second does not start clean.

### The sibling trap: non-serializable fields after a mid-play reload

Statics are one half. The other is that **`ScriptChangesDuringPlayOptions` is unset**, so it sits at its default *Recompile And Continue Playing* — edit any script while play mode is running and Unity reloads the domain underneath the running game **without re-running `Awake`**.

Unity's reload backup carries a field across only if its *type* is serializable, and it does this for private fields too. So a partial survival is the normal outcome:

| Field | Survives a mid-play reload |
|---|---|
| `Renderer[]`, `Color[]`, `float`, any `UnityEngine.Object` reference | yes |
| `MaterialPropertyBlock`, `Coroutine`, `Action`, any plain C# class | **no — comes back `null`** |

That asymmetry is what makes it dangerous: a method guarded on the fields that survive runs anyway and hands the null one to Unity. `EnemyAI.SetFlash` did exactly this and threw `ArgumentNullException: dest` out of `Renderer.GetPropertyBlock`, once per renderer per frame, for the rest of the session.

So: **anything whose type Unity cannot serialize must be created on demand, not assigned once in `Awake`.** `EnemyAI.Block` and `EnemyHealthBar.Block` are the pattern — a private property with a null check, and `Awake` left out of it entirely so the property is the only thing that can create it.

### The editor sibling: a builder static leaking from one arena into the next

The same rule applies one layer up, and it is easier to miss because no play session
is involved. `FPSKitBatch.BuildAllThemes` builds six arenas in a single editor process,
so every static in the builder carries whatever the *previous* arena left in it.

The heightfield is the one that bit. `_ground` is cleared by `ResetTerrain`, and the two
layout modes that build terrain — the open zone and the industrial zone — both call it on
their way in. A walled box calls neither, because it has no terrain to build. But it does
read one: `BuildPlayer` asks `GroundHeightAt(0, 0)` where to stand the player, and with
the desert's dunes still loaded that answer is the desert's spawn hollow, twelve metres
below a floor that is at zero. **Four of the six arenas shipped with the player buried
under them**, in exactly the order `BuildAllThemes` runs.

Every check in the repo passed. The scene builds, the navmesh bakes, `VerifyReach` found
navmesh within its twenty-metre tolerance and was satisfied. The only symptom anywhere
was that the dashboard's card for those four arenas came back as a band of bare sky —
which is what you see from under a floor, and reads as a preview camera that needs
tuning rather than as a level with its player inside the ground.

So `BuildFromTheme` calls `ResetTerrain` itself, where **every** arena passes, rather
than leaving it to the two that use it. That is the general shape: clear a builder static
at the top of the per-arena build, not in the branch that happens to write it.

`VerifyReach` now asks the question directly before it asks any navigation one — it
raycasts down from the spawn and fails if there is no collider within 3.5 m, and prints
what the player is standing on for each arena, so "Floor", "Dune" and
"Road_set_v1_b_floor" are visible in a passing run rather than only in a failing one.
A tolerance is the wrong instrument for this: thirteen metres of error sat comfortably
inside the old one.

## Enemies fight back, and the fight is legible

Three rules hold the combat model together. They are cheap to break by retuning one
number in isolation, so they are written down.

**Reach has to be shared with the brake.** A `NavMeshAgent` stops a full
`stoppingDistance` short of its destination. Sending a melee enemy to a point "just
inside its attack range" therefore parks it that much *outside* the range, the attack
check never passes, and the whole level gathers around the player and does nothing --
silently, with no error and every build check green. `EnemyAI.DesiredStandOff` now
subtracts the brake before choosing a destination, and the prefab's `stoppingDistance`
is 0.8 rather than 1.5 so there is less of it to pay for. **It is a small fixed number
in both places that set it** -- `FPSKitSceneBuilder` and `FPSKitEnemySetup` -- and never
derived from the attack range, which is the same bug wearing a formula: at `range * 0.7`
a 2.2m melee reach keeps 0.66m to stand in and a 25m rifle keeps none, so
`DesiredStandOff` returns zero, `preferredRangedDistance` stops meaning anything, and
the shooter settles wherever 17.5m of braking put it. `VerifyCombat` only fights the
builder's prefab, so the setup tool is the copy that can drift unnoticed. `VerifyCombat` is the
regression test: it stands the player inside an enemy's reach and fails if nothing hits.

**A shooter is not only a shooter.** `EnemyAI.meleeRange` makes an armed enemy swing
the rifle at anything in its face, because a shot traced from the eyes at a body
standing inside the muzzle misses forever -- so without it, closing the distance is the
safest place on the map. `rangedDamageMultiplier` is the counterweight: a shot is worth
well under a swing across the whole roster, since a crowd that can reach you from
anywhere is not the fight a crowd that must close is.

**Reacting to being shot happens on three scales.** A light hit is a flinch (movement
stops for `flinchDuration`, the next attack is pushed back by `flinchAttackDelay`), rate
limited by `flinchCooldown` -- without that floor a held trigger at 600rpm lands a
flinch every tenth of a second and the reaction becomes a stunlock. A hit at or above
`staggerThreshold` staggers and costs the attack outright. Sustained fire fills a
suppression bucket and sends the enemy looking for cover (`State.Retreat`), on a
cooldown, and switched off entirely for bosses and armoured variants.

**Seeing you is rationed; noticing you is not.** `CanSeeTarget` is the one thing every
enemy does on every frame, and its third test is a physics cast -- forty enemies at
sixty frames a second is thousands of casts a second on a platform that has to fit in a
browser tab, for an answer that changes when somebody walks behind a crate. So the cast
runs at `EnemyAI.sightCheckInterval` (0.1s) and the answer is held between casts, with
the first one seeded at a random offset in `Awake` so a level's worth of enemies does
not all cast on the same frame and turn the saving into a stutter. The range and
field-of-view tests are still made every frame, because they are arithmetic and because
a failure has to clear the cache rather than leave a stale `true` behind it -- what this
must never do is delay the cast that *first* sees the player. The field-of-view test is
also skipped outright once `_hasAlerted`, which is almost the whole of a fight: written
as `angle > fov && !_hasAlerted` it reads the same and computes an arc cosine per enemy
per frame to throw the answer away.

Speed is read against the player, who walks at 5.6 m/s and sprints at 8.2. Nothing in
the roster outruns a sprint and only the two rushers beat a walk: disengaging has to
stay possible or positioning stops being something the player can do. The base agent is
3.2 m/s and `FPSKitLevels` caps a level's `speedMultiplier` at 1.35.

`EnemyAI` publishes `LastReactionTime`, `LastReactionLocal` and `LastReactionStrength`,
and `EnemyLimbAnimator` reads them each frame to throw the body along the bullet. They
are plain values rather than an event on purpose -- an imported character with a real
Animator ignores them, and three floats survive a mid-play domain reload where a
subscription would not.

## Where a round lands changes what it does

Added 2026-09-26 at Ishaan's request: enemies that look, move, bleed, sound and die like
bodies rather than capsules. His calls: blood heavy but no dismemberment (with a Settings
switch), limb wounds that change the fight, scaled by how strong the enemy is, voices mixed
by type (soldiers human, heavies and the two generic bosses creature; the Augers are people
and stay human). He then said he has no Asset Store soldier and to keep and improve the
built one; bodies stay until the level ends; the synthesised voices were "very bad".

**The body.** `BuildEnemyPrefab` builds a segmented soldier: hips, knees, shoulders, elbows
and a neck are real pivots. What is drawn is a lofted mesh per segment (`FPSKitSoldier`:
tapered thighs, calves, deltoids, a chest broader than the waist, a jawed head); what is hit
is a plain primitive underneath with its renderer removed (`HideUnder`, `Hitbox.visual`
points the stain at the drawn mesh). Gear is tagged Metal so the archetype colour stays on
the clothes and skin. Kit named `Kit_<Human|Creature|Elite|Boss>_` is switched per archetype
in `EnemyArchetype.Dress`. The uniform is the archetype colour muted toward drab
(`UniformColor`) over a camo weave; skin is a real tone picked per soldier, a pallor for
creatures, which also walk hunched. Every segment has a `Hitbox` with a
`BodyPart`; the part rides on `DamageInfo.part`. The rifle hangs off the torso, is aimed by
`EnemyLimbAnimator.PoseWeapon`, and the hands reach its two grips by two-bone IK
(`ReachFor`). It used to ride the right arm, which pointed forward only with both arms held
out straight: a mannequin with a gun between its hands.

**Wounds are behaviour** (`EnemyWounds`). Per-part damage as a fraction of max health; past
`limpAt` a leg limps, past `crawlAt` (or two limping legs) it crawls, past `disarmAt` the gun
arm drops the rifle (a real object) and `EnemyAI.Disarm` turns it melee. Every threshold is
stretched by `EnemyArchetype.woundResistance` (0-1, set per archetype in `FPSKitEnemyRoster`).
A boss never crawls and never drops its weapon. A headshot is lethal to a Standard, to an
Elite only with its shield down, never to a Boss (which is staggered instead); the lethality
is done in `Hitbox.Receive` by raising the damage, so the kill passes through Damaged/Died
like any other. Wounds only ever slow or loosen an enemy -- the sprint rule is untouched.

**Blood** (`BloodFX`, `EnemyGore`, assets from `FPSKitGore`). One spray and one mist particle
system per level, emitted into by code; splats are a ring of quads capped per quality tier;
wounds are quads on the nearest evenly-scaled ancestor of the hit segment; limbs darken via
`EnemyAI.Stain` (written into the rest colours, or the wind-up flash washes it off). Blood
materials must have `_BlendModePreserveSpecular` off: URP's default keeps specular where
alpha is zero and every splat drew a pale square of sky. Keep their smoothness low (0.3) for
the same reason, or flat pools come out lilac. `GameSettings.Blood` off leaves a grey puff.

**Corpses stay.** `Health.destroyOnDeath` is off on the built enemy: bodies lie where they
fell until the scene changes, frozen and stripped of behaviours and (below High) shadows by
`EnemyDeath.Rest`. Pools are a separate ring from splats (`BloodFX.Pools`, never recycled
within a level's roster) and spread for about a minute, front-loaded.

**Death** (`EnemyDeath`). Built at the moment of death, not kept kinematic: a rigidbody per
segment and CharacterJoints with a body's limits, made in the *built* pose (limits are
measured from the pose a joint is created in) then put back. `Classify` picks the fall:
headshot drops, blast throws, a burst over `heavyShare` blows back, a leg shot buckles,
otherwise doubles over or staggers back. Corpses freeze after `settleTime`, sink before
`Health.destroyDelay` (12s), and only a tier's budget simulate at once. A rigged character's
`RagdollController` uses the same `Classify`/`Blow`.

**Voices** (`EnemyVoice`, `VoiceBank`). Recordings, all CC0 from OpenGameArt: "Male
Grunt/Yelling sounds" (HaelDB), "grunts of male death and pain" (thebardofblasphemy, split
into segments), "80 CC0 creature SFX" (rubberduck, played at `VoiceBank.Set.pitch` 0.72).
A formant synth was tried first and rejected. Files are `<human|creature>_<slot>_NN.wav|ogg`
in `Assets/Audio/SFX/Voice`; `FPSKitGore.GetOrCreateVoiceBank` finds them by name.
Gunfire is recorded too (`Assets/Audio/SFX/Recorded`, The Free Firearm Sound Library, CC0):
AR-15 for rifles, Mossberg for shotguns, PPSh for SMGs (picked by pellets / rpm in
`StampWeaponFeedback`), AK-47 for enemies. The voice has
its own AudioSource: a per-enemy pitch on the shared one bent the gunshots.

**The Asset Store model** goes through Enemy Setup as before. `BuildFromTheme` now keeps a
prefab with an Animator and only upgrades it (adding wounds, blood, voice); rebuilding the
built soldier over an imported character is what it used to do.

**Every enemy is a person (2026-09-26, later the same day).** Ishaan heard the creature
growls as "evil voices and disturbing noise" and asked for every enemy to be a human soldier
in voice and look: every archetype is `EnemyVoice.Kind.Human`, the creature clips and the
moaning hunt clips are gone (hunting is the alert shouts, rarely), and the Creature slot
of the bank plays the same people at 0.9 pitch. The Kit_Creature parts remain in the prefab
but nothing wears them. Enemies are built at 1.1 scale.

**The player's hands, reload and strike.** Hands are lofted (`BuildGunHands`, `HandPart`):
a glove closed round the grip, a cupped hand under the handguard, forearms as thick as a
sleeved arm and long enough that their ends never swing into frame. The reload is drawn
in `Weapon.ReloadPose` (turn to show the side, magazine out, left hand down for it, fresh
one up and seated, bolt kick), with three recorded clips on `WeaponData` placed on the same
beats (`MagOutAt`, `MagInAt`, `BoltAt`) by `ReloadRoutine`. The punch is a rifle-butt strike
(his choice): `MeleeStrike.AnimateButt` turns and drives the rifle through
`Weapon.HandsRotation`/`HandsOffset`; the forearms counter-rotate at the wrist
(`Weapon._forearms`) so they keep running back to the shoulders while the gun turns. See
it with `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.CaptureViewModel`, which pins
`Time.captureDeltaTime` -- a batch frame can be longer than the whole strike.

Checks: `VerifyWounds` (the rules above, in an empty scene). Pictures:
`UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.CaptureEnemies -fpskitOut Build/Enemies`.
Enemy-only rebuild: `FPSKitBatch.RebuildEnemy` (scenes hold the prefab by GUID).

## Coins are earned in a level and spent between them

`Wallet` is the only thing that moves coins, and `Wallet.TrySpend` is the only thing
that can lower the balance -- it refuses rather than going negative. Every purchase in
`StorePanel` is the same three steps in the same order: refuse if it is not for sale,
take the money, *then* record it in `Loadout`. Granting first and charging afterwards is
how a shop hands out an item to somebody who could not pay for it.

Coins accrue on `GameDirector` during a level and are banked once, in
`GameSession.RecordResult`. That is deliberate on both ends:

- **Not per kill.** Banking as you go would let a player farm a level to the last enemy,
  quit, and repeat. The clock exists so a level has an ending, and the payout is part of
  the ending.
- **Every ending pays.** Cleared, timed out, died and walked out all route through
  `RecordResult`, so there is one line that can pay and no way for a new ending to be
  added later that silently pays nothing. An abandoned level pays for the kills only --
  no star bonus, no score bonus.

A headshot is worth extra coins as well as extra score, and coins are **not** multiplied
by the combo. The combo is the scoreboard's reward for pushing; making it the wallet's
as well would mean a good chain is worth several minutes of ordinary play, and every
price in the store would have to be written for the chain rather than for the game.

The prices in `FPSKitStore.Configure` and the rates on `GameDirector` are one pair. At
three coins a kill, sixty a star and a point-based bonus, a well-played level pays
roughly three hundred and the whole catalogue is near fifty of them. Moving either half
without the other is what turns a shop into a grind or a free lunch.

**`LevelResult` is a struct, so everything downstream gets a copy.** The level-end coin
bonus is therefore awarded by `LevelManager` *before* it builds the result --
`GameDirector.AwardLevelCoins` exists only so that it can be. Written the obvious way,
with `ReportLevelFinished` filling the coins into the result it was handed, the wallet
and the dashboard were paid correctly while the results screen -- which is handed the
*manager's* copy through the `LevelFinished` event -- showed nothing at all. Anything
that has to appear in a result must be in it before it is passed anywhere.

## Upgrades escalate, and one of them never stops

`StoreCatalog.UpgradeCurve` is `base * growth^level`, held on the entry rather than in
code, so nothing upgradeable can quietly invent its own escalation. Guns and bombs cap
at five levels; **health is uncapped on purpose** and is the one thing a stuck player can
always put coins into, so being stuck on a level is never a wall with nothing to do about
it. The 1.45 growth is what stops that being a free pass.

Nothing bought is ever written into a `WeaponData` or a `BombData`. Those are single
shared ScriptableObjects, so a bonus stored there would survive quitting the game and
compound on every restart -- the same rule `PlayerProgression` has always followed. A
gun's upgrades become multipliers on the `Weapon` component; a bomb's become a
`BlastSpec` the thrower resolves on the way out.

`PlayerLoadout` is the seam. It reads `Loadout`, equips the gun, arms the bomb, fills the
belt, resizes the health pool, and then calls `PlayerProgression.Apply`, which multiplies
the *bought* upgrades by the *level* curve. Both calls are absolute and idempotent,
because which of the two `Start` methods Unity runs first is not defined.

## The bomb lands where the ring says, in the time the arc was drawn for

`BombThrower` puts a ring on the ground at the blast radius and a dotted arc to it, and
the throw is solved to arrive in exactly the time `BombData.FlightTimeFor` gives for that
distance. Five things make that a promise rather than a hope:

- **The bomb flies its own parabola.** `v = (target - p0)/t - ½gt²`, integrated by hand
  and swept against the world between frames. A Rigidbody clipping a crate would land
  somewhere else and blame the physics engine.
- **`BombAimIndicator` draws the same equation**, so the dotted line cannot disagree with
  where the bomb actually goes. It is handed the flight time rather than reading it, and
  so is `BombProjectile.Launch`, because the thrower is the one that chose it.
- **`BombThrower.Throw` clamps into range**, including for a caller that hands in a point
  of its own. Measured from the *player*, which is the frame the ring and the HUD readout
  use -- clamping against the throw origin instead is clamping against the muzzle, the
  better part of a metre further forward, which moved a landing point the ring had
  already placed exactly on the limit.
- **The flight time scales with the distance.** `fallTime` is the far end, `minFallTime`
  the near one. A flat second for every throw meant a six-metre lob -- the panic throw,
  the one you make with something already in your face -- spent as long in the air as one
  sent across the whole arena.
- **Gravity is the bomb's own**, several times the world's -- `BombData.gravityScale`.
  The horizontal speed is fixed by the distance and the time, so the only thing left to
  choose is height, and under real gravity a one-second throw peaks about a metre up and
  flies flat into the first crate in the way. This was not a theory: the store test found
  it, with a thirty-metre throw that hurt nobody.

**Tap the key, do not hold it -- and the reason is not preference.** A laptop touchpad
stops reporting motion while a key is held. That is libinput's *disable-while-typing*,
it is on by default on GNOME and most desktops, and it applies system wide. So
"hold this key and move the pointer" is a gesture the majority of laptop players cannot
physically perform: the key goes down, the touchpad goes dead, and the game looks
frozen. Nothing in the game can detect it -- Unity is simply handed no mouse motion, and
every reading inside the process stays perfectly healthy while the player sees a dead
mouse. This cost six rounds of debugging to find, in the game, where it was never going
to be.

So `BombThrower.PumpAim` accepts both. Tap the key and the ring latches open with
nothing held down; tap again to throw. Hold it and releasing throws, as before.
`tapToLatch` is the window that separates them. `VerifyBomb` drives `PumpAim` directly
rather than going through `Update`, because batch mode cannot synthesise a legacy key
press and a rule about *when* a key was released is exactly the kind written once and
never exercised again. Any new hold-to-do-something control needs the same treatment.

**The mouse moves a cursor, not the player's head.** Holding the key hands the look to
`BombThrower` through `PlayerMotor.LookCaptured`: the motor still measures the mouse and
publishes `LookDeltaDegrees`, but stops applying it to the view, and the thrower spends
those same degrees moving a reticle across the screen instead. The bomb goes where the
reticle points -- `ResolveLanding` traces `ScreenPointToRay(AimScreenPoint)` rather than
the camera's forward -- and pushing the reticle into the edge of the screen turns the
view by the leftover, so nothing is out of reach.

Borrowing the look rather than reading the mouse directly is what keeps this component
ignorant of which input backend is live, keeps one sensitivity setting governing both
the head and the cursor, and makes the cursor work for a player on the keyboard look
keys. Degrees become pixels through the camera's own field of view, read every frame
because aiming down sights changes it, so the cursor lands on whatever the crosshair
would have been pointing at had the view turned instead.

**Aiming it by turning your whole body reads as the mouse having stopped working.** That
was the original build and it is worth writing down, because every measurement of it
came back healthy: the view turned, the ring followed, the geometry was exact, and the
player's report was "I can't move my mouse to place the bomb". The control was doing
precisely what it was written to do and that was the defect. A thrown explosive wants
"put it there", not "face it".

**The pitch mapping is the touch path.** A phone has no pointer to move, so
`UsingCursor` is false whenever `MobileInput.Active` is, and the ring's distance comes
from how far below the horizon the player is looking. `RangeFromPitch` maps that evenly.
It must not go back to tracing the camera forward onto the floor, which is the obvious
build and is unusable: the eye is a metre and a half up, so the distance goes as
`height / tan(pitch)`, nearly vertical at the horizon. On a flat arena the entire 6--34m
range lived inside about twelve degrees of pitch, no pitch produced fifteen metres, and
every degree *above* the horizon gave the same maximum. `VerifyBomb` sweeps a degree at
a time with the cursor switched off and fails if one degree moves the ring more than two
metres, if either end is unreachable, or if nothing lands in the middle -- that last one
matters, because a ring frozen at maximum range is perfectly smooth.

Nothing shortens the throw for a wall in between, deliberately. The high gravity exists
so a throw lobs *over* cover, and the dotted arc already shows a player the line going
into anything it genuinely cannot clear. A wall test on the straight eye ray cut a
thirty-four metre throw to seventeen over a chest-high crate the bomb would have sailed
past -- and did it on the one degree of pitch where the ray stopped clearing the crate's
top edge, which is the same cliff in a new place.

`VerifyBomb` covers the cursor on both counts, because they break separately: that
cursor-left puts the bomb left and cursor-low brings it in, and that the view does **not**
drift while the reticle moves inside the screen. The second is what makes it a cursor
rather than a slower way of turning your head, and it is what silently comes back if
`LookCaptured` is ever dropped. Two traps in writing that test: `TurnBy` writes the
motor's own yaw field and the transform is not touched until `HandleLook` runs, so an
edge-push reading taken in the same tick that asked for the turn sees nothing; and a big
shove turns the view several hundred degrees, which `Mathf.DeltaAngle` wraps back to
almost zero and reports as a dead edge push.

**Half of `VerifyBomb` drives the private methods and half holds the key for real.** The
first half is precise and proves the geometry; it proves nothing about the game, because
it never runs `Update`. The second sets `MobileInput.BombAim`, which `BombThrower.Update`
reads as an OR beside the `G` binding, so `BeginAiming`, `UpdateAim` and the lock toggle
all run once a frame exactly as a held key makes them -- with `PlayerMotor` turning the
view in between. That is the only way to catch something *outside* the component eating
the look while the ring is up, which is what "I hold the bomb key and the mouse stops"
describes. The look is fed through `MobileInput.AddLook` rather than the mouse because
batch mode will not grant a cursor lock and `PlayerMotor` reads no mouse without one;
both paths scale by the same `LookSensitivityMultiplier`, which is the thing that can be
wrong. Note that the rig splits the two angles -- `PlayerMotor` writes pitch to the camera
*holder* -- so a test that sets the camera's own local rotation is adding its angle to
whatever the player's look left on the holder.

**All three of the bomb's sounds have to reach the player.** The pin (`BombData.armClip`)
plays when the ring comes up, because holding the key was otherwise the one control in
the game that made no sound, and what it draws is a ring on the floor that somebody
looking at an enemy never sees. The blast's audible reach is `BombData.maxRange`, not its
damage radius: the radius says how far the bomb *hurts*, and the player is never inside
their own blast -- they are out at the distance they threw it from. Seven metres of radius
bought ten metres of full volume on a bomb thrown up to thirty-four, so the ordinary
throw arrived quieter than a footstep.

`Explosion.Blast` is a static that needs no prefab, so a bomb with nothing wired still
does its damage. It damages one `Health` at most once however many colliders it has --
an enemy is a body, a head and a pair of limbs, and damaging per collider would make a
bomb four times stronger against a target with hitboxes.

Self-damage is a fraction on the bomb, not a layer excluded from the sphere. Excluding
the player would make the ring a lie about one of the things standing in it.

## The rifle has a curve too

`PlayerProgression` widens the magazine, hardens the round and shortens the reload for
every level below the one being played. It exists because the level curve does: the same
thirty rounds against twice the bodies turns a difficulty curve into a slope the player
slides down.

Every upgrade is a multiplier held on the `Weapon` **component** -- `MagazineBonus`,
`DamageMultiplier`, `ReloadTimeMultiplier`, read back through `MagazineSize`,
`ReloadTime` and `DamageAtDistance`. Nothing is ever written to `WeaponData`. That is
not tidiness: a `WeaponData` is one shared ScriptableObject, so a bonus written into it
would edit `TestRifle.asset` on disk, and the next run -- in a fresh session, after a
restart -- would start already upgraded and compound from there. If you add an upgrade,
add it the same way.

`PlayerProgression` reads `LevelManager.LevelNumber` rather than counting anything. A
level is one scene load, so there is no run-long tally to keep: entering level 6 hands
you the level-6 rifle whether you got there by clearing level 5 or by picking it off the
ladder, and `LevelManager` restarting its own loop after a mid-play recompile cannot pay
out twice.

## A level ends on the last kill or on the clock

Both, and the clock is checked without exception. This must not be "simplified" into
waiting for the arena to empty: the kit is meant to run in imported levels, and in a
real level an enemy that falls through a gap stays alive forever, so a completion
requirement is a guaranteed softlock.

Two independent safety nets, both in `LevelManager`:

- **The leash** (`SweepEnemies` / `IsLost`) discards an enemy that is too far, has
  fallen too far below the player, whose agent has left the NavMesh, or that has no
  route to the player at all -- see *Baked is not the same question as reachable*. Discarding
  deliberately awards no score, no combo and no drop — it is not a kill. It *does* put
  a fresh enemy in the queue, bounded at one replacement per enemy in the level, which
  is new and is the point: a level asks for a fixed number of kills and scores the
  player against it, so a body that fell down a hole is not theirs to pay for.
- **The clock** (`RunLevel`) ends the level regardless of survivors and scores it on
  what was actually killed.

`despawnDistance` is force-raised at `Start` if it is not comfortably clear of
`maxSpawnDistanceFromPlayer`, because a leash inside the spawn ring deletes enemies on
arrival and presents as "nothing spawns".

**Spawn points are placed geometrically and then snapped onto the navmesh.** Those are
two different questions, and the open zone is where they come apart:
`BuildOpenZoneSpawnPoints` shoves a point clear of the river and then clamps it back
inside the arena, and the clamp can put it straight back over the water, because the
river meanders and the shove was measured at one `z`. What that costs is invisible --
the level spawns from the ring it was given, an agent placed off the mesh is discarded
by the leash on arrival, and the level simply has one fewer direction to arrive from,
with nothing logged. `FPSKitSceneBuilder.SnapSpawnPointsToNavMesh` runs after
`BakeNavMesh`, which is the first moment the answer exists at all, widening its search
(6m, then 18m, then 45m) and warning about anything it still cannot place. `VerifyZone`
is the regression test.

## Stars are weighted, and the boss is most of the weight

`LevelResult.StarsFor` cuts a fraction into stars, and the fraction is
`killedWeight / totalWeight` where an ordinary enemy is worth 1 and the boss is worth
`LevelSet.Level.bossWeight` — 5 and up. Clearing the escort of a boss level and leaving
the boss standing is therefore about 0.7, which is one star. That is deliberate: the
boss *is* the level.

Three stars is the one result a fraction cannot buy. It is awarded only for `cleared`,
meaning `Killed >= TotalEnemies`, because "kill them all" has to mean all of them or the
top of the scoreboard is somewhere a player can stumble into.

Two other rules hold the ladder together:

- **`LevelProgress.Record` keeps the best, never the latest.** Replaying a level already
  three-starred must not be able to take stars away, or practising is a punishment. An
  abandoned level records a zero for exactly this reason: it is safe.
- **Unlocking is one line and lives in `LevelProgress.IsUnlocked`.** Level 0 is always
  open; every level after it needs a star on the one before. Nothing else may decide it —
  the menu, the results screen and `LevelManager` all ask that method.
- **A level with stars on it is open whatever is below it.** Saves played with the editor's
  **FPSKit > Debug > Unlock All** switched on -- Ishaan's was -- have stars scattered up a
  ladder with gaps under them, and locking a level somebody already beat takes back what
  they earned. The same rule holds for zones. And when somebody reports "everything is
  unlocked", check that switch before the code: it is an EditorPrefs toggle, it survives
  restarts, and it bypasses both gates.

**The level select states each star's rule, and the results screen marks it MET or MISSED.**
`Missions.StarConditions` writes the three from the level's own `oneStarScore`,
`twoStarScore` and objective, so the card that promises a star and the screen that awards it
read one method. One and two stars are a share of the level's *weight* (the boss and a task
objective count for more than one enemy, which `Missions.WeightNote` spells out); three is
every enemy, the boss and the task before the clock. There is **no par time**: the seconds on
a card are the clock that ends the level, labelled TIME LIMIT, because a bare "32s" was read
as a target. Best clear time is stored beside best score (`LevelProgress.BestTimeIn`), only
for a clear, so saves from before it have scores and no times -- the card shows what exists.

**The results screen is `ResultsView`, built at runtime from the kit.** `LevelResultsUI` still
owns the keys, the audio, the stars landing in turn and where each button goes, and points
its fields at the view in `Awake`; the builder-made panel is still in the seven arena scenes
and stays hidden. Built at runtime for the reason Loadout and Info are: the screen is the same
everywhere and a builder edit would mean rebuilding every arena. It has **its own canvas at
sort order 500**, because the touch layer is a separate canvas above the HUD and drew the move
stick and fire button over the card. XP for the level is counted from the result -- kills,
stars above the previous best, the boss, new achievements -- rather than as XP after minus XP
before, because `PlayerStats`' star total is only recomputed on the dashboard.

**TMP with `Ellipsis` draws nothing when one line does not fit the height.** A row authored at
20 units rendered its text on a monitor and was blank on a phone, where the text floor makes
the line taller -- the star conditions on the level cards simply vanished, with the star icons
beside them still drawn. Give such rows a `minHeight` and let the layout grow them.

Progress is keyed by `ArenaCatalog.Entry.ProgressKey`, which is the `LevelSet`'s
`arenaScene`, **not** the scene name. A WebGL build stages every arena as a renamed copy
so the touch layer can be baked in, so keying on the live scene would file a browser
player's stars under a different arena from everyone else's.

## Every screen spells a list the same way

`UIText` owns it: values joined by `UIText.Separator`, a value written as a number then a
label in capitals, and a unit lowercase and attached to its number (`38s`, `7m`) because
it is part of the number rather than a word of its own. `UIText.Row` skips empty values,
which is what lets a caller pass something it may not have -- a drink with no shield
component, a level with no boss -- without building the string conditionally and getting
the separators wrong at the seams.

It exists because six labels built the same kind of row and between them used two
spacings, two casings and three ways of writing a count, so an arena card, a level tile
and a store card read as three different games. None of that is a bug and all of it is
noticeable. Same reasoning as `Wallet.Format`, which is why every screen spells a coin
balance the same way.

A store card shows the value a purchase would give the player **now**, not the running
total of what they have already bought. The health card showed the total and so opened
on `+0 HP   ·   +0 SHIELD` for anybody who had never bought one -- true, and useless,
because the card is read to find out what pressing the button does.

## A device is three facts, not one bool

`DeviceProfile` answers what the game is being played on: a **reach** (`Pointer` or
`Touch`), a **form** (`Handset`, `Tablet`, `Laptop`, `Desktop`, measured in millimetres),
and an orientation. Three axes because real hardware varies them independently -- a
touchscreen laptop is a pointer device in practice, and a 12.9in iPad is a *laptop-sized
surface reached by a finger*, which is the true answer and the useful one: laptop density,
thumb-sized targets. No single axis can say that.

**What it replaced was one bool and a scale factor**, and that failed twice over.

`PhoneUI.Active` asked `TouchMetrics` for the screen's density -- but that property exists
to size a thumb target, so when the platform tells it nothing it substitutes *a typical
phone*, 400 dpi. The question answered itself. Every ordinary monitor reports 96 dpi and
every 1440p one 109, both under the 120 dpi floor the touch layer clamps to, so both got
the substitution and a 1920px monitor measured **122mm across**. Desktop players lost the
arena card descriptions, lost the career panel entirely, and saw the menus and HUD at
1.43x. The one machine it passed on was a high-dpi laptop, whose density is inside the
handheld range and so escapes the substitution -- which is why it survived being looked at.

And a phone was getting the desktop's layout magnified, with `HideOnPhone` deleting
whatever then overflowed. **That is subtraction, not design.** What breaks a six-card grid
on a handset is that it is a six-card grid, not that the cards are the wrong size --
scaling preserves arrangement and density, which is exactly what has to change. The
achievements and instructions screens take their column count from the form: four on a
monitor, two on a tablet, one on a handset, with the category headings moving into the row
stream when columns are shared, because a heading pinned above a column that now holds two
categories labels only the first.

**A handset gets its own arrangement, not this one rearranged.** `MainMenuController.ApplyFormLayout`
is where the dashboard becomes a phone screen: the five-row career panel goes (its one
figure a player checks before the store, the balance, is already in the header), the arena
grid takes the third of the width that frees, the title bar and the heading are compressed
from about three hundred reference units of chrome to a hundred and seventy, and the button
row grows until each button clears the nine millimetres below which a thumb starts missing.
Every one of those is an anchor, so a tablet and a desktop get exactly what the builder
authored and the method does nothing at all. `PhoneUI` still shrinks the canvas reference
on top -- 0.56 for a menu, 0.80 for the HUD -- but only as a **floor under the type**: it is
what lifts body text on a 155mm screen off 1.8mm, and on its own it is the magnified desktop
that was rejected.

**The HUD is scaled less than the menus, deliberately.** It is glanced at rather than read,
its largest elements (the minimap, the ammo count) are already big enough, and everything
else on that canvas is the touch layer, which sizes itself in millimetres and does not move
when the reference does. Growing it as far as the menus spends the middle of a phone screen
on furniture during a fight.

**`UIGrid` is the one grid fitter.** The arena grid, the level select and the store each
had the same twenty lines of measure-and-divide, and only one of the three had learned to
*choose* its column count -- so the other two stayed fixed at a number that is right on
16:9 and wasteful on a landscape phone, where the height sets the cell and the width
becomes margin. It measures every arrangement and takes the largest card, with a per-screen
ceiling for the cases where the arithmetic wins and the argument loses: a store card
carries three statistics, a sentence and a price, so past two columns on a handset it is a
card nobody can read whatever its area.

`FPSKitDeviceTest` (`FPSKitBatch.VerifyDevices`) pins fourteen screen classes. It drives
`DeviceProfile.FormFor` and `ReachFor` with the readings handed in, because batch mode has
one screen and a check written against the live properties would assert whatever the build
machine is and pass identically with every rule deleted -- the same reason
`ControlSettings.CanRead` is public. It is cheap: no scene, no play session.

**The game is landscape-only on every device.** `ProjectSettings` allows only
`LandscapeLeft`/`LandscapeRight` and the WebGL template calls `screen.orientation.lock`.
So a handset here is a wide, short surface with thumbs at the **left and right edges** --
a bottom bar spends the scarcest dimension and sits outside the thumb arc.

## In a browser, `Screen.dpi` is not a measurement of anything

Unity's WebGL runtime answers `Screen.dpi` with **96 times the pixel ratio the page
configured** -- not the panel's density, and not the backbuffer's either once the page and
the panel disagree. Everything physical in this game is converted through a density, so one
bad reading came out as three separate player-visible faults, each of which looked like a
different feature being broken:

- the on-screen controls were sized against the substituted 400 dpi and came out **three
  times too large**, with FIRE covering the middle of the screen;
- the look correction divided by that same 400 against a real 150, so the view turned **a
  third as far** as the thumb asked and the report was "I have to swipe and swipe to see
  behind me";
- and `DeviceProfile` took 96 at face value, measured a **152mm handset as 242mm**, called
  it a tablet, and handed a phone two columns of achievements and the desktop's card grid.

`WebDevice.FramebufferDpi` is the answer, and it asks the page. A browser does know one
thing exactly: how big a CSS pixel is meant to be. That is not a fixed length but it is a
fixed *intent* -- mobile browsers choose the ideal viewport so that text at 16px is readable
in the hand, which puts every phone and tablet near **150 CSS dpi** and a desktop at the
spec's **96**. Against real hardware that is within a few millimetres: a 914 CSS pixel
landscape phone measures 155mm and is truly 152mm. Multiplying by the ratio the page renders
at turns it into the framebuffer's own density, which is the number every millimetre and
every swipe is converted with.

**`TouchMetrics.ScreenDpi` is the only place that reads a screen.** `DeviceProfile` asks it
too. Two consumers measuring the same glass separately is how one platform quirk produced
two opposite wrong answers.

**The page's sharpness must change nothing the player can feel.** It renders a touch device
at `min(devicePixelRatio, 2, 1600 / cssLongEdge)` -- about 1.75 on a modern phone, three
times the pixels of the ratio 1 that shipped, which is what "the game looks very blurry"
was: roughly 900 pixels drawn and stretched across a 2400 pixel panel. Because the same
ratio feeds the density above, a control keeps its physical size and a swipe keeps its
degrees; it only gains resolution. `VerifyDevices` asserts exactly that invariant at ratios
1, 1.75, 2 and 3, and asserts the absolute figure as well -- a 40mm swipe is worth 630
reference pixels on every device there has ever been, and the shipped code was
self-consistently 2.6x short of it.

**Quality is three tiers, chosen once and then the player's.** `FPSKitQualityTiers` makes
the levels Low (the old Mobile asset: no real-time shadows, no MSAA, no HDR), Medium (made from
the PC asset: 60m shadows, 2x MSAA, the mobile renderer so no occlusion) and High (the PC asset
untouched), with no tier excluded from any platform -- the template excluded PC from Android
and iOS, which removes it from `QualitySettings.names` there. `QualityTiers` picks Low for a
phone, a tablet or a browser and High for a desktop on the first launch, writes it to
`GameSettings.QualityTier`, and never overrides the player afterwards. Post-processing and
particles are per scene and cut on Low at runtime; fog is deliberately left alone on every
tier, because it hides the far clip plane on the big arenas and costs almost nothing. A phone
runs at the player's 30 or 60 with `DynamicResolution` trading sharpness for frame time; a
desktop uses vsync; a browser is paced by the page. **Low's render scale is 1.0**: the pixel
budget lives in the page (see above), and a low tier at 0.8 is the "very blurry" build again.
None of it runs in the editor, where `SetQualityLevel` writes the project's level to disk.

## The HUD is `HudView`, built at runtime and driven by events

`HUDController` creates it in `Awake` (`useKitHud`) and hands over: the mission panel and
objective strip (top centre), the run panel (top right; beside the minimap on a touch screen),
the kill feed (under the minimap), the player card (bottom left), the ability slots (bottom
centre) and the weapon panel (bottom right; in the bottom-centre row on a touch screen), the
hit marker, the flat pause card and the paused icon row. `HUDController` keeps the crosshair,
briefing, banner, boss bar, bomb cursor, damage indicators, vignette, and the logic of pausing
-- its `pausePanel`, `resumeButton`, `quitButton` and `pauseHintText` are pointed at the kit
card. The builder-made readouts are still in the seven arena scenes, hidden, and
`legacyReadouts` stops them updating. Built at runtime for the reason the results screen is:
the same in every arena and in a level the kit did not build, with no rebuild of seven scenes.

**Nothing in it polls.** Each readout is written when its source raises: `Health.Changed` and
`Healed`, `Weapon.AmmoChanged` and the reload events, `GameDirector.ScoreChanged`,
`CoinsChanged` and `KillRegistered` (the kill feed's who, how and boss), `LevelManager.
ProgressChanged`, `ObjectiveChanged` and `ClockTicked` (compared once, in the manager, so the
line's moving distance is not re-laid out by every reader), `BombThrower.ChargesChanged` and
`ConsumableBelt.Changed`. Two traps it hit:

- **A view that subscribes in `OnEnable` and is configured after `AddComponent` subscribes to
  nothing.** `OnEnable` runs inside `AddComponent`. The panels still showed the right numbers
  once, from `Start`, and then never moved -- found only because the pause icons never came up.
  Subscribe at the end of the build, and from `OnEnable` only once built.
- **`UIProgressBar` never laid out a bar that started at zero.** It snapped in `OnEnable`, before
  `UIKit` had assigned its fill, so a bar at 0 matched its target and drew the fill as Unity's
  default 100x100 rectangle -- a solid block of amber over the run panel. It lays out on its
  first `Update` now.

Achievements only move in the save when a level is scored, so a toast mid-level is the
lifetime counter plus this run's live delta (kills, headshots, bomb kills, bosses, chain,
coins), at each quarter of a target and at the finish -- not per kill. The ability slots are the
bomb and the belt's one drink: the game has no flash, and a slot for an item that does not
exist would be a control that does nothing. On a touch screen a slot shows no key -- the prompt
there is the on-screen button's icon, which under the slot's own icon read as the icon twice.

`CaptureDevices` stages a real fight for `*_hud_combat` (two enemies killed through their own
`Health`, the player hurt, healed and re-armoured) and shoots it `After` 0.45s, while the
pop-ups and feed rows are still up; the results shots hand a made-up result straight to the
screen, never to `GameSession`, so a capture never writes the save of whoever ran it.

## The player can move the HUD, and a layout is anchored to edges

`HudLayout` is the player's layout: per element an anchor (0, 0.5 or 1 on each axis, chosen by
which third of the screen its centre is in), an offset from it, a scale (60-150%), an opacity
(20-100%) and hidden; plus the crosshair (cross/dot/circle, colour, size, thickness, gap,
outline) and a phone's second fire button. **Kept per device form** (handset, tablet, desktop)
as JSON under `settings.hud.<form>`, with three named custom layouts beside it; Settings'
reset clears the layouts and keeps the named ones.

Every movable element carries a `HudLayoutTarget`. **The owner places it and calls `Settle()`**,
which records that placement as the default and re-applies the entry on top -- `HudView` after
it builds, `TouchCluster` after every `Rebuild` (it re-lays whenever the canvas rescales or
equipment arrives), `TouchLayout` for the joystick zone and pause after mirroring. Applied once,
an entry would be undone by the next owner layout. Three traps it hit:

- **Mirroring for a left-handed player moves settled elements.** `MirrorHudFooter` and `Flip`
  drop an element back to its owner's placement, mirror that, and `Settle` again; judging
  "is this in a bottom corner" from a layout's point anchors mirrored the wrong things.
- **The player's scale is captured once**, because owners re-lay position and size but never
  scale -- re-capturing it compounded the player's scale on every rebuild.
- **The joystick zone is a zone, not a panel** (`HudLayoutTarget.zone`): it lies under
  everything by design and never counts as an overlap, or every panel on its half is red.

`HudEditor` (Settings > HUD > Customize layout, from the menu or the pause menu) is an
`OverlayPanel` over the frozen arena: a grid, the safe area, a red crosshair keep-out, an
outline per element (amber selected, red where two visible ones overlap), and a side panel
that sits on the side away from the selection and only as tall as its content, so the corners
stay grabbable. It edits a copy and previews live; Cancel (and Escape/B, which come through
the base `Close`) reverts in `OnClosed`, Save keeps. Pad: D-pad selects, left stick moves,
triggers size, right stick fades, Y hides, X resets, Start saves -- with the EventSystem's
navigation off while it is open, or the D-pad would also walk the side panel. From the menu it
loads the selected arena frozen (`GameSession.EditingHud`), and leaving records no run.

Two fire buttons share `MobileInput.PressFire`, a hold count: with one bool, lifting either
thumb stopped the gun while the other was still pressing. `VerifyHudLayout` is the regression
test (moved, sized, faded, hidden, crosshair restyled, preview cancelled, kept across a second
play session, two fire buttons).

## Store, achievements and loadout

**The store is five shelves on a left rail**: FEATURED (the cheapest things not yet owned, read
from the catalog), WEAPONS, CHARACTERS (empty, and says so: there are none), GEAR (the bombs and
Vitality -- `Tab.Bombs` and `Tab.Health` both open it) and CONSUMABLES. `StorePanel`'s purchase
logic is unchanged -- refuse, take the money, grant -- and **every spend now asks first**
(`Ask`, a confirm dialog built at runtime; `VerifyStore` confirms through its BUY button).
`Purchased` refreshes the top bar's coins at once. A price the player cannot pay is red with its
button off. `StoreAlerts` puts the amber dot on STORE for an affordable item not yet seen, kept
as a set of ids so it survives a restart and clears on opening.

**The card pictures are renders of per-item models built by `FPSKitItemRenders`** (FPSKit >
Render Store Items, `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.RenderStoreItems`),
from primitives in the style of the first-person gun, onto a transparent background, into
`ItemRenders.asset`. **Every gun in the game uses one shared viewmodel**, so rendering "the"
model would have been six identical pictures; the renders are the only place the guns look
different. Framed by the model's projected width and height, not a bounding sphere, which left
a long gun a thin line in an empty card.

**Achievements pay coins on CLAIM** (`Achievements.CoinReward`, 150 for a first tier to 1,500
for every star); the XP is automatic because rank reads it off the earned count. Earned is
still derived; whether it was claimed is stored, like a beat read. `AchievementsPanel` builds
its kit content at runtime; the builder makes only the screen. **A `SafeAreaFitter` baked into
a menu screen by the builder takes the whole canvas out of the safe area**: `SafeAreaCanvas`
skips any canvas that already holds one when it wakes, so the top bar and rail went to the
physical edges -- add screen-level fitters at runtime.

**Loadout is four slots** -- PRIMARY, SECONDARY (empty: the game carries one gun; Ishaan chose
to show it), GRENADE, CONSUMABLE -- each with the item's render; a slot opens what the player
owns for it. Choices go straight to `Loadout`, which the dashboard strip and the next level read.

**Rasterised icons need the theme's list refreshed.** `Tools/rasterize-icons.py` writes PNGs;
`UITheme.IconSprite` finds an icon by id in the theme asset's own list, so a new icon draws
nothing until `FPSKitBatch.ImportUiKit` runs. The menu item behind it never exits the editor --
called directly with `-executeMethod` it idles forever.

## A kit control that wires itself in Awake does nothing when built at runtime

`UIKit` adds a component and then assigns its parts, and `Awake` runs inside `AddComponent` --
so `UITabBar` and `UIChoice`, which hooked their buttons in `Awake`, found empty lists on every
screen built at runtime and hooked nothing. Settings' Video, Audio and HUD tabs, the HUD
editor's tabs, the achievement filters and every Settings chooser's arrows did nothing when
clicked, while the scene-built top bar (whose `Awake` ran with its tabs already assigned) worked
-- and every check passed, because they all drove the panels through `ShowTab`. Both now have
an idempotent `Wire()`, called from `Awake`, `OnEnable`, `Start` and by `UIKit` straight after
assigning. **Any new kit control that listens to its own children follows the same rule.**

`VerifyHudLayout` is the regression test: it clicks every tab and a chooser's arrows through
their own `onClick`, and then opens each runtime-built screen for real -- every Settings tab,
the pause menu, the quit confirmation, the HUD editor, Achievements -- and fires a raycast at
every visible control through every raycaster, failing on anything a click would not reach.
It was checked against the old code and fails there, naming the dead tabs.

## Settings, ammunition and the pause menu

**Settings** (the gear in the menus and the pause menu) is Controls, Touch (touch devices),
Video, Audio and HUD, each a `GameSettings` accessor raising `Changed`, with Reset to defaults
clearing the lot -- the HUD layouts and the player's keys included, the named custom layouts
not. Where each lands: mouse sensitivity in `PlayerMotor`, FOV in `Weapon` (read live; the
sights still zoom from it), vsync in `QualityTiers.ApplyFrameRate`, HUD scale as a multiplier
in `HudLayoutTarget` for `hud.*` only (touch buttons size in millimetres), minimap rotation in
`HudView`, the crosshair in `HudLayout` (one source for Settings and the editor). Resolution,
fullscreen and vsync are only offered on a desktop -- a phone has one resolution and a browser's
is the page's.

**Audio has no mixer, and does not need one.** Unity cannot create an AudioMixer from code, so
`SettingsApplier` puts master times effects on `AudioListener.volume`, and the menu's music
source sets `ignoreListenerVolume` and applies master times music itself (`UISounds`). Exact,
and nothing per source to keep in step.

**Keys are rebound over the asset, not in it** (`KeyBindings`): overrides in PlayerPrefs are
written onto every live `ControlSettings` it has been handed, the authored keys are remembered
and put back when play stops, and `Revision` is bumped so `GameInput.Bind` rewrites the actions
-- which it only does at spawn, so a rebind rebinds the live motor itself. Rebinding a key
another action holds swaps them. While a row is listening it owns Escape, or Escape would both
cancel the listen and close Settings.

**The reserve is finite, per level.** `LevelSet.Level.reserveMagazines` (8; One Magazine 0; -1
unlimited) and `ammoDropChance` (0.12 on every kill, on top of `EnemyArchetype.ammoDropChance`
and the objective's bonus) are the knobs, written by `FPSKitLevels.Configure` and applied by
`LevelManager.ArmReserve` at the start of the fight -- before the objective begins, so One
Magazine's empty reserve is the last word. The limit is a runtime flag on `Weapon`
(`reserveLimited`, `InfiniteReserve`), never written into `WeaponData`. One Magazine now allows
reloading: it starts with nothing spare, and kills are the only resupply. Pickup size is
`Pickup.ammoAmount` (90, in the scene builder) and the carry cap `WeaponData.maxReserveAmmo`.

## The punch, and the hands that throw it

Added 2026-09-25 at Ishaan's request, for the level with no spare rounds: up close, the
player chooses between spending a bullet and a fist. `MeleeStrike` on the player root.

- **Damage is a share of the target's own pool**, not a number, so it means the same on
  level one and level eight after the level curve has scaled health. An ordinary enemy goes
  down in one; an elite loses `eliteShare` (0.45) of health plus armour; a boss only
  `bossShare` (0.08), or a boss fight becomes walking up to it. Role comes from
  `EnemyAI.archetype.role`. Nothing is written into `EnemyArchetype`.
- **Reach is found, not aimed**: nearest the crosshair within `reach` (2.3m, eye to the
  closest point of a collider) and a 50-degree cone, with no non-enemy collider between.
  Scanned ten times a second for the HUD prompt, and asked again at the moment of the punch.
- **Bindings**: `ControlSettings.melee` (V), rebindable as "Punch"; pad **R3**
  (`AddPadBindings` and `InputPrompts.PadGlyph` agree); touch `TouchButton.ActionKind.Melee`,
  appended last because the kind is serialized by number into staged scenes. The touch button
  is **always shown**, in column 3 row 0, beyond the bomb on the bottom row -- a free cell, so
  nothing else in the cluster moves. The top row is taken on a phone: above JUMP is under the
  pause button, above the bomb is over the objective strip (both seen in `CaptureDevices`). A situational button that appeared when an enemy got close would jump
  under a thumb in the middle of the fight it was for.
- **The HUD says when it would land**: "V PUNCH" under the crosshair only while `InReach`.
- **The gun is lowered, not the reload cancelled**: `Weapon.Lower(seconds)` blocks fire,
  sights and the reload key; a reload already running carries on. The hitmarker and damage
  number come through `Weapon.ReportHit`, so the HUD has one source of hits.

**The hands** are primitives like the gun, gloves and sleeves rather than skin (no one skin
tone is the player's). Right hand on the grip and left under the handguard are children of
`WeaponModel` (`BuildGunHands`), so they recoil, sway and come up to the sights with it. The
punching fist is a separate arm under `WeaponHolder` (`BuildFist`): the gun dips away while it
is out and the fist must not go with it. The support hand hides while the fist is out, so there
are never two left hands. The swing is driven from a timestamp, not a coroutine, so a domain
reload mid-swing cannot leave the gun dipped. `VerifyCombat` punches the nearest level-one
enemy from arm's length (must go down, gun lowered, fist shown) and from eight metres (must
hit nothing); `CaptureDevices -fpskitOnly punch` shows it.

## A crosshair authored in canvas units disappears on a phone

The HUD's crosshair is four 2x10 arms against a 1920-wide reference. On a monitor that is a
hairline and correct. On a phone the canvas scale is about 0.45 and the result is then
stretched by the browser, so the arms land at roughly **a third of a millimetre** of pale
line over bright sand -- and the report is not "the crosshair is small", it is that the
phone has no aim point at all. From the outside that is exactly what it is.

`HUDController.FitCrosshairToDevice` re-derives it in millimetres on a touch screen, adds a
centre dot the weapon's spread cannot open -- the arms say *how accurately*, the dot says
*where* -- and outlines it so it survives sand, snow and sky. A pointer keeps the hairline:
a mouse resolves a hundredth of a degree and it is a deliberate choice there.

Two things about where that runs:

- **Not in the builder**, for the reason `TouchCluster` gives at length: a scene is authored
  in reference units and a reference unit is not a distance until there is a screen.
- **Not in `Start` either.** A `CanvasScaler` publishes its factor in its own update, which
  is after every `Start` in the frame, so anything measured in `Start` is measured against
  the scale the canvas had *before* the HUD rescaled it for this form. The first frame knows.
  `TouchCluster` now re-lays itself when that factor moves for the same reason, which makes
  the ordering between it and the HUD irrelevant rather than lucky.

## A button for equipment you have not earned, and one you have

Two halves of the same rule, and the kit had one of each wrong.

**The bomb button is situational and the check was made once.** `TouchCluster` hid it unless
a `BombThrower` was carrying data, asked in its own `Start` -- and `PlayerLoadout` arms the
bomb in *its* `Start`, with no defined order between them. It now re-asks twice a second and
re-lays only when the answer changes, which also covers the drink button when the belt runs
out mid-fight.

**And the instructions were teaching a control the player does not have.** The bomb is the
campaign's first reward, handed over when the first of the Augers falls, so before that there
is no key, no button and nothing in the HUD -- while HOW TO PLAY still described all three.
A player who follows written instructions and finds no button concludes the controls are
broken, which is what was reported: "there is no bomb symbol, so why". The row stays, because
the answer to *why* has to be somewhere, and it says what it is and how far off it is.

## The UI kit

The interface is being rebuilt screen by screen onto one kit: flat, matte, tactical --
solid panels, one-pixel borders, square corners, one amber accent, no gradients, glows or
shadows (a thin dark outline on HUD text is the one exception). Step one is the kit and its
gallery; no existing screen has moved onto it yet.

- **`UITheme` is a ScriptableObject at `Assets/UI/Resources/UITheme.asset`**, read through
  `UITheme.Active`. Its field initialisers are the spec: **FPSKit > UI Kit > Import Fonts And
  Icons** creates the asset from them when missing and afterwards only rewrites the references
  it owns (fonts, outline materials, icons) -- never a colour. The static colours further down
  the same file are the previous theme, kept until the last screen has moved.
- **Components are built by `UIKit` calls, not prefabs**, for the reason scenes are built by
  the builders: a prefab is one more asset to keep in step, and a hand edit is erased by the
  next build. `FlatButton` is a `Button`, so `onClick` and `VerifyFlow`'s raycast still apply.
- **Lines are in screen pixels.** `FlatRect` divides its border and stripe widths by the
  canvas scale factor, so a one-pixel border is one pixel at 720p and at 1440p.
- **Barlow has proportional figures and TMP has no `tnum`**, so counters go through
  `UITheme.Tabular`, which wraps digit runs in `<mspace>`.
- Fonts are `Assets/UI/Fonts` (OFL); TMP font assets are generated into
  `FPSKit_Generated/UI/Fonts` once and reused, because recreating one changes its GUID.
  Icons are `Tools/icons` (Tabler, MIT, plus the game's own drawn on the same 24-unit grid at a
  2-unit stroke), rasterised by `Tools/rasterize-icons.py` into `Assets/UI/Icons`, white, so the
  colour is the Image's.
- `FPSKitUIKit.VerifyGallery` builds `UIKitGallery.unity`, plays it, fails on any console error,
  an unreachable button, or a hover/press/tab that does not land, and renders the canvas at
  1920x1080 and 1280x720 by re-pointing it at an offscreen camera -- batch mode's own screen is
  640x480, so anything placed while the game is running is placed against that:

  ```
  UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKit.EditorTools.FPSKitUIKit.VerifyGallery -fpskitOut Build/UIKit
  ```

## Every screen works on every device

The rules every screen follows from the UI kit onward, and the pieces that enforce them.
All of it is applied at runtime by `UIBootstrap`, to every scene, so no screen has to opt in:

- **Safe area on every root canvas** (`SafeAreaCanvas`). Full-screen layers bleed to the
  physical edge; placed content is moved into a `SafeArea` container fitted to the platform's
  safe area, one container per run of siblings so draw order is kept. Mark something that must
  stay put with `SafeAreaBleed`. A canvas that already has a `SafeAreaFitter` is left alone.
- **Interface scale** (`GameSettings.UiScale`, 80-130%) through `UIScaleBinder`, which keeps
  the authored reference resolution and combines it with the device form (`PhoneUI`) --
  `PhoneUI` used to multiply the scaler in place, which compounded on a second call.
- **A pad can use every screen.** `UINavigator` keeps the selection on something visible and
  pressable (a raycast at its centre, the test `VerifyFlow` uses for clicks), choosing the
  highest-priority `UIDefaultSelection`, else a primary button, else the top-left control.
  `UIFocusRing` draws the amber outline round it while the pad is live. LB/RB step the visible
  tab bar. Tooltips show on selection as well as on hover.
- **Touch targets at least 48dp, nothing over the crosshair, nothing outside the safe area.**
  `FPSKitBatch.CaptureDevices` measures all three and fails on them.

`SettingsPanel` is built at runtime from the kit onto whichever canvas asks
(`OpenSettingsButton`), so the dashboard and all seven pause menus share one screen without a
copy in any scene. Each setting is one accessor on `GameSettings`, straight over PlayerPrefs,
raising `GameSettings.Changed`; whatever owns a setting applies it from that event.

**`ScreenInfo` is where the screen is read, so a phone can be checked without a phone.**
`Screen` in batch mode is 640x480 with no density, notch or touch. `CaptureDevices` puts the
iPhone 15, Pixel 7 and iPad in its place (`ScreenInfo.SimulateNextSession`) and renders at each
device's resolution. Two traps it hit:

- **Canvases must reach the simulated screen before any `Awake`.** The touch buttons size
  themselves against the canvas scale in `Awake`, and a scaler publishes its factor in its own
  update. Measured against batch mode's screen, the pause button came out 31mm across and the
  crosshair 40mm. `ScreenInfo` routes the canvases in `BeforeSceneLoad` -- with scene reload off
  the scene's objects already exist then -- and toggles each scaler so the factor is current.
- **The HUD is rendered without the arena's post-processing.** The arena renders through its
  own camera, and the canvases render on black and on white, which gives exact coverage for
  compositing without trusting the pipeline's alpha. Tonemapping the HUD would change the
  colours the shots are meant to check.

The bundled simulator devices predate the iPhone 15 and Pixel 7, so those two are typed from
the manufacturers' specs in `FPSKitDeviceShots`; the iPad is the simulator's own.

## The dashboard is the PLAY tab under a shared top bar

Rebuilt on the UI kit (`FPSKitDashboard.cs`, a partial of `FPSKitMenuBuilder`). The top bar
(`MenuTopBar`) carries the logo, the tabs PLAY / LOADOUT / ACHIEVEMENTS / STORE, the rank and
XP, the coins, and Settings, Info and Quit. It stays up while the tabs swap underneath it: the
store, achievements, instructions, THE LIST and the level select are built into the scene
**inset below the bar** (`InsetBelowTopBar`), and Loadout, Info and Settings are built at
runtime from the kit. Only the story covers the bar. HOW TO PLAY and THE LIST are under the
Info icon; the old bottom button row and its EXIT GAME are gone.

- **On a handset the tabs are a rail down the left edge, not a bar.** The game is
  landscape-only, so height is what a phone lacks and the left edge is under a thumb; a
  bottom bar spends the wrong dimension. The builder makes both (`TabRail` is off),
  `ApplyFormLayout` swaps them, and every screen under the bar is inset by
  `MenuTopBar.railWidth` -- the runtime Loadout and Info screens included, which are
  created after the swap and inset as they are made.
- **A card selects; PLAY MISSION plays.** Clicking an arena makes it the one CURRENT MISSION
  describes (`Missions.NextLevel`: the first unlocked level with no stars). PLAY MISSION is the
  only button that loads a level; ALL LEVELS opens the ladder. `MainMenuController.Choose`
  still opens the ladder, which `VerifyFlow` relies on. The selection is remembered.
- **Rank and XP are derived, never stored** (`PlayerRank`): kills, stars, bosses and
  achievements, weighted. Nothing unlocks at a rank yet, so NEXT REWARD falls back to the
  next thing in the store the player can afford, and says so.
- **Difficulty is read from the ladder** (`Missions.ForLevel`): the level's roster step,
  which `FPSKitLevels` already offsets by the arena's campaign position.
- **The loadout strip shows an empty secondary slot** because the game has no secondary
  weapon. Grenades are the bomb (locked until the story hands it over), medkits the drink.
- **The last run's result is a toast**, and it is `lastRunPanel` while it is up, which is
  what `VerifyFlow` checks after a run.

**The arena thumbnails had a white disc in them.** The bomb aiming ring and pip were saved
switched on; the indicator hides them in `Awake`, so no one saw them in play, but the
dashboard renders its cards from the scene in edit mode. The builder saves them off now.

**No developer message reaches a player's screen.** The WebGL page used to print every Unity
warning and error as a banner, and errors stayed there: a player saw a red "NoSubscription"
line from an editor package's service check. They go to the browser console now, and onto
the page only with `?debug` in the URL. Builds are made without `BuildOptions.Development`,
so native players show no on-screen log either.

**Achievements are derived, never stored.** `Achievements` holds twenty thresholds read
against `PlayerStats` the moment somebody looks, so nothing can disagree with the counters
and an achievement added later is retroactive for free -- a player with 564 kills already
has the hundred-kill one the first time the screen opens. Counting happens in
`GameSession.RecordResult` and `StorePanel.Confirm`, which are already the single points
every ending and every purchase pass through, so a new ending cannot silently fail to
count. Stars and finished arenas are *recomputed* from the catalogue instead, because
`LevelProgress.Record` keeps the best of each attempt -- stars are not additive and a
counter could only drift from the truth.

**The instructions are read from `ControlSettings`, never written down.** The asset ships
three presets, so a panel claiming "WASD to move" is wrong for two of them, and wrong in
the worst way: somebody who follows written instructions and gets nothing concludes the
game is broken rather than the page. Touch and pointer get *different pages* rather than
one page with lines crossed out, chosen by `DeviceProfile.Touched`.

**Three things were extracted rather than copied**, because copies drift -- the same
argument `HoverCard` settles for cards. `UIText.KeyLabel` owns what a key is called on
screen, so the instruction strip and the instructions panel cannot disagree about whether
the fire button is "LMB" or "Mouse0". `OverlayPanel` owns open, close, Escape and the trap
where a panel's own component hides the object that would have run it. `BuildOverlayShell`
owns the shade, title and back button that three screens share.

## One accent is why a dashboard looks dull

`UITheme` holds the tokens. The menu used to draw all six arenas, the store, the level
tiles and the results screen in a single amber over near-black, so nothing on any screen
distinguished itself from anything else -- and it is also the commonest look a dark game
menu can have.

Six **signal** colours now, held apart in hue so no two cards are confusable and matched in
luminance so no arena looks more important than another, and an arena wears its own on its
card, its level tiles and its results screen. The point is that the colour *identifies*:
a player learns "the cyan one" before they learn "Snowbound Station".

**Not `LevelTheme.accentLightColor`.** That is a lighting value -- what the practicals in
that arena glow -- so it is muted by the job it actually does, and three of the six themes
never set it and fell back to the same orange. A light and an identity have opposite
requirements and now come from different places.

The base is a colour rather than a tinted near-black. What made the old dashboard look
flat was not that it was dark but that its floor was `#04060A`, against which every bright
thing appears to float rather than to be lit.


## The park is one surface, and that is the whole design

`LevelTheme.parkZone` is the fourth layout mode, and Abandoned Fairground is built with it
at 450x450 -- an abandoned fairground (at night until the overgrown rework, now dusk), with hollows in the ground and shafts in
some of them that kill on contact. `FPSKitPark.cs` builds it.

**Everything walkable is the terrain.** That is not a simplification, it is the lesson
from what it replaced. The arena in this slot was a three-level underground station --
track beds, platforms, a concourse over both -- joined by stairs, bridges and ramps, and
every one of those joins was somewhere `NavMeshSurface` could fail to connect. It took
thirteen build-and-verify cycles to find six separate connectivity failures and it still
never passed. A park is one continuous surface with things standing on it, so there is
nothing to fail to connect; it reached a passing check in three.

Write the section down before writing the builder. Of the subway's six failures, five
were visible in a two-minute sketch of "what is at each x, from the centre outward" --
that a 4.4m trench can only be entered sideways, that anything crossing it must fly over
it, that a platform edge strip lands exactly where a bridge does. The sketch was drawn an
hour too late.

Four things about the park are worth not re-deriving:

- **The ground is the desert's, subsided.** Same `BuildDuneField`, same relaxation, same
  smoothing, so it rolls the way ground does rather than the way noise does. A hollow is
  a `FlattenPad` pinned *below* `NaturalHeightAt` rather than carved afterwards, so it
  goes through the same nearest-pad-wins arithmetic as every other flattened site.
- **The pitfalls are the shafts, never the hollows.** Same rule the river already taught:
  a hollow is a place -- you walk down into it and fight in it -- and only the opening in
  its floor is lethal, with its trigger lid 2.2m *below* the lip so that standing on the
  edge is safe. Each lethal shaft is lit from inside, which is what makes it readable
  from across the park: hidden at distance, plain up close.
- **Dark is a lighting design, not an absence of one.** The station this replaced ran a
  0.15 moon with near-zero ambient and 0.016 fog over 450m, and rendered as a black
  rectangle -- every bit of its geometry present and none of it visible. What makes a
  night arena work is contrast, not dimness: a moon low enough to model the ground and
  throw long shadows, ambient that is not zero, and *local* light. The park is genuinely
  black between its lamp posts and warm underneath them, which is both more frightening
  and more honest about the state of the electrics than a uniform grey.
- **A stall is not a box.** Props here are built from parts -- a stall is a back, two
  sides, a counter, an open front, an awning on posts, a sign and a roof -- because what
  makes a stall legible is the opening you buy across and not its dimensions. A correctly
  sized, correctly coloured single cube reads as a crate. The built stalls also stopped
  appearing in `VerifyReach`'s stranded list, which solid cubes had been pinching pockets
  behind: proper geometry turns out to be better for navigation as well as for looks.
- **The fairground has a public front and a working back.** The entrance plaza, ticket
  booths, queue rails and midway are planned before the terrain so their pads remain level.
  An open repair yard and service van make the attractions feel operated rather than
  randomly scattered. Worn paths link the gate, midway and rides, follow the actual ground,
  detour around sinkholes, and have no collider so they cannot alter the proven NavMesh.
  Focused sodium pools at the gate, midway and service yard keep those places legible
  without lifting the darkness across the whole park.
- `CaptureViews` has Fairground-specific entrance, midway, maintenance, hazard and overview
  shots; heightfield-grounded shots identify the `Dune` terrain chunks even though the
  park's ground uses the Concrete surface tag.

## The fairground is overgrown: a hall, a jungle and walkways

Ishaan's brief for the rework (Oct 2026): "realistic, filled, not blocks" -- trees (a jungle
park), walkways, a big hall with a real interior, and the arena renamed from Abandoned Subway
(a name left over from the station it replaced) to **Abandoned Fairground**. His picks: full
rename, overgrown dusk, medium fill, a grand exhibition hall, and every landmark offered
(ferris wheel + carousel, stalls/tents/bumper cars, clown signage and gate, pond/fountain/bridge).
The files are `FPSKitFairgroundHall.cs`, `FPSKitFairgroundGrounds.cs`, `FPSKitFairgroundJungle.cs`.

- **The rename moves saves.** Progress is filed under `LevelSet.arenaScene`, so changing it would
  have zeroed every player who had played the arena. `SaveMigration.CarryRenamedArenas` runs on
  every start (idempotent, a few `HasKey` calls) and moves stars, scores and best times;
  `VerifySaveRename` proves it. The cheaper pattern is the one the Unknown Planet uses: keep the
  key and change `displayName`. A rename like this one is for when the key itself is wrong.
  Dead station code (`FPSKitSubway.cs`, nothing called it) went with it.
- **Everything walkable is still the terrain.** The hall is a pad flattened before the heightfield
  exists and a shell stood on it; its tiles are paint on the backdrop layer. The gallery, its
  collapsed staircase, the stage top, the bridge deck and the roof are all `NoStanding`. A first
  floor is two joins the bake can fail at, and the station that was here died of exactly that. If a
  playable gallery is ever wanted it needs a navigation link and a `VerifyReach` case first.
- **Eight doors, none under 4.5m clear.** A hall with one door is a trap, and anything with an
  inside needs more than one way out. The bumper pavilion's rail is the same: runs with openings.
- **Where a thing may stand is answered by three things, not one.** `Keep()` circles (rides, sites,
  the spawn, scatter), `_fgRoutes` (every walkway, with its width) and `SpotEmpty`, which asks the
  physics scene. The `_claimed` circles are no use here: by the end of the build they cover
  the whole map. The jungle runs **last** so it fills what is left instead of pushing aside what the
  player navigates by. Trunks are 2.8m apart minimum so that every gap in the thickest grove is
  passable; without it dense bands were pockets walled in on all sides.
- **Counts come out of a budget, not a hope.** `_theme.ScaledCount` scales with arena area, so a
  budget of 560 trees came out as 2,145 the first time. The jungle sums its own candidate weights and
  scales to 560. (`ScaledCount` is for things that should grow with the arena; a fixed budget is not
  one.)
- **Glow is a material, light is a budget.** Lamps, festoons and ride rims are emissive; only one lamp
  in four carries a real light. The hall has nine lights (three chandeliers, two cold skylight shafts
  and a stage spot among them).
- **Dusk is not a coloured sun.** The first dusk had a sun of (1, 0.58, 0.34) at 9 degrees: the green
  floor multiplied by 0.58 went brown and the whole arena was dark. A low sun is mostly light that
  has left the surface; the fix was 17 degrees, a softer (1, 0.8, 0.6) and letting the violet sky
  and ambient carry the mood. Likewise the foliage uses the soft `Adobe` map, not the streaky
  `Timber` one, which read as orange stripes.
- **Walkways go round, not through.** The old detour measured the bend from the line and for a line that
  only grazed a hollow put the bend on the hollow. The new one stands off by a margin from the
  *centre*, and treats a circle with one of the route's ends inside it as the destination.
- **`CaptureViews` helper:** points taken from a transform that stands on the ground already include
  its height; `ParkShot` adds the ground again. Use `WorldShot` for those (hall, pond, pavilion).
  Interior shots from the first run were in the roof for this reason.
- The scene went from 8.5MB to 41MB (trees are welded per 60m grove, flat-shaded). In line with
  Snowbound (26MB) and Mars (46MB), but a WebGL concern: fewer or lower-poly crowns are the lever.

## The volcanic plain is accidents, not a pattern

Ishaan's verdict on the first Unknown Planet was "too predictable and very artificial", and
both came from the same place: it was the desert's dune generator with the sand swapped for
basalt. Dunes are regular by nature; a lava field is a pile of separate events. So
`FPSKitLavaField.VolcanicHeightAt` replaces the dune trains with meandering flow lobes,
tumuli and collapse pits, and `BuildLavaFieldSurface` drapes fresh flows, hot ground, ash,
sulphur, fissures and rubble over it -- still inside the 26-degree cap and the chatter limit.
Three things found on the way:

- **Anything in a tiled texture repeats, including the glow.** Lighting a third of the
  basalt's cracks turned the 32m tile into a lattice visible from any height. The ground's
  own glow is now nearly nothing, and heat lives in `BuildHotGround`: drapes that share the
  ground's maps and world UVs, so a patch's cracks are the plain's cracks, lit. The
  landscape-scale colour comes through the Lit shader's detail slot (`Basalt_Macro`, linear,
  0.5 = no change) at a period that does not divide the tile's.
- **Nothing bakes lighting, so nothing reflects the sky.** Every glossy surface reflected
  Unity's default grey-blue: obsidian came out silver and fresh lava like ice. `ReflectSky`
  builds a cubemap from the painted panorama and sets it as the custom reflection. A
  realtime probe was tried first, and rejected: it only renders once the level is running,
  so no check can see whether it works.
- **`NoEntry` does nothing under an object that is both rotated and non-uniformly
  scaled.** The volume inherits a sheared frame the navigation package cannot represent,
  and the bake drops it without a word -- the volcanic cones kept a hollow disc of navmesh
  inside every one of them. `SealCone` puts the volume on an unscaled object of its own.

`CaptureViews` shots marked `Grounded` now measure height from the ground under them: the
fixed heights were written for a floor at zero and put the camera under the plain, which
renders as a smooth brown gradient that looks exactly like ground in shadow.
`10_open_plain` is the one shot not standing on a flattened pad.

## Shared builder code reads fields its callers never meant to fill

Four latent bugs surfaced in one session, and all four are the same shape: a helper
reading a value that only one kind of caller was ever expected to populate. Every one of
them had been shipping silently because the existing arenas happened to avoid it.

- **`BuildDuneField` cut a river through arenas with no river.** It reads
  `_theme.hazardWidth` to size the hole the gorge needs, so that the bake gets no floor
  over the water -- unconditionally, and every theme carries that field. A layout that
  never calls `BuildGorge` still got a 55m channel carved the whole length of its map at
  `hazardOffset`, with nothing in it: a void that split the arena in two, stranded
  everything beyond it, and took the ground out from under whatever had been placed near
  it. Gated on `openZone` now.
- **`NoEntry` sized its volume in world units and parented it to the object.**
  `NavMeshModifierVolume.size` is local, so it is multiplied by the parent's scale.
  Invisible for every caller until then -- art-pack prefabs at scale one -- and
  catastrophic for a `CreateBlock` primitive, where the scale *is* the size: two 121x450
  blocks produced Not Walkable volumes that blanketed the arena and the bake came back
  with **no navmesh anywhere**. Nothing logged, and a level with nowhere to spawn.
- **`BuildPlayer` assumed the walkable surface starts at ground level.** True of a flat
  floor and of a heightfield, so true of all seven arenas -- and false for any layout whose
  ground plane is raised, which puts the player *inside* it, on no navmesh, unreachable
  by everything. `_playerStart` lets a layout say otherwise and is cleared beside
  `ResetTerrain` so one arena in a six-arena batch cannot inherit the last one's.
- **`BuildDuneField` hard-coded the Sand detail map.** A fairground stood on wind ripples
  and read as a desert with rides in it. It takes `LevelTheme.floorDetail` now -- and
  Desert Outpost had to be pinned to `"Sand"` explicitly in the same change, because it
  had only ever been getting it from that hard-coded string and the field's default is
  `Concrete`. The fix would otherwise have quietly turned the dunes to pavement.

**A pad reaches `Radius + Blend`, so that is what has to be claimed.** Claiming only the
flat part lets a later pad's falloff lap over an earlier one, and the nearer pad wins
outright -- which is how a sinkhole forty metres away pulled the ground out from under a
ferris wheel. The same bug the desert already records, where a vantage sixty metres from
a bridge dragged the sand at the end of the deck down with it.

## VerifyReach reports where, not just how much

One sample point cannot tell a thin ring round the boundary from a severed half of the
map, and those want completely different fixes. It now prints the extent and centre of
the stranded ground, the extent of the *reachable* ground beside it, and where the player
is.

That is the difference between guessing and eliminating. The park's 25% took three failed
attempts at moving the navmesh seal -- all of them treating a boundary ring that was never
there -- and then four runs that each killed a family outright: hollows off (unchanged, so
not hollows), relief flattened (unchanged, so not terrain), player moved east (the split
*inverted* rather than followed, so the barrier was fixed in world space), and the 13m
dead strip at a known x pinned it to the terrain chunk builder.

**If a reachability failure is more than a few percent, read the extents before changing
anything.** A quarter of the arena is never a boundary strip.

## Previews are only rendered with a graphics device

`FPSKit_Generated/Previews/` were **130-byte single-colour PNGs** -- every one of them,
for as long as they had existed. The largest element on every dashboard card was an empty
rectangle, which is most of why that screen read as dull whatever the palette did.

They are rendered from the built scenes and the builder falls back to a flat fill when
there is no graphics device, so **every headless `BuildDashboard` quietly writes the
fallback over them**. Rebuild with `UNITY_GRAPHICS=1` or the cards go blank again:

```
UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.BuildDashboard
```

## A reset can run and still not take

`ResetThemes` reported success and wrote the wrong number, because the case it was
resetting had two assignments to the same field and the later one won -- a new value added
near the top of a `Configure` case, and the original still sitting further down.

The documented trap is that changing `Configure` does not reach the asset without a reset.
This is the layer below it: **the reset ran and the value still did not change.** Every
check passed, the scene built, and the arena came out at its old size.

So: **verify a reset by reading the `.asset`, not by trusting the log.**

```
grep -a -o "arenaSize: [0-9.]*" Assets/FPSKit_Generated/Themes/<Theme>.asset
```


## The campaign is a sequence, and it is an asset

`CampaignData` (`FPSKit_Generated/Campaign/Campaign.asset`, generated by
`FPSKitCampaign.cs`, reset with `FPSKitBatch.ResetCampaign`) holds the whole spine: the
seven zones in play order, who holds each one, the story beats, and what falling to the
player hands over. **Reordering the campaign is dragging an entry in a list**; moving
which zone gives the bomb is retyping one string. Neither is a code change.

The order is Warehouse, Snowbound, Desert, Rooftop, Fairground, Mars, The Auger House, and
`FPSKitCampaign.ZoneOrder` is the one place it is written down -- `FPSKitLevels` shifts
its difficulty curve by position in *that* list rather than by position in
`FPSKitThemes.Names`, which is the order the arenas were built in and means nothing to a
player. Keyed on the wrong one, the third zone a player reaches is tuned as though it
were the second.

Four rules hold it together:

- **A child being down is derived, never stored.** A sibling *is* the last level of their
  zone, so `Campaign.ChildDefeated` reads `LevelProgress`. Storing a second answer is how
  the two come to disagree -- silently. Same rule `Achievements` follows. What *is* stored
  is whether the player has **read** a beat, because that is a fact about the player.
- **The gate is one method.** `Campaign.ArenaUnlocked`, exactly like
  `LevelProgress.IsUnlocked` and for the same reason. It asks two things: the holder of
  the zone before is down (the story), **and** the player holds `Zone.starsToUnlock` stars
  across the campaign -- 10/24/38/52/66/84 for Snowbound onward, Ishaan's pick, written in
  `FPSKitCampaign.StarsToUnlock`. Both, because stars alone would let a player meet a later
  sibling before an earlier one and the beat cards cannot survive that. `LockNote` says only
  what is still missing. A zone the campaign does not list,
  or a missing campaign asset, is **open** -- the kit runs in arenas it did not build, and
  a gate that failed closed would be a game with one playable arena and no way to find out
  why. The dashboard says so on screen when the asset is missing.
- **`SaveMigration.Version` wipes a profile once.** A save from before the campaign has
  stars scattered in no order, which under a sequential rule means zones opened by fights
  that never happened. `DeleteAll` rather than a key list, because a list is a thing to
  keep in sync with six classes and the one key left off it is the one that makes the wipe
  look like it worked. **Every play-mode test that touches a saved value calls
  `SaveMigration.Apply()` in its setup**, or the wipe lands mid-test between the backup and
  the assertions.
- **The story is shown where the player already is.** The opening and the beats are
  `StoryPanel` cards over the dashboard; a zone's opening is read on the way *into* it,
  once, before its ladder; the stakes line is under every countdown; and `DossierPanel`
  (THE LIST) is where any of it can be read again. `Campaign.Expand` fills `{child}`,
  `{they}`, `{their}`, `{them}` **at display time**, because the answer can arrive between
  a card being queued and shown.

## A level asks for something besides a body count

`LevelSet.Objective` is per level: `Clear`, `OneMagazine`, `Hunt`, `Hold`, `Blackout`,
`Extraction`, `Disposal`. `LevelObjective.cs` runs whichever one a level names.

**The invariant, and it is not negotiable: an objective may change what *scores* and may
delay the early finish a cleared roster grants. It may never change what *ends* a level.**
The clock ends every level without exception -- in a real arena an enemy that falls
through a gap stays alive forever, so any completion requirement is a guaranteed softlock.
`VerifyObjectives` sets an extraction on a level it then clears and fails unless the clock
still ends it.

- **A modifier is worth zero weight.** `OneMagazine` and `Blackout` make the same roster
  harder; they add nothing to kill or reach. Weighting them would create weight that can
  never be *earned*, so a perfectly played blackout would cap at two stars.
- **One magazine has to keep feeding you**, or it is not a hard level, it is one that
  stopped being playable without saying so. The ammo bonus is held on the objective and
  read by the spawner -- **never written into an `EnemyArchetype`**, which is a shared
  asset a level would be editing on disk for every other level that uses it.
- **Everything an objective places is placed at runtime**, sampled off the navmesh and
  asked whether the player can actually *route* to it. No scene holds a marked zone or an
  extraction point, which is why adding these rebuilt nothing.

## Each arena fights differently

`LevelTheme.enemyRoster` is who fights there, stamped into the scene by
`FPSKitSceneBuilder.BuildRoster`. It used to hand **every archetype in the project to
every arena**, so the six were separated only by the difficulty step -- the same number at
the same rung everywhere. A zone that looks different and plays the same is a skybox.

Grunts, Runners and Marksmen are still in every roster on purpose: a difficulty step has
to mean the same thing wherever it is played, or the ladder is seven unrelated curves. What
varies is the top half of the mix -- one local threat per zone (`FPSKitEnemyRoster.ZoneDebut`)
and the person standing at the end of it.

**Every Auger carries the `Boss` role**, so anything sweeping for "a boss archetype" will
find them. `FPSKitLevels` names the generic two explicitly
(`FPSKitEnemyRoster.GenericBossNames`) and asks the campaign who holds the arena for the
last rung -- without that, rung three of the Warehouse is Tove, who is standing at rung
eight of the same ladder.

A theme with no roster gets the lot and warns. That fallback is what keeps **Build Scene >
From Selected Theme Asset** working for a theme somebody made without reading this file;
an empty roster is an arena that spawns nothing, with nothing logged.

`VerifyRosters` fails if an arena carries every archetype, is missing its own zone's
enemy, has no holder, or fields the same list as another arena.

## Project conventions

- The builder provisions tags `Player`, `Enemy`, `Concrete`, `Metal`, `Wood`, `Flesh` and layers `Player`, `Enemy`, `Environment` via `EnsureProjectTagsAndLayers()`. New surface types or layers must be added there, not just in the Tag Manager UI.
- Surface tags drive `ImpactLibrary` decal/FX lookup on bullet hits.
- Enemy navigation uses `com.unity.ai.navigation` (`NavMeshSurface`), baked at build time by the builder.
- Tunables are `[Header]`-grouped public fields with `[Tooltip]`s written as plain prose. Match that style — the existing XML doc comments explain *why* a knob exists, not just what it is.
- `Library/`, `Temp/`, `Logs/`, `UserSettings/` are gitignored; `.meta` files are committed and must stay in sync with their assets.
- Placeholder audio is synthesised by `Tools/generate-placeholder-audio.py` (stdlib only). It draws from one seeded random stream, so a new clip that uses noise must save and restore `random.getstate()` around itself or every sound authored below it is re-rolled into an identical-sounding but byte-different file.
- Arena previews (`FPSKit_Generated/Previews/`) are rendered from the built scenes by the dashboard builder. Render them through `RenderPipeline.SubmitRenderRequest`, not `Camera.Render()` — the latter predates scriptable pipelines and under URP returns a frame with the skybox and essentially no lighting, so every arena comes back as black silhouettes. Call `DynamicGI.UpdateEnvironment()` after opening a scene and submit twice, or the first arena captured is lit by nothing while the rest look right.
- **If a build suddenly has no sound, suspect `Library/` before the files.** A corrupted asset database makes Unity import every `.wav` as a `DefaultAsset` rather than an `AudioClip`, with no error logged anywhere; the builder then writes null into every audio slot and saves a mute scene over a working one. Closing Unity and deleting `Library/` fixes it. `FPSKitSceneBuilder.Clip` now warns per clip and `ReportMissingClips` sums it up at the end of a build, so this is loud rather than silent.
- **A Unity skill's advice yields to this file.** The `unity` plugin's skills are written for a
  generic Unity 6 project and several of them are confidently wrong here: the package-selection
  skill recommends the new Input System for an FPS, and the UI skills route to prefab or UXML
  authoring. This project is legacy-`Input`-only on purpose, and its UI is *constructed in C#* by
  `FPSKitMenuBuilder` and `FPSKitSceneBuilder`, so a prefab edit is erased by the next build. The
  skills are still worth reading -- `optimize-web`, `initialize-ai-navigation`,
  `physics-3d-collision` and `urp-postprocessing` all apply -- but read them for the technique and
  keep the conventions above. Where the two disagree, this file wins.


## The fairground, replanned (Oct 2026)

Ishaan's verdict on the overgrown rework: no real walkways, a small hall, a staircase that was not real,
and blocks. The brief: an *abandoned* fairground, dense, many broken rides, a half-built/broken hall, many
walkways, no filler blocks. Everything was replaced (`FPSKitFairground{Plan,Parts,Hall,Rides,Attractions,
Street,Fill,Clutter}.cs`; `FPSKitPark.cs` keeps sinkholes and the small helpers).

- **The old paving was invisible.** Its quads were wound counter-clockwise from above, so Unity culled
  them. A strip must be clockwise from above: `PathQuad` uses (0,3,2),(0,2,1). Check winding first when a
  mesh "does not show".
- **A plan, not dice.** One table of sites (gate S, plaza at the spawn, hall N, ferris NE-ish, coaster E,
  carousel/big top W, haunted SE, maze/pond/drop tower/swings NW, yards at the corners, golf, karts, flume,
  shops on the avenues) and 20 walkways from door to door, plus a perimeter service road. Spurs leave an
  avenue at its edge so paving never overlaps; a plaza is the surface under its tiles.
- **Real elevation, proven.** The 80x50m hall's gallery is a U of solid decks 6.16m up (28 risers),
  reached by a grand 5m stair and two plain ones; the west two thirds are the finished ruin, the east third
  a never-finished site (steel frame, ragged brick, scaffold, excavator, crane). The previous hall's stair
  went nowhere on purpose (a first floor killed an older arena's navmesh); the industrial walkway recipe
  (solid treads, landing flush with the deck) is what made it safe. The reach probe samples at 1.5m so it
  could never see a deck: `CheckFairgroundDecks` raycasts each deck's top and paths it to the player. It
  caught four real faults on first run: a stage lip walling off its own stairs, a container-roof deck
  sharing a plane with the container's non-walkable mesh (the NoStanding area wins), a probe landing on a
  carousel drum, and a bridge probe reading the rail's height.
- **Closed shapes seal infields.** Two tyre rings with complementary gaps filled each other's, sealing the
  kart infield; a flume channel under 2m headroom walled off pockets. The stray list the reach test now
  prints (coordinates) is how both were found.
- **Rides are tubes and lattice,** not boxes (`Lattice`, `FlatTruss`, `Arc`, `Cable`, `Cloth`, `Horse`).
  The coaster is a Catmull-Rom spline with banked rails, a fallen stretch laid crumpled on the ground, and a
  climbable station. Stock counts: ~25 booths/tents, 13 shops, ~730 clutter pieces, 300 trees; scene 61MB.
- Capture list lives in `FramePark` (`FPSKitViews.cs`); the tool is in see-a-built-arena.


## The fairground, third pass: routes to things, not things on a lawn (Oct 2026)

His verdict on the replan: "I don't feel it real, the walkways are not good and not connecting
properly, I want meaningful things to fill the land." What was wrong, from my own renders: rides
stood on a 450m lawn with paths drawn *near* them; attractions added later (golf, flume) had no path at
all; every path was a bare strip with no edge; clutter was random crates in open ground.

- **Smaller, and brighter.** 340m (was 450), so the next scene is under ~40m away; sun 1.75, brighter
  ambient and a lighter lawn, because the detail did not read in the murk.
- **Walkways are a graph that is checked.** Every place a visitor goes in is an `Entrance(...)` in the
  plan (17 ride/site doors + one per shop). `CheckWalkwayGraph` unions paths and plazas where their
  paving meets and fails the build if the park is more than one network or an entrance is >2.5m from
  paving; it writes an `Entrances` marker group into the scene. `FPSKitBatch.VerifyWalkways`
  (`FPSKitWalkwayTest`) re-derives the same answer from the *saved* paving meshes, flood-filled across
  one missing stone. A plan that is right and a scene that is right are different claims.
- **Paths have edges.** A gravel verge a metre either side, a kerb, and on narrow ones a bollard every
  5m with chain between. Signposts at junctions point at real destinations (bearing from the plan);
  map boards are drawn from the plan itself at 1:103.
- **Every ride has a gate where its walkway arrives** (`RideGate`): posts, a sign with the ride's own
  pictogram, a hanging chain and sign across half the way in, a height gauge, a booth, a rope queue. +z is
  towards the visitor; the first version faced the ride and every sign was seen from behind.
- **Meaning is placed.** Gate house with notice board and wreath, plaza carts, a four-parterre rose
  garden, pedal swans at the pond dock, a camp with a live fire, a sandbag line across the hall's
  forecourt, coin horses at the carousel, a yard break room and service carts. Clutter is no longer
  random in the open: it is placed beside a walkway, against a building/ride, or in a sitting spot
  a few metres back from a path.
- **Ground wears things for reasons** (`FPSKitFairgroundGround`): mud and puddles at path edges and
  building feet, leaf litter under trees, moss in the damp, gravel spill, and lawn patches. All flat
  decals on the backdrop layer, wound clockwise from above.
- Dropped as weak fits without entrances: mini-golf and the log flume. Karts stayed (gate + path).
- **Last details** (`FPSKitFairgroundDetail.cs`): paper/confetti drifts and cracks laid above the paving
  (0.082 on paths, 0.115 on plazas, so nothing z-fights), and crows perched on the gate towers, hall
  ridge, clock tower, yard water tower and big-top pole. None is cover or on the bake.

## The fairground, realistic night rebuild (Oct 2026, in progress)

The cheerful low-poly park is being replaced by a dark, flooded, abandoned fairground built to the quality
and mood of the Flooded Grounds Asset Store pack. The old scene stays until the new one replaces it. Look
recipe (measured, not guessed): `Docs/FAIRGROUND_LOOK_RECIPE.md`. All the new tooling is `Fairground*.cs` in
`Assets/Scripts/Editor` (menu: **Tools > MiniFPS > Fairground**); generated output is in `Assets/Fairground`.

- **The pack is not committed** (`.gitignore`), and neither is `_TerrainAutoUpgrade`. Our converted copies
  (`Assets/Fairground/Materials`, `Prefabs`) still point at the pack's textures and meshes, so a fresh clone needs the
  pack re-imported first. `PostProcessing/Editor` inside the pack is renamed `Editor~`: its two scripts do not compile
  on Unity 6 and they take the whole editor assembly (every menu item) down with them.
- **Shaders are HLSL, not Shader Graph** (`Assets/Fairground/Shaders`): `FG_TopBlend_URP`, `FG_Triplanar_URP`,
  `FG_Water_URP`, sharing `FG_Common/ForwardPass/DepthPasses.hlsl`. Lightmap variants are dropped on purpose
  (realtime + adaptive probe volumes). `_FG_LOW` is the Low-tier switch. Water needs the depth texture for
  depth darkening and the soft shoreline; the Mobile URP asset has it off.
- **Terrain trees:** Tree Creator billboards render wrong in URP (white leaves, blue trunks). Set
  `treeBillboardDistance` past the view distance; the baked meshes are converted to URP Lit.
- **Terrain mesh grass does not render** with the converted prefabs (instanced or not, even a forced full-coverage
  patch). Unsolved; the fallback is script-scattered instanced grass, not terrain details.
- **Night balance:** exposure is fixed, so a dim moon needs `FG_Night` postExposure ~+1.4 to be playable. The night HDRI
  (`qwantani_night_puresky`) has horizon values far above 1: skybox exposure 0.12.
- **Blockout** (`FairgroundBlockout`): x east, z north, 180 m playable. Cover is placed along lanes and into any empty
  10 m cell; sightline blockers are placed by raycasts but never in lanes, the spawn, the Big Top or a camera spot
  (the first version put a 3 m wall in front of three of the eight views). `WadingZone` carries the configurable
  water speed penalty but is not wired into `PlayerMotor`/`EnemyAI` yet.
- Fixed camera spots live in `FairgroundSpots` (gate, midway, carousel, ferris, lowlands, bigtop, +coaster, backlot).

### Step 2 (ground, roads, water, props), Oct 2026
`FairgroundDress` (menu **Build Step 2 Dressed Scene**) runs the blockout generator, then dresses it and saves
`AbandonedFairground_Step2.unity`; the approved blockout scene is untouched.
- The blockout's rubble-wall sightline blockers and box cover were the "random big blocks". They are now the pack's
  fences, wrecked cars, a beached boat, benches, cabinets, sofas, flower boxes and cobble rocks. Blockers still never go
  in lanes, the spawn, the Big Top or a camera view.
- Every remaining primitive uses `FG_WorldPBR_URP` (world-space triplanar, whiteout normals) with the CC0 sets, so boxes
  of any size keep their texel density. Roads are generated mesh slabs with kerbs (not the Splines package): asphalt
  strips, concrete plazas, an asphalt lot; mud bleeds over their edges in the terrain paint near the flood.
- Night values that work (exposure is fixed): moon 1.3, trilight ambient 0.26/0.19/0.09, `FG_Night` post exposure +2.0,
  fog 20 to 220 m, leaf tint (0.24, 0.30, 0.26) so the treeline sits back.
- **Decals** (`FairgroundDecals`, 230 placed): procedural textures (cracks, potholes, oil, mud, leaves, worn queue arrows,
  flood lines). They need the `DecalRendererFeature` on the renderer in **Screen Space** mode (added to `PC_Renderer`;
  our own shaders do not write the DBuffer). `Mobile_Renderer` does not have it yet (Step 5). Flood-line decals are
  feathered at the ends; unfeathered they show a seam every 6 m.
- Not done yet: grass, drain grates, boardwalks round the rides outside the lowlands, practical lights.

### Step 3 (dressing and decay), Oct 2026
`FairgroundDressing` (run by the Step 2 build): fairground signs, caution/quarantine tape, plywood boarding, sandbag
emplacements, torn alpha-clipped tarps (they sway: `WindFlutter`), toppled bins, four squatter camps, burning-barrel and
camp-fire anchors (`FX_BarrelFire`, `FX_CampFire`) for the lighting pass, string lights (most bulbs dead, ~7% emissive
for flicker, some wires snapped to the ground), furniture clusters, litter and spray-painted warnings. Textures are
generated by a Python/PIL script (not in the repo): signs, tape, graffiti, litter sheet, tarps; no real brands.
- **Anything that moves at runtime is not static** (`Flutter()` clears `isStatic`), or static batching freezes it.
- Memory: the full rebuild runs near the machine's limit. It now releases unused assets between stages, all of our
  scenes use an explicit lighting-settings asset with Auto Generate OFF, and textures are capped (colour/normal 2048,
  roughness/AO/sky 1024, signs 1024, decals 512). Set Preferences > Asset Pipeline > Import Worker Count to 0 before it.
- Known weak spots: sandbags still read slightly brick-like, sleeping bags are capsules, signs are flat slabs.

### Step 4 (light and atmosphere), Oct 2026
`FairgroundLighting` (menu **Add Step 4 Lighting To Open Scene**) works on the OPEN Step 2/3 scene (no rebuild, so it is
cheap on memory) and saves `AbandonedFairground_Step4.unity`.
- **The moon is kept low (0.7)**; the scene is lit by practicals so the eye follows pools of light: 6 burning barrels and
  4 camp fires (anchors `FX_BarrelFire` / `FX_CampFire` from the dressing pass, flicker + flame particles), 5 generator
  work lights (cold spots with a hum; the gate and the Big Top cast shadows, the only two that do), 3 pulsing red
  beacons, one lit ticket booth, 29 live bulbs that drop out (every third carries a light). 27 lights in all.
- `FG_FxAdd_URP` is the one additive shader for flames, rain, shafts and mist. Mist cards must be FAINT: tint 0.06 turned
  the lowlands to ice; 0.011 is a haze. Shafts are additive cones along the moon direction through the Big Top's four
  missing roof slabs and a hole cut in the pavilion roof.
- Runtime: `FlickerLight` (flicker/pulse/dropout, emission via MaterialPropertyBlock), `RainFollow`, `AmbientOneShot`.
  Audio is generated, not downloaded (`Assets/Fairground/Audio`, Python/PIL/wave script not in the repo).
- **Not done / not verified:** reflection probes are placed but NOT baked and there is no APV bake (waits for approval).
  Particles do not simulate in edit-mode renders, so rain and flames were never seen moving. Audio was never listened to.

## Fairground 450 m arena (2026-10-02)

Ishaan asked for more breathing space: the arena is now **450 x 450 m** (`FairgroundBlockout.Half` 225; terrain 550 m,
heightmap 1025). The hand-planned fair (the old 180 m square, `Core` = 90) is unchanged and stays flat and dense; the
band outside it is abandoned open ground. Stretching every hard-coded site coordinate was rejected: ~130 coordinates
across the blockout, plan and dress files, and the verified reach/deck checks depend on them.

- **Height:** `H()` clamps to `Half + 1`; beyond `Core + 25` a gentle swell (about 2 m over 80 m, ~4 degrees) fades in, never
  over the flood (`LowMask`). The SE corner stays flooded lowland.
- **Cover:** `FillEmptyCells` covers the whole arena but the meadow gets ~1 piece per 25-30 m. Sightline fixing stays in the core.
- **Outskirts** (`Outskirts()`): gate road runs on to the wall, service roads, overflow car park, ranger lodge (two doors),
  campsite, water tower, watch post (raised deck, flush stairs, in `Elevated`), fallen fence lines, road wrecks.
- **Trees:** up to 1400 terrain trees: noise-clustered groves in the meadow (2.8 m trunk spacing, off the flood, clear of the
  core) plus the treeline beyond the walls.
- **Zones:** North Fields, West Meadow, East Meadow, South Meadow added to `ZoneDefs` and `FairgroundFightOrder`; spawn range
  is `Half - 4`, ring cap 170, zone distance 18-260, despawn 560, camera far clip 420.
- **Rain removed** (particles and `RainBed` sound); `Rain()` is no longer called.
- **Checks:** `VerifyReach` passed (Fairground 1.3% stranded, strays on props/track). All 88 spawn points on 11 zones are
  on the NavMesh and path to the player start. `VerifyWalkways` skips the realistic arena by design.
- **Checks no longer close the editor:** every Verify* exit goes through `FPSKitBatch.Exit`, which only quits in batch mode.
  (Calling `VerifyReach` over MCP once closed his editor.)
- Not yet done: baked lighting/probes, Mobile_Renderer decals, grass, `WadingZone` wiring; a 450 m arena needs a perf pass
  on WebGL/Android (tree count, draw distance).

### 450 m arena: the fair is stretched (2026-10-02, supersedes the "core stays at the planned spot" note above)

Ishaan: "you have not stretched the current properly". The planned fair is now spread over ~350 m, not left in the middle.
- **Planned space first.** `FairgroundBlockout.Generate()` builds the eight sites in their planned coordinates (`stretched` = false);
  Dress, Dressing, Decals and `FairgroundLighting.ApplyWorld` all run in planned space, so none of their ~50 hard-coded
  coordinates changed. `FairgroundDress.Finish()` then calls `FairgroundBlockout.FinalStretch()`.
- **`FinalStretch`:** each site group moves rigidly to `Warp(anchor)` (x2 from the centre, per axis; sites keep size and insides).
  Everything else (dressing, decals, lights, audio) moves with the site it belongs to (`SiteOf`: footprint rectangles, else nearest
  anchor). Marks on the old perimeter wall (|x| or |z| = 88.9) are re-seated on the new wall. Then `stretched` turns on:
  `H()` reads the planned ground through `Unwarp` (flood, gate plateau stretch continuously) and the terrain, water, walls,
  outskirts, zones and cover are built in final coordinates. `SwapProps`, `Retexture`, roads, paint and trees run after.
- **Roads** are re-laid between the moved sites (`AddRoadShapes`, final coordinates); `PlannedStrips` keeps the old lanes for the dressing.
- **Performance:** 420 trees (was 1400), tree distance 170, 120 full-LOD trees, heightmap 513, terrain pixel error 8, kerbs in
  4 m runs and none on the outer dirt roads, sightline blockers capped at 80, camera far clip 320.
- Checks: `VerifyReach` passed, Fairground 0.9% stranded. 87 of 88 spawns reachable (one Midway point is off the navmesh; spawns are snapped at run time).

### Old-growth wood replaces the flood (2026-10-02)

Ishaan did not like the water ("does not look any clearer"): the flood is gone. `LowMask` returns 0 (ground no longer sinks, no
pit beyond the walls), `FloodWater`, the water plane, flood decals, `FloodNavVolume`, `MapWater` and the lapping sounds are removed.
The south-east quarter (`FairgroundBlockout.InOldGrowth`) is an old-growth forest built by `FairgroundDress.BuildOldGrowth`:
huge, very thick trees on a jittered 20 m grid (prefab trees scaled 3.4-4.8 wide, 2.6-3.4 tall, each with a trunk capsule so the
NavMesh goes round), 16 fallen giant logs, 28 mossy boulders. The floor is painted moss/leaf, not mud. The zone is renamed
"Old Growth" (minimap "WOODS"). The lowlands site (pavilion, kiddie rides) now stands inside the wood.

### Dusk lighting (2026-10-02)

Ishaan found the night too dim: "brighter like dusk or dawn (not too much)". `FairgroundLighting.Atmosphere`: a low warm sun
(colour 1.0/0.74/0.58, intensity 0.95, elevation 22 degrees, yaw 208), ambient sky 0.30/0.34/0.48, fog 0.25/0.25/0.31 from 14 to 210 m,
reflection intensity 0.7, sky exposure 0.4 with a warm tint. `FairgroundVolume.Night`: post exposure 1.5 (was 2.0 with a dim moon),
saturation -14, warm colour filter, white balance +3. The Volume profile is now rebuilt on every scene build (it used to load a stale
asset, so edits to `Night()` did nothing). Old-growth fix: the fallen-log overlap box is long and thin (it was a square), 400 tries.

## Asset cleanup (2026-10-02)

- **Audit:** `Tools > MiniFPS > Assets > Audit Unused (read-only)` (`FPSKitAssetAudit`) lists what the build scenes, Resources folders,
  settings and generated content reach, what only the scene builders name (exact file names / paths in scripts), and what nothing uses.
  Its dependency analysis cannot see shader `#include` files or `Shader.Find` names: never archive `.hlsl`/`.cginc`/`.compute` on its say-so.
- **Archive:** `Tools/archive_assets.py --apply` moved 430 unused files (262 MB, including the whole Post Processing Stack v1) to
  `~/MiniFPS_AssetArchive/` (same folder structure, `.meta` files with them, `MOVED.txt`, `restore.sh`). Kept in the project: `Fairground/ThirdParty`
  (CC0 textures for the dressing step), shader includes, `InputSystem_Actions.inputactions`, and 1.5 GB of pack content that only the builders load.
  The pack's own profile `Postprocess_FloodedGrounds.asset` was archived too; its values are in `FAIRGROUND_LOOK_RECIPE.md`.
- **Packages removed:** `com.unity.ai.assistant` (its Accounts module polled `generators.ai.unity.com`), `visualscripting`, `timeline`,
  `collab-proxy`. Kept `probuilder`.
- **Old formats:** 97 old Flooded Grounds assets were re-saved in the Unity 6 format (originals in `~/MiniFPS_PackBackup_preResave/`);
  `FpsController.prefab` lost its dead post-processing component. `HudEditor.HandleDrag.handle` is `[NonSerialized]`.
- **Checked afterwards:** 382 prefabs and 8 build scenes: no missing scripts, no empty material slots; Console clean.

## Night Rooftop is a city district (2026-10-03)

Ishaan found no suitable Asset Store pack and asked for a real or semi-real 450 m arena, so the Night Rooftop was rebuilt as a night
city. `LevelTheme.rooftopZone` (precedence over `industrialZone`); `FPSKitCity.cs` (plan, textures, materials), `FPSKitCityBuildings.cs`
(shell, roof, fire escapes, bridges), `FPSKitCityStreet.cs` (crossings, lamps, cars, signs, lights, skyline), `FPSKitCityCheck.cs`
(`Tools > MiniFPS > Rooftop > Check Reach`, runs in the open scene). It reuses the industrial street grid (`PlanStreets`, `BuildStreets`,
the fence, `BuildZoneSpawnPoints`): 16 blocks of 80 m on a 20 m tile, cut into 40 lots (cross of four, two, or one big and two small).

- **Facade:** one texture pair per wall type (masonry, glass curtain wall): 16 bays of 3.3 m, a window in each, and an emission map of
  the same layout with 26-30 % of the bays lit (warm, cool white, screen blue, pink). Every wall is snapped to the 3.3 m bay so a window is
  never cut by a corner; every building is built in world coordinates so each reads a different part of the tile. Six tints, no lights.
  The skyline beyond the fence is the same material.
- **Roofs:** 32 of 40 lots are walkable (roof 3-9 floors of 3.3 m), 8 are towers (12-18 floors, setbacks, antenna, red beacon, no way up).
  Towers lean north-east. A walkable roof has two fire escapes on two faces (zig-zag, two 2.2 m lanes, 15 treads of 0.22 per floor,
  3 m landings; the last landing overlaps the deck 1.8 m) and a parapet open at each. A lot that cannot be given two escapes becomes a
  tower. Seven skybridges join roofs across a street or alley; each pair is raised to the lower height (groups unioned).
- **Navigation rules that cost a rebuild each:**
  1. **A closed box has an inside to the bake.** The voxelizer rasterizes triangles, so the slab under a building baked a room of navmesh
     (spawn points inside buildings, 4 of 16 unreachable). Every tier has a `NavMeshModifierVolume` (`NoEnter`) that stops a metre under the
     deck so the roof stays walkable; the roof stair bulkhead has one too.
  2. **Lanes of 1.6 m baked on some buildings and not others** (the bake erodes half a metre off each edge): 2.2 m lanes and 3 m landings.
  3. Everything flat with no way up (towers' roofs, parapets, cornices, rooftop plant, car roofs, awnings, signs) is `NoStanding`.
- **Emission:** `globalIlluminationFlags` must be `RealtimeEmissive`. With `None`, URP cleared the `_EMISSION` keyword on import and no
  window lit.
- **Lights:** one sodium point light at each junction (no shadows, a quarter flicker); windows, signs and lamp heads are emissive.
- **Verified:** reach check 32/32 roofs, 16/16 spawns, 800/800 sampled navmesh triangles reachable from the player (11 k triangles); a
  30 s play session on level 1 had 6 enemies on the navmesh within 120 m and no errors. Static report: 208 k triangles, 1444 renderers,
  19 lights, 11 MB of textures (the Fairground is 3.9 M, 4895 and 656 MB). **Not run:** the batch `Verify*` checks (editor was open).
- **Not done yet:** per-level card images, minimap check, a quality rig like `FairgroundQuality` (lights and particles per tier), street
  trees/rubble, interiors. Cars are boxes; the pack has none.

## FPSKitGraphics must not write the tier assets (2026-10-03)

`FPSKitGraphics.Apply()` runs on every scene build. It first calls `FPSKitQualityTiers.Ensure()` and then used to raise every active
pipeline asset to 95 m shadows, four cascades, 4x MSAA and put full SSAO back, which silently undid the tier settings (and is why Medium
had 95 m). It now skips `FPSKitQualityTiers.IsTierAsset`; only `Ensure()` writes Low/Medium/High. High is 50 m, 3 cascades, 2x MSAA, 85 %
render scale with FSR 1, half-resolution 4-sample SSAO.

## Night Rooftop streets: footways, crossings, signals, lamps (2026-10-03)

Ishaan asked for proper street lighting, good roads, traffic lights and a good pedestrian walkway. `FPSKitCityRoad.cs` (new) and
`FPSKitCityStreet.cs`; all of it is paint or hand-sized detail with **no collider and on the Backdrop layer** (the bake ignores it), so the
reach check is unchanged (32/32 roofs, 16/16 spawns, 800/800 samples, 11.2 k triangles).

- **Footways:** each road tile is 20 m with a 10 m carriageway, so the other 5 m each side is footway. Paving = the four corner squares plus
  the strip on any side that is not more road; grayscale 0.6 m slab texture (`City_Paving`, 2.4 m per tile) a few cm above the ground, and a
  `RoadKerbs` kerb on the carriageway edge. Kerbs and paving on `layer` (not Backdrop) bake as ledges: keep them on Backdrop.
- **Crossings:** a zebra on every arm of every junction (bars 0.5 m, parallel to traffic), a stop line for the lane that enters (traffic keeps
  right), yellow tactile patches where the footway meets the crossing, and a mid-block zebra with a beacon pole at each end on some straights
  (`MidBlockCrossing`: two plain tiles each side, 50 m from the spawn). `_cityCrossings` keeps parked cars off them (`NearCrossing`).
- **Signals:** at every junction of 3+ arms, a pinwheel of four footway-corner poles. Each carries the head for the arm whose driver keeps to
  that side and a pedestrian signal for each crossing it stands beside. Phase is fixed per junction (east-west green / north-south green / east-west
  amber); a crossing shows walk while its arm's traffic is red. Emissive only, no lights.
- **Lamps:** one per straight tile (20 m), alternating sides, 8.2 m with a 2.7 m arm. Every lamp has an additive pool (`City_LampPool`) on the road;
  every second lamp has a real unshadowed spot (80 lights; scene total 99). URP allows only 4 additional lights per object (`PC_RPAsset`), so
  real lamp lights are decoration for walls and cars; the pools carry the look. The 80 sit under `StreetFurniture/LampLights`: a `RooftopQuality`
  rig should thin them per tier (the next step).

## Night Rooftop: stairs, cars, night, roofs (2026-10-03, second pass)

Ishaan fell off the fire escapes whenever he missed the turn at a landing, found the night too dark, the cars cartoony and the roofs black.

- **Fire escapes:** every flight now has a handrail on both sides, a toe plate and a baluster every second tread; every landing a full perimeter rail
  with balusters and an amber lamp cage at the corner (a marker for the turn). Under the rails are **invisible `BoxCollider` guards**
  (children of the `FireEscape`, 1.2-1.3 m tall, tilted along each flight) so overshooting a landing is a bump, not a fall. Colliders without a
  renderer are ignored by the bake (`CollectObjects.All` collects render meshes), so the layout and the reach check are unchanged.
- **Cars:** `FPSKitCityCars.cs`. The pack's only cars are rusted wrecks of 8-21 k triangles each and no download source is configured
  (Sketchfab has no token), so cars are built in code: a ten-point ring lofted along the length (hood, deck, greenhouse, tail), glass,
  arches, tyres, rims, head and tail lamps, bumpers, mirrors, plates; three shapes (sedan, hatch, SUV), ~1 k triangles, six submeshes so
  one renderer per car, two `BoxCollider`s instead of a mesh collider. `Mathf.SmoothStep(a, b, t)` is an interpolation, not the shader
  smoothstep: use `Sm`. Parked nose to the flow of the lane (traffic keeps right).
- **Night:** moon 0.35 -> 1.05, ambient up ~2x, post exposure 0.35 -> 0.85, lighter fog. `FPSKitCitySky.cs` paints the sky panorama (gradient with a city
  glow at the horizon, ~6500 stars thinned toward the horizon and hidden by cloud, cloud banks lit from the streets, a moon placed opposite the
  directional light) and `ReflectSky` makes it the reflection. `CreateSkybox` returns it for `rooftopZone`.
  Theme numbers changed in `Configure`, so only that theme was reset (`Configure` called for "Night Rooftop" alone, not `ResetAll`).
- **Roofs:** the roof material was near black (0.13); now 0.30 (set explicitly, `MakeMaterial` leaves an existing asset alone). Each walkable roof
  gets two floodlight posts on corners clear of stairs and plant, an additive warm pool under each, a real point light, string lights between
  the posts and amber corner lamps on the parapet. Lights: 131 in the scene (99 -> 131), 539 k triangles. **A quality rig must thin the lamp
  and roof lights per tier before this ships on Medium/Low.**

**RooftopQuality (2026-10-03):** `Runtime/RooftopQuality.cs`, wired by `BuildCityZone` onto `Arena/RooftopQuality` (80 lamp lights, 32 roof lights). Low: no lamp lights,
every third roof light, shadows 45 m / 2 cascades; Medium: every other lamp light, every roof light, 60 m / 2; High: all, 55 m / 3. The pipeline asset's
shadow range is saved and restored on disable, like `FairgroundQuality`: never call `Apply` on it in edit mode (nothing restores it). Reach check unchanged.

## Flooded Grounds pack trimmed to what the Fairground uses (2026-10-03)

The Asset Store pack was 2.6 GB in `Assets/Flooded_Grounds` (gitignored). The Fairground scene and every asset under `Assets/Fairground` depend on 187 of its files (1.29 GB of
source textures, trees, meshes, props); the other 1.3 GB (demo scenes, unused textures) was deleted. The 187 were moved with `AssetDatabase.MoveAsset` (GUIDs kept, so no
reference broke) to `Assets/Fairground/ThirdParty/FloodedGrounds/` with the same internal layout, and the builders' path constants point there. That folder is **gitignored** (the pack's
licence is why the old one was): a fresh clone must re-import the pack (`Flooded Grounds.unitypackage`, ~/.local/share/unity3d/Asset Store-5.x) and move those files; the list of 187 is
whatever `AssetDatabase.GetDependencies` returns for `AbandonedFairground.unity` plus `Assets/Fairground`.
Two traps: `AssetDatabase.CreateFolder` inside `StartAssetEditing` is deferred, so every move failed ("parent directory is not in the database") and left empty junk folders; create folders first.
And deleting folders on disk leaves the database remembering them until `refresh_unity`. The MCP `execute_code` tool blocks `AssetDatabase.DeleteAsset`.

## Reduced scenes for a laptop that overheats (2026-10-03)

This laptop's cooling fails under the editor (fans read 0 RPM, package 90-110 C, forced shutdowns). `FPSKit > Performance > Make Reduced Copy of Open Scene` (`FPSKitReducedCopy.cs`) saves the open arena
as `Scenes/Reduced/<Name>_Reduced.unity` and reduces the copy only (the original is saved as a copy first, never edited; a dirty scene is refused). It switches off every shadow caster and the camera's
shadow pass, keeps the twelve strongest lights with no shadows, switches particles off, removes half the trees, tiny props and LOD-grouped clutter, makes LODs drop 1.8x sooner, shortens the far plane,
clones the post-processing profile and switches off DoF/motion blur/grain/aberration/lens in the clone, drops the tier rigs, and adds `ArenaPerformance` (30 fps cap, texture mip limit 2 while playing, restored on stop).
Fairground: 4,857 -> 3,567 mesh renderers, 4,807 -> 0 shadow casters. A Reduced scene is not in the build settings, so the in-game restart cannot reload it; it is for editing and play-testing in the editor.
Shared assets are never written (the terrain asset is shared, so only the Terrain component's own distances are changed). Not measured: frame time or temperature in play.

## The shipped Night Rooftop (Night Citylife) and Fairground are the reduced versions (2026-10-03)

At Ishaan's request (after I advised against it) the reduced copies replaced the game's own `NightRooftop.unity` and `AbandonedFairground.unity`: the reduced files were copied over the originals' paths, so the
`.meta` GUIDs, the build settings and the arena catalog are unchanged. What the player gets in those two arenas: no shadow casters or camera shadow pass, the twelve strongest lights, no particles (Fairground), thinned
clutter, LODs that drop 1.8x sooner, a 160 m far plane, a cloned post profile without DoF/motion blur/grain/aberration/lens (`FPSKit_Generated/Profiles`, keep it: both scenes reference it), no `RooftopQuality`/`FairgroundQuality` rig,
and `ArenaPerformance` forcing a 30 fps cap and quarter-size textures while the scene plays (it restores the player's settings on exit). **To get the full-quality arenas back:** `git checkout facee30 -- Assets/FPSKit_Generated/Scenes/AbandonedFairground.unity`
(and `617830b^` for `NightRooftop.unity`), or rebuild with the scene builder (`BuildScene`), which regenerates the full scene and overwrites the reduced one. The `FPSKit > Reduced` tool refuses a scene named `*_Reduced`, but the shipped scenes are not named that, so running it again would reduce them twice.
Also deleted this session (regenerable, untracked): `Build/Android` IL2CPP symbols (554 MB, stale 18 Sept build), `Build/Views`, `Build/Perf`.

**Renames (2026-10-03):** the word "Lite" is gone: `LiteSceneSettings` -> `ArenaPerformance`, `FPSKitLite` -> `FPSKitReducedCopy` (menu `FPSKit > Performance`), copies are saved as `Scenes/Reduced/<Name>_Reduced.unity`, and the two post profiles live in
`Assets/FPSKit_Generated/Profiles/`. The Night Rooftop is **Night Citylife** to the player (`LevelTheme.displayName`, as the Unknown Planet is); its key `Night Rooftop`, scene `NightRooftop.unity`, save key and campaign slot are unchanged.
The menu card and the campaign read the label when they are generated, so changing `displayName` needs the theme re-applied, `ResetCampaign` and a menu rebuild.

**Night Citylife card image (2026-10-03):** a low street-level shot down an avenue at blue hour: camera `(-72, 1.25, -1.2)` looking at `(30, 19, 8)`, FOV 56, sun exposure 1.1, rendered with
`FPSKitThumbnails.Render` (1280x720 saved at 640x360) into `Assets/UI/Thumbnails/NightRooftop/Arena.png`. The shipped scene has its lights, moon shadows and shadow casters switched off, so the render
first switched everything on **in memory only** (all 131 lights, directional shadows Soft 0.6, every renderer casting) and discarded that by opening the Menu scene; the scene file was never saved.
`Shots.asset` in that folder has `m_Script: {fileID: 0}` (the `ThumbnailShots` class lives in `FPSKitThumbnails.cs`, whose file name does not match it), so it does not load as a typed asset and
`CaptureArena` would recreate it with defaults: a pre-existing fault, so the camera above is recorded here rather than there. The dashboard card picks the image up at the next menu rebuild.

**Night Citylife in the menu (2026-10-03):** `MainMenuController` builds the cards at run time from `Arenas.asset`, so no menu rebuild is needed for a rename: the Rooftop entry's `displayName`, `description` and `preview` were set directly
(`Build Dashboard` would also do it, but it captures a preview of all seven arenas first). `ProgressKey` stays `NightRooftop`, which is the save key. The card folder follows the display name
(`Assets/UI/Thumbnails/NightCitylife/`, as `FPSKitThumbnails.CardImage(displayName)` expects); the PNG imports at 512x256 (NPOT-to-nearest), which the 16:9 card frame stretches back. A later `Build Dashboard` finds the card by that folder.

**Fixed (2026-10-03): `Shots.asset` loads now.** `ThumbnailShots` moved into its own file (`ThumbnailShots.cs`, a ScriptableObject class must live in a file of the same name), and both `Shots.asset` files had their `m_Script` patched to its GUID
(text edit, so the assets keep their identity). The earlier note about the broken reference no longer applies. Night Citylife's card camera is stored there now (`(-72, 1.25, -1.2)` -> `(30, 19, 8)`, FOV 56, exposure 1.1).
Caveat: `CaptureArena` renders the shipped scene as saved (lights, moon shadows and shadow casters off), so it will not reproduce the card exactly; the card was rendered after switching those on in memory (see above).

**Fairground card image (2026-10-03):** the Ferris wheel in silhouette against the dusk glow, framed by a big tree on the right: camera `(35, 1.8, -72)` -> `(99, 24, -26)`, FOV 55, sun exposure 1.25 (stored in `Shots.asset`). The sun sits low in the north-east (rotation 22/208), so a camera looking north-east
puts the wheel against the glow. Rendered with the same in-memory trick as the Night Citylife card (all lights, Soft moon/sun shadows, every renderer casting, particles on and simulated 14 s), then discarded by opening the Menu scene; the scene file was not saved.
Landmarks (world): Ferris wheel `(99, 18, -28)` 18x37x35, Big Top `(-20, 8, -136)`, carousel `(0, 0, -24)`, coaster `(-124, 7, -20)`, main gate `(0, 8, 147)`. Tried and dropped: tighter wheel shots (string-light wires cut across the frame),
a trunk-blocked close view, and a Big Top path view (good, kept as the runner-up: `(-20, 2, -85)` -> `(-20, 9, -136)`, FOV 55). `Shots.asset` for each arena lives in `Assets/UI/Thumbnails/<DisplayName>/`.


## Snowbound made full (2026-10-04)

Ishaan: "rebuild it like what you did on Desert". Asked once, he chose all four -- alpine village, research outpost,
wild arctic detail, mountain pass with cabins -- dense like the desert, keeping the pines, crevasses and ice caves,
igloo camps and the frozen lake. Code: `FPSKitSnowFull.cs` (kit, planning, village), `FPSKitSnowBase.cs` (outpost,
lodge), `FPSKitSnowPass.cs` (ski lift, mine, pass, cabins, camps, the wild pass), wired from `PlanSnowLife` /
`BuildSnowLife`.

- **Planning order matters; the arena is full on paper.** Lake and spawn first, then the village, then the station,
  then outpost/lodge/lift/mine/pass (`PlanSnowRest`), then the igloo camps, crevasses, caves, and last the small
  cabins and camps (`PlanSnowSmall`). Planned any other way the station, the icefall or the crevasses lose their room
  (each was lost once). `PlanCamps` now runs inside `PlanSnowLife`.
- **Nothing borrows the desert's materials** (they are null outside the desert, and null is magenta).
- **A stair beside a wall is fragile for the navmesh.** Five roofs were unreachable until three things were found,
  one by one: (1) windows/sills on the wall the stair climbs close the steps (the bake reads render meshes, collider or
  not) -- keep that wall blank; (2) a `DriftAgainst` mound with `NoStanding` on the stair marks its steps unwalkable;
  (3) **`NoStanding` on the storehouse's walls closed the last steps** (measured by disabling the modifier and
  rebaking in the open editor: 0 of 5 roofs reachable with it, 5 of 5 without). Wall tops are 0.4 m wide, too thin to
  bake anyway. Stairs are 2.6 m (`AlpStair`), wider than the desert's 1.8. A fast way to bisect a navmesh problem:
  `NavMeshSurface.BuildNavMesh()` on the scene's `NavMesh` object takes under a second in the editor.
- Visual-only tops (stall canopies, snow caps over rock) use `SnowCap` (NoStanding) so they do not bake islands.
- Solid rock masses get `SealLocal` over their footprint (the terrain under a solid box otherwise bakes unreachable).
- VerifyReach Snowbound: 0.0 % stranded (was 1.9 %); VerifyTerrain clean. VerifyZone's two gorge messages do not
  apply to a river-less arena.

### Snowbound detail pass (2026-10-04, later the same day)

Ishaan: village denser; check the Game view; the crevasse area was broken; houses and cars realistic; "use more and
more triangles ... ground, snow, trees, houses, cars". What changed, and why:

- **Ground is 1.5 m (was 3 m) for snow only** (`_groundStep`), with wind-packed sastrugi ridges in `DuneHeightAt`. The
  relaxation sweeps and smoothing passes scale with the step so their reach in metres stays the same. 253k triangles.
- **Pines are built branch by branch** (`Pine`, ~1200 triangles each instead of ~140): flared leaning trunk, root
  buttresses, 6-7 whorls of drooping boughs, a snow load on most. **Chalets** (`FPSKitSnowLogs.cs`): round logs with
  notched, overhanging corners (`LogBox`), stone course (`StoneBase`), shingle rows + ridge cap + fascia + board gables
  + lumpy snow blanket (`GableRoof`), balcony with balusters on two-storey ones. Logs are render-only; each builder
  keeps a thin core wall for collision and the bake. **Vehicles** (`FPSKitSnowVehicles.cs`): groomer with real tracks,
  glazed cab, blade and tiller; crew-cab pickup; snowmobile; 6x6 truck. Detail materials (normal maps) throughout.
- **The "broken ground" was the crevasse.** The terrain mesher cuts every cell the crack touches *plus a margin*, so the
  hole runs a few metres past the crack's ends and sides; the 12 m walls did not cover it and the **sky showed through
  as yellow slabs**, with a 6 m blue ice blanket hiding the rest. Now there is a floor under the whole hole (5 m past
  each end), a thin snow cornice of 1.1 m strips sampled from the ground (and a grid over each end) in place of the
  blue skin, and the cornice carries the `Snow` tag.
- Reading a render mesh's bake effect: stranded samples after the finer ground are 0.3 % (tiny pockets), under the 2 %
  limit. The scene is now ~160 MB and **Git LFS** (see `.gitattributes`), like the desert's.

### Snowbound: bigger, denser, finer, filled, and a sky (2026-10-04, third pass)

Ishaan, still unhappy after the detail pass: the crevasse area ("slides"), the frozen lake, the glacier ice and the ski
lift ("rides") were poor; "make all objects' triangles at least double"; houses far too small ("I can run round them in
under a second"); "fill some spaces ... fencing or objects"; "make the skybox better and accurate".

- **Houses are about 1.7x the footprint** (chalets 11.5-16 m wide, 13-18 m deep, lots 18 m, lanes 4.2 m; church 12x21; clock
  tower 8 m; lodge hall 25x17; outpost laid out at `OutK` 1.15 with 11.5 x 26 m barracks; cabins 20 m lots). Space is the
  limit: the village picks the largest radius that fits from 92 m down, and the outpost/lodge/pass/cabin sites were
  trimmed until all fit (an outpost, lift or pass that "finds no room" is a planning fault, check the log).
- **Triangles: 1.83 M -> 3.9 M.** Ground 1 m cells (the slope relaxation needs the *square* of the cell ratio in sweeps,
  not the ratio); boulders and buttes at four times the facets (`IsSnowArena`); a lake of 5,700 triangles with fissures,
  heaved plates and wind-snow; crevasse walls in 0.8 m by 0.9 m cells narrowing with depth with ledges and icicles; ice
  caves from a grid of blocks (7,500 each, were 40); icefall curtain 22 by 36 cells; igloos in 24 courses; and everything
  built with `MeshBuild` and not individually rebuilt is split in two at `ToMesh` (`SnowBisect`, exactly 2x, **no new
  shape** -- say so when reporting). Butte ledges are spaced in proportion for snow (the desert is unchanged).
- **Mountains** are ridged-noise massifs (`BuildSnowMountains`, 64 x 64 cells, rock below the snowline, snow above, steep
  faces stay rock), not pale buttes.
- **Fill** (`FPSKitSnowFill.cs`): picket fences on three sides of village lots (front open), wire and snow fences,
  barrels, pallets, tarped crates, hay bales, benches, signposts, trail markers, snowmen, jersey barriers, floodlights,
  ice-fishing huts. Leave the storehouse lots clear: a prop or fence at a stair foot cut the navmesh again (6 roofs).
- **Sky** (`FPSKitSnowSky.cs`): a painted 4096 x 2048 equirectangular texture on Unity's Skybox/Panoramic, because the
  procedural sky at a low sun reddens the whole horizon like a desert sunset. Pale horizon equal to the fog colour, cold blue
  zenith, wide warm glow, cirrus streaked along the wind, broken altocumulus lit from the sun's side, a 22-degree halo and
  sundogs. The sun in the picture is placed from the theme's light angle. Regenerated only when the sun, fog or recipe change.
- Checks on the verified build: VerifyReach 0.1 % stranded, VerifyTerrain clean, all 8 storehouse roofs reachable.

### Desert houses made bigger (2026-10-04)

Ishaan, after Snowbound: "make houses bigger for desert also". `BuildSolidHouse` / `BuildEnterableHouse` now scale with their lot
(the old 11 m lot is the unit, `sc = max(1, lot / 11)`): village lots 16 m (lane 4.5, streets 11 and 8 m), hamlet lots 14 m,
farm house lots 15 m, with the hamlet, farm and village sites enlarged to match (village radius 96 down to 72, whichever fits).

The same three navmesh faults as Snowbound's storehouses were found, and fixed the same way, in `BuildEnterableHouse`: **every
roof was cut off from the ground** (the reach test only samples, so it had reported 0 stranded for the village): (1) NoStanding on the
walls beside the roof stair, (2) open-window frames on the +u wall the stair climbs, (3) a 1.8 m flight. Now: walls left standing,
windows on faces 0 and 2 only, and `AlpStair` at 2.6 m. Check roof reach directly (`NavMesh.CalculatePath` from the spawn to each
roof) and do not trust the sampled percentage. Result: 27 of 27 roofs reachable, VerifyReach 0.2 %, VerifyTerrain and VerifyZone clean.

## Unknown Planet rebuilt from scratch (2026-10-04)

Theme key stays "Mars Colony" (displayName Unknown Planet). `FPSKitUnknown.cs` holds all of it: basalt-column causeways instead of bridges (no human-made crossing), rim boulders instead of fences, monolith rings, column hills, crystal groves, ridged alien massifs, painted red-sun sky (`UnknownSky`, recipe `alien-sky-v1`), 1.5 m ground and fine meshes (`IsFineArena`).
- Lava is the shader-graph asset `Assets/Shaders/Lava/Lava.mat`, copied per role by `ShaderLava(role, uvPerMetre)`. The graph goes NaN on negative UVs and loses precision on big ones: the river maps at 0.01 UV/m with +4 added (`BuildRiver`), never plain world metres.
- Emissive HDR values over about (3, 0.5, 0.08) wash to pale yellow under the grade; crystals 1.4, glyphs 3.0, veins 2.2.
- Do not put `NoStanding` on the causeway sides: the volume reaches the top plane and cut the walkable tops out of the bake (far bank unreachable). Reach 0.4 %, Zone clean.

Unknown Planet, second pass (2026-10-04): the white and black blobs on screen were lava meshes with bad UVs (pools/tongues centred on zero = negative, fissures in world metres out to 150). `LavaUv` shifts every pool/tongue/fissure mesh so its smallest UV is (1,1). Do not raise `_NoiseAmount`/`_VoronoiAmount` on the river: 1.7/-0.12 turned it black. Volcanoes ×2.3 wide (landmarks), backdrop ×1.5, vents ×1.8, boulders ×1.8, monoliths/crystals/column hills larger; Saturn removed, sun is 11° across with longer prominences (`alien-sky-v2`); spike fields (`BuildSpikeFields`), ~2× fissures and pits, taller tumuli for a random, hostile surface. Reach 0.7 %.

Unknown Planet, third pass (2026-10-04): the big cream blobs while playing were the LavaGlow smoke puffs, not the muzzle flash: unlit white-orange (0.95,0.46,0.24) particles, 10-20 m across, under bloom 1.6. Now dark red ash, lower alpha, camera near fade (6-22 m), bloom 0.9, embers ×2.2 instead of ×4. Lava shader speeds had been ~0.0004 tiles/s (a standing pool); they are now absolute tiles/s (flow 0.14 down the river), `_Smoke_Int` and `_BackGround_Strenght` 0, Fresnel/background colours orange not white, smoothness 0.3 for wet glints (0.85 mirrored the sky and washed the lava pink).

Unknown Planet, fourth pass (2026-10-04): the cream blobs with a black streak were NaN pixels. `ApronWater`, the lava sheet beyond the arena (112 x 2650 m), had UVs from -79 to +79 and the lava graph returns NaN on negative UVs; Bloom spread each NaN across half the screen. Fixed by shifting the sheet's UVs positive (`LavaUv` in `Backdrop`) and giving it the river's 0.01 mapping. Belt and braces for every arena: `PlayerMotor.Start` sets the camera's `stopNaN`, the builder sets it too, and every Bloom now has `clamp` 8. When a screenshot shows a blob with a black streak, look for a mesh with negative UVs on a lava or shader-graph material before touching bloom.

Unknown Planet, fifth pass (2026-10-04): the dashed red vertical line in the sky was the Skybox/Panoramic atan2 seam: with mipmaps on, the huge derivative there selects the smallest mip along the seam. The sky texture is now imported without mipmaps (`alien-sky-v3`). Environment brighter (ambient ~+40 %, postExposure 0.4; run `FPSKitThemes.ResetAll()` after editing a theme). Lava fountains (`BuildLavaFountains`): nine particle jets along the river, 18-36 m/s, bursts every 3 s, camera-faded so none fills the screen; the camera fade is 6-22 m, so look at them from further than that.

## A limb shot cripples, it does not kill (2026-10-09, enemy AI Stage 1)

Ishaan's play-test: the enemies "behave like machines", and shooting legs killed them. Plan
and stages: `Docs/ENEMY_AI_PLAN.md`.

**Why legs killed.** A limb hit went into the one health pool at 0.6-0.8 of the round. A Grunt
has 100 HP and the Service Rifle does 24, so six thigh rounds killed it. `EnemyWounds` only
read the damage after `Health` had taken it.

**The rule now.** `Hitbox.Receive` marks a hit on an arm or a leg `coreCapped`: the hit lands
in full (wounds, pain, blood, the hit marker and `Damaged` all see the whole amount), but only
`limbCoreShare` (0.3) of it comes off shield and health, and never below `limbCoreFloor`
(15% of max). Blasts and melee are not capped, and neither are the head, neck or torso. A
headshot is still raised to lethal by the same method. A capped hit at the floor is still a
hit: `Health.ApplyDamage` returns and reports the full amount, so nothing that listens to
`Damaged` goes quiet when the core stops moving. Do not "fix" that by returning the core share.

**Limb states.** Each limb has its own health (`BodyDamageProfile`, as shares of max health,
stretched by `woundResistance`). The states are Healthy, Wounded (20% of the limb gone),
Crippled (all of it gone) and Severed (Stage 3). They only ever get worse. One crippled leg
means a limp for life, on the right side. Two crippled legs, or one severed, put it on the
ground for good. One crippled arm means the rifle is held low in the other hand
(`OneHanded`, spread x3.5, bursts x1.8 apart). Two mean it drops the rifle and runs (or rushes
in when the player is within 6 m). A boss limps at worst and never drops its weapon.

**Why crawlers used to stand.** Two causes. The leg-pain pose was a kneel lasting 1-2 s that
let go, which read as "went down, stood up". And the crawl was three bones tilted over the
standing walk clip, so anything that owned the pose for a moment (a kick's get-up, the rage
clip on the Action layer) drew a standing body over it. Now the leg pain is a short buckle on
a sound leg only. The crawl is a state on the Injured animator layer that nothing leaves.
A kick on a crawler throws it and it lands back in the crawl, the same way up it fell. The
rage after a get-up needs two sound legs.

**Moving by the clip.** Once it limps, crawls or gets up, `EnemyMotor` moves the body by the
clip's root motion laid onto the navmesh through `NavMeshAgent.nextPosition`, and sets the
agent's speed to what the clip covered. The limp is exactly as fast as the limp animation
(walk 1.13 m/s as made, x1.1 for the body's size; run 1.93) and the feet never slide. The
mind only picks the gait (`EnemyAI.RequestedPace`). The Animator's `OnAnimatorMove` reaches
the motor through `EnemyRootMotion` on the body; with that component there, the Animator never
moves the body by itself.

**Knockdowns.** A kick or a fall is a ragdoll. Once it lands, it picks how long to lie
(1.5-4 s, plus up to 2.5 s more at full pain), so no two are alike. Then `EnemyBody.Rise`
reads which way up it lies (the chest's front against the sky), picks a get-up clip that
starts that way (`EnemyBody.GetUps`; slow ones in pain), plays the clip's first moving frame,
turns and moves the root until that frame's head-from-pelvis line and pelvis match the
ragdoll's, and blends the ragdoll's pose into the clip over 0.3-0.6 s, last of everything in
`LateUpdate`. Each Mixamo get-up starts with seconds of lying still: the table holds where the
rise starts, and the clip is played from just before it.

**The limp's side.** Mixamo's "Injured Walk"/"Run"/"Hurting Idle" favour the right leg and
"Injured Walk Backwards" the left. That was measured from the clips, not guessed: the stiff
knee (smallest bend range) and the foot that bears less weight. Mirrored copies (`_Mirror`,
`FPSKitMixamoImport`) are the other side.

Checks: FPSKit > Enemy AI > Run Limb Test (in the open editor; report and pictures in
`Build/LimbTest`). Performance: FPSKit > Enemy AI > Measure 20 Enemies (`Build/Perf`).
`VerifyWounds` (rewritten 2026-10-18) proves these rules on the rigged soldier in the AI test
scene: every amount is read from the body's own profile (`EnemyWounds.CrippleDamage`), so a
retune never breaks it, only a broken rule does. Wounded, then limping, then crawling, each
slower; states still held seconds later; both arms crippled drops the rifle; twenty rounds of
three times its health into the limbs leave it at the core floor, and one chest round finishes
it; headshots by role; a boss limps on two crippled legs, keeps its weapon and keeps its limbs;
the dead go limp; dress by role (cap on all, backpack on elites and bosses).

## The rifle weighs something, and the body moves by its clips (2026-10-10, enemy AI Stage 2)

**Root motion for every gait.** `EnemyMotor` moves the enemy by the clip and lays each frame's
motion onto the navmesh through `NavMeshAgent.nextPosition`; the agent plans and follows. The
eight-way rifle blend sits each clip at the velocity it was made at (walk 1.84, run 4.54, sprint
6.8 m/s at the clips' size; x1.18 on this body), and the motor feeds it the body's wanted
velocity in its own space, so strafing and backing off with the rifle up need no special case.

**Never put a long idle at the centre of a movement blend tree.** A blend tree keeps all its
clips on one cycle as long as their weighted average: a 9 s idle at a quarter weight stretched
the walk cycle to about 3 s and the walker covered a third of its distance. Standing still is
its own state (`Idle`); the centre of `Move` is a short aiming idle retimed to a stride
(`ChildMotion.timeScale`). Measure speed through the whole pipeline before trusting a blend.

**Never reparent into the Animator's hierarchy in play.** Doing it makes the Animator rebind;
a rebind takes every bound value of that moment as its default, and states that write defaults
put it back each frame. It froze the left hand's weight on a rifle that had gone on the back.
So the rifle and pistol are children of the root and are laid each frame on sockets that are in
the skeleton from the start (`EnemyRifle.Follow`, `EnemyBody.HoldPistol`). Write Defaults is off
on every state (`FPSKitRiggedSoldier.LocomotionController`). The blood wounds that `EnemyGore`
parents to bones on a hit are the remaining case; with Write Defaults off they are harmless, but
watch for it if anything bound to the Animator starts snapping back after a hit.

**Animation Rigging did not fit.** Its aim constraint sets a bone's rotation outright, which
straightened the bladed stance the Mixamo rifle clips stand in, and a rig's weight set from
script was overwritten by the rig's own pass. The aim is an additive turn: measure where the
clip's rifle points, turn spine, chest and upper chest by the difference (head first, then chest,
then the body). The left hand is a weighted two-bone IK (`SolveWeighted`: solve fully, then ease
each bone back by the weight -- easing only the target still swings the elbow into the pole's
plane at any weight above nothing).

**The rifle in a fall** (`EnemyRifle.OnFall`): the speed of the fall picks sling or drop
(profile: under 4 m/s sling, over 10 drop, between by chance). The sling is a 3.5 kg body on a
`ConfigurableJoint` to the chest's ragdoll body: 16 cm of slack, 35 degrees of swing, a slerp
damper; the drop is a free body with a grippy, dead material. Getting it back: the right hand
reaches for it where it hangs (IK) and brings it up; or the enemy walks to it, crouches and picks
it up; or it goes without and draws the pistol. The mind waits while the body is busy
(`EnemyBody.Busy`).

**The pistol needs its own upper body.** The pistol clips' arms point ahead only with their own
twist of the torso; laid over the rifle stance's torso (arms-only mask) the arm pointed 57
degrees off and the aim twisted the chest back across it. So the `Sidearm` layer masks the whole
upper body, while `Carry` (the rifle over a limp or a calm idle) masks only the arms so the limp's
torso comes through. Mixamo's pistol idle kicks its legs about, so standing with a pistol is the
normal idle with the pistol walk's upper body.

Checks: FPSKit > Enemy AI > Run Pose Check (hold, aim, walk speed, both pistols) and Run Limb
Test (now with the rifle in each fall). Get-up timings and the rifle numbers are on
`BodyDamageProfile` ("Knockdown and getting up", "The rifle in a fall").

## The player is a body, and the camera never moves for a strike (2026-10-10, before Stage 3)

**Camera in melee.** The kick used to tip the view 9 degrees and the punches leaned it; both are
gone (`MeleeStrike`), and only a landed blow shakes it, a blip (`MeleeSettings.punchShake`,
`kickShake`, `takedownShake`), never the wind-up. Every shake goes through `PlayerMotor.AddShake`,
scaled by Settings > Gameplay > Camera Shake; the walk's head bob and strafe lean by Head Bob.

**The body** (`PlayerBody`, built by FPSKit > Player > Build Body, values in `PlayerBodySettings`,
seen without playing in FPSKit > Player > Preview Body). The enemies' Survivalist in his own outfit,
moved by the same Mixamo rifle clips (`FPSKitRiggedSoldier.BuildRifleMovement`), standing under the
camera. Things that were not obvious:

- **The camera never follows the head; the body follows the camera.** Each frame the body slides so
  its eyes are where the camera is (horizontally at `followRate`, vertically slowly within
  `liftLimits`, so a stride's rise and fall moves the arms, not the view).
- **A real body's hands are level with its eyes.** In Mixamo's aiming idle the right hand is 8 cm
  *behind* the eye: drawn honestly, nothing is in view. So the mesh is cut three ways by bone weight
  at start: forearms, hands and the lower upper arm on the FirstPerson layer, drawn by a stacked
  overlay camera (its own FOV, Settings > Video) sitting `armsViewOffset` behind and below the eye;
  the body without head on the main camera; arms and head in the shadows only. A triangle on a seam
  goes to the arms only if all of it is arm (the shoulder seen from the arms camera was a spike).
  The arms camera's offset fades out looking down (behind the eye in view space is above the
  shoulders then) and it tips down and drops at a sprint, so the clip's rifle-across-the-chest is seen.
- **Aiming raises the rifle to the eye; it does not lower the eye to the rifle.** The rear sight goes
  onto the camera at `ViewModelSpec.aimPosition`, the arms camera returns to the eye, both hands follow
  by IK (the right hand turned by the gun's grip frame, or its fingers lay flat along the receiver).
  The first version moved the arms camera down to the clip's low rifle: it sat inside the shoulder.
- **Looking down bent the chest under the eyes.** The additive aim put the whole pitch on the spine;
  now the spine takes `spinePitchShare` and the arms swing the rest at the shoulders. And the body
  steps back `lookDownBack` (0.22) looking down: the vest front is 15 cm ahead of the eye standing,
  the forward boot 41 cm, so the eye clears the vest and the boot stays in view.
- **The muzzle is where the drawn muzzle is seen**, not where it is: tracers and flash start from the
  main camera's point at the same screen position and depth (`PlaceMuzzle`).
- **Springs are sub-stepped** (1/120 s). In the unfocused editor a frame is 0.33 s, and the rifle's
  sway spring, stepped once, flung the muzzle 10^21 m away on the first frame.
- Opening a scratch scene unloads assets nothing in it uses: the preview loads the WeaponData after.
- Strikes are drawn by clips in `Assets/Animations/Mixamo/Player/` (the builder finds them by name,
  takes the mirrored side that throws with the wanted hand, and measures where the blow lands); a
  clip's time is driven by `MeleeStrike.StrikeProgress` so its blow lands on the damage frame. A strike
  with no clip is drawn the old way (MeleeStrike's offsets on the rifle, the right hand following).

### The full-body arms were rejected: a hybrid instead (2026-10-12)

His play-test of the full-body version (Desert Outpost, Level 23): the right hand huge, floating above
the rifle, fingers not round the grip, flat-coloured, filling half the screen; running looked wrong;
running and firing hid the gun. The cause is structural: Mixamo clips are third-person animation, and
their arms and hands do not line up from a camera inside the head. Now:

- **Arms and gun are the first-person view model** (`ViewModelRig`, the pack's FP_Arms with textured
  gloves and sleeves), IK-locked to the gun's grip points with baked finger holds, posed in code. They are
  on the FirstPerson layer under the arms camera, at true size (they were 14%/10% over life), with the
  camera set back `eyeBack` (7 cm) from the eye, and at the eye when aiming (else the stock, which ends
  at the cheek, sat in front of it as a tan blob).
- **The arms camera has post-processing on.** Off, the overlay was drawn after the stack's tonemapping:
  white gloves and a flat grey rifle, which is the "flat untextured skin" he saw.
- **The body is legs, kick and shadow only**: hips and legs drawn (two-sided, so the waist cut shows
  cloth), everything above shadow-only, with a shadow-only rifle in its hand.
- The gun's walk bob rides `PlayerMotor.StepPhase` (lowest on each footfall), not its own clock.
- A single punch keeps the rifle in the left hand, laid across the lower left; the double punch is a
  left jab then a right cross with the rifle on the back.
- `FPSKitPlayerShots` plays a real arena and drives the player through every pose with the touch
  inputs. It acts once per *game* frame: counting editor ticks, the heavy Fairground ran through its
  timeouts while game time moved a tenth of a second. It waits out the level's briefing first.

Blackout (Level 23) findings: the "red tint" was the HUD's damage overlay, a plain full-screen image
with no sprite (flat red over everything on each hit); it now gets an edge-vignette sprite at runtime.
The colour fringing is `PlayerCondition`'s split on a hit (intended). The red line was most likely an
incoming tracer. The empty minimap square was the frame left on screen when Blackout hid only the map's
view; the whole minimap now goes dark.

## Enemies answer a blow on its frame, and lose limbs only to heavy weapons (2026-10-12)

- **The hit-stop was the delay.** On a landed blow it set `Time.timeScale` to 4% for 45-120 ms, so the
  enemy's springs, knockback and ragdoll barely moved: the reaction looked late. Now only the player's
  strike holds (`MeleeStrike.StartHitStop` shifts the strike's own clock); the world runs on.
  VerifyCombat measures blow-to-movement per strike (`EnemyBody.ReactionLatencyFrames`): 0-1 frames.
- **Shoves did nothing to root-motion bodies.** `EnemyAI.ApplyShove` moved the agent, and the motor
  then set the agent from the clip; it now goes through `EnemyMotor.Push`.
- **The player could stand on an enemy**: the controller steps onto anything under its step height,
  and an enemy's leg and arm hitboxes are. `PlayerMotor.OnControllerColliderHit` slides it off.
- **Culled enemies froze their hitboxes**: with `CullUpdateTransforms` an unseen body's bones stopped
  where it was last seen while its root walked on. Within 35 m enemies always animate (`EnemyMotor`).
- **A death clip needs the killing blow from `Health.LastDamage`**: `Died` is raised before `Damaged`.
  And a burst of ordinary rounds reads "blown back" by its total; only a heavy one skips the clip.
- **First-person arms**: the right hand at the hip sat below the arms camera's view (hip carry raised
  and moved out); the pack's bare-armed mesh under the gloved one showed through as white patches;
  the gloves are the dark skin. Running uses keyframed stride clips (`FirstPersonMoves`) on the footsteps.

## A strike never moves the player, and a blow is heard only when it lands (2026-10-18, combat audit Part A)

Ishaan: "attacking must never move the player by itself ... my movement comes only from my movement
input." Everything below is measured by a batch check named after it.

- **No lunge.** A strike with an enemy within 3.6 m stepped the player up to 2.2 m in
  (`PlayerMotor.Lunge`), on top of walking: ~200 mm in the throw's first frame, 0.52-0.92 m in all.
  The lunge is gone (method, settings and the reach it added to the target search). The reach is the
  arm's or the leg's, drawn by the view model and the body; the body does not slide. Pad and touch keep
  the magnetism, a turn of the view only (`MeleeSettings.magnetism`); a mouse never gets it.
  `VerifyMeleeMotion` throws butt, punch, double punch, kick, fire and butt-then-fire, standing,
  walking, jogging and sprinting, with and without a target, on a flat floor of its own: no frame may
  move the body further (and forward) than the motor's own velocity. It must run on a floor of its own:
  on an arena's ground kerbs and seams make the controller step further than its velocity, and earlier
  trials' dropped rifles lie in the way.
- **Walking into a standing enemy does not climb it.** The controller stepped onto a reeling body's
  hitboxes (0.42 m up) and the old slide-off then pushed the player, sometimes forward. While touching a
  living, standing enemy the controller takes no steps, and on top of one it slides off along the
  contact's own slope. Bodies on the ground, alive or dead, are stepped over as before: corpses must
  never become walls.
- **Impact is decided at impact.** Line of sight is asked again as the blow lands, with the target
  search's masks, and the reach then is the strike's range plus `impactTolerance` (0.25 m, a target
  stepping back during the swing) -- it was +1.2 m, room for the lunge.
- **Three events, not one.** `AttackStarted` (the swing, with whom it is aimed at), `Landed` (the
  contact frame, with whom it hit) and `Missed` (the moment it would have landed). `PlayerNoise` makes a
  3 m movement whoosh on a swing and the 14 m Violence noise only on `Landed`: a miss is not a blow.
- **Nothing waits through a pause.** A press queued during a recovery is dropped whenever strikes are
  not possible: game time stands still in a pause, so the queue's 0.4 s never ran out and the press
  fired on unpause.
- **A crowd does not hide the target.** Every enemy is a dozen or more hitboxes; the 32-collider
  overlap buffer filled with two or three bodies near and could leave out the one under the crosshair.
  It doubles while full (the test has 112 enemy colliders in reach). `VerifyMeleeRules` covers these
  four; with the old rules put back, five of its checks fail.
- **`kickKnockback` is the fallback shove.** A kicked body that cannot fly (no ragdoll, or already on
  its way up) is driven back that far (`EnemyAI.Knock`'s fallback, which used a hard-coded distance).
- **The kick lands beside the face.** Leaned back 14 degrees and turned onto the crosshair, the boot
  covered over half of the enemy for five frames around impact. `kickLean` 8 and `kickAside` 8 (the boot
  lands 8 degrees right of the crosshair; the blow still goes to whoever is under it): no frame over
  half. `VerifyKickView` renders each frame three ways to measure it (needs `UNITY_GRAPHICS=1`).

### Dropped guns lie on what is drawn (`GunColliders`)

One box round all of a gun's meshes is its outline seen down three axes: the AK on its right side lay
on the plane of its bolt handle, 2 cm out from the receiver, and hung over the ground on a shelf nobody
could see; the plain body's fixed box floated it 15-59 mm or sank the magazine 112 mm. Boxes per part
were still wrong in kind (a box lies on a face where the gun touches along ridges). Now: convex hulls
of each visible part's own vertices, a long part cut into 10 cm lengths first; the rigidbody's centre
of mass comes from them; swept CCD (speculative let thin hulls sink 42 mm into a terrain heightfield),
set back to speculative before the body goes kinematic. `VerifyGunDrop`: rigged and plain bodies,
concrete, a mesh collider, terrain, 15/26-degree slopes, six orientations; the lowest drawn point and
the main part within 1 cm, the centre of mass over the drawn contacts, no jitter.

### Get-ups, frame by frame (`VerifyGetUp`)

Sample once per *game* frame: the limb test sampled once per editor tick, and two ticks on one frame
read as a stop then a double step. The root is not drawn: the hand-over moves it under the pelvis
(metres) and `AlignRise` turns it (up to 180 degrees) on purpose, which is what the "12.7 m pelvis
step / 180-degree root" readings were; judge the pelvis and the bones. The real pops were all after the
clip, at the hand-back: the look point jumping (the head now turns at most 240 degrees a second and
does not whip across behind the shoulder), overlays switched on at full weight (eased in over 0.35 s),
`RecoverPose`'s sine envelope (steepest at its start; now sine squared), and the pick-up's hand letting
go of the rifle for a frame. GetUp_Stomach_Zombie's own right-arm swing exceeds 25 degrees/frame at fast
rise speeds; the probe proves such frames are the clip's by sampling the clip alone at the same times,
and renders it (`zombie_arm_sheet.png`) to be judged by eye. The 25-degree bar is unchanged.

## An aware enemy looks you in the eye (2026-10-18)

Ishaan's screenshot: a soldier a metre away looked down past his left shoulder. `FPSKitFaceTest`
(`FPSKitBatch.VerifyFace`) measured the angle between the face and the player's camera, 1/3/10/30 m,
player left, right, above and below: **30 to 69 degrees off in every case** (Build/FaceTest/report_before_fix.txt).

- The head look assumed the clip's head faced the body's forward. In the rifle stance it is turned and
  tipped down to the sights, so the correction was aimed from the wrong start. It also looked at the
  chest (1.4 m) at 70% of the pitch. Now the face and chest directions are read from the avatar's rest
  pose (`EnemyBody.MeasureFacing`, `avatar.humanDescription.skeleton`: the model faces its root's forward
  there), and the head is turned from where the face actually points to the player's **camera**
  (`EnemyBrain.FacesPlayer`: alert and seen in the last 1.5 s; otherwise the brain's look point).
- The look direction itself turns at most 240 deg/s with an exponential approach (no snap), inside a
  neck's reach of the chest (75 round, 40 up, 50 down); past that the body turns. A point behind the
  shoulder keeps the head on its side (no whip across).
- Turning the neck carries the eyes a few centimetres: at arm's length that was 4-5 degrees. Once the
  look has arrived, the head alone takes the remainder, aimed again from where the eyes now are.
- Under `squareUpRange` (3 m) the chest turns square on by `squareUpShare` of the stance's blade and both
  upper arms turn back by as much, so the rifle keeps its aim and only the shoulders come round.
- Pain still owns the head: the look is weakened by 80% of the pain weight.

After: face to camera median 0.0-0.6 degrees in all 16 cases, worst frame 3.2; the muzzle within 0.3-2.5
degrees of its aim point beyond 3 m (up close, when it has walked into arm's length, 3-10 median: the
muzzle sits almost at the target). Pictures: Build/FaceTest/faces.png and faces_before_fix.png.

## Smooth animation: compression, blends, frame rate (2026-10-18, animation brief section 3)

- **Compression.** The enemy's Mixamo clips were imported with Unity's default keyframe reduction (0.5
  degrees). `FPSKitClipCompression` (`FPSKitBatch.VerifyClipCompression`) reimports all 126 files three ways
  and samples every humanoid bone at 60 Hz: the default strays up to 0.57 degrees from the uncompressed clip
  (the fingers in a reload, 0.40 in a breathing idle); `FPSKitMixamoImport` now uses 0.1, which strays under
  0.001. Clip memory (editor size): none 74.9 MB, 0.5 deg 29.9 MB, 0.1 deg 40.5 MB. The Low Poly Shooter
  Pack's own clips came uncompressed and stay so.
- **Blends.** `FPSKitBlendAudit` (`VerifyBlends`) lists every controller transition and every crossfade in
  code, in seconds; a cut is under 0.07 s, mush over 0.45 s. The one cut: the death clip crossfaded in
  0.06 s while every other layer (carry, sidearm, injured arms) dropped to nothing in one frame. It now
  eases in over 0.12 s, the other layers out over the same (`RagdollController.FadeIntoDeath`).
- **Interpolation.** Already on for every visible body: dropped guns, the 13 ragdoll bones, severed limbs,
  gore. A frozen corpse turns it off once it is kinematic and still.
- **Animator culling.** Already as asked: `EnemyMotor` animates always within `animateAlwaysWithin` and only
  culls an unseen enemy further off (a seen one is never culled).
- **Frame rate.** Settings > Video: VSync (paces to the display) and, with it off, a frame limit of 60, 90,
  120, 144 or unlimited (`GameSettings.FrameLimit`); a phone keeps 30/60 and battery saver. Note the two
  reduced arenas (Night Citylife, Abandoned Fairground) carry `ArenaPerformance`, which holds them at 30 for
  the laptop's heat: left as it is.

## The view is a pair of eyes (2026-10-18, animation brief section 4)

`EyeCamera` (on the player, added by the motor; values in `EyeCameraSettings`, Resources) moves the camera
under the motor's holder, in LateUpdate after the motor and before the arms: the motor keeps the turn, the
eye height and the footsteps; the head's own motion is all here, so it cannot accumulate and the aim is
never delayed. Steps on `PlayerMotor.StepPhase` (the head lowest just after each footfall, over the planted
foot side to side), by gait from a careful step to a sprint; inertia on springs (lag and pitch on starting
and stopping, lean against a sidestep, a little roll into a turn); a sprung landing; breathing that gets
fast and deep after a sprint; aiming leaves 15% of the motion and 35% of the breath; Head Bob scales all of
it; motion blur only if switched on. Springs step in 1/240 s slices, so 30, 60 and 144 fps move alike.

`FPSKitEyeCamTest` (`VerifyEyeCam`), the same script before and after (Build/EyeCam/report_before.txt,
report_after.txt): bob up-down careful step / walk / jog / sprint 2.5 / 3.5 / 3.8 / 5.4 mm before, 3.6 /
10.6 / 18.6 / 34.9 after; aimed walk 1.2, crouched 4.1 (before, crouched was over half a jog's); the head's
low point 0.11 of a step after the footfall (before 0.65: mid-stride); landing 32 mm sprung back in 0.45 s
(before 71 mm in one frame, the worst head acceleration 1732 m/s² at 144 fps; now 85).

## The arms move like the pack's, on our own arms (2026-10-18, animation brief section 5)

The Low Poly Shooter Pack (Free Sample) is used for its motion only. Its arms rig is the same Unreal
mannequin skeleton as ours, but binding its clips to our bones would bring its proportions and its rifle's
geometry with them; instead `FPSKitFirstPersonClips` samples each clip on its own rig (whose root is the camera)
and stores what our view model can use (`FirstPersonClips`, Resources): the gun bone's turn and shift from the
pack's idle (or aimed) pose re-expressed about the right hand's grip, and the left hand's path on the gun.
`ViewModelRig.PlayClips` plays them about our own grip and the IK keeps both hands on our gun:

- the walk's swing for walking, jogging and firing on the move (bigger with speed), the aimed walk's down the
  sights, the sprint's swing on our own sprint carry; all on the footsteps, the gun lowest 0.07 of a step after
  the head (the arms carried by the body, a moment late), and the idle's breathing standing still;
- the arc between hip and sights, scaled to the gun's own aim time (the pack's 0.5 s arc squeezed into our
  0.08 s was a jolt);
- every shot's kick played to its end and summed, so a burst never jumps back to the start;
- the reload stretched over the gun's reload time, the left hand on the pack's path, the magazine taken into
  the palm as it leaves the well and seated again on the pack's own beats (out 0.16, seated 0.55; the empty
  reload's bolt at 0.63), which the reload sounds now use;
- the draw from below the frame.

Two of the pack's poses are a game's, not a soldier's, and are not used as they are: its sprint swings the rifle
flat across the body, muzzle left (our own low carry stays, with its swing on top), and its reload lifts the
muzzle some 60 degrees (played at 40%, `reloadTurn`). The samples are joined by a Catmull-Rom curve: straight
lines between 30 Hz samples turned the motion in a corner every 33 ms, which showed at 144 fps.

Also: `WeaponSway` measured the look in degrees a frame (at 120 fps the gun swung half as far as at 60) and
smoothed with `Clamp01(k dt)`; it now uses the turn rate and an exponential, and the head's bob reaches the
gun through a spring (`headLag`). The aim's pose and zoom ease in and out (the aim's progress is a straight
ramp). The footsteps come off the legs' own clips (`PlayerBody.StrideCycles`): about 4 steps a second at a jog
where the distance count gave 7.7. The legs' clips are asked for `PlayerBodySettings.legPace` of the body's
speed (1.17 walking, 0.92 jogging, 0.81 sprinting): their feet do not move at their measured speeds, and a
planted foot slid back 1.1 m/s at a jog and 1.9 at a sprint; now -0.19, +0.01 and +0.08 m/s along the travel.
The left arm is about 78 mm short of its place on the handguard at rest (as built: the hand sits further back on
it); the clips add at most 13 mm to that.

## More of the body and the gun in a fight (2026-10-19)

Ishaan's ask after the play-test: a little more of the arms, legs and rifle in view while fighting, only then, eased
in and out over 0.1 s, never down the sights. All in `PlayerBodySettings` "Fighting": firing from the hip lifts the
rifle up and in (`hipFireLift`, held `fireHold` after the last shot so a burst is one lift), the rifle butt the
same (`buttLift`), the punches drop the shoulders and bring them forward (`punchArms`) and throw each fist wider and
lower (`punchWiden`/`punchLower`; the guard half as wide and no lower, since a lowered guard put the double punch's
returning fist off the corner), and the kick leans further and slides the body forward under the eye
(`kickRise`/`kickReach`): VerifyKickView still finds no frame with the boot over half of the target.

`FPSKitPlayerShots.BatchFight` / `BatchFightPhone` (with `-fpskitTag`) shoot hip fire, rifle butt, punch, double punch
and kick at impact, on a desktop and as a Pixel 7 with the touch controls, and measure what of the HUD the player's own
body and gun cover (the frame drawn again without them). On the phone the kick carried the rifle flat along the bottom
with its stock under the fire button (31% of it); `handsetKickGun` slides it left and down through a kick: nothing of
the player's is under the fire button in any of them now. The ability slots sit over the left forearm at the hip in
every pose, fighting or not, as built; the right hand is clear of them by 30 px or more.

`Tools/unity-batch.sh` now keeps the laptop under 100 C: it waits for the CPU to cool below 80 C before starting,
pins Unity and everything it starts to the eight efficient cores (threads 8-15; on the performance cores' 0-7 a compile
check still went over 95 C three times), with as many job workers, and freezes the job above 95 C until it is under 80
(UNITY_CPUS, UNITY_START_BELOW, UNITY_HOT, UNITY_COOL).

## VerifyCombat's "no damage" coin flip (2026-10-19)

It failed about one run in two on "the player took no damage in 14s under fire". Four causes, all in the test:

1. **The window was wall-clock time.** The enemies live in game time, and a frame gives at most a third of a second of
   it. On a hot, throttled laptop (the failures came at 94-98 C) or while the batch script's heat guard froze Unity,
   the "14 s" held a fraction of that: frozen for 10 s on purpose, it held 4.3 s, the one enemy that had seen the
   player was on its first burst, and the run failed. The windows are now game time, every frame a sixtieth of a
   second from the fight on; the same 10 s freeze now passes.
2. **It tested noticing, not fighting.** The player was teleported in front of a calm, patrolling enemy; whether it
   turned and saw them in time is the perception's job (Stage 1), and some runs nobody did. The squad is now called
   in on the player's spot as the window opens (`EnemyBrain.HearCall`, what a comrade's shout does in play).
3. **It asserted luck.** A level-one Grunt spreads 5 degrees: from 12-20 m one round in five lands (400 rays with the
   game's own spread, against the player's collider), and bounding between firing spots it fired four to eight in the
   window. Now: the player is hit, or at least 3 rounds were aimed at them along a clear line, in 30 s of game time
   (it stops at the first hit, 0.6-9 s usually). That a hit registers is proven point-blank, where a round cannot miss.
4. **The reaction check counted a miss as no reaction.** Since a blow lands only in reach at impact, an alert enemy
   stepping back during the wind-up made the strike miss; the player is now held at arm's length until it lands.

After: 8 of 8 runs passed, cool; the counts per enemy (rounds fired, what its line met, its hit chance) are in the
report when it does fail.

## Fists when out of ammo (2026-10-19, combat audit Part B)

Out of rounds altogether (none in the magazine, none carried: only in a level that limits the reserve, since a gun with
an endless reserve never gets there), the gun goes to the ground and the fists come up. With rounds carried it reloads
as before. The player carries one gun, so the brief's "switch to another weapon with ammo" has nothing to switch to.

- **Once.** `Weapon` schedules the drop 0.3 s after the last round (or the dry trigger) and does it once
  (`DropForFists`); held on automatic, the trigger fires the last rounds and nothing more. Disarmed, nothing answers
  the trigger, the sights or the reload, and `MeleeStrike` keeps the fists up (no rifle butt: the punch key throws
  the jab and the cross).
- **The gun on the ground** is `GroundGun`: the player's own (`SpawnDropped`: the view model's gun, shaped by
  `GunColliders` as A2's enemy rifles are), or an enemy's rifle as it falls (`EnemyRifle`, `EnemyBody.DropGun`; which
  gun it is, by its meshes against the store's, and its rounds: three magazines less what that enemy fired,
  `EnemyAI.RoundsFired`). Taken while its owner lives, the rifle is lost to it for good.
- **Picking up** is `GunPickup`: the nearest gun in reach that the player is looking towards (empty ones only when
  rounds were kept for them), taken with `GameAction.Interact`: E (`ControlSettings.interact`, rebindable), the pad's
  D-pad up (every face button, bumper, trigger and stick click was taken), and on a phone the RELOAD button, which
  reads PICK UP with the hand icon while disarmed with a gun in reach: the one cell with nothing to do then, so no
  button moves under the thumb. Armed, picking up swaps: the gun in the hands goes down with what is left in it.
  An enemy's gun is taken at its baseline (the store's upgrades are the player's own gun's); the player's own gun
  taken back has its upgrades re-applied. A gun taken up empty with rounds carried is loaded once the hands are free
  (the fists going down cancelled the reload started at the pick-up).
- **Ammo boxes** while disarmed: the player's own gun within 12 m (`Pickup.rearmReach`) is taken back up with them;
  further, they are kept (`Weapon.StoredRounds`) and go into it, or one like it, when it is taken up.
- **HUD**: the weapon panel shows the fist icon, FISTS and PICK UP A GUN; a prompt below the punch prompt names the
  gun in reach and its rounds. The instructions say how on each device.

`FPSKitFistsTest` (`VerifyFists`) runs all of it through the touch inputs (the key and pad as bindings); 20 checks.
Device shots: `FPSKitDeviceShots.Capture -fpskitOnly fists` (pc_fists, pc_fists_pickup, pixel7_fists_pickup).

## Captured animation (2026-10-19, motion capture Step 1)

Ishaan records himself acting a move on his phone; the pipeline turns the video into a clip for the player and the
enemies. Free, open-source tools only, nothing SMPL-based or non-commercial (`Docs/MOCAP_LICENSES.md`); how to film
is `Docs/MOCAP_RECORDING_GUIDE.md`. A captured move goes into the game only after he approves its preview.

**Where things are.** Videos in `~/MocapVideos/who_move_NN.mp4`, never in the project. The Python side is
`Tools/mocap` (its own Python 3.12 in `Tools/mocap/.venv`, MediaPipe's model files in `Tools/mocap/models`, per-take
working files in `Tools/mocap/work/<take>`, all gitignored; `setup.sh` rebuilds them). The Unity side is `FPSKitMocap`
(`FPSKitMocap.cs` the bake, `FPSKitMocapPreview.cs` the pictures and checks). Output per take in
`Assets/Animations/Captured/<Player|Enemy>/<Move>/`: `<take>.anim` (Humanoid, 60 fps, a key on every frame),
`<take>_mirror.anim` when asked, `<take>_fp.asset` (`CapturedFirstPerson`, player moves), `<take>_settings.asset`
(`CapturedClipSettings`, every tuning number) and `<take>_info.json` (source video, calibration, date, the settings
used and the quality numbers). The preview is `Build/Mocap/<take>_preview.mp4`.

    Tools/mocap/mocap.sh setup | calibrate calibration_01 | process player_punch_01 | preview player_punch_01 | test

**The steps.** `track.py`: MediaPipe Pose Landmarker (heavy) in video mode on every frame at the file's own rate, and
the Hand Landmarker on a crop round each wrist (a hand is too small in a full-body picture for its own detector).
`solve.py`: (1) points the tracker doubted are thrown out and filled by interpolation, as are *glitches*: a hidden arm
the tracker loses jumps faster than any hand moves (over 15 m/s) and back within a quarter second; (2) the hips' place
in the room from fitting the 3D points onto the picture through the lens (26 mm equivalent unless set); (3) scale and
every bone's length from the calibration clip (height 175 cm in `Tools/mocap/actor.json`); (4) One Euro smoothing run
forwards and backwards (no lag), per joint, its cutoff lowered where the tracker was unsure (a hidden arm is smoothed
harder than one in plain sight); (5) up from the performer standing straight in the neutral second at each end,
refined by the plane under the planted feet; (6) foot contacts. `FPSKitMocap.Bake` then puts it on the Survivalist
rig (the enemies' and the player body's): pelvis from the hip line, the first spine bone aiming the shoulders along
the performer's hip-to-shoulder line and the bones above turning the chest; each limb a two-bone reach along the
performer's directions at the rig's own lengths, then turned about its upper bone until the rig's own elbow or knee
hinge (measured from its muscles) lies across the bend; planted feet locked (hips lowered where a foot would be out of
reach, soles never through the ground); read back as Humanoid muscles, any beyond the rig's limits counted and clamped;
fingers from the hand model or the settings' shape; trimmed, eased, sped, looped, mirrored. The numbers it reports are
measured on the saved clip playing on the rig.

**First person.** The hands are taken from the eye along the chest's axes (the camera never turns for a strike),
cut to the strike alone (guard, blow, guard), and `ViewModelRig` plays them fitted to its own framing: the striking
hand's guard-to-blow path is turned and scaled onto the game's guard-to-reach (fighting framing included), the other
hand moves with it, only `PlayerBodySettings.capturedOffHand` (0.3) of it: filmed side-on it is the hand the body
hides, and the tracker's guesses at it wandered 40 cm in the synthetic take while the true off hand held its guard. `ViewModelRig.Captured` is set only by the preview until a move is approved.

**What was learned building it** (synthetic test: our soldier filmed acting `Punch_Right` the way the guide films
Ishaan, run through everything and held against the clip it came from):
- MediaPipe's 3D points are not square to the camera: taking the phone as level made the body lean ~15 degrees
  (19 cm mean joint error); up from the standing body: 15 cm. With a perfect up the floor is ~10 cm on this CG soldier.
- A punch thrown towards the phone comes out short and bent (depth is what one camera judges worst): the guide puts
  the camera side-on with the blow crossing the picture.
- The retarget alone (the clip's own joints fed straight in): 6 cm mean before the spine aimed the shoulders, 3.3 after.
- A culled Animator is never evaluated by a PlayableGraph in a batch run (nothing renders it): the checks read zero
  until the bake rig was set to `AlwaysAnimate`. A new scene opened in a batch run unloads loaded assets nothing in a
  scene holds: load after opening it.
- Unity Recorder records nothing in a closed-editor batch run (its capture needs a live Game view), so the previews
  are rendered by `FPSKitMocap.Preview` and encoded by Tools/mocap's own ffmpeg. The Recorder stays installed for
  recording from the open editor.
- Tracking on all eight efficient cores still went over 95 C sixteen times in 950 frames; the Python steps run on four
  (`MOCAP_CPUS`, default 12-15) under the same pause-above-95, resume-below-80 guard as `unity-batch.sh` (`cool-run.sh`).

## Desert Outpost: the pale-blue "L" and the spawn leash (2026-10-19, combat audit Part C)

**C1, the pale-blue L-shaped strip in the sky** was the *hold-ground objective marker* (`LevelObjective.Beacon`,
`UITheme.Coolant`), not arena geometry (no arena view, renderer sweep or ray probe found anything pale blue floating;
it only shows in a level that asks you to hold ground, which Desert's level 1 does). It was a 14 m flat disc 3 cm
thick laid level at one point plus an opaque 6 m pole: on a dune the disc stood out of the slope on its downhill side
and the pair read from across the sand as a pale-blue "L" hanging in the air. `Paint` asked for 35% alpha, but the
material stayed opaque. Now the edge and a faint fill are draped on whatever is under them (a ray per vertex) and the
column is a translucent beam: URP Lit switched to its transparent surface (a variant the game already ships, through
the blood materials), no shadows. Before/after: `Build/DesertC1/c1_before_after.png` (markers stood on the dunes ahead
of the player's start by `FPSKitPixelProbe -probeBeacons`).

**C2, earlier arena work:** all of it is in the checkout, committed inside 8858bf5 (the Fairground replan commit):
Industrial gate beacons (`BuildGateBeacon`), `CheckIndustrialPerimeter`, storm drains, dock bollards; Desert
sunshades (`FPSKitDesertVillage.Sunshade`), hamlet pads that cover their 33 x 51 m footprint (claim 34 m against a
30.4 m half-diagonal). Rebuilding Desert Outpost from the generator changed nothing in the town, village lane or farm
views (the scene already matched the generator). `VerifyBuild` targets Industrial Warehouse only (hard-coded theme).

**The spawn leash.** Desert used `BuildOpenZoneSpawnPoints`: twelve points on a ring out to 0.72 of the half-width,
spanning 324 m, so `LevelManager` raised the 158 m leash and warned on every level start. Now `BuildDesertSpawnPoints`
(`FPSKitDesertSpawns.cs`) does what the Fairground does: zones of points round the desert's places (base, town,
hamlets, farms, camps, watch posts), nearest the player's start first, each point on open ground at the place's edge,
inside the arena and out of the river; out of view is LevelManager's own test. 82 points in 16 zones; zone band
18-240 m; the leash is set from the points' real spread plus 40 m (600 m against 552 m): nothing culled on arrival,
no warning. `VerifyZone` now counts every point under zone folders (it read only the root's direct children).
Play check: `FPSKitBatch.VerifyDesertSpawns`.

**Walls meet the ground**, measured (`FPSKitPixelProbe -probeFootings`): of every upright column of wall in the town,
hamlets and farms, none of the walls, yard walls or the mosque has its foot 15 cm to 1.2 m above the sand. What the
sweep flags is meant to be off the ground: window frames, furniture, vehicles, and the shells' rounded bottom edge
(0.2 m) over their footing.

## The desert is a town (2026-10-20, rebuilt from scratch)

Ishaan: "I still not feel very realistic about the scenes, houses, trees, the cars, clothes, and every single object ...
I want a fully functional desert world with real market, people living area, roads, cars ... live people roaming".
His answers (asked once, all locked): a **Middle East town**, **1 km x 1 km**, **golden afternoon**, fully new (reuse
only what is realistic), **all districts** (souk + housing, landmarks, modern edge with junctions and stores, outskirts),
landmarks **grand mosque + minaret, citadel, palace, clock-tower square + bazaar gate**, civilians who **flee in fights**
and whose deaths **cost stars and score**, cars **parked, in traffic, drivable, and enemy technicals**, the
**Survivalist** enemies, **a third of houses enterable**, **PC full / phone reduced**.

`LevelTheme.desertTownZone` is the layout; `FPSKitTown*.cs` builds it, in this order (each reads what came before):

| pass | file | what |
|---|---|---|
| plan | `FPSKitTownPlan` | the fixed street plan (every road axis-aligned and straight; the roundabout the one curve), districts, landmark rects, farm plots |
| ground | `FPSKitTownGround` | a Unity Terrain 1.4 km across, roads carved in, four Poly Haven ground layers painted by rule, sky, apron, horizon mountains, edge |
| roads | `FPSKitTownRoads` | asphalt, paver pavements on concrete kerbs, the avenue's median, markings, stop lines, zebras, the roundabout |
| buildings | `FPSKitTownBuildings` | lots from the blocks; apartments with shops, villas with yards, row houses, the old town's alleys, courtyards and ruins |
| landmarks | `FPSKitTownLandmarks` | mosque + minaret, citadel + keep, palace + garden, clock tower, bazaar gate, covered souk, a neighbourhood mosque |
| edge | `FPSKitTownEdge` | gas station, checkpoint, garage, bus stop, junkyard, water tower, palm farms, oasis, highway dressing, wild desert, Bedouin camp |
| street | `FPSKitTownStreet` | lamps, signals (live), road and street-name signs, poles and wires, palms, benches, bins, litter |
| life | `FPSKitTownLife` | parked cars, wrecks, drivable cars, technicals, signal controllers, traffic routes, civilian prefabs and spots |

Things learned building it, worth not re-deriving:

* **The terrain is a real `Terrain`, and `_ground` is its heightmap** (1025^2 over 1400 m, 1.37 m), so `GroundHeightAt`
  is the surface walked on. Town ground is gentle (+-2 m over 500 m) and pinned during relaxation; dunes rise only by
  distance from developed land (`DuneWeight`, a chamfer distance transform on a 4 m grid); the citadel hill is a
  smoothstep plateau under 21 degrees with its ramp graded at ~10%; the 26 degree repose cap still applies (the car).
  Only four terrain layers: a fifth and sixth never rendered (Terrain Lit's second pass did not appear).
* **Roads drape on the uncarved ground (`_townBase`) and the terrain under every paved corridor is sunk 18 cm**, with
  skirts on pavement and highway edges -- so no bump of terrain ever shows through, and the step is never seen.
  Overlapping road pieces are the same material with world-metre UVs, so junctions need no geometry of their own.
* **Every mesh is built by `TownMesh`**: a submesh per material, world-metre UVs from each face's normal, winding from
  a stated normal (nothing can be inside-out). Buildings are merged per 64 m chunk.
* **Interiors cut exactly the outer wall's openings** (`Mass.groundHoles`), or the gap between the faces shows the sky.
  An outside stair is planned before the walls so the parapet is cut for its landing.
* **Reflections come from the sky HDR**: a cubemap made from a copy of it (`FPSKitTownAssets.ReflectionCube`), and the
  sun is aimed from the HDR's brightest pixel. With it, glass and water read; without it they were mud. It also made
  plaster and roads look wet, so smoothness is low everywhere (0.35 default, roads ~0.2).
* **Poly Haven FBX disagree on the up axis**: about half import lying down. `FPSKitTownAssets` stands each one up from
  its resting face (bounds start at y = 0, or end/start at z = 0). The scans are dense (boulders 60-110k triangles, one
  shrub 694k): the heaviest plants are not placed, dense meshes are culled sooner (`LODGroup` by triangle count), and the
  bulk of the stones and scrub is the kit's own light meshes. The pack's palm textures are near black: brightened
  through `_BaseColor`. Cliff scans scaled up looked like cardboard and were taken out.
* **Signs are real Arabic**, shaped by Pillow's raqm layout (`Tools/town/make_signs.py`); a sign's reading direction is
  set from the viewer's left, not the quad's first corner (three were mirrored before that rule).
* **The vehicle pack (BxB MVC) loads only with `com.unity.mathematics` in the manifest** (added), but it is a framework
  set up through its own wizard with its own input manager; the drivable car (`DrivableCar`) is written on `GameInput`
  instead, so it works on keyboard, pad and touch (RELOAD reads DRIVE / GET OUT).
* **Civilians** (`Civilian`, `CivilianDirector`): the user's Adventure man with Starter Assets locomotion and Mixamo
  idles/deaths; spawned round the player out of view, flee from gunfire/blasts into the nearest doorway (and are gone)
  or away; a death is counted (`CivilianCasualties`): two stars at most for one or two, one for three or more, 300
  points each, and the results line says so.
* **Traffic** (`TrafficDirector`, `TrafficCar`, `TownSignals`): routes generated in the builder -- right-hand lanes,
  curved turns, stop lines with their rule (signal, stop sign, give way), the roundabout anticlockwise -- driven by
  kinematic cars that brake for anything in front and stop with hazards when shooting starts.
* **Technicals** (`TechnicalTruck`): from level 3, 45-110 s in, a pickup with the .50 cal drives in off the highway,
  parks and fires bursts on line of sight until its gunner is killed; not a level enemy (the clock still ends levels).
* **Phone and web get the reduced desert**: `StageTouchScenes` runs `FPSKitReducedCopy` on the staged copy only.

What the reachability work found (2026-10-21), each worth knowing before touching navigation anywhere:

* **`NavMeshModifierVolume.center` defaults to (0, 1, 0).** A volume placed by its transform and sized by `size` sits a
  metre above where it was meant to: under the roofs it should have covered (134 roof islands) and over the citadel's
  wall-walk it should have stopped short of. `NoEntryBox` sets the centre to zero. **The City, Fairground, Industrial,
  MeshKit and Volcanic builders do not**, so their volumes are a metre high too; not changed, as each needs its arena
  rebuilt and re-checked.
* **`NavMesh.CalculatePath` has a search budget.** From the player's start to the citadel (580 m of dense streets) it
  returned `PathPartial` for the wall-walk and the keep roof; from the citadel courtyard both paths were complete.
  `VerifyTown` therefore proves an 80 m grid of ground points outward from the start, each from the nearest already
  proved, and proves every place and roof sample from those (`FPSKitTownTest.Reach`). A failure there is real.
* **Small places bake as slivers and the small-region cull takes them.** The first minaret (6 m square, 1.75 m lanes)
  baked a strip a few voxels wide up its ramps, each piece under `minRegionArea` 12, so nothing inside it was on the
  navmesh at all (an isolated bake with the cull off showed the slivers). Now 8 m square, 2.25 m lanes, 24 degree ramps.
  The same arithmetic set the roof stairs (1.2 m wide: one voxel left after a 0.5 m agent's erosion) to 1.6 m with a
  1.8 m parapet gap, and a tower's ring of merlons where the wall-walk ran through it (a 1 m gap) is left out.
* **A thing built across a doorway's way out closes it.** The minaret's upper stage stood straight off the balcony,
  across the doorway; the keep's door opened into the side of its own first flight; a villa's yard car parked across
  the back of the gate left a metre to the wall; 40% of gates were built shut. Enterable houses now always have an open
  gate, a shut gate puts the whole plot off the bake, and the yard car parks beside the gate.
* **The bake collects render meshes, so anything drawn counts.** Laundry on a roof line (cloth from 1 m to 1.75 m) left
  an agent no headroom and cut roofs in two: it is now its own mesh on the Backdrop layer with no collider. A row house
  built to its lot line hung side balconies 1.15 m into the villa yard next door, over that villa's roof stair:
  balconies are only on faces over a street. A course of block left 1.2 m in from the parapet on unfinished roofs walled
  off the stair's gap: the roof behind every gap is kept clear for 3.5 m (`StairClearing`).
* **Rows of wrecks nose to tail are walls.** The junkyard has a drive south from its gate and a second gap.
* Roof islands went 134 -> 5 of 3030 samples; `VerifyTown` fails above 1%.
* **After the findable causes, six per cent of the ground navmesh was still stranded** (VerifyReach: 1358 of 20817
  samples): the hollow middles of blocks whose houses stand on their lot lines, courtyards, the space under ramps,
  yards behind a neighbour's wall. So the town ends with `SealTownIslands` (`FPSKitTownSeal`): the baked triangles are
  welded into connected pieces, every piece not holding the player's start is covered by Not Walkable boxes on a 1 m
  grid (a cell only where its centre is on the island, which erosion keeps 0.5 m from every wall, so no box reaches
  through a wall; -0.8 to +1.2 m round the island's own floor), and the navmesh is baked again (+14 s). First run: 239
  pieces, 36 889 m2, 1569 volumes; VerifyReach then 0 of 19 743, roof islands 0 of 2987. It hides nothing a check
  needs: VerifyTown still proves the famous places and VerifyDesertSpawns plays the town.
* **Checks that broke on the new packs, not on the game:** the BxB vehicle packages pull in Entities, whose IL
  post-processor injects `Unity.Entities.CodeGeneratedRegistry.AssemblyTypeRegistry` (a static) into Assembly-CSharp,
  so the statics audit skips `Unity.Entities*` types; EasyRoads3D's import dialog and the packs' editor windows log
  "Canceling DisplayDialog" / "No graphic device is available" in batch mode, and Burst times out, so the play tests
  share `FPSKitPlayMode.IsEditorNoise`. VerifyTerrain measures any `TerrainCollider` as ground (the town and the
  fairground had no "Dune" chunks and measured nothing).
* **One press does one thing.** The touch RELOAD button reads PICK UP or DRIVE / GET OUT; `GunPickup` takes the
  queued press every frame unless the button reads DRIVE (then `DrivableCar` does), and `DrivableCar` ignores a press
  while PICK UP is showing. Leaving it queued (the first version) let a stale press pick a just-dropped gun back up.
* **The reflection sky has its sun taken out** (`FPSKitTownAssets.ReflectionCube`, a clamped EXR copy): a straight copy
  of the HDR kept a sun disc thousands of times the sky, which even the blurred mips of a rough surface reflected, and
  every road facing the low sun shone wet. Poly Haven's `white_plaster_rough_01/02` and `concrete_wall_008` are green
  with algae in spite of their names and read as moss: not used. The oasis hollow was flat-bottomed, so the pond lay
  under the ground: it has its own banked basin and the water stands under the lowest point of its rim.
* `FPSKitTownTest.Probe` (batch) writes `Build/TownProbePoints.txt`: what stands at given points, height maps of the
  navmesh round awkward places (upper case = proved reachable), and an isolated bake of a landmark with and without the
  cull. Point it at whatever fails next.

## Real facades (2026-10-21)

Ishaan, with two reference photos (buff brick with arched, keystoned windows; a cut-stone block with sills, string
courses, a bracketed cornice and a rusticated base): "Current buildings are very pale and artificial ... I want very
clean sharp real buildings ... very sharp details of the buildings, windows. Forget about the size."

`FPSKitTownFacade` gives every new building one of three styles that a Middle East town really has: **buff brick**
(Baghdad), **cut limestone** (Amman, Jerusalem) and **plaster** (the modern blocks), each with its dressings:
windows 0.3 m deep in their reveals; joinery with thickness (frame, double-hung sashes or casements or sliding panes,
glazing bars, fanlights in arched heads); heavy stone sills; brick arch rings with keystones and springers, stone
surrounds, hoods on the first floor; roller-shutter boxes with the slats part way down on the plaster blocks;
string courses, a cornice (frieze, bed moulding, corona, crown) with dentils and brackets, quoins; a rusticated
ground floor under shops; iron balconettes and balconies on French windows over a street. Openings can be arched
(`TownMesh.WallWithOpenings`, segmental or round, the reveal head following the arc).

* **The fine work is a second mesh per chunk** (`Detail_x_z`): no collider, `NavMeshModifier.ignoreFromBuild`, a
  `LODGroup` culling it below 0.3 of the screen (about 180 m). First build: 1.5 M triangles in the chunks, 4.2 M in
  detail. **Scene meshes are compressed** (`MeshUtility.SetMeshCompression`: Low for chunks with colliders, Medium
  for detail): uncompressed the scene was 852 MB, compressed 289 MB.
* **Tile textures from what is in them, not from the stated size**: `brick_wall_003` claims 4 m and holds 16 courses
  (75 mm courses means 1.2 m); at 4 m every brick was 25 cm. `beige_wall_002` is a 4:1 image stretched square.
* **Tint by numbers**: the tint is the wanted colour over the image's mean (buff brick ~(195,160,110), limestone
  ~(205,190,160), white plaster ~(232,226,214)). Tinted by eye, a dark source (beige_wall_002, mean 130,110,85) made
  brown boxes and brick came out orange. A source needing more than ~1.6 is swapped for a lighter one.
* **Glass reflects what is round it**: a dark dielectric is a navy card, and metallic over a dark albedo only
  reflects dark; grey 0.16 at 0.85 metallic over a reflection sky that has the ground and a dull town band below 12
  degrees (`ReflectionCube`) gives dark street reflections at eye level and sky when looking up. Curtains and
  venetian blinds behind the glass are a dark cloth and slats, not flat colours.
* New Poly Haven textures (CC0): `Tools/polyhaven/fetch.py <dir> <id> ...` fetches just those, `pack.py` merges them
  into the staged manifest. Facade textures get anisotropic 16 and the high-quality format.

## The town must fit in the editor's memory (2026-10-21)

Ishaan: "I can't able to play the dessert scene. The unity got closed automatically." Not a crash: **earlyoom** (the
system's low-memory guard) killed the editor at 6.6 GB resident when it reloaded the desert scene leaving play mode,
with swap full (journalctl: `earlyoom ... sending SIGTERM to process ... "Unity Main Thre"`). Measured with
`FPSKitTownTest.Memory` (batch) and `/usr/bin/time -v` round `VerifyDesertSpawns` (open the scene, play, leave play):

| | before | after |
|---|---|---|
| peak resident, play and leave | 5.7 GB | 4.0 GB |
| GameObjects | 92 062 | 29 050 |
| facade detail meshes | 864 MB | 243 MB |
| textures | 797 MB | 552 MB |

What it was, largest first:
* **Mesh colliders on dense props: 17 M collider triangles**, cooked by PhysX at load. A prop over 2.2 m got a
  non-convex `MeshCollider` on *every* mesh filter, every level of detail included; a boulder scan is 60-110k
  triangles. Now: the coarsest level only, convex when it is over 3000 triangles (a hull of at most 255 faces).
* **Parked cars: 224 objects each** (fifty parts at five levels of detail), 63 000 in all. A parked car is now its
  pack car with each kept level (0 and 2) merged into one mesh, a submesh per material, shared by every copy
  (`ParkedCarPrefab`, FPSKit_Generated/Town/Parked): 3 objects. Traffic and drivable cars keep the full prefab.
* **Facade detail**: joinery and dressings only on faces over a street; thin members a single face; no tangents
  (detail materials are normal-map-free copies, `*_Plain`); dentils, brackets and quoins as faces, not boxes.
* **Textures**: normal maps 1K and masks 512 for walls and ground, albedo 2K in the standard compressed format.

The editor baseline for this project is 1.7 GB (before any scene): the store packs, Entities and Burst from the BxB
packages. Opening the town adds about 2.7 GB of loaded objects on top of its assets. Check the peak after any change
that adds objects or colliders by the thousand.

## Lighting pass: a 43-degree sun, 4096 shadows, SSAO, street probes (2026-10-21)

Asked for (a pasted checklist): linear colour, crisp shadows close to the player, SSAO and ACES with +10 contrast, a
diagonal 45-degree sun putting one side of each street in shadow, baked GI, and a reflection probe on the main street.

* Already so, and left: linear colour space; ACES (`CreateVolumeProfile`) and contrast +10 (the desert theme); soft
  shadows on the sun; shadow distance 50 m (High) / 60 m (Medium), already under the 100 asked for.
* **Sun**: the late-afternoon sky had its sun at 19 degrees, and the light is aimed at the sky's own sun so shadows and
  sky agree. Swinging the light to 45 alone would have put them at odds, so the sky changed: Poly Haven
  `kloofendal_43d_clear_puresky` (`FPSKitTownAssets.TownSkyId`), turned (`TownSkyRotation`, from its brightest pixel)
  so the sun stands at yaw 45, diagonal to the street grid: elevation 42.9, azimuth 45.0. Shadow strength 0.6 -> 0.8
  in the theme (deep, still not black: bounce light and sky ambient stay).
* **Shadow maps** 4096 on High (`FPSKitQualityTiers`), 2048 on Medium (as it was).
* **SSAO** back on, High only: half resolution, 8 samples, bilateral blur, depth+normals, radius 0.35, intensity 0.65,
  direct-lighting 0.25. It was off since 2026-10-03 for black grain on the old desert's rounded mud brick (4 samples,
  Gaussian); straight walls and the edge-preserving blur do not show it. Watch the other arenas for it.
* **Reflection probes**: 8 box-projected realtime probes down the avenue and the boulevard, refreshed once on load
  (`PlaceStreetProbes`), 128 a face. Not baked: the scene is rebuilt from code. The phone copy removes them.
* **Not done: baked GI** (Mixed sun, Contribute GI statics, Progressive GPU). The town is regenerated on every build,
  so every build would need a lightmap bake after it; a kilometre of town with ~4 M triangles needs lightmap UVs
  generated for every procedural mesh and a long GPU bake on a laptop that throttles at 95 C; and lightmaps go to
  the phone and web copies. The SSAO, the probes and the bounce light carry what baked bounce light would.
* `CaptureViews` now renders with post-processing (grade, ACES, SSAO), but edit-mode captures still show no sun
  shadows by either render path: judge shadows from `FPSKitPlayerShots` (it plays the scene). Its batch runs do not
  exit on their own: stop the Unity process when the shots are written, or it holds the project lock.


## Muzzle-flash light, the gun's shadows, light probes (2026-10-21)

Asked for, after the lighting pass: a muzzle flash that lights the street for a split second and casts shadows; the
first-person gun shadowed like the world round it, with ambient occlusion in its parts; light probes so the civilians,
cars and the player's body take the light of where they stand; and reflection probe blending on.

* **The flash's light** is `FPSMuzzleFlashLight` (runtime, global namespace): a warm amber point light (1, 0.70, 0.40)
  switched on for one shot, 0.04-0.05 s, full at the shot and falling as 1 - t^3, brightness and reach jittered 15% so a
  burst does not strobe evenly. The player's gun fires it from `Weapon.PlayFireEffects` (`Weapon.muzzleFlashLight`;
  the old plain `muzzleLight` path stays for a weapon without one). The enemies' rifles replay the generated
  `MuzzleFlash.prefab` once per shot, so its `FlashLight` child has `flashOnEnable` and flashes whenever it is switched
  on (dimmer: 7 against 10, 9 m against 11).
* **Only the player's flash casts shadows**, and only on High: a point light's shadow draws the scene six times, and a
  squad firing together would be a dozen of them. `FPSKitQualityTiers` turns additional-light shadows on for High only
  (2048 atlas); the flash asks for the lowest per-light tier (256 a face). Elsewhere it lights without shadows. URP
  refuses `additionalLightsShadowResolutionTier` outside play mode, so the builder writes the saved field
  (`m_AdditionalLightsShadowResolutionTier`) through a `SerializedObject`.
* **The gun was uniformly lit** because its overlay arms camera (`ViewModelRig.BuildArmsCamera`) had shadows off and the
  view-model renderers neither cast nor received. Now the arms camera renders its own shadow pass and the view model
  casts and receives in it: that camera sees only the FirstPerson layer and ten metres, so the sun's cascades are spent
  on the gun and hands alone and they shadow each other crisply. No bias was changed: URP's bias is in shadow texels,
  and the texels here are a fraction of a centimetre. The main camera culls the FirstPerson layer, so the gun's shadow
  never lands on the world it is not in.
* **The town's shade on the gun**: the arms camera's shadow pass holds nothing of the town, so in the shade of a building
  the gun stayed in full sun. `FirstPersonShade` (added by `ViewModelRig` to the arms camera) casts three rays from the
  gun towards the sun every 0.05 s; the blocked share, eased at 14 a second, dims the sun by that share times its
  shadow strength while the arms camera renders (`RenderPipelineManager.beginCameraRendering`) and puts it back after.
* **The hands' fill light was what kept the gun flat.** `HandsFill` (2026-10-03: a point light 0.25 m over the hands,
  intensity 3, for the desert-style arenas, when the view model had no shadows and a low sun left the rifle black)
  is, half a metre away, about ten times the sun. With it, the gun measured the same in the sun, in a building's
  shade, and with the sun switched off for the arms camera altogether (`FPSKitPlayerShots` poses `shade`, `shadeoff`,
  which report the sun's brightness the arms camera drew with). It is gone from the desert town, where the light
  probes, the bounce light and `FirstPersonShade` light the gun as the street round it; the other open arenas keep it
  until they have probes. Measured after (tonemapped handguard against the pavement): in the sun 106 against 122, in
  the shade 69 against 85, the same ratio sun to shade as the street. The gun reads darker than before, most of all
  facing into the sun (its back is what is seen) and in the near-black gloves; a weak fill can come back if that is
  too much, but anything near the gun outshines the sun (inverse square). See it: `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKit.EditorTools.FPSKitPlayerShots.BatchLight`
  (stand, shade, shadeoff, shadefire; stop Unity after, it does not exit).
* **SSAO on the gun**: URP 17 (Render Graph) runs the renderer's features per camera in the stack, so the arms camera
  gets the SSAO pass on its own depth and normals; nothing to add.
* **Light probes** (`FPSKitTownProbes`): one `LightProbeGroup` of about 2250 probes, two heights each (0.7 and 2.4 m):
  the avenue's and boulevard's pavements every 8 m, carriageways every 16 m; three columns 1.5 m apart wherever the
  sun meets the shade along them (found by casting towards the sun every 2 m); every doorway; every civilian spot; a
  40 m grid over the rest. None inside anything or walled and roofed in (a probe inside a building is black and bleeds
  through its wall).
* **Probes are empty until baked**, so the build ends with a bake of probes only (`BakeTownProbes`, after the scene is
  saved, then saved again): the building chunks, landmarks, roads and edge structures are Contribute GI (they block
  the sky and bounce the sun) with Receive GI from probes and probe usage off (they keep the ambient they had, and get
  no lightmap); everything else has Contribute GI cleared (the terrain and some prop prefabs come static, and the first
  bake made two lightmaps of them). The sun is Mixed and the bake Baked Indirect: its direct light and shadows stay
  realtime. CPU lightmapper (it runs headless), about 25 s, 0 lightmaps. Output: `Scenes/DesertOutpost/LightingData.asset`
  and `Scenes/DesertOutpost_Lighting.lighting`. The phone copy keeps the probes (they are cheap) and drops the
  reflection probes.
* **Bug: a bake with no probes.** One build in five or so (2026-10-21) the bake finished, said done, and kept none (the
  lighting data 19 KB instead of 1.6 MB); the full log was lost. `BakeTownProbes` now bakes again from a cleared GI
  cache (twice at most) when it keeps under 90% of the probes placed, and `VerifyTown` fails if the scene's light
  probes are not baked or any lightmap was.
* **Bug: everything flat white.** The first bake took the 8 realtime street reflection probes in with it and captured
  them headless, with no graphics device, into blank cubemaps (`ReflectionProbe-N.exr`); the lighting data then
  handed those to the probes in play, and everything inside their boxes (roads, near buildings, palms, the gun) drew
  flat white. Either alone was fine (proved by building without each). The bake now switches the reflection probes off
  while it runs and deletes any `ReflectionProbe-*` capture in the scene's lighting folder.
* **Clamped skybox**: the sky is drawn from `<sky>_display.exr`, the HDR with its sun disc clamped as the reflection
  cube's is (the raw disc is 65 504 times white and blows out any probe that renders the sky). Not the cause of the
  white, but kept.
* **Reflection probe blending and box projection** were already on in all three pipeline assets; `FPSKitQualityTiers`
  now writes them, so they cannot drift. (`PC_Renderer.asset` has no such setting: it lives on the pipeline asset.) The
  street probes blend over 6 m at their ends.

## EasyRoads3D and the BxB vehicle packages removed (2026-10-21)

Both opened windows on every editor start: EasyRoads3D a modal "Import URP Package" question (its URP 17 shaders were
never imported), hidden from the taskbar on his Wayland desktop, so the editor sat waiting for an answer he could not
reach and looked hung; BxB's Multiversal Vehicle Controller its Setup Wizard, which would rewrite layers, physics and
input for MVC. Neither was used: the town's roads are built in code, and cars drive with `DrivableCar` (MVC's DLLs
never loaded in this Unity version). Nothing in the project referenced a file of either (checked by GUID across every
text asset; the scenes are generated by code that never loads them).

Moved out of the project, not deleted, to `~/FPSKit_removed_packs/2026-10-21/`: `Assets/EasyRoads3D`,
`Assets/EasyRoads3D scenes`, `Assets/BxB Studio`, `Packages/dev.bxbstudio.{mvc.community,inputs-manager,utilities}`
(481 MB) and `ProjectSettings/EntitiesClientSettings.asset`. With them went the packages only they pulled in: Entities,
Visual Scripting, Scriptable Build Pipeline (72 packages resolved before, 65 after; `packages-lock.json`). The desert's
play test peaks at 3.85 GB instead of 3.99. `FPSKitTownAssets.DumpVehicleApi` (an API dump of MVC's DLLs) is gone.

## Shop fronts in depth, the retail cornice, the foundation course, cover outside the shops (2026-10-21)

Asked for (a pasted brief): "the shops are too flat and look like texture cards" -- storefronts recessed 0.35 m with a
5 cm frame round every door, window and shutter; signs as plates of their own 10 cm off the wall under a concrete trim
that shadows them; a stone ledge between the shops and the flats; a concrete foundation at the pavement; and cover
outside the shops for the fighting. Before: a shop was a hole with a 0.2-0.32 m reveal, the shutter 6 cm behind the
face, no glass or door, the sign a quad on a 4 cm board, a 6 cm plinth strip.

* **How it is layered** (`FPSKitTownShopfront.cs`, called from `BuildMass`): the wall is cut as before
  (`WallWithOpenings`), the reveals (`Reveals`) are now `ShopRecess` (0.35 m) deep for a shop, and everything of the
  shop is built on the storefront line 0.35 m in, outward in planes: glass at 0, frame fronts +0.05 (`FrameProud`),
  the shutter's curtain +0.10, its guides' fronts +0.15, its box's front +0.25 (still 0.10 behind the piers). Big
  pieces (glass, stallriser, shutter and box, sign plate and hood, cornice, foundation) go in the 64 m chunk mesh, which
  has a collider and is in the navmesh bake; thin members (frames, mullions, door stiles and rails, push bar, shutter
  guides and bottom bars, sign brackets, drips) go in the detail mesh (no collider, culled at a distance), as for the
  rest of the facade.
* **States**: open behind glass, open to the street, half shut (glass below the shutter), shut. A glazed front is a
  granite stallriser (0.45 m) under display glass with mullions every ~1.3 m, a glazed door a metre wide at one end or
  the middle with a kick panel, stiles and a push bar, a transom at the door's head and a fanlight over it.
* **Shop glass** is its own material (`ShopGlass`): alpha-blended with Preserve Specular off, so its reflections fade
  with its alpha. With the windows' premultiplied glass (reflections at full strength, right for a window with a dark
  room behind it) every pane reflected the bright street and read as milky grey. Open shops' insides are a lit
  painted wall (`ShopInsideLit`), half-shut ones dark.
* **Opening and fascia**: the opening is now `ShopOpeningH` (2.7 m on a 4 m ground floor, 2.9 on 4.2), leaving the
  fascia for the sign and its hood under the cornice. The sign plate is as big as the fascia allows at the atlas's 4:1.
* **Retail cornice** (`RetailCornice`, from `FaceDressings` with `shopCornice`): architrave, bed moulding, a corona
  0.34 m out with a drip, a weathered top; its top 10 cm under the first floor so a balcony slab sits on it; it replaces
  that floor's band or string course on the shop face, runs on past a free corner, stops flush at a party wall.
* **Foundation course** (`FoundationTrim`) on every modern face but party walls: 0.45 m over the floor, 9 cm proud,
  weathered top, run past free corners; under an opening down to the floor it rises only to the threshold (a step's
  nosing, and the wall under a raised shop floor in concrete). Concrete grey from the render texture
  (`concrete_wall_008` is green). Old houses and party walls keep the thin plinth.
* **Door and window frames**: every modern door has a frame 5 cm out of its leaf (`DoorFrame`); window frames now
  stand 5 cm out of the glass (was 3.5).
* **Random sequence**: `ShopFront` makes the same draws from the building's sequence, in the same order, as the old
  flat front (state, shutter, goods, sign, awning); its new choices come from a sequence seeded by its position. The
  rest of the town comes out exactly as before.
* **Cover outside the shops** (`FPSKitTownCover.cs`, `SpinShopCover`, after the street furniture, before the bake, on a
  sequence of its own): crates three high, a generator on its crate with a jerrycan, a street electrical cabinet, a
  commercial bin, against the wall in front of piers, face ends and shut shutters only; never at a door or stair, on
  anything already there (a box check against the colliders), within 6 m of another, or leaving under 1.6 m to the
  kerb. 215 groups along 207 shop faces, 0.91-1.28 m high. The pavement is judged at a group's front edge: lots begin
  0.4 m beyond the road's corridor (`Edge`), and a shallow group's middle is over that strip (every cabinet was
  rejected until this was found: crates, generators and bins came out exactly 40:22:20).
* **Cover nodes**: each group a metre high or more has a `CoverSpot` (runtime, registry reset on load) with its
  measured size; `EnemyBrain.FindCover` also tries the spots beside and in front of near ones, judging low cover
  (< 1.3 m) at crouched height (0.95 m) -- how it is used: head down under fire, up to shoot. A first step towards the
  Stage 4 cover bake (Docs/ENEMY_AI_PLAN.md), which can take these over.
* See it: `CaptureViews` shots 26-29 (shop fronts, a side street's pavement, a shop row's base).

## Brighter, shops varied, people and cars lit by the probes, bullet impacts (2026-10-21, second pass)

Asked for (a pasted brief): the game too dark overall and the gun too dark in shade; too many shopfronts alike;
the 15 cars and 60 civilians disconnected from the light of the street, the people too dark; a bullet impact system
(marks, concrete dust, metal sparks and flash, pooled, marks gone at 30 s).

* **Brighter**: the desert theme's three ambient colours 15% up, post exposure 0.05 -> 0.25 (+0.2 EV), the sky drawn
  at exposure 1.1 (was 1.0). Shadows as deep as before (strength 0.8). Theme change: ResetThemes, then rebuild.
* **The gun in shade**: `FirstPersonShade.shadedSunShare` (0.3): in full shade the arms camera draws the sun at 30% of
  itself (0.50 of 1.65); it was the sun's shadow strength, leaving 20% (0.33).
* **People and cars -- what was wrong**: their renderers already received shadows and blended probes, on URP Lit
  (checked prefab by prefab; the car body's emission map is black but for the lamps, the civilians' metallic maps hold
  0 for skin). The cause was the level of the light: the walls and roads take the sky ambient whole (Trilight, never
  shaded by the street), the moving things take the baked probes, which at the bake's own strength gave a civilian or a
  car two to five times less light than the wall beside it (sides 0.17 against 0.56; up 0.26 against 0.60). Fixed in
  the bake (`TownProbeIndirect` 2.75, `LightingSettings.indirectScale`): measured by baking at 1, 2 and 3 (0.17, 0.33,
  0.50 at the sides; albedo boost changed nothing), so the probes give about 0.8 of the walls' ambient at the sides,
  their own gradient (a shaded street darker than a sunlit one) kept. The renderers' flags are now set explicitly in
  the generators (`DynamicLighting`), and VerifyTown checks both the flags and the probe-to-ambient ratio (0.6-1.4).
* **Shops varied** (`FPSKitTownShopfront.ShopLook`): each building, from the layout's seed and where it stands, has how
  many of its shops trade (15-75%), a frame finish most share (of four: anodised aluminium, bronze, charcoal, painted
  green), a shutter paint most share or none (seven paints: white, rusted, grey, green, blue, sand, brown), a stallriser
  stone (granite, terrazzo, pale marble). Per shop: open behind glass (a third of them dark: lights off), open to the
  street, half shut, shut; the display's height and pane width. The building's random sequence still makes exactly
  the old draws, so the buildings are unchanged; the goods outside open shops now have a sequence of their own, so
  how many shops are open never moves what is placed after them (the parked cars moved once, with this change).
* **Cover varied** (`SpinShopCover`): six kinds (crates, pallet stacks -- a generated euro pallet, six or seven high --,
  a generator on its crate, a street cabinet, a commercial bin, a pair of oil drums); each face its own density, mix
  (market or quiet), spacing (4.5-7.5 m), distance off the wall and skew.
* **Impacts** (`FPSImpactManager`, `ImpactSettings` in Resources, `FPSKitImpactAssets`): `HandleImpact(RaycastHit)`.
  Surface from the struck face's material where a mesh carries many (a building chunk: a shutter in a plaster wall is
  metal), else the collider's physics material (`Surface_*`, given to every town collider by `AssignTownSurfaces`, the
  terrain sand, traffic cars metal), else the surface tag (the other arenas). Concrete: a hole and grey-beige dust
  drifting down, chips; metal: a dent, sparks (additive, stretched) and a 0.03 s point light, no shadows; wood, glass,
  sand, snow and the rest their own. Marks are quads in one mesh (192, the oldest gives way; fade over 27-30 s; one
  draw call), dust/chips/sparks are emitted into three scene-long particle systems, the flash is one of three pooled
  lights: nothing made or destroyed per shot. Wired into the player's gun (the library keeps the sounds, and its spark
  for bodies), the enemies' rifles and the technical's gun (their misses mark the player's cover). No mark on anything
  with a Rigidbody (a car driving off). Physics materials have Unity's default friction and bounce, so nothing moves
  differently. VerifyImpacts proves the surfaces by real raycasts and runs 6000 strikes: pools bounded, no objects made,
  no allocation on the strikes' thread, every mark gone at 30 s.

## Walls varied and weathered; houses with real insides (2026-10-21/22)

Asked for: "the architecture of the shops and the corresponding building is very artificial due to same texture of the
wall used. Make some randomness and realness, after that, do the same for the houses. Also, the house lacks any
physical real interior."

* **Why it looked artificial**: a brick block was the same buff brick nine times in ten, a stone block one image in two
  tints, a shop's ground floor one of two claddings, and every face of a building the front's finish.
* **New textures** (Poly Haven, CC0, fetched with `Tools/polyhaven/fetch.py` and packed with `pack.py`; chosen from
  thumbnails -- no moss, no red brick): yellow_brick, yellow_bricks, white_sandstone_blocks_02, sandstone_blocks_04,
  old_sandstone_02, plaster_stone_wall_01, rough_plaster_brick, white_rough_plaster, grey_plaster_02, beige_wall_001,
  worn_cracked_plaster, white_plaster_02, rectangular_facade_tiles, exterior_wall_cladding, granite_wall,
  clay_block_wall; floor_tiles_06/08, large_floor_tiles_02, marble_tiles, herringbone_parquet, interior_tiles,
  long_white_tiles. Tiled at Poly Haven's stated size (checked against counted courses: yellow_brick 26 courses in
  2 m = 77 mm), 1 m plasters stretched to 2 m; tinted to a wanted colour over each image's mean.
* **Walls** (`FPSKitTownWalls`): six brick, four stone, seventeen plaster, five claddings, nine old-town finishes.
  old_sandstone_02 across a whole facade read as an orange cartoon: old town only. A masonry front has a rendered or
  bare-block side and back about half the time (only the street face was paid for); plaster blocks with shops get a
  cladding more often than not; the cladding shows only on street and shop faces. All from layout-seeded sequences
  (`VaryWalls`, `VaryBase`), never the building's own, so plans and windows are unchanged.
* **Weather** (detail mesh, no collider): grime up the wall's foot (0.6-1.6 m from the pavement; 2 m in the old town),
  streaks under a third of the sills and from the parapet's scuppers, light or dark patches on plaster and mud; a
  generated atlas (`TownWeather_v2.png`). The first strength was invisible (proved with an opaque red stand-in: the
  quads were there, the alpha too faint).
* **Interiors** (`FPSKitTownInterior`, replacing the single furnished box): planned in the house's own frame (A across,
  D in from the front wall's inner face). `PlanHouse` runs before the walls (an upstairs changes the upper windows: cut
  25 cm deep and square to meet the inside); `HouseInterior` runs after them and builds floors and ceilings (the slab
  cut over the stair), the inner faces of the outer walls cut at the outer wall's own recorded openings
  (`b.openings`), a partition with doorways between the front room and one or two back rooms, a bathroom in a big back
  corner (0.9 m door, the player's only), the stair, finishes, furniture by room, a lamp or fan per ceiling, pictures.
  Markers under `HouseRooms` (`House`/`OldHouse` > `Door`, `Room <kind> f<floor>`) are what VerifyTown and the views use.
* **The town did not reshuffle.** The single room drew from the building's own sequence (`b.rng`); without those draws
  every building after the first house came out different. `HouseInterior` replays them first (3-5 pieces of three
  draws, then one); the new rooms take their own layout-seeded sequences. A second reshuffle came from widening the
  front door: the door test was `width < 1.5`, so the wider doors were built as windows (161 enterable became 145).
  The test now reads `< 1.9`.
* **Reachability** (VerifyTown `CheckInteriors`: each room's mark sampled on the navmesh and pathed to from outside
  its front door). Every one of these kept rooms out, and each looked like "the navmesh just stops":
  - doorways: an agent is 0.5 m either side of its middle on a 17 cm grid and a jamb rasterises most of a voxel wide,
    so 1.2-1.3 m doorways never joined and 1.5-1.6 m ones only now and then (which ones depends on where the voxel
    grid falls: a local bake of one house joined rooms the whole-town bake did not). Doorways are 1.8 m double doors,
    inside and at the front, 2.2 m high;
  - the front door's leaves stood square to the wall, 10 cm into each side, with the foot of the stair beside them;
    all leaves now fold right back against the wall, and only where there is wall to fold against (a partition door
    near the end of its wall stood a leaf through the outer wall and out of the facade); a bathroom's single leaf
    swings open into it;
  - the old town's plinth (a 6 cm box along the foot of every face) ran straight across the threshold, 25 cm proud,
    leaving 2.0 m under the lintel: no old house was ever entered. It is broken at every opening to the floor, as the
    modern foundation course already was;
  - the stair began 0.5 m in from the front wall, inside the wall's own half-metre margin, with the rail closing its
    open side: it could be got onto only from the top. The foot is now 1.5 m in (risers 19 cm, treads 26 cm), the slab
    is cut wherever a step has less than 2.45 m over it, and the partition either crosses the flight or stands 1.5 m
    past its head, so the stair never arrives at a wall;
  - and even then every room upstairs stayed an island: each room laid its tiles over its whole rectangle, stairwell
    included, a lid 2.8 m up that left the upper steps no headroom. Floors (and rugs) skip the stairwell now;
  - then the flight broke for a metre at the stairwell's edge: the cut started where the line of the nosings had
    2.27 m over it, but a tread's top stands up to a riser above that line and a voxel column across a riser takes the
    higher tread, so under the edge an agent had just under its 2 m, and the erosion round that one row emptied the
    0.6 m strip up the flight. The cut now starts at the first tread whose top has less than 2.45 m over it, a voxel
    early. Found by baking the house with parts of its chunk mesh taken out (a filtered copy as the source): without
    everything above 2.4 m the flight joined; without the ceiling alone, or the slab alone, it did not (the slab's edge
    faces reach down to the ceiling).
  How they were found: a seal-free bake of a box round one house (`NavMeshSurface.collectObjects = Volume`), an ASCII
  map of navmesh / walls / low solids at 25 cm, a walk up the stair's strip reporting surface, headroom and path status
  per tread, and a 5 cm survey of floor height and headroom across a doorway. A probe that listed only the first volume
  per point once hid the seal boxes that were the real cause; disable volumes one at a time instead.
* **Rooms that look lived in** (`FPSKitTownFurniture`, after the first renders showed big empty boxes with tan
  ceilings): a wide house's front is a hall (front door, stair) with a side room off it through a 1.8 m doorway -- a
  dining room downstairs (table for six, sideboard, glass-fronted cabinet, a floor vase), a bedroom upstairs or in the old
  town; the wall between them clears the front door's folded leaves, the stair and every front window on both floors.
  Bedrooms get bedside tables with lamps and, over 13 m2, a wardrobe; living rooms armchairs, a sideboard and floor vases;
  how many extra pieces grows with the floor area. Box furniture is built into the chunk mesh (physical, no object);
  props only for what a box cannot be (chairs, pots, vases, plants) because every prop is an object with a collider.
  Curtains (detail mesh, pleated: three strips at two depths) at most modern windows, rod above the head, hem under the
  sill so a sofa or bed below does not cut them. Ceilings are one flat painted white with a little emission (kept out of
  the probe bake): facing down, a ceiling is lit only by the sand-coloured light coming up off the ground, so textured
  plaster read tan and blotchy at 0.95x its image mean and brown and blotchier at 1.58x. The "potted plants" were
  replaced by floor vases: the succulent scan is a ground-hugging clump a metre wide at any height a pot would hold.
* **Furniture against navigation.** Furnished by area, a hall filled until its navmesh broke into islands between the
  sofa, the table and the armchairs (reached rooms fell from 94% to 86%), and a dining room's mark sat under its table.
  Lanes 1.4 m wide are kept clear of furniture from each floor's way in (the front door; upstairs the stair's head) to
  every doorway and to the stair's foot, and each room's mark is set just inside its way in (a "Look" child marks the
  room's middle for the views), so VerifyTown proves every room can be entered, not that a table's footprint is floor.
  A lane to a doorway behind the side room goes through the side room's own doorway (its wall is shut elsewhere): run
  straight across it, it kept the dining table out of the room for nothing. The table then looks for room on a 40 cm grid
  outward from the middle, and takes a table for four where six do not fit (45 of 52 dining rooms furnished; 32 before).
* **Where it ended**: 160 houses, 924 of 933 rooms reached from the front door, 330 of 334 of them upstairs (it began
  at 21% and none); stranded navmesh sealed 46 pieces (326 at the start of this pass). VerifyTown now asks 95% and 90%.

## The grab and punch; pain, face damage and the head grab (2026-10-22)

Asked for: the fight from the film *Master* (a screen recording, `~/2026-10-21 09-01-20.mp4`) as the player's and the
enemy's animation -- "when I am close to the enemy face, then hold him from the head and make a brutal punch on his face,
and similarly the rest"; the melee choosing the move from the body part nearest; the enemy reacting as the film's opponent
does; then a pasted brief for the whole pipeline (Blender cleanup of captured motion, face-damage shape keys, a pain system,
execution clips, hit-stop, FOV pulse).

* **The film cannot be captured.** Every usable shot was cut out, cropped to the hero and tracked (MediaPipe, the phone
  pipeline's own tracker): the punching arm never reached 0.6 confidence in any frame of the longest shot (2.7 s,
  15.2-17.9 s), the tracker locked onto the opponent's back for a second, the legs are never in shot, the camera moves, some
  shots are slow motion. Filtering under 0.5 leaves nothing to interpolate; a "cleaned" clip would be invented. So the moves
  are keyed by hand from the film's frames (below), and the brief's Step 1 was not done. Its Step 2 (IK targets in Blender on
  a player model in `Assets/Models/Player/`) was not either: there is no such model, and Unity's Humanoid import drops Blender
  IK constraints -- the first-person arms reach by IK in code already.
* **Kept from the project's rules, against the brief**: no `Time.timeScale` hit-stop (only the player's strike holds for
  45-60 ms; the world freeze held the enemy's answer back -- VerifyCombat measures it); no clip drives the first-person arms
  (they are posed in code, `ViewModelRig`), so there is no `Player_Execute` clip.

### The moves (`MeleeGrapple`, a partial of `MeleeStrike`)
* Picked from what is nearest: **face to face** (his head within `grabRange` 1.15 m of the eye, the crosshair on it, him
  facing the player within 75 degrees) the press takes him by the head, the rifle swinging onto the back first; **held**,
  each press is a punch to the face (`facePunchesBeforeFinisher` 2, never finishing him: `heldFloor`), then the **overhand**
  from above the head (kills an ordinary enemy; an elite is floored with 5% left and gets up hurt -- it can only be grabbed
  badly hurt, so any real share killed it every time); with the fists up, **a blow aimed at the belly** is the hook that
  doubles him over (`doubledSeconds`), and the next press takes him **bent**, by the back of the head, as in the film.
* Who: ordinary enemies; elites badly hurt, reeling or doubled up; never a boss. *(Superseded 2026-10-24, "Held is a fight"
  below: he fights the hold, three punches before the overhand, and left alone he breaks free himself.)* A held enemy cannot
  shoot; nobody else stops shooting. The player reaching for the gun, or him slipping more than 0.9 m from the grip (a wall),
  and he is shoved off, reeling, and stumbles (the Action layer's clip).
* The hold: `EnemyAI.Grapple` keeps him `holdDistance` (0.62 m) in front, facing the holder, drawn in at 24/s through the
  agent or the motor (at 14/s he trailed 0.2 m into the player's face at a walk); nothing is parented. **Collisions between
  the held body and the holder are off while held** (`EnemyBody`), given back once he is clear after the release: with them
  on, his leaning body and his hand on the player's forearm touched the player's capsule and the motor's never-stand-on-an-
  enemy slide moved the player 0.38 m standing still (VerifyGrapple G9 found it).
* The player's hands (`ViewModelRig.GrapplePoses`): the left hand laid on his head each frame, through `ViewPoint` -- the
  world point's position on the world camera's screen, at a reachable depth along the **arms camera's** own ray (its field
  of view and set-back differ, so the same world point is elsewhere in its space); the right thrown as a hook to the face,
  the overhand (wound up high, elbow leading, brought over the top), or the hook to the belly.
* *(Superseded 2026-10-24.)* A face-to-face grab dragged his head part-way down and over (and the keyed hold bent him from
  the waist): held upright at arm's length his face was above the eye line and hidden behind the player's forearms. The real
  cause was the grip over the crown and the arms drawn too big; see below.

### The enemy's side
* **Keyed clips** (`Tools/blender/enemy_grabbed_clips.py` -> `Assets/Models/Enemy/Enemy_Execute_HeadGrabbed_Impact.fbx`):
  the hold (1.2 s loop: bent by the hand on his head, knees giving, left hand up on the holding wrist, right at his belly,
  struggling) and the impact (0.6 s: head knocked back and round, knees buckling, hands thrown). Authored on a copy of the
  skeleton imported with automatic bone orientation (as imported, the mannequin's tails point anywhere and Blender's IK used
  them as the effectors), feet and hands placed by IK, spine/neck/head keyed, then baked by reading every posed bone (no UI
  operator, so it runs headless). Imported Humanoid with an avatar of its own, retargeted by muscle (the two files' bone axes
  need not agree). On the Action layer (`FPSKitRiggedSoldier`): Idle -> Grabbed (bool) -> GrabbedHit (trigger) -> back; not
  from Any State (with the bool held, an Any State entry re-entered the hold every frame and cut the impact off).
  - Blender's FBX import sets the scene's frame rate from the file (24): set 60 **after** importing, or the clips export
    2.5 times too slow.
  - The impact's head snap was halved: on top of the snap every blow to the head already gets, the two together turned the
    head 75 degrees in two frames. While the clip holds him it owns the bend (the code's fold on top folded him flat).
* **Face damage** (`Tools/blender/face_damage_keys.py`): five shape keys on the Survivalist head (`Face_Deform_Impact_L/R`:
  cheekbone caved 11 mm, jaw shifted 7 mm; `Eye_Swollen_L/R`; `Head_Bruise_Distortion`), localised by falloffs about
  landmarks measured from the mesh (the eyes from the eye material); a first version tore the lower lid (nothing within
  2-3 cm of the eye now). `FPSKitFaceDamage.Bake` copies the shapes onto the game's own import of the head by vertex position
  (every signed axis order tried; the match came out exact, 1755 vertices, 0.00 mm), so the rig, skinning and bone order are
  never touched by the round trip. `FacialDamageHandler` (added by `EnemyBody`) swaps that head in and drives the shapes by
  each head hit's share of the pool -- the cave-in at once, the swelling over 1.5 s, the lumps over 1 s -- and never undoes
  them. Bruises are `EnemyGore`'s (`BloodLibrary.bruiseMaterial`, shown with Blood off too: skin, not blood); a fist to the
  face bleeds more than one to the body (0.35 against 0.15, still short of a round's spray -- his note on kicks stands).
* **After-pain** (`EnemyBody`; most of the brief's pain system was there: the leg kneel, the arm sag and clutch, the gut fold,
  the head snap, the spring recoil): dazed for 2-4 s after a blow or heavy round to the head (the head lolls, the body sways,
  the knees soften); winded for 1.5-3 s after a hard hit to the chest or belly (hunched, heaving every 0.6 s); an arm hit
  drives the shot shoulder back along the round's line. Procedural, on the bones in world space like the rest of
  `EnemyBody`, not Animation Rigging constraints: it works on any Humanoid.
* **The feel** (only on a landed blow): the shake, the strike's own hit-stop, and an FOV pulse (`Weapon.FovPulse`: the view
  narrows 1.6 degrees for a punch, 2.8 for the overhand, opening over 0.16 s; scaled by Camera Shake). The camera never moves.

### Checks and the traps they caught
* `VerifyGrapple` (G1-G9): the grab, the hold and the turn-follow, the punches (land, never finish, the head answers within
  two frames and not past 70 degrees, the cheek caves in, he is dazed), the overhand, the idle release, elites and bosses,
  the hook (doubled, winded, taken bent), and holding never moving the player (standing 0.0 mm; walking only as the motor says).
* `VerifyMeleeMotion` judges a trial whose press became a grab on push only: the held body is pulled in and, in play, carried
  by its mind (off in that test), so its speed is not the no-attack run's. `VerifyCombat`'s reaction check stands 1.6 m off:
  at 1.3 m the butt folded the target, his head came into reach, and the next press was rightly the grab, not the jab.
* `FPSKitPlayerShots.BatchGrapple` photographs every beat from the eyes and a side camera in Desert Outpost. A staged enemy
  needs its mind **removed**, not switched off: switched off, its stale look point (the world origin) kept the body aiming
  there, twisting the head 0.8 m off the root.

### Held is a fight (2026-10-24)

Ishaan, after playing the first version: "the animation is very poor. I can't feel that I hold the enemy and also the enemy
also don't try to run or punch when I hold it and also the punch is not that clearly visible." That reverses his earlier
"held is held". Stills could not show any of it, so the shots tool now **films** the fight: `BatchGrappleVideo` renders every
frame from the eyes and the side (`Build/PlayerShots/<tag>_video/`), `Tools/shots/frames_to_video.py` (the mocap venv's
OpenCV) makes the mp4 and contact sheets. Everything below was found by watching those frames.

* **He fights** (`EnemyAI.UpdateStruggle`, run from the hold): pulls back against the hand (the pin breathes out
  `struggleTug` 7 cm on a 0.8 s haul), winds up his free fist (`counterFirstAfter` 0.7 s after the grab, then every
  `counterEvery` 1.0-1.5 s; `counterWindup` 0.45 s, the player's window) and swings it (`counterSwing` 0.1 s), landing
  `counterDamage` 0.6 of his attack damage on the player. A punch to his face knocks a wind-up or swing out of him and holds
  the next off for `counterAfterBlow` 0.35 s, so a player who keeps hitting always gets in first and one who stops is hit.
  Left alone for `releaseAfter` 2.2 s, or after landing `countersToBreak` 2, he wrenches free (`wrenchSeconds` 0.6) and runs
  (`EnemyAI.Bolting`, `boltSeconds` 2.4, 7 m in the film) before his mind takes over again. His landed punch shakes the view
  (`counterShake`: a landed blow, the only thing that moves the camera) and knocks the holding hand (`MeleeStrike.GripKnock`);
  torn free, the hand is thrown off in 0.08 s.
  - His arm alone stopped 30 cm short of the holder's face across the hold (seen from the side): the pin steps him in 16 cm
    for the swing and back 3 cm for the wind-up. The fist then arrives 0.20-0.25 m from the eye, filling the right of the view.
  - The pin moves back and forth only: a sideways sway turned the view of a player keeping his head in sight, the pin follows
    the view, and the two went round each other (the film showed a 90-degree orbit). A pain stumble came in from Any State
    over the hold and ran him round the player: `EnemyBody.PlayAction` does nothing while he is held.
* **His body** (Blender, `enemy_grabbed_clips.py`, five takes on the Action layer, set off by `EnemyBody` as the AI decides):
  the struggle (1.6 s loop: hips back, leaning away from the hand, the neck bowed against it, the trunk wrenching, the feet
  back-pedalling -- each planted foot dragged forward, each swing stepping back, feet kept flat), the hook's impact (face
  turned away), the straight's/uppercut's (knocked back, chin up), his punch, the wrench. The rifle goes on his back while
  held (`HandToHand` rules), and his hands are laid by IK on the player's arm as the player sees it: the right under the
  wrist, the left on the forearm near the elbow -- both below his chin (with both at the wrist, then at mid-forearm, his
  arms covered his own face from the player's eye). The head is drawn towards where it stands at the hold at its own height
  (a fixed 1.6 m bent the 1.9 m soldier over -- the soldier is built at 1.1 scale, his pick).
  - Blender traps: the IK must be muted when previewing the baked action (it re-solved every frame to the last clip's
    targets); each turn set through a bone's matrix leaves a hair of scale, and on the fingers, turned every frame, it built
    up over the clips until the hands blew apart (`rest()` now resets scale); the pack's first-person arms ride the same
    finger bones from far off (left out of previews and the export); moving an IK pole target flips the elbow by the pole
    angle chosen for the rest pose (keep the rest poles; move the target instead).
  - Unity trap: the clip file's stored Humanoid mapping names the skeleton as the last file had it ("Armature.002" from one
    Blender session, "Armature" from the next); a stale one fails the avatar and every clip with it. `GrabbedClip` clears it
    and re-maps whenever Blender's takes change.
* **The player's view.** The hand takes him by the back of the neck from the left, under the ear (`MeleeGrapple.GripOn`):
  over the crown, then beside the head, the forearm covered his face. While holding, the arms camera takes the world's field
  of view and drops its set-back (`ViewModelRig.PlaceArmsCamera`, eased by `GrabHold`): with its own 58 degrees against the
  world's 75 the hands were drawn 1.4 times too big beside his face, and a fist on his jaw covered his whole head. The punches
  are three: the straight right (drawn back to the shoulder), the hook (wound out wide, elbow up), the uppercut (dropped
  low), each wind-up about half the way to the blow (`facePunchSeconds` 0.44, impact at 0.45: at 0.32 the fist went from the
  guard to the face in seven frames and nobody saw it), the knuckles -- not the wrist the IK places -- on the face
  (`ViewModelRig.Knuckles`), a beat on the face, then home before the next is allowed. The overhand (0.62 s) still finishes.
* **A melee kill knocks the body over along the blow** (`EnemyDeath.Classify`: melee before the head check). Dropped by the
  head-shot clip, a man finished by the overhand at arm's length folded forward onto the player and the camera ended inside
  him. That also matches what `RagdollController` always said: fists and boots go straight to the ragdoll.
* **Film on open navmesh.** At the desert's start the player stands just off the navmesh (the shop front); the held man's
  agent cannot follow, and he was held at 1.02 m instead of 0.68 -- small and far in every frame, his punch out of reach.
  `OntoOpenGround` moves the player first. In play the same happens wherever the player stands off the mesh: held further.
* Checks: VerifyGrapple adds G10 (not punched, his punch lands after a visible wind-up, the hand is knocked and holds on), G11
  (a punch into his wind-up stops it, nothing reaches the player) and makes G5 the wrench free and the run (1.0 -> 3.1 m in
  1.2 s); G3 caught the first punch out of the struggle turning the head 75 degrees in two frames (the impacts' snap is now
  three quarters, their blend 0.06 s; 63 degrees).

### The clinch (2026-10-24, after "the punch is good, now that head holding part is not perfect")

His answers, asked with the three grips rendered side by side (`BatchGrappleGrips`, `MeleeSettings.Grip`): the back of the head,
pulled in; and what was wrong -- the hand did not grip, the head was not pulled, he was too far and small, "my arm doesn't
look like I am holding his head (no touch felt)".

* **The arms share the world's depth while holding** (`ViewModelRig.SharedDepth`). Once the arms camera has taken the world's
  field of view, eye and clip planes (fully into the hold), it stops clearing depth, so the hand wraps behind his neck and
  his hands are seen over the forearm. Drawn over everything, a hand on a head could only lie in front of it -- the root of
  "no touch". URP 17 gives scripts only a getter for an overlay camera's clear-depth; the serialized `m_ClearDepth` is set by
  cached reflection (`SetClearDepth`), the renderer reading it each frame. The grip is at its real depth then (the
  `ViewPoint` clamp opens with `GrabHold`).
* **He is clinched** (the keyed hold, re-authored): bowed into the hand about 30-38 degrees pelvis to neck with the knees bent
  and the hips back, his chin up so he looks at the holder under the cap's brim, his eyes about 10 cm below the holder's and
  some 40 cm off (`holdDistance` 0.8 to his feet; the clip is authored there, `HOLDER_EYE`); his right hand tearing at the
  forearm by his jaw, his left stiff-arming the holder's chest; the feet still trying to back away. The grab yanks him into it
  (0.1 s transition).
  - Measure a bend in Blender before believing a preview: the first clinch's 26 degrees spread down the spine came out at 12
    pelvis to neck, the head 13 cm ahead of the feet. The soldier's avatar maps Hips to the `root` bone at his feet.
  - Where the head goes decides what is seen: bowed right over, only the cap's top showed; level with the holder's eye, the
    holder's own forearm (an arm reaching forward passes close to the eye) was between them; below the eye, chin up, the face
    is clear over the forearm.
* **The hand** holds the left side of his neck at the base of the skull, on its surface where the player sees it (the palm
  on the side of the neck, the fingers round the back), the arm coming straight in from the left, his face clear. Every
  earlier try (round the back of the neck, the back of the head, "up and behind") sat on his *right*: `MeleeGrapple.Frame`
  took `Cross(toPlayer, up)` for the player's left, and Unity's cross product is left-handed, so it was the player's right
  and the forearm crossed his face whatever was tuned ("my hand is not fully going to more left side", Ishaan). It is
  `Cross(up, toPlayer)`. Placed behind his head, the hand was hidden by it and only the forearm showed. Placed and turned by
  the head's own axes (`EnemyBody.HeadUp`/`HeadFace`, `MeleeStrike.GripUp`/`GripFace`), open as it reaches and closed on contact,
  with a slap heard. Over the crown, beside the head or at the centre of the back of it, the forearm crossed his face.
  His right hand's target (`WristOf`) is beside his jaw and low: along the line from the grip to the player's shoulder it
  went to his own forehead.
* A man taken doubled over gets 0.3 of the hook's fold on top of the clinch (the full fold folded him flat).


## Real light: adaptive probe volumes, longer shadows, finer contact shading (2026-10-24)

Asked for: "the shadows and the realistic lighting effect of each and every small object, i.e. buildings, houses, interiors,
shops", the faces easier to see, then "make the shadows, lighting very realistic. Forget about the size, I want real".

* **What was wrong** (`FPSKitPlayerShots.BatchLightingTour`: the street, a shopfront, a face in sun and shade, rooms of the
  nearest houses; `-fpskitTag` names the set). The town's walls took the flat sky ambient whole -- the classic probes
  (`FPSKitTownProbes`) lit only what moves, by design, because they were too sparse for walls -- so a room was lit like the
  street with the sun taken away: no light falling in from the windows, no darker far wall, nothing under a table, the
  inside of a shop as bright as its front. Shadows ended at 50 m.
* **Adaptive Probe Volumes** (`FPSKitTownGI`) on High and Medium: probes 3 m apart wherever there is geometry (up to 81 m
  in open air), baked by path tracing from the sky and the sun's bounce; every renderer -- wall, shelf, face, car -- reads
  the light where it is, per pixel. No lightmap UVs, so it works on the generated town. Every static mesh renderer in the
  arena receives from probes (no lightmaps are made); the town's own generated geometry (839 renderers: building chunks,
  interiors, landmarks, roads) and the terrain bounce it. The bake runs after the classic one in every desert build
  (`BakeTownProbes` -> `FPSKitTownGI.BakeNow`, the async bake's step called in a loop), or on the saved scene alone:
  `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.BakeDesertLight -force-vulkan` (about 11 minutes of lighting).
  Seen in the tour: rooms now lit from their doors and windows, ceilings dark where no sky reaches them, corners and wall
  feet darker; it renders on OpenGL as well as Vulkan.
* **What it took to bake on this laptop** (each one a failed run):
  - APV cannot bake on OpenGL, and the batch editor runs OpenGL Core on the Intel Arc: `-force-vulkan`.
  - URP sets the volumes up only when it makes its pipeline, from the asset active then: one made before APV was on has
    none and the bake "would not start". `FPSKitTownGI` renders a camera under Low and then High to make a fresh one.
  - At 1 m the town wanted more than Unity's 67,180,350 probes per baking set: 3 m (a room still gets two or three across;
    the small things are SSAO's).
  - The GPU lightmapper needs OpenCL and there is none for the Arc unless Intel's runtime (`intel-opencl-icd`) is installed;
    without it the bake read output that was never written, every frame, 458,000 exceptions, until the editor fell over.
    The CPU lightmapper unless `FPSKIT_GI_GPU=1`, and a log watch stops a bake whose light transport did not start.
  - Memory (14 GB): over the whole 1.4 km terrain the bake took 10.4 GB and earlyoom killed it. Now the volume covers the
    town (1,060 m, 90 m high; 1.09 M probes, capped at 4 M by `FPSKIT_GI_MAX_PROBES`), the backdrop layer lays no probes,
    props and window joinery do not bounce (28,000 objects), and textures are an eighth size during the bake (the GPU
    shares the system's memory: killed with the editor showing 4.4 GB). With Firefox open it is still close: a second bake
    was stopped by the session's memory reaper.
  - With APV on, a bake leaves classic light probe groups out, so the classic probes are baked under Low first.
  - **Frozen helpers**: the heat guard freezes Unity's whole process tree; a job killed while frozen left Unity.DataStore and
    the shader compilers stopped, and every later editor segfaulted on quit (exit 139 on every check). `unity-batch.sh`
    now thaws and ends any stopped Unity helper before a job.
  - Low -- the phones and the web build, which ship the reduced copy -- keeps the classic probes: `FPSKitReducedCopy` puts
    the static renderers back on the sky ambient and removes the volume (the copy is not in the original's baking set).
  - The probe data (`DesertOutpost_APV*.bytes`, 40 MB of light, 40 MB of L2, 80 MB of editor-only debug data) is in LFS.
* **Brightness**: the first bake (bounce 1.15, the plain sky) made the shade realistic but darker than the old flat ambient,
  a soldier in a building's shade included -- against the ask. Re-baked at bounce 1.8 with the sky at 1.3 times
  (`ApvIndirect`, `ApvSky`), the probes read with longer offsets for 3 m spacing (`ProbeVolumesOptions` normal 0.4, view 0.3,
  on the scene's global profile: dark ceilings from probes buried in them).
* **"Lots of black spots on the corner"** (his look at the first bake). Two causes, found with the tour's switches
  (`FPSKIT_TOUR_SSAO=0`, `FPSKIT_TOUR_BOUNCE=1`, `FPSKIT_TOUR_REFL=0`, `FPSKIT_TOUR_PROBES=0`): SSAO's reach (0.45 m, 0.8)
  made speckled dark smudges along every wall and ceiling edge -- now contact only (0.12 m, 0.4), the probe volumes shade the
  corners themselves; and probes that landed in walls baked black and stayed so (dilation is off by default) -- now dilation
  (3.5 m, two passes) and a stronger virtual offset. The probe grid is lifted 1.5 m (`probeOffset`): from the ground its
  layers fell in the floor slabs of the 3.2 m storeys.
* **Honest lights in the full scene** (`FPSKitTownGI.ApplyRealLightLook`, also `FPSKitBatch.DesertRealLightLook` on the saved
  scene): the shadowless "Bounce Light" (2026-10-03's stand-in for the sand's bounce) off -- it lit every room and floor
  through the roofs by the same amount; sun shadow strength 1 (0.8 let a fifth of the sun through every wall). The reduced
  copy puts both back.
* **The eye adapts indoors** (`EyeAdaptation`, runtime): a room is as dark against the street as it is, and at the street's
  exposure its floor read black. Ten times a second it counts how much of the upper sky a roof hides over the eye and opens
  the exposure up to 0.6 stop (1.6 and 0.85 burned whitewashed rooms out), over 1.4 s going in, 0.5 s coming out; its own
  global volume adds to the scene's exposure (no shared profile written). Only with the probe volumes on.
* **Indoor floors reflected the sky** (a cold blue sheen on carpets and tiles, the gun mirroring a blue sky indoors: gone with
  reflections off). URP's Lit shader has none of HDRP's probe-volume reflection normalization, so every surface without a
  reflection probe mirrors the scene's sky. `FPSKitTownGI.PlaceIndoorReflections` puts a box reflection probe round each
  house with an inside (160, the union of its rooms found by casts from the room marks), all sharing one 32 px warm room
  cubemap (`Town/IndoorRoom.cubemap`: lit ceiling, pale walls, dark floor) -- nothing captured or rendered.
  `IndoorReflections` switches on only those within 45 m, and only under Forward+ (High): URP draws at most 64 probes a frame,
  and on Medium's Forward path an object takes its probe from its bounds, and a house's walls are merged into its block's
  chunk with the street fronts.
* **Shops reflected the sky too, and the house probes did less than they seemed** (2026-10-27). Every shop with an inside to
  see (behind glass, open to the street, or half shut) leaves a mark in `ShopRooms` (`FPSKitTownShopfront`: the inside as a
  unit box, facing the street, scaled to its width, height and depth), and gets a probe from 6 cm behind its glass to its
  back wall; a dark one reflects the room at 0.45. URP takes a probe's box as `ReflectionProbe.bounds`, the box alone (a
  2 m box with a 0.5 m blend reported 2 m), and fades it in from the faces inward (`CalculateProbeWeight`), so the first
  house boxes, drawn on the walls with the floor 5 cm in and a 0.25 m blend, gave a floor a fifth of the room and four
  fifths sky, and the walls next to nothing. Every room box now reaches 0.1 m past the floor, walls and ceiling (into a
  0.25 m wall) and fades over 5 cm. A street of shops has dozens of probes within 45 m: `IndoorReflections.maxOn` keeps
  the nearest 40 on (URP's 64 include the street's). The lighting tour adds the nearest lit, dark and open shops, and from
  just inside the open one (`FPSKIT_TOUR_INDOOR=0` turns these probes off for the same shots; the tour's limit is 75 s). Seen:
  behind a half-shut shutter the inside had a blue-white sky sheen, now dark; the open shop's walls lost their grey sheen and
  its terrazzo reads warm; an upstairs bedroom's carpet, blue-purple at the far end with a blue shine on the wardrobe, is red
  to the wall. Shopfronts, signs and the street are unchanged.
  **Open (checkpoint, scene not committed):** the full desert rebuild that carries the shop marks failed VerifyTown on the
  classic probes alone: people's probes 1.42 against the walls' 0.77 (ratio 1.85; the committed scene gives 0.80). Not yet
  understood. The full BuildTheme was also earlyoom-killed in its APV bake; BakeDesertLight on the saved scene finished it.
  The rebuilt scene is kept in Build/ShopProbeScene/ (copy back over Assets/ to resume).
* **The GPU lightmapper** crashed on the Intel Arc even with `intel-opencl-icd` installed (`RadeonRaysMeshManager::StoreToGPU`).
  The CPU bake takes 8-10 minutes since everything that does not bounce light is switched off during it (the baker's snapshot
  went from 28,114 objects to 840 and the bake from earlyoom kills to under 6 GB).
* **Shadows** on High to 150 m in four cascades (7.5 / 22.5 / 60 / 150 m) at 4096: at 50 m the far half of a street, its
  balconies and awnings, had none. Medium 80 m.
* **SSAO** on High at full resolution, twelve samples, intensity 0.8, radius 0.45: the contact shading the probes are too
  coarse for -- a wall's foot, under a shelf, round a window frame.

## Serious soldiers: the low ready on patrol; the clinch's arm and hands (2026-10-24)

* "The enemy when far away was wandering artificially with their right hand moving back and forth. Make them serious
  soldiers." Filmed (`FPSKitPlayerShots.BatchPatrolVideo`, each desert type calm on his beat; the squad's radio muted so he
  stays calm): the calm carry ("Low", Mixamo Rifle_Idle_Low on the Carry layer) hung the rifle from the right hand like a
  case, muzzle back, swinging with every step, the left hand open at the thigh. Now calm soldiers carry at the **low ready**
  (`EnemyBody.LowReady`): the shouldered clip on the Carry layer, the right hand put by IK on the grip of a rifle held low
  in front (`lowReadyGrip`, body space) with the muzzle down ahead and across (`lowReadyBore`), the left hand onto its
  handguard after; steady through the stride; off the moment the weapon comes up. Pivoting the shouldered rifle about its
  butt instead pushed the grip back into the chest and folded the arm behind him.
* The clinch: the player's left arm rises bent from a low elbow to the left side of his neck (wide and high it was a level
  bar from the screen's edge); his right hand takes the player's **real forearm** (`ViewModelRig.LeftForearm`: drawn in the
  world's depth while holding, so it is where it is) instead of air; the holding hand yanks his head into each punch
  (`EnemyAI.GrabPull`, `EnemyBody` leans him into it).

## The realism audit (2026-10-28)

Asked for: the game to look real and run without a hitch, the desert first. "Don't judge realism from normal screenshots
alone": screenshots had been misread before (blocky, flat-coloured objects described as detailed). So Part 1 is a tool,
`FPSKitRealismAudit` (FPSKit > Realism > Audit Arena; `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.AuditRealism
-fpskitTheme "Desert Outpost"`), that measures every visible object and writes `Docs/REALISM_AUDIT_<Arena>.md` and a CSV,
with evidence images in `Build/Realism/<Arena>/` (not in git).

* **Objects**: an imported model by its prefab, a generated surface by the builder's group and material (the town is merged
  into chunk meshes; a fix is made per material in the generator), Unity primitives, each terrain layer, the sky, each gun's
  first-person model and the arms (`FP_Arms`, posed on the gun at run time: its screen share is the guns' average).
* **Real only if shape, surface and light all pass.** Shape: triangles, triangles per m2, the bevelled share of hard-edge
  length (10-60 degrees beside a strip under 6 cm; a 16-sided pipe's facets do not count), plain boxes (8 corners, 12
  triangles). Surface: maps, texels per metre (UV area against world area), repeats across a face (95th percentile of a
  triangle's UV span), albedo variation, and variation inside 4 x 4 patches of samples, which catches a palette texture
  (every gun: 0.90 across it, 0.016 in any patch). Light: lit, shadows, probes, albedo against URP's validation range and
  the real material's, smoothness, metallic, occlusion where smooth, emission only on lamps. Thresholds are constants at the
  top of the file; the report prints them.
* **Material kinds** come from the material's name, then its texture's, then the object's, a word at a time: by what it is
  made of before what it is (`~` words), so "FrameAluminium" is aluminium. Word starts match ("wooden"), `=` words only
  whole ("rust", not "rustic"); "Skin" is weak (packs use it for variants: "Shirt3_Skin2"). An unrecognised kind is
  UNCERTAIN, never assumed fine.
* **Screen importance**: a fixed 602 m walk (`WalkRoute.Desert`: down the avenue, West Road, East 130, the boulevard, the clock
  square, the souk; 419 views every 5 m ahead and 70 degrees each side, plus the rooms of the four houses nearest it), each
  view drawn with every object in its own id colour and the pixels counted. Part 3 times the same walk.
  - The id must be a **Vector** property: as a Color, Unity converted it to linear on its way in and the first audit handed
    the town's walls to its cushions (interior props "seen" in 300 of 419 street views). Decoding is calibrated each run
    (32 levels a channel drawn and read back).
  - Transparent surfaces (glass, the weathering strips over every wall's foot) are counted in a second pass over the solid
    surfaces' depth; drawn opaque in the first they hid the walls behind them.
  - Instanced terrain needs a terrain shader to place its patches: `drawInstanced` off in the id and texel passes.
* **Evidence** for the 20 most-seen failing objects of the world and every gun: a 1920 x 1080 close-up from 1.5 m in place
  (a surface's point nearest a view that saw most of it; a terrain layer only where a downward cast hits the terrain, not the
  roads over it), a wireframe drawn over it with GL against a depth pass of the same triangles (`GL.wireframe` draws nothing
  through URP's render requests), a texel density view (`Hidden/FPSKit/RealismTexelDensity`), URP's albedo validation
  (Rendering Debugger, set from code; transparent overlays taken out, which the debug view draws solid), and the five-light
  test: a 1.8 m patch of the real surface (every triangle passing within it: a plaza is a few huge triangles) or the whole
  model on a stage in an empty scene, beside 18 %, 80 % and 4 % cards, under midday sun, low evening sun, shade, a room lit
  only through its doorway, and one 2700 K lamp at night, plus a sixth render with every light off (anything still seen
  emits). Shade, indoor and night levels are reported against the grey card, not rated: a frame under its hood is already
  shaded at midday.
* Edit-mode renders do get sun shadows (an empty scene's cube cast one; the town's close-ups show them).
* Autodesk Interactive (the Survivalist arms) keeps roughness, not smoothness, in `_Glossiness` / `_SpecGlossMap` behind
  `_Use*Map` toggles; read as URP Lit, the gloves looked mirror-smooth and the skin metallic.
* Geometry is measured once per mesh and kept in `Library/FPSKitRealismGeometry.bin` (keyed by name, counts and bounds):
  10 minutes the first time, 3 after.
* The audit switches to Medium and turns multisampling off to count ids; URP writes the sample count through to the tier's
  QualitySettings, which the editor saved (ProjectSettings left at Medium, its anti-aliasing 0). Every tier's
  anti-aliasing and the current tier are put back at the end.
* **Desert, first audit**: of 349 objects of the world, 22 REAL (18 % of what the walk sees: the asphalt, the glass), 16
  UNCERTAIN (11 %: the sky, a 4096 panorama at 11 pixels per degree against the screen's 18), 210 NEEDS WORK (57 %), 101
  FAKE (14 %); all six guns FAKE (Low Poly Weapons: one 512 palette texture, 2-12k triangles), the arms NEEDS WORK
  (gloves at albedo 0.01, smoothness 0.70). Recurring: 222 objects with no bevelled edge, 95 flat colours, 94 albedos out of
  range, 66 visible tilings. Nothing glows (every light-off test black) except the parked cars' lamp material by day.
  Reference photos (Wikimedia Commons, CC BY / BY-SA) in `Build/Realism/reference/`, listed in `LICENSES.md`.


### Measurements fixed, the baseline, and step 1: surfaces that answer light as real ones do (2026-10-29)

* **Measurement fixes before any change** (asked for: "these numbers are our before baseline"). The light test's grey card is
  placed halfway to the camera and checked visible from several corners (Town_FoundationConcrete read 0.00 in every light:
  the card stood behind the foundation course); it is compared with the object only under sun and sky and only when a cast
  shows the card lit (Town_TrimStone's night ratio of 119 was a card in a sill's shadow); indoor and night levels are absolute,
  in midday grey cards. Glass and the weathering overlays are measured in place, with the street's realtime reflection probes
  rendered as the game renders them at load (edit mode never renders them: every window reflected black). The baseline report
  and evidence are kept in `Build/Realism/baseline/`.
* **The walk benchmark** (`WalkProbe`, `Tools/walk-bench.sh`, the audit's own route): release build, 1920 x 1080, Vulkan, two
  minutes at a jog. Before step 1 the Medium tier ran 21.4 fps average, 1 % low 15.0, worst frame 107 ms, 2538 of 2572
  frames over 33 ms, GPU-bound (CPU and GPU both about 47 ms a frame), 1.6 GB resident; High 12.4 fps. Part 3 starts far from
  60.
* **Step 1, the light response** (route d of the brief). Generators, not output: pavers 0.10 -> 0.25 (tint x1.5 on sRGB),
  sand 0.18 -> 0.30 (terrain layer remap and the apron's tint), doors 0.02 -> 0.21 at smoothness 0.35, trim stone 0.66 -> 0.50,
  shop walls from black paint to plaster (0.36 dark, 0.47 lit: dark shops are dark from the light that reaches in), interior
  paints with their brightest texels at 0.77 (under 0.80) and twice the normal strength (relief 2.9 -> 5.7 degrees), every
  town scan's brightest 2 % held under 0.85 (`CapAlbedo`: plastered brick's tint had taken it to 1.82), the arms' gloves and
  shirt lifted to a darkest 0.035 at smoothness 0.30 / 0.15 (their own material copies, `ViewModels/Cloth`), the parked cars'
  lamp emission off by day. The audit rates the light of every one of them REAL; their shape and surface are steps 2-4. The
  per-paver tint waits for step 2's shared variation layer (one shader feature for every material, not a paver special).
* **The doors' first fix was wrong in a way the audit could not see.** The pine door scan is almost pure red (mean sRGB 76,
  37, 14); tinted into range it measured 0.15 and passed, and was drawn bright orange (linear 0.47, 0.07, 0.009). Doors now
  use the weathered pine boards (`wood_shutter`, 0.19, its blue a fifth of its red), and the audit checks colour: in a natural
  material's mean colour the weakest channel is at least 5 % of the strongest (`NaturalChromaFloor`; terracotta 9 %,
  mahogany 7 %). It also caught the window frames (the same scan, 1 %), left for step 4.
* **Brighter surfaces bounce more, and the people's probes were 1.9 times the walls' ambient.** A step-1 rebuild failed
  VerifyTown's probe ratio (0.6-1.4 wanted). It was not where the bake ran, which meshes bounce, the terrain or the GI cache
  (each tried: 1.88-1.91 every time); the earlier re-bake that measured 0.80 had been run on the committed scene. Read probe
  by probe, the light from below had gone from 0.14-0.29 to 0.6-0.8 with the sun off and 1.7 with it: the street at its real
  albedo throws back what the 2.75 boost (set when the ground was 0.10) multiplied again. The bake is linear in its indirect
  strength (0.62 at 2.75, 0.22 at 1.0 on the old ground), so `TownProbeIndirect` is 1.15: 0.80 again. The bake now logs the
  ratio itself.
* **The adaptive probe volumes keep their 1.8 bounce.** Tried at 1.0 on the argument that the brighter ground would make up
  for it: every shaded wall lost about a quarter of its brightness on screen, the soldier in face_shade went nearly black and
  rooms lost 5-34 %. A shaded wall is lit by the sky and the other walls, not much by the street. At 1.8 with the new surfaces
  the lighting tour came out brighter than before everywhere (street +8 %, shop fronts +11 %, rooms +1 to +18 %), nothing
  clipped in any view, and fewer crushed blacks in ten of twelve (the old house's majlis 28 % -> 2 %; the second old house's
  majlis and bedroom rose, 22 -> 25 % and 20 -> 24 %). Exposure, eye adaptation
  and bloom were left as they are: no view clips, and the mid-tones sit about mid-grey (street 116 of 255).
* **Two generators write the same material** (found refreshing materials in place): `StoneWarm` is sandstone_blocks_04 for
  the walls and white_sandstone_bricks for the landmarks, `Rubble` two tints, one asset each; whichever runs last dresses both.
  On the lighting list.
* **The walk after step 1 ran on battery** (the charger was off for the whole session): Medium 14.4 and 14.8 fps, High 8.3,
  the package at 100-101 C, against 21.4 / 12.4 at 87-88 C. The two scenes draw exactly the same (29,314 renderers, 184.5 M
  triangles, one light; only 752 switched-off room probes more), and the bake ran at half speed too (15.5 min for 8.3).
  Check `/sys/class/power_supply/ADP1/online` before any benchmark; re-run on mains.
* Each diagnostic `Lightmapping.Bake()` writes the scene's lighting data to disk whether the scene is saved or not: re-bake
  after experimenting. The probe read after an adaptive probe bake returns the ambient itself (1.00): the classic probes are
  not read while the volumes are on; VerifyTown reads them on the saved scene.

## Part A on mains, and the interior lighting pilot (2026-10-31)

* **Part A, the release walk on mains** (`Tools/walk-bench.sh`, before the pilot): Medium 16.5 -> 47.0 fps (1% low 20.4,
  frames over 33 ms 5 %), main thread 47 -> 9.8 ms; High 11.8 -> 19.8. The GPU is the limit now (Medium 19.9 ms a frame,
  High 49.6). The walk holds the CPU package at its own 100-103 C limit within 20 s; the 95 C guard stopped every run, so
  the benches now stop only on the board sensors (his choice; `HEAT_BENCH_PKG=1` restores the package check).
* **The people's probes and where the bake runs.** Baked inside the build, the classic probes came out at 0.34 of the
  walls' ambient; the same scene saved, opened and baked gave 0.80 at the same strength. `BakeTownProbes` always bakes
  the saved scene re-opened (12 s), and calibrates itself (a second bake at the strength scaled by what it missed) if a
  bake still misses 0.8 by more than 0.1. The log gives the light from below beside it, so a lost sun bounce shows.
* **The pilot** (`FPSKitTownLightmaps`): the two old houses' first rooms and the lit shop nearest the start
  (`ViewProbe.PilotViews`) take their indirect light from lightmaps (5 cm texels, AO 0.6 m, directional); the sun stays
  Mixed / Baked Indirect, so its direct light and shadows are real-time; furniture shades the bake but stays on probes;
  the houses' lamps are off by day (`CeilingLampOff`); a trading shop has tube fittings (`ShopTubes`) and, in the pilot,
  baked area lights under them (20). Shop insides are their own objects per 64 m block (`ShopInteriors/ShopInside_x_y`).
  The adaptive probe volume bake (`AdaptiveProbeVolumes.BakeAsync`, APV only) keeps the lightmaps, and leaves
  lightmapped renderers' Receive GI alone. VerifyTown allows lightmaps only on houses' and shops' insides with a pilot.
* **Lightmaps at the probe volumes' strength.** At the people's 1.15 the lightmapped rooms drew at half their old
  brightness; the rooms round them are lit by probes baked at 1.8 bounce and the sky at 1.3. The pilot's bake runs at
  those, and the people's probes from the same bake are scaled down in place to 0.8 (`bakedProbes`, persists through a
  save; Unity 6.6 refuses `BakeLightProbesOnly`).
* **Seen in the release views** (`ViewProbe`, `-fpskitviews <dir> -fpskitquality High`; Build/Pilot): room 1 mean 36 ->
  26 of 255 (lamp off, lit from the door, corners darker); room 2 19 -> 12: its bright stair underside and orange wall
  were probe light leaking through the 3 m grid (a downward face no sun reaches), gone; the shop 103 -> 102, now lit by
  its tubes. The rooms are 30-40 % darker than the probe-lit ones were: his call (the review page).
* **Cost**: 3,000 m² at 20 texels/m, two 1024 and one 512 lightmap (9.5 MB on disk), the classic bake 35 -> 236 s;
  Medium walk 47.0 -> 45.2 fps (the walk does not pass the pilot rooms: the separate shop insides or heat noise), High
  19.8 -> 19.6, resident memory +33 MB. The whole town (about 250,000 m²) from the pilot's rate: 20/m ~510 MB and ~5 h,
  10/m ~130 MB and ~1.2 h, 8/m ~80 MB and ~50 min, 5/m ~30 MB and ~20 min.

### Pilot 2: the eye meters, the light comes from the openings (2026-10-31, after his review)

* **His answers to pilot 1**: too dark (room 2 at 12 of 255); fix it with the eye adapting, not more bounce; rooms 90-120
  adapted, crushed under 5 %, no clipped walls; a soldier in the darkest corner visible from the doorway; show the light
  coming from the openings; 10 cm texels where you can walk in, 20 cm where you only look in; not the whole town yet;
  push first; then the 60 fps costs.
* **The eye meters the picture** (`EyeAdaptation`): a pass added at render time to the player's post-processing camera
  shrinks the colour, **before post-processing**, to 48 x 27 on the GPU; read back every third frame without a stall. Each
  sample's screen value is worked out through the exposure, ACES (Narkowicz's fit) and a measured grade offset (-0.9
  stops: the fit alone read 1.32-1.39x brighter than the screen on the same seven views); the exposure is found by halving
  that brings the middle of the view (the darkest twentieth and the brightest fifth left out) to 94, held where no more
  than 6 % would be white; opened at most 6.5 stops, capped by the roof test (0 under open sky: the streets are as they
  were). Metered **after** post-processing first: the pass needed `requiresIntermediateTexture` and Medium's post went
  1.1 -> 6.8 ms; before it, 0.4 ms. A flat +0.6 stops left a room lit by two small windows at 12; 1.6 burned white rooms.
* **The light did come from the openings** (`FPSKitTownLightmaps.BatchLightReport`: a 25 cm flood fill of each room held
  in by the door heads, its openings and which the sun enters, the lightmap read back through the GPU): the baked light
  falls 8-27x from an opening to the far side and the ceiling over the sun's patch is 2-3x the rest. Pilot 1's views stood
  at each room's way in looking away from its door. Each room now has a second view from its far side facing its light,
  and a third room was added whose door the sun comes in at (`ViewProbe.PilotViews`).
* **The rooms' own reflections.** Every house and shop shows one warm room cubemap; under the opened eye it laid an even
  sheen over a lightmapped room (with all reflections off the fall-off showed; with only the indoor probes off the walls
  reflected the sky). The pilot rooms' probes are captured box-projected from the room's middle **at the end of the probe
  volume bake** (`CaptureReflections`). Captured in the light-look refresh right after the probes were placed (any tier)
  the mud walls read wet and grey-blue; under Low a room was too bright for the eye to bring down (137).
* **The arms indoors**: in the shade they keep the sun's share less by the stops the eye opened (`FirstPersonShade`). At a
  doorway they still read pale: the 3 m probe grid there sees the street (physically, a hand in a doorway is in its light).
* **Results** (release build, High, adapted): rooms 100-114 from their way in, 107-126 facing their openings, clipped 0-6 %
  (the openings), crushed under 0.5 %; the shop 107; streets 130/90/90 unchanged. The tour: unlit old-house rooms 55-74
  -> about 100, crushed 20-25 % -> 0-3 % (the second old house's majlis 11.7 %). Soldiers in the far corners visible from
  the doorways (room 2 the weakest by brightness; he reads by colour).
* **Town at his split** (10 cm walk-in, 20 cm seen-only): houses 264,700 m², walk-in shops 8,900, seen-only 23,500; 28 M
  texels, about 47 lightmaps of 1024² at the pilot's 57 % packing, about 130 MB (65 without direction), 1.4-2.4 h to bake.
* **GPU on Medium** (`FrameCostProbe`, median of seven views, ±2-3 ms between runs at this laptop's heat): sun shadows
  6.5-7.5 ms (small props' 0.3-3.4 of it), SMAA 1.7-3.0, the arms camera 0.8-2.8, transparent 2.1, shadows 80 -> 50 m 1.1,
  post 0.4. `cost-bench` freezes the player while a board sensor is at its 75 C limit (its numbers are medians); the walk
  bench stops instead (a pause would count as one long frame).

## Glass that breaks like glass

2026-11-06, his note on a screenshot of a shot windscreen: "very artificial ... random and bad". The crack was a square picture on a quad, turned to face the shot and spun at random, so it stood proud of the curved
glass and its corners hung over the bonnet. A shot also chose its window by the nearest of six bounding boxes, so it could break the wrong one, and falling glass came from the box of the window.

Now: `GlassSurface` flattens a pane's own triangles to a plane and can say which point of the glass any flat position is. `GlassFracture.Crack` walks cracks across that: a crushed bull's-eye with a hole, radial cracks of varied length with branches, arcs between them.
A crack ends at the frame (found to within a few millimetres) or on any crack already there, which is what makes a second round's web look like a second round's. The lines are ribbons on the surface in one mesh per pane, unlit, each with its own brightness in vertex colour (cracks glint unevenly).
Ordinary panes come apart from the first blow by `GlassFracture.Pieces`, polar cells clipped to the rectangle with shared corners; pieces at the frame may stay, more at the sill; the rest let go outwards from the blow, one mesh moved by hand (`ShardFlight`), and lie flat where they land. Tempered goes in cubes sampled over its real triangles, so the falling cloud has the window's shape.
Cost: nothing until struck; a few milliseconds on a blow at most. No colliders were added; the trigger round each car's cabin went (rays test every car's box in its own space, then its windows).

## Cars of our own

Same day: "all cars are same", "use blender", "unique real looking colorful cars". Docs/DESERT_VEHICLES.md section 4 said a script cannot make a real-looking car. It was too pessimistic about a grid: `Tools/blender/make_cars.py` lofts a body through cross-sections (stations along, rings round), smooths it with Catmull-Clark, then assigns each grid cell a part and a surface. So a window fits because it IS that piece of the surface, an arch is the body's lower edge following the wheel, and doors, pillars and seams come out of the same grid. A preview render is 17 s: judge shape in Blender before touching Unity.
What it still is not: hand-modelled. Lamps and grilles are bands on the nose, not sculpted units.
Unity numbers a mesh's submeshes by the first material it meets, not by slot: the first import had black bodies and colour on the trim. Faces are written in slot order.

## Driving from the seat

"Car controller is very bad", "no sound or other animation", "like this" (a picture of a cockpit view from a mobile game: only the idea, not its look), "shoot via the gun while driving ... the car has not to be stop".
Keys are all or nothing, so WheelCollider steering went straight onto full lock and the car lurched or spun. The lock is now what the speed can hold, it takes a quarter of a second to wind on, the yaw is led to what the wheels ask and a slide is bled off; none of it under the handbrake. Measured: lane change at 77 km/h with keys' full lock: 0.6 m/s sideways, 13 degrees, no speed lost.
His touchpad decided the gun: disable-while-typing kills the pointer while a key is held, so W held and aim is impossible. Bringing the gun up sets a cruise at the speed it was doing. Measured: 49 km/h held for 2.7 s with no key.
Both hands go to the gun, as on foot; the wheel still answers A and D. One hand on the wheel and the rifle in the other was not done: the reload needs the left hand, and sights need both.
Sound: `Tools/generate-car-audio.py`, synthesis: a four-cylinder's firing harmonics at three revs, crossfaded and pitched by `CarAudio`. Mirrors show a painted guess of sky and road: a real reflection is a second camera.

Same day, after his first drive: "low poly", "wrong for reverse", "no drift", "a soldier attacks me then the car got upside up and I got killed", "the pieces then freeze".
The flip: a soldier's moved-by-hand capsule and hitboxes pressed into the rigidbody, and the physics engine threw the car out of them. Measured with soldiers warped against it: people collide, 57-85 degrees of tilt and up to 9.5 m/s upward; layers ignored, 0.2 degrees and nothing. Rule: vehicles and people are not solids to each other.
Reverse: real physics were right (tail goes the way of the key) and read as wrong from the seat, where what is seen is the nose. His answer named Down and Left, so the nose goes the way the key says, lock 20 degrees; `reverseTurnsAsPressed` off restores a real car.
Drift: WheelColliders either grip or spin (63 km/h to nothing, 111 degrees, the first try). So a slide is flown: tyre grip low, nose held at 38 degrees inside the path by the key, path bent to the nose, speed let down slowly. Measured: 41 degrees at most, 63 to 38 km/h in 1.1 s of full lock, 8 degrees off heading 0.4 s after letting go.
Frozen glass: the cubes collided with the car's box, whose top is under the windows, and came to rest on nothing visible; and a non-looping particle system that had stopped never moved what it was then given. Now a ground plane per burst, looping.
Low poly: body shapes redone (lower noses, raked screens, shaped sides, wide arches), near detail to about 40 m and the middle level to about 200 m, its wheels 26-sided, and the hand-made pack cars recoloured alongside.

