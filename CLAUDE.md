# CLAUDE.md

Open-world FPS in the making, **Unity 6000.6.0f1**, **URP 17.6.0**. The direction is
`Docs/VISION_2200.md` (year 2200+, blind sound-hunting people, kill the Sovereign, co-op with
betrayal); the plan is `Docs/PHASE1_DESIGN.md`. The seven arenas (Warehouse, Snowbound, Desert,
Rooftop, Fairground, Mars, The Auger House) are now **districts played as open world** from the
menu. The level code (32 levels per arena: roster + strict clock + objective + stars) still runs
when a scene is played without the world session (editor Play, tests, the HUD editor) and goes
in phase 9.

The long-form history behind every rule below (the bugs, the measurements, the reports) is in
`Docs/DESIGN_NOTES.md`, with the same section names. Read the relevant section before
changing a system it covers. Where anything disagrees with a generic Unity skill, this file wins.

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
- Wounds (`EnemyWounds`) only slow or loosen an enemy; thresholds stretch by archetype
  `woundResistance`; bosses never crawl, disarm or die to one headshot. Lethal headshots are
  raised damage in `Hitbox.Receive`, never a side-channel kill. **A limb hit never kills**:
  `Hitbox.Receive` caps its core share (`DamageInfo.coreCapped`, floor
  `BodyDamageProfile.limbCoreFloor`); only head/neck/torso, blasts and melee finish a body.
  Limb states (Healthy, Wounded, Crippled, Severed) never improve: one crippled leg limps for
  life, two (or a severed one) crawl for life, and nothing stands a crawler up. Tuning is one
  `BodyDamageProfile` per type (`EnemyArchetype.bodyProfile`, `FPSKitBodyProfiles`). A hurt
  body moves by its clip's root motion with the agent following (`EnemyMotor`; every gait since
  Stage 2). Never reparent anything into the enemy's Animator hierarchy in play (it rebinds and
  freezes values): weapons are root children laid on sockets each frame. Write Defaults stays off.
  Standing still is its own state: no long idle at a movement blend tree's centre. Enemy body changes:
  FPSKit > Enemy > Build Rigged Soldier, then FPSKit > Enemy AI > Run Limb Test (open editor).
  Blood on surfaces is `FPSKit/BloodSurface` (probe-lit, reflection normalised to the light where it lies, F0 0.02); its quads use BlendProbes, never Off (sky light indoors came out white). Particles are Simple Lit. Blood obeys `GameSettings.Blood`.
  A limb comes off a living body only to a heavy blow (`WeaponData.damageClass` Heavy within
  `heavyRange`, or a blast) on a limb already crippled, with Blood on, never a boss (`EnemyBrutality`);
  pieces are capped (`SeveredPiece`). A melee blow's reaction starts on its contact frame: never slow
  `Time.timeScale` for hit-stop (VerifyCombat measures it). Stage 3 check: `FPSKitStage3Test.Batch`.
- Neck wound (`EnemyNeckWound`, added by `EnemyGore`): a light round through the neck is held short of a kill in `Hitbox.Receive`; he drops the rifle, both hands
  on the throat (`EnemyBody.ClutchHand`, axes from his shoulders, never the root), `EnemyAI.ThroatOpen` stops the fight and the flight, the artery pumps in beats
  (`BloodFX.Jet`) and the bleeding kills him as damage flagged `DamageInfo.bleed`, credited to the shooter. Never a boss; heavy rounds, blasts and a second round still finish him.
  A big splash is many fine drops (`BloodLibrary.splash`), not big ones. Check: `FPSKitNeckWoundTest.Batch` (`UNITY_GRAPHICS=1`; frames in Build/NeckWound).
