"""Kesar streetlights v1: Blender build script, types 1-4 (six assets). COMPLETE BUT NEVER RUN.

Art agent 3 wrote the outline (2026-12-24); the keeper session filled it in the same day, without running Blender (Ishaan:
no Blender on the laptop until he opens a supervised window). It refuses to start unless FPSKIT_BLENDER_APPROVED=1.
Its first run is expected to need a fix round.

Run only through the shared queue, inside a window he has opened (Tools/blender-window.sh open MINUTES):

    FPSKIT_BLENDER_APPROVED=1 Tools/blender-batch.sh --background --factory-startup \
        --python EnvironmentApproval/KesarStreetlights_v1/build_streetlights.py -- EnvironmentApproval/KesarStreetlights_v1

(Tools/blender-batch.sh adds --threads 2, CPU pinning, the heat and mains checks and the window watch.)

What it does: builds the six assets of asset_manifest.json at LOD0/1/2 with the named nodes (EMIT/DIR/GLOW/POOL, MOUNT_*,
BRK_Pivot) and COL_* proxies; saves KesarStreetlights_v1.blend; reopens it and measures every asset against the manifest
(triangles per LOD, pivot, emitter position and direction, lens faces, two materials, tiny faces, transforms); exports
FBX/<id>.fbx; renders LIGHTWEIGHT DAYTIME previews in Workbench only (his decision 9, 2026-12-24: night is judged in Unity
on his PC). Everything is written into a staging folder and published only if every check passed and every step finished
(BuildingApproval/KesarGamingClub_v1/tools/publish_lib.py, the cabinet fix he accepted): a failed or stopped run publishes
nothing and leaves the earlier published files as they were. stats.json is staged like the rest; on failure the reasons go
to stdout and to FAILED.json (written directly: a small record, not an asset).

Axes: Blender +Z up, -Y forward (the light-throw direction, Unity +Z towards the street), +X right. A manifest (Unity)
vector (x, y, z) is the Blender vector (x, -z, y). Colour: one SF_Body atlas material plus one lens material per asset; the
lamp's place colour (WORLD-011 colour_k) is set in Unity from data, so lenses here are a neutral warm white.
"""
import json
import math
import os
import sys
from pathlib import Path

if os.environ.get("FPSKIT_BLENDER_APPROVED") != "1":
    sys.exit("build_streetlights.py: not approved to run (Blender only in a window Ishaan has opened). See BUILD_PLAN.md.")

import bpy  # noqa: E402
import bmesh  # noqa: E402
from mathutils import Vector  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = Path(ARGS[0]).resolve() if ARGS else Path(__file__).resolve().parent
MANIFEST = json.loads((OUT / "asset_manifest.json").read_text())
ASSETS = {a["id"]: a for a in MANIFEST["assets"]}
REPO = OUT.parent.parent
sys.path.insert(0, str(REPO / "BuildingApproval/KesarGamingClub_v1/tools"))
from publish_lib import Job  # noqa: E402

JOB = Job(str(OUT))
ATLAS_CELLS = 8                      # Lib_StreetFurniture: 8 x 8 cells
COLLECTION = {"LMP-MAIN": "10_LMP-MAIN", "LMP-RES": "11_LMP-RES", "LMP-BAZ": "12_LMP-BAZ", "LMP-WALL": "13_LMP-WALL"}


def U2B(v):
    x, y, z = v
    return Vector((x, -z, y))


# ----------------------------------------------------------------------------------------------- scene and materials

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.unit_settings.system = "METRIC"; s.unit_settings.scale_length = 1.0
    for name in ("00_Library", "10_LMP-MAIN", "11_LMP-RES", "12_LMP-BAZ", "13_LMP-WALL", "20_Collision", "30_Context"):
        s.collection.children.link(bpy.data.collections.new(name))


