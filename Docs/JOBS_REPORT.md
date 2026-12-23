# Demo jobs report: the 3 essential deliveries (2026-12-23)

This stop point is for Ishaan's play-test. Everything was built and checked on the Studio only. The build is `Build/Kesar/Linux-jobs`: a review build, not the release build (release settings are RC1 work, listed below). Jobs 4 and 5 are not in it; `KesarJobs.json` has `"optional_jobs": false`.

## Play it (Ubuntu)

```
cd ~/Mini_FPS_Shooting_Game/Build/Kesar/Linux-jobs && ./Play_Kesar.sh
```

It continues your FP1.5 save. That save holds no job progress, so it opens as a fresh first day, and your place, doors and settings are kept. To start the day again, use the pause menu's "Start from home"; it asks first and keeps a backup.

**Controls:**
- W A S D walk, Shift run, arrows or touchpad look;
- double-tap W keeps walking, S stops;
- **E use**: doors, collect, deliver, chai, the ending at home;
- Esc pause, F1 help.

**What should happen:**
1. At home, the intro message sends you to Patel Kirana. Top left, a card shows the job, the parcel and your credits. A diamond marker shows the walking metres to the target, with an arrow at the screen edge when the target is off screen.
2. At Patel Kirana's entrance, press E to collect: the card shows the parcel and Desai's house.
3. At Desai's entrance, press E to deliver: "+40 credits, Balance 40". The next job is Mehta Sweets → Mehta's house (+50, balance 90).
4. Then Pharmacy → Joshi bungalow (+60, balance 150). The card then says to go home.
5. The cutting chai is optional: 10 credits. The stall is in Manek Bazaar, two doors north of Patel Kirana; the marker doesn't point to it.
6. At home, press E: the demo-complete screen shows 3 jobs done, 150 credits earned, the balance, the chai bought and the time played. "Keep walking" goes back to the world; "Quit" quits.

A press does one thing. At the right entrance the delivery comes before the door, and the next press works the door. At the wrong house, or before collecting, you get one hint every 20 seconds, and nothing happens.

## Results

The six statuses come from the QA helper (`Docs/demo/qa/TEST_PLAN.md`). The checks ran in the built game, in separate processes. They ran in three Studio jobs:
- 20261223-032606, the full round;
- 20261223-044533;
- 20261223-045546.

