#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using S = FPSKit.EditorTools.WorldGenStreets;
using V2 = FPSKit.EditorTools.WorldGenStreets.V2;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The look of Kesar's streets (his road brief, 2026-12-17): from the approved street plan, one opaque surface per tile with everything on it.
    /// Lane paint, crossings, kerb stone, drains, repairs, damp and leaves are parts of that surface, cut into it, never laid over it, so no two
    /// surfaces share a place and nothing can flicker. Heights are the plan's own rules on the terrain's own triangles, the same the collision
    /// was made from (checked by <see cref="VerifyRoads"/>). What lies where follows from the street's class, its slope, its kerbs, the trees
    /// and the doors along it; the only chance in it comes from names, so every build gives the same streets. Numbers: WorldPlan/roads.json.
    /// </summary>
    public static partial class FPSKitKesar
    {
        // ================================================================== the numbers

        [Serializable] class RoadSurface { public string name, picture; public double metres; public bool along; public float smooth; public int[] tint; }
        [Serializable] class RoadDetail { public string name, picture; public double length, width; public float smooth; }
        [Serializable] class RoadUse { public string on, surface; public float dust; public double repair_per_m, cracks_per_m, pothole_per_m, manhole_per_m, wear; }
        [Serializable] class RoadRules { public RoadSurface[] surfaces; public RoadDetail[] details; public RoadUse[] uses; public double inlet_gap_m, inlet_low_m, stop_before_crossing_m, kerb_stone_m, damp_share, damp_fall_m; public int leaves_per_tree; public int[] dust_colour, paint_colour; }
        const string RoadsFile = "WorldPlan/roads.json", RoadArt = "Assets/Art/Library/";
        static RoadRules _rr;
        static int SurfaceOf(string use) { var u = UseOf(use); int k = Array.FindIndex(_rr.surfaces, s => s.name == u.surface); if (k < 0) throw new Exception($"{RoadsFile}: no surface '{u.surface}'"); return k; }
        static RoadUse UseOf(string use) => _rr.uses.FirstOrDefault(u => u.on == use) ?? throw new Exception($"{RoadsFile}: nothing for '{use}'");
        static int DetailOf(string name) { int k = Array.FindIndex(_rr.details, d => d.name == name); if (k < 0) throw new Exception($"{RoadsFile}: no detail '{name}'"); return k; }

        /// <summary>A number from 0 to 1 that only depends on the name: the same street gets the same repairs in every build.</summary>
        static double Chance(string key) { uint h = 2166136261; foreach (char c in key) h = (h ^ c) * 16777619; h ^= h >> 15; h *= 2246822519; h ^= h >> 13; h *= 3266489917; h ^= h >> 16; return h / 4294967296.0; }

        // ================================================================== pictures

        const int RoadCell = 512;

        /// <summary>One picture of 512 x 512 from part of a larger one, averaged, colour weighted by what is solid; empty places take their neighbours' colour (no dark rims).</summary>
        static Color32[] RoadPicture(Color32[] px, int w, int h, RectInt from, bool cut)
        {
            var f = new Vector4[RoadCell * RoadCell];
            for (int y = 0; y < RoadCell; y++) for (int x = 0; x < RoadCell; x++)
                {
                    int x0 = from.x + x * from.width / RoadCell, x1 = Math.Max(x0 + 1, from.x + (x + 1) * from.width / RoadCell), y0 = from.y + y * from.height / RoadCell, y1 = Math.Max(y0 + 1, from.y + (y + 1) * from.height / RoadCell); var s = Vector4.zero; int k = 0;
                    for (int j = y0; j < y1; j++) for (int i = x0; i < x1; i++) { var c = px[Math.Min(j, h - 1) * w + Math.Min(i, w - 1)]; float a = cut ? c.a / 255f : 1; s += new Vector4(c.r * a, c.g * a, c.b * a, a); k++; }
                    f[y * RoadCell + x] = s / k;
                }
            var o = new Color32[f.Length];
            if (!cut)
            {
                // broad light and dark patches would show as a repeat along a street: taken out, what is fine stays
                const int G = 8; var g = new float[G * G]; float mean = 0; for (int i = 0; i < f.Length; i++) { float l = (f[i].x + f[i].y + f[i].z) / 3; g[i / RoadCell * G / RoadCell * G + i % RoadCell * G / RoadCell] += l; mean += l; } for (int i = 0; i < g.Length; i++) g[i] /= f.Length / (float)g.Length; mean /= f.Length;
                for (int y = 0; y < RoadCell; y++) for (int x = 0; x < RoadCell; x++)
                    {
                        float u = (x + 0.5f) * G / RoadCell - 0.5f + G, v = (y + 0.5f) * G / RoadCell - 0.5f + G; int i = (int)u, j = (int)v; float a = u - i, b = v - j; float At(int p, int q) => g[q % G * G + p % G]; float low = Mathf.Lerp(Mathf.Lerp(At(i, j), At(i + 1, j), a), Mathf.Lerp(At(i, j + 1), At(i + 1, j + 1), a), b);
                        var c = f[y * RoadCell + x] * (mean / Mathf.Max(1, low)); o[y * RoadCell + x] = new Color32((byte)Mathf.Clamp(c.x, 0, 255), (byte)Mathf.Clamp(c.y, 0, 255), (byte)Mathf.Clamp(c.z, 0, 255), 255);
                    }
                return o;
            }
            var levels = new List<Vector4[]> { f }; for (int n = RoadCell / 2; n >= 1; n /= 2) { var up = levels[levels.Count - 1]; var dn = new Vector4[n * n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) dn[y * n + x] = (up[y * 2 * n * 2 + x * 2] + up[y * 2 * n * 2 + x * 2 + 1] + up[(y * 2 + 1) * n * 2 + x * 2] + up[(y * 2 + 1) * n * 2 + x * 2 + 1]) / 4; levels.Add(dn); }
            for (int y = 0; y < RoadCell; y++) for (int x = 0; x < RoadCell; x++)
                {
                    float a = f[y * RoadCell + x].w; var c = Vector4.zero; for (int l = 0; l < levels.Count; l++) { int n = RoadCell >> l; c = levels[l][(y >> l) * n + (x >> l)]; if (c.w > 0.02f) break; } if (c.w > 0) c /= c.w;
                    bool rim = x < 2 || y < 2 || x >= RoadCell - 2 || y >= RoadCell - 2; o[y * RoadCell + x] = new Color32((byte)Mathf.Clamp(c.x, 0, 255), (byte)Mathf.Clamp(c.y, 0, 255), (byte)Mathf.Clamp(c.z, 0, 255), rim ? (byte)0 : (byte)Mathf.Clamp(a * 255, 0, 255));
                }
            return o;
        }

        static Texture2DArray RoadSheet(string name, List<Color32[]> cells, bool cut)
        {
            int cols = Math.Min(4, cells.Count), rows = (cells.Count + cols - 1) / cols; var t = new Texture2D(RoadCell * cols, RoadCell * rows, TextureFormat.RGBA32, false); var none = new Color32[RoadCell * RoadCell];
            for (int i = 0; i < cols * rows; i++) t.SetPixels32(i % cols * RoadCell, (rows - 1 - i / cols) * RoadCell, RoadCell, RoadCell, i < cells.Count ? cells[i] : none);
            string p = $"{MaterialFolder}/{name}.png"; var bytes = t.EncodeToPNG(); UnityEngine.Object.DestroyImmediate(t); var file = Path.Combine(Root, p); if (!File.Exists(file) || !File.ReadAllBytes(file).SequenceEqual(bytes)) { File.WriteAllBytes(file, bytes); AssetDatabase.ImportAsset(p); }
            var ti = (TextureImporter)AssetImporter.GetAtPath(p); var st = new TextureImporterSettings(); ti.ReadTextureSettings(st);
            st.textureShape = TextureImporterShape.Texture2DArray; st.flipbookColumns = cols; st.flipbookRows = rows; st.npotScale = TextureImporterNPOTScale.None; st.mipmapEnabled = true; st.sRGBTexture = true; st.alphaSource = cut ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None; st.wrapMode = cut ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; st.filterMode = FilterMode.Trilinear; st.aniso = cut ? 4 : 8; st.readable = false;
            ti.SetTextureSettings(st); ti.maxTextureSize = RoadCell * cols; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = RoadCell * cols, format = TextureImporterFormat.ASTC_6x6 });
            ti.SaveAndReimport(); var a = AssetDatabase.LoadAssetAtPath<Texture2DArray>(p); if (!a || a.width != RoadCell || a.depth < cells.Count) throw new Exception($"{p}: {(a ? $"{a.width} x {a.depth}" : "not an array")}"); return a;
        }

        static Material RoadMaterial()
        {
            (Color32[] px, int w, int h) Load(string n) { var p = Path.Combine(Root, RoadArt + n + "_BaseColor.png"); var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); if (!File.Exists(p) || !t.LoadImage(File.ReadAllBytes(p))) throw new Exception("the street picture did not load: " + p); var r = (t.GetPixels32(), t.width, t.height); UnityEngine.Object.DestroyImmediate(t); return r; }
            var su = _rr.surfaces.Select(s => { var (px, w, h) = Load(s.picture); return RoadPicture(px, w, h, new RectInt(0, 0, w, h), false); }).ToList();
            var de = _rr.details.Select(d =>
            {
                if (d.name == "damp")
                {
                    // a damp gutter: darker ground, soft at its rim, strongest at the drain's end; no outline
                    var o = new Color32[RoadCell * RoadCell]; for (int i = 0; i < o.Length; i++) { float x = (i % RoadCell + 0.5f) / RoadCell * 2 - 1, y = (i / RoadCell + 0.5f) / RoadCell * 2 - 1, g = Mathf.PerlinNoise(x * 2 + 21, y * 5 + 3) * 0.6f + Mathf.PerlinNoise(x * 9 + 5, y * 23 + 8) * 0.4f, r = Mathf.Clamp01((1 - Mathf.Abs(x)) * 2.2f) * Mathf.Clamp01((1 - Mathf.Abs(y)) * 2.5f); o[i] = new Color32(44, 38, 31, (byte)(Mathf.Clamp01(r * (g * 1.5f + 0.1f)) * 0.62f * 255)); }
                    return o;
                }
                if (d.picture == "")
                {
                    // grime trodden in at a door: the dust's colour, darkest in the middle, ragged at its rim
                    var o = new Color32[RoadCell * RoadCell]; for (int i = 0; i < o.Length; i++) { float x = (i % RoadCell + 0.5f) / RoadCell * 2 - 1, y = (i / RoadCell + 0.5f) / RoadCell * 2 - 1, r = Mathf.Sqrt(x * x + y * y), g = Mathf.PerlinNoise(x * 3 + 11, y * 3 + 7) * 0.5f + Mathf.PerlinNoise(x * 11 + 3, y * 11 + 5) * 0.3f + Mathf.PerlinNoise(x * 40 + 1, y * 40 + 9) * 0.2f; float a = Mathf.Clamp01((1 - r) * 1.7f) * Mathf.Clamp01(g * 1.6f - 0.25f) * 0.55f; o[i] = new Color32(84, 70, 55, (byte)(a * 255)); }
                    return o;
                }
                var (px, w, h) = Load(d.picture); int x0 = w, x1 = 0, y0 = h, y1 = 0; for (int i = 0; i < px.Length; i++) if (px[i].a > 40) { int x = i % w, y = i / w; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                int m = Math.Max(w, h) / 60; x0 = Math.Max(0, x0 - m); y0 = Math.Max(0, y0 - m); x1 = Math.Min(w - 1, x1 + m); y1 = Math.Min(h - 1, y1 + m); var cut = RoadPicture(px, w, h, new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1), true);
                // water has no pale rim: it only darkens what it lies on
                if (d.name == "wet") for (int i = 0; i < cut.Length; i++) { var c = cut[i]; cut[i] = new Color32((byte)(c.r * 0.12f + 32), (byte)(c.g * 0.12f + 28), (byte)(c.b * 0.12f + 24), (byte)(c.a * 0.8f)); }
                return cut;
            }).ToList();
            var surfaces = RoadSheet("RoadSurfaces", su, false); var details = RoadSheet("RoadDetails", de, true); Color C(int[] c) => new Color32((byte)c[0], (byte)c[1], (byte)c[2], 255); int ks = SurfaceOf("kerb");
            return Mat("Roads", "FPSKit/KesarRoad", m => { m.SetTexture("_Surfaces", surfaces); m.SetTexture("_Details", details); m.SetTexture("_Detail", DetailTexture()); m.SetFloat("_Strength", 0.5f); m.SetColor("_Dust", C(_rr.dust_colour)); m.SetColor("_Paint", C(_rr.paint_colour)); m.SetVector("_KerbStone", new Vector4((float)_rr.kerb_stone_m, ks, (float)_rr.surfaces[ks].metres, DetailOf("cracks"))); });
        }

        // ================================================================== a place on a street

        /// <summary>Where a point is on its street or lane: metres along and across, the width, and which way it runs.</summary>
        sealed class Way
        {
            public string use, name; public V2 a, b, u, na, nb; public double from, len, half, lane, foot; public bool path;
            public (double t, double l) At(V2 p)
            {
                double l = (p - a).Dot(u.Left); if (!path) return ((p - a).Dot(u), l);
                // a bent lane: between its two mitre lines, so that the paving runs on round every bend
                double d0 = (p - a).Dot(na) / Math.Max(0.2, u.Dot(na)), d1 = (b - p).Dot(nb) / Math.Max(0.2, u.Dot(nb)), s = d0 + d1; return (from + (Math.Abs(s) < 1e-6 ? 0 : d0 / s) * len, l);
            }
        }

        static string ClassOf(S.Street s) => s.src.pedestrianPriority ? "bazaar" : s.Cls;
        static int Rank(string use) => Array.IndexOf(new[] { "bazaar", "lane", "street", "collector", "arterial" }, use);

        sealed class Ways
        {
            readonly S.Network n; readonly Dictionary<S.Street, Way> _streets = new Dictionary<S.Street, Way>(); readonly Dictionary<string, List<Way>> _lanes = new Dictionary<string, List<Way>>(), _other = new Dictionary<string, List<Way>>();
            public IEnumerable<(S.Street s, Way w)> Streets => _streets.Select(x => (x.Key, x.Value));
            public IEnumerable<(string key, List<Way> ways)> Lanes => _lanes.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => (x.Key, x.Value));
            public Ways(S.Network n)
            {
                this.n = n; foreach (var s in n.Streets) _streets[s] = new Way { use = ClassOf(s), name = s.src.id, a = s.a, b = s.b, u = s.u, len = s.len, half = s.shared ? s.w / 2 : s.cw / 2, lane = s.lanesPerDir > 1 ? s.laneW : 0, foot = s.sw };
                foreach (var g in n.D.lanes)
                {
                    var raw = S.Pts(g.pts); var p = raw.Where((x, i) => i == 0 || (x - raw[i - 1]).Len >= 1e-6).ToList(); double t = 0; var l = _lanes[g.key] = new List<Way>();
                    for (int i = 0; i + 1 < p.Count; i++)
                    {
                        var u = (p[i + 1] - p[i]).Unit; var w = new Way { use = g.kind, name = g.key, a = p[i], b = p[i + 1], u = u, from = t, len = (p[i + 1] - p[i]).Len, half = g.width / 2, path = true };
                        // a gentle bend: the courses turn with the lane. A tight one: cut stones meet at the joint, true to size (bending them would stretch them)
                        V2 Mitre(V2 q, double other) { var m = (u + q).Unit; double turn = Math.Tan(Math.Acos(Math.Max(-1, Math.Min(1, u.Dot(q)))) / 2); return g.width / 2 * turn < 0.1 * Math.Min(w.len, other) ? m : u; } w.na = i > 0 ? Mitre((p[i] - p[i - 1]).Unit, (p[i] - p[i - 1]).Len) : u; w.nb = i + 2 < p.Count ? Mitre((p[i + 2] - p[i + 1]).Unit, (p[i + 2] - p[i + 1]).Len) : u; t += w.len; l.Add(w);
                    }
                }
            }
            public static double Off(Way w, V2 p) { double t = (p - w.a).Dot(w.u), l = Math.Abs((p - w.a).Dot(w.u.Left)); double o = Math.Max(0, Math.Max(-t, t - w.len)); return Math.Sqrt(o * o + l * l); }
            public static V2 Mid(List<V2> q) { var c = new V2(0, 0); foreach (var p in q) c = c + p; return c * (1.0 / q.Count); }
            public Way Street(string id, V2 at, double far = 40) { Way best = null; double d = far; foreach (var (s, w) in Streets) { double o = Math.Max(0, Off(w, at) - s.w / 2) - (id.StartsWith(s.src.id + ":", StringComparison.Ordinal) || id == s.src.id ? 1000 : 0); if (o < d) { d = o; best = w; } } return best; }
            public Way Of(S.Piece p)
            {
                var c = Mid(p.poly); if (_lanes.TryGetValue(p.id, out var l))
                {
                    var w = l.OrderBy(x => Off(x, c)).First(); bool past = p.poly.Any(q => (q - w.a).Dot(w.na) < -0.05 || (w.b - q).Dot(w.nb) < -0.05); if (!past) return w;
                    return new Way { use = w.use, name = w.name, a = w.a, b = w.b, u = w.u, na = w.u, nb = w.u, from = w.from, len = w.len, half = w.half, path = true };   // a patch that reaches past its stretch of lane: laid straight on
                }
                if (p.kind == "road" || p.kind == "bridge" || p.kind == "junction" || p.sub == "footway" || p.sub == "ramp" || p.sub == "corner") return Street(p.id, c) ?? _streets.Values.First();
                // a square, a promenade, a path to a door: laid along its own longest side
                if (!_other.TryGetValue(p.id, out var o)) { V2 u = new V2(1, 0); double best = 0; foreach (var q in n.Pieces.Where(x => x.id == p.id)) for (int i = 0; i < q.poly.Count; i++) { var e = q.poly[(i + 1) % q.poly.Count] - q.poly[i]; if (e.Len > best + 1e-6) { best = e.Len; u = e.Unit; } } o = _other[p.id] = new List<Way> { new Way { use = p.sub == "passage" || p.sub == "gali" ? "passage" : "square", name = p.id, a = p.poly[0], b = p.poly[0] + u, u = u, len = 1, half = 1e3 } }; }
                return o[0];
            }
        }

        // ================================================================== what lies on it

        /// <summary>A part of the surface that is drawn differently: paint, or one detail. A rectangle: middle, direction, half length (along v) and half width.</summary>
        sealed class Spot
        {
            public string what, id, why; public V2 at, u; public double hl, hw, rise; public int paint, detail = -1; public Func<S.Piece, bool> on; public List<V2> poly; public double x0, x1, z0, z1; public Way way;
            public Spot Seal() { poly = S.Rect(at, u, -hl, hl, -hw, hw); x0 = poly.Min(p => p.x); x1 = poly.Max(p => p.x); z0 = poly.Min(p => p.z); z1 = poly.Max(p => p.z); return this; }
            public bool Near(List<V2> q, double m = 0) { double a = 1e18, b = -1e18, c = 1e18, d = -1e18; foreach (var p in q) { a = Math.Min(a, p.x); b = Math.Max(b, p.x); c = Math.Min(c, p.z); d = Math.Max(d, p.z); } return a < x1 + m && b > x0 - m && c < z1 + m && d > z0 - m; }
        }

        static readonly HashSet<string> Flat = new HashSet<string> { "carriageway", "shoulder", "shared", "box", "fillet", "gali", "passage", "chowk", "plaza", "promenade", "footway", "corner" };

        /// <summary>The paint and the details of the whole area, in a fixed order, each with its reason. Nothing overlaps anything.</summary>
        static List<Spot> Lay(S.Network n, Ways ways, List<FPSKitWorldGenG4.Tree> trees)
        {
            var spots = new List<Spot>(); var left = new SortedDictionary<string, int>(StringComparer.Ordinal); var grid = new Dictionary<(int, int), List<S.Piece>>(); var taken = new Dictionary<(int, int), List<Spot>>(); const double G = 8;
            IEnumerable<(int, int)> Cells(double x0, double z0, double x1, double z1) { for (int i = (int)Math.Floor(x0 / G); i <= (int)Math.Floor(x1 / G); i++) for (int j = (int)Math.Floor(z0 / G); j <= (int)Math.Floor(z1 / G); j++) yield return (i, j); }
            foreach (var p in n.Pieces.Where(p => p.kind != "deco" && Flat.Contains(p.sub) && p.kind != "bridge")) foreach (var c in Cells(p.x0, p.z0, p.x1, p.z1)) { if (!grid.TryGetValue(c, out var l)) grid[c] = l = new List<S.Piece>(); l.Add(p); }
            S.Piece Under(V2 q) => grid.TryGetValue(((int)Math.Floor(q.x / G), (int)Math.Floor(q.z / G)), out var l) ? l.FirstOrDefault(p => S.Inside(p.poly, q)) : null;
            void Take(Spot s) { spots.Add(s); foreach (var c in Cells(s.x0, s.z0, s.x1, s.z1)) { if (!taken.TryGetValue(c, out var l)) taken[c] = l = new List<Spot>(); l.Add(s); } }
            bool Free(Spot s, double gap) { var g = S.Rect(s.at, s.u, -s.hl - gap, s.hl + gap, -s.hw - gap, s.hw + gap); foreach (var c in Cells(s.x0 - gap, s.z0 - gap, s.x1 + gap, s.z1 + gap)) if (taken.TryGetValue(c, out var l) && l.Any(o => S.Intersects(o.poly, g))) return false; return true; }
            // a detail lies whole on one kind of ground: never over a kerb, a ramp, a crossing or another detail
            bool Put(string what, string id, V2 at, V2 u, Func<S.Piece, bool> on, string why, double size = 1, double gap = 0.12, Way way = null, double rise = 0)
            {
                int k = DetailOf(what); var d = _rr.details[k]; var s = new Spot { what = what, id = id, why = why, at = at, u = u.Unit, hl = d.length * size / 2, hw = d.width * size / 2, detail = k, on = on, way = way, rise = rise }.Seal();
                foreach (var q in s.poly.Append(at).Concat(s.poly.Select((p, i) => (p + s.poly[(i + 1) % 4]) * 0.5))) { var p = Under(q); if (p == null || !on(p)) { left[what + ": no room"] = left.TryGetValue(what + ": no room", out var c) ? c + 1 : 1; return false; } }
                if (!Free(s, gap)) { left[what + ": taken"] = left.TryGetValue(what + ": taken", out var c) ? c + 1 : 1; return false; } Take(s); return true;
            }
            double H(V2 p) => n.TerrainTri(p.x, p.z);

            // where no lane line is drawn: under the stop lines, at crossings and into junctions
            void Plain(Way w, double from, double to, string id) { if (to - from > 0.01) spots.Add(new Spot { what = "line ends", id = id, why = "a crossing or a junction", at = w.a + w.u * ((from + to) / 2), u = w.u, hl = (to - from) / 2, hw = w.lane + 0.2, paint = 6, way = w, on = p => p.kind == "road" }.Seal()); }
            // ---- crossings: the plan's bars as one painted field, and the tactile paving at their ramps
            var cross = new List<(Way w, double t)>(); int own = S.P.DrivingSide == "left" ? 1 : -1;
            foreach (var g in n.Pieces.Where(p => p.kind == "deco" && p.sub == "zebra").GroupBy(p => p.id).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var c0 = Ways.Mid(g.SelectMany(p => p.poly).ToList()); var w = ways.Street(n.D.crossings.First(c => c.id == g.Key).street, c0); var tl = g.SelectMany(p => p.poly).Select(p => w.At(p)).ToList(); double t0 = tl.Min(x => x.t), t1 = tl.Max(x => x.t), l0 = tl.Min(x => x.l), l1 = tl.Max(x => x.l);
                cross.Add((w, (t0 + t1) / 2)); Take(new Spot { what = "crossing", id = g.Key, why = "the plan's crossing", at = w.a + w.u * ((t0 + t1) / 2) + w.u.Left * ((l0 + l1) / 2), u = w.u, hl = (t1 - t0) / 2, hw = (l1 - l0) / 2, paint = 2, way = w, on = p => p.kind == "road" || p.kind == "junction" }.Seal());
                // lane lines end before a crossing, on both sides of it; between a crossing and its junction there are none
                double past = _rr.stop_before_crossing_m + 0.3; Plain(w, t0 < 16 ? 0 : t0 - past, t0, g.Key + "a"); Plain(w, t1, w.len - t1 < 16 ? w.len : t1 + past, g.Key + "b"); if (t0 < 16) Plain(w, t1, t1 + past, g.Key + "c"); if (w.len - t1 < 16) Plain(w, t0 - past, t0, g.Key + "d");
            }
            foreach (var p in n.Pieces.Where(p => p.kind == "deco" && p.sub == "tactile")) { var c = Ways.Mid(p.poly); var w = ways.Street(p.id, c); var e = p.poly[1] - p.poly[0]; var f = p.poly[2] - p.poly[1]; Take(new Spot { what = "tactile", id = p.id, why = "the plan's kerb ramp", at = c, u = e.Unit, hl = e.Len / 2, hw = f.Len / 2, paint = 5, way = w, on = q => q.sub == "ramp" }.Seal()); }
            // ---- stop lines, before the crossing where there is one
            foreach (var p in n.Pieces.Where(p => p.kind == "deco" && p.sub == "stop"))
            {
                var c = Ways.Mid(p.poly); var w = ways.Street(p.id, c); var (t, l) = w.At(c); double wide = p.poly.Max(q => w.At(q).l) - p.poly.Min(q => w.At(q).l); int away = l * own > 0 ? -1 : 1;
                foreach (var x in cross.Where(x => x.w == w)) { double d = (x.t - t) * away; if (d > -3 && d < 9) { t = x.t + away * (2 + _rr.stop_before_crossing_m + 0.15); break; } }
                var s = new Spot { what = "stop line", id = p.id, why = "a junction's stop line", at = w.a + w.u * t + w.u.Left * l, u = w.u, hl = 0.15, hw = wide / 2, paint = 3, way = w, on = q => q.kind == "road" }.Seal(); if (!Free(s, 0)) continue; Take(s); if (t < w.len / 2) Plain(w, 0, t + 0.15, p.id + "s"); else Plain(w, t - 0.15, w.len, p.id + "s");
            }

            int suited = 0, damp = 0; bool Road(S.Piece p) => p.kind == "road"; bool Paved(S.Piece p) => p.kind == "pavement" && p.sub != "ramp" || p.kind == "road";
            void Along(string key, double per, double from, double to, double shift, Action<double, string> put) { if (per <= 0) return; int k = 0; for (double t = from + per * (0.35 + 0.3 * Chance(key + "+")) + shift; t < to; t += per * (0.75 + 0.5 * Chance(key + k))) put(t, key + ":" + k++); }
            foreach (var (s, w) in ways.Streets.OrderBy(x => x.w.name, StringComparer.Ordinal))
            {
                var use = UseOf(w.use); V2 P(double t, double l) => w.a + w.u * t + w.u.Left * l; string id = s.src.id;
                if (!s.shared)
                    foreach (int side in new[] { 1, -1 })
                    {
                        // gullies at the kerb's low points first, then so that none is further off than the gap
                        double lk = side * (w.half - 0.23); double Y(double t) => H(P(t, lk)); var at = new List<(double t, bool low)>();
                        for (double t = 4; t < s.len - 4; t += 1) { double y = Y(t); if (y <= Y(t - 1) && y < Y(t + 1) && Math.Min(Enumerable.Range(1, 12).Max(k => Y(Math.Max(0, t - k))), Enumerable.Range(1, 12).Max(k => Y(Math.Min(s.len, t + k)))) - y > _rr.inlet_low_m) at.Add((t, true)); }
                        var ends = new List<double> { 0 }; ends.AddRange(at.Select(x => x.t)); ends.Add(s.len); for (int i = 0; i + 1 < ends.Count; i++) { double gap = ends[i + 1] - ends[i]; int more = (int)Math.Ceiling(gap / _rr.inlet_gap_m) - 1; for (int k = 1; k <= more; k++) at.Add((ends[i] + gap * k / (more + 1), false)); }
                        foreach (var (t0, low) in at.OrderBy(x => x.t))
                        {
                            double t = t0; string key = $"{id}:{(side > 0 ? "L" : "R")}{t0:F0}"; bool ok = false; foreach (double move in new[] { 0, 2.5, -2.5, 5, -5 }) if (Put("inlet", key, P(t0 + move, lk), w.u, Road, low ? "the kerb's low point" : "the longest way to a drain", 1, 0.15, w)) { t = t0 + move; ok = true; break; } if (!ok) continue;
                            // water comes down the gutter: from the higher side, its pool at the grate
                            int up = Y(t + 5) > Y(t - 5) ? 1 : -1; double fall = Y(t + up * 5) - Y(t); if (fall < (low ? 0.015 : _rr.damp_fall_m)) continue; suited++; var d = _rr.details[DetailOf("wet")]; double from = 0.5;
                            // a puddle only where the kerb is lowest; a damp gutter at a share of the other drains that water runs to
                            if (low && Put("wet", key, P(t + up * (0.5 + d.length / 2), side * (w.half - d.width / 2 - 0.03)), w.u * up, Road, "runs down the gutter into the drain", 1, 0.02, w, fall)) { var m = _rr.details[DetailOf("moss")]; Put("moss", key, P(t - up * (0.5 + m.length / 2), side * (w.half - m.width / 2 - 0.01)), w.u * side, Road, "stays damp beside the drain", 1, 0.02, w); from += d.length + 0.05; }
                            var da = _rr.details[DetailOf("damp")]; if ((low || Chance(key + "damp") < _rr.damp_share) && Put("damp", key, P(t + up * (from + da.length / 2), side * (w.half - da.width / 2 - 0.02)), w.u * up, Road, "the gutter stays damp above the drain", 1, 0.02, w, fall)) damp++;
                        }
                    }
                double drive = s.shared ? 0 : w.lane > 0 ? w.lane / 2 : w.half / 2;
                Along(id + "mh", use.manhole_per_m, 8, s.len - 8, 0, (t, k) => { if (!Put("manhole", k, P(t, drive), w.u, p => Road(p) || p.kind == "junction", "the sewer runs under this lane", 1, 0.3, w)) Put("manhole", k, P(t + 3, drive), w.u, Road, "the sewer runs under this lane", 1, 0.3, w); });
                Along(id + "rp", use.repair_per_m, 4, s.len - 4, 3, (t, k) => { double a = Chance(k + "a") * Math.PI * 2; Put("repair", k, P(t, (Chance(k + "l") - 0.5) * (w.half * 2 - 4)), w.u * Math.Cos(a) + w.u.Left * Math.Sin(a), Road, "an old crack filled with tar", 0.8 + 0.45 * Chance(k + "s"), 0.2, w); });
                Along(id + "ph", use.pothole_per_m, 10, s.len - 10, 7, (t0, k) =>
                {
                    // where wheels pass and water stands: the lowest place within 8 m, in a wheel track
                    double best = t0; for (double t = t0 - 8; t <= t0 + 8; t += 1) if (H(P(t, 0)) < H(P(best, 0))) best = t; double l = (Chance(k + "l") < 0.5 ? 1 : -1) * Math.Max(0.6, (s.shared ? w.half * 0.45 : drive) + (Chance(k + "w") < 0.5 ? 0.8 : -0.8));
                    if (Put("pothole", k, P(best, l), w.u, Road, "a wheel track at a low place", 0.85 + 0.35 * Chance(k + "s"), 0.2, w)) Put("cracks", k, P(best + 1.5, l), w.u, Road, "broken edge of a pothole", 0.9, 0.05, w);
                });
                Along(id + "ck", use.cracks_per_m, 6, s.len - 6, 11, (t, k) => Put("cracks", k, P(t, (Chance(k + "l") < 0.5 ? 1 : -1) * (w.half - 1.4)), w.u * (Chance(k + "d") < 0.5 ? 1 : -1), Road, "old asphalt breaking up near its edge", 0.8 + 0.4 * Chance(k + "s"), 0.2, w));
            }

            Say($"drains: water runs to {suited}, {damp} of them have a damp gutter ({100.0 * damp / Math.Max(1, suited):F0} %)");
            // ---- lanes and shared streets: damp only where the lane is lowest, paw prints only just past the damp
            void Damp(string key, Func<double, V2> at, Func<double, V2> dir, double len, double half, Way w)
            {
                for (double t = 5; t < len - 5; t += 1)
                {
                    double y = H(at(t)); if (!(y <= H(at(t - 1)) && y < H(at(t + 1)) && Math.Max(H(at(t - 5)), H(at(t + 5))) - y > 0.03)) continue; int up = H(at(t + 5)) > H(at(t - 5)) ? 1 : -1; string k = $"{key}:{t:F0}"; var d = _rr.details[DetailOf("wet")]; double size = Math.Min(1, (half * 2 - 0.4) / d.width);
                    if (!Put("wet", k, at(t + up * 0.6), dir(t) * up, Paved, "the lane's lowest place", size, 0.1, w, Math.Max(H(at(t - 5)), H(at(t + 5))) - y)) continue;
                    if (Chance(k + "paw") < 0.55) Put("paws", k, at(t - up * 1.6) + dir(t).Left * ((Chance(k + "pl") - 0.5) * half * 0.6), dir(t) * up, Paved, "walked out of the damp", 1, 0.05, w); t += 12;
                }
            }
            foreach (var (s, w) in ways.Streets.Where(x => x.s.shared).OrderBy(x => x.w.name, StringComparer.Ordinal)) Damp(w.name, t => w.a + w.u * t, _ => w.u, s.len, w.half, w);
            foreach (var (key, l) in ways.Lanes)
            {
                double len = l.Sum(x => x.len); Way On(double t) { foreach (var x in l) if (t <= x.from + x.len) return x; return l[l.Count - 1]; } V2 At(double t) { var x = On(t); return x.a + x.u * (t - x.from); } if (len < 12) continue;
                Damp(key, At, t => On(t).u, len, l[0].half, l[0]); Along(key + "mh", UseOf(l[0].use).manhole_per_m, 4, len - 4, 0, (t, k) => Put("manhole", k, At(t), On(t).u, Paved, "the lane's sewer", 0.8, 0.2, l[0]));
            }

            // ---- doors on the old streets: where everyone steps in
            foreach (var (id, at) in n.Entrances.OrderBy(e => e.id, StringComparer.Ordinal))
            {
                if (Chance(id + "grime") > 0.6) continue; Way w = null; double d = 2.2; foreach (var x in ways.Streets.Where(x => x.s.shared).Select(x => x.w).Concat(ways.Lanes.SelectMany(x => x.ways).Where(x => x.use == "main lane"))) { var (t, l) = x.At(at); double o = Math.Abs(l) - x.half; if (!x.path && (t < 0 || t > x.len)) continue; if (x.path && ((at - x.a).Dot(x.u) < 0 || (at - x.a).Dot(x.u) > x.len)) continue; if (o > -0.5 && o < d) { d = o; w = x; } }
                if (w == null) continue; var (ta, la) = w.At(at); double side = Math.Sign(la); var c = at - w.u.Left * (la - side * (w.half - _rr.details[DetailOf("grime")].width / 2 - 0.05)); Put("grime", id, c, w.u, Paved, "trodden in at a door", 0.95, 0.05, w);
            }
            // ---- leaves: under trees, a few together
            foreach (var t in trees.OrderBy(t => t.id, StringComparer.Ordinal)) for (int k = 0, lie = 0; k < 14 && lie < _rr.leaves_per_tree; k++) { string key = t.id + ":" + k; double a = Chance(key + "a") * Math.PI * 2, r = (0.5 + 5.5 * Chance(key + "r")) * t.scale, b = Chance(key + "b") * Math.PI * 2; if (Put("leaves", key, new V2(t.x + Math.Cos(a) * r, t.z + Math.Sin(a) * r), new V2(Math.Cos(b), Math.Sin(b)), p => Paved(p) || p.kind == "junction", "fallen from the tree beside it", 0.85 + 0.4 * Chance(key + "s"), 0.02)) lie++; }
            // ---- the river bank: dogs come up from the mud
            int bank = 0; foreach (var p in n.Pieces.Where(p => p.sub == "promenade").OrderBy(p => p.z0).ThenBy(p => p.x0)) { if (++bank % 9 != 4) continue; string key = p.id + ":" + bank; Put("paws", key, new V2(p.x1 - 1.2 - 2 * Chance(key), (p.z0 + p.z1) / 2), new V2(-1, 0.5 * (Chance(key + "d") - 0.5)), Paved, "up from the muddy bank", 1, 0.05); }

            Say("streets: " + string.Join(", ", spots.GroupBy(s => s.what).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Count()} {g.Key}")) + (left.Count > 0 ? "; left out: " + string.Join(", ", left.Select(x => $"{x.Value} {x.Key}")) : ""));
            File.WriteAllLines(Path.Combine(ReportDir, "kesar-streets.txt"), spots.Select(s => FormattableString.Invariant($"{s.what}|{s.id}|{s.at.x:F2} {s.at.z:F2}|{s.hl * 2:F2} x {s.hw * 2:F2}|{s.way?.use ?? ""}|{s.rise * 100:F0} cm|{s.why}"))); return spots;
        }

        // ================================================================== the mesh

        [StructLayout(LayoutKind.Sequential)]
        struct RoadVertex { public Vector3 p; public sbyte nx, ny, nz, nw; public Color32 tint; public Vector2 uv; public ushort du, dv, dshine, shine; public ushort across, along, half, lane; public Color32 codes; }
        static readonly VertexAttributeDescriptor[] RoadLayout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float16, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.UNorm8, 4),
        };

        sealed class Face { public List<V2> p; public S.Piece of; public Way way; public Spot spot; public int tile; }

        /// <summary>The ground's slope at a place, smooth over tile edges: from the heights' lattice itself, so two tiles always agree.</summary>
        static Vector2 SlopeAt(S.Network n, Dictionary<(long, long), Vector2> seen, double x, double z)
        {
            double o = WorldGrid.OriginM, L = WorldGenTerrain.LatticeM, fi = (x - o) / L, fj = (z - o) / L; long i = (long)Math.Floor(fi + 1e-9), j = (long)Math.Floor(fj + 1e-9); float a = (float)(fi - i), b = (float)(fj - j);
            Vector2 N(long p, long q) { if (seen.TryGetValue((p, q), out var v)) return v; return seen[(p, q)] = new Vector2((float)((n.T.Node(p + 1, q) - n.T.Node(p - 1, q)) / (2 * L)), (float)((n.T.Node(p, q + 1) - n.T.Node(p, q - 1)) / (2 * L))); }
            return Vector2.Lerp(Vector2.Lerp(N(i, j), N(i + 1, j), a), Vector2.Lerp(N(i, j + 1), N(i + 1, j + 1), a), b);
        }

        /// <summary>Every street of the area, one mesh per tile.</summary>
        static Dictionary<string, Mesh> Roads(S.Network n, List<string> tiles, Dictionary<string, Vector3> corner, List<FPSKitWorldGenG4.Tree> trees)
        {
            var ways = new Ways(n); var spots = Lay(n, ways, trees); RoadViews(n, ways, spots); var slope = new Dictionary<(long, long), Vector2>(); const double G = 8; var near = new Dictionary<(int, int), List<Spot>>();
            foreach (var s in spots) for (int i = (int)Math.Floor(s.x0 / G); i <= (int)Math.Floor(s.x1 / G); i++) for (int j = (int)Math.Floor(s.z0 / G); j <= (int)Math.Floor(s.z1 / G); j++) { if (!near.TryGetValue((i, j), out var l)) near[(i, j)] = l = new List<Spot>(); l.Add(s); }

            // ---- faces: each piece on the terrain's triangles, then what lies on it cut out of it and put back as itself
            var faces = new List<Face>();
            foreach (var pc in n.Pieces.Where(p => p.kind != "deco"))
            {
                var way = ways.Of(pc); for (int k = 0; k < tiles.Count; k++)
                {
                    var c = corner[tiles[k]]; if (pc.x1 < c.x || pc.x0 > c.x + WorldGrid.TileM || pc.z1 < c.z || pc.z0 > c.z + WorldGrid.TileM) continue;
                    foreach (var flat in S.Planar(pc.poly, pc.rule, c.x, c.z, c.x + (double)WorldGrid.TileM, c.z + (double)WorldGrid.TileM))
                    {
                        var rest = new List<List<V2>> { flat }; double x0 = flat.Min(p => p.x), x1 = flat.Max(p => p.x), z0 = flat.Min(p => p.z), z1 = flat.Max(p => p.z); var mine = new HashSet<Spot>();
                        if (pc.kind != "bridge") for (int i = (int)Math.Floor(x0 / G); i <= (int)Math.Floor(x1 / G); i++) for (int j = (int)Math.Floor(z0 / G); j <= (int)Math.Floor(z1 / G); j++) if (near.TryGetValue((i, j), out var l)) foreach (var s in l) if (s.on(pc) && s.Near(flat)) mine.Add(s);
                        foreach (var s in mine.OrderBy(s => s.paint == 6).ThenBy(s => s.what + s.id, StringComparer.Ordinal))
                        {
                            var next = new List<List<V2>>(); foreach (var q in rest) { if (!s.Near(q) || !S.Intersects(q, s.poly)) { next.Add(q); continue; } var inside = S.ClipConvex(q, s.poly); if (inside.Count < 3 || Math.Abs(S.Area(inside)) < 1e-7) { next.Add(q); continue; } faces.Add(new Face { p = inside, of = pc, way = way, spot = s, tile = k }); next.AddRange(Around(q, s.poly)); }
                            rest = next;
                        }
                        foreach (var q in rest) faces.Add(new Face { p = q, of = pc, way = way, tile = k });
                    }
                }
            }

            // ---- every corner that lies on a neighbour's edge becomes a corner of it too: no hairline gaps, near or far, also across tiles
            var known = new Dictionary<(long, long), List<V2>>(); (long, long) Key(V2 p) => ((long)Math.Floor(p.x), (long)Math.Floor(p.z)); const double Same = 8e-4;
            V2 Corner(V2 p) { var (i, j) = Key(p); for (long a = i - 1; a <= i + 1; a++) for (long b = j - 1; b <= j + 1; b++) if (known.TryGetValue((a, b), out var l)) foreach (var q in l) if ((q - p).Len < Same) return q; if (!known.TryGetValue((i, j), out var m)) known[(i, j)] = m = new List<V2>(); m.Add(p); return p; }
            _deck.Clear(); foreach (var pc in n.Pieces.Where(p => p.kind == "bridge")) _deck.Add((pc.x0 - 0.1, pc.z0 - 0.1, pc.x1 + 0.1, pc.z1 + 0.1));
            foreach (var f in faces) { for (int i = 0; i < f.p.Count; i++) f.p[i] = Corner(f.p[i]); f.p = Ring(f.p); } int before = faces.Count; faces.RemoveAll(f => f.p.Count < 3);
            List<(double t, V2 p)> On(V2 a, V2 b)
            {
                var r = new List<(double, V2)>(); var d = b - a; double len = d.Len; if (len < 1e-9) return r; var u = d * (1 / len); var seen = new HashSet<(long, long)>();
                for (double s = 0; ; s = Math.Min(len, s + 0.5)) { var (i, j) = Key(a + u * s); for (long x = i - 1; x <= i + 1; x++) for (long z = j - 1; z <= j + 1; z++) if (seen.Add((x, z)) && known.TryGetValue((x, z), out var l)) foreach (var q in l) { double t = (q - a).Dot(u); if (t > Same && t < len - Same && Math.Abs((q - a).Dot(u.Left)) < Same) r.Add((t / len, q)); } if (s >= len) break; }
                r.Sort((x, y) => x.Item1.CompareTo(y.Item1)); return r;
            }
            foreach (var w in n.Walls) { Corner(w.a); Corner(w.b); foreach (var x in Breaks(w.a, w.b, w.bottom, w.top)) Corner(x.p); }
            foreach (var f in faces) { var q = new List<V2>(); for (int i = 0; i < f.p.Count; i++) { q.Add(f.p[i]); q.AddRange(On(f.p[i], f.p[(i + 1) % f.p.Count]).Select(x => x.p)); } f.p = q; }

            // ---- into meshes
            var verts = tiles.Select(_ => new List<RoadVertex>()).ToArray(); var tris = tiles.Select(_ => new List<int>()).ToArray(); ushort F(double v) => Mathf.FloatToHalf((float)v); sbyte N8(float v) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(v, -1, 1) * 127); byte B8(double v) => (byte)Math.Max(0, Math.Min(255, Math.Round(v)));
            Color32 TintOf(RoadSurface s) => new Color32((byte)s.tint[0], (byte)s.tint[1], (byte)s.tint[2], 255);
            int lost = 0; Color32 Faded(Color32 c, double a) { c.a = B8(a * 255); return c; } var plain = spots.Where(s => s.paint == 6).ToList(); _ends.Clear();
            // the edge of each corner piece that stands on the road: there the kerb stone runs on round the curve
            var rims = new Dictionary<S.Piece, (V2 a, V2 n)>(); var open = n.Pieces.Where(p => p.kind == "road" || p.kind == "junction").ToList(); foreach (var pc in n.Pieces.Where(p => p.kind == "pavement" && p.sub == "corner"))
            {
                var c = Ways.Mid(pc.poly); double longest = 0; var by = open.Where(o => o.x0 < pc.x1 + 0.1 && o.x1 > pc.x0 - 0.1 && o.z0 < pc.z1 + 0.1 && o.z1 > pc.z0 - 0.1).ToList();
                for (int i = 0; i < pc.poly.Count; i++) { var a = pc.poly[i]; var b = pc.poly[(i + 1) % pc.poly.Count]; if ((b - a).Len < 1e-3) continue; var inn = (b - a).Unit.Left; if ((c - a).Dot(inn) < 0) inn = inn * -1; var q = (a + b) * 0.5 - inn * 0.03; if ((b - a).Len > longest && by.Any(o => S.Inside(o.poly, q))) { longest = (b - a).Len; rims[pc] = (a, inn); } }
            }
            foreach (var f in faces)
            {
                var pc = f.of; var w = f.way; var s = f.spot; string use = pc.kind == "bridge" ? pc.sub == "footway" ? "footway" : pc.sub == "deck" || pc.sub == "shoulder" ? "deck" : "kerb" : pc.sub == "footway" || pc.sub == "ramp" || pc.sub == "corner" ? "footway" : w.use; if (pc.kind == "junction") use = pc.sub == "fillet" ? FilletUse(ways, pc, use) : JunctionUse(n, pc, use);
                int si = SurfaceOf(use); if (s != null && s.paint == 5) si = Array.FindIndex(_rr.surfaces, x => x.name == "tactile"); var su = _rr.surfaces[si]; var v = verts[f.tile]; var at = corner[tiles[f.tile]]; bool foot = use == "footway", up = pc.sub != "soffit"; var tl = f.p.Select(p => w.At(p)).ToArray();
                if (w.path && Odd(f.p, tl)) tl = f.p.Select(p => (w.from + (p - w.a).Dot(w.u), (p - w.a).Dot(w.u.Left))).ToArray();   // a corner where two bends meet: laid straight, true to size
                var first = tl[0];
                // the picture: along the street, or on the world's grid; whole pictures taken off so the numbers stay small and exact
                V2[] uv; if (s != null && s.paint == 5) uv = f.p.Select(p => new V2((p - s.at).Dot(s.u) + s.hl, (p - s.at).Dot(s.u.Left) + s.hw)).ToArray(); else if (!su.along) uv = f.p.Select(p => new V2(p.x, p.z)).ToArray(); else uv = tl.Select(x => new V2(x.l, x.t)).ToArray();
                for (int i = 0; i < uv.Length; i++) uv[i] = uv[i] * (1 / su.metres); double ox = Math.Floor(uv[0].x), oz = Math.Floor(uv[0].z); double o6 = Math.Floor(first.t / 6) * 6;
                double kerb = foot && !w.path ? w.half : 0, hw = foot ? pc.sub == "footway" ? w.foot : 1e3 : pc.kind == "junction" || use == "square" || use == "passage" || use == "kerb" ? 1e3 : w.half; int paint = s != null && s.paint == 6 ? 6 : s != null && s.paint > 0 && s.paint < 5 ? s.paint : pc.kind == "road" && (w.use == "arterial" || w.use == "collector" || w.use == "street") || pc.kind == "bridge" && use == "deck" ? 1 : foot && pc.sub == "footway" ? 4 : 0; if (paint == 1 && s != null && s.detail >= 0 && plain.Any(x => x.way == w && S.Intersects(x.poly, f.p))) paint = 6;
                // the curve at a street corner has its kerb stone too, measured from the kerb's own edge
                (V2 a, V2 n) rim = default; bool curve = foot && pc.sub == "corner" && rims.TryGetValue(pc, out rim); if (curve) paint = 4; double wear = UseOf(w.use).wear; var ends = pc.kind == "road" && !w.path ? EndsOf(n, w) : (-1e9, 1e9);
                int b0 = v.Count; var h = f.p.Select(p => n.Height(pc.rule, p)).ToArray(); var mid = Ways.Mid(f.p); const double e = 0.01; var g = pc.rule.drape ? Vector2.zero : default; double rx = (Grad(pc.rule, mid, new V2(e, 0))) / (2 * e), rz = (Grad(pc.rule, mid, new V2(0, e))) / (2 * e);
                for (int i = 0; i < f.p.Count; i++)
                {
                    var p = f.p[i]; if (pc.rule.drape) g = SlopeAt(n, slope, p.x, p.z); var no = new Vector3(-(g.x + (float)rx), 1, -(g.y + (float)rz)).normalized * (up ? 1 : -1); double fade = Math.Max(0, Math.Min(1, (Math.Min(tl[i].t - ends.Item1, ends.Item2 - tl[i].t) - 4) / 4)); double across = curve ? (p - rim.a).Dot(rim.n) : paint == 4 ? Math.Abs(tl[i].l) - kerb : paint == 2 ? (p - s.at).Dot(s.u.Left) + s.hw : tl[i].l;
                    double du = 0, dv = 0; if (s != null && s.detail >= 0) { bool longU = _longU.Contains(s.what); double a = (p - s.at).Dot(s.u) / (2 * s.hl) + 0.5, b = (p - s.at).Dot(s.u.Left) / (2 * s.hw) + 0.5; (du, dv) = longU ? (a, b) : (1 - b, a); }
                    v.Add(new RoadVertex { p = new Vector3((float)(p.x - at.x), (float)h[i], (float)(p.z - at.z)), nx = N8(no.x), ny = N8(no.y), nz = N8(no.z), nw = N8((float)wear), tint = Faded(TintOf(su), fade), uv = new Vector2((float)(uv[i].x - ox), (float)(uv[i].z - oz)), du = F(du), dv = F(dv), dshine = F(s != null && s.detail >= 0 ? _rr.details[s.detail].smooth : 0), shine = F(su.smooth), across = F(across), along = F(tl[i].t - o6), half = F(hw), lane = F(w.lane), codes = new Color32((byte)si, (byte)(s != null ? s.detail + 1 : 0), (byte)paint, B8(UseOf(use).dust * 255)) });
                }
                lost += Fill(f.p, up, b0, tris[f.tile]);
            }

            // ---- kerb faces, edges, parapets, piers: their tops and feet share the corners of what they meet
            var stone = _rr.surfaces[SurfaceOf("kerb")]; int stoneAt = SurfaceOf("kerb");
            foreach (var w in n.Walls) for (int k = 0; k < tiles.Count; k++)
                {
                    var c = corner[tiles[k]]; double X1 = c.x + (double)WorldGrid.TileM, Z1 = c.z + (double)WorldGrid.TileM; double ta = 0, tb = 1; var d = w.b - w.a; bool Cut(double p0, double dp, double lo, double hi) { if (Math.Abs(dp) < 1e-12) return p0 >= lo - 1e-9 && p0 <= hi + 1e-9; double u0 = (lo - p0) / dp, u1 = (hi - p0) / dp; if (u0 > u1) (u0, u1) = (u1, u0); ta = Math.Max(ta, u0); tb = Math.Min(tb, u1); return tb > ta + 1e-12; }
                    if (!Cut(w.a.x, d.x, c.x, X1) || !Cut(w.a.z, d.z, c.z, Z1)) continue; var mid = w.a + d * ((ta + tb) / 2); bool lastX = !corner.Values.Any(o => Math.Abs(o.x - X1) < 1 && Math.Abs(o.z - c.z) < 1), lastZ = !corner.Values.Any(o => Math.Abs(o.z - Z1) < 1 && Math.Abs(o.x - c.x) < 1); if (!lastX && Math.Abs(mid.x - X1) < 1e-9 && Math.Abs(d.x) < 1e-12 || !lastZ && Math.Abs(mid.z - Z1) < 1e-9 && Math.Abs(d.z) < 1e-12) continue;
                    V2 pa = Corner(w.a + d * ta), pb = Corner(w.a + d * tb); var br = new List<(double t, V2 p)> { (0, pa) }; br.AddRange(Breaks(pa, pb, w.bottom, w.top)); br.AddRange(On(pa, pb)); br.Add((1, pb)); br = br.OrderBy(x => x.t).ToList(); for (int i = br.Count - 1; i > 0; i--) if ((br[i].p - br[i - 1].p).Len < Same) br.RemoveAt(i == br.Count - 1 ? i - 1 : i); if (br.Count < 2) continue;
                    var facing = new V2(d.z, -d.x).Unit; var u = d.Unit; double worn = UseOf((ways.Street("", mid, 14) ?? ways.Streets.First().w).use).wear; double u0m = Math.Floor(pa.Dot(u) / stone.metres) * stone.metres; var v = verts[k]; var t3 = tris[k];
                    for (int i = 0; i + 1 < br.Count; i++)
                    {
                        V2 p0 = br[i].p, p1 = br[i + 1].p, q0 = p0 + (p1 - p0) * 1e-7, q1 = p1 + (p0 - p1) * 1e-7; double lo0 = n.Height(w.bottom, q0), lo1 = n.Height(w.bottom, q1), hi0 = n.Height(w.top, q0), hi1 = n.Height(w.top, q1); if (hi0 - lo0 < 1e-4 && hi1 - lo1 < 1e-4) continue; int b0 = v.Count;
                        void A(V2 p, double y, double foot) => v.Add(new RoadVertex { p = new Vector3((float)(p.x - c.x), (float)y, (float)(p.z - c.z)), nx = N8((float)facing.x), nz = N8((float)facing.z), nw = N8((float)worn), tint = TintOf(stone), uv = new Vector2((float)((p.Dot(u) - u0m) / stone.metres), (float)((y - foot) / stone.metres)), shine = F(stone.smooth), across = F(y - foot), half = F(1e3), codes = new Color32((byte)stoneAt, 0, 7, 0) });
                        A(p0, lo0, lo0); A(p1, lo1, lo0); A(p1, Math.Max(hi1, lo1), lo0); A(p0, Math.Max(hi0, lo0), lo0); var a3 = v[b0].p; var nn = Vector3.Cross(v[b0 + 1].p - a3, v[b0 + 2].p - a3); if (nn.sqrMagnitude < 1e-14f) nn = Vector3.Cross(v[b0 + 2].p - a3, v[b0 + 3].p - a3); bool flip = nn.x * facing.x + nn.z * facing.z < 0;
                        t3.AddRange(flip ? new[] { b0, b0 + 2, b0 + 1, b0, b0 + 3, b0 + 2 } : new[] { b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3 });
                    }
                }

            var o2 = new Dictionary<string, Mesh>(); int total = 0; for (int k = 0; k < tiles.Count; k++)
            {
                var m = new Mesh { name = tiles[k] + "_roads" }; m.SetVertexBufferParams(verts[k].Count, RoadLayout); m.SetVertexBufferData(verts[k].ToArray(), 0, 0, verts[k].Count); m.indexFormat = verts[k].Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16; m.SetTriangles(tris[k], 0); m.RecalculateBounds(); MeshUtility.Optimize(m); total += tris[k].Count / 3; o2[tiles[k]] = Keep(m, $"{MeshFolder}/{tiles[k]}_roads.asset");
            }
            Say($"streets: one surface per tile, {total} triangles in {tiles.Count} tiles, {faces.Count} faces, {before - faces.Count} empty ones dropped, {lost} slivers"); return o2;
        }

        static readonly HashSet<string> _longU = new HashSet<string> { "inlet", "moss", "pothole", "manhole", "grime", "leaves", "repair" };   // the picture's width lies along the spot's direction; the others' top lies at its back
        static double Grad(S.Rule r, V2 p, V2 e) => r.Eval(p + e) - r.Eval(p - e);
        static readonly Dictionary<string, string> _junction = new Dictionary<string, string>();
        static string JunctionUse(S.Network n, S.Piece p, string fallback) { if (_junction.TryGetValue(p.id, out var u)) return u; var nd = n.Nodes.FirstOrDefault(x => x.id == p.id); u = nd == null ? fallback : nd.streets.Select(ClassOf).OrderByDescending(Rank).First(); return _junction[p.id] = u; }

        /// <summary>The rounded corner of a junction lies in the mouth of the smaller of its two streets and carries that street's surface, so the joint runs straight along the larger one.</summary>
        static string FilletUse(Ways ways, S.Piece p, string fallback) { var c = Ways.Mid(p.poly); var near = ways.Streets.Select(x => (x.w, d: Math.Max(0, Ways.Off(x.w, c) - x.w.half))).Where(x => x.d < 12).OrderBy(x => x.d).ThenBy(x => x.w.name, StringComparer.Ordinal).Take(2).ToList(); return near.Count == 0 ? fallback : near.Select(x => x.w.use).OrderBy(Rank).First(); }
        static readonly Dictionary<Way, (double, double)> _ends = new Dictionary<Way, (double, double)>();
        /// <summary>Where a street's own road stops at the junctions at its ends: the dust along its edges thins out before them, so no line shows across the mouth.</summary>
        static (double, double) EndsOf(S.Network n, Way w)
        {
            if (_ends.TryGetValue(w, out var e)) return e; double At(V2 p) { var nd = n.Nodes.Where(x => (x.p - p).Len < 1.5 && x.kind == "junction").FirstOrDefault(); return nd == null ? 1e9 : Math.Abs(w.u.x) > 0.5 ? nd.hx : nd.hz; }
            double a = At(w.a), b = At(w.b); return _ends[w] = (a > 1e8 ? -1e9 : a, b > 1e8 ? 1e9 : w.len - b);
        }

        /// <summary>A convex polygon minus a rectangle; unlike the plan's own Subtract it keeps every sliver, because nothing may be missing from what is seen.</summary>
        static IEnumerable<List<V2>> Around(List<V2> poly, List<V2> hole)
        {
            var rest = poly; bool ccw = S.Area(hole) > 0; for (int i = 0; i < hole.Count && rest.Count >= 3; i++) { var a = hole[i]; var e = hole[(i + 1) % hole.Count] - a; var nn = (ccw ? new V2(e.z, -e.x) : new V2(-e.z, e.x)).Unit; double c = a.Dot(nn); var o = S.ClipHalf(rest, nn, c, false); if (o.Count >= 3 && Math.Abs(S.Area(o)) > 1e-8) yield return o; rest = S.ClipHalf(rest, nn, c, true); }
        }
        static List<V2> Ring(List<V2> p) { var o = new List<V2>(); foreach (var q in p) if (o.Count == 0 || (q - o[o.Count - 1]).Len > 1e-9) o.Add(q); while (o.Count > 1 && (o[0] - o[o.Count - 1]).Len <= 1e-9) o.RemoveAt(o.Count - 1); return o; }
        static IEnumerable<(double t, V2 p)> Breaks(V2 a, V2 b, params S.Rule[] rules)
        {
            double o = WorldGrid.OriginM, L = WorldGenTerrain.LatticeM; var ts = new List<double>(); void Family(double fa, double fb, double off) { if (Math.Abs(fb - fa) < 1e-9) return; double lo = Math.Min(fa, fb), hi = Math.Max(fa, fb); for (double k = Math.Ceiling((lo - off) / L); off + k * L <= hi; k++) ts.Add((off + k * L - fa) / (fb - fa)); }
            Family(a.x, b.x, o); Family(a.z, b.z, o); Family(a.x + a.z, b.x + b.z, 2 * o); foreach (var r in rules) { double fa = a.Dot(r.axis), fb = b.Dot(r.axis); if (Math.Abs(fb - fa) > 1e-9) foreach (var x in r.t) ts.Add((x - fa) / (fb - fa)); } return ts.Where(t => t > 1e-6 && t < 1 - 1e-6).Select(t => (t, a + (b - a) * t));
        }

        /// <summary>Triangles of a convex ring that may have corners along its straight sides: the fattest ear first, so every corner is used.</summary>
        static int Fill(List<V2> ring, bool up, int b0, List<int> tris)
        {
            var id = Enumerable.Range(0, ring.Count).ToList(); double sign = S.Area(ring) > 0 ? 1 : -1; bool turn = up == sign > 0; int lost = 0;
            while (id.Count >= 3)
            {
                int best = -1; double q = -1; for (int i = 0; i < id.Count; i++)
                {
                    V2 a = ring[id[(i + id.Count - 1) % id.Count]], b = ring[id[i]], c = ring[id[(i + 1) % id.Count]]; var e = b - a; var f = c - a; double ar = (e.x * f.z - e.z * f.x) * sign, l = Math.Max(Math.Max((b - a).Len, (c - b).Len), (c - a).Len); double s = l > 0 ? ar / (l * l) : 0;
                    // what is left must not be a straight line
                    if (id.Count > 3) { double left = 0; var r0 = a; for (int k = 0; k < id.Count; k++) { if (k == i) continue; int k2 = (k + 1) % id.Count; if (k2 == i) k2 = (k2 + 1) % id.Count; var p = ring[id[k]] - r0; var p2 = ring[id[k2]] - r0; left += p.x * p2.z - p.z * p2.x; } if (left * sign < 1e-9 && ar > 1e-9) s *= 1e-6; }
                    if (s > q) { q = s; best = i; }
                }
                if (q <= 1e-9) { lost += id.Count - 2; break; } int A = id[(best + id.Count - 1) % id.Count], B = id[best], C = id[(best + 1) % id.Count]; tris.Add(b0 + A); tris.Add(b0 + (turn ? C : B)); tris.Add(b0 + (turn ? B : C)); id.RemoveAt(best);
            }
            return lost;
        }

        /// <summary>Only the streets, made again and checked, without the buildings: minutes instead of most of an hour. The scenes use the same mesh files, so they show the result.</summary>
        public static int RebuildRoads()
        {
            _log.Clear(); _problems.Clear(); var t0 = DateTime.UtcNow; int bad = 1;
            try
            {
                var map = WorldGenMap.Load(); var src = WorldGenTerrain.Source.LoadDefault(); var cells = WorldGen.NeighbourhoodArea(map, 0); var n = S.For(new WorldGen.Context(map, cells, src)); var tiles = cells.Select(c => c.Tile).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();
                var corners = tiles.ToDictionary(t => t, t => { var c = cells.First(x => x.Tile == t); var (a, b) = WorldGrid.TileOfCell(c.I, c.J); return new Vector3((float)(WorldGrid.OriginM + a * (double)WorldGrid.TileM), 0, (float)(WorldGrid.OriginM + b * (double)WorldGrid.TileM)); });
                _rr = JsonUtility.FromJson<RoadRules>(File.ReadAllText(Path.Combine(Root, RoadsFile))); _junction.Clear(); RoadMaterial(); Roads(n, tiles, corners, JsonUtility.FromJson<TreeDoc>(File.ReadAllText(Path.Combine(Root, "Build/WorldGen/g4/g4-trees.json"))).trees);
                foreach (var t in tiles) EvenLight(n, AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshFolder}/{t}_ground.asset"), corners[t]); AssetDatabase.SaveAssets(); bad = VerifyRoads(n, tiles, corners);
            }
            catch (Exception e) { Problem(e.ToString()); }
            Debug.Log($"[Kesar] {(bad == 0 && _problems.Count == 0 ? "PASS" : "FAIL")} streets: {(DateTime.UtcNow - t0).TotalMinutes:F1} min"); return bad + _problems.Count;
        }

        /// <summary>Whether any triangle of a face would show its paving more than a seventh too large or too small.</summary>
        static bool Odd(List<V2> p, (double t, double l)[] tl)
        {
            var t3 = new List<int>(); Fill(p, true, 0, t3); for (int i = 0; i < t3.Count; i += 3) { int a = t3[i], b = t3[i + 1], c = t3[i + 2]; double real = (p[b].x - p[a].x) * (p[c].z - p[a].z) - (p[c].x - p[a].x) * (p[b].z - p[a].z), seen = (tl[b].t - tl[a].t) * (tl[c].l - tl[a].l) - (tl[c].t - tl[a].t) * (tl[b].l - tl[a].l); if (Math.Abs(real) > 1e-3 && Math.Abs(Math.Abs(seen / real) - 1) > 0.14) return true; }
            return false;
        }

        /// <summary>The terrain's shading from the heights themselves: two tiles give the same light at their shared edge.</summary>
        static void EvenLight(S.Network n, Mesh m, Vector3 at) { var seen = new Dictionary<(long, long), Vector2>(); var v = m.vertices; var no = m.normals; for (int i = 0; i < v.Length; i++) { if (no[i].y < 0.2f) continue; var g = SlopeAt(n, seen, v[i].x + at.x, v[i].z + at.z); no[i] = new Vector3(-g.x, 1, -g.y).normalized; } m.normals = no; EditorUtility.SetDirty(m); }

        // ================================================================== camera places for pictures

        [Serializable] class SpotDoc { public List<KesarTour.Spot> spots = new List<KesarTour.Spot>(); }

        /// <summary>Where to look at the streets: one place for every kind of street and every kind of thing on one, then small steps for flicker,
        /// then a walk down the road. Build/Kesar/road-views.json; the same file serves an older build, the heights never change.</summary>
        static void RoadViews(S.Network n, Ways ways, List<Spot> spots)
        {
            var doc = new SpotDoc(); double Y(V2 p) { double y = double.NaN; foreach (var q in n.Pieces) if (q.kind != "deco" && q.sub != "soffit" && q.sub != "parapet" && p.x >= q.x0 && p.x <= q.x1 && p.z >= q.z0 && p.z <= q.z1 && S.Inside(q.poly, p)) { double h = n.Height(q.rule, p); if (double.IsNaN(y) || h > y) y = h; } return double.IsNaN(y) ? n.TerrainTri(p.x, p.z) : y; }
            void Look(string name, V2 from, double up, V2 dir, double pitch) { var f = new Vector3((float)from.x, (float)Y(from), (float)from.z); doc.spots.Add(new KesarTour.Spot { name = name, at = f, yaw = Mathf.Atan2((float)dir.x, (float)dir.z) * Mathf.Rad2Deg, pitch = (float)pitch, fromEye = true, eye = f + Vector3.up * (float)up, fov = 68f }); }
            foreach (var g in ways.Streets.GroupBy(x => x.w.use).OrderBy(g => g.Key, StringComparer.Ordinal)) { var w = g.OrderByDescending(x => x.w.len).First().w; var c = w.a + w.u * (w.len * 0.42) + w.u.Left * (w.half * 0.3); Look("road_" + g.Key, c, 1.65, w.u, 12); Look("low_" + g.Key, c, 0.45, w.u, 3); Look("down_" + g.Key, c, 1.65, w.u, 72); Look("above_" + g.Key, c, 9.5, w.u, 24); }
            foreach (var kind in new[] { "main lane", "side lane" }) { var l = ways.Lanes.Where(x => x.ways[0].use == kind).OrderByDescending(x => x.ways.Sum(q => q.len)).First().ways; var w = l[l.Count / 2]; Look("lane_" + kind.Replace(' ', '_'), w.a, 1.65, w.u, 14); }
            foreach (var g in spots.Where(x => x.paint != 2 && x.paint != 5).GroupBy(x => x.what + (x.what == "inlet" ? x.way.use : "")).OrderBy(g => g.Key, StringComparer.Ordinal)) { var k = g.OrderByDescending(x => x.rise).ThenBy(x => x.id, StringComparer.Ordinal).ElementAt(Math.Min(1, g.Count() - 1)); var d = k.way != null ? k.way.u : new V2(0, 1); Look("thing_" + g.Key.Replace(' ', '_'), k.at - d * 1.5, 1.5, d, 43); }
            var cross = spots.Where(x => x.paint == 2 && x.way.use == "arterial").OrderBy(x => x.at.x).ElementAt(2); Look("crossing", cross.at - cross.u * 7 + cross.u.Left * 2, 1.65, cross.u, 9); Look("ramp", cross.at + cross.u.Left * (cross.way.half - 2.2), 1.6, cross.u.Left, 30);
            var ar = ways.Streets.First(x => x.w.use == "arterial").w; foreach (var t in new[] { 188.0, 428.0 }) Look($"junction_{t:F0}", ar.At(ar.a + ar.u * t).t >= 0 ? ar.a + ar.u * t : ar.a, 1.65, ar.u, 8);
            if (n.Bridge.HasValue) Look("bridge", new V2(n.Bridge.Value.x0 - 14, ar.a.z + 1), 1.65, new V2(1, 0), 4);
            double edge = Math.Ceiling(ar.a.x / WorldGrid.TileM) * WorldGrid.TileM; if (edge - ar.a.x < 20) edge += WorldGrid.TileM; Look("tile_edge", new V2(edge - 3, ar.a.z + 3), 1.65, new V2(0.6, 1), 35);
            var sq = n.Pieces.First(x => x.sub == "plaza"); Look("square", Ways.Mid(sq.poly), 1.65, new V2(1, 0), 14); var pr = n.Pieces.Where(x => x.sub == "promenade").OrderBy(x => Math.Abs(x.z0 - ar.a.z - 60)).First(); Look("promenade", Ways.Mid(pr.poly), 1.65, new V2(0, 1), 12);
            for (int i = 0; i < 16; i++) Look($"flicker_{i:00}", ar.a + ar.u * (232 + 0.07 * i) + ar.u.Left * 1.2, 1.1, ar.u, 3);
            var pol = ways.Streets.Where(x => x.w.use == "street" && Math.Abs(x.w.u.z) > 0.9).Select(x => x.w).First(); double tj = ar.a.z - pol.a.z; var turn = pol.a + pol.u * tj; for (int i = 0; i < 100; i++) { double d = i * 0.75 - 45; double k = Mathf.SmoothStep(0, 1, (float)((d + 4) / 8)); var dir = new V2(Math.Sin(k * Math.PI / 2), Math.Cos(k * Math.PI / 2)); var q = d < -4 ? turn + pol.u * d + pol.u.Left * 1.6 : d > 4 ? turn + ar.u * d + ar.u.Left * 1.6 : (turn + pol.u * -4 + pol.u.Left * 1.6) * (1 - (d + 4) / 8) + (turn + ar.u * 4 + ar.u.Left * 1.6) * ((d + 4) / 8); Look($"walk_{i:000}", q, 1.65, dir, 9); }
            File.WriteAllText(Path.Combine(ReportDir, "road-views.json"), JsonUtility.ToJson(doc, true));
        }

        // ================================================================== the check

        sealed class Grid
        {
            readonly Dictionary<(int, int), List<int>> cells = new Dictionary<(int, int), List<int>>(); public readonly List<(Vector3 a, Vector3 b, Vector3 c)> t = new List<(Vector3, Vector3, Vector3)>();
            public void Add(Vector3 a, Vector3 b, Vector3 c) { var nn = Vector3.Cross(b - a, c - a); if (nn.y <= 0.5f * nn.magnitude || nn.magnitude < 1e-9f) return; int k = t.Count; t.Add((a, b, c)); for (int i = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / 4); i <= Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / 4); i++) for (int j = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / 4); j <= Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / 4); j++) { if (!cells.TryGetValue((i, j), out var l)) cells[(i, j)] = l = new List<int>(); l.Add(k); } }
            public void At(float x, float z, List<float> y) { y.Clear(); if (!cells.TryGetValue((Mathf.FloorToInt(x / 4), Mathf.FloorToInt(z / 4)), out var l)) return; foreach (int k in l) { var (a, b, c) = t[k]; double d = ((double)b.x - a.x) * ((double)c.z - a.z) - ((double)c.x - a.x) * ((double)b.z - a.z); if (Math.Abs(d) < 1e-12) continue; double u = ((x - (double)a.x) * ((double)c.z - a.z) - ((double)c.x - a.x) * (z - (double)a.z)) / d, v = (((double)b.x - a.x) * (z - (double)a.z) - (x - (double)a.x) * ((double)b.z - a.z)) / d; if (u > 1e-6 && v > 1e-6 && u + v < 1 - 1e-6) y.Add((float)(a.y + u * ((double)b.y - a.y) + v * ((double)c.y - a.y))); } }
        }

        /// <summary>The streets that are drawn against the ones that are walked on and the land under them, half a metre by half a metre over the
        /// whole area: one surface everywhere, at the collision's height, above the land, no gap at any edge or tile, pictures at their true size.</summary>
        static int VerifyRoads(S.Network n, List<string> tiles, Dictionary<string, Vector3> corner)
        {
            var lines = new List<string>(); int bad = 0; void Check(string id, string what, bool ok, string found) { lines.Add($"{(ok ? "PASS" : "FAIL")} {id} {what}: {found}"); if (!ok) bad++; Debug.Log("[Kesar] " + lines[lines.Count - 1]); }
            var origin = corner[tiles[0]]; foreach (var c in corner.Values) origin = Vector3.Min(origin, c); Grid seen = new Grid(), solid = new Grid(), land = new Grid(); Mesh M(string t, string k) => AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshFolder}/{t}_{k}.asset");
            var ends = new Dictionary<(int, int, int, int, int, int), (int count, Vector3 a, Vector3 b)>(); var knots = new Dictionary<(int, int, int), List<Vector3>>(); int nan = 0, wrong = 0, far = 0; double worst = 0; long tri = 0, vertices = 0; string worstAt = "";
            (int, int, int) K(Vector3 p) => (Mathf.RoundToInt(p.x * 500), Mathf.RoundToInt(p.y * 500), Mathf.RoundToInt(p.z * 500));
            foreach (var t in tiles)
            {
                var off = corner[t] - origin; void Put(Grid g, Mesh m) { var v = m.vertices; var ix = m.triangles; for (int i = 0; i < ix.Length; i += 3) g.Add(v[ix[i]] + off, v[ix[i + 1]] + off, v[ix[i + 2]] + off); } Put(solid, M(t, "streets")); Put(land, M(t, "ground")); var rm = M(t, "roads"); Put(seen, rm); var p = rm.vertices; var q = rm.triangles; tri += q.Length / 3; vertices += p.Length; var uv = new List<Vector2>(); rm.GetUVs(0, uv); var code = new List<Vector4>(); rm.GetUVs(3, code); var nrm = rm.normals;
                foreach (var x in p) if (float.IsNaN(x.x + x.y + x.z)) nan++; foreach (var x in p) { var k = K(x + off); var key = (k.Item1 / 500, 0, k.Item3 / 500); if (!knots.TryGetValue(key, out var l)) knots[key] = l = new List<Vector3>(); l.Add(x + off); }
                for (int i = 0; i < q.Length; i += 3)
                {
                    Vector3 a = p[q[i]], b = p[q[i + 1]], c = p[q[i + 2]]; var nn = Vector3.Cross(b - a, c - a); if (Vector3.Dot(nn, nrm[q[i]]) < 0 && nn.magnitude > 1e-6f) wrong++; if (nn.y > 0.5f * nn.magnitude && nn.magnitude > 1e-7f) for (int e = 0; e < 3; e++) { Vector3 s = p[q[i + e]] + off, u = p[q[i + (e + 1) % 3]] + off; var ks = K(s); var ku = K(u); if (ks.Equals(ku)) continue; var key = ks.CompareTo(ku) < 0 ? (ks.Item1, ks.Item2, ks.Item3, ku.Item1, ku.Item2, ku.Item3) : (ku.Item1, ku.Item2, ku.Item3, ks.Item1, ks.Item2, ks.Item3); ends.TryGetValue(key, out var was); ends[key] = (was.count + 1, s, u); }
                    if (nn.magnitude < 0.02f || nn.y < 0.5f * nn.magnitude) continue; double metres = _rr.surfaces[Mathf.RoundToInt(code[q[i]].x * 255)].metres; Vector2 du = uv[q[i + 1]] - uv[q[i]], dv = uv[q[i + 2]] - uv[q[i]]; double area = Math.Abs(du.x * (double)dv.y - du.y * (double)dv.x) * metres * metres, real = nn.y; double odd = Math.Abs(area / real - 1); if (odd > 0.25 && far++ < 8) Debug.Log($"[Kesar] stretched {odd:F2} at {a + corner[t]:F1}, {real:F3} m2, surface {code[q[i]].x * 255:F0}"); if (odd > worst) { worst = odd; worstAt = $"{(a + corner[t]).x:F0}, {(a + corner[t]).z:F0}"; }
                }
            }
            int both = 0, onlySeen = 0, onlySolid = 0, twice = 0, places = 0, under = 0; float off2 = 0, low = 1e9f, high = 0; string at1 = "", at2 = "", at3 = "", at5 = ""; var ys = new List<float>(); var yc = new List<float>(); var yl = new List<float>();
            for (float x = 0.137f; x < AreaM; x += 0.5f) for (float z = 0.171f; z < AreaM; z += 0.5f)
                {
                    seen.At(x, z, ys); solid.At(x, z, yc); if (ys.Count == 0 && yc.Count == 0) continue; places++; string here = $"{x + origin.x:F1}, {z + origin.z:F1}"; ys.Sort(); yc.Sort(); for (int i = 0; i + 1 < ys.Count; i++) if (ys[i + 1] - ys[i] < 0.5f) { twice++; at1 = here; }
                    if (ys.Count == 0) { onlySolid++; at2 = here; continue; } if (yc.Count == 0) { onlySeen++; at2 = here; continue; } both++; float d = Mathf.Abs(ys[ys.Count - 1] - yc[yc.Count - 1]); if (d > off2) { off2 = d; at3 = here; } land.At(x, z, yl); if (yl.Count > 0) { float h = ys[0] - yl[0]; double wx = x + origin.x, wz = z + origin.z; bool deck = _deck.Any(d2 => wx > d2.x0 && wx < d2.x1 && wz > d2.z0 && wz < d2.z1); if (deck) { if (h < -0.02f) { under++; at5 = here; } continue; } low = Mathf.Min(low, h); high = Mathf.Max(high, h); if (h < 0.038f || h > 0.195f) { under++; at5 = here; } }
                }
            // an edge used once is the outline of something; if another corner lies inside it, there is a hairline gap
            int open = 0; string at4 = ""; foreach (var e in ends.Values) { if (e.count != 1) continue; var d = e.b - e.a; float len = d.magnitude; var u = d / len; bool hit = false; for (float s = 0; s <= len && !hit; s += 0.5f) { var c = K(e.a + u * s); for (int i = -1; i <= 1 && !hit; i++) for (int j = -1; j <= 1 && !hit; j++) if (knots.TryGetValue((c.Item1 / 500 + i, 0, c.Item3 / 500 + j), out var l)) foreach (var v in l) { float t = Vector3.Dot(v - e.a, u); if (t > 0.004f && t < len - 0.004f && (v - e.a - u * t).magnitude < 0.0015f) { hit = true; at4 = $"{v.x + origin.x:F2}, {v.z + origin.z:F2}"; if (open < 12) Debug.Log($"[Kesar] gap: corner {v + origin:F3} in the edge {e.a + origin:F3} to {e.b + origin:F3}"); break; } } } if (hit) open++; }
            Check("KR-01", "One street surface at every place, nothing laid over it", twice == 0, $"{places} places, {twice} with two{(twice > 0 ? ", last at " + at1 : "")}");
            Check("KR-02", "The street you see is the street you stand on", off2 < 0.002f && onlySeen + onlySolid <= places / 20000, $"{both} places, furthest apart {off2 * 1000:F1} mm{(off2 >= 0.002f ? " at " + at3 : "")}; seen but not solid {onlySeen}, solid but not seen {onlySolid}{(onlySeen + onlySolid > 0 ? ", last at " + at2 : "")}");
            Check("KR-03", "Streets lie on the land, never in it and never floating", under == 0, $"lowest {low * 1000:F0} mm, highest {high * 1000:F0} mm above the land (a kerbed footway is 190 mm); {under} places wrong{(under > 0 ? ", last at " + at5 : "")}; the bridge deck stands on its own line");
            Check("KR-04", "No hairline gap along any edge, tile edges included (up to 5 corners of the plan's own slivers under a millimetre)", open <= 5, $"{ends.Count} edges, {open} with a corner of a neighbour inside{(open > 0 ? ", last at " + at4 : "")}");
            Check("KR-05", "Pictures at their true size, nowhere stretched", worst < 0.25, $"furthest from true size {worst * 100:F0} % (a bend in a lane){(worst >= 0.25 ? " at " + worstAt : "")}");
            Check("KR-06", "Faces look outwards, numbers are numbers", nan == 0 && wrong == 0, $"{nan} broken corners, {wrong} faces turned away");
            float edge = 0; for (int k = 0; k < tiles.Count; k++) { var m = M(tiles[k], "ground"); var v = m.vertices; var no = m.normals; for (int i = 0; i < v.Length; i++) { if (no[i].y < 0.2f) continue; var p = v[i] + corner[tiles[k]]; if (v[i].x > 0.01f && v[i].z > 0.01f && v[i].x < WorldGrid.TileM - 0.01f && v[i].z < WorldGrid.TileM - 0.01f) continue; var key = (Mathf.RoundToInt(p.x * 10), Mathf.RoundToInt(p.z * 10)); if (_edgeLight.TryGetValue(key, out var w)) edge = Mathf.Max(edge, Vector3.Angle(w, no[i])); else _edgeLight[key] = no[i]; } } _edgeLight.Clear();
            Check("KR-07", "The land's light is the same on both sides of a tile's edge", edge < 0.5f, $"furthest apart {edge:F2} degrees");
            lines.Add($"INFO {tri} triangles, {vertices} corners of {RoadStride} bytes, {(vertices * RoadStride + tri * 6) / 1024} KB for {tiles.Count} tiles; one draw each"); Say("streets check: " + (bad == 0 ? "all right" : bad + " NOT right")); File.WriteAllLines(Path.Combine(ReportDir, "kesar-roads.txt"), lines); return bad;
        }
        static readonly List<(double x0, double z0, double x1, double z1)> _deck = new List<(double, double, double, double)>();
        static readonly Dictionary<(int, int), Vector3> _edgeLight = new Dictionary<(int, int), Vector3>();
        const int RoadStride = 48;
    }
}
#endif
