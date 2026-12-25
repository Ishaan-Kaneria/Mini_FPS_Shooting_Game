# Master roadmap: the single development tracker (audit draft, 2026-12-25)

**Status of this file:** audit draft written by lane A on Ishaan's instruction (2026-12-25), **awaiting his approval**. Nothing in
the code was changed by this audit. Once he approves it, this file is the one tracker; the others below become references.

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

## 3. The features

Each entry: **status** (evidence), what works, what is missing, bugs, tests, approval, dependencies, remaining work, files and latest
commit. Hours are estimates (ROADMAP_V2 section 8 unless said), never measurements. "Shared" means the branch
`claude/gifted-lamport-ho6dv7`.

### 3.1 World generation and terrain (old-M4, G1-G4)

**World map plan (old-M4).** Data layers, the Kesar master plan, 1,454 frozen ids.
- **Status:** Approved and frozen 2026-12-13 (tag `m4-approved`, 7cc1c6cf).
- **Works:** the layers, the plan and the browser map.
- **Missing:** nothing for Kesar.
- **Bugs:** none known. **Tests:** M4 checks passed.
- **Dependencies:** none. **Remaining:** none. **Files:** `WorldPlan/`.

**Generation framework (G1).** Grid, seeds, scheduler, validate-then-publish.
- **Status:** Approved as functionally complete (his option 2, 2026-12-13).
- **Works:** seeds match Python, 25 tiles, crash recovery.
- **Missing:** graphical and streaming performance were never verified (the walk was CPU-only).
- **Tests:** tests 1-10 passed on the Studio. **Files:** `FPSKitWorldGen.cs`, a62da81a.

**Terrain, river and ghats (G2).**
- **Status:** CPU side Approved 2026-12-13. Mesh chunks (B) were chosen for development on 2026-12-14; final after an Android test
  that was dropped.
- **Works:** 26/26 checks; seams 0 mm; slope at most 22.9 degrees.
- **Missing:** a graphical benchmark on the permanent scene.
- **Tests:** passed on the Studio; laptop A/B benchmark 60 fps (2026-12-14). **Files:** `FPSKitWorldGenG2.cs`.

**Streets, footways, crossings and lane graph (G3a).**
- **Status:** Approved 2026-12-13 (b882cb52).
- **Works:** 36/36 checks; driving side from rule data.
- **Missing:** 4 graphics checks pending.
- **Tests:** passed on the Studio.

**Building placements (G3b).** 1,042 slots, 800 copies of 21 models, 217 placeholders.
- **Status:** Integrated (the permanent scene); corrections approved 2026-12-14.
- **Missing:** Closed shop model (shown as "coming soon").
- **Bugs:** the roof-tank height allowance is a pending rule request.
- **Tests:** G3b 23/0.

**Vegetation, props, collision, navmesh, packaging (G4).**
- **Status:** Tested (10/10, `G4_REPORT.md`).
- **Missing:** never played on a phone (the D pilot APK was not installed).
- **Approval:** not recorded beyond the report.

**Permanent Kesar scene (FP1.2 + FP1.3).** Nine tiles, streaming, floating origin.
- **Status:** Approved as the current prototype (FP1 handover 2026-12-16; played through FP1.4/1.5/jobs/M0).
- **Works:** walking the town, doors, streaming, origin shifts, saves.
- **Bugs:** some textures mismatch (accepted 2026-12-18); triangles 9-16 % over budget in town views (his choice pending).
- **Remaining:** that triangle budget decision. **Files:** `FPSKitKesarMain.cs` ed8a27f2, `WorldStreamer.cs` 25e1f3fc.

**Kesar expansion to 12 tiles.**
- **Status:** none built; proposed (`KESAR_EXPANSION.md`).
- **Approval:** not approved; deferred after the demo (ROADMAP_V2 section 6).

### 3.2 Buildings and interiors

**22 Kesar building designs (Building 1 standard, KesarSet_v2).**
- **Status:** Approved: Building 1 on 2026-12-16, the street of 22 on 2026-12-16, v2 roofs and geometry on 2026-12-18.
- **Works:** in the permanent scene, with roofs open and stairs reaching them.
- **Remaining:** the triangle budget above.
- **Files:** `BuildingApproval/KesarSet_v2/` (untracked, 1.4 GB, not git-ignored).

