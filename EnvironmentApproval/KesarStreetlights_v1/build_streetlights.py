"""Kesar streetlights v1: Blender build script OUTLINE (types 1-4). NOT RUN, NOT RUNNABLE YET.

Written 2026-12-24 by art agent 3 while Blender is not allowed on Ishaan's laptop (keeper note in
Docs/direction/art/AGENT_BRIEFS_2026-12-24.md). The function bodies are a plan in code form: the geometry calls are
named and their numbers are wired to asset_manifest.json, but several helpers are stubs (`...`). It refuses to run
unless FPSKIT_BLENDER_APPROVED=1 is set, so nobody starts it by accident.

When the keeper says where Blender may run, the intended command (one heavy Blender job at a time, CONVENTIONS.md):

    FPSKIT_BLENDER_APPROVED=1 flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh \
        --background --factory-startup --threads 2 \
        --python EnvironmentApproval/KesarStreetlights_v1/build_streetlights.py -- EnvironmentApproval/KesarStreetlights_v1 [--renders day|night|all]

Writes only inside the given folder: KesarStreetlights_v1.blend, FBX/<ASSET-ID>.fbx, stats.json (measured triangles
per LOD, bounds, node positions, checks), RENDERS/*.jpg. It reads asset_manifest.json and never edits it; the build
compares what it made against it and fails loudly on any difference greater than 5 mm or any budget exceeded.

Axes: Blender +Z up, -Y forward (the light-throw direction), +X right. A manifest/Unity vector (x, y, z) is the
Blender vector (x, -z, y).
"""
import json
import math
import os
import sys
from pathlib import Path

if os.environ.get("FPSKIT_BLENDER_APPROVED") != "1":
    sys.exit("build_streetlights.py: not approved to run (Blender is paused on this laptop). See PROGRESS.md.")

import bpy  # noqa: E402  (only reached when approved)
import bmesh  # noqa: E402
from mathutils import Vector, Matrix  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = Path(ARGS[0]).resolve() if ARGS else Path(__file__).resolve().parent
MANIFEST = json.loads((OUT / "asset_manifest.json").read_text())
ASSETS = {a["id"]: a for a in MANIFEST["assets"]}
REPO = OUT.parent.parent


def U2B(v):
    """Manifest (Unity) vector -> Blender vector."""
    x, y, z = v
    return Vector((x, -z, y))


# ----------------------------------------------------------------------------------------------- scene and materials

def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.unit_settings.system = "METRIC"; s.unit_settings.scale_length = 1.0
    for name in ("00_Library", "10_LMP-MAIN", "11_LMP-RES", "12_LMP-BAZ", "13_LMP-WALL", "20_Collision", "30_Context", "40_Renders"):
        bpy.context.scene.collection.children.link(bpy.data.collections.new(name))


def atlas_material(name):
    """SF_Body: Principled BSDF on the Lib_StreetFurniture atlas (BaseColor / Normal / Mask). Mask R metallic, A smoothness
    (roughness = 1 - A), G AO into a multiply, B dust mask mixed with vertex colour R (dirt) towards the dust colour.
    The atlas PNGs come from make_atlas.py (PIL, no Blender; BUILD_PLAN.md step 1). If the keeper picks option B
    (grayscale atlas), this makes SF_Body_Graphite / _Stone / _Bronze / _Saffron / _Teal with tints instead."""
    ...


def lens_material(name, kelvin, night):
    """SF_Lens_*: day = opal or amber diffuser cell (18 / 19), slightly dusty; night = emission of the concept colour
    (sRGB from the concept page: 4000 K #FFD1A3, 3000 K #FFB46B, 2200 K #FF932C, 2000 K #FF8912). In Unity the colour and
    strength come from data and the clock global; this is only for the review renders."""
    ...


# ----------------------------------------------------------------------------------------------- geometry helpers

def prism(name, sides, r0, r1, z0, z1, caps=(False, True), across_flats=True):
    """Tapered n-gon tube along Z (pole, collar, ring). r = half the across-flats size when across_flats."""
    ...


def stepped_block(name, tiers, chamfer=0.02):
    """Plinth: list of (size_x, size_y, z0, z1) boxes, top edges chamfered, bottoms omitted (they sit on the footway)."""
    ...


