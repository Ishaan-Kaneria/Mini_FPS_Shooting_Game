"""Fit-out report (Blender): per complete shop, the shop room's geometry, LOD1 and estimated draw calls, and the
physics metadata of every placed item (PHYSICS_INTERIORS_PROPOSAL.md sections 2 and 10).

    flock /run/user/1000/fpskit-blender.lock bash Tools/blender-batch.sh --background --factory-startup --threads 2 \
        --python Tools/blender/fitout_report.py -- <fit-out folder> [more...]

Counts everything inside the shop room's rect on its level and on the otla in front of it: furniture, stock, props, the finish lining. Draw calls:
- `as built`: one submission per object per material slot;
- `palette merge`: one per object, the bungalow v7 IL.MERGE route of folding tints into one palette texture.
"""
import ast, json, sys
from pathlib import Path
import bpy
sys.path.insert(0, str(Path(__file__).resolve().parent))
import interior_library_set as S
import interior_library_shop as P
import interior_library as IL

argv = sys.argv[sys.argv.index('--') + 1:]
rows = []
for folder in map(Path, argv[:1]):                  # one shop per process (material caches are per file)
    L = json.loads((folder / 'PLANS' / 'layout.json').read_text())
    fo = L['fitout']; lid = fo['finish']['level'] if fo.get('finish') else 'gf'
    lv = next(l for l in L['levels'] if l['id'] == lid)
    room = next(r for r in lv['rooms'] if r['id'] == (fo['finish'] or {}).get('room', 'shop'))
    x0, y0, x1, y1 = room['rect']
    blend = next(b for b in (folder / 'MODEL').glob('*.blend') if not b.stem.endswith('_optimised'))
    bpy.ops.wm.open_mainfile(filepath=str(blend))
    tri = lambda me: sum(len(p.vertices) - 2 for p in me.polygons)
    t0 = t1 = calls = objs = 0; mats = set(); lod1_cache = {}; per = {}
    for o in bpy.data.objects:
        if o.type != 'MESH' or o.get('level') != lid:
            continue
        x, y = o.location.x, o.location.y
        if not (x0 - 0.3 <= x <= x1 + 0.3 and y0 - 1.0 <= y <= y1 + 0.1):
            continue
        if not (o.get('finish') or o.users_collection[0].name == '10_Furniture'):
            continue
        me = o.data; n0 = tri(me); objs += 1; t0 += n0
        calls += max(1, len([m for m in me.materials if m]))
        mats |= {m.name for m in me.materials if m}
        item = me.get('lib_item')
        if item:
            key = (item, me.get('lib_params', '{}'))
            if key not in lod1_cache:
                prm = ast.literal_eval(me.get('lib_params', '{}')); prm['lod'] = 'lod1'
                mk = S.make if item in S.ITEMS else IL.make
                m1, n1 = mk(item, None, **prm); lod1_cache[key] = n1; bpy.data.meshes.remove(m1)
            t1 += lod1_cache[key]
            per[item] = per.get(item, 0) + 1
        else:
            t1 += n0
    phys = []; COM = {}
    for f in lv.get('furniture', []) + lv.get('props', []):
        lib = f.get('lib')
        if not lib or not (x0 - 0.3 <= f['at'][0] <= x1 + 0.3 and y0 - 1.0 <= f["at"][1] <= y1 + 0.1):
            continue
        meta = P.PHYS.get(lib)
        if meta is None:                                     # shared bungalow fittings and pilot stock
            meta = P._ph('static', 'sheesham', 20) if lib.startswith('stock_block') else \
                P._ph('mounted', 'plastic' if lib in ('ceiling_fan', 'switch_board') else 'sheesham', 2.0, mount=dict(break_impulse=15, keep_parts=False))
        if lib not in COM:                                   # centre of mass from the lod0 mesh's bounds (Blender, item frame)
            mk = S.make if lib in S.ITEMS else IL.make
            m0, _ = mk(lib, None, **{k: v for k, v in f.get('lib_params', {}).items()})
            vs = [v.co for v in m0.vertices]
            COM[lib] = [round((min(v[i] for v in vs) + max(v[i] for v in vs)) / 2, 3) if i < 2 else round(sum(v[2] for v in vs) / len(vs), 3) for i in range(3)]
            bpy.data.meshes.remove(m0)
        entry = dict(id=lib, **meta, com=COM[lib])
        entry['placement'] = dict(at=f['at'], z=f.get('z', 0.0), rot=f.get('rot', 0), slot=f.get('slot'))
        phys.append(entry)
    out = dict(shop=folder.name, owner=fo.get('owner'), objects=objs, triangles_lod0=t0, triangles_lod1=t1,
               draw_calls_as_built=calls, draw_calls_palette_merge=objs, unique_materials=len(mats), items=per,
               interactive=sum(1 for p in phys if p['cls'] in ('movable', 'heavy')),
               mounted=sum(1 for p in phys if p['cls'] == 'mounted'),
               static_not_exported=sum(1 for p in phys if p['cls'] == 'static'),
               grouped_stock=sum(1 for p in phys if 'grouped' in str(p.get('restock', ''))))
    (folder / 'REPORTS').mkdir(exist_ok=True)
    (folder / 'REPORTS' / 'shop_stats.json').write_text(json.dumps(out, indent=1))
    (folder / 'REPORTS' / 'props.json').write_text(json.dumps(dict(props=[p for p in phys if p['cls'] != 'static'], static=[p for p in phys if p['cls'] == 'static'],
        note='PropSpec.cs schema (bungalow physics prototype); static entries are built-in fixtures, not exported as props; placement is per shop'), indent=1))
    rows.append(out)
    print('SHOP', json.dumps(out))
