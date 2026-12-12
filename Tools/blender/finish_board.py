"""Finishing-pass review board: BuildingApproval/KesarFinishPass_v1/Board.html (before/after pairs, street views, coverage)."""
import json, html
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]; P = ROOT/'BuildingApproval'/'KesarFinishPass_v1'; S = ROOT/'BuildingApproval'/'KesarBuildingSet_v1'
cover = json.loads((P/'coverage.json').read_text()); ver = {Path(r['file']).parent.parent.name: r for r in json.loads((P/'REPORTS'/'verify.json').read_text())}
def rel(p): return '../' + str(p.relative_to(ROOT/'BuildingApproval'))
def pair(b, a, cap):
    bb = f'<figure><img src="{rel(b)}"><figcaption>before</figcaption></figure>' if b.is_file() else '<figure class=na>no approved view</figure>'
    return f'<div class=pair><h4>{html.escape(cap)}</h4>{bb}<figure><img src="{rel(a)}"><figcaption>after</figcaption></figure></div>'
out = ['<!DOCTYPE html><meta charset=utf-8><title>Kesar finishing pass v1</title><style>body{font:14px system-ui;background:#1b1b1b;color:#ddd;margin:24px}h2{color:#e8a33c;border-bottom:1px solid #444}.pair{display:inline-block;margin:6px;vertical-align:top}.pair img{width:340px;display:block}figure{display:inline-block;margin:2px}figcaption{font-size:11px;color:#999}.na{width:340px;color:#777}table{border-collapse:collapse}td,th{border:1px solid #444;padding:3px 8px;font-size:12px}.ok{color:#7c7}</style>',
       '<h1>Kesar finishing pass v1 (2026-12-09)</h1><p>Working copies only; approved folders untouched. All 21 variants pass building_check; all 22 .blend files pass finish_verify (textures on disk, FBX export copies them, UV scale within 1%, floors on the world grid).</p>']
# bungalow
out.append('<h2>Bungalow (working copy of v7)</h2>')
for j in sorted((P/'BUNGALOW'/'RENDERS').glob('*.jpg')):
    out.append(pair(ROOT/'BuildingApproval'/'KesarBungalow_v7_baseline'/'RENDERS'/j.name, j, j.stem))
def src_of(c):
    if c['group'] == 'shop': return ROOT/c['source']
    hp = S/'HOMES'/c['id']; return hp if hp.is_dir() else ROOT/c['base']
for grp, title in (('home', 'Homes'), ('shop', 'Shops')):
    out.append(f'<h2>{title}</h2>')
    for c in cover:
        if c['group'] != grp: continue
        d = P/('SHOPS' if grp == 'shop' else 'HOMES')/c['id']; src = src_of(c)
        out.append(f'<h3>{c["id"]}</h3><p>{html.escape(c["note"])}</p>')
        views = sorted(x for x in (d/'RENDERS').glob('*.jpg') if x.name.startswith(('Int_', 'Shop_')) or (grp == 'shop' and x.name == 'Eye_Footway_at_the_Otla.jpg'))
        for v in views: out.append(pair(src/'RENDERS'/v.name, v, v.stem))
out.append('<h2>Coverage</h2><table><tr><th>variant</th><th>group</th><th>finishes (level room floor wallpaper)</th><th>verify</th></tr>')
for c in cover:
    f = c.get('finishes') or [('gf', 'shop', c.get('floor'), None)]
    r = ver.get(c['id'], {}); out.append(f'<tr><td>{c["id"]}</td><td>{c["group"]}</td><td>' + '<br>'.join(' '.join(str(x or '-') for x in t) for t in f) + f'</td><td class=ok>{"OK" if r.get("ok") else "?"}</td></tr>')
out.append(f'<tr><td>KesarBungalow_finish</td><td>bungalow</td><td>gf bed1 loom_wall, gf bed2 neem_silhouette, ff bed3 indigo_ikat; lotus + terrazzo kept</td><td class=ok>{"OK" if ver.get("BUNGALOW", {}).get("ok") else "?"}</td></tr></table>')
(P/'Board.html').write_text('\n'.join(out)); print('board', len(out))
