"""M4 refinement (approved 2026-12-13): natural settlement outlines, district edges and street patterns by district
character, Kesar's skyline landmarks, and countryside reservations. Every element's variation is seeded from its own
stable key (C.key_seed), so editing one district or settlement leaves the others unchanged (WORLD-001..007).

The district street patterns are indicative (they set each district's character for G3, which generates the real
network and plots from them); the first playable neighbourhood keeps its real streets and slots.
"""
import math

import numpy as np

import wm_common as C

SEED = 230012

# district style -> street pattern
PATTERN = {
    "old_dense": "organic", "old_mixed": "organic", "tenements": "organic", "mill": "organic",
    "societies": "planned", "commercial": "planned", "civic": "planned", "transport": "planned",
    "towers": "towers", "villas": "contour", "industrial": "industrial", "solar": "service",
    "park": "paths", "reserve": "reserve",
}


# ---------------------------------------------------------------- settlement outlines

def settlement_outline(w, s, cfg):
    """An organic urban extent: the nominal radius varied by a few seeded harmonics, pulled in where the ground gets
    too steep to build on (water inside is fine: rivers and ghats run through towns)."""
    rng = C.key_rng(s["key"], SEED)
    R = float(s["radius_m"])
    n = cfg["outline_vertices"]
    th = np.linspace(0, 2 * math.pi, n, endpoint=False)
    r = np.ones(n)
    for k in range(2, 7):
        r += rng.uniform(-1, 1) * cfg["outline_wobble"] / k * np.cos(k * th + rng.uniform(0, 2 * math.pi))
    r = R * np.clip(r, 0.7, 1.3)
    if s.get("start"):
        r = np.maximum(r, R * 1.02)   # Kesar: the urban edge stays outside its ring road
    gy, gx = np.gradient(w.h.astype(float), w.step)
    slope = np.degrees(np.arctan(np.hypot(gx, gy)))
    cx, cz = s["centre"]
    sea = w.in_sea.astype(float)
    rr = np.arange(R * 0.45, R * 1.3 + 24, 24.0)
    X = cx + rr[None, :] * np.cos(th)[:, None]
    Z = cz + rr[None, :] * np.sin(th)[:, None]
    bad = (w.sample(slope, X, Z) > cfg["outline_max_slope_deg"]) | (np.abs(X) > 12500) | (np.abs(Z) > 12500) | (w.sample(sea, X, Z) > 0.5)
    bad &= rr[None, :] < r[:, None]
    for i in range(n):
        if bad[i].any():
            r[i] = max(float(rr[int(np.argmax(bad[i]))]), R * 0.45)
    k = np.ones(5) / 5
    r = np.convolve(np.concatenate([r[-2:], r, r[:2]]), k, mode="valid")
    return [[round(cx + float(rr) * math.cos(a), 1), round(cz + float(rr) * math.sin(a), 1)] for rr, a in zip(r, th)]


# ---------------------------------------------------------------- district edges

def wobble_polygon(poly, keep_boxes, river_pts, amp, wavelength, seed):
    """Natural district edges: densify every edge and displace it by a smooth world-space field, so an edge shared by
    two districts moves identically for both (no gaps or overlaps). Displacement fades to zero near the first
    neighbourhood's box (its real streets stay put) and near the river corridor."""
    P = np.asarray(poly, float)
    out = []
    for a, b in zip(P, np.roll(P, -1, axis=0)):
        L = float(np.linalg.norm(b - a))
        k = max(1, int(L / 40))
        for t in range(k):
            out.append(a + (b - a) * t / k)
    Q = np.asarray(out)
    dx = C.value_noise(Q[:, 0], Q[:, 1], wavelength, seed) * 2 - 1
    dz = C.value_noise(Q[:, 0], Q[:, 1], wavelength, seed + 1) * 2 - 1
    fade = np.ones(len(Q))
    for (x0, z0, x1, z1) in keep_boxes:
        ddx = np.maximum(np.maximum(x0 - Q[:, 0], Q[:, 0] - x1), 0)
        ddz = np.maximum(np.maximum(z0 - Q[:, 1], Q[:, 1] - z1), 0)
        fade = np.minimum(fade, np.clip((np.hypot(ddx, ddz) - 20) / 150, 0, 1))
    if river_pts is not None:
        dr = np.array([C.dist_point_polyline(q, river_pts)[0] for q in Q])
        fade = np.minimum(fade, np.clip((dr - 120) / 200, 0, 1))
    Q = Q + np.stack([dx, dz], 1) * amp * fade[:, None]
    return [[round(float(x), 1), round(float(z), 1)] for x, z in Q]


