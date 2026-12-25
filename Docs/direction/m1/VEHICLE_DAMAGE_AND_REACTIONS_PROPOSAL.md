# Vehicle crash bug, damage architecture and pedestrian reactions (lane A, 2026-12-25)

Ishaan's play-test of the PT-1a development build (a002b79a), three screenshots: after a wall crash the starter car's body,
doors and interior lay metres away from its chassis. He could still drive the wheels and the almost invisible car.
Parts 2-4 are proposals for his approval. Nothing in them is built.

## Part 1. The crash bug: confirmed root cause and fix

**Root cause (confirmed in code and by measurement):**
- `CarLook.MakeRightHandDrive` mirrors the Saloon model with x scale -1.
- `CarDents.Dent` divided the dent's radius and depth by `Mathf.Max(0.01f, t.lossyScale.x)`. With the mirror that is
  `Max(0.01, -1) = 0.01`, so a 0.7 m dent became **70 m wide and 16 m deep**.
- Every vertex of every body mesh near the hit (Body, doors, Interior, glass) was therefore pushed up to 16 m. That is the
  picture in the screenshots.
- The wheels and physics are separate objects, which is why the chassis still drove.
- Level 1 test DENT-08 records the old numbers.

**Other causes checked:**

| Suspect | Finding |
|---|---|
| Mesh sharing | not a cause: each car dents its own copy, never the shared mesh. |
| Origin shifts | not a cause: dents are stored in mesh space. A Studio check repeats the measurement after a shift. |
| LODs | only LOD0 dents. The far levels stay undented: a visual difference at distance, now at most 25 cm. |
| Attachments | the interior and the seat eye are children of the mirrored model, so they were thrown with it. |

**Fix (de835cc4), Status: written, compiled, Level 1 passed; Studio-tested pending (job 20261225-060017):**
- **World-space dent:** each vertex goes to the world through the mesh's matrix, is measured and pushed in metres there,
  and comes back through the inverse matrix. Mirror, rotation and uneven scale all come out right.
- **Cumulative cap:** no vertex ever goes more than 25 cm (`maxTotal`) from where the mesh was made, however many crashes
  add up.
- **Non-finite results** are refused.
- **The passenger cell is never dented:** interior, seats, steering wheel, dash and glass. Glass is meant to break, not dent.
- **Collider:** a collider drawn from the same mesh re-reads the dent, so the collider and the visible body stay the same.
- The right-hand-drive mirror is kept as it is.

**Tests:**
- **Level 1, group `dents`** (laptop, 0.08 s), 8 of 8 passed:
  - plain, mirrored, and mirrored + turned + unevenly scaled;
  - fifty crashes at one point;
  - front and rear on one car;
  - a side hit with the far side untouched;
  - an invalid impact point;
  - the old formula recorded.
- **Level 2, Studio part `crash`** (built player, the real mirrored starter car into a solid test wall):
  - cases: front 50 km/h, rear reversing 25 km/h, side slide 30 km/h, corner at 45 degrees, three times at one point,
    dropped on its roof, front then rear;
  - checked after each: nothing past the cap, all finite, the passenger cell undented, every model part still on the car
    (renderers inside the colliders, 0.5 m allowed), the same after an origin shift, and it drives on.
- **Not yet covered:** entering and exiting a damaged car and changing camera after damage. The car is left (E) before
  each case, but entering again is not driven by the test yet. To be added with the next round.

## Part 2. Advanced damage architecture (proposal)

**Approach:** region-based damage with bounded vertex deformation, not soft-body. A full soft-body car (a mass-spring or
FEM body of thousands of nodes) costs 2-6 ms of CPU per car per physics step on a phone. That rules it out at 30 fps on a
4 GB phone. Region damage costs nothing until a hit, and about 0.2-1 ms on the frame of a hit.

**Regions,** each with its own health (0-1), stiffness and a limit on how far it may move:

| Region | Behaviour |
|---|---|
| Passenger cell, pillars, roof | very stiff, small limit (it protects the people inside) |
| Front and rear crumple zones | soft, large limit |
| Bonnet, boot | dent; the catch fails, then the lid lifts or flaps |
| Bumpers | dent; then hang loose; then fall off as a loose prop |
| Doors and hinges | dent; then the hinge damaged (sags, will not shut); then the door comes away |
| Windscreen, side and rear windows | crack, then shatter. The cracks system already exists in `VEHICLES_AND_GLASS.md` |
| Mirrors, head and tail lamps | break; a lamp stops lighting |
| Wheels, tyres, suspension | the steering pulls, a puncture slows the car, a broken wheel drags |
| Engine, radiator | power loss, overheating smoke, stall, immobilised |

