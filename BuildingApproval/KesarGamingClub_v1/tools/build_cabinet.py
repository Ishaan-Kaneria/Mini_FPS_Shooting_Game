"""VAW-1 arcade cabinet, built from nothing in Blender (agent 8). WRITTEN, NOT YET RUN.

Run only through the guarded launcher, inside a laptop window Ishaan has opened (it refuses otherwise):
  Tools/blender-batch.sh --background --factory-startup \
      --python BuildingApproval/KesarGamingClub_v1/tools/build_cabinet.py -- BuildingApproval/KesarGamingClub_v1
Isolated: it reads only tools/cabinet.py and writes only inside the folder given (Blend/, Export/, Renders/,
stats.json). Every output goes into this job's own staging folder (publish_lib.Job) and is published only if the
checks pass and every step finished; a failed or stopped job publishes nothing and leaves the previous good files
intact; stale staging from earlier jobs is discarded, never published. Nothing goes into Assets/.
"""
import json, math, os, sys

import bpy      # noqa: E402  (Blender only)
import bmesh    # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import cabinet as C  # noqa: E402
import publish_lib  # noqa: E402

FOLDER = os.path.abspath(sys.argv[sys.argv.index("--") + 1]) if "--" in sys.argv else os.path.dirname(HERE)
assert os.path.basename(FOLDER) == "KesarGamingClub_v1", "writes only into KesarGamingClub_v1"
JOB = publish_lib.Job(FOLDER)
W, D, H = C.WIDTH, C.DEPTH, C.HEIGHT
FY = C.FRONT_Y                                  # y = d - FY

# ---------------------------------------------------------------- scene, collections, materials
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.unit_settings.system, s.unit_settings.scale_length = "METRIC", 1.0
    cols = {}
    for n in ("00_Frame", "01_Modules", "02_Panels", "03_Anchors", "04_Collision", "05_LOD1", "06_LOD2", "09_Context"):
        c = bpy.data.collections.new(n); s.collection.children.link(c); cols[n] = c
    return cols

def mat(name, rgb, emit=0.0, metal=0.0, rough=0.6):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value, b.inputs["Roughness"].default_value = metal, rough
    if emit:
        b.inputs["Emission Color"].default_value = (*rgb, 1); b.inputs["Emission Strength"].default_value = emit
    m.diffuse_color = (*rgb, 1)                 # Workbench shows material colour
    return m

def hexrgb(h):
    h = h.lstrip("#"); return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))

# ---------------------------------------------------------------- geometry helpers
def obj(name, bm, col, material=None):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); col.objects.link(o)
    if material:
        me.materials.append(material)
    return o

def box(name, col, x0, x1, y0, y1, z0, z1, material=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x = x0 if v.co.x < 0 else x1; v.co.y = y0 if v.co.y < 0 else y1; v.co.z = z0 if v.co.z < 0 else z1
    return obj(name, bm, col, material)

def prism(name, col, profile, x0, x1, material=None):
    """Extrude a side profile (d, h) across x0..x1."""
    bm = bmesh.new()
    ring = [bm.verts.new((x0, d - FY, h)) for d, h in profile]
    face = bm.faces.new(ring)
    r = bmesh.ops.extrude_face_region(bm, geom=[face])
    for v in [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]:
        v.co.x = x1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return obj(name, bm, col, material)

def cyl(name, col, at, r, h, seg, material=None, axis_tilt=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=h)
    bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, h / 2))
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=__import__("mathutils").Matrix.Rotation(axis_tilt, 3, "X"))
    bmesh.ops.translate(bm, verts=bm.verts, vec=at)
    return obj(name, bm, col, material)

def empty(name, col, at, size=0.08):
    e = bpy.data.objects.new(name, None); e.empty_display_type = "PLAIN_AXES"; e.empty_display_size = size
    e.location = at; col.objects.link(e); return e

