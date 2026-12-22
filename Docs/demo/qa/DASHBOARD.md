# Kesar PC demo: release dashboard (independent QA)

Written by the independent release QA helper. It checks the work and builds nothing.

**State on 2026-12-22 at 14:20 IST (refresh 3: six statuses; earlier 13:58, 14:10 and 14:15).** HEAD is `a9ca8911`. There are still no FP1.5 results. Ishaan's second round of decisions is in `6ac204af` (DECISIONS.md, 2026-12-22).
The backup is in `8fdacc14`. Since 14:10 the main session's uncommitted work also touches `KesarPlayer.cs` and `KesarWorld.cs`. There are still no FP1.5 results.
- **Code:** HEAD is `586b3b0b`. The main session has **uncommitted** FP1.5 and credit work: a new `Assets/Scripts/Runtime/KesarCredits.cs`, and changes in
  `KesarSave.cs`, `KesarSaveStage.cs`, `SaveV2.cs`, `SaveV2.Durable.cs`, `FPSKitKesarSaveTest.cs` and `Tools/Cloud/remote/kesar-save.sh`. There are no new FP1.5 result files
  (`Build/Kesar/kesar-save-game.txt` is missing, and so is `Docs/FP15_REPORT.md`).
- **Helpers, read at 14:06 IST:**
  - jobs: `b164fe56`, files from 13:57-13:58.
  - release: `ebbbf7dd` + `2080e9d1`, files from 13:58-14:02.
  - audio: `586b3b0b`, files from 14:02-14:04; the 37 WAVs are local only.

## How to read this (six statuses, Ishaan 2026-12-22)

- **PASS:** there is a recorded passing result for the current code. Name the commit and the check.
- **FAIL:** a test or measurement ran and failed. A genuine bug, with evidence. Rows 10, 15 and 16 failed on the newest code that has results (`ea13a8ac` / `Linux-fp14b1`). Nothing since was meant to fix them, so they stay FAIL until a re-run passes.
- **NOT BUILT:** the feature or the release configuration is not implemented yet. This is never a failed test. A design document never makes a row more than NOT BUILT.
- **UNTESTED:** implemented, committed or not, but no result exists for the current code.
- **BLOCKED:** waits on something outside the build work, such as a decision by Ishaan, a licence confirmation or an authorised upload.
- **DEFERRED:** moved after 31 December by Ishaan. Not counted against the demo.
- **Stage** means the lowest stage the item has to reach. **WD** = working demo. **RC** = release candidate (a non-development build, every RC item PASS). **PUB** = public.
  Only Ishaan publishes. Today there is **no working demo, no release candidate and no public build.** The newest build is `Build/Kesar/Linux-fp14b1`
  (Development, FP1.4b code).
- **Regression note:** `ae2d4c82` and the uncommitted work change `KesarPlayer`, `KesarBuildings`, `KesarPeople`, `KesarWorld` and the save. Every earlier walk,
  door or contact result is for older code.

## Dashboard

