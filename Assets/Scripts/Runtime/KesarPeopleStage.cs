using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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

    static readonly float[] Distances = { 2.6f, 5f, 8f, 10f, 12f, 15f, 20f, 25f, 30f, 50f, 100f, 180f };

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

    static Vector3 Ground(Vector3 p)
    {
        // the surface nearest the height asked for (an awning or a balcony above is not the street)
        var hits = Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore); float best = float.NaN;
        foreach (var h in hits) if (!h.collider.GetComponentInParent<KesarCitizen>() && !h.collider.GetComponentInParent<PlayerMotor>() && (float.IsNaN(best) || Mathf.Abs(h.point.y - p.y) < Mathf.Abs(best - p.y))) best = h.point.y;
        return float.IsNaN(best) ? p : new Vector3(p.x, best, p.z);
    }
}
