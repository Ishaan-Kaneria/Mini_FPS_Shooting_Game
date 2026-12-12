# Phase 5: quality checks (v2; same checks, rerun on the v2 model)

The model is checked in Blender (`REPORTS/model_qa.json`, run on the saved and reopened `.blend`). The layout is checked
in Python (`REPORTS/phase2_checks.md`, from `Tools/blender/house_plan_check.py`). The renders were looked at one by one.

| Check | Result |
|---|---|
| Save, reopen | Done: the script saves `MODEL/KesarBungalow.blend` (about 300 KB), opens it again, and runs every check below on the reopened file. |
| Scale and dimensions | Plot and compound wall: x -7.6 to 7.6, y -0.2 to 24.1 (15.0 x 24.0 m plot plus wall thickness). The outer faces of the house walls are at x ±5.615, y 5.885 to 20.115, exactly the 11.0 x 14.0 m footprint plus half of each 0.23 m wall. Top of the water tank 10.2 m. 1 unit = 1 m, Z up, street toward -Y. |
| Transforms | Every mesh at scale 1 (0 exceptions). Rotation is used for furniture, windows and the hinge empties. |
| Duplicate faces | 0 in 4,727 faces. |
| Zero-area faces | 0. |
| Face orientation | Every box, prism and profile is wound outward by construction (the winding was checked algebraically for each generator). The renders with **back faces culled** (`RENDERS/QA_Backface_Culling_*.jpg`) show no holes, so no face points inward. |
| Faces flush against another solid | 447 of 4,689 face rays hit the back of another solid within 0.3 m. By pair, they are: wall tops kept under the slabs (kept on purpose so cutaways and plans show the cut), window frames sitting in their jambs, sunshades on the walls, the grille on the fence base, the balustrade against the columns, and furniture backed against walls. These are contacts, not errors. A merge-and-weld pass in Phase 8 removes them. |
| Hidden faces | Faces fully inside another wall, slab or the plinth were dropped when the mesh was built: wall ends inside crossing walls, wall bottoms on floors, the plinth underside. The rest are listed in the row above. |
| Floating or sunk objects | 0. Every floor-standing piece sits on its floor to within 1 cm. Wall-mounted items (screen, shelf, voice box) and the hanging swings are excluded and checked by eye. |
| Walls meet floors and ceilings | Every wall and header top meets a slab. Floors exist under every walkable cell (`phase2_checks.md`). |
| Openings | Real gaps in the walls: 15 door and gate openings (19 leaves) and 20 windows (13 glazed, 4 vents, 3 jali), each with a sill and a header. Windows are shared modules by size. |
| Doors and gates | 19 leaves, each parented to a `HINGE_` empty on its hinge line. Local Z is the hinge axis, and `open_deg` holds the opening angle and direction. The cutaway and interior renders open the doors to about 77° (85% of `open_deg`); the collision preview shows them shut. None swings into furniture. |
| Roof | `07_Roof` (slab, parapets, the mumty) and `07_Roof_Equipment` hide together without moving anything. The cutaways use exactly that. |
| Furniture placement | No piece cuts a wall. No door swings into furniture. The routes keep 0.4 m clear of every blocking piece. |
| Movement routes and clear widths | Player and NPC reach all 42 spaces and all 12 anchors. Widths are in `phase2_checks.md`; the narrowest are the 0.9 m wet-room doors. |
| Collision seal | 0 gaps along every room and terrace edge, 0 along the plot boundary, 0 floor holes (sampled). |
| Triangle budget | 9,242 furnished. Target 5,000-12,000: pass. |
| Renders | 29 renders and 4 labelled sheets, each one looked at. Workbench flat shading and no shadows: stencil shadows streaked on the open low-poly shells, so they were turned off. |

## Not checked (and why)

- **Unity behaviour of any kind**: collision, the NavMesh bake, capsule-against-capsule contact, NPC avoidance in doors,
  lighting and performance. These are for Phase 9 integration. Nothing here claims Unity compatibility.
- **Intersections between different objects** beyond the contacts above (for example a chair sinking into a table).
  These were checked by eye in the plan and interior renders only.
- **Mesh manifoldness.** The shells are open on purpose (hidden faces culled). Phase 8 rebuilds them for export.
- **The 1.15 m parapet rule** comes from the other session's reading of CGDCR 2017. I did not read the PDF myself.
