"""Build the Desert Outpost school model and its Blender source file.

Run:
  blender --background --factory-startup --python Tools/blender/make_school.py -- \
    --out Assets/FPSKit_Generated/Town/School

The FBX is a static environment model. Unity assigns the project's URP materials
and colliders after import; scale is authored in metres.
"""
import argparse
import math
import os
import sys

import bpy
from mathutils import Vector


parser = argparse.ArgumentParser()
parser.add_argument("--out", default="Assets/FPSKit_Generated/Town/School")
parser.add_argument("--blend", default="Tools/blender/DesertOutpostSchool.blend")
parser.add_argument("--render", default="")
args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:])
OUT = os.path.abspath(args.out)
BLEND = os.path.abspath(args.blend)
os.makedirs(OUT, exist_ok=True)
os.makedirs(os.path.dirname(BLEND), exist_ok=True)

SCALE = 1.2
HALF_X, HALF_Y = 29.0 * SCALE, 19.0 * SCALE
COURT_X, COURT_Y = 8.5 * SCALE, 5.5 * SCALE
FLOOR_H = 3.8
FLOOR_Z = [0.0, FLOOR_H, FLOOR_H * 2]
WALL_H = 3.65
WALL_T = 0.28
geometry = {}
mats = {}


def material(name, color, roughness=0.75, metallic=0.0, alpha=1.0):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*color, alpha)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (*color, alpha)
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Metallic"].default_value = metallic
    if alpha < 1:
        mat.surface_render_method = "DITHERED"
        shader.inputs["Alpha"].default_value = alpha
    mats[name] = mat
    return mat


PLASTER = material("School_Plaster", (0.66, 0.57, 0.43))
STONE = material("School_Stone", (0.52, 0.47, 0.38))
CONCRETE = material("School_Concrete", (0.36, 0.36, 0.33))
GLASS = material("School_Glass", (0.28, 0.55, 0.61), 0.19, 0.12, 0.43)
FRAME = material("School_Frame", (0.10, 0.16, 0.17), 0.38, 0.48)
WOOD = material("School_Wood", (0.39, 0.24, 0.13), 0.54)
DESK = material("School_Desk", (0.59, 0.43, 0.26), 0.58)
FLOOR = material("School_Floor", (0.52, 0.48, 0.40), 0.68)
BOARD = material("School_Board", (0.11, 0.23, 0.21), 0.52)
WHITE = material("School_Whiteboard", (0.78, 0.77, 0.70), 0.46)
SIGN = material("School_Sign", (0.06, 0.30, 0.30), 0.42, 0.18)
RUBBER = material("School_Court", (0.29, 0.34, 0.30), 0.82)
PAINT = material("School_Marking", (0.81, 0.75, 0.60), 0.72)


def cube(name, group, mat, center, size):
    category = geometry.setdefault(group, {})
    verts, faces, uvs = category.setdefault(mat.name, ([], [], []))
    cx, cy, cz = center
    sx, sy, sz = size
    corners = [
        (-sx / 2, -sy / 2, -sz / 2), (sx / 2, -sy / 2, -sz / 2),
        (sx / 2, sy / 2, -sz / 2), (-sx / 2, sy / 2, -sz / 2),
        (-sx / 2, -sy / 2, sz / 2), (sx / 2, -sy / 2, sz / 2),
        (sx / 2, sy / 2, sz / 2), (-sx / 2, sy / 2, sz / 2),
    ]
    quads = [
        ((0, 3, 2, 1), "xy"), ((4, 5, 6, 7), "xy"),
        ((0, 1, 5, 4), "xz"), ((1, 2, 6, 5), "yz"),
        ((2, 3, 7, 6), "xz"), ((3, 0, 4, 7), "yz"),
    ]
    for indices, plane in quads:
        base = len(verts)
        for i in indices:
            x, y, z = corners[i]
            verts.append((cx + x, cy + y, cz + z))
            uvs.append((x + sx / 2, y + sy / 2) if plane == "xy" else
                       (x + sx / 2, z + sz / 2) if plane == "xz" else
                       (y + sy / 2, z + sz / 2))
        faces.append((base, base + 1, base + 2, base + 3))


