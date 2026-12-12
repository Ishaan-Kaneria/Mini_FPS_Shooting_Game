"""Builds and exports the six-prop physics prototype (BuildingApproval/PHYSICS_INTERIORS_PROPOSAL.md, section 7; approved by
Ishaan 2026-12-08): the approved v7 bungalow as the room, and a vase, three books, a laptop, a television, a dining chair
and a wooden cupboard as separate, damage-ready props.

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/export_physics_proto.py -- BuildingApproval/KesarBungalow_v7_baseline Assets/FPSKit_Generated/PhysicsProto/Source

Writes, into the (git-ignored) output folder:
- Bungalow.fbx: the v7 model as it was reviewed (textures embedded), door leaves posed open (bolted leaf shut), the
  plan's collision boxes as COL_ meshes, minus the TV and the dining chair the props replace; WT_Spawn.
- Props.fbx: every prop as PROP_<id> (an empty at the prop's floor or wall pivot) with PART_<role> children, each its own
  mesh with its own pivot (the laptop lid and the cupboard doors at their hinges), and FRAG_<id>_<n> pre-cut pieces for the
  vase under FRAGSET_<id>.
- props.json: the data-driven spec of each prop (physics class, material, mass, centre of mass, durability, damage stages,
  parts and what each does at each stage, mount, screen, doors, contents).
- Screen_*.png, VaseCracked.png: state textures (screens on, distorted, cracked, dead; the cracked glaze).
Never saves the source .blend.
"""
import json
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import interior_library as IL  # noqa: E402

argv = sys.argv[sys.argv.index('--') + 1:]
ROOT, OUT = Path(argv[0]).resolve(), Path(argv[1]).resolve()
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(ROOT / 'MODEL' / 'KesarBungalow.blend'))
S = bpy.context.scene
GF = 0.45
IL.MERGE = True

# ---------------------------------------------------------------------- the room: v7, minus what the props replace
REPLACE = [('GF_wall_screen_', (-1.09, 11.4)), ('GF_chair_', (-3.0, 13.5))]
for prefix, (x, y) in REPLACE:
    for o in list(bpy.data.objects):
        if o.name.startswith(prefix) and abs(o.location.x - x) < 0.05 and abs(o.location.y - y) < 0.05:
            bpy.data.objects.remove(o, do_unlink=True)
for o in bpy.data.objects:                                     # door leaves open in daily use, the bolted one shut
    if o.name.startswith('HINGE_') and not o.get('normally_shut'):
        o.rotation_euler.z += math.radians(o['open_deg'])


def unique_users():
    for o in bpy.data.objects:
        if o.type == 'MESH' and o.data.users > 1:
            pass


# ---------------------------------------------------------------------- props
PROPS = bpy.data.collections.new('Props'); S.collection.children.link(PROPS)
SPEC = []


def part(parent, role, M, loc=(0, 0, 0), name=None):
    me = M.build(f'{parent.name}_{role}')
    o = bpy.data.objects.new(name or f'PART_{parent.name[5:]}_{role}', me)
    PROPS.objects.link(o)
    o.parent = parent
    o.location = loc
    return o


def prop(pid, loc, rot=0.0):
    e = bpy.data.objects.new(f'PROP_{pid}', None)
    PROPS.objects.link(e)
    e.location = loc; e.rotation_euler = (0, 0, math.radians(rot))
    e.empty_display_size = 0.2
    return e


def box(M, mat, x0, y0, z0, x1, y1, z1, r=0.004):
    IL.block(M, mat, ((x0 + x1) / 2, (y0 + y1) / 2, z0), (x1 - x0, y1 - y0, z1 - z0), r=r, seg=0, vseg=0, flat_bottom=True)


# 1. vase: glazed terracotta, on the living-room coffee table, with eight pre-cut pieces
VASE_PROF = [(0.05, 0.0), (0.085, 0.04), (0.11, 0.12), (0.105, 0.2), (0.065, 0.27), (0.055, 0.3), (0.07, 0.33)]
clay = IL.material('clay', 'terracotta')
vz = GF + 0.4
v = prop('vase', (-3.95, 10.0, vz))
M = IL.Mesh(); IL.lathe(M, clay, (0, 0, 0), VASE_PROF, sides=12); IL.disc(M, clay, (0, 0, 0.002), 0.05, sides=12, facing='+z')
part(v, 'body', M)
fs = bpy.data.objects.new('FRAGSET_vase', None); PROPS.objects.link(fs); fs.parent = v
frags = []
SECT, BANDS, TH = 4, 2, 0.008


