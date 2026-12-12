# Checkpoint 2: D Shop-House and B Two-Bed House (Blender blockouts)

Kesar Building Set v1, Phase 2, 2026-12-08. Built in the order you set (D, then B) from the approved Phase 1 proposal
(snapshot in `PHASE1_APPROVED/`) with your six decisions applied. **Stopped here for your visual approval.** No Unity, no
Lightning Studio, no AI enhancement, no textures, no paid services, nothing committed.

Where to look: `Review.html` (the board), then per type `RENDERS/Sheet_*.jpg`, `RENDERS/Labelled_Plan_*.jpg`,
`PLANS/1x_detail_*.png` and `PLANS/2x_collision_*.png`, `REPORTS/phase2_checks.md`, `MODEL/<Name>.blend`.

## What is shared and what is new

- **Reused from the bungalow session** (agreed with it; its files untouched): the layout schema, the conventions in
  `BuildingApproval/CONVENTIONS.md` (no invisible colliders, 1.15 m parapets, physical door leaves, the 0.9 + 0.3 main
  door, checks at r0.3 and r0.5), its check method and its module shapes (doors, windows, jali, rails, grilles, sunshades,
  furniture), copied into the set's own files:
  - `Tools/blender/building_layout.py`: the general layout reader (any storey count, a list of stairs). It reproduces
    the bungalow v1 and v2 walls, colliders, leaves, flights, slabs and mumty exactly (`building_check.py --regress`).
  - `Tools/blender/building_check.py`: the plan checks (reachability, routes, anchors, widths, collision, stairs, jumps).
  - `Tools/blender/building_modules.py`: the module library plus the set's additions (rolling shutter, shop counter, gaddi,
    shelving, spice display, sacks, sign board, meter board, handcart, bins, solar rack, bicycle, sliding gate, pergola,
    steel canopy).
  - `Tools/blender/building_model.py` (the Blender generator) and `building_review_images.py` (sheets).
  - `Tools/blender/kesar_set_detail.py`: the two Phase 2 layouts (data).
- Blender ran one job at a time under the shared lock, two threads, Workbench only; the CPU stayed at 55-76 C. Each
  full build plus 30-34 renders takes about 12 s.

## Your decisions, as applied

| Decision | In D and B |
|---|---|
| Resident agent r0.3, with real clearances | Every space, route and anchor passes at r0.3 (player and resident). Clear door widths are 0.9-1.2 m (0.8 for WCs), passages 1.2 m and flights 1.0 m or more. |
| Shared buildings: some interiors open, modular | Both are fully enterable. D is built to repeat along a street with its party walls (a neighbour on each side in the renders). |
| Bazaar frontage: street-facing, pedestrian room | D's steps and otla stay inside the plot; the 2.0 m footway stays clear, with a tactile strip. |
| Chawl gallery 1.5 m; row-house roofs; pol roofs | These apply to G, C and F; recorded for those types, nothing built yet. |

## D. Shop-House (dukaan below, ghar above)

6.0 x 11.0 m house on a 6 x 16 m plot, G+2 + roof (top of parapet 10.9 m, mumty 12.3 m), between party walls.

- **Street**: 2.0 m footway, three 0.15 m steps across the full front, a 1.0 m otla under the balcony (the shopkeeper's
  sitting edge, open to the street), a **3.0 m rolling shutter** (rolled up by day) and a separate **1.0 m home door**.
  Both open from the same otla, the Compact House rule.
- **Shop** (3.6 x 6.8, 3.3 m storey): counter and gaddi at the front where the owner sits facing the street, spice display,
  three shelving bays, sign board over the shutter; a shop WC; the **godown** (6.0 x 2.4) behind with sacks. A **goods
  door** opens to the rear yard (meters, bins, water tank, handcart) and a 1.2 m back gate to the 3 m back lane: the
  porter's route never crosses the home.
- **Home**: hall with shoe cabinet and meter board, then the home's own dog-leg stair (20 risers of 0.165 to the first floor,
  18 of 0.167 above, 0.27 m treads). First floor: living-dining with a swing (jhula) and street balcony, bath, kitchen at
  the back with a **chokdi wash balcony** (washing machine, sink, line). Second floor: two bedrooms off a 1.2 m passage,
  bath, prayer room. Roof: terrace (charpai, line, kites), mumty with the water tank on it.
- **Daily life anchors (13)**: shopkeeper, customers at the counter and on the otla, porter, cooking, family meal, washing,
  parents and children asleep, study, prayer, kites. **Routes**: player street to roof 47.1 m; shop to back lane
  20.6 m; morning (kitchen to shop) 26.2 m.

## B. Two-Bed House

10.0 x 9.5 m footprint (otla included) on a 12 x 18 m plot, G+1 + roof terrace; a detached house with front garden.

- **Street**: 1.5 m fence (0.9 solid + grille), a **3.0 m sliding car gate** (normally shut, slides inside along the wall)
  and a **1.0 m wicket**; a 1.2 m path through the garden (neem tree, planters) to three steps; a car bay under a steel
  and creeper pergola; a **2.0 m east service passage** from the car bay to the rear yard.
- **Ground**: a 7.5 x 1.8 otla with a swing; the main door is a **0.9 + 0.3 pair** (the 0.3 leaf bolted, per the
  convention); open living-dining (7.5 x 4.2); bedroom 1 (elders, 2.5 x 4.5) with its own bath; kitchen (3.8 x 3.5)
  with a back door to the yard; a back lobby with the common bath, utility, and the service door from the side passage.
