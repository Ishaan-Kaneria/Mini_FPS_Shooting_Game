"""Provisional measured plans for the three candidate sites (agent 8, checkpoint 1). Data only, no Blender.

Units: metres. Each plan uses its plot's own frame:
  B (SLT-001631): x across the 12 m lane frontage, 0 at the plot's north corner (-4235.086, 1377.268), increasing south
     toward (-4237.494, 1365.512); y into the plot, 0 on the lane edge, 18 at the rear. Seen from the lane, x runs left to
     right. The slot entrance (-4235.879, 1373.398) is at x = 3.95.
  A (SLT-000054): the D Shop-House frame of BuildingApproval/KesarBuildingSet_v1/D_ShopHouse/PLANS/layout.json
     (x -3..3 across the front, y 0..16 from the bazaar footway); only the room uses change.
  C (SLT-000011): x 0..50 along Vav Road from the west corner (-4588, 1474), y 0..45 north into the plot.
Rects are [x0, y0, x1, y1]. "face" on a cabinet is the direction its player stands (+x, -x, +y, -y).
"""

WALL = 0.23      # outer wall, as the Kesar set
PART = 0.10      # partition

CAB_W, CAB_D, STAND_D, PITCH = 0.70, 0.85, 0.90, 0.78

def cab_row(x0, x1, y_start, n, face):
    """n cabinets on a row along y, body between x0 and x1, facing +x or -x."""
    out = []
    for i in range(n):
        y = round(y_start + i * PITCH, 3)
        body = [x0, y, x1, y + CAB_W]
        if face == "+x":
            stand = [x1, y, x1 + STAND_D, y + CAB_W]
        else:
            stand = [x0 - STAND_D, y, x0, y + CAB_W]
        out.append(dict(body=body, stand=stand, face=face))
    return out

