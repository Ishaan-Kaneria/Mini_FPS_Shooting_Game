# Roadmap v2: Kesar as an open-world action and life-sim demo (draft, 2026-12-23)

Written for Ishaan's approval after his play-test of the jobs build. Nothing in it is built yet, and no rule is changed by it. It
replaces nothing until he approves it: `Docs/ROADMAP.md` stays as it is.

This file sets the order of work and its costs. Five helpers audit the systems (atmosphere, vehicles and police, population, shops
and economy, UI, audio and venues) in `Docs/direction/audit/`; this roadmap builds on their findings and checks the parts it relies on
against the code. This session's own audit covers saves (section 19 of his brief), performance budgets (20), parallel work (21), and the
release window, checkpoints and order of work (23).

Labels used for every feature: **verified** (existing, working, checked in Kesar), **adapt** (exists, works elsewhere, needs work for Kesar),
**partial**, **missing**, **proposed**, **deferred**. A script existing is not a feature working: most "adapt" items work in the old
desert arena scene, not in Kesar.

## 1. Where the project stands (2026-12-23)

- **Kesar, nine tiles (768 x 768 m), verified:**
  - 22 approved building designs on frozen placement ids;
  - streets, footways, terrain and the river;
  - streaming of 256 m tiles with a floating origin;
  - walkers at 8, 16 and 24 per tier, solid, with contact rules;
  - doors;
  - Save v2 with quit and continue (FP1.5);
  - 3 delivery jobs paid in demo credits, through one interaction resolver.
- **Checked:** every save, kill, damage and job test passes. Full checks pass except **KC-15**: in the tightest lane, two citizens
  coming can hold the player for 35.6 s.
- **Not measured: Kesar's real frame rate on the laptop.** All numbers so far are Studio processor time (no graphics) or counts against
  budgets. The rendered frame rate per tier along a route (QA R-08) has never run.
- **What his play-test found:** the technical systems work, but the game isn't enjoyable yet. There is no sound, the navigation is poor,
  the HUD is weak, shops are fake, the population is sparse, and houses, police and traffic are empty. There is no combat and no day or
  night, the sky is wrong, and there is too little to do (`Docs/direction/PLAYTEST_2026-12-23.md`).
- **Elsewhere in the project (the old arena game), working in its own scenes and not in Kesar:**
  - a drivable car with seat view, glass and dents;
  - pooled traffic;
  - wanted stars and police;
  - guns, melee and grab;
  - wounds and ragdolls;
  - civilians that flee;
  - physics props with grab and throw;
  - the Kirana v3 shop (pickup, basket, self-checkout);
  - a minimap.

  None of these run in Kesar. Section 2 lists what each needs.

## 2. Reusable systems and their limits

The helpers' audit files hold the detail per system. This table is the summary the order of work depends on, checked against the code
by this session. The numbers are line counts and dependencies counted in `Assets/Scripts/Runtime/`.

