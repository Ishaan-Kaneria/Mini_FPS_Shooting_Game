# Audit: shops, objects and storage, the delivery upgrade, and money (2026-12-23)

This is an audit only. Nothing was built, run or changed: no Unity, Blender, Studio or game runs, and no rule edits.
Every claim points to a file and line as of `dc685df2`. Hour figures are **estimates**, not measurements. Where a
Studio time is given, it is built from the measured times in `Docs/FP14_STEP3_REPORT.md:171-178`: a Kesar rebuild
7.6 min, the Kesar data check 7.5 min, the Kesar walk check 11.5-18.9 min, a Linux build 2.0-12.8 min. So one full
Kesar round costs about 0.5-1 h of Studio time.

Labels used: **Existing and verified**, **Existing but requires adaptation**, **Partially implemented**,
**Missing**, **Proposed**, **Deferred**. "Kesar game" means the streamed Kesar scene that the jobs build plays.
"Prototype scenes" means the Kirana v3 scene (`FPSKitKiranaProto`), Building 1 (`PatelShopScene`) and the street of 22
(`StreetSetScene`).

---

## 1. Why Kirana v3 behaviour is not in the Kesar shops

Ishaan's findings 5-8 (`Docs/direction/PLAYTEST_2026-12-23.md:9-12`) come from one cause: **the Kesar game copies the
look of the shops and none of their behaviour.**

| # | What happens | Evidence |
|---|---|---|
| 1 | The Kesar builder reads the approved street scene and copies only geometry, door poses and distance versions. The goods are folded into the joined static interior mesh: "goods and other things that stand still here: from the joined meshes". | `Assets/Scripts/Editor/FPSKitKesarNew.cs:14-20, 107-108` |
| 2 | The shelf-slot colliders are thrown away on purpose: "solid: all that stands still, but not the goods on the shelves". No `ShopTarget`, `KiranaProtoGame` or `ShopLedger` reaches the Kesar scene. | `FPSKitKesarNew.cs:122-123`. A grep finds no `ShopLedger`, `ShopTarget`, `KiranaProto` or `PhysicsProp` in any `Runtime/Kesar*.cs` except `KesarDashboard.cs`, which is the prototype's dashboard. |
| 3 | At run time a full building is a plain `Instantiate` of the type's `full` prefab. Only its doors are given state (`SetDoors`). Nothing else on it is live. | `Runtime/KesarBuildings.cs:295-321` |
| 4 | The only resolver in Kesar is `KesarInteract`. Its candidate kinds are Door, Collect, Deliver, Buy, Finish and Hint. There is no take, put back, checkout or storage kind. | `Runtime/KesarInteract.cs:20` |
| 5 | The kaju katli "collect" is a point on the shop's otla (front platform), "in front of the shop opening". It is not inside the shop and not at the cooler. Pressing E there only changes `J.stage`. | `Assets/Resources/KesarJobs.json`, job `job.mehta-mithai` pickup point. `Runtime/KesarJobs.cs:188-192` |
| 6 | The chai is the same: one point and one ledger line, with no stall, cup or vendor. | `KesarJobs.cs:208-215` |
| 7 | **Even the source data does not lock the sweets behind a door.** In the sweet shop export, none of the 163 shelf picks names a door in `behind`, and that includes both kaju katli picks. The cooler door `HINGE_cab_GF_visi_cooler_13_door` exists but no pick refers to it. Across all 13 shop designs, only Kirana B's 12 freezer picks are locked behind a door (its chest lid). So wiring v3 into Kesar would still let the player take kaju katli without opening anything, unless the data is fixed. | `Assets/FPSKit_Generated/StreetSet/Source/D_ShopHouse_sweets_a.json` (counted during this audit). Locking works where the data says so: `StreetSetScene.cs:193` (`openWith = DoorOf(p.behind)`), `PatelShopScene.cs:234` (Building 1's cooler) |
| 8 | The same product has two prices: `sweets.kaju_katli` "Kaju katli 250 g" at 260 and `sweets.mithai_kaju_katli` "Kaju katli (250 g box)" at 250. | `D_ShopHouse_sweets_a.json` picks `PICK_D_ShopHouse_sweets_a_01` and `..._sweets_display_11_t10` |

### What v3 does that Kesar would need, and why it cannot be dropped in as it is

These are the parts of `KiranaProtoGame`, `ShopLedger` and `ShopTarget` that do not fit the streamed Kesar world:

- **It finds its targets once.** `KiranaProtoGame.Awake` collects them with `FindObjectsByType<ShopTarget>`
  (`KiranaProtoGame.cs:65`). Kesar creates and destroys full buildings as the player walks (`KesarBuildings.cs:297`),
  so targets made later would never be found.
- **It works in world space.** `ShopTarget.access` (`ShopTarget.cs:24-25`) and `KiranaProtoGame.shopInside`
  (`KiranaProtoGame.cs:18-19`) are world-space boxes. They become wrong after `WorldStreamer.ShiftOrigin`
  (`WorldStreamer.cs:383`). The Kesar job points avoid this by keeping true coordinates and calling
  `WorldStreamer.ToLocal` (`KesarJobs.cs:138`).
