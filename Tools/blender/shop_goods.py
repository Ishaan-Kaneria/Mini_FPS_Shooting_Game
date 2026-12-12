"""Each open Kesar shop's own goods and self-checkout for the inspection walkthrough (Inspection v4, his brief 2026-12-09:
"Give every open retail shop a visible, working self-checkout. Reuse the kirana checkout with each shop's own identity,
merchandise and prices"). Called by export_inspection.py inside Blender on a D Shop-House copy.

The D plans share one shop: a counter at plan (-1.85, 3.25) (the sweet mart's at y 4.15) with the customer on its
street side, and the kirana's checkout spot on the east wall at (0.54, 4.35) facing the aisle. So every shop gets:
- its own catalogue (CATALOGUE: six goods with names and prices in Sura credits, by trade), one sellable unit per
  column, two to four units deep, standing on the counter's front edge (heights found by a ray down onto the counter
  itself, never guessed), each unit its own object (PICK_<shop>_<n>, rear units _b<k>) as the kirana's racks are;
- the kirana's self-checkout kiosk (same body, the shop's own colour on the status bar) with its screen (KIOSK_screen);
- a small "SELF-CHECKOUT · PAY HERE" plate above the kiosk, readable from the counter (SIGN_paybar);
- PICKS records (plan metres: Unity maps them) for the goods and the checkout, with the customer-side access boxes.
"""
import math

import bpy
from mathutils import Matrix, Vector

from interior_library import Mesh

