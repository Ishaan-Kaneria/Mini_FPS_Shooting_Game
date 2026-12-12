"""Household props (Kesar Building Set, 2026-12-09): the everyday things of a Gujarati home and its 2300 layer. Small
items that sit on furniture tops (never on the floor: the floor plan, and its checks, stay the approved ones).

Everyday:   pressure_cooker, masala_dabba, steel_utensil_stack, tiffin_steel, water_bottle_steel, steel_trunk,
            books_stack, school_bag, radio_old, ledger_books
2300 layer: induction_hob, water_purifier, charge_dock, voice_hub (hearing first: announces the room, answers),
            kitchen_robot_arm (advanced tier), laptop_fold (screen dim: screens caused the blindness), holo_diya
            (highly futuristic tier: a hologram lamp set in the mandir niche, never in place of it)

Every item: origin at the bottom centre, front toward -y, both LODs, a budget, a box and a physics entry in the
bungalow session's PropSpec schema. Registered into the shop and set modules (imported at the end of
interior_library_shop.py).
"""
import math
import random

import interior_library as IL
import interior_library_set as S
import interior_library_shop as P
from interior_library import Mesh, lathe
from interior_library_set import tint, wood, box, cyl, _lo


def pressure_cooker(lod='lod0'):
    """A 5-litre aluminium pressure cooker: the belly, the lid with its weight (whistle) and the black handle."""
    M = Mesh(); s = 12 if _lo(lod) else 8; al = tint('alu')
    lathe(M, al, (0, 0, 0), [(0.0, 0.0), (0.105, 0.0), (0.115, 0.03), (0.115, 0.15), (0.1, 0.165)], sides=s)
    lathe(M, al, (0, 0, 0.165), [(0.1, 0.0), (0.06, 0.02), (0.0, 0.025)], sides=s)
    cyl(M, tint('black_rubber'), 0, 0, 0.19, 0.22, 0.013, sides=6)
    box(M, tint('black_rubber'), (0.1, -0.015, 0.14, 0.3, 0.015, 0.165))
    return M


def masala_dabba(lod='lod0'):
    """The round steel spice box with its glass-window lid; when open, seven katoris of colour."""
    M = Mesh(); s = 12 if _lo(lod) else 8
    lathe(M, tint('steel'), (0, 0, 0), [(0.0, 0.0), (0.11, 0.0), (0.11, 0.07)], sides=s)
    if _lo(lod):
        for k, c in enumerate(['dal_yellow', 'jar_red', 'tea_brown', 'pack_yellow', 'jar_green', 'sack_white', 'pack_orange']):
            a = k * 2 * math.pi / 6
            x, y = (0.0, 0.0) if k == 6 else (0.065 * math.cos(a), 0.065 * math.sin(a))
            cyl(M, tint(c), x, y, 0.05, 0.072, 0.028, sides=6)
    return M


def steel_utensil_stack(lod='lod0'):
    """Washed thalis stacked on edge in a wire rack, katoris and two lotas beside them: drying by the sink."""
    M = Mesh(); st = tint('steel'); s = 10 if _lo(lod) else 6
    box(M, st, (-0.2, -0.12, 0, 0.2, 0.12, 0.012))
    for k in range(5 if _lo(lod) else 2):
        x = -0.16 + k * 0.04
        i = len(M.v)
        lathe(M, st, (x, 0, 0.14), [(0.0, -0.004), (0.13, -0.004), (0.14, 0.004)], sides=s)
        for j in range(i, len(M.v)):                       # stand the disc on edge (rotate about y)
            vx, vy, vz = M.v[j]; dz = vz - 0.14
            M.v[j] = (x + dz, vy, 0.14 + (vx - x))
    for x in (0.12, 0.17):
        lathe(M, tint('brass'), (x, -0.05, 0.012), [(0.0, 0.0), (0.03, 0.0), (0.04, 0.05), (0.02, 0.09), (0.03, 0.11)], sides=s)
    return M


def tiffin_steel(tiers=3, lod='lod0'):
    """A stacked steel tiffin carrier with the clip handle: lunch for the shop."""
    M = Mesh(); s = 10 if _lo(lod) else 6; st = tint('steel')
    for k in range(tiers):
        lathe(M, st, (0, 0, k * 0.075), [(0.0, 0.0), (0.075, 0.0), (0.078, 0.07), (0.07, 0.075)], sides=s)
    for x in (-0.085, 0.08):
        box(M, st, (x, -0.008, 0.02, x + 0.005, 0.008, tiers * 0.075 + 0.05))
    box(M, st, (-0.085, -0.008, tiers * 0.075 + 0.045, 0.085, 0.008, tiers * 0.075 + 0.055))
    return M


