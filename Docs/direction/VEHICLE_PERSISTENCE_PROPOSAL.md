# The starter car keeps its parked place (ITEM-006)

Status: APPROVED by Ishaan 2026-12-24, to be built only AFTER his PT-1a driving review. Not built. PT-1a ships with the temporary version (below). Written from lane A's proposal.

## PT-1a (temporary, built in ed8a27f2)
- One starter car, named "Starter car (ITEM-005, temporary id VEH-STARTER-TEMP)", placed at every start at the home bay
  (Vav Road south kerb, centre about x -4300.9, z 1466.1, facing west for left-hand traffic, 3 m short of zebra X05,
  clear of the lane mouth and the SLT-001154 doors). Where you leave it is NOT saved yet.

## The format decision (yours)
- Save v2 gets a new list `World.vehicles`. Each entry: permanent id (`VEH-000001` style, never reused), design
  ("saloon"), owner (character id), district, true x/y/z, heading, parked yes/no, time saved.
- Additive: old saves load unchanged with an empty list (and get the car at the home bay). No migration step and no
  save-version raise, so his wallet and progress are untouched.
- Saved in the same atomic write as the player's place, only for a parked car. Saving while seated keeps the last
  parked spot.

## Loading
- The car goes back to its saved spot if that is valid: on ground, not inside anything, not on a pedestrian-only street,
  and on a loadable tile. Otherwise it goes to the home bay with one plain line: "Your car was moved home: its spot
  was blocked". A valid spot is never changed.

## Tests (isolated data first)
- KS-PARK: park, quit, reload, same spot to 5 cm and 1 degree; one copy after reload, streaming and an origin shift; an
  invalid spot gives the home bay plus the message; an old save gives the home bay.

## Cost
- About one Studio round after PT-1a.

## His approval, 2026-12-24 (adds to the above)
- Keep the vehicle instance id (VEH-000001, never reused, even after retirement) separate from the model id.
- Persist: instance id, model id, owner, last valid parked position (true coords), heading, recovery parking spot.
- Compatibility with FP1.5 and M0 saves without the list; a verified backup before any migration.
- Background traffic is never in the list. Host authority for multiplayer.
- Extension points only (not built): fuel, damage, customisation, theft, purchase/sale, storage, police records.
- Tests: 1 park outside a shop, quit, continue; 2 across a tile boundary; 3 save after an origin shift; 4 reload
  repeatedly with no duplicate; 5 recover from an interrupted save; 6 load an older save; 7 recover from an invalid
  spot; 8 quit while driving and restore safely.
- Document the migration and recovery behaviour when built.
