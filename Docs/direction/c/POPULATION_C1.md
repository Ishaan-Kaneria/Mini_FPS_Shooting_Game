# M3 population, stage C1: why the streets are empty, the 16-64 benchmark, density by place (2026-12-23)

Workstream C (keeper helper, `Docs/direction/WORKSTREAMS.md`). Ishaan after PT-0: "The present population feels insufficient ...
benchmark 16, 24, 32, 48 and 64 citizens ... Investigate why streets are empty even when the overall population is active elsewhere.
Improve distribution before blindly increasing the total population ..."

**State: code ready for A's Studio round. Nothing was run** (no Unity, game, benchmark or Studio job). The code compiles with
`Tools/quick-compile.sh --editor` (runtime and editor, 0 errors); it has not been through `CompileCheck` or played.
The approved counts 8/16/24 and the bazaar minimums are unchanged; density by place is **off** by default.

Line numbers below are in the tree before C1 (`2894e18b`), `Assets/Scripts/Runtime/KesarPeople.cs` unless named.

## 1. The audit's cause, confirmed in code

| Finding | Where |
|---|---|
| One cap for everything loaded: `Target` is `people.count[tier]` (8/16/24) or `CountOverride` | `:70`; `WorldSettings.json` `people.count` |
| It covers everything to the cut-off, the haze radius minus 10 m: 146 / 190 / 240 m | `:313-314` |
| Only `near_share` 0.6 of the count is kept within `near_m` 55 m (about 10 of 16 on Medium) | `:338-343` |
| Equilibrium: the rule acts only when fewer than 0.6 x Target are near, so it settles at that share, not above | `:342` |

## 2. What else empties the street near the player

1. **The arrival fill has no "near" weight.** `Fill` takes places 5-95 m away, in view x4, bazaar x4, nothing for nearness
   (`:197-213`). Over evenly spread routes that puts about a third within 55 m ((55²-5²)/(95²-5²) = 0.33, a geometric estimate, not
   measured). The near rule then moves one walker per 0.4 s (`:340`), and only one farther than 77 m, out of view and not kept; the fill
   favours places in view, which are then "kept" for `keep_seen_s` 10 s (`:352`). So the first 10-20 s after every arrival are the
   thinnest near the player.
2. **Haze arrivals spend a slot far away.** 15 % of continuous arrivals (`roll > 0.85`, `:436`) start 5-25 m inside the cut-off
   (`:286`), on Medium 165-185 m away, walking towards the player at 1.1-1.55 m/s: two minutes before they reach 55 m, and kept while seen.
3. **Placement tries are drawn mostly far away.** Tries are drawn evenly from every place in a 7 x 7 block of 32 m cells, 224 m square
   (`:483-484`), 24 tries for at most 6 candidates (`:440`). Over evenly spread routes about 19 % of tries land within 55 m and 44 % beyond
   95 m (wasted). The x3 near weight (`:464`) only applies to tries that were drawn near.
4. **A band where nobody is moved.** Between 55 m and 77 m (`near_m x 1.4`, `:340`) a walker is never made to make way, and the far recycle
   is only beyond 120 m (`:334`): walkers drifting away stay counted for a long time.
5. **Walkers diffuse away.** Each starts in a random direction (`:494`) and turns and pauses at random (`:636`); street arrivals face the
   player 70 % of the time (`:473-477`), door arrivals face their route. Random walks carry people away from wherever the player stands.
6. **The busy-street rule takes from side streets.** Near a bazaar street, with everyone out, the farthest side-street walker makes way
   (`:386-391`), and at junctions bazaar walkers stay in the bazaar x4 (`:649`). With one fixed count, the side streets lose
   (audit 1.2 point 4: Medium 5.6 on side streets while standing in the bazaar, `FP14B_STAGE1_REPORT.md`).
7. **The view rule makes the visible street the slowest to fill** (PROTOTYPE-002 r3, unchanged and correct): nobody appears in view
   (`:453`); the street the player looks along fills only by people walking into it, out of a door seen from 30 m or more (`:277`) or out
   of the haze. A long straight street looks emptiest.
8. **Door arrivals are drawn from too wide an area.** Door cells are drawn from the same 224 m square (`:245-249`) but only doors 8-80 m
   away are used (`:269`); door arrivals have no near weight.
