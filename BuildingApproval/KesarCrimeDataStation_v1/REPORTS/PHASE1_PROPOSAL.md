# Kesar Crime-Data Station: Phase 1 proposal (checkpoint 1)

Status: **programme, layout and plan checks only.** Nothing is modelled, nothing is in Unity, and nothing is committed.
Asked for by Ishaan on 2026-12-10: "a crime-data station (like a futuristic police station)".

## 1. What it is

Kesar's police station in about 2300: a civic building where law and order and the district's crime data meet. Its
four zones are:
- **The public front:** anyone may walk in to report a crime, pay a fine, see their record or ask for help.
- **The secure middle:** custody, interviews and evidence.
- **The crime-data floor:** where the city is listened to and watched, and where criminal histories live.
- **Service at the back:** the patrol vehicle bay, armoury and impound yard. A drone deck is on the roof.

It ties the vision's "crime and law" system (wanted status, criminal history, fines, courts, standing, reputation) to
a place the player can visit, or break into.

**Its 2300 identity comes from the world's people living by hearing.** The station's core is a **listening wall**: a
control room where operators follow the district by sound (gunshots, crashes, raised voices, sirens) as much as by
camera. That makes the game's sound-hunting theme part of how the law works:
- loud crimes are heard and dispatched faster;
- quiet ones may never reach the wall.

Public design is hearing-first:
- an audible beacon at the door;
- a tactile line from the footway to the reception counter;
- voice kiosks;
- anti-skid floors.

## 2. Real references (programme only; nothing copied)

- **Indian model police-station guidance** (BPR&D draft standards for modern police station buildings; the MHA
  smart-station concept report; BPR&D accessibility guidance under the Accessible India Campaign, June 2023):
  - a reception for visitors;
  - a separate office for women personnel with its own toilet;
  - a rest room for the officer in charge;
  - lock-ups under CCTV;
  - a malkhana (evidence store) and record rooms with modern storage and sample freezers;
  - a gym for personnel;
  - anti-skid flooring;
  - tactile guiding paths at least 300 mm wide.
- **Gujarat's district command-and-control rooms** (VISWAS / NETRAM: district control rooms linking city CCTV,
  body-worn cameras and drones to a state hub): the precedent for a local station feeding a city-wide data network.
  Here that becomes the listening wall and the data vault.
