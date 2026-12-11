# Rules: per-arena builders, desert light and the realism audit

Read the arena's section before changing its builder. The arenas are kept as districts and regression grounds
(Desert Outpost -> Kesar, Industrial -> Tovan, Snowbound -> Himra, Rooftop -> Aroha, Fairground -> Luma).
Moved verbatim from CLAUDE.md on 2026-12-06 (CLAUDE.md keeps a pointer and the core rule). The history
behind each rule is in `Docs/DESIGN_NOTES.md` under the section named in the rule.

- Industrial: nothing glossy (`Matte`), every walkway has stairs at both ends, walled yards
  have two gates on two sides. Park: everything walkable is the terrain.
- Fairground (`parkZone`) is a **fixed plan** (`PlanFairground`, `FPSKitFairgroundPlan.cs`): sites, walkways
  and plazas have set coordinates; nothing is random-placed. Walkways are paving paint (clockwise-from-above
  winding; the first version was upside-down and invisible). Ground is gently rolling (`duneHeight` 2.6).
  Raised walkable decks are real: hall gallery + stage, coaster station, carousel/bandstand floors, haunted
  balcony, big-top seating, bridge, container lookouts. Each is solid with **flush** stairs (`FgStair`, rise
  0.22) and must not share a plane with a `NoStanding` mesh or sit behind a lip. `VerifyReach`
  (`CheckFairgroundDecks`) proves each is baked and connected; add a new deck's collider name to its list.
  Every attraction/shop door is an `Entrance(...)` in the plan; `CheckWalkwayGraph` and
  `VerifyWalkways` fail if the paving is not one network or a door has none. Anything placed late (clutter, trees) must clear `Keep()` circles, `_fgRoutes` and `SpotEmpty`. Every
  building/tent needs 2+ openings of 2.6m+. Trunks 2.8m apart, fixed tree budget (300). Glow is emissive.
- Rooftop (`rooftopZone`) is a city district (`FPSKitCity*.cs`, `Docs/DESIGN_NOTES.md` "Night Rooftop is a city district"): every building shell needs a
  `NoEnter` volume (a closed box bakes an inside), fire-escape lanes stay 2.2 m wide, every walkable roof keeps two escapes, emissive materials need
  `RealtimeEmissive`. Check with `Tools > MiniFPS > Rooftop > Check Reach` after any change.
