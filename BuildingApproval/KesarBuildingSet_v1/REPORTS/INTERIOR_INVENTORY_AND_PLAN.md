# Interior asset inventory and implementation plan (Kesar Building Set)

2026-12-08. **This is a plan, not production.** It follows Ishaan's approval of the shared furniture library
(`BuildingApproval/INTERIOR_LIBRARY_PROPOSAL.md`, agreed split in its section 6) and his four decisions. Nothing is
generated, no credits are spent, nothing is uploaded, and D and B stay unchanged at checkpoint 2. Mass production waits
for the Blender furniture experiment (proposal section 5, run by the bungalow session).

## 1. His decisions, and what each one sets

| Decision | What it sets for this session |
|---|---|
| Shared library architecture and the split with session 68 | I build kitchen and appliances, shop and stock, storage, bath, utility. Session 68 builds living, bedroom and dining, the atlases, the palette and the budget/QA rules. Jhula, charpai, planter and tulsi are built once, by session 68. |
| B's boundary wall stays; passage kept; daylight protected; windowless variant if needed | Section 6: a placement rule for neighbours, plus a planned `B_TwoBedHouse` west-blind variant. |
| Interchangeable shop interiors on one shell | Section 4: fit-out kits for D's shop (and later E's arcade shops), swapped by data, never a second building. |
| Reuse shared materials, conventions and sheets; no duplicates | Every item below is a library id in `InteriorLibrary_v1/`. Nothing goes into a building folder. One palette and the shared 1024 atlases. |
| Variation by income, occupation, maintenance, age, taste; subtle 2300 retrofits | Section 5: household kits plus a wear level and a retrofit layer, all chosen in data. |

## 2. Rules every item follows (from the proposal, restated so this list can be checked)

- **Permanent id** (`snake_case`, a letter suffix for variants: `kitchen_platform_a`). An id is never reused or renamed.
- **Pivot** at the floor centre of the footprint; `rot` 0 means the back faces +y; metres; Z up in Blender.
- **Blocking box** (x, y, h) is the checker's `type` entry in `building_layout.FURNITURE`. The mesh may be smaller, never
  larger (no part may stick out past the box the routes were checked with).
- **Budgets** (LOD0 / LOD1): large furniture 600-1,500 / 200-400; appliances 200-600 / 80-150; small items 50-300 / none
  (culled beyond about 8 m). Final numbers come from session 68's budget sheet after the experiment.
- **Materials**: only the shared palette and the 2-3 shared 1024 atlases (wood, metal and ceramic, fabric); no per-item
  textures; colour variants are palette swaps or atlas UV offsets, never new texture files.
- **Colliders**: one box per item (the blocking box) unless the item is walk-through (rugs, floor marks: none).
- **Interaction marks**: items people use carry a use point (`use_at`, facing) so anchors snap to them (counter
  customer side, stove, sink, cot edge).

## 3. Inventory: my share

B = used in the Two-Bed House, D = Shop-House, later = E/F/G need it. "Now" = the box stand-in that exists today in
`building_modules.py` (it keeps working until the library mesh replaces it).

### 3a. Kitchen and appliances

