"""First playable neighbourhood: design contracts, slots and placements, walking network and routes.

Rules: WORLD-001/002/003 (placements point at designs; neighbours read only contracts), WORLD-004 (reserved slots are
secured placeholders, sign text from the rule's parameter), WORLD-005 (contracts), WORLD-006 (stable ids).
"""
import heapq
import json
import math

import numpy as np

import wm_common as C


# ---------------------------------------------------------------- design contracts (WORLD-005)

def load_contracts():
    spec = C.load("designs.json")
    manifest = json.loads((C.ROOT / spec["manifest"]).read_text(encoding="utf-8"))
    mb = {b["key"]: b for b in manifest["buildings"]}
    contracts = {}
    types = {}
    for t in spec["types"]:
        layout = json.loads((C.ROOT / t["layout"]).read_text(encoding="utf-8"))
        x0, y0, x1, y1 = layout["plot"]
        types[t["key"]] = t
        for v in t["variants"]:
            b = mb.get(v["manifest"]) or {}
            parts_src = mb.get(v.get("parts_from", v["manifest"])) or b
            entrances = []
            for r in (b.get("routes") or parts_src.get("routes") or []):
                pts = r.get("pts") or []
                for k in range(0, len(pts) - 2, 3):
                    if pts[k + 1] >= -0.01:
                        e = [round(pts[k], 2), 0.0]
                        if all(abs(e[0] - q[0]) > 0.5 for q in entrances):
                            entrances.append(e)
                        break
            if not entrances:
                entrances = [[0.0, 0.0]]
            hinges = parts_src.get("hinges") or []
            storage_words = ("fridge", "almirah", "freezer", "cab_", "cupboard", "wardrobe", "locker")
            doors = [hg["name"] for hg in hinges if not any(w in hg["name"].lower() for w in storage_words)]
            storage = [hg["name"] for hg in hinges if any(w in hg["name"].lower() for w in storage_words)]
            shelves = [p.get("object") for p in (parts_src.get("picks") or []) if p.get("object")]
            contracts[v["key"]] = {
                "design": v["key"], "type": t["key"], "name": v["name"], "kind": t["kind"], "use": t["use"],
                "footprint": {"width": x1 - x0, "depth": y1 - y0, "plot": [x0, y0, x1, y1]},
                "height_limit_m": t["height_limit_m"], "storeys": t["storeys"], "terraced": t.get("terraced", False),
                "entrances": entrances,
                "road_connection": [[e[0], -0.5] for e in entrances],
                "nav_entries": entrances,
                "stateful_parts": {"doors": doors, "storage": storage, "shelf_slots": shelves},
                "source": {"layout": t["layout"], "manifest": v["manifest"], "parts_from": v.get("parts_from", v["manifest"])},
            }
    placeholders = {k["kind"]: k for k in spec["placeholders"]["kinds"]}
    return contracts, types, placeholders, spec


# ---------------------------------------------------------------- the plan