| Row | What | Status |
|---|---|---|
| Q-01 | A fresh game: the first job, 0 credits | PASS |
| Q-02, Q-04, P-02 | 30 presses collect once; 30 presses deliver once; 20 presses buy one chai | PASS. P-02 at 15 fps: UNTESTED |
| Q-03 | Carrying the parcel across a quit | PASS. The marker direction is H-01 |
| Q-05, P-04, K-01 | A payment killed at each of its 15 save steps | PASS 15 of 15: paid once with the next job, or not paid and still carrying, never half |
| Q-06, Q-08 | 40, 90 and 150 exactly. The money line shows only once the save is on disk | PASS |
| Q-07, P-05 | Chai: 150 → 140, counted once. Refused with 0 and with 9 credits, nothing charged | PASS |
| Q-09 | The ending (150 earned, 1 chai, time played), then continuing after it | PASS |
| Q-10 | 20 quits in a row while carrying: no drift, credits unchanged | PASS |
| K-02 | The very first save killed (2 steps) | PASS (opened as no save, a clean start) |
| K-03 | The job file emptied while carrying | PASS: repaired from the save before, still carrying |
| K-04 | Power loss simulation | UNTESTED |
| P-01 | Paying again after delivering, also after a continue | PASS: refused |
| P-03 | Start from home after jobs | PASS: the first job, nothing done |
| M-01 | The main game's save, coins and settings byte-identical | PASS (in every process) |
| M-02 | No `Wallet.` in Kesar code | PASS (grep: only the main game's own save migration reads it) |
| M-03, M-04 | PlayerPrefs and the main-game home | UNTESTED |
| M-05 | The main game's world flow | PASS (VerifyWorldFlow) |
| E-01, E-07 | Collect and deliver at the right entrance | PASS |
| E-02 | Through a wall | PASS: none offered. The test is weak: 0 of its 12 test spots had a wall in the way |
| E-03 | The floor above or below | PASS: nothing at +3.0 and +3.3 m. There is no floor at -3 m there |
| E-04 | Basement or roof | UNTESTED |
| E-05 | Another job's house while carrying | PASS: one hint, nothing delivered. The wrong door of the same building: UNTESTED |
| E-06 | Facing away, or 2.2 m out | PASS |
| E-08 | Delivering before collecting | PASS: hint "Collect the parcel at Patel Kirana first." |
| E-09, E-10 | Door and delivery at once | PASS: delivered, door unchanged, then the next press toggles the door |
| E-11 | Doors with no job | PASS (the door parts, 12 door rows) |
| — | Delivery after tile streaming (walked far and back) and after an origin shift | PASS |
| — | The FP1.5 save opened by the new build | PASS: a fresh first day, place kept |
| — | FP1.5's save checks (places, doors, autosave, kills, the row of 20, damage, safe spots, home, stutter) | PASS |
| H-01..H-04 | HUD look, marker and sizes | UNTESTED: the Studio has no graphics. **Your play-test is the first look at the HUD** |
| F-01 | An automated run walked by the player | UNTESTED. The tests place the player at each point; they don't walk the routes |
| L-01 | KC-15 | FAIL (known, below) |
| L-02..L-06 | Wedged-player and route checks | UNTESTED (RC1, with the one KC-15 attempt) |
| A, B, C, D, O, R, X | Sounds, branding, clean-machine runs, release-build checks, traffic, release builds, the pack audit | NOT BUILT (RC1) |
| F-02 | Your play-test | waiting for you |

**Full checks:** these all pass:
- people cost, places, people, G4, G3b, Kesar data, arrival, walkers;
- the Kesar walk;
- Save v2, world flow, the Kesar save files;
- the build.

The one failure is **KC-15**: the tightest lane, held 35.6 s in 1 of 17 runs, with the same run and the same number as before. Nothing was switched off and no test was weakened.

## What went wrong on the way (all fixed)

- **20 quick presses at the chai bought 20 cups.** This was a real bug. The same action on the same thing is now ignored for half a second.
- **The killed-first-save check stopped working.** Starting the first job wrote a save at once, so the check found a save already there. The first job now waits for the next normal save, since a first day is always the same. Effect you might notice: if you quit in the first minute before touching a door, the intro message shows again. Nothing is lost.
- **Test bugs:**
  - a door test at a pickup with no door;
  - "pay again" with nothing delivered;
  - reading the previous confirmation;
  - the hint test counting the play-time clock as a change.

## Studio processor numbers (editor, busy shared machine)

- Saving:
  - the main thread on one save: 0.378 ms worst, 0.043 ms middle, over 45 saves;
  - the writing itself runs on its own thread: 26 ms middle, 47 ms worst;
  - the longest frame in a second with a save is 1.38 ms more than without one (middle of 45 pairs).
- Citizens, on average:
  - 4 people: 0.16–0.18 ms a frame;
  - 8 people: 0.28–0.36 ms;
  - 16 people: 0.50–0.53 ms;
  - 24 people: 0.83–0.92 ms.
- 24 people crowding 6 m of street with the player pushing through: 2.27 ms on average, 95 % of frames within 6.6 ms.
- 24 people is higher than FP1.5's 0.60–0.66 ms. The Studio was busier this time: the whole machine averaged 90 %. It stays a known problem.
- I haven't measured the cost of the job and resolver code alone. It runs one resolve per frame and a few raycasts near a job point.

## Known problems

- KC-15 (above). The one fix attempt is RC1 work. If it stays unresolved, I'll check that the job routes avoid that lane (L-06).
- The wall test is weak (E-02 above). The basement and roof case (E-04) and the wrong door of the same building (E-05) are untested.
- The HUD has never been seen on a screen. Sizes and overlap with prompts are for your look.
- The marker counts walking metres along the citizens' walk paths. Where the paths don't reach, it counts the straight line, under 25 m.

## How G, F and storage connect

Today there is one resolver (`KesarInteract`), with door, collect, deliver, chai and ending candidates. Each candidate reports its action, target, distance, visibility, reach, priority, prompt, and the reason when it is unavailable.

The names Use, Grab and Throw exist with no keys yet:
- G will be a tap to grab, and a tap to place or drop;
- F will throw;
- both go through `ControlSettings` and `GameInput`, with tap-to-latch for any hold;
- their candidates come from `PhysicsProp` and the surface under the aim, through the same pipeline.

Storage stays in Save v2, one record per item at one place, on the placement and part ids. The parcel, now only a line in the job record, can later become a physical item without a second save.

The full plan is in `Docs/OBJECT_INTERACTION_AND_STORAGE.md`. The five questions it needs a rule for are in `Docs/rules/REQUESTS.md`: spare storage, a dropped parcel, ownership and theft, broken containers, and capacity.

## Remaining for RC1 (due 27 December evening)

1. The menus: Start, Continue, New game asks first, settings (quality, sound, mouse), pause, controls, demo complete.
2. The sounds, behind settings.
3. Branding "KESAR — First Shift". `companyName` and `productName` stay unchanged.
4. Release build settings: not a development build, no `.pdb`, `*_s.debug` or `*_BackUpThisFolder_*`, no review keys, no counters or logs on screen.
5. Remove `com.unity.pipeline` and `MCPForUnity.Runtime.dll` from the build.
6. Fix the stripped Bloom and depth-of-field shaders, or remove the effects on purpose.
7. The one KC-15 fix attempt, or keep the job routes off that lane.
8. The network traffic check.
9. The Windows release build on the Studio.
10. Your play-test fixes.
