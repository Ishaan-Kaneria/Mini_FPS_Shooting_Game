# Kesar PC demo: 10-day schedule (independent QA)

Written 2026-12-22, 13:58 IST. Target: a **release candidate** on itch.io on **31 December 2026**. Ishaan approves it and publishes it himself. Google Play Games on PC
runs in parallel and never takes a Studio slot from the itch.io path. Only one Studio job runs at a time, and the free Studio stops after about 4 h
(`STATUS.md`). That gives about 2 to 3 Studio sessions a day.

**Update 14:10 IST, 22 December:**
- **Google Play Games on PC is not possible by 31 December** (`PLATFORM_READINESS.md`). It is off this schedule entirely; Ishaan picks a later date.
- **The Git LFS budget is exceeded.** Until Ishaan decides, commits with `*.wav`, `*.png` or `*.fbx` cannot be pushed. Day 6 (audio into the game) and day 9 (screenshots, zips)
  depend on that decision, which is **due by day 5 (26 December)** along with the other decisions in `PUBLISH_CHECKLIST.md`.
- The audio helper's set is done (37 WAVs). Day 6 is integration only.
- **B9 is added to day 7:** exclude `com.unity.pipeline` and `MCPForUnity.Runtime` from the player, and prove it with D-04 and O-04.

**Update 14:20 IST, 22 December (his third instructions). These override the table below wherever they differ:**
- **Immediate priority: FP1.5 save verification.** Commit the save work, then run `VerifyKesarSave` and `kesar-save.sh all` on the Studio today.
- **Delivery work does not wait** for the branding, audio or platform decisions. The 3 essential jobs come first. The optional jobs (70/90) are dropped as soon as the schedule slips.
- **Windows preparation starts now and runs in parallel with the code, but never in parallel with another Studio job.** First install the Windows Build Support (Mono) module on the Studio (`windows-mono`, 377 MB; follow the pattern in `install-android.sh`). Second, add a Windows target and a release configuration (no Development) to `FPSKitKesarMain`. Third, make a first Windows build early (by day 4) so the problems surface early. IL2CPP for Windows is impossible from Linux, so use Mono.
- **Dates fixed by him (subject to his availability):** Windows play-test 28-29 December; release-candidate test 30 December. RC1 must therefore exist by the **evening of 27 December** (it was day 8, the 29th). The traffic audit moves to the 27th.
- Google Play PC: **DEFERRED**. Survivalist stays until its licence is confirmed or a replacement is verified.

**Update 14:15 IST, 22 December (his decisions, `6ac204af`):**
- **KC-15 gets one focused attempt**, at most one Studio round of fixes plus a re-run, on day 6. If it is still unresolved, run L-06 (routes avoid the lane) and report the risk to him. It never takes more days.
- The LFS budget is **not** raised. Code and docs keep being pushed; binaries stay local in the backup until he picks independent storage.
- Windows and Linux are both built on day 7. Windows stays "untested" until a person plays it on Windows; his availability is to be confirmed.
- Day 6 also covers the audio behind settings (A-01..A-03) and the demo branding (B-01..B-03, M-04/M-05).
- Optional jobs pay 70/90 (approved). They are still cut first.

## Day by day

