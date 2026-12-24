# Existing systems: what is reused, adapted, replaced or obsolete (keeper, 2026-12-24)

Ishaan's rule (2026-12-24): before any new gameplay system, inspect what exists and classify it. Nothing working is removed because
something newer is planned; "obsolete" is only a proposal and needs his approval. The newer lanes (D, E1, E2, F, G, H) were written
as **new files beside the old ones**; none of them deletes or edits an old system.

Classes: **Direct** reused as is. **Adapt** reused with changes. **Replace** a newer one takes its role in Kesar (the old one keeps
working where it is used). **Obsolete?** proposed for removal, pending his approval (none proposed today).

## Shopping (the approved Kirana v3 is the reference; ECON-009: self, staffed or both)

| Existing | Class | How it is used in the permanent city |
|---|---|---|
| `ShopLedger` (stock, inventory, lines, tax, receipts, offences, doors, storage units, households) | **Adapt** | The one shop record for every Kesar shop. Both checkout modes call it; it moves from the prototype scene into the city per shop placement id. Its money calls move to E2's `KesarMoney` at M5 (demo: `KesarCredits`). |
| `KiranaProtoGame` (prompts, Use, PutBack, visits, enter/exit) | **Adapt** | Its shop rules become a per-shop component in the city; the staffed mode adds a "hand the basket to the shopkeeper" path calling the same ledger lines. |
| `KiranaProtoUI` (basket, till, confirmation, receipt, help, status) | **Direct** | The approved shopping GUI, used by both modes; the staffed mode opens the same till screen from the counter. |
| `ReachInteractor`, `ShopTarget` | **Direct** | Reach and usable targets (still, facing, clear path, customer side). E1's hand uses the same never-through-anything rule. |
| `KiranaProtoSigns` (kiosk screen, price tickets) | **Direct** | Signs and tickets read the ledger. |
| `KiranaProtoController`, `KiranaProtoDemo`, `KiranaProtoTests` | **Direct (tests)** | Kept as the regression check of v3's rules; the city's shops must keep them passing. |
| `StoreCatalog`, `StorePanel`, `StoreItemCard`, `Wallet`, `Loadout` | **Direct, main game only** | The arena game's store and coins; never touched by Kesar (his coins are never reset). |

## Inventory, storage and objects

| Existing | Class | Note |
|---|---|---|
| `ShopLedger.StorageUnit` / `Household` | **Adapt** | E1's `KesarStorage` records mirror these fields (id, home, owner, door, slots, accepts). At integration they become one: E1 reads and writes the ledger's units rather than keeping a second list. (Integration blocker, step 4 below.) |
| `InspectionDoor` (everything that opens, locked state, saved per placement and part) | **Direct** | The doors E1 checks before a grab; the shop's sliding glass leaves use it. |
| `PhysicsProp`, `PropWorld`, `LooseProp`, `PropSpec` (approved physics prototype) | **Direct** | E1's `KesarObjectBody` sits beside a PhysicsProp and keeps its damage; asleep = kinematic as before. |
| `PropInteractor` (prototype G/F) | **Replace in Kesar** by `KesarGrab` (same keys, adds identity, refusals, host authority); kept where the prototype scenes use it. |
| `SaveV2.Item`, `Container`, `Region.ground`, `DroppedItems` | **Adapt** | The save's existing item sections are the home of E1's registry snapshot; see SAVE_FORMAT_PROPOSAL.md. |
| `KesarJobs` parcel | **Adapt** | The logical parcel becomes an E1 object instance at the staffed counter (LIFE-008 r3), keeping pay-once and recovery. |

## Vehicles

| Existing | Class | Note |
|---|---|---|
| `DrivableCar`, `CarGlass`, `CarDents`, `CarWreck`, `CarAudio`, `CarLook`, `VehicleDriver`, `VehicleStrike` | **Direct** | PT-1a's car. |
| `KesarCarBrain`, `KesarVehicles` (lane A) | **Direct** | The AI driver lane F reuses for traffic (interface option 1). |
| `TrafficCar`, `TrafficDirector` (desert) | **Direct, desert only**; **Replace in Kesar** by lane F's `KesarTraffic*` on Kesar's lanes and junctions. |

## Weapons, combat, bodies and animation

| Existing | Class | Note |
|---|---|---|
| `Weapon`, `WeaponData`, `WeaponSway`, `GunPickup`, `GroundGun`, `BombThrower`/`BombProjectile`, `MeleeStrike`, `MeleeGrapple` | **Direct** | The approved combat (COMBAT_AND_BODY.md). |
| `Health`, `Hitbox`, `EnemyWounds`, `EnemyNeckWound`, `EnemyGore`, `RagdollController`, `BodyDamageProfile` | **Adapt** | Lane G's `KesarHit`/`KesarHitTarget`/`KesarDefeat` adapt these for citizens (NPC-009) without changing the enemy versions. Known conflict: B's FP1.4 checks assert citizens have no `Health`; lane G changes that only at PT-1b with B's checks updated. |
| `PlayerBody`, `PlayerBodyRig`, `EnemyLimbAnimator`, `EnemyFootIK`, `EnemyRootMotion` | **Direct** | Captured and authored animation stays; indoor life (lane H) uses existing clips only. |
| `EnemyAI`, `EnemyBrain`, `EnemySquad`, `EnemyMotor`, `EnemyArchetype` | **Direct, arenas**; reused for hostile NPCs at PT-1b. |

## People and police

| Existing | Class | Note |
|---|---|---|
| `KesarPeople`, `KesarPeopleContact`, `KesarCitizen`, `KesarWalkGraph` (lane B) | **Direct** | Kesar's pedestrians; lane H's indoor residents are drawn from the same population (one presence per resident: never indoors and outdoors at once). |
| `Civilian`, `CivilianDirector`, `CivilianLife`, `CivilianCasualties` (desert) | **Direct, desert only**. Their reactions are read for PT-1b civilian reactions. |
| `PoliceDirector`, `WantedLevel` (desert, 2026-11) | **Adapt** for PT-1b basic police in Kesar (the approved POLICE rules), with the Mira patrol car and the officer fold component. |

## GUI, map and audio

| Existing | Class | Note |
|---|---|---|
| `UIKit`, `UITheme`, `KesarUI` and the UI widgets | **Direct** | Built in code, flat, one amber accent (UI.md). Lane D's map uses KesarUI. |
| `Minimap`, `MinimapMarker` (desert) | **Direct, desert only**; **Replace in Kesar** by lane D's `KesarMinimap`/`KesarCityMap` (they read the old ones, never edit them). |
| `HUDController`, `HudView`, `HudLayout`, `HudEditor` | **Direct** | The map's canvas order sits beside the HUD; layout stays configurable. |
| `KesarAudio`, `WorldSounds`, `OneShotAudio`, `VoiceBank`, `UISounds` | **Direct** | No new audio system is planned. |

## Obsolete (proposed for removal)
None. Every old system above either still runs where it is used (arenas, desert, prototypes, tests) or is adapted.