def atlas_material(name="SF_Body"):
    """Principled BSDF; the atlas PNGs (Lib_StreetFurniture) are made later; until then a warm grey base so previews read."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.36, 0.35, 0.33, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.62
    bsdf.inputs["Metallic"].default_value = 0.35
    m.diffuse_color = (0.36, 0.35, 0.33, 1.0)          # Workbench shows this
    tex = REPO / "Assets/Art/Library/StreetFurniture/Lib_StreetFurniture_BaseColor.png"
    if tex.exists():
        img = bpy.data.images.load(str(tex), check_existing=True)
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = img
        m.node_tree.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    return m


def lens_material(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.93, 0.90, 0.82, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.35
    m.diffuse_color = (0.93, 0.90, 0.82, 1.0)
    return m


# ----------------------------------------------------------------------------------------------- geometry helpers
# Each helper returns a new mesh object (not yet in a collection) carrying custom props: 'mat' (0 body, 1 lens) and 'cell'.

def _obj(name, bm, mat=0, cell=0):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); ob["mat"] = mat; ob["cell"] = cell
    return ob


def _ring(bm, sides, r, z, across_flats=True, centre=(0.0, 0.0), phase=None):
    R = r / math.cos(math.pi / sides) if across_flats else r
    ph = (math.pi / sides) if phase is None else phase
    return [bm.verts.new((centre[0] + R * math.cos(ph + 2 * math.pi * i / sides), centre[1] + R * math.sin(ph + 2 * math.pi * i / sides), z)) for i in range(sides)]


def _bridge(bm, a, b):
    n = len(a)
    for i in range(n):
        bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))


def prism(name, sides, r0, r1, z0, z1, caps=(False, True), across_flats=True, mat=0, cell=0, centre=(0.0, 0.0)):
    bm = bmesh.new()
    lo = _ring(bm, sides, r0, z0, across_flats, centre); hi = _ring(bm, sides, r1, z1, across_flats, centre)
    _bridge(bm, lo, hi)
    if caps[0]: bm.faces.new(list(reversed(lo)))
    if caps[1]: bm.faces.new(hi)
    return _obj(name, bm, mat, cell)


def quad_down(name, center, size_xy, mat=1, cell=18):
    """One downward-facing rectangle (a lens at LOD2: 2 triangles)."""
    bm = bmesh.new(); cx, cy, cz = center; hx, hy = size_xy[0] / 2, size_xy[1] / 2
    vs = [bm.verts.new((cx - hx, cy - hy, cz)), bm.verts.new((cx - hx, cy + hy, cz)), bm.verts.new((cx + hx, cy + hy, cz)), bm.verts.new((cx + hx, cy - hy, cz))]
    bm.faces.new(vs)
    return _obj(name, bm, mat, cell)


def box(name, center, size, mat=0, cell=0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0] + center[0], v.co.y * size[1] + center[1], v.co.z * size[2] + center[2]))
    return _obj(name, bm, mat, cell)


def stepped_block(name, tiers, chamfer=0.02, cell=7):
    """Boxes (size_x, size_y, z0, z1) stacked; the bottom face of the lowest is omitted (it sits on the footway)."""
    bm = bmesh.new()
    for k, (sx, sy, z0, z1) in enumerate(tiers):
        c = [(-sx / 2, -sy / 2), (sx / 2, -sy / 2), (sx / 2, sy / 2), (-sx / 2, sy / 2)]
        lo = [bm.verts.new((x, y, z0)) for x, y in c]
        top = z1 - (chamfer if chamfer else 0.0)
        mid = [bm.verts.new((x, y, top)) for x, y in c]
        _bridge(bm, lo, mid)
        if chamfer:
            ci = [(x - math.copysign(chamfer, x), y - math.copysign(chamfer, y)) for x, y in c]
            hi = [bm.verts.new((x, y, z1)) for x, y in ci]
            _bridge(bm, mid, hi); bm.faces.new(hi)
        else:
            bm.faces.new(mid)
        if k == 0:
            pass
    return _obj(name, bm, 0, cell)


def sweep_tube(name, points, radius, sides, cell=0):
    bm = bmesh.new(); rings = []
    for i, p in enumerate(points):
        t = (points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]).normalized()
        a = Vector((1, 0, 0)) if abs(t.x) < 0.9 else Vector((0, 1, 0))
        u = t.cross(a).normalized(); v = t.cross(u).normalized()
        rings.append([bm.verts.new(p + (u * math.cos(2 * math.pi * k / sides) + v * math.sin(2 * math.pi * k / sides)) * radius) for k in range(sides)])
    for a, b in zip(rings, rings[1:]):
        _bridge(bm, a, b)
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    return _obj(name, bm, 0, cell)


def lathe(name, profile, sides, mat=0, cell=0, centre=(0.0, 0.0), cap_bottom=False):
    """Revolve a list of (r, z) about Z at `centre` (x, y)."""
    bm = bmesh.new(); rings = []
    for r, z in profile:
        if r < 1e-4:
            rings.append([bm.verts.new((centre[0], centre[1], z))])
        else:
            rings.append(_ring(bm, sides, r, z, False, centre, 0.0))
    for a, b in zip(rings, rings[1:]):
        if len(a) == 1 and len(b) == 1: continue
        if len(b) == 1:
            for i in range(sides): bm.faces.new((a[i], a[(i + 1) % sides], b[0]))
        elif len(a) == 1:
            for i in range(sides): bm.faces.new((a[0], b[(i + 1) % sides], b[i]))
        else:
            _bridge(bm, a, b)
    if cap_bottom and len(rings[0]) > 1: bm.faces.new(list(reversed(rings[0])))
    return _obj(name, bm, mat, cell)


def cusped_arch(width, height, cusps_per_side):
    """(x, z) outline, counter-clockwise from the bottom left: jambs to the springing line at 60 %, then a cusped crown."""
    w = width / 2; spring = height * 0.6; pts = [(-w, 0.0), (w, 0.0), (w, spring)]
    n = max(1, cusps_per_side)
    for side in (1, -1):
        seq = []
        for k in range(1, n + 1):
            t = k / n; ang = t * math.pi / 2
            x = side * w * math.cos(ang); z = spring + (height - spring) * math.sin(ang)
            if k < n and cusps_per_side > 1:   # a small inward bump between arcs
                tm = (k - 0.5) / n; am = tm * math.pi / 2
                seq.append((side * w * math.cos(am) * 0.9, spring + (height - spring) * math.sin(am) * 0.95))
            seq.append((x, z))
        pts += seq if side == 1 else list(reversed(seq))[1:]
    pts.append((-w, spring))
    out = []
    for p in pts:
        if not out or (abs(out[-1][0] - p[0]) > 1e-4 or abs(out[-1][1] - p[1]) > 1e-4): out.append(p)
    return out


def extrude_outline(name, outline_xz, depth, y0=0.0, z0=0.0, mat=0, cell=0):
    """An (x, z) outline at y = y0 extruded along -Y by depth (outward from the wall)."""
    bm = bmesh.new()
    back = [bm.verts.new((x, y0, z0 + z)) for x, z in outline_xz]
    front = [bm.verts.new((x, y0 - depth, z0 + z)) for x, z in outline_xz]
    _bridge(bm, back, front)
    bm.faces.new(list(reversed(back))); bm.faces.new(front)
    return _obj(name, bm, mat, cell)


def empty(name, at, parent, forward=None):
    ob = bpy.data.objects.new(name, None); ob.empty_display_type = "PLAIN_AXES"; ob.empty_display_size = 0.15
    ob.location = at
    if forward is not None and forward.length > 1e-6:
        ob.rotation_mode = "QUATERNION"; ob.rotation_quaternion = Vector((0, -1, 0)).rotation_difference(forward.normalized())
    if parent is not None:
        ob.parent = parent
        if parent.type == "EMPTY" and parent.parent is not None:
            ob.location = at - parent.location
    return ob


def _link(ob, coll):
    if ob.name not in coll.objects: coll.objects.link(ob)


def join(name, parts, mats, coll):
    """One mesh per LOD: parts joined with their material index, triangulated, merged by 0.5 mm, normals recalculated,
    UVs planar-projected into each part's atlas cell, and the dirt/wear colour layer baked."""
    bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap")
    for p in parts:
        tmp = bmesh.new(); tmp.from_mesh(p.data); mi = int(p.get("mat", 0)); cell = int(p.get("cell", 0))
        cx, cy = (cell % ATLAS_CELLS) / ATLAS_CELLS, (cell // ATLAS_CELLS) / ATLAS_CELLS; pad = 2 / 2048; span = 1 / ATLAS_CELLS - 2 * pad
        vmap = {v: bm.verts.new(v.co) for v in tmp.verts}
        for f in tmp.faces:
            try:
                nf = bm.faces.new([vmap[v] for v in f.verts])
            except ValueError:
                continue
            nf.material_index = mi
            n = f.normal; axis = max(range(3), key=lambda i: abs(n[i]))
            for loop in nf.loops:
                co = loop.vert.co; a, b = [co[i] for i in range(3) if i != axis]
                loop[uv].uv = (cx + pad + (a % 1.0) * span, cy + pad + (b % 1.0) * span)
        tmp.free(); bpy.data.objects.remove(p, do_unlink=True)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0005)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(m)
    ob = bpy.data.objects.new(name, me); _link(ob, coll); bake_vertex_dirt(ob)
    return ob


