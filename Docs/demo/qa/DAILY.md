# Kesar PC demo: daily QA report

The newest entry is on top. Each entry names the time the helpers' files were read, because they may still be changing.

---

## 2026-12-22, daily summary (14:20 IST; format set by Ishaan)

Read at 14:17 IST. HEAD is `a9ca8911`. There are no FP1.5 results and no main-session code commits since `ae2d4c82`. The save and credit work is still uncommitted.

### Features implemented
- FP1.5 save code: place, facing, doors, damage handling, kill-safe writes (`ae2d4c82`, plus uncommitted changes).
- The demo credit owner `KesarCredits`: a once-only ledger keyed by delivery id (uncommitted).
- Not gameplay: job design (LIFE-008), release pack, 37 demo sounds plus listening page, verified backup and transfer copy, QA plan.

### Features verified
- None on the current code.
- Last verified on older code (`ea13a8ac`): solid NPC contact (FP1.4b stage 1, accepted with known problems); doors and walk (KW-07).

### Actual bugs (FAIL only)
1. **KC-15 narrow-lane block:** 1 of 17 runs, held 35.6 s against a 3 s limit (`VerifyKesarContact`, `FP14B_STAGE1_REPORT.md`).
2. **Performance budgets over:**
   - 24 people cost +0.21 ms of processor time against a 0.15 ms limit.
   - High's worst case is 1,507,968 triangles against 1,500,000 (`FP14B_STAGE1_REPORT.md`).
3. **Stripped post-processing shaders:** Bloom (17x) and GaussianDepthOfField (2x) in the `Linux-fp14b1` player log (`STATUS.md` known issues).

### Unimplemented features (NOT BUILT)
- Delivery jobs, the E delivery point (walls, floor, entrance), E priority over doors, HUD parcel and marker, chai, the ending, the title and Continue.
- Quit/continue at the job steps.
- Release configuration: no Development build, review tools off, counters off, offline release build.
- Windows build and Linux release build.
- Demo branding.
- Audio integration behind settings.

### Release blockers
1. FP1.5 is untested (everything depends on it).
2. The delivery system is not built.
3. The **Windows module is missing** on the laptop and almost certainly on the Studio. `FPSKitKesarMain` builds Linux Development only.
4. KC-15: one fix attempt, then the route fallback (L-06) and his risk decision.
5. Release-build safety: Development, review tools, diagnostics, the B9 DLLs, the multicast. Then the measured traffic audit.
6. Licences: Survivalist confirmation, AI disclosure, the trace of the final build (BLOCKED on him).
7. The backup is not independent: the Drive upload waits for his authorisation (BLOCKED).
8. Stripped shaders in the log.

### Remaining estimated hours
About **75 h** of session work (range 58-98). That is the 72 h of 14:15 plus about 3 h for the Windows module, the release configuration and an earlier first Windows build. Studio wall time is about 35-45 h, at one job at a time.

RC1 now has to exist by 27 December, two days earlier than planned. That leaves about **5.5 working days** (22-27 December) for about 60 of those hours. The schedule is **tight**, and the optional jobs are the first cut.

### Critical work that cannot run in parallel
One Studio job at a time, in this order:
1. **FP1.5 verification** (today).
2. **Essential jobs** (built and checked: Q, K, P, E, H, M).
3. **Release build** (Windows and Linux, non-development; the Windows module installed in a free Studio slot before this).
4. **Traffic audit** (laptop, his time, 27 December).
5. **Windows test** (Ishaan, 28-29 December).
6. **RC test** (Ishaan, 30 December).

KC-15's one attempt and the audio and branding integration must fit into Studio gaps around steps 2 and 3. They never delay FP1.5 or the jobs.

### Decisions requiring Ishaan's attention
1. Authorise the upload of `~/Backups/kesar-transfer-2026-12-22` to his private Google Drive. The USB copy comes later.
2. Confirm his availability on 28-29 December (Windows PC) and 30 December (RC).
3. Confirm the title "KESAR — First Shift".
4. Confirm the Survivalist licence (his Asset Store account), or approve looking for a replacement.
5. The wording of the AI disclosure.
6. After the one KC-15 attempt: accept the residual risk or not.

