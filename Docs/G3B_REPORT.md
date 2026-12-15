# G3b report: designs in their slots (2026-12-14)

Approved by Ishaan on 2026-12-14. Confirmed by Studio job 20261214-071524-check (all five steps passed in 900 s). G3b runs on terrain B (mesh chunks); A is frozen at `terrain-a-frozen`. The work ran on the
Studio only, with no laptop runs. It stops here, before G4.

## Result

`FPSKitBatch.VerifyWorldGenG3b` (first run): **16 passed, 0 failed, 2 held for your decision, 3 pending (graphics)**; after the corrections stage below: **23 passed, 0 failed, 0 held**. G1, G2 and G3a pass
in the same job. Job ids and the full numbers are in `Build/WorldGen/g3b/g3b-report.json` on the Studio and in the job logs
under `Build/Cloud/<job>/logs/`.

What was built: two new generator stages and their check.

- **`placements`** gives one record per slot, keyed by the slot's frozen id (WORLD-006). Each record holds the design and its
  contract hash, the frame (front-centre origin, across/away axes, yaw), the site level, the ground range, the plinth class,
  the skirt, and each entrance's walking height, drop and risers.
- **`plinths`** builds the meshes for:
  - base skirts on uneven ground;
  - entrance steps where a door needs more than one riser;
  - WORLD-004 placeholders: a post-and-rail fence following the ground, a 2 m gap at every entrance, no fence over water,
    and a sign beside the doors.
- **The scene `WorldG3b_B_MeshChunks`** is built on G3a's B scene. Every designed slot gets an instance of its design's one
  shared model (WORLD-003), with the per-copy roof overrides applied. Plinth meshes come per tile, with colliders. Placeholder
  signs show text from the rule data.

## His conditions

| Condition | Where it stands |
|---|---|
| **Approved designs in their slots (WORLD-001/002)** | All 1,042 slots are placed. 800 copies of 21 models stand in their slots. Footprints match their contracts to 1 mm and doors to 1 mm (G3B-01, 02, 11a). Editing one design rebuilds only the cells holding its copies; all 8 of 8 copies get the new contract and no other design changes (G3B-06). Undo restores the output exactly. Swapping one slot's design rebuilds only that slot's cell and keeps its id and frame; swapping back is exact (G3B-07). |
| **Reserved slots get "coming soon" placeholders (WORLD-004)** | 217 placeholder slots, each with a fence, a door gap and a sign whose text comes from the rule's `placeholder_text` (for example "Gathering space - coming soon"). All are secured, and no other slot or street surface sits on their land (G3B-05). One approved design, **Closed shop (`design.D.closed-a`, 25 slots), has no exported model yet**. Those slots keep their contract and state, and show "Closed shop - coming soon" until the model exists. |
| **Recheck the three plinth sites** | All three were rechecked on the B surface (G3B-04). SLT-000250 (bungalow): 0.32 m range, plinth, 0.34 m skirt. SLT-000012 (development placeholder): 0.31 m, so the fence follows the ground. SLT-000225 (stationery shop): 0.30 m, plinth, 0.32 m skirt. On B: 823 designed slots are level and 2 need a plinth; none needs stepping. The largest skirt is 0.40 m; 12 skirts are over 0.3 m. 352 doors have a single riser of at most 18 cm at the plot edge, and no door needs steps out into the street. No door is below its walking surface. |
| **Building state follows Save v2 and the rules; the game keeps loading the old save** | Building state is keyed by placement id and part id, never stored inside a design (WORLD-007). All 825 buildings, 825 doors and 825 storage parts saved through Save v2 resolve again, and the occupied slots are exactly the placements (G3B-08). A swap that drops a storage part is reported, and its items go to spare storage rather than being deleted. The game still loads the v1 save; switching over waits for after G3b, as you said. |
| **Collision prepared ahead of time before dropping the CPU copy** | Confirmed **not** prepared ahead of time: `Prebake Collision Meshes` is **off** in Player Settings. All 27 mesh colliders (streets and plinths) keep their CPU copy, so nothing was dropped (G3B-12). Turning prebaking on is a project-wide build setting: your decision. |
| **D Shop-House: pilot only, then stop** | **No building was optimised here**: no LOD, no merging. The models are placed as approved. |

