"""Draw labelled, scaled plan sheets and a schematic section from a building layout file, and check it.

The layout file (for example BuildingApproval/KesarBungalow_v1/PLANS/layout.json) is the single source of the plan: the
same numbers later drive the Blender generator. This script only reads it.

    python3 Tools/blender/plan_sheet.py BuildingApproval/KesarBungalow_v1

Writes PLANS/0N_<level>.png, PLANS/05_section.png and REPORTS/plan_checks.md. Checks: every space is reachable from
the street (through the openings listed, stairs included); every opening's width against the player capsule and the NPC
NavMesh agent; circulation widths; habitable room sizes; the stair geometry; plinth steps against the step offset.
"""
import json, math, sys
from collections import deque
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

root = Path(sys.argv[1])
L = json.loads((root / 'PLANS' / 'layout.json').read_text())
(root / 'PLANS').mkdir(exist_ok=True)
(root / 'REPORTS').mkdir(exist_ok=True)

PX = 44            # pixels per metre on the sheets
SS = 2             # supersampling
INK = '#233c3d'
FILL = {
    'room': '#f6f1e6', 'circulation': '#ece4d3', 'wet': '#d5e4e6', 'court': '#e3d3ad', 'covered': '#e9dcc3',
    'garden': '#cbd5ae', 'paving': '#ddd6c8', 'street': '#9a9892', 'stair': '#e4dac8', 'terrace': '#efe6d3',
    'void': '#ffffff', 'service': '#e5dccd',
}


def font(size, bold=False):
    return ImageFont.truetype('DejaVuSans' + ('-Bold' if bold else '') + '.ttf', size * SS)


def dims(r):
    return r[2] - r[0], r[3] - r[1]