- Cars (`Docs/DESIGN_NOTES.md` "Cars of our own", "Driving from the seat"): Blender models from `Tools/blender/make_cars.py` (six bodies; a body is one grid of sections cut by cell into paint, glass, lamps, doors; faces in slot order, or Unity's submeshes swap paint and trim), one atlas, paint per car (`FPSKitCars`).
  Parked = one merged mesh, three materials, no static batching (a broken window takes a copy of the mesh). The saved desert takes them with no rebuild or bake: `Tools/unity-batch.sh FPSKitBatch.PatchDesertCars`. A car's box starts at the sills: a box to the ground stopped it dead on a kerb.
  `DrivableCar`: first-person from the seat by default (C for chase); the lock narrows with speed to `cornerGrip`, yaw is led to what the wheels ask, a slide is bled off, an engine with gears drives sound, needle and shifts. Gun up (Q, or firing) sets a cruise, because W held kills his touchpad's pointer: the car holds its speed, W/S nudge it. Rounds fired from the seat skip his own car (`DrivableCar.Cast`) and do break its glass. Vehicles and people (Enemy, Civilian) never collide as solids (`PeopleDoNotCollide`; `VehicleStrike` deals with them by overlap): a soldier pressed into a car threw it 60-85 degrees over, measured. Nobody melees a driver; rounds through the glass only. It rights itself (`StayOnWheels`). Handbrake at speed = a flown drift (key sets the nose's angle inside the path); Down + Left turns the nose left (`reverseTurnsAsPressed`, off = a real car). A serialized field keeps the value saved in the scene when its default changes: re-run the patch after retuning. About one parked car in three is a hand-made pack car in a town colour (`PlacePack`). Hands: `ViewModelRig.PlaceArmsOnWheel`, world view and depth. Check: `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKit.EditorTools.FPSKitCarsTest.Batch` (pictures and numbers in Build/CarsTest; keys cannot be simulated in batch).
- Glass breaks as geometry (`GlassFracture`, "Glass that breaks like glass"): cracks are lines on the pane's own surface that stop at the frame and at earlier cracks, never a picture on a quad. Windows are hit by their real triangles (`CarGlass.Trace`), not bounding boxes. Laminated windscreens star and hold; tempered goes in cubes sampled from the window's triangles, falling to a plane at the ground found with cars left out (a car's collision box tops out under its windows: cubes froze in mid-air on it; `HangingCubes` in the test); ordinary panes come apart from the first blow, some pieces staying in the frame.
- Bullet impacts: `FPSImpactManager.HandleImpact(RaycastHit)` from every gun (Weapon, EnemyAI, TechnicalTruck); surface = struck face's
  material on a multi-material mesh, else the collider's `Surface_*` physics material, else the tag. Pooled only (one marks mesh, three
  particle systems, three lights): never instantiate per shot. Physics materials keep default friction. Check: `FPSKitBatch.VerifyImpacts`.
