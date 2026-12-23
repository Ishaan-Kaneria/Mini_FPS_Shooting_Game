# Roadmap v2: Kesar as an open-world action and life-sim demo (2026-12-23)

Written for Ishaan's approval after his play-test of the jobs build (`Docs/direction/PLAYTEST_2026-12-23.md`). Nothing in it is
built yet, and it changes no rule. `Docs/ROADMAP.md` is not replaced until he approves this.

**Sources:**
- this session's own audit of saves, performance budgets, parallel work, the release window, checkpoints and the order of work;
- five helper audits, each checked against the code where this roadmap relies on it:
  - `audit/ATMOSPHERE_CLOCK_LIGHTS.md`;
  - `audit/SHOPS_OBJECTS_ECONOMY.md`;
  - `audit/UI_AUDIO_VENUES.md`;
  - `audit/POPULATION_HOUSEHOLDS.md`;
  - `audit/VEHICLES_COMBAT_POLICE.md`;
- the rules keeper's `RULE_CONFLICTS.md`.

The detail lives in those files. This one sets the order of work, the costs and what he decides.

**Labels:**
- **verified:** exists, works and is checked in Kesar.
- **adapt:** exists and works elsewhere, but needs work for Kesar.
- **partial.**
- **missing.**
- **proposed.**
- **deferred.**

A script existing is not a working feature. Almost every "adapt" item works only in the old desert arena, not in Kesar.

## 1. Where the project stands

- **Verified in Kesar (nine tiles, 768 x 768 m):**
  - 22 approved building designs on frozen placement ids;
  - streets, terrain and the river;
  - 256 m tile streaming with a floating origin;
  - solid walkers at 8, 16 and 24 per tier;
  - doors;
  - Save v2 with quit and continue;
  - 3 delivery jobs paid in demo credits, through one interaction resolver (E).
- **Checks:** every save, kill, damage and job test passes. Full checks pass except **KC-15**: the tightest lane can hold the player
  for 35.6 s.
- **Never measured: Kesar's rendered frame rate.** Every number is Studio processor time or a count against a budget. There are
  also no GPU numbers for night.
- **His verdict:** "The technical delivery system works, but I am not satisfied with the overall gameplay experience." His 23
  points come down to three things:
  - Kesar is silent, hard to find your way around and plain to look at;
  - shops and houses are fake or empty;
  - there is nothing to do but deliver.
- **The old arena game's systems run only in the desert, never in Kesar:**
  - car, traffic, police and stars;
  - guns and melee;
  - wounds and ragdolls;
  - props with grab and throw;
  - the Kirana v3 shop;
  - the minimap.

  The Kesar player is built without weapons or Health (`FPSKitKesarMain.cs:134`). The scene has no `LevelManager`, traffic or car.

## 2. Reusable systems and their limits

