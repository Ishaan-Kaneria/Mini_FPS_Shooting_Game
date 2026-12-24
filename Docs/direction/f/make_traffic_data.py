#!/usr/bin/env python3
"""Lane F: writes Kesar's traffic lane extract and its parking bays from the approved street data. Never edit the outputs.

    python3 Docs/direction/f/make_traffic_data.py [--graph road_graph.json] [--dump g3a-dump.json]

Inputs (read only):
  - Build/WorldGen/g3a/road_graph.json  G3a's lane and junction graph (git-ignored output of FPSKitWorldGenStreets)
  - Build/WorldGen/g3a/g3a-dump.json    G3a's surface pieces (zebra stripes, carriageways), for the zebra extents and the home bay
  - Assets/Resources/KesarRoads.json    street keys and WORLD-010 classes
  - WorldPlan/export/m4_map.json        frozen M4 slots (parking lots, entrances) and districts
  - Assets/Resources/RuleParameters.json ITEM-005 home_parking
  - Assets/Resources/KesarParking.json  only its "rules" block is kept (the clearance thresholds are settings, edited by hand)
Outputs (tracked, so nothing in the game depends on git-ignored files):
  - Assets/Resources/KesarTrafficLanes.json
  - Assets/Resources/KesarParking.json (bays regenerated, rules kept)

Standard library only. Deterministic: the same inputs give the same bytes. The C# check (FPSKitKesarTraffic.Verify)
re-checks every bay against the rules from the written data, so a bad edit here cannot slip through.
"""
import argparse
import hashlib
import json
import math
import os
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
MAIN = ROOT.parents[2] if ROOT.parent.name == "worktrees" else ROOT
AREA = (-4608.0, 768.0, 768.0)  # Kesar's nine tiles: x0, z0, size (FPSKitKesar)
CAR = 1  # RoadGraph.Access.Car

DEFAULT_RULES = {
    "_about": "Parking clearance thresholds (lane F, provisional, configurable). A bay is refused when any is broken. Checked again by FPSKitKesarTraffic.Verify from this file.",
    "bay_length_m": 5.2, "bay_width_m": 2.6, "car_half_width_m": 0.95, "car_half_length_m": 2.35,
    "kerb_gap_m": 0.15, "kerb_pitch_m": 6.0,
    "zebra_clear_m": 6.0, "lane_mouth_clear_m": 4.0, "junction_clear_m": 45.0, "door_clear_m": 1.5, "door_side_reach_m": 6.0,
    "gate_clear_m": 6.0, "home_keep_out_m": 15.0, "lane_corridor_extra_m": 0.4, "lot_margin_m": 1.0, "lot_aisle_m": 6.0,
    "lot_entrance_clear_m": 3.5, "drive_out_reach_m": 10.0, "owned_clear_m": 6.0, "park_lift_m": 0.4,
}


def first(*paths):
    for p in paths:
        if p and Path(p).exists():
            return Path(p)
    return None


def r2(v):
    return round(float(v), 2)


def inside(x, z, pad=0.0):
    x0, z0, s = AREA
    return x0 - pad <= x <= x0 + s + pad and z0 - pad <= z <= z0 + s + pad


def polyline_len(pts):
    return sum(math.hypot(pts[i + 1][0] - pts[i][0], pts[i + 1][1] - pts[i][1]) for i in range(len(pts) - 1))


def project(pts, x, z):
    """Distance along, signed lateral (+ right of travel), of a point to a polyline."""
    best = (1e18, 0.0, 0.0)
    run = 0.0
    for i in range(len(pts) - 1):
        ax, az = pts[i]; bx, bz = pts[i + 1]
        dx, dz = bx - ax, bz - az; L = math.hypot(dx, dz)
        if L < 1e-6:
            continue
        ux, uz = dx / L, dz / L
        t = max(0.0, min(L, (x - ax) * ux + (z - az) * uz))
        px, pz = ax + ux * t, az + uz * t
        d = math.hypot(x - px, z - pz)
        if d < best[0]:
            lat = (x - ax) * uz - (z - az) * ux  # right of travel positive
            best = (d, run + t, lat)
        run += L
    return best[1], best[2], best[0]