# ---------------------------------------------------------------- street patterns

def _clip_line(pts, poly, step=6.0, exclude=None, min_len=30.0):
    """Keep the parts of a polyline inside the polygon (and outside the excluded boxes)."""
    pts = np.asarray(C.resample([list(p) for p in pts], step), float)
    inside = C.points_in_polygon(pts[:, 0], pts[:, 1], np.asarray(poly, float))
    if exclude:
        for (x0, z0, x1, z1) in exclude:
            inside &= ~((pts[:, 0] > x0) & (pts[:, 0] < x1) & (pts[:, 1] > z0) & (pts[:, 1] < z1))
    runs, i = [], 0
    while i < len(pts):
        if inside[i]:
            j = i
            while j + 1 < len(pts) and inside[j + 1]:
                j += 1
            if (j - i) * step >= min_len:
                runs.append(pts[i:j + 1])
            i = j + 1
        else:
            i += 1
    return runs


def _axis(poly):
    P = np.asarray(poly, float)
    best, ax = 0, np.array([1.0, 0.0])
    for a, b in zip(P, np.roll(P, -1, axis=0)):
        L = np.linalg.norm(b - a)
        if L > best:
            best, ax = L, (b - a) / L
    return ax


def _rec(pts, cls, width):
    return {"points": [[round(float(x), 1), round(float(z), 1)] for x, z in pts[::2]] +
            [[round(float(pts[-1][0]), 1), round(float(pts[-1][1]), 1)]], "class": cls, "width": width}


def planned_grid(poly, rng, sx, sy, exclude, avenue_every=3, widths=(24, 12), cls=("avenue", "street"), jitter=0.0):
    P = np.asarray(poly, float)
    u = _axis(poly)
    v = np.array([-u[1], u[0]])
    c = P.mean(0)
    pu, pv = (P - c) @ u, (P - c) @ v
    streets = []
    for k, t in enumerate(np.arange(pu.min() + rng.uniform(0.3, 0.7) * sx, pu.max(), sx)):
        line = [c + u * t + v * (pv.min() - 20), c + u * t + v * (pv.max() + 20)]
        big = k % avenue_every == 0
        for run in _clip_line(line, poly, exclude=exclude):
            streets.append(_rec(run, cls[0] if big else cls[1], widths[0] if big else widths[1]))
    for k, t in enumerate(np.arange(pv.min() + rng.uniform(0.3, 0.7) * sy, pv.max(), sy)):
        line = [c + v * t + u * (pu.min() - 20), c + v * t + u * (pu.max() + 20)]
        big = k % avenue_every == 1
        for run in _clip_line(line, poly, exclude=exclude):
            streets.append(_rec(run, cls[0] if big else cls[1], widths[0] if big else widths[1]))
    return streets


