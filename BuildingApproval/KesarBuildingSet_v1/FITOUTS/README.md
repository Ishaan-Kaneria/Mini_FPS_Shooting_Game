# Shop fit-outs (plan step 4): one shell, interchangeable shop interiors

2026-12-08. Ishaan approved the pilot and D + B (checkpoint 2) and chose "interiors first". This is the fit-out data
format, piloted on D's shop as **kirana** and **chai**. Blender only; no Unity; nothing committed. D's approved
`D_ShopHouse/` is untouched: fit-outs are generated variants.

- `D_ShopHouse.shell.json`: D's shop as a shell.
  - Slots: counter, seat, front_display, wall_w1, wall_w2, wall_e, otla, sign. Each has a footprint box, a position and
    a facing.
  - Anchor points by role: keeper, keeper_stand, customer, otla, sitter_*.
  - The base furniture and anchors the fit-out replaces.
- `../../InteriorLibrary_v1/FITOUTS/<kit>.json`: a business, reusable by any shell with the same slot names (the
  arcade shops, E, later).
  - Fills slots with library items (`type` for the checker, `lib` for the mesh, `stock` for shelf bays).
  - Labels the anchor roles.
  - Sets the sign tile, the shutter state and the **sound mark** (the hearing-first beacon of the trade).
- `Tools/blender/fitout.py`: applies kits to a shell and writes `D_ShopHouse_<kit>/PLANS/layout.json`. It refuses a kit
  item larger than its slot, or a slot the shell lacks; an empty slot stays open floor.
  New business = a new kit file.

Run (repo root):

    python3 -I Tools/blender/fitout.py BuildingApproval/KesarBuildingSet_v1/FITOUTS/D_ShopHouse.shell.json \
        BuildingApproval/InteriorLibrary_v1/FITOUTS/kirana.json BuildingApproval/InteriorLibrary_v1/FITOUTS/chai.json
    python3 -I Tools/blender/building_check.py BuildingApproval/KesarBuildingSet_v1/FITOUTS/D_ShopHouse_kirana
    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/building_model.py -- BuildingApproval/KesarBuildingSet_v1/FITOUTS/D_ShopHouse_kirana --interior-lib

## Results

| | Kirana | Chai |
|---|---|---|
| Fills | glass counter, gaddi with bolster, spice display, 3 stocked bays (11 stock blocks), sign | chai stove bench, 2 wall benches, an otla bench, 1 biscuit bay, sign; seat and display left as floor |
| Anchors | keeper on the gaddi, customer at the counter, neighbour on the otla | chaiwala at the stove, waiting customer, 3 sitters (benches, otla) |
| Checks (r0.3 player and resident) | 28/28 spaces, all routes and anchors, 0 swings, 0 furniture in walls, 0 overlaps | the same |
| Furniture triangles, whole house | 4,150 | 2,612 |

