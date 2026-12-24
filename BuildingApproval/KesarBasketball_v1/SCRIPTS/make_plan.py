#!/usr/bin/env python3
"""Kesar basketball court v1: the single source of the court's numbers.

Plain Python 3 (no Blender, no Unity). Reads only the frozen M4 exports, writes only into this folder:

  PLANS/court_spec.json     every dimension, anchor and collider of the provisional design (local + world)
  PLANS/court_plan.svg      measured top-down plan (vector, 30 px = 1 m)
  PLANS/hoop_elevation.svg  side elevation of the hoop with the ball, a person and the score triggers to scale
  PLANS/checks.txt          the numeric checks (ball fits rim, clearances, slot containment, entrance on the gate)

Run:  python3 BuildingApproval/KesarBasketball_v1/SCRIPTS/make_plan.py

Design-local frame (used everywhere in this folder):
  origin = slot SLT-001624 centre at ground (court surface, Y = 0);
  +X = towards the slot's east short edge (the gate); +Z = towards the north long edge (the hoop); +Y up.
  Unity placement: position = slot centre, rotation = Euler(0, YAW_DEG, 0). Blender: X = X, Y(Blender) = Z, Z(Blender) = Y,
  exported with axis_forward='-Z', axis_up='Y' as the project's other exports do.
"""
import json
import math
import os

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(HERE, "..", "PLANS")
SLOT_ID = "SLT-001624"
HOME_ID = "SLT-000003"

# ---------------------------------------------------------------- read the frozen map (read only)
m4 = json.load(open(os.path.join(ROOT, "WorldPlan/export/m4_map.json")))
g3a = json.load(open(os.path.join(ROOT, "WorldPlan/export/g3a_streets.json")))
slots = {s["id"]: s for s in m4["slots"]}
slot = slots[SLOT_ID]
P = list(zip(slot["poly"][0::2], slot["poly"][1::2]))  # SE, NE, NW, SW (checked below)
CX = sum(p[0] for p in P) / 4.0
CZ = sum(p[1] for p in P) / 4.0
SE, NE, NW, SW = P
L_LONG = math.hypot(SE[0] - SW[0], SE[1] - SW[1])
L_SHORT = math.hypot(NE[0] - SE[0], NE[1] - SE[1])
EX = ((SE[0] - SW[0]) / L_LONG, (SE[1] - SW[1]) / L_LONG)  # local +X in world (x, z)
NZ = ((NE[0] - SE[0]) / L_SHORT, (NE[1] - SE[1]) / L_SHORT)  # local +Z in world (x, z)
YAW_DEG = math.degrees(math.atan2(NZ[0], NZ[1]))  # Unity yaw: local +Z -> (sin, cos)


def to_world(x, z):
    return (CX + x * EX[0] + z * NZ[0], CZ + x * EX[1] + z * NZ[1])


def to_local(wx, wz):
    dx, dz = wx - CX, wz - CZ
    return (dx * EX[0] + dz * EX[1], dx * NZ[0] + dz * NZ[1])


ENT_W = tuple(slot["entrances"][0:2])
ENT_L = to_local(*ENT_W)
HALF_X, HALF_Z = L_LONG / 2.0, L_SHORT / 2.0

# ---------------------------------------------------------------- the design (metres, design-local)
FENCE_INSET = 0.10            # fence centreline inside the slot edge
FX, FZ = HALF_X - FENCE_INSET, HALF_Z - FENCE_INSET
FENCE_H = 3.2                 # sides and south: a double jump (about 3.0 m apex) does not clear it
FENCE_H_HOOP = 4.5            # north (behind the backboard): catches most overshoots
POST_MAX = 3.0                # post spacing
GATE_W = 1.20                 # clear opening, centred on the slot's entrance
GATE_H = 2.10                 # leaf height; fixed mesh above to fence height
GATE_Z0, GATE_Z1 = ENT_L[1] - GATE_W / 2, ENT_L[1] + GATE_W / 2
HINGE = (FX, GATE_Z1)         # hinge on the north jamb, leaf swings inward to lie along Z = GATE_Z1

COURT_X = 7.0                 # court half width (14.0 m between sideline outer edges)
COURT_Z0, COURT_Z1 = -4.8, 4.5  # court south edge, baseline outer edge (9.3 m deep)
LINE = 0.05                   # line width; lines are inside the court dimensions
BASE_IN = COURT_Z1 - LINE     # baseline inner edge (the court side)
BOARD_FROM_BASE = 1.20        # FIBA: board face 1.20 m inside the end line
HOOP_FROM_BASE = 1.575        # FIBA: rim centre 1.575 m from the end line
BOARD_FACE_Z = BASE_IN - BOARD_FROM_BASE
HOOP_Z = BASE_IN - HOOP_FROM_BASE
RIM_TOP = 3.05                # top of the rim above the court
RIM_ID = 0.45                 # inner diameter
RIM_ROD = 0.020               # rod diameter (FIBA 16-20 mm)
RIM_GAP = 0.15                # rim inner edge to board face
BOARD_W, BOARD_H, BOARD_T = 1.80, 1.05, 0.03
BOARD_BOTTOM = 2.90
BOARD_INNER = (0.59, 0.45, 0.05)  # inner rectangle w, h, line; top of its lower line level with the rim
NET_LEN = 0.42
POLE_Z = 5.40                 # pole centre (behind the baseline, inside the north fence)
POLE_SEC = 0.20               # square steel section
PAD_T = 0.05                  # padding sleeve thickness, to 2.0 m
PAD_H = 2.0
ARC_R = 6.25                  # Kesar two-point line (FIBA 6.75 does not fit with clearance; see SITE_AND_PLAN.md)
CORNER_X = 6.10               # corner straights, 0.9 m from the sideline outer edge (FIBA proportion)
KEY_W, KEY_L = 4.90, 5.80     # FIBA painted area
FT_R = 1.80
NOCHARGE_R = 1.25
BALL_D, BALL_M = 0.24, 0.62   # size 7

assert abs(HOOP_Z - (BOARD_FACE_Z - RIM_GAP - RIM_ID / 2)) < 1e-6


def polar(r, deg):  # angle 0 = straight out from the hoop (towards -Z), + towards +X (the gate side)
    a = math.radians(deg)
    return (round(r * math.sin(a), 3), round(HOOP_Z - r * math.cos(a), 3))


FT_LINE_Z = BASE_IN - KEY_L
spots = {}
for i, deg in enumerate([-90, -60, -30, 0, 30, 60, 90]):
    spots[f"Spot_AroundWorld_{i + 1}"] = polar(4.6, deg)
spots["Spot_FreeThrow"] = (0.0, round(FT_LINE_Z - 0.30, 3))
for name, deg in [("Spot_Long_Left", -45), ("Spot_Long_Top", 0), ("Spot_Long_Right", 45)]:
    spots[name] = polar(6.6, deg)
spots["Spot_Corner_Left"] = (-6.5, round(HOOP_Z + 0.425, 3))
spots["Spot_Corner_Right"] = (6.5, round(HOOP_Z + 0.425, 3))
spots["Spot_Bank_Left"] = polar(3.0, -45)
spots["Spot_Bank_Right"] = polar(3.0, 45)