def r_at(z):
    for (r0, z0), (r1, z1) in zip(VASE_PROF, VASE_PROF[1:]):
        if z0 <= z <= z1:
            return r0 + (r1 - r0) * (z - z0) / max(z1 - z0, 1e-6)
    return VASE_PROF[-1][0]


k = 0
for b in range(BANDS):
    za, zb = 0.33 * b / BANDS, 0.33 * (b + 1) / BANDS
    zs = [za + (zb - za) * t / 3 for t in range(4)]
    for s_ in range(SECT):
        a0, a1 = 2 * math.pi * s_ / SECT, 2 * math.pi * (s_ + 1) / SECT
        angs = [a0 + (a1 - a0) * t / 3 for t in range(4)]
        M = IL.Mesh(); base = 0
        # outer and inner grids, then side, top and bottom walls: a closed thick shell piece
        grid = {}
        for side, dr in (('o', 0.0), ('i', -TH)):
            for zi, z in enumerate(zs):
                for ai, a in enumerate(angs):
                    rr = r_at(z) + dr
                    grid[(side, zi, ai)] = len(M.v); M.v.append((rr * math.cos(a), rr * math.sin(a), z))
        def F(*keys, flip=False):
            idx = [grid[k_] for k_ in keys]
            M.face(idx[::-1] if flip else idx, clay, [(0, 0), (1, 0), (1, 1), (0, 1)][:len(idx)])
        for zi in range(3):
            for ai in range(3):
                F(('o', zi, ai), ('o', zi, ai + 1), ('o', zi + 1, ai + 1), ('o', zi + 1, ai))
                F(('i', zi, ai), ('i', zi, ai + 1), ('i', zi + 1, ai + 1), ('i', zi + 1, ai), flip=True)
        for zi in range(3):                                       # the two cut sides
            F(('o', zi, 0), ('o', zi + 1, 0), ('i', zi + 1, 0), ('i', zi, 0))
            F(('o', zi, 3), ('i', zi, 3), ('i', zi + 1, 3), ('o', zi + 1, 3))
        for ai in range(3):                                       # top and bottom rims of the piece
            F(('o', 0, ai), ('i', 0, ai), ('i', 0, ai + 1), ('o', 0, ai + 1))
            F(('o', 3, ai), ('o', 3, ai + 1), ('i', 3, ai + 1), ('i', 3, ai))
        me = M.build(f'FRAG_vase_{k}')
        cx = sum(p[0] for p in M.v) / len(M.v); cy = sum(p[1] for p in M.v) / len(M.v); cz = sum(p[2] for p in M.v) / len(M.v)
        me.transform(Matrix.Translation((-cx, -cy, -cz)))          # each piece pivots on its own centre
        o = bpy.data.objects.new(f'FRAG_vase_{k}', me); PROPS.objects.link(o); o.parent = fs; o.location = (cx, cy, cz)
        frags.append(o.name); k += 1
SPEC.append(dict(id='vase', cls='movable', material='ceramic', mass=2.2, com=[0, 0, 0.11], hp=40, threshold=1.5, hit_scale=0.9, v_safe=1.2, fall_scale=1.3,
                 stages=[dict(at=0.7, effect='scuff'), dict(at=0.4, effect='crack_texture', texture='VaseCracked.png'),
                         dict(at=0.0, effect='shatter')], fragments=frags, grabbable=True))

# 2. books: three on the dining table (two stacked, one standing)
paper, cloth = IL.fl('paper'), IL.material('fabric', 'cotton_indigo', 0.3)
tz = GF + 0.75
for i, (x, y, z, rz, col) in enumerate(((-3.95, 14.1, tz, 10, 'cotton_indigo'), (-3.93, 14.1, tz + 0.035, -5, 'cotton_maroon'),
                                         (-3.6, 14.45, tz, 80, 'cotton_green'))):
    b = prop(f'book_{i + 1}', (x, y, z), rz)
    cv = IL.material('fabric', col, 0.3)
    M = IL.Mesh(); box(M, paper, -0.1, -0.135, 0.004, 0.098, 0.135, 0.03); part(b, 'pages', M)
    M = IL.Mesh(); box(M, cv, -0.105, -0.14, 0.0, 0.1, 0.14, 0.004); box(M, cv, -0.105, -0.14, 0.004, -0.1, 0.14, 0.03)
    part(b, 'cover_back', M)
    M = IL.Mesh(); box(M, cv, -0.105, -0.14, 0.0, 0.1, 0.14, 0.004); part(b, 'cover_front', M, loc=(0, 0, 0.03))
    SPEC.append(dict(id=f'book_{i + 1}', cls='movable', material='paper', mass=0.7, com=[0, 0, 0.017], hp=30, threshold=2.0,
                     hit_scale=0.6, v_safe=2.5, fall_scale=0.4, stages=[dict(at=0.6, effect='scuff'), dict(at=0.3, effect='tear', tint=0.75),
                                          dict(at=0.0, effect='detach', parts=['cover_front'])], grabbable=True))