class Neighbourhood:
    def __init__(self, world, ids):
        self.W = world
        self.ids = ids
        self.cfg = world.cfg
        self.nb = C.load("neighbourhood.json")
        self.ox, self.oz = self.nb["origin"]
        self.size = self.nb["size_m"]
        self.contracts, self.types, self.placeholders, self.design_spec = load_contracts()
        self.placeholder_text = C.rule_parameter("WORLD-004", "placeholder_text")  # ARCH-013
        self.streets = {s["key"]: s for s in self.nb["streets"]}
        self.slots = []
        self.problems = []

    # local <-> world
    def to_world(self, p):
        return [p[0] + self.ox, p[1] + self.oz]

    # ------------------------------------------------------------ obstacles
    def street_poly(self, s, extra=0.0):
        a, b = np.array(s["points"][0], float), np.array(s["points"][-1], float)
        d = (b - a) / np.linalg.norm(b - a)
        n = np.array([-d[1], d[0]])
        hw = s["width"] / 2 + extra
        return np.array([a - n * hw, b - n * hw, b + n * hw, a + n * hw])

    def water_edge_u(self, v):
        """West water edge of the Vara (local u) at local v, from the same river data as the world map."""
        path, lev, hw = self.W.river_paths["river.vara"]
        z = v + self.oz
        k = int(np.argmin(np.abs(path[:, 1] - z) + (np.abs(path[:, 0] - (self.ox + 700)) > 1500) * 1e9))
        return path[k, 0] - hw[k] - self.ox, float(lev[k]), float(hw[k])

    def static_obstacles(self):
        obs = []
        for s in self.nb["streets"]:
            obs.append(("street:" + s["key"], self.street_poly(s)))
        for o in self.nb["open_spaces"]:
            if "rect" in o:
                u0, v0, u1, v1 = o["rect"]
                obs.append(("open:" + o["key"], np.array([[u0, v0], [u1, v0], [u1, v1], [u0, v1]], float)))
        ghat = self.streets["st.ghat"]
        e = ghat["points"][0][0] + ghat["width"] / 2
        obs.append(("open:os.promenade", np.array([[e, -50], [900, -50], [900, 900], [e, 900]], float)))
        return obs

    # ------------------------------------------------------------ slots
    def add_slot(self, key, poly, front, axis_y, info, entrances_local=None, access=None):
        sid = self.ids.id_for(key)
        poly = np.asarray(poly, float)
        slot = dict(info)
        slot.update({"id": sid, "key": key, "poly": poly, "front": list(map(float, front)), "axis_y": list(map(float, axis_y)),
                     "entrances": entrances_local or [list(map(float, front))], "access": access or []})
        self.slots.append(slot)
        return slot

    def design_slot_geom(self, design, front, street_dir):
        c = self.contracts[design]
        w, d = c["footprint"]["width"], c["footprint"]["depth"]
        sd = np.asarray(street_dir, float)
        ay = -sd / np.linalg.norm(sd)                   # local +y: away from the street
        ax = np.array([ay[1], -ay[0]])                  # local +x: across the plot (right-handed in plan)
        f = np.asarray(front, float)
        poly = np.array([f - ax * w / 2, f + ax * w / 2, f + ax * w / 2 + ay * d, f - ax * w / 2 + ay * d])
        ents = [list(f + ax * e[0] + ay * e[1]) for e in c["entrances"]]
        return poly, ents, ax, ay

    def placeholder_info(self, kind, name, ruin=False):
        ph = self.placeholders[kind]
        return {"design": None, "placeholder": kind, "placeholder_design": ph["key"], "name": name, "kind": kind,
                "use": "reserved", "secured": True, "ruin": ruin,
                "sign": self.placeholder_text.format(name=name)}  # WORLD-004

    def place_fixed(self):
        for f in self.nb["fixed_slots"]:
            if f.get("design"):
                poly, ents, ax, ay = self.design_slot_geom(f["design"], f["front"], f["street_dir"])
                c = self.contracts[f["design"]]
                info = {"design": f["design"], "design_type": c["type"], "name": c["name"], "kind": c["kind"], "use": c["use"],
                        "secured": False, "provisional": f.get("provisional", False), "note": f.get("note", ""), "fixed": True}
                self.add_slot(f["key"], poly, f["front"], ay, info, ents)
            else:
                info = self.placeholder_info(f["placeholder"], f["name"])
                info.update({"fixed": True, "note": f.get("note", "")})
                if "rect" in f:
                    u0, v0, u1, v1 = f["rect"]
                    poly = np.array([[u0, v0], [u1, v0], [u1, v1], [u0, v1]], float)
                    ents = f.get("entrances") or [[(u0 + u1) / 2, v0]]
                    self.add_slot(f["key"], poly, ents[0], [0, 1], info, ents, f.get("access"))
                else:
                    w, d = f["size"]
                    sd = np.asarray(f["street_dir"], float)
                    ay = -sd
                    ax = np.array([ay[1], -ay[0]])
                    fr = np.asarray(f["front"], float)
                    poly = np.array([fr - ax * w / 2, fr + ax * w / 2, fr + ax * w / 2 + ay * d, fr - ax * w / 2 + ay * d])
                    self.add_slot(f["key"], poly, fr, ay, info, [list(fr)])
        # ghats from the river edge
        gh = self.nb["ghats"]
        for g in gh["items"]:
            edge, lev, hw = self.water_edge_u(g["v"])
            u0, u1 = edge - gh["depth_m"], edge + 4
            v0, v1 = g["v"] - g["length"] / 2, g["v"] + g["length"] / 2
            poly = np.array([[u0, v0], [u1, v0], [u1, v1], [u0, v1]], float)
            info = self.placeholder_info("ghat", g["name"], ruin=g.get("ruin", False))
            info.update({"fixed": True, "water_level_m": round(lev, 2), "ground_m": self.nb["ground_m"],
                         "drop_m": round(self.nb["ground_m"] - lev, 2)})
            self.add_slot(g["key"], poly, [u0, g["v"]], [1, 0], info, [[u0, g["v"]]])

    # ------------------------------------------------------------ block interiors (reserved infill slots)
    def place_interiors(self):
        """Lay the land left inside each block out as reserved infill slots on a fixed module, with galis (interior
        lanes) between them, so a density option can later fill them without moving any road or plot. Every plot is
        a secured WORLD-004 placeholder until a design is placed into it."""
        cfgi = self.nb.get("interiors")
        self.gali = None
        if not cfgi:
            return
        res = 1.0
        n = int(self.size / res)
        cs = (np.arange(n) + 0.5) * res
        U, V = np.meshgrid(cs, cs)
        occ = np.zeros((n, n), bool)

        def stamp(poly):
            poly = np.asarray(poly, float)
            i0 = max(0, int(math.floor(poly[:, 0].min())) - 1)
            i1 = min(n, int(math.ceil(poly[:, 0].max())) + 1)
            j0 = max(0, int(math.floor(poly[:, 1].min())) - 1)
            j1 = min(n, int(math.ceil(poly[:, 1].max())) + 1)
            if i0 < i1 and j0 < j1:
                occ[j0:j1, i0:i1] |= C.points_in_polygon(U[j0:j1, i0:i1], V[j0:j1, i0:i1], poly)

        for _, poly in self.blockers():
            stamp(poly)
        # water and the promenade
        for j in range(n):
            edge, _, _ = self.water_edge_u(cs[j])
            occ[j, int(max(0, min(n, edge))):] = True
        # back setback behind every building and street
        sb = int(round(cfgi["back_setback_m"] / res))
        grown = occ.copy()
        for dy in range(-sb, sb + 1):
            for dx in range(-sb, sb + 1):
                grown |= _shift(occ, dy, dx)
        free = ~grown
        # connected components (4-neighbour label propagation)
        lab = np.where(free, np.arange(n * n).reshape(n, n) + 1, 0)
        while True:
            m = lab.copy()
            for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                sh = _shift(lab, dy, dx)
                m = np.where(free & (sh > 0), np.minimum(np.where(m > 0, m, sh), sh), m)
            if np.array_equal(m, lab):
                break
            lab = m
        mw, md = cfgi["module_m"]
        g = cfgi["gali_m"]
        taken = np.zeros((n, n), bool)
        ids = [k for k in np.unique(lab) if k > 0]
        count = 0
        for k in ids:
            comp = lab == k
            area = int(comp.sum())
            if area < cfgi["min_free_area_m2"]:
                continue
            J, I = np.nonzero(comp)
            integ = np.pad(comp.astype(np.int32).cumsum(0).cumsum(1), ((1, 0), (1, 0)))

            def full(u0, v0, w_, d_):
                if u0 < 0 or v0 < 0 or u0 + w_ > n or v0 + d_ > n:
                    return False
                tot = integ[v0 + d_, u0 + w_] - integ[v0, u0 + w_] - integ[v0 + d_, u0] + integ[v0, u0]
                return tot == w_ * d_

            best = []
            for (w_, d_) in ((mw, md), (md, mw)):
                got = []
                for v0 in range(int(J.min()) + g, int(J.max()) + 1, d_ + g):
                    for u0 in range(int(I.min()) + g, int(I.max()) + 1, w_ + g):
                        if full(u0, v0, w_, d_):
                            got.append((u0, v0, w_, d_))
                if len(got) > len(best):
                    best = got
            for (u0, v0, w_, d_) in best:
                taken[v0:v0 + d_, u0:u0 + w_] = True
                poly = np.array([[u0, v0], [u0 + w_, v0], [u0 + w_, v0 + d_], [u0, v0 + d_]], float)
                # entrance: middle of the first side that opens onto the gali
                cands = [((u0 + w_ / 2, v0 - 0.5), (0, 1)), ((u0 + w_ / 2, v0 + d_ + 0.5), (0, -1)),
                         ((u0 - 0.5, v0 + d_ / 2), (1, 0)), ((u0 + w_ + 0.5, v0 + d_ / 2), (-1, 0))]
                ent, ay = cands[0]
                for (eu, ev), a_ in cands:
                    jj, ii = int(ev), int(eu)
                    if 0 <= jj < n and 0 <= ii < n and comp[jj, ii]:
                        ent, ay = (eu, ev), a_
                        break
                info = self.placeholder_info("infill", cfgi["name"])
                info.update({"fixed": False, "interior": True, "module_m": [w_, d_]})
                self.add_slot(f"inf:@{u0},{v0}", poly, list(ent), list(ay), info, [list(map(float, ent))])
                count += 1
        # walkable: the galis and every unbuilt strip behind and between buildings (the old city's lanes)
        self.gali = ~occ & ~taken
        self.interior_count = count

    def blockers(self):
        out = [(k, p) for k, p in self.static_obstacles()]
        for s in self.slots:
            out.append(("slot:" + s["key"], s["poly"]))
            for a in s["access"]:
                u0, v0, u1, v1 = a
                out.append(("access:" + s["key"], np.array([[u0, v0], [u1, v0], [u1, v1], [u0, v1]], float)))
        return out

    def fits(self, poly, blockers, own_street):
        if poly.min() < -0.01 or poly.max() > self.size + 0.01:
            return False, "outside the neighbourhood"
        for k, b in blockers:
            if k == "street:" + own_street:
                if C.polys_overlap(poly, b, eps=0.05):
                    return False, k
                continue
            if C.polys_overlap(poly, b):
                return False, k
        return True, None

    def place_frontages(self):
        cycle = self.nb["shop_cycle"]
        blockers = self.blockers()
        self.frontage_stats = {}
        for f in self.nb["frontages"]:
            s = self.streets[f["street"]]
            a, b = np.array(s["points"][0], float), np.array(s["points"][-1], float)
            L = np.linalg.norm(b - a)
            d = (b - a) / L
            left = np.array([-d[1], d[0]])
            n = left if f["side"] == "left" else -left
            pat = []
            for p in f["pattern"]:
                if p.startswith("@shops"):
                    off = int(p.split("+")[1]) if "+" in p else 0
                    pat.extend(cycle[off:] + cycle[:off])
                else:
                    pat.append(p)
            pos, k, placed = float(f["from"]), 0, 0
            end = min(float(f["to"]), L)
            tries = 0
            while pos < end and tries < 5000:
                tries += 1
                design = pat[k % len(pat)]
                c = self.contracts[design]
                w, dep = c["footprint"]["width"], c["footprint"]["depth"]
                if dep > f["max_depth"] + 1e-6:
                    k += 1
                    continue
                if pos + w > end + 1e-6:
                    break
                front = a + d * (pos + w / 2) + n * (s["width"] / 2)
                poly, ents, ax, ay = self.design_slot_geom(design, front, -n)
                ok, why = self.fits(poly, blockers, s["key"])
                if ok:
                    key = f"lot:{f['key']}@{int(round(pos))}"
                    info = {"design": design, "design_type": c["type"], "name": c["name"], "kind": c["kind"], "use": c["use"],
                            "secured": False, "frontage": f["key"], "fixed": False}
                    slot = self.add_slot(key, poly, front, ay, info, ents)
                    blockers.append(("slot:" + key, slot["poly"]))
                    pos += w + f["gap"]
                    k += 1
                    placed += 1
                else:
                    pos += 1.0
            self.frontage_stats[f["key"]] = placed

    # ------------------------------------------------------------ walking network
    def walk_raster(self):
        res = self.cfg["neighbourhood"]["walk_raster_m"]
        n = int(self.size / res)
        cs = (np.arange(n) + 0.5) * res
        U, V = np.meshgrid(cs, cs)
        walk = np.zeros((n, n), bool)
        side = self.nb["sidewalk_m"]
        self.crossings = []

        def box(poly):
            poly = np.asarray(poly, float)
            i0 = max(0, int(math.floor(poly[:, 0].min() / res)) - 1)
            i1 = min(n, int(math.ceil(poly[:, 0].max() / res)) + 1)
            j0 = max(0, int(math.floor(poly[:, 1].min() / res)) - 1)
            j1 = min(n, int(math.ceil(poly[:, 1].max() / res)) + 1)
            return slice(j0, j1), slice(i0, i1)

        def stamp_poly(poly, value=True):
            sj, si = box(poly)
            if sj.start >= sj.stop or si.start >= si.stop:
                return
            m = C.points_in_polygon(U[sj, si], V[sj, si], poly)
            sub = walk[sj, si]
            if value:
                sub |= m
            else:
                sub &= ~m

        def strip(a, b, off0, off1, width_dir_n):
            a, b = np.asarray(a, float), np.asarray(b, float)
            return np.array([a + width_dir_n * off0, b + width_dir_n * off0, b + width_dir_n * off1, a + width_dir_n * off1])

        for s in self.nb["streets"]:
            a, b = np.array(s["points"][0], float), np.array(s["points"][-1], float)
            d = (b - a) / np.linalg.norm(b - a)
            nrm = np.array([-d[1], d[0]])
            hw = s["width"] / 2
            if s["class"] in side:
                sw = side[s["class"]]
                stamp_poly(strip(a, b, hw - sw, hw, nrm))
                stamp_poly(strip(a, b, -hw, -hw + sw, nrm))
            else:
                stamp_poly(strip(a, b, -hw, hw, nrm))
        # crossings: at every junction across each street with sidewalks, plus mid-block every <= max spacing
        maxsp = self.cfg["neighbourhood"]["crossing_max_spacing_m"]
        sts = self.nb["streets"]
        junctions = {}
        for i, s1 in enumerate(sts):
            for s2 in sts[i + 1:]:
                pts = C.polyline_intersections(np.array(s1["points"], float), np.array(s2["points"], float))
                if not pts:
                    # T-junction: an end point on the other street's centreline
                    for s_, o_ in ((s1, s2), (s2, s1)):
                        for e in (s_["points"][0], s_["points"][-1]):
                            dd, _, _ = C.dist_point_polyline(e, np.array(o_["points"], float))
                            if dd < 0.5:
                                pts.append(np.array(e, float))
                for p in pts:
                    junctions.setdefault(s1["key"], []).append((p, s2))
                    junctions.setdefault(s2["key"], []).append((p, s1))
        for s in sts:
            if s["class"] not in side:
                continue
            a, b = np.array(s["points"][0], float), np.array(s["points"][-1], float)
            L = np.linalg.norm(b - a)
            d = (b - a) / L
            nrm = np.array([-d[1], d[0]])
            hw = s["width"] / 2
            spots = []
            for p, other in junctions.get(s["key"], []):
                t = float((p - a) @ d)
                for sgn in (-1, 1):
                    tt = t + sgn * (other["width"] / 2 + 2.5)
                    if 0 <= tt <= L:
                        spots.append(tt)
            base = sorted(set([0.0, L] + [float((p - a) @ d) for p, _ in junctions.get(s["key"], [])]))
            for t0, t1 in zip(base[:-1], base[1:]):
                gap = t1 - t0
                k = int(math.ceil(gap / maxsp)) - 1
                for m in range(1, k + 1):
                    spots.append(t0 + gap * m / (k + 1))
            for t in spots:
                c = a + d * t
                poly = np.array([c - d * 2 - nrm * hw, c + d * 2 - nrm * hw, c + d * 2 + nrm * hw, c - d * 2 + nrm * hw])
                stamp_poly(poly)
                self.crossings.append({"street": s["key"], "at": [round(float(c[0]), 2), round(float(c[1]), 2)],
                                       "kind": "zebra + tactile + audible signal" if s["class"] in ("arterial", "collector") else "zebra + tactile"})
        for o in self.nb["open_spaces"]:
            if "rect" in o:
                u0, v0, u1, v1 = o["rect"]
                stamp_poly(np.array([[u0, v0], [u1, v0], [u1, v1], [u0, v1]], float))
        ghat = self.streets["st.ghat"]
        e = ghat["points"][0][0] + ghat["width"] / 2
        for v in range(0, self.size, 4):
            edge, _, _ = self.water_edge_u(v + 2)
            stamp_poly(np.array([[e, v], [edge - 1, v], [edge - 1, v + 4], [e, v + 4]], float))
        # slots are not walkable (their doors are their entrances); access corridors are
        for s in self.slots:
            stamp_poly(s["poly"], False)
        for s in self.slots:
            for a_ in s["access"]:
                u0, v0, u1, v1 = a_
                stamp_poly(np.array([[u0, v0], [u1, v0], [u1, v1], [u0, v1]], float))
        # galis: the lanes between block-interior plots are walkable
        if getattr(self, "gali", None) is not None and self.gali.shape == walk.shape:
            walk |= self.gali
        self.walk = walk
        self.res = res
        return walk

    def nearest_walk(self, p, max_r=30):
        res = self.res
        i, j = int(p[0] / res), int(p[1] / res)
        n = self.walk.shape[0]
        for r in range(0, int(max_r / res) + 1):
            best = None
            for jj in range(max(0, j - r), min(n, j + r + 1)):
                for ii in range(max(0, i - r), min(n, i + r + 1)):
                    if self.walk[jj, ii]:
                        dd = (ii - i) ** 2 + (jj - j) ** 2
                        if best is None or dd < best[0]:
                            best = (dd, (jj, ii))
            if best:
                return best[1], math.sqrt(best[0]) * res
        return None, None

    def dijkstra(self, start):
        n = self.walk.shape[0]
        dist = np.full((n, n), np.inf)
        par = np.full((n, n, 2), -1, np.int32)
        dist[start] = 0
        pq = [(0.0, start)]
        steps = [(1, 0, 1), (-1, 0, 1), (0, 1, 1), (0, -1, 1), (1, 1, 1.4142), (1, -1, 1.4142), (-1, 1, 1.4142), (-1, -1, 1.4142)]
        walk = self.walk
        while pq:
            dcur, (j, i) = heapq.heappop(pq)
            if dcur > dist[j, i]:
                continue
            for dj, di, c in steps:
                jj, ii = j + dj, i + di
                if 0 <= jj < n and 0 <= ii < n and walk[jj, ii]:
                    if dj and di and not (walk[j + dj, i] and walk[j, i + di]):
                        continue
                    nd = dcur + c
                    if nd < dist[jj, ii]:
                        dist[jj, ii] = nd
                        par[jj, ii] = (j, i)
                        heapq.heappush(pq, (nd, (jj, ii)))
        return dist * self.res, par

    def route(self, par, goal):
        out = [goal]
        cur = goal
        while True:
            pj, pi = par[cur]
            if pj < 0:
                break
            cur = (int(pj), int(pi))
            out.append(cur)
        out.reverse()
        pts = np.array([[(i + 0.5) * self.res, (j + 0.5) * self.res] for j, i in out])
        return rdp(pts, 1.5)

    def build(self):
        self.place_fixed()
        self.place_frontages()
        self.place_interiors()
        self.walk_raster()
        by_key = {s["key"]: s for s in self.slots}
        home = by_key["slot.k.family-home"]
        start, link = self.nearest_walk(home["entrances"][0])
        self.home_dist, self.home_par = self.dijkstra(start)
        # every slot's entrances must reach the walking network and the family home
        self.unreachable = []
        self.long_links = []
        for s in self.slots:
            best = math.inf
            for e in s["entrances"]:
                cell, lk = self.nearest_walk(e, 30)
                if cell is None:
                    continue
                if lk > 3.0:
                    self.long_links.append({"slot": s["id"], "key": s["key"], "link_m": round(lk, 1)})
                best = min(best, self.home_dist[cell] + lk)
            s["walk_from_home_m"] = None if not np.isfinite(best) else round(float(best), 1)
            if not np.isfinite(best):
                self.unreachable.append({"slot": s["id"], "key": s["key"], "name": s.get("name")})
        self.routes = []
        for r in self.nb["routes"]:
            src = by_key[r["from"]]
            if r["to"].startswith("@first:"):
                want = r["to"].split(":", 1)[1]
                cands = [s for s in self.slots if s.get("design") == want and s.get("walk_from_home_m") is not None]
                dst = min(cands, key=lambda s: s["walk_from_home_m"]) if cands else None
            else:
                dst = by_key.get(r["to"])
            if dst is None:
                self.routes.append({"key": r["key"], "name": r["name"], "ok": False, "why": "no destination"})
                continue
            sc, _ = self.nearest_walk(src["entrances"][0])
            dist, par = (self.home_dist, self.home_par) if src is home else self.dijkstra(sc)
            best = None
            for e in dst["entrances"]:
                cell, lk = self.nearest_walk(e, 30)
                if cell is not None and np.isfinite(dist[cell]):
                    if best is None or dist[cell] < best[0]:
                        best = (float(dist[cell]) + lk, cell, e)
            if best is None:
                self.routes.append({"key": r["key"], "name": r["name"], "ok": False, "why": "unreachable"})
                continue
            pts = self.route(par, best[1])
            straight = float(np.linalg.norm(np.asarray(src["entrances"][0]) - np.asarray(best[2])))
            self.routes.append({"key": r["key"], "id": self.ids.id_for(r["key"]), "name": r["name"], "ok": True,
                                "from": src["id"], "to": dst["id"], "length_m": round(best[0], 1),
                                "straight_m": round(straight, 1), "detour": round(best[0] / max(straight, 1), 2),
                                "points": [self.to_world(p) for p in pts.tolist()]})
        return self


def rdp(pts, eps):
    if len(pts) < 3:
        return pts
    a, b = pts[0], pts[-1]
    ab = b - a
    L = np.linalg.norm(ab)
    if L < 1e-9:
        d = np.linalg.norm(pts - a, axis=1)
    else:
        d = np.abs(ab[0] * (pts[:, 1] - a[1]) - ab[1] * (pts[:, 0] - a[0])) / L
    k = int(np.argmax(d))
    if d[k] > eps:
        return np.vstack([rdp(pts[:k + 1], eps)[:-1], rdp(pts[k:], eps)])
    return np.array([a, b])


def _shift(a, dy, dx):
    out = np.zeros_like(a)
    H, W = a.shape
    out[max(dy, 0):H + min(dy, 0), max(dx, 0):W + min(dx, 0)] = a[max(-dy, 0):H + min(-dy, 0), max(-dx, 0):W + min(-dx, 0)]
    return out