RACK = {"centre": (8.45, -3.60), "size": (0.40, 0.80, 0.90)}  # depth (X), length (Z), height
BENCHES = [
    {"id": "Bench_PLACEHOLDER_East", "centre": (8.55, 0.90), "len": 1.80, "depth": 0.45, "faces": "-X"},
    {"id": "Bench_PLACEHOLDER_West", "centre": (-8.55, -2.00), "len": 1.80, "depth": 0.45, "faces": "+X"},
]
LIGHTS = [
    {"id": "LightPost_PLACEHOLDER_SW", "at": (-8.45, -5.45), "height": 4.5},
    {"id": "LightPost_PLACEHOLDER_NE", "at": (8.45, 5.45), "height": 4.5},
]
SCOREBOARD = {"id": "Scoreboard_OPTIONAL", "centre_x": -3.2, "z": FZ - 0.05, "w": 1.2, "h": 0.6, "bottom": 2.6}
DRAIN = {"z": -FZ + 0.20, "w": 0.15}
SIGN = {"id": "Sign_CourtName", "outside_gate_at": (FX + 0.05, GATE_Z0 - 0.45), "w": 0.6, "h": 0.4, "bottom": 1.5}

# ---------------------------------------------------------------- spec
rim_c = (0.0, RIM_TOP - RIM_ROD / 2, HOOP_Z)


def w3(x, y, z):
    wx, wz = to_world(x, z)
    return [round(wx, 3), round(y, 3), round(wz, 3)]


spec = {
    "_about": "Kesar basketball court v1, provisional, NOT approved. Generated by SCRIPTS/make_plan.py; edit the script, "
              "not this file. Local frame: origin slot centre at court surface, +X to the gate (east), +Z to the hoop "
              "(north), +Y up. world = [x, y_above_court, z].",
    "slot": {"id": SLOT_ID, "key": slot["key"], "kind": slot["kind"], "secured": slot["secured"],
             "heightLimit": slot["heightLimit"], "fixed": slot["fixed"],
             "corners_world_SE_NE_NW_SW": [[round(a, 3), round(b, 3)] for a, b in P],
             "centre_world": [round(CX, 3), round(CZ, 3)], "long_m": round(L_LONG, 3), "short_m": round(L_SHORT, 3),
             "unity_yaw_deg": round(YAW_DEG, 3), "entrance_world": list(ENT_W),
             "entrance_local": [round(ENT_L[0], 3), round(ENT_L[1], 3)], "ground_datum_m": m4["neighbourhood"]["ground"]},
    "fence": {"inset": FENCE_INSET, "half_extents": [round(FX, 3), round(FZ, 3)], "height_sides_south": FENCE_H,
              "height_north_behind_hoop": FENCE_H_HOOP, "post_spacing_max": POST_MAX, "post_section": 0.06,
              "mesh": "chain link, alpha-tested quad", "gate": {
                  "clear_width": GATE_W, "leaf_height": GATE_H, "z_range": [round(GATE_Z0, 3), round(GATE_Z1, 3)],
                  "hinge_local": [round(HINGE[0], 3), round(HINGE[1], 3)], "swing": "inward, 90 deg, self-closing",
                  "normally_shut": False}},
    "court": {"x_range": [-COURT_X, COURT_X], "z_range": [COURT_Z0, COURT_Z1], "size_m": [2 * COURT_X, COURT_Z1 - COURT_Z0],
              "line_width": LINE, "baseline_inner_z": round(BASE_IN, 3), "arc_radius": ARC_R, "corner_line_x": CORNER_X,
              "key": [KEY_W, KEY_L], "free_throw_line_far_edge_z": round(FT_LINE_Z, 3), "free_throw_circle_r": FT_R,
              "no_charge_r": NOCHARGE_R, "surface": "acrylic-coated concrete slab, top flush with slot ground, 0.15 deep",
              "runoff_m": {"west": round(FX - COURT_X, 3), "east": round(FX - COURT_X, 3), "south": round(FZ + COURT_Z0, 3),
                           "north_to_fence": round(FZ - COURT_Z1, 3)}},
    "hoop": {"rim_top_y": RIM_TOP, "rim_inner_d": RIM_ID, "rim_rod_d": RIM_ROD, "rim_to_board": RIM_GAP,
             "hoop_centre_local": [0.0, RIM_TOP, round(HOOP_Z, 3)], "hoop_centre_world": w3(0.0, RIM_TOP, HOOP_Z),
             "rim_tube_centre_local": [rim_c[0], rim_c[1], round(rim_c[2], 3)],
             "backboard": {"w": BOARD_W, "h": BOARD_H, "t": BOARD_T, "bottom_y": BOARD_BOTTOM, "face_z": round(BOARD_FACE_Z, 3),
                           "inner_rect": list(BOARD_INNER)},
             "net_length": NET_LEN, "pole": {"centre_local": [0.0, round(POLE_Z, 3)], "section": POLE_SEC,
                                              "padding": {"thickness": PAD_T, "height": PAD_H},
                                              "overhang_board_face_to_pole_centre": round(POLE_Z - BOARD_FACE_Z, 3)}},
    "ball": {"diameter": BALL_D, "mass_kg": BALL_M, "rest_bounce_from_1_8m": "1.2-1.4 m (FIBA)"},
    "anchors_local": {
        "Anchor_HoopCentre": [0.0, RIM_TOP, round(HOOP_Z, 3)],
        "Anchor_BallReturn": [RACK["centre"][0], 0.95, RACK["centre"][1]],
        "Anchor_PlayerStart": [spots["Spot_FreeThrow"][0], 0.0, spots["Spot_FreeThrow"][1], "yaw_local_deg", 0],
        "Interact_BallRack": [RACK["centre"][0], 0.9, RACK["centre"][1]],
        "Interact_StandPoint": [7.75, 0.0, RACK["centre"][1], "yaw_local_deg", 90],
        "Anchor_GateOutside": [round(FX + 0.6, 3), 0.0, round(ENT_L[1], 3)],
        "Anchor_GateInside": [round(FX - 0.8, 3), 0.0, round(ENT_L[1], 3)],
    },
    "spots_local_xz": {k: list(v) for k, v in spots.items()},
    "furniture": {"ball_rack": RACK, "benches": BENCHES, "light_posts": LIGHTS, "scoreboard": SCOREBOARD,
                  "drain": DRAIN, "sign": SIGN},
}

# ---------------------------------------------------------------- checks
checks = []


def check(name, ok, detail):
    checks.append(("PASS" if ok else "FAIL", name, detail))