# 3. laptop: open on the dining table, lid on its hinge, a screen with on / cracked / dead states
alu, blk = IL.fl('steel'), IL.fl('black')
lp = prop('laptop', (-3.3, 14.2, tz), 200)
M = IL.Mesh(); box(M, alu, -0.165, -0.115, 0, 0.165, 0.115, 0.018); box(M, blk, -0.14, -0.03, 0.018, 0.14, 0.09, 0.0195)
part(lp, 'base', M)
lid = bpy.data.objects.new('PART_laptop_lid', IL.Mesh().build('empty_lid')); PROPS.objects.link(lid)
M = IL.Mesh(); box(M, alu, -0.165, -0.004, 0, 0.165, 0.004, 0.22)
lid.data = M.build('laptop_lid'); lid.parent = lp; lid.location = (0, 0.115, 0.018); lid.rotation_euler = (math.radians(-15), 0, 0)
M = IL.Mesh(); IL.quad(M, IL.fl('screen'), (-0.15, -0.0045, 0.012), (0.15, -0.0045, 0.012), (0.15, -0.0045, 0.208), (-0.15, -0.0045, 0.208))
scr = bpy.data.objects.new('PART_laptop_screen', M.build('laptop_screen')); PROPS.objects.link(scr); scr.parent = lid
SPEC.append(dict(id='laptop', cls='movable', material='electronics', mass=1.8, com=[0, -0.02, 0.012], hp=35, threshold=2.0,
                 hit_scale=0.8, v_safe=1.5, fall_scale=1.2, screen='screen', stages=[dict(at=0.7, effect='scuff'), dict(at=0.45, effect='screen', state='cracked'),
                                                       dict(at=0.2, effect='screen', state='dead'),
                                                       dict(at=0.0, effect='detach', parts=['lid'])],
                 hinge=dict(part='lid', axis='x', min=-110, max=0), grabbable=True))

# 4. television: on its wall bracket in the living room (mounted), screen states
tv = prop('tv', (-1.06, 11.4, GF + 1.0), 270)
M = IL.Mesh(); box(M, blk, -0.6, -0.035, 0, 0.6, 0.0, 0.7, r=0.01); part(tv, 'panel', M)
M = IL.Mesh(); IL.quad(M, IL.fl('screen'), (-0.58, -0.0362, 0.02), (0.58, -0.0362, 0.02), (0.58, -0.0362, 0.68), (-0.58, -0.0362, 0.68))
part(tv, 'screen', M)
M = IL.Mesh(); box(M, IL.fl('steel'), -0.15, 0.0, 0.2, 0.15, 0.03, 0.5); part(tv, 'bracket', M)
SPEC.append(dict(id='tv', cls='mounted', material='electronics', mass=12.0, com=[0, -0.02, 0.35], hp=60, threshold=6.0, hit_scale=0.7, v_safe=1.5, fall_scale=1.0,
                 screen='screen', mount=dict(break_impulse=90.0, keep_parts=['bracket']),
                 stages=[dict(at=0.75, effect='scuff'), dict(at=0.55, effect='screen', state='distorted'),
                         dict(at=0.3, effect='screen', state='cracked'), dict(at=0.1, effect='screen', state='dead'),
                         dict(at=0.0, effect='unmount')]))

# 5. dining chair: seat, back and two front legs as separate parts (the back carries the back legs)
wood, cot = IL.material('wood', 'sheesham_honey', 0.3), IL.material('fabric', 'cotton_beige', 0.3)
ch = prop('chair', (-3.0, 13.5, GF), 180)
W, D, SH, HT = 0.45, 0.45, 0.46, 0.92
M = IL.Mesh(); box(M, wood, -W / 2 + 0.01, -D / 2 + 0.01, SH - 0.07, W / 2 - 0.01, D / 2 - 0.01, SH - 0.02)
IL.block(M, cot, (0, -0.01, SH - 0.025), (W - 0.04, D - 0.06, 0.05), r=0.025, puff=0.012, seg=1, vseg=1)
part(ch, 'seat', M)
M = IL.Mesh()
for sx in (-1, 1):
    box(M, wood, sx * (W / 2 - 0.025) - 0.02, D / 2 - 0.05, 0, sx * (W / 2 - 0.025) + 0.02, D / 2 - 0.005, HT)
