"""Concept only, NOT approved, not integrated. Writes the police uniform SVG sheets next to this file.

Run: python3 draw_police.py   (pure Python, no dependencies; touches nothing outside this folder)
"""
import os
from figure import (BODY, SKIN, Y, LINE, poly, path, rect, circle, ellipse, text, mirror, side_pair, arm, arm_at, legs,
                    hands, feet, head, side_head, side_torso, side_legs, side_arm, side_foot, group, svg, scale_for)

HERE = os.path.dirname(os.path.abspath(__file__))

# ---- palette (station palette from Tools/blender/crime_station_textures.py, extended for cloth) ----
C = dict(
    indigo='#2E3B66',        # shirt: a step lighter than the station's INDIGO 40,52,92 so shirt and trousers separate
    indigo_dk='#1A213E',     # trousers, cap crown, slide base: station INDIGO_DK 26,33,62
    indigo_seam='#11162B',   # seams, pocket flaps, shadows
    saffron='#DE8C30',       # station SAFFRON 222,140,48: identification only (cap band, slide marks, emblem ring, back underline)
    saffron_soft='#F0C68C',  # station SAFFRON_SOFT: lettering on indigo
    teal='#2E8084',          # station TEAL: tech accents (collar strip, data badge, radio light, officer piping)
    teal_glow='#5FE0D6',     # emissive version of the teal strip (night readability; one emissive mask, no lights)
    warm='#F6F0E4',          # station WARM white: name plate, back lettering, traffic cap cover, gloves
    leather='#1C1C1E',       # belt, boots, holders
    metal='#8A9098',         # buckle, clips
    vest='#2A3040',          # response vest (charcoal indigo)
    reflect='#C9CED4',       # retro-reflective silver of the traffic sash (needs a later shader test at night)
)

RANKS = [
    ('R0', 'Constable', 'plain slide, saffron tip'),
    ('R1', 'Head Constable', 'three saffron bars'),
    ('R2', 'Sub-Inspector', 'two listening pips'),
    ('R3', 'Inspector', 'three pips + teal piping'),
    ('R4', 'Station Officer', 'emblem + one pip, saffron border'),
]


# ------------------------------------------------------------------ insignia (original: the Listening Arch)

def emblem(cx, cy, r, ring=C['saffron'], fill=C['warm'], ground=C['indigo_dk'], detail=True):
    """Stepped arch (a chhatri / jharokha outline) holding a ring with three sound arcs and a dot.
    Derived from the approved station emblem (ring + sound arcs, hearing-first policing). Not any real force's badge."""
    s = r / 50.0
    def P(x, y):
        return (cx + x * s, cy + y * s)
    arch = [P(-40, 46), P(-40, -6), P(-32, -6), P(-32, -20), P(-22, -20), P(-22, -32), P(-10, -32), P(-10, -42),
            P(0, -52), P(10, -42), P(10, -32), P(22, -32), P(22, -20), P(32, -20), P(32, -6), P(40, -6), P(40, 46)]
    out = [poly(arch, ground, ring, max(1.2, 3 * s))]
    out.append(circle(cx, cy + 6 * s, 26 * s, ground, ring, max(1.0, 3.2 * s)))
    if detail:
        for k, rr in enumerate((8, 14, 20)):
            a0x, a0y = cx - rr * s * 0.94, cy + 6 * s + rr * s * 0.34
            a1x, a1y = cx + rr * s * 0.94, a0y
            out.append(path(f'M{a0x:.1f},{a0y:.1f} A{rr * s:.1f},{rr * s:.1f} 0 0 1 {a1x:.1f},{a1y:.1f}', 'none', fill, max(0.8, 2.4 * s)))
    out.append(circle(cx, cy + 6 * s + 3 * s, 3.2 * s, fill, fill, 0.5))
    return out


def pip(cx, cy, r, col=C['saffron']):
    """The rank pip: a listening ring with a dot (replaces the star used by real forces)."""
    return [circle(cx, cy, r, 'none', col, max(0.8, r * 0.35)), circle(cx, cy, r * 0.35, col, col, 0.3)]


