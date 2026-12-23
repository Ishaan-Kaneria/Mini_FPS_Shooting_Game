"""Concept only, NOT approved, not integrated. Writes the civilian clothing SVG sheets next to this file.

Run: python3 draw_clothing.py   (pure Python, no dependencies; touches nothing outside this folder)
Bodies are the four approved citizens (CharacterApproval/KesarCitizens_v1); garments are drawn over them, never new bodies.
"""
import os
from figure import (BODY, SKIN, Y, LINE, poly, path, rect, circle, ellipse, text, mirror, arm, arm_at, legs, hands, feet,
                    head, group, svg)

HERE = os.path.dirname(os.path.abspath(__file__))

# NPC-002 palettes as they stand in Assets/Resources/WorldSettings.json (people.shirts / people.trousers), read-only here
SHIRTS = ['#F2EFE6', '#E9DFC8', '#8FB3D9', '#2F3F66', '#7A2E36', '#6B7343', '#C99A2E', '#8C8C88', '#2B2B2E', '#B5654A',
          '#4E7F78', '#D8B4B8', '#5D4A7A', '#C4C9A0']
SHIRT_NAMES = ['off-white', 'cream', 'sky', 'navy', 'maroon', 'olive', 'mustard', 'stone grey', 'charcoal', 'terracotta',
               'teal green', 'rose', 'plum', 'sage']
TROUSERS = ['#2A3550', '#1F1F22', '#5A5C60', '#9C8A67', '#3D5A80', '#4B3A2C', '#6E6A5E', '#33402E']
TROUSER_NAMES = ['navy', 'black', 'slate', 'khaki', 'denim', 'brown', 'taupe', 'dark olive']
# Proposed additions for traditional cloth (NOT in the rule data; his choice)
EXTRA = [('#A23B2C', 'sindoor red', 'saree, dupatta'), ('#1F6E5A', 'peacock green', 'saree, kurta'),
         ('#E3B23C', 'turmeric', 'dupatta, festival kurta'), ('#6A2C5A', 'jamun', 'saree, salwar'),
         ('#D9CBB0', 'unbleached cotton', 'dhoti, pajama, gamchha'), ('#B8913A', 'zari gold (trim only)', 'saree and kurta borders'),
         ('#3E6FA6', 'indigo-dye blue', 'lungi checks, block print'), ('#C8D2CF', 'cool-weave grey', 'future shell jackets'),
         ('#2E8084', 'Kesar teal (accent only)', 'jacket piping, cooling vents')]
POLICE_INDIGO = '#2E3B66'

C = dict(skin_line=LINE, chappal='#5A3B26', sole='#E8E4DA', sneaker='#E9E6DE', sneaker_acc='#4E7F78', boot='#3A2E26',
         stick='#7A5A3A', pack='#4B3A2C', teal='#2E8084', teal_glow='#5FE0D6')


def defs():
    """Shared SVG patterns: lungi checks, block print, saree border."""
    return ('<defs>'
            '<pattern id="checks" width="16" height="16" patternUnits="userSpaceOnUse">'
            '<rect width="16" height="16" fill="#3E6FA6"/><rect width="16" height="5" fill="#F2EFE6" opacity="0.55"/>'
            '<rect width="5" height="16" fill="#F2EFE6" opacity="0.55"/><rect x="10" width="2" height="16" fill="#7A2E36" opacity="0.7"/></pattern>'
            '<pattern id="print" width="18" height="18" patternUnits="userSpaceOnUse">'
            '<rect width="18" height="18" fill="#E9DFC8"/><circle cx="9" cy="9" r="3.2" fill="#B5654A"/>'
            '<circle cx="0" cy="0" r="2" fill="#4E7F78"/><circle cx="18" cy="18" r="2" fill="#4E7F78"/></pattern>'
            '<pattern id="vents" width="10" height="8" patternUnits="userSpaceOnUse">'
            '<rect width="10" height="8" fill="#C8D2CF"/><rect y="5" width="10" height="1.6" fill="#7F8A88"/></pattern>'
            '</defs>')


