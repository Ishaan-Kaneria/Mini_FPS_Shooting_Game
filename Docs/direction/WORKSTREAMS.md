# Parallel workstreams after PT-0 (2026-12-23)

Ishaan, after PT-0: "organise separate workstreams: A. M1 vehicle and action integration. B. M2 atmosphere, sky and world
lighting. C. M3 population investigation and benchmarking. Keep explicit file ownership ... One Studio job at a time."
Ownership agreed between the M0/M1 session (A) and the rules keeper (runs B and C as helpers). Nobody edits outside their list.

## A: vehicles and action, integration, the only Studio queue (session "Kesar open world arena prototype")
- Runtime: DrivableCar, VehicleDriver, CarAudio, CarLook, CarDents, CarGlass, CarObstacles, CarWreck, VehicleStrike; new
  Kesar*Car* / KesarDrive*; KesarPlayer, KesarWorld, KesarInteract, KesarJobs, KesarSave, KesarSaveStage, KesarClock,
  KesarAudio, SaveV2*, GameInput, ControlSettings, WorldStreamer.
- Editor: FPSKitKesarMain.cs, FPSKitKesar.cs, FPSKitBatch.cs (B and C ask A for batch entries), FPSKitKesarSaveTest.cs.
- Tools: kesar-play.sh, Tools/Cloud/remote/kesar-save.sh.
- Read-only until M4/M6: TrafficCar, TrafficDirector, PoliceDirector, WantedLevel.
- Runs every Studio job and every build, one at a time; regenerates the Kesar scenes and tiles.

## B: atmosphere, sky and world lighting (keeper helper)
- Runtime: AtmosphericVisibility.cs; new KesarSky.cs (sun, moon, sky, ambient from `KesarClock.Instance.HourOfDay` only,
  never a second clock), KesarDust.cs, KesarWeather.cs; Assets/Shaders/Atmosphere/*, Assets/Shaders/World/DustySky.shader.
- Data: new Resources/KesarWeather.json (presets). WorldSettings.json: read only; any AtmosphericVisibility key it must edit
  is named to A first.
- Editor: new FPSKitKesarSky.cs (light, sky, haze, streetlight placement); A adds the call lines in FPSKitKesarMain's
  "light" and "haze" sections. Lamp models stay in ConceptApproval until approved.

## C: population investigation and benchmark (keeper helper)
- Runtime: KesarPeople.cs, KesarCitizen.cs, KesarPeopleContact.cs, KesarPeopleStage.cs, KesarWalkGraph.cs.
- Editor: FPSKitKesarPeople.cs, FPSKitKesarPeopleCost.cs, FPSKitKesarWalkers*.cs, FPSKitKesarContactTest.cs.
- WorldSettings.json: the "people" block only. Never the approved counts 8/16/24 or the bazaar minimums without his
  approval; 32/48/64 only through the stage's CountOverride.

## Shared, edited by nobody but A
Generated Kesar scenes and tiles, WorldPlan/*, designs.json, the frozen buildings and M4 placements.

## How B and C work
Each works in its own git worktree, commits there, and stops at "ready for a Studio round" with a file list and the steps.
The keeper checks ownership, merges into claude/gifted-lamport-ho6dv7, and hands the steps to A, who runs one job at a
time and reports logs back. Performance numbers come from A's combined round. No Unity, Blender, game or benchmark on his
laptop; screenshots for visual approval need his permission (A asks him).