def organic_net(poly, rng, spacing, drop, exclude, width=8, cls="lane", seed=0):
    """Irregular blocks grown over generations: streets along the edges of a jittered Voronoi tessellation, each
    edge bent a little, some edges dropped (larger blocks, dead ends)."""
    P = np.asarray(poly, float)
    x0, z0 = P.min(0) - spacing
    x1, z1 = P.max(0) + spacing
    gx = np.arange(x0, x1, spacing)
    gz = np.arange(z0, z1, spacing)
    S = np.array([[x + rng.uniform(-0.4, 0.4) * spacing, z + rng.uniform(-0.4, 0.4) * spacing] for x in gx for z in gz])
    res = 4.0
    xs = np.arange(P[:, 0].min() - 8, P[:, 0].max() + 8, res)
    zs = np.arange(P[:, 1].min() - 8, P[:, 1].max() + 8, res)
    X, Z = np.meshgrid(xs, zs)
    best = np.full(X.shape, 1e18)
    lab = np.zeros(X.shape, int)
    for i, (sx, sz) in enumerate(S):
        dd = (X - sx) ** 2 + (Z - sz) ** 2
        m = dd < best
        best[m] = dd[m]
        lab[m] = i
    pairs = {}
    for dy, dx in ((0, 1), (1, 0)):
        a = lab[: lab.shape[0] - dy, : lab.shape[1] - dx]
        b = lab[dy:, dx:]
        diff = a != b
        ys, xs_ = np.nonzero(diff)
        for y, x in zip(ys, xs_):
            k = (min(a[y, x], b[y, x]), max(a[y, x], b[y, x]))
            pairs.setdefault(k, []).append((X[y, x], Z[y, x]))
    streets = []
    for k in sorted(pairs):
        pts = np.asarray(pairs[k])
        if len(pts) < 5:
            continue
        r = np.random.default_rng((seed + k[0] * 7919 + k[1] * 104729) % (2 ** 31))
        if r.random() < drop:
            continue
        c = pts.mean(0)
        e, vecs = np.linalg.eigh(np.cov((pts - c).T))
        d = vecs[:, 1]
        q = (pts - c) @ d
        a, b = c + d * q.min(), c + d * q.max()
        mid = (a + b) / 2 + np.array([-d[1], d[0]]) * r.uniform(-0.12, 0.12) * float(np.linalg.norm(b - a))
        line = C.catmull_rom([list(a), list(mid), list(b)], 6.0)
        for run in _clip_line(line, poly, exclude=exclude, min_len=20.0):
            streets.append(_rec(run, cls, width))
    return streets


def marching_contours(xs, zs, H, level):
    """Contour polylines of a height grid at one level (marching squares with segment chaining)."""
    segs = []
    ny, nx = H.shape
    for j in range(ny - 1):
        for i in range(nx - 1):
            v = [H[j, i], H[j, i + 1], H[j + 1, i + 1], H[j + 1, i]]
            p = [(xs[i], zs[j]), (xs[i + 1], zs[j]), (xs[i + 1], zs[j + 1]), (xs[i], zs[j + 1])]
            cross = []
            for a, b in ((0, 1), (1, 2), (2, 3), (3, 0)):
                if (v[a] - level) * (v[b] - level) < 0:
                    t = (level - v[a]) / (v[b] - v[a])
                    cross.append((round(p[a][0] + t * (p[b][0] - p[a][0]), 2), round(p[a][1] + t * (p[b][1] - p[a][1]), 2)))
            if len(cross) == 2:
                segs.append((cross[0], cross[1]))
            elif len(cross) == 4:
                segs.append((cross[0], cross[1]))
                segs.append((cross[2], cross[3]))
    ends = {}
    for k, (a, b) in enumerate(segs):
        ends.setdefault(a, []).append(k)
        ends.setdefault(b, []).append(k)
    used = set()
    lines = []
    for k in range(len(segs)):
        if k in used:
            continue
        used.add(k)
        a, b = segs[k]
        line = [a, b]
        for forward in (True, False):
            cur = line[-1] if forward else line[0]
            while True:
                nxt = [q for q in ends.get(cur, []) if q not in used]
                if not nxt:
                    break
                q = nxt[0]
                used.add(q)
                s0, s1 = segs[q]
                cur = s1 if s0 == cur else s0
                if forward:
                    line.append(cur)
                else:
                    line.insert(0, cur)
        lines.append(line)
    return lines


