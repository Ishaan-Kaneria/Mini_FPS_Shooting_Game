# Kesar Building Set v1

Six more building types for Kesar beside the Kesar Bungalow (`../KesarBungalow_v1`, run by another session):
B Two-Bed House, C Row Houses, D Shop-House, E Arcade Block, F Pol Khadki, G Mill Chawl.

**Status (2026-12-08): checkpoint 2.** Phase 1 approved (snapshot in `PHASE1_APPROVED/`). D Shop-House and B Two-Bed
House are modelled in Blender and wait for visual approval (`REPORTS/CHECKPOINT2.md`, `Review.html`). C, E, F and G are
still Phase 1 layouts. No Unity or Studio work; nothing committed.

Phase 2 (D and B), from the repo root, Blender jobs one at a time under the shared lock:

    python3 -I Tools/blender/kesar_set_detail.py BuildingApproval/KesarBuildingSet_v1
    python3 -I Tools/blender/building_check.py BuildingApproval/KesarBuildingSet_v1/D_ShopHouse      # and B_TwoBedHouse
    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/building_model.py -- BuildingApproval/KesarBuildingSet_v1/D_ShopHouse
    python3 -I Tools/blender/building_review_images.py BuildingApproval/KesarBuildingSet_v1/D_ShopHouse
    python3 Tools/blender/review_page.py BuildingApproval/KesarBuildingSet_v1

`python3 -I Tools/blender/building_check.py --regress` proves the general reader against the bungalow v1 and v2.

- `Review.html`: the approval board (self-contained, open in a browser). Git-ignored.
- `REPORTS/SET_PROPOSAL.md`: purpose, what the references teach, the six types, dimensions marked C / S / E, shared
  modules, the 2300 direction, budgets, open questions.
- `REPORTS/SET_CHECKS.md` and `<Type>/REPORTS/plan_checks.md`: reachability, openings, stairs, rooms, code checks.
- `<Type>/PLANS/layout.json` + PNGs: plans per floor and a section (generated; do not edit by hand).
- `REFERENCES/`: private reference images and papers with `SOURCES.md` (git-ignored, never for the game).

Regenerate (from the repo root):

    python3 -I Tools/blender/kesar_set_layouts.py BuildingApproval/KesarBuildingSet_v1
    python3 -I Tools/blender/set_sheet.py BuildingApproval/KesarBuildingSet_v1
    python3 Tools/blender/review_page.py BuildingApproval/KesarBuildingSet_v1

Changes after approval go into `KesarBuildingSet_v2`; v1 is never overwritten.
