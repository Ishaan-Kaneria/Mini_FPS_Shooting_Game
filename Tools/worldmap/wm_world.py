"""Build the world's derived layers from the authored ones: height, water, biome, country, graded roads.

Deterministic: a pure function of the layer files and the seed (WORLD_ARCHITECTURE.md "Incremental, parallel
generation"). Order: coastal rise -> relief -> pads -> sea -> rivers and lakes -> road and rail grading ->
slope cap (CLAUDE.md: 26 degrees, a vehicle is planned). The preview grid is 32 m; G2 builds the 8 m grid with
the same functions.
"""
import math
from collections import deque

import numpy as np

import wm_common as C

BIOMES = ["sea", "fresh_water", "beach", "desert", "dunes", "salt", "scrub", "steppe", "farmland", "pine_forest",
          "woodland", "wetland", "rock", "snow", "urban", "meadow", "salt_pans", "beach_resort"]
B = {n: i for i, n in enumerate(BIOMES)}


class World:
    def __init__(self):
        self.cfg = C.load("config.json")
        self.world = C.load("world.json")
        self.kesar = C.load("kesar.json")
        self.grid = C.Grid(self.cfg)
        t = self.cfg["terrain"]
        self.step = t["preview_sample_m"]
        self.n = self.grid.extent // self.step + 1
        self.xs = self.grid.origin + np.arange(self.n) * float(self.step)
        self.X, self.Z = np.meshgrid(self.xs, self.xs)  # [j, i] = (z_j, x_i)
        self.seed = self.cfg["seed"]
        self.notes = []

    # ------------------------------------------------------------ sampling helpers
    def sample(self, arr, x, z):
        fi = (np.asarray(x) - self.grid.origin) / self.step
        fj = (np.asarray(z) - self.grid.origin) / self.step
        i0 = np.clip(np.floor(fi).astype(int), 0, self.n - 2)
        j0 = np.clip(np.floor(fj).astype(int), 0, self.n - 2)
        tx = np.clip(fi - i0, 0, 1)
        tz = np.clip(fj - j0, 0, 1)
        a = arr[j0, i0]
        b = arr[j0, i0 + 1]
        c = arr[j0 + 1, i0]
        d = arr[j0 + 1, i0 + 1]
        return a * (1 - tx) * (1 - tz) + b * tx * (1 - tz) + c * (1 - tx) * tz + d * tx * tz

    def window(self, lo, hi, pad):
        i0 = max(0, int(math.floor((lo[0] - pad - self.grid.origin) / self.step)))
        i1 = min(self.n, int(math.ceil((hi[0] + pad - self.grid.origin) / self.step)) + 1)
        j0 = max(0, int(math.floor((lo[1] - pad - self.grid.origin) / self.step)))
        j1 = min(self.n, int(math.ceil((hi[1] + pad - self.grid.origin) / self.step)) + 1)
        return slice(j0, j1), slice(i0, i1)

    def polyline_field(self, pts, max_d):
        """Distance to a polyline (inf beyond max_d) and the arc length of the nearest point, windowed per segment."""
        pts = np.asarray(pts, dtype=np.float64)
        arc = C.arc_lengths(pts)
        dist = np.full((self.n, self.n), np.inf)
        s_at = np.zeros((self.n, self.n))
        for i in range(len(pts) - 1):
            a, b = pts[i], pts[i + 1]
            sj, si = self.window(np.minimum(a, b), np.maximum(a, b), max_d)
            X = self.X[sj, si]
            Z = self.Z[sj, si]
            ab = b - a
            L2 = max(float(ab @ ab), 1e-9)
            t = np.clip(((X - a[0]) * ab[0] + (Z - a[1]) * ab[1]) / L2, 0, 1)
            d = np.hypot(X - (a[0] + t * ab[0]), Z - (a[1] + t * ab[1]))
            sub = dist[sj, si]
            upd = d < sub
            sub[upd] = d[upd]
            s_sub = s_at[sj, si]
            s_sub[upd] = (arc[i] + t * math.sqrt(L2))[upd]
        return dist, s_at

    # ------------------------------------------------------------ vectors
    def smooth(self, points, step=32.0):
        return C.catmull_rom(points, step)

    def river_path(self, river):
        """Smoothed centreline with level and half-width per sample (levels interpolate between the authored points)."""
        ctrl = np.array([p["p"] for p in river["points"]], dtype=np.float64)
        lev = np.array([p["level"] for p in river["points"]], dtype=np.float64)
        hw = np.array([p["half_width"] for p in river["points"]], dtype=np.float64)
        pieces, u = [], []
        ext = np.vstack([2 * ctrl[0] - ctrl[1], ctrl, 2 * ctrl[-1] - ctrl[-2]])
        for i in range(1, len(ext) - 2):
            p0, p1, p2, p3 = ext[i - 1], ext[i], ext[i + 1], ext[i + 2]
            n = max(2, int(math.ceil(np.linalg.norm(p2 - p1) / 24.0)))
            t = np.linspace(0, 1, n, endpoint=False)[:, None]
            pts = 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t +
                         (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t)
            pieces.append(pts)
            u.append(i - 1 + t[:, 0])
        pieces.append(ctrl[-1][None, :])
        u.append(np.array([len(ctrl) - 1.0]))
        path = np.vstack(pieces)
        u = np.concatenate(u)
        idx = np.arange(len(ctrl))
        return path, np.interp(u, idx, lev), np.interp(u, idx, hw)

    def roads(self):
        """All roads (world + Kesar) as dicts with a smoothed path; the ring is generated from its circle."""
        out = []
        for r in self.world["roads"]:
            out.append(dict(r, scope="world"))
        ring = self.kesar["ring"]
        c = ring["centre"]
        R = ring["radius_m"]
        a = np.linspace(0, 2 * math.pi, 181)
        ring_pts = np.stack([c[0] + R * np.cos(a), c[1] + R * np.sin(a)], axis=1)
        out.append({"key": ring["key"], "name": ring["name"], "class": ring["class"], "path": ring_pts, "scope": "kesar", "closed": True})
        for r in self.kesar["roads"]:
            out.append(dict(r, scope="kesar"))
        for r in out:
            if "path" not in r:
                r["path"] = self.smooth(r["points"], 32.0)
        return out

    def rails(self):
        out = []
        for r in self.world["rails"]:
            out.append(dict(r, path=self.smooth(r["points"], 32.0)))
        return out

    def coastline(self):
        poly = self.world["sea"]["polygon"]
        # The coast is the polygon without its closing run along the map edge.
        return [p for p in poly if abs(p[0]) < 12544 and abs(p[1]) < 12544] or poly

    # ------------------------------------------------------------ terrain
    def build(self):
        t = self.cfg["terrain"]
        X, Z = self.X, self.Z
        W = self.world
        sea_poly = W["sea"]["polygon"]
        in_sea = C.points_in_polygon(X, Z, sea_poly)
        coast = self.coastline()
        d_coast, _ = self.polyline_field(C.resample(coast, 400.0), 40000)
        self.island_polys = [C.ellipse_polygon(i["centre"], i["radius"], i["rotation_deg"], 40) for i in W["islands"]]
        for ip in self.island_polys:
            in_isl = C.points_in_polygon(X, Z, ip)
            in_sea &= ~in_isl
        self.in_sea = in_sea
        land = ~in_sea

        # 1. coastal rise
        h = np.where(land, t["coastal_rise_m"] * (1 - np.exp(-d_coast / t["coastal_rise_scale_m"])), 0.0)

        # 2. relief
        # mountain detail: ridged crests that keep the ridge's height on its spine and break up its flanks
        rough = 1 - t["mountain_roughness"] + t["mountain_roughness"] * 1.6 * C.ridged(X, Z, 2600, self.seed + 11)
        for r in W["relief"]["ridges"]:
            h += self.ridge_field(r) * (rough if r.get("rough") else 1)
        for p in W["relief"]["plateaus"]:
            d = np.hypot(X - p["centre"][0], Z - p["centre"][1])
            h += p["rise_m"] * C.smoothstep(p["radius_m"] + p["edge_m"], p["radius_m"], d)
        for hl in W["relief"]["hills"]:
            if not hl.get("after_pads"):
                h += self.bump(hl)

        # 3. noise (less near the coast)
        nz = np.zeros_like(h)
        for k, o in enumerate(t["noise"]):
            nz += o["amplitude_m"] * C.value_noise(X, Z, o["wavelength_m"], self.seed + 20 + k)
        h += nz * C.smoothstep(0, 1500, d_coast) * land

        # 4. pads: settlements and special areas keep only part of their relief
        self.h_natural = h.copy()
        keep = t["pad_relief_kept"]
        self.pad_levels = {}
        for s in W["settlements"]:
            r = s["radius_m"]
            blend = max(400.0, 0.3 * r)
            d = np.hypot(X - s["centre"][0], Z - s["centre"][1])
            lvl = self.auto_level(s["pad_m"], d < r)
            plane = self.pad_plane(lvl, s["centre"], d < r, s.get("max_tilt", t["pad_max_tilt"]))
            self.pad_levels[s["key"]] = lvl
            w = C.smoothstep(r + blend, r * 0.85, d)
            h = h * (1 - w) + (plane + keep * (h - plane)) * w
        for p in W["pads"]:
            if "from" in p:
                d, _ = self.polyline_field([p["from"], p["to"]], p["width_m"] / 2 + 500)
                w = C.smoothstep(p["width_m"] / 2 + 400, p["width_m"] / 2, d)
                flat = 0.0
            else:
                d = np.hypot(X - p["centre"][0], Z - p["centre"][1])
                w = C.smoothstep(p["radius_m"] + 350, p["radius_m"], d)
                flat = keep
            w = np.where(np.isfinite(w), w, 0)
            lvl = self.auto_level(p["level_m"], w > 0.99)
            self.pad_levels[p["key"]] = lvl
            h = h * (1 - w) + (lvl + flat * (h - lvl)) * w
        for hl in W["relief"]["hills"]:
            if hl.get("after_pads"):
                h += self.bump(hl)

        # 5. sea floor, coastal plain, islands, reefs
        h = np.where(in_sea, -np.minimum(t["sea_max_depth_m"], 1.0 + d_coast * t["sea_floor_grade"]), h)
        # coastal plain: within the shore belt ground rises from the shore no faster than this mean grade; the limit
        # fades out across the belt's last third so inland ranges keep their own relief
        belt = t["coastal_plain_belt_m"]
        lim = 1.0 + d_coast * t["coastal_plain_grade"]
        fade = C.smoothstep(belt * 0.66, belt, d_coast)
        h = np.where(land, np.minimum(h, lim) * (1 - fade) + h * fade, h)
        for isl, ip in zip(W["islands"], self.island_polys):
            in_isl = C.points_in_polygon(X, Z, ip)
            dd = C.dist_to_polygon_edges_grid(X, Z, ip)
            rr = max(isl["radius"])
            h = np.where(in_isl, np.maximum(h, 1.0 + isl["height_m"] * C.smoothstep(0, rr * 0.6, dd)), h)
        for rf in W["reefs"]:
            rp = C.ellipse_polygon(rf["centre"], rf["radius"], rf["rotation_deg"], 32)
            in_rf = C.points_in_polygon(X, Z, rp)
            h = np.where(in_rf, np.maximum(h, -rf["depth_m"]), h)

        # 6. rivers and lakes
        water = np.full_like(h, np.nan)
        water = np.where(in_sea, W["sea"]["level_m"], water)
        self.river_paths = {}
        g = t["river_bank_grade"]
        fb = t["river_bank_freeboard_m"]
        for rv in W["rivers"]:
            path, lev, hw = self.river_path(rv)
            self.river_paths[rv["key"]] = (path, lev, hw)
            arc = C.arc_lengths(path)
            coarse = np.vstack([path[::3], path[-1:]])
            d, s = self.polyline_field(coarse, 3000)
            # the coarse line is a little shorter; map back by fraction of its length
            frac = s / max(C.polyline_length(coarse), 1)
            L = np.interp(frac * arc[-1], arc, lev)
            HW = np.interp(frac * arc[-1], arc, hw)
            fin = np.isfinite(d)
            depth = 2.0 + 0.05 * HW
            bed = L - depth * (1 - np.clip(d / np.maximum(HW, 1), 0, 1) ** 2)
            inside = fin & (d <= HW)
            h = np.where(inside, np.minimum(h, bed), h)
            # concave valley sides: gentle near the water, steeper further out, with some irregularity
            dd = np.maximum(0, d - HW)
            bank = L + fb + dd * g * (0.45 + 0.55 * C.smoothstep(0, 1200, dd)) + 12 * C.value_noise(X, Z, 700, self.seed + 31) * C.smoothstep(0, 400, dd)
            # a fifth of the ground's own relief shows through the carved wall (texture, still under the cap)
            h = np.where(fin & (d > HW) & ~in_sea, np.minimum(h, bank + 0.2 * np.maximum(h - bank, 0)), h)
            levee = L + fb - np.maximum(0, d - HW - 30) * t["levee_grade"]
            h = np.where(fin & (d > HW) & ~in_sea, np.maximum(h, levee), h)
            water = np.where(inside & np.isnan(water), L, water)
        for lk in W["lakes"]:
            poly = lk["polygon"]
            inl = C.points_in_polygon(X, Z, poly)
            de = C.dist_to_polygon_edges_grid(X, Z, poly)
            h = np.where(inl, np.minimum(h, lk["level_m"] - lk["depth_m"] * C.smoothstep(0, 250, de)), h)
            # shores rise gently from the water instead of a cut wall
            shore = lk["level_m"] + 2 + de * g * (0.45 + 0.55 * C.smoothstep(0, 1200, de))
            h = np.where(~inl & (de < 2500), np.minimum(h, shore + 0.2 * np.maximum(h - shore, 0)), h)
            water = np.where(inl, lk["level_m"], water)
        self.water = water

        # 7. road and rail grading (cut and fill), then the slope cap
        h = self.capped(h)
        self.h_before_grading = h.copy()
        self.road_list = self.roads()
        self.rail_list = self.rails()
        h = self.grade(h, self.road_list + [dict(r, **{"class": "rail"}) for r in self.rail_list])
        self.h_after_grading = h.copy()
        h = self.capped(h, final=True, pinned=self.road_bed)
        self.walls = self.over_cap_cells(h)
        self.h = h.astype(np.float32)
        self.biome = self.biomes()
        self.country = self.countries()
        return self

    def ridge_field(self, r):
        """Max over spine segments of a gaussian whose crest height runs linearly along each segment: continuous,
        so no seams where the nearest segment changes."""
        ctrl = np.asarray(r["points"], dtype=float)
        hs = np.asarray(r["heights_m"], dtype=float)
        w = r["width_m"]
        out = np.zeros((self.n, self.n))
        for i in range(len(ctrl) - 1):
            a, b = ctrl[i], ctrl[i + 1]
            sj, si = self.window(np.minimum(a, b), np.maximum(a, b), 3.2 * w)
            X = self.X[sj, si]
            Z = self.Z[sj, si]
            ab = b - a
            L2 = max(float(ab @ ab), 1e-9)
            t = np.clip(((X - a[0]) * ab[0] + (Z - a[1]) * ab[1]) / L2, 0, 1)
            d = np.hypot(X - (a[0] + t * ab[0]), Z - (a[1] + t * ab[1]))
            v = (hs[i] + (hs[i + 1] - hs[i]) * t) * np.exp(-(d / w) ** 2)
            sub = out[sj, si]
            np.maximum(sub, v, out=sub)
        return out

    def auto_level(self, value, mask):
        """A pad's level: authored metres, or "auto" = the natural ground's mean over the pad."""
        if value == "auto":
            return round(float(self.h_natural[mask].mean()), 1)
        return float(value)

    def pad_plane(self, level, centre, mask, max_tilt):
        """A settlement follows its hillside: a plane through `level` at the centre with the ground's own tilt,
        limited to max_tilt, so a town on a slope is terraced gently instead of dug into a flat crater."""
        x = self.X[mask] - centre[0]
        z = self.Z[mask] - centre[1]
        y = self.h_natural[mask] - level
        A = np.stack([x, z], axis=1)
        (bx, bz), *_ = np.linalg.lstsq(A, y, rcond=None)
        tilt = math.hypot(bx, bz)
        if tilt > max_tilt:
            bx, bz = bx * max_tilt / tilt, bz * max_tilt / tilt
        return level + bx * (self.X - centre[0]) + bz * (self.Z - centre[1])

    def bump(self, hl):
        d = np.hypot(self.X - hl["centre"][0], self.Z - hl["centre"][1])
        R = hl["radius_m"]
        return np.where(d < R, hl["height_m"] * 0.5 * (1 + np.cos(np.pi * np.clip(d / R, 0, 1))), 0.0)

    def road_profile(self, h, road, cls, locked=None):
        """Grade-limited profile along a road; spans over water become bridges (linear between abutments). Where the
        road meets the bed of an earlier, higher-class road (locked) at its ends, or crosses it within 3 m of its
        level, the profile is held at that bed's level: a junction at grade."""
        g = self.cfg["grades"].get(cls, 0.08)
        path = C.resample(road["path"], 32.0)
        ds = np.linalg.norm(np.diff(path, axis=0), axis=1)
        terr = self.sample(h, path[:, 0], path[:, 1])
        wl = self.sample(np.nan_to_num(self.water, nan=-9999), path[:, 0], path[:, 1])
        wet = (wl > -9000) | (self.sample(self.near_water.astype(float), path[:, 0], path[:, 1]) > 0.01)
        wl = np.where(wl > -9000, wl, self.sample(np.nan_to_num(self.near_level, nan=-9999), path[:, 0], path[:, 1]))
        # widen wet runs by one sample: abutments sit on the banks
        wet = wet | np.roll(wet, 1) | np.roll(wet, -1)
        wet[0] = wet[0] and wl[0] > -9000
        wet[-1] = wet[-1] and wl[-1] > -9000
        if road.get("elevated"):
            terr = terr + 8.0
            wet = np.zeros(len(path), bool)
        k = 7
        ker = np.ones(k) / k
        sm = np.convolve(np.pad(terr, k // 2, mode="edge"), ker, mode="valid")
        fixed = np.zeros(len(path), bool)
        on_bed = np.zeros(len(path), bool)
        if locked is not None and not road.get("elevated"):
            ii = np.clip(np.rint((path[:, 0] - self.grid.origin) / self.step).astype(int), 0, self.n - 1)
            jj = np.clip(np.rint((path[:, 1] - self.grid.origin) / self.step).astype(int), 0, self.n - 1)
            on_bed = locked[jj, ii] & ~wet
            arc = np.concatenate([[0], np.cumsum(ds)])
            # one held sample per junction: the bed sample nearest each end (within 96 m), and the middle of each
            # mid-road crossing within 3 m of the bed's level (never for rail: it cannot climb to meet it)
            idx = np.nonzero(on_bed)[0]
            st_i = [i for i in idx if arc[i] <= 96]
            en_i = [i for i in idx if arc[i] >= arc[-1] - 96]
            if st_i:
                fixed[st_i[0]] = True
            if en_i:
                fixed[en_i[-1]] = True
            if cls != "rail":
                i = 0
                while i < len(on_bed):
                    if on_bed[i]:
                        j = i
                        while j + 1 < len(on_bed) and on_bed[j + 1]:
                            j += 1
                        m_ = (i + j) // 2
                        if 96 < arc[m_] < arc[-1] - 96 and abs(sm[m_] - terr[m_]) < 3.0:
                            fixed[m_] = True
                        i = j + 1
                    else:
                        i += 1
        for _attempt in range(6):
            p = np.where(fixed, terr, sm)
            for _ in range(4):
                for i in range(1, len(p)):
                    if not wet[i] and not fixed[i]:
                        p[i] = np.clip(p[i], p[i - 1] - g * ds[i - 1], p[i - 1] + g * ds[i - 1])
                for i in range(len(p) - 2, -1, -1):
                    if not wet[i] and not fixed[i]:
                        p[i] = np.clip(p[i], p[i + 1] - g * ds[i], p[i + 1] + g * ds[i])
            steep = np.abs(np.diff(p)) > g * ds + 1e-6
            bad = [i for i in np.nonzero(fixed)[0] if (i > 0 and steep[i - 1]) or (i < len(steep) and steep[i])]
            if not bad:
                break
            fixed[bad] = False  # a hold the grade cannot honour: the road passes on a structure instead
        self._on_bed = on_bed
        # bridge spans: deck between abutments, at least 6 m over the water
        i = 0
        while i < len(p):
            if wet[i]:
                j = i
                while j + 1 < len(p) and wet[j + 1]:
                    j += 1
                a = p[i - 1] if i > 0 else p[j + 1] if j + 1 < len(p) else terr[i]
                b = p[j + 1] if j + 1 < len(p) else a
                deck = np.linspace(a, b, j - i + 3)[1:-1]
                p[i:j + 1] = np.maximum(deck, wl[i:j + 1] + 6.0)
                i = j + 1
            else:
                i += 1
        return path, p, wet, terr

    PRIORITY = ["expressway", "highway", "arterial", "rail", "regional", "collector", "mountain", "restricted", "street", "lane"]

    def grade(self, h, roads):
        """Cut and fill each road into the ground along its grade-limited profile, one road at a time by class
        (expressways first). A later road reads the ground earlier ones left, so it meets them at their level, and
        never re-cuts a graded road bed. Ground within one cell (32 m) of water is never graded: crossings there are
        bridges with approach spans. A road whose profile would sit below water within ~160 m of it is a viaduct."""
        wet = ~np.isnan(self.water)
        near = wet.copy()
        lvl = np.where(wet, self.water, np.nan)
        rings = []
        for k in range(5):
            nb_ = near.copy()
            nl = lvl.copy()
            for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                sh = shift(near, dy, dx)
                shl = shift(lvl, dy, dx, fill=np.nan)
                nl = np.where(np.isnan(nl) & sh, shl, nl)
                nb_ |= sh
            near, lvl = nb_, nl
            rings.append((near.copy(), lvl.copy()))
        self.near_water = rings[0][0] & ~self.in_sea
        self.near_level = rings[0][1]
        self.water_band = rings[-1][0] & ~self.in_sea
        self.band_level = rings[-1][1]
        widths = self.cfg["road_widths_m"]
        dry = ~self.near_water & np.isnan(self.water)
        locked = np.zeros_like(h, dtype=bool)
        self.profiles = {}
        fill_lim = self.cfg["grades"]["max_fill_m"]
        cut_lim = self.cfg["grades"]["max_cut_m"]
        order = sorted(roads, key=lambda r: self.PRIORITY.index(r["class"]) if r["class"] in self.PRIORITY else 99)
        for r in order:
            cls = r["class"]
            path, p, wet_s, terr = self.road_profile(h, r, cls, locked)
            band_lvl = self.sample(np.nan_to_num(self.band_level, nan=-9999), path[:, 0], path[:, 1])
            below_water = (band_lvl > -9000) & (p < band_lvl + 2.0) & ~wet_s
            structure = np.where(wet_s, "bridge", np.where((p - terr > fill_lim) | below_water, "viaduct",
                                                           np.where(terr - p > cut_lim, "tunnel", ""))).astype("<U16")
            # across an earlier road's bed at a different level: grade separation (never a shared, re-cut bed)
            sep = self._on_bed & (structure == "") & (np.abs(p - terr) > 1.5)
            i = 0
            while i < len(sep):
                if not sep[i]:
                    i += 1
                    continue
                j = i
                while j + 1 < len(sep) and sep[j + 1]:
                    j += 1
                over = float(np.mean(p[i:j + 1] - terr[i:j + 1])) > 0
                long_run = (j - i + 1) * 32.0 > 160
                structure[i:j + 1] = ("viaduct" if long_run else "flyover") if over else ("walled cutting" if long_run else "underpass")
                i = j + 1
            if r.get("elevated"):
                structure[:] = "viaduct"
            self.profiles[r["key"]] = {"path": path, "profile": p, "wet": wet_s, "terrain": terr, "class": cls, "structure": structure}
            if r.get("elevated"):
                continue
            half = widths.get(cls, 12) / 2 + 3
            weight = np.zeros_like(h)
            target = np.zeros_like(h)
            for (x, z), pv, st, tv in zip(path, p, structure, terr):
                if st:
                    continue
                # blend width from the largest height difference across the corridor, not just at the centreline
                sj0, si0 = self.window((x, z), (x, z), half + 32)
                span = float(np.max(np.abs(h[sj0, si0] - pv)))
                blend = float(np.clip(span * 5.5, 24, 260))
                sj, si = self.window((x, z), (x, z), half + blend)
                d = np.hypot(self.X[sj, si] - x, self.Z[sj, si] - z)
                w = C.smoothstep(half + blend, half, d)
                wsub = weight[sj, si]
                tsub = target[sj, si]
                upd = (w > wsub) & dry[sj, si] & ~locked[sj, si]
                wsub[upd] = w[upd]
                tsub[upd] = pv
            graded = h * (1 - weight) + target * weight
            # grading never pushes ground near water below the water
            floor = self.band_level + 2.0
            keep = self.water_band & ~np.isnan(floor) & (graded < floor) & (h >= floor)
            h = np.where(keep, h, graded)
            locked |= weight > 0.5
        self.road_bed = locked
        return h

    def _stencil(self):
        cap = math.tan(math.radians(self.cfg["terrain"]["max_slope_deg"]))
        lim = cap / math.sqrt(2) * self.step * 0.999
        offs = [(dy, dx) for dy in range(-3, 4) for dx in range(-3, 4)
                if (dy or dx) and math.gcd(abs(dy), abs(dx)) == 1]
        return lim, offs

    def fill_from(self, h, pinned):
        """Embankments: raise dry ground that lies more than (limit x distance) below a pinned road bed up to that
        envelope, which falls away from the bed at exactly the cap's limit (a max of slope-limited cones, so it keeps
        the 26 degree guarantee). Water and other beds never move."""
        lim, offs = self._stencil()
        E = np.where(pinned, h, -np.inf)
        while True:
            m = E.copy()
            for dy, dx in offs:
                m = np.maximum(m, shift(E, dy, dx, fill=-np.inf) - lim * math.hypot(dy, dx))
            if float(np.max(np.where(np.isfinite(m), m - np.where(np.isfinite(E), E, -1e9), 0))) < 1e-4:
                break
            E = m
        dry = np.isnan(self.water) & ~pinned
        return np.where(dry, np.maximum(h, E), h)

    def slope_cap(self, h, pinned=None):
        """Lower-only slope envelope: every cell is at most (limit x true distance) above every cell within 3 cells,
        over a stencil of 7 x 7 directions, so the cones are near-round (no 4-way diamond sawtooth on trimmed walls).
        The limit is tan(cap)/sqrt(2) per metre; the axis steps are in the stencil, so no 32 m cell edge exceeds it
        and the bilinear surface never exceeds the cap in any direction (corner gradient <= sqrt(2) x edge grade)."""
        lim, offs = self._stencil()
        it = 0
        while True:
            it += 1
            m = h.copy()
            for dy, dx in offs:
                m = np.minimum(m, shift(h, dy, dx, fill=np.inf) + lim * math.hypot(dy, dx))
            if pinned is not None:
                m = np.where(pinned, h, m)  # road beds keep their graded height; the ground around them is cut
            change = float(np.max(h - m))
            h = m
            if change < 1e-4 or it > 2000:
                break
        self.notes.append(f"slope cap converged in {it} passes")
        return h

    def capped(self, h, final=False, pinned=None):
        """The cap, then (twice) a blur where it cut and the cap again. A blur of a slope-limited field is itself
        slope-limited (a convex mix of shifted copies), so it only removes the envelope's parity comb; the second
        cap trims the small residue at the blend's edge and keeps the guarantee exact. Water never moves."""
        pre = h.copy()
        c = self.slope_cap(h, pinned)
        if final:
            self.record_cap(pre, c)
        for _ in range(2):
            c = self.blur_where_cut(pre, c, pinned)
        if pinned is not None:
            c = self.slope_cap(self.fill_from(c, pinned), pinned)
        return c

    def blur_where_cut(self, pre, c, pinned=None):
        m = ((pre - c) > 0.1).astype(float)
        for _ in range(3):
            m = np.maximum(m, (shift(m, 1, 0) + shift(m, -1, 0) + shift(m, 0, 1) + shift(m, 0, -1)) / 4 * 1.6)
        m = np.clip(m, 0, 1)
        b = c.copy()
        for _ in range(3):
            b = (b * 4 + shift(b, 1, 0, np.nan) + shift(b, -1, 0, np.nan) + shift(b, 0, 1, np.nan) + shift(b, 0, -1, np.nan))
            b = np.where(np.isnan(b), c, b / 8)
        dry = np.isnan(self.water)
        if hasattr(self, "near_water"):
            dry &= ~self.near_water
        if pinned is not None:
            dry &= ~pinned
        out = np.where(dry, c + m * (b - c), c)
        return self.slope_cap(out, pinned)

    def over_cap_cells(self, h):
        """Cells with an edge steeper than the cap's edge limit. With beds pinned these can only be retaining walls
        (two road beds too close for their difference in height); the validator reports them as structures."""
        lim, _ = self._stencil()
        over = np.zeros(h.shape, bool)
        dx = np.abs(np.diff(h, axis=1)) > lim / 0.999 + 1e-3
        dz = np.abs(np.diff(h, axis=0)) > lim / 0.999 + 1e-3
        over[:, 1:] |= dx
        over[:, :-1] |= dx
        over[1:, :] |= dz
        over[:-1, :] |= dz
        return over

    def record_cap(self, pre, c):
        cut = pre - c
        self.cap_stats = {"cells_lowered_over_1m_pct": round(float((cut > 1).mean() * 100), 2),
                          "max_lowered_m": round(float(cut.max()), 1),
                          "mean_lowered_where_cut_m": round(float(cut[cut > 1].mean()) if (cut > 1).any() else 0.0, 1)}

    # ------------------------------------------------------------ biome and country
    def biomes(self):
        t = self.cfg["terrain"]
        X, Z, h = self.X, self.Z, self.h
        b = np.full(h.shape, B["desert"], dtype=np.uint8)
        # irregular edges between broad covers (never ruler-straight lines)
        wob = 900 * C.value_noise(X, Z, 2600, self.seed + 41) + 300 * C.value_noise(X, Z, 700, self.seed + 42)
        north = C.smoothstep(3500, 7000, Z + wob)
        b = np.where(north > 0.5, B["steppe"], b)
        b = np.where((Z + wob < -3000) & (X - wob > 1500), B["scrub"], b)
        gy, gx = np.gradient(h, self.step)
        slope = np.hypot(gx, gy)
        b = np.where((slope > 0.22) & (h > 250), B["rock"], b)
        for zn in self.world["biome_zones"]:
            poly = zn.get("polygon") or C.ellipse_polygon(zn["ellipse"]["centre"], zn["ellipse"]["radius"], zn["ellipse"]["rotation_deg"])
            m = C.points_in_polygon(X, Z, poly)
            b = np.where(m, B.get(zn["biome"], B["desert"]), b)
        snow_at = t["snow_line_m"] + 110 * C.value_noise(X, Z, 900, self.seed + 43) + 40 * C.value_noise(X, Z, 250, self.seed + 44)
        b = np.where(h > snow_at, B["snow"], b)
        b = np.where((h > t["treeline_m"] - 400) & (h <= t["snow_line_m"]) & (b == B["steppe"]), B["rock"], b)
        # riparian strip along rivers (not in dunes or salt)
        for key, (path, lev, hw) in self.river_paths.items():
            d, _ = self.polyline_field(np.vstack([path[::3], path[-1:]]), 400)
            rip = (d < 260) & ~np.isin(b, [B["dunes"], B["salt"], B["snow"], B["rock"]])
            b = np.where(rip, B["woodland"], b)
        for s in self.world["settlements"]:
            d = np.hypot(X - s["centre"][0], Z - s["centre"][1])
            b = np.where(d < s["radius_m"] * (0.95 if s["rank"] != "village" else 0.8), B["urban"], b)
        dc = np.isnan(self.water) & (h < 3.0) & (h > -0.5)
        b = np.where(dc & ~np.isin(b, [B["urban"], B["wetland"]]), B["beach"], b)
        b = np.where(~np.isnan(self.water), B["fresh_water"], b)
        b = np.where(self.in_sea & (h < 0), B["sea"], b)
        return b

    def countries(self):
        """Flood fill from each country's seed inside its borders (the borders and the map edge close each one)."""
        barrier = np.zeros((self.n, self.n), bool)
        for bd in self.world["borders"]:
            pts = bd["points"] + bd.get("maritime", [])[1:]
            d, _ = self.polyline_field(C.resample(pts, 16.0), self.step)
            barrier |= d <= self.step * 0.75
        names = [c["key"] for c in self.world["countries"]]
        lab = np.zeros((self.n, self.n), np.uint8)
        seeds = self.world["country_seeds"]
        for k, key in enumerate(names, start=1):
            sx, sz = seeds[key]
            i = int(round((sx - self.grid.origin) / self.step))
            j = int(round((sz - self.grid.origin) / self.step))
            if lab[j, i]:
                continue
            q = deque([(j, i)])
            lab[j, i] = k
            while q:
                y, x = q.popleft()
                for yy, xx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
                    if 0 <= yy < self.n and 0 <= xx < self.n and not lab[yy, xx] and not barrier[yy, xx]:
                        lab[yy, xx] = k
                        q.append((yy, xx))
        # border cells take a neighbour's label
        for _ in range(3):
            z = lab == 0
            if not z.any():
                break
            for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                sh = shift(lab, dy, dx)
                lab = np.where(z & (sh > 0), sh, lab)
                z = lab == 0
        self.country_names = names
        return lab

    def country_at(self, x, z):
        i = int(round((x - self.grid.origin) / self.step))
        j = int(round((z - self.grid.origin) / self.step))
        k = int(self.country[np.clip(j, 0, self.n - 1), np.clip(i, 0, self.n - 1)])
        return self.country_names[k - 1] if k else None


def shift(a, dy, dx, fill=0):
    """Shift an array by whole cells without wrapping round the edges."""
    out = np.full_like(a, fill)
    H, W = a.shape
    ys = slice(max(dy, 0), H + min(dy, 0))
    yd = slice(max(-dy, 0), H + min(-dy, 0))
    xs = slice(max(dx, 0), W + min(dx, 0))
    xd = slice(max(-dx, 0), W + min(-dx, 0))
    out[ys, xs] = a[yd, xd]
    return out
