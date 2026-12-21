# FP1.4b stage 1: solid people in Kesar (2026-12-21)

**Waiting for Ishaan's play-test. FP1.4 stays open until he approves.** Stage 2 and FP1.5 are not started.

Build: `Build/Kesar/Linux-fp14b1/Play_Kesar.sh` (369 files, identical to the Studio's; game code f3daa8e8). Its settings and saves live in its own
`home` folder. The step 3 build is still in `Build/Kesar/Linux-step3`.

**Switched off for a check to pass: nothing.** Citizens and their collision were on in every check below.

## Result in short

| Part | Result |
|---|---|
| Passed through, jumps, in a wall, off the pavement (493 runs) | 0 |
| Deepest overlap | 0.0 cm (limit 2 cm) |
| Contact cases | 32 of 33 results pass; **KC-15 fails in 1 of 17 runs** |
| Kesar walk | **10 of 11: KW-03 stopped at 2 points**; a second walk of the same routes had no stop |
| Processor time, 24 people | **over its budget: +0.21 ms, limit 0.15** |
| Processor time, 16 people | +0.09 ms on a fair comparison (limit 0.10) |
| Northern bazaar | fixed; all bazaar checks pass |
| High bazaar, normal play / all 24 placed in view | 1,338,549 / **1,507,968** of 1,500,000 triangles |

## Known problems

1. **The tightest lane with two people coming (KC-15).** In one run of 17 (High, 15 fps, one seed) the player and the first citizen wedge near
   the lane's end and stay so while the player pushes straight on (35.6 s; limit 3 s). It is noticeable when it happens. A step back should free
   the player; that was not tested. The case had passed 17 of 17 after the second round of fixes, so it is rare, not gone. Not fixed: his two
   rounds were used. This lane, at (-4391, 1177), is the only place in Kesar narrower than the 1.22 m two bodies need: 15 m long, 1.00 m at its
   narrowest.
2. **The Kesar walk (KW-03).** The check pushes straight on, never steers round anybody, and gives up after 0.67 s. It stopped at
   (-4366, 1022) and (-4172, 1045) in 9.1 km. Repeated with a recorder on, the same routes gave no stop at all, so the ground and walls are not
   what blocks there. A citizen in the way is the likely cause; **it was not caught in the act, so it is not proven.**
3. **Processor time with 24 people** is about 0.06 ms over the budget. Nothing was optimised yet.
4. **On Low a side street can be empty while the player stands in the bazaar** (0 people in the worst run, before the bazaar fix as well).
5. **High's bazaar with all 24 people placed in view** is 7,968 triangles (0.5 %) over; it was 0.7 %. Normal play is not.

## What people do now

- Nobody walks through anybody. A touch is judged by the player's own speed straight into the person: a light bump below 6 m/s, a shoulder
  contact for a glancing sprint, a stagger for a square sprint hit. Nobody falls.
- They see a contact coming from the time to impact, each in their own manner (early, slowing, late), and hear running steps within 5 m behind.
- Where two cannot pass they back up to a wider spot or turn and walk out ahead.
- One touch is one contact at any frame rate, recorded on the host, and forgotten when the citizen is recycled.
- Numbers: `WorldSettings.json`, `people.contact`.

## Contact limits (fixed before the first run, not changed)

| | Measured | Limit |
|---|---|---|
| Seen before contact, normal movement / sprint | at least 1.37 s / 1.78 s (last rerun of these cases) | 0.8 s / 1.0 s |
| First reaction to a sprint against normal movement | 1.53 to 1.85 times as far away | 1.3 |
| Sprinting past 1 m to the side | no contact, no fear | same |
| Held in the tightest lane, except the failed run | at most 1.4 s (last rerun of these cases) | 3 s |

High with 5 seeds at 15, 30 and 60 fps; Medium and Low one seed at 30 fps. Two rounds of fixes: the first full run had 6 failed results, round 1
left 5, round 2 none on the failed cases, and the full run after it KC-15 once.

## Where people can appear (a bug of this session)

Route pieces under 3 m had no place for people, and the bazaar's northern 350 m is almost all made of them. Places are now about every 4 m along
the route, across joined pieces, on every street. The counts 8 / 16 / 24 and his minimums are unchanged.

| | Before | Now |
|---|---:|---:|
| Route in pieces with no place of their own | 1,270 m | see next row |
| Route farther than 4 m from any place | 758 m | 0 m |
| Doors with no route to step out to | 247 | 10 |
| Northern bazaar doors that work | - | 229 of 229 |

No stretch is left without places. Of all 1,415 doors 1,383 work; 18 have no ground in front, 10 no route within 8 m, 4 no room.
South, middle (step 3's empty spot) and north, 30 s standing and a look both ways, 3 seeds on each setting: all pass.
People on side streets while standing in the bazaar, average before / now: Low 3.6 / 1.6, Medium 9.4 / 5.6, High 15.0 / 9.4.

## Processor time (High, bazaar, walkers' own time a frame, Studio, editor)

| People | Before | Solid, spread as before | Extra | Limit | Solid, spread as now |
|---:|---:|---:|---:|---:|---:|
| 4 | 0.090 ms | 0.124 ms | 0.034 | - | 0.124 ms |
| 8 | 0.165 ms | 0.231 ms | 0.066 | - | 0.253 ms |
| 16 | 0.295 ms | 0.380 ms | 0.085 | 0.10 | 0.443 ms |
| 24 | 0.466 ms | 0.673 ms | **0.207** | 0.15 | 0.685 ms |

- The bazaar fix puts more people near the player, so the fair comparison is "spread as before". An earlier run gave 0.476 ms (16) and
  0.709 ms (24) with people as they spread now: runs differ by up to about 0.03 ms.
- A crowd of 24 on 6 m of street, up to 6 touched at once: 1.75 ms on average, 95 of 100 frames within 5.0 ms (the run before: 1.90 and 4.4).

## Checks with solid citizens

People, bazaar arrival (28 of 28), walkers (40 of 40), places (11 of 11), streets and tiles (G3b, G4), Kesar data (11 of 11), save v2 and world
flow pass. Kesar walk 10 of 11, above.

## Play steps

1. Start `Build/Kesar/Linux-fp14b1/Play_Kesar.sh`.
2. Walk, then sprint, straight at people in a street. They should step aside, slow down or wait, not all in the same way.
3. Bump someone from behind at normal speed, then sprint squarely into someone's back: a light bump, then a stagger. Nobody falls.
4. Stand still in someone's way: they go round you.
5. Go to the bazaar's north end, stand for half a minute and look both ways: people both ways, coming out of doors too.
6. If you get wedged in a narrow lane, push on for a few seconds, then step back, and note which helped.