def contour_roads(w, poly, rng, exclude):
    """Hillside societies: roads along the contours (terraces), a curved approach road up the slope, and a viewpoint
    at the top."""
    P = np.asarray(poly, float)
    x0, z0 = P.min(0)
    x1, z1 = P.max(0)
    xs = np.arange(x0 - 32, x1 + 32, 16.0)
    zs = np.arange(z0 - 32, z1 + 32, 16.0)
    X, Z = np.meshgrid(xs, zs)
    H = w.sample(w.h, X, Z)
    inside = C.points_in_polygon(X, Z, P)
    hmin, hmax = float(H[inside].min()), float(H[inside].max())
    gy, gx = np.gradient(H, 16.0)
    sl = float(np.hypot(gx, gy)[inside].mean())
    dz = max(3.0, sl * 75)
    streets = []
    prev_ends = []
    lev = hmin + dz * rng.uniform(0.4, 0.8)
    while lev < hmax - dz * 0.3:
        for line in marching_contours(xs, zs, H, lev):
            if len(line) < 4:
                continue
            sm = np.asarray(C.catmull_rom([list(p) for p in line[::2]] + [list(line[-1])], 6.0) if len(line) > 6 else line, float)
            # a terrace, not a ring: keep one or two arcs of the contour (35-65% of it), started at a seeded point
            seg = np.hypot(*np.diff(sm, axis=0).T)
            cum = np.concatenate([[0], np.cumsum(seg)])
            L = cum[-1]
            arcs = []
            start = rng.uniform(0, L)
            for _ in range(1 if rng.random() < 0.6 or L < 900 else 2):
                ln = L * rng.uniform(0.35, 0.65) / (1.0 if not arcs else 2.0)
                s0, s1 = start % L, (start % L) + ln
                idx = np.nonzero(((cum >= s0) & (cum <= s1)) | ((cum + L >= s0) & (cum + L <= s1)))[0]
                if len(idx) > 3:
                    k = int(np.argmax(np.diff(idx) > 1)) + 1 if np.any(np.diff(idx) > 1) else 0
                    idx = np.concatenate([idx[k:], idx[:k]])
                    arcs.append(sm[idx])
                start += L * rng.uniform(0.55, 0.8)
            for arc in arcs:
                for run in _clip_line(arc.tolist(), poly, exclude=exclude, min_len=60.0):
                    streets.append(_rec(run, "contour road", 9))
                    # a switchback spur down to the terrace below
                    end = np.asarray(run[0] if rng.random() < 0.5 else run[-1], float)
                    if prev_ends:
                        q = min(prev_ends, key=lambda e: np.hypot(*(e - end)))
                        if 20 < np.hypot(*(q - end)) < 220:
                            mid = (q + end) / 2 + rng.normal(0, 12, 2)
                            spur = C.catmull_rom([list(end), list(mid), list(q)], 6.0)
                            for r2 in _clip_line(spur, poly, exclude=exclude, min_len=15.0):
                                streets.append(_rec(r2, "lane", 6))
                    prev_ends += [np.asarray(run[0], float), np.asarray(run[-1], float)]
        lev += dz * rng.uniform(0.75, 1.35)
    jlo = np.unravel_index(np.argmin(np.where(inside, H, 1e9)), H.shape)
    jhi = np.unravel_index(np.argmax(np.where(inside, H, -1e9)), H.shape)
    a = np.array([X[jlo], Z[jlo]])
    b = np.array([X[jhi], Z[jhi]])
    d = b - a
    n = np.array([-d[1], d[0]]) / max(np.linalg.norm(d), 1)
    ctrl = [a, a + d * 0.33 + n * rng.uniform(60, 120), a + d * 0.66 - n * rng.uniform(60, 120), b]
    for run in _clip_line(C.catmull_rom([list(p) for p in ctrl], 6.0), poly, exclude=exclude, min_len=40.0):
        streets.append(_rec(run, "approach road", 10))
    view = {"kind": "viewpoint", "at": [round(float(b[0]), 1), round(float(b[1]), 1)], "ground_m": round(hmax, 1)}
    return streets, [view], {"contour_interval_m": round(dz, 1), "mean_slope_deg": round(math.degrees(math.atan(sl)), 1)}


