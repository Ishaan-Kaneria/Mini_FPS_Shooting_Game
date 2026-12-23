# Audit: population, households, daily life, animation library, police bodies (2026-12-23)

Audit only. Nothing was built, run or changed. No Unity, Blender, game or Studio runs. All numbers are quoted from
reports or read from files; file:line references are to the tree at `dc685df2` (branch `claude/gifted-lamport-ho6dv7`).
Police **behaviour** (patrols, response, wanted stars) belongs to another helper; this file covers police **bodies and
clothing** only.

Labels used: **Existing and verified** / **Existing but requires adaptation** / **Partially implemented** / **Missing** /
**Proposed** / **Deferred**. "Runs in Kesar today" means it is in the Kesar scene of `Build/Kesar/Linux-jobs`.

---

## 1. What population exists today

### 1.1 Feature table

| Feature | Label | Evidence | Runs in Kesar today |
|---|---|---|---|
| Street walkers (pavements, zebra crossings, pauses, turn-backs, never in step) | **Existing and verified** | `Assets/Scripts/Runtime/KesarPeople.cs` (822 lines); `VerifyKesarWalkers` 40 of 40 (`FP14B_STAGE1_REPORT.md` "Checks") | yes |
| Out-of-view appear/recycle (PROTOTYPE-002 r3) | **Existing and verified** | spawn sources street/corner/door/haze/fill `KesarPeople.cs:31`, door spawn never looked at from <30 m `:277`, recycle only out of view `:318`, `:335`; 0 appeared / 0 removed in view on all tiers (`FP14_STEP3_REPORT.md` section 3) | yes |
| Solid people, contact (bump, shoulder, stagger) | **Existing and verified, with a known failure** | `KesarPeopleContact.cs`; 493 runs 0 pass-through; **KC-15 fails 1 of 17** (`FP14B_STAGE1_REPORT.md`; again in `JOBS_REPORT.md:80`) | yes |
| Busy-street minimums (bazaar bar) | **Existing and verified** | `WorldSettings.json:89-92` (`min_on` 2/4/6, `min_each_side` 1/2/3); 18 of 18 and 28 of 28 arrival runs | yes |
| Four bodies, four render LODs, seed-recoloured clothes | **Existing and verified** | `KesarCitizen.cs:16-75`; `FP14_STEP2_REPORT.md` table (17.3k / 7.2k / 2.6k / 0.74k triangles) | yes |
| Flee from seen gunfire, cower | **Existing and verified** (FEAR-003) | `KesarPeople.cs:91`; Cower state `Editor/FPSKitKesarPeople.cs:198-203`; KP-13 | yes, but nothing in Kesar fires a gun |
| NPC-007 memory slots | **Partially implemented** (slots only) | `KesarPeople.cs:16-17, 47-52` | slots exist, nothing writes them; DEFERRED by him (DASHBOARD row 27) |
| Walkers going **into** a building | **Missing** | walkers only come **out** of doors (`Origin.Door`, `KesarPeople.cs:240-276`); no code path ends a walk at a door | no |
| People inside homes (residents) | **Missing in Kesar** | no Kesar code; `grep resident/household` in `Runtime/Kesar*.cs` finds only dashboard theft labels (`KesarDashboard.cs:304, 511`) | no |
| Shopkeepers | **Missing in Kesar** | no keeper code in `Runtime/Kesar*.cs` | no |
| Delivery recipient in the house | **Missing** | play-test item 10; LIFE-008 says "at that building's entrance" (`RULE_CONFLICTS.md` row 8) | no |
| Desert households (residents, shop trips, keepers, cowering) | **Existing but requires adaptation** | `TownHouseholds.cs` (282), `CivilianLife.cs` (290), `LifeActivity.cs` (72), `Editor/FPSKitTownHouseholds.cs` (173). First commit a39719c7 says "not compiled, built or played"; `VerifyHouseholds` was planned (`DESERT_PEOPLE.md` section 2 "To do") and **does not exist** (grep finds none). Desert-only: no reference from any `Kesar*` file | no (desert arena only) |
| Desert street civilians (`Civilian`, `CivilianDirector`) | **Existing but requires adaptation** (old bodies, create/destroy spikes, `DESERT_PEOPLE.md` table "Cost") | `Civilian.cs`, `CivilianDirector.cs` | no |
| Identity/persistence records (NPC, household, furniture by slot+part) | **Existing but requires adaptation** (schema only) | `SaveV2.cs:121` Household, `:124` Furniture, `:152-163` Npc (homeSlot, jobSlot, schedule, relationships), `:377-405` `NpcPersistence` (NPC-006 owner). Kesar's save uses SaveV2 (`KesarSave.cs:59-66`) but never fills `npcs` or `households` | the save code runs; NPC sections stay empty |
| Simulation levels 0-3 (cost by distance for behaviour) | **Partially implemented** | only render LOD (`KesarCitizen.LevelAt`, `KesarCitizen.cs:92-98`) and foot IK by distance (`KesarPeople.cs:815-816`); every walker runs full `Think`/`Move`/`Touch` every frame (`KesarPeople.cs:327-328`) | partly |
| Day/night, schedules, hour-based density | **Missing** | play-test item 18; `FP15_REPORT.md` "What is not saved: ... time of day"; TIME-001/002 approved, not built | no |
| Police officer body/uniform | **Missing** | `PoliceDirector.cs:12-14`: "there is no police model in the project yet" (desert police reuse the arena soldier) | no |