def sweep_tube(name, points, radius, sides):
    """Arm: a polyline/Bezier through `points` (Blender coords) swept with an n-gon; joints mitred."""
    ...


def lathe(name, profile, sides):
    """Shade, dome, chhatri cap: revolve a (r, z) profile."""
    ...


def extrude_outline(name, outline_xz, depth):
    """Jharokha housing: a cusped-arch outline in the XZ plane extruded along -Y (outward from the wall)."""
    ...


def cusped_arch(width, height, cusps_per_side):
    """Outline of a cusped (multifoil) arch: straight jambs to the springing line, then `cusps_per_side` small arcs a
    side meeting at a point. 7 a side for LOD0, 3 for LOD1, a plain point for LOD2."""
    ...


def box(name, center, size):
    """Axis-aligned box (Blender coords). Used for COL_* proxies and simple parts."""
    ...


def empty(name, at, parent, forward=None):
    """A plain-axes empty. With `forward` (Blender vector), rotate it so its local -Y... no: so that after the FBX axis
    conversion its Unity local +Z equals the manifest direction. Implementation: build the rotation that takes Blender
    -Y to `forward` (track_axis 'TRACK_NEGATIVE_Y', up 'UP_Z', or up 'Y' when forward is vertical)."""
    ...


def join(name, parts, material_slots):
    """Join parts into one mesh per LOD, keep material indices (0 SF_Body, 1 SF_Lens_*), triangulate, merge by 0.5 mm,
    recalc normals outward, mark sharp by angle 35 degrees, UV0 box-projected into the atlas cells each part names."""
    ...


def bake_vertex_dirt(obj):
    """Vertex colour layer 'Col': R = dirt (up-facing normal.z > 0.5 gets 0.6-0.9; the lowest 0.6 m gets a ramp; lens
    gets a light film), G = edge wear (convex edges by dihedral angle), B = 0, A = 1. MATERIAL_LIBRARY.md convention."""
    ...


# ----------------------------------------------------------------------------------------------- the four types

def build_main(aid):
    a = ASSETS[aid]; top = a["dimensions"]["pole_top"]; d = top - 9.0
    lod = {}
    # LOD0
    base = [stepped_block("plinth", [(0.90, 0.90, 0.00, 0.30), (0.74, 0.74, 0.30, 0.65), (0.58, 0.58, 0.65, 0.90)]),
            prism("flange", 8, 0.20, 0.20, 0.90, 0.92), ...]  # 4 bolt caps 0.05
    mast = [prism("pole", 8, 0.13, 0.07, 0.92, top),                   # 0.26 -> 0.14 across flats
            ...,  # door 0.12 x 0.40 at 1.30 on +Y (footway side = Blender +Y = Unity -Z); id plate 0.40 x 0.25 at 2.35-2.60
            prism("jaali", 8, 0.16, 0.16, 2.80, 3.20),                 # atlas cell 11
            sweep_tube("arm", [Vector((0, 0, 8.30 + d)), Vector((0, -0.6, 8.85 + d)), Vector((0, -1.40, 8.80 + d)), Vector((0, -1.90, 8.75 + d))], 0.05, 6),
            ...,  # blade head 1.25 x 0.36 x 0.12 centred (0, -1.90, 8.75 + d); lens 0.95 x 0.24 at 8.68 + d (material 1)
            lathe("chhatri", [(0.20, top), (0.12, top + 0.25), (0.02, top + 0.45)], 8),
            prism("finial", 6, 0.015, 0.008, top + 0.45, top + 0.70),
            prism("status_ring", 8, 0.06, 0.06, 8.62 + d, 8.64 + d)]   # teal cell 23, under the head joint
    lod[0] = (base, mast)
    lod[1] = ...  # SPEC.md 2.1 LOD1 column
    lod[2] = ...  # SPEC.md 2.1 LOD2 column
    return lod


def build_res(aid):
    ...  # SPEC.md 2.2: foot 0.80, plinth 0.62, pole 0.175 a.f., rings 2.38/2.53/2.68, arm 1.0 + gusset at 6.95, diya shade lathe