def slide(rank, x, y, w, h):
    """A shoulder slide seen flat (rank sheet). Rank is atlas-only: same mesh, different UV tile."""
    out = [rect(x, y, w, h, C['indigo_dk'], LINE, 1.4, rx=h * 0.18)]
    if rank == 'R0':
        out.append(rect(x + w - h * 0.35, y, h * 0.35, h, C['saffron'], LINE, 0.8))
    if rank == 'R1':
        for i in range(3):
            bx = x + w * 0.28 + i * w * 0.17
            out.append(poly([(bx, y + h * 0.18), (bx + w * 0.07, y + h * 0.18), (bx + w * 0.11, y + h * 0.82), (bx + w * 0.04, y + h * 0.82)],
                            C['saffron'], LINE, 0.6))
    if rank in ('R2', 'R3'):
        n = 2 if rank == 'R2' else 3
        for i in range(n):
            out += pip(x + w * (0.3 + 0.2 * i), y + h / 2, h * 0.26)
    if rank == 'R3':
        out.append(rect(x + 3, y + 3, w - 6, h - 6, 'none', C['teal'], 2.0, rx=h * 0.14))
    if rank == 'R4':
        out.append(rect(x + 2, y + 2, w - 4, h - 4, 'none', C['saffron'], 3.0, rx=h * 0.14))
        out += emblem(x + w * 0.32, y + h * 0.46, h * 0.36, detail=False)
        out += pip(x + w * 0.7, y + h / 2, h * 0.24)
    return out


def cap_band(rank, x, y, w, h):
    out = [rect(x, y - h * 1.4, w, h * 1.4, C['indigo_dk'], LINE, 1.2, rx=4), rect(x, y, w, h, C['saffron'], LINE, 1.2)]
    if rank == 'R3':
        out.append(path(f'M{x},{y + 2} L{x + w},{y + 2}', 'none', C['teal'], 2.4))
    if rank == 'R4':
        out.append(path(f'M{x},{y + 2} L{x + w},{y + 2} M{x},{y + h - 2} L{x + w},{y + h - 2}', 'none', C['warm'], 1.8))
    out += emblem(x + w / 2, y - h * 0.2, h * 0.9, ring=C['saffron'], ground=C['indigo_dk'], detail=False)
    out.append(path(f'M{x - 6},{y + h} Q{x + w / 2},{y + h + h * 0.9} {x + w + 6},{y + h}', C['leather'], LINE, 1.2))
    return out


# ------------------------------------------------------------------ the uniform on a body

