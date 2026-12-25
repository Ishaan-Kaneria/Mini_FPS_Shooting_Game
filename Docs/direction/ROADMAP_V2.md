# Roadmap v2: Kesar as an open-world action and life-sim demo (revision 2, 2026-12-23)

Revised for Ishaan after his decisions on the first version. Decisions 1-5 are in the catalogue (b0d07b54); decisions 6-12 are in
this file. **Nothing is built until he approves this revision. M0 starts only after that.** `Docs/ROADMAP.md` is not replaced until then.

**Sources:**
- this session's own audit of saves, performance, parallel work, the calendar and the checkpoints;
- five helper audits, each checked against the code where this roadmap relies on it:
  - `audit/ATMOSPHERE_CLOCK_LIGHTS.md`;
  - `audit/SHOPS_OBJECTS_ECONOMY.md`;
  - `audit/UI_AUDIO_VENUES.md`;
  - `audit/POPULATION_HOUSEHOLDS.md`;
  - `audit/VEHICLES_COMBAT_POLICE.md`;
- the rules keeper's `RULE_CONFLICTS.md`.

**Labels:**
- **verified:** exists, works and is checked in Kesar.
- **adapt:** exists elsewhere, needs work for Kesar.
- **partial.**
- **missing.**
- **proposed.**
- **deferred.**

A script existing is not a working feature. Almost every "adapt" item works only in the old desert arena.

**Every hour and date here is an estimate, not a measurement.** The only measured numbers are labelled "measured", with their source.

## 0. What changed since the first version

| His decision | Effect here |
|---|---|
| 1-5: PROTOTYPE-006 r3, NPC-008 r3, NPC-009, TIME-001 r3, TIME-004, option A, POLICE-008 | vehicles, combat, police and entertainment are now in scope. Civilian injury follows NPC-009. The clock defaults to 60 min a day and stops while the game is closed. Stars start only from an incident the LAW rules record |
| 6: audio | M0 starts with an investigation of the whole sound path, then the 37 sounds, then a sound checklist for his next play (section 3) |
| 7: vehicles and streaming | before any traffic, a proof that a moving car can't fall through unloaded roads, with predictive loading and a test matrix (section 16) |
| 8: police car | Mira isn't picked. A comparison of every approved and proposed car comes first, and he chooses (section 16) |
| 9: hours | the gap between the figures is explained line by line (section 8); there are three calendars (section 10) |
| 10: earlier play-tests | a new **M1 Action** milestone, playable on its own: car, weapon, reactions, basic police, health and respawn. It comes before households, entertainment and the economy (section 5) |
| 11: performance | measure before expanding; every budget is a setting; measured processor time is kept apart from estimated GPU time (section 20) |
| 12: this revision | all of the above, plus risks with fallbacks (section 13) |

## 1. Where the project stands

- **Verified in Kesar (nine tiles, 768 x 768 m):**
  - 22 approved designs on frozen placement ids;
  - streets, terrain and the river;
  - 256 m tile streaming with a floating origin;
  - solid walkers at 8, 16 and 24 per tier;
  - doors;
  - Save v2 with quit and continue;
  - 3 delivery jobs through one interaction resolver (E).
- **Checks:** every save, kill, damage and job test passes. Full checks pass except KC-15 (the tightest lane holds the player
  35.6 s).
- **Never measured:** Kesar's rendered frame rate, by day or by night.
- **His verdict on the jobs build:** the technical delivery works; the game isn't enjoyable yet (23 points,
  `PLAYTEST_2026-12-23.md`).
- **Desert-only systems:** the arena game's car, traffic, police, stars, guns, melee, wounds, ragdolls, props, Kirana v3 shop and
  minimap run only in the desert. The Kesar player is built without weapons or Health (`FPSKitKesarMain.cs:134`).

## 2. Reusable systems and their limits

