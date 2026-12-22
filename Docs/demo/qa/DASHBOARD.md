# Kesar PC demo: release dashboard (independent QA)

Written by the independent release QA helper. It checks the work and builds nothing.

**State on 2026-12-22 at 14:10 IST (refresh 1; the first version was at 13:58).**
- **Code:** HEAD is `586b3b0b`. The main session has **uncommitted** FP1.5 and credit work: a new `Assets/Scripts/Runtime/KesarCredits.cs`, and changes in
  `KesarSave.cs`, `KesarSaveStage.cs`, `SaveV2.cs`, `SaveV2.Durable.cs`, `FPSKitKesarSaveTest.cs` and `Tools/Cloud/remote/kesar-save.sh`. There are no new FP1.5 result files
  (`Build/Kesar/kesar-save-game.txt` is missing, and so is `Docs/FP15_REPORT.md`).
- **Helpers, read at 14:06 IST:**
  - jobs: `b164fe56`, files from 13:57-13:58.
  - release: `ebbbf7dd` + `2080e9d1`, files from 13:58-14:02.
  - audio: `586b3b0b`, files from 14:02-14:04; the 37 WAVs are local only.

## How to read this

- **PASS** means there is a recorded passing result, for the code it names. If the code has changed since, the item drops to UNTESTED.
- **FAIL** means a check failed, or the feature is required and does not exist ("not built"). A design document is never a built feature.
- **UNTESTED** means the code or setting exists (committed or not), but no recorded result covers it.
- **BLOCKED** means it cannot go forward until something else happens first: a decision, an outside limit, or another item.
- **Stage** means the lowest stage the item has to reach. **WD** = working demo. **RC** = release candidate (a non-development build, every RC item PASS). **PUB** = public.
  Only Ishaan publishes. Today there is **no working demo, no release candidate and no public build.** The newest build is `Build/Kesar/Linux-fp14b1`
  (Development, FP1.4b code).
- **Regression note:** `ae2d4c82` and the uncommitted work change `KesarPlayer`, `KesarBuildings`, `KesarPeople`, `KesarWorld` and the save. Every earlier walk,
  door or contact result is for older code.

## Dashboard

