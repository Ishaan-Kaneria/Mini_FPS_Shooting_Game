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

    # ------------------------------------------------------------ block interiors (organic lanes and plots)
    def place_interiors(self):
        """Old Kesar's block interiors as they grow over generations: winding lanes and passages from the block edge,
        dead ends, small chowks at junctions, and irregular plots facing the lanes with varied setbacks. Each block is
        laid out from a seed derived from its own position, so editing one block leaves every other block unchanged.
        House plots use the B design's contract footprint; leftover pockets become smaller plots for other uses.
        allocate_interiors() then decides which plots are houses (approved: 309) and what the rest are."""
        cfgi = self.nb.get("interiors")
        self.gali = None
        self.lanes = []
        self.chowks = []
        self.gates = []
        self.interior_candidates = []
        if not cfgi:
            return
        n = int(self.size)
        cs = np.arange(n) + 0.5
        occ = np.zeros((n, n), bool)
        for _, poly in self.blockers():
            _stamp(occ, poly, cs)
        for j in range(n):
            edge, _, _ = self.water_edge_u(cs[j])
            occ[j, int(max(0, min(n, edge))):] = True
        sb = int(round(cfgi["back_setback_m"]))
        grown = occ.copy()
        for dy in range(-sb, sb + 1):
            for dx in range(-sb, sb + 1):
                grown |= _shift(occ, dy, dx)
        free = ~grown
        lab = _label(free)
        taken = np.zeros((n, n), bool)
        taken_g = np.zeros((n, n), bool)  # plots grown by 1 m: a sub-cell sliver can never overlap (1 m cell-centre test)
        lane_all = np.zeros((n, n), bool)
        open_all = np.zeros((n, n), bool)
        house_designs = cfgi["house_designs"]
        gate_streets = set(cfgi.get("gate_streets", []))
        comps = []
        for k in np.unique(lab):
            if k == 0:
                continue
            m = lab == k
            if m.sum() < cfgi["min_free_area_m2"]:
                continue
            J, I = np.nonzero(m)
            comps.append((int(J.min()), int(I.min()), int(J.max()) + 1, int(I.max()) + 1, k))
        for (j0, i0, j1, i1, k) in sorted(comps):
            anchor = f"interior@{i0},{j0}"
            rng = C.key_rng(anchor, 230012)
            pad = 2
            wj0, wi0, wj1, wi1 = max(0, j0 - pad), max(0, i0 - pad), min(n, j1 + pad), min(n, i1 + pad)
            comp = (lab[wj0:wj1, wi0:wi1] == k)
            lanes, paths, junctions, mouths = _pol_lanes(comp, rng, cfgi)
            # chowks: some lane junctions open into a small square
            open_ = np.zeros_like(comp)
            yy, xx = np.ogrid[:comp.shape[0], :comp.shape[1]]
            for (jx, jy) in junctions:
                if rng.random() < cfgi["chowk_chance"] and all(math.hypot(jx + wi0 - c_["at_local"][0], jy + wj0 - c_["at_local"][1]) > 45 for c_ in self.chowks):
                    r_ = rng.uniform(5, 8)
                    open_ |= ((yy - jy) ** 2 + (xx - jx) ** 2 <= r_ * r_) & comp
                    self.chowks.append({"at_local": [jx + wi0, jy + wj0], "radius_m": round(float(r_), 1)})
            lane_all[wj0:wj1, wi0:wi1] |= lanes
            open_all[wj0:wj1, wi0:wi1] |= open_
            for pth, wid, kind in paths:
                pts = pth[::4].tolist() + [pth[-1].tolist()]
                self.lanes.append({"points": [[float(x + wi0), float(y + wj0)] for x, y in pts], "width": wid, "kind": kind})
            # pol gates: lane mouths that open towards a pol or residential street
            for (gx, gy) in mouths[:cfgi["gates_per_block"]]:
                gu, gv = gx + wi0, gy + wj0
                near = min(((C.dist_point_polyline([gu, gv], np.asarray(st["points"], float))[0], st["key"])
                            for st in self.nb["streets"]), key=lambda t: t[0])
                if near[0] < 45 and near[1] in gate_streets:
                    self.gates.append({"key": f"gate.k@{int(gu)},{int(gv)}", "at_local": [float(gu), float(gv)], "street": near[1]})
            # plots along the lanes, both sides, facing the lane
            avail = comp & ~lanes & ~open_
            win = {"j0": wj0, "i0": wi0, "shape": comp.shape}
            for mode, (pth, wid, kind) in [(m_, pw) for m_ in ("house", "small") for pw in paths]:
                for side in (1, -1):
                    t = 0
                    while t < len(pth) - 2:
                        a_, b_ = pth[t], pth[min(t + 2, len(pth) - 1)]
                        d = b_ - a_
                        if np.linalg.norm(d) < 1e-6:
                            t += 1
                            continue
                        d = d / np.linalg.norm(d)
                        nrm = np.array([-d[1], d[0]]) * side
                        placed = None
                        for setback in ((float(rng.choice(cfgi["setbacks_m"])), 0.0) if mode == "house" else ()):
                            f = a_ + [wi0, wj0] + nrm * (wid / 2 + 0.3 + setback)
                            design = house_designs[int(rng.integers(len(house_designs)))]
                            poly, ents, ax, ay = self.design_slot_geom(design, f, -nrm)
                            poly = poly + ax * 0.0
                            if _fits_raster(poly, avail, taken_g, win):
                                placed = (poly, ents, ay, design, setback, f)
                                break
                        if placed is None and mode == "small":
                            for _ in range(3):
                                fw, fd = rng.uniform(*cfgi["small_plot_w"]), rng.uniform(*cfgi["small_plot_d"])
                                f = a_ + [wi0, wj0] + nrm * (wid / 2 + 0.3)
                                ax_ = np.array([nrm[1], -nrm[0]])
                                pl = np.array([f - ax_ * fw / 2, f + ax_ * fw / 2, f + ax_ * fw / 2 + nrm * fd, f - ax_ * fw / 2 + nrm * fd])
                                if _fits_raster(pl, avail, taken_g, win):
                                    placed = (pl, [list(f)], nrm, None, 0.0, f)
                                    break
                        if placed is None:
                            t += 1
                            continue
                        poly, ents, ay, design, setback, f = placed
                        _stamp(taken, poly, cs)
                        _stamp(taken_g, _grow(poly, 1.0), cs)
                        cx, cz = poly.mean(0)
                        self.interior_candidates.append({
                            "key": f"inf:@{int(round(cx))},{int(round(cz))}", "poly": poly, "front": list(map(float, f)),
                            "axis_y": list(map(float, ay)), "entrances": [list(map(float, e)) for e in ents],
                            "house_design": design, "area_m2": round(float(C.polygon_area(poly)), 1), "setback_m": setback,
                            "block": anchor})
                        wdt = float(np.linalg.norm(poly[1] - poly[0]))
                        t += max(1, int(round(wdt + rng.uniform(0, 1.0))))
        for ch in self.chowks:
            ch["key"] = f"os.chowk@{int(ch['at_local'][0])},{int(ch['at_local'][1])}"
        self.lane_raster = lane_all
        self.open_raster = open_all
        # walkable: lanes, chowks and every unbuilt pocket (courtyards behind buildings)
        self.gali = ~occ & ~taken
        self.allocate_interiors()

    def allocate_interiors(self):
        """Half built (approved 2026-12-13): the approved number of plots become houses, chosen by a smooth seeded
        field plus the street context (quieter interiors favour homes), never an alternating pattern; every other plot
        gets a use from its surroundings. Each plot's own choice is seeded by its own key."""
        cfgi = self.nb["interiors"]
        cands = self.interior_candidates
        if not cands:
            self.interior_count = 0
            return
        P = np.array([c_["poly"].mean(0) for c_ in cands])
        X, Z = P[:, 0] + self.ox, P[:, 1] + self.oz
        field = C.value_noise(X, Z, cfgi["house_field_wavelength_m"], 230113)
        def dist_to(keys):
            out = np.full(len(P), 1e9)
            for st in self.nb["streets"]:
                if st["key"] in keys:
                    L = np.asarray(st["points"], float)
                    out = np.minimum(out, [C.dist_point_polyline(p, L)[0] for p in P])
            return out
        d_main = dist_to({"st.station", "st.ghat"})
        d_bazaar = dist_to({"st.bazaar", "st.bazaar-south", "st.vav"})
        d_mill = dist_to({"st.mill", "st.chawl"})
        d_pol = dist_to({"st.pol-lane", "st.kansara", "st.mochi", "st.pol"})
        hist = np.full(len(P), 1e9)
        for s in self.slots:
            if s.get("kind") in ("stepwell", "ruin", "ghat", "shrine"):
                c0 = s["poly"].mean(0)
                hist = np.minimum(hist, np.linalg.norm(P - c0, axis=1))
        quiet = np.clip(d_main / 90.0, 0, 1) * 0.6 + np.clip(d_bazaar / 60.0, 0, 1) * 0.4
        score = 0.65 * field + 0.35 * quiet
        capable = np.array([c_["house_design"] is not None for c_ in cands])
        want = cfgi["houses"]
        ranked = [i for i in np.argsort(-score) if capable[i]]
        # the threshold that gives exactly the approved count on the approved layers (reported, used to calibrate)
        self.house_threshold_calibrated = float((score[ranked[want - 1]] + score[ranked[want]]) / 2) if len(ranked) > want else None
        thr = cfgi.get("house_score_min")
        house = np.zeros(len(cands), bool)
        if thr is not None:
            # local: each plot decides from its own score, so an edit elsewhere can never flip it (isolation test)
            house[:] = capable & (score >= thr)
        else:
            house[ranked[:want]] = True
        self.house_threshold = thr
        self.house_shortfall = max(0, want - int(house.sum()))
        uses = cfgi["other_uses"]
        names = {u["kind"]: u["name"] for u in uses}
        counts = {}
        for i, c_ in enumerate(cands):
            if house[i]:
                design = c_["house_design"]
                ct = self.contracts[design]
                info = {"design": design, "design_type": ct["type"], "name": ct["name"], "kind": ct["kind"], "use": ct["use"],
                        "secured": False, "fixed": False, "interior": True}
            else:
                w_ = {}
                for u in uses:
                    v = u["weight"]
                    if c_["area_m2"] < u.get("min_area_m2", 0):
                        v = 0.0
                    if d_main[i] < 70 or d_bazaar[i] < 40:
                        v *= u.get("near_main", 1.0)
                    if hist[i] < 120:
                        v *= u.get("near_historic", 1.0)
                    if d_mill[i] < 90:
                        v *= u.get("near_mill", 1.0)
                    if d_pol[i] < 60:
                        v *= u.get("near_pol", 1.0)
                    w_[u["kind"]] = v
                tot = sum(w_.values())
                r_ = C.key_rng(c_["key"], 230114).random() * tot
                kind = None
                for kk, v in w_.items():
                    r_ -= v
                    if r_ <= 0:
                        kind = kk
                        break
                kind = kind or "vacant"
                info = self.placeholder_info(kind, names[kind])
                info.update({"fixed": False, "interior": True})
            info.update({"setback_m": c_["setback_m"], "block": c_["block"], "area_m2": c_["area_m2"]})
            counts[info["kind"]] = counts.get(info["kind"], 0) + 1
            self.add_slot(c_["key"], c_["poly"], c_["front"], c_["axis_y"], info, c_["entrances"])
        self.interior_count = len(cands)
        self.interior_uses = counts
        self.interior_houses = int(house.sum())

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
                key = f"lot:{f['key']}@{int(round(pos))}"
                rng_ = C.key_rng(key, 230115)
                setback = 0.0 if c["terraced"] else float(rng_.choice(self.nb["interiors"]["setbacks_m"]))
                poly, ents, ax, ay = self.design_slot_geom(design, front + n * setback, -n)
                ok, why = self.fits(poly, blockers, s["key"])
                if not ok and setback > 0:
                    setback = 0.0
                    poly, ents, ax, ay = self.design_slot_geom(design, front, -n)
                    ok, why = self.fits(poly, blockers, s["key"])
                if ok:
                    roof = self.nb["interiors"]["roof_overrides"]
                    info = {"design": design, "design_type": c["type"], "name": c["name"], "kind": c["kind"], "use": c["use"],
                            "secured": False, "frontage": f["key"], "fixed": False, "setback_m": setback,
                            # WORLD-002 override (a part removed): rooflines vary without a new design
                            "overrides": {"roof_parts_removed": roof[int(rng_.integers(len(roof)))]}}
                    slot = self.add_slot(key, poly, list(front + n * setback), ay, info, ents)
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