def bake_vertex_dirt(obj):
    me = obj.data
    col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    zs = [v.co.z for v in me.vertices]; zmin = min(zs) if zs else 0.0
    for poly in me.polygons:
        up = poly.normal.z
        for li in poly.loop_indices:
            v = me.vertices[me.loops[li].vertex_index]
            dirt = 0.75 if up > 0.5 else 0.15
            if v.co.z - zmin < 0.6: dirt = max(dirt, 0.6 * (1 - (v.co.z - zmin) / 0.6))
            if poly.material_index == 1: dirt = 0.1
            col.data[li].color = (dirt, 0.2, 0.0, 1.0)


# ----------------------------------------------------------------------------------------------- the four types
# Each build_* returns {lod: list of parts}; poles return {lod: (base_parts, mast_parts)}. Numbers from SPEC.md.

def build_main(aid, lod):
    top = ASSETS[aid]["dimensions"]["pole_top"]; d = top - 9.0
    s8 = (8, 6, 4)[lod]
    tiers = [(0.90, 0.90, 0.00, 0.30), (0.74, 0.74, 0.30, 0.65), (0.58, 0.58, 0.65, 0.90)] if lod < 2 else [(0.74, 0.74, 0.00, 0.90)]
    base = [stepped_block("plinth", tiers, 0.02 if lod == 0 else 0.0)]
    mast = [prism("pole", s8, 0.13, 0.07, 0.90, top, cell=0)]
    arm_pts = [Vector((0, 0, 8.30 + d)), Vector((0, -0.6, 8.85 + d)), Vector((0, -1.40, 8.80 + d)), Vector((0, -1.90, 8.75 + d))]
    mast.append(sweep_tube("arm", arm_pts if lod < 2 else [arm_pts[0], arm_pts[-1]], 0.05, (6, 4, 3)[lod]))
    mast.append(box("head", (0, -1.90, 8.75 + d), (0.36, 1.25, 0.12)))   # 1.25 long along the arm (Blender Y), 0.36 wide
    mast.append(box("lens", (0, -1.90, 8.685 + d), (0.24, 0.95, 0.01), mat=1, cell=18) if lod < 2 else quad_down("lens", (0, -1.90, 8.688 + d), (0.24, 0.95)))
    if lod == 0:
        base.append(prism("flange", 8, 0.20, 0.20, 0.90, 0.92))
        for i in range(4):
            a = math.pi / 4 + i * math.pi / 2
            base.append(prism(f"bolt{i}", 6, 0.025, 0.025, 0.92, 0.96, centre=(0.16 * math.cos(a), 0.16 * math.sin(a)), cell=10))
        mast.append(box("door", (0, 0.135, 1.50), (0.12, 0.02, 0.40), cell=12))
        mast.append(box("id_plate", (0, -0.12, 2.475), (0.40, 0.01, 0.25), cell=13))
        mast.append(prism("jaali", 8, 0.16, 0.16, 2.80, 3.20, caps=(True, True), cell=11))
        mast.append(lathe("chhatri", [(0.20, top), (0.12, top + 0.25), (0.0, top + 0.45)], 8, cap_bottom=True, cell=3))
        mast.append(prism("finial", 6, 0.015, 0.008, top + 0.45, top + 0.70, cell=3))
        mast.append(prism("status_ring", 8, 0.06, 0.06, 8.62 + d, 8.64 + d, caps=(True, True), cell=23))
    elif lod == 1:
        mast.append(lathe("chhatri", [(0.20, top), (0.0, top + 0.45)], 6, cap_bottom=True, cell=3))
    return base, mast


