# G3a: roads and streets for the 3 x 3 Kesar tiles (report for review)

Date 2026-12-13. Authorisation: "G2 FINAL APPROVAL AND G3a DEVELOPMENT AUTHORISATION". **Stopped after G3a: G3b
(building placement) is not started.** Save v2 is not implemented; the save format and `SaveMigration.Version` are
unchanged. No traffic, NPC, police or extra multiplayer behaviour was built.

Labels: **[measured]** = produced by a check, on the Studio unless it says harness. **[harness]** = the same check code
run locally on the network, without a Unity process (`WorldGenStreetsCheck`, pure C#). **[estimate]** = reasoned, not
measured. **[provisional]** = a working assumption that needs Ishaan's decision. **[untested]** = needs graphics or
hardware.

Area: the 768 m neighbourhood, 3 x 3 tiles of 256 m, 6 x 6 cells of 128 m (origin x -4608, z 768), on the frozen M4
baseline (`m4-approved` = 7cc1c6cf).

## 1. Implementation summary [done]

| Part | File | What |
|---|---|---|
| Street data export | `Tools/worldmap/wm_export.py` -> `WorldPlan/export/g3a_streets.json` | M4 streets (polygons, widths, names), crossings, galis, chowks, pol gates, open spaces, access corridors, routes, the trunk road with its bridge. Older exports byte-identical. |
| Road graph (runtime data) | `Assets/Scripts/Runtime/RoadGraph.cs` | Serialisable nodes, segments, lanes, connectors, crossings, walking nodes and links; stable ids; access flags (car, auto-rickshaw, two-wheeler, pedestrian, transit, emergency, police). Data only: no behaviour. |
| Network | `Assets/Scripts/Editor/FPSKitWorldGenStreets.cs` | Classification, lanes, junctions, kerb corners, footways with kerb ramps and raised lane mouths, galis, chowks, plaza, promenade, bridge deck and abutment, swept-path turning, walking graph; tessellation draped on the G2 8 m terrain triangles. |
| Stages | `FPSKitWorldGen.cs` | `streets` (solid, collider) and `streetdeco` (detail, Backdrop layer, no collider) join `WorldGen.Stages`, upstream `height`. |
| Checks | `FPSKitWorldGenStreetsCheck.cs` (pure) + `FPSKitWorldGenG3a.cs` (Unity) | G3A-01..23 (section 5). `FPSKitBatch.VerifyWorldGenG3a`. |
| Tiles in scenes | `FPSKitWorldGenG3a.cs` | Copies of both G2 scenes with street tiles: `Assets/FPSKit_Generated/WorldG3a/WorldG3a_{A_UnityTerrain,B_MeshChunks}.unity` (git-ignored, regenerable). Option B uses the stage outputs (`WorldG3a/tiles/`); option A gets its own tiles from the same network draped on Unity Terrain's triangles (`WorldG3a/tilesA/`, section 7). |
| Previews | `Tools/worldmap/wm_g3a_preview.py` | 13 CPU-only data previews A-M (section 9). |
| Benchmark | `G2Benchmark.cs`, `g2-bench-analyse.py` | Draw calls, batches, SetPass calls, triangles and vertices per frame (`ProfilerRecorder`); `-fpskitBenchStage G3a` flies the G3a scenes. Not run (needs his approval). |
| Sync protection | `Tools/Cloud/` | Section 10 (separate commit 2d85daa8). |

How the street surface is built:
- **Draping.** Every surface is laid on the exact triangles of the G2 8 m terrain (the SurfaceStage mesh), at +4 cm
  (roads) or +19 cm (kerbed footways). A cell's mesh is split along the terrain triangles and the profile breakpoints, so
  it sits on the ground everywhere: no floating, no burying, no gaps.
- **Dimensions.** All M4 widths are kept; nothing is widened. Carriageway = width - 2 x footway for kerbed classes.
  Shared lanes (bazaar, pols) have no kerb.
- **Crossings.** Zebras have perpendicular kerb ramps (2.4 m wide, 1:12) with tactile strips. Side lanes meet the main
  footway as raised lane mouths (continuous footway), so a walker never steps down.
- **Collision.** Detail (kerb faces, footway edges, markings, zebras, stop lines, tactile paving) is a separate mesh on
  the Backdrop layer without a collider (CLAUDE.md). The solid mesh carries one MeshCollider per tile. No
  NavMeshModifier is added.

## 2. Infrastructure statistics [measured: Studio job 20261213-145711-check, same as the harness]

| Item | Count / length |
|---|---|
| Street centreline in the tiles | **5,052 m**: arterial 768 m (Station Road, 20 m), collector 768 m (Ghat Road, 14 m), street 1,976 m (Pol Road and Vav Road 12 m, Mill Lane 10 m), lane 1,540 m (bazaars and pol lanes 6-9 m) |
| Segments / nodes | 33 segments (32 on the ground, 1 bridge deck); 27 nodes: 16 junctions, 9 edge entries, 1 pol gate, 1 bridge head |
| Vehicle lanes | 78 lanes, 11,163 m of lane centreline |
| Turning connectors | 140 (56 straight, 42 left, 42 right) |
| Crossings | 59: 29 zebras with tactile paving, 19 zebras with tactile and audible signal (arterial), 9 raised lane mouths, 2 duplicate M4 ids built as one zebra each |
| Footways, kerbs, ramps | footways both sides of every kerbed street; 96 kerb ramps; 515 kerb faces; 172 kerb corner pieces |
| Galis, passages, chowks | 104 galis (18 main, 86 side lanes), 45 passages, 30 chowks, 17 pol gates (M4 data, laid as paving) |
| Plaza / promenade / ghats | Vav Chowk stepwell square; the ghat promenade (868 m of walk); 6 ghat connections |
| Bridge | Station Road deck from the abutment (x -3983.5) to the tile edge (x -3840), 143.5 m in the tiles; footways both sides, parapets 1.1 m; 8 piers over water |
| Underpasses | **none required** (no M4 road passes under another; the promenade stops where headroom under the deck is below 2.4 m). Nothing was added to demonstrate one. |
| Walking network | 3,406 nodes, 3,522 links, 22.4 km: footway 6.5 km, galis 5.8 km, entrances 3.8 km, passages 1.6 km, shared streets 1.5 km, promenade 0.9 km, plaza 0.7 km, crossings 0.6 km, ghats 0.4 km, open ground 0.4 km, bridge footways 0.3 km |
| Surface pieces | 4,539 pieces (3,294 solid), 599 walls; 7,265 stable ids |

## 3. Vehicle compatibility [measured; vehicle sizes provisional]

The existing car (`Saloon`, reference, from the game's car prefab: 4.72 x 1.84 m, wheelbase 2.84 m, 36 degree lock)
and five provisional sizes: Hatch, Pickup, Minibus, auto-rickshaw (assumed 2.64 x 1.30 m, wheelbase 2.0, 42 degrees),
two-wheeler (assumed 1.9 x 0.75 m). The swept-path check drives each body (0.2 m clearance) along lead-in, arc and
lead-out, and requires it to stay on carriageway, junction box and kerb fillets.

| Vehicle | Movements | Fit | Use the opposing lane to turn |
|---|---|---|---|
| Saloon (reference) | 100 | 100 | 6 |
| Hatch | 100 | 100 | 3 |
| Pickup | 100 | 100 | 10 |
| Minibus | 120 | 120 | 13 |
| Auto-rickshaw (assumed) | 140 | 140 | 0 |
| Two-wheeler (assumed) | 140 | 140 | 0 |

Classification by street (no street widened, narrow lanes kept narrow):

| Class | Streets |
|---|---|
| Car (all vehicles) | Station Road, Ghat Road, Pol Road, Vav Road, Mill Lane, Mochi lane (7 m), Chawl lane (8 m) |
| Smaller vehicles only (auto, two-wheeler) | Manek Bazaar (9 m, shared, pedestrian priority), Kansara Bazaar (8 m), Desai ni Pol (6 m, gated), Kansara Pol lane (7 m) |
| Pedestrian only | all galis and passages (M4 lanes 2-4 m), chowks, the plaza, the promenade, the ghats |

Gradients: steepest lane **5.90 %** against limits of 6 % (arterial), 8 % (collector, street) and 10 % (lane). The bridge
approach is at most 6.00 %. **No conflict with the frozen layout was found. Nothing was changed in M4.**

## 4. Graph summary [measured]

- Deterministic: the graph hash (7e7ce583c57f, Studio and harness) is identical for a second build and for shuffled input.
- Ids derive from M4 ids, for example `RD-000042:S03`, `RD-000042:S03:F0` (lane),
  `J:RD-000042+RD-000043` (junction) and `RD-000042:X01` (crossing).
- **Fields.**
  - Segments: road id and key, class, speed class, width, carriageway, footway, shoulder, access, structure and
    clearance, shared surface, pedestrian priority.
  - Lanes: direction, index, width, speed, access.
  - Connectors: turn, permitted vehicles, radius, encroachment.
  - Crossings: kind, tactile, signal.
  - Walking links: kind, width, length, max grade, step-free.
- **Traffic.** Left-hand, from WORLD-008 (approved 2026-12-13). The generator reads `driving_side` from the rule data
  (`RuleParams`, `Assets/Resources/RuleParameters.json`), and the cache key includes it. Check G3A-W8: 78 of 78 lanes on
  the left; with the parameter set to right, 78 of 78 on the right.
- **Connectivity.** Every lane is reachable from an entry and leads to an exit, for each class:
  - car: 64 lanes;
  - auto-rickshaw and two-wheeler: 78;
  - emergency: 70;
  - transit: 32.
- **Transit, emergency and police** are access classes only; no behaviour is built.
- **Walking network.** One connected network. All 1,415 slot entrances are linked; median link 2.3 m, longest 10 m.
- **Routes.** M4's six routes through the walking graph:

  | Route | Graph | M4 straight-line estimate |
  |---|---|---|
  | Home to the stepwell | 494 m | 325 m |
  | Home to the kirana | 388 m | 334 m |
  | Home to the station | 486 m | 425 m |
  | Home to the Vav Ghat | 514 m | 471 m |
  | Station to the Station Ghat | 368 m | 328 m |
  | Home to the chawls | 136 m | 126 m |

## 5. Validation

G3A-01..17 and 18a: the shared network checks, run on the Studio in `VerifyWorldGenG3a` on the generated stage outputs
(and before that in the harness). 18-23: Unity-side. Studio job **20261213-113213-check**: results below.

**Final run: Studio job 20261213-145711-check, 2026-12-13 20:27-20:45 IST: 35 passed, 0 failed, 0 held, 4 pending
(graphics).** Report: `Build/WorldGen/g3a/g3a-report.json`.

| Check | What | Result [measured] |
|---|---|---|
| G3A-01 | continuity across tiles and cells | 30,720 seam samples, 0 mismatches |
| G3A-02 | matching elevations at seams | 0.000 mm |
| G3A-03 | road-terrain alignment | 0.00 mm against rule, 4-19 cm over terrain, deck never under ground |
| G3A-04 | gradients | steepest lane 5.90 % |
| G3A-05 | junction connectivity | 16 junctions for 17 crossings, 0 dangling |
| G3A-06 | lane connectivity per class | all lanes reachable and leaving, every class |
| G3A-07 | turning feasibility | all 6 vehicles fit every permitted movement |
| G3A-08 | classification, no widening | 0 widened |
| G3A-09 | bridge | deck 7.47 m over water, soffit 6.27 m, grade 6.00 %, joint 0.5 mm |
| G3A-10 | underpass clearance | N/A: no underpass in the tiles |
| G3A-11 | pedestrian accessibility | 96 ramps flush, max 8.33 %, tactile everywhere, 1 walking network |
| G3A-12 | entrances | 1,415 of 1,415 linked |
| G3A-13 | riverfront | 57 promenade links all connected, no paving over water |
| G3A-14 | ghats | 6 ghats joined top and water end |
| G3A-15 | road/water | 0 pieces touch water |
| G3A-16 | gaps and intersections | 0 steps, 0 overlaps, 0 pieces on plots |
| G3A-17 | stable ids | 7,265 ids, 0 duplicates, all from M4 |
| G3A-18, 18a, 18c | determinism | 1 and 4 workers byte-identical; network rebuilt identical; built once for 3 runs |
| G3A-STAGE | stage outputs = tessellation | 72 of 72 identical |
| G3A-19, 19b | incremental rebuild | one gali removed: 1 cell stage, 1 of 9 tiles, 0 G2 stages; undo restores the exact output |
| G3A-20 | interrupted generation | crash after 164 cell stages, resumed identical |
| G3A-21a (B, A) | collider = drawn surface | 16,308 rays each, 0 missed, worst 0.03 mm |
| G3A-21 (B, A) | floating origin shift | same heights within 2 mm |
| G3A-A | option A clearance | min 39.0 mm over Unity Terrain, 0 below |
| G3A-LAYER (B, A) | Backdrop detail, one collider per tile, no NavMeshModifier | as required |
| G3A-22 | budgets (both tile sets) | all within (section 8) |
| G3A-23a | G2 outputs unchanged | 144 of 144 byte-identical |
| pending | draw calls, rendered look, GPU and Android, LOD | section 12 |

**The first run (job 20261213-113213-check) failed 5 checks; all were fixed (commit d7425e2d):**

- **G3A-21a and G3A-21, both scenes.**
  - 56 rays "missed" because those sample points lay past the area's edge, where galis leave the tiles and nothing is
    built. The samples now stay inside the tiles. This is a check error, not a geometry one.
  - The worst hit, 40 mm, was a real defect. 866 paving slivers under 5 mm wide came from each gali segment's rectangle
    and joint disc being cut out of each other. Float32 vertices and PhysX cooking cannot hold such slivers, so rays fell
    through to the ground.
  - Galis now have mitred joints, which leaves no slivers. Solid pieces fell from 5,448 to 3,294. The graph's content
    is unchanged (compared field by field).
- **G3A-A:** Unity Terrain uses the other diagonal (section 7). Option A now has its own tiles.

## 6. G1 and G2 regressions

Same Studio job, with the street stages in the pipeline [measured]:

| Regression | Result |
|---|---|
| G1 framework (`VerifyWorldGen`) | 31 passed, 0 failed |
| G1 kill test (SIGKILL after 70 cells) | resumes and ends identical (cfbaa7d35138 both) |
| G2 (`VerifyWorldGenG2`) | 26 passed, 0 failed |
| G2 outputs (G3A-23a) | 144 of 144 byte-identical to G2's own run |
| G2 benchmark player (`BuildG2Bench` + smoke) | builds and runs the route headless; the new render counters are recorded. Draw calls and batches are unavailable without a GPU, as expected: the smoke run proves only that the player boots, not performance |
| Compile | clean |

## 7. Terrain integration [measured]

- **Alignment.** Every draped sample lies on the network's own surface exactly:
  - 0.00 mm mesh against rule;
  - 4-19 cm above its terrain triangle;
  - the bridge deck is never below the ground.

  Before this was enforced, the deck dipped up to 0.36 m under the abutment fill; it now clears the ground under its
  whole width.
- **Seams.** At every tile and cell seam both cells' meshes give exactly the network surface (30,720 samples; 0 mm).
- **Drainage and the riverbank.** No street, footway or paving reaches the water (G3A-15). The promenade stays on the
  bank. Lanes have the terrain's own fall (at most 5.9 %) and the bridge deck a 0.6 % cross-fall.

  **Not modelled:** drains, gullies and kerb outlets. They are detail for a later visual pass [deferred].
- **Transitions.**
  - Kerb ramps meet the road flush (0 mm) at 1:12.
  - Raised lane mouths keep the footway level.
  - Paving that meets a footway's back edge ramps from kerb height.
  - Every raised edge next to bare ground has a closing face (0 unexplained steps, 0 overlaps, 0 pieces on building
    plots).
- **Walking grades on the terrain [measured].** 187 of 3,522 walking links are steeper than 1:12 over some 2 m. Steepest
  is 30.5 %, on galis and open ground following the M4 terrain. This is the ground, not built ramps; it is reported,
  not failed.
- **Option A (Unity Terrain) [measured].** The first Studio run draped A's streets on option B's triangles. Unity
  Terrain splits each 8 m square on the other diagonal, so the streets sank up to 270 mm under it in 16 places, on the
  riverbank by the promenade (G3A-A failed). The harness reproduced this exactly: -270.1 mm against the measured
  -269.6 mm, the same 16 points, and the same 635 mm maximum.

  Option A now gets its own street tiles. They are the same network draped on Unity's triangles
  (`Tessellate(..., unity: true)`), so the streets sit exactly 4 cm (roads) or 19 cm (kerbed footways) above Unity
  Terrain. Option B's stage outputs are unchanged. If he chooses A, this becomes a stage variant (about half a
  session [estimate]). A stays buildable and switchable.

## 8. Budgets

Provisional per-tile budgets proposed in G3a (his to approve): solid 10,000 triangles, detail 5,000 triangles, 2
renderers, 1 material, 1 collider, assets 2 MB, mesh memory 2 MB.

| Tile | Solid tris (B / A) | Detail tris | Assets KB (B) | Mesh memory KB (B) |
|---|---|---|---|---|
| T_031_052 | 3,650 / 3,666 | 1,797 | 684 | 680 |
| T_031_053 | 4,047 / 4,015 | 2,204 | 786 | 782 |
| T_031_054 | 4,098 / 4,100 | 1,852 | 747 | 743 |
| T_032_052 | 3,335 / 3,309 | 818 | 520 | 516 |
| T_032_053 | 3,366 / 3,373 | 1,178 | 577 | 573 |
| T_032_054 | 4,146 / 4,140 | 936 | 649 | 645 |
| T_033_052 | 3,781 / 3,746 | 1,093 | 642 | 638 |
| T_033_053 | 5,260 / 5,309 | 1,388 | 853 | 849 |
| T_033_054 | 3,508 / 3,509 | 1,168 | 619 | 616 |

- **Triangles and assets [measured].** Every tile is within its budget. The worst tile, the bridge's, uses 53 % of the
  solid budget.
- **Mesh memory [fixed 2026-12-13: computed from the mesh layout].** The old figure (`Profiler.GetRuntimeMemorySizeLong`,
  about 400 then 680 KB per tile) depended on the editor's state. The check now adds the vertex buffers (stride x vertex
  count) and the index buffers, doubled while a CPU copy is kept (`isReadable`). Studio job 20261213-153214-check: 677,
  779, 744 KB ... per tile; 6,035 KB for all 9 tiles. The CPU copy explains the jump to 680 KB: the GPU half is about
  340 KB a tile. G3b decides whether the street meshes stay readable (runtime collider rebuilds) or drop the CPU copy
  (half the memory). GPU allocation itself is measured only by a rendered run.
