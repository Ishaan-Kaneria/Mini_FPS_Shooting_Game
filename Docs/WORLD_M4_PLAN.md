# M4 world map plan (for approval)

Status 2026-12-13: built and validated, **awaiting Ishaan's approval**. G1 starts only after it. His brief and directions:
`DECISIONS.md` 2026-12-12 and 2026-12-13. Grid: `WORLD_ARCHITECTURE.md` "Coordinates and grids". How to run, the
layers and the id freeze: `WorldPlan/README.md`.

`Tools/worldmap/run.sh` builds everything from `WorldPlan/layers/` (deterministic, seed 230012, about 6 minutes, no
Unity) into `Build/WorldPlan/`: A world map, B Kesar master plan, C neighbourhood plan with slot ids, D1-D3
satellite-style previews, E `map.html` (interactive), and `VALIDATION.md` (every check, measurement and limit).

## Measurements

**World** (25 x 25 km playable, grid 25,088 m: 196 x 196 cells of 128 m, 98 x 98 tiles of 256 m, 24.5 x 24.5 regions
of 1,024 m).

| | |
|---|---|
| Countries | Sura 317 km2 land (Kesar, Vardhana, Himra), Veyra 184 km2 (Aroha, Elara, Tovan), Namar 45 km2 (Mira Port, Luma, Saren) |
| Settlements | 9 cities and 9 villages, all on dry land; closest edges 531 m (Mira Port - Reed Bank) |
| Water | 88 km2 (Gulf of Mira, Crown reservoir, Himra Lake, the Vara and Himra River); land 537 km2 |
| Roads | 41 roads, 199 km: expressway 23, highway 47, regional 55, arterial 20, collector 29, mountain 15, restricted 8 km |
| Rail | 4 lines, 45 km; Kesar Junction joins the Sura Main Line and the Basin Line; 5 stations |
| Structures | 8 named bridges (5.5 km), viaducts 20.2 km, tunnels 32.4 km, 8 grade separations, 0.4 km walled cutting |
| Borders | 12 road and rail crossings, each with a border post |
| Terrain | every 32 m cell within 26 deg (max 25.98), except 101 cells (about 3.2 km) of retaining wall where road beds meet |

**Kesar**: ring road 5.7 km across (17.9 km round, inside the 6 km limit), 19 districts, old city west of the Vara and
modern east, industry 722 m from housing, four Vara bridges, 51 transit stops, three expansion reserves (2.8 km2).

**First playable neighbourhood** (768 x 768 m = 3 x 3 tiles = 6 x 6 cells, origin (-4608, 768), on the Vara's west
bank): 11 streets, 50 crossings, 1,149 slots:

- 516 buildings from approved designs: 239 shop-houses, 83 houses, 55 row houses, 47 arcades, 34 pol houses,
  29 chawls, 28 bungalows, the Crime-Data Station;
- 15 reserved plots with the WORLD-004 "{name} - coming soon" placeholder: the 6 ghats, the Old Stepwell, the shrine,
  the playground, the school annex, the ruined haveli, the cinema, the parking, the water ATM, a development plot;
- 618 block-interior plots, reserved for infill (below).

Every entrance reaches the family home on foot (21.5 ha walkable). Home to the stepwell is 325 m, to Patel Kirana 342 m,
to the station 433 m.

## Validation (`VALIDATION.md`): 23 pass, 2 warn, 0 fail

All of V01-V23 pass: grid, slope cap, rivers downhill and held in their channels, lakes held by dams, countries and
capitals, settlements, bridges at every water crossing, border posts, connectivity, road grades and ground, Kesar's
ring, districts, bridges and interchanges, slots, contents, walking access, riverfront, consistent scales, stable ids,
transit and expansion. Two items warn:

- **V24 water** is his decision (below).
- **V25 the Low-phone frame** fits only once each design type has its Low version (below).

### What changed on his 2026-12-13 directions

- **Roads below their ground: fixed.** Every road and railway now sits on its own graded bed. Ground within 64 m of a
  structure is excluded from the comparison. Ground vs road is 0.30 m at p95 over all roads and at most 1.5 m
  anywhere; no road is over its class grade.
  - Where a road crosses an earlier road's bed at a different level, it passes over (flyover or viaduct) or under
    (underpass or walled cutting) instead of re-cutting the bed.
  - Junctions are held at the bed's level only where the grade allows it.
  - Banks between two beds that would exceed 26 deg are retaining walls: 101 cells, about 3.2 km. The check lists
    them; the slope check exempts nothing else.
- **Ghats:** six secured reserved slots, each reaching the water edge, with the "coming soon" sign until a ghat design
  exists (V19 passes on that basis). The promenade gives the riverside walk meanwhile.
- **Hill towns:** Himra (mean slope 6.8 deg, steepest 19.9) and **East Pass** (7.5 deg, steepest 18.8) are over the
  6 deg guide and under the 26 deg cap. Both are noted and accepted. East Pass is the one he did not name.

## Performance: stand-ins per design type, checked against `ASSET_OPTIMIZATION.md`

Measured from each type's finished models (`BuildingApproval/*/REPORTS/model_stats.json`, heaviest variant; exterior =
walls, doors, windows, roof, roof equipment, gates, utilities; interior = the rest):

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

**The busiest tile, T_032_053** (bazaar and Station Road; 202 slots):

