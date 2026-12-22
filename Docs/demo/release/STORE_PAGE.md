# itch.io store page draft: Kesar delivery demo

Draft for Ishaan to edit, 2026-12-22. Anything in [brackets] is a choice or a fact still to confirm.

## Title (Ishaan's choice)

The game has no final public name. The project's own names are **Kesar** (the town), the **Vara Basin** (the region) and, in the demo
design, "Kesar: a delivery demo" (`Docs/demo/jobs/DEMO_JOBS.md`). Three options:

1. **Kesar: A Delivery Demo**: matches the in-game title card already designed.
2. **Vara Basin: Kesar (Demo)**: leads with the world name the full game can keep.
3. **Kesar Deliveries**: short and searchable.

The itch.io project URL (`<account>.itch.io/<slug>`) is hard to change later, so choose the slug with the title.
Note: the game window and save folder still say `Mini_FPS_Shooting_Game` (see `LICENCE_AUDIT.md` B6). The project rule forbids changing that name.

## Tagline (one line, itch "short description")

> Walk the lanes and bazaar of Kesar, a busy Indian-style town of the year 2300, and deliver parcels door to door. A free early demo.

## Description

**Kesar** is a town in the Vara Basin, about the year 2300: pols and lanes, a crowded bazaar, a river with ghats, and hundreds of
homes and shops you can walk into.

This is a **free, early demo** of a much larger life-simulation game. In it you are a delivery runner:

- Your first working day in Kesar: collect parcels at shops and deliver them to houses across a 768 x 768 m part of town.
- Three deliveries, 150 credits, then home to tell Ba about your day. Treat yourself to a cutting chai if you like.
  [Two optional extra jobs, if they make the build.] No timer, no failing.
- Walk or run among townspeople who step aside, slow down or wait for you.
- Open doors, gates and shutters. 825 buildings in 22 original designs, many with rooms you can enter.
- Your game saves by itself. Quit any time and continue where you stood.

**What this demo is not (yet):** there is no combat, no weapons, no vehicles, no police and no story missions. Townspeople do not talk.
Those parts of the full game are still being built. This is a first look at the town and how it feels to move through it.

**Made with AI help:** many of the textures were made with AI image generation, and much of the code was written with AI coding assistants,
directed and reviewed by the developer. [Ishaan: keep, shorten or reword. The itch.io AI disclosure box must be ticked either way.]

**Offline:** no account, no internet connection, no ads, no data collected. [Only after the traffic check, `LICENCE_AUDIT.md` B3.]
See the privacy note below.

## Controls (keyboard and mouse)

| Key | Action | Source |
|---|---|---|
| W A S D | walk | `KesarPlayer.cs` start toast; `ControlSettings.altForward..altRight` |
| W twice quickly | keep walking forward hands-free; S stops it | `KesarPlayer.cs` line 58-59 |
| Shift (hold) | run (runs forward even without W) | `ControlSettings.sprintKey = LeftShift`; `sprintDrivesForward = true` in `KesarPlayer.Awake` |
| Mouse | look around | `PlayerMotor` |
| Arrow keys | look around (keyboard only; handy on a touchpad) | `KesarPlayer.Awake` |
| E | open or close a door, gate, shutter or cupboard; at a job point: collect, deliver, buy chai | `ControlSettings.interact = E`; prompt `[E]`; LIFE-008 in `DEMO_JOBS.md` |
| Esc | pause menu (continue, settings, start from home, quit) | `KesarPlayer.cs` line 53 |
| [Space] | [jump: the default key; to confirm it is active in Kesar] | `Controls.asset` `jump: 32` |
| [Ctrl / C] | [crouch: default keys; to confirm in Kesar] | `ControlSettings.crouch`, `altCrouch` |

**How to play (deliveries, rule LIFE-008, `Docs/demo/jobs/DEMO_JOBS.md`):** walk to the shop the job card names, go up the steps to its
entrance, face it and press **E** to collect the parcel (it shows on the job card). Follow the marker to the house, stand at its entrance
on the same floor with a clear view, and press **E** again to hand it over and get paid. At a delivery point the job prompt (for example
"[E] Hand over the groceries") takes the place of the door prompt. Everywhere else E opens doors as usual. The cutting chai is bought the
same way, with E at the chai stall. After three deliveries, press E at the family home to tell Ba about your day.
[Wording to match the built prompts; nothing of this is built yet.]
Gamepad: [Pause and D-pad up (use) are bound; full pad play is untested, so do not advertise it].
The review keys (F1, F3, 1-4, H, V, L, P) are switched off in the demo build ([to confirm], `LICENCE_AUDIT.md` B2).

