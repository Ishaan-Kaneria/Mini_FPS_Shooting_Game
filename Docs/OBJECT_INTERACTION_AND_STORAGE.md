# Objects, interaction and storage (design, 2026-12-23)

This is a design only: no code in this document is built yet, except where it says **built**. It plans how the demo's
one-key use (E) grows into grabbing, carrying, placing, throwing and storing real objects, without a second save system
and without breaking the delivery jobs. Rules it depends on: ITEM-001..004, WORLD-006, WORLD-007, LIFE-008, ECON-004.
Anything it needs that no rule says yet is listed under "Questions for the rulebook" and sent to `Docs/rules/REQUESTS.md`;
nothing here invents a rule.

## 1. What exists and is reused

| Part | Where | What it gives |
|---|---|---|
| `KesarInteract` (**built**, demo) | Runtime | the resolver: candidates with action, target id, distance, seen, in reach, priority, prompt, reason; one press does one action |
| `InspectionDoor` | Runtime | everything that opens (hinged, sliding, shutter, lid), two baked poses, locked state; its state is saved per placement and part (`SaveV2.Door`) |
| `PhysicsProp` + `PropWorld` | Runtime (physics prototype, approved 2026-12-08) | one damageable prop driven by its spec; asleep = kinematic and free; `Capture`/`Restore` carry pose, damage and torn parts |
| `PropInteractor` | Runtime (prototype player) | G grab and drop, F throw, push by walking; the hand pose and the throw impulse to take over |
| `ShopLedger.StorageUnit` | Runtime (Kirana v3) | a storage unit with an id, home, owner, door, slots and what it accepts; the approved shop flows (basket, put back, pay) |
| `SaveV2.Item`, `Container`, `Region.ground`, `Character` item ids | SaveV2 | item instances, containers per placement and part, ground items per region (ITEM-004), what a character carries |
| `DroppedItems` | SaveV2 | the ITEM-004 expiry of dropped items, valuables kept forever |
| `KesarJobs` (**built**) | Runtime | the logical parcel: `SaveV2.Jobs.parcel` / `destination` |