check("slot is 18 x 12 m", abs(L_LONG - 18) < 0.01 and abs(L_SHORT - 12) < 0.01, f"{L_LONG:.3f} x {L_SHORT:.3f} m")
check("slot is a rectangle", abs(EX[0] * NZ[0] + EX[1] * NZ[1]) < 1e-3, f"dot = {EX[0] * NZ[0] + EX[1] * NZ[1]:.5f}")
check("entrance lies on the east short edge", abs(ENT_L[0] - HALF_X) < 0.01, f"local {ENT_L[0]:.3f}, {ENT_L[1]:.3f}")
check("ball passes the rim cleanly", BALL_D < RIM_ID, f"ball {BALL_D} m, rim {RIM_ID} m, side gap {(RIM_ID - BALL_D) / 2:.3f} m")
check("ball centre window inside the rim", (RIM_ID - BALL_D) / 2 > 0.08, f"clean-swish window radius {(RIM_ID - BALL_D) / 2:.3f} m")
check("board face inside the court", COURT_Z0 < BOARD_FACE_Z < COURT_Z1, f"face z {BOARD_FACE_Z:.3f}")
pad_front = POLE_Z - POLE_SEC / 2 - PAD_T
check("pole padding behind the baseline", pad_front - COURT_Z1 >= 0.7, f"{pad_front - COURT_Z1:.3f} m from baseline outer edge")
check("pole inside the north fence", POLE_Z + POLE_SEC / 2 < FZ - 0.2, f"{FZ - POLE_Z - POLE_SEC / 2:.3f} m to fence")
check("arc fits between corner lines", ARC_R > CORNER_X, f"corner straight meets arc at z {HOOP_Z + math.sqrt(ARC_R**2 - CORNER_X**2) * -1:.3f}")
check("room beyond the arc at the top", (HOOP_Z - ARC_R) - COURT_Z0 >= 1.2, f"{(HOOP_Z - ARC_R) - COURT_Z0:.3f} m")
check("side run-off at least 1.5 m", FX - COURT_X >= 1.5, f"{FX - COURT_X:.3f} m")
check("FT line 4.6 m from board face", abs(BOARD_FACE_Z - FT_LINE_Z - 4.6) < 1e-6, f"{BOARD_FACE_Z - FT_LINE_Z:.3f} m")
for k, (x, z) in spots.items():
    inside = abs(x) <= COURT_X - 0.3 and COURT_Z0 + 0.3 <= z <= BASE_IN - 0.3
    check(f"{k} on the court with a 0.3 m body", inside, f"({x}, {z}), {math.hypot(x, z - HOOP_Z):.2f} m from hoop")
for k in ["Spot_Long_Left", "Spot_Long_Top", "Spot_Long_Right", "Spot_Corner_Left", "Spot_Corner_Right"]:
    x, z = spots[k]
    check(f"{k} beyond the two-point line", math.hypot(x, z - HOOP_Z) > ARC_R + 0.12 or abs(x) > CORNER_X + 0.12, "")
gate_leaf_end = HINGE[0] - GATE_W
check("open gate leaf stays off the court", gate_leaf_end >= COURT_X + 0.5, f"leaf tip at x {gate_leaf_end:.2f}")
for b in BENCHES:
    zc = b["centre"][1]
    clear = (zc - b["len"] / 2 >= GATE_Z1 + 0.3) or (zc + b["len"] / 2 <= GATE_Z0 - 0.3) or b["centre"][0] < 0
    check(f"{b['id']} clear of the gate swing", clear, f"z {zc - b['len'] / 2:.2f}..{zc + b['len'] / 2:.2f}")
    check(f"{b['id']} leaves 1.0 m to the sideline", abs(b["centre"][0]) - b["depth"] / 2 - COURT_X >= 1.0,
          f"{abs(b['centre'][0]) - b['depth'] / 2 - COURT_X:.2f} m")
check("rack clear of the gate", RACK["centre"][1] + RACK["size"][1] / 2 <= GATE_Z0 - 0.2,
      f"rack north end {RACK['centre'][1] + RACK['size'][1] / 2:.2f}, gate {GATE_Z0:.2f}")
check("humanoid NavMesh (r 0.5) passes the gate", GATE_W > 1.0, f"{GATE_W} m")
check("jump: side fence above a double jump apex (about 3.0 m)", FENCE_H > 3.0, f"{FENCE_H} m")

# neighbours and walk
def seg_d(p, a, b):
    vx, vz = b[0] - a[0], b[1] - a[1]
    L = vx * vx + vz * vz
    if L == 0:
        return math.hypot(p[0] - a[0], p[1] - a[1])
    t = max(0.0, min(1.0, ((p[0] - a[0]) * vx + (p[1] - a[1]) * vz) / L))
    return math.hypot(p[0] - a[0] - t * vx, p[1] - a[1] - t * vz)


def poly_gap(A, B):
    r = 1e9
    for X, Y in ((A, B), (B, A)):
        for p in X:
            for i in range(len(Y)):
                r = min(r, seg_d(p, Y[i], Y[(i + 1) % len(Y)]))
    return r


neigh = []
for s in m4["slots"]:
    if s["id"] == SLOT_ID:
        continue
    Q = list(zip(s["poly"][0::2], s["poly"][1::2]))
    g = poly_gap(P, Q)
    if g < 8.0:
        neigh.append({"id": s["id"], "key": s["key"], "kind": s["kind"], "design": s["design"], "gap_m": round(g, 2),
                      "poly_local": [[round(v, 3) for v in to_local(*q)] for q in Q]})
neigh.sort(key=lambda n: n["gap_m"])
lanes = []
for l in g3a["lanes"]:
    Q = list(zip(l["pts"][0::2], l["pts"][1::2]))
    g = min(seg_d(p, Q[i], Q[i + 1]) for p in P for i in range(len(Q) - 1))
    if g < 10.0:
        lanes.append({"key": l["key"], "kind": l["kind"], "width": l["width"], "centreline_gap_m": round(g, 2),
                      "edge_gap_m": round(g - l["width"] / 2, 2),
                      "pts_local": [[round(v, 3) for v in to_local(*q)] for q in Q]})
main = [l for l in g3a["lanes"] if l["key"].startswith("gali.main-lane@-4246,1263")][0]
MP = list(zip(main["pts"][0::2], main["pts"][1::2]))
n_len = 0.0
for (x1, z1), (x2, z2) in zip(MP, MP[1:]):
    lo, hi = min(z1, z2), max(z1, z2)
    if lo >= ENT_W[1]:
        n_len += math.hypot(x2 - x1, z2 - z1)
    elif hi > ENT_W[1]:
        n_len += math.hypot(x2 - x1, z2 - z1) * (hi - ENT_W[1]) / (hi - lo)
