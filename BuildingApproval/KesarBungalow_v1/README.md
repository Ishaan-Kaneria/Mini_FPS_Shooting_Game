# Kesar Bungalow v1

The player's family home in Kesar (about 2300 AD), made with the `blender-asset-creator` workflow
(`.claude/agents/blender-asset-creator.md`).

**Status: checkpoint 2, waiting for review.**
- Phase 1 was approved on 2026-12-08; its board and data are kept unchanged in `PHASE1_APPROVED/`.
- Phases 2-6 are done: the detailed layout, the editable low-poly model, the budget, QA and this review package.
- No Unity file was touched. No AI or paid service and no Studio job was used. Nothing is committed.

Open `Review.html`: it is self-contained, needs no network, and is git-ignored because it embeds the reference photos.

| Path | What |
|---|---|
| `PLANS/layout.json` | The single source: rooms, openings, windows, door leaves, stair, barriers, furniture, anchors, routes |
| `PLANS/10-13_detail_*.png` | Detailed plans: walls to thickness, door swings, furniture, routes, anchors |
| `PLANS/20-23_collision_*.png` | Collider footprints per level |
| `PLANS/routes.json` | Player and NPC routes as point lists (drawn in the model as ribbons) |
| `MODEL/KesarBungalow.blend` | The model: collections `01_Site` to `15_Review_Cameras`, plus `00_Module_Library` (shared modules marked as assets) |
| `RENDERS/` | 29 Workbench renders, labelled plans, the wireframe sheet; `cameras.json` and `edges.json` feed the labelled sheets |
| `REPORTS/PHASE2_LAYOUT.md` | The design, the changes since Phase 1, shared use, the collision plan, modules, **decisions for checkpoint 2** |
| `REPORTS/phase2_checks.md` | Reachability (player r0.3, NPC r0.4, NavMesh bake r0.5), routes, anchors, clear widths, collision seal, headroom |
| `REPORTS/phase4_budget.md`, `model_stats.json` | Triangles by part and collection, materials, draw calls, reuse, LOD plan |
| `REPORTS/phase5_qa.md`, `model_qa.json` | Model QA, and what was not checked |
| `REFERENCES/` | Third-party photos and drawings: **private, git-ignored**; credits in `SOURCES.md` |
| `PHASE1_APPROVED/` | The approved Phase 1 board, drawings, proposal and data |

## Rebuild

Everything can be regenerated from `layout.json`. The plans and checks take seconds and need no Blender; the model and
renders take about 20 s in Blender on two CPU threads under the heat guard.

```bash
python3 Tools/blender/house_plan_check.py BuildingApproval/KesarBungalow_v1          # plans, routes.json, checks
bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
     --python Tools/blender/kesar_bungalow.py -- BuildingApproval/KesarBungalow_v1    # .blend, renders, stats, QA
python3 Tools/blender/house_review_images.py BuildingApproval/KesarBungalow_v1       # labelled plans, wireframe
python3 Tools/blender/review_page.py BuildingApproval/KesarBungalow_v1               # Review.html
```

`Tools/blender/house_layout.py` is the shared reading of a layout. It derives walls, slabs, stairs, leaves and
colliders, and the checker and the Blender generator both use it. A change request becomes `KesarBungalow_v2/`
(a copy of this folder with its `layout.json` edited). This version stays as it is.

## Locked until you approve each one

- **Phase 7, AI enhancement.** **Phase 8, texturing and optimisation** (UVs, the shared material library, LODs,
  primitive collision). **Phase 9, Unity integration.**
- **Temporary PC walkthrough build.** Requested on 2026-12-08, to start only after Unity integration is approved:
  - It is a separate, temporary test neighbourhood holding every approved house (only this bungalow if it is the only
    one approved), with the normal first-person controller and the game's player size and movement.
  - It is kept apart from the production scenes, and the heavy build work runs on the Lightning Studio.
  - Each house is labelled. The start point is on the street. Every room, floor, balcony, terrace and roof is reachable
    through its intended entrance, with no debug commands.
  - Collision tests at corners, stairs, thresholds and joins while walking, sprinting, crouching and jumping, plus roof
    and visibility checks.
  - Deliverables: the playable build, its controls, and a short checklist of what was tested and any known bugs.
  - The KesarBuildingSet session asked to add its house types to the same neighbourhood once they are approved.
