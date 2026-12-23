# Audit: vehicles, traffic, theft, combat, police and wanted stars (2026-12-23)

Audit only. No code, scene, rule or asset was changed. No Unity, Blender, Studio or game run was made for it. Every
claim cites a file and line read on branch `claude/gifted-lamport-ho6dv7` at `dc685df2`, or a report. Where nothing was
measured, it says "not measured".

**Labels used:** Existing and verified / Existing but requires adaptation / Partially implemented / Missing / Proposed /
Deferred. "Verified" means a check or report shows it working. It does not mean it works in Kesar. Each row says
separately whether it runs in the **Kesar scene** today. The Kesar scene means `FPSKitKesarMain` with `KesarWorld`,
Save v2 (`KesarSave`), `WorldStreamer` streaming and floating origin, and `KesarPeople`.

## 1. The short answer

All of the 2026-11-06 to 11-11 "GTA" work exists, but **only in the old desert arena** (level mode and WorldSession
mode). None of it is in the Kesar scene. The Kesar player is built **"without weapons"** (`Editor/FPSKitKesarMain.cs:134`).
It is `walkOnly` (`:139`), which skips the player's noise, condition and gun pickup (`Runtime/PlayerMotor.cs:300-306`).
It has no `Health` component (no `AddComponent<Health>` anywhere in Runtime). The scene has no `LevelManager`,
`WorldDirector`, `TrafficDirector` or `DrivableCar`.

The code is reusable, but every piece rests on desert assumptions:
- right-hand traffic with a left-hand-drive seat;
- routes in local coordinates;
- the desert `Civilian` with a NavMeshAgent and `Health`;
- `LevelManager.SpawnOutsider` for police officers;
- its own E key outside Kesar's single interaction resolver.

Kesar's walkers are a different system (`KesarPeople`). They cannot be hurt. They are not on the layers the vehicle code
looks for, and they react only to gunfire they see.

## 2. Inventory

