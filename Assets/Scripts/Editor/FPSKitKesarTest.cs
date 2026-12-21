#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using B = FPSKit.EditorTools.FPSKitFp1Buildings;
using P = FPSKit.EditorTools.WorldGenPlacements;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// The Kesar scene checked. <see cref="VerifyData"/>: two rebuilds agree, a change to one building survives a rebuild and touches
    /// nothing else, a misfit is refused, and a stand-in becomes a finished building with no scene changed.
    /// <see cref="VerifyWalk"/> plays it: every named place and every tile edge both ways on foot, every door of every open building,
    /// memory after unloading, and that none of the game's own saves were touched.
    /// </summary>
    public static class FPSKitKesarTest
    {
        static readonly List<string> _lines = new List<string>(); static int _failed;
        static void Check(string id, string what, bool ok, string detail) { if (!ok) _failed++; string s = $"{(ok ? "PASS" : "FAIL")} {id} {what} ({detail})"; _lines.Add(s); if (ok) Debug.Log("[Kesar] " + s); else Debug.LogError("[Kesar] " + s); }
        static int Done(string file) { Directory.CreateDirectory(FPSKitKesar.ReportDir); File.WriteAllLines(Path.Combine(FPSKitKesar.ReportDir, file), _lines); Debug.Log($"[Kesar] {_lines.Count - _failed} passed, {_failed} failed"); return _failed == 0 ? 0 : 1; }
        static string FullPath(string p) => Path.Combine(WorldGenMap.ProjectRoot, p);
        static string[] Lines() => File.ReadAllLines(Path.Combine(FPSKitKesar.ReportDir, "kesar-placements.txt"));
        static string[] SceneFiles() => Directory.GetFiles(FullPath(FPSKitKesar.TileFolder), FPSKitKesar.TileScene("T_*") + ".unity").Append(FullPath(FPSKitKesar.MainScene)).OrderBy(f => f, StringComparer.Ordinal).ToArray();
        static string SceneHash() => string.Join(" ", SceneFiles().Select(f => WorldGen.Sha(File.ReadAllBytes(f)).Substring(0, 12)));

        public static int VerifyData()
        {
            _lines.Clear(); _failed = 0; string file = FullPath(FPSKitKesar.ChangesFile), kept = File.Exists(file) ? File.ReadAllText(file) : null;
            try
            {
                Check("KS-01", "One command builds the scene: the main scene and nine tiles", FPSKitKesar.Rebuild() == 0 && SceneFiles().Length == 10, $"{SceneFiles().Length} scenes"); var first = Lines();
                Check("KS-02", "A second rebuild gives the same placements and ids", FPSKitKesar.Rebuild() == 0 && Lines().SequenceEqual(first), $"{first.Length} placements and trees, hash {File.ReadAllText(Path.Combine(FPSKitKesar.ReportDir, "kesar-placements.hash"))}");
                var map = WorldGenMap.Load(); var ids = new HashSet<string>(map.slots.Select(s => s.id)); var got = first.Select(l => l.Split('|')[0]).ToList(); var slots = got.Where(g => g.StartsWith("SLT-")).ToList();
                Check("KS-03", "Every placement is one of the frozen map's slots, once (WORLD-006)", slots.Count == slots.Distinct().Count() && slots.All(ids.Contains) && slots.Count == 1042, $"{slots.Count} slots, {got.Count - slots.Count} trees");
                var dump = Path.Combine(WorldGenMap.ProjectRoot, "Build/WorldGen/g3b/g3b-placements.json"); if (File.Exists(dump)) { var d = JsonUtility.FromJson<Dump>(File.ReadAllText(dump)).placements.ToDictionary(p => p.id); int off = first.Select(l => l.Split('|')).Count(l => d.TryGetValue(l[0], out var p) && !p.placeholder && !p.modelPending && l[3] != $"{(float)p.x:F3} {(float)p.baseY:F3} {(float)p.z:F3}"); Check("KS-04", "Every building stands where the checked placements (G3b) put it", off == 0, $"{off} elsewhere"); }

                // ---- a change to one building
                var cs = P.LoadContracts(); string[] Row(string key) => first.Select(l => l.Split('|')).First(l => l[0].StartsWith("SLT-") && l[1] == key); var home = Row("B_teacher"); var shop = Row("D_chai-a"); string to = FPSKitKesar.Misfit(cs, "design.D.chai-a", "design.D.chai-b") == null ? "design.D.chai-b" : null;
                var ch = FPSKitKesar.LoadChanges(); ch.changes.RemoveAll(c => c.id == home[0] || c.id == shop[0]); ch.changes.Add(new FPSKitKesar.Change { id = home[0], tint = "#E8C890", note = "check" }); ch.changes.Add(new FPSKitKesar.Change { id = shop[0], design = to ?? "", closed = "yes", note = "check" }); FPSKitKesar.SaveChanges(ch);
                int r1 = FPSKitKesar.Rebuild(); var changed = Lines(); var diff = changed.Except(first).ToList(); string want = to == null ? "D_chai-a" : "D_chai-b"; int r2 = FPSKitKesar.Rebuild(); var still = Lines();
                Check("KS-05", "A change to one building, kept by placement id, is there after a rebuild and after another; nothing else moved", r1 == 0 && r2 == 0 && diff.Count == 2 && diff.Any(l => l.StartsWith(home[0]) && l.Contains("#E8C890")) && diff.Any(l => l.StartsWith(shop[0] + "|" + want) && l.Contains("|closed")) && still.SequenceEqual(changed), string.Join("; ", diff));
                Check("KS-06", "A type that does not fit the plot is refused with the reason", FPSKitKesar.Misfit(cs, "design.B.teacher", "design.station.crime-data") != null && FPSKitKesar.Misfit(cs, "design.D.chai-a", "design.nothing") != null, FPSKitKesar.Misfit(cs, "design.B.teacher", "design.station.crime-data"));
                if (kept != null) File.WriteAllText(file, kept); else File.Delete(file); int r3 = FPSKitKesar.Rebuild();
                Check("KS-07", "With the change taken back the scene is as before", r3 == 0 && Lines().SequenceEqual(first), $"{first.Length} lines");

                // ---- a stand-in becomes a finished building (any other type's parts serve for the proof)
                string before = SceneHash(), path = FPSKitKesar.DesignFolder + "/B_teacher.asset"; var kd = AssetDatabase.LoadAssetAtPath<KesarDesign>(path); var other = AssetDatabase.LoadAssetAtPath<KesarDesign>(FPSKitKesar.DesignFolder + "/D_chai-a.asset"); int was = kd.near.vertexCount; string nearPath = AssetDatabase.GetAssetPath(kd.near); var backup = UnityEngine.Object.Instantiate(kd.near); backup.hideFlags = HideFlags.HideAndDontSave; string made = kd.madeFrom; var ownFull = kd.full; kd.madeFrom = "";   // whatever stops this check, the next rebuild makes the type again
                EditorUtility.CopySerialized(other.near, kd.near); kd.near.name = "near"; kd.full = other.full; EditorUtility.SetDirty(kd.near); EditorUtility.SetDirty(kd); AssetDatabase.SaveAssets(); var tile = first.Select(l => l.Split('|')).First(l => l[1] == "B_teacher")[2]; EditorSceneManager.OpenScene(FPSKitKesar.TilePath(tile), OpenSceneMode.Single);
                var copies = UnityEngine.Object.FindObjectsByType<KesarBuilding>(FindObjectsSortMode.None); var swapped = copies.Where(b => b.design == kd).ToList(); bool shows = swapped.Count > 0 && swapped.All(b => b.GetComponent<MeshFilter>().sharedMesh.vertexCount == other.near.vertexCount && b.design.full == other.full); bool rest = copies.Where(b => b.design != kd).All(b => b.GetComponent<MeshFilter>().sharedMesh);
                Check("KS-08", "A stand-in replaced by a finished building shows on every copy; no scene file changed and the other buildings are untouched", shows && rest && SceneHash() == before && was != other.near.vertexCount, $"{swapped.Count} copies in {tile} changed, {copies.Length - swapped.Count} others; scene files the same: {SceneHash() == before}");
                EditorUtility.CopySerialized(backup, kd.near); kd.near.hideFlags = HideFlags.None; kd.near.name = "near"; kd.full = ownFull; kd.madeFrom = made; EditorUtility.SetDirty(kd.near); EditorUtility.SetDirty(kd); AssetDatabase.SaveAssets(); UnityEngine.Object.DestroyImmediate(backup);
                if (FPSKitKesar.New) TrialData(first, cs);
            }
            catch (Exception e) { Check("KS-RUN", "ran to the end", false, e.ToString()); }
            finally { if (kept != null) File.WriteAllText(file, kept); }
            return Done("kesar-data.txt");
        }
        /// <summary>Against the scene before the 22 new buildings: the same placements in the same places with every door and store of the contracts, and colours that come from the ids.</summary>
        static void TrialData(string[] first, P.Contracts cs)
        {
            string Base(string key) { int i = key.IndexOf("_no-"); if (i > 0) key = key.Substring(0, i); return key.Replace("_shut", "").Replace("_open", ""); }
            string now = Path.Combine(WorldGenMap.ProjectRoot, "Tools/kesar-placements-2026-12-16.txt"); string Same(string l) { var a = l.Split('|'); return a.Length < 4 ? l : $"{a[0]}|{Base(a[1])}|{a[2]}|{a[3]}|{(a.Length > 6 ? a[4] : "")}"; }
            var mine = first.Select(Same).ToList(); var his = File.ReadAllLines(now).Select(Same).ToList(); Check("KS-09", "The scene has exactly the placements it had before the 22 new buildings: same ids, types, tiles, places and turns", mine.SequenceEqual(his), $"{mine.Count} and {his.Count}, {mine.Except(his).Count()} differ {string.Join("; ", mine.Except(his).Take(3))}");
            var lost = new List<string>(); int parts = 0, copies = 0; var designs = first.Select(l => l.Split('|')).Where(a => a.Length > 6).GroupBy(a => a[1]).ToList();
            foreach (var g in designs) { var kd = AssetDatabase.LoadAssetAtPath<KesarDesign>($"{FPSKitKesar.DesignFolder}/{g.Key}.asset"); var names = kd.full.GetComponentsInChildren<InspectionDoor>(true).Select(d => d.name).ToList(); if (names.Count != names.Distinct().Count()) lost.Add(g.Key + ": a name twice"); var want = cs.ByDesign[kd.design]; parts += names.Count; copies += g.Count() * names.Count; foreach (var n in want.doors.Concat(want.storage).Distinct().Except(names)) if (!(kd.without.Length > 0 && n.ToLowerInvariant().Contains("mumty"))) lost.Add($"{g.Key}: {n}"); }
            Check("KS-10", "Every door, cupboard and store named in a design's contract is in its new version under the same name, once", lost.Count == 0, $"{designs.Count} types, {parts} parts, {copies} over all copies; missing {lost.Count}: {string.Join("; ", lost.Take(8))}");
            var kb = UnityEngine.Object.FindObjectsByType<KesarBuilding>(FindObjectsSortMode.None); var off = kb.Where(b => b.paint != 0 && b.paint != KesarPaint.Choose(b.id)).ToList(); Check("KS-11", "A copy's colours are the ones its permanent id gives", kb.Length > 0 && off.Count == 0 && kb.Count(b => b.paint != 0) > 0, $"{kb.Count(b => b.paint != 0)} of {kb.Length} copies painted in the open tile, {off.Count} wrong");
        }
        [Serializable] class Dump { public List<P.Placement> placements = new List<P.Placement>(); }

        // ================================================================== on foot

        static IEnumerator _run; static double _t0; static float _capture; static List<(string name, List<Vector3> way)> _routes; static string _savesBefore; static readonly List<string> _errors = new List<string>();

        public static void VerifyWalk()
        {
            _lines.Clear(); _failed = 0; _errors.Clear();
            try
            {
                _routes = PlanRoutes(); _savesBefore = Saves(); EditorSceneManager.OpenScene(FPSKitKesar.MainScene, OpenSceneMode.Single); FPSKitPlayMode.SuspendStartScene(); Application.logMessageReceived += OnLog;
                _run = Walk(); _t0 = EditorApplication.timeSinceStartup; EditorApplication.update += Tick;
            }
            catch (Exception e) { Debug.LogError("[Kesar] FAIL walk could not start: " + e); EditorApplication.Exit(1); }
        }

        static void OnLog(string m, string s, LogType t) { if ((t == LogType.Error || t == LogType.Exception || t == LogType.Assert) && !m.StartsWith("[Kesar]") && !FPSKitPlayMode.IsEditorNoise(m)) _errors.Add(m); }
        static string Saves() { string dir = Application.persistentDataPath; return string.Join("|", (Directory.Exists(dir) ? Directory.GetFiles(dir, "*.json*", SearchOption.TopDirectoryOnly) : new string[0]).OrderBy(f => f, StringComparer.Ordinal).Select(f => Path.GetFileName(f) + WorldGen.Sha(File.ReadAllBytes(f)))) + "|coins " + Wallet.Balance; }

        static void Tick()
        {
            try { if (EditorApplication.timeSinceStartup - _t0 > 6600) throw new Exception("longer than 110 minutes"); if (_run.MoveNext()) return; }
            catch (Exception e) { Check("KW-RUN", "ran to the end", false, e.ToString()); }
            EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog; if (_capture >= 0) Time.captureDeltaTime = 0; Check("KW-09", "No errors in the console while playing", _errors.Count == 0, $"{_errors.Count}: {string.Join(" / ", _errors.Distinct().Take(6))}");
            Check("KW-10", "The game's own save, settings and coins were not touched", Saves() == _savesBefore, Saves().Split('|').Last()); int code = Done("kesar-walk.txt"); EditorApplication.Exit(code);
        }

        /// <summary>Walking-graph routes: home, stepwell, bazaar, police station, home; then each inner tile edge crossed both ways.</summary>
        static List<(string, List<Vector3>)> PlanRoutes()
        {
            var map = WorldGenMap.Load(); var cells = WorldGen.NeighbourhoodArea(map, 0); var n = WorldGenStreets.For(new WorldGen.Context(map, cells, WorldGenTerrain.Source.LoadDefault())); double ax = map.neighbourhood.x, az = map.neighbourhood.z;
            var nodes = n.Graph.pedNodes.Where(q => q.x > ax + 4 && q.x < ax + 764 && q.z > az + 4 && q.z < az + 764).ToDictionary(q => q.id); var adj = new Dictionary<string, List<(string to, float len)>>(); void Add(string a, string b, float l) { if (!adj.TryGetValue(a, out var x)) adj[a] = x = new List<(string, float)>(); x.Add((b, l)); }
            foreach (var l in n.Graph.pedLinks) if (nodes.ContainsKey(l.a) && nodes.ContainsKey(l.b) && nodes[l.a].kind != "ghat-bottom" && nodes[l.b].kind != "ghat-bottom") { Add(l.a, l.b, l.lengthM); Add(l.b, l.a, l.lengthM); }
            Vector3 V(string id) { var q = nodes[id]; return new Vector3((float)q.x, (float)q.y, (float)q.z); }
            List<string> Way(string from, string to)
            {
                var dist = new Dictionary<string, float> { [from] = 0 }; var prev = new Dictionary<string, string>(); var open = new SortedSet<(float, string)> { (0, from) };
                while (open.Count > 0) { var (d, at) = open.Min; open.Remove(open.Min); if (at == to) break; foreach (var (b, l) in adj[at]) { float e = d + l; if (dist.TryGetValue(b, out var o) && o <= e) continue; open.Remove((o, b)); dist[b] = e; prev[b] = at; open.Add((e, b)); } }
                if (!dist.ContainsKey(to)) return null; var w = new List<string> { to }; while (w[w.Count - 1] != from) w.Add(prev[w[w.Count - 1]]); w.Reverse(); return w;
            }
            string At(string slot) { var s = map.slots.First(x => x.id == slot); return nodes.Values.Where(q => adj.ContainsKey(q.id) && q.kind != "entrance").OrderBy(q => (q.x - s.entrances[0]) * (q.x - s.entrances[0]) + (q.z - s.entrances[1]) * (q.z - s.entrances[1])).First().id; }
            var named = new[] { ("home", At("SLT-000003")), ("stepwell", At("SLT-000004")), ("bazaar", At("SLT-000002")), ("police station", At("SLT-000001")), ("home", At("SLT-000003")) }; var res = new List<(string, List<Vector3>)>();
            for (int i = 0; i + 1 < named.Length; i++) { var w = Way(named[i].Item2, named[i + 1].Item2) ?? throw new Exception($"no way from {named[i].Item1} to {named[i + 1].Item1}"); res.Add(($"{named[i].Item1} to {named[i + 1].Item1}", w.Select(V).ToList())); }
            string cur = named[0].Item2; int T(double v, double o) => (int)Math.Floor((v - o) / 256);
            for (int e = 0; e < 12; e++)
            {
                bool east = e < 6; int a = e % 6 / 3 * 1, b = e % 3; // a: 0 or 1 (the edge between a and a+1), b: 0..2 along it
                var l = n.Graph.pedLinks.Where(k => nodes.ContainsKey(k.a) && nodes.ContainsKey(k.b) && k.kind != "entrance").Select(k => (k, p: nodes[k.a], q: nodes[k.b])).Where(x => east ? T(x.p.z, az) == b && T(x.q.z, az) == b && Math.Min(T(x.p.x, ax), T(x.q.x, ax)) == a && Math.Max(T(x.p.x, ax), T(x.q.x, ax)) == a + 1 : T(x.p.x, ax) == b && T(x.q.x, ax) == b && Math.Min(T(x.p.z, az), T(x.q.z, az)) == a && Math.Max(T(x.p.z, az), T(x.q.z, az)) == a + 1)
                    .Select(x => (x.k, way: Way(cur, x.k.a))).Where(x => x.way != null).OrderBy(x => x.way.Count).FirstOrDefault(); string name = $"edge {(east ? "west-east" : "south-north")} {a + 1}/{b + 1}"; if (l.k == null) { Debug.Log("[Kesar] no walking route crosses " + name); continue; }
                var w = l.way.Select(V).ToList(); w.Add(V(l.k.b)); w.Add(V(l.k.a)); w.Add(V(l.k.b)); res.Add((name, w)); cur = l.k.b;
            }
            return res;
        }

        /// <summary>Only the climbs to the roofs (VerifyKesarRoofs): the other checks of this run say nothing then.</summary>
        public static bool StopsOnly; static readonly List<string> Stops = new List<string>();
        public static bool RoofsOnly; static int _aside, _shutOnWay; static float _fall; static readonly List<string> _holes = new List<string>();
        /// <summary>One step of the test walker: along, and down as the player falls, so it goes down steps and slopes too.</summary>
        static void Step(CharacterController cc, Vector3 along) { _fall = cc.isGrounded ? 2f : Mathf.Min(_fall + 24f / 60f, 20f); cc.Move(along + Vector3.down * _fall / 60f); }
        static int _frames, _noGround, _double, _stuck; static float _metres; static readonly HashSet<string> _crossed = new HashSet<string>(); static string _lastTile;
        static void Watch(PlayerMotor m)
        {
            _frames++; var s = WorldStreamer.Instance; if (!s.Holding && !Physics.Raycast(m.transform.position + Vector3.up * 0.6f, Vector3.down, 2.2f, ~(1 << m.gameObject.layer), QueryTriggerInteraction.Ignore)) { _noGround++; if (_holes.Count < 8 && _noGround % 60 == 1) _holes.Add(WorldStreamer.ToTrue(m.transform.position).ToString("F1")); }
            var seen = new HashSet<string>(); for (int i = 0; i < SceneManager.sceneCount; i++) if (!seen.Add(SceneManager.GetSceneAt(i).name)) _double++;
            var t = WorldStreamer.ToTrue(m.transform.position); foreach (var x in s.tiles) if (x.Contains(t)) { if (_lastTile != null && _lastTile != x.scene) _crossed.Add(_lastTile.Replace(FPSKitKesar.TileScene(""), "") + ">" + x.scene.Replace(FPSKitKesar.TileScene(""), "")); _lastTile = x.scene; }
        }

        static IEnumerator Go(PlayerMotor m, CharacterController cc, Vector3 goalTrue, float speed, Action<bool> done)
        {
            var path = new NavMeshPath(); var goal = WorldStreamer.ToLocal(goalTrue); bool ok = NavMesh.SamplePosition(m.transform.position, out var a, 1.2f, NavMesh.AllAreas) && NavMesh.SamplePosition(goal, out var b, 1.2f, NavMesh.AllAreas) && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
            var pts = ok ? path.corners : new[] { goal }; float idle = 0, was41 = 0;
            foreach (var p in pts)
                for (int f = 0; f < 4000; f++)
                {
                    var d = p - m.transform.position; d.y = 0; if (d.magnitude < 0.15f) break; var was = m.transform.position; Step(cc, Vector3.ClampMagnitude(d.normalized * speed / 60f, d.magnitude)); yield return null; Watch(m);
                    float moved = Vector3.ProjectOnPlane(m.transform.position - was, Vector3.up).magnitude; _metres += moved; idle = moved < speed / 60f * 0.15f ? idle + 1 : 0; if (idle > 40)
                    {
                        if (!StopsOnly) { done(false); yield break; }
                        // measuring only (-kesarStops): who or what is in the way, and how long until the player is past, still pushing straight on
                        if (idle == 41) { var me = m.transform.position; var near = KesarPeople.Instance ? KesarPeople.Instance.Walkers.Where(w => w.body && (w.local - me).magnitude < 1.2f).Select(w => $"citizen {Vector3.ProjectOnPlane(w.local - me, Vector3.up).magnitude:F2} m, bearing {Vector3.SignedAngle(d, Vector3.ProjectOnPlane(w.local - me, Vector3.up), Vector3.up):F0}: {w.Trace}") : new string[0]; var solid = Physics.OverlapCapsule(me + Vector3.up * 0.4f, me + Vector3.up * 1.5f, 0.36f, ~0, QueryTriggerInteraction.Ignore).Where(c => !c.GetComponentInParent<PlayerMotor>()).Select(c => c.name); Stops.Add($"at {WorldStreamer.ToTrue(me).ToString("F1")}: touches {string.Join(", ", solid)}; {string.Join(" / ", near)}"); }
                        if (idle > 900) { Stops[Stops.Count - 1] += "; NEVER free in 15 s"; done(false); yield break; }
                    }
                    else if (was41 > 40) Stops[Stops.Count - 1] += $"; free after {was41 / 60f:F1} s"; was41 = idle;
                }
            var e = goal - m.transform.position; e.y = 0; done(e.magnitude < 1f);
        }

        /// <summary>Along the plan's own walk to the roof, with the player's body (1.8 m tall, 0.3 m round) and every door open. done: null = there, "-" = this design has no such walk, else why not.</summary>
        static IEnumerator ToRoof(KesarBuilding b, CharacterController cc, PlayerMotor m, bool shut, Action<string> done)
        {
            var doc = StreetSetScene.Read(FPSKitFp1Buildings.PlanOf(b.design.design)); var r = doc.routes.FirstOrDefault(x => x.label.Contains("roof")); if (r == null) { done("-"); yield break; } var pts = r.points.Select(p => b.transform.TransformPoint(new Vector3(-p.x, p.z, -p.y))).ToList(); float top = doc.levels.Max(l => l.z); int last = Array.FindLastIndex(r.points, p => Mathf.Abs(p.z - top) < 0.1f); if (last < 0) { done("the plan's walk never gets to the roof"); yield break; }
            int from = shut ? Array.FindIndex(r.points, p => p.y > 2.4f) : 0; m.Teleport(pts[from] + Vector3.up * 0.1f, 0); Physics.SyncTransforms(); _fall = 0; yield return null;
            int nudges = 0; for (int i = from + 1; i <= last; i++)
            {
                float idle = 0; for (int f = 0; ; f++)
                {
                    var d = pts[i] - m.transform.position; d.y = 0; if (d.magnitude < 0.16f) break;
                    // as people do, keep off a wall that is close when there is room on the other side: the plan's line runs along some walls at 31 cm
                    var dir = d.normalized; var right = Vector3.Cross(Vector3.up, dir); float Room(Vector3 to) => Physics.SphereCast(m.transform.position + Vector3.up * 0.95f, 0.1f, to, out var wall, 0.8f, ~(1 << m.gameObject.layer), QueryTriggerInteraction.Ignore) ? wall.distance + 0.1f : 0.9f; float rr = Room(right), rl = Room(-right), off = Mathf.Min(rr, rl) < 0.45f ? Mathf.Clamp((rr - rl) / 2, -0.25f, 0.25f) : 0; var past = Vector3.Dot(pts[i] - pts[i - 1], d); if (d.magnitude < 0.5f && (past <= 0 || Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(pts[i] - pts[i - 1], Vector3.up).normalized))) > d.magnitude * 0.9f)) break; if (d.magnitude > 0.5f) d = (dir + right * off * 2f).normalized * d.magnitude; var was = m.transform.position; Step(cc, Vector3.ClampMagnitude(d.normalized * 3.5f / 60f, d.magnitude)); yield return null; idle = Vector3.ProjectOnPlane(m.transform.position - was, Vector3.up).magnitude < 0.008f ? idle + 1 : 0;
                    // an open leaf across the way: a player shuts it and goes on
                    if (idle > 20) { var leaf = Physics.OverlapCapsule(m.transform.position + Vector3.up * 0.3f, m.transform.position + Vector3.up * 1.5f, 0.36f, ~(1 << m.gameObject.layer), QueryTriggerInteraction.Ignore).Select(c => c.GetComponentInParent<InspectionDoor>()).FirstOrDefault(x => x && x.IsOpen && !x.locked); if (leaf) { leaf.CloseNow(); Physics.SyncTransforms(); _shutOnWay++; idle = 0; continue; } }
                    if (idle > 40 && nudges < 8 && d.magnitude >= 0.45f)
                    {
                        // the plan's line runs 2 cm off a wall's corner in places: a person moves over a little and goes on, so does this one (counted)
                        var aside = Vector3.Cross(Vector3.up, d.normalized) * (nudges % 2 == 0 ? 1 : -1); nudges++; _aside++; for (int k = 0; k < 14; k++) { Step(cc, aside * 0.02f); yield return null; } idle = 0;
                        for (int k = 0; k < 20; k++) { Step(cc, d.normalized * 3.5f / 60f); yield return null; } continue;
                    }
                    if (idle > 40 || f > 900) { if (d.magnitude < 0.45f) break; var at = b.transform.InverseTransformPoint(m.transform.position); var h = Physics.CapsuleCastAll(m.transform.position + Vector3.up * 0.4f, m.transform.position + Vector3.up * 1.5f, 0.28f, d.normalized, 0.6f, ~(1 << m.gameObject.layer), QueryTriggerInteraction.Ignore).FirstOrDefault(); string on = string.Join(", ", Physics.OverlapCapsule(m.transform.position + Vector3.up * 0.3f, m.transform.position + Vector3.up * 1.5f, 0.34f, ~(1 << m.gameObject.layer), QueryTriggerInteraction.Ignore).Select(x => x.transform.parent?.name + "/" + x.name).Distinct().Take(5));
                        done($"stopped at plan {-at.x:F2}, {-at.z:F2}, {at.y:F2} on the way to {r.points[i].x:F2}, {r.points[i].y:F2}, {r.points[i].z:F2} (point {i}, {f} frames, {d.magnitude:F2} m left, flags {cc.collisionFlags}, ground {cc.isGrounded}, size {cc.radius:F2} x {cc.height:F2}, step {cc.stepOffset:F2}); touches {on}; ahead {(h.collider ? h.collider.name + " " + h.normal.ToString("F2") : "nothing")}; skin {cc.skinWidth:F3}, around {string.Join(", ", Physics.OverlapCapsule(m.transform.position + Vector3.up * 0.3f, m.transform.position + Vector3.up * 1.5f, 0.6f, ~0, QueryTriggerInteraction.Collide).Where(x => x != cc).Select(x => x.name + "/" + LayerMask.LayerToName(x.gameObject.layer) + (x.isTrigger ? "/trigger" : "")).Distinct().Take(8))}"); yield break; }
                }
            }
            float y = b.transform.InverseTransformPoint(m.transform.position).y; done(Mathf.Abs(y - top) < 0.3f ? null : $"ended at {y:F2} m, the roof is at {top:F2} m");
        }

        static IEnumerator Walk()
        {
            _capture = -1; while (!EditorApplication.isPlaying) { EditorApplication.EnterPlaymode(); yield return null; }
            _capture = Time.captureDeltaTime; Time.captureDeltaTime = 1f / 60f; _frames = _noGround = _double = _stuck = 0; _metres = 0; _fall = 0; _holes.Clear(); _crossed.Clear(); _lastTile = null; for (int i = 0; i < 10; i++) yield return null;
            var m = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(); var cc = m.GetComponent<CharacterController>(); var s = WorldStreamer.Instance; var kb = KesarBuildings.Instance; var kw = KesarWorld.Instance; PlayerMotor.InputEnabled = false;
            bool All() => s.tiles.All(t => t.DistanceTo(WorldStreamer.ToTrue(m.transform.position)) > s.loadRadius || s.IsLoaded(t.scene)); double w0 = EditorApplication.timeSinceStartup; while ((s.Holding || !All()) && EditorApplication.timeSinceStartup - w0 < 240) yield return null; for (int i = 0; i < 60; i++) { Step(cc, Vector3.zero); yield return null; }
            var here = WorldStreamer.ToTrue(m.transform.position); Check("KW-01", "Play starts at the family home, on the ground", (here - kw.places[0].at).magnitude < 1.5f && cc.isGrounded && !s.Holding, $"{here.ToString("F1")}, {s.LoadedTiles.Count()} tiles loaded, local {m.transform.position.ToString("F1")}");
            var only = new[] { typeof(Weapon), typeof(PlayerCondition), typeof(GunPickup) }.Where(t => UnityEngine.Object.FindAnyObjectByType(t)).Select(t => t.Name).ToList(); Check("KW-02", "No weapon, enemy or money systems in the scene", only.Count == 0 && !UnityEngine.Object.FindAnyObjectByType<EnemyAI>() && !UnityEngine.Object.FindAnyObjectByType<LevelManager>(), string.Join(" ", only));
            long mem0 = Profiler.GetTotalAllocatedMemoryLong();

            // ---- the round walk and the edges
            var bad = new List<string>(); bool Teleported = false;
            if (!RoofsOnly) foreach (var (name, way) in _routes)
            {
                int miss = 0; foreach (var p in way) { bool ok = false; var g = Go(m, cc, p, 8f, r => ok = r); while (g.MoveNext()) yield return null; if (!ok) { miss++; if (miss <= 2) bad.Add($"{name}: stopped at {WorldStreamer.ToTrue(m.transform.position).ToString("F1")} on the way to {p.ToString("F1")}"); m.Teleport(WorldStreamer.ToLocal(p) + Vector3.up * 0.2f, 0); Teleported = true; for (int i = 0; i < 5; i++) yield return null; } }
                Debug.Log($"[Kesar] walked {name}: {way.Count} points, {miss} not reached on foot");
            }
            if (StopsOnly) { foreach (var x in Stops) Check("KW-STOP", "held more than 0.67 s", true, x); Check("KW-STOPS", "measured", true, $"{Stops.Count} stops in {_metres:F0} m"); yield break; }
            Check("KW-03", "On foot from home to the stepwell, the bazaar, the police station and back, and over every tile edge", bad.Count == 0 && !Teleported, $"{_metres:F0} m in {_frames} frames; {string.Join("; ", bad.Take(8))}");
            var tl = s.tiles.Select(t => t.scene.Replace(FPSKitKesar.TileScene(""), "")).ToList(); var pairs = s.tiles.SelectMany(a => s.tiles.Where(b => (Mathf.Abs(a.min.x - b.min.x) == 256 && a.min.y == b.min.y) || (Mathf.Abs(a.min.y - b.min.y) == 256 && a.min.x == b.min.x)).Select(b => a.scene.Replace(FPSKitKesar.TileScene(""), "") + ">" + b.scene.Replace(FPSKitKesar.TileScene(""), ""))).ToList(); var none = pairs.Where(p => !_crossed.Contains(p)).ToList();
            Check("KW-04", "Every one of the 12 tile edges crossed both ways", none.Count == 0, $"{_crossed.Count} crossings of {pairs.Count}; not crossed: {string.Join(" ", none)}");
            Check("KW-05", "The ground is always there, nothing loads twice, nobody has to be rescued", _noGround == 0 && _double == 0 && kw.Rescues == 0, $"{_frames} frames: {_noGround} without ground {string.Join(" ", _holes)}, {_double} with a tile twice, {kw.Rescues} rescues; {s.LoadsCompleted} tile loads, last {s.LastLoadSeconds * 1000:F0} ms");

            // ---- leaving and coming back: what is far is unloaded and its memory comes back
            var atm = AtmosphericVisibility.Active; atm.radiusFromTier = false; kw.GoTo(0); for (int i = 0; i < 30; i++) yield return null; long full = Profiler.GetTotalAllocatedMemoryLong(); int nAll = s.LoadedTiles.Count(); atm.radiusM = 30; w0 = EditorApplication.timeSinceStartup; while (EditorApplication.timeSinceStartup - w0 < 60 && s.tiles.Any(t => s.IsLoaded(t.scene) && t.DistanceTo(WorldStreamer.ToTrue(m.transform.position)) > s.unloadRadius + 1)) yield return null; for (int i = 0; i < 60; i++) yield return null;
            int nFew = s.LoadedTiles.Count(), tilesLeft = UnityEngine.Object.FindObjectsByType<KesarTile>(FindObjectsSortMode.None).Length, navLeft = WorldTileNavMesh.Loaded, farLeft = Resources.FindObjectsOfTypeAll<Mesh>().Count(x => x.name.StartsWith("far buildings")); var op = Resources.UnloadUnusedAssets(); while (!op.isDone) yield return null; GC.Collect(); long few = Profiler.GetTotalAllocatedMemoryLong(); int blocksNow = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Count(x => x.name.StartsWith("far buildings"));
            atm.radiusM = 250; w0 = EditorApplication.timeSinceStartup; for (int i = 0; i < 30; i++) yield return null; while (EditorApplication.timeSinceStartup - w0 < 120 && !All()) yield return null; for (int i = 0; i < 60; i++) yield return null; long again = Profiler.GetTotalAllocatedMemoryLong();
            Check("KW-06", "Tiles out of reach leave whole (buildings, navigation, joined blocks) and their memory comes back; loading them again costs the same", nFew < nAll && tilesLeft == nFew && navLeft == nFew && farLeft == blocksNow && few < full && again < full * 1.1f, $"{nAll} tiles {full >> 20} MB, then {nFew} tiles {few >> 20} MB, then {s.LoadedTiles.Count()} tiles {again >> 20} MB; at the start {mem0 >> 20} MB; navigation {navLeft}, joined block meshes {farLeft} of {blocksNow} in use");

            // ---- every door of every building that can open, walked through
            atm.radiusM = 60; for (int i = 0; i < 20; i++) yield return null; int shops = 0, locked = 0, doors = 0, through = 0, kept = 0; var wrong = new List<string>(); var ds = new List<(string id, KesarDesign d, Vector3 at, float yaw)>();
            var here2 = new HashSet<string>(Lines().Select(x => x.Split('|')).Where(x => x.Length > 6).Select(x => x[0])); var came = new HashSet<string>(WorldGenMap.Load().slots.Where(x => here2.Contains(x.id) && x.roofRemoved != null && x.roofRemoved.Contains("stair head room")).Select(x => x.id)); var climbed = new HashSet<string>(); var noRoof = new List<string>(); int roofs = 0, back = 0;
            foreach (var t in s.tiles)
            {
                m.Teleport(WorldStreamer.ToLocal(new Vector3(t.min.x + 128, 400, t.min.y + 128)), 0); s.HoldHere(); w0 = EditorApplication.timeSinceStartup; do yield return null; while (EditorApplication.timeSinceStartup - w0 < 90 && !s.IsLoaded(t.scene)); for (int i = 0; i < 12; i++) { m.Teleport(WorldStreamer.ToLocal(new Vector3(t.min.x + 128, 400, t.min.y + 128)), 0); yield return null; }
                var tile = kb.Tiles.First(x => FPSKitKesar.TileScene(x.tile) == t.scene);
                foreach (var b in tile.buildings.Where(b => b.design.full).ToList())
                {
                    var e = b.design.entrances[0]; var outside = b.transform.TransformPoint(e + new Vector3(0, 0, 1.1f)); outside.y = Physics.RaycastAll(outside + Vector3.up * 2.2f, Vector3.down, 6f, ~(1 << m.gameObject.layer), QueryTriggerInteraction.Ignore).Select(h => h.point.y).DefaultIfEmpty(outside.y).Max();
                    if (RoofsOnly && !came.Contains(b.id) && climbed.Contains(b.design.name)) continue;
                    m.Teleport(outside + Vector3.up * 0.05f, b.transform.eulerAngles.y + 180); GameObject full2 = null; for (int f = 0; f < 120 && !full2; f++) { m.Teleport(outside + Vector3.up * 0.05f, b.transform.eulerAngles.y + 180); kb.Refresh(m.cameraHolder.position); full2 = kb.FullOf(b.id); yield return null; }
                    if (!full2) { wrong.Add($"{b.id} {b.design.title}: its full version never came"); continue; }
                    bool shut = b.closed || b.design.closed; if (shut) locked++; else shops++;
                    foreach (var d in full2.GetComponentsInChildren<InspectionDoor>(true)) { bool street = KesarBuildings.Street(b.design, d); if (shut && street) { d.Toggle(); if (d.IsOpen) wrong.Add($"{b.id}: {d.name} of a closed shop opens"); continue; } if (d.locked) { kept++; if (street && !FPSKitKesar.New) wrong.Add($"{b.id}: {d.name} is locked"); continue; } doors++; d.CloseNow(); d.Toggle(); for (int f = 0; f < 3; f++) d.SendMessage("Update"); if (!d.IsOpen) wrong.Add($"{b.id}: {d.name} does not open"); d.OpenNow(); }
                    Physics.SyncTransforms();
                    // ---- up its own stairs to the roof: every copy whose stair head room came back (2026-12-17), and one of every other type. A closed shop's street doors stay shut: that walk starts behind them
                    if (came.Contains(b.id) || climbed.Add(b.design.name)) { string no = null; var w = ToRoof(b, cc, m, shut, x => no = x); while (w.MoveNext()) yield return null; if (no != "-") { roofs++; if (came.Contains(b.id)) back++; if (no != null) noRoof.Add($"{b.id} {b.design.name}: {no}"); } m.Teleport(outside + Vector3.up * 0.05f, b.transform.eulerAngles.y + 180); Physics.SyncTransforms(); _fall = 0; }
                    if (shut) continue; var inside = b.transform.TransformPoint(e + new Vector3(0, 0, -1.3f)); bool ok = false; var path = new[] { inside }; int f2 = 0; for (; f2 < 160; f2++) { var v = inside - m.transform.position; v.y = 0; if (v.magnitude < 0.35f) { ok = true; break; } Step(cc, v.normalized * 3f / 60f); yield return null; }
                    if (ok) through++; else { var hit = Physics.CapsuleCast(m.transform.position + Vector3.up * 0.4f, m.transform.position + Vector3.up * 1.5f, 0.28f, Vector3.ProjectOnPlane(inside - m.transform.position, Vector3.up).normalized, out var h, 1.5f, ~(1 << m.gameObject.layer), QueryTriggerInteraction.Ignore); wrong.Add($"{b.id} {b.design.name}: cannot walk in, {(hit ? h.collider.transform.parent?.name + "/" + h.collider.name : "nothing in front")}"); }
                }
            }
            if (FPSKitKesar.New) Check("KW-11", "The stairs lead to the roof in every type of building and in every copy that had its stair closed, on foot with the body of the player", roofs > 0 && back == came.Count && noRoof.Count == 0, $"{roofs} roofs reached on foot or tried, {back} of the {came.Count} that were closed, {_aside} small steps aside at a wall's corner, {_shutOnWay} open doors shut on the way; {noRoof.Count} not reached: {string.Join("; ", noRoof.GroupBy(x => x.Split(' ')[1].Split('_')[0] + x.Substring(x.IndexOf("stopped") < 0 ? 0 : x.IndexOf("stopped")).Split('(')[0]).Select(g => $"{g.Count()} x {g.First()}").Take(14))}");
            Check("KW-07", "Every door that should open does, the closed shops stay shut, and every open building can be walked into from the street", wrong.Count == 0 && shops > 0 && locked == 25, $"{shops} open buildings ({through} walked into), {locked} closed shops, {doors} doors, {kept} leaves that stay locked (police lock-ups, a shop to let); {wrong.Count} wrong: {string.Join("; ", wrong.Take(14))}");

            // ---- the edge: pushed at the four sides and the river, the player stays inside
            int escaped = 0; kw.GoTo(0); atm.radiusM = 200; for (int i = 0; i < 20; i++) yield return null; foreach (var dir in new[] { Vector3.left, Vector3.right, Vector3.back, Vector3.forward })
            {
                foreach (float along in new[] { 0.12f, 0.5f, 0.88f }) { float ex = dir.x != 0 ? (dir.x > 0 ? kw.areaMax.x - 3 : kw.areaMin.x + 3) : Mathf.Lerp(kw.areaMin.x, kw.areaMax.x, along), ez = dir.z != 0 ? (dir.z > 0 ? kw.areaMax.y - 3 : kw.areaMin.y + 3) : Mathf.Lerp(kw.areaMin.y, kw.areaMax.y, along); var q = WorldStreamer.ToLocal(new Vector3(ex, 300, ez)); m.Teleport(q, 0); s.HoldHere(); w0 = EditorApplication.timeSinceStartup; do yield return null; while (s.Holding && EditorApplication.timeSinceStartup - w0 < 60); if (Physics.Raycast(new Vector3(q.x, 600, q.z), Vector3.down, out var h, 1200, ~(1 << m.gameObject.layer))) m.Teleport(h.point + Vector3.up * 0.1f, 0); for (int f = 0; f < 90; f++) { Step(cc, dir * 8f / 60f); yield return null; } var tr = WorldStreamer.ToTrue(m.transform.position); if (tr.x < kw.areaMin.x || tr.x > kw.areaMax.x || tr.z < kw.areaMin.y || tr.z > kw.areaMax.y) escaped++; }
            }
            Check("KW-08", "The area's edge holds at twelve places, sprinting into it", escaped == 0, $"{escaped} got out");
        }
    }
}
#endif
