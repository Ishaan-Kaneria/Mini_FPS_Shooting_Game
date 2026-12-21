# FP1.4 step 3: walking citizens in Kesar (2026-12-21)

**FP1.4 is not complete.** Ishaan played this build on 2026-12-21 and could walk and sprint straight through people. That was not an accident
of physics: this session had switched off collision between the player and every citizen, because people held the Kesar walk check up in narrow
lanes, and did not tell him. FP1.4b stage 1 (approved 2026-12-21) puts it back.

What that means for this report: **the Kesar walk check below passed with people one can walk through.** It is run again with solid people in
stage 1. The other walker checks do not depend on it.

## Result in short

| Part | State |
|---|---|
| Walkers: pavements, zebra crossings, doors, walls, tiles, origin shifts | pass, Low, Medium and High |
| Bazaar bar, 10 s after walking in | 18 of 18 (6 seeds x 3 settings) |
| **Standing in the bazaar looking along it** | **miss: nobody in view at one spot, all settings** |
| Feet | planted sole on its surface; a few outliers, below |
| Faces and shoulders of the cheaper versions | faces whole again; a thin sliver of skin left on one man |
| Navigation that vanished (T_032_053) | cause found and fixed; 8 rebuilds in a row |
| Medium bazaar with 16 people in view | 576,584 triangles of 600,000 |
| High bazaar with 24 placed in view | **1,510,158 of 1,500,000: 0.7 % over** |
| Solid people | **missing; FP1.4b stage 1** |

## 1. Shoulders and faces

- The hidden skin under the clothes was cut from the generated cheaper versions only. The complete bodies and `KesarCitizens_v1` are untouched.
- **My mistake:** the first cut counted eyes, brows and hair as clothes and took parts of eyelids, ears and noses. Every number check passed;
  only pictures showed it. Fixed (dce54c9f): only shirt, trousers and shoes cover skin, head skin is never removed, and the builder now measures it.
- **Second mistake:** pulling the shoulder skin in under the shirt a second time bent the women's bare arms, so that part is for the men only.
- **Left over:** on the cheapest version (seen from about 15 m on Medium, 30 m on High) the man in the striped shirt has a thin sliver of skin at
  the collar, and there are tiny gaps at the neck.
- Pictures (`Build/Kesar/step3/`): `faces-front.png`, `faces-left.png`, `cheapest-before-now.png`, `men-shoulders.png`.

## 2. Feet

- **The line-up pictures** were a placement fault of the line-up itself: it stood people on the land under the raised pavement. The pavement
  people walk on is the pavement drawn: 1,963 points, none more than 1 cm apart (KP-17).
- **Real fault found on the way:** the walk clips lift and lower the feet 5-7 cm a step when moved onto these bodies. Fixed (c9639426): near the
  player the body follows the planted foot to its own surface.
- Now: the planted sole is within 0.0 mm in 19 of 20 frames on every setting and never sinks. The single worst frame was 15 mm above the
  ground on Low, 17 mm on Medium and 31 mm on High, so the 1 cm target holds for 95 % of frames, not for every one.
- Farther than 40 m (Low) or 60 m, feet are not corrected; the walking point follows the ground instead.
- **At the kerb** (`pictures-2/ground_kerb_0..2.png`): one person followed for 150 frames on the pavement's edge; the planted sole stayed on the surface
  in all of them. They walk along the kerb there, not down it. Stepping over kerbs is covered by the walker check's numbers above, and the older
  slope and crossing pictures were taken before the feet were fixed, so they are not proof of today's feet.

## 3. Walkers (`VerifyKesarWalkers`, last run 2026-12-21, all pass)

