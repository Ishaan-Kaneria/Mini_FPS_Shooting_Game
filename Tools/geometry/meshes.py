"""Reads Unity's text meshes (.asset) without Unity, and the fast core in core.cpp. Needs numpy and g++ (both are on the Studio)."""
import ctypes, functools, hashlib, os, re, subprocess, tempfile
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
FORMAT = {0: ('<f4', 1), 1: ('<f2', 1), 2: ('u1', 255), 3: ('i1', 127), 4: ('<u2', 65535), 5: ('<i2', 32767)}


class Faces:
    """Loose triangles: p (n,3,3), vertex normals, uv, colour, marks (slice, shine, part) and a material name per face."""
    def __init__(s, p, n=None, uv=None, c=None, k=None, mat=None, src=None):
        m = len(p); s.p = np.asarray(p, float).reshape(m, 3, 3); s.n = n if n is not None else np.zeros((m, 3, 3)); s.uv = uv if uv is not None else np.zeros((m, 3, 2)); s.c = c if c is not None else np.ones((m, 3, 4)); s.k = k if k is not None else np.zeros((m, 3, 3), int)
        s.mat = np.asarray(mat if mat is not None else [''] * m, dtype=object); s.src = np.asarray(src if src is not None else [''] * m, dtype=object)
    def __len__(s): return len(s.p)
    def __getitem__(s, i): return Faces(s.p[i], s.n[i], s.uv[i], s.c[i], s.k[i], s.mat[i], s.src[i])
    @property
    def geo(s):
        x = np.cross(s.p[:, 1] - s.p[:, 0], s.p[:, 2] - s.p[:, 0]); l = np.linalg.norm(x, axis=1); return x / np.maximum(l, 1e-12)[:, None], l / 2
    def moved(s, M): R = M[:3, :3]; return Faces(s.p @ R.T + M[:3, 3], s.n @ R.T, s.uv, s.c, s.k, s.mat, s.src)


def join(l):
    l = [x for x in l if x is not None and len(x)]
    if not l: return Faces(np.zeros((0, 3, 3)))
    return Faces(*[np.concatenate([getattr(x, a) for x in l]) for a in ('p', 'n', 'uv', 'c', 'k', 'mat', 'src')])