- **It saves to its own file.** `ShopLedger` writes `kirana_profile.json` in its own profile folder
  (`ShopLedger.cs:28-29, 114-117`), outside Save v2. Kesar has one save, written as a whole by `KesarSave`
  (`Docs/FP15_SAVE.md` "Order on disk").
- **It has its own money.** It keeps a cash and a card balance as plain numbers (`ShopLedger.cs:83, 156-160, 473`),
  and the currency is only a display string (`ShopLedger.cs:51, 238`). The country, the tax and the opening balances
  are written in code: "Sura credits", 5 % tax, cash 25 and card 1,500 (`KiranaProtoGame.cs:138-143`). That breaks
  CLAUDE.md "Foundation" 3, which says rule numbers come through data.
- **It has its own clock.** One real second is one game minute (`ShopLedger.cs:103-104, 378-387`). TIME-001 is 120
  real minutes per game day (`SaveV2.cs:431`).
- **It has its own resolver.** `ReachInteractor` plus `KiranaProtoGame.Update` read E and R themselves
  (`KiranaProtoGame.cs:257-258`). Run next to `KesarInteract`, one press would do two things. That breaks the "one
  press, one action" guarantee tested in Q-02/Q-04 (`Docs/JOBS_REPORT.md`).
- **It reads keys directly.** `PatelShopWalk` reads G and F from the keyboard (`PatelShopWalk.cs:125-127`), and so
  does `KesarDashboard` (`KesarDashboard.cs:60`). CLAUDE.md "Input" says keys go through `GameInput` and
  `ControlSettings`.

What is good and **should be reused unchanged in spirit**: the stillness, facing, clear-path and customer-side checks
(`ReachInteractor.cs:3-14`); request ids that give the same answer twice (`ShopLedger.cs:286-296`); one column with a
count out of its capacity (`ShopLedger.cs:300-322`); put back as one operation (`ShopLedger.cs:327-365`); paying with
nothing changed when the money is short (`ShopLedger.cs:461-479`); storage with door and category checks
(`ShopLedger.cs:211-222, 392-427`); per-copy ids with the placement prefix (`KiranaProtoGame.LocalizeIds`,
`KiranaProtoGame.cs:89-122`). The skill says "do not fork the ledger" (`.claude/skills/kesar-shop-interactions/SKILL.md`),
so the plan below makes the shared code work in both places and keeps v3's checks passing.

### Feature labels: shops and checkout

| Feature | Label | Where it runs today |
|---|---|---|
| Shelf pickup with reach rules (still, facing, clear path, customer side) | Existing and verified (v3, 109/109 per the skill) | Prototype scenes only (`ReachInteractor.cs`, `KiranaProtoGame.cs:257`) |
| Basket and put-back (R), one return operation | Existing and verified | Prototype scenes only (`ShopLedger.cs:327-365`) |
| Self-checkout with bill, tax, confirmation and receipt | Existing and verified | Prototype scenes only (`KiranaProtoUI.cs`, `ShopLedger.Pay`) |
| Shop stock for the 13 shop designs (picks, kiosks) | Existing but requires adaptation | Street scene of 22 only (`StreetSetScene.cs:186-213`). Baked static in the Kesar game (`FPSKitKesarNew.cs:107`) |
| Goods locked behind a cooler, fridge or display door | Partially implemented | Kirana B lid (12 picks) and Building 1 cooler only. Sweets: none (row 7 above) |
| Any shop interaction in the Kesar game | Missing | Only the otla collect point and the chai point (`KesarJobs.cs:102-110`) |
| Unpaid exit and offence counting | Existing but requires adaptation | Prototype only. Needs LAW rules before it is used in the demo (`Docs/direction/RULE_CONFLICTS.md` 5) |
| Shopkeeper at the counter | Missing | No posted citizens. Kesar citizens are walkers with no identity (`Docs/FP15_SAVE.md` table, "Citizens") |

---

## 2. The smallest path to one fully working shop in the Kesar game

**Recommended shop: Mehta Sweets** (slot `SLT-000026`, design `D_ShopHouse_sweets_a`). It is already on the demo
route, it has a cooler, and its kaju katli is the delivery that Ishaan complained about. Patel Kirana is the other
choice: Building 1 already has its cooler locking (`PatelShopScene.cs:234`), but it is the busiest geometry.

