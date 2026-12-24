# Kesar streetlights v1: mounting specification (how the assets meet the placement data)

Status: specification, 2026-12-24. Read-only sources: `Assets/Resources/KesarWeather.json` `night_lights` (provisional),
the generator `FPSKitKesar.PlanLamps` in `Assets/Scripts/Editor/FPSKitKesarSky.cs` (lines 288-350) and its ledger
format (`Lamp`: `id, cls, street, side, fitting, x, z, height_m, pool_radius_m`). The ledger file
`Docs/direction/b/streetlights_provisional.json` does not exist yet (the generator has not been run), so this is
matched against the code, not against a generated file. This lane changes none of them; anything that needs a change
on the placement side is listed in section 5 as a request.

## 1. Which asset each ledger class takes

| Ledger `cls` | `fitting` | Ledger `height_m` | Asset | Asset height that matches `height_m` | Pool (ledger) |
|---|---|---:|---|---|---:|
| `arterial` | pole | 9.0 | `LMP-MAIN-01` | pole top 9.00 (overall 9.70 with the chhatri finial) | 14 |
| `collector` | pole | 8.0 | `LMP-MAIN-02` | pole top 8.00 (overall 8.70) | 12 |
| `street` | pole | 7.0 | `LMP-RES-01` | pole top 7.00 (overall 7.18) | 10 |
| `lane` | bracket | 5.0 | `LMP-BAZ-01` | wall-plate centre 5.00; lantern centre 4.72 (concept "4.75 m to the lantern") | 7 |
| `gali` | wall | 3.5 | `LMP-WALL-01` | emitter 3.50 | 5 |
| `gate` | wall | 4.0 | `LMP-WALL-02` | emitter 4.00 (same mesh raised 0.50 m) | 5 |
| `chowk` | pole | 6.0 | **none in types 1-4** | see section 5 | 8 |

`height_m` is read as the **nominal pole height** for poles and as the **mount height** for wall fittings. A placer
should pick the asset by `cls`, never scale an asset to a height (scaling would change the plinth, the door and the
bolts, and break instancing).

## 2. Poles (`LMP-MAIN-01/02`, `LMP-RES-01`)

- **Position.** Ledger `x, z` = pole centre = asset pivot. The generator puts it on the footway, 0.5 m behind the kerb
  face (`side * (wd/2 - fw + 0.5)`). The pivot's height is the **footway's top surface** there (G3a footways sit
  +19 cm over the terrain; ask the street surface, not `GroundHeightAt`, or the plinth sinks 15 cm).
- **Facing.** Asset +Z must point from the pole **towards the street centreline**, perpendicular to the street at that
  point. In the generator's terms: lamp at `at + n * off` with `n = (-u.y, u.x)` and `side = +1` for "left"; facing is
  `-sign(side) * n`. The ledger has **no yaw field**, so the placer derives it from `street` + `side` (request R1).
