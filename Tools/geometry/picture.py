#!/usr/bin/env python3
"""A picture of a type straight from its saved meshes, without Unity or a graphics card: holes (the back of a face) are magenta, the sky is
light blue, faces that fight for one plane are red and yellow.
  python3 Tools/geometry/picture.py OUT.png TYPE VIEW x,y,z tox,toy,toz [fov]     VIEW: full, street, near, beyond, far, collision"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image
sys.path.insert(0, str(Path(__file__).parent))
import check_buildings as B
from meshes import ROOT, Tree
def shot(f, tr, eye, to, fov=70, w=640, h=400, marks=None):
    eye, to = np.array(eye, float), np.array(to, float); z = to - eye; z /= np.linalg.norm(z); x = np.cross(B.UP, z); x /= np.linalg.norm(x); y = np.cross(z, x); k = np.tan(np.radians(fov) / 2); u, v = np.meshgrid((np.arange(w) + .5) / w * 2 - 1, 1 - (np.arange(h) + .5) / h * 2); d = (z + u[..., None] * k * w / h * x + v[..., None] * k * y).reshape(-1, 3); d /= np.linalg.norm(d, axis=1)[:, None]
    t, i, b = tr.rays(np.tile(eye, (len(d), 1)), d, 80.); n, _ = f.geo; c = np.clip(f.c[:, 0, :3], 0, 1) * .85 + .05; s = .45 + .4 * np.clip(n @ np.array([.4, .75, .52]), 0, 1) + .15 * 0; s = s[i] + .15 * np.abs(np.einsum('ij,ij->i', n[i], d)); o = c[i] * s[:, None]; at = eye + d * t[:, None]
    grid = ((np.floor(at * 2 + 1e-4).sum(1) % 2) * .06)[:, None]; o = o - grid
    if marks is not None: m = marks[i]; o = np.where((m > 0)[:, None], np.where((m == 1)[:, None], [.9, .1, .1], [.95, .85, .1]) * (s[:, None]), o)
    o[b] = [1, 0, 1]; o[i < 0] = [.7, .85, 1]; return Image.fromarray((np.clip(o, 0, 1) * 255).astype('u1').reshape(h, w, 3))
def load(key, view='full'):
    mats = {}
    for p in list((ROOT / 'Assets/FPSKit_Generated').glob('*/Materials/*.mat.meta')) + list((ROOT / 'Assets/FPSKit_Generated').glob('*/*.mat.meta')): mats[p.read_text().split('guid: ')[1].split()[0]] = p.name[:-9]
    t = B.Type(ROOT / 'Assets/FPSKit_Generated/Kesar/Designs', key, mats); f = t.full if view == 'full' else t.solid if view == 'collision' else t.views[view]; f = f[np.flatnonzero(np.array(['Decal' not in m and 'Glass' not in m for m in f.mat]))]; return t, f
def fights(f, tr):
    i, j, a, c, g = tr.overlaps(.0006, 2e-4); n, _ = f.geo; ok = B.seen(tr, f, c, n[i]) & ~B.same(f, i, j, c) if len(i) else np.zeros(0, bool); m = np.zeros(len(f), int); m[i[ok]] = 1; m[j[ok]] = 2; return m
if __name__ == '__main__':
    a = sys.argv; t, f = load(a[2], a[3]); tr = Tree(f.p); shot(f, tr, list(map(float, a[4].split(','))), list(map(float, a[5].split(','))), float(a[6]) if len(a) > 6 else 70, marks=fights(f, tr)).save(a[1])
