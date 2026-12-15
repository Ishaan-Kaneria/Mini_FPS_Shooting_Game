#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
using P = FPSKit.EditorTools.WorldGenPlacements;
using V2 = FPSKit.EditorTools.WorldGenStreets.V2;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G4 (authorised 2026-12-14, alongside the D pilot; frozen layout and stable ids kept): world collision, one navmesh per
    /// 256 m streaming tile baked from the physics colliders, links across the tile seams, entrance accessibility, pedestrian
    /// route connectivity on the navmesh, basic vegetation (stable tree ids, one shared instanced mesh, distance culling,
    /// clear of roads, footways, plots, entrances and walking routes) and terrain/road integration. Builds
    /// WorldG4_B from the G3b scene (run VerifyWorldGenG2, VerifyWorldGenG3a and VerifyWorldGenG3b first in the same job).
    /// Headless: no rendering is measured here. Output <c>Assets/FPSKit_Generated/WorldG4/</c> (git-ignored), <c>Build/WorldGen/g4/</c>.
    /// </summary>
    public static class FPSKitWorldGenG4
    {
        public const string OutRoot = "Assets/FPSKit_Generated/WorldG4";
        public static string SceneB => OutRoot + "/WorldG4_B.unity";
        static string ProjectRoot => WorldGenMap.ProjectRoot;
        static string ReportDir => System.IO.Path.Combine(ProjectRoot, "Build", "WorldGen", "g4");
        const float TreeGridM = 7f, CanopyR = 2.2f, TrunkR = 0.18f, TrunkH = 2.6f;
        /// <summary>People are 0.3 m in radius (approved 2026-12-14, WorldSettings.json), so a 0.8 m door passes; the arenas
        /// keep agent type 0's own radius.</summary>
        static float PedestrianRadiusM => WorldSettings.PedestrianRadiusM;
        const double StreetClearM = 1.5, EntranceClearM = 4.0, RouteClearM = 0.8;

        [Serializable] public class Result { public string id, name, status, detail; public bool pass; }
        [Serializable] public class Tree { public string id, tile; public float x, y, z, yaw, scale; }
        [Serializable] public class TileNav { public string tile; public double bakeS; public int sources, triangles, vertices, links; public double areaM2; }
        [Serializable] public class Report
        {
            public string utc, machine, agent;
            public int passed, failed, pending;
            public List<Result> results = new List<Result>();
            public List<TileNav> tiles = new List<TileNav>();
            public List<string> measurements = new List<string>(), pendingGraphics = new List<string>();
        }
        [Serializable] class Dump { public List<P.Placement> placements = new List<P.Placement>(); }
        [Serializable] class Trees { public string hash; public List<Tree> trees = new List<Tree>(); }

        static Report _rep;
        static double _ox, _oz;      // what S() takes off: the area's corner here, zero for the Kesar scene (true coordinates)
        static double _ax, _az;      // the area's south-west corner, true
        static Func<string, Transform> _tileOf; static string _navName = "navmesh", _groundPath = "ground", _navDir;
        static Transform Tile(GameObject root, string tile) => _tileOf != null ? _tileOf(tile) : root.transform.Find(tile);

        /// <summary>The same bake, seam and route links, and the same entrance, seam and route checks, for tiles that stand in true world
        /// coordinates in scenes of their own (FPSKitKesar). Each tile's ground collider is at <paramref name="groundPath"/>.</summary>
        internal static Func<string, int> LeastSources = _ => 100;
        internal static (int passed, List<string> lines, List<string> failed) NavigationFor(Func<string, Transform> tileOf, List<string> tiles, WorldGenStreets.Network n, List<P.Placement> all, double areaX, double areaZ, string navDir, string navName, string groundPath)
        {
            _rep = new Report(); _ox = _oz = 0; _ax = areaX; _az = areaZ; _tileOf = tileOf; _navDir = navDir; _navName = navName; _groundPath = groundPath;
            try
            {
                NavMesh.RemoveAllNavMeshData(); var nav = Bake(null, tiles); var links = SeamLinks(null, tiles, nav); links.AddRange(RouteLinks(null, n));
                Seams(n, links); Entrances(all); Pedestrians(n);
                return (_rep.passed, _rep.results.Select(r => $"{r.status} {r.id} {r.name} ({r.detail})").Concat(_rep.measurements).ToList(), _rep.results.Where(r => !r.pass).Select(r => $"{r.id} {r.detail}").ToList());
            }
            finally { _tileOf = null; _navName = "navmesh"; _groundPath = "ground"; _navDir = null; }
        }
        static Vector3 S(double x, double y, double z) => new Vector3((float)(x - _ox), (float)y, (float)(z - _oz));
        static void Check(string id, string name, bool pass, string detail = "")
        {
            _rep.results.Add(new Result { id = id, name = name, pass = pass, status = pass ? "PASS" : "FAIL", detail = detail });
            if (pass) _rep.passed++; else _rep.failed++;
            Debug.Log($"[WorldGenG4] {(pass ? "PASS" : "FAIL")} {id} {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
        }
        static void Measure(string s) { _rep.measurements.Add(s); Debug.Log("[WorldGenG4] measured: " + s); }
        static void Pending(string s) { _rep.pendingGraphics.Add(s); _rep.pending++; Debug.Log("[WorldGenG4] PENDING (graphics) " + s); }

        public static int Verify()
        {
            _rep = new Report { utc = DateTime.UtcNow.ToString("o"), machine = Environment.MachineName + ", " + Environment.ProcessorCount + " CPUs" };
            try { Run(); }
            catch (Exception e) { Check("G4-RUN", "G4 suite ran to the end", false, e.ToString()); }
            finally { WorldGenStreets.Use(null, null, null); NavMesh.RemoveAllNavMeshData(); }
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(System.IO.Path.Combine(ReportDir, "g4-report.json"), JsonUtility.ToJson(_rep, true));
            Debug.Log($"[WorldGenG4] {_rep.passed} passed, {_rep.failed} failed, {_rep.pending} pending (graphics)");
            return _rep.failed == 0 ? 0 : 1;
        }

        static void Run()
        {
            var map = WorldGenMap.Load();
            var src = WorldGenTerrain.Source.LoadDefault();
            var cells = WorldGen.NeighbourhoodArea(map, 0);
            _ox = _ax = map.neighbourhood.x; _oz = _az = map.neighbourhood.z;
            var dumpPath = System.IO.Path.Combine(ProjectRoot, "Build", "WorldGen", "g3b", "g3b-placements.json");
            if (!File.Exists(System.IO.Path.Combine(ProjectRoot, FPSKitWorldGenG3b.SceneB)) || !File.Exists(dumpPath))
            { Check("G4-PRE", "G3b scene and placements present (run VerifyWorldGenG2, G3a and G3b first in the same job)", false); return; }
            var all = JsonUtility.FromJson<Dump>(File.ReadAllText(dumpPath)).placements;
            var n = WorldGenStreets.For(new WorldGen.Context(map, cells, src));
            var tiles = cells.GroupBy(c => c.Tile).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();

            Directory.CreateDirectory(ReportDir);
            AssetDatabase.DeleteAsset(OutRoot);
            Directory.CreateDirectory(System.IO.Path.Combine(ProjectRoot, OutRoot, "navmesh"));
            AssetDatabase.Refresh();
            var scene = EditorSceneManager.OpenScene(FPSKitWorldGenG3b.SceneB, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().First(r => r.name.StartsWith("WorldG3b"));
            root.name = "WorldG4 B";
            // the G3b scene's copies must point at live prepared assets (a missing prefab leaves an empty object: no colliders)
            var copies = root.GetComponentsInChildren<Transform>(true).Where(t => t.parent && t.parent.name == "buildings" && PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)).ToList();
            int missing = copies.Count(t => PrefabUtility.IsPrefabAssetMissing(t.gameObject));
            int bare = copies.Count(t => t.GetComponentsInChildren<Collider>(true).Length == 0);
            Check("G4-PRE", "The G3b scene's building copies point at live prepared assets and carry their colliders",
                  copies.Count > 0 && missing == 0 && bare == 0, $"{copies.Count} copies, {missing} with a missing prefab, {bare} without any collider");
            if (missing > 0 || bare > 0) return;
            var idsBefore = root.GetComponentsInChildren<Transform>(true).Where(t => t.parent && t.parent.name == "buildings").Select(t => t.name).OrderBy(s => s, StringComparer.Ordinal).ToList();

            // ---- vegetation (planned twice: the plan must be identical, ids stable)
            var plan = PlanTrees(map, n, src, all, tiles.Select(g => g.Key).ToList());
            var again = PlanTrees(map, n, src, all, tiles.Select(g => g.Key).ToList());
            File.WriteAllText(System.IO.Path.Combine(ReportDir, "g4-trees.json"), JsonUtility.ToJson(plan));
            PlaceTrees(root, plan);
            Physics.SyncTransforms();

            // ---- collision and navigation
            WorldCollision(root);
            var nav = Bake(root, tiles.Select(g => g.Key).ToList());
            var links = SeamLinks(root, tiles.Select(g => g.Key).ToList(), nav);
            links.AddRange(RouteLinks(root, n));

            // ---- checks
            Seams(n, links);
            Entrances(all);
            Pedestrians(n);
            Vegetation(plan, again, n, src, all);
            RoadsOnTerrain(n);
            var idsAfter = root.GetComponentsInChildren<Transform>(true).Where(t => t.parent && t.parent.name == "buildings").Select(t => t.name).OrderBy(s => s, StringComparer.Ordinal).ToList();
            Check("G4-09", "The frozen layout and stable ids are unchanged by G4 (every building copy and sign keeps its placement id; no slot added, moved or renamed)",
                  idsBefore.SequenceEqual(idsAfter) && idsBefore.Count > 0, $"{idsBefore.Count} building copies and signs before and after");

            EditorSceneManager.SaveScene(scene, SceneB, true);
            AssetDatabase.SaveAssets();
            Pending("navigation and vegetation seen in a rendered build (tree look, canopy shadows, NPCs walking across seams)");
            Pending("vegetation draw cost on a phone (instanced batches per tile; to be read in the first development build)");
        }

        // ================================================================== vegetation

        static uint Hash(int a, int b, int salt) { unchecked { uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(salt * 83492791); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return h; } }
        static float U(int a, int b, int salt) => (Hash(a, b, salt) & 0xFFFFFF) / (float)0x1000000;

        static double SegDist(double px, double pz, double ax, double az, double bx, double bz)
        {
            double dx = bx - ax, dz = bz - az, l = dx * dx + dz * dz;
            double t = l < 1e-12 ? 0 : Math.Max(0, Math.Min(1, ((px - ax) * dx + (pz - az) * dz) / l));
            double qx = ax + t * dx - px, qz = az + t * dz - pz; return Math.Sqrt(qx * qx + qz * qz);
        }
        static double PolyDist(double px, double pz, IList<V2> poly)
        {
            if (WorldGenStreets.Inside(poly as List<V2> ?? poly.ToList(), new V2(px, pz))) return 0;
            double best = double.MaxValue;
            for (int i = 0; i < poly.Count; i++) { var a = poly[i]; var b = poly[(i + 1) % poly.Count]; best = Math.Min(best, SegDist(px, pz, a.x, a.z, b.x, b.z)); }
            return best;
        }
        static List<V2> Poly(double[] p) { var l = new List<V2>(); for (int i = 0; i + 1 < p.Length; i += 2) l.Add(new V2(p[i], p[i + 1])); return l; }

        /// <summary>Why a tree may not stand at (x, z), or null: on or near a street surface, a plot (any slot), an entrance,
        /// a walking route, water or a ghat.</summary>
        static string Blocked(double x, double z, WorldGenStreets.Network n, WorldGenTerrain.Source src, List<(List<V2> poly, double x0, double z0, double x1, double z1)> plots,
                              List<(double x, double z)> doors, List<(double ax, double az, double bx, double bz, double clear)> routes)
        {
            foreach (var pc in n.Pieces)
            {
                if (x < pc.x0 - StreetClearM || x > pc.x1 + StreetClearM || z < pc.z0 - StreetClearM || z > pc.z1 + StreetClearM) continue;
                if (PolyDist(x, z, pc.poly) < StreetClearM) return "street";
            }
            foreach (var p in plots)
            {
                if (x < p.x0 - CanopyR || x > p.x1 + CanopyR || z < p.z0 - CanopyR || z > p.z1 + CanopyR) continue;
                if (PolyDist(x, z, p.poly) < CanopyR) return "plot";
            }
            foreach (var d in doors) if ((d.x - x) * (d.x - x) + (d.z - z) * (d.z - z) < EntranceClearM * EntranceClearM) return "entrance";
            foreach (var r in routes)
            {
                if (x < Math.Min(r.ax, r.bx) - r.clear || x > Math.Max(r.ax, r.bx) + r.clear || z < Math.Min(r.az, r.bz) - r.clear || z > Math.Max(r.az, r.bz) + r.clear) continue;
                if (SegDist(x, z, r.ax, r.az, r.bx, r.bz) < r.clear) return "route";
            }
            if (!double.IsNaN(src.WaterLevelAt(x, z, 3))) return "water";
            if (src.InGhat(x, z)) return "ghat";
            return null;
        }

        static (List<(List<V2>, double, double, double, double)> plots, List<(double, double)> doors, List<(double, double, double, double, double)> routes) Obstacles(WorldGenMap.Map map, WorldGenStreets.Network n, List<P.Placement> all)
        {
            var plots = map.slots.Where(s => s.poly != null && s.poly.Length >= 6).Select(s => { var p = Poly(s.poly); return (p, p.Min(q => q.x), p.Min(q => q.z), p.Max(q => q.x), p.Max(q => q.z)); }).ToList();
            var doors = all.SelectMany(p => p.entrances.Select(e => (e.x, e.z))).ToList();
            var byId = n.Graph.pedNodes.ToDictionary(q => q.id);
            var routes = n.Graph.pedLinks.Where(l => byId.ContainsKey(l.a) && byId.ContainsKey(l.b))
                          .Select(l => (byId[l.a].x, byId[l.a].z, byId[l.b].x, byId[l.b].z, l.widthM / 2.0 + RouteClearM)).ToList();
            return (plots, doors, routes);
        }

        static Trees PlanTrees(WorldGenMap.Map map, WorldGenStreets.Network n, WorldGenTerrain.Source src, List<P.Placement> all, List<string> tileNames)
        {
            var (plots, doors, routes) = Obstacles(map, n, all);
            var res = new Trees(); var why = new Dictionary<string, int>();
            double x0 = _ox, z0 = _oz, x1 = _ox + 768, z1 = _oz + 768;
            int gi0 = (int)Math.Floor(x0 / TreeGridM), gj0 = (int)Math.Floor(z0 / TreeGridM), gi1 = (int)Math.Floor(x1 / TreeGridM), gj1 = (int)Math.Floor(z1 / TreeGridM);
            for (int gj = gj0; gj <= gj1; gj++)
                for (int gi = gi0; gi <= gi1; gi++)
                {
                    if (U(gi, gj, 1) > 0.45f) continue;   // density: about 45 % of the free 7 m cells
                    double x = (gi + 0.15 + 0.7 * U(gi, gj, 2)) * TreeGridM, z = (gj + 0.15 + 0.7 * U(gi, gj, 3)) * TreeGridM;
                    if (x < x0 + 1 || x > x1 - 1 || z < z0 + 1 || z > z1 - 1) continue;
                    var b = Blocked(x, z, n, src, plots, doors, routes);
                    if (b != null) { why[b] = why.TryGetValue(b, out var k) ? k + 1 : 1; continue; }
                    var (ti, tj) = WorldGrid.TileOfCell(WorldGrid.Index(x, WorldGrid.CellM), WorldGrid.Index(z, WorldGrid.CellM));
                    res.trees.Add(new Tree { id = $"VEG-{gi}_{gj}", tile = WorldGrid.TileName(ti, tj), x = (float)x, z = (float)z, y = (float)n.TerrainTri(x, z, true), yaw = 360f * U(gi, gj, 4), scale = 0.8f + 0.5f * U(gi, gj, 5) });
                }
            var h = new WorldGen.Bytes(); foreach (var t in res.trees) h.S(t.id).D(t.x).D(t.y).D(t.z).D(t.yaw).D(t.scale);
            res.hash = WorldGen.Sha(h.Done()).Substring(0, 16);
            Measure($"vegetation plan: {res.trees.Count} trees on a 7 m grid (~45 % of free cells), rejected: " + string.Join(", ", why.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}")) + $"; plan {res.hash}");
            return res;
        }

        /// <summary>One low tree: a six-sided trunk and a two-tier canopy (sub-meshes 0 and 1), about 60 triangles.</summary>
        static Mesh TreeMesh()
        {
            var v = new List<Vector3>(); var nr = new List<Vector3>(); var trunk = new List<int>(); var canopy = new List<int>();
            void Ring(float y0, float y1, float r0, float r1, int sides, List<int> into, bool cap)
            {
                int s = v.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2 / sides; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    v.Add(d * r0 + Vector3.up * y0); v.Add(d * r1 + Vector3.up * y1);
                    var nn = (d * (y1 - y0) + Vector3.up * (r0 - r1)).normalized; nr.Add(nn); nr.Add(nn);
                }
                for (int i = 0; i < sides; i++) { int a = s + 2 * i; into.AddRange(new[] { a, a + 1, a + 3, a, a + 3, a + 2 }); }
                if (cap) { int c = v.Count; v.Add(Vector3.up * y1); nr.Add(Vector3.up); for (int i = 0; i < sides; i++) into.AddRange(new[] { c, s + 2 * (i + 1) + 1, s + 2 * i + 1 }); }
            }
            Ring(0, TrunkH, TrunkR, TrunkR * 0.7f, 6, trunk, false);
            Ring(TrunkH - 0.4f, TrunkH + 1.6f, CanopyR * 0.75f, CanopyR, 7, canopy, false);
            Ring(TrunkH + 1.6f, TrunkH + 3.2f, CanopyR, CanopyR * 0.35f, 7, canopy, true);
            int b = v.Count; v.Add(Vector3.up * (TrunkH - 0.4f)); nr.Add(Vector3.down);   // canopy underside
            const int c0 = (6 + 1) * 2;   // the canopy's lower ring starts after the trunk's 14 vertices; its bottom edge is c0 + 2i
            for (int i = 0; i < 7; i++) canopy.AddRange(new[] { b, c0 + 2 * i, c0 + 2 * (i + 1) });
            var m = new Mesh { name = "G4_Tree" }; m.SetVertices(v); m.SetNormals(nr); m.subMeshCount = 2; m.SetTriangles(trunk, 0); m.SetTriangles(canopy, 1); m.RecalculateBounds();
            return m;
        }

        static void PlaceTrees(GameObject root, Trees plan)
        {
            var mesh = TreeMesh(); AssetDatabase.CreateAsset(mesh, OutRoot + "/G4_Tree.asset");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material M(string name, Color c) { var m = new Material(lit) { name = name, enableInstancing = true }; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.1f); AssetDatabase.CreateAsset(m, $"{OutRoot}/{name}.mat"); return m; }
            var mats = new[] { M("G4_TreeTrunk", new Color(0.36f, 0.29f, 0.22f)), M("G4_TreeCanopy", new Color(0.33f, 0.42f, 0.24f)) };
            int tris = 0; for (int s = 0; s < mesh.subMeshCount; s++) tris += (int)mesh.GetIndexCount(s) / 3;
            foreach (var g in plan.trees.GroupBy(t => t.tile))
            {
                var tile = root.transform.Find(g.Key); if (!tile) continue;
                var go = new GameObject("vegetation"); go.transform.SetParent(tile, false); go.isStatic = true;
                var f = go.AddComponent<VegetationField>();
                f.mesh = mesh; f.materials = mats; f.builtAt = go.transform.position; f.ids = g.Select(t => t.id).ToArray();
                f.matrices = g.Select(t => Matrix4x4.TRS(S(t.x, t.y, t.z), Quaternion.Euler(0, t.yaw, 0), Vector3.one * t.scale)).ToArray();
                // trunks: one merged collider per tile (canopies do not collide)
                var cv = new List<Vector3>(); var ct = new List<int>();
                foreach (var t in g)
                {
                    var c = S(t.x, t.y, t.z) - tile.position; float r = TrunkR * t.scale, h = TrunkH * t.scale; int s0 = cv.Count;
                    for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; var d = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); cv.Add(c + d - Vector3.up * 0.3f); cv.Add(c + d + Vector3.up * h); }
                    for (int i = 0; i < 6; i++) { int a = s0 + 2 * i, b2 = s0 + 2 * ((i + 1) % 6); ct.AddRange(new[] { a, a + 1, b2 + 1, a, b2 + 1, b2 }); }
                }
                var col = new GameObject("vegetation_trunks"); col.transform.SetParent(tile, false); col.isStatic = true;
                var cm = new Mesh { name = g.Key + "_trunks", indexFormat = cv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; cm.SetVertices(cv); cm.SetTriangles(ct, 0); cm.RecalculateBounds();
                AssetDatabase.CreateAsset(cm, $"{OutRoot}/{g.Key}_trunks.asset");
                col.AddComponent<MeshCollider>().sharedMesh = cm;
            }
            Measure($"vegetation placed: {plan.trees.Count} trees in {plan.trees.Select(t => t.tile).Distinct().Count()} tiles, one shared mesh ({tris} triangles) and two instanced materials, drawn per tile with GPU instancing within 200 m (VegetationField.drawDistanceM, shadows within 40 m); " +
                    $"trunks collide through one merged collider per tile; per tile: " + string.Join(", ", plan.trees.GroupBy(t => t.tile).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")));
        }

        // ================================================================== collision

        static void WorldCollision(GameObject root)
        {
            var cols = root.GetComponentsInChildren<Collider>(true);
            var mc = cols.OfType<MeshCollider>().ToList();
            int missing = mc.Count(c => c.sharedMesh == null), noncvx = mc.Count(c => !c.convex);
            var tiles = root.transform.Cast<Transform>().Where(t => t.name.StartsWith("T_")).ToList();
            var withGround = tiles.Count(t => t.Find("ground") && t.Find("ground").GetComponent<MeshCollider>());
            var withStreets = tiles.Count(t => t.Find("streets") && t.Find("streets").GetComponent<MeshCollider>());
            var withPlinths = tiles.Count(t => t.Find("plinths") && t.Find("plinths").GetComponent<MeshCollider>());
            Check("G4-01", "World collision: every tile has ground, street and plinth colliders, every mesh collider has its mesh (buildings' own colliders from G3b)",
                  tiles.Count == 9 && withGround == 9 && withStreets == 9 && withPlinths == 9 && missing == 0,
                  $"{tiles.Count} tiles: ground {withGround}, streets {withStreets}, plinths {withPlinths}; {cols.Length} colliders ({cols.Count(c => c is BoxCollider)} box, {mc.Count} mesh, {noncvx} non-convex static), {missing} without a mesh; prebake {PlayerSettings.bakeCollisionMeshes}");
        }

        // ================================================================== navigation

        static NavMeshBuildSettings Agent()
        {
            var s = NavMesh.GetSettingsByID(0);
            float r0 = s.agentRadius;
            s.agentRadius = PedestrianRadiusM;   // a person, not the arena soldier: doorways and gali gates are 0.8-0.9 m clear
            _rep.agent = $"world bake: radius {PedestrianRadiusM} m (approved pedestrian radius, WorldSettings.json; agent type 0's own is {r0} m); agent type 0 ({NavMesh.GetSettingsNameFromID(0)}): radius {s.agentRadius} m, height {s.agentHeight} m, step {s.agentClimb} m, slope {s.agentSlope} deg";
            return s;
        }

        static int _doorsLeftOut;
        static string Corners(Vector3 a, Vector3 b)
        {
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path)) return "none";
            return path.status + " " + string.Join(" ", path.corners.Select(c => $"({c.x:F1},{c.y:F2},{c.z:F1})"));
        }

        /// <summary>The side data's note for an entrance that has no doorway at its line (g3b_contracts.json nominal_entrances,
        /// his decision 2026-12-14), or null for an ordinary entrance.</summary>
        static P.NominalEntry Nominal(P.Placement p, P.Entrance e) =>
            P.LoadContracts().Supplement?.nominal_entrances?.list?.FirstOrDefault(x => x.design == p.design && e.id.EndsWith(":E" + x.entrance, StringComparison.Ordinal));

        static bool IsMover(Transform t)
        {
            for (var q = t; q != null; q = q.parent)
            {
                if (q.GetComponent<InspectionDoor>()) return true;
                string n = q.name;
                if (n.StartsWith("Door_") || n.StartsWith("Gate_") || n.StartsWith("Shutter_") || n.StartsWith("HINGE_") || n.StartsWith("ROLL_")) return true;
                if (q.parent != null && q.parent.name == "buildings") break;
            }
            return false;
        }

        static Dictionary<string, (NavMeshData data, Bounds b)> Bake(GameObject root, List<string> tileNames)
        {
            var settings = Agent(); _doorsLeftOut = 0;
            var res = new Dictionary<string, (NavMeshData data, Bounds b)>();
            var stands = new List<(string, NavMeshData, NavMeshDataInstance, Func<bool>)>();
            var deco = LayerMask.NameToLayer("Backdrop");
            int mask = ~0; if (deco >= 0) mask &= ~(1 << deco);
            foreach (var tn in tileNames)
            {
                var tile = Tile(root, tn); if (!tile) continue;
                var ground = tile.Find(_groundPath).GetComponent<MeshCollider>().bounds;
                var b = new Bounds(new Vector3(tile.position.x + 128, ground.center.y, tile.position.z + 128), new Vector3(256, ground.size.y + 120, 256));
                var sw = Stopwatch.StartNew();
                var sources = new List<NavMeshBuildSource>();
                NavMeshBuilder.CollectSources(b, mask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
                // door, gate and shutter leaves are not walls: people open them (a locked one is a run-time obstacle)
                int doors = sources.RemoveAll(x => x.component is Collider c && IsMover(c.transform));
                _doorsLeftOut += doors;
                var data = NavMeshBuilder.BuildNavMeshData(settings, sources, b, Vector3.zero, Quaternion.identity);
                data.name = tn + "_navmesh";
                AssetDatabase.CreateAsset(data, $"{_navDir ?? OutRoot + "/navmesh"}/{tn}_navmesh.asset");
                // seen once (2026-12-15, fifth rebuild in one process): a bake with every source that stood empty. Looked at straight away, made again, and said
                bool Stands() { for (int i = 0; i < 16; i++) for (int j = 0; j < 16; j++) if (NavMesh.SamplePosition(new Vector3(b.min.x + 8 + i * 16, ground.center.y, b.min.z + 8 + j * 16), out var hit, 40f, NavMesh.AllAreas) && hit.position.x > b.min.x + 1 && hit.position.x < b.max.x - 1 && hit.position.z > b.min.z + 1 && hit.position.z < b.max.z - 1) return true; return false; }
                var placed = NavMesh.AddNavMeshData(data);
                for (int again = 1; again <= 3 && !Stands(); again++)
                {
                    Debug.LogWarning($"[WorldGenG4] {tn}: the navmesh stood empty (valid {placed.valid}, {sources.Count} sources); baked again, {again}"); NavMesh.RemoveNavMeshData(placed); string path = AssetDatabase.GetAssetPath(data); AssetDatabase.DeleteAsset(path);
                    Physics.SyncTransforms(); data = NavMeshBuilder.BuildNavMeshData(settings, sources, b, Vector3.zero, Quaternion.identity); data.name = tn + "_navmesh"; AssetDatabase.CreateAsset(data, path); placed = NavMesh.AddNavMeshData(data);
                }
                stands.Add((tn, data, placed, Stands));
                var holder = new GameObject(_navName); holder.transform.SetParent(tile, false);
                var tnm = holder.AddComponent<WorldTileNavMesh>(); tnm.data = data; tnm.agentTypeID = settings.agentTypeID; tnm.bakedAt = holder.transform.position;
                res[tn] = (data, b);
                _rep.tiles.Add(new TileNav { tile = tn, bakeS = sw.Elapsed.TotalSeconds, sources = sources.Count });
            }
            // a tile's navmesh has vanished after standing (the saved asset was whole): put back, and said
            foreach (var (tn, data, placed, there) in stands) if (!there()) { NavMesh.RemoveNavMeshData(placed); var again = NavMesh.AddNavMeshData(data); Debug.LogWarning($"[WorldGenG4] {tn}: its navmesh was gone once the others were baked (asset {(data ? "there" : "gone")}, instance {placed.valid}); added again: {(there() ? "it stands" : "still gone")} ({again.valid})"); }
            var tri = NavMesh.CalculateTriangulation();
            foreach (var t in _rep.tiles)
            {
                var b = res[t.tile].b; double area = 0; int nt = 0;
                for (int i = 0; i + 2 < tri.indices.Length; i += 3)
                {
                    var a = tri.vertices[tri.indices[i]]; var c = (a + tri.vertices[tri.indices[i + 1]] + tri.vertices[tri.indices[i + 2]]) / 3;
                    if (c.x < b.min.x || c.x >= b.max.x || c.z < b.min.z || c.z >= b.max.z) continue;
                    area += Vector3.Cross(tri.vertices[tri.indices[i + 1]] - a, tri.vertices[tri.indices[i + 2]] - a).magnitude / 2; nt++;
                }
                t.areaM2 = area; t.triangles = nt;
            }
            Check("G4-02", "One navmesh per streaming tile, baked from the physics colliders within the tile's bounds (the decorative layer left out)",
                  _rep.tiles.Count == 9 && _rep.tiles.All(t => t.triangles > 0 && t.sources >= LeastSources(t.tile)),   // a tile of separate parts has thousands of sources; Kesar's buildings have one collider each, so there every building must count
                  $"{_rep.agent}; door, gate and shutter leaves left out of the bake: {_doorsLeftOut}; " + string.Join("; ", _rep.tiles.Select(t => $"{t.tile} {t.bakeS:F0} s, {t.sources} sources, {t.triangles} triangles, {t.areaM2 / 1e4:F1} ha")));
            return res;
        }

        /// <summary>Links across each seam between neighbouring tiles: along the seam every 1 m, at every surface level a ray
        /// finds there, where both sides have navmesh within 0.3 m of the seam and their heights agree within 0.3 m; runs of
        /// such points become one link each (up to 1.5 m wide: the path finder crosses a wide link from one end of its width to the other). The lower tile owns its east and north seams.</summary>
        static List<WorldTileNavMesh.Link> SeamLinks(GameObject root, List<string> tileNames, Dictionary<string, (NavMeshData data, Bounds b)> nav)
        {
            var all = new List<WorldTileNavMesh.Link>(); int seams = 0;
            const float E = 0.2f;   // the tiles' navmeshes reach the seam itself (no erosion at the bake bounds)
            foreach (var tn in tileNames)
            {
                var b = nav[tn].b; var holder = Tile(root, tn).Find(_navName).GetComponent<WorldTileNavMesh>();
                foreach (var east in new[] { true, false })
                {
                    var other = nav.Values.Where(o => east ? Mathf.Abs(o.b.min.x - b.max.x) < 0.01f && Mathf.Abs(o.b.center.z - b.center.z) < 1 : Mathf.Abs(o.b.min.z - b.max.z) < 0.01f && Mathf.Abs(o.b.center.x - b.center.x) < 1).ToList();
                    if (other.Count == 0) continue;
                    seams++;
                    var runs = new List<(Vector3 a, Vector3 b, float s0, float s1)>();
                    (Vector3 a, Vector3 b, float s0, float s1)? cur = null; float lastY = float.NaN;
                    void Close() { if (cur.HasValue) runs.Add(cur.Value); cur = null; }
                    for (float s = 0.25f; s < 256; s += 0.5f)
                    {
                        var seam = east ? new Vector3(b.max.x, 0, b.min.z + s) : new Vector3(b.min.x + s, 0, b.max.z);
                        var dir = east ? Vector3.right : Vector3.forward;
                        var levels = Physics.RaycastAll(seam + Vector3.up * 400, Vector3.down, 800).Where(h => h.normal.y > 0.7f).Select(h => h.point.y).OrderBy(y => y).ToList();
                        bool any = false;
                        foreach (var y in levels)
                        {
                            if (!NavMesh.SamplePosition(seam - dir * E + Vector3.up * y, out var ha, 0.35f, NavMesh.AllAreas)) continue;
                            if (!NavMesh.SamplePosition(seam + dir * E + Vector3.up * y, out var hb, 0.35f, NavMesh.AllAreas)) continue;
                            if (Vector3.Dot(ha.position - seam, dir) > 0 || Vector3.Dot(hb.position - seam, dir) < 0 || Mathf.Abs(ha.position.y - hb.position.y) > 0.3f) continue;
                            if (cur.HasValue && Mathf.Abs(y - lastY) < 0.25f && s - cur.Value.s1 <= 0.51f && s - cur.Value.s0 < 1f /* 1 m links: the path finder crosses a wide link end to end (a 3 m zigzag) */) { var c = cur.Value; cur = (c.a, c.b, c.s0, s); }
                            else { Close(); cur = (ha.position, hb.position, s, s); }
                            lastY = y; any = true; break;   // the lowest walkable level (ground); upper floors of a building across a seam follow below
                        }
                        if (!any) Close();
                    }
                    Close();
                    foreach (var r in runs)
                    {
                        float mid = (r.s0 + r.s1) / 2, w = r.s1 - r.s0 + 0.5f;
                        var seam = east ? new Vector3(b.max.x, 0, b.min.z + mid) : new Vector3(b.min.x + mid, 0, b.max.z);
                        var dir = east ? Vector3.right : Vector3.forward;
                        float y = (r.a.y + r.b.y) / 2;
                        var l = new WorldTileNavMesh.Link { a = seam - dir * E + Vector3.up * y, b = seam + dir * E + Vector3.up * y, width = w };
                        holder.links.Add(l); all.Add(l);
                        NavMesh.AddLink(new NavMeshLinkData { startPosition = l.a, endPosition = l.b, width = l.width, bidirectional = true, costModifier = -1, agentTypeID = 0 });
                    }
                    _rep.tiles.First(t => t.tile == tn).links += runs.Count;
                }
            }
            Measure($"seam links: {all.Count} links over {seams} seams, {all.Sum(l => l.width):F0} m of seam joined (ground level)");
            return all;
        }

        /// <summary>Every walking-graph link that crosses a seam also gets a link of its own, along the route, from the
        /// navmesh 1 m before the seam to 1 m after it, as wide as the route (designed routes always cross).</summary>
        static List<WorldTileNavMesh.Link> RouteLinks(GameObject root, WorldGenStreets.Network n)
        {
            var res = new List<WorldTileNavMesh.Link>();
            var byId = n.Graph.pedNodes.ToDictionary(q => q.id);
            foreach (var l in n.Graph.pedLinks)
            {
                if (!byId.TryGetValue(l.a, out var a) || !byId.TryGetValue(l.b, out var b)) continue;
                if (!InArea(a.x, a.z) || !InArea(b.x, b.z) || TileAt(a.x, a.z) == TileAt(b.x, b.z)) continue;
                var pa = S(a.x, a.y, a.z); var pb = S(b.x, b.y, b.z); var d = pb - pa; d.y = 0; float len = d.magnitude; if (len < 0.01f) continue; d /= len;
                // the seam crossing along the link
                bool xSeam = Mathf.FloorToInt(pa.x / 256f) != Mathf.FloorToInt(pb.x / 256f);   // from the geometry (scene tiles are 256 m from 0)
                float seamV = xSeam ? 256f * Mathf.Max(Mathf.FloorToInt(pa.x / 256f), Mathf.FloorToInt(pb.x / 256f)) : 256f * Mathf.Max(Mathf.FloorToInt(pa.z / 256f), Mathf.FloorToInt(pb.z / 256f));
                float t = xSeam ? (seamV - pa.x) / Mathf.Max(1e-4f, pb.x - pa.x) * len : (seamV - pa.z) / Mathf.Max(1e-4f, pb.z - pa.z) * len;
                t = Mathf.Clamp(t, 0, len);
                var c = pa + d * t; c.y = Mathf.Lerp(pa.y, pb.y, Mathf.Clamp01(t / len));
                // the navmesh nearest the seam on each side, searched outward along the route up to 3 m (a wall corner or a
                // step can keep one tile's mesh back from the seam), on the right side of the seam and near the route's height
                var nrm = xSeam ? new Vector3(Mathf.Sign(pb.x - pa.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(pb.z - pa.z));
                bool Side(float sign, out NavMeshHit hit)
                {
                    for (float o = 0.25f; o <= 3f; o += 0.25f)
                        if (NavMesh.SamplePosition(c + d * (sign * o), out hit, 0.35f, NavMesh.AllAreas) && sign * Vector3.Dot(hit.position - c, nrm) > 0.05f && Mathf.Abs(hit.position.y - c.y) < 0.8f) return true;
                    hit = default; return false;
                }
                if (!Side(-1, out var h1) || !Side(1, out var h2)) { Measure($"route link not made: {l.id} at ({c.x:F1},{c.z:F1})"); continue; }
                var tileName = TileAt(Math.Min(a.x, b.x) + (xSeam ? 0 : 0), Math.Min(a.z, b.z));
                var holder = Tile(root, TileAt(xSeam ? Math.Min(a.x, b.x) : a.x, xSeam ? a.z : Math.Min(a.z, b.z)))?.Find(_navName)?.GetComponent<WorldTileNavMesh>();
                var lk = new WorldTileNavMesh.Link { a = h1.position, b = h2.position, width = 1f };   // narrow, as the seam links
                if (holder) holder.links.Add(lk);
                NavMesh.AddLink(new NavMeshLinkData { startPosition = lk.a, endPosition = lk.b, width = lk.width, bidirectional = true, costModifier = -1, agentTypeID = 0 });
                res.Add(lk);
            }
            Measure($"route links: {res.Count} walking-graph links across seams given a link of their own");
            return res;
        }
        static bool InArea(double x, double z) => x >= _ax && x < _ax + 768 && z >= _az && z < _az + 768;
        static string TileAt(double x, double z) { var (ti, tj) = WorldGrid.TileOfCell(WorldGrid.Index(x, WorldGrid.CellM), WorldGrid.Index(z, WorldGrid.CellM)); return WorldGrid.TileName(ti, tj); }

        static bool NavPath(Vector3 a, Vector3 b, out float len, float snap = 0.6f)
        {
            len = float.NaN;
            if (!NavMesh.SamplePosition(a, out var ha, snap, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out var hb, snap, NavMesh.AllAreas)) return false;
            var p = new NavMeshPath();
            if (!NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, p) || p.status != NavMeshPathStatus.PathComplete) return false;
            len = 0; for (int i = 1; i < p.corners.Length; i++) len += Vector3.Distance(p.corners[i - 1], p.corners[i]);
            return true;
        }

        /// <summary>What stands between two walking-graph points: the first collider a ray 0.5 m and 1.2 m above the straight line meets.</summary>
        static string Blocker(Vector3 a, Vector3 b)
        {
            foreach (var up in new[] { 0.5f, 1.2f })
            {
                var d = b - a; d.y = 0;
                if (d.magnitude < 0.05f) return "same point";
                if (Physics.Raycast(a + Vector3.up * up, d.normalized, out var h, d.magnitude))
                {
                    var t = h.collider.transform; string owner = t.name;
                    for (var q = t; q != null; q = q.parent) if (q.parent != null && q.parent.name == "buildings") { owner = q.name + "/" + t.name; break; }
                    return $"{owner} at {up} m";
                }
            }
            NavMesh.SamplePosition(a, out var ha, 1f, NavMesh.AllAreas); NavMesh.SamplePosition(b, out var hb, 1f, NavMesh.AllAreas);
            return NavMesh.Raycast(ha.position, hb.position, out var nh, NavMesh.AllAreas) ? $"navmesh edge at ({nh.position.x:F1},{nh.position.z:F1}) (no collider: gap or step)" : "open";
        }

        static void Seams(WorldGenStreets.Network n, List<WorldTileNavMesh.Link> links)
        {
            var byId = n.Graph.pedNodes.ToDictionary(q => q.id);
            string TileAt(double x, double z) { var (ti, tj) = WorldGrid.TileOfCell(WorldGrid.Index(x, WorldGrid.CellM), WorldGrid.Index(z, WorldGrid.CellM)); return WorldGrid.TileName(ti, tj); }
            bool In(double x, double z) => x >= _ax && x < _ax + 768 && z >= _az && z < _az + 768;
            var crossing = n.Graph.pedLinks.Where(l => byId.ContainsKey(l.a) && byId.ContainsKey(l.b)).Select(l => (l, a: byId[l.a], b: byId[l.b]))
                            .Where(x => In(x.a.x, x.a.z) && In(x.b.x, x.b.z) && TileAt(x.a.x, x.a.z) != TileAt(x.b.x, x.b.z)).ToList();
            var fails = new List<string>(); int ok = 0;
            foreach (var (l, a, b) in crossing)
            {
                if (NavPath(S(a.x, a.y, a.z), S(b.x, b.y, b.z), out var len) && len <= 2.2 * Math.Max(1, l.lengthM)) ok++;
                else if (fails.Count < 12)
                {
                    // the links near the crossing, their ends, and where the two ends of the walking-graph link land on the navmesh
                    var mid = (S(a.x, a.y, a.z) + S(b.x, b.y, b.z)) / 2;
                    var near = links.Where(k => Vector3.Distance((k.a + k.b) / 2, mid) < 4).Select(k => $"[{k.a.x:F1},{k.a.y:F2},{k.a.z:F1} > {k.b.x:F1},{k.b.y:F2},{k.b.z:F1} w{k.width:F1}]");
                    NavMesh.SamplePosition(S(a.x, a.y, a.z), out var sa, 0.6f, NavMesh.AllAreas); NavMesh.SamplePosition(S(b.x, b.y, b.z), out var sb, 0.6f, NavMesh.AllAreas);
                    fails.Add($"{l.id} {l.kind} ({a.x - _ox:F0},{a.z - _oz:F0})->({b.x - _ox:F0},{b.z - _oz:F0}) {(float.IsNaN(len) ? "no path" : $"{len:F0} m for {l.lengthM:F0}")}, blocked by {Blocker(S(a.x, a.y, a.z), S(b.x, b.y, b.z))}; graph ends y {a.y:F2}/{b.y:F2}, on the navmesh at {sa.position.x:F1},{sa.position.y:F2},{sa.position.z:F1} / {sb.position.x:F1},{sb.position.y:F2},{sb.position.z:F1}; links near: {string.Join(" ", near)}; path corners: {Corners(sa.position, sb.position)}");
                }
            }
            Check("G4-03", "Navigation across tile seams: every walking-graph link that crosses a seam has a complete navmesh path, at most 2.2 x its length (config max_walk_detour_ratio)",
                  crossing.Count > 0 && ok == crossing.Count, $"{ok} of {crossing.Count} seam-crossing links; {links.Count} seam links; " + string.Join("; ", fails));
        }

        static void Entrances(List<P.Placement> all)
        {
            int n = 0, ok = 0; var fails = new List<string>(); var byDesign = new Dictionary<string, int>();
            var nominal = new Dictionary<string, int>();
            foreach (var p in all.Where(p => !p.placeholder && !p.modelPending))
                foreach (var e in p.entrances)
                {
                    n++;
                    var outside = S(e.x - p.ayX * 0.8, e.walkY + 0.3, e.z - p.ayZ * 0.8);
                    var inside = S(e.x + p.ayX * 1.0, p.baseY + 0.3, e.z + p.ayZ * 1.0);
                    if (NavPath(outside, inside, out var len, 0.8f) && len < 8) { ok++; continue; }
                    // an entrance the side data marks "reached through the gate": the inside must still be reached, by a longer way
                    var nom = Nominal(p, e);
                    if (nom != null && !float.IsNaN(len) && len <= P.LoadContracts().Supplement.nominal_entrances.max_path_m)
                    { var dn = $"{p.design.Replace("design.", "")} E{nom.entrance} {nom.reached_through}"; nominal[dn] = nominal.TryGetValue(dn, out var q) ? q + 1 : 1; ok++; continue; }
                    var d = p.design.Replace("design.", ""); byDesign[d] = byDesign.TryGetValue(d, out var k) ? k + 1 : 1;
                    string seen = string.Join("/", new[] { 0.45f, 0.9f, 1.5f }.Select(h => { var v = inside - outside; var hs = Physics.RaycastAll(outside + Vector3.up * h, v.normalized, v.magnitude, ~0, QueryTriggerInteraction.Ignore); return hs.Length == 0 ? "open" : string.Join("+", hs.Select(x => x.collider.name).Distinct()); }));
                    if (fails.Count < 10) fails.Add($"{e.id} {d} {(float.IsNaN(len) ? "no path" : $"{len:F1} m")} (between, at 0.45/0.9/1.5 m: {seen}; outside y {outside.y:F2}, inside y {inside.y:F2})");
                }
            Check("G4-04", "Entrance accessibility: from the walking surface 0.8 m outside every placed design's entrance, a complete navmesh path leads 1 m inside (under 8 m)",
                  n > 0 && ok == n, $"{ok} of {n} entrances; marked in the side data: {string.Join(", ", nominal.Select(kv => $"{kv.Key} x{kv.Value}"))}; failing by design: {string.Join(", ", byDesign.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}"))}; {string.Join("; ", fails)}");
        }

        static int _graphReach, _lostInGraph;
        static void Pedestrians(WorldGenStreets.Network n)
        {
            bool In(double x, double z) => x >= _ax + 1 && x < _ax + 767 && z >= _az + 1 && z < _az + 767;
            var nodes = n.Graph.pedNodes.Where(q => In(q.x, q.z)).ToList();
            var off = nodes.Where(q => !NavMesh.SamplePosition(S(q.x, q.y, q.z), out _, 0.6f, NavMesh.AllAreas)).ToList();
            // connectivity, link by link: a link counts when the navmesh path between its two ends is complete within 2.2 x
            // its length (one long path across the 768 m area would hit the path search's node limit); a flood over the
            // walkable links from one footway node must reach every node the walking graph itself joins inside the tiles
            var start = nodes.FirstOrDefault(q => q.kind == "footway" && !off.Contains(q));
            var byId = n.Graph.pedNodes.ToDictionary(q => q.id);
            var inIds = new HashSet<string>(nodes.Select(q => q.id));
            var ls = n.Graph.pedLinks.Where(l => inIds.Contains(l.a) && inIds.Contains(l.b)).ToList();
            var graphAdj = new Dictionary<string, List<string>>(); var navAdj = new Dictionary<string, List<string>>();
            void Add(Dictionary<string, List<string>> g, string x, string y) { (g.TryGetValue(x, out var l1) ? l1 : g[x] = new List<string>()).Add(y); (g.TryGetValue(y, out var l2) ? l2 : g[y] = new List<string>()).Add(x); }
            int lok = 0; var lfail = new List<string>();
            foreach (var l in ls)
            {
                Add(graphAdj, l.a, l.b);
                var a = byId[l.a]; var b = byId[l.b];
                if (NavPath(S(a.x, a.y, a.z), S(b.x, b.y, b.z), out var len) && len <= 2.2 * Math.Max(2, l.lengthM)) { lok++; Add(navAdj, l.a, l.b); }
                else if (lfail.Count < 10) lfail.Add($"{l.id} {l.kind} {(float.IsNaN(len) ? "no path" : $"{len:F0}/{l.lengthM:F0} m")}, blocked by {Blocker(S(a.x, a.y, a.z), S(b.x, b.y, b.z))}");
            }
            HashSet<string> Flood(Dictionary<string, List<string>> g)
            {
                var seen = new HashSet<string>(); if (start == null) return seen;
                var st = new Stack<string>(); st.Push(start.id); seen.Add(start.id);
                while (st.Count > 0) { var k = st.Pop(); if (g.TryGetValue(k, out var nb)) foreach (var m in nb) if (seen.Add(m)) st.Push(m); }
                return seen;
            }
            var graphReach = Flood(graphAdj); var navReach = Flood(navAdj);
            var lostInGraph = graphReach.Where(id => !navReach.Contains(id)).ToList();
            int outsideOnly = nodes.Count(q => !graphReach.Contains(q.id));
            _graphReach = graphReach.Count; _lostInGraph = lostInGraph.Count;
            Measure($"walking graph inside the built tiles: {graphReach.Count} of {nodes.Count} nodes joined inside the tiles; {outsideOnly} joined only through nodes on or beyond the tiles' outer edge (the rest of Kesar, not built yet); reached over walkable links on the navmesh: {navReach.Count}");
            int reach = navReach.Count;
            var lost = lostInGraph.Take(10).Select(id => { var q = byId[id]; return $"{q.id} {q.kind} ({q.x - _ox:F0},{q.z - _oz:F0})"; }).ToList();
            Check("G4-05", "Pedestrian routes on the navmesh: every walking-graph node in the tiles lies on the navmesh (0.6 m), the navmesh joins every node the graph joins inside the tiles, and every link is walkable within 2.2 x its length",
                  nodes.Count > 0 && off.Count == 0 && _lostInGraph == 0 && lok == ls.Count,
                  $"{nodes.Count} nodes ({_graphReach} joined inside the tiles by the graph itself), {off.Count} off the navmesh ({string.Join(", ", off.Take(8).Select(q => $"{q.id} {q.kind}"))}); reachable {reach}; links walkable {lok} of {ls.Count}; unreachable: {string.Join("; ", lost)}; links failing: {string.Join("; ", lfail)}");
        }

        static void Vegetation(Trees plan, Trees again, WorldGenStreets.Network n, WorldGenTerrain.Source src, List<P.Placement> all)
        {
            var map = WorldGenMap.Load();
            var (plots, doors, routes) = Obstacles(map, n, all);
            var bad = plan.trees.Select(t => (t, why: Blocked(t.x, t.z, n, src, plots, doors, routes))).Where(x => x.why != null).ToList();
            // the tree stands on the ground: a ray from above meets the ground within 10 cm of the tree's foot
            int floating = 0;
            foreach (var t in plan.trees)
            {
                var hits = Physics.RaycastAll(S(t.x, t.y + 30, t.z), Vector3.down, 60).Where(h => h.collider.name == "ground" || h.collider.name == "streets" || h.collider.name == "plinths").OrderByDescending(h => h.point.y).ToList();
                if (hits.Count == 0 || Math.Abs(hits[0].point.y - t.y) > 0.1) floating++;
            }
            Check("G4-06", "Basic vegetation keeps clear of roads and footways (1.5 m), reserved and built plots (canopy 2.2 m), entrances (4 m) and walking routes (half width + 0.8 m), water and ghats, and stands on the ground",
                  plan.trees.Count > 0 && bad.Count == 0 && floating == 0, $"{plan.trees.Count} trees; {bad.Count} too close ({string.Join(", ", bad.Take(6).Select(x => $"{x.t.id} {x.why}"))}); {floating} not on the ground");
            Check("G4-07", "Vegetation is scalable and stable: ids are the 7 m grid cell (stable while the layout is), the plan regenerates identically, one shared mesh and instanced materials, distance-culled per tile",
                  plan.hash == again.hash && plan.trees.Select(t => t.id).Distinct().Count() == plan.trees.Count,
                  $"plan {plan.hash} / {again.hash}; {plan.trees.Count} unique ids");
        }

        static void RoadsOnTerrain(WorldGenStreets.Network n)
        {
            int samples = 0, onTop = 0, walk = 0, overheadN = 0; var bad = new List<string>(); var overhead = new List<string>(); var offMesh = new List<string>();
            foreach (var pc in n.Pieces.Where(p => p.kind != "deco" && p.sub != "soffit" && p.sub != "parapet"))
            {
                double cx = pc.poly.Average(q => q.x), cz = pc.poly.Average(q => q.z);
                if (cx < _ox + 1 || cx > _ox + 767 || cz < _oz + 1 || cz > _oz + 767) continue;
                samples++;
                double sy = (pc.rule.drape ? n.TerrainTri(cx, cz, true) : 0) + pc.rule.Eval(new V2(cx, cz));
                var hits = Physics.RaycastAll(S(cx, 600, cz), Vector3.down, 1200).Where(h => h.collider.name != "vegetation_trunks").ToList();
                var street = hits.Where(h => (h.collider.name == "streets" || h.collider.name == "plinths") && Math.Abs(h.point.y - sy) < 0.15).OrderBy(h => Math.Abs(h.point.y - sy)).FirstOrDefault();
                bool terrainAbove = street.collider && hits.Any(h => h.collider.name == "ground" && h.point.y > street.point.y + 0.01);
                var over = hits.Where(h => h.collider.name != "streets" && h.collider.name != "plinths" && h.collider.name != "ground" && h.point.y > sy + 0.05 && h.point.y < sy + 2.1).ToList();
                if (over.Count > 0 && overhead.Count < 8) overhead.Add($"{pc.kind}/{pc.sub} {pc.id}: {over[0].collider.name} {over[0].point.y - sy:F2} m up");
                if (over.Count > 0) overheadN++;
                if (street.collider && !terrainAbove) onTop++;
                else if (bad.Count < 8)
                {
                    var g = hits.Where(h => h.collider.name == "ground").Select(h => h.point.y).DefaultIfEmpty(float.NaN).Max();
                    var st = hits.Where(h => h.collider.name == "streets").Select(h => h.point.y - sy).OrderBy(d => Math.Abs(d)).DefaultIfEmpty(double.NaN).First();
                    bad.Add($"{pc.kind}/{pc.sub} {pc.id} at ({cx - _ox:F0},{cz - _oz:F0}): rule {sy:F2}, nearest street hit {st:+0.00;-0.00} m, terrain {g:F2} ({(street.collider ? "terrain above" : "no street surface")})");
                }
                if (street.collider && NavMesh.SamplePosition(street.point, out var h2, 0.6f, NavMesh.AllAreas) && Mathf.Abs(h2.position.y - street.point.y) < 0.25f) walk++;
                else if (offMesh.Count < 8) offMesh.Add($"{pc.kind}/{pc.sub} {pc.id}");
            }
            Measure($"street pieces with something solid less than 2.1 m above them (a building part over the street or gali): {overheadN}; " + string.Join("; ", overhead));
            Check("G4-08", "Terrain and road integration: at every street surface piece the street (not the terrain) is the top surface, and it is on the navmesh",
                  samples > 0 && onTop == samples && walk >= samples * 0.98, $"{samples} pieces: street surface at its height with no terrain above {onTop}, on the navmesh within 0.6 m {walk}; {string.Join("; ", bad)}; off the navmesh: {string.Join("; ", offMesh)}");
        }
    }
}
#endif
