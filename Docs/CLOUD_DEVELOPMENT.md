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
| `Tools/quick-compile.sh [--editor]` | not a cloud command: a seconds-long compile of `Assets/Scripts` on the laptop with the compiler bundled in the installed editor (no Unity process, no import, no lock). Catches C# mistakes before a Studio round; does not replace `CompileCheck` |

**Shell steps.** A job step written `sh:<command>` runs `bash -c <command>` in the Studio's project copy instead of a Unity
method: same lock, timeout, log (`Logs/<job>-<n>.log`), keep-going and resume rules, `FPSKIT_JOB` and `FPSKIT_ROOT` set,
exit 0 passes; Unity args are not passed to it. Used for the M1.5 net tests and the Linux smoke test, which run the
player builds a previous step made. Settings such as `FPSKIT_KEEP_GOING=1 FPSKIT_AUTO_RESUME=1` are read by
`fpskit-job.sh start` on the Studio (`cloud-unity.sh` passes none), so a job that needs them is started over SSH:
`FPSKIT_KEEP_GOING=1 FPSKIT_AUTO_RESUME=1 ~/FPSKitCloud/bin/fpskit-job.sh start nettest FPSKitBatch.BuildNetTest "sh:Tools/net-test.sh" -- -buildTarget Linux64`.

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

### Sync protection (2026-12-13, approved by Ishaan in the G3a authorisation; tested isolated before use)

Why: on 2026-12-13 a sync moved 2,571 Studio-generated files (`BuildingTypes/`, `Inspection/`) and a Studio-only
`FPSKitBuildingTypes.cs.meta` into `Backups/`, and a later one 160 `WorldG2/` files
(`Docs/proposals/SYNC_EXCLUSION_PROPOSAL.md`). The laptop also holds stale `Inspection/` and `WorldG1/` copies that a sync
would have sent over the Studio's newer builds.

- **Protected generated output** (`sync-exclude.txt`, between `PROTECTED-BEGIN` and `PROTECTED-END`):
  `Assets/FPSKit_Generated/` `BuildingTypes/`, `Inspection/`, `WorldG1/`, `WorldG2/`, `WorldG3a/` and their folder `.meta`s.
  Excluded, so a sync never removes them from the Studio and never sends a laptop copy over them. Sources still sync:
  only those folders are matched. Add a new Studio-generated folder here, never a folder a laptop tool writes.
- **The guard** (in `cloud-sync.sh`): one dry run of exactly the transfer, read before anything is sent (about 2-4 s). It
  refuses when:
  - **exit 7, missing `.meta`:** an asset or folder under `Assets/` would be sent without a `.meta`. Unity would invent a
    GUID on the Studio. When the Studio already has that `.meta`, its GUID is printed: copy it home and commit it.
  - **exit 8, GUID change:** the sync would change the GUID in a `.meta` the Studio already has.
  - **exit 9, unexpected removal:** any removal under `Assets/FPSKit_Generated/`, any `.cs.meta`, or more than 50 files
    (`FPSKIT_SYNC_MAX_DELETES`).

  Each refusal can be overridden for one run, after a look: `FPSKIT_SYNC_ALLOW_MISSING_META=1`,
  `FPSKIT_SYNC_ALLOW_GUID_CHANGE=1`, `FPSKIT_SYNC_ALLOW_DELETES=1`. A dry run (`--dry-run`) runs the same guard.
- **Kept:** `--backup` into `Backups/sync-<time>/` (newest 5), `Preserved/`, the LFS-pointer and running-job refusals.
- **Rollback, one command:** `Tools/Cloud/sync-rollback.sh` turns all of it off: no guard, and the PROTECTED exclusions
  left out. The transfer is then line for line the pre-protection tooling's (tested). `--on` turns it back on, and
  `--status` shows which is in force. The switch is the git-ignored file `Tools/Cloud/sync-protection.off`, so no commit is
  needed. `Tools/Cloud/sync-rollback.sh --restore sync-<time>` puts back on the Studio what that sync moved into
  `Backups/`. It never overwrites newer files, refuses while a job runs, and keeps the backup.
- **Test:** `Tools/Cloud/test-sync-protection.sh` (laptop, seconds, no Unity, no network). It works on a scratch project
  and a scratch "Studio" folder, through a stand-in `ssh` that runs the remote side locally. The real scripts run
  unchanged, and the pre-protection versions come from git (8bc0d386). 21 checks: the dry run before and after (only the
  protected folders differ), sources still sync, Studio output survives, stale copies cannot overwrite, the deletion
  guard and its override, missing `.meta` (including the Studio-GUID hint and folder `.meta`s), GUID preservation,
  backups and restore, `Preserved/` untouched, rollback equivalence, and back on. Result 2026-12-13: **21/21 passed**.
  On the real project a local full listing of `Assets/` (11,773 entries) found no asset without a `.meta`.

## Jobs and safety

- **One Unity job at a time** (flock on `Jobs/unity.lock`); a second start is refused (exit 3) with the running job's id.
- **Preflight** before each job: at least 25 GB disk and 5 GB memory free, Unity present, project synced, **no other Unity
  editor on the Studio** (one Student seat). The laptop scripts also refuse while a Unity editor for this project is open on
  the laptop (`FPSKIT_CLOUD_ALLOW_LOCAL_EDITOR=1` overrides, only if the licence allows it). Licensing is never bypassed.
- Jobs run detached (`setsid nohup`), survive SSH drops, and are found again by id. A job whose runner died or whose Studio
  restarted reads `interrupted`. 4 h limit per Unity process (`FPSKIT_STEP_TIMEOUT`).
