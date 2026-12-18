#!/usr/bin/env python3
"""Checks the geometry of a district's buildings from the saved meshes, without Unity. For every type (design and roof version) and every copy.

  python3 Tools/geometry/check_buildings.py --out Build/Kesar/geometry/now [--only KEY,...] [--compare Build/Kesar/geometry/before] [--gate]

Writes findings.csv (one line per finding of a type), placements.csv (per copy: tile, id, what it has, what is only there because of its
neighbours or the street), types.json (cost and totals) and summary.txt. --gate fails (exit 1) on any confirmed roof or decal defect, or
when --compare shows more confirmed defects of any kind than before.

CONFIRMED: measured and seen by a player (it flickers, shows a hole, blocks the way). POTENTIAL: the measurement fits a defect but may be
meant, a person has to look. INFO: harmless, only counted. Another district: --folder with its Designs and Meshes, and --placements.
"""
import argparse, collections, csv, json, re, sys, time
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).parent))
from meshes import ROOT, Faces, Tree, join, one, read

UP = np.array([0., 1, 0]); C, P, I = 'confirmed', 'potential', 'info'
OPEN_AIR = {'street', 'paving', 'garden', 'covered', 'terrace', 'court', 'void', 'loft'}
WORST = {'roof opening closed': 'high', 'roof route': 'high', 'see-through': 'high', 'decal in the wall plane': 'high', 'surfaces in one plane': 'medium', 'walk through': 'medium', 'invisible wall': 'medium', 'floor height': 'medium', 'gap at the floor': 'medium', 'gap at the ceiling': 'low', 'normal turned': 'medium', 'floating': 'medium', 'decal past its wall': 'medium', 'decal half buried': 'medium', 'open door in the wall': 'low', 'parapet': 'medium', 'hidden faces': 'low'}
GATED = ('roof opening closed', 'roof route', 'decal in the wall plane', 'decal past its wall')


def fib(n): i = np.arange(n) + .5; y = 1 - 2 * i / n; a = np.pi * (1 + 5 ** .5) * i; r = np.sqrt(1 - y * y); return np.stack([np.cos(a) * r, y, np.sin(a) * r], 1)


class Type:
    """One type: its meshes, the plan it came from and where its parts are."""
    def __init__(s, folder, key, mats):
        s.key = key; d = folder / key; y = (folder / f'{key}.asset').read_text(); g = lambda n: list(map(float, re.search(n + r': \{x: (.*?), y: (.*?)\}', y).groups()))
        s.design = re.search(r'^  design: (.*)', y, re.M).group(1); s.lo, s.hi = g('plotMin'), g('plotMax'); s.without = re.findall(r'- (.+)', re.search(r'^  without:(.*?)^  near:', y, re.M | re.S).group(1)); s.model = None
        def names(field): m = re.search(rf'^  {field}:\n((?:  - .*\n)+)', y, re.M); return [mats.get(x, x) for x in re.findall(r'guid: (\w+)', m.group(1))] if m else []
        pre = (folder / f'{key}_full.prefab').read_text(); docs = {m.group(2): (m.group(1), m.group(0)) for m in re.finditer(r'^--- !u!(\d+) &(-?\d+).*?(?=^--- |\Z)', pre, re.M | re.S)}
        def of(doc, n): m = re.search(rf'{n}: \{{fileID: (-?\d+)', doc); return m.group(1) if m else None
        name = {i: re.search(r'm_Name: ?(.*)', t).group(1) for i, (k, t) in docs.items() if k == '1'}; matof = {}; s.leaves = []; mesh = {}
        for i, (k, t) in docs.items():
            if k == '23': matof[of(t, 'm_GameObject')] = [mats.get(x, x) for x in re.findall(r'guid: (\w+)', t[t.index('m_Materials'):t.index('m_StaticBatchInfo')])]
            if k == '33': mesh[of(t, 'm_GameObject')] = of(t, 'm_Mesh')
        go = {v: k for k, v in name.items()}; M = lambda n: matof.get(go.get(n), [])
        s.outside, s.inside = one(d / 'outside.asset', M('outside'), 'outside'), one(d / 'inside.asset', M('inside'), 'inside'); s.doors = join([one(d / 'doors_outside.asset', M('doors outside'), 'door'), one(d / 'doors_inside.asset', M('doors inside'), 'door')])
        s.views = {v: one(d / f'{v}.asset', names(v + 'Materials'), v) for v in ('street', 'near', 'beyond')}; s.views['far'] = one(d / 'far.asset', ['SetTiles_Kesar'], 'far'); s.solid, s.shut = one(d / 'collision.asset', (), 'collision'), one(d / 'doors_shut.asset', (), 'doors shut')
        s.full = join([s.outside, s.inside, s.doors]); box = read(d / 'leaves.asset')
        trs = {of(t, 'm_GameObject'): (i, t) for i, (k, t) in docs.items() if k == '4'}; gof = {i: of(t, 'm_GameObject') for i, (k, t) in docs.items() if k == '4'}
        v3 = lambda t, n: np.array(list(map(float, re.search(n + r': \{x: (.*?), y: (.*?), z: (.*?)[,}]', t).groups()))); v4 = lambda t, n: np.array(list(map(float, re.search(n + r': \{x: (.*?), y: (.*?), z: (.*?), w: (.*?)\}', t).groups())))
        def mtx(p, q, k): x, y_, z, w = q / np.linalg.norm(q); R = np.array([[1 - 2 * (y_ * y_ + z * z), 2 * (x * y_ - z * w), 2 * (x * z + y_ * w)], [2 * (x * y_ + z * w), 1 - 2 * (x * x + z * z), 2 * (y_ * z - x * w)], [2 * (x * z - y_ * w), 2 * (y_ * z + x * w), 1 - 2 * (x * x + y_ * y_)]]); m = np.eye(4); m[:3, :3] = R * k; m[:3, 3] = p; return m
        def world(g_): i, t = trs[g_]; m = mtx(v3(t, 'm_LocalPosition'), v4(t, 'm_LocalRotation'), v3(t, 'm_LocalScale')); f = of(t, 'm_Father'); return world(gof[f]) @ m if f in gof else m
        for i, (k, t) in docs.items():
            if k != '114' or 'openPosition' not in t: continue
            g_ = of(t, 'm_GameObject'); f = of(trs[g_][1], 'm_Father'); up = world(gof[f]) if f in gof else np.eye(4); geo = box.get(int(mesh.get(g_, 0)), (None, None))[1]
            if geo is None: continue
            s.leaves.append(dict(name=name[g_], geo=geo, shut=up @ mtx(v3(t, 'closedPosition'), v4(t, 'closedRotation'), np.ones(3)), open=up @ mtx(v3(t, 'openPosition'), v4(t, 'openRotation'), v3(t, 'openScale') if 'openScale' in t else np.ones(3)), locked='locked: 1' in t, hinge=(up @ mtx(v3(t, 'closedPosition'), v4(t, 'closedRotation'), np.ones(3)))[:3, 3]))


