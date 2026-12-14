#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;
using V2 = FPSKit.EditorTools.WorldGenStreets.V2;
using P = FPSKit.EditorTools.WorldGenPlacements;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G3b: approved designs in their slots and WORLD-004 placeholders in the rest, for the 3 x 3 Kesar tiles on terrain B
    /// (his decisions 2026-12-14: B for development, A frozen at terrain-a-frozen; G3b approved on the Studio). Generates
    /// every stage (G2, G3a, G3b) into its own store, then checks: coverage and stable ids (WORLD-006), contract fit
    /// (WORLD-005/002), entrances on the walking graph, plinths on the B surface (the three G2 sites rechecked), WORLD-004
    /// placeholders (sign from the rule's parameter, door gaps, nothing else on reserved land), WORLD-001/002/003 edits and
    /// swaps as incremental rebuilds, building state through Save v2 by placement id (WORLD-007; the game still loads v1),
    /// model fit in Unity, collision preparation, landmark visibility with buildings, and G3a regressions. Builds the scene
    /// WorldG3b_B_MeshChunks from G3a's B scene (run VerifyWorldGenG2 and VerifyWorldGenG3a first in the same job). No
    /// building is optimised here: the D Shop-House pilot is a separate step that stops for his phone test.
    /// Output: <c>Assets/FPSKit_Generated/WorldG3b/</c> (git-ignored) and <c>Build/WorldGen/g3b/</c>.
    /// </summary>
    public static class FPSKitWorldGenG3b
    {
        public const string OutRoot = "Assets/FPSKit_Generated/WorldG3b";
        public static string SceneB => OutRoot + "/WorldG3b_B_MeshChunks.unity";
        static string ProjectRoot => WorldGenMap.ProjectRoot;
        static string ReportDir => Path.Combine(ProjectRoot, "Build", "WorldGen", "g3b");
        static string StoreRoot => Path.Combine(ProjectRoot, "Build", "WorldGen", "g3bstore");
        static string G3aStoreRoot => Path.Combine(ProjectRoot, "Build", "WorldGen", "g3astore");
        static string TileDir => OutRoot + "/tiles";
        static string ModelRoot => FPSKitInspection.Folder + "/Source";
        static readonly string[] G3bStages = { "placements", "plinths" };
        static readonly string[] Earlier = { "height", "surface", "water", "massing", "streets", "streetdeco" };

        // ================================================================== report

        [Serializable] public class Result { public string id, name, status, detail; public bool pass; }
        [Serializable] public class TileStats { public string tile; public int buildings, placeholders, renderers, drawsEstimate, uniqueMeshes, plinthTris; public long buildingTris; }
        [Serializable] public class DesignFit { public string design; public int copies; public double overhangM, topM, heightLimit; public int contextHidden, neighboursHidden; public double fabricM, siteM; public string frame, outside, above, besideNames; }
        [Serializable] public class Report
        {
            public string utc, machine, baseline, outputHash, contractsHash;
            public int passed, failed, pending, held;
            public List<Result> results = new List<Result>();
            public List<TileStats> tiles = new List<TileStats>();
            public List<DesignFit> designs = new List<DesignFit>();
            public List<string> measurements = new List<string>(), pendingGraphics = new List<string>(), heldForDecision = new List<string>(), notes = new List<string>();
        }
        [Serializable] class Dump { public List<P.Placement> placements = new List<P.Placement>(); }

        static Report _rep;
        static void Check(string id, string name, bool pass, string detail = "")
        {
            _rep.results.Add(new Result { id = id, name = name, pass = pass, status = pass ? "PASS" : "FAIL", detail = detail });
            if (pass) _rep.passed++; else _rep.failed++;
            Debug.Log($"[WorldGenG3b] {(pass ? "PASS" : "FAIL")} {id} {name}" + (string.IsNullOrEmpty(detail) ? "" : $" ({detail})"));
        }
        static void Measure(string line) { _rep.measurements.Add(line); Debug.Log("[WorldGenG3b] measured: " + line); }
        static void Held(string id, string what) { _rep.heldForDecision.Add(id + " " + what); _rep.held++; Debug.Log($"[WorldGenG3b] HELD (his decision) {id} {what}"); }
        static void Pending(string what) { _rep.pendingGraphics.Add(what); _rep.pending++; Debug.Log("[WorldGenG3b] PENDING (graphics) " + what); }

        public static int Verify()
        {
            _rep = new Report { utc = DateTime.UtcNow.ToString("o"), machine = Environment.MachineName + ", " + Environment.ProcessorCount + " CPUs" };
            try { Run(); }
            catch (Exception e) { Check("G3B-RUN", "G3b suite ran to the end", false, e.ToString()); }
            finally { P.EditStamp.Clear(); WorldGenStreets.Use(null, null, null); }
            Directory.CreateDirectory(ReportDir);
            File.WriteAllText(Path.Combine(ReportDir, "g3b-report.json"), JsonUtility.ToJson(_rep, true));
            Debug.Log($"[WorldGenG3b] {_rep.passed} passed, {_rep.failed} failed, {_rep.held} held (his decision), {_rep.pending} pending (graphics)");
            return _rep.failed == 0 ? 0 : 1;
        }

        static void Run()
        {
            Directory.CreateDirectory(ReportDir);
            var map = WorldGenMap.Load();
            var frozen = WorldGenMap.LoadFrozen();
            var src = WorldGenTerrain.Source.LoadDefault();
            var cells = WorldGen.NeighbourhoodArea(map, 0);
            double ox = map.neighbourhood.x, oz = map.neighbourhood.z;
            _rep.baseline = $"{src.D.tag} {src.D.commit}";
            if (!File.Exists(Path.Combine(ProjectRoot, FPSKitWorldGenG3a.SceneB)))
            { Check("G3B-PRE", "G3a scene B present (run VerifyWorldGenG2 and VerifyWorldGenG3a first in the same job)", false, FPSKitWorldGenG3a.SceneB); return; }

            var cs = P.LoadContracts();
            _rep.contractsHash = cs.Hash;
            Check("G3B-CON", "Design contracts (WORLD-005) load from designs.json, the approved layouts and the inspection manifest, every variant with its model",
                  cs.Problems.Count == 0 && cs.ByDesign.Count > 0, $"{cs.ByDesign.Count} variants of {cs.ByDesign.Values.Select(c => c.type).Distinct().Count()} types, {cs.PlaceholderName.Count} placeholder kinds; " +
                  (cs.Problems.Count > 0 ? "problems: " + string.Join("; ", cs.Problems) : "no problems") +
                  $"; approved designs without an exported model (shown as WORLD-004 placeholders, contract and state kept): {(cs.ModelPending.Count == 0 ? "none" : string.Join(", ", cs.ModelPending))}; contracts {cs.Hash}");

            // ---- generation (every stage) into the G3b store
            var n = WorldGenStreets.For(new WorldGen.Context(map, cells, src));
            if (Directory.Exists(StoreRoot)) Directory.Delete(StoreRoot, true);
            var opt = new WorldGen.Options { Store = new WorldGen.Store(StoreRoot), Map = map, Frozen = frozen, Cells = cells, Terrain = src, Workers = Math.Min(4, Environment.ProcessorCount), Log = s => Debug.Log("[WorldGen] " + s) };
            var g = WorldGen.Run(opt);
            _rep.outputHash = g.outputHash;
            Check("G3B-GEN", "Generation of the 3 x 3 tiles with the placement stages completes and publishes", g.ok, $"{g.generated} cell stages, {g.wallMs:F0} ms with {opt.Workers} workers");
            if (!g.ok) return;

            var all = cells.SelectMany(c => P.Read(File.ReadAllBytes(opt.Store.OutPath("placements", c))).placements).ToList();
            var slots = map.slots.Where(s => s.poly != null && s.poly.Length >= 6 && cells.Any(c => c.Name == WorldGrid.CellName(WorldGrid.Index(s.cx, WorldGrid.CellM), WorldGrid.Index(s.cz, WorldGrid.CellM)))).ToList();
            var designed = all.Where(p => !p.placeholder).ToList(); var holders = all.Where(p => p.placeholder || p.modelPending).ToList();
            File.WriteAllText(Path.Combine(ReportDir, "g3b-placements.json"), JsonUtility.ToJson(new Dump { placements = all }));

            Coverage(map, frozen, slots, all, cs);
            Fit(designed, cs);
            Entrances(n, all);
            Plinths(src, designed, all);
            Placeholders(n, map, holders, all, opt, cells, cs);
            Edits(map, frozen, src, cells, opt, all, cs);
            SaveState(designed, cs);
            Regression(opt, cells);
            Visibility(map, src, ox, oz, designed, cs);
            BuildScene(map, opt, cells, all, cs);

            Pending("draw calls, batches and SetPass with buildings (recorded in the first development build made for another reason, e.g. the D pilot: his rule 2026-12-14)");
            Pending("the rendered look of the placed designs, plinths, steps and placeholders; LOD popping (no LOD yet: the D pilot comes first)");
            Pending("frame time and memory with buildings on the laptop and on a 4 GB Android phone (no laptop run without his approval)");
        }

        // ================================================================== checks

        static void Coverage(WorldGenMap.Map map, WorldGenMap.Frozen frozen, List<WorldGenMap.Slot> slots, List<P.Placement> all, P.Contracts cs)
        {
            var ids = all.Select(p => p.id).ToList();
            var dup = ids.GroupBy(x => x).Where(x => x.Count() > 1).Select(x => x.Key).ToList();
            var slotIds = slots.Select(s => s.id).ToHashSet();
            var missing = slotIds.Except(ids).ToList(); var extra = ids.Except(slotIds).ToList();
            var frozenIds = new HashSet<string>(frozen?.generationIds ?? new List<string>());
            var notFrozen = ids.Where(i => frozenIds.Count > 0 && !frozenIds.Contains(i)).ToList();
            var problems = WorldGenMap.Validate(map, frozen);
            var noDesign = all.Where(p => !p.placeholder && !cs.ByDesign.ContainsKey(p.design)).Select(p => p.id + " " + p.design).ToList();
            var badHolder = all.Where(p => p.placeholder && !string.IsNullOrEmpty(p.design)).Select(p => p.id + " " + p.design).ToList();
            Check("G3B-01", "Every slot in the area has exactly one placement, keyed by its frozen stable id (WORLD-006); each names an approved design's contract or is a placeholder",
                  dup.Count == 0 && missing.Count == 0 && extra.Count == 0 && notFrozen.Count == 0 && problems.Count == 0 && noDesign.Count == 0 && badHolder.Count == 0,
                  $"{all.Count} placements for {slotIds.Count} slots: {all.Count(p => !p.placeholder)} designed, {all.Count(p => p.placeholder)} placeholders; duplicates {dup.Count}, missing {missing.Count}, extra {extra.Count}, " +
                  $"not in the frozen ids {notFrozen.Count}, map validation problems {problems.Count}, unknown designs {noDesign.Count} {string.Join(" ", noDesign.Take(5))}, slots with a design but no contract {badHolder.Count} {string.Join(" ", badHolder.Take(5))}");
            Measure("placements by design: " + string.Join(", ", all.Where(p => !p.placeholder).GroupBy(p => p.design).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {x.Count()}")));
            Measure("placeholders by kind: " + string.Join(", ", all.Where(p => p.placeholder).GroupBy(p => p.kind).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {x.Count()}")));
        }

        static void Fit(List<P.Placement> designed, P.Contracts cs)
        {
            var bad = designed.Where(p => p.fitWidthErr > 0.01 || p.fitDepthErr > 0.01 || p.fitEntranceErr > 0.1).ToList();
            Check("G3B-02", "Contract fit (WORLD-005/002): every placed design's footprint equals its slot (<= 1 cm) and its entrances land on the slot's entrances (<= 10 cm)",
                  bad.Count == 0, $"{designed.Count} placements; worst width {designed.Max(p => p.fitWidthErr) * 1000:F1} mm, depth {designed.Max(p => p.fitDepthErr) * 1000:F1} mm, entrance {designed.Max(p => p.fitEntranceErr) * 100:F1} cm; " +
                  $"misfits {bad.Count}: {string.Join("; ", bad.Take(6).Select(p => $"{p.id} {p.design} w {p.fitWidthErr:F2} d {p.fitDepthErr:F2} e {p.fitEntranceErr:F2}"))}");
        }

        static void Entrances(WorldGenStreets.Network n, List<P.Placement> all)
        {
            var nodes = n.Graph.pedNodes.Where(x => x.kind == "entrance").Select(x => x.refId).ToHashSet();
            // a door node is joined by its own entrance link, or (when the door sits on a walk) cut into that walk's links
            var nodeOf = n.Graph.pedNodes.Where(x => x.kind == "entrance" && x.refId != null).GroupBy(x => x.refId).ToDictionary(g => g.Key, g => g.First().id);
            var degree = new Dictionary<string, int>();
            foreach (var l in n.Graph.pedLinks) { degree[l.a] = degree.TryGetValue(l.a, out var da) ? da + 1 : 1; degree[l.b] = degree.TryGetValue(l.b, out var db) ? db + 1 : 1; }
            var ownLink = n.Graph.pedLinks.Where(x => x.kind == "entrance").Select(x => x.refId).ToHashSet();
            var ents = all.SelectMany(p => p.entrances).ToList();
            var noNode = ents.Where(e => !nodes.Contains(e.id)).Select(e => e.id).ToList();
            var unjoined = ents.Where(e => nodeOf.TryGetValue(e.id, out var nid) && (!degree.TryGetValue(nid, out var dg) || dg == 0)).Select(e => e.id).ToList();
            var onWalk = ents.Count(e => nodes.Contains(e.id) && !ownLink.Contains(e.id));
            Check("G3B-03", "Every entrance of every placement (designs and placeholders) is a node of the walking graph, joined to it by at least one walking link",
                  noNode.Count == 0 && unjoined.Count == 0 && ents.Count > 0,
                  $"{ents.Count} entrances; without a node {noNode.Count} {string.Join(" ", noNode.Take(6))}; not joined {unjoined.Count} {string.Join(" ", unjoined.Take(6))}; " +
                  $"{ents.Count - onWalk} by their own entrance link, {onWalk} standing on a walk (cut into its links)");
        }

        static void Plinths(WorldGenTerrain.Source src, List<P.Placement> designed, List<P.Placement> all)
        {
            // G2 measured the slots on M4's continuous ground (HeightAt); recheck on the B surface the buildings stand on
            var g2 = new List<(string id, double range)>();
            foreach (var p in all.Where(p => p.kind != "ghat"))
            {
                var hs = new List<double>(); int nv = p.poly.Length / 2;
                for (int k = 0; k < nv; k++)
                {
                    double ax = p.poly[2 * k], az = p.poly[2 * k + 1], bx = p.poly[(2 * k + 2) % p.poly.Length], bz = p.poly[(2 * k + 3) % p.poly.Length];
                    hs.Add(src.HeightAt(ax, az)); hs.Add(src.HeightAt((ax + bx) / 2, (az + bz) / 2));
                }
                double cx = 0, cz = 0; for (int k = 0; k < nv; k++) { cx += p.poly[2 * k] / nv; cz += p.poly[2 * k + 1] / nv; }
                hs.Add(src.HeightAt(cx, cz));
                if (hs.Max() - hs.Min() > P.LevelRangeM) g2.Add((p.id, hs.Max() - hs.Min()));
            }
            var byId = all.ToDictionary(p => p.id);
            var onB = all.Where(p => p.kind != "ghat" && p.groundRange > P.LevelRangeM).OrderByDescending(p => p.groundRange).ToList();
            Measure("plinth recheck: G2's sites (M4 ground, range > 0.3 m): " + string.Join("; ", g2.OrderByDescending(x => x.range).Select(x =>
                    $"{x.id} {byId[x.id].kind} {(byId[x.id].placeholder ? "placeholder" : byId[x.id].design)}: G2 {x.range:F2} m, B surface {byId[x.id].groundRange:F2} m ({byId[x.id].cls}), skirt {byId[x.id].skirtM:F2} m")) +
                    $"; on the B surface {onB.Count} slots exceed 0.3 m: " + string.Join(", ", onB.Take(12).Select(p => $"{p.id} {p.groundRange:F2} m {(p.placeholder ? "placeholder" : "skirt " + p.skirtM.ToString("F2") + " m")}")));
            var cls = designed.GroupBy(p => p.cls).ToDictionary(x => x.Key, x => x.Count());
            var drops = designed.SelectMany(p => p.entrances.Select(e => (p, e))).ToList();
            var below = drops.Where(x => x.e.drop < -0.02).ToList();
            var stepped = drops.Where(x => x.e.risers > 1).ToList();
            Measure($"designed placements on the B surface: {string.Join(", ", cls.OrderBy(x => x.Key).Select(x => $"{x.Key} {x.Value}"))}; skirt max {designed.Max(p => p.skirtM):F2} m, " +
                    $"over 0.3 m {designed.Count(p => p.skirtM > 0.3)}; entrance steps: {drops.Count(x => x.e.risers == 1)} doors with one riser (<= 18 cm, at the plot edge), {stepped.Count} with steps toward the street " +
                    $"(most {(stepped.Count > 0 ? stepped.Max(x => x.e.risers) : 0)} risers, reaching {(stepped.Count > 0 ? (stepped.Max(x => x.e.risers) - 1) * P.TreadM : 0):F1} m out): " +
                    string.Join(", ", stepped.OrderByDescending(x => x.e.drop).Take(8).Select(x => $"{x.e.id} {x.e.drop:F2} m")));
            Check("G3B-04", "Plinths on the B surface: no footprint needs a cut (ground range <= 1.5 m), each model's site level meets its highest ground and every door's walking surface (never below), risers <= 18 cm",
                  all.Where(p => p.kind != "ghat").All(p => p.groundRange <= 1.5) && below.Count == 0 && drops.All(x => x.e.risers == 0 || x.e.drop / x.e.risers <= P.MaxRiserM + 1e-9),
                  $"worst range {all.Where(p => p.kind != "ghat").Max(p => p.groundRange):F2} m; doors below their walking surface {below.Count}; G2's {g2.Count} sites rechecked (listed in the measurements)");
        }

        static void Placeholders(WorldGenStreets.Network n, WorldGenMap.Map map, List<P.Placement> holders, List<P.Placement> all, WorldGen.Options opt, List<WorldGen.Cell> cells, P.Contracts cs)
        {
            string fmt = RuleParams.Text("WORLD-004", "placeholder_text");
            string Expected(P.Placement p)
            {
                if (p.modelPending) { var nm0 = cs.ByDesign[p.design].name; int par = nm0.IndexOf(" ("); return fmt.Replace("{name}", par > 0 ? nm0.Substring(0, par) : nm0); }
                return fmt.Replace("{name}", cs.PlaceholderName.TryGetValue(p.kind, out var nm) ? nm : "?");
            }
            var wrongSign = holders.Where(p => p.sign != Expected(p)).Select(p => p.id + " '" + p.sign + "'").ToList();
            var unsecured = holders.Where(p => p.placeholder && !p.secured).Select(p => p.id + " " + p.kind).ToList();
            // the fence: no post or rail within 0.9 m of an entrance (2 m door gap), and every placeholder has fence and sign
            var mesh = cells.Select(c => WorldGen.MeshBytes.Read(File.ReadAllBytes(opt.Store.OutPath("plinths", c)))).ToList();
            var blocked = new List<string>(); var noMesh = new List<string>();
            var byId = holders.ToDictionary(p => p.id);
            var seen = new HashSet<string>();
            foreach (var d in mesh)
                foreach (var e in d.elements.Where(e => e.kind == "placeholder"))
                {
                    seen.Add(e.id);
                    var p = byId[e.id];
                    for (int k = e.firstIndex; k < e.firstIndex + e.indexCount; k++)
                    {
                        var v = d.verts[d.tris[k]];
                        foreach (var en in p.entrances)
                        {
                            double dx = v.x - en.x, dz = v.z - en.z;
                            if (dx * dx + dz * dz < 0.9 * 0.9 && v.y > n.TerrainTri(v.x, v.z) + 0.2) { blocked.Add(en.id); goto next; }
                        }
                    }
                    next:;
                }
            noMesh = holders.Where(p => !seen.Contains(p.id)).Select(p => p.id).ToList();
            // reserved land: no other slot and no street surface inside a placeholder (WORLD-004)
            var overlaps = new List<string>();
            foreach (var p in holders)
            {
                var poly = Poly(p.poly);
                foreach (var q in all.Where(q => q.id != p.id))
                    if (OverlapArea(poly, Poly(q.poly)) > 0.05) overlaps.Add($"{p.id}/{q.id}");
                foreach (var pc in n.Pieces.Where(pc => pc.x1 > poly.Min(v => v.x) && pc.x0 < poly.Max(v => v.x) && pc.z1 > poly.Min(v => v.z) && pc.z0 < poly.Max(v => v.z)))
                    if (OverlapArea(poly, pc.poly) > 0.05) overlaps.Add($"{p.id}/{pc.id}");
            }
            Check("G3B-05", "WORLD-004 placeholders: every slot without a design shows a fenced, walkable plot with a sign (text from the rule's placeholder_text), a 2 m gap at every entrance, secured, and nothing else on its land",
                  wrongSign.Count == 0 && noMesh.Count == 0 && blocked.Count == 0 && overlaps.Count == 0 && unsecured.Count == 0,
                  $"{holders.Count(p => p.placeholder)} placeholders and {holders.Count(p => p.modelPending)} designs awaiting their model ({string.Join(", ", holders.Where(p => p.modelPending).GroupBy(p => p.design).Select(x => x.Key + " x" + x.Count()))}, e.g. '{holders.FirstOrDefault(p => p.modelPending)?.sign}'); sign '{fmt}' (e.g. '{holders.FirstOrDefault()?.sign}'); wrong sign {wrongSign.Count}; without fence and sign {noMesh.Count}; entrances blocked by the fence {blocked.Count} {string.Join(" ", blocked.Take(5))}; " +
                  $"not secured {unsecured.Count} {string.Join(", ", unsecured.Take(6))}; other slots or street surface on reserved land {overlaps.Count} {string.Join(" ", overlaps.Take(5))}");
        }

        static List<V2> Poly(double[] a) { var l = new List<V2>(); for (int k = 0; k + 1 < a.Length; k += 2) l.Add(new V2(a[k], a[k + 1])); return l; }
        static double OverlapArea(List<V2> a, List<V2> b)
        {
            if (a.Max(v => v.x) < b.Min(v => v.x) || b.Max(v => v.x) < a.Min(v => v.x) || a.Max(v => v.z) < b.Min(v => v.z) || b.Max(v => v.z) < a.Min(v => v.z)) return 0;
            var c = WorldGenStreets.ClipConvex(a.ToList(), b);
            return c.Count >= 3 ? Math.Abs(WorldGenStreets.Area(c)) : 0;
        }

        /// <summary>WORLD-001 (edit one design), WORLD-003 (the edit reaches every copy of that type and no other), WORLD-002 (swap
        /// one slot's design, then point it back): each is an incremental rebuild of exactly the expected cells.</summary>
        static void Edits(WorldGenMap.Map map, WorldGenMap.Frozen frozen, WorldGenTerrain.Source src, List<WorldGen.Cell> cells, WorldGen.Options opt, List<P.Placement> all, P.Contracts cs)
        {
            string CellOf(P.Placement p) => WorldGrid.CellName(SlotCx(map, p.id), SlotCz(map, p.id));
            var copies = all.Where(p => !p.placeholder).GroupBy(p => p.design).OrderBy(x => x.Count()).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
            var target = copies.First(x => x.Count() >= 3 && x.Count() <= 25);
            var expect = target.Select(CellOf).ToHashSet();
            string root = Path.Combine(ProjectRoot, "Temp", "WorldGenG3b", "edit-design");
            if (Directory.Exists(root)) Directory.Delete(root, true);
            FPSKitWorldGen2Copy(opt.Store.Root, root);
            var o2 = new WorldGen.Options { Store = new WorldGen.Store(root), Map = map, Frozen = frozen, Cells = cells, Workers = 2, Terrain = src, Log = s => { } };
            WorldGen.Report r;
            try { P.EditStamp[target.Key] = "G3B-06 edit"; r = WorldGen.Run(o2); }
            finally { P.EditStamp.Remove(target.Key); }
            var regen = r.regenerated.Select(s => (stage: s.Split('/')[0], cell: s.Split('/')[1])).ToList();
            var after = cells.SelectMany(c => P.Read(File.ReadAllBytes(o2.Store.OutPath("placements", c))).placements).ToDictionary(p => p.id);
            var before = all.ToDictionary(p => p.id);
            var changedHash = after.Values.Where(p => p.contractHash != before[p.id].contractHash).ToList();
            bool onlyType = changedHash.All(p => p.design == target.Key) && changedHash.Count == target.Count();
            Check("G3B-06", "WORLD-001 / WORLD-003: editing one design regenerates only the placement stages of the cells holding its copies, reaches every copy and no other design",
                  r.ok && regen.All(x => G3bStages.Contains(x.stage)) && regen.Select(x => x.cell).ToHashSet().SetEquals(expect) && onlyType,
                  $"{target.Key} ({target.Count()} copies in {expect.Count} cells): regenerated {regen.Count} cell stages ({string.Join(" ", regen.Select(x => x.stage + "/" + x.cell).Take(12))}); " +
                  $"copies with the new contract {changedHash.Count(p => p.design == target.Key)} of {target.Count()}, other designs changed {changedHash.Count(p => p.design != target.Key)}");
            var back = WorldGen.Run(o2);
            Check("G3B-06b", "Undoing the design edit regenerates the original output exactly", back.ok && back.outputHash == _rep.outputHash, $"{back.generated} regenerated");

            // WORLD-002: one D Shop-House slot swapped to another D variant (same contract footprint), then pointed back
            var slot = map.slots.Where(s => s.design == "design.D.chai-a").OrderBy(s => s.id, StringComparer.Ordinal).First();
            string other = "design.D.tailor-a", old = slot.design;
            var victim = all.First(p => p.id == slot.id);
            WorldGen.Report rs, rb;
            try
            {
                slot.design = other;
                rs = WorldGen.Run(new WorldGen.Options { Store = new WorldGen.Store(root), Map = map, Frozen = frozen, Cells = cells, Workers = 2, Terrain = src, Log = s => { } });
            }
            finally { slot.design = old; }
            var swapped = P.Read(File.ReadAllBytes(o2.Store.OutPath("placements", cells.First(c => c.Name == CellOf(victim))))).placements.First(p => p.id == slot.id);
            rb = WorldGen.Run(new WorldGen.Options { Store = new WorldGen.Store(root), Map = map, Frozen = frozen, Cells = cells, Workers = 2, Terrain = src, Log = s => { } });
            var sregen = rs.regenerated.Select(s => (stage: s.Split('/')[0], cell: s.Split('/')[1])).ToList();
            Check("G3B-07", "WORLD-002: swapping one slot's design rebuilds only that slot's cell (its placement stages and G1's blockout massing), keeps its id and frame, and pointing it back restores the original exactly",
                  rs.ok && sregen.All(x => G3bStages.Contains(x.stage) || x.stage == "massing") && sregen.Select(x => x.cell).Distinct().SequenceEqual(new[] { CellOf(victim) }) &&
                  swapped.design == other && swapped.id == victim.id && Math.Abs(swapped.yawDeg - victim.yawDeg) < 1e-9 && Math.Abs(swapped.baseY - victim.baseY) < 1e-9 && rb.ok && rb.outputHash == _rep.outputHash,
                  $"{slot.id}: {old} -> {other}; regenerated {string.Join(" ", sregen.Select(x => x.stage + "/" + x.cell))}; back: output {(rb.outputHash == _rep.outputHash ? "identical" : "DIFFERENT")}");
        }

        static void FPSKitWorldGen2Copy(string from, string to) => FPSKitWorldGenG2.CopyDir(from, to);
        static double SlotCx(WorldGenMap.Map m, string id) => m.slots.First(s => s.id == id).cx;
        static double SlotCz(WorldGenMap.Map m, string id) => m.slots.First(s => s.id == id).cz;

        /// <summary>WORLD-007 through Save v2: building state is keyed by placement id and part id, never inside a design; every
        /// saved part resolves in its placement's contract; a swap that drops a storage part is reported with the owner's spare
        /// storage as the destination (nothing deleted). The game still loads the v1 save (his rule 2026-12-14).</summary>
        static void SaveState(List<P.Placement> designed, P.Contracts cs)
        {
            var w = new SaveV2.World { worldId = "W-g3b-check" };
            foreach (var p in designed)
            {
                var c = cs.ByDesign[p.design];
                var r = w.RegionFor(WorldGrid.RegionName(Cx(p), Cz(p)));
                r.buildings.Add(new SaveV2.Building { slot = p.id, owner = "civic", designVersionSeen = p.contractHash });
                if (c.doors.Count > 0) r.doors.Add(new SaveV2.Door { slot = p.id, part = c.doors[0], locked = true });
                if (c.storage.Count > 0) r.containers.Add(new SaveV2.Container { slot = p.id, part = c.storage[0], items = { new SaveV2.Item { instanceId = "IT-" + p.id, itemId = "milk", food = true } } });
            }
            var byId = designed.ToDictionary(p => p.id);
            var unresolved = Unresolved(w, byId, cs);
            var occ = SaveV2.OccupiedSlots(w);
            int doors = w.regions.Values.Sum(r => r.doors.Count), boxes = w.regions.Values.Sum(r => r.containers.Count);
            // a swap to a design without that storage part: the items are listed for the owner's spare storage
            var withStore = designed.FirstOrDefault(p => cs.ByDesign[p.design].storage.Count > 0);
            string swapNote = "no design with storage parts";
            if (withStore != null)
            {
                var c0 = cs.ByDesign[withStore.design];
                var bare = cs.ByDesign.Values.FirstOrDefault(c => c.type == c0.type && c.design != c0.design && !c.storage.Contains(c0.storage[0]));
                if (bare != null)
                {
                    var moved = new Dictionary<string, P.Placement>(byId) { [withStore.id] = new P.Placement { id = withStore.id, design = bare.design } };
                    var lost = Unresolved(w, moved, cs);
                    swapNote = $"swap {withStore.id} {withStore.design} -> {bare.design}: {lost.Count} saved parts no longer exist ({string.Join(", ", lost.Take(3))}): their items go to the owner's spare storage (WORLD-007), nothing deleted";
                }
                else swapNote = $"every {c0.type} variant keeps {c0.storage[0]}";
            }
            Check("G3B-08", "WORLD-007 / Save v2: building state saved by placement id and part id resolves for every placement; occupied slots are placements; a swap that drops a storage part is reported, never silent",
                  unresolved.Count == 0 && occ.IsSubsetOf(byId.Keys) && occ.Count == designed.Count,
                  $"{designed.Count} buildings, {doors} doors, {boxes} storage parts saved; unresolved {unresolved.Count} {string.Join(" ", unresolved.Take(5))}; occupied {occ.Count}; {swapNote}");
        }

        public static List<string> Unresolved(SaveV2.World w, Dictionary<string, P.Placement> placements, P.Contracts cs)
        {
            var l = new List<string>();
            foreach (var r in w.regions.Values)
            {
                foreach (var d in r.doors) if (!placements.TryGetValue(d.slot, out var p) || !cs.ByDesign.TryGetValue(p.design, out var c) || !c.doors.Contains(d.part)) l.Add($"{d.slot}/{d.part}");
                foreach (var b in r.containers) if (!placements.TryGetValue(b.slot, out var p) || !cs.ByDesign.TryGetValue(p.design, out var c) || !c.storage.Contains(b.part) && !c.shelves.Contains(b.part)) l.Add($"{b.slot}/{b.part}");
            }
            return l;
        }

        static void Regression(WorldGen.Options opt, List<WorldGen.Cell> cells)
        {
            var g3a = new WorldGen.Store(G3aStoreRoot);
            int same = 0, diff = 0; var diffs = new List<string>();
            foreach (var c in cells)
                foreach (var st in Earlier)
                {
                    string a = opt.Store.OutPath(st, c), b = g3a.OutPath(st, c);
                    if (File.Exists(b) && File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b))) same++; else { diff++; diffs.Add(st + "/" + c.Name); }
                }
            Check("G3B-09", "G2 and G3a regression: terrain, water, massing and street outputs are byte-identical to this job's G3a run", diff == 0 && same > 0,
                  $"{same} identical, {diff} different" + (diff > 0 ? ": " + string.Join(" ", diffs.Take(8)) : ""));
        }

        /// <summary>Qila and Spire from G2's observers, now with every designed placement as a block (its footprint, from its
        /// site level to its measured model top, or the contract's height limit before the models are measured).</summary>
        static void Visibility(WorldGenMap.Map map, WorldGenTerrain.Source src, double ox, double oz, List<P.Placement> designed, P.Contracts cs)
        {
            var obs = new List<(double x, double z, string kind)>();
            foreach (var r in map.roads.Where(r => r.poly != null && r.poly.Length >= 6))
                foreach (var (x, z, _, _) in FPSKitWorldGenG2.Along(r.pts, 16))
                    if (x >= ox && x <= ox + 768 && z >= oz && z <= oz + 768 && double.IsNaN(src.WaterLevelAt(x, z, 0))) obs.Add((x, z, "street"));
            foreach (var p in map.points.Where(p => p.kind == "chowk" && p.x >= ox && p.x <= ox + 768 && p.z >= oz && p.z <= oz + 768)) obs.Add((p.x, p.z, "chowk"));
            foreach (var gh in src.D.ghats) { var b = src.GhatBounds(gh); obs.Add((b.x0 + 1, (b.z0 + b.z1) / 2, "ghat top")); }
            var blocks = designed.Select(p => (poly: Poly(p.poly), y0: p.baseY, y1: p.baseY + cs.ByDesign[p.design].heightLimit)).ToList();
            double eye = src.D.@params.eyeM;
            var lines = new List<string>();
            foreach (var L in src.D.landmarks)
            {
                double top = Math.Max(L.ground, src.Base(L.x, L.z)) + L.height;
                int terrainSeen = 0, seen = 0; var kinds = new Dictionary<string, (int s, int n)>();
                foreach (var o in obs)
                {
                    double y0 = src.HeightAt(o.x, o.z) + eye;
                    bool t = FPSKitWorldGenG2.Sight(src, ox, oz, o.x, o.z, y0, L.x, L.z, top);
                    bool b = t && !blocks.Any(bk => Blocks(bk.poly, bk.y0, bk.y1, o.x, o.z, y0, L.x, L.z, top));
                    if (t) terrainSeen++; if (b) seen++;
                    var k = kinds.TryGetValue(o.kind, out var kv) ? kv : (s: 0, n: 0); kinds[o.kind] = (k.s + (b ? 1 : 0), k.n + 1);
                }
                lines.Add($"{L.name}: seen from {seen} of {obs.Count} observers with buildings ({(double)seen / Math.Max(1, obs.Count):P0}; terrain only {terrainSeen}): " +
                          string.Join(", ", kinds.Select(kv => $"{kv.Key} {kv.Value.s}/{kv.Value.n}")));
            }
            Measure("landmark visibility with buildings (blocks at each design's height limit, an upper bound): " + string.Join("; ", lines));
            Check("G3B-10", "Landmark visibility re-checked with buildings from G2's observers (measured; M4's 100 % was terrain only)", obs.Count > 50 && lines.Count >= 2, string.Join("; ", lines));
        }

        /// <summary>Does the sight line cross the block? Sampled every 1 m inside the block's bounding box.</summary>
        static bool Blocks(List<V2> poly, double y0, double y1, double ax, double az, double ay, double bx, double bz, double by)
        {
            double minX = poly.Min(v => v.x), maxX = poly.Max(v => v.x), minZ = poly.Min(v => v.z), maxZ = poly.Max(v => v.z);
            double dx = bx - ax, dz = bz - az, len = Math.Sqrt(dx * dx + dz * dz);
            // the segment's parameter range inside the bounding box (slab test)
            double t0 = 0, t1 = 1;
            foreach (var (o, d, lo, hi) in new[] { (ax, dx, minX, maxX), (az, dz, minZ, maxZ) })
            {
                if (Math.Abs(d) < 1e-12) { if (o < lo || o > hi) return false; continue; }
                double u0 = (lo - o) / d, u1 = (hi - o) / d; if (u0 > u1) (u0, u1) = (u1, u0);
                t0 = Math.Max(t0, u0); t1 = Math.Min(t1, u1); if (t0 > t1) return false;
            }
            for (double t = t0; t <= t1; t += 1.0 / Math.Max(1, len))
            {
                double x = ax + dx * t, z = az + dz * t, y = ay + (by - ay) * t;
                if (y >= y0 && y <= y1 && WorldGenStreets.Inside(poly, new V2(x, z))) return true;
            }
            return false;
        }

        // ================================================================== the scene

        static readonly Dictionary<string, string[]> OverrideWords = new Dictionary<string, string[]>
        {
            ["water tank"] = new[] { "water_tank", "watertank", "tank" },
            ["stair head room"] = new[] { "mumty", "stair_head", "stairhead", "headroom", "head_room" },
        };

        static void BuildScene(WorldGenMap.Map map, WorldGen.Options opt, List<WorldGen.Cell> cells, List<P.Placement> all, P.Contracts cs)
        {
            AssetDatabase.DeleteAsset(OutRoot);
            Directory.CreateDirectory(Path.Combine(ProjectRoot, TileDir));
            var scene = EditorSceneManager.OpenScene(FPSKitWorldGenG3a.SceneB, OpenSceneMode.Single);
            var root = scene.GetRootGameObjects().FirstOrDefault(r => r.name.StartsWith("WorldG3a") || r.name.StartsWith("WorldG2"));
            if (root == null) { Check("G3B-SCENE", "The G3a scene B has its tile root", false); return; }
            root.name = "WorldG3b B";
            var mat = FPSKitWorldGenG2.VertexColourMaterial("WorldG2VertexColour");
            var models = new Dictionary<string, GameObject>(); var missingModels = new HashSet<string>();
            var fits = new Dictionary<string, DesignFit>();
            var overrideMiss = new List<string>(); int overrideHit = 0, pendingShown = 0;
            var stats = new List<TileStats>();
            var sw = Stopwatch.StartNew();
            foreach (var grp in cells.GroupBy(c => c.Tile).OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                var tile = root.transform.Find(grp.Key);
                if (tile == null) { Check("G3B-SCENE", $"tile {grp.Key} present in the G3a scene", false); return; }
                var (ti, tj) = WorldGrid.TileOfCell(grp.First().I, grp.First().J);
                var torg = new Vector3((float)(WorldGrid.OriginM + ti * (double)WorldGrid.TileM), 0, (float)(WorldGrid.OriginM + tj * (double)WorldGrid.TileM));
                var pm = FPSKitWorldGenG2.Merge(opt, grp, "plinths", torg, null, 0); pm.name = grp.Key + "_plinths";
                FPSKitWorldGenG2.SaveMesh(pm, $"{TileDir}/{grp.Key}_plinths.asset");
                var po = FPSKitWorldGenG2.AddMesh(tile.gameObject, "plinths", pm, mat, true);
                po.AddComponent<MeshCollider>().sharedMesh = pm;   // CPU copy kept: collision is not prepared at build time (G3B-11)
                var ts = new TileStats { tile = grp.Key, plinthTris = pm.triangles.Length / 3 };
                var bRoot = new GameObject("buildings"); bRoot.transform.SetParent(tile, false); bRoot.isStatic = true;
                var meshes = new HashSet<Mesh>();
                var tileIds = grp.Select(c => c.Name).ToHashSet();
                foreach (var p in all.Where(p => tileIds.Contains(WorldGrid.CellName(SlotCx(map, p.id), SlotCz(map, p.id)))).OrderBy(p => p.id, StringComparer.Ordinal))
                {
                    if (p.placeholder || p.modelPending) { Sign(bRoot.transform, p); ts.placeholders++; if (p.modelPending) pendingShown++; continue; }
                    if (!models.TryGetValue(p.fbx, out var asset))
                    {
                        asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelRoot}/{p.fbx}");
                        models[p.fbx] = asset;
                        if (asset == null) missingModels.Add(p.fbx);
                    }
                    if (asset == null) continue;
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
                    go.name = $"{p.id} {p.design}";
                    go.transform.SetParent(bRoot.transform, true);
                    go.transform.SetPositionAndRotation(new Vector3((float)p.x, (float)p.baseY, (float)p.z), Quaternion.Euler(0, (float)p.yawDeg, 0));
                    go.isStatic = true;
                    // WORLD-003 overrides: roof parts removed on this copy; one that matches nothing is reported, never dropped silently
                    foreach (var o in p.roofRemoved)
                    {
                        var words = OverrideWords.TryGetValue(o, out var ws) ? ws : new[] { o.Replace(' ', '_') };
                        var hit = go.GetComponentsInChildren<Transform>(true).Where(t => t != go.transform && words.Any(wd => t.name.ToLowerInvariant().Contains(wd))).ToList();
                        if (hit.Count == 0) overrideMiss.Add($"{p.id} '{o}'"); else { overrideHit++; foreach (var t in hit) t.gameObject.SetActive(false); }
                    }
                    // the kirana prototype's export carries its test scene's neighbour buildings (NB_*): scene context, not the design
                    int nb = 0;
                    foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t != go.transform && t.name.StartsWith("NB_")).ToList()) { t.gameObject.SetActive(false); nb++; }
                    var fit = fits.TryGetValue(p.design, out var f) ? f : fits[p.design] = new DesignFit { design = p.design, heightLimit = cs.ByDesign[p.design].heightLimit, frame = "" };
                    fit.copies++;
                    if (fit.copies == 1) fit.neighboursHidden = nb;
                    Fit(go, p, fit);
                    foreach (var mf in go.GetComponentsInChildren<MeshFilter>(false))
                    {
                        var r = mf.GetComponent<MeshRenderer>(); if (r == null || !r.enabled || mf.sharedMesh == null) continue;
                        ts.renderers++; ts.drawsEstimate += mf.sharedMesh.subMeshCount; meshes.Add(mf.sharedMesh);
                        for (int s = 0; s < mf.sharedMesh.subMeshCount; s++) ts.buildingTris += (long)mf.sharedMesh.GetIndexCount(s) / 3;
                    }
                    ts.buildings++;
                }
                ts.uniqueMeshes = meshes.Count;
                stats.Add(ts);
            }
            Measure($"scene built in {sw.Elapsed.TotalSeconds:F0} s: {stats.Sum(t => t.buildings)} buildings, {stats.Sum(t => t.placeholders)} placeholders; per tile: " +
                    string.Join("; ", stats.Select(t => $"{t.tile} {t.buildings} buildings / {t.placeholders} placeholders, {t.buildingTris / 1000}k building tris (full models, interiors included, no LOD), " +
                                                        $"{t.renderers} renderers, ~{t.drawsEstimate} draws before batching, {t.uniqueMeshes} unique meshes, plinths {t.plinthTris} tris")));
            _rep.tiles = stats; _rep.designs = fits.Values.OrderBy(f => f.design, StringComparer.Ordinal).ToList();
            Check("G3B-11a", "Every placed design's model exists (the inspection export) and was instanced from one shared asset per design (WORLD-003)",
                  missingModels.Count == 0 && stats.Sum(t => t.buildings) == all.Count(p => !p.placeholder && !p.modelPending),
                  $"{models.Count} model assets, {stats.Sum(t => t.buildings)} copies; missing {string.Join(", ", missingModels)}; {pendingShown} slots of designs awaiting their model show the WORLD-004 sign");
            var worst = fits.Values.OrderByDescending(f => f.overhangM).FirstOrDefault();
            var tall = fits.Values.Where(f => f.topM > f.heightLimit + 0.05).ToList();
            Check("G3B-11b", "Model fit in Unity: each placed building's fabric (walls, floors, roofs; not the export's site ground) stays within 20 cm of its slot, and the export frame is as derived (model +z away from the street)",
                  fits.Values.All(f => f.fabricM <= 0.2 && f.frame == "as derived"),
                  string.Join("; ", fits.Values.Select(f => $"{f.design} x{f.copies}: fabric {f.fabricM:F2} m, site ground {f.siteM:F2} m, top {f.topM:F2} of {f.heightLimit} m, street context hidden {f.contextHidden}, neighbour context hidden {f.neighboursHidden}, frame {f.frame}")));
            var siteOut = fits.Values.Where(f => f.siteM > 0.15).ToList();
            if (siteOut.Count > 0)
                Held("G3B-H1", $"each design's export includes its own site ground (COL_site_floor / ST_Ground_Surfaces) reaching past the plot behind it, at the site level, over the neighbour's land: " +
                     string.Join(", ", siteOut.GroupBy(f => Math.Round(f.siteM, 2)).OrderBy(x => x.Key).Select(x => $"{x.Key:F2} m ({x.Count()} designs)")) +
                     ". Options: trim the site ground to the plot in each type's export (a per-type change, WORLD-003), or hide it and let the terrain and the plinth carry the yard. Left as exported.");
            if (tall.Count > 0)
                Held("G3B-H2", "roof parts above the contract height limit (measured from the site level): " + string.Join("; ", tall.Select(f => $"{f.design} {f.topM:F2} of {f.heightLimit} m ({f.above})")) +
                     ". Either the limit excludes roof tanks and the stair head room (as building codes usually do), or the contracts' limits rise; designs.json left unchanged.");
            foreach (var f in fits.Values.Where(f => !string.IsNullOrEmpty(f.besideNames)))
                Measure($"neighbour context hidden in {f.design} (wholly on the next plot, from its test scene): {f.besideNames}");
            foreach (var f in fits.Values.Where(f => f.overhangM > 0.15 || f.topM > f.heightLimit + 0.05).OrderBy(f => f.design, StringComparer.Ordinal))
                Measure($"model fit detail {f.design}: outside the slot: {f.outside}; above {f.heightLimit} m: {f.above}");
            Collision(root);
            Measure($"roof overrides (WORLD-003): {overrideHit} applied; {overrideMiss.Count} matched no part of the model (reported, not dropped): {string.Join(", ", overrideMiss.Take(10))}");
            EditorSceneManager.SaveScene(scene, SceneB, false);
            AssetDatabase.SaveAssets();
        }

        static double Cx(P.Placement p) { double s = 0; int n = p.poly.Length / 2; for (int k = 0; k < n; k++) s += p.poly[2 * k]; return s / n; }
        static double Cz(P.Placement p) { double s = 0; int n = p.poly.Length / 2; for (int k = 0; k < n; k++) s += p.poly[2 * k + 1]; return s / n; }

        /// <summary>Measures the copy against its slot in the slot's own frame (u across, v away from the street, from the front
        /// centre). Renderers lying wholly in front of the plot (the inspection scene's footway and carriageway) are hidden.</summary>
        /// <summary>The inspection export's site ground and footway pieces (not the building's fabric).</summary>
        static readonly string[] SiteGround = { "COL_site_floor", "ST_Ground_Surfaces", "ST_tactile_strip" };

        static void Fit(GameObject go, P.Placement p, DesignFit fit)
        {
            Physics.SyncTransforms();
            double ou = 0, top = 0; int hidden = 0;
            double hw = p.width / 2, dep = p.depth;
            (double u, double v, double y) Local(Vector3 w) { double dx = w.x - p.x, dz = w.z - p.z; return (dx * p.axX + dz * p.axZ, dx * p.ayX + dz * p.ayZ, w.y - p.baseY); }
            double inside = 0, total = 0; int beside = 0; var besideNames = new List<string>();
            var outs = new List<(string n, double d, string side)>(); var highs = new List<(string n, double y)>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(false))
            {
                var lb = r.localBounds; var corners = new List<(double u, double v, double y)>();
                for (int k = 0; k < 8; k++)
                {
                    var c = lb.center + Vector3.Scale(lb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    corners.Add(Local(r.transform.TransformPoint(c)));
                }
                double cu = corners.Average(c => c.u), cv = corners.Average(c => c.v);
                if (corners.All(c => c.v < 0.05)) { r.enabled = false; hidden++; continue; }   // wholly in front of the plot: street context
                // wholly on a neighbour's plot (the kirana prototype's closed shop next door): neighbour context
                if (corners.All(c => c.u > hw + 0.05) || corners.All(c => c.u < -hw - 0.05)) { r.enabled = false; beside++; besideNames.Add(r.name); continue; }
                total++; if (Math.Abs(cu) <= hw + 0.5 && cv >= -0.5 && cv <= dep + 0.5) inside++;
                double rs = 0, rt = 0, rl = 0, rr = 0, rf = 0, rb = 0;
                foreach (var c in corners)
                {
                    ou = Math.Max(ou, Math.Max(Math.Abs(c.u) - hw, Math.Max(-c.v, c.v - dep)));
                    top = Math.Max(top, c.y); rt = Math.Max(rt, c.y);
                    rl = Math.Max(rl, -c.u - hw); rr = Math.Max(rr, c.u - hw); rf = Math.Max(rf, -c.v); rb = Math.Max(rb, c.v - dep);
                }
                rs = Math.Max(Math.Max(rl, rr), Math.Max(rf, rb));
                bool site = SiteGround.Any(w => r.name.StartsWith(w));
                if (site) fit.siteM = Math.Max(fit.siteM, rs); else fit.fabricM = Math.Max(fit.fabricM, rs);
                if (rs > 0.15) outs.Add((PathOf(r.transform, go.transform), rs, rs == rl ? "left" : rs == rr ? "right" : rs == rf ? "front" : "back"));
                if (rt > fit.heightLimit + 0.05) highs.Add((PathOf(r.transform, go.transform), rt));
            }
            fit.overhangM = Math.Max(fit.overhangM, ou); fit.topM = Math.Max(fit.topM, top);
            if (fit.copies == 1)
            {
                fit.contextHidden = hidden; fit.neighboursHidden += beside;
                if (beside > 0) fit.besideNames = string.Join(", ", besideNames.Take(8));
                fit.outside = outs.Count == 0 ? "none" : $"{outs.Count} renderers: " + string.Join(", ", outs.OrderByDescending(o => o.d).Take(8).Select(o => $"{o.n} {o.side} {o.d:F2} m"));
                fit.above = highs.Count == 0 ? "none" : $"{highs.Count} renderers: " + string.Join(", ", highs.OrderByDescending(o => o.y).Take(6).Select(o => $"{o.n} {o.y:F2} m"));
            }
            string frame = total > 0 && inside / total >= 0.9 ? "as derived" : $"NOT as derived ({inside}/{total} renderers on the plot)";
            if (string.IsNullOrEmpty(fit.frame) || fit.frame == "as derived") fit.frame = frame;
        }

        static string PathOf(Transform t, Transform root) { var s = t.name; for (var q = t.parent; q != null && q != root; q = q.parent) s = q.name + "/" + s; return s; }

        static void Sign(Transform parent, P.Placement p)
        {
            var go = new GameObject($"{p.id} {p.kind} (placeholder)");
            go.transform.SetParent(parent, false);
            double sx = p.signX - p.ayX * 0.035, sz = p.signZ - p.ayZ * 0.035;   // just in front of the board (plinths stage)
            go.transform.position = new Vector3((float)sx, (float)(p.signY + 1.55), (float)sz);
            go.transform.rotation = Quaternion.LookRotation(new Vector3((float)p.ayX, 0, (float)p.ayZ), Vector3.up);
            var tm = go.AddComponent<TextMesh>();
            tm.text = p.sign; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center;
            tm.fontSize = 48; tm.characterSize = 0.03f; tm.color = new Color(0.12f, 0.1f, 0.08f);
        }

        /// <summary>His note 2026-12-14: before any mesh drops its CPU copy, confirm collision shapes are prepared ahead of time.</summary>
        static void Collision(GameObject root)
        {
            bool prebake = PlayerSettings.bakeCollisionMeshes;
            var cols = root.GetComponentsInChildren<MeshCollider>(true).Where(c => c.sharedMesh != null).ToList();
            var noCopy = cols.Where(c => !c.sharedMesh.isReadable).Select(c => c.transform.parent.name + "/" + c.name).ToList();
            Measure($"collision preparation: Player Settings 'Prebake Collision Meshes' = {prebake}. " + (prebake
                ? "Collider shapes are cooked at build time; meshes could drop their CPU copy (not done: his decision)."
                : "Collider shapes are cooked when a scene loads, so the street and plinth meshes keep their CPU copy (as now). Turning it on is a project-wide build setting: his decision."));
            Check("G3B-12", "Collision shapes: every MeshCollider mesh keeps its CPU copy unless collision is prepared at build time", prebake || noCopy.Count == 0,
                  $"prebake {prebake}; {cols.Count} mesh colliders, {cols.Count - noCopy.Count} with a CPU copy; without: {string.Join(" ", noCopy.Take(6))}");
        }
    }
}
#endif
