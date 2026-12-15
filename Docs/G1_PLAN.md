# G1 implementation plan (authorised 2026-12-13)

Status: **authorised by Ishaan on 2026-12-13, for G1.0 to G1.4 only.** Stop after G1.4; G2 needs his approval. Two
items wait on him:
- the G1.4 laptop walk, at a time he picks;
- the D-pilot phone test (later).

The goal is the first playable: the Kesar neighbourhood (3 x 3 tiles, family home, Old Stepwell, bazaar, station),
walkable in Unity and built by the pipeline from the approved map. Times below are estimates of working sessions, not
measurements. Progress is in `STATUS.md`; each stage is committed and pushed when it is verified.

## What G1 is

The generation framework from `ROADMAP.md`: it turns `WorldPlan/layers` + the resolved M4 map into Unity content, cell
by cell, reproducibly. G1 itself generates only a trivial layer; G2-G4 add terrain, roads, buildings and vegetation as
stages on top of it.

| Part | What it does | Where it runs |
|---|---|---|
| Map import | reads `Build/WorldPlan/derived/world_resolved.json` (or regenerates it with `run.sh --check`) and the frozen `ids.json` | Python, laptop or Studio |
| Cell grid and ids | 128 m cells, 256 m tiles, 1,024 m regions; every element keeps its M4 stable id (WORLD-006) | Unity editor code (`Assets/Scripts/Editor/`) |
| Derived seeds | `key_seed(key, stage)` in C#, identical to `wm_common.key_seed` (checked by a cross-language test) | both |
| Manifest | per cell: inputs (layer hashes), stage versions, output hashes; a stage reruns only when its inputs changed | JSON beside the output |
| Dependency graph | stage -> stage, cell -> neighbour cells (a road crossing a cell edge) | Unity editor code |
| Scheduler | workers, pause, resume, cancel, retry, checkpoints, heat guard (the laptop's 90 C rule) | Unity batch, Studio first |
| Validate then publish | a stage's output is checked (counts, bounds, seams) before it replaces the previous one | Unity batch |
| Per-tile merged output | exteriors merged per tile by material (`ASSET_OPTIMIZATION.md`), interiors separate | Unity batch |

## Sequence and estimates

| Step | Content | Depends on | Estimate | Runs on |
|---|---|---|---|---|
| G1.0 | Freeze: his approval, `ids.json` frozen (README "Freeze"), M4 commit tagged | his approval | 0.5 session | laptop (git only) |
| G1.1 | C# grid, id and seed library + cross-check against Python (1,000 keys, identical seeds) | G1.0 | 1 session | laptop quick-compile, Studio `CompileCheck` |
| G1.2 | Manifest + dependency graph + scheduler skeleton (1 worker), trivial layer: one marker per cell over 8 x 8 cells | G1.1 | 2 sessions | Studio |
| G1.3 | Workers (1/2/4), kill and resume, checkpoints, retry; hashes equal across worker counts | G1.2 | 1-2 sessions | Studio (4 vCPU) |
| G1.4 | Per-tile merge + publish; the M1 walk over light generated tiles vs the 74.6 ms whole-desert frame | G1.3 | 1 session + one laptop walk | Studio build, laptop walk (his timing) |
| G2 | Terrain at 8 m + water planes for the 3 x 3 Kesar tiles; Unity Terrain vs mesh chunks measured; horizon mesh | G1 | 3-4 sessions | Studio generation, laptop graphics |
| G3a | Roads and streets of the neighbourhood (beds, sidewalks, crossings) from the M4 geometry | G2 | 2 sessions | Studio |
| G3b | Slots -> placements: approved designs copied into their slots (WORLD-001/002), placeholders with "coming soon" in reserved slots (WORLD-004) | G3a | 2-3 sessions | Studio |
| G4 (first-playable part) | collision, navmesh per tile with seams, basic vegetation from seeds; probes later | G3b | 2-3 sessions | Studio |
| **FP1** | **First playable on PC**: walk from the family home to the stepwell, bazaar and station in the generated neighbourhood | G4 part | - | his play-test |
| D pilot | Shop-house (D) optimisation pilot: LOD chain, Low version, stand-in; measured at distances, popping, triangles, memory, frame time | can start at G3b | 2 sessions | Blender laptop, Unity Studio, phone (his) |
| **Stop** | **No optimisation of the other seven types until the D has run on a phone and he approves** (his rule 2026-12-13; since 2026-12-14 that run is FP1's first APK) | D pilot | - | - |
| FP2 (**merged into FP1** 2026-12-14, `FP1_PLAN.md`) | First playable on Android (Low tier) after the pilot is approved and the other types follow | his D approval | - | his phone |

Rough total to FP1: **14-19 sessions** (G1 about 5-6, G2-G4 first-playable parts 9-13). This is an estimate. The
largest unknowns are the Terrain vs mesh decision (G2) and navmesh seams (G4).

## As built (G1.1-G1.4, 2026-12-13)

| Part | Where |
|---|---|
| Map export (Python -> Unity) | `Tools/worldmap/wm_export.py` writes `WorldPlan/export/m4_map.json` (slots, districts, streets, points, with ids and grid names), `WorldPlan/baseline/m4-frozen-ids.json` and `WorldPlan/fixtures/g1_vectors.json` (3,162 seed and 510 grid vectors) |
| Grid, seeds | `Runtime/WorldGrid.cs`, `Runtime/WorldKeySeed.cs` (pure C#, thread-safe) |
| Import + validation | `Editor/FPSKitWorldGenMap.cs`: refuses a map with a missing or moved frozen id, a reused retired id, a duplicate id, or grid names that differ from `WorldGrid` |
| Framework | `Editor/FPSKitWorldGen.cs`: stages `height -> surface`, `height -> massing`; manifest per 1,024 m region (the checkpoint, written atomically after each cell); input hash = stage version + map inputs of the cell + upstream output hashes; workers on threads, main thread writes; retry (3 attempts), cancel, pause (`PAUSE` file), heat hook; validate then publish per region (`.new` -> swap, `.bak` recovered after a crash); refuses to publish a region that would drop an occupied id |
| Tiles | `Editor/FPSKitWorldGenTiles.cs`: per-tile merged mesh (one material) into the git-ignored `Assets/FPSKit_Generated/WorldG1/`, rebuilt only when its cells' published outputs change |
| Checks | `FPSKitBatch.VerifyWorldGenSeeds` (G1.1), `VerifyWorldGen` (tests 1-10 and timings, on copies under `Temp/WorldGenTests/`), `Tools/worldgen-kill-test.sh` (a real SIGKILL, then resume), `BuildWorldTiles` (G1.4); reports in `Build/WorldGen/g1-*.json` |
| The walk (his time only) | `UNITY_GRAPHICS=1 Tools/unity-batch.sh FPSKitBatch.MeasureWorldTiles` on the laptop, on mains, after `BuildWorldTiles` has run locally; camera-only walk, 120 s, frame-time percentiles in `Build/WorldGen/g1-walk.txt` |

**Save dependency (test 7).** WorldSave v1 has no placement state. Test 7 uses a test-only store keyed by stable id, as
Save v2 "entities" proposes, and the framework's rule that publishing never drops an occupied id. The real save needs
Save v2, which is not built and needs his decision; nothing in G1 changes the save format.

## Lightning AI Studio (free tier, 4 vCPU, CPU only)

Suitable for:
- compiles, imports and `Verify*` checks;
- generation stages: terrain, roads, placements, merge, navmesh bake, Addressables;
- the 1/2/4-worker hash test: 4 vCPU is exactly the test's top worker count;
- Linux builds.

Every step runs through `Tools/Cloud/`, with jobs waited on in the background (`CLOUD_DEVELOPMENT.md`).

Not suitable for:
- anything with graphics: captures, screenshots, light bakes, frame timings, FPS;
- device benchmarks.

Those stay on the laptop or his phone, at times he picks (`feedback-ask-before-local-runs`).

Limits to plan around:
- a cold Studio rebuild costs about 55 minutes (14.8 min of import plus 40 min of shaders). Keep its Library warm and
  never sync Library.
- Four workers on 4 vCPU leave nothing for Unity's main thread, so production runs use 3 workers.
- The free tier's session hours are limited, so batch each G-step's runs into one session.

Each G1 step's Studio work is about 1-2 jobs of 10-30 minutes (estimate). The free tier is enough for G1-G4 at
neighbourhood scale; the whole-world generation (9,604 tiles, after G5) is where a paid machine may be needed. That
is decided after G5's measured per-tile time.

## Laptop workload

- Light: editing, the Python world-map tools (`run.sh`, about 6 min on CPU), Blender for the D pilot, and quick-compile.
- Heavy runs only on his say-so, one at a time, on mains: the G1.4 walk, the G2 terrain comparison in the editor, and
  graphics captures.
- The heat rules stand: 90 C start guard, `systemd-inhibit` for long jobs, and commit each step.

## Checks that gate each step

- **G1.3:** output hashes are equal for 1, 2 and 4 workers; killing mid-run and resuming gives the same hashes.
- **G1.4:** frame time on the generated light tiles is under the 74.6 ms whole-desert baseline, on the same walk.
- **G2:** no gaps when driving 3 km at 40 m/s; seams under 1 cm; slopes within the 26 deg cap. These are the M4 checks
  rerun on the 8 m terrain.
- **G3:**
  - slot ids are stable across reruns;
  - regenerating one building leaves the rest untouched, which is the Unity form of `run.sh --isolation`;
  - entrances are reachable.
- **G4:** navmesh joins across tiles, and the reach check passes.

## Deferred (his list, 2026-12-13)

These are not part of G1 to FP1:
- full city construction beyond the neighbourhood;
- NPC AI, households, justice and traffic;
- full building optimisation beyond the D pilot;
- mobile testing until the pilot.

## Recorded for later stages (his list, 2026-12-13)

- **G3:**
  - recheck skyline landmark visibility once real buildings stand (M4 measured terrain only);
  - the D Shop-House is the first building-optimisation pilot. Then **stop** until his phone test and approval.
- **G4:** validate navigation between neighbouring tiles (navmesh seams) and measure Addressables packaging (the
  1,024 m storage region).
- **G5 / M8:**
  - test building optimisation on physical hardware;
  - check performance with realistic NPC populations;
  - measure memory, rendering and streaming.
- **Outside G1:**
  - final terrain, full road and building generation, full city construction;
  - advanced NPC intelligence, households, criminal justice, traffic;
  - multiplayer expansion;
  - full building optimisation;
  - mobile device testing.

