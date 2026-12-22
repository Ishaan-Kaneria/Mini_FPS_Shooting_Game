# Kesar PC demo: acceptance tests (independent QA)

Written 2026-12-22, 13:58 IST. These are the tests the main session's checks must contain before the dashboard can show PASS. The limits are
fixed now, before any run, as in `FP15_SAVE.md`. A changed limit needs Ishaan's word.

The current checks were read on the spot and not run: `FPSKitKesarSaveTest.cs` (VerifyKesarSave), `FPSKitSaveV2Test.cs`, `FPSKitKesarTest.cs`
(KW-01..11), `FPSKitKesarContactTest.cs` (KC-*), `FPSKitKesarPlacesTest.cs`, `FPSKitKesarWalkersTest.cs` and `Tools/Cloud/remote/kesar-save.sh`
(KS-*). The column "Covered now" says what in them already covers each test.

Two general rules:
- **Built-game tests use separate processes.** A quit is a real quit and a crash is SIGKILL, as in `kesar-save.sh`. Editor-only results do not count for
  the Q, K and P rows.
- **Each test that proves a rule must fail with the rule removed** (CLAUDE.md "Verifying"). For example, with the "already paid" guard taken out, P-02 must fail.

## Q: quit and continue at every job step (for each of the 3 essential jobs)

The steps are stored as `kesar-save.sh`-style `mark` / `check` pairs. "Continue" means a new process with the same save folder.
Limits that apply to every Q row: the **same job and the same stage** as before the quit. The **credits** match exactly. The **delivered list** is the same. The **parcel** is shown
again on the HUD if it was held. The **marker** points to the same target. The **place** is within 5 cm and the **facing** within 1 degree (FP1.5 limits). **No** payment
toast appears on continue.

| ID | Quit point | Extra limit | Covered now |
|---|---|---|---|
| Q-01 | New game, before talking to Patel (the intro card "Go to Patel Kirana") | the intro card is shown again; credits 0 | no |
| Q-02 | Job offered, parcel not yet collected, standing at the pickup | not holding; pressing E collects exactly once | no |
| Q-03 | Holding the parcel, mid-route | holding; the marker points to the drop-off | no |
| Q-04 | Holding, standing at the delivery door, before E | one press of E pays once; a second press does nothing | no |
| Q-05 | Within 0.5 s **after** the delivery E (the save in flight) | either paid exactly once and the job is done, or not paid and still holding; **never** paid with the parcel still held, never paid twice | no |
| Q-06 | Right after the payment toast | paid once; the next job is offered | no |
| Q-07 | After buying the chai | credits equal to before minus 10; chai count +1; never charged twice | no |
| Q-08 | After the last essential job, walking home | the card says "Go home"; credits 150 (or 140 with the chai) | no |
| Q-09 | On the Demo complete screen, and after "Continue walking" | the screen is not shown again on continue (or is shown once, by design); credits unchanged | no |
| Q-10 | 20 quits and continues in a row while holding a parcel | the 20th equals the 1st; credits unchanged | the pattern exists (`row`, KS-20-*), place and doors only |

Run Q-01..Q-09 for jobs 1, 2 and 3. That is 27 cases, plus Q-10 once. **Pass: all of them.**

## K: crash or kill during a save

| ID | Test | Limit | Covered now |
|---|---|---|---|
| K-01 | SIGKILL at **every** named `Step(...)` in `SaveV2.Durable.WriteSafe` (the `killat` list), with a save carrying job and credit sections, at a payment | every time, either the old save or the new one loads whole; credits are one of {before, before+pay}, and they match the job stage | `kills` part (KS-*): place and doors only; it needs the job and credit sections |
| K-02 | The very first save killed (the uncommitted `SaveV2.Durable.cs` change) | "no save yet" or whole, **never** "damaged" | `kills` part "killat first ..." (KS) — **must rerun after the uncommitted change is committed** |
| K-03 | The job or credits file damaged (empty, cut short, wrong, missing) | the part comes from the previous save; the credits are never higher than the job stage allows; the damaged file is kept | `damage` part, characters and buildings only |
| K-04 | Power loss simulation (kill + delete the files written after the last `FolderToDisk`) | as K-01 | no (FolderToDisk itself is exercised) |

