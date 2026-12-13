#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G2 terrain source (Docs/G2_PLAN.md). It reads <c>WorldPlan/export/g2_terrain.json</c>, written by
    /// <c>Tools/worldmap/wm_export.py</c> from the approved M4 baseline, and answers <see cref="Source.HeightAt"/> for any
    /// basin position at any resolution. G2 samples it at 8 m.
    ///
    /// <b>No new geography.</b> The ground is the bilinear surface of M4's 32 m height field, which M4 already graded for
    /// roads and slope-capped so that its bilinear surface never exceeds 26 degrees. Only what 32 m cannot resolve is
    /// refined at 8 m, using M4's own formulas and data:
    /// <list type="bullet">
    /// <item>the river channel inside the Vara's half width: bed = level - (2 + 0.05 x half width) x (1 - (d / hw)^2);</item>
    /// <item>the levee outside it: at least level + freeboard (2 m), falling at the levee grade 30 m from the water;</item>
    /// <item>the six reserved ghats (WORLD-004 placeholders): a straight ramp from the bank top at the promenade side to
    /// 0.3 m above their water level, blended into the bank over 12 m at each end;</item>
    /// <item>M4's own slope cap, applied locally near the river: each 8 m node is lowered (never raised) to the
    /// envelope min(raw + tan(26 deg)/sqrt(2) x distance) over the nodes within 32 m. That limit is M4's, and it
    /// guarantees that no triangle of the 8 m surface exceeds 26 degrees. It fades out between 48 and 72 m from the
    /// water, so the approved ground elsewhere is untouched.</item>
    /// </list>
    /// <see cref="HeightAt"/> is the bilinear surface of the 8 m nodes, so meshes, Unity Terrain and sight lines all
    /// read the same surface.
    /// Each value is a pure function of (x, z) and the data, so a value shared by two cells or tiles is identical in both:
    /// seams are exact by construction. River levels and half widths are interpolated per segment, never by arc length
    /// from the river's start, so an edit upstream cannot move values here. Read-only after loading, so thread-safe.
    /// </summary>
    public static class WorldGenTerrain
    {
        public const double GhatBlendM = 12.0;
        /// <summary>The 8 m lattice (aligned to the basin grid, so to every cell and tile).</summary>
        public const double LatticeM = 8.0;
        /// <summary>The local slope cap's reach in lattice steps (M4's stencil uses 3 at 32 m; 4 at 8 m measured enough).</summary>
        public const int CapRadius = 4;

        [Serializable] public class Params { public double sampleM, maxSlopeDeg, bankFreeboardM, leveeGrade, ghatDepthM, ghatWaterStepM, eyeM; }
        [Serializable] public class Grid { public double x0, z0, step; public int nx, nz; public float[] h; public float[] water; }
        [Serializable] public class River { public string id, key, name; public double[] pts; public double[] levels, halfWidths; }
        [Serializable] public class Road { public string id, key, cls; public double[] pts, bridges; }
        [Serializable] public class Ghat { public string id, key, name; public double waterLevel, datum; public double[] poly; }
        [Serializable] public class Landmark { public string id, key, name; public double x, z, ground, height; }
        [Serializable] public class Grades { public double expressway, highway, regional, mountain, restricted, arterial, collector, street, lane, rail; }

        [Serializable]
        public class Data
        {
            public int version;
            public string tag, commit;
            public Params @params;
            public Grades grades;
            public Grid @base, basin;
            public List<River> rivers = new List<River>();
            public List<Road> roads = new List<Road>();
            public List<Ghat> ghats = new List<Ghat>();
            public double[] walls;
            public List<Landmark> landmarks = new List<Landmark>();
        }

        public static string DefaultPath => Path.Combine(WorldGenMap.ProjectRoot, "WorldPlan", "export", "g2_terrain.json");

        public struct RiverHit
        {
            public bool any;
            public double d, level, halfWidth;
            public int river, seg;
        }

        public sealed class Source
        {
            public readonly Data D;
            readonly GhatBox[] _ghats;
            readonly double _reach;

            struct GhatBox { public double x0, x1, z0, z1, edge, level; public Ghat g; }

            public Source(Data d)
            {
                D = d;
                _ghats = d.ghats.Select(g =>
                {
                    double x0 = double.MaxValue, x1 = double.MinValue, z0 = double.MaxValue, z1 = double.MinValue;
                    for (int k = 0; k < g.poly.Length; k += 2)
                    { x0 = Math.Min(x0, g.poly[k]); x1 = Math.Max(x1, g.poly[k]); z0 = Math.Min(z0, g.poly[k + 1]); z1 = Math.Max(z1, g.poly[k + 1]); }
                    // the slot runs from (edge - depth) to (edge + 4): wm_neighbourhood.place_fixed
                    return new GhatBox { x0 = x0, x1 = x1, z0 = z0, z1 = z1, edge = x1 - 4.0, level = g.waterLevel, g = g };
                }).OrderBy(b => b.g.id, StringComparer.Ordinal).ToArray();
                double maxHw = d.rivers.SelectMany(r => r.halfWidths).DefaultIfEmpty(0).Max();
                // the furthest any river can change the ground: half width + 30 m of levee + its fall back under the ground
                _reach = maxHw + 30 + (d.@params.bankFreeboardM + 40) / Math.Max(0.05, d.@params.leveeGrade);
            }

            public static Source Load(string path) => new Source(JsonUtility.FromJson<Data>(File.ReadAllText(path)));
            public static Source LoadDefault() => Load(DefaultPath);
            public static Data Clone(Data d) => JsonUtility.FromJson<Data>(JsonUtility.ToJson(d));

            // ------------------------------------------------------------------ the M4 grids

            static double Bilinear(Grid g, double x, double z)
            {
                double fi = (x - g.x0) / g.step, fj = (z - g.z0) / g.step;
                int i = (int)Math.Floor(fi), j = (int)Math.Floor(fj);
                i = Math.Max(0, Math.Min(g.nx - 2, i)); j = Math.Max(0, Math.Min(g.nz - 2, j));
                double tx = Math.Max(0, Math.Min(1, fi - i)), tz = Math.Max(0, Math.Min(1, fj - j));
                double a = g.h[j * g.nx + i], b = g.h[j * g.nx + i + 1], c = g.h[(j + 1) * g.nx + i], e = g.h[(j + 1) * g.nx + i + 1];
                return a * (1 - tx) * (1 - tz) + b * tx * (1 - tz) + c * (1 - tx) * tz + e * tx * tz;
            }

            public bool InBase(double x, double z) =>
                x >= D.@base.x0 && z >= D.@base.z0 && x <= D.@base.x0 + (D.@base.nx - 1) * D.@base.step && z <= D.@base.z0 + (D.@base.nz - 1) * D.@base.step;

            /// <summary>The approved M4 ground (32 m field, bilinear).</summary>
            public double Base(double x, double z) => Bilinear(D.@base, x, z);

            /// <summary>The whole basin at 128 m (the horizon; outside the base window).</summary>
            public double Basin(double x, double z) => Bilinear(D.basin, x, z);

            /// <summary>Ground for long sight lines: G2 terrain inside the base window, the 128 m basin outside it.</summary>
            public double FarHeight(double x, double z) => InBase(x, z) ? HeightAt(x, z) : Basin(x, z);

            // ------------------------------------------------------------------ the river

            public RiverHit NearestRiver(double x, double z)
            {
                var best = new RiverHit { d = double.MaxValue };
                for (int r = 0; r < D.rivers.Count; r++)
                {
                    var rv = D.rivers[r];
                    int n = rv.pts.Length / 2;
                    for (int k = 0; k < n - 1; k++)
                    {
                        double ax = rv.pts[2 * k], az = rv.pts[2 * k + 1], bx = rv.pts[2 * k + 2], bz = rv.pts[2 * k + 3];
                        double vx = bx - ax, vz = bz - az, L2 = vx * vx + vz * vz;
                        double t = L2 > 1e-12 ? Math.Max(0, Math.Min(1, ((x - ax) * vx + (z - az) * vz) / L2)) : 0;
                        double px = ax + t * vx, pz = az + t * vz;
                        double d = Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                        if (d < best.d)
                            best = new RiverHit
                            {
                                any = true, d = d, river = r, seg = k,
                                level = rv.levels[k] + (rv.levels[k + 1] - rv.levels[k]) * t,
                                halfWidth = Math.Max(1.0, rv.halfWidths[k] + (rv.halfWidths[k + 1] - rv.halfWidths[k]) * t),
                            };
                    }
                }
                return best;
            }

            /// <summary>The river's water level here, or NaN when the point is more than <paramref name="margin"/> outside the water.</summary>
            public double WaterLevelAt(double x, double z, double margin)
            {
                var h = NearestRiver(x, z);
                return h.any && h.d <= h.halfWidth + margin ? h.level : double.NaN;
            }

            /// <summary>Ground without the ghats: M4's ground with the channel and levee refined at this resolution.</summary>
            public double HeightNoGhat(double x, double z)
            {
                double h = Base(x, z);
                var r = NearestRiver(x, z);
                if (!r.any) return h;
                var p = D.@params;
                if (r.d <= r.halfWidth)
                {
                    double depth = 2.0 + 0.05 * r.halfWidth;
                    double q = r.d / r.halfWidth;
                    h = Math.Min(h, r.level - depth * (1 - q * q));
                }
                else
                {
                    double levee = r.level + p.bankFreeboardM - Math.Max(0, r.d - r.halfWidth - 30) * p.leveeGrade;
                    h = Math.Max(h, levee);
                }
                return h;
            }

            public bool InGhat(double x, double z)
            {
                foreach (var g in _ghats) if (x >= g.x0 && x <= g.x1 && z >= g.z0 && z <= g.z1) return true;
                return false;
            }

            /// <summary>The G2 ground anywhere: the bilinear surface of the 8 m lattice nodes (<see cref="Node"/>).</summary>
            public double HeightAt(double x, double z)
            {
                double o = WorldGrid.OriginM;
                double fi = (x - o) / LatticeM, fj = (z - o) / LatticeM;
                long i = (long)Math.Floor(fi), j = (long)Math.Floor(fj);
                double tx = fi - i, tz = fj - j;
                if (tx == 0 && tz == 0) return Node(i, j);
                double a = Node(i, j), b = tx > 0 ? Node(i + 1, j) : a, c = tz > 0 ? Node(i, j + 1) : a, e = tx > 0 && tz > 0 ? Node(i + 1, j + 1) : (tx > 0 ? b : c);
                return a * (1 - tx) * (1 - tz) + b * tx * (1 - tz) + c * (1 - tx) * tz + e * tx * tz;
            }

            static readonly (int dx, int dz, double dist)[] CapOffsets = BuildOffsets();

            static (int, int, double)[] BuildOffsets()
            {
                var l = new List<(int, int, double)>();
                for (int dz = -CapRadius; dz <= CapRadius; dz++)
                    for (int dx = -CapRadius; dx <= CapRadius; dx++)
                        if ((dx != 0 || dz != 0) && Gcd(Math.Abs(dx), Math.Abs(dz)) == 1) l.Add((dx, dz, LatticeM * Math.Sqrt(dx * dx + dz * dz)));
                return l.ToArray();
            }

            static int Gcd(int a, int b) { while (b != 0) { int t = a % b; a = b; b = t; } return a; }

            /// <summary>The height of 8 m lattice node (i, j) (basin position origin + 8 x index): <see cref="RawAt"/> with
            /// the local slope cap near the river.</summary>
            public double Node(long i, long j)
            {
                var key = (i, j);
                if (_nodes.TryGetValue(key, out var cached)) return cached;
                double v = ComputeNode(i, j);
                _nodes.TryAdd(key, v);
                return v;
            }

            /// <summary>Node heights are pure functions of the data, so a per-source cache changes no result; it is
            /// thread-safe and lives only as long as this Source.</summary>
            readonly System.Collections.Concurrent.ConcurrentDictionary<(long, long), double> _nodes = new System.Collections.Concurrent.ConcurrentDictionary<(long, long), double>();

            double ComputeNode(long i, long j)
            {
                double o = WorldGrid.OriginM;
                double x = o + i * LatticeM, z = o + j * LatticeM;
                double r = RawAt(x, z);
                var rh = NearestRiver(x, z);
                if (!rh.any) return r;
                double w = 1 - Smooth(rh.halfWidth + 48, rh.halfWidth + 72, rh.d);
                if (w <= 0) return r;
                double k = Math.Tan(D.@params.maxSlopeDeg * Math.PI / 180) / Math.Sqrt(2);
                double env = r;
                foreach (var (dx, dz, dist) in CapOffsets)
                    env = Math.Min(env, RawAt(o + (i + dx) * LatticeM, o + (j + dz) * LatticeM) + k * dist);
                return r - w * (r - env);
            }

            /// <summary>Before the local cap: <see cref="HeightNoGhat"/> with each ghat's ramp blended in.</summary>
            public double RawAt(double x, double z)
            {
                double h = HeightNoGhat(x, z);
                foreach (var g in _ghats)
                {
                    if (x < g.x0 || x > g.x1) continue;
                    double zc = Math.Max(g.z0, Math.Min(g.z1, z));
                    double dz = Math.Abs(z - zc);
                    if (dz >= GhatBlendM) continue;
                    double w = 1 - Smooth(0, GhatBlendM, dz);
                    if (x <= g.edge)
                    {
                        double top = HeightNoGhat(g.x0, zc);
                        double t = (x - g.x0) / Math.Max(1e-6, g.edge - g.x0);
                        double ramp = top + (g.level + D.@params.ghatWaterStepM - top) * t;
                        h = h * (1 - w) + ramp * w;
                    }
                    else h = Math.Min(h, h * (1 - w) + (g.level - 0.6) * w);   // the last step is under water
                }
                return h;
            }

            public (double top, double bottom, double length, double slopeDeg) GhatProfile(Ghat gh)
            {
                var g = _ghats.First(b => b.g.id == gh.id);
                double zc = (g.z0 + g.z1) / 2;
                double top = HeightAt(g.x0, zc), bottom = HeightAt(g.edge, zc), len = g.edge - g.x0;
                return (top, bottom, len, Math.Atan2(top - bottom, len) * 180 / Math.PI);
            }

            public (double x0, double x1, double z0, double z1, double edge) GhatBounds(Ghat gh)
            {
                var g = _ghats.First(b => b.g.id == gh.id);
                return (g.x0, g.x1, g.z0, g.z1, g.edge);
            }

            static double Smooth(double e0, double e1, double x)
            {
                double t = Math.Max(0, Math.Min(1, (x - e0) / (e1 - e0)));
                return t * t * (3 - 2 * t);
            }

            // ------------------------------------------------------------------ localised inputs (what can reach a box)

            /// <summary>Everything <see cref="HeightAt"/> reads for points inside the box: the base samples under it, the
            /// river segments within reach, the ghats whose blend touches it (with the base strip their top is read from),
            /// and the parameters. An edit elsewhere leaves these bytes, and so the cell, unchanged.</summary>
            public void AppendInputs(WorldGen.Bytes b, double x0, double z0, double x1, double z1)
            {
                // a node reads raw ground within the cap's reach, and a point between nodes reads the nodes around it
                double m = (CapRadius + 1) * LatticeM;
                x0 -= m; z0 -= m; x1 += m; z1 += m;
                var p = D.@params;
                b.S("params").D(p.bankFreeboardM).D(p.leveeGrade).D(p.ghatWaterStepM).D(GhatBlendM).D(p.maxSlopeDeg).I(CapRadius).D(LatticeM);
                AppendBase(b, x0, z0, x1, z1);
                AppendRiverSegments(b, x0, z0, x1, z1, _reach);
                foreach (var g in _ghats)
                {
                    if (g.x1 < x0 || g.x0 > x1 || g.z1 + GhatBlendM < z0 || g.z0 - GhatBlendM > z1) continue;
                    b.S(g.g.id).D(g.level).Ds(g.g.poly);
                    // the ramp's top is read at the ghat's landward edge: its ground is an input too
                    AppendBase(b, g.x0, g.z0 - GhatBlendM, g.x0, g.z1 + GhatBlendM);
                    AppendRiverSegments(b, g.x0, g.z0 - GhatBlendM, g.x0, g.z1 + GhatBlendM, _reach);
                }
            }

            public void AppendWaterInputs(WorldGen.Bytes b, double x0, double z0, double x1, double z1, double margin)
            {
                double maxHw = D.rivers.SelectMany(r => r.halfWidths).DefaultIfEmpty(0).Max();
                AppendRiverSegments(b, x0, z0, x1, z1, maxHw + margin + 1);
            }

            public void AppendGhatInputs(WorldGen.Bytes b, double x0, double z0, double x1, double z1)
            {
                foreach (var g in _ghats)
                    if (!(g.x1 < x0 || g.x0 > x1 || g.z1 < z0 || g.z0 > z1)) b.S(g.g.id).Ds(g.g.poly);
            }

            void AppendBase(WorldGen.Bytes b, double x0, double z0, double x1, double z1)
            {
                var g = D.@base;
                int i0 = Math.Max(0, (int)Math.Floor((x0 - g.x0) / g.step) - 1), i1 = Math.Min(g.nx - 1, (int)Math.Ceiling((x1 - g.x0) / g.step) + 1);
                int j0 = Math.Max(0, (int)Math.Floor((z0 - g.z0) / g.step) - 1), j1 = Math.Min(g.nz - 1, (int)Math.Ceiling((z1 - g.z0) / g.step) + 1);
                b.S("base").I(i0).I(j0).I(i1).I(j1);
                for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) b.F(g.h[j * g.nx + i]);
            }

            /// <summary>River segments that come within <paramref name="reach"/> of the box. The nearest-segment search
            /// for a point in the box can only pick one of them (or one further than every one of them, which does not
            /// change the result because any segment beyond reach changes nothing).</summary>
            void AppendRiverSegments(WorldGen.Bytes b, double x0, double z0, double x1, double z1, double reach)
            {
                foreach (var rv in D.rivers)
                {
                    int n = rv.pts.Length / 2;
                    b.S(rv.id);
                    for (int k = 0; k < n - 1; k++)
                    {
                        double ax = rv.pts[2 * k], az = rv.pts[2 * k + 1], bx = rv.pts[2 * k + 2], bz = rv.pts[2 * k + 3];
                        double sx0 = Math.Min(ax, bx) - reach, sx1 = Math.Max(ax, bx) + reach, sz0 = Math.Min(az, bz) - reach, sz1 = Math.Max(az, bz) + reach;
                        if (sx1 < x0 || sx0 > x1 || sz1 < z0 || sz0 > z1) continue;
                        b.I(k).D(ax).D(az).D(bx).D(bz).D(rv.levels[k]).D(rv.levels[k + 1]).D(rv.halfWidths[k]).D(rv.halfWidths[k + 1]);
                    }
                }
            }
        }
    }

    public static partial class WorldGen
    {
        /// <summary>G2 water surface: 8 m quads over the river (any corner within its half width + 6 m, so the surface
        /// runs a little under the banks), each vertex at the river's level there. Same function on every cell, so the
        /// surface is continuous across cells and tiles.</summary>
        public sealed class WaterStage : IStage
        {
            const int N = HeightStage.N;
            const double Overlap = 6.0;
            public string Id => "water";
            public int Version => 1;
            public string[] Upstream => Array.Empty<string>();

            public byte[] Inputs(Context ctx, Cell c)
            {
                var (x0, z0, x1, z1) = c.Bounds;
                var b = new Bytes();
                ctx.Terrain.AppendWaterInputs(b, x0, z0, x1, z1, Overlap);
                return b.Done();
            }

            public byte[] Generate(Context ctx, Cell c, Func<string, byte[]> up)
            {
                var (x0, z0, _, _) = c.Bounds;
                double step = WorldGrid.CellM / (double)(N - 1);
                var lv = new double[N * N];
                var inside = new bool[N * N];
                string riverId = null;
                for (int j = 0; j < N; j++)
                    for (int i = 0; i < N; i++)
                    {
                        var h = ctx.Terrain.NearestRiver(x0 + i * step, z0 + j * step);
                        lv[j * N + i] = h.any ? h.level : 0;
                        inside[j * N + i] = h.any && h.d <= h.halfWidth + Overlap;
                        if (inside[j * N + i] && riverId == null) riverId = ctx.Terrain.D.rivers[h.river].id;
                    }
                var verts = new List<Vector3>(); var cols = new List<Color32>(); var tris = new List<int>();
                var index = new Dictionary<int, int>();
                int V(int i, int j)
                {
                    int k = j * N + i;
                    if (index.TryGetValue(k, out var v)) return v;
                    verts.Add(new Vector3((float)(x0 + i * step), (float)lv[k], (float)(z0 + j * step)));
                    cols.Add(new Color32(64, 112, 128, 255));
                    return index[k] = verts.Count - 1;
                }
                for (int j = 0; j < N - 1; j++)
                    for (int i = 0; i < N - 1; i++)
                    {
                        int a = j * N + i;
                        if (!(inside[a] || inside[a + 1] || inside[a + N] || inside[a + N + 1])) continue;
                        int v00 = V(i, j), v10 = V(i + 1, j), v01 = V(i, j + 1), v11 = V(i + 1, j + 1);
                        tris.AddRange(new[] { v00, v01, v10, v10, v01, v11 });
                    }
                var elems = new List<MeshBytes.Element>();
                if (tris.Count > 0) elems.Add(new MeshBytes.Element { id = riverId, key = "water", kind = "river", firstIndex = 0, indexCount = tris.Count });
                return MeshBytes.Write("water", c, verts, cols, tris, elems);
            }
        }
    }
}
#endif