def district_fabric(w, d, cfg, exclude):
    """The indicative street pattern of one Kesar district, from its style; seeded by its key."""
    rng = C.key_rng(d["key"], SEED)
    pat = PATTERN.get(d["style"], "reserve")
    poly = d["polygon"]
    squares, meta = [], {}
    if pat == "organic":
        dense = d["style"] in ("old_dense",)
        streets = organic_net(poly, rng, 70 if dense else 95, 0.18 if dense else 0.25, exclude, width=7,
                              cls="lane", seed=C.key_seed(d["key"], 7))
        # chowks at some lane junctions
        ends = [tuple(np.round(s_["points"][0], -1)) for s_ in streets] + [tuple(np.round(s_["points"][-1], -1)) for s_ in streets]
        seen = {}
        for e in ends:
            seen[e] = seen.get(e, 0) + 1
        for e, k in sorted(seen.items()):
            if k >= 3 and rng.random() < 0.3:
                squares.append({"kind": "chowk", "at": [float(e[0]), float(e[1])], "radius_m": 12})
    elif pat == "planned":
        sx, sy = {"societies": (150, 110), "commercial": (110, 90), "civic": (140, 120), "transport": (160, 120)}[d["style"]]
        streets = planned_grid(poly, rng, sx, sy, exclude, widths=(24, 12))
        c = np.asarray(poly, float).mean(0)
        if d["style"] in ("commercial", "societies"):
            squares.append({"kind": "plaza", "at": [round(float(c[0]), 1), round(float(c[1]), 1)], "radius_m": 30})
    elif pat == "towers":
        streets = planned_grid(poly, rng, 120, 120, exclude, avenue_every=2, widths=(30, 16))
        c = np.asarray(poly, float).mean(0)
        squares.append({"kind": "plaza", "at": [round(float(c[0]), 1), round(float(c[1]), 1)], "radius_m": 45})
    elif pat == "contour":
        streets, squares, meta = contour_roads(w, poly, rng, exclude)
    elif pat == "industrial":
        streets = planned_grid(poly, rng, 230, 170, exclude, avenue_every=2, widths=(18, 14), cls=("freight road", "freight road"))
        P = np.asarray(poly, float)
        for k in range(4):
            q = P.mean(0) + (rng.uniform(-0.3, 0.3, 2) * (P.max(0) - P.min(0)))
            if C.point_in_polygon(q, P.tolist()):
                squares.append({"kind": "loading yard", "at": [round(float(q[0]), 1), round(float(q[1]), 1)], "radius_m": 35})
    elif pat == "service":
        streets = planned_grid(poly, rng, 320, 1e5, exclude, avenue_every=99, widths=(6, 6), cls=("service track", "service track"))
    elif pat == "paths":
        P = np.asarray(poly, float)
        u = _axis(poly)
        c = P.mean(0)
        pu = (P - c) @ u
        ctrl = [c + u * t + np.array([-u[1], u[0]]) * rng.uniform(-40, 40) for t in np.linspace(pu.min(), pu.max(), 9)]
        streets = [_rec(r_, "park path", 4) for r_ in _clip_line(C.catmull_rom([list(p) for p in ctrl], 6.0), poly, exclude=exclude)]
    else:
        streets = []
    length = sum(C.polyline_length(np.asarray(s_["points"], float)) for s_ in streets)
    return {"pattern": pat, "streets": streets, "squares": squares, "street_km": round(length / 1000, 2), **meta}


def village_fabric(w, s, outline, roads, cfg):
    """A village grows along its road: organic lanes inside its outline and a market square by the main road."""
    rng = C.key_rng(s["key"], SEED + 1)
    streets = organic_net(outline, rng, 75, 0.35, [], width=6, cls="lane", seed=C.key_seed(s["key"], 9))
    c = np.asarray(s["centre"], float)
    best = None
    for r in roads:
        P = np.asarray(r["points"], float)
        dd, i, t = C.dist_point_polyline(c, P)
        if best is None or dd < best[0]:
            best = (dd, P[i] + (P[i + 1] - P[i]) * t)
    at = best[1] if best is not None and best[0] < s["radius_m"] else c
    return {"pattern": "village", "streets": streets,
            "squares": [{"kind": "market", "at": [round(float(at[0]), 1), round(float(at[1]), 1)], "radius_m": 25}],
            "street_km": round(sum(C.polyline_length(np.asarray(x["points"], float)) for x in streets) / 1000, 2)}


# ---------------------------------------------------------------- skyline landmarks

def line_of_sight(w, obs, tgt, h_obs=1.7, h_tgt=0.0, step=32.0):
    """Terrain-only line of sight (buildings are not modelled at this stage)."""
    ox, oz = obs
    tx, tz = tgt
    L = math.hypot(tx - ox, tz - oz)
    if L < 1:
        return True
    n = int(L / step)
    if n < 2:
        return True
    t = np.linspace(0, 1, n + 1)[1:-1]
    xs, zs = ox + (tx - ox) * t, oz + (tz - oz) * t
    g0 = w.sample(w.h, ox, oz) + h_obs
    g1 = w.sample(w.h, tx, tz) + h_tgt
    hs = np.array([w.sample(w.h, x, z) for x, z in zip(xs, zs)])
    return bool(np.all(hs < g0 + (g1 - g0) * t))