def officer(name, view='front', kit='patrol', rank='R0', hair=None):
    """Draw one officer. kit: patrol | traffic | response | desk. The body is the approved citizen; only garments change."""
    b = BODY[name]
    skin = SKIN[name]
    hair = hair or ('short' if b['sex'] == 'm' else 'bun')
    long_sleeve = kit in ('desk', 'response')
    out = []
    if view == 'side':
        return officer_side(b, skin, kit, rank, hair, long_sleeve)

    # skin first: arms and hands (sleeves go over)
    for s in (-1, 1):
        out.append(poly(arm(b, s), skin, sw=1.3))
    hand_col = C['warm'] if kit == 'traffic' else skin
    out += hands(b, hand_col)
    # trousers and boots
    out.append(poly(legs(b, top=Y['belt'] - 2), C['indigo_dk'], sw=1.6))
    out.append(path(f'M0,{Y["crotch"]} L0,{Y["belt"] + 10}', 'none', C['indigo_seam'], 1.2))
    for s in (-1, 1):
        o, i = s * (b['ankle'] + 13), s * 2
        out.append(poly([(o, Y['ankle'] - 42), (o - s * 2, Y['ankle']), (i, Y['ankle']), (i, Y['ankle'] - 42)], C['leather'], sw=1.3))
    out += feet(b, C['leather'])
    # head and neck (collar covers the bottom of the neck)
    out += head(b, skin, view, hair)
    # shirt body
    sh, ch, wa = b['sh'], b['chest'], b['waist']
    shirt = mirror([(-b['neck'] - 3, Y['neck'] - 6), (-sh, Y['shoulder']), (-ch, Y['armpit'] + 4), (-wa - 1, Y['waist']),
                    (-wa - 2, Y['belt'] + 2)])
    out.append(poly(shirt, C['indigo']))
    # sleeves
    hem = Y['wrist'] - 6 if long_sleeve else Y['shoulder'] + 78
    for s in (-1, 1):
        o, i = arm_at(b, hem, s)
        sl = [(s * (sh - 2), Y['shoulder'] - 2), (s * (sh + 4), Y['shoulder'] + 6), (o + s * 3, hem), (i - s * 2, hem), (s * (sh - 15), Y['armpit'] + 2)]
        out.append(poly(sl, C['indigo']))
        out.append(path(f'M{o + s * 3:.1f},{hem - 7} L{i - s * 2:.1f},{hem - 7}', 'none', C['indigo_seam'], 1.2))
        # shoulder patch with the emblem, both arms
        px = s * (sh + 5)
        out += emblem(px, Y['shoulder'] + 32, 11, detail=False)
    # stand collar with the teal light strip (a Vara Basin touch)
    out.append(path(f'M{-b["neck"] - 4},{Y["neck"] - 6} L{-b["neck"] - 3},{Y["neck"] - 18} Q0,{Y["neck"] - 12} {b["neck"] + 3},{Y["neck"] - 18} '
                    f'L{b["neck"] + 4},{Y["neck"] - 6} Q0,{Y["neck"] + 2} {-b["neck"] - 4},{Y["neck"] - 6} Z', C['indigo']))
    out.append(path(f'M{-b["neck"] - 3},{Y["neck"] - 10} Q0,{Y["neck"] - 3} {b["neck"] + 3},{Y["neck"] - 10}', 'none',
                    C['teal_glow'] if view == 'front' else C['teal'], 2.2))
    # shoulder slides (rank lives here, by atlas tile)
    for s in (-1, 1):
        sl = [(s * (b['neck'] + 4), Y['neck'] - 4), (s * (sh - 3), Y['shoulder'] - 2), (s * (sh - 3), Y['shoulder'] + 7), (s * (b['neck'] + 6), Y['neck'] + 4)]
        out.append(poly(sl, C['indigo_dk'], LINE, 1.0))
        tip = [(s * (sh - 10), Y['shoulder'] - 3), (s * (sh - 3), Y['shoulder'] - 2), (s * (sh - 3), Y['shoulder'] + 7), (s * (sh - 10), Y['shoulder'] + 6)]
        if rank in ('R0', 'R4'):
            out.append(poly(tip, C['saffron'], LINE, 0.6))
        n = {'R1': 3, 'R2': 2, 'R3': 3, 'R4': 1}.get(rank, 0)
        for k in range(n):
            t = 0.32 + 0.16 * k
            x = s * (b['neck'] + 5 + (sh - b['neck'] - 14) * t); y = Y['neck'] + (Y['shoulder'] - Y['neck']) * t + 1
            out.append(circle(x, y, 2.2, C['saffron'], C['saffron'], 0.3))

    if view == 'front':
        # wrap placket (asymmetric: an original cut, not a copy of a real service shirt)
        out.append(path(f'M-4,{Y["neck"] - 2} L10,{Y["armpit"] - 10} L10,{Y["belt"]}', 'none', C['indigo_seam'], 1.6))
        for k in range(4):
            out.append(circle(13, Y['armpit'] + 8 + k * 26, 1.8, C['indigo_seam'], C['indigo_seam'], 0.3))
        # chest pockets and flaps
        for s in (-1, 1):
            x0 = -ch + 12 if s < 0 else 18
            out.append(rect(x0, Y['armpit'] + 6, 22, 30, C['indigo'], C['indigo_seam'], 1.2, rx=2))
            out.append(poly([(x0 - 1, Y['armpit'] + 4), (x0 + 23, Y['armpit'] + 4), (x0 + 23, Y['armpit'] + 13), (x0 + 11, Y['armpit'] + 17), (x0 - 1, Y['armpit'] + 13)],
                            C['indigo_seam'], LINE, 0.8))
        # name plate (warm white, teal edge) over the wearer's right pocket, data badge on the left
        out.append(rect(-ch + 11, Y['armpit'] - 8, 24, 8, C['warm'], C['teal'], 1.2, rx=1))
        out.append(rect(20, Y['armpit'] - 12, 14, 12, C['indigo_seam'], C['teal'], 1.2, rx=2))
        out.append(rect(23, Y['armpit'] - 9, 8, 6, C['teal_glow'], 'none', 0, rx=1))
        # body radio on the chest strap with its light, and the coil to the shoulder mic
        out.append(rect(-ch + 14, Y['bust'] + 30, 14, 22, C['leather'], LINE, 1.0, rx=2))
        out.append(circle(-ch + 21, Y['bust'] + 35, 2, C['teal_glow'], 'none', 0))
        out.append(path(f'M{-ch + 21},{Y["bust"] + 30} Q{-ch + 4},{Y["bust"]} {-sh + 10},{Y["shoulder"] + 6}', 'none', C['leather'], 1.6))
    else:
        # back yoke and the back panel lettering
        out.append(path(f'M{-sh + 4},{Y["shoulder"] + 26} Q0,{Y["shoulder"] + 34} {sh - 4},{Y["shoulder"] + 26}', 'none', C['indigo_seam'], 1.4))
        if kit != 'response':
            out.append(text(0, Y['armpit'] + 28, 'KESAR', 15, C['warm'], weight='bold'))
            out.append(text(0, Y['armpit'] + 47, 'POLICE', 15, C['warm'], weight='bold'))
            out.append(rect(-26, Y['armpit'] + 53, 52, 3, C['saffron'], 'none', 0))
        out.append(path(f'M0,{Y["armpit"] + 62} L0,{Y["belt"]}', 'none', C['indigo_seam'], 1.0))

    # duty belt (no visible gun until combat is approved)
    out.append(rect(-wa - 4, Y['belt'] - 8, 2 * wa + 8, 14, C['leather'], LINE, 1.2))
    out.append(rect(-7, Y['belt'] - 7, 14, 12, C['metal'], LINE, 1.0, rx=2))
    out.append(circle(0, Y['belt'] - 1, 2.4, C['saffron'], 'none', 0))
    for s in (-1, 1):
        out.append(rect(s * (wa + 2) - (10 if s > 0 else 0), Y['belt'] + 6, 10, 18, C['leather'], LINE, 1.0, rx=2))  # pouch
    bx = -(wa + 5)
    out.append(rect(bx - 3, Y['belt'] + 2, 6, 64, '#2A2A2E', LINE, 1.0, rx=3))  # baton in its holder (left hip)
    out.append(rect(wa - 18, Y['belt'] + 6, 12, 14, C['leather'], LINE, 1.0, rx=2))  # torch / cuffs (right)
    out.append(rect(wa - 4, Y['belt'] + 4, 9, 22, C['leather'], LINE, 1.0, rx=2))   # radio handset on the belt
    out.append(circle(wa + 0.5, Y['belt'] + 9, 1.6, C['teal_glow'], 'none', 0))

    if kit == 'response':
        vest = mirror([(-b['neck'] - 10, Y['neck'] - 2), (-sh + 14, Y['shoulder'] + 2), (-ch + 2, Y['armpit'] + 8), (-wa, Y['waist'] + 4)])
        out.append(poly(vest, C['vest'], LINE, 1.6))
        out.append(rect(-ch + 8, Y['waist'] - 20, 2 * ch - 16, 18, C['vest'], C['indigo_seam'], 1.0))
        out.append(rect(-ch + 6, Y['armpit'] + 18, 2 * ch - 12, 5, C['saffron'], 'none', 0))
        out.append(text(0, Y['armpit'] + 44 if view == 'front' else Y['armpit'] + 40, 'POLICE', 12, C['warm'], weight='bold'))
        if view == 'back':
            out.append(text(0, Y['armpit'] + 58, 'KESAR', 10, C['saffron_soft'], weight='bold'))
    if kit == 'traffic':
        # reflective sash: saffron with a silver retro-reflective core, across the chest and back
        s0, s1 = (-b['neck'] - 6, Y['neck']), (wa + 2, Y['waist'] + 2)
        sash = [(s0[0] - 8, s0[1] - 2), (s0[0] + 6, s0[1] - 6), (s1[0] + 4, s1[1] - 12), (s1[0] - 8, s1[1] + 4)]
        out.append(poly(sash, C['saffron'], LINE, 1.2))
        out.append(path(f'M{s0[0] - 1},{s0[1] - 4} L{s1[0] - 2},{s1[1] - 4}', 'none', C['reflect'], 4))

    # headwear
    hr = b['head']
    if kit in ('patrol', 'traffic'):
        crown = C['warm'] if kit == 'traffic' else C['indigo_dk']
        out.append(path(f'M{-hr - 6},12 Q{-hr - 8},-14 0,-16 Q{hr + 8},-14 {hr + 6},12 Z', crown))
        out.append(rect(-hr - 2, 10, 2 * hr + 4, 10, C['saffron'], LINE, 1.2))
        if rank == 'R4':
            out.append(path(f'M{-hr - 2},12 L{hr + 2},12 M{-hr - 2},18 L{hr + 2},18', 'none', C['warm'], 1.2))
        if rank == 'R3':
            out.append(path(f'M{-hr - 2},12 L{hr + 2},12', 'none', C['teal'], 1.6))
        if view == 'front':
            out += emblem(0, 4, 8, detail=False)
            out.append(path(f'M{-hr - 4},20 Q0,34 {hr + 4},20 Z', C['leather']))
    elif kit == 'response':
        out.append(path(f'M{-hr - 6},40 Q{-hr - 8},-12 0,-12 Q{hr + 8},-12 {hr + 6},40 L{hr + 2},44 L{-hr - 2},44 Z', C['indigo_dk']))
        out.append(path(f'M{-hr - 4},22 L{hr + 4},22', 'none', C['saffron'], 4))
        if view == 'front':
            out.append(path(f'M{-hr + 2},26 L{hr - 2},26 L{hr - 4},40 L{-hr + 4},40 Z', C['teal'], LINE, 1.0, 'fill-opacity="0.45"'))
    elif kit == 'desk':
        # no cap indoors; a teal records armband on the left sleeve
        o, i = arm_at(b, Y['elbow'] - 30, 1)
        out.append(poly([(o + 3, Y['elbow'] - 38), (i - 2, Y['elbow'] - 38), (i - 2, Y['elbow'] - 26), (o + 3, Y['elbow'] - 26)], C['teal'], LINE, 1.0))
    return out