**Building optimisation, the D Shop-House pilot (old-M1.25 / FP1).**
- **Status:** Tested (`D_PILOT_REPORT.md`, 14 D variants at 37-39 draws).
- **Missing:** the other seven types wait for his phone test, which was dropped on 2026-12-15, so the condition needs a new ruling.

**Kesar Crime-Data Station.**
- **Status:** Approved and frozen (2026-12-10).
- **Missing:** the gameplay behind it (records, arrests) is deferred after the demo.

**Bungalow, family home and fit-outs.**
- **Status:** Approved items frozen (handoff 2026-12-10).

**Interiors as walk-through rooms (inspection walkthrough v5f).**
- **Status:** Written, uncommitted since 2026-12-10, not played.
- **Bugs:** cupboards, fridges and toilets reached by the aim in only 57 of 195.
- **Approval:** his run was postponed. This is stalled work.

**Fridges and almirahs as real storage (his rule 2026-12-11).**
- **Status:** Written in the Kirana prototype; not in Kesar.
- **Dependencies:** E1 objects and storage. **Remaining:** M5 home storage, 8-12 h.

**Streetlights (WORLD-011).**
- **Status:** Written: a generator in branch `lane/c-streetlights` (64af391d), plus a provisional ledger (B4, shared). Not tested,
  not placed.
- **Approval:** nine decisions provisionally approved 2026-12-24.
- **Remaining:** M2, 18-26 h. Room lamps and lit windows (optional) 8-14 h.

### 3.3 People (NPCs)

**Street population.**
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
- **Status:** Compiled on shared. C3j Tested inside lane A's car rounds; lane B's own walker check last failed (KP-08L Low, job
  20261224-100756). C3k (74ab9b63) and C3l (4b0bf38f) are Written on the branch only.
- **Approval:** NPC-011 approved as a rule; the behaviour isn't approved.

**Density by place and profiles (NPC-013, C3, C3l).**
- **Status:** Compiled; the default 8/16/24 is unchanged, and no experimental count is adopted.
- **Remaining:** M3 benchmark of 16-64 people and cost levels, 26-40 h.

**Pedestrian fear and reactions (FEAR-003, FEAR-007, approved 2026-12-25).**
- **Status:** Written: gunfire fear in `KesarPeople` (FEAR-003); lane G's `KesarCombatFear` on its branch. The four FEAR-007
  triggers and varied reactions are not built.
- **Dependencies:** citizen health (lane G), car danger read (lane B).
- **Remaining:** part of PT-1b; 30-40 h for injury and reactions together (estimate, lane A proposal).

**Indoor citizens, homes and anchors (lane H).**
- **Status:** Written and compiled on `lane/h-indoor` (b471624c): 164 anchor seeds, schedules for 12 activities and 8 residents.
- **Missing:** not measured on the geometry, not wired. **Tests:** none run.
- **Dependencies:** LIFE-008 r3 recipients. **Remaining:** M7, 57-88 h.

**Characters and clothing (police officers, wardrobe data).**
- **Status:** Written: approval copies in `CharacterApproval/` (untracked). Officer fabric folds approved for LOD0.
- **Missing:** not in the game. **Remaining:** part of PT-1b and M6; art 26-48 h.

### 3.4 Vehicles and traffic

**Drivable starter car (ITEM-005, right-hand drive, left-hand traffic).**
- **Status:** Playable in development candidates (`Linux-dev-a002b79a`, `Linux-dev-de835cc4`). **Not approved:** PT-1a is
  withheld until he drives and crashes the corrected car.
- **Works:** E in and out, steering, throttle, brakes, horn (H), seat and chase views (C).
- **Bugs:**
  - **"There is no car" (his report 2026-12-25), cause unknown.** The car is present in both builds' scenes at its bay (checked by
    lane A and by Codex), so the problem is at runtime.
  - The crash deformation bug is fixed in de835cc4. Its crash checks pass 6 of 7: side failed, and that turned out to be a test fault.
- **Tests:** KS-RHD; crash checks; KS-PARKED written (395c24dd), not run.
- **Remaining:** the car-visibility cause, then his PT-1a drive.
- **Files:** `DrivableCar.cs` 2f92f2af, `CarDents.cs` 2f92f2af.

**Car streaming safety (no fall-through, predictive loading).**
- **Status:** Tested: drives at 60/30/15 fps report "tile holds 0, fell False" (rounds of 2026-12-24/25).
- **Approval:** part of PT-1a, not approved yet. **Files:** `WorldStreamer.cs` 25e1f3fc.

