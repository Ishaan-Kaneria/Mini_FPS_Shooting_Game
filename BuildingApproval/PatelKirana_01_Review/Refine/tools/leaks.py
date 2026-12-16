"""Finds surfaces that flicker or show through: two faces of different materials on the same plane, facing the same way, truly overlapping,
and not buried inside a wall. Run on any building blend (axis-aligned faces only, which is what the kit builds). No LEAK line = clean."""
import bpy, collections
from mathutils import Vector
s = bpy.context.scene; s.frame_set(1); by = collections.defaultdict(list)
use = [o for o in s.objects if o.type == 'MESH' and not o.users_collection[0].name.startswith(('00', '14', '16')) and not o.name.startswith('Decal_')]
for o in s.objects:
    if o.type == 'MESH' and o not in use: o.hide_viewport = True
bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get()
for o in use:
    mw = o.matrix_world; me = o.data; me.calc_loop_triangles(); R3 = mw.to_3x3()
    for t in me.loop_triangles:
        n = R3 @ t.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        if n.length == 0 or abs(n[ax]) < .999 * n.length: continue
        q = [mw @ me.vertices[i].co for i in t.vertices]; e = [i for i in range(3) if i != ax]
        by[ax, n[ax] > 0].append((q[0][ax], [(v[e[0]], v[e[1]]) for v in q], o.name, me.materials[t.material_index].name if me.materials else ''))
def area(P): return sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(P, P[1:] + P[:1])) / 2
def clip(P, T):
    if area(T) < 0: T = T[::-1]
    for a, b in zip(T, T[1:] + T[:1]):
        sd = lambda p: (b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]); Q = []
        for p, q in zip(P, P[1:] + P[:1]):
            x, y = sd(p), sd(q)
            if x >= 0: Q.append(p)
            if x * y < 0: k = x / (x - y); Q.append((p[0] + (q[0] - p[0]) * k, p[1] + (q[1] - p[1]) * k))
        P = Q
        if len(P) < 3: return []
    return P
tot = collections.defaultdict(lambda: [0, None])
for (ax, sg), fs in by.items():
    fs.sort(key=lambda f: f[0])
    for i, a in enumerate(fs):
        for b in fs[i + 1:]:
            if b[0] - a[0] > .0008: break
            if a[3] == b[3]: continue
            if any(max(p[k] for p in a[1]) <= min(p[k] for p in b[1]) or max(p[k] for p in b[1]) <= min(p[k] for p in a[1]) for k in (0, 1)): continue
            P = clip(a[1], b[1])
            if not P or abs(area(P)) < .0008: continue
            c = [sum(p[k] for p in P) / len(P) for k in (0, 1)]; v = [c[0], c[1]]; v.insert(ax, b[0] + (.002 if sg else -.002)); d = [0, 0, 0]; d[ax] = 1 if sg else -1; d = Vector(d)
            ok, loc, n, *_ = s.ray_cast(dg, Vector(v), d)
            if ok and (n.dot(d) > 0 or (loc - Vector(v)).length < .004): continue             # the back of a face first: the spot is inside a solid
            near = 0                                                                              # tilted feelers: inside a wall most of them meet the back of a face
            for q in (Vector(x) for x in ((1, 0, .05), (-1, 0, .05), (0, 1, .05), (0, -1, .05), (.05, 0, 1), (.05, 0, -1))):
                if abs(q.normalized()[ax]) > .9: continue
                k, l2, n2, *_ = s.ray_cast(dg, Vector(v), q.normalized()); near += bool(k and n2.dot(q) > 0)
            if near >= 2: continue
            t = tot[a[2] + ' [' + a[3] + '] / ' + b[2] + ' [' + b[3] + '] ' + '+-'[not sg] + 'xyz'[ax] + ' %.2f' % a[0]]; t[0] += abs(area(P)); t[1] = [round(x, 2) for x in v]
for k, v in sorted(tot.items(), key=lambda x: -x[1][0]): print('LEAK %.3f m2' % v[0], k, v[1])
print('LEAK TOTAL', len(tot))