def officer_side(b, skin, kit, rank, hair, long_sleeve):
    out = []
    out.append(poly(side_legs(b, top=Y['belt'] - 2), C['indigo_dk']))
    out.append(poly([(-14, Y['ankle'] - 42), (12, Y['ankle'] - 42), (12, Y['ankle']), (-12, Y['ankle'])], C['leather'], sw=1.3))
    out.append(side_foot(C['leather']))
    out += side_head(b, skin, hair)
    out.append(poly(side_torso(b, bottom=Y['belt'] + 2), C['indigo']))
    # collar and strip
    out.append(path(f'M-12,{Y["neck"] - 2} L-10,{Y["neck"] - 16} L12,{Y["neck"] - 16} L13,{Y["neck"] - 2} Z', C['indigo']))
    out.append(path(f'M-10,{Y["neck"] - 9} L12,{Y["neck"] - 9}', 'none', C['teal_glow'], 2.2))
    L = side_torso(b)
    fc = L[7][0]
    if kit != 'response':
        out.append(rect(fc - 16, Y['armpit'] + 6, 12, 30, C['indigo'], C['indigo_seam'], 1.0, rx=2))  # pocket
        out.append(rect(fc - 12, Y['bust'] + 28, 10, 22, C['leather'], LINE, 1.0, rx=2))              # radio
    # arm and sleeve
    a = side_arm(b)
    out.append(poly(a, skin, sw=1.3))
    hem = Y['wrist'] - 6 if long_sleeve else Y['shoulder'] + 78
    t = (hem - Y['shoulder']) / (Y['elbow'] - Y['shoulder']) if hem <= Y['elbow'] else 1 + (hem - Y['elbow']) / (Y['wrist'] - Y['elbow'])
    fx = 8 + 2 * min(t, 1) + 2 * max(0, t - 1)
    bx = -12 + 6 * min(t, 1) + 4 * max(0, t - 1)
    out.append(poly([(-14, Y['shoulder']), (10, Y['shoulder'] + 2), (fx + 2, hem), (bx - 2, hem), (-16, Y['armpit'])], C['indigo']))
    out += emblem(-2, Y['shoulder'] + 32, 10, detail=False)
    out.append(ellipse(6, Y['hand'] - 14, 9, 23, C['warm'] if kit == 'traffic' else skin, sw=1.2))
    # slide on top of the shoulder
    out.append(poly([(-12, Y['shoulder'] - 6), (12, Y['shoulder'] - 6), (12, Y['shoulder'] + 2), (-12, Y['shoulder'] + 2)], C['indigo_dk'], LINE, 1.0))
    if rank in ('R0', 'R4'):
        out.append(rect(-12, Y['shoulder'] - 6, 6, 8, C['saffron'], LINE, 0.6))
    # belt and kit
    out.append(rect(-31, Y['belt'] - 8, 62, 14, C['leather'], LINE, 1.2))
    out.append(rect(-35, Y['belt'] + 2, 6, 64, '#2A2A2E', LINE, 1.0, rx=3))
    out.append(rect(4, Y['belt'] + 6, 12, 18, C['leather'], LINE, 1.0, rx=2))
    if kit == 'response':
        out.append(poly([(-38, Y['shoulder'] + 4), (fc + 6, Y['shoulder'] + 10), (fc + 8, Y['waist'] + 4), (-24, Y['waist'] + 4)], C['vest'], LINE, 1.5))
        out.append(rect(-36, Y['armpit'] + 18, fc + 42, 5, C['saffron'], 'none', 0))
    if kit == 'traffic':
        out.append(poly([(-8, Y['neck'] - 4), (8, Y['neck'] - 4), (fc + 2, Y['waist'] - 10), (fc - 12, Y['waist'] + 2)], C['saffron'], LINE, 1.0))
    hr = b['head'] - 3
    if kit in ('patrol', 'traffic'):
        crown = C['warm'] if kit == 'traffic' else C['indigo_dk']
        out.append(path(f'M{-hr - 6},14 Q{-hr - 4},-14 4,-16 Q{hr + 8},-12 {hr + 6},14 Z', crown))
        out.append(rect(-hr - 4, 10, 2 * hr + 10, 10, C['saffron'], LINE, 1.2))
        out.append(path(f'M{hr + 4},18 Q{hr + 20},22 {hr + 24},28 L{hr},24 Z', C['leather']))
    elif kit == 'response':
        out.append(path(f'M{-hr - 8},44 Q{-hr - 10},-12 2,-12 Q{hr + 10},-10 {hr + 8},30 L{hr + 10},40 L{-hr - 4},48 Z', C['indigo_dk']))
        out.append(path(f'M{-hr - 6},22 L{hr + 8},22', 'none', C['saffron'], 4))
        out.append(path(f'M{hr - 2},26 L{hr + 12},28 L{hr + 10},42 L{hr - 4},40 Z', C['teal'], LINE, 1.0, 'fill-opacity="0.45"'))
    return out