9. **4 m spacing at placement** (`:448`, `:211`, `:408`). Not a cause at 16; it will bound placement in a bazaar at 48-64 (to measure).
10. **Coupling with workstream B.** The cut-off follows the haze: `min(visibility, haze EffectiveRadius) - 10` (`:314`). A thicker haze
    shrinks the walkers' world (denser, but the spawn reach is `min(95, Cutoff)`); B should tell C when the effective radius changes.

**Not causes:** the walking graph's coverage (a place every 4 m, 0 m of route farther than 4 m from one; 1,383 of 1,415 doors usable,
`FP14B_STAGE1_REPORT.md`), and spawning itself. **KC-15 lane avoidance does not exist**: nothing keeps walkers out of the 1.00 m lane at
(-4391, 1177) (`Junction`, `:630-664`, chooses by direction only). That is exposure to KC-15, not emptiness.

## 3. Costs that grow with the count (read in the code; the benchmark measures them)

- Pairwise work every frame: `Avoid` has three loops over all pairs (`:671-716`, the last calls `GetCurrentAnimatorStateInfo` for pairs
  in step); every walker's step is swept against every other walker, up to three passes (`KesarPeopleContact.cs:80-93`). Order n².
- Foot IK to 40 m (Low) / 60 m (Medium, High) keeps those animators on `AlwaysAnimate` (`:815-816`), with 4 ground raycasts per body a
  frame (`KesarCitizen.cs` `OnAnimatorIK`, `LateUpdate`). With 60-80 % near, most walkers are fully animated.
- Per frame and per walker: a noise listen, a ground raycast, a navmesh guard twice a second, sweeps, `InView` raycasts 4 times a second.
- `Physics.SyncTransforms` whenever anyone is within 15 m (`:345`).
- **Garbage every frame** (`GC Allocated In Frame` will show it): `InView` allocates `new[] { 1.65f, 1.0f, 0.3f }` on every call (`:751`,
  4 times a second per walker plus every placement try); the corner test allocates `new[] { 1, -1 }` (`:458`); every foot-IK body
  allocates a tuple array in `LateUpdate` (`KesarCitizen.cs:170`). Not fixed in C1 so the benchmark measures the current system; each is
  a one-line, behaviour-free fix for the cost stage (P1).
- Not measurable on the Studio: GPU time, real skinning (headless, nothing is drawn), and animators outside the IK radius (they cull when
  not drawn, and headless nothing is drawn): the engine's animation number is a floor.

## 4. Density by place (built, off)

