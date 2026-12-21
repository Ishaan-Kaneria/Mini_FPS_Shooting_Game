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
using Walker = KesarPeople.Walker;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// Solid people played (FP1.4b stage 1, <c>FPSKitBatch.VerifyKesarContact</c>): every contact case on High with five seeds at 15, 30 and 60
    /// frames a second, on Low and Medium with one seed at 30 (a case whose result differs there is run in full on that setting too). The
    /// player's body is moved as PlayerMotor moves it (CharacterController.Move at 5.1 and 7.6 m/s, still pushing when held). -kesarQuick: one
    /// seed, High, 30. Report Build/Kesar/kesar-contact.txt.
    /// <para>The limits are Ishaan's of 2026-12-21, fixed before the first run and never changed after one.</para>
    /// </summary>
    public static class FPSKitKesarContactTest
    {
        const float Jog = 5.1f, Sprint = 7.6f, Body = 0.3f;
        const float MaxOverlap = 0.02f, MaxStillDrift = 0.01f, ReactJog = 0.8f, ReactSprint = 1.0f, SprintFarther = 1.3f, WalkAgain = 2f, OnRoute = 5f, GiveWay = 1.5f, HeldMost = 3f; const int Reversals = 2;
        static readonly uint[] Seeds = { 11u, 222u, 3333u, 44444u, 555555u };

        static readonly List<string> _lines = new List<string>(); static int _failed; static readonly List<string> _errors = new List<string>(); static double _t0; static string _saves; static bool _quick;
        static void Say(string s) { _lines.Add(s); Debug.Log("[Kesar] " + s); }
        static void Check(string id, string what, bool ok, string detail) { if (!ok) _failed++; string s = $"{(ok ? "PASS" : "FAIL")} {id} {what} ({detail})"; _lines.Add(s); if (ok) Debug.Log("[Kesar] " + s); else Debug.LogError("[Kesar] " + s); }
        static string Saves() { string dir = Application.persistentDataPath; return string.Join("|", (Directory.Exists(dir) ? Directory.GetFiles(dir, "*.json*", SearchOption.TopDirectoryOnly) : new string[0]).OrderBy(f => f, StringComparer.Ordinal).Select(f => Path.GetFileName(f) + ":" + new FileInfo(f).Length + ":" + File.GetLastWriteTimeUtc(f).Ticks)) + "|coins " + PlayerPrefs.GetInt("coins", -1); }
        static void OnLog(string m, string s, LogType t) { if ((t == LogType.Error || t == LogType.Exception || t == LogType.Assert) && !m.StartsWith("[Kesar]") && !FPSKitPlayMode.IsEditorNoise(m)) _errors.Add(m); }

        static readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
        public static void Verify()
        {
            _quick = Environment.GetCommandLineArgs().Contains("-kesarQuick") || Environment.GetEnvironmentVariable("KESAR_QUICK") == "1"; _lines.Clear(); _errors.Clear(); _stack.Clear(); _failed = 0; _saves = Saves();
            EditorSceneManager.OpenScene(FPSKitKesar.MainScene, OpenSceneMode.Single); FPSKitPlayMode.SuspendStartScene(); Application.logMessageReceived += OnLog; _stack.Push(Run()); _t0 = EditorApplication.timeSinceStartup; EditorApplication.update += Tick;
        }
        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _t0 > 5400) throw new Exception("longer than 90 minutes");
                while (_stack.Count > 0) { var top = _stack.Peek(); if (!top.MoveNext()) { _stack.Pop(); continue; } if (top.Current is IEnumerator inner) { _stack.Push(inner); continue; } return; }
            }
            catch (Exception e) { Check("KC-RUN", "ran to the end", false, e.ToString()); }
            EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog; Time.captureDeltaTime = 0f; KesarPeople.CountOverride = -1;
            Check("KC-90", "No errors in the console while playing", _errors.Count == 0, $"{_errors.Count}: {string.Join(" / ", _errors.Distinct().Take(6))}"); Check("KC-91", "Nothing saved: the game's own save, settings and coins untouched", Saves() == _saves, Saves().Split('|').Last());
            Directory.CreateDirectory(FPSKitKesar.ReportDir); File.WriteAllLines(Path.Combine(FPSKitKesar.ReportDir, "kesar-contact.txt"), _lines); Debug.Log($"[Kesar] contact: {_lines.Count(l => l.StartsWith("PASS"))} passed, {_failed} failed"); EditorApplication.Exit(_failed == 0 ? 0 : 1);
        }

        // ------------------------------------------------------------------ one play of one case

        static PlayerMotor M; static CharacterController CC; static WorldStreamer S; static KesarPeople K; static KesarWalkGraph G; static Camera Eye;
        static readonly List<GameObject> _made = new List<GameObject>();

        /// <summary>A straight stretch of route: metres along it from its middle, metres to its left.</summary>
        sealed class Place
        {
            public Vector3 at, dir; public byte kind; public string name;
            public Vector3 P(float along, float side) => at + dir * along + new Vector3(-dir.z, 0, dir.x) * side;
            public float Along(Vector3 t) => Vector3.Dot(t - at, dir); public float Side(Vector3 t) => Vector3.Dot(t - at, new Vector3(-dir.z, 0, dir.x));
        }
        sealed class Play
        {
            public Place p; public float t, dt; public uint seed; public readonly List<Walker> who = new List<Walker>(); public readonly List<string> bad = new List<string>(), trace = new List<string>(); public bool flag, reactEarly; public float up, mark; public int leafIn; public InspectionDoor door;
            // what is measured
            public float overlap, react = -1f, reactDist = -1f, walkAgain = -1f, onRoute = -1f, held, drift, firstTouch = -1f, giving = -1f, climb; public int contacts, passed, teleports, inWall, offRoute, reversals, feared; public readonly List<KesarPeople.HitKind> kinds = new List<KesarPeople.HitKind>(); public float along0, strongest;
            public void Bad(string s) { if (bad.Count < 4) bad.Add(s); }
            public float Player => p.Along(WorldStreamer.ToTrue(M.transform.position));
        }
        sealed class Case
        {
            public string id, what; public Place place; public float seconds = 6f; public Action<Play> setup, begin; public Func<Play, bool> until; public Func<Play, Vector3> drive; public Action<Play> judge; public Action<Play> each; public bool see, sprint, recover, slidesOff;
        }

        static Walker Put(Play y, float along, float side, bool towards, bool paused = false, bool hold = true)
        {
            var t = y.p.P(along, side); int best = -1; float bt = 0f, bs = 0f, bd = 1.2f;
            for (int l = 0; l < G.links.Length; l++) { var a = G.nodes[G.links[l].a]; if (G.links[l].kind == KesarWalkGraph.Zebra) continue; var d = G.Dir(l); if (Mathf.Abs(Vector3.Dot(d, y.p.dir)) < 0.99f) continue; var q = t - a; q.y = 0f; float al = Vector3.Dot(q, d), sd = Vector3.Dot(q, new Vector3(-d.z, 0, d.x)); if (al < 0f || al > G.links[l].length) continue; if (Mathf.Abs(t.y - a.y) > 6f) continue; if (Mathf.Abs(sd) < Mathf.Abs(bd) + (best < 0 ? 5f : 0f)) { best = l; bt = al; bs = sd; bd = sd; } }
            if (best < 0) throw new Exception($"no route at {y.p.name} {along:0.0}, {side:0.0}");
            int dir = (Vector3.Dot(G.Dir(best), y.p.dir) > 0f) == towards ? -1 : 1;   // towards the player, who comes from the lower end
            G.Band(best, bt, out float lo, out float hi); bs = Mathf.Clamp(bs, lo, hi); var w = K.Place(-1, best, bt, dir, bs, hold); w.line = bs; if (paused) w.pause = 999f; y.who.Add(w); return w;
        }
        static GameObject Box(Vector3 trueAt, Vector3 size, float yaw) { var g = new GameObject("contact check wall"); g.transform.SetPositionAndRotation(WorldStreamer.ToLocal(trueAt), Quaternion.Euler(0, yaw, 0)); g.AddComponent<BoxCollider>().size = size; _made.Add(g); return g; }
        static float Yaw(Vector3 d) => Quaternion.LookRotation(d).eulerAngles.y;
        static float GroundAt(Vector3 t, float from) { var l = WorldStreamer.ToLocal(t); float y = float.MinValue; foreach (var h in Physics.RaycastAll(new Vector3(l.x, from, l.z), Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore)) if (!h.collider.GetComponentInParent<KesarCitizen>() && !h.collider.GetComponentInParent<PlayerMotor>()) y = Mathf.Max(y, h.point.y); return y == float.MinValue ? t.y : y; }
        static void Stand(Play y, float along, float side) { var t = y.p.P(along, side); var l = WorldStreamer.ToLocal(t); l.y = GroundAt(t, t.y + 1.5f) + 0.03f; M.Teleport(l, Yaw(y.p.dir)); y.along0 = along; }

        static readonly Collider[] _over = new Collider[16];
        static IEnumerator PlayOnce(Case c, int fps, uint seed, Action<Play> done)
        {
            Time.captureDeltaTime = 1f / fps; var y = new Play { p = c.place, dt = 1f / fps, seed = seed }; UnityEngine.Random.InitState((int)seed); KesarPeople.CountOverride = 0; K.Clear(); K.Reseed(seed);
            // the player waits a floor above while the people settle into their walk, then stands at the start
            M.Teleport(WorldStreamer.ToLocal(c.place.P(-12f, 0f)) + Vector3.up * 7f, Yaw(c.place.dir)); for (int f = 0; f < 3; f++) yield return null;
            c.setup(y); Physics.SyncTransforms(); var rel = new Dictionary<Walker, Vector3>(); var was = new Dictionary<Walker, Vector3>(); var sideWas = new Dictionary<Walker, (float at, float dir)>(); var line = y.who.ToDictionary(w => w, w => y.p.Side(WorldStreamer.ToTrue(w.local))); var yaw0 = y.who.ToDictionary(w => w, w => w.yaw); var stillAt = Vector3.zero; bool wasStill = false; float fall = 0f, y0 = M.transform.position.y; int since = 0;
            Action<Walker, KesarPeople.Contact> hit = (w, h) => { if (!y.who.Contains(w)) return; y.contacts++; y.kinds.Add(h.kind); y.strongest = Mathf.Max(y.strongest, h.strength); if (y.firstTouch < 0f) y.firstTouch = y.t; }; K.OnContact += hit;
            void Look(bool moved)
            {
                var me = WorldStreamer.ToTrue(M.transform.position);
                foreach (var w in y.who)
                {
                    if (w.body == null) continue; var at = WorldStreamer.ToTrue(w.local); var r = me - at; bool level = Mathf.Abs(r.y) < 1.5f; r.y = 0f;
                    if (level && r.magnitude < 2f * Body) { float o = 2f * Body - r.magnitude; if (o > y.overlap) y.overlap = o; if (o > MaxOverlap) y.Bad($"overlap {o * 100:0.0} cm at {y.t:0.00} s"); }
                    if (level && rel.TryGetValue(w, out var p)) { var seg = r - p; float k = seg.sqrMagnitude > 1e-8f ? Mathf.Clamp01(-Vector3.Dot(p, seg) / seg.sqrMagnitude) : 0f; if ((p + seg * k).magnitude < 0.25f) { y.passed++; y.Bad($"passed through at {y.t:0.00} s"); } }
                    if (level) rel[w] = r; else rel.Remove(w);
                    if (!moved) continue;
                    foreach (var o in y.who) if (o != w && o.body != null) { var q = o.local - w.local; q.y = 0f; float ov = 2f * Body - q.magnitude; if (ov > y.overlap) y.overlap = ov; if (ov > MaxOverlap) y.Bad($"two citizens overlap {ov * 100:0.0} cm at {y.t:0.00} s"); }
                    if (was.TryGetValue(w, out var b)) { var step = at - b; step.y = 0f; if (step.magnitude > 8f * y.dt + 0.05f) { y.teleports++; y.Bad($"jumped {step.magnitude:0.00} m at {y.t:0.00} s"); } } was[w] = at;
                    int n = Physics.OverlapCapsuleNonAlloc(w.local + Vector3.up * 0.45f, w.local + Vector3.up * 1.6f, 0.2f, _over, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (!_over[i].GetComponentInParent<KesarCitizen>() && !_over[i].GetComponentInParent<PlayerMotor>()) { if (_over[i].name.Contains("leaf")) continue; y.inWall++; y.Bad($"in {_over[i].name} at {y.t:0.00} s"); break; }
                    G.Band(w.link, w.t, out float lo, out float hi); float over = Mathf.Max(lo - w.side, w.side - hi); if (over > 0.15f && w.t > 1.5f && w.t < G.links[w.link].length - 1.5f || !w.onNavmesh || !w.grounded) { y.offRoute++; y.Bad($"off its pavement by {over:0.00} m at {y.t:0.00} s"); }
                    if (w.fear > 0.1f) y.feared++;
                    float side = y.p.Side(at); if (!sideWas.TryGetValue(w, out var sw)) sideWas[w] = (side, 0f); else if (Mathf.Abs(side - sw.at) > 0.02f) { float sd = Mathf.Sign(side - sw.at); if (sw.dir != 0f && sd != sw.dir) y.reversals++; sideWas[w] = (side, sd); }
                }
                var f = y.who.Count > 0 ? y.who[0] : null; if (f == null || f.body == null || !moved) return; if (!line.ContainsKey(f)) { line[f] = y.p.Side(WorldStreamer.ToTrue(f.local)); yaw0[f] = f.yaw; } var fa = WorldStreamer.ToTrue(f.local); var d = me - fa; d.y = 0f;
                if (y.react < 0f && (Mathf.Abs(y.p.Side(fa) - line[f]) > 0.05f || Mathf.Abs(f.speed - f.walkSpeed) > 0.2f && f.pause < 100f || Mathf.Abs(Mathf.DeltaAngle(f.yaw, yaw0[f])) > 10f)) { y.reactDist = d.magnitude; float closing = Mathf.Max(0.5f, (c.sprint ? Sprint : Jog) + f.walkSpeed); y.react = (d.magnitude - 0.63f) / closing; }
                if (y.giving < 0f && f.give != KesarPeople.Give.None) y.giving = y.t;
                if (y.firstTouch >= 0f && y.walkAgain < 0f && y.t > y.firstTouch + 0.05f && f.speed > 0.8f * f.walkSpeed) y.walkAgain = y.t - y.firstTouch;
                if (y.firstTouch >= 0f && Mathf.Abs(y.p.Side(fa) - line[f]) > 0.15f) y.onRoute = y.t - y.firstTouch;
            }
            // two seconds of their own walk first
            for (int f = 0; f < fps; f++) yield return null;
            c.begin(y); yaw0 = y.who.ToDictionary(w => w, w => w.yaw); line = y.who.ToDictionary(w => w, w => y.p.Side(WorldStreamer.ToTrue(w.local))); y0 = M.transform.position.y; Look(true);
            for (; y.t < c.seconds; y.t += y.dt)
            {
                var v = c.drive(y); var before = M.transform.position; if (CC.enabled) { fall = CC.isGrounded ? 2f : Mathf.Min(fall + 24f * y.dt, 20f); float up = y.up > 0f ? y.up : -fall; y.up = Mathf.Max(0f, y.up - 24f * y.dt); CC.Move((v + Vector3.up * up) * y.dt); }
                var went = M.transform.position - before; went.y = 0f; if (v.sqrMagnitude > 0.01f && went.magnitude < 0.5f * y.dt) y.held += y.dt;
                if (Mathf.FloorToInt(y.t * 5f) != Mathf.FloorToInt((y.t - y.dt) * 5f)) y.trace.Add($"{y.t:0.0} me {y.Player:0.0},{y.p.Side(WorldStreamer.ToTrue(M.transform.position)):0.00} | " + string.Join(" | ", y.who.Where(w => w.body).Select(w => $"{y.p.Along(WorldStreamer.ToTrue(w.local)):0.0},{y.p.Side(WorldStreamer.ToTrue(w.local)):0.00} {w.Trace}")));
                Look(false); c.each?.Invoke(y); int sh = S.Shifts; yield return null; Look(true);
                bool still = v.sqrMagnitude < 0.01f; var now = WorldStreamer.ToTrue(M.transform.position); if (still && wasStill) y.drift = Mathf.Max(y.drift, Vector3.ProjectOnPlane(now - stillAt, Vector3.up).magnitude); else if (still) { if (++since > 2) wasStill = true; stillAt = now; } if (!still) { wasStill = false; since = 0; }
                y.climb = Mathf.Max(y.climb, M.transform.position.y - y0 - (sh != S.Shifts ? 99f : 0f)); if (c.until != null && c.until(y)) break;
            }
            K.OnContact -= hit;
            if (y.overlap > MaxOverlap && y.bad.Count == 0) y.Bad($"overlap {y.overlap * 100:0.0} cm"); if (y.drift > MaxStillDrift && !c.slidesOff) y.Bad($"the player was moved {y.drift * 100:0.0} cm while standing still"); if (y.feared > 0) y.Bad("fear"); if (y.reversals > Reversals * Mathf.Max(1, Mathf.Max(y.contacts, y.who.Count))) y.Bad($"{y.reversals} sideways reversals");
            if (c.see) { if (y.react < 0f) y.Bad("no visible reaction"); else if (y.react < (c.sprint ? ReactSprint : ReactJog)) y.Bad($"reacted {y.react:0.00} s before impact"); }
            if (c.recover && y.firstTouch >= 0f) { if (y.walkAgain < 0f || y.walkAgain > WalkAgain) y.Bad($"walking again after {y.walkAgain:0.0} s"); if (y.onRoute > OnRoute || y.t - y.firstTouch < y.onRoute + 0.1f) y.Bad($"back on its line after {y.onRoute:0.0} s"); }
            c.judge?.Invoke(y); foreach (var g in _made) UnityEngine.Object.DestroyImmediate(g); _made.Clear(); Physics.SyncTransforms(); done(y);
        }

        // ------------------------------------------------------------------ everything

        static IEnumerator Run()
        {
            while (!EditorApplication.isPlaying) { EditorApplication.EnterPlaymode(); yield return null; }
            Time.captureDeltaTime = 1f / 30f; for (int i = 0; i < 10; i++) yield return null;
            M = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(); CC = M.GetComponent<CharacterController>(); S = WorldStreamer.Instance; K = KesarPeople.Instance; G = K.Graph; Eye = M.GetComponentInChildren<Camera>(); var atm = AtmosphericVisibility.Active; PlayerMotor.InputEnabled = false; var C = WorldSettings.People.contact;
            IEnumerator Go(Vector3 t) { M.Teleport(WorldStreamer.ToLocal(t) + Vector3.up * 0.3f, 0f); S.HoldHere(); double w0 = EditorApplication.timeSinceStartup; int f = 0; while ((f++ < 20 || S.Holding || S.tiles.Any(x => x.DistanceTo(WorldStreamer.ToTrue(M.transform.position)) <= S.loadRadius && !S.IsLoaded(x.scene))) && EditorApplication.timeSinceStartup - w0 < 240) { if (f % 10 == 0) M.Teleport(WorldStreamer.ToLocal(t) + Vector3.up * 0.3f, 0f); yield return null; } }

            // the places, from the routes: the longest straight wide lane and pavement, the tightest lane, a tile edge on the wide one
            Place Straight(byte kind, float band, float share)
            {
                float best = 0f; Vector3 a = default, b = default;
                for (int i = 0; i < G.links.Length; i++)
                {
                    if (G.links[i].kind != kind || Narrowest(i) < band) continue; var d = G.Dir(i); int node = G.links[i].b, last = i; float len = G.links[i].length;
                    for (int guard = 0; guard < 80; guard++) { int next = -1; foreach (int o in G.at[node]) if (o != last && G.links[o].kind == kind && Narrowest(o) >= band && Vector3.Dot((G.nodes[G.Other(o, node)] - G.nodes[node]).normalized, d) > 0.9997f) next = o; if (next < 0) break; node = G.Other(next, node); last = next; len += G.links[next].length; }
                    if (len > best) { best = len; a = G.nodes[G.links[i].a]; b = G.nodes[node]; }
                }
                var dir = b - a; dir.y = 0f; return new Place { at = Vector3.Lerp(a, b, share), dir = dir.normalized, kind = kind, name = $"{(kind == KesarWalkGraph.Lane ? "wide lane" : "pavement")}, straight for {best:0} m" };
            }
            float Narrowest(int l) { var k = G.links[l]; float m = 99f; for (int i = 0; i < k.bands; i++) m = Mathf.Min(m, G.hi[k.band + i] - G.lo[k.band + i]); return m; }
            var wide = Straight(KesarWalkGraph.Lane, 1.8f, 0.4f); var pave = Straight(KesarWalkGraph.Footway, 1.4f, 0.4f);
            int tl = 0; float tm = 0f; for (int l = 0; l < G.links.Length; l++) { if (G.links[l].kind != KesarWalkGraph.Lane) continue; float under = 0f; for (int i = 0; i < G.links[l].bands; i++) if (G.hi[G.links[l].band + i] - G.lo[G.links[l].band + i] < 0.6f) under++; if (under > tm) { tm = under; tl = l; } }
            var tight = new Place { at = G.Point(tl, G.links[tl].length / 2f, 0f), dir = G.Dir(tl), kind = KesarWalkGraph.Lane, name = $"the tightest lane, {G.links[tl].length:0} m" }; float half = G.links[tl].length / 2f;
            Place edge = null; for (float a = -120f; a <= 120f && edge == null; a += 0.5f) { var p = wide.P(a, 0f); var q = wide.P(a + 0.5f, 0f); string Tile(Vector3 t) => S.tiles.Where(x => x.Contains(t)).Select(x => x.scene).FirstOrDefault(); if (Tile(p) != Tile(q)) edge = new Place { at = p, dir = wide.dir, kind = wide.kind, name = "a tile edge on the wide lane" }; } edge ??= wide;
            Say($"places: {wide.name} at ({wide.at.x:0}, {wide.at.z:0}); {pave.name} at ({pave.at.x:0}, {pave.at.z:0}); {tight.name}, {tm:0} m of it with under 0.6 m for a body's centre, at ({tight.at.x:0}, {tight.at.z:0}); {edge.name} at ({edge.at.x:0}, {edge.at.z:0})");

            GameSettings.QualityTier = 2; atm.enabled = false; atm.enabled = true; KesarPeople.CountOverride = 0; yield return Go(wide.at);
            // ---- the width two bodies need: walls set apart, someone standing against one, the player walks past
            float need = -1f; Time.captureDeltaTime = 1f / 60f;
            {
                var y = new Play { p = wide }; float yaw = Yaw(wide.dir); var got = new List<string>();
                for (float width = 1.16f; width < 1.46f && need < 0f; width += 0.02f)
                {
                    K.Clear(); y.who.Clear(); var w = Put(y, 0f, 0f, true); w.pinned = true; float ws = y.p.Side(WorldStreamer.ToTrue(w.local)), wy = WorldStreamer.ToTrue(w.local).y;
                    Box(wide.P(0f, ws + Body + 0.05f) + Vector3.up * (wy - wide.at.y + 1.5f), new Vector3(0.1f, 3f, 5f), yaw); Box(wide.P(0f, ws + Body - width - 0.05f) + Vector3.up * (wy - wide.at.y + 1.5f), new Vector3(0.1f, 3f, 5f), yaw);
                    Stand(y, -2f, ws + Body - width + (width - 0.6f) / 2f - 0.02f); Physics.SyncTransforms(); yield return null; for (int f = 0; f < 90 && y.Player < 1.5f; f++) { CC.Move((wide.dir * Jog + Vector3.down * 2f) / 60f); yield return null; }
                    if (y.Player >= 1.5f) need = width; foreach (var g in _made) UnityEngine.Object.DestroyImmediate(g); _made.Clear();
                }
                K.Clear(); Check("KC-00", "The clear width two bodies really need, with the player's skin (measured between two walls), is no more than what the citizens reckon with", need > 0f && need <= Body + C.pass_gap_m + 0.005f, $"{need:0.00} m between the walls; they reckon with {Body + C.pass_gap_m:0.00} m (themselves against one side and {C.pass_gap_m:0.00} m free from their middle)");
            }

            var cases = new List<Case>(); Vector3 Fwd(Play y, float v) => y.p.dir * v; bool Paused(Walker w) => w.pause > 100f;
            void Add(string id, string what, Place p, float s, Action<Play> setup, Action<Play> begin, Func<Play, Vector3> drive, Action<Play> judge = null, bool see = false, bool sprint = false, bool recover = false, Action<Play> each = null, Func<Play, bool> until = null) => cases.Add(new Case { id = id, what = what, place = p, seconds = s, setup = setup, begin = begin, drive = drive, judge = judge, see = see, sprint = sprint, recover = recover, each = each, until = until });
            void Only(Play y, KesarPeople.HitKind most) { foreach (var k in y.kinds) if (k > most) y.Bad($"a {k} at {y.strongest:0.0} m/s"); }
            float StartFor(Play y, float speed, float s) => y.p.Along(WorldStreamer.ToTrue(y.who[0].local)) - (speed + (Paused(y.who[0]) ? 0f : y.who[0].walkSpeed)) * s;

            Add("KC-01", "Walking into a standing citizen from behind (not seen): a light bump, they walk on or stand aside", wide, 6f, y => Put(y, 0, 0, false, true), y => Stand(y, -5f, 0), y => Fwd(y, y.t < 2.5f ? Jog : 0f), y => { if (y.contacts == 0) y.Bad("no contact"); Only(y, KesarPeople.HitKind.Bump); });
            Add("KC-02", "Walking straight at a standing citizen who sees it coming", wide, 5f, y => Put(y, 0, 0, true, true), y => Stand(y, -14f, 0), y => Fwd(y, y.t < 4f ? Jog : 0f), y => Only(y, KesarPeople.HitKind.Bump), see: true);
            Add("KC-03", "Normal movement towards an approaching citizen: seen 0.8 s or more before impact", wide, 7f, y => Put(y, 4, 0, true), y => Stand(y, StartFor(y, Jog, 3f), y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, y.t < 5f ? Jog : 0f), y => Only(y, KesarPeople.HitKind.Bump), see: true, recover: true);
            Add("KC-04", "Sprinting head-on at an approaching citizen: seen 1.0 s or more before impact", wide, 7f, y => Put(y, 4, 0, true), y => Stand(y, StartFor(y, Sprint, 3f), y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, y.t < 5f ? Sprint : 0f), null, see: true, sprint: true, recover: true);
            Add("KC-05", "Sprinting into a citizen from behind: heard within 5 m, or a stagger; nobody falls", wide, 8f, y => Put(y, 0, 0, false), y => Stand(y, StartFor(y, Sprint, 1.6f), y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, y.t < 3f ? Sprint : 0f), null, sprint: true, recover: true);
            Add("KC-06", "A glancing sprint against a shoulder from behind: a shoulder contact or a miss, never a stagger", wide, 7f, y => Put(y, 0, 0, false), y => Stand(y, StartFor(y, Sprint, 1.2f), y.p.Side(WorldStreamer.ToTrue(y.who[0].local)) + 0.5f), y => Fwd(y, y.t < 2.5f ? Sprint : 0f), y => { if (y.strongest >= C.sprint_m_s) y.Bad($"struck at {y.strongest:0.0} m/s"); Only(y, KesarPeople.HitKind.Shoulder); }, sprint: true, recover: true);
            Add("KC-07", "A square sprint hit on a citizen who cannot see it: a stagger, on their feet, no fall", wide, 6f, y => Put(y, 0, 0, false, true).pinned = true, y => Stand(y, -8f, y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => { if (y.firstTouch >= 0f) y.who[0].pinned = false; return Fwd(y, y.t < 2f ? Sprint : 0f); }, y => { if (!y.kinds.Contains(KesarPeople.HitKind.Stagger)) y.Bad($"no stagger ({string.Join(", ", y.kinds)}, {y.strongest:0.0} m/s)"); }, sprint: true);
            Add("KC-08", "Sprinting past 1 m to the side: no contact, no fear", wide, 6f, y => Put(y, 4, 0, true), y => Stand(y, StartFor(y, Sprint, 2.6f), y.p.Side(WorldStreamer.ToTrue(y.who[0].local)) + 1f), y => Fwd(y, y.t < 4f ? Sprint : 0f), y => { if (y.contacts > 0) y.Bad("contact"); }, sprint: true);
            Add("KC-09", "Turning round suddenly in front of a citizen", wide, 6f, y => Put(y, 4, 0, true), y => Stand(y, y.p.Along(WorldStreamer.ToTrue(y.who[0].local)) - 3f, y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, y.t < 0.6f ? -Jog : y.t < 2.5f ? Jog : 0f), y => Only(y, KesarPeople.HitKind.Bump), recover: true);
            Add("KC-10", "A citizen walks up to the player, who stands still: they stop or go round, the player is not moved", wide, 9f, y => Put(y, 3, 0, true), y => { Stand(y, y.p.Along(WorldStreamer.ToTrue(y.who[0].local)) - 4f, y.p.Side(WorldStreamer.ToTrue(y.who[0].local))); }, y => Vector3.zero, y => { var w = y.who[0]; if (y.p.Along(WorldStreamer.ToTrue(w.local)) > y.along0 + 0.3f && Mathf.Abs(Mathf.DeltaAngle(w.yaw, Yaw(-y.p.dir))) < 60f) y.Bad("never got round"); });
            Add("KC-11", "A citizen walks into the player's back in a gap with no room: they stop, the player is not moved", wide, 7f, y => { var w = Put(y, 3, 0, true); float s = y.p.Side(WorldStreamer.ToTrue(w.local)); foreach (int k in new[] { 1, -1 }) Box(y.p.P(-1f, s + k * 0.6f) + Vector3.up * 1.5f, new Vector3(0.1f, 4f, 9f), Yaw(y.p.dir)); }, y => Stand(y, -1.5f, y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Vector3.zero);
            Add("KC-12", "Pushing against someone for 3 seconds is one contact at any frame rate", wide, 4.5f, y => Put(y, 0, 0, false).pinned = true, y => Stand(y, -4f, y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, y.t < 3.7f ? Jog : 0f), y => { if (y.contacts != 1) y.Bad($"{y.contacts} contacts"); });
            Add("KC-13", "Three separate hits are three contacts at any frame rate", wide, 8f, y => Put(y, 0, 0, false).pinned = true, y => Stand(y, -2f, y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => { float u = y.t % 2.6f; return Fwd(y, y.t > 7.6f ? 0f : u < 0.8f ? Jog : u < 1.2f ? -Jog : 0f); }, y => { if (y.contacts != 3) y.Bad($"{y.contacts} contacts"); if (y.who[0].contacts.Any(k => k.direction.sqrMagnitude < 0.9f || k.strength < 0.3f || k.player != 0)) y.Bad("a contact without its direction, strength or player"); });
            Func<Play, bool> through = y => y.Player > half - 1.5f; Action<Play> got2 = y => { if (y.Player <= half - 1.5f) y.Bad($"the player did not get through (stopped {half - 1.5f - y.Player:0.0} m short)"); if (y.held > HeldMost) y.Bad($"held {y.held:0.0} s"); };
            Action<Play> gave = y => { got2(y); if (y.firstTouch >= 0f && (y.giving < 0f || y.giving - y.firstTouch > GiveWay)) y.Bad($"gave way {y.giving - y.firstTouch:0.0} s after the touch"); };
            Add("KC-14", "The tightest lane, a citizen coming the other way: the player gets through", tight, 45f, y => Put(y, half * 0.4f, 0, true), y => Stand(y, -half + 1.2f, 0), y => Aim(y, Jog), gave, until: through);
            Add("KC-15", "The tightest lane, two citizens coming, one behind the other", tight, 45f, y => { Put(y, half * 0.2f, 0, true); Put(y, half * 0.2f + 2f, 0, true); }, y => Stand(y, -half + 1.2f, 0), y => Aim(y, Jog), gave, until: through);
            Add("KC-16", "The tightest lane, a citizen walking ahead the same way, the player sprinting behind", tight, 45f, y => Put(y, -half * 0.3f, 0, false), y => Stand(y, -half + 1.2f, 0), y => Aim(y, Sprint), gave, sprint: true, until: through);
            Add("KC-17", "A doorway 0.9 m wide with a citizen coming through it", wide, 14f, y => { var w = Put(y, 3.5f, 0, true); float s = y.p.Side(WorldStreamer.ToTrue(w.local)); foreach (int k in new[] { 1, -1 }) Box(y.p.P(0f, s + k * 2.45f) + Vector3.up * 1.5f, new Vector3(4f, 4f, 0.2f), Yaw(y.p.dir)); }, y => Stand(y, -5f, y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, y.t < 12f ? Jog : 0f), y => { if (y.Player < 2f) y.Bad("the player did not get through"); if (y.held > HeldMost) y.Bad($"held {y.held:0.0} s"); }, until: y => y.Player > 3f);
            Add("KC-18", "Stairs 1.1 m wide between walls, a citizen coming down them", wide, 16f, y =>
            {
                var w = Put(y, 7f, 0, true); float s = y.p.Side(WorldStreamer.ToTrue(w.local)); foreach (int k in new[] { 1, -1 }) Box(y.p.P(0f, s + k * 0.6f) + Vector3.up * 1.5f, new Vector3(0.1f, 6f, 5f), Yaw(y.p.dir));
                float gy = GroundAt(y.p.P(0, s), y.p.at.y + 1.5f) + S.Origin.y; for (int i = 0; i < 8; i++) { float h = 0.17f * (i < 4 ? i + 1 : 8 - i); var b = y.p.P(-1.95f + i * 0.5f + 0.2f, s); b.y = gy + h / 2f; Box(b, new Vector3(1.1f, h, 0.5f), Yaw(y.p.dir)); }
            }, y => Stand(y, -5f, y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, Jog * 0.7f), y => { if (y.Player < 3f) y.Bad("the player did not get over the stairs"); if (y.held > HeldMost) y.Bad($"held {y.held:0.0} s"); }, until: y => y.Player > 3.5f);
            Add("KC-19", "A citizen between the player and a wall: not through it, and free again", wide, 8f, y => { var w = Put(y, 0, 0, false); float s = y.p.Side(WorldStreamer.ToTrue(w.local)); Box(y.p.P(1f, s + 0.45f) + Vector3.up * 1.5f, new Vector3(0.1f, 4f, 14f), Yaw(y.p.dir)); }, y => Stand(y, y.p.Along(WorldStreamer.ToTrue(y.who[0].local)), y.p.Side(WorldStreamer.ToTrue(y.who[0].local)) - 2.2f), y => y.t < 2f ? Vector3.ClampMagnitude(Vector3.ProjectOnPlane(WorldStreamer.ToTrue(y.who[0].local) - WorldStreamer.ToTrue(M.transform.position), Vector3.up) * 20f, Jog) : Vector3.zero, y => { if (y.contacts == 0) y.Bad("no contact"); Only(y, KesarPeople.HitKind.Bump); if (y.who[0].speed < 0.5f) y.Bad("still held at the end"); });
            Add("KC-20", "A sprint across the pavement towards the kerb: the citizen is not pushed off it", pave, 6f, y => Put(y, 0, 0, false), y => Stand(y, y.p.Along(WorldStreamer.ToTrue(y.who[0].local)) + 0.6f, 0f), y => y.t < 1.5f ? Vector3.ClampMagnitude(Vector3.ProjectOnPlane(WorldStreamer.ToTrue(y.who[0].local) - WorldStreamer.ToTrue(M.transform.position), Vector3.up) * 20f, Sprint) : Vector3.zero, null, sprint: true);
            Add("KC-21", "Over a tile edge, head-on", edge, 7f, y => Put(y, 3, 0, true), y => Stand(y, StartFor(y, Jog, 1.8f), y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, y.t < 4f ? Jog : 0f), y => Only(y, KesarPeople.HitKind.Bump), recover: true);
            Add("KC-22", "Three citizens side by side and one behind, sprinted through", wide, 9f, y => { Put(y, 4, 0, true); Put(y, 4, 0.8f, true); Put(y, 4, -0.8f, true); Put(y, 6, 0, true); }, y => Stand(y, StartFor(y, Sprint, 2.4f), y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, y.t < 5f ? Sprint : 0f), y => { if (y.held > HeldMost) y.Bad($"held {y.held:0.0} s"); }, sprint: true);
            Add("KC-23", "Two floors, the same spot: no reaction and no contact through the floor", wide, 6f, y => { Put(y, 3, 0, true); Box(y.p.P(0, 0) + Vector3.up * 3.3f, new Vector3(3f, 0.2f, 24f), Yaw(y.p.dir)); }, y => { M.Teleport(WorldStreamer.ToLocal(y.p.P(-9f, y.p.Side(WorldStreamer.ToTrue(y.who[0].local))) + Vector3.up * 3.5f), Yaw(y.p.dir)); y.along0 = -9f; }, y => Fwd(y, y.t < 3.2f ? Jog : 0f), y => { if (y.contacts > 0) y.Bad("contact"); if (y.react >= 0f) y.Bad($"reacted at {y.reactDist:0.0} m"); });
            Add("KC-24", "A wall between them: no reaction through it", wide, 4f, y => { var w = Put(y, 3, 0, true); Box(y.p.P(-1.5f, y.p.Side(WorldStreamer.ToTrue(w.local))) + Vector3.up * 1.5f, new Vector3(9f, 5f, 0.3f), Yaw(y.p.dir)); }, y => Stand(y, -9f, y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, y.Player < -2.6f && y.t < 1.4f ? Jog : 0f), y => { if (y.contacts > 0) y.Bad("contact"); if (y.reactEarly) y.Bad($"reacted at {y.reactDist:0.0} m"); }, each: y => { if (y.t < 1.3f && y.who[0].give != KesarPeople.Give.None) y.reactEarly = true; });
            Add("KC-25", "The world's origin moves in the middle of a contact", wide, 6f, y => Put(y, 0, 0, false), y => Stand(y, StartFor(y, Jog, 0.7f), y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, y.t < 2f ? Jog : 0f), y => { if (y.contacts == 0) y.Bad("no contact"); if (y.contacts > 1 + (int)(y.t / 2f)) y.Bad($"{y.contacts} contacts"); }, each: y => { if (!y.flag && y.firstTouch >= 0f) { y.flag = true; S.ShiftOrigin(new Vector3(200f, 0f, -100f)); } });
            Add("KC-26", "Tiles leave and load during a contact", wide, 7f, y => Put(y, 0, 0, false), y => { atm.radiusFromTier = false; atm.radiusM = 40f; Stand(y, StartFor(y, Jog, 1.2f), y.p.Side(WorldStreamer.ToTrue(y.who[0].local))); }, y => Fwd(y, y.t < 2.5f ? Jog : 0f), y => { atm.radiusFromTier = true; atm.enabled = false; atm.enabled = true; if (y.contacts == 0) y.Bad("no contact"); }, each: y => { if (!y.flag && y.firstTouch >= 0f) { y.flag = true; atm.radiusFromTier = true; atm.enabled = false; atm.enabled = true; } });
            Add("KC-27", "Nobody is recycled in contact or staggering; recycled afterwards, nothing is kept, and the next person there is as solid", wide, 9f, y => { var w = Put(y, 0, 0, false, false, false); w.pinned = true; }, y => Stand(y, StartFor(y, Sprint, 0.9f), y.p.Side(WorldStreamer.ToTrue(y.who[0].local))), y => Fwd(y, y.t < 1.6f || y.flag && y.t < y.mark + 1.2f ? Sprint : 0f), y => { if (!y.flag) y.Bad("never recycled"); if (y.reactEarly) y.Bad("recycled while touched"); if (y.flag && y.contacts < 2) y.Bad($"{y.contacts} contacts, the second person was not met"); }, sprint: true, each: y =>
            {
                var w = y.who[0]; if (y.firstTouch >= 0f && !y.flag) w.pinned = false; if (!y.flag && !K.Walkers.Contains(w)) { if (y.t < 1.9f) y.reactEarly = true; }
                if (!y.flag && y.t > 3.2f) { K.Clear(); y.who.Clear(); var n = Put(y, y.Player + 4f, y.p.Side(WorldStreamer.ToTrue(M.transform.position)), false); n.pinned = true; if (n.contacts.Count > 0 || n.touching) y.Bad("a new person came with an old contact"); y.flag = true; y.mark = y.t; }
            });
            Add("KC-28", "A door opening into a citizen standing beside it, and closing again", wide, 6f, y =>
            {
                var w = Put(y, 0, 0, false, true); float s = y.p.Side(WorldStreamer.ToTrue(w.local)); var hinge = new GameObject("contact check door"); var at = y.p.P(-0.45f, s + 0.75f); at.y = GroundAt(at, at.y + 1.5f) + S.Origin.y; hinge.transform.SetPositionAndRotation(WorldStreamer.ToLocal(at), Quaternion.identity); _made.Add(hinge);
                var leaf = new GameObject("leaf"); leaf.transform.SetParent(hinge.transform, false); var bc = leaf.AddComponent<BoxCollider>(); bc.size = new Vector3(0.04f, 2.1f, 0.9f); bc.center = new Vector3(0, 1.05f, 0.45f);
                var d = hinge.AddComponent<InspectionDoor>(); d.localPose = true; d.closedPosition = d.openPosition = hinge.transform.localPosition; d.closedRotation = Quaternion.Euler(0, Yaw(y.p.dir), 0); d.openRotation = Quaternion.Euler(0, Yaw(y.p.dir) + 95f, 0); d.CloseNow(); y.door = d;
            }, y => Stand(y, -4f, y.p.Side(WorldStreamer.ToTrue(y.who[0].local)) - 1.2f), y => Vector3.zero, y => { if (y.leafIn > 0) y.Bad($"{y.leafIn} frames inside the leaf at rest"); }, each: y =>
            {
                if (!y.flag && y.t > 0.5f) { y.flag = true; y.door.Toggle(); } if (y.flag && !y.door.IsOpen == false && y.t > 3f && !y.reactEarly) { y.reactEarly = true; y.door.Toggle(); }
                bool rest = y.t > 1.6f && y.t < 3f || y.t > 4.2f; if (!rest) return; var w = y.who[0]; int n = Physics.OverlapCapsuleNonAlloc(w.local + Vector3.up * 0.45f, w.local + Vector3.up * 1.6f, 0.2f, _over, ~0, QueryTriggerInteraction.Ignore); for (int i = 0; i < n; i++) if (_over[i].name == "leaf") y.leafIn++;
            });
            Add("KC-29", "Jumping onto a citizen: nobody stands on a head", wide, 6f, y => Put(y, 0, 0, false, true), y => { var at = WorldStreamer.ToLocal(y.p.P(y.p.Along(WorldStreamer.ToTrue(y.who[0].local)), y.p.Side(WorldStreamer.ToTrue(y.who[0].local)))); at.y = y.who[0].local.y + 2.6f; M.Teleport(at, Yaw(y.p.dir)); }, y => Vector3.zero, y => { if (M.transform.position.y - y.who[0].local.y > 0.6f) y.Bad("still up there"); }); cases[cases.Count - 1].slidesOff = true;   // off the head to the ground: not standing still

            // -kesarCases KC-14,KC-15: only these, with every seed and frame rate (after a fix; the whole set runs once more at the end)
            var argv = Environment.GetCommandLineArgs(); int only = Array.IndexOf(argv, "-kesarCases"); if (only >= 0 && only + 1 < argv.Length) { var ids = argv[only + 1].Split(','); cases.RemoveAll(c => !ids.Contains(c.id)); Say($"     ONLY {argv[only + 1]}: not the whole set"); }
            var all = new List<(Case c, int tier, int fps, uint seed, Play y)>(); int tierNow = -1;
            IEnumerator One(Case c, int tier, int fps, uint seed)
            {
                if (tier != tierNow) { tierNow = tier; GameSettings.QualityTier = tier; atm.enabled = false; atm.enabled = true; }
                if ((WorldStreamer.ToTrue(M.transform.position) - c.place.at).magnitude > 60f) { Time.captureDeltaTime = 1f / 30f; yield return Go(c.place.at); }
                yield return PlayOnce(c, fps, seed, y => all.Add((c, tier, fps, seed, y)));
            }
            bool Ok(Play y) => y.bad.Count == 0;
            foreach (var place in cases.Select(c => c.place).Distinct().ToList()) foreach (var c in cases.Where(c => c.place == place)) { if (_quick) yield return One(c, 2, 30, Seeds[0]); else foreach (int fps in new[] { 15, 30, 60 }) foreach (var seed in Seeds) yield return One(c, 2, fps, seed); }
            if (!_quick) foreach (int tier in new[] { 1, 0 }) foreach (var place in cases.Select(c => c.place).Distinct().ToList()) foreach (var c in cases.Where(c => c.place == place))
            {
                yield return One(c, tier, 30, Seeds[0]); if (Ok(all[all.Count - 1].y) == Ok(all.First(a => a.c == c && a.tier == 2 && a.fps == 30 && a.seed == Seeds[0]).y)) continue;
                Say($"{c.id}: {(GameSettings.Quality)tier} differs from High: the full set there"); foreach (int fps in new[] { 15, 30, 60 }) foreach (var seed in Seeds) if (fps != 30 || seed != Seeds[0]) yield return One(c, tier, fps, seed);
            }
            string T(int i) => ((GameSettings.Quality)i).ToString();
            foreach (var c in cases)
            {
                var r = all.Where(a => a.c == c).ToList(); var bad = r.Where(a => !Ok(a.y)).ToList(); var re = r.Where(a => a.y.react >= 0f).ToList(); var wk = r.Where(a => a.y.walkAgain >= 0f).ToList();
                Check(c.id, $"{c.what} [{c.place.name.Split(',')[0]}]", bad.Count == 0, $"{r.Count - bad.Count} of {r.Count} runs; deepest overlap {r.Max(a => a.y.overlap) * 100:0.0} cm; contacts {r.Min(a => a.y.contacts)}-{r.Max(a => a.y.contacts)} ({string.Join(", ", r.SelectMany(a => a.y.kinds).GroupBy(k => k).Select(g => $"{g.Count()} {g.Key}"))}); {(c.see && re.Count > 0 ? $"seen {re.Min(a => a.y.react):0.00}-{re.Max(a => a.y.react):0.00} s before impact, {re.Min(a => a.y.reactDist):0.0}-{re.Max(a => a.y.reactDist):0.0} m away; " : "")}{(c.recover && wk.Count > 0 ? $"walking again within {wk.Max(a => a.y.walkAgain):0.0} s, on their line within {r.Max(a => a.y.onRoute):0.0} s; " : "")}player held at most {r.Max(a => a.y.held):0.0} s, moved while still {r.Max(a => a.y.drift) * 100:0.0} cm{(bad.Count > 0 ? "; FAILED " + string.Join(" | ", bad.Take(5).Select(a => $"{T(a.tier)} {a.fps} fps seed {a.seed}: {string.Join(", ", a.y.bad)}")) : "")}");
            }
            {   // the first visible reaction to a sprint against the one to normal movement, the same person, setting and frame rate
                var jog = all.Where(a => a.c.id == "KC-03" && a.y.reactDist > 0f).ToDictionary(a => (a.tier, a.fps, a.seed), a => a.y.reactDist); var ratios = all.Where(a => a.c.id == "KC-04" && a.y.reactDist > 0f && jog.ContainsKey((a.tier, a.fps, a.seed))).Select(a => (a, r: a.y.reactDist / jog[(a.tier, a.fps, a.seed)])).ToList();
                Check("KC-30", $"The first visible reaction to a sprint starts at least {SprintFarther} times as far away as to normal movement", ratios.Count > 0 && ratios.All(x => x.r >= SprintFarther), ratios.Count == 0 ? "nothing to compare" : $"{ratios.Min(x => x.r):0.00} to {ratios.Max(x => x.r):0.00} times over {ratios.Count} pairs {string.Join("; ", ratios.Where(x => x.r < SprintFarther).Take(4).Select(x => $"{T(x.a.tier)} {x.a.fps} fps seed {x.a.seed}: {x.r:0.00}"))}");
                var styles = all.Where(a => a.c.id == "KC-03").Select(a => Mathf.RoundToInt(a.y.react * 5f)).Distinct().Count(); Say($"     differently mannered: {styles} different notice times among the seeds; turned round and walked out {K.LedOut}, backed up {K.BackedUp}");
            }
            Say($"     deepest overlap in all {all.Count} runs {all.Max(a => a.y.overlap) * 100:0.0} cm; passed through {all.Sum(a => a.y.passed)}, jumps {all.Sum(a => a.y.teleports)}, frames in a wall {all.Sum(a => a.y.inWall)}, frames off their pavement {all.Sum(a => a.y.offRoute)}");

            foreach (var gr in all.Where(a => !Ok(a.y)).GroupBy(a => a.c.id)) foreach (var a in gr.Take(3)) foreach (var l in a.y.trace.Take(60)) _lines.Add($"T {a.c.id} {T(a.tier)} {a.fps} fps seed {a.seed}: {l}");
            if (_quick)
            {
                // standing in the bazaar looking along it (step 3's miss): who is out, where, and who is in view
                Time.captureDeltaTime = 1f / 30f; K.Clear(); KesarPeople.CountOverride = 24; KesarWorld.Instance.GoTo(1); Array.Clear(K.DoorNo, 0, 9); for (int i = 0; i < 1500; i++) { yield return null; if (i % 150 == 149) { var e = Eye.transform; var f = e.forward; _lines.Add($"T BAZ {i / 30f:0} s at {WorldStreamer.ToTrue(e.position)} looking {f}: out {K.Walkers.Count}, in view {K.Walkers.Count(w => K.InView(w))}, to-busy {K.ToBusy}, doors {K.FromDoor}, door tries (far, ground, no way, no floor, no room at the door, none on the route, looked at, crowded, used) {string.Join(" ", K.DoorNo)}; rule: {K.BusyTrace}; standing {K.Walkers.Count(w => w.speed < 0.1f)} of them entering {K.Walkers.Count(w => w.entering)}: " + string.Join(" ", K.Walkers.OrderBy(w => w.distance).Select(w => $"{w.distance:0}{(Vector3.Dot(w.local - e.position, f) > 0 ? "a" : "b")}{(G.links[w.link].bazaar ? "B" : "")}{(K.InView(w) ? "v" : "")}"))); } }
                yield break;
            }
            // ---- the tight places, counted again with the measured width, on the ground itself
            if (!_quick)
            {
                Time.captureDeltaTime = 1f / 30f; GameSettings.QualityTier = 2; atm.enabled = false; atm.enabled = true; K.Clear(); int samples = 0; var under = new Dictionary<int, float>(); float least = 9f; var seen = new HashSet<(int, int)>();
                foreach (var tile in S.tiles)
                {
                    var mid = new Vector3(tile.min.x + tile.size / 2f, 0, tile.min.y + tile.size / 2f); var node = G.nodes.OrderBy(n => new Vector2(n.x - mid.x, n.z - mid.z).sqrMagnitude).First(); yield return Go(node);
                    for (int l = 0; l < G.links.Length; l++) for (int i = 0; i < G.links[l].bands; i++)
                    {
                        if (G.links[l].kind == KesarWalkGraph.Zebra) continue; float t = Mathf.Min(i, G.links[l].length); var p = G.Point(l, t, 0f); if (!tile.Contains(p) || !seen.Add((l, i))) continue; float side = (G.lo[G.links[l].band + i] + G.hi[G.links[l].band + i]) / 2f; p = G.Point(l, t, side); float gy = GroundAt(p, p.y + 1f);
                        samples++; float width = K.ClearWidth(l, t, side, gy); least = Mathf.Min(least, width); if (width < need) { under.TryGetValue(l, out float m); under[l] = m + 1f; }
                    }
                }
                Say($"     the tight places on the ground: of {samples} metres of route, {under.Values.Sum():0} m in {under.Count} pieces are narrower than the {need:0.00} m two bodies need; the narrowest {least:0.00} m; the longest {(under.Count > 0 ? under.Values.Max() : 0f):0} m");
            }
        }
        static Vector3 Aim(Play y, float v) { var to = y.p.P(y.p.Along(WorldStreamer.ToTrue(M.transform.position)) + 2f, 0f) - WorldStreamer.ToTrue(M.transform.position); to.y = 0f; return to.normalized * v; }
    }
}
#endif