# ------------------------------------------------------------------ sheets

def header(title, sub, w):
    return (text(24, 30, 'KESAR  /  POLICE  /  CONCEPT v1  -  NOT APPROVED', 13, C['saffron_soft'], 'start', 'bold') +
            text(24, 62, title, 26, '#F2EFE6', 'start', 'bold') + text(24, 86, sub, 13, '#A9B2C3', 'start'))


def callout(ox, oy, s, fx, fy, lx, ly, label, anchor='start'):
    x, y = ox + fx * s, oy + fy * s
    return (path(f'M{x:.1f},{y:.1f} L{lx:.1f},{ly:.1f}', 'none', '#7F8CA6', 1.0) + circle(x, y, 2.6, '#E8E4DA', 'none', 0) +
            text(lx + (6 if anchor == 'start' else -6), ly + 4, label, 12, '#E8E4DA', anchor))


def turnaround(name, kit, rank, hair, fname, title, notes):
    W, H = 1560, 1000
    b = BODY[name]
    s = 1.18 * b['height'] / 1.67
    oy = 150 + (1.0 - b['height'] / 1.70) * 600 * 1.18
    cols = [(620, 'front'), (960, 'side'), (1300, 'back')]
    body = header(title, notes, W)
    for cx, view in cols:
        body += group(officer(name, view, kit, rank, hair), cx, oy, s)
        body += text(cx, oy + 600 * s + 34, view.upper(), 14, '#A9B2C3', weight='bold')
    ox = 620
    calls = [
        (-8, -6, 'peaked cap: saffron band, emblem'),
        (-b['neck'] - 2, Y['neck'] - 10, 'stand collar, teal light strip'),
        (-b['sh'] + 14, Y['neck'] + 2, 'shoulder slide: rank by atlas tile'),
        (-b['sh'] - 5, Y['shoulder'] + 32, 'sleeve patch: Listening Arch'),
        (-b['chest'] + 22, Y['armpit'] - 4, 'name plate, warm white'),
        (-b['chest'] + 21, Y['bust'] + 40, 'body radio + shoulder mic'),
        (-b['waist'] - 5, Y['belt'] + 30, 'duty belt: baton, pouches; no gun'),
        (-b['hip'] + 10, Y['knee'], 'trousers: deep indigo, plain'),
        (-b['ankle'] - 8, Y['ankle'] - 20, 'ankle boots, black'),
    ]
    for i, (fx, fy, lab) in enumerate(calls):
        ly = 150 + i * 80
        body += callout(ox, oy, s, fx, fy, 420, ly, '')
        body += text(412, ly + 4, f'{i + 1}. {lab}', 13, '#E8E4DA', 'end')
    body += text(W - 20, 936, 'Body: ' + name + f' ({b["height"]:.2f} m), approved citizen v1', 12, '#A9B2C3', 'end')
    body += text(W - 20, 954, f'Kit: {kit}   Rank: {dict((r[0], r[1]) for r in RANKS)[rank]}', 12, '#A9B2C3', 'end')
    body += text(W - 20, 972, 'Uniform replaces the citizen top, trousers and shoes;', 12, '#A9B2C3', 'end')
    body += text(W - 20, 990, 'head, hands, hair and skeleton are unchanged.', 12, '#A9B2C3', 'end')
    open(os.path.join(HERE, fname), 'w').write(svg(W, H, body))


