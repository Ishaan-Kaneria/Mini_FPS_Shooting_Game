"""Shared helpers for the M4 world plan tool: loading layers, geometry, grids and stable ids.

Rules this module serves:
- WORLD-006: stable ids, issued once per key from WorldPlan/layers/ids.json and never reused.
- ARCH-003 / ARCH-013: numbers come from the layer files and the rule catalogue, never typed here.
"""
import datetime
import hashlib
import json
import math
import os
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
# WM_LAYERS / WM_OUT let a test build from a copy of the layers into its own folder (isolated-edit tests)
LAYERS = Path(os.environ.get("WM_LAYERS", ROOT / "WorldPlan" / "layers"))
OUT = Path(os.environ.get("WM_OUT", ROOT / "Build" / "WorldPlan"))
RULES_DIR = ROOT / "Docs" / "rules" / "catalog"


def load(name):
    with open(LAYERS / name, encoding="utf-8") as f:
        return json.load(f)


def save_json(path, data, indent=1):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_suffix(path.suffix + ".tmp")
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=indent, ensure_ascii=False)
        f.write("\n")
    os.replace(tmp, path)


def file_hash(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()[:16]


def rule_parameter(rule_id, name):
    """ARCH-013: read a rule's parameter from the catalogue (read-only)."""
    for p in sorted(RULES_DIR.glob("*.json")):
        data = json.loads(p.read_text(encoding="utf-8"))
        rules = data["rules"] if isinstance(data, dict) else data
        for r in rules:
            if r.get("id") == rule_id:
                return r["parameters"][name]
    raise KeyError(f"{rule_id}.{name} not in the rule catalogue")


# ---------------------------------------------------------------- grids

class Grid:
    """Generation cells, streaming tiles and storage regions (WORLD_ARCHITECTURE.md)."""

    def __init__(self, cfg):
        g = cfg["grid"]
        self.origin = g["origin_m"]
        self.extent = g["extent_m"]
        self.cell = g["cell_m"]
        self.tile = g["tile_m"]
        self.region = g["region_m"]
        self.half = g["playable_half_m"]

    def index(self, v, size):
        return int(math.floor((v - self.origin) / size))

    def cell_id(self, x, z):
        return f"C_{self.index(x, self.cell):03d}_{self.index(z, self.cell):03d}"

    def tile_id(self, x, z):
        return f"T_{self.index(x, self.tile):03d}_{self.index(z, self.tile):03d}"

    def region_id(self, x, z):
        return f"R_{self.index(x, self.region):02d}_{self.index(z, self.region):02d}"

    def aligned(self, v, size):
        return abs(((v - self.origin) / size) - round((v - self.origin) / size)) < 1e-9


# ---------------------------------------------------------------- stable ids (WORLD-006)

PREFIX = {
    "country": "CTY", "border": "BDR", "water": "WAT", "river": "WAT", "lake": "WAT", "island": "ISL",
    "reef": "REF", "relief": "REL", "zone": "ZON", "set": "SET", "lmk": "LMK", "pad": "PAD", "road": "RD",
    "rail": "RL", "transit": "TRN", "bridge": "BR", "xing": "XNG", "dam": "DAM", "dist": "DIS", "ruin": "RUN",
    "gs": "GSP", "place": "PLC", "jn": "JN", "st": "RD", "slot": "SLT", "lot": "SLT", "inf": "SLT", "poi": "POI", "sky": "SKY", "gate": "GTE", "design": "DSN",
    "os": "OSP", "route": "RTE", "nb": "NBH",
}


class IdRegistry:
    """Issues one stable id per key and never gives a retired id to anything else (WORLD-006)."""

    def __init__(self, path=LAYERS / "ids.json"):
        self.path = Path(path)
        if self.path.exists():
            self.data = json.loads(self.path.read_text(encoding="utf-8"))
        else:
            self.data = {"_about": "Stable ids (WORLD-006). Generated and kept by Tools/worldmap; ids are never "
                                   "reused or renumbered. To rename a key, rename it here too: the id stays.",
                         "version": 1, "next": {}, "by_key": {}, "retired": {}}
        self.seen = set()

    def id_for(self, key):
        self.seen.add(key)
        by_key = self.data["by_key"]
        if key in by_key:
            return by_key[key]
        if key in self.data["retired"]:
            # the key comes back (e.g. a plot at a retired plot's position): it is a new thing, so it gets a new id;
            # the retired id stays retired under a suffixed record and is never issued again (WORLD-006)
            old = self.data["retired"].pop(key)
            self.data["retired"][f"{key}#retired-{old['id']}"] = old
        prefix = PREFIX[key.split(".")[0].split(":")[0]]
        n = self.data["next"].get(prefix, 1)
        self.data["next"][prefix] = n + 1
        new_id = f"{prefix}-{n:06d}"
        by_key[key] = new_id
        return new_id

    def retire_unseen(self, today=None):
        """Keys that no longer exist are retired with their ids, never deleted (WORLD-006)."""
        today = today or datetime.date.today().isoformat()
        gone = [k for k in self.data["by_key"] if k not in self.seen]
        for k in gone:
            self.data["retired"][k] = {"id": self.data["by_key"].pop(k), "retired": today}
        return gone

    def save(self):
        save_json(self.path, self.data)


# ---------------------------------------------------------------- geometry

def key_seed(key, base=0):
    """A seed derived from a stable key, so each element's variation depends only on its own key (local edits stay local)."""
    return (int(hashlib.sha1(f"{base}:{key}".encode()).hexdigest()[:8], 16) + base) % (2 ** 31)


def key_rng(key, base=0):
    return np.random.default_rng(key_seed(key, base))


def catmull_rom(points, step):
    """Smooth a waypoint polyline (centripetal-ish uniform Catmull-Rom), resampled about every `step` metres."""
    p = np.asarray(points, dtype=np.float64)
    if len(p) < 3:
        return resample(p, step)
    ext = np.vstack([2 * p[0] - p[1], p, 2 * p[-1] - p[-2]])
    out = []
    for i in range(1, len(ext) - 2):
        p0, p1, p2, p3 = ext[i - 1], ext[i], ext[i + 1], ext[i + 2]
        seg = np.linalg.norm(p2 - p1)
        n = max(2, int(math.ceil(seg / step)))
        t = np.linspace(0, 1, n, endpoint=False)[:, None]
        t2, t3 = t * t, t * t * t
        pts = 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3)
        out.append(pts)
    out.append(p[-1][None, :])
    return np.vstack(out)


