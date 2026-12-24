# QA findings (lane I, independent)

Snapshot: 2026-12-24 19:45 IST. Compared with the local shared branch `claude/gifted-lamport-ho6dv7` (c2182b50), not origin.
Each finding gives its severity (high, medium or low), the evidence, and what would close it. QA changed nothing outside this folder.

## Regressions

### R1 (high): drive proof regressed between rounds

- In 20261224-075828, drive60 and drive30 passed.
- In 20261224-100756, all three rates failed.
- The commits between the two rounds are:
  - 7d5ce988 (AI driver holds still near a person);
  - 3c40bbbb, a9b85637 and d57cde5b (C3g, C3h and C3i pedestrian claims and horns).
- Result lines from 100756:
  - "FAIL KS-DRIVE-PEOPLE KS-DRIVE bazaar-n 30 fps: nobody was driven into (nearest person to the body while moving 0.00 m ... 0.3 m ahead of the bumper)";
  - "FAIL KS-DRIVE-ROUTE ... bazaar-n 30 fps ... reversed 8.9 m".
- PT-1a's mandatory list includes "no passing through pedestrians" (DECISIONS 2026-12-24). A 0.00 m clearance at 30 fps is exactly that criterion.
- The detail of the drive60 failure in 100756 was not seen: unverified.
- Close it with 135525's drive lines. If they still fail, bisect between 075828 and 100756 (one lane's change at a time) instead of another combined round.

### R2 (medium): VerifyKesarWalkers regressed

- It passed in 075828 and failed in 100756: "FAIL KP-08L Low ... pauses 0, turns back 9".
- Lane B says C3h removed the junction pauses and C3j restores them (2f30925d). Its own PROGRESS agrees with this.
- It is under test in 135525.

### R3 (medium): VerifyKesarContact exits 1 in every round seen

- The rounds are 20261223-032606, 165145, 20261224-040542, 075828 and 100756.
- Lane B and the keeper say the only failure is the known KC-15 (32/1). QA saw no Contact result line itself, so "KC-15 only" is unverified by QA.
- Risk: while a known failure turns the step red, any new Contact failure is hidden behind it.
- Suggestion: report Contact as "32/1, failing ids: KC-15" in the step summary, so a second failure is visible.

## Conflicts between lanes

### C1 (high): one problem is being fixed from two lanes at once

- The car giving way to people (NPC-010, lane A, KesarCarBrain) and people keeping out of the car's way (NPC-011, lane B, KesarPeopleContact) are being fixed alternately.
- Since 2026-12-23 20:48 there are:
  - 9 population rounds, C3b to C3j;
  - 9 AI-driver commits.
- Every combined round with a known final status since 20261223-101203 has failed: 101203, 105725, 165145, 040542, 075828 and 100756.
- Each round changes both sides, so a failure can't be pinned on one lane (see R1).
- PARALLEL_LANES says: "After several correction rounds on one problem, report its cause, impact and alternatives instead of another round." This threshold has been passed.
- Suggestions:
  - freeze one side while the other is tested;
  - or let one owner hold the joint give-way contract (one file, one test set).

### C2 (high): two parked-car paths are coming

- Lane F owns KesarParking* and Resources/KesarParking*.json.
- Lane A owns ITEM-006, the persistent vehicle list in Save v2 with the last valid parked position (685c3bbf, VEHICLE_PERSISTENCE_PROPOSAL.md).
- Both would describe where cars are parked and what survives a reload.
- PARALLEL_LANES gives F only "an interface agreed with A". No agreed interface for parking state exists yet: lane F has no files.
- Close it before F writes parking state: either F keeps background parked cars only, with no save, or F reads ITEM-006's list.

### C3 (medium): two stagger and bump classifications