| Step | What | Depends on | Coding h | Studio h |
|---|---|---|---|---|
| S0 | Decisions: which shop; the currency for the till (section 5); the self-checkout and the shopkeeper's counter coexist or not. The LIFE-008 revision, if the delivery changes with it. | Ishaan, the keeper | 0 | 0 |
| S1 | **Data:** link the sweets that sit in the visi-cooler to `HINGE_cab_GF_visi_cooler_13_door` through `behind` in the export. Merge the two kaju katli SKUs or give each its own clear name. This is a Blender export on the laptop (`reference-kesar-building-verify-steps`), so it needs Ishaan's go-ahead and a temperature check. | S0 | 2-4 | 0 (laptop Blender, about 0.5 h) |
| S2 | **Builder:** for a design marked "playable shop", keep each column's units addressable in the Kesar full version. Use one goods mesh per shop with an index range per unit, so hiding a unit rebuilds the index list. This is the same technique `KesarBuildings` already uses for blocks (`KesarBuildings.cs:10`), and it adds no draw call per unit. Also emit a small shop-map asset in building-local space: target id, access box, facing, capacity, unit ranges, the `openWith` door name and the kiosk. Edit the generator, never the output. | S1 | 8-12 | 2-3 (two or three rebuild rounds) |
| S3 | **Shared ledger, second home:** give `ShopLedger` a storage backend. The profile file stays for v3. The new backend is a Save v2 section `shops/<region>`, written in the same whole save as the place and the money. Paying asks the money owner (section 5, or `KesarCredits` until then) instead of `D.cash`/`D.card`. The clock reads `GameClock`. All Kirana v3 checks must still pass on the file backend. | S2, a money decision | 6-10 | 1-2 (v3 regression and the Kesar save checks) |
| S4 | **`KesarShop` source for `KesarInteract`:** binds the shop map when `KesarBuildings.Make` builds the full version and unbinds it when the version goes. Ids get the placement prefix. Boxes are building-local, so an origin shift cannot affect them. Candidates: Take (E), Put back (R), Checkout (E), Door, each with a reason when refused: door shut, moving, wrong side, empty, short of money. **This needs new `Kind` values and a put-back verb in `KesarInteract.cs` (`:20, :23`), which this audit was not allowed to change. The session that owns it must approve.** | S3 | 8-12 | 1 |
| S5 | **Basket and till screen in the Kesar pixel UI**, reading only the ledger (as `KiranaProtoUI` does). | S4 | 6-10 | 0 (the Studio has no graphics) |
| S6 | **Tests:** port the v3 phases that apply: last unit, put-back both ways, locked cooler, short money, restart. Add the Kesar cases: after streaming out and back, after an origin shift, payment killed at each save step, 30 presses give 30 takes and not 31 (one request id each), and one press never takes and opens a door at once. | S4, S5 | 8-12 | 2-3 |
| S7 | **His rendered trip on the laptop:** prompts, the empty row, the cooler, paying, restart (skill "Verification" 2). | S6 | 0 | 0 (about 1 h of laptop time, at a time he chooses) |
| | **Total** | | **38-60** | **6-9** |

**Labels:** Mehta Sweets as a working shop is **Proposed**. S1-S6 are **Missing**. S3 builds on **Existing but
requires adaptation**.

---

## 3. The delivery upgrade (Mehta Sweets example)

Target flow (Proposed):

1. **Offer:** the shopkeeper at the counter offers the job (E on the shopkeeper). The job reserves one kaju katli box
   in that column, so the player cannot buy the last one and leave the job without an item.
2. **Fetch:** the player opens the cooler (door candidate) and takes the reserved box (Take). The box goes into job
   custody as an **order line**: it belongs to the recipient and is never put on the player's bill.
3. **Pack:** at the counter the shopkeeper packs it, and the box becomes the physical parcel in hand
   (`Docs/OBJECT_INTERACTION_AND_STORAGE.md` §8).
4. **Carry:** the parcel is shown in hand. If dropped it lies on that region's ground and stays forever while its job is
   open (a request already filed: `OBJECT_INTERACTION_AND_STORAGE.md` §10 question 2), and the marker points to it.
5. **Hand-over:** at Mehta's unit 1, a knock (E at the door) brings one resident to the doorway, then E hands over.
6. **Payment:** one write holds the parcel leaving custody, the job done, the next stage and the payment transaction
   (`pay:<job>`), as `KesarJobs.Deliver` does now (`KesarJobs.cs:194-206`).

**Recovery: the job never gets stuck** (LIFE-008: "Nothing expires and nothing fails"):

| Case | What happens |
|---|---|
| Shopkeeper away (pushed off post, crowd, shop closed at that hour) | After a short wait, the counter itself offers "Take the order slip" and the job goes on self-service. The shopkeeper walks back to the post with no pop-in (PROTOTYPE-002). |
| Item unavailable (column empty) | The reservation made at the offer prevents this in normal play. If it happens anyway, for example in an old save, the shopkeeper hands a packed box "from the back", made in job custody. |
| Cooler stuck or locked | A job's own fixture is never locked. If the door is broken, the order is handed over at the counter. |
| Recipient not home, asleep or unreachable | After a knock with no answer and a few seconds, the existing LIFE-008 entrance point accepts the parcel at the doorstep. That is today's point, kept as the fallback that always works. |
| Parcel lost (fell out of the world, destroyed) | The shop makes a replacement in job custody, with no penalty. The duplicate check at load (design §3) ensures only one exists. |
| Quit or crash at any step | Every step is a job stage in `SaveV2.Jobs`. Payment keeps its id. The existing 15-step payment kill test is extended to the new stages. |

