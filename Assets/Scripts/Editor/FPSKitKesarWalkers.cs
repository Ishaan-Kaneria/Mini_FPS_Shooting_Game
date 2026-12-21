#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using V2 = FPSKit.EditorTools.WorldGenStreets.V2;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// FP1.4 step 3's part of the Kesar build: the navigation baked without Unity reloading it halfway, then loaded tile by tile as the
    /// game loads it; and the walkers' routes (<see cref="KesarWalkGraph"/>) from the walking graph, checked on that navmesh.
    /// </summary>
    public static partial class FPSKitKesar
    {
        public static string WalkGraphPath => Folder + "/KesarWalkGraph.json";

        /// <summary>
        /// T_032_053's navmesh could vanish (2026-12-15 to 12-18, put back by G4 each time with a warning). The cause: each tile's navmesh is
        /// written to the same path every rebuild, so it keeps the same asset id; when a tile's navmesh changes and later changes back (a
        /// building swapped and restored, as VerifyKesarData does in T_032_053), Unity's asset pipeline swaps in its stored copy for that id
        /// and reloads the asset while it is in use, which takes it out of the live navigation. Holding imports until the bake and its checks
        /// are done means nothing reloads under them; any reload happens afterwards, when <see cref="SettleNavigation"/> loads every tile
        /// again as the game does. A navmesh that drops while baking now fails the rebuild instead of being put back quietly.
        /// </summary>
        static (int passed, List<string> lines, List<string> failed) BakeNavigation(Func<(int, List<string>, List<string>)> bake)
        {
            var dropped = new List<string>(); Application.LogCallback watch = (m, s, t) => { if (m.StartsWith("[WorldGenG4]") && (m.Contains("was gone once") || m.Contains("stood empty"))) dropped.Add(m); };
            Application.logMessageReceived += watch; AssetDatabase.StartAssetEditing();
            try { var r = bake(); foreach (var d in dropped) r.Item3.Add("a tile's navmesh dropped out while baking: " + d); return r; }
            finally { AssetDatabase.StopAssetEditing(); Application.logMessageReceived -= watch; }
        }

        /// <summary>Every tile's saved navmesh taken out and loaded again from its holder, with its seam links, as <see cref="WorldTileNavMesh"/>
        /// does when the tile streams in; then each must stand (navmesh found across the tile).</summary>
        static void SettleNavigation(List<string> tiles, Dictionary<string, Transform> roots)
        {
            NavMesh.RemoveAllNavMeshData(); var holders = new List<WorldTileNavMesh>(); var bad = new List<string>();
            foreach (var t in tiles) { var h = roots[t].GetComponentInChildren<WorldTileNavMesh>(true); if (!h || !h.data) { bad.Add(t + " has no navmesh"); continue; } h.Remove(); h.Add(); holders.Add(h); }
            int stand = 0;
            foreach (var h in holders)
            {   // 16 x 16 points over the area this navmesh was baked for, each must find navmesh inside that area
                var d = h.data; var rot = d.rotation; var b = d.sourceBounds; int hit = 0;
                for (int i = 0; i < 16; i++) for (int j = 0; j < 16; j++)
                {
                    var local = new Vector3(b.min.x + b.size.x * (i + 0.5f) / 16f, b.center.y, b.min.z + b.size.z * (j + 0.5f) / 16f); var at = d.position + rot * local;
                    if (NavMesh.SamplePosition(at, out var q, b.extents.y + 6f, NavMesh.AllAreas)) { var back = Quaternion.Inverse(rot) * (q.position - d.position); if (back.x >= b.min.x - 0.5f && back.x <= b.max.x + 0.5f && back.z >= b.min.z - 0.5f && back.z <= b.max.z + 0.5f) hit++; }
                }
                if (hit >= 64) stand++; else bad.Add($"{h.gameObject.scene.name} stands on {hit} of 256 points (baked area {b.size.x:0} x {b.size.z:0} m at {d.position + rot * b.center})");
            }
            Say($"navigation loaded again tile by tile, as the game loads it: {stand} of {tiles.Count} tiles stand{(bad.Count > 0 ? "; " + string.Join("; ", bad) : "")}");
            foreach (var b in bad) Problem("navigation: " + b);
        }

        /// <summary>
        /// The walkers' routes: pavements, zebra crossings and the lanes without a pavement; never entrance links (into buildings) or ghat
        /// steps. Each metre of a link gets the band a walker may use: on the navmesh, on a pavement piece with kerb_m to spare (footways),
        /// and door_clear_m from every entrance. A link with no room anywhere along it is left out, and joined pieces under 60 m are left out
        /// (nothing unreachable). Written to <see cref="WalkGraphPath"/>, read by <see cref="KesarPeople"/>. Needs the navmesh loaded.
        /// </summary>
        static void WalkGraph(WorldGenStreets.Network n, IEnumerable<(double x, double y, double z)> entrances, double ax, double az)
        {
            var gr = n.Graph; var ppl = WorldSettings.People; float door = ppl.door_clear_m, kerb = ppl.kerb_m;
            bool In(double x, double z) => x > ax + 0.5 && x < ax + AreaM - 0.5 && z > az + 0.5 && z < az + AreaM - 0.5;
            var nodes = gr.pedNodes.Where(q => In(q.x, q.z)).ToDictionary(q => q.id);
            var zebra = new HashSet<string>(gr.crossings.Where(c => c.kind.StartsWith("zebra")).Select(c => c.id));
            // the bazaar streets (pedestrian priority in the road data): their pavements and shared surface are busy places
            var bazaarIds = new HashSet<string>(n.Streets.Where(s => s.src.pedestrianPriority || (WorldSettings.People.busy_street?.also?.Contains(s.src.id) ?? false)).Select(s => s.src.id));
            bool Bazaar(string refId) => !string.IsNullOrEmpty(refId) && refId.Split('@', ':').Any(bazaarIds.Contains);

            // the doors: every entrance node of the graph and every placed building's entrance
            var doors = new List<Vector3>(); void Door(double x, double y, double z) { var p = new Vector3((float)x, (float)y, (float)z); if (!doors.Any(d => (d - p).sqrMagnitude < 0.09f)) doors.Add(p); }
            foreach (var q in nodes.Values.Where(q => q.kind == "entrance")) Door(q.x, q.y, q.z); foreach (var e in entrances) Door(e.x, e.y, e.z);
            var doorGrid = doors.Select((d, i) => (d, i)).GroupBy(x => (Mathf.FloorToInt(x.d.x / 4f), Mathf.FloorToInt(x.d.z / 4f))).ToDictionary(g => g.Key, g => g.Select(x => x.d).ToList());
            bool DoorClear(Vector3 p) { int cx = Mathf.FloorToInt(p.x / 4f), cz = Mathf.FloorToInt(p.z / 4f); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (doorGrid.TryGetValue((cx + i, cz + j), out var l)) foreach (var d in l) { float dx = d.x - p.x, dz = d.z - p.z; if (dx * dx + dz * dz < door * door) return false; } return true; }

            // the pavement pieces (footways, corners, ramps, the bridge's footway)
            var pave = n.Pieces.Where(pc => pc.kind == "pavement" || pc.kind == "bridge" && pc.sub == "footway").ToList(); var paveGrid = new Dictionary<(int, int), List<WorldGenStreets.Piece>>();
            foreach (var pc in pave) for (int i = (int)Math.Floor(pc.x0 / 8); i <= (int)Math.Floor(pc.x1 / 8); i++) for (int j = (int)Math.Floor(pc.z0 / 8); j <= (int)Math.Floor(pc.z1 / 8); j++) { if (!paveGrid.TryGetValue((i, j), out var l)) paveGrid[(i, j)] = l = new List<WorldGenStreets.Piece>(); l.Add(pc); }
            bool OnPave(Vector3 p) { if (!paveGrid.TryGetValue(((int)Math.Floor(p.x / 8), (int)Math.Floor(p.z / 8)), out var l)) return false; var v = new V2(p.x, p.z); foreach (var pc in l) if (p.x >= pc.x0 && p.x <= pc.x1 && p.z >= pc.z0 && p.z <= pc.z1 && WorldGenStreets.Inside(pc.poly, v)) return true; return false; }
            bool Nav(Vector3 p) => NavMesh.SamplePosition(p, out var h, 0.6f, NavMesh.AllAreas) && new Vector2(h.position.x - p.x, h.position.z - p.z).sqrMagnitude < 0.12f * 0.12f && Mathf.Abs(h.position.y - p.y) < 0.6f;

            var links = new List<(string a, string b, byte kind, float len, float[] lo, float[] hi, bool bazaar)>(); var why = new Dictionary<string, int>();
            void Left(string reason) { why.TryGetValue(reason, out int c); why[reason] = c + 1; }
            foreach (var l in gr.pedLinks)
            {
                if (!nodes.TryGetValue(l.a, out var na) || !nodes.TryGetValue(l.b, out var nb)) continue;
                byte kind; float half;
                switch (l.kind)
                {
                    case "footway": case "bridge-footway": kind = KesarWalkGraph.Footway; half = l.widthM / 2f; break;
                    case "crossing": if (!zebra.Contains(l.refId)) { Left("a crossing that is not a zebra"); continue; } kind = KesarWalkGraph.Zebra; half = l.widthM / 2f - 0.3f; break;
                    case "shared": case "gali": case "passage": case "plaza": case "promenade": case "open-ground": kind = KesarWalkGraph.Lane; half = l.widthM / 2f - kerb; break;
                    default: Left(l.kind + " link (not walked by passers-by)"); continue;
                }
                var A = new Vector3((float)na.x, (float)na.y, (float)na.z); var Bp = new Vector3((float)nb.x, (float)nb.y, (float)nb.z); var flat = Bp - A; flat.y = 0; float len = flat.magnitude; if (len < 0.05f) { Left("a link of no length"); continue; }
                var dir = flat / len; var perp = new Vector3(-dir.z, 0, dir.x); int bands = Mathf.CeilToInt(len) + 1; var lo = new float[bands]; var hi = new float[bands]; bool ok = true; string fail = null;
                half = Mathf.Min(half, 6f);
                for (int i = 0; i < bands && ok; i++)
                {
                    float t = Mathf.Min(i, len); var P = Vector3.Lerp(A, Bp, t / len); int steps = Mathf.Max(0, Mathf.FloorToInt(half / 0.1f)); var good = new bool[2 * steps + 1];
                    for (int k = -steps; k <= steps; k++)
                    {
                        var q = P + perp * (k * 0.1f); bool g = Nav(q); if (!g) { fail ??= "off the navmesh"; }
                        else if (kind == KesarWalkGraph.Footway && !(OnPave(q - perp * kerb) && OnPave(q + perp * kerb) && OnPave(q))) { g = false; fail ??= "off the pavement"; }
                        else if (!DoorClear(q)) { g = false; fail ??= "within a door's clearance"; }
                        good[k + steps] = g;
                    }
                    // the run of good offsets nearest the line
                    int best = -1; for (int r = 0; r <= steps && best < 0; r++) { if (good[steps + r]) best = steps + r; else if (good[steps - r]) best = steps - r; }
                    if (best < 0) { ok = false; break; }
                    int a0 = best, a1 = best; while (a0 > 0 && good[a0 - 1]) a0--; while (a1 < good.Length - 1 && good[a1 + 1]) a1++;
                    lo[i] = (a0 - steps) * 0.1f; hi[i] = (a1 - steps) * 0.1f;
                }
                if (!ok) { Left("no room anywhere across it at some point (" + (fail ?? "?") + ")"); continue; }
                links.Add((l.a, l.b, kind, len, lo, hi, Bazaar(l.refId)));
            }

            // every joined piece of at least 60 m: a pavement block bounded by roads without a zebra is a real place, walked on its own (a walker
            // never crosses there); shorter scraps are left out
            var adj = new Dictionary<string, List<int>>(); for (int i = 0; i < links.Count; i++) foreach (var e in new[] { links[i].a, links[i].b }) { if (!adj.TryGetValue(e, out var li)) adj[e] = li = new List<int>(); li.Add(i); }
            var comp = new Dictionary<string, int>(); int nc = 0; var size = new List<float>();
            foreach (var start in adj.Keys) { if (comp.ContainsKey(start)) continue; float s = 0; var st = new Stack<string>(); st.Push(start); comp[start] = nc; while (st.Count > 0) { var x = st.Pop(); foreach (var li in adj[x]) { var o = links[li].a == x ? links[li].b : links[li].a; if (comp.ContainsKey(o)) continue; comp[o] = nc; st.Push(o); } } size.Add(0); nc++; }
            for (int i = 0; i < links.Count; i++) size[comp[links[i].a]] += links[i].len;
            bool Kept(int c) => size[c] >= 60f; int kept = Enumerable.Range(0, nc).Count(Kept); float mainM = size.Count == 0 ? 0 : size.Max(); int strayLinks = links.Count(x => !Kept(comp[x.a])); float strayM = links.Where(x => !Kept(comp[x.a])).Sum(x => x.len);

            var g2 = new KesarWalkGraph { doorClearM = door, kerbM = kerb, doors = doors.ToArray() }; var index = new Dictionary<string, int>(); var nl = new List<KesarWalkGraph.Link>(); var los = new List<float>(); var his = new List<float>(); var pts = new List<Vector3>();
            int Node(string id) { if (index.TryGetValue(id, out int i)) return i; var q = nodes[id]; index[id] = pts.Count; pts.Add(new Vector3((float)q.x, (float)q.y, (float)q.z)); return pts.Count - 1; }
            foreach (var x in links.Where(x => Kept(comp[x.a]))) { nl.Add(new KesarWalkGraph.Link { a = Node(x.a), b = Node(x.b), kind = x.kind, length = x.len, band = los.Count, bands = x.lo.Length, bazaar = x.bazaar }); los.AddRange(x.lo); his.AddRange(x.hi); }
            g2.nodes = pts.ToArray(); g2.links = nl.ToArray(); g2.lo = los.ToArray(); g2.hi = his.ToArray();
            float Km(byte k) => nl.Where(x => x.kind == k).Sum(x => x.length) / 1000f;
            g2.summary = $"{nl.Count} links, {pts.Count} nodes, {doors.Count} doors: footways {Km(0):F1} km, zebra crossings {nl.Count(x => x.kind == 1)} ({Km(1) * 1000:F0} m), lanes without a pavement {Km(2):F1} km; " +
                         $"left out {string.Join(", ", why.OrderByDescending(x => x.Value).Select(x => $"{x.Value} {x.Key}"))}; {kept} joined pieces kept (the largest {mainM:F0} m; each a block of pavement walked on its own), {strayLinks} links ({strayM:F0} m) in {nc - kept} scraps under 60 m left out";
            File.WriteAllText(Path.Combine(Root, WalkGraphPath), JsonUtility.ToJson(g2)); AssetDatabase.ImportAsset(WalkGraphPath, ImportAssetOptions.ForceSynchronousImport);
            g2.summary += $"; bazaar links {nl.Count(x => x.bazaar)} ({nl.Where(x => x.bazaar).Sum(x => x.length) / 1000f:F2} km, from {bazaarIds.Count} bazaar streets)";
            Say("walkers' routes: " + g2.summary);
            if (nl.Count < 500 || g2.links.All(x => x.kind != KesarWalkGraph.Zebra)) Problem("walkers' routes: too few links or no zebra crossing: " + g2.summary);
        }
    }
}
#endif