`WorldSettings.json` `people.density` (new keys only, `"on": false`); read by `KesarPeople.Density` from the same file, so
`WorldSettings.cs` is unchanged. `KesarPeople.DensityOverride` switches it for tests and the benchmark. **The count never changes**: it
moves the same 8/16/24 (or the benchmark's override) nearer the player and onto busier streets.

Street classes per walking link (made once; commercial follows the loaded tiles):

| Class | How | Weight (first picks, his to change) |
|---|---|---:|
| Bazaar | the road data's pedestrian priority (`link.bazaar`) | 4 (same as `busy_bazaar` today) |
| Commercial | within 20 m of an open trading shop of a loaded tile (`KesarDesign.trades`, not closed) | 2.5 |
| Residential | 2 or more entrances within 25 m | 1.5 |
| Quiet | the rest | 0.4 |
| Narrow (a flag) | a lane (no pavement) narrower than 1.22 m for 2 m or more (band plus edge margins) | no new walker while the player is within 40 m |

With it on:
- placement tries (streets, corners, doors, fill) are weighted by class; 70 % of street tries are drawn from within 55 m; the fill
  counts places within 55 m x3;
- 80 % of the count is kept within 55 m (was 60 %); the one making way may be from 65 m (was 77 m); out of view and not kept, recycled
  beyond 100 m (was 120 m); 5 % start in the haze (was 15 %);
- at junctions, walkers are drawn on to busier classes (class weight to the power 0.5), never into a narrow lane near the player (one
  already in it walks on through); with no other way, it turns back.

What stays exactly as approved: every way of appearing still refuses a place in view and every recycle is out of view and not kept
(PROTOTYPE-002 r3); contact and sweeps are unchanged (no collision bypass); door rules (`AtDoor`'s room checks, 30 m view rule,
`door_clear_m`) are unchanged and door arrivals are not boosted near the player (no extra doorway blockage); the busy-street minimums
are unchanged. With it off, the code paths and the random sequences are the old ones (checked by reading, not by a run).

**The clock, later:** `use_clock` and four empty 24-value curves (`hour_bazaar` ...). They multiply the class weights only when
`use_clock` is true and `KesarPeople.HourSource` is set. Nothing sets it; it would be `() => (float)KesarClock.Instance.HourOfDay`
(TIME-005: one clock), wired by A once A agrees. KesarClock is not edited or read.

New counters: `KesarPeople.NarrowNew` (a walker put into a narrow lane near the player, on or off), `PartMs` (the walkers' time split
into walking, contact, avoid, detail, spawn, sync), `KesarCitizen.IkTicks` (foot IK script time).

## 5. The benchmark (`FPSKitKesarPeopleCost.MeasureCounts`)

One Studio job, the editor in play mode, headless, Medium (`-kesarTier` to change). Places: the bazaar (KesarWorld "Bazaar"), the
residential street (KesarWorld "Family home"), the quiet edge (the street point with the fewest entrances within 50 m, 160 m or more
from a bazaar street, 40 m inside the area, with 120 m of route within 55 m). Density off then on; counts 16, 64, 24, 48, 32 through
`CountOverride` only; before each count a zero-people baseline at the same place with the same walk. Each count: filled as on arrival,
10 s to spread, 15 s measured with the player walking 3 m/s up and down. 30 runs plus 30 baselines.

Recorded per run: people present and seen within 30 / 55 m; people per class; route metres within 30 / 55 m per place (so density per
100 m can be worked out); `KesarPeople.Update` mean and 95th and its six parts; foot IK; the engine's animation, skinning, physics and
navigation markers (all listed) with their baselines; main-thread frame mean, 95th, 99th, worst and its difference from the baseline; GC
bytes and allocations a frame; used and managed memory; triangles shown, in the view cone and shadow-casting (from the bodies' level
data), skinned renderers, animators on foot IK; appeared or recycled in view, off the navmesh, turned back, contacts, new walkers in a
narrow lane near the player, made way; the Studio's load average. **GPU cost is labelled not measured.**

Reports: `Build/Kesar/kesar-people-counts.json` and `.md`, written after every run (a stopped job keeps its numbers).

**PASS** (exit 0): all 30 runs finished; 0 appeared and 0 recycled in view in every run; with density on, 0 new walkers in a narrow lane
near the player. No cost limit is judged: the numbers are for Ishaan's limits (audit 4.3). FAIL (exit 1) lists the reason in the report.

Expected time: about 32,000 frames plus three tile loads. The frame rate of the editor on the busy Studio is not known for 64 people; at
6-9 frames a second this is 60-90 min. The job stops itself at 110 min (`-kesarCountsMinutes`) and keeps what it measured. A 5-minute
smoke run first: `-kesarCountsQuick` (bazaar, 16 and 64, short walks), to check the markers are found.

## 6. For Ishaan, after the numbers

1. The per-count budget for all people work (script + animation), and the triangle share (audit 4.3).
2. Whether to switch density on, and the class weights.
3. Whether 1.22 m and 40 m are right for keeping new walkers out of narrow lanes (the KC-15 test itself is unchanged).
4. The hour curves, once the clock owner agrees to `HourSource`.

## 7. Risks

- The class rules are first guesses from data at hand (pedestrian priority, entrances, trading shops); commercial is computed from the
  building's position (its plot origin), so a deep plot may miss its street. The report lists how many links fall in each class and the
  metres per class around each place, to check before switching on.
- The narrow test uses the walking band plus the builder's edge margins (2 x max(kerb_m, 0.3 m)); the report says whether the KC-15
  lane is classed narrow. If pavements past doors were wrongly classed narrow it would only affect lanes (kind Lane), never pavements.
- Commercial classes are recomputed on every tile change and every 100 m walked (all links within the cut-off and 50 m): a few
  milliseconds once, only with density on; to watch in the tile-load stall numbers.
- The engine's marker names were not checked in this Unity version: the benchmark lists what it found; if a group is empty its column
  reads -1.
- One seed, one repeat; baselines control for load, not noise.
