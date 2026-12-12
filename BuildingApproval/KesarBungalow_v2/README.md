# Kesar Bungalow v2

The Kesar family home: 15 x 24 m plot, three bedrooms, an open 3 x 3 m court, year about 2300.
v2 applies Ishaan's checkpoint-2 decisions of 2026-12-08 (`REPORTS/V2_CHANGES.md`). v1 is kept unchanged in `../KesarBungalow_v1/`.

**Status: v2 ready for review.**
- Nothing in Unity, the Studio, AI or paid services, and nothing is committed.
- The walkthrough is a proposal waiting for approval: `../WALKTHROUGH_PROPOSAL.md`.
- Shared rules for every building: `../CONVENTIONS.md`.

| File | What |
|---|---|
| `Review.html` | Review page, self-contained (git-ignored: it embeds private reference photos) |
| `PLANS/layout.json` | The only source: rooms, openings, leaves, barriers, stair, furniture, anchors, routes, navigation radii |
| `PLANS/10-13_detail_*.png`, `20-23_collision_*.png`, `routes.json` | Detailed plans, collider footprints, routes (generated) |
| `MODEL/KesarBungalow.blend` | Editable low-poly model (generated; edit the layout or the script, not the file) |
| `RENDERS/` | Workbench renders: cutaways, routes, exterior, interiors, collision, QA |
| `REPORTS/V2_CHANGES.md` | Decisions applied and results |
| `REPORTS/phase2_checks.md` | Reach, routes, anchors, widths, seal, headroom, jumping, Resident traversal |
| `REPORTS/phase4_budget.md`, `phase5_qa.md`, `model_stats.json`, `model_qa.json` | Geometry budget and QA |
| `REFERENCES/` | Private reference material (git-ignored, never for the game) |

Rebuild (repo root; one Blender job at a time, under the shared lock):

    python3 Tools/blender/house_plan_check.py BuildingApproval/KesarBungalow_v2
    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/kesar_bungalow.py -- BuildingApproval/KesarBungalow_v2
    python3 Tools/blender/house_review_images.py BuildingApproval/KesarBungalow_v2
    python3 Tools/blender/review_page.py BuildingApproval/KesarBungalow_v2

Still locked, each needs its own approval:
- AI enhancement;
- texturing and optimisation;
- the Unity walkthrough;
- project-wide navigation settings;
- production integration;
- cloud jobs.
