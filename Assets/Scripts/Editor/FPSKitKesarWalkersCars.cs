#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// NPC-011 (proposed) played: pedestrians keep out of the way of cars (M3 workstream C, C3; <c>FPSKitBatch.VerifyKesarCars</c>, on the
    /// Studio). Test cars reach the walkers through <see cref="KesarPeople.CarsOverride"/> (the same <see cref="KesarVehicles.Vehicle"/> lane
    /// A's registry gives; nothing is driven, so the check needs no traffic). A car from behind and from ahead in a shared lane, a car coming
    /// over a zebra crossing, a horn behind someone facing away (and the same car silent), several reaction times; then the placing hook
    /// (<see cref="KesarPeople.PlaceAt"/>, four modes at once). Every frame: nobody inside a car's body, no jump, nobody off the navmesh.
    /// Report Build/Kesar/kesar-cars.txt; exit 0 only when every check passes.
    /// </summary>
    public static class FPSKitKesarWalkersCars
    {
        static readonly List<string> _lines = new List<string>(); static int _failed; static readonly List<string> _errors = new List<string>();
        static void Check(string id, string what, bool ok, string detail) { if (!ok) _failed++; string s = $"{(ok ? "PASS" : "FAIL")} {id} {what} ({detail})"; _lines.Add(s); if (ok) Debug.Log("[Kesar] " + s); else Debug.LogError("[Kesar] " + s); }
        static void Note(string s) { _lines.Add("     " + s); Debug.Log("[Kesar] " + s); }
        static IEnumerator _run; static double _t0; static float _capture = -1f;
        static readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
        static readonly List<KesarVehicles.Vehicle> _cars = new List<KesarVehicles.Vehicle>();

        public static void Verify()
        {
            _lines.Clear(); _failed = 0; _errors.Clear(); _stack.Clear(); _cars.Clear();
            try
            {
                EditorSceneManager.OpenScene(FPSKitKesar.MainScene, OpenSceneMode.Single); FPSKitPlayMode.SuspendStartScene(); Application.logMessageReceived += OnLog;
                _run = Run(); _t0 = EditorApplication.timeSinceStartup; EditorApplication.update += Tick;
            }
            catch (Exception e) { Debug.LogError("[Kesar] FAIL cars check could not start: " + e); EditorApplication.Exit(1); }
        }

        static void OnLog(string m, string s, LogType t) { if ((t == LogType.Error || t == LogType.Exception || t == LogType.Assert) && !m.StartsWith("[Kesar]") && !FPSKitPlayMode.IsEditorNoise(m)) _errors.Add(m); }

        static bool Step()
        {
            if (_stack.Count == 0 && _run != null) { _stack.Push(_run); _run = null; }
            while (_stack.Count > 0) { var top = _stack.Peek(); if (!top.MoveNext()) { _stack.Pop(); continue; } if (top.Current is IEnumerator inner) { _stack.Push(inner); continue; } return true; }
            return false;
        }

        static void Tick()
        {
            try { if (EditorApplication.timeSinceStartup - _t0 > 1800) throw new Exception("longer than 30 minutes"); if (Step()) return; }
            catch (Exception e) { Check("KV-RUN", "ran to the end", false, e.ToString()); }
            EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog; if (_capture >= 0f) Time.captureDeltaTime = _capture;
            KesarPeople.CountOverride = -1; KesarPeople.CarsOverride = null; KesarPeople.CarsOn = null;
            Check("KV-ERR", "No errors in the console while playing", _errors.Count == 0, $"{_errors.Count}: {string.Join(" / ", _errors.Distinct().Take(6))}");
            Directory.CreateDirectory(FPSKitKesar.ReportDir); File.WriteAllLines(Path.Combine(FPSKitKesar.ReportDir, "kesar-cars.txt"), _lines);
            Debug.Log($"[Kesar] cars: {_lines.Count(l => l.StartsWith("PASS"))} passed, {_failed} failed"); EditorApplication.Exit(_failed == 0 ? 0 : 1);
        }

        /// <summary>What one scene saw of one walker, frame by frame.</summary>
        sealed class Seen { public float minGap = 99f, maxStep, firstMove = -1f, firstMode = -1f, maxLat, maxProgress, stillInside; public int inside, frames; public readonly HashSet<KesarPeople.CarMove> moves = new HashSet<KesarPeople.CarMove>(); public bool atEdge; }

        static KesarVehicles.Vehicle Car(Vector3 local, Vector3 forward, float speed) => new KesarVehicles.Vehicle { position = local, forward = forward.normalized, velocity = forward.normalized * speed, speed = speed, halfLength = 2.3f, halfWidth = 0.9f, driver = KesarVehicles.Driver.World };

        /// <summary>What a repeated-horn scene saw of each person (KV-19..22).</summary>
        sealed class Crowd
        {
            public float[] travel, lat, dirNow, runOn, sideWas, turnFrom, targetWas; public int[] reversals; public System.Text.StringBuilder[] turns; public KesarPeople.SideWhy[] runWhy; public float[] runAt; public Vector3[] was; public System.Text.StringBuilder[] trace; public Vector2[] band;
            public float maxStep, minApart = 99f, offBand; public int horns0, wait0, taken0;
            public Crowd(int n) { travel = new float[n]; lat = new float[n]; dirNow = new float[n]; runOn = new float[n]; reversals = new int[n]; trace = new System.Text.StringBuilder[n]; band = new Vector2[n]; turnFrom = new float[n]; targetWas = new float[n]; turns = new System.Text.StringBuilder[n]; runWhy = new KesarPeople.SideWhy[n]; runAt = new float[n]; for (int i = 0; i < n; i++) { trace[i] = new System.Text.StringBuilder(); turns[i] = new System.Text.StringBuilder(); targetWas[i] = float.NaN; band[i] = new Vector2(float.NaN, float.NaN); } }
        }

        /// <summary>Four horns 1.5 s apart from a standing car, then watches to <paramref name="seconds"/>: side travel, turn backs (10 cm the
        /// other way), steps, the nearest two people, the band, and a per-frame trace of side and band.</summary>
        static IEnumerator Horns(KesarPeople kp, IList<KesarPeople.Walker> ws, KesarVehicles.Vehicle c0, Crowd res, float seconds)
        {
            int n = ws.Count, given = 0; float t1 = Time.time; res.horns0 = kp.CarHorns; res.wait0 = kp.CarClaimWait; res.taken0 = kp.CarClaimTaken;
            res.sideWas = ws.Select(x => x.side).ToArray(); res.was = ws.Select(x => x.local).ToArray();
            while (Time.time - t1 < seconds)
            {
                float el = Time.time - t1;
                if (given < 4 && el >= given * 1.5f) { given++; kp.Heard(new KesarVehicles.Horn { car = null, position = c0.position, forward = c0.forward, reach = 30f, time = Time.time, driver = KesarVehicles.Driver.World }); }
                yield return null; el = Time.time - t1;
                for (int k = 0; k < n; k++)
                {
                    var x = ws[k]; var st = x.local - res.was[k]; st.y = 0f; res.maxStep = Mathf.Max(res.maxStep, st.magnitude); res.was[k] = x.local;
                    for (int j = k + 1; j < n; j++) { var d = ws[j].local - x.local; d.y = 0f; res.minApart = Mathf.Min(res.minApart, d.magnitude); }
                    kp.KeptBand(x, out float lo, out float hi); res.offBand = Mathf.Max(res.offBand, Mathf.Max(lo - x.side, x.side - hi));
                    res.trace[k].Append($"{el:0.00}:{x.side:0.00}"); if (lo != res.band[k].x || hi != res.band[k].y) { res.trace[k].Append($"[{lo:0.00},{hi:0.00}]"); res.band[k] = new Vector2(lo, hi); }
                    if (x.CarTarget != res.targetWas[k]) { res.trace[k].Append($"T{x.CarTarget:0.00}"); res.targetWas[k] = x.CarTarget; } res.trace[k].Append(' ');
                    KesarVehicles.TimeToReach(c0, x.local, out float l2); res.lat[k] = Mathf.Abs(l2);
                    float ds = x.side - res.sideWas[k]; res.sideWas[k] = x.side; if (Mathf.Abs(ds) < 1e-4f) continue; res.travel[k] += Mathf.Abs(ds); float sg = Mathf.Sign(ds);
                    if (res.dirNow[k] == 0f) res.dirNow[k] = sg;
                    if (sg == res.dirNow[k]) { res.runOn[k] = 0f; res.turnFrom[k] = x.side; }
                    else
                    {   // a turn back counts once it has gone 10 cm the other way; logged with where it turned, where it is, what moved it then, its target
                        if (res.runOn[k] == 0f) { res.runWhy[k] = x.sideWhy; res.runAt[k] = el; }
                        res.runOn[k] += Mathf.Abs(ds);
                        if (res.runOn[k] > 0.1f) { res.reversals[k]++; res.turns[k].Append($"{res.runAt[k]:0.00} s: {res.turnFrom[k]:0.00} -> {x.side:0.00} ({res.runWhy[k]}, now {x.sideWhy}, move {x.carMove}, target {x.CarTarget:0.00}, band [{lo:0.00},{hi:0.00}]); "); res.dirNow[k] = sg; res.runOn[k] = 0f; res.turnFrom[k] = x.side; }
                    }
                }
            }
        }

        static IEnumerator Run()
        {
            while (!EditorApplication.isPlaying) { EditorApplication.EnterPlaymode(); yield return null; }
            _capture = Time.captureDeltaTime; Time.captureDeltaTime = 1f / 30f; for (int i = 0; i < 10; i++) yield return null;
            var m = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(); var s = WorldStreamer.Instance; var kw = KesarWorld.Instance; var kp = KesarPeople.Instance; PlayerMotor.InputEnabled = false;
            if (!kp || kp.Graph == null || !kw || !s) { Check("KV-00", "Kesar scene with walkers", false, "no KesarPeople, routes, world or streamer"); yield break; }
            var g = kp.Graph; var r = KesarPeople.CarRules; float body = WorldSettings.PedestrianRadiusM, inBody = 0.9f + body, hornClear = inBody + r.clear_m + r.horn_side_m;
            Check("KV-00", "NPC-011's settings are read from data (WorldSettings people.cars) and on", r.on && r.react_s.Length == 2 && r.danger_s > 0f, $"on {r.on}, react {string.Join("-", r.react_s)} s, danger {r.danger_s} s, clear {r.clear_m} m");
            bool Ready() => !s.Holding && !KesarSave.Placing && s.tiles.All(t => t.DistanceTo(WorldStreamer.ToTrue(m.transform.position)) > s.loadRadius || s.IsLoaded(t.scene));
            IEnumerator Settle() { s.HoldHere(); double w0 = EditorApplication.timeSinceStartup; for (int i = 0; i < 5; i++) yield return null; while (!Ready() && EditorApplication.timeSinceStartup - w0 < 240) yield return null; for (int i = 0; i < 20; i++) yield return null; }
            KesarPeople.CountOverride = 0; kp.Clear(); KesarPeople.CarsOverride = _cars; KesarPeople.CarsOn = true;
            kw.GoTo(kw.places.Length > 1 ? 1 : 0); yield return Settle();
            var me = WorldStreamer.ToTrue(m.transform.position);

            {   // KV-25 (C3l, NPC-013): the experimental profiles are configurations only. The setting uses none (approved: counts 8/16/24,
                // every value as approved); each profile's overrides arrive where they should when chosen for a run, and clearing it gives
                // back exactly the approved settings.
                string before = KesarPeople.ProfileName; string r0 = JsonUtility.ToJson(KesarPeople.CarRules), d0 = JsonUtility.ToJson(KesarPeople.Density), c0 = JsonUtility.ToJson(KesarPeople.Crowd);
                var baseD = JsonUtility.FromJson<KesarPeople.DensityDoc>(d0); var bad = new List<string>(); var profs = KesarPeople.Profiles;
                bool Pair(float[] a) => a.Length == 0 || a.Length == 2 && a[0] >= 0f && a[0] <= a[1];
                foreach (var p in profs)
                {
                    if (p.counts.Length != 0 && (p.counts.Length != 3 || p.counts.Any(c => c < 0 || c > 64))) bad.Add($"{p.name}: counts");
                    if (p.status.IndexOf("experimental", StringComparison.OrdinalIgnoreCase) < 0) bad.Add($"{p.name}: not marked experimental");
                    if (!Pair(p.react_s) || !Pair(p.react_heard_s) || !Pair(p.react_horn_s) || !Pair(p.caution_range)) bad.Add($"{p.name}: a range");
                    if (p.near_mult.Length != 0 && p.near_mult.Length != 4) bad.Add($"{p.name}: near_mult");
                    KesarPeople.ProfileOverride = p.name;
                    if (KesarPeople.ProfileName != p.name) { bad.Add($"{p.name}: not chosen"); continue; }
                    for (int t = 0; t < 3 && p.counts.Length == 3; t++) if (KesarPeople.ProfileCount(t) != p.counts[t]) bad.Add($"{p.name}: count {t}");
                    if (p.react_s.Length == 2 && KesarPeople.CarRules.react_s[1] != p.react_s[1]) bad.Add($"{p.name}: react_s");
                    if (p.pass_m >= 0f && KesarPeople.Crowd.pass_m != p.pass_m) bad.Add($"{p.name}: pass_m");
                    if (p.near_mult.Length == 4 && Mathf.Abs(KesarPeople.Density.near_per_100m_bazaar - baseD.near_per_100m_bazaar * p.near_mult[0]) > 1e-5f) bad.Add($"{p.name}: near share");
                    foreach (var dd in p.districts) if (dd.r > 0f && Mathf.Abs(p.DistrictMult(new Vector3(dd.x, 0f, dd.z)) - dd.near_mult) > 1e-5f) bad.Add($"{p.name}: district {dd.name}");
                }
                KesarPeople.ProfileOverride = null;
                bool back = KesarPeople.ProfileName == "approved" && JsonUtility.ToJson(KesarPeople.CarRules) == r0 && JsonUtility.ToJson(KesarPeople.Density) == d0 && JsonUtility.ToJson(KesarPeople.Crowd) == c0;
                Check("KV-25", "Experimental people profiles are configurations only: the setting uses none (approved), each one's counts (64 at most), density, districts, crowd and reactions apply when chosen, and clearing gives back the approved settings exactly",
                      before == "approved" && back && bad.Count == 0 && profs.Length > 0, $"in use {before}, {profs.Length} profiles ({string.Join(", ", profs.Select(p => p.name))}), problems {(bad.Count == 0 ? "none" : string.Join("; ", bad))}, approved again {back}");
            }

            // a lane (no pavement: people and cars share it), wide enough to stand clear in, and a zebra crossing, near the bazaar place
            int lane = -1, zebra = -1; float laneD = 150f, zebraD = 150f;
            for (int l = 0; l < g.links.Length; l++)
            {
                var L = g.links[l]; var mid = g.Point(l, L.length / 2f, 0f) - me; mid.y = 0f; float d = mid.magnitude;
                if (L.kind == KesarWalkGraph.Lane && L.length >= 30f && !kp.IsNarrow(l) && d < laneD) { g.Band(l, L.length * 0.6f, out float lo, out float hi); if (hi - lo >= 2.4f) { lane = l; laneD = d; } }
                if (L.kind == KesarWalkGraph.Zebra && L.length >= 5f && d < zebraD) { zebra = l; zebraD = d; }
            }
            Check("KV-01", "A shared lane 2.4 m wide or more, 30 m long, and a zebra crossing near the bazaar place", lane >= 0 && zebra >= 0, $"lane {lane} ({laneD:0} m away), zebra {zebra} ({zebraD:0} m away)");
            if (lane < 0 || zebra < 0) yield break;
            int offNav0 = kp.OffNavmesh;

            // the player 26-40 m off, out of the walker's way (Think gives way to a player within 24 m)
            IEnumerator Away(Vector3 truePoint)
            {
                Vector3 best = truePoint; float bd = float.MaxValue;
                foreach (var (link, t) in kp.AllPlaces) { var p = g.Point(link, t, 0f); var q = p - truePoint; q.y = 0f; float d = q.magnitude; if (d < 26f || d > 40f || link == lane || link == zebra) continue; if (Mathf.Abs(d - 30f) < bd) { bd = Mathf.Abs(d - 30f); best = p; } }
                m.Teleport(WorldStreamer.ToLocal(best) + Vector3.up * 0.1f, m.transform.eulerAngles.y); yield return Settle();
            }

            // one scene: the walker and the car each frame until the car is 12 m past (or the limit); the test car moves itself
            IEnumerator Watch(KesarPeople.Walker w, float limit, Seen seen, Func<float> progress = null, Action<float> each = null)
            {
                float t0 = Time.time; var was = w.local; float side0 = w.side; float stillFor = 0f;
                while (Time.time - t0 < limit && w.body)
                {
                    yield return null; float dt = Time.deltaTime; each?.Invoke(Time.time - t0);
                    if (seen.firstMode < 0f && w.carMove != KesarPeople.CarMove.None) seen.firstMode = Time.time - t0;
                    for (int i = 0; i < _cars.Count; i++) { var c = _cars[i]; c.position += c.velocity * dt; _cars[i] = c; }
                    seen.frames++; var step = w.local - was; step.y = 0f; seen.maxStep = Mathf.Max(seen.maxStep, step.magnitude); was = w.local; seen.moves.Add(w.carMove);
                    if (seen.firstMove < 0f && Mathf.Abs(w.side - side0) > 0.05f) seen.firstMove = Time.time - t0;
                    if (progress != null) seen.maxProgress = Mathf.Max(seen.maxProgress, progress());
                    g.Band(w.link, w.t, out float lo, out float hi); if (w.side <= lo + 0.15f || w.side >= hi - 0.15f) seen.atEdge = true;
                    if (_cars.Count == 0) continue; var v = _cars[0]; KesarVehicles.TimeToReach(v, w.local, out float lat); seen.maxLat = Mathf.Max(seen.maxLat, Mathf.Abs(lat));
                    var off = w.local - v.position; off.y = 0f; float along = Vector3.Dot(off, v.forward);
                    {   // standing still inside the car's path (its line within its half width plus the body) while it comes within 3 m
                        float ahead = along - v.halfLength; bool inPath = Mathf.Abs(lat) < v.halfWidth + body && ahead > 0f && ahead < 3f && Mathf.Abs(v.speed) > 0.2f;
                        stillFor = inPath && step.magnitude < 0.01f ? stillFor + dt : 0f; seen.stillInside = Mathf.Max(seen.stillInside, stillFor);
                    }
                    if (Mathf.Abs(along) <= v.halfLength + body) { seen.minGap = Mathf.Min(seen.minGap, Mathf.Abs(lat) - v.halfWidth - body); if (Mathf.Abs(lat) < v.halfWidth + body) seen.inside++; }   // beside the car's body: the gap to its side
                    if (along < -v.halfLength - 12f) break;
                }
            }
            string Moves(Seen x) => string.Join(",", x.moves.Where(k => k != KesarPeople.CarMove.None));

            // ---- in the lane: a car from behind (heard), three walkers' own reaction times, then from ahead (seen)
            var laneL = g.links[lane]; var ld = g.Dir(lane); var reactions = new List<(KesarPeople.CarCause cause, float measured, float own, bool cut)>();
            // one from behind (heard: at 6 m/s it is heard so late that the 2 s guard cuts its delay short), three from ahead (seen: their own delays run in full, KV-06)
            foreach (bool behind in new[] { true, false })
                for (int round = 0; round < (behind ? 1 : 3); round++)
                {
                    string id = behind ? "KV-02" : $"KV-0{3 + round}";
                    float t0 = laneL.length * 0.6f; var at = g.Point(lane, t0, 0f); yield return Away(at); kp.Clear(); _cars.Clear(); kp.Reseed(4100u + (uint)round * 17u + (behind ? 0u : 999u));
                    var w = kp.PlaceAt(at, Quaternion.LookRotation(ld).eulerAngles.y, KesarPeople.PlaceMode.WalkingAlong); if (w == null) { Check(id, "a walker placed in the lane", false, "PlaceAt gave null"); continue; }
                    w.line = w.side * w.dir; for (int i = 0; i < 10; i++) yield return null;   // held on its line: the side moves only for the car (KV-06 read the drift to its own line, 0.17 s every time)
                    var line = WorldStreamer.ToLocal(g.Point(lane, w.t, w.side)); var f = behind ? ld : -ld; _cars.Add(Car(line - f * 26f, f, 6f));
                    int room0 = kp.CarNoRoom; var seen = new Seen(); yield return Watch(w, 12f, seen); reactions.Add((w.carCause, w.carReactedAt >= 0f && w.carCauseAt >= 0f ? w.carReactedAt - w.carCauseAt : -1f, w.carDelay, w.carCut));
                    Note($"{id}: cause {w.carCause} at {w.carCauseAt:0.00}, own delay {w.carDelay:0.00} s{(w.carCut ? " (cut short: the car came within close_m or guard_s)" : "")}, moved for it {(w.carReactedAt >= 0f ? (w.carReactedAt - w.carCauseAt).ToString("0.00") + " s after the stimulus" : "never")}");
                    Check(id, $"A car {(behind ? "from behind (heard)" : "from ahead (seen)")} in a shared lane at 6 m/s: the walker steps clear of its body (NPC-011), by walking",
                          seen.moves.Contains(KesarPeople.CarMove.Aside) && seen.inside == 0 && seen.maxStep < 0.3f && (seen.minGap >= 0f || seen.atEdge && kp.CarNoRoom > room0),
                          $"moves {Moves(seen)}, first side step after {seen.firstMove:0.00} s, gap to the car's side while beside it {seen.minGap:0.00} m, frames inside its body {seen.inside}, at the band's edge {seen.atEdge}, no room {kp.CarNoRoom - room0}, biggest step {seen.maxStep:0.000} m, {seen.frames} frames");
                }
            {   // measured from the stimulus that caused each reaction (sight or engine), only where nothing cut it short
                const float frame = 1f / 30f + 0.01f;
                var full = reactions.Where(x => (x.cause == KesarPeople.CarCause.Sight || x.cause == KesarPeople.CarCause.Engine) && !x.cut && x.measured >= 0f).ToList();
                bool inRange = full.All(x => { var rr = x.cause == KesarPeople.CarCause.Sight ? r.react_s : r.react_heard_s; return x.measured >= rr[0] - frame && x.measured <= rr[1] + frame && Mathf.Abs(x.measured - x.own) <= frame; });
                Check("KV-06", "Reaction times are a person's, measured from the stimulus (sight or engine): each walker's own delay within react_s / react_heard_s, moved for the car that long after it, and not all the same",
                      full.Count >= 3 && inRange && full.Max(x => x.measured) - full.Min(x => x.measured) >= 0.05f && reactions.All(x => x.measured >= 0f),
                      string.Join("; ", reactions.Select(x => $"{x.cause}{(x.cut ? " cut short" : "")}: own {x.own:0.00} s, moved {x.measured:0.00} s after it")));
            }

            // ---- a zebra crossing: a car coming over it, the walker just off the kerb
            {
                var zl = g.links[zebra]; var zd = g.Dir(zebra); var at = g.Point(zebra, 0.4f, 0f); yield return Away(at); kp.Clear(); _cars.Clear(); kp.Reseed(5150u);
                var w = kp.PlaceAt(at, Quaternion.LookRotation(zd).eulerAngles.y, KesarPeople.PlaceMode.Crossing);
                if (w == null) Check("KV-07", "a walker placed on the crossing", false, "PlaceAt gave null");
                else
                {
                    int dir0 = w.dir; float start = w.t; Func<float> prog = () => w.dir == dir0 ? Mathf.Abs(w.t - start) : 0f;
                    var road = new Vector3(-zd.z, 0f, zd.x); var mid = WorldStreamer.ToLocal(g.Point(zebra, zl.length / 2f, 0f)); _cars.Add(Car(mid - road * 30f, road, 8f));
                    var seen = new Seen(); yield return Watch(w, 12f, seen, prog);
                    Check("KV-07", "A car coming over a zebra crossing at 8 m/s: the walker off the kerb waits there, goes back or hurries on, and is never in its path (NPC-011)",
                          seen.inside == 0 && seen.maxStep < 0.3f && seen.moves.Any(k => k == KesarPeople.CarMove.Wait || k == KesarPeople.CarMove.Back || k == KesarPeople.CarMove.Hurry),
                          $"moves {Moves(seen)}, furthest onto the crossing while the car came {seen.maxProgress:0.00} of {zl.length:0.0} m, frames inside its body {seen.inside}, gap to its side while beside it {seen.minGap:0.00} m, biggest step {seen.maxStep:0.000} m");
                }
            }

            // ---- a horn behind someone standing with their back to it (first the same car silent: nothing happens)
            // (the car stands 6 m behind; at a standstill an engine is no danger, so even a hearing person waits for the horn)
            foreach (bool honk in new[] { false, true })
            {
                float t0 = laneL.length * 0.5f; var at = g.Point(lane, t0, 0f); yield return Away(at); kp.Clear(); _cars.Clear(); kp.Reseed(6200u);
                var w = kp.PlaceAt(at, Quaternion.LookRotation(ld).eulerAngles.y, KesarPeople.PlaceMode.FacingAway);   // the car's travel heading: it stands 6 m behind, facing the same way
                string id = honk ? "KV-09" : "KV-08";
                if (w == null) { Check(id, "a walker placed in the lane", false, "PlaceAt gave null"); continue; }
                for (int i = 0; i < 10; i++) yield return null;
                var line = WorldStreamer.ToLocal(g.Point(lane, w.t, w.side)); _cars.Add(Car(line - ld * 6f, ld, 0f)); var c0 = _cars[0];
                int horns0 = kp.CarHorns; if (honk) kp.Heard(new KesarVehicles.Horn { car = null, position = c0.position, forward = c0.forward, reach = 30f, time = Time.time, driver = KesarVehicles.Driver.World });
                var seen = new Seen(); yield return Watch(w, 4f, seen);
                if (!honk) Check(id, "A car standing silent behind someone facing away: they do not react (a parked or waiting car is no danger)", seen.firstMove < 0f && !seen.moves.Contains(KesarPeople.CarMove.Aside), $"moves {Moves(seen)}, side moved {(seen.firstMove < 0f ? "never" : "after " + seen.firstMove.ToString("0.00") + " s")}");
                else Check(id, "The same car honks: they react after a moment (react_horn_s) and step clear of its line, by walking (NPC-011)",
                           kp.CarHorns > horns0 && w.carCause == KesarPeople.CarCause.Horn && w.carReactedAt - w.carCauseAt >= r.react_horn_s[0] - 0.01f && w.carReactedAt - w.carCauseAt <= r.react_horn_s[1] + 1f / 30f + 0.01f && seen.firstMove >= r.react_horn_s[0] && seen.firstMove <= r.react_horn_s[1] + 1f && (seen.maxLat >= inBody || seen.atEdge) && seen.maxLat <= hornClear + 0.5f && seen.maxStep < 0.3f,
                           $"meant for them {kp.CarHorns - horns0}, cause {w.carCause}, moved for it {w.carReactedAt - w.carCauseAt:0.00} s after the horn (own delay {w.carDelay:0.00} s), first side step after {seen.firstMove:0.00} s (horn delay {r.react_horn_s[0]}-{r.react_horn_s[1]} s), furthest from its line {seen.maxLat:0.00} m (its body's side {inBody:0.00} m, just clear {hornClear:0.00} m, no more than 0.5 m past it), at the band's edge {seen.atEdge}, biggest step {seen.maxStep:0.000} m");
            }

            // ---- the close-contact patterns from job 20261223-155326 (lane A's drives): nobody stands, slows or walks into a close car's path
            IEnumerator Close(string id, string what, KesarPeople.PlaceMode mode, float headingSign, Func<KesarPeople.Walker, KesarVehicles.Vehicle> car, bool wantStill, Action<float> each = null, bool deafCheck = false)
            {
                float t0 = laneL.length * 0.5f; var at = g.Point(lane, t0, 0f); yield return Away(at); kp.Clear(); _cars.Clear(); kp.Reseed(7300u + (uint)id.GetHashCode());
                var w = kp.PlaceAt(at, Quaternion.LookRotation(ld * headingSign).eulerAngles.y, mode); if (w == null) { Check(id, what, false, "PlaceAt gave null"); yield break; }
                w.line = w.side * w.dir; for (int i = 0; i < 10; i++) yield return null;
                _cars.Add(car(w)); var seen = new Seen(); yield return Watch(w, 10f, seen, null, each);
                Check(id, what, seen.inside == 0 && seen.stillInside < 0.25f && seen.maxStep < 0.3f && (seen.maxLat >= inBody || seen.atEdge),
                      $"moves {Moves(seen)}, moving for the car after {seen.firstMode:0.00} s, frames inside its body {seen.inside}, longest still in its path within 3 m {seen.stillInside:0.00} s, gap beside it {seen.minGap:0.00} m, furthest from its line {seen.maxLat:0.00} m, at the edge {seen.atEdge}, biggest step {seen.maxStep:0.000} m");
            }
            Vector3 OnLine(KesarPeople.Walker w) => WorldStreamer.ToLocal(g.Point(lane, w.t, w.side));
            yield return Close("KV-13", "Standing in a shared lane, a car already 4 m off at 2.4 m/s on its line: they move out at once and never stand in its path", KesarPeople.PlaceMode.Standing, 1f, w => Car(OnLine(w) - ld * (4f + 2.3f), ld, 2.4f), true);
            yield return Close("KV-14", "Walking towards a slow car (0.6 m/s) 0.6 m off its line, head on: they step out, never beside its body inside it", KesarPeople.PlaceMode.WalkingAlong, 1f, w => Car(OnLine(w) + ld * 9f + Vector3.Cross(Vector3.up, -ld) * 0.6f, -ld, 0.6f), false);
            yield return Close("KV-15", "A car coming on a slant (30 degrees) at 3 m/s, aimed at someone standing: they go to the side away from where it will pass, never into it", KesarPeople.PlaceMode.Standing, 1f, w => { var dd = Quaternion.Euler(0f, 30f, 0f) * ld; return Car(OnLine(w) - dd * 10f, dd, 3f); }, true);
            {   // stepping onto a crossing in front of a close car: they wait at the kerb, outside its path
                var zl = g.links[zebra]; var zd = g.Dir(zebra); var at = g.Point(zebra, 0.4f, 0f); yield return Away(at); kp.Clear(); _cars.Clear(); kp.Reseed(7700u);
                var w = kp.PlaceAt(at, Quaternion.LookRotation(zd).eulerAngles.y, KesarPeople.PlaceMode.Crossing);
                if (w == null) Check("KV-16", "a walker placed on the crossing", false, "PlaceAt gave null");
                else
                {
                    int dir0 = w.dir; float start = w.t; Func<float> prog = () => w.dir == dir0 ? Mathf.Abs(w.t - start) : 0f;
                    var road = new Vector3(-zd.z, 0f, zd.x); var kerbLine = WorldStreamer.ToLocal(g.Point(zebra, Mathf.Min(zl.length / 2f, 2.5f), 0f));   // its line 2 m into the crossing
                    _cars.Add(Car(kerbLine - road * (6f + 2.3f), road, 2.4f)); var seen = new Seen(); yield return Watch(w, 10f, seen, prog);
                    Check("KV-16", "Just off the kerb with a car 6 m from the crossing at 2.4 m/s, its line 2 m ahead: they do not step into its path (wait, or go back)",
                          seen.inside == 0 && seen.stillInside < 0.25f && seen.moves.Any(k => k == KesarPeople.CarMove.Wait || k == KesarPeople.CarMove.Back) && seen.maxStep < 0.3f,
                          $"moves {Moves(seen)}, furthest onto the crossing {seen.maxProgress:0.00} m, frames inside its body {seen.inside}, still in its path {seen.stillInside:0.00} s, biggest step {seen.maxStep:0.000} m");
                }
            }
            {   // facing away: a slow engine is heard close (realism); the deaf test mode hears the horn only (lane A's horn case)
                foreach (bool deafOne in new[] { false, true })
                {
                    string id = deafOne ? "KV-18" : "KV-17"; float t0 = laneL.length * 0.5f; var at = g.Point(lane, t0, 0f); yield return Away(at); kp.Clear(); _cars.Clear(); kp.Reseed(7900u);
                    var w = kp.PlaceAt(at, Quaternion.LookRotation(ld).eulerAngles.y, deafOne ? KesarPeople.PlaceMode.FacingAwayDeaf : KesarPeople.PlaceMode.FacingAway);
                    if (w == null) { Check(id, "a walker placed in the lane", false, "PlaceAt gave null"); continue; }
                    w.line = w.side * w.dir; for (int i = 0; i < 10; i++) yield return null;
                    var line = WorldStreamer.ToLocal(g.Point(lane, w.t, w.side)); _cars.Add(Car(line - ld * (12f + 2.3f), ld, 1.5f)); bool honked = false; int horns0 = kp.CarHorns; float hornAt = -1f; float noticedGap = -1f; var stood = w.local; float movedBefore = -1f;
                    var seen = new Seen();
                    yield return Watch(w, deafOne ? 12f : 9f, seen, null, el =>
                    {
                        var c = _cars[0]; var off = w.local - c.position; off.y = 0f; float gap = Vector3.Dot(off, c.forward) - c.halfLength;
                        if (noticedGap < 0f && w.carNoticedAt >= 0f) noticedGap = gap;
                        if (deafOne && gap < 3f && c.speed > 0f) { c.speed = 0f; c.velocity = Vector3.zero; _cars[0] = c; }   // the driver stops 3 m short of them
                        if (deafOne && !honked && c.speed == 0f && el > 6f) { var mv = w.local - stood; mv.y = 0f; movedBefore = mv.magnitude; honked = true; hornAt = el; kp.Heard(new KesarVehicles.Horn { car = null, position = c.position, forward = c.forward, reach = 30f, time = Time.time, driver = KesarVehicles.Driver.World }); }
                    });
                    if (!deafOne) Check(id, $"Facing away, a car coming up behind at walking pace (1.5 m/s): the engine is heard close (within hear_slow_m..hear_m by speed) and they step out of its path",
                                        noticedGap >= 0f && noticedGap <= r.hear_m && seen.inside == 0 && (seen.maxLat >= inBody || seen.atEdge), $"noticed with the car's front {noticedGap:0.0} m off, moves {Moves(seen)}, frames inside its body {seen.inside}, furthest from its line {seen.maxLat:0.00} m");
                    else Check(id, "Test mode face-away-deaf: the same car comes up and stops 3 m behind unheard (no reaction); its horn then moves them out of its line",
                               honked && kp.CarHorns > horns0 && movedBefore >= 0f && movedBefore < 0.05f && w.carCause == KesarPeople.CarCause.Horn && w.carReactedAt - w.carCauseAt >= r.react_horn_s[0] - 0.01f && w.carReactedAt - w.carCauseAt <= r.react_horn_s[1] + 1f / 30f + 0.01f && seen.firstMode >= hornAt && seen.firstMode <= hornAt + r.react_horn_s[1] + 0.3f && (seen.maxLat >= inBody || seen.atEdge) && seen.maxLat <= hornClear + 0.5f && w.stander && float.IsInfinity(w.pause),
                               $"cause {w.carCause}, moved for it {w.carReactedAt - w.carCauseAt:0.00} s after the horn; stood {movedBefore:0.00} m from its place until the horn at {hornAt:0.0} s, first move for the car at {seen.firstMode:0.00} s, furthest from its line {seen.maxLat:0.00} m (just clear {hornClear:0.00} m), horns meant {kp.CarHorns - horns0}, standing again at the end {(float.IsInfinity(w.pause) ? "yes" : "no")}");
                }
            }

            // ---- repeated horns: 4 over 6 s at one person, at three together, at six in pairs (C3g: the inner of each pair cannot have the
            // outer one's spot); one step clear, then they hold (no new steps, no drifting back and forth, no jump). Then a crowd three abreast
            // in a narrow lane (KV-22): who cannot fit waits along the band, nobody is pushed into another or off the band.
            foreach (int crowd in new[] { 1, 3, 6 })
            {
                string id = crowd == 1 ? "KV-19" : crowd == 3 ? "KV-20" : "KV-21"; float t0 = laneL.length * 0.5f; var at = g.Point(lane, t0, 0f); yield return Away(at); kp.Clear(); _cars.Clear(); kp.Reseed(8100u + (uint)crowd);
                g.Band(lane, t0, out float blo, out float bhi); float roomSg = bhi >= -blo ? 1f : -1f;
                var list = new List<(Vector3, float, KesarPeople.PlaceMode)>();
                if (crowd < 6) for (int k = 0; k < crowd; k++) list.Add((g.Point(lane, t0 + (k - (crowd - 1) / 2f) * 2.6f, 0f), Quaternion.LookRotation(ld).eulerAngles.y, KesarPeople.PlaceMode.FacingAway));
                else for (int k = 0; k < 6; k++) list.Add((g.Point(lane, t0 + (k / 2 - 1) * 2.6f, roomSg * (k % 2 == 0 ? 0.2f : 1.1f)), Quaternion.LookRotation(ld).eulerAngles.y, KesarPeople.PlaceMode.FacingAway));   // pairs 0.9 m apart across, both on the roomier side of the car's line
                var ws = kp.PlaceAll(list); if (ws.Any(x => x == null)) { Check(id, "people placed in the lane", false, "PlaceAt gave null"); continue; }
                foreach (var x in ws) x.line = x.side * x.dir; for (int i = 0; i < 10; i++) yield return null;
                var back = ws.OrderBy(x => Vector3.Dot(x.local, ld)).First(); var line = WorldStreamer.ToLocal(g.Point(lane, back.t, crowd < 6 ? back.side : 0f)); _cars.Add(Car(line - ld * (6f + 2.3f), ld, 0f)); var c0 = _cars[0];   // standing 6 m behind the last of them
                var res = new Crowd(crowd); yield return Horns(kp, ws, c0, res, 10f);
                bool ok = kp.CarHorns - res.horns0 >= 4 * crowd && res.maxStep < 0.3f && res.minApart >= 2f * body - 0.05f;
                for (int k = 0; k < crowd; k++) ok &= ws[k].carCause == KesarPeople.CarCause.Horn && res.reversals[k] == 0 && res.travel[k] <= hornClear + 0.6f && res.lat[k] <= hornClear + 0.5f && ws[k].carReactedAt - ws[k].carCauseAt >= r.react_horn_s[0] - 0.01f && (crowd < 6 || res.lat[k] >= inBody);
                Check(id, $"Four horns over 6 s at {(crowd == 1 ? "one person" : crowd == 3 ? "three people together" : "six people in pairs")} facing away: one step clear (no more than just clear plus 0.6 m of side travel), then they hold: no turn back, no jump, nobody nearer another than two bodies, the reaction from the first horn{(crowd == 6 ? ", everyone out of the car's body" : "")}",
                      ok, $"horns meant {kp.CarHorns - res.horns0} of {4 * crowd}, biggest step {res.maxStep:0.000} m, nearest two {res.minApart:0.00} m, claims waited {kp.CarClaimWait - res.wait0} taken {kp.CarClaimTaken - res.taken0}; " + string.Join("; ", Enumerable.Range(0, crowd).Select(k => $"#{k}: cause {ws[k].carCause}, moved {ws[k].carReactedAt - ws[k].carCauseAt:0.00} s after the first horn, side travel {res.travel[k]:0.00} m, turns back {res.reversals[k]}, from the line {res.lat[k]:0.00} m")));
                for (int k = 0; k < crowd; k++) if (res.turns[k].Length > 0) Note($"{id} #{k} turns back: {res.turns[k]}");
                if (crowd > 1) for (int k = 0; k < crowd; k++) Note($"{id} #{k} trace (s: side [lo, hi] when it changes, T target when it changes): {res.trace[k]}");
            }
            {   // KV-22: three abreast in a narrow shared lane, the car's line through the middle one
                int narrow = -1; float nd = 400f;
                for (int l = 0; l < g.links.Length; l++)
                {
                    var L = g.links[l]; if (L.kind != KesarWalkGraph.Lane || L.length < 20f) continue; g.Band(l, L.length * 0.5f, out float lo, out float hi); if (hi - lo < 1.6f || hi - lo > 2.6f || lo > -0.75f || hi < 0.75f) continue;
                    var mid = g.Point(l, L.length / 2f, 0f) - me; mid.y = 0f; if (mid.magnitude < nd) { nd = mid.magnitude; narrow = l; }
                }
                if (narrow < 0) Check("KV-22", "A narrow shared lane (1.6-2.6 m) for a crowd three abreast", false, "none within 400 m");
                else
                {
                    var NL = g.links[narrow]; float t0 = NL.length * 0.5f; var nld = g.Dir(narrow); yield return Away(g.Point(narrow, t0, 0f)); kp.Clear(); _cars.Clear(); kp.Reseed(8200u);
                    var list = new List<(Vector3, float, KesarPeople.PlaceMode)>(); for (int k = 0; k < 6; k++) list.Add((g.Point(narrow, t0 + (k / 3) * 2.6f, (k % 3 - 1) * 0.7f), Quaternion.LookRotation(nld).eulerAngles.y, KesarPeople.PlaceMode.FacingAway));
                    var ws = kp.PlaceAll(list);
                    if (ws.Any(x => x == null)) Check("KV-22", "people placed in the narrow lane", false, "PlaceAt gave null");
                    else
                    {
                        foreach (var x in ws) x.line = x.side * x.dir; for (int i = 0; i < 10; i++) yield return null;
                        var back = ws.OrderBy(x => Vector3.Dot(x.local, nld)).First(); var line = WorldStreamer.ToLocal(g.Point(narrow, back.t, 0f)); _cars.Add(Car(line - nld * (6f + 2.3f), nld, 0f)); var c0 = _cars[0];
                        var res = new Crowd(6); yield return Horns(kp, ws, c0, res, 10f);
                        bool ok = kp.CarHorns - res.horns0 >= 24 && res.maxStep < 0.3f && res.minApart >= 2f * body - 0.05f && res.offBand <= 0.1f && kp.CarClaimWait + kp.CarClaimTaken > res.wait0 + res.taken0;
                        for (int k = 0; k < 6; k++) ok &= ws[k].carCause == KesarPeople.CarCause.Horn && res.reversals[k] == 0;
                        Check("KV-22", "Four horns at six people three abreast in a narrow lane: each steps to a spot of its own or waits where it is along the band (claimed spots); nobody nearer another than two bodies, off the band, turned back or jumped",
                              ok, $"lane {narrow} ({NL.length:0} m, {nd:0} m away), horns meant {kp.CarHorns - res.horns0} of 24, biggest step {res.maxStep:0.000} m, nearest two {res.minApart:0.00} m, furthest off the band {res.offBand:0.00} m, claims waited {kp.CarClaimWait - res.wait0} taken {kp.CarClaimTaken - res.taken0}; " + string.Join("; ", Enumerable.Range(0, 6).Select(k => $"#{k}: cause {ws[k].carCause}, side travel {res.travel[k]:0.00} m, turns back {res.reversals[k]}, from the line {res.lat[k]:0.00} m")));
                        for (int k = 0; k < 6; k++) if (res.turns[k].Length > 0) Note($"KV-22 #{k} turns back: {res.turns[k]}");
                        for (int k = 0; k < 6; k++) Note($"KV-22 #{k} trace (s: side [lo, hi] when it changes, T target when it changes): {res.trace[k]}");
                    }
                }
                _cars.Clear();
            }

            {   // KV-23 (C3h): job 20261224-075828 drive bazaar-n at 15 fps ended at the north mouth of the Station Road junction
                // (J:RD-000042+047+048, true -4170, 1105): a walker stood in the car's lane while it crept behind at 0.6 m/s and 24 horns moved
                // nobody. Here: an ordinary walker (not a test stander) stopped there to cross, a car coming out of the bazaar towards it at
                // 0.6 m/s, honking every 1.5 s, stopping 1.5 m short as a driver would. It must be out of the car's way within the horn delay
                // plus its walking time.
                var jx = new Vector3(-4170f, 0f, 1105f); int node = -1, jl = -1; float best = 30f;
                for (int n = 0; n < g.nodes.Length; n++)
                {
                    var d = g.nodes[n] - jx; d.y = 0f; if (d.magnitude >= best) continue; int pickL = -1; float len = 0f;
                    for (int l = 0; l < g.links.Length; l++) { var L = g.links[l]; if ((L.a == n || L.b == n) && L.kind == KesarWalkGraph.Lane && L.length >= 10f && L.length > len) { len = L.length; pickL = l; } }
                    if (pickL >= 0) { best = d.magnitude; node = n; jl = pickL; }
                }
                if (node < 0) Check("KV-23", "The Station Road junction's north mouth (a shared lane ending within 30 m of -4170, 1105)", false, "no such lane end in the walking graph");
                else
                {
                    var JL = g.links[jl]; bool atA = JL.a == node; float tP = atA ? 1f : JL.length - 1f; var f = atA ? -g.Dir(jl) : g.Dir(jl);   // the car comes along the lane towards the junction
                    var pTrue = g.Point(jl, tP, 0f); yield return Away(pTrue); kp.Clear(); _cars.Clear(); kp.Reseed(8300u);
                    var across = new Vector3(-f.z, 0f, f.x); var ws = kp.PlaceAll(new List<(Vector3, float, KesarPeople.PlaceMode)> { (pTrue, Quaternion.LookRotation(across).eulerAngles.y, KesarPeople.PlaceMode.Standing) });
                    var x = ws.Count == 1 ? ws[0] : null;
                    if (x == null) Check("KV-23", "a walker placed at the junction mouth", false, "PlaceAt gave null");
                    else
                    {
                        x.stander = false; x.line = null; x.pause = 30f; for (int i = 0; i < 10; i++) yield return null;   // an ordinary walker stopped to cross (pause, not a fixture's stand)
                        _cars.Add(Car(x.local - f * (6f + 2.3f), f, 0.6f)); KesarVehicles.TimeToReach(_cars[0], x.local, out float lat0);
                        int horns0 = kp.CarHorns, given = 0, inside = 0; float t1 = Time.time, clearAt = -1f, maxStep = 0f, firstHorn = -1f; var was = x.local;
                        while (Time.time - t1 < 12f)
                        {
                            float el = Time.time - t1, dt = Time.deltaTime; var c = _cars[0];
                            if (given < 4 && el >= given * 1.5f) { given++; if (firstHorn < 0f) firstHorn = el; kp.Heard(new KesarVehicles.Horn { car = null, position = c.position, forward = c.forward, reach = 30f, time = Time.time, driver = KesarVehicles.Driver.World }); }
                            float tt = KesarVehicles.TimeToReach(c, x.local, out float lat); var dd = x.local - c.position; dd.y = 0f; float front = Vector3.Dot(dd, c.forward) - c.halfLength;
                            bool inPath = Mathf.Abs(lat) < inBody, stop = inPath && front < 1.5f && front > -2f * c.halfLength;
                            float v = stop ? 0f : 0.6f; c.position += c.forward * v * dt; c.speed = v; c.velocity = c.forward * v; _cars[0] = c;
                            yield return null;
                            var st = x.local - was; st.y = 0f; maxStep = Mathf.Max(maxStep, st.magnitude); was = x.local;
                            KesarVehicles.TimeToReach(_cars[0], x.local, out lat); dd = x.local - _cars[0].position; dd.y = 0f;
                            if (Mathf.Abs(Vector3.Dot(dd, _cars[0].forward)) < _cars[0].halfLength + body && Mathf.Abs(lat) < _cars[0].halfWidth + body) inside++;
                            if (clearAt < 0f && Mathf.Abs(lat) >= inBody) clearAt = Time.time - t1;
                        }
                        float need = Mathf.Max(0f, inBody - Mathf.Abs(lat0)), deadline = firstHorn + r.react_horn_s[1] + need / Mathf.Max(0.5f, Mathf.Min(r.aside_m_s, x.walkSpeed)) + 0.5f;
                        Check("KV-23", "At the Station Road junction's north mouth a walker stopped to cross, a car creeping out of the bazaar at 0.6 m/s honking: it is out of the car's way within the horn delay plus its walking time, never inside the car, no jump",
                              clearAt >= 0f && clearAt <= deadline && inside == 0 && maxStep < 0.3f && kp.CarHorns > horns0,
                              $"lane {jl} ({JL.length:0} m, its end {best:0.0} m from the junction point), started {Mathf.Abs(lat0):0.00} m off the car's line, clear at {(clearAt < 0f ? "never" : clearAt.ToString("0.00") + " s")} (by {deadline:0.00} s), move {x.carMove}, cause {x.carCause}, frames inside the car {inside}, biggest step {maxStep:0.000} m, horns meant {kp.CarHorns - horns0}");
                    }
                }
                _cars.Clear();
            }

            // ---- KV-24 (C3k, Ishaan 2026-12-24): a car following someone along the shared lane, as in the bazaar drives (200-320 s, mostly
            // behind walkers): at 0.6 m/s behind someone stopped there, at 1.3 m/s behind someone walking at 0.9 m/s. From when its engine is
            // heard they are out of its way within the heard reaction plus the step; they stay aside while it follows (no going back into its
            // path), do not slow beside a car that is only following, and the car gets past.
            foreach (bool stopped in new[] { true, false })
            {
                string id = stopped ? "KV-24a" : "KV-24b"; float carV = stopped ? 0.6f : 1.3f, t0 = laneL.length * 0.15f; var at = g.Point(lane, t0, 0f); yield return Away(at); kp.Clear(); _cars.Clear(); kp.Reseed(8400u + (stopped ? 1u : 2u));
                var x = kp.PlaceAt(at, Quaternion.LookRotation(ld).eulerAngles.y, KesarPeople.PlaceMode.WalkingAlong); if (x == null) { Check(id, "a walker placed in the lane", false, "PlaceAt gave null"); continue; }
                if (stopped) x.pause = 60f; else x.walkSpeed = 0.9f; for (int i = 0; i < 5; i++) yield return null;
                _cars.Add(Car(x.local - ld * (3.5f + 2.3f), ld, carV));   // its front 3.5 m behind them (outside close_m)
                float hearR = Mathf.Lerp(r.hear_slow_m, r.hear_m, Mathf.Clamp01(carV / Mathf.Max(0.1f, r.hear_full_m_s)));
                float t1 = Time.time, heardAt = -1f, clearAt = -1f, passedAt = -1f, maxStep = 0f, walked = 0f, walkTime = 0f; int inside = 0, backIn = 0; var was = x.local; bool carStopped = false;
                while (Time.time - t1 < 40f && passedAt < 0f)
                {
                    float el = Time.time - t1, dt = Time.deltaTime; var c = _cars[0];
                    KesarVehicles.TimeToReach(c, x.local, out float lat0); var d0 = x.local - c.position; d0.y = 0f; float front0 = Vector3.Dot(d0, c.forward) - c.halfLength;
                    bool block = Mathf.Abs(lat0) < inBody && front0 > 0f && front0 < 1.5f; carStopped |= block;   // a driver stops 1.5 m short of someone in its way
                    float v = block ? 0f : carV; c.position += c.forward * v * dt; c.speed = v; c.velocity = c.forward * v; _cars[0] = c;
                    yield return null; el = Time.time - t1;
                    var st = x.local - was; st.y = 0f; maxStep = Mathf.Max(maxStep, st.magnitude); was = x.local;
                    c = _cars[0]; KesarVehicles.TimeToReach(c, x.local, out float lat); var d = x.local - c.position; d.y = 0f; float along = Vector3.Dot(d, c.forward), front = along - c.halfLength;
                    if (heardAt < 0f && d.magnitude <= hearR) heardAt = el;
                    if (clearAt < 0f && Mathf.Abs(lat) >= inBody) clearAt = el;
                    if (clearAt >= 0f && Mathf.Abs(lat) < inBody && front > -2f * c.halfLength) backIn++;   // back in its way while it is still behind or beside
                    if (Mathf.Abs(along) <= c.halfLength + body && Mathf.Abs(lat) < c.halfWidth + body) inside++;
                    if (!stopped && clearAt >= 0f && front > 0f) { walked += Vector3.Dot(st, ld); walkTime += Time.deltaTime; }   // its pace while the car only follows (closing 0.4 m/s, under pass_m_s)
                    if (along < -c.halfLength - body) passedAt = el;
                }
                float bound = r.react_heard_s[1] + inBody / r.aside_m_s + 0.5f, pace = walkTime > 0f ? walked / walkTime : -1f;
                bool ok = heardAt >= 0f && clearAt >= 0f && clearAt - heardAt <= bound && backIn == 0 && inside == 0 && maxStep < 0.3f && passedAt >= 0f && (stopped || pace >= 0.7f * x.walkSpeed);
                Check(id, $"A car following {(stopped ? "someone stopped in the shared lane at 0.6 m/s" : "someone walking (0.9 m/s) in the shared lane at 1.3 m/s")}: out of its way within the heard reaction plus the step ({bound:0.00} s) of its engine being heard, aside while it follows, {(stopped ? "" : "no slowing beside a car only following, ")}the car gets past",
                      ok, $"heard at {heardAt:0.00} s ({hearR:0.0} m), clear at {(clearAt < 0f ? "never" : clearAt.ToString("0.00") + " s")}, back in its way {backIn} frames, inside the car {inside} frames, biggest step {maxStep:0.000} m, car stopped for them {(carStopped ? "yes" : "no")}, passed at {(passedAt < 0f ? "never" : passedAt.ToString("0.0") + " s")}{(stopped ? "" : $", pace while followed {pace:0.00} m/s of {x.walkSpeed:0.00}")}, move {x.carMove}, cause {x.carCause}");
                _cars.Clear();
            }

            // ---- the placing hook: several citizens at once, each mode (cars ignored here, so they keep their pose)
            {
                KesarPeople.CarsOn = false; _cars.Clear(); var a = g.Point(lane, laneL.length * 0.3f, 0f); yield return Away(a); kp.Clear();
                float yaw = Quaternion.LookRotation(ld).eulerAngles.y;
                var list = new List<(Vector3, float, KesarPeople.PlaceMode)> { (a, yaw, KesarPeople.PlaceMode.Standing), (g.Point(lane, laneL.length * 0.3f + 6f, 0f), yaw, KesarPeople.PlaceMode.WalkingAlong), (g.Point(lane, laneL.length * 0.3f + 12f, 0f), yaw, KesarPeople.PlaceMode.FacingAway), (g.Point(zebra, 0.4f, 0f), Quaternion.LookRotation(g.Dir(zebra)).eulerAngles.y, KesarPeople.PlaceMode.Crossing) };
                var ws = kp.PlaceAll(list); bool all = ws.All(x => x != null); var at0 = ws.Select(x => x != null ? x.local : Vector3.zero).ToList(); float yawAway = all ? ws[2].yaw : 0f;
                for (int i = 0; i < 90; i++) yield return null;
                float Moved(int i) { var d = ws[i].local - at0[i]; d.y = 0f; return d.magnitude; }
                Check("KV-10", "PlaceAt / PlaceAll: standing stays and faces the heading, walking along walks, facing away faces the coming car's travel heading (its back to it) and stays, crossing is on a zebra crossing; all held",
                      all && Moved(0) < 0.3f && Mathf.Abs(Mathf.DeltaAngle(ws[0].yaw, yaw)) < 10f && Moved(1) > 2f && Mathf.Abs(Mathf.DeltaAngle(yawAway, yaw)) < 10f && Moved(2) < 0.3f && g.links[ws[3].link].kind == KesarWalkGraph.Zebra && ws.All(x => x.hold && kp.Walkers.Contains(x)),
                      !all ? "a placement gave null" : $"standing moved {Moved(0):0.00} m, yaw off {Mathf.DeltaAngle(ws[0].yaw, yaw):0}; walking moved {Moved(1):0.0} m; facing away yaw off {Mathf.DeltaAngle(yawAway, yaw):0}, moved {Moved(2):0.00} m; crossing on link kind {g.links[ws[3].link].kind}");
                kp.ClearPlaced(); Check("KV-11", "ClearPlaced removes the placed citizens only", kp.Walkers.All(x => !x.hold), $"{kp.Walkers.Count} walkers left, held {kp.Walkers.Count(x => x.hold)}");
                KesarPeople.CarsOn = true;
            }
            Check("KV-12", "Nobody left the navmesh during the car scenes", kp.OffNavmesh == offNav0, $"{kp.OffNavmesh - offNav0} off-navmesh readings");
            Note($"counts: noticed {kp.CarNoticed}, horns meant {kp.CarHorns}, aside {kp.CarAside}, waited {kp.CarWaited}, hurried or went back {kp.CarHurried}, no room {kp.CarNoRoom}");
            _cars.Clear(); kp.Clear(); KesarPeople.CountOverride = -1;
        }
    }
}
#endif
