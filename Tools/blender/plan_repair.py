"""Plan repairs for the finishing-pass copies (Inspection v4, 2026-12-09), run by finish_pass.py on every layout and its
player routes. Plain Python (no bpy).

1. Door swings: an opened leaf must never lie across a player route. v3's tour stuck at four leaves (F's terrace
   door, E's shop C back door and yard goods door, E's roof door): each opened onto the walking line beside it. For
   every single-leaf door, the open leaf (hinge jamb, perpendicular to the wall, the door's width long, on its swing
   side) is tested against the player routes of its level; when it crosses one, the swing side, then the hinge side,
   then both are tried, and the first that crosses nothing is kept.
2. Routes through walls: a route leg that crosses a wall, rail or parapet line where the plan has no opening (C's
   roof route crossed the 2.8 m party rail beside the real 1.0 m neighbours' opening) is sent through the nearest
   opening on that line instead (two points, either side of the gap).

`repair(L, routes)` changes both in place and returns the list of what it changed.
"""
import building_layout as BL


def _seg_x(p, q, a, b, pad=0.0):
    """Do segments p-q and a-b cross (with a little padding on a-b)?"""
    def orient(u, v, w):
        return (v[0] - u[0]) * (w[1] - u[1]) - (v[1] - u[1]) * (w[0] - u[0])
    if pad:
        dx, dy = b[0] - a[0], b[1] - a[1]
        n = (dx * dx + dy * dy) ** 0.5 or 1.0
        a = (a[0] - dx / n * pad, a[1] - dy / n * pad); b = (b[0] + dx / n * pad, b[1] + dy / n * pad)
    d1, d2, d3, d4 = orient(a, b, p), orient(a, b, q), orient(p, q, a), orient(p, q, b)
    return (d1 * d2 < 0) and (d3 * d4 < 0)


def _room_side(lv, o, room):
    """+1 if `room` lies on the + side of the door's wall line, -1 on the - side, 0 unknown."""
    r = next((r for r in lv['rooms'] if r['id'] == room), None)
    if r is None:
        return 0
    x0, y0, x1, y1 = r['rect']
    if o['dir'] == 'x':
        return 1 if (y0 + y1) / 2 > o['at'][1] else -1
    return 1 if (x0 + x1) / 2 > o['at'][0] else -1


def leaf(lv, o, swing=None, hinge=None):
    """The open leaf of a single-leaf door as a segment (hinge point, free end), or None."""
    swing = swing or o.get('swing', 'b'); hinge = hinge or o.get('hinge', 'min')
    room = o.get('a') if swing == 'a' else o.get('b')
    sgn = _room_side(lv, o, room)
    if not sgn:
        return None
    c, w = o['at'], o['w']
    if o['dir'] == 'x':
        hx = c[0] - w / 2 if hinge == 'min' else c[0] + w / 2
        return (hx, c[1]), (hx, c[1] + sgn * w)
    hy = c[1] - w / 2 if hinge == 'min' else c[1] + w / 2
    return (c[0], hy), (c[0] + sgn * w, hy)


def _legs(routes, lid):
    out = []
    for r in routes.get('routes', []):
        if r.get('agent') != 'player' or not r.get('points3'):
            continue
        pts = r['points3']
        for p, q in zip(pts, pts[1:]):
            if p[0] == lid and q[0] == lid:
                out.append(((p[1], p[2]), (q[1], q[2])))
    return out


def fix_swings(L, routes):
    done = []
    for lv in L['levels']:
        legs = _legs(routes, lv['id'])
        if not legs:
            continue
        for o in lv.get('openings', []):
            if o.get('kind') != 'door' or o.get('leaves', 1) != 1 or o.get('slide'):
                continue

            def crosses(sw, hg):
                lf = leaf(lv, o, sw, hg)
                return lf is not None and any(_seg_x(p, q, lf[0], lf[1], pad=0.05) for p, q in legs)
            sw, hg = o.get('swing', 'b'), o.get('hinge', 'min')
            if not crosses(sw, hg):
                continue
            other_sw, other_hg = ('a' if sw == 'b' else 'b'), ('max' if hg == 'min' else 'min')
            for nsw, nhg in ((other_sw, hg), (sw, other_hg), (other_sw, other_hg)):
                if not crosses(nsw, nhg):
                    o['swing'], o['hinge'] = nsw, nhg
                    done.append(f"{lv['id']} door {o.get('a')}-{o.get('b')}: swing {sw}->{nsw}, hinge {hg}->{nhg} (the open leaf crossed a player route)")
                    break
            else:
                done.append(f"{lv['id']} door {o.get('a')}-{o.get('b')}: open leaf crosses a route on every swing (left as planned)")
    return done


