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
    /// Stand-ins and distance versions (FP1.1): the building's own outline as plain blocks. From above, every 25 cm (coarser
    /// if needed) the roof height is read; where a person can walk outdoors under something (an arcade, a gateway, a balcony) the
    /// block starts at its underside, and a courtyard stays open. Faces take the average colour of what they stand for;
    /// windows, doors and shutters are flat panels where they are on the building. One mesh, the shared surface material.
    /// </summary>
    public static partial class FPSKitFp1Buildings
    {
        sealed class Grid
        {
            public int nx, nz; public float s, x0, z0, x1, z1, quant; public float[,] top, low;   // low: underside where one can walk below, else the ground
            public bool Solid(int i, int j) => i >= 0 && j >= 0 && i < nx && j < nz && top[i, j] > low[i, j] + 0.05f;
            public bool Inside(Vector3 p) { int i = Mathf.FloorToInt((p.x - x0) / s), j = Mathf.FloorToInt((p.z - z0) / s); return Solid(i, j) && p.y < top[i, j] && p.y > low[i, j]; }
        }

        /// <summary>Plan cells (25 cm) where a person standing on the ground is outdoors: reached from the plot's edge with the
        /// house doors shut and the gates open.</summary>
        static HashSet<(int, int)> Outdoors(GameObject go, P.Contract c, out Dictionary<(int, int), float> floor)
        {
            foreach (var d in go.GetComponentsInChildren<InspectionDoor>(true)) { if (d.Noun == "gate") d.OpenNow(); else d.CloseNow(); }
            Physics.SyncTransforms(); float x0 = (float)-c.plotX1, z0 = (float)-c.plotY1; int nx = Mathf.CeilToInt((float)c.width / 0.25f), nz = Mathf.CeilToInt((float)c.depth / 0.25f);
            var f = floor = new Dictionary<(int, int), float>(); var res = new HashSet<(int, int)>(); var q = new Queue<(int, int, float)>();
            bool Free(int i, int j, float from, out float y)
            {
                y = 0; var p = new Vector3(x0 + (i + 0.5f) * 0.25f, from + 1.2f, z0 + (j + 0.5f) * 0.25f);
                if (!Physics.Raycast(p, Vector3.down, out var h, 1.8f, ~0, QueryTriggerInteraction.Ignore)) return false; y = h.point.y;
                return Mathf.Abs(y - from) < 0.35f && y < 1.6f && !Physics.CheckCapsule(h.point + Vector3.up * 0.4f, h.point + Vector3.up * 1.6f, 0.12f, ~0, QueryTriggerInteraction.Ignore);
            }
            for (int i = 0; i < nx; i++) foreach (int j in new[] { 0, nz - 1 }) q.Enqueue((i, j, 0.15f)); for (int j = 0; j < nz; j++) foreach (int i in new[] { 0, nx - 1 }) q.Enqueue((i, j, 0.15f));
            while (q.Count > 0)
            {
                var (i, j, y0) = q.Dequeue(); if (i < 0 || j < 0 || i >= nx || j >= nz || res.Contains((i, j)) || !Free(i, j, y0, out float y)) continue;
                res.Add((i, j)); f[(i, j)] = y; q.Enqueue((i + 1, j, y)); q.Enqueue((i - 1, j, y)); q.Enqueue((i, j + 1, y)); q.Enqueue((i, j - 1, y));
            }
            return res;
        }

        static Grid Outline(P.Contract c, HashSet<(int, int)> outdoors, Dictionary<(int, int), float> floor, float s, float quant)
        {
            var g = new Grid { s = s, quant = quant, x0 = (float)-c.plotX1, z0 = (float)-c.plotY1, x1 = (float)-c.plotX0, z1 = (float)-c.plotY0, nx = Mathf.CeilToInt((float)c.width / s - 0.01f), nz = Mathf.CeilToInt((float)c.depth / s - 0.01f) }; g.top = new float[g.nx, g.nz]; g.low = new float[g.nx, g.nz];
            float Q(float y) => Mathf.Round(y / quant) * quant; int mask = 1 << ViewLayer;
            for (int i = 0; i < g.nx; i++)
                for (int j = 0; j < g.nz; j++)
                {
                    var tops = new List<float>(); int open = 0, n = 0; var under = new List<float>();
                    for (int a = 0; a < 2; a++) for (int b = 0; b < 2; b++)
                        {
                            float x = g.x0 + (i + 0.25f + 0.5f * a) * s, z = g.z0 + (j + 0.25f + 0.5f * b) * s; n++;
                            tops.Add(Physics.Raycast(new Vector3(x, 30, z), Vector3.down, out var h, 31f, mask) ? h.point.y : 0f);
                            var cell = (Mathf.FloorToInt((x - g.x0) / 0.25f), Mathf.FloorToInt((z - g.z0) / 0.25f)); if (!outdoors.Contains(cell)) continue; open++;
                            Physics.queriesHitBackfaces = true; if (Physics.Raycast(new Vector3(x, floor[cell] + 1.7f, z), Vector3.up, out var u, 30f, mask)) under.Add(u.point.y); Physics.queriesHitBackfaces = false;
                        }
                    tops.Sort(); float t = Q(tops[n - 1] < 2.6f ? tops[n - 1] : tops[n / 2]);   // a thin garden wall counts in full if (t < 0.4f) t = 0f;
                    if (open * 2 > n) { if (under.Count * 2 <= open) { g.top[i, j] = g.low[i, j] = 0; continue; } under.Sort(); g.low[i, j] = Q(under[under.Count / 2]); }
                    g.top[i, j] = Mathf.Max(t, g.low[i, j]);
                }
            return g;
        }

        static Color? Sample(Vector3 from, Vector3 dir, List<(Piece p, int k)> ix, Dictionary<Material, Color> avg)
        {
            if (!Physics.Raycast(from, dir, out var h, 3f, 1 << ViewLayer)) return null; var m = ix[h.triangleIndex].p.mat; if (!avg.TryGetValue(m, out var c)) avg[m] = c = Avg(m); return c;
        }

        /// <summary>The outline as blocks: rectangles of equal height merged, faces only where they show, then the openings' panels,
        /// biggest first, up to the triangle limit.</summary>
        static D.VC Blocks(Grid g, List<(Piece p, int k)> ix, List<(Bounds b, Color c)> panels, int max, Color wall)
        {
            var vc = new D.VC(); var avg = new Dictionary<Material, Color>(); float X(int i) => Mathf.Min(g.x0 + i * g.s, g.x1); float Z(int j) => Mathf.Min(g.z0 + j * g.s, g.z1);
            Color Mix(IEnumerable<Color?> cs) { var l = cs.Where(x => x.HasValue).Select(x => x.Value).ToList(); if (l.Count == 0) return wall; float r = 0, gg = 0, b = 0; foreach (var c in l) { r += c.r; gg += c.g; b += c.b; } return new Color(r / l.Count, gg / l.Count, b / l.Count, 1); }
            void Flat(Func<int, int, float> h, bool up)
            {
                var done = new bool[g.nx, g.nz];
                for (int j = 0; j < g.nz; j++) for (int i = 0; i < g.nx; i++)
                    {
                        if (done[i, j] || !g.Solid(i, j) || (!up && g.low[i, j] <= 0)) continue; float y = h(i, j); int w = 1, d = 1;
                        bool Same(int a, int b) => a < g.nx && b < g.nz && !done[a, b] && g.Solid(a, b) && (up || g.low[a, b] > 0) && Mathf.Abs(h(a, b) - y) < 0.01f;
                        while (Same(i + w, j)) w++; while (Enumerable.Range(i, w).All(a => Same(a, j + d))) d++; for (int a = i; a < i + w; a++) for (int b = j; b < j + d; b++) done[a, b] = true;
                        Vector3 p00 = new Vector3(X(i), y, Z(j)), p10 = new Vector3(X(i + w), y, Z(j)), p11 = new Vector3(X(i + w), y, Z(j + d)), p01 = new Vector3(X(i), y, Z(j + d)); var mid = (p00 + p11) / 2;
                        var col = Sample(mid + (up ? Vector3.up : Vector3.down) * 0.8f, up ? Vector3.down : Vector3.up, ix, avg) ?? wall; if (up) vc.Quad(p00, p01, p11, p10, col); else vc.Quad(p00, p10, p11, p01, col);
                    }
            }
            Flat((i, j) => g.top[i, j], true); Flat((i, j) => g.low[i, j], false);
            // sides: along each grid line, the exposed height next to a lower or open neighbour
            void Side(bool alongX, int line, int sign)
            {
                int n = alongX ? g.nx : g.nz; (float lo, float hi)[] Run()
                {
                    var r = new (float, float)[n];
                    for (int a = 0; a < n; a++)
                    {
                        int i = alongX ? a : line, j = alongX ? line : a, i2 = alongX ? a : line + sign, j2 = alongX ? line + sign : a; if (!g.Solid(i, j)) continue; float lo = g.low[i, j], hi = g.top[i, j];
                        if (g.Solid(i2, j2)) { float nl = g.low[i2, j2], nh = g.top[i2, j2]; if (nh >= hi && nl <= lo) continue; if (nh < hi && nl <= lo) lo = Mathf.Max(lo, nh); else if (nh >= hi) hi = Mathf.Min(hi, Mathf.Max(nl, lo)); }
                        if (hi > lo + 0.02f) r[a] = (lo, hi);
                    }
                    return r;
                }
                var run = Run();
                for (int a = 0; a < n;)
                {
                    if (run[a].hi <= run[a].lo) { a++; continue; } int e = a + 1; while (e < n && Mathf.Abs(run[e].hi - run[a].hi) < 0.01f && Mathf.Abs(run[e].lo - run[a].lo) < 0.01f) e++;
                    float at = (alongX ? Z(line + (sign > 0 ? 1 : 0)) : X(line + (sign > 0 ? 1 : 0))), lo = run[a].lo, hi = run[a].hi; var dir = alongX ? new Vector3(0, 0, sign) : new Vector3(sign, 0, 0);
                    Vector3 V(int k, float y) => alongX ? new Vector3(X(k), y, at) : new Vector3(at, y, Z(k));
                    var col = Mix(from u in new[] { 0.15f, 0.4f, 0.6f, 0.85f } from v in new[] { 0.3f, 0.55f, 0.85f } select Sample(Vector3.Lerp(V(a, Mathf.Lerp(lo, hi, v)), V(e, Mathf.Lerp(lo, hi, v)), u) + dir * 0.6f, -dir, ix, avg));
                    Vector3 q0 = V(a, lo), q1 = V(a, hi), q2 = V(e, hi), q3 = V(e, lo); if (alongX ? sign < 0 : sign > 0) vc.Quad(q0, q1, q2, q3, col); else vc.Quad(q3, q2, q1, q0, col); a = e;
                }
            }
            for (int j = 0; j < g.nz; j++) { Side(true, j, 1); Side(true, j, -1); } for (int i = 0; i < g.nx; i++) { Side(false, i, 1); Side(false, i, -1); }
            foreach (var (b, col) in panels.OrderByDescending(p => p.b.size.y * Mathf.Max(p.b.size.x, p.b.size.z)))
            {
                bool thinX = b.size.x < b.size.z; int made = 0;
                foreach (int sign in new[] { -1, 1 })
                {
                    if (vc.Tris + 2 > max) break; var dir = thinX ? new Vector3(sign, 0, 0) : new Vector3(0, 0, sign); var p = b.center; bool was = g.Inside(p); if (!was && !Enumerable.Range(-8, 17).Any(u => g.Inside(p + dir * (0.05f * u))) && !Enumerable.Range(-4, 9).Any(u => g.Inside(p + (thinX ? Vector3.forward : Vector3.right) * ((thinX ? b.size.z : b.size.x) / 8 + 0.1f) * u))) continue; float k = 0; for (; k < 0.8f && g.Inside(p + dir * k); k += 0.02f) { }
                    if (k >= 0.8f || (!was && made > 0)) continue; p += dir * (k + 0.03f); float y0 = b.min.y, y1 = b.max.y, hw = (thinX ? b.size.z : b.size.x) / 2; var r = thinX ? new Vector3(0, 0, hw) : new Vector3(hw, 0, 0);
                    Vector3 a0 = new Vector3(p.x, y0, p.z) - r, a1 = new Vector3(p.x, y1, p.z) - r, a2 = new Vector3(p.x, y1, p.z) + r, a3 = new Vector3(p.x, y0, p.z) + r;
                    if (thinX ? sign > 0 : sign < 0) vc.Quad(a0, a1, a2, a3, col); else vc.Quad(a3, a2, a1, a0, col); made++;
                }
            }
            return vc;
        }

        /// <summary>Near, far and farthest outline of a design, each inside its own triangle limit.</summary>
        static (D.VC near, D.VC far, D.VC block) Massing(GameObject orig, P.Contract c, int near, int far, int block)
        {
            var go = UnityEngine.Object.Instantiate(orig); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var outdoors = Outdoors(go, c, out var floor); var rs = go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<MeshFilter>()?.sharedMesh).ToList(); var shell = D.Shell(go);
            // the building itself becomes blocks; trees, sheets on posts (pergolas, shades, solar roofs) and tanks keep their own shape
            string[] body = { "Walls", "Compound_Wall", "Roof", "Slab", "Parapet", "Floor", "Plinth", "Foundation", "Stair", "Steps", "Column", "tiles", "Mumty", "Ground" };
            bool Sheet(MeshRenderer r) => r.name.ToLowerInvariant().Contains("canopy") && !r.name.Contains("tiles"); bool Own(MeshRenderer r) => Sheet(r) || r.name.Contains("Trees") || r.name.Contains("water_tank") || r.name.Contains("sign_pylon") || r.name.Contains("Sign_Fascia") || r.name.Contains("sign_board_shop");
            var objs = rs.Where(r => !Own(r) && body.Any(w => r.name.Contains(w))).Select(r => Read(r, Matrix4x4.identity)).ToList();
            var wall = rs.Where(r => r.name.Contains("_Exterior_Walls")).SelectMany(r => r.sharedMaterials.Take(1)).Select(Avg).DefaultIfEmpty(new Color(0.75f, 0.68f, 0.58f)).First();
            var own = rs.Where(Own).OrderByDescending(r => r.bounds.size.sqrMagnitude).ToList();
            D.VC Extras(int treeTris, int max)
            {
                var v = new D.VC();
                foreach (var r in own)
                {
                    if (v.Tris + 12 > max) break; var b = r.bounds;
                    if (!r.name.Contains("Trees")) { if (Sheet(r)) b.SetMinMax(new Vector3(b.min.x, b.max.y - 0.15f, b.min.z), b.max); v.Box(b, Avg(r.sharedMaterials.OrderByDescending(m => m && m.name.Contains("pv") ? 1 : 0).First()), Sheet(r)); continue; }
                    var o = Read(r, Matrix4x4.identity); foreach (float l in new[] { 0.05f, 0.15f, 0.4f, 1f }) if (o.Tris > treeTris) Simplify(o, l, treeTris); if (v.Tris + o.Tris > max) continue;
                    foreach (var q in o.pieces) { var col = Avg(q.mat); for (int k = 0; k + 2 < q.t.Count; k += 3) for (int e = 0; e < 3; e++) { v.t.Add(v.v.Count); v.v.Add(q.v[q.t[k + e]]); v.n.Add(q.n[q.t[k + e]]); v.c.Add(col); } }
                }
                return v;
            }
            var open = new List<Bounds>();
            foreach (var r in rs.Where(r => D.OpeningWords.Any(w => r.name.Contains(w)) && !r.name.Contains("_cab_")))
            {
                var b = r.bounds; if (b.size.y < 0.5f || Mathf.Min(b.size.x, b.size.z) > 0.9f) continue; bool edge = b.min.x < shell.min.x + 0.6f || b.max.x > shell.max.x - 0.6f || b.min.z < shell.min.z + 0.6f || b.max.z > shell.max.z - 0.6f || outdoors.Any(o => new Bounds(new Vector3(-(float)c.plotX1 + (o.Item1 + 0.5f) * 0.25f, b.center.y, -(float)c.plotY1 + (o.Item2 + 0.5f) * 0.25f), Vector3.one).Intersects(b)); if (!edge) continue;
                int k = open.FindIndex(m => m.Intersects(b)); if (k >= 0) { var m = open[k]; m.Encapsulate(b); if (Mathf.Min(m.size.x, m.size.z) < 1f) { open[k] = m; continue; } } open.Add(b);
            }
            foreach (var k in go.GetComponentsInChildren<Collider>(true)) k.enabled = false; var solid = Solid(objs, out var ix);
            var glass = new Color(0.16f, 0.18f, 0.2f); var shut = new Color(0.42f, 0.36f, 0.3f); var panels = open.Select(b => (b, b.min.y < 1.2f && b.size.y > 1.6f ? shut : glass)).ToList();
            D.VC Make(int max, int forBlocks, D.VC extra, bool withPanels)
            {
                D.VC v = null; foreach (var (s, q) in new[] { (0.25f, 0.15f), (0.25f, 0.3f), (0.5f, 0.3f), (0.5f, 0.6f), (0.75f, 0.9f), (1f, 1.5f), (1.5f, 2f), (2f, 3f), (3f, 3f) })
                { var g = Outline(c, outdoors, floor, s, q); v = Blocks(g, ix, new List<(Bounds, Color)>(), 0, wall); if (v.Tris > forBlocks) continue; if (withPanels) v = Blocks(g, ix, panels, max - extra.Tris, wall); break; }
                int o = v.v.Count; v.v.AddRange(extra.v); v.n.AddRange(extra.n); v.c.AddRange(extra.c); v.t.AddRange(extra.t.Select(i => i + o)); return v;
            }
            var res = (Make(near, near / 2, Extras(60, near / 5), true), Make(far, far / 2, Extras(16, far / 3), true), Make(block, block, new D.VC(), false)); UnityEngine.Object.DestroyImmediate(solid); UnityEngine.Object.DestroyImmediate(go); return res;
        }

        const int StandInNear = 700, StandInFar = 160;

        /// <summary>The stand-in of a design that is not optimised (FP1: doors shut, the approved model untouched).</summary>
        static void StandIn(P.Contracts cs, P.Contract c)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); string path = WorldBuildings.PrefabFor(cs, c.design), full = Path.Combine(WorldGenMap.ProjectRoot, path), before = WorldGen.Sha(File.ReadAllBytes(full)), id = c.design.Replace("design.", ""), dir = $"{Folder}/{id.Replace('.', '_')}_standin"; Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, dir));
            var orig = AssetDatabase.LoadAssetAtPath<GameObject>(path); var (a, b, _) = Massing(orig, c, StandInNear, StandInFar, 60); var root = new GameObject(c.design + " (stand-in)");
            Renderer Put(string n, D.VC vc) { var m = Plain(vc, n); AssetDatabase.CreateAsset(m, $"{dir}/{n}.asset"); var g = new GameObject(n); g.transform.SetParent(root.transform, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = _mat; return r; }
            var r1 = Put("near", a); var r2 = Put("far", b); r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; var lg = root.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(0.1f, new[] { r1 }), new LOD(0.01f, new[] { r2 }) }); lg.fadeMode = LODFadeMode.CrossFade; lg.animateCrossFading = true; lg.RecalculateBounds();
            var ld = root.AddComponent<BuildingLodDistances>(); ld.lod0M = 60f; ld.lod1M = 400f; PrefabUtility.SaveAsPrefabAsset(root, dir + ".prefab"); UnityEngine.Object.DestroyImmediate(root); AssetDatabase.SaveAssets();
            var row = new Row { design = c.design, prefab = dir + ".prefab", lod1 = a.Tris, lod2 = b.Tris, drawsAfter = 1, streetAfter = 1, insideAfter = 0, materialsAfter = 1, standInOnly = true };
            var tmp = UnityEngine.Object.Instantiate(orig); var rs = tmp.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.GetComponent<MeshFilter>()?.sharedMesh).ToList(); row.renderersBefore = rs.Count; row.drawsBefore = rs.Sum(r => r.GetComponent<MeshFilter>().sharedMesh.subMeshCount); row.extBefore = rs.Sum(r => D.Tris(r.GetComponent<MeshFilter>().sharedMesh));
            var objs = rs.Select(r => Read(r, Matrix4x4.identity)).ToList(); var shell = D.Shell(tmp); UnityEngine.Object.DestroyImmediate(tmp); _r.rows.Add(row);
            float top = objs.SelectMany(o => o.pieces).SelectMany(p => p.v).Max(v => v.y), made = a.v.Max(v => v.y); var mv = objs.SelectMany(o => o.pieces).SelectMany(p => p.v).ToList(); float ax = Mathf.Min(mv.Min(v => v.x), (float)-c.plotX1) - 0.06f, bx = Mathf.Max(mv.Max(v => v.x), (float)-c.plotX0) + 0.06f, az = Mathf.Min(mv.Min(v => v.z), (float)-c.plotY1) - 0.06f, bz = Mathf.Max(mv.Max(v => v.z), (float)-c.plotY0) + 0.06f; bool fits = a.v.All(v => v.x > ax && v.x < bx && v.z > az && v.z < bz);
            Check("FB-08 " + id, $"Stand-in: at most {StandInNear} triangles near and {StandInFar} far, one draw, no wider than its plot and model, its height within 0.6 m of the model's; approved asset untouched", a.Tris <= StandInNear && b.Tris <= StandInFar && fits && Mathf.Abs(top - made) < 0.6f && WorldGen.Sha(File.ReadAllBytes(full)) == before, $"{row.drawsBefore} draws, {row.extBefore} triangles -> 1 draw, {a.Tris} near / {b.Tris} far; height {top:F2} -> {made:F2} m; within {fits}");
            Pictures(id, objs, AsObjs(a), new List<Vector3>(), shell, c, row);
        }

        static Dictionary<Color32, Material> _paint = new Dictionary<Color32, Material>();
        static List<Obj> AsObjs(D.VC vc)
        {
            var o = new Obj { name = "stand-in" };
            for (int k = 0; k + 2 < vc.t.Count; k += 3) { Color32 c = vc.c[vc.t[k]]; if (!_paint.TryGetValue(c, out var m) || !m) _paint[c] = m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c }; var p = o.pieces.FirstOrDefault(x => x.mat == m); if (p == null) o.pieces.Add(p = new Piece { mat = m }); for (int q = 0; q < 3; q++) { p.t.Add(p.v.Count); p.v.Add(vc.v[vc.t[k + q]]); p.n.Add(vc.n[vc.t[k + q]]); p.uv.Add(Vector2.zero); } }
            return new List<Obj> { o };
        }
    }
}
#endif
