# PT-1a development candidate (not the validated build)

**Build:** `Build/Kesar/Linux-dev-a002b79a` on the laptop: a release build of commit a002b79a, made by Studio job 20261225-035920.
**Status:** Studio-tested, not fully validated. Development candidate for Ishaan's own play; the validated PT-1a follows.

**Launch:** `cd ~/Mini_FPS_Shooting_Game/Build/Kesar/Linux-dev-a002b79a && ./Play_Kesar.sh`
It uses the normal Kesar save (`~/.local/share/KesarGame`). The main game's save is not touched.

**The car (ITEM-005, temporary VEH-STARTER-TEMP):** from the home door, walk north up Desai ni Pol to Vav Road. It is
parked on the south kerb facing west, just west of zebra X05. It is not saved: it is back at the bay on the next start.

**Controls:**

| Action | Key |
|---|---|
| Get in / out (brakes first) | E |
| Accelerate | W |
| Brake / reverse | S |
| Steer | A / D |
| Handbrake | Space |
| Horn | H |
| Camera view | C |
| Look | mouse or touchpad |
| Pause | Esc |

Suggested route: Vav Road west, Pol south, Station Road east, Manek Bazaar north, Vav Road west home. Desai ni Pol is for
people only.

## Results for this build (job 20261225-035920)

| Check | Result |
|---|---|
| Drives at 60, 30 and 15 fps | 39 of 39 complete, all 360 checks passed |
| Bazaar routes | completed in 198-224 s each, under the 300 s limit: no overrun this time |
| Contact (KS-DRIVE-CONTACT, new) | passed on all 39 |
| Car cases | 24 of 25 passed |
| Build | passed |

**Open failure, KS-CAR-along:** a walker came within 0.11 m of the car's side, against a 0.15 m limit. The car was moving
at 4.4 m/s and the walker at 2.6 m/s. There was no physical contact. Codex's laptop replay passed with different people.
- **Fix in test:** f05b8459. The car now slows to 3 m/s from its stopping distance when someone is within about a metre of
  its side path.
- **Studio job:** 20261225-053640 runs the car cases and the three frame rates side by side.

**Known limitations:**
- the temporary car with no saved parking;
- dark nights, with streetlights not built yet;
- KC-15 (two citizens in the tightest lane);
- walkers ahead of a slow car can drift back into its path;
- no combat or police (PT-1b).

No known crash, save-corruption or serious gameplay blocker.
