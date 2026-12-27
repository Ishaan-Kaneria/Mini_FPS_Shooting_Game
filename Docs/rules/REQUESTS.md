# Rule change requests

Any session may append here; only the rules keeper (`.claude/rules-keeper.json`) changes the catalogue, after Ishaan
decides. One entry each: date, session, rule ID (or "new"), the change, why, what it would affect (`rules.py impact ID`).
The keeper moves handled entries to the bottom with the outcome.

## Open

- 2026-12-27, lane A (Kesar open world arena prototype), **PROTOTYPE-004 / PROTOTYPE-005 and PT-1b**: Ishaan approved PT-1a and
  ITEM-006 and started PT-1b with traffic, physical objects, working shops and basic police brought forward (`Docs/DECISIONS.md`
  2026-12-27, `Docs/MASTER_ROADMAP.md` section 5, Builds A-D). This goes beyond the PROTOTYPE-004 first-playable list; his words
  stand, so it is being built. For the keeper: the list, and what he set that day, to add as he decides:
  1. **new: the player's body** is one of the four civilian models, chosen at random when a new game starts and kept with the
     save; first and third person.
  2. **new: civilian traffic counts** by quality tier (moving / parked): Low 6 / 10, Medium 12 / 20, High 24 / 36. These are
     benchmark targets, adjusted after measuring on his laptop. Traffic density goes by hour and place; the bazaar and
     pedestrian-only limits are kept.
  3. **new: vehicle hits on people** are found through KesarPeople's live registry (spatial filter, swept check). One impact
     damages once (with NPC-008 sprint contact and NPC-009 vehicle and weapon injuries).
  4. **new: the criminal record is kept apart from temporary wanted stars.** Police see and report only within WORLD-009 (no
     omniscient police); reinforcements never appear in the player's view.
  5. **new: controls for objects**: G grab or carry, F throw, R return or place, E use.
  6. The driving-side request below: he named left-hand traffic for Kesar.