def build_res(aid, lod):
    top = 7.0; s = (8, 6, 4)[lod]
    base = [stepped_block("foot", [(0.80, 0.80, 0.00, 0.12), (0.62, 0.62, 0.12, 0.50)] if lod < 2 else [(0.62, 0.62, 0.00, 0.50)], 0.015 if lod == 0 else 0.0, cell=7)]
    mast = [prism("pole", s, 0.0875, 0.0875, 0.50, top, cell=1)]
    arm = [Vector((0, 0, 6.95)), Vector((0, -0.5, 7.02)), Vector((0, -1.0, 7.0))]
    mast.append(sweep_tube("arm", arm if lod < 2 else [arm[0], arm[-1]], 0.04, (6, 4, 3)[lod]))
    shade = [(0.425, 6.68), (0.30, 6.85), (0.10, 7.02), (0.0, 7.05)] if lod < 2 else [(0.425, 6.68), (0.0, 7.05)]
    mast.append(lathe("shade", shade, (12, 8, 4)[lod], centre=(0.0, -1.0), cell=1))
    mast.append(lathe("lens", [(0.325, 6.685), (0.10, 6.685)], (12, 8, 6)[lod], mat=1, centre=(0.0, -1.0), cell=18) if lod < 2 else quad_down("lens", (0.0, -1.0, 6.69), (0.46, 0.46)))
    if lod == 0:
        for z in (2.38, 2.53, 2.68):
            mast.append(prism(f"ring{z}", 8, 0.125, 0.125, z - 0.03, z + 0.03, caps=(True, True), across_flats=False, cell=3))
        mast.append(sweep_tube("gusset", [Vector((0, 0, 6.70)), Vector((0, -0.35, 6.98))], 0.02, 4))
        mast.append(box("door", (0, 0.095, 1.175), (0.10, 0.02, 0.35), cell=12))
        mast.append(prism("status_ring", 8, 0.05, 0.05, 6.80, 6.82, caps=(True, True), cell=23))
    return base, mast


