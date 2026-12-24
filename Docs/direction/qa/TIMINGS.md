# Measured timings (lane I, independent)

Snapshot: 2026-12-24 19:45 IST (14:15 UTC). Job ids are UTC start times; commit times are IST (UTC + 5:30).

Sources:
- Job durations are the Studio's own "job <id>: <status> in <n> s" lines and step tables, as lane A read them back into its session.
- No Studio log could be read on the laptop. Where only a start time is known, a duration is bounded by the next job's start, because the Studio runs one job at a time; this is marked "at most".
- Commit times come from `git log` on the local shared branch.

## 1. Studio jobs, 2026-12-23

Final durations known:
- 031816: passed, 6 min.
- 032606: failed, 77 min (16 steps).
- 044533: failed, 8 min.
- 045546: passed, 4 min.
- 070144: failed, 14 min.
- 075336: passed, 2.8 min.
- 075705: passed, 2.5 min.
- 101203: failed, 27.5 min.
- 105725: failed, 36.2 min.
- 165145: failed, 45.1 min.

Durations bounded by the next job's start:
- 071819 (M0, passed): at most 33 min.
- 084827 (first drive proof): at most 18 min.
- 090700: at most 18 min.
- 092507: at most 47 min.
- 141102 (build): at most 29 min.
- 144027: at most 6 min.
- 144650: at most 32 min.
- 151826: at most 35 min.
- 155326: 47 to 52 min.
- 164501: stopped at about 6 min.

Total for the day:
- Measured or bounded: about 4.6 h at least, about 9 h at most.
- The Studio was idle overnight, from 165145's end (17:36 UTC) to 024012 (02:40 UTC 2026-12-24): about 9 h.

## 2. Studio jobs, 2026-12-24

- 024012: at most 42 min.
- 032214: at most 37 min.
- 035936: at most 6 min.
- 040542: failed, 112.1 min.
- 060318 (build): at most 5 min.
- 060822: interrupted after 49 min (the Studio slept). It resumed as 065820, which ran 51 to 60 min.
- 075828: failed, 108.2 min.
- 094835 (early VerifyKesarCars): at most 4 min.
- 095239: stopped after about 4 min.
- 095653: interrupted after 10 min (the Studio restarted).
- 100756: failed, 124.4 min.
- 121221 (automatic resume of 095653): stopped after about 103 min, on superseded code.
- 135525: started 13:55. The Studio has been unreachable since about 14:09 (final status unknown).

Total and waste:
- Studio busy: about 9.6 h measured, about 11.3 h at most, in an 11.5 h window (02:40 to 14:09 UTC). That is 84 to 98 % busy.
- Lost at least 2 h (FINDINGS P1):
  - 121221: 103 min;
  - 095653: 10 min;
  - 095239: 4 min;
  - the 100756 results unread for about 97 min, which overlaps the 103 min.
- Useful Studio time: about 7.6 to 9.3 h.

## 3. Step durations (seconds, from the step tables)

- CompileCheck: 105 to 117 s, but 661 s in 100756, the first job after a Studio restart.
- VerifyStatics: 33 to 98 s.
- VerifyKesarSky: 76 s.
- RebuildKesar: 222 s in 100756, 145 s on 2026-12-22.
- VerifyKesarCars: 59 to 72 s.
- VerifyKesarWalkers: 165 to 232 s.
- VerifyKesarArrival: 161 to 223 s.
- VerifyKesarContact: 271 to 405 s.
- BuildKesarLinux: 75 to 181 s usually; 453 s once (070144), 541 s once (085958), and 776 s once (105725).
- kesar-save "cars": 632 to 981 s.
- kesar-save drive at one frame rate, 13 routes: 1,434 to 1,661 s (24 to 28 min).
- kesar-save "drive" in one process (2026-12-23): 828 to 1,312 s.
- VerifyKesarWalk: 1,140 to 1,259 s.
- BuildKesarWindows: 1,742 s cold, 144 s warm.

The full PT-1a round (040542, 075828, 100756) takes 108 to 124 min. The three drive rates are 77 to 81 min of that, about 70 %. A smaller round that drives only the failing routes, such as the planned "bazaar" part, would cut a correction round to about 40 min.

## 4. Productive time and waiting time

How it was estimated:
- Productive time is measured from commits. A run of commits with no gap over 60 minutes counts as active; a commit's time is when its work ended.
- Waiting time is a gap of over 60 minutes between a lane's commits while a Studio job of that lane was running (from section 2), or while a question to Ishaan was open.
- This is rough:
  - an agent may analyse during a gap without committing;
  - helper-lane commits (B, C) carry the keeper's integration time, not when the work was done.
- Lane by commit subject:
  - A: M1, KS-*, KesarCarBrain, AI driver;
  - B: C1 to C3j, people benchmark;
  - C: "Workstream B stage B*";
  - keeper: rules, DECISIONS, roadmap, proposals.

### Lane A

- 2026-12-23, window 08:32 to 22:21 IST (13.8 h):
  - 24 commits;
  - 2,501 code lines added, 301 removed.
  - Gaps over 60 min: 08:55 to 10:35, 10:35 to 12:49 and 16:26 to 19:40, 7.1 h in all. The gaps fell during demo-job and M0 rounds, and during the 155326 and 164501 jobs.
  - Commit-active: about 6.7 h.
- 2026-12-24, window 08:10 to 19:45 IST (11.6 h):
  - 12 commits;
  - 151 code lines added, 76 removed.
  - Gaps over 60 min: 9.7 h (09:35 to 11:31, 11:31 to 13:44, 13:44 to 15:18 and 15:22 to 19:20). Each gap matches a running round (040542, 060822/065820, 075828, 100756 and then 121221).
  - Commit-active: about 1.9 h.
  - Waiting on the Studio: up to about 9.7 h. About 1.6 h of it was spent watching the wrong job (121221).