ent_to_gali = min(seg_d(ENT_W, MP[i], MP[i + 1]) for i in range(len(MP) - 1))
home = slots[HOME_ID]
door = tuple(home["entrances"][0:2])
gate_n = [g for g in g3a["gates"] if g["id"] == "GTE-000012"][0]
vav_edge_z = 1468.0 - 6.0 - 2.5  # Vav Road centre 1468, half width 6, street sidewalk 2.5
walk = {
    "door_world": list(door),
    "legs_m": {
        "door to Desai ni Pol, north to the Vav Road pavement": round(abs(vav_edge_z - door[1]) + 3.0, 1),
        "east along Vav Road to the pol gate GTE-000012": round(abs(gate_n["x"] - (door[0] - 3.0)), 1),
        "south through the gate to the main gali": round(vav_edge_z - gate_n["z"], 1),
        "main gali south to the court": round(n_len, 1),
        "gali to the court gate": round(ent_to_gali, 1),
    },
    "straight_line_door_to_gate_m": round(math.hypot(door[0] - ENT_W[0], door[1] - ENT_W[1]), 1),
    "centroid_to_centroid_m": round(math.hypot(home["cx"] - CX, home["cz"] - CZ), 1),
    "south_alternative_m": "about 307 (Desai ni Pol south past its pol gate, Kansara Pol lane east, gate GTE-000011, gali north)",
    "note": "Estimate along street and lane centrelines; the export does not draw the link from gate GTE-000012 to the Vav "
            "Road pavement, so that leg is the straight distance.",
}
walk["total_m"] = round(sum(walk["legs_m"].values()), 1)
spec["context"] = {"neighbours": neigh, "lanes": lanes, "walk_from_home": walk}
spec["checks"] = [{"result": r, "check": n, "detail": d} for r, n, d in checks]

os.makedirs(OUT, exist_ok=True)
with open(os.path.join(OUT, "court_spec.json"), "w") as f:
    json.dump(spec, f, indent=1)
with open(os.path.join(OUT, "checks.txt"), "w") as f:
    f.write("Kesar basketball court v1, plan checks (SCRIPTS/make_plan.py)\n\n")
    for r, n, d in checks:
        f.write(f"{r}  {n}  {d}\n")
    f.write(f"\n{sum(1 for c in checks if c[0] == 'PASS')}/{len(checks)} pass\n")

# ---------------------------------------------------------------- SVG plan
S = 30.0  # px per metre
VX0, VX1, VZ0, VZ1 = -15.0, 15.0, -10.0, 10.5
ML, MT = 30, 70
W_PX = ML + (VX1 - VX0) * S + 330
H_PX = MT + (VZ1 - VZ0) * S + 60


def sx(x):
    return ML + (x - VX0) * S


def sz(z):
    return MT + (VZ1 - z) * S


def pts(seq):
    return " ".join(f"{sx(x):.1f},{sz(z):.1f}" for x, z in seq)


def rect(x0, z0, x1, z1, **a):
    attrs = " ".join(f'{k.replace("_", "-")}="{v}"' for k, v in a.items())
    return f'<rect x="{sx(min(x0, x1)):.1f}" y="{sz(max(z0, z1)):.1f}" width="{abs(x1 - x0) * S:.1f}" height="{abs(z1 - z0) * S:.1f}" {attrs}/>'


def line(x0, z0, x1, z1, **a):
    attrs = " ".join(f'{k.replace("_", "-")}="{v}"' for k, v in a.items())
    return f'<line x1="{sx(x0):.1f}" y1="{sz(z0):.1f}" x2="{sx(x1):.1f}" y2="{sz(z1):.1f}" {attrs}/>'


def text(x, z, s, size=11, anchor="middle", **a):
    attrs = " ".join(f'{k.replace("_", "-")}="{v}"' for k, v in a.items())
    return f'<text x="{sx(x):.1f}" y="{sz(z):.1f}" font-size="{size}" text-anchor="{anchor}" {attrs}>{s}</text>'


def dim(x0, z0, x1, z1, label, off=0.0, vertical=False):
    o = []
    if vertical:
        o.append(line(x0 + off, z0, x1 + off, z1, stroke="#333", stroke_width=0.8, marker_start="url(#ar)", marker_end="url(#ar)"))
        mz = (z0 + z1) / 2
        o.append(f'<text x="{sx(x0 + off) - 4:.1f}" y="{sz(mz):.1f}" font-size="10" text-anchor="middle" '
                 f'transform="rotate(-90 {sx(x0 + off) - 4:.1f} {sz(mz):.1f})">{label}</text>')
    else:
        o.append(line(x0, z0 + off, x1, z1 + off, stroke="#333", stroke_width=0.8, marker_start="url(#ar)", marker_end="url(#ar)"))
        o.append(text((x0 + x1) / 2, z0 + off + 0.15, label, 10))
    return "\n".join(o)


def arc_path(cx, cz, r, a0, a1, n=64):  # angles in degrees, polar() convention
    seq = []
    for i in range(n + 1):
        a = math.radians(a0 + (a1 - a0) * i / n)
        seq.append((cx + r * math.sin(a), cz - r * math.cos(a)))
    return seq


o = []
o.append(f'<svg xmlns="http://www.w3.org/2000/svg" width="{W_PX:.0f}" height="{H_PX:.0f}" viewBox="0 0 {W_PX:.0f} {H_PX:.0f}" '
         f'font-family="DejaVu Sans, Arial, sans-serif">')
o.append('<defs><marker id="ar" viewBox="0 0 10 10" refX="5" refY="5" markerWidth="5" markerHeight="5" orient="auto-start-reverse">'
         '<path d="M0,0 L10,5 L0,10 z" fill="#333"/></marker>'
         '<pattern id="hatch" width="6" height="6" patternUnits="userSpaceOnUse" patternTransform="rotate(45)">'
         '<line x1="0" y1="0" x2="0" y2="6" stroke="#c9a46a" stroke-width="1.5"/></pattern>'
         '<pattern id="mesh" width="5" height="5" patternUnits="userSpaceOnUse"><path d="M0,0 L5,5 M5,0 L0,5" stroke="#777" stroke-width="0.4"/></pattern></defs>')
o.append(f'<rect width="100%" height="100%" fill="#fbf8f2"/>')
o.append(f'<text x="{ML}" y="26" font-size="17" font-weight="bold">Kesar basketball court v1 - measured top-down plan (provisional, not approved)</text>')
o.append(f'<text x="{ML}" y="46" font-size="11">Slot {SLOT_ID} ({slot["kind"]}, {L_LONG:.1f} x {L_SHORT:.1f} m), Desai ni Pol block interior. '
         f'Plan drawn in the slot frame: up = slot north, rotated {YAW_DEG:.2f} deg clockwise from world north. 1 m = {S:.0f} px. Grid 1 m.</text>')
# grid
for gx in range(int(VX0), int(VX1) + 1):
    o.append(line(gx, VZ0, gx, VZ1, stroke="#e8e2d6", stroke_width=0.5))
for gz in range(int(VZ0), int(VZ1) + 1):
    o.append(line(VX0, gz, VX1, gz, stroke="#e8e2d6", stroke_width=0.5))
o.append(f'<clipPath id="view"><rect x="{sx(VX0)}" y="{sz(VZ1)}" width="{(VX1 - VX0) * S}" height="{(VZ1 - VZ0) * S}"/></clipPath>')
o.append('<g clip-path="url(#view)">')
# context: lanes then neighbours
for l in lanes:
    seq = [tuple(p) for p in l["pts_local"]]
    o.append(f'<polyline points="{pts(seq)}" fill="none" stroke="#d9d2c4" stroke-width="{l["width"] * S:.1f}" stroke-linecap="butt"/>')
    o.append(f'<polyline points="{pts(seq)}" fill="none" stroke="#b5ab98" stroke-width="0.7" stroke-dasharray="4 3"/>')