def water_bottle_steel(lod='lod0'):
    M = Mesh(); s = 8 if _lo(lod) else 6
    lathe(M, tint('steel'), (0, 0, 0), [(0.0, 0.0), (0.036, 0.0), (0.036, 0.22), (0.02, 0.25), (0.02, 0.27)], sides=s)
    cyl(M, tint('plastic_blue'), 0, 0, 0.27, 0.29, 0.021, sides=s)
    return M


def steel_trunk(width=0.8, depth=0.45, height=0.32, colour='almirah_maroon', lod='lod0'):
    """The painted steel trunk kept on top of the almirah: wedding saris, quilts, old papers."""
    M = Mesh(); W, D = width / 2, depth / 2; c = tint(colour, 0.4)
    box(M, c, (-W, -D, 0, W, D, height))
    box(M, tint('steel_dark'), (-W - 0.005, -D - 0.005, height - 0.04, W + 0.005, D + 0.005, height - 0.03), skip=('top', 'bottom'))
    box(M, tint('brass'), (-0.03, -D - 0.015, height - 0.09, 0.03, -D, height - 0.035), skip=('+y',))
    for x in (-W - 0.02, W):
        box(M, tint('steel_dark'), (x, -0.05, height * 0.6, x + 0.02, 0.05, height * 0.7))
    return M


def books_stack(variant=0, lod='lod0'):
    """School books and a few novels, stacked flat, spines varied."""
    M = Mesh(); rng = random.Random(2600 + variant); z = 0.0
    for k in range(rng.randint(4, 7) if _lo(lod) else 3):
        w, d, h = rng.uniform(0.18, 0.26), rng.uniform(0.13, 0.19), rng.uniform(0.012, 0.035)
        dx = rng.uniform(-0.015, 0.015)
        box(M, tint(rng.choice(['pack_blue', 'pack_red', 'pack_green', 'pack_yellow', 'cloth_cream', 'pack_purple'])),
            (-w / 2 + dx, -d / 2, z, w / 2 + dx, d / 2, z + h), skip=('bottom',) if k else ())
        z += h
    return M


def school_bag(colour='plastic_blue', lod='lod0'):
    M = Mesh()
    box(M, tint(colour), (-0.15, -0.07, 0, 0.15, 0.07, 0.38))
    box(M, tint(colour), (-0.11, -0.11, 0.04, 0.11, -0.07, 0.2), skip=('+y',))
    box(M, tint('black_rubber'), (-0.05, -0.02, 0.38, 0.05, 0.02, 0.42))
    return M


def radio_old(lod='lod0'):
    """A transistor radio kept from the grandfather's time: wood case, cloth grille, a dial; it still plays."""
    M = Mesh()
    box(M, wood('sheesham_walnut', 0.4), (-0.15, -0.05, 0, 0.15, 0.05, 0.18))
    box(M, tint('cloth_cream', 0.3), (-0.13, -0.052, 0.03, 0.02, -0.05, 0.15), skip=('+y',))
    if _lo(lod):
        cyl(M, tint('brass'), 0.08, -0.06, 0.07, 0.11, 0.025, sides=8)
        for j in range(len(M.v) - 18, len(M.v)):          # dial faces the front
            vx, vy, vz = M.v[j]
            M.v[j] = (vx, -0.05 - (vz - 0.07) * 0.25, 0.09 + (vy + 0.06))
    return M


def ledger_books(lod='lod0'):
    """Red cloth-bound account books (bahi khata) with a tied string: the shopkeeper brings the day's accounts home."""
    M = Mesh()
    for k in range(3):
        box(M, tint('tin_red', 0.3), (-0.15 + k * 0.005, -0.11, k * 0.03, 0.15 + k * 0.005, 0.11, k * 0.03 + 0.028), skip=('bottom',) if k else ())
    box(M, tint('cloth_cream'), (-0.004, -0.112, 0, 0.004, 0.112, 0.092), skip=('bottom',))
    return M


# ---------------------------------------------------------------------- the 2300 layer
def induction_hob(lod='lod0'):
    """A two-zone induction hob on the counter (replaces the gas stove in minimal-tier homes onward): black glass, two
    ring marks, a teal strip that speaks the heat level aloud."""
    M = Mesh()
    box(M, tint('black_rubber'), (-0.3, -0.19, 0, 0.3, 0.19, 0.05))
    if _lo(lod):
        for x in (-0.14, 0.14):
            cyl(M, tint('steel_dark'), x, 0.01, 0.05, 0.052, 0.1, sides=12)
            cyl(M, tint('black_rubber'), x, 0.01, 0.052, 0.053, 0.09, sides=12)
    box(M, tint('screen_teal'), (-0.12, -0.191, 0.015, 0.12, -0.19, 0.035), skip=('+y',))
    return M


