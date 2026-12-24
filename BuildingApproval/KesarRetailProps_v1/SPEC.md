# Kesar retail props v1: Mehta Sweets specification (art agent 6, 2026-12-24)

Status: **proposal, not built.** Blender is on hold (keeper note). Numbers are design targets; anything marked
"measure" is checked in the Blender copy before modelling. Product ids and prices: `catalogue/retail_products_v1.json`.
Atlas contract: `catalogue/atlas_cells_mithai_v1.json`.

Conventions used everywhere below:

- **Fixture-local axes** (Blender): x along the counter, **-y = customer side (front)**, +y = shopkeeper side, z up.
  **Pivot = floor contact, centre of the footprint.** The design's plan uses the same axes (street toward -y), so a
  fixture at rot 0 faces the street.
- Names follow the exporters that already exist: movers are `HINGE_*` empties (with `slide_m` for sliding leaves,
  moving along local x, as `Tools/blender/export_inspection.py` v4 does), the other pose is an `OPEN_<name>` marker;
  `COL_*` = solid collision proxy (boxes), `VOL_access_*` = the customer-side access box, `PICK_*` = a sellable front
  unit with `_bN` units behind it, `ANCHOR_*` = a person's place or a hand-over spot, `SLOT_*` = a storage place.
  Glass parts end in `_glass` and stay separate meshes (later breakage, Kirana v3 rule).
- Every object carries `asset_id` and `part_id` custom properties; `part_id` is stable across versions (WORLD-007:
  the contents are saved under placement id + part id).

---

## 1. Refrigerated display counter (`asset.retail.mithai-counter-chilled-2m`)

### Size and sections