**Damage input:**
- the impulse from the collision (`Collision.impulse`), its normal component, and the relative velocity at the contact
  point;
- the vehicle's mass;
- the region found from the contact point in the car's own frame;
- the other body's surface: a concrete wall is hard, a pole yields, a person is soft;
- the region's existing damage, which weakens it further.

Energy is `0.5 * m * v_normal^2`, shared between the regions near the contact by distance.

**Progression:** scratches (decal), dents (vertex), crumple (larger limit), parts loose, then parts detached. Mechanical
effects follow from region health:
- engine power multiplier;
- steering offset;
- suspension stiffness;
- smoke at engine health under 0.3, overheating under 0.15, a stall under 0.05.

No explosions from crashes. A fire, if ever, only from a fuel region at near-zero health after a severe hit, and rare.

**Data, not code:** region limits, stiffness, energy thresholds and effects live in a vehicle damage profile asset per
model. Multiplayer: the host decides damage, and region health replicates (a few bytes per region).

**Estimate:** about 60-80 hours in stages:
1. regions and the hit router (12 h);
2. mechanical effects (10 h);
3. hinges and loose and detached parts (14 h);
4. glass and lamps wired to existing systems (8 h);
5. damage profile data for the Mira/Rivan rig (8 h);
6. tests at Level 1 and Studio crash cases (10-14 h);
7. tuning after his play (8-12 h).

**Performance:** nothing per frame while undamaged. A hit costs 0.2-1 ms once, on one car. Memory per damaged car is one
mesh copy per damaged part (Mira LOD0 is 32k triangles across 38 meshes, so about 0.5-1.5 MB per heavily damaged car). At
most N damaged cars keep full detail (N set per device), and the rest revert to their LOD or are recycled.

## Part 3. Car models: which to build damage on (audit, no Blender run)

| Model | State | For damage |
|---|---|---|
| Saloon (Assets/Models/Cars, the current starter car) | parts: Body, 4 doors, 6 glass panes, Interior, SteerWheel, 4 wheels. Left-hand cabin, mirrored for Kesar | weak: one Body mesh (no bonnet, boot, bumpers or lamps of its own), and it needs the mirror |
| OldSaloon, Hatch, Pickup, OffRoader, Minibus | town traffic models, similar coarse split | weak |
| **Mira** and **Rivan** (VehicleApproval/KesarVehicles_v1, Coachwork_v4) | right-hand cabin by design (no mirror needed); separate Door_FL..RR on hinges, Bonnet and Boot with hinge angles, breakable side glass, separate head and tail lamps, mirrors following doors, LOD0-3 (32k/11k/3k/1.2k triangles), collider guides (Collider_Lower, Collider_Roof), markers for the engine, exhaust, centre of mass and entry/exit | **best foundation**: the regions already exist as objects, and no mirror means no negative scale at all |

**Blender specification** (for an authorised Blender window; nothing run now):
- **Structure and topology:**
  - keep the existing split;
  - add separate bumpers (front, rear) and wings (4);
  - the structural cell (floor, sills, pillars, roof) as its own mesh, with denser even quads on the crumple zones (bonnet
    front edge, wings, boot lid, bumpers) and sparse topology on the stiff cell;
  - panel vertex spacing about 4-6 cm in crumple zones, to keep a dent smooth.
- **Damage limits and masks:**
  - per-vertex damage limit in a vertex colour channel (0 = the cell never moves, 1 = full crumple), so one rule covers
    every model;
  - optional one or two blend shapes per crumple zone (front crush, rear crush) for a strong, cheap look at LOD1.
- **Parts and hinges:**
  - hinge empties for doors, bonnet and boot (existing), plus attachment empties for bumpers, mirrors and lamps (where they
    detach from);
  - interior, seats and dash stay inside the cell volume, and nothing of the cell crosses a crumple panel;
  - glass in separate panes (existing side glass; split the windscreen and rear glass out if joined), each with a break
    pivot.