def wall_box(axis, coord, start, end, z0, z1, thickness, mat=PLASTER, group="COLLISION"):
    if end <= start or z1 <= z0:
        return
    if axis == "x":
        center = ((start + end) * 0.5, coord, (z0 + z1) * 0.5)
        size = (end - start, thickness, z1 - z0)
    else:
        center = (coord, (start + end) * 0.5, (z0 + z1) * 0.5)
        size = (thickness, end - start, z1 - z0)
    cube("Wall", group, mat, center, size)


def frame_box(axis, coord, along, z, width, height, depth=0.11):
    if axis == "x":
        center, size = (along, coord, z), (width, depth, height)
    else:
        center, size = (coord, along, z), (depth, width, height)
    cube("WindowFrame", "DETAIL", FRAME, center, size)


def opening_wall(axis, coord, start, end, z0, z1, thickness, openings):
    """Make wall panels around real window/door voids; glass and frames stay separate."""
    cursor = start
    for opening in sorted(openings, key=lambda x: x[0]):
        along, width, sill, head, kind = opening
        left, right = along - width * 0.5, along + width * 0.5
        if left < cursor or right > end:
            continue
        wall_box(axis, coord, cursor, left, z0, z1, thickness)
        if sill > z0:
            wall_box(axis, coord, left, right, z0, sill, thickness)
        if head < z1:
            wall_box(axis, coord, left, right, head, z1, thickness)
        if kind == "window":
            glass_depth = max(0.055, thickness * 0.25)
            if axis == "x":
                center, size = (along, coord, (sill + head) * 0.5), (width - 0.16, glass_depth, head - sill - 0.12)
            else:
                center, size = (coord, along, (sill + head) * 0.5), (glass_depth, width - 0.16, head - sill - 0.12)
            cube("GlazedPane", "GLASS", GLASS, center, size)
            for edge in (-1, 1):
                frame_box(axis, coord, along + edge * (width * 0.5 - 0.055), (sill + head) * 0.5,
                          0.11, head - sill)
            frame_box(axis, coord, along, sill + 0.045, width, 0.09)
            frame_box(axis, coord, along, head - 0.045, width, 0.09)
            frame_box(axis, coord, along, (sill + head) * 0.5, 0.065, head - sill - 0.16)
            cube("WindowSill", "DETAIL", STONE,
                 (along, coord, sill - 0.04) if axis == "x" else (coord, along, sill - 0.04),
                 (width + 0.24, 0.16, 0.12) if axis == "x" else (0.16, width + 0.24, 0.12))
            hood_center = (along, coord, head + 0.18) if axis == "x" else (coord, along, head + 0.18)
            hood_size = (width + 0.35, 0.62, 0.16) if axis == "x" else (0.62, width + 0.35, 0.16)
            cube("SunHood", "DETAIL", CONCRETE, hood_center, hood_size)
        else:
            jamb = 0.12
            wall_box(axis, coord, left, left + jamb, sill, head, thickness, STONE)
            wall_box(axis, coord, right - jamb, right, sill, head, thickness, STONE)
            wall_box(axis, coord, left, right, head - 0.16, head, thickness, STONE)
            if kind == "entry":
                for side in (-1, 1):
                    if axis == "x":
                        pos, size = (along + side * (width * 0.24), coord, z0 + 1.12), (0.07, 0.12, 2.22)
                    else:
                        pos, size = (coord, along + side * (width * 0.24), z0 + 1.12), (0.12, 0.07, 2.22)
                    cube("OpenEntryLeaf", "DETAIL", SIGN, pos, size)
        cursor = right
    wall_box(axis, coord, cursor, end, z0, z1, thickness)


def flat_wall(axis, coord, start, end, z0, z1, thickness, doors=()):
    openings = [(c, w, z0, z0 + h, "door") for c, w, h in doors]
    opening_wall(axis, coord, start, end, z0, z1, thickness, openings)


def room_marker(name, x, y, z):
    obj = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(obj)
    obj.empty_display_type = "SPHERE"
    obj.empty_display_size = 0.25
    obj.location = (x, y, z)