### 1.2 Real counts, and why the streets feel sparse (causes in code and settings)

1. **The count is a global cap for the whole loaded area, not a density.** `Target` is `WorldSettings.People.count[Tier]`
   (`KesarPeople.cs:70`), set to **8 / 16 / 24** for Low / Medium / High (`WorldSettings.json:46`, his decision
   2026-12-18, `DECISIONS.md:82, 85` "counts stay 8/16/24"). That number covers everything up to the cut-off, which is
   the haze radius minus 10 m: **146 / 190 / 240 m** (`KesarPeople.cs:313-314`, `WorldSettings.json:8-13, 51`;
   `FP14_STEP3_REPORT.md` section 3). A 190 m radius is about 113,000 m² of city; 16 people in it is very thin for an
   Indian bazaar.
2. **He most likely played on Medium, i.e. 16 people.** The shared settings file `~/.local/share/KesarGame/home/.config/
   unity3d/unknown/unknown/prefs` has `settings.quality = 1`, and `GameSettings.Quality` is `Low = 0, Medium = 1, High = 2`
   (`GameSettings.cs:22`). (The file is shared by every Kesar build, so this is the last setting written, not proof of the
   setting during his jobs play-test.)
3. **Only 60 % are kept near him.** `near_share 0.6` within `near_m 55` (`WorldSettings.json:62-63`, enforced
   `KesarPeople.cs:339-343`): about 10 people within 55 m on Medium, 14 on High, 5 on Low, spread over every street in that
   circle, behind walls included.
4. **Side streets average 5.6 people on Medium while he stands in the bazaar** (High 9.4, Low 1.6), and Low can show 0 in
   a side street (`FP14B_STAGE1_REPORT.md` "Where people can appear" and "Known problems" 4). The bazaar rule pulls
   people to the bazaar; with a fixed total, other streets lose them.
5. **Nobody is indoors, at work or at a counter.** Homes, shops and the delivery houses are empty by construction (1.1).
   Every person the game has is a walker on a pavement.
6. **No time of day**, so there is no evening rush, market hour or quiet night to make any density feel intentional.
7. **The budgets left no room to raise the count without other savings.** Medium bazaar with 16 placed in view:
   576,584 of 600,000 triangles (about 23k spare, i.e. about 8 more people at 2,963 triangles each); High bazaar with 24
   placed in view: 1,507,968 of 1,500,000 (`FP14_STEP3_REPORT.md` section 5; `FP14B_STAGE1_REPORT.md` known problem 5).
   CPU: 24 people +0.21 ms against a 0.15 ms limit (`FP14B_STAGE1_REPORT.md`), and 0.83-0.92 ms a frame for 24 on a busy
   Studio (`JOBS_REPORT.md:98-104`). These are the walkers' own script time only (see 4.2).

Not a cause: spawning. Places exist about every 4 m on every street (`KesarPeople.cs:103-138`, 0 m of route more than 4 m
from a place), and 1,383 of 1,415 doors can release someone (`FP14B_STAGE1_REPORT.md`).

---

## 2. Density model (Proposed)

The question "how many people" should be answered per place and hour, then clipped by a per-tier budget of **embodied
people near the player**, not by one number for the whole city.

