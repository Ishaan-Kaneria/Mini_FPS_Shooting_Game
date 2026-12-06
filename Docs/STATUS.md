# Development status

Updated 2026-12-06. Keep under about 60 lines; history goes in git and `DECISIONS.md`.

## Current milestone

**M1.25 asset optimisation**: audit done (`ASSET_OPTIMIZATION.md` "Findings"); the pilot plan awaits his go-ahead.
**M1.5 network foundation** approved (2026-12-06), next to build. G1 after M1.25's policies.

## Done and verified

- Phase 2a: districts play as open world (`VerifyWorldFlow`).
- CONTINUE through a full quit (two processes, `Tools/continue-test.sh`): position, deaths, wallet persist; his save restored.
- M1.25 audit tool `FPSKitBatch.AuditAssetCost` (read-only) and first findings.
- M0: docs reorganised (CLAUDE.md 332 -> 203 lines, every rule kept, subsystem rules in `Docs/rules/`).
- M1 slicer: the 2 x 2 patch now cuts (prefab instances crossing an edge are unpacked in the copy only);
  7,274 objects moved into four tiles; terrain seams 0.000 cm on all four shared edges.

**M1 streaming walk: PASSED** (`VerifyDesertStream`, editor play mode, 2026-12-06). All four shared edges and both
corners crossed both ways at 8 m/s: no ground missing, no falls, 0.00 cm seams, no tile loaded twice, every tile came
back with the same collider count, no enemy in a tile, pickups/money/kills unchanged. Save + reload: back within 0.00 m
(ground ready in about 10 s). Return trip after 7 origin shifts: T00 reloaded 0.0 cm from its true place, save + reload
exact. His wallet (4764) and save restored after every run.

| Same routes | Longest frame | Peak resident (walk) | Peak Unity alloc | Wall time |
|---|---|---|---|---|
| Whole desert (baseline, on mains) | **74.6 ms** | 3.90 GB | 1.95 GB | 8.5 min |
| 2 x 2 streamed patch (mostly on battery) | **948.8 ms** | 5.04 GB | 2.54 GB | 24.4 min |

**Reading:** the streaming *mechanics* work; streaming a *cut-up monolithic scene* does not pay. The base scene still
holds most of the town (4,405 nodes pinned by type, 2,838 by cross-scene references, roads spanning tiles) and grew
to 158 MB because crossing prefabs were unpacked; each tile is a 27-34 MB scene of 2,800-7,000 objects, and activating
one on the main thread is the 0.4-0.95 s hitch. Production tiles must be few objects (meshes merged per tile,
instanced props, time-sliced activation): the per-tile content design in `WORLD_ARCHITECTURE.md`. Editor numbers, not
a player build; Android not measured yet.

## Known issues

- `VerifyStatics` fails on old SpikeMarkers + UIFocusRing.Corners (pre-existing).
- TMP logs "spriteSheet of TMP_SpriteAsset doesn't exist" in batch runs (the glyph atlas is among the pre-existing changes).
- The patch base scene is 158 MB (unpacked prefabs); a test bed only, git-ignored.
- `BuildingApproval/` (1.4 GB) and `Assets/Art/DesertMixedUse` (320 MB) are untracked and not git-ignored.

## Pre-existing uncommitted changes (144, not mine, left untouched)

| Group | Dates | What |
|---|---|---|
| A. Gore and body damage | Nov 30 - Dec 1 | BloodFX, BloodLibrary, EnemyGore/Body/AI/Brain/Motor/Archetype, Health, RagdollController, new BodyDeformation, FaceDamage/Gore builders, Stage3/BloodSplash/Grunt tests, Human_Body_Damage.fbx, Resources/BodyDamage, Gore assets, BloodLiquid, Art/Blood, soldier rig materials, body_damage_keys.py, a splash-atlas prompt |
| B. Desert town | Nov 26 - Dec 2 | the school (FPSKitTownSchool, make_school.py, .blend, School materials), roads/ground/plan/seal/test edits, asphalt textures, civilians, parked cars, props, TownTerrain, the desert scenes (dated Dec 2) |
| C. Desert building replacement (Blender) | Dec 2 | FPSKitBuildingExport/Probe, FPSKitDesertBuildingReplacement, 13 Tools/blender desert scripts, blender-batch.sh, BuildingApproval/, Art/DesertMixedUse |
| D. Deploy | - | deploy-web.yml: a Netlify credentials check before the build |
| E. Other | - | URP global settings (19 lines dropped), TMP glyph atlas, realism audit report, copilot-instructions.md (Oct 19) |

## Pending decisions (his)

- `ASSET_OPTIMIZATION.md` pilot plan; the 2.3 GB of unreferenced packs.
- `MULTIPLAYER.md` "Decisions" (co-op sleep, reconnect grace, Relay project).
- `ECONOMY.md`: currency names; old coins' conversion rate.
- His Android phone's details (model, RAM, chip).
- What to do with groups A-E above.

## Next step

M1.5 two-process prototype; the M1.25 pilot on his go-ahead (one heavy Unity job at a time).