| System | Files | Label | What stands in the way of Kesar |
|---|---|---|---|
| Save v2 | `SaveV2*.cs`, `KesarSave.cs` | verified | see section 19 (new sections, per-save cost) |
| Interaction resolver (E) | `KesarInteract.cs` | verified | only E; Grab and Throw are names with no keys |
| Demo credits | `KesarCredits.cs`, Save v2 `Ledger` | verified | one currency, accounts have no currency field |
| Walkers | `KesarPeople*.cs`, `KesarCitizen.cs` | verified | sparse; processor over budget on High (0.21 vs 0.15 ms); no activities |
| Host authority | `NetSession` | verified (solo host) | Kesar asks it for people and saves; nothing else does yet |
| Drivable car | `DrivableCar.cs` (1,273 lines) | adapt | built around `PlayerMotor`, which Kesar's player also uses |
| Traffic | `TrafficDirector`, `TrafficCar`, `VehicleDriver` | adapt | `TrafficCar` steers on the NavMesh; Kesar has no NavMesh, it has the G3a lane graph |
| Police and stars | `PoliceDirector` (323), `WantedLevel` (66) | adapt | `PoliceDirector` asks `LevelManager` (arena game) |
| Guns, melee | `Weapon` (1,342), `MeleeStrike` (1,072), `MeleeGrapple` | adapt | written against `EnemyAI` targets |
| Health, wounds, ragdoll | `Health`, `Hitbox`, `EnemyWounds`, `RagdollController` | adapt | `Health` reports to `LevelManager`; citizens have no hitboxes |
| Civilians that flee | `Civilian`, `CivilianDirector`, `CivilianLife` | adapt or replace | NavMesh based; Kesar walkers already flee from gunfire they see (FEAR-003) |
| Physics props, grab and throw | `PhysicsProp`, `PropInteractor`, `PropSpec` | adapt | G and F are the main game's bomb and item keys (`ControlSettings.cs:49,53`) |
| Shop flows | `ShopLedger` (568), `KiranaProto*` | adapt | the approved Kirana v3 reference, in its own prototype scene |
| Minimap | `Minimap` (866), `MinimapMarker` | adapt | reads `LevelManager` and `EnemyAI` |
| Lights | `LampSet`, `LightBudget`, `FlickerLight` | adapt | no world clock to switch them; no streetlight placements |
| World clock | Save v2 `Meta.gameDay` | missing | the field exists; nothing advances it in Kesar |
| Sounds | 37 demo sounds in `Docs/demo/audio/` (19 MB) | partial | local only (LFS is full); not wired into Kesar |

## 19. Saves and persistence (this session's audit)

**What Save v2 already has.** It has sections for meta (with `gameDay`), the roster, characters, the ledger, story, jobs, and per region:
buildings, households, doors, containers, furniture and ground items, plus NPCs per region. Every new system in the brief has a field
or section ready, except four, which need new sections:
- vehicles;
- health;
- wanted state;
- entertainment scores.

The `Item` record exists (instance id, item id, owner, count, condition), as do containers per placement and part (WORLD-007).

**Two findings that set how new data is added:**

1. **A build that doesn't know a section name silently drops it.** `SaveV2.Apply` ignores an unknown section, and the next write leaves
   it out. An older build opening a newer save would lose its vehicles or high scores without a word. Only a newer *section version*
   makes an older build open a save read-only. Rule for every new section: raise `SaveV2.SectionVersion` (Save v2's own number, **not**
   `SaveMigration.Version`) in the same change that adds it, so an older build keeps the save and writes nothing. Add a check that fails
   if a section name has no reader.
2. **Every save writes every section.** That costs 26 ms on its own thread today, and the main thread 0.38 ms at worst. Vehicles, moved
   objects, household storage and persistent NPCs will grow it. Before M3, write only sections that changed (the manifest already
   carries a hash per section, so an unchanged section keeps its file). The kill tests must keep passing; they cover every step.

**What gets saved, and what doesn't:**

| Data | Saved | Where |
|---|---|---|
| Player place, health, inventory | yes | `characters/<id>` (health is a new field) |
| Balances, transactions | yes | the ledger, with a currency id per account (section 14) |
| Exchange rates | no: derived from the seed and the game day; only the last update day is saved | `meta` |
| World time | yes: the game day, the real UTC time of the save (so the world can catch up while it was closed, TIME-002, or be recorded as a demo exception) and the world's day length (TIME-001 is a host setting: 2 real hours now, or whatever he approves) | `meta.gameDay` (exists), plus two new `meta` fields |
| Player-owned or moved vehicles | yes | new section `vehicles/<region>`, by entity id |
| Traffic and parked filler cars | no | rebuilt from the street data |
| Household storage, moved objects | yes | `buildings/<region>` containers, furniture, ground (exist) |
| Job progress | yes | `jobs` (exists) |
| High scores | yes | new section `scores` |
| Wanted level | no: stars clear when the game is quit (proposed, his call) | none |
| Criminal records | deferred until the LAW rules are approved | none |
| Residents of occupied houses | yes, as identities with a home | `npcs/<region>` (exists); position and activity come from the schedule, never saved |
| Passers-by | no (PROTOTYPE-002), except one that becomes persistent (NPC-006) | `npcs/<region>` |