## P: payment once only (ECON-004)

| ID | Test | Limit | Covered now |
|---|---|---|---|
| P-01 | Deliver, continue, press E at the same door again | no payment; toast "already delivered" or nothing | no |
| P-02 | Hammer E for 2 s at the door (a held key and repeated presses, 60 fps and 15 fps) | exactly one payment | no |
| P-03 | Deliver, then "Start from home" | credits and jobs reset to the start (as the design says); the old save is in `backups/`; nothing was paid twice | `home` part (KS-home), place only |
| P-04 | Pay, then kill before the next autosave | either paid and the job is done, or neither, after continuing (the payment and the job state are written in **one** save) | no |
| P-05 | Chai with 9 credits | refused; credits 9; no chai | no |

## M: money isolation

| ID | Test | Limit | Covered now |
|---|---|---|---|
| M-01 | Main game folder planted with a wallet (4321), a world save and settings; full playthrough with jobs and chai | byte-identical, and nothing added | KS-MAIN-GAME, but without jobs (not run yet) |
| M-02 | Code reference check: no `Wallet.` call reachable from demo code (static grep plus KW-02 extended to the credit owner) | 0 references | KW-02 covers only Weapon/EnemyAI/LevelManager |
| M-03 | PlayerPrefs before and after a first start of the demo on a machine with the main game | identical, or only keys the demo owns (listed) | no; `SaveMigration` writes PlayerPrefs on first start (`PRIVACY.md`) |

| M-04 | (added 14:15, his decision 6) A main-game home with a world save, a wallet, settings and PlayerPrefs (Linux `~/.config/unity3d/DefaultCompany/Mini_FPS_Shooting_Game/prefs`; on Windows the registry key and LocalLow); install and play the **demo-branded** build, then quit | every main-game file and PlayerPrefs key byte-identical; nothing deleted or renamed; `SaveMigration` did not run `DeleteAll` |
| M-05 | The same, then start the main game (or `VerifyWorldFlow`) | the main game loads its own save and wallet unchanged |

## B: demo branding (added 14:15)

| ID | Test | Limit |
|---|---|---|
| B-01 | `ProjectSettings.asset` companyName/productName after the demo build | unchanged in git (`git diff` empty for those lines) |
| B-02 | The demo window title, title screen and zip/folder name | read "KESAR — First Shift" (provisional; his final confirmation) |
| B-03 | The demo save folder | the documented Kesar folder; no existing main-game save moved, overwritten or orphaned |

## L: narrow-lane block KC-15 recovery (added 14:15, his decision 3)

The pass limits are fixed now. Collision stays on in every case, and no case may be removed, shortened or given a softer limit.

| ID | Test | Limit |
|---|---|---|
| L-01 | KC-15 as it stands, all seeds and tiers as in `VerifyKesarContact` (17 runs or more) | never held longer than 3 s |
| L-02 | Wedged (or at the closest contact), then **step backwards** (S held, and S tapped) | free within 1.0 s, and moving back at least 1 m within 2 s |
| L-03 | Wedged, then **turn round** 180 degrees and walk | free within 1.5 s |
| L-04 | Wedged, then **keep pushing forward** | the citizen gives way or steps round within 3 s; never held longer than 3 s |
| L-05 | L-02..L-04 at a sprint and at walking speed, at 15, 30 and 60 fps | as above, 0 overlaps over 2 cm (FP1.4b limit) |
| L-06 | If KC-15 is still unresolved after the one attempt: route check of jobs 1-5 and the walk home (`route_lengths.py` paths) | no essential route passes within 15 m of (-4391, 1177); the residual risk is written for Ishaan |

