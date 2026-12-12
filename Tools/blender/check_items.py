"""Check interior-library items (Blender): inside their blocking box, within budget, no zero-area faces, both LODs, two
variants where the item takes one.

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/check_items.py -- [item ...]        (no ids: every item of the set and shop modules)

Mounted items (MOUNT_Z) are checked for their height span only in z (their origin is the mount point).
"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import interior_library_set as S
import interior_library_shop as P

ids = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
ids = ids or [k for k in S.ITEMS]
bad = []
for it in ids:
    fn = S.ITEMS[it]
    for lod in ('lod0', 'lod1'):
        for v in ((0, 1) if 'variant' in fn.__code__.co_varnames else (None,)):
            kw = {'lod': lod}
            if v is not None:
                kw['variant'] = v
            me, t = S.make(it, **kw); e = S.extent(me); bx, by, bh = S.BOX[it]
            mz = P.MOUNT_Z.get(it)
            zok = (e[2] >= -1e-3 and e[5] <= bh + 1e-3) if not mz else (e[5] - e[2] <= bh + 1e-3)
            ok = e[0] >= -bx / 2 - 1e-3 and e[3] <= bx / 2 + 1e-3 and e[1] >= -by / 2 - 1e-3 and e[4] <= by / 2 + 1e-3 and zok
            z = sum(1 for p in me.polygons if p.area < 1e-9)
            if v in (0, None):
                print('ITEM', it, lod, t, '/', S.BUDGET.get(it), 'materials', len(me.materials))
            if not ok or t > S.BUDGET.get(it, 10 ** 9) or z:
                bad.append((it, lod, v, t, ok, z, [round(a, 3) for a in e]))
print('BAD', bad)
