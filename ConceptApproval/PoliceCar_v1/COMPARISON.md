# Police base vehicle: comparison (concept, 2026-12-23)

**Concept only. Nothing here is approved.** This is the comparison sheet asked for in ROADMAP_V2 section 16 (his decision 8:
"Do not permanently select the Mira yet ... Show me the comparison before final selection"). Ishaan chooses.

Sources: `VehicleApproval/KesarVehicles_v1` (README, Exterior_v2, Damage_v3 and Coachwork_v4 READMEs, `*.txt`,
`*_checks.txt`, `*_fit.txt`, `audit.log`); `Docs/direction/audit/VEHICLES_COMBAT_POLICE.md` section 8;
`Docs/rules/VEHICLES_AND_GLASS.md`; `Docs/DESERT_VEHICLES.md`; `Docs/DESIGN_NOTES.md` "Cars of our own"; `LICENSES.md`;
`Docs/ASSET_OPTIMIZATION.md`; ROADMAP_V2 section 20 (tier budgets); WORLD-008 (left-hand traffic, so right-hand-drive cars);
the Crime-Data Station identity (`BuildingApproval/KesarCrimeDataStation_v1/REPORTS/PHASE1_PROPOSAL.md:287-289`,
`Tools/blender/crime_station_textures.py`); the runtime code `PoliceDirector.cs`, `TrafficDirector.cs`, `TrafficCar.cs`,
`DrivableCar.cs`, `CarLook.cs`.

**New numbers in this sheet.** The six project cars and the three store-pack cars had no per-LOD counts on record. I read
them with two read-only headless Blender FBX imports (`Tools/blender-batch.sh`, heat guard on, nothing saved, no render).
Mira and Rivan figures are the review's own. **None of these are draw calls measured in Unity.** "Mesh/material pieces" is
the count of separate renderer/submesh pairs at full detail, the upper bound on draw calls before any batching.

## Reference budget (ROADMAP_V2 section 20, Low tier)

Low: 30 fps, 150 draw calls, 150k triangles on screen. Police cars in a pursuit: 1 on Low, 2 on Medium, 3 on High.
Vehicle textures: 512-1024 (ASSET_OPTIMIZATION). So one full-detail police car on Low uses this much of the frame:

| Car | LOD0 triangles | Share of Low's 150k | Pieces at LOD0 | Share of Low's 150 draw calls |
|---|---:|---:|---:|---:|
| Mira (Coachwork 04) | 37,896 | 25% | 75 | 50% (before merging) |
| Rivan (Coachwork 04) | 39,532 | 26% | 75 | 50% (before merging) |
| Project Saloon | 55,840 | 37% | 31 | 21% |
| RMCar26, variant A | about 55,000 (estimate, see table) | about 37% | over 60 renderers in the prefab | over 40% |

## The table

Legend: **Y** has it, **P** partly, **N** no, **?** not confirmed (UNCERTAIN).

