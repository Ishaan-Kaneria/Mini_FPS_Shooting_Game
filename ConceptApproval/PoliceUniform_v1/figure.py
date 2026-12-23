"""Concept-only figure kit: flat front / back / side croquis for the four approved Kesar citizen bodies.

Hand-written SVG helpers (no Unity, no Blender). Proportions follow CharacterApproval/KesarCitizens_v1 (MaleA 1.67 m,
MaleB 1.70 m, FemaleA 1.65 m, FemaleB 1.67 m): 600 drawing units = sole to scalp, x = 0 is the body's centre line.
Everything a garment needs is a landmark in BODY; garments are drawn on top of the skin, never as new bodies.
"""

SKIN = {'MaleA': '#B07A55', 'MaleB': '#8E5B3C', 'FemaleA': '#C08A66', 'FemaleB': '#9A6646'}
HAIR = '#17130F'
LINE = '#141A26'

# Landmarks per body (half widths at each height). Athletic bodies are broader at the shoulder, narrower at the waist.
BODY = {
    'MaleA':   dict(sex='m', height=1.67, sh=60, chest=48, waist=42, hip=46, thigh=25, knee=16, ankle=11, neck=11, head=29),
    'MaleB':   dict(sex='m', height=1.70, sh=65, chest=52, waist=40, hip=45, thigh=26, knee=16, ankle=11, neck=12, head=29),
    'FemaleA': dict(sex='f', height=1.65, sh=51, chest=45, waist=35, hip=52, thigh=26, knee=15, ankle=10, neck=10, head=27),
    'FemaleB': dict(sex='f', height=1.67, sh=54, chest=46, waist=34, hip=50, thigh=26, knee=15, ankle=10, neck=10, head=27),
}

Y = dict(top=0, chin=80, neck=98, shoulder=106, armpit=148, bust=170, waist=255, belt=272, hip=305, crotch=322,
         knee=438, calf=480, ankle=556, sole=600, elbow=226, wrist=318, hand=356)


def pts(p):
    return ' '.join(f'{x:.1f},{y:.1f}' for x, y in p)


def poly(p, fill, stroke=LINE, sw=1.6, extra=''):
    return f'<polygon points="{pts(p)}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" stroke-linejoin="round" {extra}/>'


def path(d, fill='none', stroke=LINE, sw=1.6, extra=''):
    return f'<path d="{d}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" stroke-linejoin="round" stroke-linecap="round" {extra}/>'


def rect(x, y, w, h, fill, stroke=LINE, sw=1.2, rx=0, extra=''):
    return f'<rect x="{x:.1f}" y="{y:.1f}" width="{w:.1f}" height="{h:.1f}" rx="{rx}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}" {extra}/>'


def circle(x, y, r, fill, stroke=LINE, sw=1.2):
    return f'<circle cx="{x:.1f}" cy="{y:.1f}" r="{r:.1f}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}"/>'


def ellipse(x, y, rx, ry, fill, stroke=LINE, sw=1.4):
    return f'<ellipse cx="{x:.1f}" cy="{y:.1f}" rx="{rx:.1f}" ry="{ry:.1f}" fill="{fill}" stroke="{stroke}" stroke-width="{sw}"/>'


def text(x, y, s, size=12, fill='#E8E4DA', anchor='middle', weight='normal', extra=''):
    s = s.replace('&', '&amp;').replace('<', '&lt;')
    return (f'<text x="{x:.1f}" y="{y:.1f}" font-family="DejaVu Sans, Arial, sans-serif" font-size="{size}" fill="{fill}" '
            f'text-anchor="{anchor}" font-weight="{weight}" {extra}>{s}</text>')


def mirror(p):
    """A left-half outline (x < 0, top to bottom) closed with its mirror image."""
    return p + [(-x, y) for x, y in reversed(p)]


def side_pair(p):
    """A left-side shape and its mirror on the right (two polygons)."""
    return p, [(-x, y) for x, y in p]


# ---------------------------------------------------------------- front and back skin