**Budget for persistent NPCs** (NPC-006 makes anyone hurt or robbed persistent): a cap per region, and the oldest who are not
important are let go. The number is his decision (a new rule request).

**Unchanged:** `SaveMigration.Version`, the FP1.5 save folder, and his existing saves. Earned demo credits carry over as the first
currency (section 14).

## 20. Performance budgets (this session's audit)

**Frame budgets, per tier (FP1_PLAN, provisional):**

| | Low (phone estimate) | Medium | High (PC) |
|---|---|---|---|
| Frame rate | 30 fps (95 % of frames under 33.3 ms) | 60 fps | 60 fps |
| Draw calls, all / buildings | 150 / 110 | 500 / 400 | 1,500 / 1,000 |
| Triangles, all / buildings | 150k / 70k | 600k / 365k | 1.5M / 1,010k |
| App memory | 1.2 GB | 2.5 GB | 4 GB |
| People at once (his 2026-12-18 decision) | 8 | 16 | 24 |

**Measured so far, Studio processor (editor, shared machine), 2026-12-23:**
- Walkers cost 0.16 ms for 4, 0.50 ms for 16 and 0.83–0.92 ms for 24 (`MeasureKesarPeopleCost`).
- A crowd of 24 with the player pushing through costs 2.27 ms.
- A save takes 0.38 ms of the main thread.
- High's worst case is 1,507,968 triangles, 0.5 % over its budget.

**Proposed new budgets.** Each is a starting number for the benchmark, not adopted until measured and approved.

| Item | Low | Medium | High | Notes |
|---|---|---|---|---|
| Walkers near (L0 full) | 8 | 16 | 24 | his numbers; benchmark 32, 48, 64 on Medium and High before any change |
| Walkers far (L2, cheap mesh, no contact) | 0 | 16 | 32 | the bazaar looks full without the contact cost |
| People indoors (occupied houses, shopkeepers) | 2 | 4 | 6 | only in the building the player is in or at |
| Police on foot | 2 | 4 | 6 | counted inside the walker number at 0 stars; added on top in a pursuit |
| Traffic cars moving | 3 | 6 | 10 | pooled; lane follower, no physics beyond 40 m |
| Parked cars | 8 | 16 | 24 | static meshes until touched |
| Police cars in a pursuit | 1 | 2 | 3 | |
| Live physics props | 10 | 20 | 40 | asleep beyond the interior radius (28 m) |
| Real-time lights | 4 | 8 | 16 | pooled to the nearest lamps; the rest are lit surfaces. Low uses Forward (4 per object), Medium and High Forward+ |
| Shadow-casting lights | 0 | 1 | 2 | besides the sun |
| AI and contact processor time | 1.0 ms | 1.5 ms | 2.0 ms | Studio processor, measured the same way as now |
| Physics | 1.0 ms | 1.5 ms | 2.0 ms | |
| Main thread on a save | 2 ms | 2 ms | 2 ms | the FP1.5 limit, kept |
| Longest stall on a tile load | 50 ms | 33 ms | 33 ms | FP1_PLAN, kept |

**What has to happen before any number goes up:**
- **A rendered baseline on the laptop.** Frame time per tier along a fixed route, on mains, day and night. It needs his approval and
  about 45 minutes of his machine. Without it, every density decision is a guess.
- **The same route on the Studio's processor**, after each milestone. Results go to one table that each milestone report updates.
- **Haze is not culling.** WORLD-009's 156 m visibility saves work only if what lies beyond it isn't drawn (the per-tier draw distance
  already does this for buildings). Every new kind of thing (lamps, cars, police) gets its own draw distance inside the haze edge.

**Known problems carried, never hidden by switching things off:**
- KC-15;
- walker processor cost;
- High's worst-case triangles;
- walk stops (KW-03);
- the stripped Bloom and depth-of-field shaders.