### 2.1 Inputs (all data, none hard-coded; owner: a new population rule, see Decisions)

| Input | Source today | Notes |
|---|---|---|
| Street class per walking-graph link | `KesarWalkGraph` links already carry `bazaar` (`KesarPeople.cs:99`) from road data `pedestrianPriority` (`WorldSettings.json:90`) | add classes: bazaar, main road footway, residential lane, pol/khadki court, ghat, bridge, narrow lane (< 1.22 m, KC-15's lane is 1.00 m at (-4391, 1177)) |
| Shops open / trading | `KesarDesign.trades` (`KesarDesign.cs:27`), closed shops `KesarBuilding.closed` (`KesarBuilding.cs:16`) | a trading shop front raises its street's density and gets a keeper |
| Homes | 825 placements, about 2,200 dwellings (see 5.1) | homes raise lane density morning/evening |
| Hour | none (no clock) | curves keyed to the world clock's hour; until a clock exists, one fixed hour (late afternoon) |
| Events | none | data entries: market day, festival, procession, police incident, rain, a crowd round a fight |

### 2.2 Proposed provisional numbers (for his choice, not measured)

People per 100 m of street within 80 m of the player, both pavements together:

| Class | Morning 7-10 | Midday 10-16 | Evening 17-21 | Night 22-6 |
|---|---:|---:|---:|---:|
| Bazaar (Manek Bazaar) | 8 | 12 | 18 | 1 |
| Main road footway | 5 | 4 | 7 | 1 |
| Residential lane | 3 | 1.5 | 4 | 0.3 |
| Pol / khadki court | 2 | 1 | 3 | 0.2 |
| Ghat | 4 (bathing, prayer) | 1 | 6 | 0.5 |
| Narrow lane (< 1.22 m) | 0 while the player is in it | | | |

Multipliers: trading shop front x1.3 on its 20 m; event x1.5-3 in its radius. Indoors: see section 5 (residents are
counted separately, only in buildings shown in full detail).

### 2.3 How it plugs into today's code

- Keep every existing safety: out-of-view appear/recycle, `keep_within_m`/`keep_seen_s` (`KesarPeople.cs:352`), the
  arrival cover fill (`:192-214`), busy-street minimums (`:361-`). The density model only changes **where `TrySpawn`
  and `Fill` want people** (the weights at `:205`, `:249`, `:437-`) and **how many in total** (`Target`, `:70`).
- `Target` becomes the sum of per-link wants within the near ring, clipped by the tier budget (S0+S1 cap, see 3).
- Narrow-lane class: no new walker routed into a lane under 1.22 m while the player is in or near it. This lowers the
  KC-15 exposure that a denser crowd would otherwise raise. It is a population decision, not a weakening of the KC-15
  test.

---

## 3. Simulation levels 0-3 with no popping (Proposed)

Naming: call them **S0-S3** to keep them apart from render LOD 0-3 (`KesarCitizen.levels`) and the identity tiers 1-4
in `CHARACTERS.md` ("Simulation tiers"). Identity tier says *who* someone is; S-level says *how much it costs now*.

| Level | Where | What runs | Cost lever |
|---|---|---|---|
| **S0 full** | within about 25 m, or in the building the player is in | animator every frame, foot IK, contact (`KesarPeopleContact`), look-at, interactions (E, talk hooks), indoor anchors | today's code |
| **S1 near** | 25-80 m | movement every frame on the graph, animator with `CullUpdateTransforms`, no foot IK, no contact checks, no ground raycast per frame (cache ground height per link sample) | IK radius today is 60 m (Medium/High) and 40 m (Low) (`KesarPeople.cs:815`): most walkers run IK now |
| **S2 far** | 80 m to the cut-off | movement ticked at 4-5 Hz and interpolated; cheapest mesh; no shadows (`shadow_levels`, `WorldSettings.json:99`); animator at a reduced rate | today all walkers think every frame (`:327`) |
| **S3 abstract** | not embodied | a record: residents at home, keepers, commuters; "next thing at time T" (`CHARACTERS.md` "Simulation tiers"); counts per street from statistics | zero per frame |

No-popping rules (all already the PROTOTYPE-002 r3 policy):
- S0 <-> S1 <-> S2 change cost only; the body never disappears or moves.
- S3 -> S2 (embodiment) only at a hidden place: a door not looked at from close (`:277`), a corner, the haze edge
  (`:282-295`), or under the arrival cover. S2 -> S3 only out of view (`:335`).
- A resident goes S3 -> embodied **inside the building** only while that building is out of view or behind a shut door,
  and only when the building's full version is out (`KesarBuildings` full counts 1/4/6, `WorldSettings.json:104`).
- Render LOD changes are instant today (`KesarCitizen.Show`, `KesarCitizen.cs:55-61`). That is a separate, small visual
  pop. A 0.2 s dither cross-fade can be added later; it is not part of the population work.

---

## 4. Benchmark plan for 16 / 24 / 32 / 48 / 64 nearby citizens (plan only, not run)

### 4.1 Setup (one Studio job)

- Base: extend the existing `Editor/FPSKitKesarPeopleCost.cs` (it already loops counts with
  `KesarPeople.CountOverride`, `:38-48`, fixed seed 77, a scripted walk). Add counts 32, 48 and 64. `CountOverride` exists
  (`KesarPeople.cs:26`), so no game code changes.
- Places: bazaar, residential street, crossing (the three of `FP14_STEP3_REPORT.md` section 5). Tiers: Medium and High.
  Low at 16 and 24 only.
- Two spreads per count: "as play spreads them" and "all placed in view" (the worst case the reports already use).
- `Time.captureDeltaTime = 1/60` (CLAUDE.md "Verifying"). Seeds 77, 1101, 2202.
- Noise control (the Studio averaged 90 % load in the jobs run, `JOBS_REPORT.md:104`): a 0-people baseline before each
  count; counts in shuffled order (16, 64, 24, 48, 32); 3 repeats; report median and p95, plus the machine load average
  per run.
- Fail fast: compile check, then the cost run; no pictures except one contact sheet at 64 (optional, it costs 60-65 % of
  Studio time per `FP14_STEP3_REPORT.md` section 9).

### 4.2 What to measure

| Measure | How | Why |
|---|---|---|
| Walkers' own time a frame (mean, p95) | `KesarPeople.UpdateMs` (`KesarPeople.cs:67, 345`) | the number every earlier report used |
| Animation, skinning, physics sync, contact | `ProfilerRecorder` on the engine's animation and skinning markers and on `Physics.SyncTransforms` (called by the walkers when anyone is within 15 m, `:344`) | **not in today's number**: `FP14_STEP3_REPORT.md` section 5 says "the engine's animation is not in it". With most walkers on `AlwaysAnimate` for IK, this is likely the larger cost |
| Main-thread frame time (mean, p95, p99, worst) | `ProfilerRecorder` main thread | total effect |
| Triangles, draws, SetPass, shadow casters | as in step 3 | exact on the Studio even without a GPU |
| Memory and GC allocated per frame | `ProfilerRecorder` | the pool must not allocate per spawn |
| Correctness | `SpawnedInView`, `RecycledInView` = 0; `OffNavmesh`; busy-street minimums; contact overlaps; one KC-15-lane probe at 32 and 48 | density must not break PROTOTYPE-002 or contact |

### 4.3 Limits

Ishaan fixes the limits **before** the run (the FP1.5 practice). Suggestion to discuss: a per-count main-thread budget
for all people work (script + animation + skinning), and a triangle share that keeps the Medium bazaar under 600,000
with buildings.

### 4.4 Cost and what it cannot tell

- Coding: 4-6 h. Studio: one job, about 60-90 min (people cost runs took up to 20 min each before, `FPSKitKesarPeopleCost.cs:28`).
- The Studio has no GPU and is shared: GPU time and real fps need a laptop run, **only when he picks the time**
  (memory "Ask before local runs").

---

## 5. Practical first-demo household plan (Proposed)

### 5.1 The scale problem, measured from data

`WorldPlan/export/m4_map.json` has 825 placements: B teacher 197, B it-couple 195, C row-house pair 55, E arcade flats 47,
F pol-house 34, G chawl 29, bungalow 28, D shop-houses 239 (incl. 25 closed), station 1. Dwelling units counted from each
design's room ids (`BuildingApproval/KesarSet_v2/Out/<design>/<design>.json` "rooms": prefixes `h1_`, `u1_`, `gf_w1_`,
`ff_w_`): B 1, C 4, E 4, F 3, G 36, bungalow 1, D 1 (the home upstairs). That is **about 2,200 dwellings**; at FAMILY-001's
3-7 residents, 6,600-15,500 people. Only statistics (S3, tier 4) can hold that; the demo occupies a few.