def look(f): return (f.mat, f.k[:, 0, 0], f.k[:, 0, 2], np.rint(f.c[:, 0, :3] * 255).astype(int))
def same(f, i, j, at):
    """Whether two faces show the same picture at that place, so that it does not matter which one wins."""
    m, sl, pt, c = look(f); ok = (m[i] == m[j]) & (sl[i] == sl[j]) & (pt[i] == pt[j]) & (np.abs(c[i] - c[j]).max(1) <= 3)
    def uv(q):
        a, e1, e2 = f.p[q, 0], f.p[q, 1] - f.p[q, 0], f.p[q, 2] - f.p[q, 0]; r = at - a; D = lambda x, y: np.einsum('ij,ij->i', x, y); d11, d12, d22, r1, r2 = D(e1, e1), D(e1, e2), D(e2, e2), D(r, e1), D(r, e2); k = np.maximum(d11 * d22 - d12 * d12, 1e-18); u, v = (d22 * r1 - d12 * r2) / k, (d11 * r2 - d12 * r1) / k; return f.uv[q, 0] + (f.uv[q, 1] - f.uv[q, 0]) * u[:, None] + (f.uv[q, 2] - f.uv[q, 0]) * v[:, None]
    if len(i) == 0: return ok
    d = uv(i) - uv(j); d = np.abs(d - np.rint(d)).max(1); flat = (f.k[i, 0, 0] == 0) & (np.ptp(f.uv[i], axis=1).max(1) < .01) & (np.ptp(f.uv[j], axis=1).max(1) < .01); return ok & ((d < .02) | flat)
def surface(f, i):
    s = ['White', 'Paint', 'Wall', 'Band', 'BandRust', 'Tile', 'Kota', 'Wood', 'Weave', 'Worn', 'Stone', 'Yard', 'Road', 'Terracotta', 'Limewash', 'Brick']; m = f.mat[i]; k = int(f.k[i, 0, 0])
    if 'Decal' in m: return 'stain'
    if 'Glass' in m: return 'glass'
    return (s[k] if k < len(s) else f'tile {k}') if 'Tiles' in m else 'picture sheet' if 'Atlas' in m else m or f.src[i]


def seen(tree, f, at, n):
    """Whether a place on a surface can be looked at: a fair share of the directions off it are free, not blocked at once and not inside a closed
    body (where every way ends on the back of a face; a wall's own inside is open along its length, so one free way is not enough)."""
    o = at + n * .0012; free = np.zeros(len(at)); all_ = np.zeros(len(at))
    for x in fib(40):
        x = np.where((n @ x)[:, None] > 0, x, -x); k = np.einsum('ij,ij->i', x, n) > .2; t, i, b = tree.rays(o, x, 80.); free += k & ((i < 0) | (~b & (t > .03))); all_ += k
    return free > .2 * np.maximum(all_, 1)


def groups(at, reach=.6):
    """Findings close together are one finding."""
    lab = -np.ones(len(at), int); cell = collections.defaultdict(list)
    for i, p in enumerate(np.floor(at / reach).astype(int)): cell[tuple(p)].append(i)
    n = 0
    for i in range(len(at)):
        if lab[i] >= 0: continue
        st = [i]; lab[i] = n
        while st:
            q = st.pop(); b = np.floor(at[q] / reach).astype(int)
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    for dz in (-1, 0, 1):
                        for j in cell.get((b[0] + dx, b[1] + dy, b[2] + dz), ()):
                            if lab[j] < 0 and np.abs(at[j] - at[q]).max() < reach: lab[j] = n; st.append(j)
        n += 1
    return lab


class Report:
    def __init__(s): s.rows = []
    def add(s, t, view, what, sure, at, size, surf, note=''): s.rows.append(dict(design=t.design, variant=t.key, view=view, check=what, class_=sure, severity=WORST.get(what, 'low') if sure == C else 'low' if sure == P else '-', x=round(float(at[0]), 3), y=round(float(at[1]), 3), z=round(float(at[2]), 3), size=round(float(size), 4), surface=surf, note=note))


