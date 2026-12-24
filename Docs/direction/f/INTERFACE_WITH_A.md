# Lane F and lane A: how traffic uses the Kesar car and its driver (proposal, 2026-12-24)

Lane F (parked cars and civilian traffic) to lane A (vehicles and action), through the keeper. Nothing of lane A's is
edited by F. Read on `lane/f-traffic` at `c3a93375`: `KesarCarBrain.cs`, `KesarVehicles.cs`, `KesarRoads.cs`,
`DrivableCar.cs` (`aiDriver`, `All`, `Body`, `ForwardSpeed`, `Driving`), `FPSKitKesarMain.cs` (`HomeBay`, the starter car),
`TrafficCar`/`TrafficDirector` (desert, read only).

## The choice

**Recommended: option 1, reuse A's driver.** Traffic cars are ordinary Kesar `DrivableCar`s, made by A's own factory
(`FPSKitCars.MakeDrivable` + `CarLook.MakeRightHandDrive`), each driven by a `KesarCarBrain` through
`DrivableCar.aiDriver`. F adds what a brain does not know about: the route on the lane graph, lane choice, junction
give-way, density, spawning and recycling, parked cars. F never touches the wheel physics.

Why not option 2 (a separate, kinematic traffic driver on A's car body):
- **One owner per rule.** NPC-010 (give way to people) and WORLD-010 (AI drivers keep the limit) are already in
  `KesarCarBrain`, tested by A's 18-route drive proof. A second driver would be a second owner of both rules and a
  second set of horn, pass and back-off timings to keep in step.
- **People see traffic for free.** `KesarVehicles` lists every enabled `DrivableCar`. Pedestrians (NPC-011, lane B) and
  other brains already read it. A kinematic car outside `DrivableCar.All` would be invisible to them unless A widened
  `KesarVehicles`.
- **Theft and pursuit come later on the same body.** A traffic car the player takes is already a `DrivableCar`: no
  swap of models, no doubled car (the ITEM-005 "one copy" worry, applied to every car).

What option 1 costs: four `WheelCollider`s and a non-kinematic `Rigidbody` per moving car. That is **not measured** in
Kesar. The desert ran 15 kinematic traffic cars on High. So the counts below stay experimental until the Studio
measures CPU per car (as NPC-013 does for people). If physics is too dear, the fallback is a **far mode** inside F
(section 5). It is not a second driver.

## 1. Ownership

| Thing | Owner | Notes |
|---|---|---|
| `DrivableCar`, `KesarCarBrain`, `KesarVehicles`, `KesarRoads`, the car models, `FPSKitKesarMain`, `FPSKitBatch`, the scene rebuild | **A** | F only calls their public API. |
| The starter car (ITEM-005), its home bay, its id, its save (ITEM-006) | **A** | F never makes, moves, recycles or saves it. F's parking and spawning keep clear of it (section 4). |
| `KesarTraffic*`, `KesarParking*`, `FPSKitKesarTraffic*`, `Resources/KesarTraffic*.json`, `Resources/KesarParking*.json`, `Docs/direction/f/` | **F** | The lane-graph extract, settings, bays, the director, the checks. |
| Which car is traffic | **F** | Only cars in F's own pool holders (`Traffic pool`, `Parked pool`) are F's. Any other `DrivableCar` (the starter car, a test car, later police cars of lane G) is treated as an obstacle and never managed. |
| Pedestrians, `KesarPeople.Live` | **B** | Read only, through the brain as today. |

## 2. What F calls (all exist today)

- `new KesarCarBrain(car, List<Vector2> trueRoute) { keepToLimits = true }`, then `car.aiDriver = …`.
- `brain.Move()`, `brain.Now`, `brain.Blocked`, `brain.Arrived`, `brain.WorstOverLimit`, `brain.LongestHold`.
- `DrivableCar.All`, `DrivableCar.Driving`, `car.Body`, `car.ForwardSpeed`, `car.Wrecked`, `car.aiDriver`.
- `KesarVehicles.Count/Get/SizeOf/CentreOf` (spacing, spawn clearance), `KesarVehicles.Honked` (not needed yet).
- `KesarRoads.LimitKmh(class)` and `KesarRoads.LimitsKnown`: the WORLD-010 limit per lane, from the lane's street key.
- `WorldStreamer.ToTrue/ToLocal`. Routes are true coordinates, as the brain wants, so an origin shift needs nothing.
- Editor only: `FPSKitCars.Kinds`, `FPSKitCars.MakeDrivable`, `FPSKitCars.PaintFor`, `CarLook.MakeRightHandDrive`
  (F's pool builder calls them; nothing in them changes).

**Working without any change from A (built now).** F wraps the brain rather than changing it (`KesarTrafficDriver.cs`):
- *Longer routes:* F plans about 400 m ahead. When fewer than 120 m remain and the car is moving, F makes a new brain on
  the extended route from where the car is. A brain is never rebuilt while it is stopped, so a horn or a hold in
  progress is not reset.
- *Stop and give-way lines:* F caps the brain's pedals. Steering is always the brain's. Throttle is the lesser of the
  brain's and a stop-line brake curve (`v <= sqrt(2 * decel * (gap - 1 m))`). So a car held at a junction still gives
  way to people and cars exactly as the brain decides.

## 3. What A is asked to add (small, none blocking F's first build)

In priority order. Each is optional for F's first version; with them the wrappers go away.

1. **`KesarCarBrain.Extend(IList<Vector2> morePoints)`** appends to the route and drops passed points, keeping `_seg`
   valid and the hold, horn and pass state. A traffic car then never reaches `Arrived`. (It replaces F's rebuild.)
2. **`KesarCarBrain.StopLine`** (`System.Func<float>`, metres from the front bumper to a line, +infinity for none).
   `Hazard` takes it as a standing obstacle named `"line"`. It never honks at a line, and a hold at a line is never
   `Blocked`. (It replaces F's pedal cap. The brain's own `stopGap`, decel and creep then apply.)
3. **A personal-car marker:** `KesarVehicles.Personal` (the ITEM-005 car, or null) and later `KesarVehicles.IsOwned(car)`.
   F already excludes the starter car by not owning it. This lets F's spawn check find it without a name match.
4. **A seated world driver:** `DrivableCar.SeatWorldDriver(GameObject body)` / `ClearWorldDriver()`, using the same
   seat point as `Figure()` and the right-hand seat. Until then F seats a Kesar body itself (`KesarTrafficFigure`:
   B's citizen prefab with its citizen script, colliders and bodies removed, legs folded, no hands on the wheel yet).
5. **Theft hook (stage 4, later):** when the player calls `Enter()` on a car with an `aiDriver`, raise
   `DrivableCar.Taken(car)` first. F then hands the car over (aiDriver cleared, figure out on the kerb side, car out of
   the pool, never recycled), and lane B adopts the driver as a fleeing walker. Today F polls
   `DrivableCar.Driving == car` and releases it the same way, without the walker.
6. **Passing a standing car:** `TryPass` today passes only a still person. A broken-down or abandoned car in the lane
   (the audit's stage 4 case) needs the same for a still `Driver.Parked` car. F's parked bays are placed so that no
   moving lane is blocked (section 4), so traffic does not need this yet.
7. **Spawn and recycle placement:** `DrivableCar.Place(Vector3 local, Quaternion rot, float speed)`. It teleports the
   body with wheels and interpolation reset and the given forward speed. Until then F does what `KesarSaveStage` does:
   kinematic, `SetPositionAndRotation`, `Physics.SyncTransforms`, then let the brain drive. F places only at a
   standstill or at low speed, out of view.

## 4. Rules F keeps for A's sake

- **The starter car is never duplicated, moved or recycled.** F makes no car named for ITEM-005 and holds no reference
  to it. Parked bays exclude a keep-out box round the home bay, `PKB-HOME` in `KesarParking.json`, marked
  `reserved: ITEM-005` and never filled by F. They also exclude the bay's keep-clear list (lane mouth RD-000049, zebras
  X05 and X06, the SLT-001154 doors). Spawning refuses any point within `spawn_clear_car_m` of any `DrivableCar` F
  does not own.
- **No traffic on pedestrian-only lanes.** F's car lanes are the lane graph's lanes with the Car access bit, minus every
  lane whose street class is `pedestrian_only` in `KesarRoads.json` (Desai ni Pol). The check proves no planned route
  ever uses one.
- **Background cars are never saved** (ITEM-006: "Temporary background traffic is never in this list"). Parked cars
  are kept per bay id (`PKB-000123`). A later save could keep a moved parked car by that id, without F changing format.
- **Host authority:** the director spawns, recycles and plans only when `NetSession.IsAuthority`.
- **Streaming:** F spawns only on ground that is there (a ray down hits collision), and only inside loaded tiles. A's
  stage 0 (always-loaded drive collision) remains the real guard for moving cars.
- **One car per bay, one bay per car**, and a parked car never appears or goes while in view.

## 4a. Background and owned vehicles (keeper's boundary ruling, QA finding C2, 2026-12-24)

- **Parked civilian cars and traffic are background vehicles.** They are temporary and never owned by the player. They
  are never saved in ITEM-006's owned-vehicle list, and they are recycled out of view. ITEM-006 (lane A, built after
  PT-1a) holds only owned vehicles.
- **Owned vehicles occupy bays.** A is asked for a read-only query (new item 8 for section 3):
  `IEnumerable<(Vector3 truePos, float yaw)> KesarOwnedVehicles.Parked`. It gives every owned vehicle standing in the
  world (the ITEM-005 starter car now, any later purchase). F treats every bay within `owned_clear_m` of one as
  occupied. F never shows a background car there, never spawns traffic into it, and never plans a parked car onto it.
  Until A adds the query, F's `KesarTrafficOwned.Parked` stand-in reads every `DrivableCar` that is not in F's pools
  (that covers the starter car) plus the `PKB-HOME` bay from data.
- **Theft is a hook only, not designed now.** A background car the player takes leaves F's pool (`OnTaken`,
  `KesarTrafficDirector.Taken` event). F never recycles it while it is driven or in view. Whether it becomes a
  "stolen" state, and how, is left to the theft stage and to A.

## 5. If physics per car is too dear (after the Studio measurement)

A **far mode** inside F, not a second driver. Beyond `physics_radius_m` (say 120 m) and out of view, a traffic car is
kinematic, hidden and moved along its route at the lane limit. That is cheap, because nobody can see it. It becomes a
driven `DrivableCar` again before it can be seen or touched. A's help would be `car.Sleep(bool)`: wheels and body off,
a kinematic transform. It is proposed only if the numbers say so.

## 6. Integration call lines for A (when A takes F's lane into the scene)

In `FPSKitKesarMain`, after the starter car is made:

```csharp
FPSKit.EditorTools.FPSKitKesarTraffic.AddToScene(cars /* the "Cars" holder */, src /* G2 source for ground heights */);
```

It adds two inactive pools under `Cars` (`Traffic pool`, `Parked pool`), with a mix of the six bodies made by
`MakeDrivable` and `MakeRightHandDrive`, plus a `KesarTrafficDirector` and a `KesarParkingDirector` on a `Traffic`
object. Pool sizes come from `Resources/KesarTraffic.json` (the High cap), so a tier change needs no rebuild.

In `FPSKitBatch` (headless check, no scene, seconds):

```csharp
/// <summary>Lane F: traffic and parking data and logic (no scene). Report Build/Kesar/kesar-traffic.txt.</summary>
public static void VerifyKesarTraffic() => Exit(FPSKitKesarTraffic.Verify());
```

## 7. Questions for A (answers change only the wrappers)

1. Are `Extend` and `StopLine` (items 1-2) acceptable in `KesarCarBrain`, or should F keep its wrappers?
2. Is `MakeDrivable` at build time (pooled, inactive) acceptable, or does A want a runtime factory?
3. The home bay is computed in `HomeBay` at build time. F reproduces it in data (`PKB-HOME`, from the same rule data and
   the same zebra rule). May F read the built car's position at run time instead (item 3), so the two never drift?
