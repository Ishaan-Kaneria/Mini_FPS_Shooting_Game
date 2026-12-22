# Files that exist only on the laptop (2026-12-22)

Not in git: untracked, and new large files cannot be pushed while the GitHub LFS budget is exceeded. Backed up, not moved: nothing was deleted or changed.

Backup: `~/Backups/kesar-local-2026-12-22/` on the laptop's own disk (same drive as the project, so not yet independent).

- `untracked.tar.zst`: all paths in `paths.txt` (archive SHA-256 in `ARCHIVE.sha256`)
- `SHA256SUMS`: one checksum per file; a test restore matched all of them on 2026-12-22
- `tracked-uncommitted.patch`: the main session's uncommitted code at that moment (`git-head.txt`)

Restore: `cd ~/Mini_FPS_Shooting_Game && zstd -dc <backup>/untracked.tar.zst | tar -xf -`, then `sha256sum -c <backup>/SHA256SUMS`.

| Group | Files | Size |
|---|---:|---:|
| Vehicle set incl. Audio v1-v3 sources (demo sounds depend on Audio_v2) | 1127 | 369.3 MB |
| Citizens from Codex (FP1.4 sources) | 54 | 31.8 MB |
| Demo sounds (37 WAVs, built from Audio_v2) | 37 | 18.8 MB |
| Patel Kirana review and street scene (another session) | 135 | 657.0 MB |
| Patel walk scene and atlases (another session) | 43 | 47.9 MB |
| Texture library additions (another session) | 28 | 21.9 MB |
| Other | 13 | 0.1 MB |
| **Total** | **1437** | **1147 MB** |
