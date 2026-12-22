# Platform readiness: itch.io (Windows, Linux) and Google Play Games on PC

Written 2026-12-22. Status words: **READY**, **NOT READY**, **UNKNOWN** (no evidence either way), **NEEDS ISHAAN** (his account, money,
agreement or decision). Nothing here was registered, signed, uploaded or installed.

## In short

- **itch.io (primary, 31 December):** possible. Nothing about the platform stops it. What is missing is a release build with the
  blockers in `LICENCE_AUDIT.md` fixed (development build, review tools, network check), the delivery gameplay itself, and
  Ishaan's own steps (account, upload).
- **Google Play Games on PC: cannot be done by 31 December 2026, by either route.** The native Windows route needs Google's onboarding by
  email, an Authenticode code-signing certificate (it costs money), a Windows IL2CPP build (the project uses Mono, and the Studio
  is Linux), and the Play Games PC SDK. Google's own startup check also means the game cannot start without the Google Play Games client,
  an internet connection and a Google account. The Android route needs an x86-64 or ARM Android build, which Ishaan stopped
  (no APK since 2026-12-15). A new personal Play Console account also needs a 12-tester, 14-day closed test before production. Google says
  reviews take "up to seven days". **Realistic earliest: late January to February 2027**, and only if Ishaan accepts the conflicts with the
  offline rule listed below.

## Sources (official pages, read 2026-12-22)

| # | Page | What it says |
|---|---|---|
| G1 | https://developer.android.com/games/playgames/overview | Program page. "Express interest" link https://google.play/business/programs/new-to-play/ |
| G2 | https://developer.android.com/games/playgames/start | Android route: "works with Android games built using either the ARM or x86-64 ABI ... ARM games will still receive certification if they meet the performance and stability requirements"; playability requires "OpenGL ES (3.2 or below) or Vulkan (1.1 or below)" |
| G3 | https://developer.android.com/games/playgames/pc-compatibility | Android route: remove `android.hardware.touchscreen`, `wifi` and others before final submission; no permission dialogs; scoped storage; Unity: IL2CPP and "x86-64 (ChromeOS)" target |
| G4 | https://developer.android.com/games/playgames/native-pc | Native PC Dev Center: Play Games PC SDK (Billing, Integrity, sign-in "Recall", Install Referrer) |
| G5 | https://developer.android.com/games/playgames/native-pc/setup | Native: "Create an app entry inside of the Play Console and claim a Play package name"; onboarding: "Reach out by email to google-play-games-pc@google.com"; `manifest.xml` next to the exe; "the game's executable must be digitally signed using an Authenticode Digital Signature"; the SDK must initialise at startup. If it fails, "exit the game process as soon as possible"; failures include "The game executable was not launched through the Google Play games client" and "The active user in Google Play Games does not own a license" |
| G6 | https://developer.android.com/games/playgames/native-pc/unity | Play Games PC Unity SDK: Unity 2018.4+, **Scripting Backend IL2CPP**, Windows 64-bit |
| G7 | https://developer.android.com/games/playgames/native-pc/publish | Native publishing: "Integrate the Google Play Games SDK into your game" before you begin; Windows App Bundle (`.wab`) made with the Windows-only Play publishing tool; the Windows option appears only after onboarding; internal testing (up to 100 testers, "Closed and open testing tracks are unavailable on Windows"); production "Reviews take up to seven days" |
| G8 | https://developer.android.com/games/playgames/native-pc/trust | Play Integrity for PC: optional, needs a Google Cloud project and a **backend server** to decode tokens; "poor network connection" errors |
| G9 | https://support.google.com/googleplay/android-developer/answer/14151465 | Personal accounts "created after November 13, 2023" must "run a closed test ... with a minimum of 12 testers" who stay "opted in continuously for at least 14 days" before production |

Not verified here (to confirm before any money is spent): the Play Console registration fee and identity verification steps; whether the
12-tester rule applies to a native-PC-only app as it does to Android apps; whether Google accepts a free native PC title from a new
individual developer (onboarding is by email, with no published criteria); any minimum PC spec Google sets for listing.