def variants():
    W, H = 1680, 1000
    body = header('Four variants on the four approved bodies',
                  'Kit and rank change garments, colours and atlas tiles only: same skeleton, same four bodies, same three materials.', W)
    rows = [('MaleA', 'patrol', 'R0', 'short', 'PATROL  -  Constable', 'cap, short sleeves, duty belt'),
            ('FemaleA', 'traffic', 'R1', 'bun', 'TRAFFIC  -  Head Constable', 'white cap cover, reflective sash, white gloves'),
            ('MaleB', 'response', 'R3', 'short', 'RESPONSE  -  Inspector', 'helmet, vest, long sleeves'),
            ('FemaleB', 'desk', 'R4', 'ponytail', 'STATION DUTY  -  Station Officer', 'no cap indoors, teal records armband')]
    for i, (name, kit, rank, hair, lab, sub) in enumerate(rows):
        b = BODY[name]
        cx = 230 + i * 410
        s = 1.12 * b['height'] / 1.70
        oy = 140 + (1.70 - b['height']) / 1.70 * 600 * 1.12
        body += group(officer(name, 'front', kit, rank, hair), cx, oy, s)
        body += text(cx, 850, lab, 15, '#F2EFE6', weight='bold')
        body += text(cx, 872, name + f'  {b["height"]:.2f} m', 12, '#A9B2C3')
        body += text(cx, 892, sub, 12, '#A9B2C3')
    body += text(24, 950, 'FemaleA keeps her approved body; the long hair is shown tied (a hair piece choice for him, see README "Open questions").',
                 12, '#A9B2C3', 'start')
    body += text(24, 970, 'Silhouette at 25 m: cap band, shoulder flashes and back panel are the three reads; the colour sheet lists the contrast checks.',
                 12, '#A9B2C3', 'start')
    open(os.path.join(HERE, 'police_variants.svg'), 'w').write(svg(W, H, body))