- 2026-12-25, lane A (Kesar open world arena prototype), **CLAUDE.md and project instructions (not a catalogue rule)**: Ishaan's
  instruction typed to lane A, together with his approval of `Docs/MASTER_ROADMAP.md`:
  - "All development and testing happens locally on my laptop. No Studio. Update the project instructions through the
    appropriate keeper process. Maintain thermal safeguards and run one heavy job at a time."
  - "Use the fast local compilation and preview approach for suitable gameplay changes. Permanent Unity integration remains mandatory."
  - `Docs/MASTER_ROADMAP.md` is the single authoritative tracker; `STATUS.md` is a short pointer to it (done by lane A); no new
    roadmap or numbering system; one main feature at a time.
  - The change: the `CLAUDE.md` intro and the "Docs map" lines for `Docs/CLOUD_DEVELOPMENT.md` ("heavy headless Unity work runs on the
    Lightning Studio") and `STATUS.md` ("read first"), plus `ROADMAP_V2.md` section 9, need rewording: laptop-only with the heat
    guard, and MASTER_ROADMAP.md as the first read. The keeper session was not running when this was written.
  - Also for the keeper (audit findings): the catalogue's implementation and testing fields say 0 built, yet NPC-010, WORLD-010,
    TIME-001/004, ITEM-005 and NPC-011..013 are in code and checks; the old ROADMAP M0-M8 and ROADMAP_V2 M0-M9 reuse the same ids.

- 2026-12-23, demo jobs session (design only, `Docs/OBJECT_INTERACTION_AND_STORAGE.md` section 10): five questions for
  object interaction and storage after the demo. Nothing is built on them; each waits for Ishaan.
  1. **WORLD-007**: which storage is the owner's "spare storage" when a design drops a storage part that holds items?
  2. **ITEM-004**: does a dropped mission parcel (a later physical parcel of LIFE-008) count as valuable and stay
     forever, or expire like other dropped items?
  3. **new**: ownership and theft of stored items: who may open whose storage, and what taking from it counts as.
  4. **new**: what happens to stored items when their container is broken (PhysicsProp spills exist; what survives
     is not ruled).
  5. **new**: capacity: how much a storage part holds, and what the hand and the inventory carry (count, size or mass).
- 2026-12-23, roadmap v2 session (`Docs/direction/ROADMAP_V2.md` sections 11 and 19), in addition to
  `Docs/direction/RULE_CONFLICTS.md`. Nothing is built on them; each waits for Ishaan.
  1. **NPC-006**: combat will make many NPCs persistent (hurt, robbed). Is there a cap per region, and who is let go first
     (proposed: the oldest with no property, job, mission or relationship)? It bounds the save size.
  2. **new, with the arcade stars**: are wanted stars kept across a quit, or cleared (proposed: cleared on quitting; a
     record, when the LAW rules come, is kept)?
  3. **TIME-001 / TIME-002 with the world clock**: the save will hold the game day, the real time of the save and the
     world's day length. Does the demo catch up the time it was closed (TIME-002), or is it a recorded exception?
- 2026-12-23, M0 session (`KesarClock.cs`). Built as the rules say; waits for Ishaan only if he wants it otherwise.
  1. **TIME-003 / TIME-004 and the pause menu**: TIME-003 says game time "never stops", so the clock keeps running while the
     Esc menu is open in single player (only closing the game stops it, TIME-004). Should the single-player pause also stop
     the clock (a second demo exception), or stay as it is? Changing it is one line in `KesarClock.Update`.
  2. **new, the first morning**: a new world starts at 08:00 on day 1 (`KesarClock.startHour`, a placeholder tunable). Is
     there a rule hour for it? An old save made before the clock existed also starts at 08:00 (it never had a time).
- 2026-12-26, Kesar car session (PT-1a damage step, `VehicleDamage.cs`). Ishaan asked that mechanical consequences and fire
  "require proposed game rules before implementation". The damage authority records part damage (0 to 1 for each part) and
  does none of these yet. Proposed, all `proposed`, for the keeper to add and Ishaan to decide:
  1. **new: damaged engine and radiator.** A radiator past a threshold makes the engine overheat over minutes of driving; an
     engine past a threshold gives less power, and a wrecked engine stops the car. Parameters: `radiator_overheat_from`,
     `engine_power_loss_from`, `engine_dead_at`.
  2. **new: wheels, tyres and suspension.** A damaged wheel or suspension pulls the steering to its side; a punctured tyre
     grips less and slows the car; a wrecked wheel or suspension stops that corner. Parameters: `steer_pull_from`,
     `puncture_from`, `puncture_grip`.
  3. **new: a car that will not go.** A severe frontal crash (crumple zone and engine past thresholds) immobilises the car
     until it is repaired or towed. Parameter: `immobilise_from`.
  4. **new: when a car catches fire.** Today (since 2026-12-26) an ordinary collision never sets a car alight; fire comes only
     from blasts and gunfire (CarWreck). Is there a crash condition for fire (for example a fuel-tank hit above a speed), and
     what follows (burn time, explosion or not, the car blackened only where it burned)?
  5. **new: repairs.** Who repairs a car, what it costs (ECONOMY), and whether partial repairs exist. `VehicleDamage.Repair()`
     exists for the checks only.
  - Related: ITEM-005, ITEM-006 (the damage record is saved with the vehicle record), POLICE (a damaged car as evidence later).

- 2026-12-27, Kesar open world arena prototype (lane A): **TIME-005 revision: the dashboard stops the clock too.**
  - Ishaan's words, 2026-12-27: "Pause the world clock while the personal dashboard is open in single player. Resume it when
    closed. Preserve multiplayer host authority."
  - Today TIME-005 names only the Esc pause. Built already: `KesarDash.StopsClock` (the clock stops through the same path as
    the Esc pause; in multiplayer `KesarClock.StoppedByPause` and `NetSession.IsAuthority` keep the host's clock deciding).
  - Test changed with it: `KesarScreensTest` UI-DASH-CLOCK now expects the clock stopped, plus UI-DASH-RESUME.
  - Asked: the keeper adds "and the personal dashboard" to TIME-005's rule text (r3) with his words as the source.

## Handled

- 2026-12-23, keeper: the M0 session's two clock questions answered by Ishaan after PT-0: **TIME-005** (new game at 08:00 on day 1; the Esc pause stops the clock in single player; closing stops it; host decides in multiplayer).

- 2026-12-23, keeper: request 3 (TIME-002 in the demo) answered by Ishaan: the demo pauses while closed, **TIME-004**. Requests 1 (NPC-006 cap) and 2 (stars on quitting) stay open for him; POLICE-008 already keeps history apart from stars.

- 2026-12-21, keeper: the meaning of "out of view" is recorded in **PROTOTYPE-002** (revision 3), confirmed by Ishaan. Not put in the rule, because he has not decided them: the 30 m doorway distance (a provisional setting of the build) and the 1 m entrance clearance (not a catalogue rule).

<details><summary>Original request</summary>

- **2026-12-19, FP1.4 step 3 session, PROTOTYPE-002** (his words, this conversation): what "out of view" means when a
  temporary person appears. The player cannot see the spot: (1) behind an arrival cover - on arrival or a reload the
  streets are filled, ahead of the player too; (2) behind buildings - walls or corners block the line of sight, people
  walk round them into view; (3) from doorways - people step out of building doors, never one the player looks at from
  up close (built: 30 m); (4) at the haze edge - at the far end of a long street, inside the haze, fading in as they
  come closer, never popping in near. Recycling stays strictly out of view (unchanged: recycle_out_of_view). Also: the
  1 m clearance from entrances does not apply while someone steps out of a door. Built in `KesarPeople` (FP1.4 step 3);
  asks the keeper to record this meaning in PROTOTYPE-002 (its text or a parameter), as Ishaan's decision.

</details>

- 2026-12-15, keeper: rooftop fixture request recorded in **WORLD-005** (revision 3): 2 m allowance, at most 25% of the **plot** area. Ishaan confirmed the plot basis on 2026-12-15; G3B-14 already measures it that way.

<details><summary>Original request</summary>

- 2026-12-14, G3b/D-pilot/G4 session, **WORLD-005** (design contracts): add the rooftop fixture allowance Ishaan
  approved on 2026-12-14 ("G3b final decisions", item 2) as parameters.
  - Approved by him: water tanks and stair head rooms may rise up to 2 m above the structural height limit, over a
    limited part of the roof. Contracts record both the structural and the total physical height, and total height is
    used for collision, landmark visibility, overhead clearance and placement checks.
  - Also approved by him (second message of 2026-12-14, item 3: "Rooftop fixtures covering at most 25% of the roof:
    approved. The rules-keeper session adds it to WORLD-005"): `roof_fixture_max_coverage_pct = 25`, measured as the
    fixture footprint (union, 0.25 m raster) as a share of the plot. **For the keeper to settle with him:** he wrote "of
    the roof"; the check measures against the plot. The largest share in the approved designs is 21.8 % of the plot
    (C row-houses).
  - Parameters to add: `roof_fixture_allowance_m = 2.0`, `roof_fixture_max_coverage_pct = 25` (both approved).
  - Meanwhile the values live in `WorldPlan/contracts/g3b_contracts.json` (the frozen `designs.json` is unchanged),
    and G3B-14 checks them.
  - Affects: `FPSKitWorldGenPlacements` (contracts supplement), `FPSKitWorldGenG3b` G3B-14, landmark visibility (G3B-10).

</details>

- 2026-12-13, keeper: the four G3a-session requests below were recorded as **proposed** rules, not approved: 1 -> NPC-006 (his provisional preference noted as a question), 2 -> ITEM-004, 3 -> IDENTITY-004, 4 -> WORLD-008 (left, provisional). They await Ishaan's decisions.

<details><summary>Original requests</summary>

All four from the G3a session (2026-12-13), on Ishaan's instruction ("prepare these three questions for the
rules-keeper session as proposed rules before G3b"; Save v2 proposal `Docs/proposals/SAVE_V2_PROPOSAL.md` section 8).
None is decided. Only his provisional preference is recorded; it is not a rule until he approves it through the keeper.

1. **new (proposed): which NPCs persist** (Save v2 Q3).
   - Proposed rule: "An NPC is persistent (saved by id, never regenerated) when it owns property, is employed,
     takes part in a mission, or has had a meaningful interaction with a player. Every other NPC is ambient and
     regenerated from its seed."
   - His provisional preference (2026-12-13): property owners, employees, mission characters, meaningfully interacted
     NPCs.
   - To decide: what counts as "meaningful" (trade, crime, dialogue choice, injury?); whether promotion can ever
     reverse.
   - Related: PROTOTYPE-003 (permanent residents later), FAMILY-002 (permanent residence, assigned home), NPC-003
     (individual identity), NPC-005 (player and NPC are the same kind of record).
   - Affects: Save v2 `npcs/<region>.json`; G3b household and slot records.
2. **new (proposed): how long dropped items stay in the world** (Save v2 Q4). Decision pending.
   - Options: (a) forever (saved per region); (b) N in-game days then removed; (c) forever for valuables, N days
     for junk; (d) until the region unloads.
   - Parameter to add: `dropped_item_days` (or none).
   - Related: ITEM-001 (object categories), ITEM-002/003 (spoilage keeps running on dropped food), HEALTH-008
     (`accidental_drop_grace`).
   - Affects: Save v2 `buildings/<region>.json` "item in the world" records and save size.
3. **new (proposed): characters moving between hosts' worlds** (Save v2 Q5). Decision pending.
   - Options: (a) a character belongs to one world; (b) the character moves with appearance, skills and
     relationships but no items or money; (c) it moves with a whitelist of carried items.
   - To decide: whether money comes too (ECON), and how duplication is prevented (the host's copy decides in the
     host's world).
   - Related: NPC-005, PROTOTYPE-003; `MULTIPLAYER.md` authority (only the host writes the world save).
   - Affects: Save v2 `roster.json` and `characters/`; co-op join flow.
4. **new (proposed): driving side.** The G3a lane graph needs a direction of travel. Kesar is an Indian-styled city,
   so G3a uses **left-hand traffic** as a graph parameter (`drivingSide = left`; one switch reverses every lane).
   - The desert town's existing traffic drives on the right (`TrafficDirector`, FPSKitTownLife); that is unchanged.
   - Proposed rule: "Vara Basin roads are left-hand traffic." Pending his decision; provisional in G3a.

</details>
