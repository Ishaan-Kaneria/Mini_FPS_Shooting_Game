using UnityEngine;

/// <summary>
/// Does a car's body meet a standing person between two physics steps (Ishaan 2026-12-27, PT-1b: vehicle hits on Kesar people are found
/// through KesarPeople's live registry with a spatial filter and a swept check, and the civilian collision layers are not changed)?
/// The car's box is moved from its last pose to this one in steps no longer than <see cref="Step"/>, so a car at 100 km/h (0.93 m a
/// step at 30 fps) cannot pass through someone between two frames; the person is their upright axis with a radius. Pure: the quick
/// tests use it (CarSweepQuickTests).
/// </summary>
public static class CarSweep
{
    /// <summary>The longest move between two tested poses, metres.</summary>
    public const float Step = 0.2f;

    /// <summary>The first pose (0 = last step's, 1 = this one's) at which the box, centred at <paramref name="centre"/> with
    /// <paramref name="half"/> extents in the car's frame, comes within <paramref name="radius"/> of the person's axis from
    /// <paramref name="feet"/> up <paramref name="height"/> metres; -1 if it never does. <paramref name="point"/>: where it meets them.</summary>
    public static float Meets(Vector3 fromPos, Quaternion fromRot, Vector3 toPos, Quaternion toRot, Vector3 centre, Vector3 half,
                              Vector3 feet, float radius, float height, out Vector3 point)
    {
        point = feet;
        float move = Vector3.Distance(fromPos, toPos), turn = Quaternion.Angle(fromRot, toRot) * Mathf.Deg2Rad * (half.magnitude + centre.magnitude);
        int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(move, turn) / Step), 1, 64);
        for (int s = 0; s <= steps; s++)
        {
            float t = (float)s / steps;
            var pos = Vector3.Lerp(fromPos, toPos, t); var rot = Blend(fromRot, toRot, t); var inv = new Quaternion(-rot.x, -rot.y, -rot.z, rot.w);
            // the person's axis in the car's frame, tested at five heights (the box is at most 1.4 m tall, so 0.4 m apart is enough)
            for (int k = 0; k < 5; k++)
            {
                var w = feet + Vector3.up * (0.1f + (height - 0.2f) * k / 4f);
                var local = inv * (w - pos) - centre;
                var closest = new Vector3(Mathf.Clamp(local.x, -half.x, half.x), Mathf.Clamp(local.y, -half.y, half.y), Mathf.Clamp(local.z, -half.z, half.z));
                if ((local - closest).sqrMagnitude <= radius * radius) { point = pos + rot * (closest + centre); return t; }
            }
        }
        return -1f;
    }

    // a normalised linear blend: over one physics step's turn it is the slerp, and it is plain arithmetic (no engine call)
    static Quaternion Blend(Quaternion a, Quaternion b, float t)
    {
        if (a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w < 0f) b = new Quaternion(-b.x, -b.y, -b.z, -b.w);
        var q = new Quaternion(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t);
        float n = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w); return n > 1e-6f ? new Quaternion(q.x / n, q.y / n, q.z / n, q.w / n) : a;
    }

    /// <summary>The spatial filter: a person further than this from the car's centre cannot be met this step.</summary>
    public static float Reach(Vector3 half, Vector3 centre, float move, float radius) => half.magnitude + centre.magnitude + move + radius + 0.5f;
}