### 5.2 What to occupy first (12 dwellings, 4 shops)

| Place | Slot (WORLD-006) | Why |
|---|---|---|
| Player's family home (house 2 of the khadki) | SLT-000003 (`Docs/demo/jobs/jobs.json` "start") | Ba is already a character in the intro text |
| Desai house (house 2) | SLT-000283, F pol-house | recipient of job 1 |
| Mehta row house (one unit) | SLT-000315, C row-house pair | recipient of job 2 |
| Joshi bungalow | SLT-000255, bungalow | recipient of job 3 |
| Patel family upstairs of the kirana | SLT-000002 | owner id `resident.kesar.d01.patel_family` already used (`KiranaProtoGame.cs:162`) |
| Trivedi, Shah (optional jobs) | SLT-000505, SLT-000373 | optional job recipients |
| 5 more homes on the route (2 chawl rooms, 1 arcade flat, 2 B homes) | picked from the route | windows and doors with life on the way |
| Shops with a keeper | Patel Kirana SLT-000002, Sweets SLT-000026, Pharmacy SLT-000024, the chai stall | the job and chai route |

### 5.3 Data shape (owner and ids)

- **Dwelling id** = placement id + unit prefix, e.g. `SLT-000283/h2`, `SLT-000315/u3`, `SLT-000002/home`. A slot is not a
  home: a pol-house holds 3 and a chawl 36.
