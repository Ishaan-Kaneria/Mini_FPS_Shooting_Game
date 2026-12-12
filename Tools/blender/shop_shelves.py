"""Every display item a pickable unit (Inspection v5d, his brief 2026-12-10: "I want to pick every display item"; "use
relevant items per shops").

The inspection shops' racks were one grouped mesh each (decorative stock). Here, inside Blender during the inspection
export, each display rack of an open shop is rebuilt the Kirana v3 way (.claude/skills/kesar-shop-interactions):
- the rack keeps its frame and shelves, with NO goods baked into it;
- every facing a customer sees is its own closed unit (PICK_<shop>_<rack>_s<shelf>_<n>), and the stock behind it in
  the same column is its own units (_b1.._b3, at most 4 deep), so what looks available is exactly what the ledger holds;
- cloth pigeonholes: every folded piece is a unit, the stack's top piece first (_b<k> are the pieces below);
- the products come only from the shop's own trade (TRADE_PLANS / TRADE_CLOTH): no groceries outside the kiranas.

split(key, shop_id, trade, link, keep, gf) -> picks (the same records shop_goods.build makes for the counter goods).
The kirana prototype (export_kirana_proto.py, approved v3) is not touched: its split stays its own.
"""
import json
import random
import re
from pathlib import Path

from mathutils import Matrix, Vector

import interior_library_set as S
import interior_library_shop as SH
from interior_library import Mesh

DEPTH_CAP = 4                          # units per column (front + 3 behind): memory, and what a customer reaches

# each trade's rack planograms (top shelf first), only the trade's own goods
SH.CATS.update({
    'ph_care': ('small', ['soap_luma', 'soap_aroha', 'paste_danta', 'shampoo_kesh']),          # a chemist sells these
    'farsan': ('packet', ['snack_chevdo', 'snack_gathiya', 'rusk_khari', 'papad']),
    'sweet_box': ('carton', ['snack_chevdo', 'snack_gathiya', 'rusk_khari']),
})
TRADE_PLANS = {
    'pharmacy': ['ph_bulk', 'pharma', 'pharma', 'pharma_bottle', 'pharma', 'ph_care'],
    'stationery': ['st_bulk', 'stationery', 'stationery', 'stationery', 'stationery', 'stationery'],
    'hardware': ['hw_bulk', 'hardware', 'hardware', 'paint', 'hardware', 'paint'],
    'electronics': ['el_bulk', 'electronics', 'electronics', 'electronics', 'el_misc', 'electronics'],
    'sweets': ['sweet_box', 'farsan', 'farsan', 'sweet_box', 'farsan', 'farsan'],
}
# the kiranas keep their grocery planograms (rack param 'plan')

_ATL = (Path(__file__).resolve().parent / 'shop_atlas.py').read_text(encoding='utf-8')
PNAME = {m[0]: f'{m[1].title()} {m[2]}'.strip() for m in re.findall(r"\('(\w+)', '([^']*)', '([^']*)'", _ATL)}
PRICE_BY_CAT = {'staples': 65, 'oil': 180, 'tea': 60, 'care': 45, 'snack': 20, 'spice': 55, 'misc': 15, 'drinks': 30, 'bulk': 240,
                'pharma': 35, 'pharma_bottle': 95, 'ph_bulk': 300, 'ph_care': 50, 'stationery': 40, 'st_bulk': 220, 'paint': 260,
                'hardware': 60, 'hw_bulk': 400, 'electronics': 280, 'el_misc': 60, 'el_bulk': 900, 'farsan': 70, 'sweet_box': 180}
CLOTH = {   # colour material -> (name, price) by trade
    'cloth': {'cloth_saffron': ('cotton fabric 1 m, saffron', 120), 'cloth_pink': ('printed fabric 1 m, pink', 160),
              'cloth_teal': ('silk dupatta, teal', 450), 'cloth_cream': ('cotton saree, cream', 850)},
    'tailor': {'cloth_saffron': ('shirting 1 m, saffron', 140), 'cloth_pink': ('lining cloth 1 m, pink', 80),
               'cloth_teal': ('suiting 1 m, teal', 380), 'cloth_cream': ('shirting 1 m, cream', 140)},
}


