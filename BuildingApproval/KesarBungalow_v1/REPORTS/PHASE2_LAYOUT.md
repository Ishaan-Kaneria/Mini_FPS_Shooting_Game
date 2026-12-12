# Kesar Bungalow v1: Phase 2 detailed layout and Phase 3 model

Status: **checkpoint 2, waiting for review.** Phase 1 was approved on 2026-12-08 (snapshot in `PHASE1_APPROVED/`).
No Unity file, scene, prefab or material was touched. No AI service, paid tool or Studio job was used. Nothing is committed.

## 1. What the house is

The family home of the player in Kesar, around 2300 AD: an ordinary 15 x 24 m walled plot that a family has lived in for
generations and kept retrofitting. Three bedrooms, as approved: the elders on the ground floor (bedroom 1), the younger
sibling at the back (bedroom 2), and the player upstairs (bedroom 3, where the player wakes). The approved 3 x 3 m court
stays open to the sky on every floor. A two-bedroom variant is left for a separate house type.

Character, kept deliberately plain and lived-in rather than futuristic:

- **Entrance verandah (otla)** with a swing (jhula), a terracotta jali balustrade, a shoe cabinet and the double main door.
- **Court with a tulsi planter** at the centre of the house. The gallery, hall, dining room and court passage all open
  onto it, so you see across the house from most rooms.
- **Kitchen wing at the back** with a store and a back door down three steps to the covered utility and wash yard.
- **First-floor family lounge** with a balcony over the verandah, a study nook, open terraces over the kitchen wing
  (table, chairs and two charpais for summer sleeping), and the master bedroom.
- **Roof terrace** behind parapets under a solar canopy (a 2300 retrofit) with a second swing, an atmospheric water
  generator (AWG) and the AC units. The stair cabin (mumty) carries the water tank.
- **2300 details**, few and practical: solar canopies on the roof and the car porch, a car-charging post, a voice box at
  the wicket gate, a tactile strip on the path, the AWG. These are flat-colour blockout shapes, not designs.

## 2. Changes since the approved Phase 1 layout

| Change | Why |
|---|---|
| Parapets and rails raised from 1.1 m to **1.15 m** | The KesarBuildingSet session read Gujarat CGDCR 2017 Part III §13.1.11 (railings and parapets at least 1.15 m, openings at most 0.15 m). Not checked against the PDF by me. Grilles, jalis and railings here have gaps of 0.12-0.15 m. |
| Stair foot and first-floor landing **deepened from 1.0 to 1.2 m**. Bedroom 2 goes from 4.0 x 3.0 to **4.0 x 2.8 m (11.2 m²)** and the first-floor north terrace shrinks by 0.2 m | At 1.0 m (0.94 m clear) the stair foot was the tightest place on the shared route. An NPC agent of radius 0.4 failed there once the check measured clearance to wall edges rather than to cell centres. |
| Store door and kitchen back door **0.9 to 1.0 m** | They are on the residents' working route; at 0.9 m the NPC agent had no margin. Wet-room doors stay 0.9 m. |
| Solar canopy narrowed from 7.5 to 6.8 m | A canopy post stood in front of the roof walkway opening. |
| Charge post moved to the west side of the porch; planters moved against the east compound wall | Together they left 0.84 m between the side passage and the porch, so the NPC turned back through the house. |
| Vehicle gate: **two swinging leaves of 1.8 m opening inward**, not a sliding gate | A sliding leaf needs 3.6 m of free wall beside it, and the plot does not have it. The CGDCR rule the other session read says boundary gates must not open onto the road. Both gates open into the plot. |
| The first-floor terrace was split into three rectangles (west, centre and north) | Fixes an overlap in the Phase 1 data. Nothing changes on the drawing. |

## 3. Shared use (solo, co-op of 2-8, NPC residents)

Measured with the game's sizes: player capsule radius 0.3 m, height 1.63 m, step 0.35 m, jump 1.5 m (`PlayerMotor`);
NPC `NavMeshAgent.radius` 0.4 m, height 2.0 m. Full tables: `REPORTS/phase2_checks.md`.

- **The player and the NPC agent reach all 42 spaces from the street**, including the stair, every bedroom, bath,
  terrace and the roof. Both routes run through real openings only:
  - **Player:** street, wicket gate, path, steps, verandah, main door, hall, gallery, stair, first-floor gallery, then
    the stair again to the roof. 51.8 m.
  - **NPC resident:** car porch, front door, kitchen, back door, utility, rear yard, side passage, then out of the
    vehicle gate. 57.2 m.
  - The routes are drawn on the plans (`PLANS/10-13_detail_*.png`) and as ribbons in the model (`14b_Routes`).
- **All 12 anchors are reachable by both agents.** These are the places where people stand or gather: player wake,
  elder, younger sibling, cooking, washing, court and tulsi, four co-op arrival points on the street, the verandah
  gathering and the roof gathering.
