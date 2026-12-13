# G2 report (2026-12-13)

G2: terrain and water for the first 3 x 3 Kesar tiles (the 768 m neighbourhood, T_031..033 x 052..054, cells
62..67 x 104..109), with an evaluation of Unity Terrain (A) against mesh chunks (B). Authorised by Ishaan 2026-12-13
("FINAL G1 CLOSURE AND G2 DEVELOPMENT AUTHORISATION"). Everything measured here ran on the free Lightning Studio
(4 vCPU, CPU only, no GPU). Nothing ran on the laptop except lightweight Python and compile checks.

Labels used below: **[done]** built and verified; **[provisional]** a working choice he has not approved;
**[estimate]**; **[assumption]**; **[not tested]**.

## 1. G1 closure [done]

G1 was closed as functionally complete on 2026-12-13 (his option 2, commit 7e8df660). The laptop walk was CPU-only: 0
frames rendered, 3 heat-guard freezes, and the uncapped loop at 2,458 fps probably contributed to the heat. Its logs are
preserved (`G1_REPORT.md`). Graphics moved to the G2 player benchmark (prepared, section 8); streaming moved to G4.

## 2. G2 status: done, stopped before G3

- **Studio job `20261213-095029-check`: all 6 steps passed.** CompileCheck; `VerifyWorldGenG2` **26/26**;
  `BuildG2Bench` (Linux player, 168 MB); player smoke test (both scenes plus the INVALID guard); G1 framework
  `VerifyWorldGen` **31/31** with the G2 stages; real SIGKILL kill test passed.
- The earlier job `20261213-094511-check` failed 3 checks. Two were checks without the right spec: the st.station bridge
  span, and ghat ends tested to centimetres at 8 m. The third was a missing report folder. All three are fixed
  (provisional decisions 1 and 2).
- Reports: `Build/WorldGen/g2/g2-report.json`, the grid and visibility dumps, and the logs in
  `Build/Cloud/20261213-095029-check/logs/`.
- Studio cost: about 12 min of job time. CPU averaged 36 % (peak 57 %) of 4 vCPU; Unity peaked at 5.3 GB RSS.

## 3. Previews [done]

`Build/WorldGen/g2/index.html` (open locally). These are made by `Tools/worldmap/wm_g2_preview.py` from the Studio's
dumps, with no GPU:

- A: height map, 126.7 m (river bed) to 142.7 m;
- B: slope map, with the 10 places closest to 26 degrees circled;
- C: three river and bank sections;
- D: six ghat sections;
- E: tile and cell boundaries, with the seam results;
- F: zoomed crops of the steepest places;
- G: Qila and Spire visibility for each observer;
- H: the 3 x 3 overview (streets, ghats, river);
- I: before and after. G1 had a flat 140 m datum with the river as a hole; G2 has the 8 m terrain.

## 4. Validation (all measured on the Studio) [done]

| Check | Result |
|---|---|
| Cell boundaries | 0 mismatches over 36 cells: shared edge samples are identical |
| Tile seams | A 0.00 mm, B 0.00 mm between tiles. Against the source: A 0.98 mm (16-bit heights), B 0.01 mm |
| Continuity | 97 x 97 samples, all finite, no holes |
| Slope | max **22.87 degrees** at (-3908, 940); 0 over 26; 0 over 24. All ten steepest are on the west riverbank (x -3900 to -3940) |
| Retaining walls | M4 has 20 approved wall cells in the export window and **none inside the 3 x 3 tiles**, so no exception was needed. The walls are untouched |
| Water alignment | 1,038 wet samples: bed above water 0, uncovered 0, water level error 7.6e-6 m |
| Dry pockets below the waterline beside the river | 0 |
| Bank continuity | the west bank top changes at most 2.01 m between 8 m rows (limit 3.90 m) |
| Ghats | all six walkable from the promenade to the water. Ramps 11.6-13.0 degrees; steepest metre 16.9 degrees; bottoms -0.37 to +0.30 m from the water |
| Road grades | every street and trunk road is within its class limit, with bridge spans skipped. st.station 2.2 % (limit 6 %); the highest street is 2.0 %. Cross-fall at most 1.6 %. **Alignment with M4's graded road beds: 0.00 m** everywhere |
| Building placement | 1,042 slots: 1,033 level (<= 0.3 m), 3 need a small plinth (worst 0.32 m, SLT-000250), 0 stepped; entrances within 0.12 m of their footprint; 0 corners in the river |
| Stable ids | all 1,042 slots in the tiles are generated under their frozen ids; the map validates against the frozen set |
| Determinism | 1 and 4 workers give byte-identical output (hash b4cba5d53a34) |
| Incremental | **ghat edit:** 4 of 144 cell stages, in exactly the 2 cells within reach; 1 of 9 tiles rebuilt (A 128 ms, B 181 ms). **River level +0.5 m at one point:** 18 of 36 cells. **Undo** restores the original hash exactly |
| Interrupted recovery | crash between output and checkpoint, then resume: identical (59 skipped). The G1 real SIGKILL test still passes with the 4 stages |
| Floating origin | shifting every root by (-1234, 0, 777) changes ground heights and seams by at most 0.02 mm, in both A and B |
| Qila / Spire visibility | each seen from **351 of 351** observers: 315 street points every 16 m, 30 chowks, 6 ghat tops. Terrain only |

