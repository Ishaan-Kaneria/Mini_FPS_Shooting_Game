# Household interiors (Kesar Building Set, 2026-12-09)

Sheet: `Sheet_Homes.jpg`. Five homes on the two approved plans. Each home is data
(`InteriorLibrary_v1/HOMES/<id>.json`): a kit, a palette, a wear level and a 2300 tier (his tiers of 2026-12-08).

| Home | Plan | Household | Taste, upkeep | Tier |
|---|---|---|---|---|
| D_home_patel_kirana | D, above Patel Provision | grandparents, the shopkeeper and his wife, two children | traditional, lived-in | minimal |
| D_home_ambika_cloth | D, above the cloth store | the cloth merchant and his wife; son abroad | devout, worn | moderate |
| D_home_vani_electronics | D, above the repair shop | the repairman and his wife (a nurse) | modern, fresh | advanced |
| B_home_teacher | B | retired teacher and husband, a grandchild visiting | mixed, books | moderate |
| B_home_it_couple | B | two software engineers working from home | modern, new | highly futuristic |

## Rules held (so the approved plans and their checks stay valid)

- **Furniture:** every piece stays where the approved plan put it (type, place, turn). A home picks only the library
  piece and its finish (wood, fabric, sheet, wear), sized to the plan's blocking box.
- **Props:** they sit on furniture tops, never on the floor:
  - cooker, masala dabba, thalis, purifier and hob on the counter;
  - a trunk on the almirah;
  - a charge dock on the shoe rack;
  - books, a school bag or a laptop on the desk;
  - a voice hub on a side table;
  - a holo-diya in the mandir niche.
- **Walls:** chosen rooms get painted linings: skirting, an optional tile dado, the paint. Floors stay the building's own.
- **Checks:** building_check passes on all five: 28/28 placements, 0 overlaps, 0 swings, 0 furniture-walls.

## New household props (`Tools/blender/interior_library_home.py`)

Each has both LODs, a budget, a box and a physics entry in the PropSpec schema.
- **Everyday:** pressure_cooker, masala_dabba, steel_utensil_stack, tiffin_steel, water_bottle_steel, steel_trunk,
  books_stack, school_bag, radio_old, ledger_books.
- **2300 layer:**
  - **Hearing first:** a voice hub announces the room; the hob, purifier and dock speak or chime their state.
  - **Screens dim:** induction_hob, water_purifier, charge_dock, voice_hub, kitchen_robot_arm (advanced), laptop_fold,
    holo_diya (highly futuristic).

## Numbers: whole building, Blender estimates, not Unity measurements

| Home | Furniture objects | Furniture triangles | Building triangles | Materials | Estimated calls (unmerged) |
|---|---:|---:|---:|---:|---:|
| D_home_patel_kirana | 84 | 16,282 | 20,854 | 113 | 151 |
| D_home_ambika_cloth | 72 | 13,984 | 18,556 | 117 | 155 |
| D_home_vani_electronics | 72 | 13,790 | 18,362 | 91 | 129 |
| B_home_teacher | 57 | 10,506 | 16,586 | 89 | 122 |
| B_home_it_couple | 52 | 9,872 | 15,952 | 72 | 105 |

**Homes are not optimised yet.** The palette and atlas merge (shop_optimise.py) works only on the shop zone. Applying
it per home (static furniture merged per floor, movable pieces kept separate, a far card per window) is the next
step, with your go-ahead. The bungalow session's v7 merge is the model to follow.

## Commands

    python3 -I Tools/blender/household.py BuildingApproval/InteriorLibrary_v1/HOMES/<id>.json
    python3 -I Tools/blender/building_check.py BuildingApproval/KesarBuildingSet_v1/HOMES/<id>
    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/building_model.py -- BuildingApproval/KesarBuildingSet_v1/HOMES/<id> --interior-lib