def _stamp(mask, poly, cs):
    poly = np.asarray(poly, float)
    n = mask.shape[0]
    i0 = max(0, int(math.floor(poly[:, 0].min())) - 1)
    i1 = min(n, int(math.ceil(poly[:, 0].max())) + 1)
    j0 = max(0, int(math.floor(poly[:, 1].min())) - 1)
    j1 = min(n, int(math.ceil(poly[:, 1].max())) + 1)
    if i0 < i1 and j0 < j1:
        U, V = np.meshgrid(cs[i0:i1], cs[j0:j1])
        mask[j0:j1, i0:i1] |= C.points_in_polygon(U, V, poly)


def _grow(poly, d):
    """a convex polygon pushed out by about d along both adjacent edges at every corner (exact for a rectangle)"""
    P = np.asarray(poly, float)
    n = len(P)
    out = []
    for i in range(n):
        a = P[i] - P[(i + 1) % n]
        b = P[i] - P[i - 1]
        out.append(P[i] + d * (a / (np.linalg.norm(a) or 1) + b / (np.linalg.norm(b) or 1)))
    return np.asarray(out)


def _fits_raster(poly, avail, taken, win):
    """every 1 m cell under the polygon is available (inside the block, off lanes and chowks) and not yet taken"""
    j0w, i0w = win["j0"], win["i0"]
    H, W = win["shape"]
    loc = np.asarray(poly, float) - [i0w, j0w]
    if loc[:, 0].min() < 0 or loc[:, 1].min() < 0 or loc[:, 0].max() > W or loc[:, 1].max() > H:
        return False
    i0, i1 = int(math.floor(loc[:, 0].min())), int(math.ceil(loc[:, 0].max()))
    j0, j1 = int(math.floor(loc[:, 1].min())), int(math.ceil(loc[:, 1].max()))
    U, V = np.meshgrid(np.arange(i0, i1) + 0.5, np.arange(j0, j1) + 0.5)
    m = C.points_in_polygon(U, V, loc)
    if not m.any():
        return False
    a = avail[j0:j1, i0:i1]
    t = taken[j0 + j0w:j1 + j0w, i0 + i0w:i1 + i0w]
    return bool(a[m].all() and not t[m].any())