def floor_ring(z):
    slab = 0.28
    zc = z - slab * 0.5
    # North and south bars; the east/west bars close the sides around the courtyard.
    cube("FloorPlate", "COLLISION", FLOOR, (0, (COURT_Y + HALF_Y) * 0.5, zc),
         (HALF_X * 2, HALF_Y - COURT_Y, slab))
    cube("FloorPlate", "COLLISION", FLOOR, (0, -(COURT_Y + HALF_Y) * 0.5, zc),
         (HALF_X * 2, HALF_Y - COURT_Y, slab))
    for sign in (-1, 1):
        x0, x1 = sorted((sign * COURT_X, sign * HALF_X))
        # A stairwell is left open through every slab, with short floor strips on each side.
        hole0, hole1 = (14.2, 22.8) if sign > 0 else (-22.8, -14.2)
        for ya, yb in ((-COURT_Y, -4.8), (4.8, COURT_Y)):
            cube("FloorPlate", "COLLISION", FLOOR, ((x0 + x1) * 0.5, (ya + yb) * 0.5, zc),
                 (x1 - x0, yb - ya, slab))
        for xa, xb in ((x0, min(hole0, x1)), (max(hole1, x0), x1)):
            if xb > xa:
                cube("FloorPlate", "COLLISION", FLOOR, ((xa + xb) * 0.5, 0, zc),
                     (xb - xa, COURT_Y * 2, slab))


def stairs(center_x, direction, floor_index):
    run = 9.3
    n = 24
    tread = run / n
    rise = FLOOR_H / n
    lane_x = center_x
    y_start = -4.65 if direction > 0 else 4.65
    bottom = FLOOR_Z[floor_index]
    low_y, high_y = sorted((y_start, y_start + direction * run))
    low_z = bottom + (FLOOR_H if direction < 0 else 0.0)
    high_z = bottom + (FLOOR_H if direction > 0 else 0.0)
    nav_ramp = geometry.setdefault("COLLISION", {}).setdefault(CONCRETE.name, ([], [], []))
    verts, faces, uvs = nav_ramp
    base = len(verts)
    half_width = 1.25
    thickness = 0.2
    verts.extend([
        (lane_x - half_width, low_y, low_z), (lane_x + half_width, low_y, low_z),
        (lane_x + half_width, high_y, high_z), (lane_x - half_width, high_y, high_z),
        (lane_x - half_width, low_y, low_z - thickness), (lane_x + half_width, low_y, low_z - thickness),
        (lane_x + half_width, high_y, high_z - thickness), (lane_x - half_width, high_y, high_z - thickness),
    ])
    faces.extend((tuple(base + i for i in face) for face in (
        (0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1),
        (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0),
    )))
    uvs.extend([(0.0, 0.0)] * 8)
    for i in range(n):
        y = y_start + direction * tread * (i + 0.5)
        top = bottom + rise * (i + 1)
        cube("StairTread", "COLLISION", CONCRETE, (lane_x, y, top - rise * 0.5), (2.1, tread + 0.02, rise))
        cube("StairNosing", "DETAIL", STONE, (lane_x, y - direction * tread * 0.43, top - 0.02), (2.13, 0.045, 0.045))
    # Handrails and landings remain within the open stairwell.
    for side in (-1, 1):
        cube("StairRail", "DETAIL", FRAME, (lane_x + side * 1.2, 0, bottom + 1.95), (0.08, run, 0.95))
    cube("StairLanding", "COLLISION", FLOOR, (lane_x, y_start + direction * run, bottom + FLOOR_H - 0.12), (2.3, 1.1, 0.24))