## Native Windows vs an Android build on Google Play Games PC

| | Native PC (Windows .exe in a `.wab`) | Android build run by Google Play Games on PC |
|---|---|---|
| Our build | the Unity Windows player, but **IL2CPP** (G6), signed (G5), with the SDK, a `manifest.xml` and a `.wab` (G7) | an Android AAB (ARM is accepted, x86-64 recommended; G2, G3) |
| Can the itch.io Windows zip be uploaded? | **No.** It is Mono, unsigned, has no SDK and is not a `.wab` | **No.** It is not Android at all |
| Entry | onboarding email to Google, then "Add Windows" in Play Console (G5, G7) | Play Console form factor "Google Play Games on PC" on an Android app |
| Offline | **conflicts:** the SDK must initialise through the Google Play Games client with a signed-in, licensed user, or the game must exit (G5) | Google Play Games client itself needs a Google account; the game can stay offline inside it, but the AAB carries INTERNET (already allowed for co-op) |
| Our blockers | IL2CPP for Windows normally needs a Windows machine with the Visual Studio C++ tools (**to confirm**; the Studio is Linux); code-signing certificate (money); Google onboarding | APK work stopped by Ishaan 2026-12-15; this project's Unity 6000.6 could not build x86-64 Android (found 2026-12-15), so ARM only; Android touch layer, 4 GB phones, the 12-tester test (G9) |

## Conflicts with the offline, no-network rule (CLAUDE.md "Platforms")

1. **Native PC SDK initialisation (G5): a direct conflict.** The game must call `GooglePlayInitialization.InitializeAsync` at startup and quit
   if it fails. It talks to the local Google Play Games runtime, which checks the signed-in user's licence. The game itself sends no request,
   but it cannot run without the Google client and a Google account. The demo would no longer be "no sign-in". **Needs Ishaan.**
   The cheapest way to stay compliant is a separate Google build with the SDK, with **only** initialisation and no Billing, Integrity, Recall
   or Install Referrer. The itch.io build stays free of the SDK. That gives two Windows builds to keep in step.
2. **Play Integrity (G8):** optional; needs network and a backend server. **Do not use.** It is not needed for a free game.
3. **Play Billing:** not needed (free). **Do not use.**
4. **Play Games Services sign-in / Recall:** optional (G2 "Recommendations (NOT requirements)"). **Do not use.**
5. **Android route:** Google says direct mouse and keyboard support is not required (compatibility mode is enough), and sign-in is a
   recommendation. The game can stay offline. But the platform client and the store itself need a Google account. That is the store's
   rule, not the game's. The Android build already has INTERNET (approved 2026-12-07 for co-op); the solo host binds 127.0.0.1.
6. **Data safety / privacy:** Play needs a Data safety form. Its answers must come from a measured traffic audit (project rule), the same
   check as `LICENCE_AUDIT.md` B3.

**Cheapest compliant route, when Ishaan wants Google:** native PC, after the itch.io release:
1. Ishaan emails google-play-games-pc@google.com and creates the Play Console app (his account, his agreement).
2. A Windows machine (or a Windows cloud VM) makes the IL2CPP build. A code-signing certificate is bought.
3. A Google-only build adds the Unity SDK with initialisation only, plus the `manifest.xml`. The itch.io build stays untouched.
4. The `.wab` goes to internal testing (up to 100 testers), then production review (up to 7 days).
The Android route is cheaper in money but reopens APK work, which Ishaan stopped. ARM through Intel Bridge on an untested open world is a
performance risk.

## Checklist: itch.io Windows

