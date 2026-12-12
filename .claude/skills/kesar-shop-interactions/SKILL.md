---
name: kesar-shop-interactions
description: Build, extend or review a playable Kesar (Vara Basin) shop interior to the approved Kirana v3 reference: stock pickup, the basket with put-back, self-checkout and payment, persistence, physical access (walls, shutters, display doors, fridges, cabinets), signage and price tickets, and the rendered-build verification trip. Use when making a new store or shop fit-out playable, adding shelves, fridges, cabinets or a till to a shop, reviewing a shop's interaction code or tests, or when a shop's shelf, prompt and bill disagree.
---

# Kesar shop interactions (reference: Kirana v3, approved 2026-12-09)

Kirana v3 is the reference for every Kesar shop. A new shop **reuses the shared interaction code** and supplies its
own **data** (stock, fixtures, prices, signage, payment options). Do not fork the ledger, the reach rules or the UI
per shop; if a shop needs something they lack, add it to the shared code with a test, keeping v3's checks passing.

## Where it lives

| Part | File |
|---|---|
| Ledger (the one authoritative record: stock, inventory, lines, receipts, offences, incidents, doors) | `Assets/Scripts/Runtime/ShopLedger.cs` |
| Shop rules on the scene (prompts, Use, PutBack, visits, enter/exit) | `Assets/Scripts/Runtime/KiranaProtoGame.cs` |
| Reach (still, facing, clear path, customer side) | `Assets/Scripts/Runtime/ReachInteractor.cs` |
| A usable thing (shelf column, checkout, household item, door) | `Assets/Scripts/Runtime/ShopTarget.cs` |
| Basket, till, confirmation, receipt, help, status | `Assets/Scripts/Runtime/KiranaProtoUI.cs` |
| Kiosk sign and screen, fridge sign, price tickets | `Assets/Scripts/Runtime/KiranaProtoSigns.cs` |
| Stand-in controller (game bindings, Linux mouse fallback) | `Assets/Scripts/Runtime/KiranaProtoController.cs` |
| Checks, 8 phases | `Assets/Scripts/Runtime/KiranaProtoTests.cs`, run by `Tools/kirana-proto-test.sh <player> <out>` |
| Recorded trip with real keys (`-kpDemo <dir>`, `-kpDemoRow`, `-kpDemoCheck`) | `Assets/Scripts/Runtime/KiranaProtoDemo.cs` |
| Scene and build generator | `Assets/Scripts/Editor/FPSKitKiranaProto.cs` (`BuildBatch`, `-kpBuildOut`) |
| Geometry and data export (columns, fridge, kiosk, volumes, picks JSON with `face`) | `Tools/blender/export_kirana_proto.py` |
| Launcher (own HOME, `--fresh`) | `Tools/kirana-proto-play.sh`, copied into builds as `Play_KesarKirana.sh` |
| v3 build, Studio job 20261209-071833-kirana | `Build/KiranaProto/v3/Play_KesarKirana.sh` |
| v3 demo screenshots | `Build/KiranaProto/demo-v3/{1_trip,2_trip_after_restart,3_empty_row,4_row_after_restart}` |

`Build/` is git-ignored: the v3 build and screenshots exist on this laptop only. Rebuild the build with the commands
below if they are missing.

Build and test on the Studio (CLAUDE.md "cloud development"):
```
Tools/Cloud/cloud-sync.sh
Tools/Cloud/cloud-unity.sh kirana FPSKit.EditorTools.FPSKitKiranaProto.BuildBatch \
  "sh:Tools/kirana-proto-test.sh \$FPSKIT_ROOT/Builds/\$FPSKIT_JOB/KesarKirana.x86_64 \$FPSKIT_ROOT/Builds/\$FPSKIT_JOB/tests" \
  -- -buildTarget Linux64 -kpBuildOut @ROOT@/Builds/@JOB@/KesarKirana.x86_64
```
Then run `cloud-wait.sh` in the background and `cloud-fetch.sh`, and read `ALL_RESULTS.txt`. The Blender export runs
alone, under the Blender lock, after a temperature check.

## Rules (each has a check in KiranaProtoTests; keep them passing)