---

## 2026-12-22, update at 14:15 IST (his second round of decisions)

I read `6ac204af` (DECISIONS), `8fdacc14` (backup) and `Docs/demo/backup/UNTRACKED_INVENTORY.md`. The main session still has no commits and no FP1.5 results; its uncommitted work now also
touches `KesarPlayer.cs` and `KesarWorld.cs`. From now on I report in these categories:

- **Completed** (exists, no check needed):
  - The job design (LIFE-008).
  - The release pack, including platform readiness.
  - 37 demo sounds plus the listening page.
  - The inventory and backup of laptop-only files: 1,437 files, 1.1 GB, SHA-256 verified by a test restore.
  - His decisions recorded.
  - QA files.
- **Tested (PASS on current code):** nothing.
- **Untested:**
  - The FP1.5 save (uncommitted changes).
  - `KesarCredits` (once-only ledger, uncommitted).
  - Money isolation.
  - Doors, NPC contact and walk on the current code.
  - Clean installation.
- **Failed** (a check failed, or a required feature is not built):
  - KC-15.
  - Delivery jobs, the marker and HUD, the E priority, the ending.
  - Release builds (Windows, Linux).
  - Developer tools and counters.
  - The offline measurement on the dev build.
  - The log errors.
  - Performance budgets.
  - Demo branding.
  - Audio integration.
- **Blocked:**
  - Licences: Survivalist confirmation, AI disclosure, final-build trace, B9.
  - An independent copy of the laptop-only files: the backup is on the same disk.

### Changes from his decisions

1. **LFS:** no purchase. The backup exists but is not independent. Decision for him: which independent storage, for example an external drive or the Studio's disk (it is a free machine that stops; not a backup on its own). Any cloud drive needs his approval.
2. **Audio:** quality approval is his alone. QA will never mark audio quality PASS. Tests A-01..A-03 were added, covering the setting, every cue playing, and checksums so nothing is silently regenerated.
3. **KC-15:** one attempt, never weakened. Tests L-01..L-06 were added, covering step back, turn round, carry on forward, all speeds and frame rates, plus the route-avoidance fallback.
4. **Windows:** never "tested" until played on Windows. Added to dashboard row 12.
5. **Google Play PC:** deferred after 31 December; research only. Off the critical path.
6. **Branding "KESAR — First Shift"** (provisional): tests B-01..B-03 and M-04/M-05 were added. The branded build must leave the main game's saves and PlayerPrefs byte-identical, and companyName/productName stay unchanged.
7. **Optional jobs 70/90:** approved. Finding 8 of 13:58 is closed.
8. **Release safety:** tests X-01..X-03 were added (the Resources dependency check before excluding packs, citizens animate, re-audit of the actual final build). **Correction needed:** Survivalist supplies the citizens' animation clips and must stay, but
   `LICENCE_AUDIT.md` B5 and `PUBLISH_CHECKLIST.md` §1.7 and §2.3 still say the build may drop it. The release helper must correct them; QA does not edit their files.

### Hours and confidence

- About **72 h** of session work (55-95). KC-15 is now capped at about 4-6 h. Branding adds about 2-3 h and the audio setting about 1-2 h.
- **Confidence:** itch.io Linux RC **medium**. Windows tested **low-medium**, depending on his availability. Google Play deferred, so not applicable.
- Everything still hinges on FP1.5 passing soon. As of 14:15 it has not been committed or run.

### Decisions still needed from Ishaan

- Independent storage for the 1.1 GB backup.
- His Windows testing availability.
- Final confirmation of the title.
- Survivalist licence confirmation (his Asset Store account).
- The AI disclosure.
- His release-candidate play time.

---

## 2026-12-22, update at 14:10 IST

