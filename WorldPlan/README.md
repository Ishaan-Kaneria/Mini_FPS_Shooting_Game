# WorldPlan: the M4 world map plan

The Vara Basin plan (25 x 25 km, year ~2300) as data: the world, Kesar's master plan and the first playable
neighbourhood, with slots and stable ids. Everything drawn or measured is generated from these files; nothing is drawn
by hand. The plan and its open questions are in `Docs/WORLD_M4_PLAN.md`; the grid in `Docs/WORLD_ARCHITECTURE.md`.

## Run

```
Tools/worldmap/run.sh            # build, validate, draw maps A-D and the page E (about 6 min)
Tools/worldmap/run.sh --check    # build and validate only (about 2.5 min)
Tools/worldmap/run.sh --isolation  # determinism + local-edit test on copies of the layers (Build/WorldPlan/ISOLATION.md)
Tools/worldmap/.venv/bin/python Tools/worldmap/wm_compare.py <before dir>   # before/after images in Build/WorldPlan/compare/
```

The first run makes `Tools/worldmap/.venv` (Python 3, numpy and Pillow from `Tools/worldmap/requirements.txt`). Unity is
not involved. The run is deterministic (seed in `config.json`): the same layers give the same maps, report and ids.

Outputs (git-ignored, regenerable) in `Build/WorldPlan/`:

| File | What |
|---|---|
| `A_world_map.png` | A: world map (countries, cities, villages, rivers, lakes, roads, rail, borders, crossings, landmarks, relief) |
| `B_kesar_plan.png` | B: Kesar master plan (ring road, districts, Vara bridges, transit, expansion reserves) |
| `C_neighbourhood_plan.png` | C: first playable neighbourhood, every slot with its stable id, checked walking routes |
| `D1/D2/D3_*_satellite.png` | D: satellite-style previews of the world, Kesar and the neighbourhood |
| `map.html` | E: interactive browser map (zoom, pan, measure, layers, pick any feature for its id and data, find) |
| `VALIDATION.md` | every check with its measurement and limit, plus the performance model |
| `ISOLATION.md` | written by `--isolation`: reproducibility and local edits, element by element |
| `compare/` | written by `wm_compare.py`: before/after maps and close-ups |
| `derived/world_resolved.json` | the one resolved data file every map reads (all scales share its coordinates) |

## Layers (tracked; edit these, never the outputs)

| File | Holds |
|---|---|
| `layers/config.json` | grid (128 m cells, 256 m tiles, 1,024 m regions), seed, terrain and road-class limits, check limits, the vision's land and water ranges, `urban`: outlines, district edges, skyline landmarks, countryside reservations |
| `layers/world.json` | countries, borders, sea, rivers, lakes, dams, relief, zones, settlements, landmarks, bridges, crossings, roads, rail |
| `layers/kesar.json` | Kesar: ring road, districts, Vara bridges, roads, transit, reserves |
| `layers/neighbourhood.json` | the 768 m neighbourhood: streets, fixed slots, frontages, block interiors, ghats, open spaces, checked routes |
| `layers/designs.json` | design types and contracts (approved Kesar designs) and placeholder kinds (WORLD-004) |
| `layers/perf.json` | the Low-phone frame model: measured design sources, per-type LOD and stand-in targets, density options |
| `layers/ids.json` | the stable id registry (WORLD-006), written by the build |

Game rules are not here: they live in `Docs/rules/catalog/` and are read from there (the placeholder sign text comes from
WORLD-004's `placeholder_text`).

## Stable ids (WORLD-006)

Every feature has a key (`slot.k.family-home`, `road.nh1`, ...). The build gives each new key the next id of its kind
(`SLT-000003`, `RD-000012`, ...) and records it in `layers/ids.json`. A key keeps its id on every rerun. A key that
disappears is **retired** with its id, and a retired id is never issued again (check V21).

Frontage lots are keyed by frontage and position, so a lot keeps its id while its frontage is unchanged. Block-interior
plots, chowks and pol gates are keyed by their rounded position; countryside reservations by road and chainage (or by
their 256 m patch); skyline landmarks by name. Each element's variation is seeded by its own key (`key_seed`), so an
edit changes only what it touches (`--isolation` proves it). A retired key that comes back gets a new id; the old
record stays as `key#retired-<id>`. Quotas are local too: a block-interior plot becomes a house when its own score
passes `interiors.house_score_min` (calibrated so the approved layers give exactly 309), never by a global ranking.

**Frozen: the approved M4 baseline** (Ishaan, 2026-12-13; git tag `m4-approved` on commit 7cc1c6cf).
- `baseline/m4-approved.json` records:
  - every frozen key and id: 1,454 active, 650 retired;
  - the registry's SHA-256;
  - the layer hashes and seed 230012;
  - the validation results;
  - a geometry hash per element (1,269).
- `ids.json` is never deleted or edited by hand. Layer changes may only add ids. A frozen id may retire only with his
  approval, listed in `baseline/approved_retirements.json` (empty).
- **Enforced:**
  - the build refuses to write a registry that loses or changes a frozen id;
  - check V30 fails on any such problem;
  - the G1 importer refuses a map missing a frozen id.
- **Commands:**
  - `run.sh --baseline` rebuilds and compares with the baseline. At the freeze the result was identical.
  - `run.sh --tests` runs the registry tests.
- **For G1** (`wm_export.py`): `export/m4_map.json` (the map Unity generates from), `baseline/m4-frozen-ids.json` and
  `fixtures/g1_vectors.json` (seed and grid vectors that C# must reproduce).

Saves and placements refer to these ids.
