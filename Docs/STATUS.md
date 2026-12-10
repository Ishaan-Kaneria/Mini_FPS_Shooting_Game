# Development status

Updated 2026-12-10. Keep under about 60 lines; history goes in git and `DECISIONS.md`.

## Current milestone

**M1.25 asset optimisation**: audit done (`ASSET_OPTIMIZATION.md` "Findings"); the pilot plan awaits his go-ahead.
**M1.5 network foundation: built, verified on a clean loopback, one known issue under packet loss** (d2d80bed); see
`MULTIPLAYER.md` "Results". G1 after M1.25's policies.
**First playable Android build: built and verified, not yet on a phone** (5c02b1ee): Menu + Industrial Warehouse with
touch controls, 207 MB, arm64 + armv7, Android 8+, debug-signed, 16 KB aligned, `Build/Cloud/android-play-20261207/`.

## Done and verified

- Phase 2a: districts play as open world (`VerifyWorldFlow`).
- CONTINUE through a full quit (two processes, `Tools/continue-test.sh`): position, deaths, wallet persist; his save restored.
- M1.25 audit tool `FPSKitBatch.AuditAssetCost` (read-only) and first findings.
- 2026-12-07: stream scene registration (`VerifySceneRegistry`, 83fafc83); git discard guard (4a48be16); offline
  networking loopback-only and self-only, INTERNET accepted (3f5241b4); save-on-exit fix (f5a67113); Studio restart
  recovery, proven by a real restart (036b7034). Statics check passes (672008dc).
- 2026-12-08 M1.5 (d2d80bed, 9dc0e015): host-authoritative co-op (2-8, loopback only), purchase race (one owner, one
  charge, safe resends after reconnect and host restart): clean net test 57/57 in four runs. Offline single player
  re-verified (WorldFlow, CONTINUE A/B). Studio runner: shell steps, licence check for a changed machine id.
- M0: docs reorganised (CLAUDE.md 332 -> 203 lines, every rule kept, subsystem rules in `Docs/rules/`).
- M1 slicer: the 2 x 2 patch now cuts (prefab instances crossing an edge are unpacked in the copy only);
  7,274 objects moved into four tiles; terrain seams 0.000 cm on all four shared edges.

**M1 streaming walk: PASSED** (`VerifyDesertStream`, 2026-12-06; again 2026-12-07 on the Studio, plus the integrated
walk with director, autosaves and population live). All edges and corners both ways: 0 no-ground frames, 0 falls,
0.00 cm seams, no tile twice, equal collider counts, save/reload and the return after 7 origin shifts exact; tile
ask-to-active 0.86-1.51 s (CPU-only Studio, not game performance). His wallet and save restored after every run.

| Same routes (laptop, 2026-12-06) | Longest frame | Peak resident | Peak Unity alloc |
|---|---|---|---|
| Whole desert (baseline) | **74.6 ms** | 3.90 GB | 1.95 GB |
| 2 x 2 streamed patch | **948.8 ms** | 5.04 GB | 2.54 GB |

**Reading:** the mechanics work; streaming a *cut-up monolithic scene* does not pay (the base still holds most of the
town; each tile is 2,800-7,000 objects, and activating one is the 0.4-0.95 s hitch). Production tiles must be few
objects (merged meshes, instancing, time-sliced activation): `WORLD_ARCHITECTURE.md`. Android not measured yet.

## Known issues

- **M1.5 under delay + loss:** the self-drawn player is fixed (b5afa871); a Unity Transport defect strands a client
  after a lost connection accept (3 of 6 combined seeds, 2026-12-10). Workaround written, not yet run in Unity
  (`MULTIPLAYER.md` "Results"). Acceptance: 10 consecutive combined-loss runs.
- **Pre-existing, proven by a baseline without M1.5 (2026-12-10):** MeleeRules (A4 wall), Blends (6 cuts under
  0.07 s), Town ("does not hold together") fail identically with M1.5 removed. Not M1.5; not yet investigated.
- **Pending (need a graphics device, laptop):** KickView, UI Gallery (`RenderTexture.Create failed` headless).
  MeleeMotion failed once, passed once. VerifyWalkways hangs on exit after a native crash.
- **Release item (Kesar City):** the Linux player logs `Hidden/Universal Render Pipeline/Bloom` (17x) and
  `GaussianDepthOfField` (2x) "not supported or has been stripped from the build"; post-processing passes then do not
  run. Not suppressed. Suspect URP's "strip unused post-processing variants" with no built Volume using them; check the
  release build's look before shipping.
- The Studio's Unity licence is bound to its machine id; a Lightning image change needs the seat freed and the
  licence added again (`CLOUD_DEVELOPMENT.md` "Licence after a restart").

- The free Studio stops after about 4 h; jobs resume on its next start, but it must be started (page or SSH).
- The first stop lost files written shortly before it (Gradle transforms, moved aside to `Backups/`): finish
  writing before the 4 h mark. The network traffic audit (`MULTIPLAYER.md`) is not run yet: no Data Safety answers.
- The git guard also matches command text inside `git commit -m`; write such messages to a file (`-F`).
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
- Authoring cell size: 100 m (2026-12-07 brief) or 128 m (DECISIONS 2026-12-06).
- What to do with groups A-E above.

## Next step

His play-test of the phone APK; the M1.5 lossy connection issue; the M1.25 pilot on his go-ahead (one heavy Unity
job at a time).