# ---------------------------------------------------------------- parts
def build(cols, M):
    side_t = 0.018
    parts = {}
    # frame: two side panels (full profile) and the shell between them, inset so nothing leaves the box
    parts["CAB_Frame_LOD0"] = [prism("CAB_Side_L", cols["00_Frame"], C.PROFILE, -W / 2, -W / 2 + side_t, M["body"]),
                               prism("CAB_Side_R", cols["00_Frame"], C.PROFILE, W / 2 - side_t, W / 2, M["body"]),
                               prism("CAB_Shell", cols["00_Frame"], C.PROFILE, -W / 2 + side_t, W / 2 - side_t, M["body"])]
    # screen: one quad on the glass line, 2 mm proud, UV 0..1 (U to the player's right = +x, V up)
    (d0, h0), (d1, h1) = C.SCREEN_EDGE          # top, bottom
    sw = C.SCREEN_SIZE[0] / 2
    nd, nh = -(h0 - h1), (d0 - d1)              # outward normal (toward the player and up), unnormalised
    L = math.hypot(nd, nh); off = 0.002
    pd, ph = nd / L * off, nh / L * off
    bm = bmesh.new()
    vs = [bm.verts.new((x, d - FY + pd, h + ph)) for x, d, h in ((-sw, d1, h1), (sw, d1, h1), (sw, d0, h0), (-sw, d0, h0))]
    f = bm.faces.new(vs); uv = bm.loops.layers.uv.new("UVMap")
    for loop, (u, v) in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
        loop[uv].uv = (u, v)
    bmesh.ops.recalc_face_normals(bm, faces=[f])
    if f.normal.y > 0:                          # must face the player (-y)
        f.normal_flip()
    obj("CAB_Screen", bm, cols["00_Frame"], M["screen"])
    # emissive strips: side-panel front edges, the lip strip, the marquee face
    em = cols["00_Frame"]
    strips = [box("CAB_Emissive_EdgeL", em, -W / 2, -W / 2 + 0.008, -FY + 0.15 - 0.004, -FY + 0.15, 0.10, 0.82, M["emit"]),
              box("CAB_Emissive_EdgeR", em, W / 2 - 0.008, W / 2, -FY + 0.15 - 0.004, -FY + 0.15, 0.10, 0.82, M["emit"]),
              box("CAB_Emissive_Lip", em, -W / 2 + side_t, W / 2 - side_t, -FY - 0.004, -FY, 0.86, 0.875, M["emit"]),
              box("CAB_Emissive_Marquee", em, -W / 2 + side_t, W / 2 - side_t, 0.26 - FY - 0.004, 0.26 - FY, 1.61, 1.79, M["emit"])]
    join(strips, "CAB_Emissive")
    # service door on a hinge (left edge), token slot plate
    hinge = empty("HINGE_ServiceDoor", cols["00_Frame"], (-0.10, -FY + 0.15 - 0.012, 0.35), 0.05)
    door = box("CAB_ServiceDoor", cols["00_Frame"], 0.0, 0.20, -0.012, 0.0, 0.0, 0.28, M["trim"])
    door.parent = hinge
    # control modules at the socket
    sx, sy, sz = C.SOCKETS["SOCKET_ControlModule"]
    mods = cols["01_Modules"]
    stick6 = [cyl("stick_shaft", mods, (sx - 0.17, sy, sz), 0.006, 0.07, 8, M["trim"]),
              cyl("stick_ball", mods, (sx - 0.17, sy, sz + 0.07), 0.018, 0.03, 12, M["red"]),
              cyl("stick_boot", mods, (sx - 0.17, sy, sz), 0.022, 0.006, 12, M["rubber"])]
    for i, bx in enumerate((-0.02, 0.05, 0.12)):
        for j, by in enumerate((0.03, -0.03)):
            stick6.append(cyl(f"btn6_{i}{j}", mods, (sx + bx, sy + by, sz), 0.014, 0.012, 12, M["emit"]))
    join(stick6, "CTRL_Stick6")
    stick2 = [cyl("s2_shaft", mods, (sx - 0.12, sy, sz), 0.006, 0.07, 8, M["trim"]),
              cyl("s2_ball", mods, (sx - 0.12, sy, sz + 0.07), 0.018, 0.03, 12, M["red"])]
    for i, bx in enumerate((0.04, 0.11)):
        stick2.append(cyl(f"btn2_{i}", mods, (sx + bx, sy, sz), 0.016, 0.012, 12, M["emit"]))
    join(stick2, "CTRL_Stick2")
    wheel = [cyl("w_column", mods, (sx, sy + 0.04, sz), 0.02, 0.10, 8, M["trim"], -0.5),
             torus("w_rim", mods, (sx, sy - 0.01, sz + 0.11), 0.14, 0.012, M["rubber"])]
    for i, bx in enumerate((-0.24, 0.24)):
        wheel.append(cyl(f"wbtn_{i}", mods, (sx + bx, sy, sz), 0.016, 0.012, 12, M["emit"]))
    join(wheel, "CTRL_Wheel")
    # payment terminal
    px, py, pz = C.SOCKETS["SOCKET_Payment"]
    join([box("pay_body", cols["01_Modules"], px - 0.05, px + 0.05, py - 0.02, py + 0.02, pz, pz + 0.10, M["trim"]),
          box("pay_face", cols["01_Modules"], px - 0.04, px + 0.04, py - 0.022, py - 0.02, pz + 0.04, pz + 0.09, M["emit"])],
         "PAY_Terminal")
    # variant panels: marquee and side art per variant (flat cards 1 mm proud; colour now, atlas later)
    for v in C.VARIANTS:
        mq = mat(f"M_Marquee_{v['id']}", hexrgb(v["marquee"]), emit=2.0)
        box(f"CAB_Marquee_{v['id']}", cols["02_Panels"], -W / 2 + 0.03, W / 2 - 0.03, 0.26 - FY - 0.006, 0.26 - FY - 0.005, 1.63, 1.77, mq)
        art = mat(f"M_SideArt_{v['id']}", hexrgb(v["accent"]))
        for side, x in (("L", -W / 2 - 0.001), ("R", W / 2)):
            box(f"CAB_SideArt_{side}_{v['id']}", cols["02_Panels"], x, x + 0.001, -0.10, 0.35, 0.20, 1.55, art)
    # anchors, sockets, collision
    for n, at in {**C.ANCHORS, **C.SOCKETS}.items():
        empty(n, cols["03_Anchors"], at)
    col = box("COL_Cabinet", cols["04_Collision"], -W / 2, W / 2, -D / 2, D / 2, 0.0, H)
    col.display_type = "BOUNDS"; col.hide_render = True
    # LOD1: the frame as one prism plus the screen; LOD2: a coarse profile prism
    prism("CAB_Frame_LOD1", cols["05_LOD1"], C.PROFILE, -W / 2, W / 2, M["body"])
    coarse = [(0.15, 0.0), (0.85, 0.0), (0.85, 1.80), (0.26, 1.80), (0.42, 1.52), (0.30, 1.02), (0.0, 0.94), (0.15, 0.82)]
    prism("CAB_Frame_LOD2", cols["06_LOD2"], coarse, -W / 2, W / 2, M["body"])
    join(parts["CAB_Frame_LOD0"], "CAB_Frame_LOD0")

