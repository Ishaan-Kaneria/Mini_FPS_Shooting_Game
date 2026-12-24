"""Staged publication for Blender jobs (plain Python, no bpy, so it is tested without Blender: test_publish.py).

Rules (Ishaan 2026-12-24):
  - a job writes every output into its OWN staging folder, .staging/<job id>/, with the final relative names;
  - only a job whose validation passed and whose every step finished publishes, and it publishes only the files it
    recorded itself (never anything else found on disk, never a stale .part or another job's staging folder);
  - stale staging folders from earlier (stopped or failed) jobs are deleted at the start of a job, unpublished;
  - publication is recorded: PUBLISHING.json is written before the first file moves, and replaced by PUBLISHED.json
    (job id, files, SHA-256) after the last one. A PUBLISHING.json found at the start means an earlier publication
    was interrupted: the published set may be mixed, which the job reports, and its own publication repairs it.
"""
import hashlib, json, os, shutil, time

STAGING = ".staging"


def _sha(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


class Job:
    def __init__(self, folder, job_id=None):
        self.folder = os.path.abspath(folder)
        self.id = job_id or time.strftime("%Y%m%d-%H%M%S") + f"-{os.getpid()}"
        self.root = os.path.join(self.folder, STAGING, self.id)
        self.files = []                  # relative paths this job staged
        self.notes = []
        base = os.path.join(self.folder, STAGING)
        if os.path.isdir(base):
            for old in os.listdir(base):
                if old != self.id:
                    shutil.rmtree(os.path.join(base, old), ignore_errors=True)
                    self.notes.append(f"discarded stale staging {old} (never published)")
        if os.path.exists(os.path.join(self.folder, "PUBLISHING.json")):
            self.notes.append("an earlier publication was interrupted: published files may be mixed until this job publishes")
        os.makedirs(self.root, exist_ok=True)

    def path(self, rel):
        """Where to write output `rel` (e.g. 'Export/VAW1_A.fbx'); records it as this job's file."""
        rel = os.path.normpath(rel)
        assert not rel.startswith("..") and not os.path.isabs(rel), rel
        if rel not in self.files:
            self.files.append(rel)
        p = os.path.join(self.root, rel)
        os.makedirs(os.path.dirname(p), exist_ok=True)
        return p

    def publish(self, validation_fails, steps_ok=True):
        """Publishes only when validation_fails is empty and steps_ok; returns True if published."""
        if validation_fails or not steps_ok:
            self.notes.append("not published: " + ("; ".join(validation_fails) if validation_fails else "a step failed"))
            return False
        missing = [r for r in self.files if not os.path.isfile(os.path.join(self.root, r))]
        if missing:
            self.notes.append("not published: staged files missing: " + ", ".join(missing))
            return False
        record = {"job": self.id, "files": {r: _sha(os.path.join(self.root, r)) for r in self.files}}
        marker = os.path.join(self.folder, "PUBLISHING.json")
        with open(marker + ".tmp", "w") as f:
            json.dump(record, f, indent=1)
        os.replace(marker + ".tmp", marker)
        for r in self.files:                         # each move is atomic (same file system)
            dst = os.path.join(self.folder, r)
            os.makedirs(os.path.dirname(dst), exist_ok=True)
            os.replace(os.path.join(self.root, r), dst)
        os.replace(marker, os.path.join(self.folder, "PUBLISHED.json"))
        shutil.rmtree(self.root, ignore_errors=True)
        return True

    def discard(self):
        shutil.rmtree(self.root, ignore_errors=True)
