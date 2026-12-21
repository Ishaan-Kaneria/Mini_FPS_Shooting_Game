using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// FP1.4 step 2's pictures, in the built Kesar player on the Studio (<c>-kesarTour &lt;folder&gt; -kesarPeopleStage [view]</c>): each of the four
/// citizens stands on a Kesar street at one of the tour's views and is pictured from the front, side and back at eye height in full detail,
/// in each merged level, and from 25 m (as the tier shows it there, and through a long lens); then walks and runs past a camera that keeps
/// beside them (frames for a clip); then eight walkers stand in a row in colours from their seeds (NPC-002). people.json gives the
/// triangles and draws each body has at each distance on each tier, and what the frame counted with and without the body. Nothing of this
/// runs in a game.
/// </summary>
public static class KesarPeopleStage
{
    [Serializable] public class Row { public string body, tier; public float metres; public int level, triangles, draws; }
    [Serializable] public class Seen { public string picture; public int level; public long frameTriangles, frameTrianglesWithout; public int frameDraws, frameDrawsWithout; }
    [Serializable] public class Report { public string device, quality, view; public List<Row> table = new List<Row>(); public List<Seen> pictures = new List<Seen>(); public List<string> clips = new List<string>(); public int errors; }

    static float[] Distances => new[] { 2.6f, 5f, 8f, 10f, 12f, 15f, 20f, 25f, 30f, 50f, 100f, 180f };   // a table, made when asked: no static state (VerifyStatics)

