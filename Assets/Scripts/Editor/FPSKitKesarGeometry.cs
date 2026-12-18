#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using P = FPSKit.EditorTools.WorldGenPlacements;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Repairs every Kesar building gets while it is copied out of the approved street, the same rules for all designs and none by name:
    /// walls drawn to the plot's line keep their layers in order, what belongs to a balcony is drawn with the outside, two surfaces in one
    /// plane become one, a stain has its wall behind it, and a thin or hollow thing has a back where a player can see it.
    /// Nothing is moved by a fixed offset and nothing that can be seen is taken away. Checked by Tools/geometry/check_buildings.py.
    /// </summary>
    public static partial class FPSKitFp1Buildings
    {
        // ---------------------------------------------------------------- rays over a list of faces

        /// <summary>Rays and neighbours over a list of faces, both sides, on all cores (the physics engine welds and drops faces, this does not).</summary>
        sealed class FaceTree
        {
            public readonly Vector3[] a, b, c, n; public readonly float[] area; readonly int[] at; readonly List<(Vector3 lo, Vector3 hi, int left, int right, int first, int count)> nodes = new List<(Vector3, Vector3, int, int, int, int)>();
            public int Count => a.Length;
            public FaceTree(Geo g)
            {
                int k = g.Count; a = new Vector3[k]; b = new Vector3[k]; c = new Vector3[k]; n = new Vector3[k]; area = new float[k]; at = Enumerable.Range(0, k).ToArray(); var mid = new Vector3[k];
                for (int i = 0; i < k; i++) { a[i] = g[i].a.p; b[i] = g[i].b.p; c[i] = g[i].c.p; var x = Vector3.Cross(b[i] - a[i], c[i] - a[i]); area[i] = x.magnitude / 2; n[i] = area[i] > 0 ? x / (2 * area[i]) : Vector3.up; mid[i] = (a[i] + b[i] + c[i]) / 3; }
                if (k > 0) Make(0, k, mid);
            }
            int Make(int from, int count, Vector3[] mid)
            {
                int me = nodes.Count; nodes.Add(default); Vector3 lo = Vector3.one * 1e9f, hi = -lo, ml = lo, mh = hi; for (int i = from; i < from + count; i++) { int t = at[i]; lo = Vector3.Min(lo, Vector3.Min(a[t], Vector3.Min(b[t], c[t]))); hi = Vector3.Max(hi, Vector3.Max(a[t], Vector3.Max(b[t], c[t]))); ml = Vector3.Min(ml, mid[t]); mh = Vector3.Max(mh, mid[t]); }
                if (count <= 4) { nodes[me] = (lo, hi, -1, -1, from, count); return me; } var s = mh - ml; int ax = s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2; Array.Sort(at, from, count, Comparer<int>.Create((x, y) => { int q = mid[x][ax].CompareTo(mid[y][ax]); return q != 0 ? q : x.CompareTo(y); }));
                int l = Make(from, count / 2, mid), r = Make(from + count / 2, count - count / 2, mid); nodes[me] = (lo, hi, l, r, 0, 0); return me;
            }
            /// <summary>The first face on the way, or -1. back: it is seen from behind.</summary>
            public int Hit(Vector3 o, Vector3 d, float far, out float t, out bool back)
            {
                t = far; back = false; int best = -1; if (Count == 0) return -1; Span<int> st = stackalloc int[96]; int s = 0; st[s++] = 0; float ix = 1 / (Mathf.Abs(d.x) < 1e-9f ? 1e-9f : d.x), iy = 1 / (Mathf.Abs(d.y) < 1e-9f ? 1e-9f : d.y), iz = 1 / (Mathf.Abs(d.z) < 1e-9f ? 1e-9f : d.z);
                while (s > 0)
                {
                    var q = nodes[st[--s]]; float x0 = (q.lo.x - 1e-5f - o.x) * ix, x1 = (q.hi.x + 1e-5f - o.x) * ix, y0 = (q.lo.y - 1e-5f - o.y) * iy, y1 = (q.hi.y + 1e-5f - o.y) * iy, z0 = (q.lo.z - 1e-5f - o.z) * iz, z1 = (q.hi.z + 1e-5f - o.z) * iz;
                    float enter = Math.Max(Math.Max(Math.Min(x0, x1), Math.Min(y0, y1)), Math.Max(Math.Min(z0, z1), 0)), leave = Math.Min(Math.Min(Math.Max(x0, x1), Math.Max(y0, y1)), Math.Min(Math.Max(z0, z1), t)); if (enter > leave) continue;
                    if (q.left >= 0) { st[s++] = q.left; st[s++] = q.right; continue; }
                    for (int i = q.first; i < q.first + q.count; i++)
                    {
                        int f = at[i]; Vector3 e1 = b[f] - a[f], e2 = c[f] - a[f], p = Vector3.Cross(d, e2); float det = Vector3.Dot(e1, p); if (Math.Abs(det) < 1e-12f) continue; float inv = 1 / det; var r = o - a[f]; float u = Vector3.Dot(r, p) * inv; if (u < -1e-6f || u > 1.000001f) continue; var w = Vector3.Cross(r, e1); float v = Vector3.Dot(d, w) * inv; if (v < -1e-6f || u + v > 1.000001f) continue; float h = Vector3.Dot(e2, w) * inv;
                        if (h > 1e-6f && h < t) { t = h; best = f; back = det < 0; }
                    }
                }
                return best;
            }
            /// <summary>Whether a face turned to the looker lies within far, whatever backs are before it.</summary>
            public bool Front(Vector3 o, Vector3 d, float far)
            {
                var st = new Stack<int>(); if (Count > 0) st.Push(0); var e = o + d * far; var lo = Vector3.Min(o, e) - Vector3.one * 1e-4f; var hi = Vector3.Max(o, e) + Vector3.one * 1e-4f;
                while (st.Count > 0)
                {
                    var q = nodes[st.Pop()]; if (q.lo.x > hi.x || q.hi.x < lo.x || q.lo.y > hi.y || q.hi.y < lo.y || q.lo.z > hi.z || q.hi.z < lo.z) continue; if (q.left >= 0) { st.Push(q.left); st.Push(q.right); continue; }
                    for (int k = q.first; k < q.first + q.count; k++) { int f = at[k]; float s = Vector3.Dot(d, n[f]); if (s > -1e-4f) continue; float t = Vector3.Dot(a[f] - o, n[f]) / s; if (t < 0 || t > far) continue; var p = o + d * t; const float In = -1e-7f; if (Vector3.Dot(Vector3.Cross(b[f] - a[f], p - a[f]), n[f]) >= In && Vector3.Dot(Vector3.Cross(c[f] - b[f], p - b[f]), n[f]) >= In && Vector3.Dot(Vector3.Cross(a[f] - c[f], p - c[f]), n[f]) >= In) return true; }
                }
                return false;
            }
            public void Near(int i, float gap, List<int> into)
            {
                Near(Vector3.Min(a[i], Vector3.Min(b[i], c[i])), Vector3.Max(a[i], Vector3.Max(b[i], c[i])), gap, into);
            }
            public void Near(FaceTree one, float gap, List<int> into) => Near(Vector3.Min(one.a[0], Vector3.Min(one.b[0], one.c[0])), Vector3.Max(one.a[0], Vector3.Max(one.b[0], one.c[0])), gap, into);
            void Near(Vector3 lo, Vector3 hi, float gap, List<int> into)
            {
                into.Clear(); lo -= Vector3.one * gap; hi += Vector3.one * gap; var st = new Stack<int>(); st.Push(0);
                while (st.Count > 0) { var q = nodes[st.Pop()]; if (q.lo.x > hi.x || q.hi.x < lo.x || q.lo.y > hi.y || q.hi.y < lo.y || q.lo.z > hi.z || q.hi.z < lo.z) continue; if (q.left >= 0) { st.Push(q.left); st.Push(q.right); continue; } for (int k = q.first; k < q.first + q.count; k++) into.Add(at[k]); }
            }
            /// <summary>Whether a place on a surface can be looked at: a fair share of the directions off it are free, not blocked at once and not inside a closed body.</summary>
            public bool Seen(Vector3 p, Vector3 m)
            {
                var o = p + m * 0.0012f; int free = 0, all = 0; foreach (var x in Round40) { float k = Vector3.Dot(x, m); if (Math.Abs(k) <= 0.2f) continue; all++; int f = Hit(o, k > 0 ? x : -x, 80, out float t, out bool bk); if (f < 0 || !bk && t > 0.03f) free++; } return free > 0.2f * all;
            }
        }
        /// <summary>The plan file (rooms, levels, routes) of a design's approved model.</summary>
        internal static string PlanOf(string design) { var c = P.LoadContracts().ByDesign[design]; string m = SetModel(c); return m == "Patel_Refined" ? "D_ShopHouse_kirana_b" : m; }
        static readonly Vector3[] Round40 = Round(40);
        static Vector3[] Round(int n) => Enumerable.Range(0, n).Select(i => { float y = 1 - 2 * (i + 0.5f) / n, a = Mathf.PI * (1 + Mathf.Sqrt(5)) * (i + 0.5f), r = Mathf.Sqrt(1 - y * y); return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }).ToArray();

        static bool IsStain(Material m) => m.name.Contains("Decal");
        static bool Opaque(Source22 s, in Tri3 t) => !IsStain(s.mats[t.mat]) && !IsGlass(s.mats[t.mat]);

        /// <summary>All repairs of one building, once, before any type or distance version is made from it.</summary>
        static string Repair(Source22 s, P.Contract c, List<StreetSetScene.Route> routes)
        {
            var line = ToPlot(s, c) + "; " + OwnGround(s, c); int open = OpenAirOut(s);
            var all = new[] { s.outside, s.things, s.inside }; int one = OnePlane(s, all, 2), ends = WallEnds(s, all); var stains = StainsToTheirWall(s, all); var street = StainsToTheirWall(s, new[] { s.lod1 }); StainsToTheirWall(s, new[] { s.lod2 }); int near = OnePlane(s, new[] { s.lod1 }, 1), far = OnePlane(s, new[] { s.lod2 }, 1);
            // a back for what a player can look into or behind, from everywhere a player can stand
            var rest = new Geo(); foreach (var l in s.leaves) { var m = Pose(s, l, !l.startsShut); foreach (var t0 in l.geo) { var t = t0; t.a.p = m.MultiplyPoint3x4(t.a.p); t.b.p = m.MultiplyPoint3x4(t.b.p); t.c.p = m.MultiplyPoint3x4(t.c.p); rest.Add(t); } }
            int backs = Backs(s, all, rest, Eyes(s, c, routes), null, (float)-c.plotY0);
            return $"{line}; {open} faces of balconies and galleries drawn with the outside; stains: {stains.moved} moved to their wall's part, {stains.cut} ended where their wall ends, {stains.gone} with no wall behind them left out (distance version {street.cut} and {street.gone}); surfaces in one plane resolved at {one} places ({near} and {far} in the distance versions); {ends} open wall ends closed; {backs} faces given a back";
        }

        // ---------------------------------------------------------------- 1. the plot's line

        /// <summary>
        /// The skin past the plot's sides and back (walls stand 11.5 cm over it) is drawn to the plot's line, so two neighbours' shared wall never
        /// flickers. The whole skin moves by the wall's own distance: a floor band 3 mm behind the wall stays 3 mm behind it, a stain 4 mm in front
        /// stays in front. What lies deeper, between the line and the wall, keeps its order just behind the wall.
        /// </summary>
        static string ToPlot(Source22 s, P.Contract c)
        {
            const float Most = 0.2f, Skin = 0.02f; var says = new List<string>();
            foreach (var (name, ax, line, sign) in new[] { ("left", 0, (float)-c.plotX1, -1f), ("right", 0, (float)-c.plotX0, 1f), ("back", 2, (float)-c.plotY1, -1f) })
            {
                var by = new Dictionary<int, float>(); foreach (var t in s.outside) { var n = Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p); float area = n.magnitude / 2; if (area < 1e-6f || n[ax] * sign / (2 * area) < 0.99f || !Opaque(s, t)) continue; float d = (t.a.p[ax] - line) * sign; if (d > 0.0005f && d < Most) { int k = Mathf.RoundToInt(d * 1000); by[k] = by.TryGetValue(k, out var v) ? v + area : area; } }
                if (by.Count == 0) continue; var top = by.OrderByDescending(k => k.Value).ThenBy(k => k.Key).First(); if (top.Value < 1.5f) continue; float wall = 0, sum = 0; foreach (var t in s.outside) { var n = Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p); float area = n.magnitude / 2, d = (t.a.p[ax] - line) * sign; if (area > 1e-6f && n[ax] * sign / (2 * area) > 0.99f && Mathf.Abs(d - top.Key / 1000f) < 0.0007f) { wall += d * area; sum += area; } } wall /= sum;
                float F(float at) { float d = (at - line) * sign; if (d <= 0.0005f || d >= Most) return at; float to = d >= wall - Skin ? d - wall : -0.04f + 0.02f * d / (wall - Skin); if (Mathf.Abs(to) < 2e-4f) to = 0; return line + to * sign; }
                foreach (var g in new[] { s.outside, s.things, s.inside, s.lod1, s.lod2 }) for (int i = 0; i < g.Count; i++) { var t = g[i]; t.a.p[ax] = F(t.a.p[ax]); t.b.p[ax] = F(t.b.p[ax]); t.c.p[ax] = F(t.c.p[ax]); g[i] = t; }
                says.Add($"{name} {wall * 1000:F0} mm");
            }
            foreach (var g in new[] { s.outside, s.things, s.inside, s.lod1, s.lod2 }) g.RemoveAll(t => Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p).sqrMagnitude <= 1e-12f);
            // a face pressed to the line, and one that came lit from behind, takes the light of the way it looks
            foreach (var g in new[] { s.outside, s.things, s.inside, s.lod1, s.lod2 }) for (int i = 0; i < g.Count; i++) { var t = g[i]; var n = Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p).normalized; if (Vector3.Dot(n, t.a.n + t.b.n + t.c.n) >= 0) continue; t.a.n = t.b.n = t.c.n = n; g[i] = t; }
            return "walls drawn to the plot's line: " + (says.Count > 0 ? string.Join(", ", says) : "none past it");
        }

        /// <summary>
        /// Outside its plot the town has its own streets. The test street's pavement and back-lane slabs came along with each building and lay in
        /// the real ones, and in the neighbour's: what lies flat on the ground wholly outside the plot is left out. That takes the yellow tactile
        /// strips before the doors too: they sank into sloping footways, and tactile paving belongs to crossings and ramps only (his road brief,
        /// 2026-12-17). What else lies on the ground ends at the plot's own width.
        /// </summary>
        static string OwnGround(Source22 s, P.Contract c)
        {
            float x0 = (float)-c.plotX1, x1 = (float)-c.plotX0, z0 = (float)-c.plotY1, z1 = (float)-c.plotY0; int slabs = 0, ends = 0; float gone = 0;
            foreach (var g in new[] { s.outside, s.things, s.inside, s.lod1, s.lod2 })
            {
                bool Low(Vector3 p) => p.y > -0.06f && p.y < 0.05f; bool Beyond(in Tri3 t) { var lo = Vector3.Min(t.a.p, Vector3.Min(t.b.p, t.c.p)); var hi = Vector3.Max(t.a.p, Vector3.Max(t.b.p, t.c.p)); return lo.x > x1 - 1e-3f || hi.x < x0 + 1e-3f || lo.z > z1 - 1e-3f || hi.z < z0 + 1e-3f; }
                // the strip before a door lies on the town's street, and a yard's path on its ground, not in it: 6 mm, its own thickness
                static Tri3 Proud(Tri3 t) { if (Math.Abs(Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p).normalized.y) < 0.99f) return t; t.a.p.y += 0.006f; t.b.p.y += 0.006f; t.c.p.y += 0.006f; return t; }
                var o = new Geo(); foreach (var t in g)
                {
                    if (!Low(t.a.p) || !Low(t.b.p) || !Low(t.c.p)) { o.Add(t); continue; } var n = Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p);
                    if (Beyond(t)) { slabs++; gone += n.magnitude / 2; continue; }
                    if (Math.Min(t.a.p.x, Math.Min(t.b.p.x, t.c.p.x)) > x0 - 0.05f && Math.Max(t.a.p.x, Math.Max(t.b.p.x, t.c.p.x)) < x1 + 0.05f) { o.Add(Beyond(t) || n.y > 0 && Math.Abs(t.a.p.y) < 0.002f && Math.Abs(t.b.p.y) < 0.002f && Math.Abs(t.c.p.y) < 0.002f ? Proud(t) : t); continue; }
                    var p = new List<Vector3> { t.a.p, t.b.p, t.c.p }; foreach (var (at, sign) in new[] { (x0, 1f), (x1, -1f) }) { var q = new List<Vector3>(); for (int i = 0; i < p.Count; i++) { var a = p[i]; var b = p[(i + 1) % p.Count]; float u = (a.x - at) * sign, v = (b.x - at) * sign; if (u >= 0) q.Add(a); if (u > 0 && v < 0 || u < 0 && v > 0) q.Add(a + (b - a) * (u / (u - v))); } p = q; }
                    ends++; for (int i = 1; i + 1 < p.Count; i++) o.Add(Proud(new Tri3 { a = Mixed(t, p[0]), b = Mixed(t, p[i]), c = Mixed(t, p[i + 1]), mat = t.mat }));
                }
                g.Clear(); g.AddRange(o);
            }
            return $"{slabs} faces on the street outside the plot left out ({gone:F0} m2 over all versions), {ends} faces on the ground ended at its width";
        }

        // ---------------------------------------------------------------- 2. balconies, galleries and yards belong to the outside

        static readonly string[] SeenFromStreet = { "covered", "terrace", "court", "garden", "paving" };
        /// <summary>The faces that look into a balcony, gallery or yard were stored with the rooms behind it: from the street its ceiling was missing while the rooms were put away.</summary>
        static int OpenAirOut(Source22 s)
        {
            var boxes = new List<Bounds>(); foreach (var r in s.rooms.Where(r => r.level != "site" && SeenFromStreet.Contains(r.kind))) { float next = s.levels.Where(l => l > r.z + 0.1f).DefaultIfEmpty(r.z + 3.2f).Min(); var b = new Bounds(); b.SetMinMax(new Vector3(-r.rect[2], r.z - 0.02f, -r.rect[3]), new Vector3(-r.rect[0], next, -r.rect[1])); boxes.Add(b); }
            int n = 0; s.inside.RemoveAll(t => { var m = Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p).normalized; var p = (t.a.p + t.b.p + t.c.p) / 3 + m * 0.2f; if (!boxes.Any(b => b.Contains(p))) return false; s.outside.Add(t); n++; return true; }); return n;
        }

        // ---------------------------------------------------------------- 3. stains

        /// <summary>
        /// A stain ends where its wall ends, and is drawn with the part its wall is in, so it never hangs in the air: past an edge, over an opening,
        /// or when the rooms are put away. A stain wholly held by its own part is left as it is; another is cut along the faces behind it.
        /// </summary>
        static (int cut, int moved, int gone) StainsToTheirWall(Source22 s, Geo[] parts)
        {
            var walls = new Geo(); var part = new List<int>(); for (int q = 0; q < parts.Length; q++) foreach (var t in parts[q]) if (Opaque(s, t)) { walls.Add(t); part.Add(q); } int cut = 0, moved = 0, gone = 0; if (walls.Count == 0) return (0, 0, 0); var f = new FaceTree(walls); var add = parts.Select(_ => new Geo()).ToArray(); var near = new List<int>();
            for (int q = 0; q < parts.Length; q++)
            {
                var keep = new Geo(); foreach (var t in parts[q])
                {
                    if (!IsStain(s.mats[t.mat])) { keep.Add(t); continue; } var x = Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p); float whole = x.magnitude / 2; if (whole < 1e-7f) continue; var n = x / (2 * whole); var u = (t.b.p - t.a.p).normalized; var w = Vector3.Cross(n, u); var o = t.a.p; Vector2 To(Vector3 p) { p -= o; return new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w)); }
                    var me = new FaceTree(new Geo { t }); f.Near(me, 0.012f, near); near.RemoveAll(j => { float d = Vector3.Dot(o - f.a[j], n); return Vector3.Dot(n, f.n[j]) < 0.995f || d < -0.0005f || d > 0.012f; }); near.Sort((i, j) => { int r = (part[i] == q ? 0 : 1).CompareTo(part[j] == q ? 0 : 1); return r != 0 ? r : i.CompareTo(j); });
                    var left = new List<List<Vector2>> { new List<Vector2> { To(t.a.p), To(t.b.p), To(t.c.p) } }; var got = new List<(int part, List<Vector2> p)>(); float own = 0, held = 0;
                    foreach (int j in near)
                    {
                        var e3 = new[] { To(f.a[j]), To(f.b[j]), To(f.c[j]) }; var next = new List<List<Vector2>>(); foreach (var p0 in left) { var p = p0; var off = new List<List<Vector2>>(); for (int e = 0; e < 3 && p.Count > 2; e++) { var y = Half(p, e3[e], e3[(e + 1) % 3], false); if (y.Count > 2 && Area(y) > 1e-7f) off.Add(y); p = Half(p, e3[e], e3[(e + 1) % 3], true); } if (p.Count > 2 && Area(p) > 1e-7f) { got.Add((part[j], p)); held += Area(p); if (part[j] == q) own += Area(p); next.AddRange(off); } else next.Add(p0); } left = next; if (left.Count == 0) break;
                    }
                    if (own > 0.985f * whole) { keep.Add(t); continue; } if (held < 0.02f * whole) { gone++; continue; } bool one = held > 0.985f * whole && got.All(g => g.part == got[0].part); if (one) { add[got[0].part].Add(t); moved++; continue; }
                    cut++; foreach (var (to, p) in got.GroupBy(g => g.part).SelectMany(g => Joined(g.Select(x => x.p).ToList()).Select(x => (g.Key, x)))) { var v = p.Select(y => Mixed(t, o + u * y.x + w * y.y)).ToList(); for (int k = 1; k + 1 < v.Count; k++) if (Vector3.Cross(v[k].p - v[0].p, v[k + 1].p - v[0].p).magnitude > 2e-7f) (to == q ? keep : add[to]).Add(new Tri3 { a = v[0], b = v[k], c = v[k + 1], mat = t.mat }); }
                }
                parts[q].Clear(); parts[q].AddRange(keep);
            }
            for (int q = 0; q < parts.Length; q++) parts[q].AddRange(add[q]); return (cut, moved, gone);
        }

        // ---------------------------------------------------------------- 4. one plane, one surface

        static bool Alike(in Tri3 x, in Tri3 y, Vector3 at)
        {
            if (x.mat != y.mat || x.a.slice != y.a.slice || x.a.part != y.a.part || Math.Abs(x.a.c.r - y.a.c.r) > 3 || Math.Abs(x.a.c.g - y.a.c.g) > 3 || Math.Abs(x.a.c.b - y.a.c.b) > 3) return false;
            var u = Mixed(x, at).uv - Mixed(y, at).uv; return Math.Abs(u.x - Math.Round(u.x)) < 0.02 && Math.Abs(u.y - Math.Round(u.y)) < 0.02;
        }
        /// <summary>A corner at a place on the face, with its picture and shading carried over.</summary>
        static Vtx Mixed(in Tri3 t, Vector3 p)
        {
            Vector3 e1 = t.b.p - t.a.p, e2 = t.c.p - t.a.p, r = p - t.a.p; double d11 = Vector3.Dot(e1, e1), d12 = Vector3.Dot(e1, e2), d22 = Vector3.Dot(e2, e2), r1 = Vector3.Dot(r, e1), r2 = Vector3.Dot(r, e2), k = d11 * d22 - d12 * d12; if (k < 1e-18) k = 1e-18; float u = (float)((d22 * r1 - d12 * r2) / k), v = (float)((d11 * r2 - d12 * r1) / k);
            var o = t.a; o.p = p; o.uv = t.a.uv + (t.b.uv - t.a.uv) * u + (t.c.uv - t.a.uv) * v; o.n = (t.a.n + (t.b.n - t.a.n) * u + (t.c.n - t.a.n) * v).normalized; return o;
        }
        static List<Vector2> Half(List<Vector2> p, Vector2 a, Vector2 b, bool inside)
        {
            var o = new List<Vector2>(); var d = b - a; float len = d.magnitude; if (len < 1e-7f) return inside ? p : o; float S(Vector2 q) { float x = (d.x * (q.y - a.y) - d.y * (q.x - a.x)) / len; x = inside ? x : -x; return Math.Abs(x) < 2e-5f ? 0 : x; }
            for (int i = 0; i < p.Count; i++) { var q = p[i]; var r = p[(i + 1) % p.Count]; float x = S(q), y = S(r); if (x >= 0) o.Add(q); if (x > 0 && y < 0 || x < 0 && y > 0) o.Add(q + (r - q) * (x / (x - y))); }
            return o;
        }
        /// <summary>What is left of some outlines beside one convex outline (turning the same way).</summary>
        static List<List<Vector2>> Without(List<List<Vector2>> from, List<Vector2> o)
        {
            var next = new List<List<Vector2>>(); foreach (var p0 in from) { var p = p0; var got = new List<List<Vector2>>(); for (int e = 0; e < o.Count && p.Count > 2; e++) { var off = Half(p, o[e], o[(e + 1) % o.Count], false); if (off.Count > 2 && Area(off) > 2e-6f) got.Add(off); p = Half(p, o[e], o[(e + 1) % o.Count], true); } if (p.Count > 2 && Area(p) > 2e-6f) next.AddRange(got); else next.Add(p0); } return next;
        }
        static float Area(List<Vector2> p) { float s = 0; for (int i = 0; i < p.Count; i++) { var a = p[i]; var b = p[(i + 1) % p.Count]; s += a.x * b.y - b.x * a.y; } return s / 2; }
        static double Area2(List<Vector2> p) { double s = 0; for (int i = 0; i < p.Count; i++) { var a = p[i]; var b = p[(i + 1) % p.Count]; s += (double)a.x * b.y - (double)b.x * a.y; } return s / 2; }

        /// <summary>The convex outline round some points, turning left like the faces (corners in a straight line dropped).</summary>
        static List<Vector2> Hull(IEnumerable<Vector2> pts)
        {
            var p = pts.Distinct().OrderBy(q => q.x).ThenBy(q => q.y).ToList(); if (p.Count < 3) return p; var h = new List<Vector2>();
            static double Cr(Vector2 o, Vector2 a, Vector2 b) => ((double)a.x - o.x) * ((double)b.y - o.y) - ((double)a.y - o.y) * ((double)b.x - o.x);
            foreach (var q in p) { while (h.Count >= 2 && Cr(h[h.Count - 2], h[h.Count - 1], q) <= 1e-9) h.RemoveAt(h.Count - 1); h.Add(q); }
            int lower = h.Count + 1; for (int i = p.Count - 2; i >= 0; i--) { var q = p[i]; while (h.Count >= lower && Cr(h[h.Count - 2], h[h.Count - 1], q) <= 1e-9) h.RemoveAt(h.Count - 1); h.Add(q); }
            h.RemoveAt(h.Count - 1); return h;
        }

        /// <summary>
        /// Pieces of one face (which never overlap) joined wherever two of them together are exactly one convex piece: the hull of both has
        /// no more area than the two. The same surface over the same place, in fewer triangles; nothing is added or taken away. Cutting a face
        /// along a trim's triangles one after the other split it into slivers (a 9,019-triangle shop front became 15,354), this keeps a cut
        /// face to the triangles its outline needs. A hole of 1e-4 m2 (the smallest cut made) is far over the tolerance, so none is closed.
        /// </summary>
        static List<List<Vector2>> Joined(List<List<Vector2>> parts)
        {
            var p = parts.Where(x => x.Count > 2).Select(x => (poly: x, area: Math.Abs(Area2(x)), lo: x.Aggregate(Vector2.Min), hi: x.Aggregate(Vector2.Max))).ToList();
            for (bool again = true; again;)
            {
                again = false;
                for (int i = 0; i < p.Count; i++)
                    for (int j = i + 1; j < p.Count; j++)
                    {
                        var x = p[i]; var y = p[j]; if (x.lo.x > y.hi.x + 1e-4f || y.lo.x > x.hi.x + 1e-4f || x.lo.y > y.hi.y + 1e-4f || y.lo.y > x.hi.y + 1e-4f) continue;
                        var h = Hull(x.poly.Concat(y.poly)); if (h.Count < 3) continue; double sum = x.area + y.area, ha = Area2(h); if (Math.Abs(ha - sum) > 1e-8 + 1e-6 * sum) continue;
                        p[i] = (h, ha, Vector2.Min(x.lo, y.lo), Vector2.Max(x.hi, y.hi)); p.RemoveAt(j); j = i; again = true;
                    }
            }
            return p.Select(x => x.poly).ToList();
        }

        /// <summary>
        /// Two surfaces that share a plane and look different fight for every pixel. Where a player can see that, the one underneath is cut out
        /// along the other's outline: no face moves, the one on top stays whole. On top is what is drawn at every distance (the outside before the
        /// rooms), then the smaller surface (a trim on a wall, not the wall over its trim). Returns the places resolved.
        /// </summary>
        static int OnePlane(Source22 s, Geo[] parts, int firstIsOutside)
        {
            var all = new Geo(); var part = new List<int>(); for (int q = 0; q < parts.Length; q++) foreach (var t in parts[q]) if (Opaque(s, t)) { all.Add(t); part.Add(q); } if (all.Count == 0) return 0; var f = new FaceTree(all);
            var sums = new Dictionary<(int, int, int, int, int, int, int, int), float>(); (int, int, int, int, int, int, int, int) Key(int i) { var t = all[i]; var n = f.n[i]; return (t.mat, t.a.slice, t.a.c.r << 16 | t.a.c.g << 8 | t.a.c.b, t.a.part, Mathf.RoundToInt(n.x * 20), Mathf.RoundToInt(n.y * 20), Mathf.RoundToInt(n.z * 20), Mathf.RoundToInt(Vector3.Dot(n, t.a.p) * 100)); }
            for (int i = 0; i < all.Count; i++) { var k = Key(i); sums[k] = sums.TryGetValue(k, out var v) ? v + f.area[i] : f.area[i]; } var size = Enumerable.Range(0, all.Count).Select(i => sums[Key(i)]).ToArray();
            bool Over(int i, int j) { int a = part[i] < firstIsOutside ? 0 : 1, b = part[j] < firstIsOutside ? 0 : 1; if (a != b) return a < b; return size[i] != size[j] ? size[i] < size[j] : i < j; }
            var cuts = new List<int>[all.Count]; var found = new int[all.Count];
            Parallel.For(0, all.Count, () => new List<int>(), (i, _, near) =>
            {
                if (f.area[i] < 1e-4f) return near; var n = f.n[i]; var u = (f.b[i] - f.a[i]).normalized; var w = Vector3.Cross(n, u); Vector2 To(Vector3 p) { p -= f.a[i]; return new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w)); } var me = new List<Vector2> { To(f.a[i]), To(f.b[i]), To(f.c[i]) }; f.Near(i, 0.0015f, near); List<int> mine = null;
                foreach (int j in near)
                {
                    if (j == i || f.area[j] < 1e-4f || Vector3.Dot(n, f.n[j]) < 0.9998f || !Over(j, i)) continue; var p = me; var o = new[] { To(f.a[j]), To(f.b[j]), To(f.c[j]) }; for (int e = 0; e < 3 && p.Count > 2; e++) p = Half(p, o[e], o[(e + 1) % 3], true); if (p.Count < 3 || Area(p) < 1e-4f) continue;
                    var m = Vector2.zero; foreach (var q in p) m += q / p.Count; var at = f.a[i] + u * m.x + w * m.y; if (Math.Abs(Vector3.Dot(f.a[j] - at, f.n[j])) > 0.0008f || Alike(all[i], all[j], at) || !f.Seen(at, n)) continue; (mine ??= new List<int>()).Add(j); found[i]++;
                }
                if (mine != null) { mine.Sort(); cuts[i] = mine; } return near;
            }, _ => { });
            var made = new Geo[all.Count]; for (int i = 0; i < all.Count; i++)
            {
                if (cuts[i] == null) continue; var t = all[i]; var n = f.n[i]; var u = (f.b[i] - f.a[i]).normalized; var w = Vector3.Cross(n, u); Vector2 To(Vector3 p) { p -= f.a[i]; return new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w)); } var left = new List<List<Vector2>> { new List<Vector2> { To(f.a[i]), To(f.b[i]), To(f.c[i]) } };
                // cut along whole outlines (a trim's two triangles are one quad), then join what is left
                foreach (var o in Joined(cuts[i].Select(j => new List<Vector2> { To(f.a[j]), To(f.b[j]), To(f.c[j]) }).ToList())) left = Without(left, o);
                left = Joined(left);
                var g = new Geo(); foreach (var p in left) { var v = p.Select(q => Mixed(t, f.a[i] + u * q.x + w * q.y)).ToList(); for (int k = 1; k + 1 < v.Count; k++) { var x = new Tri3 { a = v[0], b = v[k], c = v[k + 1], mat = t.mat }; if (Vector3.Cross(x.b.p - x.a.p, x.c.p - x.a.p).magnitude > 2e-7f) g.Add(x); } } made[i] = g;
            }
            int at2 = 0; for (int q = 0; q < parts.Length; q++) { var o = new Geo(); foreach (var t in parts[q]) { if (!Opaque(s, t)) { o.Add(t); continue; } if (made[at2] != null) o.AddRange(made[at2]); else o.Add(t); at2++; } parts[q].Clear(); parts[q].AddRange(o); }
            return found.Sum();
        }

        /// <summary>
        /// A partition that ends a few centimetres inside the next room (SLT-000003, his picture of 2026-12-17): its thick finish stops in the open,
        /// so one looks into a slot, and the strip round the corner still wears the other room's paint. The slot gets its end face, like the end of
        /// the partition beside it, and a painted strip wears the paint of the wall it stands against.
        /// </summary>
        static int WallEnds(Source22 s, Geo[] parts)
        {
            var all = new Geo(); var from = new List<(int part, int i)>(); for (int q = 0; q < parts.Length; q++) for (int i = 0; i < parts[q].Count; i++) if (Opaque(s, parts[q][i])) { all.Add(parts[q][i]); from.Add((q, i)); } var f = new FaceTree(all); int closed = 0;
            var flat = new Dictionary<(int ax, int sign, int at, int mat, int slice, int colour), List<int>>(); for (int i = 0; i < all.Count; i++) { var n = f.n[i]; int ax = Math.Abs(n.x) > 0.999f ? 0 : Math.Abs(n.z) > 0.999f ? 2 : -1; if (ax < 0) continue; var t = all[i]; var k = (ax, n[ax] > 0 ? 1 : -1, Mathf.RoundToInt(t.a.p[ax] * 1000), t.mat, (int)t.a.slice, t.a.c.r << 16 | t.a.c.g << 8 | t.a.c.b); if (!flat.TryGetValue(k, out var l)) flat[k] = l = new List<int>(); l.Add(i); }
            foreach (var kv in flat.OrderBy(x => x.Key))
            {
                int ax = kv.Key.ax, o = 2 - ax; float Lo(int i, int e) => Math.Min(f.a[i][e], Math.Min(f.b[i][e], f.c[i][e])); float Hi(int i, int e) => Math.Max(f.a[i][e], Math.Max(f.b[i][e], f.c[i][e]));
                var runs = new List<(float lo, float hi, List<int> t)>(); foreach (int i in kv.Value.OrderBy(i => Lo(i, o)).ThenBy(i => i)) { if (runs.Count > 0 && Lo(i, o) < runs[runs.Count - 1].hi + 0.002f) { var r = runs[runs.Count - 1]; r.t.Add(i); runs[runs.Count - 1] = (r.lo, Math.Max(r.hi, Hi(i, o)), r.t); } else runs.Add((Lo(i, o), Hi(i, o), new List<int> { i })); }
                foreach (var r in runs)
                {
                    float wide = r.hi - r.lo, y0 = r.t.Min(i => Lo(i, 1)), y1 = r.t.Max(i => Hi(i, 1)); if (wide < 0.01f || wide > 0.07f || y1 - y0 < 0.5f || r.t.Sum(i => f.area[i]) < 0.9f * wide * (y1 - y0)) continue;
                    var m = Vector3.zero; m[ax] = kv.Key.sign; float plane = f.a[r.t[0]][ax], y = (y0 + y1) / 2;
                    foreach (int side in new[] { -1, 1 })
                    {
                        // open at this end: from within the finish nothing stands between it and the room, and the partition's own end lies in the same line
                        var outward = Vector3.zero; outward[o] = side; float end = side < 0 ? r.lo : r.hi; var mid = new Vector3(0, y, 0); mid[ax] = plane - m[ax] * 0.004f; mid[o] = (r.lo + r.hi) / 2; if (f.Hit(mid, outward, wide / 2 + 0.05f, out _, out _) >= 0) continue;
                        int cap = -1; float deep = 0; for (int k = 1; k <= 100 && cap < 0; k++) { var q = new Vector3(0, y, 0); q[ax] = plane - m[ax] * k * 0.001f; q[o] = end + side * 0.02f; int h = f.Hit(q, -outward, 0.022f, out float t, out bool bk); if (h >= 0 && !bk && Math.Abs(t - 0.02f) < 0.0015f) { cap = h; deep = k * 0.001f; } } if (cap < 0 || deep < 0.005f) continue;
                        // the end face, in the paint of the partition's end
                        var like = all[cap]; Vector3 At(float d, float h) { var q = new Vector3(0, h, 0); q[ax] = plane - m[ax] * d; q[o] = end; return q; } Vtx V(float d, float h) { var v = Mixed(like, At(d, h)); v.n = outward; return v; }
                        var a = V(0, y0); var b = V(deep, y0); var c = V(deep, y1); var e = V(0, y1); bool turn = Vector3.Dot(Vector3.Cross(b.p - a.p, c.p - a.p), outward) < 0; var into = parts[from[r.t[0]].part];
                        into.Add(turn ? new Tri3 { a = a, b = c, c = b, mat = like.mat } : new Tri3 { a = a, b = b, c = c, mat = like.mat }); into.Add(turn ? new Tri3 { a = a, b = e, c = c, mat = like.mat } : new Tri3 { a = a, b = c, c = e, mat = like.mat }); closed++;
                        // the strip, in the paint of the wall it stands against
                        mid[ax] = plane + m[ax] * 0.02f; int wall = f.Hit(mid, -outward, wide / 2 + 0.01f, out _, out bool behind); if (wall < 0 || behind || all[wall].mat != like.mat || all[wall].a.slice != all[r.t[0]].a.slice || all[r.t[0]].mat != like.mat) continue;
                        var paint = all[wall].a.c; foreach (int i in r.t) { var w = from[i]; var t = parts[w.part][w.i]; Vtx P2(Vtx v) { v.c = new Color32(paint.r, paint.g, paint.b, v.c.a); return v; } t.a = P2(t.a); t.b = P2(t.b); t.c = P2(t.c); parts[w.part][w.i] = t; }
                    }
                }
            }
            return closed;
        }

        // ---------------------------------------------------------------- 4b. exact copies

        /// <summary>Where a face lies: its corners to 0.1 mm, in any order, and which way it faces.</summary>
        static string Corners(in Tri3 t)
        {
            var q = new[] { t.a.p, t.b.p, t.c.p }.Select(v => (Mathf.RoundToInt(v.x * 10000), Mathf.RoundToInt(v.y * 10000), Mathf.RoundToInt(v.z * 10000))).OrderBy(x => x).ToArray(); var n = Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p).normalized;
            return $"{q[0]}{q[1]}{q[2]}|{Mathf.RoundToInt(n.x * 100)},{Mathf.RoundToInt(n.y * 100)},{Mathf.RoundToInt(n.z * 100)}";
        }
        /// <summary>Places where the approved model itself has a face twice: those stay as they are (only Ishaan changes his models).</summary>
        static HashSet<string> Twice(IEnumerable<Tri3> src) { var seen = new HashSet<string>(); var two = new HashSet<string>(); foreach (var t in src) if (!seen.Add(Corners(t))) two.Add(Corners(t)); return two; }
        /// <summary>
        /// Whether two faces in the same place look the same at every corner: surface, colour, shine, part, and the same picture. The picture is
        /// the same also when the uvs differ by the same whole number of repeats at every corner (the surfaces tile; Ishaan 2026-12-18 agreed this
        /// for the row-house's front patch).
        /// </summary>
        static bool SameLook(in Tri3 x, in Tri3 y)
        {
            if (x.mat != y.mat) return false; var ys = new[] { y.a, y.b, y.c }; Vector2? shift = null;
            foreach (var v in new[] { x.a, x.b, x.c })
            {
                bool ok = false;
                foreach (var w in ys)
                {
                    if ((v.p - w.p).sqrMagnitude >= 1e-8f || Math.Abs(v.c.r - w.c.r) > 2 || Math.Abs(v.c.g - w.c.g) > 2 || Math.Abs(v.c.b - w.c.b) > 2 || v.c.a != w.c.a || v.slice != w.slice || v.shine != w.shine || v.part != w.part) continue;
                    var d = v.uv - w.uv; var whole = new Vector2(Mathf.Round(d.x), Mathf.Round(d.y));
                    if (Math.Abs(d.x - whole.x) >= 1e-3f || Math.Abs(d.y - whole.y) >= 1e-3f || (shift.HasValue && shift.Value != whole)) continue;
                    shift = whole; ok = true; break;
                }
                if (!ok) return false;
            }
            return true;
        }
        static float Area(in Tri3 t) => Vector3.Cross(t.b.p - t.a.p, t.c.p - t.a.p).magnitude / 2f;
        static float Dark(in Tri3 t) => t.a.c.r * 0.2126f + t.a.c.g * 0.7152f + t.a.c.b * 0.0722f;

        /// <summary>
        /// A face drawn twice in exactly the same place and look, by the repairs (Ishaan 2026-12-18: the exact copies go, FP14_STEP1_REPORT.md):
        /// the second is left out. A sliver under 2 cm2 drawn twice in two colours of one surface keeps only the darker (the band's: his choice
        /// 2026-12-18 for the row-house's stair corner, pink kept over cream), so it cannot flicker. Any other copy that looks different, or one
        /// the approved model already had, stays. kesar_new.drop_exact_copies false keeps every copy (the undo).
        /// </summary>
        static Geo Once(Geo g, HashSet<string> twice, ref int dropped)
        {
            if (!WorldSettings.KesarNew.drop_exact_copies) return g;
            var kept = new Dictionary<string, List<int>>(); var o = new Geo();
            foreach (var t in g)
            {
                var k = Corners(t);
                if (kept.TryGetValue(k, out var l) && !twice.Contains(k))
                {
                    if (l.Any(x => SameLook(o[x], t))) { dropped++; continue; }
                    int sib = -1; if (Area(t) < 2e-4f) foreach (int x in l) if (o[x].mat == t.mat) { sib = x; break; }
                    if (sib >= 0) { if (Dark(t) < Dark(o[sib])) o[sib] = t; dropped++; continue; }
                }
                if (l == null) kept[k] = l = new List<int>(); l.Add(o.Count); o.Add(t);
            }
            return o;
        }

        // ---------------------------------------------------------------- 5. backs

        /// <summary>Everywhere a player can stand and look from: the rooms, the routes and before the house.</summary>
        static List<Vector3> Eyes(Source22 s, P.Contract c, List<StreetSetScene.Route> routes)
        {
            var e = new List<Vector3>(); foreach (var r in s.rooms.Where(r => r.level != "site")) for (float x = -r.rect[2] + 0.4f; x < -r.rect[0] - 0.35f; x += 0.8f) for (float z = -r.rect[3] + 0.4f; z < -r.rect[1] - 0.35f; z += 0.8f) { e.Add(new Vector3(x, r.z + 1.6f, z)); e.Add(new Vector3(x, r.z + 0.7f, z)); }
            foreach (var r in routes) foreach (var p in r.points) e.Add(new Vector3(-p.x, p.z + 1.6f, -p.y)); for (float x = (float)-c.plotX1; x < -c.plotX0 + 0.1; x += 1.5f) { e.Add(new Vector3(x, 1.6f, (float)-c.plotY0 + 2.2f)); e.Add(new Vector3(x, 1.6f, (float)-c.plotY0 + 4.5f)); } return e;
        }
        /// <summary>From the street and the neighbours' roofs, for the versions drawn at a distance.</summary>
        static List<Vector3> StreetEyes(P.Contract c, float roof, params float[] away)
        {
            var e = new List<Vector3>(); float mid = -(float)(c.plotX0 + c.plotX1) / 2; foreach (float m in away) foreach (float x in new[] { -9f, -4, 0, 4, 9 }) foreach (float y in new[] { 1.6f, roof + 1.6f }) e.Add(new Vector3(mid + x, y, (float)-c.plotY0 + m)); foreach (float x in new[] { -5f, 0, 5 }) e.Add(new Vector3(mid + x, roof + 1.6f, (float)-c.plotY1 - 7)); return e;
        }

        /// <summary>
        /// A face a player can see from behind shows nothing there: washing on a line, the inside of a bowl, a shelf whose underside was taken for
        /// hidden. It gets its own back, in its own surface. Only faces actually met by a look from somewhere a player can stand.
        /// </summary>
        static int Backs(Source22 s, Geo[] parts, Geo alsoThere, List<Vector3> eyes, Bounds? aim, float street = 0)
        {
            var all = new Geo(); var from = new List<(int part, int i)>(); for (int q = 0; q < parts.Length; q++) for (int i = 0; i < parts[q].Count; i++) if (Opaque(s, parts[q][i])) { all.Add(parts[q][i]); from.Add((q, i)); } int own = all.Count; foreach (var t in alsoThere) if (Opaque(s, t)) all.Add(t); var f = new FaceTree(all); var hit = new int[all.Count]; var dirs = Round(3000);
            // no floor under the looker and something overhead: the hollow below a stair or behind a wall, where nobody stands
            bool Closed(Vector3 e) => !aim.HasValue && e.z < street && !(f.Hit(e, Vector3.down, 2, out _, out bool under) >= 0 && !under) && f.Hit(e, Vector3.up, 40, out _, out _) >= 0;
            Parallel.ForEach(eyes, e =>
            {
                int behind = 0; float close = 9; foreach (var d in Round40) { if (f.Hit(e, d, 30, out float t, out bool bk) >= 0) { if (bk) behind++; close = Math.Min(close, t); } } if (close < 0.15f || behind > 12 || Closed(e)) return;     // inside a thing, or in the closed space below a stair
                for (int k = 0; k < dirs.Length; k++)
                {
                    var d = dirs[k]; if (aim.HasValue) { var b = aim.Value; d = (b.min + Vector3.Scale(b.size, new Vector3(Part(k, 0.8191725f), Part(k, 0.6710436f), Part(k, 0.5497005f))) - e).normalized; }
                    int i = f.Hit(e, d, 90, out float t, out bool bk); if (i < 0 || i >= own || !bk) continue; float lean = Math.Abs(Vector3.Dot(d, f.n[i])); if (lean > 0.05f && !f.Front(e + d * (t - 0.0015f / lean), d, 0.003f / lean)) System.Threading.Interlocked.Increment(ref hit[i]);
                }
            });
            static float Part(int k, float step) { float x = 0.5f + (k + 1) * step; return x - Mathf.Floor(x); }
            var near = new List<int>(); var add = parts.Select(_ => new Geo()).ToArray(); int n = 0; for (int i = 0; i < own; i++) { if (hit[i] == 0) continue; var t = all[i]; var m = -f.n[i]; var o = f.a[i]; var u = (f.b[i] - o).normalized; var w = Vector3.Cross(m, u); Vector2 To(Vector3 p) { p -= o; return new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w)); }
                // what already looks that way in the same plane (the ceiling under a floor without thickness) stays; the rest gets its back, 2 mm thick, so it never shares a plane with the neighbour's wall on the plot's line.
                // Only the face's real other side is cut out: what covers 90 % of it, or a piece of 5 dm2 or more. The bottoms of the goods standing on a shelf
                // (cans, boxes) lie in the shelf's plane too: the back 2 mm under the shelf hides them as the shelf does, instead of being cut round every one
                // (a shop's shelves went from a few triangles to 4,300). They are not touched.
                var me = new List<Vector2> { To(f.a[i]), To(f.c[i]), To(f.b[i]) }; f.Near(i, 0.0015f, near); var under = new List<(List<Vector2> p, float over)>();
                foreach (int j in near)
                {
                    if (Vector3.Dot(m, f.n[j]) <= 0.9998f || Math.Abs(Vector3.Dot(f.a[j] - o, m)) >= 0.0012f) continue; var p = new List<Vector2> { To(f.a[j]), To(f.b[j]), To(f.c[j]) }; var x = p;
                    for (int e = 0; e < 3 && x.Count > 2; e++) x = Half(x, me[e], me[(e + 1) % 3], true); float ov = x.Count > 2 ? Area(x) : 0; if (ov > 1e-6f) under.Add((p, ov));
                }
                bool other = under.Sum(x => x.over) >= 0.9f * f.area[i]; var left = new List<List<Vector2>> { me }; foreach (var (p, ov) in under) if (left.Count > 0 && (other || ov >= 0.05f)) left = Without(left, p); if (left.Count == 0) continue; left = Joined(left); n++;
                foreach (var p in left) { var v = p.Select(q => { var x = Mixed(t, o + u * q.x + w * q.y); x.p += m * 0.002f; x.n = -x.n; return x; }).ToList(); for (int k = 1; k + 1 < v.Count; k++) if (Vector3.Cross(v[k].p - v[0].p, v[k + 1].p - v[0].p).magnitude > 2e-7f) add[from[i].part].Add(new Tri3 { a = v[0], b = v[k], c = v[k + 1], mat = t.mat }); }
            } for (int q = 0; q < parts.Length; q++) parts[q].AddRange(add[q]); return n;
        }
    }
}
#endif
