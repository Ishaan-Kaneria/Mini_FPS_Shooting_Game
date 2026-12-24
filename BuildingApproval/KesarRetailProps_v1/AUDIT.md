# Kesar retail props v1: audit (art agent 6, 2026-12-24)

Read only. Nothing outside this folder was changed. No Blender, no Unity.

## Sources read

| Source | What matters for this collection |
|---|---|
| `.claude/skills/kesar-shop-interactions/` (Kirana v3, approved 2026-12-09) | The shop rules every asset must serve: a column is `count` of `capacity` real closed units; prompts only on the customer side (access box, `face`); doors and glass block pickup until opened; the glass is its own part (`FRIDGE_glass`) for later breakage; names and brands fictional; ids stable (`shop.kesar.dNN.<shop>/<rack>/<slot>`). |
| `.claude/skills/kesar-building-standard/` (Building 1, approved 2026-12-16) | Copies only, never save approved blends; doors open clear of everything; insides finished; shared atlases with clamped uvs; sharp edges above 48 deg; moving things keep their own objects; a check must fail on an untextured material. |
| `BuildingApproval/PatelKirana_01_Review/` | Building 1. `Refine/refine.py` 9b has the self-checkout till (`KIOSK_body`, `KIOSK_screen`, 0.52 x 0.30, 1.42 m tall). `Refine/Goods.tsv` (37 goods, fictional brands: Basin Fizz Cola, Nimbu Lemon Soda...). The cooler opens through the library `visi_cooler(door=False)` plus a glass leaf. |
| `Tools/blender/export_kirana_proto.py` | Kirana v3 fridge naming: `FRIDGE_door` (hinge empty), `FRIDGE_glass`, `FRIDGE_frame`, `FRIDGE_gasket`, `FRIDGE_handle`, picks JSON with `kind`, `access`, `face`. **The v3 glass is a closed 6 mm box: two transparent faces stacked in one object.** The new counter avoids that (see SPEC.md). |
| `BuildingApproval/PhysicsProto_v1/README.md` (approved 2026-12-08) | Simple box colliders (a capsule for round things); grab up to 6 kg; 20 awake bodies, 12 m radius; material-specific impact sounds. The scale and terminal follow this (`_ph` specs in the shop library: scale 3 kg, payment tile 0.4 kg, movable, screen breaks). |
| `Docs/demo/jobs/` (DEMO_JOBS.md, jobs.json) | Job 2 `job.mehta-mithai`: pick-up at the sweet shop SLT-000026 otla point (-4173.80, 141.345, 1160.75, facing 270), "a box of kaju katli", dropped at the **Mehta row house** SLT-000315, 50 credits. The parcel is logical today. |
| `Docs/OBJECT_INTERACTION_AND_STORAGE.md` | Definition id vs instance id (`I-<world>-<counter>`), one authoritative location per instance, storage by placement + part (WORLD-007), the physical parcel plan (section 8), five open rule questions. |
| `Docs/direction/audit/SHOPS_OBJECTS_ECONOMY.md` | Names this shop "Mehta Sweets", steps S0-S7 and D1-D6, findings 7 (no sweet is locked behind a door) and 8 (kaju katli has two ids and two prices). |
| `WorldPlan/export/m4_map.json` | SLT-000026: `lot:f.bazaar-w@61`, shop-house, `design.D.sweets-a`, 3 storeys, plot 6 x 16 m on Manek Bazaar west side, entrances (-4172.5, 1163.75) and (-4172.5, 1160.75), region R_08_13. Pharmacy is SLT-000024, `design.D.pharmacy-a`, the same D Shop-House two plots south. |
| `BuildingApproval/KesarFinishPass_v1/SHOPS/D_ShopHouse_sweets_a/PLANS/layout.json` | Ground floor plan (below). |
| `BuildingApproval/KesarSet_v2/Out/D_ShopHouse_sweets_a/D_ShopHouse_sweets_a.json` | The current export: 163 picks, a self-checkout kiosk, 43,807 triangles, packed 32,593 near / 2,041 LOD1 / 429 LOD2. |
| `Tools/blender/interior_library_shop.py`, `shop_shelves.py` | The existing `sweets_display` (2.0 x 0.68 x 1.05, budget 1,700), `sweets_trays`, the `SWEETS` table, `visi_cooler`, `scale_digital`, `payment_tile`, `cash_tray`, `chai_prep_counter`, `kadhai_big`. |
| `BuildingApproval/InteriorLibrary_v1/ATLAS/` | ShopAtlas_v2 (2048 x 1024, 128 px cells, 88 cells), Codex request: Gujarati first, fictional brands only, no scannable QR, "Sound-Pay" is the world's payment brand, the ear or wave glyph. |
| Lane E1 worktree (read only): `Assets/Resources/KesarObjects.json`, `KesarObjectData.cs`, `KesarObjectLocation.cs` | Object definition fields; categories food, drink, hardware, clothes, parcel; storage kinds fridge 6, almirah 8, cupboard 6, shelf 4 slots; `size_m` is Unity x, y (up), z. `Docs/direction/e1/` is empty. |
| Lane E2 worktree (read only): `Docs/direction/e2/INTERFACE.md`, `KesarCurrency.cs` | `KesarPrice(currency, long minor)`, digits from data, prices are data on the item or the shelf, shops sell only in the region's local currency, payment id `buy:<basket id>`, refunds `refund:<basket>:<line>`. No currency file yet. |
| Rules `Docs/rules/catalog/item.json`, `econ.json` | ITEM-001 (one category per item type; behaviour by category), ITEM-002 (each copy has manufacture and expiry dates), ITEM-003 (drinks only spoil twice as fast outside a fridge), ECON-004 (demo credits), ECON-005..008. |