| System | Label | What stands in the way (where checked) |
|---|---|---|
| Save v2 (`SaveV2*`, `KesarSave`) | verified | an unknown section or field is silently dropped by an older build; every save writes every section (section 19) |
| Interaction resolver (`KesarInteract`) | verified | E only; Grab and Throw are names with no keys |
| Demo credits (`KesarCredits`) | verified | one currency; four separate money stores in the project; `Ledger.Apply` has no currency or balance check |
| Walkers (`KesarPeople*`, `KesarCitizen`) | verified | one city-wide cap covering 146-240 m, so about 10 are near the player on Medium; nobody indoors; no Health; processor over budget on High |
| Host authority (`NetSession`) | verified (solo) | asked by people and saves only |
| World clock (`GameClock`, `meta.gameDay`) | partial | the rate reads TIME-001; nothing advances it in Kesar; pause sets the time scale to 0 (`KesarPlayer.cs:100`) |
| Haze (`AtmosphericVisibility`) | partial | its bands scale with the radius (`:43`), so on Medium the haze starts at about 51 m; the sky above 15 degrees is untouched, hence the blue |
| Post effects | partial | Bloom and depth of field are stripped; post-processing may not run in the player at all (to check first) |
| Lights (`LampSet`, `LightBudget`) | adapt | no streetlight placements; the road and ground shaders take no extra lights |
| Sound | missing in Kesar | no Kesar script plays sound; the 37 demo WAVs (19 MB) were never imported and are local only (LFS is full) |
| Minimap (`Minimap`) | adapt | it reads `LevelManager` and `EnemyAI` and breaks with streaming; a new map is baked from the street and slot data |
| Shop flows (`ShopLedger`, `KiranaProto*`) | adapt | it finds targets once, uses world boxes, keeps its own save, cash and clock, and reads E and R itself. Kesar bakes goods into static meshes with no colliders (`FPSKitKesarNew.cs:107,122`) |
| Physics props (`PhysicsProp`, `PropInteractor`) | adapt | G and F are the main game's bomb and item keys (`ControlSettings.cs:49,53`) |
| Drivable car (`DrivableCar`) | adapt | takes E itself; assumes right-hand traffic and a left-hand-drive seat in about 8 places (WORLD-008 says left-hand traffic); street collision streams out under a moving car |
| Traffic (`TrafficDirector`, `TrafficCar`, `VehicleDriver`) | adapt | NavMesh steering; the G3a lane graph (78 lanes, 140 turns, 16 junctions) exists only in git-ignored `Build/WorldGen/g3a`; police can appear in view (`TrafficDirector.cs:199`) |
| Police and stars (`PoliceDirector`, `WantedLevel`) | adapt | officers come from `LevelManager.SpawnOutsider`; stars come with no witness |
| Guns, melee, wounds, ragdoll | adapt | written against `EnemyAI` and `Health`; walkers aren't on the layers the code looks for |
| Animation library (Mixamo Life clips) | partial | the clips exist; some are duplicated or missing (hand-over, fridge, shelf, police stances); furniture has no anchors (merged in the FBX) |
| Venues | missing | the builder refuses a design on an empty plot (`FPSKitKesar.cs:125`) |

## 3. Missing systems

These are missing altogether:
- sound in Kesar;
- a world clock that runs;
- the sky and haze palette by hour;
- streetlights and lit signs;
- a map;
- a legible HUD type;
- a density model and cheap far walkers;
- indoor people;
- real shop interactions in Kesar;
- item identity with one location;
- G and F in Kesar;
- a physical parcel and recipients;
- a multi-currency transaction service;
- the car, traffic, theft, combat, Health and respawn in Kesar;
- police officers and cars in Kesar;
- arcade stars;
- the mini-game framework;
- the basketball court;
- the club.

## 4. Dependencies

```
M0 Foundations: sound, post-effects check, Kesar keys, clock, money service, item ids, save guards,
                lane graph shipped, streaming hold for cars, rendered baseline
 ├─ M1 Look, time, way-finding: atmosphere, sky by hour, streetlights, HUD type, map
 │   └─ M2 Busier streets: benchmark 16-64, cost levels, density by place and hour, KC-15 attempt
 ├─ M3 Real shops and deliveries: one shop end to end, home storage, G/F hand, physical parcel, recipients
 │   └─ M6 Homes: residents, anchors, indoor activities (shares M3's storage and the recipients)
 ├─ M4 Vehicles: one car, parked cars, traffic on the lane graph, theft
 │   └─ M5 Combat and police: Health, melee, guns, reactions, respawn, officers, police cars, stars 0-5
 │       (needs his rule decisions; M3's impacts from thrown objects)
 ├─ M7 Activities: mini-game framework, basketball (needs M3's throw), then the club and its 2D game
 └─ M8 Release candidate
Art (Blender, his approval): police outfit and car livery from M1; club building at M7
```

The critical path, from the vehicles audit, is foundations → car → traffic → police → stars. Everything else runs beside it.

## 5. Milestones

The estimates come from the audits (ranges) plus this session's integration and release work. **Coding h** are agent working hours.
**Studio h** are wall time on the free Studio (warm Library; a full check round is 77 min). Laptop sessions are separate and at his
times. **Each milestone ends at a play-test of his, not at a passing check.**

