#if UNITY_EDITOR
using System;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>Ishaan 2026-12-25 (Codex's review of a002b79a): the car-contact classification (<see cref="KesarCarBrain.Touch"/>, the
    /// production class itself) fed exact motion. Each case is one the first version got wrong or could: a faster walker into a moving car,
    /// a stopped car already touching someone that then creeps into them below 0.05 m/s, penetration growing through one long touch; and
    /// the ones that must stay apart from a strike. Proves the classification only: Unity physics, the measure's geometry and the people's
    /// real motion are proved by the Studio drives (KS-DRIVE-CONTACT).</summary>
    [QuickTestGroup("contact")]
    public static class KesarContactQuickTests
    {
        /// <summary>Codex's gap B (Ishaan 2026-12-25): the half-second smoothing must not hide a brief real impact, nor turn rocking into
        /// one; each case at 15, 30 and 60 fps, which must agree. carIn(t) is the car's speed into the person, theyIn(t) theirs (m/s).</summary>
        static void Smoothing(QuickTestKit.Case report)
        {
            var cases = new (string id, string what, float secs, Func<float, float> carIn, Func<float, float> theyIn, string want)[]
            {
                ("KCS-01", "a short hit: 3 m/s into them for 0.13 s, then the touch ends", 0.134f, t => 3f, t => 0f, "car into them"),
                ("KCS-02", "sudden acceleration from rest to 4 m/s in 0.2 s into them", 0.4f, t => Mathf.Min(4f, t * 20f), t => 0f, "car into them"),
                ("KCS-03", "slow sustained pressure, 0.005 m/s for 5 s", 5f, t => 0.005f, t => 0f, "car into them"),
                ("KCS-04", "parked, rocking +-0.05 m/s at 1.5 Hz for 10 s", 10f, t => 0.05f * Mathf.Sin(t * 2f * Mathf.PI * 1.5f), t => 0f, "resting"),
                ("KCS-05", "parked, rocking hard +-0.12 m/s at 2 Hz for 10 s (a door slammed, a heavy step)", 10f, t => 0.12f * Mathf.Sin(t * 2f * Mathf.PI * 2f), t => 0f, "resting"),
                ("KCS-06", "a walker at 1.4 m/s into a parked car for 0.3 s", 0.3f, t => 0f, t => 1.4f, "walked into the car"),
                ("KCS-07", "a car at walking pace (1.2 m/s) into someone walking towards it (1.4 m/s), 0.2 s", 0.2f, t => 1.2f, t => 1.4f, "mutual closing"),
                ("KCS-08", "a car pulling away at 2 m/s from someone touching it", 1f, t => -2f, t => 0f, "resting"),
            };
            foreach (var c in cases)
            {
                string kinds = ""; bool same = true, right = true; string first = null;
                foreach (int fps in new[] { 15, 30, 60 })
                {
                    var t = new KesarCarBrain.Touch(); float dt = 1f / fps; int n = Mathf.Max(1, Mathf.CeilToInt(c.secs / dt - 1e-4f));
                    for (int i = 0; i < n; i++) { float time = i * dt; t.Step(c.carIn(time), c.theyIn(time) * dt, dt); }
                    kinds += $"{fps} fps: {t.Kind} ({t.carPush * 100f:0.00} cm); "; if (first == null) first = t.Kind; else if (t.Kind != first) same = false; if (t.Kind != c.want) right = false;
                }
                report(c.id, c.what, same && right, kinds + $"wanted {c.want} at every rate");
            }
        }

        public static void Tests(QuickTestKit.Case report)
        {
            Smoothing(report);
            // KCV: the swept reversing path (the 2026-12-25 reversing failures; the flank rule that blocked the deadlock case is gone)
            float hw = 0.9f, hl = 2.3f, dc = 3.5f;
            bool Clear(Vector3 at, Vector3 vel, float back) => KesarCarBrain.ReverseSweepClear(at, vel, hw, hl, back, dc);
            report("KCV-01", "bazaar-s 30 fps: someone crossing behind at 1.3 m/s from 1.5 m to the side, 1.2 m behind the bumper, car backing at 3.1 m/s: not clear", !Clear(new Vector3(1.5f, 0f, -hl - 1.2f), new Vector3(-1.3f, 0f, 0f), 3.1f), "stops");
            report("KCV-02", "someone standing 1.4 m from the centre line beside the body (0.5 m off the flank), car backing at 1.2 m/s: clear (the flank rule's failure)", Clear(new Vector3(1.4f, 0f, 0.5f), Vector3.zero, 1.2f), "backs off");
            report("KCV-03", "wall case: someone standing inside the car's width beside the body (0.6 m from the centre line): not clear", !Clear(new Vector3(0.6f, 0f, 0f), Vector3.zero, 0.7f), "stops");
            report("KCV-04", "someone 1.0 m off the flank walking into the side at 1.2 m/s: not clear", !Clear(new Vector3(hw + 1.0f, 0f, 0f), new Vector3(-1.2f, 0f, 0f), 1.2f), "stops");
            report("KCV-05", "someone 1.0 m off the flank walking along the car at 1.4 m/s: clear", Clear(new Vector3(hw + 1.0f, 0f, 0f), new Vector3(0f, 0f, 1.4f), 1.2f), "backs off");
            report("KCV-06", "someone standing 6 m behind the bumper, car backing at 1.2 m/s (stops in 0.7 m): clear", Clear(new Vector3(0f, 0f, -hl - 6f), Vector3.zero, 1.2f), "backs off");
            report("KCV-07", "the same person 3 m behind with the car at 3.1 m/s (stops in 2.6 m, plus 0.6 m): not clear", !Clear(new Vector3(0f, 0f, -hl - 3f), Vector3.zero, 3.1f), "stops");
            report("KCV-08", "someone walking away behind the car faster than it reverses (1.6 m/s, 1.0 m behind, car 1.2 m/s): not clear now (inside the 0.6 m plus stopping path)", !Clear(new Vector3(0f, 0f, -hl - 1.0f), new Vector3(0f, 0f, -1.6f), 1.2f), "stops");
            float dt = 1f / 60f;
            void Case(string id, string what, Func<KesarCarBrain.Touch, bool> run, string want)
            {
                var t = new KesarCarBrain.Touch(); bool ok = run(t) && t.Kind == want;
                report(id, what, ok, $"{t.Kind} (car pushed {t.carPush * 100f:0.0} cm, they came {t.theyPush * 100f:0.0} cm; wanted {want})");
            }
            // a car at 1 m/s, the walker coming at 2 m/s: both close, the car's share alone is over 1 cm in 0.2 s
            Case("KCR-01", "moving car, faster walker coming into it", t => { bool hit = false; for (int i = 0; i < 12; i++) hit |= t.Step(1f, 2f * dt, dt); return hit; }, "mutual closing");
            // touching while stopped for 2 s, then creeping at 0.03 m/s for 1 s: 3 cm into them
            Case("KCR-02", "stopped car already touching, then creeps at 0.03 m/s", t => { for (int i = 0; i < 120; i++) if (t.Step(0f, 0f, dt)) return false; bool hit = false; for (int i = 0; i < 60; i++) hit |= t.Step(0.03f, 0f, dt); return hit; }, "car into them");
            // 0.01 m/s for 2 s, then standing, still touching: 2 cm, a strike far below 0.05 m/s (the touch is judged on all of it:
            // the speed is smoothed over half a second against spring rocking, so the last of the creep counts a moment after it ends)
            Case("KCR-03", "a car creeping 2 cm at 0.01 m/s into someone, then standing", t => { bool hit = false; for (int i = 0; i < 120; i++) hit |= t.Step(0.01f, 0f, dt); for (int i = 0; i < 60; i++) hit |= t.Step(0f, 0f, dt); return hit; }, "car into them");
            // a long touch: the walker pushing in first, then the car adding 0.4 cm a second for 5 s (2 cm)
            Case("KCR-04", "penetration growing through one long touch", t => { for (int i = 0; i < 30; i++) t.Step(0f, 0.5f * dt, dt); bool hit = false; for (int i = 0; i < 300; i++) hit |= t.Step(0.004f, 0f, dt); return hit; }, "mutual closing");
            Case("KCR-05", "walker walks into a stopped car", t => { for (int i = 0; i < 30; i++) if (t.Step(0f, 1f * dt, dt)) return false; return true; }, "walked into the car");
            Case("KCR-06", "a car pulling away from someone touching its rear", t => { for (int i = 0; i < 60; i++) if (t.Step(-1f, 0f, dt)) return false; return true; }, "resting");
            Case("KCR-07", "resting contact, nobody moving", t => { for (int i = 0; i < 60; i++) if (t.Step(0f, 0f, dt)) return false; return true; }, "resting");
            // a parked car rocking on its springs (+-0.05 m/s, 1.5 Hz) for 10 s while a walker comes 34 cm into its side (job 20261225-053640)
            Case("KCR-08", "a parked car rocking on its springs, a walker coming into its side", t => { for (int i = 0; i < 600; i++) if (t.Step(0.05f * Mathf.Sin(i * dt * 2f * Mathf.PI * 1.5f), i < 200 ? 0.34f / 200f : 0f, dt)) return false; return true; }, "walked into the car");
            // the same rocking, then the car creeps in at 0.02 m/s for 1 s: still a strike
            Case("KCR-09", "rocking, then creeping in at 0.02 m/s", t => { for (int i = 0; i < 300; i++) if (t.Step(0.05f * Mathf.Sin(i * dt * 2f * Mathf.PI * 1.5f), 0f, dt)) return false; bool hit = false; for (int i = 0; i < 60; i++) hit |= t.Step(0.02f, 0f, dt); return hit; }, "car into them");
        }
    }
}
#endif
