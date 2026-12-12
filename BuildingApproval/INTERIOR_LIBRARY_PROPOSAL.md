# Proposal: realistic interiors for Kesar buildings (furniture and household items)

Status: **proposal only.** Nothing is generated, no credits are spent, and nothing is uploaded. The bungalow v2 (its
architecture, layout and lighting) is unchanged. Written 2026-12-08 by the lead building session, together with the
building-set session.

## 1. The problem

Today's furniture is made of boxes: about 1,600 triangles for 68 pieces, all flat colours. It reads as a plan, not a
home. Ishaan wants:

- rounded edges and real shapes;
- cushions and fabric folds;
- detailed furniture and appliances;
- everyday Indian household items: steel utensils, brass lota, matka, gas stove, pressure cooker, mattress rolls, a
  charpai, and so on.

## 2. The options

| | Tripo AI | Meshy AI | Manual Blender (procedural scripts, as now) |
|---|---|---|---|
| How | Text or image to 3D, in the cloud | Text or image to 3D, in the cloud | Our own Python generators: bevels, subdivided cushions, cloth-sim folds baked down |
| Visual quality, first output | Good silhouettes and organic forms; details often fused or melted (legs, handles) | Similar, with strong textures; same fused-detail problem | As good as the time put in; clean, exact parts |
| Geometry | Dense triangulated mesh. Has a reduce/low-poly option; topology is messy and parts are welded | Same. Has a remesh option to a target face count | Clean quads, separate parts, known triangle count, our own LODs |
| Textures | Baked colour, often with lighting baked in; usually one texture per object (about 2K) | Colour plus PBR maps; one texture set per object | Shared trim sheets and atlases (512-1024) across the whole library, as `ASSET_OPTIMIZATION.md` asks |
| Variants (colour, size, worn or new) | One generation each, and the textures must be redone | Same | Parameters: one script gives many households |
| Scale and pivots | Arbitrary: needs fixing by hand | Arbitrary | Exact metres, pivots on the floor, collider boxes from the same numbers |
| Cost | Free tier: about 200 credits a month; paid Pro is about $16-20 a month | Free tier: 100 credits a month; Pro $20 a month, Studio $60 | No money; more of our time per item |
| Licence | Free outputs: attribution, Tripo keeps the IP, and some Tripo pages say non-commercial. Paid: commercial use, private models | Free outputs: CC BY 4.0, public, and downloads may be limited. Paid: commercial use, private | Ours outright |
| Other risks | Cloud upload of the prompts or images; training-data provenance is not public | Same | None |

**4 GB Android phones.** Neither AI tool is phone-ready out of the box. Raw outputs are usually tens of thousands of
triangles, each with its own 2K texture set, so a single sofa could cost more than the whole furnished bungalow does
today (9,242 triangles). Every AI piece would need four steps in Blender before it could ship:

1. decimate or retopologise to the budget below;
2. split fused parts and fix the scale and pivot;
3. rebake onto a shared atlas, removing the baked-in light;
4. add LODs and a box collider.

That clean-up is the real cost, and the experiment measures it.

**Proposed budgets** (to be confirmed against `Docs/ASSET_OPTIMIZATION.md`):

| Item | Triangles at LOD0 | LOD1 |
|---|---|---|
| Sofa | 1,500 | 400 |
| Bed with mattress, pillows and sheet | 1,500 | 400 |
| Dining set (table and 6 chairs) | 2,000 | 600 |
| Small items | 50-300 each | none: culled beyond about 8 m |

Textures come from 2 or 3 shared 1024 atlases (fabric, wood, metal and ceramic) for the whole library, not one per piece.

## 3. Recommendation: a hybrid, with manual Blender as the backbone

- **Manual procedural Blender for the furniture that makes up most of a room:** sofas, beds, tables, chairs, cupboards
  and shelves.
  - Each is one script with parameters (size, style, fabric, wear), so households vary without new modelling.
  - Bevels, rounded cushions, a few cloth-simulated folds baked into the low-poly mesh, and normal maps for stitching
    and weave. This is free, owned outright, and fits the phone budget by construction.