def ranks_sheet():
    W, H = 1500, 1000
    body = header('Insignia, rank slides and cap bands', 'Original Vara Basin design: no real force\'s badge, star, lion, wreath or lettering.', W)
    body += ''.join(emblem(220, 330, 150))
    body += text(220, 540, 'THE LISTENING ARCH', 16, '#F2EFE6', weight='bold')
    body += text(220, 562, 'stepped arch (Kesar chhatri) + ring + three', 12, '#A9B2C3')
    body += text(220, 580, 'sound arcs: hearing-first policing, as on', 12, '#A9B2C3')
    body += text(220, 598, 'the approved Crime-Data Station sign', 12, '#A9B2C3')
    # small sizes: does it survive at patch and cap scale?
    for k, r in enumerate((40, 22, 12, 7)):
        body += ''.join(emblem(90 + k * 90, 700, r, detail=r > 10))
    body += text(220, 770, 'patch / cap / slide / far: detail drops to ring + dot', 12, '#A9B2C3')
    # pip
    body += ''.join(pip(150, 840, 16)) + text(190, 846, 'rank pip: ring with a dot (no star)', 12, '#E8E4DA', 'start')
    for i, (rid, nm, desc) in enumerate(RANKS):
        y = 140 + i * 160
        body += text(500, y + 4, f'{rid}  {nm}', 16, '#F2EFE6', 'start', 'bold')
        body += text(500, y + 24, desc, 12, '#A9B2C3', 'start')
        body += ''.join(slide(rid, 500, y + 40, 230, 64))
        body += ''.join(cap_band(rid, 820, y + 64, 200, 22))
        body += text(1060, y + 70, f'atlas tile {i}  (shader rank = {i})', 12, '#A9B2C3', 'start')
    body += text(500, 960, 'Names are provisional (his call). Invented alternatives: Patrol Listener, Lead Listener, Case Inspector, Inspector of Records, Station Chief.',
                 12, '#A9B2C3', 'start')
    body += ''.join(rect(1200, 700, 90, 26, C['warm'], C['teal'], 2, rx=3)) + text(1245, 718, 'A. MEHRA', 12, C['indigo_dk'], weight='bold')
    body += text(1245, 746, 'name plate', 12, '#A9B2C3')
    body += ''.join([rect(1330, 694, 40, 36, C['indigo_seam'], C['teal'], 2, rx=4), rect(1338, 702, 24, 18, C['teal_glow'], 'none', 0, rx=2)])
    body += text(1350, 746, 'data badge', 12, '#A9B2C3')
    open(os.path.join(HERE, 'police_ranks_insignia.svg'), 'w').write(svg(W, H, body))


