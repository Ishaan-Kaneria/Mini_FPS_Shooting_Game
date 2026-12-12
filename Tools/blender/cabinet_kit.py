"""The shared Kesar cabinet kit (Inspection v5d, his brief 2026-12-10: every fridge, cupboard and almirah door opens).

One module for every steel almirah / wardrobe, home fridge, shoe cabinet and shop drinks cooler of the set. Each piece is
a BODY open at the front (back, sides, top, bottom, shelves, a liner) and its DOOR LEAVES, each its own mesh hung on a
hinge empty (HINGE_cab_*: the hinge line is the empty's local z, open_deg about it, normally shut), so the inspection
export and the walkthrough's shared hinge script (InspectionDoor) open them with E exactly as room doors.

Same footprint and local frame as the library pieces they replace (centred on x and y, floor at z 0, the wall behind is
+y, the doors face -y), so the approved positions and colliders stay valid. Materials are few and shared (KIT_CAB_*).

    pieces(kind, w, d, h) -> (body Mesh, [(leaf Mesh, hinge (x, y, z), open_deg, tag[, hinge euler]), ...])

A leaf with a fifth value hangs on an empty turned by that euler (radians): the chest freezer's lid hinges along the
back edge (its empty's local z along the piece's x), so it lifts instead of swinging sideways.
"""
import bpy

from interior_library import Mesh

MATS = {  # name: (base colour, metallic, roughness)
    'KIT_CAB_steel': ((0.42, 0.48, 0.46), 0.35, 0.45),      # Godrej-green painted steel
    'KIT_CAB_steel_in': ((0.55, 0.58, 0.56), 0.2, 0.55),
    'KIT_CAB_fridge': ((0.90, 0.90, 0.88), 0.1, 0.25),
    'KIT_CAB_liner': ((0.94, 0.95, 0.96), 0.0, 0.40),
    'KIT_CAB_gasket': ((0.12, 0.12, 0.12), 0.0, 0.80),
    'KIT_CAB_chrome': ((0.82, 0.83, 0.85), 1.0, 0.12),
    'KIT_CAB_wood': ((0.38, 0.24, 0.14), 0.0, 0.55),
    'KIT_CAB_wood_in': ((0.52, 0.38, 0.25), 0.0, 0.65),
    'KIT_CAB_cooler': ((0.70, 0.07, 0.06), 0.1, 0.35),
    'KIT_CAB_glass': ((0.75, 0.85, 0.90), 0.0, 0.05),        # 'glass' in the name: the walkthrough's glass shader
    'KIT_CAB_carton': ((0.62, 0.47, 0.30), 0.0, 0.85),
    'KIT_CAB_tape': ((0.78, 0.66, 0.42), 0.0, 0.45),
}
T = 0.02                                                       # panel thickness


def mat(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    col, met, rough = MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*col, 1.0)
    b.inputs['Metallic'].default_value = met
    b.inputs['Roughness'].default_value = rough
    m.diffuse_color = (*col, 1.0)
    m.metallic = met
    m.roughness = rough
    m['kit'] = 1
    return m


