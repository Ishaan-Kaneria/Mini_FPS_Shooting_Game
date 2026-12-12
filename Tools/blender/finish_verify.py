"""Verify the finishing pass in Blender: reopen every generated .blend and check its textures and finish UVs.

    blender --background --python Tools/blender/finish_verify.py -- <file.blend> [...]

Per file:
  * every image resolves: packed, or its file path (relative to the .blend) exists on disk and loads with pixels;
  * every FIN_<key> material points at the registry's file (finish_textures.py), not a stale copy;
  * the export path: an FBX export with path_mode COPY writes each finish texture beside the FBX (then it is deleted);
  * UV scale on every finish face: metres per UV unit along both face axes equals the texture's repeat size (no
    stretching: both axes within 1%); floor faces sit on the world grid (UV = xy / size, offset 0), so connected rooms
    share one grid.
Writes BuildingApproval/KesarFinishPass_v1/REPORTS/verify.json and prints FINISH_VERIFY_OK / FINISH_VERIFY_FAIL.
"""
import json, math, sys, tempfile, shutil
from pathlib import Path
import bpy

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import finish_textures as FT  # noqa: E402

argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = HERE.parents[1] / 'BuildingApproval' / 'KesarFinishPass_v1' / 'REPORTS'
report, bad = [], 0
for fp in argv:
    bpy.ops.wm.open_mainfile(filepath=fp)
    r = dict(file=fp, images=0, unresolved=[], finish_materials=[], stale=[], uv_faces=0, uv_bad=[], grid_bad=[], export_missing=[])
    for im in bpy.data.images:
        if im.source != 'FILE':
            continue
        r['images'] += 1
        if im.packed_file:
            continue
        p = Path(bpy.path.abspath(im.filepath))
        ok = p.is_file()
        if ok:
            im.reload()
            ok = im.size[0] > 0 and len(im.pixels) > 0
        if not ok:
            r['unresolved'].append(im.filepath)
    for m in bpy.data.materials:
        key = m.get('finish_key')
        if not key:
            continue
        r['finish_materials'].append(key)
        tex = next((n for n in m.node_tree.nodes if n.type == 'TEX_IMAGE'), None)
        if tex is None or Path(bpy.path.abspath(tex.image.filepath)).resolve() != FT.path(key).resolve():
            r['stale'].append(key)
    # UV scale and the floor grid
    for ob in bpy.data.objects:
        if ob.type != 'MESH' or not ob.get('finish'):
            continue
        me = ob.data
        uvl = me.uv_layers.active
        mw = ob.matrix_world
        for poly in me.polygons:
            mat = me.materials[poly.material_index] if me.materials else None
            key = mat.get('finish_key') if mat else None
            if not key:
                continue
            sz = FT.size(key)
            li = list(poly.loop_indices)
            P = [mw @ me.vertices[me.loops[i].vertex_index].co for i in li]
            U = [uvl.data[i].uv for i in li]
            r['uv_faces'] += 1
            for a, b in ((0, 1), (1, 2)):
                dw = (P[b] - P[a]).length
                du = (U[b] - U[a]).length
                if dw > 1e-4 and abs(dw / max(du, 1e-9) - sz) / sz > 0.01:
                    r['uv_bad'].append((ob.name, key, round(dw / max(du, 1e-9), 3)))
                    break
            if abs(poly.normal.z) > 0.99:                       # floor: on the world grid
                for p, u in zip(P, U):
                    if abs(u.x - p.x / sz) > 1e-3 or abs(u.y - p.y / sz) > 1e-3:
                        r['grid_bad'].append((ob.name, key)); break
    # export path: FBX with copied textures
    keys = sorted(set(r['finish_materials']))
    if keys:
        d = Path(tempfile.mkdtemp(prefix='fpx_'))
        try:
            bpy.ops.export_scene.fbx(filepath=str(d / 'test.fbx'), path_mode='COPY', embed_textures=False, use_selection=False)
            have = {p.name for p in d.rglob('*.png')}
            r['export_missing'] = [k for k in keys if FT.path(k).name not in have]
        except Exception as e:                                  # noqa: BLE001
            r['export_missing'] = [f'export failed: {e}']
        finally:
            shutil.rmtree(d, ignore_errors=True)
    r['finish_materials'] = keys
    r['uv_bad'] = r['uv_bad'][:10]; r['grid_bad'] = r['grid_bad'][:10]
    r['ok'] = not (r['unresolved'] or r['stale'] or r['uv_bad'] or r['grid_bad'] or r['export_missing'])
    bad += not r['ok']
    report.append(r)
    print('VERIFY', Path(fp).parent.parent.name, 'ok' if r['ok'] else 'FAIL', len(keys), 'finishes', r['uv_faces'], 'faces')
OUT.mkdir(parents=True, exist_ok=True)
(OUT / 'verify.json').write_text(json.dumps(report, indent=1))
print('FINISH_VERIFY_OK' if not bad else f'FINISH_VERIFY_FAIL {bad}')
