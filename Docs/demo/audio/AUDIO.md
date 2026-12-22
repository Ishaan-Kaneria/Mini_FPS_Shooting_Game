# Kesar delivery demo: sound set

These are 37 mono 44.1 kHz 16-bit WAVs, **18.78 MB in total**. Most are cleaned and extended versions of Antigravity
Audio v2 (`VehicleApproval/KesarVehicles_v1/Audio_v2/WAV/`, which was read and never changed). Only the sounds that were
genuinely missing are new. See `INVENTORY.md` for what existed and why each decision was taken. Open `listen.html` from
the repository checkout to hear the before and after side by side.

**Regenerate** (standard library only, about 35 s on one core, reads v2 and writes only to this folder):

    python3 Docs/demo/audio/make_demo_audio.py            # add --no-music to skip the loop, --check to only measure

Each run also writes `manifest.json` (source, processing and licence per file), `measurements.json` (the numbers below,
plus spectrum) and `listen.html`.

**Licence.** Every v2 source used here is a Freesound clip that its page lists as **CC0** (checked on 2026-12-22, IDs
in the table; URL = `https://freesound.org/s/<id>/`). Everything else is the project's own synthesis, done in the
script. Nothing here needs attribution or is paid. No unverified sample is used. For `LICENSES.md`: "Kesar demo audio,
`Docs/demo/audio/`, Freesound CC0 (IDs in AUDIO.md) + own work".

**Loudness targets.** Effects are matched on their loudest 100 ms RMS: footsteps and menu -24 dBFS, parcel -21, doors,
payment, chai and jobs -19. The peak ceiling is -1.5 dBFS. Loops are matched on whole-file RMS (bazaar -28, ghat -30,
street -31, indoor -33, music -21) with a ceiling of -4 dBFS (music -3). No file clips.

**Loops** run over the whole file, from sample 0 to the end, with no markers. The beds are made 1 s longer and crossfaded
tail into head at equal power. Events wrap around the end. "Seam" compares how well the last samples predict the first
sample against the same prediction everywhere else in the file: 1.0 means the join is as smooth as an average sample,
and a click would read 20 or more.

Columns: peak / RMS / loudest 100 ms, all in dBFS.

## Loops

| File | Length | Peak / RMS / loud | Seam | Source (Freesound ID) | What was done |
|---|---|---|---|---|---|
| `amb_bazaar.wav` | 40.00 s | -9.5 / -28.0 / -19.3 | 2.21 | v2 city_traffic (164213) | v2 6 s loop rebuilt as a 40 s random-window collage, 140 Hz high-pass (v2 had 41 % of its energy below 150 Hz). New layers: wordless crowd murmur, far sung vendor-like calls (no language), bicycle bells, steel-pot clatter, far horn, sparrows |
| `amb_street.wav` | 40.00 s | -16.0 / -31.0 / -27.4 | 0.47 | v2 city_traffic (164213), desert_wind (645305) | collages; distant city (140 Hz-2.5 kHz), wind (120 Hz high-pass). New layers: sparrows, mynas, a far dog, a far horn and bell |
| `amb_indoor.wav` | 32.00 s | -18.5 / -33.0 / -30.0 | 0.56 | v2 interior (164213) | collage, 70 Hz-1.8 kHz (the street through a wall). New layers: ceiling fan (blade swish 4.5/s, 100 Hz motor hum), muffled horn and birds |
| `amb_ghat.wav` | 32.00 s | -13.7 / -30.0 / -23.9 | 2.20 | v2 desert_wind (645305); water new | v2 has no river. New layers: lapping water in three bands with their own swells, small bubbles, a far temple bell (twice), mynas. The v2 wind sits under them |
| `music_demo.wav` | 64.00 s | -6.5 / -21.0 / -17.6 | 0.31 | new (own synthesis) | tanpura-like Karplus-Strong drone (Pa Sa Sa Sa, Sa = D3), a shruti-box pad, and a bowed synthetic voice playing a Raag Bhupali-flavoured melody with glides (meend). Calm, for the menu and the end screen |

## One-shots

