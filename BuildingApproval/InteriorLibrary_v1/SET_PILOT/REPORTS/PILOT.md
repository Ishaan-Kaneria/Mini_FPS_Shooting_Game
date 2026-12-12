# Interior library pilot: the building set's 10 items

2026-12-08. Approved pilot (`KesarBuildingSet_v1/REPORTS/INTERIOR_INVENTORY_AND_PLAN.md`, section 7, step 3), built after
the Blender furniture direction was approved. Blender only, Workbench renders, under the shared lock (CPU 51-63 C).
Nothing committed, nothing uploaded, no AI, no Unity.

- Generator: `Tools/blender/interior_library_set.py`.
  - Imports the bungalow session's `interior_library.py` read-only: the shared masters, materials, `Mesh`, `block` and
    `lathe`.
  - Registers its items into `IL.ITEMS`, so `IL.make('almirah_steel')` works.
- File: `MODEL/InteriorLibrary_SetPilot.blend`: each variant at LOD0 (asset-marked) and LOD1.
- Renders: `RENDERS/Sheet_Pilot_Items.jpg`, a close-up and a LOD1 render per item, and `Sheet_D_Before_After.jpg`.
- Numbers: `REPORTS/set_pilot_stats.json`.

## Items (LOD0 / LOD1 triangles; all inside their blocking boxes, on the floor, no zero-area or duplicate faces)

| id | What | LOD0 | LOD1 | Budget | Variants shown |
|---|---|---:|---:|---:|---|
| `kitchen_platform_a` | masonry platform, stone top, open recesses, steel sink and tap (`width`, `sink`, `splash` params) | 156 | 110 | 400 | granite on white tile; kota stone on plaster, worn |
| `gas_stove_2b` | two-burner steel stove, pan supports, knobs | 106 | 42 | 150 | |
| `fridge_single` | single-door fridge, freezer line, handles, plinth | 98 | 72 | 200 | white; cream, worn |
| `almirah_steel` | Godrej-type steel almirah, two doors, key plate, cornice, legs | 144 | 114 | 200 | grey-green; maroon, worn |
| `shop_counter_a` | wooden counter, kota top, glass display face (customer side) | 106 | 66 | 300 | teak with glass; honey, plain, worn |
| `shop_shelf_bay` | empty 1.8 m wall bay, 5 shelves (stock stands on it) | 78 | 68 | 150 | |
| `stock_block_tins` | a shelf of tins: front row, printed block behind | 200 | 18 | 300 | |
| `stock_block_packets` | runs of boxes and packets | 100 | 100 | 150 | |
| `stock_block_cloth` | stacks of folded cloth | 160 | 40 | 300 | |
| `wc_western` | pedestal WC, cistern, water in the bowl | 164 | 118 | 200 | |
| *a kirana bay as placed* | bay + 4 stock blocks | 638 | | | |

- Materials: the shared six grayscale 512 masters, tinted. There are no new texture files; variants are tints plus wear.
- Exception: `kitchen_platform_a`'s tap rises 0.25 m above the 0.9 m counter top. The footprint is exact, so routes are
  unaffected, and the collision stays the counter's 0.9 m. Its box is declared 2.4 x 0.6 x 1.2.

## In D (a copy: `KesarBuildingSet_v1/D_ShopHouse_pilot_interior/`; D itself is unchanged)

- 24 placements:
  - the shop counter;
  - 3 shelf bays with 12 stock blocks;
  - 2 kitchen platforms and the stove;
  - the fridge;
  - 3 WCs;
  - the almirah in place of the second-floor wardrobe.
- The rest of the furniture stays as blockout boxes until session 68's items replace them.
- The shell, blocking boxes, routes and checks are unchanged.
- The shop counter's glass now faces the customers (`lib_rot` 0): the box is symmetric, so this is safe.
- Triangle and material counts:

| | D blockout | D pilot copy |
|---|---:|---:|
| Furniture triangles (whole house) | 2,076 | 4,134 |
| Of which the ground floor (shop) | | 3,446 including structure |
| Review materials | 34 | 59 |

- The extra materials are the tinted pilot materials. They are why one shared atlas, at integration, is needed to get
  draw calls down: the plan's section 9 per-view rules and session 68's atlas.

## Findings

1. The look is good for the cost: every item came in under budget, most at about half of it.
2. **Two items went over at first**: round tins (528 triangles) and rounded cloth stacks (1,440). They were rebuilt as
   one row of six-sided tins in front of a printed block, and as plain slabs. Stock is the high-count risk: a shop has
   12-20 stock blocks, so stock stays plain boxes and prints.
3. The shared `block()` leaves 4 zero-area faces in each rounded block, because corners of radius 0 collapse to a
   point. The set's `make()` cleans them (weld, dissolve, delete duplicates). Session 68 has been told; its file is
   its own.
4. Placing the pilot found a real fault in the data: the old blockout counter faced the shopkeeper. It is fixed in the copy.

## Next (needs his word)

- His look at the pilot sheets.
- Session 68 proposes that I also build the bungalow's service items, in my share:
  - an L-shaped platform with cabinet shutters;
  - a double-door fridge;
  - a gas cylinder;
  - kitchen utensils;
  - a washbasin with a mirror cabinet;
  - a shower set;
  - a wooden almirah variant;
  - a steel store rack;
  - a front-loading washing machine and the chokdi sink.
  This goes beyond the approved pilot, so it waits for his approval.