def colours():
    W, H = 1300, 760
    body = header('Colour sheet', 'sRGB hex. Indigo, saffron, teal and warm white come from the approved station (crime_station_textures.py).', W)
    rows = [
        ('indigo', 'Shirt', 'station INDIGO lifted one step so shirt and trousers separate'),
        ('indigo_dk', 'Trousers, cap crown, slides', 'station INDIGO_DK (26, 33, 62)'),
        ('indigo_seam', 'Seams, flaps, pocket shade', 'baked into the wear map, not a material'),
        ('saffron', 'Identification only', 'cap band, slide marks, emblem ring, back underline, vest band'),
        ('saffron_soft', 'Lettering on indigo', 'station SAFFRON_SOFT'),
        ('teal', 'Tech accents', 'collar strip (day), data badge rim, officer piping, armband'),
        ('teal_glow', 'Emissive teal', 'collar strip, badge, radio light at night: one emissive mask'),
        ('warm', 'Warm white', 'name plate, back lettering, traffic cap cover, gloves'),
        ('leather', 'Belt, boots, holders', ''),
        ('metal', 'Buckle, clips', 'no metallic map: a grey in the atlas'),
        ('vest', 'Response vest', 'charcoal indigo, darker than the shirt'),
        ('reflect', 'Traffic sash core', 'retro-reflective look: needs the night render test'),
    ]
    for i, (k, use, note) in enumerate(rows):
        col, row = i % 2, i // 2
        x, y = 30 + col * 630, 120 + row * 100
        body += rect(x, y, 120, 80, C[k], '#3A4458', 1.2, rx=4)
        body += text(x + 136, y + 24, f'{k}   {C[k]}', 15, '#F2EFE6', 'start', 'bold')
        body += text(x + 136, y + 46, use, 13, '#E8E4DA', 'start')
        body += text(x + 136, y + 66, note, 12, '#A9B2C3', 'start')
    body += text(30, 740, 'Saffron rule: never a whole garment; at most about 6 % of the visible uniform area, so it stays an identifier.',
                 12, '#A9B2C3', 'start')
    open(os.path.join(HERE, 'police_colours.svg'), 'w').write(svg(W, H, body))


if __name__ == '__main__':
    turnaround('MaleA', 'patrol', 'R0', 'short', 'police_male_turnaround.svg', 'Patrol officer, male (MaleA body)',
               'Summer patrol kit, Constable. Same garments refit to MaleB (athletic) with its own wear-map UVs.')
    turnaround('FemaleB', 'patrol', 'R2', 'bun', 'police_female_turnaround.svg', 'Patrol officer, female (FemaleB body)',
               'Summer patrol kit, Sub-Inspector. Same garments refit to FemaleA with its own wear-map UVs.')
    variants()
    ranks_sheet()
    colours()
    print('written')