## 21. Parallel work and file ownership (this session's audit)

**The real bottleneck is the Studio, not the agents.** It is one free machine with 4 processors. Jobs run one at a time, and a full
check round takes 77 minutes. Two agents can keep it busy; more agents mostly wait for it. Every Unity scene and generated asset is
rebuilt by one builder at a time.

**Recommended: 3 agents, plus one later for art, plus the rules keeper, which stays as it is.**

| Lane | Groups from the brief | Owns (only this lane edits) | Never edits |
|---|---|---|---|
| **1. Integration** (this session) | A, F, I, J | `KesarPlayer`, `KesarInteract`, `KesarJobs`, `KesarUI`, `KesarSave*`, `KesarCredits`; the new Kesar action map; `FPSKitKesarMain` (the scene builder); shops, objects and storage; HUD, map, audio; the Studio queue | other lanes' new files |
| **2. World look and time** | D | new `KesarClock`, `KesarSky`, the atmosphere shaders, the streetlight generator and its new layer `WorldPlan/layers/lights.json`, the `atmosphere` and `clock` blocks of `WorldSettings.json` | `designs.json`, `perf.json`, the approved buildings, the road generator's output (it adds lights beside it, it doesn't change it) |
| **3. People, vehicles, police and combat** | B, C, E (code) | `KesarPeople*`, `KesarCitizen`, new `KesarTraffic`, `KesarPolice`, `KesarCombat`, `KesarHouseholds`; the adapted car, police and combat files (copies or Kesar wrappers; the arena versions keep working) | the HUD and save files (it asks lane 1) |
| **4. Art, when M2 starts** | C (models), G (club building) | Blender sources for the police uniform, police car and club building under their own approval folders | approved models (`BuildingApproval/*` sources, `KesarSet_v2`, `PatelShop`, vehicles) |
| Testing (H) | | stays in each lane, through `KesarSaveStage`, `KesarPeopleStage` and the `Verify*` checks, plus one full round per milestone run by lane 1 | |
| Economy (E) | | inside lane 1 (the transaction service shares the save and credits files) | |

**Conditions for running in parallel:**
- One branch per lane off this one. Lane 1 merges after each lane's checks pass. Nothing goes into `main` without his approval.
- Shared files, edited only through their owner: `WorldSettings.json` (each lane owns its block), `FPSKitBatch.cs` (each check in its own
  partial file), `kesar-save.sh` (each part in its own file).
- One Studio job at a time, queued through lane 1. A lane never starts a Kesar scene rebuild while another lane's job is running.
- Other sessions' uncommitted files stay untouched (PatelWalk, Blood atlases, the Art/Library sets, approval folders).
- No Blender on the laptop without his go-ahead. Blender isn't set up on the Studio; installing it there is a decision for him (section 11).

## 23. Order of work, release window and checkpoints

### Dependencies (what must exist before what)

```
M0 foundations: Kesar action map, world clock, transaction service, save guards, rendered baseline
 ├─> M1 look and life: atmosphere, sky, day and night, streetlights, denser streets, sounds, map, HUD
 ├─> M2 real shops and deliveries: objects, storage, G and F, shopkeeper, recipient, checkout
 │     └─> M5 homes: residents, activity anchors, household storage (needs M2's objects and storage)
 ├─> M3 vehicles: one car, traffic on the lane graph, drivers, theft (needs M0's input map, M1's clock for density)
 │     └─> M4 combat and police: melee, guns, health, respawn, reactions, police on foot and in cars, stars
 │           (needs M3's cars, M2's impacts from thrown objects; civilian injury needs his rule decisions first)
 ├─> M6 activities: basketball (needs M2's throw), then the arcade club and its 2D game (needs a plot he approves and a building)
 └─> M7 release candidate: menus, release build settings, licence and traffic checks, Windows (needs everything in the demo scope)
```

The police uniform and police car art (lane 4) can start at M1. They need his approval images, not code.

### Milestones