# ------------------------------------------------------------------ garment helpers (front view; back where marked)

def body_skin(b, skin, legs_too=True):
    out = [poly(arm(b, s), skin, sw=1.3) for s in (-1, 1)]
    out += hands(b, skin)
    if legs_too:
        out.append(poly(legs(b, top=Y['hip']), skin, sw=1.3))
    torso = mirror([(-b['neck'] - 2, Y['neck'] - 4), (-b['sh'], Y['shoulder']), (-b['chest'], Y['armpit'] + 4), (-b['waist'], Y['waist']),
                    (-b['hip'], Y['hip'])])
    out.append(poly(torso, skin, sw=1.3))
    return out


def sleeves(b, col, kind, trim=None):
    out = []
    if kind == 'none':
        return out
    hem = {'short': Y['shoulder'] + 62, 'elbow': Y['elbow'] + 8, 'three': Y['elbow'] + 50, 'long': Y['wrist'] - 4}[kind]
    for s in (-1, 1):
        o, i = arm_at(b, hem, s)
        sh = b['sh']
        out.append(poly([(s * (sh - 2), Y['shoulder'] - 2), (s * (sh + 4), Y['shoulder'] + 6), (o + s * 3, hem), (i - s * 2, hem),
                         (s * (sh - 15), Y['armpit'] + 2)], col))
        if trim:
            out.append(path(f'M{o + s * 3:.1f},{hem - 3} L{i - s * 2:.1f},{hem - 3}', 'none', trim, 3))
    return out


def tunic(b, col, hem, sleeve='short', flare=8, slit=False, neck='band', trim=None, placket=True, fill=None):
    """Kurta, kameez, shirt or tee: one outline from the neck to the hem, flared below the hip."""
    sh, ch, wa, hp = b['sh'], b['chest'], b['waist'], b['hip']
    p = [(-b['neck'] - 3, Y['neck'] - 6), (-sh, Y['shoulder']), (-ch - 1, Y['armpit'] + 4), (-wa - 3, Y['waist'])]
    if hem > Y['hip']:
        p += [(-hp - 3, Y['hip']), (-hp - flare, hem)]
    else:
        p += [(-wa - 4 - (hp - wa) * max(0, (hem - Y['waist']) / (Y['hip'] - Y['waist'])), hem)]
    out = sleeves(b, col, sleeve, trim)
    out.append(poly(mirror(p), fill or col))
    if slit and hem > Y['hip'] + 40:
        for s in (-1, 1):
            out.append(path(f'M{s * (hp + flare - 2)},{hem} L{s * (hp + 3)},{Y["hip"] + 6}', 'none', LINE, 1.2))
    if trim:
        out.append(path(f'M{-hp - flare + 2},{hem - 3} L{hp + flare - 2},{hem - 3}' if hem > Y['hip'] else f'M{-wa - 3},{hem - 3} L{wa + 3},{hem - 3}', 'none', trim, 3))
    if neck == 'band':
        out.append(path(f'M{-b["neck"] - 3},{Y["neck"] - 6} L{-b["neck"] - 2},{Y["neck"] - 16} Q0,{Y["neck"] - 10} {b["neck"] + 2},{Y["neck"] - 16} '
                        f'L{b["neck"] + 3},{Y["neck"] - 6} Z', col))
    if neck == 'v':
        out.append(path(f'M{-b["neck"] - 3},{Y["neck"] - 6} L0,{Y["neck"] + 22} L{b["neck"] + 3},{Y["neck"] - 6} Z', '#00000000', LINE, 1.2))
    if neck == 'round':
        out.append(path(f'M{-b["neck"] - 4},{Y["neck"] - 6} Q0,{Y["neck"] + 8} {b["neck"] + 4},{Y["neck"] - 6}', 'none', LINE, 1.4))
    if placket:
        out.append(path(f'M0,{Y["neck"] - 4} L0,{Y["armpit"] + 10}', 'none', trim or LINE, 1.6))
        for k in range(3):
            out.append(circle(3, Y['neck'] + 8 + k * 18, 1.6, trim or LINE, 'none', 0))
    return out