def resample(points, step):
    p = np.asarray(points, dtype=np.float64)
    out = [p[0]]
    for a, b in zip(p[:-1], p[1:]):
        seg = np.linalg.norm(b - a)
        n = max(1, int(math.ceil(seg / step)))
        for k in range(1, n + 1):
            out.append(a + (b - a) * (k / n))
    return np.asarray(out)


def polyline_length(p):
    p = np.asarray(p)
    return float(np.sum(np.linalg.norm(np.diff(p, axis=0), axis=1)))


def arc_lengths(p):
    p = np.asarray(p)
    return np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))])


def dist_to_polyline_grid(X, Z, points, max_d=None):
    """Distance from every grid point to a polyline, plus the index of the nearest segment and its parameter."""
    p = np.asarray(points, dtype=np.float64)
    best = np.full(X.shape, np.inf)
    seg_i = np.zeros(X.shape, dtype=np.int32)
    seg_t = np.zeros(X.shape)
    for i in range(len(p) - 1):
        a, b = p[i], p[i + 1]
        if max_d is not None:
            lo = np.minimum(a, b) - max_d
            hi = np.maximum(a, b) + max_d
            m = (X >= lo[0]) & (X <= hi[0]) & (Z >= lo[1]) & (Z <= hi[1])
            if not m.any():
                continue
        ab = b - a
        L2 = max(float(ab @ ab), 1e-9)
        t = np.clip(((X - a[0]) * ab[0] + (Z - a[1]) * ab[1]) / L2, 0, 1)
        dx = X - (a[0] + t * ab[0])
        dz = Z - (a[1] + t * ab[1])
        d = np.sqrt(dx * dx + dz * dz)
        upd = d < best
        best = np.where(upd, d, best)
        seg_i = np.where(upd, i, seg_i)
        seg_t = np.where(upd, t, seg_t)
    return best, seg_i, seg_t