Hours are this session's estimates of agent working time, and of Studio time for the checks (a full round is 77 minutes now). The
calendar assumes 3 lanes and his play-tests within a day or two of each stop. **Each milestone ends at a play-test of his, not a
passing check.**

| Milestone | Contents | Lane | Coding h | Studio h | Calendar |
|---|---|---|---|---|---|
| **M0 Foundations** | Kesar's own action map (E, G, F, sprint and so on; the main game's map untouched); one world clock (`meta.gameDay`, pause, origin shift, host only); the transaction service with a currency id (credits as the first currency, earned credits kept); save guards (section version, write only changed sections); a rendered baseline on the laptop (his approval, about 45 min); the 37 sounds wired behind a setting | 1, 2 | 20 | 4 | 24-31 Dec |
| **M1 Look and life** | atmosphere layers and sky (after he picks from day, sunset, night and dusty-afternoon proposals); smooth day and night; streetlights from the street data with permanent ids; lit signs and windows; walker density by place and hour (benchmarked 16-64 first); minimap and full map; new HUD type and hierarchy | 1, 2, 3 | 70 | 14 | 2-17 Jan |
| **M2 Real shops and deliveries** | object identity with one location; closed fridges and cupboards block access; G carry and drop, F throw with impact events; Mehta Sweets end to end (shopkeeper, fridge, counter); a recipient inside each delivery house; recovery when someone is missing | 1 | 45 | 10 | 6-24 Jan |
| **M3 Vehicles** | one reliable car (enter, drive, brake, reverse, exit safely, views); traffic on the lane graph (left side, junctions, queues, pedestrians); visible drivers; theft with the driver fleeing or resisting; streaming at speed | 3 | 50 | 12 | 13 Jan-3 Feb |
| **M4 Combat and police** | punches, kicks and selected guns; health, defeat, respawn; reactions (fear, flee, cower, stumble, fall, recover); one impact pipeline for hits, props and cars; police on foot and in cars from the start; arcade stars 0-5 with search and escape. **Waits for his rule decisions** (NPC-008, LAW-001..003) | 3, 1 | 70 | 16 | 27 Jan-24 Feb |
| **Art (in parallel)** | police uniform (male, female, ranks) and police car (white and indigo, light bar, siren); approval images; then the club building | 4 | 45 | 4 | 6 Jan-14 Feb |
| **M5 Homes** | 6-10 occupied houses near the streets he walks; 3-7 residents each by FAMILY-001; Mixamo Life clips at furniture anchors; schedules from the clock; nobody in two places | 3 | 40 | 8 | 3-21 Feb |
| **M6 Activities** | the basketball court first (solo: pick up, aim, throw, score); then the arcade club and an original 2D zombie game in a mini-game framework | 1, 4 | 45 | 6 | 10 Feb-7 Mar |
| **M7 Release candidate** | menus; release build settings; packages and debug files out; Bloom and depth of field resolved; traffic and licence checks; Windows build; clean-machine runs | 1 | 25 | 10 | 3-14 Mar |
| **Total** | | | **about 410** | **about 84** | |

The estimates are honest guesses, not measurements. The two with the most risk are M4 (combat in a crowd, against the contact rules)
and M3 (traffic on a lane graph that no car has driven yet).

### The minimum enjoyable first demo

Essential, in this order of cuts (the last is cut first):
1. Free walking with sound, a readable map, a HUD that reads well, and day and night with lit streets.
2. Streets busy where they should be: the bazaar crowded, back lanes moderate.
3. Two or three real shops (Mehta Sweets, Patel Kirana, the chai stall) with shopkeepers, closed fridges and a working counter.
4. The 3 deliveries with real recipients, optional.
5. One drivable car, traffic with drivers, and car theft.
6. Fighting, with reactions, and police from patrol to a 3-star pursuit, escape, defeat and respawn.
7. A few occupied houses with residents doing things.
8. Basketball.