- **Anchor id** = placement id + part name, the same key doors already use (`KesarBuildings.cs:36, 344-347`:
  `b.id + "/" + d.name`; WORLD-007). Part names are stable per design in the source `.blend`, e.g. in B teacher
  `GF_bed_double_15`, `GF_kitchen_platform_a_21`, `GF_dining_table_6_09`, `GF_armchair_set_05`, `GF_jhula_01`,
  `GF_tv_wall_07`, `GF_pooja_mandir_wall_08`, `FF_charpai_01`, `GF_fridge_single_23`.
- **Catch:** most furniture is **merged** in the packed FBX the game uses. The packed `B_home_teacher.fbx` keeps only doors,
  hinges, drawers, storage, chairs, the TV and a few props as separate objects; beds, sofas and kitchen platforms are
  inside `PACK_GF`/`PACK_FF`. The source `.blend` still has every object by name. So anchors need a new export step: read
  each furniture object's position and facing from the `.blend` (or have the packer write them) into a per-design
  `anchors.json` (part name, kind, seat/lie/stand pose point, approach point, facing, room id, unit). The rooms list and
  floor heights are already in each design's JSON ("rooms", "levels").
- **Records:** SaveV2's `Household { id, homeSlot, members }` and `Npc { id, homeSlot, jobSlot, schedule, relationships }`
  (`SaveV2.cs:121, 152-163`). The demo needs a dwelling field next to `homeSlot` (or encode `slot/unit` in it).
- **Persistence:** residents own a home and keepers are employed, so NPC-006 makes them persistent
  (`NpcPersistence.ShouldPersist`, `SaveV2.cs:395-396`). They are defined once in data (`households.json`, fixed ids such
  as `resident.kesar.desai.ba`) and saved only for what changes.

### 5.4 Invariants (each gets a check)

1. No duplicate residents: one id, one body at most at any moment; an embodied resident is never also a walker; a
   recycled walker can never take a resident id.
2. Home/work exclusivity: each resident has exactly one home dwelling and at most one workplace; a keeper who lives
   upstairs (D shop-houses) is still one person with two anchors, never two bodies.
3. An anchor (seat, bed, counter spot) is reserved by one person at a time (the desert code's `ReserveHomeSpot`,
   `TownHouseholds.cs:230-268`, is the pattern).
4. Nobody appears in view, indoors included (PROTOTYPE-002 r3).
5. Bathrooms have no anchors (the desert rule, `DESERT_PEOPLE.md` "Room" table: "private means a door shut").

### 5.5 Daily life for the demo

- Activities from `LifeActivity` (`LifeActivity.cs:7-28`) mapped to anchor kinds: sofa/jhula/armchair -> SitSofa or
  SitChair; bed/charpai -> Sleep or SitBed; kitchen platform -> Cook, sink -> Wash; dining table -> SitChair (Eat has no
  clip); window -> Window; otla -> SitFloor or Talk; shop counter -> Keeper; shelf -> Browse; till -> Pay.