- **Footprint and clear walk.** Plinth half-width 0.45 m (main) and 0.40 m (residential): both fit inside the 0.5 m kerb
  offset with 5-10 cm to spare. Clear walking width behind: arterial 2.55 m, collector 2.05 m, street 1.60 m (the
  concept's minimum is 1.5 m).
- **Over the road.** Head centre over the carriageway: main 1.40 m (1.90 - 0.5), residential 0.50 m. Lowest part over
  the carriageway: main head bottom 8.62 m, residential shade rim 6.68 m.
- **Slope.** The pivot stays level (rotation about Y only). On a footway cross-fall or a slope up to the 26 degree
  terrain cap, the plinth's lowest tier is 0.30 m (main) / 0.12 m (residential) tall: the placer may sink the pivot up to
  0.10 m below the highest footway point under the plinth so no edge floats. Ramps and kerb corners are already keep-out
  zones in the generator (zebras, lane mouths, doorways).
- **Keep-outs the asset relies on** (generator constants, `night_lights`): `door_clear_m` 2.0, `zebra_clear_m` 4.0,
  `mouth_clear_m` 2.0, `lamp_gap_m` 3.0, `bay_clear_m` 6.0 and `keep_clear`. The plinth (0.90 m) is well inside all of them.
- **Maintenance side.** The door and the id plate face -Z (the footway), so they read from the pavement.

## 3. Wall fittings (`LMP-BAZ-01`, `LMP-WALL-01/02`)

- **Position.** The generator puts bazaar brackets 0.15 m and gali lamps 0.10 m **inside the lane** from its edge
  (`wd/2 - 0.15`, `wd/2 - 0.1`), because a point on the slot is refused (`on plot`). The asset's pivot is on the **wall
  plane** (the back face of the wall plate) at the ground. So the placer moves the pivot back along -Z by 0.15 m
  (bazaar) or 0.10 m (gali), onto the slot edge, or better, onto the building's real wall face found by the design's
  contract (WORLD-001, WORLD-005: attach to the outside of the design, never its inside) (request R2).
- **Facing.** +Z = away from the wall, perpendicular to the slot edge (towards the lane centreline): same rule as poles.
- **Height.** Pivot at the ground at the foot of the wall; the fixture is modelled at its design height. Gate lamps use
  `LMP-WALL-02` (raised 0.50 m inside the prefab). A placer lift other than this is allowed only within
  `fixture_offset_y_m` in the manifest (bazaar 0 to +0.30 m; wall 0 to +0.50 m), to clear a sign or a door head on an
  awkward facade.
- **A wall must be there.** The plate needs solid wall over its full outline: bazaar 0.25 x 1.20 m at 4.40-5.60 m, wall
  lamp 0.36 x 0.90 m at 3.05-3.95 m. A slot edge with no building that tall (an open plot, a single-storey shed, a
  gap between buildings) cannot take a bracket: the placer should skip it with a reason, as the generator's `skipped`
  list does (request R3).
- **Clear zones on the facade.** Bazaar: lantern bottom 4.50 m, above the shutter, awning and sign zone (to 4.20 m).
  Wall lamp: bottom of the corbels 3.03 m, above door heads (2.40 m). Neither may sit over a door's swing or a balcony
  (the `doorway` 2 m keep-out covers doors at ground; upper-floor balconies are not in the plan data).
- **Breakable.** Not in v1: fixed to the wall.

## 4. Light attachment (all types)

- `EMIT_Main` is where a pooled real light is put (`LampSet` / `LightBudget` move a few lights between lamps), with its
  local +Z as the spot direction. No `Light` component is in any asset or prefab.
- Directions: poles and the bazaar lantern straight down (full cut-off, "every head is shielded"); the jharokha 20
  degrees out from straight down, towards the gali.
- `GLOW_Main` is the glow card centre; `POOL_Main` the ground pool centre. Radii, intensity, colour, on/off hours and
  the switch delay come from `night_lights` per class, never from the asset.
- The emissive lens is its own material on every LOD, so the head glows at any distance; the shader and its clock
  global are the Unity/atmosphere lanes'.

## 5. Requests to the placement owner (lane B) and questions

- **R1 yaw.** Add a yaw (or a facing vector) to each ledger lamp, or confirm the placer derives it from `street` and `side`.
- **R2 wall plane.** For `bracket` and `wall` fittings, store the wall-face point (or the offset back to it) so the
  pivot lands on the wall, not 0.10-0.15 m in front of it.
- **R3 wall check.** Skip a bracket where no wall reaches the plate's top (5.60 m bazaar, 3.95 m wall lamp).
- **R4 chowk.** The ledger's chowk is a 6.0 m pole (pool 8 m); the concept puts one or two jharokha wall lamps at each
  chowk. Options: (a) a jharokha on a chowk corner wall (`LMP-WALL-01`, no new model); (b) type 6, the kalash post
  (4.5 m in the concept) at 6.0 m; (c) a residential pole. Until chosen, chowks have no asset.
- **R5 spacing.** The concept sheet says 35 m for residential streets; `night_lights` says 30 m. Placement data, not
  this lane's: noted only.
- **R7 gates.** `PlanLamps` puts one `gate` lamp at the gate's centre point (`One("gate", ...)`), which is in the
  passage, not on a wall. The concept wants a **pair**, one on each gate pier. The placer needs the two pier faces
  (from the gate's geometry) and places `LMP-WALL-02` on each, facing out of the gate; `ledger_to_pivot_m` is not
  meaningful for gates and is left at zero in the manifest.
- **R6 lane height.** Concept 4.75 m to the lantern; ledger 5.0 m. Reconciled by reading 5.0 as the plate centre
  (section 1). If lane B meant the lantern at 5.0 m, the bracket rises 0.25 m inside its allowed lift.
