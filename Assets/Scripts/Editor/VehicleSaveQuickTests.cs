#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

namespace FPSKit.EditorTools
{
    /// <summary>
    /// ITEM-006 vehicle persistence (approved by Ishaan 2026-12-27), the pure parts. His safeguard "test the 32-impact compression limit
    /// for visible inaccuracies": the approved 32-blow list merged a long session's blows with errors up to 20 cm (measured 2026-12-27,
    /// four merge shapes, 64-256 blows kept: 3.6-24.7 cm), so the dents are saved as a field (<see cref="CarDentField"/>), measured here
    /// on the production dent maths (<see cref="CarDents.Push"/>) against a car that took every blow. The limit was set before
    /// measuring: no vertex more than 2 cm off. Also: ids never reused, manifest 2 only for saves with vehicles. Saving, loading and the
    /// older build are the in-game KS-VEHSAVE checks.
    /// </summary>
    [QuickTestGroup("vehsave")]
    public static class VehicleSaveQuickTests
    {
        const float From = 4f, MaxDepth = 0.16f, Cap = 0.25f, Visible = 0.02f;

        // a 4.4 x 1.8 x 1.5 m car's worth of vertices about every 0.07 m on its surface box, in its own frame (the car at the origin), each
        // moved off any regular grid as a real model's are (2026-12-27: on a 0.1 m grid they sat exactly on the field's lattice points,
        // so the test read them back exactly and passed while the game's Saloon lost 1.2 cm of a 13 cm dent)
        static Vector3[] Body()
        {
            var list = new List<Vector3>(); var r = new System.Random(71);
            float J() => ((float)r.NextDouble() - 0.5f) * 0.05f;
            for (float x = -0.9f; x <= 0.9001f; x += 0.07f) for (float y = 0f; y <= 1.5001f; y += 0.07f) for (float z = -2.2f; z <= 2.2001f; z += 0.07f)
                if (Mathf.Abs(x) > 0.85f || y < 0.05f || y > 1.45f || Mathf.Abs(z) > 2.15f) list.Add(new Vector3(x + J(), y + J(), z + J()));
            return list.ToArray();
        }

        struct Blow { public Vector3 p, into; public float speed; }

        // blows a car takes in a long session: kerbs and posts at the corners, a few hard ones, repeated hits in the same places
        static List<Blow> Session(int n, int seed)
        {
            var r = new System.Random(seed); var l = new List<Blow>();
            var spots = new[] { new Vector3(0.7f, 0.5f, 2.2f), new Vector3(-0.6f, 0.5f, 2.2f), new Vector3(0f, 0.5f, -2.2f), new Vector3(0.9f, 0.6f, 0.8f), new Vector3(-0.9f, 0.6f, -1.2f), new Vector3(0.9f, 0.5f, -1.9f) };
            for (int i = 0; i < n; i++)
            {
                var s = spots[r.Next(spots.Length)]; var p = s + new Vector3((float)r.NextDouble() - 0.5f, (float)r.NextDouble() * 0.3f - 0.15f, (float)r.NextDouble() - 0.5f) * 0.5f;
                p.x = Mathf.Clamp(p.x, -0.9f, 0.9f); p.z = Mathf.Clamp(p.z, -2.2f, 2.2f);
                var blow = (new Vector3(0f, 0.7f, 0f) - p).normalized; float speed = 4.5f + (float)(r.NextDouble() * r.NextDouble()) * 16f;
                l.Add(new Blow { p = p, into = CarDents.Into(Vector3.zero, p, blow), speed = speed });
            }
            return l;
        }

        static void Take(Vector3[] v, Vector3[] orig, CarDentField f, Blow b)
        {
            float radius = CarDents.RadiusFor(b.speed), depth = CarDents.DepthFor(b.speed, From, MaxDepth);
            if (v != null) CarDents.Push(v, orig, Matrix4x4.identity, Matrix4x4.identity, b.p, b.into, radius, depth, Cap);
            f?.Push(Matrix4x4.identity, Matrix4x4.identity, b.p, b.into, radius, depth, Cap);
        }

        static (float most, float mean, int moved, int over) Differ(Vector3[] a, Vector3[] b, Vector3[] orig)
        {
            float most = 0f, sum = 0f; int n = 0, over = 0;
            for (int i = 0; i < a.Length; i++)
            {
                if ((a[i] - orig[i]).sqrMagnitude < 1e-10f && (b[i] - orig[i]).sqrMagnitude < 1e-10f) continue;
                float d = (a[i] - b[i]).magnitude; most = Mathf.Max(most, d); sum += d; n++; if (d > Visible) over++;
            }
            return (most, n > 0 ? sum / n : 0f, n, over);
        }