| File | Length | Peak / RMS / loud | Source (Freesound ID) | What was done |
|---|---|---|---|---|
| `step_stone_01..04.wav` | 0.36-0.41 s | about -8 to -12.5 / -29.5 / -24.0 | v2 footstep_01..04 (459964) | trimmed, DC removed, 90 Hz 12 dB/oct high-pass (v2 had 25-47 % low-end boom), soft shelf above 6.5 kHz, fade-out, loudness matched |
| `step_stone_05..06.wav` | 0.38-0.39 s | -9.4, -9.8 / -29.5 / -24.0 | v2 footstep_02, _03 | variants: cleaned as above, varispeed x0.95 / x1.05 |
| `step_dirt_01..04.wav` | 0.39-0.41 s | -6.1 to -8.5 / -28.7 / -24.0 | v2 footstep_gravel_01..04 (505831) | as for stone (for dirt lanes and the ghat steps' edges) |
| `step_dirt_05..06.wav` | 0.37-0.41 s | -8.0, -9.0 / -28.6 / -24.0 | v2 footstep_gravel_02, _03 | variants x0.95 / x1.05 |
| `step_wood_01..04.wav` | 0.28-0.30 s | -8.9 to -10.5 / -28.4 / -24.0 | v2 footstep_wood_01..04 (459970) | as for stone (for wooden floors and stairs indoors) |
| `door_open.wav`, `_02`, `_03` | 0.42-0.47 s | about -7 / -25 / -19.0 | v2 door_open (406635) | trimmed, 70 Hz high-pass, soft shelf above 6 kHz, 50 ms fade-out, level brought down to match the set (v2 peaked at -2.9 dBFS); _02 x0.93, _03 x1.06 |
| `door_close.wav`, `_02`, `_03` | 0.39-0.44 s | about -6.7 / -25 / -19.0 | v2 door_close (406635) | as for open |
| `door_knock.wav` | 0.90 s | -4.5 / -24.2 / -19.0 | v2 impact_wood, _1, _2 (388395, 459970) | new from v2: three raps 0.19 s apart, 110 Hz-3.2 kHz (a knuckle on a wooden door) |
| `parcel_pickup.wav` | 0.60 s | -10.4 / -26.5 / -21.0 | v2 crouch (320876), impact_plastic (388395, 260078) + synthesis | handling rustle and a low-passed box thump, then a quiet rising two-note cue |
| `parcel_deliver.wav` | 1.00 s | -9.3 / -25.4 / -21.0 | v2 impact_wood_1 (388395, 459970), crouch (320876) + synthesis | box set down on a step (800 Hz low-pass), then a friendly rising three notes |
| `pay_coins.wav` | 1.00 s | -8.2 / -24.3 / -19.0 | v2 coin (492020) + synthesis | six synthesised coins landing in a palm, then the v2 coin cue cleaned (200 Hz high-pass, shelf above 8 kHz, clean tail) |
| `chai_buy.wav` | 1.00 s | -7.3 / -24.2 / -19.0 | v2 purchase (492020) + synthesis | v2 purchase cleaned, then a small cup set down on the counter (a modal clink) |
| `job_new.wav` | 0.47 s | -11.5 / -22.9 / -19.0 | v2 mission_start (492020) | 150 Hz high-pass, shelf above 8 kHz, clean 80 ms tail, loudness matched |
| `job_complete.wav` | 1.36 s | -12.4 / -22.8 / -19.0 | v2 achievement (492020) | 120 Hz high-pass, shelf above 8 kHz, clean 150 ms tail, loudness matched |
| `menu_move.wav` | 0.07 s | -12.6 / -24.0 / -24.0 | v2 ui_hover (260078) | 200 Hz high-pass, shelf above 8 kHz, clean tail (the v2 clip stopped at -57 dB, not at silence), loudness matched |
| `menu_select.wav` | 0.07 s | -11.6 / -24.0 / -24.0 | v2 ui_click (260078) | as for move |
| `menu_back.wav` | 0.40 s | -15.7 / -28.7 / -24.0 | v2 ui_back (260078) | as for move |

The exact per-file numbers, including the variants, are in `measurements.json`. Run `--check` to reprint them.

## Spectral sanity (no listening needed)

Each file's energy share below 250 Hz, 250 Hz-1 kHz, 1-4 kHz and above 4 kHz is printed by the script. Flatness runs
from 0 to 1: white noise is about 1, pure tones are near 0. Every file is far from both silence and pure noise:

- Ambiences: flatness 0.03-0.20. The bazaar is 64/35/0.4/0 %, the ghat has the most top end (4.9 % in 1-4 kHz, from
  the water and bubbles), and indoors is 87 % low (fan and hum). The 50 ms level spread is 4-12 dB, so the beds move
  rather than hiss.
- Footsteps: centroid 136-489 Hz. Dirt has 13-17 % in 1-4 kHz (the gravel crunch).
- Coins: centroid 4.3 kHz, peaks at 7.6 and 3.0 kHz. Chai: 74 % in 250 Hz-1 kHz, flatness 0.003 (tonal). Doors: about
  60 % in 250 Hz-1 kHz.
- Music: peaks at 300, 600 and 477 Hz (Sa, Sa' and the melody), flatness 0.14.

## For whoever wires these in

- Effects are already level-matched. Start every AudioSource at volume 1 and only trim by ear. Ambiences are deliberately
  quiet so that footsteps sit on top of them.
- Pick a random variant per play (steps from the surface's set, doors from the three) and avoid repeating the last one.
- The four ambience files can be Streaming, mono and Vorbis in Unity. The project's import policy applies:
  `Docs/ASSET_OPTIMIZATION.md`.
- The ambiences are not yet checked against gameplay (as the v2 notes say too). Make a level pass in the first build.