## A: demo audio integration (added 14:15)

| ID | Test | Limit |
|---|---|---|
| A-01 | An audio setting (or settings) switches the demo set on and off, and sets the volume | it persists across quit and continue |
| A-02 | Every cue (door, steps per surface, parcel, payment, chai, menu, the 4 ambiences, music) plays at its event in the built game | 0 missing clips; 0 audio errors in the log |
| A-03 | Each shipped WAV's SHA-256 matches `Docs/demo/audio/manifest.json` / the backup | all match (no silent regeneration) |
| — | Quality | **Ishaan only**; never marked PASS by a check |

## X: release asset safety (added 14:15, his decision 8)

| ID | Test | Limit |
|---|---|---|
| X-01 | Before excluding any pack, `AssetDatabase.GetDependencies` over Kesar's scenes **and** every `Resources` asset that remains | no excluded file is a dependency; Survivalist's citizen clips are present |
| X-02 | Citizens animate in the release build (walk, run, idle) | no T-pose; no "missing" lines in the log |
| X-03 | Licence re-audit of the **actual final build** (`strings` over `resources.assets`/`sharedassets*`, the dependency trace) | every shipped asset has a confirmed licence, or an alternative is in its place |

## E: where E delivers (LIFE-008)

Each case at real placements: the Desai pol house (narrow pol door), the Mehta row house (a pair, two doors side by side), the Joshi bungalow (gate and
front door), an upper floor of a shop-house.

| ID | Test | Limit |
|---|---|---|
| E-01 | E at the right entrance, at 0.5-2.0 m, looking at it | delivered |
| E-02 | Same spot, wall between (other side of the plot wall, inside a neighbour) | no prompt, not delivered |
| E-03 | Upper floor, directly above the entrance | no prompt, not delivered |
| E-04 | Basement or roof of the same building | no prompt |
| E-05 | The wrong entrance of the same building (back door, second door of a row-house pair) | not delivered; at most one hint every 20 s |
| E-06 | The right entrance, but more than 2.5 m away, or looking away | no prompt |
| E-07 | The pickup by E at the shop's entrance, the same rules (walls, floors) | as E-01..E-06 |
| E-08 | Delivery before pickup | not delivered; hint "collect first" |
| E-09 | A door in aim **and** at the delivery point: one press | exactly one action; the prompt names it; the door does not toggle while delivering (or the agreed priority holds, documented) |
| E-10 | After delivering, E at the same door | opens or closes the door normally |
| E-11 | E at a door with no job active | door behaviour unchanged (regression of KW-07) |

Pass: all cases at all 4 placements. Cover: there is no coverage now.

## H: HUD and marker

| ID | Test | Limit |
|---|---|---|
| H-01 | Marker on screen points to the target door from 300 m, behind buildings, behind the player | it always points the right way (an arrow at the screen edge when off screen); the distance is within 5 % of the path |
| H-02 | The parcel line is shown while holding, and never otherwise | always |
| H-03 | HUD on Low, Medium and High at 1280x720, 1600x900 and 1920x1080 | no overlap with prompts or toasts (UI rules) |
| H-04 | The marker target is the entrance, never inside a wall (all 5 jobs) | it lies within 0.5 m of a walkable spot outside the door |

## D: developer tools

| ID | Test | Limit |
|---|---|---|
| D-01 | In the release build, press 1, 2, 3, 4, H, V, L, F3, F1, P | nothing changes; no toast; no file written |
| D-02 | First frame screenshot, then one after 60 s | no stats plate, no "Development Build", no log text |
| D-03 | `boot.config` of the release build | no `player-connection-*` lines; no `*_s.debug`, `.pdb` or `BackUpThisFolder` in the zip |
| D-04 | `Kesar_Data/Managed` of the release build (added 14:10, B9) | no `Unity.Pipeline*.dll` and no `MCPForUnity*.dll` |

