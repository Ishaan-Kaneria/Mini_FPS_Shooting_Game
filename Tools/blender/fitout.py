"""Shop fit-outs: one architectural shell, interchangeable shop interiors, swapped by data (system Python, no bpy).

    python3 -I Tools/blender/fitout.py BuildingApproval/KesarBuildingSet_v1/FITOUTS/D_ShopHouse.shell.json \
        BuildingApproval/InteriorLibrary_v1/FITOUTS/kirana.json [more kits...]

A **shell** (per building, `<Building>.shell.json`) names the base layout and the shop room, and lists:
- **slots**: a footprint box, a position and a facing for each place a fixture can stand;
- **mounts**: named wall and ceiling points (fan, lights, beacon, frames, the strip wire);
- **anchor points**: by role (keeper, customer, otla, sitter_*);
- the base furniture and anchors the fit-out replaces.

A **kit** (per business, in the interior library's FITOUTS/; any shell with the same slot names takes it) holds:
- `slots`: a slot gets one fixture, or a list of them placed side by side (`dx`, `dy` in the slot's own frame). Each
  fixture has `type` (for the checker), `lib` (the mesh), `lib_params`, and `stock` (shelf bays);
- `props`: surface and wall items, never blocking: on a slot's top (`slot`, `dx`, `dy`, `dz`) or at a mount
  (`mount`). Each is a separate object (physics: separable);
- `finish`: floor, wall paint, dado and skirting;
- `anchors`: a label for each role, plus the sign, shutter and sound mark;
- `variants`: owners. A variant passes a seed to every item that takes `variant`, and can override the finish, the
  `lib_params` of any lib, whole `slots` (a different counter, no gaddi, a freezer for the sacks), and drop or add
  props (`props_drop` by lib id, `props_add`), so two shops of one trade differ in layout, equipment, upkeep and age.

For each kit and variant this writes <shell folder>/<Building>_<kit>[_<variant>]/PLANS/layout.json and routes.json,
so building_check.py and building_model.py run on it unchanged.
It refuses:
- a fixture larger than its slot;
- a slot or mount the shell lacks.
An empty slot stays open floor.
"""
import json, math, sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import building_layout as BL

SHELF_Z = [0.08 + k * (2.2 - 0.12) / 4 for k in range(5)]     # interior_library_set.shelf_z() at the default bay


def footprint(t, rot):
    sx, sy, _, _ = BL.FURNITURE[t]
    return (sx, sy) if rot % 180 == 0 else (sy, sx)


def local(sl, dx, dy):
    """Slot-local offset (x along the slot's width, y toward its back) to plan coordinates."""
    a = math.radians(sl['rot'])
    return [round(sl['at'][0] + dx * math.cos(a) - dy * math.sin(a), 4), round(sl['at'][1] + dx * math.sin(a) + dy * math.cos(a), 4)]


def params(fill, var):
    p = dict(fill.get('lib_params', {}))
    p.update(var.get('lib_params', {}).get(fill.get('lib'), {}))
    if var.get('variant') is not None and fill.get('lib') in var.get('variant_libs', []):
        p['variant'] = var['variant']
    return p


