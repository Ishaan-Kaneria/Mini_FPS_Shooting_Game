# Release checklist

What has to be settled before the first public release, what is known and accepted for now, and what is put off. Started 2026-12-21 on Ishaan's
instruction, when he accepted FP1.4 and FP1.4b stage 1 as the current prototype. Measurements: `FP14B_STAGE1_REPORT.md`, `FP14_STEP3_REPORT.md`.

A failed check is never reported as passed. An entry leaves this list only when its own check passes, or when Ishaan says so.

## Must fix before a public release

| Problem | Measured | Limit | Check |
|---|---|---|---|
| **Narrow-lane block.** Pushing straight on in the tightest lane (-4391, 1177) with two people coming, the player can be wedged | 1 of 17 runs, held 35.6 s | 3 s | `VerifyKesarContact` KC-15: **fails** |

## Known problems, accepted in the prototype

| Problem | Measured | Limit | Check |
|---|---|---|---|
| Kesar walk stops; a citizen in the way is likely, not proven | 2 points in 9.1 km at (-4366, 1022) and (-4172, 1045); none in a repeat | 0 | `VerifyKesarWalk` KW-03: **fails now and then** |
| Processor time of solid people, 24 at once on High | 0.21 ms extra | 0.15 ms | `MeasureKesarPeopleCost`: **over** |
| High's worst case, all 24 people placed in view in the bazaar | 1,507,968 triangles (0.5 % over); normal play 1,338,549 | 1,500,000 | street stage, part perf: **over** |
| Side streets can be empty on Low while the player stands in the bazaar | 0 people in the worst run, 1.6 on average | none set | `VerifyKesarPlaces`, reported only |

These are not worked on now unless one of them blocks the current stage.

## Deferred: how people move and feel

- Natural walking and turning, better blending and foot movement.
- Stumbles, falls and getting up (FP1.4b stage 2), with reactions that depend on the direction of the hit.
- Personality, fear, anger, and what repeated contact does.

**Contact logic stays separate from animation.** `KesarPeopleContact` decides what a contact was and what the citizen does about it, on the host;
`KesarCitizen` only shows it. Animation work must not change who is touched, how hard, or who gives way.