- **Draw calls [estimate].** 2 per tile (one solid mesh, one detail mesh, one shared material), so about 18 for the
  area before batching. The real number needs a rendered frame (section 12).
- **Colliders.** 1 MeshCollider per tile, which bakes in 2-4 ms [measured].
- **Navmesh.** No NavMeshModifier was added; the detail mesh is on Backdrop. The navmesh itself is G4.

## 9. Previews (CPU-only data plots, **not rendered screenshots**)

`Build/WorldGen/g3a/index.html` (from the Studio dump). The images are `g3a_A_overview.png` .. `g3a_M_budget.png` in
the same folder:

| Preview | What it shows |
|---|---|
| A | overview |
| B | street hierarchy |
| C | vehicle access |
| D | lane and junction graph |
| E | bazaar |
| F | residential lanes and pols |
| G | walking network |
| H | bridge plan and long section |
| I | cross-sections |
| J | turning paths with swept bodies |
| K | tile seams |
| L | G2 vs G3a |
| M | per-tile budget |

The rendered look is a pending graphics test (section 12).

## 10. Sync protection test results [measured]

- **Isolated test** (`Tools/Cloud/test-sync-protection.sh`, scratch project and scratch "Studio" through a stand-in ssh):
  **21/21 passed**.
  - The before/after dry run differs only in the protected folders.
  - Sources still sync, Studio output survives, and stale laptop copies cannot overwrite it.
  - The deletion guard refuses 122 files and any removal under `FPSKit_Generated/`; its override works.
  - A missing `.meta` is refused, including the Studio-GUID hint and folder `.meta`s.
  - A GUID change is refused.
  - Backups work, `--restore` works, and `Preserved/` is untouched.
  - Rollback gives the pre-protection transfer line for line; `--on` restores the protection.