def pants(b, col, style='straight', top=None, hem=None):
    top = top or Y['waist'] + 6
    hem = hem or Y['ankle']
    hp, a = b['hip'], b['ankle']
    extra = {'straight': 0, 'loose': 7, 'salwar': 16, 'leggings': -3, 'cargo': 3, 'pajama': 6}[style]
    ankle = {'straight': a + 12, 'loose': a + 16, 'salwar': a + 5, 'leggings': a + 6, 'cargo': a + 13, 'pajama': a + 13}[style]
    def at(y):
        t = (y - Y['knee']) / (Y['ankle'] - Y['knee'])
        return (hp - 6 + extra * 0.8) + (ankle - (hp - 6 + extra * 0.8)) * max(0, t)
    left = [(-b['waist'] - 3, top), (-hp - 2 - extra, Y['hip']), (-hp + 6 - extra * 0.8, Y['knee']), (-at(hem), hem), (-3, hem),
            (-4, Y['knee']), (0, Y['crotch'] + (10 if style == 'salwar' else 0))]
    out = [poly(left + [(-x, y) for x, y in reversed(left)][1:], col)]
    if style == 'salwar':
        for s in (-1, 1):
            out.append(rect(min(s * at(hem), s * 3) - 0, hem - 12, abs(at(hem) - 3), 12, col, LINE, 1.2))
            for k in range(4):
                x = s * (10 + k * 9)
                out.append(path(f'M{x},{Y["hip"] + 10} Q{x + s * 6},{Y["knee"]} {s * (6 + k * 3)},{hem - 12}', 'none', '#00000055', 1.0))
    if style == 'cargo':
        for s in (-1, 1):
            out.append(rect(s * (hp - 2) - (16 if s > 0 else 0), Y['crotch'] + 40, 16, 26, col, LINE, 1.2, rx=2))
    return out


def skirt(b, fill, top, hem, hem_half, trim=None, pleats=False, stroke=LINE):
    hp, wa = b['hip'], b['waist']
    p = mirror([(-wa - 3, top), (-hp - 4, Y['hip']), (-hem_half, hem)])
    out = [poly(p, fill, stroke)]
    if pleats:
        for k in range(-2, 3):
            out.append(path(f'M{k * 4},{Y["hip"] + 8} L{k * 7},{hem}', 'none', '#00000044', 1.2))
    if trim:
        out.append(path(f'M{-hem_half + 1},{hem - 5} L{hem_half - 1},{hem - 5}', 'none', trim, 7))
    return out


def chappals(b, skin):
    out = []
    for s in (-1, 1):
        x0 = s * (b['ankle'] + 6)
        out.append(ellipse(x0, Y['sole'] - 16, 12, 18, skin, sw=1.2))
        out.append(rect(x0 - 15, Y['sole'] - 5, 30, 5, C['chappal'], LINE, 1.0, rx=2))
        out.append(path(f'M{x0 - 11},{Y["sole"] - 18} Q{x0},{Y["sole"] - 8} {x0 + 11},{Y["sole"] - 18}', 'none', C['chappal'], 4))
    return out


def sneakers(b, col=None, acc=None):
    out = feet(b, col or C['sneaker'])
    for s in (-1, 1):
        x0 = s * (b['ankle'] + 6)
        out.append(path(f'M{x0 - 15},{Y["sole"] - 6} L{x0 + 15},{Y["sole"] - 6}', 'none', acc or C['sneaker_acc'], 3))
    return out


def boots(b, col=None):
    out = []
    for s in (-1, 1):
        o, i = s * (b['ankle'] + 13), s * 2
        out.append(poly([(o, Y['ankle'] - 30), (o - s * 2, Y['ankle']), (i, Y['ankle']), (i, Y['ankle'] - 30)], col or C['boot'], sw=1.3))
    return out + feet(b, col or C['boot'])


