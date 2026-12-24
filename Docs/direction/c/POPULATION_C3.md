# Population C3: density on, count configs, order by place, cars, the placing hook (workstream C, 2026-12-23)

Rules involved: NPC-013 r2 (proposed) for density by place and the count configs, NPC-011 r1 (proposed) for pedestrians and cars, and
PROTOTYPE-002 r3 (approved). Nothing in this file was measured after the change. Every number marked "predicted" waits on the Studio run.

## 1. Density on by default; experimental count configs

- `people.density.on` is now `true`. The approved counts `people.count` [8, 16, 24] and `busy_street.min_on` [2, 4, 6] are unchanged.
  KP-02 still reads 8/16/24.
- `people.count_config` is `"approved"` by default. "approved" means the tier's count, which is also the fallback.
- `people.experimental_names` / `experimental_counts` hold low 16, medium 32, high 48 and experimental 64. They are for comparison only.
  - Choose one with the setting, or for a single run with the command-line flag `-kesarPeopleCounts NAME`.
  - Tests use `KesarPeople.CountConfigOverride`.
  - An unknown name falls back to approved, with a warning.
  - Nothing is saved, and nothing raises the count permanently.
- `KesarPeople.Target` resolves in this order: the test's CountOverride, then the experimental config, then `people.count[tier]`.
- The numbers live in the people block of WorldSettings.json. They are not read through RuleParams, because NPC-013 is proposed and
  RuleParameters.json carries approved rules only.
- All existing checks (no popping, visibility, recycling, collision, navmesh, narrow lane) are untouched and still apply.

## 2. Why the quiet edge looked busiest (C2 run, 64 people, density on)

| Place | Within 55 m | Route within 55 m | Per 100 m of route | Seen within 55 m | Seen / present | Route class mix within 55 m |
|---|---:|---:|---:|---:|---:|---|
| bazaar | 50.3 | 364 m | 13.8 | 9.7 | 19 % | 92 bazaar, 268 commercial |
| residential | 44.7 | 296 m | 15.1 | 9.5 | 21 % | 296 residential |
| quiet edge | 42.3 | 444 m | 9.5 | 15.8 | 37 % | 292 commercial, 152 quiet |

Each factor separately:

- **Spawn weights: a small share.** `near_share` 0.8 kept 80 % of the count within 55 m at every place: the make-way rule pulled people
  in until that share was reached. 0.8 × 64 = 51 near anywhere, and within 55 m measured 50 / 45 / 42. The class weights only chose
  which links inside the circle got them, and density on added about +10 near at every place alike. So the near count was flat by place.
- **Route availability.** The quiet edge has 444 m of route within 55 m, against 296 m for residential and 364 m for the bazaar. The
  same people were spread over more street, so per metre it was already the quietest (9.5 per 100 m). But it also had more street to see.
- **Sightlines and occlusion: the main reason for the seen order.** At the quiet edge, 37 % of the people present were seen, against
  19-21 % elsewhere. The bazaar's 40-55 m band held 17.4 people but showed only 2.4: they were round corners and behind stalls.
- **Classification.** At C2 one open trading shop within 20 m made a street commercial. 214 trading shops were loaded around the
  bazaar, so most shop-house streets counted as commercial. The "quiet edge" was 66 % commercial and so was weighted 2.5 instead of 0.4.
- **Street width.** Not measured in C2. It is now reported as `widthM55`.

## 3. Corrections

- **The near share follows the place (NPC-013).**
  - Each second the route within `near_m` is measured by class along the links (`RouteNear`, line clipped to the circle).
  - The wanted share is the sum of (metres of each class / 100) × that class's `near_per_100m_*` (bazaar 0.40, commercial 0.16,
    residential 0.15, quiet 0.05), kept between `near_min_share` 0.2 and `near_max_share` 0.8.
  - Where the view is open all round, the share is cut by up to `open_view_cut` 0.35. Openness comes from 8 level rays to `near_m`.
  - Below the share, the existing make-way rule applies. Above it by `near_over` 25 % plus one, the outermost person near, out of view and
    not kept, makes way to farther out (`MadeRoom`).
  - While the near share is full, new walkers are not placed within `near_m`.
  - The count never changes, and every appearance and departure stays out of view (PROTOTYPE-002 r3). Natural randomness is kept: all
    choices are still weighted draws.
- **Commercial needs a row of shops.** `shop_count` is 3 open trading shops within `shop_m`.
- **The benchmark's quiet edge must be quiet by the walkers' own classes.** A candidate point whose route within 55 m is more than half
  bazaar or commercial is skipped; up to 5 are tried, and the last one is kept with a note.
- **Predicted at 64** (C2 class metres; openness not known yet): wanted near bazaar 0.80 (51), residential 0.44 (28). The quiet edge
  gets 0.22 (14) if its route is quiet-classed, or 0.54 if it is still commercial. With C2's seen shares that gives seen within 55 m of
  about 9.7 / 6 / 5. The residential/quiet margin is small and depends on the run's openness and classes. The levers are the
  `near_per_100m_*` values and `open_view_cut`.

