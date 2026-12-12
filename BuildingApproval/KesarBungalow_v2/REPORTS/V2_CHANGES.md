# Kesar Bungalow v2: checkpoint 2 decisions applied (2026-12-08)

v2 is a new folder. `KesarBungalow_v1/` is kept unchanged: the shared tools still regenerate its checks, routes and
plans byte-for-byte (compared after every tool change today).

## Decisions and what changed

| # | Ishaan's decision | Applied in v2 |
|---|---|---|
| 1 | No universal invisible barriers. Physical boundaries; jumping allowed where appropriate; exceptions documented | `guard_collider_top` removed. Colliders are the visible barriers only: 402 shapes (398 boxes, 4 stair ramps), down from 445 in v1. A jump table lists every barrier (`phase2_checks.md`, "Barriers and jumping"). **No exceptional restriction is needed** |
| 2 | Prototype a separate Resident agent (r 0.3); keep the 0.5 m agent; validate before adopting | The checks run the player (0.3), Resident (0.3) and Humanoid (0.5, unchanged). A new table covers every opening, stair and indoor-to-outdoor transition. `ProjectSettings` is untouched. The real test is planned for the walkthrough (`../WALKTHROUGH_PROPOSAL.md`) |
| 3 | Parapets 1.15 m | Kept (already 1.15 in v1) |
| 4 | Asymmetric 0.9 + 0.3 m main entrance | Two leaves: the 0.9 m leaf in daily use and the 0.3 m leaf bolted (`normally_shut`). Plans and renders draw the bolted leaf shut; routes treat it as shut |
| 5 | Accept the staircase, gate, furniture and circulation changes | Kept as they were in v1 |

There is also one data fix: the roof `stairlink` marked y 12.5, the south end of the stair box. It now marks y 16.0,
where the upper flight arrives. No geometry used the old value.

## Results (plan model, 0.1 m grid)

- **Reach.** Player 42 of 42 spaces, Resident 42 of 42, Humanoid 11 of 42. All 12 anchors reach both the player and
  the Resident.
- **Traversal.** Resident passes 52 of 52 openings and transitions; Humanoid passes 13 of 52. The tightest openings for
  the Resident are listed below.

  | Opening | Clear width in daily use | Margin each side |
  |---|---|---|
  | Main door (0.9 m leaf; the open leaf stands in the opening by its 0.04 m) | 0.86 m | 0.13 m |
  | Wet-room doors | 0.86 m | 0.13 m |
  | Room doors, back door, store door | 0.96 m | 0.18 m |
  | Wicket gate | 0.95 m | 0.175 m |

  The Unity test should watch these first.
- **Routes.** The player route is 51.8 m, street to roof. The resident route is 56.7 m (v1: 57.2), porch to kitchen to
  back door to utility to passage to gate.
- **Stairs.** Riser 0.167 m, tread 0.27 m, pitch 31.7 degrees. Flights are 1.08 and 1.14 m clear, minimum headroom
  2.57 m. This is within both bake limits (slope 45, step 0.75), the proposed Resident step (0.35) and the player
  (step 0.35, slope 50).
- **Seal.** 0 gaps. Room edges are probed at +0.5 and +1.5 m. Terrace, balcony and court-rail edges are probed at
  +0.3 and +0.8 m, under the real barrier top. The plot boundary is probed at 0.3 and 1.2 m with the gates shut. There
  are 0 floor holes, 0 loose wall tops, 0 swings into furniture and 0 furniture cutting walls.

## What a jump can do (no invisible caps)

PlayerMotor's jump rises 1.5 m, and a double jump reaches about 3.0 m. Fall damage is off by default.

- **Cleared by a single jump:**
  - every 1.15 m parapet and rail;
  - the 0.9 m verandah jali.
- **Cleared only by a double jump:**
  - the 1.5 m front fence;
  - the 1.8 m side and rear walls (also standable: 0.23 m wide).
- **Standable tops a player can reach:**
  - the parapets (0.23 m);
  - the gate piers;
  - the porch canopy (2.90 m, by a double jump);
  - the stair-cabin roof (2.55 m above the roof terrace, no parapet, a 9 m drop to the east).
- **Not reachable:**
  - the roof from the first-floor terraces: a 4.15 m climb including its parapet;
  - the balcony from the canopy, without a run-up across a gap.

These are believable for a real body that can jump this well, so nothing extra is blocked. Whether the stair-cabin roof
needs a parapet is an open design question, not a collision one. A real mumty usually has none, and the 2300 roof
canopy could carry a low rail if the walkthrough shows players falling.

## Unchanged

- The furnished model is 9,242 triangles, 7,312 vertices and 205 objects.
- 25 materials and about 62 draw calls.
- 52 shared meshes used 152 times. Swapping the main door's two 0.6 m leaves for a 0.9 and a 0.3 changes no count.

## Tools

The same tools serve v1 and v2. A layout with a `navigation` block switches on the v2 rules: Resident and Humanoid
radii, physical leaves, real-height barrier probes, and the jump and traversal tables. Without one, the output is
exactly v1's. Shared rules for every building are in `../CONVENTIONS.md`.