- **Where two players can pass side by side** (1.3 m needed): the entrance steps, verandah, foyer, hall, gallery
  (1.38 m) and the service passage.
- **Where it is single file:**
  - the wicket gate (1.0 m);
  - every room door (1.0 m) and wet-room door (0.9 m);
  - the stair flights (1.08 and 1.14 m), its landings (0.98 m) and the stair foot (1.14 m).

  The stair is the one shared bottleneck. For 2-8 people that is normal for a house of this size. The landings and the
  hall are the passing places.
- **Main door:** two 0.6 m leaves. One leaf alone is too narrow for the capsule (0.6 m, which needs 0.7 m). Both leaves
  must open together, or the door becomes a 0.9 + 0.3 m pair (decision 4 below).
- **No teleporting:** the house, its stair and the roof are one continuous space. Nothing loads between rooms.
- **Not known until Unity:** whether players block each other (capsule against capsule) and how NPC avoidance behaves in
  1.0 m doors. Both go into the integration tests.

## 4. Collision plan (preview in `14a_Colliders`; drawings `PLANS/20-23_collision_*.png`)

- **Simple boxes only**, 445 of them, plus 4 ramps on the stair flights:
  - walls with every window shut;
  - sills and headers;
  - floors, the plinth, landings and steps;
  - parapets, rails, the balustrade, the fence base, the grille and the compound walls;
  - doors and gates shut, columns, large furniture and tree trunks.
- **Stairs are smooth ramps** for both the capsule and the NavMesh, at 31.7° (riser 0.167 m, tread 0.27 m). That is
  under the bake slope of 45° and the controller limit of 50°. Steps up to 0.35 m (the controller's stepOffset) need
  no ramp. The plinth steps are 0.15 m.
- **Seals checked by sampling:**
  - 16,034 probes along every room, terrace, balcony and verandah edge at +0.5 and +1.5 m, plus +1.9 m along open edges:
    **0 gaps**. The only openings found are the intended ones.
  - 4,680 probes along the plot boundary at 0.3, 1.2 and 1.9 m with the gates shut: **0 gaps**.
  - **0 holes** in the floor under any walkable cell.
  - Every wall and header top meets a slab.
- **Joins:** wall pieces run on by half a thickness into each corner and T-join, so the boxes overlap and leave no slit
  for light or for a capsule.
- **Jump guard (decision 1):** the player jumps 1.5 m, so the 1.5 m front fence, the 1.15 m parapets and rails and the
  0.9 m verandah balustrade could all be jumped over. Every barrier has an **invisible guard collider up to 2.0 m above
  its floor**. The gates carry theirs on the leaf, so it swings open with the gate. Visible heights stay real.
- **Headroom:** the lowest point over any tread or landing is 2.57 m. 2.1 m is wanted, and the NPC is 2.0 m tall.

## 5. Reusable modules (the `00_Module_Library` collection, marked as Blender assets, shared mesh data)

The same modules are meant to carry over to future homes with different footprints:

- Door leaves (1.0, 0.9, the 0.6 main-door leaf with panels), gate leaves (1.8, 1.0), and windows by size.
- The jali window, sunshades (chajja), the jali balustrade bay, the steel rail bay, the fence grille bay and columns.
- Every furniture type.

The model has 53 shared meshes used 154 times. Openings, walls and slabs are not modules: they are derived from the
room rectangles in `layout.json` by `Tools/blender/house_layout.py`. A new house is a new `layout.json`, not new code.

## 6. Decisions for you at checkpoint 2

1. **Jump guard.** Invisible colliders to 2.0 m on fences, parapets and rails (recommended), or taller visible
   barriers, or allow jumping over them.
2. **NavMesh agent type (affects every building).** `ProjectSettings/NavMeshAreas.asset` has one agent type
   (Humanoid) with radius **0.5**. The bake erodes by that, not by the agent component's 0.4. At 0.5 only **11 of 42**
   spaces connect: no 1.0 m door and no stair flight passes. Options:
   - (a) **Recommended:** a second agent type, "Resident", radius 0.3-0.35, baked for interiors. This is a project
     setting, so it is your call. The KesarBuildingSet session found the same thing.
   - (b) Widen every door and the stair to 1.2 m or more. Unrealistic for an Indian home.
   - (c) NavMesh links through every doorway.
3. **Parapet height 1.15 m** (CGDCR, as reported above): keep it, or keep the Phase 1 value of 1.1 m.
4. **Main door:** two equal 0.6 m leaves that must both open, or a 0.9 + 0.3 m pair where one leaf is enough.
5. **The changes in section 2** (stair foot 1.2 m and bedroom 2 at 4.0 x 2.8 m, swinging vehicle gate, wider store and
   back doors): accept them, or ask for a v2.

AI enhancement (Phase 7), texturing and optimisation (Phase 8) and Unity integration (Phase 9) each still need your
separate approval. The temporary PC walkthrough build is recorded in `README.md` for after integration approval and has
not been started.
