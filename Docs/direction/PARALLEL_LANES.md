# Parallel lanes (Ishaan 2026-12-24)

Approved by Ishaan 2026-12-24: independent components from later milestones may be built before the earlier play-tests;
each feature still needs its play-test before final integration and acceptance. A Studio test for one feature must not
pause unrelated work. Supersedes the lane letters in WORKSTREAMS.md (old B = atmosphere is now C, old C = population is now B).

## Lanes, owners and files (new files only, unless the owner is named)

- **A, vehicle and action integration** (session "Kesar open world arena prototype"): everything it owned before
  (KesarPlayer, KesarInteract, KesarJobs, KesarUI, KesarSave*, KesarCredits, KesarVehicles, KesarCarBrain, the car,
  FPSKitKesarMain, FPSKitKesar.cs, FPSKitBatch.cs, kesar-save.sh, WorldSettings.json except the people block, the Studio
  queue, scene rebuilds, builds, pushes). Delivers PT-1a, then PT-1b. Every other lane hands it call lines or patches.
- **B, population** (keeper helper, worktree agent-a32f623ff457d5091): KesarPeople*, KesarCitizen, KesarWalkGraph,
  FPSKitKesarPeople*, FPSKitKesarWalkers*, FPSKitKesarContactTest, the WorldSettings "people" block.
- **C, atmosphere** (keeper helper, worktree agent-a10ceea766e366453): KesarSky, KesarDust, KesarWeather,
  AtmosphericVisibility, Assets/Shaders/Atmosphere, DustySky.shader, KesarWeather.json, FPSKitKesarSky, Tools/kesar-look-preview.sh,
  Docs/direction/b/.
- **D, map and navigation** (lane-d-map): KesarMap*, KesarRoute*, KesarNav*, FPSKitKesarMap*, Resources/KesarMap*.json,
  Docs/direction/d/. Reads frozen M4 data, KesarRoads.json and the existing Minimap/MinimapMarker (not edited).
- **E1, objects** (lane-e1-objects): KesarObject*, KesarGrab*, KesarContainer*, KesarStorage*, FPSKitKesarObjects*,
  Resources/KesarObjects*.json, Docs/direction/e1/. PropInteractor, PropWorld, PhysicsProp, LooseProp and the Patel
  prototypes are read, never edited.
- **E2, economy** (lane-e2-economy): KesarMoney*, KesarCurrency*, KesarWalletV2*, FPSKitKesarMoney*,
  Resources/KesarCurrencies.json, Docs/direction/e2/. Wallet.cs and KesarCredits.cs untouched.
- **F, parked cars and traffic** (lane-f-traffic): KesarTraffic*, KesarParking*, FPSKitKesarTraffic*,
  Resources/KesarParking*.json, Resources/KesarTraffic*.json, Docs/direction/f/. Uses lane A's KesarVehicles and the car
  through an interface agreed with A; never edits KesarCarBrain, KesarVehicles or the desert TrafficCar/TrafficDirector.
- **G, combat and health** (lane-g-combat): KesarCombat*, KesarHit*, KesarDefeat*, FPSKitKesarCombat*,
  Resources/KesarCombat*.json, Docs/direction/g/. Health.cs and anything lane A already built for M1 are read first; the
  split is agreed with A through the keeper before code that overlaps.
- **H, indoor citizens and households** (lane-h-indoor): KesarAnchor*, KesarHome*, KesarSchedule*, KesarIndoor*,
  FPSKitKesarAnchors*, Resources/KesarAnchors*.json, Resources/KesarSchedules*.json, Docs/direction/h/. Approved Blender
  sources untouched. The LIFE-008 revision goes to the keeper.
- **I, independent QA** (lane-i-qa): Docs/direction/qa/ only. Reads every lane; writes no feature code.
- **Art agents 3-8** (keeper helpers, main checkout, each only in its own approval folder; briefs in
  Docs/direction/art/AGENT_BRIEFS_2026-12-24.md): 3 streetlights EnvironmentApproval/KesarStreetlights_v1; 4 clothing
  CharacterApproval/KesarWardrobe_v1; 5 household props BuildingApproval/KesarHouseholdProps_v1; 6 retail props
  BuildingApproval/KesarRetailProps_v1; 7 basketball BuildingApproval/KesarBasketball_v1; 8 gaming club
  BuildingApproval/KesarGamingClub_v1. Assets and specifications only: lighting behaviour and placement stay lane C's,
  object and anchor code E1's and H's, products and prices E1's and E2's. No Blender until Ishaan says where it may run.
- **Folder names:** population's notes are in Docs/direction/c/ and atmosphere's in Docs/direction/b/ (from the old letters).
- **Keeper** (this session): the rule catalogue, DECISIONS.md, this file, merges of B to I into the shared branch.

## Working rules

- Each lane works only in its own worktree (sparse: scripts, data, docs, tools; no art folders), commits there, never pushes.
- Library is a symlink to the main checkout's Library (excluded from git). Never `git add -A`; add files by name.
- Local checks only: `TMPDIR=<lane scratch> flock /tmp/kesar-quick-compile.lock Tools/quick-compile.sh --editor`
  (one compile at a time on the laptop) and `python3 Tools/check-game-rules.py`. No Unity, Blender, game or benchmark.
- Shared files have one owner (above). A lane that needs a change there writes the exact patch or call line in its report.
- Each lane keeps `Docs/direction/<lane>/PROGRESS.md`: done, in progress, ready for Studio, the Studio steps with PASS lines.
- Tests: 1 compile and static checks (lane), 2 focused checks (one Studio batch for several lanes), 3 combined integration,
  4 full regression at milestones or overnight. The cheapest relevant test first; no 2-hour regression for a small fix
  unless the risk needs it; no rebuild of unchanged content. A failing lane is removed from the batch and the real
  candidate is retested. Acceptance criteria are never weakened. Previous playable builds are kept.
- After several correction rounds on one problem, report its cause, impact and alternatives instead of another round.
