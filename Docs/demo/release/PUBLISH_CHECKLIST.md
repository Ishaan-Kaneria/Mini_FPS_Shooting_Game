# Publish checklist: Kesar demo on itch.io (target 31 December 2026)

In order. **[I]** = only Ishaan can do it (his account, his decision or his machine). **[B]** = the build session. **[A]** = any helper session.

## 1. Decisions first (Ishaan, by about 26 December)

1. **[I]** Title and itch.io URL slug (`STORE_PAGE.md`, three options). The slug is hard to change later.
2. **[I]** Window title and save folder still say `Mini_FPS_Shooting_Game` / `DefaultCompany`. Keep them for the demo, or ask the rules
   keeper for a demo-only override. Never change them in the main project (`LICENCE_AUDIT.md` B6).
3. **[I]** Narrow-lane block KC-15: fix it, or accept it for the demo and list it as a known problem (B7).
4. **[I]** "Made with Unity" splash: keep (always allowed) or turn off (allowed on Unity 6 Personal; to confirm).
5. **[I]** AI disclosure wording on the page (B4). The disclosure box itself is not optional.
6. **[I]** Free only, or "$0 or donate" (a donation turns on itch.io payouts and needs tax and payout details).
7. **[I]** Confirm Survivalist and the Low Poly Shooter Pack are in your Asset Store account (B5). Survivalist stays in the build (its animation clips drive the Kesar citizens); other packs are dropped only after a Resources dependency check.
8. **[I]** Confirm you are under Unity Personal's limit (under $200K revenue and funds in the last 12 months).
9. **[I]** Your name as it should appear in `CREDITS.txt`.

## 2. Release build (build session)

1. **[B]** Non-development build for Linux x86_64 and Windows x86_64: Development Build, Autoconnect Profiler and Script Debugging off (B1).
2. **[B]** Review tools and the statistics plate off (`kesar.review_tools: false`) (B2).
3. **[B]** Diagnostics off (Project Settings > Services > Diagnostics, or the build profile) (B3). Leave unused combat `Resources` out only after a dependency check; Survivalist stays (B5).
   Leave `com.unity.pipeline` (an HTTP command server) and `com.coplaydev.unity-mcp` out of the player, or prove no port opens (B9).
   Only Audio v2 sounds whose Freesound IDs were checked as CC0 go in (B10).
4. **[B]** Run the licence trace and `strings` check of `LICENCE_AUDIT.md` again on the final build. Update the audit table.
5. **[A]** Traffic check of the release build: only loopback (127.0.0.1) packets, no DNS, no UDP broadcast (B3). Only then publish `PRIVACY.md`.
6. **[I]** Play the Linux build once on the laptop (start, one delivery, quit, continue). **[I or a friend]** Play the Windows build once on
   a Windows PC: start, SmartScreen, firewall prompt?, save folder, continue (B8).

## 3. Pack the zips (build session or Ishaan)

One zip per platform. Name them, for example, `Kesar-demo-0.1.0-windows.zip` and `Kesar-demo-0.1.0-linux.zip`. Use the version from
`bundleVersion` (0.1.0) or your own.

- **Put in:** the player (`Kesar.exe` + `UnityPlayer.dll` + `Kesar_Data/` + `MonoBleedingEdge/`, or `Kesar.x86_64` + `UnityPlayer.so` +
  `libdecor*.so*` + `Kesar_Data/`), `Play_Kesar.sh` (Linux), `CREDITS.txt`, `PRIVACY.md` (as text), a short `README.txt` (keys, save
  folder, known problems), and a `licenses/` folder with the four OFL texts (`Assets/UI/Fonts/OFL-Barlow.txt`,
  `Assets/Resources/KesarUI/Fonts/Silkscreen_OFL.txt`, `PixelifySans_OFL.txt`, `Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt`).
- **Leave out:** `*_BackUpThisFolder_ButDontShipItWithYourGame`, `*_BurstDebugInformation_DoNotShip`, `*_s.debug`, `*.pdb`, any `home/`
  folder (it holds the test player's log and shader cache), and anything from `Build/Realism/`.
- **Layout:** one top folder inside the zip (`Kesar-demo/...`), so it does not spill files into the player's Downloads folder.
- **Linux execute bit:** a browser download of a zip loses Unix permissions. Say in the README and on the page: "Linux: run
  `chmod +x Kesar.x86_64 Play_Kesar.sh` once, then `./Play_Kesar.sh`". Uploading with **butler** (step 4) keeps the bit for itch app users.
- **Check:** unzip both on a clean folder, run the Linux one from there, and look at the file list against "leave out".

## 4. itch.io (Ishaan only)

1. **[I]** Create or log in to the itch.io account. Turn on two-factor authentication. Fill the profile name shown as the developer.
2. **[I]** Dashboard > Create new project: title, URL slug, short description (tagline), Classification "Games", Kind "Downloadable",
   Release status "Prototype".
3. **[I]** Pricing: "No payments" (or "$0 or donate", decision 1.6).
4. **[I]** Upload the two zips. Tick **Windows** on one and **Linux** on the other. Large files: use itch.io's command-line tool **butler**
   (`butler push <folder> <user>/<slug>:windows` and `:linux`). It needs your API key; log in yourself, never give the key to a session.
5. **[I]** Paste the description, controls, requirements and known problems from `STORE_PAGE.md`. Add the cover (630 x 500) and 3-5 screenshots
   (retaken without the overlay, shot-list in `STORE_PAGE.md`).
6. **[I]** Genre Simulation, tags, inputs, session length, language (`STORE_PAGE.md`).
7. **[I]** **AI generation disclosure:** answer "yes" (graphics; code as you decide) (B4).
8. **[I]** Paste the privacy note into the description, or link to it (after step 2.5).
9. **[I]** Visibility: first **Draft**, then a **Restricted** secret link to test the download yourself on Linux (and Windows), then **Public**.
10. **[I]** Windows SmartScreen: the build is not code-signed, so Windows shows "Windows protected your PC". Players choose "More info" >
    "Run anyway". Signing costs money and is not needed for a free demo. Just say it on the page (already in the draft).
11. **[I]** Community: comments on or off, and where bug reports go (comments, a devlog, or an email you are happy to make public).
12. **[I]** Publish, then download the public page's zips once more and start them.

## Google Play Games on PC

Not part of the 31 December release: `PLATFORM_READINESS.md` shows it cannot be done by then. Ishaan's first steps whenever he wants it:
decide native PC or Android route; Play Console account; onboarding email to google-play-games-pc@google.com; code-signing certificate.
Each needs his approval; none is started.

## 5. After publishing

- **[A]** Add a line to `Docs/DECISIONS.md` and `Docs/STATUS.md` (the version, the date, which decisions he took).
- **[A]** Keep the exact zips (or their checksums) in `Build/` (git-ignored) so a bug report can be matched to a build.
- **[I]** Devlog post "Demo 0.1.0 is out" (optional).