def build_baz(aid):
    ...  # SPEC.md 2.3: plate 0.25 x 1.20 (4.40-5.60), junction box, arm at 5.30, brace, hooks at 0.45/0.92, hanger, hex lantern 4.50-4.95


def build_wall(aid):
    ...  # SPEC.md 2.4: plate 0.36 x 0.90 (3.05-3.95), cusped arch housing 0.30 x 0.80 x 0.22, hood, sill, corbels, arch lens


def assemble(aid, lod):
    """Root empty `<aid>` at the origin; `<aid>_Base_LODn` / `<aid>_Mast_LODn` (poles) or `<aid>_LODn` (wall fittings);
    empties EMIT_Main (+ DIR_Main child 1.0 m along the direction), GLOW_Main, POOL_Main, MOUNT_*, BRK_Pivot,
    ACCESS_Panel, SOCK_* at the manifest positions; COL_* boxes from the manifest, display 'WIRE', hide_render, in
    20_Collision as well. LMP-WALL-02 / LMP-MAIN-02: see the manifest's variant_of / mesh_of."""
    a = ASSETS[aid]
    root = bpy.data.objects.new(aid, None)
    for e in a["emitters"]:
        em = empty(e["node"], U2B(e["position"]), root, forward=U2B(e["direction"]))
        empty(e["direction_node"], U2B(e["position"]) + U2B(e["direction"]), em)
        empty(e["glow_node"], U2B(e["glow_position"]), root)
    for c in a["collision"]:
        cx, cy, cz = c["center"]; sx, sy, sz = c["size"]
        box(c["name"], U2B((cx, cy, cz)), Vector((sx, sz, sy)))
    ...
    return root


# ----------------------------------------------------------------------------------------------- checks (from the reopened file)

def checks(aid):
    """Measured against the manifest; each returns (ok, text) into stats.json:
    - triangles per LOD <= tri_budget (and reported against tri_target);
    - pivot: lowest vertex of LOD0 at z = 0 +- 1 mm (poles; wall fittings: plate back face at y = 0 +- 1 mm);
    - bounds inside the union of the COL_* boxes + 2 cm (nothing sticks out of its proxy);
    - EMIT_Main position and direction equal to the manifest within 5 mm / 0.5 degree, after an FBX round trip;
    - lens faces carry material index 1 only, and every LOD has lens faces;
    - no light-direction component above the horizontal (direction.z <= 0 in Blender);
    - scale 1, rotation identity on every mesh; no n-gons; no faces with area < 1 mm2; normals outward
      (closed parts: 100 % of normals away from the part centroid, CLAUDE.md rule for closed meshes);
    - poles: plinth half-width <= 0.45 (kerb offset 0.5 m); clear walk behind >= 1.5 m on the narrowest footway class;
    - bazaar: lantern bottom >= 4.50; wall lamp lowest point >= 3.00 (above 2.4 m door heads);
    - material count per asset = 2 (option A) and UVs inside 0..1 and inside their atlas cells (2 px padding)."""
    ...


def export_fbx(aid):
    """Select the root and its children (meshes, empties, COL_*), export FBX/<aid>.fbx:
    use_selection=True, object_types={'EMPTY','MESH'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
    bake_space_transform=True, axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True, mesh_smooth_type='FACE',
    add_leaf_bones=False, bake_anim=False, path_mode='STRIP' (textures are the shared atlas, not embedded).
    Same settings as Tools/blender/export_walkthrough.py:83. No lights, no cameras, no lightmap UVs."""
    ...


# ----------------------------------------------------------------------------------------------- review renders (his SHOW list)

