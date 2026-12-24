# Blender build plan (written, not run)

No Blender has been run for this folder. The cabinet script `tools/build_cabinet.py` is written in full but has never
been run (only syntax-checked). It runs only through `Tools/blender-batch.sh`, which refuses until Ishaan opens a laptop
window:

`flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 --python BuildingApproval/KesarGamingClub_v1/tools/build_cabinet.py -- BuildingApproval/KesarGamingClub_v1`

How the script behaves:
- It reads every number from `tools/cabinet.py`.
- It writes only into this folder: `Blend/`, `Export/`, `Renders/` and `stats.json`.
- It writes `.part` files and renames them only at the end, so a job the launcher stops keeps the last good outputs.
- It exits 1 if any check fails.

## Step 1: the cabinet prototype (independent of the plot choice; the brief allows it before his plot pick)

1. Build VAW-1 from `tools/cabinet.py`:
   - the frame, the separate screen, the emissive strips, three control modules and the payment terminal;
   - the 4 variant panel sets, the anchors and sockets, the collision box, and LOD1 and LOD2.
2. Run the checks from the reopened file (`stats.json`). The list is in `CABINET_SPEC.md`.
3. Make Workbench JPEG renders:
   - day;
   - night (flat emission colours; true glow needs EEVEE, which needs approval);
   - player scale (the 1.80 m body and the 1.63 m capsule);
   - the four variants in a row;
   - a dusty close-up;
   - a top view with the stand zone.
4. Export FBX per variant into `Export/`. Nothing goes into `Assets/`.
5. Update `Review.html`, then **stop for his cabinet approval.**

## Step 2: the club building (only after he picks the plot)

1. Write `PLANS/layout.json` in the shared schema (`CONVENTIONS.md`), from `tools/plans.py` for the chosen plot. It
   includes the rooms, openings with `leaf_widths` and `normally_shut`, barriers, furniture with `lib` ids, anchors
   and routes.
2. Check the plan with the general tools (`building_layout.py`, `building_check.py`) at radii 0.3 and 0.5. Ask their
   owner before relying on any change to them.
3. Model it to the Building 1 standard (`kesar-building-standard`):
   - limewash, stone plinth, oxide band, terrazzo, the teal dado;
   - doors on hinges with separate casings;
   - a real fridge;
   - weathering and dust;
   - distance versions at 28 / 32 / 90 m.
4. Use existing library items (benches, desks, chairs, fridge, counters) where they exist. Any new item gets a new
   permanent id.
5. Render day and night and a player-scale view, report triangles and draws before and after, then stop for approval.

## What is blocked on Blender

- The editable `.blend` cabinet and its FBX exports.
- The day and night renders, the player-scale render, the dusty view and the variant row.
- Measured triangle counts. The numbers in the spec are budgets until they are measured.
- The club building model and its renders (this also waits on the plot choice).

## Estimate of the Blender work

| Job | Agent work | Blender runs | Blender CPU (2 threads, headless) |
|---|---|---|---|
| Cabinet prototype (step 1) | about 5-8 h | 8-12 runs: build, checks, renders | about 30-45 min in total; a single run is 1-4 min |
| Club building on B (step 2) | about 12-20 h (the audit gave 15-30 h for venue design including Unity) | 10-15 runs | about 1-2 h in total |
| The same on A | about 6-10 h (fit-out in an existing shell) | 6-10 | under 1 h |
| The same on C | about 30-45 h | 20+ | 3-4 h |

Heavy Unity work (import, packing, walkthrough numbers) is not part of this folder. It goes to the Studio through the
Unity session after approval.