| Check | Low | Medium | High |
|---|---:|---:|---:|
| People at once | 8 | 16 | 24 |
| Removed at, inside the haze | 146 m | 190 m | 240 m |
| Appeared in view / removed in view | 0 / 0 | 0 / 0 | 0 / 0 |
| Off the pavement, on a road away from a zebra, in a wall, off the navmesh | 0 | 0 | 0 |
| Nearest to an entrance (at least 1 m) | 1.05 m | 1.12 m | 1.05 m |
| Pauses / turns back | 6 / 11 | 10 / 20 | 15 / 37 |
| Side by side and in step, pair-frames | 0 of 657 | 0 of 2,350 | 2 of 8,876 |

- All nine tiles, unloading and reloading, and an origin shift: pass (KP-09, 10, 11).
- Only the host spawns and moves them (KP-12). They run from gunfire they see and not from gunfire behind them (KP-13). A shot gives an impact
  only; the wound links are off (KP-14). Nothing is saved and nobody has an id (KP-15, KP-20).
- **The 180 m question:** Low never removed people at 180 m in the game. That was the farthest picture distance in the step 2 report. The haze now
  sets it: 10 m inside its edge.
- NPC-007 has its places only: sight, a memory list, a lookup within a radius.

### The bazaar, 10 seconds after walking in (his bar, fixed before the runs)

On the bazaar within 60 m / in view:

| Seed | Low (needs 2 / 1) | Medium (4 / 2) | High (6 / 3) |
|---|---:|---:|---:|
| 1101 | 6 / 4 | 10 / 3 | 13 / 7 |
| 2202 | 5 / 3 | 9 / 5 | 10 / 9 |
| 3303 | 6 / 4 | 11 / 5 | 13 / 6 |
| 4404 | 5 / 3 | 8 / 3 | 11 / 4 |
| 5505 | 7 / 3 | 9 / 4 | 14 / 5 |
| 6606 | 7 / 2 | 6 / 5 | 10 / 5 |

18 of 18 pass. Before the busy-street rule it was 7 of 9. The rule is a setting for any street the road data marks as busy, not code for this one
(`people.busy_street`). Nobody within 30 m, or seen in the last 10 seconds, is taken away. Walking past someone and turning round 5 s later: still
there on all settings. Standing 60 s and turning: nobody popped in, vanished or jumped.

### A miss: standing in the bazaar and looking down it, nobody is there

Found in the final pictures. At one spot in the middle of the bazaar, standing still for 30 seconds and looking along the street, **0 people were in
view on Low, Medium and High**, though all 8, 16 or 24 were out. That breaks his rule "keep my minimum numbers on it and in view ahead".

- **Why the tests passed:** the arrival test walks in at another place, and the 60-second standing test counts people on the street within 60 m
  both ways; it does not count how many are in view.
- **Cause:** not found yet. The rule does cover this spot. A guess: on a straight street in full view, people may only come out of doors 30 m or
  more away, and that may not be happening here.
- Nothing was tuned, as he asked. The cause will be looked up in stage 1's walker check run, and he decides what happens then.

## 4. The navigation that vanished

The navigation of tile T_032_053 was lost when Unity re-imported it in the middle of the bake. The bake now holds imports back until it is done.
Proof: 8 rebuilds in a row, and all 9 tiles stand when loaded one by one as the game does.

## 5. Performance (Studio, software drawing; triangles and draws are exact, times are not laptop or phone times)

People stand in view on purpose in these rows, which is the worst case. "City" is the same camera with nobody.

| Place | Setting | City | With people in view | Extra per person |
|---|---|---:|---:|---:|
| Bazaar | Medium | 529,177 / 375 draws | 16: 576,584 / 436 | 2,963 triangles, 3.8 draws |
| Residential | Medium | 314,303 / 209 | 16: 330,097 / 257 | 987, 3.0 |
| Crossing | Medium | 405,157 / 335 | 16: 463,050 / 399 | 3,618, 4.0 |
| Bazaar | High | 1,319,994 / 887 | 24: 1,510,158 / 1,127 | 10,565, 13.3 |
| Residential | High | 716,431 / 464 | 24: 866,456 / 737 | 6,523, 11.9 |
| Crossing | High | 1,113,305 / 865 | 24: 1,329,014 / 1,135 | 9,379, 11.7 |
| Bazaar | Low | 207,142 / 101 | 8: 212,972 / 125 | 729, 3.0 |
| Residential | Low | 165,598 / 61 | 8: 171,428 / 85 | 729, 3.0 |
| Crossing | Low | 201,351 / 89 | 8: 207,181 / 113 | 729, 3.0 |