| # | Car | Kind | Approval (where recorded) | Licence | Triangles LOD0 / LOD1 / LOD2 / LOD3 | Materials; pieces at LOD0 | Textures | Interior | Opening doors | Seats marked | Drive side | Markers (eye, entry/exit, boot) | Light-bar roof | Fit with DrivableCar / TrafficCar / CarLook |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| 1 | **Mira** (Chevrolet-inspired: README cites Cruze exterior and Cruze RHD cockpit photos) | Family saloon, 4.72 m, 2.68 m wheelbase | **Proposed only.** Review copy, untracked, another session's (`VehicleApproval/KesarVehicles_v1`, 4 rounds to Coachwork 04, 2026-12-18). No approval in DECISIONS, STATUS or memory. The audit recommended it (`VEHICLES_COMBAT_POLICE.md` section 8); ROADMAP_V2 section 16 says "Mira isn't picked". | Own work, derived from `Tools/blender/make_cars.py` and the project atlas; no pack geometry; fictional emblem, KS plates | 37,896 / 11,332 / 3,268 / 1,142 (cabin 11,900 of LOD0) | 3 roles (Paint, Glass, shared atlas); **75** at LOD0, 2 per lower LOD | One shared 1024 atlas (about 1.33 MiB ETC2, 0.60 MiB ASTC 6x6) | **Y, best of all.** Contoured dash, labelled dials, nav screen, seat shells with pockets, door speakers and switches, three-pedal manual | **Y** all four, plus bonnet and boot, hinged (inspection poses, no stops) | **Y** Driver, Passenger_Front, Passenger_Rear x3 (5 seats) | **Right-hand drive** (matches WORLD-008) | **Y** Seat_Eye, Grip, Foot, Brake, Entry/Exit per door, BootStorage, Engine, Exhaust, CentreOfMass, roof and lower collider guides | Y: flat roof, roof collider guide at 1.38 m | Same family of names as the project cars (Door_*, Wheel_*, SteerWheel, Needle_*, Seat_Eye, Grip_*). Needs: axis change, LODGroup, readable meshes for CarDents, two-sided glass, and RHD changes in code (see Risks). Damage shape keys must not double up with CarDents. |
| 2 | **Rivan** (BMW-inspired: README cites G20 front and 330i cabin photos; the README itself never says "BMW") | Lower sport saloon, 2.88 m wheelbase, 225 mm tyres | Proposed only, same folder and status as Mira | As Mira | 39,532 / 11,572 / 3,360 / 1,175 (cabin 11,852) | As Mira (75) | As Mira (shared atlas) | **Y**, as Mira with cyan markings, two-tone trim, tan and burnt-orange seats | **Y** as Mira | **Y** 5 seats as Mira | **Right-hand drive** | **Y** as Mira | Y | As Mira |
| 3 | **Saloon** (project) | Saloon, 4.72 m | **In use, not approved for Kesar.** In the desert since 2026-11-06 ("Cars of our own"); after his first drive he called the set "low poly" and the bodies were redone. It is today's police car (`PoliceDirector.cs:117` asks for `Traffic_Saloon`). G3a uses "the existing car" as the size reference (DECISIONS 2026-12-13). | Own work (LICENSES.md) | 55,840 / 11,868 / 2,832 (3 levels) | 3 (Atlas, Glass, Paint); **31** at LOD0, 3 per lower LOD | Shared car atlas | P: generated cabin (dash, binnacle, dials, seats), plainer; lamps and grilles are bands on the nose | Y four hinged doors; code animates only the driver's (`CarLook.Door(0, ...)`) | P: driver only (`TrafficCar.seatLocal`) | **Left-hand drive** | P: Seat_Eye, Grip_L/R, Exit, Exhaust, Steer_Axis; no passenger, entry or boot | Y (code puts the bar on the highest box top) | **Drop-in today**: everything was built around these six. |
| 4 | OldSaloon (project) | Old saloon with chrome bumpers and a **taxi sign** | As Saloon | Own work | 49,852 / 10,908 / 2,592 | 3; 31 | Shared | P, wood dash and tan seats | Y (driver animated) | P | Left | P | P: taxi sign to remove | Drop-in; reads as a taxi |
| 5 | Hatch (project) | Hatchback | As Saloon | Own work | 52,096 / 10,908 / 2,592 | 3; 31 | Shared | P | Y | P | Left | P | Y, short roof | Drop-in; small for two officers and a detainee |
| 6 | OffRoader (project) | Four-door SUV, roof rack, side steps | As Saloon | Own work | 56,892 / 11,676 / 2,784 | 3; 31 | Shared | P | Y | P | Left | P | P: roof rack in the way | Drop-in; a later rural or hill patrol |
| 7 | Pickup (project) | Double cab with bed, tow bar | As Saloon | Own work | 57,368 / 12,444 / 2,976 | 3; 30 | Shared | P | Y four | P | Left | P | Y, short cab roof | Drop-in; outskirts patrol |
| 8 | Minibus (project) | Minibus, four hinged doors (the planned sliding door was never modelled) | As Saloon | Own work | 58,320 / 12,252 / 2,928 | 3; 31 | Shared | P, tall seats | Y four | P | Left | P | Y, long roof | Drop-in; a later police van or prisoner transport (POLICE-005 is not in the demo) |
| 9 | RMCar26 (store pack, 4 prefab variants A-D) | Modern saloon | **Scenery only**: parked "Car_Sedan_A-D" (`FPSKitTownAssets.cs:623-626`); "no seat or doors of their own" in the game (`DrivableCar.cs:136-139`) | **Unverified** (LICENSES.md: no licence file, check the store page before release) | Variant A body + shared parts: about 46,500 / 31,400 / 13,600 / 3,700 / 240, **plus wheels** (Wheel_A file: 4,927 across its own 5 LODs); about 55,000 at LOD0 with four wheels (estimate) | 5 (Body, Glass, Light, Paint, Windows); 200-250 named objects per prefab | **Four 4096x2048 maps**, far over the 512-1024 vehicle budget | Y: interior mesh 8,239 with LODs, steering wheel, needles | Y separate doors and side windows per door | N (no markers) | **? unconfirmed** (wheel off-centre in the file; most likely left) | N | It has an `EmergencyLight` mesh in two prefabs (a pack lamp, not a Kesar bar) | Needs a full rig: seat, doors into CarLook, markers, LODGroup, texture reduction |
| 10 | Tourung Car Pack "Chev" (store pack, prefab `Chev666`) | Touring **race** car (roll-cage material) | Scenery only ("Car_Touring") | **Unverified** (LICENSES.md) | 21,142 in one level (7 meshes incl. collision and suspension); tyres +10,768; **no LODs** | 13 materials | Pack maps | P: dash and seat materials, race cabin | **N** (no separate door set) | N | ? | N | P | Unsuitable: no four doors, no LODs, too many materials; the name points at a real make |
| 11 | SportCar (store pack) | Two-door sports coupe | Scenery only ("Car_Sport") | Royalty-free for games (its `Doc/Readme.txt`) | 24,507 one mesh; LOD file 34,300 for 3 levels | 8 | Pack maps | P: lower interior only, no wheel | **N** | N | ? | N | P | Unsuitable: no doors, no cabin, two doors |