def coplanar(R, t, view, f, gap=.001):
    """Two faces looking the same way in one plane. Confirmed when a player can see the place and the two do not look alike."""
    tr = Tree(f.p); i, j, a, c, g = tr.overlaps(gap, 2e-4); n, _ = f.geo
    if len(i) == 0: return 0, 0
    vis = seen(tr, f, c, n[i]); alike = same(f, i, j, c); dec = np.array(['Decal' in m for m in f.mat]); d = dec[i] | dec[j]; bad = vis & ~alike & ~(dec[i] & dec[j])   # a stain over a stain: both are see-through and write no depth, so they cannot fight
    for kind, m in (('decal in the wall plane', bad & d), ('surfaces in one plane', bad & ~d)):
        q = np.flatnonzero(m)
        if len(q) == 0: continue
        key = [tuple(sorted((surface(f, i[x]), surface(f, j[x])))) for x in q]
        for k in sorted(set(key)):
            w = q[[x == k for x in key]]; lab = groups(c[w])
            for l in range(lab.max() + 1): z = w[lab == l]; A = a[z].sum(); R.add(t, view, kind, C if A > (.0004 if d[z[0]] else .0015) and np.abs(g[z]).min() < .0006 else P, c[z[a[z].argmax()]], A, ' on '.join(k), f'{len(z)} overlaps, {np.abs(g[z]).max() * 1000:.2f} mm apart, {f.src[i[z[0]]]}/{f.src[j[z[0]]]}')
    return int(d.sum()), int((~d).sum())


def decals(R, t, view, f):
    """Every stain has its wall right behind it all over and nothing in front of it."""
    dec = np.array(['Decal' in m for m in f.mat]); q = np.flatnonzero(dec)
    if len(q) == 0: return
    s = f[np.flatnonzero(~dec)]; tr = Tree(s.p); n, a = f.geo; w = np.array([(x, y, 12 - x - y) for x in range(13) for y in range(13 - x)]) / 12; w = w * .96 + .04 / 3; pts = np.einsum('kv,fvx->fkx', w, f.p[q]); m = len(w); N = np.repeat(n[q], m, 0); p = pts.reshape(-1, 3)
    td, i, b = tr.rays(p + N * .0002, -N, .06); held = ((i >= 0) & ~b).reshape(-1, m); deep = np.where(i >= 0, td, np.nan).reshape(-1, m) - .0002; tu, i2, b2 = tr.rays(p - N * .0002, N, .03); cov = (i2 >= 0).reshape(-1, m) & (tu.reshape(-1, m) > .0007)
    mid = f.p[q].mean(1)
    for k in range(len(q)):
        miss, hid = 1 - held[k].mean(), cov[k].mean()
        if miss > .02: R.add(t, view, 'decal past its wall', C if miss > .06 else P, mid[k], a[q[k]] * miss, 'stain', f'{miss:.0%} of it has nothing behind')
        if .03 < hid < .97: R.add(t, view, 'decal half buried', P, mid[k], a[q[k]] * hid, 'stain', f'{hid:.0%} of it is behind another surface')


def plan(t, src):
    """Rooms, levels and routes of the plan, in the building's own space (x and z turned round)."""
    r = [dict(id=x['id'], kind=x['kind'], level=x['level'], y=x['z'], lo=(-x['rect'][2], -x['rect'][3]), hi=(-x['rect'][0], -x['rect'][1])) for x in src['rooms'] if x['level'] != 'site']
    return r, [(x['label'], np.array([[-p['x'], p['z'], -p['y']] for p in x['points']])) for x in src['routes']], sorted({l['z'] for l in src['levels'] if l['id'] != 'site'})


def stand(solid, p, up=.5, down=.9, seen=False):
    t, i, b = solid.rays(p + UP * up, -UP, up + down); b = b | (seen & solid.two[np.maximum(i, 0)]); return np.where((i >= 0) & ~b, p[:, 1] + up - t, np.nan)   # seen: the back given to a thing's underside is no floor


def walk(R, t, routes, solid, top):
    """Each route with a body 1.8 m tall and 0.3 m round: floor under it, no step over 0.35 m, room for the head and the shoulders. Doors stand open."""
    for label, pts in routes:
        seg = [pts[0]]
        for a, b in zip(pts[:-1], pts[1:]): k = max(1, int(np.ceil(np.linalg.norm(b - a) / .08))); seg += [a + (b - a) * (i / k) for i in range(1, k + 1)]
        p = np.array(seg); y = stand(solid, p); roof = label.rstrip().endswith('roof'); bad = []
        no = np.flatnonzero(np.isnan(y) & (p[:, 2] < t.hi[1]) & (p[:, 2] > t.lo[1])); bad += [(p[i], 'no floor under the route') for i in no[:1]]; q = np.where(np.isnan(y), p[:, 1], y); flat = np.linalg.norm(np.diff(p[:, [0, 2]], axis=0), axis=1); st = np.flatnonzero((np.abs(np.diff(q)) > .37) & (flat > 1e-3)); bad += [(p[i + 1], f'a step of {abs(q[i + 1] - q[i]):.2f} m') for i in st[:1]]
        feet = p.copy(); feet[:, 1] = q; head = np.full(len(p), 9.)
        for dx, dz in ((0, 0), (.2, 0), (-.2, 0), (0, .2), (0, -.2)): o = feet + np.array([dx, .5, dz]); h, i, b = solid.rays(o, UP, 5.); head = np.minimum(head, np.where(i >= 0, h + .5, 9.))
        low = head.argmin(); bad += [(feet[low], f'only {head[low]:.2f} m of head room')] if head[low] < 1.82 else []
        wide = np.full(len(p), 9.)
        for a in np.arange(0, np.pi, np.pi / 12):
            d = np.array([np.cos(a), 0, np.sin(a)]); tot = np.zeros(len(p)); least = np.full(len(p), 9.)
            for hgt in (.6, 1.2, 1.65): l, _, _ = solid.rays(feet + UP * hgt, d, 2.); r, _, _ = solid.rays(feet + UP * hgt, -d, 2.); least = np.minimum(least, l + r)
            wide = np.minimum(wide, least)
        nar = wide.argmin(); bad += [(feet[nar], f'only {wide[nar]:.2f} m wide')] if wide[nar] < .62 else []
        if roof and top is not None and abs(q[-1] - top) > .15: bad.append((p[-1], f'ends at {q[-1]:.2f} m, the roof is at {top:.2f} m'))
        for at, why in bad: R.add(t, 'collision', 'roof route' if roof and at[1] > top - 2.6 else 'route', C if roof else P, at, 1, 'route', f'{label}: {why}')