## System requirements (honest)

- **Tested on:** one laptop only. Intel Core Ultra 5 125H with Intel Arc integrated graphics, 16 GB RAM, Ubuntu Linux (26.04), Vulkan,
  X11, 1600 x 900 window. Low, Medium and High quality settings.
- **Windows 10/11 64-bit:** [the Windows build is untested. Say so on the page until someone has played it.]
- **Linux:** 64-bit, Vulkan driver, X11 (Wayland through XWayland [to confirm]).
- **Memory:** 8 GB RAM recommended. [The prototype used about 1.3-1.4 GB of game memory on High (picture overlays); a measured minimum is not known.]
- **Disk:** [about 650 MB unpacked for the prototype build including debug files; measure the release zip].
- **Graphics:** a DirectX 11 / Vulkan capable GPU; integrated graphics are the target. Frame rate on other machines is unknown.
- Keyboard and mouse, or keyboard and touchpad.

## Known problems (from `Docs/FP14B_STAGE1_REPORT.md` and `Docs/RELEASE_CHECKLIST.md`)

- In the narrowest lane in town (one 15 m lane, 1 m wide), you can get wedged against a townsperson coming the other way. Step back to free
  yourself. [Ishaan: list this only if it is not fixed first.]
- Now and then a townsperson stands in your way and you have to step round them.
- On the Low setting, side streets can look empty while you are in the bazaar.
- On High in the busiest part of the bazaar, slower computers may drop frames.
- People's walking and turning animations are early and will improve. Nobody falls or reacts to being pushed hard yet.
- Some street textures do not match at a few joins.
- The window title reads "Mini_FPS_Shooting_Game" (an internal name). [B6]
- Windows: unsigned, so Windows SmartScreen may warn on first start. Choose "More info" then "Run anyway".

## Screenshot shot-list

**None of the existing pictures can be used as they are.** Every capture in `Build/Kesar/` was taken with a development build. Each has the
statistics plate (fps, draw calls, memory) top left and "Development Build" bottom right (checked: `step3/street-2/bazaar_24.png`,
`tour-roads-key/above_street.png`, `compare/key/road_bazaar.jpg`). Cropping cannot remove both cleanly. Retake the same views with the
release build (overlay off), at 1920 x 1080 if possible. itch.io shows screenshots at up to 1920 wide; a cover image of 630 x 500 is also needed.

Reuse these framings (same spots, from the tour lists `Build/Kesar/tour-roads-key/*.json` and `step3/street-2/tour.json`):

| # | View | Existing picture to copy the framing from | Why |
|---|---|---|---|
| 1 | Bazaar at eye level, busy, shop signs both sides | `Build/Kesar/step3/street-2/bazaar_24_inview.png` | the town's signature street, with people |
| 2 | Crossing from above, two- and three-storey houses | `Build/Kesar/tour-roads-key/above_street.png` | shows scale and colour |
| 3 | A shop front and its sign at a door, with the `[E]` prompt | `Build/Kesar/tour-roads-key/road_bazaar.png` | shows interaction |
| 4 | Inside a shop (Patel Kirana) | new capture | rooms you can enter |
| 5 | Residential lane with people | `Build/Kesar/step3/street-2/residential_24_inview.png` | everyday life |
| 6 | River and ghats (job 3's first view) | new capture | variety |
| 7 | The job card and marker during a delivery | new capture | shows what you do |
| Cover | Bazaar or ghats, title over it | new | 630 x 500 |

Optional: a 30-60 s trailer or GIF of one delivery. Never use the Wikimedia reference photos (`Build/Realism/reference*`).

## Tags and classification (itch.io)

- **Kind:** Downloadable. **Classification:** Games. **Release status:** Prototype (or "In development"). **Pricing:** No payments (free)
  [or "$0 or donate"; Ishaan's choice].
- **Genre:** Simulation.
- **Tags (up to 10):** simulation, walking-simulator, open-world, first-person, 3d, singleplayer, exploration, india, delivery, offline
  [`life-simulation` too, if it fits the limit].
- **Platforms:** Windows, Linux. **Inputs:** Keyboard, Mouse. **Average session:** About a half-hour. **Languages:** English.
- **Accessibility:** "Configurable controls" only if the settings screen lets the player rebind keys [to confirm]. Otherwise leave it unticked.
- **AI generation disclosure:** Yes (see `LICENCE_AUDIT.md` B4).
- **Content:** no violence in the demo. No mature content.
