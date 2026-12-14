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
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G2: terrain and water for the first 3 x 3 Kesar tiles (the 768 m neighbourhood), built two ways from the same
    /// generated data so that the terrain architecture can be chosen on evidence (Docs/G2_PLAN.md):
    /// <list type="bullet">
    /// <item><b>A, Unity Terrain:</b> one TerrainData per 256 m tile (33 x 33 heights, so 8 m), one colour layer per
    /// tile, TerrainCollider, auto-connected neighbours.</item>
    /// <item><b>B, mesh chunks:</b> one merged ground mesh per tile from the cells' surface outputs (vertex colours),
    /// MeshCollider, skirts on the outer edge.</item>
    /// </list>
    /// Both share the water, massing and horizon meshes. Neither is wired into the game: the choice is Ishaan's, after
    /// the graphical comparison. Output goes to the git-ignored <c>Assets/FPSKit_Generated/WorldG2/</c>; reports go to
    /// <c>Build/WorldGen/g2/</c>. Scene coordinates are basin metres minus the neighbourhood origin. Every tile root sits
    /// on its 256 m corner and its meshes are tile-local, so a floating-origin shift moves roots only.
    /// </summary>
    public static class FPSKitWorldGenG2
    {
        public const string OutRoot = "Assets/FPSKit_Generated/WorldG2";
        public static string SceneA => OutRoot + "/WorldG2_A_UnityTerrain.unity";
        public static string SceneB => OutRoot + "/WorldG2_B_MeshChunks.unity";
        static string ProjectRoot => WorldGenMap.ProjectRoot;
        static string ReportDir => Path.Combine(ProjectRoot, "Build", "WorldGen", "g2");
        static string StoreRoot => Path.Combine(ProjectRoot, "Build", "WorldGen", "g2store");
        static string TestRoot(string n) { var p = Path.Combine(ProjectRoot, "Temp", "WorldGenG2", n); if (Directory.Exists(p)) Directory.Delete(p, true); return p; }

        const float TerrainBaseY = 100f, TerrainHeightRange = 64f;   // shared by every tile: equal quantisation on both sides of a seam
        const int TileRes = 33;                                       // 256 m / 8 m + 1

        // ================================================================== report

        [Serializable] public class Result { public string name; public bool pass; public string detail; }
        [Serializable] public class ModeStats
        {
            public string mode;
            public double buildMs, colliderMs, loadMs, unloadMs, incrementalMs;
            public int tilesBuilt, incrementalTiles;
            public long assetBytes, triangles, vertices, gpuMemoryBytesEstimate, allocDeltaBytes, loadAllocBytes, unloadRecoveredBytes;
            public double seamMaxM, seamVsSourceMaxM, originShiftMaxM;
            public string notes;
        }
        [Serializable] public class Report
        {
            public string utc, machine;
            public int passed, failed;
            public List<Result> results = new List<Result>();
            public List<ModeStats> modes = new List<ModeStats>();
            public List<string> measurements = new List<string>();
            public List<string> slopeTop = new List<string>();
            public List<string> exceptions = new List<string>();
        }

        static Report _rep;
        static void Check(string name, bool pass, string detail = "")
        {
            _rep.results.Add(new Result { name = name, pass = pass, detail = detail });
            if (pass) _rep.passed++; else _rep.failed++;
            Debug.Log($"[WorldGenG2] {(pass ? "PASS" : "FAIL")} {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
        }
        static void Measure(string line) { _rep.measurements.Add(line); Debug.Log("[WorldGenG2] measured: " + line); }

        static long Rss() { try { foreach (var l in File.ReadAllLines("/proc/self/status")) if (l.StartsWith("VmRSS:")) return long.Parse(new string(l.Where(char.IsDigit).ToArray())) * 1024; } catch { } return 0; }

        // ================================================================== entry

        public static int Verify()
        {
            _rep = new Report { utc = DateTime.UtcNow.ToString("o"), machine = Environment.MachineName + ", " + Environment.ProcessorCount + " CPUs" };
            try { Run(); }
            catch (Exception e) { Check("G2 suite ran to the end", false, e.ToString()); }
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(Path.Combine(ReportDir, "g2-report.json"), JsonUtility.ToJson(_rep, true));
            Debug.Log($"[WorldGenG2] {_rep.passed} passed, {_rep.failed} failed");
            return _rep.failed == 0 ? 0 : 1;
        }

        static void Run()
        {
            Directory.CreateDirectory(ReportDir);
            var map = WorldGenMap.Load();
            var frozen = WorldGenMap.LoadFrozen();
            var src = WorldGenTerrain.Source.LoadDefault();
            var cells = WorldGen.NeighbourhoodArea(map, 0);
            var tiles = cells.Select(c => c.Tile).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();
            Check("G2 area: the 768 m neighbourhood is 6 x 6 cells = 3 x 3 tiles", cells.Count == 36 && tiles.Count == 9, string.Join(" ", tiles));
            Check("G2 source is the approved baseline", src.D.tag == "m4-approved" && src.D.commit == "7cc1c6cf", $"{src.D.tag} {src.D.commit}");

            // ---- generation (Studio, 4 workers), then the same with 1 worker in a fresh store: identical
            if (Directory.Exists(StoreRoot)) Directory.Delete(StoreRoot, true);
            var opt = new WorldGen.Options { Store = new WorldGen.Store(StoreRoot), Map = map, Frozen = frozen, Cells = cells, Workers = Math.Min(4, Environment.ProcessorCount), Log = s => Debug.Log("[WorldGen] " + s) };
            long rss0 = Rss();
            var g = WorldGen.Run(opt);
            Check("G2 generation of the 3 x 3 tiles completes and publishes", g.ok, $"{g.generated} cell stages, {g.wallMs:F0} ms with {opt.Workers} workers; {string.Join("; ", g.notes.Take(3))}");
            Measure($"generation 36 cells x {WorldGen.Stages.Length} stages, {opt.Workers} workers: {g.wallMs:F0} ms wall; " +
                    string.Join(", ", g.stages.Select(s => $"{s.stage} {s.ms:F0} ms ({s.workMs:F0} ms work)")) + $"; process {Rss() / 1048576} MB (+{(Rss() - rss0) / 1048576} MB)");
            var o1 = new WorldGen.Options { Store = new WorldGen.Store(TestRoot("det1")), Map = map, Frozen = frozen, Cells = cells, Workers = 1, Log = s => { } };
            var g1 = WorldGen.Run(o1);
            Check("Deterministic: 1 and 4 workers give byte-identical terrain, water, surface and massing", g1.ok && g1.outputHash == g.outputHash, $"{g.outputHash.Substring(0, 12)} vs {g1.outputHash.Substring(0, 12)}; 1 worker {g1.wallMs:F0} ms");

            // ---- the 97 x 97 grid at 8 m, assembled from the cell outputs; cell seams exact
            int N = WorldGen.HeightStage.N, G = 6 * (N - 1) + 1;
            var grid = new float[G * G];
            var have = new bool[G * G];
            int seamMismatch = 0; double seamMax = 0;
            int ci0 = cells.Min(c => c.I), cj0 = cells.Min(c => c.J);
            foreach (var c in cells)
            {
                var h = WorldGen.HeightStage.Read(File.ReadAllBytes(opt.Store.OutPath("height", c)));
                for (int j = 0; j < N; j++)
                    for (int i = 0; i < N; i++)
                    {
                        int gi = (c.I - ci0) * (N - 1) + i, gj = (c.J - cj0) * (N - 1) + j, k = gj * G + gi;
                        if (have[k]) { double d = Math.Abs(grid[k] - h[j * N + i]); if (d > 0) seamMismatch++; seamMax = Math.Max(seamMax, d); }
                        else { grid[k] = h[j * N + i]; have[k] = true; }
                    }
            }
            Check("Cell boundaries match exactly (every shared edge sample identical)", seamMismatch == 0, $"{seamMismatch} mismatches, max {seamMax:E2} m over {cells.Count} cells");
            Check("No holes: every 8 m sample is a finite height", grid.All(v => !float.IsNaN(v) && !float.IsInfinity(v)) && have.All(x => x), $"{G} x {G} samples");
            double ox = map.neighbourhood.x, oz = map.neighbourhood.z, step = WorldGenTerrain.LatticeM;

            // ---- slope: every triangle of the 8 m surface (as the mesh splits it)
            var slopes = new List<(double deg, double x, double z)>();
            for (int j = 0; j < G - 1; j++)
                for (int i = 0; i < G - 1; i++)
                {
                    double qa = grid[j * G + i], qb = grid[j * G + i + 1], qc = grid[(j + 1) * G + i], qd = grid[(j + 1) * G + i + 1];
                    double s1 = Deg(Math.Sqrt(Sq((qb - qa) / step) + Sq((qc - qa) / step))), s2 = Deg(Math.Sqrt(Sq((qd - qc) / step) + Sq((qd - qb) / step)));
                    slopes.Add((Math.Max(s1, s2), ox + (i + 0.5) * step, oz + (j + 0.5) * step));
                }
            var sorted = slopes.OrderByDescending(s => s.deg).ToList();
            int over = sorted.Count(s => s.deg > 26.0001);
            var walls = new List<(double, double)>();
            for (int k = 0; k + 1 < (src.D.walls?.Length ?? 0); k += 2) walls.Add((src.D.walls[k], src.D.walls[k + 1]));
            var wallsIn = walls.Where(w => w.Item1 >= ox && w.Item1 <= ox + 768 && w.Item2 >= oz && w.Item2 <= oz + 768).ToList();
            foreach (var s in sorted.Take(20)) _rep.slopeTop.Add($"{s.deg:F2} deg at ({s.x:F0}, {s.z:F0})");
            Check("Slope cap: no 8 m triangle over 26 degrees (no approved retaining wall lies in these tiles)", over == 0,
                  $"max {sorted[0].deg:F2} deg at ({sorted[0].x:F0}, {sorted[0].z:F0}); over 26: {over}; within 2 deg of it: {sorted.Count(s => s.deg > 24)}; " +
                  $"M4 retaining-wall cells in the window {walls.Count}, inside the tiles {wallsIn.Count}");
            if (over > 0) foreach (var s in sorted.Where(s => s.deg > 26.0001).Take(30)) _rep.exceptions.Add($"over cap: {s.deg:F2} deg at ({s.x:F0}, {s.z:F0})");

            // ---- the surface equals the source function (what the Python previews and sight lines read)
            double srcMax = 0;
            for (int j = 0; j < G; j += 3) for (int i = 0; i < G; i += 3) srcMax = Math.Max(srcMax, Math.Abs(grid[j * G + i] - src.HeightAt(ox + i * step, oz + j * step)));
            Check("Generated heights equal the terrain source", srcMax < 1e-3, $"max {srcMax:E2} m (float storage)");

            // ---- water: bed under water, banks above it, no dry pockets below the water line, water mesh covers the river
            int bedDry = 0, pockets = 0, uncovered = 0, wetNodes = 0;
            var waterCovered = new HashSet<long>();
            foreach (var c in cells)
            {
                var w = WorldGen.MeshBytes.Read(File.ReadAllBytes(opt.Store.OutPath("water", c)));
                foreach (var v in w.verts) waterCovered.Add(Key(v.x, v.z));
            }
            double maxLevelErr = 0;
            var bankWest = new List<(double z, double h)>();
            for (int j = 0; j < G; j++)
            {
                double z = oz + j * step; double westBank = double.NaN; bool prevDry = false; double prevH = 0;
                for (int i = 0; i < G; i++)
                {
                    double x = ox + i * step, hgt = grid[j * G + i];
                    var r = src.NearestRiver(x, z);
                    bool inWater = r.any && r.d <= r.halfWidth;
                    // the west bank top: the last dry sample before the water, walking east
                    if (inWater && prevDry && double.IsNaN(westBank)) westBank = prevH;
                    prevDry = !inWater; prevH = hgt;
                    if (!r.any) continue;
                    if (r.d < r.halfWidth - 1) { wetNodes++; if (hgt >= r.level) bedDry++; if (!waterCovered.Contains(Key(x, z))) uncovered++; }
                    else if (r.d > r.halfWidth + 1 && r.d < r.halfWidth + 60 && hgt < r.level - 0.05 && !src.InGhat(x, z)) pockets++;
                }
                if (!double.IsNaN(westBank)) bankWest.Add((z, westBank));
            }
            foreach (var c in cells)
            {
                var w = WorldGen.MeshBytes.Read(File.ReadAllBytes(opt.Store.OutPath("water", c)));
                foreach (var v in w.verts) { var r = src.NearestRiver(v.x, v.z); maxLevelErr = Math.Max(maxLevelErr, Math.Abs(v.y - r.level)); }
            }
            Check("Water alignment: the bed is under water and the water mesh covers every wet sample at the river's level", bedDry == 0 && uncovered == 0 && maxLevelErr < 1e-3,
                  $"{wetNodes} wet samples; bed above water {bedDry}; uncovered {uncovered}; water level error max {maxLevelErr:E2} m");
            Check("No dry pockets below the water line beside the river", pockets == 0, $"{pockets} samples");
            double bankJump = 0; for (int k = 1; k < bankWest.Count; k++) bankJump = Math.Max(bankJump, Math.Abs(bankWest[k].h - bankWest[k - 1].h));
            Check("Riverbank continuity: the west bank top changes smoothly along the river", bankWest.Count > 80 && bankJump <= Math.Tan(26 * Math.PI / 180) * step,
                  $"{bankWest.Count} rows; max change between rows {bankJump:F2} m (limit {Math.Tan(26 * Math.PI / 180) * step:F2} m per 8 m)");

            // ---- ghats
            var ghatLines = new List<string>(); bool ghatOk = true;
            foreach (var gh in src.D.ghats)
            {
                var (top, bottom, len, deg) = src.GhatProfile(gh);
                var (gx0, _, gz0, gz1, edge) = src.GhatBounds(gh);
                double prom = src.HeightAt(gx0 - 20, (gz0 + gz1) / 2);
                // the 8 m terrain must carry a continuous walk from the promenade down to the water: every metre of the
                // centreline from 20 m inland to the water edge under 26 deg, and the bottom within 0.6 m of the water.
                // The exact steps (top flush with the promenade, last step 0.3 m above the water) are the ghat model's,
                // placed on the slot in G3 (provisional: Docs/G2_PLAN.md).
                double worst = 0, zc = (gz0 + gz1) / 2;
                for (double x = gx0 - 20; x < edge; x += 1) worst = Math.Max(worst, Deg(Math.Abs(src.HeightAt(x + 1, zc) - src.HeightAt(x, zc))));
                bool ok = worst <= 26 && Math.Abs(bottom - gh.waterLevel) <= 0.6;
                ghatOk &= ok;
                ghatLines.Add($"{gh.id} {gh.name}: promenade {prom:F2} m, ramp top {top:F2}, bottom {bottom:F2} m (water {gh.waterLevel:F2}, {bottom - gh.waterLevel:+0.00;-0.00} m), " +
                              $"ramp {top - bottom:F2} m over {len:F0} m = {deg:F1} deg, steepest metre from promenade to water {worst:F1} deg");
            }
            Check("Ghats: a continuous walk from the promenade to the water, no metre over 26 degrees, bottom within 0.6 m of the water", ghatOk, string.Join("; ", ghatLines));

            // ---- roads: grade and cross-fall on the 8 m surface; alignment with M4's graded beds
            var roadLines = new List<string>(); bool roadsOk = true;
            foreach (var (key, cls, width, pts, bridges) in Roads(map, src))
            {
                double lim = GradeLimit(src.D.grades, cls);
                double maxG = 0, maxX = 0, maxDev = 0; int n = 0, skipped = 0;
                foreach (var (x, z, dx, dz) in Along(pts, 4))
                {
                    if (x < ox || x > ox + 768 || z < oz || z > oz + 768) continue;
                    if (!double.IsNaN(src.WaterLevelAt(x, z, 16)) || OnBridge(bridges, x, z)) { skipped++; continue; }
                    double gl = (src.HeightAt(x + dx * 16, z + dz * 16) - src.HeightAt(x - dx * 16, z - dz * 16)) / 32;
                    double xf = (src.HeightAt(x - dz * width / 2, z + dx * width / 2) - src.HeightAt(x + dz * width / 2, z - dx * width / 2)) / Math.Max(1, width);
                    maxG = Math.Max(maxG, Math.Abs(gl)); maxX = Math.Max(maxX, Math.Abs(xf));
                    maxDev = Math.Max(maxDev, Math.Abs(src.HeightAt(x, z) - src.Base(x, z)));
                    n++;
                }
                if (n == 0) continue;
                bool ok = maxG <= lim + 1e-6;
                roadsOk &= ok;
                roadLines.Add($"{key} ({cls}, limit {lim:P0}): grade max {maxG:P1}, cross-fall max {maxX:P1}, off M4 bed max {maxDev:F2} m; {n} samples, {skipped} on bridge/water skipped");
            }
            Check("Road grades within their class limits on the 8 m terrain", roadsOk, string.Join("; ", roadLines));
            Measure("road alignment: " + string.Join("; ", roadLines));

            // ---- buildings: footprint and entrance levels on the terrain
            int level = 0, plinth = 0, stepped = 0, wet = 0; var steppedIds = new List<string>(); double worstRange = 0; string worstId = "";
            double worstEntrance = 0;
            foreach (var s in map.slots)
            {
                if (s.kind == "ghat") continue;
                var samples = new List<double>();
                int nv = s.poly.Length / 2;
                for (int k = 0; k < nv; k++)
                {
                    double ax = s.poly[2 * k], az = s.poly[2 * k + 1], bx = s.poly[(2 * k + 2) % s.poly.Length], bz = s.poly[(2 * k + 3) % s.poly.Length];
                    samples.Add(src.HeightAt(ax, az)); samples.Add(src.HeightAt((ax + bx) / 2, (az + bz) / 2));
                    if (!double.IsNaN(src.WaterLevelAt(ax, az, 0))) wet++;
                }
                samples.Add(src.HeightAt(s.cx, s.cz));
                double range = samples.Max() - samples.Min(), mean = samples.Average();
                if (range <= 0.3) level++; else if (range <= 1.0) plinth++; else { stepped++; steppedIds.Add($"{s.id} {range:F2} m"); }
                if (range > worstRange) { worstRange = range; worstId = s.id + " " + s.key; }
                if (s.entrances != null) for (int k = 0; k + 1 < s.entrances.Length; k += 2) worstEntrance = Math.Max(worstEntrance, Math.Abs(src.HeightAt(s.entrances[k], s.entrances[k + 1]) - mean));
            }
            Check("Building slots: no footprint stands in the river", wet == 0, $"{wet} corners in water");
            Measure($"building slots on the terrain: {level} level (range <= 0.3 m), {plinth} on a plinth (0.3-1.0 m), {stepped} need a stepped plinth (> 1 m); " +
                    $"worst {worstRange:F2} m ({worstId}); entrance vs footprint mean max {worstEntrance:F2} m" + (steppedIds.Count > 0 ? "; stepped: " + string.Join(", ", steppedIds.Take(20)) : ""));
            Check("Building placement compatible (every footprint within 1.5 m of level: plinths, no cut into the ground needed)", worstRange <= 1.5, $"worst {worstRange:F2} m");

            // ---- stable ids: every slot of the tiles is generated under its own id; every frozen id still in the map
            var ids = new HashSet<string>();
            foreach (var c in cells) foreach (var e in WorldGen.MeshBytes.Read(File.ReadAllBytes(opt.Store.OutPath("massing", c))).elements) ids.Add(e.id);
            var inArea = map.slots.Where(s => cells.Any(c => c.I == WorldGrid.Index(s.cx, 128) && c.J == WorldGrid.Index(s.cz, 128))).ToList();
            Check("Stable ids: every slot in the 3 x 3 tiles is generated under its frozen id", inArea.All(s => ids.Contains(s.id)) && WorldGenMap.Validate(map, frozen).Count == 0,
                  $"{ids.Count} ids generated, {inArea.Count} slots in the tiles");

            // ---- localised regeneration: a ghat edit and a river edit, on copies
            LocalEdits(map, frozen, src, cells, opt, g.outputHash);

            // ---- interrupted generation (G2 stages): crash between an output and its checkpoint, then resume
            var oc = new WorldGen.Options { Store = new WorldGen.Store(TestRoot("crash")), Map = map, Frozen = frozen, Cells = cells, Workers = 2, Log = s => { }, Crash = WorldGen.CrashPoint.AfterOutputBeforeManifest, CrashAfter = 60 };
            bool crashed = false; try { WorldGen.Run(oc); } catch (WorldGen.SimulatedCrash) { crashed = true; }
            var rc = WorldGen.Run(new WorldGen.Options { Store = oc.Store, Map = map, Frozen = frozen, Cells = cells, Workers = 2, Log = s => { } });
            Check("Interrupted G2 generation resumes and ends identical", crashed && rc.ok && rc.outputHash == g.outputHash && rc.skipped >= 59, $"resume skipped {rc.skipped}, generated {rc.generated}");

            // ---- the two terrain approaches, the horizon, seams, colliders, origin shift, load and unload
            var skirt = SkirtDepth(src, ox, oz);
            Measure($"horizon gap at the tiles' outer edge: max {skirt.gap:F2} m between the 128 m basin and the 8 m terrain; skirts {skirt.depth:F1} m deep");
            var horizon = BuildHorizon(src, ox, oz);
            var a = BuildMode("A", opt, cells, src, ox, oz, horizon, skirt.depth, null);
            var b = BuildMode("B", opt, cells, src, ox, oz, horizon, skirt.depth, null);
            _rep.modes.Add(a); _rep.modes.Add(b);
            foreach (var m in new[] { a, b })
            {
                Check($"{m.mode}: tile seams match (world heights equal along every shared edge)", m.seamMaxM <= (m.mode == "A" ? 0.003 : 1e-4), $"max {m.seamMaxM * 1000:F2} mm; vs source max {m.seamVsSourceMaxM * 1000:F2} mm");
                Check($"{m.mode}: floating-origin shift keeps seams and ground heights", m.originShiftMaxM <= 0.002, $"max change {m.originShiftMaxM * 1000:F2} mm after shifting every root by (-1234, 0, 777)");
            }

            // ---- incremental tile rebuild after a local edit (both modes)
            IncrementalTiles(map, frozen, src, cells, opt, ox, oz, horizon, skirt.depth, a, b);

            // ---- landmark visibility over the generated terrain (terrain only: buildings come in G3)
            Visibility(map, src, ox, oz);

            // ---- dumps for the previews (Tools/worldmap/wm_g2_preview.py)
            Dump(map, src, grid, G, ox, oz, sorted);
        }

        // ================================================================== localised regeneration

        static void LocalEdits(WorldGenMap.Map map, WorldGenMap.Frozen frozen, WorldGenTerrain.Source src, List<WorldGen.Cell> cells, WorldGen.Options opt, string cleanHash)
        {
            // a: the north ghat 4 m longer (a copy of the terrain data; the approved export is only read)
            var d1 = WorldGenTerrain.Source.Clone(src.D);
            var gh = d1.ghats.First(x => x.key == "slot.k.ghat-north");
            for (int k = 1; k < gh.poly.Length; k += 2) if (gh.poly[k] == gh.poly.Where((v, i) => i % 2 == 1).Max()) gh.poly[k] += 4;
            var r1 = RunCopy(map, frozen, new WorldGenTerrain.Source(d1), cells, opt, "edit-ghat");
            var gb = new WorldGenTerrain.Source(d1).GhatBounds(gh);
            double reach = (WorldGenTerrain.CapRadius + 1) * WorldGenTerrain.LatticeM + WorldGenTerrain.GhatBlendM + 1;
            var near = cells.Where(c => { var (x0, z0, x1, z1) = c.Bounds; return !(gb.x1 + reach < x0 || gb.x0 - reach > x1 || gb.z1 + reach < z0 || gb.z0 - reach > z1); }).Select(c => c.Name).ToHashSet();
            var regenCells = r1.regenerated.Select(s => s.Split('/')[1]).Distinct().ToList();
            Check("Localised regeneration: a ghat edit regenerates only the cells within its reach", r1.ok && regenCells.Count > 0 && regenCells.All(near.Contains),
                  $"{r1.generated} of {cells.Count * WorldGen.Stages.Length} cell stages in {regenCells.Count} cells ({string.Join(" ", regenCells)}); reach allows {near.Count} cells");

            // b: one river level 0.5 m higher at a point near the middle of the tiles
            var d2 = WorldGenTerrain.Source.Clone(src.D);
            var rv = d2.rivers[0];
            int kk = Enumerable.Range(0, rv.levels.Length).OrderBy(k => Math.Abs(rv.pts[2 * k + 1] - (map.neighbourhood.z + 384)) + Math.Abs(rv.pts[2 * k] - (map.neighbourhood.x + 700))).First();
            rv.levels[kk] += 0.5;
            var r2 = RunCopy(map, frozen, new WorldGenTerrain.Source(d2), cells, opt, "edit-river");
            var regen2 = r2.regenerated.Select(s => s.Split('/')[1]).Distinct().ToList();
            Check("Localised regeneration: a river level edit regenerates only nearby cells, never the whole area", r2.ok && regen2.Count > 0 && regen2.Count < cells.Count,
                  $"river point {kk} +0.5 m: {r2.generated} cell stages in {regen2.Count} of {cells.Count} cells");
            // and back: the original data again returns the original output
            var r3 = RunCopy(map, frozen, src, cells, opt, "edit-river", reuse: true);
            Check("Undoing an edit restores the original output exactly", r3.ok && r3.outputHash == cleanHash, $"{r3.generated} regenerated");
        }

        static WorldGen.Report RunCopy(WorldGenMap.Map map, WorldGenMap.Frozen frozen, WorldGenTerrain.Source src, List<WorldGen.Cell> cells, WorldGen.Options opt, string name, bool reuse = false)
        {
            string root = Path.Combine(ProjectRoot, "Temp", "WorldGenG2", name);
            if (!reuse) { if (Directory.Exists(root)) Directory.Delete(root, true); CopyDir(opt.Store.Root, root); }
            return WorldGen.Run(new WorldGen.Options { Store = new WorldGen.Store(root), Map = map, Frozen = frozen, Cells = cells, Workers = 2, Terrain = src, Log = s => { } });
        }

        internal static void CopyDir(string from, string to)
        {
            foreach (var d in Directory.GetDirectories(from, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(d.Replace(from, to));
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories)) File.Copy(f, f.Replace(from, to), true);
        }

        // ================================================================== building the two approaches

        sealed class Horizon { public Mesh mesh; public string path; public int tris; }

        static (double gap, float depth) SkirtDepth(WorldGenTerrain.Source src, double ox, double oz)
        {
            double gap = 0;
            for (double t = 0; t <= 768; t += 8)
                foreach (var (x, z) in new[] { (ox + t, oz), (ox + t, oz + 768), (ox, oz + t), (ox + 768, oz + t) })
                    gap = Math.Max(gap, Math.Abs(src.Basin(x, z) - src.HeightAt(x, z)));
            return (gap, (float)Math.Ceiling(gap + 1));
        }

        static Horizon BuildHorizon(WorldGenTerrain.Source src, double ox, double oz)
        {
            var bsn = src.D.basin;
            var verts = new List<Vector3>(); var cols = new List<Color32>(); var tris = new List<int>();
            for (int j = 0; j < bsn.nz; j++)
                for (int i = 0; i < bsn.nx; i++)
                {
                    double x = bsn.x0 + i * bsn.step, z = bsn.z0 + j * bsn.step;
                    float h = bsn.h[j * bsn.nx + i], w = bsn.water[j * bsn.nx + i];
                    bool water = w > -9000 && w >= h;
                    verts.Add(new Vector3((float)(x - ox), water ? w : h, (float)(z - oz)));
                    cols.Add(water ? new Color32(64, 112, 128, 255) : h > 1000 ? new Color32(230, 230, 235, 255) : h < 2 ? new Color32(214, 200, 160, 255) : new Color32(150, 140, 110, 255));
                }
            for (int j = 0; j < bsn.nz - 1; j++)
                for (int i = 0; i < bsn.nx - 1; i++)
                {
                    double x = bsn.x0 + i * bsn.step, z = bsn.z0 + j * bsn.step;
                    if (x >= ox && x + bsn.step <= ox + 768 && z >= oz && z + bsn.step <= oz + 768) continue;   // the 3 x 3 tiles' hole
                    int a = j * bsn.nx + i;
                    tris.AddRange(new[] { a, a + bsn.nx, a + 1, a + 1, a + bsn.nx, a + bsn.nx + 1 });
                }
            var mesh = new Mesh { name = "Horizon", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            Directory.CreateDirectory(Path.Combine(ProjectRoot, OutRoot));
            string p = OutRoot + "/Horizon.asset";
            SaveMesh(mesh, p);
            Measure($"horizon: {verts.Count} vertices, {tris.Count / 3} triangles at 128 m over the 25 km basin, hole over the 3 x 3 tiles; {new FileInfo(Path.Combine(ProjectRoot, p)).Length / 1024} KB");
            return new Horizon { mesh = AssetDatabase.LoadAssetAtPath<Mesh>(p), path = p, tris = tris.Count / 3 };
        }

        internal static void SaveMesh(Mesh m, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) { existing.Clear(); EditorUtility.CopySerialized(m, existing); EditorUtility.SetDirty(existing); }
            else AssetDatabase.CreateAsset(m, path);
        }

        internal static Material VertexColourMaterial(string name)
        {
            string p = OutRoot + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Particles/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            m = new Material(sh) { name = name };
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        /// <summary>Builds one approach for the tiles in <paramref name="only"/> (all when null), saves its scene and measures it.</summary>
        static ModeStats BuildMode(string mode, WorldGen.Options opt, List<WorldGen.Cell> cells, WorldGenTerrain.Source src, double ox, double oz, Horizon horizon, float skirt, HashSet<string> only)
        {
            var st = new ModeStats { mode = mode == "A" ? "A Unity Terrain" : "B mesh chunks" };
            string dir = OutRoot + "/" + mode;
            Directory.CreateDirectory(Path.Combine(ProjectRoot, dir));
            long alloc0 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            var sw = Stopwatch.StartNew();
            var mat = VertexColourMaterial("WorldG2VertexColour");
            var groups = cells.GroupBy(c => c.Tile).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
            var tileObjs = new List<(string tile, Vector3 pos)>();
            foreach (var grp in groups)
            {
                var (ti, tj) = (WorldGrid.TileOfCell(grp.First().I, grp.First().J));
                double tx = WorldGrid.OriginM + ti * (double)WorldGrid.TileM, tz = WorldGrid.OriginM + tj * (double)WorldGrid.TileM;
                var tpos = new Vector3((float)(tx - ox), 0, (float)(tz - oz));
                tileObjs.Add((grp.Key, tpos));
                if (only != null && !only.Contains(grp.Key)) continue;
                st.tilesBuilt++;
                // shared: water + massing, tile-local
                SaveMesh(Merge(opt, grp, "water", new Vector3((float)tx, 0, (float)tz), null, 0), $"{dir}/{grp.Key}_water.asset");
                SaveMesh(Merge(opt, grp, "massing", new Vector3((float)tx, 0, (float)tz), null, 0), $"{dir}/{grp.Key}_massing.asset");
                if (mode == "B")
                {
                    var edges = OuterEdges(grp.Key, cells);
                    SaveMesh(Merge(opt, grp, "surface", new Vector3((float)tx, 0, (float)tz), edges, skirt), $"{dir}/{grp.Key}_ground.asset");
                }
                else BuildTerrainData(opt, grp, dir, src);
            }
            AssetDatabase.SaveAssets();
            st.buildMs = sw.Elapsed.TotalMilliseconds;
            st.allocDeltaBytes = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() - alloc0;

            // the scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var root = new GameObject("WorldG2 " + mode);
            var terrains = new List<Terrain>();
            var sc = Stopwatch.StartNew();
            double colliderMs = 0;
            foreach (var (tile, pos) in tileObjs)
            {
                var t = new GameObject(tile);
                t.transform.SetParent(root.transform, false);
                t.transform.position = pos;
                t.isStatic = true;
                AddMesh(t, "water", AssetDatabase.LoadAssetAtPath<Mesh>($"{dir}/{tile}_water.asset"), mat, false);
                AddMesh(t, "massing", AssetDatabase.LoadAssetAtPath<Mesh>($"{dir}/{tile}_massing.asset"), mat, true);
                if (mode == "B")
                {
                    var gm = AssetDatabase.LoadAssetAtPath<Mesh>($"{dir}/{tile}_ground.asset");
                    var go = AddMesh(t, "ground", gm, mat, false);
                    var c0 = Stopwatch.StartNew();
                    Physics.BakeMesh(gm.GetEntityId(), false);
                    go.AddComponent<MeshCollider>().sharedMesh = gm;
                    colliderMs += c0.Elapsed.TotalMilliseconds;
                    st.triangles += gm.triangles.Length / 3; st.vertices += gm.vertexCount;
                }
                else
                {
                    var td = AssetDatabase.LoadAssetAtPath<TerrainData>($"{dir}/{tile}_terrain.asset");
                    var c0 = Stopwatch.StartNew();
                    var go = Terrain.CreateTerrainGameObject(td);
                    colliderMs += c0.Elapsed.TotalMilliseconds;
                    go.name = "ground";
                    go.transform.SetParent(t.transform, false);
                    go.transform.localPosition = new Vector3(0, TerrainBaseY, 0);
                    var ter = go.GetComponent<Terrain>();
                    ter.allowAutoConnect = true; ter.groupingID = 7;
                    var tm = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                    if (tm != null) ter.materialTemplate = TerrainMaterial(tm);
                    terrains.Add(ter);
                    st.triangles += (TileRes - 1) * (TileRes - 1) * 2; st.vertices += TileRes * TileRes;
                }
            }
            if (horizon != null) AddMesh(root, "horizon", horizon.mesh, mat, false).transform.position = Vector3.zero;
            st.colliderMs = colliderMs;
            if (terrains.Count > 0) Terrain.SetConnectivityDirty();
            Physics.SyncTransforms();

            // seams in world space, and against the source
            (st.seamMaxM, st.seamVsSourceMaxM) = Seams(mode, root, src, ox, oz);
            // floating origin: shift every root as WorldStreamer.ShiftOrigin does, then measure again at the same true points
            var before = Probe(root, ox, oz, Vector3.zero);
            foreach (var r in scene.GetRootGameObjects()) r.transform.position -= new Vector3(-1234, 0, 777);
            Physics.SyncTransforms();
            var after = Probe(root, ox, oz, new Vector3(-1234, 0, 777));
            st.originShiftMaxM = before.Zip(after, (p, q) => Math.Abs(p - q)).DefaultIfEmpty(double.MaxValue).Max();
            var (seamShift, _) = Seams(mode, root, src, ox, oz, new Vector3(-1234, 0, 777));
            st.originShiftMaxM = Math.Max(st.originShiftMaxM, Math.Abs(seamShift - st.seamMaxM));
            foreach (var r in scene.GetRootGameObjects()) r.transform.position += new Vector3(-1234, 0, 777);
            var cam = Camera.main;
            if (cam != null) { cam.transform.position = new Vector3(384, 145, 300); cam.farClipPlane = 30000; }
            string scenePath = mode == "A" ? SceneA : SceneB;
            EditorSceneManager.SaveScene(scene, scenePath);

            // asset sizes and an estimate of GPU-side memory
            foreach (var f in Directory.GetFiles(Path.Combine(ProjectRoot, dir), "*.asset")) st.assetBytes += new FileInfo(f).Length;
            foreach (var f in Directory.GetFiles(Path.Combine(ProjectRoot, dir), "*.asset"))
            {
                var o = AssetDatabase.LoadMainAssetAtPath(dir + "/" + Path.GetFileName(f));
                if (o != null) st.gpuMemoryBytesEstimate += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(o);
            }

            // load and unload (editor, additive; CPU-side only)
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Resources.UnloadUnusedAssets(); GC.Collect();
            long m0 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            var lw = Stopwatch.StartNew();
            var loaded = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            st.loadMs = lw.Elapsed.TotalMilliseconds;
            long m1 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            var uw = Stopwatch.StartNew();
            EditorSceneManager.CloseScene(loaded, true);
            Resources.UnloadUnusedAssets(); GC.Collect();
            st.unloadMs = uw.Elapsed.TotalMilliseconds;
            long m2 = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            st.loadAllocBytes = m1 - m0; st.unloadRecoveredBytes = m1 - m2;
            st.notes = mode == "A"
                ? "Unity Terrain: triangles are the full-resolution maximum; at run time Terrain LOD (pixel error) draws fewer. One draw per tile plus water and massing; Terrain Lit shader."
                : "Mesh chunks: exact triangles; one draw per tile (vertex-colour material) plus water and massing; no LOD (G4: per-tile LOD meshes).";
            Measure($"{st.mode}: built {st.tilesBuilt} tiles in {st.buildMs:F0} ms; colliders {st.colliderMs:F1} ms; assets {st.assetBytes / 1024} KB; {st.vertices} vertices, {st.triangles} triangles; " +
                    $"runtime memory of the assets (estimate) {st.gpuMemoryBytesEstimate / 1024} KB; scene load {st.loadMs:F0} ms (+{st.loadAllocBytes / 1024} KB), unload {st.unloadMs:F0} ms (recovered {st.unloadRecoveredBytes / 1024} KB); " +
                    $"seams {st.seamMaxM * 1000:F2} mm, vs source {st.seamVsSourceMaxM * 1000:F2} mm, origin shift {st.originShiftMaxM * 1000:F3} mm");
            return st;
        }

        static Material TerrainMaterial(Shader sh)
        {
            string p = OutRoot + "/WorldG2TerrainLit.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m != null) return m;
            m = new Material(sh) { name = "WorldG2TerrainLit" };
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        internal static GameObject AddMesh(GameObject parent, string name, Mesh mesh, Material mat, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            go.isStatic = true;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Which of a tile's four edges are on the outside of the 3 x 3 block (they get skirts in B).</summary>
        static bool[] OuterEdges(string tile, List<WorldGen.Cell> cells)
        {
            var ts = cells.Select(c => WorldGrid.TileOfCell(c.I, c.J)).Distinct().ToList();
            var me = ts.First(t => WorldGrid.TileName(t.Item1, t.Item2) == tile);
            bool Has(int di, int dj) => ts.Contains((me.Item1 + di, me.Item2 + dj));
            return new[] { !Has(-1, 0), !Has(1, 0), !Has(0, -1), !Has(0, 1) };   // west, east, south, north
        }

        /// <summary>Merges the tile's cell outputs of one stage into one tile-local mesh (+ skirts on outer edges).</summary>
        internal static Mesh Merge(WorldGen.Options opt, IEnumerable<WorldGen.Cell> group, string stage, Vector3 tileOrigin, bool[] skirtEdges, float skirt)
        {
            var verts = new List<Vector3>(); var cols = new List<Color32>(); var tris = new List<int>();
            foreach (var c in group.OrderBy(c => c.J).ThenBy(c => c.I))
            {
                var d = WorldGen.MeshBytes.Read(File.ReadAllBytes(opt.Store.OutPath(stage, c)));
                int b0 = verts.Count;
                verts.AddRange(d.verts.Select(v => new Vector3(v.x - tileOrigin.x, v.y, v.z - tileOrigin.z)));
                cols.AddRange(d.cols);
                tris.AddRange(d.tris.Select(i => i + b0));
            }
            if (skirtEdges != null)
            {
                // a vertical strip hanging below each outer edge: hides the step to the coarser horizon
                var edgeVerts = new Dictionary<int, List<int>>();
                float T = WorldGrid.TileM;
                for (int k = 0; k < verts.Count; k++)
                {
                    var v = verts[k];
                    if (skirtEdges[0] && Mathf.Abs(v.x) < 1e-3f) Add(edgeVerts, 0, k);
                    if (skirtEdges[1] && Mathf.Abs(v.x - T) < 1e-3f) Add(edgeVerts, 1, k);
                    if (skirtEdges[2] && Mathf.Abs(v.z) < 1e-3f) Add(edgeVerts, 2, k);
                    if (skirtEdges[3] && Mathf.Abs(v.z - T) < 1e-3f) Add(edgeVerts, 3, k);
                }
                foreach (var kv in edgeVerts)
                {
                    bool alongX = kv.Key >= 2;
                    var line = kv.Value.GroupBy(k => alongX ? verts[k].x : verts[k].z).Select(g2 => g2.First()).OrderBy(k => alongX ? verts[k].x : verts[k].z).ToList();
                    for (int s = 0; s + 1 < line.Count; s++)
                    {
                        int a = line[s], b = line[s + 1], b0 = verts.Count;
                        verts.Add(verts[a]); verts.Add(verts[b]); verts.Add(verts[a] - new Vector3(0, skirt, 0)); verts.Add(verts[b] - new Vector3(0, skirt, 0));
                        for (int q = 0; q < 4; q++) cols.Add(new Color32(120, 110, 90, 255));
                        tris.AddRange(new[] { b0, b0 + 1, b0 + 2, b0 + 1, b0 + 3, b0 + 2, b0, b0 + 2, b0 + 1, b0 + 1, b0 + 2, b0 + 3 });   // both faces
                    }
                }
            }
            var mesh = new Mesh { name = stage, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        static void Add(Dictionary<int, List<int>> d, int k, int v) { if (!d.TryGetValue(k, out var l)) d[k] = l = new List<int>(); l.Add(v); }

        /// <summary>Option A: one TerrainData per tile from the cells' height outputs (33 x 33 = 8 m), plus a 32 x 32 colour
        /// layer from the surface colours (the same colours option B draws per vertex).</summary>
        static void BuildTerrainData(WorldGen.Options opt, IGrouping<string, WorldGen.Cell> grp, string dir, WorldGenTerrain.Source src)
        {
            int N = WorldGen.HeightStage.N;
            var h = new float[TileRes, TileRes];
            var col = new Color32[TileRes * TileRes];
            int ci0 = grp.Min(c => c.I), cj0 = grp.Min(c => c.J);
            foreach (var c in grp)
            {
                var hs = WorldGen.HeightStage.Read(File.ReadAllBytes(opt.Store.OutPath("height", c)));
                var sf = WorldGen.MeshBytes.Read(File.ReadAllBytes(opt.Store.OutPath("surface", c)));
                for (int j = 0; j < N; j++)
                    for (int i = 0; i < N; i++)
                    {
                        int gi = (c.I - ci0) * (N - 1) + i, gj = (c.J - cj0) * (N - 1) + j;
                        h[gj, gi] = Mathf.Clamp01((hs[j * N + i] - TerrainBaseY) / TerrainHeightRange);
                        col[gj * TileRes + gi] = sf.cols[j * N + i];
                    }
            }
            string tdPath = $"{dir}/{grp.Key}_terrain.asset";
            var td = AssetDatabase.LoadAssetAtPath<TerrainData>(tdPath);
            bool fresh = td == null;
            if (fresh) td = new TerrainData();
            td.heightmapResolution = TileRes;
            // only what one colour layer needs: Unity's defaults (1024 detail, 512 splat, 1024 base map) would dominate the asset size
            td.SetDetailResolution(0, 8);
            td.alphamapResolution = 16;
            td.baseMapResolution = 16;
            td.size = new Vector3(WorldGrid.TileM, TerrainHeightRange, WorldGrid.TileM);
            td.SetHeights(0, 0, h);
            // colour layer: one texel per 8 m cell centre (mean of its corners), stretched over the tile
            var tex = new Texture2D(TileRes - 1, TileRes - 1, TextureFormat.RGBA32, false) { name = grp.Key + "_colour", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[(TileRes - 1) * (TileRes - 1)];
            for (int j = 0; j < TileRes - 1; j++)
                for (int i = 0; i < TileRes - 1; i++)
                {
                    var a = col[j * TileRes + i]; var b = col[j * TileRes + i + 1]; var c = col[(j + 1) * TileRes + i]; var d = col[(j + 1) * TileRes + i + 1];
                    px[j * (TileRes - 1) + i] = new Color32((byte)((a.r + b.r + c.r + d.r) / 4), (byte)((a.g + b.g + c.g + d.g) / 4), (byte)((a.b + b.b + c.b + d.b) / 4), 255);
                }
            tex.SetPixels32(px); tex.Apply(false);
            string texPath = $"{dir}/{grp.Key}_colour.asset";
            var oldTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (oldTex != null) { EditorUtility.CopySerialized(tex, oldTex); tex = oldTex; } else AssetDatabase.CreateAsset(tex, texPath);
            string layerPath = $"{dir}/{grp.Key}_layer.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (layer == null) { layer = new TerrainLayer(); AssetDatabase.CreateAsset(layer, layerPath); }
            layer.diffuseTexture = tex; layer.tileSize = new Vector2(WorldGrid.TileM, WorldGrid.TileM); layer.tileOffset = Vector2.zero;
            EditorUtility.SetDirty(layer);
            td.terrainLayers = new[] { layer };
            if (fresh) AssetDatabase.CreateAsset(td, tdPath); else EditorUtility.SetDirty(td);
        }

        // ================================================================== seams and probes

        /// <summary>Max world-height difference along every shared tile edge, sampled at the 8 m nodes, and the max
        /// difference from the terrain source (A: 16-bit quantisation; B: float storage).</summary>
        static (double seam, double vsSource) Seams(string mode, GameObject root, WorldGenTerrain.Source src, double ox, double oz, Vector3 shift = default)
        {
            double seam = 0, vs = 0;
            var tiles = new Dictionary<string, Transform>();
            foreach (Transform t in root.transform) if (t.name.StartsWith("T_")) tiles[t.name] = t;
            foreach (var kv in tiles)
            {
                var p = WorldGrid.ParseCell("C" + kv.Key.Substring(1));
                foreach (var (di, dj) in new[] { (1, 0), (0, 1) })
                {
                    if (!tiles.TryGetValue(WorldGrid.TileName(p.Item1 + di, p.Item2 + dj), out var nb)) continue;
                    for (int s = 0; s < TileRes; s++)
                    {
                        float lx = di == 1 ? WorldGrid.TileM : s * 8f, lz = dj == 1 ? WorldGrid.TileM : s * 8f;
                        var world = kv.Value.position + new Vector3(lx, 0, lz);
                        double h1 = GroundAt(mode, kv.Value, world), h2 = GroundAt(mode, nb, world);
                        seam = Math.Max(seam, Math.Abs(h1 - h2));
                        vs = Math.Max(vs, Math.Abs(h1 - src.HeightAt(world.x + shift.x + ox, world.z + shift.z + oz)));
                    }
                }
            }
            return (seam, vs);
        }

        /// <summary>The ground height of one tile at a world point on or inside its edge (A: TerrainData; B: the mesh vertex).</summary>
        static double GroundAt(string mode, Transform tile, Vector3 world)
        {
            var ground = tile.Find("ground");
            Vector3 local = world - tile.position;
            if (mode == "A")
            {
                var ter = ground.GetComponent<Terrain>();
                return ter.transform.position.y + ter.terrainData.GetInterpolatedHeight(Mathf.Clamp01(local.x / WorldGrid.TileM), Mathf.Clamp01(local.z / WorldGrid.TileM));
            }
            var mesh = ground.GetComponent<MeshFilter>().sharedMesh;
            var vs = mesh.vertices;
            double best = double.NaN, bd = double.MaxValue;
            foreach (var v in vs)
            {
                double d = Math.Abs(v.x - local.x) + Math.Abs(v.z - local.z);
                if (d < bd && v.y > -1e5) { bd = d; best = v.y + tile.position.y; if (d < 1e-3) break; }
            }
            return best;
        }

        /// <summary>Ground heights by ray at fixed true positions (converted with the current origin shift).</summary>
        static List<double> Probe(GameObject root, double ox, double oz, Vector3 shift)
        {
            var list = new List<double>();
            for (int k = 0; k < 40; k++)
            {
                double tx = 13 + k * 18.7, tz = 760 - k * 17.3;
                var from = new Vector3((float)tx - shift.x, 2000, (float)tz - shift.z);
                list.Add(Physics.Raycast(from, Vector3.down, out var hit, 4000) ? hit.point.y : double.NaN);
            }
            return list;
        }

        // ================================================================== incremental tile rebuild

        static void IncrementalTiles(WorldGenMap.Map map, WorldGenMap.Frozen frozen, WorldGenTerrain.Source src, List<WorldGen.Cell> cells, WorldGen.Options opt,
                                     double ox, double oz, Horizon horizon, float skirt, ModeStats a, ModeStats b)
        {
            // edit the north ghat (copy), regenerate the copy's store, rebuild only the tiles whose cells changed
            var d1 = WorldGenTerrain.Source.Clone(src.D);
            var gh = d1.ghats.First(x => x.key == "slot.k.ghat-north");
            double zmax = gh.poly.Where((v, i) => i % 2 == 1).Max();
            for (int k = 1; k < gh.poly.Length; k += 2) if (gh.poly[k] == zmax) gh.poly[k] += 4;
            var r = RunCopy(map, frozen, new WorldGenTerrain.Source(d1), cells, opt, "edit-ghat-tiles");
            var changedTiles = r.regenerated.Select(s => cells.First(c => c.Name == s.Split('/')[1]).Tile).ToHashSet();
            var copyOpt = new WorldGen.Options { Store = new WorldGen.Store(Path.Combine(ProjectRoot, "Temp", "WorldGenG2", "edit-ghat-tiles")) };
            foreach (var st in new[] { a, b })
            {
                string mode = st.mode.StartsWith("A") ? "A" : "B";
                var sw = Stopwatch.StartNew();
                var s2 = BuildMode(mode, copyOpt, cells, new WorldGenTerrain.Source(d1), ox, oz, horizon, skirt, changedTiles);
                st.incrementalMs = s2.buildMs;   // the tile rebuild itself (scene save and measurements excluded)
                st.incrementalTiles = s2.tilesBuilt;
            }
            Check("Incremental terrain: a local edit rebuilds only the tiles it touches, in both approaches", changedTiles.Count > 0 && changedTiles.Count < 9 && a.incrementalTiles == changedTiles.Count && b.incrementalTiles == changedTiles.Count,
                  $"ghat edit: {r.generated} cell stages, {changedTiles.Count} of 9 tiles ({string.Join(" ", changedTiles)}); A {a.incrementalMs:F0} ms, B {b.incrementalMs:F0} ms (tile assets only)");
            // restore the real tiles
            BuildMode("A", opt, cells, src, ox, oz, horizon, skirt, changedTiles);
            BuildMode("B", opt, cells, src, ox, oz, horizon, skirt, changedTiles);
        }

        // ================================================================== landmark visibility

        [Serializable] public class Observer { public double x, z, eye; public string kind; public bool fort, spire; }
        [Serializable] class VisDump { public List<Observer> observers = new List<Observer>(); }

        static void Visibility(WorldGenMap.Map map, WorldGenTerrain.Source src, double ox, double oz)
        {
            var obs = new List<Observer>();
            foreach (var r in map.roads.Where(r => r.poly != null && r.poly.Length >= 6))
                foreach (var (x, z, _, _) in Along(r.pts, 16))
                    if (x >= ox && x <= ox + 768 && z >= oz && z <= oz + 768 && double.IsNaN(src.WaterLevelAt(x, z, 0))) obs.Add(new Observer { x = x, z = z, kind = "street" });
            foreach (var p in map.points.Where(p => p.kind == "chowk" && p.x >= ox && p.x <= ox + 768 && p.z >= oz && p.z <= oz + 768)) obs.Add(new Observer { x = p.x, z = p.z, kind = "chowk" });
            foreach (var g in src.D.ghats) { var b = src.GhatBounds(g); obs.Add(new Observer { x = b.x0 + 1, z = (b.z0 + b.z1) / 2, kind = "ghat top" }); }
            double eye = src.D.@params.eyeM;
            var lines = new List<string>();
            foreach (var L in src.D.landmarks)
            {
                double top = Math.Max(L.ground, src.Base(L.x, L.z)) + L.height;
                int seen = 0;
                foreach (var o in obs)
                {
                    o.eye = src.HeightAt(o.x, o.z) + eye;
                    bool vis = Sight(src, ox, oz, o.x, o.z, o.eye, L.x, L.z, top);
                    if (L.key == "sky.k.fort") o.fort = vis; else o.spire = vis;
                    if (vis) seen++;
                }
                lines.Add($"{L.id} {L.name}: top {top:F0} m; seen from {seen} of {obs.Count} observers ({(double)seen / Math.Max(1, obs.Count):P0}): " +
                          string.Join(", ", obs.GroupBy(o => o.kind).Select(gk => $"{gk.Key} {gk.Count(o => L.key == "sky.k.fort" ? o.fort : o.spire)}/{gk.Count()}")));
            }
            Check("Landmark visibility over the generated terrain (terrain only; re-check after G3 buildings)", obs.Count > 50, string.Join("; ", lines));
            Measure("visibility: " + string.Join("; ", lines) + "; eye 1.7 m; observers: neighbourhood street centrelines every 16 m, chowks, ghat tops; M4 measured 100% of public spaces for both");
            var vd = new VisDump { observers = obs };
            File.WriteAllText(Path.Combine(ReportDir, "g2-visibility.json"), JsonUtility.ToJson(vd));
        }

        /// <summary>Terrain line of sight: the 8 m G2 surface inside the 3 x 3 tiles, M4's 32 m ground beyond them (as M4's
        /// own V27 check used), the 128 m basin outside the export window.</summary>
        internal static bool Sight(WorldGenTerrain.Source src, double ox, double oz, double x0, double z0, double y0, double x1, double z1, double y1)
        {
            double Ground(double x, double z) => x >= ox && x <= ox + 768 && z >= oz && z <= oz + 768 ? src.HeightAt(x, z) : src.InBase(x, z) ? src.Base(x, z) : src.Basin(x, z);
            double len = Math.Sqrt(Sq(x1 - x0) + Sq(z1 - z0));
            for (double s = 4; s < len - 20; s += (s < 1500 ? 8 : 32))
            {
                double t = s / len;
                double x = x0 + (x1 - x0) * t, z = z0 + (z1 - z0) * t, y = y0 + (y1 - y0) * t;
                if (Ground(x, z) > y) return false;
            }
            return true;
        }

        // ================================================================== preview dump

        [Serializable] class GridDump
        {
            public double x0, z0, step, flatG1; public int n;
            public float[] h; public float[] water;
            public List<float> ghats = new List<float>();
            public List<string> ghatNames = new List<string>();
            public double[] river; public float[] riverHw;
            public List<string> slopeTop = new List<string>();
            public List<float> slopeTopXZ = new List<float>();
            public List<float> streets = new List<float>();
        }

        static void Dump(WorldGenMap.Map map, WorldGenTerrain.Source src, float[] grid, int G, double ox, double oz, List<(double deg, double x, double z)> sorted)
        {
            var d = new GridDump { x0 = ox, z0 = oz, step = WorldGenTerrain.LatticeM, n = G, h = grid, flatG1 = map.neighbourhood.ground, water = new float[G * G] };
            for (int j = 0; j < G; j++)
                for (int i = 0; i < G; i++)
                {
                    double x = ox + i * d.step, z = oz + j * d.step;
                    double lv = src.WaterLevelAt(x, z, 0);
                    d.water[j * G + i] = double.IsNaN(lv) ? -9999f : (float)lv;
                }
            foreach (var g in src.D.ghats) { var b = src.GhatBounds(g); d.ghats.AddRange(new[] { (float)b.x0, (float)b.x1, (float)b.z0, (float)b.z1, (float)b.edge, (float)g.waterLevel }); d.ghatNames.Add(g.name); }
            d.river = src.D.rivers[0].pts; d.riverHw = src.D.rivers[0].halfWidths.Select(v => (float)v).ToArray();
            foreach (var s in sorted.Take(20)) { d.slopeTop.Add($"{s.deg:F2}"); d.slopeTopXZ.Add((float)s.x); d.slopeTopXZ.Add((float)s.z); }
            foreach (var r in map.roads.Where(r => r.poly != null && r.poly.Length >= 6)) { d.streets.Add(r.pts.Length / 2); d.streets.AddRange(r.pts.Select(v => (float)v)); }
            File.WriteAllText(Path.Combine(ReportDir, "g2-grid.json"), JsonUtility.ToJson(d));
        }

        // ================================================================== helpers

        static IEnumerable<(string key, string cls, double width, double[] pts, double[] bridges)> Roads(WorldGenMap.Map map, WorldGenTerrain.Source src)
        {
            // every M4 bridge span applies to every road: a neighbourhood street that joins a trunk road's bridge is on
            // its deck there (st.station runs onto road.k.station's bridge for its last 65 m)
            var bridges = src.D.roads.SelectMany(r => r.bridges ?? Array.Empty<double>()).ToArray();
            foreach (var r in map.roads.Where(r => r.poly != null && r.poly.Length >= 6)) yield return (r.key, r.cls, r.width > 0 ? r.width : 8, r.pts, bridges);
            foreach (var r in src.D.roads) yield return (r.key, r.cls, 12, r.pts, bridges);
        }

        internal static IEnumerable<(double x, double z, double dx, double dz)> Along(double[] pts, double every)
        {
            for (int k = 0; k + 3 < pts.Length; k += 2)
            {
                double ax = pts[k], az = pts[k + 1], bx = pts[k + 2], bz = pts[k + 3];
                double len = Math.Sqrt(Sq(bx - ax) + Sq(bz - az));
                if (len < 1e-6) continue;
                double dx = (bx - ax) / len, dz = (bz - az) / len;
                for (double s = 0; s < len; s += every) yield return (ax + dx * s, az + dz * s, dx, dz);
            }
        }

        static bool OnBridge(double[] b, double x, double z)
        {
            for (int k = 0; k + 3 < b.Length; k += 4)
            {
                double ax = b[k], az = b[k + 1], bx = b[k + 2], bz = b[k + 3];
                double vx = bx - ax, vz = bz - az, L2 = vx * vx + vz * vz;
                double t = L2 > 0 ? Math.Max(0, Math.Min(1, ((x - ax) * vx + (z - az) * vz) / L2)) : 0;
                if (Math.Sqrt(Sq(x - ax - t * vx) + Sq(z - az - t * vz)) < 20) return true;
            }
            return false;
        }

        static double GradeLimit(WorldGenTerrain.Grades g, string cls)
        {
            var f = typeof(WorldGenTerrain.Grades).GetField(cls);
            return f != null ? (double)f.GetValue(g) : 0.08;
        }

        static long Key(double x, double z) => ((long)Math.Round(x * 100) << 32) ^ ((long)Math.Round(z * 100) & 0xffffffffL);
        static double Sq(double v) => v * v;
        static double Deg(double grad) => Math.Atan(grad) * 180 / Math.PI;
    }
}
#endif
