# Kesar Building Set v1

Six more building types for Kesar beside the Kesar Bungalow (`../KesarBungalow_v1`, run by another session):
B Two-Bed House, C Row Houses, D Shop-House, E Arcade Block, F Pol Khadki, G Mill Chawl.

**Status: Phase 1 done, waiting at checkpoint 1.** Nothing modelled; no Blender, Unity or Studio work; nothing committed.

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
