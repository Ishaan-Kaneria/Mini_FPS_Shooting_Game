# Object interaction and storage

Design for picking things up, carrying, placing, storing and throwing them, and for keeping every object in exactly
one place across streaming, saving and co-op. Written 2026-12-23 by a helper session, read-only on the code.

## 1. Purpose and status

- **Design only.** Nothing here is built except what the 31 December demo builds (PROTOTYPE-006): the shared
  interaction resolver, three delivery jobs (LIFE-008), demo credits (ECON-004) and the cutting chai. The parcel stays a
  logical item on the HUD for the demo; it is not a physical object.
- Everything else (G grab, F throw, item instances, storage contents, item moves in Save v2) waits for Ishaan's
  evaluation of the first playable (PROTOTYPE-004/005). It is recorded here so the demo code does not close doors on it.
- No new game rules are made here. Open questions for the rules keeper are listed in section 12. Where this document
  proposes behaviour that no rule covers, it says **proposal**.
- The resolver is described as specified on 2026-12-23. `Assets/Scripts/Runtime/KesarInteract.cs` appeared while this
  was written (untracked, 08:27); section 3 matches that file. Check against the committed version.

## 2. Existing reusable components

Tracked code unless marked otherwise. "Limits" are what stops each one from being the final system as it is.

**`KesarInteract` (resolver, new 2026-12-23, `Assets/Scripts/Runtime/KesarInteract.cs`)**
- Does: every frame asks each `ISource` for `Candidate`s (kind, verb, target id, distance, visible, inReach, priority,
  prompt, reason, act), picks the best available one (highest priority, then nearest, `:59-65`), and one press does that
  one only (`Press`, `:76-80`). Unavailable candidates with `showWhenUnavailable` still give the prompt (a locked door).
- Reuse: the single entry point for every future interaction, including G and F (section 4).
- Limits: one `Best` for all verbs; `Press(verb)` returns null if the best candidate has another verb (`:78`). Grab and
  Throw need their own best per verb (section 4). `Verb.Grab`/`Verb.Throw` exist as names only.

**`KesarPlayer` (`Assets/Scripts/Runtime/KesarPlayer.cs`)**
- Does: is the door source (`Gather`, `:77-82`): the aimed `InspectionDoor` within `doorReach` 2.2 m or `gateReach`
  2.8 m, first solid hit blocks (`Aimed`, `:87-96`); the target id is `<placement id>/<part name>`. `Use` toggles,
  remembers the door and schedules a save (`:84`). Reads Interact through `GameInput.Pressed(GameAction.Interact)`.
- Reuse: the pattern for every source: aim ray, reach, a stable `placement/part` target id, an action that records
  state on the placement.
- Limits: the player carries its own `ControlSettings` copy (`Awake`, `:34-40`); G and F are bound there to the main
  game's `bomb` and `useItem` (see "Blockers").

**`InspectionDoor` (`Assets/Scripts/Runtime/InspectionDoor.cs`)**
- Does: blends a leaf between two exported poses (hinge, slide, roll, seat); `locked` with a label; noun from the part
  name (`_cab_` = cupboard, fridge, freezer, cooler, `:33-36`). Holds no state beyond open/closed.
- Reuse: the door of every storage part (fridge, almirah, cupboard). A storage part's contents are reachable only while
  its door is open, as in Kirana v3 ("Physical access").
- Limits: knows nothing about contents; the storage part id must be resolved separately (section 6).

**`KesarBuildings` / `KesarBuilding` (`Assets/Scripts/Runtime/KesarBuildings.cs`, `KesarBuilding.cs`)**
- Does: `KesarBuilding.id` is the permanent placement id (`SLT-...`, WORLD-006). Door state is kept by
  `placement id + "/" + door name` with the storage region (`Remember`, `:344-348`) and reapplied whenever a full
  version comes out (`SetDoors`, `:309-319`). State lives on the placement, not the design (WORLD-007), already working.