## 5. A (Unity Terrain) vs B (mesh chunks), measured on the Studio (CPU only)

| Measure (9 tiles) | A Unity Terrain | B mesh chunks |
|---|---|---|
| Build time (from generated cells) | 5,380 ms | **2,916 ms** |
| Incremental, 1 tile after a ghat edit | **128-148 ms** | 163-181 ms |
| Collider creation | 12.1 ms (TerrainCollider) | **8.6 ms** (baked MeshCollider) |
| Asset size on disk | **1,882 KB** (after trimming Unity's defaults; 14,158 KB with them) | 2,600 KB |
| Runtime memory of the assets (estimate, CPU side) | **1,725 KB** | 2,549 KB |
| Vertices / triangles | 9,801 / 18,432 (maximum; LOD draws fewer) | 11,940 / 19,968 (exact, including skirts) |
| Scene load / unload (editor, additive) | **63 ms / 11 ms** | 95 ms / 20 ms |
| Seam at tile edges | 0.00 mm | 0.00 mm |
| Against the source | 0.98 mm (16-bit quantisation) | **0.01 mm** |
| LOD | built in (pixel error) | none yet (G4: per-tile LOD meshes) |
| Colour | one 32 x 32 layer per tile (a texture per tile) | vertex colours, one shared material |
| Floating origin | 0.02 mm | 0.02 mm |
| Shared: water, massing, horizon | the same meshes | the same meshes |

Horizon (shared by both): 38,809 vertices and 76,760 triangles at 128 m over the whole basin, 3.9 MB, with a hole over
the 3 x 3 tiles. The 8 m terrain meets the 128 m horizon with a gap of at most 5.73 m; B hides it with 7 m skirts.
**[not tested] A has no skirts yet:** for A, the horizon join needs the graphical check.

**[not tested] What decides it** is frame time, draw calls, GPU memory, LOD popping and the Android result. None of
these can be measured without a GPU.

## 6. Recommendation (his choice; nothing is final)

**Provisionally B (mesh chunks), with A kept buildable until the graphical comparison.** Reasons:

- **Android with 4 GB of RAM:** URP Terrain Lit costs more per pixel and per draw on mobile GPUs than a simple
  vertex-colour or unlit mesh. That is an [assumption], to be confirmed on his phone.
- **The basin needs one pipeline:** the far horizon, the bridges, the ghats and the G3 street beds are all meshes, and
  B shares their materials and batching.
- **Exactness:** B reproduces the source to 0.01 mm against A's 1 mm. That matters for kerbs and steps at G3.
- **Simpler at run time:** B has one shared material where A needs a texture per tile; B has 7 m skirts at the edges.
- **A's real advantages:** smaller assets (-28 %), slightly faster incremental tile rebuilds, faster load, and built-in
  LOD. The LOD is the one that matters at distance, so the graphical test should compare **B with per-tile LOD against
  A**.

What would change the recommendation: if the laptop or phone benchmark shows A at least 15 % faster at the 60 fps cap,
or B's LOD popping looks worse. Switching would cost about 1 session [estimate]: the per-tile builder only.

## 7. CPU, memory and generation measurements (Studio, 4 vCPU)

- **Generation, 36 cells x 4 stages:** 1,577 ms wall with 4 workers (height 328, surface 232, water 260, massing 391 ms)
  and 1,649 ms with 1 worker. The work is small and checkpointing dominates the wall time, as in G1.
- **Memory:** the editor process stayed at 1,249 MB (+7 MB for generation). The whole job peaked at 5.3 GB RSS, most of
  it the player build.
- **Player build:** 263 s, 168 MB, Linux x86_64, both scenes.
- **Player smoke (headless, no GPU):** in each scene, 598 frames in 10 s against the 60 fps cap (expected about 600);
  100-101 MB allocated at peak; streaming "not active", reported correctly. Without the smoke flag the no-render run
  exits 3 as INVALID.

## 8. Outstanding graphics and hardware tests

These are prepared and not run. They wait for his approval: see "Outstanding graphics and hardware tests" below.

## 9. Save v2 proposal

`Docs/proposals/SAVE_V2_PROPOSAL.md`. It needs his approval before G3b. It changes nothing today.

## 10. Sync-exclusion proposal

`Docs/proposals/SYNC_EXCLUSION_PROPOSAL.md`. `Tools/Cloud` is unchanged. A second live example happened during G2:
the 15:20 sync moved 160 G2 files, all this session's own output, regenerated in the next job.

## 12. Commits and docs

This G2 commit adds:
- `FPSKitWorldGenTerrain.cs` and `FPSKitWorldGenG2.cs`;
- the changes to `FPSKitWorldGen.cs`, `FPSKitWorldGenTest.cs` and `FPSKitBatch.cs`;
- `G2Benchmark.cs`;
- `Tools/g2-bench.sh`, `Tools/g2-bench-smoke.sh` and `Tools/g2-bench-analyse.py`;
- `Tools/worldmap/wm_g2_preview.py`;
- the `wm_export.py` G2 export and `WorldPlan/export/g2_terrain.json`;
- `.gitignore` (the git-ignored `WorldG2/` output);
- this report, the two proposals, STATUS and DECISIONS.

Sections 11, 13 and 14 (limitations, FP1 estimate, G3 sequence) are below.


## How the terrain is made [done]

Only the approved M4 data is used (`m4-approved` = 7cc1c6cf); nothing in the layout, ids, roads or slots changes.

- **Export** (`Tools/worldmap/wm_export.py` -> `WorldPlan/export/g2_terrain.json`, 661 KB, version 1): M4's final 32 m
  ground (window x -6016..-3072, z 256..5408, already pad-flattened, river-carved, road-graded and slope-capped by M4),
  the 128 m basin heights and water levels (horizon), the Vara's centreline with its water levels and half widths, the
  three trunk roads with their bridge spans, the six ghats (polygon, water level, datum), M4's retaining-wall cells and
  the two landmarks. The older exports stayed byte-identical.
- **Refinement to 8 m** (`WorldGenTerrain.Source`, Editor): M4's surface bilinear at 8 m, then the river at full
  resolution: the bed `L - (2 + 0.05 HW)(1 - (d/HW)^2)` inside the water, the levee `L + 2 - 0.3 max(0, d - HW - 30)`
  outside it (M4's own formulas and freeboard), then each ghat as a straight ramp from the promenade to 0.3 m above its
  water, blended over 12 m. Then M4's slope cap, applied **locally near the river**: every 8 m node is lowered (never
  raised) to `min(raw(q) + tan26/sqrt2 x distance)` over the nodes within 32 m, fading out from HW+48 to HW+72 m. Away
  from the river the surface is exactly M4's. The ground anywhere is the bilinear surface of the 8 m nodes, so meshes,
  Unity Terrain, sight lines and the Python previews all read one surface.
- **Stages** (G1 framework, unchanged architecture): `height` v2 (17 x 17 floats per 128 m cell), `surface` v2 (8 m
  mesh, shared edge samples, so cell seams are exact; ghat stone and below-water mud colours), `water` v1 (new: quads
  at the river's level wherever a corner is within HW + 6 m), `massing` (unchanged). Every stage hashes its inputs:
  parameters, the M4 samples in the cell's box plus 40 m (cap reach + one lattice step), river segments within reach,
  ghats touching the box. So an edit regenerates only the cells it reaches.
- **The two approaches** (`FPSKitWorldGenG2.cs`, output in the git-ignored `Assets/FPSKit_Generated/WorldG2/`):
  - **A, Unity Terrain:** one `TerrainData` per 256 m tile, 33 x 33 heights (8 m), a shared base 100 m and range 64 m
    (equal quantisation across seams), one colour layer per tile (32 x 32 texels of the surface colours), detail,
    alphamap and basemap at minimum, `TerrainCollider`, auto-connected neighbours, URP Terrain Lit.
  - **B, mesh chunks:** one merged mesh per tile from the cells' surface outputs (vertex colours), a 7 m skirt on the
    outer edges of the 3 x 3 (hides the step to the horizon), `MeshCollider` (baked), one vertex-colour material.
  - **Shared:** water and massing meshes per tile; a **horizon** mesh of the whole 25 km basin at 128 m with a hole over
    the 3 x 3 tiles. Every tile root sits on its 256 m corner and its meshes are tile-local (floating-origin safe).
- **Scenes:** `WorldG2_A_UnityTerrain.unity`, `WorldG2_B_MeshChunks.unity` (both git-ignored, regenerated by
  `FPSKitBatch.VerifyWorldGenG2`). Neither is wired into the game.

## Provisional decisions (not approved)

1. **[provisional] Ghat detail belongs to the ghat model, not the terrain.** The 8 m terrain gives each ghat a
   continuous walk from the promenade to the water (no metre over 26 degrees, bottom within 0.6 m of the water). The exact steps
   (flush with the promenade, last step 0.3 m above the water) are the ghat design's, placed on its slot in G3b.
   Measured: bottoms 0.08-0.37 m from "water + 0.3" and ramp tops 0.7-1.0 m under the promenade at 8 m.
2. **[provisional] Bridge spans apply to every road that joins them** (st.station runs onto road.k.station's bridge for
   its last 65 m; under the deck the ground is the bank, not the road).
3. **[provisional] The local slope cap** is added only near the river, where M4's 32 m cap could not see the 8 m bed and
   levee. It changes 42 nodes by more than 1 cm, by at most 1.75 m, and never raises the ground.
4. **[provisional] Option B (mesh chunks) is used provisionally**: see the recommendation. The code keeps both behind
   one per-tile builder, so either can be dropped later without touching the stages.

## Limitations

- **[not tested] Graphics:** no frame was rendered (no GPU on the Studio). Draw calls, GPU time, LOD behaviour, shading,
  visual seams and popping are unmeasured. The player benchmark is prepared but waits for his approval.
- **[not tested] Streaming:** both scenes load whole; per-tile load/unload at run time is G4 (Addressables).
- Option A's triangle count is its full-resolution maximum; at run time Terrain LOD (pixel error) draws fewer. Option
  B has no LOD yet (one mesh per tile: per-tile LOD meshes would come in G4).
- Colours are flat placeholders (sand, stone, mud, water). Materials, normal maps and vegetation are G4.
- Load/unload times are editor additive-scene times: indicative of relative cost, not player numbers.
- The visibility check is terrain only (as M4's V27). Buildings (G3) can block lines; it must be re-run after G3.
- Water is a flat plane per river segment at its level; no flow, waves or shoreline foam.

## Outstanding graphics and hardware tests (prepared, not run)

| Test | Where | Ready | Needs |
|---|---|---|---|
| A vs B frame times (mean/median/P95/P99/longest, spikes) on the route, 60 fps cap | laptop, Linux player | `Tools/g2-bench.sh`, `G2Benchmark.cs`, `FPSKitBatch.BuildG2Bench`; Studio smoke | **his approval for each laptop run** |
| Draw calls, batches, SetPass, GPU memory per approach | laptop (Frame Debugger / profiler stats in the player) | to add to the benchmark JSON (`UnityStats` is editor-only; use `ProfilerRecorder` "Draw Calls Count") | approval |
| Visual seams, horizon join, terrain LOD popping (A) | laptop, rendered captures | route + capture script | approval |
| Android (4 GB phone) A vs B | phone | an Android build of the bench scene | his phone time |
| Thermal behaviour at the 60 fps cap | laptop | the runner reports freezes separately | approval |

## G3 sequence (after his approval of G2 and Save v2)

1. **G3a streets** (2 sessions [estimate]): road beds, sidewalks and crossings from M4's polygons on the G2 surface;
   bridge decks for road.k.station; checks: grades, cross-fall, continuity across tiles.
2. **Save v2 approval** (`Docs/proposals/SAVE_V2_PROPOSAL.md`) before G3b.
3. **G3b placements** (2-3 sessions): approved designs into their slots (WORLD-001/002), placeholders in reserved
   slots (WORLD-004), plinths where a footprint has a range above 0.3 m (3 slots measured), the ghat models on their
   slots; visibility re-check with buildings.
4. **G4 first-playable part** (2-3 sessions): collision, per-tile navmesh with seams, basic vegetation; streaming.
5. **FP1:** his play-test (walk from the family home to the stepwell, bazaar and station).

## FP1 estimate [estimate]

G1 took about 5-6 sessions as planned. G2 took 1 long session. Remaining: G3a 2, G3b 2-3, G4 part 2-3, so **6-8
sessions to FP1**, plus his reviews and the graphics benchmark when he approves it. The largest unknowns now: the
navmesh seams (G4) and the graphics result if it reverses the provisional A/B choice (a change of one builder, about
1 session).