def point_seg_dist(p, a, b):
    p, a, b = map(lambda v: np.asarray(v, dtype=np.float64), (p, a, b))
    ab = b - a
    t = np.clip(((p - a) @ ab) / max(ab @ ab, 1e-9), 0, 1)
    return float(np.linalg.norm(p - (a + t * ab))), float(t)


def dist_point_polyline(p, pts):
    best = (math.inf, 0, 0.0)
    for i in range(len(pts) - 1):
        d, t = point_seg_dist(p, pts[i], pts[i + 1])
        if d < best[0]:
            best = (d, i, t)
    return best


def points_in_polygon(X, Z, poly):
    """Even-odd test, vectorised over arrays."""
    poly = np.asarray(poly, dtype=np.float64)
    inside = np.zeros(np.shape(X), dtype=bool)
    n = len(poly)
    for i in range(n):
        x1, z1 = poly[i]
        x2, z2 = poly[(i + 1) % n]
        cond = (z1 > Z) != (z2 > Z)
        with np.errstate(divide="ignore", invalid="ignore"):
            xint = (x2 - x1) * (Z - z1) / (z2 - z1 + 1e-12) + x1
        inside ^= cond & (X < xint)
    return inside


def point_in_polygon(p, poly):
    return bool(points_in_polygon(np.array([p[0]]), np.array([p[1]]), poly)[0])


def dist_to_polygon_edges_grid(X, Z, poly):
    closed = list(poly) + [poly[0]]
    d, _, _ = dist_to_polyline_grid(X, Z, closed)
    return d


def polygon_area(poly):
    p = np.asarray(poly, dtype=np.float64)
    x, z = p[:, 0], p[:, 1]
    return 0.5 * abs(float(np.dot(x, np.roll(z, -1)) - np.dot(z, np.roll(x, -1))))


def ellipse_polygon(centre, radius, rotation_deg=0.0, n=48):
    a = np.linspace(0, 2 * math.pi, n, endpoint=False)
    r = math.radians(rotation_deg)
    x = radius[0] * np.cos(a)
    z = radius[1] * np.sin(a)
    xr = x * math.cos(r) - z * math.sin(r) + centre[0]
    zr = x * math.sin(r) + z * math.cos(r) + centre[1]
    return np.stack([xr, zr], axis=1).tolist()


def circle_polygon(centre, radius, n=96):
    return ellipse_polygon(centre, (radius, radius), 0.0, n)


def segments_intersect(p1, p2, q1, q2):
    """Intersection point of two segments, or None."""
    p1, p2, q1, q2 = (np.asarray(v, dtype=np.float64) for v in (p1, p2, q1, q2))
    r = p2 - p1
    s = q2 - q1
    den = r[0] * s[1] - r[1] * s[0]
    if abs(den) < 1e-12:
        return None
    qp = q1 - p1
    t = (qp[0] * s[1] - qp[1] * s[0]) / den
    u = (qp[0] * r[1] - qp[1] * r[0]) / den
    if 0 <= t <= 1 and 0 <= u <= 1:
        return p1 + t * r
    return None