| Day | Date | Main session (Studio) | Helpers / Ishaan | Must be true by the end of the day |
|---|---|---|---|---|
| 1 | Tue 22 | FP1.5: commit the `SaveV2.Durable.cs` change; run `VerifyKesarSave` and `kesar-save.sh all`; fix | Job design brought to LIFE-008 (E at the entrance); audio inventory; Google Play research | FP1.5 checks have a result (pass or fail) |
| 2 | Wed 23 | FP1.5 fixes; walk and contact regression on the current code; Linux build → **STOP 1** | Ishaan: FP1.5 play-test. Licence decisions B4-B7 | **STOP 1 passed** (below) |
| 3 | Thu 24 | Jobs core: the credit owner, job state in the save, pickup/deliver by E at the entrance, E priority, parcel HUD | Audio: the improved priority sounds | Unit checks P-01..P-05, E-01..E-11 written and passing |
| 4 | Fri 25 | Marker, job card, chai, ending, title/Continue; job steps in `kesar-save.sh` | QA: review the checks against TEST_PLAN | Q-01..Q-10 and K-01..K-03 run |
| 5 | Sat 26 | Fixes; Linux build of the essential jobs → **STOP 2**. KC-15 fix starts, if Ishaan wants it fixed | Ishaan: essential jobs play-test. All Ishaan decisions in `PUBLISH_CHECKLIST.md` §1 due | **STOP 2 passed** |
| 6 | Sun 27 | Fixes from his play-test; KC-15; audio into the game | Licence audit rows for every shipped sound | His play-test points closed or listed |
| 7 | Mon 28 | Release build settings: non-development, review tools off, diagnostics off, combat `Resources` out; **Windows target**; Bloom/DoF log issue | Traffic capture O-01/O-02 (laptop, release build; Ishaan picks the time) | Windows and Linux release builds exist |
| 8 | Tue 29 | **RC1** → full regression set + F-01; licence trace on the final build | Windows play by a person (C-03, F-03); laptop frame rate R-08 (on mains, his time) | **STOP 3 passed: RC1** |
| 9 | Wed 30 | Fixes only (no features) → RC2 if needed; zips; checksums | Ishaan: final play of the RC; store page, screenshots | An RC Ishaan has accepted |
| 10 | Thu 31 | Buffer. Nothing new | **Ishaan publishes** (Draft → Restricted test → Public) | Public on itch.io, or the reason it is not |

Optional jobs 4 and 5 are built only if STOP 2 passes by day 5 **and** nothing in the RC list is behind.

## Stop points

**STOP 1: FP1.5 play-test (end of day 2).**
- `VerifyKesarSave` and `kesar-save.sh all` pass on committed code (name the commit and the job id). That includes the kill set with the first-save change.
- `VerifyKesarWalk` and `VerifyKesarContact` rerun on the same code, with no new failures (KC-15 and KW-03 as before).
- The main game's save is byte-identical (KS-MAIN-GAME).
- Ishaan has played: quit, continue, doors, "Start from home".

**STOP 2: essential jobs play-test (end of day 5).**
- Jobs 1-3, credits, chai, ending and title are built, and data-driven from `jobs.json` (pay, price, hints).
- TEST_PLAN Q (27 cases plus Q-10), K-01..K-03, P-01..P-05, E-01..E-11, H-01..H-02 and M-01/M-02 pass in the built game.
- F-01 completes in the built game.
- The rule fields `implementation`/`testing` for ECON-004/LIFE-008 are updated by the keeper (requested, not done by QA).
- Ishaan has played the three jobs.

**STOP 3: release candidate. Moved to the evening of 27 December by his dates, so that Windows testing can run 28-29 December and RC testing on 30 December.**
- Non-development Windows and Linux builds. `review_tools:false`. Diagnostics off. D-01..D-03 pass.
- O-01/O-02 pass (loopback only), so `PRIVACY.md` is true.
- C-01..C-03, R-01..R-07 pass. R-08 is measured (P95 under 33.3 ms on Low/Medium, or reported to him).
- The licence audit has been re-run on the final build. Every shipped sound and asset has a verified source and licence. `CREDITS.txt` matches.
- KC-15 is fixed (L-01..L-05), or after the one attempt L-06 passes and the residual risk has gone to Ishaan.
- M-04/M-05 pass: the main game's saves and PlayerPrefs are untouched by the branded demo. X-01..X-03 pass.
- A person has started the Windows build on Windows.
- The dashboard shows every RC row PASS, or with a decision from Ishaan.

## Cut order if time slips (first cut first)

1. Optional job 5, then optional job 4.
2. Extra audio polish beyond the priority list (keep what already works; ship fewer, cleaner sounds).
3. The two extra hint texts (the wrong-house hint and the "collect first" hint become one generic line).
4. Demo-complete screen extras (time played, chai count): keep the title and the Quit/Continue buttons.
5. Google Play Games on PC preparation: already off the 31 December path (not possible by then, `PLATFORM_READINESS.md`).
6. Windows as a *tested* platform: ship Linux first. Add Windows only once a person has run it, or mark it "untested" on the page (Ishaan's call).
7. **Never cut:** the Q, K, P, E and M tests, the release-build settings (D), offline (O), the licence re-audit, or Ishaan's own play of the RC.
   If even these do not fit, the date moves. The checks are never skipped.