- **First**: bedroom 2 (3.8 x 5.0), bath 2, and a 7.5 x 4.5 **front terrace under a steel canopy** (the Shoonya
  roof). Roof: terrace, solar racks, mumty and tank.
- **Anchors (11)** and **routes**: player street to roof 36.1 m; resident car bay, passage, service door, kitchen,
  yard: 45.8 m.

## Reference comparison

| Reference (Phase 1 sources) | What it shows (C confirmed, S scaled, E estimated) | D / B here |
|---|---|---|
| Linear House, Mandvi (shop-house) | shop at the street, raised on steps, home behind and above, court at the back; inner width about 4 m (S) | D: 6 m frontage, steps and otla, home above, rear yard |
| Compact House, Belagavi | separate street doors for shop and home; the home has its own stair (C) | D: 3.0 shutter plus 1.0 home door, own stair, no shared room |
| 300 Square Feet House, Tiruchirappalli | raised platform, shutters, roof terrace for drying and kites (C) | D: otla, rolling shutter, roof terrace with line and charpai |
| Shoonya House, Ahmedabad (plot 203 m², C) | sliding gate, wicket, garden, car bay, terrace under a light canopy | B: 216 m² plot, same gate pair, pergola bay, steel canopy terrace |
| MANDVI House, Kutch | a service entrance apart from the front; kitchen at the back (C) | B: east passage and service door; kitchen back door to the yard |
| CGDCR 2017 | parapets and rails 1.15 m (13.1.11); compound 1.5 m road side, 1.8 m elsewhere; gates open inward (13.1.1) | both: 1.15 parapets, 1.5 front fence, 1.8 compound, gates inward or sliding |

The photos stay in `REFERENCES/` (private, git-ignored). The comparison is by plan and dimension, not by look: the
renders are flat-colour blockouts.

## B is not the bungalow

| | Kesar Bungalow v2 | B Two-Bed House |
|---|---|---|
| Plot, house | 15 x 24 m plot | 12 x 18 m plot; 10.0 x 9.5 m footprint with the otla |
| Heart of the plan | 3 x 3 m open court, gallery stair | none: one open living-dining room facing the otla |
| Stair | climbs off the court gallery | dog-leg in the back block beside the lobby |
| Upper floor | full floor of rooms round the court | one bedroom + bath; most of the floor is the front terrace under a steel canopy |
| Car | porch with a solar canopy slab | open bay under a creeper pergola, sliding gate |
| Service | back door | 2.0 m side passage to a service door and rear yard |
| Massing | two full storeys, flat roof | one and a half storeys stepping back, canopy-roofed terrace |
| Triangles | 9,242 | 6,716 |

## Geometry and budget

| | D Shop-House | B Two-Bed House |
|---|---|---|
| Triangles (target, Phase 1) | **6,126** (about 6,100) | **6,716** (about 6,500: +3%) |
| structure / furniture / vegetation | 4,050 / 2,076 / 0 | 5,490 / 1,076 / 150 |
| Objects, shared meshes (instances) | 132, 24 (69) | 142, 23 (64) |
| Door and gate leaves (hinges) | 19 | 16 |
| Collision preview | 278 boxes + 6 stair ramps | 295 boxes + 4 ramps |
| Duplicate / zero-area faces, floating objects | 0 / 0 / 0 | 0 / 0 / 0 |
| Flat review materials | 34 | 31 |

**Draw calls are not yet on target.** The flat review palette has 31-34 colours, so merging by material gives 65-72
calls, against the 8-12 the proposal set. The plan is to bring them down with a shared atlas material at the texture
phase, which needs your approval. The leaves stay separate objects (19 and 16). Faces flush against another solid
(387 and 374) are frames in jambs and furniture against walls; the back-face renders show no holes.

## Checks (`<Type>/REPORTS/phase2_checks.md`)

| | D | B |
|---|---|---|
| Spaces reached: player r0.3 / resident r0.3 / humanoid r0.5 | 28 / 28 / **2** of 28 | 28 / 28 / **5** of 28 |
| Openings passable at r0.3 / r0.5 | 30 / **2** of 30 | 34 / **6** of 34 |
| Wall gaps, boundary gaps, floor holes, loose tops | 0, 0, 0, 0 | 0, 0, 0, 0 |
| Least headroom over walkable floor | 2.57 m | 2.57 m |
| Door swings against furniture, furniture in walls, overlaps | 0, 0, 0 | 0, 0, 0 |

- **Humanoid r0.5 fails almost everywhere.** This is expected: a 1 m door clears 0.9 m, and today's r0.5 agent needs 1.0 m.
  This is why you chose r0.3. Until the r0.3 resident agent exists in Unity, NPCs could not enter these houses.
- **Jumpability** (no invisible colliders): 1.15 m parapets and rails can be cleared with a single 1.5 m jump. Falls are
  harmless (fall damage is off). The table per barrier is in each `phase2_checks.md`.

## Open points

1. **B's west wall stands on the plot line**, with bedroom and living windows on it. Sunshades are left off there so
   nothing overhangs the neighbour. CGDCR side margins would push the house about 1.5 m in from that boundary. Choose one:
   keep it (an older plot, common in Kesar), or move the house 1.5 m east and narrow the service passage to 0.5 m.
2. **Draw calls**: the atlas material at the texture phase (above).
3. **Shop fit-outs**: D repeats along a street. Should the shop interiors vary (kirana, cloth, hardware, chai) through
   furniture sets on one shell? This is cheap: about 1,000-2,000 triangles each.
4. **Walkthrough**: the bungalow session owns the shared walkthrough and navigation infrastructure (its proposal puts a
   row of three D along a street and B beside the bungalow). Nothing has been integrated; Unity waits for your approval.
