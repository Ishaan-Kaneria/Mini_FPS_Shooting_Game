#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// What the passers-by cost the processor (<c>FPSKitBatch.MeasureKesarPeopleCost</c>): High, the bazaar, 4, 8, 16 and 24 people with fixed
    /// seeds, the player walking up and down the street among them; the walkers' own time a frame, mean and 95th of 100. It uses only what the
    /// walkers had before they became solid (FP1.4b), so the same measurement runs on the code before and after. Report
    /// Build/Kesar/kesar-people-cost.txt.
    /// <para>And the M3 benchmark (<see cref="MeasureCounts"/>): 16, 24, 32, 48 and 64 people at three places, density by place off and on.</para>
    /// </summary>
    public static class FPSKitKesarPeopleCost
    {
        static IEnumerator _run; static readonly List<string> _lines = new List<string>(); static double _t0, _limitS = 1200; static bool _failed; static Action _finish;
        public static void Measure()
        {
            _lines.Clear(); _stack.Clear(); _failed = false; _rep = null; _limitS = 1200; _finish = () => File.WriteAllLines(Path.Combine(FPSKitKesar.ReportDir, "kesar-people-cost.txt"), _lines);
            EditorSceneManager.OpenScene(FPSKitKesar.MainScene, OpenSceneMode.Single); FPSKitPlayMode.SuspendStartScene(); _run = Run(); _t0 = EditorApplication.timeSinceStartup; EditorApplication.update += Tick;
        }
        // the editor drives the run frame by frame: a step that yields another IEnumerator runs that one to its end first, as Unity's own
        // coroutines do (FPSKitKesarWalkersTest.Step). Without it a nested wait or walk was one frame: Studio job 20261223-090700 checked the
        // bazaar's navmesh before its tiles had loaded, skipped it, and the quick run ended in 51 s with nothing measured.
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
            try { if (EditorApplication.timeSinceStartup - _t0 > _limitS) throw new Exception($"longer than {_limitS / 60:0} minutes"); if (Step()) return; } catch (Exception e) { _failed = true; _lines.Add("FAIL " + e); Debug.LogError("[Kesar] " + e); if (_rep != null) _rep.error = e.Message; }
            EditorApplication.update -= Tick; Time.captureDeltaTime = 0f; KesarPeople.CountOverride = -1; KesarPeople.DensityOverride = null; DisposeRecorders();
            Directory.CreateDirectory(FPSKitKesar.ReportDir); _finish?.Invoke(); EditorApplication.Exit(_failed ? 1 : 0);
        }
        static IEnumerator Run()
        {
            while (!EditorApplication.isPlaying) { EditorApplication.EnterPlaymode(); yield return null; }
            Time.captureDeltaTime = 1f / 30f; for (int i = 0; i < 10; i++) yield return null;
            var m = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(); var cc = m.GetComponent<CharacterController>(); var s = WorldStreamer.Instance; var kw = KesarWorld.Instance; var kp = KesarPeople.Instance; var atm = AtmosphericVisibility.Active; PlayerMotor.InputEnabled = false;
            GameSettings.QualityTier = 2; atm.enabled = false; atm.enabled = true;
            // each count twice: people spread as before the short-pieces fix (a fair comparison with the measurement before they were solid), and as now
            foreach (bool oldPlaces in new[] { true, false }) foreach (int count in oldPlaces ? new[] { 24, 4, 8, 16, 24 } : new[] { 4, 8, 16, 24 })   // the first 24 only warms up
            {
                kp.Places(oldPlaces);
                KesarPeople.CountOverride = count; UnityEngine.Random.InitState(77); kp.Clear(); kp.Reseed(77u); kw.GoTo(1); double w0 = EditorApplication.timeSinceStartup;
                for (int i = 0; i < 40 || (s.Holding || s.tiles.Any(t => t.DistanceTo(WorldStreamer.ToTrue(m.transform.position)) <= s.loadRadius && !s.IsLoaded(t.scene))) && EditorApplication.timeSinceStartup - w0 < 240; i++) yield return null;
                var ms = new List<float>(); var ahead = m.transform.forward; float fall = 0f; int near = 0;
                for (int f = 0; f < 900; f++)
                {
                    if (f % 150 == 149) ahead = -ahead; fall = cc.isGrounded ? 2f : Mathf.Min(fall + 0.8f, 20f); cc.Move(ahead * (3f / 30f) + Vector3.down * fall / 30f); yield return null; ms.Add(kp.UpdateMs); near = Mathf.Max(near, kp.Walkers.Count(w => w.distance < 10f));
                }
                ms.Sort(); string l = $"High, {count} people{(oldPlaces ? ", spread as before" : ", spread as now")}: {ms.Average():0.000} ms a frame on average, 95 of 100 frames within {ms[(int)(ms.Count * 0.95f)]:0.000} ms, middle {ms[ms.Count / 2]:0.000} ms ({kp.Walkers.Count} there, up to {near} within 10 m; {ms.Count} frames, Studio processor, editor)"; _lines.Add(l); Debug.Log("[Kesar] " + l);
            }
            // a crowd: 24 on 6 m of street, the player pushing to and fro among them, several contacts at once (solid people only: no before)
            {
                KesarPeople.CountOverride = 0; kp.Clear(); var g = kp.Graph; var me = WorldStreamer.ToTrue(m.transform.position); int best = -1; float wide = 0f;
                for (int l = 0; l < g.links.Length; l++) { if (g.links[l].length < 9f || (g.Point(l, g.links[l].length / 2f, 0f) - me).magnitude > 120f) continue; float w = 99f; for (float t = 0f; t < 8f; t += 1f) { g.Band(l, g.links[l].length / 2f - 4f + t, out float a, out float b); w = Mathf.Min(w, b - a); } if (w > wide) { wide = w; best = l; } }
                float mid = g.links[best].length / 2f; g.Band(best, mid, out float lo, out float hi); float step = Mathf.Min(0.75f, (hi - lo) / 3f); double w0 = EditorApplication.timeSinceStartup; m.Teleport(WorldStreamer.ToLocal(g.Point(best, mid, (lo + hi) / 2f)) + Vector3.up * 0.1f, Quaternion.LookRotation(g.Dir(best)).eulerAngles.y);
                for (int i = 0; i < 40 || (s.Holding || s.tiles.Any(t => t.DistanceTo(WorldStreamer.ToTrue(m.transform.position)) <= s.loadRadius && !s.IsLoaded(t.scene))) && EditorApplication.timeSinceStartup - w0 < 240; i++) yield return null;
                var ms = new List<float>(); int most = 0, contacts0 = kp.Contacts; long touching = 0; float fall = 0f; var dir = g.Dir(best);
                for (int round = 0; round < 6; round++)
                {
                    kp.Clear(); for (int i = 0; i < 24; i++) { int row = i / 4, col = i % 4; float t = mid + (row - 2.5f) * 0.9f + (row >= 3 ? 0.4f : -0.4f); kp.Place(-1, best, t, row >= 3 ? -1 : 1, Mathf.Clamp((lo + hi) / 2f + (col - 1.5f) * step, lo, hi), false); }
                    m.Teleport(WorldStreamer.ToLocal(g.Point(best, mid, (lo + hi) / 2f)) + Vector3.up * 0.05f, Quaternion.LookRotation(dir).eulerAngles.y);
                    for (int f = 0; f < 120; f++) { fall = cc.isGrounded ? 2f : Mathf.Min(fall + 0.8f, 20f); cc.Move((f / 20 % 2 == 0 ? dir : -dir) * (5.1f / 30f) + Vector3.down * fall / 30f); yield return null; if (f < 3) continue; ms.Add(kp.UpdateMs); int n = kp.Walkers.Count(w => w.touching); most = Mathf.Max(most, n); touching += n; }
                }
                ms.Sort(); string c = $"High, crowd of 24 on 6 m of street ({hi - lo:0.0} m wide), the player pushing through: {ms.Average():0.000} ms a frame on average, 95 of 100 frames within {ms[(int)(ms.Count * 0.95f)]:0.000} ms, middle {ms[ms.Count / 2]:0.000} ms (up to {most} in contact at once, {touching / (float)ms.Count:0.0} on average, {kp.Contacts - contacts0} contacts; {ms.Count} frames)"; _lines.Add(c); Debug.Log("[Kesar] " + c);
            }
        }

        // ================================================================== M3 benchmark (workstream C, 2026-12-23)

        [Serializable] public class Marker { public string name; public float ms; }
        /// <summary>One measured run: a place, density off or on, a count, with its zero-people baseline just before it (the Studio is shared).</summary>
        [Serializable] public class CountRun
        {
            public string place, density; public int target, people, tier, frames, baseFrames; public float loadAvg, wallS;
            [Tooltip("Mean walkers present / seen (InView: in the camera's view, not hidden, nearer than the haze) within 30 and 55 m, and in the view cone within 55 m.")]
            public float within30, within55, seen30, seen55, cone55;
            [Tooltip("Mean walkers on each class of street (anywhere), and in a narrow lane.")] public float onBazaar, onCommercial, onResidential, onQuiet, inNarrow;
            [Tooltip("KesarPeople.Update a frame (mean, 95th) and its parts; the citizens' foot IK and sole checks (script).")]
            public float peopleMs, peopleP95, walkMs, contactMs, avoidMs, detailMs, spawnMs, syncMs, ikMs, basePeopleMs;
            [Tooltip("The engine's main thread a frame (mean, 95th, 99th, worst), the same in the zero-people baseline, and the mean's difference.")]
            public float mainMs, mainP95, mainP99, mainMax, baseMainMs, baseMainP95, mainDeltaMs;
            [Tooltip("Engine markers by group (see the report's note), this run and its baseline.")] public float animMs, skinMs, physicsMs, navMs, baseAnimMs, baseSkinMs, basePhysicsMs, baseNavMs;
            public List<Marker> markers = new List<Marker>();
            [Tooltip("GC allocated a frame (bytes, mean) and allocations a frame; baseline bytes.")] public float gcBytes, gcCount, baseGcBytes;
            [Tooltip("At the end: used memory and managed heap (MB), citizen bodies made (the pool).")] public long totalMB, monoMB; public int bodies;
            [Tooltip("From the bodies' level data (nothing is drawn headless): triangles shown, shown in the view cone, casting a shadow (one pass each); skinned renderers enabled; animators always evaluated (foot IK) of those shown.")]
            public long trianglesShown, trianglesInCone, shadowTriangles; public float skinnedShown, ikAnimators, animatorsShown;
            [Tooltip("During the measured frames: PROTOTYPE-002's two counts (must be 0), off the navmesh, turned back by a wall, contacts, new walkers in a narrow lane near the player, spawned, recycled, made way.")]
            public int spawnedInView, recycledInView, offNavmesh, blocked, contacts, narrowNew, spawned, recycled, madeWay;
            [Tooltip("Mean walkers present / seen per distance band from the player: 0-10, 10-20, 20-30, 30-40, 40-55, 55-80, 80-120, beyond 120 m.")]
            public float[] binsPresent = new float[8], binsSeen = new float[8];
            [Tooltip("Within 55 m and seen within 55 m at every count (a third of a second apart): while spreading (settle), then while measured.")]
            public List<float> settleWithin55 = new List<float>(), settleSeen55 = new List<float>(), seriesWithin55 = new List<float>(), seriesSeen55 = new List<float>();
            [Tooltip("C3: within 55 m per 100 m of route there (the place's line metres), seen within 55 m per 100 m of the route visible from the start, and within 55 m by class (index: quiet, residential, commercial, bazaar) and per 100 m of that class's route.")]
            public float per100Route55, seenPer100Visible; public float[] within55ByClass = new float[4], per100ByClass = new float[4];
            [Tooltip("C3, density on: the share of the count the place wanted within near_m (mean), how open the view was (0-1, mean), and how many near beyond that share made way to farther out.")]
            public float nearShare = -1f, openness = -1f; public int madeRoom;
        }
        [Serializable] public class PlaceInfo { public string name, how, arrival = "", facing = ""; public int shopsFound, commercialLinks; public float placeYaw, yaw, sightM, placeSightM; public float x, z, routeM30, routeM55, bazaarM55, commercialM55, residentialM55, quietM55, narrowM55;
            [Tooltip("C3: route within 55 m by class measured along the links (KesarPeople.RouteNear; index quiet, residential, commercial, bazaar), its mean width (walking band plus margins, by length), how open the view is all round (0-1), and of the route places within 55 m, the metres inside the camera's view at the start and those with a clear line from the eye (visible), with the hidden share of the view.")]
            public float[] lineM55 = new float[4]; public float lineTotalM55, widthM55, openness, coneRouteM55, visibleRouteM55, hiddenShare; public string classNote = ""; }
        [Serializable] public class CountsReport
        {
            public string started, tier, note = ""; public bool complete, pass; public string error = "", verdict = "";
            public List<string> markersFound = new List<string>(); public int linksBazaar, linksCommercial, linksResidential, linksQuiet, narrowLinks; public float narrowMetres; public string kc15Lane = "", classesAt = ""; public List<string> skipped = new List<string>();
            public List<PlaceInfo> places = new List<PlaceInfo>(); public List<CountRun> runs = new List<CountRun>();
            [Tooltip("C3: the target order (bazaar busiest, residential moderate, quiet edge quietest) per count with density on, judged on seen within 55 m, within 55 m and within 55 m per 100 m of route; for his decision, not part of PASS.")]
            public List<string> order = new List<string>(); public bool orderSeen, orderPresent; public string countConfig = "", experimental = "", profile = "approved", profiles = "";
        }

        static CountsReport _rep; static int _expected;
        sealed class Rec { public string name, group; public ProfilerRecorder r; public bool ns; public double sum, baseSum; public int n, baseN; }
        static List<Rec> _recs = new List<Rec>();
        static void DisposeRecorders() { foreach (var x in _recs) x.r.Dispose(); _recs.Clear(); }

        /// <summary>
        /// The M3 population benchmark (Ishaan 2026-12-23: "benchmark 16, 24, 32, 48 and 64 citizens"): one Studio job, the editor in play mode,
        /// headless. Three places (the bazaar, the family home's residential street, the quietest street of the area by entrances), density by
        /// place off then on, counts 16, 64, 24, 48, 32 (shuffled) through <see cref="KesarPeople.CountOverride"/> only (the approved 8/16/24 are
        /// not touched), each after a zero-people baseline at the same place so the shared Studio's load shows. The street is filled as on
        /// arrival, given 20 s to spread as play spreads it, then measured for 30 s while the player walks up and down the street (turned along it, never at a wall). Medium unless
        /// <c>-kesarTier 0|1|2</c>; <c>-kesarCountsQuick</c>: the bazaar, 16 and 64 only, short (a smoke run first); <c>-kesarCountsMinutes N</c>:
        /// the time limit (110). Writes Build/Kesar/kesar-people-counts.json and .md after every run. Exit 0 only when every run finished, nobody
        /// appeared or was recycled in view, and with density on nobody new went into a narrow lane near the player.
        /// </summary>
        public static void MeasureCounts()
        {
            _lines.Clear(); _stack.Clear(); _failed = false; _rep = new CountsReport { started = DateTime.UtcNow.ToString("u") };
            _expected = 0; var a = Environment.GetCommandLineArgs(); int ai = Array.IndexOf(a, "-kesarCountsMinutes"); _limitS = (ai >= 0 && ai + 1 < a.Length && float.TryParse(a[ai + 1], out var mins) ? mins : 110f) * 60.0;
            _finish = () => { _rep.complete = !_failed && _rep.error == "" && _expected > 0 && _rep.runs.Count == _expected; Judge(); Write(); };
            EditorSceneManager.OpenScene(FPSKitKesar.MainScene, OpenSceneMode.Single); FPSKitPlayMode.SuspendStartScene(); _run = Counts(); _t0 = EditorApplication.timeSinceStartup; EditorApplication.update += Tick;
        }

        static void Judge()
        {
            var bad = new List<string>();
            foreach (var r in _rep.runs) { if (r.spawnedInView > 0 || r.recycledInView > 0) bad.Add($"{r.place} {r.density} {r.target}: {r.spawnedInView} appeared and {r.recycledInView} recycled in view"); if (r.density == "on" && r.narrowNew > 0) bad.Add($"{r.place} on {r.target}: {r.narrowNew} new in a narrow lane near the player"); }
            foreach (var k in _rep.skipped) bad.Add("place skipped: " + k);
            if (!_rep.complete) bad.Add($"not complete: {_rep.runs.Count} of {_expected} runs" + (_rep.error == "" ? "" : ", " + _rep.error));
            Order();
            _rep.pass = bad.Count == 0; _rep.verdict = _rep.pass ? "PASS (the numbers are for his decision; no cost limit is judged here)" : "FAIL: " + string.Join("; ", bad);
            if (!_rep.pass) _failed = true;
        }

        /// <summary>C3: is the order right with density on? Bazaar above residential above the quiet edge, by count.</summary>
        static void Order()
        {
            _rep.order.Clear(); bool seenAll = true, presentAll = true; int judged = 0;
            foreach (int count in _rep.runs.Where(r => r.density == "on").Select(r => r.target).Distinct().OrderBy(c => c))
            {
                CountRun R(string place) => _rep.runs.FirstOrDefault(r => r.density == "on" && r.target == count && r.place == place);
                var b = R("bazaar"); var h = R("residential"); var q = R("quiet edge"); if (b == null || h == null || q == null) continue; judged++;
                bool seen = b.seen55 > h.seen55 && h.seen55 > q.seen55, present = b.within55 > h.within55 && h.within55 > q.within55, perM = b.per100Route55 > h.per100Route55 && h.per100Route55 > q.per100Route55;
                seenAll &= seen; presentAll &= present;
                _rep.order.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}: seen within 55 m {1:0.0} / {2:0.0} / {3:0.0} {4}; within 55 m {5:0.0} / {6:0.0} / {7:0.0} {8}; per 100 m of route {9:0.0} / {10:0.0} / {11:0.0} {12}; wanted near share {13:0.00} / {14:0.00} / {15:0.00}",
                    count, b.seen55, h.seen55, q.seen55, seen ? "in order" : "OUT OF ORDER", b.within55, h.within55, q.within55, present ? "in order" : "OUT OF ORDER", b.per100Route55, h.per100Route55, q.per100Route55, perM ? "in order" : "OUT OF ORDER", b.nearShare, h.nearShare, q.nearShare));
            }
            _rep.orderSeen = judged > 0 && seenAll; _rep.orderPresent = judged > 0 && presentAll;
        }

        static IEnumerator Counts()
        {
            while (!EditorApplication.isPlaying) { EditorApplication.EnterPlaymode(); yield return null; }
            var a = Environment.GetCommandLineArgs(); bool quick = Array.IndexOf(a, "-kesarCountsQuick") >= 0; int ti = Array.IndexOf(a, "-kesarTier"); int tier = ti >= 0 && ti + 1 < a.Length && int.TryParse(a[ti + 1], out var tv) ? Mathf.Clamp(tv, 0, 2) : 1;
            Time.captureDeltaTime = 1f / 30f; for (int i = 0; i < 10; i++) yield return null;
            var m = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(); var cc = m.GetComponent<CharacterController>(); var s = WorldStreamer.Instance; var kw = KesarWorld.Instance; var kp = KesarPeople.Instance; var atm = AtmosphericVisibility.Active; PlayerMotor.InputEnabled = false;
            if (!kp || kp.Graph == null) throw new Exception("no walkers in the Kesar scene");
            GameSettings.QualityTier = tier; if (atm) { atm.enabled = false; atm.enabled = true; }
            _rep.tier = ((GameSettings.Quality)tier).ToString(); _rep.countConfig = KesarPeople.CountConfig; _rep.profile = KesarPeople.ProfileName; _rep.profiles = string.Join(", ", KesarPeople.Profiles.Select(p => p.name)); _rep.experimental = string.Join(", ", KesarPeople.ExperimentalCounts.Select(e => $"{e.name} {e.count}"));
            _rep.note = "Studio processor, editor play mode, headless (-nographics): nothing is drawn or skinned on a GPU, so GPU time is NOT MEASURED and the skinning markers read the CPU side only (likely near 0); triangles come from each body's level data. Animators outside the foot-IK radius cull their transforms when not drawn, and headless nothing is drawn, so the engine's animation time is a floor for play, not the full cost. Engine marker groups: anim = the DirectorUpdateAnimation markers summed when present, else the largest Animators.* marker; skin, physics, nav = the largest marker of the group (the outermost, never double-counted); every marker is listed per run. One seed per run (77), one repeat; baselines control for Studio load, not for noise. Time.captureDeltaTime 1/30 (the earlier cost runs' setting).";
            // after a teleport: held until the ground under the player is loaded (WorldStreamer.HoldHere, as the walkers test and KesarTour do),
            // then until every tile within the load radius is loaded and seated (navmesh reseated on load) and no save is placing the player;
            // at most 240 s, then 20 frames more. settled says whether it got there in time.
            bool settled = false;
            bool Ready() => !s.Holding && !KesarSave.Placing && s.tiles.All(t => t.DistanceTo(WorldStreamer.ToTrue(m.transform.position)) > s.loadRadius || s.IsLoaded(t.scene));
            IEnumerator Settle() { s.HoldHere(); double w0 = EditorApplication.timeSinceStartup; for (int i = 0; i < 5; i++) yield return null; while (!Ready() && EditorApplication.timeSinceStartup - w0 < 240) yield return null; settled = Ready(); for (int i = 0; i < 20; i++) yield return null; }

            var g = kp.Graph;
            // the street classes, counted once the first place's tiles are in (commercial needs loaded buildings; job 20261223-090700 counted
            // before any tile and found 0); commercial is for the links within the cut-off and 50 m of that place only
            void Tally(string at)
            {
                float narrowM = 0f; int[] cls = new int[4]; _rep.narrowLinks = 0;
                for (int l = 0; l < g.links.Length; l++) { cls[(int)kp.ClassOf(l)]++; if (kp.IsNarrow(l)) { _rep.narrowLinks++; narrowM += g.links[l].length; } }
                _rep.linksBazaar = cls[3]; _rep.linksCommercial = cls[2]; _rep.linksResidential = cls[1]; _rep.linksQuiet = cls[0]; _rep.narrowMetres = narrowM; _rep.classesAt = at;
            }
            {   // the KC-15 lane (FP14B_STAGE1_REPORT.md known problem 1): (-4391, 1177), 1.00 m at its narrowest
                var kc = new Vector3(-4391f, 0f, 1177f); int best = -1; float bd = float.MaxValue;
                for (int l = 0; l < g.links.Length; l++) { var q = g.Point(l, g.links[l].length / 2f, 0f) - kc; q.y = 0f; float d = q.magnitude - g.links[l].length / 2f; if (d < bd) { bd = d; best = l; } }
                _rep.kc15Lane = best < 0 ? "no link" : $"link {best}: {(g.links[best].kind == 0 ? "footway" : g.links[best].kind == 1 ? "zebra" : "lane")}, {g.links[best].length:0.0} m, narrowest {kp.WidthM(best):0.00} m by the band plus margins, narrow {kp.IsNarrow(best)}, {Mathf.Max(0f, bd):0.0} m from the point";
            }

            // ---- the places
            var places = new List<(string name, string how, Func<bool> go)>();
            int Named(string n, int fallback) { for (int i = 0; i < kw.places.Length; i++) if (kw.places[i].name == n) return i; return fallback; }
            int bz = Named("Bazaar", 1), home = Named("Family home", 0);
            places.Add(("bazaar", $"KesarWorld place {bz} ({kw.places[bz].name})", () => { kw.GoTo(bz); return true; }));
            if (!quick)
            {
                places.Add(("residential", $"KesarWorld place {home} ({kw.places[home].name})", () => { kw.GoTo(home); return true; }));
                var quiet = QuietSpots(kp, kw); int qi = 0;
                places.Add(("quiet edge", $"the quietest of {quiet.Count} street points by entrances within 50 m (160 m or more from a bazaar street, 40 m inside the area, 120 m of route within 55 m) whose route within 55 m is not mostly bazaar or commercial by the walkers' own classes (C3)", () =>
                {
                    if (qi >= quiet.Count) return false; var (at, yaw) = quiet[qi++]; m.Teleport(WorldStreamer.ToLocal(at) + Vector3.up * 0.1f, yaw); return true;
                }));
            }
            int[] counts = quick ? new[] { 16, 64 } : new[] { 16, 64, 24, 48, 32 };
            _expected = places.Count * 2 * counts.Length;
            int settleF = quick ? 90 : 600, measureF = quick ? 120 : 900, baseF = quick ? 60 : 300;   // 20 s to spread, 30 s measured (the first full run took 264 s in all)

            bool recordersMade = false;
            foreach (var (name, how, go) in places)
            {
                // to the place, its tiles loaded and the player on the navmesh (the quiet edge tries its next point if not)
                bool there = false; string why = "", arrival = ""; int tries = name == "quiet edge" ? 5 : 1;
                for (int attempt = 0; attempt < tries && !there; attempt++)
                {
                    KesarPeople.CountOverride = 0; kp.Clear(); if (!go()) { why += "no more points to try; "; break; }
                    double a0 = EditorApplication.timeSinceStartup; yield return Settle();
                    var at = WorldStreamer.ToTrue(m.transform.position); int missing = s.tiles.Count(t => t.DistanceTo(at) <= s.loadRadius && !s.IsLoaded(t.scene));
                    if (!settled) { why += $"try {attempt + 1} at ({at.x:0}, {at.z:0}): tiles not ready after {EditorApplication.timeSinceStartup - a0:0} s (holding {s.Holding}, placing {KesarSave.Placing}, {missing} tiles within {s.loadRadius:0} m not loaded); "; continue; }
                    there = UnityEngine.AI.NavMesh.SamplePosition(m.transform.position, out var hit, 2f, UnityEngine.AI.NavMesh.AllAreas);
                    if (!there)
                    {   // the place itself may stand off the navmesh (a plinth, a step): the nearest walking-graph place within 15 m (on the navmesh by construction)
                        int bl = -1; float bt = 0f, bd = 15f * 15f;
                        foreach (var (link, t) in kp.AllPlaces) { var q = g.Point(link, t, 0f) - at; q.y = 0f; if (q.sqrMagnitude < bd) { bd = q.sqrMagnitude; bl = link; bt = t; } }
                        if (bl >= 0)
                        {
                            g.Band(bl, bt, out float lo, out float hi); var p = g.Point(bl, bt, hi >= lo ? (lo + hi) / 2f : 0f); m.Teleport(WorldStreamer.ToLocal(p) + Vector3.up * 0.1f, m.transform.eulerAngles.y); yield return Settle();
                            there = settled && UnityEngine.AI.NavMesh.SamplePosition(m.transform.position, out hit, 2f, UnityEngine.AI.NavMesh.AllAreas);
                            if (there) arrival = $"moved {Mathf.Sqrt(bd):0.0} m to the nearest route place (no navmesh within 2 m of the place); ";
                        }
                        if (!there) { why += $"try {attempt + 1} at ({at.x:0}, {at.z:0}): tiles ready, no navmesh within 2 m{(bl < 0 ? ", no route place within 15 m" : " there or at the nearest route place")}; "; continue; }
                    }
                    if ((hit.position - m.transform.position).sqrMagnitude > 0.04f) { m.Teleport(hit.position + Vector3.up * 0.05f, m.transform.eulerAngles.y); for (int i = 0; i < 10; i++) yield return null; }
                    if (name == "quiet edge")
                    {   // C2's quiet edge was 292 of 444 m commercial by the one-shop rule: a quiet place is one the walkers class as quiet or homes
                        KesarPeople.DensityOverride = true; for (int i = 0; i < 3; i++) yield return null; var mix = new float[4]; kp.RouteNear(WorldStreamer.ToTrue(m.transform.position), 55f, mix); float all = mix.Sum(), busy = all > 0f ? (mix[2] + mix[3]) / all : 1f;
                        string note = string.Format(System.Globalization.CultureInfo.InvariantCulture, "try {0}: {1:0} of {2:0} m bazaar or commercial", attempt + 1, mix[2] + mix[3], all);
                        if (busy > 0.5f && attempt < tries - 1) { why += note + ", busier than a quiet edge; "; there = false; continue; }
                        arrival += note + (busy > 0.5f ? " (the last point tried, kept: no quieter one)" : "") + "; ";
                    }
                    arrival += $"ready {EditorApplication.timeSinceStartup - a0:0} s after the teleport, {s.LoadedTiles.Count()} tiles loaded";
                }
                if (!there) { _rep.skipped.Add($"{name}: {why}"); Debug.LogError($"[Kesar] counts: place {name} skipped: {why}"); Write(); continue; }   // the run FAILs (Judge); the other places are still measured
                if (_rep.classesAt == "") Tally(name);
                var start = m.transform.position; var startYaw = m.transform.eulerAngles.y; var eyeTrue = WorldStreamer.ToTrue(start); var eyeAt = start + Vector3.up * 1.6f;
                float placeYaw = startYaw, placeSight = Sight(eyeAt, placeYaw); var along = AlongStreet(kp, start, eyeAt); string facing;
                if (along.HasValue && Sight(eyeAt, along.Value) > placeSight + 1f) { startYaw = along.Value; m.Teleport(start, startYaw); for (int i = 0; i < 5; i++) yield return null; facing = $"turned from the place's own heading ({placeYaw:0} deg, sees {placeSight:0} m) to along the street ({startYaw:0} deg, sees {Sight(eyeAt, startYaw):0} m)"; }
                else facing = $"the place's own heading ({placeYaw:0} deg, sees {placeSight:0} m), already along the street{(along.HasValue ? "" : " (no route within 10 m)")}";
                var info = new PlaceInfo { name = name, how = how, arrival = arrival, facing = facing, placeYaw = placeYaw, placeSightM = placeSight, yaw = startYaw, sightM = Sight(eyeAt, startYaw), x = eyeTrue.x, z = eyeTrue.z }; KesarPeople.DensityOverride = true; kp.ClassOf(0);   // the commercial streets of the loaded tiles
                info.shopsFound = kp.ShopsFound; for (int l = 0; l < g.links.Length; l++) if (kp.ClassOf(l) == KesarPeople.StreetClass.Commercial) info.commercialLinks++;
                foreach (var (link, t) in kp.AllPlaces)
                {
                    var q = g.Point(link, t, 0f) - eyeTrue; q.y = 0f; float d = q.magnitude; if (d > 55f) continue; const float every = 4f;   // a place about every 4 m of route (KesarPeople.PlaceEvery)
                    info.routeM55 += every; if (d <= 30f) info.routeM30 += every; if (kp.IsNarrow(link)) info.narrowM55 += every;
                    switch (kp.ClassOf(link)) { case KesarPeople.StreetClass.Bazaar: info.bazaarM55 += every; break; case KesarPeople.StreetClass.Commercial: info.commercialM55 += every; break; case KesarPeople.StreetClass.Residential: info.residentialM55 += every; break; default: info.quietM55 += every; break; }
                }
                {   // C3: the place's streets measured apart (route, width, view, occlusion), with the classes the walkers use
                    KesarPeople.DensityOverride = true; kp.ClassOf(0); kp.RouteNear(eyeTrue, 55f, info.lineM55); info.lineTotalM55 = info.lineM55.Sum(); info.openness = kp.Openness(eyeAt, WorldSettings.People.near_m);
                    var cam = m.GetComponentInChildren<Camera>(); var planes = cam ? GeometryUtility.CalculateFrustumPlanes(cam) : null; float wsum = 0f, wlen = 0f;
                    foreach (var (link, t) in kp.AllPlaces)
                    {
                        var pt = g.Point(link, t, 0f); var q = pt - eyeTrue; q.y = 0f; if (q.magnitude > 55f) continue; wsum += kp.WidthM(link) * 4f; wlen += 4f;
                        var lp = WorldStreamer.ToLocal(pt) + Vector3.up * 1.0f; if (planes == null || !GeometryUtility.TestPlanesAABB(planes, new Bounds(lp, Vector3.one * 0.5f))) continue; info.coneRouteM55 += 4f;
                        if (!Physics.Linecast(eyeAt, lp, out _, ~0, QueryTriggerInteraction.Ignore)) info.visibleRouteM55 += 4f;
                    }
                    info.widthM55 = wlen > 0f ? wsum / wlen : 0f; info.hiddenShare = info.coneRouteM55 > 0f ? 1f - info.visibleRouteM55 / info.coneRouteM55 : 0f;
                    info.classNote = $"shop_count {KesarPeople.Density.shop_count}, shop_m {KesarPeople.Density.shop_m:0}";
                }
                _rep.places.Add(info);
                if (!recordersMade)
                {   // a warm-up with people, so the engine's animation and physics markers exist, then the recorders
                    KesarPeople.DensityOverride = false; KesarPeople.CountOverride = 24; kp.Clear(); kp.Fill(); for (int i = 0; i < 90; i++) yield return null;
                    MakeRecorders(); recordersMade = true; KesarPeople.CountOverride = 0; kp.Clear();
                }
                foreach (bool on in new[] { false, true })
                    foreach (int count in counts)
                    {
                        var run = new CountRun { place = name, density = on ? "on" : "off", target = count, tier = tier, loadAvg = LoadAvg() }; double wall0 = EditorApplication.timeSinceStartup;
                        KesarPeople.DensityOverride = on;
                        m.Teleport(start, startYaw); for (int i = 0; i < 5; i++) yield return null;
                        // the zero-people baseline, the same walk at the same place
                        KesarPeople.CountOverride = 0; kp.Clear(); for (int i = 0; i < 30; i++) yield return null;
                        var bs = new Sample(); yield return Walk(m, cc, kp, baseF, bs, false);
                        run.baseFrames = bs.main.Count; run.baseMainMs = Mean(bs.main); run.baseMainP95 = Pct(bs.main, 0.95f); run.basePeopleMs = Mean(bs.people); run.baseGcBytes = Mean(bs.gc);
                        foreach (var x in _recs) { x.baseSum = x.sum; x.baseN = x.n; }
                        // the count: filled as on arrival, spread as play spreads it, then measured
                        m.Teleport(start, startYaw); for (int i = 0; i < 5; i++) yield return null;
                        KesarPeople.CountOverride = count; UnityEngine.Random.InitState(77 + count); kp.Reseed(77u); kp.Clear(); kp.Fill();
                        var ss = new Sample(); yield return Walk(m, cc, kp, settleF, ss, true, false);
                        run.settleWithin55 = ss.within55Series; run.settleSeen55 = ss.seen55Series;
                        int sv = kp.SpawnedInView, rv = kp.RecycledInView, on0 = kp.OffNavmesh, bl = kp.Blocked, ct = kp.Contacts, nn = kp.NarrowNew, sp = kp.Spawned, rc = kp.Recycled, mw = kp.MadeWay, mr = kp.MadeRoom;
                        var ms = new Sample(); yield return Walk(m, cc, kp, measureF, ms, true);
                        run.spawnedInView = kp.SpawnedInView - sv; run.recycledInView = kp.RecycledInView - rv; run.offNavmesh = kp.OffNavmesh - on0; run.blocked = kp.Blocked - bl; run.contacts = kp.Contacts - ct; run.narrowNew = kp.NarrowNew - nn; run.spawned = kp.Spawned - sp; run.recycled = kp.Recycled - rc; run.madeWay = kp.MadeWay - mw; run.madeRoom = kp.MadeRoom - mr;
                        run.frames = ms.main.Count; run.people = Mathf.RoundToInt(ms.present / Mathf.Max(1, ms.samples));
                        run.mainMs = Mean(ms.main); run.mainP95 = Pct(ms.main, 0.95f); run.mainP99 = Pct(ms.main, 0.99f); run.mainMax = ms.main.Count > 0 ? ms.main.Max() : 0f; run.mainDeltaMs = run.mainMs - run.baseMainMs;
                        run.peopleMs = Mean(ms.people); run.peopleP95 = Pct(ms.people, 0.95f); run.ikMs = Mean(ms.ik); run.gcBytes = Mean(ms.gc); run.gcCount = Mean(ms.gcN);
                        run.walkMs = (float)(ms.parts[0] / Math.Max(1, ms.main.Count)); run.contactMs = (float)(ms.parts[1] / Math.Max(1, ms.main.Count)); run.avoidMs = (float)(ms.parts[2] / Math.Max(1, ms.main.Count)); run.detailMs = (float)(ms.parts[3] / Math.Max(1, ms.main.Count)); run.spawnMs = (float)(ms.parts[4] / Math.Max(1, ms.main.Count)); run.syncMs = (float)(ms.parts[5] / Math.Max(1, ms.main.Count));
                        float k = 1f / Mathf.Max(1, ms.samples);
                        for (int b = 0; b < 8; b++) { run.binsPresent[b] = ms.binsPresent[b] * k; run.binsSeen[b] = ms.binsSeen[b] * k; }
                        run.seriesWithin55 = ms.within55Series; run.seriesSeen55 = ms.seen55Series;
                        run.within30 = ms.within30 * k; run.within55 = ms.within55 * k; run.seen30 = ms.seen30 * k; run.seen55 = ms.seen55 * k; run.cone55 = ms.cone55 * k;
                        for (int c = 0; c < 4; c++) { run.within55ByClass[c] = ms.cls55[c] * k; run.per100ByClass[c] = info.lineM55[c] > 1f ? run.within55ByClass[c] * 100f / info.lineM55[c] : 0f; }
                        run.per100Route55 = info.lineTotalM55 > 1f ? run.within55 * 100f / info.lineTotalM55 : 0f; run.seenPer100Visible = info.visibleRouteM55 > 1f ? run.seen55 * 100f / info.visibleRouteM55 : 0f;
                        if (on) { run.nearShare = ms.share * k; run.openness = ms.open * k; }
                        run.onBazaar = ms.cls[3] * k; run.onCommercial = ms.cls[2] * k; run.onResidential = ms.cls[1] * k; run.onQuiet = ms.cls[0] * k; run.inNarrow = ms.narrow * k;
                        run.trianglesShown = (long)(ms.tri * k); run.trianglesInCone = (long)(ms.triCone * k); run.shadowTriangles = (long)(ms.triShadow * k); run.skinnedShown = (float)(ms.skinned * k); run.ikAnimators = (float)(ms.ikAnim * k); run.animatorsShown = (float)(ms.anims * k);
                        Groups(run);
                        run.totalMB = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024); run.monoMB = UnityEngine.Profiling.Profiler.GetMonoUsedSizeLong() / (1024 * 1024);
                        run.bodies = UnityEngine.Object.FindObjectsByType<KesarCitizen>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                        run.wallS = (float)(EditorApplication.timeSinceStartup - wall0);
                        _rep.runs.Add(run); Write();
                        Debug.Log($"[Kesar] counts: {name} density {run.density}, {count} wanted, {run.people} there: seen {run.seen30:0.0} within 30 m, {run.seen55:0.0} within 55 m; people {run.peopleMs:0.000} ms (95th {run.peopleP95:0.000}), IK {run.ikMs:0.000}, anim {run.animMs:0.000}, main {run.mainMs:0.00} ms (+{run.mainDeltaMs:0.00} over the baseline), GC {run.gcBytes:0} B a frame; in view appeared {run.spawnedInView} recycled {run.recycledInView}; narrow new {run.narrowNew}; {run.wallS:0} s");
                    }
            }
            KesarPeople.CountOverride = -1; KesarPeople.DensityOverride = null; kp.Clear();
        }

        /// <summary>What one walk saw, frame by frame (timings) and every tenth frame (people, from outside the frames timed).</summary>
        sealed class Sample
        {
            public readonly List<float> main = new List<float>(512), people = new List<float>(512), ik = new List<float>(512), gc = new List<float>(512), gcN = new List<float>(512);
            public readonly double[] parts = new double[6]; public readonly int[] cls = new int[4], cls55 = new int[4]; public float share, open;
            public int samples, present, within30, within55, seen30, seen55, cone55, narrow; public double tri, triCone, triShadow, skinned, ikAnim, anims;
            public readonly int[] binsPresent = new int[8], binsSeen = new int[8]; public readonly List<float> within55Series = new List<float>(), seen55Series = new List<float>();
        }

        /// <summary>The player walks 3 m/s up and down (5 s each way) for <paramref name="frames"/> frames. Frames 5 and 6 of every ten carry the
        /// people count (raycasts of its own) and are left out of the timings.</summary>
        static IEnumerator Walk(PlayerMotor m, CharacterController cc, KesarPeople kp, int frames, Sample into, bool people, bool timed = true)
        {
            var ahead = m.transform.forward; ahead.y = 0f; ahead.Normalize(); float fall = 0f; var tier = kp.Tier;
            int shadows = WorldSettings.People.shadow_levels != null && WorldSettings.People.shadow_levels.Length == 3 ? WorldSettings.People.shadow_levels[tier] : 4;
            foreach (var x in _recs) { x.sum = 0; x.n = 0; }
            for (int f = 0; f < frames; f++)
            {
                if (f % 150 == 149) ahead = -ahead; fall = cc.isGrounded ? 2f : Mathf.Min(fall + 0.8f, 20f); cc.Move(ahead * (3f / 30f) + Vector3.down * fall / 30f);
                KesarCitizen.IkTicks = 0; yield return null; if (into == null) continue;
                bool counting = people && f % 10 == 5, skip = f % 10 == 5 || f % 10 == 6;
                if (!skip && timed)
                {
                    float main = -1f, gcb = 0f, gcn = 0f;
                    foreach (var x in _recs)
                    {
                        if (!x.r.Valid) continue; double v = x.r.LastValue;
                        if (x.group == "main") main = (float)(v * 1e-6); else if (x.group == "gc") gcb = (float)v; else if (x.group == "gcn") gcn = (float)v; else { x.sum += x.ns ? v * 1e-6 : v; x.n++; }
                    }
                    into.main.Add(main); into.people.Add(kp.UpdateMs); into.ik.Add((float)(KesarCitizen.IkTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency)); into.gc.Add(gcb); into.gcN.Add(gcn);
                    for (int p = 0; p < 6; p++) into.parts[p] += kp.PartMs[p];
                }
                if (counting)
                {
                    into.samples++; into.present += kp.Walkers.Count; int w55 = into.within55, s55 = into.seen55; into.share += kp.NearShareNow; into.open += kp.OpennessNow;
                    foreach (var w in kp.Walkers)
                    {
                        float d = w.distance; bool seen = kp.InView(w); int bin = Bin(d); into.binsPresent[bin]++; if (seen) into.binsSeen[bin]++;
                        if (d <= 30f) { into.within30++; if (seen) into.seen30++; }
                        if (d <= 55f) { into.within55++; if (seen) into.seen55++; if (kp.InFrustum(w)) into.cone55++; into.cls55[(int)kp.ClassOf(w.link)]++; }
                        into.cls[(int)kp.ClassOf(w.link)]++; if (kp.IsNarrow(w.link)) into.narrow++;
                        int lv = w.body.Shown; if (lv < 0) continue; var level = w.body.levels[lv];
                        into.tri += level.triangles; into.skinned += level.renderers.Length; into.anims++; if (kp.InFrustum(w)) into.triCone += level.triangles; if (lv < shadows) into.triShadow += level.triangles;
                        if (w.body.animator && w.body.animator.cullingMode == AnimatorCullingMode.AlwaysAnimate) into.ikAnim++;
                    }
                    into.within55Series.Add(into.within55 - w55); into.seen55Series.Add(into.seen55 - s55);
                }
            }
        }

        /// <summary>Every engine marker for animation, skinning, physics and navigation the editor knows after the warm-up, the main thread's
        /// frame time and the GC counters. All are listed in the report so the groups can be checked.</summary>
        static void MakeRecorders()
        {
            DisposeRecorders(); var handles = new List<ProfilerRecorderHandle>(); ProfilerRecorderHandle.GetAvailable(handles);
            foreach (var h in handles)
            {
                var d = ProfilerRecorderHandle.GetDescription(h); string n = d.Name; if (string.IsNullOrEmpty(n)) continue; string group = null;
                if (n == "Main Thread") group = "main";
                else if (n == "GC Allocated In Frame") group = "gc";
                else if (n == "GC Allocation In Frame Count") group = "gcn";
                else if (n.Contains("DirectorUpdateAnimation") || n.StartsWith("Animators.") || n.StartsWith("Animator.")) group = "anim";
                else if (n.Contains("Skinning") || n.StartsWith("SkinnedMesh")) group = "skin";
                else if (n.StartsWith("Physics.Sync") || n == "FixedUpdate.PhysicsFixedUpdate" || n == "Physics.Simulate" || n == "Physics.Processing") group = "physics";
                else if (n.StartsWith("NavMesh") || n.StartsWith("AI.")) group = "nav";
                if (group == null || _recs.Count >= 48) continue;
                var opts = ProfilerRecorderOptions.Default;   // summed over the frame, on every thread (worker jobs included)
                var r = ProfilerRecorder.StartNew(d.Category, n, 1, opts); _recs.Add(new Rec { name = n, group = group, r = r, ns = d.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds });
                _rep.markersFound.Add($"{group}: {n} ({d.Category.Name}, {d.UnitType})");
            }
            if (!_recs.Any(x => x.group == "main")) _rep.note += " No 'Main Thread' recorder: main-thread frame times read -1.";
        }

        static void Groups(CountRun run)
        {
            foreach (var x in _recs) if (x.group != "main" && x.group != "gc" && x.group != "gcn") run.markers.Add(new Marker { name = x.name, ms = (float)(x.n > 0 ? x.sum / x.n : 0) });
            float G(string group, bool baseline)
            {
                double M(Rec x) => baseline ? (x.baseN > 0 ? x.baseSum / x.baseN : 0) : (x.n > 0 ? x.sum / x.n : 0);
                var of = _recs.Where(x => x.group == group).ToList(); if (of.Count == 0) return -1f;
                if (group == "anim" && of.Any(x => x.name.Contains("DirectorUpdateAnimation"))) return (float)of.Where(x => x.name.Contains("DirectorUpdateAnimation")).Sum(M);
                return (float)of.Max(M);
            }
            run.animMs = G("anim", false); run.skinMs = G("skin", false); run.physicsMs = G("physics", false); run.navMs = G("nav", false);
            run.baseAnimMs = G("anim", true); run.baseSkinMs = G("skin", true); run.basePhysicsMs = G("physics", true); run.baseNavMs = G("nav", true);
        }

        /// <summary>Street points for the quiet edge, quietest first: graph nodes 40 m inside the area, 160 m or more from any bazaar street, with
        /// at least 120 m of route within 55 m, ordered by the entrances within 50 m (fewest first), then by route.</summary>
        static List<(Vector3 at, float yaw)> QuietSpots(KesarPeople kp, KesarWorld kw)
        {
            var g = kp.Graph; var spots = new Dictionary<long, int>(); var bazaar = new HashSet<long>(); var doors = new Dictionary<long, int>();
            long C(float x, float z) => ((long)Mathf.FloorToInt(x / 16f) << 32) ^ (uint)Mathf.FloorToInt(z / 16f);
            foreach (var (link, t) in kp.AllPlaces) { var p = g.Point(link, t, 0f); long c = C(p.x, p.z); spots[c] = spots.TryGetValue(c, out var n) ? n + 1 : 1; }
            for (int l = 0; l < g.links.Length; l++) if (g.links[l].bazaar) { var p = g.Point(l, g.links[l].length / 2f, 0f); bazaar.Add(C(p.x, p.z)); }
            foreach (var d in g.doors) { long c = C(d.x, d.z); doors[c] = doors.TryGetValue(c, out var n) ? n + 1 : 1; }
            int Around(Dictionary<long, int> map, Vector3 p, float r) { int k = Mathf.CeilToInt(r / 16f), cx = Mathf.FloorToInt(p.x / 16f), cz = Mathf.FloorToInt(p.z / 16f), sum = 0; for (int i = -k; i <= k; i++) for (int j = -k; j <= k; j++) if ((i * i + j * j) * 256f <= (r + 12f) * (r + 12f) && map.TryGetValue(((long)(cx + i) << 32) ^ (uint)(cz + j), out var n)) sum += n; return sum; }
            bool NearBazaar(Vector3 p) { int k = 10, cx = Mathf.FloorToInt(p.x / 16f), cz = Mathf.FloorToInt(p.z / 16f); for (int i = -k; i <= k; i++) for (int j = -k; j <= k; j++) if (bazaar.Contains(((long)(cx + i) << 32) ^ (uint)(cz + j))) return true; return false; }
            var found = new List<(Vector3 at, float yaw, int doors, int route)>();
            for (int n = 0; n < g.nodes.Length; n++)
            {
                var p = g.nodes[n]; if (p.x < kw.areaMin.x + 40f || p.z < kw.areaMin.y + 40f || p.x > kw.areaMax.x - 40f || p.z > kw.areaMax.y - 40f) continue;
                int along = -1; foreach (var l in g.at[n]) if (g.links[l].kind != KesarWalkGraph.Zebra && g.links[l].length >= 6f && !kp.IsNarrow(l)) { along = l; break; } if (along < 0) continue;
                int route = Around(spots, p, 55f) * 4; if (route < 120) continue; if (NearBazaar(p)) continue;
                found.Add((p, Quaternion.LookRotation(g.Dir(along)).eulerAngles.y, Around(doors, p, 50f), route));
            }
            // one point per 60 m (nodes come in clusters), the quietest first
            var pick = new List<(Vector3 at, float yaw)>();
            foreach (var f in found.OrderBy(x => x.doors).ThenByDescending(x => x.route)) { if (pick.Any(q => (q.at - f.at).sqrMagnitude < 3600f)) continue; pick.Add((f.at, f.yaw)); if (pick.Count >= 5) break; }
            return pick;
        }

        static readonly float[] BinEdges = { 10f, 20f, 30f, 40f, 55f, 80f, 120f };
        static int Bin(float d) { for (int i = 0; i < BinEdges.Length; i++) if (d <= BinEdges[i]) return i; return BinEdges.Length; }

        /// <summary>How far the eye sees along a heading (a ray at eye height, up to 120 m).</summary>
        static float Sight(Vector3 eye, float yaw) { var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; return Physics.Raycast(eye, dir, out var h, 120f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 120f; }

        /// <summary>
        /// Along the street, not at a wall: of the headings along the route links within 10 m of the player (both ways), the one the eye sees
        /// farthest along. The Family home place looks at the home's gate 4 m away (FPSKitKesar.Places, along = false), and the first full run
        /// walked the player into that gate: 34 of 64 within 55 m, 0.3 seen (job 20261223-105725). Null when no route is near.
        /// </summary>
        static float? AlongStreet(KesarPeople kp, Vector3 local, Vector3 eye)
        {
            var g = kp.Graph; var at = WorldStreamer.ToTrue(local); float best = -1f, yaw = 0f; var tried = new HashSet<int>();
            foreach (var (link, t) in kp.AllPlaces)
            {
                var q = g.Point(link, t, 0f) - at; q.y = 0f; if (q.sqrMagnitude > 100f || !tried.Add(link) || g.links[link].kind == KesarWalkGraph.Zebra) continue;
                var d = g.Dir(link); foreach (var dir in new[] { d, -d }) { float y = Quaternion.LookRotation(dir).eulerAngles.y, sight = Sight(eye, y); if (sight > best) { best = sight; yaw = y; } }
            }
            return best < 0f ? (float?)null : yaw;
        }

        static float LoadAvg() { try { var t = File.ReadAllText("/proc/loadavg").Split(' '); return float.Parse(t[0], System.Globalization.CultureInfo.InvariantCulture); } catch (Exception) { return -1f; } }
        static float Mean(List<float> v) => v.Count == 0 ? 0f : v.Average();
        static float Pct(List<float> v, float p) { if (v.Count == 0) return 0f; var o = v.OrderBy(x => x).ToList(); return o[Mathf.Min(o.Count - 1, (int)(o.Count * p))]; }

        /// <summary>The JSON and a Markdown table, written after every run (a stopped job keeps what it measured).</summary>
        static void Write()
        {
            if (_rep == null) return; Directory.CreateDirectory(FPSKitKesar.ReportDir);
            File.WriteAllText(Path.Combine(FPSKitKesar.ReportDir, "kesar-people-counts.json"), JsonUtility.ToJson(_rep, true));
            var sb = new StringBuilder(); var ic = System.Globalization.CultureInfo.InvariantCulture;
            sb.AppendLine($"# Kesar people benchmark, 16-64 (M3, workstream C)\n\nStarted {_rep.started}; tier {_rep.tier}; complete {_rep.complete}; {(_rep.verdict == "" ? "running" : _rep.verdict)}{(_rep.error != "" ? "; error: " + _rep.error : "")}\n");
            sb.AppendLine("**GPU cost: not measured** (the Studio has no GPU; the job runs headless). " + _rep.note + "\n");
            sb.AppendLine($"Street classes (links, counted at {(_rep.classesAt == "" ? "no place reached" : "the " + _rep.classesAt)}): bazaar {_rep.linksBazaar}, commercial {_rep.linksCommercial} (near that place, from its loaded tiles), residential {_rep.linksResidential}, quiet {_rep.linksQuiet}; narrow lanes {_rep.narrowLinks} links, {_rep.narrowMetres:0} m. KC-15 lane: {_rep.kc15Lane}.\n");
            foreach (var k in _rep.skipped) sb.AppendLine($"**Skipped:** {k}\n");
            sb.AppendLine("Facing: " + string.Join("; ", _rep.places.Select(p => $"{p.name}: {p.facing}")) + "\n");
            sb.AppendLine("| Place | How chosen | Arrival | Trading shops loaded / commercial links | Route within 30 / 55 m | Within 55 m: bazaar / commercial / residential / quiet / narrow (m) |\n|---|---|---|---:|---:|---|");
            foreach (var p in _rep.places) sb.AppendLine($"| {p.name} ({p.x:0}, {p.z:0}) | {p.how} | {p.arrival} | {p.shopsFound} / {p.commercialLinks} | {p.routeM30:0} / {p.routeM55:0} m | {p.bazaarM55:0} / {p.commercialM55:0} / {p.residentialM55:0} / {p.quietM55:0} / {p.narrowM55:0} |");
            sb.AppendLine("\n| Place | Density | Wanted | There | Seen <=30 m | Seen <=55 m | Within 55 m | People ms (95th) | walk / contact / avoid / detail / spawn / sync | IK ms | Anim ms (base) | Skin ms | Physics ms | Main ms (base, +) | GC B/frame (base) | Tris shown / in cone / shadow | Skinned | IK animators | In-view appear / recycle | Narrow new | Load | Wall s |");
            sb.AppendLine("|---|---|---:|---:|---:|---:|---:|---:|---|---:|---:|---:|---:|---:|---:|---|---:|---:|---|---:|---:|---:|");
            foreach (var r in _rep.runs)
                sb.AppendLine(string.Format(ic, "| {0} | {1} | {2} | {3} | {4:0.0} | {5:0.0} | {6:0.0} | {7:0.000} ({8:0.000}) | {9:0.000} / {10:0.000} / {11:0.000} / {12:0.000} / {13:0.000} / {14:0.000} | {15:0.000} | {16:0.000} ({17:0.000}) | {18:0.000} | {19:0.000} | {20:0.00} ({21:0.00}, {22:+0.00;-0.00}) | {23:0} ({24:0}) | {25:N0} / {26:N0} / {27:N0} | {28:0.0} | {29:0.0} | {30} / {31} | {32} | {33:0.0} | {34:0} |",
                    r.place, r.density, r.target, r.people, r.seen30, r.seen55, r.within55, r.peopleMs, r.peopleP95, r.walkMs, r.contactMs, r.avoidMs, r.detailMs, r.spawnMs, r.syncMs, r.ikMs, r.animMs, r.baseAnimMs, r.skinMs, r.physicsMs, r.mainMs, r.baseMainMs, r.mainDeltaMs, r.gcBytes, r.baseGcBytes, r.trianglesShown, r.trianglesInCone, r.shadowTriangles, r.skinnedShown, r.ikAnimators, r.spawnedInView, r.recycledInView, r.narrowNew, r.loadAvg, r.wallS));
            sb.AppendLine("\n## Where the people are\n\nMean present (seen) per band from the player; and seen within 55 m over time, the mean of each third of the spreading and of the measured walk.\n");
            sb.AppendLine("| Place | Density | Wanted | 0-10 | 10-20 | 20-30 | 30-40 | 40-55 | 55-80 | 80-120 | >120 | Seen <=55 m while spreading (thirds) | measured (thirds) |\n|---|---|---:|---|---|---|---|---|---|---|---|---|---|");
            string Thirds(List<float> v) { if (v == null || v.Count < 3) return "-"; int n = v.Count / 3; return string.Format(ic, "{0:0.0} / {1:0.0} / {2:0.0}", v.Take(n).Average(), v.Skip(n).Take(n).Average(), v.Skip(2 * n).Average()); }
            foreach (var r in _rep.runs) sb.AppendLine($"| {r.place} | {r.density} | {r.target} | " + string.Join(" | ", Enumerable.Range(0, 8).Select(b => string.Format(ic, "{0:0.0} ({1:0.0})", r.binsPresent[b], r.binsSeen[b]))) + $" | {Thirds(r.settleSeen55)} | {Thirds(r.seriesSeen55)} |");
            sb.AppendLine($"\n## C3: what makes a place look busy\n\nCount configuration in the game: {_rep.countConfig} (experimental, for comparison only: {_rep.experimental}); the benchmark sets each count itself. People profile for this run: {_rep.profile} (experimental profiles, by -kesarPeopleProfile NAME for one run: {_rep.profiles}).\n");
            sb.AppendLine("| Place | Route within 55 m (along the links): quiet / residential / commercial / bazaar = all | Mean width | Open all round | Route in the view at the start / visible / hidden share | Classes |\n|---|---|---:|---:|---|---|");
            foreach (var p in _rep.places) sb.AppendLine(string.Format(ic, "| {0} | {1:0} / {2:0} / {3:0} / {4:0} = {5:0} m | {6:0.0} m | {7:0.00} | {8:0} / {9:0} m / {10:0%} | {11} |", p.name, p.lineM55[0], p.lineM55[1], p.lineM55[2], p.lineM55[3], p.lineTotalM55, p.widthM55, p.openness, p.coneRouteM55, p.visibleRouteM55, p.hiddenShare, p.classNote));
            sb.AppendLine("\n| Place | Density | Wanted | Within 55 m | per 100 m of route | Seen 55 m | per 100 m visible | Within 55 m by class: quiet / residential / commercial / bazaar (per 100 m of each) | Wanted near share | Open | Made way / made room |\n|---|---|---:|---:|---:|---:|---:|---|---:|---:|---|");
            foreach (var r in _rep.runs) sb.AppendLine(string.Format(ic, "| {0} | {1} | {2} | {3:0.0} | {4:0.0} | {5:0.0} | {6:0.0} | {7} | {8} | {9} | {10} / {11} |", r.place, r.density, r.target, r.within55, r.per100Route55, r.seen55, r.seenPer100Visible,
                string.Join(" / ", Enumerable.Range(0, 4).Select(c => string.Format(ic, "{0:0.0} ({1:0.0})", r.within55ByClass[c], r.per100ByClass[c]))), r.nearShare < 0f ? "-" : r.nearShare.ToString("0.00", ic), r.openness < 0f ? "-" : r.openness.ToString("0.00", ic), r.madeWay, r.madeRoom));
            sb.AppendLine($"\nOrder with density on (bazaar / residential / quiet edge; not part of PASS): seen {(_rep.orderSeen ? "in order at every count" : "NOT in order at every count")}, present {(_rep.orderPresent ? "in order at every count" : "NOT in order at every count")}.\n");
            foreach (var o in _rep.order) sb.AppendLine("- " + o);
            sb.AppendLine("\nMarkers recorded: " + string.Join("; ", _rep.markersFound));
            File.WriteAllText(Path.Combine(FPSKitKesar.ReportDir, "kesar-people-counts.md"), sb.ToString());
        }
    }
}
#endif