| Item | Status | Evidence |
|---|---|---|
| Windows player build exists | NOT READY | only Linux builds in `Build/Kesar/` |
| Release (non-development) build | NOT READY | `LICENCE_AUDIT.md` B1 |
| Review tools and stats plate off | NOT READY | B2; `KesarReviewTools.cs` |
| Delivery jobs, title card, pay, chai | NOT READY | `Docs/demo/jobs/DEMO_JOBS.md` "Nothing here is built" |
| Save and continue | UNKNOWN | FP1.5 code "NOT YET TESTED" (commit ae2d4c82); no Windows run; Windows has no `Play_Kesar.sh`, so the save goes to `LocalLow\DefaultCompany\Mini_FPS_Shooting_Game\Kesar` |
| Offline, measured | NOT READY | B3; B9 (`LICENCE_AUDIT.md`) |
| Windows firewall prompt from the loopback host | UNKNOWN | first Windows run |
| Licences cleared | NOT READY | B4, B5 need Ishaan; then READY |
| Credits, privacy note, OFL texts in the zip | READY (drafts) | `CREDITS.txt`, `PRIVACY.md`, `PUBLISH_CHECKLIST.md` |
| Unsigned exe (SmartScreen warning) | NEEDS ISHAAN | accept and explain on the page (no cost), or buy a certificate |
| Played once on Windows | NOT READY | B8 |
| Narrow-lane block KC-15 | NEEDS ISHAAN | B7 |
| itch.io account, page, upload | NEEDS ISHAAN | `PUBLISH_CHECKLIST.md` section 4 |

## Checklist: itch.io Linux

| Item | Status | Evidence |
|---|---|---|
| Linux player build | READY (prototype) / NOT READY (demo) | `Build/Kesar/Linux-fp14b1` runs on Ishaan's laptop (FP1.4b accepted 2026-12-21); the demo content is not built |
| Release build, review tools off, offline measured | NOT READY | B1, B2, B3, B9 |
| Launcher keeps saves in `~/.local/share/KesarGame` | READY (code) / UNKNOWN (tests) | `Tools/kesar-play.sh`; FP1.5 tests not run |
| Execute bit after a browser download | NOT READY | needs the README line or butler (`PUBLISH_CHECKLIST.md`) |
| Vulkan and X11 | READY on one machine | player log: Intel Core Ultra 5 125H, Ubuntu 26.04, Vulkan, x11 |
| Other distributions and GPUs | UNKNOWN | never tested |
| Licences, credits, page, upload | as Windows | |

## Checklist: Google Play Games on PC

| Item | Status | Evidence |
|---|---|---|
| Play Console developer account | NEEDS ISHAAN | not known whether he has one or when it was made (G9 date rule) |
| Onboarding with Google (native PC) | NEEDS ISHAAN | email google-play-games-pc@google.com (G5, G7); no published timeline |
| Package name | NEEDS ISHAAN | Android id is `com.ishaankaneria.minifpsshootinggame` (`ProjectSettings.asset`); Standalone id is the Unity template default; one Play package per game (G7 note: one package serves either the Android or the native build on PC) |
| IL2CPP Windows build | NOT READY | project Standalone backend is Mono (only `Android: 1` set); a Linux Studio probably cannot cross-build IL2CPP for Windows (**to confirm**) |
| Authenticode signing certificate | NEEDS ISHAAN | money; G5 |
| Play Games PC Unity SDK (initialisation only) | NOT READY, and NEEDS ISHAAN | an added SDK needs his approval; offline conflict 1 |
| `.wab` with the Play publishing tool (Windows-only) | NOT READY | G7 |
| Store listing, PC hardware requirements, review-policy agreement | NEEDS ISHAAN | G7 |
| Data safety form from a measured traffic audit | NOT READY | B3 |
| Internal test, then production review (up to 7 days) | NOT READY | G7 |
| 12 testers for 14 days (new personal account) | UNKNOWN | G9; whether it applies to native PC is not stated |
| Android route instead | NOT READY | APK work stopped 2026-12-15; ARM only; touchscreen feature removal (G3) |
| **By 31 December 2026** | **NOT POSSIBLE** | onboarding and certificate alone take longer than 9 days; review up to 7 days |
