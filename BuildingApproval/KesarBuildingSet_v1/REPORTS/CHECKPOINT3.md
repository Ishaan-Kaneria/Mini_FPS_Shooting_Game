# Checkpoint 3: C Row Houses, E Arcade Block, F Pol Khadki, G Mill Chawl (Blender blockouts)

Kesar Building Set v1, Phase 2, 2026-12-09, after your go-ahead (D and B approved). Same method and tools as
checkpoint 2. **Stopped here for your visual approval.** No Unity, no Studio, no textures, nothing committed.

Where to look: `Review.html`, then per type `RENDERS/Sheet_*.jpg`, `RENDERS/Labelled_Plan_*.jpg`, `PLANS/1x_detail_*.png`,
`PLANS/2x_collision_*.png`, `REPORTS/phase2_checks.md`, `MODEL/<Name>.blend`.

## Your decisions, as applied

| Decision | Where |
|---|---|
| Resident agent r0.3 | Every space, route and anchor in all four passes for the player and the resident (r0.3). |
| Row-house roofs separate, some connections | C: a 1.15 m steel rail on each party line; units 1+2 and 3+4 keep a 1.0 m opening, units 2+3 are closed. |
| Bazaar frontage keeps the footway clear | E: the arcade and its full-width steps are inside the plot; the 2.0 m footway is untouched. |
| Pol roofs tiled, some flat | F: houses 1 and 3 have clay-tiled gables front and back; house 2 is a flat roof terrace; the first-floor agashis join across all three. |
| Chawl gallery 1.5 m | G: every gallery is 1.5 m (open plinth edge at ground, 1.15 m parapet above). |
| Shared buildings: some interiors open | C units 1-2 open; E shops A (kirana) and B (cloth) open, C and D with shutters down, one flat per floor open; F house 2 open; G three homes open (W1, E3, W5). All others are complete inside with doors shut. |
| Compound 1.5 road / 1.8 elsewhere; gates inward; no invisible colliders | All four. |

## The four types

- **C Row Houses** (24 x 18.5, G+1 + roof): four mirrored 6 m units; front yard with car gate and wicket, otla, living,
  hall, dog-leg stair, WC, kitchen with back door to a rear yard, two bedrooms; a light slot shared between pairs.
- **E Arcade Block** (20 x 16, G+2 + roof): public colonnade arcade, four shops (two furnished, two closed shutters
  drawn as solid curtains), residents' lobby and common stair (3.6 m shop storey), two 2-bed flats per floor with
  balconies over the arcade, shared roof (solar, tanks, drying), service yard and gate on the back lane.
- **F Pol Khadki** (16 x 20): khadki gate with a small roof, court with chabutro and hand pump, three pol houses each
  otla - delo - chowk open to the sky (gallery beside it, rail above) - parsal - ordo / rasodu / bath; front room with
  jharokha window, meda, agashi.
- **G Mill Chawl** (26 x 32.5, G+2 + roof): 36 one-room homes (room + kitchenette), two bars across an 8 m court,
  stairs at the north end of each bar, shared wash and toilet block with sweeper door, common roof.

## Geometry and checks

| | C | E | F | G |
|---|---|---|---|---|
| Triangles | 17,402 | 8,780 | 8,402 | 16,792 |
| Objects | 285 | 189 | 147 | 267 |
| Draw calls (estimate: materials + leaves) | 103 | 100 | 81 | 120 |
| Spaces reached, player / resident r0.3 | 112 / 112 | 56 / 56 | 54 / 54 | 116 / 116 |
| Openings passable at r0.3 | 106 / 106 | 56 / 56 | 59 / 59 | 101 / 101 |
| Gaps, floor holes, loose tops; furniture in walls, overlaps, door swings | all 0 | all 0 | all 0 | all 0 |
| Least headroom | 2.57 m | 2.57 m | 2.57 m | 2.57 m |

Humanoid r0.5 fails almost everywhere, as in D and B (expected; that is why you chose r0.3).

## Tool changes (shared with D and B, which rebuild unchanged)

`kesar_set_detail.py` (the four layouts), `building_layout.py` (a stair ending below the roof gets no cabin; the
down-shutter collider; new furniture sizes), `building_check.py` (`walk: false` spaces are obstacles and not listed;
down shutters block), `building_modules.py` (closed shutter, column, hand pump, chabutro, tap stand, mat bed, stove
platform, roof-tile colour), `building_model.py` (tiled gable roof, eye views read from the layout). D and B layouts are
byte-identical and their checks give the same results as before.

## Open points

1. **Size**: C and G are about 17k triangles because they are many homes (4 and 36). The doors and windows are already
   shared meshes. A closed home could drop its interior partitions and furniture for a further cut. Do you want that?
2. **Draw calls 81-120**, mostly door leaves (55-95). Shut doors of closed homes could merge into the static mesh, and
   materials go into the atlas at the texture phase.
3. **Ramp at the arcade**: the steps run the full width. A 1:12 ramp for 0.45 m needs 5.4 m; it could go at one end.
4. **Pol tiled roofs** sit on a flat ceiling slab; the roof space under the tiles is closed and not walkable.
