# Kesar delivery demo: jobs design

Design for the free PC demo (31 December 2026). Written 2026-12-22 and revised the same day to match the approved rules
**PROTOTYPE-006** (scope), **ECON-004** (demo credits) and **LIFE-008** (delivery jobs). Data: `jobs.json`. Distances and points:
`route_lengths.py` (named streets only; `--point` turns a design-local point into world coordinates). Walking pace is 5.1 m/s.
Nothing here is built. **All names and texts are provisional.**

## The story: the player's first working day

Ba sends the player to Patel-bhai's kirana for their first day as a delivery helper. Three deliveries pay 40 + 50 + 60 = **150 credits**.
A cutting chai costs 10 credits and is optional. Then the player goes home to Ba. Two more jobs are offered as optional extra work. No
countdown, no compulsory spending, no job failure, no penalty (LIFE-008).

## The interaction (LIFE-008)

Collecting and delivering are explicit, never automatic:

1. Approach the pickup point and press **E**. The parcel appears on the HUD job card.
2. Follow the destination marker (drawn at the delivery point, with metres).
3. Press **E** at the delivery point. Payment and a confirmation line follow.

Each point is the building's **own entrance**, on the ground floor (+0.45 m above the site ground in every chosen design). Each was taken
from that design's room list in `Assets/FPSKit_Generated/Inspection/Source/manifest.json` and placed in the world with the placement's
origin and yaw. The conversion reproduces every chosen slot's `m4_map.json` entrance to 0.01 m.

A point accepts **E** only when all of these hold in the same frame (numbers in `jobs.json` "interaction"):
- **Near:** the player's feet are within 1.0 m of the point, measured horizontally.
- **Same floor:** the feet are within 0.3 m of the point's floor height. The street is 0.45 m lower, and the floor above is about 3 m higher.
  So the player must be up the three steps onto the otla or verandah, never on the street or the storey above.
- **Clear line:** a linecast from the eye to 1.0 m above the point, ignoring the player and triggers, hits nothing first. This rules out
  walls, shutters and grilles.
- **Facing:** the camera's flat forward is within 75° of the point's "into the building" direction.
- **Right entrance:** only the active job's one point exists. A shop-house's home door is 3 m from the shop point, and other khadki houses,
  other row-house units and back or service steps all lie outside the 1 m radius.

**Doors and the use key:** while all the checks hold, the job prompt (for example "[E] Hand over the groceries") **replaces** the door
prompt. The press is used once, by the job. Everywhere else, and at the same spot once the job has moved on, E opens doors exactly as now.
`KesarPlayer` asks the job system first, then falls back to its door. No point stands in a doorway, so a door's swing never hides it. The
khadki gate and the bungalow gate are ordinary doors on the way in.

| Point | Slot | Where | World x, y (floor), z | Faces |
|---|---|---|---|---|
| Patel Kirana (job 1 pickup) | SLT-000002 | shop otla, before the shop opening | -4173.80, 141.094, 1112.75 | 270 (west) |
| Sweet shop (job 2 pickup) | SLT-000026 | shop otla | -4173.80, 141.345, 1160.75 | 270 |
| Pharmacy (job 3 pickup) | SLT-000024 | shop otla | -4173.80, 141.297, 1148.75 | 270 |
| Stationery, east side (job 4) | SLT-000075 | shop otla | -4162.20, 141.087, 1118.25 | 90 (east) |
| Vani Electronics (job 5) | SLT-000030 | shop otla | -4173.80, 141.441, 1184.75 | 270 |
| Desai house (job 1 drop) | SLT-000283 | house 2 otla, inside the khadki court | -4298.60, 142.050, 1304.00 | 270 |
| Mehta row house (job 2 drop) | SLT-000315 | unit 1 otla, top of its steps | -4342.00, 141.827, 1228.35 | 180 (south) |
| Joshi bungalow (job 3 drop) | SLT-000255 | front verandah, top of the steps | -4018.00, 141.136, 1153.75 | 270 |
| Trivedi house (job 4 drop) | SLT-000505 | otla verandah, top of the front steps | -4222.05, 140.614, 928.90 | 0 (north) |
| Shah house (job 5 drop) | SLT-000373 | otla verandah, top of the front steps | -4395.60, 142.314, 1309.05 | 90 |
| Chai stall (optional buy) | SLT-000021 | stall otla | -4173.80, 141.183, 1130.75 | 270 |
| Family home (ending) | SLT-000003 | house 2 otla, inside the khadki court | -4277.40, 142.257, 1376.00 | 90 |

The coordinates are true world coordinates and go through the floating origin (`WorldStreamer`).

**Wrong house:** no prompt appears anywhere but the active point, so nothing can be handed over at the wrong door. The earlier
wrong-house cooldown is removed. A wrong door is simply a door, and the marker keeps pointing.

## The first 15 minutes

1. **0:00** Title card over the family home: Start / Continue and the keys. The review keys (1-4 jumps, H, V, L, F3, P) are off
   (`kesar.review_tools: false`).
2. **0:30** Ba's line. Card: "Go to Patel Kirana", marker at 388 m. The route runs out of the door, down Desai ni Pol, through the pol
   gate, east on Kansara Pol lane, then south on Manek Bazaar.