def fix_routes(L, routes):
    H = BL.Building(L)
    done = []
    walls = [p for p in H.walls() if p.get('solid', True) and p['kind'] in ('wall', 'rail', 'parapet', 'balustrade', 'compound', 'mid_wall')]
    for r in routes.get('routes', []):
        if r.get('agent') != 'player' or not r.get('points3'):
            continue
        pts = r['points3']
        out = [pts[0]]
        for p, q in zip(pts, pts[1:]):
            if p[0] != q[0]:
                out.append(q)
                continue
            lid = p[0]
            lv = next((l for l in L['levels'] if l['id'] == lid), None)
            if lv is None:
                out.append(q)
                continue
            z = H.z.get(lid, 0.0)
            fix = None
            for w in walls:
                if w['level'] != lid or w['z1'] < z + 0.5:
                    continue
                if w['axis'] == 'x':
                    a, b = (w['u'], w['line']), (w['v'], w['line'])
                else:
                    a, b = (w['line'], w['u']), (w['line'], w['v'])
                if not _seg_x((p[1], p[2]), (q[1], q[2]), a, b):
                    continue
                # the nearest gap on the same line
                gaps = [o for o in lv.get('openings', []) if o['kind'] in ('open', 'door', 'gate')
                        and (o['dir'] == 'x') == (w['axis'] == 'x') and abs((o['at'][1] if o['dir'] == 'x' else o['at'][0]) - w['line']) < 0.06]
                if not gaps:
                    continue
                t = ((p[1] + q[1]) / 2, (p[2] + q[2]) / 2)
                g = min(gaps, key=lambda o: abs((o['at'][0] - t[0]) if o['dir'] == 'x' else (o['at'][1] - t[1])))
                c = g['at']
                if g['dir'] == 'x':
                    s = 1 if q[2] > p[2] else -1
                    fix = [[lid, c[0], c[1] - s * 0.45, p[3]], [lid, c[0], c[1] + s * 0.45, q[3]]]
                else:
                    s = 1 if q[1] > p[1] else -1
                    fix = [[lid, c[0] - s * 0.45, c[1], p[3]], [lid, c[0] + s * 0.45, c[1], q[3]]]
                done.append(f"route '{r.get('label', '')[:40]}': {lid} leg ({p[1]:.2f},{p[2]:.2f})->({q[1]:.2f},{q[2]:.2f}) crossed a {w['kind']}; "
                            f"now through the {g['kind']} at ({c[0]:.2f},{c[1]:.2f})")
                break
            if fix:
                out += fix
            out.append(q)
        r['points3'] = out
        if r.get('points'):
            r['points'] = [p[:3] for p in out]
    return done


def fix_side_steps(L, routes):
    """A site leg that runs side-on across a flight of entrance steps (E's yard walk crossed shop B's steps along their
    treads: the controller cannot climb a riser sideways) goes round them on their low side, 0.3 m clear."""
    H = BL.Building(L)
    flights = list(H.stepped())
    done = []
    for r in routes.get('routes', []):
        if r.get('agent') != 'player' or not r.get('points3'):
            continue
        pts = r['points3']
        out = [pts[0]]
        for p, q in zip(pts, pts[1:]):
            if p[0] != 'site' or q[0] != 'site':
                out.append(q); continue
            dx, dy = q[1] - p[1], q[2] - p[2]
            det = None
            if (dx * dx + dy * dy) ** 0.5 < 1.0:                 # a short shuffle at the foot of a flight is fine
                out.append(q); continue
            for rid, (x0, y0, x1, y1), axis, sgn, n, rise in flights:
                if axis == 'y' and abs(dx) > 3 * abs(dy):
                    ym = (p[2] + q[2]) / 2
                    if y0 - 0.05 < ym < y1 + 0.05 and min(p[1], q[1]) < x1 and max(p[1], q[1]) > x0:
                        yl = (y1 + 0.6) if sgn < 0 else (y0 - 0.6)        # the low side, a player (0.35 m) clear of the first riser (v5: 0.3 caught it)
                        det = [['site', p[1], yl, 0.0], ['site', q[1], yl, 0.0]]
                elif axis == 'x' and abs(dy) > 3 * abs(dx):
                    xm = (p[1] + q[1]) / 2
                    if x0 - 0.05 < xm < x1 + 0.05 and min(p[2], q[2]) < y1 and max(p[2], q[2]) > y0:
                        xl = (x1 + 0.6) if sgn < 0 else (x0 - 0.6)
                        det = [['site', xl, p[2], 0.0], ['site', xl, q[2], 0.0]]
                if det:
                    done.append(f"route '{r.get('label', '')[:40]}': site leg ({p[1]:.2f},{p[2]:.2f})->({q[1]:.2f},{q[2]:.2f}) ran side-on across {rid}; "
                                f"now round its low side")
                    break
            if det:
                out += det
            out.append(q)
        r['points3'] = out
        if r.get('points'):
            r['points'] = [p[:3] for p in out]
    return done


def fix_signs(L):
    """Shop fascia boards (sign_board_shop) clear of the slab above and true to their art (Inspection v4: the Patel board's
    top ran 0.17 m into the soffit of the first-floor overhang, so the canopy edge cut the Gujarati line; and the 3.0 x 0.6
    board stretched the 4:1 atlas cell by a quarter). The board becomes 2.6 x 0.65 (4:1, the cell's own shape), its top
    4 cm under the ceiling of its level, and 8 cm proud of the shutter's drum."""
    H = BL.Building(L)
    done = []
    for lv in L['levels']:
        lid = lv['id']
        if lid not in H.top:
            continue
        for pr in lv.get('props', []):
            if pr.get('lib') != 'sign_board_shop' or pr.get('v4_fixed'):
                continue
            pr['v4_fixed'] = True
            prm = pr.setdefault('lib_params', {})
            w, h = 2.6, 0.65
            z = round(H.top[lid] - H.z[lid] - 0.04 - h, 3)
            old = (prm.get('width', 3.0), prm.get('height', 0.6), pr.get('z'))
            prm['width'], prm['height'] = w, h
            pr['z'] = z
            pr['at'] = [pr['at'][0], round(pr['at'][1] - 0.08, 3)]
            done.append(f"{lid} sign {prm.get('cell_name')}: {old[0]}x{old[1]} at z {old[2]} -> {w}x{h} at z {z} (top {H.z[lid] + z + h:.2f} under the soffit {H.top[lid]:.2f})")
    return done


def repair(L, routes):
    return fix_swings(L, routes) + fix_routes(L, routes) + fix_side_steps(L, routes) + fix_signs(L)
