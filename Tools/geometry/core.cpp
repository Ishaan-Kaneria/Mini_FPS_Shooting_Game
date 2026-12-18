// The heavy half of check_buildings.py: rays, closest points and overlapping faces over plain triangle lists. No engine, no libraries.
// Built on demand by meshes.py: g++ -O3 -march=native -shared -fPIC -pthread core.cpp
#include <algorithm>
#include <atomic>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <mutex>
#include <thread>
#include <vector>
using namespace std;
struct V { double x, y, z; V operator-(const V& o) const { return {x - o.x, y - o.y, z - o.z}; } V operator+(const V& o) const { return {x + o.x, y + o.y, z + o.z}; } V operator*(double k) const { return {x * k, y * k, z * k}; } double operator[](int i) const { return i == 0 ? x : i == 1 ? y : z; } };
static double dot(const V& a, const V& b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
static V cross(const V& a, const V& b) { return {a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x}; }
static V unit(const V& a) { double l = sqrt(dot(a, a)); return l > 0 ? a * (1 / l) : a; }
struct Box { double lo[3] = {1e30, 1e30, 1e30}, hi[3] = {-1e30, -1e30, -1e30}; void add(const V& v) { for (int i = 0; i < 3; i++) { lo[i] = min(lo[i], v[i]); hi[i] = max(hi[i], v[i]); } } void add(const Box& b) { for (int i = 0; i < 3; i++) { lo[i] = min(lo[i], b.lo[i]); hi[i] = max(hi[i], b.hi[i]); } } };
struct Node { Box b; int left, first, count; };
struct Tree { vector<V> p; vector<int> at; vector<Node> n; int size = 0;
  Box boxOf(int t) const { Box b; for (int k = 0; k < 3; k++) b.add(p[3 * t + k]); return b; }
  vector<int> right;
};
static int rightOf(const Tree& t, int i) { return t.right[i]; }
static int build2(Tree& t, int from, int count, vector<V>& mid) {
  int me = (int)t.n.size(); t.n.push_back({}); t.right.push_back(-1); Box b, m; for (int i = from; i < from + count; i++) { b.add(t.boxOf(t.at[i])); m.add(mid[t.at[i]]); }
  t.n[me].b = b; t.n[me].first = from; t.n[me].count = count; t.n[me].left = -1; if (count <= 4) return me;
  int ax = 0; for (int i = 1; i < 3; i++) if (m.hi[i] - m.lo[i] > m.hi[ax] - m.lo[ax]) ax = i;
  int half = count / 2; nth_element(t.at.begin() + from, t.at.begin() + from + half, t.at.begin() + from + count, [&](int a, int c) { return mid[a][ax] < mid[c][ax]; });
  int l = build2(t, from, half, mid), r = build2(t, from + half, count - half, mid); t.n[me].left = l; t.right[me] = r; return me; }
template <class F> static void parallel(long n, F f) { int k = max(1u, thread::hardware_concurrency()); atomic<long> next(0); vector<thread> ts; long step = max(1L, min(512L, n / (k * 4) + 1)); for (int i = 0; i < k; i++) ts.emplace_back([&] { for (;;) { long a = next.fetch_add(step); if (a >= n) return; for (long j = a; j < min(n, a + step); j++) f(j); } }); for (auto& t : ts) t.join(); }
static V closestOn(const V& p, const V& a, const V& b, const V& c) {
  V ab = b - a, ac = c - a, ap = p - a; double d1 = dot(ab, ap), d2 = dot(ac, ap); if (d1 <= 0 && d2 <= 0) return a; V bp = p - b; double d3 = dot(ab, bp), d4 = dot(ac, bp); if (d3 >= 0 && d4 <= d3) return b;
  double vc = d1 * d4 - d3 * d2; if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3)); V cp = p - c; double d5 = dot(ab, cp), d6 = dot(ac, cp); if (d6 >= 0 && d5 <= d6) return c;
  double vb = d5 * d2 - d1 * d6; if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6)); double va = d3 * d6 - d5 * d4; if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
  double k = 1 / (va + vb + vc); return a + ab * (vb * k) + ac * (vc * k); }