# Engine per view: day/scale/arrangement views in Workbench (CONVENTIONS.md); night and dust views need emission and
# volume, so either Cycles CPU at 24 samples + denoise (the make_cars.py precedent) or Workbench + a PIL night/dust
# grade (the Atmosphere_v1 paint_over.py precedent). The keeper picks (BUILD_PLAN.md section 4). 1600 x 900 JPEG.
RENDERS = [
    # file,                              scene,          time,    engine,       what it shows
    ("01_family_day.jpg",                "lineup",       "day",   "workbench",  "all four types side by side, unlit daytime, 1.75 m pole + citizen MaleA/FemaleA"),
    ("02_family_night.jpg",              "lineup",       "night", "night",      "the same, illuminated, concept colours"),
    ("03_scale_main.jpg",                "scale",        "day",   "workbench",  "LMP-MAIN-01 with a citizen at the door, dimension lines"),
    ("04_scale_res.jpg",                 "scale",        "day",   "workbench",  "LMP-RES-01 with a citizen at the rings"),
    ("05_scale_bazaar.jpg",              "scale",        "day",   "workbench",  "LMP-BAZ-01 on a shop-house wall: shutter, awning zone 4.2 m, citizen"),
    ("06_scale_wall.jpg",                "scale",        "day",   "workbench",  "LMP-WALL-01 beside a 2.4 m door, citizen"),
    ("07_dust_main.jpg",                 "main_road",    "dusk",  "dust",       "dusty atmospheric look: haze from 30 m, lamps just on"),
    ("08_dust_bazaar.jpg",               "bazaar",       "night", "dust",       "night haze in the bazaar: glow halos in dust"),
    ("09_main_road_day.jpg",             "main_road",    "day",   "workbench",  "arterial 20 m, footways 3.5 m, both sides staggered 30 m"),
    ("10_main_road_night.jpg",           "main_road",    "night", "night",      "the same at night, pools 14 m"),
    ("11_residential_day.jpg",           "residential",  "day",   "workbench",  "street 12 m, footway 2.5 m, one side 30 m, 1.60 m clear walk marked"),
    ("12_residential_night.jpg",         "residential",  "night", "night",      "the same at night"),
    ("13_bazaar_day.jpg",                "bazaar",       "day",   "workbench",  "8 m shared lane, brackets alternating 25 m over shutters and awnings"),
    ("14_bazaar_night.jpg",              "bazaar",       "night", "night",      "the same at night"),
    ("15_wall_gali_day.jpg",             "gali",         "day",   "workbench",  "3 m gali, jharokhas at 40 m, plus a pol gate pair (LMP-WALL-02)"),
    ("16_wall_gali_night.jpg",           "gali",         "night", "night",      "the same at night"),
    ("17_lod_sheet.jpg",                 "lod",          "day",   "workbench",  "each type at LOD0 / LOD1 / LOD2 with triangle counts, plus COL_* wireframes"),
    ("18_nodes_sheet.jpg",               "nodes",        "day",   "workbench",  "pivot, EMIT_Main with direction arrow, GLOW/POOL, MOUNT, sockets, labelled"),
    ("19_closeups.jpg",                  "closeups",     "day",   "workbench",  "maintenance doors, junction box, mounting plates, bolts, jaali, dust and wear"),
]


def build_context(scene):
    """30_Context: ground and footway slabs at G3a sizes (Lib_Street_Footway / Kerb textures), kerb 0.15 m, simple
    facade boxes (or linked KesarSet_v2 shop-house fronts for the bazaar, read-only), the 1.75 m pole and linked
    citizens from CharacterApproval/KesarCitizens_v1 (read-only library links, LOD3). Lamps are placed with the
    MOUNTING.md rules (pivot, facing, 0.5 m kerb offset, wall plane), the same way the game's placer will."""
    ...


def render_all(which):
    ...


def main():
    reset_scene()
    for aid, fn in (("LMP-MAIN-01", build_main), ("LMP-MAIN-02", build_main), ("LMP-RES-01", build_res),
                    ("LMP-BAZ-01", build_baz), ("LMP-WALL-01", build_wall)):
        assemble(aid, fn(aid))
    ...  # LMP-WALL-02 as a linked-duplicate variant raised 0.50 m
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT / "KesarStreetlights_v1.blend"))
    # reopen and check from the saved file, then export and render
    bpy.ops.wm.open_mainfile(filepath=str(OUT / "KesarStreetlights_v1.blend"))
    stats = {aid: checks(aid) for aid in ASSETS}
    (OUT / "stats.json").write_text(json.dumps(stats, indent=1))
    for aid in ASSETS:
        if not ASSETS[aid].get("mesh_of"):
            export_fbx(aid)
    mode = ARGS[ARGS.index("--renders") + 1] if "--renders" in ARGS else "day"
    render_all(mode)


if __name__ == "__main__":
    main()
