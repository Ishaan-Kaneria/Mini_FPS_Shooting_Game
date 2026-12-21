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
    /// Where Kesar's people can appear (<c>FPSKitBatch.VerifyKesarPlaces</c>, Ishaan 2026-12-21): a place about every 4 m on every street, before
    /// and after the short-pieces fix; the northern bazaar's doors; standing 30 s in the bazaar's south, middle (step 3's empty spot) and north,
    /// then looking both ways, his minimums, three seeds on each setting; the side streets not emptied. Report Build/Kesar/kesar-places.txt.
    /// </summary>
    public static class FPSKitKesarPlacesTest
    {
        // his bar of 2026-12-21, as in the arrival check: on the bazaar within 60 m, and in view (here: each way), Low, Medium, High
        static readonly int[] OnBazaar = { 2, 4, 6 }, InView = { 1, 2, 3 }; static readonly uint[] Seeds = { 1101u, 2202u, 3303u };
        static readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>(); static readonly List<string> _lines = new List<string>(); static int _failed; static double _t0;
        static void Say(string s) { _lines.Add(s); Debug.Log("[Kesar] " + s); }
        static void Check(string id, string what, bool ok, string detail) { if (!ok) _failed++; string s = $"{(ok ? "PASS" : "FAIL")} {id} {what} ({detail})"; _lines.Add(s); if (ok) Debug.Log("[Kesar] " + s); else Debug.LogError("[Kesar] " + s); }
        public static void Verify()
        {
            _lines.Clear(); _stack.Clear(); _failed = 0; EditorSceneManager.OpenScene(FPSKitKesar.MainScene, OpenSceneMode.Single); FPSKitPlayMode.SuspendStartScene(); _stack.Push(Run()); _t0 = EditorApplication.timeSinceStartup; EditorApplication.update += Tick;
        }
        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - _t0 > 3600) throw new Exception("longer than 60 minutes");
                while (_stack.Count > 0) { var top = _stack.Peek(); if (!top.MoveNext()) { _stack.Pop(); continue; } if (top.Current is IEnumerator inner) { _stack.Push(inner); continue; } return; }
            }
            catch (Exception e) { Check("KP-RUN", "ran to the end", false, e.ToString()); }
            EditorApplication.update -= Tick; Time.captureDeltaTime = 0f; KesarPeople.CountOverride = -1; Directory.CreateDirectory(FPSKitKesar.ReportDir); File.WriteAllLines(Path.Combine(FPSKitKesar.ReportDir, "kesar-places.txt"), _lines); EditorApplication.Exit(_failed == 0 ? 0 : 1);
        }

        /// <summary>Metres of route farther than 4 m, along the routes, from any place.</summary>
        static (float metres, List<int> links) Bare(KesarWalkGraph g, IEnumerable<(int link, float t)> places)
        {
            var on = new List<float>[g.links.Length]; foreach (var (l, t) in places) (on[l] ??= new List<float>()).Add(t); var far = Enumerable.Repeat(1e9f, g.nodes.Length).ToArray(); var open = new SortedSet<(float, int)>();
            void Set(int n, float d) { if (d < far[n]) { open.Remove((far[n], n)); far[n] = d; open.Add((d, n)); } }
            for (int l = 0; l < on.Length; l++) if (on[l] != null) { Set(g.links[l].a, on[l].Min()); Set(g.links[l].b, g.links[l].length - on[l].Max()); }
            while (open.Count > 0) { var (d, n) = open.Min; open.Remove(open.Min); foreach (int l in g.at[n]) Set(g.Other(l, n), d + g.links[l].length); }
            float bare = 0f; var which = new List<int>();
            for (int l = 0; l < on.Length; l++)
            {
                float len = g.links[l].length, here = 0f; int k = Mathf.Max(1, Mathf.CeilToInt(len / 0.25f));
                for (int i = 0; i < k; i++) { float t = (i + 0.5f) * len / k, d = Mathf.Min(far[g.links[l].a] + t, far[g.links[l].b] + len - t); if (on[l] != null) foreach (float q in on[l]) d = Mathf.Min(d, Mathf.Abs(q - t)); if (d > 4.05f) here += len / k; }
                bare += here; if (here > 0.3f) which.Add(l);
            }
            return (bare, which);
        }

        static IEnumerator Run()
        {
            while (!EditorApplication.isPlaying) { EditorApplication.EnterPlaymode(); yield return null; }
            Time.captureDeltaTime = 1f / 30f; for (int i = 0; i < 10; i++) yield return null;
            var m = UnityEngine.Object.FindAnyObjectByType<PlayerMotor>(); var s = WorldStreamer.Instance; var kp = KesarPeople.Instance; var g = kp.Graph; var atm = AtmosphericVisibility.Active; PlayerMotor.InputEnabled = false;
            IEnumerator Go(Vector3 t, float yaw) { m.Teleport(WorldStreamer.ToLocal(t) + Vector3.up * 0.1f, yaw); s.HoldHere(); double w0 = EditorApplication.timeSinceStartup; int f = 0; while ((f++ < 20 || s.Holding || s.tiles.Any(x => x.DistanceTo(WorldStreamer.ToTrue(m.transform.position)) <= s.loadRadius && !s.IsLoaded(x.scene))) && EditorApplication.timeSinceStartup - w0 < 240) yield return null; }
            string At(int l) { var p = g.Point(l, g.links[l].length / 2f, 0f); return $"({p.x:0}, {p.z:0})"; }

            // ---- the places along the routes, before and after
            kp.Places(true); var old = kp.AllPlaces.ToList(); var (bareOld, _) = Bare(g, old); int doorsOld = Enumerable.Range(0, g.doors.Length).Count(i => kp.DoorBlocked(i) == "no route within 8 m");
            float without = 0f; var had = new HashSet<int>(old.Select(p => p.link)); for (int l = 0; l < g.links.Length; l++) if (!had.Contains(l)) without += g.links[l].length;
            kp.Places(); var now = kp.AllPlaces.ToList(); var (bareNow, bareLinks) = Bare(g, now); int doorsNow = Enumerable.Range(0, g.doors.Length).Count(i => kp.DoorBlocked(i) == "no route within 8 m");
            float all = g.links.Sum(l => l.length), pts = 0f; int close = 0; foreach (var gr in now.GroupBy(p => p.link)) { var q = gr.Select(p => p.t).OrderBy(t => t).ToList(); for (int i = 1; i < q.Count; i++) if (q[i] - q[i - 1] < 3.9f) close++; }
            Check("KP-25", "Every street has places about every 4 m, measured across joined pieces, none bunched", bareNow < 1f && close == 0, $"{all:0} m of route; pieces with no place of their own before: {without:0} m; farther than 4 m from any place: {bareOld:0} m before, {bareNow:0} m now; places {old.Count} before, {now.Count} now (one every {all / now.Count:0.0} m); doors with no route to step out to: {doorsOld} before, {doorsNow} now of {g.doors.Length}{(bareLinks.Count > 0 ? "; still bare: " + string.Join(", ", bareLinks.Take(12).Select(At)) : "")}");

            // ---- on the ground, tile by tile: can somebody stand there, do the doors work
            GameSettings.QualityTier = 2; atm.enabled = false; atm.enabled = true; KesarPeople.CountOverride = 0; kp.Clear(); var bad = new List<(int link, string why)>(); var doorBad = new List<(int i, string why)>(); int tried = 0, doorsTried = 0, north = 0, northBad = 0; var doorSeen = new HashSet<int>(); var placeSeen = new HashSet<int>();
            bool North(int i) { var d = g.doors[i]; return d.z > 1110f && d.z < 1465f && Mathf.Abs(d.x + 4168f) < 9f; }
            foreach (var tile in s.tiles)
            {
                var mid = new Vector3(tile.min.x + tile.size / 2f, 0, tile.min.y + tile.size / 2f); yield return Go(g.nodes.OrderBy(n => new Vector2(n.x - mid.x, n.z - mid.z).sqrMagnitude).First(), 0f);
                for (int i = 0; i < now.Count; i++) { var p = g.Point(now[i].link, now[i].t, 0f); if (!tile.Contains(p) || !placeSeen.Add(i)) continue; tried++; var why = kp.PlaceBlocked(now[i].link, now[i].t); if (why != null) bad.Add((now[i].link, why)); }
                for (int i = 0; i < g.doors.Length; i++) { if (!tile.Contains(g.doors[i]) || !doorSeen.Add(i)) continue; doorsTried++; var why = kp.DoorBlocked(i); if (why != null) doorBad.Add((i, why)); if (North(i)) { north++; if (why != null) northBad++; } }
            }
            Say($"     on the ground: of {tried} places {bad.Count} have no room for anybody, about {bad.Count * 4} m: {string.Join("; ", bad.GroupBy(b => b.why).Select(b => $"{b.Key}: {b.Count()} at {string.Join(" ", b.Take(12).Select(x => At(x.link)))}"))}");
            Say($"     doors: {doorsTried - doorBad.Count} of {doorsTried} can be stepped out of; the others: {string.Join("; ", doorBad.GroupBy(b => b.why).Select(b => $"{b.Key} {b.Count()}"))}");
            Check("KP-26", "The northern bazaar's doors work: people can step out of them", north > 0 && northBad == 0, $"{north - northBad} of {north}{(northBad > 0 ? ": " + string.Join("; ", doorBad.Where(b => North(b.i)).GroupBy(b => b.why).Select(b => $"{b.Key} {b.Count()} at z {string.Join(" ", b.Take(8).Select(x => $"{g.doors[x.i].z:0}"))}")) : "")}");

            // ---- standing in the bazaar: 30 s with the street emptied first and no covered fill, then a look each way
            var spots = new[] { ("south", 1000f), ("middle, step 3's empty spot", 1115.75f), ("north", 1340f) }; var side = new Dictionary<(bool, int), List<int>>(); var on = new Dictionary<(bool, int), List<int>>();
            foreach (var (name, z) in spots)
            {
                int l = Enumerable.Range(0, g.links.Length).Where(i => g.links[i].bazaar).OrderBy(i => Mathf.Abs(g.Point(i, g.links[i].length / 2f, 0f).z - z)).First(); var at = g.Point(l, g.links[l].length / 2f, 0f); at.x = Mathf.Abs(at.x + 4168f) < 4f ? at.x : -4168f;
                foreach (int tier in new[] { 0, 1, 2 })
                {
                    GameSettings.QualityTier = tier; atm.enabled = false; atm.enabled = true; KesarPeople.CountOverride = 0; yield return Go(at, 0f); var res = new List<string>(); bool ok = true;
                    foreach (bool before in new[] { true, false })
                    {
                        kp.Places(before);
                        foreach (uint seed in Seeds)
                        {
                            KesarPeople.CountOverride = -1; kp.Clear(); UnityEngine.Random.InitState((int)seed); kp.Reseed(seed); m.Teleport(m.transform.position, 0f); for (int f = 0; f < 900; f++) yield return null;
                            int near = kp.Walkers.Count(w => g.links[w.link].bazaar && !w.entering && w.distance <= 60f), aside = kp.Walkers.Count(w => !g.links[w.link].bazaar); var seen = new int[2];
                            for (int k = 0; k < 2; k++) { m.Teleport(m.transform.position, k * 180f); for (int f = 0; f < 6; f++) yield return null; seen[k] = kp.Walkers.Count(w => kp.InView(w)); }
                            var key = (before, tier); if (!side.ContainsKey(key)) { side[key] = new List<int>(); on[key] = new List<int>(); } side[key].Add(aside); on[key].Add(near);
                            if (!before) { bool good = near >= OnBazaar[tier] && seen[0] >= InView[tier] && seen[1] >= InView[tier]; ok &= good; res.Add($"seed {seed}: {near} on it, in view north {seen[0]} south {seen[1]}{(good ? "" : " MISS")}"); } else if (seed == Seeds[0]) res.Add($"before the fix, seed {seed}: {near} on it, in view north {seen[0]} south {seen[1]}");
                        }
                    }
                    Check($"KP-24{"LMH"[tier]} {name}", $"{(GameSettings.Quality)tier}: after 30 s standing in the bazaar at least {OnBazaar[tier]} on it within 60 m, and at least {InView[tier]} in view each way", ok, string.Join("; ", res));
                }
            }
            foreach (int tier in new[] { 0, 1, 2 }) Say($"     {(GameSettings.Quality)tier}, people on side streets around the bazaar: {side[(true, tier)].Average():0.0} before, {side[(false, tier)].Average():0.0} after (at least {side[(true, tier)].Min()} and {side[(false, tier)].Min()}); on the bazaar within 60 m {on[(true, tier)].Average():0.0} and {on[(false, tier)].Average():0.0}, of {WorldSettings.People.count[tier]}");
        }
    }
}
#endif
