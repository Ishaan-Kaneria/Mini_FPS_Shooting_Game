# G1 report (2026-12-13)

Covers G1.0 to G1.4, built and checked on 2026-12-13. Everything here was measured on the free Lightning Studio
(4 vCPU, CPU only) unless it is marked as an estimate or not tested.

- Job `20261213-085409-check`: compile check and G1.1.
- Job `20261213-090147-check`: framework tests, the real kill, and the tile build.

Raw reports: `Build/WorldGen/g1-*.json` on the Studio, and the fetched logs in `Build/Cloud/<job>/logs/`.

**Status:** G1.0 to G1.4 are built and verified. G1 is **awaiting the scheduled walkthrough**: the G1.4 laptop walk runs
when Ishaan chooses. G2 has not been started.

## Frozen baseline (G1.0)

- **Tag and approval:** tag `m4-approved` on commit 7cc1c6cf, approved by Ishaan on 2026-12-13.
- **Ids:** 1,454 ids frozen and 650 retired.
- **Seed and checksum:** seed 230012; registry SHA-256 `ac4d2b8be6ca754e99e9d2f9e816b4b6b48fbb9b95873f8b236f8e1c0af15a6a`.
- **Reproducibility:** a full rebuild compared with the baseline was identical. That covers 1,269 element geometry
  hashes and the registry, byte for byte.
- **Validation:** 29 pass and 1 warn. V30, the new frozen-id check, passes. The warning is V25, the Low-phone estimate.
- **Python registry tests:** 10 of 10 pass.
- **Guards:** the build refuses to write a registry that loses or changes a frozen id. Unity refuses to generate from
  a map that is missing a frozen id.

## Tests (all measured, all PASS)

| # | His requirement | Result |
|---|---|---|
| 1 | Identical inputs give identical results | Output hash `d8e7a5da5585` is the same for 1, 2 and 4 workers and on a rerun. A rerun regenerates 0 of 192 cell stages. |
| 2 | Regeneration keeps placement ids | All 1,042 slot ids of the area appear in the generated data under their own ids. |
| 3 | Editing one building leaves the others alone | SLT-000059 got one more storey: only `massing/C_065_108` was regenerated and changed. |
| 4 | Editing one district leaves the others alone | DIS-000010 (mall) changed style: only the 2 cells it covers regenerated their ground, and no building changed. |
| 5 | Unchanged placements keep their identities | All 1,042 ids and their cells are unchanged after the edits. |
| 6 | Retired ids are never reassigned | A map reusing retired SLT-000460 is refused. A duplicate id is refused. In Python, a returning key gets a new id. |
| 7 | Saved state on an occupied slot survives | 4 saved entries resolve after regeneration: the family home, Patel Kirana, the station and house SLT-000732. A regeneration that would delete occupied SLT-000732 is refused, and the published region is left untouched. |
| 8 | A missing frozen id fails validation | Removing the Old Stepwell (SLT-000004) refuses the map, and nothing is generated. Renumbering the family home is also refused. |
| 9 | An interrupted run recovers without corrupting the baseline | See the recovery list below. |
| 10 | A local edit does not trigger a full rebuild | 1 of 192 cell stages for a building edit; 2 of 192 for a district edit. |

**Recovery cases for test 9:**
- **Crash between an output and its checkpoint:** the run resumes (69 skipped, 123 generated) and ends identical to a
  clean run.
- **Damaged manifest:** it is kept as `.bad`, and the run recovers to the same output.
- **Damaged cell file:** it is found by its hash, and only that cell is regenerated.
- **Crash in the middle of a publish:** the previous region is restored intact, and the next run publishes.
- **A real SIGKILL of the Unity process after 70 outputs:** a second process resumes, and its output is identical to a
  clean run.

**G1.3 scheduler controls:**
- **Retry:** 2 injected failures were retried, and the result was unchanged.
- **Cancel:** the run stopped after 50 cell stages; the next run skipped those 50 and finished identically.
- **Pause:** a `PAUSE` file held the workers for 1.5 s.

## Timings, memory, CPU (measured)