**Deferred to updates after the demo:**
- the arcade club and the 2D game (unless M6 lands early);
- a second currency and exchange counters (the architecture is built in M0 so it's data, not code);
- 4 and 5 stars;
- witnesses, wireless reports, records, prison and the Crime-Data Station (the LAW rules);
- whole-day household schedules for every house;
- NPC conversations and memory, and any LLM work;
- multiplayer play;
- vehicle purchases, property and banking;
- Android;
- new districts.

### His play-test checkpoints

| Stop | After | What he judges |
|---|---|---|
| **PT-0** | M0 visual proposals (renders, no build) | atmosphere and sky for day, sunset, night and dusty afternoon; the HUD and font proposal |
| **PT-1** | M1 | walk Kesar at morning, sunset and night: sound, haze, lights, crowds, map, HUD |
| **PT-2** | M2 | Mehta Sweets: fridge, counter, carry, recipient; one delivery end to end |
| **PT-3** | M3 | drive, traffic, steal a car |
| **PT-4** | M4 | a fight, the reactions, a police pursuit and an escape |
| **PT-5** | M5 and basketball | the homes and the court |
| **PT-6** | M7 | the release candidate, on Linux and Windows |

### Release window

**Proposed: March 2027, not before 14 March**, if every play-test passes at its first try. A realistic window, allowing one rework
after two of the play-tests, is **late March to mid April 2027**. Nothing is published without his approval.

### The paused release-candidate tasks (27-30 December)

| Task | Still matters? |
|---|---|
| Release build settings (no development build, no debug files, no review keys, no counters) | yes, at M7 unchanged |
| Removing `com.unity.pipeline` and `MCPForUnity.Runtime.dll` from builds | yes, at M7 |
| Bloom and depth-of-field shaders stripped | yes, and sooner: M1's look depends on which effects work |
| Sounds behind settings | yes, moved forward to M0 (his point 1) |
| Branding "KESAR — First Shift" | his call: the name may change with the new direction |
| The one KC-15 fix attempt | yes, and sooner: denser crowds in M1 make it worse; at M1 |
| The network traffic check | yes, at M7, and now with vehicles and police added |
| The Windows release build | yes, at M7; a development Windows build after each milestone from M1 |
| The menus | yes, at M7, in the new HUD style from M1 |

## 11. Rule conflicts and decisions needed

The rules keeper's list is the source: `Docs/direction/RULE_CONFLICTS.md` (PROTOTYPE-006, PROTOTYPE-004/005, NPC-008, TIME-001,
LAW-001..003, TIME-002, ECON-004, LIFE-008, and the ones that don't block). This session found these as well. They are sent to
`Docs/rules/REQUESTS.md` where they are rules, and listed here where they are his other decisions:

1. **Walker numbers 8, 16 and 24** are his 2026-12-18 decision, held in `WorldSettings.json`. Benchmarking 32, 48 and 64 is fine.
   Adopting more needs his approval.
2. **Persistent NPCs from combat** (NPC-006): a cap per region and who is let go first (a rule request).
3. **Wanted stars on quitting:** cleared, or saved? Proposed: cleared (a rule request with the arcade stars).
4. **Blender on the Studio:** installing it there is his decision. Otherwise art runs on the laptop only when he says.
5. **The rendered baseline and the visual proposals need his laptop**, about 45 minutes and 30 minutes, at a time he picks.
6. **Venue plots:** any reserved plot shown to him with its purpose before it's used (WORLD-004).
7. **Day length:** compare 30, 45, 60 and 120 minutes in the proposals; TIME-001 stays at 120 until he changes it.

**Built so that both answers work** (the three requests stay open until he decides):
- **Persistent-NPC cap (NPC-006).** The `npcs/<region>` records carry their reasons already. The cap is a setting that defaults to
  none, so "no cap" and "a cap with who is let go first" are both one data change.
- **Wanted stars on quitting.** The stars live in one owner with a save hook that is off by default. Turning it on writes a small
  `wanted` field in `story` and needs no new section.
- **Catch-up while closed (TIME-002).** The clock saves the game day and the real time of the save either way. The catch-up on
  opening is a step that is skipped when the demo exception is chosen, so either answer is a switch, not a rebuild.

## 12. Agents

Three lanes plus a fourth for art from M1 (section 21). More agents would wait on the one Studio.

## 13. Performance risks and how they're handled

| Risk | Handling |
|---|---|
| Kesar's rendered frame rate never measured | M0 baseline on the laptop before any density change |
| Walker processor cost already over on High | far walkers as cheap meshes without contact (L2); contact only within 10 m; benchmark before more |
| Night: many lamps | lit surfaces everywhere, real lights pooled to the nearest 4/8/16, shadows only 0/1/2 |
| Traffic and police cost | pooled, lane-following beyond 40 m, physics only near; counts per tier |
| Save cost grows with objects and NPCs | write only changed sections (before M3) |
| Haze mistaken for culling | each new kind of thing gets its own draw distance inside the haze edge |
| Physics props | asleep beyond 28 m; a live cap per tier |
| KC-15 worse in denser crowds | the one fix attempt moved to M1, collision stays on |
| A heavy check hidden by switching something off | never; anything a player would notice is said plainly in the report |

## 14-18. Strategies (to be checked against the helper audits)

- **14. Currencies.** One transaction service owns every money movement:
  - Each account and transaction carries a currency id, and amounts are whole minor units (`long`).
  - Currencies are data: id, name, symbol, precision, region, and rate bounds. No names are chosen without him.
  - Rates are a bounded random walk from the world seed, updated once per game day, so they're reproducible offline and never saved
    beyond their last update day.
  - Exchange rounds in the counter's favour and charges a spread, and a test proves that a round trip never gains.
  - Every transaction id is used once (as job payments already are).
  - Demo credits become the first currency; existing balances read as it.
  - Checked against `SHOPS_OBJECTS_ECONOMY.md` when it lands.
- **15. Households.**
  - Residents are permanent NPC records with a home slot.
  - Their activity at any hour comes from a schedule and the clock, never saved.
  - Only the house the player is in or at runs in full.
  - Anchors (sofa, bed, stove, counter) are stored by placement and part id.
  - One record means one place: the schedule service is the only thing that puts a resident somewhere.
  - Checked against `POPULATION_HOUSEHOLDS.md`.
- **16. Police and traffic.**
  - Traffic follows the G3a lane graph, with a pooled set of cars near the player and seated drivers.
  - Police cars are traffic cars with a role.
  - The arena's `PoliceDirector` and `WantedLevel` are adapted behind a Kesar director that doesn't need `LevelManager`.
  - Checked against `VEHICLES_COMBAT_POLICE.md`.
- **17. Objects and storage, in order:**
  1. the Kesar action map;
  2. item identity with one location;
  3. closed doors block access;
  4. Mehta Sweets' fridge;
  5. carrying and dropping without passing through walls;
  6. throwing with impact events;
  7. household storage;
  8. vehicle boots.

  Streaming, save and origin-shift tests at each step. This follows `Docs/OBJECT_INTERACTION_AND_STORAGE.md` and will be checked
  against `SHOPS_OBJECTS_ECONOMY.md`.
- **18. Visual direction:** atmosphere, sky, HUD and night city. To be written from `ATMOSPHERE_CLOCK_LIGHTS.md` and
  `UI_AUDIO_VENUES.md`.

## Helper audit areas (placeholders until their files are committed)

- Atmosphere, clock and lights: `Docs/direction/audit/ATMOSPHERE_CLOCK_LIGHTS.md`, pending.
- Vehicles, combat and police: `Docs/direction/audit/VEHICLES_COMBAT_POLICE.md`, pending.
- Population and households: `Docs/direction/audit/POPULATION_HOUSEHOLDS.md`, pending.
- Shops, objects and economy: `Docs/direction/audit/SHOPS_OBJECTS_ECONOMY.md`, pending.
- UI, audio and venues: `Docs/direction/audit/UI_AUDIO_VENUES.md`, pending.
