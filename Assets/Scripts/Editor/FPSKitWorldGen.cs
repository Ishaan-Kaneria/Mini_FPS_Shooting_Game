#if UNITY_EDITOR
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G1 generation framework (WORLD_ARCHITECTURE.md "Incremental, parallel generation"; Docs/G1_PLAN.md).
    ///
    /// The rule everything follows: <b>a cell stage's output is a pure function of (stage version, its input bytes,
    /// the outputs of its upstream stages for that cell)</b>. Its input hash is recorded in a manifest (one JSON file
    /// per 1,024 m storage region); a cell stage is regenerated only when that hash changes or its output file is
    /// missing or damaged. Hence:
    /// <list type="bullet">
    /// <item>reproducible: identical inputs give identical bytes, for any worker count or order;</item>
    /// <item>incremental and local: an edit regenerates only the cells whose inputs it changed, then what reads them;</item>
    /// <item>resumable: the manifest is the checkpoint (written atomically after every cell); a killed run resumes;</item>
    /// <item>safe: output is published per region only after validation (every frozen id present, nothing occupied
    /// deleted, ids unique); a failure keeps the previous published output whole.</item>
    /// </list>
    /// Workers run plain C# (no Unity API) on threads; the main thread writes files and the manifest. Stages in G1 are
    /// deliberately light (G1 proves the framework; G2-G4 add terrain, roads, buildings): <c>height</c> (flat ground
    /// at the neighbourhood's level, 8 m samples), <c>surface</c> (ground colour by district and street), <c>massing</c>
    /// (every slot as a block of its design's height, or a placeholder slab and post when reserved, WORLD-004).
    /// </summary>
    public static partial class WorldGen
    {
        // ================================================================== stages

        public interface IStage
        {
            string Id { get; }
            int Version { get; }
            string[] Upstream { get; }
            /// <summary>Canonical bytes of every map input this cell stage reads (not the upstream outputs: the framework adds those).</summary>
            byte[] Inputs(Context ctx, Cell c);
            /// <summary>The output bytes; pure, thread-safe. <paramref name="upstream"/> returns an upstream stage's output for this cell.</summary>
            byte[] Generate(Context ctx, Cell c, Func<string, byte[]> upstream);
        }

        public readonly struct Cell : IEquatable<Cell>
        {
            public readonly int I, J;
            public Cell(int i, int j) { I = i; J = j; }
            public string Name => WorldGrid.CellName(I, J);
            public string Region { get { var (ri, rj) = WorldGrid.RegionOfCell(I, J); return WorldGrid.RegionName(ri, rj); } }
            public string Tile { get { var (ti, tj) = WorldGrid.TileOfCell(I, J); return WorldGrid.TileName(ti, tj); } }
            public (double x0, double z0, double x1, double z1) Bounds
            { get { var (x, z) = WorldGrid.CellMin(I, J); return (x, z, x + WorldGrid.CellM, z + WorldGrid.CellM); } }
            public bool Equals(Cell o) => I == o.I && J == o.J;
            public override bool Equals(object o) => o is Cell c && Equals(c);
            public override int GetHashCode() => I * 7919 + J;
            public override string ToString() => Name;
        }

        /// <summary>The map plus a per-cell index of what touches each cell (built once per run, read-only after).</summary>
        public sealed class Context
        {
            public readonly WorldGenMap.Map Map;
            /// <summary>G2 terrain source (the approved M4 heights, river and ghats; read-only, thread-safe).</summary>
            public readonly WorldGenTerrain.Source Terrain;
            public readonly Dictionary<Cell, List<WorldGenMap.Slot>> SlotsByCell = new Dictionary<Cell, List<WorldGenMap.Slot>>();
            public readonly Dictionary<Cell, List<WorldGenMap.District>> DistrictsByCell = new Dictionary<Cell, List<WorldGenMap.District>>();
            public readonly Dictionary<Cell, List<WorldGenMap.Road>> StreetsByCell = new Dictionary<Cell, List<WorldGenMap.Road>>();

            public Context(WorldGenMap.Map map, IEnumerable<Cell> cells, WorldGenTerrain.Source terrain = null)
            {
                Map = map;
                Terrain = terrain ?? WorldGenTerrain.Source.LoadDefault();
                foreach (var c in cells)
                {
                    var (x0, z0, x1, z1) = c.Bounds;
                    SlotsByCell[c] = map.slots.Where(s => WorldGrid.Index(s.cx, WorldGrid.CellM) == c.I && WorldGrid.Index(s.cz, WorldGrid.CellM) == c.J)
                                              .OrderBy(s => s.id, StringComparer.Ordinal).ToList();
                    // map order is kept: a later district has priority where two overlap (as in the M4 plan)
                    DistrictsByCell[c] = map.districts.Where(d => WorldGenMap.TouchesRect(d.poly, true, x0, z0, x1, z1)).ToList();
                    StreetsByCell[c] = map.roads.Where(r => r.poly != null && r.poly.Length >= 6 && WorldGenMap.TouchesRect(r.poly, true, x0, z0, x1, z1))
                                                .OrderBy(r => r.id, StringComparer.Ordinal).ToList();
                }
            }

            public List<WorldGenMap.Slot> Slots(Cell c) => SlotsByCell.TryGetValue(c, out var l) ? l : new List<WorldGenMap.Slot>();
            public List<WorldGenMap.District> Districts(Cell c) => DistrictsByCell.TryGetValue(c, out var l) ? l : new List<WorldGenMap.District>();
            public List<WorldGenMap.Road> Streets(Cell c) => StreetsByCell.TryGetValue(c, out var l) ? l : new List<WorldGenMap.Road>();
        }

        /// <summary>Canonical little-endian byte writer for inputs and outputs (doubles by their bits, strings UTF-8 with length).</summary>
        public sealed class Bytes
        {
            readonly MemoryStream _m = new MemoryStream();
            readonly BinaryWriter _w;
            public Bytes() { _w = new BinaryWriter(_m, Encoding.UTF8); }
            public Bytes S(string s) { _w.Write(s ?? ""); return this; }
            public Bytes I(int v) { _w.Write(v); return this; }
            public Bytes F(float v) { _w.Write(v); return this; }
            public Bytes D(double v) { _w.Write(v); return this; }
            public Bytes B(bool v) { _w.Write(v); return this; }
            public Bytes U8(byte v) { _w.Write(v); return this; }
            public Bytes Ds(double[] a) { a = a ?? Array.Empty<double>(); _w.Write(a.Length); foreach (var v in a) _w.Write(v); return this; }
            public Bytes Ss(string[] a) { a = a ?? Array.Empty<string>(); _w.Write(a.Length); foreach (var v in a) _w.Write(v ?? ""); return this; }
            public byte[] Done() { _w.Flush(); return _m.ToArray(); }
        }

        public static string Sha(byte[] b) { using (var h = SHA256.Create()) return Hex(h.ComputeHash(b)); }
        static string Hex(byte[] b) { var sb = new StringBuilder(b.Length * 2); foreach (var x in b) sb.Append(x.ToString("x2")); return sb.ToString(); }

        /// <summary>The stages, in dependency order (G2: the terrain replaces G1's flat ground; water added).</summary>
        public static IStage[] Stages => new IStage[] { new HeightStage(), new SurfaceStage(), new WaterStage(), new MassingStage(),
                                                        new WorldGenStreets.StreetsStage(), new WorldGenStreets.StreetDecoStage(),     // G3a
                                                        new WorldGenPlacements.PlacementsStage(), new WorldGenPlacements.PlinthsStage() };   // G3b

        /// <summary>G2 terrain heights: 17 x 17 samples at 8 m from <see cref="WorldGenTerrain.Source.HeightAt"/> (the
        /// approved M4 ground, river channel, banks and ghats refined to 8 m). Each sample is a pure function of its
        /// basin position, so two cells compute identical values on their shared edge: seams are exact by construction.
        /// Inputs are only the source data that can reach this cell (localised regeneration).</summary>
        public sealed class HeightStage : IStage
        {
            public const int N = 17;
            public string Id => "height";
            public int Version => 2;
            public string[] Upstream => Array.Empty<string>();
            public byte[] Inputs(Context ctx, Cell c)
            {
                var (x0, z0, x1, z1) = c.Bounds;
                var b = new Bytes();
                ctx.Terrain.AppendInputs(b, x0, z0, x1, z1);
                return b.Done();
            }
            public byte[] Generate(Context ctx, Cell c, Func<string, byte[]> up)
            {
                var (x0, z0, _, _) = c.Bounds;
                double step = WorldGrid.CellM / (double)(N - 1);
                var b = new Bytes().S("height").I(2).I(c.I).I(c.J).I(N);
                for (int j = 0; j < N; j++)
                    for (int i = 0; i < N; i++)
                        b.F((float)ctx.Terrain.HeightAt(x0 + i * step, z0 + j * step));
                return b.Done();
            }

            /// <summary>The 17 x 17 heights of a height output, row by row (z, then x).</summary>
            public static float[] Read(byte[] heightOut)
            {
                using (var r = new BinaryReader(new MemoryStream(heightOut)))
                {
                    r.ReadString(); r.ReadInt32(); r.ReadInt32(); r.ReadInt32();
                    int n = r.ReadInt32();
                    var h = new float[n * n];
                    for (int k = 0; k < h.Length; k++) h[k] = r.ReadSingle();
                    return h;
                }
            }

            public static float Sample(byte[] heightOut, Cell c, double x, double z)
            {
                using (var r = new BinaryReader(new MemoryStream(heightOut)))
                {
                    r.ReadString(); r.ReadInt32(); r.ReadInt32(); r.ReadInt32();
                    int n = r.ReadInt32();
                    var h = new float[n * n];
                    for (int k = 0; k < h.Length; k++) h[k] = r.ReadSingle();
                    var (x0, z0, _, _) = c.Bounds;
                    double u = Math.Max(0, Math.Min(n - 1.0001, (x - x0) / (WorldGrid.CellM / (double)(n - 1))));
                    double v = Math.Max(0, Math.Min(n - 1.0001, (z - z0) / (WorldGrid.CellM / (double)(n - 1))));
                    int i = (int)u, j = (int)v;
                    double fu = u - i, fv = v - j;
                    double a = h[j * n + i] * (1 - fu) + h[j * n + i + 1] * fu, b2 = h[(j + 1) * n + i] * (1 - fu) + h[(j + 1) * n + i + 1] * fu;
                    return (float)(a * (1 - fv) + b2 * fv);
                }
            }
        }

        /// <summary>The ground mesh of a cell at 8 m (17 x 17 vertices on the height samples), coloured per vertex: the
        /// district under it (later districts win), darker on a street, stone on a ghat, mud below the water line.
        /// This is the mesh-chunk ground (option B); option A (Unity Terrain) takes its heights and colours.</summary>
        public sealed class SurfaceStage : IStage
        {
            const int N = HeightStage.N;
            public string Id => "surface";
            public int Version => 2;
            public string[] Upstream => new[] { "height" };

            public byte[] Inputs(Context ctx, Cell c)
            {
                var b = new Bytes();
                foreach (var d in ctx.Districts(c)) b.S(d.id).S(d.style).S(d.use).Ds(d.poly);
                b.S("|");
                foreach (var r in ctx.Streets(c)) b.S(r.id).S(r.cls).Ds(r.poly);
                b.S("|");
                var (x0, z0, x1, z1) = c.Bounds;
                ctx.Terrain.AppendWaterInputs(b, x0, z0, x1, z1, 8);
                ctx.Terrain.AppendGhatInputs(b, x0, z0, x1, z1);
                return b.Done();
            }

            public byte[] Generate(Context ctx, Cell c, Func<string, byte[]> up)
            {
                var hs = HeightStage.Read(up("height"));
                var (x0, z0, _, _) = c.Bounds;
                var verts = new List<Vector3>(); var cols = new List<Color32>(); var tris = new List<int>();
                double step = WorldGrid.CellM / (double)(N - 1);
                for (int j = 0; j < N; j++)
                    for (int i = 0; i < N; i++)
                    {
                        double x = x0 + i * step, z = z0 + j * step;
                        float y = hs[j * N + i];   // the grid value itself: identical on a shared edge
                        verts.Add(new Vector3((float)x, y, (float)z));
                        cols.Add(ColourAt(ctx, c, x, z, y));
                    }
                for (int j = 0; j < N - 1; j++)
                    for (int i = 0; i < N - 1; i++)
                    {
                        int a = j * N + i;
                        tris.AddRange(new[] { a, a + N, a + 1, a + 1, a + N, a + N + 1 });
                    }
                return MeshBytes.Write("surface", c, verts, cols, tris, new List<MeshBytes.Element>());
            }

            static Color32 ColourAt(Context ctx, Cell c, double x, double z, float y)
            {
                Color32 col = new Color32(196, 178, 146, 255);
                foreach (var d in ctx.Districts(c))
                    if (WorldGenMap.PointInPoly(x, z, d.poly)) col = StyleColour(d.style);
                foreach (var r in ctx.Streets(c))
                    if (WorldGenMap.PointInPoly(x, z, r.poly)) col = new Color32(96, 94, 92, 255);
                if (ctx.Terrain.InGhat(x, z)) col = new Color32(168, 150, 120, 255);
                double lv = ctx.Terrain.WaterLevelAt(x, z, 8);
                if (!double.IsNaN(lv) && y < lv - 0.05) col = new Color32(110, 96, 74, 255);
                return col;
            }

            static Color32 StyleColour(string style)
            {
                switch (style)
                {
                    case "old_dense": case "old_mixed": return new Color32(184, 160, 128, 255);
                    case "park": return new Color32(110, 140, 80, 255);
                    case "industrial": case "solar": return new Color32(150, 150, 150, 255);
                    case "towers": case "commercial": return new Color32(170, 170, 176, 255);
                    case "reserve": return new Color32(200, 186, 150, 255);
                    default: return new Color32(176, 166, 150, 255);
                }
            }
        }

        /// <summary>Every slot owned by the cell (its centre is in it) as a block: its design's storeys x 3.2 m, or for a
        /// reserved slot the WORLD-004 placeholder (a 0.3 m slab and a 2.4 m sign post). Each block is an element of the
        /// output carrying the slot's stable id, so ids are checked in the generated data itself.</summary>
        public sealed class MassingStage : IStage
        {
            public string Id => "massing";
            public int Version => 1;
            public string[] Upstream => new[] { "height" };

            public byte[] Inputs(Context ctx, Cell c)
            {
                var b = new Bytes();
                foreach (var s in ctx.Slots(c))
                    b.S(s.id).S(s.key).S(s.kind).S(s.design).I(s.storeys).F(s.heightLimit).B(s.secured).B(s.interior).Ss(s.roofRemoved).Ds(s.poly);
                return b.Done();
            }

            public byte[] Generate(Context ctx, Cell c, Func<string, byte[]> up)
            {
                var hOut = up("height");
                var verts = new List<Vector3>(); var cols = new List<Color32>(); var tris = new List<int>();
                var elems = new List<MeshBytes.Element>();
                foreach (var s in ctx.Slots(c))
                {
                    int first = tris.Count;
                    float y0 = HeightStage.Sample(hOut, c, s.cx, s.cz);
                    var rng = WorldKeySeed.For(s.key, 410001);
                    if (s.secured && string.IsNullOrEmpty(s.design))
                    {
                        Prism(verts, cols, tris, s.poly, y0, y0 + 0.3f, new Color32(210, 150, 60, 255));
                        double px = s.cx, pz = s.cz;
                        var post = new double[] { px - 0.1, pz - 0.1, px + 0.1, pz - 0.1, px + 0.1, pz + 0.1, px - 0.1, pz + 0.1 };
                        Prism(verts, cols, tris, post, y0, y0 + 2.4f, new Color32(60, 60, 60, 255));
                    }
                    else
                    {
                        float h = Math.Max(3.2f, s.storeys * 3.2f);
                        if (s.heightLimit > 0) h = Math.Min(h, s.heightLimit);
                        byte j = (byte)(150 + rng.Below(60));
                        Prism(verts, cols, tris, s.poly, y0, y0 + h, KindColour(s.kind, j));
                    }
                    elems.Add(new MeshBytes.Element { id = s.id, key = s.key, kind = s.kind, firstIndex = first, indexCount = tris.Count - first });
                }
                return MeshBytes.Write("massing", c, verts, cols, tris, elems);
            }

            static Color32 KindColour(string kind, byte j)
            {
                switch (kind)
                {
                    case "shop-house": case "arcade": return new Color32(j, (byte)(j * 0.7f), (byte)(j * 0.55f), 255);
                    case "police station": return new Color32(120, 130, 200, 255);
                    case "chawl": return new Color32((byte)(j * 0.8f), (byte)(j * 0.78f), (byte)(j * 0.74f), 255);
                    default: return new Color32(j, (byte)(j * 0.86f), (byte)(j * 0.7f), 255);
                }
            }

            /// <summary>A convex footprint extruded from y0 to y1: walls and a roof (fan), outward winding.</summary>
            static void Prism(List<Vector3> v, List<Color32> col, List<int> t, double[] poly, float y0, float y1, Color32 c)
            {
                int n = poly.Length / 2;
                // orientation: counter-clockwise in (x, z) seen from above
                double area = 0;
                for (int i = 0; i < n; i++) { int k = (i + 1) % n; area += poly[2 * i] * poly[2 * k + 1] - poly[2 * k] * poly[2 * i + 1]; }
                bool ccw = area > 0;
                Color32 wall = new Color32((byte)(c.r * 0.82f), (byte)(c.g * 0.82f), (byte)(c.b * 0.82f), 255);
                for (int i = 0; i < n; i++)
                {
                    int k = (i + 1) % n;
                    int a = ccw ? i : k, b = ccw ? k : i;
                    int s = v.Count;
                    v.Add(new Vector3((float)poly[2 * a], y0, (float)poly[2 * a + 1])); v.Add(new Vector3((float)poly[2 * b], y0, (float)poly[2 * b + 1]));
                    v.Add(new Vector3((float)poly[2 * b], y1, (float)poly[2 * b + 1])); v.Add(new Vector3((float)poly[2 * a], y1, (float)poly[2 * a + 1]));
                    col.Add(wall); col.Add(wall); col.Add(wall); col.Add(wall);
                    // Unity is left-handed, y up: a wall walked counter-clockwise from above faces out with (0, 3, 2) (0, 2, 1)
                    t.AddRange(new[] { s, s + 3, s + 2, s, s + 2, s + 1 });
                }
                int r0 = v.Count;
                for (int i = 0; i < n; i++) { v.Add(new Vector3((float)poly[2 * i], y1, (float)poly[2 * i + 1])); col.Add(c); }
                for (int i = 1; i < n - 1; i++)
                {
                    if (ccw) t.AddRange(new[] { r0, r0 + i + 1, r0 + i });
                    else t.AddRange(new[] { r0, r0 + i, r0 + i + 1 });
                }
            }
        }

        /// <summary>The binary mesh format of G1 cell outputs (positions in basin metres, vertex colours, 32-bit
        /// indices, and an element table: which index range belongs to which stable id).</summary>
        public static class MeshBytes
        {
            public struct Element { public string id, key, kind; public int firstIndex, indexCount; }

            public sealed class Data
            {
                public string stage; public int ci, cj;
                public Vector3[] verts; public Color32[] cols; public int[] tris; public List<Element> elements = new List<Element>();
            }

            public static byte[] Write(string stage, Cell c, List<Vector3> v, List<Color32> col, List<int> t, List<Element> e)
            {
                var b = new Bytes().S(stage).I(1).I(c.I).I(c.J).I(v.Count);
                foreach (var p in v) b.F(p.x).F(p.y).F(p.z);
                foreach (var k in col) b.U8(k.r).U8(k.g).U8(k.b).U8(k.a);
                b.I(t.Count);
                foreach (var i in t) b.I(i);
                b.I(e.Count);
                foreach (var x in e) b.S(x.id).S(x.key).S(x.kind).I(x.firstIndex).I(x.indexCount);
                return b.Done();
            }

            public static Data Read(byte[] bytes)
            {
                using (var r = new BinaryReader(new MemoryStream(bytes)))
                {
                    var d = new Data { stage = r.ReadString() };
                    r.ReadInt32(); d.ci = r.ReadInt32(); d.cj = r.ReadInt32();
                    int nv = r.ReadInt32();
                    d.verts = new Vector3[nv];
                    for (int i = 0; i < nv; i++) d.verts[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    d.cols = new Color32[nv];
                    for (int i = 0; i < nv; i++) d.cols[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                    int nt = r.ReadInt32();
                    d.tris = new int[nt];
                    for (int i = 0; i < nt; i++) d.tris[i] = r.ReadInt32();
                    int ne = r.ReadInt32();
                    for (int i = 0; i < ne; i++)
                        d.elements.Add(new Element { id = r.ReadString(), key = r.ReadString(), kind = r.ReadString(), firstIndex = r.ReadInt32(), indexCount = r.ReadInt32() });
                    return d;
                }
            }
        }

        // ================================================================== manifest (the checkpoint)

        [Serializable]
        public class Record
        {
            public string cell, stage, inputHash, outputHash, status, error;
            public int version, attempts;
            public double ms;
        }

        [Serializable]
        public class Manifest
        {
            public string region;
            public int format = 1;
            public List<Record> records = new List<Record>();

            [NonSerialized] Dictionary<string, Record> _index;

            public Record Get(string stage, string cell)
            {
                if (_index == null) { _index = new Dictionary<string, Record>(); foreach (var r in records) _index[r.stage + "/" + r.cell] = r; }
                return _index.TryGetValue(stage + "/" + cell, out var x) ? x : null;
            }

            public void Put(Record r)
            {
                var old = Get(r.stage, r.cell);
                if (old != null) records.Remove(old);
                records.Add(r);
                _index[r.stage + "/" + r.cell] = r;
            }

            public void Sort() => records.Sort((a, b) => string.CompareOrdinal(a.stage + "/" + a.cell, b.stage + "/" + b.cell));
        }

        // ================================================================== store layout and atomic files

        /// <summary>Where a run keeps its working outputs, manifests and published regions.</summary>
        public sealed class Store
        {
            public readonly string Root;
            public Store(string root) { Root = Path.GetFullPath(root); }
            public string ManifestDir => Path.Combine(Root, "manifest");
            public string WorkDir => Path.Combine(Root, "work");
            public string PublishDir => Path.Combine(Root, "published");
            public string ManifestPath(string region) => Path.Combine(ManifestDir, region + ".json");
            public string OutPath(string stage, Cell c) => Path.Combine(WorkDir, c.Region, stage, c.Name + ".bin");
            public string PublishedRegion(string region) => Path.Combine(PublishDir, region);
            public string PauseFile => Path.Combine(Root, "PAUSE");

            public Manifest LoadManifest(string region, List<string> notes)
            {
                var p = ManifestPath(region);
                if (!File.Exists(p)) return new Manifest { region = region };
                try
                {
                    var m = JsonUtility.FromJson<Manifest>(File.ReadAllText(p));
                    if (m == null || m.records == null || m.region != region) throw new Exception("not a manifest for " + region);
                    return m;
                }
                catch (Exception e)
                {
                    // a damaged checkpoint is kept as .bad and rebuilt from the outputs themselves (they are re-verified by hash)
                    var bad = p + ".bad";
                    if (File.Exists(bad)) File.Delete(bad);
                    File.Move(p, bad);
                    notes?.Add($"manifest {region} unreadable ({e.Message}); kept as .bad, rebuilt by re-checking the outputs");
                    return new Manifest { region = region };
                }
            }

            public void SaveManifest(Manifest m)
            {
                m.Sort();
                WriteAtomic(ManifestPath(m.region), Encoding.UTF8.GetBytes(JsonUtility.ToJson(m, true)));
            }
        }

        /// <summary>Write to a temporary file, flush it to disk, then rename over the target: a crash leaves the old file or the new one, never half.</summary>
        public static void WriteAtomic(string path, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                f.Write(data, 0, data.Length);
                f.Flush(true);
            }
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }

        // ================================================================== run options and report

        /// <summary>Simulated faults for the recovery tests (never set in a normal run).</summary>
        public enum CrashPoint { None, AfterOutputBeforeManifest, MidPublish, KillProcess }

        public sealed class Options
        {
            public Store Store;
            public WorldGenMap.Map Map;
            public WorldGenMap.Frozen Frozen;
            /// <summary>G2 terrain source; null = the approved export (WorldPlan/export/g2_terrain.json).</summary>
            public WorldGenTerrain.Source Terrain;
            public List<Cell> Cells;
            public int Workers = 1;
            public int MaxAttempts = 3;
            public CancellationToken Cancel = CancellationToken.None;
            /// <summary>Ids someone owns or has changed (from the save, Save v2 "entities"): publishing never drops one.</summary>
            public HashSet<string> Occupied = new HashSet<string>();
            public bool Publish = true;
            public Func<bool> TooHot;
            public Action<string> Log = s => Debug.Log("[WorldGen] " + s);
            // fault injection (tests only)
            public int CrashAfter = -1;
            public CrashPoint Crash = CrashPoint.None;
            public string CrashRegion;
            public HashSet<string> FailOnceCells = new HashSet<string>();
            /// <summary>Called on the main thread after each cell stage is written and checkpointed (count so far).</summary>
            public Action<int> OnCellDone;
        }

        public sealed class StageReport { public string stage; public int generated, skipped, failed, retried; public double ms, workMs; }

        public sealed class Report
        {
            public bool ok;
            public string error;
            public int workers, cells, generated, skipped, failed, retried, published, publishRefused;
            public double wallMs;
            public long peakManagedBytes, processBytes;
            public List<StageReport> stages = new List<StageReport>();
            public List<string> notes = new List<string>();
            public List<string> regenerated = new List<string>();
            public string outputHash;
            public bool cancelled;
        }

        public sealed class SimulatedCrash : Exception { public SimulatedCrash(string m) : base(m) { } }

        // ================================================================== the run

        public static Report Run(Options o)
        {
            var rep = new Report { workers = o.Workers, cells = o.Cells.Count };
            var sw = Stopwatch.StartNew();
            var problems = WorldGenMap.Validate(o.Map, o.Frozen);
            if (problems.Count > 0)
            {
                rep.ok = false;
                rep.error = "map refused: " + string.Join("; ", problems.Take(10)) + (problems.Count > 10 ? $" (+{problems.Count - 10})" : "");
                o.Log(rep.error);
                return rep;
            }
            RecoverPublish(o.Store, rep.notes);
            var ctx = new Context(o.Map, o.Cells, o.Terrain);
            var regions = o.Cells.Select(c => c.Region).Distinct().OrderBy(r => r, StringComparer.Ordinal).ToList();
            var manifests = regions.ToDictionary(r => r, r => o.Store.LoadManifest(r, rep.notes));
            int completed = 0;
            long peak = 0;

            foreach (var stage in Stages)
            {
                var sr = new StageReport { stage = stage.Id };
                var st = Stopwatch.StartNew();
                var jobs = new List<(Cell cell, string inputHash)>();
                foreach (var c in o.Cells.OrderBy(c => c.J).ThenBy(c => c.I))
                {
                    string ih = InputHash(o, ctx, stage, c, manifests);
                    var rec = manifests[c.Region].Get(stage.Id, c.Name);
                    if (rec != null && rec.status == "done" && rec.inputHash == ih && rec.version == stage.Version && OutputIntact(o.Store, stage.Id, c, rec.outputHash))
                    { sr.skipped++; continue; }
                    jobs.Add((c, ih));
                }
                // workers compute; the main thread writes each finished cell and checkpoints the manifest at once
                var queue = new ConcurrentQueue<(Cell cell, string ih, int attempt)>(jobs.Select(j => (j.cell, j.inputHash, 1)));
                var done = new BlockingCollection<(Cell cell, string ih, int attempt, byte[] bytes, Exception err, double ms)>();
                int outstanding = jobs.Count;
                var threads = new List<Thread>();
                var failOnce = new ConcurrentDictionary<string, bool>();
                for (int w = 0; w < Math.Max(1, o.Workers); w++)
                {
                    var t = new Thread(() =>
                    {
                        while (!o.Cancel.IsCancellationRequested && Volatile.Read(ref outstanding) > 0)
                        {
                            if (!queue.TryDequeue(out var job)) { Thread.Sleep(1); continue; }
                            while (File.Exists(o.Store.PauseFile) && !o.Cancel.IsCancellationRequested) Thread.Sleep(50);
                            while (o.TooHot != null && o.TooHot() && !o.Cancel.IsCancellationRequested) Thread.Sleep(1000);
                            var t0 = Stopwatch.StartNew();
                            try
                            {
                                if (o.FailOnceCells.Contains(job.cell.Name + "/" + stage.Id) && failOnce.TryAdd(job.cell.Name + "/" + stage.Id, true))
                                    throw new IOException("injected transient failure");
                                var bytes = stage.Generate(ctx, job.cell, s => ReadUpstream(o.Store, s, job.cell));
                                done.Add((job.cell, job.ih, job.attempt, bytes, null, t0.Elapsed.TotalMilliseconds));
                            }
                            catch (Exception e) { done.Add((job.cell, job.ih, job.attempt, null, e, t0.Elapsed.TotalMilliseconds)); }
                        }
                    }) { IsBackground = true, Name = "WorldGen worker " + w };
                    threads.Add(t);
                    t.Start();
                }
                try
                {
                    while (outstanding > 0)
                    {
                        if (o.Cancel.IsCancellationRequested) { rep.cancelled = true; break; }
                        if (!done.TryTake(out var r, 100)) continue;
                        var m = manifests[r.cell.Region];
                        if (r.err != null)
                        {
                            if (r.attempt < o.MaxAttempts) { sr.retried++; queue.Enqueue((r.cell, r.ih, r.attempt + 1)); rep.notes.Add($"{stage.Id} {r.cell} attempt {r.attempt} failed ({r.err.Message}); retried"); continue; }
                            m.Put(new Record { cell = r.cell.Name, stage = stage.Id, version = stage.Version, inputHash = r.ih, status = "failed", attempts = r.attempt, error = r.err.Message });
                            o.Store.SaveManifest(m);
                            sr.failed++;
                            Interlocked.Decrement(ref outstanding);
                            continue;
                        }
                        string oh = Sha(r.bytes);
                        WriteAtomic(o.Store.OutPath(stage.Id, r.cell), r.bytes);
                        completed++;
                        if (o.Crash == CrashPoint.AfterOutputBeforeManifest && completed == o.CrashAfter)
                            throw new SimulatedCrash($"simulated crash after {completed} cells (output written, manifest not)");
                        if (o.Crash == CrashPoint.KillProcess && completed == o.CrashAfter)
                        {
                            o.Log($"KILLING this process after {completed} cells (recovery test)");
                            Process.GetCurrentProcess().Kill();
                        }
                        m.Put(new Record { cell = r.cell.Name, stage = stage.Id, version = stage.Version, inputHash = r.ih, outputHash = oh, status = "done", attempts = r.attempt, ms = Math.Round(r.ms, 3) });
                        o.Store.SaveManifest(m);
                        sr.generated++;
                        sr.workMs += r.ms;
                        rep.regenerated.Add(stage.Id + "/" + r.cell.Name);
                        Interlocked.Decrement(ref outstanding);
                        o.OnCellDone?.Invoke(completed);
                        peak = Math.Max(peak, GC.GetTotalMemory(false));
                    }
                }
                finally
                {
                    Interlocked.Exchange(ref outstanding, 0);
                    foreach (var t in threads) t.Join(5000);
                }
                sr.ms = st.Elapsed.TotalMilliseconds;
                rep.stages.Add(sr);
                rep.generated += sr.generated; rep.skipped += sr.skipped; rep.failed += sr.failed; rep.retried += sr.retried;
                if (rep.cancelled || sr.failed > 0) break;
            }

            rep.outputHash = OutputHash(o, manifests);
            rep.ok = !rep.cancelled && rep.failed == 0;
            if (rep.ok && o.Publish)
            {
                foreach (var region in regions)
                {
                    var why = ValidateRegion(o, ctx, region, manifests[region]);
                    if (why.Count > 0) { rep.publishRefused++; rep.ok = false; rep.notes.AddRange(why.Select(w => $"publish {region} refused: {w}")); continue; }
                    PublishRegion(o, region, manifests[region]);
                    rep.published++;
                }
            }
            rep.wallMs = sw.Elapsed.TotalMilliseconds;
            rep.peakManagedBytes = Math.Max(peak, GC.GetTotalMemory(false));
            rep.processBytes = Process.GetCurrentProcess().WorkingSet64;
            o.Log($"{(rep.ok ? "ok" : "NOT OK")}: {rep.generated} generated, {rep.skipped} skipped, {rep.failed} failed, {rep.retried} retried, " +
                  $"{rep.published} regions published, {rep.publishRefused} refused; {rep.wallMs:F0} ms with {o.Workers} worker(s); output {rep.outputHash.Substring(0, 12)}");
            return rep;
        }

        static string InputHash(Options o, Context ctx, IStage stage, Cell c, Dictionary<string, Manifest> manifests)
        {
            var b = new Bytes().S(stage.Id).I(stage.Version).S(c.Name).S(Sha(stage.Inputs(ctx, c)));
            foreach (var u in stage.Upstream)
            {
                var rec = manifests[c.Region].Get(u, c.Name);
                b.S(u).S(rec != null && rec.status == "done" ? rec.outputHash : "missing");
            }
            return Sha(b.Done());
        }

        static bool OutputIntact(Store s, string stage, Cell c, string hash)
        {
            var p = s.OutPath(stage, c);
            return File.Exists(p) && Sha(File.ReadAllBytes(p)) == hash;
        }

        static byte[] ReadUpstream(Store s, string stage, Cell c) => File.ReadAllBytes(s.OutPath(stage, c));

        /// <summary>One hash of every cell stage's output hash, in a fixed order: equal across worker counts and runs.</summary>
        public static string OutputHash(Options o, Dictionary<string, Manifest> manifests)
        {
            var b = new Bytes();
            foreach (var stage in Stages)
                foreach (var c in o.Cells.OrderBy(c => c.J).ThenBy(c => c.I))
                {
                    var r = manifests[c.Region].Get(stage.Id, c.Name);
                    b.S(stage.Id).S(c.Name).S(r?.outputHash ?? "none");
                }
            return Sha(b.Done());
        }

        // ================================================================== validate, then publish per region

        static List<string> ValidateRegion(Options o, Context ctx, string region, Manifest m)
        {
            var why = new List<string>();
            var cells = o.Cells.Where(c => c.Region == region).ToList();
            var ids = new Dictionary<string, string>();
            foreach (var c in cells)
                foreach (var stage in Stages)
                {
                    var r = m.Get(stage.Id, c.Name);
                    if (r == null || r.status != "done") { why.Add($"{stage.Id} {c} not done"); continue; }
                    if (!OutputIntact(o.Store, stage.Id, c, r.outputHash)) { why.Add($"{stage.Id} {c} output does not match its hash"); continue; }
                    if (stage.Id != "massing") continue;
                    foreach (var e in MeshBytes.Read(File.ReadAllBytes(o.Store.OutPath(stage.Id, c))).elements)
                    {
                        if (ids.ContainsKey(e.id)) why.Add($"id {e.id} generated twice ({ids[e.id]}, {c})");
                        ids[e.id] = c.Name;
                    }
                }
            // every slot of the map whose owner cell is here must be in the output under its id (frozen ones included)
            foreach (var c in cells)
                foreach (var s in ctx.Slots(c))
                    if (!ids.ContainsKey(s.id)) why.Add($"slot {s.id} ({s.key}) missing from the output");
            // never drop what someone owns: an occupied id published here before must still be here
            var prev = PublishedIds(o.Store, region);
            foreach (var id in o.Occupied)
                if (prev.Contains(id) && !ids.ContainsKey(id)) why.Add($"occupied {id} would be deleted (a rule must say what happens to it first)");
            return why;
        }

        /// <summary>Ids in a region's published output (what saves currently refer to).</summary>
        public static HashSet<string> PublishedIds(Store s, string region)
        {
            var set = new HashSet<string>();
            var dir = Path.Combine(s.PublishedRegion(region), "massing");
            if (!Directory.Exists(dir)) return set;
            foreach (var f in Directory.GetFiles(dir, "*.bin"))
                foreach (var e in MeshBytes.Read(File.ReadAllBytes(f)).elements) set.Add(e.id);
            return set;
        }

        /// <summary>Copy the region's outputs into a fresh folder, then swap it in: old -> .bak, new -> live, delete .bak.</summary>
        static void PublishRegion(Options o, string region, Manifest m)
        {
            var live = o.Store.PublishedRegion(region);
            var fresh = live + ".new";
            var bak = live + ".bak";
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            foreach (var c in o.Cells.Where(c => c.Region == region))
                foreach (var stage in Stages)
                {
                    var dst = Path.Combine(fresh, stage.Id, c.Name + ".bin");
                    Directory.CreateDirectory(Path.GetDirectoryName(dst));
                    File.Copy(o.Store.OutPath(stage.Id, c), dst, true);
                }
            var pub = new Manifest { region = region };
            foreach (var r in m.records) pub.records.Add(r);
            pub.Sort();
            File.WriteAllText(Path.Combine(fresh, "publish.json"), JsonUtility.ToJson(pub, true));
            if (Directory.Exists(live)) Directory.Move(live, bak);
            if (o.Crash == CrashPoint.MidPublish && (o.CrashRegion == null || o.CrashRegion == region)) throw new SimulatedCrash($"simulated crash while publishing {region} (old moved aside, new not yet live)");
            Directory.Move(fresh, live);
            if (Directory.Exists(bak)) Directory.Delete(bak, true);
        }

        /// <summary>After a crash mid-publish: a region with only .bak gets its previous output back; leftovers are cleared.</summary>
        public static void RecoverPublish(Store s, List<string> notes)
        {
            if (!Directory.Exists(s.PublishDir)) return;
            foreach (var bak in Directory.GetDirectories(s.PublishDir, "*.bak"))
            {
                var live = bak.Substring(0, bak.Length - 4);
                if (!Directory.Exists(live)) { Directory.Move(bak, live); notes?.Add($"restored {Path.GetFileName(live)} from an interrupted publish"); }
                else Directory.Delete(bak, true);
            }
            foreach (var fresh in Directory.GetDirectories(s.PublishDir, "*.new")) Directory.Delete(fresh, true);
        }

        /// <summary>Hash of a region's published outputs (to show a failed run left them untouched).</summary>
        public static string PublishedHash(Store s, string region)
        {
            var dir = s.PublishedRegion(region);
            if (!Directory.Exists(dir)) return "none";
            var b = new Bytes();
            foreach (var f in Directory.GetFiles(dir, "*.bin", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
                b.S(f.Substring(dir.Length)).S(Sha(File.ReadAllBytes(f)));
            return Sha(b.Done());
        }

        // ================================================================== areas

        /// <summary>The G1 area: 8 x 8 cells (1,024 m) around the first playable neighbourhood (6 x 6 cells), crossing four storage regions.</summary>
        public static List<Cell> NeighbourhoodArea(WorldGenMap.Map map, int ring = 1)
        {
            int i0 = WorldGrid.Index(map.neighbourhood.x, WorldGrid.CellM), j0 = WorldGrid.Index(map.neighbourhood.z, WorldGrid.CellM);
            int n = (int)Math.Round(map.neighbourhood.size / WorldGrid.CellM);
            var cells = new List<Cell>();
            for (int j = j0 - ring; j < j0 + n + ring; j++)
                for (int i = i0 - ring; i < i0 + n + ring; i++) cells.Add(new Cell(i, j));
            return cells;
        }

        public static List<Cell> Square(int i0, int j0, int n)
        {
            var cells = new List<Cell>();
            for (int j = j0; j < j0 + n; j++) for (int i = i0; i < i0 + n; i++) cells.Add(new Cell(i, j));
            return cells;
        }
    }
}
#endif