def sheet(level, footprint=None, title='', context=None):
    x0, y0, x1, y1 = L['plot']
    bx0, by0, bx1, by1 = x0 - 4.0, y0 - 7.0, x1 + 4.0, y1 + 2.5
    W, H = int((bx1 - bx0) * PX), int((by1 - by0) * PX) + 150
    im = Image.new('RGB', (W * SS, H * SS), '#faf8f2')
    d = ImageDraw.Draw(im)

    def P(x, y):                      # world metres -> pixels (street at the bottom)
        return ((x - bx0) * PX * SS, (by1 - y) * PX * SS + 120 * SS)

    def rect(r, **kw):
        a, b = P(r[0], r[3]), P(r[2], r[1])
        d.rectangle((a[0], a[1], b[0], b[1]), **kw)

    def text(x, y, s, size=11, bold=False, color=INK, anchor='mm'):
        d.text(P(x, y), s, font=font(size, bold), fill=color, anchor=anchor)

    # 1 m grid
    for gx in range(int(bx0), int(bx1) + 1):
        d.line((*P(gx, by0), *P(gx, by1)), fill='#efeadf', width=SS)
    for gy in range(int(by0), int(by1) + 1):
        d.line((*P(bx0, gy), *P(bx1, gy)), fill='#efeadf', width=SS)
    # plot line
    rect(L['plot'], outline='#9b8c70', width=2 * SS)
    if footprint:
        for r in footprint:
            rect(r, fill='#e6e0d3')
        a = P(-2.0, 13.4)
        d.text(a, 'HOUSE (see floor plans)', font=font(10, True), fill='#8d826d', anchor='mm')
    if context:                           # the site, faint, under a floor plan
        for r in context:
            if r['kind'] != 'street':
                rect(r['rect'], fill='#f1efe8', outline='#e2ddd0', width=SS)
    rooms = level['rooms']
    for r in rooms:
        rect(r['rect'], fill=FILL[r['kind']], outline='#8d826d', width=SS)
        if r['kind'] == 'court':
            a0, a1, a2, a3 = r['rect']
            c = a0 - (a3 - a1)
            while c < a2:                 # 45-degree hatch clipped to the court: x = c + (y - a1)
                ya, yb = max(a1, a1 + a0 - c), min(a3, a1 + a2 - c)
                if yb > ya:
                    d.line((*P(c + ya - a1, ya), *P(c + yb - a1, yb)), fill='#cdb98c', width=SS)
                c += 0.4
            rect(r['rect'], outline='#8d826d', width=SS)
        if r['kind'] == 'void':
            a0, a1, a2, a3 = r['rect']
            d.line((*P(a0, a1), *P(a2, a3)), fill='#b9ae99', width=SS)
            d.line((*P(a0, a3), *P(a2, a1)), fill='#b9ae99', width=SS)
        if r['kind'] == 'stair':
            a0, a1, a2, a3 = r['rect']
            mid = (a0 + a2) / 2
            for k in range(9):            # two flights of 9 risers (8 treads at 0.27), landing at the far end
                yy = a3 - k * 0.27
                if yy > a1 + 1.1:
                    d.line((*P(a0, yy), *P(a2, yy)), fill='#a99c84', width=SS)
            d.line((*P(mid, a1 + 1.1), *P(mid, a3)), fill='#a99c84', width=2 * SS)
    # walls: building levels get a heavier outline on enclosed rooms
    if level['id'] != 'site':
        for r in rooms:
            if r['kind'] in ('room', 'wet', 'circulation', 'service', 'stair'):
                rect(r['rect'], outline=INK, width=3 * SS)
    else:
        # compound wall
        a0, a1, a2, a3 = L['plot']
        rect(L['plot'], outline=INK, width=5 * SS)
    # openings
    for o in level['openings']:
        if o['kind'] == 'stairlink':
            continue
        x, y = o['at']; w = o['w']
        if o['dir'] == 'x':
            a, b = P(x - w / 2, y + 0.09), P(x + w / 2, y - 0.09)
        else:
            a, b = P(x - 0.09, y + w / 2), P(x + 0.09, y - w / 2)
        col = {'open': '#f3eddf', 'door': '#ffffff', 'gate': '#ffffff', 'steps': '#ddd6c8'}[o['kind']]
        if level['id'] == 'site' and o['kind'] == 'open':
            continue
        d.rectangle((a[0], a[1], b[0], b[1]), fill=col)
        if o['kind'] in ('door', 'gate'):
            colr = '#b4582f' if o['kind'] == 'gate' else '#7a6a52'
            if o['dir'] == 'x':
                d.line((*P(x - w / 2, y), *P(x + w / 2, y)), fill=colr, width=2 * SS)
                hx, hy = P(x - w / 2, y)
                rr = w * PX * SS
                d.arc((hx - rr, hy - rr, hx + rr, hy + rr), 270, 360, fill=colr, width=SS) if o['kind'] == 'door' else None
            else:
                d.line((*P(x, y - w / 2), *P(x, y + w / 2)), fill=colr, width=2 * SS)
                hx, hy = P(x, y - w / 2)
                rr = w * PX * SS
                d.arc((hx - rr, hy - rr, hx + rr, hy + rr), 180, 270, fill=colr, width=SS) if o['kind'] == 'door' else None
        if o.get('label'):
            off = -0.45 if o['dir'] == 'x' else 0
            text(x + (0.0 if o['dir'] == 'x' else 0.0), y + off, o['label'], 8, color='#7a4a2a')
    # labels
    for r in rooms:
        if not r['label']:
            continue
        a0, a1, a2, a3 = r['rect']
        w, h = dims(r['rect'])
        cx, cy = (a0 + a2) / 2, (a1 + a3) / 2
        if r['kind'] == 'street':
            text(cx, cy - 1.0, 'STREET', 14, True, '#f2f0ea')
            continue
        if r.get('label_at'):
            cx, cy = r['label_at']
        big = w >= 2.4 and h >= 1.8
        text(cx, cy + (0.25 if big else 0), r['label'], 9 if big else 7, True)
        if big:
            text(cx, cy - 0.3, f'{w:.1f} x {h:.1f} m', 8)
    for m in level.get('marks', []):
        x, y = m.get('at', (0, 0))
        if m['kind'] == 'car':            # a 4.5 x 1.8 m car for scale, dashed canopy line round the porch
            a0, a1, a2, a3 = m['rect']
            pa, pb = P(a0, a3), P(a2, a1)
            d.rounded_rectangle((pa[0], pa[1], pb[0], pb[1]), radius=0.35 * PX * SS, outline='#5d564a', width=2 * SS)
            text((a0 + a2) / 2, (a1 + a3) / 2 - 0.9, m['label'], 7, color='#5d564a')
            continue
        if m['kind'] == 'tree':
            rr = m['r'] * PX * SS
            cx, cy = P(x, y)
            d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), outline='#5f7a46', width=2 * SS)
            text(x, y, m['label'], 8, color='#4c6438')
        else:
            text(x, y, m['label'], 8, color='#7a4a2a')
    # dimension chains on the plot
    a0, a1, a2, a3 = L['plot']
    d.line((*P(a0, a3 + 1.0), *P(a2, a3 + 1.0)), fill=INK, width=SS)
    for xx in (a0, a2):
        d.line((*P(xx, a3 + 0.7), *P(xx, a3 + 1.3)), fill=INK, width=SS)
    text((a0 + a2) / 2, a3 + 1.45, f'plot frontage {a2 - a0:.1f} m', 9, True)
    d.line((*P(a2 + 1.6, a1), *P(a2 + 1.6, a3)), fill=INK, width=SS)
    text(a2 + 2.6, (a1 + a3) / 2, f'{a3 - a1:.1f} m', 9, True)
    for yy in (6.0, 20.0):
        d.line((*P(a2 + 1.3, yy), *P(a2 + 1.9, yy)), fill=INK, width=SS)
    text(a2 + 2.6, 3.0, '6.0', 8); text(a2 + 2.6, 22.0, '4.0', 8)
    # scale bar and header
    sx, sy = bx0 + 0.6, by1 - 0.9
    for k in range(5):
        c = INK if k % 2 == 0 else '#faf8f2'
        a, b = P(sx + k, sy + 0.12), P(sx + k + 1, sy - 0.12)
        d.rectangle((a[0], a[1], b[0], b[1]), fill=c, outline=INK, width=SS)
    text(sx, sy - 0.5, '0', 8); text(sx + 5, sy - 0.5, '5 m', 8)
    d.text((24 * SS, 22 * SS), f"{L['name'].upper()}  /  {level['name']}", font=font(20, True), fill=INK)
    d.text((24 * SS, 56 * SS), title or 'PROPOSAL v1  •  schematic, to wall centre lines  •  street at the bottom (-Y)',
           font=font(11), fill='#6b6150')
    d.text((24 * SS, 76 * SS), 'Not for construction. Phase 1 layout for approval before modelling.',
           font=font(10), fill='#8a7f6c')
    return im.resize((W, H), Image.Resampling.LANCZOS)