def _phone(p):
    U = Mesh(); W, D, h = p.get('width', 0.075) / 2, p.get('depth', 0.155) / 2, p.get('height', 0.01)
    S.box(U, S.tint('black_rubber'), (-W, -D, 0, W, D, h))
    S.box(U, S.tint('steel_dark'), (-W + 0.004, -D + 0.008, h, W - 0.004, D - 0.008, h + 0.001), skip=('bottom',))
    return U


SHARED = {}


def _shared(U):
    """v5d (memory: 10,000 unit meshes): the unit moved to its own origin (its lowest front-left corner) and one mesh
    shared by every identical pack, so a shelf of the same product is one mesh drawn many times."""
    ox = min(v[0] for v in U.v); oy = min(v[1] for v in U.v); oz = min(v[2] for v in U.v)
    U.v = [(v[0] - ox, v[1] - oy, v[2] - oz) for v in U.v]
    key = (tuple((round(v[0], 3), round(v[1], 3), round(v[2], 3)) for v in U.v), tuple(str(f) for f in U.f), str(U.m), str(U.uv), tuple(getattr(x, 'name', str(x)) for x in U.slots))
    h = hash(key)
    if h not in SHARED:
        SHARED[h] = U.build(f'UNIT_{len(SHARED):05d}')
    return SHARED[h], (ox, oy, oz)


def _params(o, fn):
    """The rack's own build parameters (stored by building_model), with the library function's defaults."""
    import inspect
    p = {k: v.default for k, v in inspect.signature(fn).parameters.items() if v.default is not inspect.Parameter.empty}
    try:
        p.update(json.loads(o.get('lib_params') or '{}'))
    except ValueError:
        pass
    return p


def _row(fronts, rng, x0, x1, y0, y1, z, hmax, cat, fill, tidy):
    """One shelf, Kirana v3's split_row: runs of facings, each facing a closed unit, up to DEPTH_CAP units deep."""
    shape, prods = SH.CATS[cat]
    w0, h0, d0 = SH.SHAPES[shape]
    x = x0 + 0.01
    run = 0
    while x < x1 - w0 * 0.9:
        pid = 'pack_' + rng.choice(prods)
        sc = rng.uniform(0.85, 1.15)
        w, h, dd = w0 * sc, min(hmax, h0 * rng.uniform(0.85, 1.15)), d0
        n = rng.choice([1, 2, 2, 3, 3, 4])
        span = min(n * w, x1 - x - 0.01)
        n = max(1, int(span / w + 1e-6)); span = n * w
        if span < w * 0.9:
            break
        if rng.random() > fill:
            x += span + 0.02; continue
        yf = y0 + 0.01 + (1 - tidy) * rng.uniform(0.0, 0.04)
        run += 1
        rnd = shape in ('bottle', 'tin')
        depth = 2 * w * 0.45 if rnd else dd
        behind = max(0, min(DEPTH_CAP - 1, int((y1 - (yf + depth + 0.006)) / (depth + 0.004))))
        for j in range(n):
            a = x + w * j; b = a + w; cx = (a + b) / 2
            units = []
            for k in range(1 + behind):
                U = Mesh(); yb = yf + k * (depth + 0.004 if k else 0) + (0.006 if k else 0)
                if rnd:
                    r = w * 0.45; f0 = len(U.f)
                    prof = [(r, 0.0), (r, h * 0.7), (r * 0.45, h * 0.85), (r * 0.4, h)] if shape == 'bottle' else [(r, 0.0), (r, h)]
                    SH.lathe(U, S.tint('pack_white'), (cx, yb + r, z), prof, sides=8)
                    SH.wrap_cell(U, f0, pid, 0.0, h * 0.7 if shape == 'bottle' else h)
                else:
                    SH.label_box(U, pid, (a + 0.003, yb, z, b - 0.003, min(y1, yb + dd), z + h), skip=())
                units.append(U)
            fronts.append((pid, cat, units, run))
        x += span + rng.uniform(0.004, 0.02 + (1 - tidy) * 0.03)


