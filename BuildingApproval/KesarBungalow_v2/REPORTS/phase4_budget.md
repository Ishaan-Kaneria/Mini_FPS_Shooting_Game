# Phase 4: geometry budget (v2) (measured in the saved and reopened `MODEL/KesarBungalow.blend`)

Source: `REPORTS/model_stats.json`, which `Tools/blender/kesar_bungalow.py` writes after it saves the file and opens it again.

**Target:** furnished bungalow 5,000-12,000 triangles. This is a provisional target from the agent spec, not a device
measurement. `Docs/ASSET_OPTIMIZATION.md` sets texture sizes for buildings (512-1024, shared sets) but no triangle
number yet.

## Totals

| Part | Triangles | Vertices | Objects |
|---|---:|---:|---:|
| Structure (site works, plinth, walls, doors, windows, roof, floors, stairs, gates and fence, utilities) | 7,344 | 5,900 | 128 |
| Furniture | 1,606 | 1,216 | 68 |
| Vegetation (2 trees, shrubs, planters) | 292 | 196 | 9 |
| **Furnished model** | **9,242** | **7,312** | **205** |
| Not counted: ground surfaces, street and neighbour context, the scale car | 92 | | |
| Collision preview (boxes and 4 ramps, never shipped as a render mesh) | 4,680 | | 402 colliders (398 boxes, 4 ramps; v1 had 445 with the invisible caps) |

The furnished model is **within the 5,000-12,000 target**: 77% of the upper bound.

## By collection

| Collection | Triangles | Objects |
|---|---:|---:|
| 01_Site | 42 | 3 |
| 02_Foundation | 70 | 2 |
| 03_Exterior_Walls (walls, parapets, verandah columns, jali balustrade) | 1,676 | 12 |
| 04_Interior_Walls (and the court rails) | 898 | 8 |
| 05_Doors | 592 | 16 |
| 06_Windows (frames, glass, jalis, sunshades) | 1,674 | 49 |
| 07_Roof | 212 | 4 |
| 07_Roof_Equipment (solar canopy, AWG, AC units, tank) | 162 | 5 |
| 08_Floors | 66 | 2 |
| 09_Staircases | 448 | 6 |
| 10_Furniture | 1,606 | 68 |
| 11_Gates_and_Fencing | 1,412 | 14 |
| 12_Garden | 292 | 9 |
| 13_Utilities | 92 | 7 |

Where the triangles go: **windows (18%), the exterior walls (18%), furniture (17%), and the gates and fence (15%; the
grille bars, each a four-sided prism)**. These are also the places to cut in a LOD.

## Materials and draw calls (estimate, not measured in Unity)

- **25 flat-colour materials**, one per category: plaster (exterior and interior), plinth, floor, wet floor, terrace,
  stone, two woods, metal, jali, two fabrics, mattress, white, steel, solar, tank, foliage, trunk, soil, yellow, screen,
  glass, and grass for the site. These are review colours only. Phase 8 maps them onto the shared material library.
- **About 62 draw calls** for the whole house:
  - 25 when every static mesh is merged by material;
  - 37 for the 19 door and gate leaves, kept as separate objects so they can swing.
  - Merging the static parts by floor as well (for culling), as `ASSET_OPTIMIZATION.md` asks, would raise the 25 to
    about 60. Interior culling should pay that back.

## Reuse and instancing

- 52 shared meshes are used 152 times (v2: the main door is one 0.9 m and one 0.3 m leaf instead of two 0.6 m). The most repeated:
  - chair: 11;
  - planter: 8;
  - nightstand: 6;
  - 1.0 m door leaves: 7; 0.9 m: 3 (the v1 report said 5 each: a slip, the model was the same);
  - 1.2 m sunshade: 5;
  - fence grille bay: 5;
  - shrub: 5.
- They are Blender assets in `00_Module_Library`, ready to reuse in the next house types (the KesarBuildingSet).

## LOD plan (not built: only after the base design is approved)

| LOD | Use | Content | Rough triangles |
|---|---|---|---:|
| LOD0 | Inside the plot, interiors | This model, retextured | about 9,000 |
| LOD1 | Same street, about 15-60 m | No furniture; windows as dark inset quads; grille and jali as alpha cards; doors and interior walls removed and the openings shut | about 1,800 |
| LOD2 | Beyond about 60 m | Massing boxes (house, mumty, porch), the compound wall as one strip, a card for the canopy | about 250 |

On a 4 GB phone a street of ten such plots at LOD1/LOD2, with only the player's own house at LOD0, stays well under
50,000 triangles. That is planning arithmetic; it has not been measured.