# trade -> six goods: (item id, name, price, colour, (w, h, d) metres, shape)
CATALOGUE = {
    'chai': [('chai_cutting', 'cutting chai', 10, (0.85, 0.55, 0.25), (0.06, 0.08, 0.06), 'tin'),
             ('chai_masala', 'masala chai', 15, (0.80, 0.40, 0.15), (0.06, 0.08, 0.06), 'tin'),
             ('khari_pack', 'khari biscuits', 20, (0.90, 0.75, 0.45), (0.14, 0.05, 0.09), 'box'),
             ('parle_pack', 'glucose biscuits', 10, (0.95, 0.85, 0.30), (0.12, 0.03, 0.05), 'box'),
             ('bun_maska', 'bun maska', 25, (0.90, 0.80, 0.60), (0.10, 0.06, 0.10), 'box'),
             ('rusk_tin', 'rusk tin', 60, (0.70, 0.20, 0.15), (0.12, 0.16, 0.12), 'tin')],
    'cloth': [('cloth_cotton_m', 'cotton fabric 1 m', 120, (0.85, 0.85, 0.80), (0.30, 0.06, 0.20), 'bolt'),
              ('cloth_print_m', 'printed fabric 1 m', 160, (0.80, 0.35, 0.30), (0.30, 0.06, 0.20), 'bolt'),
              ('dupatta_silk', 'silk dupatta', 450, (0.85, 0.20, 0.45), (0.25, 0.05, 0.18), 'bolt'),
              ('towel_bath', 'bath towel', 220, (0.30, 0.55, 0.75), (0.25, 0.07, 0.18), 'bolt'),
              ('hanky_pack', 'handkerchiefs (3)', 90, (0.95, 0.95, 0.95), (0.14, 0.03, 0.14), 'box'),
              ('saree_cotton', 'cotton saree', 850, (0.95, 0.65, 0.15), (0.30, 0.07, 0.22), 'bolt')],
    'tailor': [('thread_spool', 'thread spool', 15, (0.75, 0.15, 0.20), (0.04, 0.05, 0.04), 'tin'),
               ('button_card', 'button card', 30, (0.90, 0.90, 0.85), (0.08, 0.02, 0.12), 'box'),
               ('zip_pack', 'zip', 25, (0.15, 0.15, 0.18), (0.05, 0.02, 0.20), 'box'),
               ('tape_measure', 'measuring tape', 40, (0.95, 0.80, 0.20), (0.07, 0.03, 0.07), 'tin'),
               ('needle_pack', 'needle pack', 20, (0.30, 0.40, 0.65), (0.06, 0.01, 0.09), 'box'),
               ('lining_m', 'lining cloth 1 m', 80, (0.70, 0.70, 0.75), (0.28, 0.05, 0.18), 'bolt')],
    'electronics': [('bulb_led9', 'LED bulb 9 W', 95, (0.92, 0.92, 0.88), (0.07, 0.12, 0.07), 'box'),
                    ('cell_aa2', 'AA cells (2)', 40, (0.20, 0.25, 0.30), (0.06, 0.10, 0.02), 'box'),
                    ('charger_usb', 'phone charger', 250, (0.95, 0.95, 0.95), (0.08, 0.12, 0.05), 'box'),
                    ('cable_usbc', 'USB-C cable', 150, (0.15, 0.15, 0.17), (0.08, 0.14, 0.03), 'box'),
                    ('extension_4', '4-way extension', 420, (0.85, 0.85, 0.80), (0.10, 0.06, 0.32), 'box'),
                    ('earphones', 'earphones', 299, (0.10, 0.30, 0.65), (0.09, 0.13, 0.03), 'box')],
    'hardware': [('nails_box', 'nails (box)', 60, (0.55, 0.55, 0.58), (0.08, 0.06, 0.12), 'box'),
                 ('tape_pvc', 'PVC tape', 25, (0.15, 0.15, 0.15), (0.06, 0.02, 0.06), 'tin'),
                 ('padlock_40', 'padlock 40 mm', 180, (0.75, 0.62, 0.25), (0.06, 0.10, 0.03), 'box'),
                 ('screwdriver', 'screwdriver', 120, (0.85, 0.20, 0.15), (0.04, 0.03, 0.22), 'box'),
                 ('glue_tube', 'glue tube', 35, (0.95, 0.85, 0.20), (0.05, 0.12, 0.03), 'box'),
                 ('hinge_pair', 'door hinges (2)', 90, (0.65, 0.65, 0.68), (0.08, 0.10, 0.03), 'box')],
    'kirana': [('rice_narmada', 'Narmada rice 1 kg', 90, (0.92, 0.90, 0.80), (0.12, 0.22, 0.07), 'box'),
               ('dal_toor', 'toor dal 1 kg', 135, (0.90, 0.75, 0.25), (0.12, 0.22, 0.07), 'box'),
               ('oil_kesar', 'Kesar oil 1 L', 210, (0.95, 0.75, 0.20), (0.075, 0.25, 0.075), 'tin'),
               ('tea_vara', 'Vara Chai tea', 60, (0.65, 0.12, 0.10), (0.10, 0.17, 0.07), 'box'),
               ('soap_aroha', 'Aroha soap', 45, (0.40, 0.70, 0.55), (0.10, 0.07, 0.065), 'box'),
               ('bisc_luma', 'Luma biscuits', 20, (0.30, 0.40, 0.80), (0.13, 0.19, 0.035), 'box')],
    'pharmacy': [('para_500', 'paracetamol 500', 30, (0.95, 0.95, 0.95), (0.09, 0.03, 0.05), 'box'),
                 ('ors_pack', 'ORS sachets', 25, (0.95, 0.55, 0.15), (0.08, 0.12, 0.02), 'box'),
                 ('bandage', 'bandage roll', 40, (0.95, 0.92, 0.85), (0.05, 0.08, 0.05), 'tin'),
                 ('balm_jar', 'pain balm', 55, (0.20, 0.45, 0.30), (0.05, 0.03, 0.05), 'tin'),
                 ('cough_syrup', 'cough syrup', 95, (0.45, 0.20, 0.15), (0.06, 0.14, 0.06), 'tin'),
                 ('sanitiser', 'hand sanitiser', 60, (0.55, 0.80, 0.95), (0.06, 0.15, 0.04), 'box')],
    'stationery': [('notebook_a5', 'notebook A5', 40, (0.25, 0.45, 0.75), (0.15, 0.02, 0.21), 'box'),
                   ('pen_blue5', 'blue pens (5)', 50, (0.15, 0.25, 0.70), (0.08, 0.15, 0.02), 'box'),
                   ('pencil_box', 'pencils (10)', 45, (0.95, 0.80, 0.15), (0.06, 0.18, 0.03), 'box'),
                   ('geometry_box', 'geometry box', 120, (0.60, 0.15, 0.20), (0.18, 0.03, 0.09), 'box'),
                   ('glue_stick', 'glue stick', 25, (0.95, 0.95, 0.95), (0.03, 0.10, 0.03), 'tin'),
                   ('chart_paper', 'chart paper', 15, (0.55, 0.85, 0.55), (0.24, 0.01, 0.30), 'box')],
    'sweets': [('kaju_katli', 'kaju katli 250 g', 260, (0.92, 0.88, 0.80), (0.16, 0.05, 0.12), 'box'),
               ('pedha_box', 'pedha 250 g', 180, (0.85, 0.70, 0.45), (0.16, 0.05, 0.12), 'box'),
               ('ladoo_box', 'besan ladoo 250 g', 160, (0.95, 0.70, 0.20), (0.16, 0.05, 0.12), 'box'),
               ('jalebi_tray', 'jalebi 250 g', 120, (0.95, 0.55, 0.10), (0.18, 0.04, 0.12), 'box'),
               ('farsan_pack', 'farsan mix', 70, (0.75, 0.55, 0.25), (0.12, 0.18, 0.04), 'box'),
               ('srikhand_cup', 'shrikhand cup', 90, (0.95, 0.85, 0.55), (0.08, 0.06, 0.08), 'tin')],
}
SHOP_COLOUR = {'chai': (0.80, 0.45, 0.15), 'cloth': (0.75, 0.20, 0.40), 'tailor': (0.35, 0.30, 0.65), 'electronics': (0.15, 0.45, 0.80),
               'hardware': (0.55, 0.55, 0.20), 'kirana': (0.85, 0.65, 0.10), 'pharmacy': (0.15, 0.60, 0.35),
               'stationery': (0.25, 0.40, 0.75), 'sweets': (0.90, 0.40, 0.25)}


