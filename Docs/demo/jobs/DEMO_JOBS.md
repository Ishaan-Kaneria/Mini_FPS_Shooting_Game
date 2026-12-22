# Kesar delivery demo: jobs design

Design only, 2026-12-22, for the free PC demo (itch.io, 31 December). Data: `jobs.json` (same folder). Distances: `route_lengths.py`
(named streets only, from `WorldPlan/export/`). Walking pace 5.1 m/s, about 300 m a minute. Nothing here is built.

## What it adds (small on purpose)

No carried object: the parcel is a line on a **job card** (top left) and a **marker** on screen at the target door, with metres.
A pick-up or drop-off happens when the player's feet are on that placement's plot (`KesarBuilding.PlotDistance == 0`) for 1 s, that is,
they have stepped through its door or gate. Pay goes into **demo credits** (integer, Kesar's own save, never `Wallet`). One thing to
buy: a cutting chai. Everything else (doors, people, save, streets) is what Kesar already has. Kesar has no goods pick-up: the Kirana v3
basket and ledger live only in the Kirana prototype scene, and the Kesar walk check says "no weapon, enemy or money systems".

## The first 15 minutes

1. **0:00** Title card over the family home (SLT-000003, Desai ni Pol): "Kesar: a delivery demo", Start / Continue, the keys (W A S D,
   Shift, E, Esc). The review keys (1-4 jumps, H, V, L, F3, P) are off in the demo (`kesar.review_tools: false`).
2. **0:30** Ba's line appears; card: "Go to Patel Kirana", marker 388 m. The player opens the front door (E), walks south down
   Desai ni Pol, through the pol gate, east on Kansara Pol lane, south on Manek Bazaar.
3. **2:30** Stepping into Patel Kirana gives job 1; card shows the parcel, the house and one line of directions.
4. **4:00** Job 1 delivered in their own pol: +40, a toast, and the next offer: the sweet shop four doors up the bazaar.
5. **4:00-7:00** Job 2. **7:00-10:00** Job 3 takes them east to the river: first view of the ghats.
6. **~10:00** Toast once they are back on Manek Bazaar with credits: "Fancy a cutting chai? Next to Patel Kirana, 10 credits."
7. **10:00-15:00** Job 4 to Mill Lane at the south end. The card always says what to do next; there is never a blank moment.

## The five jobs (easiest first; * = essential)

| # | Pick-up | Drop-off | Walk | Pay | How it is found |
|---|---|---|---|---|---|
| 1* | Patel Kirana, SLT-000002 | Desai house, F pol house, SLT-000283, Desai ni Pol | 316 m (+388 m from home) | 40 | Marker; "through the pol gate, 4th door on your left" |
| 2* | Sweet shop, SLT-000026, Manek Bazaar | Mehta row house, C row house, SLT-000315, Kansara Pol lane | 255 m (+268) | 50 | Marker; "row houses, south side of Kansara Pol lane" |
| 3* | Pharmacy, SLT-000024, Manek Bazaar | Joshi bungalow, SLT-000255, Ghat Road | 285 m (+267) | 60 | Marker; "Station Road east to the river, then left" |
| 4 | Stationery shop, SLT-000075, Manek Bazaar east | Trivedi house, B teacher's house, SLT-000505, Mill Lane | 261 m (+248) | 70 | Marker; "Kansara Bazaar south, Mill Lane right, north side" |
| 5 | Vani Electronics, SLT-000030, Manek Bazaar | Shah house, B IT couple's house, SLT-000373, Pol Road | 372 m (+333) | 90 | Marker; "Kansara Pol lane west, Pol Road right" |

(+ m) is the walk from the previous drop-off to this pick-up. Each job is about 3-4 minutes at walking pace (job 1 about 4 with the
first walk); the three essential ones plus the walk home (628 m) take about 12 minutes, all five about 18.

Stories (full texts in `jobs.json`): 1. Desai aunty's monthly rashan. 2. Kaju katli for the Mehtas' new baby girl. 3. Joshi uncle forgot
his BP tablets again. 4. Trivedi-sir's printed exam papers ("do not read the answers!"). 5. The Shahs' repaired laptop, before a call.
Sample: *"Arre, good you came! First one is easy. Desai aunty's monthly rashan... fourth door on the left after the gate."*
All names are invented and provisional (`STORY.md` rule: names provisional).

Every place used is an open building with working doors (walk check KW-07: 800 open buildings walked into; only the 25 `D_closed-a`
shops stay shut, and none is used). Every route keeps to named streets inside x -4608..-3840, z 768..1536, and none goes through the inner
lanes, so the narrow lane at (-4391, 1177) is never on the way (job 5 joins Pol Road at z 1238, 60 m north of it).

**Finding the house:** a marker drawn at the door position from `jobs.json`, plus one line of directions. Cheapest option: there are no
house-number signs in Kesar (plot signs only stand on empty plots) and citizens cannot talk, so neither is used.

## When things go off the plan

- **Quits halfway:** the job, its stage (going to the shop / carrying) and the credits are saved; Continue shows the same card.
- **Walks away:** nothing expires, no timer, no penalty. The marker and metres keep pointing.
- **Wrong house:** on a plot that is not the target, while carrying: toast "This is not the Mehtas' house. Follow the marker." at most
  once per building every 20 s. Nothing is lost.
- **Drop-off before pick-up:** "Collect the parcel at the sweet shop first."
- **"Start from home"** (pause menu) also resets the jobs and credits, with the old save kept in backups, as it does now.

## Spending and the ending

- **Cutting chai, 10 credits** at the chai shop SLT-000021, two doors north of Patel Kirana. On its plot, with no door in aim, E buys one:
  refuse if short, then charge, then a toast ("Garam garam. Kadak, just right."). No item, no effect; the count shows at the end.
- **Ending:** after the last shipped job (3 or 5) the card says "Go home to Ba". On the home plot: Ba's line, then a **Demo complete**
  screen: credits earned, chai drunk, time played, "what comes next", Continue walking / Quit. The world stays open afterwards.

## What is saved

Saved, in Kesar's own folder beside the FP1.5 save, written at each pick-up, delivery and purchase and with every Kesar save: current
job id, stage, delivered job ids, credits, chai count, demo-complete seen. Not saved: toasts, the marker, which offer text was shown.
The main game's save, settings and coins stay byte-identical (FP1.5 limit, kept).

## Rules needed (for the rules keeper; nothing here edits the catalogue)

1. **Scope:** delivery jobs, demo credits and a purchase are not on the PROTOTYPE-004 list; PROTOTYPE-005 says not to build them before
   the first playable is evaluated. Ishaan's approval of the demo, recorded as a rule or a decision, is needed before any of it is built.
2. **Demo credits:** one owner system moves them; integers; refuse, charge, then grant; kept in Kesar's save; never `Wallet`; does not
   replace the planned ledger (`ECONOMY.md`).
3. **Delivery jobs:** what counts as picked up and delivered (plot rule above), that nothing expires and nothing fails.
4. **Tunables in one place** (ARCH-013): pay, chai price, wrong-house cooldown, the 1 s on the plot: in `jobs.json` or rule parameters.
5. **Check KW-02** ("no money systems in the scene") has to allow demo credits while still refusing `Wallet`.

## Risks (not confirmed from the files)

- **KC-15 must be fixed before a public release** (`RELEASE_CHECKLIST.md`). The routes avoid the lane, but players can still walk there.
- The demo is a public release; KW-03 (walk stops), Low's triangle and memory overruns and 24-people processor time are still open.
- Save (FP1.5) is written but not yet tested; job progress depends on it.
- Distances are along street centre lines; real walks with door legs and crossings may be 5-15 % different (the official
  home-to-kirana route is 334 m against 388 m here).
- Not checked in a running game: that each chosen shop's front is open to walk in (only the walk check's totals), what the shops'
  signboards say (only Patel Kirana and Vani are named in design names), that the plot rule fires in a narrow pol doorway, and that the
  pol gate at z 1246 and the north end of Desai ni Pol are open (the walk check and the 126 m home-to-chawl route suggest so).
- Times per job are estimates; 3-4 minutes is at the short end of the 3-8 minute target.
