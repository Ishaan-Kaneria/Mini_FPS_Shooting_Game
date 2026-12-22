# FP1.5: save, load and continue in Kesar

Started 2026-12-21 on Ishaan's instruction. How it works, the limits it is judged by, and what is not saved. Results go in `FP15_REPORT.md`.

## Limits (written down before the first run, not changed afterwards)

| What | Limit |
|---|---|
| Continue after a full quit: place | within 5 cm of where the player stood |
| Continue after a full quit: facing | within 1 degree |
| 20 quits and continues in a row on one spot | the 20th still within 5 cm and 1 degree of the **first** (no drift) |
| Doors after quitting, after walking far away and back, after a Kesar rebuild | every used door as it was left; every other door as built |
| The game killed during a save, 20 times, at every stage of a save | every time the old or the new save loads whole; never a mix, never none, no damaged-save message |
| Each file of the save damaged in turn: empty, cut short, wrong content, missing | the rest loads; the damaged part comes from the save before; the damaged files are kept |
| Placed in a wall, a shut door, under the floor, in the air, outside the map | always on firm ground with room to stand; never in something solid, never in a citizen |
| The game's own thread, longest time spent on one save | 2 ms |
| Longest frame in the second in which a save happens, against the same second without one (middle value of at least 40 pairs) | at most 2 ms longer |
| The main game's save, coins and settings | byte-identical |

The stutter limits are measured on the Studio's processor without drawing (it has no graphics card). They show what saving adds to a frame, not the
frame rate on the laptop.

Checks: `VerifyKesarSave` (the files: damage, a stop at every step, the main game's save) and `Tools/Cloud/remote/kesar-save.sh` (the built game: separate
processes, killed processes, placing, stutter). KC-15 and KW-03 are known problems (`RELEASE_CHECKLIST.md`); any other failure or any new
stopping place is a real failure.

## How it works

- **Where:** one folder outside the builds, `~/.local/share/KesarGame/`. `save/worlds/W-kesar/` is the save, `save/backups/` the old ones after "Start from
  home", `home/` the game's own settings. `Play_Kesar.sh` in every build uses it. Nothing of the main game is in it.
- **What:** Save v2 records (`SaveV2.cs`): the player's true place and facing in `characters/C-local`, used doors in `buildings/<region>` by placement id and
  part name (WORLD-007). The part name comes from the design's contract, so a rebuild of Kesar keeps it.
- **When:** every 60 s, 2 s after a door is used, on pause, on quit (`WorldSettings.json`, `kesar_save`). The game's thread only copies the
  numbers; a second thread writes them.
- **Order on disk (`SaveV2.Durable.cs`):** every part to a new file, forced to disk; the new index beside the old one, forced to disk; the old index becomes
  the previous one, if it is good; the new index takes its place in one step. The index is the only thing that decides which save counts.
  Each save is whole by itself, so the last two never share a file.
- **Loading:** no save, a good save, a repaired one, the previous one, none readable and "from a newer version" are six different results. Damaged files are
  copied to `damaged/` before anything else is written.
- **Placing:** the ground, the nearest buildings and their doors are there before the player is let go; then the spot is checked for something solid, for
  headroom and for ground. If it is not good: the nearest good spot on the same storey, else the nearest pavement, else home.
- **Host only:** only the authority writes (IDENTITY-004). The records have room for more players, vehicles, items and districts; none are built.

## What the player can change in Kesar, and whether it is saved

| Can be changed | Saved | Why |
|---|---|---|
| Doors, gates, sliding gates, shutters | yes | WORLD-007, `SaveV2.Door` |
| Cupboard, fridge, cooler and freezer doors | yes | the same record and code: each is a stateful part with its own id |
| Toilet seats and lids | yes | the same code; nothing extra was needed |
| Look speed | yes, already, in `kesar_settings.json` | a setting, not part of the save |
| Graphics tier | yes, already, in the game's settings | the same |
| Looking up or down | no | the record holds the facing only; the view starts level |
| Crouching, walking on by itself | no | momentary |
| Haze, outline and frame-rate tools (H, V, L, F3) | no | review tools, not the game |
| Citizens: where they are, bumps, who they are | no | his instruction: no identities, households or memories; the street is filled anew |
| Demo credits and every payment (added 2026-12-22, his demo order) | yes | ECON-004: a ledger transaction per payment with its own id, so a delivery is paid once even across quitting or a crash |
| Delivery job progress: current job, stage, done jobs, chai count, demo ending seen | yes | LIFE-008: `SaveV2.Jobs`, written in the same save as the credits and the place |
| Time of day, items, what is in cupboards, lights | no | they do not exist in the Kesar scene yet |
