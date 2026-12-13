# Studio sync exclusions: proposal (2026-12-13, G2) — APPLIED in G3a

Status: **approved by Ishaan in the G3a authorisation (subject to isolated testing), implemented and tested 21/21 on a
scratch project; documented in `Docs/CLOUD_DEVELOPMENT.md` "Sync protection"**, with his additions: GUID preservation,
stale-copy protection, `WorldG3a/`, and a one-command rollback (`Tools/Cloud/sync-rollback.sh`). `BuildingTypes/` is
still not git-ignored: that change is his call. The text below is the original proposal, kept for history.

## What happened

`Tools/Cloud/cloud-sync.sh` mirrors the laptop's `Assets/ Packages/ ProjectSettings/ Tools/ WorldPlan/` to the Studio
with `rsync --delete --backup`: a file on the Studio that is not on the laptop is moved into
`~/FPSKitCloud/Backups/sync-<time>/` (newest 5 kept). Files the Studio *generates* in those folders, and that the laptop
never has, are therefore swept away by the next sync from any session.

| When (laptop time, IST) | Moved off the Studio | Whose | Recovered |
|---|---|---|---|
| 2026-12-13 14:23 (sync-20261213-142340) | 2,571 files: `Assets/FPSKit_Generated/BuildingTypes/*` (23 types incl. KesarCrimeDataStation), `Assets/FPSKit_Generated/Inspection/*`, `Assets/Scripts/Editor/FPSKitBuildingTypes.cs.meta` | the building/walkthrough sessions | preserved to `~/FPSKitCloud/Preserved/sync-20261213-142340/` (4,026 files, 124 MB); the .meta is now tracked (7e8df660) |
| 2026-12-13 15:20 (sync-20261213-152018, G2 round 2) | 160 files: `Assets/FPSKit_Generated/WorldG2/*` | this session's previous job | regenerated in the next job (as designed) |

Two causes: (1) Studio-generated output folders that are not in `sync-exclude.txt` (`BuildingTypes/` is not even
git-ignored, so nothing marks it as generated); (2) a tracked-looking file (`FPSKitBuildingTypes.cs.meta`) that existed
only on the Studio. A `.meta` swept away gives the script a new GUID on re-import, breaking every asset that references it.

## Proposed change (three parts)

### 1. Exclude Studio-generated output (add to `Tools/Cloud/sync-exclude.txt`)

```
# Generated on the Studio and never on the laptop: excluded so a sync neither removes them nor sends a laptop copy over them.
/Assets/FPSKit_Generated/BuildingTypes/        # FPSKitBuildingTypes.ConvertAll (23 types)
/Assets/FPSKit_Generated/BuildingTypes.meta
/Assets/FPSKit_Generated/Inspection/           # walkthrough/inspection builds
/Assets/FPSKit_Generated/Inspection.meta
/Assets/FPSKit_Generated/WorldG1/              # G1 tiles (FPSKitBatch.BuildWorldTiles)
/Assets/FPSKit_Generated/WorldG1.meta
/Assets/FPSKit_Generated/WorldG2/              # G2 terrain A/B (FPSKitBatch.VerifyWorldGenG2)
/Assets/FPSKit_Generated/WorldG2.meta
```

**Why these:** each is regenerable output a Studio job writes, read only by later Studio jobs. The existing pattern
(`Stream/`, `NetTest/`) already works this way. And `BuildingTypes/` should also be git-ignored (with Ishaan's OK),
so it is marked as generated in one place.

**How required files still sync:** the excludes name only generated folders under `Assets/FPSKit_Generated/`. Every
source the generators read (`Assets/Scripts`, `Assets/Art`, `WorldPlan/`, `Tools/`, the tracked `.meta` files) is not
matched and still syncs. A generated folder that a *laptop* tool produces (none of these four) must not be listed.

### 2. A deletion guard in `cloud-sync.sh`

Before the real transfer, run the same rsync with `--dry-run` and count `*deleting` lines **outside** the excluded
folders. If more than 50 (or any `.meta` of a `.cs` file), refuse with the list and the hint
`FPSKIT_SYNC_ALLOW_DELETES=1 Tools/Cloud/cloud-sync.sh` to proceed. Normal edits delete a handful of files; a mass
removal is always a surprise worth a look. Cost: one extra dry-run (~2-4 s).

### 3. A `.meta` check

Refuse to sync when a `.cs` file under `Assets/` has no `.meta` on the laptop but its `.meta` exists on the Studio (the
exact 14:23 case): print the Studio's GUID and ask for it to be copied home and committed (as was done in 7e8df660).

## Protection kept

- `--backup` stays: anything that is still removed is recoverable for five syncs.
- `Preserved/sync-20261213-142340/` stays untouched.
- Excluded folders are never deleted *and* never overwritten from the laptop, so a stale laptop copy cannot replace a
  newer Studio build of them.

## How to test it safely (before it is used for real)

1. `Tools/Cloud/cloud-sync.sh --dry-run` with the new excludes: the `*deleting` list must contain none of the four
   folders, and the transfer list must be unchanged for every other path (diff against a dry run without the change).
2. Create a scratch file `Assets/FPSKit_Generated/WorldG2/_probe.txt` on the Studio only; dry-run: not listed. Real
   sync: still there afterwards.
3. Guard: on a scratch copy of the Studio project (`~/FPSKitCloud/ProjectSyncTest/`, a new `REMOTE_ROOT` for one run)
   delete 60 files locally in a throwaway branch's worktree; the sync must refuse; `FPSKIT_SYNC_ALLOW_DELETES=1` passes.
4. `.meta` check: remove a `.cs.meta` in a scratch worktree; the sync must refuse and name the Studio GUID.
5. None of this touches the live Studio project until steps 1-4 pass on the scratch root.