| Feature | Label | In Kesar today? | Evidence and what it needs |
|---|---|---|---|
| Player drivable car (physics, gears, seat view, chase view, gun cruise, handbrake drift, rights itself) | Existing but requires adaptation | **No** | `Runtime/DrivableCar.cs` (1,273 lines): WheelColliders on a Rigidbody (`:7`, `:341-353`). Checked in the desert by `FPSKitCarsTest` (VEHICLES_AND_GLASS.md). That test is not seeded: one check failed once in three runs (memory, gta-open-world-2026-11-11). Left-hand-drive exit `exitOffset = (-1.9, 0, 0.3)` (`:91`, `:228`). Reads E itself (`:436-468`, `:537`), outside `KesarInteract`. |
| Seat, door and exit sequence | Existing but requires adaptation | No | `DrivableCar.cs:1079` onward (door open, into the seat, door shut). Exit tries several offsets (`:674-678`). The side must follow the driving side. |
| Car models of our own (Saloon, OldSaloon/Taxi, Hatch, OffRoader, Pickup, Minibus) | Existing but requires adaptation | No | `Editor/FPSKitCars.cs:31-37`, `Assets/Models/Cars/*.fbx`, prefabs `Assets/FPSKit_Generated/Town/Cars/Traffic_*.prefab`. They are left-hand drive (seat `TrafficCar.seatLocal` x = -0.38, `TrafficCar.cs:24`). The Saloon is G3a's reference vehicle (G3A_REPORT.md:60). |
| Kesar vehicle designs Mira and Rivan (right-hand drive, 4 LODs, doors, bonnet, boot, damage studies, glass study, audio) | Partially implemented (review copies, no approval found) | No | `VehicleApproval/KesarVehicles_v1/README.md` (untracked folder, another session's). LOD0 32,060 and 33,060 triangles, LOD3 1,178 and 1,195. Driver at Blender -X, intended Unity +X. "The stock FPSKit setup assumes a left driver. ... must be checked before hookup." No Unity import, prefab or LODGroup. No approval line in DECISIONS.md or memory. |
| Civilian traffic (routes, queuing, overtaking stood cars, stop lines, signals, roundabout, horn, flee from gunfire, pooled cars and drivers) | Existing but requires adaptation | No | `Runtime/TrafficDirector.cs` and `Runtime/TrafficCar.cs`. Kinematic along route points (`TrafficCar.cs:9`, `:230-245`). Routes come from the desert builder (`Editor/FPSKitTownLife.cs:21,59`), with lanes on the right (`TrafficDirector.cs:5`). Overtakes left first (`TrafficCar.cs:365`). Routes and `_routePos` are local `Vector3`s with no handling of `WorldStreamer.Shifted`. |
| Seated drivers | Existing but requires adaptation | No | `Runtime/VehicleDriver.cs`. Bodies are the desert civilian prefabs (`:55`). A driver who gets out becomes a desert `Civilian` through `CivilianDirector.Adopt` (`TrafficCar.cs:407,497`). Without a `CivilianDirector` the driver never leaves (`:451`). |
| Running people over | Existing but requires adaptation | No | `Runtime/VehicleStrike.cs`: masks Civilian/Enemy/Player (`:47`), needs `Health` on the target (`:96`), and calls `Civilian.KnockDown` / `EnemyAI.Knock` (`:129-130`). Kesar walkers have no `Health`. No layer is set for them in `FPSKitKesarPeople.cs` or `KesarPeople.cs`, and their body is a kinematic Rigidbody (`KesarPeople.cs:512`). |
| People never collide with cars as solids | Existing but requires adaptation | No | `DrivableCar.cs:408-415` ignores only the Enemy and Civilian layers. Kesar walkers would meet a car as kinematic solids: the 60-85 degree flip the rule was written for (VEHICLES_AND_GLASS.md). |
| Car theft (take any traffic or parked car) | Existing but requires adaptation | No | `DrivableCar.Steal` and `StealParked` (`:161-206`); the search (`:258-284`). The search runs only from the first `DrivableCar` alive (`:436`), so a scene with none never offers a theft. Parked cars are found by the holder name `Cars_*` (`:149-152`). |
| Glass, dents, wrecks, fire | Existing but requires adaptation | No | `CarGlass`, `GlassFracture`, `CarDents`, `CarWreck`, added at run time (`DrivableCar.cs:354-356`, `TrafficCar.cs:85-90`). World-space particles (`CarWreck.cs:249`, `DrivableCar.cs:1259`). Skid trails (`DrivableCar.cs:1229`) need moving on an origin shift. |
| Car sounds (engine by revs, shifts, crash, horn, siren) | Existing but requires adaptation | No | `CarAudio.cs`, `DrivableCar.cs:825,1058`, `TrafficCar.Honk` (`:426`). Generated siren `PoliceDirector.cs:296`. Kesar audio set `VehicleApproval/.../Audio_v3/Vehicle.wav` (review copy). His play-test item 1: no sound in Kesar. |
| Wanted stars 0-5 | Existing but requires adaptation | No | `Runtime/WantedLevel.cs`: static, not saved (`:6`). Theft gives 1 star, killing a civilian at least 2, killing an officer at least 3 (`:39-44`). Cools down after `25 + 10*stars` s out of sight (`:35`). Reports come straight from the act, with no witness (`DrivableCar.cs:172`, `Civilian.cs:103,306`, `VehicleDriver.cs:263`). |
| Wanted HUD | Partially implemented | No | Five pips on their own canvas (`PoliceDirector.cs:183-208`). Not in the pixel-UI kit. Never seen by him (memory, gta-open-world). |
| Police in cars | Existing but requires adaptation | No | `PoliceDirector.cs`: added by `TrafficDirector.Start` (`TrafficDirector.cs:63`). The car is a white `Traffic_Saloon` with a primitive-cube light bar (`PoliceDirector.cs:113-142,229-255`). It drives a traffic route to the point nearest the player and stops (`TrafficDirector.cs:178-217`). It does not pursue a moving car (memory, gta-open-world: "police only follow routes to where he is"). |
| Police on foot | Partially implemented | No | Officers come only from `LevelManager.SpawnOutsider` (`PoliceDirector.cs:146-150`, `LevelManager.cs:1183-1194`). They are the arena's ordinary soldier: "there is no police model in the project yet" (`PoliceDirector.cs:12-13`). Kesar has no `LevelManager`, so it would get no officers. |
| Police patrols with no crime | Missing | No | Nothing spawns police at 0 stars (`PoliceDirector.cs:62`, `CarsFor(0)=0`). |
| Pursuit of a fleeing vehicle, roadblocks, arrest | Missing | No | Not in code. POLICE-003 asks for "pursue, apprehend, custody". |
| Police vehicle in Kesar identity | Missing (identity Existing and verified as a building finish) | No | The Crime-Data Station palette is "police indigo for the institution, Kesar saffron for way-finding, teal for records, on warm white", with a stepped-arch ring and sound-wave emblem (`BuildingApproval/KesarCrimeDataStation_v1/REPORTS/PHASE1_PROPOSAL.md:287-289`). Finish approved 2026-12-10 (memory). The station is not in Kesar's nine tiles; it appears only in the inspection set (`Tools/blender/inspection_set.py`, `Editor/StreetSetScene.cs`). |
| Guns (`Weapon`/`WeaponData`, reload, view model, aim assist, impacts) | Existing and verified (desert), requires adaptation for Kesar | No | `Weapon.cs` has no `LevelManager` dependency. It needs the player rig built by `FPSKitSceneBuilder.BuildPlayer` (`Editor/FPSKitSceneBuilder.cs:1851`): the arms camera, `ViewModelRig` and `FirstPersonClips`. Checks: VerifyCombat, VerifyImpacts (CLAUDE.md). |
| Melee: punch, kick, grab and punch | Existing and verified on enemies only | No | `MeleeStrike.cs:666` skips any target without `EnemyAI`. `MeleeGrapple` uses `EnemyAI.Grapple` (COMBAT_AND_BODY.md). Civilians cannot be punched by design (`Civilian.cs` header). |
| Health, hitboxes, limb wounds, neck wound, gore | Existing and verified (enemies) | No | `Health.cs` (`DamageInfo` `:68`, `Kill` `:307`), `Hitbox.cs`, EnemyWounds and others (COMBAT_AND_BODY.md, VerifyWounds and VerifyGrapple). |
| Citizen wound regions | Partially implemented | Yes, but switched off | 16 wound colliders made and kept off: "Nobody can be hurt in FP1.4 (Ishaan 2026-12-18)" (`KesarCitizen.cs:8,20-22`). The builder fails if any is on (`FPSKitKesarPeople.cs:602`). |
| Ragdoll | Existing (enemies, desert civilians), Missing for Kesar citizens | No | `RagdollController.cs` (344 lines). No Rigidbody or joint is set up in `FPSKitKesarPeople.cs`. |
| Fear and flee | Existing and verified (FEAR-003 gunfire seen) | **Yes** | `KesarPeople.cs:12,91,528-531,633-640,764-772`: flee along the walk graph away from the shot. Only `NoiseKind.Gunfire` is used. The Kesar player makes no noise (walkOnly), so in play nothing triggers it today; only tests do. |
| Bumps and shoves (no injury, no crime: NPC-008) | Existing and verified | Yes | `KesarPeopleContact.cs:266-273` (bump, shoulder, stagger). No `DamageInfo` is involved. Keep it separate from injury. |
| Player defeat and respawn | Existing but requires adaptation | No | `WorldDirector.OnPlayerDied` / `Respawn` (`WorldDirector.cs:162-175`) banks Wallet coins. That would break ECON-004 (demo credits never touch Wallet). DECISIONS 2026-12-06: "wake at nearest clinic, charge by treatment, free basic care". |
| Impact pooling (bullets) | Existing and verified | Can be used (it creates itself) | `FPSImpactManager.Instance` creates itself (`:44-50`). Pooled, never instantiated per shot (VEHICLES_AND_GLASS.md, VerifyImpacts). Walkers' capsules already take impacts (`KesarCitizen.cs:8`). |
| Blows to props (doors, bins, glass, loose rigidbodies) | Existing and verified (desert) | Not wired in Kesar | `WorldHit.cs:4-30` (`IWorldHit`). |
| G3a lane and junction graph | Existing and verified (data) | **Not shipped** | `Runtime/RoadGraph.cs` (data only). Written only to `Build/WorldGen/g3a/road_graph.json` (git-ignored, `.gitignore:136`). It holds 27 nodes, 33 segments, 78 lanes, 140 connectors, 59 crossings, `drivingSide: left` (read from the file). 64 lanes are open to cars (G3A_REPORT.md:47-49,101). No signals as objects: crossings carry `signal` only as data (G3A_REPORT.md:316). |
| Left-hand traffic | Existing and verified (data) / Missing (behaviour) | No | WORLD-008 r4 approved, `driving_side: left`. G3A-W8: 78 of 78 lanes on the left. All behaviour code assumes right-hand traffic and left-hand drive (rows above). |
| Drive collision always present | Missing | No | Street and land collision live in the tiles: "buildings, plants and collision come and go with the tiles" (`KesarGroundLayer.cs:2`). The streamer does not hold the player while driving (`WorldStreamer.cs:235-237`). |
| Vehicle state in Save v2 | Missing | No | `KesarSave.Snap` keeps the player's place, doors and jobs only (`KesarSave.cs:22`). The save point is taken from the motor (`:138`): a save while seated would store the seat. |

## 3. What blocks running it in Kesar (cross-cutting)

1. **Interaction.** `DrivableCar` reads E for itself (`DrivableCar.cs:467,537`). Kesar's rule is one resolver, one action
   per press (`KesarInteract.cs:5-12`). Getting in, getting out and stealing must become `KesarInteract` candidates
   (a new `Kind.Vehicle` with its priority). Otherwise one press opens a door and enters a car together.
2. **Driving side.** About eight places hard-code the desert's left-hand drive and right-hand traffic: the seat
   (`TrafficCar.cs:24`), the overtaking side (`:365`), where a dead driver is put (`:394`), the exit sides tried
   (`:401,452`), the drivable exit (`DrivableCar.cs:91,228`), and the route builder. Each must read WORLD-008's
   `driving_side` through `RuleParams` with the rule ID cited, as G3a does. The desert stays as it is (WORLD-008).
3. **Coordinates.** Kesar systems store true coordinates and convert with `WorldStreamer.ToLocal`, or follow `Shifted`
   (`KesarPeople.cs:100`). Traffic routes and `_routePos` are local and never shifted.
4. **People.** Every vehicle reaction targets the desert `Civilian` (NavMeshAgent, `Health`, Civilian layer). Kesar
   walkers have no `Health`, are on no special layer and are moved by `KesarPeople`. Needed: a walker layer, a light
   hurt and defeat proxy per walker, and a way for a driver getting out to become a walker (`KesarPeople` placing one
   is the PROTOTYPE-002 "arrival" case).
5. **Officers.** They need a spawner of their own (not `LevelManager`), a police body, and a police brain that is not
   always hostile.
6. **Player.** It needs `Health`, a defeat path that respects ECON-004, the weapon rig, and `PlayerNoise` (it emits the
   gunfire walkers flee from, `PlayerNoise.cs:49`).
7. **Collision under a car.** Street collision is in the tiles and the car is not held (item 6 of section 4).
8. **Keys.** G and F are the main game's bomb and use-item keys (RULE_CONFLICTS.md). Kesar's driving keys must go
   through its own `ControlSettings` copy (`KesarPlayer.cs:36-39`).

## 4. Vehicles across origin shifts and streaming at speed

**What is true today (measured or read):**
- Kesar is 768 m square (`FPSKitKesar.cs:43`). The origin starts at home in 16 m steps (`FPSKitKesarMain.cs:124`,
  `FPSKitKesar.cs:44`). A shift happens past `originShiftDistance` (default 2,000 m, `WorldStreamer.cs:78,222`). The
  Kesar builder does not set it, so **inside the nine tiles a shift never happens in normal play**. Only tests force
  one (FP14 step 3 KP-11, the jobs tests). The vehicle code must still survive one: a later district, a lowered
  threshold, co-op.
- A shift moves every root object and the navmesh, warps agents and calls `Physics.SyncTransforms` (`WorldStreamer.cs:383-417`).
  It does **not** move:
  - cached positions (traffic routes, `_routePos`, police stop points, `WantedLevel.LastCrimeAt`);
  - world-space particles (car smoke and fire, dust, impacts);
  - `TrailRenderer` points (skid marks).
- Tiles load round the player within the haze radius + 24 m and unload at + 56 m (`KesarWorld.cs:97`). The radius is
  156, 200 or 250 m by tier (`Resources/WorldSettings.json` visibility). The streamer also looks 4 s ahead at the
  present speed (`WorldStreamer.cs:74,111`): 80 m ahead at 20 m/s.
- Ground and street **drawing** stay in memory (`KesarGroundLayer.cs:2`). Their **collision** comes with the tiles. The
  streamer holds a walking player whose tile is missing but not a driver (`WorldStreamer.cs:235-237`).
- How long a Kesar tile takes to arrive is not reported for a moving car. `LastLoadSeconds` exists
  (`WorldStreamer.cs:96`); the FP1 plan's stall targets are 50/33/33 ms (FP1_PLAN.md:129). **Not measured at driving speed.**

**Proposed rules for the vehicle work:**
1. **Drive collision never streams.** Put one MeshCollider per tile of the street and land surface in the main scene,
   as the drawing already is, or keep a coarse always-loaded collider. Buildings stay streamed. Until a tile's
   buildings are in, a car must not reach that tile. If it would, the car is slowed to a stop at the tile edge (a
   "held" car), never let through the buildings.
2. **True-coordinate state.** Routes, lane points, stop points, parked-car placements, the crime position and police
   targets are stored as true coordinates (doubles or true `Vector3`) and converted when used, or shifted on `Shifted`.
3. **Bodies on a shift.** For every active vehicle Rigidbody: move `rb.position` with the transform, keep
   `linearVelocity` and `angularVelocity`, and reset interpolation (teleport, then re-enable). Clear or offset skid
   trails. Offset world-space particle systems (`ParticleSystem.GetParticles`/`SetParticles`), or switch car
   effects to local space where that looks right. Kinematic traffic only needs its route state shifted.
4. **Test that proves it:** drive the stage 1 car at 25-30 m/s through a forced shift and across all four internal tile
   seams in both directions. Pass when: no change in speed over 0.5 m/s, no yaw jump over 1 degree, wheels grounded
   throughout, no fall, `KesarWorld.Rescues == 0`, skid marks continuous, and a save/continue round trip afterwards is
   exact. Same for 10 traffic cars through a shift: none leaves its lane by more than 0.3 m.
5. **Streaming at speed:** a headless walk is not enough; the CPU-only Studio can time tile arrivals only. Measure the
   worst time from a tile being asked for to its activation while driving at top speed, against the time the car
   needs to reach it. Pass when the margin is at least 2x on Low.

## 5. One shared impact architecture

**Today there are four paths:**
- guns: `FPSImpactManager.HandleImpact` → `Hitbox.Receive` / `Health.ApplyDamage`;
- melee: `MeleeStrike` → `EnemyAI` only;
- vehicles: `VehicleStrike` overlap → `Health` plus type checks for `Civilian` and `EnemyAI`;
- props: `WorldHit` → `IWorldHit` or a rigidbody push.

`KesarPeopleContact` bumps are a fifth path that is deliberately harmless.

**Proposed:** one event and four separate stages. Each stage is owned by one system, so a rule has one owner (CLAUDE.md
foundation 3).

```
ImpactEvent { kind: Bullet | Melee | Kick | Vehicle | Blast | Prop | Bump;
              instigator (player/NPC/vehicle/world), weapon or vehicle id,
              point, normal, direction, impulse N s, damage, BodyPart, heavy, speed }
   |
   1. Physics reaction   -> IWorldHit (props, doors, glass, cars: CarDents, CarGlass, CarWreck), rigidbody impulse,
                            ragdoll impulse.       Owner: WorldHit (exists).
   2. Health             -> Hitbox -> Health.ApplyDamage(DamageInfo), limb caps, defeat.
                            Owner: Health/Hitbox (exist).  Bump never reaches here (NPC-008).
   3. Emotion and law    -> NoiseSystem.Emit (exists) + one CrimeEvent to the single crime owner (new); fear in the
                            NPC's own brain (KesarPeople Frighten, exists).   Owner: crime system (Proposed).
   4. Animation          -> IBodyReaction on the body's owner: stagger, knock-down, ragdoll, get up, death.
                            EnemyAI, Civilian and the Kesar walker each implement it.  Owner: each body system.
   5. Presentation       -> pooled FX and sound (FPSImpactManager, exists), camera shake (PlayerMotor.AddShake).
```

`VehicleStrike` and `MeleeStrike` stop calling `Civilian` and `EnemyAI` by type (`VehicleStrike.cs:129-130`,
`MeleeStrike.cs:666`) and raise the event instead. Nothing is rewritten that already works in the desert: the desert
types implement `IBodyReaction` by forwarding to their existing methods. The router allocates nothing per hit, and
effects stay pooled.

## 6. Staged plan

**Estimates:**
- *Coding hours* are a session's hours to write the code and its tests.
- *Studio hours* are the free Lightning Studio's wall time for import, scene rebuild, checks and one Linux build. They
  assume a warm Library; a cold rebuild costs 14.8 min of import plus 40 min of shaders (CLAUDE.md).
- *Laptop* items (fps, pictures, driving feel) are his to schedule (memory: ask before local runs).
- Art hours are separate.

### Stage 0. Foundations (before any car moves in Kesar)

- Ship the lane graph as a TextAsset from the G3a builder. It is generated, so edit the generator.
- Add a Kesar vehicle layer and a walker layer in `EnsureProjectTagsAndLayers()`, and extend `PeopleDoNotCollide` to the
  walker layer.
- Add always-loaded drive collision (section 4.1).
- Read the driving side from WORLD-008 in all eight places (section 3.2).
- Make vehicle use a `KesarInteract` candidate.

**Accept when:**
- 78 of 78 lanes load at run time with the left-hand flag;
- E at a door beside a car does exactly one thing;
- the desert car test still passes, with right-hand traffic unchanged;
- VerifyStatics passes.

**Estimate:** coding 14-20 h. Studio 3-4 h. **Depends on:** PROTOTYPE-006 revised (section 9).

### Stage 1. One reliable drivable car

Import one car (Mira proposed, section 8; the Saloon if Mira is not approved) as a Kesar prefab:
- axis conversion, LODGroup, wheel and steer pivots;
- right-hand seat and exit;
- `CarLook` mapping, `CarGlass` panes.

One placed car at home. `KesarSave` stores "in car" and the car's placement by stable id (WORLD-007). The Kesar HUD
shows speed and the exit prompt.

**Accept when:**
- 20 get-ins and get-outs on each side work, with 0 spawns into walls;
- a 2 km loop over all car-class streets has no fall and 0 rescues;
- the origin shift and seam test of section 4.4 passes;
- quit while seated, then continue, puts the car and the player back exactly;
- touchpad-only driving works (the gun cruise is unchanged);
- he drives it on the laptop and judges the feel.

**Estimate:** coding 22-32 h. Studio 4-6 h. Laptop session 1 h (his). **Depends on:** stage 0.

### Stage 2. Parked cars

- Kerbside parking placements from the G3a segments (shoulder or footway data). No layout change. New placements are a
  proposal for him, since the M4 map is frozen.
- Copies per type, state per placement id (WORLD-001..007): position if moved, damage, glass.
- Low-detail LOD for distant cars, with a cap per tile.

**Accept when:**
- no parked car blocks a lane, a zebra or an entrance, checked by data (`door_clear_m`, crossings);
- a moved car stays moved across quit, continue and a tile unload/reload;
- triangles per tile stay inside the ASSET_OPTIMIZATION budget, measured by the asset audit.

**Estimate:** coding 12-18 h. Studio 3-4 h. **Depends on:** stage 1.

### Stage 3. Traffic on the G3a graph

- **Routes:** chain lanes through connectors, staying in the car-access lanes (64 lanes).
- **Junctions:** give-way by street class. The 19 signal crossings have no signal objects yet, so each could be "give
  way to pedestrians at the zebra" or get new signals; that is his decision.
- **Queuing:** the existing forward sweep. Overtaking goes to the right in left-hand traffic.
- **Pedestrian avoidance:** stop for walkers on a zebra; walkers already cross only at zebras (`KesarPeople.cs:7`).
- **Drivers:** `KesarCitizen` bodies seated in the drive pose.
- **Spawning:** pooled cars, spawned out of view (PROTOTYPE-002, section 7), with a budget per tier.
- **Panic:** drivers flee gunfire, as now.

**Accept when:**
- a 30-minute Studio soak has 0 cars stuck over 60 s, 0 cars off their lane by more than 0.5 m, 0 car-walker overlaps
  on zebras, and 0 cars appearing inside the view frustum with a clear line (logged per spawn);
- no deadlock at any of the 16 junctions, using the proof per junction from G3A-05;
- queues form and clear behind a stopped car;
- the CPU cost per car is measured on the Studio and recorded against the people's 0.83-0.92 ms (JOBS_REPORT.md:99-102);
- he judges density on the laptop.

**Estimate:** coding 35-50 h. Studio 6-10 h. **Depends on:** stage 0; it benefits from stage 1's model.

### Stage 4. Theft

- Steal a parked car (stage 2) or a traffic car (stage 3) through `KesarInteract`.
- A traffic driver gets out on the kerb side and becomes a fleeing walker; `KesarPeople` adopts the body.
- Locked or owned cars wait for the ownership rule.
- A theft raises one `CrimeEvent`. Stars only from stage 7.

**Accept when:**
- 50 thefts (half parked, half traffic) cause 0 doubled cars, 0 drivers left in the seat and 0 walker pops in view;
- a stolen car persists in the save by id;
- an empty traffic car left in the road is driven round by the others.

**Estimate:** coding 10-15 h. Studio 2-3 h. **Depends on:** stages 2 and 3, and the ownership/theft rule (new).

### Stage 5. Combat

- **Player:** `Health`; the weapon rig from `BuildPlayer` in the Kesar builder; `PlayerNoise`.
- **Defeat and respawn:** clinic wake-up per DECISIONS 2026-12-06. No Wallet: credits only through the owner named by
  the revised ECON-004.
- **Walkers:** `Health` proxies with the 16 wound regions switched on (needs his reversal of the 2026-12-18 decision),
  hit reactions and ragdoll.
- **Melee on walkers:** `MeleeStrike` through the shared impact path.
- **Vehicles:** `VehicleStrike` on walkers.
- **Persistence:** NPC-006 means hurt walkers persist, so a demo cap is needed.
- **Sounds:** guns, impacts, blows.

**Accept when:**
- the existing desert checks still pass: VerifyCombat, VerifyWounds, VerifyGrapple, VerifyImpacts, the car test;
- Kesar checks: a shot walker reacts and falls in 100 of 100 trials;
- bumps still never hurt (NPC-008 test stays green);
- defeat then respawn loses only what the rule says, and the credits checksum is unchanged otherwise;
- 20 walkers fleeing at once stay on the walk graph;
- persistent NPCs stay within the demo cap and survive save/continue.

**Estimate:** coding 45-70 h. Studio 8-12 h. Art: ragdoll set-up for 4 citizen bodies, 4-8 h. **Depends on:** stage 0.
It can run in parallel with stages 1-4 if file ownership is split (section 10).

### Stage 6. Police patrols

- **Body:** a police officer made from the approved citizen bodies with a uniform in Crime-Data Station colours (art).
  None exists: `CharacterApproval/KesarCitizens_v1/README.md` has no police outfit.
- **Brain:** a police brain built on EnemyAI's movement, cover and sight. It escalates: watch, warn, chase on foot,
  arrest or fight by stars. It never flees (FEAR-003).
- **Foot patrols:** on the walk graph (POLICE-001: streets, markets, roads).
- **Patrol cars:** police cars on traffic routes (section 8).
- **Spawning:** out of view (section 7).

**Accept when:**
- at 0 stars, his walk from home to the bazaar meets at least one patrol (a placement-tuned number);
- no officer or police car appears in view in a 30-minute soak;
- officers never fire at 0-1 stars;
- the CPU cost per officer is measured.

**Estimate:** coding 40-60 h. Studio 6-10 h. Art: officer outfit 8-14 h, police car livery and light bar 6-10 h.
**Depends on:** stages 3 and 5.

### Stage 7. Wanted 0-5 stars

- The arcade crime model (section 9 options).
- `WantedLevel` as the single owner, cited by rule ID.
- A pixel-UI star row.
- **Response by stars:** 1 = foot officers investigate; 2 = patrol cars converge; 3 = pursuit of a vehicle (new: police
  re-route to the player's lane, ram or box in); 4 = more units and roadblocks at junction mouths (data from G3a
  nodes); 5 = maximum units. These numbers are proposals.
- Escape by leaving sight for the cool-down.
- Arrest or "busted": a new rule, or deferred.

**Accept when:**
- each crime type gives the stars the approved rule says, in a table test;
- an unwitnessed crime gives what the chosen option says;
- stars cool down only out of sight;
- a pursuit at 3 stars keeps up with the player's car on 3 test routes without leaving the road;
- stars survive quit and continue (or are deliberately cleared, by his choice);
- 5-star unit counts stay inside the budget per tier.

**Estimate:** coding 25-40 h. Studio 4-6 h. **Depends on:** stages 4, 5 and 6, and the crime rule decision.

**Totals:**
- coding about 200-305 h, Studio about 36-55 h, art about 24-42 h, plus his laptop sessions;
- the critical path is 0 → 1 → 3 → 6 → 7;
- stage 5 is the main parallel branch.

## 7. Police and traffic spawning out of view (PROTOTYPE-002) and within budget

**Today:**
- Traffic spawns out of view by frustum only (`TrafficDirector.cs:119-124,138`).
- A police car is refused only when it is in view **and within 60 m** (`TrafficDirector.cs:199`). Between 60 m and the
  haze edge a police car can appear on screen. That breaks PROTOTYPE-002 r3.
- At level start traffic spawns anywhere (`:61`). That is covered by "the cover of an arrival or reload".
- Despawn needs out-of-view (`:110`, `PoliceDirector.cs:84,94`). Police cars are destroyed, not pooled (`:94`).

**Proposed:**
- Reuse `KesarPeople`'s test: frustum planes plus a clear line from the eye (`KesarPeople.cs:196-204,453,461`), plus the
  haze edge. A spawn point is allowed when:
  - it is outside the frustum (with margin);
  - or it is hidden behind a building by a line test;
  - or it lies beyond `EffectiveRadius - 10 m` (fading in at the haze, the rule's own case).
- A police car then drives in along its route.
- **Officers on foot** appear only by:
  - stepping out of an arriving police car (arrival cover);
  - a walk-graph place out of view, using the same `KesarPeople` placement;
  - a station door the player is not watching. This needs the station in the nine tiles; today it is in the
    inspection set only.

**Budgets:**
- Today:
  - traffic `maxCars` 15 on High, 60% on Medium, 35% on Low: 15, 9 and 5 (`TrafficDirector.cs:24,54-60`);
  - police: 1, 2 or 3 cars by stars, 2 officers each (`PoliceDirector.cs:62`, `:22`).
- Proposed:
  - police cars count inside the traffic budget, and officers inside a cap of their own per tier, for example
    Low 2 / Medium 4 / High 6;
  - sight rays are rationed and staggered, as the enemies' are (0.1 s, CLAUDE.md).
- The CPU cost of a car and an officer in Kesar is **not measured**. People already cost 0.83-0.92 ms for 24 and are a
  known problem (JOBS_REPORT.md). Set budgets only after the stage 3 and stage 6 measurements.

## 8. The police vehicle variant

**Recommendation: Mira**, the family saloon, for the patrol car. Rivan, the lower sport saloon, could later become an
interceptor.

Why Mira:
- it is right-hand drive with interaction empties already in the model (Driver, Seat_Eye, Entry, Exit, Grip, Brake,
  CentreOfMass);
- its doors, bonnet and boot are separate;
- it has 4 LODs, the lowest 1,178 triangles for distant traffic;
- it has glass, damage and audio studies (`VehicleApproval/KesarVehicles_v1/README.md`);
- a saloon matches what the current code already asks for: `"Traffic_Saloon"`, "a police car is a saloon, not a taxi or
  a minibus" (`TrafficDirector.cs:202-204`).

**What it needs:**
1. His approval of Mira itself. None is recorded. The folder is another session's untracked review copy and is not
   changed by this audit.
2. A Unity import:
   - axis change (Blender -Y nose, driver -X, to Unity +Z nose, driver +X);
   - LODGroup, readable meshes for `CarDents`;
   - glass set transparent and two-sided;
   - door names and hinges mapped into `CarLook`;
   - the 40 near-LOD mesh/material pieces kept only on nearby interactive cars (README "Measured cost").
3. Livery from the Crime-Data Station identity: police indigo and warm white, a saffron band, the stepped-arch ring and
   sound-wave emblem, "KESAR POLICE". Use the Paint slot plus an atlas region carried down every LOD.
4. A modelled light bar instead of the primitive cubes (`PoliceDirector.cs:229-255`). The lamp colours are his choice:
   red and blue read as police everywhere, indigo and saffron match the identity.
5. An original siren (the generated one exists, `PoliceDirector.cs:296`) and a police plate.
6. A budget check: LOD0 is 32,060 triangles. Count police cars inside the near-car cap.

**Naming:** "Mira" is also a world place (Gulf of Mira, Mira Port, Mira Airport: GAME_VISION.md:35,45,47). He may want
to rename the car.

## 9. A simplified arcade crime model, and where it meets the rules

**Proposed demo model** (data, not code numbers):
- **Crimes:** firing a gun in public, assault, a vehicle hitting a person above a speed, killing a civilian, stealing an
  occupied car, stealing a parked car, assaulting or killing an officer.
- **Detection:** a crime is "known" when a police officer sees it, or a living civilian sees it within a witness range.
- **Stars:** known crimes add stars by a table, 0-5. Gunfire heard sends police to the place without stars.
- **Cool-down:** stars fall to 0 after a time out of all police sight (the existing `25 + 10*stars` s, `WantedLevel.cs:35`).
- **Not in the demo:** records, the station, prison.

**Where it conflicts (options, not decisions):**

| Rule | What it says | Conflict | Options |
|---|---|---|---|
| LAW-001 r3 | Witnesses within 10 m, centred on the attacker | Arcade sight-based witnesses see much further; the present code has no witnesses at all (`DrivableCar.cs:172`, `Civilian.cs:103,306`, `VehicleDriver.cs:263`) | (a) keep 10 m and add police sight (strict, a quiet game); (b) a demo rule with its own range (for example the walkers' `fear_sight_m`), LAW-001 kept for later; (c) 10 m for civilians, sight range for police |
| LAW-002 r1 | Living civilians and police in the radius; walls and sight later | Arcade needs line of sight now | (a) radius only, through walls (simple, odd); (b) radius plus line of sight as a demo addition |
| LAW-003 r2 | The wireless device reports at once to the nearest station, with name and location | Instant stars agree in spirit, but no record or station exists in the nine tiles | (a) treat stars as the report and defer records; (b) build a minimal record entry with stars |
| LAW-008 r1 | An unwitnessed killing gives no record and no public kill | Today's code reports every crime | (a) follow it: unwitnessed means no stars; (b) a demo exception |
| LAW-009 r3 | A heard killing reports name and location | It conflicts with DECISIONS 2026-12-10 ("sound ... gives a location, never an identity") unless the hearer is a witness | (a) heard gives location only (police investigate, no stars); (b) heard gives stars |
| POLICE-002 r1 | An officer who sees a crime alerts the force at once | None; arcade agrees | Keep |
| POLICE-003 r2 | Pursue, apprehend, take into custody, growing out of the 2026-11-11 stars | Custody and prison (POLICE-005) are later | (a) "busted" = fine and respawn at the station; (b) no arrest in the demo, only escape or defeat |
| NPC-008 r2 | Bumps, shoves and falls are no injury or crime and bring no police | A car hitting a walker, and any civilian damage, need it revised; on-foot bumps must stay harmless | (a) revise it: on-foot contact stays harmless, vehicle strikes and weapons count; (b) the demo has no civilian injury (police only fight the player) |
| NPC-006 r4 | A crime or injury makes the NPC persistent | Combat makes many persistent NPCs | (a) a demo cap and a fade rule; (b) demo NPCs stay ambient, as an exception |
| PROTOTYPE-006 r2 | No combat, vehicles or police in the first public demo | Blocks everything here | Revise it to the new demo list, or retire it and write a new demo rule after the roadmap |
| PROTOTYPE-002 r3 | Nobody appears or disappears in view | Police spawn at 60-400 m in view today (`TrafficDirector.cs:199`) | Fix to the rule (section 7); no option needed |
| FEAR-003 r3 | Police never flee | Already respected (`TrafficCar.cs:346`) | Keep |
| WORLD-008 r4 | Left-hand traffic | All behaviour code is right-hand | Fix to the rule; no option needed |

## 10. Parallel work and ownership

These stages touch the shared Kesar main scene builder (`FPSKitKesarMain.cs`), `KesarPeople` and `KesarInteract`.
- At most **two** agents: one for vehicles, traffic and police cars (stages 0-4, 6-cars), one for combat and bodies
  (stage 5, 6-officers).
- They must have agreed file ownership. One Studio job at a time. Only one of them regenerates the Kesar scene, in turn.
- The art (police outfit, police livery) is a third, separate track in Blender only.
- Stage 7 joins both tracks, so it goes to whichever agent finishes first.

## Decisions for Ishaan

1. Revise or retire **PROTOTYPE-006** so vehicles, combat and police can be built at all (blocking).
2. **NPC-008:** may walkers be hurt now (by guns, punches, cars), with bumps staying harmless? This reverses your
   2026-12-18 "nobody can be hurt" (`KesarCitizen.cs:8`).
3. **Crime model:** choose among the options for LAW-001, LAW-002, LAW-003, LAW-008 and LAW-009 (section 9). It could be
   a separate demo rule, or the LAW rules simplified.
4. **Arrest:** "busted" with a fine and a respawn, or no arrest in the demo (POLICE-003).
5. **Defeat:** clinic wake-up as decided on 2026-12-06. What it costs in demo credits (the ECON-004 revision).
6. **Police car:** approve Mira (or another body) as the base. Choose the light colours (red and blue, or indigo and
   saffron). Rename it away from "Mira"?
7. **Police officer look:** approve an officer outfit made from the citizen bodies (new art).
8. **Junction control:** add traffic signals to the 19 signal crossings as objects, or use give-way only?
9. **Parked cars:** may kerbside parking placements be added to the frozen M4/G3b layout (new placements, no layout
   change)?
10. **Should stars save** across quit and continue, or clear on reopening?
11. **NPC-006:** a cap for persistent hurt NPCs in the demo.
12. **The Crime-Data Station:** place it in the nine tiles for station-door police arrivals, or keep it in the
    inspection set?

## Risks

- **Falling through the world in a car.** Street collision streams with the tiles and a driver is not held
  (`KesarGroundLayer.cs:2`, `WorldStreamer.cs:235`). This must be fixed in stage 0, before any car drives.
- **The flip bug comes back.** Kesar walkers are kinematic solids on no ignored layer, so a driven car meeting one can
  be thrown over (VEHICLES_AND_GLASS.md, `DrivableCar.cs:408-415`).
- **Origin shift glitches** for moving rigidbodies, skid trails and world-space particles. Rare in Kesar's 768 m, but a
  forced test is mandatory.
- **CPU budget.** People are already a known problem at 0.83-0.92 ms for 24. Traffic, police brains (EnemyAI is 1,959
  lines) and ragdolls add unmeasured cost on an integrated GPU laptop at 30 fps. Measure before setting counts.
- **Flaky vehicle test.** `FPSKitCarsTest` is not seeded and failed one different check once in three runs (memory). A
  Kesar vehicle test must be seeded from the start.
- **Two input systems for E.** If `DrivableCar` keeps its own E, the one-press-one-action guarantee of the jobs build
  breaks.
- **Rule drift.** The present wanted code reports crimes with no witness, which contradicts LAW-001 and LAW-008.
  Reusing it as it is would build a rule violation into the demo.
- **Assets not approved.** Mira, Rivan and their audio are untracked review copies of another session. Building on them
  before approval risks rework. Their import licence position is "project rights and existing licence terms" (the
  README's source audit).
- **Persistence growth.** NPC-006 makes every hurt NPC persistent. Without a demo cap the Save v2 file and its write time
  (now at most 0.38 ms on the main thread) can grow.
- **Scope.** About 200-305 coding hours across 8 stages, before polish. The critical path 0 → 1 → 3 → 6 → 7 cannot be
  shortened by more agents, because they share one scene builder and one Studio.
