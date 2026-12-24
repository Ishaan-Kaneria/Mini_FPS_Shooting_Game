# KesarGamingClub_v1: progress

Owner: art agent 8 (gaming club and arcade machines), a helper of the rules-keeper session. Brief: section "Agent 8" of
`Docs/direction/art/AGENT_BRIEFS_2026-12-24.md`. This folder is the only place this agent writes. It does not commit;
the keeper does.

## 2026-12-24: checkpoint 1, phase 1 (no Blender)

**Done:**
- **Site survey** from the frozen M4 map (read-only), the audit and ROADMAP_V2. It gives three candidates with ids,
  sizes, reserved purpose, street access and class, walking route and distance from SLT-000003, neighbours, advantages
  and disadvantages, and rule approvals: `SITES.md` and `sites.json` (computed by `tools/site_facts.py`).
  - A: SLT-000054, the closed shop on Manek Bazaar (16 x 6 m).
  - **B: SLT-001631, the vacant 18 x 12 m block-interior plot, recommended.**
  - C: SLT-000011, the Kesar Talkies ruin (50 x 45 m).
- **Site map:** `svg/site_map.svg`.
- **Measured provisional floor plan** for B, with the full interior list: `svg/plan_B_SLT-001631.svg`, `CLUB_PLAN.md`,
  data in `tools/plans.py`. There is a ground-floor plan for A in its D shell and a zoning plan for C, since the
  footprints differ a lot.
- **Cabinet specification** for the common frame VAW-1: `CABINET_SPEC.md`, `tools/cabinet.py`,
  `svg/cabinet_frame.svg` (elevations, anchors, player scale, day and night colour states) and
  `svg/cabinet_variants.svg` (4 original variants).
- **Full-club performance budget:** in `CLUB_PLAN.md`. It allows no per-machine light, camera or RenderTexture, and at
  most one shared game texture while a game is played.
- **Blender build plan**, written and not run: `BLENDER_PLAN.md`.
- `Review.html`, from `tools/make_review.py`. It is git-ignored, like every BuildingApproval html.

**Regenerate** (pure Python, from the project root):
`python3 BuildingApproval/KesarGamingClub_v1/tools/site_facts.py && python3 BuildingApproval/KesarGamingClub_v1/tools/make_review.py`

**Waiting on:**
1. Ishaan's plot choice (A, B or C) and whether the club is in M8 at all (it is optional in ROADMAP_V2).
2. The keeper: where Blender may run.
3. The rule points in `SITES.md` (WORLD-002/004/005: the height in the contract, the emergency door, any sign outside
   the slot).

**Next, once Blender is allowed:** step 1 of `BLENDER_PLAN.md` (the cabinet prototype, renders, FBX). Then stop for
approval.

**Not done, and not in this task:** Unity, the mini-game, the framework, edits to `kesar_changes.json`, the map or the
registry.

## 2026-12-24 (later): plot B provisionally approved

Ishaan provisionally approved **B, SLT-001631**. The Kesar Talkies (SLT-000011) stays untouched for future development.
Gameplay stays in M8.

**Done:**
- **Access and parking:** `svg/access_parking_B.svg`, with data in `tools/plans.py` (`ACCESS`, `PARKING`). The club is
  reached only on foot, by the 3 m lane through pol gate GTE-000012 on Vav Road. Proposed bays are data only:
  - `park.club.vav-s1`: a car bay on the south kerb at x -4250.2..-4244.2, about 110 m walk to the club door;
  - `park.club.vav-s2`: an alternate car bay;
  - `park.club.vav-2w`: a stand for six two-wheelers and cycles.

  They keep clear of the starter-car bay (ITEM-005, near -4288), the zebras X05/X06/X07, the lane mouth and the doors.
- **`plan_B.json`:** the plan with its local-to-world transform, for the Blender building and for later integration.
- **`tools/build_cabinet.py`:** the full isolated Blender script for the cabinet. It is not run; the outline is gone.

**Waiting on:** a laptop window for Blender (cabinet first), then his review of the layout and model before any
integration. Open rule points are in `SITES.md`.

## 2026-12-24 keeper (Ishaan's decisions)
- Plot B and a 6.0 m height limit provisionally approved; Kesar Talkies kept for later; no construction or Unity work before the right milestone and his approval.
- Emergency exit kept as exit-only, subject to verifying that it works physically (opens outward, push bar, clear 1.0 m route to the lane) and respects the frozen entrance rules: to be checked when the building is modelled.
- Vav Road bay `park.club.vav-s1` stays provisional. The two-wheeler stand moved off the footway into the kerb parking lane.
- `build_cabinet.py` publishes through `tools/publish_lib.py`: own staging folder per job, published only after validation passed and every step finished, stale `.part` files and old staging never published, interrupted publication recorded and repaired. Stand-in checks: `python3 -I BuildingApproval/KesarGamingClub_v1/tools/test_publish.py` (7/7 pass). Never run in Blender yet: no laptop window opened.