| id | What | Blocking box m | LOD0 | Uses | Variants |
|---|---|---|---|---|---|
| `kitchen_platform_a` | L or straight granite platform, steel sink cut-out, open shelves under | per layout (2.1-2.5 x 0.6 x 0.9) | 400 | B, D | granite black / kota stone / steel-clad (2300) |
| `kitchen_platform_tiled_a` | older tiled masonry platform, curtained under | as above | 350 | F, G, D (old) | worn / repainted |
| `gas_stove_2b` | two-burner stove | 0.7 x 0.4 x 0.1 (on platform) | 150 | all | |
| `induction_hob` | single induction plate (2300 default) | 0.35 x 0.35 x 0.06 | 40 | B, D | |
| `gas_cylinder` | LPG cylinder under the platform | 0.32 x 0.32 x 0.6 | 80 | all | red / blue |
| `fridge_single`, `fridge_double` | fridge | 0.6 x 0.65 x 1.5 / 0.7 x 0.7 x 1.8 | 200 | B, D | old cream / steel / 2300 panel |
| `water_filter_wall` | RO/atmospheric filter on the wall | 0.35 x 0.25 x 0.5 | 80 | all | 2300 retrofit |
| `matka_stand` | clay water pot on a steel stand | 0.35 x 0.35 x 0.8 | 120 | F, G, D | |
| `utensil_rack_wall` | steel plate and glass rack | 0.9 x 0.2 x 0.6 | 250 | all | |
| `masala_dabba_set` | spice tin, jars, rolling board (small) | on platform | 150 | all | |
| `chimney_hood` | kitchen exhaust hood | 0.9 x 0.5 x 0.5 | 100 | B | |
| `mixer_grinder`, `microwave`, `kettle` | small appliances | on platform | 60-120 | B, D | |
| `dining_floor_mat` | floor seating mat (traditional meals) | 1.8 x 0.8 x 0.01 | 10 | F, G | (not blocking) |

### 3b. Shop fixtures and stock (shared by all fit-outs)

| id | What | Blocking box m | LOD0 | Notes |
|---|---|---|---|---|
| `shop_counter_a` / `_glass` | wooden counter / glass-fronted display counter | 2.0 x 0.6 x 0.95 | 300 | today's `shop_counter` |
| `gaddi_bolster` | floor seat with white sheet and takiya | 2.0 x 0.9 x 0.35 | 200 | shopkeeper's seat |
| `shop_shelf_bay` | 1.8 m wall shelving bay, 4 shelves, empty | 1.8 x 0.45 x 2.2 | 150 | stock is separate, so one shelf serves every shop |
| `stock_block_*` | shelf-filling stock blocks: boxes, tins, folded cloth, bolts, bottles, hardware bins, phones | per shelf (1.7 x 0.4 x 0.4) | 60-150 | the main variety lever: colour by palette |
| `sack_stack` / `sack_open` | grain sacks stacked / one open with a scoop | 1.0 x 0.7 x 0.9 / 0.6 x 0.6 x 0.7 | 120 | |
| `spice_display` | open spice trays | 1.2 x 0.6 x 0.8 | 200 | |
| `weighing_scale` | balance or digital scale | on counter | 60 | |
| `cash_box` / `upi_stand` | cash drawer / QR payment stand (2300: tap pad) | on counter | 40 | |
| `sign_board_*` | fascia board with a per-shop sign texture tile | 3.0 x 0.08 x 0.6 | 20 | text from one shared signage atlas |
| `rolling_shutter` | drum box, guides, rail (rolled up / down) | opening width | 60 / 120 | down state for closed shops at night |
| `display_rack_floor` | free-standing rack (clothes rail, hardware pegboard) | 1.2 x 0.5 x 1.8 | 150 | |
| `chai_stove_bench` | chai counter with a stove, kettle and glasses | 1.4 x 0.6 x 0.9 | 250 | |
| `bench_steel` | customer bench | 1.5 x 0.45 x 0.45 | 80 | |
| `handcart` | porter's handcart | 1.6 x 0.8 x 0.9 | 150 | |

### 3c. Storage

| id | What | Blocking box m | LOD0 | Uses |
|---|---|---|---|---|
| `almirah_steel` | Godrej-type steel cupboard (the Indian staple) | 0.9 x 0.5 x 1.8 | 120 | all |
| `almirah_wood` | carved wooden cupboard (older houses) | 1.2 x 0.55 x 2.0 | 300 | F, D (old) |
| `trunk_steel` | steel trunk (chawl, under beds) | 0.8 x 0.45 x 0.4 | 60 | G, F |
| `wall_niche_shelf` | shelf in a wall niche (pol houses) | 0.8 x 0.3 x 0.6 | 60 | F |
| `loft_storage` | storage loft over a door (a slab, bags on it) | per room | 100 | all |
| `shoe_rack` | shoe rack with a shoe pile | 0.8 x 0.35 x 0.9 | 150 | all |