def rooftop(R, t, rooms, solid, full, top):
    """The stair comes up through an open hole, in what is seen and in what is solid; terraces have an edge that stops a walker."""
    for r in rooms:
        if r['kind'] != 'stair' or abs(r['y'] - top) > .06: continue
        lo, hi = np.array(r['lo']), np.array(r['hi']); g = np.array([(x, z) for x in np.linspace(lo[0] + .15, hi[0] - .15, 9) for z in np.linspace(lo[1] + .15, hi[1] - .15, 13)]); o = np.stack([g[:, 0], np.full(len(g), top + .6), g[:, 1]], 1)
        for nm, tr in (('seen', full), ('solid', solid)):
            d, i, b = tr.rays(o, -UP, 4.); y = np.where(i >= 0, top + .6 - d, -99); hole = (y < top - .3).mean()
            if hole < .2: R.add(t, 'full' if nm == 'seen' else 'collision', 'roof opening closed', C, [(lo[0] + hi[0]) / 2, top, (lo[1] + hi[1]) / 2], np.prod(hi - lo), 'roof', f'{r["id"]}: {hole:.0%} of the stairwell is open ({nm})')
        d, i, b = full.rays(o, UP, 4.)
        if (i >= 0).mean() < .5: R.add(t, 'full', 'roof opening closed', C, [(lo[0] + hi[0]) / 2, top + 2, (lo[1] + hi[1]) / 2], np.prod(hi - lo), 'roof', f'{r["id"]}: no head room over the stairs, {(i >= 0).mean():.0%} covered')
    for r in rooms:
        if r['kind'] != 'terrace' or abs(r['y'] - top) > .06: continue
        lo, hi = r['lo'], r['hi']; open_ = []; n = 0
        for ax, v, s in ((0, lo[0], -1), (0, hi[0], 1), (1, lo[1], -1), (1, hi[1], 1)):
            if not any(abs(v - e) < .5 for e in ((t.lo[0], t.hi[0])[s > 0], )) and ax == 0: continue
            if ax == 1 and abs(v - (t.lo[1], t.hi[1])[s > 0]) > .5: continue
            for k in np.arange(lo[1 - ax] + .2, hi[1 - ax] - .1, .25): p = np.array([0, top + .75, 0.]); p[0 if ax == 0 else 2] = v - s * .5; p[2 if ax == 0 else 0] = k; d = np.zeros(3); d[0 if ax == 0 else 2] = s; h, i, b = solid.rays(p, d, 1.4); n += 1; open_ += [p] if i[0] < 0 else []
        if len(open_) > 1: R.add(t, 'collision', 'parapet', P, open_[0], len(open_) * .25, 'roof edge', f'{r["id"]}: {len(open_) * .25:.1f} m of roof edge with nothing at 0.75 m')


def eyes(t, rooms, routes, full):
    """Places a player can stand and look from: every room, the routes, round the house. Those inside a thing are left out."""
    e = []
    for r in rooms:
        for x in np.arange(r['lo'][0] + .45, r['hi'][0] - .4, 1.1):
            for z in np.arange(r['lo'][1] + .45, r['hi'][1] - .4, 1.1): e += [(x, r['y'] + 1.6, z), (x, r['y'] + .7, z)]
    for _, p in routes: e += [tuple(q + UP * 1.6) for q in p[::2]]
    for x in np.arange(t.lo[0], t.hi[0] + .1, 1.5): e += [(x, 1.6, t.hi[1] + d) for d in (2.2, 4.5)]
    e = np.array(e); near, _ = full.nearest(e, -np.ones(len(e)), .5); e = e[near > .18]; d = fib(48); o = np.repeat(e, 48, 0); tt, i, b = full.rays(o, np.tile(d, (len(e), 1)), 30.); e = e[(b & (i >= 0)).reshape(-1, 48).mean(1) < .15]; tt, i, b = full.rays(e, -UP, 2.); b |= full.two[np.maximum(i, 0)]; u, j, _ = full.rays(e, UP, 40.); return e[((i >= 0) & ~b) | (j < 0) | (e[:, 2] > t.hi[1])]   # no floor below and something above: inside a closed stair


def holes(R, t, f, tr, e, rays=900, view='full', aim=None):
    """What a player sees from where they can stand: the back of a face means a hole, a missing face or one turned the wrong way."""
    d = fib(rays); hits = collections.defaultdict(list); n, a = f.geo
    for p in e:
        if aim is not None: q = aim[0] + np.random.default_rng(int(abs(p).sum() * 1000)).random((rays, 3)) * (aim[1] - aim[0]); d = q - p; d /= np.linalg.norm(d, axis=1)[:, None]
        tt, i, b = tr.rays(np.tile(p, (rays, 1)), d, 60.); q = np.flatnonzero(b & (i >= 0)); q = q[np.abs(np.einsum('ij,ij->i', d[q], n[i[q]])) > .08]
        for k in q: hits[int(i[k])].append((p, p + d[k] * tt[k], tt[k]))
    if not hits: return
    ids = np.array(sorted(hits)); at = np.array([np.mean([h[1] for h in hits[i]], 0) for i in ids]); lab = groups(at, .35)
    for l in range(lab.max() + 1):
        z = ids[lab == l]; cnt = sum(len(hits[i]) for i in z); k = max(z, key=lambda i: len(hits[i])); h = hits[k][0]; A = a[z].sum(); solid_angle = cnt / rays; close = min(x[2] for i in z for x in hits[i])
        R.add(t, view, 'see-through', C if cnt >= 4 and A > .004 else P, at[lab == l][0], A, surface(f, k), f'{cnt} looks from {len({tuple(x[0]) for i in z for x in hits[i]})} places, nearest {close:.1f} m, e.g. from {h[0][0]:.2f} {h[0][1]:.2f} {h[0][2]:.2f}; {f.src[k]}')


