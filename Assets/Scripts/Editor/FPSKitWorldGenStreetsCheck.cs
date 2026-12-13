#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using V2 = FPSKit.EditorTools.WorldGenStreets.V2;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G3a validation that needs no Unity: the street network, its lane and pedestrian graphs, and the tessellated cells.
    /// Shared by <c>FPSKitWorldGenG3a.Verify</c> (on the Studio) and a plain .NET harness, so the geometry can be checked in
    /// seconds without a Unity process. Every check states its measured value; none is weakened to pass.
    /// </summary>
    public static class WorldGenStreetsCheck
    {
        /// <summary>A check's outcome. <c>held</c>: not passed, because of the frozen M4 layout (a decision for Ishaan, not
        /// a G3a defect); listed in the report, never counted as a pass.</summary>
        [Serializable] public class Result { public string id, name; public bool pass, held; public string status, detail; }

        [Serializable] public class DPiece { public string id, kind, sub; public int rgb; public double[] poly; }
        [Serializable] public class DWall { public string id, kind, sub; public double[] ab; public double[] h; }
        [Serializable] public class DTurn { public string connector, node, vehicle, turn; public bool ok, encroach; public double R; public double[] path; public double[] heading; public double L, W, ro; }
        [Serializable] public class DSection { public string name; public double x0, z0, x1, z1; public double[] s, terrain, surface; }
        [Serializable] public class DTile { public string tile; public int roadTris, junctionTris, pavementTris, pavingTris, bridgeTris, decoTris, solidVerts, decoVerts, elements; public long bytesEstimate; }
        [Serializable] public class DRoute { public string id, name, from, to; public double m4LengthM, graphLengthM; public double[] path; }
        [Serializable] public class DGap { public double x, z, step; public string piece, why; }
        [Serializable]
        public class Dump
        {
            public string inputHash, graphHash, baseline, drivingSide;
            public double ox, oz, size, abutmentEndX;
            public List<DPiece> pieces = new List<DPiece>();
            public List<DWall> walls = new List<DWall>();
            public RoadGraph graph;
            public List<DTurn> turns = new List<DTurn>();
            public List<DSection> sections = new List<DSection>();
            public List<DTile> tiles = new List<DTile>();
            public List<DRoute> routes = new List<DRoute>();
            public List<DGap> gaps = new List<DGap>();
            public List<Result> results = new List<Result>();
            public List<string> notes = new List<string>();
            public List<string> measurements = new List<string>();
            public List<string> unlinkedEntrances = new List<string>();
        }

        // ================================================================== mesh lookup (top surface of a set of tessellations)

        public sealed class Surface
        {
            readonly List<(double ax, double ay, double az, double bx, double by, double bz, double cx, double cy, double cz)> _t = new List<(double, double, double, double, double, double, double, double, double)>();
            readonly Dictionary<long, List<int>> _b = new Dictionary<long, List<int>>();
            const double B = 4;
            public Surface(IEnumerable<WorldGenStreets.Tess> ts)
            {
                foreach (var t in ts)
                    for (int k = 0; k < t.tri.Count; k += 3)
                    {
                        int a = t.tri[k] * 3, b = t.tri[k + 1] * 3, c = t.tri[k + 2] * 3;
                        var tr = (t.v[a], t.v[a + 1], t.v[a + 2], t.v[b], t.v[b + 1], t.v[b + 2], t.v[c], t.v[c + 1], t.v[c + 2]);
                        // up-facing only (walls and the soffit are not walking or driving surfaces)
                        double ux = tr.Item4 - tr.Item1, uz = tr.Item6 - tr.Item3, vx = tr.Item7 - tr.Item1, vz = tr.Item9 - tr.Item3;
                        double ny = uz * vx - ux * vz;
                        if (ny <= 1e-9) continue;
                        int id = _t.Count; _t.Add(tr);
                        double x0 = Math.Min(tr.Item1, Math.Min(tr.Item4, tr.Item7)), x1 = Math.Max(tr.Item1, Math.Max(tr.Item4, tr.Item7));
                        double z0 = Math.Min(tr.Item3, Math.Min(tr.Item6, tr.Item9)), z1 = Math.Max(tr.Item3, Math.Max(tr.Item6, tr.Item9));
                        for (long i = (long)Math.Floor(x0 / B); i <= (long)Math.Floor(x1 / B); i++)
                            for (long j = (long)Math.Floor(z0 / B); j <= (long)Math.Floor(z1 / B); j++)
                            { long key = i * 2000003 + j; if (!_b.TryGetValue(key, out var l)) _b[key] = l = new List<int>(); l.Add(id); }
                    }
            }
            public int Count => _t.Count;
            /// <summary>The highest surface at (x, z), or NaN.</summary>
            public double At(double x, double z)
            {
                long key = (long)Math.Floor(x / B) * 2000003 + (long)Math.Floor(z / B);
                if (!_b.TryGetValue(key, out var l)) return double.NaN;
                double best = double.NaN;
                foreach (var id in l)
                {
                    var t = _t[id];
                    double d = (t.Item6 - t.Item9) * (t.Item1 - t.Item7) + (t.Item7 - t.Item4) * (t.Item3 - t.Item9);
                    if (Math.Abs(d) < 1e-14) continue;
                    double w1 = ((t.Item6 - t.Item9) * (x - t.Item7) + (t.Item7 - t.Item4) * (z - t.Item9)) / d;
                    double w2 = ((t.Item9 - t.Item3) * (x - t.Item7) + (t.Item1 - t.Item7) * (z - t.Item9)) / d;
                    double w3 = 1 - w1 - w2;
                    if (w1 < -1e-7 || w2 < -1e-7 || w3 < -1e-7) continue;
                    double y = w1 * t.Item2 + w2 * t.Item5 + w3 * t.Item8;
                    if (double.IsNaN(best) || y > best) best = y;
                }
                return best;
            }
        }

        // ================================================================== the checks

        public sealed class Input
        {
            public WorldGenStreets.Network net;
            public WorldGenMap.Map map;
            public HashSet<string> frozenIds;                            // the M4 registry (stable ids)
            public Dictionary<(int ci, int cj), (WorldGenStreets.Tess solid, WorldGenStreets.Tess deco)> cells;   // 6 x 6, local indices
            public Func<WorldGenStreets.Network> rebuildShuffled;        // the same input in another order
            public Func<WorldGenStreets.Network> rebuild;                // the same input again
        }

        /// <summary>WORLD-008: on which side of its own direction of travel each lane runs (left of the segment's centreline
        /// when looking along the lane = left-hand traffic). Lanes on the centreline (single shared lanes) count as centre.</summary>
        public static (int left, int right, int centre) TrafficSides(RoadGraph g)
        {
            var segs = g.segments.ToDictionary(s => s.id);
            int l = 0, r = 0, c = 0;
            foreach (var ln in g.lanes)
            {
                if (!segs.TryGetValue(ln.segment, out var sg) || ln.pts == null || ln.pts.Length < 6 || sg.pts.Length < 6) continue;
                int n = ln.pts.Length / 3;
                double ax = ln.pts[0], az = ln.pts[2], bx = ln.pts[(n - 1) * 3], bz = ln.pts[(n - 1) * 3 + 2];
                double mx = ln.pts[(n / 2) * 3], mz = ln.pts[(n / 2) * 3 + 2];
                // nearest point on the segment's centreline
                double best = double.MaxValue, px = 0, pz = 0;
                for (int k = 0; k + 1 < sg.pts.Length / 3; k++)
                {
                    double x0 = sg.pts[k * 3], z0 = sg.pts[k * 3 + 2], x1 = sg.pts[k * 3 + 3], z1 = sg.pts[k * 3 + 5];
                    double dx = x1 - x0, dz = z1 - z0, L2 = dx * dx + dz * dz;
                    double t = L2 < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((mx - x0) * dx + (mz - z0) * dz) / L2));
                    double qx = x0 + t * dx, qz = z0 + t * dz, d2 = (mx - qx) * (mx - qx) + (mz - qz) * (mz - qz);
                    if (d2 < best) { best = d2; px = qx; pz = qz; }
                }
                double ux = bx - ax, uz = bz - az;
                double side = (mx - px) * -uz + (mz - pz) * ux;   // > 0: the lane lies to the left of its own travel
                double ul = Math.Sqrt(ux * ux + uz * uz);
                if (ul < 1e-9 || Math.Abs(side) / ul < 0.05) c++; else if (side > 0) l++; else r++;
            }
            return (l, r, c);
        }

        public static string GraphHash(RoadGraph g)
        {
            var b = new WorldGen.Bytes().S(g.drivingSide).S(g.baseline);
            foreach (var n in g.nodes) b.S(n.id).S(n.kind).D(n.x).D(n.y).D(n.z).Ss(n.segments);
            foreach (var s in g.segments) b.S(s.id).S(s.roadId).S(s.cls).S(s.speedClass).S(s.fromNode).S(s.toNode).Ds(s.pts).F(s.width).F(s.carriageway).F(s.footway).I((int)s.access).S(s.structure).F(s.minClearanceM);
            foreach (var l in g.lanes) b.S(l.id).S(l.segment).I(l.dir).I(l.index).F(l.width).F(l.speedKmh).I((int)l.access).S(l.fromNode).S(l.toNode).Ds(l.pts);
            foreach (var c in g.connectors) b.S(c.id).S(c.turn).I((int)c.permitted).F(c.radiusM).B(c.encroaches).Ds(c.pts);
            foreach (var c in g.crossings) b.S(c.id).S(c.segment).D(c.x).D(c.z).S(c.kind).B(c.tactile).B(c.signal);
            foreach (var p in g.pedNodes) b.S(p.id).S(p.kind).S(p.refId).D(p.x).D(p.y).D(p.z);
            foreach (var p in g.pedLinks) b.S(p.id).S(p.a).S(p.b).S(p.kind).F(p.widthM).F(p.lengthM).F(p.maxGrade).B(p.stepFree).S(p.refId);
            return WorldGen.Sha(b.Done());
        }

        public static Dump Run(Input inp)
        {
            var n = inp.net; var g = n.Graph; var dump = new Dump
            {
                inputHash = n.InputHash, graphHash = GraphHash(g), baseline = g.baseline, drivingSide = g.drivingSide, graph = g,
                ox = n.ox, oz = n.oz, size = n.size, abutmentEndX = n.AbutmentEndX,
            };
            var R = dump.results;
            void Check(string id, string name, bool pass, string detail, string status = null) =>
                R.Add(new Result { id = id, name = name, pass = pass, status = status ?? (pass ? "PASS" : "FAIL"), detail = detail });
            void Held(string id, string name, string detail) => R.Add(new Result { id = id, name = name, pass = false, held = true, status = "HELD (frozen M4 layout: decision needed)", detail = detail });
            var solid = new Surface(inp.cells.Values.Select(c => c.solid));
            double Terr(double x, double z) => n.TerrainTri(x, z);
            bool InArea(double x, double z) => x >= n.ox - 1e-6 && x <= n.ox + n.size + 1e-6 && z >= n.oz - 1e-6 && z <= n.oz + n.size + 1e-6;

            // ---- 1 + 2: seams between cells (and so tiles): each side's mesh is the network's surface on that side, and the
            // two meshes give the same height on the seam line itself
            {
                int samples = 0, cover = 0, tileSamples = 0; double maxD = 0, maxTile = 0, maxSide = 0; var where = new List<string>();
                var per = inp.cells.ToDictionary(kv => kv.Key, kv => new Surface(new[] { kv.Value.solid }));
                double NetTop(double x, double z)
                {
                    var p = new V2(x, z); double best = double.NaN;
                    foreach (var pc in n.PiecesNear(p))
                        if (pc.kind != "deco" && pc.sub != "soffit" && WorldGenStreets.Inside(pc.poly, p)) { double h = n.Height(pc.rule, p); if (double.IsNaN(best) || h > best) best = h; }
                    return best;
                }
                for (int ci = 0; ci < 6; ci++)
                    for (int cj = 0; cj < 6; cj++)
                        foreach (var (di, dj) in new[] { (1, 0), (0, 1) })
                        {
                            if (!per.ContainsKey((ci + di, cj + dj))) continue;
                            var A = per[(ci, cj)]; var Bs = per[(ci + di, cj + dj)];
                            bool tileLine = di == 1 ? (ci + 1) % 2 == 0 : (cj + 1) % 2 == 0;
                            double lx = n.ox + (ci + 1) * 128, lz = n.oz + (cj + 1) * 128;
                            for (double s = 0.05; s < 128; s += 0.25)
                            {
                                double x = di == 1 ? lx : n.ox + ci * 128 + s, z = di == 1 ? n.oz + cj * 128 + s : lz;
                                samples++; if (tileLine) tileSamples++;
                                foreach (var (surf, sg) in new[] { (A, -1.0), (Bs, 1.0) })
                                {
                                    double px = x + di * sg * 0.01, pz = z + dj * sg * 0.01;
                                    double m = surf.At(px, pz), e = NetTop(px, pz);
                                    if (double.IsNaN(m) != double.IsNaN(e)) { cover++; if (where.Count < 4) where.Add($"{px:F2},{pz:F2}"); }
                                    else if (!double.IsNaN(m)) maxSide = Math.Max(maxSide, Math.Abs(m - e));
                                }
                                double ha = A.At(x, z), hb = Bs.At(x, z);
                                if (double.IsNaN(ha) || double.IsNaN(hb)) continue;
                                double d = Math.Abs(ha - hb); maxD = Math.Max(maxD, d); if (tileLine) maxTile = Math.Max(maxTile, d);
                            }
                        }
                Check("G3A-01", "Continuity across tiles and cells: on both sides of every seam the cell's mesh is exactly the network's surface (nothing missing, nothing extra)",
                      cover == 0 && maxSide < 0.002, $"{samples} seam samples ({tileSamples} on tile seams), 1 cm each side: {cover} coverage mismatches{(where.Count > 0 ? " at " + string.Join(" ", where) : "")}, height vs network max {maxSide * 1000:F2} mm");
                Check("G3A-02", "Matching elevations: the two cells' meshes agree on the seam line (<= 1 mm)", maxD <= 0.001, $"max step {maxD * 1000:F3} mm (tile seams {maxTile * 1000:F3} mm)");
            }

            // ---- 3: road surfaces follow the terrain (draped pieces exactly at their rule; nothing buried, nothing floating)
            {
                double maxErr = 0, minAbove = double.MaxValue, maxAbove = 0, deckBuried = 0; int samples = 0, missing = 0;
                foreach (var pc in n.Pieces.Where(p => p.kind != "deco" && p.sub != "soffit" && p.sub != "parapet"))
                {
                    var c = new V2(pc.poly.Average(p => p.x), pc.poly.Average(p => p.z));
                    var pts = new List<V2> { c };
                    foreach (var v in pc.poly) pts.Add(v + (c - v) * 0.02);
                    if (pc.kind == "bridge")   // the deck: every metre along and across
                        for (double x = pc.x0 + 0.5; x < pc.x1; x += 1) for (double z = pc.z0 + 0.25; z < pc.z1; z += 1) { var q = new V2(x, z); if (WorldGenStreets.Inside(pc.poly, q)) pts.Add(q); }
                    foreach (var p in pts)
                    {
                        if (!InArea(p.x, p.z)) continue;
                        double want = n.Height(pc.rule, p), got = solid.At(p.x, p.z), terr = Terr(p.x, p.z);
                        samples++;
                        if (double.IsNaN(got)) { missing++; continue; }
                        if (pc.kind != "bridge") { maxErr = Math.Max(maxErr, Math.Abs(got - want)); minAbove = Math.Min(minAbove, want - terr); maxAbove = Math.Max(maxAbove, want - terr); }
                        else deckBuried = Math.Max(deckBuried, terr - want);
                    }
                }
                Check("G3A-03", "Road-terrain alignment: draped surfaces sit 4-19 cm above their terrain triangle, exactly at their rule; the deck is never under the ground",
                      missing == 0 && maxErr < 0.003 && minAbove >= WorldGenStreets.P.Offset - 1e-6 && maxAbove <= WorldGenStreets.P.Offset + WorldGenStreets.P.KerbH + 1e-6 && deckBuried <= 0.01,
                      $"{samples} samples, {missing} not on the mesh; mesh vs rule max {maxErr * 1000:F2} mm; above terrain {minAbove:F3}..{maxAbove:F3} m; deck below ground max {deckBuried * 1000:F1} mm");
            }

            // ---- 4: gradients along every lane (class limits) and along footways (accessibility, reported)
            {
                var over = new List<string>(); double worst = 0;
                foreach (var l in g.lanes)
                {
                    var seg = g.segments.First(s => s.id == l.segment);
                    double lim = WorldGenStreets.P.Grade(seg.cls), mx = 0;
                    for (int k = 3; k + 2 < l.pts.Length; k += 3)
                    {
                        double dx = l.pts[k] - l.pts[k - 3], dz = l.pts[k + 2] - l.pts[k - 1], dy = l.pts[k + 1] - l.pts[k - 2], d = Math.Sqrt(dx * dx + dz * dz);
                        if (d > 0.5) mx = Math.Max(mx, Math.Abs(dy) / d);
                    }
                    worst = Math.Max(worst, mx);
                    if (mx > lim + 1e-6) over.Add($"{l.id} {mx:P1} > {lim:P0}");
                }
                Check("G3A-04", "Gradients: every lane within its class limit (arterial 6 %, collector and street 8 %, lane 10 %)", over.Count == 0,
                      $"{g.lanes.Length} lanes; steepest {worst:P2}; over the limit: {(over.Count == 0 ? "none" : string.Join("; ", over.Take(8)))}");
                double pedWorst = g.pedLinks.Select(p => (double)p.maxGrade).DefaultIfEmpty(0).Max();
                int steep = g.pedLinks.Count(p => p.maxGrade > 1 / 12.0 + 1e-6);
                dump.measurements.Add($"walking grades: steepest link {pedWorst:P1}; {steep} of {g.pedLinks.Length} links steeper than 1:12 over some 2 m (terrain slope, not built ramps)");
            }

            // ---- 5: junctions
            {
                int expect = 0;
                var sts = n.Streets;
                for (int i = 0; i < sts.Count; i++)
                    for (int j = i + 1; j < sts.Count; j++)
                    {
                        var a = sts[i]; var b = sts[j];
                        if (a.axisX == b.axisX) continue;
                        var h = a.axisX ? a : b; var v = a.axisX ? b : a; var p = new V2(v.a.x, h.a.z);
                        if (h.T(p) >= -0.5 && h.T(p) <= h.len + 0.5 && v.T(p) >= -0.5 && v.T(p) <= v.len + 0.5) expect++;
                    }
                var nodeIds = new HashSet<string>(g.nodes.Select(x => x.id));
                int badEnds = g.segments.Count(s => !nodeIds.Contains(s.fromNode) || !nodeIds.Contains(s.toNode));
                // each junction accounts for every pair of crossing (perpendicular) streets through it
                int junctionPairs = n.Nodes.Where(x => x.kind == "junction").Sum(x => x.streets.Count(q => q.axisX) * x.streets.Count(q => !q.axisX));
                int under2 = g.nodes.Count(x => x.kind == "junction" && x.segments.Length < 3);
                Check("G3A-05", "Junction connectivity: every centreline crossing is a junction node; every segment ends on a node; every junction joins 3 or more segments",
                      badEnds == 0 && under2 == 0 && junctionPairs == expect,
                      $"{g.nodes.Count(x => x.kind == "junction")} junctions for {expect} street crossings (by pairs: {junctionPairs}); {badEnds} dangling segment ends; {under2} junctions with fewer than 3 segments; node kinds: {string.Join(", ", g.nodes.GroupBy(x => x.kind).Select(k => $"{k.Key} {k.Count()}"))}");
            }

            // ---- 6: lane graph connectivity per vehicle class (from every entry, to every exit)
            {
                string Conn(RoadGraph.Access cls)
                {
                    var lanes = g.lanes.Where(l => (l.access & cls) != 0).ToList();
                    if (lanes.Count == 0) return "no lanes";
                    var byId = lanes.ToDictionary(l => l.id);
                    var next = lanes.ToDictionary(l => l.id, l => new List<string>());
                    var prev = lanes.ToDictionary(l => l.id, l => new List<string>());
                    foreach (var c in g.connectors.Where(c => (c.permitted & cls) != 0 && byId.ContainsKey(c.fromLane) && byId.ContainsKey(c.toLane))) { next[c.fromLane].Add(c.toLane); prev[c.toLane].Add(c.fromLane); }
                    var ext = new HashSet<string>(g.nodes.Where(x => x.kind == "external").Select(x => x.id));
                    HashSet<string> Flood(IEnumerable<string> seeds, Dictionary<string, List<string>> adj)
                    {
                        var seen = new HashSet<string>(seeds); var q = new Queue<string>(seen);
                        while (q.Count > 0) foreach (var m in adj[q.Dequeue()]) if (seen.Add(m)) q.Enqueue(m);
                        return seen;
                    }
                    var fromEntry = Flood(lanes.Where(l => ext.Contains(l.fromNode)).Select(l => l.id), next);
                    var toExit = Flood(lanes.Where(l => ext.Contains(l.toNode)).Select(l => l.id), prev);
                    var bad = lanes.Where(l => !fromEntry.Contains(l.id) || !toExit.Contains(l.id)).Select(l => l.id).ToList();
                    return bad.Count == 0 ? $"{lanes.Count} lanes all reachable from an entry and leading to an exit" : $"FAIL {bad.Count} of {lanes.Count}: {string.Join(", ", bad.Take(6))}";
                }
                string car = Conn(RoadGraph.Access.Car), auto = Conn(RoadGraph.Access.Auto), tw = Conn(RoadGraph.Access.TwoWheeler), em = Conn(RoadGraph.Access.Emergency), tr = Conn(RoadGraph.Access.Transit);
                bool ok = !(car + auto + tw).Contains("FAIL");
                Check("G3A-06", "Lane graph connectivity: every car, auto-rickshaw and two-wheeler lane is reachable from an entry and leads to an exit (no traps)", ok,
                      $"car: {car}; auto: {auto}; two-wheeler: {tw}; emergency: {em}; transit: {tr}");
            }

            // ---- 7: turning
            {
                var refFails = n.Turns.Where(t => t.vehicle == WorldGenStreets.Reference.name && !t.ok).ToList();
                var carConns = g.connectors.Where(c => (c.permitted & RoadGraph.Access.Car) != 0).ToList();
                var wantedCar = g.connectors.Where(c => (g.lanes.First(l => l.id == c.fromLane).access & g.lanes.First(l => l.id == c.toLane).access & RoadGraph.Access.Car) != 0).ToList();
                var perV = n.Turns.GroupBy(t => t.vehicle).Select(k => $"{k.Key} {k.Count(t => t.ok)}/{k.Count()} fit ({k.Count(t => t.ok && t.encroach)} use the opposing lane)");
                Check("G3A-07", "Turning feasibility: every car movement the street classes allow fits the reference car (Saloon, 36 degree lock, 0.2 m body clearance)",
                      refFails.Count == 0 && carConns.Count == wantedCar.Count,
                      $"{carConns.Count} car movements permitted of {wantedCar.Count} wanted; {string.Join("; ", perV)}; refused: {(refFails.Count == 0 ? "none" : string.Join(", ", refFails.Take(6).Select(t => t.connector)))}");
            }

            // ---- 8: classification (nothing widened; every segment classified; every car lane wide enough)
            {
                var src = n.D.streets.ToDictionary(s => s.id);
                int widened = g.segments.Count(s => s.structure == "ground" && Math.Abs(s.width - src[s.roadId].width) > 1e-6);
                int unclassified = g.segments.Count(s => string.IsNullOrEmpty(s.cls) || string.IsNullOrEmpty(s.speedClass) || string.IsNullOrEmpty(s.accessClass));
                var narrow = g.lanes.Where(l => (l.access & RoadGraph.Access.Car) != 0 && l.width < WorldGenStreets.Reference.W + 0.5 - 1e-6).Select(l => l.id).ToList();
                var narrowAuto = g.lanes.Where(l => (l.access & RoadGraph.Access.Auto) != 0 && l.width < 1.3 + 0.5 - 1e-6).Select(l => l.id).ToList();
                string table = string.Join("; ", n.Streets.Select(s => $"{s.src.name} {s.w:0.#} m: {s.accessClass}"));
                Check("G3A-08", "Classifications: every segment classified from M4 data, none widened; every car lane >= car width + 0.5 m",
                      widened == 0 && unclassified == 0 && narrow.Count == 0 && narrowAuto.Count == 0, $"{widened} widened, {unclassified} unclassified, {narrow.Count} narrow car lanes, {narrowAuto.Count} narrow auto lanes; {table}");
            }

            // ---- 9 + 10: bridge and underpass
            {
                if (n.Bridge.HasValue)
                {
                    var br = n.Bridge.Value; var (minSoffit, minDeck) = n.DeckClearance();
                    var deckSeg = g.segments.First(s => s.structure == "bridge");
                    double maxApproach = 0;
                    for (int k = 3; k + 2 < deckSeg.pts.Length; k += 3)
                    {
                        double dx = deckSeg.pts[k] - deckSeg.pts[k - 3], dz = deckSeg.pts[k + 2] - deckSeg.pts[k - 1], d = Math.Sqrt(dx * dx + dz * dz);
                        if (d > 0.5) maxApproach = Math.Max(maxApproach, Math.Abs(deckSeg.pts[k + 1] - deckSeg.pts[k - 2]) / d);
                    }
                    // the joint at the abutment: deck vs the ground road and footways just west of it, across the whole width
                    double joint = 0;
                    for (double l = -br.ww / 2 + WorldGenStreets.P.ParapetW + 0.05; l <= br.ww / 2 - WorldGenStreets.P.ParapetW - 0.05; l += 0.25)
                    {
                        double hw = solid.At(br.x0 - 0.02, br.z + l), he = solid.At(br.x0 + 0.02, br.z + l);
                        if (!double.IsNaN(hw) && !double.IsNaN(he)) joint = Math.Max(joint, Math.Abs(hw - he) - 0.02 * 0.1);
                    }
                    Check("G3A-09", "Bridge: deck at least 6 m over the water (M4 rule), approach grade within the arterial limit, deck flush with the road at the abutment (<= 1 cm)",
                          minDeck >= WorldGenStreets.P.MinDeckOverWater - 1e-6 && maxApproach <= WorldGenStreets.P.Grade("arterial") + 1e-6 && joint <= 0.01,
                          $"deck over water min {minDeck:F2} m, soffit clearance min {minSoffit:F2} m; deck grade max {maxApproach:P2}; abutment joint max step {joint * 1000:F1} mm; abutment fill to x {n.AbutmentEndX:F1}");
                }
                else Check("G3A-09", "Bridge", false, "no bridge found where M4 has one");
                // nothing passes under a structure except water: lanes, crossings and walking links under the deck footprint
                int underLanes = 0, underPed = 0;
                if (n.Bridge.HasValue)
                {
                    var br = n.Bridge.Value;
                    bool Under(double x, double z, double y) => x > br.x0 + 0.5 && x < br.x1 && Math.Abs(z - br.z) < br.ww / 2 - 0.05 && y < br.deck.Eval(new V2(x, z)) - WorldGenStreets.P.DeckDepth;
                    foreach (var l in g.lanes) for (int k = 0; k + 2 < l.pts.Length; k += 3) if (Under(l.pts[k], l.pts[k + 2], l.pts[k + 1])) { underLanes++; break; }
                    foreach (var p in g.pedNodes) if (Under(p.x, p.z, p.y)) underPed++;
                }
                Check("G3A-10", "Underpass clearance: not applicable - the tiles have no underpass, flyover or tunnel; nothing but water passes under the one deck",
                      underLanes == 0 && underPed == 0, $"{underLanes} lanes and {underPed} walking nodes under the deck; promenade under the deck is cut where headroom < {WorldGenStreets.P.PedClearance} m", "PASS (N/A)");
            }

            // ---- pedestrian graph components (used by 11-14)
            var comp = new Dictionary<string, int>();
            {
                var adj = g.pedNodes.ToDictionary(p => p.id, p => new List<string>());
                foreach (var l in g.pedLinks) { adj[l.a].Add(l.b); adj[l.b].Add(l.a); }
                int k = 0;
                foreach (var p in g.pedNodes.OrderBy(p => p.id, StringComparer.Ordinal))
                {
                    if (comp.ContainsKey(p.id)) continue;
                    var q = new Queue<string>(); q.Enqueue(p.id); comp[p.id] = k;
                    while (q.Count > 0) foreach (var m in adj[q.Dequeue()]) if (!comp.ContainsKey(m)) { comp[m] = k; q.Enqueue(m); }
                    k++;
                }
            }
            int main = comp.Values.GroupBy(v => v).OrderByDescending(x => x.Count()).First().Key;
            int compCount = comp.Values.Distinct().Count();
            var pnode = g.pedNodes.ToDictionary(p => p.id);
            string islands = string.Join("; ", comp.GroupBy(kv => kv.Value).Where(k => k.Key != main).OrderByDescending(k => k.Count()).Take(12)
                                  .Select(k => { var p = pnode[k.First().Key]; return $"{k.Count()} nodes near {p.x:F0},{p.z:F0} ({string.Join("/", k.Select(q => pnode[q.Key].kind).Distinct().Take(3))})"; }));

            // ---- 11: accessibility: kerb ramps at zebras (foot flush with the road, <= 1:12 built, tactile), the footway level
            // across every raised lane mouth, one walking network
            {
                int flushFail = 0, tactileFail = 0, rampsN = 0, mouthFail = 0; double worstStep = 0, worstRamp = 0, worstMouth = 0; string rampAt = "", mouthAt = "";
                var tact = n.Pieces.Where(p => p.sub == "tactile").GroupBy(p => p.id).ToDictionary(k => k.Key, k => k.Count());
                foreach (var kv in n.KerbRamps)
                {
                    if (!tact.TryGetValue(kv.Key, out var tc) || tc < 2) tactileFail++;
                    foreach (var (s, side, f0, f1) in kv.Value)
                    {
                        rampsN++;
                        var lat = s.u.Left * side;
                        for (double t = f0 + 0.1; t <= f1 - 0.1 + 1e-9; t += 0.55)
                        {
                            var at = s.At(t);
                            var pr = at + lat * (s.cw / 2 - 0.02); var pf = at + lat * (s.cw / 2 + 0.02);
                            double road = solid.At(pr.x, pr.z), foot = solid.At(pf.x, pf.z);
                            double step = Math.Abs(foot - road) - 0.04 * 0.12;   // minus 4 cm of the steepest cross-fall
                            if (double.IsNaN(step) || step > 0.006) { flushFail++; worstStep = Math.Max(worstStep, double.IsNaN(step) ? 9 : step); }
                            else worstStep = Math.Max(worstStep, step);
                            for (double q = 0; q + 0.2 <= WorldGenStreets.P.RampLen + 1e-9; q += 0.2)
                            {
                                var pa = at + lat * (s.cw / 2 + q + 0.01); var pb = at + lat * (s.cw / 2 + q + 0.19);
                                double built = Math.Abs((solid.At(pb.x, pb.z) - Terr(pb.x, pb.z)) - (solid.At(pa.x, pa.z) - Terr(pa.x, pa.z))) / 0.18;
                                if (!double.IsNaN(built) && built > worstRamp) { worstRamp = built; rampAt = $"{kv.Key} @ {pa}"; }
                            }
                        }
                    }
                }
                foreach (var (lane, nd, bar, id) in n.RaisedMouths)
                    foreach (int side in new[] { 1, -1 })
                    {
                        if (!nd.arms.Any(a => a.s == lane && (a.u - bar.u.Left * side).Len < 1e-6)) continue;
                        // along the bar's walk line across the mouth: the surface stays at kerb height above its terrain
                        double tn = bar.T(nd.p), hw = lane.w / 2;
                        for (double t = tn - hw - 0.5; t <= tn + hw + 0.5; t += 0.25)
                        {
                            var p = bar.At(t) + bar.u.Left * (side * (bar.cw / 2 + bar.sw / 2));
                            double d = Math.Abs(solid.At(p.x, p.z) - Terr(p.x, p.z) - (WorldGenStreets.P.Offset + WorldGenStreets.P.KerbH));
                            if (double.IsNaN(d) || d > 0.006) { mouthFail++; if (!double.IsNaN(d) && d > worstMouth) { worstMouth = d; mouthAt = $"{id} @ {p}"; } }
                        }
                    }
                bool builtOk = flushFail == 0 && tactileFail == 0 && worstRamp <= 1 / 12.0 + 1e-3 && mouthFail == 0;
                bool onlyLayout = compCount - 1 == n.Islands.Count;
                string name11 = "Pedestrian accessibility: at every zebra both kerb ramps meet the road flush (<= 6 mm), built ramps <= 1:12, tactile paving both sides; the footway stays level across every raised lane mouth; one walking network";
                string det11 = $"{n.KerbRamps.Count} zebras on kerbed streets, {rampsN} kerb ramps: {flushFail} samples not flush (worst {worstStep * 1000:F1} mm), {tactileFail} without tactile; built ramp grade max {worstRamp:P2}{(rampAt != "" ? " at " + rampAt : "")} (limit 8.33 %); " +
                      $"{n.RaisedMouths.Count} raised lane mouths: {mouthFail} samples off kerb height{(mouthAt != "" ? $" (worst {worstMouth * 1000:F0} mm at {mouthAt})" : "")}; walking network: {compCount} component(s), {g.pedNodes.Length} nodes, {g.pedLinks.Length} links{(compCount > 1 ? "; islands: " + islands : "")}" +
                      (n.Islands.Count > 0 ? "; no open path inside the tiles (whole-area 0.5 m search) for: " + string.Join("; ", n.Islands.Select(i => $"{i.refIds} ({i.lines} walk lines near {i.x:F0},{i.z:F0}{(i.reachesEdge ? ", reaches the edge of the area" : ", enclosed by plots")})")) : "");
                if (builtOk && compCount == 1) Check("G3A-11", name11, true, det11);
                else if (builtOk && onlyLayout) Held("G3A-11", name11, det11);
                else Check("G3A-11", name11, false, det11);
            }

            // ---- 12: entrances
            {
                var ents = g.pedNodes.Where(p => p.kind == "entrance").ToList();
                var inArea = n.Entrances.Count(e => InArea(e.at.x, e.at.z));
                var linked = ents.Count(p => comp.TryGetValue(p.id, out var k) && k == main && g.pedLinks.Any(l => l.a == p.id || l.b == p.id));
                var unl = ents.Where(p => !(comp.TryGetValue(p.id, out var k) && k == main && g.pedLinks.Any(l => l.a == p.id || l.b == p.id))).Select(p => p.refId).ToList();
                dump.unlinkedEntrances.AddRange(unl);
                var lens = g.pedLinks.Where(l => l.kind == "entrance").Select(l => (double)l.lengthM).ToList();
                bool unlInIslands = unl.Count > 0 && ents.Where(p => unl.Contains(p.refId)).All(p => comp.TryGetValue(p.id, out var k) && k != main && g.pedLinks.Any(l => l.a == p.id || l.b == p.id));
                string name12 = "Entrance connectivity: every slot entrance in the area joins the walking network (<= 30 m link)";
                string det12 = $"{ents.Count} entrance nodes for {inArea} entrances; {linked} linked; unlinked: {(unl.Count == 0 ? "none" : string.Join(", ", unl.Take(8)))}; link length median {Median(lens):F1} m, max {lens.DefaultIfEmpty(0).Max():F1} m{(unlInIslands ? "; every unlinked entrance is linked into one of the layout islands of G3A-11" : "")}";
                if (unl.Count == 0 && ents.Count == inArea) Check("G3A-12", name12, true, det12);
                else if (ents.Count == inArea && unlInIslands && compCount - 1 == n.Islands.Count) Held("G3A-12", name12, det12);
                else Check("G3A-12", name12, false, det12);
            }

            // ---- 13 + 14: riverfront and ghats
            {
                var prom = g.pedLinks.Where(l => l.kind == "promenade").ToList();
                bool promOk = prom.Count > 0 && prom.All(l => comp[l.a] == main);
                double promLen = prom.Sum(l => (double)l.lengthM);
                Check("G3A-13", "Riverfront access: the promenade walk joins the network at every street it meets; no paving over the water",
                      promOk && !n.Pieces.Any(p => p.sub == "promenade" && p.poly.Any(v => !double.IsNaN(n.T.WaterLevelAt(v.x, v.z, -0.5)))),
                      $"{prom.Count} promenade links, {promLen:F0} m, all in the main network: {promOk}; {string.Join("; ", n.Notes.Where(x => x.StartsWith("promenade walk")))}");
                var gh = n.T.D.ghats;
                var bad = new List<string>(); var rows = new List<string>();
                foreach (var gg in gh)
                {
                    var top = g.pedNodes.FirstOrDefault(p => p.refId == gg.id + ":TOP"); var wat = g.pedNodes.FirstOrDefault(p => p.refId == gg.id + ":WATER");
                    if (top == null || wat == null || comp[top.id] != main || comp[wat.id] != main) { bad.Add(gg.id); continue; }
                    double lv = gg.waterLevel; double dy = wat.y - lv;
                    rows.Add($"{gg.id} top {top.y:F2} water end {wat.y:F2} (water {lv:F2})");
                    if (Math.Abs(dy) > 0.6) bad.Add(gg.id + $" water end {dy:F2} m from the water");   // G2's approved ghat criterion
                }
                Check("G3A-14", "Ghat connection points: every ghat's top and water end join the main walking network; the water end within 0.6 m of the water level (G2's criterion)",
                      bad.Count == 0 && gh.Count > 0, $"{gh.Count} ghats; problems: {(bad.Count == 0 ? "none" : string.Join(", ", bad))}; {string.Join("; ", rows)}");
            }

            // ---- 15: roads and water: only the deck crosses water; no other surface lies over or below the water
            {
                int wet = 0; var ex = new List<string>();
                foreach (var pc in n.Pieces.Where(p => p.kind != "bridge"))
                    foreach (var v in pc.poly)
                    {
                        double lv = n.T.WaterLevelAt(v.x, v.z, 0);
                        if (!double.IsNaN(lv) && n.Height(pc.rule, v) < lv + 0.2) { wet++; if (ex.Count < 5) ex.Add($"{pc.id} {pc.sub} @ {v}"); break; }
                    }
                Check("G3A-15", "Road/water intersections: no street, footway or paving reaches the water; the river is crossed only by the deck", wet == 0,
                      $"{wet} pieces touching water{(ex.Count > 0 ? ": " + string.Join("; ", ex) : "")}");
            }

            // ---- 16: surface gaps and unintended intersections
            {
                var gaps = Gaps(n);
                dump.gaps.AddRange(gaps.Take(400));
                int overlaps = 0; double overlapArea = 0; var oex = new List<string>();
                var solidPieces = n.Pieces.Where(p => p.kind != "deco" && p.sub != "soffit" && p.sub != "parapet").ToList();
                var grid = new Dictionary<long, List<int>>();
                for (int i = 0; i < solidPieces.Count; i++)
                {
                    var p = solidPieces[i];
                    for (long a = (long)Math.Floor(p.x0 / 8); a <= (long)Math.Floor(p.x1 / 8); a++)
                        for (long b = (long)Math.Floor(p.z0 / 8); b <= (long)Math.Floor(p.z1 / 8); b++)
                        { long k = a * 2000003 + b; if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>(); l.Add(i); }
                }
                var seenPairs = new HashSet<(int, int)>();
                foreach (var l in grid.Values)
                    for (int a = 0; a < l.Count; a++)
                        for (int b = a + 1; b < l.Count; b++)
                        {
                            int i = Math.Min(l[a], l[b]), j = Math.Max(l[a], l[b]);
                            if (!seenPairs.Add((i, j))) continue;
                            var P1 = solidPieces[i]; var P2 = solidPieces[j];
                            if (P1.x1 <= P2.x0 + 1e-6 || P2.x1 <= P1.x0 + 1e-6 || P1.z1 <= P2.z0 + 1e-6 || P2.z1 <= P1.z0 + 1e-6) continue;
                            var o = WorldGenStreets.ClipConvex(P1.poly, P2.poly);
                            double ar = o.Count >= 3 ? Math.Abs(WorldGenStreets.Area(o)) : 0;
                            if (ar > 1e-3) { overlaps++; overlapArea += ar; if (oex.Count < 6) oex.Add($"{P1.id}/{P1.sub} x {P2.id}/{P2.sub} {ar:F3} m2"); }
                        }
                // streets and paving against building slots (the frozen M4 plots)
                int onSlots = 0; double slotArea = 0; var sex = new List<string>();
                foreach (var sl in inp.map.slots.Where(s => InArea(s.cx, s.cz)))
                {
                    var sp = WorldGenStreets.Pts(sl.poly);
                    if (sp.Count < 3) continue;
                    double sx0 = sp.Min(p => p.x), sx1 = sp.Max(p => p.x), sz0 = sp.Min(p => p.z), sz1 = sp.Max(p => p.z);
                    var cand = new HashSet<int>();
                    for (long a = (long)Math.Floor(sx0 / 8); a <= (long)Math.Floor(sx1 / 8); a++)
                        for (long b = (long)Math.Floor(sz0 / 8); b <= (long)Math.Floor(sz1 / 8); b++)
                            if (grid.TryGetValue(a * 2000003 + b, out var l)) foreach (var i in l) cand.Add(i);
                    foreach (var i in cand)
                    {
                        var pc = solidPieces[i];
                        if (pc.kind == "bridge" || (pc.sub == "passage" && pc.id == sl.id + ":ACCESS")) continue;
                        var o = WorldGenStreets.ClipConvex(pc.poly, sp);
                        double ar = o.Count >= 3 ? Math.Abs(WorldGenStreets.Area(o)) : 0;
                        if (ar > 0.01) { onSlots++; slotArea += ar; if (sex.Count < 6) sex.Add($"{pc.id}/{pc.sub} on {sl.id} {ar:F2} m2"); }
                    }
                }
                Check("G3A-16", "Surface gaps and intersections: no unexplained step between adjacent surfaces (kerbs, edges and lips accounted for), no overlapping surfaces, no surface on a building plot",
                      gaps.Count == 0 && overlaps == 0 && onSlots == 0,
                      $"{gaps.Count} unexplained steps (max {(gaps.Count > 0 ? gaps.Max(x => x.step) * 1000 : 0):F1} mm{(gaps.Count > 0 ? "; e.g. " + string.Join("; ", gaps.Take(4).Select(x => $"{x.piece} @ {x.x:F1},{x.z:F1} {x.step * 1000:F0} mm {x.why}")) : "")}); " +
                      $"{overlaps} overlaps ({overlapArea:F2} m2{(oex.Count > 0 ? ": " + string.Join("; ", oex) : "")}); {onSlots} pieces on slots ({slotArea:F2} m2{(sex.Count > 0 ? ": " + string.Join("; ", sex) : "")})");
            }

            // ---- 17 + 18: ids and determinism
            {
                var all = g.nodes.Select(x => x.id).Concat(g.segments.Select(x => x.id)).Concat(g.lanes.Select(x => x.id)).Concat(g.connectors.Select(x => x.id))
                           .Concat(g.crossings.Select(x => x.id)).Concat(g.pedNodes.Select(x => x.id)).Concat(g.pedLinks.Select(x => x.id)).ToList();
                int dup = all.Count - all.Distinct().Count();
                var roadIds = g.segments.Select(s => s.roadId).Distinct().ToList();
                var notFrozen = roadIds.Where(id => inp.frozenIds != null && !inp.frozenIds.Contains(id)).ToList();
                var cxNotFrozen = g.crossings.Where(c => !c.kind.StartsWith("lane mouth") && inp.frozenIds != null && !inp.frozenIds.Contains(c.segment)).Count();
                string h2 = inp.rebuildShuffled != null ? GraphHash(inp.rebuildShuffled().Graph) : "";
                Check("G3A-17", "Stable ids: unique, derived from the frozen M4 ids (roads, crossings, ghats, slots), independent of input order",
                      dup == 0 && notFrozen.Count == 0 && cxNotFrozen == 0 && (h2 == "" || h2 == dump.graphHash),
                      $"{all.Count} ids, {dup} duplicates; {roadIds.Count} road ids, not in the M4 registry: {(notFrozen.Count == 0 ? "none" : string.Join(", ", notFrozen))}; shuffled input graph {(h2 == "" ? "not run" : h2 == dump.graphHash ? "identical" : "DIFFERENT")}");
                if (inp.rebuild != null)
                {
                    var n2 = inp.rebuild();
                    Check("G3A-18a", "Determinism of the network: a second build gives the identical graph and surface pieces",
                          GraphHash(n2.Graph) == dump.graphHash && n2.InputHash == n.InputHash, $"graph {dump.graphHash.Substring(0, 12)} vs {GraphHash(n2.Graph).Substring(0, 12)}; pieces {n.InputHash.Substring(0, 12)} vs {n2.InputHash.Substring(0, 12)}");
                }
            }

            // ---- routes (M4's six) through the walking graph
            {
                var adj = g.pedNodes.ToDictionary(p => p.id, p => new List<(string, double)>());
                foreach (var l in g.pedLinks) { adj[l.a].Add((l.b, l.lengthM)); adj[l.b].Add((l.a, l.lengthM)); }
                var pos = g.pedNodes.ToDictionary(p => p.id);
                foreach (var rt in n.D.routes ?? Array.Empty<WorldGenStreets.Rt>())
                {
                    var from = g.pedNodes.Where(p => p.kind == "entrance" && p.refId != null && p.refId.StartsWith(rt.from + ":")).Select(p => p.id).ToList();
                    var to = new HashSet<string>(g.pedNodes.Where(p => p.kind == "entrance" && p.refId != null && p.refId.StartsWith(rt.to + ":")).Select(p => p.id));
                    var (len, path) = Dijkstra(adj, from, to);
                    dump.routes.Add(new DRoute { id = rt.id, name = rt.name, from = rt.from, to = rt.to, m4LengthM = rt.lengthM, graphLengthM = len,
                                                 path = path.SelectMany(id => new[] { pos[id].x, pos[id].z }).ToArray() });
                }
                dump.measurements.Add("M4 routes through the walking graph: " + string.Join("; ", dump.routes.Select(r => $"{r.name} {r.graphLengthM:F0} m (M4 {r.m4LengthM:F0} m)")));
            }

            // ---- dump: pieces, walls, turns, sections, per-tile counts
            foreach (var p in n.Pieces) dump.pieces.Add(new DPiece { id = p.id, kind = p.kind, sub = p.sub, rgb = (p.col.r << 16) | (p.col.g << 8) | p.col.b, poly = p.poly.SelectMany(v => new[] { v.x, v.z }).ToArray() });
            foreach (var w in n.Walls) dump.walls.Add(new DWall { id = w.id, kind = w.kind, sub = w.sub, ab = new[] { w.a.x, w.a.z, w.b.x, w.b.z }, h = new[] { n.Height(w.bottom, w.a), n.Height(w.top, w.a), n.Height(w.bottom, w.b), n.Height(w.top, w.b) } });
            foreach (var t in n.Turns)
            {
                var v = WorldGenStreets.Vehicles.First(x => x.name == t.vehicle);
                dump.turns.Add(new DTurn { connector = t.connector, node = t.node, vehicle = t.vehicle, turn = t.turn, ok = t.ok, encroach = t.encroach, R = t.R, L = v.L, W = v.W, ro = v.ro,
                                           path = t.path == null ? new double[0] : t.path.SelectMany(p => new[] { p.x, p.z }).ToArray(), heading = t.heading?.ToArray() ?? new double[0] });
            }
            foreach (var (name, a, b) in Sections(n)) dump.sections.Add(Section(n, solid, name, a, b));
            foreach (var kv in inp.cells.OrderBy(k => k.Key.ci / 2).ThenBy(k => k.Key.cj / 2))
            {
                string tile = $"T_{(int)Math.Floor((n.ox + kv.Key.ci * 128 - WorldGrid.OriginM) / WorldGrid.TileM):000}_{(int)Math.Floor((n.oz + kv.Key.cj * 128 - WorldGrid.OriginM) / WorldGrid.TileM):000}";
                var dt = dump.tiles.FirstOrDefault(x => x.tile == tile);
                if (dt == null) dump.tiles.Add(dt = new DTile { tile = tile });
                foreach (var e in kv.Value.solid.elems)
                {
                    int tr = e.count / 3;
                    if (e.kind == "road") dt.roadTris += tr; else if (e.kind == "junction") dt.junctionTris += tr; else if (e.kind == "bridge") dt.bridgeTris += tr;
                    else if (e.key == "footway" || e.key == "corner" || e.key == "kerb" || e.key == "edge") dt.pavementTris += tr; else dt.pavingTris += tr;
                }
                dt.decoTris += kv.Value.deco.Tris; dt.solidVerts += kv.Value.solid.v.Count / 3; dt.decoVerts += kv.Value.deco.v.Count / 3;
                dt.elements += kv.Value.solid.elems.Count + kv.Value.deco.elems.Count;
                // vertex: position 12 + normal 12 + colour 4 = 28 bytes; 16-bit indices when < 65k vertices per mesh
                dt.bytesEstimate += (kv.Value.solid.v.Count / 3 + kv.Value.deco.v.Count / 3) * 28L + (kv.Value.solid.tri.Count + kv.Value.deco.tri.Count) * 2L;
            }
            dump.notes.AddRange(n.Notes);
            return dump;
        }

        static double Median(List<double> l) { if (l.Count == 0) return 0; var s = l.OrderBy(x => x).ToList(); return s[s.Count / 2]; }

        static (double, List<string>) Dijkstra(Dictionary<string, List<(string, double)>> adj, List<string> from, HashSet<string> to)
        {
            var dist = new Dictionary<string, double>(); var prev = new Dictionary<string, string>();
            var pq = new SortedSet<(double d, string id)>();
            foreach (var f in from) { dist[f] = 0; pq.Add((0, f)); }
            while (pq.Count > 0)
            {
                var (d, u) = pq.Min; pq.Remove(pq.Min);
                if (to.Contains(u))
                {
                    var path = new List<string> { u }; while (prev.TryGetValue(path[path.Count - 1], out var p)) path.Add(p);
                    path.Reverse(); return (d, path);
                }
                foreach (var (v, w) in adj[u])
                {
                    double nd = d + w;
                    if (!dist.TryGetValue(v, out var od) || nd < od - 1e-9) { if (dist.ContainsKey(v)) pq.Remove((od, v)); dist[v] = nd; prev[v] = u; pq.Add((nd, v)); }
                }
            }
            return (double.NaN, new List<string>());
        }

        /// <summary>Steps between a surface piece and what lies just outside each of its edges that no kerb, edge or wall face
        /// covers. Against another surface the step must be under 5 mm; against bare ground it may be the 4 cm lift (plus 5 mm).</summary>
        public static List<DGap> Gaps(WorldGenStreets.Network n)
        {
            var res = new List<DGap>();
            var walls = new Dictionary<long, List<WorldGenStreets.Wall>>();
            foreach (var w in n.Walls)
                for (long a = (long)Math.Floor((w.x0 - 0.1) / 4); a <= (long)Math.Floor((w.x1 + 0.1) / 4); a++)
                    for (long b = (long)Math.Floor((w.z0 - 0.1) / 4); b <= (long)Math.Floor((w.z1 + 0.1) / 4); b++)
                    { long k = a * 2000003 + b; if (!walls.TryGetValue(k, out var l)) walls[k] = l = new List<WorldGenStreets.Wall>(); l.Add(w); }
            bool Covered(V2 p, double lo, double hi)
            {
                long k = (long)Math.Floor(p.x / 4) * 2000003 + (long)Math.Floor(p.z / 4);
                if (!walls.TryGetValue(k, out var l)) return false;
                foreach (var w in l)
                {
                    var ab = w.b - w.a; double L2 = ab.Dot(ab); if (L2 < 1e-12) continue;
                    double t = (p - w.a).Dot(ab) / L2; if (t < -1e-6 || t > 1 + 1e-6) continue;
                    var q = w.a + ab * t; if ((p - q).Len > 0.02) continue;
                    if (n.Height(w.bottom, q) <= lo + 0.005 && n.Height(w.top, q) >= hi - 0.005) return true;
                }
                return false;
            }
            double SurfaceAt(V2 p, out string what)
            {
                double best = double.NaN; what = "ground";
                foreach (var pc in n.PiecesNear(p))
                    if (pc.kind != "deco" && pc.sub != "soffit" && WorldGenStreets.Inside(pc.poly, p))
                    { double h = n.Height(pc.rule, p); if (double.IsNaN(best) || h > best) { best = h; what = pc.sub; } }
                return best;
            }
            foreach (var pc in n.Pieces.Where(p => p.kind != "deco" && p.sub != "soffit" && p.sub != "parapet"))
            {
                double ar = WorldGenStreets.Area(pc.poly);
                for (int i = 0; i < pc.poly.Count; i++)
                {
                    var a = pc.poly[i]; var b = pc.poly[(i + 1) % pc.poly.Count]; var e = b - a; double L = e.Len; if (L < 1e-4) continue;
                    var outward = (ar > 0 ? new V2(e.z, -e.x) : new V2(-e.z, e.x)).Unit;
                    int m = Math.Max(1, (int)Math.Ceiling(L / 0.5));
                    for (int k = 0; k <= m; k++)
                    {
                        var p = a + e * ((k + 0.5) / (m + 1));
                        var pin = p - outward * 0.005; var pout = p + outward * 0.005;
                        if (pout.x < n.ox + 1e-3 || pout.x > n.ox + n.size - 1e-3 || pout.z < n.oz + 1e-3 || pout.z > n.oz + n.size - 1e-3) continue;
                        double hin = n.Height(pc.rule, pin);
                        double hout = SurfaceAt(pout, out var what);
                        if (!double.IsNaN(hout) && hout - hin > WorldGenStreets.P.PedClearance) hout = double.NaN;   // a structure overhead is headroom, not a step
                        bool ground = double.IsNaN(hout);
                        if (ground) hout = n.TerrainTri(pout.x, pout.z);
                        double step = Math.Abs(hin - hout);
                        double allowed = ground ? WorldGenStreets.P.Offset + 0.005 : 0.005;
                        if (step <= allowed) continue;
                        if (Covered(p, Math.Min(hin, hout), Math.Max(hin, hout))) continue;
                        res.Add(new DGap { x = p.x, z = p.z, step = step, piece = $"{pc.id}/{pc.sub}", why = $"next to {what}" });
                    }
                }
            }
            return res;
        }

        static IEnumerable<(string, V2, V2)> Sections(WorldGenStreets.Network n)
        {
            V2 P(double x, double z) => new V2(x, z);
            yield return ("Station Road (arterial, 20 m) at x -4300", P(-4300, 1084), P(-4300, 1112));
            yield return ("Ghat Road (collector, 14 m) at z 1300", P(-4015, 1300), P(-3993, 1300));
            yield return ("Pol Road (street, 12 m) at z 1000", P(-4420, 1000), P(-4396, 1000));
            yield return ("Mill Lane (street, 10 m) at x -4250", P(-4250, 908), P(-4250, 928));
            yield return ("Manek Bazaar (lane, 9 m, shared) at z 1350", P(-4176, 1350), P(-4160, 1350));
            yield return ("Desai ni Pol (lane, 6 m, gated) at z 1350", P(-4294, 1350), P(-4282, 1350));
            yield return ("Station Road deck over the river at x -3880", P(-3880, 1084), P(-3880, 1112));
            yield return ("Station Road at the abutment, along the road", P(-4010, 1094.5), P(-3930, 1094.5));
            yield return ("Station Road footway along a crossing ramp (north side)", P(-4030, 1106.25), P(-3990, 1106.25));
        }

        static DSection Section(WorldGenStreets.Network n, Surface solid, string name, V2 a, V2 b)
        {
            var d = new DSection { name = name, x0 = a.x, z0 = a.z, x1 = b.x, z1 = b.z };
            double L = (b - a).Len; int m = (int)Math.Ceiling(L / 0.1);
            var s = new double[m + 1]; var t = new double[m + 1]; var u = new double[m + 1];
            for (int i = 0; i <= m; i++) { var p = a + (b - a) * (i / (double)m); s[i] = L * i / m; t[i] = n.TerrainTri(p.x, p.z); u[i] = solid.At(p.x, p.z); }
            d.s = s; d.terrain = t; d.surface = u.Select(v => double.IsNaN(v) ? -9999 : v).ToArray();
            return d;
        }
    }
}
#endif
