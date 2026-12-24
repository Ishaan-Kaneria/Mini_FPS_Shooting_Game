# Lane F: parked cars and civilian traffic — progress

Branch `lane/f-traffic`. Finished inline by the keeper session after the helper stopped at the usage limit (2026-12-24). New files only.

## State (written / compiled / Studio-tested / playable / approved)
- Written and compiled locally (runtime and editor, 0 errors): the data, the rules and the headless check below.
- Not built yet, waiting for lane A's answer to INTERFACE_WITH_A.md (relayed 2026-12-24, to answer after PT-1a): the traffic director
  and driver wrapper (KesarCarBrain through aiDriver), the parked-car director, the seated civilian drivers, the scene builder hook.
- Studio-tested: no. Playable: no. Approved by Ishaan: no. All counts are experimental (NPC-013's rule for people applies in spirit).

## What exists
- `Docs/direction/f/make_traffic_data.py` -> `Resources/KesarTrafficLanes.json` (G3a lane graph, car lanes, connectors, crossings, doors) and
  `Resources/KesarParking.json` (162 bays: 21 kerb on Station Road, 141 in lots; the ITEM-005 home bay as a keep-out only). Read-only on the frozen data.
- `Resources/KesarTraffic.json`: caps per tier, hour curve, class weights (bazaar 0: no AI traffic starts in the bazaars), spawn, recycle,
  junction and parking settings. Speed limits are never here: WORLD-010 through KesarRoads.
- `KesarTrafficData` (loading, lane graph, car-lane test: Car access and never pedestrian-only), `KesarTrafficRoutes` (routes on car lanes,
  no U-turns, left-hand lane choice before a turn, out of a blocked kerb lane), `KesarTrafficJunctions` (give-way: bigger street first, then
  the car on the right; queue order; patience and deadlock breaking), `KesarTrafficRules` (density by tier, hour and district; spawn never in
  view and never in front of the player; recycle never in view or while the player drives; bay clearance incl. owned vehicles).
- `Assets/Scripts/Editor/FPSKitKesarTraffic.cs`: KT-01..KT-18 -> `Build/Kesar/kesar-traffic.txt`.

## Studio step (edit mode, no scene, seconds)
`Tools/unity-batch.sh FPSKit.EditorTools.FPSKitKesarTraffic.Batch` — PASS: exit 0, line 1 "18 passed, 0 failed", every line PASS.
Optional line for lane A in FPSKitBatch: `public static void VerifyKesarTraffic() => FPSKitKesarTraffic.Batch();`

## Finding for Ishaan and lane A
- Vav Road has one lane each way. F's generator therefore refuses every kerb bay there (a parked car would block the only lane). The ITEM-005
  home bay (south kerb, facing west) stands in the westbound lane, and the gaming club's proposed visitor bay (`park.club.vav-s1`) would too.
  Today's brain only passes a still person, not a standing car (interface item 6). So when traffic runs on Vav Road, a westbound car would
  queue behind the player's parked car. Options: (1) lane A adds passing a standing car (TryPass for a parked car, oncoming lane clear);
  (2) no background traffic on Vav Road west of the lane mouth; (3) move the home bay. Recommended: (1); it is needed for any kerb parking
  on two-lane streets and for broken-down cars later.

## Open decisions (Ishaan)
- Traffic counts per tier (experimental until the Studio measures CPU per car).
- Bazaars: no AI traffic starts there (class weight 0); cars may still drive through when routed. Keep, or allow a few?
- The Vav Road finding above.

## Vav Road: decided 2026-12-24 (Ishaan): option 1
AI drivers safely pass a stationary vehicle when the opposing lane is clear, keeping pedestrian safety and left-hand traffic; his home bay
stays. Owner: lane A (KesarCarBrain.TryPass for a still `Driver.Parked` or stopped car; interface item 6), after PT-1a.