def visible_from(w, obs, tgt, h_tgt, h_obs=1.7, n=160):
    """Batched terrain line of sight from many observers to one target (buildings not modelled at this stage)."""
    O = np.asarray(obs, float)
    t = np.linspace(0, 1, n + 2)[1:-1]
    X = O[:, 0:1] + (tgt[0] - O[:, 0:1]) * t[None, :]
    Z = O[:, 1:2] + (tgt[1] - O[:, 1:2]) * t[None, :]
    g0 = w.sample(w.h, O[:, 0], O[:, 1]) + h_obs
    g1 = float(w.sample(w.h, tgt[0], tgt[1])) + h_tgt
    line = g0[:, None] + (g1 - g0)[:, None] * t[None, :]
    return np.all(w.sample(w.h, X, Z) < line, axis=1)


def observers(R, w, centre, radius):
    """Where people are: major roads near Kesar (every 250 m), the ring, and the first neighbourhood's public spaces."""
    obs = {"major roads": [], "ring road": [], "neighbourhood public spaces": []}
    for r in R["roads"]:
        if r["class"] not in ("expressway", "highway", "arterial", "collector"):
            continue
        for p in C.resample(r["points"], 250.0):
            if math.dist(p, centre) < radius:
                obs["major roads"].append(p)
    ring = R["kesar"]["ring"]
    for a in np.linspace(0, 2 * math.pi, 48, endpoint=False):
        obs["ring road"].append([ring["centre"][0] + ring["radius_m"] * math.cos(a), ring["centre"][1] + ring["radius_m"] * math.sin(a)])
    for o in R["neighbourhood"]["open_spaces"]:
        P = np.asarray(o["polygon"], float)
        obs["neighbourhood public spaces"].append(list(P.mean(0)))
    for s in R["neighbourhood"]["slots"]:
        if s["kind"] in ("stepwell", "ghat", "gathering"):
            obs["neighbourhood public spaces"].append(s["centre"])
    for s in R["neighbourhood"].get("chowks", []):
        obs["neighbourhood public spaces"].append(s["at"])
    return obs


def skyline(w, R, cfg):
    """Pick each reserved skyline landmark's site by how often it is seen from where people are (terrain line of
    sight), within its allowed district or zone; record the visibility for the report."""
    out = []
    ring = R["kesar"]["ring"]
    centre = ring["centre"]
    obs = observers(R, w, centre, cfg["observer_radius_m"])
    dists = {d["key"]: d for d in R["kesar"]["districts"]}
    for L in cfg["landmarks"]:
        rng = C.key_rng(L["key"], SEED)
        cands = []
        if L["site"] == "high_ground_west":
            for x in np.arange(centre[0] - ring["radius_m"] - 600, centre[0] + 200, 64.0):
                for z in np.arange(centre[1] - ring["radius_m"], centre[1] + ring["radius_m"] + 600, 64.0):
                    if np.isnan(w.sample(w.water, x, z)) and math.dist((x, z), centre) < ring["radius_m"] + 600:
                        cands.append((x, z))
            cands.sort(key=lambda p: -w.sample(w.h, *p))
            cands = cands[:120]
        else:
            P = np.asarray(dists[L["site"]]["polygon"], float)
            for x in np.arange(P[:, 0].min(), P[:, 0].max(), 64.0):
                for z in np.arange(P[:, 1].min(), P[:, 1].max(), 64.0):
                    if C.point_in_polygon((x, z), P.tolist()):
                        cands.append((x, z))
            cands = [cands[i] for i in rng.permutation(len(cands))[:120]]
        nb = R["neighbourhood"]
        ox, oz, S = nb["origin"][0], nb["origin"][1], nb["size_m"]
        cands = [c for c in cands if not (ox - 50 < c[0] < ox + S + 50 and oz - 50 < c[1] < oz + S + 50)]
        allobs = [p for v in obs.values() for p in v]
        road_pts = np.asarray([p for r in R["roads"] for p in C.resample(r["points"], 40.0)], float)
        gy, gx = np.gradient(w.h.astype(float), w.step)
        slope = np.degrees(np.arctan(np.hypot(gx, gy)))
        anchor = np.asarray(dists[L["site"]]["polygon"], float).mean(0) if L["site"] in dists else np.asarray(centre, float)
        best = None
        for c in cands:
            if np.min(np.hypot(road_pts[:, 0] - c[0], road_pts[:, 1] - c[1])) < 80 or w.sample(slope, *c) > 18:
                continue
            seen = int(visible_from(w, allobs, c, L["height_m"]).sum())
            score = seen - 0.002 * math.dist(c, anchor)
            if best is None or score > best[0]:
                best = (score, c)
        site = best[1]
        vis = {}
        for k, pts in obs.items():
            seen = visible_from(w, pts, site, L["height_m"])
            vis[k] = {"seen": int(seen.sum()), "of": len(pts), "share": round(float(seen.mean()), 3)}
        hw, hd = L["footprint_m"]
        x, z = site
        out.append({"key": L["key"], "name": L["name"], "kind": L["kind"], "at": [round(float(x), 1), round(float(z), 1)],
                    "ground_m": round(float(w.sample(w.h, x, z)), 1), "height_m": L["height_m"],
                    "polygon": [[x - hw / 2, z - hd / 2], [x + hw / 2, z - hd / 2], [x + hw / 2, z + hd / 2], [x - hw / 2, z + hd / 2]],
                    "why": L["why"], "visibility": vis, "placeholder": "skyline", "secured": True})
    return out