- Desert Outpost is a **town** (`desertTownZone`, `FPSKitTown*.cs`, `Docs/DESIGN_NOTES.md` "The desert is a town"): a fixed plan
  (axis-aligned roads, one roundabout), a real `Terrain` whose heights are `_ground`, roads draped on `_townBase` over terrain sunk 18 cm,
  every mesh through `TownMesh` (world-metre UVs, winding from a stated normal). Interiors cut the outer wall's recorded openings; solid masses
  and hollow walls get Not Walkable volumes; outside stairs are planned before walls (parapet gap). Poly Haven props (CC0, `Assets/ThirdParty/PolyHaven`,
  `Tools/polyhaven`) are stood upright and LOD-culled by `FPSKitTownAssets`; never place the 200k+ triangle plant scans. Signs come from
  `Tools/town/make_signs.py` (real Arabic via raqm). The bake ends with `SealTownIslands` (every navmesh piece not joined to the start sealed, baked
  again). `NavMeshModifierVolume.center` defaults to (0,1,0): set it. `CalculatePath` gives up on long routes: prove reachability in short legs.
  Facades (`FPSKitTownFacade`): brick / limestone / plaster with real dressings; fine work in per-chunk `Detail_` meshes (no collider,
  out of the bake, LOD-culled); scene meshes compressed. Tile textures by the courses in them, tint = wanted colour / image mean.
  Memory: the editor was killed (earlyoom) at 6.6 GB playing it. Props collide on their coarsest LOD (convex if dense), parked cars are
  merged meshes (`ParkedCarPrefab`); measure with `FPSKitTownTest.Memory` and `/usr/bin/time -v` round VerifyDesertSpawns (now 4.0 GB peak).
  Check: `FPSKitBatch.VerifyTown` (famous locations reachable, no roof islands, life wired); `FPSKitTownTest.Probe` maps what fails.
  Light probes (`FPSKitTownProbes`) need the probes-only bake at save (`BakeTownProbes`: no lightmaps, sun Mixed/Baked Indirect);
  realtime reflection probes stay out of it (captured headless they drew everything flat white).
  Shops (`FPSKitTownShopfront`): storefront 0.35 m behind the piers, frames 5 cm out of glass/shutter, sign plates 10 cm off the
  wall under a hood, retail cornice, foundation course; `ShopFront` keeps the old draws from the building's random sequence (new
  choices from its own) so the town does not reshuffle. Cover outside shops (`SpinShopCover`) carries `CoverSpot` for EnemyBrain.
  Probe bake indirect is scaled (`TownProbeIndirect` 1.15 since the ground got its real albedo; it was 2.75) so people/cars get ~0.8 of the walls' sky ambient (VerifyTown checks the
  ratio); never judge a dark civilian by its material first. A building's shops share a `ShopLook` (layout-seeded).
  Walls vary per building (`FPSKitTownWalls`, layout-seeded); house interiors are `FPSKitTownInterior` + `FPSKitTownFurniture`
  (`Docs/DESIGN_NOTES.md` "Walls varied and weathered"): new randomness never draws from `b.rng` (replay the old draws when
  replacing code that did, or the town reshuffles). For the navmesh: doorways 1.8 m (1.5-1.6 m joins only sometimes), door
  leaves folded flat against a wall, nothing (plinth, kerb) across a threshold, stair foot 1.5 m in, stairwell cut from the
  first tread with < 2.45 m over its top, no floor or rug over the stairwell, furniture off the 1.4 m lanes to every doorway.
  Room marks sit at each room's way in; VerifyTown `CheckInteriors` wants 95% of rooms / 90% upstairs reached.
- Desert light (`Docs/DESIGN_NOTES.md` "Real light"): adaptive probe volumes on High/Medium (`FPSKitTownGI`, 3 m probes over the
  town, run after the classic probe bake in every desert build); bake the saved scene with `UNITY_GRAPHICS=1 Tools/unity-batch.sh
  FPSKitBatch.BakeDesertLight -force-vulkan` (APV cannot bake on OpenGL; the GPU lightmapper crashes on the Arc, so CPU, ~9 min).
  Low/phones/web keep classic probes (`FPSKitReducedCopy` reverts walls, bounce light, eye, indoor probes). Shadows to 150 m. SSAO is
  contact only (its reach made black corner smudges). The full scene has no "Bounce Light", sun shadows at 1, `EyeAdaptation`, and
  `IndoorReflections` (house and shop box probes with one warm cubemap: URP mirrors the sky indoors otherwise;
  URP fades a probe in from inside its box, so each box reaches 0.1 m past the room's surfaces; at most 40 on, nearest first). Judge with
  `FPSKitPlayerShots.BatchLightingTour -fpskitTag <name>` (switches: FPSKIT_TOUR_SSAO/BOUNCE/REFL/PROBES/INDOOR).

## Realism

- Judge realism by `FPSKitBatch.AuditRealism` (FPSKit > Realism > Audit Arena, `UNITY_GRAPHICS=1`, about 3 min): its
  measurements and its close-up, wireframe, texel and five-light evidence (`Docs/REALISM_AUDIT_<Arena>.md`,
  `Build/Realism/`), never a screenshot alone; unsure is UNCERTAIN, never fine (`Docs/DESIGN_NOTES.md` "The realism audit").
  Its walk (`WalkRoute`) is also the frame-time benchmark's (`WalkProbe`, `Tools/walk-bench.sh`). Every downloaded asset goes in `LICENSES.md`.
  A fix's before/after: `-fpskitRealismAlso "Name,Name"` forces those objects into the evidence. Brightness alone is not colour:
  natural materials must pass `NaturalChromaFloor` (a scan tinted into range was bright orange). Brighter surfaces change the
  bounce: after an albedo change re-bake and re-measure VerifyTown's probe ratio and the lighting tour.
