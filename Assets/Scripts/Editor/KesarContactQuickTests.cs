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
        public static void Tests(QuickTestKit.Case report)
        {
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
            // 0.01 m/s for 1.2 s, then standing, still touching: 1.2 cm, a strike far below 0.05 m/s (the touch is judged on all of it:
            // the speed is smoothed over half a second against spring rocking, so the last of the creep counts a moment after it ends)
            Case("KCR-03", "a car creeping 1.2 cm at 0.01 m/s into someone, then standing", t => { bool hit = false; for (int i = 0; i < 72; i++) hit |= t.Step(0.01f, 0f, dt); for (int i = 0; i < 60; i++) hit |= t.Step(0f, 0f, dt); return hit; }, "car into them");
            // a long touch: the walker pushing in first, then the car adding 0.4 cm a second for 3 s
            Case("KCR-04", "penetration growing through one long touch", t => { for (int i = 0; i < 30; i++) t.Step(0f, 0.5f * dt, dt); bool hit = false; for (int i = 0; i < 180; i++) hit |= t.Step(0.004f, 0f, dt); return hit; }, "mutual closing");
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