def arm(b, side=-1, sleeve_to=None):
    """Arm outline for one side (A-pose, as in the approval renders). Returns the polygon."""
    s = side
    w = b['sh']
    return [(s * w, Y['shoulder']), (s * (w + 13), Y['elbow']), (s * (w + 20), Y['wrist']),
            (s * (w + 3), Y['wrist']), (s * (w - 2), Y['elbow']), (s * (w - 14), Y['armpit'])]


def arm_at(b, y, side=-1):
    """Outer and inner x of the arm at height y (for sleeve hems)."""
    w = b['sh']
    def lerp(a, c, t):
        return a + (c - a) * t
    if y <= Y['elbow']:
        t = (y - Y['shoulder']) / (Y['elbow'] - Y['shoulder'])
        o = lerp(w, w + 13, t); i = lerp(w - 14, w - 2, max(0, (y - Y['armpit']) / (Y['elbow'] - Y['armpit'])))
    else:
        t = (y - Y['elbow']) / (Y['wrist'] - Y['elbow'])
        o = lerp(w + 13, w + 20, t); i = lerp(w - 2, w + 3, t)
    return side * o, side * i


def legs(b, top=Y['hip']):
    """Both legs as one outline from the hip line down to the ankle."""
    h, th, k, a = b['hip'], b['thigh'], b['knee'], b['ankle']
    left = [(-h, top), (-h + 6, Y['knee']), (-a - 12, Y['ankle']), (-4, Y['ankle']), (-5, Y['knee']), (0, Y['crotch'])]
    return left + [(-x, y) for x, y in reversed(left)][1:]


def leg_x(b, y, side=-1):
    """Outer and inner x of one leg at height y."""
    h, a = b['hip'], b['ankle']
    if y <= Y['knee']:
        t = (y - Y['hip']) / (Y['knee'] - Y['hip'])
        o = h + (h - 6 - h) * t; i = max(0, 5 * (y - Y['crotch']) / (Y['knee'] - Y['crotch']))
    else:
        t = (y - Y['knee']) / (Y['ankle'] - Y['knee'])
        o = (h - 6) + ((a + 12) - (h - 6)) * t; i = 5 + (4 - 5) * t
    return side * o, side * i


def hands(b, skin):
    out = []
    for s in (-1, 1):
        x = s * (b['sh'] + 12)
        out.append(ellipse(x, Y['hand'] - 14, 10, 24, skin, sw=1.2))
    return out


def feet(b, fill, top=Y['ankle'] - 6):
    out = []
    for s in (-1, 1):
        x0 = s * (b['ankle'] + 6)
        out.append(path(f'M{x0 - 13:.1f},{top} L{x0 + 13:.1f},{top} L{x0 + 16:.1f},{Y["sole"] - 8} '
                        f'Q{x0 + 16:.1f},{Y["sole"]} {x0 + 8:.1f},{Y["sole"]} L{x0 - 8:.1f},{Y["sole"]} '
                        f'Q{x0 - 16:.1f},{Y["sole"]} {x0 - 16:.1f},{Y["sole"] - 8} Z', fill, sw=1.4))
    return out


def head(b, skin, view='front', hair='short'):
    """Head, neck and hair. hair: short, bun, ponytail, long, grey_short, grey_bun."""
    r = b['head']
    hc = '#9A968E' if hair.startswith('grey') else HAIR
    out = []
    if view != 'back' and hair == 'long':
        out.append(path(f'M{-r - 4},40 Q{-r - 10},150 {-r - 2},205 L{r + 2},205 Q{r + 10},150 {r + 4},40 Z', hc, sw=1.2))
    if view == 'back' and hair == 'long':
        out.append(path(f'M{-r - 4},40 Q{-r - 8},150 {-r + 2},215 L{r - 2},215 Q{r + 8},150 {r + 4},40 Z', hc, sw=1.2))
    out.append(rect(-b['neck'], 70, 2 * b['neck'], 34, skin, sw=1.2))
    out.append(ellipse(0, 42, r, 38, skin))
    if view == 'front':
        out.append(path(f'M-11,40 q4,-3 8,0 M3,40 q4,-3 8,0', 'none', HAIR, 1.6))
        out.append(path('M0,46 l-3,12 l5,0', 'none', '#5a3a28', 1.1))
        out.append(path('M-7,66 q7,4 14,0', 'none', '#5a2f28', 1.4))
        out.append(path(f'M{-r},40 Q{-r + 2},2 0,2 Q{r - 2},2 {r},40 Q{r - 6},16 0,14 Q{-r + 6},16 {-r},40 Z', hc, sw=1.0))
    else:
        out.append(path(f'M{-r},48 Q{-r - 2},2 0,2 Q{r + 2},2 {r},48 Q0,64 {-r},48 Z', hc, sw=1.0))
    if hair in ('bun', 'grey_bun'):
        out.append(ellipse(0, 70 if view == 'back' else 8, 14, 11, hc, sw=1.0) if view == 'back' else '')
    if hair == 'ponytail' and view == 'back':
        out.append(path('M-8,40 Q-12,110 0,150 Q12,110 8,40 Z', hc, sw=1.0))
    return out