def read(path, mats=(), src=''):
    """Every mesh in the file: {file id: (name, Faces)}. Vertex winding is Unity's (clockwise seen from the front), turned here so the normal is the usual right-hand one."""
    out = {}
    for doc in re.split(r'^--- !u!43 &', Path(path).read_text(), flags=re.M)[1:]:
        fid = int(doc[:doc.index('\n')].split()[0]); name = re.search(r'm_Name: ?(.*)', doc).group(1); I = re.search(r'm_IndexBuffer: ?([0-9a-f]*)', doc).group(1); D = re.search(r'_typelessdata: ?([0-9a-f]*)', doc).group(1); N = int(re.search(r'm_VertexCount: (\d+)', doc).group(1))
        if N == 0: out[fid] = (name, Faces(np.zeros((0, 3, 3)))); continue
        wide = int(re.search(r'm_IndexFormat: (\d)', doc).group(1)); ix = np.frombuffer(bytes.fromhex(I), '<u4' if wide else '<u2').astype(int); raw = np.frombuffer(bytes.fromhex(D), 'u1')
        ch = [tuple(map(int, m)) for m in re.findall(r'- stream: (\d+)\s+offset: (\d+)\s+format: (\d+)\s+dimension: (\d+)', doc[doc.index('m_Channels'):])]
        size = {}
        for st, off, f, dim in ch:
            if dim & 15: size[st] = max(size.get(st, 0), off + (dim & 15) * np.dtype(FORMAT[f][0]).itemsize)
        size = {k: (v + 3) // 4 * 4 for k, v in size.items()}; start, at = {}, 0
        for st in sorted(size): at = (at + 15) // 16 * 16; start[st] = at; at += size[st] * N
        def chan(i):
            if i >= len(ch) or not ch[i][3] & 15: return None
            st, off, f, dim = ch[i]; dim &= 15; t, k = FORMAT[f]; w = np.dtype(t).itemsize * dim; b = raw[start[st]:start[st] + size[st] * N].reshape(N, size[st])[:, off:off + w]; return np.frombuffer(b.tobytes(), t).reshape(N, dim).astype(float) / k
        P, No, C, U, K = chan(0), chan(1), chan(3), chan(4), chan(5)
        assert P is not None and at <= len(raw) + 16, f'{path}: cannot read the vertices'
        subs = [tuple(map(int, m)) for m in re.findall(r'firstByte: (\d+)\s+indexCount: (\d+)\s+topology: \d+\s+baseVertex: (\d+)', doc)]; tri, mat = [], []
        for q, (fb, cnt, base) in enumerate(subs): a = fb // (4 if wide else 2); t = ix[a:a + cnt].reshape(-1, 3) + base; tri.append(t); mat += [mats[min(q, len(mats) - 1)] if len(mats) else ''] * len(t)
        t = np.concatenate(tri); ok = lambda a, w, fill: a[t][:, :, :w] if a is not None and a.shape[1] >= w else np.full((len(t), 3, w), float(fill))
        out[fid] = (name, Faces(ok(P, 3, 0), ok(No, 3, 0), ok(U, 2, 0), ok(C, 4, 1), np.rint(ok(K, 3, 0) * 255).astype(int), mat, [src] * len(t)))
    return out


def one(path, mats=(), src=''): return next(iter(read(path, mats, src).values()))[1] if Path(path).exists() else None


@functools.lru_cache(None)
def core():
    src = Path(__file__).with_name('core.cpp'); so = Path(tempfile.gettempdir()) / f'kesar-geometry-{os.getuid()}-{hashlib.sha256(src.read_bytes()).hexdigest()[:12]}.so'
    if not so.exists(): tmp = so.with_suffix(f'.{os.getpid()}'); subprocess.run(['g++', '-O3', '-march=native', '-shared', '-fPIC', '-pthread', '-o', str(tmp), str(src)], check=True); tmp.rename(so)
    L = ctypes.CDLL(str(so)); L.tree_new.restype = ctypes.c_void_p; L.overlaps.restype = ctypes.c_long; return L


def _p(a): return None if a is None else a.ctypes.data_as(ctypes.c_void_p)


class Tree:
    def __init__(s, faces, group=None):
        s.f = np.ascontiguousarray(faces, float).reshape(-1, 3, 3); s.n = len(s.f); s.h = ctypes.c_void_p(core().tree_new(_p(s.f), s.n)); s.g = np.zeros(s.n, np.int32) if group is None else np.ascontiguousarray(group, np.int32); s.two = s.twins()
    def twins(s):
        """Faces that have their own back beside them (the same corners, the other way round): neither side of those is a hole."""
        two = np.zeros(s.n, bool)
        if s.n < 2: return two
        q = np.round(s.f * 2000).astype(np.int64); k = np.sort(q[:, :, 0] * 73856093 ^ q[:, :, 1] * 19349663 ^ q[:, :, 2] * 83492791, 1); m = np.cross(s.f[:, 1] - s.f[:, 0], s.f[:, 2] - s.f[:, 0]); o = np.lexsort((k[:, 2], k[:, 1], k[:, 0])); a, b = o[:-1], o[1:]
        for step in (1, 2, 3):
            a, b = o[:-step], o[step:]
            if len(a) == 0: break
            w = (k[a] == k[b]).all(1) & (np.einsum('ij,ij->i', m[a], m[b]) < 0); two[a[w]] = two[b[w]] = True
        return two
    def __del__(s):
        if getattr(s, 'h', None): core().tree_free(s.h)
    def rays(s, o, d, far=100., skip=None):
        o = np.ascontiguousarray(o, float).reshape(-1, 3); d = np.ascontiguousarray(np.broadcast_to(d, o.shape), float); m = len(o); tm = np.ascontiguousarray(np.broadcast_to(np.asarray(far, float), (m,))); t = np.zeros(m); i = np.zeros(m, np.int32); b = np.zeros(m, np.int8); sk = None if skip is None else np.ascontiguousarray(skip, np.int32)
        core().rays(s.h, ctypes.c_long(m), _p(o), _p(d), _p(tm), _p(s.g), _p(sk), _p(t), _p(i), _p(b)); return t, i, b.astype(bool) & ~s.two[np.maximum(i, 0)]
    def nearest(s, p, own, far=.5):
        p = np.ascontiguousarray(p, float).reshape(-1, 3); own = np.ascontiguousarray(own, np.int32); t = np.zeros(len(p)); i = np.zeros(len(p), np.int32); core().nearest(s.h, ctypes.c_long(len(p)), _p(p), _p(s.g), _p(own), ctypes.c_double(far), _p(t), _p(i)); return t, i
    def overlaps(s, gap=.001, area=1e-4, both=None, most=2000000):
        i = np.zeros(most, np.int32); j = np.zeros(most, np.int32); a = np.zeros(most); c = np.zeros((most, 3)); g = np.zeros(most); st = None if both is None else np.ascontiguousarray(both, np.int8)
        n = min(most, core().overlaps(s.h, _p(st), ctypes.c_double(gap), ctypes.c_double(area), ctypes.c_long(most), _p(i), _p(j), _p(a), _p(c), _p(g))); o = np.lexsort((j[:n], i[:n])); return i[:n][o], j[:n][o], a[:n][o], c[:n][o], g[:n][o]
