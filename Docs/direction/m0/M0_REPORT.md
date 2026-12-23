# M0 Foundations and sound: report, stopped at PT-0 (2026-12-23)

Code: d618aa43 and the commit that adds this report. Nothing from M1 is started. Everything below waits for your PT-0 play.

## 1. The build and how to start it

- Linux release build (not a development build: no "Player connection" network broadcast, no watermark):
  `Build/Kesar/Linux-m0/` on the laptop (528 MB), built on the Studio by job 20261223-075336.
- Start it from a terminal:

  ```
  cd ~/Mini_FPS_Shooting_Game/Build/Kesar/Linux-m0 && ./Play_Kesar.sh
  ```

  It continues your existing Kesar save in `~/.local/share/KesarGame` (the main game's save and coins are elsewhere and
  are never touched; KS-MAIN-GAME checks this byte for byte).
- **Before you listen: your laptop speaker is muted in Ubuntu** (40 %, MUTED, found 2026-12-23). Unmute it with the speaker
  icon in the top bar or `wpctl set-mute @DEFAULT_AUDIO_SINK@ 0`. I did not change it.

## 2. Sound

Why it was silent, the diagnostic procedure and **the listening checklist for PT-0**: [`AUDIO.md`](AUDIO.md).

In the build: the 37 demo sounds (CC0; `LICENSES.md`). They are
- four ambience beds, crossfaded by place: bazaar (near bazaar streets), street, indoors (under a roof) and the river (near the river edge);
- footsteps by surface: stone on streets, dirt on bare land, wood indoors;
- doors (three variations, at the door's position) and knocks;
- parcel pickup and delivery, coins on payment, the chai, a new-job chime and the ending;
- interface clicks;
- a quiet music loop.

The pause menu has Sound, Effects, Ambience and Music sliders and a **Test sound** button. The levels are kept.

Measured on the Studio (no sound card there, so this proves the clips and the logic, **not** that you hear them):
37/37 clips in the build; street bed leads on the street with stone steps, the indoor bed leads upstairs with wood steps, a
door used plays a door sound; 5 loops playing. Each bed is one looping source (never two copies of a loop). Only your
listening proves the speaker side.

## 3. Post effects (Bloom and depth-of-field stripping)

- Finding: the player log's lines were "... has been stripped from the build. **PostProcessing render passes will not execute**".
  So in every built game, Kesar and the main game alike, **no post effect ran**, Kesar's Neutral tone mapping included. Only the
  editor showed it.
- Cause: URP's "strip unused post-processing variants and resources" (`UniversalRenderPipelineGlobalSettings.asset`).
- Fix: that setting is off. **It is project-wide: the main game's builds change look too** (their tone mapping and
  effects now run as in the editor).
- Build cost: the release build is 526 MB and took 6.8 min the first time (new shaders compiled), 0.8 min after. The last
  development build was 627 MB and took 0.7-1.1 min. The two are different build kinds, so the size alone is not a measure
  of the change. The depth-of-field and Panini shaders are now compiled into the build (0 cache hits: new).
- Not yet proven: whether the passes now run on a real graphics card. The Studio has none, so its log calls every shader
  "not supported". Your laptop's `player.log` will show it: `grep -c stripped ~/.local/share/KesarGame/player.log` should
  give 0. Please look at the picture for harsh, clipped highlights; if the look changed, that is the tone mapping working.

## 4. Kesar action profile

G grab, F throw, R put back exist as actions (`GameAction` Grab, Throw, PutBack, added at the end). They are bound **only in
Kesar's own copy of the controls**, where the bomb, item and reload keys are unbound. The main game keeps G bomb, F item,
R reload. Checks: KS-KEYS, KS-KEYS-MAIN, VerifyControls, VerifyTouch: all PASS. Nothing uses G or F yet (M5).

## 5. World clock (TIME-001, TIME-003, TIME-004)

- The day length and presets are read from the rule data: 60 real minutes by default, 30/45/60/120 to choose from. The
  host changes it in the pause menu ("Day length"), which also shows the time ("Day 1, 08:24").
- It runs on real time, through the Esc pause (TIME-003 "never stops"; the keeper agrees). It stands still while the game is
  closed and resumes exactly (TIME-004). The save keeps the real time of the save for a later catch-up (TIME-002).
- A new world, and an older save made before the clock, start at 08:00 on day 1 (placeholder).
- Verified on the Studio build:

  | Check | Result |
  |---|---|
  | KS-CLOCK-RATE | 8.0 s real moves the clock 3.21 game minutes (60 min day: expected 3.2) |
  | KS-CLOCK-PAUSE | The clock moves while paused |
  | KS-CLOCK-RESUME | Closed 14 s, resumed at the saved time exactly (day 0.336186 = 0.336186) |
  | KS-CLOCK-RULE | Default 60, presets 30/45/60/120, from TIME-001 |
  | SV2-CLOCK | The new fields round-trip; an older save reads as "never set"; no version raised |