- Grab and punch (`MeleeGrapple`, `Docs/DESIGN_NOTES.md` "The grab and punch", "Held is a fight"): face to face (head within
  `grabRange`, crosshair on it, facing) the press clinches him: bowed into the hand, chin up, eyes below the player's, the hand on
  the left side of his neck under the skull, arm in from the left (`MeleeSettings.grip`, by the head's own axes; Unity's cross is
  left-handed: the player's left is `Cross(up, toPlayer)` -- reversed, every grip sat on his right, forearm across his face); presses punch the face, straight/hook/uppercut (never finishing: `heldFloor`), then
  the overhand (kills a standard enemy, floors an elite); a hook at the belly doubles him over, the next press takes him bent.
  Never a boss. Held is a fight (`EnemyAI.UpdateStruggle`): he pulls back, winds up and punches the player unless a punch to his
  face stops it, and left alone (`releaseAfter`) or after `countersToBreak` he wrenches free and runs (`Bolting`). Pinned by
  `EnemyAI.Grapple` (back and forth only: a sideways sway orbited the view), holder collisions off, no `PlayAction` over the hold.
  While holding, the arms camera takes the world's FOV, eye and clip planes and keeps the world's depth (`SharedDepth`: the hand wraps
  behind his neck instead of lying in front of it). Measure a keyed bend in Blender before trusting a preview. Keyed clips on the Action layer
  (Blender: `Tools/blender/enemy_grabbed_clips.py`; set fps after Blender's FBX import, reset bone scale every frame, mute the IK
  to preview a bake). A melee kill is `Spun` (ragdoll along the blow), never the head-shot drop. Face damage: Blender shape keys
  (`Tools/blender/face_damage_keys.py`) baked onto the game's head by position (`FPSKitBatch.BakeFaceDamage`), driven by
  `FacialDamageHandler`. A staged test enemy has its `EnemyBrain` removed, not disabled. Judge it in motion:
  `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKit.EditorTools.FPSKitPlayerShots.BatchGrappleVideo` + `Tools/shots/frames_to_video.py`
  (stood on open navmesh, or he is held short). Check: `FPSKitBatch.VerifyGrapple`.
- Punch (`MeleeStrike`): damage is a share of the target's pool by role (boss only chips);
  the touch button is always shown; the gun is lowered via `Weapon.Lower`, hits reported via
  `Weapon.ReportHit`. Drawn as a rifle-butt strike (`MeleeStrike.AnimateButt` via
  `Weapon.HandsRotation`/`HandsOffset`); no fist is built. Hands are lofted (`BuildGunHands`).
- The player's view is a hybrid (`Docs/DESIGN_NOTES.md` "The player is a body"): arms and gun are the
  first-person view model (`ViewModelRig`: FP_Arms, IK on the gun's grip points; the gun's motion from the
  Low Poly Shooter Pack's clips, baked as deltas into `FirstPersonClips` by `FPSKitBatch.BakeFirstPersonClips`
  from Assets/AnimationStaging, played about our own grip; no clip drives a bone of our arms) on
  the FirstPerson layer under a stacked arms camera (own FOV; post-processing on it, the stack's last camera, and off on the
  world's, so it runs once: `QualityTiers.ApplyPost`; set back `eyeBack`
  except when aiming; while holding a man, the world's FOV, eye and depth); `PlayerBody` is legs, kick and shadow only (upper body shadow-only). Sizes are judged in a fight, not the rest pose: his stance dips 16 cm, so the player's eye (`playerHeight` 1.63 = 1.48 over the feet) is level with a fighting Grunt's, VerifyCombat measures it, and no man-sized archetype is under scale 1 (his note 2026-11-04: "very tall", "teenage"). Looking down: drawn to the belly only (the chest from above is a black hole of vest panels, shoulders fill the view), stood `lookDownBack` behind the eye and `lookDownAside` left, square legs when still (`StandLegs` layer); judge at 80 degrees. `legPace` follows the body's scale: re-measure with VerifyEyeCam. Mixamo
  clips never drive the first-person arms. Values in `PlayerBodySettings`. The camera holds for a strike but
  the head goes with the body (`EyeCameraSettings.blowMotion`, his note 2026-11-04); a landed blow shakes it, through `AddShake` (Camera Shake setting). The arms camera renders its own shadows (gun
  self-shadowing); the world's shade reaches the gun only through `FirstPersonShade`. Muzzle light: `FPSMuzzleFlashLight` (player's casts
  shadows, High tier only). See it in a real
  arena: `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKit.EditorTools.FPSKitPlayerShots.Batch` (Build/PlayerShots).
- Reload is animated by the `FirstPersonClips` reload track (`Weapon.ReloadPose` only without them) with
  three `WeaponData` clips on its beats (`Weapon.MagOutBeat`/`MagInBeat`/`BoltBeat`, from the pack's rifle rig); keep them in step.
- The view's own motion is `EyeCamera` (`EyeCameraSettings`): on the camera under the motor's holder, never the
  holder. Steps count off the legs' clips (`PlayerBody.StrideCycles`), so the footsteps, bob and arms are the feet seen.
  Check with `FPSKitBatch.VerifyEyeCam` (bob by gait, 30/60/144 fps, hands on the gun, foot slip).
- Captured animation (`Docs/DESIGN_NOTES.md` "Captured animation"): Ishaan's phone videos (~/MocapVideos, never in git)
  -> `Tools/mocap/mocap.sh process who_move_NN` (MediaPipe in Tools/mocap/.venv, heat-guarded) -> Humanoid clip, first-person
  track (`CapturedFirstPerson`) and settings asset in `Assets/Animations/Captured/<Who>/<Move>/`. Tune in the settings asset and
  re-run; never edit the .anim. A captured move goes into the game only after he approves its preview. Licences:
  `Docs/MOCAP_LICENSES.md` (no SMPL-based or non-commercial tools). Pipeline check: `Tools/mocap/mocap.sh test`.

## Terrain and arenas

- Ground heights: always ask `GroundHeightAt`. Slopes capped at 26 degrees (a vehicle is planned).
  No sub-grid ripples in heightfields (normal maps only). Flat pads are planned before terrain;
  nearest pad wins; claim `Radius + Blend`. `PlanX`/`BuildX` stay in the same order.
- Closed rock meshes are sunk to `LowestGroundIn` their footprint; check mesh winding (a face-out
  closed shape has 100% of normals pointing away from its centroid).
- Kill volumes follow the hazard exactly; nothing standable may sit inside one.
- Industrial: nothing glossy (`Matte`), every walkway has stairs at both ends, walled yards
  have two gates on two sides. Park: everything walkable is the terrain.
- Fairground (`parkZone`) is a **fixed plan** (`PlanFairground`, `FPSKitFairgroundPlan.cs`): sites, walkways
  and plazas have set coordinates; nothing is random-placed. Walkways are paving paint (clockwise-from-above
  winding; the first version was upside-down and invisible). Ground is gently rolling (`duneHeight` 2.6).
  Raised walkable decks are real: hall gallery + stage, coaster station, carousel/bandstand floors, haunted
  balcony, big-top seating, bridge, container lookouts. Each is solid with **flush** stairs (`FgStair`, rise
  0.22) and must not share a plane with a `NoStanding` mesh or sit behind a lip. `VerifyReach`
  (`CheckFairgroundDecks`) proves each is baked and connected; add a new deck's collider name to its list.
  Every attraction/shop door is an `Entrance(...)` in the plan; `CheckWalkwayGraph` and
  `VerifyWalkways` fail if the paving is not one network or a door has none. Anything placed late (clutter, trees) must clear `Keep()` circles, `_fgRoutes` and `SpotEmpty`. Every
  building/tent needs 2+ openings of 2.6m+. Trunks 2.8m apart, fixed tree budget (300). Glow is emissive.
- Rooftop (`rooftopZone`) is a city district (`FPSKitCity*.cs`, `Docs/DESIGN_NOTES.md` "Night Rooftop is a city district"): every building shell needs a
  `NoEnter` volume (a closed box bakes an inside), fire-escape lanes stay 2.2 m wide, every walkable roof keeps two escapes, emissive materials need
  `RealtimeEmissive`. Check with `Tools > MiniFPS > Rooftop > Check Reach` after any change.
- Desert Outpost is a **town** (`desertTownZone`, `FPSKitTown*.cs`, `Docs/DESIGN_NOTES.md` "The desert is a town"): a fixed plan
  (axis-aligned roads, one roundabout), a real `Terrain` whose heights are `_ground`, roads draped on `_townBase` over terrain sunk 18 cm,
  every mesh through `TownMesh` (world-metre UVs, winding from a stated normal). Interiors cut the outer wall's recorded openings; solid masses
  and hollow walls get Not Walkable volumes; outside stairs are planned before walls (parapet gap). Poly Haven props (CC0, `Assets/ThirdParty/PolyHaven`,
  `Tools/polyhaven`) are stood upright and LOD-culled by `FPSKitTownAssets`; never place the 200k+ triangle plant scans. Signs come from
  `Tools/town/make_signs.py` (real Arabic via raqm). The bake ends with `SealTownIslands` (every navmesh piece not joined to the start sealed, baked
  again). `NavMeshModifierVolume.center` defaults to (0,1,0): set it. `CalculatePath` gives up on long routes: prove reachability in short legs.
  Facades (`FPSKitTownFacade`): brick / limestone / plaster with real dressings; fine work in per-chunk `Detail_` meshes (no collider,
  out of the bake, LOD-culled); scene meshes compressed. Tile textures by the courses in them, tint = wanted colour / image mean.
  Memory: the editor was killed (earlyoom) at 6.6 GB playing it. Props collide on their coarsest LOD (convex if dense), parked cars are
  merged meshes (`ParkedCarPrefab`); measure with `FPSKitTownTest.Memory` and `/usr/bin/time -v` round VerifyDesertSpawns (now 4.0 GB peak).
  Check: `FPSKitBatch.VerifyTown` (famous locations reachable, no roof islands, life wired); `FPSKitTownTest.Probe` maps what fails.
  Light probes (`FPSKitTownProbes`) need the probes-only bake at save (`BakeTownProbes`: no lightmaps, sun Mixed/Baked Indirect);
  realtime reflection probes stay out of it (captured headless they drew everything flat white).
  Shops (`FPSKitTownShopfront`): storefront 0.35 m behind the piers, frames 5 cm out of glass/shutter, sign plates 10 cm off the
  wall under a hood, retail cornice, foundation course; `ShopFront` keeps the old draws from the building's random sequence (new
  choices from its own) so the town does not reshuffle. Cover outside shops (`SpinShopCover`) carries `CoverSpot` for EnemyBrain.
  Probe bake indirect is scaled (`TownProbeIndirect` 1.15 since the ground got its real albedo; it was 2.75) so people/cars get ~0.8 of the walls' sky ambient (VerifyTown checks the
  ratio); never judge a dark civilian by its material first. A building's shops share a `ShopLook` (layout-seeded).
  Walls vary per building (`FPSKitTownWalls`, layout-seeded); house interiors are `FPSKitTownInterior` + `FPSKitTownFurniture`
  (`Docs/DESIGN_NOTES.md` "Walls varied and weathered"): new randomness never draws from `b.rng` (replay the old draws when
  replacing code that did, or the town reshuffles). For the navmesh: doorways 1.8 m (1.5-1.6 m joins only sometimes), door
  leaves folded flat against a wall, nothing (plinth, kerb) across a threshold, stair foot 1.5 m in, stairwell cut from the
  first tread with < 2.45 m over its top, no floor or rug over the stairwell, furniture off the 1.4 m lanes to every doorway.
  Room marks sit at each room's way in; VerifyTown `CheckInteriors` wants 95% of rooms / 90% upstairs reached.