| System | Label | What stands in the way (where checked) |
|---|---|---|
| Save v2 (`SaveV2*`, `KesarSave`) | verified | an older build silently drops a section or field it doesn't know; every save writes every section (section 19) |
| Interaction resolver (`KesarInteract`) | verified | E only; Grab and Throw are names with no keys |
| Demo credits (`KesarCredits`) | verified | one currency; `Ledger.Apply` has no currency or balance check |
| Walkers (`KesarPeople*`, `KesarCitizen`) | verified | one city-wide cap over 146-240 m, so about 10 are near the player on Medium; nobody indoors; no Health |
| Host authority (`NetSession`) | verified (solo) | asked by people and saves only |
| World clock (`GameClock`, `meta.gameDay`) | partial | reads TIME-001; nothing advances it in Kesar; pause sets the time scale to 0 (`KesarPlayer.cs:100`) |
| Haze (`AtmosphericVisibility`) | partial | bands scale with the radius (`:43`), so on Medium the haze starts at about 51 m; the sky above 15 degrees is untouched |
| Post effects | partial | Bloom and depth of field stripped; whether post-processing runs in the player at all is unchecked |
| Lights (`LampSet`, `LightBudget`) | adapt | no streetlight placements; the road and ground shaders take no extra lights |
| Sound | missing in Kesar | no Kesar script plays sound; the 37 demo WAVs were never imported |
| Minimap | adapt | reads `LevelManager` and `EnemyAI`; breaks with streaming |
| Shop flows (`ShopLedger`, `KiranaProto*`) | adapt | its own save, cash, clock and keys. Kesar bakes goods into static meshes with no colliders (`FPSKitKesarNew.cs:107,122`) |
| Physics props | adapt | G and F are the main game's bomb and item keys (`ControlSettings.cs:49,53`) |
| Drivable car (`DrivableCar`) | adapt | takes E itself; assumes right-hand traffic and a left-hand-drive seat in about 8 places; street collision streams out under a moving car; the streamer doesn't hold a driver (`WorldStreamer.cs:233-237`) |
| Traffic | adapt | NavMesh steering; the G3a lane graph (78 lanes, 140 turns, 16 junctions) exists only in git-ignored `Build/WorldGen/g3a`; police appear in view (`TrafficDirector.cs:199`) |
| Police and stars | adapt | officers from `LevelManager.SpawnOutsider`; stars with no witness (against POLICE-008) |
| Guns, melee, wounds, ragdoll | adapt | written against `EnemyAI` and `Health`; walkers aren't on the layers the code looks for |
| Life clips (Mixamo) | partial | some duplicated or missing; furniture has no anchors (merged in the FBX) |
| Venues | missing | the builder refuses a design on an empty plot (`FPSKitKesar.cs:125`) |

## 3. Sound first (his decision 6)

He can't confirm hearing footsteps or menu clicks, so the path is checked end to end before anything is wired:
1. **In the build:** an `AudioListener` on the camera; `AudioSource`s present and playing; the mixer and its groups; the volume
   settings (saved values, mute); the audio settings in `ProjectSettings` (a disabled audio setting silences everything); the
   clips that are actually imported.
2. **On Ubuntu:** the output device and the sound server (PipeWire or PulseAudio), and the player log's audio lines.
3. **The launcher:** `Play_Kesar.sh` sets `HOME`, `XDG_CONFIG_HOME` and `XDG_DATA_HOME` to the game's own folder. The sound
   client's per-user settings and authentication normally live under `~/.config` and can be missed there. This is a likely
   cause to test, not a finding: run once with and once without the redirect.
4. **Then:** reuse Audio v2 and the 37 demo sounds. They're made by the committed `Docs/demo/audio/make_demo_audio.py` from
   another session's untracked `VehicleApproval/KesarVehicles_v1/Audio_v2/`. Either commit the WAVs through LFS (it's full: his
   decision) or keep them local, backed up, and copied in by the build step.
5. **Last:** a written sound checklist for his next play: each sound, where to hear it, and what it should sound like.

## 4. Dependencies

```
M0 Foundations: sound, post-effects check, Kesar keys, clock (60 min, stops when closed), save guards, baselines
 ├─ M1 Action (PT-1a, PT-1b): streaming proof, one car, Health, melee + one gun, reactions, respawn, basic police
 │   ├─ M4 Traffic and theft: parked cars, lane-graph traffic with drivers, theft
 │   │   └─ M6 Full police and combat: police cars, 3-5 stars, out-of-view reinforcements, guns, wounds, ragdolls
 │   └─ (M1 needs none of: households, entertainment, the economy)
 ├─ M2 Look, time, way-finding: atmosphere, sky by hour, streetlights, HUD type, map
 │   └─ M3 Busier streets: benchmark 16-64, cost levels, density, KC-15 attempt
 ├─ M5 Shops, objects, deliveries, money service (needs LIFE-008 decided; the money rules are decided)
 │   └─ M7 Homes: residents, anchors, indoor life; recipients become residents
 ├─ M8 Activities: basketball (needs M5's throw); the club optional
 └─ M9 Release candidate
Art (his approval): police car comparison and livery, officer outfit, club building
```

**Why M1 can come before households, entertainment and the economy:**
- The car, combat and police need only M0: the keys, the streaming hold, Health and the clock.
- Defeat costs nothing until its cost is decided (still open).
- Police use the approved citizen bodies as temporary officers (allowed by his decision 10).
- Stars follow POLICE-008 with a minimal LAW-001 witness check.

The one open question for M1 is how far police see beyond 10 m. It's a data value, so M1 starts with a placeholder he can change.

## 5. Milestones

**Each ends at a play-test of his.** Coding h are agent hours. Studio h are wall time on the free 4-processor Studio (warm Library;
one job at a time). The full line-item list is in section 8.

