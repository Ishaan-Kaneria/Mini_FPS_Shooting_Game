# Development status

**M0 DONE 2026-12-23, stopped at PT-0** (`Docs/direction/m0/M0_REPORT.md`, build `Build/Kesar/Linux-m0`, start `./Play_Kesar.sh`): 37 demo
sounds in the game with sliders (his speaker was muted in Ubuntu; listening checklist in `m0/AUDIO.md`); post effects never ran in any
player (URP stripping) and the strip setting is now off project-wide; Kesar keys G/F/R only in Kesar's copy; world clock TIME-001/003/004;
save reader guard; all Studio checks pass. **No M1 gameplay until he approves PT-0.**

**ROADMAP_V2 APPROVED 2026-12-23 (his, at a6c05859): `Docs/direction/ROADMAP_V2.md` is the development direction; M0 starts now.**
Order M0-M9 with the early action checkpoints PT-1a and PT-1b; nine Kesar tiles; release window provisional. M0 ends at PT-0 for his
review; no M1 gameplay before he approves PT-0. Demo credits stay through M0 (retired only in M5, ECON-004 r3). The 31 December
delivery-only goal below is superseded (kept for history).
**Goal (his, 2026-12-22): a free PC delivery demo on itch.io by 31 December** (PROTOTYPE-006, ECON-004, LIFE-008 approved). Order: FP1.5 save
(now, includes Kesar's own credits and job progress), then 3 essential jobs (stop for his play-test), menus and sounds, fixes and a Windows build,
release candidate (stop for his play-test), he publishes. No combat, vehicles, police, Android or new tiles. The release roadmap is replaced by this.
**FP1.5 done 2026-12-22** (`FP15_REPORT.md`, build `Build/Kesar/Linux-fp15`): every limit passes; full checks pass except the known KC-15. He plays it while jobs start.
**Direction change 2026-12-23 (his, after playing the jobs build):** the 31 December deadline is removed; Kesar becomes an open-world action and life-sim demo. The audit is done; the roadmap waits for his approval (`Docs/direction/ROADMAP_V2.md`, built on the five audits in `Docs/direction/audit/` and `RULE_CONFLICTS.md`). Nothing new is built until he approves it.
**Demo jobs done 2026-12-23, played by him** (`JOBS_REPORT.md`, build `Build/Kesar/Linux-jobs`): the 3 essential jobs through one interaction resolver (E), credits in the job section, 150 exactly; all job, quit, kill and FP1.5 checks pass; full checks pass except the known KC-15. HUD never seen on a screen yet. Next: RC1 (menus, sounds, branding, release settings, KC-15 attempt, traffic, Windows) by 27 Dec evening.
**FP1.4 and FP1.4b stage 1 accepted 2026-12-21 as the current prototype, with known problems** (`FP14B_STAGE1_REPORT.md`, build
`Build/Kesar/Linux-fp14b1`). Must fix before a public release: the narrow-lane block (KC-15). Known: Kesar walk stops (KW-03), processor time with 24
people, High's worst-case triangles, empty side streets on Low. Deferred: stage 2 and all animation polish. All in `RELEASE_CHECKLIST.md`.
The speed proposal (`FP14_STEP3_REPORT.md` section 9) is approved and in use.

**Kesar v2 (2026-12-18): roofs open, geometry pass, new streets.** All 186 shut stairs reach their roofs again (KW-11: 227 of 227 climbs);
decals and stains no longer lie in or past their walls (6,334 and 1,178 to 0); one opaque street surface per tile with its paint, drains, damp,
repairs and kerb stone drawn in it (KR-01..07). Checks: walk, data, world flow, replay, geometry gate pass. Tool: `Tools/geometry/check_buildings.py`.
**Waiting for him:** triangles rose 9-16 % in town views (bazaar Medium 651k of 600k, High 1,615k of 1.5M): his choice how to bring it back.
**He accepted v2 on 2026-12-18 and closed road polish** (some textures mismatch in places; left as they are, with no puddles and 39 % damp gutters). Next: core gameplay.
Proposed, not started: clearing out the old arena game and unused packs; expansion to 12 tiles (`KESAR_EXPANSION.md`).

Updated 2026-12-15 (FP1.0 and FP1.1 done, stopped at Stop A). Keep under about 60 lines; history goes in git and `DECISIONS.md`.

## Current milestone

**M4 approved and frozen** 2026-12-13 (tag `m4-approved` = 7cc1c6cf; `WorldPlan/baseline/`; 1,454 ids frozen).
**G1 generation framework (authorised 2026-12-13, G1.0-G1.4, stop after G1.4)** (`G1_PLAN.md`):
- G1.0 to G1.4 done and verified on the Studio (`G1_REPORT.md`): seeds match Python, tests 1-10 pass, a real kill
  recovers, 25 tiles built.
- **G1 closed 2026-12-13 as functionally complete** (his option 2). The G1.4 walk was CPU-only: 0 frames rendered and 3
  heat-guard freezes (`G1_REPORT.md`). Graphical and streaming performance are **unverified**, carried to the G2 player
  benchmark and G4. No laptop Unity, Blender or benchmark runs without his approval.
- **G2 done and verified on the Studio 2026-12-13; stopped before G3** (`G2_REPORT.md`): 8 m terrain, river, banks,
  ghats, water, horizon for the 3 x 3 tiles; 26/26 checks (seams 0 mm, max slope 22.9 deg, ids stable, incremental,
  crash recovery, floating origin, Qila/Spire 100%). A vs B measured on CPU; **B (mesh chunks) provisional**, his choice
  after the graphical test. Previews: `Build/WorldGen/g2/index.html`. Regenerate: `FPSKitBatch.VerifyWorldGenG2` (Studio).
- G2's CPU side approved 2026-12-13; B (mesh chunks) still provisional until the graphical/Android test.
- **G3a done and verified on the Studio 2026-12-13; stopped before G3b** (`G3A_REPORT.md`, job 20261213-145711-check):
  streets, footways, crossings, bridge, lane + walking graphs on the 3 x 3 tiles; 35/35 checks, 4 graphics checks
  pending; G1/G2 regressions pass. Previews `Build/WorldGen/g3a/index.html`. Rerun: `FPSKitBatch.VerifyWorldGenG2` then
  `VerifyWorldGenG3a` in one Studio job.
- Studio sync protection live (2d85daa8): protected generated folders, deletion/meta/GUID guard; off with
  `Tools/Cloud/sync-rollback.sh` (`CLOUD_DEVELOPMENT.md` "Sync protection").
- **G3a approved 2026-12-13** (b882cb52). Follow-ups cfb4c8d1: WORLD-008 driving side read from rule data
  (`Tools/rules-params.py` -> `Assets/Resources/RuleParameters.json` -> `RuleParams`); entrance walks paved, other
  open-ground walks unpaved; mesh memory computed from the layout. Studio: G3a 36/36, G1, G2 pass.
- **Save v2 built and verified 2026-12-13** (42f2b1f9, job 20261213-155601-check: `VerifySaveV2` 17/17 on isolated data,
  `VerifyWorldFlow` pass). v1 stays the reader and is written as before; v2 is a verified mirror at every safe point.
  Switching the reader to v2 needs his approval. Rollback: `Tools/save-v2-rollback.sh`.
- **Laptop benchmark 2026-12-14: FAILED at A's start, stopped per his rule, no rerun** (`Build/G2Bench/20261214-111613-AB`).
  Preflight OK (mains, 53 C); the player started, but the heat guard did not find it by process name (the Unity player
  renames its process). B not run, no frame data.
- **Guard check 2026-12-14 (his approval): FAILED, stopped, no further laptop runs** (`Build/G2Bench/20261214-111957-GUARDTEST`).
  The fix worked (the guard watched the launched pid, confirmed as the player; the player was paused, resumed and
  finished, exit 0), but the check misread the process state (the player's name "... Main" has a space), so pause and
  resume were not confirmed. State reading fixed in code and tested on a stand-in named "Unity Main" (S, T, S).
- **Laptop benchmark 2026-12-14, third attempt** (`Build/G2Bench/20261214-112519-AB`, guard check passed first): both halves
  ran to the end at 60.0 fps, frame times identical (mean 16.67 ms, P99 16.73/16.75 ms, worst 17.0/17.4 ms, none >33 ms).
  SetPass A 33 / B 27; triangles A 92.8k / B 94.9k; allocated A 227 / B 218 MB, reserved 284 both. Peak package A 91 C,
  B 95 C: **the heat guard paused B once for 2.2 s** (181 frames cut, reported separately). Draw call and batch counters
  are unavailable in a non-development player. Recommendation B; his choice.
- **B (mesh chunks) chosen for development 2026-12-14** (final after the Android test); A frozen at tag `terrain-a-frozen`.
- **G3b done and verified on the Studio 2026-12-14; stopped before G4** (`G3B_REPORT.md`, job 20261214-071524-check: G1,
  G2, G3a, G3b all pass): 1,042 slots placed by frozen id, 800 copies of 21 approved models, 217 WORLD-004 placeholders
  (fence, door gaps, sign from rule data), Closed shop (25 slots) shown as "coming soon" until its model is exported;
  plinths rechecked on B; edits/swaps incremental; building state via Save v2 by placement id (v1 still the reader).
  G3b: 16/16, **2 held for him** (site ground past the plot; roof tanks above the height limits), 3 graphics pending.
  Collision is **not** prebaked (Player Settings off): every mesh keeps its CPU copy. No optimisation: the 3 x 3 tiles
  hold 29.7 M triangles and 344 k renderers with full models, so nothing is playable until the D pilot's method runs.
- **G3b corrections done and verified 2026-12-14** (his final decisions; `G3B_REPORT.md` "Corrections stage"; chain job
  20261214-083743-check: G1 31/0, G2 26/0, G3a 36/0, G3b 23/0): site ground cut at the plot per design, site slab under
  bare yards, rooftop allowance (+2 m, coverage 25 % proposed, request in `rules/REQUESTS.md`), **collision prebake on**
  (rollback in `optimisation/COLLISION_PREBAKE.md`), Patel Kirana standalone (no test-scene dependency), landmark visibility
  from M4 observers: Qila seen from 10 of 73 neighbourhood public spaces, Spire 28 (his decision).
- **D pilot, G4 and the WORLD-009 prototype done 2026-12-14** (`D_PILOT_REPORT.md`, `G4_REPORT.md` 10/10,
  `WORLD009_PROTOTYPE.md`). The pilot APKs (phone and Firebase Test Lab) are verified and were never run on a phone.
- **His decisions 2026-12-14 (second message):** the D pilot phone test moves to FP1's first APK; FP1 is not done until
  it has run on a real 4 GB phone; 0.3 m walking width and the 25 % roof limit approved; the Mill Chawl's second entrances
  stay, marked in `g3b_contracts.json`; haze radius 156 / 200 / 250 m provisional, in `WorldSettings.json`.
- **FP1 plan approved 2026-12-15; FP1.0 and FP1.1 done, stopped at Stop A** (`FP1_PLAN.md`, `FP1_STOP_A_REPORT.md`, job
  20261215-071648-check, 98/98, CPU only): 14 D variants and the family home at 37-39 draws each, stand-ins for the other
  types. Low: 1.1 % of street views over budget, none once far stand-ins are joined (FP1.2). FP1.2 waits for him.
- `Assets/Scripts/Editor/FPSKitBuildingTypes.cs.meta` committed with the Studio's original GUID `47219b19…`, checked
  identical to the preserved Studio copy and unique (his instruction, 2026-12-13).
- **For the Kesar building / inspection sessions:**
  - The G1 Studio sync of 2026-12-13 14:23 moved 2,571 Studio-only generated files into the sync backup:
    `Assets/FPSKit_Generated/BuildingTypes/*` (all 23 types, including KesarCrimeDataStation), the generated
    `Assets/FPSKit_Generated/Inspection/*` and `FPSKitBuildingTypes.cs.meta`. These are Studio-only because the
    laptop does not have them, and the sync mirrors the laptop.
  - They are preserved on the Studio, outside the 5-copy rotation, at `~/FPSKitCloud/Preserved/sync-20261213-142340/`
    (4,026 files, 124 MB). The rotating copy is `~/FPSKitCloud/Backups/sync-20261213-142340/`.
  - Nothing tracked was lost: the approved station models' SHA-256 checksums match. The assets reference the tracked
    `Runtime/BuildingType.cs` GUID (`3447006e…`), which is intact. `FPSKitBuildingTypes.cs.meta` was never tracked;
    the laptop copy now carries the Studio's GUID `47219b19…`.
  - The outputs regenerate with `FPSKitBuildingTypes.ConvertAll` (or restore them from the preserved copy). Nothing
    was regenerated or restored: that is for the owning session.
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

- **M1.5 under delay + loss (80 +- 20 ms, 5%): passes, 2026-12-11.** Self-drawn player fixed (b5afa871); Unity Transport
  lost-accept stall contained by a connect watchdog (bf61e7b5); version refusal always delivered (7bf3df0a). 12
  consecutive combined runs 63/63; dropped-refusal runs 64/64 (`MULTIPLAYER.md` "Results").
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
- G1.4: the laptop walk on the generated tiles, at a time he picks; G2 only with his approval.
- After the D Shop-House optimisation pilot: his phone test and approval before the other seven types (his rule 2026-12-13).
- What to do with groups A-E above.
- Rule catalogue: 97 rules approved, no open questions (2026-12-13); numbers marked TBD are tuned by play-testing.

## Next step

The permanent Kesar scene (FP1.2 + FP1.3 together, his change of plan 2026-12-15, `FP1_PLAN.md`), then stop for his PC play-test.
His play-test of the phone APK; the M1.5 lossy connection issue; the M1.25 pilot on his go-ahead (one heavy Unity
job at a time).

## Kesar inspection walkthrough v5f (2026-12-10, uncommitted, his run postponed to 2026-12-11)

- Build ready: `Build/Inspection/v5f/Play_KesarInspection.sh --fresh` (Studio 2026-12-10 22:11 IST; kirana 38/38). Not run yet, at his request.
- Last completed tour: original 242/245, new 27/28. Fixed: rate boards clear the PAY HERE plate (26/26 sign checks), beds 44/44 in
  the Blender preflight (B elder rooms keep a 1.50 m double, his ruling), shoe cabinets moved clear of door leaves and doorways,
  cabinet colliders split into carcass panels (nothing reaches a door through the back: 83/83).
- Open: cupboards/fridges/toilets reached only 57/195. The eye's first hit is the leaf within 2.2 m, yet the game's aim does not return
  it; the new build logs a `mover trace` line per miss. Next: fix ONE traced case, verify with normal controls, then the shared rule.
  Also E Arcade stair last step, two Closed-shop beds (test axis), bungalow bed2 foot 0.62 m.
- Crime-Data Station (approved, frozen) in the walkthrough: R1 passes; R2/R3 walked by the player capsule (no NPC agents in this build).
- Code checkpoint copy: `Build/backups/v5f-checkpoint-20261210/`. Local Blender and Unity jobs share `/run/user/1000/fpskit-blender.lock`.
