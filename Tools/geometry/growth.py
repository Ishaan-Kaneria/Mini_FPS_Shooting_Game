"""Where a building's triangles went between two builds, per design and distance version, and the faces that lie exactly on top of another.

    python3 Tools/geometry/growth.py <before Kesar folder> <out folder> [--now Assets/FPSKit_Generated/Kesar]

For each version (full, street, near) and surface it gives triangles and area before and now: more area means faces were added, the same
area in more triangles means surfaces were cut. A duplicate is a face with the same three corners (to 0.1 mm) and the same facing as another
face of the same version; a face with its own back (same corners, other facing) is not one. Reads meshes only, never changes them.
"""
import argparse, collections, csv, json, re, sys
from pathlib import Path
import numpy as np
sys.path.insert(0, str(Path(__file__).parent))
from meshes import ROOT, join
from check_buildings import Type

VIEWS = ('full', 'street', 'near')


def faces_of(t, v): return t.full if v == 'full' else t.views[v]


def per_surface(f):
    if f is None or not len(f): return {}
    _, area = f.geo; out = collections.defaultdict(lambda: [0, 0.0])
    for m, a in zip(f.mat, area): out[m][0] += 1; out[m][1] += float(a)
    return out


def dup_keys(f):
    """Corner sets (to 0.1 mm, with the facing) that more than one face has."""
    if f is None or len(f) < 2: return set()
    return {k for k, g in groups(f).items() if len(g) > 1}


def groups(f):
    q = np.round(f.p * 10000).astype(np.int64); n, area = f.geo; key = collections.defaultdict(list)
    for i in np.nonzero(area > 1e-8)[0]: key[(tuple(sorted(map(tuple, q[i]))), tuple(np.round(n[i], 2)))].append(i)
    return key


def duplicates(f, old=frozenset()):
    """Faces lying exactly on another face of the same facing, (index kept, index on top of it), leaving out corner sets already doubled in old."""
    if f is None or len(f) < 2: return []
    return [(g[0], j) for k, g in groups(f).items() if len(g) > 1 and k not in old for j in g[1:]]


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('before'); ap.add_argument('out'); ap.add_argument('--now', default='Assets/FPSKit_Generated/Kesar'); ap.add_argument('--placements', default='Build/Kesar/kesar-placements.txt'); o = ap.parse_args()
    mats = {}
    for p in list((ROOT / 'Assets/FPSKit_Generated').glob('*/Materials/*.mat.meta')) + list((ROOT / 'Assets/FPSKit_Generated').glob('*/*.mat.meta')): mats[re.search(r'guid: (\w+)', p.read_text()).group(1)] = p.name[:-9]
    now_dir, old_dir, out = ROOT / o.now / 'Designs', Path(o.before) / 'Designs', ROOT / o.out; out.mkdir(parents=True, exist_ok=True)
    used = {l.split('|')[1] for l in (ROOT / o.placements).read_text().splitlines() if len(l.split('|')) > 6}
    keys = sorted(k for k in used if (now_dir / f'{k}.asset').exists())
    summary, dup_rows, surf_rows = {}, [], []
    for k in keys:
        now = Type(now_dir, k, mats); old = Type(old_dir, k, mats) if (old_dir / f'{k}.asset').exists() else None; s = summary[k] = {}
        for v in VIEWS:
            fn = faces_of(now, v); fo = faces_of(old, v) if old else None; a, b = per_surface(fo), per_surface(fn)
            s[v] = dict(before=int(len(fo)) if fo is not None else 0, now=int(len(fn)), area_before=round(sum(x[1] for x in a.values()), 1), area_now=round(sum(x[1] for x in b.values()), 1))
            for m in sorted(set(a) | set(b)):
                x, y = a.get(m, [0, 0.]), b.get(m, [0, 0.])
                if x[0] != y[0]: surf_rows.append(dict(type=k, view=v, surface=m, tris_before=x[0], tris_now=y[0], area_before=round(x[1], 2), area_now=round(y[1], 2)))
            old_keys = dup_keys(fo); d = duplicates(fn, old_keys); s[v]['new_duplicates'] = len(d); s[v]['duplicates_before'] = len(duplicates(fo)) if fo is not None else 0
            for i, j in d:
                c = fn.p[j].mean(0); dup_rows.append(dict(type=k, view=v, surface=fn.mat[j], source=fn.src[j], x=round(c[0], 3), y=round(c[1], 3), z=round(c[2], 3), area=round(float(fn.geo[1][j]), 4)))
        print(k, ' '.join(f"{v} {s[v]['before']}->{s[v]['now']} (area {s[v]['area_before']}->{s[v]['area_now']}, duplicates before {s[v]['duplicates_before']}, new {s[v]['new_duplicates']})" for v in VIEWS), flush=True)
    json.dump(summary, open(out / 'growth.json', 'w'), indent=1)
    for name, rows in (('surfaces.csv', surf_rows), ('duplicates.csv', dup_rows)):
        with open(out / name, 'w', newline='') as h:
            if rows: w = csv.DictWriter(h, list(rows[0])); w.writeheader(); w.writerows(rows)


if __name__ == '__main__': main()