def classroom(cx, cy, floor, along_x=True, label="CLASS"):
    z = FLOOR_Z[floor]
    # Four rows of four desks with genuine walking gaps; desks and chairs stay human-scale.
    for row in range(4):
        for col in range(4):
            dx = (col - 1.5) * 1.45
            dy = (row - 1.5) * 1.7
            if not along_x:
                dx, dy = dy, dx
            cube("StudentDesk", "FURNITURE", DESK, (cx + dx, cy + dy, z + 0.77), (0.72, 0.55, 0.08))
            cube("DeskLegs", "FURNITURE", FRAME, (cx + dx, cy + dy, z + 0.39), (0.055, 0.055, 0.72))
            cube("StudentChair", "FURNITURE", WOOD, (cx + dx, cy + dy - 0.48, z + 0.48), (0.42, 0.42, 0.08))
    board_y = cy + (5.0 if cy >= 0 else -5.0)
    cube(label + "_Board", "FURNITURE", BOARD, (cx, board_y, z + 2.05), (3.4, 0.12, 1.05))
    cube("TeacherDesk", "FURNITURE", WOOD, (cx, board_y - (0.75 if cy >= 0 else -0.75), z + 0.78), (1.4, 0.7, 0.1))


def build_building():
    for z in FLOOR_Z:
        floor_ring(z)
        top = z + WALL_H
        # Outer facades with true openings and framed glazing.
        for axis, coord, start, end in (
            ("x", HALF_Y, -HALF_X, HALF_X), ("x", -HALF_Y, -HALF_X, HALF_X),
            ("y", HALF_X, -HALF_Y, HALF_Y), ("y", -HALF_X, -HALF_Y, HALF_Y),
        ):
            window_centers = []
            c = start + 4.2
            while c < end - 2.5:
                if not (z == 0 and axis == "x" and coord > 0 and abs(c) < 3.7):
                    window_centers.append(c)
                c += 8.4
            openings = [(c, 2.55, z + 1.02, z + 2.68, "window") for c in window_centers]
            if z == 0 and axis == "x" and coord > 0:
                openings.append((0.0, 4.6, z, z + 2.55, "entry"))
            if z == 0 and axis == "x" and coord < 0:
                openings.append((0.0, 3.2, z, z + 2.35, "entry"))
            opening_wall(axis, coord, start, end, z, top, WALL_T, openings)

        # Courtyard-facing edge of the ring: corridors are open around all four sides.
        inner_doors_x = [(c, 4.2, 2.25) for c in range(-27, 28, 9)]
        inner_doors_y = [(c, 4.2, 2.25) for c in range(-18, 19, 9)]
        flat_wall("x", COURT_Y, -COURT_X, COURT_X, z, top, 0.20, inner_doors_x)
        flat_wall("x", -COURT_Y, -COURT_X, COURT_X, z, top, 0.20, inner_doors_x)
        flat_wall("y", COURT_X, -COURT_Y, COURT_Y, z, top, 0.20, inner_doors_y)
        flat_wall("y", -COURT_X, -COURT_Y, COURT_Y, z, top, 0.20, inner_doors_y)

        # A second set of room doors faces the inner corridor; divider walls make real classroom bays.
        north_corridor, south_corridor = COURT_Y + 2.9, -(COURT_Y + 2.9)
        east_corridor, west_corridor = COURT_X + 2.9, -(COURT_X + 2.9)
        for corridor_y in (north_corridor, south_corridor):
            centres = [c for c in range(-30, 31, 9)]
            doors = [(c, 4.2, 2.25) for c in centres]
            flat_wall("x", corridor_y, -HALF_X, HALF_X, z, top, 0.18, doors)
            for c in range(-int(HALF_X) + 8, int(HALF_X), 9):
                outer_y = HALF_Y if corridor_y > 0 else -HALF_Y
                door_y = corridor_y + (2.2 if corridor_y > 0 else -2.2)
                opening_wall("y", c, min(corridor_y, outer_y), max(corridor_y, outer_y),
                             z, top, 0.14, [(door_y, 4.2, z, z + 2.25, "door")])
        for corridor_x in (east_corridor, west_corridor):
            centres = [c for c in range(-18, 19, 9)]
            doors = [(c, 4.2, 2.25) for c in centres]
            flat_wall("y", corridor_x, -COURT_Y, COURT_Y, z, top, 0.18, doors)
            for c in (-18, -9, 0, 9, 18):
                wall_box("x", c, min(corridor_x, HALF_X if corridor_x > 0 else -HALF_X),
                         max(corridor_x, HALF_X if corridor_x > 0 else -HALF_X), z, top, 0.14, STONE)

        # An open vestibule continues the main entrance into the school's ring corridor.
        if z == 0:
            cube("EntranceCanopy", "DETAIL", CONCRETE, (0, HALF_Y + 1.0, 3.08), (9.0, 3.6, 0.32))
            cube("EntranceSign", "DETAIL", SIGN, (0, HALF_Y + 0.45, 3.48), (5.8, 0.24, 0.64))
            for x in (-3.7, 3.7):
                cube("EntrancePillar", "COLLISION", STONE, (x, HALF_Y + 1.1, 1.55), (0.38, 0.38, 3.1))

        # Two stairs on opposite wings; each level-to-level flight is 9.3 m long.
        if z < FLOOR_Z[-1]:
            stairs(18.5, 1 if int(z / FLOOR_H) % 2 == 0 else -1, int(z / FLOOR_H))
            stairs(-18.5, -1 if int(z / FLOOR_H) % 2 == 0 else 1, int(z / FLOOR_H))

        # Upper gallery guardrails overlook the central courtyard.
        if z > 0:
            for side in (-1, 1):
                cube("GalleryRail", "DETAIL", FRAME, (0, side * (COURT_Y - 0.12), z + 0.58), (COURT_X * 2 - 0.4, 0.08, 1.1))
                cube("GalleryRail", "DETAIL", FRAME, (side * (COURT_X - 0.12), 0, z + 0.58), (0.08, COURT_Y * 2 - 0.4, 1.1))

        # Room markers are imported as empties for focused reachability checks.
        for i, x in enumerate((-25.0, -15.0, 15.0, 25.0)):
            room_marker(f"SchoolRoom_F{int(z / FLOOR_H)}_N{i}", x, 16.4, z + 0.18)
            room_marker(f"SchoolRoom_F{int(z / FLOOR_H)}_S{i}", x, -16.4, z + 0.18)

    # Sun-shaded, high-entry window bays, parapet and a service roof screened from the street.
    roof = FLOOR_Z[-1] + WALL_H
    for sign in (-1, 1):
        cube("RoofSlab", "COLLISION", CONCRETE, (0, sign * (COURT_Y + HALF_Y) * 0.5, roof + 0.12),
             (HALF_X * 2, HALF_Y - COURT_Y, 0.24))
        cube("RoofSlab", "COLLISION", CONCRETE, (sign * (COURT_X + HALF_X) * 0.5, 0, roof + 0.12),
             (HALF_X - COURT_X, COURT_Y * 2, 0.24))
    for y in (-HALF_Y, HALF_Y):
        cube("RoofParapet", "COLLISION", STONE, (0, y, roof + 0.82), (HALF_X * 2, 0.28, 1.4))
    for x in (-HALF_X, HALF_X):
        cube("RoofParapet", "COLLISION", STONE, (x, 0, roof + 0.82), (0.28, HALF_Y * 2, 1.4))
    cube("SchoolRoomMarker_Roof", "DETAIL", SIGN, (0, 0, roof + 0.4), (0.6, 0.6, 0.6))

    # Classrooms: the normal doors, corridor, furniture lanes and window dimensions remain human-scale.
    for floor in range(3):
        for x in (-25, -15, 15, 25):
            classroom(x, 16.0, floor, True, "NORTH_CLASS")
            classroom(x, -16.0, floor, True, "SOUTH_CLASS")

    # Library shelving and reception give the entry level a recognisable school identity.
    cube("ReceptionDesk", "FURNITURE", WOOD, (0, 15.0, 0.82), (4.2, 1.0, 0.16))
    for x in (-7.0, 7.0):
        for y in (10.0, 14.0, 18.0):
            cube("LibraryShelf", "FURNITURE", WOOD, (x, y, 1.15), (0.35, 3.0, 2.2))
    cube("CourtyardPaving", "SITE", STONE, (0, 0, 0.05), (COURT_X * 2 - 0.5, COURT_Y * 2 - 0.5, 0.1))
    for x in (-6.5, 6.5):
        cube("CourtyardPlanter", "SITE", CONCRETE, (x, 0, 0.32), (1.0, 4.8, 0.55))
        cube("CourtyardBench", "FURNITURE", WOOD, (x * 0.55, -3.4, 0.52), (2.6, 0.55, 0.12))
        for leg in (-1, 1):
            cube("BenchLeg", "FURNITURE", FRAME, (x * 0.55 + leg * 0.95, -3.4, 0.28), (0.12, 0.42, 0.5))

    # A stone plinth and concrete floor bands break up the long classroom facades.
    total_height = FLOOR_Z[-1] + WALL_H
    for y in (-HALF_Y, HALF_Y):
        cube("FacadePlinth", "DETAIL", STONE, (0, y, 0.42), (HALF_X * 2, 0.42, 0.44))
        for floor in (1, 2):
            cube("FacadeBand", "DETAIL", CONCRETE, (0, y, FLOOR_Z[floor] - 0.08), (HALF_X * 2, 0.46, 0.22))
        for x in range(-30, 31, 9):
            cube("FacadePilaster", "DETAIL", STONE, (x, y, total_height * 0.5), (0.3, 0.46, total_height))
    for x in (-HALF_X, HALF_X):
        cube("FacadePlinth", "DETAIL", STONE, (x, 0, 0.42), (0.42, HALF_Y * 2, 0.44))
        for floor in (1, 2):
            cube("FacadeBand", "DETAIL", CONCRETE, (x, 0, FLOOR_Z[floor] - 0.08), (0.46, HALF_Y * 2, 0.22))
        for y in range(-18, 19, 9):
            cube("FacadePilaster", "DETAIL", STONE, (x, y, total_height * 0.5), (0.46, 0.3, total_height))
    for x in (-7.0, 7.0):
        cube("RoofServiceScreen", "COLLISION", STONE, (x, -1.0, total_height + 0.65), (2.8, 3.2, 1.3))
        cube("SolarPanel", "DETAIL", FRAME, (x, -4.0, total_height + 0.55), (2.4, 2.0, 0.12))

    bpy.ops.object.text_add(location=(0, HALF_Y + 0.62, 3.50))
    text = bpy.context.object
    text.name = "School_SignText"
    text.data.body = "SCHOOL"
    text.data.size = 0.92
    text.data.extrude = 0.012
    text.rotation_euler = (math.radians(90), 0, math.radians(180))
    text.data.materials.append(SIGN)
    bpy.ops.object.convert(target="MESH")
    bpy.context.object.name = "School_SignText"


