# Privacy note (for the itch.io page and the zip)

**Do not publish this note until the traffic check in `LICENCE_AUDIT.md` B3 has passed on the release build.** The project rule says
network and privacy answers come from a measured audit, never assumed. The audited prototype was a development build, and it sent a UDP
broadcast on the local network (B1).

---

## Privacy

This demo works fully offline.

- It needs no internet connection, no account and no sign-in.
- It collects nothing about you: no analytics, no telemetry, no ads, no tracking. Nothing is sent anywhere.
- It saves your game on your own computer only. Nobody else can see it.

**What it saves, and where**

- Your place in town, which way you were facing, the doors you opened, your deliveries and credits, and your settings (such as mouse speed).
- An older copy of the save is kept, so a damaged save can be recovered.
- A log file of the last session (`Player.log`). It stays on your computer and is only useful if you want to send it with a bug report.

| System | Folder |
|---|---|
| Linux, started with `Play_Kesar.sh` | `~/.local/share/KesarGame/` (save in `save/`, settings in `home/`, log `player.log`) |
| Linux, started with `Kesar.x86_64` directly | `~/.config/unity3d/DefaultCompany/Mini_FPS_Shooting_Game/` (save in the `Kesar` folder) [to confirm on the release build] |
| Windows | `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Mini_FPS_Shooting_Game\` (save in the `Kesar` folder), plus a few settings in the registry under `HKEY_CURRENT_USER\Software\DefaultCompany\Mini_FPS_Shooting_Game` [to confirm on the first Windows run] |

To delete everything, delete that folder (and on Windows the registry key) along with the game folder.

---

## Notes for Ishaan (not for the page)

- Sources: `Tools/kesar-play.sh` (the launcher sets HOME and `-kesarSave` to `~/.local/share/KesarGame`); `KesarWorld.SaveFolder` (no
  `-kesarSave` means `Application.persistentDataPath/Kesar`); `Docs/FP15_SAVE.md` "Where"; Unity's standard `persistentDataPath` and
  PlayerPrefs locations for companyName `DefaultCompany`, productName `Mini_FPS_Shooting_Game`.
- On Windows there is no launcher script, so the save goes to the LocalLow folder above unless the build session adds an equivalent.
- `SaveMigration` writes PlayerPrefs on first start (seen in the prototype log: "Save format 0 -> 2"). For a new player it touches nothing
  else. On a computer that also has the main FPS game, both use the same PlayerPrefs store. Worth knowing for Ishaan's own PC.
- Linux also writes a Vulkan shader cache (`/tmp/DefaultCompany/...`, seen in the log) and the graphics driver's own cache. Neither is personal data.
- The loopback "solo host" (Netcode, 127.0.0.1 only) does not leave the computer. Windows may still show a firewall prompt the first time
  [to confirm]. If it does, the page should say "Allow is not needed; the game works if you cancel" (to be verified).