def _bare_rack(p):
    """kirana_rack's frame and shelves, no stock."""
    M = Mesh(); W, D = p['width'] / 2, p['depth'] / 2; wear = p.get('wear', 0.2)
    if p.get('frame') == 'steel':
        st = S.tint('steel_dark', wear)
        for sx in (-1, 1):
            for sy in (-1, 1):
                S.box(M, st, (sx * W - (0.035 if sx > 0 else 0), sy * D - (0.035 if sy > 0 else 0), 0, sx * W + (0.0 if sx > 0 else 0.035),
                              sy * D + (0.0 if sy > 0 else 0.035), p['height']), skip=('bottom',))
        sm = S.tint('steel', wear)
    else:
        sm = S.wood(p.get('finish', 'sheesham_teak'), wear)
        for x in (-W, W - 0.025):
            S.box(M, sm, (x, -D, 0, x + 0.025, D, p['height']), skip=('bottom',))
        S.box(M, sm, (-W, D - 0.012, 0, W, D, p['height']), skip=('bottom', '+y'))
    zs = [0.06 + k * (p['height'] - 0.12) / p['shelves'] for k in range(p['shelves'] + 1)]
    for z in zs:
        S.box(M, sm, (-W + 0.025, -D, z - 0.022, W - 0.025, D - 0.012, z), skip=('bottom',) if z > 0.1 else ())
        if z > 0.1 and z < zs[-1] - 0.01:
            S.box(M, S.tint('pack_white'), (-W + 0.025, -D - 0.004, z - 0.03, W - 0.025, -D, z), skip=('bottom', 'top', '+y'))
    return M, zs


def _bare_cloth(p):
    M = Mesh(); W, D = p['width'] / 2, p['depth'] / 2
    wd = S.wood(p.get('finish', 'sheesham_teak'), p.get('wear', 0.2))
    for x in (-W, W - 0.025, -0.0125):
        S.box(M, wd, (x, -D, 0, x + 0.025, D, p['height']), skip=('bottom',))
    S.box(M, wd, (-W, D - 0.012, 0, W, D, p['height']), skip=('bottom', '+y'))
    zs = [0.06 + k * (p['height'] - 0.12) / p['shelves'] for k in range(p['shelves'] + 1)]
    for z in zs:
        S.box(M, wd, (-W + 0.025, -D, z - 0.02, W - 0.025, D - 0.012, z), skip=('bottom',) if z > 0.1 else ())
    return M, zs


def _access(o, gf):
    """The customer's standing box in front of the rack (plan metres), and the goods' facing (the rack's front, its -y)."""
    mw = o.matrix_world
    W, D = o.dimensions.x / 2, o.dimensions.y / 2
    pts = [mw @ Vector((sx * (W + 0.15), -D - dy, 0)) for sx in (-1, 1) for dy in (0.05, 1.2)]
    f = (mw.to_3x3() @ Vector((0, -1, 0))).normalized()
    return ([min(q.x for q in pts), min(q.y for q in pts), gf - 0.1, max(q.x for q in pts), max(q.y for q in pts), gf + 0.6],
            [round(f.x, 3), round(f.y, 3)])


DRINKS = {'pharmacy': ['ph_ors', 'ph_ors', 'ph_cough'], 'default': ['cola_basin', 'lemon_nimbu', 'cola_basin']}
WALL_CATS = {'chai': {'misc': 'snack'}}                     # what a trade's wall shelves may carry instead
PHONE = ('Vani Talk 5 phone', 8999)


