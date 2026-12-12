# Building conventions (shared by every Blender building)

Owner: the bungalow session, lead for shared building architecture, collision, navigation and the walkthrough
(Ishaan, 2026-12-08). Other building sessions follow this file. To change it, propose the change to the lead and Ishaan.
Measured facts come from the code; check them again before relying on them.

## Bodies that use a building

| Who | Size | Source |
|---|---|---|
| Player | Capsule radius 0.3, height 1.63; step 0.35; slope 50 degrees | `PlayerBodySettings.asset`, `FPSKitSceneBuilder` (`cc.*`) |
| Player jump | 1.5 m apex rise, `maxJumps` 2 (a double jump reaches about 3.0 m); fall damage off by default | `PlayerMotor` |
| Today's NavMesh (Humanoid, agent type 0) | Radius 0.5, height 2.0, slope 45, step 0.75 | `ProjectSettings/NavMeshAreas.asset` |
| Resident (prototype only, decision 2026-12-08) | Radius 0.3, height 2.0, slope 45, step 0.35 | Not in ProjectSettings. Approval is needed before any project-wide change |

The bake erodes walkable space by the agent type's radius, not by `NavMeshAgent.radius`. At 0.5, a 1.0 m door or a
1.1 m stair cuts the NavMesh. Check every layout at 0.3 (Player and Resident) and at 0.5 (Humanoid).

## Barriers and collision (decision 2026-12-08)

- **No invisible barriers.** Every boundary collider is the visible wall, fence, parapet, rail or gate at its real
  height. Do not use `guard_collider_top`. Only the v1 bungalow keeps it, and v1 is frozen.
- **Jumping is allowed where a real body could.** Each building's checks list every barrier with its height and drop,
  whether a single or a double jump clears it, and which raised surfaces can be reached. Any exceptional restriction is
  named and justified per barrier, in the building's report.
- **Parapets and rails are 1.15 m**, with gaps no wider than 0.15 m (CGDCR 2017, as read by the building-set session).
  The compound wall is 1.5 m on the road side and 1.8 m elsewhere. Gates open inward, never onto the road.
- **Simple collision:** boxes, plus one ramp per stair flight. Wall colliders run the full height. Closed doors and gates
  have colliders, and joins overlap by half a wall thickness so there are no slits. Movement goes only through the
  intended openings, and nothing loads or teleports between levels.
- **Door leaves are physical.** An open leaf stands at 90 degrees inside its swing. A leaf with `normally_shut` is bolted
  in daily use: routes treat it as shut, and renders and plans draw it shut.

## Layout data (`PLANS/layout.json`)

The schema is the bungalow's (example: `KesarBungalow_v2/PLANS/layout.json`). It holds rooms by level, openings
(`door`, `gate`, `open`, `steps`, `stairlink`, `rail`, and windows), barriers, the stair, furniture, anchors and routes.
Fields added on 2026-12-08:

- `leaf_widths` and `normally_shut` on door and gate openings (the main entrance is a 0.9 + 0.3 pair, the 0.3 leaf bolted).
- `navigation: {resident, humanoid}`. Its presence switches the checker to the v2 rules: Resident and Humanoid radii,
  physical leaves, barriers probed only below their real top, and the jump and traversal tables.
- Building-set additions, agreed: per-level `z`, a `stairs[]` list, a `steps[]` list, shutter openings, shop furniture,
  `plot`, and `frontage` (the edges that can touch a neighbour, such as party walls).

## Tools

| Step | Tool | Rule |
|---|---|---|
| Geometry derived from layout | `Tools/blender/house_layout.py` (bungalow); `building_layout.py` (general, building-set session) | The general one must reproduce the bungalow's `walls()` and `colliders()` for v2 exactly before anyone relies on it |
| Plan checks | `house_plan_check.py` / `building_check.py` | Reachability at three radii, routes, anchors, seal probes, floor holes, headroom, swings, furniture, jumping, traversal |
| Blender model | `kesar_bungalow.py` / `building_model.py` | Rebuilds from nothing; stats and QA come from the reopened file |
| Review | `house_review_images.py`, `review_page.py` | `Review.html` is git-ignored; reference photos stay private |

- Never edit another session's tool. Ask first.
- Frozen versions must regenerate byte-for-byte (v1 bungalow: `phase2_checks.md`, `routes.json` and the plan PNGs).
- A change request makes a new `_vN` folder; existing versions are never overwritten.

## Running Blender

- One heavy Blender job at a time across all sessions:
  `flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 --python <script> -- <folder>`.
- Use Workbench renders only, as JPEG. Check temperatures first. No Unity, Studio, paid or AI services without Ishaan's approval.

## Walkthrough export (W1, `Tools/blender/export_walkthrough.py`)

