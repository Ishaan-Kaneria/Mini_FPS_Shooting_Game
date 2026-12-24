"""Common arcade cabinet frame VAW-1: the measured specification as data (agent 8, checkpoint 1). No Blender.

Frame: pivot at the floor centre of the body footprint, width on x, back toward +y, front (player side) toward -y,
z up, metres (the interior-library convention in BuildingApproval/CONVENTIONS.md).
The side profile is given as (d, h): d = distance back from the control-panel lip, h = height. y = d - FRONT_Y.
"""
import math

WIDTH, DEPTH, HEIGHT = 0.70, 0.85, 1.80
FRONT_Y = 0.425                     # d = y + FRONT_Y (the lip is at y = -0.425)

PROFILE = [  # side panel outline, front lip at d = 0
    (0.18, 0.00), (0.85, 0.00), (0.85, 1.80), (0.26, 1.80), (0.26, 1.60), (0.42, 1.56), (0.42, 1.52),
    (0.35, 1.18), (0.33, 1.10), (0.30, 1.02), (0.02, 0.96), (0.00, 0.94), (0.00, 0.86), (0.15, 0.82),
    (0.15, 0.08), (0.18, 0.08),
]
SCREEN_EDGE = ((0.42, 1.52), (0.35, 1.18))           # visible glass, top to bottom
SCREEN_SIZE = (0.62, 0.35)                            # visible 16:9 area (about 28 inch)
SCREEN_TILT_DEG = math.degrees(math.atan2(0.42 - 0.35, 1.52 - 1.18))
MARQUEE_FACE = ((0.26, 1.80), (0.26, 1.60))

ANCHORS = {  # name: (x, y, z); facing is +y (toward the cabinet) unless noted in CABINET_SPEC.md
    "ANCHOR_Stand": (0.0, -0.875, 0.0),
    "ANCHOR_Camera": (0.0, -0.800, 1.48),
    "ANCHOR_ScreenCentre": (0.0, -0.040, 1.35),
    "ANCHOR_Interact": (0.0, -0.265, 0.98),
    "ANCHOR_Payment": (0.27, -0.300, 1.05),
    "ANCHOR_TokenSlot": (0.0, -0.280, 0.58),
    "ANCHOR_Speaker": (0.0, -0.010, 1.55),
}

SOCKETS = {  # interchangeable part mounts (empties); parts are authored at the socket's origin
    "SOCKET_Marquee": (0.0, -0.165, 1.70),
    "SOCKET_Bezel": (0.0, -0.040, 1.35),
    "SOCKET_ControlModule": (0.0, -0.285, 0.99),
    "SOCKET_SideArt_L": (-0.351, 0.0, 0.90),
    "SOCKET_SideArt_R": (0.351, 0.0, 0.90),
    "SOCKET_Payment": (0.27, -0.300, 1.00),
}

TRIANGLES = {  # budget per part, LOD0 / LOD1 / LOD2
    "frame (sides, back, top, plinth, panel deck, bezel, marquee box)": (760, 300, 48),
    "control module CTRL_Stick6 (stick 100, 6 buttons x 28)": (270, 60, 0),
    "payment terminal (tap/QR pad + token slot plate)": (90, 24, 0),
    "emissive strips (2 edge strips, lip strip, marquee face)": (48, 24, 8),
    "screen (separate mesh, flat quad)": (2, 2, 2),
    "side art / T-molding (atlas, no extra geometry beyond the frame)": (60, 12, 0),
}
TRIANGLE_CAPS = {"LOD0": 1500, "LOD1": 450, "LOD2": 60}
MODULE_EXTRA = {"CTRL_Wheel (racing)": (420, 120, 0), "CTRL_Stick2 (puzzle)": (156, 40, 0)}
LOD_DISTANCES_M = {"LOD0": "0-6", "LOD1": "6-15", "LOD2": "15-40", "culled": "over 40 (or outside the room)"}

MATERIALS = {
    "M_Arcade_Body": "lit, shared 512 atlas (base colour + mask: metal, roughness, dust/wear); per-instance accent and wear",
    "M_Arcade_Emissive": "same atlas, emission region; per-instance colour and intensity (day low, night high)",
    "M_Arcade_Screen": "unlit; idle = attract tile from a 512 screen atlas (UV rect per instance); playing = the one "
                       "shared game texture",
}

VARIANTS = [
    dict(id="cab.sannata", title="SANNATA", atlas_row=0, genre="zombie survival, top-down, hunted by sound",
         controls="stick + 6 buttons (CTRL_Stick6)", side_art="night chowk lamp and sound rings, indigo",
         bezel="graphite", marquee="#2f3a5c", ink="#f0c27a", accent="#e3a14a", emblem="lamp-rings"),
    dict(id="cab.dhool-dash", title="DHOOL DASH", atlas_row=1, genre="racing on a dusty road, top-down",
         controls="wheel module + 2 buttons (CTRL_Wheel)", side_art="ochre road chevrons and dust bands",
         bezel="warm grey", marquee="#c9933f", ink="#2b2723", accent="#2a9d8f", emblem="chevrons"),
    dict(id="cab.rangoli-link", title="RANGOLI LINK", atlas_row=2, genre="puzzle: link dots into rangoli patterns",
         controls="stick + 2 buttons (CTRL_Stick2)", side_art="dot-grid rangoli, teal and rose",
         bezel="teal", marquee="#2a7f76", ink="#f6efe2", accent="#b5546a", emblem="dot-grid"),
    dict(id="cab.agla-khel", title="AGLA KHEL", atlas_row=3, genre="future original games (blank attract)",
         controls="stick + 6 buttons (CTRL_Stick6)", side_art="plain Lattoo club logo",
         bezel="graphite", marquee="#5d5750", ink="#e39a2d", accent="#e39a2d", emblem="lattoo"),
]

if __name__ == "__main__":
    lod = [sum(v[i] for v in TRIANGLES.values()) for i in range(3)]
    print("LOD0/1/2 with CTRL_Stick6:", lod, "caps", TRIANGLE_CAPS)
    print("screen tilt", round(SCREEN_TILT_DEG, 1))
    cam, scr = ANCHORS["ANCHOR_Camera"], ANCHORS["ANCHOR_ScreenCentre"]
    print("sight pitch down", round(math.degrees(math.atan2(cam[2] - scr[2], scr[1] - cam[1])), 1), "deg, distance",
          round(math.dist(cam, scr), 2), "m")