| # | Item | Status | Stage | Evidence | What turns it PASS |
|---|---|---|---|---|---|
| 1 | Delivery job completeness (3 essential, 2 optional) | **NOT BUILT** | WD | The design is now revised to LIFE-008 (`b164fe56`): E at an interaction point with `at`, `floor_y` and `facing_deg`, plus a saved once-only payment. There is no job runtime code. Only the credit owner exists, uncommitted (`KesarCredits.cs`). LIFE-008 is at `implementation: none`. | Job system built; TEST_PLAN J/Q/E pass in the built game; played once in a working demo |
| 2 | Save and continue (place, facing, doors) | **UNTESTED** | WD | `ae2d4c82` ("NOT YET TESTED") plus uncommitted changes to the save and to its checks. No result from `VerifyKesarSave` or `kesar-save.sh`. | Both pass on **committed** code (the commit and job id named), then Ishaan's FP1.5 play-test |
| 3 | Duplicate payment prevention | **UNTESTED** (the owner is built; the delivery that pays is NOT BUILT) | WD | `KesarCredits.cs` (uncommitted) says every payment is a ledger transaction with the delivery's id, the ledger refuses an id it already has, and the ledger, job and place are written in one save. That is the right design for ECON-004. It has not run, and there is no delivery to pay yet. | TEST_PLAN P-01..P-05 and K-01 with SIGKILL around a payment |
| 4 | Money isolation (credits never touch `Wallet` or the main save) | **UNTESTED** | WD | `KesarCredits` claims to keep credits in Kesar's save only. KS-MAIN-GAME in `kesar-save.sh` plants `Wallet.Balance=4321` and checksums it; not run. KW-02 does not look for `Wallet`. The shared PlayerPrefs risk is still open (`PRIVACY.md`). | KS-MAIN-GAME with credits; TEST_PLAN M-01..M-05 (M-04/M-05: the demo-branded build leaves the main game's saves and PlayerPrefs untouched) |
| 5 | Door function | **UNTESTED** | WD | Passed before FP1.5 (KW-07: 800 buildings; 229 bazaar doors, `f3daa8e8`). The door path has changed since (`KesarPlayer.Use` → `KesarSave.DoorUsed`). | `VerifyKesarWalk` + kesar-save.sh `doors` on current code |
| 6 | Destination marker and HUD parcel | **NOT BUILT** | WD | Design only. | TEST_PLAN H-01..H-04 |
| 7 | No delivery through walls, from another floor, or at the wrong entrance | **NOT BUILT** | WD | The design now meets the rule on paper: an interaction point per entrance, floor height, facing, clear line (`jobs.json`, `DEMO_JOBS.md` at 13:58). The plot rule is gone. Nothing is built. | TEST_PLAN E-01..E-08 at the 4 real placements |
| 8 | E delivery vs E door | **NOT BUILT** | WD | The design settles it: at a job point the job prompt replaces the door prompt (`STORE_PAGE.md` lines 59-61). `KesarPlayer.cs:67` still toggles the aimed door. | TEST_PLAN E-09..E-11 |
| 9 | NPC collision and navigation | **UNTESTED** (PASS with known problems on `ea13a8ac`) | WD | FP1.4b stage 1 accepted: 0 cm overlap, 493 runs. KW-03 still occurs now and then. | `VerifyKesarContact` + `VerifyKesarWalk` on current code |
| 10 | Narrow-lane block KC-15 | **FAIL** | PUB | 1 of 17 runs, held 35.6 s against a 3 s limit (`FP14B_STAGE1_REPORT.md`). | His decision: **one** focused fix attempt, collision on, test never weakened. Then KC-15 plus TEST_PLAN L-01..L-05 (recovery by stepping back, turning round, carrying on forward). If it is still unresolved: L-06 (no essential route uses the lane) passes, and the residual risk goes to him |
| 11 | Audio and asset licences | **BLOCKED** | RC | Better than at 13:58: the voice clips are traced to OpenGameArt CC0. `CREDITS.txt` no longer claims every sound as own work. The audio helper checked the 13 Freesound IDs it uses as CC0 on 2026-12-22 (`Docs/demo/audio/AUDIO.md`, `manifest.json`); the release helper spot-checked 4 (B10). **Correction (his, `6ac204af`): Survivalist supplies the animation clips Kesar's citizens use and must stay.** `LICENCE_AUDIT.md` B5 and `PUBLISH_CHECKLIST.md` §1.7/§2.3 still say the build may drop it. That must be corrected by the release helper (QA does not edit their files). Its licence still has to be confirmed. Packs may be excluded only after a `Resources` dependency check (TEST_PLAN X-01). Still open: Survivalist provenance, the AI disclosure (B4), the untracked `Art/Library/Roofing`/`Rust`/new decals, the **B9 remote-control server DLLs**, and the trace of the final build. | Ishaan's B4/B5 answers; B9 removed; audit re-run on the final build; `LICENSES.md` row for the demo audio |
| 12 | Windows readiness | **NOT BUILT** | RC | Never built. `FPSKitKesarMain.cs:240` builds `StandaloneLinux64` only, with `BuildOptions.Development` only. **Windows Build Support (Mono) is not installed** on the laptop's Unity 6000.6.0f1: `PlaybackEngines` has only Android, Linux and WebGL. The Studio install scripts add only Android, so the Studio almost certainly lacks it too. Hub id `windows-mono`: a 377 MB download, 754 MB installed. The pattern to follow is `Tools/Cloud/remote/install-android.sh`. From Linux only Mono works, because IL2CPP for Windows needs a Windows host. | Non-development Windows build; TEST_PLAN R and C-03 on a real Windows PC. **Never described as tested until a person has played it on Windows** (his rule); his testing availability is to be confirmed |
| 13 | Linux readiness | **NOT BUILT** (release build) | RC | Development build only (`boot.config` Listen + Studio IPs; debug folders). Bloom/DoF shaders are stripped. | Non-development build; `smoke-linux.sh` PASS; clean unzip |
| 14 | Google Play Games on PC by 31 December | **DEFERRED** | not on the 31 Dec path | `PLATFORM_READINESS.md` (13:58): "cannot be done by 31 December 2026, by either route". The native-PC onboarding and certificate take longer than 9 days, and review takes up to 7 days. The Android route needs an APK/AAB ("No APK"). The checklist exists, so the item is *prepared* as asked. | **Deferred by Ishaan** (`6ac204af`): research only; publication and SDK work after 31 December unless he approves separately. Not counted against itch.io |
| 15 | Performance (by tier) | **FAIL** (budgets) — frame rate UNTESTED | RC | No laptop frame-rate result. CPU with 24 people is +0.21 ms against a 0.15 ms limit. High's worst case is 1,507,968 of 1,500,000 triangles. | TEST_PLAN R-08 on the release build |
| 16 | Missing references / errors in build logs | **FAIL** | RC | Bloom (17x) and GaussianDepthOfField (2x) are "stripped" in the player log (`STATUS.md`). | TEST_PLAN R-07: 0 errors |
| 17 | Developer tools and review keys disabled | **NOT BUILT** (release configuration) | RC | `WorldSettings.json:32` has `"review_tools": true`, and the build is Development. **B9:** `com.unity.pipeline` (an `HttpListener` server on ports 7900-7999 in a Player, when configured) and `MCPForUnity.Runtime.dll` ship in `Kesar_Data/Managed`. | `review_tools:false`, Development off, both packages excluded from the player; TEST_PLAN D-01..D-04 |
| 18 | Developer counters off the player's screen | **NOT BUILT** (release configuration) | RC | The F3 plate is on by default and the "Development Build" watermark shows (B2). | Same as 17, plus a clean screenshot |
| 19 | Offline operation | **NOT BUILT** (release build; the dev build's traffic is a known cause) | RC | A UDP multicast to `225.0.0.222:54997` (B1). Engine diagnostics are on. A possible local HTTP listener (B9). No traffic capture yet. | TEST_PLAN O-01..O-04, including "no listening socket" |
| 20 | Clean installation on an empty save | **UNTESTED** | RC | Only `kesar-save.sh` `fresh` on the Studio. | TEST_PLAN C-01..C-04 |
| 21 | Complete playthrough | **NOT BUILT** | WD | Title, jobs, chai and ending are design only. | TEST_PLAN F-01, F-02 |
| 22 | Quit/continue at every step of each essential job | **NOT BUILT** | WD | Depends on rows 1-3. The harness pattern exists, but there are no job steps yet. | TEST_PLAN Q-01..Q-10 ×3 jobs, K-01 |
| 23 | Remaining release blockers | summary (not counted) | PUB | The list below. | Every RC row PASS or a recorded decision from Ishaan |
| 24a | Independent backup uploaded (private Google Drive) | **PASS** (his confirmation) | WD | Ishaan 2026-12-22: uploaded the whole `kesar-transfer-2026-12-22` folder to his private Google Drive. Evidence is his own confirmation; no session touched the upload. Local backups kept; not to be uploaded again. USB copy later. | His confirmation (done) |
| 24b | Local backup package integrity | **PASS** | WD | `~/Backups/kesar-transfer-2026-12-22`: `sha256sum -c PACKAGE.sha256` OK and all 1,437 unpacked files OK against `SHA256SUMS`, run from another directory (coordinator, 2026-12-22); Codex independently verified all nine package checksums, every file passed (reported by Ishaan). Original `~/Backups/kesar-local-2026-12-22` untouched (its own checksums match). | Checksums pass (done) |
| 24c | Remote (Google Drive) copy integrity | **UNTESTED** (verification pending) | WD | Not yet checked: needs the Drive copy downloaded elsewhere and `sha256sum -c PACKAGE.sha256` run on it (or Drive's per-file SHA-256 compared with `PACKAGE.sha256`). | All nine package checksums match on the remote copy |
| 24d | Binaries that GitHub LFS cannot accept | **BLOCKED** | WD | GitHub refused a push: the repository's LFS budget is exceeded. His decision: no LFS purchase, no history rewrite, no change to LFS tracking. Code and docs push normally. New laptop-only essential files go into incremental backups (`Tools/backup-untracked.sh`, `~/Backups/kesar-incr-*`). | Each new essential binary is in a checksummed incremental backup; independent copy of each increment when he chooses |
| 25 | Demo branding "KESAR — First Shift" (provisional) without changing companyName/productName/save locations | **NOT BUILT** | RC | His decision `6ac204af`. The window title and save folder still read `Mini_FPS_Shooting_Game` / `DefaultCompany` (B6). The rule never to change those stays. | A demo-only title and display, with `ProjectSettings` companyName/productName unchanged in git (TEST_PLAN B-01..B-03, M-04, M-05) |
| 26 | Demo audio behind settings, kept for his listening review | **NOT BUILT** (integration; the 37 files exist) | WD | 37 WAVs in `Docs/demo/audio/` (local, in the backup), listening page `listen.html`. Not in `Assets/`, no setting yet. **Quality approval is his alone:** QA never marks it PASS for quality. | Integration behind a setting (TEST_PLAN A-01..A-03); his listening verdict recorded in DECISIONS |
| 27 | NPC-007 passers-by memory | **DEFERRED** | — | Ishaan: after 31 December. | — |
| 28 | FP1.4b stage 2 (stumbles, falls, reactions) | **DEFERRED** | — | `RELEASE_CHECKLIST.md` "Deferred". | — |
| 29 | Animation polish | **DEFERRED** | — | PROTOTYPE-006: no animation polish. | — |
| 30 | Android / APK | **DEFERRED** | — | "No APK" (his instructions). | — |

**Counts (14:35, six statuses, 32 counted rows; row 23 is the summary): PASS 2, FAIL 3, NOT BUILT 13, UNTESTED 7, BLOCKED 2, DEFERRED 5.** Change at 14:35: row 24 split into 24a-24d after Ishaan's Drive upload (coordinator edit).

**Earlier counts (14:20, 29 rows): PASS 0, FAIL 3, NOT BUILT 13, UNTESTED 6, BLOCKED 2, DEFERRED 5.**
- FAIL: rows 10 (KC-15), 15 (performance budgets) and 16 (stripped shaders in the player log).
- NOT BUILT: rows 1, 6, 7, 8, 12, 13, 17, 18, 19, 21, 22, 25 and 26.
- UNTESTED: rows 2, 3, 4, 5, 9 and 20.
- BLOCKED: rows 11 and 24.
- DEFERRED: rows 14, 27, 28, 29 and 30.
The evidence and the acceptance requirements are unchanged; only the statuses are reclassified.

**Older counts (14:15, before reclassification): PASS 0, FAIL 18, UNTESTED 6, BLOCKED 2** (26 items). Rows with two states are counted by the worse one, except that an existing owner whose
check has not run counts as UNTESTED (rows 3, 4).
**Since 14:10:** rows 25 (branding, FAIL) and 26 (audio integration, counted as FAIL) were added. Row 24 is narrowed to the independent copy. Row 14 is deferred by Ishaan. **Since 13:58:**
- Duplicate payment and money isolation moved from FAIL to UNTESTED, because the credit owner now exists, uncommitted.
- Google Play moved from BLOCKED to FAIL, because research shows it is not possible by 31 December.
- The LFS row was added as BLOCKED.

## Release blockers (in priority order)

1. **FP1.5 save untested and uncommitted** (row 2). Payment and continue both rest on it.
2. **Delivery jobs, marker, HUD, chai, ending and title not built** (rows 1, 6, 7, 8, 21, 22).
3. **New binaries cannot be pushed** (row 24d): the LFS budget is not being raised (his decision); they go into checksummed incremental backups. The 1.1 GB backup of 2026-12-22 is now on his private Google Drive (24a); remote integrity still to verify (24c).
4. **No release build path** (rows 12, 13, 17, 18, 19): Development hard-coded, Linux only, review tools on, diagnostics on, a UDP multicast, and the **B9 command-server DLLs in the player**.
5. **KC-15** (row 10).
6. **Windows never built or run**, and no Windows PC is named (row 12).
7. Stripped post-processing shaders (row 16).
8. Licences: confirm Survivalist's licence (it stays; B5 must be corrected), the AI disclosure (B4), untracked art, the final-build trace (row 11).
9. No traffic capture, so `PRIVACY.md` cannot be published (row 19).
10. No laptop frame-rate measurement (row 15).
11. Window title and save folder `Mini_FPS_Shooting_Game` / `DefaultCompany` (B6): Ishaan's decision.
12. Walk, contact and doors not re-verified on the current code (rows 5, 9).
13. The demo audio is not in the game yet. It lives in `Docs/demo/audio/`, outside `Assets/`, and has no import settings or integration.
14. The demo-audio entry is still missing from `LICENSES.md`, the line `AUDIO.md` suggests.
15. Google Play Games PC is deferred after 31 December (row 14).
16. Demo branding is not built (row 25). The demo audio is not integrated behind settings (row 26).
