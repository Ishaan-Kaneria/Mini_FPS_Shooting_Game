# Save v2: proposal (2026-12-13, G2) — APPROVED 2026-12-13, BUILT AS ITS OWN STAGE BEFORE G3b

Status: **approved by Ishaan 2026-12-13** ("G3a APPROVED": update to the approved rules, then implement before G3b;
copy-not-convert, v1 intact, `SaveMigration.Version` never raised, tests on isolated data, one-command rollback).
Questions 3-5 of section 8 are answered by the approved rules NPC-006, ITEM-004 and IDENTITY-004 (rules keeper,
1fdc41ce). Built: `Assets/Scripts/Runtime/SaveV2.cs`, `SaveV2Migration.cs`; checks `FPSKitBatch.VerifySaveV2`;
rollback `Tools/save-v2-rollback.sh` (section 9). `WorldSave.Version` (1) and `SaveMigration.Version` are unchanged. It refines
`Docs/WORLD_ARCHITECTURE.md` "Save v2" and "Designs, placements and slots" (WORLD-001..007), and `MULTIPLAYER.md`.

## 1. What exists today (measured from the code, 2026-12-13)

| Store | Where | What | Notes |
|---|---|---|---|
| PlayerPrefs | `Wallet`, `Loadout`, `LevelProgress`, `PlayerProfile`, `Campaign`, `Achievements`, `PlayerStats`, `GameSettings`, `KeyBindings`, `HudLayout`, `StoreAlerts` | coins, gear, stars, name, settings | `SaveMigration.Apply` runs `PlayerPrefs.DeleteAll` when its version rises: **never raised** |
| `world.json` v1 | `WorldSave` (persistentDataPath) | district, position, deaths, play time, flags, per-district control/kills | atomic write, bad file kept as `.bad` |
| prototype files | `PropWorld` (PhysicsProto), `KiranaProtoGame` (KiranaProto), `NetIds` | physics prop state, kirana basket/shelves, net ids | prototypes; their record shapes are the evidence for section 3 |

## 2. Principles

1. **State lives on placements by stable id** (WORLD-005): a key is `EntityId` (the M4/G1 frozen slot id, e.g.
   `SLT-000250`) + a part id; never a position, a scene path or a generated object name. Locations move when a district
   is re-planned; ids do not.
2. **The save holds only what play changed** (deltas). Generated content (terrain, buildings, starting contents from the
   design and its overrides) is never copied into the save. An absent record means "as generated".
3. **One authority writes** (`NetSession.IsAuthority`): the host in co-op, the solo host offline. Clients never write the
   world save; they keep only their own character file (section 6).
4. **Sections, each versioned, each with its own migration chain.** A corrupt section is kept as `.bad` and the rest loads.
5. **Never destroy the old save.** v1 stays read-only until v2 is verified; rollback = delete the v2 folder.

## 3. Layout (one folder per world)

```
worlds/<WorldId>/
  manifest.json        version, WorldId, section list + sha256 + section versions, written last (the commit point)
  meta.json            world clock, seed, M4 baseline tag (m4-approved / 7cc1c6cf), generator versions
  roster.json          PlayerId -> CharacterId (co-op); the solo player is PlayerId "local"
  characters/<id>.json position (true world metres + district), needs, skills, Humanity, relationships, inventory ref
  ledger.json          accounts + append-only transactions keyed by transaction id (ECONOMY.md); Wallet copied in once
  buildings/<region>.json   per 1,024 m region (R_xx_yy), only regions that changed: see section 4
  npcs/<region>.json        persistent NPCs whose home is in the region: section 5
  story.json           flags (from world.json v1), quests, district control/kills (from world.json v1)
```

Per-region files keep a save small and its writes local, and match the generation store's regions (G1), so a region
that is re-planned can be checked against exactly one save file.

## 4. Buildings, households, items (per region file)

| Record | Key | Fields | Rule |
|---|---|---|---|
| Building | slot EntityId | `owner` (CharacterId / household id / "civic"), `rent`, `locked`, `damage`, `designVersionSeen` | absent = generated default |
| Household | household id (`HH-` + slot id) | members (CharacterIds), `homeSlot`, `money` account id, `standing` | TownHouseholds today is generated; the save holds only changes |
| Door | slot id + part id (`door.front`) | `open`, `locked`, `broken`, `keyHolders` | part ids come from the design's contract (stateful parts) |
| Container | slot id + part id (`fridge.1`, `almirah.2`) | `items[]` (item id, count, condition, owner), `locked` | every fridge/almirah is real per-copy storage (2026-12-11 rule) |
| Furniture/appliance | slot id + part id | `moved` (local transform within the placement), `broken`, `powered`, `removed` | positions are local to the placement, so a district re-plan keeps them |
| Item in the world | item instance id (`IT-` + monotonic) | item id, count, where (container key / character / ground with region-local position), owner, drop day | ground items in a region file; **ITEM-004 (approved):** valuables (weapons, money, phones, anything marked valuable) stay forever; other dropped items are removed after `dropped_item_days` (3) game days (TIME-001: 120 real minutes per game day); food keeps spoiling (ITEM-002); items in storage are not dropped items. Owner: `DroppedItems` |