def box(M, m, x0, y0, z0, x1, y1, z1, skip=()):
    i = len(M.v)
    M.v += [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    F = {'bottom': [0, 3, 2, 1], 'top': [4, 5, 6, 7], '-y': [0, 1, 5, 4], '+y': [2, 3, 7, 6], '-x': [3, 0, 4, 7], '+x': [1, 2, 6, 5]}
    for k, f in F.items():
        if k not in skip:
            M.face([i + a for a in f], mat(m), [(0, 0), (1, 0), (1, 1), (0, 1)])


def carcass(M, outer, inner, w, d, h, shelves, base=0.0):
    """Back, sides, top and bottom as panels (open at the front), an inner liner, and shelves."""
    W, D = w / 2, d / 2
    box(M, outer, -W, D - T, base, W, D, h)                                  # back
    box(M, outer, -W, -D, base, -W + T, D - T, h)                            # sides
    box(M, outer, W - T, -D, base, W, D - T, h)
    box(M, outer, -W + T, -D, h - T, W - T, D - T, h)                        # top
    box(M, outer, -W + T, -D, base, W - T, D - T, base + T)                  # bottom
    if base > 0:
        box(M, outer, -W, -D + 0.03, 0.0, W, D - 0.03, base, skip=('bottom',))   # plinth
    box(M, inner, -W + T, D - T - 0.002, base + T, W - T, D - T, h - T, skip=('+y', 'bottom', 'top', '-x', '+x'))  # liner on the back
    for z in shelves:
        box(M, inner, -W + T, -D + 0.04, z, W - T, D - T, z + 0.015)


def leaf(m, lw, lh, z0, side, handle, glass=False, frame='KIT_CAB_steel'):
    """A door leaf in its hinge empty's frame: hinge at x 0; the leaf runs +x (side 'L', hinge on the left) or -x ('R'),
    0.02 m thick in front of the carcass (y -0.02..0), z0..z0+lh; a vertical handle near the free edge."""
    M = Mesh()
    s = 1 if side == 'L' else -1
    xa, xb = sorted((0.003 * s, (lw - 0.003) * s))
    if glass:
        fw = 0.05
        box(M, frame, xa, -T, z0, xb, 0.0, z0 + fw)                          # frame: bottom, top, two stiles
        box(M, frame, xa, -T, z0 + lh - fw, xb, 0.0, z0 + lh)
        box(M, frame, xa, -T, z0 + fw, xa + fw, 0.0, z0 + lh - fw)
        box(M, frame, xb - fw, -T, z0 + fw, xb, 0.0, z0 + lh - fw)
        box(M, 'KIT_CAB_glass', xa + fw, -0.012, z0 + fw, xb - fw, -0.008, z0 + lh - fw, skip=('top', 'bottom', '-x', '+x'))
    else:
        box(M, m, xa, -T, z0, xb, 0.0, z0 + lh)
        box(M, 'KIT_CAB_gasket', xa + 0.01, -0.001, z0 + 0.01, xb - 0.01, 0.002, z0 + lh - 0.01, skip=('-y',))
    if handle:
        hx = (lw - 0.06) * s
        hz0, hz1 = handle
        box(M, 'KIT_CAB_chrome', hx - 0.012, -T - 0.035, z0 + hz0, hx + 0.012, -T - 0.015, z0 + hz1)
        box(M, 'KIT_CAB_chrome', hx - 0.008, -T - 0.015, z0 + hz0, hx + 0.008, -T, z0 + hz0 + 0.02)
        box(M, 'KIT_CAB_chrome', hx - 0.008, -T - 0.015, z0 + hz1 - 0.02, hx + 0.008, -T, z0 + hz1)
    return M


def pieces(kind, w, d, h):
    """(body, leaves) for one piece; leaves: (Mesh, hinge (x, y, z) local to the piece, open_deg, tag)."""
    W, D = w / 2, d / 2
    body = Mesh()
    out = []
    if kind in ('almirah_steel', 'wardrobe'):
        carcass(body, 'KIT_CAB_steel', 'KIT_CAB_steel_in', w, d, h, [0.45, h * 0.55, h * 0.78], base=0.06)
        box(body, 'KIT_CAB_chrome', -W + 0.05, -0.01, h * 0.70, W - 0.05, 0.01, h * 0.71)        # hanging rod
        lw = W - 0.004
        for side, x in (('L', -W), ('R', W)):
            out.append((leaf('KIT_CAB_steel', lw, h - 0.07, 0.065, side, (h * 0.40, h * 0.60)), (x, -D, 0.0), -105.0 if side == 'L' else 105.0, side))
    elif kind == 'fridge':
        carcass(body, 'KIT_CAB_fridge', 'KIT_CAB_liner', w, d, h, [0.45, 0.80, h * 0.72], base=0.05)
        box(body, 'KIT_CAB_liner', -W + T, -D + 0.04, h * 0.72 + 0.015, W - T, D - T, h * 0.72 + 0.04)   # freezer divider
        fz = h * 0.72
        out.append((leaf('KIT_CAB_fridge', w - 0.006, fz - 0.06, 0.055, 'R', (fz * 0.45, fz * 0.80)), (W, -D, 0.0), 110.0, 'main'))
        out.append((leaf('KIT_CAB_fridge', w - 0.006, h - fz - 0.01, fz + 0.005, 'R', (0.04, h - fz - 0.08)), (W, -D, 0.0), 110.0, 'freezer'))
    elif kind == 'shoe_cabinet':
        carcass(body, 'KIT_CAB_wood', 'KIT_CAB_wood_in', w, d, h, [h * 0.35, h * 0.65], base=0.04)
        lw = W - 0.004
        for side, x in (('L', -W), ('R', W)):
            out.append((leaf('KIT_CAB_wood', lw, h - 0.06, 0.045, side, (h * 0.55, h * 0.80)), (x, -D, 0.0), -100.0 if side == 'L' else 100.0, side))
    elif kind == 'visi_cooler':
        # body only (the library cooler without its baked glass): the shop's own cooler mesh stays; this adds the door
        out.append((leaf('KIT_CAB_cooler', w - 0.06, h - 0.46, 0.14, 'L', (0.66, 1.06), glass=True), (-W + 0.03, -D + 0.02, 0.0), -170.0, 'door'))   # v5e: folds flat along the front, clear of the shop's way in
        body = None
    elif kind == 'freezer_chest':
        # 2026-12-12 (his brief: make the freezer work): the library chest without its glass top (lid=False, stock=False)
        # stays the body; this is the lift-up glass lid, hinged along the back edge. In the hinge empty's frame (turned
        # +90 deg about y): local z runs along the piece's x, local -y towards the front, local -x is up.
        M = Mesh(); lw, ld = w - 0.06, d - 0.06; fw = 0.035
        for b in ((-0.02, -ld, -lw / 2, 0.0, -ld + fw, lw / 2), (-0.02, -fw, -lw / 2, 0.0, 0.0, lw / 2),
                  (-0.02, -ld, -lw / 2, 0.0, 0.0, -lw / 2 + fw), (-0.02, -ld, lw / 2 - fw, 0.0, 0.0, lw / 2)):
            box(M, 'KIT_CAB_steel_in', *b)
        box(M, 'KIT_CAB_glass', -0.012, -ld + fw, -lw / 2 + fw, -0.008, -fw, lw / 2 - fw, skip=('-y', '+y', 'bottom', 'top'))
        box(M, 'KIT_CAB_chrome', -0.045, -ld - 0.012, -0.12, -0.02, -ld + 0.01, 0.12)          # the front grip
        out.append((M, (0.0, D - 0.03, h), -80.0, 'lid', (0.0, 1.5707963, 0.0)))
        body = None
    return body, out


def carton_stack(w, d, h):
    """v5d: a godown stack of sealed stock cartons (non-food shops: the grain-sack stacks went). Three layers of 2 x 2
    cartons, each a little inset and offset, a tape strip across every lid."""
    M = Mesh(); W, D = w / 2, d / 2; lh = h / 3
    for k in range(3):
        z0 = k * lh; off = 0.02 * (k % 2)
        for i in range(2):
            for j in range(2):
                x0 = -W + i * W + 0.01 + off; x1 = x0 + W - 0.03
                y0 = -D + j * D + 0.01; y1 = y0 + D - 0.03
                box(M, 'KIT_CAB_carton', x0, y0, z0, x1, y1, z0 + lh - 0.005, skip=('bottom',) if k == 0 else ())
                cx = (x0 + x1) / 2
                box(M, 'KIT_CAB_tape', cx - 0.025, y0 - 0.001, z0 + lh - 0.005, cx + 0.025, y1 + 0.001, z0 + lh - 0.002, skip=('bottom',))
    return M


def steel_rack_cartons(w, d, h):
    """v5d: the slotted-angle store rack of a non-food shop: four posts, five shelves, sealed stock cartons (the
    library rack carries rice and atta sacks, a grocer's godown)."""
    M = Mesh(); W, D = w / 2, d / 2
    mat('KIT_CAB_steel_in')
    for sx in (-1, 1):
        for sy in (-1, 1):
            x0 = sx * (W - 0.02) - 0.0175; y0 = sy * (D - 0.02) - 0.0175
            box(M, 'KIT_CAB_steel_in', x0, y0, 0.0, x0 + 0.035, y0 + 0.035, h)
    for k in range(5):
        z = 0.1 + k * (h - 0.15) / 4
        box(M, 'KIT_CAB_steel_in', -W, -D, z, W, D, z + 0.015)
        if k < 4:
            gap = (h - 0.15) / 4 - 0.06
            x = -W + 0.04
            while x < W - 0.3:
                cw = 0.26 + 0.04 * ((k + int(x * 10)) % 3)
                ch = min(gap, 0.22 + 0.05 * (k % 2))
                box(M, 'KIT_CAB_carton', x, -D + 0.03, z + 0.015, min(x + cw, W - 0.04), D - 0.03, z + 0.015 + ch, skip=('bottom',))
                box(M, 'KIT_CAB_tape', x + cw / 2 - 0.025, -D + 0.029, z + 0.015 + ch, x + cw / 2 + 0.025, D - 0.029, z + 0.018 + ch, skip=('bottom',))
                x += cw + 0.03
    return M


KINDS = {'almirah_steel', 'wardrobe', 'fridge', 'shoe_cabinet', 'visi_cooler', 'freezer_chest'}