| Step | Label | Depends on | Coding h | Studio h |
|---|---|---|---|---|
| D1 Posted shopkeeper: a citizen held at a counter post, a role placeholder with no identity (his FP1.5 instruction) | Missing | KesarPeople, NPC rule decision | 8-14 | 1-2 (people cost check) |
| D2 Order line and reservation in `ShopLedger` (new line state, never billed) | Missing | S3 | 4-6 | 0.5 |
| D3 Physical parcel instance and carry pose (own code; ideas from `PatelCarryCheck` only, read, never depended on) | Missing (design only: `OBJECT_INTERACTION_AND_STORAGE.md` §8) | O1, O2 | 8-12 | 1 |
| D4 Recipient at the door: one resident placeholder, knock, door opens (`InspectionDoor`), hand-over point inside the doorway, doorstep fallback | Missing | D1, a LIFE-008 revision, FAMILY-001 scope | 10-16 | 1-2 |
| D5 Recovery cases and tests (table above), kill-at-every-step for the new stages | Missing | D1-D4 | 8-12 | 2-3 |
| D6 Pickup and hand-over animation (play-test item 9) | Proposed: reuse existing clips first. A new mocap clip is Deferred. | D3, D4 | 4-8 | 0.5 |
| **Total** | | | **42-68** | **6-9** |