`wardrobe` (bedroom) stays session 68's.

### 3d. Bath and WC

| id | What | Blocking box m | LOD0 |
|---|---|---|---|
| `wc_western` / `wc_indian` | WC (raised / squat pan with a footrest) | 0.4 x 0.65 x 0.8 / 0.5 x 0.8 x 0.1 | 200 / 80 |
| `basin_wall` | wall basin with a mirror | 0.5 x 0.4 x 0.85 | 120 |
| `bath_bucket_set` | bucket, mug, low stool (the usual bath) | 0.6 x 0.6 x 0.4 | 100 |
| `geyser_wall` | wall water heater (2300: heat-pump unit) | 0.4 x 0.35 x 0.6 | 60 |
| `shower_head` | wall shower | none | 30 |
| `towel_rail`, `toiletry_shelf` | small items | none | 40 each |

### 3e. Utility, water, roof

| id | What | Blocking box m | LOD0 |
|---|---|---|---|
| `wash_sink_chokdi` | chokdi wash area: a low sink, tap, slope edge | 0.6 x 0.5 x 0.85 | 120 |
| `washing_machine_top` / `_front` | washing machine | 0.6 x 0.6 x 0.85 | 150 |
| `clothes_line` / `clothes_line_hanging` | line with or without washing | 3.4 x 0.1 x 1.8 | 60 / 160 |
| `water_tank_1000l` | rooftop tank (black or white) | 1.5 x 1.5 x 1.2 | 150 |
| `meter_board` | meter and switch board | 0.6 x 0.15 x 0.8 | 80 |
| `bins_dry_wet` | dry/wet bin pair | 1.0 x 0.5 x 1.0 | 100 |
| `ac_outdoor` | AC outdoor unit on a bracket | 0.8 x 0.3 x 0.6 | 80 |
| `solar_rack` | rooftop solar panels on a frame | 2.0 x 1.1 x 1.0 | 120 |
| `pump_motor` | water pump by the tank | 0.4 x 0.3 x 0.3 | 60 |
| `bicycle` | bicycle | 1.7 x 0.5 x 1.0 | 300 |

### 3f. Small everyday items: proposed split for the library index (to agree with session 68)

- **Mine:** kitchen jars, steel utensils, pressure cooker, buckets, mugs, brooms and mops, gas cylinder, shoe pile, tool
  box, shop stock, carry bags, umbrella stand.
- **Session 68's:** cushions, bed sheets, curtains, books, photo frames, clocks, lamps, toys, TV and remote, pooja set
  (it owns the living rooms where the mandir sits).

### Totals (my share)

About 70 ids: 13 kitchen, 15 shop fixtures + about 10 stock blocks, 6 storage, 7 bath, 10 utility, about 12 small.
At the budgets above, the share is about 9,000 triangles **for the whole library**, built once and reused everywhere.
A furnished house uses a subset: target 1,500-2,500 triangles for my share per home.

## 4. Shop fit-outs (one shell, swapped by data)

A fit-out is a kit file: shell-neutral fixtures (counters, shelf bays, racks) placed in **slots** the shell defines, plus
stock blocks on the shelves, a sign tile, a shutter state and its anchors. D's shop shell defines the slots: front
counter (along the shutter), back wall (3 bays), side wall (2 bays), centre floor (one rack), gaddi spot, otla spot
(goods spilling out in front, inside the plot). The checker runs on every fit-out, so a fit-out can never block the
aisle (0.9 m clear to the counter, at r0.3) or the godown door.

