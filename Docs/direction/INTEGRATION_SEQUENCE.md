# Integration sequence (keeper, 2026-12-24)

His rule: integrate and test together before any more isolated features; a playable build every 24-48 h; PT-1b next.
Columns everywhere: Written | Compiled | Studio-tested | Integrated | Playable | Approved by him.

## Merge check (git merge-tree, 2026-12-24 ~16:30 UTC, against the main branch HEAD 034b043f+)
- C streetlights, D, E1, E2, F, G, H: each merges cleanly with HEAD and with each other.
- B (C3k, C3l): conflicts in KesarPeopleContact.cs, WorldSettings.json, POPULATION_C3.md only because C3j was applied twice
  (9d16fb23 on B, 2f30925d on main, identical content). HEAD's three files equal C3j exactly, so the resolution is B's versions.
- Streetlight check KL-02 needs lane F's KesarParking.json: merge F before or with C.

## Step 0: PT-1a (lane A) -> his driving review. Nothing below starts before it.

## Step 1: one combined Studio validation (one job, ~60-80 min estimated)
A temporary branch `integrate/round1` = HEAD + B + F + C streetlights + D + E1 + E2 + G + H (merged in that order). Job steps:
CompileCheck; existing regression set (VerifyKesarCars, Walkers, Contact, Arrival); then each lane's own check:
FP1.4/C3k-l population (B), KL-01..06 (C), KM-01..24 (D), KO-00..44 (E1), VerifyKesarMoney (E2), KT-01..18 (F), lane G's VerifyKesarCombat,
KH extract then KH-01..11 (H). Each lane reported separately: passed, failed, not tested, blockers. Fixes go back to the lane branch.
Nothing is wired into the player yet, so this round proves the lanes compile together and their checks pass, not play.

## Step 2: Playable build "Kesar city 1" (target: 1 day after step 1 passes)
Wiring patches by lane A (owner of KesarPlayer/KesarWorld): minimap + city map (D), parking and traffic counts at their approved
setting (F), streetlights layer with its runtime switch OFF until his visual approval (C), grab/carry/throw switch ON for loose objects
(E1; shops keep Kirana v3). He can then drive, park, walk to a destination with the map, see traffic and pick up and throw objects.

## Step 3: PT-1b (next major gameplay): combat, civilian reactions, health, basic police
Lane G hit events + citizen Health (B's "no Health" checks updated together), NPC-009 reactions to E1 impacts, police from the existing
PoliceDirector/WantedLevel adapted. Playable build "PT-1b". Estimated 2-3 days of work and 2 Studio rounds after step 2.

## Step 4: Shops in the city (ECON-009)
Kirana v3 per shop placement (EXISTING_SYSTEMS.md), checkout modes, Kesar Mithai House props (one supervised Blender window, his
review), parcel at the staffed counter (LIFE-008 r3). Needs his approval of SAVE_FORMAT_PROPOSAL.md for persistence across quits.

## Step 5: Indoor life (lane H) wired, then economy M5 (E2) after the save proposal is approved.