def build_baz(aid, lod):
    parts = [box("plate", (0, -0.015, 5.00), (0.25, 0.03, 1.20), cell=2)]
    parts.append(box("arm", (0, -0.49, 5.30), (0.06, 0.92, 0.06), cell=0))
    parts.append(prism("lantern", 6, 0.225, 0.175, 4.50, 4.95, caps=(True, False), across_flats=False, cell=3, centre=(0.0, -0.90)))
    parts.append(prism("lens", 6, 0.20, 0.16, 4.52, 4.93, caps=(True, False), across_flats=False, mat=1, cell=19, centre=(0.0, -0.90)) if lod < 2 else quad_down("lens", (0.0, -0.90, 4.495), (0.30, 0.30), cell=19))
    parts.append(lathe("dome", [(0.17, 4.95), (0.10, 5.01), (0.0, 5.05)] if lod < 2 else [(0.17, 4.95), (0.0, 5.05)], (8, 6, 4)[lod], centre=(0.0, -0.90), cell=3))
    if lod < 2:
        parts.append(box("hanger", (0, -0.90, 5.17), (0.03, 0.03, 0.24), cell=9))
    if lod == 0:
        parts.append(box("junction_box", (0, -0.09, 5.00), (0.18, 0.12, 0.30), cell=12))
        parts.append(sweep_tube("brace", [Vector((0, -0.03, 4.75)), Vector((0, -0.55, 5.27))], 0.015, 4))
        for i, z in enumerate((0.45, 0.92)):
            parts.append(box(f"hook{i}", (0, -0.03 - z / 2, 5.27), (0.02, 0.02, 0.06), cell=9))
    return parts


def build_wall(aid, lod, lift=0.0):
    outline = cusped_arch(0.30, 0.80, (7, 3, 1)[lod])
    if lod == 2:   # the housing and one lens face only (budget 30)
        return [extrude_outline("housing", outline, 0.22, y0=0.0, z0=3.10 + lift, cell=4), quad_down("lens", (0, -0.15, 3.095 + lift), (0.20, 0.14), cell=19)]
    parts = [box("plate", (0, -0.015, 3.50 + lift), (0.36, 0.03, 0.90), cell=4)]
    parts.append(extrude_outline("housing", outline, 0.22, y0=-0.03, z0=3.10 + lift, cell=4))
    lens = cusped_arch(0.15, 0.52, (5, 2, 1)[lod])
    parts.append(extrude_outline("lens", lens, 0.005, y0=-0.251, z0=3.24 + lift, mat=1, cell=19))
    parts.append(box("lens_bottom", (0, -0.15, 3.095 + lift), (0.20, 0.14, 0.005), mat=1, cell=19))
    parts.append(box("hood", (0, -0.15, 3.93 + lift), (0.42, 0.30, 0.04), cell=4))
    if lod == 0:
        parts.append(box("sill", (0, -0.14, 3.07 + lift), (0.34, 0.24, 0.04), cell=4))
        for sx in (-0.13, 0.13):
            parts.append(box(f"corbel{sx}", (sx, -0.06, 3.02 + lift), (0.05, 0.08, 0.06), cell=4))
    return parts


