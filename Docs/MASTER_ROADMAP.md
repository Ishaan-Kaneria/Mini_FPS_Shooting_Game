# Master roadmap: the single development tracker (audit draft, 2026-12-25)

**Status of this file: APPROVED by Ishaan 2026-12-25 as the single authoritative development tracker.** `STATUS.md` is a short
pointer to it; `ROADMAP.md`, `ROADMAP_V2.md`, the milestone reports and the lane dashboards are references. No other roadmap or
numbering system is introduced. It is updated at the end of every working session (section 7).

**Working rules (his, 2026-12-25):**
- One main feature is actively implemented at a time; background research is allowed. No new features outside the active milestone.
- All development and testing happens locally on his laptop with the thermal safeguards, one heavy job at a time. **No Studio.**
- The fast local compile and preview route is used for suitable gameplay changes; permanent Unity integration stays mandatory.
- Every feature has explicit acceptance criteria (the **Accept** line: "agreed" means set by him or an approved rule, "proposed"
  means it still needs his OK).
- Nothing is deleted. No completion percentages. No money spent.

**What was read:**
- `STATUS.md`, `ROADMAP.md`, `direction/ROADMAP_V2.md`, `DECISIONS.md`;
- the milestone reports (G1-G4, D pilot, FP1, FP1.4/1.4b/1.5, jobs, M0, M1 dev candidate) and `direction/PARALLEL_LANES.md`;
- every lane's `PROGRESS.md` and lane I's `qa/DASHBOARD.md`;
- the rule catalogue (`rules/RULES_INDEX.md`);
- all 21 local branches and 10 worktrees (commits, merge state, uncommitted files);
- `Build/Kesar/` builds and `Tools/LocalPlay/`.

**Limits of the audit:**
- The old arena game's results are taken from `STATUS.md` and its checks, not rerun.
- Codex's `Tools/LocalPlay` preview was read from its scripts and README, not played.
- No game, Unity or Blender was started.

## 1. How status is written

One status per feature: the **highest level it has actually reached**, with evidence. These are his six words; nothing else is used.

| Level | Means |
|---|---|
| **Written** | the code or data exists in a branch |
| **Compiled** | it compiles as part of the project (local quick compile or a Unity compile) |
| **Tested** | an automated check of it has passed (headless Unity on the Studio, or a laptop standalone test). Standalone tests never prove physics, rendering, scene integration, NavMesh or performance |
| **Playable** | it is in a build he can run, on the shared branch |
| **Integrated** | it is in the permanent Kesar world (the shared branch and the permanent scene), not a side scene or prototype |
| **Approved** | he has played or reviewed it and said so (a `DECISIONS.md` line or his message) |

**Complete** means all of: its acceptance criteria are met, it is Integrated, it is Tested, and it is Approved.
"Accepted as the current prototype with known problems" is recorded as Approved (with known problems), not Complete.

**Milestone IDs are kept as references only.** Two series share the names M0-M8:
- **old** = `ROADMAP.md` (2026-12-06, superseded), written here as *old-M1* and so on;
- **v2** = `ROADMAP_V2.md` (2026-12-23, current), written as *M1*.

G1-G4, FP1.x, PT-x and the lane letters keep their own names.

## 2. Problems found across the project

1. **Two milestone series with the same names.**
   - Old-M0..M8 (streaming, Save v2, clock, world map, Android) and v2 M0..M9 (sound, action, look, crowds...) both use "M1",
     "M4" and so on with different meanings.
   - Memory notes and `STATUS.md` mix them (for example, "M4 approved and frozen" is the *old* world-map M4).
2. **`STATUS.md` is out of date and over its own length limit.** It has 201 lines against "about 60", and its "Current milestone" and
   "Next step" sections describe 2026-12-15 (FP1).
3. **The rule catalogue's build and test fields are not maintained.**
   - 123 rules: 120 approved, 3 proposed.
   - 0 marked built and 4 partial, yet NPC-010, WORLD-010, TIME-001/004, ITEM-005, NPC-011..013 and others are in code and in checks.
   - The catalogue cannot be used as a progress tracker until the keeper updates those fields.
4. **88 commits on the shared branch are not pushed.** `origin/claude/gifted-lamport-ho6dv7` was last pushed on 2026-12-23. The
   laptop is the only copy of PT-1a's work, the crash fix, the UI audit and the lane merges.
5. **Eight lane branches are written but not merged** into the shared branch:
   - lanes B (C3k, C3l), C (C1, C2 work in progress, streetlights), D, E1, E2, F, G and H;
   - 1-4 commits each, all 46-51 commits behind;
   - none Studio-tested, none playable.
6. **Duplicate or competing implementations:**

| What | Copies |
|---|---|
| Car locator and jump | lane A's `KesarCarLocator` (395c24dd, F5/F6, not built yet) **and** Codex's `Tools/LocalPlay` (F5/F6, built into `Linux-LocalPlay`, untracked) |
| Civilian traffic | lane F's `KesarTraffic*` (branch, not wired) **and** Codex's `Tools/LocalPlay/Traffic.cs` (up to 4 background cars, untracked); the old desert's `TrafficCar`/`TrafficDirector` also exist |
| Basketball | ROADMAP_V2 M8 (planned) **and** Codex's LocalPlay free-throw (F7, untracked) |
| Zombie survival | ROADMAP_V2 M8 "2D zombie game" (optional) **and** Codex's 3D "Last Signal" (F8, untracked) |
| Citizen health and injury | lane G's `KesarHit*`/`KesarCombat*` (branch) **and** lane A's PT-1b plan (proposal only). They must become one: lane G owns it (his ruling 2026-12-25) |
| Money | the main game's `Wallet` (coins), `KesarCredits` (demo credits, ECON-004) and lane E2's `KesarMoney*` (branch). Kept apart on purpose until M5; not a bug |
| Dashboard and UI | Kirana prototype's `KesarUI`/`KesarDashboard`/`KesarSprites` (approved look, side scene) and the planned M2 UI (U1-U7). The plan reuses them; no second copy exists yet |

7. **Codex's `Tools/LocalPlay` is untracked**, and it builds by recompiling the gameplay code into a copy of a player. It can't be
   reproduced from git, and its features aren't in any roadmap. It is also the only working laptop route that needs no Unity.
8. **Abandoned or stalled work:**
   - `wip/lighting-layers-2-3` (set aside 2026-11-08);
   - the inspection walkthrough v5f (uncommitted since 2026-12-10, waiting for his run);
   - `backup/pre-push-20261003`, `push-prep`, `docs/claude-md`, `worktree-agent-*` (old helper branches);
   - groups A-E of the 144 pre-existing uncommitted files (`STATUS.md`);
   - the Android APKs (built, never run on a phone; phone testing dropped 2026-12-15);
   - old-M1.25 asset pilot (waiting for his go-ahead since 2026-12-07).
9. **Conflicting instructions now in force:**
   - His 2026-12-25 instruction "all development and testing locally on my laptop, no Studio" contradicts `CLAUDE.md` (heavy Unity
     work on the Studio), `ROADMAP_V2.md` section 9, and the laptop limits (a full local editor compile reached 100 °C on 2026-12-25).
   - `CLAUDE.md` is the keeper's to change. Until it is changed, every local Unity run needs his window and the heat guard.

10. **Architecture debt register (2026-12-26, his cleanup order step 5).** Every remaining duplicate and dependency, with
    who owns the state, what replaces the extra copy and when the extra copy may be removed. Nothing is deleted before its replacement
    is verified (his rule). Done this round: stable ids and lifetimes, the vehicle record, test hooks out of production (050e11b6);
    one damage decision (`integrate/g-combat` c96765c1, not merged).