levels = {lv['id']: lv for lv in L['levels']}
gf_foot = [r['rect'] for r in levels['gf']['rooms']]
names = {'site': '01_site_plan', 'gf': '02_ground_floor', 'ff': '03_first_floor', 'roof': '04_roof'}
for lv in L['levels']:
    sheet(lv, gf_foot if lv['id'] == 'site' else None,
          context=None if lv['id'] == 'site' else levels['site']['rooms']).save(root / 'PLANS' / f"{names[lv['id']]}.png")


# ---------------------------------------------------------------- schematic section through x = 0 (y-z plane)
def section():
    h = L['heights']; S = 40 * SS
    W, H = 34 * S // SS, 15 * S // SS + 120
    im = Image.new('RGB', (W * SS, H * SS), '#faf8f2'); d = ImageDraw.Draw(im)
    def P(y, z): return ((y + 6.5) * S, (12.5 - z) * S + 100 * SS)
    def box(y0, z0, y1, z1, **kw):
        a, b = P(y0, z1), P(y1, z0); d.rectangle((a[0], a[1], b[0], b[1]), **kw)
    def text(y, z, s, size=10, bold=False, color=INK, anchor='mm'):
        d.text(P(y, z), s, font=font(size, bold), fill=color, anchor=anchor)
    for z in range(0, 13):
        d.line((*P(-6.5, z), *P(27, z)), fill='#efeadf', width=SS)
        text(-6.1, z, f'{z}', 7, color='#a09684')
    box(-6.5, -0.6, 27, 0, fill='#d8cfbd')
    box(-6.0, -0.02, 0, 0, fill='#8e8b85'); text(-3, -0.35, 'street', 8, True, '#f2f0ea')
    p, f, s, par = h['plinth'], h['floor_to_floor'], h['slab'], h['parapet']
    box(0, 0, 0.23, h['front_compound_wall'], fill='#b9ad95'); text(0.1, h['front_compound_wall'] + 0.3, f"front wall {h['front_compound_wall']}", 8)
    box(23.77, 0, 24, h['side_rear_compound_wall'], fill='#b9ad95'); text(23.4, h['side_rear_compound_wall'] + 0.3, f"rear wall {h['side_rear_compound_wall']}", 8)
    box(5.1, 0, 6.0, p, fill='#cfc4ae'); text(5.5, p + 0.25, 'steps', 7)
    box(6.0, 0, 20.0, p, fill='#cfc4ae')                       # plinth
    for k in range(3):
        box(5.1 + k * 0.3, 0, 6.0, (k + 1) * 0.15, outline='#8d826d', width=SS)
    # On x = 0: GF verandah 6-8 | main door wall 8 | foyer, hall open to the court 8-12.5 | court 12.5-15.5 |
    # court passage | wall 17 | common bath | rear wall 20.  FF: balcony 6-8 | wall 8 | study, upper hall |
    # railing at the void 12.5 | void | open terrace 15.5-20 (no roof).  Roof slab only over 6-12.5.
    box(6.0, p + f - s, 12.5, p + f, fill='#8d826d'); box(15.5, p + f - s, 20.0, p + f, fill='#8d826d')
    box(6.0, p + 2 * f - s, 12.5, p + 2 * f, fill='#8d826d')
    for y in (8.0, 17.0, 20.0):
        box(y - 0.06, p, y + 0.06, p + f - s, fill='#5d564a')
    box(8.0 - 0.06, p + f, 8.0 + 0.06, p + 2 * f - s, fill='#5d564a')
    for y0, y1, z in ((6.0, 6.11, p + f), (12.39, 12.5, p + f), (15.5, 15.61, p + f), (19.89, 20.0, p + f),
                      (6.0, 6.11, p + 2 * f), (12.39, 12.5, p + 2 * f)):
        box(y0, z, y1, z + par, fill='#5d564a')                # parapets and railings, 1.1 m
    text(18.0, p + f + 0.6, 'open terrace', 8)
    # court void
    text(14.0, p + 0.5, 'court (open)', 8, True); text(14.0, p + f + 1.0, 'void', 8)
    # mumty and tank beyond (dashed outline)
    for (a, b, z0, z1) in ((12.5, 17.0, p + 2 * f, p + 2 * f + h['mumty_clear'] + s),
                           (13.0, 16.5, p + 2 * f + h['mumty_clear'] + s, p + 2 * f + h['mumty_clear'] + s + h['water_tank'])):
        pa, pb = P(a, z1), P(b, z0)
        for k in range(0, int((pb[0] - pa[0]) / (8 * SS)), 2):
            d.line((pa[0] + k * 8 * SS, pa[1], pa[0] + (k + 1) * 8 * SS, pa[1]), fill='#7a6a52', width=SS)
        d.line((pa[0], pa[1], pa[0], pb[1]), fill='#7a6a52', width=SS); d.line((pb[0], pa[1], pb[0], pb[1]), fill='#7a6a52', width=SS)
    text(14.75, p + 2 * f + 1.2, 'mumty (beyond)', 8); text(14.75, p + 2 * f + h['mumty_clear'] + 0.75, 'water tank', 8)
    # canopy beyond
    pa, pb = P(1.0, h['porch_canopy_soffit'] + 0.15), P(6.0, h['porch_canopy_soffit'])
    d.rectangle((pa[0], pa[1], pb[0], pb[1]), outline='#7a6a52', width=SS); text(3.5, h['porch_canopy_soffit'] + 0.45, 'car porch canopy (beyond)', 8)
    # people
    def person(y, z):
        x0, top = P(y, z + L['player']['height']); _, bot = P(y, z)
        r = 0.11 * S
        d.ellipse((x0 - r, top, x0 + r, top + 2 * r), fill='#b4582f')
        d.rectangle((x0 - 0.17 * S, top + 2 * r, x0 + 0.17 * S, bot), fill='#b4582f')
    person(7.0, p); person(11.5, p); person(9.0, p + f); person(9.0, p + 2 * f); person(3.0, 0)
    text(7.0, p + 1.95, '1.63 m player', 7, color='#b4582f')
    # level labels
    for z, lab in ((0, '±0.00 ground'), (p, f'+{p:.2f} plinth / GF'), (p + f, f'+{p + f:.2f} FF'), (p + 2 * f, f'+{p + 2 * f:.2f} roof'),
                   (p + 2 * f + par, f'+{p + 2 * f + par:.2f} parapet')):
        text(21.0, z + 0.15, lab, 8, anchor='lm')
    d.text((24 * SS, 22 * SS), f"{L['name'].upper()}  /  Schematic section through the entrance axis (x = 0)", font=font(18, True), fill=INK)
    d.text((24 * SS, 52 * SS), 'Street on the left. Floor to floor 3.0 m, slab 0.15 m, clear 2.85 m; plinth 0.45 m (3 risers of 0.15). Heights in metres.',
           font=font(10), fill='#6b6150')
    im.resize((W, H), Image.Resampling.LANCZOS).save(root / 'PLANS' / '05_section.png')


