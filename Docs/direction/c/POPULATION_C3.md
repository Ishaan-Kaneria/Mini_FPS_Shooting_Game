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
