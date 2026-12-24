# Club plan (provisional, measured) and full-club performance budget

This is the plan for the recommended site B, SLT-001631, 18 x 12 m. The data is in `tools/plans.py` and the drawing is
`svg/plan_B_SLT-001631.svg`. It is provisional until Ishaan picks the plot. A and C are drawn at the level their
footprints allow: `svg/plan_A_SLT-000054.svg` (the D shell's ground floor) and `svg/plan_C_SLT-000011.svg` (zoning).

## Access and parking (pedestrian only)

The club is reached only on foot. From Vav Road (12 m: a 2.5 m footway, a 7 m carriageway, then another 2.5 m footway),
the route goes through pol gate GTE-000012, which stands 21 m in from the kerb. It then follows the block's 3 m main
lane south for about 71 m to the door. No vehicle reaches the club, so goods come by hand cart from the bay.

The proposed bays are data only: a named point, a heading and a car-length box, like the ITEM-005 home bay. None of them
changes a road, plot or id. They are drawn in `svg/access_parking_B.svg`.

| Id | Where | Clear of |
|---|---|---|
| `park.club.vav-s1` (proposed) | south kerb, x -4250.2..-4244.2, 6 x 2.2 m. The gate's side of the road, so no crossing is needed. About 110 m walk to the door | the lane mouth (3.7 m), the doors of SLT-000481 (1.25 / 2.75 m), zebra X06 (32 m), and the starter bay of ITEM-005 near -4288 (about 30 m) |
| `park.club.vav-s2` (alternate) | south kerb, x -4219.9..-4213.9 | doors -4221.15 / -4209.45, the lane mouth (19 m), zebra X07 (39 m) |
| `park.club.vav-2w` | 6 angled two-wheeler and cycle places in the south kerb parking lane, x -4237.2..-4233.2, off the footway (Ishaan 2026-12-24) | 1.3 m from the lane mouth; the footway keeps its full width |

The streetlight generator has not placed posts yet (there is no `lights.json`). Posts should keep 1 m clear of these
boxes.

## Working name and identity (original, fictional)

- **Lattoo Game Club.** A *lattoo* is a spinning top, and the logo is a top in saffron with a teal string.
- The cabinet maker is **Vara Arcade Works (VAW)**. The frame is VAW-1.
- No existing game, character, logo or artwork is used or imitated.

## Frame of the plan

The plan has its own frame:
- **x** runs along the 12 m lane frontage. x = 0 is the plot's north corner, so x runs left to right as seen from the
  lane.
- **y** runs into the plot, 18 m deep.
- The slot's entrance is at x = 3.95, and the main door is centred on it.

Construction:
- **Shell:** 12.0 x 16.8 m, one storey, with a 1.2 m otla across the front.
- **Walls:** outer walls 0.23 m, partitions 0.10 m.
- **Heights:** plinth 0.15 m, 4.2 m floor to roof, parapet 1.15 m. The structure is 5.5 m. The proposed contract limit
  is 6.0 m, plus the WORLD-005 rooftop allowance for the AC outdoor units and 2 turbo vents.

## Interior list (from the brief)

| Item | Where (m, plan frame) | Size and notes |
|---|---|---|
| Entrance and signage | glazed double door at x 3.2-4.7 on the front wall | 2 x 0.75 m leaves opening out onto the otla, so the clear width is 1.5 m (Humanoid r 0.5 passes). A backlit fascia sign, 6.0 x 0.6 m, with a saffron face and a teal edge strip. Shop-window decal |
| Ramp and step | otla, x 4.8-6.6 | a 0.15 m plinth with a 1.8 m ramp at 1:12, plus one step at the door |
| Reception counter | x 8.9-9.6, y 2.3-5.6, with a return to the right wall | 3.3 m counter. The staff side is 1.57 m wide, entered through a 0.87 m counter flap |
| Refreshment | the back counter and fridge behind the reception | a chai and snack counter, a drinks fridge that is **real storage** (house rule 2026-12-11), and 2 stools on the public side. One attendant runs both |
| Waiting benches | the left wall (3.0 m), under the shop window (3.0 m), and a spectator bench in the hall (3.0 m) | 0.5 m deep |
| Arcade machines | **10**: 6 along the north wall facing in, and an island of 4 back to back | 0.70 x 0.85 m each at a 0.78 m pitch, each with a 0.70 x 0.90 m standing zone |
| Gaming desks | **6** in the rear-right bay: 3 on the rear wall, 3 on the south wall | 1.2 x 0.7 m desks with chairs. A 1.1 m half partition with a 2.0 m opening separates the bay from the hall |
| Electrical and equipment | x 0.23-2.2, y 13.3-15.4 (4.1 m2) | distribution board, inverter and battery, network rack, cabinet spares. 0.8 m door on a staff key (`normally_shut`) |
| Store | x 3.6-5.5, y 13.3-15.4 (4.0 m2) | shelving, cleaning |
| Toilets | an accessible WC (2.0 x 2.3 m) and a standard WC | both off a 1.2 m lobby with a basin |
| Circulation | | aisles 1.5-1.6 m. Hall to corridor 1.4 m. Doors 1.5 / 1.0 / 0.9 / 0.8 m. The WC and store doors of 0.8-0.9 m cut the Humanoid NavMesh (r 0.5), as in the houses. Customers' routes never need them |
| Ventilation | | high louvres at 2.9-3.5 m on both long walls, 2 roof turbo ventilators (extract over the hall and the desk bay), 3 ceiling fans, and 2 split ACs high on the south wall with their outdoor units on the roof |
| Emergency exit | the north wall, y 12.15-13.15 | a 1.0 m push-bar door opening out to the 3.3 m open strip, which leads to the lane in about 15 m. It is `normally_shut` and is not a navigation entrance (see the rule note in `SITES.md`) |

Areas inside the walls: entry and waiting 32.7 m2, reception and refreshment 13.7, arcade hall 75.6, desk bay 35.0,
corridor 5.8, WC lobby 5.4, electrical 4.1, store 4.0, WCs 4.5 + 4.3. The built envelope is 201.6 m2.

## Finishes (Building 1 standard, `kesar-building-standard`)

- **Outside:** seamless limewash in warm ivory with faint rain streaks, a split-stone plinth in 0.15 m courses, and a
  saffron oxide floor band at the parapet with runoff below it. The fascia box is powder-coated steel, with rust starting
  at its fixings and running down.
- **Inside:**
  - floor: ivory terrazzo from `BuildingApproval/KesarFinishes_v1/IvoryTerrazzo_BaseColor.png`, using continuous
    planar UVs at 2 m per square;
  - walls: warm ivory paint, with one feature wall in the hall at most;
  - dado: a 1.1 m teal dado in the hall, so scuffs from cabinets and chairs read as wear;
  - WCs: 0.15 m tiles, coloured to 1.2 m with a dark band to 1.35 m.
- **Dust:** light dust at the foot of the walls and on the cabinet plinths, matching the desert city.

## Lighting approach (no light per machine)

- **The hall:** lit by the emissive ceiling panels (material only) and at most **2 real-time point lights without
  shadows** for the whole room. They could be replaced by baked light later, if the lighting session's rules allow it.
- **The cabinets:** glow only through their emissive strips, marquee and screen material. There are **no real-time
  lights and no cameras on any cabinet.**
- **Reflections:** one box reflection probe for the room. The light probes belong to the world's lighting system.
- **The fascia sign:** emissive only. Any street light near the gate is the streetlight session's.

## Full-club performance budget (estimate, site B, standing inside)

| Part | Triangles | Draw submissions | Notes |
|---|---:|---:|---|
| Shell and fit-out (walls, floor, roof, doors, partitions, WC fixtures) | 12,000-16,000 | 8-10 | one storey; Building 1 measured 32,068 / 22 for three storeys |
| 10 cabinets | 8,700 typical (4 at LOD0, 6 at LOD1); 15,000 worst case (all LOD0) | 3 (+1 while a game runs) | one mesh per LOD, instanced: body, emissive and screen materials shared by all variants |
| 6 desks, 6 chairs, 6 monitors | 5,300 | 3 | interior-library budgets: chair 500, small item 50-300 |
| Counter, fridge, benches, stools, fans, AC units, shelving | 6,000 | 4 | fridge and counters from the existing library where they exist |
| Signage, decals | 500 | 1 | atlas |
| **Inside, total** | **about 33,000 typical, 43,000 worst** | **about 20-22** | within the per-view furniture guide (60,000 / 40) and under Building 1 |
| Outside, 28-32 m (interior hidden, Building 1 rule) | about 3,000 | 3 | shell, fascia, roof fixtures |
| Beyond 32 m / 90 m | about 900 / 200 | 2 / 1 | distance versions |

Other budgets:
- **Lights:** 0 per cabinet, and at most 2 real-time lights without shadows per room. No shadow-casting light is added.
- **Cameras and RenderTextures:**
  - Idle screens: **0**. They play attract tiles from a 512 screen atlas through shader UV offsets.
  - While a game is played: at most **1** shared game texture in the whole club, a 320 x 180 game at 2x, so 640 x 360
    (about 0.9 MB in RGBA32). Or none, if the framework draws the game as UI, as the audit proposes.
- **Textures:**
  - one 512 cabinet atlas for all variants (about 0.15 MB in ASTC 6x6 with mips);
  - one 512 screen atlas (about 0.15 MB);
  - the shared Kesar building and finish sets.
  - The new memory comes to under 2 MB, against the furniture texture guide of 256 per item. One 512 shared by 10
    cabinets is less than 10 separate 256s.
- **CPU:** one club controller. Cabinets have no `Update`: attract animation runs in the shader. Audio uses one room
  ambience and at most 3 pooled cabinet sources (the nearest), with the rest silent.
- **Physics:** one box collider per cabinet, desk and counter, plus the wall boxes. No rigidbodies, and no extra
  NavMesh obstacles beyond the boxes.

These are estimates. Real numbers come from the reopened `.blend` (triangles) and from the Unity walkthrough (draws,
memory) after approval.