## The shop as it is (design.D.sweets-a, ground floor, design-local metres, x across, y away from the street, z up)

- Shop room x -3.0..0.6, y 1.8..8.6, floor +0.45, storey 3.3. Clear inside about **3.43 x 6.6 m** (inner faces about
  x -2.885..0.543, y 1.92..8.54; to be measured in the Blender copy).
- Rolling shutter 3.0 m centred at x -1.2 on y 1.8. Godown behind (y 8.6..11.0), shop WC to the east.
- Fit-out today: `sweets_display` at (-1.85, 3.25), 2.0 x 0.68, faces the street; `chai_prep_counter` with kadhai and
  patila at (-1.85, 4.15), 1.6 x 0.6; `visi_cooler` at (0.18, 2.35) facing west; two farsan `kirana_rack`s on the west
  wall at y 5.75 and 7.6; two stools on the east wall; scale at (-1.1, 3.45); payment tile at (-2.7, 3.47); the
  self-checkout kiosk access box (-0.9..0.5, 3.5..5.2) facing west.

## Findings

1. **No room for a shopkeeper.** The display's back is at y 3.59 and the prep counter's front at y 3.85: a 0.26 m gap.
   A standing person needs 0.75 m at least (NPC radius 0.3). The kiosk's access box also overlaps the space behind the
   counter. A checkout with a person behind the counter needs a new ground-floor arrangement (CHECKOUT section of SPEC.md).
2. **The display has no doors and stacks glass.** `sweets_display` is a front glass quad plus a top glass quad over
   the same trays, open at the back: seen from a customer's eye (1.48 m) both layers cover the trays. Nothing locks the
   sweets (audit finding 7 confirmed: no pick names a door in `behind`).
3. **The Kirana v3 fridge glass is a closed box**, so it draws two transparent faces. Fine for one fridge, wrong as the
   pattern for a counter with four panes.
