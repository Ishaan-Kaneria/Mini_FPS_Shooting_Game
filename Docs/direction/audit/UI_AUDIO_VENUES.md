# Audit: sound, HUD and maps, venues, mini-games, basketball (2026-12-23)

Audit only. Nothing was built, run, imported or changed. It covers the jobs build `Build/Kesar/Linux-jobs` (eff4ef68) and
the tree at dc685df2. Evidence is given as `file:line`. "Runs in Kesar today" means it is in the Kesar scene or the jobs
build as it stands. It does not mean the script exists somewhere in the project. Every hour figure below is an
**estimate**, not a measurement. No game, Unity, Studio or benchmark run was made for this audit.

Labels: **Existing and verified**, **Existing but requires adaptation**, **Partially implemented**, **Missing**,
**Proposed**, **Deferred**.

Sources read: `Docs/direction/PLAYTEST_2026-12-23.md`, `Docs/direction/RULE_CONFLICTS.md`, `CLAUDE.md`, `Docs/STATUS.md`,
`Docs/rules/UI.md`, `Docs/JOBS_REPORT.md`, `Docs/demo/audio/AUDIO.md` and `INVENTORY.md`, `Docs/WORLD_ARCHITECTURE.md`
("Designs, placements and slots"), `Docs/G3B_REPORT.md`, `Docs/OBJECT_INTERACTION_AND_STORAGE.md`,
`WorldPlan/export/m4_map.json`, `WorldPlan/export/g3a_streets.json`, `WorldPlan/layers/*.json`, the Kesar runtime and
editor code, the jobs build's data folder, and the build's own `~/.local/share/KesarGame/player.log`.

---

## 1. Sound: why the jobs build is silent, and the shortest path to sound

### 1.1 What the build actually contains

| Finding | Evidence | Label |
|---|---|---|
| The Kesar scene has an AudioListener on the eye camera. | `Assets/Scripts/Editor/FPSKitKesarMain.cs:137` | Existing and verified (the code) |
| The player has one 2D AudioSource, wired as the footstep source. It uses the kit's 4 synthesised `Assets/Audio/SFX/footstep_0N.wav` and `land.wav`. | `FPSKitKesarMain.cs:136,139`; played by `PlayerMotor.cs:1099-1137` | Existing and verified (code). Whether he heard it is **unknown**, see 1.2 |
| The footstep clips are in the build: the names `footstep_01..04` are in `Kesar_Data/sharedassets0.assets`, and its audio data file `sharedassets0.resource` is 5,856 bytes. | read from the build folder | Existing and verified |
| UI click clips (`ui_click`, `ui_back`, `ui_hover`, ...) are in the build's Resources. The pause-menu buttons are UIKit buttons, which add `UIButtonSound` (`UIKit.cs:242,266`), so they probably click. | `Kesar_Data/resources.assets` strings; `KesarPlayer.cs:150-156` | Existing; not checked by ear |
| **No Kesar runtime script plays any sound.** A search of `Assets/Scripts/Runtime/Kesar*.cs` for AudioSource, AudioClip, PlayOneShot, UISfx and WorldSounds finds 0 hits. Doors, collect, deliver, payment, chai, the job card, the ending screen and the toasts are all silent by construction. | grep across 26 files | **Missing** |
| **There is no ambience at all.** No looping bed and no `AmbientOneShot` exists in the Kesar scene. The scene builder adds exactly one AudioSource. | `FPSKitKesarMain.cs:120-170`; the whole editor folder for Kesar has no other `AudioSource` | **Missing** |
| **The 37 demo WAVs (18.78 MB) exist only on the laptop, under `Docs/`.** They are untracked (`git status` shows `?? Docs/demo/audio/*.wav`), they were never imported into `Assets/`, and nothing references them. Neither the Studio nor any build has them. | `git ls-files Docs/demo/audio` lists only the .md, .py, .json and .html files; `find Assets -name 'amb_*'` finds nothing | **Existing but requires adaptation** (import, LFS, licence line) |
| The jobs report lists sounds as not built: "A ... Sounds ... NOT BUILT (RC1)". | `Docs/JOBS_REPORT.md` results table | confirms the above |
| Desert or level-mode sound systems that could be reused: `AmbientOneShot` (random one-shots around a point), `OneShotAudio` (a pooled 3D one-shot), `CarAudio`, `PropSounds` (synthesised prop impacts), `UISfx`/`UISounds` (UI sounds and music, volume from settings), `SettingsApplier` (master × effects through `AudioListener.volume`). None of them is in the Kesar scene except the UI-sound fallback. | `AmbientOneShot.cs:3-10`, `OneShotAudio.cs:4-10`, `CarAudio.cs:3-9`, `PropSounds.cs:4-9`, `UISfx.cs:3-13`, `SettingsApplier.cs:29` | Existing but requires adaptation |
| Project audio is enabled: `m_DisableAudio: 0`, 32 real voices. | `ProjectSettings/AudioManager.asset` | Existing and verified |
| The "corrupted Library, no sound" case (`DESIGN_NOTES.md:2336`) is **not** what happened here. In that case the clips import as `DefaultAsset` and the slots end up null. Here the footstep clips are present in the build data. One related weakness: the Kesar builder drops a missing clip silently (`.Where(c => c)` at `FPSKitKesarMain.cs:139`), so if a Library corruption did happen, the build would lose its footsteps with no warning. | as above | Risk (see Risks) |