| | Triangles |
|---|---|
| Every building at full detail | 4,128,758 |
| Every building as its stand-in (seen from beyond 150 m) | 11,150 |

What a Low phone draws (150k frame; buildings get 70k after terrain and roads 25k, vegetation and props 20k, people
and vehicles 25k, first person 10k). The worst frame is found over 3,448 walkable spots x 36 headings, 100 deg view:

| Plan step | Worst frame (buildings) |
|---|---|
| Stand-ins beyond 150 m only, measured exteriors nearer | 838,288 |
| + per-type LOD chain (full within 12 m, LOD1 to 60 m, LOD2 to 150 m) | 152,708 |
| + occlusion culling (a hidden building draws only its stand-in) | 135,662 |
| + **Low version of each type**: exterior <= 4,000-7,000, interior <= 15,000, one interior at a time, merged block massing beyond 300 m | **64,900 (fits 70k)** |

The worst spot is on the bazaar near Vav Road, looking south down the street.

**Stand-ins alone do not fit.** The cost is close to the player. Eight terraced shop-houses stand within 20 m at
10,290 each; 7,500 of that is shutters, AC units, wiring and roof tanks. The fit is the per-type Low version
(WORLD-002: the optimised version swapped in place for every copy). **None of the eight types meets its Low targets
yet**; making them is per-type work, before any building enters an Android build.

Ways to close the gap, measured on the same spot:
- **Recommended, adopted in `perf.json`:** full exterior only within 12 m: 64,900. Cost: the far side of a wide street
  shows LOD1 (details as cards), to be judged on his phone at M8.
- Leaner LOD1 (two thirds) and 10k interiors with the 20 m band: 75,900, so not enough alone.
- Give buildings 85k of the frame in the bazaar by taking vegetation down to 5k: no art cost.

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

## Block interiors: reserved now, density his choice

The land behind each block's frontage is laid out now as **618 infill plots** (12 x 18 m module, the B house
footprint, 3 m galis between them, 2 m back setback). Each plot is a secured reserved slot with a stable id. Galis and
open land are walkable, and every plot reaches the family home. Any option below fills these same slots, so no road,
frontage or plot moves.

| Option | Plots built | Worst Low frame | Whole neighbourhood at full detail | Adds |
|---|---|---|---|---|
| Courts and gardens | 0 | 64,900 | 18.2 M | courtyards, kitchen gardens, trees (instanced) |
| Half built | 309 (B houses) | 66,380 | 27.3 M | 309 households; the rest stay courts |
| Old-city dense | 618 (B houses) | 69,370 (at the edge) | 36.4 M | 618 households; galis the only open space |

The frame barely changes, because interiors sit behind the frontages and are mostly occluded. The real costs of
building more plots are elsewhere:
- interiors and fit-outs to vary across more copies;
- NPC households to simulate;
- navmesh in the galis;
- build size: a merged-per-tile copy count, measured at G5.

## Water: 88 km2 against the vision's 125 (his decision)

**A. Add about 37 km2 of water.** This would bring land to 500 km2, exactly the vision's figure.

Moving the coast inland was measured: it would have to move 1.6 km along the whole shore. That floods:
- Canal Gate 100%, Luma 99%, Saren 83%, Red Hills 80% and Mira Port 60%;
- 18 km of roads (Gulf Highway, Luma Road, Vardhana South Road and others).

So the water would have to be added inland instead, for example:
- Reed Bank marshes on the Vara delta (about 15 km2);
- a second reservoir in the Crown Hills (about 10 km2);
- wider Vara backwaters below Kesar (about 8 km2);
- town tanks (talav) (about 4 km2).

Cost of A:
- data and generator work: a few hours, then a rerun;
- some roads rerouted and bridges added, which would need checking;
- more shoreline to dress;
- water itself is cheap to draw (flat planes per tile).

**B. Change the vision number** to about 90 km2 of water and 535 km2 of land.

Cost of B:
- one line in `GAME_VISION.md`, nothing regenerated;
- 37 km2 more land to fill, which is mostly wild land generated at runtime from the seed and stored as nothing.

## Other points for his attention

- **Family home:** provisionally the approved F Pol Khadki (house 2), inside the gated pol, 210 m from the stepwell.
  His call.
- **Mountains under the 26 deg cap:** peaks reach 1,652 m, but as broad massifs, with no cliffs or sharp summits.
  Mountain roads need 32 km of tunnels and 20 km of viaducts. These are long, costly structures to model; the alternative is fewer road links through the
  ranges.
- **Rail** cannot reach Himra, Elara, Luma or Saren at 2.5%; they are reached by road, cable car or ferry.
- **Terrain grain:** a residual comb of about 1 m from the slope cap remains on about 0.17% of cells at the 32 m preview
  resolution. G2 regenerates terrain at 8 m.
- **Placeholders:** the 15 reserved plots stay fenced until their designs exist (WORLD-004). The ghats are the ones that
  matter most for play.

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

1. Maps A-E and the measurements above, including the 1,402 stable ids (frozen on approval, `WorldPlan/README.md`).
2. Water: option A (add inland water) or B (change the vision number).
3. The Low-phone plan: per-type Low versions with the targets above, full detail within 12 m (or one of the
   alternatives).
4. Block-interior density: courts, half built or old-city dense (or leave reserved for now).
5. The provisional family home.

After approval: G1, the generation framework, built to the approved map.