def edges_of_rooms(R, t, rooms, f, tr):
    """Where walls meet floors and ceilings: a ray laid into the corner must end at once."""
    door = np.array([s == 'door' for s in f.src])
    for r in rooms:
        if r['kind'] in OPEN_AIR or r['kind'] == 'stair': continue
        mid = np.array([(r['lo'][0] + r['hi'][0]) / 2, r['y'], (r['lo'][1] + r['hi'][1]) / 2]); bad = collections.defaultdict(list)
        for ax in (0, 2):
            for s in (-1, 1):
                k = 2 if ax == 0 else 0; a, b = (r['lo'][1], r['hi'][1]) if ax == 0 else (r['lo'][0], r['hi'][0]); g = np.arange(a + .06, b - .05, .05)
                for where, h in (('floor', 1.9), ('ceiling', 1.9)):
                    o = np.tile(mid, (len(g), 1)); o[:, k] = g; edge = (r['lo'][0 if ax == 0 else 1], r['hi'][0 if ax == 0 else 1])[s > 0]; o[:, ax] = edge - s * .06; o[:, 1] = r['y'] + h; d = UP if where == 'ceiling' else -UP; dn, i, bk = tr.rays(o, d, 2.6); ok = (i >= 0) & ~bk & (np.abs(f.geo[0][i][:, 1]) > .99)
                    y = o[:, 1] + d[1] * dn; ok &= (np.abs(y - r['y']) < .03) if where == 'floor' else y > r['y'] + 2.3; q = o.copy(); q[:, 1] = y - d[1] * .004; v = np.zeros(3); v[ax] = s; w, i2, b2 = tr.rays(q, v, 1.5); w2 = q.copy(); w2[:, 1] -= d[1] * .12; h2, i3, b3 = tr.rays(w2, v, 1.5); wall = (i3 >= 0) & ~b3 & (h2 < .12) & ~door[i3]; gap = ok & wall & ((i2 < 0) | (w > h2 + .03))
                    for z in np.flatnonzero(gap): bad[where].append((q[z] + v * h2[z], w[z] - h2[z]))
        for where, l in bad.items():
            lab = groups(np.array([x[0] for x in l]), .3)
            for z in range(lab.max() + 1): m = [l[i] for i in np.flatnonzero(lab == z)]; R.add(t, 'full', f'gap at the {where}', P, m[0][0], len(m) * .05, 'room edge', f'{r["id"]}: {len(m) * .05:.2f} m long, {max(x[1] for x in m):.2f} m deep')


def pieces(f, weld=1e-3):
    k = np.rint(f.p.reshape(-1, 3) / weld).astype(np.int64); _, v = np.unique(k, axis=0, return_inverse=True); v = v.reshape(-1, 3); up = np.arange(v.max() + 1)
    while True:
        m = up[v].min(1); new = up.copy(); np.minimum.at(new, v.ravel(), np.repeat(m, 3)); new = new[new]
        if (new == up).all(): break
        up = new
    return np.unique(up[v[:, 0]], return_inverse=True)[1]


def floating(R, t, f):
    """Things that touch nothing which, through others, stands on the house."""
    dec = np.array(['Decal' in m for m in f.mat]); f = f[np.flatnonzero(~dec)]; g = pieces(f).astype(np.int32); tr = Tree(f.p, g); n = g.max() + 1; up = np.arange(n)
    def find(i):
        while up[i] != i: up[i] = up[up[i]]; i = up[i]
        return i
    p = np.concatenate([f.p.reshape(-1, 3), f.p.mean(1), (f.p[:, 0] + f.p[:, 1]) / 2, (f.p[:, 1] + f.p[:, 2]) / 2, (f.p[:, 2] + f.p[:, 0]) / 2]); own = np.concatenate([np.repeat(g, 3), g, g, g, g]); d, i = tr.nearest(p, own, .006)
    for a, b in {(int(x), int(g[y])) for x, y in zip(own[i >= 0], i[i >= 0])}: up[find(a)] = find(b)
    for a, b in ((0, 1), (1, 2), (2, 0)): v = f.p[:, b] - f.p[:, a]; l = np.linalg.norm(v, axis=1); m = l > 1e-6; tt, i, _ = tr.rays(f.p[m, a], v[m] / l[m, None], l[m], g[m]); [up.__setitem__(find(int(x)), find(int(g[y]))) for x, y in {(int(x), int(y)) for x, y in zip(g[m][i >= 0], i[i >= 0])}]
    root = np.array([find(i) for i in range(n)]); A = f.geo[1]; area = np.bincount(root[g], A, n); main = area.argmax(); count = 0
    for r in np.flatnonzero((area > 0)):
        if r == main: continue
        m = np.flatnonzero(root[g] == r); q = f.p[m].reshape(-1, 3); d2, i2 = Tree(f.p, (root[g] == r).astype(np.int32)).nearest(q, np.ones(len(q)), .6); lo, hi = q.min(0), q.max(0); size = np.linalg.norm(hi - lo); gap = d2.min(); count += 1
        R.add(t, 'full', 'floating', C if gap > .15 and size > .1 and area[r] > .02 and t.lo[0] < (lo[0] + hi[0]) / 2 < t.hi[0] and t.lo[1] < (lo[2] + hi[2]) / 2 < t.hi[1] else P, (lo + hi) / 2, size, surface(f, m[0]), f'{size:.2f} m thing, {gap * 1000:.0f} mm from anything, {len(m)} faces, {f.src[m[0]]}')
    return count