### 1.2 Conclusion

**The proven reason:** apart from the footsteps and the pause-menu clicks, the jobs build has no sound because none was
ever wired in. The demo sound set was made and left in `Docs/demo/audio/` as source material for RC1. No Kesar script
plays a sound, and the scene has no ambience.

**Not proven: whether even the footsteps reached his speakers.** They are 0.10 s synthesised ticks (peak -1 dBFS, RMS
about -20 dBFS, measured from the WAVs) played at volume 0.5, so on a laptop they are easy to miss. `Play_Kesar.sh`
moves `HOME` and `XDG_CONFIG_HOME` into `~/.local/share/KesarGame/home`. A PulseAudio or PipeWire client reads its cookie
and settings from there, so this could in principle stop Unity's audio from connecting. With PipeWire this is unlikely,
but it is untested. The build's `player.log` has no line about audio, neither an error nor a start-up line (Unity logs
nothing on a normal audio start). So the log cannot settle it.

**One question settles it with no extra run.** Next time he plays anyway, does walking make faint ticks, and do the
pause-menu buttons click? If neither happens, the audio device path is broken (the `HOME` override is the first
suspect), and that must be fixed before any wiring matters. If he hears them, the wiring below is all that is needed.

### 1.3 Shortest path to sound (proposed)

