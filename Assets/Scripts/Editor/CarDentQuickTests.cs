#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>Ishaan's play-test 2026-12-25: a wall crash threw a mirrored (right-hand-drive) car's body and interior metres off its
    /// chassis. The dent maths (<see cref="CarDents.Push"/>, the production method) over a car-sized grid of vertices, under plain,
    /// mirrored, rotated and unevenly scaled transforms. Proves the maths only; the crashes themselves are Studio tests.</summary>
    [QuickTestGroup("dents")]
    public static class CarDentQuickTests
    {
        // a transform's two matrices from managed parts only (Matrix4x4.TRS and .inverse are engine calls)
        static (Matrix4x4 l2w, Matrix4x4 w2l) Xf(Vector3 pos, float yawDeg, Vector3 scale)
        {
            float a = yawDeg * Mathf.Deg2Rad * 0.5f; var q = new Quaternion(0f, Mathf.Sin(a), 0f, Mathf.Cos(a));
            var iq = new Quaternion(0f, -Mathf.Sin(a), 0f, Mathf.Cos(a));
            var l2w = Matrix4x4.Translate(pos) * Matrix4x4.Rotate(q) * Matrix4x4.Scale(scale);
            var w2l = Matrix4x4.Scale(new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z)) * Matrix4x4.Rotate(iq) * Matrix4x4.Translate(-pos);
            return (l2w, w2l);
        }

        // a 4.4 x 1.8 x 1.5 m car's worth of vertices, in the mesh's own space, every 0.1 m on its surface box
        static Vector3[] Body(Vector3 scale)
        {
            var list = new List<Vector3>();
            for (float x = -0.9f; x <= 0.9001f; x += 0.1f) for (float y = 0f; y <= 1.5001f; y += 0.1f) for (float z = -2.2f; z <= 2.2001f; z += 0.1f)
                if (Mathf.Abs(x) > 0.85f || y < 0.05f || y > 1.45f || Mathf.Abs(z) > 2.15f) list.Add(new Vector3(x / scale.x, y / scale.y, z / scale.z));
            return list.ToArray();
        }

        // the most any vertex moved in the world, and how many moved
        static (float most, int moved, bool finite) Measure(Vector3[] before, Vector3[] after, Matrix4x4 l2w)
        {
            float most = 0f; int n = 0; bool ok = true;
            for (int i = 0; i < before.Length; i++)
            {
                var a = after[i]; if (float.IsNaN(a.x + a.y + a.z) || float.IsInfinity(a.x + a.y + a.z)) ok = false;
                float d = (l2w.MultiplyPoint3x4(a) - l2w.MultiplyPoint3x4(before[i])).magnitude; if (d > 1e-5f) n++; most = Mathf.Max(most, d);
            }
            return (most, n, ok);
        }

        public static void Tests(QuickTestKit.Case report)
        {
            const float radius = 0.7f, depth = 0.16f, cap = 0.25f;
            var cases = new (string id, string what, Vector3 scale, float yaw)[]
            {
                ("DENT-01", "plain car, front corner hit", new Vector3(1f, 1f, 1f), 0f),
                ("DENT-02", "mirrored car (right-hand drive, x scale -1), the play-test case", new Vector3(-1f, 1f, 1f), 0f),
                ("DENT-03", "mirrored, turned 37 deg, uneven scale (-2, 1, 0.5)", new Vector3(-2f, 1f, 0.5f), 37f),
            };
            foreach (var c in cases)
            {
                var (l2w, w2l) = Xf(new Vector3(-4300.9f, 12f, 1466.1f), c.yaw, c.scale);
                var orig = Body(c.scale); var v = (Vector3[])orig.Clone();
                Vector3 hit = l2w.MultiplyPoint3x4(new Vector3(0.9f / c.scale.x, 0.6f / c.scale.y, 2.2f / c.scale.z));
                Vector3 into = (l2w.MultiplyPoint3x4(new Vector3(0f, 0.7f / c.scale.y, 0f)) - hit).normalized;
                CarDents.Push(v, orig, l2w, w2l, hit, into, radius, depth, cap);
                var m = Measure(orig, v, l2w);
                // the deepest point moves the dent's depth, nothing further; only vertices within the radius move (well under a tenth of the body)
                bool ok = m.finite && m.most <= depth + 1e-3f && m.most >= depth * 0.5f && m.moved > 0 && m.moved < orig.Length / 10;
                report(c.id, c.what, ok, $"most moved {m.most * 100f:0.0} cm (dent {depth * 100f:0} cm), vertices moved {m.moved} of {orig.Length}");
            }
            {   // the same crash at the same point fifty times: never past the cap
                var s = new Vector3(-1f, 1f, 1f); var (l2w, w2l) = Xf(Vector3.zero, 0f, s); var orig = Body(s); var v = (Vector3[])orig.Clone();
                Vector3 hit = l2w.MultiplyPoint3x4(new Vector3(0f, 0.6f, 2.2f)); Vector3 into = new Vector3(0f, 0f, -1f);
                for (int i = 0; i < 50; i++) CarDents.Push(v, orig, l2w, w2l, hit, into, radius, depth, cap);
                var m = Measure(orig, v, l2w);
                report("DENT-04", "fifty crashes at the same point (mirrored)", m.finite && m.most <= cap + 1e-3f && m.most >= cap - 0.01f, $"most moved {m.most * 100f:0.0} cm, cap {cap * 100f:0} cm");
            }
            {   // front and rear hits: each region moves, the middle of the car does not
                var s = new Vector3(-1f, 1f, 1f); var (l2w, w2l) = Xf(Vector3.zero, 0f, s); var orig = Body(s); var v = (Vector3[])orig.Clone();
                CarDents.Push(v, orig, l2w, w2l, new Vector3(0f, 0.6f, 2.2f), Vector3.back, radius, depth, cap);
                CarDents.Push(v, orig, l2w, w2l, new Vector3(0f, 0.6f, -2.2f), Vector3.forward, radius, depth, cap);
                int front = 0, rear = 0, middle = 0;
                for (int i = 0; i < v.Length; i++) { if ((v[i] - orig[i]).sqrMagnitude < 1e-10f) continue; float z = orig[i].z; if (z > 1.4f) front++; else if (z < -1.4f) rear++; else middle++; }
                report("DENT-05", "front and rear hits on one car", front > 0 && rear > 0 && middle == 0, $"moved: front {front}, rear {rear}, middle {middle}");
            }
            {   // side door hit on a mirrored car: the far side never moves
                var s = new Vector3(-1f, 1f, 1f); var (l2w, w2l) = Xf(Vector3.zero, 90f, s); var orig = Body(s); var v = (Vector3[])orig.Clone();
                Vector3 hit = l2w.MultiplyPoint3x4(new Vector3(0.9f / s.x, 0.7f, 0f)), into = (l2w.MultiplyPoint3x4(new Vector3(0f, 0.7f, 0f)) - hit).normalized;
                CarDents.Push(v, orig, l2w, w2l, hit, into, radius, depth, cap);
                int near = 0, far = 0; for (int i = 0; i < v.Length; i++) { if ((v[i] - orig[i]).sqrMagnitude < 1e-10f) continue; if (Mathf.Sign(orig[i].x) == Mathf.Sign(0.9f / s.x)) near++; else far++; }
                report("DENT-06", "side hit on a mirrored car turned 90 deg", near > 0 && far == 0, $"moved: struck side {near}, far side {far}");
            }
            {   // nonsense in (NaN impact): nothing becomes NaN, nothing moves
                var s = new Vector3(-1f, 1f, 1f); var (l2w, w2l) = Xf(Vector3.zero, 0f, s); var orig = Body(s); var v = (Vector3[])orig.Clone();
                int n = CarDents.Push(v, orig, l2w, w2l, new Vector3(float.NaN, 0f, 0f), Vector3.back, radius, depth, cap);
                var m = Measure(orig, v, l2w);
                report("DENT-07", "an invalid impact point", m.finite && n == 0 && m.most == 0f, $"moved {n}, finite {m.finite}");
            }
            {   // a coarse side panel (the Saloon's): its nearest vertex 0.35 m from where the blow meets the collision box (KS-CRASH-side, 2026-12-25)
                var l2w = Matrix4x4.identity; var w2l = Matrix4x4.identity;
                var panel = new[] { new Vector3(0.35f, 0f, 0f), new Vector3(0.35f, 0f, 0.9f), new Vector3(0.35f, 0f, -0.9f), new Vector3(0.35f, 2.6f, 0f) };
                float r = 0.455f, dep = 0.07f;   // 8.2 m/s: the dent's own radius and depth
                var a = (Vector3[])panel.Clone(); CarDents.Push(a, panel, l2w, w2l, Vector3.zero, Vector3.right, r, dep, cap);
                float before = Measure(panel, a, l2w).most;
                var b = (Vector3[])panel.Clone(); CarDents.Push(b, panel, l2w, w2l, Vector3.zero, Vector3.right, r, dep, cap, CarDents.NearestOf(0.35f * 0.35f));
                var mb = Measure(panel, b, l2w); float far = (b[3] - panel[3]).magnitude;
                report("DENT-09", "a coarse panel 0.35 m from the blow takes the full depth when measured from the nearest body point (was a few mm)", before < 0.005f && Mathf.Abs(mb.most - dep) < 1e-4f && far == 0f && mb.most <= cap,
                    $"from the box point {before * 100f:0.00} cm, from the nearest body point {mb.most * 100f:0.00} cm (depth {dep * 100f:0} cm); 2.6 m away moved {far * 1000f:0.0} mm");
                var c = (Vector3[])panel.Clone(); CarDents.Push(c, panel, l2w, w2l, Vector3.zero, Vector3.right, r, dep, cap, CarDents.NearestOf(9f));
                report("DENT-10", "the nearest body point counts only up to 0.5 m away (a blow 3 m off the body dents nothing near it)", CarDents.NearestOf(9f) == CarDents.NearCap, $"near {CarDents.NearestOf(9f):0.00} m");
            }
            {   // the old formula, for the record: what it did to the mirrored car (the defect this group exists for)
                float oldR = radius / Mathf.Max(0.01f, -1f), oldD = depth / Mathf.Max(0.01f, -1f);
                report("DENT-08", "the old scale division on a mirrored car (documents the defect)", oldR > 60f && oldD > 15f, $"old radius {oldR:0} m, old depth {oldD:0} m: the whole body thrown");
            }
        }
    }
}
#endif