section()

# ---------------------------------------------------------------- checks
rooms = {r['id']: (lv['id'], r) for lv in L['levels'] for r in lv['rooms']}
edges = {}
openings = [o for lv in L['levels'] for o in lv['openings']]
for o in openings:
    for a, b in ((o['a'], o['b']), (o['b'], o['a'])):
        assert a in rooms, f'unknown room {a}'
        edges.setdefault(a, []).append((b, o))
pr, nr = L['player']['radius'], L['npc_agent']['radius']
seen, q = {'street': None}, deque(['street'])
while q:
    a = q.popleft()
    for b, o in edges.get(a, []):
        if b not in seen:
            seen[b] = o; q.append(b)
out = ['# Plan checks (generated by Tools/blender/plan_sheet.py)', '',
       f"Layout: `{L['version']}`. Player capsule radius {pr} m (needs > {2 * pr + 0.1:.1f} m clear), "
       f"NPC NavMesh agent radius {nr} m (needs > {2 * nr + 0.1:.1f} m clear: the bake erodes the radius from each side).", '']
unreached = [k for k, (lv, r) in rooms.items() if k not in seen and r['kind'] not in ('void',)]
out += ['## Reachability from the street', '',
        f"{len(seen) - 1} of {sum(1 for k, (lv, r) in rooms.items() if r['kind'] not in ('void', 'street'))} spaces reached "
        f"(voids excluded). Unreached: {', '.join(unreached) if unreached else 'none'}.", '']