- **Retries:** once, after 30 s, only for transient licensing-client or package-manager start-up failures (a licence
  refusal counts as transient only while the activation still matches this machine). Compile errors, build failures, a
  stale licence, timeouts: never retried. A job stops at the first failure; with `FPSKIT_KEEP_GOING=1` (test suites) later
  checks still run, except after a compile error, a licence failure or a start-up failure that survived its retry. A retry
  writes its own log (`<job>-<step>.a2.log`), so the first attempt's error is kept.
- **Licence check** before every job (`fpskit-job.sh licence-check`): refuses with the reason when the Unity activation is
  missing or belongs to another machine id (see "Licence after a restart").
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

**First Android build (2026-12-07, menu only, `cloud-build.sh android`): passed, 123 min cold** (texture re-import for
Android, shaders for Vulkan and GLES3, IL2CPP for two ABIs); the Library grew 5.9 -> 16 GB and keeps all of it, so later
Android builds are incremental. Output: `Builds/<job>/FPSKit.apk` (report `Reports/<job>.json`). Check it with
`bash ~/FPSKitCloud/bin/verify-apk.sh <apk>`: size, ABIs, SDK levels, permissions against the allowed list (INTERNET,
ACCESS_NETWORK_STATE, the app's own receiver permission; anything else fails), signature, 4-byte and 16 KB alignment. The
first APK: 140 MB, arm64-v8a + armeabi-v7a, minSdk 26, targetSdk 36, debug-signed (v2), aligned. That build is the
toolchain proof, not a playable phone build: the playable one goes through `FPSKitBatch`'s Android path (touch layer on
staged scene copies, signing, SDK levels).

## Recovery after a Studio restart

The Studio can stop by itself: 2026-12-07 it stopped at 06:44, four minutes after a two-hour build finished and about four
hours after it was started (cause not recorded; possibly a free-tier session limit), and started again only when an SSH
connection woke it at 06:54. Everything on `/teamspace/studios/this_studio` survives; only the running Unity step is lost.

- `fpskit-job.sh interrupted` lists jobs cut off by a restart; `fpskit-job.sh resume <id>` starts the rest of one (same
  kind, arguments and settings, from the first step with no result; the two jobs point at each other; serialised by a lock).
- Jobs started with `FPSKIT_AUTO_RESUME=1` (every chain job) are resumed automatically: `~/.lightning_studio/on_start.sh`
  calls `bin/on-start-recover.sh` (installed by `remote/install-on-start.sh`, removed with `--remove`), which waits two
  minutes, runs `fpskit-job.sh recover`, then `chain-after.sh resume` for every chain without a report. Log:
  `Jobs/recover.log`. The Studio still has to be started: a stopped Studio does nothing until something wakes it.
- Chains (`remote/chain-after.sh`): every finished stage leaves `Reports/<chain>/stage_<name>`, so a resumed chain skips them
  and follows a resumed job to its end. `chain-after.sh pending` lists unfinished chains.
- Scripts in `bin/` are replaced by rename, never rewritten in place, so a chain reading its script is never corrupted.
- Tested 2026-12-07 on a throwaway folder (a fake Unity): a cut-off chain resumed from its stage, a job cut off after 4 of
  6 steps resumed with the last 2, a second resume refused, the start-up script resumed an auto-resume job.

## Licence after a restart

**What happened (2026-12-08).** After a restart every Unity run failed in 2 s with "No valid Unity Editor license"; the
licensing client logged `Legacy.MachineBinding1: License value (59fe5902...) != Current context (890a0f5f...)`. The Student
licence is a serial activation, bound to `/etc/machine-id`, and the Studio came back with a different machine id. Re-signing
in to the Hub was not enough ("serial number has reached maximum license activations"): the old activation still held the
seat. Ishaan freed it in his Unity account, the licence was added again in the Hub, and the compile check passed (103 s).

**Why the id changes.** The Studio's root filesystem is an overlay rebuilt from Lightning's image at a restart; only
`/teamspace/studios/this_studio` persists. `/etc/machine-id` lives in the image (its date, 2026-12-07 13:34, is neither the
licence activation nor this boot), so most likely Lightning updated the image and the next restart brought the new id. Not
every restart changes it (several on 2026-12-07 did not). Machine facts are recorded in `Reports/machine-<time>.txt`, and
`Jobs/recover.log` prints the id at each start, so the next change is dated.

**Prevention: what is possible on the free machine.**
- **Not done, ever:** writing the old value back into `/etc/machine-id` (or faking any other hardware value). That would get
  round Unity's licence binding, which is not allowed.
- **Done: detect early and say why.** The licence check refuses a job with the reason and the fix; `on-start-recover.sh`
  checks first and resumes nothing while the activation is stale (otherwise a resumed suite fails every step in seconds).
- **Done: a two-minute fix path.** `bin/desktop-up.sh` starts Xvfb, Fluxbox, x11vnc and noVNC bound to 127.0.0.1 with the
  Hub on display :99; from the laptop, `ssh -N -L 127.0.0.1:6080:127.0.0.1:6080 <host>` (its own connection, not the shared
  control socket) and open `http://localhost:6080/vnc.html`. Then: free the old seat in the Unity account (id.unity.com),
  Hub > Settings > Licenses > Add license, run `fpskit-job.sh licence-check`.
- **Possible, needs Ishaan's approval (changes his licence):** returning the activation before a planned stop
  (`Unity -batchmode -quit -returnlicense`). It would not help an unannounced stop (the 4-hour limit), and the Studio has no
  stop hook, so it covers only stops we start ourselves.
- **Not on the free plan:** floating or build-server licences (paid), a machine with a fixed identity (paid).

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
