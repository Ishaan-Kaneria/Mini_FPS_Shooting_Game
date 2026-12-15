#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G3a: the street network of the first neighbourhood, built only from the frozen M4 data
    /// (WorldPlan/export/g3a_streets.json) on the approved G2 terrain:
    /// <list type="bullet">
    /// <item>the lane and junction graph (<see cref="RoadGraph"/>) with stable ids derived from the frozen M4 ids;</item>
    /// <item>the pedestrian graph (footways, crossings, shared streets, galis, chowks, plaza, promenade, ghats, entrances);</item>
    /// <item>the surface pieces the streets stage drapes on the terrain: each a convex polygon with a height rule (terrain +
    /// a piecewise-linear offset along one axis, or an absolute deck profile), so the meshes are exact and seam-free;</item>
    /// <item>swept-path turning checks for the existing cars (Tools/blender/make_cars.py) and two assumed small vehicles.</item>
    /// </list>
    /// Nothing in the M4 layout changes: street widths, crossings, lanes, chowks, gates and slots are used as resolved.
    /// Kerb radii stay inside each street's own footway, so no corner reaches a building slot. Pure and deterministic.
    /// </summary>
    public static class WorldGenStreets
    {
        // ================================================================== input (the M4 export)

        [Serializable] public class Org { public double x, z, size; }
        [Serializable] public class Sw { public string cls; public double width; }
        [Serializable] public class St { public string id, key, name, cls; public double width; public double[] pts, poly, gatedAt; public bool pedestrianPriority; }
        [Serializable] public class Cx { public string id, street, kind; public double x, z; }
        [Serializable] public class Gl { public string key, kind; public double width; public double[] pts; }
        [Serializable] public class Ch { public string id, key; public double x, z, r; }
        [Serializable] public class Gt { public string id, key, street; public double x, z; }
        [Serializable] public class Os { public string id, key, name; public double[] poly; }
        [Serializable] public class Ac { public string slot; public double[] rects; }
        [Serializable] public class Rt { public string id, key, name, from, to; public double lengthM; }
        [Serializable] public class Tk { public string id, key, cls; public double[] pts, bridges; }
        [Serializable]
        public class Data
        {
            public int version; public string tag, commit;
            public Org origin; public Sw[] sidewalks; public double crossingMaxSpacingM;
            public St[] streets; public Cx[] crossings; public Gl[] lanes; public Ch[] chowks; public Gt[] gates;
            public Os[] openSpaces; public double[] waterEdge; public Ac[] access; public Rt[] routes; public Tk[] trunk;
        }

        public static string DefaultPath => Path.Combine(WorldGenMap.ProjectRoot, "WorldPlan", "export", "g3a_streets.json");
        public static Data LoadData(string path = null) => JsonUtility.FromJson<Data>(File.ReadAllText(path ?? DefaultPath));
        /// <summary>A shallow copy with its own lists (the elements are never mutated by the build).</summary>
        public static Data Clone(Data d)
        {
            var c = (Data)d.GetType().GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(d, null);
            c.streets = (St[])d.streets.Clone(); c.crossings = (Cx[])d.crossings.Clone(); c.lanes = (Gl[])d.lanes.Clone(); c.chowks = (Ch[])d.chowks.Clone();
            c.gates = (Gt[])d.gates.Clone(); c.openSpaces = (Os[])d.openSpaces.Clone(); c.access = (Ac[])(d.access ?? Array.Empty<Ac>()).Clone(); c.trunk = (Tk[])d.trunk.Clone();
            c.routes = (Rt[])(d.routes ?? Array.Empty<Rt>()).Clone();
            return c;
        }

        // ================================================================== parameters (provisional engineering choices, G3a)

        public static class P
        {
            public const double Offset = 0.04;          // every street surface sits 4 cm above the terrain triangle under it
            public const double KerbH = 0.15;           // raised footway
            public const double RampLen = 1.8;          // 0.15 m over 1.8 m = 1:12, the accessible ramp limit
            public const double CrossoverLen = 0.9;     // a raised lane entry rises 0.15 m over 0.9 m at the kerb line (vehicles only)
            public const double MarkLift = 0.012;       // markings and tactile paving above the surface they are on
            public const double DeckDepth = 1.2, ParapetH = 1.1, ParapetW = 0.3;
            public const double MinDeckOverWater = 6.0; // M4's bridge rule (wm_world.road_profile)
            public const double PedClearance = 2.4;     // headroom a walkway needs under a structure
            public const double Clear = 0.2;            // vehicle body clearance to a kerb in the swept-path checks
            // WORLD-008: Vara Basin roads are left-hand traffic; one parameter (driving_side) reverses every lane. Read from
            // the rule's data, never typed here. A test may override it (the reversal check), null = the rule's value.
            public static string DrivingSideOverride;
            public static string DrivingSide
            {
                get
                {
                    var v = DrivingSideOverride ?? RuleParams.Text("WORLD-008", "driving_side");
                    if (v != "left" && v != "right") throw new InvalidOperationException($"WORLD-008 driving_side must be left or right, not '{v}'");
                    return v;
                }
            }
            public static double DesignKerbRadius(string cls) => cls == "arterial" || cls == "collector" ? 6 : cls == "street" ? 4 : 3;
            public static double Grade(string cls) => cls == "arterial" ? 0.06 : cls == "collector" ? 0.08 : cls == "street" ? 0.08 : 0.10;   // M4 config grades
        }

        // ================================================================== vehicles

        public struct Vehicle
        {
            public string name; public double L, W, wb, fo, ro, steerDeg; public bool provisional; public RoadGraph.Access cls;
            public double Rmin => wb / Math.Tan(steerDeg * Math.PI / 180);
        }

        /// <summary>From Tools/blender/make_cars.py (L, W, front and rear axle) and DrivableCar.maxSteer (36 degrees). The
        /// auto-rickshaw and two-wheeler are assumed (no model yet): provisional.</summary>
        public static readonly Vehicle[] Vehicles =
        {
            new Vehicle { name = "Saloon", L = 4.72, W = 1.84, wb = 2.84, fo = 0.94, ro = 0.94, steerDeg = 36, cls = RoadGraph.Access.Car },
            new Vehicle { name = "Hatch", L = 3.98, W = 1.76, wb = 2.52, fo = 0.71, ro = 0.75, steerDeg = 36, cls = RoadGraph.Access.Car },
            new Vehicle { name = "Pickup", L = 5.32, W = 1.88, wb = 3.22, fo = 1.00, ro = 1.10, steerDeg = 36, cls = RoadGraph.Access.Car },
            new Vehicle { name = "Minibus", L = 5.00, W = 1.90, wb = 3.30, fo = 0.78, ro = 0.92, steerDeg = 36, cls = RoadGraph.Access.Transit | RoadGraph.Access.Emergency },
            new Vehicle { name = "Auto-rickshaw (assumed)", L = 2.64, W = 1.30, wb = 2.00, fo = 0.35, ro = 0.29, steerDeg = 42, provisional = true, cls = RoadGraph.Access.Auto },
            new Vehicle { name = "Two-wheeler (assumed)", L = 1.90, W = 0.75, wb = 1.30, fo = 0.30, ro = 0.30, steerDeg = 34, provisional = true, cls = RoadGraph.Access.TwoWheeler },
        };
        public static Vehicle Reference => Vehicles[0];

        // ================================================================== geometry helpers

        public struct V2
        {
            public double x, z;
            public V2(double x, double z) { this.x = x; this.z = z; }
            public static V2 operator +(V2 a, V2 b) => new V2(a.x + b.x, a.z + b.z);
            public static V2 operator -(V2 a, V2 b) => new V2(a.x - b.x, a.z - b.z);
            public static V2 operator *(V2 a, double s) => new V2(a.x * s, a.z * s);
            public double Dot(V2 o) => x * o.x + z * o.z;
            public double Len => Math.Sqrt(x * x + z * z);
            public V2 Unit => this * (1.0 / Math.Max(1e-12, Len));
            public V2 Left => new V2(-z, x);
            public override string ToString() => $"{x:F2},{z:F2}";
        }

        public static List<V2> ClipHalf(List<V2> p, V2 n, double c, bool keepBelow)
        {
            var o = new List<V2>(p.Count + 2);
            for (int i = 0; i < p.Count; i++)
            {
                var a = p[i]; var b = p[(i + 1) % p.Count];
                double da = a.Dot(n) - c, db = b.Dot(n) - c;
                if (!keepBelow) { da = -da; db = -db; }
                if (da <= 0) o.Add(a);
                if ((da < 0 && db > 0) || (da > 0 && db < 0)) { double t = da / (da - db); o.Add(a + (b - a) * t); }
            }
            return o;
        }

        public static List<V2> ClipRect(List<V2> p, double x0, double z0, double x1, double z1)
        {
            p = ClipHalf(p, new V2(1, 0), x0, false); if (p.Count < 3) return p;
            p = ClipHalf(p, new V2(1, 0), x1, true); if (p.Count < 3) return p;
            p = ClipHalf(p, new V2(0, 1), z0, false); if (p.Count < 3) return p;
            return ClipHalf(p, new V2(0, 1), z1, true);
        }

        /// <summary>A convex polygon's thickness: its area over its longest chord.</summary>
        public static double Width(List<V2> p)
        {
            double d = 0;
            for (int i = 0; i < p.Count; i++) for (int j = i + 1; j < p.Count; j++) d = Math.Max(d, (p[i] - p[j]).Len);
            return d > 0 ? Math.Abs(Area(p)) / d : 0;
        }

        public static double Area(List<V2> p) { double a = 0; for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; a += u.x * v.z - v.x * u.z; } return a / 2; }

        /// <summary>A convex polygon minus a convex polygon, as convex pieces (successive half-plane splits).</summary>
        public static List<List<V2>> Subtract(List<V2> poly, List<V2> hole)
        {
            var outPieces = new List<List<V2>>();
            var rest = poly;
            bool ccw = Area(hole) > 0;
            for (int i = 0; i < hole.Count && rest.Count >= 3; i++)
            {
                var a = hole[i]; var b = hole[(i + 1) % hole.Count];
                var e = (b - a); var n = ccw ? new V2(e.z, -e.x) : new V2(-e.z, e.x);   // outward normal
                double c = a.Dot(n);
                var outside = ClipHalf(rest, n, c, false);
                // a piece under 1 mm wide is not kept: float32 tile vertices and PhysX cooking cannot hold it (G3A-21a)
                if (outside.Count >= 3 && Math.Abs(Area(outside)) > 1e-6 && Width(outside) >= 1e-3) outPieces.Add(outside);
                rest = ClipHalf(rest, n, c, true);
            }
            return outPieces;
        }

        public static List<V2> Rect(V2 c, V2 u, double a0, double a1, double l0, double l1)
        {
            var v = u.Left;
            return new List<V2> { c + u * a0 + v * l0, c + u * a1 + v * l0, c + u * a1 + v * l1, c + u * a0 + v * l1 };
        }

        static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        // ================================================================== height rules

        /// <summary>Height of a surface piece: terrain triangle (drape) or 0 (absolute), plus c + a piecewise-linear profile
        /// of dot(p, axis), plus a linear cross term. Pieces are split at every profile break, so each final convex piece is
        /// planar and parallel-exact to the terrain triangle under it.</summary>
        public sealed class Rule
        {
            public bool drape = true;
            public double c;
            public V2 axis = new V2(1, 0);
            public double[] t = Array.Empty<double>(), v = Array.Empty<double>();   // breakpoints and values (sorted t)
            public V2 cross = new V2(0, 0);                                          // + dot(p, cross)
            public double Profile(double s)
            {
                if (t.Length == 0) return 0;
                if (s <= t[0]) return v[0];
                for (int i = 1; i < t.Length; i++) if (s <= t[i]) return v[i - 1] + (v[i] - v[i - 1]) * (s - t[i - 1]) / Math.Max(1e-12, t[i] - t[i - 1]);
                return v[v.Length - 1];
            }
            public double Eval(V2 p) => c + Profile(p.Dot(axis)) + p.Dot(cross);
            public void Hash(WorldGen.Bytes b) { b.B(drape).D(c).D(axis.x).D(axis.z).Ds(t).Ds(v).D(cross.x).D(cross.z); }
            public static Rule Const(double c) => new Rule { c = c };
        }

        /// <summary>A surface piece: a convex polygon, its category (road, junction, pavement, bridge, deco), owner id and colour.</summary>
        public sealed class Piece
        {
            public string id, kind, sub; public Color32 col; public List<V2> poly; public Rule rule;
            public double x0, z0, x1, z1; public string hash;
            public void Seal()
            {
                x0 = poly.Min(p => p.x); x1 = poly.Max(p => p.x); z0 = poly.Min(p => p.z); z1 = poly.Max(p => p.z);
                var b = new WorldGen.Bytes().S(id).S(kind).S(sub).U8(col.r).U8(col.g).U8(col.b).I(poly.Count);
                foreach (var p in poly) b.D(p.x).D(p.z);
                rule.Hash(b); hash = WorldGen.Sha(b.Done()).Substring(0, 16);
            }
        }

        /// <summary>A vertical face along a line (kerb face, deck side, parapet face): bottom and top heights from rules.</summary>
        public sealed class Wall
        {
            public string id, kind, sub; public Color32 col; public V2 a, b; public Rule bottom, top;
            public double x0, z0, x1, z1; public string hash;
            public void Seal()
            {
                x0 = Math.Min(a.x, b.x); x1 = Math.Max(a.x, b.x); z0 = Math.Min(a.z, b.z); z1 = Math.Max(a.z, b.z);
                var h = new WorldGen.Bytes().S(id).S(kind).S(sub).U8(col.r).U8(col.g).U8(col.b).D(a.x).D(a.z).D(b.x).D(b.z);
                bottom.Hash(h); top.Hash(h); hash = WorldGen.Sha(h.Done()).Substring(0, 16);
            }
        }

        public static class Col
        {
            public static readonly Color32 Asphalt = new Color32(58, 58, 60, 255), Shoulder = new Color32(78, 76, 72, 255),
                Shared = new Color32(150, 136, 112, 255), Bazaar = new Color32(166, 146, 116, 255), Footway = new Color32(158, 154, 146, 255),
                Kerb = new Color32(192, 190, 182, 255), Gali = new Color32(138, 126, 104, 255), Chowk = new Color32(150, 134, 108, 255),
                Plaza = new Color32(176, 160, 128, 255), Promenade = new Color32(168, 150, 120, 255), Deck = new Color32(66, 66, 68, 255),
                Concrete = new Color32(150, 150, 145, 255), Parapet = new Color32(186, 183, 176, 255), Mark = new Color32(236, 236, 230, 255),
                Tactile = new Color32(226, 186, 40, 255);
        }

        // ================================================================== the network

        public sealed class Street
        {
            public St src; public V2 a, b, u; public double len, w, cw, sw, shoulder, laneW; public int lanesPerDir; public bool shared, axisX;
            public RoadGraph.Access access; public string accessClass, speedClass; public float speed;
            public double T(V2 p) => (p - a).Dot(u);
            public V2 At(double t) => a + u * t;
            public string Cls => src.cls;
        }

        public sealed class Arm { public Street s; public V2 u; public double half => s.shared ? s.w / 2 : s.cw / 2; public double sw => s.shared ? 0 : s.sw; }

        public sealed class Node
        {
            public string id, kind; public V2 p; public List<Street> streets = new List<Street>(); public List<Arm> arms = new List<Arm>();
            public double hx, hz;   // junction box half extents (x, z)
            public string refId;
        }

        public sealed class Corner { public Node n; public Arm a1, a2; public V2 K, u1, u2; public double s1, s2, rk; }   // s1 = footway of a1's street on the a2 side, etc.

        public sealed class TurnResult
        {
            public string connector, vehicle, node, turn; public bool ok, encroach; public double R, oIn, oOut;
            public List<V2> path; public List<double> heading;
        }

        public sealed class Network
        {
            public Data D; public WorldGenTerrain.Source T;
            public double ox, oz, size;
            public List<Street> Streets = new List<Street>();
            public List<Node> Nodes = new List<Node>();
            public List<Corner> Corners = new List<Corner>();
            public List<Piece> Pieces = new List<Piece>();
            public List<Wall> Walls = new List<Wall>();
            public RoadGraph Graph = new RoadGraph();
            public List<TurnResult> Turns = new List<TurnResult>();
            public List<string> Notes = new List<string>();
            public (double x0, double x1, double z, double ww, double cw, double sw, Rule deck)? Bridge;
            public string InputHash;
            public double AbutmentEndX = double.NaN;
            readonly Dictionary<string, Node> _nodeById = new Dictionary<string, Node>();

            public List<(string id, V2 at)> Entrances = new List<(string, V2)>();
            /// <summary>The frozen M4 building plots near the area (convex quads): no street surface is laid on one.</summary>
            public List<(string id, List<V2> poly)> Plots = new List<(string, List<V2>)>();

            public static Network LoadDefault(WorldGenTerrain.Source t = null) => Build(LoadData(), t ?? WorldGenTerrain.Source.LoadDefault(), WorldGenMap.Load());

            public static List<(string id, V2 at)> EntrancesOf(WorldGenMap.Map m)
            {
                var l = new List<(string, V2)>();
                foreach (var s in m.slots)
                    for (int k = 0; k + 1 < (s.entrances?.Length ?? 0); k += 2) l.Add(($"{s.id}:E{k / 2 + 1}", new V2(s.entrances[k], s.entrances[k + 1])));
                return l;
            }

            public static Network Build(Data d, WorldGenTerrain.Source t, WorldGenMap.Map m) =>
                Build(d, t, EntrancesOf(m), m.slots.Where(s => s.poly != null && s.poly.Length >= 6).Select(s => (s.id, Pts(s.poly))).ToList());

            // ---- terrain: the triangle surface exactly as SurfaceStage meshes it (diagonal (i, j+1)-(i+1, j))
            public double TerrainTri(double x, double z) => TerrainTri(x, z, false);

            /// <summary>The terrain triangle height; unity = Unity Terrain's split (diagonal (i, j)-(i+1, j+1), option A),
            /// measured in G3a: the opposite diagonal reproduces Unity's SampleHeight to 0.5 mm.</summary>
            public double TerrainTri(double x, double z, bool unity)
            {
                double o = WorldGrid.OriginM, L = WorldGenTerrain.LatticeM;
                double fi = (x - o) / L, fj = (z - o) / L;
                long i = (long)Math.Floor(fi), j = (long)Math.Floor(fj);
                double tx = fi - i, tz = fj - j;
                if (unity)
                {
                    double h00 = (float)T.Node(i, j), h11 = (float)T.Node(i + 1, j + 1);
                    return tx >= tz ? h00 + ((float)T.Node(i + 1, j) - h00) * tx + (h11 - (float)T.Node(i + 1, j)) * tz
                                    : h00 + ((float)T.Node(i, j + 1) - h00) * tz + (h11 - (float)T.Node(i, j + 1)) * tx;
                }
                if (tx + tz <= 1)
                {
                    double a = (float)T.Node(i, j), b = (float)T.Node(i + 1, j), c = (float)T.Node(i, j + 1);
                    return a + (b - a) * tx + (c - a) * tz;
                }
                double d = (float)T.Node(i + 1, j + 1), cc = (float)T.Node(i, j + 1), bb = (float)T.Node(i + 1, j);
                return d + (cc - d) * (1 - tx) + (bb - d) * (1 - tz);
            }

            public double Height(Rule r, V2 p) => (r.drape ? TerrainTri(p.x, p.z) : 0) + r.Eval(p);

            public static Network Build(Data d, WorldGenTerrain.Source t, List<(string id, V2 at)> entrances, List<(string id, List<V2> poly)> plots)
            {
                // canonical order: the result never depends on the order of the input lists
                d = Clone(d);
                d.streets = d.streets.OrderBy(x => x.id, StringComparer.Ordinal).ToArray();
                d.crossings = d.crossings.OrderBy(x => x.id, StringComparer.Ordinal).ToArray();
                d.lanes = d.lanes.OrderBy(x => x.key, StringComparer.Ordinal).ToArray();
                d.chowks = d.chowks.OrderBy(x => x.id, StringComparer.Ordinal).ToArray();
                d.gates = d.gates.OrderBy(x => x.id, StringComparer.Ordinal).ToArray();
                d.openSpaces = d.openSpaces.OrderBy(x => x.id, StringComparer.Ordinal).ToArray();
                d.access = (d.access ?? Array.Empty<Ac>()).OrderBy(x => x.slot, StringComparer.Ordinal).ToArray();
                d.trunk = d.trunk.OrderBy(x => x.id, StringComparer.Ordinal).ToArray();
                entrances = entrances.OrderBy(e => e.id, StringComparer.Ordinal).ToList();
                double ax0 = d.origin.x - 16, az0 = d.origin.z - 16, ax1 = d.origin.x + d.origin.size + 16, az1 = d.origin.z + d.origin.size + 16;
                plots = plots.Where(q => q.poly.Max(v => v.x) > ax0 && q.poly.Min(v => v.x) < ax1 && q.poly.Max(v => v.z) > az0 && q.poly.Min(v => v.z) < az1)
                             .OrderBy(q => q.id, StringComparer.Ordinal).ToList();
                var n = new Network { D = d, T = t, ox = d.origin.x, oz = d.origin.z, size = d.origin.size, Entrances = entrances, Plots = plots };
                n.Make();
                return n;
            }

            void Make()
            {
                var swByCls = D.sidewalks.ToDictionary(s => s.cls, s => s.width);
                foreach (var s in D.streets.OrderBy(s => s.id, StringComparer.Ordinal))
                {
                    var st = new Street { src = s, a = new V2(s.pts[0], s.pts[1]), b = new V2(s.pts[2], s.pts[3]), w = s.width };
                    st.len = (st.b - st.a).Len; st.u = (st.b - st.a).Unit; st.axisX = Math.Abs(st.u.x) > 0.5;
                    st.shared = !swByCls.ContainsKey(s.cls);
                    st.sw = st.shared ? 0 : swByCls[s.cls];
                    st.cw = st.shared ? st.w : st.w - 2 * st.sw;
                    if (s.cls == "arterial") { st.lanesPerDir = 2; st.laneW = 3.0; }
                    else if (s.cls == "collector") { st.lanesPerDir = 1; st.laneW = 3.5; }
                    else if (s.cls == "street") { st.lanesPerDir = 1; st.laneW = Math.Min(3.0, st.cw / 2); }
                    else { st.lanesPerDir = 1; st.laneW = (st.cw - 1.0) / 2; }
                    st.shoulder = (st.cw - 2 * st.lanesPerDir * st.laneW) / 2;
                    Streets.Add(st);
                }
                MakeNodes();
                Classify();
                MakeBridge();
                MakeCorners();
                MakePieces();
                MakeVehicleGraph();
                MakePedGraph();
                if (PaveEntranceWalks()) MakePedGraph();   // the paths are now paving: heights and link kinds change
                var hb = new WorldGen.Bytes().S(D.tag).S(D.commit).S(P.DrivingSide);
                foreach (var p in Pieces) hb.S(p.hash);
                foreach (var w in Walls) hb.S(w.hash);
                InputHash = WorldGen.Sha(hb.Done());
                Graph.drivingSide = P.DrivingSide; Graph.baseline = $"{D.tag} {D.commit}"; Graph.inputHash = InputHash;
            }

            bool OnBoundary(V2 p) => Math.Abs(p.x - ox) < 0.5 || Math.Abs(p.x - (ox + size)) < 0.5 || Math.Abs(p.z - oz) < 0.5 || Math.Abs(p.z - (oz + size)) < 0.5;

            Node NodeAt(V2 p, string kind)
            {
                foreach (var x in Nodes) if ((x.p - p).Len < 0.5) return x;
                var nd = new Node { p = p, kind = kind }; Nodes.Add(nd); return nd;
            }

            void MakeNodes()
            {
                // junctions: every crossing or T of two centrelines (streets are straight, axis-aligned)
                for (int i = 0; i < Streets.Count; i++)
                    for (int j = i + 1; j < Streets.Count; j++)
                    {
                        var s1 = Streets[i]; var s2 = Streets[j];
                        if (s1.axisX == s2.axisX)
                        {
                            // collinear streets meeting end to end (Manek and Kansara Bazaar) share a node
                            foreach (var e1 in new[] { s1.a, s1.b }) foreach (var e2 in new[] { s2.a, s2.b })
                                if ((e1 - e2).Len < 0.5) { var nd = NodeAt(e1, "junction"); Add(nd, s1); Add(nd, s2); }
                            continue;
                        }
                        var h = s1.axisX ? s1 : s2; var v = s1.axisX ? s2 : s1;
                        var p = new V2(v.a.x, h.a.z);
                        double th = h.T(p), tv = v.T(p);
                        if (th < -0.5 || th > h.len + 0.5 || tv < -0.5 || tv > v.len + 0.5) continue;
                        var node = NodeAt(p, "junction"); Add(node, s1); Add(node, s2);
                    }
                // ends: on the neighbourhood boundary (external) or dead ends
                foreach (var s in Streets)
                    foreach (var e in new[] { s.a, s.b })
                    {
                        if (Nodes.Any(x => (x.p - e).Len < 0.5)) continue;
                        var nd = NodeAt(e, OnBoundary(e) ? "external" : "end"); Add(nd, s);
                    }
                // pol gate (Desai ni Pol)
                foreach (var s in Streets.Where(s => s.src.gatedAt != null && s.src.gatedAt.Length == 2))
                {
                    var nd = NodeAt(new V2(s.src.gatedAt[0], s.src.gatedAt[1]), "gate"); Add(nd, s);
                }
                foreach (var nd in Nodes)
                {
                    nd.streets = nd.streets.OrderBy(s => s.src.id, StringComparer.Ordinal).ToList();
                    string tag = nd.kind == "junction" ? "J" : nd.kind == "external" ? "X" : nd.kind == "gate" ? "G" : "E";
                    nd.id = tag + ":" + string.Join("+", nd.streets.Select(s => s.src.id)) + (nd.kind == "junction" ? "" : $"@{s0(nd)}");
                    foreach (var s in nd.streets)
                    {
                        double tn = s.T(nd.p);
                        if (tn < s.len - 0.5) nd.arms.Add(new Arm { s = s, u = s.u });
                        if (tn > 0.5) nd.arms.Add(new Arm { s = s, u = s.u * -1 });
                    }
                    nd.hx = nd.arms.Where(a => Math.Abs(a.u.z) > 0.5).Select(a => a.half).DefaultIfEmpty(0).Max();
                    nd.hz = nd.arms.Where(a => Math.Abs(a.u.x) > 0.5).Select(a => a.half).DefaultIfEmpty(0).Max();
                    if (nd.kind != "junction" || nd.arms.Select(a => a.s.axisX).Distinct().Count() < 2) { nd.hx = nd.hz = 0; }
                }
                string s0(Node nd) => $"{(int)Math.Round(nd.streets[0].T(nd.p))}";
                foreach (var nd in Nodes) _nodeById[nd.id] = nd;
            }

            static void Add(Node nd, Street s) { if (!nd.streets.Contains(s)) nd.streets.Add(s); }

            List<Node> NodesOn(Street s) => Nodes.Where(n => n.streets.Contains(s)).OrderBy(n => s.T(n.p)).ToList();

            /// <summary>Accessibility from the frozen M4 street data, never by widening (provisional rules, G3a report).</summary>
            void Classify()
            {
                const RoadGraph.Access car = RoadGraph.Access.Car | RoadGraph.Access.Auto | RoadGraph.Access.TwoWheeler | RoadGraph.Access.Emergency | RoadGraph.Access.Police;
                const RoadGraph.Access small = RoadGraph.Access.Auto | RoadGraph.Access.TwoWheeler;
                foreach (var s in Streets)
                {
                    if (s.Cls == "arterial") { s.access = car | RoadGraph.Access.Transit; s.speed = 40; s.speedClass = "urban"; }
                    else if (s.Cls == "collector") { s.access = car | RoadGraph.Access.Transit; s.speed = 30; s.speedClass = "local"; }
                    else if (s.Cls == "street") { s.access = car; s.speed = 25; s.speedClass = "local"; }
                    else if (s.src.pedestrianPriority) { s.access = small | RoadGraph.Access.Emergency; s.speed = 10; s.speedClass = "slow"; }
                    else if (s.src.gatedAt != null && s.src.gatedAt.Length == 2) { s.access = small; s.speed = 10; s.speedClass = "slow"; }
                    else s.access = small;
                    if (s.shared) s.access |= RoadGraph.Access.Pedestrian;
                }
                // a shared lane is car-accessible only when at least 7 m wide and both its ends reach car streets or the
                // edge of the generated area (no car is led into a dead end it cannot leave)
                foreach (var s in Streets.Where(s => s.Cls == "lane" && !s.src.pedestrianPriority && (s.src.gatedAt == null || s.src.gatedAt.Length == 0)))
                {
                    var ends = NodesOn(s); var e0 = ends.First(); var e1 = ends.Last();
                    bool Reach(Node e) => e.kind == "external" || e.streets.Any(o => o != s && (o.Cls != "lane"));
                    if (s.w >= 7 && Reach(e0) && Reach(e1)) { s.access = RoadGraph.Access.Car | RoadGraph.Access.Auto | RoadGraph.Access.TwoWheeler | RoadGraph.Access.Emergency | RoadGraph.Access.Police | RoadGraph.Access.Pedestrian; s.speed = 15; s.speedClass = "slow"; }
                    else { s.speed = 10; s.speedClass = "slow"; }
                }
                foreach (var s in Streets)
                    s.accessClass = (s.access & RoadGraph.Access.Car) != 0 ? "car" : (s.access & (RoadGraph.Access.Auto | RoadGraph.Access.TwoWheeler)) != 0 ? "small-vehicle" : "pedestrian";
            }

            // ---- the trunk road's bridge: a deck from its west abutment to the edge of the tiles, M4's rule (linear between
            // abutments, at least 6 m over the water), with the terrain's cross-fall at the abutment so the joint is flush
            void MakeBridge()
            {
                foreach (var tk in D.trunk)
                    for (int k = 0; k + 3 < (tk.bridges?.Length ?? 0); k += 4)
                    {
                        var w0 = new V2(tk.bridges[k], tk.bridges[k + 1]); var e0 = new V2(tk.bridges[k + 2], tk.bridges[k + 3]);
                        var st = Streets.FirstOrDefault(s => s.axisX && Math.Abs(s.a.z - w0.z) < 1.5 && w0.x > s.a.x && w0.x < s.b.x);
                        if (st == null) continue;
                        double x0 = Math.Min(w0.x, e0.x), xEnd = Math.Max(w0.x, e0.x), xTile = ox + size;
                        double z = st.a.z, yW = TerrainTri(x0, z) + P.Offset, yE = T.HeightAt(xEnd, e0.z) + P.Offset;
                        var ts = new List<double>(); var vs = new List<double>();
                        for (double x = x0; x <= xTile + 1e-6; x += 4)
                        {
                            double lin = yW + (yE - yW) * (x - x0) / (xEnd - x0);
                            double wl = T.WaterLevelAt(x, z, 2);
                            // over land the deck also clears the ground under its whole width (within 2 m either side of this station)
                            double ground = double.MinValue;
                            for (double gx = x - 2; gx <= x + 2 + 1e-9; gx += 0.5)
                                for (double l = -st.w / 2; l <= st.w / 2 + 1e-9; l += 0.5) ground = Math.Max(ground, TerrainTri(gx, z + l));
                            ts.Add(x); vs.Add(Math.Max(double.IsNaN(wl) ? lin : Math.Max(lin, wl + P.MinDeckOverWater), ground + P.Offset));
                        }
                        // smooth the knee where the 6 m rule lifts the deck: a deck has no corners (grade limit of its class)
                        double g = P.Grade(st.Cls);
                        for (int it = 0; it < 4; it++)
                        {
                            for (int i = 1; i < vs.Count; i++) vs[i] = Math.Max(vs[i], vs[i - 1] - g * 4);
                            for (int i = vs.Count - 2; i >= 0; i--) vs[i] = Math.Max(vs[i], vs[i + 1] - g * 4);
                        }
                        vs[0] = yW;
                        for (int i = 1; i < vs.Count; i++) vs[i] = Math.Min(vs[i], vs[i - 1] + g * 4);
                        double cf = (TerrainTri(x0, z + st.cw / 2) - TerrainTri(x0, z - st.cw / 2)) / st.cw;
                        var rule = new Rule { drape = false, c = -z * cf, axis = new V2(1, 0), t = ts.ToArray(), v = vs.ToArray(), cross = new V2(0, cf) };
                        Bridge = (x0, xTile, z, st.w, st.cw, st.sw, rule);
                        var head = NodeAt(new V2(x0, z), "bridge-head"); Add(head, st);
                        head.id = $"B:{tk.id}+{st.src.id}@W"; head.arms.Add(new Arm { s = st, u = st.u * -1 }); head.arms.Add(new Arm { s = st, u = st.u });
                        _nodeById[head.id] = head;
                        var ext = NodeAt(new V2(xTile, z), "external"); Add(ext, st); ext.id = $"X:{tk.id}+{st.src.id}@E"; ext.arms.Add(new Arm { s = st, u = st.u * -1 });
                        _nodeById[ext.id] = ext;
                        // the street's own end point (on the deck) is not a node: the deck carries the street on
                        var stEnd = Nodes.FirstOrDefault(nd => (nd.p - st.b).Len < 0.5 && nd.streets.Count == 1 && nd != ext);
                        if (stEnd != null) Nodes.Remove(stEnd);
                        Notes.Add($"bridge {tk.key}: deck from x {x0:F1} (abutment {yW:F2} m) to the tile edge x {xTile:F0}; east abutment {xEnd:F1} ({yE:F2} m) outside the tiles; cross-fall {cf:P1}");
                    }
            }

            double BridgeX0(Street s) => Bridge.HasValue && s.axisX && Math.Abs(s.a.z - Bridge.Value.z) < 1.5 ? Bridge.Value.x0 : double.MaxValue;

            void MakeCorners()
            {
                foreach (var nd in Nodes.Where(n => n.kind == "junction"))
                    foreach (var a1 in nd.arms)
                        foreach (var a2 in nd.arms)
                        {
                            if (a1 == a2 || Math.Abs(a1.u.Dot(a2.u)) > 0.1) continue;
                            if (a1.u.x * a2.u.z - a1.u.z * a2.u.x <= 0) continue;   // each quadrant once (a2 is 90 degrees anticlockwise of a1)
                            double s1 = a1.sw, s2 = a2.sw;
                            // a kerb radius only between two kerbed streets, inside both footways (no corner reaches a plot);
                            // a lane mouth has a continuous footway across it instead (raised lane entry)
                            double rk = (s1 > 0 && s2 > 0) ? Math.Min(P.DesignKerbRadius(Lower(a1.s.Cls, a2.s.Cls)), Math.Min(s1, s2)) : 0;
                            var K = nd.p + a1.u * a2.half + a2.u * a1.half;
                            Corners.Add(new Corner { n = nd, a1 = a1, a2 = a2, K = K, u1 = a1.u, u2 = a2.u, s1 = s1, s2 = s2, rk = rk });
                        }
            }

            static string Lower(string a, string b) { var o = new[] { "lane", "street", "collector", "arterial" }; return Array.IndexOf(o, a) < Array.IndexOf(o, b) ? a : b; }

            // ================================================================== surface pieces

            void Add(Piece p) { if (p.poly.Count >= 3 && Math.Abs(Area(p.poly)) > 1e-4) { p.Seal(); Pieces.Add(p); } }
            void AddWall(Wall w) { if ((w.b - w.a).Len > 1e-3) { w.Seal(); Walls.Add(w); } }

            /// <summary>Where a street's footway on side <paramref name="side"/> (+1 left of u, -1 right) is interrupted, and where its
            /// walk line ends: at every node with an arm towards that side.</summary>
            List<(double t0, double t1, Node n, Arm arm, double walk0, double walk1)> Blocks(Street s, int side)
            {
                var v = s.u.Left * side;
                var list = new List<(double, double, Node, Arm, double, double)>();
                foreach (var nd in NodesOn(s).Where(n => n.kind == "junction"))
                {
                    double tn = s.T(nd.p);
                    var arm = nd.arms.FirstOrDefault(a => a.s != s && (a.u - v).Len < 1e-6);
                    if (arm == null) continue;
                    double rkM = Corners.Where(c => c.n == nd && (c.a1 == arm || c.a2 == arm)).Select(c => c.rk).DefaultIfEmpty(0).Max();
                    double reach = arm.half + Math.Max(arm.sw, rkM), walk = arm.half + arm.sw / 2;
                    list.Add((tn - reach, tn + reach, nd, arm, tn - walk, tn + walk));
                }
                return list;
            }

            /// <summary>Kerb ramps (perpendicular, 1:12, inside the footway) at each zebra: crossing id -> (street, side, t0, t1).</summary>
            public Dictionary<string, List<(Street s, int side, double f0, double f1)>> KerbRamps = new Dictionary<string, List<(Street, int, double, double)>>();
            /// <summary>Raised lane entries: a shared lane meets a kerbed street; the footway runs on across the lane mouth.</summary>
            public List<(Street lane, Node n, Street bar, string id)> RaisedMouths = new List<(Street, Node, Street, string)>();

            Rule FootwayRule => Rule.Const(P.Offset + P.KerbH);

            /// <summary>A shared lane's height along its length: road level, rising 0.15 m over 0.9 m at the kerb line of a
            /// kerbed street it meets (a vehicle crossover), level with the footway across that footway, then down at 1:12.</summary>
            Rule LaneRule(Street s)
            {
                var ramps = new List<(double a, double b, double c, double d)>();   // up from a to b, flat to c, down to d (t along s)
                foreach (var m in RaisedMouths.Where(m => m.lane == s))
                {
                    double tn = s.T(m.n.p), e = m.bar.cw / 2, w = m.bar.sw;
                    foreach (var a in m.n.arms.Where(a => a.s == s))
                    {
                        double sg = a.u.Dot(s.u) > 0 ? 1 : -1;
                        double p0 = tn + sg * e, p1 = tn + sg * (e + P.CrossoverLen), p2 = tn + sg * (e + w), p3 = tn + sg * (e + w + P.RampLen);
                        ramps.Add(sg > 0 ? (p0, p1, p2, p3) : (p3, p2, p1, p0));
                    }
                }
                if (ramps.Count == 0) return Rule.Const(P.Offset);
                var ts = new List<double>(); var vs = new List<double>();
                foreach (var r in ramps.OrderBy(r => r.a)) { ts.AddRange(new[] { r.a, r.b, r.c, r.d }); vs.AddRange(new[] { 0.0, P.KerbH, P.KerbH, 0.0 }); }
                for (int i = 1; i < ts.Count; i++) if (ts[i] < ts[i - 1] - 1e-9) Notes.Add($"lane {s.src.name}: raised entries overlap (check the profile)");
                double o = s.a.Dot(s.u);
                return new Rule { c = P.Offset, axis = s.u, t = ts.Select(t => t + o).ToArray(), v = vs.ToArray() };
            }

            void MakePieces()
            {
                var crossings = new List<RoadGraph.Crossing>();
                // zebras at M4's positions: a 2.4 m kerb ramp on each footway, centred on the zebra, tactile paving at its foot
                var built = new List<(Street s, double tc, string id)>();
                foreach (var cx in D.crossings)
                {
                    var s = Streets.First(x => x.src.id == cx.street);
                    double tc = s.T(new V2(cx.x, cx.z));
                    if (tc >= BridgeX0(s) - s.a.x - 4) { Notes.Add($"crossing {cx.id} on the bridge deck: not built"); continue; }
                    double f0 = tc - 1.2, f1 = tc + 1.2;
                    var c = s.At(tc);
                    var twin = built.FirstOrDefault(b => b.s == s && Math.Abs(b.tc - tc) < 4);
                    if (twin.id != null)
                    {
                        // M4 placed two zebras within one zebra's width (one per bazaar at the same junction): one is built,
                        // both ids are kept
                        crossings.Add(new RoadGraph.Crossing { id = cx.id, segment = s.src.id, x = c.x, z = c.z, kind = cx.kind + $" (same zebra as {twin.id})", lengthM = (float)s.cw, tactile = true, signal = cx.kind.Contains("signal") });
                        Notes.Add($"M4 crossings {twin.id} and {cx.id} are {Math.Abs(twin.tc - tc):F1} m apart on {s.src.name}: built as one zebra, both ids kept");
                        continue;
                    }
                    built.Add((s, tc, cx.id));
                    crossings.Add(new RoadGraph.Crossing { id = cx.id, segment = s.src.id, x = c.x, z = c.z, kind = cx.kind, lengthM = (float)s.cw, tactile = true, signal = cx.kind.Contains("signal") });
                    for (double l = -s.cw / 2 + 0.25; l + 0.5 <= s.cw / 2 - 0.25 + 1e-6; l += 1.0)
                        Add(new Piece { id = cx.id, kind = "deco", sub = "zebra", col = Col.Mark, poly = Rect(s.a, s.u, tc - 2, tc + 2, l, l + 0.5), rule = Rule.Const(P.Offset + P.MarkLift) });
                    if (s.shared) continue;
                    KerbRamps[cx.id] = new List<(Street, int, double, double)>();
                    foreach (int sd in new[] { 1, -1 })
                    {
                        KerbRamps[cx.id].Add((s, sd, f0, f1));
                        var n = s.u.Left * sd; double e = s.a.Dot(n) + s.cw / 2;
                        var ramp = new Rule { c = P.Offset + P.MarkLift, axis = n, t = new[] { e, e + P.RampLen }, v = new[] { 0.0, P.KerbH } };
                        double l0 = sd > 0 ? s.cw / 2 : -s.cw / 2 - 0.6, l1 = sd > 0 ? s.cw / 2 + 0.6 : -s.cw / 2;
                        Add(new Piece { id = cx.id, kind = "deco", sub = "tactile", col = Col.Tactile, poly = Rect(s.a, s.u, f0, f1, l0, l1), rule = ramp });
                    }
                }
                // lane mouths: the footway continues across at kerb height; the lane rises to meet it
                foreach (var s in Streets.Where(s => !s.shared))
                    foreach (int side in new[] { 1, -1 })
                        foreach (var bl in Blocks(s, side).Where(b => b.arm.s.shared))
                        {
                            string mid = $"{bl.arm.s.src.id}:M{(side > 0 ? "L" : "R")}@{s.src.id}";
                            if (!RaisedMouths.Any(m => m.lane == bl.arm.s && m.n == bl.n)) RaisedMouths.Add((bl.arm.s, bl.n, s, mid));
                            var c = s.At(s.T(bl.n.p)) + s.u.Left * side * (s.cw / 2 + s.sw / 2);
                            crossings.Add(new RoadGraph.Crossing { id = mid, segment = bl.arm.s.src.id, x = c.x, z = c.z, kind = "raised lane mouth (continuous footway)", lengthM = (float)(2 * bl.arm.half), tactile = false });
                        }
                Graph.crossings = crossings.OrderBy(c => c.id, StringComparer.Ordinal).ToArray();

                // junction boxes and fillets
                foreach (var nd in Nodes.Where(n => n.kind == "junction" && n.hx > 0 && n.hz > 0))
                    Add(new Piece { id = nd.id, kind = "junction", sub = "box", col = nd.arms.All(a => a.s.shared) ? Col.Shared : Col.Asphalt,
                                    poly = new List<V2> { nd.p + new V2(-nd.hx, -nd.hz), nd.p + new V2(nd.hx, -nd.hz), nd.p + new V2(nd.hx, nd.hz), nd.p + new V2(-nd.hx, nd.hz) }, rule = Rule.Const(P.Offset) });
                foreach (var c in Corners)
                {
                    var cc = c.K + c.u1 * c.rk + c.u2 * c.rk;
                    if (c.rk > 0)
                    {
                        var arc = Arc(cc, c.u1, c.u2, c.rk);
                        for (int i = 0; i + 1 < arc.Count; i++)
                            Add(new Piece { id = c.n.id, kind = "junction", sub = "fillet", col = Col.Asphalt, poly = new List<V2> { c.K, arc[i], arc[i + 1] }, rule = Rule.Const(P.Offset) });
                    }
                    // corner footway: the corner square (both kerbed) or the start of the kerbed footway (lane mouth)
                    if (c.s1 > 0 || c.s2 > 0) CornerFootway(c, cc);
                }

                // carriageways, footways and kerbs per street
                foreach (var s in Streets)
                {
                    var nodes = NodesOn(s);
                    double tBridge = BridgeX0(s) - s.a.x;
                    for (int k = 0; k + 1 < nodes.Count; k++)
                    {
                        var n0 = nodes[k]; var n1 = nodes[k + 1];
                        double t0 = s.T(n0.p) + Trim(n0, s), t1 = s.T(n1.p) - Trim(n1, s);
                        if (n0.kind == "bridge-head") continue;   // the deck (below)
                        t1 = Math.Min(t1, tBridge);
                        if (t1 - t0 < 1e-3) continue;
                        string segId = SegId(s, k);
                        var col = s.shared ? (s.src.pedestrianPriority ? Col.Bazaar : Col.Shared) : Col.Asphalt;
                        double inner = s.cw / 2 - s.shoulder;
                        var rr = s.shared ? LaneRule(s) : Rule.Const(P.Offset);
                        Add(new Piece { id = segId, kind = "road", sub = s.shared ? "shared" : "carriageway", col = col, poly = Rect(s.a, s.u, t0, t1, -inner, inner), rule = rr });
                        if (s.shoulder > 1e-6)
                            foreach (int sd in new[] { 1, -1 })
                                Add(new Piece { id = segId, kind = "road", sub = "shoulder", col = s.shared ? col : Col.Shoulder, poly = Rect(s.a, s.u, t0, t1, sd > 0 ? inner : -s.cw / 2, sd > 0 ? s.cw / 2 : -inner), rule = rr });
                        if (s.shared)
                            foreach (var m in RaisedMouths.Where(m => m.lane == s && (m.n == n0 || m.n == n1)))
                            {
                                double sg = m.n == n0 ? 1 : -1, tk = m.n == n0 ? t0 : t1;
                                double up = tk + sg * P.CrossoverLen, endt = tk + sg * (m.bar.sw + P.RampLen);
                                foreach (int sd in new[] { 1, -1 })
                                {
                                    var lat = s.u.Left * (sd * s.w / 2);
                                    V2 A(double t) => s.At(t) + lat;
                                    // returned kerbs beside the crossover (the footway is higher), facing into the lane
                                    double lo = Math.Min(tk, up), hi = Math.Max(tk, up), lo2 = Math.Min(up, endt), hi2 = Math.Max(up, endt);
                                    var (ra, rb) = sd > 0 ? (A(lo), A(hi)) : (A(hi), A(lo));
                                    AddWall(new Wall { id = m.id, kind = "pavement", sub = "kerb", col = Col.Kerb, a = ra, b = rb, bottom = rr, top = FootwayRule });
                                    // the raised section's sides, into the ground, facing out of the lane
                                    var (ea, eb) = sd > 0 ? (A(hi2), A(lo2)) : (A(lo2), A(hi2));
                                    AddWall(new Wall { id = m.id, kind = "pavement", sub = "edge", col = col, a = ea, b = eb, bottom = Rule.Const(-0.3), top = rr });
                                }
                            }
                        Markings(s, segId, t0, t1, n0, n1);
                    }
                    if (s.shared) continue;
                    foreach (int side in new[] { 1, -1 })
                    {
                        var rule = FootwayRule;
                        var ramps = KerbRamps.Values.SelectMany(v => v).Where(r => r.s == s && r.side == side).OrderBy(r => r.f0).ToList();
                        var nrm = s.u.Left * side; double ek = s.a.Dot(nrm) + s.cw / 2;
                        var rampRule = new Rule { c = P.Offset, axis = nrm, t = new[] { ek, ek + P.RampLen }, v = new[] { 0.0, P.KerbH } };
                        double l0 = side > 0 ? s.cw / 2 : -s.cw / 2 - s.sw, l1 = side > 0 ? s.cw / 2 + s.sw : -s.cw / 2;
                        double r0 = side > 0 ? s.cw / 2 : -s.cw / 2 - P.RampLen, r1 = side > 0 ? s.cw / 2 + P.RampLen : -s.cw / 2;
                        var blocks = Blocks(s, side).OrderBy(b => b.t0).ToList();
                        double cur = 0; double end = Math.Min(s.len, tBridge);
                        foreach (var bl in blocks.Concat(new[] { (t0: end, t1: end, n: (Node)null, arm: (Arm)null, walk0: end, walk1: end) }))
                        {
                            double a = Math.Max(cur, 0), b = Math.Min(bl.t0, end);
                            if (b - a > 1e-3)
                            {
                                string fid = $"{s.src.id}:F{(side > 0 ? "L" : "R")}@{(int)Math.Round(a)}";
                                var parts = new List<List<V2>> { Rect(s.a, s.u, a, b, l0, l1) };
                                var mine = ramps.Where(r => r.f1 > a + 1e-6 && r.f0 < b - 1e-6).ToList();
                                foreach (var r in mine)
                                {
                                    var rp = Rect(s.a, s.u, r.f0, r.f1, r0, r1);
                                    parts = parts.SelectMany(q => Intersects(q, rp) ? Subtract(q, rp) : new List<List<V2>> { q }).ToList();
                                    var cid = KerbRamps.First(kv => kv.Value.Contains(r)).Key;
                                    Add(new Piece { id = cid, kind = "pavement", sub = "ramp", col = Col.Footway, poly = rp, rule = rampRule });
                                    // returned kerbs at the ramp's two sides (the footway beside it is higher), facing into the ramp
                                    V2 Kp(double t, double l) => s.At(t) + s.u.Left * (side * l);
                                    var (sa, sb) = side > 0 ? (Kp(r.f0, s.cw / 2), Kp(r.f0, s.cw / 2 + P.RampLen)) : (Kp(r.f0, s.cw / 2 + P.RampLen), Kp(r.f0, s.cw / 2));
                                    AddWall(new Wall { id = cid, kind = "pavement", sub = "kerb", col = Col.Kerb, a = sa, b = sb, bottom = rampRule, top = rule });
                                    var (ta2, tb2) = side > 0 ? (Kp(r.f1, s.cw / 2 + P.RampLen), Kp(r.f1, s.cw / 2)) : (Kp(r.f1, s.cw / 2), Kp(r.f1, s.cw / 2 + P.RampLen));
                                    AddWall(new Wall { id = cid, kind = "pavement", sub = "kerb", col = Col.Kerb, a = ta2, b = tb2, bottom = rampRule, top = rule });
                                }
                                foreach (var q in parts) Add(new Piece { id = fid, kind = "pavement", sub = "footway", col = Col.Footway, poly = q, rule = rule });
                                // kerb faces, facing the road, broken at the ramps
                                double cur2 = a;
                                foreach (var (ka0, kb0) in mine.Select(r => (r.f0, r.f1)).Concat(new[] { (b, b) }))
                                {
                                    double qa = cur2, qb = Math.Min(ka0, b);
                                    if (qb - qa > 1e-3)
                                    {
                                        var ka = s.At(qa) + s.u.Left * side * (s.cw / 2); var kb = s.At(qb) + s.u.Left * side * (s.cw / 2);
                                        var (wa, wb) = side > 0 ? (ka, kb) : (kb, ka);
                                        AddWall(new Wall { id = fid, kind = "pavement", sub = "kerb", col = Col.Kerb, a = wa, b = wb, bottom = Rule.Const(P.Offset - 0.05), top = rule });
                                    }
                                    cur2 = Math.Max(cur2, kb0);
                                }
                                // the back edge (property side), down into the ground, so the raised footway never shows a gap
                                var oa = s.At(a) + s.u.Left * side * (s.cw / 2 + s.sw); var ob = s.At(b) + s.u.Left * side * (s.cw / 2 + s.sw);
                                var (ea, eb) = side > 0 ? (ob, oa) : (oa, ob);
                                AddWall(new Wall { id = fid, kind = "pavement", sub = "edge", col = Col.Footway, a = ea, b = eb, bottom = Rule.Const(-0.3), top = rule });
                            }
                            cur = Math.Max(cur, bl.t1);
                        }
                    }
                }
                if (Bridge.HasValue) DeckPieces();
                GaliPieces();
                PavingEdges();
            }

            /// <summary>Where raised paving (the 1:12 run-out behind a footway) meets bare ground or a plot, a face down into the
            /// ground closes the step (visual detail, like the footway's back edge).</summary>
            void PavingEdges(IEnumerable<Piece> only = null)
            {
                ResetIndex();
                var subs = new HashSet<string> { "gali", "passage", "chowk", "plaza", "promenade" };
                var add = new List<Wall>();
                foreach (var pc in (only ?? Pieces).Where(p => p.kind == "pavement" && subs.Contains(p.sub) && p.rule.t.Length > 0).ToList())
                {
                    bool ccw = Area(pc.poly) > 0;
                    for (int i = 0; i < pc.poly.Count; i++)
                    {
                        var a = pc.poly[i]; var b = pc.poly[(i + 1) % pc.poly.Count]; var e = b - a; if (e.Len < 1e-3) continue;
                        var outward = (ccw ? new V2(e.z, -e.x) : new V2(-e.z, e.x)).Unit;
                        double raised = Math.Max(pc.rule.Eval(a), pc.rule.Eval(b)) - P.Offset;
                        if (raised < 0.005) continue;
                        bool open = false;
                        foreach (var f in new[] { 0.1, 0.5, 0.9 })
                        {
                            // bare ground or plot outside, or a lower surface (the end of a run-out): a riser closes it
                            var q = a + e * f + outward * 0.005; var qi = a + e * f - outward * 0.005;
                            double own = Height(pc.rule, qi), outH = double.NaN;
                            foreach (var o in PiecesNear(q)) if (o != pc && o.kind != "deco" && o.sub != "soffit" && Inside(o.poly, q)) { double h = Height(o.rule, q); if (double.IsNaN(outH) || h > outH) outH = h; }
                            if (double.IsNaN(outH) || own - outH > 0.005) { open = true; break; }
                        }
                        if (!open) continue;
                        var (wa, wb) = ccw ? (a, b) : (b, a);
                        add.Add(new Wall { id = pc.id, kind = "pavement", sub = "edge", col = pc.col, a = wa, b = wb, bottom = Rule.Const(-0.3), top = pc.rule });
                    }
                }
                foreach (var w in add) AddWall(w);
            }

            double Trim(Node n, Street s)
            {
                if (n.kind != "junction") return 0;
                return s.axisX ? n.hx : n.hz;
            }

            public string SegId(Street s, int k) => $"{s.src.id}:S{k + 1:00}";

            static List<V2> Arc(V2 c, V2 u1, V2 u2, double r, int n = 8)
            {
                // from the tangent point on arm 2's kerb (c - u1 r) to the one on arm 1's (c - u2 r), round the corner
                var pts = new List<V2>();
                for (int i = 0; i <= n; i++)
                {
                    double a = Math.PI / 2 * i / n;
                    pts.Add(c - u1 * (r * Math.Cos(a)) - u2 * (r * Math.Sin(a)));
                }
                return pts;
            }

            void CornerFootway(Corner c, V2 cc)
            {
                // in corner coordinates (s along u1 from K, r along u2): land = [0, S] x [0, s1] U [0, s2] x [0, R]
                double rk = c.rk, S = Math.Max(c.s2, rk), R = Math.Max(c.s1, rk);
                var rule = FootwayRule;
                string id = $"{c.n.id}:C{Quadrant(c)}";
                void Q(double a0, double a1, double b0, double b1)
                {
                    if (a1 - a0 < 1e-4 || b1 - b0 < 1e-4) return;
                    Add(new Piece { id = id, kind = "pavement", sub = "corner", col = Col.Footway, rule = rule,
                                    poly = new List<V2> { c.K + c.u1 * a0 + c.u2 * b0, c.K + c.u1 * a1 + c.u2 * b0, c.K + c.u1 * a1 + c.u2 * b1, c.K + c.u1 * a0 + c.u2 * b1 } });
                }
                if (rk <= 0) { Q(0, S, 0, c.s1); Q(0, c.s2, c.s1, R); return; }
                Q(rk, S, 0, c.s1);          // beyond the fillet along arm 1
                Q(0, rk, rk, R);            // beyond the fillet along arm 2
                Q(rk, c.s2, c.s1, R);       // the rest of the corner square (if any)
                var arc = Arc(cc, c.u1, c.u2, rk);
                for (int i = 0; i + 1 < arc.Count; i++) Add(new Piece { id = id, kind = "pavement", sub = "corner", col = Col.Footway, poly = new List<V2> { cc, arc[i], arc[i + 1] }, rule = rule });
                // the curved kerb face (facing the junction)
                for (int i = 0; i + 1 < arc.Count; i++) AddWall(new Wall { id = id, kind = "pavement", sub = "kerb", col = Col.Kerb, a = arc[i], b = arc[i + 1], bottom = Rule.Const(P.Offset - 0.05), top = rule });
                // the straight kerb faces between the arc and the footways (facing each carriageway)
                if (S > rk + 1e-6) AddWall(new Wall { id = id, kind = "pavement", sub = "kerb", col = Col.Kerb, a = c.K + c.u1 * rk, b = c.K + c.u1 * S, bottom = Rule.Const(P.Offset - 0.05), top = rule });
                if (R > rk + 1e-6) AddWall(new Wall { id = id, kind = "pavement", sub = "kerb", col = Col.Kerb, a = c.K + c.u2 * R, b = c.K + c.u2 * rk, bottom = Rule.Const(P.Offset - 0.05), top = rule });
            }

            static int Side(Street s, V2 dir) => s.u.Left.Dot(dir) > 0 ? 1 : -1;
            static string Quadrant(Corner c) => $"{(c.u1.x + c.u2.x > 0 ? "E" : "W")}{(c.u1.z + c.u2.z > 0 ? "N" : "S")}";

            void Markings(Street s, string segId, double t0, double t1, Node n0, Node n1)
            {
                if (s.shared || (s.access & RoadGraph.Access.Car) == 0) return;
                // dashed centre line (3 m dash, 3 m gap, 0.12 m), dashed lane lines on the arterial, stop lines at junctions
                void Dashes(double l, double w)
                {
                    for (double t = Math.Ceiling(t0 / 6) * 6; t + 3 <= t1; t += 6)
                        Add(new Piece { id = segId, kind = "deco", sub = "line", col = Col.Mark, poly = Rect(s.a, s.u, t, t + 3, l - w / 2, l + w / 2), rule = Rule.Const(P.Offset + P.MarkLift) });
                }
                Dashes(0, 0.12);
                if (s.lanesPerDir > 1) { Dashes(s.laneW, 0.1); Dashes(-s.laneW, 0.1); }
                int own = P.DrivingSide == "left" ? 1 : -1;
                if (n1.kind == "junction") Add(new Piece { id = segId, kind = "deco", sub = "stop", col = Col.Mark, poly = Rect(s.a, s.u, t1 - 0.6, t1 - 0.3, own > 0 ? 0.1 : -s.cw / 2 + s.shoulder, own > 0 ? s.cw / 2 - s.shoulder : -0.1), rule = Rule.Const(P.Offset + P.MarkLift) });
                if (n0.kind == "junction") Add(new Piece { id = segId, kind = "deco", sub = "stop", col = Col.Mark, poly = Rect(s.a, s.u, t0 + 0.3, t0 + 0.6, own > 0 ? -s.cw / 2 + s.shoulder : 0.1, own > 0 ? -0.1 : s.cw / 2 - s.shoulder), rule = Rule.Const(P.Offset + P.MarkLift) });
            }

            void DeckPieces()
            {
                var br = Bridge.Value; var s = Streets.First(x => x.axisX && Math.Abs(x.a.z - br.z) < 1.5);
                double t0 = br.x0 - s.a.x, t1 = br.x1 - s.a.x, inner = s.cw / 2 - s.shoulder;
                // where the river starts under the deck (either edge of the deck): the abutment ends there
                double tw = t1;
                for (double t = t0; t <= t1; t += 0.5)
                {
                    var c0 = s.At(t);
                    if (!double.IsNaN(T.WaterLevelAt(c0.x, c0.z - s.w / 2, 0)) || !double.IsNaN(T.WaterLevelAt(c0.x, c0.z + s.w / 2, 0))) { tw = t; break; }
                }
                AbutmentEndX = s.At(tw).x;
                string id = $"{D.trunk.First(t => t.bridges != null && t.bridges.Length > 0).id}:DECK";
                var deck = br.deck;
                Rule Up(double h) => new Rule { drape = false, c = deck.c + h, axis = deck.axis, t = deck.t, v = deck.v, cross = deck.cross };
                Add(new Piece { id = id, kind = "bridge", sub = "deck", col = Col.Deck, poly = Rect(s.a, s.u, t0, t1, -inner, inner), rule = deck });
                foreach (int sd in new[] { 1, -1 })
                {
                    Add(new Piece { id = id, kind = "bridge", sub = "shoulder", col = Col.Shoulder, poly = Rect(s.a, s.u, t0, t1, sd > 0 ? inner : -s.cw / 2, sd > 0 ? s.cw / 2 : -inner), rule = deck });
                    double l0 = sd > 0 ? s.cw / 2 : -s.cw / 2 - s.sw, l1 = sd > 0 ? s.cw / 2 + s.sw : -s.cw / 2;
                    Add(new Piece { id = id, kind = "bridge", sub = "footway", col = Col.Footway, poly = Rect(s.a, s.u, t0, t1, sd > 0 ? l0 : l0 + P.ParapetW, sd > 0 ? l1 - P.ParapetW : l1), rule = Up(P.KerbH) });
                    var ka = s.At(t0) + s.u.Left * sd * (s.cw / 2); var kb = s.At(t1) + s.u.Left * sd * (s.cw / 2);
                    AddWall(new Wall { id = id, kind = "bridge", sub = "kerb", col = Col.Kerb, a = sd > 0 ? ka : kb, b = sd > 0 ? kb : ka, bottom = Up(-0.05), top = Up(P.KerbH) });
                    // parapet: inner face, top, outer face; the deck side below it down to the soffit
                    double pin = sd * (s.cw / 2 + s.sw - P.ParapetW), pout = sd * (s.cw / 2 + s.sw);
                    var ia = s.At(t0) + s.u.Left * pin; var ib = s.At(t1) + s.u.Left * pin; var oa = s.At(t0) + s.u.Left * pout; var ob = s.At(t1) + s.u.Left * pout;
                    AddWall(new Wall { id = id, kind = "bridge", sub = "parapet", col = Col.Parapet, a = sd > 0 ? ia : ib, b = sd > 0 ? ib : ia, bottom = Up(P.KerbH), top = Up(P.KerbH + P.ParapetH) });
                    Add(new Piece { id = id, kind = "bridge", sub = "parapet", col = Col.Parapet, poly = Rect(s.a, s.u, t0, t1, Math.Min(pin, pout), Math.Max(pin, pout)), rule = Up(P.KerbH + P.ParapetH) });
                    // the parapet's end at the abutment, facing the approach
                    AddWall(new Wall { id = id, kind = "bridge", sub = "parapet", col = Col.Parapet, a = s.At(t0) + s.u.Left * Math.Max(pin, pout), b = s.At(t0) + s.u.Left * Math.Min(pin, pout), bottom = Up(P.KerbH), top = Up(P.KerbH + P.ParapetH) });
                    // over land the deck sits on its abutment fill: the side walls go 0.5 m into the ground
                    var oc = s.At(tw) + s.u.Left * pout;
                    if (tw > t0) AddWall(new Wall { id = id, kind = "bridge", sub = "abutment", col = Col.Concrete, a = sd > 0 ? oc : oa, b = sd > 0 ? oa : oc, bottom = Rule.Const(-0.5), top = Up(P.KerbH + P.ParapetH) });
                    if (t1 > tw) AddWall(new Wall { id = id, kind = "bridge", sub = "side", col = Col.Concrete, a = sd > 0 ? ob : oc, b = sd > 0 ? oc : ob, bottom = Up(-P.DeckDepth), top = Up(P.KerbH + P.ParapetH) });
                }
                // the abutment's face where the water starts, then the soffit and piers in the water, about every 36 m
                if (tw > t0 && tw < t1)
                {
                    var fa = s.At(tw) + s.u.Left * (-s.w / 2); var fb = s.At(tw) + s.u.Left * (s.w / 2);
                    AddWall(new Wall { id = id, kind = "bridge", sub = "abutment", col = Col.Concrete, a = fa, b = fb, bottom = Rule.Const(-0.5), top = Up(-P.DeckDepth) });
                }
                if (t1 > tw) Add(new Piece { id = id, kind = "bridge", sub = "soffit", col = Col.Concrete, poly = Rect(s.a, s.u, tw, t1, -s.w / 2, s.w / 2), rule = Up(-P.DeckDepth) });
                int k = 0;
                for (double t = tw + 30; t < t1 - 4; t += 36)
                {
                    var c = s.At(t); double gnd = T.HeightAt(c.x, c.z), dk = Up(-P.DeckDepth).Eval(c);
                    if (dk - gnd < 3) continue;
                    var pr = Rect(s.a, s.u, t - 0.8, t + 0.8, -s.cw / 2, s.cw / 2);
                    string pid = $"{id}:P{++k}";
                    for (int i = 0; i < 4; i++)
                        AddWall(new Wall { id = pid, kind = "bridge", sub = "pier", col = Col.Concrete, a = pr[i], b = pr[(i + 1) % 4], bottom = Rule.Const(gnd - 2).WithAbs(), top = Up(-P.DeckDepth) });
                }
            }

            void GaliPieces()
            {
                // kerbed footways' outer edges: paving that meets one is raised to the footway over a 1:12 ramp (step-free)
                var bands = new List<(List<V2> band, V2 n, double edge)>();   // n points away from the street
                foreach (var s in Streets.Where(s => !s.shared))
                    foreach (int side in new[] { 1, -1 })
                    {
                        var n = s.u.Left * side; double e = (s.a.Dot(n)) + s.cw / 2 + s.sw;
                        double bandEnd = BridgeX0(s) < double.MaxValue && !double.IsNaN(AbutmentEndX) ? Math.Min(s.len, AbutmentEndX - s.a.x) : s.len;   // past the abutment the footway is up on the deck
                        bands.Add((Rect(s.a, s.u, 0, bandEnd, side > 0 ? s.cw / 2 + s.sw : -s.cw / 2 - s.sw - P.RampLen, side > 0 ? s.cw / 2 + s.sw + P.RampLen : -s.cw / 2 - s.sw), n, e));
                    }
                var streetPolys = Streets.Select(s => Rect(s.a, s.u, 0, s.len, -s.w / 2, s.w / 2)).ToList();
                Rule Ramp(V2 n, double e) => new Rule { c = P.Offset, axis = n, t = new[] { e, e + P.RampLen }, v = new[] { P.KerbH, 0.0 } };
                // disjoint ramp zones: where two bands overlap (outside a corner) each point takes the nearer footway's ramp
                var zones = new List<(List<V2> poly, Rule rule)>();
                var overlaps = new List<(int i, int j, List<V2> o)>();
                for (int i = 0; i < bands.Count; i++)
                    for (int j = i + 1; j < bands.Count; j++)
                        if (Intersects(bands[i].band, bands[j].band)) overlaps.Add((i, j, ClipConvex(bands[i].band, bands[j].band)));
                for (int i = 0; i < bands.Count; i++)
                {
                    var parts0 = new List<List<V2>> { bands[i].band };
                    foreach (var o in overlaps.Where(o => o.i == i || o.j == i))
                        parts0 = parts0.SelectMany(p => Intersects(p, o.o) ? Subtract(p, o.o) : new List<List<V2>> { p }).ToList();
                    foreach (var p in parts0) zones.Add((p, Ramp(bands[i].n, bands[i].edge)));
                }
                foreach (var (i, j, o) in overlaps)
                {
                    var bi = bands[i]; var bj = bands[j]; var dn = bi.n - bj.n;
                    var hi = ClipHalf(o, dn, bi.edge - bj.edge, true); var hj = ClipHalf(o, dn, bi.edge - bj.edge, false);
                    if (hi.Count >= 3) zones.Add((hi, Ramp(bi.n, bi.edge)));
                    if (hj.Count >= 3) zones.Add((hj, Ramp(bj.n, bj.edge)));
                }
                var laid = new List<List<V2>>();
                void Paving(string id, string sub, Color32 col, List<V2> poly)
                {
                    var parts = new List<List<V2>> { poly };
                    // never twice over the same ground: streets, then everything already paved, are cut out
                    foreach (var sp in streetPolys.Concat(laid).Concat(Plots.Where(q => q.id + ":ACCESS" != id).Select(q => q.poly)))
                        parts = parts.SelectMany(p => Intersects(p, sp) ? Subtract(p, sp) : new List<List<V2>> { p }).ToList();
                    laid.Add(poly);
                    foreach (var p in parts)
                    {
                        foreach (var z in zones)
                        {
                            if (!Intersects(p, z.poly)) continue;
                            var inside = ClipConvex(p, z.poly);
                            if (inside.Count >= 3) Add(new Piece { id = id, kind = "pavement", sub = sub, col = col, poly = inside, rule = z.rule });
                        }
                        var rest = new List<List<V2>> { p };
                        foreach (var (band, n, e) in bands) rest = rest.SelectMany(q => Intersects(q, band) ? Subtract(q, band) : new List<List<V2>> { q }).ToList();
                        foreach (var q in rest) Add(new Piece { id = id, kind = "pavement", sub = sub, col = col, poly = q, rule = Rule.Const(P.Offset) });
                    }
                }
                foreach (var os in D.openSpaces.Where(o => o.key == "os.vav-chowk")) Paving(os.id, "plaza", Col.Plaza, Pts(os.poly));
                foreach (var ch in D.chowks) Paving(ch.id, "chowk", Col.Chowk, Disc(new V2(ch.x, ch.z), ch.r, 12));
                foreach (var ac in D.access ?? Array.Empty<Ac>())
                    for (int k = 0; k + 3 < ac.rects.Length; k += 4)
                        Paving(ac.slot + ":ACCESS", "passage", Col.Gali, new List<V2> { new V2(ac.rects[k], ac.rects[k + 1]), new V2(ac.rects[k + 2], ac.rects[k + 1]), new V2(ac.rects[k + 2], ac.rects[k + 3]), new V2(ac.rects[k], ac.rects[k + 3]) });
                void PavePath(string id, string sub, List<V2> raw0, double width)
                {
                    var g = (key: id, kind: sub, width: width);
                    // Mitred joints: consecutive segments share one mitre line, computed once, so no segment overlaps the next.
                    // (Overlapping rectangles and joint discs, cut out of each other, left 866 slivers under 5 mm that float32
                    // vertices and PhysX cooking cannot hold: rays fell through them, G3A-21a.) A sharp or tight joint keeps
                    // flat ends and a disc.
                    var raw = raw0; var pts = raw.Where((p, i) => i == 0 || (p - raw[i - 1]).Len >= 1e-6).ToList();
                    double hw = g.width / 2;
                    var mit = new (V2 r, V2 l)?[pts.Count];
                    for (int k = 1; k + 1 < pts.Count; k++)
                    {
                        V2 a = pts[k] - pts[k - 1], b = pts[k + 1] - pts[k];
                        double cos = Math.Max(-1, Math.Min(1, a.Unit.Dot(b.Unit))), half = Math.Acos(cos) / 2;
                        if (half > Math.PI / 6 || hw * Math.Tan(half) > 0.4 * Math.Min(a.Len, b.Len)) continue;   // sharp or tight
                        var m = (a.Unit.Left + b.Unit.Left).Unit * (hw / Math.Cos(half));
                        mit[k] = (pts[k] - m, pts[k] + m);
                    }
                    for (int i = 0; i + 1 < pts.Count; i++)
                    {
                        var u = (pts[i + 1] - pts[i]).Unit; var v = u.Left;
                        var s = mit[i] ?? (pts[i] - v * hw, pts[i] + v * hw);
                        var e = mit[i + 1] ?? (pts[i + 1] - v * hw, pts[i + 1] + v * hw);
                        Paving(g.key, g.kind == "passage" ? "passage" : "gali", Col.Gali, new List<V2> { s.r, e.r, e.l, s.l });
                        if (i > 0 && mit[i] == null) Paving(g.key, "gali", Col.Gali, Disc(pts[i], hw, 8));
                    }
                }
                _pavePath = PavePath;
                foreach (var g in D.lanes) PavePath(g.key, g.kind == "passage" ? "passage" : "gali", Pts(g.pts), g.width);
                // the ghat promenade: paved from the ghat road's footway to 1 m short of the water, in 16 m strips, skipping
                // the ghats (their own slots) and the bridge's embankment, where the deck leaves no headroom
                var prom = D.openSpaces.FirstOrDefault(o => o.key == "os.promenade");
                if (prom != null)
                {
                    var we = Pts(D.waterEdge);
                    var ghost = T.D.ghats.Select(GB).ToList();
                    double px0 = Pts(prom.poly).Min(p => p.x);
                    for (double z = oz; z < oz + size - 1e-6; z += 4)
                    {
                        double edge = EdgeAt(we, z + 2) - 1;
                        if (edge - px0 < 1) continue;
                        double zc = z + 2;
                        var strip = new List<V2> { new V2(px0, z), new V2(edge, z), new V2(edge, z + 4), new V2(px0, z + 4) };
                        if (Bridge.HasValue && z + 4 > Bridge.Value.z - Bridge.Value.ww / 2 && z < Bridge.Value.z + Bridge.Value.ww / 2)
                        {
                            // under the deck: paved only where the soffit clears 2.4 m
                            double xs = Bridge.Value.x0;
                            for (double x = Bridge.Value.x0; x < edge; x += 1) { var soffit = Bridge.Value.deck.Eval(new V2(x, zc)) - P.DeckDepth; if (soffit - TerrainTri(x, zc) >= P.PedClearance) { xs = x; break; } else xs = edge; }
                            if (xs > px0 + 1e-3) strip = new List<V2> { new V2(px0, z), new V2(Math.Min(edge, Bridge.Value.x0), z), new V2(Math.Min(edge, Bridge.Value.x0), z + 4), new V2(px0, z + 4) };
                            Notes.Add($"promenade z {z:F0}-{z + 4:F0}: under the bridge deck; paved only west of the abutment x {Bridge.Value.x0:F1} (no headroom until x {xs:F1})");
                        }
                        var parts = new List<List<V2>> { strip };
                        foreach (var gb in ghost)
                        {
                            var gpoly = new List<V2> { new V2(gb.x0, gb.z0), new V2(gb.x1, gb.z0), new V2(gb.x1, gb.z1), new V2(gb.x0, gb.z1) };
                            parts = parts.SelectMany(p => Intersects(p, gpoly) ? Subtract(p, gpoly) : new List<List<V2>> { p }).ToList();
                        }
                        foreach (var p in parts) Paving(prom.id, "promenade", Col.Promenade, p);
                    }
                }
            }

            public static double EdgeAt(List<V2> we, double z)
            {
                for (int i = 0; i + 1 < we.Count; i++)
                    if ((we[i].z - z) * (we[i + 1].z - z) <= 0 && Math.Abs(we[i + 1].z - we[i].z) > 1e-9)
                        return we[i].x + (we[i + 1].x - we[i].x) * (z - we[i].z) / (we[i + 1].z - we[i].z);
                return we.OrderBy(p => Math.Abs(p.z - z)).First().x;
            }

            // ================================================================== the vehicle graph

            void MakeVehicleGraph()
            {
                var nodes = new List<RoadGraph.Node>(); var segs = new List<RoadGraph.Segment>(); var lanes = new List<RoadGraph.Lane>();
                foreach (var nd in Nodes.OrderBy(n => n.id, StringComparer.Ordinal))
                    nodes.Add(new RoadGraph.Node { id = nd.id, kind = nd.kind, x = nd.p.x, y = SurfaceAt(nd.p), z = nd.p.z });
                var segOfNode = new Dictionary<string, List<string>>();
                foreach (var s in Streets)
                {
                    var ns = NodesOn(s);
                    for (int k = 0; k + 1 < ns.Count; k++)
                    {
                        var n0 = ns[k]; var n1 = ns[k + 1];
                        bool deck = n0.kind == "bridge-head";
                        string id = deck ? $"{n0.id.Split(':')[1].Split('+')[0]}:DECK" : SegId(s, k);
                        double ta = s.T(n0.p), tb = s.T(n1.p);
                        var pts = new List<double>();
                        for (double t = ta; t <= tb + 1e-6; t = Math.Min(tb, t + 4) + (t >= tb ? 1 : 0)) { var p = s.At(t); pts.Add(p.x); pts.Add(SurfaceAt(p)); pts.Add(p.z); if (t >= tb) break; }
                        var seg = new RoadGraph.Segment
                        {
                            id = id, roadId = deck ? n0.id.Split(':')[1].Split('+')[0] : s.src.id, roadKey = s.src.key, name = s.src.name, cls = s.Cls, speedClass = s.speedClass,
                            fromNode = n0.id, toNode = n1.id, pts = pts.ToArray(), width = (float)s.w, carriageway = (float)s.cw, footway = (float)s.sw, shoulder = (float)s.shoulder,
                            access = s.access, accessClass = s.accessClass, sharedSurface = s.shared, pedestrianPriority = s.src.pedestrianPriority,
                            structure = deck ? "bridge" : "ground",
                        };
                        if (deck) seg.minClearanceM = (float)DeckClearance().min;
                        segs.Add(seg);
                        foreach (var nid in new[] { n0.id, n1.id }) { if (!segOfNode.TryGetValue(nid, out var l)) segOfNode[nid] = l = new List<string>(); l.Add(id); }
                        if ((s.access & (RoadGraph.Access.Car | RoadGraph.Access.Auto | RoadGraph.Access.TwoWheeler)) == 0) continue;
                        double trA = deck ? 0 : Trim(n0, s), trB = Trim(n1, s);
                        foreach (int dir in new[] { 1, -1 })
                            for (int li = 0; li < s.lanesPerDir; li++)
                            {
                                var u = s.u * dir; int sideSign = P.DrivingSide == "left" ? 1 : -1;
                                double off = (s.cw / 2 - s.shoulder - s.laneW * (li + 0.5)) * sideSign;   // to the left of travel when driving on the left
                                var lp = new List<double>();
                                double s0 = dir > 0 ? ta + trA : tb - trB, s1 = dir > 0 ? tb - trB : ta + trA;
                                int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(s1 - s0) / 4));
                                for (int q = 0; q <= steps; q++)
                                {
                                    double t = s0 + (s1 - s0) * q / steps; var p = s.At(t) + u.Left * off;
                                    lp.Add(p.x); lp.Add(SurfaceAt(p)); lp.Add(p.z);
                                }
                                lanes.Add(new RoadGraph.Lane { id = $"{id}:{(dir > 0 ? "F" : "B")}{li}", segment = id, dir = dir, index = li, width = (float)s.laneW, speedKmh = s.speed,
                                                              access = s.access & ~RoadGraph.Access.Pedestrian, fromNode = dir > 0 ? n0.id : n1.id, toNode = dir > 0 ? n1.id : n0.id, pts = lp.ToArray() });
                            }
                    }
                }
                foreach (var n in nodes) n.segments = segOfNode.TryGetValue(n.id, out var l) ? l.OrderBy(x => x, StringComparer.Ordinal).ToArray() : Array.Empty<string>();
                Graph.nodes = nodes.ToArray(); Graph.segments = segs.OrderBy(x => x.id, StringComparer.Ordinal).ToArray(); Graph.lanes = lanes.OrderBy(x => x.id, StringComparer.Ordinal).ToArray();
                Graph.connectors = MakeConnectors(lanes).ToArray();
            }

            public (double min, double over) DeckClearance()
            {
                if (!Bridge.HasValue) return (0, 0);
                var br = Bridge.Value; double min = double.MaxValue, over = double.MaxValue;
                for (double x = br.x0; x <= br.x1; x += 2)
                {
                    var p = new V2(x, br.z); double wl = T.WaterLevelAt(x, br.z, 0);
                    if (double.IsNaN(wl)) continue;
                    double d = br.deck.Eval(p); min = Math.Min(min, d - P.DeckDepth - wl); over = Math.Min(over, d - wl);
                }
                return (min == double.MaxValue ? 0 : min, over == double.MaxValue ? 0 : over);
            }

            /// <summary>The finished surface height at a point on a carriageway, junction or deck (the graph's y).</summary>
            public double SurfaceAt(V2 p)
            {
                if (Bridge.HasValue && p.x >= Bridge.Value.x0 - 1e-6 && Math.Abs(p.z - Bridge.Value.z) <= Bridge.Value.ww / 2) return Bridge.Value.deck.Eval(p);
                return TerrainTri(p.x, p.z) + P.Offset;
            }

            IEnumerable<RoadGraph.Connector> MakeConnectors(List<RoadGraph.Lane> lanes)
            {
                var segStreet = new Dictionary<string, Street>();
                foreach (var s in Streets) { var ns = NodesOn(s); for (int k = 0; k + 1 < ns.Count; k++) segStreet[ns[k].kind == "bridge-head" ? $"{ns[k].id.Split(':')[1].Split('+')[0]}:DECK" : SegId(s, k)] = s; }
                foreach (var nd in Nodes.OrderBy(n => n.id, StringComparer.Ordinal))
                {
                    var ins = lanes.Where(l => l.toNode == nd.id).ToList(); var outs = lanes.Where(l => l.fromNode == nd.id).ToList();
                    foreach (var li in ins)
                        foreach (var lo in outs)
                        {
                            if (li.segment == lo.segment) continue;   // no U-turns in the graph
                            var sIn = segStreet[li.segment]; var sOut = segStreet[lo.segment];
                            var dIn = sIn.u * li.dir; var dOut = sOut.u * lo.dir;
                            double cr = dIn.x * dOut.z - dIn.z * dOut.x, dt = dIn.Dot(dOut);
                            if (dt < -0.5) continue;
                            string turn = Math.Abs(cr) < 0.1 ? "straight" : cr > 0 ? "left" : "right";
                            bool lhs = P.DrivingSide == "left";
                            string tight = lhs ? "left" : "right";
                            int nIn = sIn.lanesPerDir, nOut = sOut.lanesPerDir;
                            if (turn == "straight" && lo.index != Math.Min(li.index, nOut - 1)) continue;
                            if (turn == tight && (li.index != 0 || lo.index != 0)) continue;
                            if (turn != "straight" && turn != tight && (li.index != nIn - 1 || lo.index != nOut - 1)) continue;
                            var acc = li.access & lo.access;
                            if (acc == RoadGraph.Access.None) continue;
                            var con = new RoadGraph.Connector { id = $"{nd.id}|{li.id}>{lo.id}", node = nd.id, fromLane = li.id, toLane = lo.id, turn = turn };
                            RoadGraph.Access permitted = RoadGraph.Access.None;
                            TurnResult refRes = null;
                            foreach (var v in Vehicles)
                            {
                                bool wanted = (v.cls & acc) != 0 || (v.cls == RoadGraph.Access.Car && (acc & RoadGraph.Access.Police) != 0);
                                if (!wanted) continue;
                                var res = Turn(nd, sIn, li, sOut, lo, dIn, dOut, v, turn);
                                res.connector = con.id; Turns.Add(res);
                                if (v.name == "Saloon") refRes = res;
                                if (!res.ok) continue;
                                if (v.name == "Saloon") permitted |= acc & (RoadGraph.Access.Car | RoadGraph.Access.Police);
                                if (v.name == "Minibus") permitted |= acc & (RoadGraph.Access.Transit | RoadGraph.Access.Emergency);
                                if (v.cls == RoadGraph.Access.Auto) permitted |= acc & RoadGraph.Access.Auto;
                                if (v.cls == RoadGraph.Access.TwoWheeler) permitted |= acc & RoadGraph.Access.TwoWheeler;
                            }
                            // emergency vehicles on small-vehicle streets: the auto-sized ambulance assumption is not made;
                            // where the minibus cannot turn, Emergency is not permitted (reported)
                            con.permitted = permitted;
                            var best = refRes ?? Turns.Last();
                            con.radiusM = (float)(best.ok ? best.R : 0); con.encroaches = best.ok && best.encroach;
                            var cp = new List<double>();
                            if (best.ok && best.path != null) foreach (var p in best.path.Where((p, i) => i % 4 == 0)) { cp.Add(p.x); cp.Add(SurfaceAt(p)); cp.Add(p.z); }
                            con.pts = cp.ToArray();
                            yield return con;
                        }
                }
            }

            // ---- swept path: rear-axle centre on lead-in line, circular arc, lead-out line; the body rectangle (with 0.2 m
            // clearance) must stay on the carriageways, junction box and fillets. First the lane-disciplined path; if it
            // does not fit, any lateral position across the carriageways (encroaching on the opposing lanes).
            TurnResult Turn(Node nd, Street sIn, RoadGraph.Lane li, Street sOut, RoadGraph.Lane lo, V2 dIn, V2 dOut, Vehicle v, string turn)
            {
                var res = new TurnResult { vehicle = v.name, node = nd.id, turn = turn };
                int lhs = P.DrivingSide == "left" ? 1 : -1;
                double hIn = sIn.cw / 2, hOut = sOut.cw / 2;
                double ownIn = (sIn.cw / 2 - sIn.shoulder - sIn.laneW * (li.index + 0.5)) * lhs, ownOut = (sOut.cw / 2 - sOut.shoulder - sOut.laneW * (lo.index + 0.5)) * lhs;
                double margin = v.W / 2 + P.Clear;
                bool Try(double oIn, double oOut, double R)
                {
                    var path = Path(nd.p, dIn, dOut, oIn, oOut, R, out var head);
                    if (path == null) return false;
                    for (int i = 0; i < path.Count; i++)
                        if (!BodyFits(nd, path[i], head[i], v)) return false;
                    res.path = path; res.heading = head; return true;
                }
                if (turn == "straight")
                {
                    res.ok = Try(ownIn, ownOut, 0); res.R = 0; res.oIn = ownIn; res.oOut = ownOut;
                    if (!res.ok) { res.ok = Try(0, 0, 0); res.encroach = res.ok; }
                    return res;
                }
                for (double R = v.Rmin; R <= 25; R += 0.25)
                    if (Try(ownIn, ownOut, R)) { res.ok = true; res.R = R; res.oIn = ownIn; res.oOut = ownOut; return res; }
                // encroaching: lateral positions from own side across to the far side, least encroachment first
                var cand = new List<(double cost, double oi, double oo)>();
                for (double oi = -hIn + margin; oi <= hIn - margin + 1e-6; oi += 0.5)
                    for (double oo = -hOut + margin; oo <= hOut - margin + 1e-6; oo += 0.5)
                        cand.Add((Math.Abs(oi - ownIn) + Math.Abs(oo - ownOut), oi, oo));
                foreach (var c in cand.OrderBy(c => c.cost))
                    for (double R = v.Rmin; R <= 16; R += 0.5)
                        if (Try(c.oi, c.oo, R)) { res.ok = true; res.encroach = true; res.R = R; res.oIn = c.oi; res.oOut = c.oo; return res; }
                return res;
            }

            static List<V2> Path(V2 node, V2 dIn, V2 dOut, double oIn, double oOut, double R, out List<double> head)
            {
                head = new List<double>();
                var pts = new List<V2>();
                var lineIn = node + dIn.Left * oIn; var lineOut = node + dOut.Left * oOut;
                const double lead = 10, step = 0.35;
                if (R <= 0)
                {
                    // a straight movement only has to cross the node: 4 m each side (a gate is 8 m from its junction)
                    var a = lineIn - dIn * 4; var b = lineOut + dOut * 4;
                    double L = (b - a).Len; var d = (b - a).Unit;
                    for (double s = 0; s <= L; s += step) { pts.Add(a + d * s); head.Add(Math.Atan2(d.z, d.x)); }
                    return pts;
                }
                // P = intersection of the two lines (perpendicular here)
                double den = dIn.x * dOut.z - dIn.z * dOut.x;
                if (Math.Abs(den) < 1e-9) return null;
                var w = lineOut - lineIn;
                double tA = (w.x * dOut.z - w.z * dOut.x) / den;
                var Pt = lineIn + dIn * tA;
                double phi = Math.Atan2(den, dIn.Dot(dOut));
                double tl = R * Math.Tan(Math.Abs(phi) / 2);
                var T1 = Pt - dIn * tl; var T2 = Pt + dOut * tl;
                var n = phi > 0 ? dIn.Left : dIn.Left * -1;
                var C = T1 + n * R;
                for (double s = -lead; s < 0; s += step) { pts.Add(T1 + dIn * s); head.Add(Math.Atan2(dIn.z, dIn.x)); }
                double a0 = Math.Atan2(T1.z - C.z, T1.x - C.x), sweep = phi;
                int k = Math.Max(4, (int)Math.Ceiling(Math.Abs(phi) * R / step));
                double h0 = Math.Atan2(dIn.z, dIn.x);
                for (int i = 0; i <= k; i++) { double a = a0 + sweep * i / k; pts.Add(C + new V2(Math.Cos(a), Math.Sin(a)) * R); head.Add(h0 + sweep * i / k); }
                for (double s = step; s <= lead; s += step) { pts.Add(T2 + dOut * s); head.Add(Math.Atan2(dOut.z, dOut.x)); }
                return pts;
            }

            bool BodyFits(Node nd, V2 rear, double heading, Vehicle v)
            {
                var f = new V2(Math.Cos(heading), Math.Sin(heading)); var l = f.Left;
                double hw = v.W / 2 + P.Clear;
                for (int i = 0; i <= 4; i++)
                {
                    double a = -v.ro - P.Clear + (v.L + 2 * P.Clear) * i / 4.0;
                    foreach (double q in new[] { -hw, 0, hw })
                        if (!Drivable(nd, rear + f * a + l * q)) return false;
                }
                return true;
            }

            /// <summary>On a carriageway of a street through the node, in its junction box, or on one of its fillets.</summary>
            public bool Drivable(Node nd, V2 p)
            {
                foreach (var s in nd.streets)
                {
                    double t = s.T(p), lat = (p - s.a).Dot(s.u.Left);
                    double tEnd = Math.Min(s.len, BridgeX0(s) - s.a.x < s.len ? s.len : s.len);
                    if (t >= -1e-6 && t <= tEnd + 1e-6 && Math.Abs(lat) <= s.cw / 2 + 1e-6) return true;
                }
                if (nd.hx > 0 && Math.Abs(p.x - nd.p.x) <= nd.hx && Math.Abs(p.z - nd.p.z) <= nd.hz) return true;
                foreach (var c in Corners.Where(c => c.n == nd && c.rk > 0))
                {
                    var q = p - c.K; double a = q.Dot(c.u1), b = q.Dot(c.u2);
                    if (a >= 0 && b >= 0 && a <= c.rk && b <= c.rk && (new V2(a, b) - new V2(c.rk, c.rk)).Len >= c.rk) return true;
                }
                return false;
            }

            // ================================================================== the pedestrian graph

            sealed class WLine { public List<V2> pts; public string kind, refId; public double width; public bool stepFree = true; public SortedSet<double> cuts = new SortedSet<double>(); public double[] cum; }

            public List<(string id, V2 at, string kind)> PedAttach = new List<(string, V2, string)>();
            public Dictionary<string, (double x, double z)> PedPos = new Dictionary<string, (double, double)>();

            void MakePedGraph()
            {
                Islands.Clear(); OpenGround.Clear(); PavedPaths.Clear(); _unreachable.Clear(); _entranceWalks.Clear();
                if (_pedNotesFrom >= 0) Notes.RemoveRange(_pedNotesFrom, Notes.Count - _pedNotesFrom); else _pedNotesFrom = Notes.Count;   // a rebuild replaces its notes
                var lines = new List<WLine>();
                void L(List<V2> pts, string kind, string refId, double w) { if (pts.Count >= 2) lines.Add(new WLine { pts = pts, kind = kind, refId = refId, width = w }); }
                foreach (var s in Streets)
                {
                    double tEnd = Math.Min(s.len, BridgeX0(s) - s.a.x);
                    if (s.shared)
                    {
                        // walking on a shared street: its centreline, ending on a kerbed street's footway line
                        var ns = NodesOn(s); double a = 0, b = s.len;
                        foreach (var nd in ns.Where(n => n.kind == "junction"))
                        {
                            var bar = nd.streets.FirstOrDefault(o => o != s && !o.shared && o.axisX != s.axisX);
                            if (bar == null) continue;
                            double tn = s.T(nd.p), cut = bar.cw / 2 + bar.sw / 2;
                            bool barContinues = nd.arms.Any(x => x.s == s && x.u.Dot(s.u) > 0) && nd.arms.Any(x => x.s == s && x.u.Dot(s.u) < 0);
                            if (Math.Abs(tn) < 1) a = Math.Max(a, cut);
                            else if (Math.Abs(tn - s.len) < 1) b = Math.Min(b, s.len - cut);
                            else if (barContinues)
                            {
                                // a shared street crossing a kerbed one: two walk lines meeting the footways
                                L(new List<V2> { s.At(a), s.At(tn - cut) }, "shared", s.src.id, s.cw); a = tn + cut;
                            }
                        }
                        L(new List<V2> { s.At(a), s.At(b) }, "shared", s.src.id, s.cw);
                        continue;
                    }
                    foreach (int side in new[] { 1, -1 })
                    {
                        double lat = side * (s.cw / 2 + s.sw / 2); double cur = 0;
                        var blocks = Blocks(s, side).OrderBy(b => b.walk0).ToList();
                        foreach (var bl in blocks)
                        {
                            double end = bl.arm.s.shared ? bl.t0 + Math.Max(0, bl.arm.sw) : bl.walk0;
                            if (bl.arm.s.shared) end = s.T(bl.n.p) - bl.arm.half;
                            if (end - cur > 1e-3) L(new List<V2> { s.At(cur) + s.u.Left * lat, s.At(Math.Min(end, tEnd)) + s.u.Left * lat }, "footway", s.src.id, s.sw);
                            cur = bl.arm.s.shared ? s.T(bl.n.p) + bl.arm.half : bl.walk1;
                            if (bl.arm.s.shared)
                            {
                                // the lane mouth: walked across at road level between the two dropped kerbs
                                var m0 = s.At(s.T(bl.n.p) - bl.arm.half) + s.u.Left * lat; var m1 = s.At(s.T(bl.n.p) + bl.arm.half) + s.u.Left * lat;
                                L(new List<V2> { m0, m1 }, "footway", $"{bl.arm.s.src.id}:M{(side > 0 ? "L" : "R")}@{s.src.id}", s.sw);   // continuous across the raised mouth
                            }
                        }
                        if (tEnd - cur > 1e-3) L(new List<V2> { s.At(cur) + s.u.Left * lat, s.At(tEnd) + s.u.Left * lat }, "footway", s.src.id, s.sw);
                        if (tEnd < s.len || (Bridge.HasValue && s.axisX && Math.Abs(s.a.z - Bridge.Value.z) < 1.5))
                            L(new List<V2> { s.At(tEnd) + s.u.Left * lat, new V2(Bridge.Value.x1, s.a.z) + s.u.Left * lat }, "bridge-footway", s.src.id, s.sw - P.ParapetW);
                    }
                    foreach (var cx in Graph.crossings.Where(c => c.segment == s.src.id && !c.kind.StartsWith("lane mouth")))
                    {
                        var c = new V2(cx.x, cx.z); double off = s.cw / 2 + s.sw / 2;
                        L(new List<V2> { c - s.u.Left * off, c + s.u.Left * off }, "crossing", cx.id, 4);
                    }
                }
                foreach (var g in D.lanes) L(Pts(g.pts), g.kind == "passage" ? "passage" : "gali", g.key, g.width);
                foreach (var ac in D.access ?? Array.Empty<Ac>())
                    for (int k = 0; k + 3 < ac.rects.Length; k += 4)
                    {
                        double cx = (ac.rects[k] + ac.rects[k + 2]) / 2, z0 = ac.rects[k + 1], z1 = ac.rects[k + 3], x0 = ac.rects[k], x1 = ac.rects[k + 2];
                        if (x1 - x0 < z1 - z0) L(new List<V2> { new V2(cx, z0), new V2(cx, z1) }, "passage", ac.slot + ":ACCESS", x1 - x0);
                        else L(new List<V2> { new V2(x0, (z0 + z1) / 2), new V2(x1, (z0 + z1) / 2) }, "passage", ac.slot + ":ACCESS", z1 - z0);
                    }
                foreach (var os in D.openSpaces.Where(o => o.key == "os.vav-chowk"))
                {
                    var p = Pts(os.poly); var ring = p.Concat(new[] { p[0] }).ToList();
                    L(ring, "plaza", os.id, 4);
                    var c = new V2(p.Average(q => q.x), p.Average(q => q.z));
                    L(new List<V2> { new V2(p.Min(q => q.x), c.z), new V2(p.Max(q => q.x), c.z) }, "plaza", os.id, 4);
                    L(new List<V2> { new V2(c.x, p.Min(q => q.z)), new V2(c.x, p.Max(q => q.z)) }, "plaza", os.id, 4);
                }
                var prom = D.openSpaces.FirstOrDefault(o => o.key == "os.promenade");
                if (prom != null)
                {
                    double px = Pts(prom.poly).Min(q => q.x) + 3;
                    // the promenade walk is cut by every street it meets (it ends on that street's footway line, and walkers use
                    // the street's crossing); under a deck it would need 2.4 m of headroom
                    var cutsZ = new List<(double z0, double z1, string why)>();
                    foreach (var s in Streets.Where(s => s.axisX && px >= s.a.x - 1e-6 && px <= s.b.x + 1e-6))
                        cutsZ.Add((s.a.z - (s.shared ? s.w / 2 : s.cw / 2 + s.sw / 2), s.a.z + (s.shared ? s.w / 2 : s.cw / 2 + s.sw / 2), $"meets {s.src.name} at grade (zebra and footways)"));
                    if (Bridge.HasValue && px >= Bridge.Value.x0 && (Bridge.Value.deck.Eval(new V2(px, Bridge.Value.z)) - P.DeckDepth - TerrainTri(px, Bridge.Value.z) < P.PedClearance))
                        cutsZ.Add((Bridge.Value.z - Bridge.Value.ww / 2, Bridge.Value.z + Bridge.Value.ww / 2, "cut by the bridge abutment (no headroom)"));
                    double zc0 = oz;
                    foreach (var c in cutsZ.OrderBy(c => c.z0))
                    {
                        if (c.z0 > zc0) L(new List<V2> { new V2(px, zc0), new V2(px, c.z0) }, "promenade", prom.id, 6);
                        zc0 = Math.Max(zc0, c.z1);
                        Notes.Add($"promenade walk x {px:F1}, z {c.z0:F1}..{c.z1:F1}: {c.why}");
                    }
                    if (oz + size > zc0) L(new List<V2> { new V2(px, zc0), new V2(px, oz + size) }, "promenade", prom.id, 6);
                    // the promenade lies beside the ghat road's footway along its whole length: walkers step across anywhere;
                    // the graph joins them every 40 m and at each ghat
                    var gr = Streets.Where(s => !s.axisX && !s.shared && Math.Abs(s.a.x + s.cw / 2 + s.sw - Pts(prom.poly).Min(q => q.x)) < 0.5).FirstOrDefault();
                    if (gr != null)
                    {
                        double fx = gr.a.x + gr.cw / 2 + gr.sw / 2;
                        var zs = new SortedSet<double>();
                        for (double z = oz + 20; z < oz + size; z += 40) zs.Add(z);
                        foreach (var gh in T.D.ghats) { var gb = GB(gh); zs.Add((gb.z0 + gb.z1) / 2); }
                        foreach (var z in zs)
                            if (!cutsZ.Any(c => z > c.z0 - 1 && z < c.z1 + 1)) L(new List<V2> { new V2(fx, z), new V2(px, z) }, "promenade", prom.id, 4);
                    }
                    // ghats: top on the promenade, bottom at the water
                    foreach (var gh in T.D.ghats)
                    {
                        var gb = GB(gh); double zc = (gb.z0 + gb.z1) / 2;
                        L(new List<V2> { new V2(px, zc), new V2(gb.x0 + 0.5, zc), new V2(gb.edge, zc) }, "ghat", gh.id, gb.z1 - gb.z0);
                        PedAttach.Add((gh.id + ":TOP", new V2(gb.x0 + 0.5, zc), "ghat-top"));
                        PedAttach.Add((gh.id + ":WATER", new V2(gb.edge, zc), "ghat-bottom"));
                    }
                }
                foreach (var ch in D.chowks) PedAttach.Add((ch.id, new V2(ch.x, ch.z), "chowk"));
                foreach (var g in D.gates) PedAttach.Add((g.id, new V2(g.x, g.z), "gate"));
                BuildPed(lines);
            }

            void BuildPed(List<WLine> lines)
            {
                foreach (var l in lines) { l.cum = new double[l.pts.Count]; for (int i = 1; i < l.pts.Count; i++) l.cum[i] = l.cum[i - 1] + (l.pts[i] - l.pts[i - 1]).Len; l.cuts.Add(0); l.cuts.Add(l.cum[l.pts.Count - 1]); }
                var extraLinks = new List<(V2 a, V2 b, string kind, string refId, double w)>();
                // nearest point on a line
                (double d, double s, V2 p) Near(WLine l, V2 q)
                {
                    double best = double.MaxValue, bs = 0; V2 bp = default;
                    for (int i = 0; i + 1 < l.pts.Count; i++)
                    {
                        var a = l.pts[i]; var b = l.pts[i + 1]; var ab = b - a; double L2 = ab.Dot(ab);
                        double t = L2 > 0 ? Clamp01((q - a).Dot(ab) / L2) : 0; var p = a + ab * t; double d = (q - p).Len;
                        if (d < best) { best = d; bs = l.cum[i] + Math.Sqrt(L2) * t; bp = p; }
                    }
                    return (best, bs, bp);
                }
                var uf = Enumerable.Range(0, lines.Count).ToArray();
                int Find(int i) { while (uf[i] != i) { uf[i] = uf[uf[i]]; i = uf[i]; } return i; }
                void Union(int a, int b) { uf[Find(a)] = Find(b); }
                var index = new Dictionary<WLine, int>(); for (int i = 0; i < lines.Count; i++) index[lines[i]] = i;
                // 1. intersections between lines
                for (int i = 0; i < lines.Count; i++)
                    for (int j = i + 1; j < lines.Count; j++)
                    {
                        var A = lines[i]; var B = lines[j];
                        if (!BoxOverlap(A.pts, B.pts, 0.1)) continue;
                        for (int a = 0; a + 1 < A.pts.Count; a++)
                            for (int b = 0; b + 1 < B.pts.Count; b++)
                                if (SegX(A.pts[a], A.pts[a + 1], B.pts[b], B.pts[b + 1], out double ta, out double tb))
                                {
                                    A.cuts.Add(A.cum[a] + ta * (A.pts[a + 1] - A.pts[a]).Len);
                                    B.cuts.Add(B.cum[b] + tb * (B.pts[b + 1] - B.pts[b]).Len);
                                    Union(i, j);
                                }
                    }
                // 2. loose ends join every line they touch, and the nearest street-side walk line within reach (a gali or
                // passage meets the street at the back of the footway or a shared street's edge: its half width + 5.5 m; any
                // other end: 2 m)
                bool Paved(WLine o) => o.kind == "gali" || o.kind == "passage";
                foreach (var l in lines)
                    foreach (var e in new[] { l.pts[0], l.pts[l.pts.Count - 1] })
                    {
                        if (OnBoundary(e)) continue;
                        var cands = new List<(WLine o, (double d, double s, V2 p) r)>();
                        foreach (var o in lines) { if (o == l || !BoxOverlap(new List<V2> { e }, o.pts, 8)) continue; cands.Add((o, Near(o, e))); }
                        var touched = new HashSet<WLine>();
                        foreach (var (o, r) in cands)
                        {
                            double tol = Paved(l) || Paved(o) ? Math.Max(l.width, o.width) / 2 + 0.5 : 0.5;
                            if (r.d > tol) continue;
                            touched.Add(o); o.cuts.Add(r.s); Union(index[l], index[o]);
                            if (r.d > 1e-9) extraLinks.Add((e, r.p, l.kind, l.refId, l.width));
                        }
                        double reach = Paved(l) ? l.width / 2 + 5.5 : 2.0;
                        var st = cands.Where(c => !Paved(c.o) && !touched.Contains(c.o) && c.o.refId != l.refId && c.r.d <= reach).OrderBy(c => c.r.d).FirstOrDefault();
                        if (st.o != null) { st.o.cuts.Add(st.r.s); Union(index[l], index[st.o]); if (st.r.d > 1e-9) extraLinks.Add((e, st.r.p, l.kind, l.refId, l.width)); }
                    }
                // 2b. what is still cut off (M4 galis behind a row of plots, reached through a gap by a pol gate) joins the main
                // network across open ground: the shortest walk on a 0.5 m grid of the ground outside every plot and the
                // water, straightened, from any point of it to the main network. These walks are unpaved (open ground between
                // plots, walkable in M4's walk raster); they are counted in the report.
                for (int round = 0; round < 64; round++)
                {
                    var groups = Enumerable.Range(0, lines.Count).GroupBy(Find).ToList();
                    var mainG = groups.OrderByDescending(gq => gq.Count(i => lines[i].kind == "footway")).ThenByDescending(gq => gq.Count()).First();
                    var island = groups.Where(gq => gq.Key != mainG.Key).OrderBy(gq => lines[gq.Min()].refId, StringComparer.Ordinal).FirstOrDefault(gq => !_unreachable.Contains(gq.Min()));
                    if (island == null) break;
                    var walk = OpenGroundWalk(island.Select(i => lines[i]).ToList(), mainG.Select(i => lines[i]).ToList());
                    if (walk == null)
                    {
                        foreach (var i in island) _unreachable.Add(i);
                        var ls = island.Select(i => lines[i]).ToList();
                        bool edge = ls.Any(l => l.pts.Any(q => q.x < ox + 1.5 || q.x > ox + size - 1.5 || q.z < oz + 1.5 || q.z > oz + size - 1.5));
                        var c0 = ls.SelectMany(l => l.pts).OrderBy(q => q.x).ThenBy(q => q.z).First();
                        Islands.Add((string.Join(" ", ls.Select(l => l.refId).Distinct().OrderBy(x => x, StringComparer.Ordinal).Take(6)), ls.Count, edge, c0.x, c0.z));
                        continue;
                    }
                    var (pts, il, isS, ml, ms) = walk.Value;
                    var gate = D.gates.Where(gt => pts.Any(q => (q - new V2(gt.x, gt.z)).Len < 4)).Select(gt => gt.id).FirstOrDefault();
                    // his decision 2026-12-13: an open-ground walk stays an unpaved path, unless it leads straight to a building
                    // entrance (an entrance attaches to it): then it is paved (PaveEntranceWalks) and walked as a passage
                    bool paved = _pavedWalks.Contains(WalkKey(pts));
                    var wl = new WLine { pts = pts, kind = paved ? "passage" : "open-ground", refId = gate ?? il.refId, width = 1.5 };
                    wl.cum = new double[pts.Count]; for (int i = 1; i < pts.Count; i++) wl.cum[i] = wl.cum[i - 1] + (pts[i] - pts[i - 1]).Len;
                    wl.cuts.Add(0); wl.cuts.Add(wl.cum[pts.Count - 1]);
                    il.cuts.Add(isS); ml.cuts.Add(ms);
                    lines.Add(wl); index[wl] = lines.Count - 1;
                    Array.Resize(ref uf, lines.Count); uf[lines.Count - 1] = lines.Count - 1;
                    Union(index[wl], index[il]); Union(index[wl], index[ml]);
                    if (paved) PavedPaths.Add((wl.refId, wl.cum[pts.Count - 1])); else OpenGround.Add((wl.refId, wl.cum[pts.Count - 1]));
                }
                // 3. attachments (entrances, chowks, gates, ghat ends)
                var attach = new List<(string id, V2 at, string kind, V2 on, WLine line)>();
                var ents = Entrances;
                foreach (var (id, at, kind) in PedAttach.Select(a => (a.id, a.at, a.kind)).Concat(ents.Select(e => (e.id, e.at, "entrance"))))
                {
                    if (kind == "entrance" && !(at.x >= ox && at.x <= ox + size && at.z >= oz && at.z <= oz + size)) continue;
                    WLine bestL = null; (double d, double s, V2 p) best = (double.MaxValue, 0, default);
                    foreach (var o in lines) { var r = Near(o, at); if (r.d < best.d) { best = r; bestL = o; } }
                    if (bestL == null || best.d > 30) { attach.Add((id, at, kind, at, null)); continue; }
                    bestL.cuts.Add(best.s);
                    if (kind == "entrance" && bestL.kind == "open-ground" && !_entranceWalks.Contains(bestL)) _entranceWalks.Add(bestL);
                    attach.Add((id, at, kind, best.p, bestL));
                }
                // 4. nodes and links
                var nodeAt = new Dictionary<string, RoadGraph.PedNode>();
                string Key(V2 p) => $"{Math.Round(p.x, 1):F1},{Math.Round(p.z, 1):F1}";
                // points within 6 cm are one node (two lines' copies of one intersection may round apart); the first keeps its id
                var buckets = new Dictionary<(long, long), List<RoadGraph.PedNode>>();
                RoadGraph.PedNode N(V2 p, string kind, string refId = null)
                {
                    long bx = (long)Math.Floor(p.x / 0.1), bz = (long)Math.Floor(p.z / 0.1);
                    RoadGraph.PedNode n = null;
                    for (long i = bx - 1; i <= bx + 1 && n == null; i++)
                        for (long j = bz - 1; j <= bz + 1 && n == null; j++)
                            if (buckets.TryGetValue((i, j), out var l)) n = l.FirstOrDefault(q => Math.Abs(q.x - p.x) <= 0.06 && Math.Abs(q.z - p.z) <= 0.06);
                    if (n != null) { if (refId != null && (n.refId == null || kind != "footway")) { n.kind = kind; n.refId = refId; } return n; }
                    string k = Key(p);
                    if (nodeAt.ContainsKey(k)) k += "~" + nodeAt.Count;
                    n = new RoadGraph.PedNode { id = "PN@" + k, kind = kind, refId = refId, x = p.x, z = p.z, y = PedY(p) };
                    nodeAt[k] = n;
                    if (!buckets.TryGetValue((bx, bz), out var bl)) buckets[(bx, bz)] = bl = new List<RoadGraph.PedNode>();
                    bl.Add(n); return n;
                }
                var links = new List<RoadGraph.PedLink>();
                void Link(List<V2> pts, string kind, string refId, double w, bool stepFree = true)
                {
                    var a = N(pts[0], OnBoundary(pts[0]) ? "external" : kind == "footway" ? "footway" : kind); var b = N(pts[pts.Count - 1], OnBoundary(pts[pts.Count - 1]) ? "external" : kind == "footway" ? "footway" : kind);
                    if (a == b) return;
                    double len = 0, mg = 0;
                    for (int i = 0; i + 1 < pts.Count; i++)
                    {
                        double d = (pts[i + 1] - pts[i]).Len; len += d;
                        int n = Math.Max(1, (int)Math.Ceiling(d / 2));
                        for (int q = 0; q < n; q++)
                        {
                            var p0 = pts[i] + (pts[i + 1] - pts[i]) * (q / (double)n); var p1 = pts[i] + (pts[i + 1] - pts[i]) * ((q + 1) / (double)n);
                            double dd = (p1 - p0).Len; if (dd > 1e-6) mg = Math.Max(mg, Math.Abs(PedY(p1) - PedY(p0)) / dd);
                        }
                    }
                    string id = $"PL@{Key(pts[0])}>{Key(pts[pts.Count - 1])}";
                    links.Add(new RoadGraph.PedLink { id = id, a = a.id, b = b.id, kind = kind, widthM = (float)w, lengthM = (float)len, maxGrade = (float)mg, stepFree = stepFree, refId = refId });
                }
                foreach (var l in lines)
                {
                    var cuts = l.cuts.ToList();
                    for (int i = 0; i + 1 < cuts.Count; i++)
                    {
                        if (cuts[i + 1] - cuts[i] < 0.05) continue;
                        Link(SubLine(l, cuts[i], cuts[i + 1]), l.kind, l.refId, l.width);
                    }
                }
                foreach (var e in extraLinks) Link(new List<V2> { e.a, e.b }, e.kind, e.refId, e.w, e.kind != "open-ground");
                foreach (var at in attach)
                {
                    var n = N(at.at, at.kind, at.id);
                    if (at.line != null && (at.at - at.on).Len > 1e-9) Link(new List<V2> { at.at, at.on }, at.kind == "entrance" ? "entrance" : at.kind.StartsWith("ghat") ? "ghat" : "gali", at.id, 1.2);
                }
                // dedupe ids (two lines can share a piece); keep the first
                Graph.pedLinks = links.GroupBy(x => x.id).Select(g => g.First()).OrderBy(x => x.id, StringComparer.Ordinal).ToArray();
                Graph.pedNodes = nodeAt.Values.OrderBy(x => x.id, StringComparer.Ordinal).ToArray();
            }

            readonly HashSet<int> _unreachable = new HashSet<int>();
            readonly List<WLine> _entranceWalks = new List<WLine>();
            int _pedNotesFrom = -1;
            readonly HashSet<string> _pavedWalks = new HashSet<string>(StringComparer.Ordinal);
            Action<string, string, List<V2>, double> _pavePath;
            static string WalkKey(List<V2> pts) => $"{pts[0].x:F3},{pts[0].z:F3}>{pts[pts.Count - 1].x:F3},{pts[pts.Count - 1].z:F3}";
            /// <summary>Open-ground walks paved because a building entrance opens onto them (ref id, length).</summary>
            public List<(string refId, double lengthM)> PavedPaths = new List<(string, double)>();

            /// <summary>Paves the open-ground walks an entrance attaches to (his decision 2026-12-13), through the same paving
            /// as the galis (streets, paving and plots cut out, ramp zones by footways), with their edge faces. True if any.</summary>
            bool PaveEntranceWalks()
            {
                if (_entranceWalks.Count == 0 || _pavePath == null) return false;
                int before = Pieces.Count;
                foreach (var w in _entranceWalks.OrderBy(w => WalkKey(w.pts), StringComparer.Ordinal))
                {
                    _pavedWalks.Add(WalkKey(w.pts));
                    var p0 = w.pts[0];
                    _pavePath($"{w.refId}:path@{p0.x:F1},{p0.z:F1}", "passage", w.pts, w.width);
                }
                PavingEdges(Pieces.Skip(before).ToList());
                return true;
            }
            sbyte[] _blocked;
            /// <summary>Walk lines left without any open-ground path to the main network inside the tiles (a frozen-layout
            /// finding): their ref ids, and whether they reach the edge of the area (so continue outside the tiles).</summary>
            public List<(string refIds, int lines, bool reachesEdge, double x, double z)> Islands = new List<(string, int, bool, double, double)>();
            /// <summary>Open-ground walks added to join cut-off galis (ref id, length).</summary>
            public List<(string refId, double lengthM)> OpenGround = new List<(string, double)>();

            /// <summary>Shortest walk over open ground (outside plots and water) from an island of walk lines to the main
            /// network: 0.5 m grid, 8-connected, within 80 m of the island; then straightened (no straight leg crosses a plot).</summary>
            (List<V2> pts, WLine il, double isS, WLine ml, double ms)? OpenGroundWalk(List<WLine> island, List<WLine> main)
            {
                const double R = 0.5;
                // the whole area (so an island left over has no open path anywhere inside the tiles); plots rasterised once,
                // water tested when a cell is first reached
                double x0 = ox - 2, z0 = oz - 2, x1 = ox + size + 2, z1 = oz + size + 2;
                int W = (int)Math.Ceiling((x1 - x0) / R) + 1, Hh = (int)Math.Ceiling((z1 - z0) / R) + 1;
                V2 C(int i, int j) => new V2(x0 + i * R, z0 + j * R);
                if (_blocked == null)
                {
                    _blocked = new sbyte[W * Hh];
                    foreach (var pl in Plots)
                    {
                        double px0 = pl.poly.Min(q => q.x), px1 = pl.poly.Max(q => q.x), pz0 = pl.poly.Min(q => q.z), pz1 = pl.poly.Max(q => q.z);
                        if (px1 < x0 || px0 > x1 || pz1 < z0 || pz0 > z1) continue;
                        for (int i = Math.Max(0, (int)Math.Floor((px0 - x0) / R)); i <= Math.Min(W - 1, (int)Math.Ceiling((px1 - x0) / R)); i++)
                            for (int j = Math.Max(0, (int)Math.Floor((pz0 - z0) / R)); j <= Math.Min(Hh - 1, (int)Math.Ceiling((pz1 - z0) / R)); j++)
                                if (Inside(pl.poly, C(i, j))) _blocked[j * W + i] = 2;
                    }
                }
                bool Blocked(int k)
                {
                    if (_blocked[k] == 0) { var c = C(k % W, k / W); _blocked[k] = (sbyte)(double.IsNaN(T.WaterLevelAt(c.x, c.z, 0)) ? 1 : 2); }
                    return _blocked[k] == 2;
                }
                // sources: the island's lines; targets: the main network's lines (sampled every 0.25 m)
                var src = new Dictionary<int, (WLine l, double s)>(); var dst = new Dictionary<int, (WLine l, double s)>();
                void Mark(List<WLine> ls, Dictionary<int, (WLine, double)> into)
                {
                    foreach (var l in ls)
                        for (double q = 0; q <= l.cum[l.pts.Count - 1] + 1e-9; q += 0.25)
                        {
                            var p = At(l, q); int i = (int)Math.Round((p.x - x0) / R), j = (int)Math.Round((p.z - z0) / R);
                            if (i < 0 || j < 0 || i >= W || j >= Hh) continue;
                            int k = j * W + i; if (!into.ContainsKey(k)) into[k] = (l, q);
                        }
                }
                Mark(island, src); Mark(main.Where(l => BoxOverlap(l.pts, new List<V2> { new V2(x0, z0), new V2(x1, z1) }, 0)).ToList(), dst);
                if (src.Count == 0 || dst.Count == 0) return null;
                var dist = new double[W * Hh]; for (int k = 0; k < dist.Length; k++) dist[k] = double.MaxValue;
                var prev = new int[W * Hh]; var pq = new SortedSet<(double, int)>();
                foreach (var k in src.Keys.OrderBy(k => k)) { dist[k] = 0; prev[k] = -1; pq.Add((0, k)); }
                int hit = -1;
                while (pq.Count > 0)
                {
                    var (d, k) = pq.Min; pq.Remove(pq.Min);
                    if (dst.ContainsKey(k)) { hit = k; break; }
                    int ci = k % W, cj = k / W;
                    for (int di = -1; di <= 1; di++)
                        for (int dj = -1; dj <= 1; dj++)
                        {
                            if (di == 0 && dj == 0) continue;
                            int ni = ci + di, nj = cj + dj; if (ni < 0 || nj < 0 || ni >= W || nj >= Hh) continue;
                            int nk = nj * W + ni; if (Blocked(nk) && !dst.ContainsKey(nk)) continue;
                            if (di != 0 && dj != 0 && (Blocked(cj * W + ni) || Blocked(nj * W + ci))) continue;   // no corner cutting
                            double nd = d + R * (di != 0 && dj != 0 ? Math.Sqrt(2) : 1);
                            if (nd < dist[nk] - 1e-9) { if (dist[nk] != double.MaxValue) pq.Remove((dist[nk], nk)); dist[nk] = nd; prev[nk] = k; pq.Add((nd, nk)); }
                        }
                }
                if (hit < 0) return null;
                var path = new List<int>(); for (int k = hit; k >= 0; k = prev[k]) path.Add(k);
                path.Reverse();
                var (il, isS) = src[path[0]]; var (ml, ms) = dst[hit];
                var raw = new List<V2> { At(il, isS) }; raw.AddRange(path.Skip(1).Take(path.Count - 2).Select(k => C(k % W, k / W))); raw.Add(At(ml, ms));
                // straighten: from each kept point, jump to the farthest point reachable without crossing a plot
                var outPts = new List<V2> { raw[0] }; int cur = 0;
                while (cur < raw.Count - 1)
                {
                    int nx = cur + 1;
                    for (int k = raw.Count - 1; k > cur + 1; k--)
                        if (!Plots.Any(pl => SegmentCrosses(raw[cur], raw[k], pl.poly))) { nx = k; break; }
                    outPts.Add(raw[nx]); cur = nx;
                }
                return (outPts, il, isS, ml, ms);
            }

            static List<V2> SubLine(WLine l, double s0, double s1)
            {
                var pts = new List<V2> { At(l, s0) };
                for (int i = 0; i < l.pts.Count; i++) if (l.cum[i] > s0 + 1e-6 && l.cum[i] < s1 - 1e-6) pts.Add(l.pts[i]);
                pts.Add(At(l, s1)); return pts;
            }

            static V2 At(WLine l, double s)
            {
                for (int i = 0; i + 1 < l.pts.Count; i++)
                    if (s <= l.cum[i + 1] + 1e-9) { double d = l.cum[i + 1] - l.cum[i]; return d < 1e-12 ? l.pts[i] : l.pts[i] + (l.pts[i + 1] - l.pts[i]) * ((s - l.cum[i]) / d); }
                return l.pts[l.pts.Count - 1];
            }

            /// <summary>Walking surface height at a point: the highest street surface piece there (kerbs, ramps, deck), else terrain.</summary>
            public double PedY(V2 p)
            {
                double best = double.NaN;
                foreach (var pc in PiecesNear(p))
                    if (pc.kind != "deco" && pc.sub != "soffit" && pc.sub != "parapet" && Inside(pc.poly, p)) { double h = Height(pc.rule, p); if (double.IsNaN(best) || h > best) best = h; }
                return double.IsNaN(best) ? TerrainTri(p.x, p.z) : best;
            }

            Dictionary<long, List<Piece>> _grid;
            public IEnumerable<Piece> PiecesNear(V2 p)
            {
                if (_grid == null)
                {
                    _grid = new Dictionary<long, List<Piece>>();
                    foreach (var pc in Pieces)
                        for (long i = (long)Math.Floor(pc.x0 / 16); i <= (long)Math.Floor(pc.x1 / 16); i++)
                            for (long j = (long)Math.Floor(pc.z0 / 16); j <= (long)Math.Floor(pc.z1 / 16); j++)
                            { long k = i * 1000003 + j; if (!_grid.TryGetValue(k, out var l)) _grid[k] = l = new List<Piece>(); l.Add(pc); }
                }
                long kk = (long)Math.Floor(p.x / 16) * 1000003 + (long)Math.Floor(p.z / 16);
                return _grid.TryGetValue(kk, out var r) ? r : Enumerable.Empty<Piece>();
            }

            public void ResetIndex() { _grid = null; }
        }

        // ================================================================== tessellation (pure)

        /// <summary>A cell's street geometry: absolute world vertices, colours, triangles (front faces correct for Unity),
        /// and one element per (category, owner id) run of triangles.</summary>
        public sealed class Tess
        {
            public List<double> v = new List<double>(); public List<Color32> col = new List<Color32>(); public List<int> tri = new List<int>();
            public List<(string id, string key, string kind, int first, int count)> elems = new List<(string, string, string, int, int)>();
            public int Tris => tri.Count / 3;
        }

        /// <summary>Terrain triangle height inside one cell from its 17 x 17 height samples (the SurfaceStage mesh exactly).</summary>
        public static Func<double, double, double> CellTerrain(float[] hs, double x0, double z0, bool unity = false)
        {
            const int N = 17; const double L = 8;
            return (x, z) =>
            {
                double fi = (x - x0) / L, fj = (z - z0) / L;
                int i = Math.Max(0, Math.Min(N - 2, (int)Math.Floor(fi))), j = Math.Max(0, Math.Min(N - 2, (int)Math.Floor(fj)));
                double tx = fi - i, tz = fj - j;
                if (unity)
                {
                    // option A: Unity Terrain's triangles, diagonal (i, j)-(i+1, j+1)
                    double h00 = hs[j * N + i], h10 = hs[j * N + i + 1], h01 = hs[(j + 1) * N + i], h11 = hs[(j + 1) * N + i + 1];
                    return tx >= tz ? h00 + (h10 - h00) * tx + (h11 - h10) * tz : h00 + (h01 - h00) * tz + (h11 - h01) * tx;
                }
                if (tx + tz <= 1)
                {
                    double a = hs[j * N + i], b = hs[j * N + i + 1], c = hs[(j + 1) * N + i];
                    return a + (b - a) * tx + (c - a) * tz;
                }
                double d = hs[(j + 1) * N + i + 1], cc = hs[(j + 1) * N + i], bb = hs[j * N + i + 1];
                return d + (cc - d) * (1 - tx) + (bb - d) * (1 - tz);
            };
        }

        static IEnumerable<List<V2>> SplitAt(List<V2> poly, V2 axis, IEnumerable<double> ts)
        {
            var cur = new List<List<V2>> { poly };
            foreach (var t in ts)
            {
                var next = new List<List<V2>>();
                foreach (var q in cur)
                {
                    double lo = q.Min(p => p.Dot(axis)), hi = q.Max(p => p.Dot(axis));
                    if (t <= lo + 1e-9 || t >= hi - 1e-9) { next.Add(q); continue; }
                    var a = ClipHalf(q, axis, t, true); var b = ClipHalf(q, axis, t, false);
                    if (a.Count >= 3) next.Add(a); if (b.Count >= 3) next.Add(b);
                }
                cur = next;
            }
            return cur;
        }

        /// <summary>The planar pieces of a polygon inside one cell: each inside one terrain triangle (draped rules) and between
        /// two breakpoints of its profile, so a flat triangle fan reproduces the height rule exactly.</summary>
        public static IEnumerable<List<V2>> Planar(List<V2> poly, Rule r, double x0, double z0, double x1, double z1, bool unity = false)
        {
            var q = ClipRect(poly, x0, z0, x1, z1);
            if (q.Count < 3 || Math.Abs(Area(q)) < 1e-7) yield break;
            var parts = new List<List<V2>>();
            if (r.drape)
            {
                double o = WorldGrid.OriginM, L = WorldGenTerrain.LatticeM;
                long i0 = (long)Math.Floor((q.Min(p => p.x) - o) / L), i1 = (long)Math.Floor((q.Max(p => p.x) - o - 1e-9) / L);
                long j0 = (long)Math.Floor((q.Min(p => p.z) - o) / L), j1 = (long)Math.Floor((q.Max(p => p.z) - o - 1e-9) / L);
                for (long i = i0; i <= i1; i++)
                    for (long j = j0; j <= j1; j++)
                    {
                        double sx = o + i * L, sz = o + j * L;
                        var sq = ClipRect(q, sx, sz, sx + L, sz + L);
                        if (sq.Count < 3) continue;
                        var dn = unity ? new V2(1, -1) : new V2(1, 1); double dc = unity ? sx - sz : sx + sz + L;
                        var lo = ClipHalf(sq, dn, dc, true); var hi = ClipHalf(sq, dn, dc, false);
                        if (lo.Count >= 3) parts.Add(lo); if (hi.Count >= 3) parts.Add(hi);
                    }
            }
            else parts.Add(q);
            foreach (var p in parts)
                foreach (var z in (r.t.Length > 0 ? SplitAt(p, r.axis, r.t) : new[] { p }))
                    if (Math.Abs(Area(z)) > 1e-7) yield return z;
        }

        static void Emit(Tess t, List<(double x, double y, double z)> pts, Color32 c, bool up)
        {
            // drop repeated points, fan from the first; front face chosen by Unity's normal (Cross(b - a, c - a))
            var u = new List<(double x, double y, double z)>();
            foreach (var p in pts) if (u.Count == 0 || Math.Abs(p.x - u[u.Count - 1].x) + Math.Abs(p.z - u[u.Count - 1].z) > 1e-6) u.Add(p);
            if (u.Count > 2 && Math.Abs(u[0].x - u[u.Count - 1].x) + Math.Abs(u[0].z - u[u.Count - 1].z) <= 1e-6) u.RemoveAt(u.Count - 1);
            if (u.Count < 3) return;
            double area2 = 0; for (int i = 0; i < u.Count; i++) { var a = u[i]; var b = u[(i + 1) % u.Count]; area2 += a.x * b.z - b.x * a.z; }
            // Unity's normal y = -(2D area): up-facing needs a clockwise (negative) ring seen from above
            bool reverse = up ? area2 > 0 : area2 < 0;
            if (reverse) u.Reverse();
            int b0 = t.v.Count / 3;
            foreach (var p in u) { t.v.Add(p.x); t.v.Add(p.y); t.v.Add(p.z); t.col.Add(c); }
            for (int i = 1; i + 1 < u.Count; i++) { t.tri.Add(b0); t.tri.Add(b0 + i); t.tri.Add(b0 + i + 1); }
        }

        static void EmitQuad(Tess t, (double x, double y, double z) a0, (double x, double y, double z) b0, (double x, double y, double z) b1, (double x, double y, double z) a1, V2 facing, Color32 c)
        {
            int k = t.v.Count / 3;
            foreach (var p in new[] { a0, b0, b1, a1 }) { t.v.Add(p.x); t.v.Add(p.y); t.v.Add(p.z); t.col.Add(c); }
            // Unity normal of (a0, b0, b1): Cross(b0 - a0, b1 - a0); flip when it faces away from the wanted side
            double ux = b0.x - a0.x, uy = b0.y - a0.y, uz = b0.z - a0.z, vx = b1.x - a0.x, vy = b1.y - a0.y, vz = b1.z - a0.z;
            double nx = uy * vz - uz * vy, nz = ux * vy - uy * vx;
            bool flip = nx * facing.x + nz * facing.z < 0;
            if (!flip) { t.tri.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
            else { t.tri.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); }
        }

        /// <summary>Breakpoints (parameters 0..1) where a segment crosses lattice lines, terrain diagonals or rule breaks.</summary>
        static List<double> WallBreaks(V2 a, V2 b, bool unity, params Rule[] rules)
        {
            var ts = new SortedSet<double> { 0, 1 };
            double o = WorldGrid.OriginM, L = WorldGenTerrain.LatticeM;
            void Family(double fa, double fb, double off)
            {
                if (Math.Abs(fb - fa) < 1e-12) return;
                double lo = Math.Min(fa, fb), hi = Math.Max(fa, fb);
                for (double k = Math.Ceiling((lo - off) / L); off + k * L <= hi; k++) { double t = (off + k * L - fa) / (fb - fa); if (t > 1e-9 && t < 1 - 1e-9) ts.Add(t); }
            }
            Family(a.x, b.x, o); Family(a.z, b.z, o);
            if (unity) Family(a.x - a.z, b.x - b.z, 0); else Family(a.x + a.z, b.x + b.z, 2 * o);
            foreach (var r in rules)
            {
                double fa = a.Dot(r.axis), fb = b.Dot(r.axis);
                if (Math.Abs(fb - fa) < 1e-12) continue;
                foreach (var bp in r.t) { double t = (bp - fa) / (fb - fa); if (t > 1e-9 && t < 1 - 1e-9) ts.Add(t); }
            }
            return ts.ToList();
        }

        /// <summary>Everything of the network inside one cell, split into the solid layer (roads, junctions, pavements,
        /// bridge: collider) and the deco layer (markings, tactile paving: Backdrop, no collider).</summary>
        public static (Tess solid, Tess deco) Tessellate(Network n, double x0, double z0, double x1, double z1, Func<double, double, double> terrain, bool lastI, bool lastJ, bool unity = false)
        {
            var solid = new Tess(); var deco = new Tess();
            double H(Rule r, V2 p) => (r.drape ? terrain(p.x, p.z) : 0) + r.Eval(p);
            var mine = n.Pieces.Select((p, k) => (p, k)).Where(e => e.p.x1 > x0 - 1e-6 && e.p.x0 < x1 + 1e-6 && e.p.z1 > z0 - 1e-6 && e.p.z0 < z1 + 1e-6)
                        .OrderBy(e => e.p.kind == "deco" ? 1 : 0).ThenBy(e => e.p.kind, StringComparer.Ordinal).ThenBy(e => e.p.id, StringComparer.Ordinal).ThenBy(e => e.k).Select(e => e.p).ToList();
            var walls = n.Walls.Select((w, k) => (w, k)).Where(e => e.w.x1 > x0 - 1e-6 && e.w.x0 < x1 + 1e-6 && e.w.z1 > z0 - 1e-6 && e.w.z0 < z1 + 1e-6)
                        .OrderBy(e => e.w.kind, StringComparer.Ordinal).ThenBy(e => e.w.id, StringComparer.Ordinal).ThenBy(e => e.k).Select(e => e.w).ToList();
            void Open(Tess t, string id, string key, string kind)
            {
                var last = t.elems.Count > 0 ? t.elems[t.elems.Count - 1] : default;
                if (t.elems.Count > 0 && last.id == id && last.key == key && last.kind == kind) return;
                Close(t); t.elems.Add((id, key, kind, t.tri.Count, 0));
            }
            void Close(Tess t) { if (t.elems.Count > 0) { var e = t.elems[t.elems.Count - 1]; t.elems[t.elems.Count - 1] = (e.id, e.key, e.kind, e.first, t.tri.Count - e.first); } }
            foreach (var pc in mine)
            {
                var t = pc.kind == "deco" ? deco : solid;
                Open(t, pc.id, pc.sub, pc.kind);
                bool up = pc.sub != "soffit";
                foreach (var part in Planar(pc.poly, pc.rule, x0, z0, x1, z1, unity))
                    Emit(t, part.Select(p => (p.x, H(pc.rule, p), p.z)).ToList(), pc.col, up);
            }
            foreach (var w in walls)
            {
                // clip the segment to the cell; a segment lying on the cell's max edge belongs to the next cell
                double ta = 0, tb = 1; var d = w.b - w.a;
                bool Clip(double p0, double dp, double lo, double hi)
                {
                    if (Math.Abs(dp) < 1e-12) return p0 >= lo - 1e-9 && p0 <= hi + 1e-9;
                    double u0 = (lo - p0) / dp, u1 = (hi - p0) / dp; if (u0 > u1) (u0, u1) = (u1, u0);
                    ta = Math.Max(ta, u0); tb = Math.Min(tb, u1); return tb > ta + 1e-12;
                }
                if (!Clip(w.a.x, d.x, x0, x1) || !Clip(w.a.z, d.z, z0, z1)) continue;
                var pa = w.a + d * ta; var pb = w.a + d * tb; var mid = (pa + pb) * 0.5;
                if ((!lastI && Math.Abs(mid.x - x1) < 1e-9 && Math.Abs(d.x) < 1e-12) || (!lastJ && Math.Abs(mid.z - z1) < 1e-9 && Math.Abs(d.z) < 1e-12)) continue;
                var wt = w.kind == "bridge" ? solid : deco;   // kerb faces and edges are visual detail (Backdrop, no collider)
                Open(wt, w.id, w.sub, w.kind);
                var facing = new V2(d.z, -d.x).Unit;
                var br = WallBreaks(pa, pb, unity, w.bottom, w.top);
                for (int k = 0; k + 1 < br.Count; k++)
                {
                    var p0 = pa + (pb - pa) * br[k]; var p1 = pa + (pb - pa) * br[k + 1];
                    // evaluate at the sub-segment's own end points, nudged inside it, so a drape takes this side's triangle
                    var q0 = p0 + (p1 - p0) * 1e-9; var q1 = p1 + (p0 - p1) * 1e-9;
                    double b0 = H(w.bottom, q0), b1 = H(w.bottom, q1), t0 = H(w.top, q0), t1 = H(w.top, q1);
                    if (t0 - b0 < 1e-4 && t1 - b1 < 1e-4) continue;
                    EmitQuad(wt, (p0.x, b0, p0.z), (p1.x, b1, p1.z), (p1.x, Math.Max(t1, b1), p1.z), (p0.x, Math.Max(t0, b0), p0.z), facing, w.col);
                }
            }
            Close(solid); Close(deco);
            solid.elems.RemoveAll(e => e.count == 0); deco.elems.RemoveAll(e => e.count == 0);
            return (solid, deco);
        }

        // ---- the network a stage uses. Every WorldGen.Run makes its own Context (and loads its own terrain source), so the
        // network is found per run (by the Context) and shared between runs by content: the street export, the terrain
        // data and the slots' outlines and entrances. A test may register its own for a (map, terrain) pair (Use).
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WorldGen.Context, Network> _byRun = new System.Runtime.CompilerServices.ConditionalWeakTable<WorldGen.Context, Network>();
        static readonly List<(string key, Network n)> _byContent = new List<(string, Network)>();   // the last few, newest last
        static readonly List<(WeakReference<WorldGenMap.Map> m, WeakReference<WorldGenTerrain.Source> t, Network n)> _used = new List<(WeakReference<WorldGenMap.Map>, WeakReference<WorldGenTerrain.Source>, Network)>();
        static readonly object _lock = new object();
        /// <summary>Networks built so far in this process (a check reads it to see that runs share them).</summary>
        public static int Builds;

        [UnityEditor.InitializeOnLoadMethod] internal static void ClearCaches() { lock (_lock) { _byContent.Clear(); _used.Clear(); Builds = 0; } }

        /// <summary>The network for a run: built once per content (frozen street export, terrain data, slots); read-only after.</summary>
        public static Network For(WorldGen.Context ctx)
        {
            lock (_lock)
            {
                if (_byRun.TryGetValue(ctx, out var n)) return n;
                foreach (var u in _used) if (u.m.TryGetTarget(out var um) && um == ctx.Map && u.t.TryGetTarget(out var ut) && ut == ctx.Terrain) { _byRun.Add(ctx, u.n); return u.n; }
                string text = File.ReadAllText(DefaultPath);
                string key = ContentKey(text, ctx.Terrain, ctx.Map);
                int k = _byContent.FindIndex(e => e.key == key);
                if (k >= 0) n = _byContent[k].n;
                else
                {
                    n = Network.Build(JsonUtility.FromJson<Data>(text), ctx.Terrain, ctx.Map); Builds++;
                    _byContent.Add((key, n)); if (_byContent.Count > 4) _byContent.RemoveAt(0);
                }
                _byRun.Add(ctx, n);
                return n;
            }
        }
        public static void Use(WorldGenMap.Map m, WorldGenTerrain.Source t, Network n)
        {
            // n == null removes the registration (m == null: all of them)
            lock (_lock)
            {
                _used.RemoveAll(u => m == null || !u.m.TryGetTarget(out var um) || um == m && u.t.TryGetTarget(out var ut) && ut == t);
                if (m != null && n != null) _used.Add((new WeakReference<WorldGenMap.Map>(m), new WeakReference<WorldGenTerrain.Source>(t), n));
            }
        }

        static string ContentKey(string streets, WorldGenTerrain.Source t, WorldGenMap.Map m)
        {
            var b = new WorldGen.Bytes();
            b.S(streets).S(JsonUtility.ToJson(t.D)).S(P.DrivingSide);   // WORLD-008: the side changes every lane
            foreach (var sl in m.slots.OrderBy(x => x.id, StringComparer.Ordinal))
            {
                b.S(sl.id).S(sl.kind ?? "");
                foreach (var v in sl.poly) b.D(v);
                if (sl.entrances != null) foreach (var v in sl.entrances) b.D(v);
            }
            var bytes = b.Done();
            using (var sha = System.Security.Cryptography.SHA256.Create()) return bytes.Length + ":" + Convert.ToBase64String(sha.ComputeHash(bytes));
        }

        public static void InputsOf(Network n, WorldGen.Bytes b, double x0, double z0, double x1, double z1, bool deco)
        {
            b.S(n.D.tag).S(n.D.commit).S(P.DrivingSide);
            foreach (var p in n.Pieces) if ((p.kind == "deco") == deco && p.x1 > x0 - 1e-6 && p.x0 < x1 + 1e-6 && p.z1 > z0 - 1e-6 && p.z0 < z1 + 1e-6) b.S(p.hash);
            foreach (var w in n.Walls) if ((w.kind != "bridge") == deco && w.x1 > x0 - 1e-6 && w.x0 < x1 + 1e-6 && w.z1 > z0 - 1e-6 && w.z0 < z1 + 1e-6) b.S(w.hash);
        }

        static byte[] Write(string stage, WorldGen.Cell c, Tess t)
        {
            var verts = new List<Vector3>(t.v.Count / 3);
            for (int i = 0; i < t.v.Count; i += 3) verts.Add(new Vector3((float)t.v[i], (float)t.v[i + 1], (float)t.v[i + 2]));
            var el = t.elems.Select(e => new WorldGen.MeshBytes.Element { id = e.id, key = e.key, kind = e.kind, firstIndex = e.first, indexCount = e.count }).ToList();
            return WorldGen.MeshBytes.Write(stage, c, verts, t.col, t.tri, el);
        }

        static (Tess, Tess) CellTess(WorldGen.Context ctx, WorldGen.Cell c, Func<string, byte[]> up)
        {
            var (x0, z0, x1, z1) = c.Bounds;
            var hs = WorldGen.HeightStage.Read(up("height"));
            var n = For(ctx);
            bool lastI = x1 >= n.ox + n.size - 1e-6, lastJ = z1 >= n.oz + n.size - 1e-6;
            return Tessellate(n, x0, z0, x1, z1, CellTerrain(hs, x0, z0), lastI, lastJ);
        }

        /// <summary>G3a: carriageways, shared lanes, junctions, footways with kerbs and ramps, galis, chowks, the plaza, the
        /// promenade and the bridge, draped on the cell's terrain triangles (+4 cm). One element per category and owner id.</summary>
        public sealed class StreetsStage : WorldGen.IStage
        {
            public string Id => "streets";
            public int Version => 1;
            public string[] Upstream => new[] { "height" };
            public byte[] Inputs(WorldGen.Context ctx, WorldGen.Cell c) { var (x0, z0, x1, z1) = c.Bounds; var b = new WorldGen.Bytes(); InputsOf(For(ctx), b, x0, z0, x1, z1, false); return b.Done(); }
            public byte[] Generate(WorldGen.Context ctx, WorldGen.Cell c, Func<string, byte[]> up) => Write("streets", c, CellTess(ctx, c, up).Item1);
        }

        /// <summary>G3a: visual detail - kerb faces, footway edges, road markings, zebras, stop lines and tactile paving (Backdrop layer,
        /// no collider: CLAUDE.md "Kerbs/detail go on the backdrop layer").</summary>
        public sealed class StreetDecoStage : WorldGen.IStage
        {
            public string Id => "streetdeco";
            public int Version => 1;
            public string[] Upstream => new[] { "height" };
            public byte[] Inputs(WorldGen.Context ctx, WorldGen.Cell c) { var (x0, z0, x1, z1) = c.Bounds; var b = new WorldGen.Bytes(); InputsOf(For(ctx), b, x0, z0, x1, z1, true); return b.Done(); }
            public byte[] Generate(WorldGen.Context ctx, WorldGen.Cell c, Func<string, byte[]> up) => Write("streetdeco", c, CellTess(ctx, c, up).Item2);
        }

        // ================================================================== small geometry

        public static bool Inside(List<V2> poly, V2 p)
        {
            bool pos = false, neg = false;
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i]; var b = poly[(i + 1) % poly.Count];
                double c = (b.x - a.x) * (p.z - a.z) - (b.z - a.z) * (p.x - a.x);
                if (c > 1e-9) pos = true; else if (c < -1e-9) neg = true;
                if (pos && neg) return false;
            }
            return true;
        }

        public static List<V2> ClipConvex(List<V2> p, List<V2> clip)
        {
            bool ccw = Area(clip) > 0;
            for (int i = 0; i < clip.Count && p.Count >= 3; i++)
            {
                var a = clip[i]; var b = clip[(i + 1) % clip.Count]; var e = b - a;
                var n = ccw ? new V2(e.z, -e.x) : new V2(-e.z, e.x);
                p = ClipHalf(p, n, a.Dot(n), true);
            }
            return p;
        }

        public static bool Intersects(List<V2> a, List<V2> b)
        {
            if (a.Max(p => p.x) < b.Min(p => p.x) - 1e-9 || b.Max(p => p.x) < a.Min(p => p.x) - 1e-9 || a.Max(p => p.z) < b.Min(p => p.z) - 1e-9 || b.Max(p => p.z) < a.Min(p => p.z) - 1e-9) return false;
            var c = ClipConvex(a, b); return c.Count >= 3 && Math.Abs(Area(c)) > 1e-6;
        }

        /// <summary>True when the segment runs through the inside of a convex polygon for more than 5 cm.</summary>
        public static bool SegmentCrosses(V2 a, V2 b, List<V2> poly)
        {
            double t0 = 0, t1 = 1; var d = b - a; bool ccw = Area(poly) > 0;
            for (int i = 0; i < poly.Count; i++)
            {
                var p = poly[i]; var q = poly[(i + 1) % poly.Count]; var e = q - p;
                var n = ccw ? new V2(e.z, -e.x) : new V2(-e.z, e.x);   // outward
                double num = (p - a).Dot(n), den = d.Dot(n);
                if (Math.Abs(den) < 1e-12) { if (num < 0) return false; continue; }
                double t = num / den;
                if (den > 0) t1 = Math.Min(t1, t); else t0 = Math.Max(t0, t);
                if (t0 > t1) return false;
            }
            return (t1 - t0) * d.Len > 0.05;
        }

        static bool BoxOverlap(List<V2> a, List<V2> b, double m) =>
            !(a.Max(p => p.x) + m < b.Min(p => p.x) || b.Max(p => p.x) + m < a.Min(p => p.x) || a.Max(p => p.z) + m < b.Min(p => p.z) || b.Max(p => p.z) + m < a.Min(p => p.z));

        static bool SegX(V2 a, V2 b, V2 c, V2 d, out double ta, out double tb)
        {
            ta = tb = 0;
            var r = b - a; var s = d - c; double den = r.x * s.z - r.z * s.x;
            if (Math.Abs(den) < 1e-12) return false;
            var q = c - a;
            ta = (q.x * s.z - q.z * s.x) / den; tb = (q.x * r.z - q.z * r.x) / den;
            return ta > 1e-6 && ta < 1 - 1e-6 && tb > 1e-6 && tb < 1 - 1e-6;
        }

        public static List<V2> Pts(double[] f) { var l = new List<V2>(); for (int i = 0; i + 1 < (f?.Length ?? 0); i += 2) l.Add(new V2(f[i], f[i + 1])); return l; }

        public static List<V2> Disc(V2 c, double r, int n) { var l = new List<V2>(); for (int i = 0; i < n; i++) { double a = 2 * Math.PI * i / n; l.Add(c + new V2(Math.Cos(a), Math.Sin(a)) * r); } return l; }

        static Rule WithAbs(this Rule r) { r.drape = false; return r; }

        /// <summary>A ghat slot's box and its water-side edge (as WorldGenTerrain.Source: the slot runs to edge + 4).</summary>
        public static (double x0, double x1, double z0, double z1, double edge) GB(WorldGenTerrain.Ghat g)
        {
            var p = Pts(g.poly);
            double x1 = p.Max(q => q.x);
            return (p.Min(q => q.x), x1, p.Min(q => q.z), p.Max(q => q.z), x1 - 4.0);
        }
    }
}
#endif