**AI driver (NPC-010, KesarCarBrain): gives way, waits, honks, backs off; clearance option 3.**
- **Status:** Compiled; Tested only partly. It is used only by the Studio checks: no AI car drives in his build.
- **Last results (job 20261225-062129):**
  - deadlock case 1 of 5;
  - two reversing safety failures (genuine);
  - bazaar overruns (an accepted PT-1a limitation).
- **Fix:** the swept reversing path (395c24dd) is Written, 33/33 standalone tests pass; not tried in Unity.
- **Files:** `KesarCarBrain.cs` 395c24dd.

**Road classes and AI speed limits (WORLD-010).**
- **Status:** Compiled. The rule was approved 2026-12-24; it is checked only through the drive rounds.
- **Files:** `KesarRoads.cs` 90d40076.

**Crash damage (immediate fix).**
- **Status:** Tested (de835cc4, Level 1 DENT-01..08, Studio crash 6/7).
- **Missing:** distance LODs are not dented.
- **Approval:** waits for his crash test.

**Advanced vehicle damage (Mira pilot).**
- **Status:** none built. The direction and a single-car pilot were approved 2026-12-25.
- **Remaining:** 60-80 h (estimate, lane A proposal), after PT-1a and PT-1b.

**Car locator and jump (temporary).**
- **Status:** Written in two places (lane A 395c24dd; Codex `Tools/LocalPlay`). The Codex one is playable in `Linux-LocalPlay`,
  which is untracked.

**Civilian traffic (v2 M4).**
- **Status:** Written: lane F's data, rules and KT-01..18 on `lane/f-traffic` (485ad5a9), compiled, not run, not wired. Codex's
  LocalPlay background cars exist separately.
- **Missing:** the traffic director, driver wrapper, parked-car director and seated drivers.
- **Dependencies:** PT-1a, and lane A's interface answer.
- **Remaining:** M4, 57-83 h with theft.

**Vehicle persistence (ITEM-006).**
- **Status:** none built. Approved, to be built after his PT-1a review.

**Police vehicles (Mira, Rivan).**
- **Status:** Approval models only (`VehicleApproval/`, untracked). Mira with Livery A was chosen (conditional) on 2026-12-24.
- **Remaining:** M6.

### 3.5 Combat, injury and police

**Old arena combat (weapons, enemies, wounds, gore, melee, body, ragdolls).**
- **Status:** Integrated in the old arena game (verified there over 2026-10 and 11).
- **Missing:** not in Kesar.
- **Bugs:** pre-existing failures in MeleeRules, Blends and Town (`STATUS.md`, not investigated).
- **Files:** `Health.cs`, `EnemyAI.cs`, `RagdollController.cs` and others.

**Kesar combat foundations (lane G): hit event and router, rules data, reactions, player defeat and respawn.**
- **Status:** Written and compiled on `lane/g-combat` (ddd081eb). The 25 checks KC-01..25 are written, not run. Not wired.
- **Dependencies:** PT-1b. **Remaining:** M1 action core, 30-45 h (with melee, one gun and reactions).

**Citizen injury from cars (NPC-009, NPC-014).**
- **Status:** none built in Kesar: citizens have no Health. Approved for PT-1b on 2026-12-25.
- **Dependencies:** lane G.

**Police on foot, stars 1-2 (PT-1b); police cars and pursuit to 5 stars (M6); witnesses (LAW).**
- **Status:** none built in Kesar. The old desert has a wanted level and police (2026-11-11).
- **Remaining:** PT-1b 25-40 h; M6 40-60 h.

### 3.6 Economy, storage, shops and deliveries

**Demo credits (ECON-004) and the three deliveries (LIFE-008).**
- **Status:** Approved as played (jobs build 2026-12-23). Integrated.
- **Works:** 3 jobs through one E resolver, credits saved with the place.
- **Missing:** LIFE-008 r3 named recipients (approved 2026-12-24, not built).
- **Files:** `KesarJobs.cs`, `KesarCredits.cs`.

**Multi-currency money service (ECON-005..008, lane E2).**
- **Status:** Written and compiled on `lane/e2-economy` (ed1b6b25). 65 core checks are written; none reported run.
- **Missing:** not wired; currency names are placeholders. **Remaining:** M5, 27-41 h.