Rules this needs: a **LIFE-008 revision** ("at that building's entrance" becomes "to the recipient, the entrance as
fallback": `RULE_CONFLICTS.md` 8). A new rule for the recipient hand-over and the shopkeeper post. An answer to the
dropped-parcel question.

---

## 4. Objects and storage

### Feature labels

| Feature | Label | Where |
|---|---|---|
| One resolver, one press one action, priority and refusal reasons | Existing and verified | Kesar game (`KesarInteract.cs:59-86`; Q-02, Q-04, E-09 in `JOBS_REPORT.md`) |
| Doors, fridge and cupboard doors saved per placement and part | Existing and verified | Kesar game (`KesarPlayer.cs:77-96`, `KesarBuildings.cs:309-321`, `Docs/FP15_SAVE.md` table) |
| Grab, carry and throw a physics prop | Existing but requires adaptation | Prototype scenes only (`PropInteractor.cs:12-34`; `PatelShopWalk.cs:125-127` reads keys directly) |
| Damageable props, asleep when far | Existing but requires adaptation | Physics prototype and Building 1 (`PhysicsProp.cs`, `PropWorld.cs`). None in the Kesar game |
| Home storage (fridge, almirah) with slots, categories and door | Existing and verified in the prototype. Requires adaptation for Kesar | Prototype (`ShopLedger.cs:43, 136-140, 392-427`; `StreetSetScene.cs:215-224` makes them for all 22 designs) |
| Save v2 records for items, containers, ground, inventory | Partially implemented: the record shapes exist; Kesar writes none of them | `SaveV2.cs:65, 123, 128-137, 148`. Only the generators fill containers (`FPSKitWorldGenG3b.cs:332`, `FPSKitDPilot.cs:733`) |
| Item instance ids, one authoritative location, duplicate check at load | Missing (designed: `OBJECT_INTERACTION_AND_STORAGE.md` §3) | — |
| Dropped-item expiry (ITEM-004) | Existing but requires adaptation: the logic exists and nothing calls it in Kesar | `SaveV2.cs:408-427` |
| The parcel as an object | Missing: the parcel is a job id string | `SaveV2.cs:109` |
| Co-op item transfers by intent | Deferred | design §7 |

### Recommended sequence (one owner at a time; each step ends green on the Studio)

| Step | What | Depends on | Coding h | Studio h |
|---|---|---|---|---|
| O1 | **Definitions, instances and the location table.** Item definitions as data. Instance ids `I-<world>-<counter>` with the counter in `meta`. One location per instance (world ground, hand, inventory, NPC, container, vehicle, job custody). Every move is one in-memory operation inside one whole save. A duplicate check at load. Additive fields only, and no `SaveMigration.Version` change. | — | 8-12 | 1 |
| O2 | **Kesar action profile** (below). | — | 4-6 | 0.5 (`VerifyControls`, `VerifyTouch`) |
| O3 | **One working shop** (section 2, S1-S7). Goods go into the bag as logical items, using O1 records. | O1, money decision | 38-60 | 6-9 |
| O4 | **Home storage** in the player's own home first: fridge and almirah as `SaveV2.Container` per placement and part, through the shared `ShopLedger` storage operations (the 2026-12-11 rule: every fridge and almirah is real per-copy storage). | O1, O3's S3 | 8-12 | 1-2 |
| O5 | **Hand:** G grabs and places, F throws, for `PhysicsProp`s with a lift spec, in interiors only, within the 28 m wake radius (design §6). A thing in flight is put to rest before its tile unloads. Ground items per region, with ITEM-004 expiry. | O1, O2 | 12-20 | 2-3 (props cost with 24 citizens) |
| O6 | **Physical parcel** (D3) and the Mehta delivery (D1-D6). | O3, O5 | 42-68 | 6-9 |
| O7 | Vehicle storage, NPC inventories, theft of stored items | Deferred (needs ownership and theft rules: design §10 question 3) | — | — |
| O8 | Co-op intents for items | Deferred | — | — |

Why this order: O1 is the base. Every later step needs one id and one location per object, or it will duplicate items
across streaming and saves. The shop comes before the hand because it fixes Ishaan's findings 6-8 with the least risk.
It reuses verified logic and adds no physics cost. The hand (O5) is the riskiest step for performance and comes after
the shop has proved O1.

### The input conflict and a Kesar action profile (Proposed)

**The facts.** `ControlSettings.bomb = G` (`ControlSettings.cs:49`) and `useItem = F` (`:53`) are bound into the one
play map as `GameAction.Bomb` and `GameAction.UseItem` (`GameInput.cs:238-239`). `KesarPlayer` already makes **its own
copy** of the controls and blanks the movement keys in it (`KesarPlayer.cs:36-39`). `KesarInteract` has the verbs Grab
and Throw with no binding (`KesarInteract.cs:23`). Kirana's put-back uses `GameAction.Reload` (R)
(`KiranaProtoGame.cs:258`). That is free in Kesar today, but it would clash once combat with reloading comes to the
demo.

**Proposal:**

1. Add `GameAction.Grab`, `GameAction.Throw` and `GameAction.PutBack` **at the end of the enum**
   (`GameInput.cs:9`), so the existing values keep their numbers. Add matching `ControlSettings` fields that default to
   `KeyCode.None`, so the main game's `Controls.asset` and its checks are unchanged.
2. Kesar's copy, in `KesarPlayer.Awake` where the move keys are already blanked, sets `grab = G`, `throw = F`,
   `putBack = R` and sets `bomb = useItem = None`. Kesar is the only place they are bound. The main game keeps G = bomb
   and F = item.
3. When combat comes to the demo, choose the Kesar weapon keys in the same copy. Suggestion: reload stays R in the main
   game; in Kesar, put-back moves to the basket screen alone or to a key Ishaan picks. Run the conflict check the
   controls screen uses before shipping.
4. Pad and touch: add the pad bindings in `AddPadBindings` and keep `InputPrompts.PadGlyph` matching (CLAUDE.md
   "Input"). On touch, Grab is a button that toggles (tap to grab, tap to place). No hold, because of his touchpad.
5. `PatelShopWalk`'s and `KesarDashboard`'s direct keyboard reads stay in the prototypes. The Kesar code never copies
   them.

Coding 4-6 h. Studio 0.5 h. Needs the owner of `KesarInteract.cs` and Ishaan's approval of the keys.

---

## 5. Money: a multi-currency transaction service (Proposed)

### What exists (four money stores today)

| Store | Label | Evidence |
|---|---|---|
| `Wallet`: main-game coins in PlayerPrefs | Existing and verified. **Never touched** (ECON-004; M-02 grep check) | `Docs/ECONOMY.md` "Today" |
| `KesarCredits`: ECON-004 demo credits, inside the jobs section | Existing and verified (150 exactly, payment kills 15/15) | `KesarCredits.cs:97-139`, `SaveV2.cs:116` |
| `SaveV2.Ledger`: accounts plus a transaction log, refusing a repeated id | Existing but requires adaptation: one currency, no balance check, no index | `SaveV2.cs:69-92`. `Apply` searches the whole list for each id (`:86`). Accounts made by `Apply` lose their owner (`:87-88`, so the credits account has `owner = ""`) |
| `ShopLedger` cash and card | Existing (prototype) but requires adaptation | `ShopLedger.cs:83, 473` |
| `CoopWorld` balances and decided requests | Existing (co-op test), separate | `CoopWorld.cs:43, 59-62, 203` |

The world-level `ledger` section exists, is always written (`SaveV2.Durable.cs:60`), and nothing in Kesar uses it. The
credits were put inside `jobs` on purpose. Damaged-section repair takes a part from the previous save
(`Docs/FP15_SAVE.md` limits), and keeping both in one section means a payment and its job can never come from two
different saves (`SaveV2.cs:114-116`).

### Currency records (data, owned by the rulebook; names are left to Ishaan)

Placeholder ids `cur.A`, `cur.B` and `cur.C` are used here only for the examples. One record per currency:

| Field | Type | Meaning |
|---|---|---|
| `id` | string, permanent | never reused (like WORLD-006 ids) |
| `name`, `symbol` | string | display only; **for Ishaan to choose** |
| `minorDigits` | int 0-3 | precision: 2 means 100 minor units per major unit |
| `region` | country id | where it is the default (till, salary, prices) |
| `baseRate` | long | value of one **minor** unit in reference micro-units (µref). µref is an internal yardstick, never shown |
| `spreadBp` | int | basis points taken on each side of an exchange |
| `lowBp`, `highBp` | int | bounds: the rate stays within `baseRate × [lowBp, highBp] / 10000` |
| `volatilityBp` | int | the largest random step in one interval |
| `reversionBp` | int | pull back toward `baseRate` each interval |
| `history` | list of (interval, rate) | the last N fixes, for the HUD and the exchange board; older ones can be recomputed from the seed |
| `maxBalance`, `maxTransaction` | long | bounds that also keep the arithmetic from overflowing (below) |

Every number above is a rule parameter read through `RuleParams`, never typed in code (CLAUDE.md "Foundation" 3).

### Bounded, reproducible offline fluctuation

- **When:** once per simulation interval. The proposal is one fix per game day at a fixed game hour, from
  `GameClock` (TIME-001), with interval number `k = floor(gameDay)`. On reopening, the missing intervals are computed
  one by one (TIME-002 catch-up), capped at 365 steps.
- **How, in integers only:**
  - `noise = (H(worldSeed, currencyId, k) mod (2·vol + 1)) − vol`, in basis points;
  - `pull = −(rate − base) × reversion / base`, in basis points;
  - `rate_k = clamp(rate_{k−1} + rate_{k−1} × (noise + pull) / 10000, base × low / 10000, base × high / 10000)`.
- `H` is a fixed 64-bit hash written in our code (for example SplitMix64 over the bytes). It is never
  `string.GetHashCode` or `UnityEngine.Random`: the first is not stable across runtimes, and the second is shared
  global state.
- **Reproducible:** the same world seed and the same interval give the same rates on every machine and after every
  reload. Only the host computes; clients receive the fixes.
- **No unbounded speculation:** keep `volatilityBp ≤ 2 × spreadBp`, so a buy-and-sell within one interval, or across
  one step, can never profit. A slow trend across many days can, within the bounds. Whether that is allowed is a
  decision for Ishaan.

### One authoritative transaction service

There is one owner system, `Money` (Proposed). Only it moves money. It works over `SaveV2.Ledger`, with these
additions, all additive so a missing field reads as its default:

- `Account.currency` and `Account.kind`: a player's or household's account cannot go below zero. A shop or "the
  economy" is an issuer account that can.
- `Transaction.kind`: purchase, payment, transfer, exchange, refund, opening or migration.
- `Transaction.legs`: a list of (account, currency, signed amount). Each currency's legs must sum to zero, except on
  issuer accounts. An exchange is **one** transaction with four legs, so it is applied whole or not at all. An old
  transaction with no legs reads as one credits leg from its `from`, `to` and `amount`.
- `Transaction.requestId`, `refundOf`, `quote` (the interval `k` and the rate used), and a stored `result`, so a
  repeated id gets the same answer (as `ShopLedger.Requests` does, `ShopLedger.cs:286-296`).
- An index of ids (a `HashSet`, not saved, built on first use through a null-checked property, as CLAUDE.md
  "Statics" asks). Without it `Apply` gets slower as the log grows (`SaveV2.cs:86`).

Operations, each **validate, then apply all or nothing, then raise an event**:

| Operation | Checks |
|---|---|
| `Purchase(id, buyer, seller, currency, amount, grant)` | Refuse if short, then charge, then grant (ECON-004 order). The grant runs only after the apply returns true. Note: today's chai sets the count before charging and undoes it on refusal (`KesarJobs.cs:212-213`). The service should keep the ECON-004 order exactly. |
| `Pay(id, from, to, currency, amount)` | Job pay ids stay `pay:<job>` |
| `Transfer(id, from, to, currency, amount)` | Same currency on both sides |
| `Exchange(id, account, fromCur, toCur, amountIn, quote)` | The quote must be for the current interval, or it is refused with "rate changed" and a new quote. An output of zero is refused. Bounds apply. |
| `Refund(id, original, amount)` | In the original currency, never re-exchanged. Refunds of one transaction can never total more than its amount. |
| Every operation | Amount > 0; the currency exists; the account's currency matches; the result stays within 0..`maxBalance`; no overflow (checked arithmetic, with the bounds sized so `maxBalance × maxRate` fits a `long`); the id is not seen before, else the stored result comes back. |

**Host authority:** clients send intents carrying their own request ids. Only `NetSession.IsAuthority` applies them,
and `SaveV2.Write` already refuses a non-authority writer (`SaveV2.cs:237-239`; `Docs/MULTIPLAYER.md:38, 85`). Single
player is the host, so there is one code path.

### Rounding: exchange loops lose money and never gain it

Rules:

1. Money is a `long` in minor units. No float or double anywhere in money.
2. Shop tax stays per line, rounded half up (`ShopLedger.cs:232-237`). That is the approved v3 rule and has nothing to
   do with exchange.
3. Every exchange step **rounds toward the house**. What the player receives is rounded down. When a target amount is
   fixed (paying a price in another currency), what the player pays is rounded up.
4. The spread is taken on both sides: the source currency is sold at `mid × (1 − spread)` and the target is bought at
   `mid × (1 + spread)`.
5. An exchange whose output rounds to zero is refused, and nothing is taken.

Why a loop cannot gain, even with no spread: say `y = floor(x × a / b)`. Then `y ≤ x × a / b`, so
`floor(y × b / a) ≤ x`. Every leg can only stay level or lose, so any chain of legs ends at or below its starting
value.

**Worked example** (placeholder currencies, spread 50 bp each). `cur.A` has 2 digits and one minor unit = 10,000 µref.
`cur.B` has 2 digits and one minor unit = 2,500 µref. The player starts with 100.00 A, which is 10,000 minor units.

- **A to B:**
  - value = 10,000 × 10,000 = 100,000,000 µref;
  - after A's spread: × 9,950 / 10,000 = 99,500,000 µref;
  - B bought at 2,500 × 10,050 / 10,000 per minor unit;
  - B received = floor(99,500,000 × 10,000 / 25,125,000) = floor(39,601.99) = **39,601 minor units (396.01 B)**.
  - With no spread this would be 40,000 (400.00 B).
- **B back to A:**
  - value = 39,601 × 2,500 = 99,002,500 µref;
  - after B's spread: × 9,950 / 10,000 = 98,507,487.5, rounded down to 98,507,487;
  - A received = floor(98,507,487 × 10,000 / 100,500,000) = floor(9,801.74) = **9,801 minor units (98.01 A)**.
  - The round trip costs 1.99 A, about 2 %, which is 4 × 0.5 % plus the rounding.
- **Precision 0:** `cur.C` has 0 digits and one unit = 120,000 µref. 0.05 A (5 minor units) to C rounds to 0, so it is
  refused and nothing is taken. With no spread, 100.01 A to C gives 833 C, and back gives 9,996 minor units (99.96 A).
  Even without a spread, the rounding alone loses money.

These figures were checked with a throwaway script during this audit, together with 200,000 random no-spread loops
across three currencies (none gained). That is arithmetic, not a game test. The real property test belongs in the
service's checks (step M1 below).

### Save v2 sections, without raising `SaveMigration.Version`

- **Where:** in the existing world `ledger` section (`SaveV2.cs:173`, always written: `SaveV2.Durable.cs:60`). The
  currency definitions and rate history go into a `money` block inside it. No new top-level section is added, because
  `SaveV2.Apply` silently ignores unknown section names (`SaveV2.cs:319-328`).
- **Keeping payments and their effects together:** today that is achieved by keeping credits inside `jobs`. With a
  shared ledger, extend the loader's repair: the sections `ledger`, `jobs` and `shops/*` form one **repair group**. If
  any of them is damaged, all of them come from the same previous save. Each also carries the ledger's sequence number,
  so a mismatch is detected and refused, never mixed. This is a `SaveV2.Durable` change with its own kill and damage
  tests, run on isolated data first (CLAUDE.md "Open world").
- **Downgrade safety:** an older build ignores fields it does not know (JsonUtility) and would drop them when it next
  writes. The code has one global `SectionVersion = 1` (`SaveV2.cs:200, 259`), and a newer section version already
  opens the save read-only (`SaveV2.cs:305`, `SaveV2.Durable.cs:56`). Proposal: give sections their own versions, as
  `Docs/WORLD_ARCHITECTURE.md:291-293` already describes, and raise only `ledger` to 2. An old build then opens a
  multi-currency save read-only instead of losing currencies. `SaveMigration.Version` (PlayerPrefs) is not involved.

### Migrating today's ECON-004 credits without loss

1. On load, if `jobs.money` holds transactions and the ledger has no `migrate:econ004:v1`, apply one migration
   transaction with that id. It opens the player's account in the chosen currency with exactly the credits balance
   (`KesarCredits.Balance`, `KesarCredits.cs:118`), at a conversion **Ishaan chooses**: for example 1 credit = 1 major
   unit, so 150 credits become 150.00 = 15,000 minor units.
2. Copy every old transaction id (`start`, `pay:*`, `buy:*`) into the ledger's id index as **imported**, so
   `pay:job.desai-groceries` is still refused if offered again. The job section's `Earned` sum reads the imported
   records (`KesarJobs.cs:80`).
3. `jobs.money` is kept as it is, read-only, with a marker. Nothing is deleted. Rollback means removing the migration
   transaction, which brings back today's behaviour.
4. Everything happens in one write. A test kills the migration at every save step, runs it twice (applied once), rolls
   it back, and uses a damaged `ledger` and a damaged `jobs`. Run on a copy of his FP1.5 and jobs saves first. `Wallet`
   is never read or written (M-02 stays green).
5. ECON-004 needs a revision that names the new owner (`RULE_CONFLICTS.md` 7). `KesarCredits` becomes a thin wrapper
   that calls `Money` and keeps its public calls, so `KesarJobs` does not change.

### Money steps

| Step | What | Depends on | Coding h | Studio h |
|---|---|---|---|---|
| M0 | Rules from the keeper: currency records and parameters, exchange bounds, the ECON-004 revision; names chosen by Ishaan | Ishaan | 0 | 0 |
| M1 | Integer money maths: conversion, spread, rounding, bounds, the fixed hash. Property tests: no loop gains, no overflow at the bounds, reproducible fixes | M0 | 6-10 | 0.5 |
| M2 | `Money` service over `SaveV2.Ledger`: legs, accounts per currency, validation, results returned again for repeated ids, the id index, events | M1 | 10-14 | 1 |
| M3 | Fluctuation at intervals, history, catch-up after reopening | M1, TIME-001/002 decision | 4-8 | 0.5 |
| M4 | Save: per-section versions, the repair group, the ECON-004 migration and its tests | M2 | 8-12 | 2 |
| M5 | Wire-up: `KesarCredits` as a wrapper, the shop till (S3), an exchange counter screen (needs a place on the map), HUD balance per currency | M2, M4, S3 | 6-10 | 1 |
| **Total** | | | **34-54** | **5** |

For the demo, M1, M2, M4 and M5 can run with **one** currency. Fluctuation (M3) and the exchange counter can wait
until a second country is reachable. At that point they become Deferred.

---

## 6. Dependencies

```
Decisions (S0, M0, LIFE-008 r3, ECON-004 r3, keys)
  ├─ O2 Kesar action profile ───────────────┐
  ├─ O1 item instances + locations ─────────┼─ O5 hand (G/F) ─┐
  ├─ M1 → M2 → M4 (money, migration) ───────┤                 │
  │        S1 → S2 → S3 (needs M2 or the    │                 │
  │                   interim KesarCredits) → S4 → S5 → S6 → S7 (one shop)
  │                                         └─ O4 home storage│
  └─ D1 shopkeeper ─ D2 order line (S3) ─ D3 parcel (O1, O5) ─ D4 recipient ─ D5 recovery ─ D6 animation
```

The shop can start on the existing `KesarCredits` (one currency) and switch to `Money` at M5. That way neither track
blocks the other.

What can run in parallel without touching the same files:
- M1-M3 (new files only);
- O2 (`ControlSettings`, `GameInput`, `KesarPlayer`);
- S1 (Blender export data);
- D1 (`KesarPeople`).

S2 and S4 must not overlap with any other generator or scene regeneration: one Studio job at a time.

---

## Decisions for Ishaan

1. **Which shop first:** Mehta Sweets (recommended: on the route, has a cooler) or Patel Kirana?
2. **Shopkeeper and self-checkout:** does a shop keep the v3 self-checkout, have a shopkeeper at the till, or both?
3. **Delivery hand-over:** a recipient at the door, with the doorstep as the fallback when nobody answers? This needs
   the LIFE-008 revision.
4. **Shopkeeper and recipient as placeholders with no identity** (your FP1.5 instruction) for this demo, or real
   household members (FAMILY-001 moved into the demo)?
5. **The kaju katli SKUs:** one product or two (260 and 250 today), and which sweets sit in the cooler.
6. **Keys:** G = grab or place and F = throw in Kesar only, with bomb and item unbound there. Where put-back goes once
   R is needed for reloading.
7. **Currencies:** the names, symbols, digits and regions; how many in the demo (one is enough to start); whether
   rates move in the demo at all.
8. **Credits conversion:** 1 credit = 1 major unit of which currency?
9. **Exchange policy:** spread size, and whether slow trends may be profitable within the bounds.
10. **Rate interval:** once per game day. That depends on TIME-001's day length and the TIME-002 catch-up decision.
11. **Laptop time** for the S1 Blender export and the S7 rendered trip.
12. **Approval for changing `KesarInteract.cs`** (new kinds and the put-back verb) and the shared `ShopLedger` (storage
    backend, order lines), keeping v3's checks passing.

## Risks

- **Item duplication across streaming and saves** if any object moves outside the O1 location table. Mitigation: one
  move operation, one whole save, the duplicate check at load, and tests after streaming and after an origin shift.
- **Two resolvers on one key.** Bringing `ReachInteractor` or `KiranaProtoGame.Update` into Kesar would make one E do
  two things. Mitigation: shop candidates go only through `KesarInteract`; the prototype's input path stays in the
  prototype.
- **World-space boxes after an origin shift** (`ShopTarget.access`, `shopInside`). Mitigation: building-local boxes,
  as the job points already do.
- **Draw calls and memory** if goods are split into separate objects per unit. 13 designs have 23-355 picks each. The
  index-range goods mesh avoids new draw calls. This must be measured against the asset budgets
  (`Docs/ASSET_OPTIMIZATION.md`) before it ships.
- **Processor cost of live props and posted NPCs** on top of 24 citizens, which already cost 0.83-0.92 ms a frame
  (`JOBS_REPORT.md`). Mitigation: interiors only, the 28 m wake radius, and the people cost check in every round.
- **Damaged-section repair mixing saves** once money leaves the jobs section. Mitigation: the repair group plus a
  sequence stamp, with kill and damage tests before any real save is touched.
- **Downgrade data loss:** an older build silently drops unknown fields and sections (`SaveV2.cs:319-328`).
  Mitigation: per-section versions, so an old build opens read-only.
- **Ledger growth:** the id search covers the whole log (`SaveV2.cs:86`) and the jobs section is rewritten whole.
  Mitigation: the id index now. Later, a balance checkpoint that keeps the ids.
- **Clock mismatch:** the shop clock (1 s = 1 min) against TIME-001. Mitigation: the shop reads `GameClock` in Kesar.
  The v3 clock stays only on the file backend.
- **Rules typed into code** in the prototype (currency name, tax, opening balances). Mitigation: in Kesar they come
  through `RuleParams` and data, never through `KiranaProtoGame.Define`.
- **The data gap:** without S1, a fully wired shop still lets kaju katli be taken without opening the cooler. That is
  the exact complaint, so S1 cannot be skipped.
- **Overflow in exchange maths** with large balances. Mitigation: `maxBalance` and the rate bounds sized so every
  product fits a `long`; checked arithmetic refuses otherwise.
- **Estimates are not measurements.** Coding hours are informed guesses. Studio hours are built from measured
  2026-12-19 round times and can grow when the Studio is busy, as it was during the jobs round (90 % load).