def _label(free):
    """4-neighbour connected components (iterative min-label propagation)"""
    n = free.shape[0]
    lab = np.where(free, np.arange(free.size).reshape(free.shape) + 1, 0)
    while True:
        m = lab.copy()
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            sh = _shift(lab, dy, dx)
            m = np.where(free & (sh > 0), np.minimum(np.where(m > 0, m, sh), sh), m)
        if np.array_equal(m, lab):
            return lab
        lab = m


def _chamfer(mask, maxd):
    d = np.where(mask, 0.0, 1e9)
    for _ in range(int(maxd)):
        nd = d
        for dy, dx, c in ((1, 0, 1.0), (-1, 0, 1.0), (0, 1, 1.0), (0, -1, 1.0),
                          (1, 1, 1.414), (1, -1, 1.414), (-1, 1, 1.414), (-1, -1, 1.414)):
            sh = _shift(d, dy, dx) if True else None
            sh = np.where(_shift(np.ones_like(mask), dy, dx), sh, 1e9)
            nd = np.minimum(nd, sh + c)
        if np.array_equal(nd, d):
            break
        d = nd
    return d


def _grow_lanes(comp, rng, cfgi):
    """Winding lanes from the block edge inwards: persistent random walks that stop at the far edge, at another lane
    (a junction) or after a seeded length (a dead end), with occasional branches; then more lanes until every spot of
    the block is within cover_m of one. Returns the lane raster, the centre paths (with widths), junctions and mouths."""
    H, W = comp.shape
    lanes = np.zeros_like(comp)
    paths, junctions, mouths = [], [], []
    inner = comp & _shift(comp, 1, 0) & _shift(comp, -1, 0) & _shift(comp, 0, 1) & _shift(comp, 0, -1)
    edge = comp & ~inner
    EJ, EI = np.nonzero(edge)
    if len(EJ) == 0:
        return lanes, paths, junctions, mouths
    cy, cx = np.nonzero(comp)
    cy, cx = cy.mean(), cx.mean()
    yy, xx = np.ogrid[:H, :W]

    def stamp(y, x, r):
        y0, y1, x0, x1 = max(0, int(y - r - 1)), min(H, int(y + r + 2)), max(0, int(x - r - 1)), min(W, int(x + r + 2))
        sub = (yy[y0:y1] - y) ** 2 + (xx[:, x0:x1] - x) ** 2 <= r * r
        lanes[y0:y1, x0:x1] |= sub & comp[y0:y1, x0:x1]

    def walk(y, x, hd, max_len, wid, allow_branch=True, depth=0):
        pth = [(int(y), int(x))]
        own = set()
        L = 0.0
        while L < max_len:
            hd += rng.normal(0, math.radians(cfgi["lane_wander_deg"]))
            ny, nx = y + 2 * math.sin(hd), x + 2 * math.cos(hd)
            iy, ix = int(ny), int(nx)
            if not (0 <= iy < H and 0 <= ix < W) or not comp[iy, ix]:
                break
            if lanes[iy, ix] and (iy, ix) not in own and L > 6:
                junctions.append((iy, ix))
                pth.append((iy, ix))
                break
            y, x = ny, nx
            L += 2
            pth.append((iy, ix))
            stamp(y, x, wid / 2)
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    own.add((iy + dy, ix + dx))
            if len(pth) > 4:
                for q in pth[-5:]:
                    for dy in range(-2, 3):
                        for dx in range(-2, 3):
                            own.add((q[0] + dy, q[1] + dx))
            if allow_branch and depth < 2 and rng.random() < cfgi["branch_chance"]:
                bh = hd + rng.choice([-1, 1]) * math.radians(rng.uniform(60, 100))
                bw = cfgi["passage_m"] if rng.random() < cfgi["passage_share"] else cfgi["lane_m"]
                walk(y, x, bh, rng.uniform(*cfgi["branch_len_m"]), bw, True, depth + 1)
        if len(pth) >= 4:
            paths.append((pth, wid))
        return pth

    perim = len(EJ)
    n_entries = max(1, int(perim / cfgi["entry_every_m"]))
    ang = np.arctan2(EJ - cy, EI - cx)
    order = np.argsort(ang)
    start = int(rng.integers(len(order)))
    for e in range(n_entries):
        q = order[(start + int(e * len(order) / n_entries)) % len(order)]
        y, x = float(EJ[q]), float(EI[q])
        mouths.append((int(y), int(x)))
        hd = math.atan2(cy - y, cx - x) + rng.normal(0, math.radians(20))
        walk(y, x, hd, rng.uniform(*cfgi["lane_len_m"]), cfgi["lane_m"])
    # cover: a new lane through the least-served spot until every spot is within cover_m of a lane or the block edge
    for _ in range(60):
        d = _chamfer(lanes | edge, cfgi["cover_m"] + 2)
        far = comp & (d > cfgi["cover_m"])
        if not far.any():
            break
        J, I = np.nonzero(far)
        k = int(np.argmax(d[far]))
        y, x = float(J[k]), float(I[k])
        hd = rng.uniform(-math.pi, math.pi)
        walk(y, x, hd, 600, cfgi["lane_m"], allow_branch=False)
        walk(y, x, hd + math.pi, 600, cfgi["lane_m"], allow_branch=False)
    return lanes, paths, junctions, mouths