4. **Kaju katli has two ids and two prices** (`sweets.kaju_katli` 260, `sweets.mithai_kaju_katli` 250); jalebi too
   (`sweets.jalebi_tray` 120, `sweets.mithai_jalebi` 90). The catalogue keeps one product each, with both old ids listed
   for mapping; the price is Ishaan's choice.
5. **The name.** The approved sign (ShopAtlas_v2 `sign_sweets`, approved with the ten businesses 2026-12-09) reads
   "JALARAM SWEET MART"; the roadmap and audits call the shop "Mehta Sweets"; and job 2 delivers *to* the **Mehta**
   family's row house. A shop called Mehta Sweets sending sweets to the Mehtas will read as a mistake. Separately,
   Jalaram is the name of a real revered saint and of many real sweet shops; the Codex brief forbids real people.
   Decision for Ishaan (SPEC.md "Branding").
6. **The parcel and the shop point.** The job 2 collect point is on the otla, outside the shutter line. A served
   counter moves the hand-over to the billing end inside (y about 3.1). The LIFE-008 point stays as the fallback, as
   the shops audit proposes; moving it is the jobs owner's change, not this collection's.
7. **Scale and payment tile are placeholders** (60 and 24 triangles, no receipt printer, no billing terminal).
8. **Storage kinds.** E1 has no basket kind and no under-counter kind. The counter's under-counter store can use the
   `cupboard` kind (6 slots, food accepted); the hand basket needs a new kind (asked of E1).
9. **ITEM-002 needs a shelf life per product** and E1's definitions carry none. Proposed as an optional field
   (`shelf_life_days`) in the catalogue; the numbers are placeholders.
10. **Cold food.** ITEM-003 covers drinks only. The counter is refrigerated and milk sweets want it, but no rule says
    food spoils faster outside it. The catalogue marks `keep_cold` as information only; no behaviour hangs on it.

## Reuse versus new

| Asset | Decision | Why |
|---|---|---|
| Refrigerated display counter | **New** (`asset.retail.mithai-counter-chilled-2m`) | Existing one has no doors, stacked glass, no interior zones, no shopkeeper side. Keeps the `sweets_trays` idea (one seeded order shared by look and sellable units). |
| Working glass doors | **New**, on the counter's shopkeeper side (sliding) | Pattern from Kirana v3 (`FRIDGE_door` / `FRIDGE_glass`) but one-sided panes and sliding empties. |
| Interior trays | **New** steel tray and deck bowl (28 and 64 triangles) | The old trays are flat boxes. |
| Sweet boxes and containers | **New**, 10 packed looks (12-60 triangles each) on one atlas | Nothing exists but heap boxes. |
| Shopping basket | **New** | Kirana v3's basket is a UI list only. |
| Checkout counter | **New** billing end + **new** back counter (body from `chai_prep_counter`) + **new** staff gate | No staffed counter exists. |
| Electronic weighing scale | **New** v2 (260 triangles) | `scale_digital` is a 60-triangle block; keep its 2300 voice readout idea and its `_ph` spec (3 kg, screen breaks). |
| Billing terminal | **New** | The Patel kiosk is a floor-standing self-checkout; its screen idea and idle text are reused. |
| Payment scanner | **New**, replaces `payment_tile` | Keep the brand (Sound-Pay) and the chime. |
| Receipt printer | **New** | None exists. |
| Cash drawer | **Reuse** `cash_tray`, inside the billing end | Good enough, hidden. |
| Delivery parcel | **New** carry bag (`obj.parcel-sweet-bag`) | E1's `obj.parcel-small` is a plain box; a sweet delivery is a printed bag with the box inside. |
| Packaging station | **New** top set on the back counter: flat boxes, string cone, tape, paper | None exists. |
| Shopkeeper standing anchor | **New** empties (`ANCHOR_*`) | None exists. |
| Visi-cooler, farsan racks, stools, kadhai, patila, fan, tube lights | **Reuse** as they are | Approved library, Building 1 versions. |
