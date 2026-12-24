#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// WORLD-011 streetlights, the generated layer (Ishaan 2026-12-24, provisionally approved). Builds on lane C's placement
    /// (<see cref="FPSKitKesar.PlanLamps"/>: spacing per class, doorways, plots, zebras, lane mouths, the home bay) and adds what he asked:
    /// a permanent LMP- ledger matched by road id, side, mounting surface, lamp type and position along the road (never by nearness alone);
    /// the asset type and the place colour of each lamp; the facing; wall fittings on a real building wall (the wall-face point); pairs on the
    /// pol gate piers with the passage clear; a Jharokha on a square's corner wall where one exists (else a proposal); poles kept out of kerb
    /// parking bays, vehicle turning paths and enough footway left for people; the Low ground pool clipped at walls; and the coverage at
    /// junctions, crossings, entrances and main pedestrian routes. Data only: writes <c>Docs/direction/b/streetlights_ledger.json</c> and a
    /// report; places nothing in a scene (the runtime stays behind its switch until his visual approval). Seconds, no scene, no GPU.
    /// Never touches the frozen M4 files. Batch: <c>FPSKit.EditorTools.FPSKitKesarLights.Batch</c> (exit 0 when every check passes).
    /// </summary>
    public static class FPSKitKesarLights
    {
        public const string LedgerPath = "Docs/direction/b/streetlights_ledger.json", ReportPath = "Build/Kesar/kesar-lights.txt";
        const string ManifestPath = "EnvironmentApproval/KesarStreetlights_v1/asset_manifest.json", ParkingPath = "Assets/Resources/KesarParking.json", RoadsPath = "Assets/Resources/KesarRoads.json";
        const float AlongMatchM = 4f, TurnClearM = 3f, BayClearM = 3.5f, FootwayLeftM = 1.2f, PoleRadiusM = 0.13f, WallSearchM = 3.5f, PoliceM = 45f, SquareWallM = 6f;
        const int PoolRays = 16;
        static readonly string[] NotBuilding = { "vacant", "development", "parking", "open", "plaza", "park" };
        public static string[] RiverfrontStreets = { "st.ghat" };   // provisional: Ghat Road runs along the river (his riverfront colour)
        const string PoliceSlot = "SLT-000001";

        [Serializable] public class Lamp
        {
            public string id = "", road = "", side = "", mount = "", type = "", cls = "", place = "", fitting = "";
            public float along_m, x, z, yaw, height_m, pool_radius_m, wall_x, wall_z; public int tile = -1;
            [Tooltip("Low tier ground pool: how far it may reach in each of 16 directions (from +Z, clockwise) before a building wall.")] public float[] pool_rays = new float[0];
            public string Key => $"{road}|{side}|{mount}|{type}";
        }
        [Serializable] public class Skip { public string road = "", why = ""; public float x, z; }
        [Serializable] public class Ledger
        {
            public string _about = "", generated_utc = "", rule = "WORLD-011", counts = ""; public int next = 1;
            public List<string> retired = new List<string>(); public List<Lamp> lamps = new List<Lamp>(); public List<Skip> skipped = new List<Skip>();
        }
        [Serializable] class BayDoc { public Bay[] bays = new Bay[0]; } [Serializable] class Bay { public string id = "", mode = ""; public float x, z; }
        [Serializable] class RoadDoc { public Road[] roads = new Road[0]; } [Serializable] class Road { public string key = "", road = ""; }
        [Serializable] class SlotDoc { public Slot[] slots = new Slot[0]; } [Serializable] class Slot { public string id = "", kind = "", design = ""; public double[] poly = new double[0], entrances = new double[0]; public float cx, cz; }
        [Serializable] class ManDoc { public ManAsset[] assets = new ManAsset[0]; } [Serializable] class ManAsset { public string id = ""; public ManLod[] lods = new ManLod[0]; }
        [Serializable] class ManLod { public int level, tri_budget; }

        public static void Batch() { int fails = Run(true); if (Application.isBatchMode) EditorApplication.Exit(fails == 0 ? 0 : 1); }

        // ------------------------------------------------------------------ geometry helpers

        static bool Inside(Vector2 p, double[] poly)
        {
            bool c = false; int n = poly.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++) { double xi = poly[2 * i], zi = poly[2 * i + 1], xj = poly[2 * j], zj = poly[2 * j + 1]; if ((zi > p.y) != (zj > p.y) && p.x < (xj - xi) * (p.y - zi) / (zj - zi) + xi) c = !c; }
            return c;
        }
        /// <summary>The first crossing of a ray with a polygon's edges, as a distance (infinity when none within max).</summary>
        static float RayHit(Vector2 o, Vector2 d, double[] poly, float max)
        {
            float best = float.PositiveInfinity; int n = poly.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var a = new Vector2((float)poly[2 * j], (float)poly[2 * j + 1]); var b = new Vector2((float)poly[2 * i], (float)poly[2 * i + 1]); var e = b - a;
                float den = d.x * e.y - d.y * e.x; if (Mathf.Abs(den) < 1e-6f) continue;
                var ao = a - o; float t = (ao.x * e.y - ao.y * e.x) / den, u = (ao.x * d.y - ao.y * d.x) / den;
                if (t >= 0f && t <= max && u >= 0f && u <= 1f && t < best) best = t;
            }
            return best;
        }
        static bool SegCrosses(Vector2 a, Vector2 b, double[] poly) { var d = b - a; float L = d.magnitude; return L > 1e-4f && RayHit(a, d / L, poly, L - 0.05f) < L - 0.05f; }
        static (float s, float lat, float L) Along(Vector2 p, double[] pts)
        {
            var a = new Vector2((float)pts[0], (float)pts[1]); var b = new Vector2((float)pts[pts.Length - 2], (float)pts[pts.Length - 1]); var d = b - a; float L = d.magnitude; if (L < 1e-4f) return (0, 0, 0); d /= L;
            var o = p - a; return (Vector2.Dot(o, d), -o.x * d.y + o.y * d.x, L);
        }
        static Vector2 Dir(double[] pts) { var d = new Vector2((float)(pts[pts.Length - 2] - pts[0]), (float)(pts[pts.Length - 1] - pts[1])); return d.normalized; }
        static float YawOf(Vector2 v) => Mathf.Repeat(Mathf.Atan2(v.x, v.y) * Mathf.Rad2Deg, 360f);
        static float R2(float v) => Mathf.Round(v * 100f) / 100f;

        // ------------------------------------------------------------------ the layer

        sealed class World
        {
            public FPSKitKesar.LampWorld lw; public List<Slot> buildings, allSlots; public List<Vector2> kerbBays = new List<Vector2>(); public bool baysLoaded;
            public Dictionary<string, string> roadClass = new Dictionary<string, string>(); public Vector2 police; public bool hasPolice;
        }

        static World Load()
        {
            KesarWeather.Reload(); var w = new World { lw = FPSKitKesar.LampWorld.Load() }; string root = WorldGenMap.ProjectRoot;
            w.allSlots = JsonUtility.FromJson<SlotDoc>(File.ReadAllText(WorldGenMap.DefaultMapPath)).slots.Where(s => s.poly != null && s.poly.Length >= 6).ToList();
            w.buildings = w.allSlots.Where(s => !NotBuilding.Contains(s.kind) && !string.IsNullOrEmpty(s.design)).ToList();
            var ps = w.allSlots.FirstOrDefault(s => s.id == PoliceSlot); if (ps != null) { w.police = new Vector2(ps.cx, ps.cz); w.hasPolice = true; }
            var pp = Path.Combine(root, ParkingPath);
            if (File.Exists(pp)) { w.baysLoaded = true; foreach (var b in JsonUtility.FromJson<BayDoc>(File.ReadAllText(pp)).bays) if (b.mode == "kerb") w.kerbBays.Add(new Vector2(b.x, b.z)); }
            foreach (var r in JsonUtility.FromJson<RoadDoc>(File.ReadAllText(Path.Combine(root, RoadsPath))).roads) w.roadClass[r.key] = r.road;
            return w;
        }

        static string TypeOf(string cls) => cls switch
        {
            "arterial" => "LMP-MAIN-01", "collector" => "LMP-MAIN-02", "street" => "LMP-RES-01", "lane" => "LMP-BAZ-01",
            "gali" => "LMP-WALL-01", "chowk" => "LMP-WALL-01", "gate" => "LMP-WALL-02", _ => ""
        };

        /// <summary>The place colour class (WORLD-011 colour_k): police near the station, riverfront on the river road, else the road's own class.</summary>
        static string PlaceOf(World w, string streetKey, string cls, Vector2 p)
        {
            if (w.hasPolice && (p - w.police).magnitude <= PoliceM) return "police";
            if (cls == "chowk") return "square";
            if (cls == "gali" || cls == "gate") return "old_city";
            if (RiverfrontStreets.Contains(streetKey)) return "riverfront";
            w.roadClass.TryGetValue(streetKey ?? "", out var rc);
            return rc switch { "main_road" => "main_road", "residential" => "residential", "bazaar" => "bazaar", _ => "old_city" };
        }

        /// <summary>The nearest building wall behind a point, looking away from the street (null when none within WallSearchM).</summary>
        static Vector2? WallBehind(World w, Vector2 p, Vector2 away, out Slot of)
        {
            of = null; float best = WallSearchM;
            foreach (var s in w.buildings) { float t = RayHit(p, away, s.poly, best); if (t < best) { best = t; of = s; } }
            return of != null ? p + away * best : (Vector2?)null;
        }

        static float[] Pool(World w, Vector2 p, float r)
        {
            var rays = new float[PoolRays];
            for (int i = 0; i < PoolRays; i++)
            {
                float a = i * Mathf.PI * 2f / PoolRays; var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); float t = r;
                foreach (var s in w.buildings) t = Mathf.Min(t, RayHit(p, d, s.poly, t));
                rays[i] = R2(Mathf.Max(0f, t - 0.05f));
            }
            return rays;
        }

        static int TileOf(World w, Vector2 p)
        {
            var o = w.lw.g.origin; float size = (float)o.size / 3f; int tx = Mathf.FloorToInt((p.x - (float)o.x) / size), tz = Mathf.FloorToInt((p.y - (float)o.z) / size);
            return tx < 0 || tz < 0 || tx > 2 || tz > 2 ? -1 : tz * 3 + tx;
        }

        /// <summary>Every lamp of the layer, without ids, and every place it could not put one, with the reason.</summary>
        public static (List<Lamp>, List<Skip>, Dictionary<string, int>) Plan(out bool baysLoaded)
        {
            var w = Load(); baysLoaded = w.baysLoaded; var (raw, rawSkip) = FPSKitKesar.PlanLamps(w.lw);
            var lamps = new List<Lamp>(); var skips = rawSkip.Select(s => new Skip { road = s.street, why = s.why }).ToList(); var reasons = new Dictionary<string, int>();
            void Drop(string road, Vector2 p, string why) { skips.Add(new Skip { road = road, why = why, x = R2(p.x), z = R2(p.y) }); }
            var streets = w.lw.g.streets.ToDictionary(s => s.key); var lanes = w.lw.g.lanes.GroupBy(l => l.key).ToDictionary(g => g.Key, g => g.First());
            bool Kerbed(string cls, out float fw) => w.lw.footway.TryGetValue(cls, out fw);

            foreach (var r in raw.Where(r => r.cls != "chowk" && r.cls != "gate"))
            {
                var p = new Vector2(r.x, r.z); double[] pts; string road; float width; string cls = r.cls;
                if (streets.TryGetValue(r.street, out var st)) { pts = st.pts; road = st.id; width = (float)st.width; }
                else if (lanes.TryGetValue(r.street, out var ln)) { pts = ln.pts; road = ln.key; width = (float)ln.width; }
                else { Drop(r.street, p, "unknown road"); continue; }
                var (s, lat, _) = Along(p, pts); var dir = Dir(pts); var left = new Vector2(-dir.y, dir.x); var toward = lat > 0 ? -left : left;   // toward the road's middle
                var lamp = new Lamp { road = road, side = lat > 0 ? "L" : "R", cls = cls, type = TypeOf(cls), fitting = r.fitting, along_m = R2(s), height_m = r.height_m, pool_radius_m = r.pool_radius_m, place = PlaceOf(w, r.street, cls, p) };
                if (r.fitting == "pole")
                {
                    lamp.mount = "ground";
                    if (w.kerbBays.Any(b => (b - p).magnitude < BayClearM)) { Drop(road, p, "parking bay"); continue; }
                    string turn = null;
                    foreach (var o in w.lw.g.streets) if (o.key != r.street)
                        {
                            var (os, olat, oL) = Along(p, o.pts); float half = (float)o.width / 2f - (Kerbed(o.cls, out var ofw) ? ofw : 0f);
                            if (os > -TurnClearM && os < oL + TurnClearM && Mathf.Abs(olat) < half + TurnClearM) { turn = "vehicle turning path at " + o.key; break; }
                        }
                    if (turn != null) { Drop(road, p, turn); continue; }
                    if (Kerbed(st?.cls ?? "", out var fw2)) { float kerbToPole = Mathf.Abs(lat) - (width / 2f - fw2); if (fw2 - kerbToPole - PoleRadiusM < FootwayLeftM) { Drop(road, p, "footway left too narrow"); continue; } }
                    lamp.x = R2(p.x); lamp.z = R2(p.y); lamp.yaw = R2(YawOf(toward));
                }
                else
                {   // a bracket or a wall lamp: on the wall of a building behind it (MOUNTING.md R2, R3)
                    lamp.mount = "wall"; var wall = WallBehind(w, p - toward * 0.3f, -toward, out var slot);
                    if (wall == null) { Drop(road, p, "no building wall"); continue; }
                    var at = wall.Value + toward * 0.02f; lamp.wall_x = R2(wall.Value.x); lamp.wall_z = R2(wall.Value.y); lamp.x = R2(at.x); lamp.z = R2(at.y); lamp.yaw = R2(YawOf(toward));
                }
                lamps.Add(lamp);
            }
            // squares: a Jharokha on the nearest building corner wall facing the square (his decision 6), else a proposal
            foreach (var c in w.lw.g.chowks)
            {
                var ctr = new Vector2((float)c.x, (float)c.z); Vector2? best = null; Vector2 bestDir = Vector2.zero; float bd = (float)c.r + SquareWallM;
                for (int i = 0; i < PoolRays; i++)
                {
                    float a = i * Mathf.PI * 2f / PoolRays; var d = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                    foreach (var s in w.buildings) { float t = RayHit(ctr, d, s.poly, bd); if (t < bd) { bd = t; best = ctr + d * t; bestDir = d; } }
                }
                if (best == null) { Drop(c.id, ctr, "square with no wall: propose the kalash post (type 6) at its edge"); continue; }
                var at = best.Value - bestDir * 0.02f; var k = KesarWeather.LampClass("chowk");
                lamps.Add(new Lamp { road = c.id, side = "", mount = "wall", type = TypeOf("chowk"), cls = "chowk", fitting = "wall", place = PlaceOf(w, null, "chowk", ctr), x = R2(at.x), z = R2(at.y), wall_x = R2(best.Value.x), wall_z = R2(best.Value.y), yaw = R2(YawOf(-bestDir)), height_m = 3.5f, pool_radius_m = k?.pool_radius_m ?? 8f });
            }
            // pol gates: a pair on the two piers, facing out of the gate along the passage, nothing in the passage (his decision 7)
            foreach (var gt in w.lw.g.gates)
            {
                var g = new Vector2((float)gt.x, (float)gt.z); var sd = w.lw.g.streets.FirstOrDefault(s => s.id == gt.street);
                var (dir, half) = sd != null ? (Dir(sd.pts), (float)sd.width / 2f) : NearestLane(w, g);
                if (half <= 0f) { Drop(gt.id, g, "gate on no known road"); continue; }
                var left = new Vector2(-dir.y, dir.x); var k = KesarWeather.LampClass("gate");
                foreach (var (sideName, sgn) in new[] { ("A", 1f), ("B", -1f) })
                {
                    var at = g + left * sgn * (half + 0.12f);   // on the pier face, just outside the passage
                    lamps.Add(new Lamp { road = gt.id, side = sideName, mount = "pier", type = TypeOf("gate"), cls = "gate", fitting = "wall", place = "old_city", x = R2(at.x), z = R2(at.y), wall_x = R2(at.x), wall_z = R2(at.y), yaw = R2(YawOf(dir)), height_m = k?.height_m ?? 4f, pool_radius_m = k?.pool_radius_m ?? 5f, along_m = 0f });
                }
            }
            foreach (var l in lamps) { l.pool_rays = Pool(w, new Vector2(l.x, l.z) + (l.mount == "ground" ? Vector2.zero : Quaternion.Euler(0, 0, -l.yaw) * Vector2.up * 0.3f), l.pool_radius_m); l.tile = TileOf(w, new Vector2(l.x, l.z)); }
            foreach (var s in skips) { var key = s.why.StartsWith("on plot") ? "on a plot" : s.why.StartsWith("vehicle turning") ? "vehicle turning path" : s.why; reasons[key] = reasons.TryGetValue(key, out var n) ? n + 1 : 1; }
            return (lamps, skips, reasons);
        }

        static (Vector2, float) NearestLane(World w, Vector2 g)
        {
            float bd = 6f; (Vector2, float) best = (Vector2.zero, 0f);
            foreach (var l in w.lw.g.lanes) { var (s, lat, L) = Along(g, l.pts); if (s >= -1 && s <= L + 1 && Mathf.Abs(lat) < bd) { bd = Mathf.Abs(lat); best = (Dir(l.pts), (float)l.width / 2f); } }
            return best;
        }

        /// <summary>WORLD-006 and WORLD-011 ids: a lamp keeps the id of the old lamp with the same road, side, mounting surface and type whose
        /// position along the road is within AlongMatchM (nearest first, each old id at most once); the rest get new ids; old ids left over are
        /// retired and never given again. Never matched by nearness alone.</summary>
        public static void Match(Ledger old, List<Lamp> fresh, Ledger into)
        {
            into.next = Math.Max(1, old?.next ?? 1); into.retired = new List<string>(old?.retired ?? new List<string>());
            var prev = old?.lamps ?? new List<Lamp>(); var pairs = new List<(float d, int o, int f)>();
            var byKey = prev.Select((l, i) => (l, i)).GroupBy(x => x.l.Key).ToDictionary(g => g.Key, g => g.ToList());
            for (int f = 0; f < fresh.Count; f++)
                if (byKey.TryGetValue(fresh[f].Key, out var cands))
                    foreach (var (l, o) in cands) { float d = Mathf.Abs(l.along_m - fresh[f].along_m); if (d <= AlongMatchM) pairs.Add((d, o, f)); }
            var usedO = new HashSet<int>(); var usedF = new HashSet<int>();
            foreach (var p in pairs.OrderBy(p => p.d).ThenBy(p => p.o).ThenBy(p => p.f)) { if (usedO.Contains(p.o) || usedF.Contains(p.f)) continue; usedO.Add(p.o); usedF.Add(p.f); fresh[p.f].id = prev[p.o].id; }
            foreach (var f in fresh.OrderBy(f => f.road, StringComparer.Ordinal).ThenBy(f => f.side, StringComparer.Ordinal).ThenBy(f => f.along_m)) if (string.IsNullOrEmpty(f.id)) f.id = $"LMP-{into.next++:000000}";
            for (int o = 0; o < prev.Count; o++) if (!usedO.Contains(o) && !into.retired.Contains(prev[o].id)) into.retired.Add(prev[o].id);
            into.retired.Sort(StringComparer.Ordinal); into.lamps = fresh;
        }

        // ------------------------------------------------------------------ write and check

        public static int Run(bool write)
        {
            var lines = new List<string>(); int pass = 0, fail = 0;
            void Check(string id, bool ok, string what) { lines.Add($"{(ok ? "PASS" : "FAIL")} {id} {what}"); if (ok) pass++; else fail++; }
            try
            {
                var (fresh, skips, reasons) = Plan(out bool baysLoaded); var w = Load();
                string path = Path.Combine(WorldGenMap.ProjectRoot, LedgerPath); var old = File.Exists(path) ? JsonUtility.FromJson<Ledger>(File.ReadAllText(path)) : null;
                var led = new Ledger { _about = "WORLD-011 streetlight layer (generated; never part of the frozen M4 map). Made by FPSKitKesarLights from g3a_streets.json, m4_map.json, KesarRoads.json, KesarParking.json (lane F) and KesarWeather.json night_lights. True metres; yaw 0 = +Z; place = the colour class of WORLD-011 colour_k. Ids are permanent: matched by road, side, mount, type and position along the road; retired ids never reused.", generated_utc = DateTime.UtcNow.ToString("o"), skipped = skips };
                Match(old, fresh, led);
                led.counts = $"{led.lamps.Count} lamps: " + string.Join(", ", led.lamps.GroupBy(l => l.type).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")) + "; places " + string.Join(", ", led.lamps.GroupBy(l => l.place).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")) + $"; {skips.Count} skipped";
                // ids (WORLD-006): unique, well formed, none retired, below next; stable on a second identical run; stable when spacing moves a lamp a little
                var dup = led.lamps.GroupBy(l => l.id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
                bool formed = led.lamps.All(l => System.Text.RegularExpressions.Regex.IsMatch(l.id, @"^LMP-\d{6}$") && int.Parse(l.id.Substring(4)) < led.next && !led.retired.Contains(l.id));
                var again = new Ledger(); var copy = JsonUtility.FromJson<Ledger>(JsonUtility.ToJson(led)); var re = JsonUtility.FromJson<Ledger>(JsonUtility.ToJson(led)).lamps; foreach (var l in re) l.id = "";
                Match(copy, re, again); bool stable = again.lamps.Zip(led.lamps, (a, b) => a.id == b.id).All(x => x) && again.retired.Count == led.retired.Count;
                var shifted = JsonUtility.FromJson<Ledger>(JsonUtility.ToJson(led)).lamps; foreach (var l in shifted) { l.id = ""; l.along_m += 2.5f; }
                shifted.RemoveAt(0); var after = new Ledger(); Match(copy, shifted, after);
                bool keptOnShift = after.lamps.All(l => led.lamps.Any(o => o.id == l.id)) && after.retired.Contains(led.lamps[0].id) && after.lamps.Select(l => l.id).Distinct().Count() == after.lamps.Count;
                var other = JsonUtility.FromJson<Ledger>(JsonUtility.ToJson(led)).lamps; foreach (var l in other) { l.id = ""; l.side = l.side == "L" ? "R" : l.side == "R" ? "L" : l.side; }
                var swapped = new Ledger(); Match(copy, other, swapped); int notByNearness = swapped.lamps.Count(l => led.lamps.Any(o => o.id == l.id && o.side != l.side));
                Check("KL-01", dup.Count == 0 && formed && stable && keptOnShift && notByNearness == 0,
                    $"ids: {led.lamps.Count} unique LMP- ids ({(dup.Count == 0 ? "no duplicates" : "duplicates " + string.Join(", ", dup.Take(4)))}); the same plan keeps every id ({stable}); lamps moved 2.5 m along keep theirs, a removed one is retired and its id never given again ({keptOnShift}); a lamp on the other side never takes an id by nearness ({notByNearness} did)");
                // keep-outs
                var bad = new List<string>();
                foreach (var l in led.lamps)
                {
                    var p = new Vector2(l.x, l.z);
                    if (l.mount == "ground")
                    {
                        if (w.allSlots.Any(s => Inside(p, s.poly))) bad.Add(l.id + " on a plot");
                        if (w.kerbBays.Any(b => (b - p).magnitude < BayClearM)) bad.Add(l.id + " in a parking bay");
                    }
                    if (w.lw.zebras.Any(z => (z - p).magnitude < w.lw.n.zebra_clear_m) && l.mount == "ground") bad.Add(l.id + " on a crossing");
                    if (w.lw.doors.Any(d => (d - p).magnitude < w.lw.n.door_clear_m) && l.mount == "ground") bad.Add(l.id + " in a doorway");
                    if (l.mount == "pier") { var gt = w.lw.g.gates.First(g => g.id == l.road); var sd = w.lw.g.streets.FirstOrDefault(s => s.id == gt.street); float half = sd != null ? (float)sd.width / 2f : NearestLane(w, new Vector2((float)gt.x, (float)gt.z)).Item2; if (Mathf.Abs(Along(p, sd?.pts ?? new double[] { gt.x, gt.z, gt.x + 1, gt.z }).lat) < half - 0.01f && sd != null) bad.Add(l.id + " in the gate passage"); }
                }
                int gatesPaired = w.lw.g.gates.Count(g => led.lamps.Count(l => l.road == g.id) == 2);
                Check("KL-02", bad.Count == 0 && baysLoaded, $"posts clear of plots, kerb parking bays ({(baysLoaded ? w.kerbBays.Count + " bays from lane F" : "PARKING DATA MISSING (lane F's KesarParking.json): bays not checked")}), crossings, doorways, vehicle turning paths and {FootwayLeftM} m of footway left; wall fittings on a building wall; {gatesPaired}/{w.lw.g.gates.Length} pol gates have a pier pair with the passage clear{(bad.Count > 0 ? "; problems: " + string.Join("; ", bad.Take(8)) : "")}");
                // colours (WORLD-011 colour_k): every lamp has a place with a temperature
                var rp = File.ReadAllText(Path.Combine(WorldGenMap.ProjectRoot, RuleParams.ProjectPath)); int ri = rp.IndexOf("\"WORLD-011\""); var colour = ri >= 0 && rp.IndexOf("colour_k", ri) > 0 ? "WORLD-011 colour_k present" : "";
                var places = new[] { "main_road", "police", "residential", "bazaar", "old_city", "square", "riverfront" };
                var noPlace = led.lamps.Where(l => !places.Contains(l.place)).Select(l => l.id).ToList();
                Check("KL-03", noPlace.Count == 0 && led.lamps.All(l => !string.IsNullOrEmpty(l.type)), $"every lamp has an asset type and a place colour class ({string.Join(", ", led.lamps.GroupBy(l => l.place).Select(g => g.Key + " " + g.Count()))}); temperatures come from WORLD-011 colour_k ({(string.IsNullOrEmpty(colour) ? "not in RuleParameters.json yet: merge the keeper's WORLD-011 commit" : colour)})");
                // Low ground pool never through a wall
                int leaks = 0; foreach (var l in led.lamps) for (int i = 0; i < l.pool_rays.Length; i++) { float a = i * Mathf.PI * 2f / PoolRays; var q = new Vector2(l.x, l.z) + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * l.pool_rays[i]; if (w.buildings.Any(s => Inside(q, s.poly))) leaks++; }
                Check("KL-04", leaks == 0 && led.lamps.All(l => l.pool_rays.Length == PoolRays), $"the Low tier's ground pool is clipped at building walls in {PoolRays} directions per lamp ({leaks} pool edges inside a building)");
                // coverage
                bool Lit(Vector2 q) => led.lamps.Any(l => { var p = new Vector2(l.x, l.z); return (p - q).magnitude <= l.pool_radius_m && !w.buildings.Any(s => SegCrosses(p, q, s.poly)); });
                var junctions = new List<Vector2>(); var ss = w.lw.g.streets; for (int i = 0; i < ss.Length; i++) for (int j = i + 1; j < ss.Length; j++) { var x = Cross(ss[i].pts, ss[j].pts); if (x.HasValue) junctions.Add(x.Value); }
                float Pct(List<Vector2> pts) => pts.Count == 0 ? 100f : 100f * pts.Count(Lit) / pts.Count;
                var routes = new List<Vector2>();
                foreach (var st in ss) { var d = Dir(st.pts); var lf = new Vector2(-d.y, d.x); var a = new Vector2((float)st.pts[0], (float)st.pts[1]); float L = Along(new Vector2((float)st.pts[2], (float)st.pts[3]), st.pts).s; float off = w.lw.footway.TryGetValue(st.cls, out var fw) ? (float)st.width / 2f - fw / 2f : 0f; for (float s = 2f; s < L - 2f; s += 5f) { var c = a + d * s; if (!w.lw.InArea(c)) continue; if (off > 0f) { routes.Add(c + lf * off); routes.Add(c - lf * off); } else routes.Add(c); } }
                var doorsIn = w.lw.doors.Where(d => w.lw.InArea(d)).ToList();
                float pj = Pct(junctions), pz = Pct(w.lw.zebras), pr = Pct(routes), pe = Pct(doorsIn);
                Check("KL-05", pj >= 95f && pz >= 99.9f && pr >= 85f, $"coverage (first targets for his review): junctions {pj:0}% of {junctions.Count}, crossings {pz:0}% of {w.lw.zebras.Count}, main pedestrian routes {pr:0}% of {routes.Count} points, building entrances {pe:0}% of {doorsIn.Count} (report only: many open on unlit galis)");
                // streaming and origin: true metres, each lamp in one of the nine tiles
                int outTiles = led.lamps.Count(l => l.tile < 0);
                Check("KL-06", outTiles == 0, $"every lamp lies in one of Kesar's nine tiles in true metres, so it is placed again the same after tile streaming and origin shifts ({outTiles} outside); the in-scene check after streaming runs with the runtime");
                // cost report
                var man = File.Exists(Path.Combine(WorldGenMap.ProjectRoot, ManifestPath)) ? JsonUtility.FromJson<ManDoc>(File.ReadAllText(Path.Combine(WorldGenMap.ProjectRoot, ManifestPath))).assets.ToDictionary(a => a.id) : new Dictionary<string, ManAsset>();
                int Tri(string t, int lod) => man.TryGetValue(t, out var a) ? a.lods.FirstOrDefault(x => x.level == lod)?.tri_budget ?? 0 : 0;
                long tri0 = led.lamps.Sum(l => (long)Tri(l.type, 0)), tri2 = led.lamps.Sum(l => (long)Tri(l.type, 2));
                var perTile = led.lamps.GroupBy(l => l.tile).Select(g => (g.Key, types: g.Select(l => l.type).Distinct().Count(), lens: g.Select(l => l.place).Distinct().Count(), n: g.Count())).OrderBy(x => x.Key).ToList();
                int maxDraws = perTile.Count == 0 ? 0 : perTile.Max(t => t.types + t.lens + 1);
                var sw = System.Diagnostics.Stopwatch.StartNew(); var pos = led.lamps.Select(l => new Vector2(l.x, l.z)).ToArray(); var pick = new float[pos.Length];
                for (int it = 0; it < 200; it++) { var me = pos[it % pos.Length] + new Vector2(3, 3); for (int i = 0; i < pos.Length; i++) pick[i] = (pos[i] - me).sqrMagnitude; Array.Sort(pick); }
                double pickMs = sw.Elapsed.TotalMilliseconds / 200;
                lines.Add($"COST lamps {led.lamps.Count}; triangle budgets: all at LOD0 {tri0:N0}, all at LOD2 {tri2:N0} (manifest budgets until Blender measures them); materials: SF_Body (one atlas, WORLD-011 coloured exception) + {led.lamps.Select(l => l.place).Distinct().Count()} lens colours; draws per tile at most {maxDraws} (asset types + lens colours + one glow-card batch, instanced; per tile: {string.Join(", ", perTile.Select(t => $"t{t.Key} {t.n} lamps {t.types + t.lens + 1} draws"))}); choosing the nearest lights from all {pos.Length} lamps: {pickMs:0.000} ms a choice (a few a second)");
                lines.Add("SKIPPED " + string.Join(", ", reasons.OrderByDescending(r => r.Value).Select(r => $"{r.Key} {r.Value}")));
                lines.Add("COUNTS " + led.counts);
                if (write) { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, JsonUtility.ToJson(led, true)); }
            }
            catch (Exception e) { Check("KL-XX", false, "exception: " + e); }
            var text = $"{pass} passed, {fail} failed\n" + string.Join("\n", lines) + "\n";
            Directory.CreateDirectory(Path.Combine(WorldGenMap.ProjectRoot, "Build/Kesar")); File.WriteAllText(Path.Combine(WorldGenMap.ProjectRoot, ReportPath), text); Debug.Log("[KesarLights] " + text);
            return fail;
        }

        static Vector2? Cross(double[] a, double[] b)
        {
            var p = new Vector2((float)a[0], (float)a[1]); var r = new Vector2((float)(a[2] - a[0]), (float)(a[3] - a[1])); var q = new Vector2((float)b[0], (float)b[1]); var s = new Vector2((float)(b[2] - b[0]), (float)(b[3] - b[1]));
            float den = r.x * s.y - r.y * s.x; if (Mathf.Abs(den) < 1e-6f) return null; var qp = q - p; float t = (qp.x * s.y - qp.y * s.x) / den, u = (qp.x * r.y - qp.y * r.x) / den;
            return t >= -0.02f && t <= 1.02f && u >= -0.02f && u <= 1.02f ? p + r * t : (Vector2?)null;
        }
    }
}
#endif