for n in neigh:
    seq = [tuple(p) for p in n["poly_local"]]
    o.append(f'<polygon points="{pts(seq)}" fill="#ece6da" stroke="#9c927f" stroke-width="1"/>')
    cxn = sum(p[0] for p in seq) / 4
    czn = sum(p[1] for p in seq) / 4
    lab = n["design"].replace("design.", "") or n["kind"]
    o.append(text(cxn, czn + 0.2, f'{n["id"]}', 10, fill="#6d6352"))
    o.append(text(cxn, czn - 0.4, f'{lab} (gap {n["gap_m"]} m)', 9, fill="#6d6352"))
o.append('</g>')
for l in lanes:
    q = l["pts_local"][len(l["pts_local"]) // 2]
    if VX0 < q[0] < VX1 and VZ0 < q[1] < VZ1:
        nm = {"main lane": "main gali (3 m)", "side lane": "side lane (3 m)", "passage": "passage (2 m)"}.get(l["kind"], l["kind"])
        o.append(text(q[0], q[1] - 0.15, nm, 9, fill="#7b705c"))
# home door marker
dl = to_local(*door)
if VX0 <= dl[0] <= VX1:
    o.append(f'<circle cx="{sx(dl[0])}" cy="{sz(dl[1])}" r="4" fill="#b4462a"/>')
o.append(text(-13.2, 0.6, "family home SLT-000003", 10, fill="#b4462a", font_weight="bold"))
o.append(text(-13.2, 0.0, "its only door faces west, onto Desai ni Pol;", 9, fill="#b4462a"))
o.append(text(-13.2, -0.5, f"walk to this gate about {walk['total_m']:.0f} m (straight {walk['straight_line_door_to_gate_m']} m)", 9, fill="#b4462a"))
# slot boundary
o.append(f'<polygon points="{pts([(-HALF_X, -HALF_Z), (HALF_X, -HALF_Z), (HALF_X, HALF_Z), (-HALF_X, HALF_Z)])}" fill="#e3ddd0" stroke="#4a4a4a" stroke-width="1" stroke-dasharray="6 3"/>')
# run-off / pavement inside the fence
o.append(rect(-FX, -FZ, FX, FZ, fill="#d8cdb6"))
o.append(rect(-FX, -FZ, FX, FZ, fill="url(#hatch)", opacity="0.35"))
# drain
o.append(rect(-FX + 0.2, DRAIN["z"] - DRAIN["w"] / 2, FX - 0.2, DRAIN["z"] + DRAIN["w"] / 2, fill="#8f8a80"))
o.append(text(-4.5, DRAIN["z"] + 0.18, "drain channel 0.15 m (visual; court modelled flat)", 8, fill="#555"))
# court
o.append(rect(-COURT_X, COURT_Z0, COURT_X, COURT_Z1, fill="#c98f5b"))
o.append(rect(-KEY_W / 2, FT_LINE_Z, KEY_W / 2, BASE_IN, fill="#a4553b"))
white = dict(fill="none", stroke="#f6efe0", stroke_width=f"{LINE * S:.1f}")
o.append(rect(-COURT_X + LINE / 2, COURT_Z0 + LINE / 2, COURT_X - LINE / 2, COURT_Z1 - LINE / 2, **white))
o.append(rect(-KEY_W / 2 + LINE / 2, FT_LINE_Z + LINE / 2, KEY_W / 2 - LINE / 2, BASE_IN, **white))
ftc = FT_LINE_Z + LINE / 2
o.append(f'<polyline points="{pts(arc_path(0, ftc, FT_R, -90, 90))}" fill="none" stroke="#f6efe0" stroke-width="{LINE * S:.1f}"/>')
o.append(f'<polyline points="{pts(arc_path(0, ftc, FT_R, 90, 270))}" fill="none" stroke="#f6efe0" stroke-width="{LINE * S:.1f}" stroke-dasharray="6 5"/>')
o.append(f'<polyline points="{pts(arc_path(0, HOOP_Z, NOCHARGE_R, -90, 90, 32))}" fill="none" stroke="#f6efe0" stroke-width="{LINE * S:.1f}"/>')
a_end = math.degrees(math.asin(CORNER_X / ARC_R))
arc_meet = HOOP_Z - ARC_R * math.cos(math.radians(a_end))
o.append(f'<polyline points="{pts(arc_path(0, HOOP_Z, ARC_R, -a_end, a_end, 96))}" fill="none" stroke="#f6efe0" stroke-width="{LINE * S:.1f}"/>')
for sgn in (-1, 1):
    o.append(line(sgn * CORNER_X, arc_meet, sgn * CORNER_X, BASE_IN, stroke="#f6efe0", stroke_width=f"{LINE * S:.1f}"))
# Kesar mark (subtle): small lotus ring at the top of the key area beyond the arc
o.append(f'<circle cx="{sx(0)}" cy="{sz(-4.15)}" r="{0.45 * S:.1f}" fill="none" stroke="#e0a04a" stroke-width="2" opacity="0.8"/>')
# hoop: pole, padding, arm, board, rim, net
o.append(rect(-POLE_SEC / 2 - PAD_T, POLE_Z - POLE_SEC / 2 - PAD_T, POLE_SEC / 2 + PAD_T, POLE_Z + POLE_SEC / 2 + PAD_T, fill="#2f6f73"))
o.append(rect(-POLE_SEC / 2, POLE_Z - POLE_SEC / 2, POLE_SEC / 2, POLE_Z + POLE_SEC / 2, fill="#6b6f72"))
o.append(rect(-0.06, BOARD_FACE_Z + BOARD_T, 0.06, POLE_Z - POLE_SEC / 2, fill="#6b6f72"))
o.append(rect(-0.25, POLE_Z - 0.25, 0.25, POLE_Z + 0.25, fill="none", stroke="#555", stroke_width="0.8", stroke_dasharray="2 2"))
o.append(rect(-BOARD_W / 2, BOARD_FACE_Z, BOARD_W / 2, BOARD_FACE_Z + BOARD_T, fill="#3b3f44"))
o.append(f'<circle cx="{sx(0)}" cy="{sz(HOOP_Z)}" r="{(RIM_ID / 2 + RIM_ROD / 2) * S:.1f}" fill="none" stroke="#e07a2b" stroke-width="{RIM_ROD * S + 0.6:.1f}"/>')
o.append(f'<circle cx="{sx(0)}" cy="{sz(HOOP_Z)}" r="{BALL_D / 2 * S:.1f}" fill="#d0662e" stroke="#4a2a14" stroke-width="0.8" opacity="0.9"/>')
# fence
for (x0, z0, x1, z1, h) in [(-FX, -FZ, FX, -FZ, FENCE_H), (-FX, FZ, FX, FZ, FENCE_H_HOOP), (-FX, -FZ, -FX, FZ, FENCE_H),
                            (FX, -FZ, FX, GATE_Z0, FENCE_H), (FX, GATE_Z1, FX, FZ, FENCE_H)]:
    o.append(line(x0, z0, x1, z1, stroke="#3d4b52", stroke_width=4 if h > 4 else 2.2))
# posts
def posts_on(x0, z0, x1, z1):
    L = math.hypot(x1 - x0, z1 - z0)
    n = max(1, math.ceil(L / POST_MAX - 1e-9))
    return [(x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n) for i in range(n + 1)]
post_list = []
for seg in [(-FX, -FZ, FX, -FZ), (-FX, FZ, FX, FZ), (-FX, -FZ, -FX, FZ), (FX, -FZ, FX, GATE_Z0), (FX, GATE_Z1, FX, FZ)]:
    for p in posts_on(*seg):
        if all(math.hypot(p[0] - q[0], p[1] - q[1]) > 0.05 for q in post_list):
            post_list.append(p)
for p in post_list:
    o.append(rect(p[0] - 0.06, p[1] - 0.06, p[0] + 0.06, p[1] + 0.06, fill="#2b3439"))
spec["fence"]["post_count"] = len(post_list)
# gate leaf + swing
o.append(line(HINGE[0], HINGE[1], HINGE[0] - GATE_W, HINGE[1], stroke="#2f6f73", stroke_width=3))
o.append(f'<path d="M{sx(HINGE[0] - GATE_W):.1f},{sz(HINGE[1]):.1f} A{GATE_W * S:.1f},{GATE_W * S:.1f} 0 0 0 {sx(HINGE[0]):.1f},{sz(GATE_Z0):.1f}" fill="none" stroke="#2f6f73" stroke-width="0.8" stroke-dasharray="3 2"/>')
o.append(line(HINGE[0], GATE_Z0, HINGE[0], GATE_Z1, stroke="#2f6f73", stroke_width=0.8, stroke_dasharray="1 2"))
o.append(text(HINGE[0] + 0.25, ENT_L[1] - 0.15, f"GATE {GATE_W:.2f} m, opens inward", 9, anchor="start", fill="#2f6f73", font_weight="bold"))
o.append(f'<circle cx="{sx(ENT_L[0])}" cy="{sz(ENT_L[1])}" r="3" fill="#2f6f73"/>')
o.append(text(HINGE[0] + 0.25, ENT_L[1] - 0.6, "slot entrance (M4)", 8, anchor="start", fill="#2f6f73"))
# furniture placeholders
rx, rz = RACK["centre"]
o.append(rect(rx - RACK["size"][0] / 2, rz - RACK["size"][1] / 2, rx + RACK["size"][0] / 2, rz + RACK["size"][1] / 2, fill="#e6b64a", stroke="#6b5420"))
o.append(text(rx - 0.4, rz - 0.15, "ball rack", 8, anchor="end"))
for b in BENCHES:
    bx, bz = b["centre"]
    o.append(rect(bx - b["depth"] / 2, bz - b["len"] / 2, bx + b["depth"] / 2, bz + b["len"] / 2, fill="#ffffff", stroke="#a05a2c", stroke_width="1", stroke_dasharray="3 2"))
    o.append(f'<text x="{sx(bx):.1f}" y="{sz(bz):.1f}" font-size="8" text-anchor="middle" transform="rotate(-90 {sx(bx):.1f} {sz(bz):.1f})" fill="#a05a2c">BENCH placeholder</text>')
for lp in LIGHTS:
    x, z = lp["at"]
    o.append(f'<circle cx="{sx(x)}" cy="{sz(z)}" r="{0.15 * S:.1f}" fill="#ffffff" stroke="#a05a2c" stroke-width="1" stroke-dasharray="2 2"/>')
    o.append(text(x + (0.35 if x < 0 else -0.35), z + (0.25 if z < 0 else -0.45), "light post placeholder (agent 3)", 8, anchor="start" if x < 0 else "end", fill="#a05a2c"))
sb = SCOREBOARD
o.append(rect(sb["centre_x"] - sb["w"] / 2, sb["z"] - 0.08, sb["centre_x"] + sb["w"] / 2, sb["z"], fill="#1f2a30"))
o.append(text(sb["centre_x"], sb["z"] - 0.4, "scoreboard (optional) on fence", 8, fill="#1f2a30"))
o.append(rect(SIGN["outside_gate_at"][0], SIGN["outside_gate_at"][1] - SIGN["w"] / 2, SIGN["outside_gate_at"][0] + 0.06, SIGN["outside_gate_at"][1] + SIGN["w"] / 2, fill="#e0a04a"))
# spots
for k, (x, z) in spots.items():
    col = "#1d5fa8" if "AroundWorld" in k else ("#7a2f8f" if ("Long" in k or "Corner" in k) else "#2f7d3a")
    o.append(f'<circle cx="{sx(x):.1f}" cy="{sz(z):.1f}" r="{0.3 * S:.1f}" fill="{col}" fill-opacity="0.25" stroke="{col}" stroke-width="1"/>')
    lab = k.replace("Spot_AroundWorld_", "W").replace("Spot_", "").replace("FreeThrow", "FT").replace("Long_", "L-").replace("Corner_", "C-").replace("Bank_", "B-")
    lab = lab.replace("Left", "l").replace("Right", "r").replace("Top", "t")
    o.append(text(x, z - 0.08, lab, 8, fill=col, font_weight="bold"))
# player start arrow and interaction
ps = spots["Spot_FreeThrow"]
o.append(line(ps[0] + 0.6, ps[1] - 0.35, ps[0] + 0.6, ps[1] + 0.55, stroke="#2f7d3a", stroke_width=1.5, marker_end="url(#ar)"))
o.append(text(ps[0] + 0.75, ps[1] - 0.6, "player start", 8, anchor="start", fill="#2f7d3a"))
ip = spec["anchors_local"]["Interact_StandPoint"]
o.append(f'<circle cx="{sx(ip[0])}" cy="{sz(ip[2])}" r="{0.3 * S:.1f}" fill="none" stroke="#b4462a" stroke-width="1.3"/>')
o.append(line(ip[0], ip[2], ip[0] + 0.45, ip[2], stroke="#b4462a", stroke_width=1.3, marker_end="url(#ar)"))
o.append(text(ip[0] - 0.1, ip[2] - 0.62, "press E here", 8, fill="#b4462a"))
# dimensions
o.append(dim(-HALF_X, -HALF_Z, HALF_X, -HALF_Z, f"slot {L_LONG:.2f} m", off=-0.9))
o.append(dim(-COURT_X, COURT_Z0, COURT_X, COURT_Z0, f"court {2 * COURT_X:.1f} m", off=-0.45 + 0.0))
o.append(dim(-HALF_X, -HALF_Z, -HALF_X, HALF_Z, f"slot {L_SHORT:.2f} m", off=-0.8, vertical=True))
o.append(dim(COURT_X, COURT_Z0, COURT_X, COURT_Z1, f"court {COURT_Z1 - COURT_Z0:.1f} m", off=0.45 + 0.0, vertical=True))
o.append(dim(-COURT_X, 0.3, -FX, 0.3, f"{FX - COURT_X:.1f}"))
o.append(dim(0.9, HOOP_Z, 0.9, HOOP_Z - ARC_R, f"R {ARC_R:.2f}", vertical=True, off=0.0))
o.append(dim(-2.9, BASE_IN, -2.9, FT_LINE_Z, f"{KEY_L:.1f}", vertical=True))
o.append(dim(-KEY_W / 2, FT_LINE_Z - 0.35, KEY_W / 2, FT_LINE_Z - 0.35, f"key {KEY_W:.1f}"))
# north arrow (world north in slot frame)
na = math.radians(YAW_DEG)
ax0, az0 = 12.8, 7.6
o.append(line(ax0, az0, ax0 + 1.4 * math.sin(-na), az0 + 1.4 * math.cos(-na), stroke="#111", stroke_width=1.5, marker_end="url(#ar)"))
o.append(text(ax0 + 1.75 * math.sin(-na), az0 + 1.75 * math.cos(-na), "N (world)", 9))
o.append(line(ax0 - 1.2, az0 - 1.4, ax0 + 0.0, az0 - 1.4, stroke="#111", stroke_width=1.2, marker_end="url(#ar)"))
o.append(text(ax0 - 0.6, az0 - 1.85, "+X gate", 8))
# scale bar
o.append(rect(-14.5, -9.6, -9.5, -9.45, fill="#111"))
for i in range(6):
    o.append(line(-14.5 + i, -9.6, -14.5 + i, -9.3, stroke="#111", stroke_width=1))
o.append(text(-12.0, -9.15, "5 m", 9))
# legend
LX = sx(VX1) + 18
leg = [
    ("#c98f5b", "Court surface 14.0 x 9.3 m, acrylic on concrete, flush with ground"),
    ("#a4553b", "Painted key 4.9 x 5.8 m (FIBA)"),
    ("#d8cdb6", "Run-off and pavement inside the fence"),
    ("#3d4b52", f"Chain-link fence: {FENCE_H} m, {FENCE_H_HOOP} m behind the hoop"),
    ("#2f6f73", "Gate 1.2 m (inward), pole padding to 2 m"),
    ("#e07a2b", "Rim 0.45 m ID at 3.05 m; ball 0.24 m to scale"),
    ("#e6b64a", "Ball rack = ball return + interaction"),
    ("#ffffff", "PLACEHOLDER (benches; light posts are agent 3's)"),
    ("#1d5fa8", "W1-W7: around-the-world spots (4.6 m)"),
    ("#7a2f8f", "Long and corner spots (beyond the line)"),
    ("#2f7d3a", "FT = player start; B = bank-shot spots"),
    ("#ece6da", "Neighbouring slots (M4, unchanged)"),
    ("#d9d2c4", "Lanes (G3a, unchanged)"),
]
y = MT + 4
o.append(f'<text x="{LX}" y="{y}" font-size="12" font-weight="bold">Legend</text>')
for col, lab in leg:
    y += 20
    o.append(f'<rect x="{LX}" y="{y - 10}" width="14" height="12" fill="{col}" stroke="#555" stroke-width="0.6"/>')
    o.append(f'<text x="{LX + 20}" y="{y}" font-size="9.5">{lab}</text>')
y += 30
facts = [
    f"Slot centre {CX:.3f}, {CZ:.3f}; yaw {YAW_DEG:.3f} deg",
    f"Hoop centre world {spec['hoop']['hoop_centre_world'][0]:.2f}, {spec['hoop']['hoop_centre_world'][2]:.2f}",
    f"Board face {BASE_IN - BOARD_FACE_Z:.2f} m in from baseline",
    f"Rim centre {HOOP_FROM_BASE} m in from baseline",
    f"Arc top to court edge {(HOOP_Z - ARC_R) - COURT_Z0:.2f} m",
    f"Pole pad to baseline {pad_front - COURT_Z1:.2f} m",
    f"Run-off: sides {FX - COURT_X:.1f} m, south {FZ + COURT_Z0:.1f} m",
    f"Playing area {2 * COURT_X * (COURT_Z1 - COURT_Z0):.1f} m2; inside fence {4 * FX * FZ:.1f} m2",
    f"Seats: 2 benches x 3 = 6 spectators",
    f"Checks: {sum(1 for c in checks if c[0] == 'PASS')}/{len(checks)} pass (PLANS/checks.txt)",
]
o.append(f'<text x="{LX}" y="{y}" font-size="12" font-weight="bold">Key numbers</text>')
for f_ in facts:
    y += 16
    o.append(f'<text x="{LX}" y="{y}" font-size="9.5">{f_}</text>')
o.append("</svg>")
with open(os.path.join(OUT, "court_plan.svg"), "w") as f:
    f.write("\n".join(o))

# ---------------------------------------------------------------- SVG hoop elevation (side view, looking west: +Z to the right)
E = 80.0
EW, EH = 900, 520
gy = 470


def ex(z):
    return 60 + (z + 2.2) * E


def ey(y):
    return gy - y * E


e = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{EW}" height="{EH}" viewBox="0 0 {EW} {EH}" font-family="DejaVu Sans, Arial, sans-serif">',
     '<defs><marker id="ar" viewBox="0 0 10 10" refX="5" refY="5" markerWidth="5" markerHeight="5" orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" fill="#333"/></marker></defs>',
     '<rect width="100%" height="100%" fill="#fbf8f2"/>',
     '<text x="20" y="26" font-size="16" font-weight="bold">Hoop side elevation (1 m = 80 px), looking west; the court is to the left</text>',
     f'<line x1="20" y1="{gy}" x2="{EW - 20}" y2="{gy}" stroke="#555" stroke-width="2"/>']
