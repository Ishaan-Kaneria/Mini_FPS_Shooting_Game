#!/usr/bin/env python3
"""Read-only helper for DEMO_JOBS.md: walking distances between Kesar placements along the named streets.

Graph = the centre lines of the 11 named streets (WorldPlan/export/g3a_streets.json), split at every crossing of two
centre lines. A placement's door (m4_map.json 'entrances') is joined to the nearest point of a centre line; that
straight leg is added to the length. Inner lanes and passages are left out on purpose: every demo route keeps to
named streets. Usage:  python3 Docs/demo/jobs/route_lengths.py [SLT-A SLT-B ...]   (pairs)
        python3 Docs/demo/jobs/route_lengths.py --point SLT-ID lx ly lz   (a design-local point in the world)
With no arguments it lists candidate homes and shops that face a named street."""
import json, sys, heapq, math, os
R = os.path.join(os.path.dirname(__file__), '..', '..', '..')
g = json.load(open(os.path.join(R, 'WorldPlan/export/g3a_streets.json')))
m = json.load(open(os.path.join(R, 'WorldPlan/export/m4_map.json')))
place = {}
for line in open(os.path.join(R, 'Build/Kesar/kesar-placements.txt')):
    f = line.strip().split('|')
    if f[0].startswith('SLT'): place[f[0]] = f[1]
slots = {s['id']: s for s in m['slots']}
segs = []  # (x1,z1,x2,z2,name,width)
for s in g['streets']:
    p = s['pts']
    for i in range(0, len(p) - 2, 2): segs.append((p[i], p[i+1], p[i+2], p[i+3], s['name'], s['width']))
# nodes: segment ends + intersections
def inter(a, b):
    (ax1, az1, ax2, az2), (bx1, bz1, bx2, bz2) = a[:4], b[:4]
    if ax1 == ax2 and bz1 == bz2:  # a vertical, b horizontal
        x, z = ax1, bz1
    elif az1 == az2 and bx1 == bx2:
        x, z = bx1, az1
    else: return None
    on = lambda s: min(s[0], s[2]) - .01 <= x <= max(s[0], s[2]) + .01 and min(s[1], s[3]) - .01 <= z <= max(s[1], s[3]) + .01
    return (x, z) if on(a) and on(b) else None
cuts = {i: {(s[0], s[1]), (s[2], s[3])} for i, s in enumerate(segs)}
for i in range(len(segs)):
    for j in range(i + 1, len(segs)):
        p = inter(segs[i], segs[j])
        if p: cuts[i].add(p); cuts[j].add(p)
adj = {}
def edge(a, b):
    d = math.dist(a, b); adj.setdefault(a, []).append((b, d)); adj.setdefault(b, []).append((a, d))
for i, s in enumerate(segs):
    pts = sorted(cuts[i], key=lambda p: math.dist(p, (s[0], s[1])))
    for a, b in zip(pts, pts[1:]): edge(a, b)
def snap(x, z):
    best = None
    for s in segs:
        x1, z1, x2, z2 = s[:4]; dx, dz = x2 - x1, z2 - z1; L = dx*dx + dz*dz
        t = max(0, min(1, ((x - x1)*dx + (z - z1)*dz) / L)); px, pz = x1 + t*dx, z1 + t*dz
        d = math.dist((x, z), (px, pz)) - s[5] / 2  # metres from the street's edge
        if best is None or d < best[0]: best = (d, (px, pz), s)
    return best
def door(sid):
    e = slots[sid]['entrances']; return (e[0], e[1]) if e else (slots[sid]['cx'], slots[sid]['cz'])
def route(a, b):
    pa, pb = door(a), door(b); sa, sb = snap(*pa), snap(*pb)
    na, nb = ('A',), ('B',)
    # join each snapped door point to every graph node on its own street segment
    def nodes_on(s):
        x1, z1, x2, z2 = s[:4]
        return [n for n in adj if (x1 == x2 == n[0] and min(z1, z2) - .01 <= n[1] <= max(z1, z2) + .01) or (z1 == z2 == n[1] and min(x1, x2) - .01 <= n[0] <= max(x1, x2) + .01)]
    G = {k: list(v) for k, v in adj.items()}; G[na] = []; G[nb] = []
    for n, (d, p, s) in ((na, sa), (nb, sb)):
        for q in nodes_on(s): w = math.dist(p, q); G[n].append((q, w)); G[q].append((n, w))
    if sa[2] is sb[2]: G[na].append((nb, math.dist(sa[1], sb[1])))
    dist = {na: 0}; pq = [(0, na)]
    while pq:
        d, u = heapq.heappop(pq)
        if u == nb: break
        if d > dist.get(u, 1e18): continue
        for v, w in G.get(u, []):
            if d + w < dist.get(v, 1e18): dist[v] = d + w; heapq.heappush(pq, (d + w, v))
    legs = math.dist(pa, sa[1]) + math.dist(pb, sb[1])
    return dist[nb] + legs, sa, sb
if len(sys.argv) > 1 and sys.argv[1] != '--point':
    a = sys.argv[1:]
    for x, y in zip(a[::2], a[1::2]):
        L, sa, sb = route(x, y)
        print(f"{x} ({place.get(x)}) door {door(x)} on {sa[2][4]}  ->  {y} ({place.get(y)}) door {door(y)} on {sb[2][4]}: {L:.0f} m")
elif len(sys.argv) == 1:
    for sid, s in sorted(slots.items()):
        if not s['entrances']: continue
        d, p, st = snap(*door(sid))
        if d < 4: print(sid, place.get(sid), s['kind'], door(sid), st[4], f"{d:.1f} m from street edge")

# --- Interaction points (added 2026-12-22 for LIFE-008) -------------------------------------------------------------
# A design's rooms (Assets/FPSKit_Generated/Inspection/Source/manifest.json) are in plot-local metres: lx across the
# front, ly depth from the plot's street edge (into the building), lz height above the site ground. In the world a
# placement's origin is the middle of its plot front at site-ground height (Build/Kesar/kesar-placements.txt), and
# (lx, ly) -> Unity local (X = -lx, Z = -ly), then turned by the placement's yaw. Checked against every chosen slot's
# m4_map 'entrances' (the design's own route start points land on them to 0.01 m).
def placement(sid):
    for line in open(os.path.join(R, 'Build/Kesar/kesar-placements.txt')):
        f = line.strip().split('|')
        if f[0] == sid:
            x, y, z = map(float, f[3].split()); return x, y, z, float(f[4])
def to_world(sid, lx, ly, lz):
    ox, oy, oz, yaw = placement(sid); t = math.radians(yaw); X, Z = -lx, -ly
    return (round(ox + X*math.cos(t) + Z*math.sin(t), 2), round(oy + lz, 3), round(oz - X*math.sin(t) + Z*math.cos(t), 2))
def facing(sid):
    """World compass yaw (degrees, 0 = +z north, 90 = +x east) of 'into the building' (+ly)."""
    _, _, _, yaw = placement(sid); t = math.radians(yaw)
    dx, dz = -math.sin(t), -math.cos(t)
    return round(math.degrees(math.atan2(dx, dz)) % 360, 1)
if __name__ == '__main__' and len(sys.argv) > 1 and sys.argv[1] == '--point':
    sid, lx, ly, lz = sys.argv[2], *map(float, sys.argv[3:6])
    print(sid, to_world(sid, lx, ly, lz), 'facing', facing(sid))