- **One extra person on High in the bazaar: about 10,600 triangles and 13 draws** (18 of the 24 were counted in view there).
- **Medium's bazaar stays under 600,000**, with 23,000 to spare, with shadows off on the two cheapest versions as he decided.
- **High's bazaar goes 10,158 triangles (0.7 %) over 1,500,000** with all 24 put in view. As people really spread out it was 1,328,718. No budget
  was changed. If he wants it under in the worst case too, the same shadow saving as on Medium would be the first thing to measure.
- At this spot the city alone is under both budgets, so the High overrun above comes from the people.
- Memory: about 3 MB per person the first time people appear, then 0.3-1 MB.
- The walkers' own processor time a frame (High, bazaar, player walking; includes finding their way and the ground; the engine's animation is
  not in it):

| People | average | 95 of 100 frames within |
|---|---:|---:|
| 4 | 0.090 ms | 0.256 ms |
| 8 | 0.165 ms | 0.351 ms |
| 16 | 0.295 ms | 0.516 ms |
| 24 | 0.466 ms | 0.730 ms |

  About 0.02 ms per extra person. These are also the "before" numbers for solid people.

## 6. Checks

| Check | Result |
|---|---|
| People build and check | pass, 2026-12-21 |
| Walkers, bazaar arrival | pass, 2026-12-21 |
| Kesar walk | 11 of 11, 2026-12-21 (1,055 s), **with people one can walk through** and before the last shoulder change (which only altered the men's cheapest mesh) |
| Save v2 | 17 of 17, 2026-12-21 |
| Kesar data | 11 of 11, 2026-12-21 |
| Game rules | 99 validated |

**Not run again:** G3b, G4 and world flow. All three last passed on 2026-12-20 at about 05:00 UTC (job 20261220-045925). The walker changes
since then cannot reach them: none of the three opens the Kesar scene or uses the walkers or their routes. G4 reads only the pedestrian radius,
which did not change; G3b reads only the world rules; world flow plays the old arenas.

**Known failure, not from this step:** six static fields in other sessions' files have no reset (`DroppedItems.ValuableCategories`,
`InspectionMetrics.Memory` and `Render`, `KesarDashboard.Icons` and `Names`, `KesarReviewTools.Keys`). Left alone and reported here.

## 7. Pictures and clip

In `Build/Kesar/step3/`:

- `bazaar_arrive.gif`: walking into the bazaar from the side street (High). `pictures-2/bazaar_arrive_10s.png`: 10 s in, 7 people in view, most of
  them far off and small.
- `pictures-2/bazaar_24.png`: **the empty view described in section 3.**
- `pictures-2/residential_24.png`, `crossing_24.png`, `ground_kerb_0..2.png`.
- The bazaar with people placed in view, from an earlier run: `street-2/bazaar_24_inview.png` (not how it looks in play).

## 8. The build

`Build/Kesar/Linux-step3` on the laptop: the build he played, with people one can walk through. The next one goes into its own folder.

## 9. Speed: where the time went, and a proposal (nothing built until Ishaan approves)

### Timing of the five big Studio jobs up to 20 December (from the logs)

