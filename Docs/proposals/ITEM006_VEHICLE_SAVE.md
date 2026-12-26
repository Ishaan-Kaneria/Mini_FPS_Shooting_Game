# ITEM-006 rev 4: the vehicle list in Save v2 (proposal, 2026-12-26)

**Status:** APPROVED by Ishaan 2026-12-27 (the vehicles section, permanent ids, damage persistence, manifest 1 -> 2, damage only ever
added to until a repair system exists), with his safeguards in section 7. Earlier: for Ishaan's approval. No save code had been changed. When it is approved, `KesarSave` stays the only Kesar save owner,
and `SaveMigration.Version` is untouched.

The rule (ITEM-006 rev 4):
- The player's own vehicles are kept in a persistent list.
- Each has a permanent id (never reused), a separate model id, an owner, the last valid parked position in true world
  coordinates, its heading and a recovery spot.
- A valid place is never moved silently.
- Save, load, streaming and origin shifts never duplicate or lose a vehicle, and quitting while driving restores it safely.
- Old saves load unchanged, with a verified backup before any migration.
- Background traffic is never in the list.

## 1. Where it goes

- A new Save v2 section, **`vehicles`** (one file, `vehicles.json`, like `jobs`), written by `KesarSave` from the session's
  `KesarVehicle` records.
- It is written only when the world has at least one persistent vehicle.
- Only the authority writes it (IDENTITY-004), as with every section.

## 2. Schema (section version 1)

```json
{
  "nextNumber": 2,
  "vehicles": [
    {
      "id": "VEH-000001",
      "model": "Saloon",
      "owner": "PLY-000001",
      "state": "parked",
      "x": -4300.85, "y": 142.15, "z": 1466.10,
      "yaw": 270.0,
      "recovery": { "x": -4300.85, "y": 142.15, "z": 1466.10, "yaw": 270.0, "slot": "starter bay" },
      "condition": {
        "version": 1,
        "parts": [ { "key": "BumperFront", "value": 0.73 }, { "key": "HeadlightR", "value": 1.0 } ],
        "blows": [ { "lx": 0.0, "ly": 0.54, "lz": 2.29, "nx": 0.0, "ny": 0.0, "nz": -1.0, "severity": 10.9, "spread": 2.0 } ],
        "glassGone": [ "Glass_Front" ]
      },
      "retired": false
    }
  ]
}
```

- **`nextNumber`:** where the next id comes from. Ids are never reused, even after a vehicle is retired. A retired vehicle stays
  in the list with `"retired": true`.
- **`id` / `model` / `owner`:** identity, model and ownership, each its own field, as in the session record (`KesarVehicle`). A
  model can change (an upgrade) without losing the id, the owner or the condition.
- **`state`:** `parked` is the only state built now. `driven` is never written: see section 4.
- **Position:** true world metres (doubles, never origin-shifted), the same convention as `Character.x/y/z`.
- **`recovery`:** where an invalid place is recovered to. For the starter car, its bay.
- **`condition`:** compact and versioned. It holds:
  - **`parts`:** damage 0-1, only the parts above 0, by name (not by index, so the part list can grow).
  - **`blows`:** at most 32, each in the car's own frame. On load they are replayed through the damage authority, without
    physics, to rebuild the same dents. When there are more than 32, the two closest are merged.
  - **`glassGone`:** the panes that are broken.

  No mesh data is saved. A typical damaged car is under 3 KB. Room is left for fuel, customisation, theft, purchase and sale,
  storage and police records (later fields; an older reader ignores fields it does not know).

## 3. Migration