- **Collision:** box proxies per region (front, rear, cabin, roof), named for the router.
- **LODs and batching:**
  - LOD1-3 with the same region names, so a detached part disappears in every LOD;
  - a damaged-state material slot shared by all cars, so batching holds;
  - fixed parts stay joined (the cell and its trims), and only moving or breakable parts are separate.

## Part 4. Pedestrian reactions to cars (PT-1b, audit and plan)

**What exists:**

| System | What it does | Where |
|---|---|---|
| `VehicleStrike` | a blow growing with speed squared to anyone in front of the bumper, credited to the driver; works on any `Health` | arena game |
| `Health`, `RagdollController`, `EnemyWounds`, `EnemyGore`, `BloodFX`, `BloodLibrary` | approved bodies, ragdoll along the blow, wounds and blood | arena enemies |
| KesarPeople | walkers give way to cars (CarMove), hear horns, flee from gunfire they see (FEAR-003), a stagger state (`staggerUntil`), Fear on the face and animator | lane C |

**The gap:** Kesar citizens have **no Health**. KesarPeople's own note says "nothing can hurt them". So `VehicleStrike`
finds nothing to hit, and people and cars never collide as solids (`PeopleDoNotCollide`). That is why they feel lifeless
when struck.

**Plan (reusing the systems above; the people files are lane C's, so it is done with C):**

1. **Danger read**, per walker every 0.2 s for cars within 30 m:
   - time to collision, from the car's speed and direction against the walker's path;
   - whether they can see it (field of view, existing `CanSee`) or hear it (engine and horn reach);
   - their own reaction time (0.4-1.2 s, from data).

   A parked or slow harmless car never frightens (speed under 1 m/s, or no path through them).
2. **Graded responses:**
   - look towards it (head and body turn);
   - step aside (the existing give-way);
   - hurry;
   - flinch and jump back on a near miss (under 0.7 m at over 5 m/s);
   - panic and run when time to collision is under 1.5 s, with no room to step aside.
3. **A strike** goes through `VehicleStrike` to a light citizen Health:
   - under about 15 km/h: stumble or fall, then get up (the existing stagger, plus a fall animation);
   - above: ragdoll along the impact direction (`RagdollController`), injury or death by severity (the existing
     `VehicleStrike` curve);
   - blood and wounds configurable (the existing BloodFX with a settings switch).
4. **Witnesses:** nearby citizens who see it (`CanSee`) react with fear, and police reporting follows the approved
   witness rules (NPC-008, NPC-009, LAW). One selected witness reports, and their identity stays private.
5. **Rule check (keeper, Docs/rules/PT1B_RULE_CHECK.md, 138d0340):**
   - No amendment is needed for injury (NPC-009), car danger reads (NPC-011), stagger and falls (NPC-008) or witnesses
     (LAW-001..009). All are approved first-playable rules.
   - "Citizens have no Health" is only the M1 implementation, not a rule.
   - **Flinch and panic wait:** FEAR-002 and FEAR-003 are milestone "later". The keeper has proposed to Ishaan bringing
     FEAR-003 forward, plus a FEAR-002 subset (gunfire, a dangerous car, a strike seen, a body seen; weights as data).
   - **Approved by Ishaan 2026-12-25, recorded by the keeper in 487942a4:**
     - FEAR-003 is first-playable;
     - FEAR-007 "First-playable fear" (four triggers; weights, thresholds, reaction_s and recovery_s are data in
       RuleParameters.json);
     - NPC-014 "Injured citizens keep their identity for the session".
     The hold on flinch and panic is lifted. Owner code and tests cite FEAR-007 and NPC-014.
   - Injury and danger reads can proceed. The people files belong to the population lane, per the keeper.

**Estimate:** about 30-40 hours:
- danger read and responses (10 h, lane C);
- citizen Health, strike, fall and ragdoll (10 h, A and C);
- blood and wound settings (3 h);
- witnesses and police hookup (8 h, with PT-1b police);
- tests (6 h): Level 1 for time to collision, grading and severity; Studio cases for near miss, slow bump, strike, and
  horn plus fear.

**Performance:** the danger read runs only for walkers within 30 m of a moving car, at 5 Hz. A ragdoll costs about
0.1-0.3 ms each while active, with at most 3 at once (data), then it settles.

## Next playable build

If Studio job 20261225-060017 passes its crash and car cases, the corrected development build (de835cc4) goes to the laptop
as `Build/Kesar/Linux-dev-de835cc4`. The full parallel drive regression follows on the same code.