**Picking up stock**
- A prompt shows only when the player is still, inside the shop on the customer side (the target's access box),
  within reach, facing the item, with a clear path. Walking down an aisle shows nothing.
- A shelf column is `count` of `capacity` real packs. One E press takes the front visible unit, adds it to the
  inventory once and makes one unpaid line (unit + tax). A repeated request id, a held key or a reload makes nothing.
- The shelf, the prompt and the bill read only the ledger. An empty column shows a bare shelf, the prompt says
  "No X available", and nothing that looks available is unselectable. Never leave grouped stock or hollow geometry
  behind: every unit is a closed mesh.

**Basket and returns**
- Pickup (E) and put-back (R, the Reload binding) are separate actions. E never undoes a pickup.
- The shelf's R and the basket's **Put back one** both call `ShopLedger.ReturnLine` (through `ReturnToSlot` /
  `ReturnOneOf`). A return puts the exact unit back in its own column, removes it from the inventory and reverses
  the line's price and tax together; the line stays as Returned.
- Only lines taken on the current visit, still inside the shop and unpaid, can be returned. Earlier unpaid exits are
  listed separately in red and marked as not returnable; paid lines keep their receipt.

**Checkout and persistence**
- The self-checkout is identifiable from the aisle: a sign over it, and an idle screen reading "Review your basket
  and pay here" with the live count and total.
- The till shows quantities, unit prices, subtotal, the country's named tax, the total, and the accepted methods
  (v3: cash = carried, card = bank). Then a confirmation showing the amount and the balance after. Too little money
  leaves the wallet and the bill untouched.
- Stock, receipts, ownership, unpaid bills, door state and pose survive a full restart (atomic save in an isolated
  profile; the real game save and PlayerPrefs are never touched).
- The same ledger and offence rules apply in every shop: per country, one offence per full 1,000 of unpaid-exit
  value; goods still inside never count; paying recalculates; household theft is a separate incident record.

**Physical access**
- Walls, a closed shutter and a closed display door block pickup: the solid collider is in the way, and the nearest
  trigger becomes the door, offering "Open ...".
- An opened door or cabinet makes the products inside selectable. Keep the glass as its own part (e.g.
  `FRIDGE_glass`) for later breakage. Use fridges and cabinets only where the business has them.
- Each target carries its customer-facing direction (`face` in the picks JSON, from the Blender object). Never guess
  "front" from the access box: that fails at the ends of a rack.

## What a new shop supplies as data

| Data | Where |
|---|---|
| Stock: racks, shelf plans, columns and depth (capacity), product ids | the shop's export script, using `split_rack` / `split_row` (PICK_ fronts + `_bN` units) |
| Fixtures: fridges, cabinets, display doors (hinge empty + glass part), kiosk position | export script (`FRIDGE_*`, `KIOSK_*`) |
| Access boxes, the shop's inside | `VOL_access_*`, `VOL_shop_*` in the export |
| Prices and names | the PRICE table plus the shop atlas names, exported into the picks JSON |
| Country and tax, shop id and name, opening balances | `KiranaProtoGame.Define` (the shop and country records) |
| Signage: checkout sign text, fridge brand (fictional), tickets | `KiranaProtoSigns` fields and text |
| Payment options | `ShopLedger.Method` and the till's method buttons |

Names and brands are fictional (shop atlas). IDs are stable (`shop.kesar.dNN.<shop>/<rack>_rack/shelfN/<key>`); never rename one that a saved profile already holds.

## Verification (before saying a shop works)

1. Run the Studio checks: all phases must pass (v3: 109/109).
2. On the laptop with graphics (temperature checked), record one complete trip in the rendered build using normal
   controls (`-kpDemo <dir>`; it presses real keys through a virtual Input System keyboard). It must include:
   - taking items and taking the **last unit** of a row;
   - returning one, from the basket and at the shelf;
   - the fridge or cabinet;
   - paying;
   - a full restart (`-kpDemoCheck`).

   Look at every screenshot yourself: the prompt, the empty row from the front, above and side, the sign from the
   aisle, the confirmation, and the receipt.
3. UI buttons: the demo currently invokes a button's onClick in code. Also verify a **real pointer click** (and, on
   devices, a **touch**) on Put back one, Cash, Card and Confirm.
4. For the same transaction, check that the confirmed amount, the wallet deduction and the saved receipt agree (the
   demo log, the status panel and the profile JSON).

**Status:** PC keyboard and mouse controls verified in v3. Mobile touch behaviour (prompts, basket and till buttons,
put-back) is **pending device testing**.