box(M, wood, -W / 2 + 0.01, D / 2 - 0.045, HT - 0.1, W / 2 - 0.01, D / 2 - 0.01, HT - 0.02)
for k_ in (-1, 0, 1):
    box(M, wood, k_ * 0.1 - 0.017, D / 2 - 0.04, SH + 0.05, k_ * 0.1 + 0.017, D / 2 - 0.022, HT - 0.1)
part(ch, 'back', M)
for sx, nm in ((-1, 'leg_l'), (1, 'leg_r')):
    M = IL.Mesh(); box(M, wood, -0.02, -0.02, 0, 0.02, 0.02, SH - 0.07)
    part(ch, nm, M, loc=(sx * (W / 2 - 0.025), -D / 2 + 0.03, 0))
SPEC.append(dict(id='chair', cls='movable', material='wood', mass=6.0, com=[0, 0.02, 0.4], hp=50, threshold=4.0, hit_scale=0.5, v_safe=3.0, fall_scale=0.3,
                 stages=[dict(at=0.7, effect='scuff'), dict(at=0.4, effect='detach', parts=['leg_l']),
                         dict(at=0.0, effect='detach', parts=['leg_r', 'back'])]))

# 6. wooden cupboard: body, two hinged doors, four contents (folded clothes, a tin, a box), in the living room's south corner
cb = prop('cupboard', (-1.75, 8.37, GF), 180)
CW, CD, CH = 0.9, 0.5, 1.8
tw = IL.material('wood', 'sheesham_teak', 0.3)
M = IL.Mesh()
box(M, tw, -CW / 2, -CD / 2, 0.0, CW / 2, CD / 2, 0.08)                   # plinth
box(M, tw, -CW / 2, -CD / 2, CH - 0.03, CW / 2, CD / 2, CH)                # top
for sx in (-1, 1):
    box(M, tw, sx * CW / 2 - (0.02 if sx > 0 else 0), -CD / 2, 0.08, sx * CW / 2 + (0.02 if sx < 0 else 0), CD / 2, CH - 0.03)
box(M, tw, -CW / 2 + 0.02, CD / 2 - 0.015, 0.08, CW / 2 - 0.02, CD / 2, CH - 0.03)   # back
for zz in (0.5, 0.95, 1.4):
    box(M, tw, -CW / 2 + 0.02, -CD / 2 + 0.02, zz, CW / 2 - 0.02, CD / 2 - 0.015, zz + 0.02)
part(cb, 'body', M)
for sx, nm in ((-1, 'door_l'), (1, 'door_r')):
    M = IL.Mesh(); x0, x1 = (0.0, CW / 2 - 0.005) if sx < 0 else (-(CW / 2 - 0.005), 0.0)
    box(M, tw, x0, -0.02, 0.0, x1, 0.0, CH - 0.11)
    IL.block(M, IL.fl('brass'), ((x1 - 0.04) if sx < 0 else (x0 + 0.04), -0.03, 0.85), (0.02, 0.015, 0.12), r=0.004, seg=0, vseg=0, flat_bottom=True)
    part(cb, nm, M, loc=(sx * CW / 2, -CD / 2, 0.08))
contents = []
for i, (x, z, w, h, mat) in enumerate(((-0.22, 0.52, 0.32, 0.12, IL.material('fabric', 'cotton_maroon', 0.3)),
                                        (0.18, 0.52, 0.3, 0.16, IL.material('fabric', 'cotton_green', 0.3)),
                                        (-0.15, 0.97, 0.28, 0.2, IL.fl('steel')), (0.2, 1.42, 0.26, 0.18, IL.fl('paper')))):
    M = IL.Mesh(); box(M, mat, -w / 2, -0.14, 0, w / 2, 0.14, h)
    part(cb, f'content_{i}', M, loc=(x, 0.02, z))
    contents.append(f'content_{i}')
SPEC.append(dict(id='cupboard', cls='heavy', material='wood', mass=55.0, com=[0, 0.05, 0.95], hp=120, threshold=10.0, hit_scale=0.5, v_safe=2.0, fall_scale=0.4,
                 doors=dict(parts=['door_l', 'door_r'], open_deg=[100, -100]), contents=contents,
                 stages=[dict(at=0.7, effect='scuff'), dict(at=0.4, effect='doors_open'), dict(at=0.15, effect='detach', parts=['door_r']),
                         dict(at=0.0, effect='spill')], spill_tilt_deg=35))

