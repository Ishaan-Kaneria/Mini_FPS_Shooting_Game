#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Edge-collapse simplifier (quadric error) for one object made of several materials (FP1.1). Corners at one place are one
    /// point, so materials never come apart; a collapse moves a point onto a neighbour and each triangle keeps its own flat
    /// texture mapping and normals. A collapse is refused when it would flip or fold a triangle, or move the surface farther
    /// than the limit. Open edges and borders between materials are held by their own planes.
    /// </summary>
    public static class FPSKitFp1Simplify
    {
        public struct Tri { public int a, b, c, piece, src; public int this[int i] { get => i == 0 ? a : i == 1 ? b : c; set { if (i == 0) a = value; else if (i == 1) b = value; else c = value; } } }

        sealed class Q
        {
            readonly double[] m = new double[10]; public double w;
            public void Plane(Vector3 n, float d, double k) { double a = n.x, b = n.y, c = n.z; m[0] += k * a * a; m[1] += k * a * b; m[2] += k * a * c; m[3] += k * a * d; m[4] += k * b * b; m[5] += k * b * c; m[6] += k * b * d; m[7] += k * c * c; m[8] += k * c * d; m[9] += k * (double)d * d; w += k; }
            public void Add(Q o) { for (int i = 0; i < 10; i++) m[i] += o.m[i]; w += o.w; }
            public double At(Vector3 p) { double x = p.x, y = p.y, z = p.z; return m[0] * x * x + 2 * m[1] * x * y + 2 * m[2] * x * z + 2 * m[3] * x + m[4] * y * y + 2 * m[5] * y * z + 2 * m[6] * y + m[7] * z * z + 2 * m[8] * z + m[9]; }
        }

        /// <summary>Collapses edges cheapest first while the surface moves less than <paramref name="limit"/> metres and more than
        /// <paramref name="keep"/> triangles are left. Returns the triangles left and the largest movement used.</summary>
        public static (List<Tri> tris, float moved) Run(List<Vector3> pts, List<Tri> tris, float limit, int keep)
        {
            var T = tris.ToArray(); var live = new bool[T.Length]; int left = T.Length; for (int i = 0; i < live.Length; i++) live[i] = true;
            var at = new HashSet<int>[pts.Count]; var q = new Q[pts.Count]; for (int i = 0; i < pts.Count; i++) { at[i] = new HashSet<int>(); q[i] = new Q(); }
            Vector3 N(int a, int b, int c) => Vector3.Cross(pts[b] - pts[a], pts[c] - pts[a]);
            var edges = new Dictionary<(int, int), (int n, int t, bool border)>();
            for (int i = 0; i < T.Length; i++)
            {
                var t = T[i]; var n = N(t.a, t.b, t.c); float ar = n.magnitude; for (int k = 0; k < 3; k++) at[t[k]].Add(i);
                for (int k = 0; k < 3; k++) { int u = t[k], v = t[(k + 1) % 3]; var e = u < v ? (u, v) : (v, u); edges[e] = edges.TryGetValue(e, out var x) ? (x.n + 1, i, x.border || T[x.t].piece != t.piece) : (1, i, false); }
                if (ar < 1e-12f) continue; n /= ar; for (int k = 0; k < 3; k++) q[t[k]].Plane(n, -Vector3.Dot(n, pts[t.a]), Math.Max(1e-9, ar));
            }
            foreach (var e in edges.Where(e => e.Value.n == 1 || e.Value.border))   // open edges, and where two materials meet (a painted band on a flat wall)
            {
                var t = T[e.Value.t]; var d = pts[e.Key.Item2] - pts[e.Key.Item1]; var n = Vector3.Cross(N(t.a, t.b, t.c), d); if (n.sqrMagnitude < 1e-20f) continue; n.Normalize();
                float w = d.sqrMagnitude; q[e.Key.Item1].Plane(n, -Vector3.Dot(n, pts[e.Key.Item1]), w); q[e.Key.Item2].Plane(n, -Vector3.Dot(n, pts[e.Key.Item1]), w);
            }
            float Cost(int from, int to) { double w = q[from].w + q[to].w; return w <= 0 ? 0 : (float)Math.Sqrt(Math.Max(0, (q[from].At(pts[to]) + q[to].At(pts[to])) / w)); }
            var heap = new SortedSet<(float c, int u, int v)>(); var stamp = new Dictionary<(int, int), float>();
            void Push(int u, int v) { if (u == v) return; float c = Cost(u, v); if (stamp.TryGetValue((u, v), out var old)) heap.Remove((old, u, v)); stamp[(u, v)] = c; heap.Add((c, u, v)); }
            foreach (var e in edges.Keys) { Push(e.Item1, e.Item2); Push(e.Item2, e.Item1); }
            float moved = 0;
            while (left > keep && heap.Count > 0)
            {
                var (c, u, v) = heap.Min; heap.Remove(heap.Min); stamp.Remove((u, v)); if (c > limit) break; if (at[u].Count == 0 || at[v].Count == 0) continue;
                var gone = at[u].Where(i => at[v].Contains(i)).ToList(); if (gone.Count == 0) continue;
                bool ok = true;
                foreach (int i in at[u])
                {
                    if (gone.Contains(i)) continue; var t = T[i]; var n0 = N(t.a, t.b, t.c); for (int k = 0; k < 3; k++) if (t[k] == u) t[k] = v; var n1 = N(t.a, t.b, t.c);
                    if (n0.sqrMagnitude > 1e-16f && (n1.sqrMagnitude < 1e-16f || Vector3.Dot(n0.normalized, n1.normalized) < 0.5f)) { ok = false; break; }
                }
                if (!ok) continue;
                foreach (int i in gone) { live[i] = false; left--; for (int k = 0; k < 3; k++) at[T[i][k]].Remove(i); }
                foreach (int i in at[u].ToList()) { var t = T[i]; for (int k = 0; k < 3; k++) if (t[k] == u) t[k] = v; T[i] = t; at[v].Add(i); }
                at[u].Clear(); q[v].Add(q[u]); moved = Mathf.Max(moved, c);
                foreach (int w in at[v].SelectMany(i => new[] { T[i].a, T[i].b, T[i].c }).Where(x => x != v).Distinct().ToList()) { Push(v, w); Push(w, v); }
            }
            return (Enumerable.Range(0, T.Length).Where(i => live[i]).Select(i => T[i]).ToList(), moved);
        }
    }
}
#endif