| | Milestone | Contents | Coding h | Studio h | Art h |
|---|---|---|---|---|---|
| **M0** | Foundations and sound | Sound wired (S1-S5). Post-effects check (A0). The Kesar action profile: Grab, Throw and PutBack added at the end of `GameAction` with no default key, bound only in Kesar's controls copy; the main game is unchanged. World clock (B1). Money service with one currency (money M1, M2, M4). Item ids and one location (O1). Save guards: per-section versions, the repair group, writing only changed sections. Vehicles stage 0: lane graph as a TextAsset from the generator, layers, a streaming hold for cars. The rendered baseline on the laptop | 74-110 | 14-17 | 0 |
| **M1** | Look, time and way-finding | Visual proposals first (Blender mock-ups, four looks). Then: haze in fixed metre bands with sun in-scatter, height density, no edge and less indoors (A1-A3); sun, moon, ambient and sky from the clock (B2); about 240 streetlights from the street data with an id ledger, emissive heads, glow cards and a light pool (C1-C2); room lamps and lit windows per type after a proposal (C3); HUD typography and style; the map from the street and slot data (minimap, route line, full map) | 85-136 | 10-15 | 3-5 |
| **M2** | Busier streets | Benchmark of 16, 24, 32, 48 and 64 (one Studio job of 60-90 min). Cost levels S0-S2. Density by district, street, hour and shop activity. The one KC-15 attempt (collision stays on; the test unchanged) | 32-50 | 7-10 | 0 |
| **M3** | Real shops and deliveries | Mehta Sweets end to end: fridge-linked goods, take and put back, counter, shopkeeper (S1-S7). Till on the money service (M5). Home storage (O4). G carry and place, F throw with impact events (O5). Physical parcel, recipient hand-over, recovery when someone is missing (O6) | 106-170 | 16-24 | 0 |
| **M4** | Vehicles | One reliable car through `KesarInteract` (left-hand traffic, right-hand-drive seat, safe exit, views). Parked cars. Traffic on the lane graph with drivers, junctions and queues. Theft (vehicles stages 1-4) | 79-115 | 15-23 | 0 |
| **M5** | Combat and police | Health, melee, selected guns, reactions, defeat and clinic respawn (stage 5). Officers on foot and police cars, out of view only (stage 6). Arcade stars 0-5 with search and escape (stage 7). **Waits for his rule decisions** | 110-170 | 18-28 | 26-48 |
| **M6** | Homes | Anchor export (P3). Households as data for 12 homes and 4 shopkeepers (P4). Indoor activities on anchors with the Life clips (P5). Recipients as residents (P6). New clips (P7). Hour curves (P10) | 57-88 | 10-14 | his clip time |
| **M7** | Activities | Mini-game framework and solo basketball (31-51 h, 4.5-6 Studio h). Then the club venue and an original 2D zombie game (39-71 h, 4-5 Studio h) | 70-122 | 9-11 | in coding |
| **M8** | Release candidate | Menus in the new style; release build settings; `com.unity.pipeline` and `MCPForUnity.Runtime.dll` out; licence re-audit; traffic check; Windows and Linux; clean-machine runs | 25-35 | 10 | 0 |
| | **Total** | | **about 640-1,000** | **about 110-150** | **about 30-55** |

**Biggest risks to the estimates:**
- M5: combat in a crowd, against the contact rules;
- M4: no car has driven the lane graph yet;
- M3: a shop rebuild touches the approved designs' export;
- the GPU at night, which has never been measured.

## 6. The minimum enjoyable first demo

Listed in priority order: the last line is cut first if time runs short.

1. Kesar with sound, a map and a HUD that reads well. Day and night, with lit streets and a dusty sky (M0, M1).
2. Busy streets: the bazaar crowded, back lanes moderate, quieter at night (M2).
3. Mehta Sweets and Patel Kirana working for real (fridge, counter, shopkeeper). The 3 deliveries go to real recipients and stay
   optional (M3).