- With no clock: residents rotate between activities with the desert durations (`LifeActivity.cs:41-52`). With a clock:
  LIFE-001's order (wake ... sleep), HEALTH-001's 6 game hours of sleep at night (`minimum_sleep_game_hours: 6`).
- The recipient: the delivery's resident waits near the door inside when a parcel is due, opens on E, takes the parcel
  (needs a hand-over clip, see 6) and goes back to an activity. This changes LIFE-008's meaning (`RULE_CONFLICTS.md` row 8).
- Hooks for later (no LLM): each resident gets empty `memory`, `relationships` and a `lines` list keyed by situation
  (greeting, thanks, late, refuse). Conversation and memory systems later fill them; nothing is generated.

### 5.6 Cost cap

Residents are embodied only in buildings shown in full detail (Medium 4, High 6), at most 3 per dwelling at once, keepers
only at trading shops within 40 m. Street-version rooms are dark (`KesarDesign.cs:19`), so a keeper visible from the street
from farther away needs the shop's full version or a street stand-in: to decide after the first pictures.

---

## 6. Animation library

### 6.1 What exists

| Clip set | Path | Import | Used in Kesar |
|---|---|---|---|
| Walk, run (Survivalist Starter Assets) | `Assets/Survivalist/StarterAssets/ThirdPersonController/Character/Animations/Locomotion--Walk_N.anim.fbx`, `Locomotion--Run_N.anim.fbx` (also `Run_S`, `Walk_N_Land`, `Run_N_Land`, `Jump--*`, `Stand--Idle`) | Humanoid | **yes**: walk, run, flee (run x1.25) (`Editor/FPSKitKesarPeople.cs:173-178, 189-191`). Licence provenance unconfirmed (`DASHBOARD.md` row 11; `LICENCE_AUDIT.md` B5); he said the pack stays |
| Idle | `Assets/Animations/Mixamo/Idle/Idle_Breathing.fbx` (+ `Idle_LookAround`, `Idle_WeightShift`) | Humanoid | Idle_Breathing yes |
| Life (16 files) | `Assets/Animations/Mixamo/Life/Life_{Browse, Clean, Cook, Cower, Drive, Keeper, Pay, Phone, SitBed, SitChair, SitFloor, SitSofa, Sleep, Talk, Wash, Window}.fbx` | all `animationType: 3` (Humanoid), `loopTime: 1`, in place (`Editor/FPSKitMixamoImport.cs:114, 121`) | **only Life_Cower** (`FPSKitKesarPeople.cs:177`) |
| Signals | `Mixamo/Signals/Signal_Halt, Signal_PointBehind, Signal_Wave` | Humanoid | no (combat signals; Halt/Wave may serve traffic police) |
| Injured / stumble | `Mixamo/Injured/` (Fall_Backwards, Stumble_Trip, Limp_*, Injured_*) | Humanoid | no (FP1.4b stage 2 deferred) |

Label: Life clips **Existing but requires adaptation**. They are Humanoid, so they should retarget onto the four Kesar
bodies (also Humanoid, `FP14_STEP2_REPORT.md`), but they are not in `KesarCitizen.controller` and have never been posed
onto Kesar furniture. The desert controller hook (`Editor/FPSKitTownHouseholds.cs:142-156`) is the pattern for the states.

### 6.2 Findings in the files

- **Two pairs are byte-identical** (md5): `Life_Clean.fbx` = `Life_Keeper.fbx`, `Life_SitBed.fbx` = `Life_SitChair.fbx`.
  There are 14 distinct clips, not 16.
- `Life_Wash` is 31 frames (`lastFrame: 30`): about one second looped, likely to look mechanical.
- `LifeActivity` lists Eat and Pray with **no clip** (`LifeActivity.cs:16, 25`; Pray weight 0 at `:57`).
- Mixamo licence: `LICENCE_AUDIT.md:46` records the Adobe terms (royalty-free in games, raw files not redistributed)
  with "to confirm: Ishaan reads the page once"; `LICENSES.md` has no Mixamo line (grep).

### 6.3 Missing for the demo

