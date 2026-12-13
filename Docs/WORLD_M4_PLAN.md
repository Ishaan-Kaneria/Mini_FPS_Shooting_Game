# M4 world map plan (approved and frozen 2026-12-13)

Status: **approved and frozen 2026-12-13** (tag `m4-approved` = 7cc1c6cf, `WorldPlan/baseline/`). Before that, Ishaan approved the water Option B, the Low-phone strategy with the D pilot first, half-built
interiors, the family home and East Pass. Those decisions are applied, and the one final refinement pass is built and
validated.

**Awaiting his visual approval of the revised maps.** After it, the layout and `ids.json` are frozen and G1 starts
(`G1_PLAN.md`).

References:
- his brief and decisions: `DECISIONS.md` 2026-12-12 and 2026-12-13;
- the grid: `WORLD_ARCHITECTURE.md` "Coordinates and grids";
- how to run, the layers and the id freeze: `WorldPlan/README.md`.

`Tools/worldmap/run.sh` builds everything from `WorldPlan/layers/` into `Build/WorldPlan/`. It is deterministic
(seed 230012), takes about 17 minutes on the laptop and does not use Unity. It writes:
- A: world map; B: Kesar master plan; C: neighbourhood plan with slot ids;
- D1-D3: satellite-style previews;
- E: `map.html` (interactive);
- `VALIDATION.md`.

`run.sh --isolation` writes `ISOLATION.md` (reproducibility and local edits). `wm_compare.py` writes the before/after
images in `compare/`.

## Measurements

**World** (25 x 25 km playable, grid 25,088 m: 196 x 196 cells of 128 m, 98 x 98 tiles of 256 m, 24.5 x 24.5 regions
of 1,024 m).

| | |
|---|---|
| Countries | Sura 317 km2 land (Kesar, Vardhana, Himra), Veyra 184 km2 (Aroha, Elara, Tovan), Namar 45 km2 (Mira Port, Luma, Saren) |
| Settlements | 9 cities and 9 villages, all on dry land. Each has an organic outline, seeded and pulled in on steep or wet ground. Closest outlines: 312 m (Vardhana - Reed Bank) |
| Water | 88.3 km2 (Gulf of Mira, Crown reservoir, Himra Lake, the Vara and Himra River); land 536.7 km2: **Option B, approved** |
| Roads | 41 roads, 199 km: expressway 23, highway 47, regional 55, arterial 20, collector 29, mountain 15, restricted 8 km |
| Rail | 4 lines, 45 km; Kesar Junction joins the Sura Main Line and the Basin Line; 5 stations |
| Structures | 8 named bridges (5.5 km), viaducts 20.2 km, tunnels 32.4 km, 8 grade separations, 0.4 km walled cutting |
| Borders | 12 road and rail crossings, each with a border post |
| Terrain | every 32 m cell within 26 deg (max 25.98), except 101 cells (about 3.2 km) of retaining wall where road beds meet |
| Countryside | 96 reserved slots (WORLD-004): roadside shops 20, dhabas 11, petrol pumps 9, service centres 5, rest areas 3, hamlets 6, ruins 21, abandoned structures 9, mission sites 9, viewpoints 3. By nearest town's country: Sura 34, Veyra 33, Namar 29 |
| Wild land | 36% of the land is more than 1 km from any road, town or reservation (floor 25%) |

**Kesar.**
- Ring road 5.7 km across (17.9 km round, inside the 6 km limit).
- 19 districts with natural edges: old city west of the Vara, modern east.
- Industry 616 m from housing; four Vara bridges; 51 transit stops; three expansion reserves (2.8 km2).

Street patterns by district are indicative; they set each district's character for G3:
- old city: organic lanes and chowks (the Pol Quarter has 28.9 km of lane and 28 squares);
- modern Kesar: grids and avenues;
- Hill Society: terraced contour roads, an approach road and a viewpoint;
- GIDC: freight roads and loading yards;
- each of the 9 villages: organic lanes and a market square.

**Skyline (reserved; the assets come later):**
- **Kesar Qila (hill fort)**, SKY-000001: 28 m tall on 322 m ground, north-west of the old city. Seen from:
  - 93% of major-road points;
  - 98% of the ring road;
  - every public space in the neighbourhood.
- **Vara Spire (futuristic tower)**, SKY-000002: 240 m tall in the CBD. Seen from:
  - 98% of major-road points;
  - the whole ring road;
  - every public space in the neighbourhood.
- Visibility is terrain line of sight only; G3 measures it again with buildings.

**First playable neighbourhood** (768 x 768 m = 3 x 3 tiles = 6 x 6 cells, origin (-4608, 768), on the Vara's west
bank): 11 streets, 50 crossings, 1,042 slots.

- **Frontages:** 516 buildings from approved designs.
  - 239 shop-houses, 83 houses, 55 row houses, 47 arcades, 34 pol houses, 29 chawls, 28 bungalows, and the
    Crime-Data Station.
  - Detached designs take a seeded setback of 0-2 m.
  - Roof parts vary per placement (WORLD-002 overrides).