# baseline mark
e.append(f'<line x1="{ex(COURT_Z1)}" y1="{gy}" x2="{ex(COURT_Z1)}" y2="{gy + 12}" stroke="#333"/><text x="{ex(COURT_Z1)}" y="{gy + 26}" font-size="10" text-anchor="middle">baseline</text>')
e.append(f'<line x1="{ex(FZ)}" y1="{gy}" x2="{ex(FZ)}" y2="{ey(FENCE_H_HOOP)}" stroke="#3d4b52" stroke-width="3"/><text x="{ex(FZ) + 6}" y="{ey(FENCE_H_HOOP) + 12}" font-size="10">north fence {FENCE_H_HOOP} m</text>')
# pole + pad
e.append(f'<rect x="{ex(POLE_Z - POLE_SEC / 2)}" y="{ey(4.10)}" width="{POLE_SEC * E}" height="{4.10 * E}" fill="#6b6f72"/>')
e.append(f'<rect x="{ex(POLE_Z - POLE_SEC / 2 - PAD_T)}" y="{ey(PAD_H)}" width="{(POLE_SEC + 2 * PAD_T) * E}" height="{PAD_H * E}" fill="#2f6f73" opacity="0.85"/>')
# arm (two members)
for yy in (3.15, 3.75):
    e.append(f'<line x1="{ex(POLE_Z)}" y1="{ey(yy)}" x2="{ex(BOARD_FACE_Z + BOARD_T)}" y2="{ey(yy)}" stroke="#6b6f72" stroke-width="7"/>')
