#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G1 checks (Docs/G1_PLAN.md; his G1 requirements 1-10, 2026-12-13). Every destructive or failure test runs on a
    /// throw-away store under <c>Temp/WorldGenTests/</c> and on copies of the map; the approved map, the frozen registry
    /// and player saves are only read.
    ///
    /// <c>FPSKitBatch.VerifyWorldGenSeeds</c> (G1.1): C# seeds and grid names equal Python's on the shared vectors, and
    /// the approved map imports clean.
    /// <c>FPSKitBatch.VerifyWorldGen</c> (G1.2-G1.3): the framework tests and the 1/2/4-worker timings.
    /// Results go to <c>Build/WorldGen/g1-report.json</c> and the log (lines starting "[WorldGenTest]").
    /// </summary>
    public static class FPSKitWorldGenTest
    {
        [Serializable] class SeedV { public string key; public long @base; public int seed; }
        [Serializable] class GridV { public double x, z; public string cell, tile, region; }
        [Serializable] class Vectors { public List<SeedV> seeds = new List<SeedV>(); public List<GridV> grid = new List<GridV>(); }

        [Serializable] public class Result { public string name; public bool pass; public string detail; }

        [Serializable]
        public class G1Report
        {
            public string suite, utc, machine;
            public int passed, failed;
            public List<Result> results = new List<Result>();
            public List<string> timings = new List<string>();
        }

        static G1Report _rep;

        static void Check(string name, bool pass, string detail = "")
        {
            _rep.results.Add(new Result { name = name, pass = pass, detail = detail });
            if (pass) _rep.passed++; else _rep.failed++;
            Debug.Log($"[WorldGenTest] {(pass ? "PASS" : "FAIL")} {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
        }

        static void Begin(string suite) => _rep = new G1Report { suite = suite, utc = DateTime.UtcNow.ToString("o"), machine = Environment.MachineName + ", " + Environment.ProcessorCount + " CPUs" };

        static int End()
        {
            var dir = Path.Combine(WorldGenMap.ProjectRoot, "Build", "WorldGen");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, $"g1-{_rep.suite}.json"), JsonUtility.ToJson(_rep, true));
            Debug.Log($"[WorldGenTest] {_rep.suite}: {_rep.passed} passed, {_rep.failed} failed");
            return _rep.failed == 0 ? 0 : 1;
        }

        // ================================================================== G1.1

        public static int Seeds()
        {
            Begin("seeds");
            try
            {
                var v = JsonUtility.FromJson<Vectors>(File.ReadAllText(Path.Combine(WorldGenMap.ProjectRoot, "WorldPlan", "fixtures", "g1_vectors.json")));
                int bad = 0; string first = "";
                foreach (var s in v.seeds)
                {
                    int got = WorldKeySeed.Seed(s.key, s.@base);
                    if (got != s.seed) { bad++; if (first == "") first = $"'{s.key}' base {s.@base}: C# {got}, Python {s.seed}"; }
                }
                Check("G1.1 key seeds equal Python's", v.seeds.Count > 3000 && bad == 0, $"{v.seeds.Count} vectors, {bad} differ {first}");
                bad = 0; first = "";
                foreach (var g in v.grid)
                {
                    string c = WorldGrid.CellName(g.x, g.z), t = WorldGrid.TileName(g.x, g.z), r = WorldGrid.RegionName(g.x, g.z);
                    if (c != g.cell || t != g.tile || r != g.region) { bad++; if (first == "") first = $"({g.x}, {g.z}): C# {c} {t} {r}, Python {g.cell} {g.tile} {g.region}"; }
                }
                Check("G1.1 grid names equal Python's", v.grid.Count >= 500 && bad == 0, $"{v.grid.Count} vectors, {bad} differ {first}");

                var map = WorldGenMap.Load();
                var frozen = WorldGenMap.LoadFrozen();
                var problems = WorldGenMap.Validate(map, frozen);
                Check("G1.1 the approved map imports with every frozen id", problems.Count == 0,
                      $"{map.slots.Count} slots, {map.districts.Count} districts, {map.roads.Count} roads, {map.points.Count} points; " +
                      $"{frozen.generationIds.Count} frozen generation ids; {problems.Count} problems {string.Join("; ", problems.Take(3))}");
                Check("G1.1 the map is the approved baseline", map.tag == "m4-approved" && map.commit == "7cc1c6cf", $"{map.tag} {map.commit}");

                var a = WorldKeySeed.For("slot.k.family-home", 7); var b = WorldKeySeed.For("slot.k.family-home", 7);
                bool same = true; for (int i = 0; i < 100; i++) same &= a.NextU64() == b.NextU64();
                Check("G1.1 per-element generators repeat exactly", same);
            }
            catch (Exception e) { Check("G1.1 ran", false, e.ToString()); }
            return End();
        }

        // ================================================================== G1.2 - G1.3

        static string TestRoot(string name)
        {
            var p = Path.Combine(WorldGenMap.ProjectRoot, "Temp", "WorldGenTests", name);
            if (Directory.Exists(p)) Directory.Delete(p, true);
            return p;
        }

        static WorldGen.Options Opt(string root, WorldGenMap.Map map, List<WorldGen.Cell> cells, int workers = 1)
            => new WorldGen.Options { Store = new WorldGen.Store(root), Map = map, Frozen = _frozen, Cells = cells, Workers = workers, Log = s => Debug.Log("[WorldGen] " + s) };

        static WorldGenMap.Frozen _frozen;

        static Dictionary<string, string> OutputHashes(WorldGen.Options o)
        {
            var d = new Dictionary<string, string>();
            foreach (var st in WorldGen.Stages)
                foreach (var c in o.Cells)
                {
                    var p = o.Store.OutPath(st.Id, c);
                    d[st.Id + "/" + c.Name] = File.Exists(p) ? WorldGen.Sha(File.ReadAllBytes(p)) : "missing";
                }
            return d;
        }

        /// <summary>slot id -> cell, from the generated massing outputs themselves.</summary>
        static Dictionary<string, string> GeneratedIds(WorldGen.Options o)
        {
            var d = new Dictionary<string, string>();
            foreach (var c in o.Cells)
            {
                var p = o.Store.OutPath("massing", c);
                if (!File.Exists(p)) continue;
                foreach (var e in WorldGen.MeshBytes.Read(File.ReadAllBytes(p)).elements) d[e.id] = c.Name;
            }
            return d;
        }

        static List<string> Diff(Dictionary<string, string> a, Dictionary<string, string> b) =>
            a.Keys.Union(b.Keys).Where(k => !a.TryGetValue(k, out var x) || !b.TryGetValue(k, out var y) || x != y).OrderBy(k => k).ToList();

        public static int Framework()
        {
            Begin("framework");
            try { RunFramework(); }
            catch (Exception e) { Check("framework suite ran to the end", false, e.ToString()); }
            return End();
        }

        static void RunFramework()
        {
            var map = WorldGenMap.Load();
            _frozen = WorldGenMap.LoadFrozen();
            var cells = WorldGen.NeighbourhoodArea(map);
            var regions = cells.Select(c => c.Region).Distinct().OrderBy(r => r).ToList();
            int S = WorldGen.Stages.Length * cells.Count;   // cell-stage outputs in the area (G1: 3 x 64; G2: 4 x 64)
            Check("G1.2 test area: 8 x 8 cells across storage regions", cells.Count == 64 && regions.Count >= 2, $"{cells.Count} cells, regions {string.Join(" ", regions)}");

            // ---- 1. identical inputs -> identical results; and a second run regenerates nothing
            var a = Opt(TestRoot("a"), map, cells, 1);
            var ra = WorldGen.Run(a);
            Check("G1.2 a clean run generates and publishes every cell stage", ra.ok && ra.generated == S && ra.published == regions.Count,
                  $"generated {ra.generated}, published {ra.published}, {ra.wallMs:F0} ms; {string.Join("; ", ra.notes.Take(3))}");
            var hashA = OutputHashes(a);
            var idsA = GeneratedIds(a);
            int slotsInArea = map.slots.Count(s => cells.Any(c => c.I == WorldGrid.Index(s.cx, 128) && c.J == WorldGrid.Index(s.cz, 128)));
            bool InArea(WorldGenMap.Slot s) => cells.Any(c => c.I == WorldGrid.Index(s.cx, 128) && c.J == WorldGrid.Index(s.cz, 128));
            // a storey edit that really changes the block (storeys x 3.2 m under the height limit; reserved slots are placeholders)
            float H(WorldGenMap.Slot s, int st) { float h = Math.Max(3.2f, st * 3.2f); return s.heightLimit > 0 ? Math.Min(h, s.heightLimit) : h; }
            bool Editable(WorldGenMap.Slot s) => InArea(s) && !s.secured && !string.IsNullOrEmpty(s.design) && s.storeys >= 1 && H(s, s.storeys + 1) != H(s, s.storeys);
            Check("2. every slot of the area is generated under its stable id", idsA.Count == slotsInArea && map.slots.Where(InArea).All(s => idsA.ContainsKey(s.id)),
                  $"{idsA.Count} ids generated, {slotsInArea} slots in the area");
            var ra2 = WorldGen.Run(a);
            Check("1. a rerun with identical inputs regenerates nothing and changes nothing", ra2.ok && ra2.generated == 0 && ra2.skipped == S && ra2.outputHash == ra.outputHash,
                  $"generated {ra2.generated}, skipped {ra2.skipped}");
            foreach (int w in new[] { 2, 4 })
            {
                var b = Opt(TestRoot("w" + w), map, cells, w);
                var rb = WorldGen.Run(b);
                Check($"1. identical results with {w} workers (byte for byte)", rb.ok && rb.outputHash == ra.outputHash && Diff(hashA, OutputHashes(b)).Count == 0,
                      $"{rb.outputHash.Substring(0, 12)} vs {ra.outputHash.Substring(0, 12)}");
            }

            // ---- 7 (setup). state saved against occupied slots, keyed by stable id (Save v2 'entities' contract), kept outside the store
            var occupied = new[] { "slot.k.family-home", "slot.k.patel-kirana", "slot.k.crime-data-station" }
                .Select(k => map.slots.First(s => s.key == k).id).ToList();
            var interiorHouse = map.slots.Where(s => InArea(s) && s.interior && !string.IsNullOrEmpty(s.design)).OrderBy(s => s.id).First();
            occupied.Add(interiorHouse.id);
            var save = occupied.ToDictionary(id => id, id => $"fridge: 3 items; door: unlocked ({id})");
            var savePath = Path.Combine(TestRoot("save"), "entities.json");
            Directory.CreateDirectory(Path.GetDirectoryName(savePath));
            File.WriteAllText(savePath, string.Join("\n", save.Select(kv => kv.Key + "\t" + kv.Value)));

            // ---- 3 + 5 + 10. edit one building: only its cell's massing regenerates; everything else keeps bytes and ids
            var m3 = WorldGenMap.Clone(map);
            var target = m3.slots.Where(s => Editable(s) && !occupied.Contains(s.id)).OrderBy(s => s.id).Skip(40).First();
            target.storeys += 1;
            var o3 = Opt(a.Store.Root, m3, cells, 2);
            o3.Occupied = new HashSet<string>(occupied);
            var r3 = WorldGen.Run(o3);
            var h3 = OutputHashes(o3);
            var changed3 = Diff(hashA, h3);
            string tcell = WorldGrid.CellName(target.cx, target.cz);
            Check("3. editing one building regenerates only that building's cell", r3.ok && r3.generated == 1 && changed3.SequenceEqual(new[] { "massing/" + tcell }),
                  $"{target.id} {target.key} storeys +1: regenerated {string.Join(", ", r3.regenerated)}; changed {string.Join(", ", changed3)}");
            var ids3 = GeneratedIds(o3);
            Check("5. unchanged placements keep their stable ids and cells", Diff(idsA, ids3).Count == 0, $"{ids3.Count} ids compared");
            Check("10. a local edit does not rebuild the world", r3.generated == 1 && r3.skipped == S - 1, $"{r3.generated} of {S} cell stages regenerated");

            // ---- 4. edit one district: only cells it touches regenerate their surface; no building changes
            var m4 = WorldGenMap.Clone(m3);
            var ctx = new WorldGen.Context(m4, cells);
            var dist = m4.districts.Where(d => cells.Any(c => ctx.Districts(c).Contains(d)))
                                   .OrderBy(d => cells.Count(c => ctx.Districts(c).Contains(d))).First();
            var touched = cells.Where(c => ctx.Districts(c).Contains(dist)).Select(c => "surface/" + c.Name).ToList();
            dist.style = dist.style == "park" ? "old_mixed" : "park";
            var o4 = Opt(a.Store.Root, m4, cells, 2);
            o4.Occupied = new HashSet<string>(occupied);
            var r4 = WorldGen.Run(o4);
            var h4 = OutputHashes(o4);
            var changed4 = Diff(h3, h4);
            Check("4. editing one district regenerates only the cells it covers, and no building",
                  r4.ok && changed4.All(k => touched.Contains(k)) && r4.regenerated.All(k => touched.Contains(k)) && !changed4.Any(k => k.StartsWith("massing")),
                  $"{dist.id} {dist.key} style changed: {r4.regenerated.Count} regenerated (it covers {touched.Count} cells); changed {changed4.Count}");
            Check("10. a district edit regenerates only its own cells", r4.generated == touched.Count && touched.Count < 64, $"{r4.generated} of {S} cell stages");

            // ---- 7. saved state on occupied slots survives regeneration (resolved against the published output)
            var pubIds = new HashSet<string>(regions.SelectMany(r => WorldGen.PublishedIds(o4.Store, r)));
            var lines = File.ReadAllLines(savePath).Select(l => l.Split('\t')).ToList();
            Check("7. saved state for occupied slots resolves after regeneration", lines.All(l => pubIds.Contains(l[0])) && lines.Count == occupied.Count,
                  $"{lines.Count} saved entries: {string.Join(", ", lines.Select(l => l[0]))}");
            // a regeneration that would delete an occupied slot is refused; the previous published output stays whole
            var m7 = WorldGenMap.Clone(m4);
            var victim = m7.slots.First(s => s.id == interiorHouse.id);
            m7.slots.Remove(victim);
            var frozenCopy = JsonUtility.FromJson<WorldGenMap.Frozen>(JsonUtility.ToJson(_frozen));
            frozenCopy.generationIds.Remove(victim.id);            // so the frozen check does not stop it first: the occupancy rule must
            var o7 = Opt(a.Store.Root, m7, cells, 2);
            o7.Frozen = frozenCopy;
            o7.Occupied = new HashSet<string>(occupied);
            var vregion = new WorldGen.Cell(WorldGrid.Index(victim.cx, 128), WorldGrid.Index(victim.cz, 128)).Region;
            var before7 = WorldGen.PublishedHash(o7.Store, vregion);
            var r7 = WorldGen.Run(o7);
            Check("7. a regeneration that would delete an occupied slot is refused, and the published output is untouched",
                  !r7.ok && r7.publishRefused >= 1 && WorldGen.PublishedHash(o7.Store, vregion) == before7 && WorldGen.PublishedIds(o7.Store, vregion).Contains(victim.id),
                  $"refused {r7.publishRefused}: {r7.notes.FirstOrDefault(n => n.Contains("occupied"))}");
            // restore: m4 again (the victim back) -> its cell regenerates, the store is consistent again
            var r7b = WorldGen.Run(o4);
            // G3b (2026-12-14): the slot's placement stages follow its massing in the same cell
            Check("7. restoring the slot regenerates only its cell and publishes again", r7b.ok && r7b.generated >= 1 && r7b.regenerated.Select(k => k.Split('/')[1]).Distinct().Count() == 1,
                  $"{r7b.generated} regenerated: {string.Join(", ", r7b.regenerated)}");

            // ---- 8. a missing frozen id makes validation fail (nothing is generated)
            var m8 = WorldGenMap.Clone(map);
            var fz = m8.slots.First(s => s.key == "slot.k.old-stepwell");
            m8.slots.Remove(fz);
            var r8 = WorldGen.Run(Opt(TestRoot("missing"), m8, cells, 1));
            Check("8. a missing frozen id fails validation and nothing is generated", !r8.ok && r8.generated == 0 && (r8.error ?? "").Contains(fz.id), r8.error);
            var m8b = WorldGenMap.Clone(map);
            m8b.slots.First(s => s.key == "slot.k.family-home").id = "SLT-999999";
            var p8b = WorldGenMap.Validate(m8b, _frozen);
            Check("8. a frozen id moved to a different number fails validation", p8b.Any(p => p.Contains("SLT-000003")), p8b.FirstOrDefault());

            // ---- 6. a retired id is never given to anything else
            var m6 = WorldGenMap.Clone(map);
            var retiredId = _frozen.retired.First();
            m6.slots.First(s => s.interior && !s.secured).id = retiredId;
            var p6 = WorldGenMap.Validate(m6, _frozen);
            Check("6. a map that reuses a retired id is refused", p6.Any(p => p.Contains(retiredId) && p.Contains("retired")), p6.FirstOrDefault(p => p.Contains("retired")));
            var m6b = WorldGenMap.Clone(map);
            m6b.points.Add(new WorldGenMap.Point { id = map.slots[0].id, key = "poi.duplicate", kind = "test", x = map.slots[0].cx, z = map.slots[0].cz });
            Check("6. one id given to two elements is refused", WorldGenMap.Validate(m6b, _frozen).Any(p => p.Contains("used by")));

            // ---- 9. interrupted generation recovers without corrupting the published output
            var clean = Opt(TestRoot("clean"), map, cells, 1);
            var rc = WorldGen.Run(clean);
            var cleanHash = rc.outputHash;

            var o9 = Opt(TestRoot("crash"), map, cells, 2);
            o9.Crash = WorldGen.CrashPoint.AfterOutputBeforeManifest; o9.CrashAfter = 70;
            bool crashed = false;
            try { WorldGen.Run(o9); } catch (WorldGen.SimulatedCrash) { crashed = true; }
            var o9r = Opt(o9.Store.Root, map, cells, 2);
            var r9 = WorldGen.Run(o9r);
            Check("9a a run killed between an output and its checkpoint resumes, and ends identical to a clean run",
                  crashed && r9.ok && r9.outputHash == cleanHash && r9.skipped >= 69 && r9.generated <= S - 69,
                  $"crashed {crashed}; resume generated {r9.generated}, skipped {r9.skipped}");

            // damaged checkpoint: a truncated manifest is kept as .bad and rebuilt from the outputs
            var mf = Directory.GetFiles(o9r.Store.ManifestDir, "*.json").OrderBy(f => f).First();
            var txt = File.ReadAllText(mf);
            File.WriteAllText(mf, txt.Substring(0, txt.Length / 3));
            var r9b = WorldGen.Run(Opt(o9.Store.Root, map, cells, 2));
            Check("9b a damaged manifest is set aside (.bad) and the run recovers to the same output",
                  r9b.ok && r9b.outputHash == cleanHash && File.Exists(mf + ".bad") && r9b.notes.Any(n => n.Contains(".bad")),
                  $"regenerated {r9b.generated}; {r9b.notes.FirstOrDefault(n => n.Contains(".bad"))}");

            // damaged output: a truncated cell file is detected by its hash and regenerated
            var victimFile = o9.Store.OutPath("massing", cells[20]);
            var bytes = File.ReadAllBytes(victimFile);
            File.WriteAllBytes(victimFile, bytes.Take(bytes.Length / 2).ToArray());
            var r9c = WorldGen.Run(Opt(o9.Store.Root, map, cells, 2));
            Check("9c a damaged output file is detected and regenerated alone", r9c.ok && r9c.generated == 1 && r9c.outputHash == cleanHash, $"regenerated {string.Join(", ", r9c.regenerated)}");

            // crash in the middle of publishing: the previous published output comes back whole, then publishing completes
            var m9 = WorldGenMap.Clone(map);
            // the first region in publish order that holds an editable slot (the crash hits the first region published)
            var t9 = m9.slots.Where(Editable).OrderBy(s => new WorldGen.Cell(WorldGrid.Index(s.cx, 128), WorldGrid.Index(s.cz, 128)).Region, StringComparer.Ordinal).ThenBy(s => s.id).First();
            var region0 = new WorldGen.Cell(WorldGrid.Index(t9.cx, 128), WorldGrid.Index(t9.cz, 128)).Region;
            var pubBefore = WorldGen.PublishedHash(o9.Store, region0);
            t9.storeys += 2;
            var o9d = Opt(o9.Store.Root, m9, cells, 2);
            o9d.Crash = WorldGen.CrashPoint.MidPublish; o9d.CrashRegion = region0;
            bool crashed2 = false;
            try { WorldGen.Run(o9d); } catch (WorldGen.SimulatedCrash) { crashed2 = true; }
            bool liveGone = !Directory.Exists(o9d.Store.PublishedRegion(region0));
            var notes = new List<string>();
            WorldGen.RecoverPublish(o9d.Store, notes);
            Check("9d a crash mid-publish restores the previous published region intact", crashed2 && liveGone && WorldGen.PublishedHash(o9d.Store, region0) == pubBefore,
                  $"crashed {crashed2}; {string.Join("; ", notes)}");
            var r9e = WorldGen.Run(Opt(o9.Store.Root, m9, cells, 2));
            Check("9e after recovery the edit publishes", r9e.ok && WorldGen.PublishedHash(o9d.Store, region0) != pubBefore, $"published {r9e.published}");

            // ---- G1.3 retry, cancel, resume, pause
            var oR = Opt(TestRoot("retry"), map, cells, 4);
            oR.FailOnceCells = new HashSet<string> { cells[5].Name + "/massing", cells[40].Name + "/surface" };
            var rR = WorldGen.Run(oR);
            Check("G1.3 a transient failure is retried and the result is unchanged", rR.ok && rR.retried == 2 && rR.outputHash == cleanHash, $"retried {rR.retried}");

            var oC = Opt(TestRoot("cancel"), map, cells, 2);
            var cts = new CancellationTokenSource();
            oC.Cancel = cts.Token;
            oC.OnCellDone = n => { if (n == 50) cts.Cancel(); };
            var rC = WorldGen.Run(oC);
            int seen = rC.generated;
            var rC2 = WorldGen.Run(Opt(oC.Store.Root, map, cells, 2));
            Check("G1.3 cancel stops between cells; the next run resumes and completes identically", rC.cancelled && !rC.ok && rC2.ok && rC2.outputHash == cleanHash && rC2.skipped == seen,
                  $"cancelled after {seen}; resume generated {rC2.generated}, skipped {rC2.skipped}");

            var oP = Opt(TestRoot("pause"), map, cells, 2);
            Directory.CreateDirectory(oP.Store.Root);
            File.WriteAllText(oP.Store.PauseFile, "paused by the test");
            var pauseRelease = new Thread(() => { Thread.Sleep(1500); File.Delete(oP.Store.PauseFile); });
            pauseRelease.Start();
            var swP = Stopwatch.StartNew();
            var rP = WorldGen.Run(oP);
            pauseRelease.Join();
            Check("G1.3 a PAUSE file holds the workers until it is removed, then the run completes", rP.ok && swP.ElapsedMilliseconds >= 1400 && rP.outputHash == cleanHash,
                  $"{swP.ElapsedMilliseconds} ms with 1,500 ms of pause");

            // ---- G1.3 timings: 1 / 2 / 4 workers on the area, and a larger empty block (per-cell overhead)
            foreach (int w in new[] { 1, 2, 4 })
            {
                var o = Opt(TestRoot("time" + w), map, cells, w);
                o.Log = s => { };
                var r = WorldGen.Run(o);
                _rep.timings.Add($"area 8x8 cells, {w} worker(s): {r.wallMs:F0} ms wall, " + string.Join(", ", r.stages.Select(s => $"{s.stage} {s.ms:F0} ms ({s.workMs:F0} ms work)")) +
                                 $"; managed {r.peakManagedBytes / 1048576.0:F1} MB, process {r.processBytes / 1048576.0:F0} MB; hash {r.outputHash.Substring(0, 12)}");
                Check($"G1.3 timing run with {w} worker(s) is identical", r.ok && r.outputHash == cleanHash, _rep.timings.Last());
            }
            var big = WorldGen.Square(cells[0].I - 12, cells[0].J - 12, 32);   // 4 x 4 km around the area: the whole of Kesar's ring
            foreach (int w in new[] { 1, 4 })
            {
                var o = Opt(TestRoot("big" + w), map, big, w);
                o.Log = s => { };
                var r = WorldGen.Run(o);
                _rep.timings.Add($"Kesar 32x32 cells (4.1 km), {w} worker(s): {r.wallMs:F0} ms wall, {r.generated} cell stages, " +
                                 string.Join(", ", r.stages.Select(s => $"{s.stage} {s.ms:F0} ms")) + $"; process {r.processBytes / 1048576.0:F0} MB; ok {r.ok}");
                Check($"G1.3 32 x 32 cells with {w} worker(s) completes", r.ok, _rep.timings.Last());
            }
            foreach (var line in _rep.timings) Debug.Log("[WorldGenTest] timing: " + line);
        }

        // ================================================================== real process kill (run by Tools/worldgen-kill-test.sh)

        /// <summary>Phase "kill": generate into Build/WorldGenKill/ and kill this Unity process after N cells. Phase "resume":
        /// resume the same store and compare with a clean store; writes Build/WorldGen/g1-kill.json.</summary>
        public static int Kill(string phase, int after)
        {
            var map = WorldGenMap.Load();
            _frozen = WorldGenMap.LoadFrozen();
            var cells = WorldGen.NeighbourhoodArea(map);
            var root = Path.Combine(WorldGenMap.ProjectRoot, "Build", "WorldGenKill");
            if (phase == "kill")
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
                var o = Opt(root, map, cells, 2);
                o.Crash = WorldGen.CrashPoint.KillProcess; o.CrashAfter = after;
                WorldGen.Run(o);
                Debug.LogError("[WorldGenTest] the process was not killed");
                return 1;
            }
            Begin("kill");
            var done = Directory.Exists(Path.Combine(root, "manifest")) ? Directory.GetFiles(Path.Combine(root, "work"), "*.bin", SearchOption.AllDirectories).Length : 0;
            var r = WorldGen.Run(Opt(root, map, cells, 2));
            var c = WorldGen.Run(Opt(TestRoot("killclean"), map, cells, 2));
            Check("9. a Unity process killed mid-run (SIGKILL) resumes and ends identical to a clean run",
                  done > 0 && r.ok && r.outputHash == c.outputHash && r.skipped > 0,
                  $"{done} outputs on disk after the kill; resume generated {r.generated}, skipped {r.skipped}; {r.outputHash.Substring(0, 12)} vs {c.outputHash.Substring(0, 12)}");
            return End();
        }
    }
}
#endif