def apply(L, shell, kit, var):
    L = json.loads(json.dumps(L))
    lv = next(l for l in L['levels'] if l['id'] == shell['level'])
    rep = {(r['type'], round(r['at'][0], 3), round(r['at'][1], 3)) for r in shell['replaces']}
    lv['furniture'] = [f for f in lv.get('furniture', []) if (f['type'], round(f['at'][0], 3), round(f['at'][1], 3)) not in rep]
    lv['props'] = []
    added, tops = [], {}
    kit_slots = dict(kit['slots']); kit_slots.update(var.get('slots', {}))          # an owner can refit a slot
    for slot, fills in kit_slots.items():
        if slot not in shell['slots']:
            raise SystemExit(f"kit {kit['id']}: slot '{slot}' is not in shell {shell['id']}")
        if not fills:
            continue
        sl = shell['slots'][slot]
        for fill in (fills if isinstance(fills, list) else [fills]):
            rot = (sl['rot'] + fill.get('turn', 0)) % 360
            w, d = footprint(fill['type'], (fill.get('turn', 0)) % 360)
            dx, dy = fill.get('dx', 0.0), fill.get('dy', 0.0)
            if abs(dx) + w / 2 > sl['box'][0] / 2 + 1e-6 or abs(dy) + d / 2 > sl['box'][1] / 2 + 1e-6:
                raise SystemExit(f"kit {kit['id']}: {fill['type']} ({w:.2f} x {d:.2f} at {dx}, {dy}) does not fit slot '{slot}' {sl['box']}")
            f = dict(type=fill['type'], at=local(sl, dx, dy), rot=rot, slot=slot)
            if fill.get('lib'):
                f['lib'] = fill['lib']; f['lib_params'] = params(fill, var)
            for k in ('lib_rot', 'z'):
                if k in fill:
                    f[k] = fill[k]
            if 'z' in sl and 'z' not in f:
                f['z'] = sl['z']
            lv['furniture'].append(f); added.append(f)
            tops.setdefault(slot, BL.FURNITURE[fill['type']][2] + f.get('z', 0.0))
            for z, it in zip(SHELF_Z, fill.get('stock', [])):
                if it:
                    lv['props'].append(dict(lib=it, at=f['at'], rot=rot, z=round(z, 3), slot=slot))
    drop = set(var.get('props_drop', []))
    for pr in [q for q in kit.get('props', []) if q['lib'] not in drop] + var.get('props_add', []):
        p = dict(lib=pr['lib'], lib_params=params(pr, var))
        if 'mount' in pr:
            if pr['mount'] not in shell['mounts']:
                raise SystemExit(f"kit {kit['id']}: mount '{pr['mount']}' is not in shell {shell['id']}")
            m = shell['mounts'][pr['mount']]
            p.update(at=local(dict(at=m['at'], rot=m['rot']), pr.get('dx', 0.0), 0.0), rot=m['rot'], z=m['z'] + pr.get('dz', 0.0))
            if m.get('ceiling'):
                p['z_ceiling'] = True; p['z'] = 0.0
        else:
            sl = shell['slots'][pr['slot']]
            p.update(at=local(sl, pr.get('dx', 0.0), pr.get('dy', 0.0)), rot=(sl['rot'] + pr.get('turn', 0)) % 360,
                     z=round(tops.get(pr['slot'], 0.0) + pr.get('dz', 0.0), 3))
        lv['props'].append(p)
    L['anchors'] = [a for a in L['anchors'] if a['id'] not in set(shell['replaces_anchors'])]
    for role, label in kit['anchors'].items():
        at = shell['anchor_points'][role]
        L['anchors'].append(dict(id=f"{kit['id']}_{role}", level=at.get('level', shell['level']), at=at['at'], label=label))
    fin = dict(kit.get('finish', {})); fin.update(var.get('finish', {}))
    L['name'] = f"{L['name'].split(' (')[0]} ({kit['label']}{', ' + var['label'] if var.get('label') else ''})"
    L['fitout'] = dict(kit=kit['id'], variant=var.get('id'), label=kit['label'], owner=var.get('label'), shell=shell['id'],
                       sign=kit.get('sign'), shutter=kit.get('shutter', 'up'), sound_mark=kit.get('sound_mark'),
                       slots_filled=sorted({f['slot'] for f in added}),
                       finish=dict(fin, level=shell['level'], room=shell['room']) if fin else None)
    return L


def main(shell_path, kit_paths):
    shell_path = Path(shell_path)
    shell = json.loads(shell_path.read_text())
    base = Path(shell['base'])
    L = json.loads((base / 'PLANS' / 'layout.json').read_text())
    for kp in kit_paths:
        kit = json.loads(Path(kp).read_text())
        for var in kit.get('variants') or [{}]:
            out = shell_path.parent / f"{shell['building']}_{kit['id']}{'_' + var['id'] if var.get('id') else ''}"
            (out / 'PLANS').mkdir(parents=True, exist_ok=True); (out / 'REPORTS').mkdir(exist_ok=True)
            (out / 'PLANS' / 'layout.json').write_text(json.dumps(apply(L, shell, kit, var), indent=1))
            (out / 'PLANS' / 'routes.json').write_text((base / 'PLANS' / 'routes.json').read_text())
            print('fitout', out)


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2:])