# ---------------------------------------------------------------- countryside reservations

def countryside(w, R, outlines, cfg):
    """Future points of interest along the routes between settlements, by travel distance and geography; each a
    reserved WORLD-004 slot keyed by its road and chainage (or its tile), so unrelated edits keep their ids."""
    C_ = cfg
    gy, gx = np.gradient(w.h.astype(float), w.step)
    slope = np.degrees(np.arctan(np.hypot(gx, gy)))
    polys = [np.asarray(o, float) for o in outlines.values()]
    ring = R["kesar"]["ring"]

    def in_town(p, margin=0.0):
        if math.dist(p, ring["centre"]) < ring["radius_m"] + 300:
            return True
        for s in R["settlements"]:
            if math.dist(p, s["centre"]) < s["radius_m"] * 1.3 + margin:
                return True
        return False

    def ok_site(p):
        x, z = p
        return (abs(x) < 12400 and abs(z) < 12400 and np.isnan(w.sample(w.water, x, z)) and
                w.sample(slope, x, z) < C_["max_site_slope_deg"] and not in_town(p))

    pois = []
    roadside = C_["roadside"]
    for r in R["roads"]:
        if r["class"] not in roadside["classes"]:
            continue
        P = np.asarray(C.resample(r["points"], 50.0), float)
        out_run = 0.0
        last = {}
        for i in range(1, len(P)):
            p = P[i]
            if in_town(p):
                out_run = 0.0
                continue
            out_run += 50.0
            d = P[i] - P[i - 1]
            d = d / max(np.linalg.norm(d), 1e-6)
            nrm = np.array([-d[1], d[0]])
            for kind, every, first in roadside["kinds"]:
                if r["class"] == "mountain" and kind in ("petrol", "service"):
                    continue
                if r["class"] == "restricted":
                    continue
                if out_run < first or out_run - last.get(kind, -1e9) < every:
                    continue
                side = 1 if (C.key_seed(f"{r['key']}:{kind}:{int(out_run // 500)}") % 2) else -1
                q = p + nrm * side * roadside["offset_m"]
                if not ok_site(q):
                    continue
                last[kind] = out_run
                pois.append({"key": f"poi.{kind}.{r['key']}.{int(round(out_run / 500))}", "kind": kind, "at": [round(float(q[0]), 1), round(float(q[1]), 1)],
                             "road": r["key"], "chainage_km": round(out_run / 1000, 1), "size_m": roadside["sizes"][kind]})
    # viewpoints: road points that stand well above their surroundings
    cand = []
    for r in R["roads"]:
        if r["class"] not in ("mountain", "regional", "highway"):
            continue
        for p in C.resample(r["points"], 200.0):
            if in_town(p):
                continue
            x, z = p
            ring_h = [w.sample(w.h, x + 900 * math.cos(a), z + 900 * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 12, endpoint=False)]
            prom = w.sample(w.h, x, z) - float(np.mean(ring_h))
            cand.append((prom, p, r["key"]))
    good = [(pr, p, rk) for pr, p, rk in cand if pr >= C_["viewpoint_min_prominence_m"] and ok_site(p)]
    for prom, p, rk in good:
        # a local summit of the route: no more prominent candidate within the spacing (a local decision)
        if any(pr > prom and math.dist(p, q) < C_["viewpoint_spacing_m"] for pr, q, _ in good):
            continue
        if True:
            pois.append({"key": f"poi.viewpoint.@{int(p[0] // 256)},{int(p[1] // 256)}", "kind": "viewpoint",
                         "at": [round(p[0], 1), round(p[1], 1)], "road": rk, "prominence_m": round(prom), "size_m": [30, 20]})
    # off-road: farm hamlets in farmland near roads, ruins, abandoned structures and mission sites in the wild
    road_pts = np.asarray([p for r in R["roads"] for p in C.resample(r["points"], 200.0)], float)

    def road_dist(p):
        return float(np.min(np.hypot(road_pts[:, 0] - p[0], road_pts[:, 1] - p[1])))

    import wm_world
    patch = C_["offroad_patch_m"]
    for kind, biomes, (dmin, dmax), spacing in C_["offroad"]:
        # one seeded candidate per patch; a candidate is kept if no better valid candidate lies within the spacing,
        # so every decision is local (an edit elsewhere never moves it)
        cands = []
        for x0 in np.arange(-12500, 12500, patch):
            for z0 in np.arange(-12500, 12500, patch):
                key = f"{kind}@{int(x0)},{int(z0)}"
                r_ = C.key_rng(key, SEED)
                p = [float(x0 + r_.uniform(0.1, 0.9) * patch), float(z0 + r_.uniform(0.1, 0.9) * patch)]
                score = float(r_.random())
                if not ok_site(p):
                    continue
                ii = int(np.clip(round((p[0] - w.grid.origin) / w.step), 0, w.n - 1))
                jj = int(np.clip(round((p[1] - w.grid.origin) / w.step), 0, w.n - 1))
                if biomes and wm_world.BIOMES[int(w.biome[jj, ii])] not in biomes:
                    continue
                rd = road_dist(p)
                if not (dmin <= rd <= dmax):
                    continue
                cands.append((score, p, rd))
        for score, p, rd in cands:
            if any(sc > score and math.dist(p, q) < spacing for sc, q, _ in cands):
                continue
            if any(math.dist(p, q["at"]) < 350 for q in pois):
                continue
            pois.append({"key": f"poi.{kind}.@{int(p[0] // 256)},{int(p[1] // 256)}", "kind": kind,
                         "at": [round(p[0], 1), round(p[1], 1)], "road_distance_m": round(rd), "size_m": C_["offroad_sizes"][kind]})
    for q in pois:
        x, z = q["at"]
        hw, hd = q["size_m"]
        q["polygon"] = [[x - hw / 2, z - hd / 2], [x + hw / 2, z - hd / 2], [x + hw / 2, z + hd / 2], [x - hw / 2, z + hd / 2]]
        q["placeholder"] = q["kind"]
        q["secured"] = True
    return pois


def wilderness_share(w, R, pois, outlines, dist_m):
    """Share of land further than dist_m from any road, settlement or reservation: the open country kept wild."""
    step = 128.0
    xs = np.arange(-12500 + step / 2, 12500, step)
    X, Z = np.meshgrid(xs, xs)
    land = np.isnan(w.sample(w.water, X, Z))
    near = np.zeros(X.shape, bool)
    for r in R["roads"] + R["rails"]:
        for p in C.resample(r["points"], 100.0):
            near |= (X - p[0]) ** 2 + (Z - p[1]) ** 2 < dist_m ** 2
    for o in outlines.values():
        near |= C.points_in_polygon(X, Z, np.asarray(o, float))
    for q in pois:
        near |= (X - q["at"][0]) ** 2 + (Z - q["at"][1]) ** 2 < dist_m ** 2
    wild = land & ~near
    return round(float(wild.sum()) / max(float(land.sum()), 1), 3), wild