| Debt | Owner of the state | Replacement | Remove the extra at |
|---|---|---|---|
| Civilian traffic: lane F `KesarTraffic*` (branch), Codex `Tools/LocalPlay/Traffic.cs` (untracked), desert `TrafficCar`/`TrafficDirector`, lane A's `KesarCarBrain` test drivers | none yet (his ruling: chosen when M4 starts) | the M4 base he picks; the others' useful features listed before removal | M4 start (choice), M4 acceptance (removal). Desert `TrafficCar` stays for the arenas |
| Car locator and jump: `KesarCarLocator` (F5/F6, on the branch) and LocalPlay F5/F6 | `KesarCarLocator` (reads `KesarVehicle.Starter`) | `KesarCarLocator` | when LocalPlay is retired or folded into git (housekeeping, his approval) |
| Minigames: LocalPlay free-throw (F7) and "Last Signal" (F8), untracked | none in the game | M8 activities, starting from these prototypes (his ruling) | M8 acceptance |
| Dashboard: `KesarDashboard`/`KesarUI` depend on `KiranaProtoGame` (the shop prototype scene) | `KiranaProtoGame` (shop prototype) | a Kesar-side owner of the dashboard state, reusing the approved look | M2 UI (U1-U7) |
| Direct key reads outside `GameInput`: `KesarDashboard` (1), `KiranaProtoController` (2), `KiranaProtoUI` (1), `PatelShopWalk` (1, another session's) | `GameInput`/`ControlSettings` | the same reads through `GameInput` actions | M2 UI; `PatelShopWalk` by its own session |
| NPC memory (NPC-007): no store yet; recycled walkers now get a new lifetime and clean state (`KesarEntity.Renew`) | `KesarPeople` (pool) | an id-keyed memory only for people who must be remembered (`KesarEntity` ids) | built in M3 with NPC-007; nothing to remove |
| Health and damage: lane G's router and the desert `Health`. One gate now (`IDamageGate`), `Health` still the only owner of points | `Health` (points), `KesarCombatRules` (the decision) | nothing removed; the gate is null in the arenas | PT-1b merge of `integrate/g-combat` |
| Car damage to people: `VehicleStrike` (arenas) and lane G's vehicle adapter | `VehicleStrike` finds people; lane G decides in Kesar | `VehicleStrike.LegacyDamage` off in Kesar (prefabs and runtime) | stays: the arenas need it |
| Test code in the player build: `KesarSaveStage` (now attached only through `KesarTestHooks`, `-kesarSaveTest`) | `KesarTestHooks` | an editor- or define-only test assembly | M9 release (strip from release builds) |
| `DrivableCar` depends on legacy desert parts (`VehicleStrike`, `CarWreck`, `GlassBreak`, police/wanted hooks) | `DrivableCar` | Kesar-side equivalents only where Kesar needs different behaviour | per feature: M6 police, M4 traffic; none before |
| Starter car found by name (`KesarVehicle.IsBuiltStarter` reads "VEH-STARTER"); its record is saved since ITEM-006 (2026-12-27), the body is still found by name | `KesarVehicle` record | the saved vehicle record (ITEM-006 rev 4) | when the vehicles section of Save v2 is approved and built |
| Three save owners: `KesarSave` (Kesar), `WorldSave` (old world), `SaveV2` (shards) | `KesarSave` for Kesar (his rule) | nothing new; `KesarSave` writes Kesar's sections | old world saves stay for the arenas; reviewed at M9 |
| Money: `Wallet`, `KesarCredits`, lane E2 `KesarMoney*` | kept apart on purpose until M5 | lane E2's ledger | M5 |

## 3. The features

Each entry: **status** (evidence), what works, what is missing, bugs, tests, approval, dependencies, remaining work, files and latest
commit. Hours are estimates (ROADMAP_V2 section 8 unless said), never measurements. "Shared" means the branch
`claude/gifted-lamport-ho6dv7`.

### 3.1 World generation and terrain (old-M4, G1-G4)

**World map plan (old-M4).** Data layers, the Kesar master plan, 1,454 frozen ids.
- **Accept:** agreed: layers, plan, browser map and frozen ids checked (M4 checks).
- **Status:** Approved and frozen 2026-12-13 (tag `m4-approved`, 7cc1c6cf).
- **Works:** the layers, the plan and the browser map.
- **Missing:** nothing for Kesar.
- **Bugs:** none known. **Tests:** M4 checks passed.
- **Dependencies:** none. **Remaining:** none. **Files:** `WorldPlan/`.

**Generation framework (G1).** Grid, seeds, scheduler, validate-then-publish.
- **Accept:** agreed: G1.0-G1.4 checks pass on generated tiles (graphics part waived by his option 2).
- **Status:** Approved as functionally complete (his option 2, 2026-12-13).
- **Works:** seeds match Python, 25 tiles, crash recovery.
- **Missing:** graphical and streaming performance were never verified (the walk was CPU-only).
- **Tests:** tests 1-10 passed on the Studio. **Files:** `FPSKitWorldGen.cs`, a62da81a.

**Terrain, river and ghats (G2).**
- **Accept:** agreed: G2 checks (seams, slope, ids, recovery); graphical benchmark still owed.
- **Status:** CPU side Approved 2026-12-13. Mesh chunks (B) were chosen for development on 2026-12-14; final after an Android test
  that was dropped.
- **Works:** 26/26 checks; seams 0 mm; slope at most 22.9 degrees.
- **Missing:** a graphical benchmark on the permanent scene.
- **Tests:** passed on the Studio; laptop A/B benchmark 60 fps (2026-12-14). **Files:** `FPSKitWorldGenG2.cs`.

**Streets, footways, crossings and lane graph (G3a).**
- **Accept:** agreed: G3a checks, plus the 4 graphics checks.
- **Status:** Approved 2026-12-13 (b882cb52).
- **Works:** 36/36 checks; driving side from rule data.
- **Missing:** 4 graphics checks pending.
- **Tests:** passed on the Studio.

**Building placements (G3b).** 1,042 slots, 800 copies of 21 models, 217 placeholders.
- **Accept:** agreed: G3b checks with corrections; every slot a model or placeholder.
- **Status:** Integrated (the permanent scene); corrections approved 2026-12-14.
- **Missing:** Closed shop model (shown as "coming soon").
- **Bugs:** the roof-tank height allowance is a pending rule request.
- **Tests:** G3b 23/0.

**Vegetation, props, collision, navmesh, packaging (G4).**
- **Accept:** agreed: G4 10 checks; proposed: his look at it in a played build.
- **Status:** Tested (10/10, `G4_REPORT.md`).
- **Missing:** never played on a phone (the D pilot APK was not installed).
- **Approval:** not recorded beyond the report.

**Permanent Kesar scene (FP1.2 + FP1.3).** Nine tiles, streaming, floating origin.
- **Accept:** agreed: FP1 plan; proposed: town views within the triangle budget per tier.
- **Status:** Approved as the current prototype (FP1 handover 2026-12-16; played through FP1.4/1.5/jobs/M0).
- **Works:** walking the town, doors, streaming, origin shifts, saves.
- **Bugs:** some textures mismatch (accepted 2026-12-18); triangles 9-16 % over budget in town views (his choice pending).
- **Remaining:** that triangle budget decision. **Files:** `FPSKitKesarMain.cs` ed8a27f2, `WorldStreamer.cs` 25e1f3fc.

**Kesar expansion to 12 tiles.**
- **Accept:** not set (deferred).
- **Status:** none built; proposed (`KESAR_EXPANSION.md`).
- **Approval:** not approved; deferred after the demo (ROADMAP_V2 section 6).

### 3.2 Buildings and interiors

**22 Kesar building designs (Building 1 standard, KesarSet_v2).**
- **Accept:** agreed: Building 1 standard (skill kesar-building-standard), reviewed one by one.
- **Status:** Approved: Building 1 on 2026-12-16, the street of 22 on 2026-12-16, v2 roofs and geometry on 2026-12-18.
- **Works:** in the permanent scene, with roofs open and stairs reaching them.
- **Remaining:** the triangle budget above.
- **Files:** `BuildingApproval/KesarSet_v2/` (untracked, 1.4 GB, not git-ignored).

**Building optimisation, the D Shop-House pilot (old-M1.25 / FP1).**
- **Accept:** agreed: pilot budgets met; then his test (phone condition needs a new ruling).
- **Status:** Tested (`D_PILOT_REPORT.md`, 14 D variants at 37-39 draws).
- **Missing:** the other seven types wait for his phone test, which was dropped on 2026-12-15, so the condition needs a new ruling.

**Kesar Crime-Data Station.**
- **Accept:** agreed and met (frozen).
- **Status:** Approved and frozen (2026-12-10).
- **Missing:** the gameplay behind it (records, arrests) is deferred after the demo.

**Bungalow, family home and fit-outs.**
- **Accept:** agreed and met (frozen).
- **Status:** Approved items frozen (handoff 2026-12-10).

**Interiors as walk-through rooms (inspection walkthrough v5f).**
- **Accept:** agreed: every door, cupboard and fridge opens and is reachable by the normal aim (195 of 195).
- **Status:** Written, uncommitted since 2026-12-10, not played.
- **Bugs:** cupboards, fridges and toilets reached by the aim in only 57 of 195.
- **Approval:** his run was postponed. This is stalled work.

**Fridges and almirahs as real storage (his rule 2026-12-11).**
- **Accept:** agreed: every fridge and almirah stores per copy, saved by placement id.
- **Status:** Written in the Kirana prototype; not in Kesar.
- **Dependencies:** E1 objects and storage. **Remaining:** M5 home storage, 8-12 h.

**Streetlights (WORLD-011).**
- **Accept:** agreed: the nine decisions (WORLD-011): permanent LMP ids, colour by place, placed and lit at night; his PT-2 look.
- **Status:** Written: a generator in branch `lane/c-streetlights` (64af391d), plus a provisional ledger (B4, shared). Not tested,
  not placed.
- **Approval:** nine decisions provisionally approved 2026-12-24.
- **Remaining:** M2, 18-26 h. Room lamps and lit windows (optional) 8-14 h.

### 3.3 People (NPCs)

**Street population.**
- **Accept:** agreed: 8/16/24 by tier, bazaar minimums, out-of-view arrival and recycling, solid people (FP1.4b); KC-15 fixed before release.
- **Status:** Approved as the current prototype with known problems (FP1.4 and FP1.4b stage 1, 2026-12-21). Integrated.
- **Works:** 8/16/24 people by tier, out-of-view arrival and recycling, solid bodies, bumps and staggers (NPC-008).
- **Missing:** stage 2 and animation polish (deferred).
- **Bugs:**
  - **KC-15 narrow-lane block** (must fix before a public release);
  - KW-03 walk stops;
  - processor time with 24 people;
  - empty side streets on Low.
- **Files:** `KesarPeople.cs` f4d4435c, lane B.

**People and cars (NPC-011), C3b-C3j.**
- **Accept:** agreed: NPC-011 (give way, never walk into a moving car's path); KP and KV checks pass at all tiers.
- **Status:** Compiled on shared. C3j Tested inside lane A's car rounds; lane B's own walker check last failed (KP-08L Low, job
  20261224-100756). C3k (74ab9b63) and C3l (4b0bf38f) are Written on the branch only.
- **Approval:** NPC-011 approved as a rule; the behaviour isn't approved.

**Density by place and profiles (NPC-013, C3, C3l).**
- **Accept:** agreed: NPC-013; M3 benchmark 16-64 measured, a count adopted only by him.
- **Status:** Compiled; the default 8/16/24 is unchanged, and no experimental count is adopted.
- **Remaining:** M3 benchmark of 16-64 people and cost levels, 26-40 h.

**Pedestrian fear and reactions (FEAR-003, FEAR-007, approved 2026-12-25).**
- **Accept:** agreed: FEAR-003 and FEAR-007 (four triggers; numbers as data; varied reactions; parked cars never frighten; fear separate from reporting).
- **Status:** Written: gunfire fear in `KesarPeople` (FEAR-003); lane G's `KesarCombatFear` on its branch. The four FEAR-007
  triggers and varied reactions are not built.
- **Dependencies:** citizen health (lane G), car danger read (lane B).
- **Remaining:** part of PT-1b; 30-40 h for injury and reactions together (estimate, lane A proposal).

**Indoor citizens, homes and anchors (lane H).**
- **Accept:** agreed: LIFE-008 r3; anchors measured and passed on the geometry before use.
- **Status:** Written and compiled on `lane/h-indoor` (b471624c): 164 anchor seeds, schedules for 12 activities and 8 residents.
- **Missing:** not measured on the geometry, not wired. **Tests:** none run.
- **Dependencies:** LIFE-008 r3 recipients. **Remaining:** M7, 57-88 h.

**Characters and clothing (police officers, wardrobe data).**
- **Accept:** agreed: officer fabric folds on LOD0; shared clothing data layout.
- **Status:** Written: approval copies in `CharacterApproval/` (untracked). Officer fabric folds approved for LOD0.
- **Missing:** not in the game. **Remaining:** part of PT-1b and M6; art 26-48 h.

### 3.4 Vehicles and traffic

**Drivable starter car (ITEM-005, right-hand drive, left-hand traffic).**
- **Accept:** agreed (his 7 points, 2026-12-23/24): steering, throttle, brakes, horn work; no falling through roads; safe exits; the car visible at its bay; crash keeps the car whole; his PT-1a drive.
- **Status:** **NOT APPROVED** (his drive, 2026-12-25: floating car, driving physics, crash damage, persistence). Vehicle
  foundation plan approved 2026-12-26 with amendments. Ishaan approved the **Horizon exterior** and requested continuation
  on 2026-12-26. Proceed to **damage** with the current driving tune, then deadlock, build, persistence (ITEM-006 rev 4,
  after his review), cleanup, and only then PT-1b. **2026-12-26: he played the combined build 612988ce himself and approved the
  driving and the visual damage experience.** PT-1a is not yet complete: the outstanding automated checks (on mains power),
  vehicle persistence (ITEM-006) and the architecture cleanup remain. His approved order: architecture foundations, the ITEM-006
  Save v2 proposal (schema and migration shown to him before any save change), lane G integration on its own branch, regression
  checks, the debt list here; stop before PT-1b gameplay.
- **Appearance handoff:** use [Horizon](../Tools/SaloonV2/README.md#horizon-exterior) on the starter Saloon.
  Keep the Saloon physics and identity. The close-up model is preview-only, with permanent Unity integration,
  matching distant meshes and performance checks outstanding.
- **Done in the foundation (laptop previews; a real Unity build is still needed for permanent integration):**
  - Baseline KS-CARBASE (efdee400).
  - Shared VehicleDesign (558daecc); KS-VDESIGN passes.
  - Floating fixed (96cee268): parked cars settle on the loaded road; KS-CARGROUND passes.
  - Driving feel (b40dbebc): Saloon numbers before -> after: 0-100 15.2 -> 9.6 s; 100-0 26 -> about 38 m; turning circle
    7.6 -> 10.5 m; reverse 40 -> 25 km/h; dive 1.7 -> 3.2 deg; roll 0.4 -> 1.5-1.9 deg; the drift can be held and steered.
  - Horizon on the starter (03997a25): Codex's runtime skin copied into the game, mounted when its files are beside the player.
  - Damage step (03997a25): one damage reader (VehicleDamage) for every collision; part damage for 40 parts; no crash fire,
    explosion or blackening from ordinary collisions; struck parked cars wake. KS-IMPACT (7 kinds x 5 speeds) passes at 60, 30
    and 15 fps. Mechanical effects, crash fire and repairs are proposed rules only (`Docs/rules/REQUESTS.md`).
  - Deadlock step (612988ce): stops counted by identity; only stops for the placed people count towards six (his rule);
    outcomes reported apart (completed, safe wait, temporary blockage, still moving, deadlock, safety failure).
  - Mira deformation reference: specification only (`Docs/direction/m1/MIRA_DAMAGE_SPEC.md`).
- **Play-test build:** `Build/Kesar/Linux-pt1a-damage-612988ce/Play_Kesar.sh -kesarDevTools` (Horizon + driving tune + damage).
  The earlier `Linux-pt1a-drive-b40dbebc` is kept for comparison.
- **Final check on 612988ce** (`Build/Kesar/local-final-612988ce/out/`, partial copy kept): KS-IMPACT 7/7, KS-CRASH 7/7,
  KS-CARBASE 60 and 30, KS-CARGROUND x2, KS-PARKED x2, KS-VDESIGN pass. Deadlock: 4 runs, all legitimate safe waits for the
  placed person (2-3 placed stops), none completed. **Not yet run:** KS-CARBASE 15 fps (the three rates in one process passed the
  5-minute process limit) and the fifth deadlock run; both wait for mains power (parts `carbase15 deadlock1`).
- **Bugs and open items:**
  - Crash damage: done in the damage step above (the burn-out path no longer runs on collisions).
  - Deadlock: the approved rule is built. The 4 cm near miss was a passer-by jogging into the flank of the car passing at walking
    pace; the 0.15 m limit is unchanged, and keeping walkers clear of moving cars is lane C's (proposed only).
  - The car is saved since 2026-12-27 (ITEM-006, below).
  - Engine and tyre audio and the camera are unchanged this round.
- **Tests:** KS-CARBASE (60/30/15 fps), KS-VDESIGN, KS-CARGROUND, KS-PARKED, KS-CRASH (7/7), KS-IMPACT (7/7), KS-CAR-deadlock (5/5
  and 1/1), all passing on the ITEM-006 game code 169d34dd (2026-12-27).
- **Files:** `DrivableCar.cs`, `VehicleDesign.cs`, `KesarSaveStage.cs` (b40dbebc).

**Car streaming safety (no fall-through, predictive loading).**
- **Accept:** agreed: no fall-through, no loading-ground failures, at 15, 30 and 60 fps on every route.
- **Status:** Tested: drives at 60/30/15 fps report "tile holds 0, fell False" (rounds of 2026-12-24/25).
- **Approval:** part of PT-1a, not approved yet. **Files:** `WorldStreamer.cs` 25e1f3fc.

**AI driver (NPC-010, KesarCarBrain): gives way, waits, honks, backs off; clearance option 3.**
- **Accept:** agreed: never through people; option 3 clearance with its safeguards; no permanent deadlock; every route at 15/30/60 fps (bazaar overruns documented, still FAIL lines).
- **Status:** Compiled; Tested only partly. It is used only by the Studio checks: no AI car drives in his build.
- **Last results (job 20261225-062129):**
  - deadlock case 1 of 5;
  - two reversing safety failures (genuine);
  - bazaar overruns (an accepted PT-1a limitation).
- **Fix:** the swept reversing path (395c24dd) is Written, 33/33 standalone tests pass; not tried in Unity.
- **Files:** `KesarCarBrain.cs` 395c24dd.

**Road classes and AI speed limits (WORLD-010).**
- **Accept:** agreed: WORLD-010 limits read from data, AI only.
- **Status:** Compiled. The rule was approved 2026-12-24; it is checked only through the drive rounds.
- **Files:** `KesarRoads.cs` 90d40076.

**Crash damage (immediate fix).**
- **Accept:** agreed (2026-12-25): world-space dents, cumulative cap, passenger cell intact, real crash proven, dent near the blow only, enter/exit/camera after damage; his crash test.
- **Status:** Tested (de835cc4, Level 1 DENT-01..08, Studio crash 6/7).
- **Missing:** distance LODs are not dented.
- **Approval:** waits for his crash test.

**Advanced vehicle damage (Mira pilot).**
- **Accept:** agreed direction (2026-12-25); criteria to be written with the pilot plan, including measured cost.
- **Status:** none built. The direction and a single-car pilot were approved 2026-12-25.
- **Remaining:** 60-80 h (estimate, lane A proposal), after PT-1a and PT-1b.

**Car locator and jump (temporary).**
- **Accept:** agreed (2026-12-25): tag with metres, off-screen arrow, toggle key, safe jump without moving the car or saving.
- **Status:** Written in two places (lane A 395c24dd; Codex `Tools/LocalPlay`). The Codex one is playable in `Linux-LocalPlay`,
  which is untracked.

**Civilian traffic (v2 M4).**
- **Accept:** agreed: NPC-010..013, spawn never in view, no traffic in the bazaars; PT-4.
- **Status:** Written: lane F's data, rules and KT-01..18 on `lane/f-traffic` (485ad5a9), compiled, not run, not wired. Codex's
  LocalPlay background cars exist separately.
- **Missing:** the traffic director, driver wrapper, parked-car director and seated drivers.
- **Dependencies:** PT-1a, and lane A's interface answer.
- **Remaining:** M4, 57-83 h with theft.

**Vehicle persistence (ITEM-006).**
- **Accept:** agreed: ITEM-006 r3 (permanent instance ids in Save v2).
- **Status:** Built and checked, awaiting his play-test (approved 2026-12-27; pushed at 8b8e4542; build
  `Build/Kesar/Linux-item006-8b8e4542`). Save v2 vehicles section (manifest 2 only for saves with vehicles), ids never reused,
  identity/model/owner/condition/place apart, verified backup before migrating an older save, a damaged section taken from the save
  before or the car back at its bay with a message. Damage kept: parts, dents (each moved body vertex, 0.04 cm; the approved 32-blow
  list measured up to 20 cm off), scratches (exact), glass, lamps, tyre wear, dirt; fuel reserved.
- **Tests:** quick VEH-01..09; in game KS-VEHSAVE (47 checks: exact after three continues and an origin shift, quit stopped and
  moving, damaged files, migration from a save of the older build 612988ce, that build opening a copy of a new save and changing
  nothing) and KS-MAIN-GAME.
- **Open:** glass has no repair yet (a new game keeps broken panes); quitting while moving puts the car at its recovery bay (the
  approved rule).

**Police vehicles (Mira, Rivan).**
- **Accept:** agreed: production optimisation and originality checks before use.
- **Status:** Approval models only (`VehicleApproval/`, untracked). Mira with Livery A was chosen (conditional) on 2026-12-24.
- **Remaining:** M6.

### 3.5 Combat, injury and police

**Old arena combat (weapons, enemies, wounds, gore, melee, body, ragdolls).**
- **Accept:** agreed and met in the old game.
- **Status:** Integrated in the old arena game (verified there over 2026-10 and 11).
- **Missing:** not in Kesar.
- **Bugs:** pre-existing failures in MeleeRules, Blends and Town (`STATUS.md`, not investigated).
- **Files:** `Health.cs`, `EnemyAI.cs`, `RagdollController.cs` and others.

**Kesar combat foundations (lane G): hit event and router, rules data, reactions, player defeat and respawn.**
- **Accept:** agreed: NPC-009 and lane G's brief; KC-01..25 pass; PT-1b.
- **Status:** Written and compiled on `lane/g-combat` (ddd081eb). The 25 checks KC-01..25 are written, not run. Not wired.
- **Integration (2026-12-26):** merged with the current shared branch on `integrate/g-combat` (8aaf5562, no conflicts) and made the one
  damage decision (c96765c1): `Health` asks a gate before any change; Kesar bodies' gate decides by `KesarCombatRules` and refuses a
  repeated attack (source, attack number, target lifetime); guns number each pellet, blasts each blast, melee each blow, cars each
  contact. Off in play (`KesarCombatRules.active` false) until he approves PT-1b. Quick tests DMG-01..12 pass; in-game KS-DAMAGE
  and the regressions wait for mains power.
- **Dependencies:** PT-1b. **Remaining:** M1 action core, 30-45 h (with melee, one gun and reactions).

**Citizen injury from cars (NPC-009, NPC-014).**
- **Accept:** agreed (2026-12-25): minor impacts and recovery, directional stagger, falls and getting up, physics on big hits, injury or death by severity, configurable blood, identities kept (NPC-014), no visible replacement.
- **Status:** none built in Kesar: citizens have no Health. Approved for PT-1b on 2026-12-25.
- **Dependencies:** lane G.

**Police on foot, stars 1-2 (PT-1b); police cars and pursuit to 5 stars (M6); witnesses (LAW).**
- **Accept:** agreed: LAW and POLICE rules; PT-1b for stars 1-2, PT-6 for pursuit.
- **Status:** none built in Kesar. The old desert has a wanted level and police (2026-11-11).
- **Remaining:** PT-1b 25-40 h; M6 40-60 h.

### 3.6 Economy, storage, shops and deliveries

**Demo credits (ECON-004) and the three deliveries (LIFE-008).**
- **Accept:** agreed and met (jobs build).
- **Status:** Approved as played (jobs build 2026-12-23). Integrated.
- **Works:** 3 jobs through one E resolver, credits saved with the place.
- **Missing:** LIFE-008 r3 named recipients (approved 2026-12-24, not built).
- **Files:** `KesarJobs.cs`, `KesarCredits.cs`.

**Multi-currency money service (ECON-005..008, lane E2).**
- **Accept:** agreed: ECON-005..008; core checks pass; isolated from Wallet and credits until M5.
- **Status:** Written and compiled on `lane/e2-economy` (ed1b6b25). 65 core checks are written; none reported run.
- **Missing:** not wired; currency names are placeholders. **Remaining:** M5, 27-41 h.

**Physical objects: grab, carry, throw, put back, storage (lane E1).**
- **Accept:** agreed: his E1 validation list (KO-39..44) and the one-location table.
- **Status:** Written and compiled on `lane/e1-objects` (c3374b7e). Checks KO-01..44 are written, not run.
- **Remaining:** M5 hand, item ids and home storage, 28-44 h.

**Kirana self-checkout shop (Kirana v3).**
- **Accept:** agreed: Kirana v3 (skill kesar-shop-interactions); three checkout modes in the city.
- **Status:** Approved as the shop reference (2026-12-09), in its own prototype scene, not in Kesar. 68/68 tests.
- **Remaining:** adaptation for the permanent city (decided 2026-12-24); not estimated separately.

**Mehta Sweets end to end.**
- **Accept:** agreed: S1-S7 (ROADMAP_V2).
- **Status:** none built. **Remaining:** M5, 38-60 h.

**Parcels and deliveries with recipients.**
- **Accept:** agreed: LIFE-008 r3 (named recipient at the hand-over, never an empty doorway).
- **Status:** none built beyond the demo jobs. **Remaining:** M5, 42-68 h.

**Main game coins, store and loadout.**
- **Accept:** agreed and met in the old game.
- **Status:** Integrated in the old arena game. It stays apart from Kesar by rule.

### 3.7 UI, maps and input

**Old arena menus, dashboard, HUD, touch controls.**
- **Accept:** agreed and met in the old game.
- **Status:** Integrated and live in the old arena game (WebGL).

**Kesar pixel UI and dashboard (Kirana prototype).**
- **Accept:** agreed look (2026-12-11).
- **Status:** Approved look (2026-12-11), in the prototype only.

**Kesar main menu, dashboard and HUD (UI U1-U7).**
- **Accept:** agreed (2026-12-25): his approved direction and lists; HUD hides unavailable indicators; tests for navigation, overlap, save/load, resolutions, input leaks.
- **Status (2026-12-27, `lane/ui-permanent`):** U1-U3 written and compiled as the one Kesar interface: opening, two-column menu, Free Roam (Continue,
  New Game, Load Game), loading, HUD, prompts, messages, pause, settings, How to Play (23 chapters), achievements, statistics, about, and the
  dashboard's 23 pages through a registry (pages without a system say so). Checked by `KesarScreensTest` (`Tools/ui-check.sh`) and quick tests
  "interface". Owner classes: `KesarScreens`, `KesarGameFlow`, `KesarSettings`, `KesarHud`, `KesarDash`, `KesarUI`. Not yet played by him.
- **Remaining:** U4 on: map with lane D, then each page as its system arrives; a light `KesarMenu` start scene in the next Unity build.

**Minimap, city map and routes (lane D).**
- **Accept:** agreed: his lane D list (park-then-walk, delivery entrances, icons, plot states); KM checks pass; his look.
- **Status:** Written and compiled on `lane/d-map` (9ece0967). Checks KM-01..24 are written, not run. Not wired: it needs lane A's
  two patches.
- **Remaining:** M2, 29-47 h.

**Kesar controls (G/F/R, horn H, carry), and the in-game toast and save line.**
- **Accept:** agreed and met (PT-0).
- **Status:** Integrated (M0, approved at PT-0).

### 3.8 Audio, atmosphere and time

**Sound path and 37 demo sounds with sliders (M0).**
- **Accept:** agreed: the sound checklist all heard in a played build (some items open).
- **Status:** Approved at PT-0 (2026-12-23). Unresolved PT-0 audio checks stay open.
- **Files:** `KesarAudio.cs`.

**World clock (TIME-001 r3, TIME-003, TIME-004).**
- **Accept:** agreed and met (PT-0).
- **Status:** Integrated; approved at PT-0. **Files:** `KesarClock.cs`.

**Haze, sky by hour, sun and moon, dust, tier haze, night levels (B1-B4).**
- **Accept:** agreed: visible in a player on a GPU, judged by him from player screenshots (PT-2).
- **Status:** Integrated. Tested headless (VerifyKesarSky 49 checks, "never the look on a GPU").
- **Approval:** not approved. His PT-0 feedback: dust and fog practically invisible, sky unchanged, no visible sun. The look waits
  for PT-2.

**Weather calendar, dawn and dusk blends, ground dust (C1); skybox and sun or moon disc (C2).**
- **Accept:** agreed: lane C brief; judged at PT-2.
- **Status:** C1 Written on the branch (97bb97a3). C2 work in progress, not compiled (c4a37d5c).

**Post-processing in players.**
- **Accept:** agreed: effects run in the release player with no stripped-shader warnings.
- **Status:** fixed in M0 (the strip setting is off project-wide). Bloom and depth-of-field "stripped" warnings remain a release item.

### 3.9 Activities

**Basketball (v2 M8, solo).**
- **Accept:** agreed: solo basketball in the minimum demo (M8); details to be written when M8 starts.
- **Status:** a Codex local prototype only (`Tools/LocalPlay`, F7 free throw at SLT-001624, untracked). Not in any branch.
- **Remaining:** M8 framework plus basketball, 31-51 h.

**Gaming club and its game; zombie survival.**
- **Accept:** his preference (2026-12-25): the 3D survival; criteria to be written when M8 starts.
- **Status:**
  - Plot B (SLT-001631) provisionally approved for the club;
  - Codex's 3D "Last Signal" survival is a local prototype only (F8, untracked);
  - the roadmap's version was a 2D game (optional).
- **Remaining:** optional, 39-71 h. His choice between the two forms is needed.

### 3.10 Saving

**Kesar save (FP1.5): place, doors, credits, job progress; backups; continue; start from home.**
- **Accept:** agreed and met (FP1.5 limits).
- **Status:** Approved as delivered (2026-12-22). Integrated. **Files:** `KesarSave.cs` d618aa43.

**Save v2 (by placement id, ledger).**
- **Accept:** agreed: VerifySaveV2 on isolated data; the reader switch needs his approval.
- **Status:** Tested (VerifySaveV2 17/17). v2 is written as a mirror; v1 stays the reader.
- **Remaining:** switching the reader to v2 needs his approval.

**Main game save, wallet, migration.**
- **Accept:** agreed and met in the old game.
- **Status:** Integrated (old arena game). Never raise `SaveMigration.Version`.

### 3.11 Multiplayer

**Co-op foundation (old-M1.5): host authority, 2-8 players, loopback, purchase race, reconnect.**
- **Accept:** agreed: the seven M1.5 checks; Kesar co-op deferred.
- **Status:** Tested (57/57 clean; 63/63 and 64/64 under loss). Merged into shared.
- **Missing:** only on the loopback. No Kesar co-op play; the network traffic audit has not run.
- **Approval:** a merge approval was pending per the memory notes; the code is on shared.
- **Dependencies:** co-op play is deferred after the demo (ROADMAP_V2 section 6).

### 3.12 Optimisation and platforms

**Asset optimisation (old-M1.25).**
- **Accept:** agreed: the pilot plan with before/after visuals and numbers.
- **Status:** the audit is done; the pilot plan has waited for his go-ahead since 2026-12-07.

**Quality tiers, people levels of detail, distance versions of buildings.**
- **Accept:** agreed: per-tier budgets in WorldSettings.
- **Status:** Integrated (FP1, FP1.4).
- **Bugs:** the High tier's worst-case triangles, and the town-view budget above.

**Linux builds.**
- **Accept:** agreed: launches from Play_Kesar.sh, saves in ~/.local/share/KesarGame.
- **Status:** Playable (`Build/Kesar/Linux-*`, through `Play_Kesar.sh`).

**Windows build.**
- **Accept:** agreed: M9 clean-machine run.
- **Status:** prepared only (31-December plan), not delivered. **Remaining:** M9.

**WebGL (old arena game on Netlify).**
- **Accept:** agreed and met.
- **Status:** Integrated and live since 2026-11-17 (old game only).

**Android.**
- **Accept:** deferred.
- **Status:** APKs Tested by build checks, never run on a phone. Phone testing was dropped on 2026-12-15; Android is deferred after
  the demo.

**Release tasks (licence re-audit, menus, settings, clean machines).**
- **Accept:** agreed: M9 list (ROADMAP_V2 section 21).
- **Status:** none built. **Remaining:** M9, 25-35 h.

### 3.13 Development tooling

**Studio runner, Level 1 standalone tests, quick compile.**
- **Accept:** agreed: Level 1 tests standalone, PASS/FAIL, timing, exit codes.
- **Status:** working. 33 standalone tests pass; `Tools/quick-tests.sh`.
- **His instruction 2026-12-25:** no more Studio.

**Codex local preview (`Tools/LocalPlay`): recompiles the gameplay code into a copy of a player, with no Unity.**
- **Accept:** proposed: reproducible from git; used for code-only previews; never a substitute for permanent Unity integration.
- **Status:** working locally, untracked.
- **Missing:** it can't change scenes or assets.
- **Approval:** his decision is needed on whether it becomes the laptop's official route for code-only changes.

## 4. Honest summary

**Complete** (acceptance met, integrated, tested, approved, no outstanding bugs):
- the world map plan (old-M4);
- G1;
- G2's CPU side;
- G3a;
- G3b with corrections;
- the 22 building designs;
- the frozen station and bungalow items;
- the Kesar save (FP1.5);
- the demo jobs and credits;
- M0: sound path, clock, Kesar keys;
- the old arena game's systems, in the old game.

**Approved with outstanding bugs (approved by him, not complete):**
- the permanent Kesar scene (triangles over budget);
- street population (KC-15, KW-03, cost at 24 people).

**Partial** (built, not yet complete):
- the starter car and PT-1a: car visibility unknown, reversing failures, his drive pending;
- the AI driver;
- crash damage;
- atmosphere B1-B4 (not approved: his PT-0 feedback);
- NPC-011 people and cars;
- co-op (loopback only);
- Save v2 (mirror only);
- G4 and the D pilot (no phone);
- the Kirana shop (prototype only).

**Written on branches, never tested or wired:**
- lane D map;
- E1 objects;
- E2 money;
- F traffic;
- G combat;
- H anchors;
- C1/C2 atmosphere and streetlights;
- B C3k/C3l;
- the car locator;
- Codex's LocalPlay traffic, basketball and survival (untracked).

**Missing:**
- citizen health and injury;
- fear reactions (FEAR-007);
- police;
- parked cars and live traffic;
- theft;
- Mehta Sweets;
- recipients;
- homes with residents;
- the Kesar main menu, dashboard and HUD;
- the map in the game;
- basketball (as a game feature);
- Windows build;
- release work.

**Outstanding bugs:**
- the starter car not found at runtime (2026-12-25);
- AI reversing near people (two genuine failures);
- deadlock case 1 of 5;
- KC-15 narrow-lane block (release blocker);
- KW-03 walk stops;
- triangle budget over in town views;
- atmosphere effects too weak to see (PT-0);
- unresolved PT-0 audio checks;
- the bloom and depth-of-field stripped warnings;
- the old game's MeleeRules, Blends and Town failures;
- VerifyWalkways hanging on exit.

**Remaining before the first public demo** (ROADMAP_V2 section 6, minimum demo; estimates only):
- the rest of M1 (PT-1a finish, PT-1b);
- M2 (look, map, UI);
- M3 (crowds, KC-15);
- M4 (traffic, theft);
- M5 (shops, objects, deliveries);
- M6 (police and combat);
- M7 (homes);
- M8 (basketball);
- M9 (release).

The roadmap's total for the minimum demo was 604-935 coding hours. M0 and much of PT-1a's share are behind us; the lane branches
hold first drafts of M2, M4, M5 and M7 work that is untested.

## 5. Recommended development order (his PT-1b priority, 2026-12-27)

PT-1a and ITEM-006 are **approved** (2026-12-27). He brought traffic, physical objects, working shops and basic police forward into
PT-1b. It is delivered as four playable Linux builds, one after another, each handed over as soon as it is checked; he plays each
while the next is built. His brief is summarised in `Docs/DECISIONS.md` (2026-12-27).

Ownership by area (one owner each, nothing duplicated):
- A: player character and animation;
- B: combat, injuries and reactions;
- C: police and crime;
- D: civilian traffic;
- E: objects, storage and checkout.

One heavy Unity or Blender job at a time; quick tests before in-game runs.

1. **Build A: the visible player, weapons, NPC injuries, ragdolls and vehicle impacts.**
   - **Player:**
     - one of the four civilian bodies, chosen at random on a new game and saved;
     - first and third person;
     - animations for walking, running, jumping, aiming, shooting, carrying, getting into cars and seated driving;
     - hands and body in first person, without clipping;
     - ready for clothes.
   - **Lane G** integrated after KS-DAMAGE is corrected:
     - a car finds people through KesarPeople's live registry, with a spatial filter and a swept check (his choice);
     - collision layers unchanged;
     - one impact hurts exactly once.
   - **People:**
     - directional reactions, stagger and loss of balance;
     - ragdolls with joint limits;
     - outcomes by speed, direction and body part;
     - recovery from survivable injuries;
     - health, pain, injury, unconsciousness and death;
     - blood and decals from approved assets, persistent injuries;
     - witnesses' fear and flight;
     - reactions to a dangerous car before it hits.
     - Walking contact is harmless; sprinting follows NPC-008, and vehicle and weapon injuries follow NPC-009.
     - Pedestrian collision and the AI driving safety checks are never weakened.
   - **Weapons and the player's health:**
     - the Mini FPS handgun, an automatic weapon if reusable, and fists;
     - aiming, recoil, ammunition and reloading;
     - health, injury, defeat and respawn;
     - sounds.
     - Arena behaviour is unchanged.
2. **Build B: police and wanted stars.**
   - The approved Kesar uniforms and Mira livery A.
   - Patrols; witnesses report under the law rules.
   - Stars grow with recorded crimes.
   - Pursuit on foot and by car; officers leave their cars.
   - An escalating response; police can defeat the player when justified.
   - Reinforcements never appear in view.
   - Police lose sight, search and disengage (WORLD-009, no omniscient police).
   - The criminal record is kept apart from the stars.
3. **Build C: civilian traffic, parked cars and theft.**
   - One permanent traffic system from lane F, reusing DrivableCar, the AI driver, the road network and the traffic rules.
   - Benchmark targets (moving / parked): Low 6 / 10, Medium 12 / 20, High 24 / 36, adjusted after measuring on his laptop.
   - Seated drivers, left-hand traffic, junction priority and queues.
   - Safe overtaking of stopped cars; horns, braking, reversing and avoiding people.
   - Colours and models.
   - Theft with driver reactions and witness reports.
   - Density by hour and place; the bazaar and pedestrian-only limits are kept.
   - Nothing is seen to appear, vanish or double.
4. **Build D: objects, storage and checkout.**
   - Lane E1 integrated (G grab or carry, F throw, R return or place, E use).
   - Weight, directional impacts and breakables; people hurt by objects and reacting.
   - Persistent object identity and ownership, storage, and theft.
   - Shops from the Kirana prototype through shared services: Patel Kirana, then Mehta Sweets and the Pharmacy.
     - Fridge doors open before their goods can be taken; no reaching through walls, glass or closed containers.
     - Prices, basket and payment; paid and unpaid ownership.
     - Shopkeeper reactions; theft and witnesses.
     - No duplicated purchases or objects; ready for the future currency.

**Architecture throughout:**
- One damage authority, one health system, one traffic system, one interaction system, one crime-reporting system and one Kesar save
  owner.
- Stable ids and data-driven settings.
- No duplicate prototypes or needless global managers.
- Existing branches inspected before anything is written.
- The 13 debt items stay tracked (section 2 item 10).
- Reports keep written, compiled, tested, integrated and playable apart.

After PT-1b: M2 look and way-finding, M3 population, M7 homes, M8 activities, M9 release, in that order.

Background research allowed meanwhile: the Mira damage pilot design and the Blender specification (no Blender run without his
window).

**Housekeeping (documentation only, with his approval):**
- `STATUS.md` cut to a pointer to this file;
- the keeper updates the catalogue's build and test fields;
- old branches listed for him to keep or delete;
- `CLAUDE.md`'s Studio rule changed by the keeper to match his laptop-only instruction.

## 6. Decisions waiting for him

1. Traffic base (lane F or Codex), decided when M4 starts.
2. The D pilot's condition for the other seven building types, now that phone tests are dropped.
3. Old branches and the 144 pre-existing uncommitted files (groups A-E): keep or archive (nothing is deleted).
4. The `CLAUDE.md` change to laptop-only work: requested through the keeper process (`rules/REQUESTS.md`, 2026-12-25); the keeper
   session was not running.

## 7. Session log (updated at the end of every working session)

**2026-12-25, lane A (the master tracker approved):**
- He approved this file with additions: M3 restored after M2, ids kept, back up everything, keep the Codex prototypes (3D survival
  preferred), laptop only, fast local preview, acceptance criteria, `STATUS.md` as a pointer, then PT-1a and a Linux build.
- **Backup (no deletion, no LFS, no money):**
  - the shared branch was 89 commits ahead with 0 LFS objects and no binaries; pushed, now 0 ahead;
  - eleven lane branches pushed for the first time (each checked: 0 LFS objects, no binaries);
  - Codex's `Tools/LocalPlay` source committed to branch `backup/codex-localplay-20261225` (c600d044) and pushed, the working tree untouched;
  - every untracked file (1,592, 1.26 GB of BuildingApproval, PatelWalk, Art/Library, blood atlases, Docs/demo audio and others)
    and the built preview `Build/Kesar/Linux-LocalPlay` archived locally in `Build/backups/outstanding-20261225/outstanding.tar.zst`
    (1.39 GB, 1,835 entries listed back, SHA-256 in the `.sha256` file). These large binaries are not pushed: the LFS quota is exhausted.
  - No LFS problem arose, because nothing pushed needed LFS.
- **Active feature:** PT-1a (the starter car): the missing car, the reversing failures, the deadlock, crash damage.

**2026-12-25 — Workspace cleanup**

- Keep one active checkout for PT-1a. Resume later work from its branch when its turn arrives. Inspect the diff first. Create an extra checkout only when isolation is needed and retire it after preserving its changes and checking ignored files.
- Removed ten idle checkouts. All 21 branch tips were preserved. The local inventory and incremental Git bundle are in `Build/backups/worktrees-20261225/`. Restoring the bundle requires the existing repository history and LFS objects.
- Keep the active preview, its base player, the LocalPlay prototype, required regression fixtures, results and review GIFs. Retire obsolete raw captures after review. Run `Tools/storage-check.sh` for a read-only inventory before cleanup.
- The two December 22 archives in `~/Backups/kesar-local-2026-12-22/` and `~/Backups/kesar-transfer-2026-12-22/` now share one hard-linked payload. Treat that payload as immutable. Write new backups into fresh paths.
- **PT-1a on the laptop (same session, after the charger went in):**
  - Laptop route built: `Tools/local-preview.sh` (code-only preview in about 14 s, with a saved-field layout guard) and
    `Tools/local-check.sh` (headless checks, 2 E-core threads, 1 s heat watchdog).
  - Missing car: KS-PARKED passes on the preview at every step (start, continue, far and back, home, every quality, jump 2.1 m).
    The car is never moved or removed by the game; the origin-shift step did not really shift (untested). His view is still the open question.
  - Crash: 7 of 7 pass on the preview after the nearest-body-point dent fix (370889a6). Real hits at 6.7-13.8 m/s, dents 5.3-13.8 cm
    near the blow, 0 mm beyond 2.5 m, the 25 cm cap held over three hits, and the car takes a driver, switches view and lets them out.
  - Deadlock A/B **stopped for heat**: five readings of 97-101 C with only two E-core threads (the watchdog froze and killed the runs).
    No valid result. The HP fans read 0 RPM and their mode is automatic (`pwm1_enable=2`). No heavy local check runs until he decides.
- **2026-12-26, PT-1a vehicle foundation (laptop only):** his audit plan approved with amendments. Baseline, design, floating and
  driving steps done and committed (efdee400, 558daecc, 96cee268, b40dbebc). Play-test build `Linux-pt1a-drive-b40dbebc` ready.
  **Stopped for his driving play-test before damage work.** Heat: the watchdog froze the game briefly in some runs (peak 100-101 C,
  under his "forget the 90 degree" instruction; the pause point is 96 C).
- **2026-12-26, PT-1a Horizon handoff:** Ishaan approved the new exterior and asked to continue. The local preview
  `Build/Kesar/Linux-Horizon/Play_Kesar.sh -kesarDevTools` uses a separate profile. Synthetic scratch placement,
  droplets and tread checks passed and four inspection views were captured. Actual crash response, road contact and
  post-crash controls in the combined build still need testing. Keep the old drivable build for comparison.
- **2026-12-26, Horizon on the existing PT-1a damage system:** all seven KS-CRASH cases passed on the isolated Linux
  preview (front, rear, side, corner, repeat, roll, multi). Three repeated impacts reached the 25 cm cap. Peak CPU 82 °C.
  Results in `Build/Kesar/HorizonStudio/crash.RfOmYr/results.txt`. Recheck with `bash Tools/SaloonV2/crash-check.sh`.
  This is a baseline. The new damage model and burn-out changes are still pending. Claude received the handoff but
  requires direct confirmation in the Kesar session before proceeding.
- **2026-12-26, PT-1a damage and deadlock steps (laptop only, this session):** Horizon integrated and the damage authority
  built (03997a25), deadlock attribution and outcomes (612988ce), both pushed. Combined play-test build
  `Linux-pt1a-damage-612988ce`. Codex relayed a positive play-test from Ishaan ("I played, it is good. Go on. (spaghetti thing?_)");
  He confirmed it in the Kesar session the same day (driving and visual damage approved). What "spaghetti thing" refers to is
  still unknown.
  Next: the two missing checks on mains power, then persistence (ITEM-006 rev 4, Save v2 proposal first) after his confirmation.
- **2026-12-26, architecture cleanup (his order):** step 1 ids and lifetimes (050e11b6) and the ITEM-006 Save v2 proposal
  (7c57000c, waiting for his approval) committed, not run in game yet. Step 3 lane G integration on `integrate/g-combat`
  (c96765c1): quick tests 47/47 pass; in-game checks not run (laptop on battery). Step 5 debt register in section 2 item 10.
  Stopped before PT-1b gameplay.
- **2026-12-27, ITEM-006 vehicle persistence approved** by Ishaan (vehicles section, permanent ids, damage persistence, manifest
  1 -> 2, damage only added to until repairs exist), with his safeguards (proposal section 7). He defined "spaghetti code": duplicated
  logic, tightly coupled systems, several owners of the same data, hardcoded rules, prototype dependencies, and systems that cannot be
  tested or extended on their own. The 13 debt items stay here, each resolved before its dependent feature. Next: build it, the checks
  on mains power, a Linux build for his play-test, then stop before PT-1b.
- **2026-12-27, ITEM-006 built and checked** (pushed through 8b8e4542). In game: KS-VEHSAVE 47/47 and the migration; crash, impacts and
  ids; carbase 60/30/15 fps; carground, parked; deadlock 5/5 and 1/1; the save checks 55/55; KS-MAIN-GAME. Faults found and fixed:
  recycled walkers failed to spawn (an inactive body's id not found); local-preview never registered start-up methods added since the
  base build; dents lost 1.2 cm on load (the quick test's vertices sat on its lattice: dents now saved per body vertex); a restored car
  could be pulled back after the player got in. Test-only: the old car checks run with `-kesarWholeCar`; KS-CRASH releases the parked
  brakes before its push; KS-ENTITY forces a real reuse; a process killed by the heat guard now fails (it quit cleanly, leaving no
  result). Once seen, not reproduced: one 60 km/h KS-IMPACT-car run hit something behind (passed 3 times since). The laptop reached
  104 C with its fans reading 0 RPM; two impact processes were killed and rerun. Lane G (integrate/g-combat, not merged) next.
- **2026-12-27, lane G first in-game run** (integrate/g-combat 568fbded, merged with ITEM-006, not merged into the shared branch): KS-DAMAGE
  26 of 27 (one decision before health; one impact hurts once; separate impacts and pellets count; contact harmless; a reused body starts
  whole; arenas unchanged), crash 7/7, impacts 7/7, ids. **Failed:** a car at 20 km/h never hurt the person: the check placed them on the
  pavement (3.3 m off the car's line), and Kesar people's colliders are on the Default layer while `VehicleStrike` looks only at
  Civilian/Enemy/Player, so in Kesar a car finds nobody. Combat is off until PT-1b, so nothing changes in play now. His choice for PT-1b:
  people on the Civilian layer (lane C's people, and how cars and people collide) or the strike asking KesarPeople who is near. Also
  fixed there: `DamageInfo.attack` NonSerialized (the saved layout of the built player).
- **2026-12-27, PT-1a and ITEM-006 approved; PT-1b started with his expanded priority** (section 5, Builds A-D).
  - **The 104 C event, investigated before any sustained heavy run:** the guard had frozen the game, yet the laptop sat at 90-97 C
    and then reached 104 C. The cooling had failed, not the load.
  - **After his restart:** it rests near 70 C and cools under load.
  - **The fan reading:** `hp-wmi` reports 0 RPM always on this HP 15-fd1xxx, so it is not evidence either way.
  - **The guard:** it now stops the whole run on a kill or a cooling fault (`Tools/test-heat-guard.sh` 3/3).
  - Build A started.
- **2026-12-27 later, Build A progress (lane A):**
  - **Lane G merged** (7e1ed9d6) with the KS-DAMAGE correction: cars find Kesar people through `KesarPeople.Live`, a spatial filter
    and a swept check (`CarSweep`, quick tests SWEEP-01..07); collision layers unchanged; one contact, one impact.
  - **People fall and get up** (`KesarBodyPhysics`): limp ragdoll on the model's bones with joint limits, thrown by the car, up again
    where they lie. Combat is on for play since his PT-1b approval.
  - **Player body:** one of four, random at a new game, saved; first and third person. His review found hair, the skull and the shirt in
    the camera; fixed (1b48d3b3), approved provisionally. KS-BODYVIEW renders all four bodies with geometric checks (4/4).
  - **Checks:** with combat on, 90 of 91 passed.
  - **OPEN, not fixed: intermittent driving-safety failure.** KS-CAR-deadlock failed once in 15 cases (run aon1): a passer-by walked into
    the front of a car creeping at 0.12 m/s and was pushed 60.6 cm. Two reruns of the part passed (5/5 each). Same class as the earlier
    near miss: nothing keeps walkers clear of moving cars (lane C's, proposed only). Not shown to be caused or cured by combat; the
    test is unchanged. It stays open until it is actually fixed.
- **2026-12-27 evening, combined candidate (lane A):**
  - **Approved and integrated:** first-person arms (cdfdbc61) and the permanent UI (1d977783), merged by Codex on
    integrate/arms-ui-cdfdbc61 (6ab70b53, fe6df63d, start-up guard for direct launches); inspected, then fast-forwarded onto the shared
    branch. Player: `Build/Kesar/Linux-combined` (a dll preview on Linux-dev-de835cc4).
  - **The dashboard stops the world clock in single player** (his decision 1); multiplayer keeps the host's clock. TIME-005 revision asked
    of the keeper (REQUESTS.md); the UI test now expects it (UI-DASH-CLOCK, UI-DASH-RESUME pass).
  - **Upstairs walk added** to KS-BODYPLACES: all four bodies climb 0.9 m with the camera clear of walls and chest.
  - **Start-up crash guard:** 10 direct and 10 main-menu graphical launches, no crash (Tools/launch-repeat.sh).
  - **Checks on the combined build:** headless regression 161/161; interface 117/117; body, arms and places 40/41, then 4/4 bodies after a
    fix (the women's shoulders sat 0.28 m behind the eye; the neck clearance 0.10 -> 0.06 m); but the women's walking hands reach the
    view in only 2% of frames (the men 32%): weak, to improve. Deadlock part 23 of 23 cases passed today (one batch stopped for heat by
    another session's file copy, rerun).
  - **Heat (his item 6):** the 101 C peaks were one-second bursts; local-check now logs the busiest processes above 78 C. The first logged
    stop (99 C, 14:45) was another session's 14,000-file worktree copy (git-lfs and the desktop indexer); a freeze at 87 C was a dotnet
    compile. The game itself stayed below 81 C on two efficiency cores. Runs use the script's default limits (85 / 70 / 95 C) again.
  - **Driving-safety failure, still OPEN.** The failing record shows the touch was already 1.06 m deep when counted, with the person not
    moving into the car (mutual 0): someone ended up inside the car's outline, then the car's slow creep counted as pushing. Diagnostics
    added (where the touch began, how deep, the walker's origin and state); the cause is not yet shown and nothing is fixed.