3. **2:30** E at Patel Kirana's point gives the offer and parcel 1 together.
4. **4:00** Delivered in their own pol: +40, then a message from Patel-bhai offering job 2.
5. **4:00-7:00** Job 2. **7:00-10:00** Job 3, out to the river and the ghats. At 150 credits the card says "Go home to Ba (or extra work)".
6. **About 10:00** One toast on Manek Bazaar: "Fancy a cutting chai? Next to Patel Kirana, 10 credits."
7. **10:00-15:00** Home and the Demo complete screen, or the extra jobs first.

## The jobs (essential first; * = essential)

| # | Pick-up | Drop-off | Walk | Pay |
|---|---|---|---|---|
| 1* | Patel Kirana SLT-000002 | Desai pol house SLT-000283 (Desai ni Pol, 4th khadki on the left after the gate, middle house) | 316 m (+388 from home) | 40 |
| 2* | Sweet shop SLT-000026 | Mehta row house SLT-000315 (Kansara Pol lane, first row house after the Desai ni Pol turn) | 255 m (+268) | 50 |
| 3* | Pharmacy SLT-000024 | Joshi bungalow SLT-000255 (Ghat Road, by the river) | 285 m (+267) | 60 |
| 4 | Stationery SLT-000075 | Trivedi house SLT-000505 (Mill Lane, north side) | 261 m (+248) | 70 |
| 5 | Vani Electronics SLT-000030 | Shah house SLT-000373 (Pol Road, east side) | 372 m (+333) | 90 |

"(+ m)" is the walk from the previous drop-off to this pickup. Home after job 3 is 628 m; after job 5 it is 339 m. Each job takes about 3-4
minutes. The essential day is about 12 minutes and all five about 18. The stories and all player texts are in `jobs.json`: offer, collect
prompt, collected, deliver prompt, delivered.

Routes keep to named streets inside the box and never use the narrow lane at (-4391, 1177). Job 5 joins Pol Road at z 1238, 60 m north of
it. Every building used is open with working doors (walk check KW-07). PROTOTYPE-006 says the optional jobs 4 and 5 are dropped before
any quality check is.

## Quit and continue (ECON-004, LIFE-008)

One record in Kesar's own save folder (fields in `jobs.json` "save"): `job_index`, `stage` (to_pickup / carrying / to_home / complete),
`parcel` (job id held), `paid` (job ids already paid), `credits`, `purchases`, `next_txn`, `ending_seen`.

- **A delivery is one step.** In memory: check the job id is not in `paid`, then add it to `paid`, add the pay, clear `parcel`, move to the
  next stage and number the transaction. Then **one atomic write** of the whole record (`SaveV2.WriteSafe`), then the confirmation.
  - Killed before the write: the old record loads, the parcel is still held, and the next E pays once.
  - Killed after the write: the job is in `paid`, so it can never pay again.
- **Collect and buy work the same way.** A collect writes `stage=carrying` and `parcel`. A chai is refused if credits < 10, then charged,
  then counted, all in one write. Credits never go below 0.
- **At every step a continue resumes exactly:** before pickup, carrying, between jobs, after 150 credits, after the ending. The marker and
  card are rebuilt from the record. Walking away never expires anything.
- **"Start from home"** resets the jobs and credits as it resets the place (the old save is kept in backups). Credits start at 0
  (ECON-004 `start_credits`). The main game's `Wallet`, save and settings are never read or written.
- **Not saved:** toasts, the marker itself, which messages were already shown.

## Spending and the ending

- **Cutting chai, 10 credits** at the chai stall point (above): "[E] Buy a cutting chai, 10 credits". Optional, no effect; the count shows at the end.
- **Ending:** after job 3, E at the family home's point ("Tell Ba about your day") shows Ba's line and the **Demo complete** screen.
  It shows credits earned, chai, time played, what comes next, and Continue walking / Quit. Jobs 4-5 stay open afterwards.

## Rules

PROTOTYPE-006, ECON-004 and LIFE-008 are approved and this design follows them. **Still missing (for the rules keeper):**
1. The interaction numbers (1.0 m, 0.3 m, 75°, 1.0 m line height) and the pay and price figures should have one source (ARCH-013). Either
   they stay in `jobs.json` as data, or they become LIFE-008 / ECON-004 parameters. The keeper's choice.
2. Check KW-02 ("no money systems in the scene") must allow demo credits while still refusing `Wallet`. That is a check change, not a rule.

## Risks (not confirmed from the files)

- **Floor heights assume** the site ground at each point equals the placement's origin height. The bazaar rises about 5 mm a metre, which
  the 0.3 m tolerance covers. Not measured in the scene.
- **Front door positions are not in the room lists.** Each point sits on the otla or verandah where the design's own player route enters.
  The bungalow's front door, and whether a closed shop shutter blocks the shop point's clear line, are unconfirmed.
- **The F pol house holds three houses.** The point uses house 2 (the furnished one, also used for the family home). Whether houses 1
  and 3 look enterable is unconfirmed.
- **Release blockers:**
  - The narrow-lane block (KC-15) must be fixed before any public release.
  - The FP1.5 save is written but untested.
  - KW-03 walk stops, Low over its budgets and 24-people processor time are still open.
- **Distances are along street centre lines.** Mine give 388 m from home to the kirana; the official route is 334 m.