Door open/knock and hand-over (give and receive a parcel), pick from a shelf, open a fridge, carry a bag, keeper seated
on a gaddi (Life_SitFloor may do), drink chai, a conversation pair that faces each other, police: stand at ease, patrol
walk with hands behind the back, wave traffic on. Sources: Mixamo (needs his login; the download script
`Tools/mixamo-download-life.js` exists, `DESERT_PEOPLE.md`), or the mocap pipeline with his approval per move. Props in
hand must be placed on the hand socket each frame, never parented into the Animator hierarchy (CLAUDE.md "Bodies").
The citizens already have Grip, Bag, Phone, Pickup and Seat anchors (`CharacterApproval/KesarCitizens_v1/Rig_and_clothing.md`
"Skeleton").

---

## 7. Police officer bodies (bodies and clothing only)

### 7.1 Today

**Missing.** No police body exists (`PoliceDirector.cs:12-14`). The Crime-Data Station (approved, frozen) and the
police house design exist as buildings only.

### 7.2 Proposed: modular uniform on the four approved bodies

- Same four bodies and skeletons (NPC-001; NPC-002 allows uniforms). The approved folder has the method: each body has a
  hidden Workshop "Fit" surface for new garments, weight transfer from Fit, hidden-skin removal per garment, fresh LODs
  (`CharacterApproval/KesarCitizens_v1/Rig_and_clothing.md` "Wardrobe" 1-4; MaleA carries a working Swap demo).
- Garment kit (one set per body, all in the existing trim/wear atlas so a body stays one material): uniform shirt with
  shoulder slides, trousers, belt with radio and baton (no visible gun until combat is approved), boots, cap or beret,
  name plate. A traffic variant adds a reflective sash; a Vara Basin future touch (a collar light strip, a chest
  data-badge) keeps it original. **Insignia and colours are invented for the Vara Basin**, not copies of a real force.
- Ranks with no new mesh: the shoulder slide and cap band are atlas areas; the rank is chosen in the shader's per-renderer
  value, as clothes colours already are (`KesarCitizen.Dress`, `KesarCitizen.cs:68-75`: bits 1-10 used). Proposed ranks
  (names provisional): Constable (plain), Head Constable (3 stripes), Sub-Inspector (2 stars), Inspector (3 stars),
  Station Officer (emblem + 1 star).
- Four new prefabs (`Resources/KesarPeople/Police_MaleA` etc.) built by `FPSKitKesarPeople` with the same LOD rules and
  the `_LOD0`-name LODGroup guard (`FP14_STEP2_REPORT.md` "The bug found and fixed").
- Cost target: within 10 % of a civilian's triangles per level (uniform layers replace, never stack on, the civilian
  clothes).

### 7.3 Approval images needed (his checkpoints, before any Unity work)

1. A mood board of the proposed uniform (colour, cut, insignia), original design.
2. Per body: front, side, back at full detail (like `MaleA_Views.jpg`).
3. Per body: the four LOD levels side by side (like `MaleA_LOD.jpg`), with the shoulder and neck seams shown.
4. A rank sheet: shoulder and cap close-ups for each rank.
5. A line-up: police beside civilians at eye height and at 25 m (like `Lineup.jpg`), so the uniform reads at distance.
6. A walk and a stand-at-ease clip per body (GIF, like the step 2 clips), filmed after approval of 1-5.

---

## 8. Steps, hours and dependencies

| # | Step | Label | Depends on | Coding h | Studio h |
|---|---|---|---|---:|---:|
| P0 | Benchmark 16-64 (section 4) | Proposed | his limits | 4-6 | 1-1.5 |
| P1 | S0-S2 cost levels (section 3) | Proposed | P0 | 10-16 | 2-3 |
| P2 | Density model and street classes (section 2) | Proposed | P0, P1; road data classes (Kesar rebuild); a population rule | 12-18 | 2-3 |
| P3 | Anchor export from the `.blend` sources (21 designs) | Proposed | Blender batch on the laptop with his approval, or the packer writing anchors | 8-12 | 1 (import + check) |
| P4 | Households and keepers as data + records (S3), embodiment out of view, invariants and checks | Proposed | P3; FAMILY/LIFE/PROTOTYPE-003 moved to the demo | 20-30 | 3-4 |
| P5 | Indoor life: Life states in the citizen controller, sit/lie snapping on anchors, pose tuning per furniture kind | Proposed | P3, P4; clip choice (6.2) | 16-24 | 3-5 (pictures needed) |
| P6 | Recipient hand-over hook (with the jobs owner) | Proposed | P4, P5; LIFE-008 revision; hand-over clip | 6-10 | 1-2 |
| P7 | New clips (hand-over, door, shelf, fridge, chai, police stances) | Missing | his Mixamo login or mocap approval | 3-6 + his time | 1 |
| P8 | Police uniform kit: Blender garments, LODs, approval images | Proposed | his mood-board approval | 16-30 (Blender) | 0 |
| P9 | Police prefabs in Unity | Proposed | P8 approved | 6-10 | 2-3 |
| P10 | Hour curves on the world clock | Proposed | the clock owner (another helper); TIME-001/002 decision | 4-6 | 1 |