- **AI as a concept and blockout aid, and for irregular organic items that are slow to model:**
  - brass vessels, a clay matka, a pressure cooker;
  - plants and baskets;
  - crumpled bedding and draped cloth.
  - Each one goes through the Blender clean-up and rebake before it enters the library.
  - Only paid-plan outputs, so licensing is clean, and each one goes in `LICENSES.md`.
- The experiment below decides whether AI is worth a paid month. If the clean-up costs as much as modelling,
  manual wins.

## 4. A shared interior library for all Kesar buildings

- **One library:** `BuildingApproval/InteriorLibrary_v1/`.
  - Each item has a generator or source file, a budget sheet, renders, and a `.blend` asset marked for Blender's asset
    browser.
  - The bungalow and the building set both link from it; neither keeps its own copy.
- **Variety without duplication: household kits.** A kit is a list of items plus a material palette, chosen per house
  from the same items:
  - *elder couple, traditional* (charpai, brass, wooden almirah);
  - *young family, middle income* (sofa set, steel cupboard, TV unit);
  - *shopkeeper above the shop* (stock crates, a small diwan);
  - *mill-worker chawl room* (a mattress roll, steel trunk, one-burner stove);
  - *2300 upgrade layer* (a charge dock, a smart water filter, a home robot dock), added on top of any kit.
- **Ownership, so nobody builds the same item twice:**
  - **Lead (bungalow session):** living, bedroom and dining furniture; the shared atlas and material palette; the budget
    and QA rules.
  - **Building set:** kitchen and appliances; shop and stock items; storage; bathroom; utility (washing, water tanks).
  - **Shared:** small everyday items, by a list split in the library index.
- **Interface for both sessions:**
  - floor pivot at the item's footprint centre;
  - its size in `layout.json` comes from the library item;
  - the plan checker reads a blocking box per item, so routes and swings stay checked;
  - item ids are permanent (`sofa_3seat_a`, ...).

## 5. Proposed experiment: sofa, bed and dining set (needs approval)

Make each of the three items three ways, all to the same budget, and compare them side by side.

| Track | What | Cost |
|---|---|---|
| A. Manual | New procedural generators: a 3-seat sofa with loose cushions, a double bed with a folded sheet and pillows, a dining table with 6 chairs | Free, about 1 day |
| B. Meshy | Text-to-3D, text prompts only (no project files, no reference photos uploaded) | Free tier for the look only (CC BY, not shippable), or 1 month Pro ($20) for shippable output |
| C. Tripo | Same prompts | Free tier for the look only (not shippable), or 1 month Pro (about $16-20) |

Each output is then:

1. optimised in Blender to the budget, with LOD1 and the shared 1024 atlas;
2. placed in the bungalow v2's living room, a bedroom and the dining room, **in a copy** (`KesarBungalow_v3_interior_test/`),
   never in v2;
3. rendered under the same lighting and camera.

The report compares:

- raw and optimised triangle counts;
- texture memory;
- hours spent on clean-up;
- licence and provenance;
- a close-up and a room shot of each item.

Optionally, the best set goes into the W1 walkthrough copy for a look at eye level (one Studio build, after asking the
multiplayer session).

**Decisions for Ishaan**

1. Approve the experiment.
2. Choose how AI is used: free tiers for evaluation only (no shipping, zero cost), or one paid month of one or both
   tools (about $20 each), or manual only.
3. Agree that prompts are text only: nothing from the project and no reference photos are uploaded.

## 6. Agreed with the building-set session (2026-12-08)

The split is accepted: the building-set session owns kitchen and appliances, shop and stock, storage, bath and utility.

Items its houses add:

| Area | Items |
|---|---|
| Shop | shop counter; gaddi with a bolster; spice display; sack stack; shop shelf; sign board; rolling shutter; handcart; weighing scale |
| Utility and roof | meter board; dry and wet bins; chokdi wash sink; washing machine; clothes line; water tank; solar rack; outdoor AC unit |
| Outdoor (shared) | jhula; charpai; bicycle; planter; tulsi |
| Small items (shared) | kitchen jars and steel utensils; pooja items; shoe pile; gas cylinder |

How layout.json will refer to the library:

- Each piece of furniture keeps its `type`, which is the checker's blocking box.
- Each also gains an optional `lib` id, which is the mesh.
- Library pivots sit at the floor centre of the item.
- `rot` 0 means the item's back faces +y.
- These fields are added only after Ishaan approves.