# ---------------------------------------------------------------------- state textures
def save_png(name, rgb):
    n = rgb.shape[0]
    im = bpy.data.images.new(name, rgb.shape[1], n, alpha=False)
    px = np.ones((n, rgb.shape[1], 4), np.float32); px[..., :3] = np.clip(rgb, 0, 1)
    im.pixels.foreach_set(px.ravel()); im.filepath_raw = str(OUT / name); im.file_format = 'PNG'; im.save()


n = 256
y, x = np.mgrid[0:n, 0:n] / n
on = np.stack([0.15 + 0.5 * y, 0.35 + 0.35 * np.sin(x * 6) ** 2, 0.55 + 0.3 * (1 - y)], -1)           # a calm on-screen picture
save_png('Screen_On.png', on)
bands = on.copy(); rows = (np.sin(y * 90) > 0.6)[..., None]
bands = np.where(rows, np.stack([0.9 * np.ones_like(x), 0.2 * x, 0.8 * (1 - x)], -1), bands * 0.8)
save_png('Screen_Distorted.png', bands)
rng = np.random.default_rng(7)
crack = np.zeros((n, n))
cx, cy = 0.62 * n, 0.45 * n
for a in np.linspace(0, 2 * math.pi, 11, endpoint=False) + rng.uniform(0, 0.4, 11):  # radial cracks with wandering lines
    px_, py_ = cx, cy
    for step in range(120):
        a += rng.uniform(-0.25, 0.25); px_ += math.cos(a) * 1.5; py_ += math.sin(a) * 1.5
        if 0 <= px_ < n and 0 <= py_ < n:
            crack[int(py_), int(px_)] = 1
            if int(px_) + 1 < n: crack[int(py_), int(px_) + 1] = 1
cracked = np.where(crack[..., None] > 0, 0.95, on * 0.55)
save_png('Screen_Cracked.png', cracked)
save_png('Screen_Dead.png', np.where(crack[..., None] > 0, 0.35, 0.03) * np.ones((n, n, 3)))
t = IL._dt()
clayrgb = np.array(IL.FLAT['terracotta']) * (0.75 + 0.3 * t['clay'][..., None])
cr = np.zeros((IL.TEX, IL.TEX)); r2 = np.random.default_rng(9)
for _ in range(5):
    px_, py_, a = r2.uniform(0, IL.TEX), r2.uniform(0, IL.TEX), r2.uniform(0, 6.28)
    for step in range(260):
        a += r2.uniform(-0.3, 0.3); px_ = (px_ + math.cos(a) * 1.4) % IL.TEX; py_ = (py_ + math.sin(a) * 1.4) % IL.TEX
        cr[int(py_), int(px_)] = 1
save_png('VaseCracked.png', np.where(cr[..., None] > 0, 0.12, clayrgb))

# ---------------------------------------------------------------------- spawn and export
sp = bpy.data.objects.new('WT_Spawn', None); S.collection.objects.link(sp); sp.location = (-2.3, 11.6, GF)


def export(path, objs):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        try:
            o.hide_set(False); o.select_set(True)
        except RuntimeError:
            pass
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={'MESH', 'EMPTY'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, axis_forward='-Z', axis_up='Y',
                             mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='COPY',
                             embed_textures=True, use_custom_props=False)


for lc in bpy.context.view_layer.layer_collection.children:
    if lc.name not in ('00_Module_Library', '14b_Routes', '14c_Anchors', '15_Review_Cameras'):
        lc.exclude = False
bpy.context.view_layer.update()
drop = ('14b_Routes', '14c_Anchors', '15_Review_Cameras', '00_Module_Library', 'Props')
room = [o for c in bpy.data.collections if c.name not in drop for o in c.objects
        if o.type in ('MESH', 'EMPTY') and not (o.name.startswith('COL_') and o.name.endswith('_door'))] + [sp]
room = [o for o in room if o.name in bpy.context.view_layer.objects]
export(OUT / 'Bungalow.fbx', room)
export(OUT / 'Props.fbx', list(PROPS.objects))
(OUT / 'props.json').write_text(json.dumps(dict(props=SPEC, note='Blender coordinates (x east, y north, z up); the FBX carries '
                                               'every pivot, so Unity reads transforms from the model, never from here.'), indent=1))
print('PHYSPROTO', len(room), 'room objects,', len(PROPS.objects), 'prop objects,', len(SPEC), 'props')