Sheet: `Sheet_D_Fitouts_Kirana_Chai.jpg` (footway, shop from the shutter, the keeper's view, ground-floor cutaway).

New library items for the kits, all inside their boxes and under budget:

| Item | Triangles (near / far) | Budget |
|---|---|---:|
| `chai_stove_bench` | 202 / 54 | 250 |
| `bench_steel` | 56 / 26 | 80 |
| `gaddi_bolster` | 126 / 102 | 200 |

## Findings and next

- The format works with no change to the shell or the checker, and the two shops read as different trades from the
  street.
- Worn steel shows blotchy wear patches (the wear mask is too strong on metal). To tune: lower the wear on steel tints.
- Next, in plan order:
  1. Kits for the other 8 approved businesses: cloth, hardware, pharmacy, electronics and repair, sweets, tailor,
     stationery, closed. These need their fixtures from my share: glass cabinet, pegboard rack, repair bench, sewing
     table, sweets display, copier.
  2. The household kits (kit, palette, wear, retrofit tier, hearing-first items).
  3. The rest of my share in batches.

## Refinement for review (2026-12-08, his brief: bungalow v6 quality)

Sheet: `Sheet_D_Fitouts_Refined.jpg`. Rows: kirana A, kirana B, chai A, chai B. Columns: the footway, a customer at the
shutter, the counter close up, the keeper's view to the street, down the aisle.

### What changed

- **Kirana**
  - Three floor-to-ceiling racks, each stocked edge to edge as one grouped mesh: oil bottles, cartons, jars, tins
    and boxes in several facings, with an occasional gap where something sold out. A variant seed reshuffles them.
  - Two open grain sacks (rice, dal) with scoops in front of the counter, and a third sack (wheat) with drink crates
    on the otla.
  - A brand-painted glass-door drinks cooler.
  - Clear plastic jars on the glass counter, a 2300 weighing scale that speaks the weight, a cash box with a ledger,
    and sachet strips hung over the counter.
- **Chai**
  - A painted masonry preparation counter with a kota top: a two-burner stove, a 2300 solar induction ring, tea and
    sugar tins, a strainer on a hook, a cloth, a gas cylinder and a water bucket below.
  - On top: a 15-litre aluminium patila with chai at the brim, two serving kettles, a wire carrier of six glasses and
    biscuit jars.
  - A milk can and a water matka on a stand.
  - Steel benches, plastic stools (inside and on the otla), drink crates, three stocked wall shelves and a painted
    rate board with a 2300 speaker tag.
- **Both**
  - Kota-stone floor in 600 mm slabs, painted walls with a dado band and skirting, and a surface conduit run at 2.6 m.
    Linings are cut around every door, window and the shutter.
  - A ceiling fan, two LED battens, a switch board, a deity print and a wall clock.
  - A painted fascia sign, and the brass sound beacon by the shutter, the shop's hearing-first sound mark.
- **Owners**
  - Kirana A, "Patel Provision Store": an old family shop, green walls, dark teak racks, a red cooler and a red sign.
  - Kirana B, "Shree Mahalaxmi": newer, with cream walls over a tiled dado, honey racks, a blue cooler and a blue sign.
  - Chai A, "Ramesh": a blue stall with a yellow sign.
  - Chai B, "Gujarat Chai Corner": a pink stall with a green counter and a white sign.
  - The stock differs by seed between owners.
- **Metal wear** is now faint scuffs, no longer blotches: the wear mask is a quarter as strong on steel, aluminium and
  brass, and their base mottling is halved.

### Checks

All four pass the plan checks at r0.3: 28/28 spaces, every route and anchor, 0 door swings, 0 furniture in walls,
0 overlaps.
All 20 new items are inside their boxes and budgets at both LODs, with no zero-area faces.

### Geometry and draw calls per complete shop (shop room + otla; REPORTS/shop_stats.json)

| Shop | Objects | Triangles near (LOD0) | Triangles far (LOD1) | Draw calls as built | If the tints merge into one palette | Interactive pieces | Grouped stock |
|---|---:|---:|---:|---:|---:|---:|---:|
| Kirana A | 28 | 5,574 | 2,655 | 121 | 28 | 14 | 3 racks |
| Kirana B | 28 | 6,510 | 2,415 | 120 | 28 | 14 | 3 racks |
| Chai A | 32 | 2,932 | 1,678 | 90 | 32 | 17 | 3 shelves |
| Chai B | 32 | 2,942 | 1,688 | 90 | 32 | 17 | 3 shelves |

- Triangles fit the per-view furniture budget of about 60,000. A street of six kiranas seen at once is about 33,000
  near and 15,000 far.
- **Draw calls are the problem**: 90-121 per shop as built. Every patterned tint, for example the print master on
  packs, is its own material.
  - The fix is the palette route the bungalow v7 uses (IL.MERGE): one tint atlas over the shared masters. That gives
    one call per object, 28-32 per shop.
  - The grouped racks go further: one object each.
  - Not built yet. It belongs to the texture phase and needs approval.
- Physics: `REPORTS/physics_metadata.json` lists every placed item. For each it gives the class (Static, Movable,
  Heavy movable, Mounted, Anchored or Flexible), material, mass, breakable, function states, contents, and restock
  (per piece, or grouped stock replaced whole on the delivery day).
  - Jars, scale, cash box, kettles, patila, milk can, glass carrier, stools, crates and sacks are separate objects.
  - The rack and shelf stock is grouped.

### Not done yet

- Sign lettering needs a Gujarati text texture; the letters are blocks for now. That is texture phase.
- The shelf-edge price strips are plain.
- The eight other businesses and the household interiors wait for his review of this sheet.

## Final refinement and optimisation pass (2026-12-09, his brief of 2026-12-08)

Sheet: `Sheet_D_Fitouts_Final.jpg`.
- Rows 1-4: kirana A, kirana B, chai A, chai B, all **optimised**. Columns: the footway, the shutter, the counter, the
  keeper's view, the aisle.
- Row 5: kirana B from the street at 15 m (full detail against LOD1) and at 35 m (full detail against the LOD2 card).

### Realism

- **Packaging:** 40 original fictional brands on a shared shop atlas, with Gujarati and English labels.
  - Boxes carry the label on the front; bottles and tins have it wrapped round.
  - Each rack follows a planogram: one category per shelf, bulk cartons on top, oil and tins at the bottom. Runs of
    1-4 facings, a duller block behind for depth, gaps where stock sold out, small packs stacked two high.
  - The owner sets stock density (`fill`) and straightness (`tidy`).
- **Signs:** Gujarati over English, original names: Patel Provision Store, Shree Mahalaxmi General Store, Ramesh Tea
  Stall, Gujarat Chai Corner.
- **Chai equipment:**
  - A pot-bellied aluminium kettle with a domed lid, knob, rising spout and handle loop.
  - Faceted cutting-chai glasses with tea and froth, both loose and in the wire carrier.
  - A tapeli with a long handle on the second burner, a strainer, and clay kulhad stacks.
- **Everyday details:**
  - Shop calendars.
  - Tin-sign ads: one on the street pier, one inside.
  - Handwritten chalk rate boards in Gujarati and English.
  - A Sound-Pay payment tile: the 2300 terminal that speaks the amount.
  - A distribution board with its cable drop.
  - Tube lights, switch board, fan, clock and conduit, as before.
- **Owners differ** in layout, equipment, upkeep and age:
  - **Patel (A):** worn teak racks at 80 % stock, untidy; an old glass counter; gaddi; open grain sacks; a cash box
    and ledger; a family photo.
  - **Mahalaxmi (B):** slotted-steel racks, full and straight; a glass-and-aluminium counter with packs inside; an
    ice-cream freezer instead of sacks; keeper on a stool; Sound-Pay instead of a cash box; an ad instead of the
    photo; a cream tiled dado.
  - **Ramesh (A):** a worn blue masonry counter; glass carrier and loose glasses; matka; benches.
  - **Gujarat Chai Corner (B):** kulhad cups instead of glasses; stools instead of the second bench; a cold-drinks
    cooler instead of the matka; Sound-Pay; a green counter and pink walls.
- Metal wear stays at faint scuffs.

### Before and after (shop zone: the room and its otla). All Blender estimates, not Unity measurements

| Shop | Stage | Objects | Triangles | Material slots | Unique materials | Est. draw calls |
|---|---|---:|---:|---:|---:|---:|
| kirana_a | as built (LOD0) | 32 | 6,758 | 93 | 47 | 93 |
| kirana_a | materials folded (LOD0, unmerged) | 32 | 6,758 | 54 | 4 | 54 |
| kirana_a | optimised LOD0 (palette + atlases, static merged) | 27 | 6,758 | 46 | 4 | 46 |
| kirana_a | LOD1 (mid, one object) | 1 | 3,039 | 4 | 4 | 4 |
| kirana_a | LOD2 (far, street card) | 1 | 2 | 1 | 1 | 1 |
| kirana_b | as built (LOD0) | 30 | 7,330 | 94 | 37 | 94 |
| kirana_b | materials folded (LOD0, unmerged) | 30 | 7,330 | 53 | 4 | 53 |
| kirana_b | optimised LOD0 (palette + atlases, static merged) | 25 | 7,330 | 41 | 4 | 41 |
| kirana_b | LOD1 (mid, one object) | 1 | 3,244 | 4 | 4 | 4 |
| kirana_b | LOD2 (far, street card) | 1 | 2 | 1 | 1 | 1 |
| chai_a | as built (LOD0) | 39 | 3,536 | 93 | 38 | 93 |
| chai_a | materials folded (LOD0, unmerged) | 39 | 3,536 | 59 | 4 | 59 |
| chai_a | optimised LOD0 (palette + atlases, static merged) | 36 | 3,536 | 55 | 4 | 55 |
| chai_a | LOD1 (mid, one object) | 1 | 2,100 | 4 | 4 | 4 |
| chai_a | LOD2 (far, street card) | 1 | 2 | 1 | 1 | 1 |
| chai_b | as built (LOD0) | 40 | 3,490 | 93 | 40 | 93 |
| chai_b | materials folded (LOD0, unmerged) | 40 | 3,490 | 58 | 4 | 58 |
| chai_b | optimised LOD0 (palette + atlases, static merged) | 38 | 3,490 | 55 | 4 | 55 |
| chai_b | LOD1 (mid, one object) | 1 | 1,722 | 4 | 4 | 4 |
| chai_b | LOD2 (far, street card) | 1 | 2 | 1 | 1 | 1 |

Reading the table:
- **Materials:** 37-47 different materials per shop became **4**: the palette (the bungalow's shared palette), the
  shop atlas (labels, signs, prints), the set atlas (wood, fabric, grain, patterned tints) and the kota floor (kept
  for tiling).
- **Merging:** the static fixtures merge into one object: racks with their stock, counters, the prep counter, the
  matka stand and the wall and floor lining. Every movable, heavy and mounted item stays its own object with its own
  pivot. That is 24-37 objects per shop, which is why near-view calls only halve (93 to 41-55).
- **LOD1 (8-25 m):** one object, 4 calls, 1,700-3,200 triangles.
- **LOD2 (far):** the street card, 2 triangles and 1 call. It reads well at 35 m. It is darker than the live interior
  because the card is a flat render.
- **What is an estimate and what is measured:**
  - Draw calls here are objects x material slots, counted in Blender.
  - In Unity, the SRP Batcher makes calls that share these 4 materials far cheaper than separate materials; that is
    why setpass calls matter more than raw calls.
  - Real numbers need a measured Unity scene on a phone (Frame Debugger, profiler). That is part of the separately
    gated Unity integration, not done here.
- **One further option, not done:** put the palette, both atlases and the floor in one 2048 atlas. Every interactive
  item would then be exactly one call, with 1 material per shop, at the cost of one larger texture (about 2.7 MB as
  ETC2) and a step away from the bungalow's shared palette.

### Physics (schema agreed with the bungalow session)

- `REPORTS/props.json` in each shop uses the PropSpec.cs keys: id, cls, material, mass, com, hp, threshold,
  hit_scale, v_safe, fall_scale, stages, grabbable, mount, contents, spill_tilt_deg, screen. It also has restock
  (ignored for now; kept for the shop economy) and a per-shop placement.
- Static fixtures are listed separately and are not exported as props.
- Grouped stock (racks and shelves) is written off and restocked whole. Jars, glasses, kettles, pans, crates, sacks
  and stools are individual and interactive.
- Shop props are kept out of the bungalow prototype build until Ishaan has play-tested it.

### Ownership

- The six transferred bungalow items now live in `interior_library_set.py`.
- The bungalow session verified its v7 renders pixel-identical with them, then removed its copies.
- The utensils' tawa and kadhai now sit inside the 0.9 m width (they overhung by 0.06 m).

### Commands

    python3 -I Tools/blender/shop_atlas.py BuildingApproval/InteriorLibrary_v1/ATLAS
    python3 -I Tools/blender/fitout.py <shell> <kits...>
    building_model.py <shop> --interior-lib                    (source model + renders)
    shop_optimise.py <shop>                                     (optimised model, LOD1, card, OPT_ renders, optimisation.json)
    fitout_report.py <shop>                                     (shop_stats.json, props.json)

Texture request for Codex: `BuildingApproval/InteriorLibrary_v1/ATLAS/CODEX_TEXTURE_REQUEST.md`. The current atlas is
a procedural placeholder.


## The eight other trades and the single-texture test (2026-12-09, his approval of the same day)

Sheets:
- `Sheet_D_Fitouts_Trades.jpg`: cloth, hardware, pharmacy, electronics and repair, sweets, tailor, stationery and
  print-copy, and a closed shop. Each shown from the footway, the shutter, the counter and the keeper's place.
- `Sheet_Single_Texture_Test.jpg`: the same views with 4 materials and with one 2048 texture.

Kits are in `InteriorLibrary_v1/FITOUTS/<trade>.json`, one owner each for now, on the same shell. New fixtures:
- **Cloth:** `cloth_rack`, a floor-to-ceiling pigeonhole rack of folded bolts.
- **Tailor:** `garment_rail`, `dress_form`, `sewing_table` (a treadle table with a quiet 2300 motor).
- **Hardware:** `pegboard_tools`, `hardware_bins`, `pipe_bundle`.
- **Sweets:** `sweets_display` (three tiers of trays behind glass), `kadhai_big`.
- **Electronics:** `repair_bench` (ESD mat, soldering station, magnifier lamp, a diagnostic pad that plays a device's
  sound test), `phone_handset`.
- **Stationery:** `photocopier` (it reads a page aloud as it copies).
- **Closed:** `shutter_curtain`, the shutter pulled down with padlocks.

Each new fixture has both LODs, a budget, a box and a physics entry. The closed shop sits behind its shutter with a
to-let notice; inside, the racks are nearly empty and the counter worn.

Atlas v2 (`ShopAtlas_v2.png`/`.json`, 2048 x 1024, 88 cells) is v1 in the left half at the same pixels, plus:
- 24 more pack faces;
- 8 signs;
- a to-let notice, a sweet-box print, a green cross, a HEAR+ ad;
- tailor and copy rate boards.

All brands are fictional. "Xerox" and a real adhesive brand's Gujarati name were removed.

### Before and after: Blender estimates, not Unity measurements

| Shop | Objects | Triangles | Calls as built (materials) | Calls, 4 materials | Calls, one 2048 texture | LOD1 triangles | LOD1 calls (4 mats / one texture) |
|---|---:|---:|---:|---:|---:|---:|---:|
| kirana_a | 32 | 6,758 | 93 (47) | 46 | 28 | 3,039 | 4 / 2 |
| kirana_b | 30 | 7,330 | 94 (37) | 41 | 26 | 3,244 | 4 / 2 |
| chai_a | 39 | 3,536 | 93 (38) | 55 | 37 | 2,100 | 4 / 2 |
| chai_b | 40 | 3,490 | 93 (40) | 55 | 39 | 1,722 | 4 / 2 |
| cloth_a | 22 | 4,572 | 75 (40) | 23 | 17 | 2,044 | 4 / 2 |
| hardware_a | 24 | 5,454 | 64 (33) | 26 | 19 | 2,850 | 4 / 2 |
| pharmacy_a | 22 | 7,348 | 64 (27) | 24 | 18 | 3,068 | 4 / 2 |
| electronics_a | 25 | 5,012 | 69 (30) | 27 | 20 | 2,840 | 4 / 2 |
| sweets_a | 25 | 4,620 | 80 (40) | 28 | 21 | 2,226 | 4 / 2 |
| tailor_a | 22 | 2,584 | 69 (39) | 25 | 18 | 1,470 | 4 / 2 |
| stationery_a | 22 | 4,194 | 55 (24) | 25 | 18 | 2,428 | 4 / 2 |
| closed_a | 10 | 968 | 25 (18) | 10 | 6 | 604 | 4 / 2 |

- **One 2048 texture (`Tools/blender/shop_single_atlas.py`):**
  - Layout: the shop atlas in the top half, the set atlas bottom left, the palette bottom right (upscaled 2x so its
    colours stay apart for one more mip level).
  - Near calls fall by a further 26-40 %. LOD1 drops from 4 calls to 2.
  - Every UV stayed inside its region (0 clamped).
  - The look is unchanged (sheet).
- **Why it is 2 calls and not 1:** the kota floor keeps its own tiling material, because a repeating texture cannot
  sit in an atlas cell.
- **Cost:** one 2048 x 2048 texture per shop instead of three smaller ones. Estimated 2.7 MB with ETC2 and mips, or
  1.2 MB with ASTC 6x6.
- **The 4-material build is kept** (`<name>_optimised.blend`) next to `<name>_single_atlas.blend`. Choosing one for
  Unity is part of the separately approved integration; measure both on a phone there.

Glass renders opaque in Workbench: the sweets display and the glass counters read as solid fronts in these
previews. In Unity the glass material is transparent.