**Looked at and left out:** Poly Haven `covered_car` (a static car under a sheet, CC0), the Fairground's flooded wreck props
(`lo_Prop_Car_A`, `lo_Prop_Car1_DM`), and the technical (V3, a code box build). None is a drivable car.

## Gameplay fit for a police car

| Need | Mira | Rivan | Saloon | RMCar26 |
|---|---|---|---|---|
| Four doors for two officers getting out at a stop (`PoliceDirector.DropOfficers`) | Y, entry/exit marked per door | Y | Y (one animated) | Y (no markers) |
| Room for a detainee behind (later POLICE-003/005) | Y, 3 rear marks | Y, longer rear door | P | Y |
| Right-hand drive for Kesar (WORLD-008) | **Y** | **Y** | N | ? |
| Narrow Kesar streets and galis | 2.68 m wheelbase: tighter turns | 2.88 m: wider turns | 2.84 m axle gap | ? |
| Reads as a public-service car, not a sports car | Y, family saloon | Leans "interceptor" | Y | Y |
| Damage and breakable glass work ready | Y, shape keys, mounts, glass study | Y | CarDents only | N |
| Cost on Low | Good triangles, too many pieces until merged | Same, 4% more triangles | More triangles, fewer pieces | Too heavy textures |

## Recommendation (ranked)

1. **Mira as the police base (the patrol car).** It is the only family saloon that is already right-hand drive, has all
   five seats and every door's entry and exit marked, the best cabin (the officer driving it is seen from the seat), the
   damage and glass studies, the lightest LOD0 of the near-complete candidates (37,896) and a 1,142-triangle distance
   version. It comes from the project's own generator, so licence is clean and the part names already match `CarLook`.
   A family saloon also suits a life-sim town where the police are a public service as much as a pursuit force.
2. **Rivan second**, kept for a later interceptor or highway unit, not as the base. Its longer wheelbase is worse in galis,
   head clearance is lower (113 mm against 121 mm), and its vertical-slat grille with twin lamp rings sits closer to the
   real car it was drawn from than Mira's face does: a police livery on it would make the likeness more obvious.
3. **Project Saloon as the fallback / stopgap.** It works in code today, so tests can use it while Mira is integrated. It is left-hand drive,
   and M1 asks for "one reliable car (right-hand drive, left-hand traffic)" before PT-1a, so it cannot be the M1 car;
   it is also plainer and heavier in triangles.