def torus(name, col, at, R, r, material):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=16, minor_segments=6, location=at,
                                     rotation=(math.radians(70), 0, 0))
    o = bpy.context.active_object; o.name = name
    for c in o.users_collection:
        c.objects.unlink(o)
    col.objects.link(o); o.data.materials.append(material); return o

def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join(); objs[0].name = name; objs[0].data.name = name
    return objs[0]

# ---------------------------------------------------------------- checks, renders, export
def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)

def checks(path):
    bpy.ops.wm.open_mainfile(filepath=path)     # stats come from the reopened file
    fails, stats = [], {"triangles": {}, "caps": C.TRIANGLE_CAPS}
    def t(*names):
        return sum(tris(bpy.data.objects[n]) for n in names if n in bpy.data.objects)
    lod0 = t("CAB_Frame_LOD0", "CAB_Screen", "CAB_Emissive", "CTRL_Stick6", "PAY_Terminal", "CAB_ServiceDoor")
    stats["triangles"] = {"LOD0_stick6": lod0, "LOD1_frame": t("CAB_Frame_LOD1"), "LOD2": t("CAB_Frame_LOD2"),
                          **{n: tris(o) for n, o in bpy.data.objects.items() if o.type == "MESH"}}
    if lod0 > C.TRIANGLE_CAPS["LOD0"]: fails.append(f"LOD0 {lod0} > cap")
    if t("CAB_Frame_LOD2") > C.TRIANGLE_CAPS["LOD2"]: fails.append("LOD2 over cap")
    for o in bpy.data.objects:
        if o.type != "MESH" or o.name.startswith("COL_"): continue
        if tuple(round(s, 6) for s in o.scale) != (1, 1, 1): fails.append(f"{o.name}: scale")
        for v in o.data.vertices:
            p = o.matrix_world @ v.co
            if not (-W / 2 - 0.0015 <= p.x <= W / 2 + 0.0015 and -D / 2 - 0.001 <= p.y <= D / 2 + 0.001 and -0.001 <= p.z <= H + 0.001):
                if not o.name.startswith(("CTRL_Wheel",)):
                    fails.append(f"{o.name}: outside the blocking box"); break
        if not o.data.materials: fails.append(f"{o.name}: no material")
    s = bpy.data.objects["CAB_Screen"]
    us = [l.uv for l in s.data.uv_layers[0].data]
    if sorted({(round(u.x, 4), round(u.y, 4)) for u in us}) != [(0, 0), (0, 1), (1, 0), (1, 1)]: fails.append("screen UV not 0..1")
    for n in list(C.ANCHORS) + list(C.SOCKETS) + ["COL_Cabinet", "HINGE_ServiceDoor"]:
        if n not in bpy.data.objects: fails.append(f"missing {n}")
    stats["fails"] = fails
    with open(JOB.path("stats.json"), "w") as f:
        json.dump(stats, f, indent=1)
    return fails