1. **An old save with no `vehicles` section (FP1.5, M0, today's saves):**
   - It loads unchanged.
   - The starter car is created from the world's built car at its bay as VEH-000001, owned by the player, undamaged, and
     `nextNumber` becomes 2.
   - Before the first save that adds the section, the existing save is backed up with the Save v2 backup (`SaveV2.SetAside`'s
     copy, checked by fingerprint before anything is written, as `SaveV2Migration` does today).
2. **A newer build that has the section:** it reads and writes it normally.
3. **An older build opening a save that has the section** (for example the earlier play-test builds): today, an unknown section
   would be dropped on that build's next save, and the car would be lost.
   - **Proposed:** the first save that writes `vehicles` also raises the Save v2 **manifest** version from 1 to 2.
   - An older build then opens the save **read-only**, an existing Save v2 rule, and says so; it never deletes the car.
   - This is the Save v2 manifest version, not `SaveMigration.Version`, which stays untouched.
4. **A damaged or unreadable `vehicles` file:** kept as `.bad` (existing behaviour). The starter car then comes back undamaged at
   its bay and the player is told. Nothing else in the save is affected.

## 4. Behaviour the section must give (ITEM-006's tests)

- **Park outside a shop, quit and continue:** it is where it was, facing the same way, settled on its wheels (the KS-CARGROUND
  placement), with its dents, broken lamps and glass.
- **Across a tile boundary / after an origin shift:** the position is true world metres. It is placed once the road under its four
  wheels is loaded (the same rule as today's parked-car settling), so it never falls or floats.
- **Reload repeatedly:** never duplicated. The world's built starter car is the body the record is put on; a second body is never
  made for the same id.
- **Interrupted save:** the Save v2 manifest swap (existing) leaves the previous save or the new one, never a mix.
- **Invalid place** (inside a building, under the road, deep water, a tile that no longer exists): recovered to `recovery`, and the
  player is told.
- **Quit while driving:**
  - the record is written as parked where the car is, if that place is valid (the car stopped, the brakes on), else at
    `recovery`;
  - the player is placed beside the driver's door, as when leaving the car;
  - a car is never saved half in the air or moving.

## 5. Checks (new, before it is called done)

KS-VEHSAVE covers each of the eight ITEM-006 tests above, run in two processes (save, quit, continue), plus:
- an old save (made before the section existed) loads and gains the starter car exactly once;
- a damaged `vehicles` file is kept as `.bad`, and the car comes back at its bay;
- the save is under 4 KB for one heavily damaged car.

The existing save checks (KS-FOUND, KS-MAIN-GAME, the FP1.5 limits) must still pass.

## 6. Decisions for Ishaan

1. Approve the schema, the replayed-blows condition and the manifest 1 -> 2 guard for older builds (or keep manifest 1 and accept
   that an older build drops the car).
2. Repairs: the condition is only ever added to, until a repair rule exists (REQUESTS 2026-12-26, item 5).

## 7. His safeguards (2026-12-27, part of the approval)

1. **Identity:** ids never reused, after selling, destruction or retirement too; identity, model, ownership, condition and location kept
   apart; room for garages, theft, insurance, modifications and several owned vehicles.
2. **Damage:** dents, scratches, broken glass, lights and part damage kept where supported; room for tyre wear, dirt, fuel and
   mechanical damage; loading again never adds damage; the 32-blow compression tested for visible error; damage data versioned so a
   replacement model can take the compatible part of it.
3. **Reliability:** a verified backup before the migration; a damaged vehicles section is first taken from the save before; ownership
   and the other sections are never reset silently; an actual older build is run against a disposable copy of a new save and must not
   overwrite it; the manifest change must not touch saves that do not need it.
4. **Architecture:** the 13 debt items stay in MASTER_ROADMAP and each is resolved before its dependent feature is integrated.
5. **Validation:** the pending PT-1a checks and the architecture regressions on mains power; combat stays off in play until PT-1b is
   approved; a Linux build with vehicle persistence for his play-test, then stop before PT-1b.

## 8. Built (2026-12-27): one change from the approved schema, from his compression test

His safeguard 2 asked for the 32-blow limit to be tested for visible error. Measured on the production dent maths (Level 1 test
`VehicleSaveQuickTests`, limit set before measuring: no vertex more than 2 cm from a car that took every blow):
- the approved list of at most 32 blows, closest pair merged: 2.2 cm off after 40 blows, 8.2 cm after 64, 20 cm after 200;
- four merge shapes and longer lists (64, 128, 256 blows kept): still 3.6 to 24.7 cm off after 200-500 blows.

So `condition.blows` became **`condition.dents`** (first tried: a 10 cm lattice in the car's own frame, dented by every blow exactly as the body is,
saving only the points that moved (half-millimetre steps, deflated, base64). Measured: 0.05 cm off after 32, 40, 200 and 1000 blows;
5.9 to 13.7 thousand characters; five save-and-load rounds identical). **That 0.05 cm was my test's flaw**: its vertices sat on the lattice's own points. The first in-game KS-VEHSAVE run caught it (the Saloon's deepest dent 13.2 cm came back 12.1 cm), and with the test's vertices moved off the grid the lattice was 2.3 to 8 cm off. So the dents are saved on **the body's own points**: each moved vertex (by its number among the body's distinct vertex positions, with a signature of those positions) and its displacement in half millimetres, deflated. Measured on off-grid vertices: 0.04 cm (the half-millimetre step) after 32 to 1000 blows, 3.2 to 8.1 thousand characters, five rounds identical; another body takes none of it (VEH-09). A replacement model can migrate it later by rebuilding the old body's points from the old model and sampling them (the data carries the model and its version). Scratches are the paint's own scratch map, saved exactly
(`condition.paint`). Everything else is as approved. The field belongs to the car's frame, not a mesh, so a replacement model could
take it later; for now a different model keeps the parts and not the marks (dents, scratches, glass).
