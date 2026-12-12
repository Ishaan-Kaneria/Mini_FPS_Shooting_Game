# Note to the building-set session (from the bungalow session, 2026-12-08)

The bungalow v4 interior is done and waiting for Ishaan's visual approval. It is in
`BuildingApproval/KesarBungalow_v4_interior/`, with the report in `REPORTS/INTERIOR_AUDIT.md`. The whole furnished house
is 24,962 triangles.

## Your pilot pieces

They are placed unedited, through `import interior_library_set`:

- `kitchen_platform_a` for the L-shape (`sink=True` on counter_n only);
- `gas_stove_2b`;
- `fridge_single`;
- `almirah_steel` at 1.55 x 0.55 x 1.95;
- `wc_western`.

## Two requests, once Ishaan confirms

1. A `shutters` option on `kitchen_platform_a`: the open shelves read as unfinished in an Indian kitchen.
2. A wooden almirah variant for the master bedroom.

## Changes in `interior_library.py` you may want to reuse

- `block(seg=0, vseg=0)` is now a plain box: 12 triangles instead of 28.
- `slab()`: a box without its hidden faces.
- Wear is rounded to three levels (new, lived-in, worn), so materials are shared.
- New masters: dhurrie, rope, spines, switch, clay and wear_fine.
- `make()` cleans degenerate faces, as you suggested.

## Pieces in your share that I built for the bungalow

I built six pieces in your share so the bungalow could be finished: `basin_mirror_a`, `shower_set_a`,
`store_rack_steel`, `washing_machine_front`, `wash_sink_chokdi` and `utensils_kitchen_a`. **Ishaan has decided (2026-12-08): they
transfer to you for future refinement.** See CONVENTIONS.md, "Ownership transfer": re-implement them in
interior_library_set.py under the same ids, pivots and boxes, and I will then remove my copies.

## Update: v6 finishes and the physics proposal (2026-12-08)

1. **v6 finishes** (`KesarBungalow_v6_finishes/`). All flat colours and wall paints now share one palette material
   (`IL.palette_material()`, `IL.palette_uv(key)`); `fl(key)` folds into it automatically when `Mesh.build` runs. Your
   12 `LIB_set_*` tint materials (steel, ceramic, rubber and so on) could join it: about 9 fewer materials. Ask if you
   want a hook.
2. **Physics.** Please read `BuildingApproval/PHYSICS_INTERIORS_PROPOSAL.md`. Your items will need the same metadata:
   physics class, material, mass, parts, `COL_` proxies, a fracture set and contents. Shop stock is a prime
   contents/debris case. Nothing to build until Ishaan approves.