4. OffRoader (later rural patrol), 5. Minibus (later police van), 6. Pickup: all left-hand drive, all later roles.
7. RMCar26: only if he wants a pack car and the store terms are confirmed; textures would need cutting from 4096 to 1024.
8. Hatch, OldSaloon (taxi), Chev, SportCar: not suitable as a police car.

## What choosing Mira would still need (none of it done here)

1. **His approval of Mira itself**, and a name: "Mira" is also a place (Gulf of Mira, Mira Port, Mira Airport,
   GAME_VISION.md). The files are another session's untracked review copies; that owner moves them into `Assets/`.
2. **Draw-call reduction for the police variant**: 75 pieces at LOD0 is half of Low's 150 draw calls. Merge fixed parts
   by material, keep separate only what moves or breaks (four doors, bonnet, boot, wheels, steering wheel, needles, glass).
   Show LOD0 only within the first LOD band (12 m on Low) and only for the car he is in or next to. **Not measured:**
   profile on the Studio before setting a cap.
3. **Right-hand drive in code** (applies to any Kesar car): `TrafficCar.seatLocal` is on the left (-0.38), the driver
   leaves by the left (`TrafficCar.cs:394`), `CarLook` treats door 0 (front left) as the driver's door, the steering-wheel
   hand IK and the player's exit point assume the left. These become per-model data read from the markers.
4. **Unity import**: Blender nose -Y and driver -X to Unity nose +Z and driver +X; a LODGroup; readable meshes for
   CarDents; glass transparent and two-sided; decide whether CarDents or the shape keys own each dent.
5. **A modelled light bar** (about 600-1,200 triangles, sharing the car atlas plus one emissive lens material) replacing
   the primitive cubes (`PoliceDirector.cs:229-255`), on the roof over the B pillar; the bar's lenses must survive in
   LOD1-2 as painted quads so a distant car still reads as police.
6. **Livery carried down every LOD** through the Paint slot plus one atlas strip (lettering, emblem, unit number). The
   unit number comes from data per car, never typed into code.
7. Lamp colours are his choice (the audit asks it): the concepts show red and blue as briefed; indigo and saffron lamps
   would match the station but read less as "police".

## Risks

- **Not approved, not his files yet.** Mira and Rivan live in another session's untracked folder; nothing is committed.
- **Draw calls, not triangles, are the real cost** of both review cars. Merging is untested.
- **Likeness.** Both were drawn from photos of real cars (Cruze; G20/330i). Keep the fictional faces; never add a real
  maker's grille shape, badge or name. The Tourung pack's "Chev" name and RMCar26's licence are separate risks.
- **Damage double-deformation** if CarDents and the review's shape keys both act on one panel.
- **Measured only in Blender.** No Unity draw calls, memory or frame time exist for any candidate on any tier.

## Livery concepts (same folder)

All three use warm white, police indigo, Kesar saffron and teal from the Crime-Data Station, the words KESAR POLICE, a
unique unit number (on the side and, large, on the roof), an original emblem (a ring, a stepped arch and a sound wave:
the station's idea, drawn fresh; no star, crown, lion or any real force's badge) and a red/blue bar. Side view is the
driver's (right) side; the top view marks the right-hand-drive seat.

| File | Idea | For | Against |
|---|---|---|---|
| `Livery_A_IndigoBand.svg` | Indigo waist band edged saffron and teal; indigo bonnet with emblem; KP 07 | Strongest read at distance and at night; cheapest to carry down LODs | The most conventional |
| `Livery_B_SoundWave.svg` | Indigo roof, pillars, bonnet and boot; a saffron and teal sound-wave line along the doors; KP 12 | Most Kesar-specific (the emblem's wave); clear from above | The wave must line up across door gaps; more atlas |
| `Livery_C_SteppedArch.svg` | Warm white with indigo bonnet, boot and sill; the stepped arch climbs the rear quarter; KP 23 | The friendliest, "civic service" look, family with the station | Least contrast in dust and at night |

My pick for a first look: **A on Mira**, with B as the alternative if he wants the car to say "Kesar" more than "police".