**Physical objects: grab, carry, throw, put back, storage (lane E1).**
- **Status:** Written and compiled on `lane/e1-objects` (c3374b7e). Checks KO-01..44 are written, not run.
- **Remaining:** M5 hand, item ids and home storage, 28-44 h.

**Kirana self-checkout shop (Kirana v3).**
- **Status:** Approved as the shop reference (2026-12-09), in its own prototype scene, not in Kesar. 68/68 tests.
- **Remaining:** adaptation for the permanent city (decided 2026-12-24); not estimated separately.

**Mehta Sweets end to end.**
- **Status:** none built. **Remaining:** M5, 38-60 h.

**Parcels and deliveries with recipients.**
- **Status:** none built beyond the demo jobs. **Remaining:** M5, 42-68 h.

**Main game coins, store and loadout.**
- **Status:** Integrated in the old arena game. It stays apart from Kesar by rule.

### 3.7 UI, maps and input

**Old arena menus, dashboard, HUD, touch controls.**
- **Status:** Integrated and live in the old arena game (WebGL).

**Kesar pixel UI and dashboard (Kirana prototype).**
- **Status:** Approved look (2026-12-11), in the prototype only.

**Kesar main menu, dashboard and HUD (UI U1-U7).**
- **Status:** design only: the audit, mock-ups and plan (`direction/ui/UI_AUDIT_2026-12-25.md`). The direction and U1-U7 were
  approved 2026-12-25. No code.
- **Remaining:** M2; not yet estimated in hours.

**Minimap, city map and routes (lane D).**
- **Status:** Written and compiled on `lane/d-map` (9ece0967). Checks KM-01..24 are written, not run. Not wired: it needs lane A's
  two patches.
- **Remaining:** M2, 29-47 h.

**Kesar controls (G/F/R, horn H, carry), and the in-game toast and save line.**
- **Status:** Integrated (M0, approved at PT-0).

### 3.8 Audio, atmosphere and time

**Sound path and 37 demo sounds with sliders (M0).**
- **Status:** Approved at PT-0 (2026-12-23). Unresolved PT-0 audio checks stay open.
- **Files:** `KesarAudio.cs`.

**World clock (TIME-001 r3, TIME-003, TIME-004).**
- **Status:** Integrated; approved at PT-0. **Files:** `KesarClock.cs`.

**Haze, sky by hour, sun and moon, dust, tier haze, night levels (B1-B4).**
- **Status:** Integrated. Tested headless (VerifyKesarSky 49 checks, "never the look on a GPU").
- **Approval:** not approved. His PT-0 feedback: dust and fog practically invisible, sky unchanged, no visible sun. The look waits
  for PT-2.

**Weather calendar, dawn and dusk blends, ground dust (C1); skybox and sun or moon disc (C2).**
- **Status:** C1 Written on the branch (97bb97a3). C2 work in progress, not compiled (c4a37d5c).

**Post-processing in players.**
- **Status:** fixed in M0 (the strip setting is off project-wide). Bloom and depth-of-field "stripped" warnings remain a release item.

### 3.9 Activities

**Basketball (v2 M8, solo).**
- **Status:** a Codex local prototype only (`Tools/LocalPlay`, F7 free throw at SLT-001624, untracked). Not in any branch.
- **Remaining:** M8 framework plus basketball, 31-51 h.

**Gaming club and its game; zombie survival.**
- **Status:**
  - Plot B (SLT-001631) provisionally approved for the club;
  - Codex's 3D "Last Signal" survival is a local prototype only (F8, untracked);
  - the roadmap's version was a 2D game (optional).
- **Remaining:** optional, 39-71 h. His choice between the two forms is needed.

### 3.10 Saving

**Kesar save (FP1.5): place, doors, credits, job progress; backups; continue; start from home.**
- **Status:** Approved as delivered (2026-12-22). Integrated. **Files:** `KesarSave.cs` d618aa43.

**Save v2 (by placement id, ledger).**
- **Status:** Tested (VerifySaveV2 17/17). v2 is written as a mirror; v1 stays the reader.
- **Remaining:** switching the reader to v2 needs his approval.

**Main game save, wallet, migration.**
- **Status:** Integrated (old arena game). Never raise `SaveMigration.Version`.

### 3.11 Multiplayer

**Co-op foundation (old-M1.5): host authority, 2-8 players, loopback, purchase race, reconnect.**
- **Status:** Tested (57/57 clean; 63/63 and 64/64 under loss). Merged into shared.
- **Missing:** only on the loopback. No Kesar co-op play; the network traffic audit has not run.
- **Approval:** a merge approval was pending per the memory notes; the code is on shared.
- **Dependencies:** co-op play is deferred after the demo (ROADMAP_V2 section 6).

