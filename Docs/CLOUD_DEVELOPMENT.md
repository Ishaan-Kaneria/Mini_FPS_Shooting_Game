# Cloud development (Lightning AI Studio)

Heavy, headless Unity work runs on a free Lightning AI Studio instead of the laptop (which overheats: 100 C, fans at 0 RPM on
2026-12-06). The laptop keeps editing, git, Codex, reviewing assets, interactive play and every rendering or device
benchmark. Set up 2026-12-06. Measurements: "Measured" below; the current state: "Status".

## The machine

Free CPU Studio `unity-fps-development`: Ubuntu 24.04, 4 vCPU (AMD EPYC 7B13), memory limit 14.6 GB (cgroup), about 320 GB
disk, no GPU. Unity 6000.6.0f1 (f7f8ed4d1e24) at `~/UnityCloud/Editor/Unity`, Linux module only, Student licence through
Unity Hub (Hub shows a serial-key warning for the located editor; command-line runs work; not "resolved"). Home is
`/teamspace/studios/this_studio` (Lightning's studio filesystem). Login shell zsh; every script runs `bash -lc`. `sudo` works.
Xvfb `:99` + Fluxbox + noVNC exist for the occasional look, only through the private SSH tunnel; never exposed publicly.
**No paid machine, GPU or credits without Ishaan's explicit approval.**

## Commands (laptop)

| Command | Does |
|---|---|
| `Tools/Cloud/cloud-status.sh` | reachable?, free disk/memory, other editors, Library size, persistence markers, newest jobs |
| `Tools/Cloud/cloud-sync.sh --dry-run` / `cloud-sync.sh` | preview / send the working tree (see "Sync") |
| `Tools/Cloud/cloud-build.sh linux [menu\|desert\|settings\|paths] [--dev] [--wait]` | player build (`FPSKitCloudBuild.Linux`) |
| `Tools/Cloud/cloud-test.sh [--wait] [Verify...]` | headless checks, one Unity process each (default: a quick set) |
| `Tools/Cloud/cloud-unity.sh [--wait] <kind> <FPSKitBatch.Method>... [-- args]` | any batch method as one job |
| `Tools/Cloud/cloud-wait.sh <id>` | waits silently (one SSH call a minute), prints the summary; exit 0 = passed |
| `Tools/Cloud/cloud-logs.sh [id]` | the lines that matter from each Unity log (never the whole log) + summary |
| `Tools/Cloud/cloud-fetch.sh [id] [--no-build]` | build, report, logs, samples -> `Build/Cloud/<id>/` (git-ignored) |
| `Tools/Cloud/cloud-stop.sh <id>` | cancels that job's own process tree only |

The SSH destination lives in `Tools/Cloud/cloud.local.conf` (git-ignored; `FPSKIT_CLOUD_HOST=<user>@ssh.lightning.ai`) or the
environment; the key stays in `~/.ssh`. Connections are shared for 10 min. SSH from Claude Code needs the sandbox off.

Typical turn: `cloud-sync.sh` -> `cloud-test.sh` or `cloud-build.sh linux ...` (returns a job id at once) -> run
`cloud-wait.sh <id>` as a background task (no tokens while waiting) -> `cloud-logs.sh <id>` on failure, `cloud-fetch.sh <id>`
for artifacts.

## Remote layout

`~/FPSKitCloud/` (persistent studio filesystem): `Project/` (the synced copy + its own persistent `Library/`), `Builds/<job>/`,
`Reports/<job>.json`, `Logs/<job>-<step>.log`, `Jobs/<job>/` (status, steps, usage.csv, summary.txt), `Artifacts/`,
`Backups/sync-<time>/` (files a sync removed or overwrote; newest 5 kept), `bin/fpskit-job.sh` (the runner, installed by
each sync from `Tools/Cloud/remote/`). `~/UnityCloud/` (editor, CloudTest) is never touched.

## Sync

rsync over SSH (rsync installed on the Studio with apt; `cloud-sync.sh` needs it there). One way, laptop -> Studio; nothing
is ever written back into the laptop's sources. Sends `Assets/ Packages/ ProjectSettings/ Tools/` from the working tree, so
uncommitted files and LFS files' real contents go too (no commit or push needed). Exclusions: `Tools/Cloud/sync-exclude.txt`
(secrets, mocap venv, the three unused packs Rowlan/AllSkyFree/Screenshots, which no asset references). Library/, Temp/,
Logs/, obj/, Build/, UserSettings/, .git/ and personal saves (outside the project) are never sent. Removals and overwrites on
the Studio are moved into `Backups/`, never deleted outright. Refuses while a job runs. History: `Build/Cloud/sync-history.csv`.
**Refuses while any file under Assets/Packages/ProjectSettings is an unresolved Git LFS pointer** (exit 6; restore with
`git lfs checkout <path>`). The one found (`Glyphs Atlas.png`, the TMP glyph sprite sheet) broke eight checks on the fresh
Studio Library; restored from the local LFS store 2026-12-07 (SHA-256 = its LFS oid, `.meta` and GUID unchanged).
Also sent: **`UserSettings/Search.index`** (287 bytes; relative roots `Assets`, `Packages`, no paths, names or tokens; the
same on any machine). Without it the editor throws in `SearchDatabase.GetDefaultSearchDatabase` at every start-up, which the
play-mode checks count as a failure. Unity writes it only from the Search onboarding wizard of an interactive editor, so a
fresh machine never gets it. `Search.settings` (the Search window's UI preferences) is not needed and is not sent.
**Not sent:** `Assets/FPSKit_Generated/Stream/` (git-ignored, about 290 MB; the Studio builds its own with
`BuildDesertStreamPatch`, and excluded paths are never removed by `--delete`).

## Jobs and safety

- **One Unity job at a time** (flock on `Jobs/unity.lock`); a second start is refused (exit 3) with the running job's id.
- **Preflight** before each job: at least 25 GB disk and 5 GB memory free, Unity present, project synced, **no other Unity
  editor on the Studio** (one Student seat). The laptop scripts also refuse while a Unity editor for this project is open on
  the laptop (`FPSKIT_CLOUD_ALLOW_LOCAL_EDITOR=1` overrides, only if the licence allows it). Licensing is never bypassed.
- Jobs run detached (`setsid nohup`), survive SSH drops, and are found again by id. A job whose runner died or whose Studio
  restarted reads `interrupted`. 4 h limit per Unity process (`FPSKIT_STEP_TIMEOUT`).
- **Retries:** once, after 30 s, only for transient licensing-client or package-manager start-up failures. Compile errors,
  build failures, licence errors, timeouts: never retried; the job stops at the first failure.
- Cancel = TERM to the job's own process tree (Unity leaves its session, so groups are not used), KILL after 60 s. Nothing else is ever killed.
- **Studio unreachable** (asleep, stopped, no network): scripts say so (exit 255) and stop. Heavy work is **never** moved back
  to the laptop automatically; the laptop's heat guard (`Tools/unity-batch.sh`, `Tools/heat.sh`) is unchanged for local runs.
- Each job samples every 5 s: CPU busy %, container memory, Unity tree RSS, disk free (`usage.csv`; peaks in `summary.txt`).

## What runs where

| Work | Where | Why |
|---|---|---|
| Compile checks, `Verify*` checks that run locally without `UNITY_GRAPHICS=1` (incl. play-mode ones) | cloud | `-nographics` is how they already run |
| Asset import, texture compression (ASTC/ETC/DXT are CPU encoders), mesh simplification / LOD generation, import-setting pilots | cloud | CPU only |
| Scene builders, world/tile generation, stream slicing (`BuildDesertStreamPatch`) | cloud | CPU; but builders that also render previews need graphics (see below) |
| Linux player builds (shader compilation is CPU), Addressables builds | cloud | CPU |
| Android builds | cloud, **after** the Android module is installed (Phase E) | |
| Multiplayer process tests (several `-batchmode -nographics` players) | cloud | logic only; 4 vCPU limits how many |
| Screenshots, before/after comparison shots, `CaptureViews`, dashboard/store previews, `UNITY_GRAPHICS=1` jobs | **laptop** (for now) | no GPU; Xvfb + Mesa software GL might render them, slowly: untested |
| Light baking (APV, lightmaps) | laptop (untested on cloud) | GPU baker; CPU fallback unmeasured |
| FPS, frame time, GPU time, resident GPU memory, walk benchmarks, Android device tests | **laptop / phone only** | cloud CPU numbers say nothing about Android or integrated graphics |

Cloud timings compare only with cloud timings; real rendering and device benchmarks stay separate.

## Android (installed 2026-12-06 on the Studio)

Same versions as the laptop's editor (`~/Unity/Hub/Editor/6000.6.0f1/modules.json`): Android Build Support module for
6000.6.0f1 (Linux target installer from download.unity3d.com, changeset f7f8ed4d1e24), **OpenJDK 17.0.18+8**, **NDK r27c**
(27.2.12479018), SDK build-tools 36.0.0, platform-tools 36.0.0, platforms 34 / 36 / 37.0, command-line tools 16.0. About
1.8 GB download, 3.6 GB installed, into `~/UnityCloud/Editor/Data/PlaybackEngines/AndroidPlayer/`. The project targets SDK 36,
min 26. Preferred route: Unity Hub's headless `install-modules` for the located editor; if Hub refuses a located editor,
the same official archives unpacked into the same folders. Signing keys stay off the Studio unless Ishaan decides otherwise:
unsigned/debug-signed cloud APKs, release signing on the laptop (`FPSKIT_*` env vars). Installed by
`Tools/Cloud/remote/install-android.sh` (approved 2026-12-06: exact versions, official sources, free), plus CMake 3.22.1, which
the build requires and Hub's module list omits.

## Measured

(Append, don't overwrite. Studio = free 4 vCPU; the VM also runs Lightning services outside our container: whole-VM CPU
reads 60-99% busy while our container uses far less, so judge our own CPU from the cgroup, as the job samples now do.)

| 2026-12-06 | Result |
|---|---|
| Upload, laptop -> Studio | 1.9 MB/s raw |
| Initial sync | 10,650 files, 6,082 MB in 28.4 min (3,292 MB sent with zstd) |
| Incremental sync, nothing changed | 5-6 s, 0.4 MB |
| Cold import + compile (`CompileCheck`, empty Library) | **passed, 14.8 min**; Library 3.9 GB; our CPU avg 39% of 4 |
| Cold Linux menu build (`cloud-build.sh linux menu`) | **passed, 39.9 min**; URP Lit's forward pass alone 588 variants at ~21 variants/min; our CPU avg 51%, peak 58%; Unity tree RSS about 5 GB (manual reading) |
| Local reference (laptop records, `Build/Perf/heat.log`) | warm `CompileCheck` median 0.8 min (15 runs); warm desert player builds 70-79 s when not throttled; the 2026-12-06 local bench build froze for heat for 1 h 40 min and was stopped |

| Warm Linux menu build (2026-12-06 overnight) | **passed, 49 s** (BuildPipeline 12 s); 0 shaders compiled (built shader data reused outright); Unity tree 3.6 GB RSS; disk 0.04 GB read / 0.21 GB written |
| Cold build's shaders | 1,790 variants after stripping, all compiled: 8,564 s CPU in 2,267 s of pass wall time (about 3.8 of 4 cores busy while compiling); the rest of the build is mostly single-threaded packaging, hence our 52% average |
| Persistence after the Studio stopped overnight (restarted 2026-12-07) | kept: the studio folder (`~/FPSKitCloud`, Library 4.3 GB, builds, logs), `/home/zeus`, the editor's Android module, apt-installed rsync; gone: `/tmp`, `/usr/local/share` |

Overnight queue `overnight-20261206-1639`: 14 of 18 task groups passed (builds, player smoke runs, asset audit, world flow,
CONTINUE through a full quit, desert baseline, M1.5 drafts compile, Android install); failed: the checks group, both stream
walks (all with a TMP `spriteSheet` missing: `Glyphs Atlas.png` was an unresolved LFS pointer, restored 2026-12-07; the
sync now refuses pointers), and the Android build (CMake 3.22.1 missing; `install-android.sh` now installs it from Google's
manifest, size + SHA-1 checked). `VerifyStatics` fails on four pre-existing read-only statics (see `Docs/STATUS.md`).
Report: `~/FPSKitCloud/Reports/overnight-20261206-1639.md` (copy: `Build/Cloud/overnight-report.md`).

## Overnight queue

`~/FPSKitCloud/bin/overnight.sh start|resume <qid>|status [qid]` (source: `Tools/Cloud/remote/overnight.sh`). Detached; tasks in
order with dependencies; each Unity task through `fpskit-job.sh` (lock, preflight, retries, samples); a checkpoint per task in
`Jobs/<qid>/tasks.tsv`; a failed prerequisite skips its dependants (never reported as passed); independent tasks go on;
`overnight-report.py` writes `Reports/<qid>.md`. If the Studio restarts mid-queue, nothing restarts it by itself:
`overnight.sh resume <qid>` continues from the checkpoint. The Studio's own PlayerPrefs are backed up and restored around
the checks (no player data lives there). M1.5 drafts (recovered to `Build/m15-drafts/` on the laptop after `/tmp` was wiped)
are compiled in the Studio copy only and removed again.

## Status

See the top of `Docs/STATUS.md`. Open: persistence across a Studio restart (unknown until the first restart) (markers placed 2026-12-06; `cloud-status.sh`
reports which survived), Studio auto-sleep behaviour during long jobs, Android module, graphics jobs under Xvfb.