def bodies(R, t, rooms, e, f, tr, solid, top):
    """What is seen against what is solid, at body height, and the height of the floors."""
    p = []
    for r in rooms:
        if r['kind'] in ('void',): continue
        for x in np.arange(r['lo'][0] + .4, r['hi'][0] - .35, .5):
            for z in np.arange(r['lo'][1] + .4, r['hi'][1] - .35, .5): p.append((x, r['y'], z))
    p = np.array(p); ys, yv = stand(solid, p, .5, .8), stand(tr, p, .5, .8, True); d = np.abs(ys - yv); q = np.flatnonzero(d > .06)
    if len(q):
        lab = groups(p[q], .6)
        for l in range(lab.max() + 1): z = q[lab == l]; R.add(t, 'collision', 'floor height', P, p[z[0]], len(z) * .25, 'floor', f'solid and seen floor {np.nanmax(d[z]):.2f} m apart at {len(z)} places')
    q = np.flatnonzero(np.isnan(ys) & ~np.isnan(yv))
    if len(q): o = p[q].copy(); o[:, 1] = yv[q] + .04; q = q[solid.rays(o, np.tile([0, -1., 0], (len(q), 1)), np.full(len(q), .1))[1] < 0]   # solid right under it after all (a slope or a thing starts in the search height)
    lab = groups(p[q], .6) if len(q) else np.array([-1])
    for l in range(lab.max() + 1): z = q[lab == l]; R.add(t, 'collision', 'floor height', C if len(z) > 1 else P, p[z[0]], len(z) * .25, 'floor', f'a floor is seen but nothing carries a player at {len(z)} places')
    ok = ~np.isnan(ys) & ~np.isnan(yv); near, _ = solid.nearest(p + UP * 1., -np.ones(len(p)), .5); s = p[ok & (near > .3)]; a = np.linspace(0, 2 * np.pi, 48, endpoint=False); D = np.stack([np.cos(a), a * 0, np.sin(a)], 1); o = np.repeat(s, 48, 0); D = np.tile(D, (len(s), 1)); big = {}; res = []
    for h in (.5, 1.0, 1.5): v, iv, bv = tr.rays(o + UP * h, D, 6.); c, ic, bc = solid.rays(o + UP * h, D, 6.); res.append((v, iv, c, ic))
    v, c = np.stack([x[0] for x in res]), np.stack([x[2] for x in res])
    for what, m in (('walk through', (c > v + .3).all(0) & (np.ptp(v, axis=0) < .05)), ('invisible wall', (v > c + .3).all(0) & (np.ptp(c, axis=0) < .05))):
        q = np.flatnonzero(m)
        if len(q) == 0: continue
        dist = (v if what == 'walk through' else c)[1][q]; at = o[q] + UP + D[q] * dist[:, None]; lab = groups(at, .5)
        for l in range(lab.max() + 1):
            z = lab == l
            if z.sum() < 3: continue
            i = int(res[1][1][q[z][0]]) if what == 'walk through' else -1; R.add(t, 'collision', what, P, at[z][0], z.sum(), surface(f, i) if i >= 0 else 'collision', f'{z.sum()} looks at knee, waist and head height, {f.src[i] if i >= 0 else "solid only"}')


def swings(R, t, stat):
    """Every leaf at the end of its way: no more than its hinge side may be inside something that stands still."""
    for l in t.leaves:
        g = l['geo'].moved(l['open']); n, a = g.geo; e = np.concatenate([g.p[:, [0, 1]], g.p[:, [1, 2]], g.p[:, [2, 0]]]); v = e[:, 1] - e[:, 0]; L = np.linalg.norm(v, axis=1); m = L > .02; e, v, L = e[m], v[m], L[m]
        if len(e) == 0: continue
        u = v / L[:, None]; tt, i, b = stat.rays(e[:, 0] + u * .004, u, L - .008); q = i >= 0; at = e[:, 0] + u * (tt + .004)[:, None]; far = np.linalg.norm((at - l['open'][:3, 3]), axis=1) > .06; q &= far
        if q.sum() >= 3: R.add(t, 'full', 'open door in the wall', P, at[q][0], q.sum(), l['name'], f'{q.sum()} of {len(e)} edges of the open leaf pass through something')


def hidden(f):
    """Faces nothing can ever show: everything in front of them is closer than 2 cm, or they look into a closed body."""
    tr = Tree(f.p); n, a = f.geo; c = f.p.mean(1); d = fib(64); sees = np.zeros(len(f), bool)
    for x in d: m = ~sees & (n @ x > .05); k = np.flatnonzero(m); tt, i, b = tr.rays(c[k] + n[k] * .0008, x, 40.); sees[k] |= (i < 0) | (~b & (tt > .02))
    return ~sees, a


