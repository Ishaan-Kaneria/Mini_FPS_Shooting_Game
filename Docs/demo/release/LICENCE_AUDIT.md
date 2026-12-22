# Licence audit: Kesar free PC demo (itch.io)

Written 2026-12-22 for the free Windows and Linux demo, due 31 December 2026. This is paperwork only: nothing was built, run or changed.

**What was audited.** There is no demo build yet. This audit covers the accepted prototype build `Build/Kesar/Linux-fp14b1/`
(made 2026-12-21: Kesar.unity plus 9 tile scenes, read from `Kesar_Data/globalgamemanagers`). It also covers what the Kesar scenes and
every `Resources` folder pull in. Unity puts everything in a `Resources` folder into every build, whatever the scenes are.
The traces come from the scene and asset files' GUID links (a script in the scratchpad, read-only), from `Build/Kesar/kesar-needs.txt`
(746 files) and from text strings found in `Kesar_Data/resources.assets`. **Run this audit again on the final demo build.** The delivery
jobs, the title card and new audio (`Docs/demo/audio`) are not in this build yet.

## Blockers and decisions (read first)

| # | What | Why it matters | Who / what to do |
|---|---|---|---|
| B1 | **The audited build is a Development build.** `boot.config` has `player-connection-mode=Listen` and the Studio's IP addresses (10.40.3.244, 172.17.0.1). The player log shows `Started UDP target info broadcast on [225.0.0.222:54997]`. The pictures carry the "Development Build" watermark, and the folder has `*_s.debug`, `.pdb` and `Kesar_BackUpThisFolder_ButDontShipItWithYourGame`. | A development player sends a UDP broadcast on the local network. That breaks the offline rule ("offline play never leaves the device", CLAUDE.md "Platforms"). It also leaks build-machine addresses. | The build session makes a **non-development release build** (Development Build off, Autoconnect Profiler off, Script Debugging off). The debug folders are never zipped. **Must fix.** |
| B2 | **The review tools are in the build:** the F3 statistics plate (on by default: fps, draw calls, memory), 1-4 teleports, H/V/L haze toggles, P pictures and the F1 help. | UI rule: no developer logs on the player's screen. The demo design already says `kesar.review_tools: false` (`Docs/demo/jobs/DEMO_JOBS.md`). That is not built yet. | Build session. **Must fix.** |
| B3 | **Network traffic is not measured.** The rule wants Data Safety and privacy answers from a measured traffic audit (`Docs/MULTIPLAYER.md` "Network and privacy"), never assumed. In `ProjectSettings/UnityConnectSettings.asset`, analytics, crash reporting, performance reporting, ads and purchasing are off. But `InsightsSettings.m_EngineDiagnosticsEnabled: 1` is set, and the project has a `cloudProjectId`. Netcode for GameObjects and Unity Transport are in the build. Kesar's people and save code ask `NetSession` (the solo host binds 127.0.0.1 only). | `PRIVACY.md` says "nothing leaves your computer". That must be true and measured before it is published. | Build session: turn Diagnostics off (Project Settings > Services > Diagnostics, or the build profile), then run one traffic capture of the release build on Linux (and Windows if possible). Expect no packets other than loopback. **Must do before publishing the privacy note.** |
| B4 | **AI-generated textures.** Many building, shop and street textures were made by Codex with OpenAI image generation: `Docs/optimisation/TEXTURE_DELIVERY_2026-12-15.md` line 3, `BuildingApproval/PatelKirana_01_Review/SurfacePack_01/Prompts.txt` and `Interiors/Textures/Prompts.txt`, and `BuildingApproval/DesertMixedUse_Textures_v5/README.txt` ("ImageGen"). They are in the shop and street atlases that ship (`Assets/FPSKit_Generated/PatelShop/PackAtlas.png`, `PackDecals.png`, `StreetSet/SetAtlas.png`, ...). | OpenAI's terms give the user ownership of output, and you may not claim it was human-made (https://openai.com/policies/terms-of-use/). itch.io asks creators to "accurately tag your project if it contains materials produced by generative AI" in the project's AI Disclosure section (https://itch.io/docs/creators/quality-guidelines). Shipping is allowed. Hiding it is not. | **Ishaan:** tick the AI disclosure on itch.io (graphics: yes; code: his call, since Claude/Codex wrote it). The store text in `STORE_PAGE.md` says so plainly. |
| B5 | **Asset Store packs ship through `Resources`, though the demo does not use them:** Survivalist vest textures (`Assets/Survivalist/Texture/Equip/T_Military_Vest1_*`), Starter Assets walk/run clips (inside `Assets/Survivalist/StarterAssets`), the Low Poly Shooter Pack (Free Sample) first-person motion, sampled into `FirstPersonClips.asset` (14 clip names found in `resources.assets`), 41 Mixamo rifle/idle clips, and the Flooded Grounds TreeCreator shaders. | The Standard Unity Asset Store EULA lets them ship embedded in a game, free or paid (https://unity.com/legal/as-terms 2.2.1). **But nothing in the project shows that Survivalist came from the Asset Store or who published it**, so it is "unclear" until Ishaan confirms. All of them are dead weight in a demo with no combat. | **Ishaan:** confirm Survivalist and Low Poly Shooter Pack are in his Asset Store "My Assets" list. **Build session (recommended):** leave the combat `Resources` out of the demo build, so they never ship. |
| B6 | **Window title and save folder say `Mini_FPS_Shooting_Game` / `DefaultCompany`** (`ProjectSettings.asset` lines 15-16; `Kesar_Data/app.info`). | The players see the window title. The save folder on Windows is `...\LocalLow\DefaultCompany\Mini_FPS_Shooting_Game\`. The project rule says **never change companyName or productName**: it orphans the web saves. | **Ishaan's decision:** keep it for the demo (the store text explains it), or let the rules keeper allow a demo-only build override. |
| B7 | **The narrow-lane block (KC-15)** is "must fix before a public release" in `Docs/RELEASE_CHECKLIST.md`. | A free itch.io demo is a public release. | **Ishaan's decision:** fix it first, or accept it for the demo and list it under known problems (the draft lists it). |
| B8 | **The Windows build has never been made or run.** | Licences are the same, but shaders, paths and the save folder are untested. | Build session plus one play on a Windows PC (Ishaan or a friend). Otherwise mark Windows "untested" on the page (the draft does). |

| B9 | **A remote-control server package ships in the player.** `com.unity.pipeline` 0.7.0-exp.1 (experimental) puts `Unity.Pipeline.dll`, an IL interpreter and Roslyn into `Kesar_Data/Managed`. Its own description: "allows application (cli, agent or other) to connect to the editor or a running game and execute commands". `Runtime/Common/BasePipelineServer.cs` runs an `HttpListener` on ports 7900-7999 in a Player. The bootstrap runs before scene load and starts it only if a baked `RuntimePipelineConfig` exists. No such config was found in `resources.assets`, and the parts that edit code are behind `DEVELOPMENT_BUILD || ENABLE_RUNTIME_PIPELINE`. `MCPForUnity.Runtime.dll` (Coplay unity-mcp) also ships. Its runtime folder holds helpers only, with no networking code found. | A listening local server breaks the offline rule. It would also let other software on the PC run commands in the game. Even switched off, it is dead code from a development tool. | Build session: leave `com.unity.pipeline` and `com.coplaydev.unity-mcp` out of the demo player (a build profile without them, or strip their runtime assemblies), or prove with the B3 traffic check that no port opens. **Must fix or prove.** |
| B10 | **Audio v2 (Antigravity) is mostly Freesound recordings.** `VehicleApproval/KesarVehicles_v1/Audio_v2/Sources.md` lists 41 Freesound sounds as CC0. Spot-checked on freesound.org on 2026-12-22, all four said "Creative Commons 0": 164213 (city morning ambience), 459964 (footsteps concrete), 406635 (door slam), 488058 (city crickets). 37 are unchecked, and one comes from a deleted user (164667, a gunshot; combat, not in the demo). | CC0 allows shipping with no credit. A listing is a claim, though. A sound may be re-licensed or come from a deleted account, so each ID used in the demo must be checked before release. | Audio helper: check every Freesound ID used in the demo and record the date. Drop any that is not CC0. None of Audio v2 is in the fp14b1 build: the `Assets/Audio/SFX/footstep_01.wav` checksum differs from the v2 file. |

Not blockers: the three car packs and the industrial art pack are **not** in the Kesar build. They are not in the scene list or in the
dependency traces, and none of their names appear in `resources.assets`. The `Assets/Resources/Car/*` and `Audio/Car*` files are the project's own.
Poly Haven (CC0) is not used by Kesar either.

## Asset table

Legend for "ships": **yes** = free to ship as is; **yes, credit** = ships, the licence asks for a notice; **unclear** = no evidence yet;
**no** = must not ship. "In build" = found in the fp14b1 build or its dependency trace.

| Asset / pack | Where | In build | Source | Licence | Ships in free demo | Credit needed | Evidence |
|---|---|---|---|---|---|---|---|
| Kesar buildings (22 designs, 825 placed), streets, terrain, materials, meshes | `Assets/FPSKit_Generated/Kesar/` (699 files), `PatelShop/`, `StreetSet/` | yes | Made for this project (Blender, generators, Codex) | Own work | yes | none (optional: credit Ishaan) | `LICENSES.md`; `BuildingApproval/`; `Tools/blender/shop_optimise.py` |
| Shop, wall and street textures made with OpenAI image generation (by Codex) | packed into `PatelShop/PackAtlas.png`, `PackDecals.png`, `StreetSet/SetAtlas.png`, `Assets/Art/Library/*` | yes | OpenAI image generation | OpenAI Terms of Use: user owns the output; must not present it as human-made | yes, **with itch.io AI disclosure** | none legally; disclose AI | `Docs/optimisation/TEXTURE_DELIVERY_2026-12-15.md`; `Prompts.txt` files; https://openai.com/policies/terms-of-use/ |
| Shop goods and sign artwork (labels such as SABAR, NARMADA, PATEL PROVISION STORE) | in `PackAtlas.png` | yes | Invented names, partly AI-drawn | see above | yes; **to confirm:** a person checks that no label copies a real trademark (a quick look found none) | none | preview of `PackAtlas.png` |
| Street materials (asphalt, paving, kerb, drains, decals) | `Assets/Art/Library/` (Asphalt, Street, Drainage, Decal) | yes (road textures in `Kesar/Materials`) | Codex for this project | Own work (see AI row: they may be image-generated, so cover them by the same disclosure) | yes | none | `LICENSES.md` |
| `Assets/Art/Library/Roofing`, `Rust`, new Decal and Street files | same | **to confirm** (untracked in git; not in the 18 Dec trace) | not recorded | **not in LICENSES.md** | unclear until recorded | ? | `git status` (untracked) |
| Kesar citizens Male A/B, Female A/B | `Assets/Characters/KesarCitizens/`, `Assets/Resources/KesarPeople/*.prefab`, `FPSKit_Generated/KesarPeople/` | yes | MakeHuman assets via MPFB 2.0.18 (the GPL add-on is not shipped) | CC0 1.0 | yes | none (courtesy credit to MakeHuman) | `LICENSES.md`; `CharacterApproval/KesarCitizens_v1/README.md`; https://static.makehumancommunity.org/about/license.html |
| Player body (HumanSoldier) | `Assets/Characters/HumanSoldier/` | yes (via `Resources/PlayerBodySettings`, `BodyDamage`) | MPFB / MakeHuman | CC0 1.0 | yes | none | `LICENSES.md` |
| Mixamo animations (Idle_Breathing, Idle_LookAround, Idle_WeightShift, Life_Cower, 36 Rifle moves, Kick_Front) | `Assets/Animations/Mixamo/` | yes (via citizen prefabs and `Resources`) | Adobe Mixamo | Adobe: "royalty free for personal, commercial, and non-profit projects, including ... video games". You must not distribute the raw files; they ship only as Unity-serialised clips. No credit required. | yes | none required | https://helpx.adobe.com/creative-cloud/faq/mixamo-faq.html (Adobe help page; the direct fetch was refused, so the wording comes from search copies of the page and the Adobe community FAQ). **To confirm:** Ishaan reads the page once in a browser. |
| Starter Assets walk/run clips (`Locomotion--Walk_N`, `Run_N`) | `Assets/Survivalist/StarterAssets/ThirdPersonController/Character/Animations/` | yes | Unity Technologies | Unity Companion License (`Assets/Survivalist/StarterAssets/license.txt`) | yes (Unity Companion License allows use in Unity projects) | none | `license.txt`; https://unity3d.com/legal/licenses/Unity_Companion_License |
| Survivalist pack (vest texture `T_Military_Vest1_Skin2_color`, `_nmap`) | `Assets/Survivalist/Texture/Equip/` | yes (via `Resources/BodyDamage`, Soldier `Vest1_Skin2.mat`) | Probably an Unity Asset Store pack; publisher not recorded | Standard Unity Asset Store EULA **if** bought or claimed there | **unclear** (B5) | none under the EULA | `Docs/ASSET_OPTIMIZATION.md` line 81; packs repo note in `Docs/HANDBOOK.md` |
| Low Poly Shooter Pack (Free Sample), Infima Games: first-person motion sampled into data | `Assets/FPSKit_Generated/Resources/FirstPersonClips.asset` | yes (14 clip names in `resources.assets`) | Unity Asset Store | Standard Unity Asset Store EULA | yes, if Ishaan holds it in his Asset Store account (B5) | none | `Docs/DESIGN_NOTES.md` line 3125; https://unity.com/legal/as-terms |
| Flooded Grounds TreeCreator shaders | `Assets/Fairground/ThirdParty/FloodedGrounds/Resources/TreeCreator/` | yes (in a `Resources` folder) | Unity Asset Store pack "Flooded Grounds" | Standard Unity Asset Store EULA | yes (B5: better left out) | none | `Docs/DESIGN_NOTES.md` lines 2642-2645 |
| Barlow fonts (UI, sign glyphs) | `Assets/UI/Fonts/`, TMP assets in `FPSKit_Generated/UI/Fonts/`, `Assets/UI/Kesar/SignGlyphs.png` (rendered by `Tools/kesar-sign-glyphs.py`) | yes | The Barlow Project Authors | SIL OFL 1.1 | yes, credit | "Copyright 2017 The Barlow Project Authors"; include OFL text | `Assets/UI/Fonts/OFL-Barlow.txt` |
| Silkscreen Bold, Pixelify Sans (Kesar UI) | `Assets/Resources/KesarUI/Fonts/` | yes | Google Fonts | SIL OFL 1.1 | yes, credit | copyright lines + OFL text | `Silkscreen_OFL.txt`, `PixelifySans_OFL.txt` beside them |
| Liberation Sans (TextMesh Pro default font) | `Assets/TextMesh Pro/Resources/Fonts & Materials/` | yes ("Copyright (c) 2012 Red Hat, Inc." found in `resources.assets`) | Red Hat | SIL OFL 1.1 | yes, credit | copyright line + OFL text | `Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt` |
| DejaVu Sans | lettering baked into the crime-data station textures | not as a font file | fonts-dejavu | Bitstream Vera licence (rendered images only) | yes | none | `LICENSES.md` (last line) |
| Footsteps, landing, breath, heartbeat, UI sounds | `Assets/Audio/SFX/`, `Assets/Audio/UI/` | yes | Made by `Tools/generate-placeholder-audio.py` | Own work | yes | none | the script |
| Car, glass and prop sounds and materials in `Assets/Resources/` | `Assets/Resources/Audio`, `Car`, `Glass` | yes (Resources) | Made here (`Tools/generate-car-audio.py`, `generate-world-audio.py`, `generate-glass-textures.py`) | Own work | yes | none | `LICENSES.md` |
| Demo audio (new) | `Docs/demo/audio/make_demo_audio.py` | not yet | generated | Own work, **to confirm** when built | yes if generated | none | the script |
| Shaders (KesarBuilding, KesarGround, KesarRoad, KesarCitizen, DustySky, RadialAtmosphere) | `Assets/Shaders/` | yes | this project | Own work | yes | none | `Build/Kesar/kesar-needs.txt` |
| Unity engine, URP, TextMesh Pro, Input System, Netcode for GameObjects, Unity Transport | `Kesar_Data/Managed`, `UnityPlayer.so` | yes | Unity Technologies | Unity terms / Unity Companion License | yes | none required; Unity's splash is optional (below) | `Packages/manifest.json` |
| libdecor (Linux window decorations) | `libdecor-0.so.0`, `libdecor-cairo.so` beside the player | yes (Linux) | shipped by Unity's Linux player | MIT (**to confirm** in Unity's third-party notices) | yes | none | build folder |
| Poly Haven models, textures, HDRIs | `Assets/ThirdParty/PolyHaven/`, `Assets/Fairground/ThirdParty/*` | **no** (not in the Kesar trace or the strings) | polyhaven.com | CC0 1.0 | yes if ever used | none | `LICENSES.md` |
| SportCar, RealisticMobileCars RMCar26, Touring Car Pack | `Assets/SportCar`, `Assets/RealisticMobileCars - Pro3DModels`, `Assets/Tourung Car Pack` | **no** (confirmed: not in scenes, the `Resources` trace or `resources.assets` strings) | Asset Store authors | no licence file in the project | not needed for the demo; **unclear** for later releases | ? | `LICENSES.md` row 4 |
| Industrial art pack | `Assets/RPG_FPS_game_assets_industrial/` | **no** | Asset Store | Asset Store EULA (assumed) | not in demo | - | not in any trace |
| Reference photos (Wikimedia, CC BY / BY-SA) | `Build/Realism/reference*` | **no** (git-ignored, never built) | Wikimedia Commons | CC BY / BY-SA | must **not** be used in store screenshots or the build | - | `LICENSES.md` |

## Audio (everything that could be redistributed)

| Audio | Where | In fp14b1 build | Source | Licence | Ships in demo | Evidence |
|---|---|---|---|---|---|---|
| Footsteps, land, breath, heartbeat, UI clicks, star, purchase, `arena_bed` ambience, `menu_loop` music | `Assets/Audio/SFX`, `UI`, `Ambience`, `Music` | footsteps, land, UI, breath (yes) | `Tools/generate-placeholder-audio.py` (synthesised) | Own work | yes | the script (lines 161-164, 263, 276-526, 337) |
| Car, glass, prop and horn sounds | `Assets/Resources/Audio/` | yes (Resources) | `Tools/generate-car-audio.py`, `generate-world-audio.py` | Own work | yes | `LICENSES.md` |
| Gunfire and reload recordings | `Assets/Audio/SFX/Recorded/` | no (combat) | The Free Firearm Sound Library | CC0 per `Docs/DESIGN_NOTES.md` line 1147; **not in `LICENSES.md`** | not in the demo; add to `LICENSES.md` before any combat release | DESIGN_NOTES 1147 |
| Enemy voices | `Assets/Audio/SFX/Voice/` | no (combat) | OpenGameArt ("Male ..." packs, "80 CC0 creature SFX" by rubberduck) | CC0 per `Docs/DESIGN_NOTES.md` lines 1142-1144; **not in `LICENSES.md`** | not in the demo | DESIGN_NOTES 1142 |
| Audio v2 (Antigravity), 222 WAV in 9 groups | `VehicleApproval/KesarVehicles_v1/Audio_v2/WAV/` | no | "Sample-based" and "Hybrid" cues are edited Freesound previews (41 IDs in `Sources.md`, mapped per cue in `Events.csv`); "Synthetic" layers come from Kesar Audio v1 (own) | CC0 as claimed in `Sources.md`; 4 of 41 confirmed on freesound.org 2026-12-22 | yes once each used ID is confirmed CC0 (B10); a credit list is courtesy, not required | `Sources.md`, `Notes.md`, `Events.csv` |
| Demo audio (new) | `Docs/demo/audio/` | no | audio helper | to be recorded per sound by that helper | only with a source and licence for every file | `make_demo_audio.py` |

Audio v2 groups relevant to the demo: Ambience (7 cues: 6 sample-based, 1 hybrid), Movement (footsteps on concrete, sand, gravel, wood,
metal, grass, water: hybrid on Freesound 459964, 521587, 505831, 459970, 492020, 50623), Surfaces (door open/close from 406635), and
Interface (21 hybrid). Leave Combat, Glass-on-gunshot and the siren (746302) out of the demo.

## Packages and plugins in the player (`Packages/manifest.json`, `Kesar_Data/Managed`)

| Package / assembly | Ships | Licence | Ships in demo | Note |
|---|---|---|---|---|
| Unity engine modules, URP 17.6.0, Input System 1.20.0, AI Navigation, Mathematics, Burst (`lib_burst_generated.so`), Collections, TextMesh Pro/uGUI, Timeline, Addressables, ResourceManager, ScriptableBuildPipeline | yes | Unity terms / Unity Companion License | yes | |
| Netcode for GameObjects 2.14.0, Unity Transport 2.7.5 | yes | Unity Companion License | yes | solo host on 127.0.0.1 only; proven by the B3 check |
| `Newtonsoft.Json.dll` (com.unity.nuget.newtonsoft-json) | yes | Unity Companion License (its `LICENSE.md`) | yes | |
| ProBuilder 6.1.2 runtime (`Unity.ProBuilder*.dll`) | yes | Unity Companion License | yes | not used by Kesar at runtime (to confirm); harmless |
| Recorder 5.1.7 (`Unity.Recorder*.dll`) | yes | Unity Companion License | yes, but better removed | a development tool |
| `com.unity.pipeline` 0.7.0-exp.1 + Roslyn (`UnityPipeline.Microsoft.CodeAnalysis*.dll`, System.Collections.Immutable, System.Reflection.Metadata) | yes | Unity Package Distribution License; Roslyn and the System libraries MIT (its `Third Party Notices.md`) | **remove (B9)** | if it ships, its MIT notices must go in the zip |
| `MCPForUnity.Runtime.dll` (com.coplaydev.unity-mcp v10.0.0, Git) | yes | licence at https://github.com/CoplayDev/unity-mcp/blob/main/LICENSE (**not read; to confirm**) | **remove (B9)** | editor automation tool |
| `com.unity.modules.unityanalytics` and `UnityAnalytics*Module.dll` | yes (engine module) | Unity | yes, if the B3 check shows no traffic | analytics switched off in `UnityConnectSettings` |
| `Assets/Plugins/Roslyn/*.dll` | not found in `Managed` under these names | MIT (Roslyn) | n/a | check again on the final build |
| `libdecor-0.so.0`, `libdecor-cairo.so` | yes (Linux) | MIT (to confirm) | yes | |

## Unity Personal

- **Eligibility:** Unity Personal is for individuals and small organisations with "less than $200K USD of revenue and funds raised in the last
  12 months" (https://unity.com/products/unity-personal). A free demo has no revenue. **Ishaan confirms** he is under the limit.
- **Splash screen:** from Unity 6, Personal-plan users may turn off or customise the "Made with Unity" splash (Unity support article
  https://support.unity.com/hc/en-us/articles/212165803 and the Unity 6 release notes, as quoted in search results; **to confirm** by
  opening the article). The project now has `m_ShowUnitySplashScreen: 1` and `m_ShowUnitySplashLogo: 1`. Keeping it is always allowed.
  Removing it is **Ishaan's choice**.
- No royalty, no runtime fee for this demo.

## To confirm (facts not proven here)

1. Survivalist publisher and that Ishaan acquired it on the Asset Store (B5).
2. The provenance of the untracked `Assets/Art/Library/Roofing`, `Rust` and new decal files. Add them to `LICENSES.md` if they ship.
3. Mixamo and Unity splash wording, read once in a browser (my direct fetch of Adobe's page was refused).
4. The final demo build's contents: rerun the scene and `Resources` trace, plus `strings` over `resources.assets` and `sharedassets*.assets`.
5. No real trademark on any goods label or shop sign (one person's look at `PackAtlas.png`).
