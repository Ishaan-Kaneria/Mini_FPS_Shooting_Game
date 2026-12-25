# Level 1 tests: standalone C# on the laptop (Ishaan 2026-12-25)

**Tool:** `Tools/quick-tests.sh [all|<group>|<test id>]`.
- **What it compiles:** the whole production runtime (`Assets/Scripts/Runtime/*.cs`, cached by a hash of its sources), plus
  the test groups (`Assets/Scripts/Editor/QuickTestKit.cs`, `*QuickTests.cs`). It uses Unity's bundled compiler and runs on
  Unity's bundled Mono.
- **Limits it enforces:** one efficiency-core thread (`QT_CPUS`, at most two); refuses to start, or fails, at 90 C
  (`QT_STOP_AT`); a temporary folder that is removed afterwards.
- **What it records:** the revision and the count of uncommitted script files, in `Logs/quick-tests-<time>.log`. The exit
  code is non-zero on any failure, and on a filter that matches nothing.
- **No copies of game logic:** a group calls the shipping classes. The same groups run inside Unity as
  `FPSKitBatch.VerifyQuickTests` (and `VerifyKesarContactRules` = group `contact`), to compare the two.

**What a pass proves:** the logic only. It never proves Unity physics, rendering, scene integration, NavMesh, streaming or
performance. Those stay Level 2 (Studio) and Level 3 (laptop graphics, only when Ishaan schedules it).

## Measured (2026-12-25, laptop, one E-core thread)

| Step | Time |
|---|---|
| Production runtime compile, cold (340 files) | 13.7 s |
| Production runtime compile, unchanged (cache) | 0.0 s |
| Test groups compile | 0.8 s |
| Run, group `contact` (KCR-01..07, 7/7 PASS) | 0.07 s wall, 19 MB peak, CPU 58 -> 60 C |

Codex's earlier extracted run (Logs/local-KCR-standalone-101846.log): 7/7 PASS. That run compiled an extracted copy. This
tool compiles the full production file, and the results are identical.

## What can and cannot run outside Unity (probed)

- **Works:** managed engine types: Vector3, Mathf, Quaternion maths, plain C# classes.
- **Aborts Mono outright** (native engine calls; it cannot be caught):
  - `JsonUtility`, `Debug.Log`, `Time`;
  - by the same rule, PlayerPrefs, Physics, scenes, assets and components.

  The tool then exits non-zero: a FAIL, never a silent pass.
- **Consequence:** none of the 67 existing Unity `Verify*` methods runs standalone as written. All of them log through
  Debug and exit through Unity, and most load scenes, enter play mode, use physics or use JsonUtility. Pure logic must be
  reached through a group that calls only managed code.

## Audit by lane: what can become Level 1

| Area | Candidate | State |
|---|---|---|
| A vehicles | contact classification (KesarCarBrain.Touch) | **running: 7 tests** |
| A vehicles | the pedal and dead band, the clearance window, speed-limit choice (KesarCarBrain decisions, given numbers) | possible: needs the decision split from the car component (a small pure function) |
| A/E2 economy | KesarCredits ledger: refuse, charge, grant, duplicate transaction id (no native calls in the file) | likely; check its save hooks |
| E Kirana | ShopLedger pricing, tax, put-back (4 native calls in the file) | possible after isolating them |
| A world | KesarClock day length and pause arithmetic (3 Time calls) | possible if the arithmetic takes the time as an argument |
| A world | WorldGen seeds, stable ids (test uses JsonUtility to read data) | partly: the id rules yes, the JSON reading no |
| D map | walk-graph and map-graph routing | to check on lane D's branch |
| C people | schedules, household allocation | to check with lane C (its files) |
| G/LAW | damage, wanted stars, records, witness selection | not built yet: write them Level 1 first |
| Saves | serialization, migration, corruption recovery | **Unity only** today (JsonUtility); recovery logic possible if separated from the file format |

**Still needs Unity (Level 2):** compile with Unity's code generators (CompileCheck), every driving and car case (physics),
pedestrians and contact (NavMesh), arrival, streaming, scene generation, the build, the save and continue runs.

## Studio time saved

- **Per logic-only iteration:** about 5-8 minutes of Studio round (sync, editor start-up 115 s, check). Each such
  iteration now takes about 15 s locally.
- **The bigger saving** is a mistake caught before a 60-90 minute driving round, instead of after it.
- **What it does not save:** the drive rounds themselves, which are limited by real time. They stay as long as their
  routes take (about 22 minutes of driving per frame rate); running the frame rates side by side is the separate proposal.