## Also checked

- **Entrances.** All 1,415 entrances are nodes of the walking graph and joined to it. 1,405 have their own entrance link. 10
  doors stand directly on a walk and are cut into it (G3B-03).
- **Regression.** Terrain, water, massing and street outputs are byte-identical to G3a in the same job: 216 of 216 (G3B-09).
- **Roof overrides (WORLD-003).** 360 per-copy overrides were applied (water tank, stair head room); none failed to match.
- **Inspection context hidden in the world.** The inspection models carry their test scene's street context in front of the
  plot (1 to 24 renderers per design), so it is hidden on placement. The playable Patel Kirana also carries its test scene's
  neighbours: 297 `NB_*` renderers plus the closed shop next door (`VOL_access_closed_shop`, `COL_closed_shutter`,
  `PICK_closed_soap`). These are hidden in the world only; the approved model is not changed.
- **Model frame.** The export frame matches the derivation: the model's +z points away from the street, with no mirror.
- **Building fabric** stays within 0.17 m of the slot. The 0.17 m is the compound wall's base footing.
- **Landmark visibility with buildings (measured).** Each design is treated as a block at its height limit, so these are
  upper bounds on blocking. Kesar Qila is seen from 23 of 351 G2 observers (7 %); Vara Spire from 88 of 351 (25 %). With terrain
  alone, both were seen from all 351. Every ghat top still sees the Spire (6/6), and 3 of 6 see the Qila.
- **Cost of the 3 x 3 tiles with full models.** This is why the D pilot matters. In total: 29.7 M triangles, 344 k renderers
  and about 562 k draws before batching (interiors included, no LOD). The worst tile, T_032_053, has 6.1 M triangles and
  96 k renderers. This is far beyond what a phone or the laptop can draw. Nothing should be played in this scene until the
  per-type optimisation the D pilot proves has run.

## Corrections stage (2026-12-14, his final decisions)

`VerifyWorldGenG3b` after the corrections: **23 passed, 0 failed, 0 held, 3 pending (graphics)** (Studio job
20261214-083143-check; full chain in the G4 job). His decisions and how they were carried out:

1. **G3B-H1, site ground cut at the plot (G3B-13, G3B-17, G3B-18, G3B-19).** `WorldBuildings.PrepareAll` makes one prepared
   world asset per design variant (`Assets/FPSKit_Generated/WorldBuildings/`, generated, git-ignored), from the inspection
   export; the Blender sources and the exports are untouched. Site-ground meshes (`COL_site_floor`, `ST_Ground_Surfaces`,
   `ST_tactile_strip`, listed in `WorldPlan/contracts/g3b_contracts.json`) are clipped to the plot polygon (Sutherland-Hodgman,
   positions, normals, UVs and colours interpolated). The yard inside the plot is kept: 222 m2 per D shop, 599 m2 per
   B house, 1,060 m2 for the C row-houses. Where an export has no ground at site level (B's car bays under the canopy,
   1,116 and 1,133 lattice points; the bungalow's porch, 112; F's side passage, 34), the plinth stage now lays a **site slab**:
   the whole plot, 3 cm below the site level, so it never doubles the model's own walking surface. In the world: 48,282 of
   48,282 lattice points have ground at site level (none floating, none buried, no other copy's surface, no duplicated
   surface), no hole 0.5 m outside any plot edge (2,692 points), and 1,197 of 1,197 entrances walkable (a step of at most
   0.2 m). An entrance's outside height is now the real surface outside the door (a footway stands a 0.19 m kerb above the
   walking graph's node), read from the street pieces' own height rules.