def build_campus():
    # Fenced forecourt and hard court fit the reserved 84 x 129 m town block.
    half_x, half_y = 41.0, 63.0
    for y in (-half_y, half_y):
        for x in range(-39, 40, 4):
            if abs(x) < 4 and y > 0:
                continue
            cube("CampusFencePost", "SITE", FRAME, (x, y, 1.25), (0.14, 0.14, 2.5))
        for z in (0.65, 1.85):
            if y < 0:
                cube("CampusFenceRail", "SITE", FRAME, (0, y, z), (half_x * 2, 0.09, 0.1))
            else:
                rail_length = (half_x * 2 - 8.0) * 0.5
                for side in (-1, 1):
                    x = side * (4.0 + rail_length * 0.5)
                    cube("CampusFenceRail", "SITE", FRAME, (x, y, z), (rail_length, 0.09, 0.1))
    for x in (-half_x, half_x):
        for y in range(-60, 61, 4):
            cube("CampusFencePost", "SITE", FRAME, (x, y, 1.25), (0.14, 0.14, 2.5))
        cube("CampusFenceRail", "SITE", FRAME, (x, 0, 0.65), (0.09, half_y * 2, 0.1))
        cube("CampusFenceRail", "SITE", FRAME, (x, 0, 1.85), (0.09, half_y * 2, 0.1))
    cube("BusDropOffApron", "SITE", CONCRETE, (0, 39, 0.03), (48, 19, 0.12))
    cube("PlayCourt", "SITE", RUBBER, (0, -39, 0.04), (31, 20, 0.14))
    for x in (-15.0, 15.0):
        cube("CourtLine", "SITE", PAINT, (x, -39, 0.125), (0.08, 19.0, 0.02))
    cube("CourtLine", "SITE", PAINT, (0, -39, 0.125), (30.0, 0.08, 0.02))
    entry_walk_start = HALF_Y - 0.5
    entry_walk_end = half_y + 0.5
    cube("SchoolEntryWalk", "SITE", CONCRETE, (0, (entry_walk_start + entry_walk_end) * 0.5, 0.07),
         (8.0, entry_walk_end - entry_walk_start, 0.16))
    for y in (-47.5, -30.5):
        cube("BasketballPole", "SITE", FRAME, (0, y, 1.55), (0.12, 0.12, 3.1))
        cube("BasketballBackboard", "SITE", WHITE, (0, y + (0.45 if y < -39 else -0.45), 2.85), (1.8, 0.12, 1.05))
        cube("BasketballRim", "SITE", SIGN, (0, y + (0.8 if y < -39 else -0.8), 2.55), (0.75, 0.08, 0.08))
    cube("CampusGatePost", "SITE", STONE, (-4.2, half_y, 1.6), (0.6, 0.7, 3.2))
    cube("CampusGatePost", "SITE", STONE, (4.2, half_y, 1.6), (0.6, 0.7, 3.2))
    room_marker("SchoolEntrance", 0.0, HALF_Y + 2.5, 0.15)