BUILDERS = {"LMP-MAIN-01": build_main, "LMP-MAIN-02": build_main, "LMP-RES-01": build_res, "LMP-BAZ-01": build_baz, "LMP-WALL-01": build_wall}


def assemble(aid):
    a = ASSETS[aid]; family = aid.rsplit("-", 1)[0]; coll = bpy.data.collections[COLLECTION[family]]; colcoll = bpy.data.collections["20_Collision"]
    body = atlas_material(); lens = lens_material(a["material_slots"][1] if len(a.get("material_slots", [])) > 1 else "SF_Lens")
    root = bpy.data.objects.new(aid, None); root.empty_display_size = 0.5; _link(root, coll)
    lift = 0.5 if aid == "LMP-WALL-02" else 0.0
    for lod in (0, 1, 2):
        if aid.startswith("LMP-MAIN") or aid.startswith("LMP-RES"):
            base, mast = BUILDERS[aid](aid, lod)
            for part, nm in ((base, "Base"), (mast, "Mast")):
                ob = join(f"{aid}_{nm}_LOD{lod}", part, [body, lens], coll); ob.parent = root
        else:
            parts = build_baz(aid, lod) if aid == "LMP-BAZ-01" else build_wall(aid, lod, lift)
            ob = join(f"{aid}_LOD{lod}", parts, [body, lens], coll); ob.parent = root
    for e in a["emitters"]:
        em = empty(e["node"], U2B(e["position"]), root, forward=U2B(e["direction"])); _link(em, coll)
        dn = bpy.data.objects.new(e["direction_node"], None); dn.parent = em; dn.location = (0, -1.0, 0); _link(dn, coll)
        for key, node in (("glow_position", e["glow_node"]), ):
            g = empty(node, U2B(e[key]), root); _link(g, coll)
        pool = e.get("pool_node")
        if pool:
            p = U2B(e["position"]); p.z = 0.0; pe = empty(pool, p, root); _link(pe, coll)
    for n in a.get("nodes", []):
        if n.get("kind") == "empty" and n["name"] not in bpy.data.objects:
            pos = n.get("position"); ob = empty(n["name"], U2B(pos) if pos else Vector((0, 0, 0)), root); _link(ob, coll)
    for c in a["collision"]:
        cx, cy, cz = c["center"]; sx, sy, sz = c["size"]
        ob = box(c["name"] if c["name"] not in bpy.data.objects else f'{aid}_{c["name"]}', U2B((cx, cy, cz)), (sx, sz, sy))
        ob.display_type = "WIRE"; ob.hide_render = True; ob.parent = root; _link(ob, coll); _link(ob, colcoll)
    return root


# ----------------------------------------------------------------------------------------------- checks (from the reopened file)

def _meshes(aid):
    root = bpy.data.objects[aid]
    return [o for o in root.children_recursive if o.type == "MESH" and not o.name.split("_")[-1].startswith("COL") and "COL_" not in o.name]


def _node(aid, base):
    """The asset's own node called `base` (Blender adds .001 to the second asset's EMIT_Main and so on)."""
    for o in bpy.data.objects[aid].children_recursive:
        if o.name == base or o.name.startswith(base + "."):
            return o
    return None


