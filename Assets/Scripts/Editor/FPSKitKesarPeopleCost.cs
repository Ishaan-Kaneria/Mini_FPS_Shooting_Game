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
    /// What the passers-by cost the processor (<c>FPSKitBatch.MeasureKesarPeopleCost</c>): High, the bazaar, 4, 8, 16 and 24 people with fixed
    /// seeds, the player walking up and down the street among them; the walkers' own time a frame, mean and 95th of 100. It uses only what the
    /// walkers had before they became solid (FP1.4b), so the same measurement runs on the code before and after. Report
    /// Build/Kesar/kesar-people-cost.txt.
    /// </summary>
    public static class FPSKitKesarPeopleCost
    {
        static IEnumerator _run; static readonly List<string> _lines = new List<string>(); static double _t0; static bool _failed;
        public static void Measure()
        {
            _lines.Clear(); _failed = false; EditorSceneManager.OpenScene(FPSKitKesar.MainScene, OpenSceneMode.Single); FPSKitPlayMode.SuspendStartScene(); _run = Run(); _t0 = EditorApplication.timeSinceStartup; EditorApplication.update += Tick;
        }
        static void Tick()
        {
            try { if (EditorApplication.timeSinceStartup - _t0 > 1200) throw new Exception("longer than 20 minutes"); if (_run.MoveNext()) return; } catch (Exception e) { _failed = true; _lines.Add("FAIL " + e); Debug.LogError("[Kesar] " + e); }
            EditorApplication.update -= Tick; Time.captureDeltaTime = 0f; KesarPeople.CountOverride = -1; Directory.CreateDirectory(FPSKitKesar.ReportDir); File.WriteAllLines(Path.Combine(FPSKitKesar.ReportDir, "kesar-people-cost.txt"), _lines); EditorApplication.Exit(_failed ? 1 : 0);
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
    }
}
#endif
