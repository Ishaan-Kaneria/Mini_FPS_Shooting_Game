# Kesar physics prototype v1 (six props)

Approved by Ishaan, 2026-12-08: an isolated Linux build to test physical interaction, falling, progressive damage,
destruction and persistence. Design: `../PHYSICS_INTERIORS_PROPOSAL.md`, sections 2, 6, 7 and 10.

## What is in it

- **The room:** the approved v7 bungalow (textures, finishes, furniture). The living-room TV and one dining chair are
  replaced by the prototype's props.
- **Props:** a vase on the coffee table; three books and a laptop on the dining table; the TV on its wall bracket;
  a dining chair; a wooden cupboard with contents in the living room's corner by the foyer.

| Prop | What it does |
|---|---|
| Vase | Tips, rolls, cracks (texture), shatters into 8 pre-cut pieces |
| Books | Slide, fall, scatter, scuff, tear (darkened), the front cover comes off |
| Laptop | The lid opens and closes (E); slides, falls; the screen cracks, then dies; the lid tears off |
| TV | Mounted until torn off; scuffs; the screen distorts, cracks, dies; it falls off its bracket (the bracket stays) |
| Chair | Pushes, rotates, topples; one leg breaks off, then the other leg and the back |
| Cupboard | Doors open (E) or burst open with damage; a door tears off; topples when pushed or kicked over (top-heavy); contents spill |

Every prop has material-specific impact sounds (wood, ceramic, paper, electronics, shatter).

## Controls

| Key | Action |
|---|---|
| WASD, mouse or arrow keys | Move and look |
| Space | Jump |
| Shift (tap) | Run |
| J or left click | Punch (the game's punch impulse, 20 N·s) |
| K or right click | Kick (70 N·s, aimed low) |
| Walking into a prop | Pushes it (heavy props barely move) |
| G | Grab a light prop (up to 6 kg) / drop it |
| F | Throw it |
| E | Open or close cupboard doors, or the laptop lid |
| F5 | Save |
| F9 | Load |
| U | Unload and reload the room (the streaming test) |
| Backspace | New world (deletes the save) |
| T | Stress test: drop 60 more props at once |
| H | Hide the HUD |
| F1 | Hide the help |
| Esc, then Q | Quit |

The HUD (top right) shows physics milliseconds (average and maximum), awake objects against their cap of 20, debris
against its cap of 48, the radius, and the last events (damage, stages, saves).

## Persistence

- The game autosaves every 20 s and on quitting. The prototype's save is its own file,
  `~/.config/unity3d/<company>/<product>/PhysicsProto/physproto_save.json`, separate from the game's saves.
- On start it loads the last state, so broken things stay broken until you press Backspace.

## Budgets enforced (provisional, 4 GB phones)

- 2 ms of physics per frame (measured in the build: physics is stepped and timed by the prototype).
- 20 awake objects, a 12 m radius, 48 debris pieces.
- Only resting objects are put to sleep, so nothing freezes in mid-air.

## Known limits of v1

- Props move at the 50 Hz physics rate without interpolation: Unity can't interpolate bodies when the physics step is
  run and timed by hand. There is a slight judder at high frame rates.
- Single player only. Co-op sync is the next step, with the multiplayer session.
- Collision is simple boxes (a capsule for the vase); fine shapes come later.

## Build

`Build/PhysicsProto/v1/KesarPhysicsProto.x86_64` (Linux; built on the Studio, job 20261208-145840-physproto, 164 MB).

## Automated test results (Studio, headless, 4 shared vCPUs; job 20261208-145840-physproto: PASS)

**Damage pass**, using the game's punch (20 N·s) and kick (70 N·s):

| Prop | Hits | Result |
|---|---|---|
| Vase | 3 punches | scuffed, then cracked, then shattered into 8 pieces |
| Book | 1 kick | scuffed, torn, front cover torn off |
| Laptop | 2 punches, plus its fall | screen cracked, then dead |
| TV | 4 punches | scuffed, screen distorted (still mounted) |
| Chair | 1 kick, plus its fall | one leg broken off |
| Cupboard | 4 kicks | doors burst open, a door torn off, contents spilled |

Physics averaged 0.34 ms per step during the damage pass.

**Restart persistence:** all 8 props identical after a full restart (a second process) in pose, hit points, stage,
screen state and every torn-off part and shard.

**Stress:** 66 extra props dropped at once (10 each of vase, laptop, chair and the three books; 4 TVs; 2 cupboards).
- 500 physics steps in 10 s: median 0.72 ms, 95th percentile 3.71 ms, worst 30.6 ms.
- 83 of the 500 steps went over 2 ms, all in the first seconds while everything was falling.
- Awake objects peaked at 71 against the cap of 20, because falling bodies are never frozen. Back under the cap after
  3.0 s.
- Debris peaked at 8, against the cap of 48.

**Other checks:**

| Check | Result |
|---|---|
| Settling | 0 bodies still moving 8 s later; no residual vibration |
| Penetration | 0 contacts deeper than 2 cm into walls, floors or furniture; 0 below the floor |
| Frozen in mid-air | 0, after walking 30 m away (beyond the 12 m radius) and back |
| Sleep and wake | 90 wakes, 87 sleeps; 1 still settling at the moment it was measured |
| Chain reactions | 1,664 prop-to-prop impacts, fastest 7.1 m/s (no explosive separation) |
| Memory | 116 MB allocated, 279 MB reserved, 2.2 MB managed, with 74 props and 15 loose pieces in the scene |

The figures are from a cloud CPU, not a phone. The 2 ms target can only be confirmed on a 4 GB Android device.