PLAN_B = dict(
    slot="SLT-001631", size=[12.0, 18.0], storeys=1, floor_to_roof_m=4.2, plinth_m=0.15, parapet_m=1.15,
    height_total_m=5.5, height_limit_proposed_m=6.0,
    entrance_x=3.95,
    zones=[
        ("Otla, steps and ramp (outside)", [0.0, 0.0, 12.0, 1.2], "out"),
        ("Entry, waiting", [WALL, 1.2 + WALL, 8.9, 5.2], "public"),
        ("Reception + refreshment (staff side)", [8.9, 1.2 + WALL, 12 - WALL, 6.2], "staff"),
        ("Arcade hall", [WALL, 5.2, 12 - WALL, 12.0], "public"),
        ("Gaming-desk bay", [5.6, 12.1, 12 - WALL, 18 - WALL], "public"),
        ("Corridor to emergency exit", [WALL, 12.1, 5.5, 13.2], "public"),
        ("WC lobby + basin", [2.3, 13.3, 3.5, 18 - WALL], "public"),
        ("Electrical and equipment", [WALL, 13.3, 2.2, 15.4], "service"),
        ("WC (accessible)", [WALL, 15.5, 2.2, 18 - WALL], "wet"),
        ("Store and cleaning", [3.6, 13.3, 5.5, 15.4], "service"),
        ("WC", [3.6, 15.5, 5.5, 18 - WALL], "wet"),
    ],
    # partitions as [x0, y0, x1, y1] thin rects; openings are gaps left in them
    partitions=[
        ([WALL, 12.0, 3.6, 12.1], "full"), ([5.0, 12.0, 5.6, 12.1], "full"),      # hall | corridor, opening x 3.6..5.0
        ([5.5, 12.0, 5.6, 18 - WALL], "full"),                                    # services | desk bay
        ([5.6, 12.0, 6.0, 12.1], "half"), ([8.0, 12.0, 12 - WALL, 12.1], "half"),  # hall | desk bay, opening 6.0..8.0
        ([WALL, 13.2, 0.8, 13.3], "full"), ([1.6, 13.2, 2.3, 13.3], "full"),       # electrical door x 0.8..1.6
        ([3.5, 13.2, 4.2, 13.3], "full"), ([5.0, 13.2, 5.5, 13.3], "full"),        # store door x 4.2..5.0
        ([2.2, 13.3, 2.3, 16.2], "full"), ([2.2, 17.1, 2.3, 18 - WALL], "full"),   # accessible WC door y 16.2..17.1
        ([3.5, 13.3, 3.6, 16.2], "full"), ([3.5, 17.0, 3.6, 18 - WALL], "full"),   # WC door y 16.2..17.0
        ([WALL, 15.4, 2.2, 15.5], "full"), ([3.6, 15.4, 5.5, 15.5], "full"),
    ],
    doors=[
        dict(name="Main entrance, glazed pair 2 x 0.75, opens out onto the otla", at=[3.2, 1.2, 4.7, 1.2], swing="out",
             leaves=[0.75, 0.75], normally_shut=False),
        dict(name="Emergency exit 1.0, push bar, opens out to the 3.3 m strip north", at=[0.0, 12.15, 0.0, 13.15],
             swing="out-left", leaves=[1.0], normally_shut=True),
        dict(name="Electrical 0.8 (staff key)", at=[0.8, 13.25, 1.6, 13.25], swing="in", leaves=[0.8], normally_shut=True),
        dict(name="Store 0.8", at=[4.2, 13.25, 5.0, 13.25], swing="in", leaves=[0.8], normally_shut=False),
        dict(name="WC (accessible) 0.9", at=[2.25, 16.2, 2.25, 17.1], swing="in", leaves=[0.9], normally_shut=False),
        dict(name="WC 0.8", at=[3.55, 16.2, 3.55, 17.0], swing="in", leaves=[0.8], normally_shut=False),
    ],
    openings=[("hall to corridor 1.4", [3.6, 12.05, 5.0, 12.05]), ("hall to desk bay 2.0", [6.0, 12.05, 8.0, 12.05]),
              ("counter flap 0.87", [8.9, 1.43, 8.9, 2.3])],
    windows=[("shop window, decal 'LATTOO GAME CLUB'", [5.0, 1.2, 8.6, 1.2]),
             ("high louvres 2.9-3.5 m (north wall)", [0.0, 5.6, 0.0, 11.6]),
             ("high louvres (south wall)", [12.0, 6.6, 12.0, 11.6])],
    cabinets=cab_row(WALL, WALL + CAB_D, 5.5, 6, "+x")
             + cab_row(4.5, 4.5 + CAB_D, 7.2, 2, "-x")
             + cab_row(4.5 + CAB_D, 4.5 + 2 * CAB_D, 7.2, 2, "+x"),
    furniture=[
        ("Bench 3.0", [WALL, 1.9, WALL + 0.5, 4.9]),
        ("Bench 3.0", [5.2, 1.2 + WALL, 8.2, 1.93]),
        ("Counter", [8.9, 2.3, 9.6, 5.6]), ("Counter return", [8.9, 5.6, 12 - WALL, 6.2]),
        ("Chai + snacks back counter", [11.17, 2.4, 12 - WALL, 5.6]),
        ("Drinks fridge (storage)", [11.07, 1.5, 12 - WALL, 2.3]),
        ("Spectator bench", [11.27, 7.2, 12 - WALL, 10.2]),
        ("Desk", [6.1, 17.07, 7.3, 18 - WALL]), ("Desk", [7.5, 17.07, 8.7, 18 - WALL]), ("Desk", [8.9, 17.07, 10.1, 18 - WALL]),
        ("Desk", [11.07, 12.6, 12 - WALL, 13.8]), ("Desk", [11.07, 14.0, 12 - WALL, 15.2]),
        ("Desk", [11.07, 15.4, 12 - WALL, 16.6]),
        ("Chair", [6.45, 16.4, 6.95, 16.9]), ("Chair", [7.85, 16.4, 8.35, 16.9]), ("Chair", [9.25, 16.4, 9.75, 16.9]),
        ("Chair", [10.4, 12.95, 10.9, 13.45]), ("Chair", [10.4, 14.35, 10.9, 14.85]), ("Chair", [10.4, 15.75, 10.9, 16.25]),
        ("Distribution board + inverter", [WALL, 13.4, WALL + 0.35, 14.6]),
        ("Network + spares rack", [1.6, 14.8, 2.1, 15.3]),
        ("Shelving", [5.1, 13.4, 5.45, 15.3]),
        ("Basin", [2.4, 17.25, 3.4, 18 - WALL]),
        ("Toilet", [0.9, 16.9, 1.5, 17.7]), ("Toilet", [4.25, 16.9, 4.85, 17.7]),
    ],
    stools=[(8.5, 3.1), (8.5, 4.3)],
    fans=[(3.0, 8.6), (8.6, 8.9), (8.6, 14.9)],
    roof_vents=[(5.8, 10.6), (8.6, 15.0)],
    ac_indoor=[("split AC (outdoor unit on the roof)", [11.6, 10.6, 12 - WALL, 11.6]),
               ("split AC", [11.6, 16.8, 12 - WALL, 17.7])],
    sign=("Backlit fascia 'LATTOO GAME CLUB', 6.0 x 0.6 m, saffron + teal edge strip", [3.0, 1.0, 9.0, 1.2]),
)