def renders():
    s = bpy.context.scene
    s.render.engine = "BLENDER_WORKBENCH"; s.display.shading.color_type = "MATERIAL"
    s.render.image_settings.file_format = "JPEG"; s.render.resolution_x, s.render.resolution_y = 1600, 1000
    cam = bpy.data.objects.new("RenderCam", bpy.data.cameras.new("RenderCam")); s.collection.objects.link(cam); s.camera = cam
    views = {"front34_day": ((1.6, -2.4, 1.5), (0, 0, 0.95)), "side_scale": ((3.2, -0.3, 1.0), (0, -0.4, 0.9)),
             "top_stand": ((0, -0.4, 4.0), (0, -0.4, 0))}
    import mathutils
    for name, (at, look) in views.items():
        cam.location = at
        cam.rotation_euler = (mathutils.Vector(look) - mathutils.Vector(at)).to_track_quat("-Z", "Y").to_euler()
        s.render.filepath = JOB.path(f"Renders/{name}.jpg"); bpy.ops.render.render(write_still=True)

def export():
    for v in C.VARIANTS:                        # one FBX per variant: shared frame + that variant's panels + module
        module = "CTRL_Wheel" if "Wheel" in v["controls"] else ("CTRL_Stick2" if "Stick2" in v["controls"] else "CTRL_Stick6")
        keep = {"CAB_Frame_LOD0", "CAB_Frame_LOD1", "CAB_Frame_LOD2", "CAB_Screen", "CAB_Emissive", "PAY_Terminal",
                "HINGE_ServiceDoor", "CAB_ServiceDoor", "COL_Cabinet", module, f"CAB_Marquee_{v['id']}",
                f"CAB_SideArt_L_{v['id']}", f"CAB_SideArt_R_{v['id']}", *C.ANCHORS, *C.SOCKETS}
        bpy.ops.object.select_all(action="DESELECT")
        for o in bpy.data.objects:
            o.select_set(o.name in keep)
        bpy.ops.export_scene.fbx(filepath=JOB.path(f"Export/VAW1_{v['id']}.fbx"), use_selection=True,
                                 apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
                                 object_types={"MESH", "EMPTY"}, mesh_smooth_type="FACE", add_leaf_bones=False)

def main():
    cols = reset()
    M = {"body": mat("M_Arcade_Body", (0.54, 0.51, 0.47), rough=0.55, metal=0.3),
         "trim": mat("M_Arcade_Trim", (0.23, 0.22, 0.21), rough=0.5, metal=0.6),
         "rubber": mat("M_Arcade_Rubber", (0.08, 0.08, 0.08), rough=0.9),
         "red": mat("M_Arcade_StickTop", (0.70, 0.29, 0.23), rough=0.4),
         "emit": mat("M_Arcade_Emissive", (0.31, 0.88, 0.81), emit=3.0),
         "screen": mat("M_Arcade_Screen", (0.18, 0.43, 0.48), emit=1.5)}
    build(cols, M)
    for n in JOB.notes:
        print("VAW1:", n)
    fails, steps_ok = ["checks did not run"], False
    try:
        blend = JOB.path("Blend/VAW1_Cabinet.blend")
        bpy.ops.wm.save_as_mainfile(filepath=blend)
        fails = checks(blend)
        if not fails:                           # renders and exports only for a model that passed
            renders(); export()
            steps_ok = True
    except Exception as e:                      # any failed step: nothing is published
        fails = fails + [f"step failed: {e!r}"] if fails != ["checks did not run"] else [f"step failed: {e!r}"]
    published = JOB.publish(fails, steps_ok)
    if not published:
        JOB.discard()
    for n in JOB.notes:
        print("VAW1:", n)
    print("VAW1 checks:", "PASS" if not fails else "FAIL " + "; ".join(fails), "| published:", published)
    sys.exit(0 if published else 1)

main()