def make_group(key, by_material):
    vertices, faces, face_mats, uvs = [], [], [], []
    materials = []
    for material_name, (part_vertices, part_faces, part_uvs) in by_material.items():
        slot = len(materials)
        materials.append(mats[material_name])
        offset = len(vertices)
        vertices.extend(part_vertices)
        faces.extend(tuple(index + offset for index in face) for face in part_faces)
        uvs.extend(part_uvs)
        face_mats.extend([slot] * len(part_faces))
    mesh = bpy.data.meshes.new(f"School_{key}_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.materials.clear()
    for mat in materials:
        mesh.materials.append(mat)
    mesh.update()
    uv_layer = mesh.uv_layers.new(name="UVMap")
    for poly in mesh.polygons:
        poly.material_index = face_mats[poly.index]
        for loop_index in poly.loop_indices:
            uv_layer.data[loop_index].uv = uvs[mesh.loops[loop_index].vertex_index]
    obj = bpy.data.objects.new(f"School_{key}", mesh)
    bpy.context.collection.objects.link(obj)


def make_preview():
    bpy.ops.object.camera_add(location=(98, 125, 112))
    camera = bpy.context.object
    camera.name = "SchoolPreviewCamera"
    target = Vector((0, 0, 6))
    camera.rotation_euler = (target - camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 145
    bpy.context.scene.camera = camera
    bpy.ops.object.light_add(type="AREA", location=(0, -25, 100))
    key = bpy.context.object
    key.name = "SchoolPreviewKey"
    key.data.energy = 18000
    key.data.shape = "DISK"
    key.data.size = 55
    key.rotation_euler = (target - key.location).to_track_quat("-Z", "Y").to_euler()
    world = bpy.context.scene.world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.42, 0.48, 0.52, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.45
    bpy.context.scene.render.engine = "BLENDER_EEVEE"
    bpy.context.scene.render.resolution_x = 1280
    bpy.context.scene.render.resolution_y = 720
    bpy.context.scene.render.resolution_percentage = 100
    bpy.context.scene.render.image_settings.file_format = "PNG"
    bpy.context.scene.render.filepath = os.path.abspath(args.render)


def main():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj, do_unlink=True)
    build_building()
    build_campus()
    for key, by_material in geometry.items():
        make_group(key, by_material)
    bpy.context.scene.unit_settings.system = "METRIC"
    if args.render:
        make_preview()
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    bpy.ops.object.select_all(action="DESELECT")
    for obj in bpy.context.scene.objects:
        if obj.type in {"MESH", "EMPTY"}:
            obj.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, "DesertOutpostSchool.fbx"),
        use_selection=True,
        object_types={"MESH", "EMPTY"},
        apply_unit_scale=True,
        global_scale=1.0,
        axis_forward="-Z",
        axis_up="Y",
        add_leaf_bones=False,
        bake_space_transform=True,
        path_mode="AUTO",
    )
    if args.render:
        bpy.ops.render.render(write_still=True)
    print(f"Built Desert Outpost School at {OUT}")


if __name__ == "__main__":
    main()