- Reuse: exactly the addressing and the "reapply on stream-in" pattern that storage contents need.
- Limits: the part id is the GameObject name from the Blender export. That is stable only as long as exports keep names
  (WORLD-005 wants stateful part ids in the contract; no contract list exists yet).

**`KesarSave` + `SaveV2` (`KesarSave.cs`, `SaveV2.cs`, `SaveV2.Durable.cs`, `SaveV2Migration.cs`)**
- Does: one world folder, sections, manifest swap as the single commit point (`SaveV2.Write`, `SaveV2.cs:232-266`); a
  section that fails its hash is kept as `.bad` and loads empty; only the authority writes (IDENTITY-004). `KesarSave`
  copies on the main thread and writes on its own thread (`WriteSafe`).
- Records already present: `Item` (instanceId, itemId, owner, category, count, condition, valuable, food, region-local
  lx/ly/lz, droppedGameDay), `Container` (slot, part, locked, version, items), `Region.ground` (dropped items, ITEM-004),
  `Character.inventory`, `Npc.inventory`. Sections: `buildings/<region>`, `characters/<id>`, `npcs/<region>`, `jobs`,
  `ledger`.
- Reuse: item instances, storage contents and dropped items need no new section kind, only fields (section 8).
- Limits: `Item` has no rotation, definition version, manufacture date (ITEM-002), move sequence or transfer id; no
  vehicle or mission-custody holder; no player "hand". `KesarSave` saves doors, place, jobs and money only.
- Lesson from the demo (uncommitted diff of `SaveV2.cs`): the demo moves the money ledger into the `jobs` section so a
  payment and the job step can never be split by one damaged section. Item moves face the same risk (section 6).

**`KesarCredits` (`KesarCredits.cs`)**
- Does: ECON-004, the one owner of demo money; refuse, charge, grant; every payment is a transaction with its own id
  and a replayed id changes nothing (`SaveV2.Ledger.Apply`, `SaveV2.cs:84`).
- Reuse: the template for item transfers: an id per transfer, applied once, written with the state it changes.

**`ShopLedger` + `ReachInteractor` + `ShopTarget` (Kirana v3, `.claude/skills/kesar-shop-interactions/`)**
- Does: shelf columns as `count` of `capacity` real units; take one, put back the exact unit (`ReturnLine`); storage
  units with kind, slots and an `accepts` list (`DefineStorage`, `WhyNotStore` `:211`, `StoreOne` `:392`, `TakeOne`
  `:412`); location strings `store:<unit>#<slot>`; household-theft incidents; every press carries a request id. The
  reach rules (still, facing, clear path, customer side) are in `ReachInteractor`.
- Reuse: the approved behaviour for shops and home storage. The future item system takes over its inventory and storage
  records; the shop keeps its lines, receipts and offences.
- Limits: a prototype with its own profile file, not Save v2; ids are prototype-local; single process, no host.

**`BuildingContainer` / `BuildingInstance` (`BuildingContainer.cs`, `BuildingInstance.cs`, building-set work 2026-12-11)**
- Does: a storage part with a stable local id (`kitchen_fridge`, `bedroom1_almirah`), kind, slots, accepts and slot
  anchors; global id `<buildingInstanceId>/<localContainerId>`.
- Reuse: the right shape for a storage part in a design (slots, accepts, anchors where items stand).
- Limits: keyed by `BuildingInstance.buildingInstanceId`, not the Kesar `SLT-` placement id. Kesar buildings do not use
  it (see "Blockers").

**`PhysicsProp` + `PropWorld` + `PropInteractor` (physics prototype, approved 2026-12-08)**
- Does: props kinematic and free while asleep, woken by a blow, push or fall; at most 20 awake, 12 m simulation
  radius, sleep only when resting; damage stages; `Capture`/`Restore` carry pose, hit points, stage and torn parts
  (`PhysicsProp.cs:349-381`). `PropInteractor` grabs props up to 6 kg, holds them with a velocity spring at 0.9 m,
  drops (G) or throws at 7 m/s (F) (`PropInteractor.cs:65-67, 101-117`).