| Run | Wall time | Notes |
|---|---|---|
| Neighbourhood area, 8 x 8 cells, 192 cell stages, 1 / 2 / 4 workers | 1.32 / 1.40 / 1.55 s | Managed heap 37-41 MB; the Unity process 1.24 GB |
| Rerun with nothing changed | 0.8 s | 0 regenerated |
| Kesar area, 32 x 32 cells (4.1 km), 3,072 cell stages, 1 / 4 workers | 22.7 / 23.3 s | About 7 ms per cell stage |
| Tiles: 25 tiles of 256 m, 26,780 vertices, 14,638 triangles, 1.7 MB of meshes | Merge 8.3 s; a second pass with nothing changed takes 1.1 s | 0 regenerated, 0 rebuilt |
| Studio CPU during the job | 26% average, 39% peak of 4 vCPU | Peak memory 4.6 GB |
| Studio time for the 2 jobs | 5.4 + 7.1 min | |

**More workers do not help yet (measured).** The work is 1-2% of the wall time; the rest is checkpointing. After every
cell, one thread writes the output and rewrites the region manifest, flushing both to disk. That is deliberate (a kill
loses at most one cell), and it is cheap at this size.

**Estimate:** when G2-G3 stages do real work per cell (terrain, buildings), the work share grows and the threads start
to pay. If checkpointing then dominates, the fix is to batch manifest writes (every N cells or every second).

## Limits and untested assumptions

- **The stages are deliberately trivial.** G1 tests the framework, not content. The ground is flat at 140 m, the
  colours are by district, and buildings are blocks of storeys x 3.2 m with WORLD-004 placeholders. G2-G4 replace them.
- **Save v2 dependency:**
  - The real save (WorldSave v1) has no state per placement, so test 7 uses a test-only store keyed by stable id, as
    Save v2 "entities" proposes. The real version needs Save v2, which is his decision; the save format was not touched.
  - The rule for what happens to an occupied slot that a plan change would remove is not written. For now the framework
    refuses the change.
- **Not measured:**
  - Frame time on the tiles: the G1.4 walk is his to schedule.
  - Tile streaming, navigation between tiles, Android, and memory on a phone.
- **Laptop:** the tiles scene exists only on the Studio. Before the walk, `BuildWorldTiles` runs once on the laptop
  (about 15 s of generation and merge, plus editor start-up).
- **The walk is camera-only.** It has no player, enemies or population, so it is not directly comparable with the
  74.6 ms whole-desert figure, which was measured with the full M1 game. The report states this.
- **Studio sync:** the first sync of this session moved some Studio-only generated KesarCrimeDataStation materials and
  a prefab into `~/FPSKitCloud/Backups/sync-*`. That is the sync's normal behaviour for files that are not on the
  laptop; they can be regenerated.

## Remaining work to FP1 (estimates, from `G1_PLAN.md`)

- **G2:** terrain at 8 m plus water for the 3 x 3 Kesar tiles. Unity Terrain vs mesh chunks, and the horizon mesh.
  3-4 sessions.
- **G3a:** neighbourhood streets. 2 sessions.
- **G3b:** approved designs placed into their slots, with placeholders elsewhere. 2-3 sessions.
- **G4 (first-playable part):** collision, navmesh per tile with seams, basic vegetation. 2-3 sessions.
- **Then FP1:** his play-test of the walk from the family home to the stepwell, bazaar and station.

## Proposed G2 plan (needs his approval)

1. Add a `terrain` stage on the existing framework: 8 m height samples from the M4 height layer for the 3 x 3 Kesar
   tiles, with shared edges between cells so the seams match.
2. Replace the flat `height` stage with it. `surface` and `massing` then follow automatically through the dependency
   hashes.
3. Add a water stage for the planes and banks.
4. Measure Unity Terrain against mesh chunks on the Studio (build time, memory). The visual comparison runs on the
   laptop at a time he picks.
5. Add a horizon mesh for the far basin.
6. Checks: seams are watertight, slopes stay under 26 degrees on roads, and the M4 road grades still hold.