def drape_band(pts_, col, w, trim=None):
    d = 'M' + ' L'.join(f'{x:.1f},{y:.1f}' for x, y in pts_)
    out = [path(d, 'none', LINE, w + 3), path(d, 'none', col, w)]
    if trim:
        out.append(path(d, 'none', trim, 2.2, 'stroke-dasharray="1 0"'))
    return out


def dupatta(b, col, trim=None):
    sh = b['sh']
    return drape_band([(-sh + 10, Y['shoulder'] - 2), (-8, Y['bust'] + 20), (8, Y['bust'] + 20), (sh - 10, Y['shoulder'] - 2)], col, 14, trim)


def pallu(b, col, trim):
    """Nivi drape: from the wearer's right waist across the chest to the left shoulder (viewer's right)."""
    return drape_band([(-b['waist'] + 2, Y['waist'] + 18), (b['sh'] - 14, Y['shoulder'] - 2)], col, 34, trim)


def shawl(b, col, edge):
    sh = b['sh']
    p = mirror([(-b['neck'] - 4, Y['neck'] - 8), (-sh - 2, Y['shoulder'] + 2), (-sh - 14, Y['elbow'] - 20), (-b['chest'] + 6, Y['armpit'] + 50),
                (-10, Y['armpit'] + 20)])
    return [poly(p, col), path(f'M{-sh - 13},{Y["elbow"] - 24} L{-b["chest"] + 6},{Y["armpit"] + 46} L-10,{Y["armpit"] + 16} '
                               f'L10,{Y["armpit"] + 16} L{b["chest"] - 6},{Y["armpit"] + 46} L{sh + 13},{Y["elbow"] - 24}', 'none', edge, 3)]


def waistcoat(b, col, hem=None, trim=None):
    hem = hem or Y['hip'] + 12
    sh, ch, wa, hp = b['sh'], b['chest'], b['waist'], b['hip']
    out = []
    for s in (-1, 1):
        p = [(s * (b['neck'] + 2), Y['neck'] - 6), (s * (sh - 14), Y['shoulder'] + 2), (s * (ch - 4), Y['armpit'] + 10), (s * (wa + 1), Y['waist']),
             (s * (hp + 1), hem), (s * 3, hem), (s * 3, Y['armpit'] - 6)]
        out.append(poly(p, col))
        if trim:
            out.append(path(f'M{s * (b["neck"] + 2)},{Y["neck"] - 6} L{s * 3},{Y["armpit"] - 6} L{s * 3},{hem}', 'none', trim, 2))
    for k in range(5):
        out.append(circle(-6, Y['armpit'] + k * 22, 1.8, trim or LINE, 'none', 0))
    return out


def jacket(b, col, hem, trim=None, vents=False, collar=True):
    sh, ch, wa, hp = b['sh'], b['chest'], b['waist'], b['hip']
    out = sleeves(b, col, 'long', trim)
    for s in (-1, 1):
        p = [(s * (b['neck'] + 2), Y['neck'] - 10), (s * sh, Y['shoulder']), (s * (ch + 1), Y['armpit'] + 4), (s * (wa + 3), Y['waist']),
             (s * (hp + 3), max(hem, Y['waist'] + 10)), (s * 10, max(hem, Y['waist'] + 10)), (s * 9, Y['neck'] + 10)]
        out.append(poly(p, col))
        if vents:
            out.append(rect(s * (ch - 8) - (14 if s > 0 else 0), Y['armpit'] + 18, 14, 40, 'url(#vents)', LINE, 1.0, rx=3))
        if trim:
            out.append(path(f'M{s * 9},{Y["neck"] + 10} L{s * 10},{max(hem, Y["waist"] + 10)}', 'none', trim, 2.2))
    if collar:
        out.append(path(f'M{-b["neck"] - 4},{Y["neck"] - 4} L{-b["neck"] - 3},{Y["neck"] - 20} Q0,{Y["neck"] - 14} {b["neck"] + 3},{Y["neck"] - 20} '
                        f'L{b["neck"] + 4},{Y["neck"] - 4}', col))
    return out