- Leaves: `Door_*` and `Gate_*` objects, each parented to a `HINGE_*` empty. Hinged leaves open by rotating the empty
  `open_deg` about its local Z. Sliding leaves (building set) open by moving the empty along its local X by `-slide_m`.
- `normally_shut` leaves stay shut. Sliding gates are also `normally_shut`, so whether the walkthrough shows them open is
  decided when those buildings join.
- Collider meshes are `COL_<level>_<kind>`; `COL_*_door` is dropped, because the posed leaves carry the door colliders.
- Not exported: routes, anchors, cameras, the module library and `16_Context` (ground, neighbours, scale car).
- Support for `slide_m` and `16_Context` is added to the export script only when D and B are approved for the walkthrough.

## Interior library (approved 2026-12-08; experiment awaiting visual approval)

- **Source:** `Tools/blender/interior_library.py`, one generator for every item. The library lives in
  `BuildingApproval/InteriorLibrary_v1/` (the `.blend` with asset-marked variants, renders, stats and texture masters).
- **Item ids** are permanent and lowercase with a role and a variant letter: `sofa_3seat`, `bed_double`,
  `dining_table_6`, `dining_chair`, `kitchen_platform_a`, `almirah_steel`, `shop_shelf_bay`.
- **Pivot and facing:** the pivot is at the floor centre of the footprint, width along x, back toward +y, in metres.
  The mesh never extends past the blocking box in `layout.json` (`type`). Layouts may add an optional `lib` id for the
  mesh, an optional `use_at` and `facing` for anchors, and the household fields `kit`, `palette`, `wear` and `retrofit`.
- **Collision:** one box collider per item, the blocking box.
- **Materials and textures:** grayscale 512 masters (weave, grain, stitch, print, quilt, wear) are shared by all items.
  Colour comes from material tints; variants are palette swaps or atlas offsets, never new textures.
- **Detail levels:** `lod0` (close) and `lod1` (beyond about 6 m, about half the triangles), both from the same
  parameters. A third level for the street (a box with textures) is still to come.
- **Budgets** (revised in the experiment report, pending Ishaan's view):

  | Item | LOD0 triangles | LOD1 triangles |
  |---|---:|---:|
  | Sofa or bed | 2,000 | 1,000 |
  | Chair | 500 | 250 |
  | Small item | 50-300 | |
  | Furnished house | about 25,000 | |

  Phone use is to be measured on a device before integration.
- **QA for every item:**
  - inside its blocking box;
  - nothing floating;
  - scale 1;
  - no inward faces;
  - triangle counts per detail level recorded in `library_stats.json`.
- **Per-view budget** (building-set plan, section 9; provisional, the walkthrough measures it): all furniture in view
  (every visible instance, neighbours included) stays within about 60,000 triangles and about 40 draw submissions on a
  phone. Visibility rules:
  - only the occupied building's current floor is drawn at LOD0;
  - other floors and neighbouring interiors are window cards;
  - shop fronts switch to LOD1 beyond 12 m;
  - small items are culled at 8 m.

  The walkthrough reports both the per-house and the per-view figure.
- **Household data:** each layout carries `kit`, `palette`, `wear` and `retrofit`. Retrofit tiers across the district
  are minimal 30%, moderate 45%, advanced 20%, futuristic 5%. Every home has hearing-first tech: door tones, audio
  beacons, tactile rails and voice hubs (building-set plan, sections 8.2 and 8.3, from Ishaan).

## Ownership transfer (Ishaan, 2026-12-08; confirmed as final the same day)

These six items move to the building-set session for future refinement: `basin_mirror_a`, `shower_set_a`,
`store_rack_steel`, `washing_machine_front`, `wash_sink_chokdi` and `utensils_kitchen_a`.

- Their current code is in `Tools/blender/interior_library.py`, written by the bungalow session.
- The building-set session may re-implement them in `interior_library_set.py`, registered under the same ids. Their
  pivots and blocking boxes stay the same, so the bungalow keeps working.
- It registers its versions with `IL.ITEMS[id] = fn`; `setdefault` would keep the old ones.
- When it does, the bungalow session renders v7 with the new versions and compares them against the current ones. Only
  after that check does it delete its own copies from `interior_library.py`.
- Until then, the existing versions stay as they are.

## Wall and floor finishes (preview, v5)

- Codex's full-colour base maps are in `BuildingApproval/KesarFinishes_v1/`.
- Materials are shared: white tint, metallic 0, no emission. Wallpaper roughness is 0.8; terrazzo roughness is 0.55.
- Floors use continuous planar UVs across thresholds, 2 m per square, with the mirroring baked into the UVs. Mirroring
  in the UVs means any engine wrap mode works.
- Feature wallpaper goes on one wall per room at most: full height, at its true proportion, never repeated vertically.
  Neighbouring walls are warm ivory paint.
