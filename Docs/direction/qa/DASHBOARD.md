# QA dashboard (lane I, independent)

Snapshot: 2026-12-24 19:45 IST (14:15 UTC). Shared branch `claude/gifted-lamport-ho6dv7` at c2182b50 (local, not pushed).
Studio job ids are UTC start times. "Evidence" is a commit, a job id or a result line. "unverified" means no local evidence.

Statuses used, exactly: Planned, In development, Ready for Studio testing, Testing, Failed, Verified independently,
Integrated, Awaiting Ishaan's play-test, Approved.

Where the evidence comes from:
- git logs of every lane branch and worktree;
- the Studio job summaries that lane A read back into its session (the step tables are copied in TIMINGS.md);
- `Docs/direction/qa/STUDIO_QUEUE.md` (kept by lane A);
- each lane's PROGRESS.md.

No Studio log was readable on the laptop. `Build/Kesar/per-job/` does not exist locally (it is on the Studio).
The newest fetched job folder in `Build/Cloud/` is from 2026-12-18.

## Current Studio job

- 20261224-135525-check: full regression on 2f30925d (A to f3901de2, C3j, B2 to B4). It started 13:55 UTC, with an ETA of about 16:05 UTC (STUDIO_QUEUE.md).
- At 14:09 UTC lane A's background wait ended with "cloud: Studio unreachable 5 times in a row" (exit 255).
- Whether the job is still running is unverified. The Studio may have stopped or slept. It needs Ishaan to start it again (ROADMAP_V2 section 9).

## Lane A: vehicles and action integration

- M0 foundations (sound, clock, keys, save guard). **Approved.** Job 20261223-071819 passed. PT-0 was accepted on 2026-12-23 (c9900a7f, DECISIONS).
- Car streaming hold and path-first loading (25e1f3fc). **Testing.**
  - Round 100756 bazaar stats: "tile holds 0", "fell False", load margin 175x or more.
  - The route checks still fail at 30 fps, so this is not passed as a whole.
- Controllable right-hand-drive car, KS-RHD (80effe69). **Testing.**
  - Its part "rhd cars" failed in 20261223-165145.
  - No later separate pass was found: unverified.
- AI driver KesarCarBrain, NPC-010 (babd0eab and ten follow-ups up to f3901de2). **Testing.**
  - It failed in the last completed round, 20261224-100756: "FAIL KS-CAR-deadlock".
  - In the same round: "FAIL KS-DRIVE-PEOPLE bazaar-n 30 fps: nearest person to the body while moving 0.00 m", and "FAIL KS-DRIVE-ROUTE bazaar-n 30 fps ... reversed 8.9 m".
  - The fix f3901de2 is in 135525.
- Drive proof at 60/30/15 fps (KS-DRIVE). **Testing.** It regressed between rounds:
  - 20261224-075828: drive60 passed and drive30 passed.
  - 20261224-100756: drive60, drive30 and drive15 all failed.
- Horn and vehicle registry (23f904e5). **Testing.** It runs inside the "cars" part, which failed in 040542, 075828 and 100756. Which line failed each time is only partly known.
- Road classes and limits, WORLD-010 (90d40076). **Testing.** The rule is approved (dca959e8). The code is checked only through the drive rounds above.
- ITEM-005 starter car at the home bay (ed8a27f2). **Testing.**
  - RebuildKesar passed in 100756.
  - A placement check of its own was not found: unverified.
- Bazaar per-minute overrun record (90d248e8, f927733a). **Ready for Studio testing.** It is queued after 135525 (STUDIO_QUEUE.md "Next 1").
- PT-1a build and report. **Planned.** It is blocked until 135525 passes, apart from the accepted bazaar overruns and KC-15.
- ITEM-006 vehicle persistence. **Planned.** It is approved (685c3bbf) and is built only after his PT-1a review.
- PT-1b (Health, melee, one gun, reactions, basic police, respawn). **Planned.** No commit yet.

## Lane B: population (worktree agent-a32f623ff457d5091, branch lane/b-population-next)

- C1 diagnosis of the empty streets (a46e493c). **Integrated.** It is on the shared branch, with the benchmark fix after job 20261223-090700 (b6b40af8).
- C2 processor people benchmark (1889ef7b, MeasureKesarPeopleCounts). **Integrated.** Results are in `Build/Kesar/kesar-people-counts.md` (2026-12-23 22:12).
- Rendered people benchmark (6a0e8e04). **Planned.** The code was prepared and never run. It needs the laptop at his time and his approval.
- C3 density by place, with experimental count configurations 16/32/48/64 (02e6ad44). **Integrated.**
  - NPC-013 is approved (dca959e8).
  - The default stays 8/16/24. No experimental count has been adopted.