| | Milestone | Contents | Coding h | Studio h | His stop |
|---|---|---|---|---|---|
| **M0** | Foundations and sound | the sound path checked and wired, with the sound checklist; post-effects check; Kesar action profile (Grab, Throw, PutBack at the end of `GameAction`, no default key, bound only in Kesar's copy; the main game is unchanged); clock with TIME-001 r3 and TIME-004; save guards; baselines (Studio processor route, and a rendered laptop route at his time) | 31-50 | 7.5-10.5 | PT-0: mock-ups and sound checklist |
| **M1** | **Action** | vehicles stage 0 (lane graph as data, layers, streaming hold); **predictive loading and the streaming test matrix**; one reliable car (right-hand drive, left-hand traffic, safe exit, views); Health for player and walkers (NPC-009); punch, kick and one gun; reactions (fear, flee, cower, stumble, fall, recover); defeat and respawn; officers on foot from approved bodies, LAW-001 witnesses, POLICE-002 sight, stars 1-2 (POLICE-008), search and cool-down | 101-153 | 20-30 | **PT-1a** car and streaming; **PT-1b** fight, reactions, police, respawn |
| **M2** | Look, time, way-finding | haze, sky, dust; sun, moon and ambient from the clock; about 240 streetlights with an id ledger; HUD typography; the map (minimap, route line, full map). Optional: room lamps and lit windows per type | 85-136 | 10-15.5 | PT-2: morning, sunset, night |
| **M3** | Busier streets | benchmark 16-64 first; cost levels; density by place and hour; the KC-15 attempt | 32-50 | 7-9.5 | PT-3: crowds and frame rate |
| **M4** | Traffic and theft | parked cars; traffic on the lane graph with drivers, junctions and queues; theft (driver flees or resists, no duplicate owner) | 57-83 | 11-17 | PT-4 |
| **M5** | Shops, objects, deliveries | money service with Kesar's currency (ECON-005..008; demo credits retired after a save backup, ECON-004 r3); item ids with one location; Mehta Sweets end to end; home storage; G grab and place, F throw with impact events; physical parcel and recipients (temporary figures until M7) | 135-213 | 20-28 | PT-5 |
| **M6** | Full police and combat | police cars (after his comparison choice), pursuit to 5 stars, reinforcements never in view; guns, wounds, ragdolls | 58-90 | 9-14 | PT-6 |
| **M7** | Homes | anchors, 12 homes and 4 shopkeepers, indoor activities, recipients as residents, clips, hour curves | 57-88 | 10-14 | PT-7 |
| **M8** | Activities | mini-game framework and solo basketball; optional: the club and a 2D zombie game | 70-122 (31-51 without the club) | 8.5-11 | PT-8 |
| **M9** | Release candidate | menus; release settings; packages and debug files out; licence re-audit; traffic check; Windows and Linux; clean machines | 25-35 | 10 | PT-9 |
| | **All** | | **651-1,020** | **113-160** | |
| | **Minimum public demo** (no club, no lit windows) | | **604-935** | **108-153** | |

**M2 addition (Ishaan 2026-12-24, given to lane A): dashboard restoration and main-menu integration.** An audit of the existing
futuristic UI and dashboard (EXISTING_SYSTEMS.md classes: reuse, adapt, replace, obsolete only with his approval), then a main menu,
dashboard and HUD design shown to him for approval, then integration into the Kesar build. Part of M2 (it sits with HUD typography and
the map); it moves to its own milestone if he prefers. Hours to be estimated after the audit. No Studio time before PT-1a.

Art, besides coding, is about 26-48 h: the officer outfit, the police livery and the ragdoll set-up. The club building is part of
its coding line.

## 6. The minimum public demo, and what is optional

**Minimum public demo.** PROTOTYPE-006 r3 scope, nine tiles:
- free exploration with sound, a map and a legible HUD;
- day and night with streetlights;
- busy streets;
- combat with reactions, health and respawn;
- one car type plus parked cars, traffic and theft;
- police patrol and pursuit;
- Mehta Sweets and the objects and storage it needs;
- the 3 deliveries with recipients, optional to play;
- 12 occupied homes and 4 shopkeepers;
- solo basketball.

**Optional for the demo:**
- the club and its 2D game;
- room lamps and lit windows;
- a second working shop (Patel Kirana);
- stars 4-5 if late (3 is the fallback);
- more car types.

**Deferred after the demo:**
- a second currency, rate fluctuation, the exchange counter (the service is built for them, so they're data);
- records, arrest and prison, the Crime-Data Station;
- whole-day schedules for every house;
- NPC conversation and memory; any LLM;
- vehicle boots, NPC inventories, theft of stored items;
- co-op play; purchases of vehicles and property; banking;
- Android; new districts.

## 7. Agents and file ownership

Four code lanes plus art, and the rules keeper as now. The free Studio runs one job at a time, so more lanes would wait.

| Lane | Owns | Starts |
|---|---|---|
| **1. Integration** (this session) | `KesarPlayer`, `KesarInteract`, `KesarJobs`, `KesarUI`, `KesarSave*`, `KesarCredits`, money, items, shops, storage, the map, audio, `FPSKitKesarMain`, the Studio queue, M9 | M0 |
| **2. World look and activities** | `KesarClock`, `KesarSky`, the atmosphere shaders, the streetlight generator and `WorldPlan/layers/lights.json`, the `atmosphere` and `clock` blocks of `WorldSettings.json`; later the mini-game framework, basketball, the club | M0 (clock), M2 |
| **3. Vehicles** | Kesar wrappers or copies of the car, traffic, theft and police-car code; the lane graph TextAsset from the G3a generator; predictive loading (with lane 1 for `WorldStreamer`) | M1 |
| **4. People, combat and police on foot** | `KesarPeople*`, `KesarCitizen`, Health for walkers, combat in Kesar, officers, stars, households | M1 |
| Art (Blender, when he allows it) | the car comparison sheet, the police livery, the officer outfit, the club building, each in its own approval folder | M1 |

**Working rules:**
- One branch per lane off this branch. Lane 1 merges after each lane's checks pass. Nothing goes into `main` without his approval.
- Shared files are edited only through their owner: `WorldSettings.json` (each lane its own block), `FPSKitBatch.cs` (each check in
  its own partial file), `kesar-save.sh` (each part in its own file), `WorldStreamer.cs` (lane 1).
- Only one lane rebuilds the Kesar scene at a time.
- The desert arena's car, traffic and police keep their behaviour and checks: Kesar gets wrappers or copies.
- Other sessions' uncommitted files stay untouched.

Testing (group H) stays in each lane, through the stage tests and `Verify*` checks. Lane 1 runs one full round per milestone.

## 8. The hours, and why the figures differ (his decision 9)

| Figure | What it was | Coding h | Studio h |
|---|---|---|---|
| First draft | written before any audit existed, from this session's guesses per milestone | about 410 | about 84 |
| "450-750 / 75-115" (his comparison) | an arithmetic error in the rules keeper's summary to him, not a figure from the audit files (the keeper confirmed this). The figures in the keeper's summaries add up to about 568-896 and 89-131; they are lower than the audits' tables because the summaries named only some of each audit's blocks | ~~450-750~~ | ~~75-115~~ |
| The five audits' own step tables, added up | atmosphere 58-90, shops and money 146-232, UI, audio and venues 118-199, population and homes 105-170, vehicles, combat and police 200-305 | **627-996** | **99-145** |
| This roadmap | the audits' steps, with overlaps removed, deferred items taken out, and the work no audit covered added | **651-1,020** | **113-160** |

**Why the first draft was low** (draft against audits):
- vehicles and police: 120 against 200-305;
- people and homes: 40 against 105-170;
- shops, objects and money: 45 against 146-232;
- the map and HUD were put at a few hours in the draft, and are 37-61 in the UI audit.

**From the audits to this roadmap:**
- **Added (+53 to +82 coding):**
  - the vehicle streaming proof and test matrix (10-16, his decision 7);
  - save guards (6-10);
  - baselines (2-4);
  - the sound path investigation (1-2);
  - the KC-15 attempt (6-10);
  - the car comparison sheet (3-5);
  - the release candidate (25-35).
- **Removed as duplicates (-11 to -17):**
  - the shop till, counted in both the money wire-up and the shop (-3 to -5);
  - the police officer prefabs, counted in both the population audit (P9, 6-10) and the vehicles audit's stage 6;
  - the clock, simpler with TIME-004 (-2).
- **Moved to art (-16 to -30):** the officer outfit (population P8), now outside coding.
- **Deferred (-4 to -8):** rate fluctuation (money M3).

**Assumptions:**
- an agent lane works about 6 productive hours a day (expected), and less on days spent waiting for the Studio or him;
- the Studio is up and warm;
- no cold rebuild (a cold one costs about 55 min);
- the rule decisions still open come before the milestone that needs them.

**Line items** (coding h, Studio h; source in brackets):

| Item | Coding | Studio |
|---|---|---|
| M0 sound path, S1-S5, checklist [UI audit + this session] | 12-18 | 3-4 |
| M0 post-effects check A0 [atmosphere] | 1-2 | 0.5-1 |
| M0 Kesar action profile O2 [shops] | 4-6 | 0.5 |
| M0 clock B1 with TIME-004 [atmosphere] | 6-10 | 1.5-2 |
| M0 save guards [this session] | 6-10 | 1-2 |
| M0 baselines [this session] | 2-4 | 1 |
| M1 vehicles stage 0 [vehicles] | 14-20 | 3-4 |
| M1 predictive loading and test matrix [his decision 7] | 10-16 | 4-6 |
| M1 one car, stage 1 [vehicles] | 22-32 | 4-6 |
| M1 action core: Health, melee, one gun, reactions, respawn [vehicles stage 5, part] | 30-45 | 5-8 |
| M1 basic police on foot, stars 1-2 [vehicles stages 6-7, part] | 25-40 | 4-6 |
| M2 haze, sky, dust, post effects [atmosphere] | 16-25 | 2-3.5 |
| M2 sun, moon, ambient [atmosphere] | 6-10 | 1 |
| M2 streetlights C1-C2 [atmosphere] | 18-26 | 3-5 |
| M2 room lamps and lit windows, optional [atmosphere] | 8-14 | 1-2 |
| M2 HUD typography [UI audit] | 8-14 | 0 |
| M2 map [UI audit] | 29-47 | 3-4 |
| M3 benchmark, cost levels, density [population] | 26-40 | 5-7.5 |
| M3 KC-15 attempt [this session] | 6-10 | 2 |
| M4 parked cars, traffic, theft [vehicles stages 2-4] | 57-83 | 11-17 |
| M5 money service with one currency [shops] | 27-41 | 4 |
| M5 item ids O1 [shops] | 8-12 | 1 |
| M5 Mehta Sweets S1-S7 [shops] | 38-60 | 6-9 |
| M5 home storage O4 [shops] | 8-12 | 1-2 |
| M5 hand O5 [shops] | 12-20 | 2-3 |
| M5 parcel and delivery O6 [shops] | 42-68 | 6-9 |
| M6 rest of combat [vehicles stage 5, rest] | 15-25 | 3-4 |
| M6 police cars, 3-5 stars [vehicles stages 6-7, rest] | 40-60 | 6-10 |
| M6 car comparison sheet [his decision 8] | 3-5 | 0 |
| M7 homes P3-P7, P10 [population] | 57-88 | 10-14 |
| M8 framework and basketball [UI audit] | 31-51 | 4.5-6 |
| M8 club and 2D game, optional [UI audit] | 39-71 | 4-5 |
| M9 release candidate [this session] | 25-35 | 10 |

## 9. Studio and laptop

**Studio:** 113-160 h on one free machine, one job at a time. That's realistic at 6-12 useful hours a day, after restarts, sleeps
and reruns, so it isn't the limit unless the Studio is down. **The Studio needs him to start it after it stops.** That is the
largest outside delay, and the conservative calendar allows for it.

**Laptop, only at his times:**
- the rendered baseline (about 45 min);
- mock-up checks;
- the shop export (about 30 min);
- the shop trip (about 1 h);
- a night walk per tier (1-2 h);
- driving feel (1 h).

## 10. Three calendars (start 28 December 2026)

Each is the longest of four limits: total work across the lanes, the critical path (M0 → M1 → M4 → M6 → M9, on about 1.5 lanes),
Studio time, and his play-test turnaround.

| | Optimistic | Expected | Conservative |
|---|---|---|---|
| Coding hours used | low end, 604 | middle, 770 | high end, 935 |
| Hours per lane per day, lanes | 8, 4 | 6, 4 | 4, 3 |
| Integration and failed-test buffer | 10 % | 20 % | 35 % |
| Studio useful hours a day | 12 | 9 | 6 (restarts, sleeps, licence trouble) |
| His turnaround per stop, rework rounds | 1 day, none | 2 days, 2 of about 4 days | 4 days, 4 of about 4 days |
| Critical path | about 25 days | about 46 days | about 92 days |
| Total work across lanes | about 21 days | about 38 days | about 105 days |
| His stops and rework | about 5 days | about 18 days | about 35 days |
| **Release candidate ready** | **late January 2027** | **early March 2027** | **mid May 2027** |
| **Public release** (after his RC play-test and fixes) | **mid February** | **mid March to early April** | **June 2027** |

The optimistic column needs every decision on time, every play-test passed first time, and no Studio trouble; it's unlikely. The
expected column is the one to plan by. A licence problem (for example Survivalist, or a car pack flagged in `LICENSES.md`) can add
1-2 weeks to any column. Nothing is published without his approval.

## 11. Rules and decisions

**Decided by him (in the catalogue, b0d07b54 and 6697b257):**
- PROTOTYPE-006 r3 (the demo scope);
- NPC-008 r3: contact stays harmless; walking gives a reaction only, a sprint a stagger or fall;
- NPC-009 (combat, weapons, forceful objects and vehicles can injure; the three kinds kept apart);
- TIME-001 r3 (60 min, presets 30/45/60/120, one clock for all);
- TIME-004 (the clock stops while closed; `lastSeenUtc` kept);
- LAW-001..009 and POLICE-001..004 into the demo unchanged;
- POLICE-008 (stars only from recorded incidents; escape clears stars, never history; reinforcements never in view);
- ECON-004 r3 (demo credits retired, with no conversion value, when the regional economy arrives; Kesar saves backed up first) and
  ECON-005..008 (regional currencies in data, several balances at once, offline rates on the clock, a start at zero). This is a
  design decision only: nothing is reset now.

**Still open, and what each blocks:**

| Open | Blocks | If late |
|---|---|---|
| How far police see beyond 10 m (POLICE-002) | M1 basic police | a placeholder value in data, changed when he decides |
| LIFE-008 revision (recipient inside, doorstep fallback) | M5 delivery hand-over | the doorstep hand-over stays as it is |
| The defeat cost, and rewards for the arcade and the court (ECON-004 r3 and ECON-005..008 settle the money itself) | the M1 defeat cost, M8 rewards | the defeat cost is 0; no rewards |
| Currency names, symbols, rates and bounds (ECON-005, ECON-007) | M5 display only | placeholder names in data, marked provisional |
| REQUESTS 1: NPC-006 persistence cap | M1 / M6 save size | no cap, measured |
| REQUESTS 2: stars on quitting | M1 | cleared on quitting (a switch) |
| WORLD-009 bands | M2 | the mock-ups decide it |

**His other choices** (from the audits; each is needed only by its milestone):
- *Look:* the dusty ochre-grey sky; no bloom with glow cards; lamp colours by street class; night lights 0, 12 and 24; the start
  hour.
- *HUD and map:* a pixel face for headings, a legible body face; north-up or heading-up; M for the map.
- *Sound:* commit the WAVs through LFS, or keep them local.
- *Keys:* G and F in Kesar only; where put-back goes once R reloads.
- *Shops:* Mehta Sweets first; shopkeeper, self-checkout or both; one kaju katli product.
- *People:* a density model under per-tier budgets after the benchmark; walkers kept out of lanes under 1.22 m; the 12 homes and
  4 keepers; anchor export by laptop Blender, or a repack of frozen designs.
- *Clips:* Mixamo login or mocap; licences.
- *Police:* the outfit mood board; **the car from the comparison**; light colours; give-way or signals at the 19 signal crossings.
- *Placements:* kerbside parking as new placements; the Crime-Data Station in the nine tiles or not; venue plots (court
  SLT-001624; club SLT-000011, SLT-000054, SLT-001629 or SLT-001636).
- *Activities:* the world during a mini-game; rewards and caps.
- *Money:* currency names, symbols, digits; 1 credit = 1 major unit of which currency.
- *Machines:* laptop sessions as in section 9; Blender on the Studio or not.

## 12. Agents

See section 7: four code lanes plus art. Lanes 3 and 4 both start at M1 for the action checkpoint. They are the vehicles audit's
"at most two agents" for vehicles and combat, and they join at the stars.

## 13. Risks and fallbacks

| Risk | Fallback |
|---|---|
| A car falls through or outruns streaming | the car is held at an unloaded tile edge (never let through); road collision always loaded; top speed lowered per tier until the 2x margin holds |
| No GPU numbers; night is the biggest unknown | measure on the laptop before adopting lights; Low stays emissive-only; fewer real lights per tier (settings) |
| Walker processor cost already over on High | cheap far walkers without contact; counts stay at 8/16/24 until the benchmark and his approval |
| Combat in a crowd fights the contact rules | the three contact kinds kept apart (NPC-009); combat targets only those in the fight; contact tests unchanged |
| Traffic on an undriven lane graph | start with parked cars and one route; give-way only if signals are late |
| Police and stars feel unfair | stars from recorded incidents only (POLICE-008); placeholder sight range tuned at PT-1b |
| The shop rebuild touches approved designs' export | per type only, his approval first; Patel Kirana's cooler locking is the fallback shop |
| LFS full for sounds or new models | local files with `Tools/backup-untracked.sh`, copied in by the build step |
| Licence trouble (car packs, Survivalist, Mixamo) | approved own models only (the project cars, Mira and Rivan after approval); licence check before a pack enters a build |
| The Studio down or asleep | work continues on local compile checks; queued Studio jobs; the conservative calendar allows it |
| Studio restarts lose tools | the runner's reinstall steps (rsync etc.), as now |
| KC-15 worse with denser crowds | the attempt in M3, collision on, test unchanged; if unresolved, job routes avoid that lane |
| A check passes because something was switched off | never; anything a player would notice is said plainly in the report |

## 14. Multiple currencies

From the shops audit, section 5. Built in M5 with one currency; more currencies are data.
- **One `Money` service** over the Save v2 ledger: purchases, payments, transfers, exchange, refunds, validation, and refusal of a
  repeated id.
- **Amounts** in whole minor units (`long`). **Currencies** are data: id, name, symbol, digits, region, bounds and volatility; no
  names are chosen without him.
- **Rates** follow a bounded, seeded walk once per game day, from the one clock (TIME-001). Nothing moves while the game is closed
  (TIME-004).
- **Exchange** always rounds in the counter's favour, with a spread; a property test proves no round trip gains.
- **Today's demo credits are retired** when the regional economy arrives in M5 (ECON-004 r3, retired in the same change). They have
  no conversion value, and every balance starts at zero (ECON-008: the first paid work needs no money upfront). Kesar saves are
  backed up before that migration. The main game's saves, its coins (Wallet) and unrelated progress are untouched.
- **ECON-005 to ECON-007:** currencies are defined in data, and the local currency is the one where the player stands (only Kesar's
  at first). Several balances are kept at once: travel never converts or deletes one. Wages, fines, shops and missions pay in the
  local currency. Rates move offline on the world clock at simulation intervals, stay in bounds, are saved, and stay frozen while the
  demo is closed (TIME-004).
- **Save:** the ledger section's version is raised; the ledger, jobs and shops sections form one repair group.
  `SaveMigration.Version` is untouched.

## 15. Occupied households

From the population audit, section 5.
- **The demo occupies 12 homes and 4 shopkeepers on the route:** the player's home, the three recipients, the Patel family and the
  chai stall among them.
- **Residents** are permanent records with a home slot. Their activity comes from the clock and a schedule, never saved.
- **Only the building the player is in, or at, runs in full.** Anchors are stored by placement and part id.
- **One record is one place:** nobody is home and at work at once.
- Ready for conversations and memory later. No LLM.

## 16. Vehicles, police cars and streaming (his decisions 7 and 8)

**Streaming proof, before any traffic (M1):**
- **Predictive loading.** Tiles are asked for ahead of the car from its direction and speed and the **measured** tile-load time.
  Road collision and ground come first, buildings after.
- **No falling through.** Road and land collision never stream out under a car. The streamer holds a car at the edge of a tile
  that isn't ready (today it holds only a walker, `WorldStreamer.cs:233-237`).
- **True coordinates** for routes, stop points and crime positions. Bodies are moved with their velocity kept through an origin
  shift.
- **Test matrix, on the Studio**, at 15, 30 and 60 fps, up to the car's top speed:
  - stop;
  - reverse;
  - sharp turns;
  - every internal tile edge, both ways;
  - a forced origin shift.
- **Pass when:**
  - no fall, and wheels grounded;
  - speed changes under 0.5 m/s and yaw jumps under 1 degree at a shift;
  - no rescues;
  - an exact save and continue afterwards;
  - a loading margin of at least 2x on Low.
- Kesar uses left-hand traffic and right-hand-drive cars. **The old desert traffic is not changed.**

**The police car (his decision 8).** Mira isn't picked. A comparison sheet goes to him first, covering every approved and proposed
car:
- the project's own models: `Assets/Models/Cars/` Saloon, OldSaloon, Hatch, OffRoader, Pickup, Minibus;
- the review copies Mira and Rivan in `VehicleApproval/KesarVehicles_v1`, another session's, untracked. Their README cites
  Chevrolet Cruze photo references for Mira. Rivan, the sport saloon, is presumably the BMW-inspired one he names; its README doesn't
  say;
- the store packs: the Tourung Chev, RealisticMobileCars RMCar26 and SportCar. `LICENSES.md` flags Chev's and RMCar26's terms as
  unverified.

Each car is compared on:
- quality;
- cost (triangles per level of detail, draw calls, measured where the review measured it);
- interior;
- opening doors;
- seating (a right-hand-drive seat, a passenger);
- markers (seat eye, exits, boot);
- licence;
- fit with the gameplay (four doors for officers, a light bar).

In-game designs stay original with no brand marks. The sheet is made from the existing review pictures and measurements, with no
new render run, and he chooses.

**Traffic (M4):** pooled cars on the lane graph, seated drivers, junctions, queues, stopping for people. Police cars are traffic
cars with a role and a livery, never spawned in view.

## 17. Physical objects and storage, in order

1. O2: the Kesar keys (M0).
2. O1: item ids with one location.
3. O3: one working shop. A closed fridge blocks access; goods are linked to the cooler door in the export.
4. O4: home storage.
5. O5: G and F, never through walls, with impact events (NPC-009 force rules).
6. O6: the parcel and recipients.
7. O7-O8 deferred.

Streaming, save, kill and origin-shift tests come with each step.

## 18. Visual direction (shown to him before it's adopted)

- **Haze:** near bands fixed in metres on every tier; clear to about 30 m, warm sand haze from 30-80 m, stronger and less saturated
  to the edge; landmark silhouettes always on; height-weighted dust; less indoors; no visible edge; a few local dust puffs.
- **Sky:** dusty ochre-grey by day with a warm horizon; amber sunset; deep blue-grey night with a dim moon.
- **Post effects:** checked first; the proposal is no bloom and no depth of field, with glow cards.
- **Night:** sodium-warm lanes and bazaar, cooler main roads; emissive heads with real lights pooled to 0, 12 or 24; shadowed
  lamps only on High.
- **HUD:** pixel face for headings, a legible body face; north-up minimap with the route; M map; objective, then prompt, then
  money; no developer text.
- **How it's shown:** Blender mock-ups of the approved street (four looks), then one laptop capture once the code exists, at his
  time.

## 19. Saves and persistence

- **Save v2 has places for almost everything.** New sections are needed for vehicles, shops and scores; new fields for health (in
  characters) and the clock's `lastSeenUtc` (in meta).
- **Unknown sections and fields are dropped by older builds.** Each section gets its own version and only the changed one is raised
  (Save v2's own number, never `SaveMigration.Version`), so an older build opens the save read-only. A check fails if a section has
  no reader.
- **Every save writes every section** (26 ms on its own thread today). In M0, only changed sections are written.
- **The clock (TIME-001 r3, TIME-004):** the save holds the game day and the real time of the save. On opening, the clock resumes
  from the saved day: nothing advances while closed. The real time is kept so TIME-002 can be switched on later.
- **What else is saved:** player-owned or moved vehicles, shop stock, household storage, moved objects, jobs, high scores, residents
  (identity and home; activity from the schedule) and persistent NPCs (cap open).
- **What isn't:** traffic, filler parked cars, passers-by. Stars on quitting are open (REQUESTS 2); criminal history follows the LAW
  rules (POLICE-008: escape never clears it).
- **Unchanged:** `SaveMigration.Version`, the FP1.5 save folder and his saves. His demo credits stay until M5. There, by ECON-004 r3,
  they are retired and every balance starts at zero, after a backup of the Kesar saves. The main game's saves and coins are never
  touched.

## 20. Performance: measure first, budgets as settings (his decision 11)

**Rules for every milestone:**
- **Measure before expanding** population, lighting or traffic: a Studio processor run and, at his time, a laptop rendered run.
- **Every budget below is a setting** in `WorldSettings.json`, per tier, never a number typed in code.
- **Measured processor time and estimated GPU time are reported in separate columns.** The Studio has no GPU, so any GPU number is
  an estimate until the laptop measures it.
- **Nothing is switched off to pass a check.** Anything a player would notice is said plainly.

**Measured (Studio processor, editor, shared machine, 2026-12-23):**
- walkers: 0.16 ms for 4, 0.50 ms for 16, 0.83-0.92 ms for 24;
- a crowd of 24 pushing through: 2.27 ms;
- a save: 0.38 ms of the main thread;
- High's worst case: 1,507,968 triangles.

**Not measured:** rendered frame time, GPU time and night.

**Frame targets (FP1_PLAN):**
- Low: 30 fps, 150 draw calls, 150k triangles, 1.2 GB.
- Medium: 60 fps, 500 draw calls, 600k triangles, 2.5 GB.
- High: 60 fps, 1,500 draw calls, 1.5M triangles, 4 GB.

**Starting budgets for the benchmarks** (settings; none adopted until measured and approved):

| Item | Low | Medium | High | Kind |
|---|---|---|---|---|
| Walkers near (his numbers today) | 8 | 16 | 24 | processor, measured |
| Walkers far, no contact | 0 | 16 | 32 | processor, to measure |
| People indoors | 2 | 4 | 6 | processor, to measure |
| Police on foot (0 stars / pursuit) | 1 / 2 | 2 / 4 | 3 / 6 | processor, to measure |
| Traffic cars moving | 3 | 6 | 10 | processor, to measure |
| Parked cars drawn | 8 | 16 | 24 | GPU, estimate |
| Police cars in a pursuit | 1 | 2 | 3 | processor, to measure |
| Live physics props | 10 | 20 | 40 | processor, to measure |
| Real lights at night | 0 | 12 | 24 | GPU, estimate |
| Shadowed lamps | 0 | 0 | 0-2 | GPU, estimate |
| People, traffic and police processor time | 1.0 ms | 1.5 ms | 2.0 ms | processor |
| Physics | 1.0 ms | 1.5 ms | 2.0 ms | processor |
| Main thread on a save | 2 ms | 2 ms | 2 ms | processor, measured |
| Longest tile-load stall | 50 ms | 33 ms | 33 ms | processor, measured walking; driving to measure |

## 21. The paused release-candidate tasks

| Task | Still matters? |
|---|---|
| Release build settings | yes, at M9 |
| Removing `com.unity.pipeline` and `MCPForUnity.Runtime.dll` | yes, at M9 |
| Bloom and depth of field | yes, checked in M0, decided in M2 |
| Sounds behind settings | yes, M0 |
| Branding | his call |
| The KC-15 attempt | yes, M3 |
| The network traffic check | yes, at M9 |
| The Windows release build | yes, at M9; development Windows builds after M1 and M4 |
| The menus | yes, at M9 |

## 22. Release window

**Plan by the expected calendar: a release candidate in early March 2027, and the public release mid March to early April 2027.**
- Optimistic: mid February.
- Conservative: June.

Nothing is published without his approval.

## 23. His play-test checkpoints

| Stop | After | He judges | Playable on its own |
|---|---|---|---|
| PT-0 | M0 | mock-ups (four looks), HUD font and style, the sound checklist with sound working | sound in the current build |
| **PT-1a** | M1, first half | driving one car through Kesar: stop, reverse, turns, tile edges, top speed | yes |
| **PT-1b** | M1 | a fight, the reactions, basic police, health, defeat and respawn | yes: **the early action checkpoint** |
| PT-2 | M2 | morning, sunset and night: haze, lamps, map, HUD | yes |
| PT-3 | M3 | crowds and frame rate | yes |
| PT-4 | M4 | traffic and stealing a car | yes |
| PT-5 | M5 | Mehta Sweets, carrying and throwing, a delivery to a recipient | yes |
| PT-6 | M6 | a full pursuit with police cars, and escape | yes |
| PT-7 | M7 | the lived-in homes | yes |
| PT-8 | M8 | basketball (and the club, if built) | yes |
| PT-9 | M9 | the release candidate on Linux and Windows | yes |