Read at 14:06 IST.
- **Git:** HEAD is `586b3b0b`. The new commits since 13:58 are all helpers: `b164fe56` jobs, `ebbbf7dd` + `2080e9d1` release, `586b3b0b` audio.
- **Main session:** no new commits, and no FP1.5 results (`Build/Kesar/kesar-save-game.txt` and `Docs/FP15_REPORT.md` are missing). Its work is **uncommitted**:
  `KesarCredits.cs` (new), save and test changes, and a `STATUS.md` goal line.

### Completed since 13:58 (documents, not gameplay)

- **Job design brought to LIFE-008.** Each job now has an interaction point with a position, a floor height and the facing into the building. The design asks for a clear line, uses
  E, and saves a once-only payment record. The plot rule is gone. Findings 1 and 3 of the first entry are **resolved on paper**.
- **Store page follows LIFE-008.** E collects and delivers, and the job prompt replaces the door prompt at a job point. Finding 2 is resolved.
- **Credits and the audit no longer claim every sound as own work**, and the voice clips are traced to OpenGameArt CC0. Findings 4 and 6 are resolved.
- **`PLATFORM_READINESS.md`:** Google Play Games on PC is **not possible by 31 December** by either route. The itch.io path is clear. Finding 7 is resolved.
- **Audio done as asked:** 37 WAVs (18.78 MB) built from Audio v2, with only the missing sounds new. They come with an inventory, a listening page and a per-file manifest. The 13 Freesound
  IDs they use were checked CC0 on 2026-12-22. Finding 5 is resolved.
- **Main session (uncommitted, untested):** `KesarCredits` is a single owner with a ledger keyed by the delivery id. The ledger, the job and the place are written in one save. That matches ECON-004
  and TEST_PLAN P-04 by design.

### New risks and blockers