def _smooth_path(ctrl, step=1.0):
    ctrl = np.asarray(ctrl, float)
    if len(ctrl) < 2:
        return ctrl
    pts = C.catmull_rom([list(p) for p in ctrl], step) if len(ctrl) > 2 else C.resample([list(p) for p in ctrl], step)
    return np.asarray(pts, float)


def _inside_runs(path, comp, min_len=8):
    H, W = comp.shape
    ok = np.array([0 <= int(y) < H and 0 <= int(x) < W and comp[int(y), int(x)] for x, y in path])
    runs, i = [], 0
    while i < len(ok):
        if ok[i]:
            j = i
            while j + 1 < len(ok) and ok[j + 1]:
                j += 1
            if j - i + 1 >= min_len:
                runs.append(path[i:j + 1])
            i = j + 1
        else:
            i += 1
    return runs


def _pol_lanes(comp, rng, cfgi):
    """A pol's lanes: one gently bending main lane through the block's long axis and side lanes off it every
    34-46 m, staggered so junctions are T's, some stopping short (dead ends), some narrow passages. Paths are (x, y)
    in the window, 1 m apart. Returns the lane raster, [(path, width, kind)], junctions and mouths (x, y)."""
    H, W = comp.shape
    lanes = np.zeros_like(comp)
    paths, junctions, mouths = [], [], []
    Y, X = np.nonzero(comp)
    if len(X) == 0:
        return lanes, paths, junctions, mouths
    P = np.stack([X + 0.5, Y + 0.5], 1)
    c = P.mean(0)
    ev, evec = np.linalg.eigh(np.cov((P - c).T))
    u = evec[:, 1]
    v = np.array([-u[1], u[0]])
    pu, pv = (P - c) @ u, (P - c) @ v
    a0, a1, b0, b1 = pu.min(), pu.max(), pv.min(), pv.max()
    yy, xx = np.ogrid[:H, :W]

    def stamp(path, wid):
        r = wid / 2
        for x, y in path[::1]:
            y0, y1, x0, x1 = max(0, int(y - r - 1)), min(H, int(y + r + 2)), max(0, int(x - r - 1)), min(W, int(x + r + 2))
            lanes[y0:y1, x0:x1] |= ((yy[y0:y1] - y) ** 2 + (xx[:, x0:x1] - x) ** 2 <= r * r) & comp[y0:y1, x0:x1]

    def bend_line(p0, direction, normal, length, jitter):
        n_ = max(2, int(length / 28) + 1)
        ctrl = [p0 + direction * (length * k / (n_ - 1)) + normal * (rng.uniform(-jitter, jitter) if 0 < k < n_ - 1 else 0)
                for k in range(n_)]
        return _smooth_path(ctrl)

    lane_m, pas = cfgi["lane_m"], cfgi["passage_m"]
    width_short = b1 - b0
    main = []
    if width_short > 2 * 18 + lane_m + 8:
        vm = (b0 + b1) / 2 + rng.uniform(-0.12, 0.12) * width_short
        p0 = c + u * (a0 - 10) + v * vm
        full = bend_line(p0, u, v, (a1 - a0) + 20, 5.0)
        for run in _inside_runs(full, comp, 12):
            main.append(run)
            paths.append((run, lane_m, "main lane"))
            stamp(run, lane_m)
            mouths.append(tuple(run[0]))
            mouths.append(tuple(run[-1]))
    # side lanes
    sp = cfgi["side_lane_spacing_m"]
    t = a0 + rng.uniform(sp[0] * 0.6, sp[1] * 0.9)
    while t < a1 - 10:
        for sgn in (1, -1):
            off = rng.uniform(-6, 6)                      # stagger: the two sides do not line up
            wid = pas if rng.random() < cfgi["passage_share"] else lane_m
            if main:
                # start on the main lane nearest this station
                tt = t + off
                best = None
                for run in main:
                    q = (run - c) @ u
                    k = int(np.argmin(np.abs(q - tt)))
                    if abs(q[k] - tt) < 3 and (best is None):
                        best = run[k]
                if best is None:
                    continue
                reach = (b1 if sgn > 0 else -b0) + 10
                dead = rng.random() < cfgi["dead_end_share"]
                length = reach * (rng.uniform(0.45, 0.8) if dead else 1.0)
                line = bend_line(best, v * sgn, u, length, 3.0)
                runs = _inside_runs(line, comp, 8)
                if not runs:
                    continue
                run = runs[0]
                paths.append((run, wid, "passage" if wid < lane_m else "side lane"))
                stamp(run, wid)
                junctions.append(tuple(run[0]))
                if not dead and len(runs) == 1:
                    mouths.append(tuple(run[-1]))
            elif sgn > 0:
                p0 = c + u * (t + off) + v * (b0 - 10)
                line = bend_line(p0, v, u, width_short + 20, 3.0)
                for run in _inside_runs(line, comp, 8):
                    dead = rng.random() < cfgi["dead_end_share"]
                    if dead:
                        run = run[: max(8, int(len(run) * rng.uniform(0.5, 0.8)))]
                    paths.append((run, wid, "passage" if wid < lane_m else "side lane"))
                    stamp(run, wid)
                    mouths.append(tuple(run[0]))
        t += rng.uniform(*sp)
    return lanes, paths, junctions, mouths
