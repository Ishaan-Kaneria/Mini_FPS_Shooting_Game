# Family-home parking near Desai ni Pol

**Decided 2026-12-24 (Ishaan): option 1, Vav Road at the north end. The car is his own starter vehicle (ITEM-005),
and its last parked place is kept between sessions (ITEM-006).** Not built yet; lane A builds it.

Asked by Ishaan 2026-12-24: plan a convenient parking spot for the family home near the entrance to Desai ni Pol,
outside the pedestrian-only street (WORLD-010). Existing plots are not changed without his approval. Nothing here is
built yet; lane A builds the approved option.

## Facts (from WorldPlan/export/m4_map.json and Assets/Resources/KesarRoads.json)

- Desai ni Pol (`st.pol-lane`, pedestrian_only, 6 m) runs north-south at x -4288 from z 1238 (Kansara Pol lane) to
  z 1468 (Vav Road). The known gate is at the south end, -4288,1246.
- The family home is SLT-000003 at -4275,1376; its door is at -4285,1376.
- Both sides of the pol are lined with plots (SLT-000280..303), so there is no space inside it, and none may be taken.
- Kansara Pol lane (`st.kansara`, old_city_lane, 7 m, 15 km/h) has row houses on its south side (SLT-000317..319).
- Vav Road (`st.vav`, residential, 12 m, 25 km/h) has a house at -4317,1451.5 (SLT-000480) and arcades on its north
  side (SLT-001153/1154).

## Options

1. **Vav Road, at the north end of the pol (recommended if that end is open to walkers).** A kerb bay on the
   south side of Vav Road, just east or west of x -4288. About 92 m walk to the door. The road is 12 m, so a parked
   car leaves about 9.5 m for traffic. To check first: whether the north end of the pol is walkable (an open end or a
   gate), and that the bay does not cover a plot entrance or the arcade frontage.
2. **Kansara Pol lane, beside the south gate.** A kerb bay on the north side of the lane, next to -4288,1238. About
   138 m walk to the door, through the known gate. The lane is only 7 m, so a parked car leaves about 4.5 m: one car
   at a time, and walkers squeeze past. It must not block the gate or the row houses' doors.

Both are road-edge bays only: no change to road geometry, the road hierarchy, plots or placement ids. The bay is data
(a named parking point with a position, a heading and a car-length box), so it can be moved later.

## North end checked (lane A, 2026-12-24, from Build/WorldGen/g3a/g3a-dump.json, nothing run)

- The north end is open to walkers. The pol's shared lane (RD-000049, 6 m, step-free) reaches z 1463.2 and joins
  Vav Road's south footway at a raised lane mouth (continuous footway, step-free). The only gate is the south one.
- Two zebras cross Vav Road at the mouth: RD-000045:X05 at x -4293.5 and X06 at x -4282.5.
- Doors near the mouth: SLT-001154 E1 (-4279,1474) and E2 (-4286.8,1474) on Vav's north side.
- So option 1 works: a south-kerb bay on Vav Road a little east of x -4282.5 or west of x -4293.5, clear of the
  lane mouth, both zebras and those doors. The built scene at that corner has not been looked at in a render yet.

## Decided

- Option 1. The player's own starter vehicle, free, permanent vehicle id, one copy only; last valid parked place
  kept; recovered to this bay only if the saved place is genuinely invalid; personal marker on the M2 maps.