def apron(b, col, top, hem, pocket=None):
    wa, hp = b['wa'] if 'wa' in b else b['waist'], b['hip']
    out = [poly(mirror([(-16, top), (-wa - 4, Y['waist'] + 8), (-hp - 2, hem)]), col)]
    out.append(path(f'M-16,{top} L{-b["neck"] - 2},{Y["neck"] - 4} M16,{top} L{b["neck"] + 2},{Y["neck"] - 4}', 'none', col, 4))
    out.append(rect(-26, Y['hip'] - 4, 52, 26, col, LINE, 1.2, rx=2))
    out.append(path(f'M0,{Y["hip"] - 4} L0,{Y["hip"] + 22}', 'none', LINE, 1.2))
    if pocket:
        out.append(rect(10, top + 14, 14, 10, '#141A26', pocket, 1.4, rx=2))
    return out


def stick(b, side=1):
    x = side * (b['sh'] + 14)
    return [path(f'M{x},{Y["hand"] - 26} L{x + side * 14},{Y["sole"]}', 'none', C['stick'], 5), path(f'M{x - side * 8},{Y["hand"] - 26} Q{x},{Y["hand"] - 40} {x + side * 4},{Y["hand"] - 26}', 'none', C['stick'], 5)]


def straps(b, col):
    return [path(f'M{-b["neck"] - 8},{Y["neck"]} L{-b["chest"] + 6},{Y["waist"] - 10} M{b["neck"] + 8},{Y["neck"]} L{b["chest"] - 6},{Y["waist"] - 10}', 'none', col, 6)]


# ------------------------------------------------------------------ outfits