def _cooler(o, trade, key, out, shop_id):
    """The drinks cooler's bottles: 4 shelves x 5 across x 3 deep, every bottle its own unit (the cabinet kit hangs the
    glass door; the cooler body is rebuilt without its baked bottles)."""
    p = _params(o, SH.visi_cooler)
    p.update(door=False, stock=False)
    me = SH.visi_cooler(**{k: v for k, v in p.items() if k in ('width', 'depth', 'height', 'brand', 'variant', 'lod', 'door', 'stock')}).build(o.data.name + '_nostock')
    W, D = p['width'] / 2, p['depth'] / 2
    pids = DRINKS.get(trade, DRINKS['default'])
    rk = o.name[3:]
    for r in range(4):
        z = 0.2 + r * 0.36
        pid = pids[r % len(pids)]
        for j in range(5):
            cx = -W + 0.09 + j * 0.105
            units = []
            for k in range(3):
                U = Mesh(); rr = 0.035; f0 = len(U.f)
                SH.lathe(U, S.tint('pack_white'), (cx, -D + 0.12 + k * 0.085, z), [(rr, 0.0), (rr, 0.18), (rr * 0.45, 0.22), (rr * 0.4, 0.26)], sides=8)
                SH.wrap_cell(U, f0, 'pack_' + pid, 0.0, 0.18)
                units.append(U)
            out.append((f'PICK_{key}_{rk}_r{r + 1}_{j + 1}', units, PNAME.get(pid, pid), f'{trade}.{pid}', PRICE_BY_CAT['drinks'] if trade != 'pharmacy' else 30,
                        f'{shop_id}/{rk}/r{r + 1}'))
    return me


# 2026-12-12 (his brief: make the freezer work): ice-cream tubs, one flavour per row of the chest. Plain flavour colours
# (the shop atlas has no free cell for printed lids yet); the lid hinge gates them (pick 'behind').
ICE = [('ice_vanilla', 'Vanilla ice cream tub', 'pack_white'), ('ice_mango', 'Mango ice cream tub', 'pack_yellow'),
       ('ice_kesar_pista', 'Kesar pista ice cream tub', 'pack_green'), ('ice_choco', 'Chocolate ice cream tub', 'tea_brown')]
ICE_PRICE = 60


def _freezer(o, trade, key, out, shop_id):
    """The chest freezer's tubs: 4 flavour rows across the chest, 3 columns along it, each column 2 tubs high; every tub
    its own unit, behind the cabinet kit's lift-up lid."""
    p = _params(o, SH.freezer_chest)
    me = SH.freezer_chest(**{k: v for k, v in p.items() if k in ('width', 'depth', 'height', 'brand', 'lod')}, lid=False, stock=False).build(o.data.name + '_open')
    W, D = p['width'] / 2, p['depth'] / 2
    rk = o.name[3:]
    rr, th = 0.055, 0.11
    nx = 3
    for r, (pid, label, colour) in enumerate(ICE):
        cy = -D + 0.03 + (r + 0.5) * (p['depth'] - 0.06) / len(ICE)
        for j in range(nx):
            cx = -W + 0.03 + (j + 0.5) * (p['width'] - 0.06) / nx
            units = []
            for k in reversed(range(2)):                          # the top tub first
                U = Mesh(); z0 = SH.FREEZER_FLOOR + 0.005 + k * (th + 0.004)
                SH.lathe(U, S.tint(colour), (cx, cy, z0), [(rr * 0.85, 0.0), (rr, th)], sides=10)
                SH.cyl(U, S.tint('plastic_white'), cx, cy, z0 + th, z0 + th + 0.008, rr + 0.004, sides=10)
                units.append(U)
            out.append((f'PICK_{key}_{rk}_r{r + 1}_{j + 1}', units, label, f'{trade}.{pid}', ICE_PRICE, f'{shop_id}/{rk}/r{r + 1}'))
    return me