- NPC-011 pedestrians and cars, C3b to C3i (8cd20d6a to d57cde5b). **Failed.** In the last completed round, 20261224-100756:
  - VerifyKesarWalkers exit 1: "FAIL KP-08L Low ... pauses 0, turns back 9".
  - VerifyKesarCars passed. Lane B gives 25/0, which agrees with the step table's exit 0.
- C3j junction stops (2f30925d). **Testing**, in 135525.
- C3k walker improvements (a) to (d), KV-24a/b (74ab9b63, branch only). **Ready for Studio testing.**
  - Lane B's PROGRESS lists the steps. It has no PASS lines yet.
  - It is kept off PT-1a, as he asked.
- Higher population, crowd, reaction and district density configurations. **In development**, according to lane B's PROGRESS. No commit yet.

## Lane C: atmosphere (worktree agent-a10ceea766e366453, branch lane/c-atmosphere-next)

- B1: haze curve, sky by the hour, sun and moon on KesarClock, dust round the eye, presets (7d47ba63, integrated by A in 9ce07e58). **Integrated.**
  - In 20261224-100756: VerifyKesarSky exit 0, "[KesarSky] ALL PASS (49 checks)".
  - The checks are headless. In their own words: "never the look on a GPU".
- B2 approval looks and LookPlaces (3077571d, c1556d04). **Integrated.** RebuildKesar with LookPlaces passed in 100756.
- B3 look-preview runner, `Tools/kesar-look-preview.sh` (bf56d7e0). **Integrated.** The script is on the shared branch and has never been run. It is for the laptop at his time.
- B4: haze follows the tier, night lighting levels, provisional streetlight ledger (9a0a7e7a, ff66714b). **Integrated.**
  - VerifyKesarSky passed in 100756.
  - The ledger file `Docs/direction/b/streetlights_provisional.json` does not exist on the shared branch, and `Docs/direction/b/` is missing there. So the ledger's output is unverified.
- C1 weather calendar, dawn and dusk blends, ground dust behind the car (97bb97a3, branch only). **Ready for Studio testing.** It has no PASS lines yet.
- Atmosphere look (haze, sky, sunset, night) as a whole. **Awaiting Ishaan's play-test** (PT-2). It is approved only from player screenshots (DECISIONS 2026-12-23).
- Skybox and sun or moon disc quality (C2), and the streetlight runtime (C3). **Planned.**
- Night lighting placed in scenes. **Planned.** Nothing is placed yet (B4 commit message).

## Lane D: map and navigation (lane-d-map)

- Corner minimap, M fullscreen map, player marker, ITEM-005 car marker, destinations, street route line, recalculation, zoom and pan, shop markers, north-up option, walking and driving routes. **Planned.**
- The branch is at f927733a, with no commit and no new file at 19:45 IST. There is no `Docs/direction/d/PROGRESS.md`.

## Lane E1: physical objects (lane-e1-objects)

- Object data and item locations. **In development.** These new files are uncommitted:
  - `KesarObjects.json`;
  - `KesarObjectData.cs`;
  - `KesarObjectLocation.cs`.
- There is no PROGRESS.md yet.

## Lane E2: multi-currency economy (lane-e2-economy)

- Money service, ledger, rates and currencies. **In development.**
  - These new files are uncommitted: `KesarCurrency.cs`, `KesarMoneyLedger.cs`, `KesarMoneyMath.cs`, `KesarMoneyRates.cs` and `Docs/direction/e2/INTERFACE.md`.
  - The interface keeps KesarCredits and Wallet untouched until M5.

## Lane F: parked cars and traffic (lane-f-traffic)

- Parked cars, traffic on the lane graph. **Planned.** The branch is at c3a93375, with no commit and no new file.

## Lane G: combat and health (lane-g-combat)

- Hit routing, hit reactions and combat rules. **In development.**
  - These new files are uncommitted: `KesarHit.cs`, `KesarHitReaction.cs`, `KesarCombatRules.cs`, `KesarCombat.json` and `Docs/direction/g/OVERLAP_WITH_A.md`.
  - It reuses `Health.cs`, which is not edited.

## Lane H: indoor citizens and households (lane-h-indoor)

- Anchors, homes and schedules. **Planned.** The branch is at f927733a, with no commit and no new file.

## Counts (19:45 IST)

- Approved: 1.
- Integrated: 7.
- Awaiting Ishaan's play-test: 1.
- Verified independently: 0. QA has no independent pass of its own yet, because QA runs nothing.
- Testing: 8.
- Ready for Studio testing: 3.
- Failed: 1.
- In development: 4.
- Planned: 9.
- Total: 34 entries.
