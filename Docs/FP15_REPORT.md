# FP1.5 report: save, load and continue in Kesar (2026-12-22)

Built and checked on the Studio only. Limits from `FP15_SAVE.md`, written before the first run and not changed. Build: `Build/Kesar/Linux-fp15`.

## Results (job 20261222-102553: every part in one run, then a Kesar rebuild and the doors again)

| Limit (fixed beforehand) | Result |
|---|---|
| Quit and continue, two processes: street, upstairs, roof, stairs, doorway, narrow lane, tile edge, after an origin shift (twice) | pass, every spot within 0.02 cm and 0.000 degrees |
| Doors right after quitting, after walking far away and back, after a Kesar rebuild | pass (8 + 8 checks; after the rebuild 14 used doors right, 39 of 39 nearby) |
| Killed at every stage of a save, 22 times (2 at the very first save) | pass 22 of 22: always the old or the new save whole, never a mix, no damage message |
| Each file damaged in turn (empty, cut short, wrong content, missing), the index file included | pass: 18 files x 6 ways = 108 file cases, plus 10 in the built game; the rest loads, the damaged part comes from the save before, damaged files kept |
| 20 saves and continues in a row: 5 cm, 1 degree, no drift | pass: 0.00 cm, 0.000 degrees after each, and the 20th against the 1st |
| Bad spots (in walls, shut doors, furniture, under the floor, in the air, outside the map, NaN, a citizen's way): 66 | pass: all on firm level ground, nearest citizen 4.3 m |
| Main thread on one save at most 2 ms | pass: 0.34 ms worst, 0.008 ms middle (45 saves; the writing itself 22 ms on its own thread) |
| Longest frame in a second with a save against one without, middle of 45 pairs at most 2 ms | pass: 0.06 ms |
| Saves every minute, shortly after a door, on pause and on quit | pass (59.7 s; door, pause and quit all found in the next process) |
| Start from home asks first, keeps the old save as a backup | pass (backup opens Whole) |
| The main game's save, coins and settings byte-identical | pass, in every process |
| Save v2 (17/17), world flow, Kesar save file checks (12/12) | pass |
| Full Kesar checks once at the end (jobs 20261222-104609 and -105245) | pass, except the known KC-15 (below) |

Full checks: people cost, contact, places, people, G4, G3b, Kesar data, arrival, walkers, the Kesar walk (9,124 m) and the build all pass,
except **KC-15** (the tightest lane, 1 of 17 runs, held 35.6 s), the known must-fix, with the same run and the same number as before: no
new failure and no new stopping place. **KW-03** (walk stops) passed in this run; it stays on the known list until it passes repeatedly.
People cost on the busy Studio processor (editor): 24 people 0.60-0.66 ms a frame on average; it stays a known problem.

Also saved now, for the demo (his 2026-12-22 order): demo credits and job progress. Checked: a payment is made once per id even after
quitting (KS-ONCE), refused when short (KS-MONEY), and credits and the job come back with the place after every continue and kill.

## What went wrong on the way (all fixed; no limit changed)

- First save: a stop at one step said "damaged" on the next start. The very first save now writes its own previous copy last.
- Safe spots: the check tested the body before resting it on the floor, missed low furniture, and allowed a spot shut in or on a stair.
  It now tests where the body will rest, full width and full height, with half a metre free, and a spot chosen instead must be level.
  (Your own saved spot on a stair stays exactly yours.)
- Stutter: starting a background task cost up to 6 ms on a busy machine. The save has its own writer thread; handing it a save sets two fields.
- Tests: the stage switched the player's movement off; grass threw on a machine without instancing (now draws none there, unchanged elsewhere);
  ordinary saves ran inside a kill test; the Studio had an old rule-parameter file. All fixed in the tests or the sync.

## How to save and continue

- Start with `./Play_Kesar.sh` in the build folder. It continues where you left off; the first time it starts at home.
- Everything is kept in one folder that every build uses: `~/.local/share/KesarGame/` (`save/` the game, `save/backups/` old saves,
  `home/` settings, `player.log`). A new build in another folder continues the same game.
- It saves by itself every minute, two seconds after a door, when you pause and when you quit. Pause shows "Saved" or what went wrong.
- **Start from home** (pause menu) asks first, then keeps your current save in `save/backups/<date and time>/`.
  To go back to one: quit, move `save/worlds/W-kesar` aside, copy the backup folder in its place as `save/worlds/W-kesar`, start again.
- If a save is damaged you are told in one line; the damaged files are kept in `save/worlds/W-kesar/damaged/`, never written over.
- Windows (demo): no launcher needed; the save is in `AppData\LocalLow\DefaultCompany\Mini_FPS_Shooting_Game\Kesar`.

## What is not saved

Looking up or down (the view starts level), crouching and auto-walk, the review tools (H, V, L, F3), citizens (the street fills anew; no
identities, households or memories, as instructed), time of day, items, what is in cupboards, lights (none exist in Kesar yet).