- KesarPeopleContact (lane B) already sorts player contact into `HitKind { Bump, Shoulder, Stagger }` (line 16, used at line 287, NPC-008).
- Lane G's new KesarHitReaction and KesarHit (uncommitted) add `KesarHitSeverity { None, Notice, Flinch, Stagger, Fall, Defeated }`, with a `Bump` kind marked "NPC-008: never damage".
- That is two owners for one rule. CLAUDE.md says one owner system per rule.
- Close it by naming the owner of NPC-008 contact (B, today) and having G react to B's event, or the reverse, before G wires it.

### C4 (medium): lane C extends lane A's class

- `FPSKitKesarSky.cs` (lane C) declares `public static partial class FPSKitKesar`, lane A's class in FPSKitKesar.cs.
- Its streetlight method `FPSKitKesar.StreetLights` lives there.
- A method or field name added by either lane can break the other's compile, and the quick compile in one worktree won't show it.
- Low cost now. Note it for lanes D to H: their FPSKitKesar* editor files must not also be partials of FPSKitKesar.

### C5 (medium): FPSKitBatch.cs and FPSKitKesarMain.cs are single-owner bottlenecks

- All batch entries pass through lane A: 91b473e8, 05fbc07d, ff66714b, 9ce07e58 and c1556d04 were all added for B or C.
- Six new lanes will each need entries and builder call lines. Each one waits for lane A, which is also the lane busiest with PT-1a.
- Not a defect. It is a queueing risk for the next Studio batch.

### C6 (medium): art briefs overlap code lanes, outside the ownership map

- c2182b50 records art agents 3 to 8:
  - streetlights and urban furniture;
  - civilian clothing;
  - household furniture and interactive objects;
  - shop equipment and checkouts;
  - basketball;
  - gaming club.
- PARALLEL_LANES has no art lanes. Several of these touch C (streetlights), B (clothing), E1 and H (furniture, objects) and E2 (checkouts).
- Add the art agents and the files they own to PARALLEL_LANES before they produce assets.

### C7 (low): planned dual money path

- E2's KesarMoney service (uncommitted) runs beside KesarCredits (lane A, ECON-004) and Wallet until M5. This is by design (ECON-004 r3).
- `Docs/direction/e2/INTERFACE.md` says the service is in memory only and not saved until M5.
- Risk: something wires a purchase to both paths before the M5 migration.
- Suggestion: a static check in E2's tests that nothing outside E2 calls KesarMoney before M5.

### C8 (low): lane letters swapped against folder names

- Lane B (population) keeps its PROGRESS in `Docs/direction/c/`.
- Lane C (atmosphere) keeps its PROGRESS in `Docs/direction/b/`.
- Commit subjects still say "Workstream B stage B4" for atmosphere and "C3j" for population.
- PARALLEL_LANES says `Docs/direction/<lane>/PROGRESS.md`.
- Both PROGRESS files state the old names, so nothing is lost, but job and commit references are easy to misread.

### C9 (low): a second writer in this folder

- `Docs/direction/qa/STUDIO_QUEUE.md` is written by lane A (a82b1a20, "lane A keeps it current"), although PARALLEL_LANES gives `Docs/direction/qa/` to lane I only.
- This is acceptable as agreed. QA never edits STUDIO_QUEUE.md, so the two writers never meet in one file.

## Process and dependency findings

### P1 (high): about 1.9 Studio hours lost to an automatic resume

- Job 20261224-095653 was interrupted by a Studio restart after 10 minutes.
- On the restart it resumed by itself as 20261224-121221. That job ran from 12:12:21 to 13:55 UTC, about 103 minutes, on superseded code, until lane A stopped it.
- In STUDIO_QUEUE.md it is "auto-resume duplicate, stopped".
- Also lost: 095239, stopped after about 4 minutes, and the 10 minutes of 095653.
- `FPSKIT_AUTO_RESUME=1` is set on every job by `Build/kesar-m1-sync.sh`.
- Worse, 100756 finished at 12:12:18 UTC, but its results were first read at 13:49 UTC. Lane A's background waiter was following the duplicate 121221, not 100756 (its wait command names 121221).
  - So a finished round's results sat unread for about 97 minutes.
  - The next real round (135525) started 103 minutes after 100756 ended, where the other turnarounds on 2026-12-24 took 0 to 5 minutes.