extern "C" {
void* tree_new(const double* tri, int n) { auto t = new Tree; t->size = n; t->p.resize(3 * (size_t)n); memcpy((void*)t->p.data(), tri, sizeof(double) * 9 * n); t->at.resize(n); vector<V> mid(n); for (int i = 0; i < n; i++) { t->at[i] = i; mid[i] = (t->p[3 * i] + t->p[3 * i + 1] + t->p[3 * i + 2]) * (1 / 3.0); } if (n) build2(*t, 0, n, mid); return t; }
void tree_free(void* h) { delete (Tree*)h; }
// first hit of each ray, both sides; of a front and a back in one place (3 mm: a cloth, a floor without thickness) the front, which is what a screen shows; id -1 when none. back = 1 when the face looks the other way. Faces of group skip[i] are passed over (skip may be null)
void rays(void* h, long n, const double* o, const double* d, const double* tmax, const int* group, const int* skip, double* t, int* id, int8_t* back) { auto& T = *(Tree*)h;
  parallel(n, [&](long i) { V O{o[3 * i], o[3 * i + 1], o[3 * i + 2]}, D{d[3 * i], d[3 * i + 1], d[3 * i + 2]}; double best = tmax[i], key = 1e300; int at = -1; int8_t bk = 0; double inv[3] = {1 / D.x, 1 / D.y, 1 / D.z}; int st[128], s = 0; if (T.size) st[s++] = 0;
    while (s) { int k = st[--s]; const Node& q = T.n[k]; double a = 0, b = best + .012; bool miss = false; for (int x = 0; x < 3; x++) { double u = (q.b.lo[x] - 1e-9 - O[x]) * inv[x], v = (q.b.hi[x] + 1e-9 - O[x]) * inv[x]; if (u != u || v != v) { if (O[x] < q.b.lo[x] - 1e-9 || O[x] > q.b.hi[x] + 1e-9) miss = true; continue; } if (u > v) swap(u, v); a = max(a, u); b = min(b, v); } if (miss || a > b) continue;
      if (q.left >= 0) { st[s++] = q.left; st[s++] = rightOf(T, k); continue; }
      for (int j = q.first; j < q.first + q.count; j++) { int f = T.at[j]; if (skip && group[f] == skip[i]) continue; const V &A = T.p[3 * f], &B = T.p[3 * f + 1], &C = T.p[3 * f + 2]; V e1 = B - A, e2 = C - A, P = cross(D, e2); double det = dot(e1, P); if (fabs(det) < 1e-14) continue; double iv = 1 / det; V S = O - A; double u = dot(S, P) * iv; if (u < -1e-9 || u > 1 + 1e-9) continue; V Q = cross(S, e1); double v = dot(D, Q) * iv; if (v < -1e-9 || u + v > 1 + 1e-9) continue; double tt = dot(e2, Q) * iv; if (tt <= 1e-7 || tt > best + .012) continue; V N = cross(e1, e2); double slant = .003 * sqrt(dot(N, N)) / fabs(det), kk = tt - (det > 0 ? min(slant, .01) : 0); if (kk < key) { key = kk; best = min(tt, tmax[i]); at = f; bk = det < 0; } } }
    t[i] = best; id[i] = at; back[i] = bk; }); }
// nearest face of another group than own[i], within far
void nearest(void* h, long n, const double* p, const int* group, const int* own, double far_, double* dist, int* id) { auto& T = *(Tree*)h;
  parallel(n, [&](long i) { V P{p[3 * i], p[3 * i + 1], p[3 * i + 2]}; double best = far_ * far_; int at = -1; int st[128], s = 0; if (T.size) st[s++] = 0;
    while (s) { int k = st[--s]; const Node& q = T.n[k]; double d = 0; for (int x = 0; x < 3; x++) { double e = max(max(q.b.lo[x] - P[x], P[x] - q.b.hi[x]), 0.0); d += e * e; } if (d > best) continue; if (q.left >= 0) { st[s++] = q.left; st[s++] = rightOf(T, k); continue; }
      for (int j = q.first; j < q.first + q.count; j++) { int f = T.at[j]; if (group[f] == own[i]) continue; V c = closestOn(P, T.p[3 * f], T.p[3 * f + 1], T.p[3 * f + 2]) - P; double e = dot(c, c); if (e <= best) { best = e; at = f; } } }
    dist[i] = at < 0 ? far_ : sqrt(best); id[i] = at; }); }
// faces looking the same way, in one plane (within gap), covering each other by more than area. set: 0 or 1 per face; pairs with both 1 are left out (they are checked elsewhere)
long overlaps(void* h, const int8_t* set, double gap, double area, long most, int* pi, int* pj, double* pa, double* pc, double* pg) { auto& T = *(Tree*)h; long out = 0; mutex lock; vector<V> N(T.size); vector<double> A(T.size); for (int i = 0; i < T.size; i++) { V c = cross(T.p[3 * i + 1] - T.p[3 * i], T.p[3 * i + 2] - T.p[3 * i]); A[i] = sqrt(dot(c, c)) / 2; N[i] = unit(c); }
  parallel(T.size, [&](long i) { if (A[i] < area) return; Box q; for (int k = 0; k < 3; k++) q.add(T.p[3 * i + k]); for (int x = 0; x < 3; x++) { q.lo[x] -= gap; q.hi[x] += gap; } V n = N[i], u = unit(T.p[3 * i + 1] - T.p[3 * i]), w = cross(n, u), O = T.p[3 * i]; int st[128], s = 0; st[s++] = 0;
    while (s) { int k = st[--s]; const Node& b = T.n[k]; bool miss = false; for (int x = 0; x < 3; x++) if (b.b.lo[x] > q.hi[x] || b.b.hi[x] < q.lo[x]) miss = true; if (miss) continue; if (b.left >= 0) { st[s++] = b.left; st[s++] = rightOf(T, k); continue; }
      for (int jj = b.first; jj < b.first + b.count; jj++) { int j = T.at[jj]; if (j <= i || A[j] < area || (set && set[i] && set[j]) || dot(n, N[j]) < 0.9998) continue;
        struct P2 { double x, y; }; vector<P2> poly; double g0 = 1e9, g1 = -1e9; for (int c = 0; c < 3; c++) { V r = T.p[3 * j + c] - O; poly.push_back({dot(r, u), dot(r, w)}); double g = dot(r, n); g0 = min(g0, g); g1 = max(g1, g); } if (g1 < -gap * 4 || g0 > gap * 4) continue;
        P2 t[3]; for (int c = 0; c < 3; c++) { V r = T.p[3 * i + c] - O; t[c] = {dot(r, u), dot(r, w)}; }
        for (int e = 0; e < 3 && poly.size() > 2; e++) { P2 a = t[e], d = {t[(e + 1) % 3].x - a.x, t[(e + 1) % 3].y - a.y}; vector<P2> o; auto side = [&](const P2& p) { return d.x * (p.y - a.y) - d.y * (p.x - a.x); }; for (size_t c = 0; c < poly.size(); c++) { P2 p = poly[c], r = poly[(c + 1) % poly.size()]; double x = side(p), y = side(r); if (x >= 0) o.push_back(p); if ((x > 0 && y < 0) || (x < 0 && y > 0)) { double k2 = x / (x - y); o.push_back({p.x + (r.x - p.x) * k2, p.y + (r.y - p.y) * k2}); } } poly.swap(o); }
        if (poly.size() < 3) continue;
        double ar = 0, cx = 0, cy = 0; for (size_t c = 0; c < poly.size(); c++) { auto p = poly[c], r = poly[(c + 1) % poly.size()]; double x = p.x * r.y - r.x * p.y; ar += x; cx += (p.x + r.x) * x; cy += (p.y + r.y) * x; } if (fabs(ar) / 2 < area) continue; cx /= 3 * ar; cy /= 3 * ar; V C = O + u * cx + w * cy; double g = fabs(dot(C - T.p[3 * j], N[j])) ; if (g > gap) continue;
        lock_guard<mutex> l(lock); if (out < most) { pi[out] = i; pj[out] = j; pa[out] = fabs(ar) / 2; pc[3 * out] = C.x; pc[3 * out + 1] = C.y; pc[3 * out + 2] = C.z; pg[out] = g; } out++; } } });
  return out; }
}