4. One drivable car, parked cars, traffic with drivers, and car theft (M4).
5. Fighting with reactions; police from patrol to a pursuit; escape, defeat and respawn (M5, up to 3 stars if 4-5 are late).
6. The four homes on the delivery route lived in (M6, a subset).
7. Solo basketball, 25 m from home (M7, first half).

**Minimum demo cost:** about 570-890 coding h and 100-140 Studio h (the total without the club, the 2D game and 8 of the 12 homes).

## 7. Deferred to updates after the demo

- The club and its 2D zombie game (unless M7 lands early).
- A second currency, rate fluctuation and the exchange counter. The service is built for them in M0, so they're data.
- Stars 4 and 5, if late.
- Witnesses with wireless reports, records, arrest and prison, and the Crime-Data Station (the LAW rules).
- Whole-day schedules for every house.
- NPC conversations and memory; any LLM.
- Vehicle storage, NPC inventories, theft of stored items.
- Co-op play; vehicle, property and banking purchases.
- Android; new districts.

## 8-10. Hours, Studio time and calendar

**Throughput:**
- **Coding:** 640-1,000 h over four code lanes at about 8 productive hours each a day is roughly 20-32 working days of pure coding.
- **Studio:** 110-150 h of jobs on one machine, one at a time. At a realistic 8-10 useful hours a day with waits and reruns, that's
  12-19 days of Studio, spread across the whole period.
- **His play-tests:** 7 stops, each 1-3 days to play and answer, plus one rework round after two of them.

| Period | Lane 1, integration | Lane 2, world | Lane 3, vehicles | Lane 4, people and combat |
|---|---|---|---|---|
| 24 Dec-3 Jan | M0 keys, money, items, save guards, sound | A0, clock, mock-ups (PT-0) | stage 0 | benchmark plan, anchor export plan |
| 4-17 Jan | HUD type, map | M1 atmosphere, lights | stage 1 car, parked cars | M2 benchmark, density, KC-15 |
| 18 Jan-7 Feb | M3 shop, storage, hand | M1 night extras, then M7 framework | stage 3 traffic, theft | M6 households, indoor life |
| 8 Feb-7 Mar | M3 delivery, recipients | M7 basketball (club if time) | stage 6 police cars | M5 combat, officers, stars (with lane 3) |
| 8-21 Mar | M8 release candidate | fixes | fixes | fixes |

## 11. Rule conflicts and decisions needed

**Rules.** The full list is the rules keeper's `RULE_CONFLICTS.md`. These block work:
- **PROTOTYPE-006:** vehicles, combat and police are banned from the demo today. It must be revised or retired before M4, M5 or M7.
- **PROTOTYPE-004/005:** which `later` rules move into the demo.
- **NPC-008:** may walkers be hurt by guns, punches and cars, with bumps staying harmless?
- **LAW-001..003, 008, 009:** the arcade crime model. Options are in the vehicles audit, section 9.
- **POLICE-003:** "busted", or no arrest.
- **TIME-001..003:** the clock in the demo, the day length, catch-up while closed, and pause.
- **ECON-004:** a new money owner, defeat cost, rewards.
- **LIFE-008:** a recipient inside, with the doorstep as fallback.
- **WORLD-009:** the haze bands.

Fixes that follow existing rules, with no option needed:
- WORLD-008: left-hand traffic in all car code;
- PROTOTYPE-002: police spawn out of view;
- FEAR-003 is kept.

**This session's requests** are in `Docs/rules/REQUESTS.md`: an NPC-006 persistence cap, stars on quitting, TIME-002 catch-up. Each is
built so both answers are a setting or a switch:
- the cap defaults to none;
- a stars save hook is off by default;
- the catch-up step can be skipped.

**His other decisions,** grouped:
- *Look:* the haze bands; the dusty ochre-grey sky; no bloom with glow cards, or bloom on Medium and High; lamp colours by street
  class; the night light budget (0, 12 and 24 real lights proposed); lit windows per type; the start hour; the four mock-ups.
- *Time:* the day length to try (30, 45, 60 or 120 min, as a host setting; TIME-001 stays 120 until he changes it); whether pause
  stops the clock.
