# Lane B (population) progress

Worktree agent-a32f623ff457d5091. Lane B was lane C (workstream C) until 2026-12-24; files unchanged (Docs/direction/PARALLEL_LANES.md).
History and causes per stage: POPULATION_C1.md, POPULATION_C2.md, POPULATION_C3.md.

## Done (in the shared branch)
- C1-C3j: density by place (NPC-013 approved), count configurations 16/32/48/64 (experimental; 8/16/24 default), NPC-011 (approved)
  pedestrians and cars, placing hook, repeated horns, group and narrow-lane claims, junction stops off the carriageway.
  Last Studio round with C3i: VerifyKesarCars 25/0, Walkers 40/1 (KP-08L, fixed by C3j), Arrival 28/0, Contact 32/1 (KC-15 known).
  C3j is in lane A's round 20261224-135525 (PT-1a candidate).

## Branch lane/b-population-next (not for PT-1a; merged only after his PT-1a review)
- C3k walker improvements (a)-(d), KV-24a/b: **ready for Studio**.
  Steps: VerifyKesarCars (expect KV-00..24b PASS + KV-ERR), VerifyKesarContact (32/1, KC-15 only), VerifyKesarWalkers (40/0),
  VerifyKesarArrival (28/0); then the bazaar drives (time behind walkers).
  PASS lines: (none yet)
- C3l experimental people profiles (busier-32, crowd-48, festival-64, alert, relaxed, districts), crowd spacing as data, KV-25:
  **ready for Studio**. Configurations only: people.profile stays approved (8/16/24); one run by -kesarPeopleProfile NAME.
  Steps: VerifyKesarCars (KV-25 with KV-00..24b), VerifyKesarWalkers (40/0), VerifyKesarContact (32/1, KC-15). The rendered benchmark
  per profile only when Ishaan schedules it (MeasureKesarPeopleCounts -kesarPeopleProfile NAME).
  PASS lines: (none yet)
