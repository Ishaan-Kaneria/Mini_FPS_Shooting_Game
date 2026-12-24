# Lane D: minimap, city map and navigation (M2) — progress

Owner: lane D (finished inline by the keeper session after the helper stopped at the usage limit, 2026-12-24). Branch `lane/d-map`.
Isolated: new files only; nothing is wired into the Kesar scene until lane A applies the patches below after PT-1a.

## State (written / compiled / Studio-tested / playable / approved)
- Written and compiled locally (quick compile, runtime and editor, 0 errors): everything below.
- Studio-tested: not yet. Playable: not yet (needs lane A's two patches). Approved by Ishaan: no (visual style is data, pending his look).

## What exists
- `Tools/kesar-map-export.py` -> `Assets/Resources/KesarMap.json` (298 KB; 11 streets, 149 lanes, 1042 slots, 50 crossings, 17 gates) from the frozen M4
  files and the WORLD-010 classes, read only. `--check` says if it is stale. Plain Python, seconds, no Unity.
- `Assets/Resources/KesarMapConfig.json`: colours, fonts, sizes, zoom, routing knobs, places to mark (home, police station, stepwell, two ghats; the
  job shops come from KesarJobs.json). Style is data until his visual approval.
- `KesarMapData` (loading), `KesarRouteGraph` (A* on the driving network from KesarRoads, Desai ni Pol never added; walking on the citizens' graph or
  the map data), `KesarRouteTracker` (wrong turn -> plan again; walk/drive change -> plan again; arrival), `KesarNavigator` (player pose in true
  coordinates, destination = waypoint or the job's target, ITEM-005 car by its name tag), `KesarMapGraphic`/`KesarMapDrawing` (vector UI meshes,
  cut into 192 m squares; no camera), `KesarMapLayout` (desktop and handset layouts, handset in millimetres), `KesarMapView` (shared arithmetic,
  markers, fonts from config, `KesarMapRig.Ensure`), `KesarMinimap` (top right, heading up by default, zooms out with speed in a car, car and
  destination held at the edge), `KesarCityMap` (full screen, north up by default, zoom, pan, centre, waypoint by click or tap, place picking,
  street names, legend, orientation toggles for both maps).
- `Assets/Scripts/Editor/FPSKitKesarMap.cs`: headless check KM-01..KM-18 -> `Build/Kesar/kesar-map.txt`.

## Studio steps (one job, edit mode, no scene, a few seconds)
1. `Tools/unity-batch.sh FPSKit.EditorTools.FPSKitKesarMap.Batch`
   PASS: exit 0 and line 1 of `Build/Kesar/kesar-map.txt` reads "N passed, 0 failed" with every line PASS (KM-15 appears once per screen: 6 lines).
   It covers: data up to date with the frozen files (KM-01..03); driving network one piece without Desai ni Pol, walking network with it (KM-04..05);
   places (KM-06); home to Patel Kirana walking (within 35 % of the M4 route's 333.6 m) and driving (never through Desai ni Pol) (KM-07..08); every
   pair of marked places by car (KM-09); wrong-turn recalculation, mode change, arrival (KM-10..12); the ITEM-005 marker and its arithmetic, duplicate
   detection (KM-13..14); layouts at three desktop and three phone sizes (KM-15); drawing size, route line, style data (KM-16..18).
2. Optional line for lane A in FPSKitBatch: `public static void VerifyKesarMap() => FPSKitKesarMap.Batch();`

## Patches for lane A (after PT-1a, not before)
1. Rig: in `KesarWorld` where the Kesar runtime starts (next to `AddComponent<KesarJobs>()`, line ~64): `KesarMapRig.Ensure(transform);`
2. Input (`GameInput.cs`, `ControlSettings.cs`, `KesarPlayer.cs`; new action at the END of `GameAction`, so stored numbers keep their meaning):
   - `public enum GameAction { ..., Horn, Map }`
   - `ControlSettings`: `[Tooltip("Kesar only: the city map (lane D). None in the main game; Kesar's own copy sets M.")] public KeyCode map = KeyCode.None;`
   - `GameInput` key list: `Key(GameAction.Map, c.map);` and a pad binding (proposal: View/Select button; `InputPrompts.PadGlyph` updated to match).
   - `KesarPlayer` Kesar profile line 41: add `c.map = KeyCode.M;`; in Update: `if (GameInput.Pressed(GameAction.Map, controls)) KesarCityMap.Instance?.Toggle();`
   - While `KesarCityMap.IsOpen`: unlock and show the cursor, no mouse look or firing, Escape/B closes the map first (one press, one thing), and pass
     movement to `KesarCityMap.Instance.Pan(move, Time.unscaledDeltaTime)`. The map itself reads no keys.
   - Touch: a MAP button in the HUD calling `Toggle()` (lane A's touch layout).
3. ITEM-006 later: set `KesarNavigator.PersonalVehicleProvider` to the owned vehicle by its permanent id; the name tag stays as the fallback.

## Open decisions (Ishaan)
- The map's visual style (colours, fonts, sizes in KesarMapConfig.json) waits for his look; the HUD and map style decision is still open.
- Whether the world keeps running while the city map is open (proposal: it does; lane A decides the pause rule with him).
- Pad button for the map (proposal: View/Select).

## Risks
- Nothing has run in Unity yet; the drawing and screens are only compiled. KM-07's 35 % band against RTE-000002 is a guess at how far the
  map-data walking network differs from the M4 route; if it fails, read the reported lengths before changing anything.
- The walking route uses the citizens' graph when a scene has one and the map data otherwise; the check tests the map-data network only.
- Two full copies of the static drawing (minimap and city map); the city map's is built only the first time it opens.

## Required before final approval (Ishaan 2026-12-24), for the coming Studio batch where practical
1. Pedestrian-only destination: drive to suitable legal parking, then walking directions after leaving the car.
2. Delivery objectives through navigation, to the correct building entrance.
3. Configurable map icons: future businesses, police, hospitals, activities, owned vehicles, properties.
4. Accessible, closed and coming-soon plots clearly distinguished.
5. Correct across tile streaming, origin shifts, entering and leaving vehicles (checks).
6. Measured in Studio: map CPU time, allocations, route calculation cost.
7. Fonts, colours, icons and HUD layout configurable (data).

## 2026-12-24: requirements before final approval, written (compiled, not run)
- Pedestrian-only destinations: `KesarNavigator.ParkingFor` drives to legal parking (configured spots serving that street first, then the
  nearest configured spot or lane F bay within `park_search_m`, else the nearest road point, named as such); the minimap says "Park at X,
  then walk", at the spot "Park here, then walk to Y", and once out of the car the walking route continues to the door. Home's spot is
  his Vav Road bay (`parking` in KesarMapConfig.json). KM-19.
- Deliveries: the job's own hand-over point at that building's M4 entrance is the destination (all 10 ends checked). KM-20.
- Icons: `icons` in KesarMapConfig.json per kind (home, shop, business, police, hospital, activity, landmark, owned_vehicle, property,
  parking, destination): glyph, colour name, size. KM-21.
- Plot states: open to the player / closed / coming soon / other, each its own colour and in the legend (`status` rules are data). KM-22.
- Streaming, origin shifts, car in/out: positions are true metres via WorldStreamer.ToTrue; no scene references; six mode changes. KM-23.
- Cost: route plan and route-follow time and allocation, written to Build/Kesar/kesar-map-cost.txt (the in-scene frame cost needs the rig
  wired by lane A and is measured on the Studio then). KM-24.
- Fonts, colours, icons and layout stay data (KM-18, KM-21, KM-15). The same Studio step runs KM-01..KM-24.