def outfit(key, view='front'):
    """Returns (body name, label, sub-label, items)."""
    if key == 'kurta_pajama':
        n = 'MaleA'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, False) + pants(b, '#E9DFC8', 'pajama') + chappals(b, sk) + head(b, sk, view, 'short')
        it += tunic(b, '#F2EFE6', Y['knee'] - 10, 'long', flare=14, slit=True, trim='#B8913A')
        return n, 'Kurta + pajama', 'off-white kurta, zari placket; cream pajama; chappals', it
    if key == 'dhoti_elder':
        n = 'MaleA'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, True) + chappals(b, sk) + head(b, sk, view, 'grey_short')
        it += pants(b, '#D9CBB0', 'loose', hem=Y['calf'] + 30)
        it.append(poly([(-10, Y['waist'] + 10), (10, Y['waist'] + 10), (14, Y['calf'] + 20), (-14, Y['calf'] + 20)], '#D9CBB0'))
        for k in (-6, 0, 6):
            it.append(path(f'M{k},{Y["waist"] + 14} L{k * 1.6},{Y["calf"] + 16}', 'none', '#00000033', 1.2))
        it.append(path(f'M{-b["hip"] - 6},{Y["calf"] + 24} L{b["hip"] + 6},{Y["calf"] + 24}', 'none', '#B8913A', 3))
        it += tunic(b, '#F2EFE6', Y['hip'] + 30, 'three', flare=8, neck='round', placket=True)
        it += shawl(b, '#8C8C88', '#7A2E36') + stick(b, 1)
        return n, 'Elder: dhoti + kurta + shawl', 'unbleached dhoti with gold edge; stone shawl; stick at the Grip marker', it
    if key == 'lungi_worker':
        n = 'MaleB'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, True) + chappals(b, sk) + head(b, sk, view, 'short')
        it += skirt(b, 'url(#checks)', Y['waist'] + 4, Y['ankle'] - 6, b['hip'] + 10)
        it.append(path(f'M{-b["waist"] - 3},{Y["waist"] + 10} L{b["waist"] + 3},{Y["waist"] + 10}', 'none', '#2A3550', 6))
        it += tunic(b, '#B5654A', Y['hip'] - 4, 'short', neck='v', placket=True)
        it += drape_band([(-b['neck'] - 6, Y['neck'] - 4), (-b['sh'] + 12, Y['shoulder'] - 2), (-b['chest'] + 8, Y['armpit'] + 46)], '#F2EFE6', 10, '#7A2E36')
        return n, 'Lungi + half-sleeve shirt', 'indigo-check lungi, knotted; terracotta shirt; gamchha on the shoulder', it
    if key == 'saree':
        n = 'FemaleA'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, False) + chappals(b, sk) + head(b, sk, view, 'long')
        it += skirt(b, '#1F6E5A', Y['waist'] + 6, Y['sole'] - 8, b['hip'] + 18, trim='#B8913A', pleats=True)
        it += tunic(b, '#A23B2C', Y['bust'] + 30, 'short', neck='round', placket=False)
        it += pallu(b, '#1F6E5A', '#B8913A')
        return n, 'Saree (nivi drape)', 'peacock green with zari border; sindoor-red blouse', it
    if key == 'salwar':
        n = 'FemaleB'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, False) + chappals(b, sk) + head(b, sk, view, 'ponytail')
        it += pants(b, '#E9DFC8', 'salwar')
        it += tunic(b, '#5D4A7A', Y['knee'] - 6, 'three', flare=16, slit=True, neck='round', trim='#E3B23C', placket=False)
        it += dupatta(b, '#E3B23C', '#A23B2C')
        return n, 'Salwar kameez + dupatta', 'plum kameez, cream salwar, turmeric dupatta', it
    if key == 'elder_saree':
        n = 'FemaleA'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, False) + chappals(b, sk) + head(b, sk, view, 'grey_bun')
        it += skirt(b, '#F2EFE6', Y['waist'] + 6, Y['sole'] - 8, b['hip'] + 16, trim='#7A2E36', pleats=True)
        it += tunic(b, '#8C8C88', Y['bust'] + 30, 'elbow', neck='round', placket=False)
        it += pallu(b, '#F2EFE6', '#7A2E36') + shawl(b, '#C4C9A0', '#6B7343')
        return n, 'Elder: cotton saree + shawl', 'off-white saree, maroon border; sage shawl; grey bun', it
    if key == 'shopkeeper_m':
        n = 'MaleA'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, False) + pants(b, '#9C8A67', 'straight') + chappals(b, sk) + head(b, sk, view, 'short')
        it += tunic(b, '#E9DFC8', Y['hip'] + 34, 'elbow', flare=8, neck='band')
        it += waistcoat(b, '#6B7343', trim='#C99A2E')
        it.append(rect(-b['chest'] + 10, Y['armpit'] + 6, 12, 18, '#141A26', C['teal'], 1.4, rx=2))
        it.append(rect(-b['chest'] + 12, Y['armpit'] + 9, 8, 6, C['teal_glow'], 'none', 0))
        return n, 'Shopkeeper (kirana)', 'cream short kurta, olive bandi waistcoat with a teal ledger tag; khaki trousers', it
    if key == 'shopkeeper_f':
        n = 'FemaleA'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, False) + pants(b, '#6E6A5E', 'pajama') + chappals(b, sk) + head(b, sk, view, 'long')
        it += tunic(b, 'url(#print)', Y['knee'] - 20, 'elbow', flare=12, slit=True, neck='round', placket=False, fill='url(#print)')
        it += apron(b, '#4E7F78', Y['bust'] - 6, Y['knee'] + 10, pocket=C['teal_glow'])
        return n, 'Shopkeeper (counter)', 'block-print kurti, taupe pants, teal-green apron with a scanner pocket', it
    if key == 'student_f':
        n = 'FemaleB'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, False) + pants(b, '#1F1F22', 'leggings') + sneakers(b) + head(b, sk, view, 'ponytail')
        it += tunic(b, '#8FB3D9', Y['hip'] + 46, 'three', flare=10, slit=True, neck='band', placket=False)
        it += jacket(b, '#C8D2CF', Y['waist'] + 4, trim=C['teal'], vents=True)
        it += straps(b, '#4B3A2C')
        return n, 'Student', 'sky kurti, black leggings, cropped cool-weave shell (teal piping), bag straps', it
    if key == 'student_m':
        n = 'MaleB'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, False) + pants(b, '#3D5A80', 'cargo') + sneakers(b) + head(b, sk, view, 'short')
        it += tunic(b, '#F2EFE6', Y['hip'] - 2, 'short', neck='round', placket=False)
        it += jacket(b, '#4E7F78', Y['hip'] + 4, trim=C['teal_glow'], vents=True)
        it += straps(b, '#2B2B2E')
        return n, 'Student / young worker', 'white tee, teal-green Vara shell with cooling vents, denim cargo', it
    if key == 'workwear_m':
        n = 'MaleB'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, False) + boots(b) + head(b, sk, view, 'short')
        it += pants(b, '#5A5C60', 'cargo', top=Y['waist'] - 6)
        it += tunic(b, '#5A5C60', Y['hip'] + 4, 'elbow', neck='band', placket=True, trim='#C99A2E')
        it.append(rect(-b['waist'] - 4, Y['waist'] - 2, 2 * b['waist'] + 8, 10, '#4B3A2C', LINE, 1.2))
        it += [rect(s * (b['waist'] + 2) - (12 if s > 0 else 0), Y['waist'] + 8, 12, 20, '#4B3A2C', LINE, 1.0, rx=2) for s in (-1, 1)]
        it.append(path(f'M{-b["chest"] + 2},{Y["armpit"] + 30} L{b["chest"] - 2},{Y["armpit"] + 30}', 'none', '#C9CED4', 4))
        return n, 'Work wear (fitter, mechanic)', 'slate coverall, mustard seams, tool belt, reflective chest band, boots', it
    if key == 'courier_f':
        n = 'FemaleB'; b = BODY[n]; sk = SKIN[n]
        it = body_skin(b, sk, False) + pants(b, '#33402E', 'cargo') + sneakers(b, '#2B2B2E', '#C99A2E') + head(b, sk, view, 'ponytail')
        it += tunic(b, '#C99A2E', Y['hip'] - 2, 'short', neck='round', placket=False)
        it += jacket(b, '#2B2B2E', Y['hip'] + 2, trim='#C99A2E', vents=False)
        it += straps(b, '#C99A2E')
        return n, 'Courier / delivery', 'charcoal jacket, mustard tee and trim, dark-olive cargo (the demo\'s delivery job)', it
    raise KeyError(key)