def water_purifier(lod='lod0'):
    """A counter water purifier: white body, a clear blue tank, a tap, a status ring (it chimes when full)."""
    M = Mesh()
    box(M, tint('plastic_white'), (-0.14, -0.11, 0, 0.14, 0.11, 0.42))
    box(M, tint('glass_clear'), (-0.1, -0.112, 0.08, 0.1, -0.11, 0.22), skip=('+y',))
    box(M, tint('plastic_blue'), (-0.09, -0.113, 0.08, 0.09, -0.112, 0.18), skip=('+y',))
    box(M, tint('plastic_white'), (-0.02, -0.17, 0.25, 0.02, -0.11, 0.28), skip=('+y',))
    box(M, tint('screen_teal'), (-0.05, -0.112, 0.34, 0.05, -0.11, 0.36), skip=('+y',))
    return M


def charge_dock(lod='lod0'):
    """The family charge dock on the shoe rack by the door (built into it in newer homes): three slots, a teal light
    each; ear-links and phones sleep here."""
    M = Mesh()
    box(M, tint('almirah_grey'), (-0.16, -0.08, 0, 0.16, 0.08, 0.04))
    for k in range(3):
        x = -0.1 + k * 0.1
        box(M, tint('black_rubber'), (x - 0.03, -0.02, 0.04, x + 0.03, 0.02, 0.1))
        box(M, tint('screen_teal'), (x - 0.02, -0.081, 0.015, x + 0.02, -0.08, 0.025), skip=('+y',))
    return M


def voice_hub(lod='lod0'):
    """The room voice hub (hearing first): a fabric-wrapped drum that announces the room as you enter and answers;
    a soft teal ring shows it is listening."""
    M = Mesh(); s = 10 if _lo(lod) else 6
    lathe(M, tint('cloth_cream'), (0, 0, 0), [(0.0, 0.0), (0.06, 0.0), (0.06, 0.11), (0.0, 0.12)], sides=s)
    cyl(M, tint('screen_teal'), 0, 0, 0.112, 0.118, 0.045, sides=s)
    return M


def kitchen_robot_arm(lod='lod0'):
    """Advanced tier: a counter-mounted two-link arm that stirs and serves (it says what it is doing). Rounded,
    white and steel, folded at rest."""
    M = Mesh(); s = 10 if _lo(lod) else 6
    cyl(M, tint('steel'), 0, 0, 0, 0.06, 0.1, sides=s)
    cyl(M, tint('plastic_white'), 0, 0, 0.06, 0.32, 0.045, sides=s)
    box(M, tint('plastic_white'), (-0.04, -0.04, 0.28, 0.32, 0.04, 0.34))
    box(M, tint('plastic_white'), (0.28, -0.035, 0.12, 0.33, 0.035, 0.34))
    box(M, tint('steel'), (0.285, -0.03, 0.07, 0.325, 0.03, 0.12))
    box(M, tint('screen_teal'), (-0.02, -0.046, 0.2, 0.02, -0.045, 0.24), skip=('+y',))
    return M


def laptop_fold(lod='lod0'):
    """A thin fold-open work slate, half closed; the screen glows dim (low-light design of the 2300s)."""
    M = Mesh()
    box(M, tint('almirah_grey'), (-0.16, -0.11, 0, 0.16, 0.11, 0.012))
    i = len(M.v)
    box(M, tint('almirah_grey'), (-0.16, 0.1, 0.012, 0.16, 0.11, 0.2))
    box(M, tint('screen_teal', 0.0), (-0.14, 0.0985, 0.025, 0.14, 0.1, 0.19), skip=('+y',))
    for j in range(i, len(M.v)):                           # lean the lid back 15 degrees
        vx, vy, vz = M.v[j]; dz = vz - 0.012
        M.v[j] = (vx, vy + dz * 0.26, 0.012 + dz * 0.966)
    return M


def holo_diya(lod='lod0'):
    """Highly futuristic tier: a brass diya whose flame is a soft hologram cone, set inside the mandir niche."""
    M = Mesh(); s = 10 if _lo(lod) else 6
    lathe(M, tint('brass'), (0, 0, 0), [(0.0, 0.0), (0.03, 0.0), (0.06, 0.03), (0.055, 0.04)], sides=s)
    lathe(M, tint('screen_teal'), (0, 0, 0.04), [(0.025, 0.0), (0.015, 0.06), (0.0, 0.11)], sides=s)
    return M


HOME = dict(pressure_cooker=pressure_cooker, masala_dabba=masala_dabba, steel_utensil_stack=steel_utensil_stack,
            tiffin_steel=tiffin_steel, water_bottle_steel=water_bottle_steel, steel_trunk=steel_trunk, books_stack=books_stack,
            school_bag=school_bag, radio_old=radio_old, ledger_books=ledger_books, induction_hob=induction_hob,
            water_purifier=water_purifier, charge_dock=charge_dock, voice_hub=voice_hub, kitchen_robot_arm=kitchen_robot_arm,
            laptop_fold=laptop_fold, holo_diya=holo_diya)