def check_type(R, t, src):
    rooms, routes, levels = plan(t, src); top = levels[-1]; nodec = t.full[np.flatnonzero(np.array(['Decal' not in m and 'Glass' not in m for m in t.full.mat]))]; tr = Tree(nodec.p); solid = Tree(t.solid.p); cost = {}
    cost['coplanar decal pairs'], cost['coplanar other pairs'] = coplanar(R, t, 'full', t.full); decals(R, t, 'full', t.full)
    for v in ('street', 'near', 'beyond'): coplanar(R, t, v, t.views[v]); decals(R, t, v, t.views[v])
    n, a = t.full.geo; flip = np.flatnonzero((np.einsum('ij,ij->i', n, t.full.n.mean(1)) < -.1) & (a > 1e-5))
    if len(flip): lab = groups(t.full.p[flip].mean(1)); [R.add(t, 'full', 'normal turned', C if a[flip[lab == l]].sum() > .002 else P, t.full.p[flip[lab == l][0]].mean(0), a[flip[lab == l]].sum(), surface(t.full, flip[lab == l][0]), f'{(lab == l).sum()} faces lit from the wrong side') for l in range(lab.max() + 1)]
    rooftop(R, t, rooms, solid, tr, top); walk(R, t, routes, solid, top); e = eyes(t, rooms, routes, tr); holes(R, t, nodec, tr, e); edges_of_rooms(R, t, rooms, nodec, tr); 
    for v in ('street', 'near'):
        g = t.views[v]; g = g[np.flatnonzero(np.array(['Decal' not in m and 'Glass' not in m for m in g.mat]))]; lo, hi = g.p.reshape(-1, 3).min(0), g.p.reshape(-1, 3).max(0); far = (7., 14.) if v == 'street' else (25.,); back = [(x, y, t.lo[1] - k) for x in (-5., 0, 5) for y in (top + 1.6,) for k in (7.,)]
        holes(R, t, g, Tree(g.p), np.array([(x, y, t.hi[1] + k) for k in far for x in (-9., -4, 0, 4, 9) for y in (1.6, top + 1.6)] + back), 2500, v, (lo, hi))
    cost['floating groups'] = floating(R, t, t.full); bodies(R, t, rooms, e, nodec, tr, solid, top); swings(R, t, Tree(join([t.outside, t.inside])[np.flatnonzero(np.array(['Decal' not in m for m in join([t.outside, t.inside]).mat]))].p))
    h, a = hidden(t.full); cost['hidden faces'] = int(h.sum()); cost['hidden m2'] = round(float(a[h].sum()), 1)
    if h.any(): R.add(t, 'full', 'hidden faces', I, [0, 0, 0], a[h].sum(), 'all', f'{h.sum()} of {len(t.full)} faces can never be seen')
    cost.update(full=len(t.full), street=len(t.views['street']), near=len(t.views['near']), beyond=len(t.views['beyond']), far=len(t.views['far']), solid=len(t.solid), doors=len(t.shut), draws=len(set(zip(t.outside.mat))) + len(set(zip(t.inside.mat))) + len(set(zip(t.doors.mat, ))), leaves=len(t.leaves)); return cost


def near_world(R, types, rows, folder, out):
    """Each copy where it stands: with its neighbours, the plinths, the streets and the painted lines."""
    by = collections.defaultdict(list); found = collections.defaultdict(list); tiles = sorted({r['tile'] for r in rows}); pos = np.array([r['at'] for r in rows]); ground = {}
    class W: pass
    for tile in tiles:
        m = re.search(r'T_(\d+)_(\d+)', tile); org = ORIGIN + np.array([int(m.group(1)), 0, int(m.group(2))]) * TILE; parts = []
        for k in ('plinths', 'streets', 'street_marks', 'ground'):
            g = one(folder / f'Meshes/{tile}_{k}.asset', [k], k)
            if g is not None and len(g): g.p = g.p + org; parts.append(g)
        ground[tile] = join(parts)
    def put(r): a = np.radians(r['yaw']); M = np.eye(4); M[0, 0] = M[2, 2] = np.cos(a); M[0, 2] = np.sin(a); M[2, 0] = -np.sin(a); M[:3, 3] = r['at']; return M
    for q, r in enumerate(rows):
        t = types[r['variant']]; me = t.views['street'].moved(put(r)); base = me.p.reshape(-1, 3); lo, hi = base.min(0) - .05, base.max(0) + .05; parts = [me]; tag = ['']
        for w in np.flatnonzero((np.abs(pos - r['at'])[:, [0, 2]].max(1) < 45) & (np.arange(len(rows)) != q)):
            o = types[rows[w]['variant']].views['street'].moved(put(rows[w])); k = ((o.p.max(1) > lo) & (o.p.min(1) < hi)).all(1)
            if k.any(): x = o[np.flatnonzero(k)]; x.src = np.array([rows[w]['id']] * len(x), object); parts.append(x)
        for tile in tiles: g = ground[tile]; k = ((g.p.max(1) > lo) & (g.p.min(1) < hi)).all(1) if len(g) else np.zeros(0, bool); parts += [g[np.flatnonzero(k)]] if k.any() else []
        f = join(parts); shift = r['at']; f.p = f.p - shift; tr = Tree(f.p); other = np.ones(len(f), np.int8); other[:len(me)] = 0; i, j, a, c, g = tr.overlaps(.001, 5e-4, other)
        if len(i) == 0: continue
        k = (i < len(me)) != (j < len(me)); i, j, a, c = i[k], j[k], a[k], c[k]
        if len(i) == 0: continue
        n, _ = f.geo; ok = seen(tr, f, c, n[i]) & ~same(f, i, j, c); w = np.where(i < len(me), j, i)
        for with_ in sorted({str(f.src[x]) for x in w[ok]}): z = ok & (f.src[w] == with_); b = np.flatnonzero(z)[a[z].argmax()]; mine = i[b] if i[b] < len(me) else j[b]; found[r['id']].append(dict(class_=C if a[z].sum() > .05 else P, with_=with_, size=round(float(a[z].sum()), 4), surface=surface(f, mine), local=c[b].round(2).tolist()))
    return found


