#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using P = FPSKit.EditorTools.WorldGenPlacements;
using D = FPSKit.EditorTools.FPSKitDPilot;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Stand-ins, second version (his Stop A decisions, 2026-12-15): built from the design's own room plan (the inspection
    /// manifest lists every room, balcony, gallery and terrace per floor), so floors, balconies and openings are where they
    /// are, not where a sampled height happened to fall. Walls stand on the room edges; every outside window and door is a flat
    /// card; floors are lines in the slab's colour; balconies are slabs with a railing. What does not fit the triangle limit is
    /// counted and reported, and street-facing windows and doors are never left out silently (check FB-09).
    /// </summary>
    public static partial class FPSKitFp1Buildings
    {
        [Serializable] class RoomDoc { public string level, id, kind; public float[] rect; public float z0, z1; }
        [Serializable] class RoomsOf { public string key; public List<RoomDoc> rooms = new List<RoomDoc>(); }
        [Serializable] class RoomsDoc { public List<RoomsOf> buildings = new List<RoomsOf>(); }
        static Dictionary<string, List<RoomDoc>> _rooms;
        static List<RoomDoc> Rooms(string model)
        {
            if (_rooms == null)
            {
                _rooms = new Dictionary<string, List<RoomDoc>>();
                foreach (var f in new[] { "manifest.json", "types_extra.json" })
                    foreach (var b in JsonUtility.FromJson<RoomsDoc>(File.ReadAllText(Path.Combine(WorldGenMap.ProjectRoot, "Assets/FPSKit_Generated/Inspection/Source", f))).buildings) _rooms[b.key] = b.rooms;
            }
            return _rooms.TryGetValue(model, out var r) ? r : throw new Exception($"no room plan for {model} in the inspection manifest");
        }

        /// <summary>A ground-floor room's rectangle in layout metres (x0, depth0, x1, depth1): the one named so, else the first whose name starts or ends with it.</summary>
        internal static float[] RoomRect(string model, string name) { var l = Rooms(model).Where(r => r.level == "gf").ToList(); return (l.FirstOrDefault(r => r.id == name) ?? l.FirstOrDefault(r => r.id.StartsWith(name) || r.id.EndsWith(name)))?.rect; }

        /// <summary>A small tree: a three-sided trunk running up into a faceted crown that fills the model's crown box. 3 + 2 x sides triangles, twice the sides more with two rings.</summary>
        static void Tree(D.VC vc, Vector3 foot, Bounds crown, Color bark, Color green, int sides, bool twoRings)
        {
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Color col) { var n = Vector3.Cross(b - a, c - a); if (Vector3.Dot(n, (a + b + c) / 3 - inside) < 0) { (b, c) = (c, b); n = -n; } n.Normalize(); int s = vc.v.Count; vc.v.AddRange(new[] { a, b, c }); for (int k = 0; k < 3; k++) { vc.n.Add(n); vc.c.Add(col); vc.t.Add(s + k); } }
            Vector3 At(float y, float share, int k, int of) { float w = k * 2 * Mathf.PI / of; return new Vector3(crown.center.x + Mathf.Cos(w) * crown.extents.x * share, y, crown.center.z + Mathf.Sin(w) * crown.extents.z * share); }
            var up = crown.center; for (int k = 0; k < 3; k++) { Vector3 P(int q) { float w = q * 2 * Mathf.PI / 3; return foot + new Vector3(Mathf.Cos(w), 0, Mathf.Sin(w)) * 0.2f; } Tri(P(k), P(k + 1), up, Vector3.Lerp(foot, up, 0.3f), bark); }
            Vector3 top = new Vector3(up.x, crown.max.y, up.z), low = new Vector3(up.x, crown.min.y, up.z); float h = crown.size.y, y0 = crown.min.y + h * (twoRings ? 0.28f : 0.42f), y1 = twoRings ? crown.min.y + h * 0.66f : y0, s1 = twoRings ? 0.8f : 1f;
            for (int k = 0; k < sides; k++)
            {
                Tri(At(y1, s1, k, sides), At(y1, s1, k + 1, sides), top, up, green); Tri(At(y0, 1, k, sides), At(y0, 1, k + 1, sides), low, up, green * 0.8f + new Color(0, 0, 0, 0.2f));
                if (twoRings) { Tri(At(y0, 1, k, sides), At(y0, 1, k + 1, sides), At(y1, s1, k, sides), up, green); Tri(At(y0, 1, k + 1, sides), At(y1, s1, k + 1, sides), At(y1, s1, k, sides), up, green); }
            }
        }

        /// <summary>One storey of the plan on a shared grid of room edges.</summary>
        sealed class Level { public float z0, z1; public int[,] s; public bool[,] open; }        // s: 0 nothing, 1 enclosed, 2 open slab (balcony, terrace, arcade), 3 void
        /// <summary>A straight piece of outside wall: fixed coordinate <c>at</c> on its axis, from a to b along the other, yLo to yHi.</summary>
        sealed class Wall { public int k, sign; public bool alongX; public float line, at, a, b, lo, hi; public Color col; public List<Wall> part = new List<Wall>(); }
        sealed class Opening { public string name; public Bounds b; public bool thinX, gate, door, street, seenFromStreet, through, placed; public Vector3 eye; public Color col; }

        /// <summary>One thing to draw: how much it matters (0 = always), and for the near and the far version.</summary>
        sealed class Part { public int prio; public string what; public D.VC vc = new D.VC(); public bool near = true, far = true; }

        sealed class Facades { public D.VC near, far; public Obj label; public int streetOpenings, streetNear, streetFar, otherOpenings, otherNear, otherFar, needNear, needFar, streetSeen; public List<string> left = new List<string>(), leftFar = new List<string>(), missed = new List<string>(); public Dictionary<string, int> spent = new Dictionary<string, int>(); }

        /// <param name="without">Roof parts this copy does not have (WORLD-003 overrides of the map), by name words.</param>
        static Facades Facade(GameObject orig, P.Contract c, int maxNear, int maxFar, bool label, string[] without = null)
        {
            var res = new Facades(); var go = UnityEngine.Object.Instantiate(orig); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var d in go.GetComponentsInChildren<InspectionDoor>(true)) if (d.kind != InspectionDoor.Kind.Seat) d.CloseNow();
            // two leaves of one doorway stand in one line when shut; where the model's poses are the other way round (the police station's front door), its "open" pose is the shut one
            foreach (var g in go.GetComponentsInChildren<InspectionDoor>(true).Where(d => d.name.StartsWith("HINGE_") && (d.name.EndsWith("_L") || d.name.EndsWith("_R"))).GroupBy(d => d.name.Substring(0, d.name.Length - 2)).Where(g => g.Count() == 2))
            { var two = g.Select(d => d.GetComponentsInChildren<MeshRenderer>(true).OrderByDescending(x => x.bounds.size.sqrMagnitude).FirstOrDefault()).ToList(); if (two.Any(x => !x)) continue; bool Facing() { var a = two[0].bounds; var b = two[1].bounds; bool tx = a.size.x < a.size.z; return Mathf.Abs(tx ? a.center.x - b.center.x : a.center.z - b.center.z) > 0.4f; } if (!Facing()) continue; foreach (var d in g) d.OpenNow(); if (Facing()) { foreach (var d in g) d.CloseNow(); continue; }
              // folded back flat against the wall, a leaf's width to each side of the doorway: turned round they meet in it
              var l0 = two[0].bounds; var l1 = two[1].bounds; float gap = (l0.center - l1.center).magnitude, wide = Mathf.Max(l0.size.x, l0.size.z); if (gap > wide * 1.6f) foreach (var d in g) d.transform.Rotate(Vector3.up, 180f, Space.World); }
            foreach (var k in go.GetComponentsInChildren<Collider>(true)) k.enabled = false;
            if (without != null) foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t != go.transform && without.Any(w => t.name.ToLowerInvariant().Contains(w))).ToList()) if (t) UnityEngine.Object.DestroyImmediate(t.gameObject);
            var rs = go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<MeshFilter>()?.sharedMesh).ToList();
            // a shop that trades has its shutter up: the opening is drawn dark, not as a shut shutter
            bool trades = c.design.StartsWith("design.D.") && !c.design.Contains("closed");
            bool Has(MeshRenderer r, params string[] w) => w.Any(x => r.name.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0);
            bool IsOpening(MeshRenderer r) => D.OpeningWords.Any(w => r.name.Contains(w)) && !Has(r, "_cab_", "Finish");
            bool Sheet(MeshRenderer r) => Has(r, "canopy"); float px0 = (float)-c.plotX1, px1 = (float)-c.plotX0, pz0 = (float)-c.plotY1, pz1 = (float)-c.plotY0;
            var shape = rs.Where(r => !IsOpening(r) && !Has(r, "Sunshade", "canopy", "Glass", "Frame") && (D.StructureWords.Any(w => r.name.Contains(w)) || Has(r, "Rail", "Balustrade", "Compound", "Ground"))).Select(r => Read(r, Matrix4x4.identity)).ToList();
            var solid = Solid(shape, out var ix); var avg = new Dictionary<Material, Color>();

            // ---------------------------------------------------------------- the plan
            var rooms = Rooms(c.model); string[] order = { "gf", "ff", "sf", "tf", "roof" }; var names = order.Where(o => rooms.Any(r => r.level == o)).ToList();
            var xs = new SortedSet<float> { -999, 999 }; var zs = new SortedSet<float> { -999, 999 }; float R(float v) => Mathf.Round(v * 100) / 100f;
            foreach (var r in rooms.Where(r => r.level != "site")) { xs.Add(R(-r.rect[0])); xs.Add(R(-r.rect[2])); zs.Add(R(-r.rect[1])); zs.Add(R(-r.rect[3])); }
            var X = xs.ToArray(); var Z = zs.ToArray(); int nx = X.Length - 1, nz = Z.Length - 1; var lv = new List<Level>();
            foreach (var n in names)
            {
                var l = new Level { s = new int[nx, nz], open = new bool[nx, nz] }; var rr = rooms.Where(r => r.level == n).ToList(); l.z0 = rr.Min(r => r.z0); l.z1 = rr.Max(r => r.z1);
                foreach (var r in rr.OrderByDescending(r => Mathf.Abs((r.rect[2] - r.rect[0]) * (r.rect[3] - r.rect[1]))))   // a porch or light well inside a room's outline is drawn over it
                {
                    int s = r.kind == "void" || r.kind == "court" ? 3 : r.kind == "covered" || r.kind == "terrace" || r.kind == "loft" ? 2 : 1;
                    for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) { float x = (X[i] + X[i + 1]) / 2, z = (Z[j] + Z[j + 1]) / 2; if (x > -r.rect[2] && x < -r.rect[0] && z > -r.rect[3] && z < -r.rect[1]) l.s[i, j] = s; }
                }
                var q = new Queue<(int, int)>(); q.Enqueue((0, 0));
                while (q.Count > 0) { var (i, j) = q.Dequeue(); if (i < 0 || j < 0 || i >= nx || j >= nz || l.open[i, j] || l.s[i, j] == 1) continue; l.open[i, j] = true; q.Enqueue((i + 1, j)); q.Enqueue((i - 1, j)); q.Enqueue((i, j + 1)); q.Enqueue((i, j - 1)); }
                lv.Add(l);
            }
            int S(int k, int i, int j) => k < 0 || k >= lv.Count || i < 0 || j < 0 || i >= nx || j >= nz ? 0 : lv[k].s[i, j]; bool Open(int k, int i, int j) => i < 0 || j < 0 || i >= nx || j >= nz || lv[k].open[i, j];
            const float Slab = 0.15f, Out = 0.12f; float Bot(int k) => k == 0 ? 0 : lv[k].z0 - Slab;

            // ---------------------------------------------------------------- looking at the model
            Color? Most(IEnumerable<Color?> l) { var g = l.Where(x => x.HasValue).GroupBy(x => (Color32)x.Value).OrderByDescending(x => x.Count()).FirstOrDefault(); return g == null ? (Color?)null : g.First(); }
            (float at, Color? col, float share) Look(bool alongX, int sign, float line, float a, float b, float y)
            {
                var d = new List<float>(); var cs = new List<Color?>(); int n = 0; var dir = alongX ? new Vector3(0, 0, sign) : new Vector3(sign, 0, 0);
                for (int u = 0; u < 9; u++)
                {
                    float t = Mathf.Lerp(a, b, 0.06f + 0.88f * u / 8f); var p = (alongX ? new Vector3(t, y, line) : new Vector3(line, y, t)) + dir * 0.5f; n++;
                    if (!Physics.Raycast(p, -dir, out var h, 0.85f, 1 << ViewLayer)) continue; d.Add(0.5f - h.distance); var m = ix[h.triangleIndex].p.mat; if (!avg.TryGetValue(m, out var col)) avg[m] = col = Avg(m); cs.Add(col);
                }
                if (d.Count == 0) return (Out, null, 0); d.Sort(); return (d[d.Count / 2], Most(cs), d.Count / (float)n);
            }
            var wallColour = Most(rs.Where(r => r.name.Contains("_Exterior_Walls")).SelectMany(r => r.sharedMaterials.Take(1)).Select(m => (Color?)Avg(m))) ?? new Color(0.75f, 0.68f, 0.58f);

            // every grid edge between an inside test and an outside test, joined into straight runs
            List<(bool alongX, int sign, int line, int from, int to)> Edges(Func<int, int, bool> inside, Func<int, int, bool> outside)
            {
                var l = new List<(bool, int, int, int, int)>();
                foreach (int sign in new[] { -1, 1 })
                {
                    for (int j = 0; j < nz; j++) for (int i = 0; i < nx;) { if (!(inside(i, j) && outside(i, j + sign))) { i++; continue; } int e = i + 1; while (e < nx && inside(e, j) && outside(e, j + sign)) e++; l.Add((true, sign, sign > 0 ? j + 1 : j, i, e)); i = e; }
                    for (int i = 0; i < nx; i++) for (int j = 0; j < nz;) { if (!(inside(i, j) && outside(i + sign, j))) { j++; continue; } int e = j + 1; while (e < nz && inside(i, e) && outside(i + sign, e)) e++; l.Add((false, sign, sign > 0 ? i + 1 : i, j, e)); j = e; }
                }
                return l;
            }
            void Put(D.VC vc, bool alongX, int sign, float at, float a, float b, float lo, float hi, Color col)
            {
                Vector3 V(float t, float y) => alongX ? new Vector3(t, y, at) : new Vector3(at, y, t); Vector3 q0 = V(a, lo), q1 = V(a, hi), q2 = V(b, hi), q3 = V(b, lo);
                if (alongX ? sign < 0 : sign > 0) vc.Quad(q0, q1, q2, q3, col); else vc.Quad(q3, q2, q1, q0, col);
            }
            List<Part> parts = new List<Part>(); Part New(int prio, string what, bool near = true, bool far = true) { var p = new Part { prio = prio, what = what, near = near, far = far }; parts.Add(p); return p; }

            // ---------------------------------------------------------------- walls, storey by storey, then joined upwards
            var walls = new List<Wall>();
            for (int k = 0; k < lv.Count; k++)
                foreach (var (ax, sign, line, f, t) in Edges((i, j) => S(k, i, j) == 1, (i, j) => S(k, i, j) != 1 && Open(k, i, j)))
                {
                    var ends = ax ? X : Z; float lc = ax ? Z[line] : X[line], a = ends[f], b = ends[t]; int inn = sign > 0 ? line - 1 : line; bool In(int u) => ax ? S(k, u, inn) == 1 : S(k, inn, u) == 1;
                    float lo = Bot(k), hi = k + 1 < lv.Count && Enumerable.Range(f, t - f).Any(u => (ax ? S(k + 1, u, inn) : S(k + 1, inn, u)) != 0) ? Bot(k + 1) : lv[k].z1 + Slab;
                    var see = Look(ax, sign, lc, a, b, hi - Slab - 0.3f); float off = see.share > 0.3f && Mathf.Abs(see.at) < 0.3f ? see.at : Out;
                    walls.Add(new Wall { k = k, alongX = ax, sign = sign, line = lc, at = lc + sign * off, a = a - (In(f - 1) ? 0 : Out), b = b + (In(t) ? 0 : Out), lo = lo, hi = hi, col = see.col ?? wallColour });
                }
            var joined = new List<Wall>();
            foreach (var w in walls.OrderBy(w => w.k))
            {
                var m = joined.FirstOrDefault(o => o.alongX == w.alongX && o.sign == w.sign && Mathf.Abs(o.at - w.at) < 0.05f && Mathf.Abs(o.a - w.a) < 0.05f && Mathf.Abs(o.b - w.b) < 0.05f && Mathf.Abs(o.hi - w.lo) < 0.02f && Near(o.col, w.col));
                if (m != null) m.hi = w.hi; else joined.Add(new Wall { k = w.k, alongX = w.alongX, sign = w.sign, line = w.line, at = w.at, a = w.a, b = w.b, lo = w.lo, hi = w.hi, col = w.col });
            }
            var wp = New(0, "walls"); foreach (var w in joined) Put(wp.vc, w.alongX, w.sign, w.at, w.a, w.b, w.lo, w.hi, w.col);

            // ---------------------------------------------------------------- slabs: roofs, terraces, balcony floors and undersides, light wells
            void Flats(Func<int, int, bool> has, Func<int, int, bool> grow, float y, bool up, Part p, Func<Vector3, Color> colour)
            {
                var done = new bool[nx, nz];
                for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
                    {
                        if (done[i, j] || !has(i, j)) continue; int w = 1, d = 1; bool Ok(int a, int b) => a < nx && b < nz && !done[a, b] && has(a, b); while (Ok(i + w, j)) w++; while (Enumerable.Range(i, w).All(a => Ok(a, j + d))) d++; for (int a = i; a < i + w; a++) for (int b = j; b < j + d; b++) done[a, b] = true;
                        float G(bool g) => g ? Out : 0; float x0 = X[i] - G(Enumerable.Range(j, d).All(b => grow(i - 1, b))), x1 = X[i + w] + G(Enumerable.Range(j, d).All(b => grow(i + w, b))), z0 = Z[j] - G(Enumerable.Range(i, w).All(a => grow(a, j - 1))), z1 = Z[j + d] + G(Enumerable.Range(i, w).All(a => grow(a, j + d)));
                        Vector3 p00 = new Vector3(x0, y, z0), p10 = new Vector3(x1, y, z0), p11 = new Vector3(x1, y, z1), p01 = new Vector3(x0, y, z1); var col = colour((p00 + p11) / 2); if (up) p.vc.Quad(p00, p01, p11, p10, col); else p.vc.Quad(p00, p10, p11, p01, col);
                    }
            }
            Color Seen(Vector3 p, Vector3 dir, Color other) { var l = new List<Color?>(); foreach (float u in new[] { -0.5f, 0f, 0.5f }) foreach (float v in new[] { -0.5f, 0f, 0.5f }) l.Add(Sample(p - dir * 0.7f + new Vector3(u, 0, v), dir, ix, avg)); return Most(l) ?? other; }
            var slabEdge = new Color(0.62f, 0.56f, 0.47f);
            for (int k = 0; k < lv.Count; k++)
            {
                int kk = k; var l = lv[k]; bool F(int i, int j) => S(kk, i, j) == 1 || S(kk, i, j) == 2; bool top = k == lv.Count - 1;
                Flats((i, j) => S(kk, i, j) == 2 && (kk > 0 || true), (i, j) => !F(i, j), l.z0, true, New(k == 0 ? 2 : 0, k == 0 ? "arcade floors" : "roofs and terraces", true, k > 0), p => Seen(p, Vector3.down, new Color(0.6f, 0.45f, 0.36f)));
                Flats((i, j) => S(kk, i, j) == 1 && S(kk + 1, i, j) == 0, (i, j) => S(kk, i, j) != 1, l.z1 + Slab, true, New(0, "roofs and terraces"), p => Seen(p, Vector3.down, new Color(0.6f, 0.45f, 0.36f)));
                if (k > 0)
                {
                    Flats((i, j) => F(i, j) && S(kk - 1, i, j) != 1, (i, j) => !F(i, j), l.z0 - Slab, false, New(1, "undersides", true, false), p => Seen(p, Vector3.up, slabEdge));
                    Flats((i, j) => S(kk, i, j) == 3 && Open(kk, i, j) && !Open(kk - 1, i, j), (i, j) => false, l.z0 - 0.02f, true, New(0, "light wells"), _ => new Color(0.2f, 0.19f, 0.18f));
                    var line = New(1, "floor lines"); var rail = New(1, "railings and parapets"); var back = New(k == lv.Count - 1 ? 3 : 4, "railings from behind", true, false); var plinthTop = l.z0;
                    foreach (var (ax, sign, ln, f, t) in Edges(F, (i, j) => !F(i, j) && Open(kk, i, j)))
                    {
                        var ends = ax ? X : Z; float lc = ax ? Z[ln] : X[ln], a = ends[f], b = ends[t]; int inn = sign > 0 ? ln - 1 : ln; bool In(int u) => ax ? F(u, inn) : F(inn, u); float a2 = a - (In(f - 1) ? 0 : Out), b2 = b + (In(t) ? 0 : Out);
                        var e = Look(ax, sign, lc, a, b, l.z0 - 0.07f); float off = e.share > 0.2f && Mathf.Abs(e.at) < 0.45f ? Mathf.Max(e.at, Out) : Out; Put(line.vc, ax, sign, lc + sign * (off + 0.03f), a2, b2, l.z0 - Slab, l.z0, e.col ?? slabEdge);
                    }
                    // railings: only along open slab, as high and as solid as the model's
                    foreach (var (ax, sign, ln, f, t) in Edges((i, j) => S(kk, i, j) == 2, (i, j) => !F(i, j) && Open(kk, i, j)))
                    {
                        var ends = ax ? X : Z; float lc = ax ? Z[ln] : X[ln], a = ends[f], b = ends[t]; int inn = sign > 0 ? ln - 1 : ln; bool In(int u) => ax ? F(u, inn) : F(inn, u); float a2 = a - (In(f - 1) ? 0 : Out), b2 = b + (In(t) ? 0 : Out);
                        float high = 0, share = 0, at = Out; int n = 0; Color? col = null; for (float y = 0.15f; y < 1.6f; y += 0.1f) { var h = Look(ax, sign, lc, a, b, l.z0 + y); if (h.share < 0.12f) continue; high = y + 0.05f; share += h.share; n++; at = h.at; col = h.col ?? col; }
                        if (high < 0.3f) continue; share /= n; float face = lc + sign * Mathf.Clamp(at, -0.3f, 0.3f); var colour = col ?? wallColour; bool full = share > 0.6f && high * 10 < n * 1.6f + 2;
                        foreach (var (lo, hi) in full ? new[] { (0f, high) } : new[] { (high - 0.07f, high), (high * 0.5f - 0.03f, high * 0.5f + 0.03f), (0.06f, 0.11f) }) { Put(rail.vc, ax, sign, face, a2, b2, l.z0 + lo, l.z0 + hi, colour); Put(back.vc, ax, -sign, face - sign * 0.1f, a2, b2, l.z0 + lo, l.z0 + hi, colour); }
                    }
                }
            }

            // ---------------------------------------------------------------- windows, doors, shutters, gates
            var open = new List<Opening>();
            foreach (var r in rs.Where(IsOpening))
            {
                var b = r.bounds; if (b.size.y < 0.35f || Mathf.Min(b.size.x, b.size.z) > 0.6f || Mathf.Max(b.size.x, b.size.z) < 0.25f) continue; bool tx = b.size.x < b.size.z, gate = r.name.Contains("Grille") || r.name.Contains("Gate"), door = Has(r, "Door", "Shutter");
                var big = b; big.Expand(0.08f); var m = open.FirstOrDefault(o => o.thinX == tx && o.gate == gate && o.b.Intersects(big) && (tx ? Mathf.Abs(o.b.center.x - b.center.x) : Mathf.Abs(o.b.center.z - b.center.z)) < 0.3f);
                var roll = r.GetComponentInParent<InspectionDoor>(true); var col = trades && roll && roll.kind == InspectionDoor.Kind.Roll && !roll.locked ? new Color(0.17f, 0.14f, 0.12f) : gate ? new Color(0.2f, 0.2f, 0.21f) : door ? Avg(r.sharedMaterials.First(x => x)) : new Color(0.2f, 0.24f, 0.28f);
                if (m != null) { m.b.Encapsulate(b); if (door && !m.door) { m.door = true; m.col = col; } } else open.Add(new Opening { name = r.name, b = b, thinX = tx, gate = gate, door = door, col = col });
            }
            // which the street sees in the model itself (an independent count: rays at the openings, not this plan)
            var eyes = new List<Vector3>(); foreach (float d in new[] { 2f, 6f, 10f }) for (int u = 0; u <= 8; u++) eyes.Add(new Vector3(Mathf.Lerp(px0 - 3, px1 + 3, u / 8f), 1.65f, pz1 + d));
            foreach (var o in open)
                foreach (var e in eyes)
                { var n = o.thinX ? new Vector3(Mathf.Sign(e.x - o.b.center.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(e.z - o.b.center.z)); var q = o.b.center + n * 0.05f + Vector3.up * o.b.extents.y * 0.6f; var d = q - e; if (Vector3.Dot(-d.normalized, n) < 0.08f) continue; if (!Physics.Raycast(e, d.normalized, d.magnitude - 0.35f, 1 << ViewLayer)) { var ray = new Ray(e, d.normalized); bool thr = open.Any(x => x != o && !x.gate && x.b.IntersectRay(ray, out float at) && at < d.magnitude - 0.4f); if (!o.seenFromStreet || !thr) { o.through = thr; o.eye = e; } o.seenFromStreet = true; if (!thr) break; } }
            var cardsA = New(0, "street-facing windows and doors", true, false); var cardsF = New(0, "street-facing windows and doors", false, true); var cardsB = New(2, "other windows and doors"); var gates = New(2, "gates", true, false);
            var free = new List<string>(); var far2 = new List<(Wall w, float a, float b, float lo, float hi, Color col)>();
            foreach (var o in open)
            {
                if (o.gate) { foreach (int sg in new[] { -1, 1 }) Put(gates.vc, !o.thinX, sg, (o.thinX ? o.b.center.x : o.b.center.z) + sg * 0.02f, o.thinX ? o.b.min.z : o.b.min.x, o.thinX ? o.b.max.z : o.b.max.x, o.b.min.y, o.b.max.y, o.col); o.placed = true; continue; }
                float mid = o.thinX ? o.b.center.x : o.b.center.z, u = o.thinX ? o.b.center.z : o.b.center.x, half = (o.thinX ? o.b.size.z : o.b.size.x) / 2;
                var w = walls.Where(q => q.alongX != o.thinX && o.b.center.y > q.lo && o.b.center.y < q.hi && u > q.a - 0.1f && u < q.b + 0.1f && Mathf.Abs(q.at - mid) < 0.5f).OrderBy(q => Mathf.Abs(q.at - mid)).FirstOrDefault();
                if (w == null)
                {
                    // seen only through another window or door: it is inside the building, behind this facade
                    if (!o.seenFromStreet || o.through) continue;
                    // outside, but on no wall of the plan: a card of its own where it stands, facing the street
                    int face = o.thinX ? (o.eye.x > mid ? 1 : -1) : (o.eye.z > mid ? 1 : -1); Put(cardsA.vc, !o.thinX, face, mid + face * 0.05f, u - half, u + half, o.b.min.y, o.b.max.y, o.col); o.placed = o.street = true; res.streetOpenings++; res.streetSeen++; free.Add(o.name); continue;
                }
                o.placed = true; o.street = o.seenFromStreet || (w.alongX && w.sign > 0); if (o.street) res.streetOpenings++; else res.otherOpenings++; if (o.seenFromStreet) res.streetSeen++;
                if (o.street) far2.Add((w, Mathf.Max(w.a, u - half), Mathf.Min(w.b, u + half), Mathf.Max(o.b.min.y, w.lo), Mathf.Min(o.b.max.y, w.hi - 0.02f), o.col));
                Put((o.street ? cardsA : cardsB).vc, w.alongX, w.sign, w.at + w.sign * 0.04f, Mathf.Max(w.a, u - half), Mathf.Min(w.b, u + half), Mathf.Max(o.b.min.y, w.lo), Mathf.Min(o.b.max.y, w.hi - 0.02f), o.col);
            }

            // ---------------------------------------------------------------- loose parts that keep their own shape
            List<Bounds> Pieces(Obj o)
            {
                var of = new Dictionary<Vector3Int, int>(); var up = new List<int>(); var bs = new List<Bounds>(); int Root(int a) { while (up[a] != a) a = up[a] = up[up[a]]; return a; }
                var all = new List<(int id, Vector3 v)>(); foreach (var p in o.pieces) for (int q = 0; q < p.t.Count; q += 3) { int first = -1; for (int e = 0; e < 3; e++) { var v = p.v[p.t[q + e]]; var key = Vector3Int.RoundToInt(v * 500f); if (!of.TryGetValue(key, out int id)) { of[key] = id = up.Count; up.Add(id); } if (first < 0) first = id; else up[Root(id)] = Root(first); all.Add((id, v)); } }
                foreach (var g in all.GroupBy(x => Root(x.id))) { var b = new Bounds(g.First().v, Vector3.zero); foreach (var x in g) b.Encapsulate(x.v); bs.Add(b); } return bs;
            }
            List<Bounds> Posts(Obj o, float widest, float least)
            {
                var l = new List<Bounds>(); foreach (var b in Pieces(o).Where(b => b.size.x < widest && b.size.z < widest).OrderByDescending(b => b.size.y)) { int k = l.FindIndex(m => b.min.x < m.max.x + 0.02f && b.max.x > m.min.x - 0.02f && b.min.z < m.max.z + 0.02f && b.max.z > m.min.z - 0.02f); if (k < 0) l.Add(b); else { var m = l[k]; float y0 = Mathf.Min(m.min.y, b.min.y), y1 = Mathf.Max(m.max.y, b.max.y); m.SetMinMax(new Vector3(m.min.x, y0, m.min.z), new Vector3(m.max.x, y1, m.max.z)); l[k] = m; } }
                return l.Where(b => b.size.y > least).ToList();
            }
            void Sides(D.VC vc, Bounds b, Color col) { foreach (int sg in new[] { -1, 1 }) { Put(vc, true, sg, sg > 0 ? b.max.z : b.min.z, b.min.x, b.max.x, b.min.y, b.max.y, col); Put(vc, false, sg, sg > 0 ? b.max.x : b.min.x, b.min.z, b.max.z, b.min.y, b.max.y, col); } }
            var columns = New(1, "columns", true, false); foreach (var r in rs.Where(r => Has(r, "column"))) { var o = Read(r, Matrix4x4.identity); var col = Avg(o.pieces.OrderByDescending(Area).First().mat); foreach (var b in Posts(o, 0.9f, 1.2f)) Sides(columns.vc, b, col); }
            var trees = New(1, "trees", true, false); var treesFar = New(1, "trees", false, true);
            // drawn anew from the model's trunks and crowns: thinning the mesh itself ate the trunks and left a floating bow tie (2026-12-16)
            foreach (var r in rs.Where(r => r.name.Contains("Trees")))
            {
                var o = Read(r, Matrix4x4.identity); var all = o.pieces.SelectMany(q => q.t.Select(i => (at: q.v[i], q.mat))).ToList(); if (all.Count == 0) continue; float soil = all.Min(q => q.at.y); float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
                var feet = new List<(Vector3 sum, int n, Material mat)>(); foreach (var q in all.Where(q => q.at.y < soil + 0.3f)) { int at = feet.FindIndex(f => Flat(f.sum / f.n, q.at) < 0.7f); if (at < 0) feet.Add((q.at, 1, q.mat)); else feet[at] = (feet[at].sum + q.at, feet[at].n + 1, feet[at].mat); }
                foreach (var f in feet)
                {
                    var foot = f.sum / f.n; var leaf = all.Where(q => q.mat != f.mat && feet.All(g => Flat(g.sum / g.n, q.at) >= Flat(foot, q.at) - 0.001f)).ToList(); if (leaf.Count == 0) { res.left.Add("a tree without a crown"); continue; }
                    var b = new Bounds(leaf[0].at, Vector3.zero); foreach (var q in leaf) b.Encapsulate(q.at); Color bark = Avg(f.mat), green = Avg(leaf[0].mat); foot.y = soil; foreach (var (p, sides) in new[] { (trees, 6), (treesFar, 4) }) Tree(p.vc, foot, b, bark, green, sides, sides > 4 && feet.Count <= 2);
                }
            }
            var sheets = New(1, "canopies and shades"); var posts = New(3, "canopy posts", true, false);
            foreach (var r in rs.Where(Sheet))
            {
                // its own four corners (a solar sheet is tilted), and the colour that shows most from above and from below
                var o = Read(r, Matrix4x4.identity); var own = Solid(new List<Obj> { o }, out var oi); own.layer = 30; Physics.SyncTransforms(); var b = r.bounds; var post = Posts(o, 0.35f, 0.9f);
                Color? Slant(float u, float v, Vector3 dir) { var q = new Vector3(Mathf.Lerp(b.min.x, b.max.x, u), b.max.y - 0.12f, Mathf.Lerp(b.min.z, b.max.z, v)); if (!Physics.Raycast(q - dir * 6f, dir, out var h, 6.6f, 1 << 30) || b.size.y > 1f && h.point.y < b.min.y + b.size.y * 0.4f) return null; var m = oi[h.triangleIndex].p.mat; if (!avg.TryGetValue(m, out var col)) avg[m] = col = Avg(m); return Clear(m) ? (Color?)null : col; }   // as it is seen from the pavement: a slatted canopy shows its slats
                (float y, Color? c) Ray(float u, float v, bool down) { var p = new Vector3(Mathf.Lerp(b.min.x, b.max.x, u), down ? b.max.y + 1 : b.min.y - 1, Mathf.Lerp(b.min.z, b.max.z, v)); if (!Physics.Raycast(p, down ? Vector3.down : Vector3.up, out var h, b.size.y + 2, 1 << 30)) return (float.NaN, null); var m = oi[h.triangleIndex].p.mat; if (!avg.TryGetValue(m, out var col)) avg[m] = col = Avg(m); return (h.point.y, Clear(m) ? (Color?)null : col); }
                float Corner(float u, float v) { var l = new List<float>(); for (int a = 0; a < 5; a++) for (int d = 0; d < 5; d++) { float y = Ray(Mathf.Lerp(u, 0.5f, 0.02f + a * 0.03f), Mathf.Lerp(v, 0.5f, 0.02f + d * 0.03f), true).y; if (!float.IsNaN(y) && (post.Count == 0 || y > b.max.y - Mathf.Max(0.6f, b.size.y * 0.5f))) l.Add(y); } return l.Count == 0 ? b.max.y : l.Max(); }
                var sam = from u in Enumerable.Range(0, 15) from v in Enumerable.Range(0, 15) select ((u + 0.5f) / 15f, (v + 0.5f) / 15f); var cu = Most(sam.Select(q => Ray(q.Item1, q.Item2, true)).Where(q => q.y > b.min.y + b.size.y * 0.4f).Select(q => q.c)) ?? slabEdge; var cd = Most(sam.SelectMany(q => new[] { new Vector3(0, 0.35f, -0.94f), new Vector3(0.5f, 0.35f, -0.8f), new Vector3(-0.5f, 0.35f, -0.8f) }.Select(d => Slant(q.Item1, q.Item2, d.normalized)))) ?? cu;
                Vector3 p00 = new Vector3(b.min.x, Corner(0, 0), b.min.z), p10 = new Vector3(b.max.x, Corner(1, 0), b.min.z), p11 = new Vector3(b.max.x, Corner(1, 1), b.max.z), p01 = new Vector3(b.min.x, Corner(0, 1), b.max.z); var dn = Vector3.down * 0.06f;
                // a roof with a ridge is two slopes, not one flat sheet over it
                float Mid(float u, float v) => new[] { -0.06f, 0f, 0.06f }.Select(e => Ray(u + e, v, true).y).Concat(new[] { -0.06f, 0.06f }.Select(e => Ray(u, v + e, true).y)).Where(y => !float.IsNaN(y)).DefaultIfEmpty(b.min.y).Max();
                float z0 = Mid(0.1f, 0.5f) - (p00.y + p01.y) / 2, z1 = Mid(0.9f, 0.5f) - (p10.y + p11.y) / 2, x0 = Mid(0.5f, 0.1f) - (p00.y + p10.y) / 2, x1 = Mid(0.5f, 0.9f) - (p01.y + p11.y) / 2;
                void Sheet4(Vector3 a, Vector3 q, Vector3 e, Vector3 d) { sheets.vc.Quad(a, q, e, d, cu); sheets.vc.Quad(a + dn, d + dn, e + dn, q + dn, cd); }
                if (Mathf.Min(z0, z1) > 0.15f) { Vector3 m0 = (p00 + p01) / 2 + Vector3.up * z0, m1 = (p10 + p11) / 2 + Vector3.up * z1; Sheet4(p00, m0, m1, p10); Sheet4(m0, p01, p11, m1); }
                else if (Mathf.Min(x0, x1) > 0.15f) { Vector3 m0 = (p00 + p10) / 2 + Vector3.up * x0, m1 = (p01 + p11) / 2 + Vector3.up * x1; Sheet4(p00, p01, m1, m0); Sheet4(m0, m1, p11, p10); }
                else Sheet4(p00, p01, p11, p10);
                foreach (var q in post) Sides(posts.vc, q, Avg(o.pieces.OrderBy(x => x.Tris).First().mat)); UnityEngine.Object.DestroyImmediate(own);
            }
            var tanks = New(2, "tanks"); foreach (var r in rs.Where(r => r.name.Contains("water_tank"))) tanks.vc.Box(r.bounds, Avg(r.sharedMaterials.First(x => x)));
            var boards = New(1, "signs"); var lettered = rs.Where(r => label && (r.name.Contains("Sign_Fascia") || r.name.Contains("Sign_Pylon"))).ToList();
            foreach (var r in rs.Where(r => r.name.Contains("sign_pylon") || r.name.Contains("sign_board_shop") || (!label && r.name.Contains("Sign_Fascia"))))
            { var own = Solid(new List<Obj> { Read(r, Matrix4x4.identity) }, out var oi); own.layer = 30; Physics.SyncTransforms(); var b = r.bounds; bool tx = b.size.x < b.size.z; var l = new List<Color?>(); for (int u = 0; u < 7; u++) for (int v = 0; v < 7; v++) { var p = new Vector3(tx ? b.max.x + 1 : Mathf.Lerp(b.min.x, b.max.x, (u + 0.5f) / 7), Mathf.Lerp(b.min.y, b.max.y, (v + 0.5f) / 7), tx ? Mathf.Lerp(b.min.z, b.max.z, (u + 0.5f) / 7) : b.max.z + 1); if (Physics.Raycast(p, tx ? Vector3.left : Vector3.back, out var h, 4f, 1 << 30)) l.Add(Avg(oi[h.triangleIndex].p.mat)); } UnityEngine.Object.DestroyImmediate(own); 
              var faces = r.name.Contains("ylon") ? rs.Where(q => q.name.Contains("Sign_Pylon_Face")).ToList() : new List<MeshRenderer>();
              if (faces.Count > 0)
              {
                  // the post is the dark lettered panels' own size, on its wider concrete foot
                  var f = faces[0].bounds; foreach (var q in faces) f.Encapsulate(q.bounds); var foot = b; foot.SetMinMax(b.min, new Vector3(b.max.x, Mathf.Max(b.min.y + 0.1f, f.min.y), b.max.z)); if (f.size.x < f.size.z) f.Expand(new Vector3(-0.02f, 0, 0)); else f.Expand(new Vector3(0, 0, -0.02f));
                  boards.vc.Box(foot, Avg(r.sharedMaterials.First(x => x))); boards.vc.Box(f, new Color(0.07f, 0.08f, 0.12f)); continue;
              }
              boards.vc.Box(b, Most(l) ?? Avg(r.sharedMaterials.First(x => x))); }
            if (lettered.Count > 0) { res.label = new Obj { name = "lettering" }; foreach (var r in lettered) res.label.pieces.AddRange(Read(r, Matrix4x4.identity).pieces); }
            foreach (var r in rs.Where(r => r.name.Contains("Sunshade")).OrderByDescending(r => r.bounds.max.z)) { var b = r.bounds; var p = New(5, "window shades", true, false); bool tx = b.size.x < b.size.z; var col = Avg(r.sharedMaterials.First(x => x)); var w = walls.Where(q => q.alongX != tx && Mathf.Abs(q.at - (tx ? b.center.x : b.center.z)) < 0.9f && b.center.y > q.lo && b.center.y < q.hi && (tx ? b.center.z : b.center.x) > q.a && (tx ? b.center.z : b.center.x) < q.b).OrderBy(q => Mathf.Abs(q.at - (tx ? b.center.x : b.center.z))).FirstOrDefault(); if (w == null) { parts.Remove(p); continue; } float at = tx ? (w.sign > 0 ? b.max.x : b.min.x) : (w.sign > 0 ? b.max.z : b.min.z); Put(p.vc, w.alongX, w.sign, at, tx ? b.min.z : b.min.x, tx ? b.max.z : b.max.x, b.min.y, b.max.y, col); p.vc.Quad(new Vector3(b.min.x, b.min.y, b.min.z), new Vector3(b.max.x, b.min.y, b.min.z), new Vector3(b.max.x, b.min.y, b.max.z), new Vector3(b.min.x, b.min.y, b.max.z), col * 0.9f); }

            // ---------------------------------------------------------------- garden and yard walls, read from above on a 12.5 cm grid
            var yard = New(1, "yard walls", true, false); var yardFar = New(3, "yard walls", false, true); var cw = rs.Where(r => r.name.Contains("Compound_Wall")).Select(r => Read(r, Matrix4x4.identity)).ToList();
            if (cw.Count > 0)
            {
                var own = Solid(cw, out var oi); own.layer = 30; Physics.SyncTransforms(); const float G = 0.125f; int gx = Mathf.CeilToInt((px1 - px0 + 0.5f) / G), gz = Mathf.CeilToInt((pz1 - pz0 + 0.5f) / G); float ox = px0 - 0.25f, oz = pz0 - 0.25f; var hgt = new int[gx + 2, gz + 2]; var mat = new Dictionary<(int, int), Color>();
                for (int i = 0; i < gx; i++) for (int j = 0; j < gz; j++) if (Physics.Raycast(new Vector3(ox + (i + 0.5f) * G, 12, oz + (j + 0.5f) * G), Vector3.down, out var h, 12f, 1 << 30) && h.point.y > 0.35f) { hgt[i + 1, j + 1] = Mathf.RoundToInt(h.point.y / 0.15f); }
                Color SideColour(Vector3 p, Vector3 dir) { if (!Physics.Raycast(p + dir * 0.3f, -dir, out var h, 0.6f, 1 << 30)) return wallColour; var m = oi[h.triangleIndex].p.mat; if (!avg.TryGetValue(m, out var col)) avg[m] = col = Avg(m); return col; }
                foreach (var (p, sides) in new[] { (yard, 2), (yardFar, 1) })
                {
                    var done = new bool[gx + 2, gz + 2];
                    for (int j = 1; j <= gz; j++) for (int i = 1; i <= gx; i++)
                        {
                            int y = hgt[i, j]; if (y == 0 || done[i, j]) continue; int w = 1, d = 1; bool Ok(int a, int b) => a <= gx && b <= gz && !done[a, b] && hgt[a, b] == y; while (Ok(i + w, j)) w++; while (Enumerable.Range(i, w).All(a => Ok(a, j + d))) d++; int d1 = 1; while (Ok(i, j + d1)) d1++; int w1 = 1; while (Enumerable.Range(j, d1).All(b => Ok(i + w1, b))) w1++; if (w1 * d1 > w * d) { w = w1; d = d1; } for (int a = i; a < i + w; a++) for (int b = j; b < j + d; b++) done[a, b] = true;
                            float x0 = ox + (i - 1) * G, x1 = x0 + w * G, z0 = oz + (j - 1) * G, z1 = z0 + d * G, top = y * 0.15f; if (Mathf.Max(x1 - x0, z1 - z0) < 0.2f) continue; var mid = new Vector3((x0 + x1) / 2, top * 0.55f, (z0 + z1) / 2);
                            void One(bool ax, int sg) { float at = ax ? (sg > 0 ? z1 : z0) : (sg > 0 ? x1 : x0); var dir = ax ? new Vector3(0, 0, sg) : new Vector3(sg, 0, 0); var cp = mid; if (ax) cp.z = at; else cp.x = at; float lo = 0; int oi0 = ax ? i : sg > 0 ? i + w : i - 1, oj0 = ax ? (sg > 0 ? j + d : j - 1) : j; int cov = int.MaxValue; for (int q = 0; q < (ax ? w : d); q++) cov = Math.Min(cov, hgt[ax ? oi0 + q : oi0, ax ? oj0 : oj0 + q]); if (cov >= y) return; lo = cov * 0.15f; Put(p.vc, ax, sg, at, ax ? x0 : z0, ax ? x1 : z1, lo, top, SideColour(cp, dir)); }
                            bool alongX = x1 - x0 > z1 - z0; One(alongX, 1); One(alongX, -1); if (sides == 2) { One(!alongX, 1); One(!alongX, -1); p.vc.Quad(new Vector3(x0, top, z0), new Vector3(x0, top, z1), new Vector3(x1, top, z1), new Vector3(x1, top, z0), SideColour(new Vector3(mid.x, top, mid.z), Vector3.up)); }
                        }
                }
                UnityEngine.Object.DestroyImmediate(own);
            }

            // ---------------------------------------------------------------- yard floor and front steps
            var ground = New(3, "yard floor", true, false); var site = rooms.Where(r => r.level == "site" && (r.kind == "paving" || r.kind == "garden" || r.kind == "covered") && -r.rect[1] <= pz1 + 0.01f && -r.rect[3] >= pz0 - 0.01f).ToList();
            void Yard(float x0, float x1, float z0, float z1, float y, D.VC vc) { var m = new Vector3((x0 + x1) / 2, 0.3f, (z0 + z1) / 2); var col = Seen(m, Vector3.down, new Color(0.65f, 0.58f, 0.47f)); vc.Quad(new Vector3(x0, y, z0), new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), col); }
            if (site.Count > 0) { var pave = site.Where(r => r.kind != "garden").OrderByDescending(r => (r.rect[2] - r.rect[0]) * (r.rect[3] - r.rect[1])).FirstOrDefault() ?? site[0]; var m = new Vector3(-(pave.rect[0] + pave.rect[2]) / 2, 0.3f, -(pave.rect[1] + pave.rect[3]) / 2); ground.vc.Quad(new Vector3(px0, 0.02f, pz0), new Vector3(px0, 0.02f, pz1), new Vector3(px1, 0.02f, pz1), new Vector3(px1, 0.02f, pz0), Seen(m, Vector3.down, new Color(0.65f, 0.58f, 0.47f))); }
            foreach (var r in site.Where(r => r.kind == "garden")) Yard(-r.rect[2], -r.rect[0], -r.rect[3], -r.rect[1], 0.05f, ground.vc);
            var steps = New(4, "front steps", true, false); foreach (var r in site.Where(r => r.id.Contains("step"))) { var b = new Bounds(); b.SetMinMax(new Vector3(-r.rect[2], 0, -r.rect[3]), new Vector3(-r.rect[0], 0.3f, -r.rect[1])); Sides(steps.vc, b, slabEdge); steps.vc.Quad(new Vector3(b.min.x, 0.3f, b.min.z), new Vector3(b.min.x, 0.3f, b.max.z), new Vector3(b.max.x, 0.3f, b.max.z), new Vector3(b.max.x, 0.3f, b.min.z), slabEdge); }

            // the far version: every street-facing opening again; where there are too many for the limit (a chawl's galleries), neighbours
            // on one wall and floor are drawn as one card in their mixed colour, and the number of cards is reported
            { var fixedFar = parts.Where(p => p.far && p.prio <= 1 && p != cardsF).Sum(p => p.vc.Tris); int join = 1; List<(Wall w, float a, float b, float lo, float hi, Color col)> cards;
              do { cards = far2.GroupBy(c => (c.w, Mathf.RoundToInt(c.hi / 1.5f))).SelectMany(g => g.OrderBy(c => c.a).Select((c, i) => (c, i / join)).GroupBy(c => c.Item2).Select(h => { var l = h.Select(c => c.c).ToList(); float s = l.Sum(c => (c.b - c.a) * (c.hi - c.lo)); var col = Color.black; foreach (var c in l) col += c.col * ((c.b - c.a) * (c.hi - c.lo) / s); col.a = 1; float wide = l.Sum(c => c.b - c.a); return (l[0].w, l.Min(c => c.a), l.Max(c => c.b), l.Sum(c => c.lo * (c.b - c.a)) / wide, l.Sum(c => c.hi * (c.b - c.a)) / wide, l.Count > 1 ? Color.Lerp(col, wallColour, 0.35f) : col); })).ToList(); join++; } while (cards.Count * 2 + fixedFar > maxFar && join < 9);
              foreach (var q in cards) Put(cardsF.vc, q.w.alongX, q.w.sign, q.w.at + q.w.sign * 0.04f, q.a, q.b, q.lo, q.hi, q.col); if (join > 2) res.leftFar.Add($"{far2.Count} street-facing windows and doors drawn as {cards.Count} cards, up to {join - 1} in one"); if (free.Count > 0) res.spent[$"openings on no planned wall: {string.Join(" ", free.Take(6))}"] = free.Count * 2; }

            // ---------------------------------------------------------------- into the limits, what matters most first; what is left out is listed
            D.VC Pack(bool near, int max, List<string> left, out int need)
            {
                var v = new D.VC(); need = 0; var use = parts.Where(p => (near ? p.near : p.far) && p.vc.Tris > 0).OrderBy(p => p.prio).ThenBy(p => parts.IndexOf(p)).ToList(); need = use.Where(p => p.prio <= 2).Sum(p => p.vc.Tris);
                foreach (var p in use)
                {
                    if (v.Tris + p.vc.Tris > max && p.prio > 0) { left.Add($"{p.what} ({p.vc.Tris})"); continue; }
                    int o = v.v.Count; v.v.AddRange(p.vc.v); v.n.AddRange(p.vc.n); v.c.AddRange(p.vc.c); v.t.AddRange(p.vc.t.Select(i => i + o)); if (near) res.spent[p.what] = (res.spent.TryGetValue(p.what, out int was) ? was : 0) + p.vc.Tris;
                }
                return v;
            }
            res.near = Pack(true, maxNear, res.left, out res.needNear); res.far = Pack(false, maxFar, res.leftFar, out res.needFar); int other = cardsB.vc.Tris / 2, streets = cardsA.vc.Tris / 2;
            res.streetNear = streets; res.streetFar = streets; res.otherNear = res.left.Any(s => s.StartsWith("other windows")) ? 0 : other; res.otherFar = res.leftFar.Any(s => s.StartsWith("other windows")) ? 0 : other;
            UnityEngine.Object.DestroyImmediate(solid); UnityEngine.Object.DestroyImmediate(go); return res;
        }
        static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.06f;

        const int StandInNear = 700, StandInFar = 160;

        /// <summary>His second pass on the stand-ins, then the same facades for the distance versions of the D variants and the family
        /// home (their full-detail models are not touched). Needs one earlier whole run for the surface array.</summary>
        public static int VerifyStandIns()
        {
            _r = new Report { utc = DateTime.UtcNow.ToString("o"), set = "standins" };
            try
            {
                var cs = P.LoadContracts(); Surfaces(cs, true);
                foreach (var c in cs.ByDesign.Values.Where(c => c.hasModel).OrderBy(c => c.design.StartsWith("design.D.") ? 1 : 0).ThenBy(c => c.design, StringComparer.Ordinal))
                    try { if (!c.design.StartsWith("design.D.")) StandIn(cs, c); if (c.design.StartsWith("design.D.") || c.design == FamilyHome) Distance(cs, c); }
                    catch (Exception e) { Check("FB-RUN " + c.design, "ran to the end", false, e.ToString()); }
            }
            catch (Exception e) { Check("FB-RUN", "ran to the end", false, e.ToString()); }
            Directory.CreateDirectory(ReportDir); File.WriteAllText(Path.Combine(ReportDir, "fp1-buildings-standins.json"), JsonUtility.ToJson(_r, true)); Debug.Log($"[FP1B] {_r.passed} passed, {_r.failed} failed"); return _r.failed == 0 ? 0 : 1;
        }

        static string Report2(string id, Facades f, int near, int far)
        {
            Debug.Log($"[FP1B] spent {id}: near {f.near.Tris} = {string.Join(", ", f.spent.Select(k => $"{k.Key} {k.Value}"))}; left out near: {(f.left.Count == 0 ? "nothing" : string.Join(", ", f.left))}; left out far: {(f.leftFar.Count == 0 ? "nothing" : string.Join(", ", f.leftFar))}; needs near {f.needNear}, far {f.needFar}");
            Check("FB-09 " + id, "Every window and door that faces or is seen from the street is drawn on every floor, near and far", f.missed.Count == 0 && f.streetNear == f.streetOpenings && f.streetFar == f.streetOpenings && f.near.Tris <= near && f.far.Tris <= far,
                  $"street-facing {f.streetNear} near and {f.streetFar} far of {f.streetOpenings} ({f.streetSeen} seen by rays from the street), other sides {f.otherNear} near and {f.otherFar} far of {f.otherOpenings}; no wall found for {f.missed.Count} {string.Join(" ", f.missed.Take(6))}; triangles {f.near.Tris}/{near} near, {f.far.Tris}/{far} far");
            return "";
        }

        /// <summary>The stand-in of a design whose doors stay shut (FP1; the approved model untouched).</summary>
        static void StandIn(P.Contracts cs, P.Contract c)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); string path = WorldBuildings.PrefabFor(cs, c.design), full = Path.Combine(WorldGenMap.ProjectRoot, path), before = WorldGen.Sha(File.ReadAllBytes(full)), id = c.design.Replace("design.", ""), dir = $"{Folder}/{id.Replace('.', '_')}_standin"; Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, dir));
            var orig = AssetDatabase.LoadAssetAtPath<GameObject>(path); bool station = c.design.Contains("station"); var f = Facade(orig, c, StandInNear, StandInFar, station); var a = f.near; var b = f.far; var root = new GameObject(c.design + " (stand-in)");
            Renderer Put(string n, Mesh m, Material[] mats) { m = Keep(m, $"{dir}/{n}.asset"); var g = new GameObject(n); g.transform.SetParent(root.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats; return r; }
            var nearMesh = Plain(a, "near"); var mats = new List<Material> { _mat }; if (f.label != null) (nearMesh, mats) = Lettering(nearMesh, f.label, dir);
            var r1 = Put("near", nearMesh, mats.ToArray()); var r2 = Put("far", Plain(b, "far"), new[] { _mat }); r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var lg = root.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(0.1f, new[] { r1 }), new LOD(0.01f, new[] { r2 }) }); lg.fadeMode = LODFadeMode.CrossFade; lg.animateCrossFading = true; lg.RecalculateBounds();
            var ld = root.AddComponent<BuildingLodDistances>(); ld.lod0M = 60f; ld.lod1M = 400f; PrefabUtility.SaveAsPrefabAsset(root, dir + ".prefab"); UnityEngine.Object.DestroyImmediate(root); AssetDatabase.SaveAssets();
            int labelTris = f.label?.Tris ?? 0, draws = mats.Count; var row = new Row { design = c.design, prefab = dir + ".prefab", lod1 = a.Tris + labelTris, lod2 = b.Tris, drawsAfter = draws, streetAfter = draws, insideAfter = 0, materialsAfter = draws, standInOnly = true, changes = f.left.Select(s => "near, left out: " + s).Concat(f.leftFar.Select(s => "far, left out: " + s)).ToList() };
            var tmp = UnityEngine.Object.Instantiate(orig); foreach (var d in tmp.GetComponentsInChildren<InspectionDoor>(true)) if (d.kind != InspectionDoor.Kind.Seat) d.CloseNow(); var rs = tmp.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<MeshFilter>()?.sharedMesh).ToList(); row.renderersBefore = rs.Count; row.drawsBefore = rs.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.subMeshCount); row.extBefore = rs.Sum(r => D.Tris(r.GetComponent<MeshFilter>().sharedMesh));
            var objs = rs.Select(r => Read(r, Matrix4x4.identity)).ToList(); var shell = D.Shell(tmp); UnityEngine.Object.DestroyImmediate(tmp); _r.rows.Add(row);
            var mv = objs.SelectMany(o => o.pieces).SelectMany(p => p.v).ToList(); float top = mv.Max(v => v.y), made = a.v.Max(v => v.y), ax = Mathf.Min(mv.Min(v => v.x), (float)-c.plotX1) - 0.15f, bx = Mathf.Max(mv.Max(v => v.x), (float)-c.plotX0) + 0.15f, az = Mathf.Min(mv.Min(v => v.z), (float)-c.plotY1) - 0.15f, bz = Mathf.Max(mv.Max(v => v.z), (float)-c.plotY0) + 0.15f; bool fits = a.v.All(v => v.x > ax && v.x < bx && v.z > az && v.z < bz);
            Check("FB-08 " + id, $"Stand-in: at most {StandInNear} triangles near and {StandInFar} far, {(station ? "two draws (the lettering)" : "one draw")}, no wider than its plot and model, its height within 0.6 m of the model's; approved asset untouched", row.lod1 <= StandInNear && b.Tris <= StandInFar && draws <= (station ? 2 : 1) && fits && Mathf.Abs(top - made) < 0.6f && WorldGen.Sha(File.ReadAllBytes(full)) == before, $"{row.drawsBefore} draws, {row.extBefore} triangles -> {draws} draw, {row.lod1} near / {b.Tris} far; height {top:F2} -> {made:F2} m; within {fits}");
            Report2(id, f, StandInNear - labelTris, StandInFar); var pic = AsObjs(a); if (f.label != null) pic.Add(f.label); Pictures(id, objs, pic, new List<Vector3>(), shell, c, row); Pictures(id + "-far", objs, AsObjs(b), new List<Vector3>(), shell, c, new Row());
        }

        /// <summary>New facades for an optimised building's distance versions; its full-detail model stays as approved.</summary>
        static void Distance(P.Contracts cs, P.Contract c)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); string id = c.design.Replace("design.", ""), dir = $"{Folder}/{id.Replace('.', '_')}"; var tg = Budget(c.type); int near = Math.Min(tg.lod1, StandInNear), far = Math.Min(tg.lod2, StandInFar); var orig = AssetDatabase.LoadAssetAtPath<GameObject>(WorldBuildings.PrefabFor(cs, c.design));
            var made = AssetDatabase.LoadAssetAtPath<GameObject>(dir + ".prefab"); if (!made) throw new Exception($"{dir}.prefab is missing: run VerifyFp1Buildings first"); var f = Facade(orig, c, near, far, false);
            foreach (var (n, vc, asset) in new[] { ("LOD1", f.near, "lod1"), ("LOD2", f.far, "lod2") }) { var m = Keep(Plain(vc, asset), $"{dir}/{asset}.asset"); var t = made.transform.Find(n); if (!t || t.GetComponent<MeshFilter>().sharedMesh != m) throw new Exception($"{dir}: {n} does not use {asset}.asset"); }
            AssetDatabase.SaveAssets(); var tmp = UnityEngine.Object.Instantiate(orig); foreach (var d in tmp.GetComponentsInChildren<InspectionDoor>(true)) if (d.kind != InspectionDoor.Kind.Seat) d.CloseNow(); var objs = tmp.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<MeshFilter>()?.sharedMesh).Select(r => Read(r, Matrix4x4.identity)).ToList(); var shell = D.Shell(tmp); UnityEngine.Object.DestroyImmediate(tmp);
            _r.rows.Add(new Row { design = c.design + " (distance versions)", prefab = dir + ".prefab", lod1 = f.near.Tris, lod2 = f.far.Tris, changes = f.left.Select(s => "near, left out: " + s).Concat(f.leftFar.Select(s => "far, left out: " + s)).ToList() }); Report2(id + " distance", f, near, far); Pictures(id + "-lod1", objs, AsObjs(f.near), new List<Vector3>(), shell, c, new Row());
        }

        /// <summary>Writes a mesh asset, keeping the same asset (and every reference to it) if it is already there.</summary>
        static Mesh Keep(Mesh m, string path)
        {
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path); if (!old) { AssetDatabase.CreateAsset(m, path); return m; }
            string n = old.name; EditorUtility.CopySerialized(m, old); old.name = n; EditorUtility.SetDirty(old); UnityEngine.Object.DestroyImmediate(m); return old;
        }

        /// <summary>The station's signs with their real pictures, as the one extra draw he allowed: both textures on one small sheet.</summary>
        static (Mesh, List<Material>) Lettering(Mesh m, Obj label, string dir)
        {
            const int W = 1024; var tex = label.pieces.Select(p => Tex(p.mat, "_BaseMap") ? AssetDatabase.GetAssetPath(Tex(p.mat, "_BaseMap")) : "").Distinct().ToList(); var at = new Dictionary<string, (int y, int h)>(); var px = new List<(Color32[] c, int h)>(); int y0 = 0;
            foreach (var t in tex)
            {
                int h = 8; var src = new Texture2D(2, 2, TextureFormat.RGBA32, false); Color32[] o;
                if (t == "") o = Enumerable.Repeat((Color32)label.pieces.First(p => !Tex(p.mat, "_BaseMap")).mat.GetColor("_BaseColor"), W * h).ToArray();
                else { src.LoadImage(File.ReadAllBytes(Path.Combine(WorldGenMap.ProjectRoot, t))); h = Mathf.Clamp(Mathf.RoundToInt(W * (float)src.height / src.width), 64, 1024); if (src.height > src.width) h = 1024; o = new Color32[W * h]; for (int y = 0; y < h; y++) for (int x = 0; x < W; x++) o[y * W + x] = src.GetPixelBilinear((x + 0.5f) / W, (y + 0.5f) / h); }
                UnityEngine.Object.DestroyImmediate(src); at[t] = (y0, h); px.Add((o, h)); y0 += h;
            }
            var sheet = new Texture2D(W, y0, TextureFormat.RGBA32, false); foreach (var (c, i) in px.Select((c, i) => (c, i))) sheet.SetPixels32(0, at[tex[i]].y, W, c.h, c.c); string png = dir + "/lettering.png"; File.WriteAllBytes(Path.Combine(WorldGenMap.ProjectRoot, png), sheet.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(sheet); AssetDatabase.ImportAsset(png);
            var ti = (TextureImporter)AssetImporter.GetAtPath(png); ti.maxTextureSize = 1024; ti.mipmapEnabled = true; ti.SaveAndReimport(); string mp = dir + "/Lettering.mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(mp); if (!mat) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")), mp); mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png)); mat.SetColor("_BaseColor", Color.white); EditorUtility.SetDirty(mat);
            var v = m.vertices.ToList(); var n = m.normals.ToList(); var uv = new List<Vector4>(); m.GetUVs(0, uv); var col = m.colors.ToList(); var t2 = new List<int>();
            foreach (var p in label.pieces) { var (ty, th) = at[Tex(p.mat, "_BaseMap") ? AssetDatabase.GetAssetPath(Tex(p.mat, "_BaseMap")) : ""]; foreach (int i in p.t) { t2.Add(v.Count); v.Add(p.v[i] + p.n[i] * 0.02f); n.Add(p.n[i]); uv.Add(new Vector4(Mathf.Clamp(p.uv[i].x, 0.002f, 0.998f), (ty + Mathf.Clamp(p.uv[i].y, 0.004f, 0.996f) * th) / y0, 0, 0)); col.Add(Color.white); } }
            var o2 = new Mesh { name = "near" }; o2.SetVertices(v); o2.SetNormals(n); o2.SetUVs(0, uv); o2.SetColors(col); o2.subMeshCount = 2; o2.SetTriangles(m.triangles, 0); o2.SetTriangles(t2, 1); o2.RecalculateBounds(); return (o2, new List<Material> { _mat, mat });
        }
    }
}
#endif
