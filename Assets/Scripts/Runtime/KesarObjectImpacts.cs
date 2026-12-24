using System;
using Unity.Collections;
using UnityEngine;

/// <summary>How the object came to hit something.</summary>
public enum KesarImpactKind { Thrown, Dropped, Knocked }

/// <summary>What it hit.</summary>
public enum KesarStruck { World, Person, Vehicle, Prop, Object }

/// <summary>
/// One physical impact of an object instance: which object, what it struck, how hard (the contact impulse, N s, and the change of
/// speed it caused), where (Unity and true coordinates), and who threw or dropped it while that still counts. Raised for every
/// listener; it decides nothing itself. The health owner decides damage (NPC-009: thrown objects can injure; ordinary contact never
/// does, NPC-008), the sound and crime owners react. <see cref="mayHarm"/> is only a provisional label (the force threshold is an
/// open NPC-009 question); <see cref="authoritative"/> says whether this machine may act on the outcome (host authority).
/// </summary>
public struct KesarImpact
{
    public string instanceId, defId, thrower;
    public KesarImpactKind kind;
    public KesarStruck struck;
    public Collider other;
    public Vector3 point, normal;
    public double tx, ty, tz;
    public float impulse, deltaV, mass, time;
    public bool hard, mayHarm, authoritative;
    public override string ToString() => $"{instanceId} {kind} -> {struck} {(other ? other.name : "?")} {impulse:0.00} N s (dv {deltaV:0.00}){(hard ? " hard" : "")}{(mayHarm ? " may-harm" : "")}{(string.IsNullOrEmpty(thrower) ? "" : " by " + thrower)}";
}

/// <summary>
/// The impact events for object bodies. One listener on <see cref="Physics.ContactEvent"/> (no OnCollisionEnter per object, and it
/// works in any stepping mode) reads only the pairs that touch a <see cref="KesarObjectBody"/> on contact entry, and raises
/// <see cref="Raised"/> for those at or over the tuning's weakest impulse, at most one per body per repeat time. Thresholds come from
/// KesarObjects.json. Static state (the hook, the counters, the clock) is cleared on subsystem registration.
/// </summary>
public static class KesarObjectImpacts
{
    public static event Action<KesarImpact> Raised;
    /// <summary>Events raised since the last reset (tests and the debug panel).</summary>
    public static int Count { get; private set; }
    public static KesarImpact Last { get; private set; }
    /// <summary>The clock events and throws are timed by (seconds). Tests set their own.</summary>
    public static Func<float> Clock = () => Time.time;

    static bool _hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Unhook(); Raised = null; Count = 0; Last = default; Clock = () => Time.time; }

    public static void Hook() { if (_hooked) return; Physics.ContactEvent += OnContacts; _hooked = true; }
    public static void Unhook() { if (!_hooked) return; Physics.ContactEvent -= OnContacts; _hooked = false; }
    public static void ResetCount() { Count = 0; Last = default; }

    static void OnContacts(PhysicsScene scene, NativeArray<ContactPairHeader>.ReadOnly headers)
    {
        for (int h = 0; h < headers.Length; h++)
        {
            var header = headers[h];
            var a = KesarObjectBody.ByBodyId(header.bodyEntityId);
            var b = KesarObjectBody.ByBodyId(header.otherBodyEntityId);
            if (!a && !b) continue;
            for (int p = 0; p < header.PairCount; p++)
            {
                ref readonly var pair = ref header.GetContactPair(p);
                if (!pair.IsCollisionEnter || pair.ContactCount == 0) continue;
                var pt = pair.GetContactPoint(0);
                float impulse = pair.ImpulseSum.magnitude;
                if (a) Report(a, pair.OtherCollider, pt.Position, pt.Normal, impulse);
                if (b) Report(b, pair.Collider, pt.Position, -pt.Normal, impulse);
            }
        }
    }

    /// <summary>Classifies one contact of a body and raises it when strong enough. Public so a test or another stepping path can
    /// report a contact it measured itself. True when an event was raised.</summary>
    public static bool Report(KesarObjectBody body, Collider other, Vector3 point, Vector3 normal, float impulse)
    {
        if (!body || body.Held) return false;
        var t = KesarObjectCatalog.Impact;
        float now = Clock();
        if (impulse < t.min_impulse_ns || now - body.LastImpactAt < t.repeat_seconds) return false;
        body.LastImpactAt = now;
        float mass = Mathf.Max(0.01f, body.Body.mass);
        bool recent = !string.IsNullOrEmpty(body.ReleasedBy) && now - body.ReleasedAt <= t.thrown_seconds;
        var kind = recent ? (body.Thrown ? KesarImpactKind.Thrown : KesarImpactKind.Dropped) : KesarImpactKind.Knocked;
        var struck = StruckOf(other);
        KesarObjectSpace.ToTrue(point, out double x, out double y, out double z);
        var e = new KesarImpact
        {
            instanceId = body.instanceId, defId = body.defId, thrower = recent ? body.ReleasedBy : "", kind = kind, struck = struck, other = other,
            point = point, normal = normal, tx = x, ty = y, tz = z, impulse = impulse, deltaV = impulse / mass, mass = mass, time = now,
            hard = impulse >= t.hard_impulse_ns, mayHarm = kind == KesarImpactKind.Thrown && struck == KesarStruck.Person && impulse >= t.harm_impulse_ns,
            authoritative = KesarObjectRegistry.Current != null ? KesarObjectRegistry.Current.Authority() : NetSession.IsAuthority,
        };
        Count++; Last = e;
        Raised?.Invoke(e);
        return true;
    }

    /// <summary>What a collider belongs to: another object, a prop, a vehicle, a person (a citizen, anything with health or a
    /// character controller), or the world.</summary>
    public static KesarStruck StruckOf(Collider c)
    {
        if (!c) return KesarStruck.World;
        if (c.GetComponentInParent<KesarObjectBody>()) return KesarStruck.Object;
        if (c.GetComponentInParent<KesarCitizen>() || c.GetComponentInParent<Health>() || c.GetComponentInParent<CharacterController>()) return KesarStruck.Person;
        if (c.GetComponentInParent<DrivableCar>()) return KesarStruck.Vehicle;
        if (c.GetComponentInParent<PhysicsProp>() || c.GetComponentInParent<LooseProp>()) return KesarStruck.Prop;
        return KesarStruck.World;
    }
}