e.append(f'<line x1="{ex(POLE_Z)}" y1="{ey(3.95)}" x2="{ex(BOARD_FACE_Z + 0.5)}" y2="{ey(3.15)}" stroke="#6b6f72" stroke-width="4"/>')
# board
e.append(f'<rect x="{ex(BOARD_FACE_Z)}" y="{ey(BOARD_BOTTOM + BOARD_H)}" width="{max(BOARD_T * E, 3)}" height="{BOARD_H * E}" fill="#3b3f44"/>')
# rim + net
e.append(f'<line x1="{ex(BOARD_FACE_Z)}" y1="{ey(RIM_TOP - 0.01)}" x2="{ex(HOOP_Z + RIM_ID / 2 + RIM_ROD)}" y2="{ey(RIM_TOP - 0.01)}" stroke="#e07a2b" stroke-width="3"/>')
e.append(f'<line x1="{ex(HOOP_Z - RIM_ID / 2 - RIM_ROD)}" y1="{ey(RIM_TOP - 0.01)}" x2="{ex(HOOP_Z - RIM_ID / 2)}" y2="{ey(RIM_TOP - 0.01)}" stroke="#e07a2b" stroke-width="3"/>')
e.append(f'<path d="M{ex(HOOP_Z - RIM_ID / 2)},{ey(RIM_TOP)} L{ex(HOOP_Z - 0.15)},{ey(RIM_TOP - NET_LEN)} L{ex(HOOP_Z + 0.15)},{ey(RIM_TOP - NET_LEN)} L{ex(HOOP_Z + RIM_ID / 2)},{ey(RIM_TOP)}" fill="none" stroke="#bbb" stroke-width="1.5" stroke-dasharray="3 2"/>')
# score triggers
TOP = (0.215, RIM_TOP + 0.01, RIM_TOP + 0.20)
BOT = (0.16, RIM_TOP - 0.36, RIM_TOP - 0.22)
for (r, y0, y1, col, lab) in [(TOP[0], TOP[1], TOP[2], "#2f7d3a", "Trigger_ScoreTop (entry)"), (BOT[0], BOT[1], BOT[2], "#1d5fa8", "Trigger_ScoreBottom (exit, moving down)")]:
    e.append(f'<rect x="{ex(HOOP_Z - r)}" y="{ey(y1)}" width="{2 * r * E}" height="{(y1 - y0) * E}" fill="{col}" fill-opacity="0.25" stroke="{col}"/>')
    e.append(f'<text x="{ex(HOOP_Z - 0.9)}" y="{ey((y0 + y1) / 2) + 4}" font-size="10" text-anchor="end" fill="{col}">{lab}</text>')
    e.append(f'<line x1="{ex(HOOP_Z - 0.88)}" y1="{ey((y0 + y1) / 2)}" x2="{ex(HOOP_Z - r)}" y2="{ey((y0 + y1) / 2)}" stroke="{col}" stroke-width="0.7"/>')
