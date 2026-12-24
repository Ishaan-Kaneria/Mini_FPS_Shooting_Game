# Kesar retail props v1 (Mehta Sweets first): plan status and decisions, 2026-12-24

Written by art agent 6 (AUDIT.md, SPEC.md, catalogue/), finished as a plan by the keeper session after the agent stopped.
Nothing is modelled yet (blender/ is empty on purpose): Blender waits for a window Ishaan opens.

State: planned and specified. Not modelled, not in Unity, not approved.

## What the plan covers
- The chilled display counter (two bays, single-quad panes, rear sliding leaves for the shopkeeper, zones and capacities, grab points,
  box collision), the billing end (scale, billing terminal with a customer screen, payment scanner, receipt printer), staff gate,
  back counter with packing station, the shopkeeper and customer anchors, and the parcel hand-over point.
- 17 products in `catalogue/retail_products_v1.json`, already in lane E1's object schema (id, category, mass, size, grabbable,
  throwable), with open-display and packed versions, a shared atlas (`atlas_cells_mithai_v1.json`) and inventory icons; product ids
  are separate from instance ids (E1's registry gives instance ids).
- Budget: the shop's near total from 32,593 to about 37,000 triangles (+14 %), 4 draws near for the counter group.

## Decisions for Ishaan
1. **Ground-floor rearrangement of `design.D.sweets-a`** (an approved design; the change reaches every copy of that type only): a 0.85 m
   staff aisle behind the counter, the self-checkout kiosk removed (the billing terminal's customer screen replaces it). Today there is
   0.26 m behind the counter, so no shopkeeper fits.
2. **The shop's name.** The approved sign reads "Jalaram Sweet Mart" (a real revered saint's name, used by many real shops); the
   roadmap says "Mehta Sweets", and job 2 delivers sweets to the Mehta family. A new fictional name is recommended.
3. **One price each:** kaju katli 260 or 250; jalebi 120 or 90 (two ids exist today; the catalogue keeps one product with both old
   ids for mapping).
4. **The parcel hand-over** moves from the otla to the billing end inside, with the otla point as the fallback (the jobs owner's change).
5. **Shelf life** (ITEM-002): an optional `shelf_life_days` per product, placeholder numbers; `keep_cold` stays information only.
6. **Storage kinds for lane E1:** a hand basket kind (new) and the under-counter store as the existing `cupboard` kind.
7. **Blender:** build the Mehta Sweets collection in one supervised window; stop for his review before other shops.

## His decisions, 2026-12-24 (supersede decisions 1-7 above)
- **Self-checkout stays.** Checkout modes self / staffed / both (ECON-009, approved), one set of inventory, pricing, economy and
  transaction services; Kirana v3 reused, not replaced.
- Ground-floor rearrangement approved provisionally, with the kiosk **kept** (moved if needed) and a staffed billing counter added. The
  0.85 m aisle must be validated against real NPC collision, navigation and animation; if both checkouts cannot fit, an alternative
  layout goes to him before anything is removed. SPEC.md section 2's "kiosk removed" line is withdrawn.
- Name: **Kesar Mithai House**. The Mehta family stays the delivery recipient.
- Prices (configurable, old ids mapped): kaju katli 250 g = 250, jalebi 250 g = 90 local units.
- Approved: hand baskets, under-counter cupboard, chilled display counters, working sliding glass doors, packing station, scale, payment
  scanner, receipt printer; shelf life recorded, spoilage later.
- The delivery pickup moves inside to the staffed counter; never silently to an empty doorway.
- Build this shop's props first (one supervised Blender window), then stop for his review.

## Next steps
1. Layout check with both checkouts: kiosk position options in the customer zone (keeper, on paper, against the agent radius 0.3 and
   the kiosk's access box); present an alternative before removing anything.
2. Studio: walk the resident NPC through the aisle (NavMesh, collision, the turn at the gate) and play the stand and serve clips.
3. Blender window: the counter group and products; review pictures; stop.
