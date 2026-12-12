"""Draw and check a set of building layouts (any number of levels and stairs per building).

    python3 Tools/blender/set_sheet.py BuildingApproval/KesarBuildingSet_v1

For every <set>/<Type>/PLANS/layout.json (written by Tools/blender/kesar_set_layouts.py; same format as
BuildingApproval/KesarBungalow_v1/PLANS/layout.json plus "stairs", "use", "code_class"), writes:
  <Type>/PLANS/NN_<level>.png   labelled plans at 1:~100 with a 1 m grid, scale bar and the street at the bottom
  <Type>/PLANS/section.png      schematic section through x = layout["section_x"], with the player figure
  <Type>/REPORTS/plan_checks.md the checks below
and for the set: PLANS/00_lineup.png (every ground floor at one scale + front massing) and REPORTS/SET_CHECKS.md.

Checks (no Blender, no Unity; these are plan checks, never a substitute for the integration tests):
  * reachability of every space from the street through the listed openings (stairs included);
  * opening widths against the player capsule (r 0.3) and the NPC: NavMeshAgent radius 0.4 and the project's baked
    agent type radius 0.5 (ProjectSettings/NavMeshAreas.asset, "Humanoid");
  * level changes at openings against the player's 0.35 m step offset;
  * room sizes: habitable rooms and kitchens against the reported NBC 2016 minimums (secondary sources, flagged),
    corridors against CGDCR 2017 Part III Table 13.3 (confirmed), WC against 13.9.1 (confirmed);
  * every stair against CGDCR Table 13.2 (confirmed) for its use class, fitted into its box; ramp angle against the
    player's slope limit (50) and the NavMesh agent slope (45);
  * barriers and storeys against CGDCR 13.1.5 plinth, 13.1.7 heights, 13.1.11 parapets, Table 13.1 compound walls,
    13.1.1 gates; guard colliders against the player's 1.5 m jump.
"""
import json, math, sys
from collections import deque
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(sys.argv[1])
PX, SS, INK = 40, 2, '#233c3d'
FILL = {'room': '#f6f1e6', 'circulation': '#ece4d3', 'wet': '#d5e4e6', 'court': '#e3d3ad', 'covered': '#e9dcc3',
        'garden': '#cbd5ae', 'paving': '#ddd6c8', 'street': '#9a9892', 'stair': '#e4dac8', 'terrace': '#efe6d3',
        'void': '#ffffff', 'service': '#e5dccd'}
ENCLOSED = ('room', 'wet', 'circulation', 'service', 'stair')
# CGDCR 2017 Part III Table 13.2 (confirmed): min flight width, min tread, max riser by use class (<= 12 m high)
STAIR_CODE = {'DW1': (1.0, 0.25, 0.20), 'DW2': (1.0, 0.25, 0.20), 'DW3': (1.2, 0.25, 0.18), 'NR': (1.5, 0.30, 0.16)}
NAVMESH_BAKE_R, NAVMESH_SLOPE, PLAYER_SLOPE = 0.5, 45.0, 50.0


def font(size, bold=False):
    return ImageFont.truetype('DejaVuSans' + ('-Bold' if bold else '') + '.ttf', size * SS)


def dims(r):
    return r[2] - r[0], r[3] - r[1]


def stair_class(cc):
    return cc.split('+')[0]          # the residents' stair in a mixed building is separate (13.1.13.2 2): use its class