| # | Item | Status | Stage | Evidence | What turns it PASS |
|---|---|---|---|---|---|
| 1 | Delivery job completeness (3 essential, 2 optional) | **FAIL** (not built) | WD | The design is now revised to LIFE-008 (`b164fe56`): E at an interaction point with `at`, `floor_y` and `facing_deg`, plus a saved once-only payment. There is no job runtime code. Only the credit owner exists, uncommitted (`KesarCredits.cs`). LIFE-008 is at `implementation: none`. | Job system built; TEST_PLAN J/Q/E pass in the built game; played once in a working demo |
| 2 | Save and continue (place, facing, doors) | **UNTESTED** | WD | `ae2d4c82` ("NOT YET TESTED") plus uncommitted changes to the save and to its checks. No result from `VerifyKesarSave` or `kesar-save.sh`. | Both pass on **committed** code (the commit and job id named), then Ishaan's FP1.5 play-test |
| 3 | Duplicate payment prevention | **UNTESTED** (owner) / FAIL (delivery) | WD | `KesarCredits.cs` (uncommitted) says every payment is a ledger transaction with the delivery's id, the ledger refuses an id it already has, and the ledger, job and place are written in one save. That is the right design for ECON-004. It has not run, and there is no delivery to pay yet. | TEST_PLAN P-01..P-05 and K-01 with SIGKILL around a payment |
| 4 | Money isolation (credits never touch `Wallet` or the main save) | **UNTESTED** | WD | `KesarCredits` claims to keep credits in Kesar's save only. KS-MAIN-GAME in `kesar-save.sh` plants `Wallet.Balance=4321` and checksums it; not run. KW-02 does not look for `Wallet`. The shared PlayerPrefs risk is still open (`PRIVACY.md`). | KS-MAIN-GAME with credits; TEST_PLAN M-01..M-03 |
| 5 | Door function | **UNTESTED** on current code | WD | Passed before FP1.5 (KW-07: 800 buildings; 229 bazaar doors, `f3daa8e8`). The door path has changed since (`KesarPlayer.Use` → `KesarSave.DoorUsed`). | `VerifyKesarWalk` + kesar-save.sh `doors` on current code |
| 6 | Destination marker and HUD parcel | **FAIL** (not built) | WD | Design only. | TEST_PLAN H-01..H-04 |
| 7 | No delivery through walls, from another floor, or at the wrong entrance | **FAIL** (not built) | WD | The design now meets the rule on paper: an interaction point per entrance, floor height, facing, clear line (`jobs.json`, `DEMO_JOBS.md` at 13:58). The plot rule is gone. Nothing is built. | TEST_PLAN E-01..E-08 at the 4 real placements |
| 8 | E delivery vs E door | **FAIL** (not built) | WD | The design settles it: at a job point the job prompt replaces the door prompt (`STORE_PAGE.md` lines 59-61). `KesarPlayer.cs:67` still toggles the aimed door. | TEST_PLAN E-09..E-11 |
| 9 | NPC collision and navigation | **UNTESTED** on current code (PASS with known problems on `ea13a8ac`) | WD | FP1.4b stage 1 accepted: 0 cm overlap, 493 runs. KW-03 still occurs now and then. | `VerifyKesarContact` + `VerifyKesarWalk` on current code |
| 10 | Narrow-lane block KC-15 | **FAIL** | PUB | 1 of 17 runs, held 35.6 s against a 3 s limit (`FP14B_STAGE1_REPORT.md`). | KC-15 passes, or Ishaan accepts it in writing |
| 11 | Audio and asset licences | **BLOCKED** | RC | Better than at 13:58: the voice clips are traced to OpenGameArt CC0. `CREDITS.txt` no longer claims every sound as own work. The audio helper checked the 13 Freesound IDs it uses as CC0 on 2026-12-22 (`Docs/demo/audio/AUDIO.md`, `manifest.json`); the release helper spot-checked 4 (B10). Still open: Survivalist provenance (B5), the AI disclosure (B4), the untracked `Art/Library/Roofing`/`Rust`/new decals, the **B9 remote-control server DLLs**, and the trace of the final build. | Ishaan's B4/B5 answers; B9 removed; audit re-run on the final build; `LICENSES.md` row for the demo audio |
| 12 | Windows readiness | **FAIL** | RC | Never built. `FPSKitKesarMain.cs:240` builds Linux only, with `BuildOptions.Development`. | Non-development Windows build; TEST_PLAN R and C-03 on a real Windows PC |
| 13 | Linux readiness | **FAIL** | RC | Development build only (`boot.config` Listen + Studio IPs; debug folders). Bloom/DoF shaders are stripped. | Non-development build; `smoke-linux.sh` PASS; clean unzip |
| 14 | Google Play Games on PC by 31 December | **FAIL** (not possible) | not on the 31 Dec path | `PLATFORM_READINESS.md` (13:58): "cannot be done by 31 December 2026, by either route". The native-PC onboarding and certificate take longer than 9 days, and review takes up to 7 days. The Android route needs an APK/AAB ("No APK"). The checklist exists, so the item is *prepared* as asked. | Ishaan decides a later date and a route; tracked separately |
| 15 | Performance (by tier) | **FAIL** (budgets) / UNTESTED (frame rate) | RC | No laptop frame-rate result. CPU with 24 people is +0.21 ms against a 0.15 ms limit. High's worst case is 1,507,968 of 1,500,000 triangles. | TEST_PLAN R-08 on the release build |
| 16 | Missing references / errors in build logs | **FAIL** | RC | Bloom (17x) and GaussianDepthOfField (2x) are "stripped" in the player log (`STATUS.md`). | TEST_PLAN R-07: 0 errors |
| 17 | Developer tools and review keys disabled | **FAIL** | RC | `WorldSettings.json:32` has `"review_tools": true`, and the build is Development. **B9:** `com.unity.pipeline` (an `HttpListener` server on ports 7900-7999 in a Player, when configured) and `MCPForUnity.Runtime.dll` ship in `Kesar_Data/Managed`. | `review_tools:false`, Development off, both packages excluded from the player; TEST_PLAN D-01..D-04 |
| 18 | Developer counters off the player's screen | **FAIL** | RC | The F3 plate is on by default and the "Development Build" watermark shows (B2). | Same as 17, plus a clean screenshot |
| 19 | Offline operation | **FAIL** (dev build) / UNTESTED (release) | RC | A UDP multicast to `225.0.0.222:54997` (B1). Engine diagnostics are on. A possible local HTTP listener (B9). No traffic capture yet. | TEST_PLAN O-01..O-04, including "no listening socket" |
| 20 | Clean installation on an empty save | **UNTESTED** | RC | Only `kesar-save.sh` `fresh` on the Studio. | TEST_PLAN C-01..C-04 |
| 21 | Complete playthrough | **FAIL** (not built) | WD | Title, jobs, chai and ending are design only. | TEST_PLAN F-01, F-02 |
| 22 | Quit/continue at every step of each essential job | **FAIL** (not built) | WD | Depends on rows 1-3. The harness pattern exists, but there are no job steps yet. | TEST_PLAN Q-01..Q-10 ×3 jobs, K-01 |
| 23 | Remaining release blockers | **FAIL**: 15 open | PUB | The list below. | Every RC row PASS or a recorded decision from Ishaan |
| 24 | **Can the work be pushed? (Git LFS budget)** | **BLOCKED** | WD | GitHub refused a push: the repository's LFS budget is exceeded (coordinator, 2026-12-22). `.gitattributes` sends `*.wav`, `*.png` and `*.fbx` to LFS. The 37 demo WAVs are untracked; they are rebuilt from `VehicleApproval/KesarVehicles_v1/Audio_v2/`, which is **itself untracked** (0 files in git). So the sources and the results exist only on the laptop. Every later commit with a texture, screenshot, sound or model will fail to push. The Studio sync is separate and not affected, as far as the docs say. | Ishaan raises the LFS budget (or decides another home for the binaries); a backup of `Audio_v2/` and `Docs/demo/audio/*.wav` outside the laptop |