def checks(aid):
    a = ASSETS[aid]; fails = []; stats = {"lods": {}}
    meshes = _meshes(aid)
    for lod in (0, 1, 2):
        tris = sum(len(o.data.polygons) for o in meshes if o.name.endswith(f"_LOD{lod}"))
        budget = next((l["tri_budget"] for l in a["lods"] if l["level"] == lod), None)
        stats["lods"][lod] = {"triangles": tris, "budget": budget}
        if budget and tris > budget: fails.append(f"{aid} LOD{lod}: {tris} triangles over the budget {budget}")
        if tris == 0: fails.append(f"{aid} LOD{lod}: no mesh")
        if not any(p.material_index == 1 for o in meshes if o.name.endswith(f"_LOD{lod}") for p in o.data.polygons):
            fails.append(f"{aid} LOD{lod}: no lens faces")
    lod0 = [o for o in meshes if o.name.endswith("_LOD0")]
    zs = [ (o.matrix_world @ v.co).z for o in lod0 for v in o.data.vertices ]
    ys = [ (o.matrix_world @ v.co).y for o in lod0 for v in o.data.vertices ]
    if a["mount"]["kind"] == "footway_pole":
        if abs(min(zs)) > 0.001: fails.append(f"{aid}: lowest point {min(zs):.4f} m, not on the pivot")
    elif max(ys) > 0.001: fails.append(f"{aid}: {max(ys):.4f} m behind the wall plane")
    for e in a["emitters"]:
        em = _node(aid, e["node"])
        if em is None: fails.append(f"{aid}: no {e['node']}"); continue
        want = U2B(e["position"]); got = em.matrix_world.translation
        if (got - want).length > 0.005: fails.append(f"{aid}: {e['node']} at {tuple(round(x, 3) for x in got)}, manifest {tuple(round(x, 3) for x in want)}")
        fwd = (em.matrix_world.to_quaternion() @ Vector((0, -1, 0))).normalized(); wd = U2B(e["direction"]).normalized()
        if math.degrees(fwd.angle(wd)) > 0.5: fails.append(f"{aid}: {e['node']} direction off by {math.degrees(fwd.angle(wd)):.1f} deg")
        if wd.z > 1e-6: fails.append(f"{aid}: light direction above the horizontal")
    for o in meshes:
        if len(o.data.materials) != 2: fails.append(f"{o.name}: {len(o.data.materials)} materials (2 expected)")
        if any(abs(s - 1) > 1e-6 for s in o.scale): fails.append(f"{o.name}: scale not 1")
        tiny = sum(1 for p in o.data.polygons if p.area < 1e-6)
        if tiny: fails.append(f"{o.name}: {tiny} faces under 1 mm2")
        if any(len(p.vertices) != 3 for p in o.data.polygons): fails.append(f"{o.name}: not triangulated")
    stats["fails"] = fails
    return stats


def export_fbx(aid):
    """Exports the asset with its nodes under their manifest names: a node Blender renamed (EMIT_Main.002) is given its plain
    name for the export, the other asset holding that name is renamed aside meanwhile, and both are restored afterwards."""
    bpy.ops.object.select_all(action="DESELECT")
    root = bpy.data.objects[aid]; swaps = []
    for o in list(root.children_recursive):
        if "." in o.name and o.name.rsplit(".", 1)[1].isdigit():
            base = o.name.rsplit(".", 1)[0]; holder = bpy.data.objects.get(base); was = o.name
            if holder is not None: holder.name = base + "__aside"
            o.name = base; swaps.append((o, was, holder, base))
    try:
        _export(aid, root)
    finally:
        for o, was, holder, base in reversed(swaps):
            o.name = was
            if holder is not None: holder.name = base


def _export(aid, root):
    for o in [root] + list(root.children_recursive):
        o.hide_set(False); o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=JOB.path(f"FBX/{aid}.fbx"), use_selection=True, object_types={"EMPTY", "MESH"},
                             apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
                             axis_forward="-Z", axis_up="Y", use_mesh_modifiers=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


# ----------------------------------------------------------------------------------------------- daytime previews (Workbench only)

PREVIEWS = [
    ("01_family_day.jpg", "lineup", "the five fittings side by side at LOD0 with a 1.75 m person block"),
    ("02_scale_main.jpg", "LMP-MAIN-01", "main road pole with the person block at its door"),
    ("03_scale_res.jpg", "LMP-RES-01", "residential pole with the person block"),
    ("04_scale_bazaar.jpg", "LMP-BAZ-01", "bazaar bracket on a 6 m wall with a 2.4 m shutter"),
    ("05_scale_wall.jpg", "LMP-WALL-01", "Jharokha wall lamp beside a 2.4 m door"),
    ("06_lod_sheet.jpg", "lods", "each type at LOD0, LOD1, LOD2"),
]