### 3.12 Optimisation and platforms

**Asset optimisation (old-M1.25).**
- **Status:** the audit is done; the pilot plan has waited for his go-ahead since 2026-12-07.

**Quality tiers, people levels of detail, distance versions of buildings.**
- **Status:** Integrated (FP1, FP1.4).
- **Bugs:** the High tier's worst-case triangles, and the town-view budget above.

**Linux builds.**
- **Status:** Playable (`Build/Kesar/Linux-*`, through `Play_Kesar.sh`).

**Windows build.**
- **Status:** prepared only (31-December plan), not delivered. **Remaining:** M9.

**WebGL (old arena game on Netlify).**
- **Status:** Integrated and live since 2026-11-17 (old game only).

**Android.**
- **Status:** APKs Tested by build checks, never run on a phone. Phone testing was dropped on 2026-12-15; Android is deferred after
  the demo.

**Release tasks (licence re-audit, menus, settings, clean machines).**
- **Status:** none built. **Remaining:** M9, 25-35 h.

### 3.13 Development tooling

**Studio runner, Level 1 standalone tests, quick compile.**
- **Status:** working. 33 standalone tests pass; `Tools/quick-tests.sh`.
- **His instruction 2026-12-25:** no more Studio.

**Codex local preview (`Tools/LocalPlay`): recompiles the gameplay code into a copy of a player, with no Unity.**
- **Status:** working locally, untracked.
- **Missing:** it can't change scenes or assets.
- **Approval:** his decision is needed on whether it becomes the laptop's official route for code-only changes.

## 4. Honest summary

**Complete** (acceptance met, integrated, tested, approved):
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

**Approved with known problems (not complete):**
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

## 5. Recommended development order (one main feature at a time)

Finish what is closest to done before opening anything new. Lanes stop as active work: each branch waits, frozen, until its turn,
and is then integrated, tested and shown to him.

1. **Shared-branch safety, then PT-1a.**
   - Push the 88 commits after his OK.
   - Find the runtime cause of the missing car.
   - Finish the reversing fix.
   - He drives and crashes the car; PT-1a is approved or fixed.
2. **PT-1b** (one feature: action and reactions). Integrate lane G's combat and health, then citizen injury from cars (NPC-009,
   NPC-014), fear (FEAR-003, FEAR-007), police on foot, defeat and respawn.
3. **KC-15 narrow-lane block** (the only named release blocker in existing work), with lane B's C3k and C3l.
4. **M2 look and way-finding:** lane C's C1 and C2, streetlights, lane D's map, then the UI U1-U7. Then PT-2.
5. **M4 traffic:** choose between lane F's and Codex's traffic first (one survives). Then parked cars and theft.
6. **M5:** E1 objects, then E2 money, then the Kirana adaptation and Mehta Sweets, then deliveries with recipients.
7. **M6 police and combat:** police cars (Mira), pursuit.
8. **M7 homes:** lane H's anchors.
9. **M8 activities:** basketball (decide whether Codex's prototype is the base); the club optional.
10. **M9 release:** Windows, licences, clean machines.

Background research allowed meanwhile: the Mira damage pilot design and the Blender specification (no Blender run without his
window).

**Housekeeping (documentation only, with his approval):**
- `STATUS.md` cut to a pointer to this file;
- the keeper updates the catalogue's build and test fields;
- old branches listed for him to keep or delete;
- `CLAUDE.md`'s Studio rule changed by the keeper to match his laptop-only instruction.

## 6. Decisions waiting for him

1. Approve this file as the one tracker, and the order in section 5.
2. Push the 88 unpushed shared-branch commits (none pushed since 2026-12-23).
3. Laptop-only work:
   - how heavy Unity steps (scene rebuilds, player builds, crash and drive checks) run locally under the heat guard, given the 100 °C
     readings;
   - whether Codex's `Tools/LocalPlay` recompile route is adopted for code-only changes.
4. Traffic: lane F's or Codex's. Basketball and survival: whether Codex's prototypes are the base for M8.
5. The D pilot's condition for the other seven building types, now that phone tests are dropped.
6. Old branches and the 144 pre-existing uncommitted files (groups A-E): keep, archive or remove.