**Counts: PASS 0, FAIL 16, UNTESTED 6, BLOCKED 2** (24 items). Rows with two states are counted by the worse one, except that an existing owner whose
check has not run counts as UNTESTED (rows 3, 4).
**Since 13:58:**
- Duplicate payment and money isolation moved from FAIL to UNTESTED, because the credit owner now exists, uncommitted.
- Google Play moved from BLOCKED to FAIL, because research shows it is not possible by 31 December.
- The LFS row was added as BLOCKED.

## Release blockers (in priority order)

1. **FP1.5 save untested and uncommitted** (row 2). Payment and continue both rest on it.
2. **Delivery jobs, marker, HUD, chai, ending and title not built** (rows 1, 6, 7, 8, 21, 22).
3. **Git LFS budget exceeded** (row 24). New binaries cannot be pushed, and the demo audio and its Audio_v2 sources exist on the laptop only.
4. **No release build path** (rows 12, 13, 17, 18, 19): Development hard-coded, Linux only, review tools on, diagnostics on, a UDP multicast, and the **B9 command-server DLLs in the player**.
5. **KC-15** (row 10).
6. **Windows never built or run**, and no Windows PC is named (row 12).
7. Stripped post-processing shaders (row 16).
8. Licences: Survivalist (B5), the AI disclosure (B4), untracked art, the final-build trace (row 11).
9. No traffic capture, so `PRIVACY.md` cannot be published (row 19).
10. No laptop frame-rate measurement (row 15).
11. Window title and save folder `Mini_FPS_Shooting_Game` / `DefaultCompany` (B6): Ishaan's decision.
12. Walk, contact and doors not re-verified on the current code (rows 5, 9).
13. The demo audio is not in the game yet. It lives in `Docs/demo/audio/`, outside `Assets/`, and has no import settings or integration.
14. The demo-audio entry is still missing from `LICENSES.md`, the line `AUDIO.md` suggests.
15. Google Play Games PC is not possible by 31 December (row 14). It needs a new date from Ishaan; it does not block itch.io.
