using System;
using UnityEngine;

/// <summary>Where an object instance is: exactly one of these at a time (Docs/OBJECT_INTERACTION_AND_STORAGE.md section 3).</summary>
public enum KesarPlace { None, Ground, Hand, Inventory, Container, Npc, Vehicle, Custody }

/// <summary>
/// One object instance's one authoritative location. <see cref="holder"/> names what holds it: the region (Ground), the
/// character (Hand, Inventory), the storage id <c>placement/part</c> (Container, WORLD-007), the NPC, the vehicle id, or the job
/// (Custody). Positions are true world metres in doubles, never Unity positions, so a floating-origin shift changes nothing
/// recorded (<see cref="KesarObjectSpace"/>). Plain data (JsonUtility).
/// </summary>
[Serializable]
public struct KesarObjectLocation
{
    public KesarPlace place;
    public string holder;
    /// <summary>The storage slot (Container), else -1.</summary>
    public int slot;
    /// <summary>True world metres.</summary>
    public double x, y, z;
    public float qx, qy, qz, qw;

    public Quaternion Rotation => qw == 0f && qx == 0f && qy == 0f && qz == 0f ? Quaternion.identity : new Quaternion(qx, qy, qz, qw);

    /// <summary>The same holder and slot (the place an intent says the object is), ignoring the exact pose.</summary>
    public bool SameSpot(in KesarObjectLocation o) => place == o.place && (holder ?? "") == (o.holder ?? "") && slot == o.slot;

    public static KesarObjectLocation Nowhere => new KesarObjectLocation { place = KesarPlace.None, holder = "", slot = -1 };

    /// <summary>Lying loose at a true position; its region comes from the world grid (WorldGrid.RegionName).</summary>
    public static KesarObjectLocation Ground(double x, double y, double z, Quaternion r) => new KesarObjectLocation
    {
        place = KesarPlace.Ground, holder = WorldGrid.RegionName(x, z), slot = -1, x = x, y = y, z = z, qx = r.x, qy = r.y, qz = r.z, qw = r.w,
    };

    public static KesarObjectLocation Ground(Vector3 unityPosition, Quaternion r)
    {
        KesarObjectSpace.ToTrue(unityPosition, out double x, out double y, out double z);
        return Ground(x, y, z, r);
    }

    public static KesarObjectLocation Hand(string character) => new KesarObjectLocation { place = KesarPlace.Hand, holder = character ?? "", slot = -1 };
    public static KesarObjectLocation Inventory(string character) => new KesarObjectLocation { place = KesarPlace.Inventory, holder = character ?? "", slot = -1 };
    public static KesarObjectLocation InStorage(string storageId, int slot) => new KesarObjectLocation { place = KesarPlace.Container, holder = storageId ?? "", slot = slot };
    public static KesarObjectLocation WithNpc(string npc) => new KesarObjectLocation { place = KesarPlace.Npc, holder = npc ?? "", slot = -1 };
    public static KesarObjectLocation InVehicle(string vehicle) => new KesarObjectLocation { place = KesarPlace.Vehicle, holder = vehicle ?? "", slot = -1 };
    public static KesarObjectLocation InCustody(string job) => new KesarObjectLocation { place = KesarPlace.Custody, holder = job ?? "", slot = -1 };

    /// <summary>This location with a pose (a stored object's place on its shelf, kept for showing it; the slot is what counts).</summary>
    public KesarObjectLocation WithPose(Vector3 unityPosition, Quaternion r)
    {
        var l = this;
        KesarObjectSpace.ToTrue(unityPosition, out l.x, out l.y, out l.z);
        l.qx = r.x; l.qy = r.y; l.qz = r.z; l.qw = r.w;
        return l;
    }

    public Vector3 UnityPosition => KesarObjectSpace.ToLocal(x, y, z);

    public override string ToString() => place switch
    {
        KesarPlace.Ground => $"ground {holder} ({x:0.00}, {y:0.00}, {z:0.00})",
        KesarPlace.Container => $"storage {holder}#{slot}",
        KesarPlace.None => "nowhere",
        _ => $"{place.ToString().ToLowerInvariant()} {holder}",
    };
}

/// <summary>
/// True world coordinates for objects. In the Kesar world they come from <see cref="WorldStreamer"/> (true = Unity position + origin);
/// without a streamer (tests, prototypes) a test may set <see cref="TestOrigin"/> to stand in for a shift. Cleared on subsystem
/// registration.
/// </summary>
public static class KesarObjectSpace
{
    /// <summary>The origin to use when no <see cref="WorldStreamer"/> is running (tests only).</summary>
    public static Vector3 TestOrigin;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { TestOrigin = Vector3.zero; }

    public static Vector3 Origin => WorldStreamer.Instance != null ? WorldStreamer.Instance.Origin : TestOrigin;

    public static void ToTrue(Vector3 unity, out double x, out double y, out double z)
    {
        var o = Origin;
        x = (double)unity.x + o.x; y = (double)unity.y + o.y; z = (double)unity.z + o.z;
    }

    public static Vector3 ToLocal(double x, double y, double z)
    {
        var o = Origin;
        return new Vector3((float)(x - o.x), (float)(y - o.y), (float)(z - o.z));
    }
}