- **Live, read-only, on the real Studio before applying:**
  - A dry run with the pre-protection tooling would have **removed 160 G2 files** (`Assets/FPSKit_Generated/WorldG2/`,
    this job's input). With the protection, 0 removals.
  - Every other line of the two transfer lists is identical.
  - A local full listing of `Assets/` (11,773 entries) found no asset without a `.meta`.
- **Applied live:** the next sync, at 17:01 IST, passed the guard: 12 new, 13 changed, 0 removed.

## 11. Rollback command

`Tools/Cloud/sync-rollback.sh` turns the protection off. Back on: `--on`. Check: `--status`. Restore what a sync moved:
`--restore sync-<time>`. See `Docs/CLOUD_DEVELOPMENT.md` "Sync protection".

## 12. Outstanding graphics tests [untested]

| Test | Where | Needs |
|---|---|---|
| Draw calls, batches, SetPass per tile with streets (now recorded by the benchmark) | laptop, `Tools/g2-bench.sh` with `-fpskitBenchStage G3a` | his approval per run |
| Rendered look: z-fighting of streets on the ground at distance, kerbs and markings legibility, vertex-colour shading | laptop captures | approval |
| GPU memory and frame time of the street meshes; Android 4 GB phone | laptop, phone | approval, his phone time |
| LOD and distance culling of the detail mesh (Backdrop cull distance) | laptop | approval; LOD meshes come in G4 |

## 13. Save v2 decisions and proposed rules

Nothing was implemented; the save format is unchanged. The proposal is `Docs/proposals/SAVE_V2_PROPOSAL.md`.

- **Section 8 of the proposal:** decisions 1-2 (folder layout; copy-never-convert migration) are his.
- **To the rules keeper** (`Docs/rules/REQUESTS.md` items 1-3): decisions 3-5.
  - Which NPCs persist: proposed, with his provisional preference recorded.
  - How long dropped items stay.
  - Characters moving between hosts.
- **Item 4: driving side.** Settled by WORLD-008 (left-hand; the old desert arena unchanged).

No rule was converted, approved or edited by this session. To bring back before G3b.

## 14. Limitations

- **Deferred (optional for G3a, his note).** Drains and gullies; road wear and texture (vertex colour only); street
  furniture; signs and signals as objects (crossings carry `signal` as data); lane-level markings for turn arrows.

  Centre and edge lines, stop lines, zebras and tactile strips are built (detail mesh).
- **M4 data findings, handled without changing M4:**
  - Two pairs of crossings 0.5 m apart are built as one zebra each, keeping both ids.
  - Some galis stop short of any street in M4. They join the network by 23 short **open-ground** walks (368 m in all,
    unpaved, outside every plot), listed in the walking graph as `open-ground`. **His decision 2026-12-13:** they stay
    unpaved paths, except where a building entrance opens onto one; those are paved as footpaths (`passage`). Measured
    on the Studio: 13 unpaved (255 m) and 5 paved (113 m). The figure 23 counted links; the walking graph holds 18 walks.
- **The promenade** is cut under the bridge deck where headroom is below 2.4 m (west of x -3932.5).
- **Walking links on steep ground** (galis and open ground) follow M4's terrain: 187 links are steeper than 1:12. Ramps
  or steps there would come with buildings (G3b).
- **No LOD.** One solid and one detail mesh per tile (G4). Draw calls are estimated, not measured.
- **Placeholder vehicles.** Five of the six vehicle sizes are assumptions; only the saloon is the game's own car.

## 15. Docs and hashes

| Commit | What |
|---|---|
| a47cf31e | street network, lane and walking graphs, street stages and checks |
| e6d7f2ac | Unity-side runner, network cache by content, benchmark render counters |
| 2d85daa8 | sync protection (separate commit, his section 4) |
| de2c2aa5 | rollback switch git-ignored |
| 4fb75896, 43ea6ddc | CPU-only previews A-M |
| d7425e2d | fixes from the first Studio run (mitred galis, option A tiles) |
| this commit | this report, STATUS, DECISIONS |

- **Docs:** this report; `Docs/CLOUD_DEVELOPMENT.md` "Sync protection"; `Docs/rules/REQUESTS.md` items 1-4;
  `Docs/proposals/SAVE_V2_PROPOSAL.md` (unchanged, waiting on him); STATUS.md; DECISIONS.md.
- **Hashes [measured]:**
  - graph 7e7ce583c57f;
  - surface pieces 666728272fd1;
  - all stage outputs 922bb22eb538;
  - baseline `m4-approved` 7cc1c6cf.

## 16. FP1 estimate [estimate]

G3a took one long session plus two Studio runs (22 and 18 minutes). Remaining: G3b 2-3 sessions, G4 first-playable part 2-3, so **4-6
sessions to FP1**, plus his reviews, the Save v2 decisions before G3b and the graphics benchmark when he approves it.
Largest unknowns: navmesh seams (G4), the graphics result (if it reverses A/B: about one session), and what he decides
for the open-ground gali links.

## 17. G3b sequence (after his review of G3a and the Save v2 decisions)

1. Save v2 approval (layout, migration) and the keeper's answers to REQUESTS.md 1-4.
2. G3b placements:
   - approved designs into their slots through the type contract (WORLD-001/002);
   - placeholders in empty slots (WORLD-004);
   - plinths for the 3 small-foundation sites G2 measured (recheck);
   - ghat models on their slots (steps belong to the model);
   - entrances checked against the walking graph's entrance links (all 1,415 are linked now).
3. Re-run G3a's checks with buildings, then the visibility re-check.
4. G4 first-playable part: navmesh per tile with seams, collision, vegetation, streaming of the street tiles.