**Occupied-slot protection.** A slot with any saved state (owner, contents, household, moved furniture) is *occupied*.
The generator already refuses to drop an occupied id (G1: `WorldGen` refuses a publish that removes an id in the frozen
set). v2 adds: the save's occupied set is passed to the generator as a second frozen set, so a re-plan or a design swap
that would remove or shrink an occupied slot fails before publishing. A design version that drops a stateful part moves
its items to the owner's spare storage (WORLD-007); never deletes.

## 5. NPC persistence

- **NPC-006 (approved):** an NPC is persistent when it owns property, is employed, takes part in a mission, or has had a
  meaningful interaction with a player: a crime by or against it, an injury, or a relationship. **Everyday buying and
  selling is not meaningful.** A persistent NPC never becomes ambient again. Persistent NPCs get a record in
  `npcs/<home region>.json`: CharacterId, home slot, job slot, needs, relationships, inventory, alive/dead, last known
  position (region + local), schedule state, and the reasons it persists. **Ambient** NPCs are regenerated from the seed
  and never saved. Owner: `NpcPersistence` (SaveV2.cs).
- Promotion is deterministic (the id derives from the NPC's seed); nothing demotes.
- Death is recorded (the body may despawn; the record stays: Humanity, revenge, inheritance of property to the household).

## 6. Multiplayer authority

- The host owns `worlds/<WorldId>/` and is the only writer. Clients send intents; the host validates and applies them
  (`IsAuthority`), then saves at safe points (autosave, leaving, death).
- **IDENTITY-004 (approved):** a character may join another host's world with its appearance, skills and relationships,
  **never its items or money**; the host's world save stays the only authority in that world (`PortableCharacter`;
  `SaveV2.Write` refuses a non-authority).
- Ledger transactions carry ids, so a replayed message cannot pay twice. Containers carry a version counter; a stale
  take is refused.
- Save at a safe point is atomic per world: all changed sections written as `.new`, then the manifest swapped.

## 7. Migration and backward compatibility

1. **v1 -> v2 is a copy, not a conversion in place.** On first world load with v2 code: read `world.json` v1 and the
   PlayerPrefs stores, write `worlds/<new WorldId>/`, verify it (load it back, compare), then write a marker
   `migrated-from-v1` with the source hashes. `world.json` and PlayerPrefs are left untouched.
2. **`SaveMigration.Version` is not raised** (it would erase PlayerPrefs). `WorldSave.Version` stays 1 for the v1 file;
   v2 has its own manifest version.
3. Coins: `Wallet` stays the reader for the menu until the ledger is verified; then `Wallet` becomes a view of the ledger
   account (one owner, as now). Until then, the ledger only mirrors.
4. **Rollback:** delete `worlds/`; v1 is intact. A v2 build reading a newer manifest version refuses to write (read-only
   mode) instead of downgrading.
5. Tests on isolated data only (a temp persistentDataPath and PlayerPrefs prefix): interrupted write at every section,
   migration run twice (applies once), rollback, corrupt section (`.bad`, rest loads), re-plan of a district with an
   occupied slot (refused), design version dropping a container part (items moved), co-op replayed intent (refused).

## 8. Decisions (answered 2026-12-13)

1. Folder layout and per-region files: approved.
2. Copy, never convert; PlayerPrefs stays the menu's reader until the ledger is verified: approved.
3. Persistent NPCs: NPC-006.
4. Ground items: ITEM-004 (`dropped_item_days` = 3).
5. Portable characters: IDENTITY-004 (appearance, skills, relationships; never items or money).

## 9. As built (2026-12-13)

- **Commit point.** Each save writes changed sections as new generation files (`story.000042.json`), then writes the
  manifest aside and swaps it in one rename, then deletes files no manifest names. A crash at any step leaves the old
  save or the new one (tested at every file step). Before writing, the world is settled to exactly what JSON can hold
  (float positions widened to double, fractional game days), so memory, disk and the read-back are identical.
- **Verified 2026-12-13** on the Studio, job 20261213-155601-check: CompileCheck; `VerifySaveV2` 17/17 on isolated data
  (`Temp/SaveV2Test`); `VerifyWorldFlow` with the live mirror in an isolated folder (it found the number issue above).
- **Live use.** At every v1 safe point (autosave, leaving, death, return to start) the authority migrates once, mirrors
  v1 (story, position, district) and the Wallet (ledger mirror transactions) into v2, prunes expired dropped items
  (ITEM-004), writes and reads back. **v1 stays the game's reader and is written exactly as before**: switching the reader
  to v2 is a later step for his approval, after v2 has been verified in play.
- **Occupied slots.** `SaveV2.OccupiedSlots` + `WorldGenMap.WithOccupied` make a re-plan that drops an occupied slot fail
  validation. Shrinking a footprint is checked with buildings in G3b.
- **Rollback.** `Tools/save-v2-rollback.sh` moves `worlds/` aside (kept) and writes `savev2.off`; `--on` re-enables
  (the next safe point migrates afresh); `--status`. v1 is never touched.