| Fit-out | Fixtures in the slots | Stock and signs | Life anchors | Approx. extra tris |
|---|---|---|---|---|
| **Kirana** (grocery) | counter + gaddi, 3 back bays, spice display at the front, sacks | tins, packets, oil, rice sacks | shopkeeper weighing; customer at the counter; delivery boy | 1,600 |
| **Cloth** (kapad) | glass counter, gaddi on a white mattress floor (customers sit), side bays with bolts | folded saris and bolts, mannequin | seller unrolling cloth; family seated choosing | 1,500 |
| **Hardware** | counter, pegboard racks, bins along the side wall, pipes in the corner | pipes, paint tins, tool boards, chain and rope coils | customer asking; owner fetching from the back | 1,900 |
| **Chai** stall | chai stove bench at the front, two steel benches on the otla, glass rack | kettle, glasses, biscuit jars | chaiwala pouring; men on benches with newspapers | 1,000 |
| **Pharmacy** (medical) | glass counter, closed glass cabinets, a fridge, green cross sign | boxes in drawers, a weighing machine | pharmacist; customer with a prescription | 1,300 |
| **Electronics and mobile repair** | glass counter, repair bench with a lamp, display wall | phones, chargers, cables, 2300 drones and parts | repairer bent over a bench; waiting customer | 1,700 |
| **Sweets** (mithai) | glass display counter with trays, a back kitchen bench | trays of sweets, boxes, namkeen jars | weighing sweets in boxes | 1,500 |
| **Tailor** | sewing-machine table at the front, cloth table, hanging rail | cloth bundles, finished clothes | tailor sewing; customer measured | 1,100 |
| **Stationery and print** | counter, shelving, printer and copier | paper, notebooks, pens | photocopying; school children | 1,300 |
| **Closed / godown** | shutter down; godown use only | sacks and boxes | porter only | 300 |

E's arcade shops reuse the same kits with their own slot map. All kits use only the shared items above (no unique
meshes); sign tiles come from one signage atlas.

## 5. Household variation (income, occupation, maintenance, age, taste, 2300)

A home's interior = **kit** (what is there, by occupation and income) + **palette** (taste) + **wear** (maintenance,
age) + **retrofit** (2300 layer). All four are data on the layout, so one building gives many homes.

| Axis | Levels | What changes (no new meshes) |
|---|---|---|
| Income | low / middle / comfortable | item count and kind: trunk vs almirah, floor mattress vs bed, cooler vs AC; more stock and better counters in a shop |
| Occupation | shopkeeper, mill worker, clerk, teacher, retired, tailor, mechanic, student lodgers | the tools and objects of the work: account books, a sewing machine, tool box, uniforms on the line |
| Maintenance | fresh / lived-in / worn | wall and floor palette entries (faded, stained), clutter count, a broken item or two (one tilted shelf, a taped window) |
| Age (of building and household) | new / one generation / two or three | older fittings kept beside newer ones (wooden almirah next to a steel one), more layers of objects |
| Taste | traditional / modern / mixed / devout | palette (brass and dark wood vs laminate and steel), pooja corner size, wall pictures |
| 2300 retrofit | none / light / full | subtle, never sci-fi: solar racks, atmospheric water unit, a charge dock in the hall, induction hob, a wall screen in an old frame, a smart meter on the old board, a delivery drone hatch on the roof parapet |

Planned homes for the two modelled types:

| Building | Household | Kit | Palette | Wear | Retrofit |
|---|---|---|---|---|---|
| D (kirana) | three generations of a grain-merchant family | shopkeeper, middle | traditional | lived-in | light (solar, charge dock, UPI tap) |
| D (electronics) | young couple, repair shop | shopkeeper, middle | modern | fresh | full |
| D (cloth) | old couple, son abroad | shopkeeper, comfortable | devout | worn | light |
| B | retired teacher and spouse, grandchild visiting | middle | mixed, books | lived-in | light |
| B (variant) | young IT couple, one car | comfortable | modern | fresh | full (canopy solar, AWG unit, robot dock) |

## 6. B's boundary wall (his decision 1)