## O: offline

| ID | Test | Limit |
|---|---|---|
| O-01 | Capture all traffic (`tcpdump -i any`) for a 10 min playthrough of the release build, Linux | only 127.0.0.1 packets; 0 DNS, 0 broadcast/multicast |
| O-02 | Same with no network at all (cable out or `unshare -n`) | the full playthrough works |
| O-03 | Windows, the same if possible (Resource Monitor or Wireshark) | as O-01; note any firewall prompt |
| O-04 | Listening sockets during play (`ss -lntup` on Linux, `netstat -abno` on Windows), added 14:10 for B9 | none, or only the solo host bound to 127.0.0.1 and explained; nothing on 0.0.0.0, nothing on ports 7900-7999 |

## C: clean install

| ID | Test | Limit |
|---|---|---|
| C-01 | A new Linux user, unzip, `chmod +x`, run with `Play_Kesar.sh` | starts on the title; New game; save in `~/.local/share/KesarGame` |
| C-02 | The same, but `Kesar.x86_64` run directly (no launcher) | works; save in the persistentDataPath `Kesar` folder; Continue works |
| C-03 | Windows: unzip to Downloads, double-click (SmartScreen) | starts; save in LocalLow; Continue works after a restart |
| C-04 | A folder path with spaces and non-ASCII characters | works |

## R: release build

| ID | Test | Limit |
|---|---|---|
| R-01 | Windows build made on the Studio | exit 0; no errors |
| R-02 | `Tools/smoke-linux.sh` on the release Linux build | PASS |
| R-03 | Size of each zip | recorded |
| R-04 | Quality tiers selectable, and persisted | yes |
| R-05 | Esc menu: continue, settings, start from home, quit | all work; quit saves |
| R-06 | Alt-tab, minimise, window resize | no crash; the cursor returns |
| R-07 | Player log after F-01 | 0 `Error`, 0 `missing`, 0 `stripped` lines (the Bloom/DoF issue resolved or the effects removed on purpose) |
| R-08 | Frame rate on the laptop, on mains, per tier, along the job route | P95 < 33.3 ms on Low and Medium; High reported |

## F: complete playthrough

| ID | Test | Limit |
|---|---|---|
| F-01 | An automated run: title → 3 jobs → chai → home → Demo complete, in the built game, with routes walked by the player capsule | completes; credits 140; 0 errors; under 25 min of game time |
| F-02 | Ishaan plays it by hand on the laptop (Linux release candidate) | his verdict |
| F-03 | A person plays it on Windows | completes |

## Regression set (rerun on every release candidate; L-01..L-05, M-04, X-01..X-03 added 14:15)

`VerifyKesarWalk` (KW-01..11), `VerifyKesarContact` (KC-* incl. KC-15), `VerifyKesarPlaces`, `VerifyKesarArrival`, `VerifyKesarSave`, `kesar-save.sh all`,
`VerifySaveV2`, `VerifyWorldFlow` (main game untouched), `python3 Tools/check-game-rules.py`.

## Gaps in the current checks (summary)

1. Nothing in any check knows about jobs, credits, the parcel, the marker, chai or the ending. All of the Q, P, E, H and F tests are new.
2. `kesar-save.sh` has the right machinery (separate processes, SIGKILL at every step, damage, the main-game checksum). It needs job and credit steps
   (`job`, `collect`, `deliver`, `chai` commands for the built player) and `check` fields for them.
3. KW-02 must allow the demo credit owner and still refuse `Wallet` (the design's own point 5). It must not simply be loosened.
4. There is no test of the E priority between a door and a delivery point (E-09).
5. There are no release-build checks at all (D, O, C, R): no Windows target in `FPSKitKesarMain`, and Development hard-coded.
6. There is no PlayerPrefs isolation test (M-03).
7. Nothing has run on the current code (`ae2d4c82` plus the uncommitted `SaveV2.Durable.cs` change).
