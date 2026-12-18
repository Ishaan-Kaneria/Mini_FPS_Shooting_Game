"""One page about an unattended Kesar run on the Studio: night_report.py <before folder of Build/Kesar> <out.md>. Reads only; says 'missing' for what did not run."""
import json, os, sys, glob
from pathlib import Path
K = Path('Build/Kesar'); B = Path(sys.argv[1]); job = os.environ.get('FPSKIT_JOB', ''); root = os.environ.get('FPSKIT_ROOT', '..'); o = ['# Kesar, unattended run ' + job, '']
p = Path(root) / 'Jobs' / job / 'steps'; o += ['## Steps', '```', p.read_text().strip() if p.exists() else 'missing', '```']
start = Path(root) / 'Jobs' / job / 'started'; t0 = start.stat().st_mtime if start.exists() else 0
for title, f in (('Streets', K / 'kesar-roads.txt'), ('Walk, stairs, doors, collision, streaming, saves', K / 'kesar-walk.txt'), ('Data and placements', K / 'kesar-data.txt'), ('Building geometry', K / 'geometry/now/summary.txt')):
    o += ['', '## ' + title]
    if not f.exists(): o.append('missing'); continue
    if f.stat().st_mtime < t0: o.append('(older than this job: that step did not write it, or an earlier part of the run did)')
    o += ['```', f.read_text(errors='replace').strip(), '```']
def tour(d):
    try: j = json.load(open(Path(d) / 'tour.json')); return {s['name']: s for s in j['spots']}, j.get('errors'), j.get('messages')
    except Exception: return None, None, None
for tier, name in enumerate(('Low', 'Medium', 'High')):
    a, _, _ = tour(B / f'tour-{tier}'); n, e, m = tour(K / f'tour-{tier}'); o += ['', f'## {name}: before > now (draws, thousand triangles, MB; software picture, frame times mean nothing)']
    if not n: o.append('missing'); continue
    for k, s in n.items():
        b = (a or {}).get(k); f = lambda x: f"{x['drawCalls']} / {x['triangles'] / 1000 if x['triangles'] > 5000 else x['triangles']:.0f} / {x['memoryMB']:.0f}"; o.append(f"- {k}: {f(b) if b else '?'} > {f(s)}")
    o.append(f'errors: {e} {m or ""}')
o += ['', '## Pictures'] + [f"- {d}: {len(glob.glob(d + '/*.png'))} pictures, {'finished' if os.path.exists(d + '/tour.json') else 'cut short'}" for d in sorted(glob.glob(str(K / 'tour-*')))]
Path(sys.argv[2]).write_text('\n'.join(o) + '\n'); print('\n'.join(o))