- **Kept as built.** The west wall stays on the plot line, the 2.0 m east service passage stays.
- **Affected windows**: living room (gf, 1.5 m), kitchen (gf, 1.2 m), bedroom 2 (ff, 1.5 m). Bedroom 1 faces the passage
  and is unaffected.
- **Placement rule** (for the walkthrough and the district later): a neighbour west of a B must leave a **light gap of at
  least 1.5 m** clear to the sky in front of those windows (its own side margin), or the B used there is the variant.
  The checker gains a `daylight` check: each habitable room must have at least one window or glazed door whose outside
  1.5 m is open (not another building's footprint), with the neighbours from the placement.
- **Windowless variant `B_TwoBedHouse_west_blind`** (planned, not built until he approves at checkpoint 2):
  - living room: daylight and air from the otla doors (glazed, south) plus a **high clerestory strip** on the north
    wall over the kitchen roof line, and a ceiling fan;
  - kitchen: window moved to the north wall (over the yard) and an exhaust fan;
  - bedroom 2: window moved to the north wall, plus a ventilator to the terrace;
  - the west wall then has no openings, only a plain plastered party face (a neighbour can build against it).

## 7. Implementation plan (gated)

| Step | Work | Who | Gate |
|---|---|---|---|
| 0 | This inventory and plan; agree the small-items split and ids with session 68 | me + 68 | done when he approves |
| 1 | **Blender furniture experiment** (sofa, bed, dining: manual vs AI) | session 68 | his approval of the experiment; **I wait for its result** |
| 2 | Adopt the result: the item template (generator layout, LODs, atlas UVs, blocking box, use points) | 68 leads, I review | after step 1 |
| 3 | **Pilot of my share, small**: `kitchen_platform_a`, `gas_stove_2b`, `fridge_single`, `almirah_steel`, `shop_counter_a`, `shop_shelf_bay`, 3 stock blocks, `wc_western`. Measured against the budgets, rendered in D's kitchen and shop in a **copy** | me | his look at the pilot |
| 4 | Fit-out data format (kits, slots, palette, wear, retrofit) in `layout.json`; checker reads `lib` and `fitout`; kirana and chai fit-outs on D (copy) | me (format agreed with 68) | his look |
| 5 | Rest of my share in batches by room type (kitchen, shop, storage, bath, utility), one Blender job at a time | me | batch by batch |
| 6 | Remaining fit-outs; the B west-blind variant; the household kits per home | me | his look at checkpoint renders |
| 7 | Unity: only with the separate walkthrough integration approval | 68 owns the walkthrough | separate approval |

Constraints throughout: manual procedural Blender only (AI only if he approves it after the experiment, and only for
organic items); Workbench renders under the shared lock, one heavy job at a time, heat checked first; nothing
committed or uploaded without approval; D and B v1 files stay as they are (changes after his review go into `_v2`).

## 8. His decisions (2026-12-08, second round)

1. **Shop list approved** (all ten). The system stays open: a new business is a new fit-out kit file (slots, fixtures,
   stock, sign tile, anchors) using library ids. No shell changes are needed; a new fixture is a new library id.
2. **2300 retrofits vary across the district** (initial creative guideline, not a hard quota). This replaces the
   none/light/full levels in section 5:

| Tier | Share | Home | Shop | Roof and outside |
|---|---|---|---|---|
| **Minimal** | 30% | traditional kit; one or two essentials: induction hob, a water filter, a charge dock by the door | ledger and gaddi; a tap-to-pay pad | one solar panel, old tank |
| **Moderate** | 45% | solar-fed appliances, a smart meter on the old board, a greywater recycler under the chokdi sink, a voice hub, motion lights | inventory scanner, talking scale, a charge rack for customers | solar racks, a water-from-air unit, a recycling tank |
| **Advanced** | 20% | smart furniture (a bed that adjusts, a self-sorting almirah), a kitchen robot arm, sound-projection walls, whole-home automation | an automated dispensing wall (pharmacy, kirana), a repair-bench scanner | full solar canopy, a delivery-drone hatch |
| **Highly futuristic** | 5% | experimental tech and premium interiors: a sound-sculpted room, levitating shelves, a hologram mandir | a flagship showroom (electronics) | a rooftop pod |

   Identity rule at every tier: the Indian house stays legible. The otla, jali, chokdi, mandir corner, steel almirah,
   the charpai on the roof and the shoe pile at the door are kept. Technology is fitted into them (a speaker grille set in
   a jali, a charge dock built into the shoe rack, a hologram lamp in the mandir niche), never in place of them.
   Assignment: a seeded pick per home in data (tier, plus the kit, palette and wear from section 5), so a street mixes
   tiers and a save always gets the same one.

3. **Technology for a hearing-dependent society** (GAME_VISION.md: people are half-blinded and live by hearing; audible
   crossings and tactile paving). At every tier, homes and shops are built for the ear and the hand before the eye:

| Where | Item (library id) | What it does |
|---|---|---|
| Doors and gates | `door_chime_tone` | each door has its own tone, so a resident knows which door opened |
| Gate, shop front | `gate_bell_beacon`, `shop_audio_beacon` | a soft repeating beacon names the shop and its trade (each fit-out has its own sound mark) |
| Stairs, edges, steps | `stair_rail_tactile`, `edge_strip_tactile`, `step_nosing_ridged` | ridged handrails and nosings, tactile strips at every drop and step (as the bungalow's tactile strip) |
| Rooms | `room_voice_hub` | a small hub in a jali or niche that announces the room and answers |
| Kitchen | `talking_stove`, `pot_tone_rack` | appliances speak their state; utensils hang in fixed, felt places |
| Shop | `talking_scale`, `shelf_tone_tags` | weights spoken aloud; shelves tagged by sound and texture, not labels |
| Furniture | textured edges, rounded corners, fixed positions | furniture never moves far from its place (households keep layouts constant) |
| Lighting | low and warm; screens dim or absent | fewer screens than today: screens caused the blindness |
| Floors | `floor_texture_change` | a change of floor texture marks room thresholds |

   These are mostly small items (40-150 triangles each) plus sounds and data. They also give the game sound cues the
   player can use: a gate beacon heard round a corner, a door tone giving away an intruder. Sounds come later, through
   the audio pipeline, not in Blender.

4. **10-item pilot approved**: it starts after session 68's furniture experiment, using the shared standards agreed with
   that session.

## 9. Budget for everything visible at once (his decision: count instances, not just models)

Reusing a model saves memory; every **visible instance** still costs triangles, vertex work and draw submissions each
frame. The budget is therefore set **per view**, for the worst place a player can stand, not per item.

**Provisional per-view targets** (E: to be measured on the phone in Phase 4; numbers to be agreed with session 68 and
checked against `Docs/ASSET_OPTIMIZATION.md`):

| Tier | Whole view (everything) | Furniture and interiors share | Interior draw submissions |
|---|---|---|---|
| Phone (Low) | about 250,000 triangles | at most 25%: about 60,000 | about 40 (instanced and batched) |
| PC (Medium / High) | about 800,000 | about 200,000 | about 120 |

**How the interiors stay inside it:**

1. **Interiors render only where they can be seen.** Each building's interior is grouped per floor. A floor's
   furniture is drawn when the player is in that building, or within about 15 m and with a line through an open opening
   (a shop front, an open door, a window). Everything else, including the neighbours' upper floors, is off.
2. **Shops facing the street** are the main cost (open shutters). Beyond about 12 m, the fit-out switches to LOD1, and
   small stock goes beyond 8 m. Shutters roll down at night (about 300 triangles).
3. **Windows** beyond 10 m show a curtain or a dim interior card (one quad and an atlas tile), not furniture.
4. **Instancing**: shared library meshes and one material per atlas, so repeated items (chairs, shelf bays, stock
   blocks, almirahs) batch into a few submissions. Each door leaf stays one object.
5. **LODs and culling distances** come from the library item record; the checker report lists every one.

**Worked example (the bazaar, worst case): a street of three D shop-houses, all open, with B beside them.**

| What is visible | Instances | Triangles |
|---|---|---|
| 3 shop fit-outs through open shutters (front shop at LOD0, two further at LOD1) | about 60 | about 1,600 + 2 x 600 = 2,800 |
| The house the player is in (one floor furnished at LOD0) | about 25 | about 1,000 |
| Other floors and neighbours' interiors (window cards only) | about 30 cards | about 60 |
| Small items within 8 m | about 40 | about 3,000 |
| **Interior total** | about 155 | **about 6,900**: far inside the 60,000 phone share |
| Without the rules (every floor of 4 buildings at LOD0) | about 600 | about 30,000-40,000, and far more draw submissions |

The checker will report, per building and per placed street, this **visible-instance count and triangle total** for the
worst camera positions (a front at eye level, inside each room). The walkthrough measures the real figures in Unity, after
its separate approval.

## 10. Status and still open

- **Agreed with session 68** (2026-12-08):
  - the small-items split (section 3f) as written;
  - the item rules (section 2), now in `BuildingApproval/CONVENTIONS.md` "Interior library";
  - the id pattern: lowercase role, descriptor, variant letter;
  - the same four household fields (kit, palette, wear, retrofit).
- **Furniture experiment**: done by session 68 (Blender only; `KesarBungalow_v3_interior_test/REPORTS/EXPERIMENT.md`).
  Measured: sofa 1,868, bed 1,920, chair 716; LOD1 is about half.
  - Proposed budgets: 2,000 / 1,000 for big pieces, 500 / 250 for a chair, 50-300 for small items, about 25,000 per
    furnished house.
  - It is **waiting for Ishaan's visual approval**. The pilot (step 3) starts after that approval, using its techniques
    (`interior_library.py`: block, lathe, drape, world-scaled UVs, six grayscale 512 masters tinted by material).
- **Budget reconciliation**:
  - 25,000 per house is a whole-house figure. At the section 9 phone share (about 60,000), two fully drawn houses
    would use most of it.
  - So the visibility rules in section 9 (only the occupied building at LOD0; window cards; LOD1 shop fronts) are
    required, not optional.
  - My appliance budgets (section 3, mostly 100-400) are below session 68's big-piece numbers. Keep them, unless the
    pilot shows the look needs more.

## 11. Progress (2026-12-08, evening)

- Pilot approved by Ishaan, together with D and B at checkpoint 2. He chose **interiors first**.
- The six bungalow items (basin with mirror, shower set, store rack, washer, chokdi sink, utensils) stay with session 68
  (his decision).
- **Step 4 done (pilot):** the fit-out format, with kirana and chai on D's shell. See `../FITOUTS/README.md`.

## 12. Progress (2026-12-09)

- **Shops:** his approval covered all four kirana and chai variants. Then:
  - the eight other trades were built on the same shell, one kit each;
  - all pass building_check;
  - each is optimised, with LODs and props.json;
  - see FITOUTS/README.md and Sheet_D_Fitouts_Trades.jpg.
- **Single 2048 texture test (approved):** `shop_single_atlas.py`. Near calls fall a further 26-40 % and LOD1 drops
  from 4 calls to 2, with the look unchanged. Both builds are kept for the Unity measurement.
- **Atlas v2:** 2048 x 1024, 88 cells. The Codex brief is updated to v2 (ATLAS/CODEX_TEXTURE_REQUEST.md). It is
  waiting to be handed to Codex: no Codex session is reachable from here.
- **Households (section 5):** the five planned homes are built as data on the approved plans (HOMES/README.md,
  Sheet_Homes.jpg), covering all four 2300 tiers, with 17 new household props.
- **Next, with his go-ahead:**
  - optimise the homes, as the shops were;
  - more owners per trade (variants B);
  - the B west-blind variant;
  - Unity integration, under its own approval.