def point_at(pts, s):
    run = 0.0
    for i in range(len(pts) - 1):
        ax, az = pts[i]; bx, bz = pts[i + 1]
        L = math.hypot(bx - ax, bz - az)
        if run + L >= s or i == len(pts) - 2:
            t = 0.0 if L < 1e-6 else max(0.0, min(1.0, (s - run) / L))
            return ax + (bx - ax) * t, az + (bz - az) * t, (bx - ax) / max(L, 1e-6), (bz - az) / max(L, 1e-6)
        run += L
    return pts[-1][0], pts[-1][1], 1.0, 0.0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--graph", default=None)
    ap.add_argument("--dump", default=None)
    a = ap.parse_args()
    graph_p = first(a.graph, ROOT / "Build/WorldGen/g3a/road_graph.json", MAIN / "Build/WorldGen/g3a/road_graph.json")
    dump_p = first(a.dump, ROOT / "Build/WorldGen/g3a/g3a-dump.json", MAIN / "Build/WorldGen/g3a/g3a-dump.json")
    if not graph_p or not dump_p:
        sys.exit("make_traffic_data: G3a's road_graph.json / g3a-dump.json not found (run the G3a build first, or pass --graph/--dump)")
    g = json.loads(graph_p.read_text())
    dump = json.loads(dump_p.read_text())
    roads = json.loads((ROOT / "Assets/Resources/KesarRoads.json").read_text())["roads"]
    m4 = json.loads((ROOT / "WorldPlan/export/m4_map.json").read_text())
    params = json.loads((ROOT / "Assets/Resources/RuleParameters.json").read_text())
    park_out = ROOT / "Assets/Resources/KesarParking.json"
    rules = dict(DEFAULT_RULES)
    if park_out.exists():
        rules.update(json.loads(park_out.read_text()).get("rules", {}))
    cls_of = {r["key"]: r["road"] for r in roads}

    # ---------------------------------------------------------------- the lane extract
    seg = {s["id"]: s for s in g["segments"]}
    zebra_half = {}
    for q in dump["pieces"]:
        if q.get("sub") == "zebra":
            xs = q["poly"][0::2]; zs = q["poly"][1::2]
            cid = q["id"]
            b = zebra_half.setdefault(cid, [1e9, -1e9, 1e9, -1e9])
            b[0] = min(b[0], min(xs)); b[1] = max(b[1], max(xs)); b[2] = min(b[2], min(zs)); b[3] = max(b[3], max(zs))
    out_segments = []
    for s in g["segments"]:
        c = [(s["pts"][i], s["pts"][i + 2]) for i in range(0, len(s["pts"]), 3)]
        out_segments.append({"id": s["id"], "road": s["roadKey"], "cls": cls_of.get(s["roadKey"], ""), "from": s["fromNode"], "to": s["toNode"],
                             "width": s["width"], "carriageway": s["carriageway"], "footway": s["footway"], "shoulder": s["shoulder"],
                             "access": s["access"], "shared": s["sharedSurface"], "pts": [r2(v) for p in c for v in p]})
    out_lanes = []
    for l in g["lanes"]:
        s = seg[l["segment"]]
        pts = l["pts"]
        out_lanes.append({"id": l["id"], "segment": l["segment"], "road": s["roadKey"], "dir": l["dir"], "index": l["index"], "width": l["width"],
                          "access": l["access"], "from": l["fromNode"], "to": l["toNode"],
                          "pts": [r2(pts[i + k]) for i in range(0, len(pts), 3) for k in (0, 1, 2)]})
    out_conn = []
    for c in g["connectors"]:
        pts = c["pts"]
        out_conn.append({"id": c["id"], "node": c["node"], "from": c["fromLane"], "to": c["toLane"], "turn": c["turn"], "permitted": c["permitted"],
                         "radius": c["radiusM"], "encroaches": c["encroaches"], "pts": [r2(pts[i + k]) for i in range(0, len(pts), 3) for k in (0, 1, 2)]})
    out_cross = []
    for c in g["crossings"]:
        hb = zebra_half.get(c["id"])
        s = seg.get(c["segment"]) or next((t for t in g["segments"] if t["roadId"] == c["segment"]), None)
        half = 0.0
        if hb and s:
            # half the zebra's depth along its street
            dx = s["pts"][-3] - s["pts"][0]; dz = s["pts"][-1] - s["pts"][2]
            half = (hb[1] - hb[0]) / 2 if abs(dx) >= abs(dz) else (hb[3] - hb[2]) / 2
        out_cross.append({"id": c["id"], "segment": c["segment"], "x": r2(c["x"]), "z": r2(c["z"]), "kind": c["kind"], "length": c["lengthM"],
                          "half_depth": r2(half if half > 0 else (2.0 if "zebra" in c["kind"] else 1.5)), "signal": c["signal"]})
    out_nodes = [{"id": n["id"], "kind": n["kind"], "x": r2(n["x"]), "y": r2(n["y"]), "z": r2(n["z"]), "segments": n["segments"]} for n in g["nodes"]]
    # doors: walking-graph entrances near a street that has cars (a parked car must not stand across them)
    doors = []
    car_segs = [s for s in g["segments"] if s["access"] & CAR]
    seg_pts = {s["id"]: [(s["pts"][i], s["pts"][i + 2]) for i in range(0, len(s["pts"]), 3)] for s in g["segments"]}
    for p in g["pedNodes"]:
        if p["kind"] not in ("entrance", "gate"):
            continue
        for s in car_segs:
            _, lat, d = project(seg_pts[s["id"]], p["x"], p["z"])
            if d <= s["width"] / 2 + rules["door_side_reach_m"]:
                doors.append({"x": r2(p["x"]), "z": r2(p["z"]), "kind": p["kind"], "refId": p.get("refId", ""), "segment": s["id"]})
                break
    for gt in m4["points"]:
        if gt.get("kind", "").endswith("gate") and inside(gt["x"], gt["z"], 5):
            doors.append({"x": r2(gt["x"]), "z": r2(gt["z"]), "kind": "gate", "refId": gt["id"], "segment": ""})
    src_hash = hashlib.sha256(graph_p.read_bytes()).hexdigest()[:16]
    lanes_doc = {
        "_about": "Kesar's car lane graph for traffic (lane F), extracted from G3a's road_graph.json by Docs/direction/f/make_traffic_data.py. Never edited by hand. True basin metres; pts are x,y,z triples; access is RoadGraph.Access.",
        "version": 1, "baseline": g.get("baseline", ""), "inputHash": g.get("inputHash", ""), "graphSha16": src_hash, "drivingSide": g.get("drivingSide", "left"),
        "nodes": out_nodes, "segments": out_segments, "lanes": out_lanes, "connectors": out_conn, "crossings": out_cross, "doors": doors,
    }
    (ROOT / "Assets/Resources/KesarTrafficLanes.json").write_text(json.dumps(lanes_doc, separators=(",", ":")) + "\n")

    # ---------------------------------------------------------------- the home bay (ITEM-005), the same rule as lane A's HomeBay
    item5 = next(r for r in params["rules"] if r["id"] == "ITEM-005")
    hp = json.loads(next(p for p in item5["parameters"] if p["name"] == "home_parking")["value"])
    nx, nz = hp["near"]
    carr = []
    for q in dump["pieces"]:
        if q.get("kind") == "road" and q.get("sub") == "carriageway":
            xs = q["poly"][0::2]; zs = q["poly"][1::2]
            carr.append((min(xs), max(xs), min(zs), max(zs)))
    cand = [t for t in carr if t[2] <= nz <= t[3] and t[1] <= nx + 1 and nx - t[1] < 20]
    home = None
    if cand:
        t = min(cand, key=lambda t: nx - t[1])
        stripes = [v for q in dump["pieces"] if q.get("sub") == "zebra" for v in q["poly"][0::2]
                   if any(abs(q["poly"][i] - nx) < 15 and abs(q["poly"][i + 1] - nz) < 6 for i in range(0, len(q["poly"]), 2))]
        edge = min([t[1]] + stripes)
        x = edge - 3 - 2.35; z = t[2] + 0.95 + 0.15
        home = {"id": "PKB-HOME", "reserved": "ITEM-005", "mode": "kerb", "x": r2(x), "z": r2(z), "yaw": 270.0, "road": hp["road"],
                "note": "Lane A builds and owns this car (FPSKitKesarMain.HomeBay); this copy is only a keep-out for lane F. Never filled by background parking.",
                "keep_clear": hp.get("keep_clear", [])}

    # ---------------------------------------------------------------- bays
    R = rules
    crossings = out_cross
    lanes_by_seg = {}
    for l in g["lanes"]:
        lanes_by_seg.setdefault(l["segment"], []).append(l)

    def clear_of_everything(x, z, yaw_deg, mode, seg_id=None, own_lane=None):
        """Reasons a car body at x,z (heading yaw) breaks a clearance rule; empty when it is clear."""
        why = []
        hl, hw = R["car_half_length_m"], R["car_half_width_m"]
        fx, fz = math.sin(math.radians(yaw_deg)), math.cos(math.radians(yaw_deg))
        for c in crossings:
            d = math.hypot(c["x"] - x, c["z"] - z)
            lim = (R["lane_mouth_clear_m"] if "lane mouth" in c["kind"] else R["zebra_clear_m"]) + c["half_depth"] + hl
            if abs((c["x"] - x) * fx + (c["z"] - z) * fz) < lim and abs((c["x"] - x) * fz - (c["z"] - z) * fx) < c["length"] / 2 + hw + 0.5:
                why.append(f"{c['id']} ({'lane mouth' if 'lane mouth' in c['kind'] else 'zebra'}) {d:.1f} m")
        if mode == "kerb":
            for n in out_nodes:
                if n["kind"] in ("junction", "bridge-head", "gate") and math.hypot(n["x"] - x, n["z"] - z) < R["junction_clear_m"]:
                    why.append(f"junction {n['id']} {math.hypot(n['x'] - x, n['z'] - z):.1f} m")
            for dr in doors:
                along = (dr["x"] - x) * fx + (dr["z"] - z) * fz; side = (dr["x"] - x) * fz - (dr["z"] - z) * fx
                if abs(along) < hl + R["door_clear_m"] and abs(side) < R["door_side_reach_m"] + hw:
                    why.append(f"door {dr['refId'] or dr['kind']} {math.hypot(dr['x'] - x, dr['z'] - z):.1f} m")
            if home and math.hypot(home["x"] - x, home["z"] - z) < R["home_keep_out_m"]:
                why.append("ITEM-005 home bay keep-out")
            # moving lanes: every lane on this segment other than the kerb lane the bay stands in must stay clear
            for l in lanes_by_seg.get(seg_id, []):
                lp = [(l["pts"][i], l["pts"][i + 2]) for i in range(0, len(l["pts"]), 3)]
                _, lat, d = project(lp, x, z)
                need = hw + hw + R["lane_corridor_extra_m"]
                if d < need and l["id"] != own_lane:
                    why.append(f"lane {l['id']} corridor {d:.1f} m < {need:.1f}")
        return why

    def reason_key(w):
        for pre, k in (("RD-", "zebra or lane mouth"), ("junction", "junction"), ("door", "door or gate"), ("ITEM-005", "ITEM-005 home bay"),
                       ("lane", "moving lane corridor"), ("outside", "outside the nine tiles"), ("lot entrance", "lot entrance")):
            if w.startswith(pre):
                return k
        return w

    bays, refused = [], {}
    n = 0
    # kerb bays: only where the same direction keeps another lane (index 1) clear past the bay; the kerb lane is marked blocked there
    for s in g["segments"]:
        if not (s["access"] & CAR) or s["structure"] != "ground" or cls_of.get(s["roadKey"]) == "pedestrian_only":
            continue
        for l in lanes_by_seg.get(s["id"], []):
            if l["index"] != 0 or not (l["access"] & CAR):
                continue
            par = [o for o in lanes_by_seg[s["id"]] if o["dir"] == l["dir"] and o["index"] > 0 and (o["access"] & CAR)]
            lp = [(l["pts"][i], l["pts"][i + 2]) for i in range(0, len(l["pts"]), 3)]
            L = polyline_len(lp)
            if not par:
                refused["only one lane each way (a parked car would block it)"] = refused.get("only one lane each way (a parked car would block it)", 0) + max(0, int(L // R["kerb_pitch_m"]))
                continue
            # the bay's centre: from the lane line out to the kerb, less the gap
            out = s["carriageway"] / 2 - R["car_half_width_m"] - R["kerb_gap_m"]
            k = 0
            s0 = R["kerb_pitch_m"] / 2
            while s0 < L:
                px, pz, ux, uz = point_at(lp, s0)
                # the lane's own lateral from the segment centreline, then out to the kerb on its left (left-hand traffic: kerb side = left)
                cp = seg_pts[s["id"]]
                _, lat_lane, _ = project(cp if l["dir"] > 0 else cp[::-1], px, pz)
                side = -1.0  # left of travel
                left_x, left_z = -uz, ux  # unit vector to the left of travel... (x,z) rotated +90
                shift = out - abs(lat_lane)
                bx, bz = px + left_x * shift, pz + left_z * shift
                yaw = math.degrees(math.atan2(ux, uz)) % 360
                why = clear_of_everything(bx, bz, yaw, "kerb", s["id"], l["id"])
                if not inside(bx, bz):
                    why.append("outside the nine tiles")
                if why:
                    key = reason_key(why[0])
                    refused[key] = refused.get(key, 0) + 1
                else:
                    n += 1; k += 1
                    bays.append({"id": f"PKB-{n:06d}", "mode": "kerb", "x": r2(bx), "z": r2(bz), "yaw": r2(yaw), "segment": s["id"], "road": s["roadKey"],
                                 "lane": l["id"], "blocks_lane": l["id"], "along": r2(s0), "drive_out": True})
                s0 += R["kerb_pitch_m"]
    # lot bays inside the frozen M4 parking slots
    for sl in m4["slots"]:
        if sl["kind"] != "parking" or not inside(sl["cx"], sl["cz"]):
            continue
        p = sl["poly"]; q = list(zip(p[0::2], p[1::2]))
        if len(q) != 4:
            refused["lot not a quad"] = refused.get("lot not a quad", 0) + 1
            continue
        e = [(q[(i + 1) % 4][0] - q[i][0], q[(i + 1) % 4][1] - q[i][1]) for i in range(4)]
        i0 = max(range(4), key=lambda i: math.hypot(*e[i]))
        o = q[i0]; ux, uz = e[i0]; Lu = math.hypot(ux, uz); ux /= Lu; uz /= Lu
        wx, wz = e[(i0 + 1) % 4]; Lw = math.hypot(wx, wz); wx /= Lw; wz /= Lw
        ent = sl["entrances"][:2] if sl.get("entrances") else None
        # can a car drive out? the way in is near a street that has cars
        drive_out = False
        if ent:
            for s in car_segs:
                _, _, d = project(seg_pts[s["id"]], ent[0], ent[1])
                if d <= s["width"] / 2 + R["drive_out_reach_m"]:
                    drive_out = True; break
        depth = R["bay_length_m"]; pattern = []
        v = R["lot_margin_m"]
        while True:
            if v + depth > Lw - R["lot_margin_m"]:
                break
            pattern.append(v + depth / 2); v += depth
            if v + R["lot_aisle_m"] + depth > Lw - R["lot_margin_m"]:
                break
            v += R["lot_aisle_m"]
            pattern.append(v + depth / 2); v += depth
        for row, dv in enumerate(pattern):
            u = R["lot_margin_m"]
            while u + R["bay_width_m"] <= Lu - R["lot_margin_m"]:
                cx = o[0] + ux * (u + R["bay_width_m"] / 2) + wx * dv
                cz = o[1] + uz * (u + R["bay_width_m"] / 2) + wz * dv
                # nose to the aisle: rows alternate
                fx, fz = (wx, wz) if row % 2 == 0 else (-wx, -wz)
                yaw = math.degrees(math.atan2(fx, fz)) % 360
                why = []
                if ent and math.hypot(cx - ent[0], cz - ent[1]) < R["lot_entrance_clear_m"] + R["car_half_length_m"]:
                    why.append("lot entrance")
                why += [w for w in clear_of_everything(cx, cz, yaw, "lot")]
                if why:
                    key = reason_key(why[0])
                    refused[key] = refused.get(key, 0) + 1
                else:
                    n += 1
                    bays.append({"id": f"PKB-{n:06d}", "mode": "lot", "x": r2(cx), "z": r2(cz), "yaw": r2(yaw), "slot": sl["id"], "road": "",
                                 "lane": "", "blocks_lane": "", "along": 0.0, "drive_out": drive_out})
                u += R["bay_width_m"]
    park_doc = {
        "_about": "Kesar parking bays (lane F). bays and home are written by Docs/direction/f/make_traffic_data.py from the frozen M4 and G3a data (new data only: no road geometry, plot or placement id changes); rules are settings, kept when regenerated. Bay ids are stable per input; background parked cars are never saved (ITEM-006).",
        "version": 1, "graphSha16": src_hash, "rules": rules, "home": home, "bays": bays,
        "refused": dict(sorted(refused.items())),
    }
    park_out.write_text(json.dumps(park_doc, indent=1) + "\n")
    kerb = sum(1 for b in bays if b["mode"] == "kerb"); lot = len(bays) - kerb
    print(f"lanes {len(out_lanes)} ({sum(1 for l in out_lanes if l['access'] & CAR)} with cars), connectors {len(out_conn)}, crossings {len(out_cross)}, doors {len(doors)}")
    print(f"bays {len(bays)}: kerb {kerb}, lot {lot} (drive-out {sum(1 for b in bays if b['mode'] == 'lot' and b['drive_out'])}); home {home and (home['x'], home['z'])}")
    print("refused:", json.dumps(refused))


if __name__ == "__main__":
    main()
