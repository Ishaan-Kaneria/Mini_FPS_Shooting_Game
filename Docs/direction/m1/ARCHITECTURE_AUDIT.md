# Kesar architecture audit before PT-1b (2026-12-26)

This audit covers the Kesar runtime code, the legacy arena systems it touches, every lane branch and `Tools/LocalPlay`. It is
read-only: no code has been changed for it. Method: who references whom (grep over `Assets/Scripts/Runtime`, 346 files), every
lane branch diffed against `claude/gifted-lamport-ho6dv7`, and `Tools/LocalPlay` read.

The principles are his 1-10 from the brief. MASTER_ROADMAP stays the only tracker. No new milestone numbers.

## What was found

**Branches.**
- None of the nine lane branches (B, C, D, E1, E2, F, G, H, I) is merged into this branch. Each is 57-64 commits behind it.
- They add mostly new files:
  - G combat: 8 files, 1,136 lines.
  - E1 objects: 1,955 lines.
  - E2 money: 1,575 lines.
  - F traffic: 754 lines.
  - D map: 1,800 lines.
  - H anchors: 378 lines.
  - C atmosphere: 381 lines, which changes 4 existing files.
  - B population: 244 lines, which changes KesarPeople and KesarPeopleContact.
- `backup/codex-localplay-20261225` holds Codex's prototypes.

**Health, injury and damage.**
- The desert has one health owner, `Health`, with `Hitbox` and the wounds. Many sources reach it: Weapon, MeleeStrike, Explosion,
  VehicleStrike and CivilianCasualties.
- Lane G already built the Kesar layer on top of it:
  - one hit event for every source (`KesarHit`, NPC-009), with every number in `KesarCombat.json`;
  - reactions (flinch, stagger, fall, get up);
  - fear (FEAR-003) and defeat/respawn;
  - adapters for melee, vehicle, thrown object and fall.