New benchmark measures (JSON and the MD section "C3: what makes a place look busy"):

- per place:
  - route within 55 m by class, along the links;
  - mean width;
  - openness;
  - route in the camera's view at the start, the part with a clear line from the eye, and the hidden share;
- per run:
  - within 55 m per 100 m of route;
  - seen per 100 m of visible route;
  - within 55 m by class and per 100 m of each class;
  - the wanted near share, openness, made way and made room;
- an order verdict per count: bazaar > residential > quiet on seen, on present, and per 100 m. It is reported for his decision and is
  not part of PASS.

## 4. Pedestrians and cars (NPC-011, proposed), against lane A's KesarVehicles

- `KesarPeople.Cars()` runs each frame after `Avoid()` (`KesarPeopleContact.cs`). Each walker reads `KesarVehicles.Get(i)` every ~0.15 s,
  staggered.
- **Danger:** a car whose front reaches the walker, or the crossing 2 m or 4 m ahead of them, within `danger_s` (3.5 s), scaled by the
  walker's own caution (0.8-1.3). It counts only when the car passes within its half width plus the body radius plus `clear_m` (0.6 m).
  Uses `KesarVehicles.TimeToReach`.
- **Noticing:**
  - seen: within 40 m, inside 200°, with a clear line;
  - heard: within 25 m;
  - a horn meant for them (`KesarVehicles.Honked` / `Meant`).
  - Each walker has its own reaction time: 0.35-1.0 s when seen, 0.8-1.6 s when heard, 0.25-0.7 s for a horn. The walker looks at the car.
- **Response:**
  - Beside the road: steps to the edge of its walking band away from the car's line and walks at 0.25 of its pace while the car passes.
  - On a zebra crossing: waits at the kerb (within 1.5 m), hurries on to the end out of the car's path, or turns back.
  - A horn makes that car a danger for 2.5 s even when it is standing, with 1 m more to the side.
  - It calms 0.8 s after the danger has passed.
- **Never a teleport:** it moves only through the normal walking (the band, the room check, the sweep), so it never goes through a wall
  or a car body (`Room` fails against a car collider).
- Waiting for a car does not count as "held up", so it does not cause the 3 s turn-back.
- If the band is too narrow to stand clear, it stands at the edge and `CarNoRoom` is counted: the driver has to give way (NPC-010).
- Pedestrian-only lanes are not assumed.
- Settings are in `people.cars`, all in data. Counters: `CarNoticed`, `CarHorns`, `CarAside`, `CarWaited`, `CarHurried`, `CarNoRoom`.
- Test inputs: `KesarPeople.CarsOverride` (test vehicles), `CarsOn`, and `Heard(in Horn)`.

## 5. The placing hook