- *HUD and map:* a pixel face for headings only, with a legible body face (for example Noto Sans with Devanagari and Gujarati);
  north-up or heading-up; M for the full map.
- *Sound:* may the 37 WAVs be imported and committed through LFS? LFS is full; the other option is keeping them
  local, backed up by `Tools/backup-untracked.sh`, and copied into each build by the build step.
- *Keys:* G grabs or places and F throws in Kesar only; where put-back goes once R reloads.
- *Shops:* Mehta Sweets first; shopkeeper, self-checkout or both; one kaju katli product (260 or 250).
- *People:* replace the fixed 8/16/24 cap with a density model under a per-tier budget (numbers after the benchmark); keep walkers
  out of lanes under 1.22 m; the 12 homes and 4 keepers; how anchors are exported (laptop Blender, or a repack of frozen designs).
- *Clips:* Mixamo with his login, or mocap; the Mixamo and Survivalist licences.
- *Police:* a mood board for the outfit; the base car (the audit suggests the Mira saloon, but no Mira or Rivan approval is recorded,
  and those are another session's untracked copies); light colours; give-way or signals at the 19 signal crossings.
- *Placements:* kerbside parking as new placements on the frozen layout; whether the Crime-Data Station goes into the nine tiles;
  the venue plots (court SLT-001624; club SLT-000011, SLT-000054, SLT-001629 or SLT-001636; recreation SLT-000012).
- *Activities:* does the world run during a mini-game? Rewards, caps and fees for the arcade and the court.
- *Money:* the currency names, symbols, digits and regions; one currency in the demo; 1 credit = 1 major unit of which currency.
- *Machines:* laptop time for the baseline (about 45 min), the mock-up check, the shop export (about 30 min) and the rendered shop
  trip (about 1 h). Blender on the Studio, or the laptop only.

## 12. Agents

**Four code lanes plus art.**

| Lane | Owns | Never edits |
|---|---|---|
| **1. Integration** (this session) | `KesarPlayer`, `KesarInteract`, `KesarJobs`, `KesarUI`, `KesarSave*`, `KesarCredits`, the money service, items, shops and storage, the map, audio, `FPSKitKesarMain`, the Studio queue, M8 | other lanes' new files |
| **2. World look and activities** | `KesarClock`, `KesarSky`, the atmosphere shaders, the streetlight generator and `WorldPlan/layers/lights.json`, the `atmosphere` and `clock` blocks of `WorldSettings.json`; later the mini-game framework, the basketball court and the club | `designs.json`, `perf.json`, approved designs, the road generator's output |
| **3. Vehicles** | a Kesar wrapper or copy of the car, traffic, theft and police-car files; the lane graph TextAsset from the G3a generator | the arena versions' behaviour, which must keep passing their checks |
| **4. People and combat** | `KesarPeople*`, `KesarCitizen`, households, Health for walkers, combat in Kesar, officers on foot, the stars | the HUD and save files (asks lane 1) |
| Art (Blender, when he allows it) | police outfit, police livery, the club building, each in its own approval folder | approved models (`BuildingApproval/*` sources, `KesarSet_v2`, `PatelShop`, vehicles) |

**Why four and not ten:**
- The free Studio runs one job at a time.
- One builder regenerates the Kesar scene at a time.
- Lanes 3 and 4 share the crime join at stage 7.

The vehicles audit allows at most two agents across vehicles and combat; lanes 3 and 4 are those two. Testing (group H) stays in
each lane, through the stage tests and `Verify*` checks, with one full round per milestone run by lane 1. Start with lanes 1-3; add
lane 4 when the M2 benchmark plan is approved.

**Working rules:**
- One branch per lane off this branch. Lane 1 merges after each lane's checks pass. Nothing goes into `main` without his approval.
- Shared files are edited only through their owner: `WorldSettings.json` (each lane its own block), `FPSKitBatch.cs` (each check in
  its own partial file), `kesar-save.sh` (each part in its own file).
- Other sessions' uncommitted files stay untouched.

## 13. Performance risks and how they're handled

| Risk | Handling |
|---|---|
| No rendered frame rate for Kesar | the M0 laptop baseline before any density change, and after each milestone |
| No GPU numbers for night | the M1 night walk on the laptop per tier; Low uses emissive and ground quads only (Forward, 4 lights per object) |
| Walker processor cost already over on High | cost levels S0-S2 (cheap far walkers without contact); contact only near; the benchmark before any count changes |
| Medium bazaar at 584k of 600k triangles with 16 people | far walkers at the cheapest level; draw distance per kind inside the haze edge |
| Traffic and police | pooled; lane-following beyond 40 m; physics only near; counts per tier |
| Save cost grows with objects and NPCs | write only changed sections (M0) |
| Haze mistaken for culling | each new kind of thing gets its own draw distance |
| Physics props | asleep beyond 28 m; a live cap per tier |
| Shader variants (extra lights in road and ground shaders) | counted in each Studio build; kept to the needed keywords |
| KC-15 worse in denser crowds | the attempt in M2; new walkers kept out of the narrowest lanes while the player is there (his decision) |
| Shadow shimmer from a moving sun | stepped sun updates |
| A check passing because something was switched off | never; anything a player would notice is said plainly |

## 14. Multiple currencies

Built in M0 with one currency; more currencies are data. Details are in the shops audit, section 5.

- **One `Money` service** over the Save v2 ledger owns purchases, payments, transfers, exchange, refunds, validation and repeated-id
  refusal.
- **Amounts** are whole minor units (`long`) per currency.
- **Currencies are data:** id, name, symbol, digits, region, rate bounds and volatility. No names are chosen without him.
- **Rates** move once per game day as a bounded, seeded walk, so they're reproducible offline. Only the last update day is saved.
- **Exchange** always rounds in the counter's favour and charges a spread. A property test proves no round trip gains.
- **Today's credits** move by one transaction (`migrate:econ004:v1`) into the first currency; nothing earned is lost.
- **Save:** the ledger section's version is raised so an older build opens read-only. The ledger, jobs and shops sections form a
  repair group. `SaveMigration.Version` is untouched.

## 15. Occupied households

From the population audit, section 5. Kesar has about 2,200 dwellings (6,600-15,500 people at 3-7 each), so only statistics can hold
the city.

- **The demo occupies 12 homes and 4 shopkeepers on the route:** the player's home, the three recipients, the Patel family and the
  chai stall among them.
- **Residents are permanent records** with a home slot.
- **Activity comes from the clock** and a schedule, never saved.
- **Only the building the player is in, or at the door of, runs in full.** Indoor people count against their own per-tier budget.
- **Anchors** (sofa, bed, stove, counter, fridge) are stored by placement and part id. They need an export step, since furniture is
  merged in the FBX.
- **One record is one place:** the schedule service alone puts a resident anywhere, so nobody is at home and at work at once.
- Everything is built so conversations, memory and personality can attach later. No LLM.

## 16. Police and civilian vehicles

From the vehicles audit, sections 6-8.

1. Ship the lane graph as data.
2. Make one car work in Kesar through `KesarInteract`. That means left-hand traffic and a right-hand-drive seat, a streaming hold so
   the street is solid under a fast car, and an exit check against walls.
3. Then parked cars.
4. Then pooled traffic with seated drivers, which slows at junctions, queues and stops for pedestrians.
5. Then theft: the driver flees or resists, and the owner never duplicates.

Police cars are traffic cars with a role and a livery (white and indigo, light bar, siren). They come from an approved body once he
picks one, and are never spawned in view. Officers on foot are the approved citizen bodies in a modular uniform (mood board first).
They patrol at 0 stars, and their numbers are capped per tier.

## 17. Physical objects and storage, in order

From the shops audit, section 4, and `Docs/OBJECT_INTERACTION_AND_STORAGE.md`.

1. **O1:** item definitions and instances, with one location each.
2. **O2:** the Kesar keys.
3. **O3:** one working shop. A closed fridge blocks access; goods are linked to the cooler door in the export.
4. **O4:** home storage.
5. **O5:** the hand: G grabs and places, F throws, never through walls, with impact events for reactions.
6. **O6:** the physical parcel and the Mehta delivery.
7. **O7-O8:** vehicle boots, NPC inventories and co-op, deferred.

Streaming, save, kill and origin-shift tests come with each step.

## 18. Visual direction (to be shown to him before it's adopted)

- **Atmosphere:**
  - near bands fixed in metres on every tier, with only the far end changing per tier;
  - clear to about 30 m, a warm sand haze from 30-80 m, stronger and less saturated to the visibility edge;
  - landmark silhouettes always on;
  - height-weighted dust near the ground, less indoors, no visible edge;
  - a few pooled local dust puffs, with wind.
- **Sky:** a dusty ochre-grey sky by day, never clear blue overhead, with a warm horizon gradient and sun in-scatter. Sunset is
  amber; night is a deep blue-grey with a dim moon.
- **Post effects:** whether they run in the player is checked first. The proposal is no bloom and no depth of field in the demo, with
  glow cards for lamps.
- **Night city:**
  - sodium-warm lamps on old lanes and the bazaar, cooler LED on main roads;
  - emissive heads everywhere, real lights pooled to the nearest 0, 12 or 24 (Low, Medium, High), shadowed lamps only on High;
  - lit shop signs;
  - lit windows per type after a proposal.
- **HUD:**
  - the approved pixel style for headings only, with a legible body face for sentences and numbers;
  - a north-up minimap with the route line, M for the full map;
  - clear hierarchy: objective, then prompt, then money;
  - no developer text.
- **How it's shown:** Blender mock-ups of the approved street (four looks: morning, dusty afternoon, sunset, night) at no laptop
  Unity cost. Then one laptop capture once the code exists, at a time he picks.

## 19. Saves and persistence

- **Save v2 has places ready for nearly everything:**
  - meta with `gameDay`;
  - characters with inventory;
  - per region: buildings, households, doors, containers, furniture and ground items;
  - NPCs per region;
  - the ledger;
  - jobs.
- **New sections are needed for:** vehicles, entertainment scores and shops.
- **Fields go into existing sections for:** health and wanted state (in characters and story).

**Two findings set how new data is added:**

1. **A build that doesn't know a section or field drops it on its next write** (`SaveV2.Apply` ignores unknown names). Each section
   gets its own version, and only the changed one is raised (Save v2's own number, never `SaveMigration.Version`). An older build
   then opens the save read-only. A check fails if a section has no reader. Payments and what they buy form one repair group
   (`ledger`, `jobs`, `shops/*`), with kill and damage tests on isolated data first.
2. **Every save writes every section.** That's 26 ms on its own thread today and 0.38 ms of the main thread at worst. In M0, only
   changed sections are written; the manifest's hash per section lets an unchanged one keep its file.

**What is saved:**

| Data | Saved | Where |
|---|---|---|
| Player place, health, inventory | yes | `characters/<id>` |
| Balances, transactions | yes | the ledger, with a currency per account |
| Exchange rates | the last update day only; rates come from the seed | ledger |
| World time | the game day, the real time of the save (for TIME-002 catch-up, or a recorded demo exception) and the day length (TIME-001) | `meta` |
| Player-owned or moved vehicles | yes, by entity id | new `vehicles/<region>` |
| Traffic and filler parked cars | no | rebuilt from data |
| Household storage, moved objects | yes | `buildings/<region>` |
| Shop stock | yes | new `shops/<region>` |
| Job progress | yes | `jobs` |
| High scores | yes | new `scores` |
| Wanted level | his decision: cleared on quitting (proposed), or a field in `story` | — |
| Criminal records | deferred with the LAW rules | — |
| Residents | identities with a home; activity comes from the schedule | `npcs/<region>` |
| Passers-by | no, unless one becomes persistent (NPC-006, capped by his decision) | `npcs/<region>` |

**Unchanged:** `SaveMigration.Version`, the FP1.5 save folder, his saves and his earned credits.

## 20. Performance budgets

**Per tier (FP1_PLAN, provisional):**

| | Low | Medium | High |
|---|---|---|---|
| Frame rate | 30 fps (95 % under 33.3 ms) | 60 | 60 |
| Draw calls, all / buildings | 150 / 110 | 500 / 400 | 1,500 / 1,000 |
| Triangles, all / buildings | 150k / 70k | 600k / 365k | 1.5M / 1,010k |
| App memory | 1.2 GB | 2.5 GB | 4 GB |

**Measured (Studio processor, editor, shared machine, 2026-12-23):**
- walkers: 0.16 ms for 4, 0.50 ms for 16, 0.83-0.92 ms for 24;
- a crowd of 24 with the player pushing through: 2.27 ms;
- a save: 0.38 ms of the main thread;
- High's worst case: 1,507,968 triangles, 0.5 % over.

**Proposed new budgets, as starting numbers for the benchmarks.** None is adopted until measured and approved.

| Item | Low | Medium | High |
|---|---|---|---|
| Walkers near, full (his numbers today) | 8 | 16 | 24 |
| Walkers far, cheapest level, no contact | 0 | 16 | 32 |
| People indoors | 2 | 4 | 6 |
| Police on foot (0 stars / pursuit) | 1 / 2 | 2 / 4 | 3 / 6 |
| Traffic cars moving | 3 | 6 | 10 |
| Parked cars drawn | 8 | 16 | 24 |
| Police cars in a pursuit | 1 | 2 | 3 |
| Live physics props | 10 | 20 | 40 |
| Real-time lights at night | 0 | 12 | 24 |
| Shadowed lamps | 0 | 0 | 0-2 |
| People, traffic and police processor time | 1.0 ms | 1.5 ms | 2.0 ms |
| Physics | 1.0 ms | 1.5 ms | 2.0 ms |
| Main thread on a save | 2 ms | 2 ms | 2 ms |
| Longest stall on a tile load | 50 ms | 33 ms | 33 ms |

**Known problems carried, never hidden by switching things off:**
- KC-15;
- walker processor cost;
- High's worst-case triangles;
- walk stops (KW-03);
- stripped Bloom and depth of field.

## 21. Parallel work

Section 12. One Studio job at a time, queued through lane 1. A lane never rebuilds the Kesar scene while another lane's job is running.

## 22. The paused release-candidate tasks (27-30 December)

| Task | Still matters? |
|---|---|
| Release build settings (no development build, debug files, review keys or counters) | yes, at M8 |
| Removing `com.unity.pipeline` and `MCPForUnity.Runtime.dll` | yes, at M8 |
| Bloom and depth of field | yes, sooner: checked in M0 (A0), decided in M1 |
| Sounds behind settings | yes, moved to M0 (his point 1) |
| Branding "KESAR — First Shift" | his call; the name may change with the direction |
| The one KC-15 attempt | yes, moved to M2: denser crowds make it worse |
| The network traffic check | yes, at M8 |
| The Windows release build | yes, at M8; a development Windows build after M1 and M4 |
| The menus | yes, at M8, in the new HUD style |

## 23. Release window and his play-tests

**Proposed public release window: April 2027.**
- **Earliest:** late March, if every play-test passes at the first try and the rule decisions come within a week.
- **Realistic:** mid April to mid May, allowing one rework after two play-tests and the unknowns: GPU at night, traffic on the lane
  graph, combat in a crowd.

Nothing is published without his approval.

| Stop | After | He judges |
|---|---|---|
| **PT-0** | M0 mock-ups (pictures, no build) | atmosphere and sky (four looks), the HUD font and style |
| **PT-1** | M0 + M1 | walking Kesar at morning, sunset and night: sound, haze, lamps, map, HUD |
| **PT-2** | M2 | how busy the streets feel, and whether the frame rate holds |
| **PT-3** | M3 | Mehta Sweets: fridge, counter, carry, throw, a delivery to a real recipient |
| **PT-4** | M4 | driving, traffic, stealing a car |
| **PT-5** | M5 + M6 | a fight and its reactions, a police pursuit and escape, the lived-in homes |
| **PT-6** | M7 + M8 | basketball, then the release candidate on Linux and Windows |