- Reuse: the physical layer of an item in the world, and the carry feel.
- Limits: reads keys directly from `Keyboard.current` (`:57-67`), not `GameInput`; `propId` is a scene id, not an
  instance id; a prop knows nothing about ownership or storage.

**Not in git (another session's inspection work; ideas only, tracked code must never depend on them)**
- `Assets/Scripts/Runtime/PatelWalkPlayer.cs`, `Assets/Scripts/Editor/PatelCarryCheck.cs`,
  `Assets/FPSKit_Generated/PatelWalk/`. Ideas taken: carrying slows the player to crouch speed and stops sprinting;
  the prompt names the held thing ("G Drop biscuits · F Throw"); a carry check that grabs, walks and drops in a scene.

## 3. Shared interaction flow

As specified 2026-12-23 and present in `KesarInteract.cs`; check against the implementation.

1. **Gather.** Each source adds candidates for what is in aim and reach this frame. Sources now: doors (`KesarPlayer`),
   delivery collect and deliver, the chai purchase and the ending (`KesarJobs`).
2. **Candidate fields.** `kind`, `verb` (Use now), `target` (stable id: `SLT-.../part` or a job point id), `distance`,
   `visible`, `inReach`, `priority`, `prompt`, `reason` (empty = can be done; else "locked", "wrong house", ...),
   `act`.
3. **Choose.** Highest priority among available candidates, then nearest. Priorities: job point 30, door 20, hint 5. A
   job point outranks a door only while every LIFE-008 condition holds (same floor, facing, clear line), so a door next
   to a delivery point works as before elsewhere.
4. **Prompt.** The best one with its key from `InputPrompts.For(GameAction.Interact)`; with none available, the first
   seen-and-in-reach candidate that shows its reason (a locked shutter says so). Hints never steal a press from a door.
5. **One press = one action.** `Press` runs the chosen candidate once and clears `Best`; the next frame resolves again.
   A held key or a repeated press can not run two actions in one frame. Actions that change saved state use an id
   (the delivery's transaction id), so a repeat after a crash is a no-op.

**Adding an interaction type**
- Implement `KesarInteract.ISource` on the system that owns the rule (ARCH-001, one owner per rule), register once with
  `Add`, and add candidates in `Gather`. The resolver never contains rule logic.
- Give it a `Kind`, a priority constant next to the others, a stable target id, and a `reason` for every refusal. Read
  any number from rule parameters (`RuleParams`), never typed in.
- The action calls the owner system (e.g. `KesarCredits.TrySpend`), which writes state and asks for a save. Add a check
  that one press does one action (`Done` counter) and that the refusal reasons appear.

## 4. G grab/drop and F throw (later)

**Input**
- New `GameAction`s (`Grab`, `Throw`) bound through `ControlSettings` (keyboard) and `AddPadBindings` (pad), with
  `InputPrompts.PadGlyph` kept in step. Never raw `Keyboard.current` as `PropInteractor` does today.
- E stays contextual use. G = grab, carry, place, drop (one key, meaning from context). F = throw what is held.
  Optional left mouse = place (not in Kesar's first-person walk, where nothing else uses it; never while
  `MobileInput.Active`).
- Touch: a GRAB/DROP button that appears only with a grab candidate or a held item, and a THROW button while holding.
  Pad: proposal, a face button for Grab and the same with a direction for Throw; to be laid out with the touch work.
- Tap-to-latch (CLAUDE.md, touchpad rule): carrying is never a hold. Tap G picks up and keeps holding; tap G again
  places or drops. A charged throw, if ever wanted, is tap F to start aiming, tap F again to release.

**Resolver**
- Resolve per verb: `Best(Use)`, `Best(Grab)`, `Best(Throw)` from the same gathered list, so E on a cupboard and G on a
  bottle in front of it never compete. The prompt can show two lines ("E Open cupboard   G Take water bottle").
- Grab candidates: a loose item in reach (mass and carry class from its definition), a storage slot's item while its
  door is open, a shelf unit (through the shop's rules, which may make an unpaid line, Kirana v3).
- While holding: G candidates become "place" targets (a surface or storage slot in aim that accepts it, with a reason
  when it does not: "full", "does not fit", "door shut") and "drop" when nothing is aimed. E still opens doors with the
  item held if the item is one-handed (proposal); two-handed items refuse ("hands full").

**Hand slot and carry**
- One hand slot per character (`held`, a location of its own, section 6). Holding moves the instance into the hand in
  one transfer; the world object becomes the held view (kinematic, no collisions with the player).
- Carry feel from `PropInteractor`: velocity spring to a point in front of the eye; heavier items lower the speed (the
  untracked Patel walk slows to crouch speed); over the carry limit the reason is "too heavy".
- Place on furniture: the aimed surface's placement id + part id and a pose relative to that part; snapping to a storage
  part's `slotAnchors` (`BuildingContainer`) when it is storage.
- Drop: the item leaves the hand at the hand point with the player's velocity; it becomes a world item when it comes to
  rest (`PropWorld` already only sleeps resting bodies).
- Throw: `throwSpeed` along the eye, through the same transfer; impacts go through `WorldHit` like blows. Whether
  throwing can break things or hurt people is a rule question (section 12).

## 5. Item definition vs instance

**Definition** (data, one per type; ITEM-001 category owns shared behaviour)
- `defId` (permanent): e.g. `item.drink.water_bottle_1l`, `item.hardware.laptop_basic`, `item.furniture.chair_plastic`,
  `item.food.grocery_packet_atta_1kg`, `item.hardware.television_32`, `item.mission.delivery_parcel`.
- Category, mass, size class (pocket, hand, two hands, furniture), carry limit class, storage tags (matching
  `accepts`: drink, dairy, food, clothes, hardware), valuable by category (ITEM-004), shelf life (ITEM-002) and drink
  flag (ITEM-003), physical prop spec (`PropSpecEntry`), display mesh, price is the shop's, never the definition's.
- Lives in a data file read at start (as `props.json` and the shop picks JSON are), never in code.

**Instance** (state, one per real object that play has touched)
- `instanceId` permanent, `defId` (+ definition version seen), `owner` (character, household or shop id; empty =
  unowned), `condition` (0-1 and damage stage from `PhysicsProp.Saved`), `madeGameDay` and `expiresGameDay` for food
  and drink (ITEM-002, computed, ARCH-012), `count` for stackables, optional `missionRef` (job id), `moveSeq` and
  `lastTransfer` (section 6), and its pose when it lies in the world.
- Its location is not a field: it is the record that holds it (section 6).

**Untouched generated contents are not instances.** A shelf's stock and a fridge's starting contents are design or
override data (WORLD-003 "starting contents"). Touching one mints an instance, and the container records how many of
its generated units have been minted. Saves then hold only what play changed (the Save v2 principle).

**Id format (proposal)**: `ITM-` + the host's world-wide counter, e.g. `ITM-000004317`, issued by the host and kept in
`meta` so it only grows. Ids are never reused, even after the item is eaten, sold or destroyed (WORLD-006): the
counter never goes back, and a retired id stays retired. Not derived from location or order of generation, so a move
or a regeneration cannot change it. A save started again from home keeps counting from the old save's counter
(proposal) so backups and the new save can never share an id.

## 6. Locations

Each instance has **exactly one authoritative location**: the one record list that holds it.

| Location | Holder record (Save v2) | Section |
|---|---|---|
| World (ground, a surface) | `Region.ground` (pose in region-local or placement-local metres) | `buildings/<region>` |
| Player hand | `Character.held` (new, one slot) | `characters/<id>` |
| Player inventory | `Character.inventory` | `characters/<id>` |
| NPC inventory | `Npc.inventory` | `npcs/<region>` |
| Building storage part | `Container{slot, part}.items` | `buildings/<region of the placement>` |
| Vehicle storage | `Vehicle{id, part}.items` (new; vehicles are later) | `vehicles/<region>` (later) |
| Mission custody | `Jobs.custody` (new) | `jobs` |

- **Storage is addressed by permanent placement id + stable part id** (WORLD-007), the same key doors use today:
  `SLT-0123/GF_kitchen_fridge`. The part id must be listed in the design's contract (WORLD-005), so a design swap can
  check it.
- **A move is one transfer**: remove the record from the old holder, add it to the new, bump `moveSeq`, set
  `lastTransfer = <transfer id>`, all in memory on the host in one step; then one save commit (one manifest swap). There
  is never a moment in a saved state where both or neither holder has it.
- **Across tiles and regions.** Tiles only stream GameObjects; the save data stays in memory while the world runs. A
  move between two regions changes two `buildings/<region>` sections, and the manifest swap commits both or neither.
- **A damaged section** (kept as `.bad`, loads empty) could hide one side of a move. Two safeguards (proposal):
  - a small derived index `items/index` (instanceId -> holder key + moveSeq), written in the same commit and rebuildable
    from the holders. On load, an instance found in two holders keeps the higher `moveSeq`; the other copy is removed
    and logged. It never makes a location of its own: it is a cache for lookup and the duplicate check.
  - an instance missing from every holder but present in the index is reported (its `.bad` file is kept for recovery),
    never invented again.
- Every transfer has an id (host counter or the client request id, section 10) and is applied once, like a ledger
  transaction.

## 7. The bottle walkthrough

1. **In the shop.** The fridge door at `SLT-0201/GF_visi_cooler` is opened (E, a door candidate). The bottles inside are
   generated stock (design count 12, minted 0). G on one: the shop's rules run (Kirana v3: an unpaid line), the host
   mints `ITM-000004317` (`defId item.drink.water_bottle_1l`, owner the shop until paid, `madeGameDay` from the stock
   rule), sets the cooler's minted count to 1 and puts the instance in `Character.held`. One transfer, one save.
2. **Paying.** The till changes `owner` to the player's character; no move.
3. **Carry to another building.** The bottle is in the hand the whole way. Nothing about it is in any region section;
   streaming tiles in and out touches nothing.
4. **Into a cupboard.** At home the player opens `SLT-0450/FF_kitchen_cab_2` (E), aims at it with the bottle held, G:
   "Put water bottle in cupboard". The host checks accepts and space, then one transfer: remove from `held`, add to
   `Container{slot SLT-0450, part FF_kitchen_cab_2}.items` with its slot index. ITEM-003: outside a fridge a drink spoils
   twice as fast; its expiry is recomputed from the stored timestamps (ARCH-012), nothing ticks.
5. **Leave the district.** The house's full version goes away; its GameObjects (and the bottle's display object) are
   destroyed. The record stays in `buildings/<region of SLT-0450>`.
6. **Return, or restart the game.** When the full version of `SLT-0450` comes out again, the same reapply step that
   restores its doors (`KesarBuildings.SetDoors`) also spawns the display objects for every container record of that
   placement, at the slot anchors. After a restart the section loads from disk first; same result.
7. **Why there is no second copy.** The shop tile's scene never contained an instance: it shows design stock minus the
   cooler's minted count (11). The bottle exists only as the record in the cupboard; the index says the same. Stream the
   shop in again and it shows 11 bottles, not 12, and no bottle on the floor where it was taken.

## 8. Persistence through Save v2

**Who owns what**
- `buildings/<region>`: per placement, door state (today), containers with their items and minted counts, ground items,
  furniture moved. Keyed by placement id + part id, region = where the placement stands.
- `characters/<id>`: hand slot and inventory (player and, later, persistent NPCs via `npcs/<region>`).
- `jobs`: mission custody, job stage and (in the demo) money, all in one section.
- `meta`: the item id counter. `items/index`: derived lookup (section 6).

**Per instance** (fields added to `SaveV2.Item`, additive, so old sections still read): `defId`/`itemId` (exists),
`defVersion`, `owner` (exists), `condition` (exists) + damage stage, `count` (exists), `madeGameDay`,
`expiresGameDay`, `missionRef`, `moveSeq`, `lastTransfer`, pose (`lx, ly, lz` exist; add a rotation) and `onPart`
(placement id + part id it rests on, pose relative to it). Inside a building the pose is placement-local, so the
floating origin, terrain regeneration under the building and a design swap that keeps the part do not move it. Outside,
it is region-local in true coordinates (never origin-shifted, `WorldStreamer.ToTrue`).

**Loading only what is needed (later).** Today `SaveV2.Load` reads every section. With a 25 x 25 km world, the
`buildings/<region>` sections for regions round the players are read when their tiles stream in; the index and the
characters are always read. Spawned display objects exist only for loaded tiles.

**Design replacement and regeneration (WORLD-002/005/007)**
- A swap or regeneration that keeps a part id: its contents carry over untouched (key = placement id + part id).
- Slot indices beyond a smaller new capacity: the extra items stay in the container (over capacity, nothing taken) until
  moved; proposal, a rule question (section 12).
- A part removed that holds items: **WORLD-007 already decides it**: the items move to the owner's spare storage and
  are never deleted. What is open is the case with no owner or no spare storage. **Proposal (not a rule):** a migration
  step moves them to a fallback location, dropped at the placement's main entrance (from its contract) as ground items
  that do not expire, and logs each move (`instance, from, to, why`) in the save. The design contract check
  (`VerifyDesignContracts`, planned at G3) lists such parts before any rebuild.
- Terrain regeneration that moves a ground item's surface: on load, a ground item is snapped to `GroundHeightAt` if it
  would be below or far above the ground (proposal).

## 9. Streaming and performance

- **Unloaded items are data.** Out of range an item is only its record (about 100-200 bytes of JSON). No GameObject,
  no collider, no rigidbody.
- **Loaded but still items are cheap.** Items in storage are display meshes without rigidbodies (drawn only when the
  door is open or the part is see-through). Items on surfaces are kinematic `PhysicsProp`s, asleep (`PropWorld`: they
  cost the physics nothing).
- **Physics only near players.** `PropWorld` budgets stay: 12 m simulation radius, at most 20 awake, sleep only when
  resting (nothing freezes in the air). Never thousands of rigidbodies: a tile's items become physical only when a
  player is within the radius.
- **Spatial lookup per tile.** The in-memory world keeps, per loaded tile, a list of item ids by placement (storage) and
  by cell (ground), built when the tile streams in, so "items near me" never scans the world.
- **Stable ids across load and unload.** The display object carries the instance id; destroying and respawning it
  changes nothing. A thrown item that lands while its tile unloads is saved at its last resting pose (proposal: an
  airborne item keeps its tile loaded until it rests, as `PropWorld` never sleeps a falling prop).
- **Floating origin.** Saves and the network use true coordinates; display objects use local ones. A shift moves only
  the client's own scenes (`MULTIPLAYER.md` "Coordinates and the floating origin").
- **Budgets to measure** before G and F are built: items per full building (Kirana shelf: hundreds of units), spawn
  cost when a full version comes out (must not exceed the existing door reapply by much), save size per region.

## 10. Multiplayer authority

- **The host decides every transfer** (ARCH-008, IDENTITY-004). A client sends `Request { requestId, verb, instanceId
  or source slot, destination, expectedMoveSeq }`. The host checks reach, permission, space, ownership rules and the
  current `moveSeq`, then applies or refuses with a reason. The client shows the held view only after the host's
  confirmation (a short "taking" state hides the round trip).
- **No duplicates.** The request id is the transfer id. The host keeps recently applied ids (in the save with the
  change, like ledger transactions), so a resent request after a lost packet or a reconnect is a no-op. `expectedMoveSeq`
  makes the second of two players grabbing the same bottle fail cleanly ("already taken").
- **One instance, one holder, one machine.** A guest never holds a copy of record; it only sees replicated views.
  IDENTITY-004: items never leave the host's world with a character.
- **Late joiners.** They receive the item views of their own streamed tiles from the host's records when their tiles
  load (as with NPCs), and the held items of nearby players. Nothing is sent for far regions
  (`CheckObjectVisibility`).
- **Physics.** Thrown and dropped items simulate on the host; clients interpolate (`WorldTransformSync` with true
  coordinates). The thrower's client may predict the throw visually; the host's resting pose is what is saved.
- **Disconnect.** A held item stays in the dormant character's hand during the grace (HEALTH-008), then is saved with the
  character in the host's world. A host that quits saves; a host crash loses only what was not yet saved, and both
  sides of a transfer are lost together.

## 11. The logical parcel becomes physical

Demo today (LIFE-008): `Jobs { current, stage (to_pickup / carrying / to_home), parcel (job id held), destination }`
plus the ledger in the same section. The parcel is a word on the HUD.

Later, without changing how a job progresses:
- At collect, the host mints an instance (`defId item.mission.delivery_parcel`, `missionRef = job id`, owner = the
  recipient household) and puts it in **mission custody** (`Jobs.custody`) together with `stage = carrying`, one write.
  The HUD reads the custody record instead of `parcel`.
- With G built, custody can hand the parcel to the player's hand (`held`); it is still recognised by `missionRef`.
  Putting it down or storing it is an ordinary transfer; the job stays `carrying`, and the marker can point to the
  parcel if it is not held (proposal).
- At delivery, one write: the parcel moves to the recipient (their storage, or it is consumed), the job is marked done,
  the payment transaction (id = the delivery's) is applied. If the parcel is not with the player, the delivery point's
  reason says so ("You do not have the parcel").
- Saves made by the demo carry `parcel` only. A one-time step mints the instance from `parcel` on load and clears it
  (recorded as done; `SaveMigration.Version` untouched).
- LIFE-008 says nothing fails and nothing expires; a lost or broken parcel therefore needs a rule before it can
  happen (section 12). Until then the parcel definition is unbreakable and cannot be thrown (proposal).

## 12. Rules needed (questions for the rules keeper)

Not decided here. To be appended to `Docs/rules/REQUESTS.md` by a session allowed to, and put to Ishaan.

1. **Ownership.** Who owns an item taken from a shop before paying, and from a home? Does owner change on paying only,
   and can a gift or a sale between players or NPCs change it? (Related: LAW-010, Kirana v3 household-theft incidents,
   ARCH-008.)
2. **Theft.** Is taking, storing or moving someone else's item a crime by itself, or only when it leaves their building
   or shop? Is putting an item into someone else's storage allowed? (LAW-010, POLICE-004.)
3. **Damage and breakage.** Can items break when dropped or thrown (glass bottles, the television, a laptop), and what is
   left (shards, a broken item that keeps its id)? Can a thrown item hurt a person, and is it an offence? (PhysicsProp
   stages exist; no rule.)
4. **Expiry beyond ITEM-002/003.** Do items other than food and drink age or lose condition? Does a fridge without power
   count as a fridge (ITEM-003)? Does a minted shop item take its made date from a restock time?
5. **Storage capacity.** Is capacity counted in slots (Kirana, `BuildingContainer.slots`), by size class, or by volume?
   What happens to items over capacity after a design change? Can a player own spare storage (WORLD-007 "the owner's
   spare storage")?
6. **No owner or no spare storage.** When a removed storage part's items have no owner's spare storage (WORLD-007),
   where do they go? Proposal: dropped at the placement's entrance, never expiring, logged.
7. **Dropped items beyond ITEM-004.** Does a dropped non-valuable inside a building (on a table, not in storage) count as
   dropped and vanish after `dropped_item_days`? Do placed items differ from dropped ones? Does a mission item ever
   expire?
8. **Restocking.** Do shops restock taken units, how often, and from where (ECON-001 NPCs buy too)?
9. **Carrying limits.** One hand slot only, or two hands plus a bag? Carry mass limit, and does carrying slow the player
   (the physics prototype uses 6 kg; the Patel walk slows to crouch speed)?
10. **Mission items.** Can a parcel be dropped, stored, stolen by an NPC or lost, and what does that do to LIFE-008's
    "nothing fails"?
11. **Co-op.** Can one player take an item from another's hand or storage, and with which permission (co-owner,
    tenant, guest)?

## 13. Milestones (after the demo, in order)

1. **Definitions and instance records.** Item definition data, `SaveV2.Item` fields, the id counter in `meta`, the
   derived index. Proves: round trip of instances in isolated saves; ids never reused across delete and restart.
2. **Transfers.** One host-side transfer operation over all holders, with transfer ids, `moveSeq` and the duplicate
   check on load. Proves (batch test): 10,000 random moves, crash injected at every save step (`SaveV2.BeforeStep`),
   never a duplicate or a loss; a `.bad` section is reported, not invented.
3. **Storage parts in the contract.** List storage part ids per design (WORLD-005); map Kesar parts (`_cab_`, fridge,
   almirah) to a storage record with slots, accepts and anchors; contents spawned on stream-in next to the door reapply.
   Proves: a container keeps contents across streaming and restart; a design check refuses a dropped part with
   contents.
4. **G grab, place, drop (single player).** `GameAction.Grab` through `ControlSettings` and touch, per-verb resolver,
   hand slot, placing on surfaces and into storage, tap-to-latch only. Proves: the bottle walkthrough (section 7) in a
   built game, recorded with real keys, plus restart.
5. **Shops on the shared items.** Kirana v3 behaviour on the instance system (mint on take, owner on pay, put-back is a
   transfer back to the column). Proves: the Kirana v3 checks still pass (109/109) with Save v2 records.
6. **F throw and physical drops.** Throw through the same transfer, landing becomes a world item, `PropWorld` budgets.
   Proves: 20 awake limit holds with a room of thrown items; frame time within budget on the low tier.
7. **Parcel as an item.** Mission custody, demo save step, LIFE-008 unchanged. Proves: every demo continue point still
   resumes exactly; payment once.
8. **Co-op transfers.** Requests and confirmations, two players grabbing one item, late join, reconnect resend.
   Proves (`Tools/net-test.sh --lossy`): no duplicate or lost item across 6 processes.
9. **Migration for removed parts.** After the rule decision (section 12, item 6). Proves: a design swap that removes a
   fridge moves its contents and logs them.

## Blockers and conflicts found in the code

- **G and F are taken in `ControlSettings`**: `bomb = KeyCode.G` and `useItem = KeyCode.F` (`ControlSettings.cs:49, 53`).
  Kesar's own copy of the controls (`KesarPlayer.Awake`) must clear them before Grab and Throw get those keys, or the
  main game and Kesar need separate defaults. Decide before step 4.
- **`PropInteractor` reads keys directly** (`Keyboard.current`, G/F/E/J/K and the mouse, `PropInteractor.cs:57-67`),
  against the input rule. Reuse its physics, not its input.
- **Two placement id systems**: Kesar uses `KesarBuilding.id` (`SLT-...`); the building-set storage code uses
  `BuildingInstance.buildingInstanceId` with `BuildingContainer.localContainerId`. Storage must be keyed by the `SLT-`
  placement id; the container shape can be reused, not its id.
- **Part ids are GameObject names** from the Blender export (`door.name`). Some names repeat inside a building set
  (`GF_almirah_steel_17` across designs, `InspectionTour.cs:248`), which is fine only because the key includes the
  placement id. A rename in an export silently orphans saved state until the contract lists part ids (WORLD-005).
- **The resolver has one best candidate for all verbs** (`KesarInteract.Press`, `:78`); fine for the demo, must become
  per verb before G.
- **`SaveV2.Load` reads every section** at start; acceptable for Kesar, not for a 25 x 25 km world with items (section 8).