PLAN_A = dict(
    slot="SLT-000054", shell="design.D_ShopHouse (D Shop-House), only room uses change", size=[6.0, 16.0],
    zones=[
        ("Front steps", [-3.0, 0.0, 3.0, 0.8], "out"), ("Otla", [-3.0, 0.8, 3.0, 1.8], "out"),
        ("Arcade room (was shop)", [-3.0, 1.8, 0.6, 8.6], "public"),
        ("Home hall (owner)", [0.6, 1.8, 3.0, 3.0], "private"),
        ("Stair (home)", [0.6, 3.0, 3.0, 6.6], "private"),
        ("WC (shop)", [0.6, 6.6, 3.0, 8.6], "wet"),
        ("Refreshment nook", [-3.0, 8.6, 0.6, 11.0], "staff"),
        ("Electrical + store", [0.6, 8.6, 3.0, 11.0], "service"),
        ("Rear yard (exit route)", [-3.0, 11.0, 3.0, 16.0], "out"),
    ],
    cabinets=cab_row(-3.0, -3.0 + CAB_D, 2.9, 4, "+x"),
    furniture=[("Reception counter", [-0.9, 6.6, 0.5, 7.2]), ("Bench", [-0.1, 2.1, 0.5, 4.6]),
               ("Fridge (storage)", [-2.9, 10.3, -2.2, 10.95]), ("Chai counter", [-2.1, 10.35, -0.2, 10.95]),
               ("Distribution board", [2.5, 8.7, 2.9, 9.8])],
    notes=["Shutter opening x -2.4..0.0 stays the club's front; the home door x 1.8 stays the owner's.",
           "Emergency exit: shop door at y 8.6 -> store -> back door y 11.0 -> rear yard -> back-lane gate.",
           "First floor as a desk room would share the home stair: it breaks the D type's rule that shop and home "
           "never share a room, so it is left out."],
)

PLAN_C = dict(
    slot="SLT-000011", size=[50.0, 45.0],
    zones=[
        ("Electrical + plant", [0, 0, 6, 6], "service"), ("Waiting", [6, 0, 18, 6], "public"),
        ("Reception (old ticket hall)", [18, 0, 32, 6], "public"), ("Refreshment (old canteen)", [32, 0, 44, 6], "staff"),
        ("Toilets", [44, 0, 50, 6], "wet"),
        ("Arcade hall (old foyer), up to 24 cabinets", [4, 6, 46, 14], "public"),
        ("Side exit passage W", [0, 6, 4, 14], "out"), ("Side exit passage E", [46, 6, 50, 14], "out"),
        ("Auditorium: kept as the ruin, sealed and fenced inside (future cinema or events)", [0, 14, 50, 45], "ruin"),
    ],
    notes=["Gaming desks on the old balcony above the foyer (upper level over the hall, y 6..14).",
           "Entrance at the slot's single entrance, x = 25 on Vav Road."],
)

# ---------------------------------------------------------------- access and parking (site B), world metres (x, z)
# Vav Road (RD-000045, class street) is 12 m between plot fronts: 2.5 m footways each side (g3a sidewalks), so the
# carriageway is z 1464.5..1471.5 and the south kerb is z 1464.5. Proposed bays are data only (a named point, heading
# and a car-length box), like ITEM-005's home bay: no road geometry, plot or id changes.
ACCESS = dict(
    gate=dict(id="GTE-000012", x=-4238.382, z=1443.233, note="pol gate; the 3 m main lane runs south to the club"),
    gate_mouth_x=[-4240.5, -4239.0],          # gap between SLT-000481 and SLT-000482 on Vav Road's south side
    lane_to_door_m=71, gate_to_kerb_m=21,
    doors_south=[(-4251.45, "SLT-000481"), (-4241.45, "SLT-000481"), (-4228.95, "SLT-000482"),
                 (-4221.15, "SLT-000482"), (-4209.45, "SLT-000483")],
    doors_north=[(-4254.65, "SLT-001155"), (-4249.25, "SLT-001155"), (-4236.85, "SLT-001156"),
                 (-4229.05, "SLT-001156"), (-4214.85, "SLT-001157"), (-4207.05, "SLT-001157")],
    zebras=[(-4293.5, "RD-000045:X05"), (-4282.5, "RD-000045:X06"), (-4175.0, "RD-000045:X07")],
    starter_bay=dict(rule="ITEM-005", near=(-4288, 1468), note="south kerb, clear of X05/X06 and the lane mouth"),
    south_kerb_z=1464.5, north_kerb_z=1471.5,
)
PARKING = [
    dict(id="park.club.vav-s1", role="proposed: club visitors' car bay (one car)", side="south kerb",
         box=[-4250.2, 1464.5, -4244.2, 1466.7], heading_deg=90,
         clear_of="lane mouth 3.7 m east; doors of SLT-000481 at -4251.45 (1.25 m) and -4241.45 (2.75 m); "
                  "zebra X06 32 m west; starter bay (ITEM-005, near -4288) about 30 m west",
         walk_to_club_door_m=110),
    dict(id="park.club.vav-s2", role="alternate bay, east of the gate", side="south kerb",
         box=[-4219.9, 1464.5, -4213.9, 1466.7], heading_deg=90,
         clear_of="doors -4221.15 (1.25 m) and -4209.45 (4.45 m); lane mouth 19 m west; zebra X07 39 m east",
         walk_to_club_door_m=125),
    dict(id="park.club.vav-2w", role="two-wheeler and cycle stand (6 places, angled) in the south kerb parking lane, "
         "off the footway (Ishaan 2026-12-24: keep it away from the pedestrian footway)",
         box=[-4237.2, 1464.5, -4233.2, 1466.3], heading_deg=0,
         clear_of="1.3 m east of the lane mouth; door -4228.95 4.2 m east; footway left at full width",
         walk_to_club_door_m=95),
]