ORIGIN = np.array([0., 0, 0]); TILE = 256.
def main():
    global ORIGIN, TILE
    ap = argparse.ArgumentParser(); ap.add_argument('--folder', default='Assets/FPSKit_Generated/Kesar'); ap.add_argument('--placements', default='Build/Kesar/kesar-placements.txt'); ap.add_argument('--plans', default='Assets/FPSKit_Generated/StreetSet/Source'); ap.add_argument('--out', required=True); ap.add_argument('--only', default=''); ap.add_argument('--compare', default=''); ap.add_argument('--gate', action='store_true'); ap.add_argument('--no-world', action='store_true'); o = ap.parse_args(); t0 = time.time()
    folder, out = ROOT / o.folder, ROOT / o.out; out.mkdir(parents=True, exist_ok=True); rows = []
    for l in (ROOT / o.placements).read_text().splitlines():
        x = l.split('|')
        if len(x) > 6: rows.append(dict(id=x[0], variant=x[1], tile=x[2], at=np.array(list(map(float, x[3].split()))), yaw=float(x[4])))
    grid = (ROOT / 'Assets/Scripts/Runtime/WorldGrid.cs').read_text(); m = re.search(r'OriginM\s*=\s*(-?[\d.]+)', grid); ORIGIN = np.array([1., 0, 1]) * float(m.group(1))
    mats = {}
    for p in list((ROOT / 'Assets/FPSKit_Generated').glob('*/Materials/*.mat.meta')) + list((ROOT / 'Assets/FPSKit_Generated').glob('*/*.mat.meta')): mats[re.search(r'guid: (\w+)', p.read_text()).group(1)] = p.name[:-9]
    keys = sorted({r['variant'] for r in rows}); keys = [k for k in keys if not o.only or k in o.only.split(',')]; con = json.loads((ROOT / 'WorldPlan/layers/designs.json').read_text()); model = {}
    def dig(x):
        if isinstance(x, dict):
            if str(x.get('key', '')).startswith('design.') and x.get('manifest'): model[x['key']] = x.get('parts_from') or x['manifest']
            [dig(v) for v in x.values()]
        elif isinstance(x, list): [dig(v) for v in x]
    dig(con); R = Report(); types, cost = {}, {}
    for k in keys:
        t = types[k] = Type(folder / 'Designs', k, mats); src = model[t.design]; n = len(R.rows); t1 = time.time(); cost[k] = check_type(R, t, json.loads((ROOT / o.plans / f'{src}.json').read_text())); c = collections.Counter(r['class_'] for r in R.rows[n:]); print(f'{k}: {c[C]} confirmed, {c[P]} potential, {time.time() - t1:.1f} s', flush=True)
    world = {} if o.no_world or o.only else near_world(R, types, rows, folder, out)
    with open(out / 'findings.csv', 'w', newline='') as h: w = csv.DictWriter(h, ['design', 'variant', 'view', 'check', 'class_', 'severity', 'x', 'y', 'z', 'size', 'surface', 'note']); w.writeheader(); w.writerows(R.rows)
    per = collections.defaultdict(collections.Counter)
    for r in R.rows: per[r['variant']][(r['class_'], r['check'])] += 1
    checks = sorted({r['check'] for r in R.rows if r['class_'] != I})
    with open(out / 'placements.csv', 'w', newline='') as h:
        w = csv.writer(h); w.writerow(['tile', 'id', 'design', 'variant', 'x', 'y', 'z', 'yaw', 'confirmed', 'potential'] + [f'{k}: {c}' for c in checks for k in (C, P)] + ['in one plane with neighbour or street', 'where'])
        for r in rows:
            if r['variant'] in per or r['variant'] in types: p = per[r['variant']]; x = world.get(r['id'], []); w.writerow([r['tile'], r['id'], types[r['variant']].design, r['variant'], *r['at'], r['yaw'], sum(v for k, v in p.items() if k[0] == C) + sum(y['class_'] == C for y in x), sum(v for k, v in p.items() if k[0] == P) + sum(y['class_'] == P for y in x)] + [p[(k, c)] for c in checks for k in (C, P)] + [len(x), '; '.join(f'{y["with_"]}: {y["size"]} m2 of {y["surface"]} at {y["local"]}' for y in x)])
    tot = collections.Counter((r['check'], r['class_']) for r in R.rows); copies = collections.Counter(r['variant'] for r in rows); lines = [f'{len(keys)} types, {sum(copies[k] for k in keys)} copies, {time.time() - t0:.0f} s', f'{"check":28s}{"confirmed":>10s}{"potential":>10s}{"copies with a confirmed one":>30s}']
    for c in sorted({k[0] for k in tot}): lines.append(f'{c:28s}{tot[(c, C)]:10d}{tot[(c, P)]:10d}{sum(copies[k] for k in keys if per[k][(C, c)]):30d}')
    lines.append(f'{"in one plane with neighbours":28s}{sum(x["class_"] == C for w in world.values() for x in w):10d}{sum(x["class_"] == P for w in world.values() for x in w):10d}{sum(any(x["class_"] == C for x in w) for w in world.values()):30d}')
    Sum = lambda q: sum(cost[k].get(q, 0) * copies[k] for k in keys); lines.append('over all copies: ' + ', '.join(f'{q} {Sum(q):,}' for q in ('full', 'street', 'near', 'beyond', 'far', 'solid', 'doors', 'hidden faces', 'coplanar decal pairs', 'coplanar other pairs')))
    json.dump(dict(types=cost, copies=copies, totals={f'{a}|{b}': v for (a, b), v in tot.items()}, world=world), open(out / 'types.json', 'w'), indent=1); fail = []
    if o.compare:
        old = json.load(open(ROOT / o.compare / 'types.json')); lines.append(f'against {o.compare} (confirmed, potential):')
        for c in sorted({k.split('|')[0] for k in old['totals']} | {k[0] for k in tot}): a, b = [old['totals'].get(f'{c}|{x}', 0) for x in (C, P)]; lines.append(f'  {c:28s}{a:6d} -> {tot[(c, C)]:<6d}{a and "" or ""}{b:6d} -> {tot[(c, P)]}'); fail += [f'{c}: {tot[(c, C)]} confirmed, {a} before'] if tot[(c, C)] > a else []
    fail += [f'{c}: {tot[(c, C)]} confirmed' for c in GATED if tot[(c, C)]]; lines.append('GATE ' + ('PASS' if not fail else 'FAIL: ' + '; '.join(fail))); (out / 'summary.txt').write_text('\n'.join(lines) + '\n'); print('\n'.join(lines)); sys.exit(1 if o.gate and fail else 0)


if __name__ == '__main__': main()
