# M3 population, stage C2: reading the first full benchmark (job 20261223-105725, 2026-12-23)

Medium, B1's haze, 30 runs in 264 s, PASS (0 appeared and 0 recycled in view, 0 new walkers in a narrow lane with density on).
Source: `Build/Kesar/kesar-people-counts.json` (fields `within55`, `seen55`, `cone55`, `on*`, `madeWay`). Nothing was run for this note.

## 1. Residential reads empty because the benchmark looked at a gate, not because the street is empty

| Residential, density off / on | 16 | 24 | 32 | 48 | 64 |
|---|---|---|---|---|---|
| Within 55 m (`within55`) | 8.6 / 13.4 | 15.7 / 20.6 | 17.4 / 26.3 | 22.8 / 36.4 | 34.3 / 47.3 |
| In the view cone within 55 m (`cone55`) | 3.2 / 5.3 | 8.2 / 9.4 | 6.4 / 7.9 | 7.2 / 11.5 | 16.3 / 17.8 |
| Seen within 55 m (`seen55`) | 0.0 / 0.0 | 0.3 / 0.2 | 0.1 / 0.3 | 0.4 / 0.4 | 0.3 / 0.5 |
| On residential streets (`onResidential`) | 16 / 16 | 24 / 24 | 32 / 32 | 48 / 48 | 64 / 63.9 |

The people are there: up to 47 of 64 within 55 m, all on residential streets (296 m of residential route within 55 m). Up to 18 are in the
view cone, but almost none can be seen. So the view is blocked, not empty:
- `FPSKitKesar.cs:275`: `Add("Family home", "SLT-000003", 4f, 0f, false)`. The place stands 4 m in front of the home's gate, and with
  `along = false` it looks at the building (`FPSKitKesar.cs:271`, `look = p + away * 3 - q`). The bazaar is added with `along = true`
  and looks along its street.
- `FPSKitKesarPeopleCost.cs` `Walk` (`var ahead = m.transform.forward`): the player was walked forward and back along that heading,
  i.e. into the gate, so the camera faced the gate for the whole run.
- The walking graph has routes there (296 m within 55 m; 64 m within 30 m), placement reaches them (`onResidential` = the count) and the
  near share holds them close. **Nothing in the population code empties this street.**

## 2. Density on does change where people are; "seen" is limited by the field of view

| Within 55 m, off / on, 64 wanted | bazaar | residential | quiet edge |
|---|---|---|---|
| `within55` | 40.8 / 51.4 | 34.3 / 47.3 | 39.6 / 47.4 |
| share of the count | 0.64 / 0.80 | 0.54 / 0.74 | 0.62 / 0.74 |
| `cone55` | 12.0 / 12.7 | 16.3 / 17.8 | 17.6 / 21.5 |
| `seen55` | 12.0 / 12.3 | 0.3 / 0.5 | 17.6 / 21.5 |

- **The 80 % near share is applied.** With it on, 74-80 % of 64 are within 55 m (`KesarPeople.cs` make-way block: `share = dens ?
  Density.near_share : P.near_share`), against 54-64 % off. At 16 in the bazaar: 9.1 off, 12.8 on.
- **In the bazaar and the quiet edge nearly everyone in the view cone is seen** (`seen55` ≈ `cone55`). So "seen" is the number within
  55 m times the share of the circle the camera covers: about a quarter here. Density on raises the number within 55 m, and the
  camera's quarter of the circle gets its share of that.
- **The rule that nobody appears in view sets the pace.** Every way of appearing refuses a place in view (`TrySpawn` `if (InView(w))
  continue`, `Fill` only behind the cover). So density on places the extra people near but out of sight. They come into the view only by
  walking, and the measured window was 15 s of game time after 10 s of spreading. The new time series shows whether that is long enough.
- **No cause in the code was found that keeps people away from a visible street.** I have not changed the distribution: raising what is
  seen further would mean placing people in view (refused by PROTOTYPE-002 r3) or a longer wait. A forced change without evidence would
  only make the numbers look better.

## 3. What C2 changes (benchmark only; game code unchanged)

`Assets/Scripts/Editor/FPSKitKesarPeopleCost.cs`:
1. **The player faces along the street.** Of the headings along the route links within 10 m, the one the eye sees farthest along is
   used, and only when it sees farther than the place's own heading. The report gives both headings and how far each sees
   (`facing`, `placeSightM`, `sightM`). The place itself is unchanged; FPSKitKesar is A's.
2. **Distance histogram per run:** present and seen in 0-10, 10-20, 20-30, 30-40, 40-55, 55-80, 80-120 and >120 m (`binsPresent`,
   `binsSeen`).
3. **Within 55 m and seen within 55 m over time**, every third of a second, while the people spread and while measured
   (`settleWithin55`, `settleSeen55`, `seriesWithin55`, `seriesSeen55`). The .md gives the mean of each third: rising thirds mean the run
   is too short.
4. **Longer runs:** 20 s to spread, 30 s measured (was 10 s and 15 s). The first full run took 264 s, so this is roughly 10-12 min.

These would have caught the problem: a residential `cone55` of 16-18 with `seen55` under 1, plus a facing line saying "sees 4 m".

Unchanged: counts 8/16/24 and the bazaar minimums, density off by default, PROTOTYPE-002 r3, contact, narrow lanes, doors, and the PASS
rule.

## 4. Studio steps and what PASS should show

1. `CompileCheck`.
2. `MeasureKesarPeopleCounts -kesarCountsQuick`, a smoke run.
3. `MeasureKesarPeopleCounts`, about 10-12 min.

PASS is unchanged: all 30 runs, 0 appeared or recycled in view, and 0 new walkers in a narrow lane with density on.

For residential, the report should now show:
- a facing line "turned from the place's own heading (... sees about 4 m) to along the street (... sees N m)";
- `seen55` well above 0, roughly `cone55` when the lane is straight. How many depends on how far the lane can be seen (N). A short
  khadki lane can still show only a few people.
- `within55` about the same as before (34-47 at 64): that part was never the problem.

If residential still shows `cone55` much larger than `seen55` while facing along the street, the next suspect is occlusion: the lanes in
the cone are behind houses, which the bands will show.

## 5. Separate (not changed)

Cars on Mill Lane and in the bazaar held up by walkers standing in the road is a rule question for Ishaan. Car and walker behaviour is
not changed here.
