# Demo audio inventory (2026-12-22)

What already existed for the Kesar delivery demo, and what happened to each sound. The sources I looked at:

- **Antigravity Audio v2**: `VehicleApproval/KesarVehicles_v1/Audio_v2/` (218 WAVs in `WAV/`, already extracted beside
  `Kesar-SFX-v2.zip`; `Events.csv`, `Sources.md`, `Notes.md`, `Listen.html`). All 44.1 kHz mono 16-bit, no clipping.
  I read them and changed nothing.
- **Assets/Audio/**: the kit's own synthesised placeholders (`Tools/generate-placeholder-audio.py`), plus
  `SFX/Recorded` (gunfire) and `SFX/Voice` (enemy voices).

**Licences.** `Sources.md` in v2 says every source is a Freesound clip listed as CC0. I checked each Freesound page used
by a demo sound on 2026-12-22, and every one says Creative Commons 0: 164213 (davidco80, morning city), 645305
(DarkShroom, desert wind), 459964 and 459970 (florianreichelt, footsteps on concrete and hollow wood), 505831 (jedg,
gravel), 406635 (tlcolbe, bathroom door), 388395 (Eneasz, window knocks), 260078 (supersnd, car door), 492020
(adgawrhbshbffsfgvsrf, light metal impacts), 320876 (leonelmail, clothes foley), 50623 (vibe_crc, water), 545523
(rsellick, mitt punches) and 488058 (BenDrain, night crickets). The other v2 sources (guns, crashes, glass, engines,
sirens) are not used in the demo, so I did not check them.
v2 "Hybrid" files also have procedural layers from "Kesar Audio v1". That is the project's own synthesis, but no
separate source note for it exists.

## Demo sounds: decision per item

| Need | Existing candidate | Verdict | Demo file(s) |
|---|---|---|---|
| Bazaar ambience | v2 `Ambience/city_traffic` (6 s loop, 41 % of energy below 150 Hz) | Needs improvement: too short (an audible 6 s repeat), boomy, no bazaar character | `amb_bazaar` (40 s) |
| Street ambience | v2 `city_traffic` + `desert_wind` | Needs improvement: same problems; no birds or lane life | `amb_street` (40 s) |
| Indoor ambience | v2 `Ambience/interior` (6 s, 52 % below 150 Hz) | Needs improvement: too short, boomy, no room character (no fan) | `amb_indoor` (32 s) |
| River / ghat ambience | none (v2 `impact_water` is 10 splash shots, not a river) | Missing: water made new; v2 wind reused under it | `amb_ghat` (32 s) |
| Footsteps (paving, lanes, floors) | v2 `footstep_01..04` (concrete), `footstep_gravel_01..04`, `footstep_wood_01..04` | Needs improvement: 25-47 % low-end boom, levels uneven. Variations added | `step_stone_01..06`, `step_dirt_01..06`, `step_wood_01..04` |
| Footsteps, other surfaces | v2 sand, grass, metal, water, glass (4 each) | Not needed for the demo's first pass. Not measured; they probably have the same low-end boom, so run them through the same cleaning if they are wanted | none |
| Door open / close | v2 `Surfaces/door_open`, `door_close` | Needs improvement: peaks at -2.9 dBFS, louder than everything else. Variations added | `door_open`, `_02`, `_03`; `door_close`, `_02`, `_03` |
| Door knock | none (v2 `impact_wood` are single hits) | Missing: built from the three v2 wood impacts | `door_knock` |
| Parcel collect | v2 `Interface/pickup` is a metal "item" blip, wrong for a box | Missing as a parcel sound: built from v2 cloth foley and a v2 plastic thump, plus a small new cue | `parcel_pickup` |
| Parcel deliver | none | Missing: built from a v2 wood impact (box set down) and a new three-note cue | `parcel_deliver` |
| Payment | v2 `Interface/coin` | Needs improvement: tail stops at -57 dB rather than silence, and it is a single blip. Coin clinks added in front | `pay_coins` |
| Chai purchase | v2 `Interface/purchase` | Needs improvement: same tail problem; no cup sound | `chai_buy` |
| New job | v2 `Interface/mission_start` | Needs improvement (small): tail and low end cleaned, level matched | `job_new` |
| Job complete | v2 `Interface/achievement` | Needs improvement (small): tail and low end cleaned, level matched | `job_complete` |
| Menu move / select / back | v2 `ui_hover`, `ui_click`, `ui_back` | Needs improvement (small): the tails stop at -57 dB, which clicks; levels matched | `menu_move`, `menu_select`, `menu_back` |
| Menu / end music | `Assets/Audio/Music/menu_loop.wav` (Western minor sine pad, own synthesis); none in v2 | Missing as an Indian-flavoured loop: made new (optional) | `music_demo` (64 s) |
| Assets/Audio UI, footsteps, coin, arena_bed | own synthesis (`Tools/generate-placeholder-audio.py`), licence clean | Usable as a fallback. The v2 versions are more natural, so the demo uses those | none |

## Not for the demo (out of scope or unclear)

- v2 Combat (42), Driving (22), Glass (27), Collision (14), Condition (12): the demo has no combat, vehicles or
  police. Their Freesound sources were not checked, so they stay out of the demo build.
- `Assets/Audio/SFX/Recorded` (gunfire): `Docs/DESIGN_NOTES.md` credits The Free Firearm Sound Library (CC0), but it
  is **not listed in `LICENSES.md`**. Unclear until it is listed there. Not used in the demo.
- `Assets/Audio/SFX/Voice` (128 files, enemy voices): `DESIGN_NOTES.md` credits OpenGameArt CC0 packs, also not in
  `LICENSES.md`. Unclear until listed. Not used in the demo.
- The four v2 review mixes (`Compare.wav`, `Crash.wav`, `Glass.wav`, `Preview.wav`): review only, never in a build
  (as `Notes.md` says).
- Quality note: v2 used Freesound's lossy HQ Ogg previews, not the original files, so the top end is limited. That is
  fine at these levels. Use the originals for a later full release.