# ball above rim, to scale
e.append(f'<circle cx="{ex(HOOP_Z)}" cy="{ey(RIM_TOP + 0.55)}" r="{BALL_D / 2 * E}" fill="#d0662e" stroke="#4a2a14"/>')
e.append(f'<line x1="{ex(HOOP_Z)}" y1="{ey(RIM_TOP + 0.40)}" x2="{ex(HOOP_Z)}" y2="{ey(RIM_TOP + 0.24)}" stroke="#333" marker-end="url(#ar)"/>')
# person 1.75 m at the FT spot distance
pz = spots["Spot_FreeThrow"][1]
if ex(pz) > 20:
    px = ex(pz)
    e.append(f'<rect x="{px - 10}" y="{ey(1.45)}" width="20" height="{1.45 * E - 0.0}" rx="8" fill="#8a7a66"/><circle cx="{px}" cy="{ey(1.62)}" r="11" fill="#8a7a66"/>')
    e.append(f'<text x="{px}" y="{gy + 26}" font-size="10" text-anchor="middle">1.75 m person at the FT spot</text>')
# dims
def vdim(z, y0, y1, label):
    return (f'<line x1="{ex(z)}" y1="{ey(y0)}" x2="{ex(z)}" y2="{ey(y1)}" stroke="#333" marker-start="url(#ar)" marker-end="url(#ar)"/>'
            f'<text x="{ex(z) + 5}" y="{ey((y0 + y1) / 2)}" font-size="10">{label}</text>')
e.append(vdim(HOOP_Z - 0.55, 0, RIM_TOP, "rim top 3.05 m"))
e.append(vdim(BOARD_FACE_Z - 0.12, BOARD_BOTTOM, BOARD_BOTTOM + BOARD_H, "board 1.05 m"))
e.append(vdim(BOARD_FACE_Z + 0.95, 0, BOARD_BOTTOM, "board bottom 2.90 m"))
e.append(vdim(POLE_Z + 0.35, 0, PAD_H, "pad 2.0 m"))
e.append(f'<line x1="{ex(BOARD_FACE_Z)}" y1="{ey(2.55)}" x2="{ex(COURT_Z1)}" y2="{ey(2.55)}" stroke="#333" marker-start="url(#ar)" marker-end="url(#ar)"/><text x="{(ex(BOARD_FACE_Z) + ex(COURT_Z1)) / 2}" y="{ey(2.55) - 4}" font-size="10" text-anchor="middle">1.20</text>')
e.append(f'<line x1="{ex(BOARD_FACE_Z)}" y1="{ey(4.25)}" x2="{ex(POLE_Z)}" y2="{ey(4.25)}" stroke="#333" marker-start="url(#ar)" marker-end="url(#ar)"/><text x="{(ex(BOARD_FACE_Z) + ex(POLE_Z)) / 2}" y="{ey(4.25) - 4}" font-size="10" text-anchor="middle">overhang {POLE_Z - BOARD_FACE_Z:.2f} m</text>')
e.append(f'<text x="20" y="{EH - 12}" font-size="10">Rim ID 0.45 m, rod 20 mm, 0.15 m from the board; ball 0.24 m (size 7). A score = the ball centre enters the top trigger from above, then the bottom trigger moving down, within 1.0 s.</text>')
e.append("</svg>")
with open(os.path.join(OUT, "hoop_elevation.svg"), "w") as f:
    f.write("\n".join(e))
spec["hoop"]["score_triggers"] = {
    "Trigger_ScoreTop": {"radius": TOP[0], "y_range": [round(TOP[1], 3), round(TOP[2], 3)]},
    "Trigger_ScoreBottom": {"radius": BOT[0], "y_range": [round(BOT[1], 3), round(BOT[2], 3)]},
}
with open(os.path.join(OUT, "court_spec.json"), "w") as f:
    json.dump(spec, f, indent=1)
print(f"slot {L_LONG:.3f} x {L_SHORT:.3f} m, yaw {YAW_DEG:.3f}; walk {walk['total_m']} m; "
      f"{sum(1 for c in checks if c[0] == 'PASS')}/{len(checks)} checks pass")