- It is not on this branch, so Kesar has no damage to people at all today.
- Kesar citizens (`KesarCitizen`) carry no `Health`.
- `VehicleDamage` (the car's own damage) skips people. The desert's `VehicleStrike` is still attached by `DrivableCar` and damages
  any `Health` it meets.
- Once lane G is merged, a car hitting a person would have two damage paths: VehicleStrike, and lane G's vehicle adapter. That is
  the duplicate-damage risk in the brief.

**Identity.**
- No stable entity ids exist:
  - **People:** a passer-by is a seed and a body that are recycled (NPC-006: never saved, by rule). The checks found people by
    name until today (now by object).
  - **Cars:** the starter's id is its GameObject name ("VEH-STARTER-TEMP") and `VehicleDesign.IdOf` parses it.
  - **Slots:** buildings have permanent slot ids (`SLT-...`).
  - **Network:** `NetIds` serves co-op only.

**Saves.**
- Three owners:
  - the main game: `SaveMigration`, PlayerPrefs;
  - the desert world: `WorldSave`;
  - Kesar: `KesarSave`, writing `SaveV2` sections, each with its own version.
- They don't overlap in data. `KesarSave` is the only Kesar owner, which is correct.
- The car is not saved (ITEM-006). Injury isn't either.

**Production and test code.**
- `KesarPeople` and `KesarSave` (production) reference `KesarSaveStage`, the test stage of about 3,000 lines that is compiled
  into the player.
- It runs only when asked (`KesarSaveStage.Asked`). Still, a production class names a test class: a dependency pointing the
  wrong way.

**Legacy arena code inside Kesar.**
- Only the car crosses the line:
  - `DrivableCar` uses `TrafficCar`/`TrafficDirector` (to wake desert traffic), `Civilian`, `VehicleStrike`, `Weapon` and
    `Health` (the player's);
  - `VehicleDamage` names the `Civilian` layer.
- The rest of Kesar uses `PlayerMotor` and `GameInput`, shared on purpose.
- `Wallet` appears in Kesar only in a comment and a dashboard label, not as code.

**Input and interaction.**
- One resolver, `KesarInteract`, and the car hands E to it (`DrivableCar.ExternalInteract`). Not a duplicate.
- Direct key reads outside `GameInput`: KesarDashboard 1, KiranaProtoController 2, KiranaProtoUI 1, PatelShopWalk 1 (and the
  test stage 3).

**Duplicates.**
- **Traffic:** four implementations.
  - the desert's `TrafficDirector`/`TrafficCar`;
  - Kesar's `KesarVehicles` + `KesarCarBrain`;
  - lane F's route/junction data (not merged);
  - LocalPlay's background drivers.
- **Car finder:** `KesarCarLocator` (F5/F6) and LocalPlay's F6.
- **Basketball** and the zombie survival **Last Signal**: LocalPlay only, compiled into its own preview, not into the game.
- **Dashboard:** `KesarDashboard` needs `KiranaProtoGame` (its `game` field and `KiranaProtoGame.Country`).

## Necessary before PT-1b (proposed; nothing started)

1. **Merge lane G into this branch and make its router the one way a body is hurt in Kesar.**
   - Kesar citizens and the player get `Health` through it.
   - Kesar cars stop attaching the desert `VehicleStrike`, whose arena behaviour stays as it is.
   - The car-to-person blow goes only through lane G's vehicle adapter.
   - Lane G's own check runs on this branch, then KS-IMPACT and the deadlock cases again (people struck must still be 0).
2. **One blow, one hurt.** At the router, a blow carries its source's entity id and a blow number. A body takes each
   (source, blow) once, within a short window. This covers gun, melee, car, thrown object and blast, so no two systems can
   both hurt a body for the same event. A check fires each source twice at one body.
3. **Stable entity ids, independent of GameObjects, names and pooled bodies.**
   - A small id (kind + number, given out by the host, saved where the thing is saved) on the player, every drivable car
     (ITEM-006) and any person who must be remembered.
   - People stay unsaved until he decides NPC-006 (already in REQUESTS).
   - `VehicleDesign.IdOf` stops parsing names.
4. **Test hooks out of production classes.** KesarPeople and KesarSave call a small hooks point that the test stage fills,
   never `KesarSaveStage` by name. Behaviour unchanged, and the existing checks prove it.
5. **Vehicle persistence (ITEM-006 rev 4), already next in the PT-1a plan.** The car's id, position and compact damage record
   go in a new `KesarSave` section with its own version (`SaveMigration.Version` untouched). **The Save v2 proposal comes to
   him first.**

These five are what PT-1b's injuries stand on: who was hurt, by what, once, and remembered. Each is a separate, reversible
commit with its checks.

## Scheduled with their own feature (recorded, not now)

- **Traffic, one implementation:** when lane F's traffic is taken up. Kesar's brain stays the driver, lane F's data the roads.
  The desert's stays for the arenas, and LocalPlay's background drivers are retired once their features are covered.
- **NPC spawning, recycling and memory (NPC-007):** with lane B's population merge.
- **Car finder:** keep `KesarCarLocator` and drop LocalPlay's F6 when LocalPlay's prototypes are brought in.
- **Basketball and Last Signal:** kept as prototypes (his 2026-12-25 decision). Integrated when a minigame is scheduled.
- **Dashboard independence from `KiranaProtoGame`:** with the shops/economy work (lane E2). The country and shop data move to
  their owner.
- **The remaining direct key reads:** with the next UI pass, as context-specific `GameInput` actions.
- **Test code out of the player build** (a define, or a separate assembly for the stage): after PT-1b. It needs a Unity
  build, not a preview.
- **Lanes C, D, E1, E2, H, I:** merged when their features come up, each with its own checks.

## Not proposed

- No rewrite, no new framework, no new global manager. Lane G's router is the one shared point, and it already exists.
- Nothing deleted until its useful features are covered and the replacement is checked (principle 9).