- **Kesar conventions** (`BuildingApproval/CONVENTIONS.md`):
  - real-height barriers, no invisible walls;
  - 1.15 m parapets and rails;
  - compound walls of 1.5 m in front and 1.8 m elsewhere;
  - gates opening inward;
  - English-only signage (the inspection build's rule).

## 3. Plot and massing

- **Plot:** 28 × 34 m on Station Road, south side.
- **Forecourt:** an open public forecourt (22 m) with a sign, bench, planters and a voice box.
- **Vehicle drive:** a gated drive along the east side to the walled impound and vehicle yard at the back. The west
  side is a garden strip. Compound walls are 1.8 m on the sides and back, plus a 1.5 m front fence beside the forecourt.
- **Building:** 22 × 18 m, two storeys of 3.6 m (civic storey heights) on a 0.45 m plinth.
  - A 10 m columned portico in front, with a balcony over it.
  - A dog-leg stair (22 risers of 0.164 m, 0.27 m treads) from the secure corridor to the roof.
  - A drone deck, solar canopy, water tank and AC units on the roof.

## 4. Programme

| Floor | Zone | Rooms |
|---|---|---|
| Ground, front | **Public** | Portico (audible beacon, tactile line); public hall (10 × 7 m: reception counter, fines and records kiosks, waiting benches); women's help desk; duty officer and complaints; officer in charge; statement room (recorded) |
| Ground, middle | **Secure** (staff card door) | Secure corridor; lock-up (men); lock-up (women); interview room (observed); evidence store (malkhana, logged access); washrooms (one accessible); stair |
| Ground, back | **Service** | Patrol vehicle bay (4 m shutter, ramp to the yard); armoury (logged); power, cooling and backup |
| First, front | **Crime-data floor** | Crime-data control room (10 × 7 m, the listening wall and city feeds); data vault (records servers, two-person rule); records and criminal history; video court link |
| First, back | **Staff** | Corridor; rest room (men); women's staff room; gym; washrooms; mess and pantry; investigation team |
| Roof | | Drone deck; stair cabin; solar canopy; mast and plant |

There are 42 spaces in all. Anchors (where NPCs work and the player is served):
- reception officer;
- women's desk officer;
- visitors waiting;
- the fines kiosk;
- custody;
- control-room listener;
- vault technician;
- drone pilot;
- vehicle-bay officer;
- co-op arrival.

## 5. Plan checks (Tools/blender/building_check.py, the shared checker, used read-only)

| Check | Result |
|---|---|
| Spaces reached: player r 0.3 / resident r 0.3 / Humanoid r 0.5 (today's bake) | **42 / 42 / 15** of 42 |
| Openings passed by a resident | 52 of 52 |
| Collision gaps, boundary gaps, floor holes, loose wall tops | 0, 0, 0, 0 |
| Door swings into furniture, furniture into walls or each other | 0, 0, 0 |
| Stair headroom (worst) | 2.56 m |
| Colliders (simple boxes) | 431 |
| Routes | visitor: street to fines kiosk, 16.7 m; officer: vehicle bay, evidence store, corridor, stair, control room, drone deck, 65.0 m |

As in every Kesar building, the 0.5 m Humanoid bake can't pass 1.0 m doors. The station supports the Resident
agent-type decision already recorded.

## 6. Gameplay it enables (systems that exist or are planned)

| Player action | Links to |
|---|---|
| Report a crime, ask for help (women's desk, complaints) | NPC dialogue, reputation; host ledger for any fee |
| Pay a fine, see your record, clear a minor offence | `ECONOMY.md` ledger (one transaction with an id), criminal history per country (`GAME_VISION.md`) |
| Surrender to end a wanted status; be held in a lock-up; be released or sent to court (video court link) | `WantedLevel`, `PoliceDirector`; courts (vision) |
| Recover an impounded vehicle from the yard (fee) | `ECONOMY.md`: impound only when justified, a recovery charge |
| Where patrols and drones come from | `PoliceDirector` dispatch origin; drone deck |
| Break in (the 35% action): the evidence store, the armoury, the data vault (erase or steal a record) | Wanted level, reputation, story hooks |
| How fast crimes are noticed | The listening wall: loudness and distance decide whether a crime reaches the station. A design note for the wanted system, not built |
| Co-op | Host-authoritative, like every outcome (`MULTIPLAYER.md`) |

The physics props (approved architecture) apply here too: desks, chairs, monitors and the server racks follow the same
damage and persistence rules.

## 7. New library items it needs (later phases, each to budget)

These are civic and security fit-out items, which I propose to own:
- lock-up bench and barred door;
- server rack (a vault row);
- the listening wall (screen and sound panels);
- reception counter with a glass screen;
- fines and records kiosk;
- interview table with a mic;
- evidence shelving and sample freezer;
- weapons locker;
- drone pad and drone;
- barrier gate.

Office furniture (desks, chairs, almirahs, benches) reuses the library. Plans use stand-ins until then: shelves for
racks, a wall screen for the listening wall.

Codex may later be asked for a station colour scheme and an English signage set.

## 8. Decisions for Ishaan

1. Approve the programme and layout, or change them: the rooms, the 28 × 34 m plot, two storeys, a drone deck.
2. Where in Kesar: Station Road near the bazaar or the transit stop (it needs road access for patrols).
3. How explorable:
   - (a) the public front open, the rest staff-only and enterable by force or stealth (recommended);
   - (b) everything open;
   - (c) the public front only.
4. The listening wall: may crimes reach the police by sound, so a quiet crime can go unnoticed? This is a design
   direction for the wanted system later, not built now.
5. Next step on approval: Phase 2 (the detailed layout, the new library items, Codex textures), then the Blender
   model and checkpoint 2, following the bungalow's workflow.

## Sources

- BPR&D publications (standards for modern police station buildings; accessibility guidelines): https://bprd.nic.in/page/other_publications
- MHA smart police station concept (India TV News): https://www.indiatvnews.com/amp/news/india/mha-drafts-plan-for-a-smart-police-station-48311.html
- Smart police stations (Deccan Herald): https://www.deccanherald.com/india/smart-police-stations-making-2087854
- Gujarat VISWAS / NETRAM (DeshGujarat): https://deshgujarat.com/2023/12/15/10500-cctv-cameras-being-installed-across-gujarat-under-viswas-project/
- Surat NETRAM control room (Asianet Newsable): https://newsable.asianetnews.com/amp/india/surat-gets-aipowered-netram-police-control-room-with-1640-cameras-articleshow-4xyprln
- Gujarat AI police control room (Business Today): https://www.businesstoday.in/technology/news/story/gujarats-new-police-control-room-will-be-powered-by-ai-502627-2025-11-18

## 9. Agreed with the Unity walkthrough session (2026-12-10)

- **Ownership:** the civic and security items are mine, under new type names that don't clash with the shop or fit-out
  items.
- **Blocking boxes:** every blocking item 0.4 m tall or more gets a blocking box in my own module,
  `Tools/blender/civic_items.py` (a `CIVIC_FURNITURE` dict). The walkthrough's collider export reads it alongside
  `BL.FURNITURE`.
- **Doors and lockers opened with E:** they follow the cabinet-kit naming, `HINGE_cab_<piece>_<L|R|main>` then
  `Door_cab_...`, with 0.85 m clear in front of each.
- **Lock-up bunks:** 0.71 m clear on one side and at the foot, reachable from the door. `Tools/bed-preflight.sh` checks
  this once a blend exists.
- **Inspection walkthrough:** the station joins `inspection_set.py` only after Ishaan approves it.

## 10. Checkpoint 1 approved (2026-12-10): Phase 2 changes and decisions

**Layout**
- **Reception and fines are easy to find.** The reception counter faces the main doors, 4.8 m straight ahead on the
  tactile line. Two free-standing fines and records kiosks are the first thing on the right inside the doors. An audible
  beacon says "Reception ahead, fines and records to your right".
- **Patrols and custody never cross the public queue.**
  - Prisoners arrive from the patrol bay through a new **custody entry** (0.0-1.5 m, carved from the evidence store)
    into the secure corridor.
  - The public hall's secure door is staff only and opens into the hall, never into the corridor.
- **The forecourt and the patrol drive are fenced apart** (1.5 m). Patrols have two road accesses, neither through the
  forecourt:
  - the gated drive from Station Road;
  - a two-leaf gate from a rear service lane with a yard barrier.
- **Fixed for the 0.5 m Humanoid agent:**
  - the stair is 3.0 m wide (1.39 m flights) with a 1.34 m half landing;
  - the lock-up doors are 1.2 m (wide enough for an escort);
  - corridor doors open into their rooms, never into the 2 m corridor.

**Location:** Station Road near the bazaar. Pedestrians arrive along the footway from the shops to the west; patrols use
separate road access to the yard. The exact parcel is reserved when the district street plan is ready. The rear lane's
link to the street network is checked then too.

**Exploration (option A).**
- The public front (forecourt, portico, public hall, kiosks, women's desk) is free to enter.
- Staff rooms, the control room, lock-ups, the evidence store, armoury and data vault are real interiors behind doors
  marked `restricted` in the layout. They are inspectable in the walkthrough.
- Staff permissions, stealth and police responses come in a later gameplay phase.

**Listening wall: how crimes reach the police (design rule for the wanted system later)**
- **Sound can alert the station.** A loud event (a crash, a gunshot, a scream) heard within range gives an operator a
  *location to investigate*. It never automatically identifies an offender.
- **Identification needs evidence:** a witness, a report, a camera, a recovered item or an officer's own observation.
- **Quiet crimes can go unnoticed.** A silent household theft stays unknown until a witness, a report or other evidence
  reveals it.
- **Unpaid shop exits keep their existing rule** (kirana v3): the shop records the unpaid items even when the player
  leaves silently. Later payment settles **only the matching outstanding amount**. It never clears unrelated debts or
  thefts.

## 11. Route results (required routes, intended NPC sizes)

| Route | Player r 0.3 | Resident r 0.3 | Humanoid r 0.5 |
|---|---|---|---|
| R1 street (from the bazaar) to the reception desk | 18.7 m | 18.7 m | **18.7 m** |
| R2 custody: patrol yard, bay, custody entry, corridor, lock-up | | 26.8 m | **27.3 m** |
| R3 staff: patrol bay, custody entry, corridor, stair, control room | | 33.1 m | **35.0 m** |

**Every required route completes at 0.5 m.**

At 0.5 m, 17 rooms behind standard 1.0 m doors stay unreachable. None is on a required route:
- ground floor: women's desk, complaints, officer in charge, statement, interview, evidence store, washrooms, armoury,
  plant;
- first floor: vault, records, court link, rest room, women's staff room, washrooms, mess, investigation team.

All of them pass at 0.3 m (the Resident agent prototype). Full tables: `phase2_checks.md` (0.3 m) and
`phase2_checks_humanoid_r05.md` (0.5 m).

**Civic items** (my module `Tools/blender/civic_items.py`, `CIVIC_FURNITURE` boxes for the shared collider export):

| Item | Where |
|---|---|
| reception counter | public hall |
| fines kiosk ×2 | public hall |
| lock-up bunk ×2 | 0.71 and 0.74 m clear at the foot and the side, reachable from the door |
| interview table | interview room |
| evidence shelving ×2, sample freezer | evidence store |
| operator desk ×5 | control room |
| listening wall ×2 | control room, either side of its door |
| server rack ×10 | data vault, two rows |
| drone pad, patrol drone | roof |
| CCTV pole, barrier gate | site |

The armoury's weapons lockers are steel almirahs, so they open with E using the agreed cabinet-kit naming.

## 12. Rooms the 0.5 m Humanoid agent can't reach, by intended occupant (Ishaan, 2026-12-10)

Every room below passes at 0.3 m (the Resident agent prototype). NPCs assigned to these rooms must use an agent type
that can walk the route: Resident r 0.3, or a door widened to at least 1.2 m.

| Floor | Room | Intended occupants | Door |
|---|---|---|---|
| GF | Women's help desk | women's desk officer; visitors | 1.0 from the public hall |
| GF | Duty officer and complaints | duty officer; complainants | 1.0 from the hall; 1.0 to the corridor |
| GF | Officer in charge | station house officer; visitors by appointment | 1.0 from the hall |
| GF | Statement room | investigating officer; witnesses | 1.0 from the hall and the corridor |
| GF | Interview room | investigating officer; suspect under escort | 1.0 from the secure corridor |
| GF | Evidence store | evidence clerk (malkhana in-charge) | 1.0 from the corridor; 1.0 from the bay |
| GF | Washrooms (one accessible) | staff; visitors | 1.0 |
| GF | Armoury | armourer; officers drawing weapons | 1.0 from the vehicle bay |
| GF | Power, cooling and backup | maintenance technician | 1.0 from the vehicle bay |
| FF | Data vault | vault technician (two-person rule) | 1.0 from the control room |
| FF | Records and criminal history | records clerk | 1.0 from the control room |
| FF | Video court link | court liaison officer; accused under escort | 1.0 from the corridor |
| FF | Rest room (men) | off-duty officers | 1.0 |
| FF | Women's staff room | off-duty women officers | 1.0 |
| FF | Washrooms | staff | 1.0 |
| FF | Mess and pantry | staff; cook | 1.0 (also from the rest room and investigation) |
| FF | Investigation team | investigators | 1.0 |

The three required routes (public to reception, custody to lock-up, patrol to control room) pass at 0.5 m. Ishaan
asked for them to be verified with the actual Unity agents at integration; that is the walkthrough session's work.

## 13. Finish-pass priorities (Ishaan, 2026-12-10)

1. A **recognisable entrance sign**: English only, readable from Station Road and the bazaar footway.
2. **Distinct fines and records terminals**: each kiosk clearly labelled and coloured, not the same white box.
3. A **listening wall that reads clearly from an operator's seat**: waveform and map screens legible at desk distance.

## 14. Finish pass (Ishaan, 2026-12-10)

Pipeline:
- `Tools/blender/crime_station_textures.py` draws the graphics (English only).
- `Tools/blender/crime_station_finish.py` opens the model, renders BEFORE, applies the finish, renders AFTER from the
  same cameras, and saves `MODEL/v1.blend`. The pre-finish file is kept as `MODEL/v1_prefinish.blend`.
- Before and after pairs are in `RENDERS/COMPARE_FINISH/`.

**Kesar civic identity:**
- Police indigo for the institution, Kesar saffron for way-finding, teal for records, on warm white.
- The emblem is a stepped-arch ring with a sound wave: hearing-first policing.

**Entrance**
- **Fascia:** "KESAR POLICE / CRIME-DATA STATION" on the balcony parapet over the portico (9.6 × 0.96 m). It is
  legible at eye height from mid-forecourt and from the steps; the canopy doesn't hide it.
- **Blade sign:** at the footway edge of the forecourt, at right angles to the street. Its lettered faces run from
  1.0 to 3.4 m, above the 1.5 m front fence, on both faces. From the bazaar-side footway it reads "KESAR POLICE"; the
  fascia is visible behind it.
- The camera pole moved out of the sight line.

**Terminals, told apart from reception**

| Terminal | Header | Colour | Icon | Screen menu | Floor pad |
|---|---|---|---|---|---|
| FINES (first on the right inside the doors) | FINES | saffron | coins | pay a fine by reference, pay a shop balance owed, receipts, speak to an officer | saffron ring |
| RECORDS | RECORDS | teal | document | see my record, certificates, lost items, speak to an officer | teal ring |

Shots: `Kiosks_from_Reception` and `At_the_Terminals` replace the obstructed view.

**Listening wall: a sample display, readable from the operator's chair**
- Left: the Kesar district sound map. Station Road, Bazaar Lane, the Old Stepwell and the station are marked, with
  pulsing location markers: CRASH 0:42 (saffron), raised voices 3:10, horn 4:05.
- Right: the event panel. EVENT vehicle crash; LOCATION Station Road × Bazaar Lane (heard by 3 mics); HEARD 0:42 ago;
  **OFFENDER: NOT IDENTIFIED, needs a witness, report or camera**; ACTION patrol 2 sent. The triggering waveform runs
  underneath, with the line "Sound gives a place to look, never a name."

**Materials (shared finish library)**
- Public front: Ivory Terrazzo, warm ivory and cream walls, and a saffron way-finding band in the public hall at
  2.1-2.35 m.
- Secure zone (corridor, custody entry, lock-ups, evidence, armoury, bay): a darker honed terrazzo, stone walls and an
  indigo dado to 1.1 m in the corridor and custody entry.
- Control room: pale petrol. Ceilings: off-white.
- The yellow tactile route is unchanged and is still the brightest line on the floor.

**Cost:** 12 new textured materials (2 signs, 6 terminal pieces, 2 display panels, 2 terrazzo tints); paints come from the
shared palette.

**Font:** the lettering uses the DejaVu fonts, recorded in `LICENSES.md`.

## 15. Visual approval (Ishaan, 2026-12-10)

The finish pass shown in Review.html is **approved** and is the version for the Kesar walkthrough.
- Frozen copies are in `MODEL/APPROVED_2026-12-10/`: `v1.blend` (finished) and `v1_prefinish.blend`, with SHA-256 sums.
- Any later change goes into a new version folder; these files are never overwritten.
- The walkthrough session owns the next Unity build. It verifies the three routes with the actual NPC agents and each
  armoury locker leaf (walk up, aim, open with E, close; the solid sides and back still block), reports any failure by
  route or locker, and gives the runnable PC build path.