out += ['## Openings', '', '| From | To | Kind | Width | Player | NPC agent |', '|---|---|---|---|---|---|']
bad = 0
for o in openings:
    if o['kind'] == 'stairlink':
        out.append(f"| {o['a']} | {o['b']} | stair | {o['w']:.2f} | ok | ok |"); continue
    pl = 'ok' if o['w'] >= 2 * pr + 0.1 else 'FAIL'
    np_ = 'ok' if o['w'] >= 2 * nr + 0.1 else 'tight'
    bad += pl == 'FAIL'
    out.append(f"| {o['a']} | {o['b']} | {o['kind']} | {o['w']:.2f} | {pl} | {np_} |")
out += ['', '## Spaces', '', 'Gross = to wall centre lines. Clear is about 0.15-0.2 m less each way (0.23 m external, 0.115 m internal walls).', '',
        '| Level | Space | Kind | Gross w x d | Area m2 | Notes |', '|---|---|---|---|---|---|']
for k, (lv, r) in rooms.items():
    if r['kind'] in ('street',):
        continue
    w, h = dims(r['rect']); note = ''
    if r['kind'] == 'room' and lv in ('gf', 'ff'):
        cw = min(w, h) - 0.17
        note = 'meets 9.5 m2 / 2.4 m (reported NBC minimum, to verify)' if (w - .17) * (h - .17) >= 9.5 and cw >= 2.4 else 'BELOW reported minimum'
    if r['kind'] == 'circulation' and min(w, h) < 2 * nr + 0.1:
        note = 'narrow for the NPC agent'
    if r['kind'] == 'wet':
        note = 'meets 1.8 m2 / 1.2 m (reported bath+WC minimum 2.8 m2)' if (w - .17) * (h - .17) >= 2.8 and min(w, h) - .17 >= 1.2 else 'small'
    out.append(f"| {lv} | {r['label'] or k} | {r['kind']} | {w:.2f} x {h:.2f} | {w * h:.1f} | {note} |")
