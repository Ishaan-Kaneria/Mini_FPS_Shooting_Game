#if UNITY_EDITOR
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// PT-1b (Ishaan 2026-12-27): a car finds a Kesar person by a swept check of its body against their upright axis (CarSweep), so a
    /// fast car never passes through someone between two physics steps, someone beside the car's line is not touched, and nothing
    /// depends on the civilian collision layers. The car's body box is the one VehicleStrike uses (0.95 x 0.7 x 2.3 m half extents,
    /// 0.8 m up), a person 0.3 m in radius and 1.8 m tall.
    /// </summary>
    [QuickTestGroup("carsweep")]
    public static class CarSweepQuickTests
    {
        static readonly Vector3 Centre = new Vector3(0f, 0.8f, 0f), Half = new Vector3(0.95f, 0.7f, 2.3f);
        const float R = 0.3f, H = 1.8f;

        // a car driving along +z at `kmh` for one step of `dt` seconds, ending at `endZ`; the person at (x, 0, z)
        static float Pass(float kmh, float dt, float endZ, float x, float z)
        {
            float move = kmh / 3.6f * dt; var to = new Vector3(0f, 0f, endZ); var from = to - Vector3.forward * move;
            return CarSweep.Meets(from, Quaternion.identity, to, Quaternion.identity, Centre, Half, new Vector3(x, 0f, z), R, H, out _);
        }

        static Quaternion Yaw(float deg) { float h = deg * Mathf.Deg2Rad * 0.5f; return new Quaternion(0f, Mathf.Sin(h), 0f, Mathf.Cos(h)); }

        public static void Tests(QuickTestKit.Case report)
        {
            // a person on the car's line, 5 cm inside the bumper's reach at the end of the step and out of it at the start
            float a = Pass(20f, 1f / 30f, 0f, 0f, 2.3f + R - 0.05f), before = Pass(20f, 1f / 30f, -0.185f, 0f, 2.3f + R - 0.05f);
            report("SWEEP-01", "a car at 20 km/h meets a person on its line during the step, and not a step before", a > 0f && before < 0f, $"met at {a:0.00} of the step; a step earlier {(before < 0f ? "not met" : "MET")}");
            // 100 km/h at 15 fps moves 1.85 m: the leading face (0.9 m deep, as VehicleStrike's) is short of the person at the start of the
            // step and past them at the end, so testing the two poses alone misses them; the sweep meets them between
            {
                var face = new Vector3(0f, 0.8f, 2.3f + 0.35f); var faceHalf = new Vector3(0.9f, 0.7f, 0.45f); var to = new Vector3(0f, 0f, 1.85f); var p = new Vector3(0f, 0f, 3.58f);   // beyond the face at the start (3.1 + 0.3) and behind it at the end (4.05 - 0.3)
                float atStart = CarSweep.Meets(Vector3.zero, Quaternion.identity, Vector3.zero, Quaternion.identity, face, faceHalf, p, R, H, out _);
                float atEnd = CarSweep.Meets(to, Quaternion.identity, to, Quaternion.identity, face, faceHalf, p, R, H, out _);
                float swept = CarSweep.Meets(Vector3.zero, Quaternion.identity, to, Quaternion.identity, face, faceHalf, p, R, H, out _);
                report("SWEEP-02", "at 100 km/h and 15 fps (1.85 m a step) the leading face cannot pass through someone between two steps", atStart < 0f && atEnd < 0f && swept > 0f && swept < 1f,
                    $"the start pose {(atStart < 0f ? "misses" : "MEETS")} them, the end pose {(atEnd < 0f ? "misses" : "MEETS")} them, the sweep meets them at {swept:0.00} of the step");
            }
            // the check placed the person on the pavement 3.3 m off the car's line (KS-DAMAGE 2026-12-27): not touched
            float side = Pass(20f, 1f / 30f, 0f, 3.3f, 0f);
            report("SWEEP-03", "a person 3.3 m beside the car's line is not touched", side < 0f, side < 0f ? "not met" : $"MET at {side:0.00}");
            // passing close: 0.2 m clear of the flank (0.95 + 0.3 radius + 0.2) is not a hit; 0.1 m into the flank is
            float clear = Pass(30f, 1f / 30f, 0f, 0.95f + R + 0.2f, 0f), into = Pass(30f, 1f / 30f, 0f, 0.95f + R - 0.1f, 0f);
            report("SWEEP-04", "someone 0.2 m clear of the flank is not hit; 0.1 m into it is", clear < 0f && into >= 0f, $"clear {(clear < 0f ? "not met" : "MET")}, into {(into >= 0f ? "met" : "NOT met")}");
            // a person above the car's body (a balcony, 2.5 m up) is not met; one standing is
            float above = CarSweep.Meets(Vector3.zero, Quaternion.identity, Vector3.forward * 0.5f, Quaternion.identity, Centre, Half, new Vector3(0f, 2.5f, 2.6f), R, H, out _);
            report("SWEEP-05", "a person 2.5 m above the road is not met by the car's body", above < 0f, above < 0f ? "not met" : $"MET at {above:0.00}");
            // turning on the spot: the corner sweeps through someone by the front wheel
            float turn = CarSweep.Meets(Vector3.zero, Quaternion.identity, Vector3.zero, Yaw(30f), Centre, Half, new Vector3(1.6f, 0f, 2.0f), R, H, out _);
            report("SWEEP-06", "a car turning sweeps its corner through someone beside its front", turn >= 0f, turn >= 0f ? $"met at {turn:0.00}" : "NOT met");
            // the filter: someone outside the reach cannot be met
            float reach = CarSweep.Reach(Half, Centre, 0.93f, R), far = Pass(100f, 1f / 30f, 0f, reach + 0.1f, 0f);
            report("SWEEP-07", "nobody beyond the spatial filter's reach can be met", far < 0f, $"reach {reach:0.00} m");
        }
    }
}
#endif