- Suggestion: resume only when the job's commit is still HEAD, or mark superseded jobs not to resume.

### P2 (high): the Studio is unreachable during the PT-1a candidate round

- At 14:09 UTC lane A's waiter for 135525 printed "cloud: Studio unreachable 5 times in a row".
- The Studio stopped or restarted on 2026-12-24 at least twice before this:
  - 060822 was "interrupted" because the Studio slept, and resumed as 065820;
  - 095653 was "interrupted (the Studio restarted)".
- PT-1a waits on this round.

### P3 (medium): CompileCheck was 6 times slower in 100756

- In 100756 it took 661 s. It took 105 to 117 s in 040542, 075828 and 165145.
- 100756 was the first job after the restart that interrupted 095653.
- It is consistent with a partly cold editor start, not a cold Library (that would be 55 min).
- Watch for it after every Studio restart.

### P4 (medium): the lane branches are not on the same base

- Three branches are at c3a93375, which has PARALLEL_LANES.md: lane/e1-objects, lane/f-traffic and lane/c-atmosphere-next.
- Four are at f927733a, from before it: lane/d-map, lane/e2-economy, lane/g-combat and lane/h-indoor. Those worktrees have no local copy of the ownership rules (they can read the main checkout).
- None is a merge conflict yet, because no lane D to H has committed.

### P5 (low): stale worktrees and branches

- Worktree `agent-aa03070389d659872` holds 6b641de3, the B1 patch. It is already in the shared branch as 7d47ba63: `git cherry` shows "-", and it is 58 commits behind.
- Branch `worktree-agent-a32f623ff457d5091` is 226 commits behind.
- Branch `workstream-c/population-c1` holds C3j, also already on the shared branch.
- Nothing is lost. They could mislead a merge.
- QA removes nothing. This is for the keeper.

### P6 (low): streetlight ledger output missing

- B4 says `FPSKit.EditorTools.FPSKitBatch.KesarStreetLights` writes `Docs/direction/b/streetlights_provisional.json`.
- The shared branch has no `Docs/direction/b/` and no such file.
- No job step named KesarStreetLights was found in any step table QA read.
- So the ledger and its LAMP-IDS and STREETLIGHTS-FILE checks are unverified, apart from VerifyKesarSky's 49 passes.

### P7 (low): no local copy of the Studio evidence

- `Build/Kesar/per-job/` is not on the laptop, and no `Build/Cloud/<job>` folder newer than 2026-12-18 exists.
- Every pass or fail above was read by lane A from the Studio over ssh and is known only through its session.
- If the Studio is lost, PT-1a's proof lines go with it.
- Suggestion: fetch the summary and results of each round to `Build/Cloud/<id>/` (`cloud-fetch.sh`) as each round ends.

## Ownership check of the diffs

- `git diff --stat claude/gifted-lamport-ho6dv7...lane/b-population-next` touches six files:
  - WorldSettings.json, people block only. QA compared the top-level keys: only "people" changed.
  - FPSKitKesarWalkersCars.cs, KesarPeople.cs and KesarPeopleContact.cs.
  - POPULATION_C3.md and c/PROGRESS.md.
  - All are inside lane B's list.
- `...lane/c-atmosphere-next` touches KesarWeather.json, FPSKitKesarSky.cs, KesarDust.cs, KesarSky.cs, KesarWeather.cs and b/PROGRESS.md.
  - All are inside lane C's list.
  - C1's car dust reads `DrivableCar.Driving` (lane A), read only, as its PROGRESS says.
- Lanes D, E1, E2, F, G and H have no commits.
  - The uncommitted files in E1, E2 and G are all new files matching their own name patterns.
  - None edits a shared file.
- On the shared branch since 2026-12-23 14:00 IST, every commit's files fall within the owner lists of WORKSTREAMS.md or PARALLEL_LANES.md, with one exception: FPSKitKesarSky.cs extending lane A's class (C4).