        public static void Tests(QuickTestKit.Case report)
        {
            foreach (var (id, count, seed) in new[] { ("VEH-01", 32, 5), ("VEH-02", 40, 11), ("VEH-03", 200, 23), ("VEH-04", 1000, 37) })
            {
                var orig = Body(); var every = (Vector3[])orig.Clone(); var field = CarDentField.OnPoints(orig);
                foreach (var b in Session(count, seed)) Take(every, orig, field, b);
                string data = field.Encode(); var back = CarDentField.Decode(data, field.origin, field.nx, field.ny, field.nz, field.cell);
                var mine = CarDentField.OnPoints(orig); mine.TakeFrom(back);                      // a loaded car: its own field, from the saved one
                var replay = new Vector3[orig.Length]; for (int i = 0; i < orig.Length; i++) replay[i] = orig[i] + mine.Offset(mine.SlotOf(orig[i]));
                var d = Differ(every, replay, orig);
                report(id, $"{count} blows saved as the dent field and rebuilt: within {Visible * 100f:0} cm of the car that took them all",
                    d.most <= Visible, $"largest difference {d.most * 100f:0.00} cm, mean {d.mean * 100f:0.000} cm over {d.moved} dented vertices, {d.over} over {Visible * 100f:0} cm; saved {data.Length} characters for {back.Points} of {field.Points} points");
            }
            {   // loading again and again never adds damage
                var orig = Body(); var field = CarDentField.OnPoints(orig);
                foreach (var b in Session(60, 3)) Take(null, orig, field, b);
                string a = field.Encode(), now = a;
                for (int k = 0; k < 5; k++) { var f2 = CarDentField.OnPoints(orig); f2.TakeFrom(CarDentField.Decode(now, field.origin, field.nx, field.ny, field.nz, field.cell)); now = f2.Encode(); }
                report("VEH-05", "saving and loading five times never adds damage", a == now, a == now ? $"identical after 5 loads ({a.Length} characters)" : $"changed: {a.Length} -> {now.Length} characters");
            }
            {   // another body (a replacement model) never takes the dents point for point: its own points stay whole
                var orig = Body(); var field = CarDentField.OnPoints(orig); foreach (var b in Session(20, 9)) Take(null, orig, field, b);
                var other = new Vector3[orig.Length]; for (int i = 0; i < orig.Length; i++) other[i] = orig[i] * 1.03f;
                var g = CarDentField.OnPoints(other); g.TakeFrom(CarDentField.Decode(field.Encode(), field.origin, field.nx, field.ny, field.nz, field.cell));
                report("VEH-09", "another model's body takes none of the dents (its own points stay whole)", field.Dented && !g.Dented, $"saved body dented {field.Dented}, other body dented {g.Dented}");
            }
            {   // a whole car saves nothing; damaged data is refused, never half read
                var f = CarDentField.OnPoints(Body()); bool refused = false;
                try { CarDentField.Decode("AAAA" + f.Encode() + "!!", f.origin, f.nx, f.ny, f.nz, f.cell); } catch (System.Exception) { refused = true; }
                report("VEH-06", "a whole car saves nothing; damaged dent data is refused", f.Encode() == "" && refused, $"whole car {f.Encode().Length} characters, damaged data refused {refused}");
            }
            {
                var v = new SaveV2.Vehicles { nextNumber = 1 };      // a damaged counter below an id already used
                v.vehicles.Add(new SaveV2.Vehicle { id = "VEH-000001", retired = true, retiredWhy = "sold" });
                v.vehicles.Add(new SaveV2.Vehicle { id = "VEH-000004", retired = true, retiredWhy = "destroyed" });
                string a = v.Allocate(), b = v.Allocate();
                report("VEH-07", "ids are never reused, after a sale or destruction and with a damaged counter", a == "VEH-000005" && b == "VEH-000006" && v.nextNumber == 7, $"{a}, {b}, next {v.nextNumber}");
            }
            {
                var w = new SaveV2.World { worldId = "W-test" }; int plain = SaveV2.WrittenVersion(w);
                w.vehicles.vehicles.Add(new SaveV2.Vehicle { id = "VEH-000001" }); int with = SaveV2.WrittenVersion(w);
                report("VEH-08", "manifest 2 only for a save with vehicles; every other save stays 1", plain == 1 && with == 2 && SaveV2.ManifestVersion == 2, $"without {plain}, with {with}, reads up to {SaveV2.ManifestVersion}");
            }
        }
    }
}
#endif