- `KesarPeople.PlaceAt(truePoint, heading, PlaceMode)`. The modes are Standing, WalkingAlong, Crossing (nearest zebra within 15 m, else
  the nearest route), and FacingAway (faces the coming car's travel heading, so its back is to the car).
- Also `PlaceAll`, for several at once, and `ClearPlaced`.
- Lane A's `KesarSaveStage.PlacePerson` / `ReleasePerson` are set in `KesarPeople.Awake` only when `KesarSaveStage.Asked` is true (the
  built game's `-kesarSaveTest`), and they are cleared on destroy.
- The hook maps modes "stand", "walk-along", "cross", "face-away".
- A person is taken from the live population: one out of view and not kept, else one out of view. A new one is made only when nobody
  can be taken. The count therefore stays the same.
- Release clears `hold` and any endless pause, so the person goes back to normal life.

## Studio steps (lane A runs them)

1. `CompileCheck`.
2. `FPSKitBatch.VerifyKesarWalkers` and `VerifyKesarArrival` (density is now on by default). PASS = as before: KP-02 reads 8/16/24,
   and KP-21 meets the arrival bars.
3. `FPSKitBatch.VerifyKesarContact`. PASS = as before, with only the known KC-15.
4. New: `FPSKitBatch.VerifyKesarCars`, which runs `FPSKitKesarWalkersCars.Verify()`. Report `Build/Kesar/kesar-cars.txt`, about 5 min.
   PASS = KV-00..12 and KV-ERR:
   - stepping clear in a lane, from behind and from ahead;
   - three different reaction times;
   - on a zebra crossing: waits, goes back or hurries, and never enters a car body;
   - a silent standing car causes no reaction; a horn causes a reaction within 0.125-1.7 s and the person ends clear of the car's line;
   - the hook's four modes;
   - no step over 0.3 m in a frame, and nobody off the navmesh.
5. `FPSKitBatch.MeasureKesarPeopleCounts` (full, about 90 min). PASS is as before: complete, 0 appeared or recycled in view, density-on
   narrow new 0, no skipped place. The order lines and the C3 table are the decision material.
6. Lane A's KS-CAR cases (`-kesarSaveTest`) now find `PlacePerson` set.

## C3b: fixes after job 20261223-155326

The line numbers refer to 02e6ad44.

### Street order (C3 numbers, 64 people, density on)

| Count | Seen within 55 m: bazaar / residential / quiet edge | Present within 55 m | Per 100 m of route |
|---|---|---|---|
| 16 | 3.0 / 1.4 / 4.0 | 12.2 / 7.4 / 7.2 | 3.3 / 2.5 / 1.6 |
| 24 | 4.3 / 3.0 / 3.9 | 17.1 / 10.7 / 10.6 | 4.6 / 3.6 / 2.4 |
| 32 | 6.8 / 5.4 / 5.8 | 22.8 / 13.8 / 13.5 | 6.1 / 4.7 / 3.0 |
| 48 | 10.0 / 9.8 / 5.3 | 34.4 / 21.7 / 20.5 | 9.2 / 7.4 / 4.6 |
| 64 | 9.9 / 5.9 / 11.6 | 46.2 / 27.8 / 27.4 | 12.4 / 9.5 / 6.2 |

- Present and per metre were in order at every count. Seen was in order only at 48.
- The quiet edge is fully open: openness 1.00 against 0.38 / 0.40, and 148 m of route in view against 56 / 52 m. Its route is 155 m quiet
  and 261 m residential, so its wanted share (0.34) came out close to residential's (0.37).
- Seen per 100 m of visible route, at 64: 19.0 / 11.4 / 8.1. That is in order.
- Fix:
  - The open-view cut now applies only above an ordinary street's openness: `open_ref` 0.45, `open_view_cut` 0.75. Bazaar and homes are
    not cut; the open edge is cut to about a quarter.
  - `near_min_share` lowered to 0.12.
  - Residential raised to 0.18 per 100 m.
- Predicted at 64: quiet edge about 8-11 near and about 4-5 seen; residential about 34 near and about 7 seen; bazaar unchanged
  (about 10 seen). Not measured yet.

### Close contacts and KV-07: causes

- **Contacts.ts:397: the side to go to came from the crossing point ahead, not from where the walker stood.** When the point 2-4 m ahead
  was past the car's line, "away" pointed into the road: the walker hurried into the path in front of the car.
- **Contacts.ts:377: a point ahead replaced the walker's own reading only when it was reached strictly sooner.** On a crossing square to
  the road every point is reached at the same moment, so the 16.5 m zebra in KV-07 was never judged a danger (moves empty, walked 7.3 m out).
- **Contacts.ts:356: Aside slowed the walker to 0.25 of its pace at once, even while still inside the path.** Three of the contacts had
  the walker at 0.0 m/s in front of the bumper.
- **Contacts.ts:392: a car close by still waited for the full reaction delay (0.8-1.6 s when only heard)**, so the walker kept walking
  in the path meanwhile.
- **Contacts.ts:371: the min-speed skip had been swallowed into the end of a comment**, so parked cars beside a walker were judged as dangers.
- **KesarPeople.cs:633: the side step did not happen while the player's hold-line was on.**
- **Contacts.ts:402: Wait at the kerb was allowed even when the walker already stood inside the path.**

"Contacts.ts" means `KesarPeopleContact.cs`.

### What changed

- `Watch` judges from the walker's own position.
  - A walker outside the path never walks on towards it while a car comes: it waits.
  - A walker inside the path takes the quickest way out, across the band at `aside_m_s` 1.5 m/s or along its route (hurry or back). It
    never stands or slows inside the path; a standing person walks out.
  - A car within `close_m` 3 m, or reaching the walker within `guard_s` 2 s, is noticed and acted on at once.
  - Half a metre of hysteresis keeps them clear until the car has passed.
- `min_m_s` is restored and lowered to 0.2 m/s.
- Hearing depends on speed: `hear_slow_m` 5 m at walking pace, rising to `hear_m` 25 m at `hear_full_m_s` 10 m/s.

### KV-06 cause

The checks read the side moving more than 0.05 m. A walker placed at the band's middle drifts to its own line at 0.35 m/s, which takes
0.15 s plus one 1/30 frame, so it read 0.17 s every time. The per-walker delay was applied (KV-09 read 0.67 s). The check now holds the
walker's line, reports its own drawn delay (`Walker.carDelay`) and the time it started moving for the car, and checks that the delays
differ.

### Horn design

- Real people hear a slow engine close: `face-away` notices a car at 1.5 m/s within about 8 m.
- For lane A's horn case there is a test-only mode `face-away-deaf` (`PlaceMode.FacingAwayDeaf`): the person hears horns only, never an
  engine. A should switch KS-CAR-horn to "face-away-deaf". Release clears it.

### New checks (VerifyKesarCars)

| Check | Case |
|---|---|
| KV-13 | Standing in the lane, car 4 m off at 2.4 m/s |
| KV-14 | Walking head-on into a 0.6 m/s car 0.6 m off its line |
| KV-15 | A car on a 30° slant |
| KV-16 | Just off the kerb with a car 6 m from the crossing |
| KV-17 | Face-away hears a slow engine |
| KV-18 | Face-away-deaf: no reaction to the engine, reacts to the horn |

Every check also requires: never inside the car's body, never still inside its path within 3 m for 0.25 s or more, no jump.

## C3c: fixes after job 20261223-165145 and KS-CAR-horn (job 20261224-032214)

Line numbers are in `KesarPeopleContact.cs` at the C3b commit.

### Causes

- **:411: the "not noticed" return was swallowed into a comment.**
  - This is the same slip as the min-speed skip in C3b.
  - Every walker acted on every car in danger without noticing it, deaf people included.
  - That is why KV-18's deaf person moved at 4.37 s, before the horn at 6.1 s.
  - That is also why A's face-away-deaf person walked off: once in the path, it chose along and the walk-out cleared its pause (:364).
- **:405 / :415: a standing car that honks counted as "close".**
  - Its tt is set to 0.5 s, below `guard_s`, so the reaction fired at once instead of after the horn's delay (KV-09 measured 0.07 s).
- **:362: Aside drove to the band's edge (`avoidSide` = 9).**
  - With the hold margin it went on past "clear": KV-09 ended 4.29 m off the car's line on a wide lane.

### What changed

- The return is restored.
- "Close" counts only moving cars.
- Aside now goes to just clear of the path (10 cm past it), and once outside the path it holds where it stands.
- Placed standers ("stand", "face-away", "face-away-deaf") work as follows:
  - They stand until they truly notice a car. For face-away-deaf that means the horn only.
  - They prefer stepping aside over walking off.
  - When calm again, they stand again.
- All C3b rules stay for anyone who has noticed a car: no walking towards the path, and no standing or slowing inside it.

### Checks tightened

- **KV-09:**
  - The first step must come no sooner than `react_horn_s[0]`.
  - The walker must end no more than 0.5 m past just clear.
- **KV-18:**
  - The person must have stood within 0.05 m of their place until the horn.
  - They must end no more than 0.5 m past just clear.
  - They must be standing again at the end; the watch runs 12 s to allow for it.

### Added for lane A

`KesarPeople.Live` (IReadOnlyList<KesarCitizen>) lists the citizens walking now. It is kept as people appear and go, so finding them needs no search.

## C3d: reaction causes (Ishaan 2026-12-24, after the Codex review)

NPC-011 and NPC-013 are approved (dca959e8).

### Where a pending reaction survived a horn

`KesarPeopleContact.cs:338` at C3c:

```
w.carReactAt = w.carAware && w.carReactAt >= 0f ? Mathf.Min(w.carReactAt, at) : at;
```

- A walker who had already seen or heard the car kept its earlier reaction time, and that reaction then fired after the horn.
- The same applied to a walker that was already reacting, whose reaction time was in the past: it moved at once after the horn.
- The checks then read either of these as an impossibly fast horn response.
- Separately, the C3b-to-C3c checks measured from the start of the watch or from the first side movement, not from the stimulus.

### Now: each reaction records its cause

- **Recorded:** `Walker.carCause` (Sight, Engine, Horn, Close) and `carCauseAt` say what triggered the reaction and when. `carDelay` is the walker's own delay from that stimulus. `carReactedAt` is when it actually began to move. `carCut` marks a delay cut short by a car within `close_m` or `guard_s`. `carHornHeardAt` is the last horn meant for it.
- **Case 1, not noticed:** the horn becomes the cause, and its delay runs from the horn.
- **Case 2, reaction pending:** the horn may bring the reaction forward. It never restarts it and never becomes the cause.
- **Case 3, already reacting:** a horn changes nothing, so repeated horns add no new steps.
- **Case 4, walking away on their own:** this is not a reaction to the car. The checks now read `carReactedAt - carCauseAt`, not side movement.
- **Face-away-deaf:** only a horn can be the cause.
- **Standers are test-only:** fixed standing people exist only through `PlaceAt` (the checks, and lane A's `-kesarSaveTest` hook). Ordinary walkers are never standers. After calming, a stander holds the side it stepped to, with no drift back.

### Tests

- **KV-06:**
  - The setup is now one car from behind plus three from ahead. A car heard from behind at 6 m/s is caught by the 2 s guard, so its delay is always cut short; seen cars let the walker's own delay run in full.
  - The reaction is measured from the sight or engine stimulus.
  - The measured delay must lie within that cause's range, match the walker's own delay to within a frame, and not be the same for all walkers.
- **KV-09 and KV-18:** the cause must be Horn. The delay measured from the horn must lie within `react_horn_s`, to within a frame. All earlier conditions are kept.
- **New KV-19 / KV-20:** four horns over 6 s, at one person and then at three people together, all facing away. Each must:
  - have Horn as its cause, timed from the first horn;
  - travel sideways no more than just-clear plus 0.6 m;
  - never turn back (a turn back counts once it has moved 10 cm the other way);
  - never take a step over 0.3 m in a frame;
  - end no more than 0.5 m past just-clear.

## C3e: repeated horns (job 20261224-040542)

KV-19 and KV-20 failed: side travel 3.00 / 3.70 m with one turn back.

### Cause

These are found by reading the code, not by a run. `KesarPeopleContact.cs` at C3d re-made the step-aside decision from scratch at every look (every ~0.15 s, and at once after each horn, because `Heard` sets `carNext = 0`):

- **The side was chosen afresh each time** (line 443). Near the line (`|lateral| < 0.1 m`) it was picked by band room; elsewhere by the sign of the current lateral. A walker could start one way and then be sent the other.
- **The clear point was recomputed from the moved position each time** (line 459). It was never fixed for the car, so it could move forward or back.
- **Nothing stopped a step back** towards the path (`KesarPeople.cs:634`, `want`) while the walker was still stepping aside.

### Fix

- One side per car: it is chosen once and kept until calm.
- The clear point only ever moves further out, never back.
- While stepping aside, Move never brings the walker back towards the path.
- The stand-again after calm (test standers only) keeps the side reached, as in C3d.
- KV-09, KV-18, KV-19 and KV-20 are unchanged.

## C3f: a group under repeated horns (job 20261224-060822/065820, KV-20)

KV-20 failed: #0 (nearest the car) turned back twice and ended 2.70 m off the line; #1 went 3.70 m out, about 0.8 m past just clear
(the single person at the same spot, KV-19, went 2.90 m). #2, with nobody ahead of it, was fine. Read from the code (no runs):

- **Neighbour spacing acted on people making way for a car.** `Avoid()` (KesarPeople.cs, side-avoid loop, the `push = lateral +/- 0.8`
  lines) moved anyone with someone ahead within 2.8 m (2.4 m before it is already stepping) to 0.8 m beside them, or held their line.
  Cars() only overwrites that once a walker's own reaction has begun, so in the pending window and around it the push reached the
  side; the outward-only Move rule from C3e then kept a push outward for good (#1's 0.8 m extra), and a push inward was a turn back (#0).
  Now a walker who has noticed a car (`carAware` or a car move) is never moved across by a neighbour; someone in its way is waited for
  along the band (slow 0.6, 0 under 1 m). The personal-space ease (`Ease`) for such a walker is along its route only.
- **Move capped the step only on the way back.** KesarPeople.cs:635 at C3e allowed anything outward. Now while stepping aside the side
  goes from where it stands to its clear point and no further; pushed past it, it holds there (never back).
- **The clear point and Move used different bands.** Watch clamped the clear point to the band at the walker's place
  (KesarPeopleContact.cs:436 at C3e); Move keeps to that band narrowed to the band 1.2 m on, and pulls anyone outside it back at 1.5 m/s,
  a turn back where the lane narrows ahead (a door clearance by #0). Both now use one `KeptBand`.
- Found on the way, mine from C3: the 3 s held-up turn back (`if (w.blocked > 3f) ...`) had slipped into a trailing comment
  (KesarPeople.cs:611); restored as its own statement, still not counting a wait for a car.

Tests unchanged. Studio: VerifyKesarCars (KV-00..20 + KV-ERR), VerifyKesarContact, VerifyKesarWalkers, VerifyKesarArrival.

## C3g: coordinated escape spots (Ishaan 2026-12-24, on top of C3f)

Asked: for KV-20's group, coordinate the spots people step to instead of each one picking the same free space. Evaluated point by point.

**Chosen and built**
- **Temporary claims of safe spots.** A walker making way for a car claims the spot it goes to (`Walker.carClaim`, true coordinates, so
  an origin shift or streaming changes nothing). The next one takes the next free spot back towards where it stands, `claim_gap_m`
  (0.7 m: two bodies and a little room) at a time; with none free it stays where it is and waits there along the band, never pushed
  out further (the driver gives way, NPC-010). Of two after one spot the one nearer to it keeps it (the one further in would have to
  pass through the other); the loser looks again at once. Released on calm, on recycling or clearing (`Unclaim` in `Recycle`) and
  `claim_s` (1 s) after the walker's last look at a car (Hurry/Back on a zebra and the kerb wait make no claim; theirs lapse).
- **Cost.** The table is the walkers holding a claim: a few at a time, 64 at the very most. It is read once per look (every 0.15 s
  per walker, staggered), never per frame and never over everyone: at 64 people about 64 x 64 / 0.15 s, roughly 27,000 distance tests a
  second in the worst case, nothing in the normal case. A per-cell table would only pay above a few hundred people.
- **Band width.** The spots come from the band Move keeps to (`KeptBand`, C3f), so nobody is sent where Move would pull them back.
- **Nearby people.** Through the claims; C3f already stops neighbour spacing moving anyone across while a car matters.
- **The car's position and predicted path.** Unchanged (KesarVehicles.TimeToReach, the ahead points); also, a spot that any other moving
  car (a second car, the next lane) would reach within `danger_s` inside its body plus `clear_m` is not free.
- **No reversals.** Move only ever goes from where the walker stands towards its spot (C3f), so a spot moved in by the claims means it
  holds, never steps back.
- **Recovery after the car.** As before: the claim goes, walkers drift back to their own line slowly (1.2 s), test standers stand
  where they stepped to.

**Left out**
- Walls: the bands are the pavement and lane at the feet; walls over them (signs, a shut leaf) are Move's room test, unchanged. A spot
  is not ray-tested for a wall (cost per look, and the band already stands off the facades).
- Spots along the route (stepping forward or back to a free gap) for standers: standers do not walk, and a walker on the move already
  passes along. Not built until a case needs it.
- Car lanes beside a footway: a footway's band never includes the road, so only shared lanes needed the path test above.

**Tests** (FPSKitKesarWalkersCars; KV-19 and KV-20 unchanged except a new nearest-two-people limit, tighter not looser)
- KV-21: six facing away in three pairs 0.9 m apart across, both on the roomier side, four horns; per person the KV-20 limits, nobody
  nearer another than two bodies, everyone out of the car's body.
- KV-22: six three abreast in a narrow shared lane (1.6-2.6 m, within 400 m), the car's line through the middle ones; nobody nearer
  than two bodies, off the band (0.1 m), turned back or jumped; claims must have been used.
- KV-20/21/22 write a per-frame trace per person to kesar-cars.txt: time, side, and the kept band [lo, hi] whenever it changes.

Studio: VerifyKesarCars (KV-00..22 + KV-ERR), VerifyKesarContact, VerifyKesarWalkers, VerifyKesarArrival.

## C3h: a walker in the car's lane at the Station Road junction (job 20261224-075828, drive bazaar-n 15 fps)

The car ran out of 300 s at the north mouth of the Station Road junction (J:RD-000042+047+048), "Following" a walker 4.5 m ahead at
0.6 m/s; 24 horns moved nobody. Read from the code (no runs):

- **A horn from a creeping car meant nothing** (the cause). Watch (KesarPeopleContact.cs:409 before C3h) made a honking car a danger only
  when `TimeToReach` was infinite, that is a car standing (under 0.2 m/s). A car creeping at 0.6 m/s 4.5 m behind is 7.5 s away, past
  danger_s times caution (at most 4.55 s), so it was no danger, its horns were heard (cause, delay) but never acted on, and without the
  horn it reacts only inside close_m / guard_s, nearer than the AI driver's following gap. Now a horn meant for them makes the car a
  danger at once whether it stands or creeps (`tt = Min(tt, 0.5)`).
- **A stop inside the carriageway.** There is no kerb or zebra wait point in the walkers' own life; the one "wait" is NPC-011's Wait,
  only outside the car's path. But ordinary walkers stop to look about at every junction of their routes (people.walk pause_chance,
  pause_s 1.5-6 s, KesarPeople.cs Junction), also where the new link is a shared lane or a crossing, so at a shared-surface mouth they
  stood in the cars' way. Now that stop is only on a pavement (Footway) link; on a shared lane or a zebra they walk on. (The random
  stream is drawn as before.)
- **Walking out of the path, stopped by the one ahead.** C3f's car-aware spacing (Avoid) slowed to 0 anyone within 1 m behind another,
  also people hurrying or going back out of a car's path, so a pair crossing could stand in it. Hurry and Back are no longer slowed
  (Sweep still keeps them apart).
- The claims (C3g) were not the cause: a free spot is only refused inside another moving car's path, and with none free a walker inside
  the path keeps its move.

New check KV-23 at that junction: the shared lane ending within 30 m of true -4170, 1105; an ordinary walker (not a fixture stander:
paused 30 s) 1 m in from the junction in the car's line, a car coming out of the bazaar at 0.6 m/s, honking every 1.5 s and stopping
1.5 m short; it must be out of the car's body plus its own (0.9 + radius) by the first horn + react_horn_s max + its walking time + 0.5 s,
never inside the car, no step of 0.3 m. Not built: predicting a turning car's curved path (Vehicle gives position, forward and speed
only); a walker beside the straight line but in a turning car's sweep is left to the driver's give-way.

Studio: VerifyKesarCars (KV-00..23 + KV-ERR), VerifyKesarContact, VerifyKesarWalkers, VerifyKesarArrival; then drive bazaar-n at 15 fps.

## C3i: KV-22 turn backs in a narrow lane (job 20261224-094835, C3g without C3h)

KV-22 (lane 1018, band [-1.10, 1.10], six three abreast 0.7 m apart): spacing, band and horns passed; every person but #5 turned back
1-3 times, claims waited 382 and were taken 744 times. Read from the code (no runs):

- **Claims re-chosen every look and taken in turn** (KesarPeopleContact.cs:468 and :512 at C3g). Each look ran `Free` again from the
  outward clear point (the band edge, as no spot is clear in that lane), so everyone's target was recomputed every 0.15 s. A middle one's
  next spot (edge - 0.7) sat exactly claim_gap_m from the edge one's claim, a hair either side of the test in float, so each was "nearer"
  to the other's spot in turn and took it (744), and each loss re-picked at once.
  Now a walker keeps its spot for one car until calm: later looks may move it on only into room nobody holds (`Open`, line 548), never
  to another's (line 473); a spot can be taken only from someone who has not yet set off for it (line 524); the gap test has a 2 cm
  tolerance; and the claim is refreshed on every look while the car matters, not left to lapse.
- **Two people standing still stepped each other aside** (Avoid, KesarPeople.cs:741). Once calm (the last horn plus horn_s and calm_s,
  about 7.8 s, after the 1.4 s lane A looked at), three abreast 0.7 m apart are inside Avoid's 0.8 m lateral test, so a hair of "ahead"
  sent each to the other side and back. Two standing still (both under 0.1 m/s, not giving way) never move each other now; anyone
  walking past still does. This is ordinary life too (two people stopped together no longer shuffle), not a fixture rule.
- Where nobody fits, NPC-011 is unchanged: each stands at the edge or its own spot and holds; the driver gives way.
- With C3h: the creeping-car horn and the Hurry/Back exemption do not touch KV-22 (a standing car, everyone stepping across).

Traces: each walker now records what last moved it across (`Walker.sideWhy`: Line, Avoid, Car, Band, Give, Push, Wall, Sweep, Room)
and exposes its target (`CarTarget`). KV-19..22 log every turn back for the whole watch: when, from, to, the cause when it began and
now, the move, the target and the band; the per-frame trace also shows the target whenever it changes (T).

Studio: VerifyKesarCars (KV-00..23 + KV-ERR), VerifyKesarContact, VerifyKesarWalkers, VerifyKesarArrival.

## C3j: stops on shared lanes again, off the carriageway (job 20261224-100756, KP-08L Low: pauses 0)

Cause: C3h (KesarPeople.cs Junction, `... && kind == Footway`) dropped every junction stop on shared lanes and crossings; at Low the
watch's few walkers were on shared lanes, so nobody stopped. Now `Stop` (KesarPeople.cs:743) decides, called from Junction (:733):
- pavement (Footway): stops where it is, as before C3h (the random stream is the one before C3h again);
- a lane no car may use (off every KesarRoads road, or a pedestrian_only one such as Desai ni Pol): stops where it is, as before;
- a crossing: walks on;
- a shared lane cars use: first steps over to its band's edge (own side first) at edge_step_m_s (0.6) while walking on, and stops there
  only if the edge is at least edge_pause_m (1.8 = car half width 0.9 + body 0.3 + clear_m 0.6) from the middle line of every car road
  containing it (`Carriageway`, :762: all roads there, so at the bazaar's mouth Station Road counts too) and no car is near (`CarNear`,
  :781: within close_m of a car, or a moving car reaching it within danger_s x the most cautious caution). No such edge: it walks on. A
  car that comes ends the plan; one that comes while it stands there is NPC-011's as ever. The plan ends at the next junction, the stop
  when its pause runs out, and it drifts back to its own line.
KV-23 places its own paused walker (unchanged) and bazaar-n's junction mouth is a carriageway of both roads, so no stop there is within
1.8 m of either middle line. KP-08's limits unchanged.

### Walkers ahead of a slow car (lane A: bazaar drives 200-320 s), observations only, nothing changed

From the code (NPC-011, KesarPeopleContact.cs Watch), for a car following someone along a shared lane:
- They react only to danger, time-to-reach under danger_s x caution (3.5 s x 0.8-1.3 = 2.8-4.55 s). TimeToReach ignores that the walker is
  walking away, so a car following at the walker's pace (1.3 m/s) 4.5 m behind reads 3.5 s: about 62 % of walkers (caution >= 0.99) step
  aside, 38 % never do until it is within about 3.6 m or it honks. At 0.6 m/s the same gap is 7.5 s: nobody reacts without a horn
  (before C3h not even with one). Someone walking ahead of a car that keeps its following gap can do so indefinitely.
- Seeing a car behind is impossible (view_deg 200 leaves 160 deg behind) and hearing only sets the reaction delay; it never makes a car a
  danger by itself.
- Those who react step to just clear (body edge 0.6 m from the car's side) and then slow to slow_beside (0.25 of their pace) beside the car.
  If the driver's own clearance is wider than that, it will not pass, and both wait: the walker slowed beside, the car behind.
- Once the car is no danger for calm_s (0.8 s) they drift back to their own line (lane x a share of the width, in a bazaar lane often the
  car's path) over about 1.2 s, so a car still following meets them again: noticed, aside, back, again.
Possible changes for Ishaan to decide: count the walker's own speed in time-to-reach, a "car behind me" notice by engine within hear range
that makes them keep to one side while it follows, no slowing beside a car that is not passing, and staying on the side stepped to while
a car follows (calm only once it has passed or stopped).

Studio: VerifyKesarWalkers (KP-08L/M/H), VerifyKesarCars (KV-00..23 + KV-ERR), VerifyKesarContact, VerifyKesarArrival; then drive bazaar-n.

## C3k: walkers and a car following them (Ishaan 2026-12-24, DECISIONS: after PT-1a, before release; branch lane/b-population-next)

The four improvements from the C3j observations, each a switch in people.cars (all on; off gives C3j exactly):
- **(a) predict_both**: the time a car takes to reach someone counts their own walking along its way (closing speed = the car's pace
  minus theirs along it). Walking away from a car takes it longer, towards it sooner. Along the car's way the steps-ahead points (for
  crossings) are no longer used, they double-counted the walker's own motion. A crossing walker is judged as before.
- **(b) follow_on**: a car coming up behind them the same way (or behind someone standing), its engine heard (hear_slow_m to hear_m by
  its speed; never the deaf), counts at follow_tt_s (2.5 s: inside danger_s at any caution, outside guard_s, so a natural delay, no
  start): they step to just clear and keep to that side while it follows, within follow_m (12 m) once they make way for it.
- **(c) slow_only_passing**: beside a car they slow to slow_beside only while it passes them (closing faster than pass_m_s 0.5 within
  pass_near_m 6 m of its front); beside a car only following they walk on at their pace.
- **(d)** they stay aside until the car has passed or stopped: the following car stays their danger while behind or beside (reach plus
  the 0.5 m hold), and only a car that has passed, stopped, or dropped past follow_m lets them calm (calm_s) and drift back.
New checks KV-24a (car at 0.6 m/s behind someone stopped in the shared lane) and KV-24b (car at 1.3 m/s behind someone walking at
0.9 m/s): from the engine being heard, out of its way (car body plus theirs) within react_heard_s max + the step at aside_m_s + 0.5 s;
never back in its way while it is behind or beside; never inside it; no jump; the car gets past (within 40 s); in b their pace while
followed at least 0.7 of their own. Expected effect on the bazaar drives: walkers ahead keep to one side, so the AI driver follows less.
Risk to watch: KV-02..06 (a car from behind now noticed further off, at follow_tt_s) and KV-17.

Ready for Studio: VerifyKesarCars (KV-00..24b + KV-ERR), VerifyKesarContact, VerifyKesarWalkers, VerifyKesarArrival; then the bazaar
drives for the time behind walkers.

## C3l: higher population, crowd, reactions and density by district, as configurations only (NPC-013; branch lane/b-population-next)

Nothing here changes the game as approved: `people.profile` is `approved` (counts 8/16/24 by tier, every value as now) and stays so.
- **Profiles** (`people.profiles`, KesarPeople.ProfileDoc): named overrides for comparison runs, chosen for one run only by
  `-kesarPeopleProfile NAME` (editor or development player; never a release build) or `KesarPeople.ProfileOverride` in a test; never
  saved; an unknown name falls back to approved with a warning. Unset values (-1, empty) keep the approved ones. Each can set:
  counts per tier (at most 64), near_per_100m multipliers per class, near min/max share and near_over, districts (a true point, a radius
  and a near-share multiplier, the first containing the player wins, then the share limits), crowd spacing, and reactions to cars
  (react_s, react_heard_s, react_horn_s, caution_range, danger_s, clear_m, follow_m). Precedence of the count: CountOverride (tests) >
  count_config (-kesarPeopleCounts, the 16/32/48/64 configurations) > profile > the tier's approved count.
- **Prepared**: busier-32 (16/32/32, near a quarter up), crowd-48 (24/48/48, busier bazaar, passing a little closer), festival-64
  (32/64/64, packed bazaar, tight passing, more alert), alert and relaxed (approved counts, quicker or slower reactions, inside the danger
  window), districts (approved counts; one example district at the Station Road junction mouth, -4170, 1105, 60 m, x1.2; the real
  district places are for lane D's map data). All marked "experimental, not approved".
- **Crowd as data** (`people.crowd`): Avoid's pass_m 2.4, pass_wide_m 2.8, side_m 0.8, stop_m 1, space_m 0.6, the numbers that were typed
  into the code, unchanged by default.
- Cost: the profile is resolved once per change (a string compare per read of the settings); the district test is one circle per
  district once a second (NearShare). The benchmark report names the profile in use and the ones prepared.
- Not built: a profile per hour of the day (density.use_clock stays later), min_on per profile, and a menu choice (the command line only).
New check KV-25: the setting uses none; each profile's counts (64 at most), ranges, density, districts, crowd and reactions arrive when
chosen; clearing gives back the approved settings exactly (compared as JSON).

Ready for Studio: VerifyKesarCars (KV-25 with the rest), VerifyKesarWalkers and VerifyKesarContact (crowd now from data, same numbers);
then, only when Ishaan schedules the rendered benchmark, MeasureKesarPeopleCounts with -kesarPeopleProfile NAME per profile.
