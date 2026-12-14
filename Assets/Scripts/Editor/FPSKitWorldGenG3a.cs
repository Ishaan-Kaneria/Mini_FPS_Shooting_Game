#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
using V2 = FPSKit.EditorTools.WorldGenStreets.V2;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G3a: roads and streets for the 3 x 3 Kesar tiles (Docs/G3A_REPORT.md). Generates the street stages with WorldGen into
    /// its own store, proves the stage outputs equal the network's tessellation, runs the shared network checks
    /// (<see cref="WorldGenStreetsCheck"/>: G3A-01..17, 18a), then the Unity-side ones: determinism across workers (18),
    /// incremental rebuild (19), interrupted recovery (20), colliders and the floating origin (21), per-tile budgets (22)
    /// and G2 regressions (23). Street tiles are added to copies of both G2 scenes (A Unity Terrain, B mesh chunks; the
    /// terrain choice stays open): one solid mesh per tile with a MeshCollider, one detail mesh per tile on the Backdrop
    /// layer without a collider, both on G2's shared vertex-colour material. Needs VerifyWorldGenG2 earlier in the same job
    /// (its scenes and store are git-ignored output). Output: <c>Assets/FPSKit_Generated/WorldG3a/</c> (git-ignored) and
    /// <c>Build/WorldGen/g3a/</c> (report, road graph, preview dump). Graphics-dependent checks are listed as pending.
    /// </summary>
    public static class FPSKitWorldGenG3a
    {
        public const string OutRoot = "Assets/FPSKit_Generated/WorldG3a";
        public static string SceneA => OutRoot + "/WorldG3a_A_UnityTerrain.unity";
        public static string SceneB => OutRoot + "/WorldG3a_B_MeshChunks.unity";
        static string ProjectRoot => WorldGenMap.ProjectRoot;
        static string ReportDir => Path.Combine(ProjectRoot, "Build", "WorldGen", "g3a");
        static string StoreRoot => Path.Combine(ProjectRoot, "Build", "WorldGen", "g3astore");
        static string G2StoreRoot => Path.Combine(ProjectRoot, "Build", "WorldGen", "g2store");
        static string TestRoot(string n) { var p = Path.Combine(ProjectRoot, "Temp", "WorldGenG3a", n); if (Directory.Exists(p)) Directory.Delete(p, true); return p; }
        static readonly string[] G2Stages = { "height", "surface", "water", "massing" };
        static readonly string[] StreetStages = { "streets", "streetdeco" };

        // ---- provisional per-tile street budget (proposed in G3a for Ishaan's approval; not yet policy). A tile is 256 m.
        // Basis: the G2 ground of option B is about 2.2k triangles a tile; a 4 GB phone at 30 fps is assumed to afford a few
        // hundred thousand visible triangles in all, so streets stay a small, fixed share and two draws per tile.
        public const int BudgetSolidTris = 10000, BudgetDecoTris = 5000, BudgetDraws = 2, BudgetMaterials = 1, BudgetColliders = 1;
        public const long BudgetAssetBytes = 2L << 20, BudgetMemoryBytes = 2L << 20;

        // ================================================================== report

        [Serializable] public class Result { public string id, name, status, detail; public bool pass, held; }
        [Serializable] public class TileStats
        {
            public string tile;
            public int solidTris, decoTris, solidVerts, decoVerts, renderers, materials, colliders;
            public long assetBytes, runtimeMemoryBytes;   // runtimeMemoryBytes: MeshMemory (vertex + index buffers, + the CPU copy if readable)
            public double mergeMs, colliderBakeMs;
            public string trisByCategory;
        }
        [Serializable] public class Report
        {
            public string utc, machine, baseline, networkInputHash, graphHash, outputHash;
            public int passed, failed, held, pending;
            public List<Result> results = new List<Result>();
            public List<string> pendingGraphics = new List<string>();
            public List<TileStats> tiles = new List<TileStats>();
            public List<string> measurements = new List<string>();
            public List<string> estimates = new List<string>();
            public List<string> notes = new List<string>();
        }

        static Report _rep;
        static void Check(string id, string name, bool pass, string detail = "")
        {
            _rep.results.Add(new Result { id = id, name = name, pass = pass, status = pass ? "PASS" : "FAIL", detail = detail });
            if (pass) _rep.passed++; else _rep.failed++;
            Debug.Log($"[WorldGenG3a] {(pass ? "PASS" : "FAIL")} {id} {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
        }
        static void Add(WorldGenStreetsCheck.Result r)
        {
            _rep.results.Add(new Result { id = r.id, name = r.name, pass = r.pass, held = r.held, status = r.status, detail = r.detail });
            if (r.held) _rep.held++; else if (r.pass) _rep.passed++; else _rep.failed++;
            Debug.Log($"[WorldGenG3a] {r.status} {r.id} {r.name} ({r.detail})");
        }
        static void Pending(string what) { _rep.pendingGraphics.Add(what); _rep.pending++; Debug.Log("[WorldGenG3a] PENDING (graphics) " + what); }
        static void Measure(string line) { _rep.measurements.Add(line); Debug.Log("[WorldGenG3a] measured: " + line); }
        static void Estimate(string line) { _rep.estimates.Add(line); Debug.Log("[WorldGenG3a] estimate: " + line); }

        // ================================================================== entry

        public static int Verify()
        {
            _rep = new Report { utc = DateTime.UtcNow.ToString("o"), machine = Environment.MachineName + ", " + Environment.ProcessorCount + " CPUs" };
            try { Run(); }
            catch (Exception e) { Check("G3A-RUN", "G3a suite ran to the end", false, e.ToString()); }
            finally { WorldGenStreets.Use(null, null, null); }
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(Path.Combine(ReportDir, "g3a-report.json"), JsonUtility.ToJson(_rep, true));
            Debug.Log($"[WorldGenG3a] {_rep.passed} passed, {_rep.failed} failed, {_rep.held} held (layout decision), {_rep.pending} pending (graphics)");
            return _rep.failed == 0 && _rep.held == 0 ? 0 : 1;
        }

        static void Run()
        {
            Directory.CreateDirectory(ReportDir);
            var map = WorldGenMap.Load();
            var frozen = WorldGenMap.LoadFrozen();
            var src = WorldGenTerrain.Source.LoadDefault();
            var cells = WorldGen.NeighbourhoodArea(map, 0);
            double ox = map.neighbourhood.x, oz = map.neighbourhood.z;
            int ci0 = cells.Min(c => c.I), cj0 = cells.Min(c => c.J);
            _rep.baseline = $"{src.D.tag} {src.D.commit}";
            Check("G3A-AREA", "G3a area: the 768 m neighbourhood, 6 x 6 cells of 128 m = 3 x 3 tiles of 256 m, on the approved baseline",
                  cells.Count == 36 && cells.Select(c => c.Tile).Distinct().Count() == 9 && src.D.tag == "m4-approved" && src.D.commit == "7cc1c6cf", _rep.baseline);
            var missing = new[] { FPSKitWorldGenG2.SceneA, FPSKitWorldGenG2.SceneB }.Where(p => !File.Exists(Path.Combine(ProjectRoot, p))).ToList();
            if (missing.Count > 0) { Check("G3A-PRE", "G2 scenes present (run FPSKitBatch.VerifyWorldGenG2 first in the same job)", false, string.Join(", ", missing)); return; }

            // ---- the network (once per content; every WorldGen run below shares it)
            var sw = Stopwatch.StartNew();
            int builds0 = WorldGenStreets.Builds;
            var n = WorldGenStreets.For(new WorldGen.Context(map, cells, src));
            Measure($"street network: built in {sw.Elapsed.TotalMilliseconds:F0} ms; {n.Graph.nodes.Length} nodes, {n.Graph.segments.Length} segments, {n.Graph.lanes.Length} lanes, " +
                    $"{n.Graph.connectors.Length} connectors, {n.Graph.crossings.Length} crossings, {n.Graph.pedNodes.Length} walking nodes, {n.Graph.pedLinks.Length} walking links; " +
                    $"{n.Pieces.Count} surface pieces, {n.Walls.Count} walls");
            _rep.networkInputHash = n.InputHash;
            _rep.notes.AddRange(n.Notes);

            // ---- generation: 4 workers in the G3a store, then 1 worker in a fresh one (G3A-18)
            if (Directory.Exists(StoreRoot)) Directory.Delete(StoreRoot, true);
            var opt = new WorldGen.Options { Store = new WorldGen.Store(StoreRoot), Map = map, Frozen = frozen, Cells = cells, Terrain = src, Workers = Math.Min(4, Environment.ProcessorCount), Log = s => Debug.Log("[WorldGen] " + s) };
            var g = WorldGen.Run(opt);
            _rep.outputHash = g.outputHash;
            Check("G3A-GEN", "Generation of the 3 x 3 tiles with the street stages completes and publishes", g.ok, $"{g.generated} cell stages, {g.wallMs:F0} ms with {opt.Workers} workers");
            Measure($"generation 36 cells x {WorldGen.Stages.Length} stages, {opt.Workers} workers: {g.wallMs:F0} ms wall; " + string.Join(", ", g.stages.Select(s => $"{s.stage} {s.ms:F0} ms ({s.workMs:F0} ms work)")));
            var o1 = new WorldGen.Options { Store = new WorldGen.Store(TestRoot("det1")), Map = map, Frozen = frozen, Cells = cells, Workers = 1, Log = s => { } };   // its own terrain source: shares the network by content
            var g1 = WorldGen.Run(o1);
            Check("G3A-18", "Determinism: 1 and 4 workers give byte-identical outputs for every stage, streets included", g1.ok && g1.outputHash == g.outputHash,
                  $"{Short(g.outputHash)} vs {Short(g1.outputHash)}; 1 worker {g1.wallMs:F0} ms");
            Check("G3A-18c", "Runs with the same inputs share one network (built once, found by content)", WorldGenStreets.Builds - builds0 == 1, $"{WorldGenStreets.Builds - builds0} build(s) for 3 runs");

            // ---- the stage outputs are exactly the network's tessellation of each cell's own heights
            var tess = new Dictionary<(int, int), (WorldGenStreets.Tess, WorldGenStreets.Tess)>();
            int bad = 0; var badCells = new List<string>();
            foreach (var c in cells)
            {
                var (x0, z0, x1, z1) = c.Bounds;
                var hs = WorldGen.HeightStage.Read(File.ReadAllBytes(opt.Store.OutPath("height", c)));
                var t = WorldGenStreets.Tessellate(n, x0, z0, x1, z1, WorldGenStreets.CellTerrain(hs, x0, z0), x1 >= n.ox + n.size - 1e-6, z1 >= n.oz + n.size - 1e-6);
                tess[(c.I - ci0, c.J - cj0)] = t;
                for (int k = 0; k < 2; k++)
                {
                    var tt = k == 0 ? t.solid : t.deco;
                    var d = WorldGen.MeshBytes.Read(File.ReadAllBytes(opt.Store.OutPath(StreetStages[k], c)));
                    bool same = d.verts.Length * 3 == tt.v.Count && d.tris.SequenceEqual(tt.tri) && d.cols.SequenceEqual(tt.col) && d.elements.Count == tt.elems.Count;
                    for (int i = 0; same && i < d.verts.Length; i++)
                        same = d.verts[i].x == (float)tt.v[3 * i] && d.verts[i].y == (float)tt.v[3 * i + 1] && d.verts[i].z == (float)tt.v[3 * i + 2];
                    for (int i = 0; same && i < d.elements.Count; i++)
                        same = d.elements[i].id == tt.elems[i].id && d.elements[i].kind == tt.elems[i].kind && d.elements[i].firstIndex == tt.elems[i].first && d.elements[i].indexCount == tt.elems[i].count;
                    if (!same) { bad++; badCells.Add(StreetStages[k] + "/" + c.Name); }
                }
            }
            Check("G3A-STAGE", "The streets and streetdeco outputs are exactly the network tessellated on each cell's generated heights", bad == 0,
                  $"{cells.Count * 2 - bad} of {cells.Count * 2} cell outputs identical" + (bad > 0 ? ": " + string.Join(" ", badCells.Take(8)) : ""));

            // ---- the shared network checks (the same code the local harness runs)
            var data = WorldGenStreets.LoadData();
            var shuffled = WorldGenStreets.Clone(data);
            Array.Reverse(shuffled.streets); Array.Reverse(shuffled.lanes); Array.Reverse(shuffled.crossings); Array.Reverse(shuffled.chowks);
            var ents = WorldGenStreets.Network.EntrancesOf(map);
            sw.Restart();
            var dump = WorldGenStreetsCheck.Run(new WorldGenStreetsCheck.Input
            {
                net = n, map = map, frozenIds = new HashSet<string>(frozen.frozen.Select(f => f.id)), cells = tess,
                rebuildShuffled = () => WorldGenStreets.Network.Build(shuffled, src, Enumerable.Reverse(ents).ToList(), Enumerable.Reverse(n.Plots).ToList()),
                rebuild = () => WorldGenStreets.Network.Build(WorldGenStreets.LoadData(), src, map),
            });
            foreach (var r in dump.results) Add(r);
            DrivingSide(n, data, src, map);
            Measure($"open-ground walks (his decision 2026-12-13: unpaved paths, paved where an entrance opens onto them): {n.OpenGround.Count} unpaved, {n.OpenGround.Sum(x => x.lengthM):F0} m; " +
                    $"{n.PavedPaths.Count} paved, {n.PavedPaths.Sum(x => x.lengthM):F0} m ({string.Join(", ", n.PavedPaths.Select(x => x.refId))})");
            foreach (var m in dump.measurements) Measure(m);
            _rep.graphHash = dump.graphHash;
            Measure($"network checks ran in {sw.Elapsed.TotalMilliseconds:F0} ms");
            File.WriteAllText(Path.Combine(ReportDir, "road_graph.json"), JsonUtility.ToJson(n.Graph, false));
            File.WriteAllText(Path.Combine(ReportDir, "g3a-dump.json"), JsonUtility.ToJson(dump, false));

            // ---- G2 regression: adding the street stages leaves every G2 output byte-identical (G3A-23, part 1)
            if (Directory.Exists(G2StoreRoot))
            {
                int same = 0, diff = 0; var diffs = new List<string>();
                var g2 = new WorldGen.Store(G2StoreRoot);
                foreach (var c in cells)
                    foreach (var st in G2Stages)
                    {
                        string a = opt.Store.OutPath(st, c), b = g2.OutPath(st, c);
                        if (File.Exists(b) && File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b))) same++; else { diff++; diffs.Add(st + "/" + c.Name); }
                    }
                Check("G3A-23a", "G2 regression: height, surface, water and massing outputs are byte-identical to this job's G2 run", diff == 0,
                      $"{same} identical, {diff} different" + (diff > 0 ? ": " + string.Join(" ", diffs.Take(8)) : ""));
            }
            else Check("G3A-23a", "G2 regression: G2's store from this job is present to compare against", false, G2StoreRoot + " missing");

            // ---- street tiles in both G2 scenes; colliders, floating origin, Option A compatibility, budgets
            BuildTiles(opt, cells, n, src, ox, oz, null);
            BuildTilesA(opt, cells, n);
            foreach (var mode in new[] { "B", "A" }) SceneChecks(mode, n, ox, oz);
            Budgets();

            // ---- incremental rebuild (G3A-19) and interrupted recovery (G3A-20)
            Incremental(map, frozen, src, cells, opt, n, ox, oz);
            Crash(map, frozen, src, cells, g.outputHash);

            Pending("draw calls, batches and SetPass per tile with the street meshes (the G2 benchmark player records them: ProfilerRecorder)");
            Pending("the rendered look: z-fighting between streets and ground at distance, kerb and marking legibility, vertex-colour shading");
            Pending("GPU memory and frame time of the street meshes on the laptop and on a 4 GB Android phone");
            Pending("LOD and distance culling of the street detail (Backdrop layer cull distance)");
        }

        /// <summary>WORLD-008: the driving side comes from the rule's parameter, and that one parameter reverses every lane
        /// (fails if the side were typed into the generator: the override would change nothing).</summary>
        static void DrivingSide(WorldGenStreets.Network n, WorldGenStreets.Data data, WorldGenTerrain.Source src, WorldGenMap.Map map)
        {
            string rule = RuleParams.Text("WORLD-008", "driving_side");
            var a = WorldGenStreetsCheck.TrafficSides(n.Graph);
            string other = rule == "left" ? "right" : "left";
            (int left, int right, int centre) b;
            int lanesB;
            try
            {
                WorldGenStreets.P.DrivingSideOverride = other;
                var nb = WorldGenStreets.Network.Build(data, src, map);
                b = WorldGenStreetsCheck.TrafficSides(nb.Graph); lanesB = nb.Graph.lanes.Length;
            }
            finally { WorldGenStreets.P.DrivingSideOverride = null; }
            bool okA = n.Graph.drivingSide == rule && (rule == "left" ? a.right == 0 && a.left > 0 : a.left == 0 && a.right > 0);
            bool okB = lanesB == n.Graph.lanes.Length && (rule == "left" ? b.left == 0 && b.right == a.left : b.right == 0 && b.left == a.right) && b.centre == a.centre;
            Check("G3A-W8", "WORLD-008: the graph drives on the rule's side (driving_side from the rule's data), and that one parameter reverses every lane",
                  okA && okB, $"rule driving_side = {rule} (catalogue {RuleParams.CatalogHash}); graph {n.Graph.drivingSide}: {a.left} lanes left of their travel, {a.right} right, {a.centre} on the centreline; " +
                  $"with driving_side = {other}: {b.left} left, {b.right} right, {b.centre} centre, {lanesB} lanes");
        }

        static string Short(string h) => string.IsNullOrEmpty(h) ? "-" : h.Substring(0, Math.Min(12, h.Length));

        // ================================================================== tiles

        /// <summary>A mesh's memory computed from its own layout: vertex buffers (stride x vertices, every stream) plus the
        /// index buffer, doubled when the mesh keeps a CPU-readable copy. Replaces Profiler.GetRuntimeMemorySizeLong, which
        /// moved from about 400 to 680 KB per tile between two runs with fewer triangles (it depends on the editor's load
        /// state); this figure depends only on the mesh. GPU memory as the driver allocates it is still a graphics test.</summary>
        static long MeshMemory(Mesh m)
        {
            long vb = 0;
            for (int st = 0; st < m.vertexBufferCount; st++) vb += (long)m.GetVertexBufferStride(st) * m.vertexCount;
            long ib = 0;
            for (int sm = 0; sm < m.subMeshCount; sm++) ib += (long)m.GetIndexCount(sm) * (m.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16 ? 2 : 4);
            return (vb + ib) * (m.isReadable ? 2 : 1);
        }

        static string TileDir => OutRoot + "/tiles";
        static string TileDirA => OutRoot + "/tilesA";
        static List<TileStats> _tilesA = new List<TileStats>();

        /// <summary>Option A's street tiles: the same network draped on Unity Terrain's triangles (the other diagonal of each
        /// 8 m square; measured: draped on B's split, streets sank up to 270 mm under Unity Terrain, G3A-A). Built from the
        /// same height outputs, in the same float steps as a stage output merged into a tile. Option B's stage outputs are
        /// unchanged; when A is chosen this becomes a stage variant.</summary>
        static void BuildTilesA(WorldGen.Options opt, List<WorldGen.Cell> cells, WorldGenStreets.Network n)
        {
            Directory.CreateDirectory(Path.Combine(ProjectRoot, TileDirA));
            _tilesA.Clear();
            foreach (var grp in cells.GroupBy(c => c.Tile).OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                var (ti, tj) = WorldGrid.TileOfCell(grp.First().I, grp.First().J);
                var torg = new Vector3((float)(WorldGrid.OriginM + ti * (double)WorldGrid.TileM), 0, (float)(WorldGrid.OriginM + tj * (double)WorldGrid.TileM));
                var sv = new List<Vector3>(); var sc = new List<Color32>(); var st = new List<int>();
                var dv = new List<Vector3>(); var dc = new List<Color32>(); var dt = new List<int>();
                foreach (var c in grp.OrderBy(c => c.J).ThenBy(c => c.I))
                {
                    var (x0, z0, x1, z1) = c.Bounds;
                    var hs = WorldGen.HeightStage.Read(File.ReadAllBytes(opt.Store.OutPath("height", c)));
                    var (so, de) = WorldGenStreets.Tessellate(n, x0, z0, x1, z1, WorldGenStreets.CellTerrain(hs, x0, z0, true),
                                                              x1 >= n.ox + n.size - 1e-6, z1 >= n.oz + n.size - 1e-6, true);
                    foreach (var (t, v, col, tri) in new[] { (so, sv, sc, st), (de, dv, dc, dt) })
                    {
                        int b0 = v.Count;
                        for (int i = 0; i < t.v.Count; i += 3)
                        {
                            var w = new Vector3((float)t.v[i], (float)t.v[i + 1], (float)t.v[i + 2]);   // as a stage output stores it
                            v.Add(new Vector3(w.x - torg.x, w.y, w.z - torg.z));                           // as Merge moves it
                        }
                        col.AddRange(t.col); tri.AddRange(t.tri.Select(k => k + b0));
                    }
                }
                Mesh Make(string name, List<Vector3> v, List<Color32> col, List<int> tri)
                {
                    var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                    m.SetVertices(v); m.SetColors(col); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
                }
                FPSKitWorldGenG2.SaveMesh(Make(grp.Key + "_streets", sv, sc, st), $"{TileDirA}/{grp.Key}_streets.asset");
                FPSKitWorldGenG2.SaveMesh(Make(grp.Key + "_streetdeco", dv, dc, dt), $"{TileDirA}/{grp.Key}_streetdeco.asset");
                _tilesA.Add(new TileStats { tile = grp.Key, solidTris = st.Count / 3, decoTris = dt.Count / 3, solidVerts = sv.Count, decoVerts = dv.Count });
            }
            AssetDatabase.SaveAssets();
            foreach (var ts in _tilesA)
                foreach (var f in new[] { $"{TileDirA}/{ts.tile}_streets.asset", $"{TileDirA}/{ts.tile}_streetdeco.asset" })
                {
                    ts.assetBytes += new FileInfo(Path.Combine(ProjectRoot, f)).Length;
                    var m = AssetDatabase.LoadAssetAtPath<Mesh>(f);
                    if (m != null) ts.runtimeMemoryBytes += MeshMemory(m);
                }
            Measure("option A street tiles (Unity Terrain's diagonal): " + string.Join("; ", _tilesA.Select(t => $"{t.tile} solid {t.solidTris} / detail {t.decoTris} tris, assets {t.assetBytes / 1024} KB, memory {t.runtimeMemoryBytes / 1024} KB")));
        }

        /// <summary>Merges each tile's street and detail cells into two tile-local meshes (assets).</summary>
        static Dictionary<string, TileStats> BuildTiles(WorldGen.Options opt, List<WorldGen.Cell> cells, WorldGenStreets.Network n, WorldGenTerrain.Source src, double ox, double oz, HashSet<string> only, string dir = null)
        {
            dir = dir ?? TileDir;
            Directory.CreateDirectory(Path.Combine(ProjectRoot, dir));
            var stats = new Dictionary<string, TileStats>();
            foreach (var grp in cells.GroupBy(c => c.Tile).OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                if (only != null && !only.Contains(grp.Key)) continue;
                var (ti, tj) = WorldGrid.TileOfCell(grp.First().I, grp.First().J);
                var torg = new Vector3((float)(WorldGrid.OriginM + ti * (double)WorldGrid.TileM), 0, (float)(WorldGrid.OriginM + tj * (double)WorldGrid.TileM));
                var sw = Stopwatch.StartNew();
                var solid = FPSKitWorldGenG2.Merge(opt, grp, "streets", torg, null, 0); solid.name = grp.Key + "_streets";
                var deco = FPSKitWorldGenG2.Merge(opt, grp, "streetdeco", torg, null, 0); deco.name = grp.Key + "_streetdeco";
                var ts = new TileStats { tile = grp.Key, mergeMs = sw.Elapsed.TotalMilliseconds, solidTris = solid.triangles.Length / 3, decoTris = deco.triangles.Length / 3, solidVerts = solid.vertexCount, decoVerts = deco.vertexCount };
                var byKind = new SortedDictionary<string, int>();
                foreach (var c in grp)
                    foreach (var st in StreetStages)
                        foreach (var e in WorldGen.MeshBytes.Read(File.ReadAllBytes(opt.Store.OutPath(st, c))).elements)
                        {
                            string k = st == "streetdeco" ? "detail" : e.kind == "pavement" && (e.key == "gali" || e.key == "passage" || e.key == "chowk" || e.key == "plaza" || e.key == "promenade") ? "paving" : e.kind;
                            byKind[k] = byKind.TryGetValue(k, out var v) ? v + e.indexCount / 3 : e.indexCount / 3;
                        }
                ts.trisByCategory = string.Join(", ", byKind.Select(kv => $"{kv.Key} {kv.Value}"));
                FPSKitWorldGenG2.SaveMesh(solid, $"{dir}/{grp.Key}_streets.asset");
                FPSKitWorldGenG2.SaveMesh(deco, $"{dir}/{grp.Key}_streetdeco.asset");
                stats[grp.Key] = ts;
            }
            AssetDatabase.SaveAssets();
            foreach (var ts in stats.Values)
                foreach (var f in new[] { $"{dir}/{ts.tile}_streets.asset", $"{dir}/{ts.tile}_streetdeco.asset" })
                {
                    ts.assetBytes += new FileInfo(Path.Combine(ProjectRoot, f)).Length;
                    var m = AssetDatabase.LoadAssetAtPath<Mesh>(f);
                    if (m != null) ts.runtimeMemoryBytes += MeshMemory(m);
                }
            if (only == null && dir == TileDir) _rep.tiles = stats.Values.OrderBy(t => t.tile, StringComparer.Ordinal).ToList();
            return stats;
        }

        /// <summary>Opens the G2 scene of one terrain approach, adds the street tiles, checks colliders, the floating origin and
        /// (A) the clearance over Unity Terrain, and saves it as the G3a scene. The G2 scene file is left unchanged.</summary>
        static void SceneChecks(string mode, WorldGenStreets.Network n, double ox, double oz)
        {
            var scene = EditorSceneManager.OpenScene(mode == "A" ? FPSKitWorldGenG2.SceneA : FPSKitWorldGenG2.SceneB, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().FirstOrDefault(r => r.name.StartsWith("WorldG2"));
            if (root == null) { Check($"G3A-SCENE-{mode}", $"{mode}: the G2 scene has its tile root", false); return; }
            root.name = "WorldG3a " + mode;
            var mat = FPSKitWorldGenG2.VertexColourMaterial("WorldG2VertexColour");
            int backdrop = LayerMask.NameToLayer("Backdrop");
            int colliders = 0, renderers = 0, navMods = 0; double bakeMs = 0;
            foreach (Transform t in root.transform)
            {
                if (!t.name.StartsWith("T_")) continue;
                string tdir = mode == "A" ? TileDirA : TileDir;
                var sm = AssetDatabase.LoadAssetAtPath<Mesh>($"{tdir}/{t.name}_streets.asset");
                var dm = AssetDatabase.LoadAssetAtPath<Mesh>($"{tdir}/{t.name}_streetdeco.asset");
                if (sm == null || dm == null) continue;
                var so = FPSKitWorldGenG2.AddMesh(t.gameObject, "streets", sm, mat, false);
                var b0 = Stopwatch.StartNew();
                Physics.BakeMesh(sm.GetEntityId(), false);
                so.AddComponent<MeshCollider>().sharedMesh = sm;
                bakeMs += b0.Elapsed.TotalMilliseconds;
                var dob = FPSKitWorldGenG2.AddMesh(t.gameObject, "streetdeco", dm, mat, false);
                if (backdrop >= 0) dob.layer = backdrop;
                if (mode == "B") { var ts = _rep.tiles.FirstOrDefault(x => x.tile == t.name); if (ts != null) { ts.colliderBakeMs = b0.Elapsed.TotalMilliseconds; } }
            }
            Physics.SyncTransforms();
            foreach (Transform t in root.transform)
            {
                var st = t.Find("streets"); var dt = t.Find("streetdeco");
                if (st != null) { colliders += st.GetComponents<Collider>().Length; renderers++; }
                if (dt != null) { colliders += dt.GetComponents<Collider>().Length; renderers++; }
                foreach (var c in t.GetComponentsInChildren<Component>(true)) if (c != null && c.GetType().Name.Contains("NavMeshModifier")) navMods++;
            }
            var decoObjs = root.GetComponentsInChildren<Transform>(true).Where(x => x.name == "streetdeco").ToList();
            Check($"G3A-LAYER-{mode}", $"{mode}: detail meshes on the Backdrop layer without colliders; solid street meshes with one MeshCollider each; no NavMeshModifier added",
                  backdrop >= 0 && decoObjs.Count == 9 && decoObjs.All(x => x.gameObject.layer == backdrop && x.GetComponent<Collider>() == null) && colliders == 9 && navMods == 0,
                  $"Backdrop layer {backdrop}; {decoObjs.Count} detail objects; {colliders} colliders on {renderers} street renderers; NavMeshModifiers {navMods}; collider bake {bakeMs:F0} ms");

            // collider = visual surface: rays from above onto points inside the solid pieces (excluding bridge walls)
            var pts = SamplePoints(n, mode == "A");
            var hits = Probe(pts, ox, oz, Vector3.zero);
            double worst = 0; int miss = 0; string worstAt = "";
            for (int k = 0; k < pts.Count; k++)
            {
                if (double.IsNaN(hits[k])) { miss++; continue; }
                double d = Math.Abs(hits[k] - pts[k].y);
                if (d > worst) { worst = d; worstAt = $"{pts[k].id} @ {pts[k].p.x:F1},{pts[k].p.z:F1}"; }
            }
            Check($"G3A-21a-{mode}", $"{mode}: the street collider is the drawn surface (rays from above meet every street, footway and deck sample at its height, <= 3 mm)",
                  miss == 0 && worst <= 0.003, $"{pts.Count} samples, {miss} missed, worst {worst * 1000:F2} mm {worstAt}");

            // floating origin: shift every root as WorldStreamer.ShiftOrigin does, probe the same true points
            var shift = new Vector3(-1234, 0, 777);
            foreach (var r in scene.GetRootGameObjects()) r.transform.position -= shift;
            Physics.SyncTransforms();
            var after = Probe(pts, ox, oz, shift);
            foreach (var r in scene.GetRootGameObjects()) r.transform.position += shift;
            Physics.SyncTransforms();
            double sh = 0; int shMiss = 0;
            for (int k = 0; k < pts.Count; k++) { if (double.IsNaN(after[k]) != double.IsNaN(hits[k])) shMiss++; else if (!double.IsNaN(after[k])) sh = Math.Max(sh, Math.Abs(after[k] - hits[k])); }
            Check($"G3A-21-{mode}", $"{mode}: floating origin: after shifting every root by (-1234, 0, 777) the streets are hit at the same heights (<= 2 mm)",
                  shMiss == 0 && sh <= 0.002, $"{pts.Count} samples, max change {sh * 1000:F3} mm, {shMiss} changed hit/miss");

            if (mode == "A")
            {
                // Option A: its street tiles are draped on Unity Terrain's own triangles (BuildTilesA); Unity stores the heights
                // in 16 bits. Measured: every street sample's clearance over the Unity Terrain surface (draped and deck).
                double minClear = double.MaxValue, maxClear = double.MinValue; string at = ""; int below = 0, nDraped = 0;
                foreach (var p in pts)
                {
                    var world = new Vector3((float)(p.p.x - ox), 0, (float)(p.p.z - oz));
                    var ter = TerrainAt(root, world);
                    if (ter == null) continue;
                    double th = ter.SampleHeight(world) + ter.transform.position.y;
                    double cl = p.y - th; nDraped++;
                    if (cl < minClear) { minClear = cl; at = $"{p.id} @ {p.p.x:F1},{p.p.z:F1}"; }
                    maxClear = Math.Max(maxClear, cl);
                    if (cl < 0) below++;
                }
                Check("G3A-A", "Option A compatibility: no street sample lies below the Unity Terrain surface (A's tiles follow Unity's triangles)", below == 0,
                      $"{nDraped} samples; clearance over Unity Terrain min {minClear * 1000:F1} mm ({at}), max {maxClear * 1000:F1} mm (designed 40 mm for roads, 190 mm for kerbed footways; more on the deck); {below} below");
            }

            var cam = Camera.main;
            if (cam != null) { cam.transform.position = new Vector3(470, 150, 330); cam.farClipPlane = 30000; }
            EditorSceneManager.SaveScene(scene, mode == "A" ? SceneA : SceneB, false);
        }

        static Terrain TerrainAt(GameObject root, Vector3 world)
        {
            foreach (var ter in root.GetComponentsInChildren<Terrain>())
            {
                var p = ter.transform.position; var s = ter.terrainData.size;
                if (world.x >= p.x - 1e-3f && world.x <= p.x + s.x + 1e-3f && world.z >= p.z - 1e-3f && world.z <= p.z + s.z + 1e-3f) return ter;
            }
            return null;
        }

        struct Sample { public string id; public V2 p; public double y; public bool draped; }

        /// <summary>Points inside the solid top pieces (each piece's centre and points 10% in from its corners), with the
        /// height the network gives there.</summary>
        static List<Sample> SamplePoints(WorldGenStreets.Network n, bool unity = false)
        {
            var list = new List<Sample>();
            foreach (var pc in n.Pieces.Where(p => p.kind != "deco" && p.sub != "soffit" && p.sub != "parapet"))
            {
                var c = new V2(pc.poly.Average(q => q.x), pc.poly.Average(q => q.z));
                var ps = new List<V2> { c };
                foreach (var v in pc.poly) ps.Add(v + (c - v) * 0.1);
                foreach (var q in ps)
                {
                    if (!WorldGenStreets.Inside(pc.poly, q)) continue;
                    // only where the tiles are: a gali running past the area's edge has no collider beyond it (56 such points)
                    if (q.x < n.ox || q.x > n.ox + n.size || q.z < n.oz || q.z > n.oz + n.size) continue;
                    // the topmost solid piece at this point decides (a piece under the deck is not what a ray meets)
                    double top = double.MinValue; string id = pc.id; bool draped = pc.rule.drape;
                    foreach (var o in n.Pieces)
                        if (o.kind != "deco" && o.sub != "soffit" && q.x >= o.x0 && q.x <= o.x1 && q.z >= o.z0 && q.z <= o.z1 && WorldGenStreets.Inside(o.poly, q))
                        { double h = n.Height(o.rule, q) + (o.rule.drape && unity ? n.TerrainTri(q.x, q.z, true) - n.TerrainTri(q.x, q.z) : 0); if (h > top) { top = h; id = o.id + "/" + o.sub; draped = o.rule.drape; } }
                    list.Add(new Sample { id = id, p = q, y = top, draped = draped });
                }
            }
            return list;
        }

        static List<double> Probe(List<Sample> pts, double ox, double oz, Vector3 shift)
        {
            var r = new List<double>(pts.Count);
            foreach (var p in pts)
            {
                var from = new Vector3((float)(p.p.x - ox) - shift.x, (float)p.y + 30, (float)(p.p.z - oz) - shift.z);
                r.Add(Physics.Raycast(from, Vector3.down, out var hit, 60) ? hit.point.y : double.NaN);
            }
            return r;
        }

        static void Budgets()
        {
            bool ok = true; var lines = new List<string>();
            foreach (var t in _rep.tiles)
            {
                t.renderers = 2; t.materials = 1; t.colliders = 1;
                bool tOk = t.solidTris <= BudgetSolidTris && t.decoTris <= BudgetDecoTris && t.renderers <= BudgetDraws && t.materials <= BudgetMaterials && t.colliders <= BudgetColliders
                           && t.assetBytes <= BudgetAssetBytes && t.runtimeMemoryBytes <= BudgetMemoryBytes;
                ok &= tOk;
                lines.Add($"{t.tile}{(tOk ? "" : " OVER")}: solid {t.solidTris} tris / {t.solidVerts} verts, detail {t.decoTris} tris / {t.decoVerts} verts ({t.trisByCategory}); " +
                          $"assets {t.assetBytes / 1024} KB, runtime mesh memory {t.runtimeMemoryBytes / 1024} KB; merge {t.mergeMs:F0} ms, collider bake {t.colliderBakeMs:F0} ms");
            }
            // option A's tiles (other diagonal) must fit the same budget
            var overA = _tilesA.Where(t => t.solidTris > BudgetSolidTris || t.decoTris > BudgetDecoTris || t.assetBytes > BudgetAssetBytes || t.runtimeMemoryBytes > BudgetMemoryBytes).Select(t => t.tile).ToList();
            ok &= _tilesA.Count == 9 && overA.Count == 0;
            lines.Add($"option A tiles: {_tilesA.Count}, max solid {(_tilesA.Count > 0 ? _tilesA.Max(t => t.solidTris) : 0)} tris, max detail {(_tilesA.Count > 0 ? _tilesA.Max(t => t.decoTris) : 0)} tris, over: {(overA.Count == 0 ? "none" : string.Join(" ", overA))}");
            Check("G3A-22", $"Budgets per tile (provisional, proposed in G3a): solid <= {BudgetSolidTris} and detail <= {BudgetDecoTris} triangles, <= {BudgetDraws} renderers on {BudgetMaterials} shared material, " +
                  $"{BudgetColliders} collider, assets and runtime mesh memory <= {BudgetAssetBytes >> 20} MB each (option B and option A tiles)", ok && _rep.tiles.Count == 9, string.Join("; ", lines));
            foreach (var l in lines.Take(_rep.tiles.Count)) Measure("tile " + l);
            Estimate($"draw calls per tile: 2 (one per street mesh, one material, no submeshes) before batching; the real figure needs a rendered frame (pending)");
            Estimate($"streets in all 9 tiles: {_rep.tiles.Sum(t => t.solidTris + t.decoTris)} triangles, {_rep.tiles.Sum(t => t.runtimeMemoryBytes) / 1024} KB of mesh memory (computed from the mesh layout: vertex + index buffers, x2 while a CPU copy is kept; GPU allocation pending)");
        }

        // ================================================================== incremental rebuild and recovery

        /// <summary>A local network change (one gali removed, on a copy of the street data) regenerates only the street stages of
        /// the cells that change, then only their tiles; going back regenerates the original output exactly.</summary>
        static void Incremental(WorldGenMap.Map map, WorldGenMap.Frozen frozen, WorldGenTerrain.Source src, List<WorldGen.Cell> cells, WorldGen.Options opt, WorldGenStreets.Network n, double ox, double oz)
        {
            var d2 = WorldGenStreets.LoadData();
            var victim = d2.lanes.Where(l => l.kind == "side lane").OrderBy(l => l.key, StringComparer.Ordinal).Skip(3).First();
            d2.lanes = d2.lanes.Where(l => l != victim).ToArray();
            var n2 = WorldGenStreets.Network.Build(d2, src, map);
            // the cells that must change: any piece or wall present in one network and not the other
            var h1 = new HashSet<string>(n.Pieces.Select(p => p.hash).Concat(n.Walls.Select(w => w.hash)));
            var h2 = new HashSet<string>(n2.Pieces.Select(p => p.hash).Concat(n2.Walls.Select(w => w.hash)));
            var boxes = n.Pieces.Where(p => !h2.Contains(p.hash)).Select(p => (p.x0, p.z0, p.x1, p.z1))
                .Concat(n2.Pieces.Where(p => !h1.Contains(p.hash)).Select(p => (p.x0, p.z0, p.x1, p.z1)))
                .Concat(n.Walls.Where(w => !h2.Contains(w.hash)).Select(w => (w.x0, w.z0, w.x1, w.z1)))
                .Concat(n2.Walls.Where(w => !h1.Contains(w.hash)).Select(w => (w.x0, w.z0, w.x1, w.z1))).ToList();
            var expect = cells.Where(c => { var (x0, z0, x1, z1) = c.Bounds; return boxes.Any(b => b.Item3 > x0 - 1e-6 && b.Item1 < x1 + 1e-6 && b.Item4 > z0 - 1e-6 && b.Item2 < z1 + 1e-6); }).Select(c => c.Name).ToHashSet();

            string root = Path.Combine(ProjectRoot, "Temp", "WorldGenG3a", "edit-gali");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            FPSKitWorldGenG2.CopyDir(opt.Store.Root, root);
            WorldGenStreets.Use(map, src, n2);
            WorldGen.Report r;
            var o2 = new WorldGen.Options { Store = new WorldGen.Store(root), Map = map, Frozen = frozen, Cells = cells, Workers = 2, Terrain = src, Log = s => { } };
            try { r = WorldGen.Run(o2); } finally { WorldGenStreets.Use(map, src, null); }
            var regen = r.regenerated.Select(s => (stage: s.Split('/')[0], cell: s.Split('/')[1])).ToList();
            var regenCells = regen.Select(x => x.cell).ToHashSet();
            // G3b (2026-12-14): the placement stages read the street output (door heights), so they follow the same cells
            bool onlyStreets = regen.All(x => StreetStages.Contains(x.stage) || x.stage == "placements" || x.stage == "plinths");
            var tiles = cells.Where(c => regenCells.Contains(c.Name)).Select(c => c.Tile).ToHashSet();
            var sw = Stopwatch.StartNew();
            var rebuilt = BuildTiles(o2, cells, n2, src, ox, oz, tiles, OutRoot + "/incremental");
            double tileMs = sw.Elapsed.TotalMilliseconds;
            AssetDatabase.DeleteAsset(OutRoot + "/incremental");
            Check("G3A-19", "Incremental rebuild: removing one gali regenerates only the street stages (and the G3b placement stages that read them) of the cells it touches, and only their tiles",
                  r.ok && regen.Count > 0 && onlyStreets && regenCells.SetEquals(expect) && rebuilt.Count == tiles.Count && tiles.Count < 9,
                  $"gali {victim.key}: {regen.Count} cell stages ({string.Join(" ", regen.Select(x => x.stage + "/" + x.cell))}); expected cells {string.Join(" ", expect.OrderBy(x => x))}; " +
                  $"{tiles.Count} of 9 tiles rebuilt in {tileMs:F0} ms; G2 stages regenerated: {regen.Count(x => G2Stages.Contains(x.stage))}");
            var back = WorldGen.Run(new WorldGen.Options { Store = new WorldGen.Store(root), Map = map, Frozen = frozen, Cells = cells, Workers = 2, Terrain = src, Log = s => { } });
            Check("G3A-19b", "Undoing the change regenerates the original output exactly", back.ok && back.outputHash == _rep.outputHash, $"{back.generated} regenerated; {Short(back.outputHash)}");
        }

        /// <summary>A crash after an output is written but before its checkpoint, inside the street stages; the rerun resumes.</summary>
        static void Crash(WorldGenMap.Map map, WorldGenMap.Frozen frozen, WorldGenTerrain.Source src, List<WorldGen.Cell> cells, string cleanHash)
        {
            int after = cells.Count * G2Stages.Length + 20;
            var oc = new WorldGen.Options { Store = new WorldGen.Store(TestRoot("crash")), Map = map, Frozen = frozen, Cells = cells, Workers = 2, Terrain = src, Log = s => { }, Crash = WorldGen.CrashPoint.AfterOutputBeforeManifest, CrashAfter = after };
            bool crashed = false; try { WorldGen.Run(oc); } catch (WorldGen.SimulatedCrash) { crashed = true; }
            var rc = WorldGen.Run(new WorldGen.Options { Store = oc.Store, Map = map, Frozen = frozen, Cells = cells, Workers = 2, Terrain = src, Log = s => { } });
            Check("G3A-20", "Interrupted generation inside the street stages resumes and ends identical", crashed && rc.ok && rc.outputHash == cleanHash && rc.skipped >= after - 1,
                  $"crash after {after} cell stages; resume skipped {rc.skipped}, generated {rc.generated}");
        }
    }
}
#endif