- Desert light (`Docs/DESIGN_NOTES.md` "Real light"): adaptive probe volumes on High/Medium (`FPSKitTownGI`, 3 m probes over the
  town, run after the classic probe bake in every desert build); bake the saved scene with `UNITY_GRAPHICS=1 Tools/unity-batch.sh
  FPSKitBatch.BakeDesertLight -force-vulkan` (APV cannot bake on OpenGL; the GPU lightmapper crashes on the Arc, so CPU, ~9 min).
  Low/phones/web keep classic probes (`FPSKitReducedCopy` reverts walls, bounce light, eye, indoor probes). Shadows to 150 m. SSAO is
  contact only (its reach made black corner smudges). The full scene has no "Bounce Light", sun shadows at 1, `EyeAdaptation`, and
  `IndoorReflections` (house and shop box probes with one warm cubemap: URP mirrors the sky indoors otherwise;
  URP fades a probe in from inside its box, so each box reaches 0.1 m past the room's surfaces; at most 40 on, nearest first). Judge with
  `FPSKitPlayerShots.BatchLightingTour -fpskitTag <name>` (switches: FPSKIT_TOUR_SSAO/BOUNCE/REFL/PROBES/INDOOR).
- `FPSKitGraphics.Apply` must never write the three tier assets; only `FPSKitQualityTiers.Ensure` does. The dynamic UI fonts are never saved
  (`FPSKitFontHygiene`), except by `Rebuild Font Assets`.
- Art-pack lookups (`Pack`) may return null; always fall back.
- Generated textures are grayscale; colour stays on the material. `_NORMALMAP` keyword required.

## UI

- UI is built in C# (`UIKit`, builders), never prefabs/UXML. Build buttons with
  `FPSKitMenuBuilder.MakeButton` / `UIKit`; everything else `raycastTarget = false`.
- A panel's component lives on its parent and toggles a child (else `Awake` hides it forever).
- Runtime-built views: `Awake`/`OnEnable` run inside `AddComponent`, before parts are assigned.
  Subscribe at the end of the build; kit controls that listen to children expose an idempotent
  `Wire()`.
- Never write `anchoredPosition` on a grid child (animate `localScale`). Grids go through `UIGrid`.
  Lay out in fractions of measured boxes, not pixels. TMP has no `</alpha>`.
- Text joins go through `UIText` (`Separator`, `Row`, `KeyLabel`); coins through `Wallet.Format`.
- Devices: `DeviceProfile` = reach + form + orientation. The only screen read is
  `TouchMetrics.ScreenDpi` (WebGL uses `WebDevice.FramebufferDpi`). A handset gets its own
  layout (`ApplyFormLayout`), not a scaled desktop. Landscape-only everywhere. Touch sizes are in
  millimetres (`TouchProfile.asset`). Measure canvas scale on the first frame, not in `Start`.
- Show controls/instructions only for equipment the player actually has.
- `UITheme.asset` field initialisers are the spec; flat, matte, one amber accent plus six arena
  signal colours. New icons need `FPSKitBatch.ImportUiKit`.
- No developer logs on the player's screen (WebGL page only with `?debug`).
- Text fields on touch use the game's own keyboard (`OnScreenKeyboard.Attach`), never the
  OS one; desktop types into the field. Keys are not Selectables (they would steal focus).
- UI sound goes through `UISfx` (clips on `UITheme`, filled by `ImportUiKit`); kit buttons get
  a `UIButtonSound` automatically, so set a voice with `UIButtonSound.On`, never `AddComponent`.
- Only the top `OverlayPanel` answers Back. One-line kit texts hold their line height
  (`UITextFloor`), so size card cells with `UIGrid.ContentHeight`, not an aspect alone.
- Level select is choose-then-play: tiles choose, the `LevelDetail` pane has PLAY.
  Hover never changes the pane, and the grid/pane split is fixed flex (content-sized widths
  made the screen shake).
- Corners are slightly rounded (`UITheme.cornerRadius`, `FlatRect.cornerRadius`; 0 = square for
  full-screen sheets, bars across the screen and tabs; 999 = pill). Short choices (2-4) in
  Settings are `UISegmented`; longer lists keep `UIChoice` arrows.

## Platforms

- WebGL uses the `PROJECT:FPSKit` template. Touch layer is added to staged scene copies
  (`StageTouchScenes`) for WebGL and Android, never to the real scenes.
- **Never change `companyName` or `productName`** (orphans every web save). Android app id is
  validated by `ResolveApplicationId`. No INTERNET permission. Signing only from `FPSKIT_*` env
  vars; never commit keystores. `targetSdkVersion` is explicit.
- Quality: three tiers, chosen once then the player's. Low render scale stays 1.0.

## Verifying

Use the `verify` skill. Checks run via `Tools/unity-batch.sh FPSKitBatch.<Verify*>`:
Controls, Replay, Levels, Store, Combat, Wounds, Bomb, Flow, Terrain, Reach, Zone, Devices, Statics,
Objectives, Rosters, Touch, HudLayout, SaveRename, WorldFlow; UI kit gallery via `FPSKitUIKit.VerifyGallery`.
A play-mode test measuring speed must set `Time.captureDeltaTime = 1f/60f`. Tests that exist
to prove a rule must fail with the rule deleted (hence public `ControlSettings.CanRead`,
`DeviceProfile.FormFor`). If `VerifyReach` fails by more than a few percent, read the reported
extents before changing anything.

## Realism

- Judge realism by `FPSKitBatch.AuditRealism` (FPSKit > Realism > Audit Arena, `UNITY_GRAPHICS=1`, about 3 min): its
  measurements and its close-up, wireframe, texel and five-light evidence (`Docs/REALISM_AUDIT_<Arena>.md`,
  `Build/Realism/`), never a screenshot alone; unsure is UNCERTAIN, never fine (`Docs/DESIGN_NOTES.md` "The realism audit").
  Its walk (`WalkRoute`) is also the frame-time benchmark's (`WalkProbe`, `Tools/walk-bench.sh`). Every downloaded asset goes in `LICENSES.md`.
  A fix's before/after: `-fpskitRealismAlso "Name,Name"` forces those objects into the evidence. Brightness alone is not colour:
  natural materials must pass `NaturalChromaFloor` (a scan tinted into range was bright orange). Brighter surfaces change the
  bounce: after an albedo change re-bake and re-measure VerifyTown's probe ratio and the lighting tour.

## Conventions

- Tags/layers are provisioned in `EnsureProjectTagsAndLayers()` only.
- Tunables: `[Header]`-grouped public fields with plain-prose `[Tooltip]`s; doc comments say why.
- `.meta` files committed and kept in sync.
- `Tools/generate-placeholder-audio.py`: save/restore `random.getstate()` around new noise clips.
- Build with no sound: suspect a corrupted `Library/` first (delete it with Unity closed).