- Nothing yet follows the clock (light, people, shops): that is M2.
- Two questions for you in `Docs/rules/REQUESTS.md`: should the Esc pause stop the clock in single player, and is
  there a rule hour for the first morning?

## 6. Saves: compatibility and guards

- `SaveMigration.Version` and the section version are unchanged. The clock's fields are new optional fields: older builds
  ignore them, this build reads an older save as "clock not set" (SV2-CLOCK).
- FP1.5 save into this build: KS-FP15-JOURNEY passed (a FP1.5 save continues as a fresh first day).
- Jobs saves, quits and kills: the jobs, jobs-more, jobs-kills parts all passed. These were job 20261223-071819, all its
  steps passed.
- New guard SV2-READERS: a section with no reader is refused before anything is written (it would be dropped on load).
- **"Write only changed sections where safe": not safe, so not done.** Reusing an unchanged section's file would leave the save
  and the save before sharing one copy, so damage to it would lose that section with nothing to repair it from (the K-03
  test depends on this). Every section is still written; its cost on the main thread is 0.337 ms worst (below).
- Your credits are not touched or reset (ECON-004 r3 is M5).

## 7. Performance (Studio CPU, no drawing)

| Measure | M0 build | Limit |
|---|---|---|
| KS-MAIN, main thread on a save, worst | 0.337 ms (middle 0.047, 45 saves) | 2 ms |
| KS-FRAME, a frame with a save against one without, middle difference | 0.71 ms (16 people) | 2 ms |
| Save writing beside the game (second thread) | 33 ms middle, 62 ms worst | - |

The earlier people costs (4 / 16 / 24 people: 0.16-0.18 / 0.50-0.53 / 0.83-0.92 ms) are unchanged by M0; the sound adds 5
looping sources and 4 distance checks a second. **The laptop graphics baseline (frame rate on the GPU) is yours to schedule.** The release
build has no frame counter, so for it I'll make a development build with the unattended tour: you start one command on the
charger, and it walks the fixed spots, records frame times and draw counts, and quits (about 10 minutes). I run nothing on
the laptop until you say so.

## 8. Concepts from the keeper's helpers (proposals, none approved, none integrated)

| Concept | Commit |
|---|---|
| HUD and map (`ConceptApproval/HUD_v1/index.html`) | a8e27235 |
| Police car comparison (`ConceptApproval/PoliceCar_v1/COMPARISON.md`) | 5ef5874b |
| Police uniform and clothing (`ConceptApproval/PoliceUniform_v1`, `Clothing_v1`) | 13119252 |
| Atmosphere looks and streetlights (`ConceptApproval/Atmosphere_v1`, `Streetlights_v1`) | 4cc614c6 |

The HUD notes say the Silkscreen font is crisp only at multiples of 8 px. That explains the soft text at 1600x900; the fix
comes with the HUD work.

## 9. Known limitations

- The sound's speaker side is not verified by anything but your listening.
- The menu got taller (sound sliders, time, day length); at 1600x900 it nearly fills the height.
- The river bed uses the river edge's collision shape, so it is loudest along the bank, not on bridges.
- The post-effects look on a real graphics card is not seen yet (section 3).
- The Windows build was not rebuilt in M0.

## 10. Time, Studio, failures, and what comes next

| | Estimate (roadmap) | Actual |
|---|---|---|
| M0 coding | 31-50 h | about 1.5 h elapsed after your approval (12:11 to 13:30 IST), plus the morning's audit reading |
| M0 Studio | 7.5-10.5 h | 0.75 h (five jobs) |

M0 came in far under its estimate. The parts were small, the save and build tools were already there, and the full
regression ran in one 20-minute job. Not done inside M0: the per-section version scheme (not needed: the new fields stay
compatible without it) and the laptop graphics baseline (yours to schedule).

Failed jobs and rework:
- 20261223-070144: my quoting ran the two game steps as Unity methods, and the SV2-READERS test built a world that writes
  no regions. Both were fixed, then rerun.
- 20261223-075111: the Studio had last week's rule data (a 120 min day). Synced, rebuilt, rerun: 075336 passed.

Remaining dependencies: your PT-0 play and the answers to the two clock questions.

M1 estimate is unchanged at 101-153 coding h and 20-30 Studio h. M0's speed does not carry to M1: it is new gameplay (a
car and streaming proof, a fight, police) with play-tests. The dates stay as in the roadmap:

| | Optimistic | Expected | Conservative |
|---|---|---|---|
| Release candidate ready | late January 2027 | early March | mid May |
| Public release | mid February | mid March to early April | June |

Optimistic gains a few days from M0 at most.
