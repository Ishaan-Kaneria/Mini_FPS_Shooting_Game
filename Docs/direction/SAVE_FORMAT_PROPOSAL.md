# Consolidated save-format proposal: objects, storage, shops and money (keeper, 2026-12-24)

**Proposal only.** Nothing here changes the production save until Ishaan approves it (2026-12-24: "Do not change the production save
format until I approve the consolidated proposal"). It joins lane E1's object registry, lane E2's money state, the Kirana v3 shop ledger
and the jobs parcel into one plan, so they are saved, migrated and repaired together. `SaveMigration.Version` is never touched; the
main game's coins (`Wallet`, PlayerPrefs) are never read or written.

## 1. What Save v2 already has (SaveV2.cs, 2026-12)
Manifest of sections, each its own JSON with a SHA-256; atomic write (a crash leaves the old save or the new one, never a mix); a
section that fails its hash is kept as `.bad` and loads empty; a newer section version than the code opens the world read-only.
Existing sections used below: `Meta` (seed, game day), `Character` (carried item ids), `Ledger` (accounts, transactions applied once
by id), `Jobs` (parcel, destination, paid ids), per-region `Region` (buildings, households, doors, containers with `Item`s, furniture,
ground items), `DroppedItems` (ITEM-004 expiry).

## 2. What is added (one version step per section, never a global one)

| Need | Where | Fields |
|---|---|---|
| Permanent object instance ids | `objects` (new section) | `counter` (next number), `retired` (ids never given again), world id; instance ids `I-<world>-<n>` |
| Ownership | `Item.owner` (exists) + `objects.instances[].owner` | character, household or shop placement id |
| Position and rotation | `Region.ground` items gain `rx, ry, rz, rw` (rotation) beside `lx, ly, lz` (true metres) | ground items keep their region by true position, so origin shifts change nothing |
| Storage and container relations | `Region.containers` (exists, per placement + part) gain `slot` per item; shop storage units from the Kirana ledger map to the same containers | one location per instance: ground, a container slot, or a hand (`Character.carried`) |
| Purchased and moved objects | `objects.instances[].origin` (where it was taken from, for R) and `moves` (count); a purchase is a ledger transaction whose id names the instance ids granted | goods granted once with the payment |
| Shops | `shops/<placement id>` (new, one section per shop): stock per column, unpaid lines, receipts, offences | the Kirana v3 ledger, per placement (WORLD-007) |
| Several currencies | `ledger` v2: `KesarMoneyState` (holders, balances per currency, regions' currencies, rates and their interval, history) | integers only (minor units) |
| Regional currency | `ledger.regions[]` currency per region (data from KesarCurrencies.json; only Kesar's active) | |
| Exchange rates and fluctuation | `ledger.rates` (seeded from `Meta.seed`, stepped on `Meta.gameDay`: reproducible, nothing moves while closed) | |
| Transaction history | `ledger.transactions` (exists) | kept; bounded history for rates |

## 3. Protection against duplicates
- Every money movement and every grant is a transaction with a stable id (basket id, job id, request id); `Ledger.Apply` already
  refuses a repeated id. A purchase's transaction lists the instance ids it grants, so a reload after a crash between "charge" and
  "grant" finds the transaction and finishes the grant once, or finds neither and does both.
- One location per instance, checked at load: an instance found in two places keeps the one named by the latest move and the other copy
  is removed with a report line; an instance in no place is put back at its last recorded rest pose (never silently dropped).
- **Repair group:** `objects`, `ledger`, `jobs` and every `shops/*` carry the same `seq` (the save's write number). If one of them is
  `.bad` or out of step, all of them are restored together from the previous save's copies; they are never mixed from two saves.

## 4. Migration, backup and recovery (M5)
1. **Backup first:** copy every Kesar world folder to `Build/backups/kesar-save-<date>/`, verify byte for byte (SHA-256 list), and
   stop if the copy differs. Rollback = restore that folder.
2. **Demo credits to zero** (ECON-004 r3, ECON-008, his decision): in one save write guarded by a marker transaction
   `migrate:econ004-retired:v1` (a second run does nothing), every holder opens with zero in every currency; every paid id of the old
   `jobs.money` ledger is imported, so a job already paid is never paid again. The old ledger stays read-only as history.
3. **Objects:** existing `Item`s get instance ids from the new counter in a fixed order (region, container, slot), so the result is
   the same on every machine.
4. Section versions: `ledger` 1 -> 2, `objects` and `shops/*` new at 1. An older build opens such a world read-only instead of writing
   it without the new fields.
5. Tested on isolated copies first: kill during the write at every step, damaged sections, a repeated purchase id, a reload between
   charge and grant, two copies of one instance; his real saves only after those pass and after the backup.

## 5. What it needs from him
- Approval of this proposal (then lane A, the save owner, writes it with E1 and E2's patches).
- Nothing else changes until then: E1's registry and E2's money stay in memory only.