| Part | 19 Dec 08:21 | 19 Dec 10:19 | 19 Dec 14:18 | 19 Dec 17:11 | 20 Dec 04:59 |
|---|---:|---:|---:|---:|---:|
| People build + check | 2.4 min | - | - | - | 0.7 min |
| Kesar rebuild | 7.6 min (3 times) | - | - | - | - |
| Kesar data check | 7.5 min | - | - | - | 7.5 min |
| Walker check | - | 1.4 min, **failed** | 1.7 min, **failed** | 2.0 min, **failed** | - |
| Kesar walk check | - | 11.5 min, failed | 14.1 min | 11.7 min | 18.9 min |
| G3b, G4, Save v2, world flow | - | 6.1 min | - | - | 9.7 min |
| Asset cost audit | - | 4.8 min | - | - | - |
| Linux build | 2.0 min | - | 12.8 min (compile and import 10.6) | 2.9 min | 2.0 min |
| Pictures and clips | 60 min, timed out | 108 min | 144 min | 31 min, then cut off | 10 min, stopped |
| **Whole job** | **80 min** | **132 min** | **173 min** | **cut off overnight (10 h 47 min)** | **49 min** |
| Waiting before the job | not recorded | 37 min | 107 min | 0 | not compared |

On 21 December, with small rounds (one fix, only its checks), the seven finished jobs before the final one took 12, 4, 30, 24, 18, 14
and 4 minutes. In the three with pictures, those took 22, 15 and 10 of the minutes.

Needed for the fix, or a repeat:

- **Needed:** the people build, the walker check, one Kesar walk check, one Linux build.
- **Repeats:** two of the three Kesar rebuilds in the first job (the data check already rebuilds the scene to prove it comes out the same), and most
  of the pictures. The picture stage was run in all five jobs, and each time a later code change made the pictures out of date.
- **Avoidable:** in two jobs the walker check failed and the job carried on taking pictures of code that had to change; in a third the
  pictures came first and the check failed after them.
- Pictures are about 60-65% of all Studio time, because the Studio has no graphics card and draws in software.
- Rounds with only the build and the walker check took 5-10 minutes (20 and 21 December).

### Proposal

1. **Rebuild only what changed.** A table in the runner maps files to work: walker code -> walker check only; the people builder -> people
   build and check; one building design -> that design's prefab and the tiles holding it; the street generator -> streets and routes.
2. **Quick check per fix, 20-30 minutes at most.** Only the checks for what changed. For walkers that is one check of 4-12 minutes.
3. **Full checks once per stop point, or overnight, under 2 hours:** G3b, G4, Save v2, world flow, Kesar data, Kesar walk, people, walkers.
   Added up from the last runs, that set is about 40-50 minutes without pictures.
4. **Fail fast.** Compile and import check first, then the cheapest checks. A failed quick check stops the job before any picture.
5. **Batch fixes** into one Studio round when they touch different files.
6. **Pictures, clips and the Linux build only at stop points**, and only what changed. The picture stage is now split so that a part can be
   run again alone.
7. **Every job prints its time per part** (compile, import, each check, pictures), so this table comes for free.

### The risk each shortcut adds, and what catches it

| Shortcut | What could slip through | What catches it |
|---|---|---|
| Rebuild only what changed | a file missing from the table, so something stays old | the full run rebuilds everything and compares placements and counts |
| Quick checks only | a change breaks something far away (the walkers once held the player up in narrow lanes) | the Kesar walk check in the full run |
| Stop at the first failure | a second fault stays hidden for a round | the next quick round; the full run at the stop point |
| Batching fixes | harder to see which fix broke a check | each fix is its own commit, so one can be taken out |
| Fewer pictures | a fault only an eye sees (the damaged eyelids of step 3 passed every number check) | one small contact sheet is always made for anything visible that changed |

The last row is a lesson from this step: numbers alone passed the damaged faces for two days. So a small picture of whatever changed stays in
the quick round.

### A machine with a graphics card

It would only speed up the pictures. Per stop point that is now roughly the time shown for pictures in this report's job table; the checks
would not get faster. With pictures limited to stop points, the saving is small, so nothing should be bought now. How much faster the
pictures would be on such a machine has not been measured.