| | |
|---|---|
| Overall | 2.00 m long, 0.75 m deep, 1.05 m tall (the top height the shop's props already use) |
| Bays | 2 x 1.00 m, steel mullion 30 mm between them |
| Customer side (-y) | kick plate 0-0.10 (rubber, recessed 40 mm); refrigeration grille 0.10-0.38 (louvres, with a screwed **service panel** `PANEL_service` 0.6 x 0.22 in front of the condensing unit); **one angled front pane per bay** from (y -0.36, z 0.42) to (y -0.22, z 1.00), 14 deg back; steel end panels (opaque) with a small brand plate |
| Top | opaque solid top 1.00-1.05 (white enamel with a steel front lip) from y -0.22 to the back. **No glass top.** A warm LED strip (emissive, `led_strip_warm`) under the top's front edge; no real-time light |
| Shopkeeper side (+y) | the display volume z 0.42-1.00 closed by **sliding leaves**; below it, two **under-counter cupboards** per bay (opaque hinged doors, 0.48 x 0.30) for ready-packed boxes |
| Inside, unseen | the machine space behind the grille is a closed black box (finished, never open to view) |

### Glass and how thickness is shown (no stacked transparent layers)

1. **One glass material** for the whole collection (`LIB_glass_counter`): one-sided, no refraction, no depth write,
   alpha about 0.12, high smoothness. No texture on the glass itself (dust goes on the opaque edges and frames).
2. **Each pane is a single quad, never a closed box.** Kirana v3's `FRIDGE_glass` is a 6 mm box (two transparent faces);
   this counter does not copy that.
3. **Thickness is drawn by an opaque 6 mm edge strip** (grey-green `glass_edge` tint, 8 triangles a pane) along the
   pane's exposed top edge and ends, tucked inside the frame. It reads as 6 mm toughened glass from every angle and
   costs nothing transparent.
4. **Each pane faces its own outside**: front panes face the customer (-y), rear leaves face the shopkeeper (+y).
   From either side you see only the panes on your side; the others are back faces and are culled. So a customer's
   eye ray crosses **one** transparent surface. The only two-layer case is the shopkeeper looking at an open bay
   (one leaf parked behind the other), 0.48 x 0.56 m at most, near only.
5. No glass end panels, no glass shelves (perforated steel), no glass top.
6. Distance versions: LOD1 keeps the front panes and drops the rear glass (frames only); LOD2 has no glass at all
   (the front is an opaque tinted face showing the tray colours).

### Opening mechanism (shopkeeper side)

| Part | Kind | Detail |
|---|---|---|
| `HINGE_counter_b1_L`, `_b1_R`, `_b2_L`, `_b2_R` | sliding leaf | 0.505 x 0.56 m, 4 mm acrylic quad + 20 mm aluminium frame + finger pull. Two tracks 12 mm apart (L outer, R inner), 10 mm overlap at the middle when shut. `slide_m` 0.48 along local x: L slides toward +x behind R, R toward -x behind L. Starts shut (`OPEN_` marker). Each leaf carries its own `COL_` box (moves with it). |
| `HINGE_counter_cup_b1_L` ... `_b2_R` | hinged door | under-counter cupboards, 0.48 x 0.30, open 95 deg toward the shopkeeper, hinge on the outer side. Swing checked against the back counter and the staff aisle (sweep.py) |
| `PANEL_service` | fixed | not a mover in v1 (maintenance look only); a later breakage or repair step can make it a lid |

Prompts the shared code would show: "Open counter door" / "Close counter door" (shopkeeper side only). Kirana v3 rule:
a shut leaf's collider is in the way, so nothing behind it can be taken until it is opened.
`InspectionDoor` calls a slide a "gate" in its noun today: the owner of that file decides whether a label property
or a new noun is used; this collection only exports the name and the pose.

### Interior storage zones and capacities (per bay; the counter has two)

| Zone | Height of deck | Usable depth (y) | What | Positions | Capacity |
|---|---|---|---|---|---|
| Z1 chilled deck | z 0.42 | -0.33..+0.33 | 3 steel deck bowls (dia 0.28, 0.12 deep): rasgulla, gulab jamun, one more syrup or milk sweet | 3 | 4 portions a bowl (250-500 g each) = 12 |
| Z2 mid tier | z 0.62 | -0.20..+0.33 | 3 steel trays 0.30 x 0.24 | 3 | 4 portions a tray (2 x 2, each 0.15 x 0.12) = 12 |
| Z3 top tier | z 0.80 | -0.10..+0.33 | 3 steel trays 0.30 x 0.24 (stepped back, so the tier below shows through the angled pane) | 3 | 4 portions a tray = 12 |
| Z4 under-counter cupboards | z 0.10-0.38, rear 0.40 m | +0.0..+0.36 | ready-packed boxes and tins, standing on a shelf | 2 cupboards | E1 `cupboard` kind, 6 slots each |

Whole counter: 18 display positions, **72 display portions**, plus 4 cupboards x 6 = 24 packed slots. One portion is one
sellable unit (a 250 g portion for trays; the bowl portion size is the product's). Each portion is its own closed mesh.
Counts are Kirana's `count of capacity`: a tray shows only the portions the ledger holds; an empty tray shows bare steel.

Seeded order (as `sweets_trays` does): one seed per counter copy decides which product sits in which tray; the same
seed is used by the look and by the sellable units, so they always agree. The shop's data may override a tray.

### Grab positions, customer side and shopkeeper side

- **Customer side** (`face` = -y): one `VOL_access_counter` box in front of the counter (x -1.0..+1.0, y -0.40..-1.30,
  z 0..2.0 relative to the counter). From here the player **points at a tray through the glass**: the prompt is a
  request ("Ask for kaju katli, 250 g"), never a take. Nothing passes through the front pane.
- **Shopkeeper side** (`face` = +y): one `GRAB_<bay>_<zone>_<pos>_<n>` empty at the **rear edge** of every portion, 40 mm
  above it, where a hand enters after the leaf slides. The shopkeeper (or, with no shopkeeper, nobody: see
  section 2 "Without a shopkeeper") takes the portion nearest the rear first, so the display face stays full longest.
- **Hand-over**: the served portion goes to the scale, then into its box (the instance keeps its id; the `packed`
  look replaces the `display` look), then to `ANCHOR_handover` on the billing end.

### Collision proxies (boxes only, as the physics prototype)

| Name | Box (fixture-local) | Note |
|---|---|---|
| `COL_counter_body` | x -1.0..1.0, y -0.375..0.375, z 0..0.42 | base, machine and cupboards |
| `COL_counter_top` | x -1.0..1.0, y -0.22..0.375, z 1.0..1.05 | top |
| `COL_counter_front_b1`, `_b2` | a 20 mm box along each pane | blocks reaching through the glass; separate per pane (breakage later) |
| `COL_counter_ends` | two 30 mm end panels | |
| leaf colliders | 20 mm box per sliding leaf, parented to its `HINGE_` | move with the leaf |
| `COL_counter_cup_*` | per cupboard door | move with the door |

Tray and bowl contents have no colliders while resting (they are ledger units, drawn joined while they rest, as the
building standard says); a portion in the hand becomes its own object with a small box (E1's hand).

### Budget

LOD0 about 2,400 triangles (shell 1,300, frames and leaves 500, trays and bowls 600) **plus** the stock (72 portions
at 12-40 = about 1,700 at full). LOD1 600 (stock baked as tinted slabs per tray), LOD2 60. The old `sweets_display`
budget was 1,700 including stock, so this is about 2.4 x near the counter, within the shop's near budget (the shop
packs at 32,593 near today). Draws: shell 1 (palette atlas), glass 1, stock 1 (mithai atlas), so 3 near.

---

## 2. Checkout layout and shopkeeper anchor

### Why the ground floor changes

Behind today's display there is 0.26 m (AUDIT finding 1). The arrangement below is a **proposal for the sweets
design's own fit-out** (`design.D.sweets-a` only, WORLD-001); it is applied by the building-set session after Ishaan
approves it, never by this collection. Coordinates are design-local (x across, y away from the street, floor +0.45).

```
 y 8.54 ─────────────── godown wall ─────────────────────────────
        | farsan rack w2 (y 6.7-8.5) |          stools  |
        | farsan rack w1 (y 4.85-6.65)|   customer back  |
        |                              |   area / racks   |
 y 5.15 |   [ back counter: kadhai | packing station ]   |  passage
 y 4.55 |------------------------------------| GATE |   |  0.85 m
        |   staff aisle 0.85 m   (S2)  (S1)  | 0.85 |   |
 y 3.70 |====== display counter 2.0 =====|=billing=|    |
 y 2.95 |   customer zone 1.0 m deep      | 0.55 m  |    |
        |                     cooler (x -0.12..0.48, y 2.05..2.65)
 y 1.92 ──────── shutter 3.0 (x -2.7..0.3) ─────────────────────
     x -2.885                         x -0.86  x -0.31    x 0.543
```

| Element | Where (design-local) | Notes |
|---|---|---|
| Display counter | x -2.86..-0.86, y 2.95..3.70, faces -y | section 1 |
| Billing end (`asset.retail.billing-end-0p55`) | x -0.86..-0.31, y 2.95..3.70, top 1.05 | continuous top with the counter; cash drawer under it on the shopkeeper side |
| Staff gate (`asset.retail.staff-gate-0p85`) | x -0.31, spanning y 3.70..4.55 | half-height (0.95 m) hinged leaf, `HINGE_staff_gate`, opens into the aisle; marks staff only |
| Staff aisle | y 3.70..4.55 (0.85 m), x -2.86..-0.31 | fits the resident agent (radius 0.3); the humanoid agent (radius 0.5) does not fit, so the shopkeeper uses the resident type |
| Back counter (`asset.retail.back-counter-packing-1p5`) | x -2.40..-0.86, y 4.55..5.15, top 0.90 | kadhai and patila at the west end (the jalebi fryer stays, re-placed), packing station at the east end. Measure: 25 mm from farsan rack w1 (x -2.425) |
| Customer passage | x -0.31..0.543 (0.85 m), y 2.95..5.15 | leads to the back area and the farsan racks |
| Visi-cooler | unchanged, (0.18, 2.35) facing west | its door swings into the customer zone |
| Self-checkout kiosk | **removed**; the billing terminal's customer screen takes its role | see "Without a shopkeeper" |

### Anchors (empties, floor height unless given; +y = into the shop)

| Name | Position | Faces | Use |
|---|---|---|---|
| `ANCHOR_shopkeeper_till` | (-0.58, 4.10) | -y (customer) | standing post at the billing end: scale, terminal, receipt within 0.5 m |
| `ANCHOR_shopkeeper_serve` | (-1.86, 4.10) | -y | serving post centred on the counter; reaches both bays' rear leaves (0.5 m each way) |
| `ANCHOR_shopkeeper_pack` | (-1.30, 4.25) | +y | turned to the packing station |
| `ANCHOR_customer_till` | (-0.58, 2.55) | +y | where a customer stands to pay and receive |
| `ANCHOR_customer_counter_b1`, `_b2` | (-2.36, 2.55), (-1.36, 2.55) | +y | where a customer stands to choose |
| `ANCHOR_handover` | (-0.58, 3.12, z 1.05+0.45) | | the counter-top spot where products and the parcel are put down and taken |
| `ANCHOR_scale_pan` | (-0.72, 3.45, top) | | scale on the billing end, display toward the customer |
| `ANCHOR_receipt_out` | (-0.45, 3.30, top) | | where the printed slip appears |
| `ANCHOR_parcel_stage` | (-1.05, 4.85, back counter top) | | where a job's packed bag waits before hand-over |

### Billing end equipment (all on the shared palette plus the mithai atlas)

| Asset | Size | Faces | Notes |
|---|---|---|---|
| Weighing scale v2 | 0.32 x 0.30 x 0.12, steel pan | readout on **both** sides (shopkeeper and customer strip), voice readout grille | `_ph` spec kept: movable, 3 kg, screen breaks |
| Billing terminal | 0.30 x 0.22, 12 in screen on a swivel stand | shopkeeper; a second small customer-facing display on its back | screen is a separate quad (`_screen`) for live text from the till UI |
| Payment scanner (Sound-Pay) | 0.09 x 0.16 standee | customer | tap pad + teal ring + speaker; replaces `payment_tile` |
| Receipt printer | 0.14 x 0.20 x 0.12 | slot toward the customer | a slip mesh (`receipt_paper` cell) is shown at `ANCHOR_receipt_out` after paying; the receipt itself stays a ledger record (Kirana v3) |
| Cash drawer | `cash_tray` reused | inside, shopkeeper side | |

Visibility check (to run on the Blender copy): from `ANCHOR_customer_till` at eye 1.48 m, the scanner, the scale's
customer readout, the receipt slot and the terminal's customer display are all unobstructed.

### The flow this serves (shared code, not built here)

1. Customer chooses at the counter (request prompt at a tray).
2. Shopkeeper at `ANCHOR_shopkeeper_serve` slides a leaf, takes the portion, weighs it at the scale, boxes it.
3. Box to `ANCHOR_handover`; it is a line on the customer's bill (Kirana ledger) from the moment it is on the counter.
4. Pay at the scanner (E2 `buy:<basket id>`); slip appears; customer takes the box (E).
5. Delivery job: the shopkeeper packs the job's box into the carry bag at the packing station, puts it at
   `ANCHOR_parcel_stage`, then hands it over at `ANCHOR_handover`. It is an order line in job custody, never billed
   (shops audit section 3).

**Without a shopkeeper** (the shops audit recovery case and the self-checkout question S0/2): the terminal's customer
display reads "Review your basket and pay here" (Kirana v3 text), ready-packed boxes in the under-counter cupboards are
reachable through a pass-through hatch? **No**: the collection does not invent access the shop does not have. Proposed
instead: in self-service mode, 6 ready-packed boxes stand on a customer-side open shelf on the billing end's front
(`SLOT_selfserve_1..6`, the E1 `shelf` kind), so the shop still sells something with the shopkeeper away. Ishaan's choice.

---

## 3. Sweet products: how they are represented

**Principle:** one simple closed mesh per sellable portion, its look carried by the mithai atlas. No individual
sweet is modelled except where its silhouette is the whole point (ladoo, peda, rasgulla), and then at 4-6 pieces.

| Look (asset) | Mesh | Triangles | Used by |
|---|---|---|---|
| `portion-slab` | a 0.15 x 0.12 x 0.025 closed box; top = the cut-piece cell (kaju diamonds with silver leaf, barfi squares), sides = the side cell | 12 | kaju katli, barfis |
| `portion-mound` | a low 8-sided dome, 0.035 tall | 36 | ladoos |
| `portion-discs` | 4 flat 8-sided discs | 40 | peda |
| `portion-coil` | low slab, coil texture on top (no alpha) | 20 | jalebi |
| `deck-bowl-portion` | a syrup disc plus 3 low balls; a bowl holds up to 4, shown as 4 stacked levels | 16 | rasgulla, gulab jamun |
| `box-250`, `box-250-deep`, `box-500` | base + lid lip (two boxes, the lid 3 mm proud) | 28 | packed 250 g / 500 g |
| `box-gift-1kg` | lid + base + ribbon band | 44 | gift box |
| `paper-packet` | a folded packet | 20 | jalebi packed |
| `tub-round-250/500` | 8-sided tub with a lid | 40 | jamun, rasgulla served |
| `tin-1kg` | 10-sided can with a wrap label | 48 | rasgulla tin |
| `cup-200` | 8-sided cup, foil lid | 32 | shrikhand |
| `carry-bag` | printed bag with two strip handles, the box inside not drawn | 60 | the parcel |

- **Display and packed are the same product.** The instance id stays when it is boxed; the instance's `packed` flag
  picks the look. So a portion taken from a tray, paid for and carried home is one record all the way (E1's one
  location rule).
- **One material for all stock** (`LIB_retail_mithai`, 1024 x 1024 atlas, 128 px cells); the counter's stock is one draw.
  Uvs are clamped 1.5 px inside each cell (Building 1 trap). Sharp edges above 48 deg.
- **Inventory icons:** a separate 1024 x 512 icon sheet (`RetailIcons_Mithai_v1`), one 128 px cell per product
  definition with the same names as the catalogue's `icon` field, rendered from the packed look with one fixed camera
  (30 deg down, 35 deg turned, orthographic, bounds at 80 % of the cell, flat light). The world never samples it; a UI
  never samples the world atlas. A 256 px version is a re-render with the same camera.
- **Future collections** (Patel Kirana, pharmacy, stationery, electronics, chai stall) add their own atlas and icon
  sheet with the same cell size and naming, and their products go into the same catalogue file format.

---

## 4. Branding (all original and fictional)

- **Shop name: decision for Ishaan.** Today's approved sign is "JALARAM SWEET MART"; the roadmap's working name is
  "Mehta Sweets"; job 2's customers are the Mehta family. Options:
  1. keep "Jalaram Sweet Mart" (approved 2026-12-09; but Jalaram is a real saint's name and a common real shop name,
     which the Codex brief's "no real people" line argues against);
  2. "Mehta Sweets" (the brief's name; then the job 2 family should be renamed, which is the jobs owner's change);
  3. a new name with no person in it, for example **"Kesar Kanti Mithai Ghar"** (કેસર કાંતિ મીઠાઈ ઘર) or **"Madhur
     Mithai Mandir"** (મધુર મીઠાઈ મંદિર), and keep "Mehta Sweets" only as the project's working label.
  Recommendation: option 3. Nothing in the geometry holds the name: only the sign cell and the lid cells change.
- **Boxes:** saffron and deep red (the approved sign palette), a cream mango-leaf toran border, a ghee-drop motif, the
  shop's name in Gujarati first and English second, weight in plain numbers, the small ear or wave glyph
  (sound-readable). No real brand's colour-and-shape trade dress; no real mithai chain's box layout.
- **Payment:** Sound-Pay (already the world's fictional brand). Teal ring and chime, no scannable QR.
- **Equipment:** maker plates use invented names: scale "Tula 2300", printer "Patra", terminal "Hisaab". No real
  maker's logo or shape.
- **Counter:** a small brand plate on the end panels ("Himra Cold Line", fictional, after the cold district), steel
  and white enamel, saffron trim strip, teal status LED. Futuristic only in small things: the voice grilles, the
  teal status strips, the 2300 readouts.
- Gujarati text follows the Codex brief (correct conjunct shaping, checked with Noto Sans Gujarati + raqm).

---

## 5. Collection budget and checks before calling it done

| Item | Target |
|---|---|
| Counter + billing end + back counter + gate, LOD0 | about 3,700 triangles, 4 draws near (palette, glass, mithai atlas, screen) |
| Full stock in the counter | about 1,700 triangles, inside the mithai draw |
| Equipment on the billing end | about 950 triangles, palette + screens |
| Shop near total change | from 32,593 to about 37,000 (+14 %); LOD1 and LOD2 of the building unchanged in count of draws |

Checks on the Blender copy (once Blender may run): every leaf and cupboard door sweeps clear (`tools/sweep.py`); no
shared planes (`tools/leaks.py`); no floating object; no material without its picture; every pane a single quad with
outward normal; the customer-eye visibility check above; pictures looked at (day, night, player scale).