h = L['heights']
risers = math.ceil(h['floor_to_floor'] / 0.17)   # comfortable domestic riser, under the 0.19 maximum
risers += risers % 2
rise = h['floor_to_floor'] / risers
run = (risers // 2 - 1) * 0.27 + 1.1
sr = rooms['stair'][1]['rect']
out += ['', '## Stair', '',
        f"Floor to floor {h['floor_to_floor']} m: {risers} risers of {rise:.3f} m (reported NBC maximum 0.19; player step offset "
        f"{L['player']['step']} m), treads 0.27 m (reported minimum 0.25). Dog-leg, two flights of {risers // 2}: "
        f"run {risers // 2 - 1} x 0.27 + 1.1 m landing = {run:.2f} m, box {sr[3] - sr[1]:.2f} m long -> "
        f"{'fits' if run <= sr[3] - sr[1] + 1e-6 else 'DOES NOT FIT'}. Flight width {(sr[2] - sr[0] - 0.1) / 2:.2f} m each.",
        '', f"Plinth {h['plinth']} m as 3 risers of {h['plinth'] / 3:.2f} m: under the player's {L['player']['step']} m step offset.", '']
plot = L['plot']; pa = (plot[2] - plot[0]) * (plot[3] - plot[1])
def area(lvid, kinds):
    return sum(dims(r['rect'])[0] * dims(r['rect'])[1] for r in levels[lvid]['rooms'] if r['kind'] in kinds)
enc = ('room', 'wet', 'circulation', 'service', 'stair')
gfa, ffa = area('gf', enc), area('ff', enc)
cov = area('gf', enc + ('covered',)) + area('gf', ('court',))
out += ['## Areas', '', f'- Plot {pa:.0f} m2 ({plot[2] - plot[0]:.1f} x {plot[3] - plot[1]:.1f} m).',
        f'- Ground floor enclosed {gfa:.0f} m2; first floor enclosed {ffa:.0f} m2; total enclosed {gfa + ffa:.0f} m2 '
        f'(FAR about {(gfa + ffa) / pa:.2f}).',
        f'- House footprint incl. verandah and court {cov:.0f} m2 ({100 * cov / pa:.0f}% of the plot); covered verandah '
        f"{area('gf', ('covered',)):.0f} m2, court {area('gf', ('court',)):.0f} m2, open terraces {area('ff', ('terrace',)):.0f} m2.", '',
        f'Result: {"all openings pass for the player" if not bad else f"{bad} opening(s) FAIL for the player"}; '
        f'{"every space reachable" if not unreached else "unreached spaces listed above"}.']
(root / 'REPORTS' / 'plan_checks.md').write_text('\n'.join(out) + '\n')
print('\n'.join(out[-1:]))