# ---------------------------------------------------------------- side view (profile facing right)

def side_landmarks(b):
    m = b['sex'] == 'm'
    return dict(front_chest=36 if m else 40, back=-34, front_waist=28 if m else 26, back_waist=-27,
                seat=-36 if m else -40, front_hip=28, thigh_f=24, thigh_b=-26)


def side_head(b, skin, hair='short'):
    r = b['head'] - 3
    hc = '#9A968E' if hair.startswith('grey') else HAIR
    out = [rect(-9, 70, 18, 34, skin, sw=1.2), ellipse(2, 42, r, 38, skin),
           path(f'M{r + 1},38 l6,10 l-6,3', skin, sw=1.2),
           path(f'M{-r},46 Q{-r - 2},0 6,2 Q{r},6 {r - 2},26 Q6,18 -6,30 Q{-r + 6},40 {-r},46 Z', hc, sw=1.0)]
    if hair == 'long':
        out.insert(0, path(f'M{-r - 2},30 Q{-r - 10},140 {-r + 6},200 L-4,200 Q-2,120 0,40 Z', hc, sw=1.0))
    if hair in ('bun', 'grey_bun'):
        out.append(ellipse(-r - 4, 62, 10, 10, hc, sw=1.0))
    if hair == 'ponytail':
        out.append(path(f'M{-r + 2},36 Q{-r - 16},90 {-r - 6},140 Q{-r - 2},90 {-r + 8},44 Z', hc, sw=1.0))
    return out


def side_torso(b, top=Y['shoulder'], bottom=Y['hip']):
    L = side_landmarks(b)
    return [(-10, Y['neck']), (-30, top + 6), (L['back'], Y['armpit']), (L['back_waist'], Y['waist']), (L['seat'], bottom),
            (L['front_hip'], bottom), (L['front_waist'], Y['waist']), (L['front_chest'], Y['bust']), (22, top + 4), (10, Y['neck'])]


def side_legs(b, top=Y['hip']):
    L = side_landmarks(b)
    return [(L['seat'], top), (L['thigh_b'] + 6, Y['knee']), (-18, Y['calf']), (-11, Y['ankle']), (11, Y['ankle']),
            (14, Y['calf'] - 30), (19, Y['knee']), (L['front_hip'], top)]


def side_arm(b):
    return [(-12, Y['shoulder'] + 2), (8, Y['shoulder'] + 4), (10, Y['elbow']), (12, Y['wrist']), (-2, Y['wrist']), (-6, Y['elbow']),
            (-14, Y['armpit'])]


def side_foot(fill):
    return path(f'M-12,{Y["ankle"] - 6} L10,{Y["ankle"] - 6} L14,{Y["sole"] - 18} Q34,{Y["sole"] - 14} 36,{Y["sole"] - 4} '
                f'L36,{Y["sole"]} L-14,{Y["sole"]} Z', fill, sw=1.4)


def group(items, x, y, s=1.0):
    return f'<g transform="translate({x:.1f},{y:.1f}) scale({s:.3f})">' + ''.join(i for i in items if i) + '</g>'


def svg(w, h, body, bg='#121A26'):
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {w} {h}" width="{w}" height="{h}">'
            f'<rect width="{w}" height="{h}" fill="{bg}"/>' + body + '</svg>\n')


def scale_for(b):
    """Drawn height relative to 1.67 m so the four bodies stand at their real heights."""
    return b['height'] / 1.67
