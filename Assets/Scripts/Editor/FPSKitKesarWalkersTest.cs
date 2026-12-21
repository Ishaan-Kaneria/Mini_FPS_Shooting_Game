#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using V2 = FPSKit.EditorTools.WorldGenStreets.V2;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Kesar's walkers played (FP1.4 step 3, <c>FPSKitBatch.VerifyKesarWalkers</c>, on the Studio): on Low, Medium and High in turn the player
    /// walks the routes while every walker is watched every frame (pavement, zebras, doors, walls, footing, detail, haze, view); then the nine
    /// tiles, tiles leaving and coming back, a moved origin, a client that is not the host, gunfire seen and unseen, a shot, and that nothing
    /// was kept or saved. Report Build/Kesar/kesar-walkers.txt.
    /// </summary>
    public static class FPSKitKesarWalkersTest
    {
        static readonly List<string> _lines = new List<string>(); static int _failed; static readonly List<string> _errors = new List<string>();
        static void Check(string id, string what, bool ok, string detail) { if (!ok) _failed++; string s = $"{(ok ? "PASS" : "FAIL")} {id} {what} ({detail})"; _lines.Add(s); if (ok) Debug.Log("[Kesar] " + s); else Debug.LogError("[Kesar] " + s); }
        static void Note(string s) { _lines.Add("     " + s); Debug.Log("[Kesar] " + s); }
        static IEnumerator _run; static double _t0; static float _capture = -1; static string _savesBefore, _kesarBefore;
        static string KesarFolder() { var d = KesarWorld.SaveFolder; return string.Join("|", Directory.GetFiles(d, "*", SearchOption.AllDirectories).Where(f => !f.Contains("pictures")).OrderBy(f => f, StringComparer.Ordinal).Select(f => Path.GetFileName(f) + ":" + new FileInfo(f).Length)); }
        static List<WorldGenStreets.Piece> _pave, _road; static Dictionary<(int, int), List<WorldGenStreets.Piece>> _paveGrid, _roadGrid;

        // The bazaar arrival's bar, Ishaan's 2026-12-21 (option 1; fixed before the runs, not to be tuned to them). At 10 s: this many on the
        // bazaar within 60 m, both ways (a quarter of everyone), and this many in view, for Low, Medium, High; rounds in a row, each its own seed (three, and three more on 2026-12-21).
        static readonly int[] ArriveOnBazaar = { 2, 4, 6 }, ArriveInView = { 1, 2, 3 }; static readonly uint[] ArriveSeeds = { 1101u, 2202u, 3303u, 4404u, 5505u, 6606u };
        static bool _arrivalOnly;

        /// <summary>Only the bazaar arrival: six rounds of Low, Medium and High, a different seed each round, all eighteen results reported; then the standing check on every tier.</summary>
        public static void VerifyArrival() { _arrivalOnly = true; Start(); }
        public static void Verify() { _arrivalOnly = false; Start(); }
        static void Start()
        {
            _lines.Clear(); _failed = 0; _errors.Clear(); _stack.Clear();
            try
            {
                var map = WorldGenMap.Load(); var cells = WorldGen.NeighbourhoodArea(map, 0); var n = WorldGenStreets.For(new WorldGen.Context(map, cells, WorldGenTerrain.Source.LoadDefault()));
                _pave = n.Pieces.Where(p => p.kind == "pavement" || p.kind == "bridge" && p.sub == "footway").ToList(); _road = n.Pieces.Where(p => p.kind == "road" || p.kind == "junction").ToList();
                _paveGrid = Grid(_pave); _roadGrid = Grid(_road); WorldGenStreets.Use(null, null, null);
                _savesBefore = Saves(); EditorSceneManager.OpenScene(FPSKitKesar.MainScene, OpenSceneMode.Single); FPSKitPlayMode.SuspendStartScene(); Application.logMessageReceived += OnLog;
                _run = Run(); _t0 = EditorApplication.timeSinceStartup; EditorApplication.update += Tick;
            }
            catch (Exception e) { Debug.LogError("[Kesar] FAIL walkers check could not start: " + e); EditorApplication.Exit(1); }
        }

        static Dictionary<(int, int), List<WorldGenStreets.Piece>> Grid(List<WorldGenStreets.Piece> ps)
        {
            var g = new Dictionary<(int, int), List<WorldGenStreets.Piece>>();
            foreach (var pc in ps) for (int i = (int)Math.Floor(pc.x0 / 8); i <= (int)Math.Floor(pc.x1 / 8); i++) for (int j = (int)Math.Floor(pc.z0 / 8); j <= (int)Math.Floor(pc.z1 / 8); j++) { if (!g.TryGetValue((i, j), out var l)) g[(i, j)] = l = new List<WorldGenStreets.Piece>(); l.Add(pc); }
            return g;
        }
        static bool In(Dictionary<(int, int), List<WorldGenStreets.Piece>> g, Vector3 t) { if (!g.TryGetValue(((int)Math.Floor(t.x / 8), (int)Math.Floor(t.z / 8)), out var l)) return false; var v = new V2(t.x, t.z); foreach (var pc in l) if (t.x >= pc.x0 && t.x <= pc.x1 && t.z >= pc.z0 && t.z <= pc.z1 && WorldGenStreets.Inside(pc.poly, v)) return true; return false; }

        static void OnLog(string m, string s, LogType t) { if ((t == LogType.Error || t == LogType.Exception || t == LogType.Assert) && !m.StartsWith("[Kesar]") && !FPSKitPlayMode.IsEditorNoise(m)) _errors.Add(m); }
        static string Saves() { string dir = Application.persistentDataPath; return string.Join("|", (Directory.Exists(dir) ? Directory.GetFiles(dir, "*.json*", SearchOption.TopDirectoryOnly) : new string[0]).OrderBy(f => f, StringComparer.Ordinal).Select(f => Path.GetFileName(f) + ":" + new FileInfo(f).Length + ":" + File.GetLastWriteTimeUtc(f).Ticks)) + "|coins " + PlayerPrefs.GetInt("coins", -1); }

        // the editor drives the check itself, frame by frame: a step that yields another runs that one to its end first (as Unity's own
        // coroutines do; without this every wait and walk returned at once, and the first Studio run watched 0 frames)
        static readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
        static bool Step()
        {
            if (_stack.Count == 0 && _run != null) { _stack.Push(_run); _run = null; }
            while (_stack.Count > 0)
            {
                var top = _stack.Peek();
                if (!top.MoveNext()) { _stack.Pop(); continue; }
                if (top.Current is IEnumerator inner) { _stack.Push(inner); continue; }
                return true;
            }
            return false;
        }

        static void Tick()
        {
            try { if (EditorApplication.timeSinceStartup - _t0 > 5400) throw new Exception("longer than 90 minutes"); if (Step()) return; }
            catch (Exception e) { Check("KP-RUN", "ran to the end", false, e.ToString()); }
            EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog; if (_capture >= 0) Time.captureDeltaTime = _capture;
            KesarPeople.CountOverride = -1; KesarPeople.AuthorityOverride = null; KesarPeople.ShadowLevelsOverride = -1;
            Check("KP-19", "No errors in the console while playing", _errors.Count == 0, $"{_errors.Count}: {string.Join(" / ", _errors.Distinct().Take(6))}");
            Check("KP-20", "Nothing saved: the game's own save, settings and coins untouched (PROTOTYPE-002, NPC-006)", Saves() == _savesBefore, Saves().Split('|').Last());
            Directory.CreateDirectory(FPSKitKesar.ReportDir); File.WriteAllLines(Path.Combine(FPSKitKesar.ReportDir, _arrivalOnly ? "kesar-arrival.txt" : "kesar-walkers.txt"), _lines);
            Debug.Log($"[Kesar] walkers: {_lines.Count(l => l.StartsWith("PASS"))} passed, {_failed} failed"); EditorApplication.Exit(_failed == 0 ? 0 : 1);
        }

        sealed class Watch
        {
            public readonly List<string> wallEx = new List<string>(), doorEx = new List<string>(), bandEx = new List<string>(), pairEx = new List<string>(), stepPairEx = new List<string>(), groundEx = new List<string>();
            public int stepping, groundOff, cornerEase; public readonly List<float> farErr = new List<float>(); public readonly List<float> soles = new List<float>(); public readonly List<string> stepEx = new List<string>(), soleEx = new List<string>(); public int frames, walkerFrames, offBand, offPave, onRoadNotZebra, nearDoor, inWall, groundFrames, overFull, beyondHaze, closePairs, pairFrames, inStep, lanes, zebraFrames;
            public float errSum, errMax, stepMax, doorMin = 99f; public int maxCount, minCountAfterFill = 999, pauses, turns, spawnSeen, recycleSeen;
            public readonly HashSet<string> tiles = new HashSet<string>();
        }

        static IEnumerator Run()
        {
            while (!EditorApplication.isPlaying) { EditorApplication.EnterPlaymode(); yield return null; }
            _capture = Time.captureDeltaTime; Time.captureDeltaTime = 1f / 30f; for (int i = 0; i < 10; i++) yield return null;
            var m = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(); var cc = m.GetComponent<CharacterController>(); var s = WorldStreamer.Instance; var kw = KesarWorld.Instance; var kp = KesarPeople.Instance; var atm = AtmosphericVisibility.Active; var eye = m.GetComponentInChildren<Camera>();
            PlayerMotor.InputEnabled = false;
            bool Ready() => !s.Holding && s.tiles.All(t => t.DistanceTo(WorldStreamer.ToTrue(m.transform.position)) > s.loadRadius || s.IsLoaded(t.scene));
            IEnumerator Settle() { double w0 = EditorApplication.timeSinceStartup; while (!Ready() && EditorApplication.timeSinceStartup - w0 < 240) yield return null; for (int i = 0; i < 20; i++) yield return null; }
            yield return Settle();
            var g = kp ? kp.Graph : null; _kesarBefore = KesarFolder();
            Check("KP-01", "The walkers' routes are in the scene: pavements, zebra crossings, lanes, every entrance (from the walking graph, on the navmesh)", g != null && g.links.Length > 500 && g.links.Any(l => l.kind == KesarWalkGraph.Zebra) && g.doors.Length > 500, g == null ? "no KesarPeople or routes" : g.summary);
            if (g == null) yield break;
            Check("KP-02", "Counts per tier and the replacement policy come from data (WorldSettings people.count; PROTOTYPE-002 replacement_policy)", WorldSettings.People.count.SequenceEqual(new[] { 8, 16, 24 }) && RuleParams.Text("PROTOTYPE-002", "replacement_policy") == "recycle_out_of_view", $"count {string.Join("/", WorldSettings.People.count)}, full {string.Join("/", WorldSettings.People.full)}, policy {RuleParams.Text("PROTOTYPE-002", "replacement_policy")}");

            var planes = new Plane[6]; var ourCols = new HashSet<Collider>(); var hits = new RaycastHit[16]; var over = new Collider[16];
            IEnumerator ArriveOnce(int tier, int round)
            {   // the bazaar from a side street: lived-in 10 s after walking in (his test, 2026-12-19; his bar, 2026-12-21), no pictures
                bool hasBaz = kw.places.Length > 1; var baz = hasBaz ? kw.places[1] : default; var eyeCam = m.GetComponentInChildren<Camera>();   // place 1 is the bazaar
                var arr = new KesarPeopleStage.Arrival(); float cdt = Time.captureDeltaTime; uint seed = ArriveSeeds[round];
                if (hasBaz && eyeCam) yield return KesarPeopleStage.Arrive(m, eyeCam, null, new KesarPeopleStage.StreetReport(), kp, g, baz.at, baz.yaw, false, arr, seed);
                Time.captureDeltaTime = cdt; KesarPeople.CountOverride = -1;
                Check($"KP-21{"LMH"[tier]}{(_arrivalOnly ? $" round {round + 1}" : "")}", $"{(GameSettings.Quality)tier}, seed {seed}: 10 s after walking into the bazaar from a side street, at least {ArriveOnBazaar[tier]} of {WorldSettings.People.count[tier]} people are on it within 60 m, both ways, and at least {ArriveInView[tier]} in view (the street emptied first, 20 s standing in the side street)",
                      hasBaz && eyeCam && arr.found && arr.bazaar10 >= ArriveOnBazaar[tier] && arr.at10 >= ArriveInView[tier], !hasBaz || !eyeCam ? "no bazaar place or no eye camera" : $"on the bazaar {arr.bazaar10}, in view {arr.at10}; {baz.name}: {arr.note}");
            }
            // someone walks past, the player turns round 5 s later: still there. Then 60 s standing, turning now and then: nobody pops in or goes
            // in sight (Ishaan, 2026-12-21). Watched by the check's own eyes (Seen), every frame, not by the walkers' own bookkeeping
            IEnumerator StayOnce(int tier)
            {
                UnityEngine.Random.InitState(9000 + tier); kp.Reseed((uint)(9000 + tier)); kw.GoTo(1); yield return Settle(); var baz = kw.places[1]; string name = ((GameSettings.Quality)tier).ToString();
                // on the busy street itself, looking along it,
                // in its middle, not at its mouth: of its places within 100 m of the bazaar place, the one with the most street round it
                int bl = -1; float bt = 0f, bd = float.MinValue; var busy = new List<(int l, Vector3 p)>(); for (int l = 0; l < g.links.Length; l++) if (g.links[l].bazaar) busy.Add((l, g.Point(l, g.links[l].length / 2f, 0f)));
                foreach (var (l, p) in busy) { float d = (p - baz.at).magnitude; if (d > 100f) continue; float sc = busy.Where(x => (x.p - p).sqrMagnitude < 3600f).Sum(x => g.links[x.l].length) - d * 0.1f; if (sc > bd) { bd = sc; bl = l; bt = g.links[l].length / 2f; } }
                if (bl < 0) { Check($"KP-22{"LMH"[tier]}", $"{name}: people stay when the player turns round", false, "no busy street"); yield break; }
                g.Band(bl, bt, out float blo, out float bhi); var standTrue = g.Point(bl, bt, Mathf.Lerp((blo + bhi) / 2f, bhi, 0.6f)); float yaw = Quaternion.LookRotation(g.Dir(bl)).eulerAngles.y;
                void Face(float y) { var p = WorldStreamer.ToLocal(standTrue); if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var h, 3f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.GetComponentInParent<PlayerMotor>() && !h.collider.GetComponentInParent<KesarCitizen>()) p = h.point; else p.y = m.transform.position.y; m.Teleport(p + Vector3.up * 0.02f, y); }
                int pops = 0, vanished = 0, taken = 0, wrong = 0, came = 0, allowed = 0, jumps = 0; float clock = 0f; var seenAt = new Dictionary<KesarPeople.Walker, float>(); var seenNow = new HashSet<KesarPeople.Walker>(); var at = new Dictionary<KesarPeople.Walker, Vector3>(); var ex = new List<string>(); bool counting = false;
                Action<KesarPeople.Walker> spawned = w => { if (!counting) return; came++; if (Seen(w)) { if (kp.AllowedInView(w)) allowed++; else { pops++; if (ex.Count < 5) ex.Add($"popped in ({w.origin})"); } } };
                Action<KesarPeople.Walker> gone = w =>
                {
                    if (!counting) return; taken++; float dist = Vector3.Distance(eye.transform.position, w.local + Vector3.up * 1.5f);
                    if (dist <= kp.Cutoff && (seenNow.Contains(w) || Seen(w))) { vanished++; if (ex.Count < 5) ex.Add($"vanished in sight at {dist:0} m"); }
                    bool late = seenAt.TryGetValue(w, out float when) && clock - when < WorldSettings.People.keep_seen_s - 0.3f;
                    if (dist <= kp.Cutoff && (dist < WorldSettings.People.keep_within_m - 0.5f || late)) { wrong++; if (ex.Count < 5) ex.Add($"taken at {dist:0} m, {(late ? $"seen {clock - when:0.0} s before" : "not seen lately")}"); }
                };
                void Look() { seenNow.Clear(); foreach (var w in kp.Walkers) { if (Seen(w)) { seenNow.Add(w); seenAt[w] = clock; } var tr = WorldStreamer.ToTrue(w.local); if (at.TryGetValue(w, out var was) && (tr - was).magnitude > 0.6f) { jumps++; if (ex.Count < 5) ex.Add($"jumped {(tr - was).magnitude:0.0} m"); } at[w] = tr; } }
                kp.OnSpawn += spawned; kp.OnRecycle += gone;
                Face(yaw); for (int f = 0; f < 300; f++) { yield return null; clock += 1f / 30f; Look(); }   // 10 s for the street to settle
                counting = true;
                // someone in front comes by and passes behind the player's back
                KesarPeople.Walker passer = null; float passT = -1f; var ahead = new HashSet<KesarPeople.Walker>();
                for (int f = 0; f < 5400 && passer == null; f++)
                {
                    if (f % 1800 == 1799) yaw += 180f;   // nobody that way for a minute: look the other way
                    Face(yaw); yield return null; clock += 1f / 30f; Look(); var fw = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                    foreach (var w in kp.Walkers) { var d = w.local - m.transform.position; d.y = 0; float al = Vector3.Dot(d, fw); if (al > 1f && d.magnitude < 12f && seenNow.Contains(w)) ahead.Add(w); else if (al < -0.5f && d.magnitude < 8f && ahead.Contains(w)) { passer = w; passT = clock; break; } }
                }
                bool there = false, visible = false; float away = -1f; uint who = passer != null ? passer.seed : 0;
                if (passer != null)
                {
                    for (int f = 0; f < 150; f++) { Face(yaw); yield return null; clock += 1f / 30f; Look(); }
                    for (int f = 0; f < 12; f++) { yaw += 15f; Face(yaw); yield return null; clock += 1f / 30f; Look(); }   // turning round takes 0.4 s
                    there = kp.Walkers.Contains(passer) && passer.seed == who && passer.body != null && passer.body.gameObject.activeSelf; if (there) { away = Vector3.Distance(m.transform.position, passer.local); visible = seenNow.Contains(passer); }
                }
                Check($"KP-22{"LMH"[tier]}", $"{name}: someone walks past the player, who turns round 5 s later: they are still there", there, passer == null ? "nobody walked past in 3 minutes" : $"passed {passT:0} s in; after turning: still there {there}, {away:0.0} m away, in plain sight {visible}");
                // standing still, turning now and then
                int c0 = came, t0k = taken; float target = yaw; var turns = new[] { 180f, -90f, 60f, 180f, 120f, -180f, 90f, -45f }; int turn = 0; int minOn = 99; float busyShort = 0f;
                for (int f = 0; f < 1800; f++)
                {
                    if (f % 225 == 200 && turn < turns.Length) target = yaw + turns[turn++]; yaw = Mathf.MoveTowards(yaw, target, 8f); Face(yaw); yield return null; clock += 1f / 30f; Look();
                    int on = kp.Walkers.Count(w => g.links[w.link].bazaar && !w.entering && w.distance <= 60f); minOn = Mathf.Min(minOn, on); if (on < ArriveOnBazaar[tier]) busyShort += 1f / 30f;
                }
                kp.OnSpawn -= spawned; kp.OnRecycle -= gone;
                Check($"KP-23{"LMH"[tier]}", $"{name}: 60 s standing still on the busy street, turning {turn} times: nobody pops in or vanishes in sight, and nobody within {WorldSettings.People.keep_within_m:0} m or seen in the last {WorldSettings.People.keep_seen_s:0} s is taken away (PROTOTYPE-002)", pops == 0 && vanished == 0 && wrong == 0 && jumps == 0,
                      $"popped in {pops}, vanished in sight {vanished}, taken too near or too soon {wrong}, jumped {jumps}; in the minute {came - c0} came and {taken - t0k} went ({allowed} came in sight over the whole check, out of a door 30 m or more away or the far haze); people on the street within 60 m at least {minOn}, under his {ArriveOnBazaar[tier]} for {busyShort:0.0} s {string.Join("; ", ex)}");
            }
            if (_arrivalOnly)
            {
                for (int round = 0; round < ArriveSeeds.Length; round++)
                    foreach (int tier in new[] { 0, 1, 2 }) { GameSettings.QualityTier = tier; atm.enabled = false; atm.enabled = true; KesarPeople.CountOverride = -1; kp.Clear(); kw.GoTo(1); yield return Settle(); yield return ArriveOnce(tier, round); }
                foreach (int tier in new[] { 0, 1, 2 }) { GameSettings.QualityTier = tier; atm.enabled = false; atm.enabled = true; KesarPeople.CountOverride = -1; kp.Clear(); yield return StayOnce(tier); }
                yield break;
            }

            // ---- the pavement drawn and the pavement stood on: the same height? (the step 2 line-up's sunk feet). The collider is each tile's
            // collision/streets; what is drawn is the pieces under each tile's streets group and the ground layer's roads, given temporary colliders
            {
                int samples = 0, missed = 0, apart = 0; float worst = 0f; var solid = new HashSet<Collider>(); var drawn = new HashSet<Collider>(); var probes = new List<GameObject>();
                for (int si = 0; si < UnityEngine.SceneManagement.SceneManager.sceneCount; si++)
                {
                    var sc = UnityEngine.SceneManagement.SceneManager.GetSceneAt(si); if (!sc.isLoaded) continue;
                    foreach (var root in sc.GetRootGameObjects())
                        foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                        {
                            if (tr.name == "streets" && tr.GetComponent<MeshCollider>()) solid.Add(tr.GetComponent<MeshCollider>());
                            else if ((tr.name == "streets" || tr.name == "road") && !tr.GetComponent<Collider>())
                                foreach (var mf in tr.GetComponentsInChildren<MeshFilter>(true))
                                {
                                    if (!mf.sharedMesh || !mf.GetComponent<MeshRenderer>()) continue;
                                    var pr = new GameObject("drawn probe"); pr.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation); pr.transform.localScale = mf.transform.lossyScale;
                                    var mc = pr.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; drawn.Add(mc); probes.Add(pr);
                                }
                        }
                }
                Physics.SyncTransforms(); var rs = new System.Random(5); var miss = new List<string>(); var gap = new List<string>();
                foreach (var pc in _pave.OrderBy(_ => rs.Next()).Take(3000))
                {
                    double cx = pc.poly.Average(q => q.x), cz = pc.poly.Average(q => q.z); if (!WorldGenStreets.Inside(pc.poly, new V2(cx, cz))) continue;
                    var at = WorldStreamer.ToLocal(new Vector3((float)cx, 0f, (float)cz)); bool loaded = false; foreach (var x in s.tiles) if (x.Contains(new Vector3((float)cx, 0, (float)cz))) loaded = s.IsLoaded(x.scene); if (!loaded) continue;
                    var all = Physics.RaycastAll(new Vector3(at.x, 400f, at.z), Vector3.down, 800f, ~0, QueryTriggerInteraction.Ignore);
                    float a = float.NaN, d = float.NaN; foreach (var h in all) { if (solid.Contains(h.collider) && (float.IsNaN(a) || h.point.y > a)) a = h.point.y; if (drawn.Contains(h.collider) && (float.IsNaN(d) || h.point.y > d)) d = h.point.y; }
                    if (float.IsNaN(a) && float.IsNaN(d)) continue; samples++;
                    if (float.IsNaN(a) != float.IsNaN(d)) { missed++; if (miss.Count < 3) miss.Add($"({cx:0.0}, {cz:0.0}) {(float.IsNaN(a) ? "drawn, no collider" : "collider, nothing drawn")}"); continue; }
                    float dd = Mathf.Abs(a - d); worst = Mathf.Max(worst, dd); if (dd > 0.01f) { apart++; if (gap.Count < 3) gap.Add($"({cx:0.0}, {cz:0.0}) collider {a:0.000}, drawn {d:0.000}"); }
                }
                foreach (var pr in probes) UnityEngine.Object.DestroyImmediate(pr); Physics.SyncTransforms();
                Check("KP-17", "The pavement people stand on is the pavement drawn: the street collider and the drawn street agree on every loaded tile (so the step 2 line-up's sunk feet were its placement, not the ground)",
                      samples > 100 && missed == 0 && apart == 0, $"{samples} pavement points, {solid.Count} street colliders, {drawn.Count} drawn pieces: one without the other {missed} {string.Join("; ", miss)}, more than 1 cm apart {apart} {string.Join("; ", gap)}, worst {worst * 1000:0} mm");
            }

            // ---- a walk on each tier, every walker watched every frame
            bool Seen(KesarPeople.Walker w)
            {   // the check's own view test: the camera's frustum, then any of three lines from the eye not blocked
                GeometryUtility.CalculateFrustumPlanes(eye, planes); var e = eye.transform.position; if (Vector3.Distance(e, w.local) > kp.Cutoff) return false;
                if (!GeometryUtility.TestPlanesAABB(planes, new Bounds(w.local + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f)))) return false;
                foreach (var h in new[] { 1.6f, 0.9f, 0.3f }) { var to = w.local + Vector3.up * h; var d = to - e; int n = Physics.RaycastNonAlloc(e, d.normalized, hits, d.magnitude, ~0, QueryTriggerInteraction.Ignore); bool clear = true; for (int i = 0; i < n; i++) { var c = hits[i].collider; if (c.GetComponentInParent<KesarCitizen>() || c.GetComponentInParent<PlayerMotor>()) continue; clear = false; break; } if (clear) return true; }
                return false;
            }
            var watch = new Watch(); kp.OnSpawn += w => { if (Seen(w) && !kp.AllowedInView(w)) watch.spawnSeen++; }; kp.OnRecycle += w => { if (w.distance <= kp.Cutoff && Seen(w)) watch.recycleSeen++; };
            var last = new Dictionary<KesarPeople.Walker, (int link, int dir, float y, float pause)>();
            void Observe()
            {
                var st = watch; st.frames++; int full = 0; var cutoff = kp.Cutoff; var e = eye.transform.position;
                foreach (var w in kp.Walkers)
                {
                    st.walkerFrames++; var t = WorldStreamer.ToTrue(w.local); var l = g.links[w.link];
                    string Where() => $"({t.x:0.0}, {t.z:0.0}) {(l.kind == 0 ? "footway" : l.kind == 1 ? "zebra" : "lane")} link {w.link} t {w.t:0.0}/{l.length:0.0} side {w.side:0.00} {w.origin}";
                    if (w.entering) st.stepping++; else { g.Band(w.link, w.t, out float lo, out float hi); if (w.side < lo - 0.15f || w.side > hi + 0.15f) { if (w.t < 1.5f || w.t > l.length - 1.5f) { st.cornerEase++; goto banded; } st.offBand++; if (st.bandEx.Count < 3) st.bandEx.Add(Where() + $" band {lo:0.00}..{hi:0.00}"); } banded:; }
                    bool pave = In(_paveGrid, t), road = In(_roadGrid, t) && !pave;
                    if (l.kind == KesarWalkGraph.Footway && !pave && !w.entering) st.offPave++;
                    if (l.kind == KesarWalkGraph.Footway && road && !w.entering) st.onRoadNotZebra++;
                    if (l.kind == KesarWalkGraph.Lane) st.lanes++; if (l.kind == KesarWalkGraph.Zebra) st.zebraFrames++;
                    if (!w.entering) foreach (var d in g.doors) { float dx = d.x - t.x, dz = d.z - t.z; float dd = dx * dx + dz * dz; if (dd < 9f) { float r = Mathf.Sqrt(dd); st.doorMin = Mathf.Min(st.doorMin, r); if (r < g.doorClearM - 0.05f) { st.nearDoor++; if (st.doorEx.Count < 3) st.doorEx.Add(Where() + $" door {r:0.00} m"); } } }
                    int no = Physics.OverlapCapsuleNonAlloc(w.local + Vector3.up * 0.45f, w.local + Vector3.up * 1.6f, 0.2f, over, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < no; i++) if (!over[i].GetComponentInParent<KesarCitizen>() && !over[i].GetComponentInParent<PlayerMotor>()) { st.inWall++; if (st.wallEx.Count < 3) st.wallEx.Add(Where() + $" in {over[i].name} ({over[i].transform.parent?.name})"); break; }
                    if (w.body.footIK && !float.IsNaN(w.body.soleError) && w.body.Shown >= 0 && w.speed < 2.5f && !w.entering) { st.soles.Add(w.body.soleError); if (Mathf.Abs(w.body.soleError) > 0.01f && st.soleEx.Count < 4) st.soleEx.Add(Where() + $" sole {w.body.soleError * 1000:0} mm"); }
                    if (!w.body.footIK && Physics.Raycast(w.local + Vector3.up * 0.5f, Vector3.down, out var gh, 1.5f, ~0, QueryTriggerInteraction.Ignore) && !gh.collider.GetComponentInParent<KesarCitizen>()) { float err = Mathf.Abs(w.local.y - gh.point.y); st.groundFrames++; st.errSum += err; st.farErr.Add(err); if (err > 0.05f) { st.groundOff++; if (st.groundEx.Count < 3) st.groundEx.Add(Where() + $" {err * 1000:0} mm"); } st.errMax = Mathf.Max(st.errMax, err); }
                    if (w.body.Shown == 0) full++; if (w.body.Shown >= 0 && w.distance > cutoff + 0.5f) st.beyondHaze++;
                    foreach (var x in s.tiles) if (x.Contains(t)) st.tiles.Add(x.scene);
                    if (last.TryGetValue(w, out var p)) { float jump = Mathf.Abs(w.local.y - p.y); if (jump > 0.06f && st.stepEx.Count < 3) st.stepEx.Add(Where() + $" {jump * 1000:0} mm in a frame{(w.body.footIK ? " (feet on IK)" : "")}"); st.stepMax = Mathf.Max(st.stepMax, jump); if (p.link == w.link && p.dir != w.dir) st.turns++; if (p.pause <= 0f && w.pause > 0f) st.pauses++; }
                    last[w] = (w.link, w.dir, w.local.y, w.pause);
                }
                if (full > WorldSettings.People.full[kp.Tier]) st.overFull++;
                for (int i = 0; i < kp.Walkers.Count; i++) for (int j = i + 1; j < kp.Walkers.Count; j++)
                {
                    var a = kp.Walkers[i]; var b = kp.Walkers[j]; float d = Vector3.Distance(a.local, b.local); if (d < 0.45f) { st.closePairs++; if (st.pairEx.Count < 3) st.pairEx.Add($"{d:0.00} m: links {a.link}/{b.link} t {a.t:0.0}/{b.t:0.0} dir {a.dir}/{b.dir} speed {a.speed:0.0}/{b.speed:0.0} {a.origin}/{b.origin}"); }
                    if (d < 4f && a.speed > 0.8f && b.speed > 0.8f && a.speed < 2.5f && b.speed < 2.5f && a.body.isActiveAndEnabled && b.body.isActiveAndEnabled)
                    {
                        st.pairFrames++; float pa = a.body.animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f, pb = b.body.animator.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f; float dp = Mathf.Abs(pa - pb); dp = Mathf.Min(dp, 1f - dp);
                        if (dp < 0.04f && Mathf.Abs(a.speed - b.speed) < 0.04f && Vector3.Dot(a.body.transform.forward, b.body.transform.forward) > 0.9f) { st.inStep++; if (st.stepPairEx.Count < 4 && st.inStep % 15 == 1) st.stepPairEx.Add($"{d:0.0} m apart, links {a.link}/{b.link}, speed {a.speed:0.00}/{b.speed:0.00} of {a.walkSpeed:0.00}/{b.walkSpeed:0.00}"); }
                    }
                }
            }

            // the player walks the routes (as a person would, turning to look where it goes)
            var rnd = new System.Random(19); int node = 0; float bestD = float.MaxValue; var start = WorldStreamer.ToTrue(m.transform.position); for (int i = 0; i < g.nodes.Length; i++) { float d = (g.nodes[i] - start).sqrMagnitude; if (d < bestD) { bestD = d; node = i; } }
            IEnumerator Walk(int frames, Action each)
            {
                int target = -1; float fall = 0f;
                for (int f = 0; f < frames; f++)
                {
                    if (target < 0 || (new Vector2(g.nodes[target].x, g.nodes[target].z) - new Vector2(WorldStreamer.ToTrue(m.transform.position).x, WorldStreamer.ToTrue(m.transform.position).z)).magnitude < 0.8f)
                    { if (target >= 0) node = target; var at = g.at[node]; var li = at[rnd.Next(at.Count)]; target = g.Other(li, node); }
                    var to = WorldStreamer.ToLocal(g.nodes[target]) - m.transform.position; to.y = 0; var step = to.normalized * Mathf.Min(1.4f / 30f, to.magnitude);
                    fall = cc.isGrounded ? 2f : Mathf.Min(fall + 24f / 30f, 20f); cc.Move(step + Vector3.down * fall / 30f); if (step.sqrMagnitude > 1e-6f) m.transform.rotation = Quaternion.Slerp(m.transform.rotation, Quaternion.LookRotation(step), 0.2f);
                    yield return null; each?.Invoke();
                }
            }

            var perTier = new List<string>();
            foreach (int tier in new[] { 0, 1, 2 })
            {
                GameSettings.QualityTier = tier; atm.enabled = false; atm.enabled = true; KesarPeople.CountOverride = -1; kp.Clear(); last.Clear(); watch = new Watch();
                int s0 = kp.Spawned, r0 = kp.Recycled, siv = kp.SpawnedInView, riv = kp.RecycledInView, off0 = kp.OffNavmesh; kp.FullShownMax = 0;
                kw.GoTo(1); yield return Settle(); var t0 = WorldStreamer.ToTrue(m.transform.position);
                yield return Walk(150, null);   // filling
                yield return Walk(2400, () => { Observe(); watch.maxCount = Mathf.Max(watch.maxCount, kp.Walkers.Count); watch.minCountAfterFill = Mathf.Min(watch.minCountAfterFill, kp.Walkers.Count); });
                var p = WorldSettings.People; float haze = tier == 0 ? WorldSettings.Data.visibility.low_m : tier == 1 ? WorldSettings.Data.visibility.medium_m : WorldSettings.Data.visibility.high_m; string name = ((GameSettings.Quality)tier).ToString();
                int walked = (int)(WorldStreamer.ToTrue(m.transform.position) - t0).magnitude;
                Check($"KP-03{"LMH"[tier]}", $"{name}: {p.count[tier]} walkers at once, kept up while the player walks", watch.maxCount == p.count[tier] && watch.minCountAfterFill >= p.count[tier] - 3, $"{watch.minCountAfterFill}-{watch.maxCount} over {watch.frames} frames; spawned {kp.Spawned - s0}, recycled {kp.Recycled - r0}; the player ended {walked} m from the start");
                Check($"KP-04{"LMH"[tier]}", $"{name}: at most {p.full[tier]} in full detail, and walkers removed {p.gone_before_haze_m} m inside the haze ({haze - p.gone_before_haze_m} m, under the {haze} m haze edge)", watch.overFull == 0 && kp.FullShownMax <= p.full[tier] && watch.beyondHaze == 0 && kp.Cutoff < haze, $"most in full detail {kp.FullShownMax}; frames over {watch.overFull}; shown beyond the cut-off {watch.beyondHaze}; cut-off {kp.Cutoff:0} m");
                Check($"KP-05{"LMH"[tier]}", $"{name}: new walkers appear only where the player cannot see them (behind the arrival cover, round corners, out of doors not looked at from close, out of the far haze), and go only out of view (PROTOTYPE-002 recycle_out_of_view)", kp.SpawnedInView == siv && kp.RecycledInView == riv && watch.spawnSeen == 0 && watch.recycleSeen == 0 && kp.Spawned - s0 > 0, $"spawned {kp.Spawned - s0} (so far: covered fills {kp.Fills} placing {kp.Filled}, round corners {kp.FromCorner}, out of doors {kp.FromDoor}, out of the haze {kp.FromHaze}; stepping out of doors {watch.stepping} walker-frames), in view {kp.SpawnedInView - siv} (by this check's own eye {watch.spawnSeen}); recycled {kp.Recycled - r0}, in view {kp.RecycledInView - riv} ({watch.recycleSeen})");
                Check($"KP-06{"LMH"[tier]}", $"{name}: on the pavement, over the road only on zebra crossings, {g.doorClearM} m from every entrance, never in a wall, never off the navmesh", watch.offBand == 0 && watch.offPave == 0 && watch.onRoadNotZebra == 0 && watch.nearDoor == 0 && watch.inWall == 0 && kp.OffNavmesh == off0,
                      $"{watch.walkerFrames} walker-frames: outside the band {watch.offBand} (easing into a new band in its first or last 1.5 m after a corner, still on the pavement: {watch.cornerEase}), footway frames off the pavement {watch.offPave}, on a road away from a zebra {watch.onRoadNotZebra}; on zebras {watch.zebraFrames}, on lanes without a pavement {watch.lanes}; nearest to a door {watch.doorMin:0.00} m ({watch.nearDoor} too near); in a wall {watch.inWall}; off the navmesh {kp.OffNavmesh - off0}; turned back at something standing over the band so far {kp.Blocked}; band {string.Join("; ", watch.bandEx)}; walls {string.Join("; ", watch.wallEx)}; doors {string.Join("; ", watch.doorEx)}");
                float mean = watch.groundFrames > 0 ? watch.errSum / watch.groundFrames : 99f;
                var fe = watch.farErr.OrderBy(x => x).ToList(); float far99 = fe.Count > 0 ? fe[(int)(fe.Count * 0.99f)] : 0f;
                var so = watch.soles.Select(Mathf.Abs).OrderBy(x => x).ToList(); float p95 = so.Count > 0 ? so[(int)(so.Count * 0.95f)] : 99f, soMean = so.Count > 0 ? so.Average() : 99f, sink = watch.soles.Count > 0 ? watch.soles.Min() : 0f, lift = watch.soles.Count > 0 ? watch.soles.Max() : 0f;
                Check($"KP-07{"LMH"[tier]}", $"{name}: on the ground, no floating, sinking or snapping (near the player, feet on IK: the planted sole within 1 cm of the surface under it, 19 of 20 frames, and never sunk over 1 cm; farther (past 40-60 m), the walking point within 3 cm on average and 8 cm in 99 of 100 frames, stepping down a kerb at a person's pace; under 6 cm a frame up or down)", so.Count > 200 && soMean < 0.01f && p95 < 0.01f && sink > -0.01f && mean < 0.03f && far99 < 0.08f && watch.stepMax < 0.06f,
                      $"near, feet on IK: {so.Count} walker-frames, planted sole mean {soMean * 1000:0.0} mm, 19 of 20 within {p95 * 1000:0.0} mm, lowest {sink * 1000:0.0} mm, highest {lift * 1000:0.0} mm {string.Join("; ", watch.soleEx)}; farther: {watch.groundFrames} frames: mean {mean * 1000:0} mm, 99 of 100 within {far99 * 1000:0} mm, worst {watch.errMax * 1000:0} mm, largest change in a frame {watch.stepMax * 1000:0} mm {string.Join("; ", watch.stepEx)} {string.Join("; ", watch.groundEx)}");
                Check($"KP-08{"LMH"[tier]}", $"{name}: they pause, turn back, keep apart and never walk in step", watch.pauses > 0 && watch.turns > 0 && watch.closePairs <= watch.frames / 100 && (watch.pairFrames == 0 || watch.inStep <= watch.pairFrames / 50), $"pauses {watch.pauses}, turns back {watch.turns}; pairs nearer than 0.45 m {watch.closePairs} frames; walking side by side {watch.pairFrames} pair-frames, in step {watch.inStep} {string.Join("; ", watch.pairEx)} {string.Join("; ", watch.stepPairEx)}");
                perTier.Add($"{name}: walkers' own time {kp.UpdateMsMean:0.00} ms a frame (Studio CPU, editor)");
                yield return ArriveOnce(tier, 0); yield return StayOnce(tier); kp.Clear(); kw.GoTo(1); yield return Settle();
            }
            foreach (var l in perTier) Note(l);

            // ---- all nine tiles: walkers on each
            GameSettings.QualityTier = 2; atm.enabled = false; atm.enabled = true; var tilesWith = new HashSet<string>();
            foreach (var tile in s.tiles)
            {
                var mid = new Vector3(tile.min.x + tile.size / 2, 0, tile.min.y + tile.size / 2); int nd = 0; float bd = float.MaxValue; for (int i = 0; i < g.nodes.Length; i++) { float d = (new Vector2(g.nodes[i].x, g.nodes[i].z) - new Vector2(mid.x, mid.z)).sqrMagnitude; if (d < bd) { bd = d; nd = i; } }
                m.Teleport(WorldStreamer.ToLocal(g.nodes[nd]) + Vector3.up * 0.1f, 0f); s.HoldHere(); yield return Settle(); node = nd; kp.Clear();
                yield return Walk(600, () => { foreach (var w in kp.Walkers) foreach (var x in s.tiles) if (x.Contains(WorldStreamer.ToTrue(w.local))) tilesWith.Add(x.scene); });
            }
            Check("KP-09", "Walkers on all nine tiles, and across their edges", tilesWith.Count == s.tiles.Length, $"{tilesWith.Count} of {s.tiles.Length}: {string.Join(" ", tilesWith.Select(x => x.Replace(FPSKitKesar.TileScene(""), "")).OrderBy(x => x))}");

            // ---- tiles leave and come back
            kw.GoTo(1); yield return Settle(); yield return Walk(300, null); atm.radiusFromTier = false; atm.radiusM = 30f; int lostGround = 0, onGone = 0; int before = kp.Walkers.Count;
            yield return Walk(600, () => { foreach (var w in kp.Walkers) { if (!w.grounded) lostGround++; bool loaded = false; foreach (var x in s.tiles) if (x.Contains(WorldStreamer.ToTrue(w.local))) loaded = s.IsLoaded(x.scene); if (!loaded) onGone++; } });
            int few = kp.Walkers.Count, tilesFew = s.LoadedTiles.Count(); atm.radiusFromTier = true; atm.enabled = false; atm.enabled = true; yield return Walk(900, null); int again = kp.Walkers.Count;
            Check("KP-10", "When the haze closes in and tiles unload, the walkers there go with them; when the tiles come back, so do walkers", onGone == 0 && lostGround == 0 && few < before && again >= WorldSettings.People.count[2] - 3, $"{before} walkers, then {few} with {tilesFew} tiles loaded; walker-frames on an unloaded tile {onGone}, without ground {lostGround}; again {again}");

            // ---- the origin moves under them
            yield return Walk(120, null); var trueBefore = kp.Walkers.ToDictionary(w => w, w => WorldStreamer.ToTrue(w.local)); int shifts = s.Shifts; s.ShiftOrigin(new Vector3(300f, 0f, -200f)); yield return null;
            float moved = trueBefore.Where(x => kp.Walkers.Contains(x.Key)).Select(x => (WorldStreamer.ToTrue(x.Key.local) - x.Value).magnitude).DefaultIfEmpty(0).Max(); int okAfter = 0;
            yield return Walk(300, () => { okAfter = kp.Walkers.Count(w => w.grounded && w.onNavmesh); });
            Check("KP-11", "An origin shift leaves every walker where it was in the world, on the ground and on the navmesh", s.Shifts == shifts + 1 && moved < 0.25f && okAfter == kp.Walkers.Count, $"shifted by (300, -200); largest change in true position over the frame {moved:0.000} m; {okAfter} of {kp.Walkers.Count} on the ground and navmesh afterwards");

            // ---- only the host moves them
            var where = kp.Walkers.ToDictionary(w => w, w => w.local); int sp = kp.Spawned; KesarPeople.AuthorityOverride = false; KesarPeople.CountOverride = WorldSettings.People.count[2] + 4;
            for (int f = 0; f < 90; f++) yield return null; float drift = where.Max(x => (x.Key.local - x.Value).magnitude); int spawnedAsClient = kp.Spawned - sp; KesarPeople.AuthorityOverride = null; KesarPeople.CountOverride = -1;
            for (int f = 0; f < 30; f++) yield return null; float driftHost = where.Where(x => kp.Walkers.Contains(x.Key)).Select(x => (x.Key.local - x.Value).magnitude).DefaultIfEmpty(0).Max();
            Check("KP-12", "Only the host spawns and moves walkers (NetSession.IsAuthority)", drift < 1e-4f && spawnedAsClient == 0 && driftHost > 0.1f, $"as a client for 3 s: moved {drift:0.0000} m, spawned {spawnedAsClient}; as the host again: moved {driftHost:0.00} m");

            // ---- FEAR-003: they run only from gunfire they see
            KesarPeople.Walker seer = null, blind = null; Vector3 seen = default, unseen = default;
            foreach (var w in kp.Walkers) { if (w.fear > 0.1f) continue; var fwd = Quaternion.Euler(0, w.yaw, 0) * Vector3.forward; var front = w.local + Vector3.up * 1.4f + fwd * 10f; var back = w.local + Vector3.up * 1.4f - fwd * 10f; if (seer == null && w.Sees(front)) { seer = w; seen = front; } else if (blind == null && w != seer && !w.Sees(back)) { blind = w; unseen = back; } }
            bool ranSeen = false, ranUnseen = false; float speed0 = 0f;
            if (blind != null) { NoiseSystem.Emit(unseen, 200f, NoiseKind.Gunfire, null); for (int f = 0; f < 10; f++) yield return null; ranUnseen = blind.fear > 0.5f; }
            if (seer != null) { speed0 = seer.speed; NoiseSystem.Emit(seen, 200f, NoiseKind.Gunfire, null); for (int f = 0; f < 45; f++) yield return null; ranSeen = seer.fear > 0.5f && seer.speed > seer.walkSpeed + 1.5f; }
            Check("KP-13", "Walkers run from gunfire they see, and not from gunfire behind them (FEAR-003)", seer != null && blind != null && ranSeen && !ranUnseen, $"seen: {(seer == null ? "no walker found" : $"fear {seer.fear:0.0}, speed {speed0:0.0} -> {seer.speed:0.0} m/s")}; behind: {(blind == null ? "no walker found" : $"fear {blind.fear:0.0}")}");

            // ---- a shot is an impact only
            var any = kp.Walkers.FirstOrDefault(w => w.fear < 0.5f) ?? kp.Walkers.FirstOrDefault(); bool unharmed = false; string shotWhat = "no walker";
            if (any != null)
            {
                var c = any.body; var from = c.transform.position + c.transform.forward * 6f + Vector3.up * 1.3f; bool hit = c.capsule.Raycast(new Ray(from, (c.transform.position + Vector3.up * 1.3f - from).normalized), out var h, 10f);
                var surface = hit ? FPSImpactManager.SurfaceOf(h) : ImpactSurface.Flesh; c.Shot(from); yield return null;
                unharmed = hit && surface != ImpactSurface.Flesh && !c.GetComponentInChildren<Health>(true) && !c.GetComponentInChildren<Hitbox>(true) && c.woundLinks.Length == 16 && c.woundLinks.All(x => !x.enabled) && any.fear > 0.5f && c.gameObject.activeSelf;
                shotWhat = $"the shot meets the body capsule: {hit}, as {surface} (an impact, no blood); Health {(bool)c.GetComponentInChildren<Health>(true)}, Hitbox {(bool)c.GetComponentInChildren<Hitbox>(true)}; wound links {c.woundLinks.Count(x => x.enabled)} of {c.woundLinks.Length} on; it ran: {any.fear > 0.5f}";
            }
            Check("KP-14", "Nobody can be harmed: a shot gives an impact only, the wound links stay off (PROTOTYPE-001, FP1.4)", unharmed, shotWhat);

            // ---- nothing kept: a recycled walker is nobody; looks apart from who they are; NPC-007's slots only
            var near = new List<KesarPeople.Walker>(); kp.Near(m.transform.position, 60f, near); foreach (var w in kp.Walkers) w.memory.Add("check");
            var bodies = kp.Walkers.Select(w => w.body).ToList(); kp.Clear(); bool cleared = bodies.All(b => !b.gameObject.activeSelf && b.Seed == 0 && b.Shown < 0); int leftAfter = kp.Walkers.Count; yield return null;   // checked before the next frame refills from the same pool
            bool noIds = KesarFolder() == _kesarBefore;
            Check("KP-15", "A recycled walker takes nothing with it: no id, no memory, its body back in the pool undressed (PROTOTYPE-002, NPC-006); NPC-007 has its slots only", cleared && noIds && leftAfter == 0, $"{bodies.Count} bodies back, all undressed: {cleared}; the Kesar save folder unchanged by them: {noIds}; NPC-007 slots: sight (KP-13), memory list, lookup within a radius ({near.Count} within 60 m) - memory and its spreading are not built");
            Check("KP-16", "How a walker looks is apart from who it is (NPC-003): bodies are a pool any walker wears, dressed from its seed", bodies.Select(b => b.body).Distinct().Count() >= 3 && bodies.Count >= 8, $"{bodies.Count} bodies of {bodies.Select(b => b.body).Distinct().Count()} kinds in the pool");
            yield return null;
        }
    }
}
#endif