- The drop from 2,501 to 151 code lines a day shows 2026-12-24 was spent in small correction rounds, not new features.

### Lane B (population)

- 14 commits (6 on 2026-12-23, 8 on 2026-12-24), plus 74ab9b63 on its branch.
- 1,978 code lines added on the shared branch.
- Its NPC-011 rounds C3b to C3j arrived at 22:20, 09:28, 09:34, 11:37, 13:27, 15:17, 15:21, 15:25 and 19:24. Each follows a Studio result: B is paced by the Studio queue it shares with A.

### Lane C (atmosphere)

- 4 commits on the shared branch, plus 97bb97a3 on its branch.
- 2,029 code lines added.
- Its work waited on lane A's rounds for checks only: VerifyKesarSky first ran in 095239 and 100756, 20 hours after B1 was committed (2026-12-23 14:28 IST).

### Keeper

- 32 commits, mostly documents: about 9,800 lines of documents, 215 code or data lines.

### Waiting on Ishaan's decisions (from commit times)

- Roadmap v2 sent for approval (f881b3ae, 11:55) to approved (365b3315, 12:11): 16 min.
- M0 done (2cbe5368, 13:31) to PT-0 accepted (c9900a7f, 14:06): 35 min.
- WORLD-010 and NPC-010 to NPC-013 proposed (77f57e34, 2026-12-23 20:34) to approved (dca959e8, 2026-12-24 09:31): 13 h overnight. Work went on with a test-only override, so it did not block.
- ITEM-006 proposal (fcb8ecbb, 13:33) to approved (685c3bbf, 13:38): 5 min.
- The bazaar overrun question was decided at 19:29 (55a3c89d). When it was asked is unverified: 075828's overrun result was in by about 15:16 IST, so the wait was at most about 4.2 h.
- Conclusion: in the two days measured, Ishaan's decisions took minutes in his day and overnight otherwise. The dominant waiting time was the Studio, not him.

## 5. Provisional recalculation of ROADMAP_V2

**This is provisional.** It rests on about 1.5 days of measurement and half of one milestone (PT-1a, not yet passed), and its rates will change.

### Method

1. The calendar is limited by the one Studio, not by coding.
   - Lane A wrote the PT-1a candidate in about 1.2 calendar days (M1 approved 14:06 IST 2026-12-23; candidate f3901de2 at 19:20 IST 2026-12-24).
   - ROADMAP_V2 puts PT-1a's coding (stage 0, predictive loading, one car) at 46 to 68 h, that is 8 to 11 lane-days at 6 h a day.
   - So agent coding is not the limit. The Studio rounds and the correction loops are.
2. Measured Studio use for PT-1a so far is about 12.5 to 17 h (the M1 jobs in sections 1 and 2), and it has not passed.
   - ROADMAP_V2's Studio estimate for the same items is 11 to 16 h.
   - Measured overrun factor: at least 1.0 to 1.1, and growing while rounds fail.
   - For the rest, QA uses 1.1 (low) and 1.5 (high, the PT-1a trend if it needs two or three more rounds).
3. Remaining Studio hours in ROADMAP_V2 are 113 to 160 h in all, less M0 (7.5 to 10.5) and PT-1a (11 to 16): about 87 to 139 h, plus about 2 to 4 h to finish PT-1a.
   - Times the factor: about 98 to 213 Studio hours.
4. Measured useful Studio hours a day were about 7.6 to 9.3 (2026-12-24), with two interruptions and an unreachable Studio in one day.
   - QA uses 6 to 9 useful hours a day, because outages need Ishaan to restart the Studio.
   - That gives 11 to 36 Studio days.
5. His 9 remaining stops (PT-1a, PT-1b, PT-2 to PT-9):
   - The measured turnaround is under a day.
   - Rework after a play-test is not measured yet. PT-0's feedback led to the whole B/C stream.
   - QA adds 0.5 to 2 days a stop, about half of it overlapping Studio work for other lanes now that lanes run in parallel: 3 to 10 days.
6. Laptop-only work at his time (rendered baselines, look previews, night walks, the rendered people benchmark) is not Studio time. QA assumes it fits inside the stop time above.

### Result (provisional)

- Studio days 11 to 36, plus stop days 3 to 10: about 14 to 46 calendar days from 2026-12-25.
- **Release candidate: about 8 January to 9 February 2027 (provisional).**
- ROADMAP_V2's figures for comparison (starting 28 December):
  - expected: release candidate early March 2027;
  - optimistic: late January;
  - conservative: mid May.
- The public release follows his RC play-test and fixes. ROADMAP_V2 allows 1 to 4 weeks for that, which is not re-measured here: about **mid February to mid March 2027 (provisional)**.

### Why this could be wrong

- The sample is short: 1.5 days, one milestone half.
- Later milestones need more art, approval pictures and laptop runs, which the Studio rate does not measure. M5 (shops and objects) and M7 (homes) carry the largest coding and art estimates.
- The correction loop on NPC-010 and NPC-011 (FINDINGS C1) has used about 8 full rounds. A similar loop in M4 traffic or M6 pursuit would push towards the high end or beyond.
- Free Studio outages (P2) can cost hours each and need Ishaan.
- ROADMAP_V2's Studio estimates for later milestones are themselves estimates. Only the factor in step 2 is measured.
- Re-measure after PT-1a and after the first combined batch of lanes D to H.
