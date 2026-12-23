# Kesar sound: why it was silent, how to check it, what to listen for (M0, 2026-12-23)

## What was found

| Step of the path | Finding | How it was checked |
|---|---|---|
| The laptop's output | **The default output, "Meteor Lake-P HD Audio Controller Speaker", is MUTED at 40 % in Ubuntu.** Nothing played through it can be heard. Not changed by this session (it is your setting). | `wpctl status`, 2026-12-23 |
| The jobs build | Had footsteps and a landing sound only (5 sound banks, the main game's `footstep_01..04` and `land`), no ambience, doors, jobs or interface sounds. The clips themselves are healthy (100 ms, peak -1 dBFS). | the build's `sharedassets0.resource` |
| The game's own volume | Master 1, effects 1; nothing pauses the listener. | `SettingsApplier`, `GameSettings` |
| The player log | No sound lines at all (the old build wrote none). The new build writes one line: `[KesarAudio] output ... Hz ... clips 37/37 ...`. | `~/.local/share/KesarGame/player.log` |
| The launcher | Moves HOME to the Kesar folder; the sound server's socket is under `/run/user/1000`, so it is still found. The launcher now also passes the server and cookie explicitly (`PULSE_SERVER`, `PULSE_COOKIE`). | `Tools/kesar-play.sh` |
| The jobs build | Was a development build: it also broadcast "Player connection" packets on the network. The PT-0 build is a release build. | player log |

So two things were wrong together: the speaker was muted, and the game had almost no sound to play.

## Diagnostic procedure (do these in order; stop at the first that fails)

1. **Is the speaker on?** In a terminal: `wpctl status`. Under *Sinks*, the line with `*` is the output used. If it says `MUTED`,
   unmute it: `wpctl set-mute @DEFAULT_AUDIO_SINK@ 0` and `wpctl set-volume @DEFAULT_AUDIO_SINK@ 0.6` (or the speaker icon in the top bar).
2. **Does Ubuntu make sound at all?** `pw-play /usr/share/sounds/freedesktop/stereo/complete.oga` (or System Settings > Sound > Test).
   Silent here means the problem is outside the game.
3. **Is the game connected?** Start Kesar, then in a second terminal `wpctl status`: under *Streams* there must be an entry for
   Kesar (shown as `Kesar` or `FMOD Ex App`). No entry: the game did not reach the sound server; send `player.log`.
4. **Did the game load its sounds?** `grep KesarAudio ~/.local/share/KesarGame/player.log`: the line must say `clips 37/37` and
   `listener volume` above 0.
5. **Are the game's sliders up?** Esc: Sound, Effects, Ambience, Music. Press **Test sound**: a coin sound.
6. If 1-5 pass and it is still silent: run the game without the launcher, `./Kesar.x86_64 -logFile -` from the build folder
   (this uses the game's default folders, not your Kesar save), and send the output.

## PT-0 listening checklist

Unmute the speaker first (step 1). Then, with the game at the default levels:

- [ ] Standing still at home (indoors): a quiet room tone, no street roar. Footsteps sound like wood/floor.
- [ ] Walk out of the door: within about 2 s the room tone fades and street sound comes in. Footsteps change to hard stone.
- [ ] On a bazaar street: voices and stall bustle louder than on a side street.
- [ ] Walk to Ghat Road by the river: water and an open riverside sound takes over.
- [ ] Bare ground off the street: footsteps are softer, dirt.
- [ ] Open and close a door: a door sound from the door's side (try both ears). Three variations, not one repeated.
- [ ] Shutter or gate: a door sound, slightly softer.
- [ ] Knock at the wrong house: a knock.
- [ ] Collect a parcel: a short pickup sound. Deliver it: a hand-over sound, then coins with the "Delivered" line.
- [ ] Buy the chai: a small purchase sound.
- [ ] The first day starting: a new-job chime. Home at the end: a completion sound.
- [ ] Esc menu: clicks on buttons, a soft tick when moving over them.
- [ ] Music: quiet behind everything; the Music slider at 0 removes it.
- [ ] Each slider changes only its own sounds; Sound (master) changes everything; the levels are kept after quitting.
- [ ] Listen for 2 minutes in one place: no sudden loop restarts, no two copies of the same loop, no clicks at loop ends.
- [ ] Anything too loud, too quiet, or that gets annoying: note where.

## What is automatic and what is not

The Studio has no sound card, so its check (`kesar-save.sh audio`) proves only that all 37 clips are in the build, that the beds
follow where the player stands (street or bazaar outside, indoor upstairs), that footsteps change surface and that a door makes a
sound. **That a sound reaches your speakers, and how it sounds, only this checklist can show.**

## Sounds and licences

The 37 files are `Docs/demo/audio` (CC0, Freesound, checked 2026-12-22; see `Docs/demo/AUDIO.md`), copied to
`Assets/Resources/KesarAudio/`. They are local only (the LFS budget is full): git ignores them, `Tools/backup-untracked.sh` keeps a copy,
and the Kesar build refuses to start without all 37.