| Step | What | Depends on | Code h (est.) | Studio h (est.) |
|---|---|---|---|---|
| S0 | His answer to the question above. Only if both are silent: launch once with `pactl list short clients` open, to see whether Kesar connects. This is a laptop run, at a time he picks. | none | 0 | 0 |
| S1 | Copy the 37 WAVs into `Assets/Audio/Kesar/` (new files, so `Docs/` stays the source). Commit them through LFS (`.gitattributes` already sends `*.wav` to LFS). Apply `FPSKitAudioImportPolicy`: beds Streaming, mono, Vorbis, as `AUDIO.md` says. Add the `LICENSES.md` line given in `AUDIO.md`. | S0 | 1-2 | 0.5-1 (import on the Studio) |
| S2 | One owner, `KesarAudio`: a 2D ambience bed chosen by where the player stands. Bazaar streets (the road data's `pedestrianPriority`) get `amb_bazaar`, the ghat and promenade `amb_ghat`, other streets and lanes `amb_street`, inside an opened building `amb_indoor`. Crossfades last 1.5 s. Volume goes through `GameSettings`, and the pause sets `AudioListener.pause`. | S1 | 4-6 | in S5 |
| S3 | Footsteps by surface: the collider under the player. `streets` gives stone, `land` gives dirt (the builder already names them, `FPSKitKesarMain.cs:155`), wooden floors give wood. Pick a random variant and never repeat the last one (`AUDIO.md` "For whoever wires these in"). Also warn when a clip is missing, instead of dropping it silently. | S1 | 2-3 | in S5 |
| S4 | Event sounds from their owners. The door open and close sounds come from the door toggle. `parcel_pickup` and `parcel_deliver` play in `KesarJobs.Collect`/`Deliver` (`KesarJobs.cs:188,194`), `pay_coins` on a confirmed payment, `chai_buy` in `Buy` (`:208`), and `job_new`/`job_complete` on the job card. `door_knock` waits for the recipient change (a LIFE-008 revision). UI sounds go through `UISfx`. | S1 | 3-4 | in S5 |
| S5 | A level pass and a build. Rebuild the Kesar scene, run the jobs checks, make a Linux build, then he listens on the laptop. | S2-S4 | 1 | 2-3 (rebuild + checks + build) |

The total is about 11-16 coding hours and 3-4 Studio hours. Music (`music_demo.wav`) belongs to the menu, which is RC1
menu work.

---

## 2. UI: the current Kesar HUD, typography, and a minimap and city map

### 2.1 What is on screen today

| Element | Where | Runs in Kesar | Label |
|---|---|---|---|
| Job card, top left, 500 px wide: title (Head, mint), objective (Body), parcel (Small), credits (Small) | `KesarJobs.cs:285-296` | yes | Existing; never seen on a screen before his test (`JOBS_REPORT.md` H-01..H-04) |
| Target marker: a 20 × 20 px box turned 45° (a diamond), the walking metres 30 px under it, and an ASCII `>` `<` `^` `v` at the screen edge | `KesarJobs.cs:298-299,340-352` | yes | Partially implemented (works, looks weak) |
| Walking metres along the citizens' walk graph (Dijkstra from the target, every 0.5 s; a straight line under 25 m) | `KesarJobs.cs:244-272` | yes | Existing and verified (by tests) |
| Interaction prompt (a plate at 42 % height) and toasts (12 % height), in the **old flat UIKit style** (a grey 0.06 plate, white text) | `KesarPlayer.cs:136-144` | yes | Existing but requires adaptation |
| Pause menu, also in old UIKit (`UIKit.Panel`, `UIKit.Button`) | `KesarPlayer.cs:146-158` | yes | Existing but requires adaptation |
| Developer stats line, on by default (`_stats = true`); F1 lists the **review** keys (jumps, haze, pictures) | `KesarReviewTools.cs:22,49-54`; `Assets/Resources/WorldSettings.json` `kesar.review_tools: true` | yes in this review build; removed in a non-development build (`KesarReviewTools.cs:33`) | Existing (developer tool) |
| The start toast tells the player "F1 help", but F1 opens the developer key list | `KesarPlayer.cs:47` | yes | a problem |
| Kesar pixel theme `KesarUI`: ink-blue panels, square borders, ivory text, mint selection, amber only for amounts owed | `KesarUI.cs:20-31` | yes (job card only) | Existing and verified (approved style 2026-12-11, `Docs/rules/UI.md`) |
| Dashboard with a **Map** view that says "The world map is not in this build yet" | `KesarDashboard.cs:28,268-273` | **no**: only the Kirana prototype adds it (`KiranaProtoUI.cs:138`) | Existing but requires adaptation |
| Level-mode `Minimap` (a rotating map drawn as UI quads from scanned geometry) and `MinimapMarker` | `Minimap.cs:6-31,627-700` | no | Existing but requires adaptation (see 2.3) |
| Minimap in Kesar, a full-screen city map, a compass, street names, waypoints | none | no | **Missing** |

### 2.2 Typography and hierarchy problems (from the code; his complaint 4)

1. **Two visual languages on one screen.** The job card uses the pixel theme (`KesarUI`). The prompt, the toasts and
   the pause menu use the older flat UIKit look (`KesarPlayer.cs:136-158`). So the most frequent text, the E prompt,
   is not in the approved style.
2. **Pixel fonts drawn as scaled SDF.** The fonts are made at run time as dynamic SDF from 48-pt sampling
   (`KesarUI.cs:46`). The canvas scales with the screen from a 1920 × 1080 reference (`KesarUI.cs:221`). His window is
   1600 × 900 (`Play_Kesar.sh`), a scale of 0.833, which is not a whole number. Pixel-font strokes then fall between
   screen pixels, so the type looks soft and uneven: the opposite of the "crisp square pixel" look that was approved.
3. **The most important numbers are in the smallest size.** The parcel and the credits use the Small role, 21 at the
   reference, which is 17.5 px in his window (`KesarJobs.cs:295-296`, sizes `KesarUI.cs:84`). The title uses
   Silkscreen Bold, an all-capitals display face with a tiny x-height, at 28 (23 px), for a full objective line.
4. **The marker has no name and no form.** It is a 20 px box with an ASCII arrow (`KesarJobs.cs:298,352`). The target's
   name appears nowhere near it, and on screen nothing separates the shop from the house.
5. **Developer text competes with the game.** The stats line is on by default in review builds, and the advertised
   "F1 help" is the developer list (items above).
6. **There are no place names in the world UI.** Nothing tells the player which street or bazaar they are in, although
   the data has every street's name (`WorldPlan/export/g3a_streets.json` `streets[].name`).

**Proposed (a visual proposal first, per his rule).** Use one style, `KesarUI`, for the prompt, the toasts and the
pause menu too. Keep the pixel face for short headings only, drawn at a whole-number canvas scale (scale =
`floor(Screen.height / 540)`, with layouts in fractions as `UI.md` requires). Use a legible body face for sentences and
numbers. One candidate is Noto Sans with Devanagari and Gujarati, under the OFL like the current fonts, which would
also allow bilingual signs later. The job card becomes: a large place name, a one-line verb ("Collect the parcel"), and
credits in Body size with a label. Show it as a mock-up before building it; the font choice is his.

### 2.3 Minimap and full-screen city map, built from the existing map data

**Why the existing `Minimap` cannot be used as it is.** It finds every `MeshRenderer` in the scene once at start
(`Minimap.cs:634`). Kesar streams tiles in and out, holds hundreds of thousands of renderers (G3b: 344 k with full
models), and moves the world's origin. A scan taken at start would be wrong, slow and incomplete. Its drawing code can
be reused: the rotating frame, the clamped rim pips and the drawn-not-rendered approach (`Minimap.cs:233-438`).

**The data already exists** (all frozen M4 and G3a data, only read, never moved):

- streets: polygons, names, class and width (`g3a_streets.json` `streets`, 11); lanes as polylines with widths (149);
  crossings (50); chowks (30); pol gates (17); open spaces (2); the water edge (98 samples);
- every slot's footprint polygon, kind, design and entrances (`m4_map.json` `slots`, 1,042);
- the job places (`KesarJobs.json`, read by `KesarJobs`), the landmarks, and the walk graph (`KesarWalkGraph`, used by
  the marker).

**Proposed build.**

| Step | What | Depends on | Code h | Studio h |
|---|---|---|---|---|
| M1 | **Map bake (editor, generated output).** A step in the Kesar builder draws the 768 × 768 m area from the data above into one texture, `Assets/FPSKit_Generated/Kesar/Map/kesar_map.png`. It draws the water, the streets by class, the lanes, the footprints toned by kind, placeholders hatched with their sign text, and the bazaar streets highlighted. A small `kesar_map_labels.json` holds the street names with their anchor points and the place names. At 2 px per metre the texture is 1536² (about 2.4 MB at 1 byte per pixel compressed); at 1 px per metre it is 768² (about 0.6 MB). Both are arithmetic, and the size must follow `ASSET_OPTIMIZATION.md`. It is regenerated with the scene, never edited by hand. | none | 6-10 | 0.5-1 |
| M2 | **Minimap (HUD).** One RawImage under a square mask, windowed through `uvRect`, north-up by default with a heading-up option in Settings. The player arrow is fixed, with a target pip and a rim pip when the target is off the map. Positions go through `WorldStreamer.ToTrue` (`WorldStreamer.cs:146`), so origin shifts do not move it. Nothing is scanned at run time: it costs one texture plus a few dozen quads. | M1 | 8-12 | 1 (headless checks: coordinates, origin shift, streaming) |
| M3 | **Route line.** The marker already keeps a distance field from the target over the walk graph (`KesarJobs.cs:249-272`). Walking down that field gives the path, drawn as up to about 40 UI segments on the minimap and the big map. The same field gives a "turn left in 30 m" line for the job card (optional). | M2 | 3-5 | in M2 |
| M4 | **Full-screen map.** It opens on a new `map` key in `ControlSettings` (M is free there; Tab belongs to the dashboard), never a typed key. Pan with W A S D or the arrows, zoom with + and − and the touchpad's two-finger scroll, centre on the player with one key. A centred crosshair sets a waypoint (Enter), so nothing needs a hold-and-drag, which his touchpad cannot do. It has a legend, street names and a "You are here" mark. It lives in the `KesarDashboard` Map view, where the honest "not in this build" placeholder stands today. | M1, M2 | 8-12 | 1 |
| M5 | **Navigation aids.** (a) the target's name beside the marker and a proper chevron sprite (`KesarSprites`) in place of the ASCII arrow; (b) a street-name toast on entering a named street ("Manek Bazaar"); (c) a compass strip, top centre, showing N, E, S, W and the target's bearing; (d) signposts at the chowks. Item (d) is world art and belongs to the building session. | M2 | 4-8 (a-c) | in M2 |

The total for M1-M5(a-c) is about 29-47 coding hours and 3-4 Studio hours. Seeing the result needs the laptop (the
Studio has no graphics), at a time he picks.

---

## 3. Places for a gaming club, a small recreation centre and a basketball court

This is a survey only: nothing is occupied or proposed for moving. All slot ids and footprints are frozen in M4
(`WorldPlan/baseline/m4-approved.json`). "Free" below means the slot has no design yet and shows the WORLD-004 "coming
soon" placeholder (fenced, walkable, signed: `G3B_REPORT.md:31`, drawn in Kesar by `FPSKitKesar.cs:170`). Putting a
design on a free slot does not move anything. It does need his approval, a new design with a contract that fits the
slot (WORLD-001/002), and a builder change: today the builder refuses a design on an empty plot ("an empty plot cannot
take a building yet", `FPSKitKesar.cs:125`). The 217 placeholder slots are 35 vacant, 34 gathering, 13 development, 13
parking, 14 abandoned, 14 garden, 17 ruin, 5 playground, 62 courtyard, 6 ghat, 1 stepwell, 1 shrine, 1 school and 1
utility, which matches the G3b count.

Sizes are each footprint's minimum rectangle, computed from its polygon. "From home" is the straight line from the
family home (`slot.k.family-home`). "Street" is the nearest of the 11 named streets. Block-interior plots (`inf:` keys)
are reached by lanes, and the distance given is to that street's edge.

### 3.1 The large planned slots (fixed in M4, named, all free)

| Slot | Key | Kind (planned purpose) | Size | Tile | Street | From home | Fits |
|---|---|---|---|---|---|---|---|
| SLT-000006 | slot.k.playground | playground | 80 × 66 m (5,280 m²) | T_031_052 | Mill Lane | 423 m | a full basketball court (28 × 15 m) with run-off, plus other play; its own planned purpose |
| SLT-000012 | slot.k.dev-north | development | 70 × 50 m (3,500 m²) | T_033_054 | Vav Road | 254 m | a recreation centre with a court and a club hall; the largest uncommitted plot |
| SLT-000011 | slot.k.talkies-ruin | ruin (an old cinema hall) | 50 × 45 m (2,250 m²) | T_031_054 | Vav Road | 312 m | a gaming club inside the ruined talkies would fit the story well, but it is a large building design |
| SLT-000007 | slot.k.school-annex | school | 60 × 50 m | T_033_052 | Mill Lane | 475 m | a school court; it is the school's slot, so a court there means a school design |
| SLT-000008 | slot.k.haveli-ruin | ruin | 40 × 40 m | T_032_053 | Kansara Bazaar | 380 m | possible, but a heritage ruin |
| SLT-000009 | slot.k.parking | parking and auto stand | 50 × 40 m | T_033_053 | Ghat Road | 406 m | planned for vehicles, so not recommended |

### 3.2 Small free plots near home and the bazaar (18 × 12 m and smaller; the nearest first)

A FIBA 3x3 court is 15 × 11 m, so it fits an 18 × 12 m plot with 1.5 m and 0.5 m to spare (tight on the short side).
A small club room of 4-6 cabinets fits in 18 × 12 m.

| Slot | Kind | Size | Tile | Street | From home | Note |
|---|---|---|---|---|---|---|
| SLT-001624 | playground | 18 × 12 m | T_032_054 | Desai ni Pol | **25 m** | the best court site: already a playground, inside the family home's pol |
| SLT-001631 | vacant | 18 × 12 m | T_032_054 | Manek Bazaar | 48 m | near the bazaar; club room or recreation room |
| SLT-001630 | vacant | 18 × 12 m | T_032_054 | Desai ni Pol | 50 m | next to 001631 |
| SLT-001621 | gathering | 15.6 × 10.8 m | T_032_054 | Desai ni Pol | 59 m | too small for a 3x3 court; fine for a sitting area |
| SLT-001629 | abandoned | 18 × 12 m | T_032_054 | Desai ni Pol | 61 m | an abandoned structure that could become a club ("reopened") |
| SLT-001636 | development | 18 × 12 m | T_032_054 | Desai ni Pol | 63 m | a development plot: a small recreation centre |
| SLT-001641, -001642 | garden | 18 × 12 m each, side by side | T_032_054 | Manek Bazaar | 70, 81 m | community gardens; better kept as gardens |
| SLT-001628 | development | 18 × 12 m | T_032_054 | Desai ni Pol | 75 m | second development plot nearby |
| SLT-001574 | playground | 18 × 12 m | T_032_053 | Manek Bazaar | 211 m | second small court site |
| SLT-001328, -001333 | playground | 18 × 12 m | T_031_053 / T_031_052 | Pol Road / Mill Lane | 380, 475 m | far |

The full list of the 147 vacant, gathering, development, parking, abandoned, garden, playground, ruin, school and
utility slots was computed from `m4_map.json`. It can be regenerated with the method above and is not repeated here.

### 3.3 Closed-shop placements (not vacant, but the cheapest home for a club)

25 shop-houses carry the shared "Closed shop" design (`design.D.closed-a`), each 16 × 6 m with 2 entrances. The nearest
to home are SLT-000054 (Manek Bazaar west, 101 m), SLT-000067 (104 m) and SLT-000117 (Manek Bazaar east, 120 m).
Turning one into a gaming parlour would be a **design swap with the same plot and doors**, which the per-placement
change file already supports (`WorldPlan/kesar_changes.json` `_about`; it is empty today). That needs a new D fit-out
built to the Building 1 standard, and his approval. Nothing moves.

---

## 4. A reusable mini-game framework (proposed)

### 4.1 Existing parts it reuses

| Part | Evidence | Label |
|---|---|---|
| One interaction resolver with candidates, priorities and one press giving one action (a new `Kind.Play` candidate enters a game) | `KesarInteract.cs:20-26,60-87` | Existing and verified (by tests) |
| Freezing the player's input and restoring it (`PlayerMotor.InputEnabled`, the AutoForward reset) as the pause and the ending screen already do | `KesarPlayer.cs:98-100`; `KesarJobs.cs:323,326` | Existing and verified |
| World pause with `Time.timeScale = 0` (the pause menu) | `KesarPlayer.cs:100` | Existing and verified |
| Credits with ids: `Earn`/`TrySpend` refuse an id they already have, are never below zero, and are written in the same save as the job | `KesarCredits.cs:4-9,37-49` | Existing and verified (ECON-004 tests: 15 of 15 payment kills) |
| A save with versioned sections, atomic and kill-tested; `KesarSave.Placing` | `SaveV2.cs:199-212`; `KesarSave.cs:33` | Existing and verified |
| The 0.5 s guard against repeating the same action on the same thing (the chai fix) | `JOBS_REPORT.md` "What went wrong" | Existing and verified |
| Overlay canvases in the Kesar theme | `KesarUI.cs:214-223` | Existing and verified |

### 4.2 The contract (proposed)

- **Enter by interaction.** A venue object offers a `Play` candidate, with a reason when it is refused ("Closed at
  night", "10 credits needed"). One press enters the game.
- **Safe input switch.** On entry: store the return pose; set `PlayerMotor.InputEnabled = false` and `AutoForward = false`;
  switch to the game's own action set through `GameInput` and `ControlSettings` (no typed keys; tap-to-latch for any
  hold). Esc goes back one step: the in-game pause first, then Leave (`OverlayPanel` rule, one press closes one thing).
  On exit, everything is restored in reverse order, also when the component is destroyed (as `KesarPlayer.OnDestroy`
  does, `KesarPlayer.cs:50`).
- **World pause, three options for him** (this needs a rule; TIME-002 and co-op make it a real choice):
  (A) the world keeps running and the player stands at the venue: works in co-op, and matches "the world never stops";
  (B) the world is paused in single player (`timeScale = 0`, the game running on unscaled time): simplest, but it is
  an exception to TIME-002 and impossible in co-op;
  (C) A in co-op and B in single player. **Recommendation: A** for the demo, because the demo has no danger that could
  reach the standing player.
- **High scores in the save.** A new section, `activities` (its own version and migration, like `jobs`), holds the best
  5 runs per activity (score, game day, run id) and a run counter. It is written in the same save as any reward. Only
  finished runs count. Quitting mid-run discards that run and loses nothing else.
- **Exact return position.** The return pose is stored in true coordinates (`WorldStreamer.ToTrue`) with yaw, pitch and
  tile. While a game is open, the save writes this pose, not some in-game position. Continuing after a quit mid-game
  puts the player standing at the venue.
- **Rewards with no duplication.** A reward is `KesarCredits.Earn("act:<activity>:<runId>", amount, ...)`, and an entry
  fee is `TrySpend("fee:<activity>:<runId>", ...)`. The run id comes from the saved counter, so a reward is paid once per
  finished run, even across kills and quits. The kill-at-every-save-step harness of the jobs covers it unchanged. In
  co-op the host decides (`NetSession.IsAuthority`). Limits against farming (a daily cap, a reward only for a personal
  best) are a rule for him to choose.
- **Rendering.** A 2D game is drawn as pooled UI images on its own canvas, as the level minimap does. There is no second
  camera and no RenderTexture, and nothing new for the Studio's headless runs. The simulation steps at a fixed 60 Hz,
  independent of the frame rate, with a seed per run, so a run can be replayed and tested headless.

Estimate for the framework: about 10-16 coding hours and 1.5-2 Studio hours (save section, kill tests at every save
step, quit mid-run, origin shift).

### 4.3 An original 2D zombie-survival arcade game: outline (all names provisional)

**Working title: "Sannata" (silence).** It is a top-down pixel game on a 320 × 180 virtual screen, in runs of 3-5
minutes. It is set in the game's own world: the dead in the cabinet hunt **by sound**, like the blind, sound-hunting
people in the main story (`Docs/GAME_VISION.md`). Being quiet is the core skill.

- **The player:** a lamp-keeper defending the last lit chowk of a mohalla at night.
- **The noise meter:** walking is quiet, running is loud. Shooting is loudest. A thrown firecracker draws the dead away
  from you for a few seconds.
- **Enemies:** shamblers (slow, they follow the loudest sound), runners (fast, short hearing), and a "dhol" brute that
  drums and calls others. Every 60 s a wave adds one more type or more of them.
- **The loop:** collect scrap from the edges, which spends noise and time. Repair 4 barricades around the lamp. Each
  lit street lamp in the chowk slows the dead near it. Chai stalls inside the game restore stamina.
- **Score:** time survived, plus lamps still lit, plus quiet kills. Breaking a record is shown on the cabinet's
  attract screen.
- **Controls (touchpad safe):** W A S D to move. Aim is automatic toward the facing direction. Fire is a tap, and a
  tap-latched auto-fire toggle replaces holding the key. Q throws a firecracker. Nothing needs a hold.
- **Scope:** one map, 3 enemy types, 2 pickups, and sound effects synthesised in the style of
  `make_demo_audio.py`. Estimate: about 20-35 coding hours and 1 Studio hour (deterministic simulation tests: the same
  seed and inputs give the same score).

---

## 5. Solo basketball (proposed)

| Part | Reuses | Label today |
|---|---|---|
| The ball: a Rigidbody, 0.62 kg, radius 0.12 m, bouncy; bounce sounds | `PhysicsProp` + `PropWorld` (sleep is kinematic, `Capture`/`Restore`), `PropSounds` | Existing but requires adaptation |
| Picking it up and throwing it | `PropInteractor` (G grab, F throw at `throwSpeed` 7 m/s along the eye, `PropInteractor.cs:25-26,41`) | Existing but requires adaptation; **not in Kesar**. G and F are the main game's bomb and use-item keys (`ControlSettings.cs:49,53`) |
| An assisted shot: launch velocity solved for the hoop, then spread by the timing | `BombProjectile.SolveVelocity(from, target, t, gravityScale)` (`BombProjectile.cs:129`), already used by `BombThrower.cs:414` | Existing but requires adaptation |
| The hoop: a backboard box, a rim of 12-16 small capsule colliders, a score trigger under the rim that counts only a ball moving down that entered from above; the net is visual only | none | Missing |
| The court: a 3x3 half-court (15 × 11 m) painted on the plot, with a fence that returns a ball that leaves | none; needs a design on a placeholder slot (section 3) | Missing |
| Modes: free shooting (no score); "Around the world" (7 spots, the fewest shots); a 60 s shoot-out (high score) | the framework (section 4) | Proposed |
| Controls: a tap starts a power meter, a second tap releases (tap-to-latch, his touchpad rule); the ball comes back by itself after 3 s, so there is no chasing | `GameInput`, `ControlSettings` | Proposed |

**Steps.** B1: a court design, a hoop model (Blender, low poly) and the builder accepting a design on a placeholder
slot, about 9-15 hours. B2: the activity, about 12-20 hours. Studio: about 3-4 hours for rebuilding the tile, the
physics checks headless (score trigger, no double count, ball recovery, origin shift during a throw) and a build.

**Should basketball come before the club? Yes, recommended.**
1. It needs no new building. SLT-001624, already a playground and 25 m from home, takes a 3x3 court as its own planned
   purpose.
2. It reuses the approved physics prototype, the throw and the bomb's solved parabola. The club needs a new interior
   design to the Building 1 standard, a cabinet, and a whole 2D game.
3. It tests the framework's enter, exit, return, high score and reward in a simple case before a bigger game depends
   on it.
4. It is the first real use of the grab and throw work in Kesar, which the object and storage plan needs anyway
   (`OBJECT_INTERACTION_AND_STORAGE.md` section 9, milestone 2).

**The one thing that could reverse this:** if the G/F key decision is slow, the club's 2D game can be built in
parallel, because it is pure logic in its own files with no physics and no keys shared with the main game. It stays
unconnected until the framework exists.

---

## 6. Order and dependencies (proposed)

1. S0 (his answer) → S1-S5 sound. This is independent of everything else and the biggest gain for the least work.
2. The UI style decision (the mock-up) → the typography pass and the prompt and toasts in `KesarUI`, about 8-14 coding
   hours. The Studio is not needed; the look is judged on the laptop.
3. M1 map bake → M2 minimap → M3 route line → M4 full-screen map → M5 aids.
4. Rule decisions (PROTOTYPE-006 revision; reward and high-score rule; world-pause rule; the G/F keys) → the framework
   (section 4) → B1/B2 basketball → the club venue (a design on a slot or a closed-shop swap) → the 2D game →
   connecting the cabinet (about 4-6 hours).

Parallel lanes with clear owners: sound (`KesarAudio`, `Assets/Audio/Kesar/`); map (`KesarMap`, its generated folder);
the 2D game (its own files). Only one of them may rebuild the Kesar scene or tiles on the Studio at a time.

| Block | Code h (est.) | Studio h (est.) |
|---|---|---|
| Sound S1-S5 | 11-16 | 3-4 |
| Typography and style pass | 8-14 | 0 (laptop look) |
| Map M1-M5(a-c) | 29-47 | 3-4 |
| Mini-game framework | 10-16 | 1.5-2 |
| Basketball B1-B2 | 21-35 | 3-4 |
| Club: venue design (Blender + Unity) | 15-30 | 3 |
| Club: the 2D game, and the cabinet connection | 24-41 | 1-2 |

---

## Decisions for Ishaan

1. **Sound check:** in the jobs build, did walking make faint ticks, and did the pause-menu buttons click? This tells us
   whether the audio path works at all, before any wiring.
2. May the 37 demo WAVs (18.78 MB) be imported into `Assets/Audio/Kesar/` and committed through LFS, with the licence
   line from `AUDIO.md`?
3. **Fonts:** keep the pixel face for headings only, at a whole-number scale, with a legible body face (for example
   Noto Sans, with Devanagari and Gujarati) for sentences and numbers? The choice is made after a mock-up.
4. **Map style:** north-up or heading-up minimap by default; the map key (M proposed); whether the full map shows
   "coming soon" plots.
5. **Venues:** which slot gets the basketball court (recommended SLT-001624, 25 m from home; or the big playground
   SLT-000006), and where the club goes (a closed-shop swap such as SLT-000054, an 18 × 12 m plot such as SLT-001629 or
   SLT-001636, or the talkies ruin SLT-000011).
6. **World pause during a mini-game:** A (the world runs), B (pause in single player) or C (both).
7. **Rewards:** do the arcade and the court pay credits? If so, how much, and with what limit (a daily cap or personal
   bests only)? An entry fee? This needs a revision of ECON-004 and new rules ("arcade high scores and rewards;
   basketball", already listed in `RULE_CONFLICTS.md`).
8. **Keys for grab and throw in Kesar**, since G and F are the main game's bomb and use-item keys.
9. Basketball before the club (recommended), and the working title and theme of the arcade game.
10. PROTOTYPE-006 r2 must be revised before any venue, court or mini-game is built ("nothing else outside that list").

## Risks

- **The audio device path is unproven.** If the `HOME`/`XDG_CONFIG_HOME` override in `Play_Kesar.sh` stops the audio
  client, wiring alone will not help. Decision 1 settles it.
- **Footsteps fail silently** if clips go missing (`FPSKitKesarMain.cs:139` filters out nulls without a warning). A
  Library corruption would produce a mute build again with no message. The fix is part of S3.
- **Size.** The 37 WAVs come to 18.78 MB; Streaming and Vorbis for the beds keep memory low, per `AUDIO.md`. LFS is
  required (the `*.wav` rule exists).
- **The ambiences were never heard against gameplay.** `AUDIO.md` asks for a level pass in the first build.
- **The HUD and the map have never been seen on a screen** (the Studio has no graphics). Every look judgement needs a
  laptop session at a time he picks. Pixel fonts at a scale that is not a whole number will keep looking soft until the
  canvas scale changes.
- **The map texture must follow the asset budgets** (`ASSET_OPTIMIZATION.md`). 1 px per metre is the safer start.
- **The minimap and the origin shift.** Every position must go through `WorldStreamer.ToTrue`. One local position read
  by mistake shifts the map by the origin step.
- **A design on a placeholder slot is a new builder path** (`FPSKitKesar.cs:125` refuses it today). It must keep the
  slot's frozen id, footprint and entrances (WORLD-001/002), or `VerifyDesignContracts` and the M4 baseline checks fail.
- **Physics across an origin shift or a tile unload.** A ball in flight while the world's origin moves, or while its
  tile unloads, needs a test. The court should block origin shifts during a throw, or move the ball with the shift.
- **Farming credits.** Without a cap, a repeatable game could out-earn the deliveries; the reward rule must come first.
- **Co-op.** World pause option B cannot work with more than one player. High scores and rewards must be decided by the
  host.
- **The same keys elsewhere.** G and F clash with the main game; a Kesar-only action map, or other keys, is needed
  before basketball.
- **Scope.** Sections 3-5 are outside PROTOTYPE-006 r2. Building them before the rule revision would break an approved
  rule.
