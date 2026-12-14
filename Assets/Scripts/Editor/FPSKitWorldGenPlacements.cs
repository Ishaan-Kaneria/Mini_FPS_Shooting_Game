#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using V2 = FPSKit.EditorTools.WorldGenStreets.V2;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// G3b placements (pure, thread-safe; approved 2026-12-14): every slot of the map becomes one placement record, keyed by
    /// the slot's stable id (WORLD-006/007). A slot with a design gets that design's contract (WORLD-005: footprint, height
    /// limit, entrances, stateful part ids, read from WorldPlan/layers/designs.json, each type's approved layout.json and the
    /// inspection manifest, never retyped here), its frame on the slot (origin = front boundary centre, local y away from
    /// the street), and a base height on the B surface (terrain option B, his decision 2026-12-14) that meets both the
    /// highest ground under it and the walking surface at its doors. A slot with no design gets the WORLD-004 placeholder:
    /// a fenced, walkable plot with a sign whose text is the rule's placeholder_text parameter. Two stages:
    /// <c>placements</c> (the records, JSON) and <c>plinths</c> (base skirts, entrance steps, placeholder fences and signs,
    /// vertex-coloured mesh). The models themselves are placed by the Unity side (FPSKitWorldGenG3b) from the records.
    /// Terrain A (Unity Terrain) is frozen at tag terrain-a-frozen and is not extended here.
    /// </summary>
    public static class WorldGenPlacements
    {
        public const double LevelRangeM = 0.3, PlinthRangeM = 1.0, MaxRiserM = 0.18, TreadM = 0.3, StepWidthM = 1.4, SkirtBelowM = 0.15, SlabBelowM = 0.03;

        // ================================================================== contracts (WORLD-005)

#pragma warning disable 0649
        [Serializable] class VariantDoc { public string key, manifest, parts_from, name; }
        [Serializable] class TypeDoc { public string key, name, kind, use, layout, roof; public int storeys; public float height_limit_m; public bool terraced; public List<VariantDoc> variants; }
        [Serializable] class KindDoc { public string key, kind, name; }
        [Serializable] class PlaceholderDoc { public List<KindDoc> kinds; }
        [Serializable] class DesignsDoc { public string manifest; public int version; public List<TypeDoc> types; public PlaceholderDoc placeholders; }
        [Serializable] class LayoutDoc { public float[] plot; }
        [Serializable] class RouteDoc { public float[] pts; }
        [Serializable] class HingeDoc { public string name; }
        [Serializable] class PickDoc { public string @object; }
        [Serializable] class BuildingDoc { public string key, fbx, title; public List<RouteDoc> routes; public List<HingeDoc> hinges; public List<PickDoc> picks; }
        [Serializable] class ManifestDoc { public List<BuildingDoc> buildings; }
        [Serializable] public class OverrideDoc { public string design, model, parts_from; }
        [Serializable] public class OverridesDoc { public List<OverrideDoc> list; }
        [Serializable] public class SourcesDoc { public List<string> files; }
        [Serializable] public class SiteGroundDoc { public List<string> objects; public string cut_at; }
        [Serializable] public class RoofDoc { public List<string> objects; public float allowance_m, max_coverage_pct; public string coverage_basis, status; }
        [Serializable] public class SupplementDoc { public SourcesDoc model_sources; public OverridesDoc model_overrides; public SiteGroundDoc site_ground; public RoofDoc roof_fixtures; }
#pragma warning restore 0649

        [Serializable]
        public class Contract
        {
            public string design, type, name, kind, use, model, fbx, hash;
            public double width, depth, plotX0, plotY0, plotX1, plotY1, heightLimit;
            public int storeys;
            public bool terraced, hasModel;
            /// <summary>Entrances in the design's frame (x across, y away from the street).</summary>
            public List<double> entrances = new List<double>();
            /// <summary>Per entrance: its route starts inside the plot (more than 0.5 m behind the front line), so the rule
            /// (each route's first point on or beyond the front line, the frozen M4 rule) puts a nominal entrance where there
            /// may be no doorway. Derived, not part of the contract hash.</summary>
            [NonSerialized] public List<bool> entranceFromInside = new List<bool>();
            public List<string> doors = new List<string>(), storage = new List<string>(), shelves = new List<string>();
            public IEnumerable<string> Parts => doors.Concat(storage).Concat(shelves);
        }

        public sealed class Contracts
        {
            public readonly Dictionary<string, Contract> ByDesign = new Dictionary<string, Contract>();
            public readonly Dictionary<string, string> PlaceholderName = new Dictionary<string, string>();
            public string ManifestPath, Hash;
            /// <summary>Designs approved in designs.json whose model is not in the inspection export (shown as WORLD-004 placeholders).</summary>
            public readonly List<string> ModelPending = new List<string>();
            public SupplementDoc Supplement;
            public readonly List<string> Problems = new List<string>();
        }

        static Contracts _contracts;
        static readonly object _lock = new object();
        /// <summary>Test hook (WORLD-001/002 checks): a design key whose contract hash gets this extra text, as an edit would.</summary>
        public static readonly Dictionary<string, string> EditStamp = new Dictionary<string, string>();

        [UnityEditor.InitializeOnLoadMethod] static void ClearCaches() { lock (_lock) { _contracts = null; EditStamp.Clear(); } }

        static string Root => WorldGenMap.ProjectRoot;
        public static string DesignsPath => Path.Combine(Root, "WorldPlan", "layers", "designs.json");
        /// <summary>Contract additions after the M4 freeze (his decisions 2026-12-14); designs.json itself stays frozen.</summary>
        public static string SupplementPath => Path.Combine(Root, "WorldPlan", "contracts", "g3b_contracts.json");

        public static Contracts LoadContracts()
        {
            lock (_lock)
            {
                if (_contracts != null) return _contracts;
                var cs = new Contracts();
                var doc = JsonUtility.FromJson<DesignsDoc>(File.ReadAllText(DesignsPath));
                cs.ManifestPath = Path.Combine(Root, doc.manifest);
                var man = File.Exists(cs.ManifestPath) ? JsonUtility.FromJson<ManifestDoc>(File.ReadAllText(cs.ManifestPath)) : null;
                if (man == null) cs.Problems.Add($"inspection manifest missing ({doc.manifest}): contracts have no entrances or parts from the models");
                var sup = File.Exists(SupplementPath) ? JsonUtility.FromJson<SupplementDoc>(File.ReadAllText(SupplementPath)) : null;
                if (sup == null) cs.Problems.Add($"contract supplement missing ({SupplementPath})");
                cs.Supplement = sup;
                var docs = new List<BuildingDoc>();
                if (man != null) docs.AddRange(man.buildings);
                foreach (var f in sup?.model_sources?.files ?? new List<string>())
                {
                    string fp = Path.Combine(Root, f);
                    if (Path.GetFullPath(fp) == Path.GetFullPath(cs.ManifestPath)) continue;
                    if (!File.Exists(fp)) { cs.Problems.Add($"model source missing: {f}"); continue; }
                    docs.AddRange(JsonUtility.FromJson<ManifestDoc>(File.ReadAllText(fp)).buildings);
                }
                var mb = docs.Where(b => b != null && !string.IsNullOrEmpty(b.key)).GroupBy(b => b.key).ToDictionary(g => g.Key, g => g.First());
                var ovr = (sup?.model_overrides?.list ?? new List<OverrideDoc>()).ToDictionary(o => o.design);
                var all = new WorldGen.Bytes().S(File.ReadAllText(DesignsPath)).S(sup != null ? File.ReadAllText(SupplementPath) : "");
                foreach (var t in doc.types)
                {
                    string lp = Path.Combine(Root, t.layout);
                    var plot = File.Exists(lp) ? JsonUtility.FromJson<LayoutDoc>(File.ReadAllText(lp)).plot : null;
                    if (plot == null || plot.Length != 4) { cs.Problems.Add($"{t.key}: layout {t.layout} has no plot"); continue; }
                    foreach (var v0 in t.variants)
                    {
                        var v = v0;
                        if (ovr.TryGetValue(v0.key, out var ov)) v = new VariantDoc { key = v0.key, name = v0.name, manifest = ov.model, parts_from = ov.parts_from };
                        mb.TryGetValue(v.manifest, out var b);
                        BuildingDoc parts = null;
                        if (!string.IsNullOrEmpty(v.parts_from)) mb.TryGetValue(v.parts_from, out parts);
                        parts = parts ?? b;
                        var c = new Contract
                        {
                            design = v.key, type = t.key, name = v.name, kind = t.kind, use = t.use, model = v.manifest, fbx = b?.fbx ?? "",
                            plotX0 = plot[0], plotY0 = plot[1], plotX1 = plot[2], plotY1 = plot[3], width = plot[2] - plot[0], depth = plot[3] - plot[1],
                            heightLimit = t.height_limit_m, storeys = t.storeys, terraced = t.terraced, hasModel = b != null && !string.IsNullOrEmpty(b.fbx),
                        };
                        // entrances: where each route crosses the front boundary (same rule as the M4 plan's wm_neighbourhood.load_contracts)
                        foreach (var r in (b?.routes != null && b.routes.Count > 0 ? b.routes : parts?.routes ?? new List<RouteDoc>()))   // Python's `or`: an empty list falls through
                        {
                            var p = r.pts ?? Array.Empty<float>();
                            for (int k = 0; k + 2 < p.Length; k += 3)
                                if (p[k + 1] >= -0.01f)
                                {
                                    double ex = Math.Round(p[k], 2);
                                    bool near = false; for (int q = 0; q < c.entrances.Count; q += 2) if (Math.Abs(c.entrances[q] - ex) <= 0.5) near = true;
                                    if (!near) { c.entrances.Add(ex); c.entrances.Add(0); c.entranceFromInside.Add(k == 0 && p[1] > 0.5f); }
                                    break;
                                }
                        }
                        if (c.entrances.Count == 0) { c.entrances.Add(0); c.entrances.Add(0); c.entranceFromInside.Add(false); }
                        string[] storageWords = { "fridge", "almirah", "freezer", "cab_", "cupboard", "wardrobe", "locker" };
                        foreach (var h in parts?.hinges ?? new List<HingeDoc>())
                            (storageWords.Any(w => h.name.ToLowerInvariant().Contains(w)) ? c.storage : c.doors).Add(h.name);
                        foreach (var pk in parts?.picks ?? new List<PickDoc>()) if (!string.IsNullOrEmpty(pk.@object)) c.shelves.Add(pk.@object);
                        // a design whose model is not exported yet keeps its contract (placement, state); the world shows its WORLD-004 sign
                        if (!c.hasModel) cs.ModelPending.Add($"{v.key} ({v.manifest})");
                        var hb = new WorldGen.Bytes().S(c.design).S(c.type).S(c.model).S(c.fbx).D(c.plotX0).D(c.plotY0).D(c.plotX1).D(c.plotY1).D(c.heightLimit).I(c.storeys).B(c.terraced)
                                                     .Ds(c.entrances.ToArray()).Ss(c.doors.ToArray()).Ss(c.storage.ToArray()).Ss(c.shelves.ToArray());
                        c.hash = WorldGen.Sha(hb.Done()).Substring(0, 16);
                        cs.ByDesign[c.design] = c;
                        all.S(c.hash);
                    }
                }
                foreach (var k in doc.placeholders?.kinds ?? new List<KindDoc>()) cs.PlaceholderName[k.kind] = k.name;
                cs.Hash = WorldGen.Sha(all.Done()).Substring(0, 16);
                return _contracts = cs;
            }
        }

        public static string ContractHash(Contract c) => EditStamp.TryGetValue(c.design, out var s) ? WorldGen.Sha(new WorldGen.Bytes().S(c.hash).S(s).Done()).Substring(0, 16) : c.hash;

        /// <summary>WORLD-004's sign text for a placeholder of this kind (the parameter's {name} filled in).</summary>
        public static string SignText(Contracts cs, string kind)
        {
            string name = cs.PlaceholderName.TryGetValue(kind ?? "", out var n) ? n : char.ToUpperInvariant((kind ?? "plot")[0]) + (kind ?? "plot").Substring(1);
            return RuleParams.Text("WORLD-004", "placeholder_text").Replace("{name}", name);   // WORLD-004
        }

        // ================================================================== placement records

        [Serializable] public class Entrance { public string id; public double x, z, walkY; public double drop; public int risers; }

        [Serializable]
        public class Placement
        {
            public string id, key, kind, design, designType, model, fbx, contractHash, sign, cls;
            public bool placeholder, secured;
            /// <summary>A design without an exported model yet: its contract and state hold; the world shows the WORLD-004 fence and sign.</summary>
            public bool modelPending;
            /// <summary>Where the sign stands (placeholders and model-pending designs): beside the doors, never in a doorway.</summary>
            public double signX, signZ, signY;
            /// <summary>Frame: origin (front boundary centre) at (x, baseY, z); local x = (axX, axZ) across, local y = (ayX, ayZ) away from the street.</summary>
            public double x, z, baseY, axX, axZ, ayX, ayZ, width, depth, yawDeg;
            public double groundMin, groundMax, groundRange, skirtM;
            public double fitWidthErr, fitDepthErr, fitEntranceErr;
            public List<Entrance> entrances = new List<Entrance>();
            public string[] roofRemoved = Array.Empty<string>();
            public double[] poly = Array.Empty<double>();
        }

        [Serializable] public class CellRecords { public string cell; public List<Placement> placements = new List<Placement>(); }

        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WorldGenStreets.Network, Dictionary<string, double>> _walkY =
            new System.Runtime.CompilerServices.ConditionalWeakTable<WorldGenStreets.Network, Dictionary<string, double>>();

        /// <summary>The walking surface height at each slot entrance (the walking graph's entrance node, refId SLT-..:En).</summary>
        static Dictionary<string, double> WalkY(WorldGenStreets.Network n)
        {
            lock (_lock)
            {
                if (_walkY.TryGetValue(n, out var d)) return d;
                d = new Dictionary<string, double>();
                foreach (var pn in n.Graph.pedNodes) if (pn.kind == "entrance" && !string.IsNullOrEmpty(pn.refId) && !d.ContainsKey(pn.refId)) d[pn.refId] = pn.y;
                _walkY.Add(n, d);
                return d;
            }
        }

        public static Placement Plan(WorldGenStreets.Network n, Contracts cs, WorldGenMap.Slot s)
        {
            var p = new Placement { id = s.id, key = s.key, kind = s.kind, design = s.design ?? "", designType = s.designType ?? "", secured = s.secured, roofRemoved = s.roofRemoved ?? Array.Empty<string>(), poly = s.poly };
            int nv = s.poly.Length / 2;
            double X(int i) => s.poly[2 * (i % nv)]; double Z(int i) => s.poly[2 * (i % nv) + 1];
            // frame: first edge is the front (checked for every designed slot), origin its centre, y toward the 4th corner
            double fx = X(1) - X(0), fz = Z(1) - Z(0), w = Math.Sqrt(fx * fx + fz * fz);
            p.axX = fx / w; p.axZ = fz / w;
            double bx = X(nv - 1) - X(0), bz = Z(nv - 1) - Z(0);
            double d = bx * -p.axZ + bz * p.axX;                     // depth along the in-plan normal
            p.ayX = -p.axZ * Math.Sign(d); p.ayZ = p.axX * Math.Sign(d);
            p.x = (X(0) + X(1)) / 2; p.z = (Z(0) + Z(1)) / 2; p.width = w; p.depth = Math.Abs(d);
            // Unity yaw that turns the model's local +z to -ay (the export: Blender +y away from the street -> Unity -z)
            p.yawDeg = Math.Atan2(-p.ayX, -p.ayZ) * 180 / Math.PI;
            // ground under the footprint on the B surface: corners, edge points and a 2 m lattice inside
            var gs = new List<double>();
            for (int i = 0; i < nv; i++)
                for (int k = 0; k < 8; k++) { double t = k / 8.0; gs.Add(n.TerrainTri(X(i) + (X(i + 1) - X(i)) * t, Z(i) + (Z(i + 1) - Z(i)) * t)); }
            var quad = Enumerable.Range(0, nv).Select(i => new V2(X(i), Z(i))).ToList();
            double minX = quad.Min(q => q.x), maxX = quad.Max(q => q.x), minZ = quad.Min(q => q.z), maxZ = quad.Max(q => q.z);
            for (double gx = Math.Ceiling(minX / 2) * 2; gx <= maxX; gx += 2)
                for (double gz = Math.Ceiling(minZ / 2) * 2; gz <= maxZ; gz += 2)
                    if (WorldGenStreets.Inside(quad, new V2(gx, gz))) gs.Add(n.TerrainTri(gx, gz));
            p.groundMin = gs.Min(); p.groundMax = gs.Max(); p.groundRange = p.groundMax - p.groundMin;
            p.cls = p.groundRange <= LevelRangeM ? "level" : p.groundRange <= PlinthRangeM ? "plinth" : "stepped";
            var walk = WalkY(n);
            for (int k = 0; k + 1 < (s.entrances?.Length ?? 0); k += 2)
            {
                var e = new Entrance { id = $"{s.id}:E{k / 2 + 1}", x = s.entrances[k], z = s.entrances[k + 1] };
                e.walkY = walk.TryGetValue(e.id, out var y) ? y : n.TerrainTri(e.x, e.z);
                p.entrances.Add(e);
            }
            // the walking surface a door meets is the real one just outside it (a footway stands a kerb above the graph's node)
            foreach (var e in p.entrances)
            {
                double ox = e.x - p.ayX * 0.5, oz = e.z - p.ayZ * 0.5;
                var at = new V2(ox, oz);
                foreach (var pc in n.Pieces)
                {
                    if (pc.kind == "deco" || ox < pc.x0 || ox > pc.x1 || oz < pc.z0 || oz > pc.z1 || !WorldGenStreets.Inside(pc.poly, at)) continue;
                    double sy = (pc.rule.drape ? n.TerrainTri(ox, oz) : 0) + pc.rule.Eval(at);
                    if (sy > e.walkY && sy - e.walkY < 0.5) e.walkY = sy;
                }
            }
            if (!string.IsNullOrEmpty(s.design) && cs.ByDesign.TryGetValue(s.design, out var c))
            {
                p.model = c.model; p.fbx = c.fbx; p.contractHash = ContractHash(c);
                // the model's site level meets the highest ground and every door's walking surface: nothing floats, nothing buried
                p.baseY = Math.Max(p.groundMax, p.entrances.Count > 0 ? p.entrances.Max(e => e.walkY) : p.groundMax);
                p.fitWidthErr = Math.Abs(p.width - c.width); p.fitDepthErr = Math.Abs(p.depth - c.depth);
                double worst = 0;
                foreach (var e in p.entrances)
                {
                    double best = double.MaxValue;
                    for (int q = 0; q + 1 < c.entrances.Count; q += 2)
                    {
                        double wx = p.x + p.axX * c.entrances[q] + p.ayX * c.entrances[q + 1], wz = p.z + p.axZ * c.entrances[q] + p.ayZ * c.entrances[q + 1];
                        best = Math.Min(best, Math.Sqrt((wx - e.x) * (wx - e.x) + (wz - e.z) * (wz - e.z)));
                    }
                    worst = Math.Max(worst, best);
                }
                p.fitEntranceErr = worst;
                if (!c.hasModel)
                {
                    p.modelPending = true;
                    string nm = c.name ?? c.design; int par = nm.IndexOf(" ("); if (par > 0) nm = nm.Substring(0, par);
                    p.sign = RuleParams.Text("WORLD-004", "placeholder_text").Replace("{name}", nm);   // WORLD-004: the design is not built yet
                }
            }
            else
            {
                p.placeholder = true;
                p.sign = SignText(cs, s.kind);                // WORLD-004
                p.baseY = p.groundMin;                        // the ground itself stays the walkable surface
                if (!string.IsNullOrEmpty(s.design)) { p.fitWidthErr = double.NaN; p.contractHash = "missing:" + s.design; }
            }
            p.skirtM = p.placeholder || p.modelPending ? 0 : p.baseY - p.groundMin;
            if (p.placeholder || p.modelPending) { SignSpot(p); p.signY = n.TerrainTri(p.signX, p.signZ); }
            foreach (var e in p.entrances)
            {
                e.drop = p.baseY - e.walkY;
                e.risers = p.placeholder || p.modelPending || e.drop <= 0.02 ? 0 : (int)Math.Ceiling(e.drop / MaxRiserM - 1e-9);
            }
            return p;
        }

        /// <summary>The sign goes 0.6 m inside the front edge at the first offset across the plot that keeps 1.8 m from every
        /// entrance; a plot too narrow for that gets it 2.5 m in, behind the doorway.</summary>
        static void SignSpot(Placement p)
        {
            double hw = p.width / 2 - 0.9;
            var offs = new List<double> { 0 };
            for (double o = 0.5; o <= hw; o += 0.5) { offs.Add(o); offs.Add(-o); }
            foreach (var o in offs)
            {
                double x = p.x + p.axX * o + p.ayX * 0.6, z = p.z + p.axZ * o + p.ayZ * 0.6;
                if (p.entrances.All(e => (e.x - x) * (e.x - x) + (e.z - z) * (e.z - z) >= 1.8 * 1.8)) { p.signX = x; p.signZ = z; return; }
            }
            p.signX = p.x + p.ayX * 2.5; p.signZ = p.z + p.ayZ * 2.5;
        }

        // ================================================================== stages

        static IEnumerable<WorldGenMap.Slot> Owned(WorldGen.Context ctx, WorldGen.Cell c) => ctx.Slots(c).Where(s => s.poly != null && s.poly.Length >= 6);

        public sealed class PlacementsStage : WorldGen.IStage
        {
            public string Id => "placements";
            public int Version => 3;
            public string[] Upstream => new[] { "height", "streets" };
            public byte[] Inputs(WorldGen.Context ctx, WorldGen.Cell c)
            {
                var cs = LoadContracts();
                // local inputs only: the cell's street output (an upstream) carries the walking surface at its doors
                var b = new WorldGen.Bytes().S(RuleParams.Text("WORLD-004", "placeholder_text"));
                foreach (var s in Owned(ctx, c))
                {
                    b.S(s.id).S(s.key).S(s.kind).S(s.design).S(s.designType).B(s.secured).Ss(s.roofRemoved).Ds(s.poly).Ds(s.entrances);
                    b.S(!string.IsNullOrEmpty(s.design) && cs.ByDesign.TryGetValue(s.design, out var con) ? ContractHash(con) : "none");
                    b.S(cs.PlaceholderName.TryGetValue(s.kind ?? "", out var nm) ? nm : "");
                }
                return b.Done();
            }
            public byte[] Generate(WorldGen.Context ctx, WorldGen.Cell c, Func<string, byte[]> up)
            {
                var n = WorldGenStreets.For(ctx); var cs = LoadContracts();
                var rec = new CellRecords { cell = c.Name, placements = Owned(ctx, c).Select(s => Plan(n, cs, s)).ToList() };
                return System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(rec));
            }
        }

        public static CellRecords Read(byte[] bytes) => JsonUtility.FromJson<CellRecords>(System.Text.Encoding.UTF8.GetString(bytes));

        /// <summary>Base skirts (from below the lowest ground to the model's site level), entrance steps (risers at most 18 cm,
        /// 30 cm treads, laid toward the street from the door), and WORLD-004 placeholders: posts and two rails around the
        /// plot following the ground, a 2 m gap at every entrance and none over water, and a sign board facing the street.</summary>
        public sealed class PlinthsStage : WorldGen.IStage
        {
            public string Id => "plinths";
            public int Version => 3;
            public string[] Upstream => new[] { "placements" };
            public byte[] Inputs(WorldGen.Context ctx, WorldGen.Cell c) => new WorldGen.Bytes().S("plinths v1").Done();
            public byte[] Generate(WorldGen.Context ctx, WorldGen.Cell c, Func<string, byte[]> up)
            {
                var n = WorldGenStreets.For(ctx);
                var rec = Read(up("placements"));
                var v = new List<Vector3>(); var col = new List<Color32>(); var t = new List<int>(); var el = new List<WorldGen.MeshBytes.Element>();
                foreach (var p in rec.placements)
                {
                    int first = t.Count;
                    if (p.placeholder || p.modelPending) Placeholder(n, p, v, col, t);
                    else
                    {
                        if (p.skirtM > 0.03) Skirt(p, v, col, t);
                        Slab(p, v, col, t);
                        foreach (var e in p.entrances) if (e.risers > 1) Steps(p, e, v, col, t);
                    }
                    if (t.Count > first) el.Add(new WorldGen.MeshBytes.Element { id = p.id, key = p.key, kind = p.placeholder || p.modelPending ? "placeholder" : "plinth", firstIndex = first, indexCount = t.Count - first });
                }
                return WorldGen.MeshBytes.Write("plinths", c, v, col, t, el);
            }
        }

        // ================================================================== geometry

        static readonly Color32 SkirtCol = new Color32(150, 140, 125, 255), StepCol = new Color32(165, 155, 140, 255),
                                PostCol = new Color32(70, 62, 52, 255), RailCol = new Color32(185, 150, 95, 255), BoardCol = new Color32(232, 176, 52, 255);

        /// <summary>An oriented box: centre (x, z), half sizes along a (ux, uz) and its normal, from y0 to y1, all six faces outward.</summary>
        public static void Box(List<Vector3> v, List<Color32> col, List<int> t, double cx, double cz, double ux, double uz, double hu, double hv, double y0, double y1, Color32 c)
        {
            double vx = -uz, vz = ux;
            var corners = new (double x, double z)[]
            {
                (cx - ux * hu - vx * hv, cz - uz * hu - vz * hv), (cx + ux * hu - vx * hv, cz + uz * hu - vz * hv),
                (cx + ux * hu + vx * hv, cz + uz * hu + vz * hv), (cx - ux * hu + vx * hv, cz - uz * hu + vz * hv),
            };
            var poly = corners.SelectMany(q => new[] { q.x, q.z }).ToArray();
            Prism(v, col, t, poly, (float)y0, (float)y1, c, true, true);
        }

        /// <summary>A convex polygon from y0 to y1: walls, and optionally the top and bottom, outward winding (as WorldGen's massing).</summary>
        public static void Prism(List<Vector3> v, List<Color32> col, List<int> t, double[] poly, float y0, float y1, Color32 c, bool top, bool bottom)
        {
            int n = poly.Length / 2;
            double area = 0;
            for (int i = 0; i < n; i++) { int k = (i + 1) % n; area += poly[2 * i] * poly[2 * k + 1] - poly[2 * k] * poly[2 * i + 1]; }
            bool ccw = area > 0;
            var wall = new Color32((byte)(c.r * 0.85f), (byte)(c.g * 0.85f), (byte)(c.b * 0.85f), 255);
            for (int i = 0; i < n; i++)
            {
                int k = (i + 1) % n, a = ccw ? i : k, b = ccw ? k : i, s = v.Count;
                v.Add(new Vector3((float)poly[2 * a], y0, (float)poly[2 * a + 1])); v.Add(new Vector3((float)poly[2 * b], y0, (float)poly[2 * b + 1]));
                v.Add(new Vector3((float)poly[2 * b], y1, (float)poly[2 * b + 1])); v.Add(new Vector3((float)poly[2 * a], y1, (float)poly[2 * a + 1]));
                col.Add(wall); col.Add(wall); col.Add(wall); col.Add(wall);
                t.AddRange(new[] { s, s + 3, s + 2, s, s + 2, s + 1 });
            }
            if (top)
            {
                int r0 = v.Count;
                for (int i = 0; i < n; i++) { v.Add(new Vector3((float)poly[2 * i], y1, (float)poly[2 * i + 1])); col.Add(c); }
                for (int i = 1; i < n - 1; i++) t.AddRange(ccw ? new[] { r0, r0 + i + 1, r0 + i } : new[] { r0, r0 + i, r0 + i + 1 });
            }
            if (bottom)
            {
                int r0 = v.Count;
                for (int i = 0; i < n; i++) { v.Add(new Vector3((float)poly[2 * i], y0, (float)poly[2 * i + 1])); col.Add(wall); }
                for (int i = 1; i < n - 1; i++) t.AddRange(ccw ? new[] { r0, r0 + i, r0 + i + 1 } : new[] { r0, r0 + i + 1, r0 + i });
            }
        }

        /// <summary>The site slab: the whole plot at the site level less 3 cm, under the model's own ground (hidden there, and
        /// 3 cm apart so it never doubles a walking surface); where an export has no ground at site level (a car bay or porch
        /// under a canopy) it is the ground. Upward faces only.</summary>
        static void Slab(Placement p, List<Vector3> v, List<Color32> col, List<int> t)
        {
            int n = p.poly.Length / 2, s0 = v.Count; double area = 0;
            for (int i = 0; i < n; i++) { int k = (i + 1) % n; area += p.poly[2 * i] * p.poly[2 * k + 1] - p.poly[2 * k] * p.poly[2 * i + 1]; }
            for (int i = 0; i < n; i++) { v.Add(new Vector3((float)p.poly[2 * i], (float)(p.baseY - SlabBelowM), (float)p.poly[2 * i + 1])); col.Add(SkirtCol); }
            for (int i = 1; i < n - 1; i++) t.AddRange(area > 0 ? new[] { s0, s0 + i + 1, s0 + i } : new[] { s0, s0 + i, s0 + i + 1 });
        }

        static void Skirt(Placement p, List<Vector3> v, List<Color32> col, List<int> t) =>
            Prism(v, col, t, p.poly, (float)(p.groundMin - SkirtBelowM), (float)p.baseY, SkirtCol, false, false);

        /// <summary>Risers from the door's walking surface up to the site level, toward the street (-ay), centred on the door.</summary>
        static void Steps(Placement p, Entrance e, List<Vector3> v, List<Color32> col, List<int> t)
        {
            double rise = e.drop / e.risers;
            for (int k = 0; k < e.risers - 1; k++)
            {
                // step k (from the top): its tread at baseY - (k + 1) * rise, reaching (k + 1) treads out from the door
                double outM = (k + 0.5) * TreadM;
                double cx = e.x - p.ayX * outM, cz = e.z - p.ayZ * outM;
                Box(v, col, t, cx, cz, p.axX, p.axZ, StepWidthM / 2, TreadM / 2, e.walkY - 0.05, p.baseY - (k + 1) * rise, StepCol);
            }
        }

        static void Placeholder(WorldGenStreets.Network n, Placement p, List<Vector3> v, List<Color32> col, List<int> t)
        {
            int nv = p.poly.Length / 2;
            bool NearDoor(double x, double z) => p.entrances.Any(e => (e.x - x) * (e.x - x) + (e.z - z) * (e.z - z) < 1.0 * 1.0);
            bool Wet(double x, double z) => !double.IsNaN(n.T.WaterLevelAt(x, z, 0));
            for (int i = 0; i < nv; i++)
            {
                double ax = p.poly[2 * i], az = p.poly[2 * i + 1], bx = p.poly[2 * ((i + 1) % nv)], bz = p.poly[2 * ((i + 1) % nv) + 1];
                double len = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                if (len < 0.05) continue;
                int seg = Math.Max(1, (int)Math.Ceiling(len / 2.5));
                double ux = (bx - ax) / len, uz = (bz - az) / len;
                for (int k = 0; k < seg; k++)
                {
                    double t0 = (double)k / seg, t1 = (double)(k + 1) / seg;
                    double x0 = ax + (bx - ax) * t0, z0 = az + (bz - az) * t0, x1 = ax + (bx - ax) * t1, z1 = az + (bz - az) * t1;
                    double mx = (x0 + x1) / 2, mz = (z0 + z1) / 2;
                    if (Wet(x0, z0) || Wet(x1, z1)) continue;
                    double g0 = n.TerrainTri(x0, z0), g1 = n.TerrainTri(x1, z1);
                    if (!NearDoor(x0, z0)) Box(v, col, t, x0, z0, ux, uz, 0.05, 0.05, g0 - 0.1, g0 + 1.1, PostCol);
                    if (NearDoor(mx, mz) || NearDoor(x0, z0) || NearDoor(x1, z1)) continue;
                    double hl = len / seg / 2, gm = (g0 + g1) / 2;
                    foreach (double h in new[] { 0.45, 0.95 }) Box(v, col, t, mx, mz, ux, uz, hl, 0.025, gm + h - 0.03, gm + h + 0.03, RailCol);
                }
            }
            // the sign: two posts and a board facing the street, beside the doors (SignSpot)
            double sx = p.signX, sz = p.signZ, g = n.TerrainTri(sx, sz);
            foreach (double o in new[] { -0.6, 0.6 }) Box(v, col, t, sx + p.axX * o, sz + p.axZ * o, p.axX, p.axZ, 0.04, 0.04, g - 0.1, g + 1.9, PostCol);
            Box(v, col, t, sx, sz, p.axX, p.axZ, 0.75, 0.03, g + 1.2, g + 1.9, BoardCol);
        }
    }
}
#endif