1. **Git LFS budget exceeded.** GitHub refuses pushes with LFS files (`*.wav`, `*.png`, `*.fbx` per `.gitattributes`). The 37 WAVs are local only. They rebuild from
   `VehicleApproval/KesarVehicles_v1/Audio_v2/`, which is **not in git at all**, so the sources and results exist on one laptop only. Every coming stage with
   a texture, screenshot, sound or model is affected, and that includes the store screenshots if they are ever committed. Proposed for Ishaan: raise the budget, or choose another home for binaries.
   Until then, a copy of `Audio_v2/` and `Docs/demo/audio/*.wav` should go to the Studio or a drive (Ishaan's call, no external upload without him).
2. **B9: a command server in the player.** `com.unity.pipeline` (experimental; an `HttpListener` on ports 7900-7999 when a config is baked) and `MCPForUnity.Runtime.dll`
   ship in `Kesar_Data/Managed`. No config was found, so it is probably inactive. It still has to be excluded from the release build, and that has to be proven (new TEST_PLAN D-04, O-04).
3. The demo audio is not in `Assets/` yet, so it has no import settings, no compression and no hookup. That is integration work for the main session, about 4-8 h, already counted.

### Remaining work, blockers, hours

Remaining work and the critical blockers are as at 13:58, plus the LFS budget and B9 above. The whole of Google Play now falls outside 31 December.
The estimate is still about **70 h** (55-95) of session work. The audio helper's work is done, but B9 and the LFS workaround add about 2-4 h. Google Play work leaves the 31 December path, which saves about 0-2 h.

### Decisions needed from Ishaan (new or changed)

1. **Git LFS:** raise the GitHub LFS budget (it costs money: his account and his decision), or say where binaries go until then. This blocks pushing every reviewed stage
   that contains art or sound.
2. **Google Play Games on PC:** accept "not by 31 December" and pick a later target and route. Native Windows needs Google onboarding; the Android route conflicts with "No APK".
3. Still open from 13:58: KC-15 fix or accept; who plays Windows; window title / save folder (B6); licence confirmations (B4, B5); his RC play time.
   Decision 6 of 13:58 (audio direction) is **settled**: Audio v2 is reused.

### Confidence in meeting 31 December

- **itch.io Linux release candidate: medium** (unchanged). The helpers' paperwork is now in good shape. All the risk sits in the untested save and the unbuilt jobs.
- **itch.io Windows, tested: low-medium** (unchanged).
- **Google Play Games on PC by 31 December: none.** The research says it is not possible.
- **Pushing reviewed stages as instructed: blocked** until the LFS decision. This does not stop building or testing, since the Studio is synced from the laptop.

---

## 2026-12-22 (day 1 of 10), 13:58 IST

Read at 13:55 IST: `Docs/demo/jobs/*` (13:50), `Docs/demo/release/*` (13:54) and `Docs/demo/audio/make_demo_audio.py` (13:48, the only audio file). The code
is at HEAD `05bef8ce`, plus an uncommitted change to `SaveV2.Durable.cs`. Builds: newest `Build/Kesar/Linux-fp14b1` (a Development build, FP1.4b code).

### Completed work (proven)

- FP1.4 and FP1.4b stage 1 accepted with known problems (`ea13a8ac`, `15f3014c`). The results are for the code before FP1.5.
- FP1.5 save code written and compiling (`ae2d4c82`). **Not tested.**
- Demo rules approved: PROTOTYPE-006, ECON-004 and LIFE-008 (`05bef8ce`). All three are at `implementation: none, testing: none`.
- Helpers: the job design (`640669e1`), the licence audit, the publish checklist, the store page draft, the privacy draft and the credits draft (uncommitted, 13:54).
- QA: dashboard, test plan and schedule (this folder).

**Gameplay counts as done only once it has a check result. Today none of the demo gameplay exists.**

### Remaining work

FP1.5 Studio runs and fixes. The whole delivery system: credits, job state in the save, pickup and delivery by E at the entrance, the E priority,
the HUD parcel, the marker, chai, ending, title and Continue. The job steps in `kesar-save.sh`. KC-15. Audio integration. A release build (non-development, the review tools
off, diagnostics off, a Windows target). Traffic capture. Licence re-audit. A Windows play. A laptop frame rate check. Google Play research (parallel).

### Critical blockers

1. FP1.5 untested. Everything about continue and payment rests on it.
2. Delivery jobs not built (8 dashboard rows).
3. The job design and the store page still describe the **rejected plot rule** (below).
4. No release build path: `FPSKitKesarMain.cs:240` is Linux-only with `BuildOptions.Development`, and `WorldSettings.json` has `review_tools: true`.
5. KC-15 (must fix before public, or Ishaan accepts it).

### Estimated hours remaining

About **70 h of session work** (range 55-95 h), plus about **30-40 h of Studio wall time**, at one job at a time.

How I estimated it: I took the size of comparable stages in git and added a margin for the re-runs. FP1.5 took about 1.1k lines in one commit, and its first Studio round has not run yet. FP1.4b stage 1 needed two fix rounds.

- FP1.5 verify + fixes: 6-10 h.
- Jobs, credits, HUD, marker, chai, ending, title: 20-30 h.
- Job checks in the editor and the built game (Q, K, P, E, H, M): 10-15 h.
- KC-15: 4-10 h. The uncertainty is high, because the contact work already used its two rounds.
- Release builds, Windows, the log issue: 6-10 h.
- Audio integration: 4-8 h.
- Licence, traffic, clean install: 4-6 h.
- RC regression and fixes: 6-10 h.

The Studio's 4 h stop and the queueing are the real limit. About 2-3 Studio rounds fit in a day, and that leaves roughly 20 rounds before the 29th.

### Decisions needed from Ishaan

1. **KC-15:** fix it before the demo (which costs 1-2 days of the buffer), or accept it as a listed known problem for the demo.
2. **Windows:** who runs the Windows build on a Windows PC by 29 December? If nobody can, does Windows ship marked "untested", or Linux only?
3. **Window title and save folder** `Mini_FPS_Shooting_Game` / `DefaultCompany` (`LICENCE_AUDIT.md` B6): keep them, or a demo-only override through the rules keeper.
4. **Licences:** confirm Survivalist and Low Poly Shooter Pack are in your Asset Store account, or let the build drop them. Tick the AI disclosure. Confirm Unity Personal.
5. **Google Play Games on PC vs "No APK":** the Android route needs an APK or AAB. Is the Android route excluded outright? Then only the native-PC route is studied, and it probably needs Google's SDK and programme approval. Is "prepared in parallel" enough for 31 December, meaning a readiness checklist and no submission?
6. **Audio:** confirm that the audio helper must build on Audio_v2 (218 WAV, Freesound-based) rather than the from-scratch synthesis script now in `Docs/demo/audio/`. Confirm too that Freesound CC0 sources are acceptable, once each ID is checked.
7. Who plays the release candidate on the 29th-30th, and at what time: the laptop runs need your chosen time and mains power.

### Confidence in meeting 31 December

- **itch.io Linux release candidate: medium.** The plan fits with about a day of buffer. It holds only if FP1.5 passes in about two rounds, and only if KC-15 is accepted or fixed quickly.
- **itch.io Windows, tested: low-medium.** There is no build path yet and no Windows machine has been named.
- **Google Play Games on PC listed by 31 December: low.** Research is not done yet, and it conflicts with "No APK", the offline rule and the rule against new SDKs. Developer-account and review lead times are outside our control.

### Consistency findings between the helpers' documents

1. **The job design uses the rejected plot rule.** `jobs.json` `arrive_rule` says "feet on the plot (`PlotDistance == 0`) for 1 s". `DEMO_JOBS.md` says the same, and has the chai bought "on its plot".
   Ishaan's instruction and LIFE-008 require E at the entrance, on the same floor, with no walls, and no conflict with doors. The design needs a revision before it is built.
2. **The store page contradicts LIFE-008.** `STORE_PAGE.md` Controls says "Deliveries need no key: step through the shop's or house's door ... and wait a second".
   It must say E. Its controls table also marks Space (jump) and Ctrl/C (crouch) "to confirm", and E as door-only.
3. **The job design's text conflicts with E for doors.** `DEMO_JOBS.md` has chai bought "with no door in aim, E buys one". That is an ad hoc priority. The rule wants one documented priority for every E action (TEST_PLAN E-09).
4. **Audio vs the licence audit.** `LICENCE_AUDIT.md` lists "Demo audio (new): generated, own work". `CREDITS.txt` says sounds were "made for this game". Ishaan has asked
   for Audio_v2 to be reused, and Audio_v2 is built from 41 Freesound sources (`Audio_v2/Sources.md`, "listed as CC0", each ID still to verify) plus Audio v1 synthetic layers.
   If Audio_v2 sounds ship, the audit and credits must change. Freesound CC0 needs no credit, but "made for this game" would then be wrong.
5. **The audio helper's direction.** `make_demo_audio.py` synthesises the whole set from scratch ("No recordings, samples or downloads"). That goes against "Do not regenerate an
   entire sound library from scratch; reuse and improve Audio_v2". It may have been written before that instruction. The inventory comes first.
6. **A doubtful attribution.** `Audio_v3/LICENSES.md` credits `Assets/Audio/SFX/Voice/human_*` (voices) to a "Free Firearm Sound Library / OpenGameArt", which is implausible. Check it, and keep it out of the demo
   (the demo has no combat, so it should not ship anyway).
7. **The licence audit leaves things out.** It does not cover Google Play Games PC. Ishaan asked for platform-by-platform readiness. It also does not list the Audio_v2 or
   `Assets/Audio/SFX/Recorded` sounds, even though `Resources` may pull them in. That is to be checked on the final build trace.
8. **The design is consistent with the rules on money:** pays 40/50/60 = 150, chai 10, start credits 0 (ECON-004 `start_credits: 0`), never `Wallet`, no countdown or failure.
   The optional jobs pay 70/90, which Ishaan did not set. Flag it for him or keep it as provisional data.
9. **The design's own risk** (KW-02 refuses money systems) is real. KW-02 must be extended to allow the credit owner and to refuse `Wallet`, not loosened.
10. **Privacy note vs build:** `PRIVACY.md` says nothing leaves the computer. It is correctly held back until the traffic capture, because the only build sends a UDP multicast (B1).