def _camera(loc, look, lens=35):
    cam = bpy.data.objects.get("PreviewCam")
    if cam is None:
        cam = bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam")); bpy.data.collections["30_Context"].objects.link(cam)
    cam.data.lens = lens; cam.location = loc
    cam.rotation_mode = "QUATERNION"; cam.rotation_quaternion = (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y")
    bpy.context.scene.camera = cam


def _person(x, y):
    p = box(f"Person_{x}_{y}", (x, y, 0.875), (0.45, 0.28, 1.75)); bpy.data.collections["30_Context"].objects.link(p); return p


def _only(names):
    for o in bpy.data.objects:
        if o.type == "MESH" and "COL_" not in o.name:
            o.hide_render = not any(o.name.startswith(n) for n in names) and not o.name.startswith(("Person_", "Ctx_"))


def render_previews():
    s = bpy.context.scene; s.render.engine = "BLENDER_WORKBENCH"; s.display.shading.light = "STUDIO"; s.display.shading.color_type = "MATERIAL"
    s.render.resolution_x, s.render.resolution_y = 1600, 900; s.render.image_settings.file_format = "JPEG"; s.render.image_settings.quality = 88
    s.display.shading.show_shadows = True; s.world = s.world or bpy.data.worlds.new("World")
    ground = box("Ctx_Ground", (0, 0, -0.05), (40, 40, 0.1)); bpy.data.collections["30_Context"].objects.link(ground)
    wall = box("Ctx_Wall", (0, 0.15, 3.0), (6, 0.3, 6)); bpy.data.collections["30_Context"].objects.link(wall)
    shutter = box("Ctx_Shutter", (0, -0.005, 1.2), (2.4, 0.01, 2.4)); bpy.data.collections["30_Context"].objects.link(shutter)
    roots = [r for r in ("LMP-MAIN-01", "LMP-RES-01", "LMP-BAZ-01", "LMP-WALL-01", "LMP-WALL-02")]
    for f, what, _ in PREVIEWS:
        for o in (wall, shutter): o.hide_render = what not in ("LMP-BAZ-01", "LMP-WALL-01")
        for r in roots: bpy.data.objects[r].location = (0, 0, 0)
        if what == "lineup":
            for i, r in enumerate(roots): bpy.data.objects[r].location = (-6 + i * 3, 0, 0)
            _only([f"{r}_" for r in roots]); _only_lod(0); _camera((0, -22, 5), (0, 0, 4)); p = _person(-7.2, -0.5)
        elif what == "lods":
            _only([f"{r}_" for r in roots[:4]])
            _camera((0, -24, 5), (0, 0, 4)); p = None
            for i, r in enumerate(roots[:4]):
                bpy.data.objects[r].location = (-6 + i * 4, 0, 0)
            _only_lod(None)
            for o in bpy.data.objects:
                if o.type == "MESH" and "_LOD" in o.name: o.location.x = int(o.name[-1]) * 1.2
        else:
            _only([f"{what}_"]); _only_lod(0); _camera((3.5, -9, 3.2), (0, 0, 3.0)); p = _person(0.7, -1.0)
        s.render.filepath = JOB.path(f"RENDERS/{f}"); bpy.ops.render.render(write_still=True)
        if p: bpy.data.objects.remove(p, do_unlink=True)
        for o in bpy.data.objects:
            if o.type == "MESH" and "_LOD" in o.name: o.location.x = 0.0


def _only_lod(lod):
    for o in bpy.data.objects:
        if o.type == "MESH" and "_LOD" in o.name and not o.hide_render:
            o.hide_render = lod is not None and not o.name.endswith(f"_LOD{lod}")


# ----------------------------------------------------------------------------------------------- main

def main():
    steps_ok = True; fails = []
    try:
        reset_scene()
        for aid in ("LMP-MAIN-01", "LMP-MAIN-02", "LMP-RES-01", "LMP-BAZ-01", "LMP-WALL-01", "LMP-WALL-02"):
            assemble(aid)
        blend = JOB.path("KesarStreetlights_v1.blend")
        bpy.ops.wm.save_as_mainfile(filepath=blend)
        bpy.ops.wm.open_mainfile(filepath=blend)          # measure what was saved, not what is in memory
        stats = {aid: checks(aid) for aid in ASSETS}
        fails = [f for s in stats.values() for f in s["fails"]]
        Path(JOB.path("stats.json")).write_text(json.dumps(stats, indent=1))
        if not fails:
            for aid in ASSETS: export_fbx(aid)
            render_previews()
            bpy.ops.wm.save_as_mainfile(filepath=blend)
    except Exception as e:  # a failed step publishes nothing
        steps_ok = False; fails.append(f"step failed: {e!r}")
    published = JOB.publish(fails, steps_ok)
    if not published:
        JOB.discard()
        (OUT / "FAILED.json").write_text(json.dumps({"job": JOB.id, "fails": fails, "notes": JOB.notes}, indent=1))
    print(json.dumps({"published": published, "fails": fails, "notes": JOB.notes}, indent=1))
    sys.exit(0 if published else 1)


if __name__ == "__main__":
    main()