- **Block interiors (pol style):** 149 lanes and 2 m passages (some dead ends), 30 chowks and 17 pol gates.
  - 511 organic plots: **309 houses** (159 teacher, 150 IT-couple; B design contract footprints) and 202 other uses.
  - The other uses: 62 courtyards, 35 vacant plots, 34 gathering spaces, 15 ruins, 14 gardens, 14 abandoned
    structures, 12 development plots, 12 parking, 4 playgrounds. Each is a secured reserved slot with the
    "coming soon" sign.
  - Houses cluster: a plot's nearest neighbour has the same use 74% of the time. Random would be 52%, strict
    alternation 0%.
  - The first pass had 618 box plots. The lanes, chowks and courtyards take the difference, and a 1 m gap keeps
    plots apart.
- **Reserved frontage plots:** 15, each with the WORLD-004 placeholder: the ghats, Old Stepwell, shrine, playground,
  school annex, ruined haveli, cinema, parking, water ATM and a development plot.

**Family home: F Pol Khadki house 2 (approved).**
- To the Old Stepwell: **173.2 m in a straight line, 325.3 m on foot** (the first plan's "210 m" was wrong).
- Other walks from home: Patel Kirana 333.6 m, Crime-Data Station 424.8 m, Vav Ghat 471.4 m, Mill Lines chawls 125.9 m.
- Every entrance reaches the family home on foot (25.3 ha walkable).

## Validation (`VALIDATION.md`): 28 pass, 1 warn, 0 fail

| Area | Checks | Result |
|---|---|---|
| Land and water | V24 (Option B ranges) | pass: 88.3 km2 water, 536.7 km2 land |
| Grid, terrain, slopes | V01, V02 | pass: max 25.98 deg; 101 retaining-wall cells listed |
| Rivers, lakes, dams | V03-V05 | pass |
| Countries, borders, posts | V06, V09 | pass |
| Settlements and outlines | V07 | pass: outlines apart (closest 312 m); mean slopes of Himra (6.8 deg) and East Pass (7.5 deg) accepted under the cap |
| Bridges, tunnels, crossings | V08, V14 | pass: 8 water crossings on named bridges, 2 on viaducts |
| Connectivity | V10, V15, V22 | pass: 27/27 places reach Kesar; 5/5 stations; ring interchanges |
| Gradients | V11 | pass: no profile over its class grade; ground within 1.5 m of every road bed |
| Kesar districts and edges | V12, V13 | pass: edges are natural; industry is 616 m from housing. Edges on the neighbourhood box and the Vara's banks stay fixed and are left out of the measure |
| Slots, contracts, crossings | V16, V17, V19 | pass: 0 overlaps, 0 contract misfits; 6 ghats secured at the water |
| Accessibility and walks | V18 | pass: 0 of 1,042 unreachable; home to stepwell 325.3 m (detour 1.88) |
| Ids | V21 | pass: 1,454 ids, 650 retired (the first pass's 618 box plots among them), 0 duplicates, 0 reused |
| Interior allocation | V26 | pass: 309 houses, clustered |
| Skyline | V27 | pass: both above 60% of road points and public spaces |
| Countryside and wild land | V28 | pass: all on dry land under the cap, outside towns; 36% wild |
| Street patterns | V29 | pass: every built district patterned |
| Worst-case frame (Low phone) | V25 | **warn**: 63,805 of 70,000 for buildings. An estimate, and it holds only once each type has its Low version; none has one yet |

**Determinism and local edits:** `ISOLATION.md` compares, element by element with their ids:
- two builds from the same layers;
- one frontage edit;
- one district edit.

**Rules:** `python3 Tools/check-game-rules.py`: 93 rules validated, index current (2026-12-13).

## Performance (approved strategy; estimates, not measurements)

Measured from each type's finished models (`BuildingApproval/*/REPORTS/model_stats.json`, heaviest variant):
- exterior = walls, doors, windows, roof, roof equipment, gates, utilities;
- interior = everything else.

| Type | Exterior | Interior | LOD1 target | LOD2 target | Stand-in |
|---|---|---|---|---|---|
| D Shop-House | 10,290 | 24,356 | 1,500 | 350 | 60 |
| B Two-Bed House | 13,046 | 16,710 | 1,500 | 350 | 60 |
| C Row Houses | 22,360 | 26,026 | 2,500 | 600 | 100 |
| E Arcade Block | 16,584 | 25,018 | 2,500 | 600 | 100 |
| F Pol Khadki | 11,650 | 10,810 | 2,500 | 600 | 140 |
| G Mill Chawl | 25,938 | 14,020 | 3,000 | 700 | 160 |
| Kesar Bungalow | 7,306 | 18,396 | 2,000 | 500 | 100 |
| Crime-Data Station | 9,236 | 24,052 | 3,000 | 700 | 140 |

**The busiest tile, T_032_053** (bazaar and Station Road; 189 slots):

| | Triangles |
|---|---|
| Every building at full detail | 4,124,858 |
| Every building as its stand-in (seen from beyond 150 m) | 10,760 |

What a Low phone draws, on the approved plan (309 interior houses included):
- The frame is 150k triangles. Buildings get 70k after terrain and roads (25k), vegetation and props (20k), people
  and vehicles (25k) and first person (10k).
- The worst frame is searched over 4,085 walkable spots x 36 headings, with a 100 deg view.

| Plan step | Worst frame (buildings) |
|---|---|
| Stand-ins beyond 150 m only, measured exteriors nearer | 826,888 |
| + per-type LOD chain (full within 12 m, LOD1 to 60 m, LOD2 to 150 m) | 150,158 |
| + occlusion culling (a hidden building draws only its stand-in) | 132,602 |
| + **Low version of each type**: exterior <= 4,000-7,000, interior <= 15,000, one interior at a time, merged block massing beyond 300 m | **63,805 (fits 70k)** |

The worst spot is on the bazaar near Vav Road, looking west. These are all **planning estimates** from the measured
Blender models and the frame model in `perf.json`. Nothing here is a Unity or phone measurement; those come from the
D pilot and G5.

**Approved strategy** (`ASSET_OPTIMIZATION.md` "Buildings: approved Low-phone strategy"):
- every type gets a LOD chain, occlusion culling, a stand-in beyond 150 m and a simplified Low version;
- full detail within 12 m, configurable per tier;
- higher tiers keep the full designs, and the originals are never overwritten.

**None of the eight types meets its Low targets yet.** Order of work:
1. The **D Shop-House pilot** comes first.
2. Optimisation of the other seven types **stops** until he has tested the pilot on his phone and approved it.

**Checked against `ASSET_OPTIMIZATION.md`:**

| Rule | Plan |
|---|---|
| Simplified meshes with LODs | a per-type LOD chain |
| Distant buildings 128-256 px | one 256 px facade atlas per type for stand-ins |
| Static meshes merged by material and by region, never one giant mesh | stand-ins merged per tile and per atlas |
| Interiors streamed separately | one interior at a time on Low |
| Interactive objects never merged | doors, shutters and glass stay separate at LOD0 |
| New assets pass `AuditAssetCost` before a build | applies to each Low version |

Draw calls (150 on Low) are not modelled. The merging above is what keeps them down; G5 measures them.

## Approved items carried into the plan

- **Water, Option B:** nothing was flooded or added. `GAME_VISION.md` now says about 535-537 km2 land and 88-90 km2
  water.
- **East Pass at 7.5 deg:** accepted under the 26 deg cap. The road-class grades and V11 are unchanged, and V11
  passes.

## Remaining before the first playable

1. His visual approval of these maps; then the layout and `ids.json` are frozen (G1.0).
2. The G1 framework, then G2 terrain and water, G3 roads and placements, and G4 collision and navmesh for the 3 x 3
   tiles. About 14-19 sessions to a first playable on PC (`G1_PLAN.md`; an estimate).
3. The D Shop-House pilot (at G3), then his phone test before any other type is optimised.
4. Designs for the reserved slots (ghats, stepwell, skyline, countryside). Until they exist, the slots keep their
   placeholders, as WORLD-004 allows.

## Known limits

- **Kesar's outline is still a circle.** It is held just outside the circular ring road (radius spread 0.03), so map A
  draws Kesar by its districts instead of that outline. The ring road is the approved first-pass geometry and was not
  reshaped in this pass.
- **The Hill Society still curves around one centre,** because it sits on a round hill. Its terraces are now partial
  arcs at uneven spacing, joined by switchback spurs.
- **Street patterns outside the neighbourhood are indicative.** G3 generates the real ones from each district's style.
- **Skyline visibility ignores buildings,** and the performance figures are estimates.
- **The full run takes about 17 minutes** on the laptop (6 before). Most of that is drawing the satellite previews, which got
  heavier with the street-following massing.

## Assumptions (benchmarked at G5 and M8, not measured)

`VALIDATION.md` "Performance assumptions" lists them. In short:
- Low phone: 150k triangles, 150 draw calls, 1.2 GB.
- Interiors stream per placement.
- Exteriors merge per tile.
- Terrain at 8 m samples.
- A horizon mesh and landmark impostors beyond the streamed tiles.
- Flat water planes.
- Vegetation instanced from seeds.
- NPCs by tier.

## For approval

1. The revised maps A-E, the before/after images (`compare/`) and the measurements above. That includes the street
   patterns, natural edges, interior allocation, skyline sites and countryside reservations.
2. On approval: freeze the layout and the 1,454 ids (`WorldPlan/README.md` "Freeze"), and start G1 (`G1_PLAN.md`).
