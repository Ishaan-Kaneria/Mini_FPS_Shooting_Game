# Kesar Bungalow v7: approved v6 look, stair terrazzo, materials 69 → 50

Ishaan approved v6 on 2026-12-08 as the visual baseline. v7 is v6 with:
- matching terrazzo on the stair treads and landings;
- the material reduction he approved, with no visible degradation and with household variation, material
  individuality and realistic wear preserved.

The v7 changes switch on only with `--v7`, so v4, v5 and v6 still rebuild exactly as approved.

## Numbers

| | v6 | **v7** |
|---|---:|---:|
| Materials | 69 | **50** (22 of them are v2 architecture materials, kept as approved) |
| Draw calls (estimate) | about 104 | **about 85** |
| Triangles (preview, finishes as overlays) | 25,630 | 25,702 (+72: 36 tread and landing quads) |
| Triangles with finishes on the existing faces (Unity) | 24,962 | 24,962 (the tread quads become the treads' own top faces) |

## What merged, and why it doesn't show

1. **Near-flat tints join the palette.** The building-set session's steel, dark steel, almirah grey and maroon, white
   and cream enamel, ceramic, white tile and the plaster shelf were 92–97% flat colour. They now point at palette
   swatches, which removes 7 materials. Granite, kota stone and the printed shop stock keep their textures.
2. **One book-spine texture** instead of five, one per shelf row. Books now come in mixed, muted cloth bindings, as on a
   real shelf, instead of one colour per row. **This is the one intentional visible change:** compare `FP_Study`.
3. **One stitch atlas** instead of three. Each cotton colour has its own band, so piping still matches its cushion.
4. **One lived-in wear level** per house for wood and cotton. Before, the house had a "new" and a "lived-in" version of
   honey sheesham, maroon cotton and painted white. Wear is still shown, at the lived-in level, and differs between
   houses: another household can be new or worn.

## Evidence

- Every camera was compared pixel by pixel against v6. The **median difference is 0.02 of 255**: identical to the eye.
- The largest differences:
  - the study (the books, intended);
  - the plan sheets (1.3, from flat-shaded details);
  - the kitchen (0.9: the fridge and the open shelves lose a faint 3–5% mottle).
- Side-by-side pairs are in `RENDERS/COMPARE/`, with the new stair views `FP_Stair_Up` and `FP_Stair_Landing` (v6 left,
  v7 right).

## Stair

- Terrazzo is on all 36 tread, mid-landing and top-landing surfaces of both flights.
- It uses the same world grid and mirroring as the floors, so it lines up with the stair foot and the first-floor
  landing.
- The risers stay light cream.

## Still possible

The other 22 materials are v2 architecture (walls, glass, metal, jali, slab edges). Folding their flat colours into the
palette too would reach about 35. That changes the approved architecture materials, so it waits for a separate decision.
