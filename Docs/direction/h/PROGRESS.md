# Lane H: indoor citizens and household foundations — progress

Branch `lane/h-indoor`. Finished inline by the keeper session after the helper stopped at the usage limit (2026-12-24). New files only; approved
Blender sources untouched; no household simulation and no language model.

## State (written / compiled / Studio-tested / playable / approved)
- Written and compiled locally (runtime and editor, 0 errors): everything below. Studio-tested: no. Playable: no (nothing is wired into Kesar).
  Approved by Ishaan: no. The recipients wait for the LIFE-008 r3 decision below.

## What exists
- `Docs/direction/h/anchor_seeds.py` -> `Resources/KesarAnchors.json`: 164 anchor SEEDS on 7 designs from the approved plans (sit, TV, sleep,
  cook, wash, pray, shopkeeper seat and counter, recipient waiting place), the 8 sample placements (family home SLT-000003, the Desai house
  SLT-000283, Patel Kirana SLT-000002, Mehta Sweets SLT-000026, and every delivery destination). Per design (WORLD-002); overrides by placement id.
- `Resources/KesarSchedules.json`: 12 activities, 5 day templates, 8 residents, 2 shopkeepers, 5 delivery recipients, 1 greeter (Ba).
- `KesarAnchors` (seeds, measured anchors, `Usable` = measured and passed only) and `KesarSchedules` (activity at a day and hour from the world
  clock, a fixed hash per resident, block and day; never saved, never ticked off-screen).
- `Assets/Scripts/Editor/FPSKitKesarAnchors.cs`: `BatchExtract` measures every seed on the game's geometry (surface in the kind's height band,
  clear side for a person, floor, reachable on foot from the dwelling's door with doors open) -> `Resources/KesarAnchors_Measured.json`;
  `BatchVerify` KH-01..KH-11 -> `Build/Kesar/kesar-anchors.txt`.

## Studio steps (one job; needs the built Kesar designs in Assets/FPSKit_Generated/Kesar/Designs, already on the Studio)
1. `Tools/unity-batch.sh FPSKit.EditorTools.FPSKitKesarAnchors.BatchExtract` — writes the measured file and Build/Kesar/kesar-anchors-extract.txt.
   PASS: exit 0. Copy `Assets/Resources/KesarAnchors_Measured.json` back (it is the result, committed on this branch).
2. `Tools/unity-batch.sh FPSKit.EditorTools.FPSKitKesarAnchors.BatchVerify` — PASS: exit 0, line 1 "11 passed, 0 failed".
   KH-09 reports how many anchors are usable; unusable ones keep their reasons and are never used. KH-10 requires every shopkeeper counter
   and every recipient waiting place to be usable; KH-11 one sleep and one sit place per sample building.
Optional FPSKitBatch lines for lane A: `public static void ExtractKesarAnchors() => FPSKitKesarAnchors.BatchExtract();` and
`public static void VerifyKesarAnchors() => FPSKitKesarAnchors.BatchVerify();`

## Rule request for the keeper and Ishaan: LIFE-008 r3 (deliveries to real recipients)
Proposed addition to LIFE-008 (r2 text unchanged):
"A delivery is for a named recipient who lives in the destination building. When the player arrives, the recipient waits just inside that
dwelling's entry door, at the measured waiting place of the building's design, and takes the parcel there. The hand-over still counts only at
the building's entrance, on the same floor, with a clear line to it (r2). If the waiting place is not measured as usable, the hand-over happens
at the door as in r2, with nobody shown. Recipients are data, not simulated people: they are not tracked off-screen and not saved."
Parameters: `recipient_source: "KesarSchedules.json recipients"`, `wait_anchor_kind: "recipient_wait"`, `fallback: "door_only"`,
`show_within_m: 20` (the recipient appears only when the player is near).
Not integrated until approved.

## Risks
- Extraction is new and has not run: the surface bands, the 1.0 m allowed offset from the plan and the 0.2 m walk grid are first values.
  Patel Kirana was refined after its plan, so some of its seeds may fail by design (they are reported, never guessed).
- Doors are treated as open for reachability; a locked room's anchor counts as reachable.
- No Eat clip and no standing-at-storage clip yet; pray is switched off until a clip is chosen.

## Ishaan 2026-12-24: approved direction with changes (LIFE-008 r3 approved in the catalogue)
- Recipients: visible at the hand-over, never an empty doorway; fallback to another validated place in the same entrance; else flagged for
  repair with a recoverable retry; line of sight, same floor, interaction distance; knock and approach where practical; never appear or
  vanish in view; pay once and save recovery unchanged. Owner of the hand-over code: lane A (KesarJobs); H supplies the anchors and data.
- Indoor life to build: stable identities, looks, homes (permanent ids / deterministic); small schedule variation; sit, sleep, cook, TV with
  existing clips; shopkeepers behind accessible counters in hours; residents notice the player entering; no furniture, floating, wall or
  shared-seat errors (seat reservation); never indoors and outdoors at once (one presence per resident id); light off-screen only.
- Tests: combined cost with pedestrians (do not needlessly cut outdoor population); repeated enter/leave, day/night, tile unloading, origin
  shifts, save/reload; report passing positions out of 164; planned positions vs working animated activities reported separately.