def polyline_intersections(a, b):
    """All crossing points of two polylines (bounding-box pruned)."""
    a = np.asarray(a)
    b = np.asarray(b)
    out = []
    amin = np.minimum(a[:-1], a[1:])
    amax = np.maximum(a[:-1], a[1:])
    bmin = np.minimum(b[:-1], b[1:])
    bmax = np.maximum(b[:-1], b[1:])
    for i in range(len(a) - 1):
        cand = np.where((bmax[:, 0] >= amin[i, 0]) & (bmin[:, 0] <= amax[i, 0]) &
                        (bmax[:, 1] >= amin[i, 1]) & (bmin[:, 1] <= amax[i, 1]))[0]
        for j in cand:
            pt = segments_intersect(a[i], a[i + 1], b[j], b[j + 1])
            if pt is not None:
                if not out or np.linalg.norm(out[-1] - pt) > 1.0:
                    out.append(pt)
    return out


def rect_corners(centre, half_w, half_d, axis_x, axis_y):
    c = np.asarray(centre, dtype=np.float64)
    ax = np.asarray(axis_x, dtype=np.float64)
    ay = np.asarray(axis_y, dtype=np.float64)
    return np.array([c - ax * half_w - ay * half_d, c + ax * half_w - ay * half_d,
                     c + ax * half_w + ay * half_d, c - ax * half_w + ay * half_d])


def polys_overlap(a, b, eps=0.05):
    """Separating-axis test for two convex polygons; touching edges (within eps) do not count."""
    for poly in (a, b):
        n = len(poly)
        for i in range(n):
            e = poly[(i + 1) % n] - poly[i]
            axis = np.array([-e[1], e[0]])
            ln = np.linalg.norm(axis)
            if ln < 1e-9:
                continue
            axis /= ln
            pa = a @ axis
            pb = b @ axis
            if pa.max() <= pb.min() + eps or pb.max() <= pa.min() + eps:
                return False
    return True


# ---------------------------------------------------------------- noise (deterministic)

def _hash2(ix, iz, seed):
    h = (ix.astype(np.int64) * 374761393 + iz.astype(np.int64) * 668265263 + seed * 2147483647) & 0xFFFFFFFF
    h = (h ^ (h >> 13)) * 1274126177 & 0xFFFFFFFF
    h = h ^ (h >> 16)
    return (h & 0xFFFFFF) / float(0xFFFFFF)


def value_noise(X, Z, wavelength, seed):
    """Smooth value noise in [-1, 1]; a pure function of position and seed (deterministic generation). Each seed
    turns and shifts its lattice, so octaves never line up on the map's axes (no square grid in the relief)."""
    ang = (seed * 0.61803398875) % 1.0 * math.pi
    ca, sa = math.cos(ang), math.sin(ang)
    x = (X * ca - Z * sa) / wavelength + (seed % 97) * 0.37
    z = (X * sa + Z * ca) / wavelength + (seed % 89) * 0.53
    ix = np.floor(x)
    iz = np.floor(z)
    fx = x - ix
    fz = z - iz
    ux = fx * fx * (3 - 2 * fx)
    uz = fz * fz * (3 - 2 * fz)
    ix = ix.astype(np.int64)
    iz = iz.astype(np.int64)
    a = _hash2(ix, iz, seed)
    b = _hash2(ix + 1, iz, seed)
    c = _hash2(ix, iz + 1, seed)
    d = _hash2(ix + 1, iz + 1, seed)
    v = a + (b - a) * ux + (c - a) * uz + (a - b - c + d) * ux * uz
    return v * 2 - 1


def ridged(X, Z, wavelength, seed, octaves=4):
    """Ridged multi-octave noise in [0, 1]: sharp crests and soft valleys, for mountain relief."""
    total, amp, norm = 0.0, 1.0, 0.0
    for k in range(octaves):
        n = 1.0 - np.abs(value_noise(X, Z, wavelength / 2 ** k, seed + 101 * k))
        total = total + amp * n * n
        norm += amp
        amp *= 0.5
    return total / norm


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)