Total roughly 105-170 coding hours and 18-27 Studio hours. Parallel: P8 (Blender, laptop) is independent of P0-P2
(Studio). P3 must finish before P4/P5. Only one Studio job at a time (his rule).

---

## Decisions for Ishaan

1. **Counts.** Replace the fixed 8/16/24 city-wide cap (his 2026-12-18 decision) with a density model clipped by a
   per-tier budget of embodied people near the player? The budget numbers come after the P0 benchmark.
2. **Benchmark limits.** Fix the main-thread budget for all people work (script + animation + skinning) and the triangle
   share before P0 runs.
3. **Density table** (2.2): accept, change, or ask for pictures of a few values first.
4. **Narrow lanes:** keep new walkers out of lanes under 1.22 m while the player is there (lowers KC-15 exposure; the
   KC-15 test itself stays as it is).
5. **Rules to move into the demo** (rules keeper; `RULE_CONFLICTS.md`): PROTOTYPE-001/003 (households later),
   FAMILY-001..003, LIFE-001/002, a demo household-occupancy rule, a population-density rule, LIFE-008 revision
   (recipient inside). FAMILY-004/005, LIFE-004/005/006/007 and HEALTH-002..008 stay later.
6. **Which homes:** the 12 dwellings and 4 keepers in 5.2, or another list.
7. **Anchor export:** a Blender batch over the 21 `.blend` sources on the laptop (his time), or change the packer to
   write anchors (needs a repack of the approved designs, which are frozen unless he approves).
8. **Clips:** fill the duplicate and missing clips (6.2, 6.3) from Mixamo with his login, or by mocap; confirm the Mixamo
   and Survivalist licences.
9. **Police look:** approve a mood board before any garment work; confirm ranks and names are invented for the Vara Basin.
10. **Clock dependency:** with no clock in the demo, residents rotate activities at one fixed hour; or wait for the clock.

## Risks

1. **GPU budget.** The Medium bazaar has about 23k triangles spare with 16 people in view, and High is already over with 24
   (`FP14_STEP3_REPORT.md` section 5). More people needs cheaper far levels (a sub-300-triangle level or impostors) or
   building savings. This is the hardest limit on density.
2. **Unmeasured CPU.** Every cost number so far excludes animation and skinning. With foot IK to 60 m, most walkers
   animate every frame; the real cost per person may be well above the reported 0.02-0.035 ms.
3. **KC-15 and contact** get more likely with more people in tight streets; KW-03 stops may return.
4. **Indoor navigation is not established.** Tile navmeshes are baked from physics colliders of the tile scene
   (`Editor/FPSKitWorldGenG4.cs:353-358`), while interiors live in full versions swapped in at run time. Indoor movement
   may need its own graph from each design's room and route data.
5. **Merged furniture.** Without the anchor export (P3), there is nothing to sit on by name.
6. **Pose fit.** Mixamo seated and lying clips each assume their own seat height; every furniture kind will need tuning,
   and that is only visible in pictures (expensive on the Studio).
7. **Persistence growth.** Residents and keepers are persistent under NPC-006; combat later will add more
   (`RULE_CONFLICTS.md` "NPC-006"). The save needs a budget.
8. **Popping indoors.** Residents must never appear in a room the player can see; the building swap between street and full
   versions makes "out of view" harder to judge than on a street.
9. **Licences.** Survivalist provenance and the Mixamo terms are still unconfirmed for a public release (`DASHBOARD.md` row 11).
10. **Police likeness.** A uniform close to a real force's insignia would read as impersonation; keep it original.