Read for ideas only, never edited or depended on: `PatelWalkPlayer`, `PatelCarryCheck` and the PatelWalk scene (another
session's, not in git). Their carry pose and the put-down check are worth copying as code of our own when G is built.

## 2. The resolver flow

Every frame the player's `KesarInteract` asks each source for candidates (`ISource.Gather`). Sources now: the doors in
aim (`KesarPlayer`), the jobs (`KesarJobs`: collect, deliver, chai, ending, and the wrong-house hints). Later: a
`HeldItems` source (G/F), and a `Storage` source (open, put in, take out).

1. Gather: each candidate is filled whole (never a half-made one): `kind`, `verb`, `target` (a stable id: placement id
   plus part id, or an item instance id), `distance`, `visible`, `inReach`, `priority`, `prompt`, `reason`.
2. Pick: only `Available` ones (seen, in reach, no reason, has an action); highest priority, then nearest.
3. Show: the best one's prompt with the bound key from `InputPrompts`; if none, the first visible one that wants its
   refusal shown (a locked door says "locked").
4. Press: one press of a verb does the best candidate of that verb, once, and the resolver forgets it until the next
   gather, so a held or repeated key can never do two things.

Priorities: job point 30 > door 20 > hint 5. A held item's own actions (place, drop) will sit at 25, so a delivery
point still wins and a door still opens when nothing is held.

### G and F

The verbs `Use`, `Grab`, `Throw` exist now as names in `KesarInteract.Verb` with no bindings. When they are built:

- the keys are added to `ControlSettings` (keyboard) and `GameInput` actions (pad, touch), never typed in code;
- G is a tap that toggles: tap to grab, tap to place or drop (his touchpad: no hold-and-move); a later hold-to-aim
  placement also accepts tap-to-latch;
- F throws what is held, with `PropInteractor`'s impulse scaled by the item's mass;
- the same candidate pipeline: a grab candidate is any `PhysicsProp` (or loose item) in aim whose spec allows lifting,
  with "too heavy" as its reason otherwise; a place candidate is a surface under the aim with the put-down check
  (clear volume, flat enough, not inside a wall), with its reason when refused.

## 3. Definitions and instances

- An **item definition** (data, like `StoreCatalog` or `jobs.json` items) has a permanent definition id (`item.cutting-chai`),
  its category (ITEM-001), mass, size, valuable flag, and how it looks.
- An **item instance** is one thing in the world: a permanent instance id (WORLD-006, never reused; for example
  `I-<world>-<counter>`, the counter saved in `meta`), its definition id, count, condition, and **exactly one
  authoritative location**:

| Location | Saved in |
|---|---|
| world (lying loose) | its region's `ground` list, region-local position, day dropped (ITEM-004) |
| hand (held) | the character's record (`held`) |
| inventory (carried, not in hand) | the character's record (`items`) |
| NPC | that NPC's record |
| building storage part | the region's `Container` keyed by placement id + part id (WORLD-007) |
| vehicle | the vehicle's record (by its stable id) |
| mission custody | the job's record (`SaveV2.Jobs`), as the parcel is now |

An instance id appears in one of these lists at a time. A move is one operation that removes it from one list and adds it
to the other in memory, and both lists are in the same save write (the save writes all sections together, atomically:
`SaveV2.WriteSafe`). A check at load (`VerifyKesarSave`-style) refuses a save where an instance appears twice, keeps
the copy at its newer location by a per-item move counter, and logs it.

## 4. Storage on placements and parts

- A storage part is a part of a design (a fridge, an almirah, a shop shelf) with a part id that is stable across design
  versions. Its contents are saved under placement id + part id, never in the design (WORLD-007).
- A design update keeps the contents of every part id that still exists. If a new design drops a part that holds items,
  the items move to the owner's spare storage, never deleted (WORLD-007 as written). Which part is "spare storage" is not
  ruled yet (question 1).
- Moving between tiles: the item's record moves with it: when a carried item crosses into another region and is put
  down there, it is removed from the character's record and added to the new region's `ground` in the same write.
  Region files never refer to each other, so a tile unloaded on one side and loaded on the other cannot hold the same
  instance twice.

## 5. Save v2 and design changes

- No new save system and no `SaveMigration.Version` change: items go in the sections that exist (`regions`,
  `characters`, `jobs`, `meta`), each with its section version; new fields are additive (a missing field reads as its
  default), as the jobs section was added in FP1.5 and extended now.
- When a design changes, the loader compares `designVersionSeen` on each placement: parts that exist keep their state;
  dropped parts' contents move as above; added parts start empty. The move is logged once and saved at the next write.

## 6. Streaming

- Only props near the player are live physics: within a radius (the physics prototype used the interior radius, 28 m)
  a `PhysicsProp` may wake; outside it, props are asleep (kinematic, no cost).
- A tile that unloads writes nothing new: its items are already data (`Capture` on sleep or on change). Unloaded items
  exist only as saved records; loading the tile builds them from the records.
- An item in flight when its tile unloads is first put to rest on the ground under it (its record gets that position),
  so nothing falls through an unloaded floor.
- Floating origin: positions in records are region-local or true coordinates (as the job points are), never Unity
  positions, so an origin shift changes nothing saved (the delivery check passes after a shift: KS-JOB tests).

## 7. Host authority (co-op)

- Single player is a host (`NetSession`), so the same path runs in both. Only the authority moves an item between
  locations; a client sends an intent with its own id (`grab:<instance>:<n>`), as payments do with transaction ids.
- The authority applies an intent once: a second intent naming an instance that is no longer where the intent says it
  is, or an intent id already applied, is refused. Two players grabbing one item: the first applied wins, the second
  gets "someone took it".
- The authoritative location table above is the only truth; clients show a predicted hand until the authority confirms.

## 8. The logical parcel becoming a physical one

Now the parcel is logical: `SaveV2.Jobs.parcel` holds the job id and the HUD shows it. Later:

1. At collect, the job creates an item instance (definition `parcel.<job>`) in **mission custody** with the job id, and
   puts it in the player's hand. The job's stage is still `carrying` and does not depend on where the parcel physically is.
2. If the player drops it, it goes to the ground of that region like any item (it is a valuable for ITEM-004 purposes
   while its job is open, so it never expires; question 2). The marker then points at the parcel, and E picks it up again.
3. At the delivery point the deliver candidate requires the parcel instance in hand or in inventory; delivering removes
   it (to the NPC's record) in the same write as the payment and the next stage.
4. A save from the demo (logical parcel only) converts on load: `parcel` non-empty and no instance means one is created
   in the player's hand. Job progress never changes in the conversion.

## 9. Milestones

1. **Demo (built):** the resolver, door/collect/deliver/chai/ending candidates, the logical parcel.
2. **Hand:** G grab and place, F throw for `PhysicsProp`s with a lift spec; instance ids for props; one location each.
3. **Inventory and storage:** carried items, fridges and almirahs as storage (2026-12-11 rule: each is real per-copy
   storage), shop shelves through the Kirana v3 flows.
4. **Physical parcel:** section 8.
5. **Co-op transfers:** intents with ids, the authority's checks (section 7), the duplicate check at load.

## 10. Questions for the rulebook (sent to Docs/rules/REQUESTS.md)

1. Which storage is the owner's "spare storage" when a design drops a storage part (WORLD-007 names it, nothing defines it)?
2. Does a mission parcel that is dropped count as valuable (kept forever), or expire like other items (ITEM-004)?
3. Ownership and theft of stored items: who may open whose storage, and what taking from it counts as.
4. Damage to stored items when their container is broken (PhysicsProp spill exists; what survives is not ruled).
5. Capacity: how many items a storage part holds, and what the hand and the inventory can carry (by count, size or mass).