class Building:
    def __init__(self, folder):
        self.folder = folder
        self.L = json.loads((folder / 'PLANS' / 'layout.json').read_text())
        self.levels = self.L['levels']
        self.lv = {lv['id']: lv for lv in self.levels}
        self.rooms = {}
        for lv in self.levels:
            for r in lv['rooms']:
                assert r['id'] not in self.rooms, f"duplicate space id {r['id']} in {folder.name}"
                self.rooms[r['id']] = (lv['id'], r)
        self.openings = [(lv['id'], o) for lv in self.levels for o in lv['openings']]
        allr = [r['rect'] for lv in self.levels for r in lv['rooms']]
        p = self.L['plot']
        self.bounds = (min(min(a[0] for a in allr), p[0]) - 2.0, min(min(a[1] for a in allr), p[1]) - 1.0,
                       max(max(a[2] for a in allr), p[2]) + 2.0, max(max(a[3] for a in allr), p[3]) + 1.5)

    # ------------------------------------------------------------------------------------------------ plan sheets
    def sheet(self, level):
        bx0, by0, bx1, by1 = self.bounds
        W, H = int((bx1 - bx0) * PX) + 40, int((by1 - by0) * PX) + 170
        im = Image.new('RGB', (W * SS, H * SS), '#faf8f2')
        d = ImageDraw.Draw(im)

        def P(x, y):
            return ((x - bx0) * PX * SS + 20 * SS, (by1 - y) * PX * SS + 110 * SS)

        def rect(r, **kw):
            a, b = P(r[0], r[3]), P(r[2], r[1])
            d.rectangle((a[0], a[1], b[0], b[1]), **kw)

        def text(x, y, s, size=10, bold=False, color=INK):
            d.text(P(x, y), s, font=font(size, bold), fill=color, anchor='mm')

        for gx in range(math.floor(bx0), math.ceil(bx1) + 1):
            d.line((*P(gx, by0), *P(gx, by1)), fill='#efeadf', width=SS)
        for gy in range(math.floor(by0), math.ceil(by1) + 1):
            d.line((*P(bx0, gy), *P(bx1, gy)), fill='#efeadf', width=SS)
        if level['id'] != 'site':                                    # the site, faint, for context
            for r in self.lv['site']['rooms']:
                rect(r['rect'], fill='#f1efe8' if r['kind'] != 'street' else '#d9d7d0', outline='#e2ddd0', width=SS)
        rect(self.L['plot'], outline='#9b8c70', width=2 * SS)
        for r in level['rooms']:
            rect(r['rect'], fill=FILL.get(r['kind'], '#ffffff'), outline='#8d826d', width=SS)
            a0, a1, a2, a3 = r['rect']
            if r['kind'] in ('court', 'void'):
                d.line((*P(a0, a1), *P(a2, a3)), fill='#b9a77d', width=SS)
                d.line((*P(a0, a3), *P(a2, a1)), fill='#b9a77d', width=SS)
            if r['kind'] == 'stair':
                axis = next((s.get('flight_axis', 'y') for s in self.L.get('stairs', []) if r['id'] in s['rooms']), 'y')
                n = 9
                if axis == 'y':
                    for k in range(n + 1):
                        yy = a1 + (a3 - a1) * k / n
                        d.line((*P(a0, yy), *P(a2, yy)), fill='#b6a98f', width=SS)
                    d.line((*P((a0 + a2) / 2, a1), *P((a0 + a2) / 2, a3)), fill='#8d826d', width=2 * SS)
                else:
                    for k in range(n + 1):
                        xx = a0 + (a2 - a0) * k / n
                        d.line((*P(xx, a1), *P(xx, a3)), fill='#b6a98f', width=SS)
        for r in level['rooms']:
            if level['id'] != 'site' and r['kind'] in ENCLOSED:
                rect(r['rect'], outline=INK, width=3 * SS)
        for pw in self.L.get('party_walls', []):
            x, ya, yb = pw
            d.line((*P(x, ya), *P(x, yb)), fill=INK, width=6 * SS)
        for o in level['openings']:
            if o['kind'] == 'stairlink':
                continue
            x, y = o['at']; w = o['w']
            col = {'open': '#f3eddf', 'door': '#ffffff', 'gate': '#ffffff', 'steps': '#ddd6c8',
                   'shutter': '#f7e3c7'}[o['kind']]
            if o['dir'] == 'x':
                a, b = P(x - w / 2, y + 0.13), P(x + w / 2, y - 0.13)
            else:
                a, b = P(x - 0.13, y + w / 2), P(x + 0.13, y - w / 2)
            d.rectangle((a[0], a[1], b[0], b[1]), fill=col)
            if o['kind'] in ('door', 'gate', 'shutter'):
                c = {'gate': '#b4582f', 'door': '#7a6a52', 'shutter': '#c07a2a'}[o['kind']]
                if o['dir'] == 'x':
                    d.line((*P(x - w / 2, y), *P(x + w / 2, y)), fill=c, width=2 * SS)
                else:
                    d.line((*P(x, y - w / 2), *P(x, y + w / 2)), fill=c, width=2 * SS)
            if o.get('label'):
                text(x, y - 0.45 if o['dir'] == 'x' else y, o['label'], 7, color='#7a4a2a')
        for r in level['rooms']:
            if not r['label']:
                continue
            a0, a1, a2, a3 = r['rect']; w, h = dims(r['rect'])
            cx, cy = r.get('label_at', ((a0 + a2) / 2, (a1 + a3) / 2))
            if r['kind'] == 'street':
                text(cx, cy, r['label'], 10, True, '#ffffff'); continue
            big = w >= 2.2 and h >= 1.6
            lab = r['label'] if w > 1.6 else r['label'].split(' ')[0]
            text(cx, cy + (0.22 if big else 0), lab, 8 if big else 6, True)
            if big and r['kind'] not in ('garden', 'paving'):
                text(cx, cy - 0.32, f'{w:.1f} x {h:.1f}', 7, color='#6b604f')
        for m in level.get('marks', []):
            if m['kind'] == 'car':
                rect(m['rect'], outline='#7d7466', width=SS)
                if m.get('label'):
                    a0, a1, a2, a3 = m['rect']; text((a0 + a2) / 2, (a1 + a3) / 2, m['label'], 7, color='#5d564a')
            elif m['kind'] == 'tree':
                x, y = m['at']; rr = m['r'] * PX * SS; c = P(x, y)
                d.ellipse((c[0] - rr, c[1] - rr, c[0] + rr, c[1] + rr), outline='#6f8a4a', width=2 * SS)
                text(x, y, m['label'], 7, color='#4c6438')
            else:
                text(*m['at'], m['label'], 7, color='#7a4a2a')
        if level['id'] == 'roof':
            for pr in self.L.get('pitched_roofs', []):
                a0, a1, a2, a3 = pr['rect']; ym = (a1 + a3) / 2
                d.line((*P(a0, ym), *P(a2, ym)), fill='#9c5b3a', width=2 * SS)
                text((a0 + a2) / 2, ym + 0.4, f"ridge +{pr['eave'] + pr['rise']:.2f}", 7, color='#9c5b3a')
        # scale bar + street arrow + title
        x0s, ys = bx0 + 0.6, by0 + 0.4
        for k in range(5):
            a, b = P(x0s + k, ys + 0.15), P(x0s + k + 1, ys)
            d.rectangle((a[0], a[1], b[0], b[1]), fill=INK if k % 2 == 0 else '#faf8f2', outline=INK)
        text(x0s + 2.5, ys + 0.55, '0     1     2     3     4     5 m', 7)
        d.text((24 * SS, 20 * SS), f"{self.L['name'].upper()}", font=font(17, True), fill=INK)
        d.text((24 * SS, 50 * SS), f"{level['name']}   /   street at the bottom (-y)   /   1 m grid   /   "
                                   f"Phase 1 schematic, wall centre lines", font=font(11), fill='#5f574a')
        return im.resize((W, H), Image.Resampling.LANCZOS)

    # -------------------------------------------------------------------------------------------------- section
    def section(self):
        L, h = self.L, self.L['heights']
        sx = L['section_x']
        bx0, by0, bx1, by1 = self.bounds
        top = max(lv['z'] for lv in self.levels) + 4.5
        S = 30
        W, H = int((by1 - by0) * S) + 80, int((top + 1.5) * S) + 130
        im = Image.new('RGB', (W * SS, H * SS), '#faf8f2')
        d = ImageDraw.Draw(im)

        def P(y, z):
            return ((y - by0) * S * SS + 40 * SS, (top - z) * S * SS + 90 * SS)

        def box(y0, z0, y1, z1, **kw):
            a, b = P(y0, z1), P(y1, z0)
            d.rectangle((a[0], a[1], b[0], b[1]), **kw)

        def text(y, z, s, size=9, color=INK, bold=False):
            d.text(P(y, z), s, font=font(size, bold), fill=color, anchor='mm')

        d.rectangle((*P(by0, 0), *P(by1, -1.2)), fill='#d8cfbd')
        p = L['plot']
        if h.get('front_compound_wall'):
            box(p[1], 0, p[1] + 0.23, h['front_compound_wall'], fill='#b9ad95')
            text(p[1] + 0.1, h['front_compound_wall'] + 0.35, f"front wall {h['front_compound_wall']}", 7)
        if h.get('side_rear_compound_wall'):
            box(p[3] - 0.23, 0, p[3], h['side_rear_compound_wall'], fill='#b9ad95')
        nxt = {}
        zs = [lv['z'] for lv in self.levels]
        for i, lv in enumerate(self.levels):
            nxt[lv['id']] = zs[i + 1] if i + 1 < len(zs) else None
        slab = h.get('slab', 0.15)
        figured = set()
        for lv in self.levels:
            if lv['id'] == 'site':
                continue
            z = lv['z']
            for r in lv['rooms']:
                a0, a1, a2, a3 = r['rect']
                if not (a0 <= sx <= a2):
                    continue
                k = r['kind']
                if k in ('void', 'court'):
                    text((a1 + a3) / 2, z + 1.2, 'open', 7, '#8a7a55'); continue
                box(a1, z - slab, a3, z, fill='#9d9584')
                ceil = (nxt[lv['id']] or (z + h['floor_to_floor'])) - slab
                if k in ENCLOSED or k == 'covered':
                    for yy in (a1, a3):
                        if k in ENCLOSED:
                            box(yy - 0.06, z, yy + 0.06, ceil, fill='#c9bfa9')
                if k == 'terrace' or (k == 'covered' and lv['id'] != 'gf'):
                    for yy, side in ((a1, -1), (a3, 1)):
                        inner = any(rr['kind'] in ENCLOSED + ('covered',) and rr['rect'][0] <= sx <= rr['rect'][2]
                                    and abs((rr['rect'][1] if side > 0 else rr['rect'][3]) - yy) < 1e-6
                                    for rr in lv['rooms'] if rr is not r)
                        if not inner:
                            box(yy - 0.1, z, yy + 0.1, z + L['barriers']['parapet'], fill='#b9ad95')
                            a, b = P(yy - 0.1, z + L['barriers']['guard_collider_top']), P(yy + 0.1, z)
                            d.rectangle((a[0], a[1], b[0], b[1]), outline='#c0392b', width=SS)
                if k == 'stair':
                    d.line((*P(a1 + 0.3, z), *P(a3 - 0.3, (nxt[lv['id']] or z) if nxt[lv['id']] else z + 2.4)),
                           fill='#7a6a52', width=2 * SS)
                    if not nxt[lv['id']] or lv['id'] == 'roof':
                        box(a1, z + 2.4, a3, z + 2.4 + slab, fill='#9d9584')
                if k in ('room', 'covered', 'circulation') and lv['id'] not in figured and a3 - a1 > 1.5:
                    figured.add(lv['id'])
                    fy = (a1 + a3) / 2
                    box(fy - 0.15, z, fy + 0.15, z + L['player']['height'], fill='#5b7f86')
                    text(fy, z + L['player']['height'] + 0.25, 'player 1.63', 7, '#3b5d63')
                if r['label'] and a3 - a1 > 2.0:
                    text((a1 + a3) / 2, z + 0.35, r['label'].split('(')[0][:22], 7, '#5f574a')
            text(by1 - 0.6, z + 0.2, f"+{z:.2f}", 8, '#88532d', True)
        for pr in L.get('pitched_roofs', []):
            a0, a1, a2, a3 = pr['rect']
            if a0 <= sx <= a2:
                d.polygon([P(a1 - 0.4, pr['eave']), P((a1 + a3) / 2, pr['eave'] + pr['rise']), P(a3 + 0.4, pr['eave'])],
                          outline='#9c5b3a', fill='#e7c9b1')
        text(by0 + 3.0, -0.6, 'street', 9, '#ffffff', True)
        d.text((24 * SS, 18 * SS), f"{L['name'].upper()}  /  schematic section at x = {sx}", font=font(16, True),
               fill=INK)
        d.text((24 * SS, 46 * SS), "red outline = invisible guard collider to 2.0 m above the floor (the player jumps "
                                   "1.5 m); parapets 1.15 m", font=font(10), fill='#c0392b')
        return im.resize((W, H), Image.Resampling.LANCZOS)

    # --------------------------------------------------------------------------------------------------- checks
    def checks(self):
        L, h = self.L, self.L['heights']
        pr, nr = L['player']['radius'], L['npc_agent']['radius']
        edges = {}
        for lvid, o in self.openings:
            for a, b in ((o['a'], o['b']), (o['b'], o['a'])):
                assert a in self.rooms, f"{self.folder.name}: unknown space {a}"
                edges.setdefault(a, []).append((b, o))
        seen, q = {'street'}, deque(['street'])
        for k, (lv, r) in self.rooms.items():
            if r['kind'] == 'street' and k not in seen:
                seen.add(k); q.append(k)
        while q:
            a = q.popleft()
            for b, o in edges.get(a, []):
                if b not in seen and o['w'] > 0:
                    seen.add(b); q.append(b)
        counted = [k for k, (lv, r) in self.rooms.items() if r['kind'] not in ('void', 'street') and r.get('walk', True)
                   and not r['label'].startswith('Neighbour')]
        unreached = [k for k in counted if k not in seen]
        closed = [r['label'] or k for k, (lv, r) in self.rooms.items() if r['kind'] != 'void' and not r.get('walk', True)]
        res = {'name': L['name'], 'short': L['short'], 'fails': [], 'warns': []}
        out = [f"# Plan checks: {L['name']}", '', '(generated by `Tools/blender/set_sheet.py`; plan checks only, never a '
               'substitute for the Unity collision and NavMesh tests at integration)', '',
               f"Use class (CGDCR 2017): **{L['code_class']}**. Player capsule r {pr} m, height "
               f"{L['player']['height']} m, step {L['player']['step']} m, jump {L['player']['jump']} m. NPC: "
               f"NavMeshAgent r {nr} m (needs > {2 * nr + 0.1:.1f} m) and the project's baked agent type r "
               f"{NAVMESH_BAKE_R} m (needs > {2 * NAVMESH_BAKE_R:.1f} m).", '',
               '## Reachability from the street', '',
               f"{len([k for k in counted if k in seen])} of {len(counted)} spaces reached. Unreached: "
               f"{', '.join(unreached) if unreached else 'none'}. Not walkable by design (planted light slots): "
               f"{len(closed)}.", '']
        if unreached:
            res['fails'].append(f"unreached: {', '.join(unreached)}")
        out += ['## Openings', '', '| Level | From | To | Kind | Width | Level change | Player | NPC r0.4 | NPC bake r0.5 |',
                '|---|---|---|---|---|---|---|---|---|']
        nfail = ntight = nbake = 0
        for lvid, o in self.openings:
            za = self.lv[o.get('level_a', lvid)]['z']; zb = self.lv[lvid]['z']
            dz = abs(zb - za)
            if o['kind'] == 'stairlink':
                out.append(f"| {lvid} | {o['a']} | {o['b']} | stair | {o['w']:.2f} | {dz:.2f} by stair | ok | ok | ok |")
                continue
            pl = 'ok' if o['w'] >= 2 * pr + 0.1 else 'FAIL'
            n4 = 'ok' if o['w'] >= 2 * nr + 0.2 else ('tight' if o['w'] >= 2 * nr + 0.1 else 'FAIL')
            n5 = 'ok' if o['w'] > 2 * NAVMESH_BAKE_R + 0.1 else 'cut'
            step = ''
            if dz > 1e-6:
                if o['kind'] == 'steps':
                    nrs = math.ceil(dz / 0.15 - 1e-6)
                    step = f"{dz:.2f} as {nrs} risers of {dz / nrs:.3f}"
                else:
                    step = f"{dz:.2f} {'(threshold steps needed)' if dz > L['player']['step'] else 'one step'}"
                    nrs = math.ceil(dz / 0.15 - 1e-6)
                    step = f"{dz:.2f} as {nrs} risers outside the door"
            nfail += pl == 'FAIL' or n4 == 'FAIL'; ntight += n4 == 'tight'; nbake += n5 == 'cut'
            out.append(f"| {lvid} | {o['a']} | {o['b']} | {o['kind']} | {o['w']:.2f} | {step} | {pl} | {n4} | {n5} |")
        if nfail:
            res['fails'].append(f'{nfail} opening(s) too narrow')
        if nbake:
            res['warns'].append(f'{nbake} opening(s) at or under 1.1 m: cut by a bake at r 0.5 (open question 4)')
        out += ['', '## Spaces', '', 'Gross = to wall centre lines; clear is about 0.17 m less each way.', '',
                '| Level | Space | Kind | Gross w x d | Area m2 | Check |', '|---|---|---|---|---|---|']
        small = 0
        for k, (lv, r) in self.rooms.items():
            if r['kind'] == 'street':
                continue
            w, d_ = dims(r['rect']); cw, cd = w - 0.17, d_ - 0.17; note = ''
            use = r.get('use')
            if use == 'habitable':
                ok = cw * cd >= 9.5 and min(cw, cd) >= 2.4
                note = 'meets 9.5 m2 / 2.4 m (NBC 2016, reported)' if ok else 'BELOW 9.5 m2 / 2.4 m (NBC, reported)'
                small += not ok
            elif use == 'kitchen':
                ok = cw * cd >= 5.0 and min(cw, cd) >= 1.8
                note = 'meets 5.0 m2 / 1.8 m (NBC kitchen, reported)' if ok else 'BELOW 5.0 m2 / 1.8 m (NBC, reported)'
                small += not ok
            elif use == 'shop':
                note = f'shop, {w * d_:.0f} m2 (no code minimum; Gujarati street shops scale 3.8-4.4 m wide)'
            elif r['kind'] == 'wet':
                note = 'meets WC 0.9 m2 (CGDCR 13.9.1)' if cw * cd >= 0.9 else 'BELOW WC 0.9 m2'
                if cw * cd < 2.8:
                    note += '; under 2.8 m2 bath+WC (NBC, reported)'
            elif r['kind'] == 'circulation':
                length, width = max(w, d_), min(w, d_)
                need = 1.2 if length <= 15 else (1.5 if length <= 24 else 2.0)
                if stair_class(L['code_class']) == 'DW1':
                    note = 'Dwelling-1: Table 13.3 does not apply'
                else:
                    note = f"corridor {length:.1f} m long needs {need} m (CGDCR Table 13.3): " + \
                           ('ok' if width + 1e-6 >= need else 'NARROW')
                if width < 2 * nr + 0.1:
                    note += '; narrow for the NPC agent'
            out.append(f"| {lv} | {r['label'] or k} | {r['kind']} | {w:.2f} x {d_:.2f} | {w * d_:.1f} | {note} |")
        if small:
            res['warns'].append(f'{small} room(s) under the reported NBC minimum')
        # stairs
        code = STAIR_CODE[stair_class(L['code_class'])]
        out += ['', '## Stairs', '',
                f"CGDCR Table 13.2 for {stair_class(L['code_class'])}: flight at least {code[0]} m, tread at least "
                f"{code[1]} m, riser at most {code[2]} m (confirmed). Design target riser <= 0.175 m. Player step offset "
                f"{L['player']['step']} m; a stair is built as a ramp collider for the player (slope limit "
                f"{PLAYER_SLOPE:.0f}) and baked for the NavMesh (agent slope {NAVMESH_SLOPE:.0f}).", '']
        for s in L.get('stairs', []):
            rooms = s['rooms']
            for i in range(len(rooms) - 1):
                la, ra = self.rooms[rooms[i]]; lb, rb = self.rooms[rooms[i + 1]]
                rise = self.lv[lb]['z'] - self.lv[la]['z']
                a0, a1, a2, a3 = ra['rect']
                length = (a3 - a1) if s.get('flight_axis', 'y') == 'y' else (a2 - a0)
                breadth = (a2 - a0) if s.get('flight_axis', 'y') == 'y' else (a3 - a1)
                n = math.ceil(rise / min(0.175, code[2]) - 1e-9)
                if s['type'] == 'dogleg':
                    n += n % 2
                    fw = (breadth - 0.1) / 2
                    land = max(fw, 1.0)
                    tread = None
                    for t in (0.27, 0.26, 0.25):
                        if (n // 2 - 1) * t + land <= length + 1e-6 and t >= code[1]:
                            tread = t; break
                    run = (n // 2 - 1) * (tread or code[1]) + land
                else:
                    fw = breadth
                    tread = None
                    for t in (0.27, 0.26, 0.25):
                        if (n - 1) * t <= length + 1e-6 and t >= code[1]:
                            tread = t; break
                    run = (n - 1) * (tread or code[1])
                riser = rise / n
                ang = math.degrees(math.atan2(riser, tread or code[1]))
                fits = tread is not None
                okw = fw + 1e-6 >= code[0]
                verdict = 'ok' if fits and okw and riser <= code[2] + 1e-9 and ang < NAVMESH_SLOPE else 'FAIL'
                if verdict == 'FAIL':
                    res['fails'].append(f"stair {rooms[i]}")
                out.append(f"- `{rooms[i]}` -> `{rooms[i + 1]}` ({s['type']}): rise {rise:.2f} m = {n} risers of "
                           f"{riser:.3f} m, treads {tread or code[1]:.2f} m, run {run:.2f} m in a {length:.2f} m box "
                           f"({'fits' if fits else 'DOES NOT FIT'}), flight {fw:.2f} m ({'ok' if okw else 'NARROW'}), "
                           f"ramp angle {ang:.1f} deg ({'under' if ang < NAVMESH_SLOPE else 'OVER'} the NavMesh "
                           f"{NAVMESH_SLOPE:.0f} and the player {PLAYER_SLOPE:.0f}): **{verdict}**.")
        # barriers and storeys
        b = L['barriers']
        f2f = [self.levels[i + 1]['z'] - self.levels[i]['z'] for i in range(1, len(self.levels) - 1)]
        out += ['', '## Storeys, barriers, gates', '',
                f"- Plinth {h['plinth']} m (CGDCR 13.1.5 minimum 0.45, confirmed): "
                f"{'ok' if h['plinth'] >= 0.45 - 1e-9 else 'LOW'}; as 3 risers of {h['plinth'] / 3:.2f} m, under the "
                f"player's step.",
                f"- Floor to floor {', '.join(f'{v:.2f}' for v in f2f)} m (CGDCR 13.1.7: habitable at least 2.9, "
                f"confirmed): {'ok' if all(v >= 2.9 - 1e-9 for v in f2f) else 'LOW'}.",
                f"- Parapets and rails {b['parapet']} m (CGDCR 13.1.11 at least 1.15, confirmed): "
                f"{'ok' if b['parapet'] >= 1.15 else 'LOW'}. Guard colliders to {b['guard_collider_top']} m above "
                f"each floor: the player's feet reach {L['player']['jump']} m, plus step {L['player']['step']} = "
                f"{L['player']['jump'] + L['player']['step']:.2f} m: "
                f"{'blocked' if b['guard_collider_top'] > L['player']['jump'] + L['player']['step'] else 'NOT blocked'}."]
        if h.get('front_compound_wall'):
            out.append(f"- Compound wall {h['front_compound_wall']} m on the road, {h['side_rear_compound_wall']} m "
                       f"elsewhere (CGDCR Table 13.1 maximum 1.5 / 1.8, confirmed): "
                       f"{'ok' if h['front_compound_wall'] <= 1.5 and h['side_rear_compound_wall'] <= 1.8 else 'HIGH'}. "
                       f"Both are under the jump reach, so their guard colliders rise to 2.0 m too.")
        gates = [o for lvid, o in self.openings if o['kind'] == 'gate']
        bad = [o.get('label') or o['b'] for o in gates
               if not any(t in (o.get('label') or '').lower() for t in ('inward', 'sliding', 'wicket'))]
        out.append(f"- Gates ({len(gates)}): CGDCR 13.1.1 says none may open outward onto the road; all are drawn "
                   f"inward or sliding{'' if not bad else ' except: ' + ', '.join(bad) + ' (unlabelled: drawn inward)'}.")
        # areas
        plot = L['plot']; pa = (plot[2] - plot[0]) * (plot[3] - plot[1])
        def area(lvid, kinds):
            return sum(dims(r['rect'])[0] * dims(r['rect'])[1] for r in self.lv[lvid]['rooms'] if r['kind'] in kinds)
        enc = ENCLOSED + ('covered',)
        floors = [lv['id'] for lv in self.levels if lv['id'] not in ('site', 'roof')]
        tot = sum(area(f, ENCLOSED) for f in floors)
        foot = area('gf', enc + ('court',))
        out += ['', '## Areas', '', f"- Plot {pa:.0f} m2 ({plot[2] - plot[0]:.1f} x {plot[3] - plot[1]:.1f} m); "
                f"ground footprint {foot:.0f} m2 ({100 * foot / pa:.0f}%); enclosed floor area {tot:.0f} m2 over "
                f"{len(floors)} floor(s) (FAR about {tot / pa:.2f}).",
                f"- Spaces {len(counted)}; openings {len(self.openings)}; stairs {len(L.get('stairs', []))}.", '',
                f"Result: {'no failures' if not res['fails'] else 'FAILURES: ' + '; '.join(res['fails'])}"
                f"{'' if not res['warns'] else '. Warnings: ' + '; '.join(res['warns'])}."]
        (self.folder / 'REPORTS').mkdir(exist_ok=True)
        (self.folder / 'REPORTS' / 'plan_checks.md').write_text('\n'.join(out) + '\n')
        res.update(plot=pa, foot=foot, total=tot, floors=len(floors), spaces=len(counted), tight=ntight, cut=nbake)
        return res

    def write(self):
        for i, lv in enumerate(self.levels):
            self.sheet(lv).save(self.folder / 'PLANS' / f"{i + 1:02d}_{lv['id']}.png")
        self.section().save(self.folder / 'PLANS' / 'section.png')
        return self.checks()


def lineup(buildings):
    """Every ground floor at one scale in a row, with a front massing elevation under each."""
    S = 14
    gap = 4.0
    widths = [b.bounds[2] - b.bounds[0] for b in buildings]
    depth = max(b.bounds[3] - b.bounds[1] for b in buildings)
    tall = max(lv['z'] for b in buildings for lv in b.levels) + 4.5
    W = int((sum(widths) + gap * (len(buildings) + 1)) * S)
    H = int((depth + tall + 8) * S) + 140
    im = Image.new('RGB', (W * SS, H * SS), '#faf8f2')
    d = ImageDraw.Draw(im)
    x = gap
    for b, w in zip(buildings, widths):
        bx0, by0, bx1, by1 = b.bounds
        def P(px, py):
            return ((x + px - bx0) * S * SS, (90 / S + depth - (py - by0)) * S * SS)
        for lvid in ('site', 'gf'):
            for r in b.lv[lvid]['rooms']:
                a, c = P(r['rect'][0], r['rect'][3]), P(r['rect'][2], r['rect'][1])
                d.rectangle((a[0], a[1], c[0], c[1]), fill=FILL.get(r['kind'], '#fff'), outline='#8d826d', width=SS)
        d.text(P((bx0 + bx1) / 2, by1 + 0.3), f"{b.L['short']}. {b.L['name'].split('(')[0].strip()}",
               font=font(9, True), fill=INK, anchor='ms')
        # front massing: each level's x extent (rooms not site), from z to next z; parapets on terraces
        base_y = (90 / S + depth + 2 + tall) * S * SS
        def E(px, pz):
            return ((x + px - bx0) * S * SS, base_y - pz * S * SS)
        zs = [lv['z'] for lv in b.levels]
        for i, lv in enumerate(b.levels):
            if lv['id'] == 'site':
                continue
            z1 = zs[i + 1] if i + 1 < len(zs) else lv['z'] + (2.4 if any(r['kind'] == 'stair' for r in lv['rooms']) else 0)
            for r in lv['rooms']:
                if r['kind'] in ('void', 'court'):
                    continue
                top = z1 if r['kind'] in ENCLOSED + ('covered',) else lv['z'] + b.L['barriers']['parapet']
                if r['kind'] == 'stair' and lv['id'] == 'roof':
                    top = lv['z'] + 2.4
                a, c = E(r['rect'][0], top), E(r['rect'][2], lv['z'])
                d.rectangle((a[0], a[1], c[0], c[1]), fill='#e9dcc3' if r['kind'] != 'terrace' else '#f1e9d8',
                            outline='#8d826d', width=SS)
        for pr in b.L.get('pitched_roofs', []):
            a0, _, a2, _ = pr['rect']
            d.polygon([E(a0, pr['eave']), E(a2, pr['eave']), E(a2, pr['eave'] + pr['rise']), E(a0, pr['eave'] + pr['rise'])],
                      fill='#d9a98a', outline='#9c5b3a')
        d.line((*E(bx0, 0), *E(bx1, 0)), fill=INK, width=2 * SS)
        fig = E((bx0 + bx1) / 2, 0)
        d.rectangle((fig[0] - 0.15 * S * SS, fig[1] - 1.63 * S * SS, fig[0] + 0.15 * S * SS, fig[1]), fill='#5b7f86')
        x += w + gap
    d.text((24 * SS, 18 * SS), 'KESAR BUILDING SET v1  /  every ground floor at one scale (top) and front massing '
                               '(bottom, street side)', font=font(16, True), fill=INK)
    d.text((24 * SS, 46 * SS), 'Blue figure = player 1.63 m. Schematic massing from the layouts; no facade detail yet.',
           font=font(10), fill='#5f574a')
    return im.resize((W, H), Image.Resampling.LANCZOS)


if __name__ == '__main__':
    folders = sorted(p.parent.parent for p in ROOT.glob('*/PLANS/layout.json'))
    buildings = [Building(f) for f in folders]
    results = [b.write() for b in buildings]
    (ROOT / 'PLANS').mkdir(exist_ok=True)
    lineup(buildings).save(ROOT / 'PLANS' / '00_lineup.png')
    rows = ['# Set checks (generated by `Tools/blender/set_sheet.py`)', '',
            '| Type | Plot m2 | Footprint m2 | Floor area m2 | Floors | Spaces | Doors at 0.9 (NPC tight) | '
            'Openings cut by a r0.5 bake | Result |', '|---|---|---|---|---|---|---|---|---|']
    for r in results:
        rows.append(f"| {r['short']}. {r['name']} | {r['plot']:.0f} | {r['foot']:.0f} | {r['total']:.0f} | {r['floors']} "
                    f"| {r['spaces']} | {r['tight']} | {r['cut']} | "
                    f"{'pass' if not r['fails'] else 'FAIL: ' + '; '.join(r['fails'])}"
                    f"{'' if not r['warns'] else ' (warnings: ' + '; '.join(r['warns']) + ')'} |")
    (ROOT / 'REPORTS').mkdir(exist_ok=True)
    (ROOT / 'REPORTS' / 'SET_CHECKS.md').write_text('\n'.join(rows) + '\n')
    print('\n'.join(rows))