    public static IEnumerator Run(KesarTour tour, string dir, string view)
    {
        var rep = new Report { device = SystemInfo.graphicsDeviceName, quality = QualityTiers.Current.ToString(), view = view };
        Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception) rep.errors++; };
        var spot = Array.Find(tour.spots, s => s.name == view) ?? tour.spots[0]; rep.view = spot.name;
        var motor = tour.player.GetComponent<PlayerMotor>(); var eye = tour.player.eye; var tools = tour.tools;
        motor.Teleport(WorldStreamer.ToLocal(spot.at) + Vector3.up * 0.05f, spot.yaw); WorldStreamer.Instance.HoldHere();
        float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 90f && WorldStreamer.Instance.Holding) yield return null;
        for (int f = 0; f < 40; f++) yield return null;
        // without all four prefabs the stage stops here and the tour quits, rather than failing halfway and waiting out its time limit
        foreach (var b in new[] { "MaleA", "MaleB", "FemaleA", "FemaleB" }) if (!Resources.Load<GameObject>("KesarPeople/" + b)) { Debug.LogError("[Kesar] no citizen prefab " + b + "; people stage stopped"); tour.HoldEye(null); File.WriteAllText(Path.Combine(dir, "people.json"), JsonUtility.ToJson(rep, true)); yield break; }
        KesarPeople.CountOverride = 0; if (KesarPeople.Instance) KesarPeople.Instance.Clear();   // the street's own walkers stay away from these pictures
        var people = WorldSettings.People; KesarCitizen.SetPalettes(people.shirts, people.trousers);
        int tier = QualityTiers.Current == GameSettings.Quality.Low ? 0 : QualityTiers.Current == GameSettings.Quality.Medium ? 1 : 2;
        var fwd = Quaternion.Euler(0, spot.yaw, 0) * Vector3.forward; var right = Vector3.Cross(Vector3.up, fwd);
        var at = Ground(WorldStreamer.ToLocal(spot.at) + fwd * 8f); string clips = Path.Combine(dir, "clips"); Directory.CreateDirectory(clips);

        IEnumerator Shoot(string name, KesarCitizen c, Vector3 from, Vector3 look, float fov)
        {
            tour.HoldEye(from, Quaternion.LookRotation(look - from), fov);
            for (int f = 0; f < 12; f++) yield return null;
            var seen = new Seen { picture = name + ".png", level = c ? c.Shown : -1 };
            if (c) { c.gameObject.SetActive(false); for (int f = 0; f < 4; f++) yield return null; seen.frameTrianglesWithout = tools.Triangles; seen.frameDrawsWithout = tools.DrawCalls; c.gameObject.SetActive(true); for (int f = 0; f < 6; f++) yield return null; }
            seen.frameTriangles = tools.Triangles; seen.frameDraws = tools.DrawCalls;
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png")); yield return null; yield return null; rep.pictures.Add(seen);
        }

        foreach (var b in new[] { "MaleA", "MaleB", "FemaleA", "FemaleB" })
        {
            var prefab = Resources.Load<GameObject>("KesarPeople/" + b); if (!prefab) { Debug.LogError("[Kesar] no citizen prefab " + b); continue; }
            var c = UnityEngine.Object.Instantiate(prefab).GetComponent<KesarCitizen>(); c.Dress(0, people.shirts.Length, people.trousers.Length);
            foreach (var d in Distances) for (int t = 0; t < 3; t++) { int l = KesarCitizen.LevelAt(d, t, true); if (l >= 0) rep.table.Add(new Row { body = b, tier = ((GameSettings.Quality)t).ToString(), metres = d, level = l, triangles = c.levels[l].triangles, draws = c.levels[l].draws }); else rep.table.Add(new Row { body = b, tier = ((GameSettings.Quality)t).ToString(), metres = d, level = -1 }); }
            var chest = Vector3.up * (c.height * 0.55f); var eyeH = Vector3.up * 1.6f;
            c.transform.position = at; c.animator.SetFloat(KesarCitizen.SpeedId, 0f);
            for (int l = 0; l < 4; l++)
            {
                c.Show(l);
                foreach (var (side, turn) in l == 0 ? new[] { ("front", 180f), ("side", 90f), ("back", 0f) } : new[] { ("front", 180f) })
                {
                    c.transform.rotation = Quaternion.Euler(0, spot.yaw + turn, 0);
                    yield return Shoot($"{b}_{(l == 0 ? "full" : "level" + l)}_{side}", c, at - fwd * 2.6f + eyeH, at + chest, 60f);
                }
            }
            c.transform.rotation = Quaternion.Euler(0, spot.yaw + 180f, 0); int far = KesarCitizen.LevelAt(25f, tier, false); c.Show(far < 0 ? 3 : far);
            yield return Shoot($"{b}_25m", c, at - fwd * 25f + eyeH, at + chest, 60f);
            yield return Shoot($"{b}_25m_lens", c, at - fwd * 25f + eyeH, at + chest, 5f);

            // walk and run past a camera that keeps beside them: frames at 24 a second (two seconds each)
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-kesarNoClips") < 0) foreach (var (gait, speed) in new[] { ("walk", 1.4f), ("run", 4.8f) })
            {
                c.Show(0); c.transform.rotation = Quaternion.LookRotation(fwd); var p = at - fwd * (speed * 1.2f); c.transform.position = Ground(p);
                c.animator.SetFloat(KesarCitizen.SpeedId, speed); for (int f = 0; f < 30; f++) yield return null;   // into its stride
                Time.captureDeltaTime = 1f / 24f; string folder = Path.Combine(clips, $"{b}_{gait}"); Directory.CreateDirectory(folder);
                for (int f = 0; f < 48; f++)
                {
                    p += fwd * speed / 24f; c.transform.position = Ground(p); var cam = c.transform.position + right * 4.2f + Vector3.up * 1.35f;
                    tour.HoldEye(cam, Quaternion.LookRotation(c.transform.position + chest - cam), 55f);
                    yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{f:000}.png"));
                }
                yield return null; Time.captureDeltaTime = 0f; c.animator.SetFloat(KesarCitizen.SpeedId, 0f); rep.clips.Add($"{b}_{gait}");
            }
            UnityEngine.Object.Destroy(c.gameObject); yield return null;
        }

        // eight walkers in a row, each in the colours its seed gives (two of each body)
        var row = new List<KesarCitizen>(); var bodies = new[] { "MaleA", "FemaleA", "MaleB", "FemaleB" };
        for (int i = 0; i < 8; i++)
        {
            var c = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("KesarPeople/" + bodies[i % 4])).GetComponent<KesarCitizen>();
            c.Dress((uint)(1000 + i * 7919), people.shirts.Length, people.trousers.Length); c.Show(1); c.transform.SetPositionAndRotation(Ground(at + right * ((i - 3.5f) * 0.9f)), Quaternion.Euler(0, spot.yaw + 180f, 0)); row.Add(c);
        }
        yield return Shoot("lineup_seeded", null, at - fwd * 6.5f + Vector3.up * 1.5f, at + Vector3.up * 0.9f, 60f);
        foreach (var c in row) UnityEngine.Object.Destroy(c.gameObject);
        tour.HoldEye(null); File.WriteAllText(Path.Combine(dir, "people.json"), JsonUtility.ToJson(rep, true));
        Debug.Log($"[Kesar] people stage done: {rep.pictures.Count} pictures, {rep.clips.Count} clips, {rep.errors} errors");
    }

    // ================================================================== FP1.4 step 3

    static readonly int Loco = Animator.StringToHash("Locomotion"), Cower = Animator.StringToHash("Cower");

    /// <summary>
    /// The merged levels in every pose (<c>-kesarPoseStage</c>): each body at levels 1 to 3, standing, walking, running, fleeing and cowering,
    /// frozen, pictured close from the front and from the front left. Run before and after the hidden skin is trimmed, for the comparison.
    /// </summary>
    public static IEnumerator Poses(KesarTour tour, string dir)
    {
        var rep = new Report { device = SystemInfo.graphicsDeviceName, quality = QualityTiers.Current.ToString(), view = "long_street" };
        Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception) rep.errors++; };
        KesarPeople.CountOverride = 0; if (KesarPeople.Instance) KesarPeople.Instance.Clear();
        var spot = Array.Find(tour.spots, s => s.name == "long_street") ?? tour.spots[0]; var motor = tour.player.GetComponent<PlayerMotor>(); var tools = tour.tools;
        motor.Teleport(WorldStreamer.ToLocal(spot.at) + Vector3.up * 0.05f, spot.yaw); WorldStreamer.Instance.HoldHere();
        float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 90f && WorldStreamer.Instance.Holding) yield return null; for (int f = 0; f < 40; f++) yield return null;
        var people = WorldSettings.People; KesarCitizen.SetPalettes(people.shirts, people.trousers);
        var fwd = Quaternion.Euler(0, spot.yaw, 0) * Vector3.forward; var at = Ground(WorldStreamer.ToLocal(spot.at) + fwd * 8f);
        // -kesarPart few: every level standing from both sides (the faces), and level 1 from the front left in the other poses (the shoulders)
        // -kesarPart cheapest: only the two men's level 3 (the women's is clean), standing from both sides and the other poses from the front left
        bool few = Array.IndexOf(Environment.GetCommandLineArgs(), "few") >= 0, cheapest = Array.IndexOf(Environment.GetCommandLineArgs(), "cheapest") >= 0;
        foreach (var b in new[] { "MaleA", "MaleB", "FemaleA", "FemaleB" })
        {
            var c = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("KesarPeople/" + b)).GetComponent<KesarCitizen>(); c.Dress(0, people.shirts.Length, people.trousers.Length);
            c.transform.SetPositionAndRotation(at, Quaternion.Euler(0, spot.yaw + 180f, 0)); var face = -fwd;
            for (int l = 1; l <= 3; l++)
            {
                c.Show(l);
                foreach (var (pose, speed, fear, phase) in new[] { ("idle", 0f, 0f, 0.3f), ("walk", 1.4f, 0f, 0.25f), ("run", 4.8f, 0f, 0.25f), ("flee", 6.0f, 1f, 0.6f), ("cower", 0f, 1f, 0.5f) })
                {
                    var an = c.animator; an.speed = 1f; an.SetFloat(KesarCitizen.SpeedId, speed); an.SetFloat(KesarCitizen.FearId, fear);
                    an.Play(pose == "cower" ? Cower : Loco, 0, phase); an.Update(0f); yield return null; an.Play(pose == "cower" ? Cower : Loco, 0, phase); an.Update(0f); an.speed = 0f;
                    foreach (var (view, turn) in new[] { ("front", 0f), ("left", 45f) })
                    {
                        if (cheapest && !(l == 3 && b[0] == 'M' && (pose == "idle" || view == "left"))) continue;
                        if (few && !(pose == "idle" || l == 1 && view == "left")) continue;
                        var d = Quaternion.Euler(0, turn, 0) * face; var from = at + d * 2.1f + Vector3.up * 1.45f;
                        tour.HoldEye(from, Quaternion.LookRotation(at + Vector3.up * 1.2f - from), 34f); for (int f = 0; f < 8; f++) yield return null;
                        ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{b}_L{l}_{pose}_{view}.png")); yield return null; yield return null; rep.pictures.Add(new Seen { picture = $"{b}_L{l}_{pose}_{view}.png", level = l, frameTriangles = tools.Triangles, frameDraws = tools.DrawCalls });
                    }
                }
            }
            UnityEngine.Object.Destroy(c.gameObject); yield return null;
        }
        tour.HoldEye(null); File.WriteAllText(Path.Combine(dir, "poses.json"), JsonUtility.ToJson(rep, true));
        Debug.Log($"[Kesar] pose stage done: {rep.pictures.Count} pictures, {rep.errors} errors");
    }

    [Serializable] public class Measured { public string place, quality, spread; public int people, shadowLevels, inView, full, merged, simple, cheapest, drawCalls, setPass; public long triangles, memoryMB; public float peopleMs, frameMs; }
    [Serializable] public class Grounded { public string place, link; public int frames; public float meanErrorM, maxErrorM, maxStepM, climbM, metres, toeLowM, toeMeanM, toeHighM, soleLowM, soleMeanM, soleHighM, sole95M; public int soleFrames; public string picture; }
    [Serializable] public class StreetReport { public string device, quality; public List<Measured> rows = new List<Measured>(); public List<Grounded> ground = new List<Grounded>(); public List<string> clips = new List<string>(); public List<string> notes = new List<string>(); public int errors; }

    /// <summary>
    /// Kesar with its walkers (<c>-kesarStreetStage</c>): in the bazaar, a residential street and at a zebra crossing, the same camera with 0,
    /// 4, 8, 16 people (and 24 on High): triangles, draws, memory and the walkers' own CPU time, after the walkers have had 30 seconds to spread
    /// (spawned out of view, as in play). The Medium bazaar with 16 is measured again with the two cheapest levels casting no shadow. Then the
    /// grounding pictures (a kerb, the steepest walked slope, a zebra crossing) with the height error at every frame, and on High a walking
    /// and a fleeing clip. street.json has it all.
    /// </summary>
    public static IEnumerator Streets(KesarTour tour, string dir)
    {
        var rep = new StreetReport { device = SystemInfo.graphicsDeviceName, quality = QualityTiers.Current.ToString() };
        Application.logMessageReceived += (m, s, t) => { if (t == LogType.Error || t == LogType.Exception) { rep.errors++; if (rep.notes.Count < 20) rep.notes.Add("error: " + m); } };
        var kp = KesarPeople.Instance; if (!kp || kp.Graph == null) { Debug.LogError("[Kesar] no walkers in this build; street stage stopped"); File.WriteAllText(Path.Combine(dir, "street.json"), JsonUtility.ToJson(rep, true)); yield break; }
        var g = kp.Graph; var motor = tour.player.GetComponent<PlayerMotor>(); var tools = tour.tools; var eyeCam = tour.player.eye; int tier = kp.Tier;
        tier = QualityTiers.Current == GameSettings.Quality.Low ? 0 : QualityTiers.Current == GameSettings.Quality.Medium ? 1 : 2;
        KesarPeople.CountOverride = 0; kp.Clear();
        var spots = new List<(string name, Vector3 at, float yaw)>();
        foreach (var n in new[] { ("bazaar", "bazaar"), ("residential", "long_street") }) { var s = Array.Find(tour.spots, x => x.name == n.Item2); if (s != null) spots.Add((n.Item1, s.at, s.yaw)); }
        // the zebra nearest the bazaar: standing on the pavement at one end, looking across
        int zebra = -1; float zd = float.MaxValue; var baz = spots.Count > 0 ? spots[0].at : g.nodes[0];
        for (int i = 0; i < g.links.Length; i++) if (g.links[i].kind == KesarWalkGraph.Zebra && g.links[i].length > 5f) { float d = (g.Point(i, g.links[i].length / 2, 0) - baz).sqrMagnitude; if (d < zd) { zd = d; zebra = i; } }
        if (zebra >= 0)
        {   // on the pavement beside the zebra's end, looking across the road along the crossing (not 4 m back along it: that stood in a wall)
            var dz = g.Dir(zebra); var perp = new Vector3(-dz.z, 0, dz.x); var end = g.nodes[g.links[zebra].a]; var mid = g.Point(zebra, g.links[zebra].length / 2, 0); bool found = false;
            foreach (var k in new[] { 4f, -4f, 6f, -6f, 2.5f, -2.5f })
            {
                var at = end + perp * k - dz * 0.8f; var local = WorldStreamer.ToLocal(at);
                if (UnityEngine.AI.NavMesh.SamplePosition(local, out var hit, 0.4f, UnityEngine.AI.NavMesh.AllAreas)) { var look = mid - at; look.y = 0; spots.Add(("crossing", WorldStreamer.ToTrue(hit.position), Quaternion.LookRotation(look).eulerAngles.y)); found = true; break; }
            }
            if (!found) spots.Add(("crossing", end - dz * 0.8f, Quaternion.LookRotation(dz).eulerAngles.y));
        }

        IEnumerator Stand(Vector3 trueAt, float yaw)
        {
            motor.Teleport(WorldStreamer.ToLocal(trueAt) + Vector3.up * 0.05f, yaw); WorldStreamer.Instance.HoldHere();
            float t0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t0 < 90f && WorldStreamer.Instance.Holding) yield return null; for (int f = 0; f < 30; f++) yield return null;
        }

        // the parts, run apart so that one can be run again alone: -kesarPart perf (the measurements, no pictures), -kesarPart pictures (one
        // picture a place with the tier's own count, the feet at a kerb, the clip walking into the bazaar); without it, everything
        var ca = Environment.GetCommandLineArgs(); int pa = Array.IndexOf(ca, "-kesarPart"); string part = pa >= 0 && pa + 1 < ca.Length ? ca[pa + 1] : "all"; bool perf = part == "perf", few = part == "pictures";

        // ---- walking into the bazaar from a side lane: does it look lived-in within ~10 s, with no covered fill to help (the street is
        // emptied first, then only the continuous ways of coming run: round corners, out of doors, out of the haze)
        if (spots.Count > 0 && !perf) yield return Arrive(tour.player.GetComponent<PlayerMotor>(), tour.player.eye, dir, rep, kp, g, spots[0].at, spots[0].yaw, few || tier == 1);

        var counts = few ? new[] { WorldSettings.People.count[tier] } : tier == 2 ? new[] { 0, 4, 8, 16, 24 } : new[] { 0, 4, 8, 16 };
        foreach (var (place, at, yaw) in spots)
        {
            yield return Stand(at, yaw);
            // "as they come": spawned out of view and given 30 s to walk in, as in play; "in view": the same count placed where this camera sees
            // them, 6-60 m off (the cost when the street is full in front of the player, the number the budget is about)
            var runs = new List<(int n, int shadows, bool seen)>(); foreach (var n in counts) runs.Add((n, -1, false)); if (!few) foreach (var n in counts) if (n > 0) runs.Add((n, -1, true));
            if (tier == 1 && place == "bazaar" && !few) { runs.Add((16, 2, false)); runs.Add((16, 2, true)); }
            foreach (var (n, shadows, seen) in runs)
            {
                kp.Clear(); UnityEngine.Random.InitState(1000 + n); kp.Reseed(4242u); KesarPeople.CountOverride = n; KesarPeople.ShadowLevelsOverride = shadows;
                Time.captureDeltaTime = 1f / 30f;
                if (seen) { InFront(kp, g, eyeCam, n); eyeCam.enabled = false; for (int f = 0; f < 15; f++) yield return null; eyeCam.enabled = true; }
                else { eyeCam.enabled = false; for (int f = 0; f < 900; f++) yield return null; eyeCam.enabled = true; }   // 30 s without drawing (the Studio's software renderer takes seconds a frame)
                var m = new Measured { place = place, quality = rep.quality, spread = seen ? "in view" : "as they come", people = kp.Walkers.Count, shadowLevels = shadows < 0 ? 4 : shadows }; int k = 0; long tri = 0, mem = 0; int draws = 0, sp = 0; float ms = 0f, fms = 0f;
                for (int s = 0; s < 4; s++)
                {
                    eyeCam.enabled = false; for (int f = 0; f < (seen ? 8 : 28); f++) yield return null; eyeCam.enabled = true; yield return null; yield return null;   // walking between the frames measured, drawn only around them
                    float r0 = Time.realtimeSinceStartup; yield return null; fms += (Time.realtimeSinceStartup - r0) * 1000f;
                    tri += tools.Triangles; draws += tools.DrawCalls; sp += tools.SetPass; mem += tools.MemoryMB; ms += kp.UpdateMsMean; k++;
                    foreach (var w in kp.Walkers) { if (kp.InView(w)) m.inView++; switch (w.body.Shown) { case 0: m.full++; break; case 1: m.merged++; break; case 2: m.simple++; break; case 3: m.cheapest++; break; } }
                }
                m.triangles = tri / k; m.drawCalls = draws / k; m.setPass = sp / k; m.memoryMB = mem / k; m.peopleMs = ms / k; m.frameMs = fms / k; m.inView /= k; m.full /= k; m.merged /= k; m.simple /= k; m.cheapest /= k;
                rep.rows.Add(m); Debug.Log($"[Kesar] {place} {rep.quality} {n} people {m.spread} (shadow levels {m.shadowLevels}): {m.triangles} triangles, {m.drawCalls} draws, {m.memoryMB} MB, walkers {m.peopleMs:0.00} ms, {m.inView} in view");
                if (!perf && shadows < 0 && (n == counts[counts.Length - 1] || n == 16)) { ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{place}_{n}{(seen ? "_inview" : "")}.png")); yield return null; yield return null; }
            }
            KesarPeople.ShadowLevelsOverride = -1; Time.captureDeltaTime = 0f;
        }
        KesarPeople.CountOverride = 0; kp.Clear();

        // ---- grounding: a walker held on its route, a low camera beside its feet
        int Kerb()
        {
            int best = -1; float drop = 0.08f; var near = spots.Count > 0 ? spots[0].at : g.nodes[0];
            for (int i = 0; i < g.links.Length; i++)
            {
                var l = g.links[i]; if (l.kind != KesarWalkGraph.Footway || l.length < 8f) continue; var mid = g.Point(i, l.length / 2, 0); if ((mid - near).sqrMagnitude > 120f * 120f) continue;
                g.Band(i, l.length / 2, out float lo, out float hi); var dl = g.Dir(i); var side = new Vector3(-dl.z, 0, dl.x);
                foreach (var edge in new[] { lo - 0.8f, hi + 0.8f })
                {
                    var p = WorldStreamer.ToLocal(g.Point(i, l.length / 2, edge)); var q = WorldStreamer.ToLocal(g.Point(i, l.length / 2, (lo + hi) / 2));
                    if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hp, 5f) && Physics.Raycast(q + Vector3.up * 2f, Vector3.down, out var hq, 5f) && hq.point.y - hp.point.y > drop) { drop = hq.point.y - hp.point.y; best = i; }
                }
            }
            return best;
        }
        int Slope()
        {
            int best = -1; float grade = 0f; var near = spots.Count > 0 ? spots[0].at : g.nodes[0];
            for (int i = 0; i < g.links.Length; i++) { var l = g.links[i]; if (l.kind == KesarWalkGraph.Zebra || l.length < 10f) continue; if ((g.nodes[l.a] - near).sqrMagnitude > 250f * 250f) continue; float gr = Mathf.Abs(g.nodes[l.b].y - g.nodes[l.a].y) / l.length; if (gr > grade) { grade = gr; best = i; } }
            return best;
        }
        foreach (var (what, link) in new[] { ("kerb", Kerb()), ("slope", Slope()), ("crossing", zebra) })
        {
            if (perf || few && what != "kerb") continue;
            if (link < 0) { rep.notes.Add("no " + what + " found for the grounding pictures"); continue; }
            var l = g.links[link]; var dl = g.Dir(link); g.Band(link, 1f, out float lo, out float hi);
            float side = what == "kerb" ? (Mathf.Abs(lo) > Mathf.Abs(hi) ? lo + 0.05f : hi - 0.05f) : (lo + hi) / 2f;
            float startT = what == "crossing" ? 0f : 1f; var startTrue = g.Point(link, startT, side);
            yield return Stand(startTrue - dl * 6f + new Vector3(-dl.z, 0, dl.x) * 3f, Quaternion.LookRotation(dl).eulerAngles.y);
            KesarPeople.Walker w;
            w = kp.Place(0, link, startT, 1, side);   // a zebra's ends are its dropped kerbs: walked from one pavement over to the other
            var gr = new Grounded { place = what, link = $"{(l.kind == 0 ? "footway" : l.kind == 1 ? "zebra" : "lane")} {l.length:0.0} m, rise {g.nodes[l.b].y - g.nodes[l.a].y:0.00} m" };
            int toeN = 0; float toeSum = 0f; gr.toeLowM = float.MaxValue; gr.toeHighM = float.MinValue; var soles = new List<float>();
            float prevY = w.y, err = 0f, start = w.local.y; Time.captureDeltaTime = 1f / 30f; int shot = 0; eyeCam.enabled = false;
            for (int f = 0; f < 150; f++)
            {
                yield return null; var p = w.local; float e = float.NaN;
                if (Physics.Raycast(p + Vector3.up * 0.5f, Vector3.down, out var h, 1.5f, ~0, QueryTriggerInteraction.Ignore) && !h.collider.GetComponentInParent<KesarCitizen>()) e = p.y - h.point.y;
                if (!float.IsNaN(e)) { gr.frames++; err += Mathf.Abs(e); gr.maxErrorM = Mathf.Max(gr.maxErrorM, Mathf.Abs(e)); }
                gr.maxStepM = Mathf.Max(gr.maxStepM, Mathf.Abs(w.y - prevY)); prevY = w.y; gr.metres += w.speed / 30f;
                {   // the lower toe over the surface right under it: a planted foot stands a few cm up (the toe joint), sinking goes under 0, floating well over
                    float low = float.MaxValue; foreach (var bone in new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
                    {
                        var tb = w.body.animator.GetBoneTransform(bone) ?? w.body.animator.GetBoneTransform(bone == HumanBodyBones.LeftToes ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot); if (!tb) continue;
                        foreach (var th in Physics.RaycastAll(tb.position + Vector3.up * 0.4f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance)) { if (th.collider.GetComponentInParent<KesarCitizen>()) continue; low = Mathf.Min(low, tb.position.y - th.point.y); break; }
                    }
                    if (low < float.MaxValue) { toeN++; toeSum += low; gr.toeLowM = Mathf.Min(gr.toeLowM, low); gr.toeHighM = Mathf.Max(gr.toeHighM, low); }
                }
                if (w.body.footIK && !float.IsNaN(w.body.soleError)) soles.Add(w.body.soleError);   // the planted sole over the surface under it (feet on IK)
                if (f % 50 == 25)
                {
                    var right = Quaternion.Euler(0, w.yaw + 90f, 0) * Vector3.forward; var cam = p + right * 2.4f + Vector3.up * 0.55f; eyeCam.enabled = true; tour.HoldEye(cam, Quaternion.LookRotation(p + Vector3.up * 0.35f - cam), 40f);
                    yield return null; yield return null; string name = $"ground_{what}_{shot++}.png"; ScreenCapture.CaptureScreenshot(Path.Combine(dir, name)); gr.picture += name + " "; yield return null; tour.HoldEye(null); eyeCam.enabled = false;
                }
            }
            eyeCam.enabled = true; gr.meanErrorM = gr.frames > 0 ? err / gr.frames : -1f; gr.toeMeanM = toeN > 0 ? toeSum / toeN : -1f; gr.climbM = w.local.y - start; gr.soleFrames = soles.Count; if (soles.Count > 0) { gr.soleLowM = soles.Min(); gr.soleHighM = soles.Max(); gr.soleMeanM = soles.Average(); var ab = soles.Select(Mathf.Abs).OrderBy(x => x).ToList(); gr.sole95M = ab[(int)(ab.Count * 0.95f)]; } rep.ground.Add(gr); kp.Clear(); Time.captureDeltaTime = 0f;
            Debug.Log($"[Kesar] grounding at a {what}: {gr.frames} frames, mean {gr.meanErrorM * 1000:0} mm, worst {gr.maxErrorM * 1000:0} mm, largest step a frame {gr.maxStepM * 1000:0} mm, {gr.metres:0.0} m walked; lower toe over the surface {gr.toeLowM * 1000:0} to {gr.toeHighM * 1000:0} mm, mean {gr.toeMeanM * 1000:0} mm; planted sole over the surface (feet on IK, {gr.soleFrames} frames) {gr.soleLowM * 1000:0.0} to {gr.soleHighM * 1000:0.0} mm, mean {gr.soleMeanM * 1000:0.0} mm, 19 of 20 within {gr.sole95M * 1000:0.0} mm");
        }

        // ---- the clips (High): the bazaar walking, then gunfire in plain view
        if (tier == 2 && part == "all" && Array.IndexOf(ca, "-kesarNoClips") < 0 && spots.Count > 0)
        {
            yield return Stand(spots[0].at, spots[0].yaw); kp.Clear(); UnityEngine.Random.InitState(77); kp.Reseed(777u); KesarPeople.CountOverride = WorldSettings.People.count[tier];
            eyeCam.enabled = false; Time.captureDeltaTime = 1f / 30f; for (int f = 0; f < 1200; f++) yield return null; eyeCam.enabled = true;
            foreach (var clip in new[] { "bazaar_walk", "bazaar_gunfire" })
            {
                string folder = Path.Combine(dir, "clips", clip); Directory.CreateDirectory(folder); Time.captureDeltaTime = 1f / 24f;
                for (int f = 0; f < 120; f++)
                {
                    if (clip == "bazaar_gunfire" && f == 12) { var e = eyeCam.transform; NoiseSystem.Emit(e.position + e.forward * 14f, 150f, NoiseKind.Gunfire, null); }
                    yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{f:000}.png"));
                }
                yield return null; rep.clips.Add(clip);
            }
            rep.notes.Add($"gunfire clip: {kp.Frightened} walkers saw it and ran"); Time.captureDeltaTime = 0f; KesarPeople.CountOverride = 0; kp.Clear();
        }
        File.WriteAllText(Path.Combine(dir, "street.json"), JsonUtility.ToJson(rep, true));
        Debug.Log($"[Kesar] street stage done: {rep.rows.Count} measurements, {rep.ground.Count} grounding runs, {rep.clips.Count} clips, {rep.errors} errors");
    }

    /// <summary>What the arrival saw: people in view 5, 10 and 15 s after reaching the bazaar from the side lane, and how many of them within 40 m
    /// at 10 s (-1: not reached).</summary>
    public class Arrival { public int at5 = -1, at10 = -1, at15 = -1, near10 = -1, bazaar10 = -1, of; public bool found; public string note = ""; }

    /// <summary>The bazaar from a side lane (his test: lived-in within about 10 s of walking in). With no folder it takes no pictures (the walker check).</summary>
    public static IEnumerator Arrive(PlayerMotor motor, Camera eyeCam, string dir, StreetReport rep, KesarPeople kp, KesarWalkGraph g, Vector3 bazaarTrue, float bazaarYaw, bool clip, Arrival result = null, uint seed = 1101u)
    {
        result ??= new Arrival(); if (dir == null) clip = false;
        var fwd = Quaternion.Euler(0, bazaarYaw, 0) * Vector3.forward;
        motor.Teleport(WorldStreamer.ToLocal(bazaarTrue) + Vector3.up * 0.05f, bazaarYaw); WorldStreamer.Instance.HoldHere();
        float w0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - w0 < 90f && WorldStreamer.Instance.Holding) yield return null; for (int f = 0; f < 20; f++) yield return null;
        // the side street and the bazaar, from the road data (FP1.4 step 3: picked by the camera's heading, the "lane" was a main road and the
        // walk turned along it, away from the bazaar). A junction within 80 m of the bazaar place where a bazaar route (pedestrian priority)
        // meets a side route of at least 12 m; the start is 12 m out along the side route, out of sight of the bazaar; the walk goes to the
        // junction and then 14 m along the bazaar's routes, as straight as they go.
        List<Vector3> Along(int node, int link, float metres, bool bazaarRun = true)
        {
            var pts = new List<Vector3>(); int n = node, c = link; float left = metres; var heading = Vector3.zero;
            for (int guard = 0; guard < 40 && c >= 0 && left > 0f; guard++)
            {
                var L = g.links[c]; bool fromA = L.a == n; int other = fromA ? L.b : L.a; heading = fromA ? g.Dir(c) : -g.Dir(c);
                if (L.length >= left) { float tt = fromA ? left : L.length - left; g.Band(c, tt, out float blo, out float bhi); pts.Add(g.Point(c, tt, bhi >= blo ? (blo + bhi) / 2f : 0f)); left = 0f; break; }
                pts.Add(g.nodes[other]); left -= L.length; n = other; int next = -1; float bd = 0.5f;
                foreach (var k in g.at[n]) { if (k == c || g.links[k].bazaar != bazaarRun || g.links[k].kind == KesarWalkGraph.Zebra) continue; var dk = g.links[k].a == n ? g.Dir(k) : -g.Dir(k); float dot = Vector3.Dot(dk, heading); if (dot > bd) { bd = dot; next = k; } }
                c = next;
            }
            return pts;
        }
        int bestLink = -1, bestNode = -1; float bestD = float.MaxValue; List<Vector3> inside = null; Vector3 startPick = default; int meets = 0, shortSide = 0, closedAhead = 0, inSight = 0;
        for (int node = 0; node < g.nodes.Length; node++)
        {
            float dn = (g.nodes[node] - bazaarTrue).magnitude; if (dn > 150f || dn >= bestD || g.at[node] == null) continue;
            foreach (var side in g.at[node])
            {
                var sl = g.links[side]; if (sl.bazaar || sl.kind == KesarWalkGraph.Zebra) continue; if (!g.at[node].Any(k => g.links[k].bazaar)) continue; meets++;
                var back = Along(node, side, 12f, false); if (back.Count == 0 || (back[back.Count - 1] - g.nodes[node]).magnitude < 9f) { shortSide++; continue; } var start = back[back.Count - 1];
                foreach (var bz in g.at[node])
                {
                    if (!g.links[bz].bazaar) continue; var run = Along(node, bz, 14f); if (run.Count == 0) continue; var end = run[run.Count - 1];
                    if ((end - g.nodes[node]).magnitude < 10f) { closedAhead++; continue; }   // the bazaar must open out ahead
                    var seenFrom = WorldStreamer.ToLocal(Vector3.Lerp(g.nodes[node], end, 0.5f)) + Vector3.up * 1.6f;
                    if (!Physics.Linecast(seenFrom, WorldStreamer.ToLocal(start) + Vector3.up * 1.6f, ~0, QueryTriggerInteraction.Ignore)) { inSight++; continue; }   // the start is out of the bazaar's sight
                    bestD = dn; bestLink = side; bestNode = node; inside = run; startPick = start; break;
                }
                if (bestNode == node) break;
            }
        }
        if (bestLink < 0) { rep.notes.Add($"arrival: no side street found joining a bazaar street within 150 m of the bazaar place (meetings {meets}: side under 9 m straight {shortSide}, bazaar closed ahead {closedAhead}, start in the bazaar's sight {inSight})"); result.note = rep.notes[rep.notes.Count - 1]; yield break; }
        result.found = true;
        var ln = g.links[bestLink]; var junction = g.nodes[bestNode]; var startTrue = startPick; var awayDir = startTrue - junction; awayDir.y = 0; awayDir.Normalize();
        var inTrue = inside[inside.Count - 1]; fwd = inTrue - (inside.Count > 1 ? inside[inside.Count - 2] : junction); fwd.y = 0; fwd.Normalize();
        kp.Clear(); KesarPeople.CountOverride = -1; int fills0 = kp.Fills;
        motor.Teleport(WorldStreamer.ToLocal(startTrue) + Vector3.up * 0.05f, Quaternion.LookRotation(-awayDir).eulerAngles.y); WorldStreamer.Instance.HoldHere();
        w0 = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - w0 < 90f && (WorldStreamer.Instance.Holding || kp.Fills == fills0)) yield return null; yield return null; yield return null;
        kp.Clear(); UnityEngine.Random.InitState((int)seed); kp.Reseed(seed);   // the arrival fill is not what is being tested: the street starts empty, from this run's own seed
        Time.captureDeltaTime = 1f / 24f; eyeCam.enabled = false; for (int f = 0; f < 20 * 24; f++) yield return null;   // 20 s standing in the lane while people come
        string folder = dir != null ? Path.Combine(dir, "clips", "bazaar_arrive") : null; if (clip) Directory.CreateDirectory(folder);
        var path = new List<Vector3> { startTrue, junction }; path.AddRange(inside); var pathArr = path.ToArray(); int leg = 0, frame = 0, shot = 0; var pos = startTrue; float entered = -1f, t = 0f; var seen = new List<string>();
        while (t < 30f)
        {
            if (leg < pathArr.Length - 1) { var to = pathArr[leg + 1]; pos = Vector3.MoveTowards(pos, to, 1.4f / 24f); if ((pos - to).sqrMagnitude < 0.01f) { leg++; if (leg == 1) entered = t; } }
            var look = leg < pathArr.Length - 1 ? pathArr[leg + 1] - pos : fwd; look.y = 0; if (look.sqrMagnitude < 1e-4f) look = fwd;
            var local = Ground(WorldStreamer.ToLocal(pos)); motor.Teleport(local + Vector3.up * 0.02f, Quaternion.LookRotation(look).eulerAngles.y);
            bool record = clip && frame % 2 == 0; bool count = entered >= 0f && (Mathf.Abs(t - entered - 5f) < 0.02f || Mathf.Abs(t - entered - 10f) < 0.02f || Mathf.Abs(t - entered - 15f) < 0.02f);
            eyeCam.enabled = record || count; yield return null; frame++; t += 1f / 24f;
            if (record) ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{shot++:000}.png"));
            if (count)
            {
                int inView = 0, near = 0; foreach (var w in kp.Walkers) if (kp.InView(w)) { inView++; if (w.distance < 40f) near++; }
                seen.Add($"{t - entered:0} s in: {inView} in view ({near} within 40 m) of {kp.Walkers.Count}"); float at = t - entered; result.of = kp.Walkers.Count;
                if (at < 7.5f) result.at5 = inView; else if (at < 12.5f) { result.at10 = inView; result.near10 = near; result.bazaar10 = kp.Walkers.Count(w => g.links[w.link].bazaar && !w.entering && w.distance <= 60f); seen.Add($"on the bazaar within 60 m, both ways: {result.bazaar10}"); } else result.at15 = inView;
                if (at >= 7.5f && at < 12.5f)
                {   // a top-down snapshot for the report (true coordinates): the player, the people, the routes within 80 m
                    var e = WorldStreamer.ToTrue(eyeCam.transform.position); var sb = new System.Text.StringBuilder(); var f3 = eyeCam.transform.forward;
                    sb.Append($"{{\"eye\":[{e.x:F1},{e.z:F1}],\"fwd\":[{f3.x:F2},{f3.z:F2}],\"people\":[");
                    sb.Append(string.Join(",", kp.Walkers.Select(x => { var q = WorldStreamer.ToTrue(x.local); return $"[{q.x:F1},{q.z:F1},{(kp.InView(x) ? 2 : kp.InFrustum(x) ? 1 : 0)},{(g.links[x.link].bazaar ? 1 : 0)}]"; })));
                    sb.Append("],\"links\":["); bool first = true;
                    for (int li = 0; li < g.links.Length; li++) { var la = g.nodes[g.links[li].a]; var lb = g.nodes[g.links[li].b]; if ((la - e).sqrMagnitude > 6400f && (lb - e).sqrMagnitude > 6400f) continue; if (!first) sb.Append(","); first = false; sb.Append($"[{la.x:F1},{la.z:F1},{lb.x:F1},{lb.z:F1},{g.links[li].kind},{(g.links[li].bazaar ? 1 : 0)}]"); }
                    sb.Append("]}"); try { Directory.CreateDirectory("Build/Kesar/step3"); File.WriteAllText($"Build/Kesar/step3/arrival-{kp.Tier}-{seed}.json", sb.ToString()); } catch (Exception) { }
                }
                if (at >= 7.5f && at < 12.5f) seen.Add("distances at 10 s: " + string.Join(" ", kp.Walkers.OrderBy(x => x.distance).Select(x => $"{x.distance:0}{x.origin.ToString()[0]}{(x.entering ? "e" : "")}{(g.links[x.link].bazaar ? "B" : "")}{(kp.InFrustum(x) ? (kp.InView(x) ? "v" : "h") : "")}")) + $" (B on a bazaar street, v seen, h in the view cone but hidden; the player at {WorldStreamer.ToTrue(eyeCam.transform.position):F0}, facing {eyeCam.transform.forward:F1}, on a bazaar link near: {Enumerable.Range(0, g.links.Length).Where(i => g.links[i].bazaar).Any(i => (WorldStreamer.ToLocal(g.Point(i, g.links[i].length / 2f, 0f)) - eyeCam.transform.position).sqrMagnitude < 100f)})" + $"; near places turned down (too near, crowded, no ground, off navmesh, no room, in view; taken): {string.Join(" ", kp.NearRejects)}; spawned {kp.Spawned}, recycled {kp.Recycled}");
                if (dir != null && Mathf.Abs(t - entered - 10f) < 0.05f) { yield return null; ScreenCapture.CaptureScreenshot(Path.Combine(dir, "bazaar_arrive_10s.png")); yield return null; }
            }
        }
        eyeCam.enabled = true; Time.captureDeltaTime = 0f; if (clip) rep.clips.Add("bazaar_arrive");
        rep.notes.Add($"arrival from a side street ({ln.length:0} m route, {(ln.kind == 0 ? "pavement" : "lane")}; the junction with the bazaar {bestD:0} m from the bazaar place; then {(inTrue - junction).magnitude:0} m into the bazaar; the street emptied, 20 s of coming people while standing in the lane): {string.Join("; ", seen)}; made way near the player {kp.MadeWay}; so far round corners {kp.FromCorner}, out of doors {kp.FromDoor}, out of the haze {kp.FromHaze}");
        Debug.Log("[Kesar] " + rep.notes[rep.notes.Count - 1]); result.note = rep.notes[rep.notes.Count - 1];
        KesarPeople.CountOverride = 0; kp.Clear();
    }

    /// <summary>Places n walkers where the camera sees them, 6 to 60 m off, at least 3 m apart, each walking its own way (a fixed seed).</summary>
    static void InFront(KesarPeople kp, KesarWalkGraph g, Camera cam, int n)
    {
        var planes = GeometryUtility.CalculateFrustumPlanes(cam); var eye = cam.transform.position; var cands = new List<(int link, float t, float side, Vector3 at)>();
        for (int l = 0; l < g.links.Length; l++)
        {
            var ln = g.links[l]; if ((WorldStreamer.ToLocal(g.nodes[ln.a]) - eye).sqrMagnitude > 140f * 140f && (WorldStreamer.ToLocal(g.nodes[ln.b]) - eye).sqrMagnitude > 140f * 140f) continue;
            for (float t = 1f; t < ln.length - 0.5f; t += 3f)
            {
                g.Band(l, t, out float lo, out float hi); if (hi < lo) continue; float side = (lo + hi) / 2f; var at = WorldStreamer.ToLocal(g.Point(l, t, side)); float d = Vector3.Distance(eye, at);
                if (d < 6f || d > 60f || !GeometryUtility.TestPlanesAABB(planes, new Bounds(at + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f)))) continue;
                if (Physics.Linecast(eye, at + Vector3.up * 1.5f, ~0, QueryTriggerInteraction.Ignore)) continue;
                cands.Add((l, t, side, at));
            }
        }
        var rnd = new System.Random(90 + n); cands = cands.OrderBy(_ => rnd.Next()).ToList(); var taken = new List<Vector3>(); int i = 0;
        foreach (var c in cands) { if (taken.Count >= n) break; if (taken.Any(x => (x - c.at).sqrMagnitude < 9f)) continue; taken.Add(c.at); kp.Place(i % 4, c.link, c.t, rnd.Next(2) == 0 ? 1 : -1, c.side, false); i++; }
    }

    static Vector3 Ground(Vector3 p)
    {
        // the highest surface up to a step above the height asked for: a raised pavement's top, not the land collider under it (the
        // step 2 line-up took the hit nearest the road's height and so stood people inside the pavement); an awning above is still not the street
        var hits = Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore); float best = float.NaN;
        foreach (var h in hits) if (!h.collider.GetComponentInParent<KesarCitizen>() && !h.collider.GetComponentInParent<PlayerMotor>() && h.point.y <= p.y + 0.5f && (float.IsNaN(best) || h.point.y > best)) best = h.point.y;
        return float.IsNaN(best) ? p : new Vector3(p.x, best, p.z);
    }
}