def trade_of(key):
    for t in CATALOGUE:
        if t in key:
            return t
    if 'ambika' in key:
        return 'cloth'
    if 'vani' in key:
        return 'electronics'
    return None


def _mat(name, col, rough=0.6, met=0.0):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = met
    m.diffuse_color = (*col, 1)
    return m


def _box(M, m, x0, y0, z0, x1, y1, z1):
    i = len(M.v)
    M.v += [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    for f in ([0, 3, 2, 1], [4, 5, 6, 7], [0, 1, 5, 4], [2, 3, 7, 6], [3, 0, 4, 7], [1, 2, 6, 5]):
        M.face([i + a for a in f], m, [(0, 0), (1, 0), (1, 1), (0, 1)])


def _unit(col, size, shape, label_col):
    """One unit about its bottom-front centre: a box with a label band, a tin (8-sided), or a folded cloth bolt."""
    w, h, d = size
    M = Mesh()
    body = _mat(f'GOODS_{int(col[0]*255):02x}{int(col[1]*255):02x}{int(col[2]*255):02x}', col)
    band = _mat('GOODS_label_white', (0.95, 0.95, 0.92))
    acc = _mat(f'GOODS_band_{int(label_col[0]*255):02x}{int(label_col[1]*255):02x}{int(label_col[2]*255):02x}', label_col)
    if shape == 'tin':
        r = w / 2; n = 8
        ring = lambda z: [(r * math.cos(2 * math.pi * k / n), d / 2 + r * math.sin(2 * math.pi * k / n), z) for k in range(n)]
        A, B, C, D = ring(0.0), ring(h * 0.35), ring(h * 0.7), ring(h)
        for P, Q, m in ((A, B, body), (B, C, band), (C, D, body)):
            base = len(M.v); M.v += P + Q
            for k in range(n):
                M.face([base + k, base + (k + 1) % n, base + n + (k + 1) % n, base + n + k], m, [(0, 0)] * 4)
        base = len(M.v); M.v += D; M.face([base + k for k in range(n)], body, [(0, 0)] * n)
    elif shape == 'bolt':                       # folded cloth: a stack of three folds, slightly offset
        for k in range(3):
            _box(M, body, -w / 2 + 0.004 * k, 0.0, h * k / 3, w / 2 - 0.004 * k, d, h * (k + 1) / 3 - 0.002)
        _box(M, acc, -0.03, -0.002, 0.0, 0.03, 0.0, h)     # the paper band round it
    else:
        _box(M, body, -w / 2, 0.0, 0.0, w / 2, d, h)
        _box(M, band, -w / 2 + 0.006, -0.002, h * 0.35, w / 2 - 0.006, 0.0, h * 0.7)
        _box(M, acc, -w / 2 + 0.006, -0.003, h * 0.45, w / 2 - 0.006, -0.002, h * 0.6)
    return M


def _counter(objs):
    best = None
    for o in objs:
        if o.type != 'MESH' or o.get('level') != 'gf':
            continue
        if 'counter' not in o.name or not o.name.startswith('GF_'):
            continue
        best = o
    return best


def _top(o, x, y, zmax=3.0):
    """World z of the counter's surface under plan (x, y): a ray down in the object's space (None: nothing there)."""
    mi = o.matrix_world.inverted()
    a = mi @ Vector((x, y, zmax)); b = mi @ Vector((x, y, -1.0))
    ok, loc, nrm, _ = o.ray_cast(a, (b - a).normalized())
    if not ok:
        return None
    return (o.matrix_world @ loc).z


def build(key, shop_id, link, keep, gf):
    """Adds the shop's goods, kiosk and pay plate (objects linked through link(), so they export) and returns PICKS."""
    trade = trade_of(key)
    if not trade:
        return []
    picks = []
    objs = list(keep)
    ctr = _counter(objs)
    col = SHOP_COLOUR[trade]
    if ctr is not None:
        bb = [ctr.matrix_world @ Vector(c) for c in ctr.bound_box]
        x0, x1 = min(v.x for v in bb), max(v.x for v in bb)
        y0 = min(v.y for v in bb)
        goods = CATALOGUE[trade]
        span = (x1 - x0) - 0.2
        for i, (iid, name, price, c, size, shape) in enumerate(goods):
            cx = x0 + 0.1 + span * (i + 0.5) / len(goods)
            w, h, d = size
            cap = max(2, min(4, int(0.36 / (d + 0.01))))
            y = y0 + 0.05
            z = _top(ctr, cx, y + d / 2)
            if z is None or z < gf + 0.5:
                continue
            pname = f'PICK_{key}_{i + 1:02d}'
            for k in range(cap):
                M = _unit(c, size, shape, col)
                me = M.build(f'{pname}_m{k}')
                ob = bpy.data.objects.new(pname if k == 0 else f'{pname}_b{k}', me)
                ob.matrix_world = Matrix.Translation((cx, y + k * (d + 0.01), z + 0.001))
                link(ob)
            picks.append(dict(object=pname, kind='shelf_slot', label=name[:1].upper() + name[1:], name=name[:1].upper() + name[1:],   # a capital first, as every shop (2026-12-12)
                               item=f'{trade}.{iid}', price=price,
                              shop=shop_id, capacity=cap, rear=','.join(f'{pname}_b{k}' for k in range(1, cap)),
                              access=[x0 - 0.2, 1.85, gf - 0.1, x1 + 0.2, y0 - 0.05, gf + 0.6], facing=[0, -1]))
    # the kiosk, as the kirana's (east wall, facing the aisle), the shop's colour on its status bar
    KM = Matrix.Translation((0.54, 4.35, gf)) @ Matrix.Rotation(math.radians(-90), 4, 'Z')
    K = Mesh()
    dark, light = _mat('KIOSK_steel_dark', (0.12, 0.13, 0.14), 0.45, 0.6), _mat('KIOSK_steel', (0.62, 0.64, 0.66), 0.4, 0.8)
    _box(K, dark, -0.17, -0.26, 0.0, 0.17, 0.0, 0.05)
    _box(K, light, -0.12, -0.2, 0.05, 0.12, -0.02, 0.92)
    _box(K, dark, -0.26, -0.3, 0.92, 0.26, -0.02, 0.98)
    _box(K, dark, -0.24, -0.12, 1.0, 0.24, -0.02, 1.42)
    _box(K, _mat(f'KIOSK_bar_{trade}', col, 0.4), -0.1, -0.125, 1.38, 0.1, -0.12, 1.40)
    # v5 (his brief: a complete self-checkout in every open shop): the scanner window in the shelf, a card/tap reader on
    # its stalk, the receipt slot, a bagging shelf with paper bags at the side and a basket stand on the floor
    glassd = _mat('KIOSK_scanner_glass', (0.05, 0.07, 0.06), 0.1, 0.3)
    _box(K, glassd, -0.16, -0.26, 0.98, 0.04, -0.06, 0.983)
    _box(K, _mat('KIOSK_scanner_red', (0.85, 0.08, 0.06), 0.3), -0.14, -0.17, 0.983, 0.02, -0.165, 0.984)
    _box(K, light, 0.12, -0.24, 0.98, 0.16, -0.20, 1.10)
    _box(K, dark, 0.09, -0.27, 1.10, 0.19, -0.17, 1.12)
    _box(K, _mat('KIOSK_reader_face', (0.15, 0.45, 0.40), 0.3), 0.10, -0.26, 1.12, 0.18, -0.18, 1.121)
    _box(K, _mat('KIOSK_slot', (0.02, 0.02, 0.02), 0.6), -0.08, -0.123, 0.95, 0.08, -0.121, 0.962)
    _box(K, light, 0.26, -0.30, 0.80, 0.62, -0.02, 0.83)                       # bagging shelf
    _box(K, light, 0.59, -0.28, 0.05, 0.62, -0.04, 0.80)
    bag = _mat('KIOSK_paper_bag', (0.70, 0.55, 0.35), 0.9)
    for k in range(3):
        _box(K, bag, 0.30 + k * 0.004, -0.27, 0.83 + k * 0.006, 0.52 + k * 0.004, -0.06, 0.836 + k * 0.006)
    bk = _mat(f'KIOSK_basket_{trade}', col, 0.6)
    _box(K, dark, -0.62, -0.30, 0.0, -0.30, -0.02, 0.04)                       # basket stand with two baskets
    for k in range(2):
        z = 0.04 + k * 0.10
        _box(K, bk, -0.60, -0.28, z, -0.32, -0.04, z + 0.09)
    o = bpy.data.objects.new(f'KIOSK_body_{key}', K.build(f'KIOSK_body_{key}')); o.matrix_world = KM; link(o)
    SC = Mesh()
    _box(SC, _mat('KIOSK_screen', (0.08, 0.20, 0.30), 0.15), -0.21, -0.125, 1.04, 0.21, -0.122, 1.36)
    o = bpy.data.objects.new(f'KIOSK_screen_{key}', SC.build(f'KIOSK_screen_{key}')); o.matrix_world = KM; link(o)
    # the pay plate: high on the wall above the kiosk, face toward the shop (readable past the counter)
    P = Mesh()
    _box(P, _mat('SIGN_paybar_yellow', (0.95, 0.78, 0.10), 0.5), -0.32, -0.02, 1.95, 0.32, 0.0, 2.15)
    o = bpy.data.objects.new(f'SIGN_paybar_{key}', P.build(f'SIGN_paybar_{key}')); o.matrix_world = KM; link(o)
    picks.append(dict(object=f'KIOSK_screen_{key}', kind='checkout', label='self-checkout', shop=shop_id,
                      access=[-0.9, 3.5, gf - 0.1, 0.5, 5.2, gf + 0.6], facing=[-1, 0],
                      sign=f'SIGN_paybar_{key}', sign_text='SELF-CHECKOUT · PAY HERE'))
    return picks