2. **G3B-H2, rooftop fixture allowance (G3B-14).** Structural heights stay within every contract's limit (the largest:
   D 12.15 of 12.5 m, E 12.45 of 12.5 m). Water tanks and stair head rooms may rise up to 2 m above it. Both heights are
   recorded per design (structure / total): B and C 8.85 / 10.44 m, D 12.15 / 13.74 m, E 12.45 / 14.04 m, G 11.85 / 13.44 m,
   bungalow 9.13 / 10.20 m, station 10.26 / 10.26 m. **Coverage limit: 25 % of the plot** (approved 2026-12-14), measured as the fixture
   footprint (union, 0.25 m raster). The measured shares are 4.9 % (B), 14.5 % (D), 21.8 % (C row-houses, four tanks) and
   at most 21.8 % anywhere. Total height is what collision, landmark visibility and placement checks use. The allowance and
   the percentage are in `WorldPlan/contracts/g3b_contracts.json` (the frozen `designs.json` is unchanged); you approved
   the percentage on 2026-12-14, and the request to add both to WORLD-005's parameters is in `Docs/rules/REQUESTS.md`.
3. **Collision prebaking is on** (`bakeCollisionMeshes: 1`). Rollback and the comparison: `Docs/optimisation/COLLISION_PREBAKE.md`
   and the D pilot report. CPU mesh copies are kept everywhere for now (G3B-12: 18,067 mesh colliders, 1,139 with a CPU
   copy); none is discarded until every system that reads them is checked.
4. **Test-scene dependencies (G3B-15).** The Patel Kirana is its standalone export (`D_home_patel_kirana`, from
   `types_extra.json`), applied by a model override in the contracts supplement. Its 297 test-scene neighbours (`NB_`), the
   adjacent closed shop and the test street are not in any prepared asset: 0 `NB_` objects, and 0 of 1,711 asset dependencies
   lead to the prototype scene's files. Context outside the plot (street grilles, tactile strips, gates on the street) is left
   out in preparation and listed per design. The closed shop now has its own model (`D_ShopHouse_closed_a`).
5. **Landmark visibility with the buildings as built (G3B-10).** From M4's own observer points only
   (`WorldPlan/export/m4_observers.json`: 1,527 major-road points every 250 m within 7 km, 48 ring-road points, 73
   neighbourhood public spaces), physical obstruction only (atmosphere is separate, WORLD-009):

   | | terrain only | earlier estimate (blocks at height limit) | buildings as built (total height) |
   |---|---|---|---|
   | Kesar Qila, all 1,648 | 1,360 (82.5 %) | 1,250 (75.8 %) | 1,257 (76.3 %) |
   | Qila, major roads / ring / public spaces | 1,259 / 29 / 72 | | 1,218 / 29 / **10 of 73** |
   | Vara Spire, all 1,648 | 1,396 (84.7 %) | 1,318 (80.0 %) | 1,327 (80.5 %) |
   | Spire, major roads / ring / public spaces | 1,293 / 30 / 73 | | 1,269 / 30 / **28 of 73** |

   By district (built / terrain / observers): the neighbourhood's district, bazaar-ghats, sees the Qila from 21 / 118 / 118 and
   the Spire from 49 / 118 / 118; hill-society sees the Spire from 6 / 6 / 22 (terrain). Every other district is unchanged by
   the buildings (only the first neighbourhood is built). **Decision for you:** inside the built neighbourhood the
   four-storey frontages hide the Qila from most public spaces (14 %) and the Spire from 38 %, below M4's skyline aim of
   60 % of public spaces. Options: accept it inside dense bazaars; open sight lines at chosen chowks (a layout change); or
   raise the landmarks. The layout and the landmark heights are unchanged until you decide.

## Pending (needs graphics or a device)

- Draw calls, batches and SetPass counts with buildings: recorded in the first development build made for another reason
  (for example the D pilot), as you decided.
- The rendered look of placed designs, plinths, steps, fences and signs.
- Frame time and memory with buildings, on the laptop (only with your approval) and on a 4 GB phone.

## Changes outside the generator

- `Tools/Cloud/cloud-sync.sh` now also sends the 8 approved `layout.json` files that `designs.json` names (456 KB in total).
  The contracts read their plots from these files. The rest of `BuildingApproval/` (1.8 GB) stays on the laptop.
- G1's test 7 ("restoring the slot regenerates only its cell") now accepts the slot's placement stages regenerating in the
  same cell. G3A-19 also allows the two new stages.

## Next

G4 (collision, navigation, vegetation) and the D Shop-House pilot, both authorised 2026-12-14: `Docs/G4_REPORT.md` and
`Docs/D_PILOT_REPORT.md`.