TRAD = ['kurta_pajama', 'dhoti_elder', 'lungi_worker', 'saree', 'salwar', 'elder_saree']
MODERN = ['shopkeeper_m', 'shopkeeper_f', 'student_f', 'student_m', 'workwear_m', 'courier_f']


def header(title, sub):
    return (text(24, 30, 'KESAR  /  CIVILIAN CLOTHING  /  CONCEPT v1  -  NOT APPROVED', 13, '#F0C68C', 'start', 'bold') +
            text(24, 62, title, 26, '#F2EFE6', 'start', 'bold') + text(24, 86, sub, 13, '#A9B2C3', 'start'))


def lineup(keys, fname, title, sub):
    W, H = 1860, 1020
    body = defs() + header(title, sub)
    for i, k in enumerate(keys):
        n, lab, sl, items = outfit(k)
        b = BODY[n]
        cx = 160 + i * 308
        s = 1.08 * b['height'] / 1.70
        oy = 130 + (1.70 - b['height']) / 1.70 * 600 * 1.08
        body += group(items, cx, oy, s)
        body += text(cx, 820, lab, 15, '#F2EFE6', weight='bold')
        body += text(cx, 842, f'{n}  {b["height"]:.2f} m', 12, '#A9B2C3')
        words, line, lines = sl.split(' '), '', []
        for w in words:
            if len(line) + len(w) > 40:
                lines.append(line); line = w
            else:
                line = (line + ' ' + w).strip()
        lines.append(line)
        for j, ln in enumerate(lines):
            body += text(cx, 864 + j * 18, ln, 12, '#A9B2C3')
    body += text(24, 990, 'Colour is per-renderer (the existing seed dress system, NPC-002); patterns and borders live in each body\'s 512 wear map. No approved body changes.',
                 12, '#A9B2C3', 'start')
    open(os.path.join(HERE, fname), 'w').write(svg(W, H, body))