def _sweets(o, trade, key, out, shop_id):
    """2026-12-12 (his brief: the sweet mart sells mithai): the display case's trays, each heap two 250 g boxes (front
    row, back row), every box its own unit; the case is rebuilt with bare trays (same seed, so the same sweets)."""
    p = _params(o, SH.sweets_display)
    args = {k: v for k, v in p.items() if k in ('width', 'depth', 'height', 'variant', 'lod')}
    me = SH.sweets_display(**args, stock=False).build(o.data.name + '_bare')
    rk = o.name[3:]
    for t, (_, sweet, heaps) in enumerate(SH.sweets_trays(p['width'], p['depth'], p.get('variant', 0), p.get('lod', 'lod0'))):
        name, price = SH.SWEETS[sweet]
        pid = 'mithai_' + name.lower().replace(' ', '_')
        out.append((f'PICK_{key}_{rk}_t{t + 1:02d}', heaps, f'{name} (250 g box)', f'{trade}.{pid}', price, f'{shop_id}/{rk}/t{t + 1:02d}'))
    return me


def split(key, shop_id, trade, link, keep, gf):
    import bpy
    picks = []
    racks = [o for o in keep if o.type == 'MESH' and o.get('level') == 'gf' and o.name.startswith('GF_')
             and any(t in o.name for t in ('kirana_rack', 'cloth_rack', 'wall_shelf_stock', 'visi_cooler', 'freezer_chest', 'sweets_display', 'PROP_phone_handset'))]
    for o in sorted(racks, key=lambda q: q.name):
        rk = o.name[3:]
        access, facing = _access(o, gf)
        units_out = []                                          # (name, mesh, label, item, price, rear names, ticket)
        behind = ''
        if 'visi_cooler' in o.name:
            M = None
            me = _cooler(o, trade, key, units_out, shop_id)
        elif 'sweets_display' in o.name:
            M = None
            me = _sweets(o, trade, key, units_out, shop_id)
        elif 'freezer_chest' in o.name:
            M = None
            me = _freezer(o, trade, key, units_out, shop_id)
            behind = f'HINGE_cab_{o.name}_lid'
        elif 'phone_handset' in o.name:
            p = _params(o, SH.phone_handset)
            if p.get('open_case'):
                continue                                         # a repair on the bench, not stock
            M = Mesh()                                           # the display spot keeps nothing: the phone is the unit
            units_out.append((f'PICK_{key}_{rk}', [_phone(p)], PHONE[0], f'{trade}.phone_vani5', PHONE[1], f'{shop_id}/{rk}'))
        elif 'wall_shelf_stock' in o.name:
            p = _params(o, SH.wall_shelf_stock)
            cat = WALL_CATS.get(trade, {}).get(p.get('cat'), p.get('cat'))
            rng = random.Random(6000 + int(p.get('variant', 0)))
            M = Mesh(); W = p['width'] / 2
            S.box(M, S.wood('sheesham_teak', 0.2), (-W, -p['depth'], -0.025, W, 0.0, 0.0), skip=())
            for x in (-W + 0.1, W - 0.12):
                S.box(M, S.tint('steel_dark'), (x, -p['depth'] + 0.05, -0.2, x + 0.02, 0.0, -0.025), skip=('+y',))
            fr = []
            _row(fr, rng, -W, W, -p['depth'] + 0.01, -0.01, 0.0, 0.26, cat, p.get('fill', 0.9), p.get('tidy', 0.8))
            for i, (pid, c, units, run) in enumerate(fr):
                pk = pid[5:]
                units_out.append((f'PICK_{key}_{rk}_{i + 1:02d}', units, PNAME.get(pk, pk.replace('_', ' ')), f'{trade}.{pk}', PRICE_BY_CAT.get(c, 30), f'{shop_id}/{rk}/r{run}'))
        elif 'kirana_rack' in o.name:
            p = _params(o, SH.kirana_rack)
            plan = TRADE_PLANS.get(trade) or SH.PLANS.get(p.get('plan'), SH.PLANS['mixed'])
            rng = random.Random(1000 + int(p.get('variant', 0)))
            M, zs = _bare_rack(p)
            W, D = p['width'] / 2, p['depth'] / 2
            for k, (a, b) in enumerate(reversed(list(zip(zs[:-1], zs[1:])))):
                cat = plan[k % len(plan)]
                fr = []
                _row(fr, rng, -W + 0.03, W - 0.03, -D + 0.015, D - 0.015, a, b - a - 0.04, cat, p.get('fill', 0.9) * rng.uniform(0.9, 1.0), p.get('tidy', 0.8))
                for i, (pid, c, units, run) in enumerate(fr):
                    pk = pid[5:]
                    units_out.append((f'PICK_{key}_{rk}_s{k + 1}_{i + 1:02d}', units, PNAME.get(pk, pk.replace('_', ' ')) + (' (carton)' if c.endswith('bulk') or c == 'sweet_box' else ''), f'{trade}.{pk}' + ('_carton' if c.endswith('bulk') else ''),
                                      PRICE_BY_CAT.get(c, 50), f'{shop_id}/{rk}/s{k + 1}/r{run}'))
        else:
            p = _params(o, SH.cloth_rack)
            rng = random.Random(1500 + int(p.get('variant', 0)))
            M, zs = _bare_cloth(p)
            W, D = p['width'] / 2, p['depth'] / 2
            names = CLOTH.get(trade, CLOTH['cloth'])
            n_ = 0
            for s_, (a, b) in enumerate(zip(zs[:-1], zs[1:])):
                for x0, x1 in ((-W + 0.03, -0.02), (0.02, W - 0.03)):
                    x = x0
                    while x < x1 - 0.12:
                        w = min(rng.uniform(0.16, 0.3), x1 - x)
                        if rng.random() < p.get('fill', 0.92):
                            n = rng.randint(2, 4)
                            hh = min(b - a - 0.05, rng.uniform(0.18, 0.32))
                            colour = rng.choice(list(names))
                            units = []
                            for k in reversed(range(n)):                          # top piece first
                                U = Mesh(); z0 = a + k * hh / n
                                S.box(U, S.tint(colour, 0.1), (x + 0.005, -D + 0.02, z0, x + w - 0.005, D - 0.02, z0 + hh / n - 0.004))
                                units.append(U)
                            n_ += 1
                            label, price = names[colour]
                            units_out.append((f'PICK_{key}_{rk}_c{n_:02d}', units, label, f'{trade}.{colour}', price, f'{shop_id}/{rk}/c{n_:02d}'))
                        x += w + 0.01
        old = o.data
        if any(t in o.name for t in ('visi_cooler', 'freezer_chest', 'sweets_display')):
            o.data = me
        elif 'phone_handset' in o.name:
            o.hide_render = True; o['shop_unit_spot'] = 1           # the phone itself is the unit: the old mesh goes
            o.data = bpy.data.meshes.new(f'LIB_{rk}_{key}_spot')
        else:
            o.data = M.build(f'LIB_{rk}_{key}_bare')
        if old.users == 0:
            bpy.data.meshes.remove(old)
        for name, units, label, item, price, ticket in units_out:
            rear = []
            for k, U in enumerate(units):
                nm = name if k == 0 else f'{name}_b{k}'
                me, org = _shared(U)
                ob = bpy.data.objects.new(nm, me)
                ob.matrix_world = o.matrix_world @ Matrix.Translation(org)
                ob['level'] = 'gf'
                link(ob)
                if k:
                    rear.append(nm)
            picks.append(dict(object=name, kind='shelf_slot', label=label[:1].upper() + label[1:], name=label[:1].upper() + label[1:],   # names start with a capital in every shop (2026-12-12)
                               item=item, price=price, shop=shop_id,
                              capacity=len(units), rear=','.join(rear), access=access, facing=facing, ticket=ticket, behind=behind))
    return picks