BOX = dict(pressure_cooker=(0.6, 0.24, 0.23), masala_dabba=(0.22, 0.22, 0.08), steel_utensil_stack=(0.42, 0.29, 0.3),
           tiffin_steel=(0.19, 0.16, 0.3), water_bottle_steel=(0.08, 0.08, 0.29), steel_trunk=(0.86, 0.48, 0.33),
           books_stack=(0.3, 0.2, 0.25), school_bag=(0.3, 0.22, 0.42), radio_old=(0.3, 0.16, 0.2), ledger_books=(0.32, 0.23, 0.1),
           induction_hob=(0.6, 0.38, 0.06), water_purifier=(0.28, 0.34, 0.42), charge_dock=(0.32, 0.17, 0.1), voice_hub=(0.12, 0.12, 0.12),
           kitchen_robot_arm=(0.74, 0.2, 0.34), laptop_fold=(0.32, 0.32, 0.2), holo_diya=(0.12, 0.12, 0.15))
BUDGET = dict(pressure_cooker=160, masala_dabba=150, steel_utensil_stack=320, tiffin_steel=190, water_bottle_steel=80, steel_trunk=60,
              books_stack=90, school_bag=40, radio_old=60, ledger_books=50, induction_hob=170, water_purifier=60, charge_dock=90,
              voice_hub=80, kitchen_robot_arm=100, laptop_fold=40, holo_diya=90)
TOP_H = {k: v[2] for k, v in BOX.items()}
_ph = P._ph
PHYS = {
    'pressure_cooker': _ph('movable', 'aluminium', 2.4, hp=120, grabbable=True, contents='dal (spills when the lid is off)'),
    'masala_dabba': _ph('movable', 'steel', 0.8, hp=80, grabbable=True, contents='spices', spill_tilt_deg=60),
    'steel_utensil_stack': _ph('movable', 'steel', 3.5, hp=200, stages=[(0.5, 'spill')], contents='thalis scatter (loud)'),
    'tiffin_steel': _ph('movable', 'steel', 1.6, hp=100, grabbable=True, contents='lunch'),
    'water_bottle_steel': _ph('movable', 'steel', 0.9, hp=100, grabbable=True),
    'steel_trunk': _ph('heavy', 'steel', 18, hp=200, threshold=8),
    'books_stack': _ph('movable', 'paper', 2.0, hp=30, stages=[(0.5, 'spill')], grabbable=True),
    'school_bag': _ph('movable', 'fabric', 2.5, hp=40, grabbable=True),
    'radio_old': _ph('movable', 'electronics', 1.5, hp=25, stages=[(0.5, 'crack_texture')], grabbable=True),
    'ledger_books': _ph('movable', 'paper', 1.8, hp=30, grabbable=True),
    'induction_hob': _ph('movable', 'electronics', 3.0, hp=40, stages=[(0.5, 'crack_texture'), (0.0, 'screen')], screen=True),
    'water_purifier': _ph('mounted', 'plastic', 6, hp=40, stages=[(0.5, 'crack_texture')], mount=dict(break_impulse=60, keep_parts=False),
                          contents='water', spill_tilt_deg=30),
    'charge_dock': _ph('movable', 'electronics', 0.8, hp=20, stages=[(0.0, 'screen')], screen=True),
    'voice_hub': _ph('movable', 'electronics', 0.5, hp=15, stages=[(0.0, 'screen')], grabbable=True, screen=True),
    'kitchen_robot_arm': _ph('mounted', 'electronics', 9, hp=80, stages=[(0.5, 'scuff')], mount=dict(break_impulse=150, keep_parts=True)),
    'laptop_fold': _ph('movable', 'electronics', 1.1, hp=15, stages=[(0.5, 'screen'), (0.0, 'screen')], grabbable=True, screen=True),
    'holo_diya': _ph('movable', 'brass', 0.4, hp=60, grabbable=True),
}
P.ITEMS.update(HOME); P.BOX.update(BOX); P.BUDGET.update(BUDGET); P.PHYS.update(PHYS)
for _k, _f in HOME.items():
    S.ITEMS.setdefault(_k, _f); IL.ITEMS.setdefault(_k, _f)
S.BOX.update(BOX); S.BUDGET.update(BUDGET)
# home wall paints: the bungalow's v6 paints on the shop paints' plaster master (lining bands of a home's rooms)
S.TINTS.update({f'home_{k}': (tuple(v), 'wear', 0.05) for k, v in IL.PAINTS.items()})
S.TINTS.update({'home_terrazzo': ((0.80, 0.78, 0.72), 'grain', 0.18), 'home_tile_blue': ((0.66, 0.78, 0.84), 'weave', 0.06),
                'home_tile_cream': ((0.88, 0.85, 0.76), 'weave', 0.05)})