def colours():
    W, H = 1500, 1080
    body = header('Colour sheet', 'NPC-002 palettes as in WorldSettings.json (people.shirts, people.trousers), plus proposed traditional additions.')
    body += text(30, 130, 'Shirts / tops (14, first ones repeat more)', 15, '#F2EFE6', 'start', 'bold')
    for i, (hx, nm) in enumerate(zip(SHIRTS, SHIRT_NAMES)):
        x, y = 30 + (i % 7) * 205, 150 + (i // 7) * 120
        flag = hx == '#2F3F66'
        body += rect(x, y, 70, 70, hx, '#E05A4A' if flag else '#3A4458', 3 if flag else 1.2, rx=4)
        body += text(x + 80, y + 24, hx, 13, '#F2EFE6', 'start', 'bold') + text(x + 80, y + 44, nm, 12, '#A9B2C3', 'start')
        if flag:
            body += text(x + 80, y + 62, 'near police shirt!', 11, '#E05A4A', 'start', 'bold')
    body += text(30, 420, 'Trousers / bottoms (8)', 15, '#F2EFE6', 'start', 'bold')
    for i, (hx, nm) in enumerate(zip(TROUSERS, TROUSER_NAMES)):
        x, y = 30 + (i % 7) * 205, 440 + (i // 7) * 110
        flag = hx == '#2A3550'
        body += rect(x, y, 70, 70, hx, '#E05A4A' if flag else '#3A4458', 3 if flag else 1.2, rx=4)
        body += text(x + 80, y + 24, hx, 13, '#F2EFE6', 'start', 'bold') + text(x + 80, y + 44, nm, 12, '#A9B2C3', 'start')
        if flag:
            body += text(x + 80, y + 62, 'near police trousers', 11, '#E05A4A', 'start', 'bold')
    body += text(30, 690, 'Proposed additions (not in rule data; his choice)', 15, '#F2EFE6', 'start', 'bold')
    for i, (hx, nm, use) in enumerate(EXTRA):
        x, y = 30 + (i % 5) * 290, 710 + (i // 5) * 120
        body += rect(x, y, 70, 70, hx, '#3A4458', 1.2, rx=4)
        body += text(x + 80, y + 24, hx, 13, '#F2EFE6', 'start', 'bold') + text(x + 80, y + 44, nm, 12, '#A9B2C3', 'start')
        body += text(x + 80, y + 62, use, 11, '#7F8CA6', 'start')
    body += rect(1280, 960, 70, 70, POLICE_INDIGO, '#F0C68C', 2, rx=4) + text(1270, 990, 'police shirt (concept)', 12, '#F0C68C', 'end')
    body += text(1270, 1008, POLICE_INDIGO, 12, '#F0C68C', 'end')
    body += text(30, 1060, 'Pattern swatches: indigo-check lungi, block print, cool-weave vents (defined as SVG patterns in the drawings).', 12, '#A9B2C3', 'start')
    open(os.path.join(HERE, 'clothing_colours.svg'), 'w').write(svg(W, H, body))


if __name__ == '__main__':
    lineup(TRAD, 'clothing_traditional.svg', 'Traditional wear on the four approved bodies',
           'Kurta, dhoti, lungi, saree, salwar kameez and two elders. Futuristic only in the cloth (cool-weave, ledger tags), not in the cut.')
    lineup(MODERN, 'clothing_work_and_future.svg', 'Work, study and Vara Basin future wear',
           'Shopkeepers, students, a fitter and a courier. Year ~2300: cooling vents, teal tech accents, data tags; Indian cuts kept.')
    colours()
    print('written')
