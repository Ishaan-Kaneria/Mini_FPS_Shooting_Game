"""Build a self-contained Review.html for a BuildingApproval version folder (images inlined, no external requests).

    python3 Tools/blender/review_page.py BuildingApproval/KesarBungalow_v1

Reads <folder>/review.json:
  {"title": ..., "subtitle": ..., "intro_md": "REPORTS/X.md",
   "galleries": [{"heading": ..., "note": ..., "images": [{"path": ..., "caption": ..., "credit": ...}]}],
   "documents": ["REPORTS/DESIGN_PROPOSAL.md", ...]}
Images are downscaled copies (longest side 1100 px, JPEG) made in memory; sources are never touched.
"""
import base64, html, io, json, re, sys
from pathlib import Path
from PIL import Image

root = Path(sys.argv[1])
cfg = json.loads((root / 'review.json').read_text())


def inline(path, side=1100):
    im = Image.open(root / path).convert('RGB')
    im.thumbnail((side, side), Image.Resampling.LANCZOS)
    buf = io.BytesIO()
    im.save(buf, 'JPEG', quality=80, optimize=True)
    return 'data:image/jpeg;base64,' + base64.b64encode(buf.getvalue()).decode()


def inline_md(s):
    s = html.escape(s)
    s = re.sub(r'\*\*(.+?)\*\*', r'<b>\1</b>', s)
    s = re.sub(r'`(.+?)`', r'<code>\1</code>', s)
    s = re.sub(r'(https?://[^\s)<]+)', r'<a href="\1">\1</a>', s)
    return s


def md(text):
    """A small Markdown subset: headings, paragraphs, bullet and numbered lists, pipe tables, bold, code, links."""
    out, lines, i = [], text.splitlines(), 0
    while i < len(lines):
        ln = lines[i]
        if not ln.strip():
            i += 1; continue
        if ln.startswith('#'):
            n = len(ln) - len(ln.lstrip('#'))
            out.append(f'<h{min(n + 1, 4)}>{inline_md(ln[n:].strip())}</h{min(n + 1, 4)}>'); i += 1; continue
        if ln.startswith('|'):
            rows = []
            while i < len(lines) and lines[i].startswith('|'):
                cells = [c.strip() for c in lines[i].strip().strip('|').split('|')]
                if not all(re.fullmatch(r':?-+:?', c) for c in cells):
                    rows.append(cells)
                i += 1
            t = '<table><thead><tr>' + ''.join(f'<th>{inline_md(c)}</th>' for c in rows[0]) + '</tr></thead><tbody>'
            t += ''.join('<tr>' + ''.join(f'<td>{inline_md(c)}</td>' for c in r) + '</tr>' for r in rows[1:])
            out.append(t + '</tbody></table>'); continue
        m = re.match(r'(\s*)([-*]|\d+\.) ', ln)
        if m:
            tag = 'ol' if m.group(2)[0].isdigit() else 'ul'
            items = []
            while i < len(lines) and re.match(r'\s*([-*]|\d+\.) ', lines[i]):
                item = re.sub(r'^\s*([-*]|\d+\.) ', '', lines[i]); i += 1
                while i < len(lines) and lines[i].startswith('  ') and not re.match(r'\s*([-*]|\d+\.) ', lines[i]):
                    item += ' ' + lines[i].strip(); i += 1
                items.append(f'<li>{inline_md(item)}</li>')
            out.append(f'<{tag}>' + ''.join(items) + f'</{tag}>'); continue
        para = [ln.strip()]; i += 1
        while i < len(lines) and lines[i].strip() and not re.match(r'(#|\||\s*([-*]|\d+\.) )', lines[i]):
            para.append(lines[i].strip()); i += 1
        out.append('<p>' + inline_md(' '.join(para)) + '</p>')
    return '\n'.join(out)


css = """*{box-sizing:border-box}body{margin:0 auto;max-width:1280px;padding:3vw 4vw;background:#f6f3eb;color:#1d3735;
font:16px/1.55 system-ui,sans-serif}h1{font:600 clamp(30px,4vw,52px)/1.1 Georgia,serif;margin:.2em 0}
h2{font:600 28px Georgia,serif;margin:1.6em 0 .4em;border-top:1px solid #c3c2b4;padding-top:.8em}h3{font-size:19px;margin:1.3em 0 .3em}
h4{font-size:16px}.sub{color:#88532d;font:700 12px system-ui;letter-spacing:.14em;text-transform:uppercase}
.grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(360px,1fr));gap:18px}figure{margin:0;background:#fffdf7;
padding:8px;border:1px solid #e2ddcf}figure img{width:100%;display:block;cursor:zoom-in}figcaption{font-size:13px;margin-top:6px}
.credit{color:#7b6f5c;font-size:12px}.wide figure img{max-height:none}table{border-collapse:collapse;width:100%;font-size:14px;
margin:.6em 0;background:#fffdf7}th,td{border:1px solid #d8d2c2;padding:5px 8px;text-align:left;vertical-align:top}
th{background:#ece6d6}code{background:#ece6d6;padding:0 4px;border-radius:3px;font-size:.92em}a{color:#2f6a61}
.note{color:#5f574a;max-width:90ch}.box{background:#fff7e6;border-left:4px solid #b4582f;padding:10px 16px;margin:14px 0}
#zoom{position:fixed;inset:0;background:rgba(20,20,18,.92);display:none;align-items:center;justify-content:center;z-index:9}
#zoom img{max-width:96vw;max-height:94vh}"""

parts = [f'<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">'
         f'<title>{html.escape(cfg["title"])}</title><style>{css}</style></head><body>',
         f'<div class="sub">{html.escape(cfg.get("kicker", "Building approval"))}</div><h1>{html.escape(cfg["title"])}</h1>',
         f'<p class="note">{inline_md(cfg.get("subtitle", ""))}</p>']
if cfg.get('banner'):
    parts.append(f'<div class="box">{inline_md(cfg["banner"])}</div>')
for g in cfg['galleries']:
    parts.append(f'<h2>{html.escape(g["heading"])}</h2>')
    if g.get('note'):
        parts.append(f'<p class="note">{inline_md(g["note"])}</p>')
    parts.append(f'<div class="grid{" wide" if g.get("wide") else ""}">')
    for im in g['images']:
        cap = inline_md(im.get('caption', ''))
        cred = f'<div class="credit">{inline_md(im["credit"])}</div>' if im.get('credit') else ''
        parts.append(f'<figure><img loading="lazy" src="{inline(im["path"], g.get("side", 1100))}" alt="{html.escape(im.get("caption", ""))}">'
                     f'<figcaption>{cap}{cred}</figcaption></figure>')
    parts.append('</div>')
for doc in cfg.get('documents', []):
    parts.append(md((root / doc).read_text()))
parts.append('<div id="zoom" onclick="this.style.display=\'none\'"><img></div><script>'
             'document.querySelectorAll("figure img").forEach(i=>i.onclick=()=>{const z=document.getElementById("zoom");'
             'z.querySelector("img").src=i.src;z.style.display="flex"});</script></body></html>')
(root / 'Review.html').write_text('\n'.join(parts))
print('Review.html', round((root / 'Review.html').stat().st_size / 1e6, 2), 'MB')
